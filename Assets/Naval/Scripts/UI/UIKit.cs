using UnityEngine;

namespace Naval
{
    /// <summary>
    /// Shared look for the IMGUI screens, taken from the JACKDAW title logo: warm wine-black panels with a
    /// gold bevel, crimson for the main action and anything selected, gold for headings and highlights,
    /// cream for text. Rounded bars, pills and buttons, text with a drop shadow, and a scale so the UI is
    /// the same size on any screen. Call <see cref="Begin"/> at the top of OnGUI and lay out in the size it returns.
    /// Spacing follows an 8-unit grid (<see cref="Gap"/>, <see cref="Pad"/>, <see cref="Section"/>).
    ///
    /// Colour meaning comes before the theme: <b>yellow</b> (<see cref="Gold"/>) is where the player's eye should
    /// go (a key to press, the level number), <b>green</b> (<see cref="Green"/>) says "you did it". Only what does
    /// neither takes the theme's wine, crimson and brass.
    /// </summary>
    public static class UIKit
    {
        // Theme: the title logo's colours.
        /// <summary>Panel fill: a warm, red-tinted near-black.</summary>
        public static readonly Color Ink = new(0.075f, 0.035f, 0.04f, 0.9f);
        /// <summary>Lighter-weight HUD panels that sit over the sea.</summary>
        public static readonly Color InkSoft = new(0.075f, 0.035f, 0.04f, 0.84f);
        /// <summary>Full windows (haven, settings, pause, results): nearly opaque.</summary>
        public static readonly Color InkDeep = new(0.06f, 0.028f, 0.032f, 0.96f);
        /// <summary>The thin gold bevel on panels and secondary buttons.</summary>
        public static readonly Color Edge = new(0.78f, 0.56f, 0.22f, 0.75f);
        public static readonly Color Gold = new(1f, 0.79f, 0.32f);
        public static readonly Color GoldDeep = new(0.66f, 0.46f, 0.16f);
        /// <summary>The logo's lettering: main actions, selected tabs and options.</summary>
        public static readonly Color Crimson = new(0.56f, 0.09f, 0.11f);
        public static readonly Color CrimsonBright = new(0.74f, 0.15f, 0.16f);
        public static readonly Color CrimsonDeep = new(0.3f, 0.045f, 0.06f);
        /// <summary>Inside of a brass button: the main action and the selected option (the logo's crimson). The project
        /// renders in linear colour, so these tints show brighter than their numbers suggest.</summary>
        public static readonly Color FaceCrimson = new(0.5f, 0.085f, 0.095f);
        public static readonly Color FaceCrimsonHover = new(0.66f, 0.14f, 0.14f);
        /// <summary>Inside of every other brass button: wine-black, warming toward wine on hover.</summary>
        public static readonly Color FaceWine = new(0.21f, 0.075f, 0.08f);
        public static readonly Color FaceWineHover = new(0.4f, 0.11f, 0.12f);
        public static readonly Color Cream = new(0.97f, 0.93f, 0.83f);
        public static readonly Color Muted = new(0.76f, 0.68f, 0.6f);
        public static readonly Color Red = new(0.95f, 0.33f, 0.26f);
        public static readonly Color Green = new(0.38f, 0.85f, 0.48f);
        public static readonly Color Sea = new(0.45f, 0.78f, 1f);
        public static readonly Color Track = new(0.03f, 0.01f, 0.015f, 0.6f);

        // Spacing: an 8-unit grid.
        /// <summary>Between related items (a button and its note, rows in a list).</summary>
        public const float Gap = 8f;
        /// <summary>Inside a panel, from its edge to its content; also the screen margin for the HUD.</summary>
        public const float Pad = 16f;
        /// <summary>Between groups (a heading and the group above it).</summary>
        public const float Section = 24f;

        /// <summary>UI scale factor: 1 at 900 px tall.</summary>
        public static float Scale { get; private set; } = 1f;

        static GUIStyle baseStyle;
        static Texture2D white;

