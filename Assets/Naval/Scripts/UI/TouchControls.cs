using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using ETouch = UnityEngine.InputSystem.EnhancedTouch;

namespace Naval
{
    /// <summary>
    /// The phone's controls. At sea: a joystick bottom left (sideways steers; up and down raise and lower the sails),
    /// AIM bottom right with AMMO above it (and FIRE, if AIM locks), and a drag anywhere else turns the camera. Two fingers
    /// zoom, a double tap trims the sails. The mortar and swivel are picked by tapping them on the ship card, an ability by tapping it.
    /// In menus the first finger is a pointer for <see cref="UIKit.Tap"/>: IMGUI gets no touches at all when the project
    /// uses only the new Input System, so the menus can't rely on GUI.Button here.
    /// The input scripts read the results (<see cref="Stick"/>, <see cref="FirePressed"/>...) next to the keys and mouse.
    /// </summary>
    [DefaultExecutionOrder(-500)]   // before every script that reads it
    public class TouchControls : MonoBehaviour
    {
        // ---------- on or off ----------

        static bool decided, on;

        /// <summary>The game is played by touch: Android, Unity's Device Simulator, or the editor with
        /// Naval > Touch controls in the editor ticked. Never on Windows or the web.</summary>
        public static bool On
        {
            get
            {
                if (!decided) { decided = true; on = Detect(); }
                return on;
            }
        }

#if UNITY_EDITOR
        public const string EditorKey = "Naval.TouchInEditor";
#endif

