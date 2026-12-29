using System;
using System.Collections.Generic;
using UnityEngine;

namespace Naval
{
    /// <summary>
    /// A pirate captain and their ship for one run: XP and levels, the cargo hold, and the loadout
    /// (hull + cards + trinkets) applied to the ship's components.
    /// </summary>
    [RequireComponent(typeof(ShipBuilder), typeof(ShipController), typeof(Health))]
    public class Captain : MonoBehaviour
    {
        public static readonly List<Captain> All = new();

        public string displayName = "Captain";
        /// <summary>The captain this machine steers. Others are other players, mirrored here.</summary>
        public bool IsLocal { get; private set; }
        /// <summary>The network client that steers this captain (multiplayer).</summary>
        public ulong OwnerClientId { get; set; }
        /// <summary>Reached the haven and left the run (multiplayer clients hear this from the host).</summary>
        public bool Escaped { get; set; }

        // What this captain's player sees: their camera's offset from the ship (world axes), its yaw,
        // pitch and field of view. The local camera writes ours; the network fills in everyone else's,
        // so a sunk crewmate can watch exactly what this player is looking at.
        [System.NonSerialized] public Vector3 ViewOffset;
        [System.NonSerialized] public float ViewYaw, ViewPitch, ViewFov = 60f;
        [System.NonSerialized] public bool HasView;

        public void WriteView(System.IO.BinaryWriter w)
        {
            NetIO.Write(w, ViewOffset); w.Write(ViewYaw); w.Write(ViewPitch); w.Write(ViewFov);
        }

        public void ReadView(System.IO.BinaryReader r)
        {
            ViewOffset = NetIO.ReadV3(r); ViewYaw = r.ReadSingle(); ViewPitch = r.ReadSingle(); ViewFov = r.ReadSingle();
            HasView = true;
        }

        public static Captain Local
        {
            get
            {
                foreach (var c in All) if (c.IsLocal) return c;
                return null;
            }
        }
        public ShipLoadout loadout = new();

        public int Level { get; private set; } = 1;
        public float XP { get; private set; }
        public int PendingLevels { get; set; }
        /// <summary>Ships this captain landed the killing blow on this voyage (host counts, sent to all).</summary>
        public int Kills { get; set; }
        public int Cargo { get; private set; }
        public int Capacity => loadout.CargoCapacity;

        // ---------- kill streak ----------
        // Kills within StreakWindow seconds of the last one build a streak. The host pays it out (more XP and
        // cargo per kill); every machine follows it from the kill count, so the HUD shows it for clients too.

        /// <summary>Seconds a streak lasts after each kill.</summary>
        public const float StreakWindow = 6f;
        /// <summary>Kills in the current streak (0 when there is none).</summary>
        public int Streak { get; private set; }
        /// <summary>When the current streak breaks (Time.time).</summary>
        public float StreakUntil { get; private set; }
        /// <summary>The longest streak this voyage.</summary>
        public int BestStreak { get; private set; }
        /// <summary>A streak broke: captain, how long it was.</summary>
        public static event Action<Captain, int> StreakEnded;
        int streakSeenKills;

        /// <summary>XP multiplier on kills: +10% per kill in the streak after the first, up to +50%.</summary>
        public float StreakXpMul => Streak >= 2 ? 1f + Mathf.Min(0.1f * (Streak - 1), 0.5f) : 1f;
        /// <summary>Extra cargo per kill: from the third kill on, one more each, up to 8.</summary>
        public int StreakCargo => Streak >= 3 ? Mathf.Min(Streak - 2, 8) : 0;

        /// <summary>Catch up the streak with the kill count (the host calls it right after counting a kill).</summary>
        public void NoteKills()
        {
            int d = Kills - streakSeenKills;
            streakSeenKills = Kills;
            if (d <= 0) return;   // a new voyage resets the count
            Streak = Time.time < StreakUntil ? Streak + d : d;
            StreakUntil = Time.time + StreakWindow;
            if (Streak > BestStreak) BestStreak = Streak;
        }

