using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEngine;

namespace Naval.ModelReview
{
    /// <summary>One model in the library: how to build it the way the game does, and where it comes from.</summary>
    public class ModelEntry
    {
        /// <summary>Stable key for the notes file (never rename one that has notes).</summary>
        public string id;
        public string name;
        public string category;
        /// <summary>Where the model comes from: an asset path, or the script(s) that build it in code.</summary>
        public string source;
        /// <summary>Optional versions to flip between (sizes, seeds). Notes are shared across them.</summary>
        public string[] variants;
        /// <summary>Builds the model under the stage at the origin, waterline at y = 0, facing +z.</summary>
        public Func<int, Transform, GameObject> spawn;
        /// <summary>Optional: the part of the spawned model to frame (the captain on his ship).</summary>
        public Func<GameObject, Transform> focus;
        /// <summary>Small loose props: lifted so they sit on the water instead of in it.</summary>
        public bool lift;
        /// <summary>A ship: "all fittings" applies.</summary>
        public bool ship;
    }

    /// <summary>
    /// Every 3D model the game shows, built through the game's own code paths (ShipFactory, ShipBuilder,
    /// WorldProps, the bosses' own builders...) so the library sees exactly what a player sees.
    /// </summary>
    public static class ModelCatalogue
    {
        const string ShipKitPath = "Assets/Naval/Resources/ShipKit/ShipKit.fbx";
        const string WorldKitPath = "Assets/Naval/Resources/WorldKit/WorldKit.fbx";
        static readonly string[] Sizes = { "Small", "Medium", "Large", "Flagship" };

        /// <summary>Set by the library: ships get every optional weapon (swivels, mortar, chasers, barrel rack).</summary>
        public static bool AllFittings = true;

        static List<ModelEntry> all;
        public static List<ModelEntry> All => all ??= Build();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { all = null; palette = null; AllFittings = true; }

