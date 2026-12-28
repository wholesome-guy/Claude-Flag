using UnityEngine;

namespace Naval
{
    /// <summary>World pieces: rocks, islands, the haven and forts. Uses the Blender world kit
    /// (Tools/Blender/world_kit.py) and falls back to primitives if it is missing.</summary>
    public static class WorldProps
    {
        static Material Mat(Color c, float smooth = 0.1f) => ShipMaterials.Lit(c, smooth);

        /// <summary>Colours for the world kit's material slots.</summary>
        internal static Material WorldSlot(string slot) => slot switch
        {
            "leafLight" => ShipMaterials.Lit(new Color(0.46f, 0.7f, 0.26f), 0.1f, true),
            "pine" => Mat(new Color(0.15f, 0.38f, 0.24f), 0.05f),
            "rock" => Mat(new Color(0.36f, 0.35f, 0.37f), 0.1f),
            "rockLight" => Mat(new Color(0.56f, 0.53f, 0.5f), 0.05f),
            "moss" => Mat(new Color(0.34f, 0.5f, 0.24f), 0.05f),
            "sand" => Mat(new Color(0.93f, 0.82f, 0.56f), 0.05f),
            "grass" => Mat(new Color(0.38f, 0.64f, 0.25f), 0.05f),
            "grassDark" => Mat(new Color(0.29f, 0.52f, 0.21f), 0.05f),
            "bark" => Mat(new Color(0.52f, 0.37f, 0.22f)),
            "barkDark" => Mat(new Color(0.36f, 0.25f, 0.15f)),
            "leaf" => ShipMaterials.Lit(new Color(0.32f, 0.64f, 0.22f), 0.1f, true),
            "leafDark" => ShipMaterials.Lit(new Color(0.21f, 0.48f, 0.18f), 0.1f, true),
            "white" => Mat(new Color(0.93f, 0.91f, 0.86f)),
            "red" => Mat(new Color(0.75f, 0.15f, 0.12f), 0.2f),
            "stone" => Mat(new Color(0.63f, 0.59f, 0.53f)),
            "stoneDark" => Mat(new Color(0.46f, 0.43f, 0.39f)),
            "roof" => Mat(new Color(0.62f, 0.2f, 0.14f), 0.2f),
            "wood" => Mat(new Color(0.45f, 0.32f, 0.2f)),
            "iron" => Mat(new Color(0.08f, 0.08f, 0.09f), 0.5f),
            "glow" => ShipMaterials.Emissive(new Color(1f, 0.78f, 0.42f), 2.5f),
            "dark" => Mat(new Color(0.05f, 0.04f, 0.04f)),
            "hull" => Mat(new Color(0.27f, 0.21f, 0.16f)),
            "plaster" => Mat(new Color(0.86f, 0.77f, 0.6f), 0.05f),
            "thatch" => Mat(new Color(0.78f, 0.6f, 0.3f), 0.05f),
            "slate" => Mat(new Color(0.24f, 0.36f, 0.42f), 0.15f),
            "blue" => Mat(new Color(0.13f, 0.27f, 0.52f), 0.15f),
            "yellow" => Mat(new Color(0.95f, 0.72f, 0.2f), 0.35f),
            "trim" => Mat(new Color(0.62f, 0.46f, 0.2f), 0.4f),
            "cloth" => ShipMaterials.Lit(new Color(0.72f, 0.68f, 0.58f), 0.05f, true),
            _ => Mat(new Color(0.5f, 0.5f, 0.5f)),
        };

        internal static GameObject Kit(string piece, Transform parent, Vector3 pos, Quaternion rot, Vector3 scale, string name = null)
            => ShipKit.Spawn(piece, parent, pos, rot, scale, WorldSlot, name);

        static readonly string[] RockKinds = { "RockA", "RockB", "RockC" };
        static readonly string[] IslandKinds = { "IslandA", "IslandB", "IslandC" };
        static readonly string[] PalmKinds = { "PalmA", "PalmB" };
        static readonly string[] BushKinds = { "Bush", "BushB", "BushC" };

        /// <summary>Gives a kit model its solid shape, which is the same at every model quality.</summary>
        static void MakeSolid(GameObject go, string piece)
        {
            var shape = ShipKit.Solid(piece);
            go.AddComponent<MeshCollider>().sharedMesh = shape ? shape : go.GetComponent<MeshFilter>().sharedMesh;
        }