        void UpdateStreak()
        {
            NoteKills();
            if (Streak > 0 && Time.time >= StreakUntil)
            {
                int was = Streak;
                Streak = 0;
                if (was >= 2) StreakEnded?.Invoke(this, was);
            }
        }
        /// <summary>Gentle at first (36, 54, 80, 114, 156...) so upgrades keep coming. Past level 10 it grows
        /// by a flat 30 a level instead of quadratically: playtesters found levels 10+ crawled. Past level 30 a
        /// quadratic term comes back: the 28 Dec run reached level 163 in 56 min (a level every 10 s at the end).
        /// 29 Dec: lowered about a third (level 30 at 16.7k XP, was 25.6k): the war came at level 28 after 49 min,
        /// with levels 12 to 27 spread over 37 minutes and few weapon cards.</summary>
        public float XPToNext => XPFor(Level);
        /// <summary>XP needed to go from <paramref name="level"/> to the next.</summary>
        public static float XPFor(int level)
        {
            if (level <= 10) return 36f + 14f * (level - 1) + 4f * (level - 1) * (level - 1);
            float late = Mathf.Max(0, level - 30);
            return 466f + 30f * (level - 10) + 5f * late * late;
        }

        /// <summary>Each level makes the guns hit harder and the hull a little stronger, so the numbers keep climbing.
        /// +4% a level up to 30, then +2%: unbounded +4% gave x7.5 damage by level 163 and enemies could not keep up.</summary>
        public float LevelDamageMul => 1f + 0.04f * Mathf.Min(Level - 1, 29) + 0.02f * Mathf.Max(0, Level - 30);
        public float LevelHealthMul => 1f + 0.02f * (Level - 1);
        public bool IsSunk => Health.IsDead;
        /// <summary>Speed multiplier from sail trimming, written by SailingSkill.</summary>
        public float BoostMultiplier { get; set; } = 1f;

        public Health Health { get; private set; }
        public ShipController Ship { get; private set; }
        public ShipBuilder Builder { get; private set; }
        public ShipWeapons Weapons { get; private set; }
        public CaptainPerks Perks { get; private set; }

        public event Action<Captain> LeveledUp;
        /// <summary>Any captain gained XP (after multipliers): captain, amount, reason, from sailing skill.</summary>
        public static event Action<Captain, float, string, bool> AnyXP;

        // Weapon numbers before any upgrades, so multipliers never stack on themselves.
        float baseBroadsideReload, baseChaseReload, baseSwivelReload, baseMortarReload;
        float baseBroadsideDamage, baseChaseDamage, baseSwivelDamage, baseMortarDamage, baseMortarRange;
        float baseRamDamage, baseRegen, baseBarrelReload = 6f;

        void Awake()
        {
            IsLocal = GetComponent<PlayerShipInput>() != null;
            Health = GetComponent<Health>();
            Ship = GetComponent<ShipController>();
            Builder = GetComponent<ShipBuilder>();
            Weapons = GetComponent<ShipWeapons>();
            if (!GetComponent<ShipAbility>()) gameObject.AddComponent<ShipAbility>();
            if (!GetComponent<Summons>()) gameObject.AddComponent<Summons>();
            if (Weapons)
            {
                baseBroadsideReload = Weapons.broadsideReload; baseChaseReload = Weapons.chaseReload;
                baseSwivelReload = Weapons.swivelReload; baseMortarReload = Weapons.mortarReload;
                baseBroadsideDamage = Weapons.broadsideDamage; baseChaseDamage = Weapons.chaseDamage;
                baseSwivelDamage = Weapons.swivelDamage; baseMortarDamage = Weapons.mortarDamage;
                // Patch 3 made the mortar a long-range weapon (older scenes saved the short 190 m).
                baseMortarRange = Mathf.Max(Weapons.mortarMaxRange, 380f);
                Weapons.mortarMinRange = Mathf.Max(Weapons.mortarMinRange, 50f);
                baseBarrelReload = Weapons.barrelReload;
            }
            baseRamDamage = Ship.ramDamagePerMps;
            baseRegen = Health.regenPerSecond;
            // Conditional card and trinket effects (storms, kills, auras, the helper serpent).
            Perks = GetComponent<CaptainPerks>();
            if (Perks == null) Perks = gameObject.AddComponent<CaptainPerks>();
            // Build the starting hull before the builder's own Start runs.
            ApplyLoadout(false, true);
        }

        void OnEnable() => All.Add(this);
        void OnDisable() => All.Remove(this);

        /// <summary>An enemy is close behind (checked a few times a second).</summary>
        public bool Chased { get; private set; }
        /// <summary>The nearest enemy behind, if any.</summary>
        public Health Chaser { get; private set; }
        /// <summary>Last Stand is active: hull below 35%.</summary>
        public bool Desperate { get; private set; }
        float nextChaseCheck;

