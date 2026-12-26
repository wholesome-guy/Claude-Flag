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
        readonly List<List<Vector3>> arcs = new();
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
            if (used >= arcs.Count) arcs.Add(new List<Vector3>(Samples));
            var a = arcs[used++];
            a.Clear();
            // Resample to a fixed count so neighbouring arcs line up point for point.
            for (int j = 0; j < Samples; j++)
            {
                float f = j / (float)(Samples - 1) * (trace.Count - 1);
                int i0 = Mathf.FloorToInt(f), i1 = Mathf.Min(i0 + 1, trace.Count - 1);
                a.Add(Vector3.Lerp(trace[i0], trace[i1], f - i0));
            }
            return trace[trace.Count - 1];
        }

        /// <summary>Build and show the sheet from the arcs added since <see cref="Begin"/>.</summary>
        public void End()
        {
            if (used == 0) { Hide(); return; }
            verts.Clear(); cols.Clear(); tris.Clear();
            int columns;
            if (used == 1)
            {
                // A flat ribbon, edge-on to nothing: it lies across the line of flight.
                columns = 3;
                var a = arcs[0];
                for (int j = 0; j < Samples; j++)
                {
                    Vector3 d = Ballistics.Flat(a[Mathf.Min(j + 1, Samples - 1)] - a[Mathf.Max(j - 1, 0)]);
                    Vector3 side = Vector3.Cross(Vector3.up, d.sqrMagnitude > 0.001f ? d : Vector3.forward);
                    float al = AlongAlpha(j);
                    Add(a[j] - side * RibbonHalf, 0f);
                    Add(a[j], al * 1.4f);
                    Add(a[j] + side * RibbonHalf, 0f);
                }
            }
            else
            {
                // Feather strip, every gun's arc, feather strip: one surface, soft at both ends of the battery.
                columns = used + 2;
                for (int j = 0; j < Samples; j++)
                {
                    float al = AlongAlpha(j);
                    Vector3 first = arcs[0][j], last = arcs[used - 1][j];
                    Vector3 across = Ballistics.Flat(last - first);
                    if (across.sqrMagnitude < 0.001f) across = Vector3.right;
                    Add(first - across * Feather, 0f);
                    for (int i = 0; i < used; i++) Add(arcs[i][j], al);
                    Add(last + across * Feather, 0f);
                }
            }
            for (int j = 1; j < Samples; j++)
            {
                int b = (j - 1) * columns, n = j * columns;
                for (int c = 0; c < columns - 1; c++)
                {
                    tris.Add(b + c); tris.Add(b + c + 1); tris.Add(n + c + 1);
                    tris.Add(b + c); tris.Add(n + c + 1); tris.Add(n + c);
                }
            }
            mesh.Clear();
            mesh.SetVertices(verts);
            mesh.SetColors(cols);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            mr.enabled = true;
        }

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
