using UnityEngine;

namespace Naval
{
    /// <summary>
    /// The conditional card and trinket effects of one captain: storms, night, low hull, being chased,
    /// kills, auras, gun tweaks and the helper serpent. Every machine runs one per captain from the same
    /// loadout (cards and trinkets reach every copy of a ship already).
    /// Damage changes are worked out on the host (<see cref="ModifyDamage"/>, called by Health), where every
    /// hit is applied; speed, reload and gun tweaks matter where the ship is steered.
    /// </summary>
    [DisallowMultipleComponent]
    public class CaptainPerks : MonoBehaviour, IBossEvents
    {
        Captain captain;
        ShipWeapons weapons;

        /// <summary>Folded into the ship's speed and the gun reloads by the Captain.</summary>
        public float SpeedMul { get; private set; } = 1f;
        public float ReloadMul { get; private set; } = 1f;
        public bool Frenzied => Time.time < frenzyUntil;

        float frenzyUntil = -99f;
        int lastKills;
        float nextWard;
        bool secondWindUsed;
        bool wasBoosted;
        HelperLeviathan serpent;

        // Gun numbers before perks.
        bool gotBase;
        float baseSwivelRange, baseCannonSpeed, baseChaseSpeed, baseMortarRadius, baseAutoBroadside, baseAutoChase;
        int baseShells;

        public static bool Stormy => WeatherDirector.Instance && WeatherDirector.Instance.Current >= Weather.Rain;
        public static bool Night => WeatherDirector.Instance && WeatherDirector.Instance.IsNight;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Hook()
        {
            Health.Modify = ModifyDamage;
            Health.AnyDamaged -= AfterHit;
            Health.AnyDamaged += AfterHit;
        }

        void Awake()
        {
            captain = GetComponent<Captain>();
            weapons = GetComponent<ShipWeapons>();
            Hook();
        }

        void OnEnable() => ShipController.Rammed += OnRammed;
        void OnDisable() => ShipController.Rammed -= OnRammed;

        void Start()
        {
            if (captain && captain.Health) captain.Health.Died += OnDied;
            lastKills = captain ? captain.Kills : 0;
        }

        void OnDestroy()
        {
            if (captain && captain.Health) captain.Health.Died -= OnDied;
        }

        void Update()
        {
            if (!captain) return;
            var L = captain.loadout;

            int kills = captain.Kills;
            if (kills > lastKills) OnKill(kills - lastKills);
            lastKills = kills;

            float speed = 1f;
            if (Stormy) speed += L.stormSpeed;
            if (Frenzied) speed += L.frenzySpeed;
            SpeedMul = speed;

            float reload = 1f;
            if (Frenzied) reload *= L.frenzyReloadMul;
            if (captain.Chased) reload *= L.chasedReloadMul;
            if (Mathf.Abs(reload - ReloadMul) > 0.001f)
            {
                ReloadMul = reload;
                captain.RefreshWeaponTimings();
            }

            if (weapons) TuneGuns(L);

            // Host: hull repaired by weather, night, low hull and surgeons nearby.
            if (Net.IsAuthority && !captain.IsSunk)
            {
                float r = Regen(L);
                if (r > 0f) captain.Health.Heal(r * Time.deltaTime);
            }

            if (L.leviathan > 0f && serpent == null) serpent = gameObject.AddComponent<HelperLeviathan>();
        }

