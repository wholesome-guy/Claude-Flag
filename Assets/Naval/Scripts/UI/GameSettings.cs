using UnityEngine;

namespace Naval
{
    /// <summary>
    /// Player settings: volume, voice, mouse and graphics. Kept in PlayerPrefs and applied as
    /// soon as they change. Reachable everywhere: the title screen, the haven's Settings button and the
    /// Esc menu at sea (<see cref="Overlay"/>).
    /// </summary>
    public static class GameSettings
    {
        const string Prefix = "PirateRun.Settings.";

        static bool loaded;
        static float master = 0.9f, music = 0.8f, mouse = 1f;
        static bool cinematic = true, fps, aimLines;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => loaded = false;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void ApplyOnStart() { Load(); Apply(); }

        static void Load()
        {
            if (loaded) return;
            loaded = true;
            master = PlayerPrefs.GetFloat(Prefix + "Master", 0.9f);
            music = PlayerPrefs.GetFloat(Prefix + "Music", 0.8f);
            mouse = PlayerPrefs.GetFloat(Prefix + "Mouse", 1f);
            cinematic = PlayerPrefs.GetInt(Prefix + "Cinematic", 1) != 0;
            fps = PlayerPrefs.GetInt(Prefix + "Fps", 0) != 0;
            aimLines = PlayerPrefs.GetInt(Prefix + "AimLines", 0) != 0;
        }

        /// <summary>Solo: slow motion and a camera shot for record hits and the last hit on a target (<see cref="HitCam"/>).</summary>
        public static bool CinematicHits
        {
            get { Load(); return cinematic; }
            set { Load(); if (cinematic == value) return; cinematic = value; PlayerPrefs.SetInt(Prefix + "Cinematic", value ? 1 : 0); PlayerPrefs.Save(); }
        }

        /// <summary>Frames per second in the top left corner (<see cref="FpsCounter"/>). Off until asked for.</summary>
        public static bool ShowFps
        {
            get { Load(); return fps; }
            set { Load(); if (fps == value) return; fps = value; PlayerPrefs.SetInt(Prefix + "Fps", value ? 1 : 0); PlayerPrefs.Save(); }
        }

        /// <summary>Aim guide: false = the see-through sheet (default), true = a white line per gun with a circle
        /// where each ball lands (the older look, see ShipWeapons).</summary>
        public static bool AimLines
        {
            get { Load(); return aimLines; }
            set { Load(); if (aimLines == value) return; aimLines = value; PlayerPrefs.SetInt(Prefix + "AimLines", value ? 1 : 0); PlayerPrefs.Save(); }
        }

        /// <summary>Red attack warnings on the water (broadside lanes, ram paths, blast and strike circles).
        /// Always on since the attack director (27 Dec): with fewer ships firing at once they no longer clutter,
        /// so the setting was removed (an old saved OFF is ignored).</summary>
        public static bool AttackWarnings => true;

        /// <summary>Everything that comes out of the speakers.</summary>
        public static float MasterVolume { get { Load(); return master; } set { Load(); float v = Mathf.Clamp01(value); if (v == master) return; master = v; Save("Master", master); Apply(); } }
        /// <summary>Scales the music tracks (see AudioDirector).</summary>
        public static float MusicVolume { get { Load(); return music; } set { Load(); float v = Mathf.Clamp01(value); if (v == music) return; music = v; Save("Music", music); } }
        /// <summary>Multiplies the camera's mouse sensitivity (see ShipCamera).</summary>
        public static float MouseScale { get { Load(); return mouse; } set { Load(); float v = Mathf.Clamp(value, 0.25f, 2.5f); if (v == mouse) return; mouse = v; Save("Mouse", mouse); } }

        static void Save(string key, float v)
        {
            PlayerPrefs.SetFloat(Prefix + key, v);
            PlayerPrefs.Save();
        }

        static void Apply() => AudioListener.volume = master;

        // ---------- drawing ----------

        static int dragging = -1;