        /// <summary>
        /// Eats a mouse event that a modal panel didn't use, so it can't fall through to the GUI
        /// underneath (panel backgrounds are textures and take no input). Call it after the panel's own
        /// controls, from the script with the lower GUI.depth (it sees input first). With a rect, only there.
        /// </summary>
        public static void SwallowPointer(Rect? within = null)
        {
            var e = Event.current;
            if (e == null) return;
            var t = e.type;
            if (t != EventType.MouseDown && t != EventType.MouseUp && t != EventType.MouseDrag && t != EventType.ScrollWheel) return;
            if (within.HasValue && !within.Value.Contains(e.mousePosition)) return;
            e.Use();
        }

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

        /// <summary>Turn what's drawn next by <paramref name="deg"/> about <paramref name="pivot"/> (UI units).
        /// GUIUtility.RotateAroundPivot puts the pivot in unscaled screen space, so at any UI scale but 1 things
        /// swung about the wrong point; this keeps the scale in GUI.matrix.</summary>
        public static void RotateAround(float deg, Vector2 pivot) =>
            GUI.matrix = GUI.matrix * Matrix4x4.TRS(pivot, Quaternion.Euler(0f, 0f, deg), Vector3.one) * Matrix4x4.Translate(-pivot);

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
            NineSlice(r, s.texture, s.textureRect, s.border, scale, center, tint ?? Color.white);
        }

