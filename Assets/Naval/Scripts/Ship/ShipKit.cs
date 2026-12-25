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

        static Dictionary<string, Piece> pieces;
        static bool loadedRealistic;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => pieces = null;

        // Ship parts (Tools/Blender/ship_kit.py) and world parts (Tools/Blender/world_kit.py).
        static readonly string[] Files = { "ShipKit/ShipKit", "WorldKit/WorldKit" };
        // The realistic look (Tools/Blender/ship_kit_realistic.py) replaces the parts it has.
        static readonly string[] RealisticFiles = { "ShipKit/ShipKit", "WorldKit/WorldKit", "ShipKitRealistic/ShipKit" };

        static void Load()
        {
            pieces = new Dictionary<string, Piece>();
            loadedRealistic = ArtStyle.Realistic;
            foreach (var file in loadedRealistic ? RealisticFiles : Files)
            {
                var root = Resources.Load<GameObject>(file);
                if (root == null) continue;
                foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
                {
                    var mr = mf.GetComponent<MeshRenderer>();
                    var mats = mr ? mr.sharedMaterials : new Material[0];
                    var slots = new string[mats.Length];
                    for (int i = 0; i < mats.Length; i++) slots[i] = mats[i] ? mats[i].name : "";
                    pieces[mf.name] = new Piece(mf.sharedMesh, slots);
                }
            }
        }

        public static bool TryGet(string name, out Piece piece)
        {
            if (pieces == null || loadedRealistic != ArtStyle.Realistic) Load();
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
            for (int i = 0; i < mats.Length; i++) mats[i] = slot(p.Slots[i]);
            go.AddComponent<MeshRenderer>().sharedMaterials = mats;
            return go;
        }
    }
}
