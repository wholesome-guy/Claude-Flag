using UnityEngine;

namespace Naval
{
    /// <summary>
    /// Player settings: volume, mouse, graphics and the ships' look. Kept in PlayerPrefs and applied as
    /// soon as they change. Drawn by <see cref="Draw"/> on the title screen and in the haven's Settings tab.
    /// </summary>
    public static class GameSettings
    {
        const string Prefix = "PirateRun.Settings.";

        static bool loaded;
        static float master = 0.9f, music = 0.8f, mouse = 1f;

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
        }

        /// <summary>Everything that comes out of the speakers.</summary>
        public static float MasterVolume { get { Load(); return master; } set { Load(); master = Mathf.Clamp01(value); Save("Master", master); Apply(); } }
        /// <summary>Scales the music tracks (see AudioDirector).</summary>
        public static float MusicVolume { get { Load(); return music; } set { Load(); music = Mathf.Clamp01(value); Save("Music", music); } }
        /// <summary>Multiplies the camera's mouse sensitivity (see ShipCamera).</summary>
        public static float MouseScale { get { Load(); return mouse; } set { Load(); mouse = Mathf.Clamp(value, 0.25f, 2.5f); Save("Mouse", mouse); } }

        static void Save(string key, float v)
        {
            PlayerPrefs.SetFloat(Prefix + key, v);
            PlayerPrefs.Save();
        }

        static void Apply() => AudioListener.volume = master;

        // ---------- drawing ----------

        static int dragging = -1;

        /// <summary>The settings panel's contents, laid out in <paramref name="r"/>.</summary>
        public static void Draw(Rect r)
        {
            float x = r.x, w = r.width, y = r.y;
            float labelW = 170f, ctlX = x + labelW, ctlW = Mathf.Min(320f, w - labelW - 70f);

            void Row(string label, string hint)
            {
                UIKit.Text(new Rect(x, y, labelW, 20), label, 14, UIKit.Cream, true);
                if (!string.IsNullOrEmpty(hint)) UIKit.Text(new Rect(x, y + 18, labelW - 10, 16), hint, 11, UIKit.Muted);
            }

            UIKit.Heading(new Rect(x, y, w, 14), "SOUND");
            y += 26;
            Row("Master volume", null);
            MasterVolume = Slider(0, new Rect(ctlX, y + 2, ctlW, 18), MasterVolume, $"{MasterVolume * 100f:0}%");
            y += 36;
            Row("Music", null);
            MusicVolume = Slider(1, new Rect(ctlX, y + 2, ctlW, 18), MusicVolume, $"{MusicVolume * 100f:0}%");
            y += 46;

            UIKit.Heading(new Rect(x, y, w, 14), "CONTROLS");
            y += 26;
            Row("Mouse sensitivity", null);
            float m01 = Mathf.InverseLerp(0.25f, 2.5f, MouseScale);
            m01 = Slider(2, new Rect(ctlX, y + 2, ctlW, 18), m01, $"{MouseScale:0.00}×");
            MouseScale = Mathf.Lerp(0.25f, 2.5f, m01);
            y += 46;

            UIKit.Heading(new Rect(x, y, w, 14), "GRAPHICS");
            y += 26;
            Row("Ship look", "only changes what you see");
            if (UIKit.Button(new Rect(ctlX, y, 150, 28), "TOON", !ArtStyle.Realistic, 12)) ArtStyle.Realistic = false;
            if (UIKit.Button(new Rect(ctlX + 160, y, 150, 28), "REALISTIC", ArtStyle.Realistic, 12)) ArtStyle.Realistic = true;
            y += 44;

            var names = QualitySettings.names;
            if (names.Length > 1)
            {
                Row("Quality", null);
                int q = QualitySettings.GetQualityLevel();
                float bw = Mathf.Min(150f, (ctlW + 70f - 10f * (names.Length - 1)) / names.Length);
                for (int i = 0; i < names.Length; i++)
                    if (UIKit.Button(new Rect(ctlX + i * (bw + 10f), y, bw, 28), names[i].ToUpperInvariant(), i == q, 11) && i != q)
                        QualitySettings.SetQualityLevel(i, true);
                y += 44;
            }

#if !UNITY_WEBGL
            Row("Window", null);
            bool full = Screen.fullScreen;
            if (UIKit.Button(new Rect(ctlX, y, 150, 28), "WINDOWED", !full, 12) && full) Screen.fullScreen = false;
            if (UIKit.Button(new Rect(ctlX + 160, y, 150, 28), "FULLSCREEN", full, 12) && !full) Screen.fullScreen = true;
#endif
        }

        /// <summary>A 0..1 slider with a value read-out to its right.</summary>
        static float Slider(int id, Rect r, float v, string readout)
        {
            var e = Event.current;
            var hit = new Rect(r.x - 8, r.y - 6, r.width + 16, r.height + 12);
            if (e.type == EventType.MouseDown && e.button == 0 && hit.Contains(e.mousePosition)) { dragging = id; e.Use(); }
            if (dragging == id && (e.type == EventType.MouseDown || e.type == EventType.MouseDrag))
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