        static bool Detect()
        {
#if UNITY_EDITOR
            return UnityEngine.Device.Application.isMobilePlatform || UnityEditor.EditorPrefs.GetBool(EditorKey, false);
#elif UNITY_ANDROID
            return true;
#else
            return false;
#endif
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            decided = false;
            ClearFrame();
            Stick = Vector2.zero;
            SailUp = SailDown = AmmoHeld = AimHeld = AimLocked = PointerDown = false;
            Mode = GunMode.None;
            Hint = Part.None;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Spawn()
        {
            if (!On || FindAnyObjectByType<TouchControls>() != null) return;
            var go = new GameObject("Touch Controls");
            DontDestroyOnLoad(go);
            go.AddComponent<TouchControls>();
        }

        void OnEnable()
        {
            ETouch.EnhancedTouchSupport.Enable();
#if UNITY_EDITOR
            // Without a simulated phone the mouse stands in for a finger.
            if (Touchscreen.current == null) ETouch.TouchSimulation.Enable();
#endif
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
        }

        void OnDisable()
        {
#if UNITY_EDITOR
            ETouch.TouchSimulation.Disable();
#endif
            ETouch.EnhancedTouchSupport.Disable();
        }

        // ---------- what the game reads ----------

        public enum GunMode { None, Mortar, Swivel }

        /// <summary>The joystick, -1..1 both ways (y up).</summary>
        public static Vector2 Stick { get; private set; }
        /// <summary>The joystick is pushed far enough up / down to work the sails.</summary>
        public static bool SailUp { get; private set; }
        public static bool SailDown { get; private set; }
        public static bool SailUpPressed { get; private set; }
        public static bool SailDownPressed { get; private set; }
        /// <summary>How far the view was dragged this frame, in degrees (x right, y up).</summary>
        public static Vector2 Look { get; private set; }
        /// <summary>Two fingers pinching this frame: above 1 they close in, and the view backs off by as much.</summary>
        public static float Pinch { get; private set; } = 1f;
        public static bool Pinching { get; private set; }
        public static bool FirePressed { get; private set; }
        public static bool TrimPressed { get; private set; }
        public static bool PausePressed { get; private set; }
        /// <summary>A finger came down anywhere this frame, menus included (skipping reveals).</summary>
        public static bool AnyTap { get; private set; }
        /// <summary>The gun tapped on the ship card, aimed until it's tapped again.</summary>
        public static GunMode Mode { get; private set; }

        static bool AimHeld;
        /// <summary>AIM pressed once in LOCK mode: aiming until it's pressed again.</summary>
        public static bool AimLocked { get; private set; }
        public static bool Aim => (AimLocked || AimHeld) && Mode == GunMode.None;   // the mortar and swivel aim by themselves

        /// <summary>HOLD mode: there is no FIRE button. AIM takes its place, and letting go of it fires.</summary>
        static bool LetGoFires => !GameSettings.AimLock;
        /// <summary>After letting go, the aim stays on until this time: the guns go off one after another, and each
        /// shoots where the view points.</summary>
        static float aimUntil = -9f;
        static bool holding;   // the finger is on AIM right now (not the linger after)
        const float AimLinger = 0.6f;

        /// <summary>HOLD style: AMMO held long enough for the wheel. The finger's travel steers it.</summary>
        public static bool AmmoHeld { get; private set; }
        public static Vector2 AmmoDelta { get; private set; }
        /// <summary>AMMO was tapped (HOLD style: the next kind; TAP style: the wheel up or away).</summary>
        public static bool AmmoTapped { get; private set; }
        /// <summary>TAP style: a finger on the open wheel, from its middle (UI units, y down), and its letting go.</summary>
        public static Vector2? WheelPoint { get; private set; }
        public static bool WheelReleased { get; private set; }

        /// <summary>Stop aiming everything (the tutorial, between lessons).</summary>
        public static void ReleaseAim() { AimLocked = AimHeld = false; aimUntil = -9f; Mode = GunMode.None; }

        /// <summary>The control the tutorial is teaching: it gets a pulsing yellow ring.</summary>
        public enum Part { None, Stick, Fire, Aim, Mortar, Swivel, Ability }
        public static Part Hint;

        // ---------- the menu pointer (screen pixels, y down) ----------

        public static bool PointerDown { get; private set; }
        public static Vector2 PointerPos { get; private set; }
        public static Vector2 PointerStart { get; private set; }
        /// <summary>The finger has scrolled a list: letting go isn't a tap.</summary>
        public static bool PointerDragged;

        // ---------- layout (UI units of the sea HUD) ----------

        const float StickR = 74f, StickGrab = 130f, KnobR = 32f;
        const float FireR = 54f, AimR = 40f, AmmoR = 37f, PauseSize = 44f;

        static Vector2 StickC(float H) => new(UIKit.SafeL + 156f, H - UIKit.SafeB - 118f);
        /// <summary>The big button: AIM in HOLD mode, FIRE in LOCK. Well in from the corner, where the thumb rests.</summary>
        static Vector2 FireC(float W, float H) => new(W - UIKit.SafeR - 294f, H - UIKit.SafeB - 80f);
        /// <summary>LOCK mode's AIM: left of FIRE, under AMMO.</summary>
        static Vector2 AimC(float W, float H) => FireC(W, H) + new Vector2(-112f, -8f);
        /// <summary>AMMO: above the big button and a bit to its left, where the thumb swings.</summary>
        static Vector2 AmmoC(float W, float H) => FireC(W, H) + new Vector2(-44f, -97f);
        /// <summary>How far the buttons reach in from the right, for what's drawn along the bottom.</summary>
        public static float ButtonsReach => UIKit.SafeR + 294f + (LetGoFires ? FireR : 112f + AimR) + 10f;
        public static float StickReach => UIKit.SafeL + 156f + StickR + 10f;
        /// <summary>The menu button, left of the kill count beside the XP gauge.</summary>
        static Rect PauseR(float W) => new(W - UIKit.SafeR - UIKit.Pad - RunHUD.GaugeBox - RunHUD.KillBox - UIKit.Gap * 2f - PauseSize, UIKit.Pad, PauseSize, PauseSize);

        // ---------- fingers ----------

        enum Role { Menu, Stick, Look, Fire, Aim, Ammo, Wheel, Spent }

        class Finger { public Role role; public Vector2 start, last; public float at, travel; }

        readonly Dictionary<int, Finger> fingers = new();
        readonly List<int> gone = new();
        readonly List<Finger> looking = new();   // the fingers on open water this frame
        float pinchSpan = -1f;                   // how far apart two of them were last frame (-1: not pinching)
        int pointerId = -1;
        float lastTapAt = -9f;
        Vector2 lastTapPos;
        bool pauseOnReturn;

        /// <summary>Degrees the view turns for a drag as long as the screen is tall.</summary>
        const float TurnPerHeight = 200f, TiltScale = 0.6f;
        const float TapTime = 0.25f, TapSlop = 18f, DoubleTapGap = 0.32f, DoubleTapReach = 110f, WheelHold = 0.2f;

        static void ClearFrame()
        {
            Look = AmmoDelta = Vector2.zero;
            Pinch = 1f;
            FirePressed = TrimPressed = PausePressed = AnyTap = AmmoTapped = WheelReleased = SailUpPressed = SailDownPressed = false;
            WheelPoint = null;
        }

        static bool AtSea
        {
            get
            {
                var run = RunDirector.Instance;
                return run != null && (run.Phase == RunPhase.Outbound || run.Phase == RunPhase.Raid);
            }
        }

        /// <summary>The sea controls work and show: under way, with no menu, card pick or tutorial card up.</summary>
        static bool Sailing => AtSea && !GameUI.Blocking && !PauseMenu.Open;

        void OnApplicationPause(bool paused) { if (paused) pauseOnReturn = true; }

        void Update()
        {
            ClearFrame();
#if UNITY_EDITOR
            // Entering Play mode can switch the mouse-as-finger off again.
            if (Touchscreen.current == null) ETouch.TouchSimulation.Enable();
#endif
            float k = UIKit.TouchScale(false);
            float W = Screen.width / k, H = Screen.height / k;
            bool sailing = Sailing;
            if (!AtSea) ReleaseAim();
            // Back from another app mid-voyage: the menu, not straight into a broadside.
            if (pauseOnReturn) { pauseOnReturn = false; if (sailing) PausePressed = true; }

            Vector2 stick = Vector2.zero;
            bool aimHeld = false, ammoHeld = false, pointerSeen = false;
            Vector2 look = Vector2.zero;
            looking.Clear();
            gone.Clear();
            foreach (var id in fingers.Keys) gone.Add(id);

            foreach (var t in ETouch.Touch.activeTouches)
            {
                int id = t.touchId;
                gone.Remove(id);
                var px = new Vector2(t.screenPosition.x, Screen.height - t.screenPosition.y);
                Vector2 p = px / k;
                bool began = t.phase == UnityEngine.InputSystem.TouchPhase.Began;
                bool ended = t.phase == UnityEngine.InputSystem.TouchPhase.Ended, cancelled = t.phase == UnityEngine.InputSystem.TouchPhase.Canceled;
                if (began || !fingers.TryGetValue(id, out var f))
                {
                    if (!began) continue;   // already down when the controls started
                    AnyTap = true;
                    f = new Finger { start = p, last = p, at = Time.unscaledTime, role = sailing ? Press(p, W, H) : Role.Menu };
                    fingers[id] = f;
                    if (f.role == Role.Menu && pointerId < 0)
                    {
                        pointerId = id;
                        PointerStart = PointerPos = px;
                        PointerDragged = false;
                    }
                }
                Vector2 d = p - f.last;
                f.last = p;
                f.travel = Mathf.Max(f.travel, (p - f.start).magnitude);
                float held = Time.unscaledTime - f.at;
                // A menu opened under the finger: a held button lets go of it, the stick and the look only wait.
                if (!sailing && (f.role is Role.Fire or Role.Aim or Role.Ammo or Role.Wheel)) f.role = Role.Spent;

                switch (f.role)
                {
                    case Role.Menu:
                        if (id != pointerId) break;
                        pointerSeen = !ended && !cancelled;
                        PointerPos = px;
                        if (ended && !PointerDragged) UIKit.ResolveTap(PointerStart, px);
                        break;
                    case Role.Stick:
                        if (sailing && !ended && !cancelled) {
                            stick = Vector2.ClampMagnitude((p - StickC(H)) / StickR, 1f);
                            stick.y = -stick.y;   // the screen counts down, the stick up
                        }
                        break;
                    case Role.Look:
                        look += d;
                        if (!ended && !cancelled) looking.Add(f);
                        if (ended && held < TapTime && f.travel < TapSlop) { lastTapAt = Time.unscaledTime; lastTapPos = p; }
                        break;
                    case Role.Fire:
                        // The thumb that fires can also turn the view.
                        if (f.travel > TapSlop) AddLook(d, H);
                        break;
                    case Role.Aim:
                        // Held or not, dragging off AIM turns the view, so one thumb can aim.
                        if (f.travel > TapSlop) AddLook(d, H);
                        if (!LetGoFires || cancelled) break;
                        aimHeld = true;   // on the frame it's let go too, so the shot leaves from the aimed battery
                        if (ended) { FirePressed = true; aimUntil = Time.unscaledTime + AimLinger; }
                        break;
                    case Role.Ammo:
                        if (GameSettings.AmmoTapWheel) break;
                        if (ended && held < WheelHold) AmmoTapped = true;
                        else if (!ended && !cancelled && held >= WheelHold) { ammoHeld = true; AmmoDelta = new Vector2(d.x, -d.y); }
                        break;
                    case Role.Wheel:
                        if (cancelled) break;
                        WheelPoint = p - new Vector2(W * 0.5f, H * 0.5f);
                        WheelReleased = ended;
                        break;
                }
                if (ended || cancelled) gone.Add(id);
            }
            foreach (var id in gone)
            {
                fingers.Remove(id);
                if (id == pointerId) pointerId = -1;
            }
            if (sailing) LookOrPinch(look, H);
            else pinchSpan = -1f;
            Pinching = pinchSpan > 0f;
            PointerDown = pointerSeen;
            holding = aimHeld && !FirePressed;
            AimHeld = aimHeld || (sailing && Time.unscaledTime < aimUntil);
            AmmoHeld = ammoHeld;
            ReadStick(stick);
        }

        /// <summary>One finger on the water turns the view, two zoom it. After a pinch the finger that's left does
        /// nothing more: the two never lift at the same moment, and the view would jerk.</summary>
        void LookOrPinch(Vector2 drag, float H)
        {
            if (looking.Count >= 2)
            {
                float span = Mathf.Max(20f, (looking[0].last - looking[1].last).magnitude);
                if (pinchSpan > 0f) Pinch = pinchSpan / span;
                pinchSpan = span;
                looking[0].travel = looking[1].travel = 999f;   // not a tap, however short
                return;
            }
            if (pinchSpan > 0f)
            {
                pinchSpan = -1f;
                foreach (var f in looking) f.role = Role.Spent;
                return;
            }
            AddLook(drag, H);
        }

        static void AddLook(Vector2 d, float H) => Look += new Vector2(d.x, -d.y * TiltScale) * (TurnPerHeight / H);

        /// <summary>Sideways steers, with a dead middle. Up and down work the sails past two thirds of the way, and let
        /// go only under half, so a thumb resting near the edge doesn't step them again and again.</summary>
        static void ReadStick(Vector2 raw)
        {
            const float dead = 0.2f, full = 0.85f, press = 0.66f, release = 0.45f;
            float x = Mathf.Sign(raw.x) * Mathf.InverseLerp(dead, full, Mathf.Abs(raw.x));
            Stick = new Vector2(x, raw.y);
            bool up = raw.y > (SailUp ? release : press), down = raw.y < -(SailDown ? release : press);
            SailUpPressed = up && !SailUp;
            SailDownPressed = down && !SailDown;
            SailUp = up;
            SailDown = down;
        }

        /// <summary>A finger came down at sea: what did it land on? Buttons act at once.</summary>
        Role Press(Vector2 p, float W, float H)
        {
            const float slack = 8f;   // thumbs miss by a little
            var pause = PauseR(W);
            if (new Rect(pause.x - slack, pause.y - slack, pause.width + slack * 2f, pause.height + slack * 2f).Contains(p)) { PausePressed = true; return Role.Spent; }
            var me = Captain.Local;
            if (me == null || me.IsSunk) return Role.Look;
            // Before the stick: a long ability row reaches into the wide ring that catches a thumb near it.
            var ability = me.GetComponent<ShipAbility>();
            bool pointing = AmmoWheel.IsOpen && GameSettings.AmmoTapWheel;   // the wheel is up (TAP style)
            if (!pointing && ability && ability.TouchAt(p)) return Role.Spent;
            if ((p - StickC(H)).magnitude < StickGrab) return Role.Stick;

            // The three buttons: the nearest one within reach.
            bool hold = LetGoFires;
            float fire = hold ? float.MaxValue : (p - FireC(W, H)).magnitude - FireR;
            float aim = hold ? (p - FireC(W, H)).magnitude - FireR : (p - AimC(W, H)).magnitude - AimR, ammo = (p - AmmoC(W, H)).magnitude - AmmoR;
            if (ammo < slack && ammo <= fire && ammo <= aim)
            {
                if (GameSettings.AmmoTapWheel) AmmoTapped = true;
                return Role.Ammo;
            }
            // Then everything but the stick and AMMO points at the wheel.
            if (pointing) return Role.Wheel;
            if (fire < slack && fire <= aim) { FirePressed = true; return Role.Fire; }
            if (aim < slack && hold) return Role.Aim;   // with the mortar or swivel in hand, letting go fires that
            if (aim < slack)
            {
                // AIM is for the guns the view picks: it puts the mortar or swivel away.
                bool other = Mode != GunMode.None;
                Mode = GunMode.None;
                if (GameSettings.AimLock) AimLocked = other || !AimLocked;
                return Role.Aim;
            }

            var hud = NavalHUD.Instance;
            var gun = hud ? hud.GunAt(p) : GunMode.None;
            if (gun != GunMode.None)
            {
                Mode = Mode == gun ? GunMode.None : gun;
                AimLocked = false;
                return Role.Spent;
            }

            // Open water: the second quick tap in the same place trims the sails.
            if (Time.unscaledTime - lastTapAt < DoubleTapGap && (p - lastTapPos).magnitude < DoubleTapReach)
            {
                lastTapAt = -9f;
                TrimPressed = true;
            }
            return Role.Look;
        }

        // ---------- drawing (called by NavalHUD, over the ship card, inside UIKit.Begin) ----------

        static readonly Color Glass = new(0.07f, 0.03f, 0.03f, 0.5f);

        public static void Draw(float W, float H, ShipWeapons weapons)
        {
            if (Event.current.type != EventType.Repaint || !Sailing) return;

            // The menu: three bars.
            var pr = PauseR(W);
            UIKit.Panel(pr, null, 10f, UIKit.InkSoft);
            for (int i = 0; i < 3; i++) UIKit.Box(new Rect(pr.x + 12f, pr.y + 12f + i * 8.5f, pr.width - 24f, 3f), UIKit.Cream, 1.5f);

            var me = Captain.Local;
            if (me == null || me.IsSunk || weapons == null) return;

            // The joystick. The sails' two thresholds are marked by small chevrons.
            var c = StickC(H);
            Disc(c, StickR, Glass, UIKit.WithAlpha(UIKit.Edge, 0.75f), 2.5f);
            Chevron(c + new Vector2(0f, -StickR + 15f), true, SailUp);
            Chevron(c + new Vector2(0f, StickR - 15f), false, SailDown);
            var knob = c + new Vector2(rawKnob.x, -rawKnob.y) * (StickR - KnobR * 0.45f);
            Disc(knob, KnobR, UIKit.WithAlpha(UIKit.FaceWine, 0.95f), UIKit.WithAlpha(UIKit.Gold, 0.85f), 2.5f);
            if (Hint == Part.Stick) Pulse(c, StickR);

            // FIRE: the gun it fires now, filling up as it reloads. In HOLD mode it's AIM: yellow while held, and it says
            // to let go.
            bool hold = LetGoFires, lit = hold && holding;
            var dark = new Color(0.15f, 0.08f, 0.03f);
            var f = FireC(W, H);
            var hud = NavalHUD.Instance;
            string icon = hud ? hud.CurrentGunIcon(out float ready) : Out(out ready);
            bool loaded = icon != null && ready >= 1f;
            Disc(f, FireR, lit ? UIKit.WithAlpha(UIKit.Gold, 0.92f) : UIKit.WithAlpha(loaded ? UIKit.FaceCrimson : UIKit.Ink, 0.86f), lit ? UIKit.Cream : loaded ? UIKit.Gold : UIKit.WithAlpha(UIKit.Edge, 0.8f), 3f);
            if (icon != null && !loaded)
            {
                float h = FireR * 2f * Mathf.Clamp01(ready);
                UIKit.BeginClip(new Rect(f.x - FireR, f.y + FireR - h, FireR * 2f, h));   // the circle, filled up to here
                UIKit.Box(new Rect(f.x - FireR, f.y - FireR, FireR * 2f, FireR * 2f), new Color(1f, 0.8f, 0.3f, 0.28f), FireR);
                UIKit.EndClip();
            }
            if (hold && icon == null) Sight(f + new Vector2(0f, -7f), 20f, lit ? dark : UIKit.Cream);   // no gun that way (yet)
            else Picture(f + new Vector2(0f, -7f), icon == "swivel" ? 88f : 62f, "GunIcons", icon, loaded ? 1f : 0.6f);
            UIKit.Text(new Rect(f.x - FireR, f.y + 24f, FireR * 2f, 16f), !hold || Mode != GunMode.None ? "FIRE" : lit ? "LET GO" : "AIM", 14, lit ? dark : loaded ? UIKit.Cream : UIKit.Muted, true, TextAnchor.MiddleCenter);
            if (Hint == Part.Fire || (hold && Hint == Part.Aim)) Pulse(f, FireR);

            // AIM: lit yellow for as long as it's on.
            if (!hold)
            {
                var a = AimC(W, H);
                Disc(a, AimR, Aim ? UIKit.WithAlpha(UIKit.Gold, 0.92f) : UIKit.WithAlpha(UIKit.Ink, 0.8f), Aim ? UIKit.Cream : UIKit.WithAlpha(UIKit.Edge, 0.8f), Aim ? 3.5f : 2.5f);
                Sight(a + new Vector2(0f, -5f), 15f, Aim ? dark : UIKit.Cream);
                Label(a, AimR, AimLocked ? "LOCKED" : "AIM", Aim ? dark : UIKit.Cream);
                if (Hint == Part.Aim) Pulse(a, AimR);
            }

            // AMMO: what the gun in hand has loaded.
            var m = AmmoC(W, H);
            bool up = AmmoWheel.IsOpen;
            Disc(m, AmmoR, up ? UIKit.WithAlpha(UIKit.Gold, 0.92f) : UIKit.WithAlpha(UIKit.Ink, 0.8f), UIKit.WithAlpha(UIKit.Edge, 0.8f), 2.5f);
            var gun = weapons.GunInHand;
            var (folder, id) = ShipWeapons.AmmoIcon(gun, weapons.LoadedAmmo(gun));
            Picture(m + new Vector2(0f, -7f), 42f, folder, id, 1f);
            Label(m, AmmoR, "AMMO", up ? dark : UIKit.Cream);
        }

        /// <summary>The joystick's knob as drawn: the stick itself with the dead middle left in.</summary>
        static Vector2 rawKnob => new(Mathf.Abs(Stick.x) < 0.001f ? 0f : Mathf.Sign(Stick.x) * Mathf.Lerp(0.2f, 0.85f, Mathf.Abs(Stick.x)), Stick.y);

        static string Out(out float ready) { ready = 0f; return null; }

        static void Disc(Vector2 c, float r, Color fill, Color edge, float width)
        {
            var box = new Rect(c.x - r, c.y - r, r * 2f, r * 2f);
            UIKit.Box(box, fill, r);
            UIKit.Outline(box, edge, width, r);
        }

        static void Label(Vector2 c, float r, string text, Color col) =>
            UIKit.Text(new Rect(c.x - r, c.y + r * 0.36f, r * 2f, 16f), text, 12, col, true, TextAnchor.MiddleCenter);

        static void Picture(Vector2 c, float size, string folder, string id, float alpha)
        {
            var tex = id != null ? TrinketIcons.Load(folder, id) : null;
            if (tex == null) return;
            var old = GUI.color;
            GUI.color = new Color(alpha, alpha, alpha, 1f);
            GUI.DrawTexture(new Rect(c.x - size * 0.5f, c.y - size * 0.5f, size, size), tex, ScaleMode.ScaleToFit, true);
            GUI.color = old;
        }

        /// <summary>A gunsight: a ring with four ticks and a dot.</summary>
        internal static void Sight(Vector2 c, float r, Color col)
        {
            UIKit.Outline(new Rect(c.x - r, c.y - r, r * 2f, r * 2f), col, 2.5f, r);
            UIKit.Box(new Rect(c.x - 2.5f, c.y - 2.5f, 5f, 5f), col, 2.5f);
            UIKit.Box(new Rect(c.x - 1.25f, c.y - r - 5f, 2.5f, 9f), col);
            UIKit.Box(new Rect(c.x - 1.25f, c.y + r - 4f, 2.5f, 9f), col);
            UIKit.Box(new Rect(c.x - r - 5f, c.y - 1.25f, 9f, 2.5f), col);
            UIKit.Box(new Rect(c.x + r - 4f, c.y - 1.25f, 9f, 2.5f), col);
        }

        internal static void Chevron(Vector2 c, bool up, bool lit, float size = 9f)
        {
            var col = lit ? UIKit.Gold : UIKit.WithAlpha(UIKit.Cream, 0.55f);
            var old = GUI.matrix;
            for (int side = -1; side <= 1; side += 2)
            {
                GUI.matrix = old * Matrix4x4.TRS(new Vector3(c.x + side * size * 0.45f, c.y, 0f), Quaternion.Euler(0f, 0f, (up ? 1f : -1f) * side * 38f), Vector3.one);
                UIKit.Box(new Rect(-size * 0.62f, -1.5f, size * 1.24f, 3f), col, 1.5f);
            }
            GUI.matrix = old;
        }

        /// <summary>The tutorial's pointer: a yellow ring swelling round the control to use.</summary>
        internal static void Pulse(Vector2 c, float r)
        {
            float t = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 6f);
            float rr = r + 6f + 6f * t;
            UIKit.Outline(new Rect(c.x - rr, c.y - rr, rr * 2f, rr * 2f), UIKit.WithAlpha(UIKit.Gold, 0.55f + 0.45f * t), 4f, rr);
        }

