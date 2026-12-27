using System.Collections.Generic;
using UnityEngine;

namespace Naval
{
    /// <summary>
    /// Sail emblems built in code for the nations that have no carved emblem in the ship kit:
    /// chunky animal silhouettes made of circles, ellipses, triangles and thick strokes, in the same
    /// unit square as the kit emblems (x and y from -0.5 to 0.5, facing right). Layer "emblem" is the
    /// silhouette in the nation's colour, "sail" cuts details (eyes, spots) back in sail colour and
    /// "emblem2" sits on top of those.
    /// </summary>
    public static class ProcEmblems
    {
        static readonly Dictionary<string, (Mesh mesh, string[] slots)> cache = new();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => cache.Clear();

        class Layers
        {
            public readonly List<Vector3> v = new();
            public readonly List<int>[] t = { new(), new(), new() };   // emblem, sail, emblem2

            void Tri(int layer, Vector2 a, Vector2 b, Vector2 c)
            {
                int i = v.Count;
                v.Add(a); v.Add(b); v.Add(c);
                t[layer].Add(i); t[layer].Add(i + 1); t[layer].Add(i + 2);
            }

            public void Ellipse(int layer, float cx, float cy, float rx, float ry, float rotDeg = 0f, int n = 22)
            {
                var c = new Vector2(cx, cy);
                float r = rotDeg * Mathf.Deg2Rad, cr = Mathf.Cos(r), sr = Mathf.Sin(r);
                Vector2 P(int k)
                {
                    float a = k / (float)n * Mathf.PI * 2f;
                    float x = Mathf.Cos(a) * rx, y = Mathf.Sin(a) * ry;
                    return c + new Vector2(x * cr - y * sr, x * sr + y * cr);
                }
                for (int k = 0; k < n; k++) Tri(layer, c, P(k), P(k + 1));
            }

            public void Circle(int layer, float cx, float cy, float r) => Ellipse(layer, cx, cy, r, r);

            public void Triangle(int layer, float ax, float ay, float bx, float by, float cx, float cy) =>
                Tri(layer, new Vector2(ax, ay), new Vector2(bx, by), new Vector2(cx, cy));

            /// <summary>A thick stroke from a to b with round ends.</summary>
            public void Line(int layer, float ax, float ay, float bx, float by, float w)
            {
                var a = new Vector2(ax, ay); var b = new Vector2(bx, by);
                var d = b - a;
                if (d.sqrMagnitude < 1e-6f) return;
                var n = new Vector2(-d.y, d.x).normalized * w * 0.5f;
                Tri(layer, a - n, a + n, b + n);
                Tri(layer, a - n, b + n, b - n);
                Circle(layer, ax, ay, w * 0.5f);
                Circle(layer, bx, by, w * 0.5f);
            }

            /// <summary>A stroke through several points.</summary>
            public void Path(int layer, float w, params float[] xy)
            {
                for (int i = 0; i + 3 < xy.Length; i += 2) Line(layer, xy[i], xy[i + 1], xy[i + 2], xy[i + 3], w);
            }

            /// <summary>The top half of an ellipse (a dome).</summary>
            public void Dome(int layer, float cx, float cy, float rx, float ry, int n = 18)
            {
                var c = new Vector2(cx, cy);
                for (int k = 0; k < n; k++)
                {
                    float a0 = k / (float)n * Mathf.PI, a1 = (k + 1) / (float)n * Mathf.PI;
                    Tri(layer, c, c + new Vector2(Mathf.Cos(a1) * rx, Mathf.Sin(a1) * ry), c + new Vector2(Mathf.Cos(a0) * rx, Mathf.Sin(a0) * ry));
                }
            }
        }

        const int E = 0, S = 1, E2 = 2;

