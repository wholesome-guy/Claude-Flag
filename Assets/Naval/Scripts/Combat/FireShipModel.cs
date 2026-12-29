using UnityEngine;

namespace Naval
{
    /// <summary>
    /// The fire ship: a small open boat (built here, about 4 m long, bow along +Z) piled with powder kegs and bundles
    /// of red dynamite, a lit fuse sparking at the front and flames along the cargo.
    /// </summary>
    public static class FireShipModel
    {
        const float Length = 4.2f, Beam = 1.7f, Depth = 0.75f, HullY = -0.4f;

        public static GameObject Create(string name = "Fire ship")
        {
            var root = new GameObject(name);
            var wood = ShipMaterials.Lit(new Color(0.36f, 0.22f, 0.11f), 0.15f);
            var woodLight = ShipMaterials.Lit(new Color(0.55f, 0.36f, 0.18f), 0.18f);
            var dynamite = ShipMaterials.Lit(new Color(0.78f, 0.1f, 0.06f), 0.35f);
            var twine = ShipMaterials.Lit(new Color(0.85f, 0.75f, 0.5f), 0.1f);
            var fuse = ShipMaterials.Lit(new Color(0.12f, 0.1f, 0.08f), 0.1f);

            // The hull, sitting with its gunwale ~0.35 m above the water.
            var hull = new GameObject("Hull");
            hull.transform.SetParent(root.transform, false);
            hull.transform.localPosition = new Vector3(0f, HullY, 0f);
            hull.AddComponent<MeshFilter>().sharedMesh = HullMesh();
            hull.AddComponent<MeshRenderer>().sharedMaterial = wood;
            // A plank deck laid inside the hull a hand below the gunwale, for the cargo to sit on.
            const float deckTop = HullY + Depth - 0.12f;
            Part(PrimitiveType.Cube, root.transform, new Vector3(0f, deckTop - 0.03f, -0.3f), Vector3.zero, new Vector3(Beam * 0.84f, 0.06f, Length * 0.62f), woodLight);

            // Powder kegs, standing in pairs down the middle.
            Vector3[] kegs = { new(-0.38f, 0f, -1.1f), new(0.38f, 0f, -1.1f), new(0f, 0f, -0.35f), new(-0.4f, 0f, 0.45f), new(0.4f, 0f, 0.45f) };
            foreach (var k in kegs)
            {
                var keg = BarrelModel.Create(Projectile.Kind.BarrelFire, 0.75f, "Keg", plain: true);
                keg.transform.SetParent(root.transform, false);
                keg.transform.localPosition = k + new Vector3(0f, deckTop + 0.375f, 0f);
                keg.transform.localRotation = Quaternion.Euler(0f, Random.value * 360f, 0f);
            }

            // Bundles of dynamite wedged between them: three red sticks bound with twine, some lying, some leaning.
            var rng = new System.Random(1717);
            Vector3[] bundles = { new(0f, 0.85f, -1.1f), new(-0.6f, 0.15f, -0.35f), new(0.6f, 0.15f, -0.35f), new(0f, 0.85f, 0.45f), new(0f, 0.12f, 1.0f), new(-0.4f, 0.12f, -1.55f), new(0.4f, 0.12f, -1.55f) };
            foreach (var b in bundles)
            {
                var bundle = new GameObject("Dynamite");
                bundle.transform.SetParent(root.transform, false);
                bundle.transform.localPosition = b + new Vector3(0f, deckTop + 0.08f, 0f);
                bundle.transform.localRotation = Quaternion.Euler((float)rng.NextDouble() * 50f - 25f, (float)rng.NextDouble() * 360f, 90f + (float)rng.NextDouble() * 30f - 15f);
                for (int s = 0; s < 3; s++)
                {
                    float a = s * 120f * Mathf.Deg2Rad;
                    Part(PrimitiveType.Cylinder, bundle.transform, new Vector3(Mathf.Cos(a) * 0.07f, 0f, Mathf.Sin(a) * 0.07f), Vector3.zero, new Vector3(0.12f, 0.3f, 0.12f), dynamite);
                }
                Part(PrimitiveType.Cylinder, bundle.transform, new Vector3(0f, 0.12f, 0f), Vector3.zero, new Vector3(0.27f, 0.025f, 0.27f), twine);
                Part(PrimitiveType.Cylinder, bundle.transform, new Vector3(0f, -0.12f, 0f), Vector3.zero, new Vector3(0.27f, 0.025f, 0.27f), twine);
            }

            // The fuse: a curl of cord from the cargo up over the bow, sparking at its tip.
            Vector3 f0 = new(0f, deckTop + 0.9f, 0.55f), f1 = new(0f, deckTop + 1.05f, 1.15f), f2 = new(0f, deckTop + 0.75f, 1.6f);
            Rope(root.transform, f0, f1, fuse);
            Rope(root.transform, f1, f2, fuse);
            var spark = new GameObject("Fuse spark");
            spark.transform.SetParent(root.transform, false);
            spark.transform.localPosition = f2;
            FX.CreateFire(spark.transform, Vector3.zero, 0.07f);

            // Flames licking up from the kegs as it runs.
            FX.CreateFire(root.transform, new Vector3(0f, deckTop + 0.9f, -0.75f), 0.22f);
            FX.CreateFire(root.transform, new Vector3(0.3f, deckTop + 0.8f, 0.2f), 0.14f);
            return root;
        }

