using UnityEngine;
using UnityEngine.InputSystem;

namespace Naval
{
    /// <summary>
    /// Esc at sea: resume, settings, and a way out of the voyage. Alone, the game pauses while it's open;
    /// in a crew the sea keeps going. Leaving: alone you abandon the voyage (back to the haven, nothing
    /// found is kept); a crewmate leaves the crew; the host ending the game sends everyone back to their
    /// own harbour (their connection drops, see NetSession). Risky buttons ask for a second click.
    /// </summary>
    public class PauseMenu : MonoBehaviour
    {
        // No script here uses GUILayout: skip IMGUI's extra Layout pass every frame.
        void Awake() => useGUILayout = true;

        public static bool Open { get; private set; }

        bool settings;
        bool ship;   // the phone's YOUR SHIP page
        readonly UIKit.Scroller shipScroll = new();
        bool froze;
        float savedScale = 1f;
        string confirming;
        float confirmUntil;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Open = false;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Spawn()
        {
            if (FindAnyObjectByType<PauseMenu>() != null) return;
            var go = new GameObject("Pause Menu");
            DontDestroyOnLoad(go);
            go.AddComponent<PauseMenu>();
        }

        static bool AtSea(RunDirector run) => run != null && (run.Phase == RunPhase.Outbound || run.Phase == RunPhase.Raid);

        void Update()
        {
            var run = RunDirector.Instance;
            if (!AtSea(run)) { if (Open) Close(); return; }
            var kb = Keyboard.current;
            // Android's back gesture arrives as Esc.
            bool back = kb != null && kb.escapeKey.wasPressedThisFrame;
            if (!back && !TouchControls.PausePressed) return;
            // Esc steps back one level: the playground panel, then settings, then an armed "click again" button,
            // then the menu itself.
            if (DebugPanel.IsOpen) { DebugPanel.Close(); return; }
            if (!Open) Show();
            else if (settings) settings = false;
            else if (ship) ship = false;
            else if (confirming != null && Time.unscaledTime < confirmUntil) confirming = null;
            else Close();
        }

        RunDirector openedIn;   // the run the menu was opened in: a scene reload resets the menu count without us

        void Show()
        {
            Open = true;
            openedIn = RunDirector.Instance;
            settings = ship = false;
            confirming = null;
            GameUI.OpenMenus++;
            if (!Net.Online)
            {
                savedScale = Time.timeScale;
                Time.timeScale = 0f;
                froze = true;
            }
        }

        void Close()
        {
            if (!Open) return;
            Open = false;
            settings = ship = false;
            if (RunDirector.Instance == openedIn) GameUI.OpenMenus = Mathf.Max(0, GameUI.OpenMenus - 1);
            openedIn = null;
            if (froze)
            {
                froze = false;
                // The tutorial may have the game paused under us: leave it paused.
                if (savedScale > 0f) UpgradeDirector.ApplyTimeScale(savedScale);
                else Time.timeScale = 0f;
            }
        }

        void OnDisable() => Close();

        /// <summary>A button that needs a second click within a few seconds.</summary>
        bool Confirm(Rect r, string id, string label, string hint)
        {
            bool armed = confirming == id && Time.unscaledTime < confirmUntil;
            if (!UIKit.Button(r, armed ? (TouchControls.On ? "TAP AGAIN TO CONFIRM" : "CLICK AGAIN TO CONFIRM") : label, false, TouchControls.On ? 17 : armed ? 13 : 15)) return false;
            if (armed) return true;
            confirming = id;
            confirmUntil = Time.unscaledTime + 3f;
            return false;
        }

        void OnGUI()
        {
            // Draw order between scripts (a lower depth draws on top and sees clicks first). Unity only sorts by it
            // when the script takes the Layout pass, so every HUD script takes it and returns at once: no GUILayout here.
            GUI.depth = -20;   // over the HUD and the tutorial
            if (Event.current.type == EventType.Layout) return;
            if (!Open) return;
            var run = RunDirector.Instance;
            if (!AtSea(run)) return;
            DrawMenu(run);
            // Modal: a click that missed our buttons must not reach the card pick or HUD underneath.
            if (Open) UIKit.SwallowPointer();
        }