        public static bool TryGet(string name, out Mesh mesh, out string[] slots)
        {
            mesh = null; slots = null;
            // A cached mesh can be gone (made in an earlier Play session in the editor): build it again.
            if (cache.TryGetValue(name, out var hit) && (hit.slots == null || hit.mesh != null)) { mesh = hit.mesh; slots = hit.slots; return mesh != null; }
            var L = new Layers();
            switch (name)
            {
                case "Crocodile": Crocodile(L); break;
                case "Bear": Bear(L); break;
                case "Deer": Deer(L); break;
                case "Tortoise": Tortoise(L); break;
                case "Cat": Cat(L); break;
                case "Crane": Crane(L); break;
                case "Leopard": Leopard(L); break;
                case "Spider": Spider(L); break;
                case "Elephant": Elephant(L); break;
                case "Giraffe": Giraffe(L); break;
                case "Scorpion": Scorpion(L); break;
                case "Peacock": Peacock(L); break;
                case "Crab": Crab(L); break;
                case "Shark": Shark(L); break;
                case "Dragon": Dragon(L); break;
                case "Penguin": Penguin(L); break;
                case "Whale": Whale(L); break;
                case "Dolphin": Dolphin(L); break;
                case "Narwhal": Narwhal(L); break;
                case "Sabertooth": Sabertooth(L); break;
                case "Octopus": Octopus(L); break;
                case "Pufferfish": Pufferfish(L); break;
                case "Skull": Skull(L); break;
                default: cache[name] = (null, null); return false;
            }
            var m = new Mesh { name = "Emblem " + name };
            m.SetVertices(L.v);
            var used = new List<string>();
            var subs = new List<List<int>>();
            string[] names = { "emblem", "sail", "emblem2" };
            for (int i = 0; i < 3; i++)
                if (L.t[i].Count > 0) { used.Add(names[i]); subs.Add(L.t[i]); }
            m.subMeshCount = subs.Count;
            for (int i = 0; i < subs.Count; i++) m.SetTriangles(subs[i], i);
            m.RecalculateBounds();
            mesh = m; slots = used.ToArray();
            cache[name] = (mesh, slots);
            return true;
        }

        static void Crocodile(Layers L)
        {
            L.Ellipse(E, -0.05f, -0.05f, 0.34f, 0.1f);
            L.Line(E, 0.18f, -0.01f, 0.47f, -0.05f, 0.11f);          // snout
            L.Line(E, 0.2f, -0.09f, 0.45f, -0.1f, 0.06f);            // jaw
            L.Triangle(E, -0.36f, 0.03f, -0.36f, -0.12f, -0.52f, -0.08f);   // tail
            foreach (float x in new[] { -0.22f, 0.12f })
            {
                L.Line(E, x, -0.1f, x - 0.06f, -0.24f, 0.05f);
                L.Line(E, x + 0.04f, -0.1f, x + 0.1f, -0.23f, 0.05f);
            }
            for (int i = 0; i < 5; i++)
            {
                float x = -0.3f + i * 0.11f;
                L.Triangle(E, x - 0.04f, 0.03f, x + 0.04f, 0.03f, x, 0.1f);   // back ridges
            }
            L.Circle(S, 0.2f, 0.06f, 0.035f);
            L.Circle(E2, 0.21f, 0.06f, 0.015f);
            for (int i = 0; i < 4; i++) L.Triangle(S, 0.26f + i * 0.05f, -0.06f, 0.29f + i * 0.05f, -0.06f, 0.275f + i * 0.05f, -0.1f);
        }

        static void Bear(Layers L)
        {
            L.Circle(E, -0.2f, 0.24f, 0.11f);
            L.Circle(E, 0.2f, 0.24f, 0.11f);
            L.Circle(S, -0.2f, 0.24f, 0.05f);
            L.Circle(S, 0.2f, 0.24f, 0.05f);
            L.Ellipse(E, 0f, -0.02f, 0.3f, 0.28f);
            L.Ellipse(S, 0f, -0.13f, 0.14f, 0.1f);
            L.Ellipse(E2, 0f, -0.08f, 0.06f, 0.04f);
            L.Line(E2, 0f, -0.1f, 0f, -0.17f, 0.02f);
            L.Circle(S, -0.11f, 0.06f, 0.04f);
            L.Circle(S, 0.11f, 0.06f, 0.04f);
            L.Circle(E2, -0.11f, 0.06f, 0.018f);
            L.Circle(E2, 0.11f, 0.06f, 0.018f);
        }

