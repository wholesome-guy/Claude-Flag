using System.Collections.Generic;
using UnityEngine;

namespace Naval
{
    /// <summary>
    /// Points on a ship's carvings that its nation's tricks use (see <see cref="NavyTraits"/>):
    /// the dragon's mouth, the whale's blowhole, parts that move, and so on.
    /// </summary>
    public class ShipFeatures : MonoBehaviour
    {
        public Transform mouth, spout, tailTip, fan, inflate;
        public readonly List<Transform> claws = new();
        public readonly List<Transform> spikes = new();
    }

    /// <summary>Simple looping motion for carved parts: tails sway, claws snap, legs paddle.</summary>
    public class OrnamentAnimator : MonoBehaviour
    {
        struct Sway { public Transform t; public Quaternion rest; public Vector3 axis; public float amp, speed, phase; }
        readonly List<Sway> sways = new();
        /// <summary>Scales every swing (NavyTraits raises it in a fight).</summary>
        public float energy = 1f;

        /// <summary>Every transform this animates.</summary>
        public void CollectTargets(ICollection<Transform> into) { foreach (var s in sways) if (s.t) into.Add(s.t); }

        public void Add(Transform t, Vector3 axis, float amp, float speed, float phase)
            => sways.Add(new Sway { t = t, rest = t.localRotation, axis = axis, amp = amp, speed = speed, phase = phase });

        void Update()
        {
            float time = Time.time;
            for (int i = 0; i < sways.Count; i++)
            {
                var s = sways[i];
                if (s.t == null) continue;
                s.t.localRotation = s.rest * Quaternion.AngleAxis(Mathf.Sin(time * s.speed * Mathf.Lerp(1f, 1.8f, energy - 1f) + s.phase) * s.amp * energy, s.axis);
            }
        }
    }

    /// <summary>
    /// Animal carvings for each nation's ships, built in code from tubes, plates and simple shapes:
    /// scorpion tails, crab claws, peacock fans, whale flukes, narwhal tusks and so on. Static pieces are
    /// merged into one mesh per material so a carved ship costs only a few draw calls; moving parts stay
    /// separate and are animated by <see cref="OrnamentAnimator"/>. Nothing here is random, so every
    /// machine builds the same ship.
    /// </summary>
    public static class ShipOrnaments
    {
        class Ctx
        {
            public ShipBuilder b;
            public Transform root, statics;
            public OrnamentAnimator anim;
            public ShipFeatures feat;
            public float k;   // size scale: 1 for a 34 m hull
            public Material hull, trim, dark, iron, sail, wood, glow, bone, white, black;

            public float Z(float zn) => b.ZOf(zn);
            public float Rail(float zn) => b.Sheer(zn);
            public float Deck(float zn) => b.DeckY(zn);
            public float Side(float zn, float y) => b.ProfileX(zn, y);
            public float BowZ => b.ZOf(1f);
            public float SternZ => b.ZOf(-1f);
            /// <summary>Top of the stern castle.</summary>
            public float SternTop => b.DeckY(-0.6f) + 2.3f * b.castleMul + (b.DeckY(-1f) - b.DeckY(-0.6f));
            public float ForeTop => b.DeckY(0.5f) + 1.3f * b.forecastleMul + (b.DeckY(0.78f) - b.DeckY(0.5f));
            public Material Lit(Color c, float smooth = 0.2f) => ShipMaterials.Lit(c, smooth);
            public Material Glow(Color c, float i = 2.5f) => ShipMaterials.Emissive(c, i);
        }

        public static void Build(ShipBuilder b, Transform root, string animal)
        {
            var c = new Ctx { b = b };
            var orn = new GameObject("Ornaments").transform;
            orn.SetParent(root, false);
            c.root = orn;
            c.statics = new GameObject("Static").transform;
            c.statics.SetParent(orn, false);
            c.anim = orn.gameObject.AddComponent<OrnamentAnimator>();
            c.feat = b.GetComponent<ShipFeatures>();
            if (c.feat == null) c.feat = b.gameObject.AddComponent<ShipFeatures>();
            c.k = Mathf.Clamp(b.length / 34f, 0.6f, 2.2f);
            c.hull = b.Mat("hull"); c.trim = b.Mat("trim"); c.dark = b.Mat("dark"); c.iron = b.Mat("iron");
            c.sail = b.Mat("sail"); c.wood = b.Mat("wood"); c.glow = b.Mat("glow");
            c.bone = ShipMaterials.Lit(new Color(0.9f, 0.86f, 0.74f), 0.25f);
            c.white = ShipMaterials.Lit(new Color(0.95f, 0.95f, 0.93f), 0.2f);
            c.black = ShipMaterials.Lit(new Color(0.04f, 0.04f, 0.05f), 0.3f);

            switch (animal)
            {
                case "Eagle": Eagle(c); break;
                case "Lion": Lion(c); break;
                case "Rhino": Rhino(c); break;
                case "Merchant": Merchant(c); break;
                case "Crocodile": Crocodile(c); break;
                case "Bear": Bear(c); break;
                case "Deer": Deer(c); break;
                case "Tortoise": Tortoise(c); break;
                case "Cat": Cat(c); break;
                case "Crane": Crane(c); break;
                case "Leopard": Leopard(c); break;
                case "Spider": Spider(c); break;
                case "Elephant": Elephant(c); break;
                case "Giraffe": Giraffe(c); break;
                case "Scorpion": Scorpion(c); break;
                case "Peacock": Peacock(c); break;
                case "Crab": Crab(c); break;
                case "Shark": Shark(c); break;
                case "Dragon": Dragon(c); break;
                case "Penguin": Penguin(c); break;
                case "Whale": Whale(c); break;
                case "Dolphin": Dolphin(c); break;
                case "Narwhal": Narwhal(c); break;
                case "Sabertooth": Sabertooth(c); break;
                case "Octopus": Octopus(c); break;
                case "Pufferfish": Pufferfish(c); break;
            }
            Combine(c.statics);
            MergeMovingParts(c, orn);
        }

        /// <summary>
        /// Parts that move (tails, legs, tentacles with their suckers, wings) were one renderer each. Everything
        /// that moves as one piece under the same pivot is merged into one renderer on that pivot; a part that
        /// moves on its own (a nested pivot, a puffer's spike, the fan) stays apart.
        /// </summary>
        static void MergeMovingParts(Ctx c, Transform orn)
        {
            var moving = new HashSet<Transform>();
            c.anim.CollectTargets(moving);
            var f = c.feat;
            foreach (var t in new[] { f.mouth, f.spout, f.tailTip, f.fan, f.inflate }) if (t) moving.Add(t);
            foreach (var t in f.claws) if (t) moving.Add(t);
            foreach (var t in f.spikes) if (t) moving.Add(t);
            var owner = MeshOwner.Of(c.b.gameObject);
            foreach (var t in moving) if (t.IsChildOf(orn)) MeshMerge.Merge(t, moving, owner);
            // Anything left loose that isn't under a moving part (or already merged in Static).
            moving.Add(c.statics);
            MeshMerge.Merge(orn, moving, owner);
        }

        // =====================================================================================
        // Building blocks
        // =====================================================================================

        static GameObject Prim(Ctx c, PrimitiveType type, Vector3 pos, Quaternion rot, Vector3 scale, Material m, string name, Transform parent = null)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent != null ? parent : c.statics, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = rot;
            go.transform.localScale = scale;
            go.GetComponent<MeshRenderer>().sharedMaterial = m;
            return go;
        }

        static GameObject Ball(Ctx c, Vector3 pos, Vector3 size, Material m, string name = "Ball", Transform parent = null, Quaternion? rot = null)
            => Prim(c, PrimitiveType.Sphere, pos, rot ?? Quaternion.identity, size, m, name, parent);

