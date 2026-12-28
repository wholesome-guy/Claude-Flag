using System.Collections.Generic;
using UnityEngine;

namespace Naval
{
    /// <summary>
    /// Cheap stand-ins for Unity's built-in shapes on the Low model quality: the built-in sphere is 768 triangles
    /// and the capsule 832, however small they are drawn.
    /// </summary>
    public static class LowPrimitives
    {
        static readonly Dictionary<PrimitiveType, Mesh> made = new();

        /// <summary>On Low, gives a fresh primitive a mesh of the same size with far fewer triangles.</summary>
        public static void Swap(GameObject go, PrimitiveType type)
        {
            if (!ModelQuality.Low || type is not (PrimitiveType.Sphere or PrimitiveType.Cylinder or PrimitiveType.Capsule)) return;
            if (!made.TryGetValue(type, out var m) || m == null) made[type] = m = Make(type);
            go.GetComponent<MeshFilter>().sharedMesh = m;
        }

        static Mesh Make(PrimitiveType type)
        {
            // (radius, height) rings, bottom to top.
            var rings = type switch
            {
                PrimitiveType.Sphere => new[] { (0f, -0.5f), (0.29f, -0.41f), (0.48f, -0.15f), (0.48f, 0.15f), (0.29f, 0.41f), (0f, 0.5f) },
                PrimitiveType.Capsule => new[] { (0f, -1f), (0.35f, -0.85f), (0.5f, -0.5f), (0.5f, 0.5f), (0.35f, 0.85f), (0f, 1f) },
                _ => new[] { (0f, -1f), (0.5f, -1f), (0.5f, -1f), (0.5f, 1f), (0.5f, 1f), (0f, 1f) },
            };
            const int n = 8;
            var v = new List<Vector3>();
            var t = new List<int>();
            foreach (var (r, y) in rings)
                for (int i = 0; i < n; i++)
                {
                    float a = i * Mathf.PI * 2f / n;
                    v.Add(new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r));
                }
            for (int k = 0; k < rings.Length - 1; k++)
            {
                if (rings[k].Equals(rings[k + 1])) continue;   // a hard edge: two rings in one place
                for (int i = 0; i < n; i++)
                {
                    int a = k * n + i, b = k * n + (i + 1) % n, c = a + n, d = b + n;
                    if (rings[k].Item1 > 0f) { t.Add(a); t.Add(d); t.Add(b); }
                    if (rings[k + 1].Item1 > 0f) { t.Add(a); t.Add(c); t.Add(d); }
                }
            }
            var m = new Mesh { name = "Low " + type };
            m.SetVertices(v);
            m.SetTriangles(t, 0);
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }
    }
}
