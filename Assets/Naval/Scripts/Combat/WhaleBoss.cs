using System.Collections.Generic;
using UnityEngine;

namespace Naval
{
    /// <summary>
    /// The giant whale boss. Like the Leviathan it is an enemy ship with its hull hidden, so it moves,
    /// rams, takes damage and sinks over the network like any ship; a 60 m whale built in code rides on it.
    /// The host runs its cycle: it cruises at the surface (hittable) and blows a spout that throws
    /// nearby ships aside, then sounds (dives, can't be hurt) and closes in, then breaches: it leaps clear
    /// of the water and crashes down beside you. Every machine sees the leap from the synced height and
    /// shoves its own ship when it lands; the host deals the damage.
    /// </summary>
    public class WhaleBoss : MonoBehaviour, IBossEvents
    {
        const float CruiseTime = 11f, SoundTime = 7f, Depth = 16f;
        const float SpoutRange = 30f, SlamRange = 30f, SlamDamage = 220f;
        const byte EvSpout = 1, EvLeap = 2;
        /// <summary>The leap's own gravity: heavier than the world's so it arcs high and comes down hard, like a mortar shell.</summary>
        const float LeapGravity = 24f, LeapRange = 170f;
        Vector3 leapV0;
        float leapTime;
        Collider[] solids;
        float landedAt = -99f;
        // Playtest 11: two attacks, taken in turn. The leap from range, and the old one: it hunts a ship from
        // below and bursts up under it.
        bool leapNext = true, leapThisDive, rising;
        float riseAt = -1f;
        const byte EvRise = 3;
        const float RiseWarn = 1.2f, RiseRange = 22f, RiseDamage = 120f, HuntSpeed = 13f;

        Health health;
        Rigidbody rb;
        ShipBuoyancy buoy;
        ShipBuilder builder;
        EnemyShipAI ai;
        Transform rig, spout;
        readonly List<Transform> spine = new();
        readonly List<float> spineZ = new();
        readonly List<Transform> fins = new();
        bool hidden, airborne;
        float risesAt = -99f;   // every machine: when the last rise-from-below breaks the surface (its fall is not a second slam)
        enum Phase { Cruise, Sound, Breach }
        Phase phase = Phase.Cruise;
        float phaseStart, nextSpout, pitch, lastY;
        Vector3 lastPos;

        void Start()
        {
            health = GetComponent<Health>();
            rb = GetComponent<Rigidbody>();
            buoy = GetComponent<ShipBuoyancy>();
            builder = GetComponent<ShipBuilder>();
            ai = GetComponent<EnemyShipAI>();
            phaseStart = Time.time;
            nextSpout = Time.time + 4f;
            rig = BuildModel(false, spine, spineZ, fins, out spout);
            lastPos = transform.position;
            Sfx.Play(Sfx.Kind.CreatureRoar, transform.position, 1f);
        }

        void OnDestroy()
        {
            if (rig == null) return;
            FreeModel(rig);
        }

        /// <summary>Destroys a whale made by <see cref="BuildModel"/>, with the meshes made for it alone.</summary>
        internal static void FreeModel(Transform model)
        {
            if (model == null) return;
            foreach (var mf in model.GetComponentsInChildren<MeshFilter>(true))
                if (mf.sharedMesh && (mf.sharedMesh.name == DetailName || mf.sharedMesh.name == "Serpent Body")) Destroy(mf.sharedMesh);
            Destroy(model.gameObject);
        }

        // ---------- the model ----------

        const string DetailName = "Whale Detail";
        // The head and shoulders are one smooth loft from the blunt snout back to spine 4 (z = 4), where its section
        // is exactly the body tube's, so the head runs into the body with no step. Sections at five even stations
        // from z = 4 to 33 (rig space): half width, half height, centre height and squareness (2 = an ellipse).
        const float LoftZ0 = 4f, LoftZ1 = 33f, CapZ = 29f, TipZ = 33.2f;
        static readonly float[] LoftW = { 5.7f, 5.85f, 5.7f, 5.1f, 4.5f }, LoftH = { 5.016f, 5.35f, 5.65f, 5.6f, 5.3f },
            LoftY = { 0f, 0.2f, 0.55f, 0.85f, 1f }, LoftP = { 2f, 2.2f, 2.6f, 3f, 3.2f };
        static readonly Vector3 HeadC = new(0f, 0.7f, 20f), HeadS = new(5.5f, 5.6f, 12f);

        static float Station(float[] v, float z)
        {
            float t = Mathf.Clamp01((z - LoftZ0) / (LoftZ1 - LoftZ0)) * (v.Length - 1);
            int i = Mathf.Min((int)t, v.Length - 2);
            float f = t - i, a = v[Mathf.Max(i - 1, 0)], b = v[i], c = v[i + 1], d = v[Mathf.Min(i + 2, v.Length - 1)];
            return 0.5f * (2f * b + (c - a) * f + (2f * a - 5f * b + 4f * c - d) * f * f + (3f * b - a - 3f * c + d) * f * f * f);
        }

        /// <summary>How far the section has closed toward the snout (1 along the head, 0 at the tip).</summary>
        static float SnoutScale(float z)
        {
            float t = Mathf.Clamp01((z - CapZ) / (TipZ - CapZ));
            return Mathf.Pow(1f - t * t * t, 1f / 3f);
        }

        /// <summary>A point of the head loft at length z and angle a (0 = right flank, 90 degrees = top), in rig space.</summary>
        static Vector3 LoftPoint(float z, float a)
        {
            float p = Station(LoftP, z), k = SnoutScale(z), c = Mathf.Cos(a), s = Mathf.Sin(a);
            return new Vector3(Mathf.Sign(c) * Mathf.Pow(Mathf.Abs(c), 2f / p) * Station(LoftW, z) * k,
                Station(LoftY, z) + Mathf.Sign(s) * Mathf.Pow(Mathf.Abs(s), 2f / p) * Station(LoftH, z) * k, z);
        }

        /// <summary>Below 0 inside the head loft, above 0 outside (rig space).</summary>
        static float LoftField(Vector3 q)
        {
            if (q.z >= TipZ) return q.z - TipZ + 0.01f;
            float p = Station(LoftP, q.z);
            return Mathf.Pow(Mathf.Pow(Mathf.Abs(q.x) / Station(LoftW, q.z), p) + Mathf.Pow(Mathf.Abs(q.y - Station(LoftY, q.z)) / Station(LoftH, q.z), p), 1f / p) - SnoutScale(q.z);
        }