        public enum Tab { User, Audio, Graphics, Controls, Gameplay }
        static readonly string[] TabNames = { "USER", "AUDIO", "GRAPHICS", "CONTROLS", "GAMEPLAY" };
        static Tab tab = Tab.User;
        static bool tabChosen;

        /// <summary>The tab bar and the tallest tab (Controls): every tab gets the same height, so the window doesn't
        /// jump when switching.</summary>
        const float TabBarH = 34f, ContentH = 410f;

        /// <summary>A <see cref="UIKit.Window"/> that fits the settings exactly (title, ornament, tabs, rows, margin).</summary>
        public static float WindowHeight => 114f + TabBarH + UIKit.Section + ContentH;

        // ---------- the username hint ----------

        const string NameEditedKey = "PirateRun.NameEdited";

        /// <summary>True until the player has typed a username once: the Settings button, the User tab and the
        /// Username row carry a blinking yellow diamond until then.</summary>
        public static bool NeedsName => !PlayerPrefs.HasKey(NameEditedKey);

        /// <summary>The blinking yellow diamond that points the eye at where the username is set (yellow guides the eye).</summary>
        public static void HintDiamond(float cx, float cy, float size = 12f)
        {
            float blink = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 6f);
            float s = size * (0.85f + 0.25f * blink);
            var old = GUI.matrix;
            GUI.matrix = old * Matrix4x4.TRS(new Vector3(cx, cy, 0f), Quaternion.Euler(0, 0, 45f), Vector3.one);
            UIKit.Box(new Rect(-s * 0.5f - 2f, -s * 0.5f - 2f, s + 4f, s + 4f), UIKit.WithAlpha(new Color(0.1f, 0.05f, 0f), 0.6f + 0.3f * blink), 2f);
            UIKit.Box(new Rect(-s * 0.5f, -s * 0.5f, s, s), UIKit.WithAlpha(UIKit.Gold, 0.45f + 0.55f * blink), 1.5f);
            GUI.matrix = old;
        }

        /// <summary>The settings panel's contents, laid out in <paramref name="r"/>: a row of tabs and the open tab.
        /// Returns the height used.</summary>
        public static float Draw(Rect r)
        {
            // Open on the User tab while the username hasn't been set, otherwise where the player left it.
            if (!tabChosen && NeedsName) tab = Tab.User;

            float n = TabNames.Length;
            float tw = (r.width - (n - 1) * UIKit.Gap) / n;
            for (int i = 0; i < TabNames.Length; i++)
            {
                var tr = new Rect(r.x + i * (tw + UIKit.Gap), r.y, tw, TabBarH);
                if (UIKit.Button(tr, TabNames[i], (int)tab == i, 12)) { tab = (Tab)i; tabChosen = true; dragging = -1; }
                if (i == (int)Tab.User && NeedsName) HintDiamond(tr.xMax - 12f, tr.y + 10f, 9f);
            }

            var body = new Rect(r.x, r.y + TabBarH + UIKit.Section, r.width, ContentH);
            switch (tab)
            {
                case Tab.User: DrawUser(body); break;
                case Tab.Audio: DrawAudio(body); break;
                case Tab.Graphics: DrawGraphics(body); break;
                case Tab.Controls: DrawControls(body); break;
                default: DrawGameplay(body); break;
            }
            return TabBarH + UIKit.Section + ContentH;
        }

        const float LabelW = 170f;

        static void Row(float x, float y, string label, string hint)
        {
            UIKit.Text(new Rect(x, y, LabelW, 20), label, 14, UIKit.Cream, true);
            if (!string.IsNullOrEmpty(hint)) UIKit.Text(new Rect(x, y + 18, LabelW - 10, 16), hint, 11, UIKit.Muted);
        }

        static float CtlW(Rect r) => Mathf.Min(320f, r.width - LabelW - 70f);

