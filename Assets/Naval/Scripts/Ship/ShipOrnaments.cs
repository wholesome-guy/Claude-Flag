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

        /// <summary>Forget the old model's parts (the spout hangs off the ship, so it goes here).</summary>
        public void Clear()
        {
            if (spout) Destroy(spout.gameObject);
            mouth = spout = tailTip = fan = inflate = null;
            claws.Clear();
            spikes.Clear();
        }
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
    public static partial class ShipOrnaments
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
            c.feat.Clear();   // a rebuilt ship: the old carvings are gone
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
                case "Ghost": Ghost(c); break;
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
        /// A smooth rounded lump, <paramref name="size"/> across: power 2 is an egg, higher is a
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
            lon = ModelQuality.Sides(lon, 7); lat = ModelQuality.Sides(lat, 5);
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

        /// <summary>Every other point of a long curve (Low), ends kept.</summary>
        static IList<Vector3> Thinned(IList<Vector3> pts)
        {
            if (pts.Count < 6) return pts;
            var o = new List<Vector3>();
            for (int i = 0; i < pts.Count - 1; i += 2) o.Add(pts[i]);
            o.Add(pts[pts.Count - 1]);
            return o;
        }

        internal static Mesh TubeMesh(IList<Vector3> pts, System.Func<float, float> radius, int sides)
        {
            sides = ModelQuality.Sides(sides, 4);
            if (ModelQuality.Low) pts = Thinned(pts);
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
        // See ShipOrnaments.Carved.cs.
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
