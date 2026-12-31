using UnityEngine;
using UnityEngine.InputSystem;

namespace Naval
{
    /// <summary>
    /// The one-use abilities: Kite Rig and Diving Bell (here), and the summons (<see cref="Summons"/>). Press E to
    /// use the one picked; Tab picks the next when you hold more than one. (F stays the swivel gun.)
    /// The ability cards (Kite Rig, Diving Bell): once a voyage, press E.
    /// a quick tap uses the ability. Each machine runs its own ship's ability with real physics, and
    /// the height travels with the ship's position, so the host can tell a ship is under water (and
    /// can't be hit) without any new message.
    /// </summary>
    public class ShipAbility : MonoBehaviour
    {
        const float FlyHeight = 20f, FlyTime = 6f,   // 6 s aloft: time to aim and fire a broadside from the sky
             DiveDepth = 26f, DiveTime = 5f;

        enum State { Ready, Flying, Falling, Diving, Rising }

        Captain captain;
        Rigidbody rb;
        ShipBuoyancy buoy;
        State state;
        float started;

        /// <summary>Ships under the sea (diving) can't be hurt; neither can a ship high in the air.</summary>
        public static bool Protected(Health h)
        {
            if (h == null) return false;
            // Measured from the sea under it, not from zero: a hull in a deep storm or rogue-wave trough
            // isn't diving, and shouldn't turn immune.
            float y = h.transform.position.y - OceanWaves.HeightAt(h.transform.position);
            // High up is the Kite Rig's flight. Every captain carries a ShipAbility, so a waterspout lifting a
            // captain made them immune to its own damage (and its throw) from 12 m up: not inside a funnel.
            return y < -5f || (y > 12f && h.GetComponent<ShipAbility>() != null && !Tornado.InFunnel(h.transform.position));
        }

        bool Has => captain && (captain.loadout.fly || captain.loadout.dive || AnySummon);
        bool AnySummon
        {
            get
            {
                for (int i = 0; i < Summons.Count; i++) if (Summons.Charges(captain.loadout, (Summon)i) > 0) return true;
                return false;
            }
        }

        // What E does: 0 Kite Rig, 1 Diving Bell, 2+ a summon (2 + its number).
        int picked;
        Summons summons;
        static readonly System.Collections.Generic.List<int> held = new();

        /// <summary>The abilities this captain holds right now, in a fixed order.</summary>
        System.Collections.Generic.List<int> Held()
        {
            held.Clear();
            if (captain == null) return held;
            if (captain.loadout.fly) held.Add(0);
            if (captain.loadout.dive) held.Add(1);
            for (int i = 0; i < Summons.Count; i++) if (Summons.Charges(captain.loadout, (Summon)i) > 0) held.Add(2 + i);
            return held;
        }

        string Label(int a) => a == 0 ? "KITE RIG" : a == 1 ? "DIVING BELL" : Summons.Of((Summon)(a - 2)).name.ToUpper();
        bool Busy => state != State.Ready;
        public string Name => captain == null ? "" : captain.loadout.fly ? "LEAP" : "DIVE";

        void Awake()
        {
            useGUILayout = true;   // for GUI.depth (OnGUI returns at once on Layout)
            captain = GetComponent<Captain>();
            summons = GetComponent<Summons>();
            rb = GetComponent<Rigidbody>();
            buoy = GetComponent<ShipBuoyancy>();
        }

        void Update()
        {
            if (captain == null || !captain.IsLocal) return;
            var rd = RunDirector.Instance;
            if (!Has || captain.IsSunk || DramaticEntry.Active) return;

            var kb = Keyboard.current;
            if (kb == null || GameUI.Blocking || !Tutorial.Allows(Tutorial.Control.Other)) return;
            var list = Held();
            if (list.Count == 0) return;
            if (!list.Contains(picked)) picked = list[0];
            if (kb.tabKey.wasPressedThisFrame) picked = list[(list.IndexOf(picked) + 1) % list.Count];
            if (kb.eKey.wasPressedThisFrame) Use(picked);
        }