        /// <summary>The username (rooms, crew tags and the leaderboard, solo runs included) and this captain's own
        /// best runs from the online boards.</summary>
        static void DrawUser(Rect r)
        {
            float x = r.x, y = r.y, ctlX = x + LabelW;
#if UNITY_WEBGL
            Row(x, y, "Username", "the leaderboard");
#else
            Row(x, y, "Username", "rooms and the leaderboard");
#endif
            if (NeedsName) HintDiamond(x + UIKit.TextWidth("Username", 14, true) + 14f, y + 10f, 9f);
            var ns = NetSession.Ensure();
            bool canRename = !Net.Online;   // the crew list already carries the name
            string typed = canRename ? RunHUD.Field(new Rect(ctlX, y, 310, 30), ns.playerName, 16) : ns.playerName;
            if (!canRename) UIKit.Text(new Rect(ctlX, y, 310, 30), UIKit.Fit(ns.playerName, 14, 310f, true) + "   (leave the crew to rename)", 13, UIKit.Muted, false, TextAnchor.MiddleLeft);
            if (typed != ns.playerName)
            {
                ns.playerName = typed;
                if (!string.IsNullOrWhiteSpace(typed)) PlayerPrefs.SetString("PirateRun.Name", typed.Trim());
                // Edited once: the hints are done for good.
                if (NeedsName) { PlayerPrefs.SetInt(NameEditedKey, 1); PlayerPrefs.Save(); }
            }
            y += 52;
            Leaderboard.Refresh(Leaderboard.Kills, 120f);
            Leaderboard.Refresh(Leaderboard.Rate, 120f);
            Row(x, y, "Highest kills", "your best run");
            UIKit.Text(new Rect(ctlX, y, 310, 20), Leaderboard.MyBest(Leaderboard.Kills), 14, UIKit.Gold, true);
            y += 44;
            Row(x, y, "Best kills / min", "runs of 3 min or more");
            UIKit.Text(new Rect(ctlX, y, 310, 20), Leaderboard.MyBest(Leaderboard.Rate), 14, UIKit.Gold, true);
        }

        static void DrawAudio(Rect r)
        {
            float x = r.x, y = r.y, ctlX = x + LabelW, ctlW = CtlW(r);
            Row(x, y, "Master volume", null);
            MasterVolume = Slider(0, new Rect(ctlX, y + 2, ctlW, 18), MasterVolume, $"{MasterVolume * 100f:0}%");
            y += 44;
            Row(x, y, "Music", null);
            MusicVolume = Slider(1, new Rect(ctlX, y + 2, ctlW, 18), MusicVolume, $"{MusicVolume * 100f:0}%");
#if !UNITY_WEBGL   // the web build is solo: no crew to hear or talk to
            y += 44;
            Row(x, y, "Crew voices", null);
            float voice01 = VoiceChat.Volume / VoiceChat.MaxVolume;
            float v01 = Slider(3, new Rect(ctlX, y + 2, ctlW, 18), voice01, $"{VoiceChat.Volume * 100f:0}%");
            if (v01 != voice01) VoiceChat.Volume = v01 * VoiceChat.MaxVolume;   // only on a change: the setter writes the save
            y += 44;
            Row(x, y, "Voice chat", VoiceChat.OpenMic ? null : "hold V to talk");
            if (UIKit.Choice(new Rect(ctlX, y, 150, 30), "PUSH TO TALK", !VoiceChat.OpenMic, 12)) VoiceChat.OpenMic = false;
            if (UIKit.Choice(new Rect(ctlX + 160, y, 150, 30), "OPEN MIC", VoiceChat.OpenMic, 12)) VoiceChat.OpenMic = true;
#endif
        }

