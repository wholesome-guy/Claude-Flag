using UnityEngine;

namespace Naval
{
    /// <summary>
    /// The tutorial's edge of the world: a see-through blue wall in a wide circle round the practice waters.
    /// It fades out upward and glows a little brighter as the ship comes close. The player's ship can't pass:
    /// near the wall its outward speed is taken away and it is eased back in (no collider, so enemy ships and
    /// shells are not stopped by it).
    /// </summary>
    public class TutorialBorder : MonoBehaviour
    {
        const float Height = 34f, Depth = 6f, Margin = 12f, Warn = 120f;
        const int Segments = 160;
        static readonly Color Blue = new(0.1f, 0.45f, 1f, 1f);

        Vector3 centre;
        float radius;
        Mesh mesh;
        Color[] cols;
        float shownAlpha = -1f;
        float warnedAt = -99f;

        public static TutorialBorder Create(Vector3 centre, float radius)
        {
            var go = new GameObject("Tutorial Border");
            var b = go.AddComponent<TutorialBorder>();
            b.centre = new Vector3(centre.x, 0f, centre.z);
            b.radius = radius;
            b.Build();
            return b;
        }

        void Build()
        {
            transform.position = centre;
            mesh = new Mesh { name = "Tutorial Border" };
            var verts = new Vector3[(Segments + 1) * 2];
            cols = new Color[verts.Length];
            var uvs = new Vector2[verts.Length];
            var tris = new int[Segments * 6];
            for (int i = 0; i <= Segments; i++)
            {
                float a = i / (float)Segments * Mathf.PI * 2f;
                var d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * radius;
                verts[i * 2] = d + Vector3.down * Depth;
                verts[i * 2 + 1] = d + Vector3.up * Height;
                uvs[i * 2] = new Vector2(i / (float)Segments, 0f);
                uvs[i * 2 + 1] = new Vector2(i / (float)Segments, 1f);
            }
            for (int i = 0; i < Segments; i++)
            {
                int v = i * 2, t = i * 6;
                tris[t] = v; tris[t + 1] = v + 1; tris[t + 2] = v + 2;
                tris[t + 3] = v + 1; tris[t + 4] = v + 3; tris[t + 5] = v + 2;
            }
            mesh.vertices = verts;
            Tint(0.65f);
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateBounds();

            gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = gameObject.AddComponent<MeshRenderer>();
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.sharedMaterial = BorderMaterial;
        }

        static Material borderMat;
        /// <summary>Naval/Border: unlit, alpha-blended, both faces, coloured by the vertices, hidden by whatever is
        /// in front (AimLine, used before, also drew faintly through sails: a blue line over everything).</summary>
        static Material BorderMaterial
        {
            get
            {
                if (borderMat != null) return borderMat;
                var sh = Shader.Find("Naval/Border");
                borderMat = sh != null ? new Material(sh) { name = "Tutorial Border" } : FX.LineMaterial;
                return borderMat;
            }
        }

        /// <summary>Blue, strongest at the waterline and gone at the top.</summary>
        void Tint(float alpha)
        {
            if (Mathf.Abs(alpha - shownAlpha) < 0.01f) return;
            shownAlpha = alpha;
            for (int i = 0; i < cols.Length; i += 2)
            {
                cols[i] = WithAlpha(Blue, alpha);
                cols[i + 1] = WithAlpha(Blue, 0f);
            }
            mesh.colors = cols;
        }

        static Color WithAlpha(Color c, float a) { c.a = a; return c; }

        void Update()
        {
            var me = Captain.Local;
            if (me == null || mesh == null) return;
            float d = Ballistics.FlatDistance(me.transform.position, centre);
            // Brighter as the ship comes near, so the edge is noticed before it's hit.
            float near = Mathf.InverseLerp(radius - Warn, radius - Margin, d);
            Tint(Mathf.Lerp(0.65f, 0.9f, near) * (near > 0f ? 0.85f + 0.15f * Mathf.Sin(Time.time * 3f) : 1f));
        }

        void FixedUpdate()
        {
            var me = Captain.Local;
            if (me == null) return;
            var rb = me.GetComponent<Rigidbody>();
            if (rb == null || rb.isKinematic) return;
            Vector3 off = Ballistics.FlatVec(rb.position - centre);
            float d = off.magnitude;
            if (d < radius - Margin) return;
            Vector3 outward = off / Mathf.Max(0.01f, d);
            // Take away any speed heading out, then ease the ship back inside.
            float outSpeed = Vector3.Dot(rb.linearVelocity, outward);
            if (outSpeed > 0f) rb.linearVelocity -= outward * outSpeed;
            float push = Mathf.InverseLerp(radius - Margin, radius, d);
            rb.AddForce(-outward * (4f + push * 16f), ForceMode.Acceleration);
            if (d > radius + 5f) rb.position = centre + outward * radius + Vector3.up * rb.position.y;
            if (Time.time - warnedAt > 6f)
            {
                warnedAt = Time.time;
                RunLog.Post("The edge of the practice waters - turn back", new Color(0.55f, 0.8f, 1f));
            }
        }
    }
}