        static void Deer(Layers L)
        {
            L.Ellipse(E, 0f, -0.12f, 0.13f, 0.22f);
            L.Ellipse(E, 0f, -0.3f, 0.08f, 0.1f);
            L.Triangle(E, -0.1f, 0.02f, -0.3f, 0.06f, -0.12f, -0.07f);   // ears
            L.Triangle(E, 0.1f, 0.02f, 0.3f, 0.06f, 0.12f, -0.07f);
            foreach (float s in new[] { -1f, 1f })
            {
                L.Path(E, 0.045f, s * 0.05f, 0.06f, s * 0.16f, 0.24f, s * 0.24f, 0.42f);
                L.Line(E, s * 0.16f, 0.24f, s * 0.32f, 0.3f, 0.04f);
                L.Line(E, s * 0.2f, 0.33f, s * 0.14f, 0.46f, 0.035f);
                L.Line(E, s * 0.11f, 0.15f, s * 0.02f, 0.28f, 0.035f);
            }
            L.Circle(S, -0.06f, -0.06f, 0.03f);
            L.Circle(S, 0.06f, -0.06f, 0.03f);
            L.Ellipse(E2, 0f, -0.36f, 0.04f, 0.03f);
        }

        static void Tortoise(Layers L)
        {
            L.Dome(E, -0.03f, -0.12f, 0.36f, 0.32f);
            L.Line(E, -0.42f, -0.14f, 0.36f, -0.14f, 0.06f);
            L.Circle(E, 0.4f, -0.04f, 0.09f);
            L.Line(E, 0.3f, -0.1f, 0.38f, -0.04f, 0.08f);
            foreach (float x in new[] { -0.26f, 0.18f }) L.Ellipse(E, x, -0.22f, 0.07f, 0.06f);
            L.Triangle(E, -0.38f, -0.12f, -0.38f, -0.18f, -0.5f, -0.16f);
            // Shell plates.
            L.Ellipse(S, -0.03f, 0.03f, 0.09f, 0.08f, 0f, 6);
            L.Ellipse(S, -0.2f, -0.03f, 0.07f, 0.06f, 0f, 6);
            L.Ellipse(S, 0.14f, -0.03f, 0.07f, 0.06f, 0f, 6);
            L.Ellipse(S, -0.03f, 0.13f, 0.06f, 0.035f, 0f, 6);
            L.Circle(S, 0.43f, -0.01f, 0.02f);
        }

        static void Cat(Layers L)
        {
            L.Triangle(E, -0.27f, 0.02f, -0.23f, 0.42f, -0.04f, 0.18f);
            L.Triangle(E, 0.27f, 0.02f, 0.23f, 0.42f, 0.04f, 0.18f);
            L.Triangle(S, -0.22f, 0.12f, -0.21f, 0.32f, -0.1f, 0.2f);
            L.Triangle(S, 0.22f, 0.12f, 0.21f, 0.32f, 0.1f, 0.2f);
            L.Ellipse(E, 0f, -0.04f, 0.3f, 0.26f);
            L.Ellipse(S, -0.11f, 0.02f, 0.06f, 0.075f);
            L.Ellipse(S, 0.11f, 0.02f, 0.06f, 0.075f);
            L.Ellipse(E2, -0.11f, 0.02f, 0.018f, 0.06f);
            L.Ellipse(E2, 0.11f, 0.02f, 0.018f, 0.06f);
            L.Triangle(S, -0.04f, -0.09f, 0.04f, -0.09f, 0f, -0.14f);
            foreach (float s in new[] { -1f, 1f })
            {
                L.Line(E, s * 0.2f, -0.12f, s * 0.46f, -0.08f, 0.018f);
                L.Line(E, s * 0.2f, -0.16f, s * 0.46f, -0.19f, 0.018f);
            }
        }

