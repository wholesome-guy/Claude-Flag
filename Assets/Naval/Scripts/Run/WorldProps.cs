using UnityEngine;

namespace Naval
{
    /// <summary>Placeholder world pieces built from primitives: rocks, islands, the haven and forts.
    /// To be replaced by Blender models.</summary>
    public static class WorldProps
    {
        static Material Mat(Color c, float smooth = 0.1f) => ShipMaterials.Lit(c, smooth);

        static GameObject Part(PrimitiveType type, Transform parent, Vector3 pos, Vector3 euler, Vector3 scale, Material mat, bool keepCollider, string name)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = Quaternion.Euler(euler);
            go.transform.localScale = scale;
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            if (!keepCollider) Object.Destroy(go.GetComponent<Collider>());
            return go;
        }

        /// <summary>A jagged sea rock of roughly <paramref name="size"/> metres across.</summary>
        public static Rock Rock(Vector3 pos, float size, Transform parent)
        {
            var go = new GameObject("Rock");
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(pos.x, OceanWaves.SeaLevel, pos.z);
            go.transform.rotation = Quaternion.Euler(0f, Random.value * 360f, 0f);
            var dark = Mat(new Color(0.22f, 0.21f, 0.2f), 0.15f);
            var light = Mat(new Color(0.34f, 0.32f, 0.3f), 0.1f);

            // Main body: one collider that ships hit.
            float h = size * Random.Range(0.6f, 1.1f);
            var body = Part(PrimitiveType.Sphere, go.transform, new Vector3(0f, h * 0.15f, 0f), new Vector3(Random.Range(-15f, 15f), 0f, Random.Range(-15f, 15f)),
                new Vector3(size, h * 1.4f, size * Random.Range(0.7f, 1f)), dark, false, "Body");
            // Mesh collider: a sphere collider would ignore the squash and be far too big.
            body.AddComponent<MeshCollider>().sharedMesh = body.GetComponent<MeshFilter>().sharedMesh;
            int lumps = Random.Range(2, 4);
            for (int i = 0; i < lumps; i++)
            {
                float a = Random.value * Mathf.PI * 2f;
                Vector3 off = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * size * 0.35f;
                float s = size * Random.Range(0.35f, 0.6f);
                Part(PrimitiveType.Cube, go.transform, off + Vector3.up * s * 0.3f, new Vector3(Random.value * 40f, Random.value * 360f, Random.value * 40f),
                    new Vector3(s, s * Random.Range(0.8f, 1.6f), s), Random.value < 0.5f ? dark : light, false, "Lump");
            }
            var rock = go.AddComponent<Rock>();
            rock.radius = size * 0.5f;
            return rock;
        }