        void Update()
        {
            if (Time.time >= nextChaseCheck) { nextChaseCheck = Time.time + 0.4f; CheckChased(); }
            UpdateStreak();

            // Cargo never slows the ship: only the loadout and trim boosts set its speed.
            // Wind (weather) adds up to ~12% speed; Running Wind adds speed while chased.
            float chase = Chased ? 1f + loadout.chasedSpeed : 1f;
            Ship.speedMultiplier = loadout.speedMul * BoostMultiplier * chase * (1f + 0.08f * WeatherDirector.Wind) * (Perks ? Perks.SpeedMul : 1f)
                * (TowedPrize.LocalTowing && IsLocal ? TowedPrize.TowSpeed : 1f);   // towing a prize is heavy work
            Ship.turnMultiplier = loadout.turnMul;

            bool desperate = loadout.lastStand && !IsSunk && Health.Normalized < 0.35f;
            if (desperate != Desperate)
            {
                Desperate = desperate;
                ApplyWeaponTimings();
                if (desperate && IsLocal) RunLog.PostLocal("Last Stand! Guns reload faster", new Color(1f, 0.5f, 0.3f));
            }
            Health.damageTakenMul = loadout.damageTakenMul * (Desperate ? 0.85f : 1f);
        }

        void CheckChased()
        {
            Chaser = null; Chased = false;
            if (Health == null || IsSunk) return;
            Vector3 p = transform.position, fwd = Ballistics.Flat(transform.forward).normalized;
            // A chaser is a ship astern, fairly close, that is actually closing in (or keeping pace)
            // on us: not a fort, nor a ship we just sailed past.
            var myRb = Ship ? Ship.Body : null;
            // Ships another machine simulates are kinematic puppets: their body reads zero, the puppet knows.
            Vector3 myV = Health.Puppet ? Ballistics.FlatVec(Health.Puppet.Velocity) : myRb ? Ballistics.FlatVec(myRb.linearVelocity) : Vector3.zero;
            float best = 150f;
            // Only AI ships can chase: walk their list with its cached parts, not every hull with GetComponents.
            foreach (var ai in EnemyShipAI.All)
            {
                var h = ai ? ai.Hull : null;
                if (h == null || h.IsDead || h.team == Health.team) continue;
                Vector3 to = Ballistics.FlatVec(h.transform.position - p);
                float d = to.magnitude;
                if (d >= best || d < 1f || Vector3.Dot(to / d, fwd) > -0.5f) continue;
                var rb = ai.Body;
                var pup = h.Puppet;
                Vector3 hv = pup ? Ballistics.FlatVec(pup.Velocity) : rb ? Ballistics.FlatVec(rb.linearVelocity) : Vector3.zero;
                if (Vector3.Dot(hv - myV, -to / d) < -0.5f) continue;   // falling behind: not chasing
                if (Vector3.Dot(hv, fwd) < 2f) continue;                // not even heading our way
                best = d; Chaser = h;
            }
            Chased = Chaser != null;
        }

        /// <summary>Re-time the guns (CaptainPerks calls this when a reload bonus starts or ends).</summary>
        public void RefreshWeaponTimings() => ApplyWeaponTimings();

        /// <summary>The ship's numbers for a loadout at this captain's level: what <see cref="ApplyLoadout"/> would set.
        /// The stats panel shows it for the real loadout and for a copy with a card on it. Reloads leave out the
        /// moment-to-moment effects (Last Stand, frenzy, being chased).</summary>
        public struct ShipStats
        {
            public float maxHull, regen, takenMul, speed, turn;
            public float broadside, chase, swivel, mortar, barrel;
            public float broadsideReload, chaseReload, swivelReload, mortarReload, barrelReload;
            public int cannonsPerSide, cargo;
        }

        public ShipStats StatsFor(ShipLoadout L)
        {
            var spec = L.Spec;
            float dmg = L.damageMul * LevelDamageMul, rl = L.reloadMul;
            return new ShipStats
            {
                maxHull = spec.health * L.healthMul * LevelHealthMul,
                regen = baseRegen + L.regen,
                takenMul = L.damageTakenMul,
                speed = spec.fullSail * L.speedMul,
                turn = spec.turnRate * L.turnMul,
                broadside = baseBroadsideDamage * dmg * (L.carronade ? CarronadeDamage : 1f), chase = baseChaseDamage * dmg,
                swivel = baseSwivelDamage * dmg, mortar = baseMortarDamage * dmg,
                barrel = (Weapons ? Weapons.barrelDamage : 18f) * dmg * L.barrelMul,
                broadsideReload = baseBroadsideReload * rl, chaseReload = baseChaseReload * rl,
                swivelReload = baseSwivelReload * rl, mortarReload = baseMortarReload * rl * L.mortarReloadMul,
                barrelReload = baseBarrelReload * rl * L.barrelReloadMul,
                cannonsPerSide = L.CannonsPerSide, cargo = L.CargoCapacity,
            };
        }

