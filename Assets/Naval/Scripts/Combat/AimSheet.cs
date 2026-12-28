using System.Collections.Generic;
using UnityEngine;

namespace Naval
{
    /// <summary>
    /// The aim preview as one soft, see-through sheet (playtest 10): the flight paths of every gun in a
    /// battery are joined into a single curved surface, feathered at the edges, instead of a tube per gun.
    /// A single gun (or the mortar) gets a thin flat ribbon. Built in world space every frame it shows.
    /// </summary>
    public class AimSheet : MonoBehaviour
    {
        const int Samples = 40;
        const float Feather = 0.9f, RibbonHalf = 0.7f, Alpha = 0.24f;

        Mesh mesh;
        MeshRenderer mr;
        // Each arc's whole flight, one point per trace step (the same step for every gun), so point k of every arc is the
        // same moment of flight. The sheet is sampled by that moment, not by each arc's own length: in a wave trough one
        // ball can hit the slope ahead after a few metres while its neighbour flies 150 m, and stretching both over the
        // same 40 rows pulled the sheet into long torn triangles.
        readonly List<List<Vector3>> arcs = new();
        readonly List<int> rowOf = new();
        int used;
        readonly List<Vector3> verts = new();
        readonly List<Color> cols = new();
        readonly List<int> tris = new();
        static readonly List<Vector3> trace = new();

        public static AimSheet Create(string name)
        {
            var go = new GameObject(name);
            var s = go.AddComponent<AimSheet>();
            s.mesh = new Mesh { name = name };
            s.mesh.MarkDynamic();
            go.AddComponent<MeshFilter>().sharedMesh = s.mesh;
            s.mr = go.AddComponent<MeshRenderer>();
            s.mr.sharedMaterial = FX.LineMaterial;
            s.mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            s.mr.receiveShadows = false;
            s.mr.enabled = false;
            return s;
        }

        void OnDestroy() { if (mesh) Destroy(mesh); }

        public void Hide() { if (mr) mr.enabled = false; used = 0; }

        /// <summary>Start a new frame's set of arcs.</summary>
        public void Begin() { used = 0; }

        /// <summary>Trace one shot's flight (until it meets the water) and add it to the sheet; returns the splash point.</summary>
        public Vector3 AddArc(Vector3 from, Vector3 v)
        {
            trace.Clear();
            Vector3 p = from;
            const float step = 0.08f;
            for (int i = 0; i < 160; i++)
            {
                trace.Add(p);
                v += Ballistics.G * step * Vector3.down;
                p += v * step;
                if (p.y < OceanWaves.HeightAt(p)) { trace.Add(p); break; }
            }
            if (used >= arcs.Count) arcs.Add(new List<Vector3>(161));
            var a = arcs[used++];
            a.Clear();
            a.AddRange(trace);
            return trace[trace.Count - 1];
        }

        /// <summary>Build and show the sheet from the arcs added since <see cref="Begin"/>.</summary>
        public void End()
        {
            if (used == 0) { Hide(); return; }
            verts.Clear(); cols.Clear(); tris.Clear();

            // Rows are moments of flight, from the muzzle to the longest flight's splash.
            int longest = 2;
            for (int i = 0; i < used; i++) longest = Mathf.Max(longest, arcs[i].Count);
            rowOf.Clear();
            for (int j = 0; j < Samples; j++) rowOf.Add(Mathf.RoundToInt(j / (float)(Samples - 1) * (longest - 1)));

            int columns;
            if (used == 1)
            {
                // A flat ribbon, edge-on to nothing: it lies across the line of flight.
                columns = 3;
                for (int j = 0; j < Samples; j++)
                {
                    Vector3 c = At(0, j);
                    Vector3 d = Ballistics.Flat(At(0, Mathf.Min(j + 1, Samples - 1)) - At(0, Mathf.Max(j - 1, 0)));
                    Vector3 side = Vector3.Cross(Vector3.up, d.sqrMagnitude > 0.001f ? d : Vector3.forward);
                    float al = AlongAlpha(j);
                    Add(c - side * RibbonHalf, 0f);
                    Add(c, al * 1.4f);
                    Add(c + side * RibbonHalf, 0f);
                }
            }
            else
            {
                // Feather strip, every gun's arc, feather strip: one surface, soft at both ends of the battery.
                columns = used + 2;
                for (int j = 0; j < Samples; j++)
                {
                    float al = AlongAlpha(j);
                    Vector3 first = At(0, j), last = At(used - 1, j);
                    Vector3 across = Ballistics.Flat(last - first);
                    if (across.sqrMagnitude < 0.001f) across = Vector3.right;   // the soft edge is as wide as the battery's own spread, as before
                    Add(first - across * Feather, 0f);
                    for (int i = 0; i < used; i++) Add(At(i, j), al);
                    Add(last + across * Feather, 0f);
                }
            }
            for (int j = 1; j < Samples; j++)
            {
                int b = (j - 1) * columns, n = j * columns;
                for (int c = 0; c < columns - 1; c++)
                {
                    // Only join two neighbours while both shots are still flying: once one has hit the water the
                    // sheet ends there between them instead of stretching from its splash to the other's flight.
                    if (!Flying(ArcOfColumn(c, columns), j) || !Flying(ArcOfColumn(c + 1, columns), j)) continue;
                    tris.Add(b + c); tris.Add(b + c + 1); tris.Add(n + c + 1);
                    tris.Add(b + c); tris.Add(n + c + 1); tris.Add(n + c);
                }
            }
            mesh.Clear();
            mesh.SetVertices(verts);
            mesh.SetColors(cols);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            mr.enabled = tris.Count > 0;
        }

        /// <summary>Arc <paramref name="i"/> at row <paramref name="j"/>; a shot that has landed stays at its splash.</summary>
        Vector3 At(int i, int j)
        {
            var a = arcs[i];
            return a[Mathf.Min(rowOf[j], a.Count - 1)];
        }

        /// <summary>Was arc <paramref name="i"/> still in the air at the previous row (so row j belongs to its flight)?</summary>
        bool Flying(int i, int j) => rowOf[j - 1] < arcs[i].Count - 1;

        /// <summary>Which arc a column draws: the single ribbon's three columns and the two feather strips use their neighbour's.</summary>
        int ArcOfColumn(int c, int columns) => used == 1 ? 0 : Mathf.Clamp(c - 1, 0, used - 1);

        /// <summary>Faint at the muzzle, strongest through the middle of the flight, easing off at the splash.</summary>
        static float AlongAlpha(int j)
        {
            float t = j / (float)(Samples - 1);
            return Alpha * Mathf.Clamp01(t * 8f) * Mathf.Lerp(1f, 0.55f, t);
        }

        void Add(Vector3 p, float a)
        {
            verts.Add(p);
            cols.Add(new Color(1f, 1f, 1f, a));
        }
    }
}