        static List<ModelEntry> Build()
        {
            var list = new List<ModelEntry>();

            // ---------- the player's ships ----------
            foreach (HullTier tier in Enum.GetValues(typeof(HullTier)))
            {
                var t = tier;
                list.Add(new ModelEntry
                {
                    id = "player." + t, name = "Player " + t, category = "Player ships", ship = true,
                    source = "Assets/Naval/Scripts/Ship/ShipBuilder.cs (HullSpec." + t + " in Assets/Naval/Scripts/Run/ShipLoadout.cs)",
                    spawn = (v, stage) => PlayerShip(t, stage),
                });
            }
            list.Add(new ModelEntry
            {
                id = "character.captain", name = "Captain at the helm", category = "Characters",
                source = "Assets/ThirdParty/LowPolyPirate/Character/Prefabs/Captain_Male.prefab (outfit and pose: ShipBuilder.BuildPirate, CaptainRig.cs)",
                spawn = (v, stage) => PlayerShip(HullTier.Sloop, stage),
                focus = go => go.GetComponent<ShipBuilder>() ? go.GetComponent<ShipBuilder>().Captain : null,
            });

            // ---------- nations ----------
            foreach (Navy n in Enum.GetValues(typeof(Navy)))
            {
                if (n is Navy.Leviathan or Navy.GiantWhale or Navy.Kraken or Navy.Tortuga) continue;
                var navy = n;
                var style = Navies.Style(navy);
                bool special = navy is Navy.Merchant or Navy.Ghost;
                list.Add(new ModelEntry
                {
                    id = "navy." + navy, name = $"{style.name} ships ({navy})", category = special ? "Merchants and ghosts" : "Nation ships",
                    ship = true, variants = Sizes,
                    source = $"Assets/Naval/Scripts/Ship/ShipFactory.cs CreateEnemy(Navy.{navy}) + ShipDesign.cs + ShipOrnaments.cs (\"{ShipDesigns.For(navy).ornament}\") + Navy.cs (colours)",
                    spawn = (v, stage) => Enemy(navy, (ShipSize)v, stage),
                });
            }

            // ---------- bosses and targets ----------
            void Boss(Navy navy, string name, string script)
            {
                list.Add(new ModelEntry
                {
                    id = "boss." + navy, name = name, category = "Bosses and targets",
                    source = "Assets/Naval/Scripts/Combat/" + script + " (spawned through ShipFactory.CreateEnemy, Flagship)",
                    spawn = (v, stage) => Enemy(navy, ShipSize.Flagship, stage),
                });
            }
            Boss(Navy.Leviathan, "Leviathan (sea serpent)", "LeviathanBoss.cs + Assets/Naval/Scripts/Run/Cards/HelperLeviathan.cs, SerpentBody.cs");
            Boss(Navy.GiantWhale, "Giant Whale", "WhaleBoss.cs");
            Boss(Navy.Kraken, "Kraken", "KrakenBoss.cs");
            Boss(Navy.Tortuga, "Tortuga (giant turtle with a castle)", "Tortuga.cs");
            list.Add(new ModelEntry
            {
                id = "summon.mobydick", name = "Moby Dick (summoned white whale)", category = "Bosses and targets",
                source = "Assets/Naval/Scripts/Run/Cards/Summons.cs (WhaleStrike.BuildWhite)",
                spawn = (v, stage) => Reflect<Transform>(typeof(Summons).GetNestedType("WhaleStrike", BindingFlags.NonPublic), "BuildWhite")?.gameObject,
            });

            // ---------- world ----------
            list.Add(new ModelEntry
            {
                id = "world.island", name = "Island (procedural)", category = "World", variants = new[] { "Seed 1", "Seed 2", "Seed 3", "Seed 4", "Seed 5", "Seed 6" },
                source = "Assets/Naval/Scripts/World/IslandBuilder.cs (+ IslandMeshes.cs)",
                spawn = (v, stage) => Seeded(1000 + v, () => WorldProps.Island(Vector3.zero, 90f, stage)),
            });
            list.Add(new ModelEntry
            {
                id = "world.haven", name = "Haven island (pirate bay and lighthouse)", category = "World",
                source = "Assets/Naval/Scripts/Run/WorldProps.cs Haven() + PirateBay.cs + WorldKit.fbx (Bay pieces, IslandA-C, Lighthouse, PalmA/B)",
                spawn = (v, stage) => Seeded(7, () => { WorldProps.Haven(Vector3.zero, new Vector3(0f, 0f, 150f), 60f, stage); return Newest(stage, "Haven Island"); }),
                focus = go => go.transform,   // the island, not the ring of buoys round the safe water
            });
            list.Add(new ModelEntry
            {
                id = "world.fort", name = "Fort island", category = "World",
                source = "Assets/Naval/Scripts/Run/WorldProps.cs FortIsland() + Fort.cs + WorldKit.fbx (BatteryWall, BatteryGate, BatteryBastion, BatteryKeep) + ShipKit.fbx (Cannon, Mortar)",
                spawn = (v, stage) => Seeded(8, () => WorldProps.FortIsland(Vector3.zero, stage).gameObject),
            });
            list.Add(new ModelEntry
            {
                id = "world.rock", name = "Sea rock", category = "World", variants = new[] { "Seed 1", "Seed 2", "Seed 3", "Seed 4" },
                source = "Assets/Naval/Scripts/Run/WorldProps.cs Rock() + WorldKit.fbx (RockA-C)",
                spawn = (v, stage) => Seeded(2000 + v, () => WorldProps.Rock(Vector3.zero, 14f, stage).gameObject),
            });
            list.Add(new ModelEntry
            {
                id = "world.wreck", name = "Shipwreck", category = "World",
                source = "Assets/Naval/Scripts/Run/WorldProps.cs Wreck() + WorldKit.fbx (Shipwreck)",
                spawn = (v, stage) => Seeded(9, () => WorldProps.Wreck(Vector3.zero, stage).gameObject),
            });
            list.Add(new ModelEntry
            {
                id = "world.beacon", name = "Beacon pillar", category = "World",
                source = "Assets/Naval/Scripts/Run/WorldProps.cs Beacon()",
                spawn = (v, stage) => WorldProps.Beacon(Vector3.zero, new Color(1f, 0.8f, 0.3f), stage),
            });

            // ---------- props and shot ----------
            list.Add(new ModelEntry
            {
                id = "prop.lootcrate", name = "Loot crate", category = "Props and shot", lift = true,
                source = "Assets/Naval/Scripts/Run/LootCrate.cs BuildVisual()",
                spawn = (v, stage) => LootCrate.BuildVisual(stage),
            });
            foreach (var k in new[] { Projectile.Kind.BarrelFire, Projectile.Kind.BarrelFrag, Projectile.Kind.BarrelOil })
            {
                var kind = k;
                list.Add(new ModelEntry
                {
                    id = "prop." + kind, name = kind switch { Projectile.Kind.BarrelFire => "Fire barrel", Projectile.Kind.BarrelOil => "Oil barrel", _ => "Shrapnel barrel" },
                    category = "Props and shot", lift = true,
                    source = "Assets/Naval/Scripts/Combat/BarrelModel.cs (as dropped: Projectile.Launch)",
                    spawn = (v, stage) => Shot(kind, stage),
                });
            }
            foreach (var k in new[] { Projectile.Kind.Cannonball, Projectile.Kind.Swivel, Projectile.Kind.Mortar, Projectile.Kind.Fragment })
            {
                var kind = k;
                list.Add(new ModelEntry
                {
                    id = "shot." + kind, name = kind + " shot", category = "Props and shot", lift = true,
                    source = "Assets/Naval/Scripts/Combat/Projectile.cs Launch()",
                    spawn = (v, stage) => Shot(kind, stage),
                });
            }
            list.Add(new ModelEntry
            {
                id = "prop.hoard", name = "Results crate with hoard", category = "Props and shot", lift = true,
                source = "Assets/Naval/Scripts/UI/ResultsReveal.cs BuildHoard() + LootCrate.cs",
                spawn = (v, stage) =>
                {
                    var crate = LootCrate.BuildVisual(stage);
                    Reflect<object>(typeof(CrateStage), "BuildHoard", crate.transform);
                    return crate;
                },
            });
            list.Add(new ModelEntry
            {
                id = "prop.crowbar", name = "Crowbar (results screen)", category = "Props and shot", lift = true,
                source = "Assets/Naval/Scripts/UI/ResultsReveal.cs BuildCrowbar()",
                spawn = (v, stage) =>
                {
                    var bar = new GameObject("Crowbar");
                    bar.transform.SetParent(stage, false);
                    Reflect<object>(typeof(CrateStage), "BuildCrowbar", bar.transform);
                    return bar;
                },
            });

            // ---------- sea life ----------
            list.Add(new ModelEntry
            {
                id = "life.dolphin", name = "Dolphin", category = "Sea life",
                source = "Assets/Naval/Scripts/Weather/SeaLife.cs + WorldKit.fbx (DolphinBody, DolphinTail)",
                spawn = (v, stage) => Creature(false, stage),
            });
            list.Add(new ModelEntry
            {
                id = "life.whale", name = "Whale (ambient)", category = "Sea life",
                source = "Assets/Naval/Scripts/Weather/SeaLife.cs + WorldKit.fbx (WhaleBody, WhaleTail)",
                spawn = (v, stage) => Creature(true, stage),
            });

            // ---------- kit parts on their own ----------
            foreach (var piece in KitPieces("ShipKit/ShipKit"))
            {
                var p = piece;
                list.Add(new ModelEntry
                {
                    id = "shipkit." + p, name = p, category = "Ship kit parts", lift = true,
                    source = $"{ShipKitPath} > {p} (made by Tools/Blender/ship_kit.py; painted by ShipBuilder in the player's colours)",
                    spawn = (v, stage) => ShipKit.Spawn(p, stage, Vector3.zero, Quaternion.identity, Vector3.one, ShipSlot(stage), p),
                });
            }
            foreach (var piece in KitPieces("ShipKit/CarvingKit"))
            {
                var p = piece;
                list.Add(new ModelEntry
                {
                    id = "carving." + p, name = p, category = "Carvings and emblems", lift = true,
                    source = $"Assets/Naval/Resources/ShipKit/CarvingKit.fbx > {p} (made by Tools/Blender/carving_kit.py; placed by ShipOrnaments.Carved.cs)",
                    spawn = (v, stage) => ShipKit.Spawn(p, stage, Vector3.zero, Quaternion.identity, Vector3.one, ShipSlot(stage), p),
                });
            }
            foreach (var piece in KitPieces("WorldKit/WorldKit"))
            {
                var p = piece;
                bool far = p.StartsWith("IslandFar");
                list.Add(new ModelEntry
                {
                    id = "worldkit." + p, name = p, category = "World kit parts", lift = !p.StartsWith("Island"),
                    source = $"{WorldKitPath} > {p} (made by Tools/Blender/world_kit.py)"
                        + (far ? "; in game it's drawn far off with the Horizon material (SeaAtmosphere.cs)" : ""),
                    spawn = (v, stage) => ShipKit.Spawn(p, stage, Vector3.zero, Quaternion.identity,
                        p.StartsWith("IslandFar") ? Vector3.one : p.StartsWith("Island") ? new Vector3(40f, 1f, 40f) : Vector3.one,
                        p.StartsWith("Dolphin") || p.StartsWith("Whale") ? SeaSlot : WorldProps.WorldSlot, p),
                });
            }
            // One block per category, in the order each first appears.
            return list.GroupBy(e => e.category).SelectMany(g => g).ToList();
        }