        void Use(int which)
        {
            if (rd == null || rd.Phase == RunPhase.Haven) return;
            if (which >= 2)
            {
                // A summon: can be called any time, even mid-leap.
                if (summons == null) summons = GetComponent<Summons>();
                var kind = (Summon)(which - 2);
                if (summons && summons.Use(kind))
                    RunLog.PostLocal($"{Summons.Of(kind).name} used" + (Summons.Charges(captain.loadout, kind) > 0 ? $" ({Summons.Charges(captain.loadout, kind)} left)" : ": pick the card again to use it again"), new Color(0.8f, 0.8f, 0.7f));
                return;
            }
            if (Busy) return;
            if (which == 0 && !captain.loadout.fly || which == 1 && !captain.loadout.dive) return;
            started = Time.time;
            if (buoy) buoy.enabled = false;
            // One use, then the card is spent: it can turn up again as an upgrade card.
            bool fly = which == 0;
            if (fly) captain.loadout.fly = false; else captain.loadout.dive = false;
            RunLog.PostLocal((fly ? "Kite Rig" : "Diving Bell") + " used up: pick the card again to use it again", new Color(0.8f, 0.8f, 0.7f));
            if (fly)
            {
                state = State.Flying;
                Sfx.Play(Sfx.Kind.FlyLaunch, transform.position, 1f);
                FX.Splash(transform.position, 2.5f);
                RunLog.PostLocal("Up she goes!", new Color(0.55f, 0.85f, 1f));
            }
            else
            {
                state = State.Diving;
                Sfx.Play(Sfx.Kind.DiveSubmerge, transform.position, 1f);
                FX.Splash(transform.position, 2f);
                RunLog.PostLocal("Dive! Dive!", new Color(0.55f, 0.85f, 1f));
            }
        }

        RunDirector rd => RunDirector.Instance;

        void FixedUpdate()
        {
            if (rb == null || state == State.Ready) return;
            // Sunk mid-leap: no landing from a wreck, but buoyancy back on so the hull sinks like any other.
            if (captain.IsSunk) { state = State.Ready; if (buoy) buoy.enabled = true; return; }
            float t = Time.time - started;
            float sea = OceanWaves.HeightAt(rb.position);
            float y = rb.position.y;
            Vector3 v = rb.linearVelocity;
            switch (state)
            {
                case State.Flying:
                    // Climb, hang, then let go.
                    float lift = sea + FlyHeight * Mathf.Clamp01(t / 0.9f);
                    v.y = Mathf.Clamp((lift - y) * 4f, -6f, 30f);
                    rb.linearVelocity = v;
                    rb.angularVelocity *= 0.9f;
                    if (Time.frameCount % 6 == 0) FX.SplashSilent(new Vector3(rb.position.x, sea, rb.position.z) + Random.insideUnitSphere * 6f, 0.8f);
                    if (t > FlyTime) state = State.Falling;
                    break;
                case State.Falling:
                    if (y < sea + 1.5f || t > FlyTime + 5f) Land(v.y);
                    break;
                case State.Diving:
                    float depth = sea - DiveDepth * Mathf.Clamp01(t / 1.2f);
                    v.y = Mathf.Clamp((depth - y) * 3f, -25f, 10f);
                    rb.linearVelocity = v;
                    rb.angularVelocity *= 0.9f;
                    if (Time.frameCount % 5 == 0) FX.SplashSilent(new Vector3(rb.position.x, sea, rb.position.z) + Random.insideUnitSphere * 8f, 0.6f);
                    if (t > DiveTime) { state = State.Rising; if (buoy) buoy.enabled = true; }
                    break;
                case State.Rising:
                    // Its own buoyancy brings it up; help it a little so it breaks the surface with a burst.
                    if (y < sea - 4f && v.y < 14f) rb.AddForce(Vector3.up * 30f, ForceMode.Acceleration);
                    if (y > sea - 1f || t > DiveTime + 6f)
                    {
                        var at = new Vector3(rb.position.x, sea, rb.position.z);
                        FX.Splash(at, 2.5f);
                        FX.Splash(at + transform.forward * 9f, 1.8f);
                        Sfx.Play(Sfx.Kind.HeavySplash, at, 0.7f);
                        state = State.Ready;
                    }
                    break;
            }
        }

        const float LandReach = 32f;