        static void Crane(Layers L)
        {
            L.Ellipse(E, -0.08f, -0.06f, 0.22f, 0.11f, 15f);
            L.Triangle(E, -0.2f, 0f, 0.08f, 0.02f, -0.36f, 0.3f);    // raised wing
            L.Triangle(E, -0.28f, -0.1f, -0.28f, -0.02f, -0.48f, -0.14f);   // tail
            L.Path(E, 0.05f, 0.08f, 0f, 0.16f, 0.14f, 0.2f, 0.3f);    // neck
            L.Circle(E, 0.22f, 0.33f, 0.06f);
            L.Triangle(E, 0.25f, 0.36f, 0.25f, 0.3f, 0.47f, 0.31f);  // beak
            L.Circle(S, 0.22f, 0.38f, 0.025f);                       // the red crown, in sail colour
            L.Line(E, -0.06f, -0.15f, -0.02f, -0.48f, 0.025f);
            L.Line(E, 0f, -0.14f, 0.06f, -0.48f, 0.025f);
            L.Circle(S, 0.235f, 0.335f, 0.012f);
        }

        static void Leopard(Layers L)
        {
            L.Circle(E, -0.2f, 0.2f, 0.09f);
            L.Circle(E, 0.2f, 0.2f, 0.09f);
            L.Ellipse(E, 0f, -0.04f, 0.3f, 0.27f);
            L.Ellipse(S, 0f, -0.15f, 0.12f, 0.08f);
            L.Triangle(E2, -0.05f, -0.09f, 0.05f, -0.09f, 0f, -0.14f);
            L.Ellipse(S, -0.11f, 0.03f, 0.055f, 0.045f, 20f);
            L.Ellipse(S, 0.11f, 0.03f, 0.055f, 0.045f, -20f);
            L.Circle(E2, -0.11f, 0.03f, 0.022f);
            L.Circle(E2, 0.11f, 0.03f, 0.022f);
            // Rosettes.
            float[] spots = { -0.2f, 0.12f, 0.2f, 0.12f, 0f, 0.18f, -0.24f, -0.06f, 0.24f, -0.06f, -0.15f, -0.18f, 0.15f, -0.18f };
            for (int i = 0; i < spots.Length; i += 2) L.Circle(S, spots[i], spots[i + 1], 0.028f);
        }

        static void Spider(Layers L)
        {
            foreach (float s in new[] { -1f, 1f })
                for (int i = 0; i < 4; i++)
                {
                    float y0 = 0.05f - i * 0.07f;
                    float kx = s * (0.22f + i * 0.02f), ky = 0.2f - i * 0.12f;
                    float fx = s * (0.44f - i * 0.02f), fy = -0.05f - i * 0.12f;
                    L.Path(E, 0.03f, s * 0.08f, y0, kx, ky, fx, fy);
                }
            L.Ellipse(E, 0f, -0.12f, 0.15f, 0.19f);
            L.Circle(E, 0f, 0.13f, 0.1f);
            L.Circle(S, -0.04f, 0.15f, 0.022f);
            L.Circle(S, 0.04f, 0.15f, 0.022f);
            L.Circle(S, -0.02f, 0.2f, 0.014f);
            L.Circle(S, 0.02f, 0.2f, 0.014f);
            // The hourglass on its back.
            L.Triangle(S, -0.06f, -0.04f, 0.06f, -0.04f, 0f, -0.12f);
            L.Triangle(S, -0.06f, -0.2f, 0.06f, -0.2f, 0f, -0.12f);
        }

        static void Elephant(Layers L)
        {
            L.Ellipse(E, -0.2f, 0.04f, 0.17f, 0.24f, -10f);           // ear
            L.Circle(E, 0.06f, 0.06f, 0.21f);
            L.Path(E, 0.1f, 0.16f, -0.06f, 0.2f, -0.24f, 0.17f, -0.4f, 0.08f, -0.45f);   // trunk
            L.Ellipse(S, -0.2f, 0.04f, 0.1f, 0.16f, -10f);
            L.Triangle(S, 0.04f, -0.12f, 0.1f, -0.1f, -0.02f, -0.28f);   // tusk
            L.Circle(S, 0.13f, 0.1f, 0.03f);
            L.Circle(E2, 0.135f, 0.1f, 0.013f);
        }