        /// <summary>Card texts name keys and mouse buttons; on a phone they name what to touch.</summary>
        public static string Words(string text)
        {
            if (!On || string.IsNullOrEmpty(text)) return text;
            if (reworded.TryGetValue(text, out var done)) return done;   // asked every frame
            string words = text;
            foreach (var (key, touch) in Reworded) words = words.Replace(key, touch);
            return reworded[text] = words;
        }

        /// <summary>A lesson's words for the AIM button as it's set: in HOLD mode letting go of it fires.</summary>
        public static string AimWords(string text) => !LetGoFires || text == null ? text
            : text.Replace("press AIM", "hold AIM").Replace("tap FIRE", "let go of AIM").Replace("then FIRE", "then let go").Replace(": AIM,", ": hold AIM,");

        static readonly Dictionary<string, string> reworded = new();

        static readonly (string, string)[] Reworded =
        {
            ("Hold F to lock on, LMB to fire", "Tap a swivel on your ship card, then FIRE"),
            ("Hold Q to aim, LMB to fire", "Tap the mortar on your ship card, then FIRE"),
            ("Aim forward with RMB", "Look ahead and press AIM"),
            ("LMB to drop, hold R to switch", "FIRE to drop, AMMO to switch"),
            ("hold R to switch", "AMMO to switch"),
            ("Hold R", "AMMO"), ("hold R", "AMMO"),
            (" (E)", ""),
            ("press E", "tap it"), ("Press E", "Tap it"),
            ("LMB", "FIRE"), ("RMB", "AIM"),
        };
    }
}
