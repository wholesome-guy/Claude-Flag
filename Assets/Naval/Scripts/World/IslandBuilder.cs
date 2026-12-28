using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Naval
{
    /// <summary>
    /// Procedural forest islands. The outline is a set of overlapping circles (long, hooked, lobed,
    /// chains of islets, cliffs) blended together and roughened with noise; the ground rises from a
    /// beach to grass and hills, and a dense forest covers it. Ground and forest are each one mesh
    /// of kit pieces painted from one palette, so an island is about three draw calls.
    /// All randomness goes through UnityEngine.Random, so a seeded build matches on every machine.
    /// </summary>
    public static class IslandBuilder
    {
        public enum Shape { Blob, Long, Crescent, Lobed, Chain, Cliff }

        struct Hill { public Vector2 at; public float height, radius; }

        class Plan
        {
            public Shape shape;
            public readonly List<Vector3> lobes = new(); // x, z = centre, y = radius
            public readonly List<Hill> hills = new();
            public float beach, plateau, ramp, roll, noiseAmp, smooth;
            public bool cliff;
            public Vector2 noiseOff, grassOff, clearOff;
        }

        // Ground below this is under the sea shelf and is left out.
        const float Floor = -3.2f;
        // How far past the outline the shelf reaches (for the obstacle shape).
        const float Shelf = 5f;

        /// <summary>Builds an island that fits inside <paramref name="radius"/> (its bounding circle,
        /// shelf included) at <paramref name="pos"/>.</summary>
        public static GameObject Build(Vector3 pos, float radius, Transform parent, string name = "Island")
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(pos.x, OceanWaves.SeaLevel, pos.z);

            var plan = MakePlan(radius);
            var owned = go.AddComponent<IslandMeshes>();

            var ground = new GameObject("Ground");
            ground.transform.SetParent(go.transform, false);
            BuildGround(plan, ground, owned);

            var forest = new GameObject("Forest");
            forest.transform.SetParent(go.transform, false);
            BuildForest(plan, forest, owned);

            var obstacle = go.AddComponent<Obstacle>();
            var shape = new List<Vector3>();
            foreach (var l in plan.lobes) shape.Add(new Vector3(l.x, l.y + plan.noiseAmp + Shelf, l.z));
            obstacle.SetLobes(shape);
            return go;
        }

        // ---------------------------------------------------------------- shape

        static Plan MakePlan(float radius)
        {
            var p = new Plan
            {
                noiseAmp = Mathf.Clamp(radius * 0.06f, 2f, 4.5f),
                noiseOff = new Vector2(Random.Range(0f, 500f), Random.Range(0f, 500f)),
                grassOff = new Vector2(Random.Range(0f, 500f), Random.Range(0f, 500f)),
                clearOff = new Vector2(Random.Range(0f, 500f), Random.Range(0f, 500f)),
                smooth = 6f,
                beach = Random.Range(4.5f, 8f),
                plateau = Random.Range(3.5f, 6f),
                ramp = Random.Range(9f, 16f),
                roll = Random.Range(0.6f, 1.4f),
            };
            // Land must stay inside the bounding circle once noise and shelf are added.
            float land = Mathf.Max(12f, radius - p.noiseAmp - Shelf);

            // Pick a shape that suits the size.
            var options = new List<(Shape, float)> { (Shape.Blob, 1f), (Shape.Long, 1.3f), (Shape.Lobed, 1f), (Shape.Cliff, 0.8f) };
            if (land >= 40f) options.Add((Shape.Crescent, 1.1f));
            if (land >= 55f) options.Add((Shape.Chain, 1.1f));
            float total = 0f;
            foreach (var o in options) total += o.Item2;
            float roll = Random.value * total;
            p.shape = options[0].Item1;
            foreach (var o in options) { if (roll < o.Item2) { p.shape = o.Item1; break; } roll -= o.Item2; }

            switch (p.shape)
            {
                case Shape.Long: LongShape(p, land); break;
                case Shape.Crescent: CrescentShape(p, land); break;
                case Shape.Lobed: LobedShape(p, land); break;
                case Shape.Chain: ChainShape(p, land); break;
                case Shape.Cliff: CliffShape(p, land); break;
                default: BlobShape(p, land); break;
            }

            // Turn the whole shape to a random heading.
            var turn = Quaternion.Euler(0f, Random.value * 360f, 0f);
            for (int i = 0; i < p.lobes.Count; i++)
            {
                var l = p.lobes[i];
                var c = turn * new Vector3(l.x, 0f, l.z);
                p.lobes[i] = new Vector3(c.x, l.y, c.z);
            }
            for (int i = 0; i < p.hills.Count; i++)
            {
                var h = p.hills[i];
                var c = turn * new Vector3(h.at.x, 0f, h.at.y);
                h.at = new Vector2(c.x, c.z);
                p.hills[i] = h;
            }
            return p;
        }

        static void AddLobe(Plan p, float x, float z, float r) => p.lobes.Add(new Vector3(x, Mathf.Max(8f, r), z));

        static void AddHill(Plan p, Vector2 at, float height, float radius) => p.hills.Add(new Hill { at = at, height = height, radius = radius });

        static Vector2 Polar(float angle, float dist) => new(Mathf.Cos(angle) * dist, Mathf.Sin(angle) * dist);

        static void BlobShape(Plan p, float land)
        {
            float main = land * Random.Range(0.5f, 0.62f);
            AddLobe(p, 0f, 0f, main);
            int extra = Random.Range(2, 5);
            for (int i = 0; i < extra; i++)
            {
                float r = land * Random.Range(0.25f, 0.4f);
                var at = Polar(Random.value * Mathf.PI * 2f, Mathf.Min(land - r, main + r * 0.45f));
                AddLobe(p, at.x, at.y, r);
            }
            AddHill(p, Random.insideUnitCircle * main * 0.35f, Random.Range(3f, 7f), main * 0.8f);
            if (Random.value < 0.5f) AddHill(p, Random.insideUnitCircle * main * 0.5f, Random.Range(2f, 4f), main * 0.5f);
        }

        static void LongShape(Plan p, float land)
        {
            float w = Mathf.Max(9f, land * Random.Range(0.2f, 0.3f));
            float half = land - w;
            float bend = Random.Range(-1f, 1f) * land * 0.3f;
            int n = Mathf.Max(3, Mathf.CeilToInt(half * 2f / (w * 0.9f)) + 1);
            for (int k = 0; k < n; k++)
            {
                float t = k / (n - 1f) * 2f - 1f;
                float r = w * (1f - 0.4f * t * t) * Random.Range(0.85f, 1.15f);
                AddLobe(p, t * half, bend * (t * t - 0.33f), r);
            }
            p.plateau = Random.Range(2.5f, 5f);
            p.beach = Random.Range(4f, 7f);
            int hills = Random.Range(1, 4);
            for (int i = 0; i < hills; i++)
            {
                var l = p.lobes[Random.Range(1, n - 1)];
                AddHill(p, new Vector2(l.x, l.z), Random.Range(2f, 5f), l.y * 1.2f);
            }
        }

        static void CrescentShape(Plan p, float land)
        {
            float w = land * Random.Range(0.16f, 0.22f);
            float arc = land * Random.Range(0.55f, 0.62f);
            float span = Random.Range(150f, 210f) * Mathf.Deg2Rad;
            float a0 = Random.value * Mathf.PI * 2f;
            int n = Mathf.Max(4, Mathf.CeilToInt(arc * span / (w * 0.85f)) + 1);
            bool headAtEnd = Random.value < 0.5f;
            for (int k = 0; k < n; k++)
            {
                float t = k / (n - 1f) * 2f - 1f;
                // One end swells into a hooked head.
                float head = Mathf.Max(0f, headAtEnd ? t : -t);
                float r = w * (1f - 0.35f * t * t + 0.5f * head * head) * Random.Range(0.9f, 1.1f);
                r = Mathf.Min(r, land - arc);
                var at = Polar(a0 + (t * 0.5f + 0.5f) * span, arc);
                AddLobe(p, at.x, at.y, r);
            }
            var top = p.lobes[headAtEnd ? n - 1 : 0];
            AddHill(p, new Vector2(top.x, top.z), Random.Range(3f, 6f), top.y * 1.1f);
            p.plateau = Random.Range(3f, 5f);
        }

        static void LobedShape(Plan p, float land)
        {
            float core = land * Random.Range(0.32f, 0.42f);
            AddLobe(p, 0f, 0f, core);
            int k = Random.Range(3, 6);
            float a0 = Random.value * Mathf.PI * 2f;
            for (int i = 0; i < k; i++)
            {
                float r = land * Random.Range(0.22f, 0.32f);
                float a = a0 + (i + Random.Range(-0.25f, 0.25f)) / k * Mathf.PI * 2f;
                var at = Polar(a, Mathf.Min(core + r * 0.45f, land - r));
                AddLobe(p, at.x, at.y, r);
            }
            // A tall wooded peak in the middle.
            AddHill(p, Vector2.zero, Random.Range(5f, 9f), core * 1.3f);
        }

        static void ChainShape(Plan p, float land)
        {
            // Islets along a gentle curve, some touching, some with a wide channel between.
            float curve = Random.Range(-1f, 1f) * land * 0.25f;
            var spots = new List<Vector3>();
            float x = -land;
            while (true)
            {
                float r = Mathf.Clamp(land * Random.Range(0.14f, 0.24f), 9f, 22f);
                if (x + 2f * r > land && spots.Count > 0) break;
                spots.Add(new Vector3(x + r, r, 0f));
                // Channels are wide enough for a ship to pass, or the islets join up.
                x += 2f * r + (Random.value < 0.5f ? Random.Range(60f, 75f) : -r * 0.5f);
            }
            float shift = (spots[0].x - spots[0].y + spots[^1].x + spots[^1].y) * 0.5f;
            foreach (var s in spots)
            {
                float cx = s.x - shift;
                float cz = curve * ((cx / land) * (cx / land) - 0.3f);
                AddLobe(p, cx, cz, s.y);
                // A second blob on some islets so they are not round.
                if (Random.value < 0.6f)
                {
                    var off = Polar(Random.value * Mathf.PI * 2f, s.y * 0.6f);
                    AddLobe(p, cx + off.x, cz + off.y, s.y * Random.Range(0.55f, 0.8f));
                }
                if (Random.value < 0.6f) AddHill(p, new Vector2(cx, cz), Random.Range(2f, 5f), s.y);
            }
            p.plateau = Random.Range(2.5f, 4.5f);
            p.beach = Random.Range(3.5f, 6f);
        }

        static void CliffShape(Plan p, float land)
        {
            float main = land * Random.Range(0.55f, 0.68f);
            AddLobe(p, 0f, 0f, main);
            int extra = Random.Range(1, 3);
            for (int i = 0; i < extra; i++)
            {
                float r = land * Random.Range(0.25f, 0.35f);
                var at = Polar(Random.value * Mathf.PI * 2f, Mathf.Min(land - r, main + r * 0.3f));
                AddLobe(p, at.x, at.y, r);
            }
            p.cliff = true;
            p.beach = Random.Range(2f, 3.5f);
            p.plateau = Random.Range(8f, 13f);
            p.ramp = 3.5f;
            AddHill(p, Random.insideUnitCircle * main * 0.3f, Random.Range(3f, 6f), main * 0.7f);
        }

        // ---------------------------------------------------------------- height

        static float SMin(float a, float b, float k)
        {
            float h = Mathf.Clamp01(0.5f + 0.5f * (b - a) / k);
            return Mathf.Lerp(b, a, h) - k * h * (1f - h);
        }

        /// <summary>How far inland <paramref name="q"/> is (negative out at sea).</summary>
        static float Inland(Plan p, Vector2 q)
        {
            float sdf = float.MaxValue;
            foreach (var l in p.lobes)
            {
                float d = Vector2.Distance(q, new Vector2(l.x, l.z)) - l.y;
                sdf = sdf == float.MaxValue ? d : SMin(sdf, d, p.smooth);
            }
            float n = (Mathf.PerlinNoise(q.x * 0.045f + p.noiseOff.x, q.y * 0.045f + p.noiseOff.y) - 0.5f) * 2f
                    + (Mathf.PerlinNoise(q.x * 0.12f + p.noiseOff.y, q.y * 0.12f + p.noiseOff.x) - 0.5f) * 0.7f;
            return -(sdf + n * p.noiseAmp);
        }

        static float Height(Plan p, Vector2 q, out float inland)
        {
            float d = inland = Inland(p, q);
            if (d <= 0f) return Mathf.Max(-7f, -0.9f + d * 0.9f);
            float h = Mathf.Lerp(-0.9f, 1.5f, Mathf.Clamp01(d / p.beach));
            float inner = d - p.beach;
            if (inner <= 0f) return h;
            h += (p.plateau - 1.5f) * Mathf.SmoothStep(0f, 1f, inner / p.ramp);
            float fade = Mathf.Clamp01(inner / 8f);
            foreach (var hill in p.hills)
            {
                float t = Vector2.Distance(q, hill.at) / hill.radius;
                if (t < 1f) h += hill.height * (1f - t * t) * (1f - t * t) * fade;
            }
            h += (Mathf.PerlinNoise(q.x * 0.08f + p.grassOff.x, q.y * 0.08f + p.grassOff.y) - 0.5f) * 2f * p.roll * Mathf.Clamp01(inner / 6f);
            return h;
        }

        static float Slope(Plan p, Vector2 q)
        {
            const float e = 1f;
            float hx = Height(p, q + new Vector2(e, 0f), out _) - Height(p, q - new Vector2(e, 0f), out _);
            float hz = Height(p, q + new Vector2(0f, e), out _) - Height(p, q - new Vector2(0f, e), out _);
            return Mathf.Sqrt(hx * hx + hz * hz) / (2f * e);
        }

        static void Bounds(Plan p, float margin, out Vector2 min, out Vector2 max)
        {
            min = new Vector2(float.MaxValue, float.MaxValue);
            max = new Vector2(float.MinValue, float.MinValue);
            foreach (var l in p.lobes)
            {
                float r = l.y + margin;
                min = Vector2.Min(min, new Vector2(l.x - r, l.z - r));
                max = Vector2.Max(max, new Vector2(l.x + r, l.z + r));
            }
        }

        // ---------------------------------------------------------------- ground

        const string WetSand = "c_cba666", Sand = "c_ecd08d", DrySand = "c_f5dfa6", Dirt = "c_7d5a35",
            Grass = "c_62a53f", GrassDark = "c_4b8c37", GrassLight = "c_86bb48", Stone = "c_6e6a68", StoneDark = "c_57545a", StoneLight = "c_97918a";
        // The turf stands this much above the sand it grows over, falling back to the ground a little way in.
        const float Lip = 0.4f, LipFade = 1.1f;

        /// <summary>The visible ground: one mesh and one material. Colours meet along smooth lines cut through the triangles, and
        /// the grass ends in a raised lip of turf. More detail than the collider on High; never a different island.</summary>
        class GroundMesh
        {
            readonly Plan p;
            readonly bool lips;
            readonly List<Vector3> v = new();
            readonly List<Vector2> uv = new();
            readonly List<int> tris = new();
            readonly Dictionary<(int, int, int, int), int> shared = new();
            readonly Dictionary<string, int> slots = new();
            readonly List<Vector2> cells = new();

            public GroundMesh(Plan p, bool lips) { this.p = p; this.lips = lips; }

            int Slot(string s)
            {
                if (!slots.TryGetValue(s, out int i)) { slots[s] = i = cells.Count; cells.Add(KitPalette.At(s)); }
                return i;
            }

            int Vertex(Vector3 q, int slot, bool own)
            {
                if (!own)
                {
                    var key = (Mathf.RoundToInt(q.x * 200f), Mathf.RoundToInt(q.y * 200f), Mathf.RoundToInt(q.z * 200f), slot);
                    if (shared.TryGetValue(key, out int i)) return i;
                    shared[key] = v.Count;
                }
                v.Add(q); uv.Add(cells[slot]);
                return v.Count - 1;
            }

            void Face(Vector3 a, Vector3 b, Vector3 c, string slot, bool own = false)
            {
                if (Vector3.Cross(b - a, c - a).sqrMagnitude < 1e-6f) return;
                int s = Slot(slot);
                tris.Add(Vertex(a, s, own)); tris.Add(Vertex(b, s, own)); tris.Add(Vertex(c, s, own));
            }

            // How far above the grass line a point is (negative on the beach).
            static float Turf(Vector3 q) => q.y - 1.5f - (Mathf.PerlinNoise(q.x * 0.2f, q.z * 0.2f) - 0.5f) * 0.6f;
            static float Dry(Vector3 q) => q.y - 0.25f - (Mathf.PerlinNoise(q.x * 0.13f + 40f, q.z * 0.13f) - 0.5f) * 0.4f;
            float Patch(Vector3 q) => Mathf.PerlinNoise(q.x * 0.06f + p.grassOff.y, q.z * 0.06f + p.grassOff.x) - 0.5f;

            Vector3 Lifted(Vector3 q)
            {
                float t = Turf(q);
                return lips && t >= -0.001f ? q + Vector3.up * (Lip * Mathf.Clamp01(1f - t / LipFade)) : q;
            }

            /// <summary>Splits a triangle where f changes sign: the parts above go to one action, below to the other. Reports the cut.</summary>
            static void Split(Vector3 a, Vector3 b, Vector3 c, System.Func<Vector3, float> f, System.Action<Vector3, Vector3, Vector3> hi, System.Action<Vector3, Vector3, Vector3> lo, System.Action<Vector3, Vector3> cut = null)
            {
                float fa = f(a), fb = f(b), fc = f(c);
                if (fa >= 0f && fb >= 0f && fc >= 0f) { hi(a, b, c); return; }
                if (fa < 0f && fb < 0f && fc < 0f) { lo(a, b, c); return; }
                // Turn it so that a is the corner alone on its side.
                if (fb >= 0f == fc >= 0f) { }
                else if (fa >= 0f == fc >= 0f) { (a, b, c) = (b, c, a); (fa, fb, fc) = (fb, fc, fa); }
                else { (a, b, c) = (c, a, b); (fa, fb, fc) = (fc, fa, fb); }
                Vector3 ab = Between(a, b, fa, fb), ac = Between(a, c, fa, fc);
                bool up = fa >= 0f;
                (up ? hi : lo)(a, ab, ac);
                (up ? lo : hi)(ab, b, c);
                (up ? lo : hi)(ab, c, ac);
                cut?.Invoke(up ? ab : ac, up ? ac : ab);
            }

            // The same point whichever end it's asked from, so neighbouring triangles meet.
            static Vector3 Between(Vector3 a, Vector3 b, float fa, float fb)
            {
                if (a.x > b.x || (a.x == b.x && a.z > b.z)) { (a, b) = (b, a); (fa, fb) = (fb, fa); }
                return Vector3.Lerp(a, b, Mathf.Clamp(fa / (fa - fb), 0.03f, 0.97f));
            }

            public void Triangle(Vector3 a, Vector3 b, Vector3 c)
            {
                if (Mathf.Max(a.y, Mathf.Max(b.y, c.y)) < Floor) return;
                var n = Vector3.Cross(b - a, c - a);
                if (n.y < 0f) { (b, c) = (c, b); n = -n; }
                n.Normalize();
                Vector3 mid = (a + b + c) / 3f;
                if (n.y < 0.62f && mid.y > 0.8f)
                {
                    // Bare rock in bands, each facet on its own.
                    float band = Mathf.PerlinNoise(mid.y * 0.45f + p.grassOff.x, (mid.x + mid.z) * 0.03f);
                    string rock = n.y > 0.5f ? StoneLight : band > 0.55f || (p.cliff && n.y < 0.4f) ? StoneDark : Stone;
                    Split(a, b, c, Turf, (x, y, z) => Face(Lifted(x), Lifted(y), Lifted(z), rock, true), (x, y, z) => Face(x, y, z, rock, true), (x, y) => Skirt(x, y, StoneDark));
                    return;
                }
                Split(a, b, c, Turf, Meadow, Beach, (x, y) => Skirt(x, y, Dirt));
            }

            void Skirt(Vector3 a, Vector3 b, string slot)
            {
                if (!lips) return;
                // From the grass, a to b runs with the turf on its left: the skirt looks out to sea.
                Vector3 up = Vector3.up * Lip;
                Face(a, b, b + up, slot); Face(a, b + up, a + up, slot);
                // The back has its own points: shared with the front, the two normals cancel out to nothing, which
                // lights as an infinitely bright pixel and blooms into a white ball.
                Face(a, b + up, b, slot, true); Face(a, a + up, b + up, slot, true);
            }

            void Meadow(Vector3 a, Vector3 b, Vector3 c)
                => Split(a, b, c, Patch, (x, y, z) => Face(Lifted(x), Lifted(y), Lifted(z), GrassDark), (x, y, z) =>
                {
                    bool edge = lips && Mathf.Min(Turf(x), Mathf.Min(Turf(y), Turf(z))) < 0.02f;
                    Face(Lifted(x), Lifted(y), Lifted(z), edge ? GrassLight : Grass);
                });

            void Beach(Vector3 a, Vector3 b, Vector3 c)
                => Split(a, b, c, Dry, (x, y, z) => Split(x, y, z, q => Mathf.PerlinNoise(q.x * 0.09f, q.z * 0.09f + 70f) - 0.62f,
                    (i, j, k) => Face(i, j, k, DrySand), (i, j, k) => Face(i, j, k, Sand)), (x, y, z) => Face(x, y, z, WetSand));

            public Mesh Build()
            {
                var mesh = new Mesh { name = "Island Ground" };
                if (v.Count > 65000) mesh.indexFormat = IndexFormat.UInt32;
                mesh.SetVertices(v);
                mesh.SetUVs(0, uv);
                mesh.SetTriangles(tris, 0);
                mesh.RecalculateNormals();
                MeshMerge.FillNormals(mesh, Vector3.up);
                mesh.RecalculateBounds();
                return mesh;
            }
        }

        static void BuildGround(Plan p, GameObject go, IslandMeshes owned)
        {
            Bounds(p, p.noiseAmp + 8f, out var min, out var max);
            Vector2 size = max - min;
            float cell = Mathf.Clamp(Mathf.Max(size.x, size.y) / 52f, 2.6f, 4.5f);
            int nx = Mathf.CeilToInt(size.x / cell) + 1, nz = Mathf.CeilToInt(size.y / cell) + 1;

            // Grid points, nudged a little so the facets look hand cut.
            var pts = new Vector3[nx * nz];
            for (int j = 0; j < nz; j++)
                for (int i = 0; i < nx; i++)
                {
                    bool edge = i == 0 || j == 0 || i == nx - 1 || j == nz - 1;
                    float jx = edge ? 0f : Random.Range(-0.3f, 0.3f) * cell, jz = edge ? 0f : Random.Range(-0.3f, 0.3f) * cell;
                    var q = new Vector2(min.x + i * cell + jx, min.y + j * cell + jz);
                    pts[j * nx + i] = new Vector3(q.x, Height(p, q, out _), q.y);
                }

            var colTris = new List<int>();
            bool fine = ModelQuality.Current == ModelQuality.Level.High;
            var look = new GroundMesh(p, ModelQuality.Current != ModelQuality.Level.Low);
            // On High every triangle becomes four, the new corners on the real curve of the ground.
            var halves = new Dictionary<(int, int), Vector3>();
            Vector3 Half(int a, int b)
            {
                var key = a < b ? (a, b) : (b, a);
                if (halves.TryGetValue(key, out var m)) return m;
                m = (pts[a] + pts[b]) * 0.5f;
                m.y = Height(p, new Vector2(m.x, m.z), out _);
                return halves[key] = m;
            }

            void Tri(int ia, int ib, int ic)
            {
                Vector3 a = pts[ia], b = pts[ib], c = pts[ic];
                if (Mathf.Max(a.y, Mathf.Max(b.y, c.y)) < Floor) return;
                if (Vector3.Cross(b - a, c - a).y < 0f) { (ib, ic) = (ic, ib); (b, c) = (c, b); }
                colTris.Add(ia); colTris.Add(ib); colTris.Add(ic);
                if (!fine) { look.Triangle(a, b, c); return; }
                Vector3 ab = Half(ia, ib), bc = Half(ib, ic), ca = Half(ic, ia);
                look.Triangle(a, ab, ca); look.Triangle(ab, b, bc); look.Triangle(ca, bc, c); look.Triangle(ab, bc, ca);
            }

            for (int j = 0; j < nz - 1; j++)
                for (int i = 0; i < nx - 1; i++)
                {
                    int a = j * nx + i, b = a + 1, c = a + nx, d = c + 1;
                    if ((i + j) % 2 == 0) { Tri(a, c, d); Tri(a, d, b); }
                    else { Tri(a, c, b); Tri(b, c, d); }
                }

            var mesh = look.Build();
            owned.Add(mesh);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = KitPalette.For(KitPalette.Paint);

            // Collider: the same surface with shared corners, lighter to cook.
            var col = new Mesh { name = "Island Collider" };
            if (pts.Length > 65000) col.indexFormat = IndexFormat.UInt32;
            col.vertices = pts;
            col.SetTriangles(colTris, 0);
            col.RecalculateBounds();
            owned.Add(col);
            go.AddComponent<MeshCollider>().sharedMesh = col;
        }

        // ---------------------------------------------------------------- forest

        class Batch
        {
            readonly Dictionary<string, List<CombineInstance>> buckets = new();
            readonly List<string> order = new();

            public void Add(Mesh mesh, int sub, string slot, Matrix4x4 m)
            {
                if (mesh == null) return;
                if (!buckets.TryGetValue(slot, out var list)) { list = new List<CombineInstance>(); buckets[slot] = list; order.Add(slot); }
                list.Add(new CombineInstance { mesh = mesh, subMeshIndex = sub, transform = m });
            }

            public void AddKit(string piece, Matrix4x4 m)
            {
                if (!ShipKit.TryGet(piece, out var kit)) return;
                for (int s = 0; s < kit.Slots.Length && s < kit.Mesh.subMeshCount; s++) Add(kit.Mesh, s, kit.Slots[s], m);
            }

            public void Build(GameObject go, IslandMeshes owned)
            {
                if (order.Count == 0) return;
                var parts = new List<CombineInstance>();
                var mats = new List<Material>();
                var temp = new List<Mesh>();
                foreach (var slot in order)
                {
                    var m = new Mesh { indexFormat = IndexFormat.UInt32 };
                    m.CombineMeshes(buckets[slot].ToArray(), true, true);
                    temp.Add(m);
                    parts.Add(new CombineInstance { mesh = m, transform = Matrix4x4.identity });
                    mats.Add(KitPalette.For(slot) ?? WorldProps.WorldSlot(slot));
                }
                var mesh = new Mesh { name = "Island Forest", indexFormat = IndexFormat.UInt32 };
                mesh.CombineMeshes(parts.ToArray(), false, false);
                mesh.RecalculateBounds();
                foreach (var t in temp) Kill(t);
                owned.Add(mesh);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                go.AddComponent<MeshRenderer>().sharedMaterials = mats.ToArray();
            }
        }

        static readonly string[] Rocks = { "RockA", "RockB", "RockC" };
        static readonly string[] Trees = { "TreeA", "TreeB", "TreeC" }, Pines = { "PineA", "PineB" }, Palms = { "PalmA", "PalmB" }, Bushes = { "Bush", "Bush", "BushB", "BushC" };

        static void BuildForest(Plan p, GameObject go, IslandMeshes owned)
        {
            var batch = new Batch();

            // Dense jittered grid, a little sparser on very big islands to keep the mesh sane.
            float area = 0f;
            foreach (var l in p.lobes) area += l.y * l.y * Mathf.PI * 0.7f;
            float spacing = Mathf.Max(4.4f, Mathf.Sqrt(area / 420f));
            Undergrowth(p, batch, Random.Range(0, int.MaxValue));
            Bounds(p, 0f, out var min, out var max);
            for (float z = min.y; z < max.y; z += spacing)
                for (float x = min.x; x < max.x; x += spacing)
                {
                    var q = new Vector2(x + Random.Range(-0.45f, 0.45f) * spacing, z + Random.Range(-0.45f, 0.45f) * spacing);
                    float yaw = Random.value * 360f, scale = Random.Range(0.8f, 1.3f), pick = Random.value;
                    float h = Height(p, q, out float d);
                    if (d < 3.2f || h < 0.6f) continue;   // keep trunks on solid ground: the mesh is coarser than the outline
                    if (Slope(p, q) > 0.85f) continue; // cliff faces stay bare
                    var at = new Vector3(q.x, h - 0.25f, q.y);
                    bool shore = d < p.beach + 3.5f;
                    if (shore)
                    {
                        if (pick < 0.5f) Palm(batch, at - Vector3.up * 0.1f, yaw, Random.Range(0.85f, 1.25f), Random.Range(-6f, 6f));
                        else if (pick < 0.75f) Bush(batch, at, yaw, scale);
                        continue;
                    }
                    // A few small clearings so the canopy is not one flat carpet.
                    float clear = Mathf.PerlinNoise(q.x * 0.04f + p.clearOff.x, q.y * 0.04f + p.clearOff.y);
                    if (clear < 0.27f) { if (pick < 0.4f) Bush(batch, at, yaw, scale); continue; }

                    bool high = h > p.plateau + 2.5f;
                    float pineChance = p.cliff ? 0.65f : high ? 0.7f : 0.2f;
                    if (Random.value < pineChance) Pine(batch, at, yaw, scale);
                    else if (d < p.beach + 9f && Random.value < 0.3f) Palm(batch, at, yaw, scale, Random.Range(-5f, 5f));
                    else Broad(batch, at, yaw, scale);
                    if (Random.value < 0.3f)
                    {
                        var off = Random.insideUnitCircle * spacing * 0.5f;
                        var bq = q + off;
                        Bush(batch, new Vector3(bq.x, Height(p, bq, out _) - 0.2f, bq.y), Random.value * 360f, Random.Range(0.7f, 1.1f));
                    }
                }

            // Boulders along the shore; cliff islands get more and bigger ones.
            if (ShipKit.TryGet("RockA", out _))
            {
                Bounds(p, p.noiseAmp, out var rmin, out var rmax);
                int want = p.cliff ? Random.Range(6, 11) : Random.Range(2, 6);
                for (int tries = 0; tries < want * 12 && want > 0; tries++)
                {
                    var q = new Vector2(Random.Range(rmin.x, rmax.x), Random.Range(rmin.y, rmax.y));
                    float s = p.cliff ? Random.Range(5f, 10f) : Random.Range(3.5f, 7f);
                    float yaw = Random.value * 360f;
                    string kind = Rocks[Random.Range(0, Rocks.Length)];
                    float h = Height(p, q, out float d);
                    if (d < -2f || d > 2.5f) continue;
                    var m = Matrix4x4.TRS(new Vector3(q.x, Mathf.Min(h, 0.5f) - s * 0.25f, q.y), Quaternion.Euler(0f, yaw, 0f), new Vector3(s, s * 0.8f, s * 0.9f));
                    batch.AddKit(kind, m);
                    want--;
                }
            }

            batch.Build(go, owned);
        }

        static Matrix4x4 TRS(Vector3 at, float yaw, float scale, float tilt = 0f)
            => Matrix4x4.TRS(at, Quaternion.Euler(tilt, yaw, tilt * 0.5f), Vector3.one * scale);

        static void Broad(Batch b, Vector3 at, float yaw, float scale)
            => b.AddKit(Trees[Random.Range(0, Trees.Length)], TRS(at, yaw, scale * Random.Range(0.92f, 1.12f), Random.Range(-4f, 4f)));

        static void Palm(Batch b, Vector3 at, float yaw, float scale, float tilt)
            => b.AddKit(Palms[Random.Range(0, Palms.Length)], TRS(at, yaw, scale, tilt));

        static void Pine(Batch b, Vector3 at, float yaw, float scale)
            => b.AddKit(Pines[Random.Range(0, Pines.Length)], TRS(at, yaw, scale * Random.Range(0.9f, 1.25f), Random.Range(-3f, 3f)));

        static void Bush(Batch b, Vector3 at, float yaw, float scale)
            => b.AddKit(Bushes[Random.Range(0, Bushes.Length)], TRS(at, yaw, scale));

        /// <summary>Grass, flowers, pebbles and shells. Only for the eye, and fewer or none on the lower qualities, so it draws from
        /// its own random numbers: the seeded sequence stays the same for everyone.</summary>
        static void Undergrowth(Plan p, Batch b, int seed)
        {
            int want = ModelQuality.By(0, 90, 260);
            if (want == 0) return;
            var r = new System.Random(seed);
            float R(float lo, float hi) => lo + (hi - lo) * (float)r.NextDouble();
            Bounds(p, 0f, out var min, out var max);
            for (int i = 0; i < want; i++)
            {
                var q = new Vector2(R(min.x, max.x), R(min.y, max.y));
                float yaw = R(0f, 360f), s = R(0.8f, 1.4f), pick = R(0f, 1f);
                float h = Height(p, q, out float d);
                if (d < 1f || h < 0.4f || Slope(p, q) > 0.6f) continue;
                string piece = h > 2.1f ? pick < 0.75f ? "GrassTuft" : "Flowers" : h < 1.2f && pick < 0.5f ? "Shells" : pick < 0.8f ? "Pebbles" : null;
                if (piece != null) b.AddKit(piece, TRS(new Vector3(q.x, h, q.y), yaw, s));
            }
        }

        static void Kill(Object o)
        {
            if (o == null) return;
            if (Application.isPlaying) Object.Destroy(o); else Object.DestroyImmediate(o);
        }
    }
}