        void Land(float vy)
        {
            state = State.Ready;
            if (buoy) buoy.enabled = true;
            var at = new Vector3(rb.position.x, OceanWaves.HeightAt(rb.position), rb.position.z);
            FX.Splash(at, 3.5f);
            FX.Splash(at + transform.forward * 10f, 2.5f);
            FX.Splash(at - transform.forward * 10f, 2.5f);
            Sfx.Play(Sfx.Kind.HeavySplash, at, 1f);
            Sfx.Play(Sfx.Kind.DeepImpact, at, 0.7f);
            ShipCamera.Shake(at, 0.5f);
            // The crash throws a ring of water: every ship close by is battered and shoved away.
            foreach (var h in Health.All)
            {
                if (h == null || h.IsDead || h == captain.Health || h.team == captain.Health.team) continue;
                Vector3 d = h.transform.position - at; d.y = 0f;
                if (d.magnitude > 120f) continue;
                // Measured to their hull, and fading to nothing at the edge of the ring of water
                // (it used to hit for 80 or more anything within 55 m of our centre).
                float dist = Ballistics.HullDistance(h, at);
                if (dist > LandReach) continue;
                float k = 1f - dist / LandReach;
                h.TakeDamage(300f * k, h.transform.position, captain.Health, "kite rig landing");
                var orb = h.GetComponent<Rigidbody>();
                Vector3 dv = (d.sqrMagnitude > 0.01f ? d.normalized : transform.right) * (10f + 14f * k) + Vector3.up * 2f;
                if (orb && !orb.isKinematic && Net.IsAuthority) orb.AddForce(dv, ForceMode.VelocityChange);
                else if (Net.Online && !Net.IsAuthority) NetSession.ClientShove(h, dv);   // the host owns enemy ships
            }
        }

        // ---------- the phone's queue: by the ship card, tap one to use it ----------

        public const float ChipH = 50f;
        /// <summary>Top of the phone's ability row, along the bottom of the screen.</summary>
        public static float RowY(float H) => H - UIKit.SafeB - 6f - ChipH;
        /// <summary>The local captain holds an ability, so the queue is on screen.</summary>
        public static bool QueueShown => Time.frameCount - queueFrame <= 2;
        static int queueFrame = -9;
        readonly System.Collections.Generic.List<(Rect r, int which)> chips = new();

        /// <summary>A finger came down at <paramref name="p"/> (sea HUD units): use the ability there.</summary>
        public bool TouchAt(Vector2 p)
        {
            if (!QueueShown || captain == null || captain.IsSunk || DramaticEntry.Active) return false;
            foreach (var (r, which) in chips)
            {
                if (!r.Contains(p)) continue;
                if (Tutorial.Allows(Tutorial.Control.Other)) { picked = which; Use(which); }
                return true;
            }
            return false;
        }