        /// <summary>Carronades: broadside damage multiplier, and how far their shot carries (see CaptainPerks).</summary>
        public const float CarronadeDamage = 1.7f, CarronadeReach = 0.84f;   // range goes with speed squared: 0.84 is about 30% shorter

        void ApplyWeaponTimings()
        {
            if (!Weapons) return;
            float m = loadout.reloadMul * (Desperate ? 0.65f : 1f) * (Perks ? Perks.ReloadMul : 1f);
            Weapons.broadsideReload = baseBroadsideReload * m;
            Weapons.chaseReload = baseChaseReload * m;
            Weapons.swivelReload = baseSwivelReload * m;
            Weapons.mortarReload = baseMortarReload * m * loadout.mortarReloadMul;
            Weapons.barrelReload = baseBarrelReload * m * loadout.barrelReloadMul;
        }

        // ---------- XP ----------

        /// <summary>This copy is another player's ship (multiplayer).</summary>
        public void MarkRemote(ulong owner)
        {
            IsLocal = false;
            OwnerClientId = owner;
            // A remote copy has no guns of its own, so its base gun numbers were never read. Every captain
            // starts on the same guns: take them from ours, so StatsFor (and the balance pass) see its real damage.
            var t = Local;
            if (t && t != this && !Weapons && t.baseBroadsideDamage > 0f)
            {
                baseBroadsideReload = t.baseBroadsideReload; baseChaseReload = t.baseChaseReload;
                baseSwivelReload = t.baseSwivelReload; baseMortarReload = t.baseMortarReload;
                baseBroadsideDamage = t.baseBroadsideDamage; baseChaseDamage = t.baseChaseDamage;
                baseSwivelDamage = t.baseSwivelDamage; baseMortarDamage = t.baseMortarDamage;
                baseMortarRange = t.baseMortarRange; baseBarrelReload = t.baseBarrelReload;
                BaseMortarShells = t.Weapons ? t.Weapons.mortarShells : 3;
            }
        }

        /// <summary>Mortar shells per salvo, for a remote copy that has no guns (see <see cref="MarkRemote"/>).</summary>
        public int BaseMortarShells { get; private set; } = 3;

        public void AddXP(float amount, string reason, bool skill = false)
        {
            if (amount <= 0f || IsSunk) return;
            // Clients earn skill XP by sailing; the host keeps the books.
            if (Net.IsClient) { if (IsLocal) NetSession.ClientXP(amount, reason, skill); return; }
            if (skill) amount *= loadout.skillXpMul;
            amount *= loadout.xpMul;
            XP += amount;
            AnyXP?.Invoke(this, amount, reason, skill);
            RunLog.PostFor(this, $"+{Num.Show(amount)} XP  {reason}", new Color(1f, 0.85f, 0.35f));
            while (XP >= XPToNext)
            {
                XP -= XPToNext;
                Level++;
                PendingLevels++;
                RunLog.PostFor(this, $"LEVEL {Level}!  Upgrade ready", new Color(0.5f, 1f, 0.6f));
                ApplyLoadout(false, false);
                LeveledUp?.Invoke(this);
                LevelUpFx();
            }
        }

        float lastLevelFx = -99f;

        /// <summary>The HUD plays this captain's level-up burst itself, when its XP gauge blows (a beat after
        /// the level is earned), so the glints, flash and sound land with it.</summary>
        public bool HudLevelFx { get; set; }

        void LevelUpFx()
        {
            if (!HudLevelFx) PlayLevelUpFx();
        }

        /// <summary>Gold glints and a flash round the ship (once, however many levels land together).</summary>
        public void PlayLevelUpFx()
        {
            if (IsSunk || Time.time - lastLevelFx < 0.5f) return;   // several levels at once: one burst
            lastLevelFx = Time.time;
            var b = GetComponent<ShipBuilder>();
            FX.LevelUp(transform, b ? b.beam * 0.7f : 5f, IsLocal);
        }

