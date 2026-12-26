using UnityEngine;

namespace Naval
{
    /// <summary>
    /// Shared look for the IMGUI screens: ink panels with gold edges, rounded bars, pills and buttons,
    /// text with a drop shadow, and a scale so the UI is the same size on any screen.
    /// Call <see cref="Begin"/> at the top of OnGUI and lay out in the size it returns.
    /// </summary>
    public static class UIKit
    {
        // Theme
        public static readonly Color Ink = new(0.06f, 0.07f, 0.09f, 0.86f);
        public static readonly Color InkSoft = new(0.06f, 0.07f, 0.09f, 0.6f);
        public static readonly Color Edge = new(0.86f, 0.68f, 0.33f, 0.55f);
        public static readonly Color Gold = new(1f, 0.79f, 0.32f);
        public static readonly Color Cream = new(0.97f, 0.93f, 0.83f);
        public static readonly Color Muted = new(0.72f, 0.69f, 0.62f);
        public static readonly Color Red = new(0.92f, 0.32f, 0.26f);
        public static readonly Color Green = new(0.38f, 0.85f, 0.48f);
        public static readonly Color Sea = new(0.45f, 0.78f, 1f);
        public static readonly Color Track = new(0f, 0f, 0f, 0.5f);

        /// <summary>UI scale factor: 1 at 900 px tall.</summary>
        public static float Scale { get; private set; } = 1f;

        static GUIStyle baseStyle;
        static Texture2D white;

        /// <summary>Set the scaled matrix and return the virtual screen size to lay out in.</summary>
        public static Vector2 Begin()
        {
            Scale = Mathf.Clamp(Screen.height / 900f, 0.7f, 2f);
            GUI.matrix = Matrix4x4.Scale(new Vector3(Scale, Scale, 1f));
            if (white == null) white = Texture2D.whiteTexture;
            if (baseStyle == null)
            {
                baseStyle = new GUIStyle(GUI.skin.label) { richText = false, clipping = TextClipping.Overflow };
                baseStyle.padding = new RectOffset(0, 0, 0, 0);
                baseStyle.margin = new RectOffset(0, 0, 0, 0);
                // The skin's label changes colour on hover/focus: every state looks the same here.
                SetColor(baseStyle, Color.white);
            }
            return new Vector2(Screen.width / Scale, Screen.height / Scale);
        }

        /// <summary>A world point to UI coordinates. z is the camera depth (negative = behind).</summary>
        public static Vector3 WorldToUI(Camera cam, Vector3 world)
        {
            Vector3 sp = cam.WorldToScreenPoint(world);
            return new Vector3(sp.x / Scale, (Screen.height - sp.y) / Scale, sp.z);
        }

        // ---------- shapes ----------

        public static void Box(Rect r, Color c, float radius = 0f)
        {
            if (c.a <= 0f) return;
            GUI.DrawTexture(r, white, ScaleMode.StretchToFill, true, 0f, c, 0f, radius);
        }

        /// <summary>Draw a sprite (from an atlas) stretched over <paramref name="r"/>, tinted by <paramref name="tint"/>.</summary>
        public static void Sprite(Rect r, UnityEngine.Sprite s, Color? tint = null)
        {
            if (s == null) return;
            var t = s.texture;
            var tr = s.textureRect;
            var uv = new Rect(tr.x / t.width, tr.y / t.height, tr.width / t.width, tr.height / t.height);
            var old = GUI.color;
            GUI.color = tint ?? Color.white;
            GUI.DrawTextureWithTexCoords(r, t, uv, true);
            GUI.color = old;
        }

