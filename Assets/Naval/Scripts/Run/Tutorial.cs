using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Naval
{
    /// <summary>
    /// A single short guided run, started from the title screen or the haven. It sets sail straight away
    /// on a shortened, gentle voyage over a flat, calm sea: clear skies, no whirlpools, tornadoes or rogue
    /// waves, no rocks, wrecks or islands, and a see-through blue border around the practice waters.
    /// Harmless practice hulks turn up for the swivel and mortar lessons; each gun is fired three times.
    /// Two small warships only arrive once the guns have been taught. Then one hunter that locks the
    /// haven until it's sunk, then the haven. No roaming packs and no merchants.
    /// Each step pauses the game and shows the controls as keyboard and mouse pictures with a two-word
    /// title; pressing the key (or clicking) resumes, and the player does it for real while a small
    /// reminder stays on screen. Very little reading. Single-player only.
    /// </summary>
    public class Tutorial : MonoBehaviour
    {
        // No script here uses GUILayout: skip IMGUI's extra Layout pass every frame.
        void Awake() => useGUILayout = false;

        public static bool Active { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Active = false;

        /// <summary>Start the tutorial voyage from the haven.</summary>
        public static void Begin(RunDirector run)
        {
            if (run == null || run.Phase != RunPhase.Haven || Net.Online) return;
            Active = true;
            run.targetDistance = 950f;
            run.havenOpensAfter = 1;
            run.havenDistance = 450f;
            run.waveInterval = 1e6f;      // no roaming packs
            run.chainLength = 1;          // one target, then only the haven
            run.maxPursuers = 1;
            run.pursuitDelay = 6f;        // the hunter turns up soon after the convoy sinks
            run.forcedEncounter = (int)Encounter.Fleet;   // two small warships (the gentle fleet)
            run.gentle = true;
            run.holdEncounter = true;     // the convoy waits until the guns have been taught
            // The tutorial teaches every gun, so the starting sloop gets a swivel and a mortar fitted
            // (SetSail rebuilds the ship from the loadout).
            foreach (var c in Captain.All)
                if (c.IsLocal) { c.loadout.swivels = true; c.loadout.mortar = true; }
            // Clear skies on a flat sea, nothing from the weather to dodge. The scene reloads when the tutorial ends.
            var weather = WeatherDirector.Instance;
            if (weather)
            {
                weather.randomWeather = false;
                weather.hazards = false;
                weather.calmSea = true;
                weather.SetWeather(Weather.Clear, false);
            }
            run.gameObject.AddComponent<Tutorial>();
            run.SetSail();
        }

        /// <summary>Leave the tutorial: back to the haven.</summary>
        public static void Quit()
        {
            Active = false;
            UpgradeDirector.ApplyTimeScale(1f);
            RunDirector.Instance?.LocalRestart();
            if (RunHUD.TutorialFromTitle) { RunHUD.TutorialFromTitle = false; RunHUD.ShowTitle(); }
        }

        enum Icon { Keys, Mouse, Space, Target, Hunter, Haven }

        class Step
        {
            public string title, hint;
            public Icon icon;
            /// <summary>Keys lit in the picture (WASD cluster, or single keys).</summary>
            public string[] lit = new string[0];
            public bool leftClick, rightClick;
            /// <summary>Keys that close the pause card. Steps without keys close on a click.</summary>
            public Key[] go = new Key[0];
            /// <summary>Seconds the action must be held (shown as a bar), or 0 for a one-off.</summary>
            public float hold;
            public Func<bool> doing;
            public Func<bool> skip;
            /// <summary>The card waits until this is true (something has to happen first).</summary>
            public Func<bool> ready;
            /// <summary>Runs when the step's card opens (spawn what the step needs).</summary>
            public Action onShow;
            /// <summary>Shots fired so far in a three-shot step, shown as "1 / 3" on the reminder.</summary>
            public Func<int> count;
        }

        Step[] steps;
        int index;
        bool paused, started;
        float pausedAt, held, stepStart, doneAt = -1f;
        /// <summary>Hand shots per weapon when the step began: each gun is fired three times.</summary>
        int broadsidesAt, swivelsAt, mortarsAt;
        const int ShotsPerGun = 3;
        int Broadsides => guns != null ? guns.HandBroadsides - broadsidesAt : 0;
        int Swivels => guns != null ? guns.HandSwivels - swivelsAt : 0;
        int Mortars => guns != null ? guns.HandMortars - mortarsAt : 0;
        Captain me;
        ShipWeapons guns;
        SailingSkill skill;

        // Short pop-ups for things that happen in their own time.
        string tip;
        string[] tipKeys = new string[0];
        float tipUntil;
        bool tipCards, tipCargo;

        // Practice hulks for the swivel and mortar lessons.
        readonly System.Collections.Generic.List<Health> dummies = new();

        bool HasSwivel => me != null && me.Builder != null && me.Builder.Swivels.Count > 0;
        bool HasMortar => me != null && me.Builder != null && me.Builder.Mortar != null;
        /// <summary>In any aim view (spyglass included): the next card waits until the player lets go.</summary>
        bool AnyAiming => guns != null && (guns.Aiming || guns.MortarAiming || guns.SwivelAiming);

        void OnDisable()
        {
            if (paused) Resume();
        }

        /// <summary>Make sure there are practice hulks ahead of the ship: one off each bow.</summary>
        void EnsureDummies()
        {
            dummies.RemoveAll(h => h == null || h.IsDead);
            if (dummies.Count >= 2 || me == null) return;
            var run = RunDirector.Instance;
            Vector3 f = me.transform.forward; f.y = 0f; f.Normalize();
            Vector3 r = Vector3.Cross(Vector3.up, f);
            Vector3 p = me.transform.position;
            if (dummies.Count == 0) dummies.Add(run.SpawnDummy(p + f * 130f + r * 35f, r));
            dummies.Add(run.SpawnDummy(p + f * 190f - r * 45f, -r));
        }

        void Start()
        {
            var run = RunDirector.Instance;
            // The practice waters: from the start, past the target, round to where the haven opens.
            if (run != null) TutorialBorder.Create(Ballistics.FlatVec(run.TargetPoint) * 0.5f, 1300f);
            steps = new[]
            {
                new Step { title = "RAISE SAILS", hint = "W more sail  ·  S less", icon = Icon.Keys, lit = new[] { "W", "S" },
                    go = new[] { Key.W, Key.UpArrow }, doing = () => me.Ship.sailLevel >= me.Ship.MaxSailLevel },
                new Step { title = "STEER", hint = "turn early - ships are slow", icon = Icon.Keys, lit = new[] { "A", "D" }, hold = 1.5f,
                    go = new[] { Key.A, Key.D, Key.LeftArrow, Key.RightArrow }, doing = () => Mathf.Abs(me.Ship.Rudder) > 0.4f },
                new Step { title = "AIM", hint = "look to a side, hold right click", icon = Icon.Mouse, rightClick = true, hold = 0.8f,
                    doing = () => guns != null && guns.Aiming },
                new Step { title = "FIRE", hint = "aim, then left click - fire 3 broadsides", icon = Icon.Mouse, leftClick = true, rightClick = true,
                    doing = () => Broadsides >= ShotsPerGun, count = () => Broadsides },
                new Step { title = "SWIVEL GUN", hint = "hold F to lock on a practice target, click to fire - 3 shots", icon = Icon.Keys, lit = new[] { "F" },
                    go = new[] { Key.F }, onShow = EnsureDummies, doing = () => Swivels >= ShotsPerGun || StepTimedOut,
                    count = () => Swivels, skip = () => !HasSwivel },
                new Step { title = "MORTAR", hint = "hold Q, put the ring on a target, click to lob - 3 shells", icon = Icon.Keys, lit = new[] { "Q" },
                    go = new[] { Key.Q }, onShow = EnsureDummies,
                    doing = () => (Mortars >= ShotsPerGun && Time.time - guns.LastHandMortar > 3f) || StepTimedOut, count = () => Mortars, skip = () => !HasMortar },
                // The golden wind: each gust swells the sails and the wind streaks round the ship turn gold at its
                // peak. Space then is a perfect trim (double speed); too early or late is weaker, a slack sail luffs.
                new Step { title = "GOLDEN WIND", hint = "wait for the wind to turn GOLD, then tap Space: double speed", icon = Icon.Space,
                    go = new[] { Key.Space }, doing = () => skill != null && skill.LastTrimTime > stepStart && (skill.LastTrimResult == "PERFECT" || StepTimedOut) },
                new Step { title = "SINK THE WARSHIPS", hint = "two ships - follow the gold marker", icon = Icon.Target,
                    onShow = () => run.ReleaseEncounter(me.transform.position, me.transform.forward),
                    doing = () => run.MissionsCompleted >= 1 },
                new Step { title = "HUNTERS!", hint = "they lock the haven - sink them", icon = Icon.Hunter,
                    ready = () => run.PursuersLeft > 0, doing = () => run.PursuersLeft == 0 },
                new Step { title = "ESCAPE", hint = "sail into the green haven", icon = Icon.Haven,
                    doing = () => run.Phase == RunPhase.Won },
            };
        }

        // ---------- flow ----------

        /// <summary>A practice step that's taking too long gives up waiting, so nobody gets stuck.</summary>
        bool StepTimedOut => Time.time - stepStart > 75f;

        void Pause()
        {
            steps[index].onShow?.Invoke();
            paused = true;
            started = true;
            pausedAt = Time.unscaledTime;
            Time.timeScale = 0f;
            GameUI.OpenMenus++;
        }

        void Resume()
        {
            paused = false;
            UpgradeDirector.ApplyTimeScale(1f);
            GameUI.OpenMenus = Mathf.Max(0, GameUI.OpenMenus - 1);
            stepStart = Time.time;
            held = 0f;
            if (guns != null) { broadsidesAt = guns.HandBroadsides; swivelsAt = guns.HandSwivels; mortarsAt = guns.HandMortars; }
        }

        void Update()
        {
            var run = RunDirector.Instance;
            if (run == null || steps == null || PauseMenu.Open) return;
            if (me == null)
            {
                me = Captain.Local;
                if (me == null) return;
                guns = me.GetComponent<ShipWeapons>();
                skill = me.GetComponent<SailingSkill>();
            }
            if (run.Phase == RunPhase.Won || run.Phase == RunPhase.Lost) { if (paused) Resume(); return; }
            var up = UpgradeDirector.Instance;
            bool choosing = up != null && up.Choosing;

            if (paused)
            {
                // A beat to read the card before it can be closed (the tutorial runs at an unhurried pace).
                if (!PauseMenu.Open && Time.unscaledTime - pausedAt > 1.2f && GoPressed(steps[index])) Resume();
                return;
            }
            if (index >= steps.Length) return;

            // A step that can't be done (its gun isn't fitted) is skipped.
            if (!started && steps[index].skip != null && steps[index].skip()) { index++; return; }

            // Each step opens with a paused card showing its controls.
            if (!started)
            {
                bool ready = steps[index].ready == null || steps[index].ready();
                if (ready && !choosing && !me.IsSunk && !AnyAiming) Pause();
                return;
            }

            if (doneAt < 0f)
            {
                var s = steps[index];
                if (!me.IsSunk && s.doing())
                {
                    held += Time.deltaTime;
                    if (held >= s.hold) { doneAt = Time.time; Sfx.Play(Sfx.Kind.Sparkle, me.transform.position, 0.6f); }
                }
                else if (s.hold > 0f) held = Mathf.Max(0f, held - Time.deltaTime * 0.5f);
            }
            // "Nice!" for a moment, then the next step's card.
            else if (Time.time - doneAt > 2.5f)
            {
                index++;
                held = 0f;
                doneAt = -1f;
                started = false;
            }

            if (!tipCards && choosing) { tipCards = true; Tip("PICK AN UPGRADE", "1", "2", "3"); }
            if (!tipCargo && me.Cargo > 0) { tipCargo = true; Tip("CARGO!  BRING IT HOME FOR TRINKETS"); }
        }

        static bool GoPressed(Step s)
        {
            var kb = Keyboard.current;
            var mouse = Mouse.current;
            if (kb != null)
            {
                foreach (var k in s.go) if (kb[k].wasPressedThisFrame) return true;
                if (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame) return true;
                // A step with nothing to try (target, convoy, haven, hunters): any key moves on. Esc is left to
                // the pause menu.
                if (s.go.Length == 0 && kb.anyKey.wasPressedThisFrame && !kb.escapeKey.wasPressedThisFrame) return true;
            }
            if (mouse != null && s.go.Length == 0 && (mouse.leftButton.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame)) return true;
            return false;
        }

        void Tip(string text, params string[] keys)
        {
            tip = text;
            tipKeys = keys;
            tipUntil = Time.time + 6f;
        }

        // ---------- drawing ----------

        void OnGUI()
        {
            if (steps == null || index >= steps.Length) return;
            var run = RunDirector.Instance;
            if (run == null || run.Phase == RunPhase.Won || run.Phase == RunPhase.Lost) return;
            GUI.depth = -10;   // over the rest of the HUD (crosshair included)
            var size = UIKit.Begin();
            DrawDummyTags();
            var s = steps[index];
            if (paused) DrawCard(s, size);
            else if (started) DrawReminder(s, size);
        }

        /// <summary>"TARGET" over each practice hulk, so it's easy to find.</summary>
        void DrawDummyTags()
        {
            var cam = Camera.main;
            if (cam == null) return;
            foreach (var h in dummies)
            {
                if (h == null || h.IsDead) continue;
                var p = UIKit.WorldToUI(cam, h.transform.position + Vector3.up * 14f);
                if (p.z <= 0f) continue;
                float pulse = 0.7f + 0.3f * Mathf.Sin(Time.unscaledTime * 4f);
                const string label = "PRACTICE TARGET";
                UIKit.Pill(p.x - (UIKit.TextWidth(label, 11, true) + 16f) * 0.5f, p.y - 40f, label, UIKit.WithAlpha(UIKit.Gold, 0.85f * pulse), new Color(0.15f, 0.1f, 0.02f), 11);
            }
        }

        /// <summary>The paused card: the controls as pictures, a two-word title and a short hint.</summary>
        void DrawCard(Step s, Vector2 size)
        {
            float W = size.x, H = size.y;
            UIKit.Dim(size, 0.5f);
            var r = new Rect(W * 0.5f - 280, H * 0.5f - 190, 560, 380);
            UIKit.Panel(r, UIKit.WithAlpha(UIKit.Gold, 0.75f), 16f, UIKit.InkDeep);

            UIKit.Text(new Rect(r.x + UIKit.Section, r.y + UIKit.Pad + 2, 200, 14), "TUTORIAL", 11, UIKit.Gold, true);
            UIKit.Pips(new Rect(r.xMax - UIKit.Section - steps.Length * 14, r.y + UIKit.Pad + 6, steps.Length * 14, 7), index, steps.Length, UIKit.Gold, 3f, UIKit.WithAlpha(UIKit.Edge, 0.35f));

            DrawIcon(s, new Rect(r.x, r.y + 44, r.width, 170), true);

            UIKit.Text(new Rect(r.x, r.y + 220, r.width, 44), s.title, 36, UIKit.Gold, true, TextAnchor.MiddleCenter);
            UIKit.Ornament(r.center.x, r.y + 270, 200f, 0.8f);
            UIKit.Text(new Rect(r.x, r.y + 280, r.width, 22), s.hint, 16, UIKit.Cream, false, TextAnchor.MiddleCenter);

            float a = 0.7f + 0.3f * Mathf.Sin(Time.unscaledTime * 5f);
            string prompt = s.go.Length > 0 ? "PRESS  " + KeyName(s.go[0]) + "  TO TRY IT"
                : s.icon == Icon.Mouse ? "CLICK TO TRY IT" : "PRESS ANY BUTTON TO CONTINUE";
            UIKit.Text(new Rect(r.x, r.yMax - 72, r.width, 22), prompt, 14, UIKit.WithAlpha(UIKit.Gold, a), true, TextAnchor.MiddleCenter);
            if (UIKit.Button(new Rect(r.xMax - UIKit.Pad - 132, r.yMax - UIKit.Pad - 28, 132, 28), "END TUTORIAL", false, 10)) Quit();
        }

        /// <summary>While the player does it: a small reminder under the top bar.</summary>
        void DrawReminder(Step s, Vector2 size)
        {
            float W = size.x;
            bool done = doneAt > 0f;
            float iconW = s.icon == Icon.Keys ? s.lit.Length * 34f - 6f : s.icon == Icon.Space ? 80f : 30f;
            string label = done ? "NICE!" : s.count != null ? $"{s.title}   {Mathf.Min(s.count(), ShotsPerGun)} / {ShotsPerGun}" : s.title;
            float textW = UIKit.TextWidth(label, 16, true);
            float w = iconW + textW + 52f;
            // Under whatever the HUD stacks at the top centre (upgrade timer, hunters pill, objective).
            var r = new Rect(W * 0.5f - w * 0.5f, UIKit.Banner(UIKit.Lane.Tutorial, Mathf.Max(74f, RunHUD.TopCentreBottom + 8f), 46f), w, 46f);
            // Wine-black with a brass edge like every other HUD panel; green when done, because green means
            // "you did it" (affirmation), whatever the theme.
            UIKit.Box(r, done ? new Color(0.1f, 0.3f, 0.14f, 0.9f) : UIKit.WithAlpha(UIKit.InkDeep, 0.92f), 12f);
            UIKit.Outline(r, done ? UIKit.WithAlpha(UIKit.Green, 0.7f) : UIKit.Edge, 1.5f, 12f);
            DrawIcon(s, new Rect(r.x + 16, r.y + 7, iconW, 32), false);
            UIKit.Text(new Rect(r.x + 28 + iconW, r.y, textW + 10, r.height), label, 16, done ? UIKit.Green : UIKit.Cream, true);
            if (s.hold > 0f && !done)
                UIKit.Bar(new Rect(r.x + 12, r.yMax - 6, r.width - 24, 3), held / s.hold, UIKit.Gold);

            if (!string.IsNullOrEmpty(tip) && Time.time < tipUntil)
            {
                float kw = tipKeys.Length * 30f;
                float tw = UIKit.TextWidth(tip, 13, true);
                float ww = kw + tw + 36f + (kw > 0 ? 10f : 0f);
                var tr = new Rect(W * 0.5f - ww * 0.5f, r.yMax + 8f, ww, 34f);
                UIKit.Box(tr, UIKit.WithAlpha(UIKit.InkDeep, 0.92f), 10f);
                UIKit.Outline(tr, UIKit.WithAlpha(UIKit.Edge, 0.6f), 1f, 10f);
                float x = tr.x + 16;
                foreach (var k in tipKeys) { KeyCap(new Rect(x, tr.y + 5, 24, 24), k, true); x += 30f; }
                if (kw > 0) x += 10f;
                UIKit.Text(new Rect(x, tr.y, tw + 4, tr.height), tip, 13, UIKit.Cream, true);
            }
        }

        void DrawIcon(Step s, Rect area, bool big)
        {
            float u = big ? 64f : 28f;   // key size
            Vector2 c = area.center;
            switch (s.icon)
            {
                case Icon.Keys:
                    if (big && IsWasd(s.lit))
                    {
                        // The WASD cluster, with this step's keys lit.
                        float g = 8f;
                        KeyCap(new Rect(c.x - u * 0.5f, c.y - u - g * 0.5f, u, u), "W", Has(s.lit, "W"));
                        KeyCap(new Rect(c.x - u * 1.5f - g, c.y + g * 0.5f, u, u), "A", Has(s.lit, "A"));
                        KeyCap(new Rect(c.x - u * 0.5f, c.y + g * 0.5f, u, u), "S", Has(s.lit, "S"));
                        KeyCap(new Rect(c.x + u * 0.5f + g, c.y + g * 0.5f, u, u), "D", Has(s.lit, "D"));
                    }
                    else
                    {
                        float total = s.lit.Length * u + (s.lit.Length - 1) * 6f;
                        float x = big ? c.x - total * 0.5f : area.x;
                        foreach (var k in s.lit) { KeyCap(new Rect(x, c.y - u * 0.5f, u, u), k, true); x += u + 6f; }
                    }
                    break;
                case Icon.Space:
                {
                    float sw = big ? 300f : 80f;
                    KeyCap(new Rect(big ? c.x - sw * 0.5f : area.x, c.y - u * 0.5f, sw, u), "SPACE", true);
                    break;
                }
                case Icon.Mouse:
                {
                    float mw = big ? 96f : 22f, mh = big ? 150f : 30f;
                    MouseIcon(new Rect(big ? c.x - mw * 0.5f : area.x + 4f, c.y - mh * 0.5f, mw, mh), s.leftClick, s.rightClick);
                    break;
                }
                default:
                {
                    // A pulsing marker ring like the HUD's: gold for the target, red for hunters, green for the haven.
                    float d = big ? 120f : 28f;
                    var rr = new Rect(big ? c.x - d * 0.5f : area.x, c.y - d * 0.5f, d, d);
                    Color col = s.icon == Icon.Haven ? UIKit.Green : s.icon == Icon.Hunter ? UIKit.Red : UIKit.Gold;
                    float pulse = 0.6f + 0.4f * Mathf.Sin(Time.unscaledTime * 4f);
                    UIKit.Outline(rr, UIKit.WithAlpha(col, pulse), big ? 5f : 2.5f, d * 0.5f);
                    float inner = d * 0.42f;
                    UIKit.Box(new Rect(rr.center.x - inner * 0.5f, rr.center.y - inner * 0.5f, inner, inner), UIKit.WithAlpha(col, 0.9f), inner * 0.5f);
                    break;
                }
            }
        }

        static bool IsWasd(string[] keys)
        {
            foreach (var k in keys) if (k != "W" && k != "A" && k != "S" && k != "D") return false;
            return keys.Length > 0;
        }

        static bool Has(string[] keys, string k) => Array.IndexOf(keys, k) >= 0;

        /// <summary>A keyboard key. The keys to press are yellow and pulse, because yellow is where the eye should go;
        /// the others are wine-black with a brass rim, in the theme.</summary>
        static void KeyCap(Rect r, string label, bool lit)
        {
            float depth = Mathf.Max(3f, r.height * 0.09f);
            float rad = Mathf.Min(r.width, r.height) * 0.16f;
            float pulse = lit ? 0.85f + 0.15f * Mathf.Sin(Time.unscaledTime * 5f) : 1f;
            Color top = lit ? UIKit.Gold * pulse : UIKit.FaceWine;
            top.a = 1f;
            Color side = lit ? new Color(0.55f, 0.38f, 0.1f) : new Color(0.08f, 0.03f, 0.035f);
            var cap = new Rect(r.x, r.y, r.width, r.height - depth);
            UIKit.Box(new Rect(r.x, r.y + depth, r.width, r.height - depth), side, rad);
            UIKit.Box(cap, top, rad);
            if (!lit) UIKit.Outline(cap, UIKit.WithAlpha(UIKit.Edge, 0.55f), 1f, rad);
            int size = Mathf.RoundToInt(label.Length > 2 ? r.height * 0.3f : r.height * 0.42f);
            UIKit.Text(cap, label, size, lit ? new Color(0.12f, 0.08f, 0.02f) : UIKit.Muted, true, TextAnchor.MiddleCenter);
        }

        /// <summary>A mouse seen from above, with the buttons to press lit.</summary>
        static void MouseIcon(Rect r, bool left, bool right)
        {
            float rad = r.width * 0.45f;
            UIKit.Box(r, UIKit.FaceWine, rad);
            UIKit.Outline(r, UIKit.WithAlpha(UIKit.Edge, 0.7f), r.width > 40f ? 1.5f : 1f, rad);
            float bh = r.height * 0.42f, half = r.width * 0.5f;
            float pulse = 0.85f + 0.15f * Mathf.Sin(Time.unscaledTime * 5f);
            Color on = UIKit.Gold * pulse; on.a = 1f;   // the button to press: yellow, where the eye should go
            if (left) UIKit.Box(new Rect(r.x + 2, r.y + 2, half - 3, bh), on, rad * 0.8f);
            if (right) UIKit.Box(new Rect(r.x + half + 1, r.y + 2, half - 3, bh), on, rad * 0.8f);
            UIKit.Box(new Rect(r.x + half - 1, r.y, 2, bh + 2), UIKit.WithAlpha(UIKit.Edge, 0.6f), 0f);
            UIKit.Box(new Rect(r.x, r.y + bh + 1, r.width, 2), UIKit.WithAlpha(UIKit.Edge, 0.6f), 0f);
            float ww = Mathf.Max(3f, r.width * 0.14f);
            UIKit.Box(new Rect(r.center.x - ww * 0.5f, r.y + bh * 0.3f, ww, bh * 0.45f), UIKit.Gold, ww * 0.5f);
            if (r.height > 60f)
            {
                // Name the lit buttons on the big picture.
                if (left) UIKit.Text(new Rect(r.x - 90, r.y + bh * 0.5f - 10, 80, 20), "FIRE", 14, UIKit.Gold, true, TextAnchor.MiddleRight);
                if (right) UIKit.Text(new Rect(r.xMax + 10, r.y + bh * 0.5f - 10, 80, 20), "AIM", 14, UIKit.Gold, true);
            }
        }

        static string KeyName(Key k) => k switch
        {
            Key.Space => "SPACE",
            Key.UpArrow => "UP",
            _ => k.ToString().ToUpperInvariant(),
        };
    }
}