        static void Giraffe(Layers L)
        {
            L.Ellipse(E, -0.14f, -0.42f, 0.26f, 0.12f);
            L.Line(E, -0.06f, -0.38f, 0.13f, 0.24f, 0.13f);           // neck
            L.Ellipse(E, 0.22f, 0.29f, 0.12f, 0.065f, -20f);          // head
            L.Line(E, 0.13f, 0.32f, 0.11f, 0.45f, 0.025f);            // ossicones
            L.Line(E, 0.19f, 0.34f, 0.19f, 0.47f, 0.025f);
            L.Circle(E, 0.11f, 0.46f, 0.025f);
            L.Circle(E, 0.19f, 0.48f, 0.025f);
            L.Triangle(E, 0.1f, 0.3f, 0.02f, 0.36f, 0.11f, 0.25f);    // ear
            L.Circle(S, 0.2f, 0.31f, 0.02f);
            float[] spots = { -0.02f, -0.24f, 0.04f, -0.06f, 0.09f, 0.1f, -0.08f, -0.42f, -0.24f, -0.44f, 0.05f, -0.44f };
            for (int i = 0; i < spots.Length; i += 2) L.Ellipse(S, spots[i], spots[i + 1], 0.035f, 0.028f, 30f, 6);
        }
        static void Scorpion(Layers L)
        {
            L.Ellipse(E, 0f, -0.12f, 0.11f, 0.17f);                                   // body
            L.Path(E, 0.07f, 0f, -0.26f, 0.0f, -0.36f, 0.12f, -0.4f, 0.24f, -0.3f, 0.28f, -0.12f, 0.22f, 0.04f);   // tail curling over
            L.Triangle(E, 0.17f, 0.04f, 0.28f, 0.06f, 0.2f, 0.16f);                    // sting
            foreach (float s in new[] { -1f, 1f })
            {
                L.Path(E, 0.05f, s * 0.08f, 0.02f, s * 0.2f, 0.16f, s * 0.24f, 0.3f);   // arm
                L.Ellipse(E, s * 0.26f, 0.36f, 0.06f, 0.08f, s * -15f);                  // pincer
                L.Triangle(S, s * 0.24f, 0.4f, s * 0.29f, 0.48f, s * 0.21f, 0.47f);
                for (int i = 0; i < 3; i++) L.Path(E, 0.025f, s * 0.08f, -0.08f - i * 0.07f, s * 0.2f, -0.05f - i * 0.1f, s * 0.26f, -0.12f - i * 0.1f);
            }
            for (int i = 0; i < 3; i++) L.Ellipse(S, 0f, -0.04f - i * 0.08f, 0.07f, 0.018f);
        }

        static void Peacock(Layers L)
        {
            for (int i = 0; i < 9; i++)
            {
                float a = Mathf.Lerp(25f, 155f, i / 8f) * Mathf.Deg2Rad;
                float x = Mathf.Cos(a) * 0.38f, y = -0.15f + Mathf.Sin(a) * 0.46f;
                L.Line(E, 0f, -0.15f, x, y, 0.025f);
                L.Ellipse(E, x, y, 0.07f, 0.09f, Mathf.Rad2Deg * a - 90f);
                L.Circle(S, x, y, 0.04f);
                L.Circle(E2, x, y, 0.018f);
            }
            L.Ellipse(E, 0f, -0.22f, 0.08f, 0.14f);
            L.Line(E, 0f, -0.12f, 0.02f, 0.05f, 0.05f);
            L.Circle(E, 0.03f, 0.08f, 0.045f);
            L.Triangle(E, 0.06f, 0.09f, 0.12f, 0.07f, 0.06f, 0.06f);
            for (int i = -1; i <= 1; i++) L.Line(E, 0.03f, 0.11f, 0.03f + i * 0.04f, 0.19f, 0.012f);
        }

        static void Crab(Layers L)
        {
            L.Ellipse(E, 0f, -0.06f, 0.26f, 0.17f);
            foreach (float s in new[] { -1f, 1f })
            {
                L.Path(E, 0.05f, s * 0.2f, 0.02f, s * 0.3f, 0.16f, s * 0.26f, 0.28f);
                L.Ellipse(E, s * 0.24f, 0.34f, 0.1f, 0.08f, s * 20f);
                L.Triangle(S, s * 0.2f, 0.36f, s * 0.3f, 0.42f, s * 0.16f, 0.45f);    // the open nip
                for (int i = 0; i < 3; i++) L.Path(E, 0.03f, s * 0.2f, -0.1f - i * 0.04f, s * (0.38f + i * 0.02f), -0.08f - i * 0.08f, s * (0.42f + i * 0.02f), -0.22f - i * 0.08f);
                L.Line(E, s * 0.06f, 0.08f, s * 0.08f, 0.18f, 0.02f);                    // eye stalk
                L.Circle(E2, s * 0.08f, 0.19f, 0.025f);
            }
            L.Ellipse(S, 0f, -0.06f, 0.14f, 0.07f);
        }

