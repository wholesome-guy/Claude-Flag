using System;
using UnityEngine;

namespace Naval
{
    /// <summary>
    /// A single short guided run, started from the haven's Tutorial button. It sets sail straight away
    /// on a shortened voyage (one convoy, then the haven opens, no roaming packs) and walks the player
    /// through the controls and the run's rules one step at a time. Single-player only.
    /// </summary>
    public class Tutorial : MonoBehaviour
    {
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
            run.maxPursuers = 2;
            run.pursuitDelay = 25f;
            run.forcedEncounter = (int)Encounter.Convoy;
            // The tutorial teaches every gun, so the starting sloop gets a swivel and a mortar fitted
            // (SetSail rebuilds the ship from the loadout).
            foreach (var c in Captain.All)
                if (c.IsLocal) { c.loadout.swivels = true; c.loadout.mortar = true; }
            run.gameObject.AddComponent<Tutorial>();
            run.SetSail();
        }

        /// <summary>Leave the tutorial: back to the haven.</summary>
        public static void Quit()
        {
            Active = false;
            RunDirector.Instance?.LocalRestart();
        }

        class Step
        {
            public string title, body, keys;
            /// <summary>Seconds the action must be held (for a progress bar), or 0 for a one-off.</summary>
            public float hold;
            public Func<bool> doing;
            /// <summary>Skip this step when it can't be done (e.g. the gun isn't fitted).</summary>
            public Func<bool> skip;
        }

        Step[] steps;
        int index;
        float held, stepStart, doneAt = -1f;
        bool firedSinceStep;
        Captain me;
        ShipWeapons guns;
        SailingSkill skill;
        bool swivelSeen, mortarSeen;

        // One-off tips that pop up when something first happens.
        string tip;
        float tipUntil;
        bool tipCards, tipCargo, tipHaven, tipPursuit, tipSunk;

        bool HasSwivel => me != null && me.Builder != null && me.Builder.Swivels.Count > 0;
        bool HasMortar => me != null && me.Builder != null && me.Builder.Mortar != null;

        void OnEnable() => FX.Fired += OnFired;
        void OnDisable() => FX.Fired -= OnFired;

        void OnFired(Vector3 pos, Vector3 dir)
        {
            if (me != null && (pos - me.transform.position).sqrMagnitude < 45f * 45f) firedSinceStep = true;
        }

        void Start()
        {
            var run = RunDirector.Instance;
            steps = new[]
            {
                new Step { title = "Raise the sails", keys = "W",
                    body = "Tap W for half sail, again for full. S lowers them. Hold W to go straight to full.",
                    doing = () => me.Ship.sailLevel >= me.Ship.MaxSailLevel },
                new Step { title = "Steer", keys = "A D", hold = 1.5f,
                    body = "A and D turn the wheel. The ship turns slowly, so start your turns early.",
                    doing = () => Mathf.Abs(me.Ship.Rudder) > 0.4f },
                new Step { title = "Aim a broadside", keys = "RMB", hold = 0.8f,
                    body = "Move the mouse to look. Look to either side and hold the right mouse button: that side's guns aim. " +
                           "Move the mouse up to shoot further. Looking ahead aims the bow chasers.",
                    doing = () => guns != null && guns.Aiming },
                new Step { title = "Fire", keys = "LMB",
                    body = "While aiming, click the left mouse button to fire. Guns take a few seconds to reload.",
                    doing = () => firedSinceStep },
                new Step { title = "Swivel gun and mortar", keys = "F  Q",
                    body = "Hold F to aim the swivel gun (quick, close range). Hold Q to aim the mortar (slow, lobs over anything). " +
                           "Click to fire either one. Try both.",
                    doing = () => (swivelSeen || !HasSwivel) && (mortarSeen || !HasMortar),
                    skip = () => !HasSwivel && !HasMortar },
                new Step { title = "Trim in the gusts", keys = "Space",
                    body = "Watch the sail meter at the bottom. When a gust fills the sails, tap Space at its peak for a burst of speed. " +
                           "Good trims also earn XP.",
                    doing = () => skill != null && skill.LastTrimTime > stepStart },
                new Step { title = "Raid the convoy",
                    body = "Follow the marker to the merchant convoy and sink its ships. Sunk ships drop cargo crates: sail over them to load up. " +
                           "Every target you beat is worth a trinket.",
                    doing = () => run.MissionsCompleted >= 1 },
                new Step { title = "Escape into the haven",
                    body = "A haven has opened. It stays shut while ships are hunting you, so sink the pursuers, then sail into the green ring. " +
                           "Escaping keeps your trinkets; cargo you bring home finds more. If every ship sinks, half are lost.",
                    doing = () => run.Phase == RunPhase.Won },
            };
            stepStart = Time.time;
        }