        void TuneGuns(ShipLoadout L)
        {
            if (!gotBase)
            {
                gotBase = true;
                baseSwivelRange = weapons.swivelRange; baseCannonSpeed = weapons.cannonSpeed; baseChaseSpeed = weapons.chaseSpeed;
                baseMortarRadius = weapons.mortarRadius; baseShells = weapons.mortarShells;
                baseAutoBroadside = weapons.autoBroadsideRange; baseAutoChase = weapons.autoChaseRange;
            }
            weapons.swivelRange = baseSwivelRange * L.swivelRangeMul;
            weapons.cannonSpeed = baseCannonSpeed * L.shotSpeedMul * (L.carronade ? Captain.CarronadeReach : 1f);
            weapons.chaseSpeed = baseChaseSpeed * L.shotSpeedMul;
            weapons.mortarRadius = baseMortarRadius * L.mortarRadiusMul;
            weapons.mortarShells = baseShells + Mathf.Clamp(L.extraShells, 0, 4);
            weapons.autoBroadsideRange = baseAutoBroadside * L.autoRangeMul * (L.carronade ? 0.7f : 1f);
            weapons.autoChaseRange = baseAutoChase * L.autoRangeMul;
            weapons.extraShotChance = Mathf.Min(L.doubleShot, 0.8f);
            weapons.barrelThrow = Mathf.Min(L.barrelThrow, 3f);

            // A perfect trim (a x2 boost starting) reloads the broadsides; any trim boost can add damage.
            // Halfway between a good trim's boost and a perfect one's, as Sail Masters scale both (a fixed 1.9 let
            // good trims through from five Sail Masters on).
            bool boosted = captain.BoostMultiplier >= 1f + 0.75f * L.boostMul;
            if (boosted && !wasBoosted && L.trimReload && captain.IsLocal)
            {
                weapons.ReloadBroadsides();
                RunLog.PostLocal("Gust Gunners: broadsides reloaded", new Color(0.6f, 0.9f, 1f));
            }
            wasBoosted = boosted;
            weapons.damageBoost = captain.BoostMultiplier > 1.01f ? L.trimDamageMul : 1f;
        }

        float Regen(ShipLoadout L)
        {
            float r = 0f;
            if (Stormy) r += L.stormRegen;
            if (Night) r += L.nightRegen;
            if (captain.Health.Normalized < 0.5f) r += L.lowHullRegen;
            Vector3 p = transform.position;
            foreach (var c in Captain.All)
                if (c && !c.IsSunk && c.loadout.surgeon > 0f && (c == captain || Ballistics.FlatDistance(c.transform.position, p) < 120f))
                    r += c.loadout.surgeon;
            return r;
        }

        void OnKill(int count)
        {
            var L = captain.loadout;
            if (L.frenzyTime > 0f)
            {
                frenzyUntil = Time.time + L.frenzyTime;
                if (captain.IsLocal) RunLog.PostLocal("Bloodlust! Faster for a few seconds", new Color(1f, 0.45f, 0.35f));
            }
            if (Net.IsAuthority && L.cargoOnKill > 0)
            {
                int took = captain.AddCargo(L.cargoOnKill * count);
                if (took > 0) RunLog.PostFor(captain, $"+{took} cargo from the wreck", new Color(1f, 0.85f, 0.35f));
            }
        }

        void OnRammed(ShipController ship, Health other)
        {
            if (!captain || ship != captain.Ship || other == null) return;
            var L = captain.loadout;
            if (L.ramFire) Burning.Ignite(other, captain.Health);
            if (L.sparTorpedo > 0f && Time.time >= sparReadyAt) SparTorpedo(other, L.sparTorpedo);
            if (L.ramReload && weapons)
            {
                weapons.ReloadAll();
                if (captain.IsLocal) RunLog.PostLocal("Ram and Reload: every gun loaded", new Color(0.6f, 0.9f, 1f));
            }
        }

