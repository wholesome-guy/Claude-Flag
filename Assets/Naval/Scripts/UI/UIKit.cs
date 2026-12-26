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
            // Cell edges on whole screen pixels: at fractional UI scales, unsnapped cells leave hairline
            // gaps between them that show as dark lines across the plate.
            float[] xs = { Snap(r.x), Snap(r.x + l), Snap(r.xMax - rt), Snap(r.xMax) };
            float[] ys = { Snap(r.y), Snap(r.y + tp), Snap(r.yMax - bt), Snap(r.yMax) };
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

        /// <summary>Round a UI coordinate to a whole screen pixel.</summary>
        public static float Snap(float v) => Mathf.Round(v * Scale) / Scale;

        /// <summary>The Steampunk UI pack sprites, when this machine has the pack; null otherwise.</summary>
        public static AssetLibrary Steam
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
                float k = Mathf.Clamp(Mathf.Min(r.width, r.height) / 420f, 0.09f, 0.2f);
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
            var steam = Steam;
            if (steam != null && steam.uiBarTrack != null)
            {
                // Dark Steampunk track; the fill in its colour with the pack's copper texture over it.
                Sprite(new Rect(r.x - 2, r.y - 1, r.width + 4, r.height + 2), steam.uiBarTrack);
                v = Mathf.Clamp01(v);
                if (v > 0f)
                {
                    float fw = Mathf.Max(r.height, r.width * v);
                    var f = new Rect(r.x, r.y + 1, fw, r.height - 2);
                    Box(f, fill, f.height * 0.5f);
                    if (steam.uiBarFill != null) Sprite(f, steam.uiBarFill, new Color(1f, 1f, 1f, 0.35f));
                    Box(new Rect(f.x + 2, f.y + 1, f.width - 4, f.height * 0.35f), new Color(1f, 1f, 1f, 0.25f), f.height * 0.3f);
                }
                return;
            }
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
            // State by state: this runs for every label drawn, and an array of the eight allocated each time.
            Paint(st.normal, c); Paint(st.hover, c); Paint(st.active, c); Paint(st.focused, c);
            Paint(st.onNormal, c); Paint(st.onHover, c); Paint(st.onActive, c); Paint(st.onFocused, c);
        }

        static void Paint(GUIStyleState state, Color c) { state.textColor = c; state.background = null; }

        static readonly GUIContent measure = new GUIContent();
        static GUIContent Measure(string text) { measure.text = text; return measure; }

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

        static GUIStyle juicy;

        /// <summary>
        /// Game-juice text for damage, XP and level numbers: the bold display font, a thick dark outline,
        /// a drop shadow and a light bevel along the top, centred on c and tilted by angle degrees.
        /// </summary>
        public static void Juicy(Vector2 c, string text, float size, Color fill, float alpha = 1f, float angle = 0f, Color? outline = null)
        {
            if (string.IsNullOrEmpty(text) || alpha <= 0.01f || size < 2f) return;
            if (juicy == null)
            {
                juicy = new GUIStyle(baseStyle) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold, wordWrap = false };
                var lib = AssetLibrary.I;
                if (lib != null && lib.numberFont != null) { juicy.font = lib.numberFont; juicy.fontStyle = FontStyle.Normal; }
            }
            juicy.fontSize = Mathf.RoundToInt(size);
            float w = size * (text.Length * 0.75f + 2f), h = size * 1.5f;
            var r = new Rect(c.x - w * 0.5f, c.y - h * 0.5f, w, h);
            // Playtest 10: flat text, no outline, bevel or tilt (it read as too cartoonish).
            // A soft offset shadow is all that keeps it readable over bright sea and sails.
            float t = Mathf.Max(1f, size * 0.05f);
            CrispLabel(new Rect(r.x + t, r.y + t * 1.4f, w, h), text, juicy, new Color(0f, 0f, 0f, 0.5f * alpha));
            Color f = fill; f.a = alpha;
            CrispLabel(r, text, juicy, f);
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
            return scratch.CalcSize(Measure(text)).x / k;
        }

        public static float TextHeight(string text, int size, float width, bool bold = false)
        {
            scratch ??= new GUIStyle(baseStyle);
            scratch.fontSize = size;
            scratch.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            scratch.wordWrap = true;
            float k = Scale;
            scratch.fontSize = Mathf.Max(1, Mathf.RoundToInt(size * k));
            return scratch.CalcHeight(Measure(text), width * k) / k;
        }

        /// <summary>A rounded pill sized to its text, drawn at (x, y). Returns its rect.</summary>
        public static Rect Pill(float x, float y, string text, Color fill, Color textColor, int size = 12, bool alignRight = false)
        {
            float w = TextWidth(text, size, true) + 16f, h = size + 10f;
            var r = new Rect(alignRight ? x - w : x, y, w, h);
            var steam = Steam;
            if (steam != null)
            {
                // A small brass-capped plate tinted with the pill's colour; dark text turns light to stay readable.
                w += 14f; r = new Rect(alignRight ? x - w : x, y, w, h);
                var tint = Color.Lerp(Color.white, new Color(fill.r, fill.g, fill.b, 1f), 0.55f);
                tint.a = Mathf.Max(0.6f, fill.a);
                NineSlice(r, steam.uiButton, h / 254f, true, tint);
                float lum = textColor.r * 0.3f + textColor.g * 0.59f + textColor.b * 0.11f;
                Text(r, text, size, lum < 0.45f ? Cream : textColor, true, TextAnchor.MiddleCenter);
                return r;
            }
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
        /// <summary>One option of a set (push-to-talk/open mic, windowed/fullscreen, quality):
        /// the active one gets a lit gold frame, the others are dimmed, so you can see what's on.</summary>
        public static bool Choice(Rect r, string text, bool selected, int size = 12)
        {
            float radius = Mathf.Min(10f, r.height * 0.5f);
            if (selected)
            {
                float pulse = 0.75f + 0.25f * Mathf.Sin(Time.unscaledTime * 3f);
                Box(new Rect(r.x - 4f, r.y - 4f, r.width + 8f, r.height + 8f), new Color(Gold.r, Gold.g, Gold.b, 0.9f * pulse), radius + 4f);
            }
            bool clicked = Button(r, text, selected, size);
            if (!selected) Box(r, new Color(0f, 0f, 0f, 0.42f), radius);
            return clicked;
        }

        public static bool Button(Rect r, string text, bool primary = false, int size = 16, bool enabled = true)
        {
            bool hover = enabled && r.Contains(Event.current.mousePosition);
            var steam = Steam;
            if (steam != null)
            {
                // Every button is the same brass-capped plate with cream lettering that turns gold on hover.
                // Hovering eases the plate up in size and lights it; pressing pushes it in a little.
                float t = HoverAnim(r, text, hover);
                bool pressed = hover && UnityEngine.InputSystem.Mouse.current != null && UnityEngine.InputSystem.Mouse.current.leftButton.isPressed;
                float grow = pressed ? -0.03f : 0.05f * t;
                var d = new Rect(r.x - r.width * grow * 0.5f, r.y - r.height * grow * 0.5f, r.width * (1f + grow), r.height * (1f + grow));
                Box(new Rect(d.x + 1, d.y + 3 + 2f * t, d.width, d.height), new Color(0f, 0f, 0f, 0.3f + 0.15f * t), Mathf.Min(10f, d.height * 0.5f));
                var plate = t > 0.5f && steam.uiButtonHover != null ? steam.uiButtonHover : steam.uiButton;
                NineSlice(d, plate, d.height / 254f, true, enabled ? Color.white : new Color(0.55f, 0.55f, 0.55f, 0.6f));
                Color stc = !enabled ? Muted : Color.Lerp(Cream, Gold, t);
                Text(d, text, Mathf.RoundToInt(size * (1f + grow * 0.6f)), stc, true, TextAnchor.MiddleCenter);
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

        static readonly System.Collections.Generic.Dictionary<int, float> hoverAnims = new();

        /// <summary>0..1 hover amount for a button, eased over a few frames (keyed by its text and place).</summary>
        static float HoverAnim(Rect r, string text, bool hover)
        {
            int key = (text?.GetHashCode() ?? 0) ^ (Mathf.RoundToInt(r.x) * 73856093) ^ (Mathf.RoundToInt(r.y) * 19349663);
            hoverAnims.TryGetValue(key, out float t);
            if (Event.current.type == EventType.Repaint)
            {
                t = Mathf.MoveTowards(t, hover ? 1f : 0f, Time.unscaledDeltaTime * 9f);
                if (t <= 0f) hoverAnims.Remove(key); else hoverAnims[key] = t;
            }
            return t * t * (3f - 2f * t);
        }

        /// <summary>The level badge: a brass gear (Steampunk pack) with the number in it, else a gold disc.
        /// <paramref name="spin"/> turns the gear (degrees), e.g. while level-ups are waiting.</summary>
        public static void LevelBadge(Rect r, int level, float spin = 0f)
        {
            var lib = Steam;
            if (lib != null && lib.uiGear != null)
            {
                Box(new Rect(r.x + r.width * 0.18f, r.y + r.height * 0.18f, r.width * 0.64f, r.height * 0.64f), new Color(0.1f, 0.07f, 0.04f, 0.95f), r.width * 0.32f);
                var m = GUI.matrix;
                if (spin != 0f) GUI.matrix = m * Matrix4x4.TRS(r.center, Quaternion.Euler(0f, 0f, spin), Vector3.one) * Matrix4x4.Translate(-r.center);
                Sprite(r, lib.uiGear);
                GUI.matrix = m;
                Text(r, level.ToString(), Mathf.RoundToInt(r.height * 0.42f), Gold, true, TextAnchor.MiddleCenter);
                return;
            }
            Box(r, Gold, r.width * 0.5f);
            Text(r, level.ToString(), Mathf.RoundToInt(r.height * 0.5f), new Color(0.2f, 0.12f, 0.03f), true, TextAnchor.MiddleCenter);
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
