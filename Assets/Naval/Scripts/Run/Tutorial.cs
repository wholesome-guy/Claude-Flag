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
        void Awake() => useGUILayout = true;

        public static bool Active { get; private set; }

        /// <summary>What the player can do. Each early step lets through only what it teaches.</summary>
        [Flags]
        public enum Control
        {
            None = 0, SailUp = 1, SailDown = 2, SteerLeft = 4, SteerRight = 8, Look = 16, Aim = 32, Fire = 64,
            Swivel = 128, Mortar = 256, Trim = 512, CrewGuns = 1024, Other = 2048,
            All = ~0,
        }

        static Control allowed = Control.All;

        /// <summary>Input scripts ask before acting: outside the tutorial everything is allowed.</summary>
        public static bool Allows(Control c) => !Active || (allowed & c) != 0;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Active = false; allowed = Control.All; }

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
            allowed = Control.All;
            UpgradeDirector.ApplyTimeScale(1f);
            RunDirector.Instance?.LocalRestart();
            if (RunHUD.TutorialFromTitle) { RunHUD.TutorialFromTitle = false; RunHUD.ShowTitle(); }
        }

        enum Gesture { None, StickUp, StickDown, StickLeft, StickRight, DragLeft, DragRight, DragUp, DragDown, Aim, Fire, Swivel, Mortar, DoubleTap }

        enum Icon { Keys, Mouse, Space, Target, Hunter, Haven }

        class Step
        {
            public string title, hint;
            /// <summary>The same lesson on a phone: what to do, the picture, and the control to ring.</summary>
            public string touchHint;
            public Gesture gesture;
            public TouchControls.Part part;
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
            /// <summary>0..1 shown as the bar (a turn or a look); the step is done at 1.</summary>
            public Func<float> progress;
            /// <summary>Runs as the step is left (despawn its targets).</summary>
            public Action onDone;
            /// <summary>What the step lets the player do (everything once the lessons are over).</summary>
            public Control allow = Control.All;
            /// <summary>The ship stays furled and stopped during this step.</summary>
            public bool anchored;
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

        // Practice targets: spawned for one lesson each and removed once it's done, so they never pile up.
        readonly System.Collections.Generic.List<Health> targets = new();
        Health airTarget;
        float airBaseY, lowerStart = -1f;
        const float AirHeight = 14f, LowerTime = 3f;
        /// <summary>Heading at the start of a turn step, to measure the quarter turn.</summary>
        float headingAt;
        ShipCamera shipCam;

        bool HasSwivel => me != null && me.Builder != null && me.Builder.Swivels.Count > 0;
        bool HasMortar => me != null && me.Builder != null && me.Builder.Mortar != null;
        /// <summary>In any aim view (spyglass included): the next card waits until the player lets go.</summary>
        bool AnyAiming => guns != null && (guns.Aiming || guns.MortarAiming || guns.SwivelAiming);

        void OnDisable()
        {
            if (paused) Resume();
            TouchControls.Hint = TouchControls.Part.None;
        }

        bool cardTapped;   // a phone: the paused card was tapped (not on END TUTORIAL)

        /// <summary>The control to ring now. A gun lesson points at the way into its aim first, then at FIRE.</summary>
        TouchControls.Part HintFor(Step s)
        {
            if (!TouchControls.On || guns == null) return TouchControls.Part.None;
            return s.part switch
            {
                TouchControls.Part.Fire when !guns.Aiming => TouchControls.Part.Aim,
                TouchControls.Part.Mortar when guns.MortarAiming => TouchControls.Part.Fire,
                TouchControls.Part.Swivel when guns.SwivelAiming => TouchControls.Part.Fire,
                TouchControls.Part.Aim when guns.Aiming => TouchControls.Part.None,
                _ => s.part,
            };
        }

        Vector3 Fwd { get { var f = me.transform.forward; f.y = 0f; return f.normalized; } }
        Vector3 Right => Vector3.Cross(Vector3.up, Fwd);

        /// <summary>A practice target at <paramref name="offset"/> (ship frame: x right, z forward), lying
        /// alongside. Held still (kinematic) and too tough to sink: it only has to be shot at.</summary>
        Health SpawnTarget(float x, float z)
        {
            var run = RunDirector.Instance;
            Vector3 p = me.transform.position + Right * x + Fwd * z;
            var h = run.SpawnDummy(p, Fwd);
            h.SetMaxHealth(h.maxHealth * 40f, true);
            var rb = h.GetComponent<Rigidbody>();
            if (rb) { rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero; rb.isKinematic = true; }
            targets.Add(h);
            return h;
        }

        void ClearTargets()
        {
            foreach (var t in targets) if (t) Destroy(t.gameObject);
            targets.Clear();
            airTarget = null;
            lowerStart = -1f;
        }

        /// <summary>The left target floats above the sea for the first shot (aim up), then sinks to the waterline.</summary>
        void SpawnAirTarget()
        {
            airTarget = SpawnTarget(-110f, 0f);
            airBaseY = airTarget.transform.position.y;
            airTarget.transform.position += Vector3.up * AirHeight;
            lowerStart = -1f;
        }

        void UpdateAirTarget()
        {
            if (airTarget == null) return;
            float k = lowerStart < 0f ? 0f : Mathf.SmoothStep(0f, 1f, (Time.time - lowerStart) / LowerTime);
            var p = airTarget.transform.position;
            p.y = airBaseY + AirHeight * (1f - k);
            airTarget.transform.position = p;
            var rb = airTarget.GetComponent<Rigidbody>();
            if (rb) rb.position = p;
        }

        /// <summary>Signed degrees the ship has turned since the step began (right is positive).</summary>
        float Turned => Mathf.DeltaAngle(headingAt, me.transform.eulerAngles.y);

        /// <summary>Signed degrees the camera looks away from the bow (right is positive).</summary>
        float LookAngle => shipCam != null ? Mathf.DeltaAngle(me.transform.eulerAngles.y, shipCam.Yaw) : 0f;

        const Control Gunnery = Control.Look | Control.Aim | Control.Fire;

        void Start()
        {
            var run = RunDirector.Instance;
            // The practice waters: from the start, past the target, round to where the haven opens.
            if (run != null) TutorialBorder.Create(Ballistics.FlatVec(run.TargetPoint) * 0.5f, 1300f);
            steps = new[]
            {
                // Sails: two taps of W to full sail, two of S to furl and stop. From then on the ship stays put
                // (anchored) until the guns have been taught.
                new Step { title = "RAISE SAILS", touchHint = "push the stick up twice: more sail, more speed", gesture = Gesture.StickUp, part = TouchControls.Part.Stick,
                    hint = "press W twice: more sail, more speed", icon = Icon.Keys, lit = new[] { "W" },
                    go = new[] { Key.W, Key.UpArrow }, allow = Control.SailUp,
                    doing = () => me.Ship.sailLevel >= Mathf.Min(2, me.Ship.MaxSailLevel) },
                new Step { title = "LOWER SAILS", touchHint = "pull the stick down twice to furl the sails and stop", gesture = Gesture.StickDown, part = TouchControls.Part.Stick,
                    hint = "press S twice to furl the sails and stop", icon = Icon.Keys, lit = new[] { "S" },
                    go = new[] { Key.S, Key.DownArrow }, allow = Control.SailDown,
                    doing = () => me.Ship.sailLevel == 0 && Speed < 0.8f },
                // Steering: hold A until the ship has made a quarter turn, then D back. The bar is the turn.
                new Step { title = "STEER LEFT", touchHint = "hold the stick left to turn the ship to port", gesture = Gesture.StickLeft, part = TouchControls.Part.Stick,
                    hint = "hold A to turn the ship to port", icon = Icon.Keys, lit = new[] { "A" },
                    go = new[] { Key.A, Key.LeftArrow }, allow = Control.SteerLeft, anchored = true,
                    progress = () => Mathf.Clamp01(-Turned / 90f) },
                new Step { title = "STEER RIGHT", touchHint = "hold the stick right to turn back to starboard", gesture = Gesture.StickRight, part = TouchControls.Part.Stick,
                    hint = "hold D to turn back to starboard", icon = Icon.Keys, lit = new[] { "D" },
                    go = new[] { Key.D, Key.RightArrow }, allow = Control.SteerRight, anchored = true,
                    progress = () => Mathf.Clamp01(Turned / 90f) },
                // The camera.
                new Step { title = "LOOK LEFT", touchHint = "drag left across the open screen to look left", gesture = Gesture.DragLeft, part = TouchControls.Part.None,
                    hint = "move the mouse to the left", icon = Icon.Mouse, allow = Control.Look, anchored = true,
                    progress = () => Mathf.Clamp01(-LookAngle / 75f) },
                new Step { title = "LOOK RIGHT", touchHint = "drag right to look right", gesture = Gesture.DragRight, part = TouchControls.Part.None,
                    hint = "move the mouse to the right", icon = Icon.Mouse, allow = Control.Look, anchored = true,
                    progress = () => Mathf.Clamp01(LookAngle / 75f) },
                // Broadsides: a target to starboard at sea level, three shots; then one to port that floats above
                // the sea for the first shot (aim higher) and comes down to the waterline for the last two (lower).
                new Step { title = "AIM", touchHint = "look at the ship on your right and press AIM", gesture = Gesture.Aim, part = TouchControls.Part.Aim,
                    hint = "look at the ship on your right and hold right click", icon = Icon.Mouse, rightClick = true, hold = 0.8f,
                    allow = Gunnery & ~Control.Fire, anchored = true,
                    onShow = () => { ClearTargets(); SpawnTarget(110f, 0f); }, doing = () => guns != null && guns.Aiming },
                new Step { title = "FIRE", touchHint = "aim at the ship on your right and tap FIRE - 3 broadsides", gesture = Gesture.Fire, part = TouchControls.Part.Fire,
                    hint = "aim at the ship on your right, left click - 3 broadsides", icon = Icon.Mouse, leftClick = true, rightClick = true,
                    allow = Gunnery, anchored = true, doing = () => Broadsides >= ShotsPerGun, count = () => Broadsides, onDone = ClearTargets },
                new Step { title = "AIM HIGHER", touchHint = "a target on your left: AIM, drag UP to aim higher, then FIRE", gesture = Gesture.DragUp, part = TouchControls.Part.Fire,
                    hint = "a target on your left: move the mouse UP to aim higher, then fire", icon = Icon.Mouse, leftClick = true, rightClick = true,
                    allow = Gunnery, anchored = true, onShow = () => { ClearTargets(); SpawnAirTarget(); },
                    doing = () => Broadsides >= 1, onDone = () => lowerStart = Time.time },
                new Step { title = "AIM LOWER", touchHint = "it's down at the water: drag DOWN to aim lower - 2 broadsides", gesture = Gesture.DragDown, part = TouchControls.Part.Fire,
                    hint = "it's down at the water: move the mouse DOWN to aim lower - 2 broadsides", icon = Icon.Mouse, leftClick = true, rightClick = true,
                    allow = Gunnery, anchored = true, ready = () => lowerStart >= 0f && Time.time - lowerStart > LowerTime,
                    doing = () => Broadsides >= 2, count = () => Broadsides + 1, onDone = ClearTargets },
                // Swivel: two close targets off the bows. Mortar: one far ahead, where only the mortar reaches.
                new Step { title = "SWIVEL GUN", touchHint = "tap a swivel on your ship card, look at a close target, FIRE - 3 shots", gesture = Gesture.Swivel, part = TouchControls.Part.Swivel,
                    hint = "hold F to lock on a close target, click to fire - 3 shots", icon = Icon.Keys, lit = new[] { "F" },
                    go = new[] { Key.F }, allow = Control.Look | Control.Swivel | Control.Fire, anchored = true,
                    onShow = () => { ClearTargets(); SpawnTarget(32f, 30f); SpawnTarget(-32f, 30f); },
                    doing = () => Swivels >= ShotsPerGun || StepTimedOut, count = () => Swivels, skip = () => !HasSwivel, onDone = ClearTargets },
                new Step { title = "MORTAR", touchHint = "tap the mortar on your ship card, put the ring on the far target, FIRE", gesture = Gesture.Mortar, part = TouchControls.Part.Mortar,
                    hint = "hold Q, put the ring on the far target, click to lob - 3 shells", icon = Icon.Keys, lit = new[] { "Q" },
                    go = new[] { Key.Q }, allow = Control.Look | Control.Mortar | Control.Fire, anchored = true,
                    onShow = () => { ClearTargets(); SpawnTarget(0f, 200f); },
                    doing = () => (Mortars >= ShotsPerGun && Time.time - guns.LastHandMortar > 3f) || StepTimedOut, count = () => Mortars, skip = () => !HasMortar,
                    onDone = ClearTargets },
                // Free from here on: everything is allowed.
                new Step { title = "SET SAIL", touchHint = "push the stick up to raise the sails again", gesture = Gesture.StickUp, part = TouchControls.Part.Stick,
                    hint = "press W to raise the sails again", icon = Icon.Keys, lit = new[] { "W" },
                    go = new[] { Key.W, Key.UpArrow }, doing = () => me.Ship.sailLevel >= 1 },
                // The golden wind: each gust swells the sails and the wind streaks round the ship turn gold at its
                // peak. Space then is a perfect trim (double speed); too early or late is weaker, a slack sail luffs.
                new Step { title = "GOLDEN WIND", touchHint = "wait for the wind to turn GOLD, then double tap the open screen", gesture = Gesture.DoubleTap, part = TouchControls.Part.None,
                    hint = "wait for the wind to turn GOLD, then tap Space: double speed", icon = Icon.Space,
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
            if (me != null) headingAt = me.transform.eulerAngles.y;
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
                shipCam = Camera.main ? Camera.main.GetComponent<ShipCamera>() : null;
            }
            UpdateAirTarget();
            // Only what the current step teaches gets through; once the lessons are over, everything does.
            var cur = index < steps.Length ? steps[index] : null;
            allowed = cur != null ? cur.allow : Control.All;
            if (cur != null && cur.anchored) Anchor();
            else if (cur != null && index <= 1 && me.Ship.sailLevel == 0) Brake();
            if (run.Phase == RunPhase.Won || run.Phase == RunPhase.Lost) { allowed = Control.All; if (paused) Resume(); return; }
            var up = UpgradeDirector.Instance;
            bool choosing = up != null && up.Choosing;

            if (paused)
            {
                // A beat to read the card before it can be closed (the tutorial runs at an unhurried pace).
                bool go = TouchControls.On ? cardTapped : GoPressed(steps[index]);
                cardTapped = false;
                TouchControls.Hint = TouchControls.Part.None;
                if (!PauseMenu.Open && Time.unscaledTime - pausedAt > 1.2f && go) Resume();
                return;
            }
            if (index >= steps.Length) { TouchControls.Hint = TouchControls.Part.None; return; }
            TouchControls.Hint = started && doneAt < 0f ? HintFor(steps[index]) : TouchControls.Part.None;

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
                if (s.progress != null)
                {
                    held = s.progress();
                    if (!me.IsSunk && held >= 1f) { doneAt = Time.time; Sfx.Play(Sfx.Kind.Sparkle, me.transform.position, 0.6f); }
                }
                else if (!me.IsSunk && s.doing())
                {
                    held += Time.deltaTime;
                    if (held >= s.hold) { doneAt = Time.time; Sfx.Play(Sfx.Kind.Sparkle, me.transform.position, 0.6f); }
                }
                else if (s.hold > 0f) held = Mathf.Max(0f, held - Time.deltaTime * 0.5f);
            }
            // "Nice!" for a moment, then the next step's card.
            else if (Time.time - doneAt > 2.5f)
            {
                TouchControls.ReleaseAim();   // AIM can be locked on a phone: the next card waits for the guns to be put away
                steps[index].onDone?.Invoke();
                index++;
                held = 0f;
                doneAt = -1f;
                started = false;
            }

            if (!tipCards && choosing) { tipCards = true; if (TouchControls.On) Tip("TAP AN UPGRADE"); else Tip("PICK AN UPGRADE", "1", "2", "3"); }
            if (!tipCargo && me.Cargo > 0) { tipCargo = true; Tip("CARGO!  BRING IT HOME FOR TRINKETS"); }
        }

        float Speed => me != null && me.Ship.Body != null ? Ballistics.FlatVec(me.Ship.Body.linearVelocity).magnitude : 0f;

        /// <summary>The ship's way comes off quickly (furled sails alone take a long time to stop it).</summary>
        void Brake()
        {
            var rb = me.Ship.Body;
            if (rb == null || rb.isKinematic) return;
            Vector3 v = rb.linearVelocity;
            Vector3 flat = Ballistics.FlatVec(v) * Mathf.Exp(-0.9f * Time.deltaTime);
            rb.linearVelocity = new Vector3(flat.x, v.y, flat.z);
        }

        /// <summary>Furled and still while the turns, the look round and the guns are taught.</summary>
        void Anchor()
        {
            me.Ship.sailLevel = 0;
            Brake();
        }

        /// <summary>The pointer is on the card's END TUTORIAL button (kept by OnGUI, in its own scaled coordinates):
        /// a click there must quit, not count as "click to continue" (Update runs first and closed the card).</summary>
        static bool overEndButton;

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
            if (mouse != null && s.go.Length == 0 && !overEndButton && (mouse.leftButton.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame)) return true;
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
            // Draw order between scripts (a lower depth draws on top and sees clicks first). Unity only sorts by it
            // when the script takes the Layout pass, so every HUD script takes it and returns at once: no GUILayout here.
            GUI.depth = -10;   // over the rest of the HUD (crosshair included)
            if (Event.current.type == EventType.Layout) return;
            if (steps == null || index >= steps.Length) return;
            var run = RunDirector.Instance;
            if (run == null || run.Phase == RunPhase.Won || run.Phase == RunPhase.Lost) return;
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
            foreach (var h in targets)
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
            // A tap anywhere closes the card; END TUTORIAL is drawn later, so it wins where they overlap.
            if (TouchControls.On && UIKit.Tap(new Rect(0f, 0f, W, H))) cardTapped = true;
            var r = new Rect(W * 0.5f - 280, H * 0.5f - 190, 560, 380);
            UIKit.Panel(r, UIKit.WithAlpha(UIKit.Gold, 0.75f), 16f, UIKit.InkDeep);

            UIKit.Text(new Rect(r.x + UIKit.Section, r.y + UIKit.Pad + 2, 200, 14), "TUTORIAL", 11, UIKit.Gold, true);
            UIKit.Pips(new Rect(r.xMax - UIKit.Section - steps.Length * 14, r.y + UIKit.Pad + 6, steps.Length * 14, 7), index, steps.Length, UIKit.Gold, 3f, UIKit.WithAlpha(UIKit.Edge, 0.35f));

            DrawIcon(s, new Rect(r.x, r.y + 44, r.width, 170), true);

            UIKit.Text(new Rect(r.x, r.y + 220, r.width, 44), s.title, 36, UIKit.Gold, true, TextAnchor.MiddleCenter);
            UIKit.Ornament(r.center.x, r.y + 270, 200f, 0.8f);
            UIKit.Text(new Rect(r.x, r.y + 280, r.width, 22), HintText(s), 16, UIKit.Cream, false, TextAnchor.MiddleCenter);

            float a = 0.7f + 0.3f * Mathf.Sin(Time.unscaledTime * 5f);
            string prompt = s.go.Length > 0 ? "PRESS  " + KeyName(s.go[0]) + "  TO TRY IT"
                : s.icon == Icon.Mouse ? "CLICK TO TRY IT" : "PRESS ANY BUTTON TO CONTINUE";
            if (TouchControls.On) prompt = s.gesture != Gesture.None ? "TAP TO TRY IT" : "TAP TO CONTINUE";
            UIKit.Text(new Rect(r.x, r.yMax - 72, r.width, 22), prompt, 14, UIKit.WithAlpha(UIKit.Gold, a), true, TextAnchor.MiddleCenter);
            float ew = TouchControls.On ? 150f : 132f, eh = TouchControls.On ? 40f : 28f;
            var endRect = new Rect(r.xMax - UIKit.Pad - ew, r.yMax - UIKit.Pad - eh, ew, eh);
            if (Event.current.type == EventType.Repaint) overEndButton = endRect.Contains(Event.current.mousePosition);
            if (UIKit.Button(endRect, "END TUTORIAL", false, 10)) Quit();
        }

        static string HintText(Step s) => TouchControls.On && s.touchHint != null ? TouchControls.AimWords(s.touchHint) : s.hint;

        /// <summary>While the player does it: a small reminder under the top bar.</summary>
        void DrawReminder(Step s, Vector2 size)
        {
            float W = size.x;
            bool done = doneAt > 0f;
            float iconW = TouchControls.On && s.gesture != Gesture.None ? 32f : s.icon == Icon.Keys ? s.lit.Length * 34f - 6f : s.icon == Icon.Space ? 80f : 30f;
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
            if ((s.hold > 0f || s.progress != null) && !done)
                UIKit.Bar(new Rect(r.x + 12, r.yMax - 6, r.width - 24, 3), s.progress != null ? held : held / s.hold, UIKit.Gold);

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
            if (TouchControls.On && s.gesture != Gesture.None)
            {
                DrawGesture(s.gesture, big ? c : new Vector2(area.x + 16f, c.y), big ? 1f : 0.24f);
                return;
            }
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

        /// <summary>A lesson's picture on a phone, 130 units tall at <paramref name="k"/> = 1: the joystick pushed the right
        /// way, a finger dragging, the button to press, or a finger tapping twice. Yellow is what to do.</summary>
        static void DrawGesture(Gesture g, Vector2 c, float k)
        {
            float beat = Mathf.Repeat(Time.unscaledTime * 0.8f, 1f), push = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(beat * 2.2f));
            Vector2 dir = g switch
            {
                Gesture.StickUp or Gesture.DragUp => Vector2.down,   // UI y runs down
                Gesture.StickDown or Gesture.DragDown => Vector2.up,
                Gesture.StickLeft => Vector2.left,
                Gesture.StickRight => Vector2.right,
                // The view turns the way the finger goes, like the mouse.
                Gesture.DragLeft => Vector2.left,
                Gesture.DragRight => Vector2.right,
                _ => Vector2.zero,
            };
            void Ring(Vector2 at, float r, Color fill, Color edge)
            {
                r *= k;
                var b = new Rect(at.x - r, at.y - r, r * 2f, r * 2f);
                UIKit.Box(b, fill, r);
                UIKit.Outline(b, edge, Mathf.Max(1.5f, 4f * k), r);
            }
            void Pic(Vector2 at, float size, string id)
            {
                var tex = TrinketIcons.Load("GunIcons", id);
                if (tex != null) GUI.DrawTexture(new Rect(at.x - size * k * 0.5f, at.y - size * k * 0.5f, size * k, size * k), tex, ScaleMode.ScaleToFit, true);
            }
            switch (g)
            {
                case Gesture.StickUp: case Gesture.StickDown: case Gesture.StickLeft: case Gesture.StickRight:
                    Ring(c, 65f, UIKit.FaceWine, UIKit.Edge);
                    Ring(c + dir * (42f * push * k), 28f, UIKit.Gold, UIKit.Cream);
                    break;
                case Gesture.DragLeft: case Gesture.DragRight: case Gesture.DragUp: case Gesture.DragDown:
                {
                    Vector2 a = c - dir * (60f * k), b = c + dir * (60f * k);
                    for (int i = 0; i < 7; i++)
                    {
                        float r = Mathf.Max(1f, 4f * k);
                        var p = Vector2.Lerp(a, b, i / 6f);
                        UIKit.Box(new Rect(p.x - r, p.y - r, r * 2f, r * 2f), UIKit.WithAlpha(UIKit.Cream, 0.4f), r);
                    }
                    Ring(Vector2.Lerp(a, b, push), 24f, UIKit.Gold, UIKit.Cream);
                    break;
                }
                case Gesture.Aim: case Gesture.Fire: case Gesture.Swivel: case Gesture.Mortar:
                {
                    float press = 1f - 0.1f * Mathf.Max(0f, Mathf.Sin(Time.unscaledTime * 5f));
                    bool fire = g == Gesture.Fire;
                    Ring(c, 62f * press, fire ? UIKit.FaceCrimson : UIKit.FaceWine, UIKit.Gold);
                    if (g == Gesture.Aim) TouchControls.Sight(c, 26f * k, UIKit.Gold);
                    else Pic(c, g == Gesture.Swivel ? 124f : 84f, fire ? "broadside" : g == Gesture.Swivel ? "swivel" : "mortar");
                    break;
                }
                case Gesture.DoubleTap:
                {
                    // Two quick ripples, then a rest.
                    for (int i = 0; i < 2; i++)
                    {
                        float t = Mathf.Clamp01((beat - i * 0.22f) / 0.45f);
                        if (t > 0f && t < 1f) { float r = Mathf.Lerp(22f, 62f, t) * k; UIKit.Outline(new Rect(c.x - r, c.y - r, r * 2f, r * 2f), UIKit.WithAlpha(UIKit.Gold, 1f - t), Mathf.Max(1.5f, 5f * k), r); }
                    }
                    Ring(c, 22f, UIKit.Gold, UIKit.Cream);
                    if (k > 0.5f) UIKit.Text(new Rect(c.x + 70f, c.y - 16f, 60f, 32f), "×2", 26, UIKit.Gold, true);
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
