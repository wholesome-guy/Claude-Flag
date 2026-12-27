using System.Collections.Generic;
using UnityEngine;

namespace Naval
{
    /// <summary>
    /// Tortuga: a giant old sea turtle with an ancient castle on its shell, on the pirates' side.
    /// Like the sea monsters it is a ship with its hull hidden, so it moves, takes damage and sinks over
    /// the network like any ship, with the turtle built in code riding on top. When the pirates arrive the
    /// navies lay siege to it (their broadsides target it, see <see cref="EnemyShipAI.siegeTarget"/>); it
    /// needs time to settle deep enough to dive. Hold them off until it dives and its keepers reward you.
    /// The host starts the defence and the dive and plays both on every machine as boss events.
    /// </summary>
    public class Tortuga : MonoBehaviour, IBossEvents
    {
        public const byte EvDefend = 210, EvDive = 211;
        const float ShellLength = 56f, ShellWidth = 44f, ShellHeight = 15f;

        /// <summary>The turtle of the current target, if there is one.</summary>
        public static Tortuga Active { get; private set; }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Active = null;

        /// <summary>0..1: how far it has settled; it dives at 1. Every machine runs the same clock.</summary>
        public float Progress01 => defendStart < 0f ? 0f : Mathf.Clamp01((Time.time - defendStart) / Mathf.Max(1f, defendTime));
        public bool Defending => defendStart >= 0f && !Diving;
        public bool Diving { get; private set; }
        public float SecondsLeft => defendStart < 0f ? defendTime : Mathf.Max(0f, defendStart + defendTime - Time.time);
        public Health Health => health;

        Health health;
        Rigidbody rb;
        ShipBuoyancy buoy;
        ShipBuilder builder;
        ShipController ship;
        Transform rig, head;
        readonly List<Transform> flippers = new();
        readonly List<float> flipperPhase = new();
        Transform beacon;
        bool hidden;
        float defendStart = -1f, defendTime = 110f, diveStart;
        /// <summary>Host: the way it swims while defended (set before <see cref="BeginDefence"/>).</summary>
        [HideInInspector] public Vector3 heading;
        const float DiveTime = 26f, SwimMultiplier = 1f;   // full sail: about 5.5 m/s, a slow escort
        float cruiseSpeed, nextLook, avoidSteer, diveFrom = float.NaN;
        Vector3 diveDir;
        const float DiveDepth = 34f;

        void Awake()
        {
            health = GetComponent<Health>();
            // On our side: enemy shot hurts it, our own guns don't pick it as a target.
            health.team = 0;
            var ai = GetComponent<EnemyShipAI>();
            if (ai) ai.towed = true;   // this script steers it, not a navy captain
            Active = this;
        }

        void Start()
        {
            rb = GetComponent<Rigidbody>();
            buoy = GetComponent<ShipBuoyancy>();
            builder = GetComponent<ShipBuilder>();
            ship = GetComponent<ShipController>();
            BuildTurtle();
            // A shell-sized collider, so shot and ships hit the turtle you see, not the small hidden hull.
            var shellCol = new GameObject("Shell Collider");
            shellCol.layer = gameObject.layer;
            shellCol.transform.SetParent(transform, false);
            shellCol.transform.localPosition = new Vector3(0f, 2.5f, 0f);
            var box = shellCol.AddComponent<BoxCollider>();
            box.size = new Vector3(ShellWidth * 0.82f, 9f, ShellLength * 0.86f);
            Ballistics.ForgetHull(gameObject);
        }

        void OnDestroy()
        {
            if (Active == this) Active = null;
            if (rig) Destroy(rig.gameObject);
            foreach (var m in ownedMeshes) if (m) Destroy(m);
        }

        // ---------- host ----------

        /// <summary>Host: the navies are here; it starts settling for its dive.</summary>
        public void BeginDefence(float seconds)
        {
            if (defendStart >= 0f) return;
            BossEvents.Send(this, health, EvDefend, null, new Vector3(seconds, 0f, 0f));
        }

        public void OnBossEvent(byte kind, Health target, Vector3 pos)
        {
            if (kind == EvDefend)
            {
                defendTime = pos.x;
                defendStart = Time.time;
                Sfx.Play(Sfx.Kind.CreatureSurface, transform.position, 1f);
                RunLog.PostLocal("Tortuga is settling to dive - hold off the navies!", new Color(0.5f, 1f, 0.6f));
            }
            else if (kind == EvDive && !Diving)
            {
                Diving = true;
                diveStart = Time.time;
                Vector3 at = transform.position;
                FX.Splash(at, 5f);
                FX.Splash(at + transform.forward * 25f, 3.5f);
                FX.Splash(at - transform.forward * 25f, 3.5f);
                Sfx.Play(Sfx.Kind.HeavySplash, at, 1f);
                Sfx.Play(Sfx.Kind.CreatureRoar, at, 0.7f);
                ShipCamera.Shake(at, 0.3f, 220f);
            }
        }

        void FixedUpdate()
        {
            if (!Net.IsAuthority || health == null || health.IsDead || ship == null) return;
            if (heading.sqrMagnitude < 0.01f) heading = Ballistics.Flat(transform.forward);
            if (Diving)
            {
                // Playtest 11: a straight glide down. It keeps its speed and heading and loses depth at a
                // steady rate, moved by hand so no water force can stall or lift it (the old version
                // slowed and paused before it went under).
                if (buoy) buoy.enabled = false;
                ship.sailLevel = 0; ship.steerInput = 0f;
                if (rb)
                {
                    if (float.IsNaN(diveFrom)) { diveFrom = rb.position.y; diveDir = Ballistics.Flat(transform.forward); rb.isKinematic = true; }
                    float depth = DiveDepth * Mathf.Clamp01((Time.time - diveStart) / DiveTime);
                    Vector3 p = rb.position + diveDir * cruiseSpeed * Time.fixedDeltaTime;
                    p.y = diveFrom - depth;
                    rb.MovePosition(p);
                }
                if (Time.time - diveStart > DiveTime) Destroy(gameObject);
                return;
            }
            // Playtest 10: while defended it swims steadily on and the pirates follow it; still before that.
            ship.controlsEnabled = true;
            if (Defending) Swim(); else { ship.sailLevel = 0; ship.steerInput = 0f; }
            if (rb) cruiseSpeed = Mathf.Max(Defending ? 4.5f : 2f, Ballistics.FlatVec(rb.linearVelocity).magnitude);
            if (Defending && Progress01 >= 1f) BossEvents.Send(this, health, EvDive, null, transform.position);
        }