        static void Shark(Layers L)
        {
            L.Ellipse(E, -0.02f, 0f, 0.4f, 0.11f);
            L.Triangle(E, -0.06f, 0.08f, 0.06f, 0.08f, -0.06f, 0.3f);                  // dorsal fin
            L.Triangle(E, -0.36f, 0f, -0.52f, 0.2f, -0.46f, 0f);                        // tail, top lobe
            L.Triangle(E, -0.36f, 0f, -0.48f, -0.14f, -0.44f, 0f);
            L.Triangle(E, 0.04f, -0.06f, 0.14f, -0.06f, -0.04f, -0.22f);                 // pectoral
            L.Ellipse(S, 0.02f, -0.05f, 0.3f, 0.04f);                                     // pale belly
            L.Circle(E2, 0.27f, 0.03f, 0.018f);
            for (int i = 0; i < 3; i++) L.Line(E2, 0.17f - i * 0.03f, 0.04f, 0.15f - i * 0.03f, -0.04f, 0.008f);   // gills
            for (int i = 0; i < 4; i++) L.Triangle(S, 0.26f + i * 0.025f, -0.04f, 0.28f + i * 0.025f, -0.04f, 0.27f + i * 0.025f, -0.01f);
        }

        static void Dragon(Layers L)
        {
            // A coiled dragon head with wings behind it.
            foreach (float s in new[] { -1f, 1f })
            {
                L.Triangle(E, s * 0.06f, 0.05f, s * 0.46f, 0.4f, s * 0.36f, 0.06f);
                L.Triangle(E, s * 0.06f, 0.05f, s * 0.36f, 0.06f, s * 0.42f, -0.18f);
                L.Line(S, s * 0.08f, 0.05f, s * 0.44f, 0.38f, 0.02f);
                L.Line(S, s * 0.08f, 0.05f, s * 0.38f, -0.12f, 0.02f);
            }
            L.Path(E, 0.1f, 0f, -0.45f, -0.1f, -0.3f, 0.06f, -0.16f, 0f, 0.02f);           // neck
            L.Ellipse(E, 0f, 0.12f, 0.1f, 0.13f);
            L.Ellipse(E, 0f, 0.27f, 0.06f, 0.08f);                                          // snout
            L.Triangle(E, -0.06f, 0.16f, -0.16f, 0.36f, -0.02f, 0.2f);                       // horns
            L.Triangle(E, 0.06f, 0.16f, 0.16f, 0.36f, 0.02f, 0.2f);
            L.Circle(S, -0.04f, 0.14f, 0.022f); L.Circle(S, 0.04f, 0.14f, 0.022f);
            L.Triangle(S, -0.03f, 0.34f, 0.03f, 0.34f, 0f, 0.46f);                           // flame
        }

        static void Penguin(Layers L)
        {
            L.Ellipse(E, 0f, -0.08f, 0.18f, 0.3f);
            L.Circle(E, 0f, 0.26f, 0.12f);
            L.Ellipse(S, 0f, -0.1f, 0.12f, 0.24f);                                           // white front
            L.Ellipse(S, -0.04f, 0.26f, 0.03f, 0.04f); L.Ellipse(S, 0.04f, 0.26f, 0.03f, 0.04f);
            L.Circle(E2, -0.04f, 0.26f, 0.014f); L.Circle(E2, 0.04f, 0.26f, 0.014f);
            L.Triangle(E2, -0.04f, 0.2f, 0.04f, 0.2f, 0f, 0.13f);                            // beak
            L.Ellipse(E, -0.2f, -0.06f, 0.05f, 0.18f, -18f); L.Ellipse(E, 0.2f, -0.06f, 0.05f, 0.18f, 18f);
            L.Ellipse(E2, -0.08f, -0.4f, 0.08f, 0.03f); L.Ellipse(E2, 0.08f, -0.4f, 0.08f, 0.03f);
        }