        /// <summary>Height of an island's ground at a local x/z point (its local y), or <paramref name="fallback"/>.</summary>
        internal static float GroundY(GameObject island, Vector3 local, float fallback = 5f)
        {
            var col = island.GetComponentInChildren<MeshCollider>();
            if (col == null) return fallback;
            Physics.SyncTransforms();
            Vector3 top = island.transform.TransformPoint(new Vector3(local.x, 60f, local.z));
            return col.Raycast(new Ray(top, Vector3.down), out var hit, 120f)
                ? island.transform.InverseTransformPoint(hit.point).y
                : fallback;
        }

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

            string kind = RockKinds[Random.Range(0, RockKinds.Length)];
            var kitRock = Kit(kind, go.transform, Vector3.zero, Quaternion.identity,
                new Vector3(size, size * Random.Range(0.75f, 1.2f), size * Random.Range(0.8f, 1f)), "Body");
            if (kitRock)
            {
                MakeSolid(kitRock, kind);
                var kr = go.AddComponent<Rock>();
                kr.radius = size * 0.5f;
                return kr;
            }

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

        /// <summary>A broken ship run aground on a reef, bow up and stern sunk, barrels floating
        /// around it. Solid: it hurts like a rock (and counts as one for close shaves).</summary>
        public static Rock Wreck(Vector3 pos, Transform parent)
        {
            var go = new GameObject("Shipwreck");
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(pos.x, OceanWaves.SeaLevel - 0.6f, pos.z);
            go.transform.rotation = Quaternion.Euler(0f, Random.value * 360f, 0f);
            float s = Random.Range(1.05f, 1.35f);
            var hull = Kit("Shipwreck", go.transform, Vector3.zero, Quaternion.identity, Vector3.one * s, "Hull");
            if (hull)
                MakeSolid(hull, "Shipwreck");
            else
                Part(PrimitiveType.Cube, go.transform, new Vector3(0f, 0.5f, 0f), new Vector3(-14f, 0f, 8f), new Vector3(7f, 4f, 26f) * s,
                    Mat(new Color(0.3f, 0.2f, 0.12f)), true, "Hull");
            // The reef it broke on.
            Kit(RockKinds[Random.Range(0, RockKinds.Length)], go.transform, new Vector3((Random.value < 0.5f ? -1f : 1f) * 9f * s, -1.2f, -4f * s),
                Quaternion.Euler(0f, Random.value * 360f, 0f), new Vector3(9f, 4f, 8f), "Reef");
            var rock = go.AddComponent<Rock>();
            rock.radius = 15f * s;
            return rock;
        }

        /// <summary>A forested island of a random shape (long, hooked, lobed, a chain of islets or
        /// cliffs) that fits inside <paramref name="radius"/>. Its Obstacle follows the real shape.</summary>
        public static GameObject Island(Vector3 pos, float radius, Transform parent, string name = "Island")
            => IslandBuilder.Build(pos, radius, parent, name);

        /// <summary>A round kit island with grass and a few trees, for the haven and forts. The beach is solid.</summary>
        static GameObject KitIsland(Vector3 pos, float radius, Transform parent, string name = "Island", bool plants = true, string kind = null)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(pos.x, OceanWaves.SeaLevel, pos.z);

            kind ??= IslandKinds[Random.Range(0, IslandKinds.Length)];
            var ground = Kit(kind, go.transform, Vector3.zero,
                Quaternion.Euler(0f, Random.value * 360f, 0f), new Vector3(radius, 1f, radius), "Ground");
            if (ground)
            {
                MakeSolid(ground, kind);
                if (plants)
                {
                    int palms = Mathf.Max(2, Mathf.RoundToInt(radius / 7f));
                    for (int i = 0; i < palms; i++)
                    {
                        float a = Random.value * Mathf.PI * 2f, r = Random.Range(0.15f, 0.62f) * radius;
                        var at = new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
                        at.y = GroundY(go, at) - 0.3f;
                        Kit(PalmKinds[Random.Range(0, PalmKinds.Length)], go.transform, at, Quaternion.Euler(0f, Random.value * 360f, 0f),
                            Vector3.one * Random.Range(0.85f, 1.25f), "Palm");
                    }
                    int bushes = Mathf.RoundToInt(radius / 9f);
                    for (int i = 0; i < bushes; i++)
                    {
                        float a = Random.value * Mathf.PI * 2f, r = Random.Range(0.1f, 0.6f) * radius;
                        var at = new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
                        at.y = GroundY(go, at) - 0.2f;
                        Kit(BushKinds[i % BushKinds.Length], go.transform, at, Quaternion.Euler(0f, Random.value * 360f, 0f), Vector3.one * Random.Range(0.8f, 1.5f), "Bush");
                    }
                }
                go.AddComponent<Obstacle>().radius = radius;
                return go;
            }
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

