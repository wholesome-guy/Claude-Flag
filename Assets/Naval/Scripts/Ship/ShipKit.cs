using System.Collections.Generic;
using UnityEngine;

namespace Naval
{
    /// <summary>
    /// The modelled ship parts made by Tools/Blender/ship_kit.py (Resources/ShipKit/ShipKit.fbx).
    /// Each part keeps the names of its material slots (hull, trim, iron...) so a ship can
    /// paint it in its own colours. If the kit is missing, ShipBuilder falls back to primitives.
    /// </summary>
    public static class ShipKit
    {
        public readonly struct Piece
        {
            public readonly Mesh Mesh;
            public readonly string[] Slots;
            public Piece(Mesh mesh, string[] slots) { Mesh = mesh; Slots = slots; }
        }

        // One set of parts per model quality, loaded when first asked for.
        static readonly Dictionary<string, Piece>[] sets = new Dictionary<string, Piece>[3];

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { System.Array.Clear(sets, 0, sets.Length); solids = null; owned.Clear(); }

        // Ship parts (Tools/Blender/ship_kit.py), animal carvings (carving_kit.py) and world parts (Tools/Blender/world_kit.py). "Mid" and "Low" files
        // are the same parts with less detail (the scripts run with --mid or --low).
        static readonly string[] Files = { "ShipKit/ShipKit", "ShipKit/CarvingKit", "WorldKit/WorldKit" };
        static readonly string[] Suffix = { "Low", "Mid", "" };

        static readonly HashSet<Mesh> owned = new HashSet<Mesh>();

        /// <summary>Is this one of the kit's shared meshes (kept for the whole session, unlike one a ship made for itself)?</summary>
        public static bool Owns(Mesh mesh) => owned.Contains(mesh);

        static Dictionary<string, Piece> Load(ModelQuality.Level level)
        {
            var pieces = new Dictionary<string, Piece>();
            foreach (var file in Files)
            {
                var root = Resources.Load<GameObject>(file + Suffix[(int)level]);
                if (root == null) continue;
                foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
                {
                    var mr = mf.GetComponent<MeshRenderer>();
                    var mats = mr ? mr.sharedMaterials : new Material[0];
                    var slots = new string[mats.Length];
                    for (int i = 0; i < mats.Length; i++) slots[i] = mats[i] ? mats[i].name : "";
                    var mesh = KitPalette.Fold(mf.sharedMesh, ref slots);
                    pieces[mf.name] = new Piece(mesh, slots);
                    owned.Add(mesh);
                }
            }
            return pieces;
        }

        static Dictionary<string, Mesh> solids;

        /// <summary>The solid shape of a rock, round island or the wreck (Tools/Blender/world_colliders.py). The same at every
        /// model quality, so players with different settings hit the same things.</summary>
        public static Mesh Solid(string name)
        {
            if (solids == null)
            {
                solids = new Dictionary<string, Mesh>();
                var root = Resources.Load<GameObject>("WorldKit/WorldColliders");
                if (root) foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true)) solids[mf.name] = mf.sharedMesh;
            }
            return solids.TryGetValue(name, out var m) ? m : null;
        }

        public static bool TryGet(string name, out Piece piece)
        {
            var level = ModelQuality.Current;
            var pieces = sets[(int)level] ??= Load(level);
            return pieces.TryGetValue(name, out piece);
        }

        /// <summary>
        /// Places a kit part under <paramref name="parent"/>, with each material slot filled by
        /// <paramref name="slot"/>. Returns null when the kit lacks the part.
        /// </summary>
        public static GameObject Spawn(string piece, Transform parent, Vector3 localPos, Quaternion localRot, Vector3 scale,
            System.Func<string, Material> slot, string name = null)
        {
            if (!TryGet(piece, out var p)) return null;
            var go = new GameObject(name ?? piece);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
            go.transform.localScale = scale;
            go.AddComponent<MeshFilter>().sharedMesh = p.Mesh;
            var mats = new Material[p.Slots.Length];
            for (int i = 0; i < mats.Length; i++) mats[i] = KitPalette.For(p.Slots[i]) ?? slot(p.Slots[i]);
            go.AddComponent<MeshRenderer>().sharedMaterials = mats;
            return go;
        }
    }
}
