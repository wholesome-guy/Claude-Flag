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

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => pieces = null;

        static void Load()
        {
            pieces = new Dictionary<string, Piece>();
            var root = Resources.Load<GameObject>("ShipKit/ShipKit");
            if (root == null) return;
            foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
            {
                var mr = mf.GetComponent<MeshRenderer>();
                var mats = mr ? mr.sharedMaterials : new Material[0];
                var slots = new string[mats.Length];
                for (int i = 0; i < mats.Length; i++) slots[i] = mats[i] ? mats[i].name : "";
                pieces[mf.name] = new Piece(mf.sharedMesh, slots);
            }
        }

        public static bool TryGet(string name, out Piece piece)
        {
            if (pieces == null) Load();
            return pieces.TryGetValue(name, out piece);
        }
    }
}