        /// <summary>One chip per ability, its picture and name: a column beside the ship card (a second one when it's
        /// full), or a row under it (Settings > Controls). A long row drops the names.</summary>
        void DrawQueue(Vector2 size, System.Collections.Generic.List<int> list)
        {
            if (Event.current.type != EventType.Repaint) return;
            queueFrame = Time.frameCount;
            chips.Clear();
            var card = NavalHUD.ShipCardRect(size.x, size.y);
            const float gap = 6f;
            bool under = GameSettings.AbilitiesUnder;
            int n = list.Count, perColumn = Mathf.Max(1, Mathf.FloorToInt((card.height + gap) / (ChipH + gap)));
            float left0 = TouchControls.StickReach, right0 = size.x - TouchControls.ButtonsReach;   // between the joystick and AIM
            bool names = !under || n * (150f + gap) <= right0 - left0;
            float cw = names ? 150f : ChipH + 6f;
            float x0 = size.x * 0.5f - (n * (cw + gap) - gap) * 0.5f;
            x0 = Mathf.Clamp(x0, left0, Mathf.Max(left0, right0 - (n * (cw + gap) - gap)));
            for (int i = 0; i < n; i++)
            {
                int a = list[i];
                var r = under ? new Rect(x0 + i * (cw + gap), RowY(size.y), cw, ChipH)
                    : new Rect(card.xMax + 8f + (i / perColumn) * (cw + gap), card.y + (i % perColumn) * (ChipH + gap), cw, ChipH);
                chips.Add((r, a));
                bool busy = a < 2 && state != State.Ready;
                int left = a >= 2 ? Summons.Charges(captain.loadout, (Summon)(a - 2)) : 1;
                UIKit.Panel(r, UIKit.WithAlpha(UIKit.Gold, busy ? 0.25f : 0.8f), 10f, UIKit.WithAlpha(UIKit.CrimsonDeep, busy ? 0.5f : 0.9f));
                var tex = TrinketIcons.Load("CardIcons", a == 0 ? "fly" : a == 1 ? "dive" : StatsPanel.SummonIcon(a - 2));
                const float isz = 36f;
                if (tex != null) GUI.DrawTexture(new Rect(r.x + 6f, r.center.y - isz * 0.5f, isz, isz), tex, ScaleMode.ScaleToFit, true);
                if (names)
                {
                    float tw = r.width - isz - 16f;
                    string label = Label(a);
                    int fs = UIKit.FitSize(label, 12, tw, r.height - 6f, true, 11);
                    UIKit.Text(new Rect(r.x + isz + 11f, r.y, tw, r.height), label, fs, busy ? UIKit.Muted : UIKit.Cream, true, TextAnchor.MiddleLeft, true);
                }
                if (left > 1)
                {
                    // On the picture's corner, clear of the name.
                    var b = new Rect(r.x + 26f, r.yMax - 19f, 22f, 16f);
                    UIKit.Box(b, UIKit.InkDeep, 5f);
                    UIKit.Text(b, $"×{left}", 12, UIKit.Gold, true, TextAnchor.MiddleCenter);
                }
            }
        }

        void OnGUI()
        {
            // Draw order between scripts (a lower depth draws on top and sees clicks first). Unity only sorts by it
            // when the script takes the Layout pass, so every HUD script takes it and returns at once: no GUILayout here.
            GUI.depth = 1;   // with the ship card: under the level-up cards and every panel
            if (Event.current.type == EventType.Layout) return;
            if (captain == null || !captain.IsLocal || !Has) return;
            var rdd = rd;
            if (rdd == null || rdd.Phase == RunPhase.Haven) return;
            var size = UIKit.Begin();
            var list = Held();
            if (list.Count == 0) return;
            if (!list.Contains(picked)) picked = list[0];
            if (TouchControls.On)
            {
                // Stays put behind the cards screen, which draws the ship card away: so does this.
                var up = UpgradeDirector.Instance;
                if (up == null || !up.Choosing) DrawQueue(size, list);
                return;
            }
            // The bar along the bottom: the picked ability in crimson ("E"), the others dark; Tab to switch.
            string hint = list.Count > 1 ? "TAB" : "";
            float total = 0f;
            const float gap = 8f;
            var widths = new float[list.Count];
            for (int i = 0; i < list.Count; i++)
            {
                int a = list[i];
                int n = a >= 2 ? Summons.Charges(captain.loadout, (Summon)(a - 2)) : 1;
                string text = (a == picked ? "E  " : "") + Label(a) + (n > 1 ? $" ×{n}" : "");
                widths[i] = UIKit.TextWidth(text, 12, true) + 30f;
                total += widths[i] + gap;
            }
            if (hint.Length > 0) total += UIKit.TextWidth(hint, 11, true) + 30f;
            float x = size.x * 0.5f - total * 0.5f;
            float y = size.y - 38f;
            for (int i = 0; i < list.Count; i++)
            {
                int a = list[i];
                int n = a >= 2 ? Summons.Charges(captain.loadout, (Summon)(a - 2)) : 1;
                bool on = a == picked;
                bool busy = a < 2 && state != State.Ready;
                string text = (on ? "E  " : "") + Label(a) + (n > 1 ? $" ×{n}" : "");
                UIKit.Pill(x, y, text, on ? UIKit.WithAlpha(UIKit.Crimson, busy ? 0.45f : 0.92f) : UIKit.WithAlpha(UIKit.InkSoft, 0.85f), on ? UIKit.Cream : UIKit.Muted, 12);
                x += widths[i] + gap;
            }
            if (hint.Length > 0) UIKit.Pill(x, y + 1f, hint, new Color(0f, 0f, 0f, 0.5f), UIKit.Muted, 11);
        }
    }
}