        void Update()
        {
            var run = RunDirector.Instance;
            if (run == null || steps == null) return;
            if (me == null)
            {
                me = Captain.Local;
                if (me == null) return;
                guns = me.GetComponent<ShipWeapons>();
                skill = me.GetComponent<SailingSkill>();
            }
            if (guns != null)
            {
                if (guns.SwivelAiming) swivelSeen = true;
                if (guns.MortarAiming) mortarSeen = true;
            }

            if (index < steps.Length && doneAt < 0f)
            {
                var s = steps[index];
                if (s.skip != null && s.skip()) { index++; held = 0f; stepStart = Time.time; firedSinceStep = false; return; }
                if (!me.IsSunk && s.doing())
                {
                    held += Time.deltaTime;
                    if (held >= s.hold) { doneAt = Time.time; Sfx.Play(Sfx.Kind.Sparkle, me.transform.position, 0.6f); }
                }
                else if (s.hold > 0f) held = Mathf.Max(0f, held - Time.deltaTime * 0.5f);
            }
            // Show "done" briefly, then move on.
            if (doneAt > 0f && Time.time - doneAt > 1.1f)
            {
                index++;
                held = 0f;
                doneAt = -1f;
                stepStart = Time.time;
                firedSinceStep = false;
            }

            // Tips for things that happen in their own time.
            var up = UpgradeDirector.Instance;
            if (!tipCards && up != null && up.Choosing) { tipCards = true; Tip("Level up! Pick an upgrade card with 1, 2 or 3 (or click one). Levels come from sinking ships and sailing well."); }
            if (!tipCargo && me.Cargo > 0) { tipCargo = true; Tip("Cargo loaded. The more you bring into the haven, the more trinkets you find."); }
            if (!tipPursuit && run.PursuersLeft > 0) { tipPursuit = true; Tip($"The {run.PursuerName} are after you. The haven stays shut until they're sunk."); }
            if (!tipHaven && run.HavenOpen) { tipHaven = true; Tip("The green marker shows the haven."); }
            if (!tipSunk && me.IsSunk) { tipSunk = true; Tip("Your ship sank. In a crew, the others carry on; alone, the run ends when your ship goes down."); }
        }

        void Tip(string text)
        {
            tip = text;
            tipUntil = Time.time + 9f;
        }

        void OnGUI()
        {
            if (steps == null) return;
            var run = RunDirector.Instance;
            if (run == null || run.Phase == RunPhase.Won || run.Phase == RunPhase.Lost) return;
            var size = UIKit.Begin();
            float H = size.y;

            bool finished = index >= steps.Length;
            var s = finished ? null : steps[index];
            float w = 380f;
            float bodyH = s != null ? UIKit.TextHeight(s.body, 13, w - 36f) : 0f;
            float h = 104f + bodyH + (s != null && s.hold > 0f ? 14f : 0f);
            var r = new Rect(16f, Mathf.Max(110f, H * 0.34f), w, h);
            UIKit.Panel(r, UIKit.WithAlpha(UIKit.Gold, 0.7f), 12f);

            UIKit.Text(new Rect(r.x + 18, r.y + 12, 200, 14), $"TUTORIAL  ·  {Mathf.Min(index + 1, steps.Length)} / {steps.Length}", 10, UIKit.Gold, true);
            UIKit.Pips(new Rect(r.xMax - 18 - steps.Length * 12, r.y + 15, steps.Length * 12, 6), index, steps.Length, UIKit.Gold);
            if (s != null)
            {
                bool done = doneAt > 0f;
                float tx = r.x + 18;
                if (!string.IsNullOrEmpty(s.keys))
                {
                    float kw = UIKit.TextWidth(s.keys, 11, true) + 14f;
                    UIKit.Key(new Rect(tx, r.y + 34, kw, 22), s.keys, !done);
                    tx += kw + 10f;
                }
                UIKit.Text(new Rect(tx, r.y + 32, r.xMax - tx - 18, 26), done ? s.title + "  -  done!" : s.title, 18, done ? UIKit.Green : UIKit.Cream, true);
                UIKit.Text(new Rect(r.x + 18, r.y + 64, w - 36, bodyH), s.body, 13, UIKit.Muted, false, TextAnchor.UpperLeft, true);
                if (s.hold > 0f)
                    UIKit.Bar(new Rect(r.x + 18, r.y + 70 + bodyH, w - 36, 6), done ? 1f : held / s.hold, UIKit.Gold);
            }

            // Leaving: Esc frees the mouse first.
            var quit = new Rect(r.xMax - 132, r.yMax - 30, 114, 22);
            UIKit.Text(new Rect(r.x + 18, r.yMax - 30, 200, 22), "Esc frees the mouse", 10, UIKit.Muted);
            if (UIKit.Button(quit, "END TUTORIAL", false, 10)) Quit();

            if (!string.IsNullOrEmpty(tip) && Time.time < tipUntil)
            {
                float th = UIKit.TextHeight(tip, 13, w - 36f) + 22f;
                var tr = new Rect(r.x, r.yMax + 10f, w, th);
                UIKit.Panel(tr, UIKit.WithAlpha(UIKit.Sea, 0.6f), 10f);
                UIKit.Text(new Rect(tr.x + 18, tr.y + 11, w - 36, th - 22), tip, 13, UIKit.Cream, false, TextAnchor.UpperLeft, true);
            }
        }
    }
}