        /// <summary>
        /// Nine-slice a sprite over <paramref name="r"/> using its own border (set in the sprite import),
        /// with the corners drawn at <paramref name="scale"/> of their pixel size. Corners shrink to fit small
        /// rects. <paramref name="center"/> false leaves the middle empty, for frames around our own fill.
        /// </summary>
        public static void NineSlice(Rect r, UnityEngine.Sprite s, float scale, bool center = true, Color? tint = null)
        {
            if (s == null) return;
            var t = s.texture; var tr = s.textureRect; var b = s.border;   // x left, y bottom, z right, w top (pixels)
            float l = b.x * scale, rt = b.z * scale, tp = b.w * scale, bt = b.y * scale;
            float fx = Mathf.Min(1f, r.width / Mathf.Max(1f, l + rt)), fy = Mathf.Min(1f, r.height / Mathf.Max(1f, tp + bt));
            l *= fx; rt *= fx; tp *= fy; bt *= fy;
            float[] xs = { r.x, r.x + l, r.xMax - rt, r.xMax };
            float[] ys = { r.y, r.y + tp, r.yMax - bt, r.yMax };
            // UV columns left to right, rows top to bottom (UVs run bottom-up).
            float[] us = { tr.x, tr.x + b.x, tr.xMax - b.z, tr.xMax };
            float[] vs = { tr.yMax, tr.yMax - b.w, tr.y + b.y, tr.y };
            var old = GUI.color;
            GUI.color = tint ?? Color.white;
            for (int j = 0; j < 3; j++)
                for (int i = 0; i < 3; i++)
                {
                    if (!center && i == 1 && j == 1) continue;
                    var cell = new Rect(xs[i], ys[j], xs[i + 1] - xs[i], ys[j + 1] - ys[j]);
                    if (cell.width <= 0f || cell.height <= 0f) continue;
                    var uv = new Rect(us[i] / t.width, vs[j + 1] / t.height, (us[i + 1] - us[i]) / t.width, (vs[j] - vs[j + 1]) / t.height);
                    GUI.DrawTextureWithTexCoords(cell, t, uv, true);
                }
            GUI.color = old;
        }

        /// <summary>The Steampunk UI pack sprites, when this machine has the pack; null otherwise.</summary>
        static AssetLibrary Steam
        {
            get
            {
                var lib = AssetLibrary.I;
                return lib != null && lib.uiPanelFrame != null && lib.uiButton != null ? lib : null;
            }
        }

        public static void Outline(Rect r, Color c, float width, float radius)
        {
            GUI.DrawTexture(r, white, ScaleMode.StretchToFill, true, 0f, c, width, radius);
        }

        /// <summary>The standard panel: soft shadow, ink fill, thin gold edge.</summary>
        public static void Panel(Rect r, Color? edge = null, float radius = 10f, Color? fill = null)
        {
            var steam = Steam;
            if (steam != null)
            {
                // Riveted copper frame around our own dark fill, so text stays easy to read.
                float k = Mathf.Clamp(Mathf.Min(r.width, r.height) / 230f, 0.13f, 0.24f);
                float inset = 34f * k;
                Box(new Rect(r.x + 2, r.y + 4, r.width, r.height), new Color(0f, 0f, 0f, 0.28f), radius + 2);
                NineSlice(r, steam.uiPanelFrame, k, false);
                Box(new Rect(r.x + inset, r.y + inset, r.width - inset * 2f, r.height - inset * 2f), fill ?? Ink, Mathf.Max(2f, radius * 0.5f));
                if (edge.HasValue) Outline(new Rect(r.x + inset - 1f, r.y + inset - 1f, r.width - inset * 2f + 2f, r.height - inset * 2f + 2f), edge.Value, 1.5f, Mathf.Max(2f, radius * 0.5f));
                return;
            }
            Box(new Rect(r.x + 2, r.y + 4, r.width, r.height), new Color(0f, 0f, 0f, 0.28f), radius + 2);
            Box(r, fill ?? Ink, radius);
            // A faint lighter band at the top.
            Box(new Rect(r.x + 1, r.y + 1, r.width - 2, Mathf.Min(r.height * 0.45f, 24f)), new Color(1f, 1f, 1f, 0.035f), radius - 1);
            Outline(r, edge ?? Edge, 1.5f, radius);
        }

        public static void Bar(Rect r, float v, Color fill, float radius = -1f)
        {
            if (radius < 0f) radius = r.height * 0.5f;
            Box(r, Track, radius);
            v = Mathf.Clamp01(v);
            if (v > 0f)
            {
                float w = Mathf.Max(r.height, r.width * v);
                var f = new Rect(r.x, r.y, w, r.height);
                Box(f, fill, radius);
                Box(new Rect(f.x + 1, f.y + 1, f.width - 2, f.height * 0.42f), new Color(1f, 1f, 1f, 0.22f), radius);
            }
            Outline(r, new Color(0f, 0f, 0f, 0.6f), 1f, radius);
        }

        /// <summary>A bar split into equal pips, e.g. cargo slots or sail levels.</summary>
        public static void Pips(Rect r, int filled, int count, Color fill, float gap = 3f)
        {
            if (count <= 0) return;
            float w = (r.width - gap * (count - 1)) / count;
            for (int i = 0; i < count; i++)
            {
                var p = new Rect(r.x + i * (w + gap), r.y, w, r.height);
                Box(p, Track, 3f);
                if (i < filled)
                {
                    Box(p, fill, 3f);
                    Box(new Rect(p.x + 1, p.y + 1, p.width - 2, p.height * 0.4f), new Color(1f, 1f, 1f, 0.22f), 3f);
                }
            }
        }