        static void DrawGraphics(Rect r)
        {
            float x = r.x, y = r.y, ctlX = x + LabelW;
            Row(x, y, "Detail", null);
            const float bw = 96.67f;   // three across, as wide as the pairs of buttons below
            for (int i = 0; i < 3; i++)
            {
                var level = (ModelQuality.Level)i;
                if (UIKit.Choice(new Rect(ctlX + i * (bw + 10f), y, bw, 30), level.ToString().ToUpperInvariant(), ModelQuality.Saved == level, 12))
                    ModelQuality.Saved = level;
            }
            y += 52;
            Row(x, y, "Effects", null);
            const float qw = 70f;   // four across in the same width
            for (int i = 0; i < 4; i++)
            {
                var level = (EffectsQuality.Level)i;
                if (UIKit.Choice(new Rect(ctlX + i * (qw + 10f), y, qw, 30), level.ToString().ToUpperInvariant(), EffectsQuality.Current == level, 11))
                    EffectsQuality.Current = level;
            }
            y += 52;
            Row(x, y, "Frame limit", null);
            string[] limits = { "VSYNC", "30", "60", "NONE" };
            for (int i = 0; i < 4; i++)
            {
                var lim = (EffectsQuality.FrameLimit)i;
                if (UIKit.Choice(new Rect(ctlX + i * (qw + 10f), y, qw, 30), limits[i], EffectsQuality.Limit == lim, 12))
                    EffectsQuality.Limit = lim;
            }
            y += 52;
            Row(x, y, "FPS counter", null);
            if (UIKit.Choice(new Rect(ctlX, y, 150, 30), "ON", ShowFps, 12)) ShowFps = true;
            if (UIKit.Choice(new Rect(ctlX + 160, y, 150, 30), "OFF", !ShowFps, 12)) ShowFps = false;
            y += 52;
#if !UNITY_WEBGL
            Row(x, y, "Window", null);
            bool full = Screen.fullScreen;
            // Windowed keeps the full-screen size unless told otherwise: on a 1366x768 laptop the title bar and the
            // taskbar would then hide the bottom of the HUD. Four fifths of the display fits with room to spare.
            int dw = Display.main.systemWidth, dh = Display.main.systemHeight;
            if (UIKit.Choice(new Rect(ctlX, y, 150, 30), "WINDOWED", !full, 12) && full)
                Screen.SetResolution(Mathf.RoundToInt(dw * 0.8f), Mathf.RoundToInt(dh * 0.8f), FullScreenMode.Windowed);
            if (UIKit.Choice(new Rect(ctlX + 160, y, 150, 30), "FULLSCREEN", full, 12) && !full)
                Screen.SetResolution(dw, dh, FullScreenMode.FullScreenWindow);
#endif
        }

        static void DrawGameplay(Rect r)
        {
            float x = r.x, y = r.y, ctlX = x + LabelW;
            Row(x, y, "Aim guide", AimLines ? "a line and landing circle per gun" : "one see-through sheet");
            if (UIKit.Choice(new Rect(ctlX, y, 150, 30), "PLANE", !AimLines, 12)) AimLines = false;
            if (UIKit.Choice(new Rect(ctlX + 160, y, 150, 30), "LINES", AimLines, 12)) AimLines = true;
            y += 52;
            Row(x, y, "Cinematic hits", null);
            if (UIKit.Choice(new Rect(ctlX, y, 150, 30), "ON", CinematicHits, 12)) CinematicHits = true;
            if (UIKit.Choice(new Rect(ctlX + 160, y, 150, 30), "OFF", !CinematicHits, 12)) CinematicHits = false;
        }

        /// <summary>Every key and button in the game, in two columns, under the mouse sensitivity.</summary>
        static readonly string[,] Controls =
        {
            { "W", "raise sails (twice = full)" },
            { "S", "lower sails (twice = furl)" },
            { "A  D", "steer left / right" },
            { "Mouse", "look around" },
            { "Scroll", "zoom" },
            { "RMB", "aim the broadside" },
            { "LMB", "fire" },
            { "F", "hold: aim the swivel gun" },
            { "Q", "hold: aim the mortar" },
            { "LMB", "while looking back: drop a barrel" },
            { "R", "hold: ammo wheel, point and let go" },
            { "Space", "trim on the golden wind" },
            { "E", "use your ability" },
            { "Tab", "switch ability" },
            { "1 2 3", "pick an upgrade card" },
#if !UNITY_WEBGL
            { "V", "hold to talk (voice chat)" },
            { "B", "change your pirate voice" },
#endif
            { "Esc", "menu; in menus, back" },
        };