        /// <summary>Nine-slice the <paramref name="tr"/> region of a texture, with border b (x left, y bottom,
        /// z right, w top, in pixels).</summary>
        public static void NineSlice(Rect r, Texture2D t, Rect tr, Vector4 b, float scale, bool center, Color tint)
        {
            if (t == null) return;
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
            GUI.color = tint;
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

        static Texture2D plateFrame, plateFace;
        static bool plateLoaded;

        /// <summary>
        /// The pack's brass button plate with its inside coloured <paramref name="face"/> and the brass ring left
        /// as it is (<paramref name="frame"/> tints the ring, white = untouched). Uses the split layers in
        /// Resources/UI (Tools/ImageGen/make_button_layers.py); without them, tints the whole plate instead.
        /// </summary>
        public static void BrassPlate(Rect r, Color face, Color frame)
        {
            var steam = Steam;
            if (steam == null) return;
            if (!plateLoaded)
            {
                plateLoaded = true;
                plateFrame = Resources.Load<Texture2D>("UI/ButtonFrame");
                plateFace = Resources.Load<Texture2D>("UI/ButtonFace");
            }
            var s = steam.uiButton;
            float scale = r.height / s.rect.height;
            if (plateFrame == null || plateFace == null)
            {
                NineSlice(r, s, scale, true, Color.Lerp(face, frame, 0.5f));
                return;
            }
            var whole = new Rect(0, 0, plateFrame.width, plateFrame.height);
            NineSlice(r, plateFace, whole, s.border, scale, true, face);
            NineSlice(r, plateFrame, whole, s.border, scale, true, frame);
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

        static Texture2D shade;

        /// <summary>A vertical shade (white at the top to grey at the bottom) that tints into a bevelled plate.</summary>
        static Texture2D Shade
        {
            get
            {
                if (shade != null) return shade;
                shade = new Texture2D(1, 64, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.DontSave };
                for (int y = 0; y < 64; y++)
                {
                    float t = y / 63f;   // 0 = bottom row, 1 = top row
                    float v = Mathf.Lerp(0.68f, 1f, Mathf.SmoothStep(0f, 1f, t));
                    shade.SetPixel(0, y, new Color(v, v, v, 1f));
                }
                shade.Apply();
                return shade;
            }
        }

        /// <summary>A rounded plate in <paramref name="c"/>, lighter at the top like the logo's bevel.</summary>
        public static void Plate(Rect r, Color c, float radius)
        {
            if (c.a <= 0f) return;
            GUI.DrawTexture(r, Shade, ScaleMode.StretchToFill, true, 0f, c, 0f, radius);
        }

        /// <summary>
        /// The standard panel: soft shadow, wine-black fill, a gold bevel and a faint inner gold line
        /// (the logo's double edge). <paramref name="edge"/> overrides the bevel colour (a highlight).
        /// </summary>
        public static void Panel(Rect r, Color? edge = null, float radius = 10f, Color? fill = null)
        {
            var steam = Steam;
            if (steam != null)
            {
                // The Steampunk pack's riveted copper frame around our own wine-black fill, so text stays easy to read.
                float k = Mathf.Clamp(Mathf.Min(r.width, r.height) / 420f, 0.09f, 0.2f);
                float inset = 34f * k;
                Box(new Rect(r.x + 2, r.y + 5, r.width, r.height), new Color(0f, 0f, 0f, 0.32f), radius + 2);
                Box(new Rect(r.x + inset, r.y + inset, r.width - inset * 2f, r.height - inset * 2f), fill ?? Ink, Mathf.Max(2f, radius * 0.5f));
                NineSlice(r, steam.uiPanelFrame, k, false);
                if (edge.HasValue) Outline(new Rect(r.x + inset - 1f, r.y + inset - 1f, r.width - inset * 2f + 2f, r.height - inset * 2f + 2f), edge.Value, 1.5f, Mathf.Max(2f, radius * 0.5f));
                return;
            }
            PlainPanel(r, edge, radius, fill);
        }

        /// <summary>
        /// The plain panel, never the riveted copper frame: shadow, wine-black fill, a thin brass edge. For small
        /// overlays where the frame's bolts crowd the text (playtest 11: the "still choosing" taunt).
        /// </summary>
        public static void PlainPanel(Rect r, Color? edge = null, float radius = 10f, Color? fill = null)
        {
            Box(new Rect(r.x + 2, r.y + 5, r.width, r.height), new Color(0f, 0f, 0f, 0.32f), radius + 2);
            Box(r, fill ?? Ink, radius);
            // A faint warm band at the top.
            Box(new Rect(r.x + 1, r.y + 1, r.width - 2, Mathf.Min(r.height * 0.45f, 28f)), new Color(1f, 0.85f, 0.7f, 0.035f), Mathf.Max(0f, radius - 1));
            Outline(r, edge ?? Edge, 1.5f, radius);
            if (r.width > 60f && r.height > 40f)
                Outline(new Rect(r.x + 4, r.y + 4, r.width - 8, r.height - 8), new Color(Gold.r, Gold.g, Gold.b, 0.12f), 1f, Mathf.Max(2f, radius - 3f));
        }

        /// <summary>A gold rule with a small diamond in the middle, as under the logo's lettering.</summary>
        public static void Ornament(float cx, float y, float width, float alpha = 1f)
        {
            float half = width * 0.5f;
            var c = new Color(Gold.r, Gold.g, Gold.b, 0.65f * alpha);
            Box(new Rect(cx - half, y - 0.75f, half - 9f, 1.5f), c);
            Box(new Rect(cx + 9f, y - 0.75f, half - 9f, 1.5f), c);
            var old = GUI.matrix;
            GUI.matrix = old * Matrix4x4.TRS(new Vector3(cx, y, 0f), Quaternion.Euler(0, 0, 45f), Vector3.one);
            Box(new Rect(-4f, -4f, 8f, 8f), new Color(Gold.r, Gold.g, Gold.b, alpha), 1f);
            GUI.matrix = old;
        }

        /// <summary>
        /// A full window (haven, settings, pause, results, tutorial): the panel, a title in gold, an optional
        /// subtitle and the ornament. Returns the content area below the header, inset by <see cref="Pad"/>×2.
        /// <paramref name="titleColor"/> changes the title (red for a loss).
        /// </summary>
        public static Rect Window(Rect r, string title, string subtitle = null, Color? edge = null, Color? titleColor = null, int titleSize = 32)
        {
            Panel(r, edge, 16f, InkDeep);
            float y = r.y + Section;
            Text(new Rect(r.x, y, r.width, titleSize + 8), title, titleSize, titleColor ?? Gold, true, TextAnchor.MiddleCenter);
            y += titleSize + 8 + 4;
            if (!string.IsNullOrEmpty(subtitle))
            {
                Text(new Rect(r.x + Section, y, r.width - Section * 2f, 18), subtitle, 13, Muted, false, TextAnchor.MiddleCenter);
                y += 18 + Gap;
            }
            Ornament(r.center.x, y + 4f, Mathf.Min(240f, r.width * 0.5f), titleColor.HasValue ? 0.6f : 1f);
            y += 4f + Section;
            const float inset = Pad * 2f;
            return new Rect(r.x + inset, y, r.width - inset * 2f, r.yMax - Pad - y);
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
            Outline(r, new Color(GoldDeep.r, GoldDeep.g, GoldDeep.b, 0.45f), 1f, radius);
        }

        /// <summary>A bar split into equal pips, e.g. cargo slots or sail levels.</summary>
        public static void Pips(Rect r, int filled, int count, Color fill, float gap = 3f, Color? track = null)
        {
            Color tc = track ?? Track;
            if (count <= 0) return;
            float w = (r.width - gap * (count - 1)) / count;
            for (int i = 0; i < count; i++)
            {
                var p = new Rect(r.x + i * (w + gap), r.y, w, r.height);
                Box(p, tc, 3f);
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

        /// <summary>
        /// How far to move centred text sideways so its visible ink, not its advance box, sits on the centre.
        /// Matters for short numbers: a "1" sits well left of its own advance, so a lone digit looks off centre.
        /// </summary>
        public static float InkShiftX(string text, int size, bool bold = false)
        {
            var font = (scratch != null ? scratch.font : null) ?? GUI.skin.font;
            if (font == null || !font.dynamic || string.IsNullOrEmpty(text)) return 0f;
            // Measured at the pixel size CrispLabel draws at.
            int px = Mathf.Max(1, Mathf.RoundToInt(size * Scale));
            var st = bold ? FontStyle.Bold : FontStyle.Normal;
            font.RequestCharactersInTexture(text, px, st);
            float pen = 0f, minX = float.MaxValue, maxX = float.MinValue;
            foreach (char ch in text)
            {
                if (!font.GetCharacterInfo(ch, out var ci, px, st)) return 0f;
                minX = Mathf.Min(minX, pen + ci.minX);
                maxX = Mathf.Max(maxX, pen + ci.maxX);
                pen += ci.advance;
            }
            return (pen * 0.5f - (minX + maxX) * 0.5f) / Scale;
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

        /// <summary>The largest font size, from <paramref name="size"/> down to <paramref name="min"/>, at which
        /// <paramref name="text"/> wrapped to <paramref name="width"/> fits in <paramref name="height"/>. Labels don't
        /// clip, so a description that is too long for its box runs into whatever is below it without this.</summary>
        public static int FitSize(string text, int size, float width, float height, bool bold = false, int min = 8)
        {
            if (string.IsNullOrEmpty(text)) return size;
            while (size > min && TextHeight(text, size, width, bold) > height) size--;
            return size;
        }

        /// <summary>The largest font size down to <paramref name="min"/> at which one line of text fits <paramref name="width"/>.</summary>
        public static int FitSizeLine(string text, int size, float width, bool bold = false, int min = 9)
        {
            if (string.IsNullOrEmpty(text)) return size;
            while (size > min && TextWidth(text, size, bold) > width) size--;
            return size;
        }

        /// <summary>
        /// <paramref name="text"/> cut down with "..." to fit <paramref name="width"/> on one line, measured at the
        /// size it's drawn at. Labels overflow their rect (no clipping), so anything that could run into a
        /// neighbour goes through here.
        /// </summary>
        public static string Fit(string text, int size, float width, bool bold = false)
        {
            if (string.IsNullOrEmpty(text) || TextWidth(text, size, bold) <= width) return text;
            int lo = 0, hi = text.Length - 1;
            while (lo < hi)
            {
                int mid = (lo + hi + 1) / 2;
                if (TextWidth(text.Substring(0, mid).TrimEnd() + "...", size, bold) <= width) lo = mid; else hi = mid - 1;
            }
            return lo <= 0 ? "..." : text.Substring(0, lo).TrimEnd() + "...";
        }

        // ---------- the top-centre banner stack ----------

        /// <summary>
        /// The banners that share the top centre of the screen, top to bottom. Each asks <see cref="Banner"/> for
        /// its y: it gets its preferred y unless a banner above it reaches lower, and then it sits under that one.
        /// So a hazard warning never hides behind a cinematic caption, and the "still choosing" panel never sits
        /// on either (playtest 11).
        /// </summary>
        public enum Lane
        {
            /// <summary>RunHUD: upgrade timer, hunters pill and the objective line.</summary>
            Top,
            /// <summary>Tutorial: the reminder of the step in progress.</summary>
            Tutorial,
            /// <summary>HitCam's slow-motion caption (record hit, final blow); RunHUD claims it while HitCam.Active.</summary>
            Cinematic,
            /// <summary>NavalHUD: whirlpool and waterspout warnings.</summary>
            Hazard,
            /// <summary>NavalHUD: "Crew will handle the ..." when you try to aim a gun your crew is busy with.</summary>
            Crew,
            /// <summary>RunHUD: who the crew is still waiting for in the upgrade moment.</summary>
            Waiting,
            /// <summary>NavalHUD: YOUR SHIP IS GOING DOWN.</summary>
            Sinking,
            Count,
        }

        static readonly float[] laneMin = new float[(int)Lane.Count], laneH = new float[(int)Lane.Count];
        static readonly int[] laneFrame = { -9, -9, -9, -9, -9, -9, -9 };

        /// <summary>
        /// Claim <paramref name="lane"/> for this frame, <paramref name="height"/> tall, ideally at
        /// <paramref name="preferredY"/>; returns the y to draw at. Lanes claimed this frame or the last count
        /// (the scripts draw in no fixed order), so a banner that appears pushes the ones below it at most a frame late.
        /// </summary>
        public static float Banner(Lane lane, float preferredY, float height)
        {
            int i = (int)lane;
            laneMin[i] = preferredY;
            laneH[i] = height;
            laneFrame[i] = Time.frameCount;
            return Mathf.Max(preferredY, BannerBottomAbove(lane));
        }

        /// <summary>Where everything in the stack above <paramref name="lane"/> ends, gap included (0 when nothing is up).</summary>
        public static float BannerBottomAbove(Lane lane)
        {
            float bottom = 0f;
            int now = Time.frameCount;
            for (int k = 0; k < (int)lane; k++)
                if (now - laneFrame[k] <= 1) bottom = Mathf.Max(laneMin[k], bottom) + laneH[k] + Gap;
            return bottom;
        }

        /// <summary>A rounded pill sized to its text, drawn at (x, y). Returns its rect.</summary>
        public static Rect Pill(float x, float y, string text, Color fill, Color textColor, int size = 12, bool alignRight = false)
        {
            float w = TextWidth(text, size, true) + 20f, h = size + 10f;
            var r = new Rect(alignRight ? x - w : x, y, w, h);
            var steam = Steam;
            if (steam != null)
            {
                // A small brass-capped plate with the pill's colour inside; dark text turns light to stay readable.
                w += 10f; r = new Rect(alignRight ? x - w : x, y, w, h);
                float pa = Mathf.Max(0.6f, fill.a);
                BrassPlate(r, new Color(fill.r, fill.g, fill.b, pa), new Color(1f, 1f, 1f, pa));
                float l = textColor.r * 0.3f + textColor.g * 0.59f + textColor.b * 0.11f;
                Text(r, text, size, l < 0.45f ? Cream : textColor, true, TextAnchor.MiddleCenter);
                return r;
            }
            Plate(r, fill, h * 0.5f);
            Outline(r, new Color(Mathf.Min(1f, fill.r * 0.5f + 0.5f), Mathf.Min(1f, fill.g * 0.5f + 0.42f), Mathf.Min(1f, fill.b * 0.5f + 0.2f), 0.45f * Mathf.Max(0.4f, fill.a)), 1f, h * 0.5f);
            float lum = textColor.r * 0.3f + textColor.g * 0.59f + textColor.b * 0.11f;
            if (lum < 0.45f)
            {
                // Dark text on a light pill: no drop shadow, it reads cleaner.
                scratch ??= new GUIStyle(baseStyle);
                scratch.fontSize = size; scratch.fontStyle = FontStyle.Bold; scratch.alignment = TextAnchor.MiddleCenter; scratch.wordWrap = false;
                CrispLabel(r, text, scratch, textColor);
            }
            else Text(r, text, size, textColor, true, TextAnchor.MiddleCenter);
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

        /// <summary>One option of a set (push-to-talk/open mic, windowed/fullscreen, quality, tabs):
        /// the active one is the crimson primary button, the others dark, so you can see what's on.</summary>
        public static bool Choice(Rect r, string text, bool selected, int size = 12)
        {
            return Button(r, text, selected, size);
        }

        /// <summary>
        /// A themed button. Primary (the main action, or the selected option) is a crimson plate with a
        /// gold edge, like the logo's lettering; the rest are wine-black with a gold bevel that warm to crimson
        /// on hover. Hovering eases the plate up a little; pressing pushes it in.
        /// </summary>
        public static bool Button(Rect r, string text, bool primary = false, int size = 16, bool enabled = true)
        {
            bool hover = enabled && r.Contains(Event.current.mousePosition);
            float t = enabled ? HoverAnim(r, text, hover) : 0f;
            bool pressed = hover && UnityEngine.InputSystem.Mouse.current != null && UnityEngine.InputSystem.Mouse.current.leftButton.isPressed;
            float grow = pressed ? -0.02f : 0.03f * t;
            var d = new Rect(r.x - r.width * grow * 0.5f, r.y - r.height * grow * 0.5f, r.width * (1f + grow), r.height * (1f + grow));
            float radius = Mathf.Min(8f, d.height * 0.5f);

            var steam = Steam;
            if (steam != null)
            {
                // Every button is the pack's brass-capped plate; only its inside changes. The main action and the
                // selected option are crimson inside (the logo's red), the rest wine-black; both warm on hover.
                Color face = !enabled ? new Color(0.14f, 0.1f, 0.1f, 0.85f)
                    : primary ? Color.Lerp(FaceCrimson, FaceCrimsonHover, pressed ? 0f : t)
                    : Color.Lerp(FaceWine, FaceWineHover, pressed ? 0.3f : t);
                Color ring = enabled ? Color.white : new Color(0.6f, 0.6f, 0.6f, 0.75f);
                BrassPlate(d, face, ring);
                Color stc = !enabled ? Muted : primary ? Color.Lerp(Cream, Color.white, t) : Color.Lerp(Cream, Gold, t);
                Text(d, text, Mathf.RoundToInt(size * (1f + grow * 0.6f)), stc, true, TextAnchor.MiddleCenter);
                return enabled && GUI.Button(r, GUIContent.none, GUIStyle.none);
            }
            Color fill, edge, tc;
            if (!enabled) { fill = new Color(0.1f, 0.06f, 0.06f, 0.7f); edge = new Color(GoldDeep.r, GoldDeep.g, GoldDeep.b, 0.3f); tc = WithAlpha(Muted, 0.7f); }
            else if (primary)
            {
                fill = pressed ? Crimson : Color.Lerp(Crimson, CrimsonBright, 0.35f + 0.65f * t);
                edge = Color.Lerp(new Color(Gold.r, Gold.g, Gold.b, 0.85f), Gold, t);
                tc = Color.Lerp(Cream, new Color(1f, 0.92f, 0.7f), t);
            }
            else
            {
                fill = Color.Lerp(new Color(0.13f, 0.065f, 0.065f, 0.94f), new Color(CrimsonDeep.r, CrimsonDeep.g, CrimsonDeep.b, 0.97f), t);
                edge = Color.Lerp(Edge, Gold, t);
                tc = Color.Lerp(Cream, Gold, t);
            }
            Plate(d, fill, radius);
            Outline(d, edge, 1.5f, radius);
            // A hairline highlight just inside the top edge.
            if (enabled) Box(new Rect(d.x + radius * 0.6f, d.y + 2f, d.width - radius * 1.2f, 1f), new Color(1f, 0.9f, 0.75f, primary ? 0.28f : 0.1f));
            Text(d, text, Mathf.RoundToInt(size * (1f + grow * 0.6f)), tc, true, TextAnchor.MiddleCenter);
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

        /// <summary>The level badge: a crimson disc in a gold ring with the number in it.
        /// <paramref name="spin"/> turns a bright notch round the ring (degrees), e.g. while level-ups are waiting.</summary>
        public static void LevelBadge(Rect r, int level, float spin = 0f)
        {
            var lib = Steam;
            if (lib != null && lib.uiGear != null)
            {
                // The pack's brass gear round a dark disc with a gold number; the gear turns while levels wait.
                Box(new Rect(r.x + r.width * 0.18f, r.y + r.height * 0.18f, r.width * 0.64f, r.height * 0.64f), new Color(0.1f, 0.06f, 0.04f, 0.95f), r.width * 0.32f);
                var m = GUI.matrix;
                if (spin != 0f) GUI.matrix = m * Matrix4x4.TRS(r.center, Quaternion.Euler(0f, 0f, spin), Vector3.one) * Matrix4x4.Translate(-r.center);
                Sprite(r, lib.uiGear);
                GUI.matrix = m;
                string num = level.ToString();
                int size = Mathf.RoundToInt(r.height * 0.42f);
                Text(new Rect(r.x + InkShiftX(num, size, true), r.y, r.width, r.height), num, size, Gold, true, TextAnchor.MiddleCenter);
                return;
            }
            float rad = r.width * 0.5f;
            Box(new Rect(r.x + 1, r.y + 2, r.width, r.height), new Color(0f, 0f, 0f, 0.35f), rad);
            Plate(r, GoldDeep, rad);
            var inner = new Rect(r.x + 3, r.y + 3, r.width - 6, r.height - 6);
            Plate(inner, new Color(0.1f, 0.06f, 0.04f, 0.95f), inner.width * 0.5f);
            Outline(inner, new Color(Gold.r, Gold.g, Gold.b, 0.6f), 1f, inner.width * 0.5f);
            if (spin != 0f)
            {
                // A spark that runs round the ring while levels wait to be picked.
                float a = spin * Mathf.Deg2Rad;
                var c = r.center + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (rad - 1.5f);
                Box(new Rect(c.x - 3f, c.y - 3f, 6f, 6f), new Color(1f, 0.95f, 0.7f, 0.95f), 3f);
            }
            string n2 = level.ToString();
            int s2 = Mathf.RoundToInt(r.height * 0.44f);
            Text(new Rect(r.x + InkShiftX(n2, s2, true), r.y, r.width, r.height), n2, s2, Gold, true, TextAnchor.MiddleCenter);
        }

        /// <summary>Darken the whole screen behind a menu.</summary>
        public static void Dim(Vector2 size, float alpha = 0.55f) => Box(new Rect(0, 0, size.x, size.y), new Color(0.03f, 0.012f, 0.015f, alpha));

        public static string Clock(float seconds)
        {
            int s = Mathf.Max(0, Mathf.FloorToInt(seconds));
            return $"{s / 60}:{s % 60:00}";
        }

        public static string Distance(float m) => m >= 1000f ? $"{m / 1000f:0.0} km" : $"{m:0} m";

        public static Color WithAlpha(Color c, float a) { c.a = a; return c; }
    }
}