        // ---------- builders ----------

        static T Seeded<T>(int seed, Func<T> make)
        {
            var state = UnityEngine.Random.state;
            UnityEngine.Random.InitState(seed);
            try { return make(); }
            finally { UnityEngine.Random.state = state; }
        }

        /// <summary>The last child with this name: the model it replaces is only gone at the end of the frame.</summary>
        static GameObject Newest(Transform stage, string name)
        {
            for (int i = stage.childCount - 1; i >= 0; i--) if (stage.GetChild(i).name == name) return stage.GetChild(i).gameObject;
            return null;
        }

        static GameObject PlayerShip(HullTier tier, Transform stage)
        {
            var spec = HullSpec.Of(tier);
            var go = new GameObject("Player " + tier);
            go.transform.SetParent(stage, false);
            var b = go.AddComponent<ShipBuilder>();
            b.length = spec.length; b.beam = spec.beam; b.freeboard = spec.freeboard; b.draft = spec.draft;
            b.mastCount = spec.masts; b.mastHeight = spec.mastHeight; b.cannonsPerSide = spec.cannonsPerSide;
            b.chaseCannons = spec.chase || AllFittings; b.swivelGuns = spec.swivels || AllFittings;
            b.mortar = spec.mortar || AllFittings; b.barrels = AllFittings; b.ram = AllFittings;
            b.captain = true;
            b.EnsureBuilt();
            return go;
        }

