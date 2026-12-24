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

        public static void Outline(Rect r, Color c, float width, float radius)
        {
            GUI.DrawTexture(r, white, ScaleMode.StretchToFill, true, 0f, c, width, radius);
        }

        /// <summary>The standard panel: soft shadow, ink fill, thin gold edge.</summary>
        public static void Panel(Rect r, Color? edge = null, float radius = 10f, Color? fill = null)
        {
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
            s.normal.textColor = Color.white;
            return s;
        }

        static GUIStyle scratch;

        /// <summary>Text with a drop shadow so it reads on sea, sky and sails.</summary>
        public static void Text(Rect r, string text, int size, Color color, bool bold = false, TextAnchor anchor = TextAnchor.MiddleLeft, bool wrap = false)
        {
            if (string.IsNullOrEmpty(text)) return;
            scratch ??= new GUIStyle(baseStyle);
            scratch.fontSize = size;
            scratch.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            scratch.alignment = anchor;
            scratch.wordWrap = wrap;
            scratch.normal.textColor = new Color(0f, 0f, 0f, color.a * 0.75f);
            GUI.Label(new Rect(r.x + 1, r.y + 1.5f, r.width, r.height), text, scratch);
            scratch.normal.textColor = color;
            GUI.Label(r, text, scratch);
        }

        public static float TextWidth(string text, int size, bool bold = false)
        {
            scratch ??= new GUIStyle(baseStyle);
            scratch.fontSize = size;
            scratch.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            scratch.wordWrap = false;
            return scratch.CalcSize(new GUIContent(text)).x;
        }

        public static float TextHeight(string text, int size, float width, bool bold = false)
        {
            scratch ??= new GUIStyle(baseStyle);
            scratch.fontSize = size;
            scratch.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            scratch.wordWrap = true;
            return scratch.CalcHeight(new GUIContent(text), width);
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
                scratch.normal.textColor = tc;
                GUI.Label(r, text, scratch);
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
