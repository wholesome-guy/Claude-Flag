using System.Collections.Generic;
using UnityEngine;

namespace Naval
{
    /// <summary>
    /// One continuous serpent body: a tube mesh rebuilt every frame through the segment transforms (head
    /// first), smoothed with a Catmull-Rom curve, thick behind the head and tapering to the tail. The top
    /// is the skin material and the belly the second material. Used by both Leviathans.
    /// </summary>
    public class SerpentBody : MonoBehaviour
    {
        const int Sub = 4;
        int Sides;

        List<Transform> segments;
        float[] radii;
        Mesh mesh;
        Vector3[] verts, norms, centres, fwd;
        float[] ringRadius;

        public static SerpentBody Create(Transform parent, List<Transform> segments, float[] radii, Material skin, Material belly)
        {
            var go = new GameObject("Body");
            go.transform.SetParent(parent, false);
            var body = go.AddComponent<SerpentBody>();
            body.segments = segments;
            body.radii = radii;
            go.AddComponent<MeshFilter>();
            go.AddComponent<MeshRenderer>().sharedMaterials = new[] { skin, belly };
            body.Build();
            return body;
        }

        int Rings => (segments.Count - 1) * Sub + 1;

        void Build()
        {
            Sides = ModelQuality.By(12, 16, 24);
            int rings = Rings, stride = Sides + 1;
            verts = new Vector3[rings * stride + 1];
            norms = new Vector3[verts.Length];
            centres = new Vector3[rings];
            fwd = new Vector3[rings];
            ringRadius = new float[rings];
            var top = new List<int>();
            var under = new List<int>();
            for (int r = 0; r + 1 < rings; r++)
                for (int s = 0; s < Sides; s++)
                {
                    int a = r * stride + s, b = a + 1, c = a + stride, d = c + 1;
                    // The ring runs counter-clockwise seen from the head, the tube heads tailwards.
                    float mid = (s + 0.5f) / Sides * Mathf.PI * 2f;
                    var list = Mathf.Sin(mid) < -0.4f ? under : top;
                    list.Add(a); list.Add(c); list.Add(b);
                    list.Add(b); list.Add(c); list.Add(d);
                }
            // Cap the tail with a point.
            int tip = verts.Length - 1, last = (rings - 1) * stride;
            for (int s = 0; s < Sides; s++) { top.Add(last + s); top.Add(tip); top.Add(last + s + 1); }

            mesh = new Mesh { name = "Serpent Body" };
            mesh.MarkDynamic();
            mesh.vertices = verts;
            mesh.subMeshCount = 2;
            mesh.SetTriangles(top, 0);
            mesh.SetTriangles(under, 1);
            GetComponent<MeshFilter>().sharedMesh = mesh;
            UpdateMesh();
        }

        void LateUpdate() => UpdateMesh();

        // The body mesh is ours alone: free it with the creature (a kraken makes one per tentacle strike).
        void OnDestroy() { if (mesh) Destroy(mesh); }

        Vector3 Local(int i) => transform.InverseTransformPoint(segments[Mathf.Clamp(i, 0, segments.Count - 1)].position);

        void UpdateMesh()
        {
            if (mesh == null || segments == null) return;
            int n = segments.Count, rings = Rings, stride = Sides + 1;
            for (int k = 0; k < rings; k++)
            {
                int i = Mathf.Min(k / Sub, n - 2);
                float f = (k - i * Sub) / (float)Sub;
                Vector3 p0 = i == 0 ? Local(0) * 2f - Local(1) : Local(i - 1);
                Vector3 p1 = Local(i), p2 = Local(i + 1);
                Vector3 p3 = i + 2 < n ? Local(i + 2) : p2 * 2f - p1;
                centres[k] = CatmullRom(p0, p1, p2, p3, f);
                ringRadius[k] = Mathf.Lerp(radii[i], radii[i + 1], f);
            }
            Vector3 upRef = transform.InverseTransformDirection(Vector3.up);
            for (int k = 0; k < rings; k++)
            {
                Vector3 ahead = k == 0 ? centres[0] * 2f - centres[1] : centres[k - 1];
                Vector3 behind = k == rings - 1 ? centres[k] * 2f - centres[k - 1] : centres[k + 1];
                Vector3 t = ahead - behind;
                fwd[k] = t.sqrMagnitude > 1e-6f ? t.normalized : Vector3.forward;
            }
            for (int k = 0; k < rings; k++)
            {
                Vector3 f = fwd[k];
                Vector3 right = Vector3.Cross(upRef, f);
                if (right.sqrMagnitude < 1e-4f) right = Vector3.Cross(Vector3.forward, f);
                right.Normalize();
                Vector3 up = Vector3.Cross(f, right);
                float rw = ringRadius[k], rh = ringRadius[k] * 0.88f;
                for (int s = 0; s <= Sides; s++)
                {
                    float a = s / (float)Sides * Mathf.PI * 2f;
                    float c = Mathf.Cos(a), sn = Mathf.Sin(a);
                    int v = k * stride + s;
                    verts[v] = centres[k] + right * (c * rw) + up * (sn * rh);
                    norms[v] = (right * (c / rw) + up * (sn / rh)).normalized;
                }
            }
            int tip = verts.Length - 1;
            verts[tip] = centres[rings - 1] - fwd[rings - 1] * ringRadius[rings - 1] * 2.5f;
            norms[tip] = -fwd[rings - 1];
            mesh.vertices = verts;
            mesh.normals = norms;
            mesh.RecalculateBounds();
        }

        static Vector3 CatmullRom(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t)
        {
            float t2 = t * t, t3 = t2 * t;
            return 0.5f * (2f * p1 + (p2 - p0) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 + (3f * p1 - p0 - 3f * p2 + p3) * t3);
        }
    }
}