        static GameObject Enemy(Navy navy, ShipSize size, Transform stage)
        {
            var go = Seeded(4242 + (int)navy * 7 + (int)size, () => ShipFactory.CreateEnemy(Vector3.zero, Quaternion.identity, navy, size));
            var b = go.GetComponent<ShipBuilder>();
            if (b && AllFittings && navy is not (Navy.Leviathan or Navy.GiantWhale or Navy.Kraken or Navy.Tortuga))
            {
                b.swivelGuns = b.chaseCannons = b.barrels = true;
                b.mortar = true;
                if (b.IsBuilt) b.Rebuild();
            }
            return go;
        }

        static GameObject Shot(Projectile.Kind kind, Transform stage)
        {
            var p = Projectile.Launch(Vector3.zero, Vector3.zero, 0f, 0, kind);
            p.enabled = false;   // a still model: no flight, no hits
            var trail = p.GetComponentInChildren<TrailRenderer>();
            if (trail) UnityEngine.Object.Destroy(trail.gameObject);
            p.transform.SetParent(stage, true);
            return p.gameObject;
        }

        static GameObject Creature(bool whale, Transform stage)
        {
            // As SeaLife.Make builds them (scales at the middle of its random range).
            var body = ShipKit.Spawn(whale ? "WhaleBody" : "DolphinBody", stage, Vector3.zero, Quaternion.identity, Vector3.one, SeaSlot, whale ? "Whale" : "Dolphin");
            if (body == null) return null;
            Vector3 joint = whale ? new Vector3(0f, 0.25f, -5f) : new Vector3(0f, 0.08f, -1.05f);
            var tail = ShipKit.Spawn(whale ? "WhaleTail" : "DolphinTail", body.transform, joint, Quaternion.identity, Vector3.one, SeaSlot, "Tail");
            float s = whale ? 1.07f : 1f;
            body.transform.localScale = whale ? new Vector3(s, s, s * 1.15f) : new Vector3(s * 0.8f, s * 0.8f, s * 1.15f);
            if (tail) tail.transform.localScale = Vector3.one * (whale ? 1.6f : 1.5f);
            body.transform.localPosition = new Vector3(0f, whale ? -0.6f : 0.4f, 0f);
            return body;
        }

        static Material SeaSlot(string slot)
        {
            var m = typeof(SeaLife).GetMethod("Slot", BindingFlags.NonPublic | BindingFlags.Static);
            return m != null ? (Material)m.Invoke(null, new object[] { slot }) : WorldProps.WorldSlot(slot);
        }

        // The player's paint for loose ship-kit parts: a hidden ship built once, whose own Slot picks the material.
        static ShipBuilder palette;
        static ModelQuality.Level paletteLevel;
        static Func<string, Material> ShipSlot(Transform stage)
        {
            if (palette != null && paletteLevel != ModelQuality.Current) { UnityEngine.Object.Destroy(palette.gameObject); palette = null; }
            if (palette == null)
            {
                paletteLevel = ModelQuality.Current;
                var go = new GameObject("Kit Palette (hidden)");
                go.transform.SetParent(stage.parent, false);
                palette = go.AddComponent<ShipBuilder>();
                palette.captain = false;
                palette.EnsureBuilt();
                go.SetActive(false);
            }
            var m = typeof(ShipBuilder).GetMethod("Slot", BindingFlags.NonPublic | BindingFlags.Instance);
            var p = palette;
            return slot => (Material)m.Invoke(p, new object[] { slot });
        }

        static IEnumerable<string> KitPieces(string resource)
        {
            var root = Resources.Load<GameObject>(resource);
            if (root == null) yield break;
            foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true)) yield return mf.name;
        }

        static T Reflect<T>(Type type, string method, params object[] args)
        {
            var m = type?.GetMethod(method, BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static);
            if (m == null) throw new MissingMethodException(type?.Name, method);
            return (T)m.Invoke(null, args);
        }
    }
}