        static void DrawControls(Rect r)
        {
            float x = r.x, y = r.y, ctlX = x + LabelW, ctlW = CtlW(r);
            Row(x, y, "Mouse sensitivity", null);
            float m01 = Mathf.InverseLerp(0.25f, 2.5f, MouseScale);
            m01 = Slider(2, new Rect(ctlX, y + 2, ctlW, 18), m01, $"{MouseScale:0.00}×");
            MouseScale = Mathf.Lerp(0.25f, 2.5f, m01);
            y += 40;
            UIKit.Heading(new Rect(x, y, r.width, 14), "KEYS");
            y += 26;
            int count = Controls.GetLength(0), perCol = (count + 1) / 2;
            float colW = (r.width - UIKit.Section) * 0.5f, rowH = Mathf.Min(34f, (r.yMax - y) / perCol);
            for (int i = 0; i < count; i++)
            {
                float cx = x + (i < perCol ? 0f : colW + UIKit.Section);
                float cy = y + (i % perCol) * rowH;
                string key = Controls[i, 0];
                float kw = Mathf.Max(26f, UIKit.TextWidth(key, 11, true) + 14f);
                UIKit.Key(new Rect(cx, cy + 2, kw, 22), key);
                UIKit.Text(new Rect(cx + 70f, cy, colW - 72f, 26), Controls[i, 1], 13, UIKit.Cream, false, TextAnchor.MiddleLeft);
            }
        }

        /// <summary>
        /// The settings as a centred window over whatever is on screen, with a Close button.
        /// Returns true on the frame it's closed.
        /// </summary>
        public static bool Overlay(Vector2 size)
        {
            UIKit.Dim(size, 0.5f);
            // Header (title and ornament) + the settings + a gap + CLOSE + the bottom margin.
            float pw = Mathf.Min(640f, size.x - UIKit.Section * 2f);
            float ph = Mathf.Min(WindowHeight + 40f + UIKit.Section, size.y - UIKit.Section * 2f);
            var r = new Rect(size.x * 0.5f - pw * 0.5f, size.y * 0.5f - ph * 0.5f, pw, ph);
            var content = UIKit.Window(r, "SETTINGS", null, null, null, 26);
            const float bh = 40f;
            Draw(new Rect(content.x, content.y, content.width, content.height - bh - UIKit.Section));
            return UIKit.Button(new Rect(r.center.x - 100, r.yMax - UIKit.Section - bh, 200, bh), "CLOSE", true, 15);
        }

        /// <summary>A 0..1 slider with a value read-out to its right.</summary>
        static float Slider(int id, Rect r, float v, string readout)
        {
            var e = Event.current;
            var hit = new Rect(r.x - 8, r.y - 6, r.width + 16, r.height + 12);
            if (e.type == EventType.MouseDown && e.button == 0 && hit.Contains(e.mousePosition))
            {
                // Set the value from the click itself (Use() below changes the event type, so the drag branch can't).
                dragging = id;
                v = Mathf.Clamp01((e.mousePosition.x - r.x) / r.width);
                GUI.changed = true;
                e.Use();
            }
            else if (dragging == id && e.type == EventType.MouseDrag)
            {
                v = Mathf.Clamp01((e.mousePosition.x - r.x) / r.width);
                GUI.changed = true;
            }
            if (dragging == id && e.type == EventType.MouseUp) { dragging = -1; e.Use(); }

            var track = new Rect(r.x, r.y + r.height * 0.5f - 3f, r.width, 6f);
            UIKit.Box(track, UIKit.Track, 3f);
            UIKit.Box(new Rect(track.x, track.y, track.width * v, track.height), UIKit.Gold, 3f);
            float kx = r.x + r.width * v;
            UIKit.Box(new Rect(kx - 8, r.y + r.height * 0.5f - 8, 16, 16), dragging == id ? UIKit.Gold : UIKit.Cream, 8f);
            UIKit.Text(new Rect(r.xMax + 14, r.y, 60, r.height), readout, 12, UIKit.Muted);
            return v;
        }
    }
}