        /// <summary>The pirates' safe haven: an island with a pirate bay (see <see cref="PirateBay"/>) and a lighthouse,
        /// and a ring of buoys marking the safe water around <paramref name="zoneCenter"/>.</summary>
        public static void Haven(Vector3 islandPos, Vector3 zoneCenter, float zoneRadius, Transform parent)
        {
            var island = KitIsland(islandPos, 55f, parent, "Haven Island");
            var t = island.transform;
            PirateBay.Build(island, Ballistics.Flat(zoneCenter - islandPos));
            // Lighthouse
            var lhAt = new Vector3(-15f, 0f, -10f);
            lhAt.y = GroundY(island, lhAt, 4f) - 0.5f;
            if (!Kit("Lighthouse", t, lhAt, Quaternion.Euler(0f, 200f, 0f), Vector3.one))
            {
            Part(PrimitiveType.Cylinder, t, new Vector3(-15f, 14f, -10f), Vector3.zero, new Vector3(5f, 10f, 5f), Mat(new Color(0.92f, 0.9f, 0.85f)), false, "Lighthouse");
            Part(PrimitiveType.Cylinder, t, new Vector3(-15f, 20f, -10f), Vector3.zero, new Vector3(5.2f, 1.2f, 5.2f), Mat(new Color(0.7f, 0.12f, 0.1f)), false, "Band");
            Part(PrimitiveType.Sphere, t, new Vector3(-15f, 26f, -10f), Vector3.zero, Vector3.one * 4f, ShipMaterials.Emissive(new Color(1f, 0.85f, 0.5f), 4f), false, "Lamp");
            }

            // Buoys round the safe water.
            var red = Mat(new Color(0.75f, 0.12f, 0.1f), 0.3f);
            var white = Mat(new Color(0.9f, 0.9f, 0.88f), 0.3f);
            for (int i = 0; i < 16; i++)
            {
                float a = i / 16f * Mathf.PI * 2f;
                Vector3 p = zoneCenter + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * zoneRadius;
                if (Ballistics.FlatDistance(p, islandPos) < 105f) continue;   // the pirate bay's piers are there
                var buoy = Part(PrimitiveType.Cylinder, parent, new Vector3(p.x, OceanWaves.SeaLevel + 0.4f, p.z), Vector3.zero, new Vector3(1.4f, 0.9f, 1.4f),
                    i % 2 == 0 ? red : white, false, "Buoy");
                Part(PrimitiveType.Sphere, buoy.transform, new Vector3(0f, 1.6f, 0f), Vector3.zero, Vector3.one * 0.5f,
                    ShipMaterials.Emissive(new Color(0.4f, 1f, 0.5f), 3f), false, "Light");
            }
        }