        public static void Line(Rect r, Color c) => Box(r, c);

        // ---------- text ----------

        public static GUIStyle Style(int size, bool bold = false, TextAnchor anchor = TextAnchor.MiddleLeft, bool wrap = false)
        {
            var s = new GUIStyle(baseStyle) { fontSize = size, fontStyle = bold ? FontStyle.Bold : FontStyle.Normal, alignment = anchor, wordWrap = wrap };
            SetColor(s, Color.white);
            return s;
        }

        /// <summary>The same text colour, and no background, in every state (no hover or focus highlight).</summary>
        public static void SetColor(GUIStyle st, Color c)
        {
            foreach (var state in new[] { st.normal, st.hover, st.active, st.focused, st.onNormal, st.onHover, st.onActive, st.onFocused })
            {
                state.textColor = c;
                state.background = null;
            }
        }

        static GUIStyle scratch;

        /// <summary>
        /// Draw a label at the real screen resolution. The UI is laid out in a scaled matrix; text drawn
        /// through it is rasterised at its small size and then stretched, which looks soft and pixelated.
        /// Here the font size is scaled instead and the matrix scale is undone for the draw.
        /// </summary>
        static void CrispLabel(Rect r, string text, GUIStyle st, Color c)
        {
            SetColor(st, c);
            float k = Scale;
            if (Mathf.Approximately(k, 1f)) { GUI.Label(r, text, st); return; }
            int size = st.fontSize;
            st.fontSize = Mathf.Max(1, Mathf.RoundToInt(size * k));
            var m = GUI.matrix;
            GUI.matrix = m * Matrix4x4.Scale(new Vector3(1f / k, 1f / k, 1f));
            GUI.Label(new Rect(r.x * k, r.y * k, r.width * k, r.height * k), text, st);
            GUI.matrix = m;
            st.fontSize = size;
        }

        /// <summary>Text with a drop shadow so it reads on sea, sky and sails.</summary>
        public static void Text(Rect r, string text, int size, Color color, bool bold = false, TextAnchor anchor = TextAnchor.MiddleLeft, bool wrap = false)
        {
            if (string.IsNullOrEmpty(text)) return;
            scratch ??= new GUIStyle(baseStyle);
            scratch.fontSize = size;
            scratch.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            scratch.alignment = anchor;
            scratch.wordWrap = wrap;
            CrispLabel(new Rect(r.x + 1, r.y + 1.5f, r.width, r.height), text, scratch, new Color(0f, 0f, 0f, color.a * 0.75f));
            CrispLabel(r, text, scratch, color);
        }

        public static float TextWidth(string text, int size, bool bold = false)
        {
            scratch ??= new GUIStyle(baseStyle);
            scratch.fontSize = size;
            scratch.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            scratch.wordWrap = false;
            // Measured at the size it's drawn at (see CrispLabel), back in layout units.
            float k = Scale;
            scratch.fontSize = Mathf.Max(1, Mathf.RoundToInt(size * k));
            return scratch.CalcSize(new GUIContent(text)).x / k;
        }

        public static float TextHeight(string text, int size, float width, bool bold = false)
        {
            scratch ??= new GUIStyle(baseStyle);
            scratch.fontSize = size;
            scratch.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            scratch.wordWrap = true;
            float k = Scale;
            scratch.fontSize = Mathf.Max(1, Mathf.RoundToInt(size * k));
            return scratch.CalcHeight(new GUIContent(text), width * k) / k;
        }

        /// <summary>A rounded pill sized to its text, drawn at (x, y). Returns its rect.</summary>
        public static Rect Pill(float x, float y, string text, Color fill, Color textColor, int size = 12, bool alignRight = false)
        {
            float w = TextWidth(text, size, true) + 16f, h = size + 10f;
            var r = new Rect(alignRight ? x - w : x, y, w, h);
            Box(r, fill, h * 0.5f);
            Text(r, text, size, textColor, true, TextAnchor.MiddleCenter);
            return r;
        }

        /// <summary>A small square key cap, e.g. [Q].</summary>
        public static void Key(Rect r, string key, bool lit = true)
        {
            Box(r, lit ? new Color(0.95f, 0.9f, 0.78f, 0.95f) : new Color(1f, 1f, 1f, 0.15f), 4f);
            Box(new Rect(r.x, r.yMax - 3, r.width, 3), new Color(0f, 0f, 0f, 0.3f), 2f);
            Text(new Rect(r.x, r.y - 1, r.width, r.height), key, Mathf.RoundToInt(r.height * 0.55f), lit ? new Color(0.1f, 0.08f, 0.06f) : Muted, true, TextAnchor.MiddleCenter);
        }

