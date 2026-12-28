using System.Collections.Generic;
using UnityEngine;

namespace Naval
{
    /// <summary>
    /// Fixed colours of kit parts. A slot named "c_rrggbb" is painted, "g_rrggbb" glows, "d_rrggbb" is painted and seen
    /// from both sides (leaves, torn sails). Every painted slot of a part
    /// becomes one submesh that reads its colour from a shared palette texture, so a carving with a dozen colours
    /// costs one draw call instead of a dozen.
    /// </summary>
    public static class KitPalette
    {
        public const string Paint = "paint", Glow = "glowPaint", Leaf = "leafPaint";
        const int Size = 32;

        static Texture2D texture;
        static readonly Dictionary<Color32, int> cells = new();
        static Material paint, glow, leaf;
        static bool dirty;

        static Texture2D Texture
        {
            get
            {
                if (texture) return texture;
                cells.Clear();
                texture = new Texture2D(Size, Size, TextureFormat.RGBA32, false) { name = "Kit Palette", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
                return texture;
            }
        }

        /// <summary>The material for one of the two palette slots, or null for any other slot.</summary>
        public static Material For(string slot)
        {
            if (slot == Paint) { Flush(); return paint ? paint : paint = Make(false); }
            if (slot == Leaf) { Flush(); return leaf ? leaf : leaf = Make(false, true); }
            if (slot == Glow) { Flush(); return glow ? glow : glow = Make(true); }
            return null;
        }

        static Material Make(bool shine, bool bothSides = false)
        {
            var m = new Material(shine ? ShipMaterials.Emissive(Color.white, 1.7f) : ShipMaterials.Lit(Color.white, bothSides ? 0.08f : 0.24f, bothSides)) { name = shine ? "Kit Glow" : bothSides ? "Kit Leaf" : "Kit Paint" };
            m.SetTexture("_BaseMap", Texture);
            m.SetTexture("_MainTex", Texture);
            if (shine) m.SetTexture("_EmissionMap", Texture);
            return m;
        }

        static void Flush()
        {
            if (!dirty) return;
            dirty = false;
            Texture.Apply(false);
        }

        /// <summary>Where a colour ("c_rrggbb") sits on the palette, for meshes built in code with the Paint material.</summary>
        public static Vector2 At(string slot) => Cell(slot);

        static Vector2 Cell(string slot)
        {
            var tex = Texture;
            ColorUtility.TryParseHtmlString("#" + slot.Substring(2, 6), out var c);
            Color32 key = c;
            if (!cells.TryGetValue(key, out int i))
            {
                cells[key] = i = Mathf.Min(cells.Count, Size * Size - 1);
                tex.SetPixel(i % Size, i / Size, c);
                dirty = true;
            }
            return new Vector2((i % Size + 0.5f) / Size, (i / Size + 0.5f) / Size);
        }

        static string Shared(string slot) => slot.Length < 8 || slot[1] != '_' ? slot : slot[0] == 'c' ? Paint : slot[0] == 'g' ? Glow : slot[0] == 'd' ? Leaf : slot;

        /// <summary>Folds a part's painted slots together. Returns the part unchanged when it has none.</summary>
        public static Mesh Fold(Mesh mesh, ref string[] slots)
        {
            bool any = false;
            foreach (var s in slots) any |= Shared(s) != s;
            if (!any || !mesh.isReadable) return mesh;
            var v = mesh.vertices;
            var n = mesh.normals;
            var nv = new List<Vector3>(v.Length);
            var nn = new List<Vector3>(v.Length);
            var uv = new List<Vector2>(v.Length);
            var names = new List<string>();
            var tris = new List<List<int>>();
            var map = new Dictionary<int, int>();
            for (int s = 0; s < mesh.subMeshCount && s < slots.Length; s++)
            {
                string shared = Shared(slots[s]);
                var at = shared == slots[s] ? Vector2.zero : Cell(slots[s]);
                int k = names.IndexOf(shared);
                if (k < 0) { k = names.Count; names.Add(shared); tris.Add(new List<int>()); }
                map.Clear();
                foreach (int i in mesh.GetTriangles(s))
                {
                    if (!map.TryGetValue(i, out int j))
                    {
                        map[i] = j = nv.Count;
                        nv.Add(v[i]); nn.Add(n[i]); uv.Add(at);
                    }
                    tris[k].Add(j);
                }
            }
            var m = new Mesh { name = mesh.name };
            if (nv.Count > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            m.SetVertices(nv); m.SetNormals(nn); m.SetUVs(0, uv);
            m.subMeshCount = tris.Count;
            for (int k = 0; k < tris.Count; k++) m.SetTriangles(tris[k], k);
            m.RecalculateBounds();
            slots = names.ToArray();
            return m;
        }
    }
}