        static GameObject Mesh(Ctx c, Mesh mesh, Material m, string name, Transform parent = null)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent != null ? parent : c.statics, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = m;
            // One-off meshes (not the shared blob cache) belong to the ship: freed when it sinks or is rebuilt.
            if (mesh && (mesh.name == "Tube" || mesh.name == "Plate") && c.b) MeshOwner.Of(c.b.gameObject).Add(mesh);
            return go;
        }

        /// <summary>A transform to hang moving parts on.</summary>
        static Transform Pivot(Ctx c, string name, Vector3 pos, Quaternion rot, Transform parent = null)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent != null ? parent : c.root, false);
            t.localPosition = pos;
            t.localRotation = rot;
            return t;
        }

        /// <summary>
        /// A smooth rounded lump, <paramref name="size"/> across like <see cref="Ball"/>: power 2 is an egg, higher is a
        /// softened box (flat tops, blunt fronts). taperX/taperY narrow its front (+z) end, for snouts and beaks.
        /// </summary>
        static GameObject Blob(Ctx c, Vector3 pos, Vector3 size, Material m, float power = 2.6f, float taperX = 1f, float taperY = 1f,
            string name = "Blob", Transform parent = null, Quaternion? rot = null)
        {
            var go = Mesh(c, BlobMesh(power, taperX, taperY), m, name, parent);
            go.transform.localPosition = pos;
            go.transform.localRotation = rot ?? Quaternion.identity;
            go.transform.localScale = size;
            return go;
        }

        static readonly Dictionary<(Vector3, int), Mesh> blobCache = new();

        /// <summary>A unit (1 across) superellipsoid, shared between every ship that uses the same shape.</summary>
        internal static Mesh BlobMesh(float power, float taperX = 1f, float taperY = 1f) => BlobMesh(power, taperX, taperY, 18, 12);

        /// <summary>As <see cref="BlobMesh(float, float, float)"/> with a chosen resolution (lon x lat), for cheap small details.</summary>
        internal static Mesh BlobMesh(float power, float taperX, float taperY, int lon, int lat)
        {
            var key = (new Vector3(power, taperX, taperY), lon * 1000 + lat);
            if (blobCache.TryGetValue(key, out var cached) && cached != null) return cached;
            var v = new List<Vector3>();
            var t = new List<int>();
            Vector3 P(Vector3 d)
            {
                float s = Mathf.Pow(Mathf.Pow(Mathf.Abs(d.x), power) + Mathf.Pow(Mathf.Abs(d.y), power) + Mathf.Pow(Mathf.Abs(d.z), power), -1f / power);
                var p = d * s * 0.5f;
                float f = Mathf.InverseLerp(-0.5f, 0.5f, p.z);
                p.x *= Mathf.Lerp(1f, taperX, f);
                p.y *= Mathf.Lerp(1f, taperY, f);
                return p;
            }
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
                    int a = 1 + i * lon + j, b = 1 + i * lon + (j + 1) % lon, a2 = a + lon, b2 = b + lon;
                    t.Add(a); t.Add(b); t.Add(a2);
                    t.Add(b); t.Add(b2); t.Add(a2);
                }
            int lastRow = 1 + (lat - 2) * lon;
            for (int j = 0; j < lon; j++) { t.Add(bottom); t.Add(lastRow + j); t.Add(lastRow + (j + 1) % lon); }
            var m = new Mesh { name = "Blob" };
            m.SetVertices(v);
            m.SetTriangles(t, 0);
            m.RecalculateNormals();
            m.RecalculateBounds();
            blobCache[key] = m;
            return m;
        }

        /// <summary>Points along a cubic Bezier curve.</summary>
        internal static Vector3[] Bez(Vector3 a, Vector3 b, Vector3 cc, Vector3 d, int n = 12)
        {
            var p = new Vector3[n + 1];
            for (int i = 0; i <= n; i++)
            {
                float t = i / (float)n, u = 1f - t;
                p[i] = u * u * u * a + 3f * u * u * t * b + 3f * u * t * t * cc + t * t * t * d;
            }
            return p;
        }

        /// <summary>A tube along <paramref name="pts"/> whose radius at fraction f of its length is radius(f). Capped ends.</summary>
        static GameObject Tube(Ctx c, IList<Vector3> pts, System.Func<float, float> radius, Material m, string name = "Tube", Transform parent = null, int sides = 8)
            => Mesh(c, TubeMesh(pts, radius, sides), m, name, parent);

        static GameObject Tube(Ctx c, IList<Vector3> pts, float r0, float r1, Material m, string name = "Tube", Transform parent = null, int sides = 8)
            => Tube(c, pts, f => Mathf.Lerp(r0, r1, f), m, name, parent, sides);

        /// <summary>A tapered horn or tooth from a to b.</summary>
        static GameObject Cone(Ctx c, Vector3 a, Vector3 b, float r, Material m, string name = "Cone", Transform parent = null)
            => Tube(c, new[] { a, b }, r, 0.001f, m, name, parent, 7);

        /// <summary>A curved horn: from a, bulging towards bend, to tip.</summary>
        static GameObject Horn(Ctx c, Vector3 a, Vector3 bend, Vector3 tip, float r, Material m, string name = "Horn", Transform parent = null)
            => Tube(c, Bez(a, Vector3.Lerp(a, bend, 0.7f), Vector3.Lerp(bend, tip, 0.3f), tip, 8), r, 0.001f, m, name, parent, 7);

        internal static Mesh TubeMesh(IList<Vector3> pts, System.Func<float, float> radius, int sides)
        {
            int n = pts.Count;
            var v = new List<Vector3>();
            var t = new List<int>();
            var s = new float[n];
            for (int i = 1; i < n; i++) s[i] = s[i - 1] + Vector3.Distance(pts[i], pts[i - 1]);
            float total = Mathf.Max(0.0001f, s[n - 1]);
            Vector3 prevN = Vector3.zero;
            for (int i = 0; i < n; i++)
            {
                Vector3 tan = (pts[Mathf.Min(i + 1, n - 1)] - pts[Mathf.Max(i - 1, 0)]).normalized;
                if (tan.sqrMagnitude < 1e-6f) tan = Vector3.forward;
                Vector3 nrm;
                if (i == 0) nrm = Vector3.Cross(tan, Mathf.Abs(tan.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
                else
                {
                    nrm = prevN - Vector3.Dot(prevN, tan) * tan;
                    nrm = nrm.sqrMagnitude < 1e-6f ? Vector3.Cross(tan, Vector3.right).normalized : nrm.normalized;
                }
                prevN = nrm;
                Vector3 bin = Vector3.Cross(tan, nrm);
                float r = Mathf.Max(0.0005f, radius(s[i] / total));
                for (int k = 0; k < sides; k++)
                {
                    float a = k / (float)sides * Mathf.PI * 2f;
                    v.Add(pts[i] + (nrm * Mathf.Cos(a) + bin * Mathf.Sin(a)) * r);
                }
            }
            for (int i = 0; i < n - 1; i++)
                for (int k = 0; k < sides; k++)
                {
                    int a0 = i * sides + k, a1 = i * sides + (k + 1) % sides, b0 = a0 + sides, b1 = a1 + sides;
                    t.Add(a0); t.Add(b1); t.Add(b0);
                    t.Add(a0); t.Add(a1); t.Add(b1);
                }
            // Caps
            int cEnd = v.Count; v.Add(pts[n - 1]);
            int last = (n - 1) * sides;
            for (int k = 0; k < sides; k++) { t.Add(cEnd); t.Add(last + k); t.Add(last + (k + 1) % sides); }
            int cStart = v.Count; v.Add(pts[0]);
            for (int k = 0; k < sides; k++) { t.Add(cStart); t.Add((k + 1) % sides); t.Add(k); }
            var m = new Mesh { name = "Tube" };
            m.SetVertices(v);
            m.SetTriangles(t, 0);
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        /// <summary>A flat shape: the 2D <paramref name="outline"/> (convex, around its centre) laid out on the
        /// plane through <paramref name="origin"/> spanned by <paramref name="right"/> and <paramref name="up"/>, with thickness.</summary>
        static GameObject Plate(Ctx c, Vector3 origin, Vector3 right, Vector3 up, IList<Vector2> outline, float thick, Material m, string name = "Plate", Transform parent = null)
            => Mesh(c, PlateMesh(origin, right, up, outline, thick), m, name, parent);

        /// <summary>The mesh of <see cref="Plate"/>: a 2D outline (star-shaped around its centre) on a plane, with thickness.</summary>
        internal static Mesh PlateMesh(Vector3 origin, Vector3 right, Vector3 up, IList<Vector2> outline, float thick)
        {
            right = right.normalized; up = up.normalized;
            Vector3 n = Vector3.Cross(right, up).normalized * thick * 0.5f;
            int count = outline.Count;
            var v = new List<Vector3>();
            var t = new List<int>();
            Vector2 cen = Vector2.zero;
            foreach (var p in outline) cen += p;
            cen /= count;
            Vector3 P(Vector2 p) => origin + right * p.x + up * p.y;
            // Front and back faces (fans from the centre).
            int f0 = v.Count; v.Add(P(cen) + n);
            for (int i = 0; i < count; i++) v.Add(P(outline[i]) + n);
            int b0 = v.Count; v.Add(P(cen) - n);
            for (int i = 0; i < count; i++) v.Add(P(outline[i]) - n);
            for (int i = 0; i < count; i++)
            {
                int i1 = (i + 1) % count;
                t.Add(f0); t.Add(f0 + 1 + i); t.Add(f0 + 1 + i1);
                t.Add(b0); t.Add(b0 + 1 + i1); t.Add(b0 + 1 + i);
                // Rim, both ways round so it shows whichever way the outline winds.
                int a = f0 + 1 + i, bb = f0 + 1 + i1, cc = b0 + 1 + i, d = b0 + 1 + i1;
                t.Add(a); t.Add(cc); t.Add(d); t.Add(a); t.Add(d); t.Add(bb);
                t.Add(a); t.Add(d); t.Add(cc); t.Add(a); t.Add(bb); t.Add(d);
            }
            var mesh = new Mesh { name = "Plate" };
            mesh.SetVertices(v);
            mesh.SetTriangles(t, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>A pointed leaf/feather outline from (0,0) to (len,0).</summary>
        static Vector2[] Leaf(float len, float wid, int n = 14)
        {
            var p = new Vector2[n * 2];
            for (int i = 0; i < n; i++)
            {
                float f = i / (float)(n - 1);
                float w = Mathf.Sin(f * Mathf.PI) * (1f - 0.35f * f) * wid * 0.5f;
                p[i] = new Vector2(f * len, w);
                p[n * 2 - 1 - i] = new Vector2(f * len, -w);
            }
            return p;
        }

        /// <summary>A triangle outline: base from (-w/2,0) to (w/2,0), tip at (lean, h).</summary>
        static Vector2[] Tri(float w, float h, float lean = 0f) => new[] { new Vector2(-w * 0.5f, 0f), new Vector2(lean, h), new Vector2(w * 0.5f, 0f) };

        static Vector2[] Ellipse(float rx, float ry, int n = 16)
        {
            var p = new Vector2[n];
            for (int i = 0; i < n; i++) { float a = i / (float)n * Mathf.PI * 2f; p[i] = new Vector2(Mathf.Cos(a) * rx, Mathf.Sin(a) * ry); }
            return p;
        }

        /// <summary>A pair of glowing eyes either side of x = 0.</summary>
        static void Eyes(Ctx c, Vector3 at, float apart, float r, Color glow, Transform parent = null)
        {
            var m = c.Glow(glow, 2.2f);
            foreach (float s in new[] { -1f, 1f })
            {
                Ball(c, at + new Vector3(s * apart, 0f, 0f), Vector3.one * r * 1.35f, c.black, "Eye Socket", parent);
                Ball(c, at + new Vector3(s * (apart + r * 0.35f), 0f, r * 0.2f), Vector3.one * r, m, "Eye", parent);
            }
        }

        /// <summary>A point on the hull side at section zn, height y, pushed out by <paramref name="out"/>.</summary>
        static Vector3 OnSide(Ctx c, float s, float zn, float y, float @out = 0f) => new Vector3(s * (c.Side(zn, y) + @out), y, c.Z(zn));

        /// <summary>Merge every static piece into one mesh per material.</summary>
        static void Combine(Transform group)
        {
            var byMat = new Dictionary<Material, List<CombineInstance>>();
            var counts = new Dictionary<Material, int>();
            var toKill = new List<GameObject>();
            Matrix4x4 inv = group.worldToLocalMatrix;
            foreach (var mf in group.GetComponentsInChildren<MeshFilter>())
            {
                var mr = mf.GetComponent<MeshRenderer>();
                if (mr == null || mf.sharedMesh == null || mr.sharedMaterial == null) continue;
                if (!byMat.TryGetValue(mr.sharedMaterial, out var list)) { list = new List<CombineInstance>(); byMat[mr.sharedMaterial] = list; counts[mr.sharedMaterial] = 0; }
                list.Add(new CombineInstance { mesh = mf.sharedMesh, transform = inv * mf.transform.localToWorldMatrix });
                counts[mr.sharedMaterial] += mf.sharedMesh.vertexCount;
                toKill.Add(mf.gameObject);
            }
            var owner = group.GetComponentInParent<MeshOwner>();
            foreach (var kv in byMat)
            {
                var mesh = new Mesh { name = "Ornaments" };
                if (owner) owner.Add(mesh);   // freed with the ship
                if (counts[kv.Key] > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                mesh.CombineMeshes(kv.Value.ToArray(), true, true);
                mesh.RecalculateBounds();
                var go = new GameObject("Ornament Mesh");
                go.transform.SetParent(group, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                go.AddComponent<MeshRenderer>().sharedMaterial = kv.Key;
            }
            // The pieces are merged now: free their one-off meshes (tubes and plates are made per call; blobs
            // come from a shared cache and stay).
            foreach (var go in toKill)
            {
                var m = go.GetComponent<MeshFilter>().sharedMesh;
                if (m && (m.name == "Tube" || m.name == "Plate")) Object.Destroy(m);
                Object.DestroyImmediate(go);
            }
        }

        // =====================================================================================
        // The nations
        // =====================================================================================

        static void Eagle(Ctx c)
        {
            // A fierce white eagle's head with a hooked beak at the bow, folded wings along both sides,
            // and a fan of tail feathers over the stern.
            float k = c.k;
            // The carved head replaces the kit's little bird figurehead.
            var kitHead = c.root.parent != null ? c.root.parent.Find("Figurehead") : null;
            if (kitHead != null) Object.DestroyImmediate(kitHead.gameObject);

            var beakMat = c.Lit(new Color(0.98f, 0.72f, 0.12f), 0.35f);
            var h = new Vector3(0f, c.Rail(1f) + 0.3f * k, c.BowZ + 0.4f * k);
            Blob(c, h + new Vector3(0f, -1.1f, -1.6f) * k, new Vector3(2.6f, 3.4f, 3.4f) * k, c.white, 2.2f, 0.9f, 1f, "Neck");
            Blob(c, h, new Vector3(2.7f, 2.4f, 3.4f) * k, c.white, 2.3f, 0.7f, 0.8f, "Head");
            // Neck ruff: white feathers swept back round the throat.
            var ruff = h + new Vector3(0f, -0.4f, -1.2f) * k;
            for (int i = 0; i < 9; i++)
            {
                float a = Mathf.Lerp(-40f, 220f, i / 8f) * Mathf.Deg2Rad;
                var outDir = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
                var dir = (outDir * 0.3f + Vector3.back).normalized;
                Plate(c, ruff + outDir * 1.2f * k, dir, Vector3.Cross(outDir, Vector3.forward), Leaf(2.3f * k, 1.0f * k), 0.12f, c.white, "Ruff");
            }
            // Hooked beak: a fat yellow upper bill curling down over a short lower one.
            Ball(c, h + new Vector3(0f, 0.15f, 1.35f) * k, new Vector3(1.7f, 1.2f, 1.1f) * k, beakMat, "Cere");
            var beak = Tube(c, Bez(Vector3.zero, new Vector3(0f, 0.45f, 1.0f) * k, new Vector3(0f, 0.3f, 2.1f) * k, new Vector3(0f, -1.2f, 2.0f) * k, 10),
                f => Mathf.Lerp(0.78f, 0.05f, Mathf.Pow(f, 1.6f)) * k, beakMat, "Upper Beak");
            beak.transform.localPosition = h + new Vector3(0f, 0.15f, 1.2f) * k;
            beak.transform.localScale = new Vector3(1.25f, 1f, 1f);
            Ball(c, h + new Vector3(0f, -0.45f, 1.9f) * k, new Vector3(0.9f, 0.35f, 1.1f) * k, c.Lit(new Color(0.4f, 0.06f, 0.06f)), "Mouth");
            Tube(c, Bez(h + new Vector3(0f, -0.5f, 1.2f) * k, h + new Vector3(0f, -0.7f, 1.7f) * k, h + new Vector3(0f, -0.72f, 2.1f) * k, h + new Vector3(0f, -0.55f, 2.4f) * k, 6),
                0.4f * k, 0.08f * k, beakMat, "Lower Beak");
            foreach (float s in new[] { -1f, 1f })
            {
                Ball(c, h + new Vector3(s * 1.0f, 0.25f, 0.8f) * k, new Vector3(0.45f, 0.42f, 0.6f) * k, c.Glow(new Color(1f, 0.75f, 0.1f), 1.6f), "Eye");
                Ball(c, h + new Vector3(s * 1.2f, 0.25f, 0.88f) * k, new Vector3(0.12f, 0.3f, 0.3f) * k, c.black, "Pupil");
                // A heavy brow pulled down over the eye: the scowl.
                Blob(c, h + new Vector3(s * 0.88f, 0.58f, 0.95f) * k, new Vector3(0.95f, 0.5f, 2.2f) * k, c.white, 2.4f, 0.7f, 0.8f, "Brow",
                    rot: Quaternion.Euler(18f, -s * 12f, s * 22f));
            }

            // Folded wings: a gilded arm from the shoulder at the bow, coverts, secondaries and long primaries sweeping aft.
            foreach (float s in new[] { -1f, 1f })
            {
                Vector3 shoulder = OnSide(c, s, 0.62f, c.Rail(0.62f) - 1.5f, 0.35f);
                Vector3 wrist = OnSide(c, s, 0.08f, c.Rail(0.08f) - 2.1f, 0.35f);
                var arm = Bez(shoulder, shoulder + new Vector3(0f, 0.3f, -2f) * k, wrist + new Vector3(0f, 0.4f, 2.5f) * k, wrist, 10);
                for (int i = 0; i < arm.Length; i++)
                {
                    float zn = arm[i].z / c.BowZ;
                    arm[i].x = s * (c.Side(zn, arm[i].y) + 0.4f);
                }
                // Primaries first (innermost), then secondaries, then a scalloped row of coverts on top.
                for (int i = 0; i < 5; i++)
                    WingFeather(c, s, Vector3.Lerp(arm[5], arm[10], i / 4f) + Vector3.down * 0.3f * k, 8f * k + i * 0.9f * k, Mathf.Lerp(14f, 6f, i / 4f), 1.6f * k, 0.12f, c.trim);
                for (int i = 0; i < 7; i++)
                    WingFeather(c, s, arm[Mathf.Min(10, 1 + i)] + Vector3.down * 0.2f * k, 3.6f * k, Mathf.Lerp(34f, 22f, i / 6f), 1.5f * k, 0.25f, c.white);
                for (int i = 0; i < 9; i++)
                    WingFeather(c, s, Vector3.Lerp(arm[0], arm[10], i / 8f), 2.0f * k, Mathf.Lerp(40f, 26f, i / 8f), 1.4f * k, 0.38f, c.sail);
            }
            var tail = Pivot(c, "Tail Feathers", new Vector3(0f, c.SternTop - 0.6f, c.SternZ + 0.4f), Quaternion.identity);
            for (int i = 0; i < 7; i++)
            {
                float a = Mathf.Lerp(-55f, 55f, i / 6f);
                var dir = Quaternion.Euler(20f, 0f, a) * Vector3.back;
                Plate(c, Vector3.zero, dir, Vector3.Cross(dir, Vector3.right).normalized, Leaf(5.5f * c.k, 1.3f * c.k), 0.1f, i % 2 == 0 ? c.trim : c.sail, "Tail Feather", tail);
            }
            c.anim.Add(tail, Vector3.forward, 6f, 1.3f, 0f);
        }

        /// <summary>One wing feather laid along the hull side from <paramref name="root"/>, pointing aft and down
        /// by <paramref name="down"/> degrees, kept just off the planking.</summary>
        static void WingFeather(Ctx c, float s, Vector3 root, float len, float down, float wid, float @out, Material m)
        {
            float a = down * Mathf.Deg2Rad;
            var tip = root + new Vector3(0f, -Mathf.Sin(a), -Mathf.Cos(a)) * len;
            float rzn = Mathf.Clamp(root.z / c.BowZ, -1f, 1f), tzn = Mathf.Clamp(tip.z / c.BowZ, -1f, 1f);
            root.x = s * (c.Side(rzn, root.y) + 0.1f + @out);
            tip.x = s * (c.Side(tzn, Mathf.Max(tip.y, 0f)) + 0.1f + @out);
            var dir = tip - root;
            Plate(c, root, dir, Vector3.Cross(dir, new Vector3(s, 0f, 0f)), Leaf(dir.magnitude, wid), 0.12f, m, "Wing Feather");
        }

        static void Lion(Ctx c)
        {
            // A mane of golden blades round the stem, and a tufted tail.
            var cen = new Vector3(0f, c.Rail(1f) - 1f * c.k, c.BowZ - 1.6f * c.k);
            for (int i = 0; i < 12; i++)
            {
                float a = i / 12f * Mathf.PI * 2f;
                var outDir = new Vector3(Mathf.Cos(a), Mathf.Sin(a), -0.35f).normalized;
                Plate(c, cen, Vector3.Cross(outDir, Vector3.forward), outDir, Tri(1.4f * c.k, 3.2f * c.k), 0.2f, i % 2 == 0 ? c.trim : c.wood, "Mane");
            }
            var tp = Pivot(c, "Tail", new Vector3(0f, c.SternTop - 0.5f, c.SternZ + 0.3f), Quaternion.identity);
            var pts = Bez(Vector3.zero, new Vector3(0f, -1.5f, -3f) * c.k, new Vector3(0f, 2.5f, -5f) * c.k, new Vector3(0f, 3.5f, -3.5f) * c.k);
            Tube(c, pts, 0.32f * c.k, 0.18f * c.k, c.hull, "Tail", tp);
            Ball(c, pts[pts.Length - 1], new Vector3(1.2f, 1.6f, 1.2f) * c.k, c.trim, "Tuft", tp);
            c.anim.Add(tp, Vector3.up, 18f, 1.1f, 0f);
        }

        static void Rhino(Ctx c)
        {
            // A great horn over the ram, a second one behind, and riveted armour plates.
            var stem = new Vector3(0f, c.Rail(1f) - 1.2f * c.k, c.BowZ + 0.3f);
            Horn(c, stem, stem + new Vector3(0f, 1.5f, 4.5f) * c.k, stem + new Vector3(0f, 6f, 5.5f) * c.k, 1.1f * c.k, c.bone, "Horn");
            var s2 = stem + new Vector3(0f, 1.3f, -2.2f) * c.k;
            Horn(c, s2, s2 + new Vector3(0f, 1.5f, 1.2f) * c.k, s2 + new Vector3(0f, 3f, 1.6f) * c.k, 0.7f * c.k, c.bone, "Horn");
            foreach (float s in new[] { -1f, 1f })
                for (int i = 0; i < 4; i++)
                {
                    float zn = Mathf.Lerp(0.65f, -0.75f, i / 3f);
                    float y = c.Rail(zn) - 1.6f;
                    var o = OnSide(c, s, zn, y, 0.25f);
                    Ball(c, o, new Vector3(0.6f, 2.6f, 6.5f) * c.k, c.iron, "Armour Plate", rot: Quaternion.Euler(0f, s * 4f, 0f));
                    for (int r = -1; r <= 1; r++)
                        Ball(c, o + new Vector3(s * 0.32f * c.k, 0.6f * c.k, r * 2f * c.k), Vector3.one * 0.3f * c.k, c.trim, "Rivet");
                }
        }

        static void Merchant(Ctx c)
        {
            // A deck crowded with goods either side of a clear centre walkway (the masts and guns stay free):
            // crate stacks under cargo nets, barrels standing and racked, and piles of sacks.
            float u = Mathf.Lerp(1f, c.k, 0.5f);     // props grow a little with the ship, not as fast as the hull
            float hb = c.b.beam * 0.5f;
            var pale = c.Lit(new Color(0.66f, 0.5f, 0.3f));
            var stave = c.Lit(new Color(0.52f, 0.34f, 0.18f));
            var cloth = c.Lit(new Color(0.7f, 0.58f, 0.4f));
            var rope = c.Lit(new Color(0.42f, 0.33f, 0.2f));
            var iron = c.iron;

            Vector3 At(float zn, float side, float dz = 0f, float up = 0f) => new Vector3(side * hb, c.Deck(zn) + up, c.Z(zn) + dz);

            void Crate(Vector3 p, float sz, float yaw, Material m)
            {
                var rot = Quaternion.Euler(0f, yaw, 0f);
                Prim(c, PrimitiveType.Cube, p + Vector3.up * sz * 0.5f, rot, Vector3.one * sz, m, "Crate");
                Prim(c, PrimitiveType.Cube, p + Vector3.up * sz * 0.5f, rot, new Vector3(sz * 1.04f, sz * 0.14f, sz * 1.04f), stave, "Crate Band");
            }
            void Barrel(Vector3 p, float lying, float yaw)
            {
                float r = 0.42f * u, h = 1.1f * u;
                var rot = Quaternion.Euler(0f, yaw, 0f) * Quaternion.Euler(lying, 0f, 0f);
                Vector3 axis = rot * Vector3.up;
                var cen = p + Vector3.up * (lying > 1f ? r : h * 0.5f);
                Prim(c, PrimitiveType.Cylinder, cen, rot, new Vector3(r * 2f, h * 0.5f, r * 2f), stave, "Barrel");
                Prim(c, PrimitiveType.Cylinder, cen, rot, new Vector3(r * 2.18f, h * 0.3f, r * 2.18f), stave, "Barrel Belly");
                foreach (float f in new[] { -0.36f, 0.36f })
                    Prim(c, PrimitiveType.Cylinder, cen + axis * h * f, rot, new Vector3(r * 2.08f, 0.05f * u, r * 2.08f), iron, "Hoop");
            }
            void Sack(Vector3 p, float yaw)
            {
                Blob(c, p + Vector3.up * 0.32f * u, new Vector3(1.05f, 0.7f, 0.8f) * u, cloth, 2f, 0.8f, 0.9f, "Sack", rot: Quaternion.Euler(0f, yaw, 0f));
            }
            void Net(Vector3 p, float w, float d, float h)
            {
                // Ropes thrown over a stack: a few over the top each way.
                for (int i = 0; i < 3; i++)
                {
                    float f = (i - 1) * 0.32f;
                    Tube(c, new[] { p + new Vector3(-w * 0.55f, 0.05f, f * d), p + new Vector3(-w * 0.5f, h, f * d), p + new Vector3(w * 0.5f, h, f * d), p + new Vector3(w * 0.55f, 0.05f, f * d) }, 0.05f * u, 0.05f * u, rope, "Net", sides: 5);
                    Tube(c, new[] { p + new Vector3(f * w, 0.05f, -d * 0.55f), p + new Vector3(f * w, h + 0.02f, -d * 0.5f), p + new Vector3(f * w, h + 0.02f, d * 0.5f), p + new Vector3(f * w, 0.05f, d * 0.55f) }, 0.05f * u, 0.05f * u, rope, "Net", sides: 5);
                }
            }

            float cs = 1.05f * u;
            foreach (float s in new[] { -1f, 1f })
            {
                // Forward: a netted crate stack (or barrels on the other side).
                var fwd = At(0.27f, s * 0.42f);
                if (s < 0f)
                {
                    Crate(fwd + new Vector3(-cs * 0.52f, 0f, -cs * 0.52f), cs, 3f, c.wood);
                    Crate(fwd + new Vector3(cs * 0.52f, 0f, -cs * 0.52f), cs, -4f, pale);
                    Crate(fwd + new Vector3(-cs * 0.52f, 0f, cs * 0.52f), cs, 2f, pale);
                    Crate(fwd + new Vector3(cs * 0.52f, 0f, cs * 0.52f), cs, -2f, c.wood);
                    Crate(fwd + new Vector3(0f, cs, 0f), cs * 0.95f, 12f, c.wood);
                    Net(fwd, cs * 2.1f, cs * 2.1f, cs * 1.95f);
                }
                else
                {
                    for (int i = 0; i < 4; i++) Barrel(fwd + new Vector3((i % 2 - 0.5f) * 0.95f * u, 0f, (i / 2 - 0.5f) * 0.95f * u), 0f, i * 25f);
                    Barrel(fwd + new Vector3(0f, 1.1f * u, 0f), 0f, 10f);
                    Sack(fwd + new Vector3(-0.2f * u, 0f, 1.3f * u), 20f);
                }
                // Midships: sacks heaped against crates.
                var mid = At(-0.02f, s * 0.4f);
                Crate(mid + new Vector3(0f, 0f, -0.6f * u), cs, s * 8f, s < 0f ? pale : c.wood);
                Crate(mid + new Vector3(0f, cs, -0.6f * u), cs * 0.8f, s * -14f, s < 0f ? c.wood : pale);
                for (int i = 0; i < 4; i++)
                    Sack(mid + new Vector3((i % 2 - 0.5f) * 0.9f * u, (i / 3) * 0.5f * u, 0.75f * u + (i / 2) * 0.7f * u), i * 37f + s * 15f);
                // Aft: barrels racked on their sides, a pyramid lashed down.
                var aft = At(-0.42f, s * 0.42f);
                for (int i = 0; i < 3; i++) Barrel(aft + new Vector3(0f, 0f, (i - 1) * 0.9f * u), 90f, 90f);
                for (int i = 0; i < 2; i++) Barrel(aft + new Vector3(0f, 0.73f * u, (i - 0.5f) * 0.9f * u), 90f, 90f);
                Net(aft + new Vector3(0f, 0f, 0f), 1.2f * u, 2.6f * u, 1.65f * u);
                Crate(aft + new Vector3(0f, 0f, 1.95f * u), cs * 0.8f, 30f, pale);
            }
        }

        static void Crocodile(Ctx c)
        {
            // A broad, flat, U-shaped snout at the waterline with interlocking teeth, raised eyes under knobbly
            // brows on the back of the skull, rows of scutes and a swaying tail.
            float k = c.k;
            var r = new Vector3(0f, 0.9f * k, c.BowZ - 1.2f * k);   // the jaw hinge
            var mouth = c.Lit(new Color(0.62f, 0.32f, 0.3f));
            Blob(c, r + new Vector3(0f, 0.6f, 1.8f) * k, new Vector3(4.8f, 1.7f, 5.2f) * k, c.hull, 3f, 0.95f, 0.8f, "Skull");
            const float SW = 4.4f, SL = 7.6f, SP = 2.8f, STX = 0.78f, SCZ = 6f;
            Blob(c, r + new Vector3(0f, 0.55f, SCZ) * k, new Vector3(SW, 1.25f, SL) * k, c.hull, SP, STX, 0.8f, "Snout");
            Blob(c, r + new Vector3(0f, 0.95f, 8.9f) * k, new Vector3(2.2f, 0.7f, 1.6f) * k, c.hull, 2.4f, 0.9f, 0.9f, "Nose Pad");
            Blob(c, r + new Vector3(0f, -0.45f, 5.6f) * k, new Vector3(4.2f, 0.9f, 8.4f) * k, c.trim, SP, STX, 0.8f, "Lower Jaw", rot: Quaternion.Euler(4f, 0f, 0f));
            Blob(c, r + new Vector3(0f, 0.05f, 5.2f) * k, new Vector3(3.8f, 0.5f, 7f) * k, mouth, 2.6f, 0.78f, 0.8f, "Mouth");
            // Half the snout's width at z (in k units from the hinge), just below its middle.
            float HalfW(float z)
            {
                float uu = Mathf.Clamp((z - SCZ) / (SL * 0.5f), -1f, 1f);
                float rest = 1f - Mathf.Pow(Mathf.Abs(uu), SP) - Mathf.Pow(0.3f, SP);
                return SW * 0.5f * Mathf.Pow(Mathf.Max(0f, rest), 1f / SP) * Mathf.Lerp(1f, STX, (uu + 1f) * 0.5f);
            }
            foreach (float s in new[] { -1f, 1f })
            {
                for (int i = 0; i < 8; i++)
                {
                    float z = Mathf.Lerp(2.6f, 9.3f, i / 7f);
                    float x = s * (HalfW(z) - 0.12f);
                    float len = i == 2 || i == 6 ? 1.0f : 0.7f;
                    Cone(c, r + new Vector3(x, 0.35f, z) * k, r + new Vector3(x * 1.04f, 0.35f - len, z) * k, 0.24f * k, c.bone, "Tooth");
                    if (i % 2 == 1)
                    {
                        float z2 = z + 0.45f, x2 = s * (HalfW(z2) - 0.3f);
                        Cone(c, r + new Vector3(x2, -0.35f, z2) * k, r + new Vector3(x2 * 1.04f, 0.45f, z2) * k, 0.2f * k, c.bone, "Tooth");
                    }
                }
                // Raised eyes with a slit pupil, knobbly brows over them, and bony bumps along the skull.
                var eye = r + new Vector3(s * 1.2f, 1.45f, 1.6f) * k;
                Blob(c, eye, new Vector3(1.2f, 0.9f, 1.6f) * k, c.hull, 2.4f, 0.8f, 0.8f, "Eye Turret");
                Ball(c, eye + new Vector3(s * 0.12f, 0.12f, 0.45f) * k, new Vector3(0.6f, 0.5f, 0.6f) * k, c.Glow(new Color(1f, 0.8f, 0.1f), 2f), "Eye");
                Ball(c, eye + new Vector3(s * 0.14f, 0.12f, 0.74f) * k, new Vector3(0.1f, 0.45f, 0.08f) * k, c.black, "Pupil");
                // A hard, knobbly ridge over each eye, low and slanting in: no friendly frog eyes.
                Blob(c, eye + new Vector3(s * 0.05f, 0.42f, 0.2f) * k, new Vector3(1.1f, 0.42f, 1.5f) * k, c.hull, 2.6f, 0.7f, 0.8f, "Brow", rot: Quaternion.Euler(14f, s * -10f, s * 14f));
                for (int j = 0; j < 2; j++)
                    Ball(c, eye + new Vector3(s * 0.2f, 0.55f, -0.35f + 0.5f * j) * k, Vector3.one * 0.38f * k, c.trim, "Brow Knob");
                for (int j = 0; j < 3; j++)
                    Ball(c, r + new Vector3(s * 0.55f, 1.4f, -0.6f + 0.8f * j) * k, new Vector3(0.55f, 0.4f, 0.65f) * k, c.trim, "Skull Bump");
                Ball(c, r + new Vector3(s * 0.45f, 1.25f, 9.1f) * k, new Vector3(0.45f, 0.3f, 0.45f) * k, c.black, "Nostril");
                for (int i = 0; i < 9; i++)
                {
                    float zn = Mathf.Lerp(0.55f, -0.9f, i / 8f);
                    var at = OnSide(c, s, zn, c.Rail(zn), -0.25f);
                    Prim(c, PrimitiveType.Cube, at + Vector3.up * 0.25f, Quaternion.Euler(45f, 0f, 45f), Vector3.one * 0.75f * c.k, c.trim, "Scute");
                }
            }
            var tail = Pivot(c, "Tail", new Vector3(0f, 0.5f, c.SternZ + 0.5f), Quaternion.identity);
            var pts = Bez(Vector3.zero, new Vector3(0f, -0.2f, -4f) * c.k, new Vector3(0f, -0.5f, -8f) * c.k, new Vector3(0f, -0.8f, -12f) * c.k);
            Tube(c, pts, 1.3f * c.k, 0.1f * c.k, c.hull, "Tail", tail);
            for (int i = 1; i < 6; i++)
                Prim(c, PrimitiveType.Cube, pts[i * 2] + Vector3.up * (1.2f - i * 0.18f) * c.k, Quaternion.Euler(45f, 0f, 0f), Vector3.one * (0.7f - i * 0.08f) * c.k, c.trim, "Tail Scute", tail);
            c.anim.Add(tail, Vector3.up, 16f, 1.2f, 0f);
        }

        static void Bear(Ctx c)
        {
            // A snarling war-bear at the bow: an iron spiked helm, a heavy scowling brow over small red eyes,
            // a wrinkled muzzle drawn back over fangs, a scarred face, and great claws gripping the waterline.
            float k = c.k;
            var h = new Vector3(0f, c.Rail(1f) - 0.4f * k, c.BowZ - 0.4f * k);
            var gum = c.Lit(new Color(0.42f, 0.06f, 0.07f));
            var scar = c.Lit(new Color(0.6f, 0.3f, 0.26f));
            var red = c.Glow(new Color(1f, 0.15f, 0.05f), 3f);
            Blob(c, h, new Vector3(4.8f, 3.6f, 4.2f) * k, c.hull, 2.4f, 0.9f, 0.85f, "Head");
            // Shaggy cheek ruffs: spikes of fur swept back.
            foreach (float s in new[] { -1f, 1f })
                for (int i = 0; i < 3; i++)
                {
                    var root = h + new Vector3(s * 1.9f, -0.3f - i * 0.55f, 0.2f) * k;
                    Horn(c, root, root + new Vector3(s * 0.8f, 0.1f, -0.6f) * k, root + new Vector3(s * 1.3f, -0.3f - i * 0.2f, -1.4f) * k, 0.45f * k, c.hull, "Ruff");
                }
            // Iron helm with spikes and rivets.
            Blob(c, h + new Vector3(0f, 1.3f, 0.1f) * k, new Vector3(4f, 1.6f, 3.6f) * k, c.iron, 2.4f, 0.9f, 1f, "Helm");
            Cone(c, h + new Vector3(0f, 1.9f, 0.4f) * k, h + new Vector3(0f, 3.6f, 1.2f) * k, 0.5f * k, c.iron, "Helm Spike");
            foreach (float s in new[] { -1f, 1f })
            {
                Cone(c, h + new Vector3(s * 1.1f, 1.8f, 0f) * k, h + new Vector3(s * 2.1f, 3.1f, 0.3f) * k, 0.4f * k, c.iron, "Helm Spike");
                for (int i = 0; i < 3; i++)
                    Ball(c, h + new Vector3(s * (0.6f + i * 0.55f), 0.65f + i * 0.08f, 1.55f - i * 0.45f) * k, Vector3.one * 0.3f * k, c.trim, "Rivet");
                // Ears pinned back under the helm, one torn.
                Blob(c, h + new Vector3(s * 2.05f, 1.15f, -0.9f) * k, new Vector3(0.9f, s < 0f ? 0.8f : 1.1f, 0.45f) * k, c.hull, 2.2f, 1f, 1f, "Ear",
                    rot: Quaternion.Euler(-35f, s * 20f, s * -40f));
                // The scowl: a heavy brow slanting down to the nose, over a small burning eye.
                Blob(c, h + new Vector3(s * 0.85f, 0.65f, 1.75f) * k, new Vector3(1.8f, 0.6f, 1.1f) * k, c.hull, 2.3f, 1f, 1f, "Brow",
                    rot: Quaternion.Euler(0f, s * -10f, s * 24f));
                Ball(c, h + new Vector3(s * 0.95f, 0.25f, 1.9f) * k, new Vector3(0.62f, 0.3f, 0.3f) * k, c.black, "Eye Socket", rot: Quaternion.Euler(0f, 0f, s * 22f));
                Ball(c, h + new Vector3(s * 0.97f, 0.27f, 1.98f) * k, new Vector3(0.42f, 0.2f, 0.25f) * k, red, "Eye", rot: Quaternion.Euler(0f, 0f, s * 22f));
                // Great fangs, upper and lower.
                Cone(c, h + new Vector3(s * 0.62f, -0.85f, 2.95f) * k, h + new Vector3(s * 0.55f, -2.2f, 3.05f) * k, 0.3f * k, c.bone, "Fang");
                Cone(c, h + new Vector3(s * 0.6f, -1.75f, 2.7f) * k, h + new Vector3(s * 0.55f, -0.75f, 2.85f) * k, 0.24f * k, c.bone, "Fang");
                // A paw over the side with four claws.
                var paw = OnSide(c, s, 0.72f, 0.8f * k, 0.6f);
                Blob(c, paw, new Vector3(1.6f, 2.4f, 2.6f) * k, c.hull, 2.3f, 1f, 1f, "Paw");
                for (int i = 0; i < 4; i++)
                {
                    var root = paw + new Vector3(s * 0.5f, -0.7f, (i - 1.5f) * 0.6f) * k;
                    Horn(c, root, root + new Vector3(s * 0.8f, -0.6f, 0f) * k, root + new Vector3(s * 0.5f, -2.1f, 0.2f) * k, 0.28f * k, c.bone, "Claw");
                }
            }
            // Three claw-mark scars raked across the left eye.
            for (int i = 0; i < 3; i++)
            {
                var a0 = h + new Vector3(-1.9f + i * 0.1f, 1.05f - i * 0.05f, 0.9f + i * 0.35f) * k;
                var a1 = h + new Vector3(-1.05f + i * 0.2f, -0.65f - i * 0.05f, 2.0f + i * 0.3f) * k;
                Tube(c, Bez(a0, Vector3.Lerp(a0, a1, 0.33f) + new Vector3(-0.15f, 0f, 0.1f) * k, Vector3.Lerp(a0, a1, 0.66f) + new Vector3(-0.12f, 0f, 0.15f) * k, a1, 6),
                    f => Mathf.Sin(f * Mathf.PI) * 0.13f * k + 0.02f, scar, "Scar");
            }
            // Snarling muzzle: wrinkled bridge, a wet black nose, lips drawn back off a red mouth.
            Blob(c, h + new Vector3(0f, -0.35f, 2.15f) * k, new Vector3(2.6f, 1.5f, 2.6f) * k, c.trim, 2.3f, 0.85f, 0.9f, "Muzzle");
            for (int i = 0; i < 3; i++)
            {
                float z = 1.85f + i * 0.4f, y = 0.45f - i * 0.05f;
                Tube(c, Bez(h + new Vector3(-0.75f, y - 0.2f, z) * k, h + new Vector3(-0.4f, y + 0.12f, z) * k, h + new Vector3(0.4f, y + 0.12f, z) * k, h + new Vector3(0.75f, y - 0.2f, z) * k, 6),
                    0.13f * k, 0.13f * k, c.hull, "Snarl Wrinkle");
            }
            Blob(c, h + new Vector3(0f, 0.05f, 3.4f) * k, new Vector3(1.25f, 0.75f, 0.7f) * k, c.black, 2.2f, 0.8f, 0.9f, "Nose");
            Blob(c, h + new Vector3(0f, -1.15f, 2.3f) * k, new Vector3(2.1f, 1.1f, 1.9f) * k, gum, 2.2f, 1f, 1f, "Mouth");
            Blob(c, h + new Vector3(0f, -1.8f, 2.0f) * k, new Vector3(2.3f, 0.8f, 2.4f) * k, c.trim, 2.4f, 0.8f, 0.9f, "Lower Jaw", rot: Quaternion.Euler(16f, 0f, 0f));
            for (int i = 0; i < 4; i++)
            {
                float x = (i - 1.5f) * 0.28f;
                Cone(c, h + new Vector3(x, -0.85f, 3.15f) * k, h + new Vector3(x, -1.35f, 3.2f) * k, 0.12f * k, c.bone, "Tooth");
            }
            Ball(c, new Vector3(0f, c.SternTop - 1f, c.SternZ - 0.2f), Vector3.one * 1.4f * c.k, c.hull, "Tail");
        }

        static void Deer(Ctx c)
        {
            // Branching antlers over the bow, a white scut at the stern, a few dapples.
            float y = c.ForeTop;
            foreach (float s in new[] { -1f, 1f })
            {
                var a = new Vector3(s * 0.8f * c.k, y, c.Z(0.72f));
                var beam = Bez(a, a + new Vector3(s * 1.5f, 3f, 0.5f) * c.k, a + new Vector3(s * 3.5f, 5f, -1.5f) * c.k, a + new Vector3(s * 4.2f, 7.5f, -1f) * c.k, 10);
                Tube(c, beam, 0.32f * c.k, 0.1f * c.k, c.bone, "Antler");
                for (int i = 3; i <= 9; i += 3)
                {
                    var p = beam[i];
                    Horn(c, p, p + new Vector3(s * 0.3f, 1f, 0.9f) * c.k, p + new Vector3(s * 0.2f, 2.4f, 1.4f) * c.k, 0.16f * c.k, c.bone, "Tine");
                }
            }
            var tail = Pivot(c, "Tail", new Vector3(0f, c.SternTop + 0.1f, c.SternZ + 0.2f), Quaternion.identity);
            Ball(c, new Vector3(0f, 0.8f, -0.4f) * c.k, new Vector3(1.2f, 2f, 0.8f) * c.k, c.white, "Scut", tail);
            c.anim.Add(tail, Vector3.right, 25f, 3f, 0f);
            foreach (float s in new[] { -1f, 1f })
                for (int i = 0; i < 6; i++)
                {
                    float zn = Mathf.Lerp(0.5f, -0.6f, i / 5f);
                    float yy = c.Rail(zn) - 0.9f - (i % 2) * 0.7f;
                    Ball(c, OnSide(c, s, zn, yy, 0.05f), new Vector3(0.25f, 0.6f, 0.9f) * c.k, c.white, "Dapple");
                }
        }

        static void Tortoise(Ctx c)
        {
            // A domed shell of plates over the waist, a head on a neck at the bow and four paddling flippers.
            float midY = c.Deck(0f);
            var shell = new Vector3(0f, midY + 0.4f, c.Z(-0.05f));
            Ball(c, shell, new Vector3(c.b.beam * 1.05f, 7f * c.k, c.b.length * 0.62f), c.hull, "Shell");
            for (int ring = 0; ring < 3; ring++)
                for (int i = 0; i < 6 - ring; i++)
                {
                    float a = (i + ring * 0.5f) / (6f - ring) * Mathf.PI * 2f;
                    float rr = 0.32f - ring * 0.1f;
                    var p = new Vector3(Mathf.Cos(a) * rr * c.b.beam, 0f, Mathf.Sin(a) * rr * c.b.length * 0.62f);
                    float f = Mathf.Clamp01(1f - (p.x * p.x / (0.25f * c.b.beam * c.b.beam * 1.1f) + p.z * p.z / (0.25f * c.b.length * c.b.length * 0.38f)));
                    p.y = Mathf.Sqrt(f) * 3.5f * c.k + 0.1f;
                    var plate = Prim(c, PrimitiveType.Cylinder, shell + p, Quaternion.FromToRotation(Vector3.up, new Vector3(p.x * 0.15f, 1f, p.z * 0.06f)),
                        new Vector3(2.8f, 0.12f, 2.8f) * c.k * (1f - ring * 0.18f), c.trim, "Scute");
                }
            var neck = Bez(new Vector3(0f, c.Rail(1f) - 1f, c.BowZ - 0.5f), new Vector3(0f, c.Rail(1f) + 0.5f, c.BowZ + 1.5f * c.k),
                new Vector3(0f, c.Rail(1f) + 1.5f * c.k, c.BowZ + 2.5f * c.k), new Vector3(0f, c.Rail(1f) + 2.2f * c.k, c.BowZ + 3.2f * c.k));
            Tube(c, neck, 0.9f * c.k, 0.75f * c.k, c.trim, "Neck");
            var head = neck[neck.Length - 1];
            Ball(c, head + new Vector3(0f, 0.2f, 0.5f) * c.k, new Vector3(1.9f, 1.6f, 2.6f) * c.k, c.trim, "Head");
            Eyes(c, head + new Vector3(0f, 0.6f, 1f) * c.k, 0.75f * c.k, 0.28f * c.k, new Color(0.9f, 0.85f, 0.4f));
            foreach (float s in new[] { -1f, 1f })
                foreach (float zn in new[] { 0.55f, -0.65f })
                {
                    var at = OnSide(c, s, zn, 0.3f, 0f);
                    var piv = Pivot(c, "Flipper", at, Quaternion.Euler(0f, s * (zn > 0f ? -20f : -40f), 0f));
                    float len = (zn > 0f ? 6.5f : 4f) * c.k;
                    Plate(c, Vector3.zero, new Vector3(s, -0.25f, zn > 0f ? -0.2f : -0.6f), Vector3.forward, Leaf(len, len * 0.45f), 0.3f, c.trim, "Flipper", piv);
                    c.anim.Add(piv, Vector3.forward, 14f, 1.4f, zn > 0f ? 0f : Mathf.PI);
                }
        }

        static void Cat(Ctx c)
        {
            // Pointed ears on the forecastle, whiskers, green eyes and a curling tail.
            foreach (float s in new[] { -1f, 1f })
            {
                var ear = new Vector3(s * 1.4f * c.k, c.ForeTop, c.Z(0.7f));
                Plate(c, ear, new Vector3(1f, 0f, 0.25f * s).normalized, Vector3.up, Tri(2.6f * c.k, 3.2f * c.k, s * 0.4f * c.k), 0.25f, c.hull, "Ear");
                Plate(c, ear + new Vector3(0f, 0.25f, 0.18f) * c.k, new Vector3(1f, 0f, 0.25f * s).normalized, Vector3.up, Tri(1.4f * c.k, 2f * c.k, s * 0.3f * c.k), 0.1f, c.trim, "Inner Ear");
                var cheek = new Vector3(s * 1.2f * c.k, c.Rail(1f) - 1.1f * c.k, c.BowZ - 0.6f);
                for (int i = -1; i <= 1; i++)
                    Tube(c, new[] { cheek, cheek + new Vector3(s * 4.5f, 0.6f * i + 0.3f, 1.2f) * c.k }, 0.06f * c.k, 0.02f * c.k, c.white, "Whisker");
                Ball(c, new Vector3(s * 1.15f * c.k, c.Rail(1f) - 0.4f * c.k, c.BowZ - 1.3f * c.k), new Vector3(0.9f, 0.6f, 0.5f) * c.k, c.Glow(new Color(0.4f, 1f, 0.3f)), "Eye");
            }
            Ball(c, new Vector3(0f, c.Rail(1f) - 1.2f * c.k, c.BowZ - 0.2f), new Vector3(0.7f, 0.5f, 0.5f) * c.k, c.Lit(new Color(0.95f, 0.5f, 0.6f)), "Nose");
            var tail = Pivot(c, "Tail", new Vector3(0f, c.SternTop - 0.3f, c.SternZ + 0.3f), Quaternion.identity);
            var pts = Bez(Vector3.zero, new Vector3(0f, 2f, -3f) * c.k, new Vector3(0f, 7f, -3f) * c.k, new Vector3(0f, 7.5f, 0.5f) * c.k, 14);
            Tube(c, pts, 0.42f * c.k, 0.3f * c.k, c.hull, "Tail", tail);
            c.anim.Add(tail, Vector3.forward, 14f, 1.6f, 0f);
        }

        static void Crane(Ctx c)
        {
            // A long S-curved neck with a dagger beak and red crown; white feathers along the sides.
            var a = new Vector3(0f, c.Rail(1f) - 0.6f, c.BowZ - 0.6f);
            var neckPiv = Pivot(c, "Neck", a, Quaternion.identity);
            var pts = Bez(Vector3.zero, new Vector3(0f, 3.5f, 3.5f) * c.k, new Vector3(0f, 4f, -1f) * c.k, new Vector3(0f, 8f, 1.5f) * c.k, 16);
            Tube(c, pts, 0.75f * c.k, 0.45f * c.k, c.white, "Neck", neckPiv);
            var head = pts[pts.Length - 1];
            Ball(c, head, new Vector3(1.2f, 1.1f, 1.8f) * c.k, c.white, "Head", neckPiv);
            Ball(c, head + new Vector3(0f, 0.5f, -0.1f) * c.k, new Vector3(0.8f, 0.3f, 0.9f) * c.k, c.Lit(new Color(0.85f, 0.1f, 0.08f)), "Crown", neckPiv);
            Cone(c, head + new Vector3(0f, -0.05f, 0.7f) * c.k, head + new Vector3(0f, -0.4f, 4.5f) * c.k, 0.38f * c.k, c.Lit(new Color(0.25f, 0.22f, 0.18f)), "Beak", neckPiv);
            Eyes(c, head + new Vector3(0f, 0.15f, 0.4f) * c.k, 0.5f * c.k, 0.16f * c.k, new Color(1f, 0.85f, 0.3f), neckPiv);
            c.anim.Add(neckPiv, Vector3.right, 4f, 0.9f, 0f);
            float y = c.Rail(0f) - 0.3f;
            foreach (float s in new[] { -1f, 1f })
                for (int i = 0; i < 6; i++)
                {
                    float zn = Mathf.Lerp(0.5f, -0.45f, i / 5f);
                    var o = OnSide(c, s, zn, y - (i % 2) * 0.3f, 0.2f);
                    Plate(c, o, new Vector3(s * 0.12f, -0.2f, -1f), new Vector3(s * 0.05f, -1f, 0f), Leaf(6f * c.k, 1.4f * c.k), 0.1f, i == 5 ? c.black : c.white, "Feather");
                }
        }

        static void Leopard(Ctx c)
        {
            // Dark rosettes all over the hull, amber eyes, fangs and a long tail.
            foreach (float s in new[] { -1f, 1f })
            {
                for (int i = 0; i < 10; i++)
                {
                    float zn = Mathf.Lerp(0.75f, -0.85f, i / 9f);
                    for (int r = 0; r < 2; r++)
                    {
                        float y = c.Rail(zn) - 0.8f - r * 1.2f - (i % 2) * 0.5f;
                        var p = OnSide(c, s, zn + r * 0.05f, y, 0.04f);
                        Ball(c, p, new Vector3(0.18f, 0.8f, 1f) * c.k, c.black, "Rosette");
                    }
                }
                Ball(c, new Vector3(s * 1.2f * c.k, c.Rail(1f) - 0.6f * c.k, c.BowZ - 1.3f * c.k), new Vector3(0.9f, 0.55f, 0.5f) * c.k, c.Glow(new Color(1f, 0.65f, 0.1f)), "Eye");
                var f = new Vector3(s * 0.6f * c.k, c.Rail(1f) - 1.6f * c.k, c.BowZ - 0.1f);
                Horn(c, f, f + new Vector3(0f, -0.8f, 0.4f) * c.k, f + new Vector3(0f, -2.2f, 0.2f) * c.k, 0.3f * c.k, c.bone, "Fang");
            }
            var tail = Pivot(c, "Tail", new Vector3(0f, c.SternTop - 0.4f, c.SternZ + 0.3f), Quaternion.identity);
            var pts = Bez(Vector3.zero, new Vector3(0f, -2f, -4f) * c.k, new Vector3(0f, 1f, -8f) * c.k, new Vector3(0f, 4f, -9f) * c.k, 14);
            Tube(c, pts, 0.45f * c.k, 0.32f * c.k, c.hull, "Tail", tail);
            for (int i = 4; i < pts.Length; i += 3) Ball(c, pts[i], Vector3.one * 0.95f * c.k, c.black, "Tail Ring", tail);
            c.anim.Add(tail, Vector3.up, 20f, 0.9f, 0f);
        }

        static void Spider(Ctx c)
        {
            // Eight jointed legs straddling the hull, a bulbous abdomen, a cluster of red eyes and fangs.
            foreach (float s in new[] { -1f, 1f })
                for (int i = 0; i < 4; i++)
                {
                    float zn = Mathf.Lerp(0.55f, -0.45f, i / 3f);
                    var root = OnSide(c, s, zn, c.Rail(zn) - 0.3f, -0.3f);
                    var piv = Pivot(c, "Leg", root, Quaternion.identity);
                    float spread = (i - 1.5f) * 2.2f * c.k;
                    var pts = new[]
                    {
                        Vector3.zero, new Vector3(s * 3f, 5f, spread * 0.4f) * 1f * c.k, new Vector3(s * 7.5f, 3f, spread) * c.k,
                        new Vector3(s * 9.5f, -root.y - 1.5f, spread * 1.2f),
                    };
                    var smooth = new List<Vector3>();
                    smooth.AddRange(Bez(pts[0], pts[1], pts[1], pts[2], 6));
                    smooth.AddRange(Bez(pts[2], pts[2] + new Vector3(s * 1f, 0f, 0f) * c.k, pts[3] + Vector3.up * 2f, pts[3], 6));
                    Tube(c, smooth, f => Mathf.Lerp(0.5f, 0.12f, f) * c.k, c.hull, "Leg", piv);
                    c.anim.Add(piv, Vector3.up, 6f, 2.2f, i * 1.3f + (s > 0f ? 0f : Mathf.PI));
                }
            var ab = new Vector3(0f, c.SternTop + 1.2f * c.k, c.SternZ - 1.5f * c.k);
            Ball(c, ab, new Vector3(7f, 6f, 8f) * c.k, c.hull, "Abdomen");
            Plate(c, ab + new Vector3(0f, 0f, -4.05f) * c.k, Vector3.right, Vector3.up,
                new[] { new Vector2(-1f, 1.6f), new Vector2(1f, 1.6f), new Vector2(0f, 0f), new Vector2(1f, -1.6f), new Vector2(-1f, -1.6f), new Vector2(0f, 0f) },
                0.1f, c.trim, "Hourglass");
            var eyeMat = c.Glow(new Color(1f, 0.1f, 0.1f), 3f);
            var face = new Vector3(0f, c.Rail(1f) - 0.4f * c.k, c.BowZ - 0.8f * c.k);
            for (int i = 0; i < 8; i++)
            {
                float x = (i % 4 - 1.5f) * 0.55f * c.k, y = (i < 4 ? 0.5f : 0f) * c.k;
                Ball(c, face + new Vector3(x, y, 0.4f - Mathf.Abs(x) * 0.3f), Vector3.one * (i % 4 == 1 || i % 4 == 2 ? 0.55f : 0.35f) * c.k, eyeMat, "Eye");
            }
            foreach (float s in new[] { -1f, 1f })
            {
                var f = face + new Vector3(s * 0.7f, -1.4f, 0.3f) * c.k;
                Horn(c, f, f + new Vector3(0f, -1f, 1.2f) * c.k, f + new Vector3(-s * 0.4f, -2.6f, 0.6f) * c.k, 0.35f * c.k, c.black, "Fang");
            }
        }

        static void Elephant(Ctx c)
        {
            // A war elephant: an iron face plate with a horn spike and crest spikes, a scowling brow over red eyes,
            // great iron-capped tusks, a banded swinging trunk and torn, flapping ears.
            float k = c.k;
            var h = new Vector3(0f, c.Rail(1f) - 0.8f * k, c.BowZ - 1f * k);
            var red = c.Glow(new Color(1f, 0.15f, 0.05f), 3f);
            var earIn = c.Lit(Color.Lerp(c.hull.color, new Color(0.45f, 0.2f, 0.2f), 0.55f));
            Blob(c, h, new Vector3(4.4f, 4f, 3.8f) * k, c.hull, 2.3f, 0.9f, 0.95f, "Head");
            // Armour: a riveted face plate down the forehead, a horn spike and a crest of spikes.
            Blob(c, h + new Vector3(0f, 0.55f, 1.65f) * k, new Vector3(1.5f, 2.6f, 0.9f) * k, c.iron, 3f, 1f, 1f, "Face Plate", rot: Quaternion.Euler(-14f, 0f, 0f));
            for (int i = 0; i < 3; i++)
                Ball(c, h + new Vector3(0f, -0.2f + i * 0.6f, 2.15f - i * 0.12f) * k, Vector3.one * 0.25f * k, c.trim, "Rivet");
            Cone(c, h + new Vector3(0f, 1.0f, 1.9f) * k, h + new Vector3(0f, 2.4f, 3.6f) * k, 0.45f * k, c.iron, "Plate Spike");
            for (int i = 0; i < 3; i++)
            {
                var cr = h + new Vector3(0f, 1.9f - i * 0.1f, 0.6f - i * 0.9f) * k;
                Cone(c, cr, cr + new Vector3(0f, 1.4f - i * 0.25f, -0.4f) * k, 0.35f * k, c.iron, "Crest Spike");
            }
            Blob(c, h + new Vector3(0f, 1.5f, -0.3f) * k, new Vector3(3.6f, 1.3f, 3f) * k, c.trim, 2.6f, 1f, 1f, "Head Cloth");
            var trunk = Pivot(c, "Trunk", h + new Vector3(0f, -0.4f, 1.4f) * k, Quaternion.identity);
            var pts = Bez(Vector3.zero, new Vector3(0f, -2.5f, 2f) * k, new Vector3(0f, -4.5f, 3.5f) * k, new Vector3(0f, -3f, 5.5f) * k, 14);
            Tube(c, pts, 0.85f * k, 0.42f * k, c.hull, "Trunk", trunk);
            foreach (int i in new[] { 3, 7, 11 })
            {
                var d = (pts[i + 1] - pts[i - 1]).normalized * 0.22f * k;
                float rr = Mathf.Lerp(0.85f, 0.42f, i / 14f) * k + 0.1f * k;
                Tube(c, new[] { pts[i] - d, pts[i] + d }, rr, rr, c.iron, "Trunk Band", trunk);
            }
            c.anim.Add(trunk, Vector3.right, 12f, 0.8f, 0f);
            foreach (float s in new[] { -1f, 1f })
            {
                // Tusks: long and thick, sweeping up, with iron bands and spiked iron caps.
                var tb = h + new Vector3(s * 1.2f, -1.1f, 1.2f) * k;
                var bend = tb + new Vector3(s * 1.1f, -2.4f, 3.6f) * k;
                var tip = tb + new Vector3(s * 0.7f, 1.4f, 7.2f) * k;
                Horn(c, tb, bend, tip, 0.62f * k, c.bone, "Tusk");
                var tp = Bez(tb, Vector3.Lerp(tb, bend, 0.7f), Vector3.Lerp(bend, tip, 0.3f), tip, 8);
                var td = (tp[5] - tp[3]).normalized * 0.2f * k;
                Tube(c, new[] { tp[4] - td, tp[4] + td }, 0.4f * k, 0.4f * k, c.iron, "Tusk Band");
                var capDir = (tip - tp[6]).normalized;
                Cone(c, tp[6], tip + capDir * 1.3f * k, 0.3f * k, c.iron, "Tusk Cap");
                // Ears: torn at the edge, dark inside.
                var ear = Pivot(c, "Ear", h + new Vector3(s * 1.8f, 0.5f, -0.4f) * k, Quaternion.Euler(0f, s * 40f, 0f));
                var outline = Ellipse(1.85f * k, 2.4f * k, 18);
                for (int i = 0; i < outline.Length; i++) if (i % 4 == 2 || i == 7) outline[i] *= 0.72f;
                Plate(c, new Vector3(s * 2f * k, 0f, 0f), Vector3.right * s, Vector3.up, outline, 0.25f, c.hull, "Ear", ear);
                Plate(c, new Vector3(s * 2f * k, 0f, 0.18f * k), Vector3.right * s, Vector3.up, Ellipse(1.3f * k, 1.8f * k), 0.1f, earIn, "Inner Ear", ear);
                c.anim.Add(ear, Vector3.up, 12f * s, 1.3f, 0f);
                // The scowl and the eyes.
                Blob(c, h + new Vector3(s * 1.4f, 1.0f, 1.35f) * k, new Vector3(1.5f, 0.5f, 0.9f) * k, c.hull, 2.3f, 1f, 1f, "Brow", rot: Quaternion.Euler(0f, s * -20f, s * 25f));
                Ball(c, h + new Vector3(s * 1.5f, 0.6f, 1.45f) * k, new Vector3(0.55f, 0.3f, 0.3f) * k, c.black, "Eye Socket", rot: Quaternion.Euler(0f, s * -20f, s * 20f));
                Ball(c, h + new Vector3(s * 1.55f, 0.62f, 1.52f) * k, new Vector3(0.38f, 0.2f, 0.22f) * k, red, "Eye", rot: Quaternion.Euler(0f, s * -20f, s * 20f));
            }
        }

        static void Giraffe(Ctx c)
        {
            // A tall spotted neck over the bow with ossicones, and patches on the hull.
            var piv = Pivot(c, "Neck", new Vector3(0f, c.ForeTop, c.Z(0.72f)), Quaternion.identity);
            float tall = c.b.mastHeight * 0.55f;
            var pts = Bez(Vector3.zero, new Vector3(0f, tall * 0.4f, 1.5f * c.k), new Vector3(0f, tall * 0.8f, 3f * c.k), new Vector3(0f, tall, 4.5f * c.k), 14);
            Tube(c, pts, 1.1f * c.k, 0.65f * c.k, c.trim, "Neck", piv);
            // Patchwork spots all round the neck: flattened lumps half sunk into its surface, each ring turned
            // a little from the last so they tile like a real giraffe's coat.
            for (int i = 1; i < pts.Length - 1; i++)
            {
                Vector3 tan = (pts[i + 1] - pts[i - 1]).normalized;
                Vector3 side = Vector3.Cross(tan, Vector3.right).normalized;   // points forward-ish, off the neck
                float rad = Mathf.Lerp(1.1f, 0.65f, i / (float)(pts.Length - 1)) * c.k;
                for (int j = 0; j < 5; j++)
                {
                    float a = (j / 5f + (i % 2) * 0.1f + i * 0.037f) * 360f;
                    Vector3 n = Quaternion.AngleAxis(a, tan) * side;
                    float sz = rad * (0.95f + 0.25f * Mathf.Sin(i * 2.3f + j * 1.7f));
                    Blob(c, pts[i] + n * rad * 0.93f, new Vector3(sz * 1.0f, sz * 1.2f, 0.22f * c.k), c.hull, 3.2f, 1f, 1f, "Spot", piv,
                        Quaternion.LookRotation(n, tan) * Quaternion.Euler(0f, 0f, (i * 31 + j * 47) % 60 - 30f));
                }
            }
            var head = pts[pts.Length - 1] + new Vector3(0f, 0.4f, 1.2f) * c.k;
            Ball(c, head, new Vector3(1.6f, 1.5f, 3f) * c.k, c.trim, "Head", piv);
            foreach (float s in new[] { -1f, 1f })
            {
                var o = head + new Vector3(s * 0.45f, 0.6f, -0.8f) * c.k;
                Tube(c, new[] { o, o + new Vector3(s * 0.2f, 1.4f, -0.2f) * c.k }, 0.18f * c.k, 0.16f * c.k, c.trim, "Ossicone", piv);
                Ball(c, o + new Vector3(s * 0.2f, 1.5f, -0.2f) * c.k, Vector3.one * 0.45f * c.k, c.hull, "Knob", piv);
                Ball(c, head + new Vector3(s * 0.75f, 0.3f, 0.2f) * c.k, Vector3.one * 0.35f * c.k, c.black, "Eye", piv);
            }
            Ball(c, head + new Vector3(0f, 0.75f, -0.3f) * c.k, new Vector3(0.9f, 0.5f, 0.9f) * c.k, c.hull, "Spot", piv);
            c.anim.Add(piv, Vector3.right, 3f, 0.7f, 0f);
            Combine(piv);   // the neck moves as one piece: merge it like the statics
            foreach (float s in new[] { -1f, 1f })
                for (int i = 0; i < 8; i++)
                {
                    float zn = Mathf.Lerp(0.7f, -0.8f, i / 7f);
                    Ball(c, OnSide(c, s, zn, c.Rail(zn) - 1.2f - (i % 2) * 0.9f, 0.04f), new Vector3(0.18f, 1.2f, 1.7f) * c.k, c.hull, "Patch");
                }
        }

        static void Scorpion(Ctx c)
        {
            // Pincers on long arms at the bow, armoured bands, short legs and a segmented tail arching over
            // the stern with a stinger at its tip, which is where the mortar fires from.
            float k = c.k;
            foreach (float s in new[] { -1f, 1f })
            {
                var sh = OnSide(c, s, 0.82f, c.Rail(0.82f) - 0.8f, -0.2f);
                var elbow = sh + new Vector3(s * 3f, 0.6f, 3f) * k;
                var wrist = elbow + new Vector3(-s * 0.8f, 0.4f, 4f) * k;
                Tube(c, new[] { sh, elbow }, 0.8f * k, 0.65f * k, c.hull, "Arm");
                Tube(c, new[] { elbow, wrist }, 0.65f * k, 0.6f * k, c.hull, "Forearm");
                Ball(c, elbow, Vector3.one * 1.4f * k, c.trim, "Elbow");
                var hand = Pivot(c, "Pincer", wrist, Quaternion.identity);
                Ball(c, new Vector3(0f, 0f, 1.2f) * k, new Vector3(1.8f, 1.5f, 3.2f) * k, c.hull, "Hand", hand);
                Horn(c, new Vector3(s * 0.4f, 0f, 2.5f) * k, new Vector3(s * 0.8f, 0f, 4f) * k, new Vector3(0f, 0f, 5.2f) * k, 0.5f * k, c.trim, "Fixed Finger", hand);
                var finger = Pivot(c, "Finger", new Vector3(-s * 0.5f, 0f, 2.4f) * k, Quaternion.identity, hand);
                Horn(c, Vector3.zero, new Vector3(-s * 0.6f, 0f, 1.5f) * k, new Vector3(s * 0.3f, 0f, 2.8f) * k, 0.45f * k, c.trim, "Finger", finger);
                c.anim.Add(finger, Vector3.up, 16f * s, 2.4f, 0f);
                c.anim.Add(hand, Vector3.right, 5f, 0.8f, s);
                c.feat.claws.Add(finger);
                for (int i = 0; i < 3; i++)
                {
                    float zn = Mathf.Lerp(0.35f, -0.35f, i / 2f);
                    var root = OnSide(c, s, zn, c.Rail(zn) - 0.5f, -0.1f);
                    Tube(c, Bez(root, root + new Vector3(s * 2.5f, 2f, 0f) * k, root + new Vector3(s * 4.5f, 1f, 0f) * k, new Vector3(s * (c.b.beam * 0.5f + 5f * k), -0.5f, root.z), 8),
                        f => Mathf.Lerp(0.45f, 0.15f, f) * k, c.hull, "Leg");
                }
            }
            for (int i = 0; i < 5; i++)
            {
                float zn = Mathf.Lerp(0.6f, -0.7f, i / 4f);
                float w = c.Side(zn, c.Rail(zn) - 0.6f) * 2f + 0.5f;
                Prim(c, PrimitiveType.Cube, new Vector3(0f, c.Rail(zn) - 0.9f, c.Z(zn)), Quaternion.identity, new Vector3(w, 0.5f, 0.9f) * 1f, c.trim, "Band");
            }
            // The tail: a chain of segments from the stern, up and over, ending in a stinger.
            var t0 = new Vector3(0f, c.SternTop - 0.5f, c.SternZ + 0.4f);
            float up = c.b.mastHeight * 0.5f;
            var path = Bez(t0, t0 + new Vector3(0f, up * 0.35f, -6f * k), t0 + new Vector3(0f, up * 1.15f, -3f * k), t0 + new Vector3(0f, up * 0.95f, 5f * k), 9);
            var tail = Pivot(c, "Tail", t0, Quaternion.identity);
            for (int i = 0; i < path.Length; i++)
            {
                float sz = Mathf.Lerp(2.2f, 1.3f, i / (float)(path.Length - 1)) * k;
                Ball(c, path[i] - t0, new Vector3(sz * 1.1f, sz, sz * 1.25f), i % 2 == 0 ? c.hull : c.trim, "Tail Segment", tail);
            }
            var bulb = path[path.Length - 1] - t0 + new Vector3(0f, -0.5f, 1.4f) * k;
            Ball(c, bulb, new Vector3(2f, 2f, 2.6f) * k, c.trim, "Venom Bulb", tail);
            var stingTip = bulb + new Vector3(0f, -2.8f, 2.4f) * k;
            Horn(c, bulb + new Vector3(0f, -0.3f, 1f) * k, bulb + new Vector3(0f, -0.2f, 2.6f) * k, stingTip, 0.55f * k, c.black, "Stinger", tail);
            Ball(c, stingTip, Vector3.one * 0.35f * k, c.Glow(new Color(0.6f, 1f, 0.2f), 3f), "Venom", tail);
            c.anim.Add(tail, Vector3.right, 4f, 1.1f, 0f);
            c.feat.tailTip = new GameObject("Stinger Tip").transform;
            c.feat.tailTip.SetParent(tail, false);
            c.feat.tailTip.localPosition = stingTip;
            // The mortar fires from the stinger (its muzzle is a ship mount, not part of the moving tail).
            c.b.MoveMortar(c.root.localPosition + t0 + stingTip, Quaternion.Euler(-60f, 0f, 0f));
        }

        static void Peacock(Ctx c)
        {
            // A towering fan of eyed feathers over the stern, a crest and a slender blue neck at the bow.
            float k = c.k;
            var teal = c.Lit(new Color(0.1f, 0.55f, 0.5f), 0.4f);
            var green = c.Lit(new Color(0.15f, 0.45f, 0.2f), 0.4f);
            var gold = c.Lit(new Color(0.95f, 0.75f, 0.2f), 0.5f);
            var blue = c.Lit(new Color(0.05f, 0.15f, 0.55f), 0.5f);
            var fan = Pivot(c, "Fan", new Vector3(0f, c.SternTop - 0.2f, c.SternZ + 1f), Quaternion.Euler(-12f, 0f, 0f));
            int n = 15;
            float len = c.b.mastHeight * 0.6f;
            for (int i = 0; i < n; i++)
            {
                float a = Mathf.Lerp(-80f, 80f, i / (float)(n - 1));
                var dir = Quaternion.Euler(0f, 0f, a) * Vector3.up;
                var side = Vector3.Cross(dir, Vector3.back).normalized;
                var piv = Pivot(c, "Feather", Vector3.zero, Quaternion.identity, fan);
                Tube(c, new[] { Vector3.zero, dir * len }, 0.12f * k, 0.05f * k, c.trim, "Quill", piv);
                Plate(c, dir * len * 0.45f, dir, side, Leaf(len * 0.6f, 3.2f * k), 0.08f, i % 2 == 0 ? teal : green, "Vane", piv);
                var eye = dir * len * 0.9f + Vector3.back * 0.12f;
                Plate(c, eye, dir, side, Ellipse(1.5f * k, 1.2f * k), 0.1f, gold, "Eye Ring", piv);
                Plate(c, eye + Vector3.back * 0.1f, dir, side, Ellipse(0.9f * k, 0.7f * k), 0.1f, blue, "Eye", piv);
                c.anim.Add(piv, Vector3.forward, 2.5f, 1.6f, i * 0.4f);
            }
            c.feat.fan = fan;
            // Neck, head, crest.
            var a0 = new Vector3(0f, c.Rail(1f) - 0.6f, c.BowZ - 0.6f);
            var neck = Bez(a0, a0 + new Vector3(0f, 2.5f, 2f) * k, a0 + new Vector3(0f, 3.5f, 0.5f) * k, a0 + new Vector3(0f, 6f, 1.5f) * k, 12);
            Tube(c, neck, 0.7f * k, 0.45f * k, blue, "Neck");
            var head = neck[neck.Length - 1];
            Ball(c, head, new Vector3(1.2f, 1.1f, 1.6f) * k, blue, "Head");
            Cone(c, head + new Vector3(0f, -0.1f, 0.7f) * k, head + new Vector3(0f, -0.3f, 1.9f) * k, 0.3f * k, c.bone, "Beak");
            Eyes(c, head + new Vector3(0f, 0.2f, 0.3f) * k, 0.5f * k, 0.14f * k, new Color(1f, 1f, 1f));
            for (int i = 0; i < 5; i++)
            {
                var tip = head + new Vector3((i - 2) * 0.35f * k, 2.2f * k, -0.3f * k - Mathf.Abs(i - 2) * 0.2f * k);
                Tube(c, new[] { head + Vector3.up * 0.4f * k, tip }, 0.06f * k, 0.04f * k, c.trim, "Crest");
                Ball(c, tip, Vector3.one * 0.45f * k, teal, "Crest Tip");
            }
            foreach (float s in new[] { -1f, 1f })
                for (int i = 0; i < 5; i++)
                {
                    float zn = Mathf.Lerp(0.55f, -0.4f, i / 4f);
                    Plate(c, OnSide(c, s, zn, c.Rail(zn) - 0.4f, 0.15f), new Vector3(s * 0.1f, -0.2f, -1f), new Vector3(s * 0.05f, -1f, 0f),
                        Leaf(4.5f * k, 1.3f * k), 0.08f, i % 2 == 0 ? teal : blue, "Wing Feather");
                }
        }

        static void Crab(Ctx c)
        {
            // Two big claws (the right one huge), walking legs that stride, eye stalks and a ridged shell.
            float k = c.k;
            foreach (float s in new[] { -1f, 1f })
            {
                float big = s > 0f ? 1.45f : 1f;
                var sh = OnSide(c, s, 0.85f, c.Rail(0.85f) - 1f, -0.4f);
                var elbow = sh + new Vector3(s * 3.5f, 1.2f, 2f) * k;
                var wrist = elbow + new Vector3(-s * 1.2f, 0.5f, 3.2f) * k;
                Tube(c, new[] { sh, elbow }, 0.75f * k * big, 0.7f * k * big, c.hull, "Arm");
                Tube(c, new[] { elbow, wrist }, 0.7f * k * big, 0.75f * k * big, c.hull, "Forearm");
                var hand = Pivot(c, "Claw", wrist, Quaternion.Euler(0f, -s * 15f, 0f));
                Ball(c, new Vector3(0f, 0.2f, 1.8f) * k * big, new Vector3(2.6f, 2.2f, 4.2f) * k * big, c.hull, "Palm", hand);
                for (int i = 0; i < 4; i++)
                    Cone(c, new Vector3((i - 1.5f) * 0.5f, 1.15f, 0.8f + i * 0.6f) * k * big, new Vector3((i - 1.5f) * 0.55f, 1.6f, 1f + i * 0.6f) * k * big, 0.2f * k, c.trim, "Knob", hand);
                Horn(c, new Vector3(s * 0.5f, -0.3f, 3.4f) * k * big, new Vector3(s * 0.9f, -0.4f, 5f) * k * big, new Vector3(0f, -0.2f, 6.2f) * k * big, 0.75f * k * big, c.hull, "Fixed Finger", hand);
                var finger = Pivot(c, "Finger", new Vector3(-s * 0.5f, 0.6f, 3.2f) * k * big, Quaternion.identity, hand);
                Horn(c, Vector3.zero, new Vector3(-s * 0.4f, 0.3f, 1.6f) * k * big, new Vector3(s * 0.4f, -0.3f, 3f) * k * big, 0.65f * k * big, c.trim, "Finger", finger);
                c.anim.Add(finger, Vector3.right, 14f, 2.2f + big, s);
                c.anim.Add(hand, Vector3.up, 6f * s, 0.9f, 0f);
                c.feat.claws.Add(finger);
                // Walking legs.
                for (int i = 0; i < 4; i++)
                {
                    float zn = Mathf.Lerp(0.45f, -0.6f, i / 3f);
                    var root = OnSide(c, s, zn, c.Rail(zn) - 0.7f, -0.2f);
                    var leg = Pivot(c, "Leg", root, Quaternion.identity);
                    var knee = new Vector3(s * 3f, 3f, (1.5f - i) * 0.6f) * k;
                    var foot = new Vector3(s * 6.5f * k, -root.y - 1.2f, (1.5f - i) * 1.2f * k);
                    var pts = new List<Vector3>();
                    pts.AddRange(Bez(Vector3.zero, knee * 0.4f + Vector3.up * k, knee - new Vector3(s, 0f, 0f) * k, knee, 5));
                    pts.AddRange(Bez(knee, knee + new Vector3(s * 1.5f, 0.5f, 0f) * k, foot + Vector3.up * 2.5f * k, foot, 6));
                    Tube(c, pts, f => Mathf.Lerp(0.55f, 0.12f, f) * k, c.hull, "Leg", leg);
                    for (int j = 2; j < pts.Count - 2; j += 3) Ball(c, pts[j], Vector3.one * 0.6f * k * (1f - j / 14f), c.trim, "Joint", leg);
                    c.anim.Add(leg, Vector3.right, 10f, 2.6f, i * 1.6f + (s > 0f ? 0f : 0.8f));
                }
                // Eye stalk.
                var st = new Vector3(s * 1f * k, c.ForeTop, c.Z(0.8f));
                Tube(c, new[] { st, st + new Vector3(s * 0.3f, 2.6f, 0.4f) * k }, 0.22f * k, 0.18f * k, c.trim, "Eye Stalk");
                Ball(c, st + new Vector3(s * 0.3f, 2.8f, 0.4f) * k, Vector3.one * 0.75f * k, c.black, "Eye");
                Ball(c, st + new Vector3(s * 0.45f, 2.9f, 0.7f) * k, Vector3.one * 0.25f * k, c.white, "Glint");
                // Shell ridge spikes along the rail.
                for (int i = 0; i < 7; i++)
                {
                    float zn = Mathf.Lerp(0.7f, -0.85f, i / 6f);
                    var at = OnSide(c, s, zn, c.Rail(zn) - 0.2f, 0.1f);
                    Cone(c, at, at + new Vector3(s * 1.2f, 0.6f, 0f) * k, 0.4f * k, c.trim, "Shell Spike");
                }
            }
        }

        static void Shark(Ctx c)
        {
            // A toothy mouth at the bow, gill slits, pectoral fins and a beating tail.
            float k = c.k;
            float my = 1f * k;
            foreach (float s in new[] { -1f, 1f })
            {
                // Mouth: a dark grin with rows of teeth along the bow.
                for (int i = 0; i < 9; i++)
                {
                    float zn = Mathf.Lerp(0.96f, 0.7f, i / 8f);
                    var at = OnSide(c, s, zn, my + i * 0.08f, 0.05f);
                    Ball(c, at, new Vector3(0.3f, 1.1f, 1.4f) * k, c.black, "Mouth");
                    Cone(c, at + new Vector3(s * 0.05f, 0.45f, 0f) * k, at + new Vector3(s * 0.15f, -0.25f, 0f) * k, 0.25f * k, c.white, "Tooth");
                    Cone(c, at + new Vector3(s * 0.05f, -0.45f, 0.35f) * k, at + new Vector3(s * 0.15f, 0.2f, 0.35f) * k, 0.2f * k, c.white, "Tooth");
                }
                Ball(c, OnSide(c, s, 0.86f, c.Rail(0.86f) - 1.1f, 0.05f), new Vector3(0.3f, 0.8f, 0.8f) * k, c.black, "Eye");
                for (int i = 0; i < 4; i++)
                {
                    float zn = 0.55f - i * 0.05f;
                    var g = OnSide(c, s, zn, c.Rail(zn) - 1.8f, 0.04f);
                    Prim(c, PrimitiveType.Cube, g, Quaternion.Euler(0f, 0f, s * 10f), new Vector3(0.12f, 2f, 0.25f) * k, c.black, "Gill");
                }
                var pf = OnSide(c, s, 0.35f, 0.5f * k, 0f);
                Plate(c, pf, new Vector3(s, -0.45f, -0.6f), new Vector3(0f, 0f, 1f), Tri(3.5f * k, 6f * k, -1.5f * k), 0.35f, c.hull, "Pectoral Fin");
            }
            var tail = Pivot(c, "Tail", new Vector3(0f, 0.8f * k, c.SternZ + 0.5f), Quaternion.identity);
            Tube(c, new[] { Vector3.zero, new Vector3(0f, 0.2f, -4f) * k }, 1.4f * k, 0.6f * k, c.hull, "Peduncle", tail);
            Plate(c, new Vector3(0f, 0.2f, -4f) * k, Vector3.back, Vector3.up, new[] { new Vector2(0f, 0f), new Vector2(3.5f, 7f), new Vector2(1.2f, 0.5f), new Vector2(3f, -3.5f) }.Scaled(k), 0.35f, c.hull, "Fluke", tail);
            c.anim.Add(tail, Vector3.up, 18f, 2f, 0f);
        }

        static void Dragon(Ctx c)
        {
            // A horned head on a rearing neck (it breathes fire), spines along the rails and a long spiked tail.
            float k = c.k;
            var a = new Vector3(0f, c.Rail(1f) - 0.8f, c.BowZ - 0.8f);
            var neckPiv = Pivot(c, "Neck", a, Quaternion.identity);
            var neck = Bez(Vector3.zero, new Vector3(0f, 3f, 2.5f) * k, new Vector3(0f, 6f, 1f) * k, new Vector3(0f, 7f, 4f) * k, 14);
            Tube(c, neck, 1.3f * k, 0.9f * k, c.hull, "Neck", neckPiv);
            for (int i = 1; i < neck.Length - 1; i += 2)
                Cone(c, neck[i] + Vector3.up * 0.8f * k + Vector3.back * 0.3f * k, neck[i] + new Vector3(0f, 2f, -1f) * k, 0.4f * k, c.trim, "Neck Spine", neckPiv);
            var head = neck[neck.Length - 1];
            Ball(c, head + new Vector3(0f, 0.3f, 1.4f) * k, new Vector3(2.4f, 1.9f, 4f) * k, c.hull, "Skull", neckPiv);
            Ball(c, head + new Vector3(0f, -0.9f, 1.8f) * k, new Vector3(1.9f, 0.8f, 3.4f) * k, c.trim, "Jaw", neckPiv, Quaternion.Euler(12f, 0f, 0f));
            foreach (float s in new[] { -1f, 1f })
            {
                Horn(c, head + new Vector3(s * 0.7f, 1f, 0.3f) * k, head + new Vector3(s * 1.4f, 2.2f, -1.5f) * k, head + new Vector3(s * 1.2f, 3f, -3.5f) * k, 0.45f * k, c.bone, "Horn", neckPiv);
                for (int i = 0; i < 4; i++)
                    Cone(c, head + new Vector3(s * 0.75f, -0.35f, 2.2f + i * 0.5f) * k, head + new Vector3(s * 0.75f, -0.95f, 2.2f + i * 0.5f) * k, 0.15f * k, c.bone, "Tooth", neckPiv);
            }
            Eyes(c, head + new Vector3(0f, 0.8f, 2f) * k, 0.95f * k, 0.3f * k, new Color(1f, 0.5f, 0.05f), neckPiv);
            c.anim.Add(neckPiv, Vector3.right, 5f, 0.7f, 0f);
            c.anim.Add(neckPiv, Vector3.up, 6f, 0.45f, 1f);
            var mouth = new GameObject("Mouth").transform;
            mouth.SetParent(neckPiv, false);
            mouth.localPosition = head + new Vector3(0f, -0.4f, 3.8f) * k;
            c.feat.mouth = mouth;
            foreach (float s in new[] { -1f, 1f })
                for (int i = 0; i < 10; i++)
                {
                    float zn = Mathf.Lerp(0.65f, -0.85f, i / 9f);
                    var at = OnSide(c, s, zn, c.Rail(zn), -0.3f);
                    Plate(c, at, Vector3.forward, new Vector3(s * 0.3f, 1f, 0f), Tri(1.2f * k, 1.6f * k, -0.4f * k), 0.15f, c.trim, "Spine");
                }
            var tail = Pivot(c, "Tail", new Vector3(0f, c.SternTop - 0.6f, c.SternZ + 0.4f), Quaternion.identity);
            var pts = Bez(Vector3.zero, new Vector3(0f, -1f, -5f) * k, new Vector3(0f, -3.5f, -9f) * k, new Vector3(0f, -2f, -14f) * k, 16);
            Tube(c, pts, 1f * k, 0.2f * k, c.hull, "Tail", tail);
            for (int i = 2; i < pts.Length - 1; i += 2) Cone(c, pts[i] + Vector3.up * 0.5f * k, pts[i] + new Vector3(0f, 1.6f, -0.6f) * k * (1f - i / 20f), 0.3f * k, c.trim, "Tail Spine", tail);
            Plate(c, pts[pts.Length - 1], Vector3.right, Vector3.back, new[] { new Vector2(-1.6f, 0f), new Vector2(0f, 2.8f), new Vector2(1.6f, 0f), new Vector2(0f, -0.6f) }.Scaled(k), 0.2f, c.trim, "Tail Spade", tail);
            c.anim.Add(tail, Vector3.up, 14f, 1f, 0f);
        }

        static void Penguin(Ctx c)
        {
            // White belly, orange beak, flapping flippers and orange feet at the stern.
            float k = c.k;
            var orange = c.Lit(new Color(0.98f, 0.55f, 0.1f), 0.3f);
            foreach (float s in new[] { -1f, 1f })
            {
                for (int i = 0; i < 6; i++)
                {
                    float zn = Mathf.Lerp(0.85f, -0.75f, i / 5f);
                    Ball(c, OnSide(c, s, zn, 0.9f * k, -0.2f), new Vector3(0.6f, 2.6f, c.b.length * 0.22f), c.white, "Belly");
                }
                Ball(c, OnSide(c, s, 0.86f, c.Rail(0.86f) - 0.9f, 0.05f), new Vector3(0.3f, 1.3f, 1.3f) * k, c.white, "Eye Patch");
                Ball(c, OnSide(c, s, 0.87f, c.Rail(0.87f) - 0.9f, 0.2f), new Vector3(0.3f, 0.6f, 0.6f) * k, c.black, "Eye");
                var fl = Pivot(c, "Flipper", OnSide(c, s, 0.15f, c.Rail(0.15f) - 0.8f, 0f), Quaternion.identity);
                Plate(c, Vector3.zero, new Vector3(s * 0.5f, -1f, -0.3f), Vector3.forward, Leaf(5f * k, 1.8f * k), 0.3f, c.hull, "Flipper", fl);
                c.anim.Add(fl, Vector3.forward, 22f * s, 3f, 0f);
                var foot = new Vector3(s * 1.4f * k, 0.1f, c.SternZ - 1.2f * k);
                Plate(c, foot, Vector3.right, Vector3.back, new[] { new Vector2(-1f, 0f), new Vector2(-1.2f, 2f), new Vector2(0f, 1.5f), new Vector2(1.2f, 2f), new Vector2(1f, 0f) }.Scaled(k), 0.2f, orange, "Foot");
            }
            Cone(c, new Vector3(0f, c.Rail(1f) - 1f * k, c.BowZ - 0.4f), new Vector3(0f, c.Rail(1f) - 1.4f * k, c.BowZ + 3.2f * k), 0.75f * k, orange, "Beak");
        }

        static void Whale(Ctx c)
        {
            // A whale's head on the bow: a broad blunt block with a flat top, a pale lower jaw with throat grooves,
            // a mouth line curving up to a small eye, barnacles on the snout, a blowhole and great flukes.
            float k = c.k;
            float W = c.b.beam;
            var belly = c.Lit(Color.Lerp(c.hull.color, new Color(0.92f, 0.9f, 0.85f), 0.65f), 0.3f);
            float top = c.Rail(1f) + 0.9f * k, mouthY = 1.0f * k;
            float L = 11f * k, cz = c.BowZ - 1.2f * k;
            float H = top - mouthY + 0.7f * k;
            const float HP = 3.2f, HTX = 0.86f;
            Blob(c, new Vector3(0f, (top + mouthY - 0.7f * k) * 0.5f, cz), new Vector3(W * 0.95f, H, L), c.hull, HP, HTX, 0.94f, "Head");
            // Lower jaw: narrower, pale, tucked under the head.
            float jH = 2.2f * k, jy = mouthY - jH * 0.4f;
            Blob(c, new Vector3(0f, jy, cz - 0.4f * k), new Vector3(W * 0.82f, jH, L * 0.94f), belly, 2.8f, 0.8f, 0.9f, "Lower Jaw");
            // Half the width of a blob (width w, length l, centred at z0) at height fraction v of its half-height.
            float BlobHalf(float w, float l, float z0, float p, float tx, float z, float v)
            {
                float uu = Mathf.Clamp((z - z0) / (l * 0.5f), -1f, 1f);
                float rest = 1f - Mathf.Pow(Mathf.Abs(uu), p) - Mathf.Pow(Mathf.Abs(v), p);
                return w * 0.5f * Mathf.Pow(Mathf.Max(0f, rest), 1f / p) * Mathf.Lerp(1f, tx, (uu + 1f) * 0.5f);
            }
            // The mouth line: round the front and back along each side, curling up at the corner.
            float hv = (mouthY - (top + mouthY - 0.7f * k) * 0.5f) / (H * 0.5f);   // the mouth's height in head terms
            var mouth = new List<Vector3>();
            for (int i = 0; i <= 24; i++)
            {
                float th = Mathf.Lerp(-1f, 1f, i / 24f) * Mathf.PI * 0.62f;
                float sx = Mathf.Sin(th), cx = Mathf.Cos(th);
                float z = cz + Mathf.Sign(cx) * Mathf.Pow(Mathf.Abs(cx), 2f / HP) * L * 0.5f * 0.98f;
                float x = Mathf.Sign(sx) * BlobHalf(W * 0.95f, L, cz, HP, HTX, z, hv);
                mouth.Add(new Vector3(x * 1.01f, mouthY, z));
            }
            Tube(c, mouth, 0.1f * k, 0.1f * k, c.black, "Mouth Line");
            foreach (float s in new[] { -1f, 1f })
            {
                var end = mouth[s < 0f ? 0 : mouth.Count - 1];
                float back = cz - L * 0.3f;
                var corner = new Vector3(s * BlobHalf(W * 0.95f, L, cz, HP, HTX, back, hv) * 1.01f, mouthY + 0.5f * k, back);
                Tube(c, Bez(end, end + new Vector3(0f, 0f, -1.5f * k), corner + new Vector3(0f, -0.4f * k, 1f * k), corner, 8), 0.1f * k, 0.05f * k, c.black, "Mouth Corner");
                // A small eye just above the corner of the mouth.
                float ez = back + 0.2f * k, ey = mouthY + 0.85f * k;
                float ev = (ey - (top + mouthY - 0.7f * k) * 0.5f) / (H * 0.5f);
                var eye = new Vector3(s * BlobHalf(W * 0.95f, L, cz, HP, HTX, ez, ev), ey, ez);
                Ball(c, eye, new Vector3(0.4f, 0.6f, 0.8f) * k, c.dark, "Eye Lid");
                Ball(c, eye + new Vector3(s * 0.1f * k, -0.05f * k, 0f), new Vector3(0.35f, 0.38f, 0.42f) * k, c.black, "Eye");
                Ball(c, eye + new Vector3(s * 0.2f * k, 0.03f * k, 0.08f * k), Vector3.one * 0.12f * k, c.white, "Eye Glint");
                // Throat grooves down the side of the jaw.
                for (int j = 0; j < 5; j++)
                {
                    float gv = -0.05f - j * 0.14f;
                    var g = new List<Vector3>();
                    for (int i = 0; i <= 10; i++)
                    {
                        float z = Mathf.Lerp(cz + L * 0.38f, cz - L * 0.42f, i / 10f);
                        g.Add(new Vector3(s * (BlobHalf(W * 0.82f, L * 0.94f, cz - 0.4f * k, 2.8f, 0.8f, z, gv) + 0.03f), jy + gv * jH * 0.5f, z));
                    }
                    Tube(c, g, 0.055f * k, 0.055f * k, c.dark, "Throat Groove", sides: 5);
                }
                // Barnacle crusts on the snout.
                for (int i = 0; i < 4; i++)
                {
                    float z = cz + L * (0.22f + 0.07f * i), y = top - (0.25f + 0.35f * (i % 2)) * k;
                    var at = new Vector3(s * (0.8f + 0.55f * i) * k, y, z);
                    for (int j = 0; j < 3; j++) Ball(c, at + new Vector3(s * j * 0.3f, 0.05f, -j * 0.35f) * k, new Vector3(1f, 0.7f, 1f) * (0.55f - j * 0.12f) * k, c.bone, "Barnacle");
                }
                var pf = OnSide(c, s, 0.45f, 0.2f * k, 0f);
                var fin = Pivot(c, "Flipper", pf, Quaternion.identity);
                Plate(c, Vector3.zero, new Vector3(s, -0.5f, -0.5f), Vector3.forward, Leaf(7f * k, 2.4f * k), 0.35f, c.hull, "Flipper", fin);
                c.anim.Add(fin, Vector3.forward, 10f * s, 0.8f, 0f);
            }
            var hole = new Vector3(0f, c.ForeTop + 0.1f, c.Z(0.65f));
            Prim(c, PrimitiveType.Cylinder, hole, Quaternion.identity, new Vector3(1.1f, 0.25f, 0.7f) * k, c.black, "Blowhole");
            var spout = new GameObject("Spout").transform;
            spout.SetParent(c.b.transform, false);
            spout.localPosition = c.root.localPosition + hole + Vector3.up * 0.5f;
            c.feat.spout = spout;
            var tail = Pivot(c, "Flukes", new Vector3(0f, 0.6f * k, c.SternZ + 0.4f), Quaternion.identity);
            Tube(c, new[] { Vector3.zero, new Vector3(0f, -0.4f, -5f) * k }, 1.8f * k, 0.8f * k, c.hull, "Peduncle", tail);
            foreach (float s in new[] { -1f, 1f })
                Plate(c, new Vector3(0f, -0.4f, -5f) * k, new Vector3(s, 0f, -0.35f).normalized, Vector3.forward,
                    new[] { new Vector2(0f, 0.8f), new Vector2(7f, 0.4f), new Vector2(8.5f, -2.8f), new Vector2(3f, -1.2f), new Vector2(0f, -0.8f) }.Scaled(k),
                    0.4f, c.hull, "Fluke", tail);
            c.anim.Add(tail, Vector3.right, 12f, 0.9f, 0f);
        }

        static void Dolphin(Ctx c)
        {
            // A beak and melon at the bow, a smile, a curved dorsal fin and flukes.
            float k = c.k;
            var melon = new Vector3(0f, c.Rail(1f) - 0.6f * k, c.BowZ - 0.8f * k);
            Ball(c, melon, new Vector3(3.2f, 2.6f, 4f) * k, c.hull, "Melon");
            Tube(c, new[] { melon + new Vector3(0f, -0.9f, 1.4f) * k, melon + new Vector3(0f, -1.2f, 4.5f) * k }, 0.8f * k, 0.45f * k, c.hull, "Beak");
            foreach (float s in new[] { -1f, 1f })
            {
                Tube(c, Bez(melon + new Vector3(s * 0.45f, -1.4f, 4.2f) * k, melon + new Vector3(s * 1f, -1.8f, 2.5f) * k, melon + new Vector3(s * 1.4f, -1.6f, 0.8f) * k, melon + new Vector3(s * 1.45f, -1.1f, 0f) * k, 8),
                    0.1f * k, 0.08f * k, c.black, "Smile");
                Ball(c, melon + new Vector3(s * 1.3f, -0.6f, 0.4f) * k, Vector3.one * 0.45f * k, c.black, "Eye");
                var pf = OnSide(c, s, 0.4f, 0.3f * k, 0f);
                Plate(c, pf, new Vector3(s, -0.5f, -0.7f), Vector3.forward, Leaf(4.5f * k, 1.7f * k), 0.25f, c.hull, "Flipper");
                for (int i = 0; i < 8; i++)
                {
                    float zn = Mathf.Lerp(0.8f, -0.85f, i / 7f);
                    Ball(c, OnSide(c, s, zn, 0.6f * k, -0.1f), new Vector3(0.5f, 1.8f, c.b.length * 0.18f), c.trim, "Pale Belly");
                }
            }
            var tail = Pivot(c, "Flukes", new Vector3(0f, 0.7f * k, c.SternZ + 0.4f), Quaternion.identity);
            Tube(c, new[] { Vector3.zero, new Vector3(0f, 0.2f, -3.5f) * k }, 1.2f * k, 0.5f * k, c.hull, "Peduncle", tail);
            foreach (float s in new[] { -1f, 1f })
                Plate(c, new Vector3(0f, 0.2f, -3.5f) * k, new Vector3(s, 0f, -0.45f).normalized, Vector3.forward,
                    new[] { new Vector2(0f, 0.5f), new Vector2(4.5f, 0.2f), new Vector2(5.5f, -2f), new Vector2(0f, -0.6f) }.Scaled(k), 0.3f, c.hull, "Fluke", tail);
            c.anim.Add(tail, Vector3.right, 16f, 1.8f, 0f);
        }

        static void Narwhal(Ctx c)
        {
            // A spiralled tusk far longer than the bowsprit (it is the ram), a melon, mottling and flukes.
            float k = c.k;
            var root = new Vector3(0f, c.Rail(1f) - 1.2f * k, c.BowZ - 0.3f);
            Ball(c, root + new Vector3(0f, 0.2f, -0.6f) * k, new Vector3(3.4f, 2.8f, 4f) * k, c.hull, "Melon");
            float len = c.b.length * 0.62f;
            var tip = root + new Vector3(0f, -1.5f * k, len);
            var pts = new Vector3[30];
            for (int i = 0; i < pts.Length; i++) pts[i] = Vector3.Lerp(root, tip, i / (float)(pts.Length - 1));
            Tube(c, pts, f => Mathf.Lerp(0.75f, 0.04f, f) * k * (1f + 0.18f * Mathf.Sin(f * 70f)), c.bone, "Tusk", null, 9);
            foreach (float s in new[] { -1f, 1f })
            {
                Ball(c, root + new Vector3(s * 1.4f, 0.2f, -0.2f) * k, Vector3.one * 0.45f * k, c.black, "Eye");
                for (int i = 0; i < 12; i++)
                {
                    float zn = Mathf.Lerp(0.8f, -0.85f, i / 11f);
                    float y = c.Rail(zn) - 0.8f - (i % 3) * 0.8f;
                    Ball(c, OnSide(c, s, zn, y, 0.04f), new Vector3(0.2f, 0.7f, 1.1f) * k, c.trim, "Mottle");
                }
            }
            var tail = Pivot(c, "Flukes", new Vector3(0f, 0.6f * k, c.SternZ + 0.4f), Quaternion.identity);
            Tube(c, new[] { Vector3.zero, new Vector3(0f, 0f, -4f) * k }, 1.4f * k, 0.6f * k, c.hull, "Peduncle", tail);
            foreach (float s in new[] { -1f, 1f })
                Plate(c, new Vector3(0f, 0f, -4f) * k, new Vector3(s, 0f, -0.3f).normalized, Vector3.forward,
                    new[] { new Vector2(0f, 0.6f), new Vector2(5f, 0.6f), new Vector2(6f, -1.8f), new Vector2(0f, -0.7f) }.Scaled(k), 0.3f, c.hull, "Fluke", tail);
            c.anim.Add(tail, Vector3.right, 12f, 1.2f, 0f);
        }

        static void Sabertooth(Ctx c)
        {
            // A great cat skull at the bow with sabre fangs, ribs of bone down both sides and stripes.
            float k = c.k;
            var skull = new Vector3(0f, c.Rail(1f) - 0.3f * k, c.BowZ - 0.6f * k);
            Ball(c, skull, new Vector3(4.6f, 3.6f, 5f) * k, c.bone, "Skull");
            Ball(c, skull + new Vector3(0f, -1.2f, 1.8f) * k, new Vector3(3.2f, 1.6f, 3f) * k, c.bone, "Muzzle");
            foreach (float s in new[] { -1f, 1f })
            {
                Ball(c, skull + new Vector3(s * 1.2f, 0.5f, 1.8f) * k, new Vector3(1.3f, 1.1f, 0.9f) * k, c.black, "Socket");
                Ball(c, skull + new Vector3(s * 1.25f, 0.5f, 2.1f) * k, Vector3.one * 0.45f * k, c.Glow(new Color(1f, 0.55f, 0.1f), 3f), "Eye");
                var f = skull + new Vector3(s * 0.9f, -1.6f, 2.6f) * k;
                Horn(c, f, f + new Vector3(s * 0.2f, -2.5f, 0.8f) * k, f + new Vector3(-s * 0.1f, -5.5f, -0.4f) * k, 0.55f * k, c.white, "Sabre Fang");
                // Ribs.
                for (int i = 0; i < 6; i++)
                {
                    float zn = Mathf.Lerp(0.6f, -0.55f, i / 5f);
                    var top = OnSide(c, s, zn, c.Rail(zn) + 0.6f, -0.1f);
                    var bot = OnSide(c, s, zn - 0.04f, 0.2f, 0.2f);
                    Tube(c, Bez(top, top + new Vector3(s * 1.6f, 0.5f, 0f) * k, bot + new Vector3(s * 1.6f, 1f, 0f) * k, bot, 8), 0.32f * k, 0.18f * k, c.bone, "Rib");
                }
                for (int i = 0; i < 7; i++)
                {
                    float zn = Mathf.Lerp(0.5f, -0.8f, i / 6f) + 0.07f;
                    var at = OnSide(c, s, zn, c.Rail(zn) - 1.5f, 0.03f);
                    Prim(c, PrimitiveType.Cube, at, Quaternion.Euler(0f, 0f, s * 20f), new Vector3(0.12f, 2.4f, 0.4f) * k, c.black, "Stripe");
                }
            }
            for (int i = 0; i < 3; i++)
                Cone(c, skull + new Vector3((i - 1) * 0.9f, 1.4f, -0.5f) * k, skull + new Vector3((i - 1) * 1.3f, 3f, -1.8f) * k, 0.35f * k, c.bone, "Crest Spike");
        }

        static void Octopus(Ctx c)
        {
            // A towering mantle over the stern with huge eyes, and tentacles that curl out of the water.
            float k = c.k;
            var mantle = new Vector3(0f, c.SternTop + 3.5f * k, c.SternZ + 3f * k);
            Ball(c, mantle, new Vector3(c.b.beam * 0.9f, 11f * k, 10f * k), c.hull, "Mantle", rot: Quaternion.Euler(-20f, 0f, 0f));
            foreach (float s in new[] { -1f, 1f })
            {
                var eye = mantle + new Vector3(s * c.b.beam * 0.36f, -3f * k, 2.5f * k);
                Ball(c, eye, new Vector3(1.4f, 2.4f, 2.4f) * k, c.trim, "Eye White");
                Ball(c, eye + new Vector3(s * 0.4f, 0f, 0.3f) * k, new Vector3(0.9f, 1.2f, 1.6f) * k, c.Glow(new Color(1f, 0.85f, 0.2f), 2f), "Eye");
                Ball(c, eye + new Vector3(s * 0.6f, 0f, 0.4f) * k, new Vector3(0.6f, 0.9f, 0.25f) * k, c.black, "Pupil");
                for (int i = 0; i < 4; i++)
                {
                    float zn = Mathf.Lerp(0.6f, -0.7f, i / 3f);
                    var root = OnSide(c, s, zn, 0.6f * k, -0.3f);
                    var piv = Pivot(c, "Tentacle", root, Quaternion.identity);
                    float reach = (5f + (i % 2) * 2f) * k;
                    var pts = Bez(Vector3.zero, new Vector3(s * reach * 0.5f, -1f * k, 0f), new Vector3(s * reach * 1.1f, 3f * k, (i - 1.5f) * 1.5f * k),
                        new Vector3(s * reach * 0.8f, 6.5f * k, (i - 1.5f) * 2.5f * k), 16);
                    Tube(c, pts, f => Mathf.Lerp(0.9f, 0.08f, f) * k, c.hull, "Tentacle", piv);
                    for (int j = 2; j < pts.Length - 2; j += 2)
                        Ball(c, pts[j] + new Vector3(-s * 0.5f, 0f, 0f) * k * (1f - j / 18f), Vector3.one * 0.35f * k * (1f - j / 18f), c.trim, "Sucker", piv);
                    c.anim.Add(piv, Vector3.forward, 10f * s, 1f, i * 0.9f);
                    c.anim.Add(piv, Vector3.up, 8f, 0.7f, i * 1.7f);
                }
            }
            // Two arms curl up at the bow like a figurehead.
            foreach (float s in new[] { -1f, 1f })
            {
                var root = new Vector3(s * 0.6f * k, c.Rail(1f) - 1.5f * k, c.BowZ - 0.4f);
                var piv = Pivot(c, "Bow Arm", root, Quaternion.identity);
                var pts = Bez(Vector3.zero, new Vector3(s * 1.5f, 1f, 3f) * k, new Vector3(s * 3f, 5f, 3f) * k, new Vector3(s * 1.5f, 6f, 1f) * k, 14);
                Tube(c, pts, f => Mathf.Lerp(0.75f, 0.06f, f) * k, c.hull, "Arm", piv);
                c.anim.Add(piv, Vector3.forward, 8f * s, 1.2f, s);
            }
            var ink = new GameObject("Ink").transform;
            ink.SetParent(c.b.transform, false);
            ink.localPosition = c.root.localPosition + new Vector3(0f, 0.5f, c.SternZ - 1f);
            c.feat.spout = ink;
        }

        static void Pufferfish(Ctx c)
        {
            // Spikes all over the hull (they bristle when it puffs up), pouting lips, round eyes and a little tail fin.
            float k = c.k;
            var inflate = Pivot(c, "Spikes", Vector3.zero, Quaternion.identity);
            c.feat.inflate = inflate;
            foreach (float s in new[] { -1f, 1f })
            {
                for (int i = 0; i < 8; i++)
                    for (int r = 0; r < 3; r++)
                    {
                        float zn = Mathf.Lerp(0.8f, -0.85f, (i + (r % 2) * 0.5f) / 8f);
                        float y = c.Rail(zn) - 0.5f - r * 1.2f;
                        var at = OnSide(c, s, zn, y, -0.1f);
                        var n = new Vector3(s, (1 - r) * 0.35f, zn * 0.4f).normalized;
                        var spike = Pivot(c, "Spike", at, Quaternion.FromToRotation(Vector3.up, n), inflate);
                        Cone(c, Vector3.zero, Vector3.up * 1.4f * k, 0.3f * k, c.trim, "Spike", spike);
                        spike.localScale = new Vector3(1f, 0.45f, 1f);
                        c.feat.spikes.Add(spike);
                    }
                Ball(c, OnSide(c, s, 0.8f, c.Rail(0.8f) - 0.9f, 0.2f), new Vector3(0.6f, 2f, 2f) * k, c.white, "Eye");
                Ball(c, OnSide(c, s, 0.81f, c.Rail(0.81f) - 0.9f, 0.45f), new Vector3(0.4f, 1.1f, 1.1f) * k, c.black, "Pupil");
            }
            var lips = new Vector3(0f, c.Rail(1f) - 1.3f * k, c.BowZ + 0.2f);
            Ball(c, lips + Vector3.up * 0.45f * k, new Vector3(2f, 0.8f, 1.1f) * k, c.Lit(new Color(0.95f, 0.6f, 0.5f)), "Upper Lip");
            Ball(c, lips - Vector3.up * 0.45f * k, new Vector3(1.8f, 0.75f, 1f) * k, c.Lit(new Color(0.95f, 0.6f, 0.5f)), "Lower Lip");
            var tail = Pivot(c, "Tail Fin", new Vector3(0f, 1.2f * k, c.SternZ + 0.3f), Quaternion.identity);
            Plate(c, Vector3.zero, Vector3.back, Vector3.up, new[] { new Vector2(0f, 0f), new Vector2(3.5f, 2.2f), new Vector2(2.8f, 0f), new Vector2(3.5f, -2.2f) }.Scaled(k), 0.2f, c.trim, "Tail Fin", tail);
            c.anim.Add(tail, Vector3.up, 25f, 3f, 0f);
        }
    }

    /// <summary>
    /// Collects the static pieces of a creature (blobs, tubes, horns, plates) placed in one transform's space
    /// and merges them into a single mesh with one submesh per material, so a boss's barnacles, scars, suckers
    /// and spines cost one renderer per moving part. Throwaway tube and plate meshes are freed after merging;
    /// the shared blob meshes are kept.
    /// </summary>
    internal sealed class MeshKit
    {
        readonly List<Material> mats = new();
        readonly List<List<CombineInstance>> parts = new();
        readonly List<Mesh> temps = new();

        public bool IsEmpty => mats.Count == 0;

        public void Add(Mesh mesh, Material mat, Matrix4x4 m, bool temp = false)
        {
            int i = mats.IndexOf(mat);
            if (i < 0) { mats.Add(mat); parts.Add(new List<CombineInstance>()); i = mats.Count - 1; }
            parts[i].Add(new CombineInstance { mesh = mesh, transform = m });
            if (temp) temps.Add(mesh);
        }

        /// <summary>A rounded lump (see <see cref="ShipOrnaments.BlobMesh(float, float, float)"/>); low = a cheap 10 x 7 version for small bits.</summary>
        public void Blob(Material mat, Vector3 pos, Vector3 size, Quaternion rot, float power = 2.4f, float taperX = 1f, float taperY = 1f, bool low = false)
            => Add(low ? ShipOrnaments.BlobMesh(power, taperX, taperY, 10, 7) : ShipOrnaments.BlobMesh(power, taperX, taperY), mat, Matrix4x4.TRS(pos, rot, size));

        public void Blob(Material mat, Vector3 pos, Vector3 size, float power = 2.4f, float taperX = 1f, float taperY = 1f, bool low = false)
            => Blob(mat, pos, size, Quaternion.identity, power, taperX, taperY, low);

        public void Tube(Material mat, IList<Vector3> pts, System.Func<float, float> radius, int sides = 6)
            => Add(ShipOrnaments.TubeMesh(pts, radius, sides), mat, Matrix4x4.identity, true);

        public void Tube(Material mat, IList<Vector3> pts, float r0, float r1, int sides = 6)
            => Tube(mat, pts, f => Mathf.Lerp(r0, r1, f), sides);

        /// <summary>A pointed cone from a to b (teeth, spines).</summary>
        public void Cone(Material mat, Vector3 a, Vector3 b, float r, int sides = 6) => Tube(mat, new[] { a, b }, r, 0.001f, sides);

        /// <summary>A curved pointed horn from a, bulging towards bend, to tip.</summary>
        public void Horn(Material mat, Vector3 a, Vector3 bend, Vector3 tip, float r, int sides = 6, int steps = 7)
            => Tube(mat, ShipOrnaments.Bez(a, Vector3.Lerp(a, bend, 0.7f), Vector3.Lerp(bend, tip, 0.3f), tip, steps), r, 0.001f, sides);

        public void Plate(Material mat, Vector3 origin, Vector3 right, Vector3 up, IList<Vector2> outline, float thick)
            => Add(ShipOrnaments.PlateMesh(origin, right, up, outline, thick), mat, Matrix4x4.identity, true);

        /// <summary>Merge everything into one mesh (a submesh per material) and clear the kit.</summary>
        public Mesh Bake(out Material[] materials, string name = "Creature Detail")
        {
            var subs = new CombineInstance[mats.Count];
            var merged = new List<Mesh>();
            int total = 0;
            for (int i = 0; i < mats.Count; i++)
            {
                int verts = 0;
                foreach (var ci in parts[i]) verts += ci.mesh.vertexCount;
                total += verts;
                var m = new Mesh();
                if (verts > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                m.CombineMeshes(parts[i].ToArray(), true, true);
                merged.Add(m);
                subs[i] = new CombineInstance { mesh = m, transform = Matrix4x4.identity };
            }
            var mesh = new Mesh { name = name };
            if (total > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.CombineMeshes(subs, false, true);
            mesh.RecalculateBounds();
            materials = mats.ToArray();
            foreach (var m in merged) Kill(m);
            foreach (var m in temps) Kill(m);
            mats.Clear(); parts.Clear(); temps.Clear();
            return mesh;
        }

        /// <summary>Bake into a new child of <paramref name="parent"/> (its pieces were placed in parent space). Null if empty.</summary>
        public MeshRenderer Build(Transform parent, string name = "Detail")
        {
            if (IsEmpty) return null;
            var mesh = Bake(out var materials, name);
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterials = materials;
            return r;
        }

        static void Kill(Object o)
        {
            if (Application.isPlaying) Object.Destroy(o);
            else Object.DestroyImmediate(o);
        }
    }

    static class OrnamentMath
    {
        public static Vector2[] Scaled(this Vector2[] p, float k)
        {
            var r = new Vector2[p.Length];
            for (int i = 0; i < p.Length; i++) r[i] = p[i] * k;
            return r;
        }
    }
}