        static Vector3 LoftNormal(Vector3 q)
        {
            const float e = 0.05f;
            var g = new Vector3(LoftField(q + Vector3.right * e) - LoftField(q - Vector3.right * e),
                LoftField(q + Vector3.up * e) - LoftField(q - Vector3.up * e), LoftField(q + Vector3.forward * e) - LoftField(q - Vector3.forward * e));
            return g.sqrMagnitude > 1e-10f ? g.normalized : Vector3.forward;
        }

        /// <summary>The head loft as two meshes (skin over the top, pale belly below) sharing one set of smooth normals.</summary>
        static void AddHeadLoft(MeshKit kit, Material skin, Material belly, float originZ)
        {
            const int sides = 28;   // twice the body tube's, so the rings meet at the join
            float[] zs = { 3.2f, 4f, 6f, 8f, 10f, 12f, 14f, 16f, 18f, 20f, 22f, 24f, 26f, 28f, 29f, 30f, 31f, 31.8f, 32.4f, 32.8f, 33.05f, 33.17f };
            var v = new List<Vector3>();
            foreach (float z in zs)
                for (int s = 0; s < sides; s++)
                {
                    var p = LoftPoint(Mathf.Max(z, LoftZ0), s / (float)sides * Mathf.PI * 2f);
                    if (z < LoftZ0) { p.x *= 0.985f; p.y *= 0.985f; }   // the last ring tucks just under the body tube
                    v.Add(new Vector3(p.x, p.y, z - originZ));
                }
            int tip = v.Count;
            v.Add(new Vector3(0f, Station(LoftY, TipZ), TipZ - originZ));
            List<int> top = new(), under = new();
            for (int r = 0; r < zs.Length; r++)
                for (int s = 0; s < sides; s++)
                {
                    var l = Mathf.Sin((s + 0.5f) / sides * Mathf.PI * 2f) < -0.4f && zs[r] < 31f ? under : top;
                    int a = r * sides + s, b = r * sides + (s + 1) % sides;
                    if (r == zs.Length - 1) { l.Add(a); l.Add(b); l.Add(tip); continue; }
                    int c = a + sides, d = b + sides;
                    l.Add(a); l.Add(b); l.Add(c); l.Add(b); l.Add(d); l.Add(c);
                }
            var n = new List<Vector3>();
            for (int i = 0; i < v.Count; i++) n.Add(LoftNormal(v[i] + Vector3.forward * originZ));
            for (int m = 0; m < 2; m++)
            {
                var mesh = new Mesh { name = "Whale Head" };
                mesh.SetVertices(v); mesh.SetNormals(n); mesh.SetTriangles(m == 0 ? top : under, 0);
                kit.Add(mesh, m == 0 ? skin : belly, Matrix4x4.identity, true);
            }
        }

