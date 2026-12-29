using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Naval
{
    /// <summary>
    /// Enemy captain. Patrols round a guard point until a pirate comes in range, then fights the way
    /// its navy does:
    /// - Eagle: works round behind you and fires into your stern, keeping out of your broadsides.
    /// - Lion: sails straight at you, then slugs it out broadside to broadside at close range.
    /// - Rhino: charges to ram, breaks away, and comes round to ram again.
    /// - Merchant: runs.
    /// - Ambush (Crocodile): drifts with sails furled until you come close, then lunges.
    /// - Snipe (Tortoise, Crane, Giraffe): holds off at long range with mortars and chase guns.
    /// - Circle (Cat): circles you at middling range, swivels blazing.
    /// - Trap (Spider): runs ahead of you dropping barrels in your path.
    /// - Sting (Scorpion): keeps its stern to you and lobs shells from its tail.
    /// - Dazzle (Peacock): circles, and bursts swivel fire all round when hit (NavyTraits).
    /// - Pinch (Crab): comes right alongside; the claws bite (NavyTraits).
    /// - Hunt (Shark): picks the weakest pirate from far off, circles in, rams when they're bleeding.
    /// - Burn (Dragon): brawls with fire shot; breathes fire up close (NavyTraits).
    /// - Pack (Penguin): follows its flock in line and fires on the same beat.
    /// - Breach (Whale): rams; its spout throws you aside (NavyTraits).
    /// - Skirmish (Dolphin): zigzags at swivel range.
    /// - Lance (Narwhal): backs off, lines up and charges at a sprint with its tusk.
    /// - Pounce (Sabertooth): lies low until it's behind you, then springs.
    /// - Ink (Octopus): squirts ink when hurt (NavyTraits) and slips away for a while.
    /// - Puff (Pufferfish): brawls close; puffs up when hurt (NavyTraits).
    /// Every ship also uses whatever extra guns it rolled (swivels, mortar, chase guns, barrels); how sharp
    /// its gunners are follows the difficulty curve (RunDirector.ApplyShape).
    /// During a run the <see cref="AttackDirector"/> decides which ships may attack: the rest wait in
    /// Standby, holding off 220-320 m without firing, ramming or using tricks.
    /// Sinks when destroyed.
    /// </summary>
    [RequireComponent(typeof(ShipController), typeof(ShipBuilder), typeof(Health))]
    public class EnemyShipAI : MonoBehaviour
    {
        public Navy navy = Navy.Lion;
        public ShipSize size = ShipSize.Medium;
        public Tactic tactic = Tactic.Duel;

        [Header("Extra weapons (whatever the builder fitted)")]
        public float swivelReload = 2.6f, swivelDamage = 5f, swivelRange = 110f;
        public float mortarReload = 11f, mortarDamage = 12f, mortarRadius = 9f, mortarRangeMin = 60f, mortarRangeMax = 300f;
        public float chaseReload = 5f, chaseDamage = 6f, chaseRange = 230f;
        public float barrelReload = 9f, barrelDamage = 16f, barrelRange = 110f;

        /// <summary>How many extra weapon types this ship carries (worth more XP).</summary>
        public int ExtraWeapons
        {
            get
            {
                var b = builder ? builder : GetComponent<ShipBuilder>();
                if (b == null) return 0;
                return (b.swivelGuns ? 1 : 0) + (b.mortar ? 1 : 0) + (b.chaseCannons ? 1 : 0) + (b.barrels ? 1 : 0);
            }
        }

        [Header("Engagement")]
        public float engageRange = 280f;
        public float preferredRange = 80f;
        public float fireRangeMin = 25f, fireRangeMax = 210f;
        public float broadsideReload = 7f;
        public float damagePerBall = 5f;
        public float cannonSpeed = 80f;
        public float inaccuracyDeg = 3f;
        [Tooltip("Chance that a whole volley is badly aimed.")]
        [Range(0f, 1f)] public float wildVolleyChance = 0.35f;
        public float fireArc = 22f;
        public float sinkRemoveTime = 18f;

        [Header("Patrol")]
        [Tooltip("Where this ship patrols when it has no target (its convoy, fort or patrol area).")]
        public Vector3 guardPoint;
        public float guardRadius = 160f;
        public bool hasGuardPoint;
        /// <summary>Tutorial practice target: sits still and never fires.</summary>
        [HideInInspector] public bool dummy;
        /// <summary>A captured prize on a tow chain: <see cref="TowedPrize"/> steers it, not this captain.</summary>
        [HideInInspector] public bool towed;
        /// <summary>Escort raiders: make for this ship (the prize) to cut its tow chain, firing at pirates on the way.</summary>
        [HideInInspector] public Transform cutTarget;
        /// <summary>Besiegers: circle this ship (Tortuga) and fire broadsides at it, unless a pirate comes close.</summary>
        [HideInInspector] public Transform siegeTarget;
        const float SiegeRange = 95f;
        bool sieging;

        // ---------- attack director ----------
        public enum AttackMode : byte { Patrol, Standby, Active }
        /// <summary>Set by the attack director. Without a director (menus, old scenes) every ship is Active.</summary>
        public AttackMode Mode { get; private set; } = AttackMode.Active;
        /// <summary>The captain the director let this ship attack.</summary>
        [System.NonSerialized] public Captain Assigned;
        /// <summary>Threat cost (balance pass 5.1): budget it takes and the attack tokens it uses.</summary>
        [System.NonSerialized] public float ThreatCost = 1f;
        [System.NonSerialized] public float ActiveSince = -99f, DemotedAt = -99f, LastFired = -99f;
        /// <summary>An ambient ship (patrol, pack, pursuer, raider): its cost is refunded when it goes.</summary>
        [System.NonSerialized] public bool Ambient;
        float lastWarnAt = -99f;
        /// <summary>The captain who last hit this ship, and when (the director lets those ships attack first).</summary>
        [System.NonSerialized] public Captain LastHitBy;
        [System.NonSerialized] public float LastHitAt = -99f;

        /// <summary>Director: a captain shot this ship; it turns on them now.</summary>
        public void Provoke(Captain c)
        {
            if (c == null || c.IsSunk || c.Escaped) return;
            target = c;
            nextRetarget = Time.time + 1.5f;
        }

        /// <summary>The director never manages these: merchants run, bosses always fight, Tortuga and the
        /// prize are on the pirates' side, and the tutorial dummy sits still.</summary>
        public bool Exempt => navy is Navy.Merchant or Navy.Tortuga or Navy.Pirate || Threat.IsMonster(navy) || towed || dummy;
        /// <summary>One of the pirates' own NPC ships: hunts the nearest enemy ship, never a captain.</summary>
        public bool PirateAlly => navy == Navy.Pirate;
        /// <summary>Fleet Support: when this ally's time is up (Time.time; below 0 = stays). It then sails off and is gone.</summary>
        [System.NonSerialized] public float leaveAt = -1f;
        float nextAllyScan;
        int stationSlot = -1;
        public bool IsBoss => Threat.IsMonster(navy);
        public bool Managed => AttackDirector.Instance != null && AttackDirector.Instance.isActiveAndEnabled && !Exempt;
        /// <summary>The captain this ship would fight (nearest in range, sticky once committed).</summary>
        public Captain Candidate => target;
        /// <summary>Heading for the prize or laying siege to Tortuga, with no pirate close: the ally token pool.</summary>
        public bool AllyFocus => AllyTarget != null && !Provoked;
        /// <summary>The pirates' ally this ship is after: the prize (raiders) or Tortuga (besiegers).</summary>
        public Transform AllyTarget => cutTarget != null ? cutTarget : siegeTarget != null && siegeTarget.GetComponent<Tortuga>() != null ? siegeTarget : null;
        /// <summary>A captain has hit this ship lately: an ally-hunter turns on them, and goes back to the ally
        /// once they've left it alone for <see cref="ProvokeMemory"/> seconds. Coming close is not enough.</summary>
        public bool Provoked => LastHitBy != null && !LastHitBy.IsSunk && !LastHitBy.Escaped && Time.time - LastHitAt < ProvokeMemory;
        const float ProvokeMemory = 15f;
        // This frame's ally to shoot at (Tortuga or the prize), or null when shooting at a pirate.
        Transform allyAim;
        /// <summary>A rival or ghost hunter fighting a monster or the navy: outside the system until a pirate comes close.</summary>
        public bool FightingOthers => siegeTarget != null && !PirateNear && siegeTarget.GetComponent<Tortuga>() == null;
        public bool PirateNear => target != null && !target.IsSunk && !target.Escaped && Vector3.Distance(target.transform.position, transform.position) < 130f;
        /// <summary>Mid-charge, mid-ram or showing a warning: never demoted now.</summary>
        public bool Telegraphing => Charging || (ramWarned && Time.time - ramWarnAt < 6f) || pounceUntil > Time.time || Time.time - lastWarnAt < ShipTelegraph.BroadsideWindup + 0.5f;
        public bool Lancing => Time.time < lanceUntil;
        public float EngageRange => engageRange;

        /// <summary>Director: change state. The standby pennant shows on every machine.</summary>
        public void SetMode(AttackMode m, Captain assigned)
        {
            Assigned = m == AttackMode.Active ? assigned : null;
            if (m == Mode) return;
            if (m == AttackMode.Active) ActiveSince = Time.time;
            if (Mode == AttackMode.Active && m != AttackMode.Active) DemotedAt = Time.time;
            bool wasStandby = Mode == AttackMode.Standby;
            Mode = m;
            if (m == AttackMode.Standby && ramWarned) { ramWarned = false; if (tele) tele.Warn(ShipTelegraph.EvRamEnd, null); }
            if (m != AttackMode.Active) { lanceUntil = 0f; ramming = false; }
            if (tele && (wasStandby || m == AttackMode.Standby)) tele.Warn(m == AttackMode.Standby ? ShipTelegraph.EvStandby : ShipTelegraph.EvActive, null);
        }

        public static int Sunk { get; private set; }
        public static readonly List<EnemyShipAI> All = new();
        static int nextUid;
        readonly int uid = ++nextUid;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Sunk = 0; All.Clear(); }

        void OnEnable() => All.Add(this);
        void OnDisable() => All.Remove(this);

        /// <summary>Broadside shots set ships on fire (Dragon).</summary>
        [HideInInspector] public bool fireShot;
        /// <summary>Extra speed set by something else (the Leviathan swims faster under water).</summary>
        [HideInInspector] public float speedBoost = 1f;
        /// <summary>True while charging or pouncing (others steer round us less).</summary>
        public bool Charging => Time.time < lanceUntil || Time.time < pounceUntil || ramming;
        /// <summary>Lying in wait: no shooting yet (Sabertooth).</summary>
        public bool Lurking => tactic == Tactic.Pounce && !pounced;

        ShipController ship;
        /// <summary>This ship's hull and rigidbody, cached for others' per-frame scans.</summary>
        public Health Hull => health;
        public Rigidbody Body => ship ? ship.Body : null;
        ShipBuilder builder;
        ShipTelegraph tele;
        bool ramWarned;
        float ramWarnAt;
        Health health;
        ShipBuoyancy buoyancy;
        Captain target;
        Vector3 wanderTarget;
        float nextLeft, nextRight, deathTime, nextRetarget, nextSwivel, nextMortar, nextChase, nextBarrel;
        bool sprung;   // Ambush: has lunged
        // Rhino state
        float breakAwayUntil, lastRamCheck;
        // Lance, Pounce, Ink, Hunt state
        float lanceUntil, pounceUntil, inkUntil, lastHealth = 1f;
        bool pounced, ramming;

        void Start()
        {
            ship = GetComponent<ShipController>();
            builder = GetComponent<ShipBuilder>();
            tele = GetComponent<ShipTelegraph>();
            health = GetComponent<Health>();
            buoyancy = GetComponent<ShipBuoyancy>();
            builder.EnsureBuilt();
            if (!hasGuardPoint) { guardPoint = transform.position; hasGuardPoint = true; }
            // Under the director a new ship waits for a token (and then its first-shot delay) before it attacks.
            if (Net.IsAuthority && Managed) Mode = AttackMode.Patrol;
            health.Died += OnDied;
            health.Damaged += (_, _) => { if (navy == Navy.Merchant) engageRange = Mathf.Max(engageRange, 400f); };
            nextLeft = Time.time + Random.Range(2f, 5f);
            nextRight = Time.time + Random.Range(2f, 5f);
            nextSwivel = Time.time + Random.Range(1f, 3f);
            nextMortar = Time.time + Random.Range(4f, 8f);
            nextChase = Time.time + Random.Range(2f, 5f);
            nextBarrel = Time.time + Random.Range(3f, 6f);
            PickWander();
        }

        void OnDied(Health h)
        {
            deathTime = Time.time;
            if (health.team != 0) Sunk++;   // Tortuga, the escort prize and Fleet Support allies are on our side
            ship.controlsEnabled = false;
            if (buoyancy) buoyancy.Sink();
            FX.Explosion(transform.position + Vector3.up * 3f, 2.2f);
            var b = GetComponent<ShipBuilder>();
            FX.ShipSinks(transform.position, b ? b.length : 30f, b ? b.beam : 8f);
        }

        void PickWander()
        {
            Vector2 r = Random.insideUnitCircle * guardRadius;
            wanderTarget = guardPoint + new Vector3(r.x, 0f, r.y);
        }

        Captain FindTarget()
        {
            if (PirateAlly) return null;   // pirates never turn on a captain
            Captain best = null;
            float bestD = engageRange;
            // Sharks smell blood: they go for the most damaged pirate in range, not the nearest.
            float bestHurt = 2f;
            foreach (var c in Captain.All)
            {
                if (c.IsSunk || c.Escaped) continue;   // safe in the haven: not a target any more
                float d = Vector3.Distance(c.transform.position, transform.position);
                if (tactic == Tactic.Hunt)
                {
                    float hurt = c.Health ? c.Health.Normalized : 1f;
                    if (d < engageRange && hurt < bestHurt) { bestHurt = hurt; best = c; }
                }
                else if (d < bestD) { bestD = d; best = c; }
            }
            return best;
        }

        void Update()
        {
            if (health.IsDead)
            {
                if (Time.time - deathTime > sinkRemoveTime) Destroy(gameObject);
                return;
            }
            if (!Net.IsAuthority) return;
            if (dummy) { ship.sailLevel = 0; ship.steerInput = 0f; return; }
            if (towed) return;
            if (PirateAlly && AllyTick()) return;

            if (Time.time >= nextRetarget || (target && (target.IsSunk || target.Escaped)))
            {
                nextRetarget = Time.time + 1.5f;
                // Keep chasing a target a bit beyond engage range once committed.
                if (Mode == AttackMode.Active && Assigned != null && !Assigned.IsSunk && !Assigned.Escaped && Managed
                    && Vector3.Distance(Assigned.transform.position, transform.position) <= Mathf.Max(engageRange * 1.4f, 450f))
                    target = Assigned;   // the director's choice holds while this ship is attacking
                else if (target == null || target.IsSunk || target.Escaped || Vector3.Distance(target.transform.position, transform.position) > engageRange * 1.4f)
                    target = FindTarget();
            }

            Vector3 pos = transform.position;
            Vector3 fwd = Ballistics.Flat(transform.forward);
            Vector3 right = Vector3.Cross(Vector3.up, fwd);
            Vector3 desired;
            int sail;
            ramming = false;   // Hunt sets it again each frame it still applies (a lost target used to leave it on)

            // Besiegers pound their target, turning on a pirate only when one comes close. Decided before
            // the pirate's guns are tried, so a volley never fires at the pirate but aims at the siege target.
            if (siegeTarget != null && siegeTarget.TryGetComponent(out Health sh) && sh.IsDead) siegeTarget = null;   // their foe is sunk
            if (cutTarget != null && cutTarget.TryGetComponent(out Health ch) && ch.IsDead) cutTarget = null;   // the prize is sunk: stop shelling the wreck
            bool pirateNear = target != null && !target.IsSunk && !target.Escaped && Vector3.Distance(target.transform.position, pos) < 130f;
            // Ally hunters (Tortuga's besiegers, the prize's raiders) ignore pirates who only come close:
            // they turn on a pirate who shoots them. Rivals and ghost hunters still turn on anyone near.
            var ally = AllyTarget;
            bool distracted = ally != null ? Provoked : pirateNear;
            if (ally != null && Provoked && target != LastHitBy) target = LastHitBy;
            sieging = siegeTarget != null && !distracted;
            allyAim = sieging ? siegeTarget : cutTarget != null && !Provoked ? cutTarget : null;

            // The attack director: a ship without a token waits in standby (no guns, no rams, no tricks), and a
            // newly active one holds its fire a moment so the player can see it coming.
            bool managed = Managed;
            bool allyFocus = managed && AllyFocus;
            bool outside = managed && sieging && !allyFocus;
            bool standby = managed && !outside && Mode != AttackMode.Active && (target != null || allyFocus);
            bool holdFire = managed && !outside && Mode == AttackMode.Active && Time.time - ActiveSince < BalanceConfig.I.firstShotDelay;

            if (standby)
            {
                Transform focus = allyFocus ? (cutTarget != null ? cutTarget : siegeTarget) : target.transform;
                if (tactic == Tactic.Ink && Time.time < inkUntil)
                {
                    // The octopus's escape beats the director while it runs.
                    Vector3 away = Ballistics.Flat(pos - focus.position);
                    desired = Ballistics.Flat(away + right * 0.6f); sail = 2;
                }
                else Standby(pos, focus, out desired, out sail);
                ship.speedMultiplier = speedBoost;
                desired = Avoid(pos, fwd, desired);
                float sang = Vector3.SignedAngle(fwd, desired, Vector3.up);
                ship.steerInput = Mathf.Clamp(sang / 25f, -1f, 1f);
                ship.sailLevel = Mathf.Min(sail, ship.MaxSailLevel);
                return;
            }

            if (target != null)
            {
                Vector3 toP = target.transform.position - pos;
                toP.y = 0f;
                float dist = Mathf.Max(toP.magnitude, 0.01f);
                Vector3 dirP = toP / dist;
                switch (tactic)
                {
                    case Tactic.Stern: Eagle(pos, dirP, dist, right, out desired, out sail); break;
                    case Tactic.Ram: Rhino(pos, dirP, dist, out desired, out sail); break;
                    case Tactic.Flee: desired = Ballistics.Flat(-dirP + right * 0.3f); sail = 2; break;
                    case Tactic.Ambush: Ambush(dirP, dist, right, out desired, out sail); break;
                    case Tactic.Snipe: Snipe(dirP, dist, right, out desired, out sail); break;
                    case Tactic.Circle: desired = Circle(dirP, dist, right, preferredRange); sail = dist > preferredRange * 2f ? 2 : 1; break;
                    case Tactic.Trap: Trap(pos, dirP, dist, out desired, out sail); break;
                    case Tactic.Sting: Sting(dirP, dist, right, out desired, out sail); break;
                    case Tactic.Dazzle: desired = Circle(dirP, dist, right, preferredRange); sail = dist > preferredRange * 2f ? 2 : 1; break;
                    case Tactic.Hunt: Hunt(pos, dirP, dist, right, out desired, out sail); break;
                    case Tactic.Pack: Pack(pos, dirP, dist, right, out desired, out sail); break;
                    case Tactic.Breach: Rhino(pos, dirP, dist, out desired, out sail); break;
                    case Tactic.Skirmish: Skirmish(dirP, dist, right, out desired, out sail); break;
                    case Tactic.Lance: Lance(pos, dirP, dist, right, fwd, out desired, out sail); break;
                    case Tactic.Pounce: Pounce(pos, dirP, dist, right, out desired, out sail); break;
                    case Tactic.Ink: Ink(dirP, dist, right, out desired, out sail); break;
                    default: Lion(dirP, dist, right, out desired, out sail); break;   // Duel, Pinch, Burn, Puff
                }
                if (!Lurking && allyAim == null && !holdFire) TryFire(dist, dirP, right);
                if (!Lurking && allyAim == null && !holdFire) TryExtraWeapons(dist, dirP, fwd);
            }
            else
            {
                if ((wanderTarget - pos).sqrMagnitude < 40f * 40f) PickWander();
                desired = Ballistics.Flat(wanderTarget - pos);
                sail = 1;
            }

            // Raiders go for the prize's chain, whatever pirate they're shooting at.
            if (cutTarget != null)
            {
                Vector3 toPrize = Ballistics.FlatVec(cutTarget.position - pos);   // FlatVec: Flat() is normalised
                if (toPrize.magnitude > 30f) { desired = toPrize.normalized; sail = 2; }
                else
                {
                    // Alongside: hold a spot off its beam and match its course and speed.
                    Vector3 pf = Ballistics.Flat(cutTarget.forward).normalized;
                    Vector3 side = Vector3.Cross(Vector3.up, pf);
                    if (Vector3.Dot(side, pos - cutTarget.position) < 0f) side = -side;
                    Vector3 toSpot = Ballistics.FlatVec(cutTarget.position + side * 14f + pf * 4f - pos);
                    desired = (pf + toSpot * 0.08f).normalized;
                    var prb = cutTarget.GetComponent<Rigidbody>();
                    float prizeSpeed = prb ? Ballistics.FlatVec(prb.linearVelocity).magnitude : 0f;
                    sail = prizeSpeed > 9f ? 2 : prizeSpeed > 2f || toSpot.magnitude > 12f ? 1 : 0;
                }
                // Unprovoked, the raiders' guns are on the prize too.
                if (allyAim == cutTarget && !holdFire)
                {
                    float dp = Mathf.Max(toPrize.magnitude, 0.01f);
                    TryFire(dp, toPrize / dp, right);
                }
            }

            if (sieging)
            {
                {
                    Vector3 toS = Ballistics.FlatVec(siegeTarget.position - pos);   // FlatVec: Flat() is normalised
                    float ds = Mathf.Max(toS.magnitude, 0.01f);
                    Vector3 dirS = toS / ds;
                    desired = Circle(dirS, ds, right, SiegeRange);
                    sail = ds > SiegeRange * 2f ? 2 : 1;
                    if (!holdFire) TryFire(ds, dirS, right);
                }
            }

            // Sprints: the narwhal's charge and the sabertooth's pounce.
            ship.speedMultiplier = (Time.time < lanceUntil ? 1.45f : Time.time < pounceUntil ? 1.35f : 1f) * speedBoost;
            desired = Avoid(pos, fwd, desired);
            float ang = Vector3.SignedAngle(fwd, desired, Vector3.up);
            ship.steerInput = Mathf.Clamp(ang / 25f, -1f, 1f);
            ship.sailLevel = Mathf.Min(sail, ship.MaxSailLevel);
        }

        // ---------- pirate allies ----------

        /// <summary>A pirate ally picks the nearest enemy ship to lay into (as a siege target); with none about it keeps
        /// station off the nearest captain. Fleet Support ships sail off when their time is up. Returns true when it has
        /// steered this frame itself.</summary>
        bool AllyTick()
        {
            Vector3 pos = transform.position;
            Captain lead = null;
            float leadD = float.MaxValue;
            foreach (var c in Captain.All)
            {
                if (c == null || c.IsSunk || c.Escaped) continue;
                float d = Ballistics.FlatDistance(c.transform.position, pos);
                if (d < leadD) { leadD = d; lead = c; }
            }
            if (leaveAt > 0f && Time.time >= leaveAt)
            {
                // Time's up: away from the crew at full sail, and gone once out of sight (or after half a minute).
                siegeTarget = null;
                Vector3 away = lead ? Ballistics.Flat(pos - lead.transform.position) : Ballistics.Flat(transform.forward);
                Steer(pos, away, 2);
                if (Time.time - leaveAt > 30f || leadD > 700f) Destroy(gameObject);
                return true;
            }
            if (Time.time >= nextAllyScan || (siegeTarget != null && siegeTarget.TryGetComponent(out Health dead) && dead.IsDead))
            {
                nextAllyScan = Time.time + 1.5f;
                Health best = null;
                float bestD = 1400f;
                foreach (var h in Health.All)
                {
                    if (h == null || h.IsDead || h.team == 0) continue;   // not GhostVeil.Hidden: that is what this machine's camera sees
                    float d = Ballistics.FlatDistance(h.transform.position, pos);
                    // Lean towards ships near a captain: the allies come to the crew's aid first.
                    if (lead && Ballistics.FlatDistance(h.transform.position, lead.transform.position) < 350f) d *= 0.6f;
                    if (d < bestD) { bestD = d; best = h; }
                }
                siegeTarget = best ? best.transform : null;
            }
            if (siegeTarget != null) return false;   // the usual siege: circle it and fire
            // Nothing to fight: keep station off the nearest captain's quarter.
            if (lead == null) { Steer(pos, Ballistics.Flat(transform.forward), 0); return true; }
            Vector3 lp = lead.transform.position, lf = Ballistics.Flat(lead.transform.forward);
            if (stationSlot < 0) stationSlot = Random.Range(0, 10);
            float side = (stationSlot & 1) == 0 ? 1f : -1f;
            Vector3 spot = lp - lf * 60f + Vector3.Cross(Vector3.up, lf) * side * (70f + (stationSlot / 2) * 22f);
            Vector3 to = Ballistics.FlatVec(spot - pos);
            Steer(pos, to.magnitude > 25f ? to.normalized : lf, to.magnitude > 120f ? 2 : 1);
            return true;
        }

        void Steer(Vector3 pos, Vector3 desired, int sail)
        {
            Vector3 fwd = Ballistics.Flat(transform.forward);
            ship.speedMultiplier = speedBoost;
            desired = Avoid(pos, fwd, desired);
            float ang = Vector3.SignedAngle(fwd, desired, Vector3.up);
            ship.steerInput = Mathf.Clamp(ang / 25f, -1f, 1f);
            ship.sailLevel = Mathf.Min(sail, ship.MaxSailLevel);
        }

        // ---------- navy behaviours ----------

        /// <summary>Standby: hold 220-320 m off the focus, sailing alongside at half sail; close the gap at full sail
        /// when left behind. It never runs from a captain who closes in.</summary>
        void Standby(Vector3 pos, Transform focus, out Vector3 desired, out int sail)
        {
            var ring = BalanceConfig.I.standbyRing;
            Vector3 to = Ballistics.FlatVec(focus.position - pos);
            float d = Mathf.Max(to.magnitude, 0.01f);
            Vector3 dir = to / d;
            Vector3 heading = Ballistics.Flat(focus.forward);
            if (d < ring.x)
            {
                // Too close: never run. Sail alongside at half sail, so a captain who comes for it can catch it,
                // shoot it and make it fight (fleeing at full sail kept target guards out of reach for good).
                desired = Ballistics.Flat(heading - dir * 0.15f);
                sail = 1;
            }
            else if (d > ring.y)
            {
                desired = Ballistics.Flat(dir + heading * 0.3f);
                sail = d > ring.y + 100f ? 2 : 1;
            }
            else
            {
                // Parallel to the focus, easing towards the middle of the ring.
                float mid = (ring.x + ring.y) * 0.5f;
                desired = Ballistics.Flat(heading + dir * Mathf.Clamp((d - mid) / 100f, -0.6f, 0.6f));
                sail = 1;
            }
        }

        /// <summary>Circle at a set range with the target abeam (the classic broadside duel).</summary>
        Vector3 Circle(Vector3 dirP, float dist, Vector3 right, float range)
        {
            float s = Mathf.Sign(Vector3.Dot(right, dirP));
            float bias = Mathf.Clamp((dist - range) * 0.6f, -45f, 45f);
            return Quaternion.AngleAxis((-90f + bias) * s, Vector3.up) * dirP;
        }

        void Lion(Vector3 dirP, float dist, Vector3 right, out Vector3 desired, out int sail)
        {
            // Straight at you until close, then a close-range broadside duel.
            if (dist > preferredRange + 25f) { desired = dirP; sail = 2; }
            else { desired = Circle(dirP, dist, right, preferredRange); sail = 1; }
        }

        void Ambush(Vector3 dirP, float dist, Vector3 right, out Vector3 desired, out int sail)
        {
            // Lie still, broadside on, until the prey is close; then charge and brawl.
            if (!sprung && dist > 130f) { desired = Ballistics.Flat(Vector3.Cross(Vector3.up, dirP)); sail = 0; return; }
            sprung = true;
            Lion(dirP, dist, right, out desired, out sail);
        }

        void Snipe(Vector3 dirP, float dist, Vector3 right, out Vector3 desired, out int sail)
        {
            // Hold off at long range: back away if you close in, come on if you open the gap.
            if (dist < preferredRange * 0.7f) { desired = Ballistics.Flat(-dirP + right * 0.4f); sail = 2; }
            else if (dist > preferredRange * 1.4f) { desired = dirP; sail = 2; }
            else { desired = Circle(dirP, dist, right, preferredRange); sail = 1; }
        }

        void Trap(Vector3 pos, Vector3 dirP, float dist, out Vector3 desired, out int sail)
        {
            // Get ahead of the target and cross its bows, dropping barrels in its path.
            Vector3 tFwd = Ballistics.Flat(target.transform.forward);
            Vector3 ahead = target.transform.position + tFwd * 120f;
            desired = Ballistics.Flat(ahead - pos);
            if (Ballistics.FlatDistance(ahead, pos) < 30f) desired = Ballistics.Flat(Vector3.Cross(Vector3.up, tFwd));
            sail = 2;
        }

        void Eagle(Vector3 pos, Vector3 dirP, float dist, Vector3 right, out Vector3 desired, out int sail)
        {
            Vector3 tFwd = Ballistics.Flat(target.transform.forward);
            Vector3 fromT = -dirP; // target -> me
            float astern = Vector3.Angle(-tFwd, fromT);  // 0 = dead astern
            float abeam = Mathf.Abs(90f - Vector3.Angle(tFwd, fromT)); // 0 = right in their broadside arc
            if (astern < 55f && dist < 170f)
            {
                // In position: lay our broadside across their stern.
                desired = Circle(dirP, dist, right, preferredRange);
                sail = 1;
            }
            else
            {
                // Swing wide round to a point behind them.
                Vector3 sternPoint = target.transform.position - tFwd * (preferredRange + 20f);
                desired = Ballistics.Flat(sternPoint - pos);
                // Inside their broadside arc and close: veer out of it.
                if (abeam < 30f && dist < 200f) desired = Ballistics.Flat(desired + Vector3.Cross(Vector3.up, fromT) * 0.8f);
                sail = 2;
            }
        }

        void Rhino(Vector3 pos, Vector3 dirP, float dist, out Vector3 desired, out int sail)
        {
            sail = 2;
            if (Time.time < breakAwayUntil)
            {
                if (ramWarned) { ramWarned = false; if (tele) tele.Warn(ShipTelegraph.EvRamEnd, null); }
                // Peel off, then come round for another run.
                desired = Quaternion.AngleAxis(50f, Vector3.up) * -dirP;
                return;
            }
            // Charge: aim where they'll be.
            float closing = Mathf.Max(4f, ship.ForwardSpeed + 2f);
            Vector3 lead = Health.VelocityOf(target) * Mathf.Min(dist / closing, 6f);
            desired = Ballistics.Flat(target.transform.position + lead - pos);
            // Close in: paint the ram run on the water (renewed while the charge lasts).
            if (tele && dist < 170f && (!ramWarned || Time.time - ramWarnAt > 5.5f))
            {
                ramWarned = true; ramWarnAt = Time.time;
                tele.Warn(ShipTelegraph.EvRam, target.Health);
            }
            // After a hit, or after a near pass, break away for a bit.
            if (dist < builder.length * 0.6f + 6f && Time.time - lastRamCheck > 1f)
            {
                lastRamCheck = Time.time;
                breakAwayUntil = Time.time + Random.Range(5f, 7f);
            }
        }

        void Sting(Vector3 dirP, float dist, Vector3 right, out Vector3 desired, out int sail)
        {
            // Stern to the enemy at middling range, so the tail mortar has a clear shot and the pincers stay out of reach.
            if (dist > preferredRange * 1.6f) { desired = dirP; sail = 2; }
            else if (dist < preferredRange * 0.7f) { desired = Ballistics.Flat(-dirP + right * 0.3f); sail = 2; }
            else { desired = Ballistics.Flat(-dirP + right * 0.9f); sail = 1; }
        }

        void Hunt(Vector3 pos, Vector3 dirP, float dist, Vector3 right, out Vector3 desired, out int sail)
        {
            // Circle closer and closer; once the prey is badly hurt, go in for the kill with a ram.
            ramming = target.Health && target.Health.Normalized < 0.5f;
            if (ramming) { Rhino(pos, dirP, dist, out desired, out sail); return; }
            // The prey healed back over half: the ram run is off, take its warning down (a stale warning kept
            // this ship "telegraphing", so the attack director never stood it down).
            if (ramWarned) { ramWarned = false; if (tele) tele.Warn(ShipTelegraph.EvRamEnd, null); }
            float range = preferredRange + 70f * (0.5f + 0.5f * Mathf.Sin(Time.time * 0.21f + uid));
            desired = Circle(dirP, dist, right, range);
            sail = 2;
        }

        void Pack(Vector3 pos, Vector3 dirP, float dist, Vector3 right, out Vector3 desired, out int sail)
        {
            // Follow the flock leader in line until close, then everyone turns broadside together.
            EnemyShipAI leader = null;
            float best = 180f;
            foreach (var o in All)
            {
                if (o == this || o == null || o.health == null || o.navy != navy || o.health.IsDead || o.uid > uid) continue;   // a ship still being set up has no health yet
                float d = Vector3.Distance(o.transform.position, pos);
                if (d < best) { best = d; leader = o; }
            }
            if (leader != null && dist > preferredRange * 1.4f)
            {
                var lt = leader.transform;
                Vector3 slot = lt.position - Ballistics.Flat(lt.forward) * 22f + Vector3.Cross(Vector3.up, Ballistics.Flat(lt.forward)) * ((uid & 1) == 0 ? 14f : -14f);
                desired = Ballistics.Flat(slot - pos);
                sail = Ballistics.FlatDistance(slot, pos) > 30f ? 2 : 1;
                return;
            }
            Lion(dirP, dist, right, out desired, out sail);
        }

        void Skirmish(Vector3 dirP, float dist, Vector3 right, out Vector3 desired, out int sail)
        {
            // In and out at swivel range, weaving so broadsides struggle to land.
            float t = Time.time + uid * 0.37f;
            float range = preferredRange + 35f * Mathf.Sin(t * 0.55f);
            desired = Quaternion.AngleAxis(Mathf.Sin(t * 1.4f) * 28f, Vector3.up) * Circle(dirP, dist, right, range);
            sail = 2;
        }

        void Lance(Vector3 pos, Vector3 dirP, float dist, Vector3 right, Vector3 fwd, out Vector3 desired, out int sail)
        {
            sail = 2;
            if (Time.time < lanceUntil)
            {
                // Charging: aim where they'll be. A pass (or a hit) ends it.
                float closing = Mathf.Max(6f, ship.ForwardSpeed + 2f);
                Vector3 lead = Health.VelocityOf(target) * Mathf.Min(dist / closing, 5f);
                desired = Ballistics.Flat(target.transform.position + lead - pos);
                if (dist < builder.length * 0.6f + 6f) lanceUntil = 0f;
                return;
            }
            if (dist < preferredRange * 0.75f) { desired = Ballistics.Flat(-dirP + right * 0.35f); return; }
            // Far enough: come round to face them, then charge.
            desired = dirP;
            if (Vector3.Angle(fwd, dirP) < 18f) lanceUntil = Time.time + Mathf.Clamp(dist / 18f, 6f, 16f);
        }

        void Pounce(Vector3 pos, Vector3 dirP, float dist, Vector3 right, out Vector3 desired, out int sail)
        {
            if (!pounced)
            {
                // Lie still, sails furled, until the prey is close and looking the other way.
                Vector3 tFwd = Ballistics.Flat(target.transform.forward);
                bool behind = Vector3.Angle(tFwd, -dirP) > 110f;
                bool hit = health.Normalized < lastHealth - 0.01f;
                if ((dist < 220f && behind) || dist < 70f || hit)
                {
                    pounced = true;
                    pounceUntil = Time.time + 9f;
                }
                else { desired = Ballistics.Flat(Vector3.Cross(Vector3.up, dirP)); sail = 0; lastHealth = health.Normalized; return; }
            }
            if (Time.time < pounceUntil && dist > preferredRange) { desired = dirP; sail = 2; return; }
            Lion(dirP, dist, right, out desired, out sail);
        }

        void Ink(Vector3 dirP, float dist, Vector3 right, out Vector3 desired, out int sail)
        {
            // Hurt badly enough and it squirts ink (NavyTraits) and slips away behind it for a while.
            float h = health.Normalized;
            if (h < lastHealth - 0.12f) { inkUntil = Time.time + 6f; lastHealth = h; }
            if (Time.time < inkUntil) { desired = Ballistics.Flat(-dirP + right * 0.6f); sail = 2; return; }
            Snipe(dirP, dist, right, out desired, out sail);
        }

        /// <summary>Steer round other ships, rocks and islands.</summary>
        Vector3 Avoid(Vector3 pos, Vector3 fwd, Vector3 desired)
        {
            foreach (var h in Health.All)
            {
                if (h == null || h == health || h.IsDead) continue;
                if ((tactic == Tactic.Ram || tactic == Tactic.Breach || Charging) && target && h == target.Health) continue; // that's the point
                Vector3 away = pos - h.transform.position;
                away.y = 0f;
                float d = away.magnitude;
                if (d < 45f && d > 0.01f) desired += away / d * (1f - d / 45f) * 1.5f;
            }
            float look = builder.length * 0.5f + 60f;
            foreach (var o in Obstacle.All)
            {
                // Long and hooked islands are several overlapping circles: steer round each one.
                if (Ballistics.FlatDistance(o.Center, pos) - o.radius > look) continue;
                for (int k = 0; k < o.LobeCount; k++)
                {
                    o.Lobe(k, out var oc, out float orad);
                    Vector3 to = oc - pos;
                    to.y = 0f;
                    float d = to.magnitude;
                    float clear = orad + builder.beam + 12f;
                    if (d - orad > look) continue;
                    float ahead = Vector3.Dot(to, fwd);
                    if (ahead < -orad) continue;
                    float side = Vector3.Dot(to, Vector3.Cross(Vector3.up, fwd));
                    if (Mathf.Abs(side) > clear) continue;
                    // Turn away from the side the obstacle is on, harder the closer it is.
                    float urgency = Mathf.Clamp01(1f - (d - orad) / look) * 2.5f;
                    Vector3 sideDir = Vector3.Cross(Vector3.up, fwd) * (side > 0f ? -1f : 1f);
                    desired += sideDir * urgency;
                }
            }
            return Ballistics.Flat(desired);
        }

        /// <summary>Smoke Pots: no aiming through a smoke screen at the ship behind it.</summary>
        bool Smoked(Vector3 at) => SmokeCloud.Blocks(transform.position, at, health.team);

        void TryFire(float dist, Vector3 dirP, Vector3 right)
        {
            if (dist < fireRangeMin || dist > fireRangeMax) return;
            if (Smoked(transform.position + dirP * dist)) return;
            // The flock fires on a shared beat, so its broadsides arrive together.
            if (tactic == Tactic.Pack && Mathf.Repeat(Time.time, broadsideReload) > 0.6f) return;
            if (Time.time >= nextRight && Vector3.Angle(right, dirP) < fireArc)
            {
                nextRight = Time.time + broadsideReload * Random.Range(0.9f, 1.2f);
                LastFired = Time.time;
                if (builder.RightCannons.Count > 0) WarnTarget(ShipTelegraph.EvBroadsideRight);
                StartCoroutine(Volley(builder.RightCannons));
                RotateAfterBroadside();
            }
            else if (Time.time >= nextLeft && Vector3.Angle(-right, dirP) < fireArc)
            {
                nextLeft = Time.time + broadsideReload * Random.Range(0.9f, 1.2f);
                LastFired = Time.time;
                if (builder.LeftCannons.Count > 0) WarnTarget(ShipTelegraph.EvBroadsideLeft);
                StartCoroutine(Volley(builder.LeftCannons));
                RotateAfterBroadside();
            }
        }

        /// <summary>Attack rotation: after a broadside, the ship's other guns (swivels, chase guns, mortar,
        /// barrels) come round sooner, by up to 40% of their reload but never within 1.2 s, so the next shot
        /// is more often a different weapon rather than broadside after broadside (playtest: "one attack").
        /// The other broadside is put back by a moment too, so the two sides don't fire back to back.</summary>
        void RotateAfterBroadside()
        {
            if (builder == null) return;
            float soon = Time.time + 1.2f;
            if (builder.Swivels.Count > 0) nextSwivel = Mathf.Min(nextSwivel, Mathf.Max(soon, nextSwivel - 0.4f * swivelReload));
            if (builder.ChaseCannons.Count > 0) nextChase = Mathf.Min(nextChase, Mathf.Max(soon, nextChase - 0.4f * chaseReload));
            if (builder.Mortar != null) nextMortar = Mathf.Min(nextMortar, Mathf.Max(soon, nextMortar - 0.4f * mortarReload));
            if (builder.BarrelDrop != null) nextBarrel = Mathf.Min(nextBarrel, Mathf.Max(soon, nextBarrel - 0.4f * barrelReload));
            float gap = Time.time + ShipTelegraph.BroadsideWindup + 1.5f;
            nextLeft = Mathf.Max(nextLeft, gap);
            nextRight = Mathf.Max(nextRight, gap);
        }

        /// <summary>Swivels at close range, chase guns at anything ahead, the mortar at long range and
        /// barrels at anyone following.</summary>
        void TryExtraWeapons(float dist, Vector3 dirP, Vector3 fwd)
        {
            if (builder == null || target == null || target.IsSunk || target.Escaped) return;
            if (Smoked(target.transform.position)) return;
            float spread = inaccuracyDeg;
            Vector3 tPos = target.transform.position;
            Vector3 tVel = Health.VelocityOf(target);   // a client's ship is a kinematic copy here

            if (builder.Swivels.Count > 0 && Time.time >= nextSwivel && dist < swivelRange)
            {
                nextSwivel = Time.time + swivelReload * Random.Range(0.85f, 1.2f);
                LastFired = Time.time;
                Transform best = builder.Swivels[0];
                foreach (var sw in builder.Swivels) if ((sw.position - tPos).sqrMagnitude < (best.position - tPos).sqrMagnitude) best = sw;
                Vector3 aim = tPos + Vector3.up * 2.5f + tVel * (dist / 160f);
                Vector3 v = Ballistics.LaunchVelocity(best.position, aim, 160f);
                v = Quaternion.Euler(Random.Range(-spread, spread) * 0.4f, Random.Range(-spread, spread) * 0.6f, 0f) * v;
                FX.MuzzleFlash(best.position, v.normalized, 0.4f);
                Projectile.Launch(best.position, v, swivelDamage, health.team, Projectile.Kind.Swivel).Owner = health;
            }

            if (builder.ChaseCannons.Count > 0 && Time.time >= nextChase && dist < chaseRange && Vector3.Angle(fwd, dirP) < 25f)
            {
                nextChase = Time.time + chaseReload * Random.Range(0.9f, 1.2f);
                LastFired = Time.time;
                WarnTarget(ShipTelegraph.EvChase);
                StartCoroutine(ChaseVolley());
            }

            if (builder.Mortar != null && Time.time >= nextMortar && dist > mortarRangeMin && dist < mortarRangeMax)
            {
                nextMortar = Time.time + mortarReload * Random.Range(0.9f, 1.25f);
                LastFired = Time.time;
                float flight = Mathf.Lerp(4f, 6f, dist / mortarRangeMax);
                // Lead the target, badly: the red ring on the water gives time to dodge.
                Vector3 p = tPos + Ballistics.FlatVec(tVel) * flight * Random.Range(0.5f, 1.1f);
                p += Random.insideUnitSphere * spread * 3f;
                p.y = OceanWaves.SeaLevel;
                Vector3 from = builder.Mortar.position;
                Vector3 v = Ballistics.VelocityForTime(from, p, flight);
                FX.MuzzleFlash(from, v.normalized, 1.3f);
                Sfx.Play(Sfx.Kind.Mortar, from, 1f);
                Projectile.Launch(from, v, mortarDamage, health.team, Projectile.Kind.Mortar, mortarRadius).Owner = health;
            }

            if (builder.BarrelDrop != null && Time.time >= nextBarrel && dist < barrelRange && Vector3.Angle(-fwd, dirP) < 50f)
            {
                nextBarrel = Time.time + barrelReload * Random.Range(0.9f, 1.3f);
                LastFired = Time.time;
                var kind = (Projectile.Kind)((int)Projectile.Kind.BarrelFire + Random.Range(0, 3));
                Vector3 from = builder.BarrelDrop.position;
                Vector3 v = Ballistics.Flat(-transform.forward) * 4f + Vector3.up * 3f + (GetComponent<Rigidbody>() ? GetComponent<Rigidbody>().linearVelocity * 0.5f : Vector3.zero);
                Projectile.Launch(from, v, barrelDamage, health.team, kind).Owner = health;
            }
        }

        /// <summary>Show the coming shot on the water, at the pirate or the ship under siege.</summary>
        void WarnTarget(byte kind)
        {
            lastWarnAt = Time.time;
            if (!tele) return;
            Health h = allyAim != null ? allyAim.GetComponentInParent<Health>() : target != null ? target.Health : null;
            tele.Warn(kind, h);
        }

        IEnumerator ChaseVolley()
        {
            yield return new WaitForSeconds(ShipTelegraph.ChaseWindup);
            // By index: a change of model detail rebuilds the ship and refills this list between two shots.
            for (int i = 0; i < builder.ChaseCannons.Count; i++)
            {
                var m = builder.ChaseCannons[i];
                if (!m) continue;
                if (health.IsDead || target == null || target.IsSunk || target.Escaped) yield break;
                Vector3 aim = target.transform.position + Vector3.up * 1.5f;
                aim += Health.VelocityOf(target) * (Vector3.Distance(m.position, aim) / 90f) * Random.Range(0.6f, 1.1f);
                Vector3 v = Ballistics.LaunchVelocity(m.position, aim, 95f);
                v = Quaternion.Euler(Random.Range(-inaccuracyDeg, inaccuracyDeg) * 0.5f, Random.Range(-inaccuracyDeg, inaccuracyDeg), 0f) * v;
                FX.MuzzleFlash(m.position, v.normalized, 1f);
                Projectile.Launch(m.position, v, chaseDamage, health.team, Projectile.Kind.Cannonball).Owner = health;
                yield return new WaitForSeconds(0.15f);
            }
        }

        IEnumerator Volley(List<Transform> cannons)
        {
            // The red lane on the water gives this long to turn away or duck behind something.
            yield return new WaitForSeconds(ShipTelegraph.BroadsideWindup);
            // Gun crews misjudge: the lead is rarely perfect, and some volleys go well wide.
            bool wild = Random.value < wildVolleyChance;
            float spread = inaccuracyDeg * (wild ? 3f : 1f);
            float leadFactor = wild ? Random.Range(0.2f, 1.4f) : Random.Range(0.78f, 1.1f);
            Vector3 volleyOffset = wild ? Random.insideUnitSphere * 12f : Vector3.zero;
            for (int i = 0; i < cannons.Count; i++)   // by index, as in ChaseVolley
            {
                var m = cannons[i];
                if (!m) continue;
                // Aim at the pirate, or at the ship under siege.
                Transform aimAt = allyAim != null ? allyAim : target != null && !target.IsSunk && !target.Escaped ? target.transform : null;
                if (health.IsDead || aimAt == null) yield break;
                Vector3 aim = aimAt.position + Vector3.up * (allyAim != null ? 3f : 1.5f) + volleyOffset;
                float t = Vector3.Distance(m.position, aim) / (cannonSpeed * 0.9f);
                aim += Health.VelocityOf(aimAt) * t * leadFactor;
                Vector3 v = Ballistics.LaunchVelocity(m.position, aim, cannonSpeed);
                v = Quaternion.Euler(Random.Range(-spread, spread) * 0.5f, Random.Range(-spread, spread), 0f) * v;
                FX.MuzzleFlash(m.position, v.normalized, 1f);
                var shot = Projectile.Launch(m.position, v, damagePerBall, health.team, Projectile.Kind.Cannonball);
                shot.Owner = health;
                if (fireShot) shot.Incendiary = true;
                yield return new WaitForSeconds(Random.Range(0.06f, 0.14f));
            }
        }
    }
}