        static void Whale(Layers L)
        {
            L.Ellipse(E, 0.04f, -0.06f, 0.36f, 0.18f);
            L.Path(E, 0.1f, -0.28f, -0.06f, -0.4f, 0.06f, -0.44f, 0.14f);                   // tail stock
            L.Triangle(E, -0.44f, 0.12f, -0.58f, 0.24f, -0.42f, 0.24f);                      // flukes
            L.Triangle(E, -0.44f, 0.12f, -0.3f, 0.24f, -0.44f, 0.24f);
            L.Ellipse(S, 0.06f, -0.14f, 0.26f, 0.07f);                                        // pale belly
            for (int i = 0; i < 4; i++) L.Line(E2, -0.06f + i * 0.08f, -0.1f, 0.06f + i * 0.08f, -0.2f, 0.01f);
            L.Circle(E2, 0.26f, -0.02f, 0.02f);
            L.Path(S, 0.025f, 0.14f, 0.12f, 0.12f, 0.26f, 0.06f, 0.34f);                       // spout
            L.Path(S, 0.025f, 0.14f, 0.12f, 0.18f, 0.27f, 0.24f, 0.34f);
        }

        static void Dolphin(Layers L)
        {
            // Leaping in an arc.
            L.Path(E, 0.15f, -0.32f, -0.22f, -0.16f, 0.06f, 0.06f, 0.18f, 0.24f, 0.12f);
            L.Path(E, 0.06f, 0.24f, 0.12f, 0.36f, 0.06f);                                     // beak
            L.Triangle(E, -0.04f, 0.15f, -0.14f, 0.3f, 0.06f, 0.2f);                           // dorsal
            L.Triangle(E, -0.34f, -0.22f, -0.48f, -0.18f, -0.36f, -0.34f);                     // flukes
            L.Triangle(E, -0.34f, -0.22f, -0.24f, -0.38f, -0.36f, -0.34f);
            L.Path(S, 0.05f, -0.24f, -0.18f, -0.1f, 0.02f, 0.08f, 0.11f);                      // pale belly line
            L.Circle(E2, 0.2f, 0.15f, 0.017f);
        }

        static void Narwhal(Layers L)
        {
            L.Ellipse(E, -0.08f, -0.12f, 0.3f, 0.14f);
            L.Triangle(E, -0.36f, -0.12f, -0.5f, 0f, -0.48f, -0.24f);
            L.Triangle(S, 0.2f, -0.06f, 0.2f, -0.1f, 0.5f, 0.32f);                              // tusk
            for (int i = 0; i < 6; i++) { float t = i / 6f; L.Line(E2, 0.22f + t * 0.26f, -0.08f + t * 0.37f, 0.24f + t * 0.26f, -0.05f + t * 0.37f, 0.008f); }
            float[] spots = { -0.2f, -0.06f, -0.06f, -0.04f, 0.06f, -0.08f, -0.14f, -0.16f, 0f, -0.15f };
            for (int i = 0; i < spots.Length; i += 2) L.Circle(S, spots[i], spots[i + 1], 0.025f);
            L.Circle(E2, 0.14f, -0.1f, 0.016f);
        }