        /// <summary>A naval battery on its own island: low sloping walls with guns run out of casemates, an arrowhead gun
        /// platform at each corner (these six guns fire) and a blockhouse with a signal mast and mortars in the yard.</summary>
        public static Fort FortIsland(Vector3 pos, Transform parent)
        {
            // Gentle island (no palms) so the walls sit flat inside it.
            KitIsland(pos, 42f, parent, "Fort Island", plants: false, kind: "IslandC");
            var go = new GameObject("Naval Fort");
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(pos.x, OceanWaves.SeaLevel, pos.z);
            var stone = Mat(new Color(0.55f, 0.52f, 0.47f), 0.1f);
            var darkStone = Mat(new Color(0.4f, 0.38f, 0.35f), 0.1f);
            bool kit = ShipKit.TryGet("BatteryWall", out _);

            float wallR = 24f, baseY = 4f;
            for (int i = 0; i < 6; i++)
            {
                float a = (i + 0.5f) / 6f * 360f;
                Vector3 p = Quaternion.Euler(0f, a, 0f) * new Vector3(0f, baseY, wallR * 0.87f);
                if (kit) Kit(i == 0 ? "BatteryGate" : "BatteryWall", go.transform, p, Quaternion.Euler(0f, a, 0f), Vector3.one, "Wall");
                else Part(PrimitiveType.Cube, go.transform, p + Vector3.up * 2.5f, new Vector3(0f, a, 0f), new Vector3(wallR, 5.5f, 4f), stone, false, "Wall");
            }
            var fort = go.AddComponent<Fort>();
            for (int i = 0; i < 6; i++)
            {
                float a = i / 6f * 360f;
                Vector3 p = Quaternion.Euler(0f, a, 0f) * new Vector3(0f, baseY, wallR + 0.5f);
                if (kit) Kit("BatteryBastion", go.transform, p, Quaternion.Euler(0f, a, 0f), Vector3.one, "Bastion");
                else Part(PrimitiveType.Cylinder, go.transform, p + Vector3.up * 3.3f, Vector3.zero, new Vector3(9f, 3.3f, 9f), darkStone, false, "Bastion");
                var gun = new GameObject("Fort Gun").transform;
                gun.SetParent(go.transform, false);
                gun.localPosition = p + Vector3.up * 7.7f;   // its carriage stands on the platform, its barrel clears the parapet
                gun.localRotation = Quaternion.Euler(0f, a, 0f);
                // The ship cannon, twice the size; it turns with the gun transform as the fort aims.
                if (!Kit("Cannon", gun, Vector3.zero, Quaternion.identity, Vector3.one * 2f, "Barrel"))
                    Part(PrimitiveType.Cylinder, gun, new Vector3(0f, 0f, 1.2f), new Vector3(90f, 0f, 0f), new Vector3(0.7f, 1.6f, 0.7f),
                        Mat(new Color(0.08f, 0.08f, 0.09f), 0.5f), false, "Barrel");
                fort.Guns.Add(gun);
            }
            // Siege mortars in the yard, between the blockhouse and the walls. They fire too, two at a time (Fort).
            for (int i = 0; i < 6; i++)
            {
                float a = (i + 0.5f) / 6f * 360f;
                if (i == 0) continue;   // the way in from the gate stays clear
                var at = Quaternion.Euler(0f, a, 0f) * new Vector3(0f, baseY + 3f, 12.8f);
                Part(PrimitiveType.Cube, go.transform, at + Vector3.down * 1.5f, new Vector3(0f, a, 0f), new Vector3(5f, 3.2f, 5f), darkStone, false, "Mortar Platform");
                Kit("Mortar", go.transform, at + Vector3.up * 0.1f, Quaternion.Euler(0f, a, 0f), Vector3.one * 2.2f, "Fort Mortar");
                var muzzle = new GameObject("Fort Mortar Muzzle").transform;
                muzzle.SetParent(go.transform, false);
                muzzle.localPosition = at + Vector3.up * 2.4f;
                fort.Mortars.Add(muzzle);
            }
            var keep = new GameObject("Keep").transform;
            keep.SetParent(go.transform, false);
            keep.localPosition = new Vector3(0f, baseY + 1.5f, 0f);
            var pole = Mat(new Color(0.3f, 0.2f, 0.1f));
            if (Kit("BatteryKeep", keep, Vector3.zero, Quaternion.Euler(0f, 30f, 0f), Vector3.one, "Blockhouse"))
            {
                var flag = Part(PrimitiveType.Cube, keep, new Vector3(0f, 25.6f, -2.2f), Vector3.zero, new Vector3(0.06f, 2.4f, 4.2f),
                    ShipMaterials.Lit(new Color(0.75f, 0.12f, 0.1f), 0.1f, true), false, "Flag");
                flag.AddComponent<FlagWave>();
            }
            else
            {
                Part(PrimitiveType.Cube, keep, new Vector3(0f, 4.5f, 0f), Vector3.zero, new Vector3(12f, 9f, 12f), stone, false, "Blockhouse");
                Part(PrimitiveType.Cylinder, keep, new Vector3(0f, 17f, 0f), Vector3.zero, new Vector3(0.4f, 9f, 0.4f), pole, false, "Signal Mast");
            }
            fort.Keep = keep;

            // Hitbox for cannon fire: the walls and the blockhouse, above the beach (the thin signal mast doesn't count).
            var box = go.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, baseY + 6f, 0f);
            box.size = new Vector3(wallR * 2.2f, 12f, wallR * 2.2f);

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