        /// <summary>Host: swim along the heading with a lazy meander, turning away from land ahead.</summary>
        void Swim()
        {
            ship.sailLevel = 2;
            ship.speedMultiplier = SwimMultiplier;
            Vector3 fwd = Ballistics.Flat(transform.forward);
            if (Time.time >= nextLook)
            {
                nextLook = Time.time + 0.5f;
                avoidSteer = 0f;
                // Islands and rocks ahead: swing to whichever side is open.
                Vector3 from = transform.position + Vector3.up * 2f;
                if (Physics.SphereCast(from, 18f, fwd, out var hit, 160f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                    && hit.collider.GetComponentInParent<Health>() == null)
                {
                    Vector3 right = Vector3.Cross(Vector3.up, fwd);
                    bool rightOpen = !Physics.SphereCast(from, 18f, (fwd + right).normalized, out _, 140f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                    avoidSteer = rightOpen ? 1f : -1f;
                    heading = Quaternion.Euler(0f, avoidSteer * 25f, 0f) * heading;
                }
            }
            Vector3 want = Quaternion.Euler(0f, Mathf.Sin(Time.time * 0.05f) * 18f, 0f) * heading;
            float ang = Vector3.SignedAngle(fwd, want, Vector3.up);
            ship.steerInput = avoidSteer != 0f ? avoidSteer : Mathf.Clamp(ang / 35f, -1f, 1f) * 0.6f;
        }

        // ---------- every machine ----------

        void Update()
        {
            if (!hidden && builder && builder.Sails.Count > 0) HideHull();
            if (rig == null) return;
            float sea = OceanWaves.HeightAt(transform.position);
            float y = transform.position.y - sea;
            bool dead = health && health.IsDead;
            // It settles lower as it gets ready to dive; dives and sinking follow the hidden hull.
            float settle = Progress01 * 3.5f;
            float vis = dead ? Mathf.Min(0f, y) : 0f;
            float diveT = Diving ? Time.time - diveStart : 0f;
            if (Diving) { vis = -DiveDepth * Mathf.Clamp01(diveT / DiveTime); settle = 3.5f; }   // the same straight line on every machine
            rig.position = new Vector3(transform.position.x, sea - 3f - settle + vis, transform.position.z);
            // Dying: it lists onto its side and tips its head under as the hull goes down.
            float sunk = dead ? Mathf.Clamp01(-y / 10f) : 0f;
            float deathRoll = 38f * Mathf.SmoothStep(0f, 1f, sunk), deathPitch = 14f * sunk;
            float pitch = Diving ? 9f * Mathf.SmoothStep(0f, 1f, diveT / 2.5f) : 0f;   // tips its nose down once, then glides
            rig.rotation = Quaternion.LookRotation(Ballistics.Flat(transform.forward), Vector3.up)
                * Quaternion.Euler(pitch + deathPitch, 0f, Mathf.Sin(Time.time * 0.4f) * 1.2f + deathRoll);

            float t = Time.time;
            float stroke = dead ? 0.2f : Defending || Diving ? 1f : 0.45f;
            for (int i = 0; i < flippers.Count; i++)
            {
                float a = Mathf.Sin(t * 1.1f * stroke + flipperPhase[i]);
                flippers[i].localRotation = Quaternion.Euler(a * 12f, (i % 2 == 0 ? -1f : 1f) * (40f + a * 22f), (i % 2 == 0 ? 1f : -1f) * a * 18f);
            }
            if (head)
            {
                // An old head that sways and looks about, and ducks in when it dives.
                head.localRotation = dead ? Quaternion.Euler(30f, 0f, 0f)   // limp, drooping
                    : Quaternion.Euler(Mathf.Sin(t * 0.5f) * 5f + (Diving ? 20f : 0f), Mathf.Sin(t * 0.23f) * 22f, 0f);
            }
            if (beacon) beacon.localScale = Vector3.one * (1.6f + Mathf.Sin(t * 7f) * 0.25f + Mathf.Sin(t * 11.3f) * 0.15f);
        }

        void HideHull()
        {
            hidden = true;
            foreach (var r in GetComponentsInChildren<Renderer>(true))
                if (r is not ParticleSystemRenderer && (rig == null || !r.transform.IsChildOf(rig))) r.enabled = false;
        }

        // ---------- the model ----------

        // Meshes this turtle made for itself (its parts merged per material); freed with it.
        readonly List<Mesh> ownedMeshes = new();

        static readonly Dictionary<string, Mesh> meshCache = new();
        static Material waterMat;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetModelStatics() { meshCache.Clear(); waterMat = null; }

        /// <summary>A rock the forest can grow on.</summary>
        struct Ground { public Transform t; public float power; }

        static Material Lit(float r, float g, float b, float smooth = 0.15f) => ShipMaterials.Lit(new Color(r, g, b), smooth);

        /// <summary>
        /// The old turtle: craggy stone-grey skin, heavy brows and half-closed eyes, a worn plated shell, and on its
        /// back a mountain of rock and pine forest with an ancient pale-stone citadel (domes gone green, columns,
        /// arches) and waterfalls pouring off the shell. Built once, merged into a few meshes per part.
        /// </summary>
        void BuildTurtle()
        {
            rig = new GameObject("Tortuga").transform;
            var skin = Lit(0.42f, 0.43f, 0.35f);
            var skinDark = Lit(0.3f, 0.31f, 0.25f);
            var beak = Lit(0.52f, 0.49f, 0.38f, 0.3f);
            var shell = Lit(0.25f, 0.24f, 0.19f);
            var scuteA = Lit(0.41f, 0.38f, 0.28f);
            var scuteB = Lit(0.34f, 0.33f, 0.25f);
            var belly = Lit(0.55f, 0.51f, 0.4f);
            var barnacle = Lit(0.76f, 0.74f, 0.66f, 0.1f);
            var dark = Lit(0.05f, 0.05f, 0.05f, 0.6f);
            var iris = ShipMaterials.Emissive(new Color(0.95f, 0.7f, 0.25f), 1.3f);
            var rock = Lit(0.45f, 0.43f, 0.38f, 0.08f);
            var rockDark = Lit(0.35f, 0.34f, 0.31f, 0.08f);
            var rockPale = Lit(0.58f, 0.56f, 0.5f, 0.08f);
            var moss = Lit(0.3f, 0.42f, 0.17f, 0.05f);
            var mossDark = Lit(0.19f, 0.3f, 0.12f, 0.05f);
            var pine = Lit(0.13f, 0.25f, 0.13f, 0.05f);
            var pineLight = Lit(0.19f, 0.33f, 0.15f, 0.05f);
            var leaf = Lit(0.27f, 0.4f, 0.17f, 0.05f);
            var bark = Lit(0.3f, 0.22f, 0.15f);
            var stone = Lit(0.76f, 0.73f, 0.65f, 0.1f);        // pale, sun-bleached old stone
            var stoneShade = Lit(0.6f, 0.58f, 0.52f, 0.1f);
            var copper = Lit(0.42f, 0.56f, 0.5f, 0.3f);        // domes gone green with age
            var bronze = Lit(0.45f, 0.36f, 0.2f, 0.5f);
            var cloth = ShipMaterials.Lit(new Color(0.08f, 0.08f, 0.08f), 0.2f, true);
            var white = Lit(0.95f, 0.93f, 0.85f, 0.6f);
            var fire = ShipMaterials.Emissive(new Color(1f, 0.55f, 0.15f), 3f);
            var foam = Lit(0.9f, 0.94f, 0.95f, 0.4f);

            Mesh sphere = Rock(0, 2f, 0f, 1f, 12, 7, false);
            Mesh cone = Frustum(6, 0.02f, false);
            Mesh bead = Rock(0, 2f, 0f, 1f, 8, 5, false);   // small round bits: eyes, pupils

            float a = ShellWidth * 0.5f, b = ShellHeight, c = ShellLength * 0.5f;
            var body = BossEvents.Empty(rig, "Body", Vector3.zero);
            var rnd = new System.Random(7);
            float Rn(float lo, float hi) => lo + (float)rnd.NextDouble() * (hi - lo);
            var ground = new List<Ground>();

            Transform Box(Transform p, Material m, Vector3 pos, Vector3 size, float yaw = 0f)
                => BossEvents.Part(p, PrimitiveType.Cube, m, pos, size, new Vector3(0f, yaw, 0f));
            Transform Cyl(Transform p, Material m, Vector3 basePos, float r, float h, int sides = 12)
                => Lump(p, m, Frustum(sides, 1f, true), basePos, new Vector3(r * 2f, h, r * 2f));
            Transform Dome(Transform p, Material m, Vector3 centre, float r, float squash = 1f)
                => Lump(p, m, sphere, centre, new Vector3(r * 2f, r * 2f * squash, r * 2f));
            void Arch(Transform p, Vector3 pos, float w, float h, float yaw = 0f)
            {
                var t = BossEvents.Empty(p, "Arch", pos);
                t.localRotation = Quaternion.Euler(0f, yaw, 0f);
                float side = h - w * 0.5f;
                Box(t, dark, new Vector3(0f, side * 0.5f, 0f), new Vector3(w, side, 0.3f));
                Lump(t, dark, Frustum(8, 1f, false), new Vector3(0f, side, -0.15f), new Vector3(w, 0.3f, w), new Vector3(90f, 0f, 0f));
            }
            Vector3 OnShell(float x, float z, out Vector3 nrm)
            {
                float k = Mathf.Max(0f, 1f - x * x / (a * a) - z * z / (c * c));
                float y = b * Mathf.Sqrt(k);
                nrm = new Vector3(x / (a * a), y / (b * b), z / (c * c)).normalized;
                return new Vector3(x, y, z);
            }

            // ---- The shell: a weathered dome, a pale belly rim, worn plates, moss and barnacles ----
            Lump(body, shell, Rock(1, 2.2f, 0.025f, 1f, 18, 11), Vector3.zero, new Vector3(ShellWidth, b * 2f, ShellLength));
            Lump(body, belly, Rock(2, 2.6f, 0.03f, 1f, 16, 6), new Vector3(0f, 0.6f, 0f), new Vector3(ShellWidth + 2.5f, 5f, ShellLength + 2.5f));
            // Marginal plates round the edge, just above the water.
            const int rimN = 22;
            float rimF = Mathf.Sqrt(1f - (4.5f / b) * (4.5f / b));
            for (int i = 0; i < rimN; i++)
            {
                float ang = (i + 0.5f) / rimN * Mathf.PI * 2f;
                var p = OnShell(Mathf.Cos(ang) * a * rimF, Mathf.Sin(ang) * c * rimF, out var nrm);
                LumpQ(body, i % 2 == 0 ? scuteA : scuteB, Rock(10 + i % 4, 3f, 0.09f, 1f, 6, 4), p + nrm * 0.3f,
                    new Vector3(7.2f, 4.4f, 2.2f), Quaternion.LookRotation(nrm, Vector3.up));
            }
            // Two rings of big worn scutes over the flanks (the mountain covers the middle).
            foreach (var (ringF, ringN, sz) in new[] { (0.8f, 16, 8f), (0.6f, 12, 7.5f) })
                for (int i = 0; i < ringN; i++)
                {
                    float ang = (i + (ringN == 12 ? 0.5f : 0f)) / ringN * Mathf.PI * 2f;
                    var p = OnShell(Mathf.Cos(ang) * a * ringF, Mathf.Sin(ang) * c * ringF, out var nrm);
                    var q = Quaternion.FromToRotation(Vector3.up, nrm) * Quaternion.Euler(0f, ang * Mathf.Rad2Deg, 0f);
                    float k = sz * Rn(0.85f, 1.05f);
                    LumpQ(body, (i + ringN) % 3 == 0 ? scuteB : scuteA, Rock(20 + i % 4, 3.4f, 0.07f, 1f, 6, 4), p - nrm * 0.1f, new Vector3(k, 1.6f, k * 0.9f), q);
                    if (rnd.NextDouble() < 0.35)
                        LumpQ(body, rnd.NextDouble() < 0.5 ? moss : mossDark, Rock(24 + i % 3, 2.4f, 0.2f, 1f, 6, 4), p + nrm * 0.55f,
                            new Vector3(k * Rn(0.35f, 0.7f), 0.7f, k * Rn(0.3f, 0.6f)), q * Quaternion.Euler(0f, Rn(0f, 360f), 0f));
                }
            // Barnacles low on the flanks: an old, old turtle.
            for (int i = 0; i < 12; i++)
            {
                float ang = Rn(0f, Mathf.PI * 2f), f = Rn(0.88f, 0.97f);
                var p = OnShell(Mathf.Cos(ang) * a * f, Mathf.Sin(ang) * c * f, out var nrm);
                float s = Rn(0.7f, 1.6f);
                LumpQ(body, barnacle, Rock(30 + i % 3, 2.2f, 0.15f, 0.6f, 6, 4), p + nrm * 0.6f, new Vector3(s, s * 0.8f, s), Quaternion.FromToRotation(Vector3.up, nrm));
            }

            // ---- The mountain on its back ----
            void G(Material m, int seed, float power, float noise, float top, int lon, int lat, Vector3 pos, Vector3 size, float yaw)
            {
                var t = Lump(body, m, Rock(seed, power, noise, top, lon, lat), pos, size, new Vector3(0f, yaw, 0f));
                ground.Add(new Ground { t = t, power = power });
            }
            G(rock, 40, 2.2f, 0.14f, 0.75f, 16, 9, new Vector3(0f, 11.5f, -1f), new Vector3(33f, 15f, 41f), 0f);
            G(rockDark, 41, 2f, 0.2f, 0.22f, 12, 9, new Vector3(-4f, 24f, -11f), new Vector3(22f, 36f, 20f), 20f);
            G(rock, 42, 2f, 0.2f, 0.3f, 11, 8, new Vector3(9f, 21f, -4f), new Vector3(14f, 24f, 14f), -30f);
            G(rockPale, 43, 2f, 0.18f, 0.35f, 10, 7, new Vector3(-11f, 18f, 2f), new Vector3(12f, 16f, 12f), 45f);
            G(rockDark, 44, 2.1f, 0.18f, 0.4f, 10, 7, new Vector3(6f, 16f, -16f), new Vector3(15f, 13f, 12f), 10f);
            G(rock, 45, 4f, 0.05f, 0.9f, 14, 8, new Vector3(1f, 17f, 8.5f), new Vector3(18f, 10f, 13f), 0f);   // the citadel's terrace
            // Boulders round the foot of it.
            for (int i = 0; i < 12; i++)
            {
                float ang = (i + Rn(0f, 0.6f)) / 12f * Mathf.PI * 2f;
                float x = Mathf.Cos(ang) * 16.5f, z = Mathf.Sin(ang) * 20.5f;
                var p = OnShell(x, z, out _);
                float s = Rn(3f, 5.5f);
                G(i % 3 == 0 ? rockDark : rock, 50 + i % 4, 2.3f, 0.2f, 0.7f, 7, 5, p + Vector3.up * s * 0.2f, new Vector3(s, s * 0.8f, s * 1.2f), Rn(0f, 360f));
            }

            // ---- The citadel: ancient pale stone, columns, arches and old green domes ----
            var cit = BossEvents.Empty(body, "Citadel", new Vector3(1f, 22f, 8.5f));
            cit.localScale = Vector3.one * 0.82f;   // the mountain stays the big shape; the citadel nestles in it
            Box(cit, stoneShade, new Vector3(0f, -0.1f, 0f), new Vector3(19f, 1.2f, 15f));            // paving
            // The retaining wall towards the bow, a row of arches along it.
            Box(cit, stone, new Vector3(0f, -4.6f, 7.6f), new Vector3(19f, 9f, 1.4f));
            Box(cit, stoneShade, new Vector3(0f, 0.25f, 7.9f), new Vector3(19.6f, 0.6f, 1.7f));
            for (int i = -3; i <= 3; i++)
            {
                float x = i * 2.6f;
                if (i == 0) Arch(cit, new Vector3(x, -9f, 8.35f), 2.4f, 5.6f);
                else Arch(cit, new Vector3(x, -7.6f, 8.35f), 1.5f, 3.8f);
                if (i < 3) Box(cit, stoneShade, new Vector3(x + 1.3f, -4.6f, 8.4f), new Vector3(0.5f, 9f, 0.4f));
            }
            // The great hall with its portico.
            Box(cit, stone, new Vector3(0f, 3.2f, -0.5f), new Vector3(11f, 6.4f, 8f));
            Box(cit, stoneShade, new Vector3(0f, 6.7f, -0.5f), new Vector3(11.8f, 0.6f, 8.8f));
            Arch(cit, new Vector3(0f, 0.5f, 3.55f), 2.6f, 4.6f);
            foreach (float sx in new[] { -1f, 1f })
                Arch(cit, new Vector3(sx * 5.55f, 1.6f, -0.5f), 1.2f, 3f, 90f);
            for (int i = 0; i < 6; i++)
            {
                float x = -5f + i * 2f;
                Box(cit, stoneShade, new Vector3(x, 0.65f, 4.6f), new Vector3(1.1f, 0.3f, 1.1f));
                if (i == 4) { Cyl(cit, stone, new Vector3(x, 0.5f, 4.6f), 0.42f, 3.1f, 10); continue; }   // one long since broken
                Cyl(cit, stone, new Vector3(x, 0.5f, 4.6f), 0.42f, 5.5f, 10);
                Box(cit, stoneShade, new Vector3(x, 5.95f, 4.6f), new Vector3(1.1f, 0.35f, 1.1f));
            }
            Box(cit, stoneShade, new Vector3(0f, 6.55f, 4.6f), new Vector3(12.2f, 0.9f, 1.6f));
            Box(cit, stone, new Vector3(0f, 7.2f, 4.4f), new Vector3(12.2f, 0.5f, 1.4f));
            // Drum and great dome, with a lantern on top.
            Cyl(cit, stone, new Vector3(0f, 6.8f, -0.5f), 3.6f, 2.6f, 16);
            for (int k = 0; k < 8; k++)
            {
                float ang = k * 45f;
                Vector3 o = Quaternion.Euler(0f, ang, 0f) * new Vector3(0f, 0f, 3.62f);
                Box(cit, dark, new Vector3(o.x, 8.1f, -0.5f + o.z), new Vector3(0.6f, 1.4f, 0.3f), ang);
            }
            Cyl(cit, stoneShade, new Vector3(0f, 9.35f, -0.5f), 3.95f, 0.4f, 16);
            Dome(cit, copper, new Vector3(0f, 9.6f, -0.5f), 3.7f, 0.92f);
            Cyl(cit, stone, new Vector3(0f, 12.6f, -0.5f), 0.7f, 1.3f, 10);
            Dome(cit, copper, new Vector3(0f, 13.9f, -0.5f), 0.85f);
            Lump(cit, bronze, cone, new Vector3(0f, 14.5f, -0.5f), new Vector3(0.3f, 1.6f, 0.3f));
            // Two slender towers flanking it: an old green dome and the colours on one, the beacon fire on the other.
            Vector3 beaconAt = Vector3.zero;
            foreach (float s in new[] { -1f, 1f })
            {
                Vector3 tp = new Vector3(s * 7.8f, 0f, 4.2f);
                Cyl(cit, stone, tp, 1.6f, 13f);
                Cyl(cit, stoneShade, tp + Vector3.up * 4.5f, 1.72f, 0.35f);
                Cyl(cit, stoneShade, tp + Vector3.up * 9f, 2.1f, 0.5f);
                Arch(cit, tp + new Vector3(0f, 1.6f, 1.52f), 0.9f, 2.2f);
                Arch(cit, tp + new Vector3(0f, 6f, 1.52f), 0.8f, 1.8f);
                Arch(cit, tp + new Vector3(0f, 10.2f, 1.52f), 0.8f, 1.8f);
                Cyl(cit, stoneShade, tp + Vector3.up * 13f, 1.95f, 0.5f);
                if (s < 0f)
                {
                    Dome(cit, copper, tp + Vector3.up * 13.5f, 1.6f, 1.25f);
                    Lump(cit, bronze, cone, tp + Vector3.up * 15.4f, new Vector3(0.25f, 1.2f, 0.25f));
                    Cyl(cit, bark, tp + Vector3.up * 15f, 0.13f, 6f, 6).name = "Flagpole";
                    Box(cit, cloth, tp + new Vector3(0f, 19.6f, 1.9f), new Vector3(0.1f, 2.4f, 3.6f));
                    Lump(cit, white, sphere, tp + new Vector3(0.09f, 19.7f, 1.9f), new Vector3(0.15f, 1f, 1f));   // the skull
                }
                else
                {
                    Lump(cit, bronze, Frustum(8, 1.6f, true), tp + Vector3.up * 13.5f, new Vector3(1.6f, 1f, 1.6f));   // the brazier
                    beaconAt = tp + Vector3.up * 14.9f;
                }
            }
            // Houses and an old temple stepping up the slope behind.
            Box(cit, stone, new Vector3(-5.5f, 2.5f, -7f), new Vector3(6f, 5f, 5f));
            Box(cit, stoneShade, new Vector3(-5.5f, 5.2f, -7f), new Vector3(6.6f, 0.4f, 5.6f));
            Dome(cit, copper, new Vector3(-5.5f, 5.4f, -7f), 2.2f, 0.85f);
            Arch(cit, new Vector3(-5.5f, 0.5f, -4.45f), 1.4f, 3f);
            Box(cit, stoneShade, new Vector3(5.5f, 3.5f, -7.5f), new Vector3(5.5f, 7f, 5f));
            Box(cit, stone, new Vector3(5.5f, 7.2f, -7.5f), new Vector3(6f, 0.4f, 5.5f));
            Arch(cit, new Vector3(4.3f, 3f, -4.95f), 1f, 2.4f);
            Arch(cit, new Vector3(6.7f, 3f, -4.95f), 1f, 2.4f);
            Box(cit, stone, new Vector3(0f, 6f, -13f), new Vector3(8f, 12f, 6.5f));
            for (int i = 0; i < 4; i++) Cyl(cit, stone, new Vector3(-3f + i * 2f, 5f, -9.4f), 0.38f, 5f, 10);
            Box(cit, stoneShade, new Vector3(0f, 10.2f, -9.4f), new Vector3(8.2f, 0.7f, 1.2f));
            Arch(cit, new Vector3(0f, 5f, -9.7f), 1.8f, 3.8f);
            Cyl(cit, stone, new Vector3(0f, 12f, -13f), 2.8f, 2f, 16);
            Dome(cit, copper, new Vector3(0f, 14f, -13f), 2.9f, 0.95f);
            Lump(cit, bronze, cone, new Vector3(0f, 16.6f, -13f), new Vector3(0.28f, 1.4f, 0.28f));
            // Broken columns and fallen stones at the front of the terrace.
            foreach (var (x, h) in new[] { (-8.6f, 3.2f), (-6.9f, 1.3f), (8.7f, 2.2f) })
                Cyl(cit, stone, new Vector3(x, 0.5f, 6.4f), 0.45f, h, 10);
            Box(cit, stoneShade, new Vector3(-7.6f, 0.75f, 5.4f), new Vector3(1.4f, 0.5f, 0.9f), 25f);
            // Ivy and moss on the old stone.
            for (int i = 0; i < 6; i++)
            {
                float h = Rn(2f, 5f);
                Lump(cit, i % 2 == 0 ? mossDark : moss, Rock(70 + i % 3, 2.2f, 0.2f, 1f, 6, 4), new Vector3(Rn(-9f, 9f), -h * 0.5f + 0.2f, 8.4f), new Vector3(Rn(1f, 2.2f), h, 0.5f));
            }
            foreach (var p in new[] { new Vector3(-5f, 0.7f, 2.5f), new Vector3(4.5f, 0.7f, 2f), new Vector3(-7.9f, 0.7f, -3f), new Vector3(8f, 0.7f, -2.5f) })
                Lump(cit, moss, Rock(73, 2.4f, 0.2f, 1f, 6, 4), p, new Vector3(Rn(2f, 3.5f), 0.6f, Rn(2f, 3.5f)));

            // ---- Pine forest and green over the rocks ----
            bool InCitadel(Vector3 p) => p.y > 17.5f && p.x > -8.5f && p.x < 10.5f && p.z > -4.5f && p.z < 16f;
            bool Buried(Vector3 p, Transform self)
            {
                foreach (var g in ground)
                {
                    if (g.t == self) continue;
                    Vector3 l = g.t.InverseTransformPoint(p) * 2f;
                    if (Mathf.Pow(Mathf.Abs(l.x), g.power) + Mathf.Pow(Mathf.Abs(l.y), g.power) + Mathf.Pow(Mathf.Abs(l.z), g.power) < 0.8f) return true;
                }
                return false;
            }
            var spots = new List<Vector3>();
            foreach (var g in ground)
            {
                var vs = g.t.GetComponent<MeshFilter>().sharedMesh.vertices;
                for (int i = 0; i + 2 < vs.Length; i += 3)
                {
                    Vector3 w0 = rig.InverseTransformPoint(g.t.TransformPoint(vs[i]));
                    Vector3 w1 = rig.InverseTransformPoint(g.t.TransformPoint(vs[i + 1]));
                    Vector3 w2 = rig.InverseTransformPoint(g.t.TransformPoint(vs[i + 2]));
                    Vector3 p = (w0 + w1 + w2) / 3f;
                    Vector3 nrm = Vector3.Cross(w1 - w0, w2 - w0).normalized;
                    if (Vector3.Dot(nrm, p - rig.InverseTransformPoint(g.t.position)) < 0f) nrm = -nrm;
                    if (nrm.y < 0.55f || p.y < 11f || p.y > 33f || InCitadel(p) || Buried(p, g.t)) continue;
                    spots.Add(p);
                }
            }
            for (int i = spots.Count - 1; i > 0; i--) { int j = rnd.Next(i + 1); (spots[i], spots[j]) = (spots[j], spots[i]); }
            var trees = new List<Vector3>();
            int mossPatches = 0;
            foreach (var p in spots)
            {
                bool clear = true;
                foreach (var t in trees) if ((t - p).sqrMagnitude < 2.6f * 2.6f) { clear = false; break; }
                if (!clear)
                {
                    if (mossPatches++ < 10)
                        Lump(body, rnd.NextDouble() < 0.5 ? moss : mossDark, Rock(74 + mossPatches % 3, 2.4f, 0.2f, 1f, 6, 4), p, new Vector3(Rn(2.5f, 4.5f), 0.9f, Rn(2.5f, 4.5f)), new Vector3(0f, Rn(0f, 360f), 0f));
                    continue;
                }
                if (trees.Count >= 36) continue;
                trees.Add(p);
                float h = Rn(3.4f, 6.2f);
                if (rnd.NextDouble() < 0.68)
                {
                    Lump(body, bark, Frustum(4, 0.6f, false), p + Vector3.down * 0.6f, new Vector3(0.5f, h * 0.3f + 0.6f, 0.5f));
                    Lump(body, pine, cone, p + Vector3.up * (h * 0.12f), new Vector3(h * 0.55f, h * 0.6f, h * 0.55f), new Vector3(0f, Rn(0f, 360f), 0f));
                    Lump(body, rnd.NextDouble() < 0.5 ? pine : pineLight, cone, p + Vector3.up * (h * 0.42f), new Vector3(h * 0.4f, h * 0.58f, h * 0.4f), new Vector3(0f, Rn(0f, 360f), 0f));
                }
                else
                {
                    Lump(body, bark, Frustum(4, 0.6f, false), p + Vector3.down * 0.6f, new Vector3(0.6f, h * 0.45f + 0.6f, 0.6f));
                    Lump(body, rnd.NextDouble() < 0.5 ? leaf : moss, Rock(100 + rnd.Next(3), 2.2f, 0.2f, 1f, 7, 5), p + Vector3.up * (h * 0.62f),
                        new Vector3(h * 0.85f, h * 0.6f, h * 0.85f), new Vector3(0f, Rn(0f, 360f), 0f));
                }
            }

            // ---- Waterfalls: springs in the rock, running down over the shell and off its rim ----
            var wv = new List<Vector3>();
            var wc = new List<Color>();
            var wt = new List<int>();
            void Fall(Vector3 start, Vector2 dir, float w0, float w1)
            {
                dir.Normalize();
                Vector3 d3 = new Vector3(dir.x, 0f, dir.y), side = new Vector3(-dir.y, 0f, dir.x);
                var pts = new List<Vector3>();
                for (int i = 0; i < 80; i++)
                {
                    float sd = i * 0.6f;
                    float x = start.x + dir.x * sd, z = start.z + dir.y * sd;
                    float e = x * x / (a * a) + z * z / (c * c);
                    float off = Mathf.Lerp(0.9f, 2.2f, Mathf.InverseLerp(0.45f, 1f, e));
                    float y = Mathf.Max(b * Mathf.Sqrt(Mathf.Max(0f, 1f - e)) + off, start.y - sd * 1.7f);
                    pts.Add(new Vector3(x, y, z));
                    if (e >= 0.97f) break;
                }
                // Tumbling off the rim into the sea.
                Vector3 lip = pts[pts.Count - 1];
                pts.Add(lip + d3 * 0.9f + Vector3.down * 1.6f);
                pts.Add(lip + d3 * 1.3f + Vector3.down * (lip.y + 1f));
                int n = pts.Count, b0 = wv.Count;
                for (int layer = 0; layer < 2; layer++)
                {
                    int lb = wv.Count;
                    float wm = layer == 0 ? 1f : 0.45f, alpha = layer == 0 ? 0.55f : 0.9f;
                    for (int i = 0; i < n; i++)
                    {
                        float f = i / (float)(n - 1);
                        float w = Mathf.Lerp(w0, w1, f) * 0.5f * wm;
                        Vector3 lift = layer == 0 ? Vector3.zero : Vector3.up * 0.12f + d3 * 0.05f;
                        wv.Add(pts[i] - side * w + lift);
                        wv.Add(pts[i] + side * w + lift);
                        var col = new Color(1f, 1f, 1f, alpha * Mathf.Min(1f, i / 2f));
                        wc.Add(col); wc.Add(col);
                    }
                    for (int i = 0; i < n - 1; i++)
                    {
                        int q = lb + i * 2;
                        wt.Add(q); wt.Add(q + 2); wt.Add(q + 1);
                        wt.Add(q + 1); wt.Add(q + 2); wt.Add(q + 3);
                    }
                }
                // White water where it lands.
                Vector3 land = lip + d3 * 1.5f;
                land.y = 3.1f;
                Lump(body, foam, Rock(90 + b0 % 3, 2f, 0.25f, 0.6f, 8, 5), land, new Vector3(w1 * 1.4f, 1.4f, w1), new Vector3(0f, Mathf.Atan2(dir.x, dir.y) * Mathf.Rad2Deg + 90f, 0f));
            }
            Fall(new Vector3(-13f, 17f, 4f), new Vector2(-1f, 0.15f), 2.2f, 3.6f);
            Fall(new Vector3(12f, 16.5f, 9f), new Vector2(1f, 0.5f), 2f, 3.4f);
            Fall(new Vector3(-9f, 17f, -15f), new Vector2(-0.6f, -1f), 1.8f, 3f);
            Fall(new Vector3(9f, 17f, -14f), new Vector2(0.55f, -1f), 1.6f, 2.8f);
            var waterMesh = new Mesh { name = "Tortuga Waterfalls" };
            waterMesh.SetVertices(wv);
            waterMesh.SetColors(wc);
            waterMesh.SetTriangles(wt, 0);
            waterMesh.RecalculateNormals();
            waterMesh.RecalculateBounds();
            ownedMeshes.Add(waterMesh);
            var falls = new GameObject("Waterfalls");
            falls.transform.SetParent(body, false);
            falls.AddComponent<MeshFilter>().sharedMesh = waterMesh;
            var fr = falls.AddComponent<MeshRenderer>();
            fr.sharedMaterial = WaterMaterial;
            fr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            // ---- Head and neck: a heavy, wise old head, craggy brows and calm half-closed eyes ----
            // The neck reaches up and forward so the head rides well clear of the water.
            Vector3 hp = new Vector3(0f, 8.5f, c + 7f);
            var neckPts = ShipOrnaments.Bez(new Vector3(0f, 1f, c - 7f), new Vector3(0f, 2.5f, c), new Vector3(0f, 6f, c + 3f), hp + new Vector3(0f, -0.5f, 1f), 12);
            System.Func<float, float> neckR = f => Mathf.Lerp(6.2f, 4.3f, f);
            var neckMesh = ShipOrnaments.TubeMesh(neckPts, neckR, 12);
            ownedMeshes.Add(neckMesh);
            Lump(body, skin, neckMesh, Vector3.zero, Vector3.one).name = "Neck";
            // Deep folds of old skin round the neck, and plates along its top.
            foreach (var (f, fold) in new[] { (0.5f, 0.42f), (0.68f, 0.3f), (0.86f, 0.36f) })
            {
                int i0 = Mathf.Min(11, Mathf.FloorToInt(f * 12f));
                Vector3 pc = Vector3.Lerp(neckPts[i0], neckPts[i0 + 1], f * 12f - i0);
                Vector3 tan = (neckPts[i0 + 1] - neckPts[i0]).normalized;
                Vector3 u = Vector3.Cross(tan, Vector3.right).normalized, v = Vector3.Cross(tan, u);
                float r = neckR(f) * 0.98f;
                var ring = new List<Vector3>();
                for (int k = 0; k <= 12; k++)
                {
                    float an = k / 12f * Mathf.PI * 2f;
                    ring.Add(pc + (u * Mathf.Cos(an) + v * Mathf.Sin(an)) * r * (1f + 0.08f * Mathf.Sin(an * 2f + f * 9f)) + tan * Mathf.Sin(an * 3f + f * 5f) * 0.5f);
                }
                var rm = ShipOrnaments.TubeMesh(ring, _ => fold, 4);
                ownedMeshes.Add(rm);
                Lump(body, skinDark, rm, Vector3.zero, Vector3.one);
            }
            for (int i = 4; i <= 10; i += 2)
            {
                float f = i / 12f;
                Vector3 tan = (neckPts[i + 1] - neckPts[i - 1]).normalized;
                Vector3 up = Vector3.Cross(Vector3.right, tan).normalized;
                if (up.y < 0f) up = -up;
                LumpQ(body, skinDark, Rock(60 + i % 3, 3f, 0.12f, 1f, 6, 4), neckPts[i] + up * neckR(f) * 0.92f,
                    new Vector3(3.4f, 1.1f, 3f), Quaternion.LookRotation(tan, up));
            }

            head = BossEvents.Empty(rig, "Head", hp);
            Lump(head, skin, Rock(61, 2.6f, 0.04f, 1f, 16, 10, true, 0.75f), new Vector3(0f, 1.8f, 4.5f), new Vector3(10.5f, 8.5f, 12.5f));       // skull
            Lump(head, beak, Rock(62, 2.4f, 0.03f, 1f, 12, 8, true, 0.55f), new Vector3(0f, 0.4f, 10f), new Vector3(7.4f, 4.6f, 5.6f));           // upper beak
            Lump(head, beak, Rock(63, 2.2f, 0.03f, 1f, 10, 6, true, 0.4f), new Vector3(0f, -0.9f, 12.1f), new Vector3(2.8f, 2.8f, 2.4f), new Vector3(40f, 0f, 0f));   // the hook
            Lump(head, skinDark, Rock(64, 2.4f, 0.05f, 1f, 12, 8, true, 0.6f), new Vector3(0f, -1.6f, 7.4f), new Vector3(8f, 3f, 8.4f));         // lower jaw
            Lump(head, dark, bead, new Vector3(0f, -1.2f, 8f), new Vector3(7.2f, 0.2f, 5.2f));                                               // mouth line
            for (int i = 0; i < 3; i++)   // throat folds
                Lump(head, i % 2 == 0 ? skinDark : skin, Rock(65 + i, 2.4f, 0.12f, 1f, 8, 5), new Vector3(0f, -3.4f + i * 0.2f, 2.2f + i * 2.2f), new Vector3(7.5f - i, 1.6f, 2.6f));
            foreach (float s in new[] { -1f, 1f })
            {
                Lump(head, skin, Rock(68, 2.4f, 0.12f, 1f, 8, 6), new Vector3(s * 3.4f, -2.2f, 3.4f), new Vector3(4.6f, 4.6f, 6.4f));                // jowls
                Lump(head, dark, bead, new Vector3(s * 4.75f, 2.8f, 7.2f), Vector3.one * 2.4f);                                                  // eye
                Lump(head, iris, bead, new Vector3(s * 5.75f, 2.6f, 7.6f), new Vector3(0.45f, 1.05f, 1.05f));
                Lump(head, dark, bead, new Vector3(s * 5.95f, 2.55f, 7.65f), new Vector3(0.2f, 0.5f, 0.42f));
                Lump(head, skinDark, Rock(69, 2.5f, 0.06f, 1f, 8, 5), new Vector3(s * 4.8f, 3.45f, 7.25f), new Vector3(3.2f, 2f, 3.2f), new Vector3(-6f, 0f, s * -12f));   // heavy upper lid
                Lump(head, skinDark, Rock(69, 2.5f, 0.06f, 1f, 8, 5), new Vector3(s * 4.85f, 1.75f, 7.3f), new Vector3(2.8f, 1f, 2.8f));                                  // lower lid
                Lump(head, skinDark, Rock(66, 2.4f, 0.15f, 1f, 10, 6), new Vector3(s * 3.6f, 4.7f, 6.6f), new Vector3(4.4f, 1.8f, 4.6f), new Vector3(0f, s * 12f, s * -14f)); // brow
                for (int i = 0; i < 3; i++)   // plates on the cheeks
                    Lump(head, skinDark, Rock(20 + i, 3.2f, 0.08f, 1f, 6, 4), new Vector3(s * 4.9f, 0.4f + i * 0.9f, 2f + i * 1.4f), new Vector3(1.1f, 2.2f, 2.4f), new Vector3(0f, s * 10f, 0f));
            }
            for (int i = 0; i < 5; i++)   // craggy plates on the crown
                Lump(head, i % 2 == 0 ? skinDark : scuteB, Rock(20 + i % 4, 3f, 0.1f, 1f, 6, 4), new Vector3(Rn(-2.5f, 2.5f), 5.7f + Rn(-0.2f, 0.2f), 0.6f + i * 1.3f), new Vector3(3f, 0.9f, 2.6f), new Vector3(Rn(-6f, 6f), Rn(0f, 360f), 0f));
            Lump(head, moss, Rock(74, 2.4f, 0.2f, 1f, 6, 4), new Vector3(0.5f, 6.05f, 1.5f), new Vector3(4f, 0.8f, 3.2f));
            foreach (var p in new[] { new Vector3(-4.6f, -0.6f, 1.5f), new Vector3(4.3f, 0.4f, 0.8f), new Vector3(-2f, 5.2f, -0.2f) })
                Lump(head, barnacle, Rock(30, 2.2f, 0.15f, 0.6f, 6, 4), p, Vector3.one * 0.9f);

            // ---- Four flippers: long front paddles, short rear ones ----
            void Flipper(float x, float z, float len, float phase, int seed)
            {
                var pivot = BossEvents.Empty(rig, "Flipper", new Vector3(x, -1.8f, z));
                float s = Mathf.Sign(x);
                Lump(pivot, skin, Rock(seed, 2.3f, 0.06f, 1f, 14, 8), new Vector3(s * len * 0.45f, 0f, 0f), new Vector3(len, 2.2f, len * 0.34f));
                for (int i = 0; i < 3; i++)   // heavy scales over the top
                {
                    float f = 0.15f + i * 0.27f;
                    Lump(pivot, skinDark, Rock(20 + i % 4, 3f, 0.12f, 1f, 6, 4), new Vector3(s * len * f, 0.9f, len * 0.05f * (i % 2 == 0 ? 1f : -1f)),
                        new Vector3(len * 0.2f, 0.9f, len * 0.16f), new Vector3(0f, i * 25f, 0f));
                }
                flippers.Add(pivot); flipperPhase.Add(phase);
            }
            Flipper(-a + 3f, c * 0.45f, 24f, 0f, 81);
            Flipper(a - 3f, c * 0.45f, 24f, 0f, 82);
            Flipper(-a + 4f, -c * 0.6f, 13f, 1.6f, 83);
            Flipper(a - 4f, -c * 0.6f, 13f, 1.6f, 84);
            Lump(body, skin, Rock(85, 2.2f, 0.06f, 1f, 10, 6, true, 0.3f), new Vector3(0f, 0.5f, -c - 2.5f), new Vector3(4.5f, 3.2f, 8f), new Vector3(0f, 180f, 0f));   // tail

            // Merge everything into a few meshes per part, then light the beacon (it pulses on its own).
            CombineInto(body);
            CombineInto(head);
            foreach (var f in flippers) CombineInto(f);
            beacon = Lump(cit, fire, sphere, beaconAt, Vector3.one * 1.6f);
            beacon.name = "Beacon";
        }

        static Transform Lump(Transform parent, Material m, Mesh mesh, Vector3 pos, Vector3 size, Vector3 euler = default)
            => LumpQ(parent, m, mesh, pos, size, Quaternion.Euler(euler));

        static Transform LumpQ(Transform parent, Material m, Mesh mesh, Vector3 pos, Vector3 size, Quaternion rot)
        {
            var go = new GameObject("Part");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = rot;
            go.transform.localScale = size;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = m;
            return go.transform;
        }

        /// <summary>Merge every mesh under <paramref name="group"/> into one mesh per material.</summary>
        void CombineInto(Transform group)
        {
            var byMat = new Dictionary<Material, List<CombineInstance>>();
            var verts = new Dictionary<Material, int>();
            var kill = new List<GameObject>();
            Matrix4x4 inv = group.worldToLocalMatrix;
            foreach (var mf in group.GetComponentsInChildren<MeshFilter>())
            {
                var mr = mf.GetComponent<MeshRenderer>();
                if (mr == null || mf.sharedMesh == null || mr.sharedMaterial == null) continue;
                if (!byMat.TryGetValue(mr.sharedMaterial, out var list)) { list = new List<CombineInstance>(); byMat[mr.sharedMaterial] = list; verts[mr.sharedMaterial] = 0; }
                list.Add(new CombineInstance { mesh = mf.sharedMesh, transform = inv * mf.transform.localToWorldMatrix });
                verts[mr.sharedMaterial] += mf.sharedMesh.vertexCount;
                kill.Add(mf.gameObject);
            }
            foreach (var go in kill) if (go) DestroyImmediate(go);
            foreach (var kv in byMat)
            {
                var mesh = new Mesh { name = "Tortuga " + group.name };
                if (verts[kv.Key] > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                mesh.CombineMeshes(kv.Value.ToArray(), true, true);
                mesh.RecalculateBounds();
                ownedMeshes.Add(mesh);
                var go = new GameObject(kv.Key.name);
                go.transform.SetParent(group, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = kv.Key;
                if (kv.Key == waterMat) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        /// <summary>
        /// A unit lump of rock: a superellipsoid (power 2 is an egg, higher is blockier) roughened by noise,
        /// narrowed towards its top by <paramref name="top"/> (for peaks) and towards +z by <paramref name="snout"/>.
        /// Flat-shaded by default, so it reads as weathered stone. Shared between turtles.
        /// </summary>
        static Mesh Rock(int seed, float power, float noise, float top = 1f, int lon = 12, int lat = 8, bool flat = true, float snout = 1f)
        {
            string key = $"rock{seed}/{power}/{noise}/{top}/{lon}/{lat}/{flat}/{snout}";
            if (meshCache.TryGetValue(key, out var cached) && cached != null) return cached;
            var rnd = new System.Random(seed * 7919 + 17);
            const int W = 5;
            var dirs = new Vector3[W];
            var freq = new float[W];
            var ph = new float[W];
            for (int i = 0; i < W; i++)
            {
                dirs[i] = new Vector3((float)rnd.NextDouble() * 2f - 1f, (float)rnd.NextDouble() * 2f - 1f, (float)rnd.NextDouble() * 2f - 1f).normalized;
                freq[i] = 2.5f + (float)rnd.NextDouble() * 4f;
                ph[i] = (float)rnd.NextDouble() * 6.283f;
            }
            Vector3 P(Vector3 d)
            {
                float s = Mathf.Pow(Mathf.Pow(Mathf.Abs(d.x), power) + Mathf.Pow(Mathf.Abs(d.y), power) + Mathf.Pow(Mathf.Abs(d.z), power), -1f / power);
                var p = d * s * 0.5f;
                float fy = Mathf.InverseLerp(-0.5f, 0.5f, p.y), fz = Mathf.InverseLerp(-0.5f, 0.5f, p.z);
                float k = Mathf.Lerp(1f, top, fy * fy);
                p.x *= k * Mathf.Lerp(1f, snout, fz);
                p.z *= k;
                p.y *= Mathf.Lerp(1f, snout, fz);
                float n = 0f;
                for (int i = 0; i < W; i++) n += Mathf.Sin(Vector3.Dot(d, dirs[i]) * freq[i] + ph[i]);
                n = n / W + ((float)rnd.NextDouble() - 0.5f) * 0.6f;
                return p * (1f + n * noise);
            }
            var v = new List<Vector3>();
            var t = new List<int>();
            v.Add(P(Vector3.up));
            for (int i = 1; i < lat; i++)
            {
                float phi = i / (float)lat * Mathf.PI;
                for (int j = 0; j < lon; j++)
                {
                    float th = j / (float)lon * Mathf.PI * 2f;
                    v.Add(P(new Vector3(Mathf.Sin(phi) * Mathf.Cos(th), Mathf.Cos(phi), Mathf.Sin(phi) * Mathf.Sin(th))));
                }
            }
            v.Add(P(Vector3.down));
            int bottom = v.Count - 1;
            for (int j = 0; j < lon; j++) { t.Add(0); t.Add(1 + (j + 1) % lon); t.Add(1 + j); }
            for (int i = 0; i < lat - 2; i++)
                for (int j = 0; j < lon; j++)
                {
                    int a0 = 1 + i * lon + j, b0 = 1 + i * lon + (j + 1) % lon, a2 = a0 + lon, b2 = b0 + lon;
                    t.Add(a0); t.Add(b0); t.Add(a2);
                    t.Add(b0); t.Add(b2); t.Add(a2);
                }
            int lastRow = 1 + (lat - 2) * lon;
            for (int j = 0; j < lon; j++) { t.Add(bottom); t.Add(lastRow + j); t.Add(lastRow + (j + 1) % lon); }
            if (flat)
            {
                var fv = new List<Vector3>(t.Count);
                var ft = new List<int>(t.Count);
                for (int i = 0; i < t.Count; i++) { fv.Add(v[t[i]]); ft.Add(i); }
                v = fv; t = ft;
            }
            var m = new Mesh { name = "Rock" };
            m.SetVertices(v);
            m.SetTriangles(t, 0);
            m.RecalculateNormals();
            m.RecalculateBounds();
            meshCache[key] = m;
            return m;
        }

        /// <summary>A unit frustum: base (0.5 radius) at y = 0, top (0.5 * <paramref name="top"/>) at y = 1, capped.</summary>
        static Mesh Frustum(int sides, float top, bool smooth)
        {
            string key = $"frustum{sides}/{top}/{smooth}";
            if (meshCache.TryGetValue(key, out var cached) && cached != null) return cached;
            var v = new List<Vector3>();
            var nr = new List<Vector3>();
            var t = new List<int>();
            float r0 = 0.5f, r1 = 0.5f * top, slope = r0 - r1;
            void Tri(int i0, int i1, int i2, Vector3 want)
            {
                if (Vector3.Dot(Vector3.Cross(v[i1] - v[i0], v[i2] - v[i0]), want) < 0f) { t.Add(i0); t.Add(i2); t.Add(i1); }
                else { t.Add(i0); t.Add(i1); t.Add(i2); }
            }
            for (int i = 0; i < sides; i++)
            {
                float a0 = i / (float)sides * Mathf.PI * 2f, a1 = (i + 1) / (float)sides * Mathf.PI * 2f;
                Vector3 d0 = new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0)), d1 = new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1));
                Vector3 n0, n1;
                if (smooth) { n0 = (d0 + Vector3.up * slope).normalized; n1 = (d1 + Vector3.up * slope).normalized; }
                else n0 = n1 = ((d0 + d1).normalized + Vector3.up * slope).normalized;
                int s = v.Count;
                v.Add(d0 * r0); v.Add(d1 * r0); v.Add(d1 * r1 + Vector3.up); v.Add(d0 * r1 + Vector3.up);
                nr.Add(n0); nr.Add(n1); nr.Add(n1); nr.Add(n0);
                Vector3 want = (n0 + n1).normalized;
                Tri(s, s + 1, s + 2, want);
                Tri(s, s + 2, s + 3, want);
                // Caps.
                int cb = v.Count;
                v.Add(Vector3.zero); v.Add(d0 * r0); v.Add(d1 * r0);
                nr.Add(Vector3.down); nr.Add(Vector3.down); nr.Add(Vector3.down);
                Tri(cb, cb + 1, cb + 2, Vector3.down);
                if (top > 0.05f)
                {
                    int ct = v.Count;
                    v.Add(Vector3.up); v.Add(d0 * r1 + Vector3.up); v.Add(d1 * r1 + Vector3.up);
                    nr.Add(Vector3.up); nr.Add(Vector3.up); nr.Add(Vector3.up);
                    Tri(ct, ct + 1, ct + 2, Vector3.up);
                }
            }
            var m = new Mesh { name = "Frustum" };
            m.SetVertices(v);
            m.SetNormals(nr);
            m.SetTriangles(t, 0);
            m.RecalculateBounds();
            meshCache[key] = m;
            return m;
        }

        /// <summary>Clear, see-through water for the falls (unlit, alpha-blended, both faces).</summary>
        static Material WaterMaterial
        {
            get
            {
                if (waterMat != null) return waterMat;
                var sh = Shader.Find("Universal Render Pipeline/Particles/Unlit");
                if (sh == null) return waterMat = ShipMaterials.Lit(new Color(0.75f, 0.88f, 0.95f), 0.8f, true);
                var m = new Material(sh) { name = "Tortuga Waterfall" };
                m.SetTexture("_BaseMap", Texture2D.whiteTexture);
                m.mainTexture = Texture2D.whiteTexture;
                m.SetColor("_BaseColor", new Color(0.82f, 0.93f, 1f, 0.7f));
                m.SetFloat("_Surface", 1f);
                m.SetFloat("_Blend", 0f);
                m.SetOverrideTag("RenderType", "Transparent");
                m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                m.SetFloat("_SrcBlendAlpha", (float)UnityEngine.Rendering.BlendMode.One);
                m.SetFloat("_DstBlendAlpha", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                m.SetFloat("_ZWrite", 0f);
                m.SetFloat("_Cull", 0f);
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
                return waterMat = m;
            }
        }
    }
}
