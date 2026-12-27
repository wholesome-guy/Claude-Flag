using System.Collections.Generic;
using UnityEngine;

namespace Naval
{
    /// <summary>
    /// Trinket pictures. Each trinket can have a texture at Resources/TrinketIcons/&lt;id&gt;
    /// (Assets/Naval/Resources/TrinketIcons/compass.png, ...). Until it has one, a coloured badge with
    /// its initials stands in, so new trinkets never need art to show up.
    /// </summary>
    public static class TrinketIcons
    {
        // Folder, then id: looked up without building the "folder/id" path, which the HUD did many times a frame.
        static readonly Dictionary<string, Dictionary<string, Texture2D>> cache = new();

        public static Texture2D Get(string id) => Load("TrinketIcons", id);

        /// <summary>A generated icon from Resources/&lt;folder&gt;/&lt;id&gt; (TrinketIcons, GunIcons, CardIcons), or null.</summary>
        public static Texture2D Load(string folder, string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            if (!cache.TryGetValue(folder, out var inFolder)) cache[folder] = inFolder = new Dictionary<string, Texture2D>();
            if (inFolder.TryGetValue(id, out var t)) return t;
            t = Resources.Load<Texture2D>(folder + "/" + id);
            inFolder[id] = t;
            return t;
        }

        static readonly Dictionary<Goods, Texture2D> goodsIcons = new();

        /// <summary>The HudIcons picture for a kind of goods (Resources/HudIcons/&lt;goods in lower case&gt;), or null.</summary>
        public static Texture2D GoodsIcon(Goods g)
        {
            if (goodsIcons.TryGetValue(g, out var t)) return t;
            t = Load("HudIcons", g.ToString().ToLowerInvariant());
            goodsIcons[g] = t;
            return t;
        }

        /// <summary>The trinket's picture in <paramref name="r"/>; <paramref name="locked"/> shows a dark silhouette.</summary>
        public static void Draw(Rect r, Trinket t, bool locked = false)
        {
            var tex = t != null ? Get(t.id) : null;
            if (tex != null)
            {
                var old = GUI.color;
                GUI.color = locked ? new Color(0f, 0f, 0f, 0.65f) : Color.white;
                GUI.DrawTexture(r, tex, ScaleMode.ScaleToFit, true);
                GUI.color = old;
                return;
            }

            // Placeholder badge: a ring in the trinket's own colour, with its initials.
            Color hue = t != null ? Tint(t.id) : UIKit.Muted;
            float rad = r.width * 0.5f;
            UIKit.Box(r, locked ? new Color(1f, 1f, 1f, 0.04f) : UIKit.WithAlpha(hue * 0.35f, 0.95f), rad);
            UIKit.Outline(r, locked ? new Color(1f, 1f, 1f, 0.12f) : UIKit.WithAlpha(hue, 0.9f), Mathf.Max(1.5f, r.width * 0.05f), rad);
            string mark = locked || t == null ? "?" : Initials(t.title);
            UIKit.Text(r, mark, Mathf.RoundToInt(r.height * 0.36f), locked ? UIKit.Muted : UIKit.Cream, true, TextAnchor.MiddleCenter);
        }

        static Color Tint(string id)
        {
            uint h = 2166136261;
            foreach (char c in id) h = (h ^ c) * 16777619;
            return Color.HSVToRGB((h % 360) / 360f, 0.55f, 0.95f);
        }

        /// <summary>"Lucky Compass" -> "LC"; skips little words like "of".</summary>
        static string Initials(string title)
        {
            string s = "";
            foreach (var word in title.Split(' '))
            {
                if (word.Length == 0 || char.IsLower(word[0])) continue;
                s += word[0];
                if (s.Length == 2) break;
            }
            return s.Length > 0 ? s : title.Substring(0, 1);
        }
    }
}