        /// <summary>
        /// Moby Dick: an old pale bull sperm whale, grey-white and battered. A massive blunt head running smoothly into the body, scored with
        /// scars and squid-sucker rings and crusted with barnacles, a long narrow lower jaw hanging open over rows
        /// of teeth, a small red-rimmed eye low on the head, a corrugated hide, a jagged hump and knuckles along
        /// the back, old harpoons and trailing rope in its back and tattered flukes. The body is one tube over the
        /// spine (animated by Update); every detail is merged into one mesh per spine segment and rides on it, the
        /// lower jaw on its own "Jaw" pivot under Spine 0 and the pectoral fins on pivots under Spine 3.
        /// <paramref name="white"/> is the summoned Moby Dick: the same whale in white with the small details left out.
        /// Free it with <see cref="FreeModel"/>.
        /// </summary>
        internal static Transform BuildModel(bool white, List<Transform> spine, List<float> spineZ, List<Transform> fins, out Transform spout)
        {
            var rig = new GameObject(white ? "Moby Dick" : "Giant Whale").transform;
            var skin = ShipMaterials.Lit(white ? new Color(0.9f, 0.9f, 0.86f) : new Color(0.55f, 0.57f, 0.55f), 0.3f);
            var belly = ShipMaterials.Lit(white ? new Color(0.97f, 0.96f, 0.92f) : new Color(0.8f, 0.79f, 0.74f), 0.25f);
            var hide = ShipMaterials.Lit(white ? new Color(0.78f, 0.78f, 0.75f) : new Color(0.46f, 0.49f, 0.48f), 0.3f);
            var scar = ShipMaterials.Lit(white ? new Color(0.62f, 0.6f, 0.57f) : new Color(0.78f, 0.78f, 0.75f), 0.1f);
            var gum = ShipMaterials.Lit(new Color(0.45f, 0.13f, 0.14f), 0.5f);
            var tooth = ShipMaterials.Lit(new Color(0.93f, 0.89f, 0.77f), 0.35f);
            var dark = ShipMaterials.Lit(new Color(0.04f, 0.04f, 0.05f), 0.7f);
            var barn = ShipMaterials.Lit(new Color(0.66f, 0.63f, 0.55f), 0.15f);
            var iron = ShipMaterials.Lit(new Color(0.24f, 0.16f, 0.12f), 0.35f);
            var wood = ShipMaterials.Lit(new Color(0.36f, 0.26f, 0.17f), 0.2f);
            var rope = ShipMaterials.Lit(new Color(0.55f, 0.46f, 0.32f), 0.1f);

            // A spine of 11 points from the blunt head back to the tail stock, and a tube over it.
            float[] z = { 27f, 22f, 16f, 10f, 4f, -2f, -8f, -14f, -19f, -23f, -26f };
            // A sperm whale: a huge blunt head a third of its length, full shoulders, then a long taper to the tail.
            // (Ahead of spine 4 the tube only fills the inside of the head loft.)
            float[] radii = { 3f, 4f, 4.7f, 5f, 5.7f, 5.5f, 4.9f, 4.1f, 3.1f, 2.1f, 1.3f };
            for (int i = 0; i < z.Length; i++)
            {
                var t = BossEvents.Empty(rig, "Spine " + i, new Vector3(0f, 0f, z[i]));
                spine.Add(t); spineZ.Add(z[i]);
            }
            SerpentBody.Create(rig, spine, radii, skin, belly);

            var kit = new MeshKit[spine.Count];
            for (int i = 0; i < kit.Length; i++) kit[i] = new MeshKit();
            var rnd = new System.Random(7);
            float Rr(float a, float b) => a + (b - a) * (float)rnd.NextDouble();

            // The body tube's radius at length z (as the tube mesh lerps it between spine points).
            float RadiusAt(float zz)
            {
                for (int i = 0; i + 1 < z.Length; i++)
                    if (zz >= z[i + 1]) return Mathf.Lerp(radii[i + 1], radii[i], Mathf.InverseLerp(z[i + 1], z[i], zz));
                return radii[radii.Length - 1];
            }
            // A point on the body around spine i (deg 90 is the top, 0 the right flank), lifted off the skin.
            Vector3 Body(int i, float deg, float dz, float lift, out Vector3 n)
            {
                float a = deg * Mathf.Deg2Rad, c = Mathf.Cos(a), s = Mathf.Sin(a);
                if (z[i] + dz > LoftZ0)
                {
                    var q = LoftPoint(z[i] + dz, a);
                    n = LoftNormal(q);
                    return q - Vector3.forward * z[i] + n * lift;
                }
                float r = RadiusAt(z[i] + dz);
                n = new Vector3(c / r, s / (0.88f * r), 0f).normalized;
                return new Vector3(c * r, s * r * 0.88f, dz) + n * lift;
            }
            // A point on the head in the direction d from its middle, lifted off the skin (Spine 0's space).
            Vector3 Head(Vector3 d, float lift, out Vector3 n)
            {
                var dir = Vector3.Scale(d.normalized, HeadS);
                float lo = 0f, hi = 3f;
                for (int i = 0; i < 24; i++)
                {
                    float m = (lo + hi) * 0.5f;
                    if (LoftField(HeadC + dir * m) < 0f) lo = m; else hi = m;
                }
                var q = HeadC + dir * lo;
                n = LoftNormal(q);
                return q - Vector3.forward * z[0] + n * lift;
            }
            System.Func<float, float> Thin(float r) => f => r * (0.25f + 0.75f * Mathf.Sin(f * Mathf.PI));
            void Barnacle(MeshKit k, Vector3 p, Vector3 n, float r)
            {
                k.Tube(barn, new[] { p - n * r * 0.3f, p + n * r * 0.75f }, f => Mathf.Lerp(r, r * 0.45f, f), 6);
                if (r > 0.35f) k.Tube(dark, new[] { p + n * r * 0.6f, p + n * r * 0.78f }, r * 0.28f, r * 0.28f, 5);
            }
            // A ring scar left by a giant squid's sucker.
            void SuckerScar(MeshKit k, Vector3 p, Vector3 n, float r)
            {
                Vector3 t1 = Vector3.Cross(n, Mathf.Abs(n.y) < 0.9f ? Vector3.up : Vector3.right).normalized, t2 = Vector3.Cross(n, t1);
                var ring = new Vector3[10];
                for (int j = 0; j < ring.Length; j++)
                {
                    float a = j / (ring.Length - 1f) * Mathf.PI * 2f;
                    ring[j] = p + (t1 * Mathf.Cos(a) + t2 * Mathf.Sin(a)) * r;
                }
                k.Tube(scar, ring, 0.06f, 0.06f, 4);
            }

            // ---- The great blunt head ----
            var hk = kit[0];
            AddHeadLoft(hk, skin, belly, z[0]);
            // Scars: long pale scores running back along the head (harpoon lines and squid beaks), often in rakes.
            for (int i = 0; i < 8; i++)
            {
                float side = i % 2 == 0 ? 1f : -1f;
                var d0 = new Vector3(side, Rr(-0.35f, 0.75f), Rr(0.2f, 0.95f));
                float len = Rr(0.6f, 1.3f), drop = Rr(-0.25f, 0.25f);
                int rake = 1 + rnd.Next(0, 3);
                for (int r = 0; r < rake; r++)
                {
                    var pts = new Vector3[8];
                    for (int q = 0; q < pts.Length; q++)
                    {
                        float u = q / (pts.Length - 1f);
                        pts[q] = Head(d0 + new Vector3(0f, drop * u + r * 0.06f + Mathf.Sin(u * 6f + i) * 0.015f, -len * u), 0.03f, out _);
                    }
                    hk.Tube(scar, pts, Thin(0.11f), 4);
                }
            }
            for (int i = 0; i < 4; i++)
            {
                var d0 = new Vector3(Rr(-0.2f, 0.2f), Rr(0.2f, 0.7f), Rr(0.3f, 1f));
                var pts = new Vector3[6];
                for (int q = 0; q < pts.Length; q++) pts[q] = Head(d0 + new Vector3(q * 0.09f - 0.22f, -q * 0.03f, 0f), 0.03f, out _);
                hk.Tube(scar, pts, Thin(0.09f), 4);
            }
            for (int i = 0; i < (white ? 0 : 4); i++)
            {
                var p = Head(new Vector3((i % 2 == 0 ? 1f : -1f) * Rr(0.7f, 1f), Rr(-0.5f, 0.5f), Rr(-0.5f, 0.6f)), 0.03f, out var n);
                SuckerScar(hk, p, n, Rr(0.4f, 0.8f));
            }
            // Barnacle crusts on the snout and around the head.
            Vector3[] crusts = { new(0.55f, 0.75f, 1f), new(-0.5f, 0.6f, 1f), new(0.1f, 1f, 0.7f), new(0.95f, -0.3f, 0.95f), new(-0.95f, -0.45f, 0.9f), new(1f, 0.4f, 0.1f), new(-1f, 0.2f, -0.3f), new(-0.3f, 0.2f, 1f) };
            foreach (var c0 in crusts)
                for (int j = 0, nb = white ? 2 : 4 + rnd.Next(0, 4); j < nb; j++)
                {
                    var p = Head(c0 + new Vector3(Rr(-0.12f, 0.12f), Rr(-0.12f, 0.12f), Rr(-0.12f, 0.12f)), 0f, out var n);
                    Barnacle(hk, p, n, Rr(0.2f, 0.55f));
                }
            // Blowhole at the front left of the head (sperm whales blow forward and to the left).
            {
                var p = Head(new Vector3(-0.18f, 1f, 0.75f), 0f, out var n);
                hk.Blob(hide, p, new Vector3(2.3f, 0.6f, 1.3f), Quaternion.Euler(0f, -20f, 0f), 2.4f, 1f, 1f, true);
                hk.Blob(dark, p + n * 0.22f, new Vector3(1.5f, 0.3f, 0.55f), Quaternion.Euler(0f, -20f, 0f), 2.4f, 1f, 1f, true);
                spout = BossEvents.Empty(spine[0], "Spout", p + Vector3.up * 0.6f);
            }
            // The roof of the mouth, red where the jaw hangs open.
            hk.Blob(gum, new Vector3(0f, -4.6f, -3.2f), new Vector3(5.2f, 0.9f, 11f), Quaternion.identity, 2.4f, 0.6f, 1f);
            // Small eyes low and far back on the head, red-rimmed and scarred, under wrinkled brows.
            foreach (float s in new[] { -1f, 1f })
            {
                var d = new Vector3(s, -0.3f, -0.42f);
                var p = Head(d, 0f, out var n);
                var rot = Quaternion.LookRotation(n, Vector3.up);
                hk.Blob(hide, p, new Vector3(1.8f, 1.4f, 0.9f), rot, 2.2f, 1f, 1f, true);
                hk.Blob(gum, p + n * 0.25f, new Vector3(1.15f, 0.9f, 0.6f), rot, 2.2f, 1f, 1f, true);
                hk.Blob(dark, p + n * 0.42f, new Vector3(0.8f, 0.62f, 0.5f), rot, 2.2f, 1f, 1f, true);
                hk.Blob(scar, p + n * 0.66f + Vector3.up * 0.14f + Vector3.forward * 0.12f, Vector3.one * 0.17f, rot, 2f, 1f, 1f, true);
                for (int j = 0; j < 3; j++)
                {
                    var pts = new Vector3[6];
                    for (int q = 0; q < pts.Length; q++)
                    {
                        float u = q / (pts.Length - 1f);
                        pts[q] = Head(d + new Vector3(0f, 0.08f + j * 0.05f + Mathf.Sin(u * Mathf.PI) * 0.035f, Mathf.Lerp(0.12f, -0.14f, u) - j * 0.02f), 0.02f, out _);
                    }
                    hk.Tube(hide, pts, Thin(0.2f - j * 0.03f), 5);
                }
                // An old wound straight through the eye.
                var sc = new Vector3[5];
                for (int q = 0; q < sc.Length; q++) sc[q] = Head(d + Vector3.Lerp(new Vector3(0f, 0.2f, 0.17f), new Vector3(0f, -0.2f, -0.15f), q / 4f), q == 2 ? 0.75f : 0.04f, out _);
                hk.Tube(scar, sc, Thin(0.14f), 4);
            }

            // ---- The long narrow lower jaw, hanging open on its hinge ----
            var jaw = BossEvents.Empty(spine[0], "Jaw", new Vector3(0f, -4.7f, -10f));
            jaw.localRotation = Quaternion.Euler(8f, 0f, 0f);
            var jk = new MeshKit();
            const float JawP = 2.4f, JawTX = 0.5f, JawTY = 0.7f;
            Vector3 jc = new(0f, -0.5f, 7.2f), js = new(3.8f, 1.9f, 15.5f);
            jk.Blob(belly, jc, js, Quaternion.identity, JawP, JawTX, JawTY);
            // The top of the jaw at fraction xr of its half-width.
            float JawTop(float xr, float zj, out float halfW)
            {
                float zr = Mathf.Clamp((zj - jc.z) / (js.z * 0.5f), -1f, 1f), f = (zr + 1f) * 0.5f;
                float edge = Mathf.Pow(Mathf.Max(0f, 1f - Mathf.Pow(Mathf.Abs(zr), JawP)), 1f / JawP);
                halfW = js.x * 0.5f * Mathf.Lerp(1f, JawTX, f) * edge;
                float rest = Mathf.Pow(Mathf.Max(0f, 1f - Mathf.Pow(Mathf.Abs(zr), JawP) - Mathf.Pow(xr, JawP)), 1f / JawP);
                return jc.y + js.y * 0.5f * Mathf.Lerp(1f, JawTY, f) * rest;
            }
            jk.Blob(gum, new Vector3(0f, JawTop(0f, 8.2f, out _) - 0.12f, 8.2f), new Vector3(2.1f, 0.45f, 12.5f), Quaternion.identity, 2.2f, 0.55f, 1f);
            for (int i = 0; i < 11; i++)
            {
                float u = i / 10f, zj = Mathf.Lerp(3f, 13.6f, u);
                float top = JawTop(0.55f, zj, out float hw);
                float len = 0.75f + 0.35f * Mathf.Sin(u * Mathf.PI);
                foreach (float s in new[] { -1f, 1f })
                {
                    float x = s * hw * 0.55f;
                    jk.Cone(tooth, new Vector3(x, top - 0.2f, zj), new Vector3(x * 0.9f, top + len, zj + 0.15f), 0.26f, 6);
                }
            }
            for (int i = 0; i < 5; i++)
            {
                float zj = Rr(9f, 14f), s = i % 2 == 0 ? 1f : -1f;
                float top = JawTop(0.85f, zj, out float hw);
                var p = new Vector3(s * hw * 0.92f, top - 0.35f, zj);
                Barnacle(jk, p, new Vector3(s, 0.3f, 0f).normalized, Rr(0.2f, 0.4f));
            }
            for (int i = 0; i < 3; i++)
            {
                float zj = Rr(2f, 10f), s = i % 2 == 0 ? 1f : -1f;
                JawTop(0.9f, zj, out float hw);
                var a = new Vector3(s * hw * 1.0f, jc.y, zj);
                jk.Tube(scar, new[] { a, a + new Vector3(0f, -0.2f, 1.4f), a + new Vector3(-s * 0.1f, -0.35f, 2.8f) }, Thin(0.12f), 4);
            }

            // ---- The body: a corrugated hide, scars and barnacles ----
            // Short, irregular folds all over the flanks: the prune-skin corrugation of an old sperm whale.
            for (int w = 0; w < (white ? 0 : 46); w++)
            {
                int seg = 2 + rnd.Next(0, 8);
                float deg = Rr(10f, 170f), span = Rr(14f, 30f), dz = Rr(-2.5f, 2.5f), slant = Rr(-0.8f, 0.8f);
                var pts = new Vector3[4];
                for (int q = 0; q < pts.Length; q++)
                {
                    float u = q / (pts.Length - 1f);
                    pts[q] = Body(seg, deg + (u - 0.5f) * span, dz + (u - 0.5f) * slant + Mathf.Sin(u * 4f + w) * 0.2f, 0.02f, out _);
                }
                kit[seg].Tube(hide, pts, Thin(0.2f * Mathf.Clamp(radii[seg] / 4f, 0.5f, 1.1f)), 4);
            }
            for (int i = 0; i < (white ? 6 : 12); i++)
            {
                int seg = 2 + rnd.Next(0, 6);
                float deg = Rr(25f, 155f), drift = Rr(-4f, 4f), dz0 = Rr(-1f, 2f);
                int rake = 1 + rnd.Next(0, 3);
                for (int r = 0; r < rake; r++)
                {
                    var pts = new Vector3[6];
                    for (int q = 0; q < pts.Length; q++) pts[q] = Body(seg, deg + q * drift + r * 2.2f, dz0 - q * 0.9f, 0.04f, out _);
                    kit[seg].Tube(scar, pts, Thin(0.1f), 4);
                }
            }
            for (int i = 0; i < (white ? 0 : 8); i++)
            {
                int seg = 2 + rnd.Next(0, 5);
                var p = Body(seg, Rr(20f, 160f), Rr(-2f, 2f), 0.03f, out var n);
                SuckerScar(kit[seg], p, n, Rr(0.35f, 0.7f));
            }
            for (int c = 0; c < (white ? 2 : 7); c++)
            {
                int seg = 1 + rnd.Next(0, 6);
                float deg = Rr(30f, 150f), dz = Rr(-1.5f, 1.5f);
                for (int j = 0, nb = 3 + rnd.Next(0, 4); j < nb; j++)
                {
                    var p = Body(seg, deg + Rr(-7f, 7f), dz + Rr(-0.8f, 0.8f), 0f, out var n);
                    Barnacle(kit[seg], p, n, Rr(0.18f, 0.45f));
                }
            }
            // A ridge of low lumps down the back behind the head.
            for (int i = 3; i <= 5; i++)
                for (int j = 0; j < 2; j++)
                {
                    float dz = -j * 2.8f;
                    var p = Body(i, 90f, dz, -0.15f, out _);
                    kit[i].Blob(skin, p, new Vector3(1.8f, 1f, 2.8f), Quaternion.identity, 2.2f, 1f, 1f, true);
                }
            // The hump: a jagged, broken dorsal ridge, then knuckles down to the tail.
            {
                var p = Body(6, 90f, 0f, 0f, out _);
                kit[6].Blob(skin, p + new Vector3(0f, 0.9f, -0.4f), new Vector3(3f, 4.4f, 6.4f), Quaternion.Euler(-8f, 0f, 0f), 2.3f, 0.55f, 0.6f);
                kit[6].Cone(hide, p + new Vector3(0f, 2f, 0.9f), p + new Vector3(0.15f, 4.6f, -0.9f), 0.9f);
                kit[6].Cone(hide, p + new Vector3(0f, 1.6f, -1f), p + new Vector3(-0.1f, 3.6f, -2.8f), 0.75f);
                kit[6].Cone(scar, p + new Vector3(0f, 1.1f, 2.2f), p + new Vector3(0f, 2.1f, 1.4f), 0.5f);
            }
            for (int i = 7; i <= 9; i++)
            {
                var p = Body(i, 90f, 0f, -0.1f, out _);
                float k = radii[i] / 3f;
                kit[i].Blob(skin, p + Vector3.up * 0.3f * k, new Vector3(1.8f, 2f, 2.4f) * k, Quaternion.Euler(-10f, 0f, 0f), 2.3f, 0.6f, 0.7f, true);
                kit[i].Cone(hide, p + Vector3.up * 0.9f * k, p + new Vector3(0f, 2.3f, -1.2f) * k, 0.6f * k);
            }
            // Old harpoons from the ships that hunted it, some snapped off, trailing their lines.
            (int seg, float deg, float dz, bool broken)[] harpoons = { (3, 72f, 1f, false), (4, 108f, -1.5f, true), (4, 62f, 2.2f, false), (5, 120f, 0.5f, false), (6, 74f, -2f, true), (2, 112f, -1f, false), (7, 100f, 0.6f, true) };
            int left = white ? 3 : harpoons.Length;
            foreach (var h in harpoons)
            {
                if (left-- <= 0) break;
                var p = Body(h.seg, h.deg, h.dz, 0f, out var n);
                float side = h.deg < 90f ? 1f : -1f;
                var dir = (n + Vector3.back * Rr(0.5f, 0.9f) + Vector3.right * side * Rr(0f, 0.25f)).normalized;
                var k = kit[h.seg];
                var collar = p + dir * 2.3f;
                k.Tube(iron, new[] { p - n * 0.6f, collar }, 0.1f, 0.1f, 5);
                k.Blob(iron, collar, new Vector3(0.36f, 0.36f, 0.55f), Quaternion.LookRotation(dir), 2.2f, 1f, 1f, true);
                float len = h.broken ? Rr(0.9f, 1.6f) : Rr(3.6f, 4.8f);
                var end = collar + dir * len;
                k.Tube(wood, new[] { collar, end }, 0.17f, 0.14f, 6);
                if (h.broken)
                {
                    // Splintered stump.
                    var perp = Vector3.Cross(dir, Vector3.up).normalized;
                    k.Cone(wood, end - dir * 0.1f, end + dir * 0.55f + perp * 0.08f, 0.09f, 4);
                    k.Cone(wood, end - dir * 0.1f + perp * 0.07f, end + dir * 0.35f - perp * 0.1f, 0.07f, 4);
                }
                // The line, wrapped at the collar, sagging down the flank and trailing into the sea.
                var low = Body(h.seg, side > 0f ? 12f : 168f, h.dz - 3.2f, 0.15f, out var nl);
                var rp = new List<Vector3>();
                rp.AddRange(ShipOrnaments.Bez(collar, collar + new Vector3(side * 1.4f, -0.4f, -0.8f), low + nl * 1.3f + new Vector3(0f, 0.6f, 1.2f), low, 9));
                var tail = ShipOrnaments.Bez(low, low + new Vector3(side * 0.4f, -0.8f, -1.2f), low + new Vector3(side * 0.9f, -2.2f, -2.6f), low + new Vector3(side * 0.6f, -3.6f, -4.4f), 5);
                for (int q = 1; q < tail.Length; q++) rp.Add(tail[q]);
                k.Tube(rope, rp, 0.085f, 0.07f, 5);
            }

            // ---- Pectoral fins: broad paddles, each on its own pivot at the shoulder so it can sweep ----
            Vector2[] paddle =
            {
                new(-0.8f, 2f), new(2f, 2.5f), new(5f, 2.4f), new(8f, 1.7f), new(10.2f, 0.5f), new(11.2f, -0.9f), new(10.9f, -2f),
                new(9.4f, -2.7f), new(6.6f, -2.8f), new(3.6f, -2.5f), new(1.2f, -2.1f), new(-0.8f, -1.8f)
            };
            foreach (float s in new[] { -1f, 1f })
            {
                var fin = BossEvents.Empty(spine[3], s < 0f ? "Left Fin" : "Right Fin", new Vector3(s * 4.9f, -2.5f, 0f));
                fins.Add(fin);
                var fk = new MeshKit();
                var right = new Vector3(s * 0.8f, -0.4f, -0.45f).normalized;
                var ahead = Vector3.Cross(Vector3.Cross(right, Vector3.forward), right).normalized;
                fk.Blob(skin, right * 0.6f, new Vector3(4.6f, 1.5f, 4.8f), Quaternion.LookRotation(ahead, Vector3.up), 2.2f);
                fk.Plate(skin, Vector3.zero, right, ahead, paddle, 0.75f);
                // Knuckle ridges under the skin and an old rake of scars.
                var up = Vector3.Cross(ahead, right) * s;
                if (up.y < 0f) up = -up;
                for (int j = 0; j < 3; j++)
                    fk.Tube(j == 1 ? scar : hide, new[] { right * 2f + ahead * (1.2f - j) + up * 0.38f, right * 5.5f + ahead * (0.9f - j) + up * 0.42f, right * 8.6f + ahead * (0.1f - j * 0.8f) + up * 0.38f }, Thin(j == 1 ? 0.12f : 0.2f), 4);
                if (!white) for (int j = 0; j < 4; j++) Barnacle(fk, right * Rr(2.5f, 8f) + ahead * Rr(1f, 1.6f) + up * 0.3f, up, Rr(0.2f, 0.35f));
                fk.Build(fin, DetailName);
            }

            // ---- The tail stock keel and the tattered flukes ----
            kit[9].Blob(skin, new Vector3(0f, 0f, -1f), new Vector3(2.2f, 4.6f, 6f), Quaternion.identity, 2.3f, 1f, 1f, true);
            kit[10].Blob(skin, new Vector3(0f, 0f, -0.8f), new Vector3(1.9f, 2.7f, 4f), Quaternion.identity, 2.3f, 1f, 1f, true);
            Vector2[] lobe =
            {
                new(0f, 1.3f), new(3f, 1.5f), new(6.5f, 0.8f), new(9.5f, -0.6f), new(11.5f, -3.2f), new(9.6f, -2.7f),
                new(8.2f, -3.05f), new(6.4f, -2.2f), new(4.6f, -2.65f), new(2.6f, -1.9f), new(0f, -1.6f)
            };
            lobe = lobe.Scaled(1.2f);
            foreach (float s in new[] { -1f, 1f })
            {
                var right = new Vector3(s, 0f, -0.3f).normalized;
                var o = new Vector3(0f, 0.1f, -2f);
                kit[10].Plate(skin, o, right, Vector3.forward, lobe, 0.8f);
                // Scars and a crust of barnacles along the leading edge.
                kit[10].Tube(scar, new[] { o + right * 3f + Vector3.up * 0.42f, o + right * 5.5f + new Vector3(0f, 0.42f, -1.2f), o + right * 8f + new Vector3(0f, 0.42f, -1.5f) }, Thin(0.12f), 4);
                for (int j = 0; j < 4; j++)
                    Barnacle(kit[10], o + right * Rr(2f, 7f) + new Vector3(0f, 0.35f, Rr(0f, 0.9f)), Vector3.up, Rr(0.15f, 0.3f));
            }

            for (int i = 0; i < kit.Length; i++) kit[i].Build(spine[i], DetailName);
            jk.Build(jaw, DetailName);
            return rig;
        }