        static void Rope(Transform parent, Vector3 a, Vector3 b, Material m)
        {
            Vector3 d = b - a;
            Part(PrimitiveType.Cylinder, parent, (a + b) * 0.5f, Quaternion.FromToRotation(Vector3.up, d).eulerAngles, new Vector3(0.05f, d.magnitude * 0.5f, 0.05f), m);
        }

        static GameObject Part(PrimitiveType type, Transform parent, Vector3 pos, Vector3 euler, Vector3 scale, Material m)
        {
            var go = GameObject.CreatePrimitive(type);
            Object.Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = Quaternion.Euler(euler);
            go.transform.localScale = scale;
            go.GetComponent<MeshRenderer>().sharedMaterial = m;
            return go;
        }

        static Mesh hullMesh;

        /// <summary>An open rowboat hull: round-bottomed sections from a square stern to a pointed bow, both sides of the planking drawn.</summary>
        static Mesh HullMesh()
        {
            if (hullMesh != null) return hullMesh;
            const int sections = 12;
            // One section's outline, port gunwale round the bottom to starboard gunwale (5 points, x and y for a beam of 1).
            Vector2[] outline = { new(-0.5f, 1f), new(-0.46f, 0.45f), new(-0.3f, 0.1f), new(0f, 0f), new(0.3f, 0.1f), new(0.46f, 0.45f), new(0.5f, 1f) };
            int per = outline.Length;
            var verts = new System.Collections.Generic.List<Vector3>();
            var tris = new System.Collections.Generic.List<int>();
            for (int s = 0; s <= sections; s++)
            {
                float t = s / (float)sections;                       // 0 stern, 1 bow
                float z = Mathf.Lerp(-Length * 0.5f, Length * 0.5f, t);
                float w = Beam * (t < 0.55f ? Mathf.Lerp(0.82f, 1f, Mathf.Sqrt(t / 0.55f)) : Mathf.Sqrt(Mathf.Max(0f, 1f - Mathf.Pow((t - 0.55f) / 0.45f, 2f))));
                float rise = Mathf.Pow(t, 4f) * 0.35f;              // the bow sheers up
                float keelUp = Mathf.Pow(t, 3f) * 0.3f;             // and its bottom lifts into the stem
                foreach (var p in outline)
                    verts.Add(new Vector3(p.x * w, Mathf.Lerp(keelUp, Depth + rise, p.y), z));
            }
            // Outside skin, then a copy for the inside (its own vertices, so each side gets its own normals).
            int outer = verts.Count;
            for (int v = 0; v < outer; v++) verts.Add(verts[v]);
            for (int s = 0; s < sections; s++)
                for (int i = 0; i < per - 1; i++)
                {
                    int a = s * per + i, b = a + 1, c = a + per, d = c + 1;
                    tris.Add(a); tris.Add(b); tris.Add(c);
                    tris.Add(b); tris.Add(d); tris.Add(c);
                    a += outer; b += outer; c += outer; d += outer;
                    tris.Add(a); tris.Add(c); tris.Add(b);
                    tris.Add(b); tris.Add(c); tris.Add(d);
                }
            // The transom across the stern, both faces.
            for (int i = 1; i < per - 1; i++)
            {
                tris.Add(0); tris.Add(i); tris.Add(i + 1);
                tris.Add(outer); tris.Add(outer + i + 1); tris.Add(outer + i);
            }
            var m = new Mesh { name = "FireShipHull" };
            m.SetVertices(verts);
            m.SetTriangles(tris, 0);
            m.RecalculateNormals();
            m.RecalculateBounds();
            hullMesh = m;
            return m;
        }
    }
}
