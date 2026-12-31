using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Naval
{
    /// <summary>
    /// The roguelike run's UI: objective card and markers, captain (level/XP) and cargo cards, message feed,
    /// sail-trim meter, upgrade card pick, the haven (trinkets) screen and the results screen.
    /// </summary>
    public partial class RunHUD : MonoBehaviour
    {
        // No script here uses GUILayout: skip IMGUI's extra Layout pass every frame.
        void Awake() => useGUILayout = true;

        Camera cam;
        Captain me;
        SailingSkill skill;
        readonly XpGauge gauge = new();

        void Start()
        {
            cam = GetComponent<Camera>() ? GetComponent<Camera>() : Camera.main;
            gauge.Burst = OnGaugeBurst;
        }

        /// <summary>The XP gauge blew: now the level-up lands (the pop over the captain, fanfare, glints).</summary>
        void OnGaugeBurst(int level)
        {
            if (me == null) return;
            xpPops.Add(new XpPop { text = $"LEVEL {level}!", color = UIKit.Green, born = Time.unscaledTime, big = true });
            Sfx.Play(Sfx.Kind.Fanfare, me.transform.position, 1f);
            me.PlayLevelUpFx();
        }

        void FindMe()
        {
            if (me != null) return;
            foreach (var c in Captain.All)
                if (c.GetComponent<PlayerShipInput>()) { me = c; skill = c.GetComponent<SailingSkill>(); return; }
        }

        void Update()
        {
            EscBack();
            if (me == null) return;
            var run = RunDirector.Instance;
            bool atSea = run != null && run.Phase != RunPhase.Haven;
            // At sea the gauge plays our level-up burst when it blows, a beat after the level is earned.
            me.HudLevelFx = atSea;
            TrackXP();
            if (atSea) gauge.Update(me); else gauge.Reset();
            UpdateSpectate();
        }

        /// <summary>
        /// Esc on the title screen and in the haven steps back one level (at sea the pause menu has Esc):
        /// the playground panel, then a text box's focus, then Settings, then a haven tab back to Equipment,
        /// then the haven back to the title screen (alone; a crew has no title screen).
        /// </summary>
        void EscBack()
        {
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb == null || !kb.escapeKey.wasPressedThisFrame) return;
            var run = RunDirector.Instance;
            if (run == null || run.Phase != RunPhase.Haven) return;
            if (DebugPanel.IsOpen) { DebugPanel.Close(); return; }
            if (Typing) { GUIUtility.keyboardControl = 0; typingUntil = -1f; return; }
            if (!titlePassed && !Net.Online) { titleSettings = false; return; }
            if (havenSettings) { havenSettings = false; return; }
            if (havenTab != HavenTab.Equipment) { havenTab = HavenTab.Equipment; havenRow = 0; return; }
            if (!Net.Online) titlePassed = false;
        }

        // ---------- XP and level pop-ups ----------

        class XpPop { public string text; public Color color; public float born, value; public bool big; public float drift; }
        readonly List<XpPop> xpPops = new();
        float seenXP = -1f, seenToNext;
        int seenLevel = -1;

        /// <summary>Like damage numbers, but for the captain: "+25 XP" over the helm, and a big LEVEL UP.</summary>
        void TrackXP()
        {
            var run = RunDirector.Instance;
            if (run == null || run.Phase == RunPhase.Haven) { seenXP = -1f; return; }
            if (seenXP < 0f) { seenXP = me.XP; seenLevel = me.Level; seenToNext = me.XPToNext; return; }
            float gained = 0f;
            if (me.Level > seenLevel)
            {
                // The LEVEL pop and fanfare wait for the gauge to blow (OnGaugeBurst).
                gained = (seenToNext - seenXP) + me.XP;
            }
            else if (me.XP > seenXP + 0.01f) gained = me.XP - seenXP;
            if (gained >= 0.5f)
            {
                // Quick gains (a broadside of kills) add up into one number.
                var last = xpPops.FindLast(p => !p.big);
                if (last != null && Time.unscaledTime - last.born < 0.8f) { last.value += gained; last.born = Time.unscaledTime - 0.1f; }
                else xpPops.Add(new XpPop { value = gained, color = UIKit.Gold, born = Time.unscaledTime, drift = Random.Range(-30f, 30f) });
                // And it flies from the captain into the gauge as sparks.
                Vector2? from = null;
                if (cam != null && !me.IsSunk)
                {
                    var sp = UIKit.WorldToUI(cam, CaptainHead());
                    if (sp.z > 0f) from = new Vector2(sp.x, sp.y - 24f);
                }
                gauge.Gain(gained, from);
            }
            seenXP = me.XP; seenLevel = me.Level; seenToNext = me.XPToNext;
        }

        Vector3 CaptainHead() => (me.Builder && me.Builder.Captain ? me.Builder.Captain.position : me.transform.position + Vector3.up * 6f) + Vector3.up * 3f;

        void DrawXpPops()
        {
            if (cam == null || me == null || xpPops.Count == 0) return;
            var sp = UIKit.WorldToUI(cam, CaptainHead());
            for (int i = xpPops.Count - 1; i >= 0; i--)
            {
                var p = xpPops[i];
                float life = p.big ? 2.6f : 1.4f;
                float age = Time.unscaledTime - p.born;
                if (age > life) { xpPops.RemoveAt(i); continue; }
                if (sp.z <= 0f) continue;
                float t = age / life;
                float a = t < 0.72f ? 1f : 1f - (t - 0.72f) / 0.28f;
                // Punch in past full size, then a springy settle.
                float punch = age < 0.08f ? Mathf.Lerp(0.2f, 1.55f, age / 0.08f) : 1f + 0.55f * Mathf.Exp(-(age - 0.08f) * 9f) * Mathf.Cos((age - 0.08f) * 30f);
                if (p.big)
                {
                    Vector2 c = new Vector2(sp.x, sp.y - 70f - 22f * t);
                    float size = 50f * punch;
                    // A burst of rays turning slowly behind the words.
                    float rays = Mathf.Clamp01(age * 4f) * a;
                    var m = GUI.matrix;
                    for (int k = 0; k < 12; k++)
                    {
                        // About the true centre at any UI scale (RotateAroundPivot ignores the scale).
                        GUI.matrix = m * Matrix4x4.TRS(c, Quaternion.Euler(0f, 0f, k * 30f + Time.unscaledTime * 25f), Vector3.one) * Matrix4x4.Translate(-c);
                        float len = 90f + 22f * Mathf.Sin(Time.unscaledTime * 6f + k);
                        UIKit.Box(new Rect(c.x - 3f, c.y - len, 6f, len - 24f), new Color(0.95f, 0.85f, 0.6f, 0.18f * rays), 3f);
                    }
                    GUI.matrix = m;
                    float wob = Mathf.Sin(age * 9f) * 4f * Mathf.Clamp01(1.5f - age);
                    UIKit.Juicy(c, p.text, size, new Color(0.7f, 0.86f, 0.62f), a, wob);
                    UIKit.Juicy(c + new Vector2(0f, size * 0.75f), "UPGRADE READY", 20f * Mathf.Min(punch, 1.15f), UIKit.Cream, a, -wob * 0.5f);
                }
                else
                {
                    float up = 80f * age - 30f * age * age;
                    Vector2 c = new Vector2(sp.x + p.drift * age, sp.y - 24f - up);
                    float size = Mathf.Clamp(24f + Mathf.Sqrt(p.value) * 1.6f, 26f, 44f) * punch * (t > 0.72f ? Mathf.Lerp(1f, 0.65f, (t - 0.72f) / 0.28f) : 1f);
                    UIKit.Juicy(c, $"+{Num.Show(p.value)} XP", size, new Color(0.62f, 0.8f, 0.86f), a, p.drift * 0.12f * Mathf.Clamp01(age * 4f));
                }
            }
        }

        // ---------- spectating ----------

        float sunkSeenAt = -1f;
        ShipCamera shipCam;

        /// <summary>Crewmates still out at sea, to watch once we've sunk or escaped.</summary>
        static List<Captain> Watchable(Captain me)
        {
            var list = new List<Captain>();
            foreach (var c in Captain.All)
                if (c != null && c != me && !c.IsSunk && !c.Escaped) list.Add(c);
            return list;
        }

        void UpdateSpectate()
        {
            if (shipCam == null && cam != null) shipCam = cam.GetComponent<ShipCamera>();
            if (shipCam == null) return;
            var run = RunDirector.Instance;
            bool atSea = run != null && (run.Phase == RunPhase.Outbound || run.Phase == RunPhase.Raid);
            if (me.IsSunk) { if (sunkSeenAt < 0f) sunkSeenAt = Time.unscaledTime; }
            else sunkSeenAt = -1f;
            // A few seconds to watch your own ship go down first.
            bool out_ = me.Escaped || (me.IsSunk && Time.unscaledTime - sunkSeenAt > 3f);
            if (!atSea || !out_) { shipCam.spectating = null; return; }

            var list = Watchable(me);
            if (list.Count == 0) { shipCam.spectating = null; return; }
            int i = list.IndexOf(shipCam.spectating);
            if (i < 0) i = 0;
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb != null && !GameUI.Blocking)
            {
                if (kb.dKey.wasPressedThisFrame || kb.rightArrowKey.wasPressedThisFrame) i++;
                if (kb.aKey.wasPressedThisFrame || kb.leftArrowKey.wasPressedThisFrame) i--;
            }
            shipCam.spectating = list[(i % list.Count + list.Count) % list.Count];
        }

        void DrawSpectate(float W, float H)
        {
            var who = shipCam != null ? shipCam.spectating : null;
            if (who == null) return;
            int count = Watchable(me).Count;
            string name = string.IsNullOrEmpty(who.displayName) ? "a crewmate" : who.displayName.ToUpperInvariant();
            float w = 420f;
            var r = new Rect(W * 0.5f - w * 0.5f, H - 132f, w, 74f);
            UIKit.Panel(r, UIKit.WithAlpha(UIKit.Gold, 0.6f), 14f, UIKit.WithAlpha(UIKit.Ink, 0.85f));
            UIKit.Text(new Rect(r.x, r.y + 8, w, 14), me.Escaped ? "ESCAPED  ·  SPECTATING" : "SUNK  ·  SPECTATING", 11, UIKit.Muted, true, TextAnchor.MiddleCenter);
            UIKit.Text(new Rect(r.x, r.y + 22, w, 28), name, 22, UIKit.Cream, true, TextAnchor.MiddleCenter);
            if (count > 1)
            {
                UIKit.Key(new Rect(r.x + 16, r.y + 24, 26, 26), "A", true);
                UIKit.Key(new Rect(r.xMax - 42, r.y + 24, 26, 26), "D", true);
            }
            UIKit.Text(new Rect(r.x, r.y + 52, w, 14), count > 1 ? "A / D to switch  ·  Esc for the menu" : "Esc for the menu", 10, UIKit.Muted, false, TextAnchor.MiddleCenter);
        }

        static readonly string[] Taunts =
        {
            "is reading every card twice",
            "is still counting on their fingers",
            "has gone to fetch a map",
            "is asking the parrot for advice",
            "fell asleep at the helm",
            "is taking their sweet time",
        };

        /// <summary>
        /// For players who've picked (or had nothing to pick) while the sea is slow: who the crew is still
        /// waiting for, with a jab at them. Something to shout about on voice.
        /// </summary>
        void DrawWaitingFor(UpgradeDirector up, float W, float H)
        {
            if (!Net.Online || up.WaitingFor.Count == 0) return;
            string mine = me != null ? me.displayName : null;
            var names = new List<string>();
            foreach (var n in up.WaitingFor) if (n != mine) names.Add(n);
            if (names.Count == 0) return;

            string who = names.Count == 1 ? names[0] : string.Join(", ", names.GetRange(0, names.Count - 1)) + " and " + names[names.Count - 1];
            int pick = Mathf.Abs(who.GetHashCode() + Mathf.FloorToInt(Time.unscaledTime / 4f)) % Taunts.Length;
            string jab = names.Count == 1 ? $"{names[0]} {Taunts[pick]}" : "the crew is waiting on them";

            float w = Mathf.Min(Mathf.Max(UIKit.TextWidth(who.ToUpperInvariant(), 20, true), UIKit.TextWidth(jab, 13)) + 60f, W - 2f * StatsPanel.Width);
            who = UIKit.Fit(who.ToUpperInvariant(), 20, w - 40f, true);
            jab = UIKit.Fit(jab, 13, w - 40f);
            // Stacks under the cinematic caption and hazard warnings instead of on them.
            var r = new Rect(W * 0.5f - w * 0.5f, UIKit.Banner(UIKit.Lane.Waiting, H * 0.24f, 84f), w, 84f);
            // The plain box, not the riveted copper frame (playtest 11: the bolts crowded the taunt).
            UIKit.PlainPanel(r, UIKit.WithAlpha(UIKit.Gold, 0.6f), 12f, UIKit.WithAlpha(UIKit.Ink, 0.88f));
            UIKit.Text(new Rect(r.x, r.y + 10, w, 14), "SLOW SEAS  ·  STILL CHOOSING", 11, UIKit.Muted, true, TextAnchor.MiddleCenter);
            UIKit.Text(new Rect(r.x, r.y + 26, w, 28), who.ToUpperInvariant(), 20, UIKit.Gold, true, TextAnchor.MiddleCenter);
            UIKit.Text(new Rect(r.x, r.y + 56, w, 18), jab, 13, UIKit.Cream, false, TextAnchor.MiddleCenter);
        }

        /// <summary>A note carried back to the harbour (the host ended the game).</summary>
        static void DrawNotice(float W)
        {
            float age = Time.unscaledTime - NetSession.NoticeAt;
            if (string.IsNullOrEmpty(NetSession.Notice) || age < 0f || age > 8f) return;
            float a = Mathf.Clamp01((8f - age) * 2f);
            string t = NetSession.Notice.ToUpperInvariant();
            float w = UIKit.TextWidth(t, 14, true) + 40f;
            var r = new Rect(W * 0.5f - w * 0.5f, 20f, w, 38f);
            UIKit.Box(r, UIKit.WithAlpha(UIKit.CrimsonDeep, 0.92f * a), 12f);
            UIKit.Outline(r, UIKit.WithAlpha(UIKit.Red, a), 1.5f, 12f);
            UIKit.Text(r, t, 14, UIKit.WithAlpha(UIKit.Cream, a), true, TextAnchor.MiddleCenter);
        }

        void OnGUI()
        {
            // Draw order between scripts (a lower depth draws on top and sees clicks first). Unity only sorts by it
            // when the script takes the Layout pass, so every HUD script takes it and returns at once: no GUILayout here.
            GUI.depth = 0;   // the main HUD layer
            if (Event.current.type == EventType.Layout) return;
            var run = RunDirector.Instance;
            if (run == null) return;
            FindMe();
            // A phone draws the full-screen menus a little smaller than the sea HUD.
            var size = UIKit.Begin(run.Phase == RunPhase.Haven || run.Phase == RunPhase.Won || run.Phase == RunPhase.Lost);
            float W = size.x, H = size.y;

            if (run.Phase == RunPhase.Haven)
            {
                if (!titlePassed && !Net.Online) { DrawTitle(run, W, H); DrawNotice(W); return; }
                // Settings sit over the haven and are modal. IMGUI gives input to whatever is drawn first,
                // so for input events the overlay goes first and eats the rest; it's still painted on top.
                bool modal = havenSettings && Event.current.type != EventType.Repaint;
                if (modal)
                {
                    if (GameSettings.Overlay(size)) havenSettings = false;
                    UIKit.SwallowPointer();
                }
                DrawHaven(run, W, H);
                DrawVoice(W, H);
                if (havenSettings && !modal && GameSettings.Overlay(size)) havenSettings = false;
                DrawNotice(W);
                return;
            }
            // Out of the haven there are no text boxes (but the Esc menu's Settings has the username): drop any
            // keyboard focus they left behind.
            if (!PauseMenu.Open && GUIUtility.keyboardControl != 0) GUIUtility.keyboardControl = 0;
            if (run.Phase == RunPhase.Won || run.Phase == RunPhase.Lost)
            {
                if (resultsAt < 0f) { resultsAt = Time.unscaledTime; breaksSounded = 0; revealSig = -1; }
                // A crewmate's results arrive a moment after the phase: start (again) once they're here.
                int sig = run.TrinketsFound.Count * 1000 + run.TrinketsBroken.Count * 10 + (run.Phase == RunPhase.Won && run.Haul != null ? 1 : 0);
                if (sig != revealSig) { revealSig = sig; reveal.Begin(run.Phase == RunPhase.Won ? run.Haul : null, run.TrinketsFound, run.TrinketsBroken); }
                DrawResults(run, size);
                // The "made the leaderboard" banner comes last, so it pops in front of the results window, the crate
                // and the trinkets (drawn from here: ordering between two scripts' OnGUI isn't reliable).
                Leaderboard.DrawNotice(size);
                return;
            }
            resultsAt = -1f;
            if (revealSig != -2) { reveal.Stop(); revealSig = -2; }

            DrawObjective(run, W);
            // HitCam draws its caption at a fixed spot (16% down, about 104 tall) while a shot runs: claim that band
            // so hazard warnings and the "still choosing" panel stack under it instead of behind it.
            if (HitCam.Active) UIKit.Banner(UIKit.Lane.Cinematic, H * 0.16f, 104f);
            DrawMarkers(run, W, H);
            DrawCrewTags();
            if (me != null)
            {
                DrawCaptain(W, H);
                DrawCrewList(NavalHUD.UnderTopRow + 22f);
                DrawCargo(run, W);
                if (!me.IsSunk) DrawTrim(W, H);
            }
            DrawFeed(W);
            DrawVoice(W, H);
            DrawWarBanners(run, W, H);
            DrawXpPops();
            if (me != null) gauge.DrawOverlay();
            if (me != null) DrawSpectate(W, H);
            // Over everything on the HUD (the target marker used to cover it), under the cards and the Esc menu.
            if (!GameUI.Blocking) AmmoWheel.Draw(W, H);

            var up = UpgradeDirector.Instance;
            if (TouchControls.On) size = UIKit.Begin(true);   // the cards are a menu
            if (up != null && up.Choosing) DrawCards(up, size);
            if (up != null) DrawPickedCard(up, size);
            if (TouchControls.On) UIKit.Begin();
            if (up != null && !up.Choosing) DrawWaitingFor(up, W, H);
        }

        // ---------- in-run ----------

        // ---------- the Great War ----------
        int warSeenMission = -1;
        bool warWonSeen;
        float warBannerAt = -99f, victoryAt = -99f;

        /// <summary>The Great War's two big moments, on every machine: the war is marked (a war horn and a crimson
        /// banner), and the war is won (fanfare, a gold banner and the choice: the haven, or endless war).</summary>
        void DrawWarBanners(RunDirector run, float W, float H)
        {
            float now = Time.unscaledTime;
            var ear = Camera.main ? Camera.main.transform.position : Vector3.zero;
            // Level-up cards come first (the war's XP often opens them): the banners wait, then play in the clear.
            var up = UpgradeDirector.Instance;
            if (up && up.Choosing)
            {
                if (now - warBannerAt < 5.5f) warBannerAt = Mathf.Min(now, warBannerAt + Time.unscaledDeltaTime);
                if (now - victoryAt < 7.5f) victoryAt = Mathf.Min(now, victoryAt + Time.unscaledDeltaTime);
                return;
            }
            if (run.EncounterType == Encounter.GreatWar && run.Mission != warSeenMission && !run.WarWon)
            {
                warSeenMission = run.Mission;
                warBannerAt = now;
                Sfx.Play(Sfx.Kind.WarHorn, ear, 0.9f);
                Sfx.Play(Sfx.Kind.DeepImpact, ear, 0.5f);
            }
            if (run.WarWon && !warWonSeen)
            {
                warWonSeen = true;
                victoryAt = now;
                Sfx.Play(Sfx.Kind.Fanfare, ear, 0.8f);
                Sfx.Play(Sfx.Kind.DeepImpact, ear, 0.5f);
                if (me) ShipCamera.Shake(me.transform.position, 0.6f);
            }
            WarBanner(now - warBannerAt, 5.5f, "THE GREAT WAR", "Every nation sails against the pirates. Sail to the battle!", new Color(0.95f, 0.3f, 0.22f), W, H);
            WarBanner(now - victoryAt, 7.5f, "THE NATIONS ARE BROKEN", "VICTORY!  Sail into the haven to end in glory, or sail on into endless war", UIKit.Gold, W, H);
        }

        static void WarBanner(float t, float life, string title, string line, Color c, float W, float H)
        {
            if (t < 0f || t > life) return;
            float a = Mathf.Clamp01(t / 0.25f) * Mathf.Clamp01((life - t) / 0.6f);
            float slam = 1f + 0.8f * Mathf.Exp(-t * 7f);
            float y = H * 0.24f;
            UIKit.Box(new Rect(0, y - 46f, W, 100f), new Color(0.05f, 0.01f, 0.015f, 0.55f * a));
            UIKit.Juicy(new Vector2(W * 0.5f, y), title, 58f * slam, c, a);
            UIKit.Text(new Rect(0, y + 30f, W, 22f), line, 16, UIKit.WithAlpha(UIKit.Cream, a), true, TextAnchor.MiddleCenter);
        }

        static readonly Color FailRed = new(0.92f, 0.17f, 0.19f);   // crimson, bright enough to read on ink
        string lastObjective = "";
        float objectiveShownAt = -99f;

        /// <summary>
        /// Top centre: the countdown to the next upgrade moment. The objective only shows for a few seconds
        /// when it changes (the markers keep pointing the way); warnings show while they matter.
        /// </summary>
        /// <summary>The small countdown box under the objective (a timed mission; the level-up's auto-pick uses it too).</summary>
        static Rect TimerBox(float cx, float y, string label, string value, bool alarm)
        {
            float tw = Mathf.Max(120f, UIKit.TextWidth(label, 8, true) + 28f), th = 44f;
            var tr = new Rect(cx - tw * 0.5f, y, tw, th);
            UIKit.Panel(tr, null, 6f, UIKit.InkSoft);
            UIKit.Text(new Rect(tr.x, tr.y + 7f, tr.width, 11f), label, 8, alarm ? UIKit.Red : UIKit.Gold, true, TextAnchor.MiddleCenter);
            UIKit.Text(new Rect(tr.x, tr.y + 19f, tr.width, 19f), value, 14, UIKit.Cream, true, TextAnchor.MiddleCenter);
            return tr;
        }

        void DrawObjective(RunDirector run, float W)
        {
            float y = 16f;
            var up = UpgradeDirector.Instance;
            // Solo has no timer (cards come at each level-up), so no countdown.
            // (The upgrade stopwatch sits beside the XP gauge, in DrawCaptain.)

            if (run.PursuersLeft > 0)
            {
                string text = $"{run.PursuersLeft} {run.PursuerName.ToUpper()} ON YOUR TAIL" + (run.HavenLocked ? "  ·  HAVEN LOCKED" : "");
                float pw = UIKit.TextWidth(text, 11, true) + 16f;
                UIKit.Pill(W * 0.5f - pw * 0.5f, y, text, UIKit.WithAlpha(UIKit.Red, 0.9f), Color.white, 11);
                y += 27;
            }

            // A lost mission: a plain crimson MISSION FAILED box, held steady until the next target.
            if (run.MissionFailed && run.BetweenMissions)
            {
                const float fw = 300f, fh = 54f;
                var fr = new Rect(W * 0.5f - fw * 0.5f, y + 4f, fw, fh);
                UIKit.Panel(fr, UIKit.CrimsonBright, 10f, UIKit.InkDeep);
                UIKit.Text(new Rect(fr.x, fr.y + 7f, fr.width, 24f), "MISSION FAILED", 20, FailRed, true, TextAnchor.MiddleCenter);
                UIKit.Text(new Rect(fr.x, fr.y + 31f, fr.width, 16f), run.MissionFailedReason, 11, UIKit.Muted, false, TextAnchor.MiddleCenter);
                y = fr.yMax + 4f;
            }

            // The objective. Timed and escort objectives stay up steadily (their countdown sits in a box below);
            // others show for a few seconds whenever they change, then the markers keep pointing the way.
            if (run.Objective != lastObjective) { lastObjective = run.Objective; objectiveShownAt = Time.unscaledTime; }
            float age = Time.unscaledTime - objectiveShownAt;
            bool steady = !string.IsNullOrEmpty(run.ObjectiveTimerValue);
            if ((steady || age < 5f) && !string.IsNullOrEmpty(run.Objective))
            {
                float a = steady ? 1f : Mathf.Clamp01(5f - age) * Mathf.Clamp01(age * 4f);
                UIKit.Text(new Rect(0, y + 4, W, 26), run.Objective, 18, UIKit.WithAlpha(UIKit.Cream, a), true, TextAnchor.MiddleCenter);
            }
            if (steady)
            {
                var tr = TimerBox(W * 0.5f, y + 32f, run.ObjectiveTimerLabel, run.ObjectiveTimerValue, run.ObjectiveTimerLabel.EndsWith("!"));
                y = tr.yMax - 28f;   // TopCentreBottom adds the objective line's room below
            }
            TopCentreBottom = y + 32f;   // room for the objective line even when it's faded out
            UIKit.Banner(UIKit.Lane.Top, 16f, TopCentreBottom - 16f);
        }

        /// <summary>Width of the kill count, which a phone has left of the XP gauge with the menu button beyond it.</summary>
        public static float KillBox => TouchControls.On ? 74f : 84f;
        static float KillH => TouchControls.On ? 44f : NavalHUD.TopRowH;

        const float ClockBox = 106f;
        static Texture2D stopwatch;
        static bool stopwatchLoaded;
        // Where the dial sits in Stopwatch.png (from Tools/ImageGen/make_stopwatch.py), as fractions of its size.
        const float DialU = 0.4995f, DialV = 0.5885f, DialR = 0.3415f;
        float clockPeriod = 60f, clockLast = -1f;

        /// <summary>The copper-riveted card (the same frame and wine backing as the ship and XP cards).
        /// Returns the dark inside, clear of the frame.</summary>
        static Rect RivetCard(Rect r, Color? tint = null)
        {
            var lib = AssetLibrary.I;
            if (lib == null || lib.uiCardFrame == null)
            {
                UIKit.Panel(r, tint, 10f, UIKit.InkSoft);
                return new Rect(r.x + 8f, r.y + 8f, r.width - 16f, r.height - 16f);
            }
            UIKit.Box(new Rect(r.x + 4f, r.y + 6f, r.width, r.height), new Color(0f, 0f, 0f, 0.3f), 18f);
            if (lib.uiCardBacking != null)
                UIKit.NineSlice(new Rect(r.x + 8f, r.y + 8f, r.width - 16f, r.height - 16f), lib.uiCardBacking, 0.36f, true, new Color(1f, 0.62f, 0.58f, 0.9f));
            var f = lib.uiCardFrame;
            UIKit.NineSlice(r, f.texture, f.textureRect, new Vector4(120f, 112f, 80f, 100f), r.width / f.rect.width, false, tint ?? Color.white);
            const float inset = 13f;
            return new Rect(r.x + inset, r.y + inset, r.width - inset * 2f, r.height - inset * 2f);
        }

        /// <summary>The upgrade countdown as an antique stopwatch: the hand starts at 12 and makes one full turn
        /// by the next upgrade, sweeping a crimson wedge behind it.</summary>
        void DrawUpgradeClock(Rect r, UpgradeDirector up, bool warn)
        {
            float left = up.TimeToNext;
            // The period is whatever the timer was when it last reset (the first upgrade comes sooner).
            if (clockLast < 0f || left > clockLast + 0.5f) clockPeriod = Mathf.Max(1f, left);
            clockLast = left;
            float done = Mathf.Clamp01(1f - left / clockPeriod);

            float pulse = warn ? 0.6f + 0.4f * Mathf.Sin(Time.unscaledTime * 10f) : 1f;
            var inner = RivetCard(r, warn ? Color.Lerp(Color.white, UIKit.Gold, pulse) : null);
            if (!stopwatchLoaded) { stopwatch = Resources.Load<Texture2D>("UI/Stopwatch"); stopwatchLoaded = true; }
            Vector2 c; float rad;
            if (stopwatch != null)
            {
                // The whole watch, crown and all, fitted inside the box.
                float s = Mathf.Min(inner.width, inner.height) - 2f;
                var face = new Rect(inner.center.x - s * 0.5f, inner.center.y - s * 0.5f, s, s);
                GUI.DrawTexture(face, stopwatch, ScaleMode.ScaleToFit, true);
                c = new Vector2(face.x + DialU * s, face.y + DialV * s);
                rad = DialR * s;
            }
            else
            {
                c = inner.center; rad = Mathf.Min(inner.width, inner.height) * 0.4f;
                UIKit.Box(new Rect(c.x - rad, c.y - rad, rad * 2f, rad * 2f), new Color(0.94f, 0.9f, 0.79f), rad);
            }
            if (Event.current.type != EventType.Repaint) return;

            // The swept wedge: thin spokes from 12 o'clock round to the hand.
            var m = GUI.matrix;
            float sweep = done * 360f;
            float wedge = warn ? 0.5f : 0.32f;
            var wedgeCol = UIKit.WithAlpha(warn ? UIKit.CrimsonBright : UIKit.Crimson, wedge);
            const float step = 2f;
            float spoke = rad * 0.86f;
            float thick = spoke * Mathf.Tan(step * Mathf.Deg2Rad) + 1.2f;
            for (float a = 0f; a < sweep; a += step)
            {
                GUI.matrix = m * Matrix4x4.TRS(c, Quaternion.Euler(0f, 0f, a - 90f), Vector3.one);
                GUI.DrawTexture(new Rect(0f, -thick * 0.5f, spoke, Mathf.Min(thick, (sweep - a) / step * thick + 0.5f)), Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, wedgeCol, 0f, 0f);
            }
            // The hand, with a short tail, and a brass cap over the pivot.
            GUI.matrix = m * Matrix4x4.TRS(c, Quaternion.Euler(0f, 0f, sweep - 90f), Vector3.one);
            var handCol = new Color(0.16f, 0.09f, 0.06f);
            GUI.DrawTexture(new Rect(-rad * 0.22f, -1.5f, rad * 1.1f, 3f), Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, handCol, 0f, 0f);
            GUI.DrawTexture(new Rect(rad * 0.62f, -2.5f, rad * 0.14f, 5f), Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, handCol, 0f, 2.5f);
            GUI.matrix = m;
            UIKit.Box(new Rect(c.x - 4.5f, c.y - 4.5f, 9f, 9f), UIKit.GoldDeep, 4.5f);
            UIKit.Box(new Rect(c.x - 2.5f, c.y - 2.5f, 5f, 5f), UIKit.Gold, 2.5f);
        }

        /// <summary>Where the top-centre stack ends, so other overlays (the tutorial) sit below it.</summary>
        public static float TopCentreBottom { get; private set; } = 74f;

        public static float GaugeBox => TouchControls.On ? 124f : 150f;

        /// <summary>Bottom right: the XP gauge in its own square box, with the level in the dial and banked
        /// levels as face-down cards in the corner. The kill counter sits top left, beside the sail card.</summary>
        void DrawCaptain(float W, float H)
        {
            var r = new Rect(W - UIKit.Pad - GaugeBox, H - UIKit.Pad - GaugeBox, GaugeBox, GaugeBox);
            // A phone has FIRE down there: the gauge goes top right.
            if (TouchControls.On) r = new Rect(W - UIKit.SafeR - UIKit.Pad - GaugeBox, UIKit.Pad, GaugeBox, GaugeBox);
            // The same riveted card frame and wine backing as the ship health card (bottom left).
            var lib = AssetLibrary.I;
            bool steam = lib != null && lib.uiCardFrame != null;
            float inset = 12f;
            if (steam)
            {
                UIKit.Box(new Rect(r.x + 4f, r.y + 6f, r.width, r.height), new Color(0f, 0f, 0f, 0.3f), 18f);
                if (lib.uiCardBacking != null)
                    UIKit.NineSlice(new Rect(r.x + 8f, r.y + 8f, r.width - 16f, r.height - 16f), lib.uiCardBacking, 0.36f, true, new Color(1f, 0.62f, 0.58f, 0.9f));
                // The frame is drawn exactly as wide as the box, so nothing stretches across; only the plain side
                // bars get shorter. Its own slice border isn't usable, so the corners are set here (sprite pixels):
                // the top keeps the bolt plate whole, the bottom keeps both corner pieces.
                var f = lib.uiCardFrame;
                UIKit.NineSlice(r, f.texture, f.textureRect, new Vector4(120f, 112f, 80f, 100f), r.width / f.rect.width, false, Color.white);
                inset = TouchControls.On ? 14f : 17f;
            }
            else UIKit.Panel(r, null, 10f, UIKit.InkSoft);
            bool repaint = Event.current.type == EventType.Repaint;   // timers advance once a frame, not per GUI event
            float dial = GaugeBox - 42f;   // clear of the box's frame
            var inner = new Rect(r.x + inset, r.y + inset, r.width - inset * 2f, r.height - inset * 2f);   // the dark inside, not the frame
            gauge.DrawDial(new Rect(r.center.x - dial * 0.5f, r.center.y - dial * 0.5f, dial, dial), inner);
            var up = UpgradeDirector.Instance;
            bool eager = up != null && up.Running && !UpgradeDirector.Solo && up.TimeToNext < 5f;
            gauge.DrawBank(new Vector2(inner.xMax + 2f, inner.yMax + 2f), me.PendingLevels, eager);
            // The co-op upgrade stopwatch, just left of the gauge, bottom edges aligned.
            if (up != null && up.Running && !UpgradeDirector.Solo)
                DrawUpgradeClock(new Rect(r.x - UIKit.Gap - ClockBox, r.yMax - ClockBox, ClockBox, ClockBox), up, up.Warning && !up.Choosing);

            // Kill counter: ships you sank yourself; it pops when it goes up.
            if (me.Kills != shownKills) { if (me.Kills > shownKills) killPop = 1f; shownKills = me.Kills; }
            if (repaint) killPop = Mathf.Max(0f, killPop - Time.unscaledDeltaTime * 2.5f);
            var k = new Rect(UIKit.Pad, UIKit.Pad, KillBox, KillH);   // top left
            if (TouchControls.On) k.x = r.x - UIKit.Gap - KillBox;   // the ship card has that corner: beside the gauge
            UIKit.Panel(k, killPop > 0f ? UIKit.WithAlpha(UIKit.Gold, killPop) : null, 10f, UIKit.InkSoft);
            var skull = TrinketIcons.Load("HudIcons", "skull");
            int killSize = Mathf.RoundToInt(20f + 8f * killPop);
            if (skull != null)
            {
                // Skull and crossbones, the count beside it.
                float isz = 30f + 6f * killPop;
                GUI.DrawTexture(new Rect(k.x + 9 - 3f * killPop, k.center.y - isz * 0.5f, isz, isz), skull, ScaleMode.ScaleToFit, true);
                UIKit.Text(new Rect(k.x + 42, k.y, k.width - 48, k.height), me.Kills.ToString(), killSize, UIKit.Gold, true, TextAnchor.MiddleCenter);
            }
            else
            {
                float ky = k.y + k.height * 0.5f - 22f;
                UIKit.Text(new Rect(k.x, ky + 6, k.width, 12), "KILLS", 9, UIKit.Muted, true, TextAnchor.MiddleCenter);
                UIKit.Text(new Rect(k.x, ky + 18, k.width, 24), me.Kills.ToString(), killSize - 2, UIKit.Gold, true, TextAnchor.MiddleCenter);
            }
            DrawStreak(TouchControls.On ? new Rect(k.xMax - 264f, TouchCargoY + CargoH + UIKit.Gap, 264, NavalHUD.StreakH) : new Rect(k.xMax + UIKit.Gap, k.y, 264, NavalHUD.StreakH), repaint);
        }

        int shownKills;
        float killPop;

        // ---------- kill streak ----------
        int shownStreak, endedStreak;
        float streakPop, endedAt = -99f;

        /// <summary>Beside the kill counter: "x5 PLUNDER STREAK" with what it pays and a draining fuse. It pops,
        /// climbs a note and heats from gold to red with each kill; every fifth kill blows a fanfare. When the
        /// streak breaks it greys out and fades.</summary>
        void DrawStreak(Rect r, bool repaint)
        {
            float now = Time.time;
            int s = me.Streak;
            if (s != shownStreak)
            {
                if (s > shownStreak && s >= 2)
                {
                    streakPop = 1f;
                    var at = me.transform.position;
                    Sfx.Play(Sfx.Kind.Loot, at, 0.55f, Sfx.Ladder("streak", 0.8f, Captain.StreakWindow + 0.5f));
                    if (s % 5 == 0)
                    {
                        Sfx.Play(Sfx.Kind.Fanfare, at, 0.35f);
                        ShipCamera.Shake(at, 0.25f);
                    }
                }
                else if (s == 0 && shownStreak >= 2) { endedStreak = shownStreak; endedAt = now; }
                shownStreak = s;
            }
            if (repaint) streakPop = Mathf.Max(0f, streakPop - Time.unscaledDeltaTime * 2.2f);

            if (s < 2)
            {
                // The broken streak, greyed, fading out.
                float fa = 1f - (now - endedAt) / 1.6f;
                if (fa <= 0f || endedStreak < 2) return;
                UIKit.Panel(r, null, 10f, UIKit.WithAlpha(UIKit.InkSoft, 0.84f * fa));
                UIKit.Text(new Rect(r.x, r.y, r.width, r.height), $"STREAK x{endedStreak} ENDED", 14, UIKit.WithAlpha(UIKit.Muted, fa), true, TextAnchor.MiddleCenter);
                return;
            }

            // Heat: gold, then orange from 5, hot red from 10.
            Color heat = s >= 10 ? UIKit.Red : s >= 5 ? new Color(1f, 0.58f, 0.25f) : UIKit.Gold;
            float shakeAmt = s >= 10 ? 1.5f : 0f;
            var rr = new Rect(r.x + Mathf.Sin(now * 83f) * shakeAmt, r.y + Mathf.Cos(now * 71f) * shakeAmt, r.width, r.height);
            UIKit.Panel(rr, UIKit.WithAlpha(heat, 0.35f + 0.65f * streakPop), 10f, UIKit.InkSoft);
            float numSize = 30f + 14f * streakPop;
            // The display font is all capitals, so its line box sits high: nudge it down to centre the figures.
            UIKit.Juicy(new Vector2(rr.x + 44f, rr.center.y + numSize * 0.1f), "x" + s, numSize, heat, 1f, -6f * streakPop);
            const float tx = 92f;   // the text column, clear of the biggest number ("x10" mid-pop)
            UIKit.Text(new Rect(rr.x + tx, rr.y + 10f, rr.width - tx - 10f, 18f), "PLUNDER STREAK", 13, heat, true);
            string pays = $"+{Mathf.RoundToInt((me.StreakXpMul - 1f) * 100f)}% XP" + (me.StreakCargo > 0 ? $"  +{me.StreakCargo} CARGO" : "");
            UIKit.Text(new Rect(rr.x + tx, rr.y + 29f, rr.width - tx - 10f, 16f), pays, 11, UIKit.Cream, true);
            // The fuse: time left before the streak breaks.
            float left = Mathf.Clamp01((me.StreakUntil - now) / Captain.StreakWindow);
            UIKit.Bar(new Rect(rr.x + tx, rr.yMax - 15f, rr.width - tx - 14f, 5f), left, left < 0.3f ? UIKit.Red : heat);
        }

        /// <summary>Top right: cargo as a fraction; on a phone as a percentage (a smaller box), under the kill count.</summary>
        void DrawCargo(RunDirector run, float W)
        {
            var crate = TrinketIcons.Load("HudIcons", "crate");
            string text = crate != null ? $"{me.Cargo} / {me.Capacity}" : $"CARGO  {me.Cargo} / {me.Capacity}";
            bool full = me.Cargo >= me.Capacity;
            bool touch = TouchControls.On;
            // Rounded down: 100% only when it's full.
            if (touch) text = $"{(me.Capacity > 0 ? Mathf.FloorToInt(100f * me.Cargo / me.Capacity) : 0)}%";
            const float icon = 28f;
            float w = UIKit.TextWidth(text, crate != null ? 16 : 14, true) + 36f + (crate != null ? icon + 6f : 0f);
            var r = new Rect(W - 16 - w, 16, w, 40);
            if (touch) r = new Rect(W - UIKit.SafeR - UIKit.Pad - GaugeBox - UIKit.Gap - w, TouchCargoY, w, CargoH);
            UIKit.Panel(r, full ? UIKit.WithAlpha(UIKit.Gold, 0.9f) : null, 10f, UIKit.InkSoft);
            if (crate != null)
            {
                // A crate, the count beside it.
                GUI.DrawTexture(new Rect(r.x + 14, r.center.y - icon * 0.5f, icon, icon), crate, ScaleMode.ScaleToFit, true);
                UIKit.Text(new Rect(r.x + 14 + icon + 4, r.y, r.width - icon - 26, r.height), text, 16, full ? UIKit.Gold : UIKit.Cream, true, TextAnchor.MiddleCenter);
            }
            else UIKit.Text(r, text, 14, full ? UIKit.Gold : UIKit.Cream, true, TextAnchor.MiddleCenter);

            // How far off escape is.
            int left = run.TargetsToHaven;
            string haven = run.HavenOpen ? (run.HavenLocked ? "HAVEN LOCKED" : "HAVEN OPEN") : $"HAVEN IN {left} TARGET{(left == 1 ? "" : "S")}";
            Color hc = run.HavenOpen ? (run.HavenLocked ? UIKit.Red : UIKit.Green) : UIKit.Muted;
            const TextAnchor side = TextAnchor.MiddleRight;
            float hx = W - UIKit.SafeR - UIKit.Pad - 240f, hy = UIKit.Pad + GaugeBox + 4f;   // a phone: under the gauge
            UIKit.Text(touch ? new Rect(hx, hy, 240, 18) : new Rect(r.x - 60, r.yMax + 4, r.width + 60, 16), haven, 11, hc, true, side);
            if (run.WarWon)
                UIKit.Text(touch ? new Rect(hx, hy + 18f, 240, 18) : new Rect(r.x - 120, r.yMax + 20, r.width + 120, 16), run.EndlessTier > 0 ? $"ENDLESS WAR  ·  TIER {run.EndlessTier}" : "THE WAR IS WON",
                    11, UIKit.Gold, true, side);
        }

        const float CargoH = 34f;
        static float TouchCargoY => UIKit.Pad + KillH + UIKit.Gap;
        /// <summary>Where the phone's column down the right (gauge, haven line) ends and the messages start.</summary>
        static float TouchColumnEnd => UIKit.Pad + GaugeBox + 4f + (RunDirector.Instance != null && RunDirector.Instance.WarWon ? 42f : 24f);

        /// <summary>The target (gold) and, once it's open, the haven (green).</summary>
        void DrawMarkers(RunDirector run, float W, float H)
        {
            if (cam == null || me == null) return;
            bool objectiveIsHaven = (run.ObjectivePoint - run.HavenPoint).sqrMagnitude < 1f;
            if (run.HasObjectivePoint)
            {
                string name = objectiveIsHaven ? (run.HavenLocked ? "HAVEN (LOCKED)" : "HAVEN") : run.BetweenMissions ? "LOOT" : run.Phase != RunPhase.Raid ? "TARGET" : run.EncounterType switch
                {
                    Encounter.Convoy => "CONVOY",
                    Encounter.Fleet => "FLEET",
                    Encounter.Treasure => "TREASURE",
                    Encounter.Cove => "COVE",
                    Encounter.Ghost => "GHOSTS",
                    Encounter.Leviathan => "LEVIATHAN",
                    Encounter.GiantWhale => "GIANT WHALE",
                    Encounter.Kraken => "KRAKEN",
                    Encounter.Tortuga => "TORTUGA",
                    Encounter.Escort => TowedPrize.Active != null && TowedPrize.Active.Hooked ? "RENDEZVOUS" : "PRIZE",
                    _ => "FORT",
                };
                Marker(run.ObjectivePoint, objectiveIsHaven ? UIKit.Green : UIKit.Gold, name, true, W, H);
            }
            string haven = run.HavenLocked ? "HAVEN (LOCKED)" : "HAVEN";
            if (run.ShowHavenMarker && !(run.HasObjectivePoint && objectiveIsHaven))
                Marker(run.HavenPoint, run.HavenLocked ? UIKit.Muted : UIKit.Green, haven, false, W, H);
            // Crewmates: an edge arrow in their flag colour whenever they're off screen or far off.
            if (Net.Online)
                foreach (var c in Captain.All)
                {
                    if (c == null || c == me || c.IsSunk || c.Escaped) continue;
                    var sp = UIKit.WorldToUI(cam, c.transform.position + Vector3.up * 30f);
                    float d = Vector3.Distance(c.transform.position, me.transform.position);
                    bool onScreen = sp.z > 0f && sp.x > 48f && sp.x < W - 48f && sp.y > 120f && sp.y < H - 190f;
                    if (onScreen && d < 220f) continue;   // the name tag over their head is enough
                    Color col = c.Builder ? c.Builder.flagColor : UIKit.Sea;
                    col = Color.Lerp(col, Color.white, 0.25f); col.a = 1f;
                    Marker(c.transform.position, col, string.IsNullOrEmpty(c.displayName) ? "CREW" : c.displayName.ToUpperInvariant(), false, W, H);
                }
            if (run.NearestPursuer != null)
                Marker(run.NearestPursuer.position - Vector3.up * 20f, UIKit.Red, run.PursuersLeft > 1 ? $"HUNTERS ×{run.PursuersLeft}" : "HUNTER", false, W, H);
        }

        void Marker(Vector3 point, Color color, string name, bool primary, float W, float H)
        {
            Vector3 world = point + Vector3.up * 30f;
            var sp = UIKit.WorldToUI(cam, world);
            float dist = Vector3.Distance(new Vector3(point.x, 0f, point.z), new Vector3(me.transform.position.x, 0f, me.transform.position.z));
            bool behind = sp.z < 0f;
            Vector2 p = new(sp.x, sp.y);
            if (behind) p = new Vector2(W - p.x, H - p.y);
            float left = 48f + UIKit.SafeL, right = W - 48f - UIKit.SafeR;   // clear of a phone's camera hole
            // Edge markers keep under the top-centre stack (timer, hunters pill, objective), not on it.
            float top = Mathf.Max(120f, TopCentreBottom + 24f), bottom = 190f;
            bool off = behind || p.x < left || p.x > right || p.y < top || p.y > H - bottom;
            float alpha = primary ? 1f : 0.8f;
            float s = primary ? 1f : 0.8f;

            if (off)
            {
                Vector2 c = new(W * 0.5f, (top + H - bottom) * 0.5f);
                Vector2 d = p - c;
                // p is already mirrored back above, so d points the true way; flipping it again sent markers for
                // things behind-right to the left edge. Behind you, keep them on the lower half.
                if (behind) d.y = Mathf.Abs(d.y);
                if (d.sqrMagnitude < 1f) d = Vector2.up;
                d.Normalize();
                float hx = d.x < 0f ? c.x - left : right - c.x, hy = (H - bottom - top) * 0.5f;
                float t = Mathf.Min(hx / Mathf.Max(0.001f, Mathf.Abs(d.x)), hy / Mathf.Max(0.001f, Mathf.Abs(d.y)));
                p = c + d * t;
                if (TouchControls.On)
                {
                    // A phone has the ship card and the gauge's column up in the corners: past them, not on them.
                    var card = NavalHUD.ShipCardRect(W, H);
                    float clearL = card.xMax + 44f, clearR = W - UIKit.SafeR - UIKit.Pad - GaugeBox - 44f;
                    // (Left of the gauge are the cargo and, now and then, the streak.)
                    if (p.y < (me.Streak >= 2 ? 220f : 145f)) clearR -= me.Streak >= 2 ? 272f : 125f;
                    if (p.y < card.yMax + 30f && p.x < clearL) p.x = clearL;
                    else if (p.y < TouchColumnEnd + 24f && p.x > clearR) p.x = clearR;
                }
                // Pointer: a diamond just outside the badge, pointing the way.
                Vector2 tip = p + d * 20f * s;
                var old = GUI.matrix;
                float ang = Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg + 45f;
                GUI.matrix = old * Matrix4x4.TRS(tip, Quaternion.Euler(0, 0, ang), Vector3.one);
                UIKit.Box(new Rect(-7 * s, -7 * s, 14 * s, 14 * s), UIKit.WithAlpha(color, alpha), 2f);
                GUI.matrix = old;
            }

            // Ring with a dot.
            float rs = 22f * s;
            var ring = new Rect(p.x - rs * 0.5f, p.y - rs * 0.5f, rs, rs);
            UIKit.Box(new Rect(ring.x - 2, ring.y - 2, ring.width + 4, ring.height + 4), new Color(0f, 0f, 0f, 0.45f * alpha), rs);
            UIKit.Outline(ring, UIKit.WithAlpha(color, alpha), 3f, rs * 0.5f);
            UIKit.Box(new Rect(p.x - 4 * s, p.y - 4 * s, 8 * s, 8 * s), UIKit.WithAlpha(color, alpha), 4f * s);

            string label = $"{name}  {UIKit.Distance(dist)}";
            float lw = UIKit.TextWidth(label, 11, true) + 14f;
            var lr = new Rect(p.x - lw * 0.5f, ring.yMax + 5, lw, 18);
            if (TouchControls.On) lr.x = Mathf.Clamp(lr.x, UIKit.SafeL + 8f, W - UIKit.SafeR - 8f - lw);   // its bigger text runs off the edge
            UIKit.Box(lr, UIKit.WithAlpha(UIKit.Ink, 0.7f * alpha), 9f);
            UIKit.Text(lr, label, 11, UIKit.WithAlpha(color, alpha), true, TextAnchor.MiddleCenter);
        }

        void DrawFeed(float W)
        {
            if (!GameSettings.MessageFeed) return;
            float y = 92f; // below the cargo panel and the haven status line, with a gap
            float right = W - 16f;
            int most = 6;
            if (TouchControls.On) { y = TouchColumnEnd; right = W - UIKit.SafeR - UIKit.Pad; most = 3; }   // same side, down to the AIM button
            int shown = 0;
            // Kept clear of the top-centre banners (about 260 either side of the middle), and a long line wraps
            // inside its box instead of running past it.
            float maxW = Mathf.Clamp(W * 0.5f - 300f, 200f, W * 0.4f);
            for (int i = RunLog.Entries.Count - 1; i >= 0 && shown < most; i--)
            {
                var e = RunLog.Entries[i];
                float age = Time.unscaledTime - e.time;
                if (age > 6f) continue;
                float a = Mathf.Clamp01(6f - age) * Mathf.Clamp01(age * 6f + 0.3f);
                float slide = Mathf.Clamp01(1f - age * 5f) * 30f;
                float full = UIKit.TextWidth(e.text, 13, true);
                float tw = Mathf.Min(full, maxW);
                float th = full > maxW ? UIKit.TextHeight(e.text, 13, tw, true) + 6f : 24f;
                var r = new Rect(right - tw - 24 + slide, y, tw + 24, Mathf.Max(24f, th));
                UIKit.Box(r, UIKit.WithAlpha(UIKit.InkDeep, 0.9f * a), 6f); // solid enough to stay wine-dark over a bright sky
                UIKit.Outline(r, UIKit.WithAlpha(UIKit.Edge, 0.5f * a), 1f, 6f);
                UIKit.Box(new Rect(r.x, r.y + 4, 3, r.height - 8), UIKit.WithAlpha(e.color, a), 1.5f);
                UIKit.Text(new Rect(r.x + 12, r.y, full > maxW ? tw : tw + 4, r.height), e.text, 13, UIKit.WithAlpha(e.color, a), true, TextAnchor.MiddleLeft, full > maxW);
                y += r.height + 4;
                shown++;
            }
        }

        /// <summary>
        /// The trim lives on the sails (gusts swell them and blow wind past). Here: only a "Space" hint for the
        /// first few gusts, the result of a trim, and the boost time.
        /// </summary>
        void DrawTrim(float W, float H)
        {
            if (skill == null) return;
            // Bottom centre, from the bottom up: the ability bar (ShipAbility, H-38), BOOST (H-66), the trim hint
            // (H-88) with the key and the trim result above it; the voice pill sits over all of them.
            // On a phone all of it goes above the ability row.
            if (TouchControls.On) H = (GameSettings.AbilitiesUnder && ShipAbility.QueueShown ? ShipAbility.RowY(H) : H - UIKit.SafeB) + 34f;
            float cx = W * 0.5f, y = H - 86f;

            if (Time.time - skill.LastTrimTime < 1.4f)
            {
                string res = skill.LastTrimResult ?? "";
                Color rc = res == "PERFECT" ? UIKit.Gold : res == "GOOD" ? UIKit.Green : UIKit.Red;
                float a = Mathf.Clamp01(1.4f - (Time.time - skill.LastTrimTime));
                float rise = (Time.time - skill.LastTrimTime) * 14f;
                string text = res == "LUFFED" ? "SAILS LUFFED" : res + " TRIM";
                UIKit.Text(new Rect(0, y - 30 - rise, W, 30), text, 20, UIKit.WithAlpha(rc, a), true, TextAnchor.MiddleCenter);
            }
            else if (skill.GustPeak && skill.GoodTrims < 3 && skill.CanTrim)
            {
                // First few gusts: show what to press, right when to press it.
                if (TouchControls.On) UIKit.Key(new Rect(cx - 52, y - 28, 104, 24), "DOUBLE TAP");
                else UIKit.Key(new Rect(cx - 30, y - 28, 60, 24), "SPACE");
                UIKit.Text(new Rect(0, y - 2, W, 18), "the wind is in the sails - trim now", 12, UIKit.Cream, true, TextAnchor.MiddleCenter);
            }
            else if (skill.GoodTrims == 0 && skill.CanTrim && me.Level <= 2 && skill.Gust <= 0f)
                UIKit.Text(new Rect(0, y - 2, W, 18), TouchControls.On ? "Wait for a gust to fill the sails, then double tap" : "Wait for a gust to fill the sails, then press Space", 12, UIKit.WithAlpha(UIKit.Muted, 0.8f), false, TextAnchor.MiddleCenter);

            if (skill.BoostRemaining > 0f && skill.LastTrimResult != "LUFFED")
                UIKit.Pill(cx - 42, H - 66, $"BOOST  {skill.BoostRemaining:0.0}s", UIKit.Gold, new Color(0.2f, 0.12f, 0.03f), 11);
        }

        static void CardLayout(int n, Vector2 size, out float cw, out float ch, out float gap, out float x0, out float y)
        {
            if (TouchControls.On)
            {
                // A phone: the cards take the whole width and most of the height.
                float room = size.x - Mathf.Max(UIKit.SafeL, UIKit.SafeR) * 2f - UIKit.Pad * 2f;
                gap = 16f;
                y = 84f; ch = size.y - y - 12f;
                cw = Mathf.Min(300f, (room - (n - 1) * gap) / Mathf.Max(1, n));
                x0 = size.x * 0.5f - (n * cw + (n - 1) * gap) * 0.5f;
                return;
            }
            cw = n > 3 ? 220f : 250f; ch = 360f; gap = n > 3 ? 20f : 28f;
            y = size.y * 0.5f - ch * 0.5f + 30f;
            // The stats panel has the left edge in every mode. The cards stay centred when that leaves the panel
            // clear; on narrower screens (16:10 and 4:3: the panel used to vanish there, playtest 11) they move
            // right just enough, and get narrower if they still don't fit.
            float left = UIKit.Pad + StatsPanel.Width + UIKit.Section, right = size.x - UIKit.Pad;
            float total = n * cw + (n - 1) * gap;
            if (total > right - left)
            {
                cw = Mathf.Max(170f, (right - left - (n - 1) * gap) / n);
                total = n * cw + (n - 1) * gap;
            }
            x0 = Mathf.Max(size.x * 0.5f - total * 0.5f, left);
            if (x0 + total > right) x0 = Mathf.Max(UIKit.Pad, right - total);
        }

        static bool statsFaultLogged;

        void DrawCards(UpgradeDirector up, Vector2 size)
        {
            float W = size.x;
            // The ship card goes under the tint, dimmed like the XP gauge; the stats panel may grow over it.
            if (NavalHUD.Instance != null) NavalHUD.Instance.DrawShipCardUnderMenu(size.y);
            UIKit.Dim(size, 0.6f);
            int n = up.Offer.Count;
            CardLayout(n, size, out float cw, out float ch, out float gap, out float x0, out float y);
            bool revealing = up.Revealing, touch = TouchControls.On;
            if (touch)
            {
                // Two lines over the cards: what this is, and what to do (with the auto-pick's seconds).
                float left = up.AutoPickRemaining;
                UIKit.Text(new Rect(0, 8f, W, 42), "LEVEL UP", 34, UIKit.Gold, true, TextAnchor.MiddleCenter);
                UIKit.Text(new Rect(0, 48f, W, 24), revealing ? "tap to reveal them all" : $"Tap an upgrade for your ship  ·  picks itself in {Mathf.CeilToInt(left)}s", 16,
                    !revealing && left <= 5f ? UIKit.Red : UIKit.Cream, false, TextAnchor.MiddleCenter);
            }
            else
            {
                UIKit.Text(new Rect(0, y - 132, W, 52), "LEVEL UP", 44, UIKit.Gold, true, TextAnchor.MiddleCenter);
                UIKit.Ornament(W * 0.5f, y - 76, 220f);
                UIKit.Text(new Rect(0, y - 66, W, 22), "Choose an upgrade for your ship", 16, UIKit.Cream, false, TextAnchor.MiddleCenter);
            }
            if (touch) { }
            else if (revealing) UIKit.Text(new Rect(0, y - 40, W, 18), "click or press Space to reveal them all", 12, UIKit.Muted, false, TextAnchor.MiddleCenter);
            // The auto-pick countdown in the mission timer's box and place, once the cards are all face up.
            else
            {
                float ap = up.AutoPickRemaining;
                TimerBox(W * 0.5f, 16f + 27f + 32f, "AUTO PICK IN", $"{Mathf.CeilToInt(ap)}s", ap <= 5f);
            }

            // The ship's stats down the left; hovering a card previews what it would change (once they're all face up).
            int hovered = -1;
            if (!revealing)
                for (int i = 0; i < n; i++)
                    if (UIKit.Over(new Rect(x0 + i * (cw + gap), y, cw, ch))) hovered = i;   // a phone: while the finger is on it
            // Always: solo, crew (host and client) and the tutorial. It used to be skipped whenever the cards came
            // within its width, which on a 16:10 screen was every time. The chooser is the local captain.
            var chooser = up.Chooser ? up.Chooser : me;
            // A fault in the stats must never hide the cards (29 Dec: one bad index blanked the host's picker).
            // (A phone has no room for both: its stats are in the pause menu, under YOUR SHIP.)
            try
            {
                if (!touch) StatsPanel.Draw(chooser, hovered >= 0 ? up.Offer[hovered] : null, UIKit.Pad, size.y - UIKit.Pad,
                    hovered >= 0 && hovered < up.OfferRarity.Count ? up.OfferRarity[hovered] : 0);
            }
            catch (System.Exception e)
            {
                if (!statsFaultLogged) { statsFaultLogged = true; Debug.LogException(e); }
            }

            // The blessing (the roll leaning on the captain's situation) is never shown. Rarity is: each card comes
            // up face down, glows in its rarity's colour, then flips.
            float clock = up.RevealClock;
            for (int i = 0; i < n; i++)
            {
                var hit = new Rect(x0 + i * (cw + gap), y, cw, ch);
                bool hover = i == hovered;
                var r = hover ? new Rect(hit.x, hit.y - 10, hit.width, hit.height) : hit;
                DrawRevealCard(up, i, r, hover, clock, chooser ? chooser.loadout : null);
                // Picking changes the offer: stop here, or the next card reads past the end of it.
                if (!revealing && UIKit.Tap(hit)) { up.Pick(i); break; }
            }
        }

        /// <summary>One card of the reveal: dealt in face down, glowing in its rarity colour, flipping face up, and
        /// (now and then) its glow swelling into the next rarity up before it turns.</summary>
        void DrawRevealCard(UpgradeDirector up, int i, Rect r, bool hover, float clock, ShipLoadout L)
        {
            if (i >= up.FlipAt.Count) { DrawCardFace(r, up.Offer[i], i, hover); return; }
            int shown = up.OfferShownRarity[i], now = up.RarityNow(i);
            // Dealt: slides up into place, a little after the card before it.
            float deal = Mathf.Clamp01((clock - i * UpgradeDirector.DealStagger) / UpgradeDirector.DealTime);
            float dealEase = 1f - (1f - deal) * (1f - deal);
            r.y += (1f - dealEase) * 80f;
            if (deal <= 0f) return;

            float f = Mathf.Clamp01((clock - up.FlipAt[i]) / UpgradeDirector.FlipTime);
            var centre = r.center;
            var saved = GUI.matrix;
            if (f < 1f || deal < 1f)
            {
                // Flip about the long axis: the back narrows to an edge, the face widens out of it.
                float sx = Mathf.Max(Mathf.Abs(Mathf.Cos(f * Mathf.PI)), 0.03f);
                float lift = 1f + 0.08f * Mathf.Sin(f * Mathf.PI);
                GUI.matrix = saved * Matrix4x4.Translate(centre) * Matrix4x4.Scale(new Vector3(sx * lift, lift, 1f)) * Matrix4x4.Translate(-centre);
            }
            Color rc = UpgradeCards.RarityColor(now);
            if (f < 0.5f)
            {
                // Face down. While its turn comes, it glows in its rarity colour, swelling and pulsing faster.
                float glowSpan = Mathf.Max(0.05f, up.FlipAt[i] - up.GlowAt[i]);
                float g = clock >= up.GlowAt[i] ? Mathf.Clamp01((clock - up.GlowAt[i]) / glowSpan) : 0f;
                // An upgrade: when the glow changes colour it surges out, then keeps the new rarity's size.
                float surge = 0f;
                if (up.UpgradesOnReveal(i) && clock >= up.UpgradeAt(i))
                {
                    float since = clock - up.UpgradeAt(i);
                    surge = Mathf.Exp(-since * 5f);
                    if (since < 0.25f) UIKit.Box(new Rect(r.x - 26, r.y - 26, r.width + 52, r.height + 52), UIKit.WithAlpha(rc, 0.6f * (1f - since / 0.25f)), 34f);
                }
                if (g > 0f || f > 0f)
                {
                    float pulse = 0.75f + 0.25f * Mathf.Sin(Time.unscaledTime * (10f + 18f * g));
                    float spread = 6f + 18f * g * (1f + now * 0.4f) + 16f * surge;
                    UIKit.Box(new Rect(r.x - spread, r.y - spread, r.width + spread * 2f, r.height + spread * 2f), UIKit.WithAlpha(rc, (0.18f + 0.4f * g) * pulse), 18f + spread);
                    UIKit.Box(new Rect(r.x - 4, r.y - 4, r.width + 8, r.height + 8), UIKit.WithAlpha(rc, 0.55f * g), 16f);
                }
                DrawCardBack(r);
                if (g > 0f) UIKit.Box(new Rect(r.x + 8, r.y + 8, r.width - 16, r.height - 16), UIKit.WithAlpha(rc, 0.25f * g), 10f);
            }
            else
            {
                // Face up: a rarity aura behind it, and a flash as it turns over.
                if (now > UpgradeCards.Common)
                {
                    float pulse = 0.8f + 0.2f * Mathf.Sin(Time.unscaledTime * 3f + i);
                    float spread = 4f + 4f * now;
                    UIKit.Box(new Rect(r.x - spread, r.y - spread, r.width + spread * 2f, r.height + spread * 2f), UIKit.WithAlpha(rc, (0.18f + 0.08f * now) * pulse), 16f + spread);
                }
                DrawCardFace(r, up.Offer[i], i, hover, now, UpgradeCards.RarityNote(L, up.Offer[i], now));
                float flash = 1f - Mathf.Clamp01((clock - up.FlipAt[i] - UpgradeDirector.FlipTime * 0.5f) / 0.35f);
                if (flash > 0f) UIKit.Box(r, new Color(1f, 1f, 1f, 0.55f * flash * (0.4f + 0.2f * now)), 14f);

                if (up.UpgradesOnReveal(i))
                {
                    // It turns over already in the new rarity: a burst, and UPGRADED! over it.
                    float since = clock - (up.FlipAt[i] + UpgradeDirector.FlipTime * 0.5f);
                    if (since >= 0f && since < 1.6f)
                    {
                        float a = 1f - Mathf.Clamp01((since - 1.1f) / 0.5f);
                        float burst = 1f - Mathf.Clamp01(since / 0.3f);
                        if (burst > 0f) UIKit.Box(new Rect(r.x - 20, r.y - 20, r.width + 40, r.height + 40), UIKit.WithAlpha(rc, 0.7f * burst), 30f);
                        float pop = 1f + 0.6f * Mathf.Exp(-since * 9f);
                        UIKit.Juicy(new Vector2(r.center.x, r.y - 22f), "UPGRADED!", 26f * pop, rc, a, -4f);
                    }
                }
            }
            GUI.matrix = saved;
        }

        /// <summary>Card background: the Steampunk copper frame on rust when the pack is here, else a plain panel.
        /// Returns how far in from the edge the frame reaches, for laying out the text.</summary>
        static float CardFrame(Rect r, bool lit)
        {
            var lib = AssetLibrary.I;
            if (lib != null && lib.uiCardFrame != null && lib.uiCardBacking != null)
            {
                // The pack's copper card frame on its rust backing, the backing warmed toward the logo's crimson.
                if (lit) UIKit.Box(new Rect(r.x - 5, r.y - 5, r.width + 10, r.height + 10), new Color(1f, 0.78f, 0.35f, 0.35f), 16f);
                UIKit.Box(new Rect(r.x + 4, r.y + 6, r.width, r.height), new Color(0f, 0f, 0f, 0.35f), 14f);
                UIKit.Sprite(new Rect(r.x + 10, r.y + 10, r.width - 20, r.height - 20), lib.uiCardBacking, new Color(1f, 0.62f, 0.58f));
                UIKit.Box(new Rect(r.x + 14, r.y + 14, r.width - 28, r.height - 28), new Color(0.05f, 0.02f, 0.02f, 0.45f), 6f);
                UIKit.Sprite(r, lib.uiCardFrame, lit ? new Color(1f, 0.92f, 0.75f) : Color.white);
                return 14f;
            }
            // Without the pack: a dark card with a crimson panel behind the art and the logo's gold double edge.
            if (lit) UIKit.Box(new Rect(r.x - 6, r.y - 6, r.width + 12, r.height + 12), UIKit.WithAlpha(UIKit.Gold, 0.22f), 18f);
            UIKit.Panel(r, lit ? UIKit.Gold : UIKit.Edge, 14f, UIKit.InkDeep);
            UIKit.Plate(new Rect(r.x + 8, r.y + 8, r.width - 16, 146), UIKit.WithAlpha(UIKit.CrimsonDeep, lit ? 0.95f : 0.75f), 10f);
            return 0f;
        }

        static void DrawCardFace(Rect r, UpgradeCard card, int i, bool lit, int rarity = 0, string rarityNote = null)
        {
            float pad = CardFrame(r, lit);
            if (rarity > UpgradeCards.Common)
            {
                // The rarity: a coloured edge, its name in the top corner, and what it adds along the bottom.
                Color rc = UpgradeCards.RarityColor(rarity);
                UIKit.Outline(new Rect(r.x + 3, r.y + 3, r.width - 6, r.height - 6), UIKit.WithAlpha(rc, 0.9f), 2f + rarity * 0.5f, 14f);
                string rn = UpgradeCards.RarityName[Mathf.Min(rarity, UpgradeCards.Legendary)];
                float pw = UIKit.TextWidth(rn, 10, true) + 16f;
                UIKit.Pill(r.xMax - 16 - pad - pw, r.y + 18 + pad, rn, UIKit.WithAlpha(rc, 0.92f), new Color(0.08f, 0.03f, 0.04f), 10);
                if (!string.IsNullOrEmpty(rarityNote))
                    UIKit.Text(new Rect(r.x + 16 + pad, r.yMax - 34 - pad, r.width - 32 - pad * 2f, 18), rarityNote, TouchControls.On ? 15 : 13, rc, true, TextAnchor.MiddleCenter);
            }

            if (!TouchControls.On) UIKit.Key(new Rect(r.x + 16 + pad, r.y + 16 + pad, 28, 28), (i + 1).ToString());
            // Card art (generated), or a soft gold disc when there's none yet.
            var art = TrinketIcons.Load("CardIcons", card.id);
            bool touch = TouchControls.On;
            float artS = touch ? 124f : 140f;
            var ar = new Rect(r.center.x - artS * 0.5f, r.y + 14, artS, artS);
            UIKit.Box(new Rect(ar.x + 8, ar.y + 8, ar.width - 16, ar.height - 16), UIKit.WithAlpha(UIKit.Gold, lit ? 0.16f : 0.09f), (ar.width - 16) * 0.5f);
            if (art != null) GUI.DrawTexture(ar, art, ScaleMode.ScaleToFit, true);
            float top = touch ? 80f : 100f;
            if (card.rebuild)
            {
                // Tag cards that change the ship itself.
                bool hull = card.id == "hull";
                string tag = hull ? "NEW HULL" : "NEW GEAR";
                float pw = UIKit.TextWidth(tag, 10, true) + 16f;
                UIKit.Pill(r.x + (r.width - pw) * 0.5f, r.y + 58 + top, tag,
                    hull ? UIKit.WithAlpha(UIKit.Sea, 0.85f) : new Color(0.55f, 0.4f, 0.18f, 0.9f),
                    hull ? new Color(0.03f, 0.1f, 0.18f) : UIKit.Cream, 10);
            }
            float ty = r.y + top + (card.rebuild ? 86 : 66);
            UIKit.Text(new Rect(r.x + 18 + pad, ty, r.width - 36 - pad * 2f, 50), card.title, touch ? 22 : 20, lit ? UIKit.Gold : UIKit.Cream, true, TextAnchor.MiddleCenter, true);
            UIKit.Line(new Rect(r.x + r.width * 0.5f - 40, ty + 56, 80, 1.5f), UIKit.WithAlpha(UIKit.Gold, 0.6f));
            var descR = new Rect(r.x + 22 + pad, ty + 68, r.width - 44 - pad * 2f, r.yMax - ty - 84 - pad);
            if (!string.IsNullOrEmpty(rarityNote)) descR.height -= 20f;   // keep clear of the rarity line at the bottom
            string words = TouchControls.Words(card.description);
            int size = UIKit.FitSize(words, touch ? 17 : 14, descR.width, descR.height, false, touch ? 13 : 10);
            if (touch) words = UIKit.FitBlock(words, size, descR.width, descR.height);
            UIKit.Text(descR, words, size, UIKit.Cream, false, TextAnchor.UpperCenter, true);
        }

        static void DrawCardBack(Rect r)
        {
            // The same rust-and-copper card as the faces, a thin gold edge inside the copper, and the white skull emblem centred.
            float pad = CardFrame(r, false);
            UIKit.Outline(new Rect(r.x - 3, r.y - 3, r.width + 6, r.height + 6), UIKit.Gold, 2f, 15f);   // the gold border round the whole card
            float gi = pad > 0f ? 20f : 12f;
            UIKit.Outline(new Rect(r.x + gi, r.y + gi, r.width - gi * 2f, r.height - gi * 2f), UIKit.WithAlpha(UIKit.Gold, 0.85f), 1.5f, 5f);
            UIKit.Outline(new Rect(r.x + gi + 5, r.y + gi + 5, r.width - gi * 2f - 10, r.height - gi * 2f - 10), UIKit.WithAlpha(UIKit.Gold, 0.35f), 1f, 4f);

            var art = TrinketIcons.Load("UI", "CardEmblem");
            if (art != null)
            {
                // Fit inside a centred box, keeping the emblem's shape.
                float bw = r.width * 0.5f, bh = r.height * 0.52f;
                float s = Mathf.Min(bw / art.width, bh / art.height);
                float w = art.width * s, h = art.height * s;
                GUI.DrawTexture(new Rect(r.center.x - w * 0.5f, r.center.y - h * 0.5f, w, h), art, ScaleMode.StretchToFill, true);
            }
        }

        /// <summary>The card just taken spins and zooms up into the sky.</summary>
        void DrawPickedCard(UpgradeDirector up, Vector2 size)
        {
            const float duration = 1.1f;
            float t = (Time.unscaledTime - up.LastPickedAt) / duration;
            if (up.LastPicked == null || t < 0f || t >= 1f) return;

            CardLayout(up.LastPickedCount, size, out float cw, out float ch, out float gap, out float x0, out float y);
            var start = new Vector2(x0 + up.LastPickedIndex * (cw + gap) + cw * 0.5f, y - 10f + ch * 0.5f);

            float pop = Mathf.Clamp01(t / 0.14f);
            float f = Mathf.Clamp01((t - 0.12f) / 0.88f);
            float rise = f * f;                                  // slow lift, then it shoots up
            float ease = 1f - (1f - f) * (1f - f);
            var centre = new Vector2(Mathf.Lerp(start.x, size.x * 0.5f, ease * 0.6f),
                                     Mathf.Lerp(start.y, -ch, rise));
            float scale = (1f + 0.14f * Mathf.Sin(pop * Mathf.PI * 0.5f)) * Mathf.Lerp(1f, 0.3f, rise);
            float spin = ease * 900f;                            // two and a half turns about its long axis
            float flip = Mathf.Cos(spin * Mathf.Deg2Rad);
            float tilt = Mathf.Sin(f * Mathf.PI) * 14f;

            // A gold trail where it has been.
            for (int k = 1; k <= 4; k++)
            {
                float fk = Mathf.Max(0f, f - k * 0.05f), rk = fk * fk, ek = 1f - (1f - fk) * (1f - fk);
                var pk = new Vector2(Mathf.Lerp(start.x, size.x * 0.5f, ek * 0.6f), Mathf.Lerp(start.y, -ch, rk));
                float s = 34f * Mathf.Lerp(1f, 0.3f, rk) * (1f - k * 0.18f);
                UIKit.Box(new Rect(pk.x - s, pk.y - s, s * 2f, s * 2f), new Color(1f, 0.82f, 0.35f, 0.22f * f * (1f - k * 0.2f)), s);
            }

            var saved = GUI.matrix;
            float sx = Mathf.Max(Mathf.Abs(flip), 0.03f) * scale;   // never zero: GUI.matrix must stay invertible
            GUI.matrix = saved * Matrix4x4.Translate(centre) * Matrix4x4.Rotate(Quaternion.Euler(0f, 0f, tilt))
                         * Matrix4x4.Scale(new Vector3(sx, scale, 1f)) * Matrix4x4.Translate(-centre);
            var r = new Rect(centre.x - cw * 0.5f, centre.y - ch * 0.5f, cw, ch);
            UIKit.Box(new Rect(r.x - 12, r.y - 12, r.width + 24, r.height + 24), new Color(1f, 0.82f, 0.35f, 0.25f + 0.2f * (1f - f)), 24f);
            if (flip >= 0f) DrawCardFace(r, up.LastPicked, up.LastPickedIndex, true, up.LastPickedRarity);
            else DrawCardBack(r);
            GUI.matrix = saved;
        }

        // ---------- title, haven and results ----------

        /// <summary>The game's name, shown on the title screen.</summary>
        public const string GameTitle = "JACKDAW";

        /// <summary>The title screen shows once per launch; restarts go straight to the haven.</summary>
        static bool titlePassed;

        /// <summary>The tutorial was started from the title screen, so leaving it goes back there.</summary>
        public static bool TutorialFromTitle;
        static bool reopenPlayground;
        public static void ShowTitle() => titlePassed = false;
        /// <summary>The title screen is up.</summary>
        public static bool OnTitle => !titlePassed && !Net.Online;
        /// <summary>Leave the title screen for the haven (the playground's SAIL NOW does this).</summary>
        public static void PassTitle() => titlePassed = true;
        public static void ReturnToTitle() => titlePassed = false;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { titlePassed = false; TutorialFromTitle = false; reopenPlayground = false; typingUntil = -1f; }

        enum HavenTab { Equipment, Shop, Crew, Leaderboard }   // settings live on the title screen
        static HavenTab havenTab;
        bool havenSettings;
        int havenRow;
        bool titleSettings;
        Texture2D titleArt;
        static Texture2D fadeTex;
        bool titleArtLoaded;
        Texture2D titleLogo;
        bool titleLogoLoaded;

        void DrawTitle(RunDirector run, float W, float H)
        {
            if (reopenPlayground) { reopenPlayground = false; titleSettings = false; DebugPanel.EnterPlayground(); }
            if (!titleArtLoaded) { titleArt = Resources.Load<Texture2D>("UI/TitleArt"); titleArtLoaded = true; }
            if (titleArt != null) GUI.DrawTexture(new Rect(0, 0, W, H), titleArt, ScaleMode.ScaleAndCrop);

            // The menu lives in a dark band on the left; the ship and the harbour show on the right.
            // The band fades out smoothly (one stretched texture: no seams between strips).
            float band = Mathf.Clamp(W * 0.4f, 440f, 640f);
            var shade = UIKit.WithAlpha(UIKit.Ink, 0.78f);
            UIKit.Box(new Rect(0, 0, band, H), shade);
            if (fadeTex == null)
            {
                fadeTex = new Texture2D(64, 1, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
                for (int i = 0; i < 64; i++) fadeTex.SetPixel(i, 0, new Color(1f, 1f, 1f, Mathf.SmoothStep(1f, 0f, i / 63f)));
                fadeTex.Apply();
            }
            GUI.DrawTexture(new Rect(band, 0, 220f, H), fadeTex, ScaleMode.StretchToFill, true, 0f, shade, 0f, 0f);

            // One centred column: the logo first (the biggest, brightest thing on screen), then the buttons, all one
            // size, one font and evenly spaced. SET OUT leads by being first and the only crimson one, not by size.
            if (!titleLogoLoaded) { titleLogo = Resources.Load<Texture2D>("UI/TitleLogo"); titleLogoLoaded = true; }
            float colW = Mathf.Min(band - UIKit.Section * 2f, 440f);
            float cx = band * 0.5f;
            float logoW = colW, logoH = 0f;
            if (titleLogo != null)
            {
                float aspect = (float)titleLogo.width / titleLogo.height;
                logoH = Mathf.Min(logoW / aspect, H * 0.36f);
                logoW = logoH * aspect;
            }
            else logoH = 90f;

            const float bw = 300f, bh = 52f;
            const int font = 18;
            float gap = UIKit.Gap * 1.75f;
#if UNITY_WEBGL || UNITY_ANDROID
            int buttons = 3;
#else
            int buttons = 4;
#endif
            if (DebugPanel.DevMode) buttons++;   // PLAYGROUND, only in developer mode
            if (TouchControls.On && titleLogo != null)
            {
                // Four buttons (developer mode) and the logo only just fit a phone's height: the logo gives way.
                float most = H - UIKit.Section * 3.5f - (buttons * bh + (buttons - 1) * gap);
                if (logoH > most) { logoW *= most / logoH; logoH = most; }
            }
            float groupH = logoH + UIKit.Section * 1.5f + buttons * bh + (buttons - 1) * gap;
            float y = Mathf.Max(UIKit.Section, (H - groupH) * 0.5f);

            if (titleLogo != null) GUI.DrawTexture(new Rect(cx - logoW * 0.5f, y, logoW, logoH), titleLogo, ScaleMode.ScaleToFit, true);
            else UIKit.Text(new Rect(cx - colW * 0.5f, y, colW, logoH), GameTitle, 72, UIKit.Gold, true, TextAnchor.MiddleCenter);
            y += logoH + UIKit.Section * 1.5f;

            Rect Next() { var b = new Rect(cx - bw * 0.5f, y, bw, bh); y += bh + gap; return b; }
            // Any other title button leaves the Playground, so its cheats never carry into a voyage or the tutorial.
            bool pgOpen = DebugPanel.Playground || DebugPanel.IsOpen;
            if (UIKit.Button(Next(), "SET OUT", true, font)) { if (pgOpen) DebugPanel.ExitPlayground(); NetSession.Ensure().SaveName(); titlePassed = true; titleSettings = false; havenTab = HavenTab.Equipment; }
            if (UIKit.Button(Next(), "TUTORIAL", false, font)) { if (pgOpen) DebugPanel.ExitPlayground(); NetSession.Ensure().SaveName(); titlePassed = true; titleSettings = false; TutorialFromTitle = true; Tutorial.Begin(run); }
            if (DebugPanel.DevMode && UIKit.Button(Next(), "PLAYGROUND", DebugPanel.Playground, font))
            {
                // A second press closes it again.
                titleSettings = false;
                if (pgOpen) DebugPanel.ExitPlayground(); else DebugPanel.EnterPlayground();
            }
            var setR = Next();
            if (UIKit.Button(setR, "SETTINGS", titleSettings, font)) { titleSettings = !titleSettings; if (titleSettings && pgOpen) DebugPanel.ExitPlayground(); }
            // Until a username has been typed once, a blinking diamond points to where it's set.
            if (GameSettings.NeedsName) GameSettings.HintDiamond(setR.xMax - 40f, setR.center.y, 15f);
#if !UNITY_WEBGL && !UNITY_ANDROID
            if (UIKit.Button(Next(), "QUIT", false, font)) { if (pgOpen) DebugPanel.ExitPlayground(); Application.Quit(); }
#endif

            float devAge = Time.unscaledTime - DebugPanel.DevModeChangedAt;
            if (devAge < 2.5f)
            {
                string dm = DebugPanel.DevMode ? "DEVELOPER MODE ON" : "DEVELOPER MODE OFF";
                float dw = UIKit.TextWidth(dm, 12, true) + 20f;
                UIKit.Pill(cx - dw * 0.5f, y + 4f, dm, UIKit.WithAlpha(DebugPanel.DevMode ? new Color(0.1f, 0.25f, 0.15f) : UIKit.CrimsonDeep, 0.9f * Mathf.Clamp01(2.5f - devAge)), UIKit.Cream, 12);
            }

            if (titleSettings && TouchControls.On) { if (GameSettings.Overlay(new Vector2(W, H))) titleSettings = false; }
            else if (titleSettings)
            {
                // Settings open beside the menu, centred in the space on the right.
                float space = W - band;
                float pw = Mathf.Min(640f, space - UIKit.Section * 2f), ph = Mathf.Min(GameSettings.WindowHeight, H - UIKit.Section * 2f);
                var r = new Rect(band + (space - pw) * 0.5f, H * 0.5f - ph * 0.5f, pw, ph);
                var content = UIKit.Window(r, "SETTINGS", null, null, null, 26);
                GameSettings.Draw(content);
            }
        }

        void DrawHaven(RunDirector run, float W, float H)
        {
            if (TouchControls.On) { DrawHavenTouch(run, W, H); return; }
            UIKit.Dim(new Vector2(W, H), 0.35f);
            float ph = Mathf.Min(760f, H - 32f);
            var r = new Rect(W * 0.5f - 400, H * 0.5f - ph * 0.5f, 800, ph);
            string havenLine = $"Beat {run.havenOpensAfter} targets, then escape into a haven to keep every trinket you find.";
            // A crewmate's sea is as hard as the host's notoriety, not their own: only the host is told a figure.
            if (Notoriety.Level > 0 && !Net.IsClient) havenLine = $"{Notoriety.Label}: the nations fear you. Every voyage is {Mathf.RoundToInt(BalanceConfig.I.notorietyStep * Notoriety.Level * 100f)}% harder.";
            var body = UIKit.Window(r, "SAFE HAVEN", havenLine);

            // Small corner buttons, the same size on both sides.
            const float cbw = 104f, cbh = 30f;
            if (!Net.Online && UIKit.Button(new Rect(r.x + UIKit.Section, r.y + UIKit.Section, cbw, cbh), "BACK", false, 11)) titlePassed = false;
            // Settings as a gear, square, in the right corner.
            var hsR = new Rect(r.xMax - UIKit.Section - cbh - 8f, r.y + UIKit.Section, cbh + 8f, cbh);
            if (UIKit.Button(hsR, "", havenSettings, 11)) havenSettings = !havenSettings;
            var gear = TrinketIcons.Load("UI", "SettingsGear");
            if (gear != null)
            {
                float gs = cbh - 10f;
                var oc = GUI.color; GUI.color = havenSettings ? UIKit.Gold : UIKit.Cream;
                GUI.DrawTexture(new Rect(hsR.center.x - gs * 0.5f, hsR.center.y - gs * 0.5f, gs, gs), gear, ScaleMode.ScaleToFit, true);
                GUI.color = oc;
            }
            if (GameSettings.NeedsName) GameSettings.HintDiamond(hsR.xMax - 8f, hsR.y + 4f, 9f);

            // Tabs: the open one is crimson.
            // The web and phone builds are solo only: no CREW tab (rooms and voice chat).
#if UNITY_WEBGL || UNITY_ANDROID
            HavenTab[] tabIds = { HavenTab.Equipment, HavenTab.Shop, HavenTab.Leaderboard };
            if (havenTab == HavenTab.Crew) havenTab = HavenTab.Equipment;
#else
            HavenTab[] tabIds = { HavenTab.Equipment, HavenTab.Shop, HavenTab.Crew, HavenTab.Leaderboard };
#endif
            const float tw = 160f, th = 36f;
            float tx = r.center.x - (tabIds.Length * tw + (tabIds.Length - 1) * UIKit.Gap) * 0.5f, ty = body.y;
            for (int i = 0; i < tabIds.Length; i++)
            {
                var tr = new Rect(tx + i * (tw + UIKit.Gap), ty, tw, th);
                var id = tabIds[i];
                bool on = havenTab == id;
                string label = id.ToString().ToUpperInvariant();
                if (id == HavenTab.Crew && Net.Online && NetSession.Instance != null) label += $"  {NetSession.Instance.PlayerCount}";
                if (UIKit.Button(tr, label, on, 13)) { havenTab = id; havenRow = 0; }
            }

            const float footer = 96f;
            var content = new Rect(body.x, ty + th + UIKit.Section, body.width, r.yMax - footer - UIKit.Pad - (ty + th + UIKit.Section));
            switch (havenTab)
            {
                case HavenTab.Equipment: DrawEquipment(content); break;
                case HavenTab.Shop: DrawShop(content); break;
                case HavenTab.Leaderboard: Leaderboard.DrawTable(content); break;
                default: DrawCrewTab(content); break;
            }

            // Footer, under an ornament: SET SAIL (the main action) in the middle, what's worn on the right
            // (the tutorial lives on the title screen). Everything sits on one centre line.
            float fy = r.yMax - UIKit.Pad - footer;
            UIKit.Ornament(r.center.x, fy + UIKit.Gap, body.width, 0.7f);
            float midY = fy + UIKit.Gap + (footer - UIKit.Gap) * 0.5f;
            var sail = new Rect(r.center.x - 150, midY - 27, 300, 54);
            var ns = NetSession.Instance;
            if (Net.IsClient)
                UIKit.Text(sail, ns != null && ns.IsConnecting ? "Connecting..." : "Waiting for the host to set sail", 16, UIKit.Muted, true, TextAnchor.MiddleCenter);
            // Not while a room is being opened or joined: the solo voyage would start under the room.
            else if (UIKit.Button(sail, Net.Online ? $"SET SAIL  ·  {ns.PlayerCount} CAPTAIN{(ns.PlayerCount == 1 ? "" : "S")}" : "SET SAIL", true, Net.Online ? 18 : 22,
                         enabled: !(ns != null && ns.Busy))) run.SetSail();


            int worn = Trinkets.Equipped.Count;
            UIKit.Text(new Rect(body.xMax - 160, midY - 12, 160, 24), $"WEARING {worn} / {Trinkets.Slots}", 12, worn > 0 ? UIKit.Gold : UIKit.Muted, true, TextAnchor.MiddleRight);
        }

        /// <summary>A row of goods chips: a coloured gem for each kind and how many (with a + for a haul).
        /// <paramref name="popAt"/>: when each count last went up (unscaled time), so it punches.</summary>
        internal static void DrawGoodsRow(Rect r, int[] counts, bool haul, float[] popAt = null, float emptyAlpha = 1f)
        {
            var all = Hold.All;
            float cw = (r.width - (all.Length - 1) * 8f) / all.Length;
            for (int i = 0; i < all.Length; i++)
            {
                var g = all[i];
                int n = counts != null && i < counts.Length ? counts[i] : 0;
                var cr = new Rect(r.x + i * (cw + 8f), r.y, cw, r.height);
                float ea = n > 0 ? 1f : emptyAlpha;
                UIKit.Box(cr, new Color(1f, 0.86f, 0.76f, n > 0 ? 0.07f : 0.03f * ea), 8f);
                float pop = popAt != null ? Mathf.Clamp01(1f - (Time.unscaledTime - popAt[i]) / 0.35f) : 0f;
                float isz = 22f + 10f * pop;
                DrawGoodsIcon(new Rect(cr.x + 19 - isz * 0.5f, cr.y + cr.height * 0.5f - isz * 0.5f, isz, isz), g, n > 0 ? 1f : 0.35f * ea);
                if (pop > 0f) UIKit.Box(cr, UIKit.WithAlpha(Hold.Colour(g), 0.25f * pop), 8f);
                UIKit.Text(new Rect(cr.x + 36, cr.y + 2, cw - 40, cr.height * 0.55f), haul ? (n > 0 ? "+" + n : "-") : n.ToString(), Mathf.RoundToInt((TouchControls.On ? 18f : 16f) + 8f * pop),
                    n > 0 ? Color.Lerp(Hold.Colour(g), Color.white, pop * 0.6f) : UIKit.WithAlpha(UIKit.Muted, UIKit.Muted.a * ea), true);
                UIKit.Text(new Rect(cr.x + 36, cr.y + cr.height * 0.5f, cw - 40, cr.height * 0.45f), Hold.Name(g).ToUpperInvariant(), 9, UIKit.WithAlpha(UIKit.Muted, UIKit.Muted.a * ea), true);
            }
        }

        /// <summary>A small coloured gem for a kind of goods: a rounded tile with a shine.</summary>
        static void DrawGoodsIcon(Rect r, Goods g, float alpha)
        {
            var tex = TrinketIcons.Load("HudIcons", g.ToString().ToLowerInvariant());
            if (tex != null)
            {
                var old = GUI.color;
                GUI.color = new Color(1f, 1f, 1f, alpha);
                GUI.DrawTexture(r, tex, ScaleMode.ScaleToFit, true);
                GUI.color = old;
                return;
            }
            Color c = Hold.Colour(g);
            float rad = g == Goods.Gold || g == Goods.Gems ? r.width * 0.5f : 4f;
            UIKit.Box(r, UIKit.WithAlpha(Color.Lerp(c, Color.black, 0.45f), alpha), rad);
            UIKit.Box(new Rect(r.x + 2, r.y + 2, r.width - 4, r.height - 4), UIKit.WithAlpha(c, alpha), rad);
            UIKit.Box(new Rect(r.x + 4, r.y + 4, r.width * 0.4f, r.height * 0.28f), new Color(1f, 1f, 1f, 0.45f * alpha), 3f);
        }

        /// <summary>Shop tab: trade goods from the hold for trinkets. The stock changes after every voyage.</summary>
        void DrawShop(Rect c)
        {
            UIKit.Heading(new Rect(c.x, c.y, c.width, 14), "YOUR GOODS");
            var have = new int[Hold.All.Length];
            for (int i = 0; i < have.Length; i++) have[i] = Hold.Count(Hold.All[i]);
            DrawGoodsRow(new Rect(c.x, c.y + 20, c.width, 40), have, false);

            float y = c.y + 76;
            UIKit.Heading(new Rect(c.x, y, c.width - 220, 14), "FOR TRADE");
            UIKit.Text(new Rect(c.x, y - 3, c.width, 20), "new stock after every voyage home", 11, UIKit.Muted, false, TextAnchor.MiddleRight);
            y += 22;
            var stock = Hold.Stock;
            int cols = 3, rows = Mathf.CeilToInt(stock.Count / (float)cols);
            float gap = 12f, cw = (c.width - (cols - 1) * gap) / cols;
            float ch = Mathf.Min(150f, (c.yMax - y - (rows - 1) * gap) / Mathf.Max(1, rows));
            for (int i = 0; i < stock.Count; i++)
            {
                var t = Trinkets.Get(stock[i]);
                if (t == null) continue;
                var cr = new Rect(c.x + (i % cols) * (cw + gap), y + (i / cols) * (ch + gap), cw, ch);
                bool sold = Hold.Sold(t.id), afford = Hold.CanAfford(t);
                Color tier = Trinkets.TierColor(t.tier);
                UIKit.Box(cr, sold ? new Color(0f, 0f, 0f, 0.3f) : new Color(1f, 0.86f, 0.76f, 0.05f), 10f);
                UIKit.Outline(cr, UIKit.WithAlpha(tier, sold ? 0.2f : 0.6f), 1.5f, 10f);
                TrinketIcons.Draw(new Rect(cr.x + 10, cr.y + 10, 40, 40), t, sold);
                UIKit.Text(new Rect(cr.x + 58, cr.y + 8, cw - 66, 18), t.title, 14, sold ? UIKit.Muted : tier, true);
                UIKit.Text(new Rect(cr.x + 58, cr.y + 26, cw - 66, 14), Trinkets.TierName(t.tier).ToUpperInvariant(), 9, UIKit.WithAlpha(tier, 0.8f), true);
                int descSize = UIKit.FitSize(TouchControls.Words(t.description), 11, cw - 20, ch - 92f);
                float descH = Mathf.Min(UIKit.TextHeight(TouchControls.Words(t.description), descSize, cw - 20), ch - 92f);
                UIKit.Text(new Rect(cr.x + 10, cr.y + 54, cw - 20, descH + 2), TouchControls.Words(t.description), descSize, UIKit.Cream, false, TextAnchor.UpperLeft, true);

                // Price chips, then the buy button.
                float px = cr.x + 10, py = cr.yMax - 34;
                foreach (var (g, n) in Hold.Price(t))
                {
                    bool enough = Hold.Count(g) >= n;
                    DrawGoodsIcon(new Rect(px, py + 5, 16, 16), g, sold ? 0.3f : 1f);
                    UIKit.Text(new Rect(px + 19, py, 30, 26), n.ToString(), 13, sold ? UIKit.Muted : enough ? UIKit.Cream : UIKit.Red, true);
                    px += 46f;
                }
                var buy = new Rect(cr.xMax - 74, py, 64, 26);
                if (sold) UIKit.Text(buy, "SOLD", 12, UIKit.Muted, true, TextAnchor.MiddleCenter);
                else if (UIKit.Button(buy, "TRADE", false, 11, afford) && Hold.Buy(t))
                {
                    Sfx.Play(Sfx.Kind.Fanfare, Camera.main ? Camera.main.transform.position : Vector3.zero, 0.5f);
                    RunLog.PostLocal($"Traded for the {t.title}", tier);
                }
            }
        }

        static string ClickWord => TouchControls.On ? "TAP" : "CLICK";

        /// <summary>Equipment tab: the trinkets worn, then the whole collection (unfound ones locked).</summary>
        void DrawEquipment(Rect c)
        {
            // Bags and chests add slots: past 3 the slots go in two rows of 3.
            int slots = Trinkets.Slots;
            UIKit.Heading(new Rect(c.x, c.y, c.width, 14), slots > Trinkets.MaxEquipped ? $"WORN  ·  {slots} SLOTS  ·  {ClickWord} TO TAKE OFF" : $"WORN  ·  {ClickWord} TO TAKE OFF");
            int perRow = Mathf.Min(slots, 3), slotRows = slots > 3 ? 2 : 1;
            float slotH = slotRows > 1 ? 58f : 70f, iconS = slotRows > 1 ? 44f : 52f;
            float sy = c.y + 22, sw = (c.width - (perRow - 1) * 12f) / perRow;
            var equipped = Trinkets.Equipped;
            for (int i = 0; i < slots; i++)
            {
                var sr = new Rect(c.x + (i % perRow) * (sw + 12f), sy + (i / perRow) * (slotH + 8f), sw, slotH);
                var t = i < equipped.Count ? Trinkets.Get(equipped[i]) : null;
                if (t == null)
                {
                    UIKit.Box(sr, new Color(0f, 0f, 0f, 0.3f), 10f);
                    UIKit.Outline(sr, new Color(1f, 1f, 1f, 0.1f), 1f, 10f);
                    UIKit.Text(sr, "empty slot", 12, UIKit.Muted, false, TextAnchor.MiddleCenter);
                    continue;
                }
                bool hover = UIKit.Over(sr);
                UIKit.Box(sr, hover ? UIKit.WithAlpha(UIKit.Crimson, 0.9f) : UIKit.WithAlpha(UIKit.CrimsonDeep, 0.92f), 10f);
                UIKit.Outline(sr, UIKit.WithAlpha(UIKit.Gold, 0.7f), 1.5f, 10f);
                TrinketIcons.Draw(new Rect(sr.x + 10, sr.y + (slotH - iconS) * 0.5f, iconS, iconS), t);
                // Name and effect as one block, centred on the slot's height beside the icon.
                float tx = sr.x + iconS + 20f, tw = sw - iconS - 30f;
                int descSize = UIKit.FitSize(TouchControls.Words(t.description), 11, tw, slotH - 30f);
                float descH = Mathf.Min(UIKit.TextHeight(TouchControls.Words(t.description), descSize, tw), slotH - 30f);
                float blockH = 18f + 2f + descH;
                float by = sr.y + Mathf.Max(2f, (sr.height - blockH) * 0.5f);
                UIKit.Text(new Rect(tx, by, tw, 18), t.title, 14, UIKit.Gold, true);
                UIKit.Text(new Rect(tx, by + 20, tw, descH + 2), TouchControls.Words(t.description), descSize, UIKit.Cream, false, TextAnchor.UpperLeft, true);
                if (UIKit.Tap(sr)) Trinkets.ToggleEquip(t.id);
            }

            float y = sy + slotRows * (slotH + 8f) + 10f;
            var owned = Trinkets.Owned;
            int found = 0;
            foreach (var t in Trinkets.Catalog) if (owned.Contains(t.id)) found++;
            UIKit.Heading(new Rect(c.x, y, c.width - 160, 14), "COLLECTION");
            UIKit.Text(new Rect(c.x, y - 3, c.width, 20), $"found {found} / {Trinkets.Catalog.Count}", 12, UIKit.Muted, false, TextAnchor.MiddleRight);
            y += 22;

            var list = new Rect(c.x, y, c.width, c.yMax - y);
            UIKit.Box(list, new Color(0f, 0f, 0f, 0.3f), 10f);
            // Whole rows page by (wheel or the bar on the right) instead of a GUI scroll view: the crisp
            // text is drawn outside the GUI matrix, and inside a scroll view's clip it landed in the
            // wrong place on big screens (2560x1600 showed it up).
            const int cols = 5;
            const float gap = 10f;
            int rows = Mathf.CeilToInt(Trinkets.Catalog.Count / (float)cols);
            int vis = Mathf.Clamp(Mathf.FloorToInt((list.height - 16f + gap) / (150f + gap)), 1, Mathf.Max(1, rows));
            float cardH = (list.height - 16f - gap * (vis - 1)) / vis;
            float cw = (list.width - 18 - 16 - gap * (cols - 1)) / cols;
            int maxFirst = Mathf.Max(0, rows - vis);
            var ev = Event.current;
            if (ev.type == EventType.ScrollWheel && list.Contains(ev.mousePosition))
            {
                havenRow += ev.delta.y > 0f ? 1 : -1;
                ev.Use();
            }
            if (maxFirst > 0)
            {
                // The bar: click above or below the thumb to page.
                var track = new Rect(list.xMax - 12, list.y + 8, 6, list.height - 16);
                UIKit.Box(track, new Color(1f, 0.86f, 0.76f, 0.06f), 3f);
                float th = track.height * vis / rows;
                float ty0 = track.y + (track.height - th) * (havenRow / (float)maxFirst);
                UIKit.Box(new Rect(track.x, ty0, track.width, th), new Color(1f, 1f, 1f, 0.35f), 3f);
                var hit = new Rect(track.x - 8, track.y, track.width + 16, track.height);
                if (ev.type == EventType.MouseDown && hit.Contains(ev.mousePosition))
                {
                    havenRow += ev.mousePosition.y < ty0 ? -vis : ev.mousePosition.y > ty0 + th ? vis : 0;
                    ev.Use();
                }
            }
            havenRow = Mathf.Clamp(havenRow, 0, maxFirst);
            bool full = equipped.Count >= slots;
            var sorted = Trinkets.ByTier;   // Common at the top, Legendary at the bottom
            for (int i = havenRow * cols; i < sorted.Count && i < (havenRow + vis) * cols; i++)
            {
                var t = sorted[i];
                int row = i / cols - havenRow;
                var cr = new Rect(list.x + 8 + (i % cols) * (cw + gap), list.y + 8 + row * (cardH + gap), cw, cardH);
                int copies = 0;
                foreach (var id in owned) if (id == t.id) copies++;
                bool have = copies > 0, on = Trinkets.IsEquipped(t.id);
                bool hover = have && UIKit.Over(cr);
                Color tier = Trinkets.TierColor(t.tier);

                Color fill = on ? UIKit.WithAlpha(UIKit.CrimsonDeep, 0.92f) : have ? new Color(1f, 0.86f, 0.76f, hover ? 0.1f : 0.05f) : new Color(1f, 0.86f, 0.76f, 0.02f);
                UIKit.Box(cr, fill, 10f);
                if (on) UIKit.Outline(cr, UIKit.WithAlpha(UIKit.Gold, 0.75f), 1.5f, 10f);
                else if (have) UIKit.Outline(cr, UIKit.WithAlpha(tier, hover ? 0.9f : 0.5f), 1.5f, 10f);

                float icon = Mathf.Min(60f, cardH * 0.36f);
                TrinketIcons.Draw(new Rect(cr.x + cw * 0.5f - icon * 0.5f, cr.y + 10, icon, icon), t, !have);
                if (copies > 1) UIKit.Pill(cr.xMax - 8, cr.y + 8, $"×{copies}", new Color(0f, 0f, 0f, 0.55f), UIKit.Cream, 10, true);
                // Tier, name and effect as one block, centred between the icon and the bottom label.
                string name = have ? t.title : "Undiscovered";
                float tw = cw - 16f;
                float nameH = Mathf.Min(UIKit.TextHeight(name, 12, tw, true), 34f);
                float top = cr.y + icon + 14f, bottom = cr.yMax - 22f;
                float descRoom = Mathf.Max(20f, bottom - top - 17f - nameH);
                int descSize = have ? UIKit.FitSize(TouchControls.Words(t.description), 10, tw, descRoom) : 10;
                float descH = have ? Mathf.Min(UIKit.TextHeight(TouchControls.Words(t.description), descSize, tw), descRoom) : 0f;
                float block = 14f + nameH + (have ? 3f + descH : 0f);
                float ty = top + Mathf.Max(0f, (bottom - top - block) * 0.5f);
                UIKit.Text(new Rect(cr.x + 8, ty, tw, 12), Trinkets.TierName(t.tier), 9, have ? tier : UIKit.WithAlpha(tier, 0.5f), true, TextAnchor.MiddleCenter);
                ty += 14f;
                UIKit.Text(new Rect(cr.x + 8, ty, tw, nameH + 2), name, 12, have ? (on ? UIKit.Gold : UIKit.Cream) : UIKit.Muted, true, TextAnchor.UpperCenter, true);
                if (have) UIKit.Text(new Rect(cr.x + 8, ty + nameH + 3f, tw, descH + 2), TouchControls.Words(t.description), descSize, UIKit.Muted, false, TextAnchor.UpperCenter, true);
                string state = !have ? "" : on ? (copies > 1 ? $"WORN ×{Mathf.Min(copies, Trinkets.MaxStack)}" : "WORN") : full && (t.slots == 0 || equipped.Count >= Trinkets.MaxSlots) ? "slots full" : hover || TouchControls.On ? ClickWord + " TO WEAR" : "";
                if (state.Length > 0) UIKit.Text(new Rect(cr.x, cr.yMax - 20, cw, 16), state, 10, on ? UIKit.Gold : UIKit.Muted, true, TextAnchor.MiddleCenter);
                if (have && UIKit.Tap(cr)) Trinkets.ToggleEquip(t.id);
            }
            if (owned.Count == 0)
                UIKit.Text(new Rect(list.x, list.yMax - 34, list.width, 24), "None found yet - beat targets and bring cargo home to find some.", 13, UIKit.Cream, false, TextAnchor.MiddleCenter);
        }

        /// <summary>Crew tab: host or join a room, plus voice chat.</summary>
        void DrawCrewTab(Rect c)
        {
            UIKit.Text(new Rect(c.x, c.y, c.width, 36),
                $"Sail with up to {NetSession.MaxPlayers - 1} friends. Host a room and share its code, or host on your local network and share your IP. " +
                "Everyone keeps their own trinkets.", 13, UIKit.Muted, false, TextAnchor.UpperLeft, true);
            DrawCrew(new Rect(c.x, c.y + 50, c.width, 140));

            float y = c.y + 220;
            UIKit.Heading(new Rect(c.x, y, c.width, 14), "VOICE");
            y += 24;
            var vc = VoiceChat.Instance;
            string voice = vc != null ? PirateVoice.Names[(int)VoiceChat.Preset] : "-";
            if (VoiceChat.OpenMic)
                UIKit.Text(new Rect(c.x, y, 400, 20), "Open mic: just talk to nearby crew", 13, UIKit.Cream);
            else
            {
                UIKit.Key(new Rect(c.x, y, 22, 20), "V");
                UIKit.Text(new Rect(c.x + 30, y, 300, 20), "hold to talk to nearby crew", 13, UIKit.Cream);
            }
            y += 28;
            UIKit.Key(new Rect(c.x, y, 22, 20), "B");
            UIKit.Text(new Rect(c.x + 30, y, 400, 20), $"change your pirate voice  ·  now: {voice}", 13, UIKit.Cream);
        }

        float resultsAt = -1f;

        // ---------- results: count-up, records and the near miss ----------
        const float TileStart = 0.35f, TileStep = 0.22f, TileCount = 0.85f;
        int tilesLanded, stampsPlayed;
        float bestsTakenFor = -2f;
        readonly bool[] bestBroken = new bool[5];
        static readonly string[] BestKeys = { "PirateRun.Best.Time", "PirateRun.Best.Targets", "PirateRun.Best.Sunk", "PirateRun.Best.Level", "PirateRun.Best.Streak" };

        /// <summary>Once per results screen: which of this run's numbers beat the saved personal bests, and save the new ones.
        /// Not in the tutorial or the playground, and nothing counts as a record on a first-ever run (no best saved yet) or at 0.</summary>
        void TakeBests(float[] values)
        {
            if (Mathf.Approximately(bestsTakenFor, resultsAt)) return;
            bestsTakenFor = resultsAt;
            tilesLanded = stampsPlayed = 0;
            bool counts = !Tutorial.Active && !DebugPanel.Playground;
            for (int i = 0; i < values.Length && i < BestKeys.Length; i++)
            {
                bestBroken[i] = false;
                if (!counts) continue;
                bool had = PlayerPrefs.HasKey(BestKeys[i]);
                float old = PlayerPrefs.GetFloat(BestKeys[i], 0f);
                if (values[i] > old && values[i] > 0f)
                {
                    bestBroken[i] = had;
                    PlayerPrefs.SetFloat(BestKeys[i], values[i]);
                }
            }
            if (counts) { PlayerPrefs.Save(); Leaderboard.Refresh(Leaderboard.Kills, 20f); }
        }

        /// <summary>"3 kills from #12", or this run's place if it made the board; null when the board isn't loaded.</summary>
        string NearMiss()
        {
            if (me == null || Tutorial.Active || DebugPanel.Playground || me.Kills <= 0) return null;
            var b = Leaderboard.Kills;
            if (!b.Loaded || b.Top.Count == 0) return null;
            int kills = me.Kills;
            int above = 0;          // other captains ahead of this run
            Leaderboard.Row next = default;
            bool hasNext = false;
            foreach (var row in b.Top)
            {
                if (row.mine) continue;
                if (row.score > kills) { above++; if (!hasNext || row.score < next.score) { next = row; hasNext = true; } }
            }
            int place = above + 1;
            if (place == 1) return "TOP OF THE KILLS BOARD!";
            int gap = Mathf.RoundToInt(next.score) - kills + 1;
            int nextPlace = place - 1;
            if (place > Leaderboard.Size) { gap = Mathf.RoundToInt(b.Top[b.Top.Count - 1].score) - kills + 1; nextPlace = Leaderboard.Size; }
            return $"{gap} kill{(gap == 1 ? "" : "s")} from #{nextPlace}";
        }
        int breaksSounded, revealSig = -2;
        readonly float[] goodsPopAt = new float[6];
        readonly int[] goodsShown = new int[6];
        readonly ResultsReveal reveal = new ResultsReveal();

        void OnDestroy()
        {
            reveal.Stop();
            if (me != null) me.HudLevelFx = false;
        }

        /// <summary>
        /// A trinket breaking in the results list: whole at first, then it shakes, cracks spread across it, it
        /// snaps with a red flash and the two halves fall apart. <paramref name="p"/> is seconds since its break.
        /// </summary>
        void DrawBreaking(Rect row, Trinket t, float p, bool won, int index)
        {
            var icon = new Rect(row.x + 2, row.y, row.height, row.height);
            Color red = UIKit.WithAlpha(UIKit.Red, 0.85f);
            const float crackTime = 0.9f;
            if (p < 0f)
            {
                // Not yet: it looks like any find, so the loss lands when it breaks.
                TrinketIcons.Draw(icon, t);
                TrinketRowText(row, t.title, Trinkets.TierColor(t.tier), TouchControls.Words(t.description), UIKit.Cream, false);
                return;
            }
            if (Event.current.type == EventType.Repaint && p >= crackTime && index >= breaksSounded)
            {
                // The snap: once per trinket.
                breaksSounded = index + 1;
                var cam = Camera.main;
                Vector3 at = cam ? cam.transform.position : Vector3.zero;
                Sfx.Play(Sfx.Kind.Wood, at, 0.7f);
                Sfx.Play(Sfx.Kind.Swivel, at, 0.25f);
            }
            var tex = TrinketIcons.Get(t.id);
            if (p < crackTime)
            {
                float k = p / crackTime;
                var shaken = icon; shaken.x += Mathf.Sin(p * 80f) * 2.5f * k;
                TrinketIcons.Draw(shaken, t);
                DrawCracks(shaken, k, t.id.GetHashCode());
            }
            else
            {
                float q = Mathf.Clamp01((p - crackTime) / 0.8f);
                if (q < 1f && tex != null)
                {
                    // The halves fall apart, tipping and fading.
                    var old = GUI.color; var m = GUI.matrix;
                    GUI.color = new Color(1f, 1f, 1f, 1f - q);
                    for (int side = -1; side <= 1; side += 2)
                    {
                        var half = new Rect(icon.x + (side > 0 ? icon.width * 0.5f : 0f) + side * 10f * q, icon.y + 14f * q * q, icon.width * 0.5f, icon.height);
                        UIKit.RotateAround(side * 35f * q, half.center);
                        GUI.DrawTextureWithTexCoords(half, tex, new Rect(side > 0 ? 0.5f : 0f, 0f, 0.5f, 1f));
                        GUI.matrix = m;
                    }
                    GUI.color = old;
                }
                // What's left: greyed and cracked, the same as it looked flying here from the crate.
                ResultsReveal.DrawRemains(icon, t, q);
                DrawCracks(icon, 1f, t.id.GetHashCode());
                float flash = Mathf.Clamp01(1f - (p - crackTime) / 0.35f);
                if (flash > 0f) UIKit.Box(new Rect(row.x - 4, row.y - 2, row.width + 8, row.height + 4), UIKit.WithAlpha(UIKit.Red, 0.35f * flash), 6f);
            }
            bool broken = p >= crackTime;
            TrinketRowText(row, t.title, broken ? red : Trinkets.TierColor(t.tier),
                broken ? (won ? "BROKEN in the escape" : "LOST with the ship") : TouchControls.Words(t.description), broken ? red : UIKit.Cream, broken);
        }

        /// <summary>A results row's name and its note beside it. The name gets its measured width (long names used to
        /// run under the note), the note starts after it and is cut with "..." at the row's end.</summary>
        static void TrinketRowText(Rect row, string title, Color titleColor, string note, Color noteColor, bool noteBold)
        {
            float tx = row.x + row.height + 10f;
            float tw = Mathf.Min(UIKit.TextWidth(title, 14, true), row.width * 0.45f);
            UIKit.Text(new Rect(tx, row.center.y - 10f, tw + 4f, 20), UIKit.Fit(title, 14, tw + 1f, true), 14, titleColor, true);
            float nx = Mathf.Max(row.x + 196f, tx + tw + 16f);
            float nw = row.xMax - nx;
            if (nw <= 30f) return;
            int ns = UIKit.FitSizeLine(note, 12, nw, noteBold, 10);   // shrink a little before cutting with "..."
            UIKit.Text(new Rect(nx, row.center.y - 10f, nw, 20), UIKit.Fit(note, ns, nw, noteBold), ns, noteColor, noteBold);
        }

        /// <summary>Dark cracks spreading from a point on the icon; <paramref name="k"/> 0-1 is how far they've run. Same pattern at any size.</summary>
        internal static void DrawCracks(Rect r, float k, int seed)
        {
            // Jagged: each crack is a few bent segments, thinning as it runs, with a fork off the middle one.
            float th = Mathf.Max(1f, r.width / 40f);
            var m = GUI.matrix;
            var rng = new System.Random(seed);
            float Rnd() => (float)rng.NextDouble();
            Vector2 c = new Vector2(r.x + r.width * (0.35f + 0.3f * Rnd()), r.y + r.height * (0.3f + 0.3f * Rnd()));
            void Segment(Vector2 from, float ang, float len, float w)
            {
                if (len <= 0.5f) return;
                UIKit.RotateAround(ang, from);
                UIKit.Box(new Rect(from.x, from.y - w * 0.5f, len, w), new Color(0.05f, 0.02f, 0.02f, 0.95f), 0f);
                UIKit.Box(new Rect(from.x, from.y + w * 0.5f, len, Mathf.Max(0.6f, w * 0.4f)), new Color(1f, 0.92f, 0.85f, 0.45f), 0f);
                GUI.matrix = m;
            }
            for (int i = 0; i < 5; i++)
            {
                float ang = i * 72f + Rnd() * 40f;
                float total = r.width * (0.3f + 0.3f * Rnd());
                float run = total * k;   // how far this crack has spread
                Vector2 p = c;
                float w = 1.6f * th;
                for (int s = 0; s < 3 && run > 0f; s++)
                {
                    float segAng = ang + (Rnd() - 0.5f) * 50f;
                    float segLen = total / 3f;
                    float len = Mathf.Min(segLen, run);
                    Segment(p, segAng, len, w);
                    if (s == 1 && run > len * 0.6f) Segment(p + Dir(segAng) * len * 0.5f, segAng + (Rnd() > 0.5f ? 35f : -35f), len * 0.5f * Mathf.Clamp01(run / total), w * 0.6f);
                    p += Dir(segAng) * len;
                    run -= len;
                    w *= 0.7f;
                }
            }
        }

        static Vector2 Dir(float deg) => new Vector2(Mathf.Cos(deg * Mathf.Deg2Rad), Mathf.Sin(deg * Mathf.Deg2Rad));

        void DrawResults(RunDirector run, Vector2 size)
        {
            float W = size.x, H = size.y;
            bool won = run.Phase == RunPhase.Won;
            UIKit.Dim(size, 0.55f);
            // A trinket shattering jolts the whole window.
            var unshaken = GUI.matrix;
            Vector2 jolt = reveal.WindowShake;
            if (jolt != Vector2.zero) GUI.matrix = unshaken * Matrix4x4.Translate(jolt);
            // The reveal plays after every run: any click or Space/Enter skips straight to the end.
            if (reveal.Active)
            {
                var e = Event.current;
                if (e.type == EventType.MouseDown || (e.type == EventType.KeyDown && (e.keyCode == KeyCode.Space || e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter)))
                {
                    reveal.Skip();
                    e.Use();
                }
                else if (TouchControls.On && TouchControls.AnyTap && e.type == EventType.Repaint) reveal.Skip();
            }
            // Taller with a hold to open (the crates row), so the trinket list still fits.
            float ph = Mathf.Min(run.Haul != null ? 720f : 620f, H - UIKit.Section * 2f);
            var r = new Rect(W * 0.5f - 340, H * 0.5f - ph * 0.5f, 680, ph);
            string title = Tutorial.Active ? (won ? "TUTORIAL COMPLETE" : "SUNK - TRY AGAIN") : won ? (run.WarWon ? "VICTORY" : "ESCAPED") : "ALL HANDS LOST";
            string line = won ? (run.WarWon ? "The nations are broken. You sail home a legend of the seas." : null)
                : run.WarWon ? "You won the Great War, then went down in the endless war. Fleet Support is yours." : "Some of the trinkets you found went down with the ship.";
            if (Notoriety.Label != null && !Tutorial.Active) line = line == null ? Notoriety.Label : line + $"   ·   {Notoriety.Label}";
            bool touch = TouchControls.On;
            Rect body;
            if (touch)
            {
                // A phone: the whole screen, the header in two lines at the left.
                r = UIKit.FullPanel(size);
                body = new Rect(r.x + 18f, r.y + 76f, r.width - 36f, r.height - 76f - UIKit.Pad);
                UIKit.Text(new Rect(body.x, r.y + 10f, body.width - 170f, 38f), title, 32, won ? UIKit.Gold : UIKit.Red, true);
                UIKit.Text(new Rect(body.x, r.y + 47f, body.width, 20f), line ?? "Every trinket that held together is yours.", 14, UIKit.Muted);
            }
            else body = UIKit.Window(r, title, line, won ? UIKit.WithAlpha(UIKit.Gold, 0.9f) : UIKit.WithAlpha(UIKit.Red, 0.75f), won ? (Color?)null : UIKit.Red, 38);

            // Stat tiles: each counts up in turn, lands with a note a step higher than the last, and a record
            // gets a NEW BEST stamp slammed on it.
            float[] values = { run.Elapsed, run.MissionsCompleted, run.ShipsSunk, me != null ? me.Level : 0, me != null ? me.BestStreak : 0 };
            string[] labels = { "TIME", "TARGETS BEATEN", "SHIPS SUNK", "LEVEL", "BEST STREAK" };
            TakeBests(values);
            float since = Time.unscaledTime - resultsAt;
            int count = values.Length;
            float tw = (body.width - (count - 1) * UIKit.Gap) / count, ty = body.y, tileH = touch ? 64f : 70f;
            var cam0 = Camera.main;
            Vector3 earAt = cam0 ? cam0.transform.position : Vector3.zero;
            for (int i = 0; i < count; i++)
            {
                var t = new Rect(body.x + i * (tw + UIKit.Gap), ty, tw, tileH);
                float start = TileStart + i * TileStep;
                float k = Mathf.Clamp01((since - start) / TileCount);
                float eased = 1f - Mathf.Pow(1f - k, 3f);
                float landed = since - (start + TileCount);
                if (Event.current.type == EventType.Repaint && landed >= 0f && i >= tilesLanded)
                {
                    tilesLanded = i + 1;
                    Sfx.Play(Sfx.Kind.Loot, earAt, 0.55f, Sfx.Ladder("tiles", 0.85f, 2f));
                }
                bool record = bestBroken[i];
                float pop = landed >= 0f ? 1f + 0.25f * Mathf.Exp(-landed * 10f) : 1f;
                UIKit.Box(t, UIKit.WithAlpha(record && landed >= 0f ? UIKit.GoldDeep : UIKit.CrimsonDeep, 0.55f), 10f);
                UIKit.Outline(t, UIKit.WithAlpha(record && landed >= 0f ? UIKit.Gold : UIKit.Edge, 0.35f + (record && landed >= 0f ? 0.4f : 0f)), 1f, 10f);
                float v = values[i] * eased;
                string shown = i == 0 ? UIKit.Clock(v) : Mathf.RoundToInt(v).ToString();
                UIKit.Juicy(new Vector2(t.center.x, t.y + 24), shown, 26f * pop, record && landed >= 0f ? UIKit.Gold : UIKit.Cream);
                UIKit.Text(new Rect(t.x, t.y + 44, t.width, 16), labels[i], 10, UIKit.Muted, true, TextAnchor.MiddleCenter);
                if (record)
                {
                    // The stamp: slams down big a beat after the number lands, then settles crooked on the corner.
                    float st = landed - 0.2f;
                    if (st >= 0f)
                    {
                        if (Event.current.type == EventType.Repaint && i >= stampsPlayed)
                        {
                            stampsPlayed = i + 1;
                            Sfx.Play(Sfx.Kind.Wood, earAt, 0.7f, 0.8f);
                            Sfx.Play(Sfx.Kind.Fanfare, earAt, 0.3f);
                        }
                        float slam = Mathf.Lerp(2.6f, 1f, Mathf.Clamp01(st / 0.12f)) + 0.12f * Mathf.Exp(-st * 12f) * Mathf.Sin(st * 40f);
                        UIKit.Juicy(new Vector2(t.xMax - 26f, t.y + 4f), "NEW BEST", 15f * slam, UIKit.Gold, Mathf.Clamp01(st * 10f), -14f, UIKit.Crimson);
                    }
                }
            }

            float y = ty + tileH + (touch ? 6f : UIKit.Pad), x = body.x, w = body.width;
            string sub = won ? $"Cargo brought in: {run.CargoDelivered}" +
                               (run.CaptainsTotal > 1 ? $"   ·   captains escaped {run.CaptainsReturned}/{run.CaptainsTotal}" : "")
                             : $"Targets beaten: {run.MissionsCompleted}";
            UIKit.Text(new Rect(x, y, w, 18), sub, 12, UIKit.Muted, false, touch ? TextAnchor.MiddleLeft : TextAnchor.MiddleCenter);
            // How close this run came to the next place on the kills board: the pull toward one more run.
            string near = NearMiss();
            if (near != null && since > TileStart + count * TileStep + TileCount)
                UIKit.Text(touch ? new Rect(x, y, w, 18) : new Rect(x, y + 15, w, 16), near, 12, UIKit.Gold, true, touch ? TextAnchor.MiddleRight : TextAnchor.MiddleCenter);
            y += touch ? 24f : 18 + UIKit.Pad;
            reveal.DrawBackdrop(new Rect(r.x + 6, y - 4, r.width - 12, r.yMax - y - 2));
            // While the crate plays, the empty list fades back; what lands is drawn bright.
            float listA = reveal.Active ? 0.2f : 1f;
            if (won && run.Haul != null)
            {
                UIKit.Heading(new Rect(x, y, w, 14), "THE HOLD IS OPENED  ·  GOODS FOR THE SHOP", UIKit.WithAlpha(UIKit.Gold, listA));
                y += 22;
                // Each kind of goods appears here when it lands from the crate.
                var goodsRect = new Rect(x, y, w, 40);
                reveal.GoodsShown(goodsShown, goodsPopAt);
                var all = Hold.All;
                float cw = (goodsRect.width - (all.Length - 1) * 8f) / all.Length;
                for (int i = 0; i < all.Length; i++)
                {
                    int item = reveal.GoodsItem(all[i]);
                    if (item >= 0) reveal.Target(item, new Rect(goodsRect.x + i * (cw + 8f) + 8f, goodsRect.center.y - 11f, 22f, 22f));
                }
                DrawGoodsRow(goodsRect, goodsShown, true, goodsPopAt, listA);
                y += touch ? 46f : 52f;
            }
            UIKit.Heading(new Rect(x, y, w, 14), "TRINKETS FOUND", UIKit.WithAlpha(UIKit.Gold, listA));
            y += 22;
            var rows = reveal.TrinketItems;
            // The break-chance note goes under the list: its line(s) are kept free, so the list can't run into it
            // (playtest 11: on a long escape list the percentage sat on top of the last rows and the "+n more").
            string chance = null;
            if (run.TrinketsFound.Count + run.TrinketsBroken.Count > 0 && run.BreakChanceApplied > 0.001f)
            {
                chance = won ? $"Break chance {Mathf.RoundToInt(run.BreakChanceApplied * 100f)}% each" : $"About {Mathf.RoundToInt(run.BreakChanceApplied * 100f)}% lost with the ships, the least rare first";
                if (run.EffortSaving > 0.005f) chance += $"   ·   Deep run: -{Mathf.RoundToInt(run.EffortSaving * 100f)}% breakage";
            }
            float chanceH = chance == null ? 0f : Mathf.Max(18f, UIKit.TextHeight(chance, 12, w - 16f)) + 6f;
            float bottom = r.yMax - (won ? 90 : 120) - chanceH;
            // A phone has the list in two columns, and the notes beside SAIL AGAIN.
            int cols = touch ? 2 : 1;
            float rowStep = touch ? 34f : 30f, iconS = touch ? 30f : 26f, listTop = y, colW = (w - (cols - 1) * UIKit.Section) / cols;
            if (touch) bottom = r.yMax - 82f;
            int perCol = Mathf.Max(1, Mathf.FloorToInt((bottom - listTop) / rowStep));
            for (int i = 0; i < rows.Count; i++)
            {
                var item = reveal.Get(rows[i]);
                var t = item.trinket;
                float rx = x, rw = colW;
                if (touch) { rx = x + (i / perCol) * (colW + UIKit.Section); y = listTop + (i % perCol) * rowStep; }
                // This row and a "+n more" line under it must fit; the last row only needs itself.
                if (touch ? i == perCol * cols - 1 && i < rows.Count - 1 : i < rows.Count - 1 ? y + 30 + 22 > bottom : y + 30 > bottom)
                {
                    // The rest fly into the "+n more".
                    var more = new Rect(rx + 8, y, rw, 20);
                    for (int j = i; j < rows.Count; j++) reveal.Target(rows[j], new Rect(more.x, more.y, 20, 20));
                    int landed = 0;
                    for (int j = i; j < rows.Count; j++) if (reveal.Landed(rows[j], out _)) landed++;
                    if (landed > 0) UIKit.Text(more, $"+{landed} more", 12, UIKit.Muted);
                    y += 22;
                    break;
                }
                var iconRect = new Rect(rx + 2, y, iconS, iconS);
                reveal.Target(rows[i], iconRect);
                if (reveal.Landed(rows[i], out float ago))
                {
                    // A flash in its tier's colour (red if it broke) as it lands.
                    float pop = Mathf.Clamp01(1f - ago / 0.4f);
                    if (pop > 0f) UIKit.Box(new Rect(rx - 4, y - 2, rw + 8, rowStep), UIKit.WithAlpha(item.broken ? UIKit.Red : Trinkets.TierColor(t.tier), 0.3f * pop), 6f);
                    if (!item.broken)
                    {
                        TrinketIcons.Draw(iconRect, t);
                        TrinketRowText(new Rect(rx, y, rw, iconS), t.title, Trinkets.TierColor(t.tier), TouchControls.Words(t.description), UIKit.Cream, false);
                    }
                    else DrawBreaking(new Rect(rx, y, rw, iconS), t, 99f, won, -1);   // already broken: the end state, no sound
                }
                y += rowStep;
            }
            if (run.TrinketsFound.Count + run.TrinketsBroken.Count == 0)
                UIKit.Text(new Rect(x + 8, y, w, 20), "None this time - each target beaten finds one.", 12, UIKit.Muted);
            else if (chance != null && !touch)
                // What applied, and how much a deep run saved: in the room kept for it, wrapping if it must.
                UIKit.Text(new Rect(x + 8, y + 2, w - 16, chanceH - 4f), chance, 12, UIKit.Muted, false, TextAnchor.UpperLeft, true);
            if (touch)
            {
                string tip = $"Tip: after {run.havenOpensAfter} targets a haven opens - escape to keep every trinket.";
                string notes = won ? chance : chance == null ? tip : chance + "\n" + tip;
                if (notes != null) UIKit.Text(new Rect(x, r.yMax - 76f, w - 330f, 62f), notes, 13, UIKit.Muted, false, TextAnchor.MiddleLeft, true);
            }
            else if (!won)
                UIKit.Text(new Rect(x, r.yMax - 110, w, 18), $"Tip: after {run.havenOpensAfter} targets a haven opens - escape to keep every trinket.", 12, UIKit.Muted, false, TextAnchor.MiddleCenter);

            var again = new Rect(r.x + r.width * 0.5f - 140, r.yMax - 76, 280, 50);
            if (touch) again = new Rect(r.xMax - 18f - 310f, r.yMax - 74f, 310f, 58f);
            if (Net.IsClient)
            {
                UIKit.Text(again, "Waiting for the host to sail again", 14, UIKit.Muted, true, TextAnchor.MiddleCenter);
                if (UIKit.Button(new Rect(r.xMax - 112, r.yMax - 64, 92, 28), "LEAVE", false, 12)) NetSession.Instance.Leave();
            }
            else if (Tutorial.Active)
            {
                if (UIKit.Button(again, TutorialFromTitle ? "BACK TO THE TITLE" : "BACK TO THE HAVEN", true, 18)) Tutorial.Quit();
            }
            else if (DebugPanel.Playground && !Net.Online)
            {
                // Playtest 11: the playground goes back to the title with its panel open, to pick the next test.
                if (UIKit.Button(again, "BACK TO PLAYGROUND", true, 18)) { titlePassed = false; reopenPlayground = true; run.Restart(); }
            }
            else if (UIKit.Button(again, "SAIL AGAIN", true, 18)) run.Restart();

            // The crate and everything rising out of it, over the window.
            reveal.Draw(r);
            GUI.matrix = unshaken;
        }
    
        // ---------- multiplayer ----------

        static GUIStyle fieldStyle;
        const string FieldName = "PirateRun.TextField";
        static float typingUntil = -1f;

        /// <summary>
        /// A name or address box is focused and on screen right now. Keys like V (push to talk) are
        /// ignored only then. (IMGUI keeps focus on the last box clicked even after it's gone, which
        /// used to mute anyone who had typed a room code.)
        /// </summary>
        public static bool Typing => Time.unscaledTime < typingUntil;

        /// <summary>A text box drawn at screen resolution (the haven's join box, Settings > User's name).</summary>
        static TouchScreenKeyboard phoneKeys;
        static float phoneKeysAt;

        /// <summary>A text box on a phone: a tap brings up the phone's own keyboard (IMGUI's box gets no touches).</summary>
        static string PhoneField(Rect r, string value, int max)
        {
            value ??= "";
            if (UIKit.Tap(r))
            {
                phoneKeys = TouchScreenKeyboard.Open(value, TouchScreenKeyboardType.Default, false, false, false, false, "", max);
                phoneKeysAt = Time.unscaledTime;
            }
            if (phoneKeys != null && Event.current.type == EventType.Repaint)
            {
                var status = phoneKeys.status;
                // Backing out of the keyboard keeps what was typed so far: its own text goes back to the old one.
                if (status != TouchScreenKeyboard.Status.Canceled && phoneKeys.text != null) value = phoneKeys.text;
                // It takes a moment to come up, and only then does its state mean anything.
                if (status != TouchScreenKeyboard.Status.Visible && Time.unscaledTime - phoneKeysAt > 0.5f) phoneKeys = null;
                else typingUntil = Time.unscaledTime + 0.25f;
            }
            if (value.Length > max) value = value.Substring(0, max);
            UIKit.Text(new Rect(r.x + 12f, r.y, r.width - 24f, r.height), value + (phoneKeys != null ? "|" : ""), 18, UIKit.Cream);
            return value;
        }

        public static string Field(Rect r, string value, int max)
        {
            if (fieldStyle == null)
            {
                fieldStyle = UIKit.Style(14, false, TextAnchor.MiddleLeft);
                UIKit.SetColor(fieldStyle, UIKit.Cream);
            }
            UIKit.Box(r, new Color(0f, 0f, 0f, 0.45f), 6f);
            UIKit.Outline(r, UIKit.WithAlpha(UIKit.Edge, 0.5f), 1f, 6f);
            if (TouchControls.On && TouchScreenKeyboard.isSupported) return PhoneField(r, value, max);
            // Drawn at screen resolution, like UIKit.Text, so the typing isn't stretched and blurry.
            float k = UIKit.Scale;
            int pad = Mathf.RoundToInt(10f * k);
            fieldStyle.fontSize = Mathf.Max(1, Mathf.RoundToInt((TouchControls.On ? 18f : 14f) * k));
            fieldStyle.padding = new RectOffset(pad, pad, 0, 0);
            var m = GUI.matrix;
            GUI.matrix = m * Matrix4x4.Scale(new Vector3(1f / k, 1f / k, 1f));
            GUI.SetNextControlName(FieldName);
            string result = GUI.TextField(new Rect(r.x * k, r.y * k, r.width * k, r.height * k), value ?? "", max, fieldStyle);
            GUI.matrix = m;
            if (GUI.GetNameOfFocusedControl() == FieldName) typingUntil = Time.unscaledTime + 0.25f;
            return result;
        }

        /// <summary>
        /// Haven: play with friends. Host a room (Relay: friends type a short code) or host on the LAN
        /// (friends type your IP); join with whichever they give you.
        /// </summary>
        void DrawCrew(Rect r)
        {
            var ns = NetSession.Ensure();
            UIKit.Heading(new Rect(r.x, r.y, r.width, 14), "CREW");
            float y = r.y + 22;
            if (!Net.Online)
            {
                bool busy = ns.Busy;
                // The name is set in Settings > User, for rooms and solo runs alike.
                UIKit.Text(new Rect(r.x, y, 50, 30), "Name", 12, UIKit.Muted);
                UIKit.Text(new Rect(r.x + 44, y, 170, 30), UIKit.Fit(ns.playerName, 14, 170f, true), 14, UIKit.Cream, true, TextAnchor.MiddleLeft);
                if (UIKit.Button(new Rect(r.x + 226, y, 150, 30), "HOST ROOM", true, 13, !busy)) ns.HostRoom();
                if (UIKit.Button(new Rect(r.x + 386, y, 120, 30), "HOST LAN", false, 12, !busy)) ns.Host();
                y += 38;
                UIKit.Text(new Rect(r.x, y, 50, 30), "Join", 12, UIKit.Muted);
                ns.address = Field(new Rect(r.x + 44, y, 332, 30), ns.address, 64);
                bool enter = Event.current.type == EventType.KeyDown && (Event.current.keyCode == KeyCode.Return || Event.current.keyCode == KeyCode.KeypadEnter);
                if (UIKit.Button(new Rect(r.x + 386, y, 120, 30), "JOIN", false, 13, !busy) || (enter && !busy)) ns.JoinAny(ns.address);
                string hint = string.IsNullOrEmpty(NetSession.Status)
                    ? $"Up to {NetSession.MaxPlayers} captains. Type a room code, or an IP for a LAN game. Join before the host sets sail."
                    : NetSession.Status;
                UIKit.Text(new Rect(r.x, y + 38, r.width, 18), hint, 12, string.IsNullOrEmpty(NetSession.Status) ? UIKit.Muted : UIKit.Cream, false, TextAnchor.MiddleLeft, true);
                return;
            }

            // Hosting a room: the code, big, with a copy button.
            if (!string.IsNullOrEmpty(NetSession.RoomCode))
            {
                var box = new Rect(r.x, y, 300, 30);
                UIKit.Box(box, new Color(0f, 0f, 0f, 0.45f), 6f);
                UIKit.Text(new Rect(box.x + 12, box.y, 90, 30), "ROOM CODE", 11, UIKit.Muted, true);
                UIKit.Text(new Rect(box.x + 100, box.y, 140, 30), NetSession.RoomCode, 20, UIKit.Gold, true);
                if (UIKit.Button(new Rect(box.xMax - 64, box.y + 4, 56, 22), copiedAt > Time.unscaledTime - 1.5f ? "COPIED" : "COPY", false, 10))
                {
                    GUIUtility.systemCopyBuffer = NetSession.RoomCode;
                    copiedAt = Time.unscaledTime;
                }
                y += 38;
            }

            float x = r.x;
            foreach (var m in ns.Roster)
            {
                string label = m.name + (m.slot == 0 ? "  (host)" : "");
                float pw = UIKit.TextWidth(label, 12, true) + 30f;
                var pill = new Rect(x, y, pw, 28);
                UIKit.Box(pill, new Color(1f, 0.86f, 0.76f, 0.06f), 14f);
                UIKit.Box(new Rect(pill.x + 9, pill.y + 9, 10, 10), NetSession.FlagOf(m.slot), 5f);
                UIKit.Text(new Rect(pill.x + 24, pill.y, pw - 24, 28), label, 12, UIKit.Cream, true);
                x += pw + 8;
            }
            if (ns.Roster.Count == 0) UIKit.Text(new Rect(x, y, 300, 28), "...", 12, UIKit.Muted);
            if (UIKit.Button(new Rect(r.xMax - 92, r.y + 22, 92, 28), "LEAVE", false, 12)) ns.Leave();
            if (string.IsNullOrEmpty(NetSession.RoomCode))
                UIKit.Text(new Rect(r.x, y + 36, r.width, 18), NetSession.Status, 12, UIKit.Muted, false, TextAnchor.MiddleLeft, true);
        }

        float copiedAt = -99f;

        /// <summary>Names over the other captains' ships.</summary>
        /// <summary>A pill while you talk, and a short note when you change voice.</summary>
        void DrawVoice(float W, float H, bool haven = false)
        {
            var vc = VoiceChat.Instance;
            if (vc == null) return;
            // Over the trim line and BOOST; over the spectate card when there is one.
            float pillY = H - 160f;
            if (shipCam != null && shipCam.spectating != null) pillY = Mathf.Min(pillY, H - 132f - UIKit.Gap - 24f);
            if (haven && !vc.Talking)
            {
                string how = VoiceChat.OpenMic ? "open mic: just talk to nearby crew" : "hold V to talk to nearby crew";
                string hint = $"Voice: {PirateVoice.Names[(int)VoiceChat.Preset]}   ·   {how}   ·   B changes your voice   ·   push to talk / open mic in Settings";
                UIKit.Text(new Rect(0, 2f, W, 14f), hint, 11, UIKit.Muted, false, TextAnchor.MiddleCenter);
            }
            if (vc.Talking)
            {
                string t = "SPEAKING  ·  " + PirateVoice.Names[(int)VoiceChat.Preset].ToUpperInvariant() + (Net.Online ? "" : "  (only you hear this)");
                float w = UIKit.TextWidth(t, 11, true) + 34f;
                float pulse = 0.6f + 0.4f * Mathf.Sin(Time.unscaledTime * 12f);
                var r = new Rect(W * 0.5f - w * 0.5f, pillY, w, 24f);
                UIKit.Box(r, UIKit.WithAlpha(UIKit.CrimsonDeep, 0.9f), 12f);
                UIKit.Box(new Rect(r.x + 10, r.y + 8, 8, 8), UIKit.WithAlpha(UIKit.Gold, pulse), 4f);
                UIKit.Text(new Rect(r.x + 24, r.y, r.width - 28, r.height), t, 11, UIKit.Gold, true, TextAnchor.MiddleCenter);
            }
            float age = Time.unscaledTime - VoiceChat.LastNoteAt;
            if (age < 2.5f && !string.IsNullOrEmpty(VoiceChat.LastNote))
            {
                string t = VoiceChat.LastNote + (VoiceChat.OpenMic ? "   (open mic, B to change)" : "   (hold V to talk, B to change)");
                float w = UIKit.TextWidth(t, 12, true) + 24f;
                float a = Mathf.Clamp01((2.5f - age) * 2f);
                var r = new Rect(W * 0.5f - w * 0.5f, pillY - 32f, w, 24f);
                UIKit.Box(r, UIKit.WithAlpha(UIKit.Ink, 0.75f * a), 12f);
                UIKit.Text(r, t, 12, UIKit.WithAlpha(UIKit.Cream, a), true, TextAnchor.MiddleCenter);
            }
        }

        void DrawCrewTags()
        {
            if (!Net.Online || cam == null) return;
            foreach (var c in Captain.All)
            {
                if (c == null || c.IsLocal || string.IsNullOrEmpty(c.displayName)) continue;
                // Just over the captain's hat, not the masthead.
                Vector3 head = c.Builder && c.Builder.Captain ? c.Builder.Captain.position + Vector3.up * 3.2f : c.transform.position + Vector3.up * 10f;
                var sp = UIKit.WorldToUI(cam, head);
                if (sp.z < 0f) continue;
                // Who's talking shows in the crew list (top left), not here.
                string text = c.IsSunk ? c.displayName + " (sunk)" : c.displayName;
                float w = UIKit.TextWidth(text, 12, true) + 16f;
                var r = new Rect(sp.x - w * 0.5f, sp.y - 11, w, 22);
                UIKit.Box(r, UIKit.WithAlpha(UIKit.Ink, 0.6f), 11f);
                UIKit.Text(r, text, 12, c.IsSunk ? UIKit.Muted : UIKit.Cream, true, TextAnchor.MiddleCenter);
            }
        }

        /// <summary>
        /// Top left, under the level card: every crewmate with signal bars for how well you can hear
        /// them on voice (three bars well in range, none out of earshot) and a speaker icon while they talk.
        /// </summary>
        void DrawCrewList(float y)
        {
            if (!Net.Online || me == null) return;
            foreach (var c in Captain.All)
            {
                if (c == null || c == me) continue;
                string name = string.IsNullOrEmpty(c.displayName) ? "Crewmate" : c.displayName;
                if (c.IsSunk) name += "  (sunk)"; else if (c.Escaped) name += "  (home)";
                bool talking = VoiceChat.IsSpeaking(c);
                int bars = VoiceChat.Signal(c);
                var r = new Rect(16, y, 240, 26);
                UIKit.Box(r, talking ? UIKit.WithAlpha(UIKit.CrimsonDeep, 0.9f) : UIKit.WithAlpha(UIKit.Ink, 0.7f), 8f);
                Color flag = c.Builder ? c.Builder.flagColor : UIKit.Sea;
                flag.a = 1f;
                UIKit.Box(new Rect(r.x + 8, r.y + 8, 10, 10), flag, 3f);
                // Speaker icon while they talk: a cone with sound waves.
                float sx = r.x + 24;
                if (talking)
                {
                    float pulse = 0.6f + 0.4f * Mathf.Sin(Time.unscaledTime * 12f);
                    var col = UIKit.WithAlpha(UIKit.Gold, pulse);
                    UIKit.Box(new Rect(sx, r.y + 10, 4, 6), col, 1f);
                    UIKit.Box(new Rect(sx + 3, r.y + 7, 4, 12), col, 1f);
                    UIKit.Box(new Rect(sx + 9, r.y + 10, 2, 6), col, 1f);
                    UIKit.Box(new Rect(sx + 13, r.y + 8, 2, 10), col, 1f);
                    sx += 20;
                }
                UIKit.Text(new Rect(sx, r.y, r.xMax - 44 - sx, r.height), name, 12, c.IsSunk ? UIKit.Muted : talking ? UIKit.Gold : UIKit.Cream, true);
                // Signal bars: three rising sticks, lit up to the strength.
                Color on = bars >= 3 ? UIKit.Green : bars == 2 ? new Color(1f, 0.8f, 0.3f) : UIKit.Red;
                for (int i = 0; i < 3; i++)
                {
                    float h = 6f + i * 4f;
                    var b = new Rect(r.xMax - 34 + i * 8, r.yMax - 6 - h, 5, h);
                    UIKit.Box(b, i < bars ? on : new Color(1f, 1f, 1f, 0.15f), 1.5f);
                }
                if (bars == 0) UIKit.Text(new Rect(r.xMax - 40, r.y, 32, r.height), "×", 14, UIKit.Red, true, TextAnchor.MiddleCenter);
                y += 30;
            }
        }
}
}
