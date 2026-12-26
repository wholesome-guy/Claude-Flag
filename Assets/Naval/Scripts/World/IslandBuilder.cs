using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Naval
{
    /// <summary>
    /// Procedural forest islands. The outline is a set of overlapping circles (long, hooked, lobed,
    /// chains of islets, cliffs) blended together and roughened with noise; the ground rises from a
    /// beach to grass and hills, and a dense forest covers it. Ground and forest are each one mesh
    /// with a submesh per material, so an island is about a dozen draw calls.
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

        static readonly string[] GroundSlots = { "sand", "grass", "grassDark", "rockLight", "rock" };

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

            var verts = new List<Vector3>();
            var subs = new List<int>[GroundSlots.Length];
            for (int s = 0; s < subs.Length; s++) subs[s] = new List<int>();
            var colTris = new List<int>();

            void Tri(int ia, int ib, int ic)
            {
                Vector3 a = pts[ia], b = pts[ib], c = pts[ic];
                if (Mathf.Max(a.y, Mathf.Max(b.y, c.y)) < Floor) return;
                var n = Vector3.Cross(b - a, c - a);
                if (n.y < 0f) { (ib, ic) = (ic, ib); (b, c) = (c, b); n = -n; }
                n.Normalize();
                float y = (a.y + b.y + c.y) / 3f;
                Vector3 mid = (a + b + c) / 3f;
                int slot;
                if (n.y < 0.62f && y > 0.8f) slot = p.cliff && n.y < 0.45f ? 4 : 3;
                else if (y < 1.5f + (Mathf.PerlinNoise(mid.x * 0.2f, mid.z * 0.2f) - 0.5f) * 0.6f) slot = 0;
                else slot = Mathf.PerlinNoise(mid.x * 0.06f + p.grassOff.y, mid.z * 0.06f + p.grassOff.x) > 0.5f ? 2 : 1;
                int v = verts.Count;
                verts.Add(a); verts.Add(b); verts.Add(c);
                subs[slot].Add(v); subs[slot].Add(v + 1); subs[slot].Add(v + 2);
                colTris.Add(ia); colTris.Add(ib); colTris.Add(ic);
            }

            for (int j = 0; j < nz - 1; j++)
                for (int i = 0; i < nx - 1; i++)
                {
                    int a = j * nx + i, b = a + 1, c = a + nx, d = c + 1;
                    if ((i + j) % 2 == 0) { Tri(a, c, d); Tri(a, d, b); }
                    else { Tri(a, c, b); Tri(b, c, d); }
                }

            // Visual mesh: flat shaded, one submesh per material.
            var mesh = new Mesh { name = "Island Ground" };
            if (verts.Count > 65000) mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(verts);
            var mats = new List<Material>();
            var used = new List<List<int>>();
            for (int s = 0; s < subs.Length; s++)
                if (subs[s].Count > 0) { used.Add(subs[s]); mats.Add(WorldProps.WorldSlot(GroundSlots[s])); }
            mesh.subMeshCount = used.Count;
            for (int s = 0; s < used.Count; s++) mesh.SetTriangles(used[s], s);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            owned.Add(mesh);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterials = mats.ToArray();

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
                    mats.Add(WorldProps.WorldSlot(slot));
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
        static readonly string[] Broadleaf = { "leaf", "leafDark", "leafLight" };

        static void BuildForest(Plan p, GameObject go, IslandMeshes owned)
        {
            Templates.Make();
            var batch = new Batch();

            // Dense jittered grid, a little sparser on very big islands to keep the mesh sane.
            float area = 0f;
            foreach (var l in p.lobes) area += l.y * l.y * Mathf.PI * 0.7f;
            float spacing = Mathf.Max(4.4f, Mathf.Sqrt(area / 420f));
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
        {
            string leaf = Broadleaf[Random.Range(0, Broadleaf.Length)];
            var root = TRS(at, yaw, scale, Random.Range(-4f, 4f));
            b.Add(Templates.Trunk, 0, "bark", root);
            int crowns = Random.Range(1, 4);
            for (int i = 0; i < crowns; i++)
            {
                var off = i == 0 ? new Vector3(0f, 4.6f, 0f) : new Vector3(Random.Range(-1.3f, 1.3f), Random.Range(3.6f, 5.4f), Random.Range(-1.3f, 1.3f));
                float r = i == 0 ? Random.Range(2.4f, 3f) : Random.Range(1.5f, 2.1f);
                var m = root * Matrix4x4.TRS(off, Quaternion.Euler(0f, Random.value * 360f, 0f), new Vector3(r, r * Random.Range(0.7f, 0.95f), r));
                b.Add(Templates.Crowns[Random.Range(0, Templates.Crowns.Length)], 0, leaf, m);
            }
        }

        static void Palm(Batch b, Vector3 at, float yaw, float scale, float tilt)
        {
            int k = Random.Range(0, Templates.PalmTrunks.Length);
            var root = TRS(at, yaw, scale, tilt);
            b.Add(Templates.PalmTrunks[k], 0, "bark", root);
            b.Add(Templates.PalmLeaves[k], 0, Random.value < 0.5f ? "leaf" : "leafDark", root);
        }

        static void Pine(Batch b, Vector3 at, float yaw, float scale)
        {
            var root = TRS(at, yaw, scale * Random.Range(0.9f, 1.25f), Random.Range(-3f, 3f));
            b.Add(Templates.PineTrunk, 0, "barkDark", root);
            b.Add(Templates.PineTiers, 0, Random.value < 0.75f ? "pine" : "leafDark", root);
        }

        static void Bush(Batch b, Vector3 at, float yaw, float scale)
        {
            string leaf = Random.value < 0.5f ? "leafDark" : "leafLight";
            var m = TRS(at, yaw, scale) * Matrix4x4.Scale(new Vector3(1.4f, 1f, 1.4f));
            b.Add(Templates.Crowns[Random.Range(0, Templates.Crowns.Length)], 0, leaf, m);
        }

        static void Kill(Object o)
        {
            if (o == null) return;
            if (Application.isPlaying) Object.Destroy(o); else Object.DestroyImmediate(o);
        }

        // ---------------------------------------------------------------- tree meshes

        /// <summary>Low-poly tree parts, made once. They use fixed hashes, not Random, so making them
        /// never shifts the seeded sequence.</summary>
        static class Templates
        {
            public static Mesh Trunk, PineTrunk, PineTiers;
            public static Mesh[] Crowns, PalmTrunks, PalmLeaves;

            [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
            static void ResetStatics() { Trunk = PineTrunk = PineTiers = null; Crowns = PalmTrunks = PalmLeaves = null; }

            public static void Make()
            {
                if (Trunk != null && Crowns != null && Crowns[0] != null) return;
                var v = new List<Vector3>(); var t = new List<int>();
                Prism(v, t, 0f, 3.8f, 0.42f, 0.26f, 6);
                Trunk = Flat("Tree Trunk", v, t);
                v.Clear(); t.Clear();
                Prism(v, t, 0f, 2.4f, 0.32f, 0.22f, 5);
                PineTrunk = Flat("Pine Trunk", v, t);
                v.Clear(); t.Clear();
                Cone(v, t, 1.3f, 4.6f, 2.7f, 7, 0f);
                Cone(v, t, 3.2f, 6.2f, 2.05f, 7, 0.4f);
                Cone(v, t, 5.0f, 8.0f, 1.35f, 6, 0.8f);
                PineTiers = Flat("Pine Tiers", v, t);
                Crowns = new Mesh[3];
                for (int k = 0; k < Crowns.Length; k++)
                {
                    v.Clear(); t.Clear();
                    Ico(v, t, k);
                    Crowns[k] = Flat("Tree Crown", v, t);
                }
                PalmTrunks = new Mesh[2];
                PalmLeaves = new Mesh[2];
                for (int k = 0; k < 2; k++)
                {
                    float bend = k == 0 ? 1.4f : 2.6f, height = k == 0 ? 9f : 8f;
                    var pts = new Vector3[5];
                    for (int i = 0; i < pts.Length; i++)
                    {
                        float f = i / (pts.Length - 1f);
                        pts[i] = new Vector3(bend * f * f, height * f, 0f);
                    }
                    v.Clear(); t.Clear();
                    for (int i = 0; i < pts.Length - 1; i++)
                        Segment(v, t, pts[i], pts[i + 1], 0.4f - 0.06f * i, 0.36f - 0.06f * i, 5);
                    PalmTrunks[k] = Flat("Palm Trunk", v, t);
                    v.Clear(); t.Clear();
                    for (int f = 0; f < 7; f++)
                        Frond(v, t, pts[^1], (f + 0.3f * Hash(f, k)) / 7f * Mathf.PI * 2f, 3.8f + 0.8f * Hash(k, f), 2f + 0.8f * Hash(f + 9, k), 0.75f);
                    PalmLeaves[k] = Flat("Palm Leaves", v, t);
                }
            }

            // A tapered tube from a to b.
            static void Segment(List<Vector3> v, List<int> t, Vector3 a, Vector3 b, float r0, float r1, int sides)
            {
                Vector3 up = (b - a).normalized;
                Vector3 side = Vector3.Cross(up, Vector3.forward).normalized, fwd = Vector3.Cross(side, up);
                Vector3 mid = (a + b) * 0.5f;
                for (int i = 0; i < sides; i++)
                {
                    float u = i / (float)sides * Mathf.PI * 2f, w = (i + 1) / (float)sides * Mathf.PI * 2f;
                    Vector3 du = side * Mathf.Cos(u) + fwd * Mathf.Sin(u), dw = side * Mathf.Cos(w) + fwd * Mathf.Sin(w);
                    Tri(v, t, a + du * r0, a + dw * r0, b + dw * r1, mid);
                    Tri(v, t, a + du * r0, b + dw * r1, b + du * r1, mid);
                }
            }

            // A drooping, V-folded palm frond. Its material is double sided, so winding does not matter.
            static void Frond(List<Vector3> v, List<int> t, Vector3 top, float angle, float length, float droop, float width)
            {
                const int steps = 4;
                var dir = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                var across = new Vector3(-dir.z, 0f, dir.x);
                Vector3 pl = top, pm = top, pr = top;
                for (int s = 1; s <= steps; s++)
                {
                    float f = s / (float)steps;
                    float y = length * 0.25f * f - droop * f * f;
                    float w = width * (Mathf.Sin(Mathf.PI * Mathf.Min(1f, f * 1.1f)) * 0.9f + 0.1f) * (1f - f * 0.6f);
                    Vector3 c = top + dir * (length * f) + Vector3.up * y;
                    Vector3 l = c + across * w - Vector3.up * 0.15f * w, m = c + Vector3.up * 0.12f, r = c - across * w - Vector3.up * 0.15f * w;
                    Tri(v, t, pl, l, m, top + Vector3.down);
                    Tri(v, t, pl, m, pm, top + Vector3.down);
                    Tri(v, t, pm, m, r, top + Vector3.down);
                    Tri(v, t, pm, r, pr, top + Vector3.down);
                    pl = l; pm = m; pr = r;
                }
            }

            static float Hash(int a, int b)
            {
                float s = Mathf.Sin(a * 12.9898f + b * 78.233f) * 43758.5453f;
                return s - Mathf.Floor(s);
            }

            // Triangle facing away from ref.
            static void Tri(List<Vector3> v, List<int> t, Vector3 a, Vector3 b, Vector3 c, Vector3 inside)
            {
                var n = Vector3.Cross(b - a, c - a);
                if (n.sqrMagnitude < 1e-8f) return;
                if (Vector3.Dot(n, (a + b + c) / 3f - inside) < 0f) (b, c) = (c, b);
                int i = v.Count;
                v.Add(a); v.Add(b); v.Add(c);
                t.Add(i); t.Add(i + 1); t.Add(i + 2);
            }

            static void Prism(List<Vector3> v, List<int> t, float y0, float y1, float r0, float r1, int sides)
            {
                for (int i = 0; i < sides; i++)
                {
                    float a = i / (float)sides * Mathf.PI * 2f, b = (i + 1) / (float)sides * Mathf.PI * 2f;
                    var p0 = new Vector3(Mathf.Cos(a) * r0, y0, Mathf.Sin(a) * r0);
                    var p1 = new Vector3(Mathf.Cos(b) * r0, y0, Mathf.Sin(b) * r0);
                    var q0 = new Vector3(Mathf.Cos(a) * r1, y1, Mathf.Sin(a) * r1);
                    var q1 = new Vector3(Mathf.Cos(b) * r1, y1, Mathf.Sin(b) * r1);
                    var mid = new Vector3(0f, (y0 + y1) * 0.5f, 0f);
                    Tri(v, t, p0, p1, q1, mid);
                    Tri(v, t, p0, q1, q0, mid);
                }
            }

            static void Cone(List<Vector3> v, List<int> t, float y0, float y1, float r, int sides, float twist)
            {
                var apex = new Vector3(0f, y1, 0f);
                var axis = new Vector3(0f, y0 + (y1 - y0) * 0.3f, 0f);
                var under = new Vector3(0f, y0 + 1f, 0f);
                for (int i = 0; i < sides; i++)
                {
                    float a = (i + twist) / sides * Mathf.PI * 2f, b = (i + 1 + twist) / sides * Mathf.PI * 2f;
                    float ra = r * (0.88f + 0.24f * Hash(i, sides)), rb = r * (0.88f + 0.24f * Hash((i + 1) % sides, sides));
                    var p0 = new Vector3(Mathf.Cos(a) * ra, y0 - 0.25f * Hash(i, 7), Mathf.Sin(a) * ra);
                    var p1 = new Vector3(Mathf.Cos(b) * rb, y0 - 0.25f * Hash((i + 1) % sides, 7), Mathf.Sin(b) * rb);
                    Tri(v, t, p0, p1, apex, axis);
                    Tri(v, t, p0, p1, new Vector3(0f, y0, 0f), under);
                }
            }

            static readonly int[] IcoFaces =
            {
                0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8,
                3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1,
            };

            static void Ico(List<Vector3> v, List<int> t, int variant)
            {
                float g = (1f + Mathf.Sqrt(5f)) * 0.5f;
                var p = new[]
                {
                    new Vector3(-1, g, 0), new Vector3(1, g, 0), new Vector3(-1, -g, 0), new Vector3(1, -g, 0),
                    new Vector3(0, -1, g), new Vector3(0, 1, g), new Vector3(0, -1, -g), new Vector3(0, 1, -g),
                    new Vector3(g, 0, -1), new Vector3(g, 0, 1), new Vector3(-g, 0, -1), new Vector3(-g, 0, 1),
                };
                for (int i = 0; i < p.Length; i++)
                {
                    var n = p[i].normalized;
                    float lump = 0.85f + 0.3f * Hash(i, variant + 3);
                    if (n.y < -0.5f) lump *= 0.75f; // flatter underside
                    p[i] = n * lump;
                }
                for (int f = 0; f < IcoFaces.Length; f += 3)
                    Tri(v, t, p[IcoFaces[f]], p[IcoFaces[f + 1]], p[IcoFaces[f + 2]], Vector3.zero);
            }

            static Mesh Flat(string name, List<Vector3> v, List<int> t)
            {
                var m = new Mesh { name = name };
                m.SetVertices(v);
                m.SetTriangles(t, 0);
                m.RecalculateNormals();
                m.RecalculateBounds();
                return m;
            }
        }
    }
}