        static void Sabertooth(Layers L)
        {
            L.Triangle(E, -0.24f, 0.12f, -0.12f, 0.2f, -0.24f, 0.32f);
            L.Triangle(E, 0.24f, 0.12f, 0.12f, 0.2f, 0.24f, 0.32f);
            L.Ellipse(E, 0f, 0.02f, 0.28f, 0.24f);
            L.Ellipse(S, 0f, -0.1f, 0.14f, 0.09f);
            L.Triangle(S, -0.1f, -0.1f, -0.04f, -0.1f, -0.07f, -0.42f);                        // the sabres
            L.Triangle(S, 0.1f, -0.1f, 0.04f, -0.1f, 0.07f, -0.42f);
            L.Ellipse(S, -0.1f, 0.06f, 0.06f, 0.035f, 15f); L.Ellipse(S, 0.1f, 0.06f, 0.06f, 0.035f, -15f);
            L.Ellipse(E2, -0.1f, 0.06f, 0.016f, 0.03f); L.Ellipse(E2, 0.1f, 0.06f, 0.016f, 0.03f);
            L.Triangle(E2, -0.03f, -0.03f, 0.03f, -0.03f, 0f, -0.07f);
            for (int i = 0; i < 3; i++) { L.Line(E2, -0.26f, 0.06f - i * 0.06f, -0.17f, 0.04f - i * 0.05f, 0.015f); L.Line(E2, 0.26f, 0.06f - i * 0.06f, 0.17f, 0.04f - i * 0.05f, 0.015f); }
        }

        static void Octopus(Layers L)
        {
            L.Ellipse(E, 0f, 0.18f, 0.2f, 0.22f);
            for (int i = 0; i < 6; i++)
            {
                float x = -0.2f + i * 0.08f, s = i < 3 ? -1f : 1f;
                L.Path(E, 0.05f, x * 0.7f, 0.02f, x, -0.16f, x + s * 0.06f, -0.3f, x + s * 0.02f, -0.4f);
                L.Circle(S, x, -0.16f, 0.012f); L.Circle(S, x + s * 0.05f, -0.28f, 0.01f);
            }
            L.Ellipse(S, -0.08f, 0.14f, 0.05f, 0.06f); L.Ellipse(S, 0.08f, 0.14f, 0.05f, 0.06f);
            L.Ellipse(E2, -0.08f, 0.13f, 0.03f, 0.012f); L.Ellipse(E2, 0.08f, 0.13f, 0.03f, 0.012f);
        }

        static void Skull(Layers L)
        {
            L.Line(E, -0.36f, -0.36f, 0.36f, 0.12f, 0.09f);                                  // crossed bones
            L.Line(E, 0.36f, -0.36f, -0.36f, 0.12f, 0.09f);
            foreach (float x in new[] { -0.38f, 0.38f }) foreach (float y in new[] { -0.38f, 0.14f }) { L.Circle(E, x + 0.03f * Mathf.Sign(x), y, 0.045f); L.Circle(E, x - 0.02f * Mathf.Sign(x), y + 0.05f * Mathf.Sign(y + 0.1f), 0.045f); }
            L.Ellipse(E, 0f, 0.06f, 0.24f, 0.25f);
            L.Ellipse(E, 0f, -0.16f, 0.15f, 0.1f);                                            // jaw
            L.Ellipse(S, -0.09f, 0.04f, 0.07f, 0.08f); L.Ellipse(S, 0.09f, 0.04f, 0.07f, 0.08f);   // sockets
            L.Circle(E2, -0.09f, 0.03f, 0.025f); L.Circle(E2, 0.09f, 0.03f, 0.025f);               // the glow inside
            L.Triangle(S, -0.03f, -0.06f, 0.03f, -0.06f, 0f, -0.01f);
            for (int i = -2; i <= 2; i++) L.Line(S, i * 0.04f, -0.13f, i * 0.04f, -0.21f, 0.012f);
        }

        static void Pufferfish(Layers L)
        {
            for (int i = 0; i < 16; i++)
            {
                float a = i / 16f * Mathf.PI * 2f, c = Mathf.Cos(a), s = Mathf.Sin(a);
                L.Triangle(E, c * 0.22f - s * 0.04f, s * 0.22f + c * 0.04f, c * 0.22f + s * 0.04f, s * 0.22f - c * 0.04f, c * 0.36f, s * 0.36f);
            }
            L.Circle(E, 0f, 0f, 0.27f);
            L.Ellipse(S, 0f, -0.08f, 0.2f, 0.14f);
            L.Circle(S, 0.12f, 0.08f, 0.05f); L.Circle(E2, 0.13f, 0.08f, 0.025f);
            L.Ellipse(E2, 0.25f, -0.03f, 0.03f, 0.02f);
            L.Triangle(E, -0.26f, 0f, -0.42f, 0.12f, -0.42f, -0.12f);
        }
    }
}
