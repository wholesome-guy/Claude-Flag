using UnityEngine;

namespace Naval
{
    /// <summary>
    /// The escort target: a captured merchant prize. Sail alongside its bow and your crew throws a chain
    /// on it; from then on it follows your stern, and you're slower for the weight. Enemy ships that
    /// stay close to it cut the chain, and someone has to come back and hook it again.
    /// The host decides who tows and when the chain is cut, and plays it on every machine as a boss
    /// event; it also steers the prize (it owns enemy ships). Each machine slows its own ship.
    /// </summary>
    [RequireComponent(typeof(Health))]
    public class TowedPrize : MonoBehaviour, IBossEvents
    {
        /// <summary>Boss-event kinds. Far above the sea monsters' so a client can tell a prize from them.</summary>
        public const byte EvPrize = 200, EvHook = 201, EvCut = 202, EvDrop = 203;   // cut by enemies / dropped (tug gone)
        public const float ChainLength = 30f;
        /// <summary>Your hull within this distance of its bow throws the chain.</summary>
        public const float HookRange = 24f;
        /// <summary>An enemy hull this close to the prize is cutting at the chain.</summary>
        public const float CutRange = 26f;
        /// <summary>Seconds of an enemy alongside to cut the chain.</summary>
        public const float CutTime = 4f;
        /// <summary>Speed of a ship that's towing, as a share of its own.</summary>
        public const float TowSpeed = 0.78f;

        /// <summary>The prize of the current escort target, if there is one.</summary>
        /// <summary>The prize of the current escort target, if there is one: the one in tow, else the newest.</summary>
        public static TowedPrize Active
        {
            get
            {
                TowedPrize newest = null;
                foreach (var p in All)
                {
                    if (p == null || p.health == null || p.health.IsDead) continue;
                    if (p.Hooked) return p;
                    newest = p;
                }
                return newest;
            }
        }
        static readonly System.Collections.Generic.List<TowedPrize> All = new();
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => All.Clear();

        /// <summary>True on the machine whose own ship is towing (it pays for the weight).</summary>
        public static bool LocalTowing
        {
            get
            {
                var me = Captain.Local;
                if (me == null) return false;
                foreach (var p in All) if (p != null && p.Tug != null && p.Tug == me.Health) return true;
                return false;
            }
        }

        public Health Tug { get; private set; }
        public bool Hooked => Tug != null;
        /// <summary>0..1: how close the enemies are to cutting the chain (host only).</summary>
        public float Cutting01 => cutProgress / CutTime;
        public Health Health => health;

        Health health;
        ShipController ship;
        Rigidbody rb;
        EnemyShipAI ai;
        Transform bow, stern;
        TowChain chain;
        float cutProgress, nextCheck, hookCooldownUntil, cutWarnedAt = -99f, tugSpeed;
        Vector3 lastTugPos;

        void Awake()
        {
            health = GetComponent<Health>();
            ship = GetComponent<ShipController>();
            rb = GetComponent<Rigidbody>();
            ai = GetComponent<EnemyShipAI>();
            // The prize is ours now: enemy shot hurts it, and our own guns don't pick it as a target.
            health.team = 0;
            if (ai) ai.towed = true;
            All.Add(this);
            health.Died += _ => Cut(false);
        }

        void Start()
        {
            if (bow != null) return;   // already built by an early hook
            var b = GetComponent<ShipBuilder>();
            float len = b ? b.length : 30f;
            bow = BossEvents.Empty(transform, "Tow Bow", new Vector3(0f, 2.2f, len * 0.46f));
        }

        void OnDestroy()
        {
            All.Remove(this);
            if (chain) Destroy(chain.gameObject);
            if (stern) Destroy(stern.gameObject);
        }

        public void OnBossEvent(byte kind, Health target, Vector3 pos)
        {
            if (kind == EvHook && target) Hook(target);
            else if (kind == EvCut) Cut(true);
            else if (kind == EvDrop) Cut(false);   // the tug sank, escaped or jumped: no "they cut it" alarm
        }

        void Hook(Health tug)
        {
            if (Tug == tug) return;
            Cut(false);
            if (bow == null) Start();
            Tug = tug;
            var b = tug.GetComponent<ShipBuilder>();
            float len = b ? b.length : 30f;
            stern = BossEvents.Empty(tug.transform, "Tow Stern", new Vector3(0f, 2.4f, -len * 0.46f));
            chain = TowChain.Create(stern, bow, ChainLength);
            lastTugPos = tug.transform.position;
            tugSpeed = 0f;
            cutProgress = 0f;
            Sfx.Play(Sfx.Kind.Creak, bow.position, 1f);
            FX.Splash(bow.position, 0.8f, true);
            var c = tug.GetComponent<Captain>();
            RunLog.PostLocal(c ? $"{c.displayName} has the prize in tow!" : "The prize is in tow!", new Color(0.5f, 1f, 0.6f));
        }