        // ---------- every frame, on every machine ----------

        Vector3 HeadPoint() => rig ? spine[0].position : transform.position;

        void Update()
        {
            if (!hidden && builder && builder.Sails.Count > 0) HideHull();
            if (rig == null) return;
            float sea = OceanWaves.HeightAt(transform.position);
            float y = transform.position.y - sea;

            // Pitch from how fast it rises or falls (read from movement, so clients match the host).
            float dt = Mathf.Max(Time.deltaTime, 1e-4f);
            float vy = (transform.position.y - lastY) / dt;
            float vflat = Ballistics.FlatDistance(transform.position, lastPos) / dt;
            lastY = transform.position.y; lastPos = transform.position;
            float targetPitch = Mathf.Atan2(vy, Mathf.Max(6f, vflat)) * Mathf.Rad2Deg;
            pitch = Mathf.Lerp(pitch, Mathf.Clamp(-targetPitch, -55f, 55f), dt * 3f);

            // Rides with its back just above the water; dives and leaps follow the hidden hull's height.
            // Seated on the sea, not on the hidden hull (which floats a little high); dives and leaps still
            // follow the hull's height.
            float vis = y < 0f ? y : Mathf.Max(0f, y - 4f);
            rig.position = new Vector3(transform.position.x, sea - 2.4f + vis, transform.position.z);
            rig.rotation = Quaternion.LookRotation(Ballistics.Flat(transform.forward), Vector3.up) * Quaternion.Euler(pitch, 0f, Mathf.Sin(Time.time * 0.6f) * 2f);
            // The tail beats up and down, harder when it's sounding or charging.
            float beat = health && health.IsDead ? 0.3f : (phase == Phase.Cruise ? 1f : 1.8f);
            // Cruising, the tail stock arches up now and then so the flukes lift clear of the water.
            float arch = health && health.IsDead ? 0f : Mathf.Max(0f, Mathf.Sin(Time.time * 0.45f)) * 3.5f;
            for (int i = 0; i < spine.Count; i++)
            {
                float k = Mathf.Clamp01((i - 4f) / 6f);
                float lift = Mathf.Sin(Time.time * 1.6f * beat - i * 0.5f) * 1.8f * k * k + arch * k * k * k;
                spine[i].localPosition = new Vector3(0f, lift, spineZ[i]);
                spine[i].localRotation = Quaternion.Euler(Mathf.Cos(Time.time * 1.6f * beat - i * 0.5f) * 14f * k * k - arch * 6f * k * k, 0f, 0f);
            }

            // The fins scull slowly, and spread wide when it leaps.
            for (int i = 0; i < fins.Count; i++)
            {
                float s = i == 0 ? -1f : 1f;
                fins[i].localRotation = Quaternion.Euler(Mathf.Cos(Time.time * 0.9f) * 6f, 0f, s * (Mathf.Sin(Time.time * 0.9f) * 9f + (airborne ? 22f : 0f)));
            }

            // The crash: it was up in the air and is back in the water.
            if (y > 5f) airborne = true;
            else if (airborne && y < 1.5f)
            {
                airborne = false;
                landedAt = Time.time;
                // A rise already struck on the way up: its fall back is splash and shove only, not a second hit.
                bool fromRise = Time.time - risesAt < 8f;
                Slam(new Vector3(transform.position.x, sea, transform.position.z), !fromRise && !(health && health.IsDead));   // sunk mid-leap: splash, no hit
            }
            RestorePinned();
        }

