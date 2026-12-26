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
        }

        void OnDestroy()
        {
            if (Active == this) Active = null;
            if (rig) Destroy(rig.gameObject);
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
            if (Diving)
            {
                // Down and away; gone once it's deep.
                if (buoy) buoy.enabled = false;
                ship.sailLevel = 1;
                if (rb) rb.AddForce(Vector3.down * 6f, ForceMode.Acceleration);
                if (Time.time - diveStart > 7f) Destroy(gameObject);
                return;
            }
            // A slow, wide circle while it's defended; still before that.
            ship.controlsEnabled = true;
            ship.sailLevel = Defending ? 1 : 0;
            ship.speedMultiplier = 0.32f;
            ship.steerInput = Defending ? 0.18f : 0f;
            if (Defending && Progress01 >= 1f) BossEvents.Send(this, health, EvDive, null, transform.position);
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
            float vis = Diving || dead ? Mathf.Min(0f, y) : 0f;
            rig.position = new Vector3(transform.position.x, sea - 3f - settle + vis, transform.position.z);
            rig.rotation = Quaternion.LookRotation(Ballistics.Flat(transform.forward), Vector3.up)
                * Quaternion.Euler(Diving ? Mathf.Min(25f, (Time.time - diveStart) * 6f) : 0f, 0f, Mathf.Sin(Time.time * 0.4f) * 1.2f);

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
                head.localRotation = Quaternion.Euler(Mathf.Sin(t * 0.5f) * 5f + (Diving ? 20f : 0f), Mathf.Sin(t * 0.23f) * 22f, 0f);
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

        void BuildTurtle()
        {
            rig = new GameObject("Tortuga").transform;
            var skin = ShipMaterials.Lit(new Color(0.38f, 0.47f, 0.33f), 0.25f);
            var skinDark = ShipMaterials.Lit(new Color(0.27f, 0.35f, 0.24f), 0.2f);
            var shell = ShipMaterials.Lit(new Color(0.27f, 0.29f, 0.19f), 0.3f);
            var scute = ShipMaterials.Lit(new Color(0.45f, 0.41f, 0.24f), 0.25f);
            var rim = ShipMaterials.Lit(new Color(0.66f, 0.6f, 0.4f), 0.2f);
            var beak = ShipMaterials.Lit(new Color(0.58f, 0.52f, 0.32f), 0.4f);
            var dark = ShipMaterials.Lit(new Color(0.05f, 0.05f, 0.05f), 0.7f);
            var white = ShipMaterials.Lit(new Color(0.95f, 0.93f, 0.85f), 0.6f);
            var barnacle = ShipMaterials.Lit(new Color(0.82f, 0.8f, 0.72f), 0.1f);
            var stone = ShipMaterials.Lit(new Color(0.63f, 0.6f, 0.54f), 0.12f);
            var stoneDark = ShipMaterials.Lit(new Color(0.45f, 0.43f, 0.4f), 0.1f);
            var roof = ShipMaterials.Lit(new Color(0.55f, 0.2f, 0.15f), 0.25f, true);   // double-sided: cone winding unchecked
            var moss = ShipMaterials.Lit(new Color(0.3f, 0.47f, 0.18f), 0.1f);
            var wood = ShipMaterials.Lit(new Color(0.35f, 0.22f, 0.12f), 0.2f);
            var cloth = ShipMaterials.Lit(new Color(0.08f, 0.08f, 0.08f), 0.2f, true);
            var fire = ShipMaterials.Emissive(new Color(1f, 0.55f, 0.15f), 3f);

            float a = ShellWidth * 0.5f, b = ShellHeight, c = ShellLength * 0.5f;
            // The shell: a high dome, a pale rim at the waterline, and plates over the top.
            BossEvents.Ball(rig, shell, Vector3.zero, new Vector3(ShellWidth, b * 2f, ShellLength));
            BossEvents.Ball(rig, rim, new Vector3(0f, -0.4f, 0f), new Vector3(ShellWidth + 3f, 4.5f, ShellLength + 3f));
            void Plate(float x, float z, float size)
            {
                float k = 1f - (x * x) / (a * a) - (z * z) / (c * c);
                if (k <= 0.05f) return;
                float y = b * Mathf.Sqrt(k);
                Vector3 n = new Vector3(x / (a * a), y / (b * b), z / (c * c)).normalized;
                var p = BossEvents.Ball(rig, scute, new Vector3(x, y - 0.25f, z), new Vector3(size, 1.4f, size * 1.15f));
                p.localRotation = Quaternion.FromToRotation(Vector3.up, n);
            }
            foreach (float z in new[] { -20f, -10f, 0f, 10f, 20f }) Plate(0f, z, 10f);
            foreach (float s in new[] { -1f, 1f })
                foreach (float z in new[] { -15f, -4f, 7f, 17f }) Plate(s * 13f, z, 9f);
            foreach (float s in new[] { -1f, 1f })
                foreach (float z in new[] { -10f, 2f, 13f }) Plate(s * 19f, z, 6.5f);
            // Barnacles on the flanks: an old, old turtle.
            var rand = new System.Random(7);
            for (int i = 0; i < 26; i++)
            {
                float ang = (float)rand.NextDouble() * Mathf.PI * 2f;
                float x = Mathf.Cos(ang) * a * 0.93f, z = Mathf.Sin(ang) * c * 0.93f;
                float sz = 0.8f + (float)rand.NextDouble() * 1.3f;
                BossEvents.Ball(rig, barnacle, new Vector3(x, 1.5f + (float)rand.NextDouble() * 3f, z), new Vector3(sz, sz * 0.7f, sz));
            }

            // Head and neck: a heavy, wise old head with a hooked beak and hooded eyes.
            // The neck reaches up and forward so the head rides well clear of the water.
            var neck = BossEvents.Ball(rig, skin, new Vector3(0f, 3.2f, c + 2f), new Vector3(11f, 9f, 16f), new Vector3(-28f, 0f, 0f));
            head = BossEvents.Empty(rig, "Head", new Vector3(0f, 6.5f, c + 5.5f));
            BossEvents.Ball(head, skin, new Vector3(0f, 1.5f, 5f), new Vector3(11f, 9f, 13f));
            BossEvents.Ball(head, skinDark, new Vector3(0f, 4.6f, 4.5f), new Vector3(8f, 2.5f, 9f));   // brow ridge
            BossEvents.Ball(head, beak, new Vector3(0f, -0.4f, 10.6f), new Vector3(6f, 5f, 4.5f));
            BossEvents.Ball(head, beak, new Vector3(0f, -1.6f, 11.6f), new Vector3(2.6f, 2.8f, 2.4f), new Vector3(30f, 0f, 0f));   // the hook
            BossEvents.Ball(head, dark, new Vector3(0f, -1.1f, 9.4f), new Vector3(9.6f, 0.4f, 5.5f));    // mouth line
            foreach (float s in new[] { -1f, 1f })
            {
                BossEvents.Ball(head, dark, new Vector3(s * 4.6f, 2.6f, 7.4f), new Vector3(2.2f, 2.2f, 2.2f));
                BossEvents.Ball(head, white, new Vector3(s * 5.2f, 3f, 8f), new Vector3(0.55f, 0.55f, 0.55f));
                // Heavy upper lids: half-closed, patient eyes.
                BossEvents.Ball(head, skinDark, new Vector3(s * 4.5f, 3.6f, 7.3f), new Vector3(3f, 1.4f, 2.9f), new Vector3(-12f, 0f, s * -10f));
                BossEvents.Ball(head, skinDark, new Vector3(s * 3.2f, -0.6f, 4f), new Vector3(1.2f, 1.2f, 1.2f));   // scales
                BossEvents.Ball(head, skinDark, new Vector3(s * 4f, 1f, 2f), new Vector3(1.6f, 1.4f, 1.6f));
            }
            neck.name = "Neck";

            // Four flippers: long front paddles, short rear ones.
            void Flipper(float x, float z, float len, float phase)
            {
                var pivot = BossEvents.Empty(rig, "Flipper", new Vector3(x, -1.8f, z));
                BossEvents.Ball(pivot, skin, new Vector3(Mathf.Sign(x) * len * 0.45f, 0f, 0f), new Vector3(len, 1.6f, len * 0.36f));
                BossEvents.Ball(pivot, skinDark, new Vector3(Mathf.Sign(x) * len * 0.6f, 0.6f, 0f), new Vector3(len * 0.45f, 0.6f, len * 0.2f));
                flippers.Add(pivot); flipperPhase.Add(phase);
            }
            Flipper(-a + 3f, c * 0.45f, 24f, 0f);
            Flipper(a - 3f, c * 0.45f, 24f, 0f);
            Flipper(-a + 4f, -c * 0.6f, 13f, 1.6f);
            Flipper(a - 4f, -c * 0.6f, 13f, 1.6f);
            BossEvents.Ball(rig, skin, new Vector3(0f, -0.5f, -c - 2f), new Vector3(4f, 3f, 7f));   // tail

            // The ancient castle on its back: a walled court, four round towers and a tall keep with a beacon.
            float top = b - 1.2f;
            Transform castle = BossEvents.Empty(rig, "Castle", new Vector3(0f, top, -1f));
            castle.localScale = Vector3.one * 0.85f;   // a little smaller, so the shell still reads as the main shape
            const float cw = 22f, cl = 26f, wallH = 6f;
            BossEvents.Part(castle, PrimitiveType.Cube, stoneDark, new Vector3(0f, -0.4f, 0f), new Vector3(cw + 4f, 3f, cl + 4f));   // footing
            void Wall(Vector3 at, Vector3 size)
            {
                BossEvents.Part(castle, PrimitiveType.Cube, stone, at + Vector3.up * wallH * 0.5f, size + Vector3.up * wallH);
                // Battlements along the top.
                bool alongX = size.x > size.z;
                float len = alongX ? size.x : size.z;
                int n = Mathf.FloorToInt(len / 2.4f);
                for (int i = 0; i < n; i++)
                {
                    float o = -len * 0.5f + 1.2f + i * 2.4f;
                    Vector3 p = at + Vector3.up * (wallH + 0.6f) + (alongX ? new Vector3(o, 0f, 0f) : new Vector3(0f, 0f, o));
                    BossEvents.Part(castle, PrimitiveType.Cube, stone, p, new Vector3(1.2f, 1.2f, 1.4f));
                }
            }
            Wall(new Vector3(0f, 0f, cl * 0.5f), new Vector3(cw, 0f, 1.6f));
            Wall(new Vector3(0f, 0f, -cl * 0.5f), new Vector3(cw, 0f, 1.6f));
            Wall(new Vector3(cw * 0.5f, 0f, 0f), new Vector3(1.6f, 0f, cl));
            Wall(new Vector3(-cw * 0.5f, 0f, 0f), new Vector3(1.6f, 0f, cl));
            BossEvents.Part(castle, PrimitiveType.Cube, dark, new Vector3(0f, 2f, cl * 0.5f + 0.5f), new Vector3(4.2f, 4f, 1f));   // gate
            BossEvents.Ball(castle, dark, new Vector3(0f, 4f, cl * 0.5f + 0.5f), new Vector3(4.2f, 2.6f, 1f));

            var cone = ConeMesh();
            void Tower(Vector3 at, float r, float h, bool roofed)
            {
                BossEvents.Part(castle, PrimitiveType.Cylinder, stone, at + Vector3.up * h * 0.5f, new Vector3(r * 2f, h * 0.5f, r * 2f));
                BossEvents.Part(castle, PrimitiveType.Cylinder, stoneDark, at + Vector3.up * (h + 0.4f), new Vector3(r * 2.3f, 0.4f, r * 2.3f));
                for (int i = 0; i < 8; i++)
                {
                    float ang = i / 8f * Mathf.PI * 2f;
                    BossEvents.Part(castle, PrimitiveType.Cube, stone, at + new Vector3(Mathf.Cos(ang) * r * 1.05f, h + 1.3f, Mathf.Sin(ang) * r * 1.05f), new Vector3(1.1f, 1.2f, 1.1f));
                }
                // Arrow slits.
                for (int i = 0; i < 3; i++)
                {
                    float ang = (i * 120f + 30f) * Mathf.Deg2Rad;
                    BossEvents.Part(castle, PrimitiveType.Cube, dark, at + new Vector3(Mathf.Cos(ang) * r, h * 0.62f, Mathf.Sin(ang) * r), new Vector3(0.5f, 1.8f, 0.5f));
                }
                if (roofed)
                {
                    var rf = new GameObject("Roof");
                    rf.transform.SetParent(castle, false);
                    rf.transform.localPosition = at + Vector3.up * (h + 0.8f);
                    rf.transform.localScale = new Vector3(r * 2.5f, r * 2.2f, r * 2.5f);
                    rf.AddComponent<MeshFilter>().sharedMesh = cone;
                    rf.AddComponent<MeshRenderer>().sharedMaterial = roof;
                }
            }
            foreach (float sx in new[] { -1f, 1f })
                foreach (float sz in new[] { -1f, 1f })
                    Tower(new Vector3(sx * cw * 0.5f, 0f, sz * cl * 0.5f), 2.8f, 10f, sz > 0f);
            // The keep, off-centre to the rear, with a beacon fire and the colours on top.
            Vector3 keep = new Vector3(2f, 0f, -4f);
            BossEvents.Part(castle, PrimitiveType.Cube, stone, keep + Vector3.up * 8f, new Vector3(9f, 16f, 9f));
            for (int i = 0; i < 4; i++)
                foreach (float s in new[] { -1f, 1f })
                {
                    Vector3 o = i < 2 ? new Vector3(s * 4.5f, 0f, (i - 0.5f) * 5f) : new Vector3((i - 2.5f) * 5f, 0f, s * 4.5f);
                    BossEvents.Part(castle, PrimitiveType.Cube, stone, keep + o + Vector3.up * 16.7f, new Vector3(1.3f, 1.4f, 1.3f));
                }
            for (int i = 0; i < 3; i++)
                BossEvents.Part(castle, PrimitiveType.Cube, dark, keep + new Vector3(0f, 5f + i * 4f, 4.55f), new Vector3(1.2f, 2f, 0.3f));
            BossEvents.Part(castle, PrimitiveType.Cylinder, stoneDark, keep + Vector3.up * 16.6f, new Vector3(3f, 0.5f, 3f));
            beacon = BossEvents.Ball(castle, fire, keep + Vector3.up * 18.2f, Vector3.one * 1.6f);
            var pole = BossEvents.Part(castle, PrimitiveType.Cylinder, wood, keep + new Vector3(-3f, 21f, -3f), new Vector3(0.35f, 5f, 0.35f));
            pole.name = "Flagpole";
            BossEvents.Part(castle, PrimitiveType.Cube, cloth, keep + new Vector3(-3f, 24.6f, -0.9f), new Vector3(0.1f, 2.6f, 4f));
            BossEvents.Ball(castle, white, keep + new Vector3(-2.9f, 24.8f, -0.9f), new Vector3(0.15f, 1.1f, 1.1f));   // the skull

            // Moss and creepers: it's been at sea a long time.
            for (int i = 0; i < 22; i++)
            {
                float x = ((float)rand.NextDouble() - 0.5f) * (cw + 2f);
                float z = ((float)rand.NextDouble() - 0.5f) * (cl + 2f);
                float y = (float)rand.NextDouble() * 5f;
                bool onWall = rand.NextDouble() < 0.5;
                if (onWall) { if (rand.NextDouble() < 0.5) x = Mathf.Sign(x) * (cw * 0.5f + 0.7f); else z = Mathf.Sign(z) * (cl * 0.5f + 0.7f); }
                else y = 0.8f;
                float sz = 1.2f + (float)rand.NextDouble() * 2f;
                BossEvents.Ball(castle, moss, new Vector3(x, y, z), new Vector3(sz, sz * 0.6f, sz));
            }
            // Palms in the courtyard.
            foreach (var p in new[] { new Vector3(-6f, 0f, 7f), new Vector3(7f, 0f, 8f) })
            {
                var trunk = BossEvents.Part(castle, PrimitiveType.Cylinder, wood, p + new Vector3(0f, 3.5f, 0f), new Vector3(0.7f, 3.5f, 0.7f), new Vector3(6f, 0f, 4f));
                trunk.name = "Palm";
                for (int i = 0; i < 6; i++)
                    BossEvents.Ball(castle, moss, p + new Vector3(0f, 7.2f, 0f) + Quaternion.Euler(0f, i * 60f, 0f) * new Vector3(0f, -0.4f, 2.2f),
                        new Vector3(1.4f, 0.3f, 5f), new Vector3(18f, i * 60f, 0f));
            }
        }

        static Mesh cone;
        static Mesh ConeMesh()
        {
            if (cone != null) return cone;
            const int n = 14;
            var v = new List<Vector3>();
            var t = new List<int>();
            for (int i = 0; i < n; i++)
            {
                float a0 = i / (float)n * Mathf.PI * 2f, a1 = (i + 1) / (float)n * Mathf.PI * 2f;
                int s = v.Count;
                v.Add(new Vector3(Mathf.Cos(a0) * 0.5f, 0f, Mathf.Sin(a0) * 0.5f));
                v.Add(new Vector3(0f, 1f, 0f));
                v.Add(new Vector3(Mathf.Cos(a1) * 0.5f, 0f, Mathf.Sin(a1) * 0.5f));
                t.Add(s); t.Add(s + 1); t.Add(s + 2);
            }
            cone = new Mesh { name = "Cone" };
            cone.SetVertices(v);
            cone.SetTriangles(t, 0);
            cone.RecalculateNormals();
            cone.RecalculateBounds();
            return cone;
        }
    }
}