        void DrawShipPage(Vector2 size)
        {
            var p = UIKit.FullPanel(size);
            const float bw = 130f, bh = 50f;
            if (UIKit.Button(new Rect(p.x + UIKit.Pad, p.y + 10f, bw, bh), "BACK", true, 17)) ship = false;
            float w = Mathf.Min(560f, p.width - (bw + UIKit.Pad * 2f) * 2f), top = p.y + UIKit.Pad;
            StatsPanel.DrawPage(Captain.Local, new Rect(p.center.x - w * 0.5f, top, w, p.yMax - UIKit.Pad - top), shipScroll);
        }

        void DrawMenu(RunDirector run)
        {
            var size = UIKit.Begin(true);
            if (settings)
            {
                if (GameSettings.Overlay(size)) settings = false;
                return;
            }

            UIKit.Dim(size, 0.55f);
            bool touch = TouchControls.On;
            if (ship) { DrawShipPage(size); return; }
            float w = touch ? 460f : 400f, bh = touch ? 56f : 44f;
            float gap = UIKit.Gap * 1.5f;
            float h = touch ? 430f : 404f;
            var r = new Rect(size.x * 0.5f - w * 0.5f, size.y * 0.5f - h * 0.5f, w, h);
            var body = UIKit.Window(r, Net.Online ? "MENU" : "PAUSED", Net.Online ? "the sea doesn't stop for you in a crew" : touch ? "the sea waits for you" : "Esc to resume", null, null, touch ? 26 : 32);

            float bx = body.x + 12f, bw = body.width - 24f, y = body.y;
            if (UIKit.Button(new Rect(bx, y, bw, bh + 4), "RESUME", true, touch ? 22 : 18)) { Close(); return; }
            y += bh + 4 + gap;
            if (touch)
            {
                // The ship's stats: a monitor has them beside the upgrade cards, a phone has no room for both.
                if (UIKit.Button(new Rect(bx, y, bw, bh), "YOUR SHIP", false, 17)) { ship = true; shipScroll.Reset(); }
                y += bh + gap;
            }
            if (UIKit.Button(new Rect(bx, y, bw, bh), "SETTINGS", false, touch ? 17 : 15)) settings = true;
            if (GameSettings.NeedsName) GameSettings.HintDiamond(bx + bw - 18f, y + 12f, 10f);
            y += bh + (touch ? gap : UIKit.Section);

            // Leaving the voyage.
            var b = new Rect(bx, y, bw, bh);
            string note;
            if (!Net.Online && Tutorial.Active)
            {
                note = RunHUD.TutorialFromTitle ? "back to the title screen" : "back to the haven";
                if (Confirm(b, "end", "END TUTORIAL", note)) { Close(); Tutorial.Quit(); return; }
            }
            else if (!Net.Online)
            {
                // The Playground goes back to the title screen with its panel open, ready for the next test.
                bool pg = DebugPanel.Playground;
                note = pg ? "back to the title screen and the Playground" : "back to the haven - this voyage's finds are lost";
                if (Confirm(b, "abandon", "ABANDON VOYAGE", note))
                {
                    Close(); run.LocalRestart();
                    if (pg) { RunHUD.ReturnToTitle(); DebugPanel.EnterPlayground(); }
                    return;
                }
            }
            else if (Net.IsClient)
            {
                note = "back to your own harbour; the crew sails on";
                if (Confirm(b, "leave", "LEAVE THE CREW", note)) { Close(); NetSession.Instance?.Leave(); return; }
            }
            else
            {
                note = "you're the host: everyone is sent home";
                if (Confirm(b, "endall", "END GAME FOR EVERYONE", note)) { Close(); NetSession.Instance?.Leave(); return; }
            }
            UIKit.Text(new Rect(bx, b.yMax + 4, bw, touch ? 18 : 14), note, 10, UIKit.Muted, false, TextAnchor.MiddleCenter);
            y += bh + 4 + 14 + gap;

#if !UNITY_WEBGL && !UNITY_ANDROID   // a phone app is left with the home gesture
            if (Confirm(new Rect(bx + 40, y, bw - 80, bh - 6), "quit", "QUIT GAME", null))
            {
                if (Net.Online) NetSession.Instance?.Leave();
                Application.Quit();
            }
#endif
        }
    }
}