        /// <summary>
        /// Every machine: the whale is solid (playtest 11: passing through ships felt wrong), but a ship it lands
        /// on or rises under is pushed out from beneath it and can't be driven deep, so the two never lock together
        /// (playtest 10: a ship stuck under it was dragged to the sea floor). If a ship is still pinned after a
        /// couple of seconds, the pair stop colliding for a moment as a last resort.
        /// </summary>
        void OnCollisionStay(Collision c)
        {
            var other = c.rigidbody;
            if (other == null || other == rb) return;
            var h = other.GetComponent<Health>();
            if (h == null || h == health) return;
            // Only the machine that simulates that ship moves it: our own ship here, navy ships on the host.
            var me = Captain.Local;
            bool mine = me && me.Health == h;
            bool hostShip = Net.IsAuthority && !h.GetComponent<Captain>();   // navy, and our allies and the prize (team 0 too)
            if (!mine && !hostShip) return;
            if (other.isKinematic) return;

            Vector3 away = Ballistics.FlatVec(other.position - transform.position);
            // Out sideways across the whale's back, whichever side the ship is on.
            float side = Vector3.Dot(away, transform.right);
            Vector3 push = (Mathf.Abs(side) > 0.5f ? transform.right * Mathf.Sign(side) : (away.sqrMagnitude > 0.01f ? away.normalized : transform.right));
            push = Ballistics.Flat(push);
            other.AddForce(push * 26f, ForceMode.Acceleration);
            Vector3 v = other.linearVelocity;
            if (v.y < -2.5f) { v.y = -2.5f; other.linearVelocity = v; }   // never shoved deep
            // Below its normal waterline: float it back up while it's being pushed clear.
            float sea = OceanWaves.HeightAt(other.position);
            if (other.position.y < sea - 1.5f) other.AddForce(Vector3.up * 18f, ForceMode.Acceleration);

            if (!contactSince.TryGetValue(h, out float since)) contactSince[h] = Time.time;
            else if (Time.time - since > 2.5f) Unpin(h);
        }