        /// <summary>A heading in small spaced capitals with a gold rule after it.</summary>
        public static void Heading(Rect r, string text, Color? color = null)
        {
            Text(r, text, 11, color ?? Gold, true);
            float w = TextWidth(text, 11, true) + 8f;
            if (w < r.width) Line(new Rect(r.x + w, r.y + r.height * 0.5f, r.width - w, 1f), new Color(Edge.r, Edge.g, Edge.b, 0.35f));
        }

        // ---------- buttons ----------

        /// <summary>A themed button. Primary buttons are gold.</summary>
        public static bool Button(Rect r, string text, bool primary = false, int size = 16, bool enabled = true)
        {
            bool hover = enabled && r.Contains(Event.current.mousePosition);
            var steam = Steam;
            if (steam != null)
            {
                Box(new Rect(r.x + 1, r.y + 3, r.width, r.height), new Color(0f, 0f, 0f, 0.3f), Mathf.Min(10f, r.height * 0.5f));
                if (primary && steam.uiButtonPrimary != null)
                {
                    NineSlice(r, steam.uiButtonPrimary, r.height / 234f * 0.9f, true, enabled ? Color.white : new Color(0.5f, 0.5f, 0.5f, 0.7f));
                    if (hover) Box(new Rect(r.x + 4, r.y + 4, r.width - 8, r.height - 8), new Color(1f, 0.9f, 0.6f, 0.12f), 4f);
                }
                else
                {
                    var plate = hover && steam.uiButtonHover != null ? steam.uiButtonHover : steam.uiButton;
                    NineSlice(r, plate, r.height / 254f, true, enabled ? Color.white : new Color(0.55f, 0.55f, 0.55f, 0.6f));
                }
                Color stc = primary ? new Color(1f, 0.93f, 0.8f) : !enabled ? Muted : hover ? Gold : Cream;
                Text(r, text, size, stc, true, TextAnchor.MiddleCenter);
                return enabled && GUI.Button(r, GUIContent.none, GUIStyle.none);
            }
            Color fill = primary
                ? (hover ? new Color(1f, 0.85f, 0.45f) : Gold)
                : (hover ? new Color(0.22f, 0.2f, 0.17f, 0.95f) : new Color(0.13f, 0.12f, 0.11f, 0.92f));
            if (!enabled) fill = new Color(0.1f, 0.1f, 0.1f, 0.6f);
            float radius = Mathf.Min(10f, r.height * 0.5f);
            Box(new Rect(r.x + 1, r.y + 3, r.width, r.height), new Color(0f, 0f, 0f, 0.3f), radius);
            Box(r, fill, radius);
            Box(new Rect(r.x + 1, r.y + 1, r.width - 2, r.height * 0.45f), new Color(1f, 1f, 1f, primary ? 0.18f : 0.05f), radius);
            Outline(r, primary ? new Color(0.5f, 0.33f, 0.08f, 0.9f) : (hover ? Gold : Edge), 1.5f, radius);
            Color tc = primary ? new Color(0.16f, 0.1f, 0.03f) : enabled ? Cream : Muted;
            if (primary)
            {
                // No shadow on the gold face: it reads cleaner.
                scratch ??= new GUIStyle(baseStyle);
                scratch.fontSize = size; scratch.fontStyle = FontStyle.Bold; scratch.alignment = TextAnchor.MiddleCenter; scratch.wordWrap = false;
                CrispLabel(r, text, scratch, tc);
            }
            else Text(r, text, size, tc, true, TextAnchor.MiddleCenter);
            return enabled && GUI.Button(r, GUIContent.none, GUIStyle.none);
        }

        /// <summary>Darken the whole screen behind a menu.</summary>
        public static void Dim(Vector2 size, float alpha = 0.55f) => Box(new Rect(0, 0, size.x, size.y), new Color(0.01f, 0.02f, 0.04f, alpha));

        public static string Clock(float seconds)
        {
            int s = Mathf.Max(0, Mathf.FloorToInt(seconds));
            return $"{s / 60}:{s % 60:00}";
        }

        public static string Distance(float m) => m >= 1000f ? $"{m / 1000f:0.0} km" : $"{m:0} m";

        public static Color WithAlpha(Color c, float a) { c.a = a; return c; }
    }
}