        /// <summary>A sandy island with grass and a few trees. The beach is solid.</summary>
        public static GameObject Island(Vector3 pos, float radius, Transform parent, string name = "Island")
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(pos.x, OceanWaves.SeaLevel, pos.z);
            var sand = Part(PrimitiveType.Sphere, go.transform, new Vector3(0f, -6f, 0f), Vector3.zero, new Vector3(radius * 2f, 20f, radius * 2f),
                Mat(new Color(0.85f, 0.76f, 0.55f), 0.05f), false, "Beach");
            var mc = sand.AddComponent<MeshCollider>();
            mc.sharedMesh = sand.GetComponent<MeshFilter>().sharedMesh;
            Part(PrimitiveType.Sphere, go.transform, new Vector3(0f, -2.5f, 0f), Vector3.zero, new Vector3(radius * 1.55f, 18f, radius * 1.55f),
                Mat(new Color(0.3f, 0.5f, 0.2f), 0.05f), false, "Grass");
            int trees = Mathf.RoundToInt(radius / 8f);
            for (int i = 0; i < trees; i++)
            {
                float a = Random.value * Mathf.PI * 2f, r = Random.Range(0.2f, 0.65f) * radius;
                var trunkPos = new Vector3(Mathf.Cos(a) * r, 5f, Mathf.Sin(a) * r);
                Part(PrimitiveType.Cylinder, go.transform, trunkPos + Vector3.up * 3f, new Vector3(Random.Range(-8f, 8f), 0f, Random.Range(-8f, 8f)),
                    new Vector3(0.6f, 3.5f, 0.6f), Mat(new Color(0.4f, 0.28f, 0.16f)), false, "Trunk");
                Part(PrimitiveType.Sphere, go.transform, trunkPos + Vector3.up * 7f, Vector3.zero, new Vector3(5f, 2f, 5f),
                    Mat(new Color(0.18f, 0.42f, 0.15f)), false, "Leaves");
            }
            go.AddComponent<Obstacle>().radius = radius;
            return go;
        }

        /// <summary>The pirates' safe haven: an island with a dock and a lighthouse, and a ring of
        /// buoys marking the safe water around <paramref name="zoneCenter"/>.</summary>
        public static void Haven(Vector3 islandPos, Vector3 zoneCenter, float zoneRadius, Transform parent)
        {
            var island = Island(islandPos, 55f, parent, "Haven Island");
            var t = island.transform;
            var wood = Mat(new Color(0.45f, 0.32f, 0.2f));
            // Dock reaching out towards the safe water.
            Vector3 toZone = Ballistics.Flat(zoneCenter - islandPos);
            var dock = new GameObject("Dock").transform;
            dock.SetParent(t, false);
            dock.localRotation = Quaternion.LookRotation(toZone);
            Part(PrimitiveType.Cube, dock, new Vector3(0f, 1.4f, 68f), Vector3.zero, new Vector3(6f, 0.4f, 40f), wood, false, "Planks");
            for (int i = 0; i < 6; i++)
                foreach (float s in new[] { -2.7f, 2.7f })
                    Part(PrimitiveType.Cylinder, dock, new Vector3(s, 0f, 50f + i * 7f), Vector3.zero, new Vector3(0.5f, 2.5f, 0.5f), wood, false, "Post");
            // Lighthouse
            Part(PrimitiveType.Cylinder, t, new Vector3(-15f, 14f, -10f), Vector3.zero, new Vector3(5f, 10f, 5f), Mat(new Color(0.92f, 0.9f, 0.85f)), false, "Lighthouse");
            Part(PrimitiveType.Cylinder, t, new Vector3(-15f, 20f, -10f), Vector3.zero, new Vector3(5.2f, 1.2f, 5.2f), Mat(new Color(0.7f, 0.12f, 0.1f)), false, "Band");
            Part(PrimitiveType.Sphere, t, new Vector3(-15f, 26f, -10f), Vector3.zero, Vector3.one * 4f, ShipMaterials.Emissive(new Color(1f, 0.85f, 0.5f), 4f), false, "Lamp");

            // Buoys round the safe water.
            var red = Mat(new Color(0.75f, 0.12f, 0.1f), 0.3f);
            var white = Mat(new Color(0.9f, 0.9f, 0.88f), 0.3f);
            for (int i = 0; i < 16; i++)
            {
                float a = i / 16f * Mathf.PI * 2f;
                Vector3 p = zoneCenter + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * zoneRadius;
                var buoy = Part(PrimitiveType.Cylinder, parent, new Vector3(p.x, OceanWaves.SeaLevel + 0.4f, p.z), Vector3.zero, new Vector3(1.4f, 0.9f, 1.4f),
                    i % 2 == 0 ? red : white, false, "Buoy");
                Part(PrimitiveType.Sphere, buoy.transform, new Vector3(0f, 1.6f, 0f), Vector3.zero, Vector3.one * 0.5f,
                    ShipMaterials.Emissive(new Color(0.4f, 1f, 0.5f), 3f), false, "Light");
            }
        }

        /// <summary>A walled fort on its own island, with guns on the walls.</summary>
        public static Fort FortIsland(Vector3 pos, Transform parent)
        {
            Island(pos, 42f, parent, "Fort Island");
            var go = new GameObject("Naval Fort");
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(pos.x, OceanWaves.SeaLevel, pos.z);
            var stone = Mat(new Color(0.55f, 0.52f, 0.47f), 0.1f);
            var darkStone = Mat(new Color(0.4f, 0.38f, 0.35f), 0.1f);

            float wallR = 24f, baseY = 4f;
            for (int i = 0; i < 6; i++)
            {
                float a = (i + 0.5f) / 6f * 360f;
                Vector3 p = Quaternion.Euler(0f, a, 0f) * new Vector3(0f, baseY + 4f, wallR * 0.87f);
                Part(PrimitiveType.Cube, go.transform, p, new Vector3(0f, a, 0f), new Vector3(wallR * 1.0f, 8f, 3f), stone, false, "Wall");
            }
            var fort = go.AddComponent<Fort>();
            for (int i = 0; i < 6; i++)
            {
                float a = i / 6f * 360f;
                Vector3 p = Quaternion.Euler(0f, a, 0f) * new Vector3(0f, baseY + 5f, wallR);
                Part(PrimitiveType.Cylinder, go.transform, p, Vector3.zero, new Vector3(7f, 5f, 7f), darkStone, false, "Bastion");
                var gun = new GameObject("Fort Gun").transform;
                gun.SetParent(go.transform, false);
                gun.localPosition = p + Vector3.up * 6f;
                gun.localRotation = Quaternion.Euler(0f, a, 0f);
                Part(PrimitiveType.Cylinder, gun, new Vector3(0f, 0f, 1.2f), new Vector3(90f, 0f, 0f), new Vector3(0.7f, 1.6f, 0.7f),
                    Mat(new Color(0.08f, 0.08f, 0.09f), 0.5f), false, "Barrel");
                fort.Guns.Add(gun);
            }
            var keep = new GameObject("Keep").transform;
            keep.SetParent(go.transform, false);
            keep.localPosition = new Vector3(0f, baseY, 0f);
            Part(PrimitiveType.Cylinder, keep, new Vector3(0f, 9f, 0f), Vector3.zero, new Vector3(12f, 9f, 12f), stone, false, "Tower");
            Part(PrimitiveType.Cylinder, keep, new Vector3(0f, 18.5f, 0f), Vector3.zero, new Vector3(13.5f, 0.6f, 13.5f), darkStone, false, "Battlements");
            Part(PrimitiveType.Cylinder, keep, new Vector3(0f, 24f, 0f), Vector3.zero, new Vector3(0.3f, 5f, 0.3f), Mat(new Color(0.3f, 0.2f, 0.1f)), false, "Flagpole");
            fort.Keep = keep;

            // Hitbox for cannon fire: the walls and the keep, above the beach.
            var box = go.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, baseY + 9f, 0f);
            box.size = new Vector3(wallR * 2.2f, 18f, wallR * 2.2f);

            var h = go.GetComponent<Health>();
            h.team = 1;
            h.maxHealth = 600f;
            h.ResetHealth();
            return fort;
        }

        /// <summary>A tall glowing pillar that marks a place from far away.</summary>
        public static GameObject Beacon(Vector3 pos, Color color, Transform parent)
        {
            var go = Part(PrimitiveType.Cylinder, parent, new Vector3(pos.x, 100f, pos.z), Vector3.zero, new Vector3(2.5f, 100f, 2.5f),
                ShipMaterials.Emissive(color, 2.5f), false, "Beacon");
            go.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go;
        }
    }
}