        void OnCollisionExit(Collision c)
        {
            var h = c.rigidbody ? c.rigidbody.GetComponent<Health>() : null;
            if (h) contactSince.Remove(h);
        }

        readonly Dictionary<Health, float> contactSince = new();
        readonly List<(Collider a, Collider b, float until)> unpinned = new();

        /// <summary>Last resort: let one pinned ship slip free for two seconds.</summary>
        void Unpin(Health h)
        {
            contactSince.Remove(h);
            if (solids == null)
            {
                var list = new List<Collider>();
                foreach (var c in GetComponentsInChildren<Collider>(true)) if (!c.isTrigger) list.Add(c);
                solids = list.ToArray();
            }
            foreach (var other in h.GetComponentsInChildren<Collider>())
                foreach (var c in solids)
                    if (c && other && !other.isTrigger) { Physics.IgnoreCollision(c, other, true); unpinned.Add((c, other, Time.time + 2f)); }
        }

        void RestorePinned()
        {
            for (int i = unpinned.Count - 1; i >= 0; i--)
            {
                if (Time.time < unpinned[i].until) continue;
                if (unpinned[i].a && unpinned[i].b) Physics.IgnoreCollision(unpinned[i].a, unpinned[i].b, false);
                unpinned.RemoveAt(i);
            }
        }

