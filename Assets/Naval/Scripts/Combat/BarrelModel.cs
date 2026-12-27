using System.Collections.Generic;
using UnityEngine;

namespace Naval
{
    /// <summary>
    /// A proper barrel: bulging wooden staves, two iron hoops at each end and a painted band round the
    /// middle in the barrel's type colour (fire red, oil black, nails grey). One mesh, made once.
    /// The model is 1 m tall along local Y.
    /// </summary>
    public static class BarrelModel
    {
        static Mesh mesh;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => mesh = null;

        public static Color BandColor(Projectile.Kind k) => k switch
        {
            Projectile.Kind.BarrelFire => new Color(0.85f, 0.2f, 0.07f),
            Projectile.Kind.BarrelOil => new Color(0.06f, 0.06f, 0.06f),
            _ => new Color(0.62f, 0.64f, 0.66f),
        };

        /// <summary>A barrel of <paramref name="kind"/>, <paramref name="height"/> metres tall. <paramref name="plain"/>: all wood, no painted band (the kegs on deck).</summary>
        public static GameObject Create(Projectile.Kind kind, float height, string name = "Barrel", bool plain = false)
        {
            var go = new GameObject(name);
            go.AddComponent<MeshFilter>().sharedMesh = Mesh;
            var mr = go.AddComponent<MeshRenderer>();
            var wood = ShipMaterials.Lit(new Color(0.5f, 0.31f, 0.14f), 0.2f);
            mr.sharedMaterials = new[]
            {
                wood,
                ShipMaterials.Lit(new Color(0.09f, 0.09f, 0.1f), 0.55f),
                plain ? wood : ShipMaterials.Lit(BandColor(kind), 0.3f),
            };
            go.transform.localScale = Vector3.one * height;
            return go;
        }

        static Mesh Mesh
        {
            get
            {
                if (mesh != null) return mesh;
                const int seg = 18;
                const float R = 0.36f;
                // Ring heights, with the hoop and band edges as rings so the colours stay crisp.
                float[] ys = { -0.5f, -0.46f, -0.42f, -0.34f, -0.3f, -0.1f, 0f, 0.1f, 0.3f, 0.34f, 0.42f, 0.46f, 0.5f };
                var v = new List<Vector3>();
                var wood = new List<int>(); var iron = new List<int>(); var band = new List<int>();
                float Radius(float y) => R * (1f - 0.55f * y * y);   // bulge: widest in the middle

                for (int i = 0; i < ys.Length; i++)
                    for (int s = 0; s <= seg; s++)
                    {
                        float a = s / (float)seg * Mathf.PI * 2f;
                        float r = Radius(ys[i]);
                        v.Add(new Vector3(Mathf.Cos(a) * r, ys[i], Mathf.Sin(a) * r));
                    }
                for (int i = 0; i < ys.Length - 1; i++)
                {
                    float mid = (ys[i] + ys[i + 1]) * 0.5f, am = Mathf.Abs(mid);
                    // Two hoops near each end, the painted band round the middle, staves elsewhere.
                    var list = (am > 0.42f && am < 0.46f) || (am > 0.3f && am < 0.34f) ? iron : am < 0.1f ? band : wood;
                    for (int s = 0; s < seg; s++)
                    {
                        int a0 = i * (seg + 1) + s, a1 = a0 + 1, b0 = a0 + seg + 1, b1 = b0 + 1;
                        list.Add(a0); list.Add(b0); list.Add(a1);
                        list.Add(a1); list.Add(b0); list.Add(b1);
                    }
                }
                // Flat lids.
                foreach (float y in new[] { -0.5f, 0.5f })
                {
                    int c = v.Count;
                    v.Add(new Vector3(0f, y, 0f));
                    for (int s = 0; s <= seg; s++)
                    {
                        float a = s / (float)seg * Mathf.PI * 2f, r = Radius(y);
                        v.Add(new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r));
                    }
                    for (int s = 0; s < seg; s++)
                    {
                        if (y > 0f) { wood.Add(c); wood.Add(c + s + 2); wood.Add(c + s + 1); }
                        else { wood.Add(c); wood.Add(c + s + 1); wood.Add(c + s + 2); }
                    }
                }
                mesh = new Mesh { name = "Barrel" };
                mesh.SetVertices(v);
                mesh.subMeshCount = 3;
                mesh.SetTriangles(wood, 0);
                mesh.SetTriangles(iron, 1);
                mesh.SetTriangles(band, 2);
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                return mesh;
            }
        }
    }
}