        public void NetWrite(System.IO.BinaryWriter w)
        {
            w.Write(XP); w.Write((short)Level); w.Write((short)PendingLevels); w.Write((short)Cargo); w.Write(Escaped); w.Write((short)Kills);
        }

        public void NetRead(System.IO.BinaryReader r)
        {
            XP = r.ReadSingle();
            int level = r.ReadInt16();
            PendingLevels = r.ReadInt16();
            Cargo = r.ReadInt16();
            bool escaped = r.ReadBoolean();
            Kills = r.ReadInt16();
            if (level > Level) { Level = level; ApplyLoadout(false, false); LeveledUp?.Invoke(this); LevelUpFx(); }
            Level = level;
            if (escaped && !Escaped && IsLocal) Ship.controlsEnabled = false;
            Escaped = escaped;
        }

        // ---------- cargo ----------

        /// <summary>Takes as much as fits; returns how much was taken.</summary>
        public int AddCargo(int amount)
        {
            int take = Mathf.Clamp(amount, 0, Capacity - Cargo);
            Cargo += take;
            return take;
        }

        /// <summary>Empties the hold (on sinking or delivery) and returns what was in it.</summary>
        public int TakeAllCargo()
        {
            int c = Cargo;
            Cargo = 0;
            return c;
        }

        // ---------- loadout ----------

        /// <summary>Push the loadout onto the ship. <paramref name="rebuild"/> regenerates the model
        /// (needed when guns, fittings or the hull change).</summary>
        public void ApplyLoadout(bool rebuild, bool fillHealth)
        {
            var L = loadout;
            var spec = L.Spec;

            Builder.length = spec.length; Builder.beam = spec.beam;
            Builder.freeboard = spec.freeboard; Builder.draft = spec.draft;
            Builder.mastCount = spec.masts; Builder.mastHeight = spec.mastHeight;
            Builder.cannonsPerSide = L.CannonsPerSide;
            Builder.chaseCannons = L.HasChase;
            Builder.swivelGuns = L.HasSwivels;
            Builder.mortar = L.HasMortar;
            Builder.ram = L.ram;
            Builder.barrels = L.HasBarrels;
            if (rebuild && Builder.IsBuilt)
            {
                Builder.Rebuild();
                var buoy = GetComponent<ShipBuoyancy>();
                if (buoy) buoy.GeneratePoints();
            }

            var rb = GetComponent<Rigidbody>();
            if (rb) rb.mass = spec.mass;

            Ship.sailSpeeds = new[] { 0f, spec.halfSail, spec.fullSail };
            Ship.turnRate = spec.turnRate;
            Ship.ramDamagePerMps = baseRamDamage * L.ramMul;

            Health.SetMaxHealth(spec.health * L.healthMul * LevelHealthMul, fillHealth);
            Health.regenPerSecond = baseRegen + L.regen;
            Health.damageTakenMul = L.damageTakenMul;

            if (Weapons)
            {
                ApplyWeaponTimings();
                float dmg = L.damageMul * LevelDamageMul;
                Weapons.broadsideDamage = baseBroadsideDamage * dmg * (L.carronade ? CarronadeDamage : 1f);
                Weapons.chaseDamage = baseChaseDamage * dmg;
                Weapons.swivelDamage = baseSwivelDamage * dmg;
                Weapons.mortarDamage = baseMortarDamage * dmg;
                Weapons.barrelDamageMul = dmg * L.barrelMul;
                Weapons.hasBarrels = L.HasBarrels;
                Weapons.barrelKinds = L.barrelKinds;
                Weapons.clusterMortar = L.clusterMortar;
                Weapons.barrelsPerDrop = L.barrelsPerDrop;
                Weapons.mortarMaxRange = baseMortarRange * L.mortarRangeMul;
                Weapons.fireShot = L.fireShot;
                Weapons.autoBroadside = L.autoBroadside;
                Weapons.autoChase = L.autoChase && L.HasChase;
                Weapons.autoSwivel = L.autoSwivel && L.HasSwivels;
                Weapons.autoMortar = L.autoMortar && L.HasMortar;
                Weapons.spotRange = L.spotRange;
                Weapons.chainShot = L.chainShot;
                Weapons.carronade = L.carronade;
                Weapons.harpoon = L.harpoon && L.HasChase;
                Weapons.rockets = L.rockets && L.HasSwivels;
            }
        }
    }
}