        void HideHull()
        {
            hidden = true;
            foreach (var r in GetComponentsInChildren<Renderer>(true))
                if (r is not ParticleSystemRenderer && (rig == null || !r.transform.IsChildOf(rig))) r.enabled = false;
        }

        void Slam(Vector3 at, bool hurt = true)
        {
            FX.Splash(at, 5f);
            FX.Splash(at + transform.forward * 20f, 3.5f);
            FX.Splash(at - transform.forward * 20f, 3.5f);
            FX.Spout(at + transform.right * 12f, 1.5f);
            FX.Spout(at - transform.right * 12f, 1.5f);
            Sfx.Play(Sfx.Kind.HeavySplash, at, 1f);
            Sfx.Play(Sfx.Kind.DeepImpact, at, 1f);
            ShipCamera.Shake(at, 0.6f, 260f);
            BossEvents.ShoveLocal(at, SlamRange + 12f, 16f, 4f);
            if (hurt) BossEvents.HurtNear(at, SlamRange, SlamDamage, health, telegraphed: true);
        }

        public void OnBossEvent(byte kind, Health target, Vector3 pos)
        {
            if (kind == EvLeap)
            {
                // Where it will come down: a red circle on the water for the whole flight (pos.y carries the flight time).
                Vector3 at = new Vector3(pos.x, 0f, pos.z);
                Telegraph.Disc(at, null, SlamRange, pos.y);
                Vector3 from = transform.position; from.y = OceanWaves.HeightAt(from);
                FX.Splash(from, 4.5f);
                Sfx.Play(Sfx.Kind.CreatureRoar, from, 1f);
                Sfx.Play(Sfx.Kind.HeavySplash, from, 0.9f);
                return;
            }
            if (kind == EvRise)
            {
                // It is coming up from below: a circle that follows the whale's shadow (pos.y = the warning time).
                Telegraph.Disc(transform.position, transform, RiseRange, pos.y);
                risesAt = Time.time + pos.y;
                Vector3 at = transform.position; at.y = OceanWaves.HeightAt(at);
                FX.Splash(at, 1.5f);
                Sfx.Play(Sfx.Kind.CreatureSurface, at, 0.9f);
                return;
            }
            if (kind != EvSpout) return;
            FX.Spout(pos, 3.2f);
            FX.Splash(new Vector3(pos.x, OceanWaves.HeightAt(pos), pos.z), 3f);
            Sfx.Play(Sfx.Kind.Splash, pos, 1f);
            Sfx.Play(Sfx.Kind.CreatureSurface, pos, 0.8f);
            ShipCamera.Shake(pos, 0.25f, 150f);
            BossEvents.ShoveLocal(pos, SpoutRange, 22f, 5f);
            BossEvents.HurtNear(pos, 14f, 50f, health);
        }