        void Cut(bool snapped)
        {
            if (Tug == null) return;
            if (snapped && chain)
            {
                FX.Splash(chain.Middle, 1.4f);
                Sfx.Play(Sfx.Kind.Wood, chain.Middle, 1f);
                RunLog.PostLocal("They've cut the tow chain! Hook the prize again.", new Color(1f, 0.45f, 0.35f));
            }
            Tug = null;
            if (chain) Destroy(chain.gameObject);
            if (stern) Destroy(stern.gameObject);
            chain = null; stern = null;
            hookCooldownUntil = Time.time + 2.5f;
            cutProgress = 0f;
            if (ship) { ship.sailLevel = 0; ship.steerInput = 0f; }
        }

        void Update()
        {
            if (!Net.IsAuthority || health.IsDead || bow == null) return;
            if (Time.time < nextCheck) return;
            const float step = 0.25f;
            nextCheck = Time.time + step;

            // The tug sank or left: the chain goes slack and drops.
            if (Tug != null && (Tug.IsDead || Tug.GetComponent<Captain>() is { IsSunk: true } or { Escaped: true }))
            {
                BossEvents.Send(this, health, EvDrop, null, bow.position);
                return;
            }

            if (Tug == null)
            {
                if (Time.time < hookCooldownUntil) return;
                foreach (var c in Captain.All)
                {
                    if (c == null || c.IsSunk || c.Escaped) continue;
                    if (Ballistics.HullDistance(c, bow.position) > HookRange) continue;
                    BossEvents.Send(this, health, EvHook, c.Health, bow.position);
                    return;
                }
                return;
            }

            // Enemies alongside the prize hack at the chain; it takes a few seconds, and it heals back.
            bool cutting = false;
            foreach (var e in EnemyShipAI.All)
            {
                if (e == null || e == ai) continue;
                var eh = e.GetComponent<Health>();
                if (eh == null || eh.IsDead || eh.team == 0) continue;
                if (Ballistics.HullGap(health, e) > CutRange) continue;   // hull to hull, not to the enemy's middle
                cutting = true;
                break;
            }
            cutProgress = cutting ? cutProgress + step : Mathf.Max(0f, cutProgress - step * 0.25f);
            if (cutting && Time.time - cutWarnedAt > 6f)
            {
                cutWarnedAt = Time.time;
                RunLog.Post("Boarders at the prize - they're cutting the chain!", new Color(1f, 0.6f, 0.35f));
            }
            if (cutProgress >= CutTime) BossEvents.Send(this, health, EvCut, null, bow.position);
        }

        void FixedUpdate()
        {
            if (!Net.IsAuthority || health.IsDead || ship == null) return;
            if (Tug == null || stern == null || bow == null)
            {
                // Adrift: furled and still.
                ship.controlsEnabled = true;
                ship.sailLevel = 0;
                ship.steerInput = 0f;
                ship.speedMultiplier = 1f;
                return;
            }

            float dt = Time.fixedDeltaTime;
            Vector3 tugPos = Tug.transform.position;
            // Measured from movement: a crewmate's ship is moved by the network here, not by physics.
            float measured = Ballistics.FlatDistance(tugPos, lastTugPos) / dt;
            lastTugPos = tugPos;
            tugSpeed = Mathf.Lerp(tugSpeed, Mathf.Min(measured, 40f), 0.1f);

            Vector3 toStern = stern.position - bow.position; toStern.y = 0f;
            float dist = toStern.magnitude;
            Vector3 dir = dist > 0.01f ? toStern / dist : Ballistics.Flat(transform.forward);
            float slack = ChainLength * 0.8f;

            // Follow the stern at the tug's speed once the chain is taut, a little faster if it's stretched.
            float want = dist <= slack ? 0f : tugSpeed * Mathf.Clamp01((dist - slack) / (ChainLength - slack) + 0.2f);
            if (dist > ChainLength) want += (dist - ChainLength) * 0.9f;
            float top = Mathf.Max(1f, ship.sailSpeeds[ship.MaxSailLevel]);
            ship.controlsEnabled = true;
            ship.sailLevel = ship.MaxSailLevel;
            ship.speedMultiplier = want / top;
            float ang = Vector3.SignedAngle(Ballistics.Flat(transform.forward), dir, Vector3.up);
            ship.steerInput = Mathf.Clamp(ang / 20f, -1f, 1f) * (dist > slack * 0.6f ? 1f : 0.3f);

            // The chain itself: a stretched chain hauls the hull along, whatever the sails are doing.
            if (rb && dist > ChainLength * 1.1f)
                rb.AddForceAtPosition(dir * ((dist - ChainLength * 1.1f) * 4f), bow.position, ForceMode.Acceleration);
            // Too far to be real (a teleport, a respawn): let go.
            if (dist > ChainLength * 3f) BossEvents.Send(this, health, EvDrop, null, bow.position);
        }
    }
}