        float sparReadyAt;
        public const float SparRecharge = 10f;
        /// <summary>Spar Torpedo: the charge on the ram goes off against the rammed ship: six broadside balls' worth
        /// of damage (so it grows with the captain), then it takes <see cref="SparRecharge"/> s to fit a new one.</summary>
        void SparTorpedo(Health other, float strength)
        {
            sparReadyAt = Time.time + SparRecharge;
            // From the plain broadside ball: Carronades' bigger balls don't make the charge bigger.
            float ball = weapons ? weapons.broadsideDamage / (captain.loadout.carronade ? Captain.CarronadeDamage : 1f) : 10f;
            float dmg = ball * 6f * strength;
            Vector3 at = other.transform.position + Vector3.up;
            var hull = other.HullCollider;
            if (hull) at = hull.ClosestPoint(transform.position);
            FX.Explosion(at, 2.4f);
            FX.Splash(at, 2.4f);
            ShipCamera.Shake(at, 0.7f);
            other.TakeDamage(dmg, at, captain.Health, "torpedo");
            if (captain.IsLocal) RunLog.PostLocal("Spar Torpedo!", new Color(1f, 0.6f, 0.3f));
        }

        /// <summary>Dead Man's Chest: the sinking ship blows up. Everyone sees it; the host does the damage.</summary>
        void OnDied(Health h)
        {
            float dmg = captain ? captain.loadout.deathBlast : 0f;
            if (dmg <= 0f) return;
            Vector3 p = transform.position;
            FX.Explosion(p + Vector3.up * 2f, 3.2f);
            FX.Splash(p, 3f);
            Sfx.Play(Sfx.Kind.Explosion, p, 1f);
            if (!Net.IsAuthority) return;
            const float radius = 45f;
            var hit = new System.Collections.Generic.List<Health>();
            foreach (var col in Physics.OverlapSphere(p, radius, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                var t = Health.Of(col);
                if (t == null || t == h || t.IsDead || t.team == h.team || hit.Contains(t)) continue;
                hit.Add(t);
                float d = Mathf.Min(Ballistics.HullDistance(t, p), radius);   // nearest part of the hull
                t.TakeDamage(dmg * Mathf.Lerp(0.4f, 1f, Mathf.Clamp01(1f - d / radius)), p, h, "death blast");
            }
        }

        // ---------- damage (host) ----------

        /// <summary>True while thorns send a blow back (see <see cref="ModifyDamage"/>).</summary>
        static bool Reflecting;

        /// <summary>
        /// Host: every hit passes through here before armour. Hits dealt by a captain get that captain's
        /// conditional bonuses; hits taken by a captain get its dodges, wards, thorns and Second Wind.
        /// </summary>
        public static float ModifyDamage(Health victim, float amount, Vector3 point, Health source)
        {
            if (victim == null || amount <= 0f) return amount;

            var sp = source != null && source != victim && source.team != victim.team ? source.GetComponent<CaptainPerks>() : null;
            // Reflected thorns are the attacker's own blow coming back, not a shot of ours: no crits or damage perks.
            if (sp != null && sp.captain != null && !Reflecting) amount *= sp.OutgoingMul(victim, source);

            var vp = victim.GetComponent<CaptainPerks>();
            if (vp == null || vp.captain == null) return amount;
            var L = vp.captain.loadout;
            // Fire ticks aren't blows: they don't trip the ward, dodge or thorns.
            bool attack = source != null && source != victim && source.team != victim.team && !Burning.Ticking;

            // The host decides; the feedback goes to every machine (it used to show on the host's screen only).
            if (attack && L.dodge > 0f && Random.value < Mathf.Min(L.dodge, 0.5f))
            {
                BossEvents.Send(vp, victim, EvDodge, null, victim.transform.position);
                return 0f;
            }
            if (attack && L.wardInterval > 0f && Time.time >= vp.nextWard)
            {
                vp.nextWard = Time.time + Mathf.Max(5f, L.wardInterval);
                BossEvents.Send(vp, victim, EvWard, null, point);
                return 0f;
            }

            if (Night) amount *= L.nightTakenMul;
            if (vp.captain.Chased) amount *= L.chasedTakenMul;

            if (attack && L.thorns > 0f && !source.IsDead)
            {
                Reflecting = true;
                try { source.TakeDamage(amount * L.thorns, source.transform.position + Vector3.up * 3f, victim, "thorns"); }
                finally { Reflecting = false; }
            }

            // Second Wind: once a voyage, a blow that would sink us leaves some hull instead.
            if (L.secondWind > 0f && !vp.secondWindUsed && victim.CapHit(amount * victim.damageTakenMul, source) >= victim.Current)
            {
                vp.secondWindUsed = true;
                float target = victim.maxHealth * L.secondWind;
                if (target > victim.Current) victim.Heal(target - victim.Current);
                BossEvents.Send(vp, victim, EvSecondWind, null, vp.transform.position);
                RunLog.PostFor(vp.captain, "Second Wind! Still afloat", new Color(1f, 0.85f, 0.35f));
                return 0f;
            }
            return amount;
        }

        // Perk feedback sent from the host to everyone (kinds clear of the prize 200s and telegraph 220-224).
        const byte EvDodge = 230, EvWard = 231, EvSecondWind = 232, EvCrit = 233;

        public void OnBossEvent(byte kind, Health target, Vector3 pos)
        {
            switch (kind)
            {
                case EvDodge: FX.Splash(pos, 0.8f, true); break;
                case EvWard: FX.Sparkle(pos, 1.5f); break;
                case EvSecondWind: FX.LevelUp(transform, 6f, false); break;
                case EvCrit: FX.Sparkle(pos, 2f); break;
                default:
                    // Summon moves, should this ever be the first boss-event receiver on a captain's ship (Summons passes ours on).
                    if (kind >= Summons.EvFirst && kind <= Summons.EvLast) GetComponent<Summons>()?.OnBossEvent(kind, target, pos);
                    break;
            }
        }

        float OutgoingMul(Health victim, Health source)
        {
            var L = captain.loadout;
            float m = 1f;
            if (L.burningDamageMul != 1f && victim.GetComponent<Burning>()) m *= L.burningDamageMul;
            if (Stormy) m *= L.stormDamageMul;
            if (Night) m *= L.nightDamageMul;
            if (victim.Normalized < 0.3f) m *= L.executeMul;
            if (source.Normalized > 0.9f) m *= L.fullHullDamageMul;
            float d = Ballistics.FlatDistance(victim.transform.position, source.transform.position);
            if (d > 150f) m *= L.farDamageMul;
            else if (d < 60f) m *= L.nearDamageMul;
            m *= 1f + L.damagePerTrinket * L.trinketsWorn;
            if (L.warChest > 0f) m *= 1f + Mathf.Min(0.6f, L.warChest * Mathf.Floor(captain.Cargo / 25f));
            m *= 1f + Drums(source.transform.position);
            if (L.critChance > 0f && !Burning.Ticking && Random.value < L.critChance)
            {
                m *= 3f;
                Health.HitWasCrit = true;
                BossEvents.Send(this, source, EvCrit, null, victim.transform.position + Vector3.up * 4f);
            }
            return m;
        }

        /// <summary>War Drums: the beat of every captain within 150 m (this one too), up to +30%.</summary>
        static float Drums(Vector3 p)
        {
            float sum = 0f;
            foreach (var c in Captain.All)
                if (c && !c.IsSunk && c.loadout.warDrums > 0f && Ballistics.FlatDistance(c.transform.position, p) < 150f)
                    sum += c.loadout.warDrums;
            return Mathf.Min(sum, 0.3f);
        }

        /// <summary>Host, after a hit this captain dealt: Bilge Leeches repair a share of it.</summary>
        static void AfterHit(Health victim, float dealt, Vector3 point, Health source)
        {
            if (!Net.IsAuthority || victim == null || source == null || source == victim || dealt <= 0f || source.team == victim.team) return;
            var sp = source.GetComponent<CaptainPerks>();
            if (sp == null || sp.captain == null || sp.captain.loadout.lifesteal <= 0f) return;
            source.Heal(dealt * sp.captain.loadout.lifesteal);
        }
    }
}