        /// <summary>Host: launch at <paramref name="prey"/>, leading it, and tell everyone where it lands.</summary>
        void Leap(Component prey, Health preyHealth, float sea)
        {
            Vector3 p0 = rb.position;
            float dist = Ballistics.FlatDistance(prey.transform.position, p0);
            leapTime = Mathf.Clamp(dist / 48f, 2.6f, 3.8f);
            Vector3 lead = Ballistics.FlatVec(Health.VelocityOf(prey)) * leapTime * 0.85f;   // a client's ship: its copy's velocity
            Vector3 target = prey.transform.position + lead;
            target.y = sea;
            // p(t) = p0 + v0 t - g t^2 / 2 lands on the target at leapTime.
            leapV0 = (target - p0) / leapTime + Vector3.up * (0.5f * LeapGravity * leapTime);
            phase = Phase.Breach; phaseStart = Time.time;
            if (buoy) buoy.enabled = false;
            rb.linearVelocity = leapV0;
            BossEvents.Send(this, health, EvLeap, preyHealth, new Vector3(target.x, leapTime, target.z));
        }

        // ---------- the host's cycle ----------

        void FixedUpdate()
        {
            if (!Net.IsAuthority || rb == null || health == null || health.IsDead) return;
            float since = Time.time - phaseStart;
            float sea = OceanWaves.HeightAt(rb.position);
            switch (phase)
            {
                case Phase.Cruise:
                    if (ai) ai.speedBoost = 0.85f;
                    if (Time.time > nextSpout && rig)
                    {
                        nextSpout = Time.time + 6f + Random.value * 3f;
                        BossEvents.Send(this, health, EvSpout, null, spout.position);
                    }
                    if (since > CruiseTime)
                    {
                        phase = Phase.Sound; phaseStart = Time.time; if (buoy) buoy.enabled = false;
                        leapThisDive = leapNext; leapNext = !leapNext; riseAt = -1f;
                    }
                    break;
                case Phase.Sound:
                {
                    if (ai) ai.speedBoost = 1.45f;   // it closes in fast while you can't hit it
                    Vector3 v = rb.linearVelocity;
                    v.y = Mathf.Clamp((sea - Depth - rb.position.y) * 2f, -12f, 8f);
                    rb.linearVelocity = v;
                    // Playtest 10: it leaps out at a ship like a mortar shell, aimed where the ship will be when it
                    // lands, whether that ship is sailing or lying still with sails furled. Pirates first, else a navy ship.
                    Component prey = BossEvents.NearestPirate(rb.position, 400f);
                    Health preyHealth = prey ? ((Captain)prey).Health : null;
                    if (prey == null) { preyHealth = BossEvents.NearestNavy(rb.position, 400f); prey = preyHealth; }
                    float dist = prey ? Ballistics.FlatDistance(prey.transform.position, rb.position) : 1e9f;
                    if (!leapThisDive && prey)
                    {
                        // Hunting from below: swim straight for the ship (sailing or furled) and come up under it.
                        Vector3 to = Ballistics.FlatVec(prey.transform.position - rb.position);
                        if (to.sqrMagnitude > 1f)
                        {
                            Vector3 dir = to.normalized;
                            Vector3 hv = Vector3.Lerp(Ballistics.FlatVec(rb.linearVelocity), dir * HuntSpeed, 0.05f);
                            rb.linearVelocity = new Vector3(hv.x, rb.linearVelocity.y, hv.z);
                            rb.MoveRotation(Quaternion.RotateTowards(rb.rotation, Quaternion.LookRotation(dir, Vector3.up), 60f * Time.fixedDeltaTime));
                        }
                        if (riseAt < 0f && since > 2.5f && dist < 40f)
                        {
                            // A dark circle on the water under the ship, then it comes up through it.
                            riseAt = Time.time + RiseWarn;
                            BossEvents.Send(this, health, EvRise, preyHealth, new Vector3(0f, RiseWarn, 0f));
                        }
                        if (riseAt > 0f && Time.time >= riseAt)
                        {
                            phase = Phase.Breach; phaseStart = Time.time; rising = true; riseAt = -1f;
                            Vector3 rv = rb.linearVelocity; rv.y = 26f; rb.linearVelocity = rv;
                            BossEvents.HurtNear(new Vector3(rb.position.x, sea, rb.position.z), RiseRange, RiseDamage, health, telegraphed: true);
                        }
                        else if (since > SoundTime * 2.5f && riseAt < 0f) { if (buoy) buoy.enabled = true; phase = Phase.Cruise; phaseStart = Time.time; }
                        break;
                    }
                    if (prey && ((since > 2.5f && dist < LeapRange) || (since > SoundTime && dist < LeapRange * 1.8f)))
                        Leap(prey, preyHealth, sea);
                    else if (since > SoundTime * 2f)
                    {
                        // Nobody near: come back up and cruise.
                        if (buoy) buoy.enabled = true;
                        phase = Phase.Cruise; phaseStart = Time.time;
                    }
                    break;
                }
                case Phase.Breach:
                    if (rising)
                    {
                        // Up under the ship on its own momentum, then a heavy fall; buoyancy back once it's down.
                        if (since > 1.2f && rb.position.y < sea + 1f)
                        {
                            if (buoy) buoy.enabled = true;
                            rising = false;
                            phase = Phase.Cruise; phaseStart = Time.time; nextSpout = Time.time + 3f;
                        }
                        else if (since > 1.2f && rb.linearVelocity.y > -30f)
                            rb.AddForce(Vector3.down * 10f, ForceMode.Acceleration);
                        break;
                    }
                    // A set arc (the velocity is written every step so nothing knocks it off course).
                    // The last few metres it falls freely, so a ship under it is struck, not driven under by force.
                    bool steered = since < leapTime && !(since > leapTime * 0.5f && rb.position.y < sea + 8f);
                    if (steered)
                    {
                        rb.linearVelocity = leapV0 + Vector3.down * LeapGravity * since;
                        // Nose along the flight; the AI's steering doesn't turn it in mid-air.
                        Vector3 f = Ballistics.Flat(leapV0);
                        if (f.sqrMagnitude > 0.01f) rb.MoveRotation(Quaternion.LookRotation(f, Vector3.up));
                        rb.angularVelocity = Vector3.zero;
                    }
                    else if (since >= leapTime * 0.5f && (rb.position.y < sea + 1f || since > leapTime + 2f))
                    {
                        if (buoy) buoy.enabled = true;
                        Vector3 lv = rb.linearVelocity; lv.y = Mathf.Max(lv.y, -4f); lv.x *= 0.3f; lv.z *= 0.3f;
                        rb.linearVelocity = lv;
                        phase = Phase.Cruise; phaseStart = Time.time; nextSpout = Time.time + 3f;
                    }
                    break;
            }
        }
    }
}
