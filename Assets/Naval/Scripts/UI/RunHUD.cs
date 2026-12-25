using System.Collections.Generic;
using UnityEngine;

namespace Naval
{
    /// <summary>
    /// The roguelike run's UI: objective card and markers, captain (level/XP) and cargo cards, message feed,
    /// sail-trim meter, upgrade card pick, the haven (trinkets) screen and the results screen.
    /// </summary>
    public class RunHUD : MonoBehaviour
    {
        Camera cam;
        Captain me;
        SailingSkill skill;
        float shownXP;
        int lastLevel = -1;

        void Start()
        {
            cam = GetComponent<Camera>() ? GetComponent<Camera>() : Camera.main;
        }

        void FindMe()
        {
            if (me != null) return;
            foreach (var c in Captain.All)
                if (c.GetComponent<PlayerShipInput>()) { me = c; skill = c.GetComponent<SailingSkill>(); return; }
        }

        void Update()
        {
            if (me == null) return;
            // The XP bar fills smoothly; it empties instantly on a level up.
            float target = me.XPToNext > 0f ? me.XP / me.XPToNext : 0f;
            if (me.Level != lastLevel) { shownXP = 0f; lastLevel = me.Level; }
            shownXP = Mathf.MoveTowards(shownXP, target, Time.unscaledDeltaTime * 1.5f);
        }

        void OnGUI()
        {
            var run = RunDirector.Instance;
            if (run == null) return;
            FindMe();
            var size = UIKit.Begin();
            float W = size.x, H = size.y;

            if (run.Phase == RunPhase.Haven) { DrawHaven(run, W, H); DrawVoice(W, H, true); return; }
            if (run.Phase == RunPhase.Won || run.Phase == RunPhase.Lost) { DrawResults(run, size); return; }

            DrawMarkers(run, W, H);
            DrawCrewTags();
            DrawObjective(run, W);
            if (me != null)
            {
                DrawCaptain(W);
                DrawCargo(run, W);
                if (!me.IsSunk) DrawTrim(W, H);
            }
            DrawFeed(W);
            DrawVoice(W, H);

            var up = UpgradeDirector.Instance;
            if (up != null && up.Choosing) DrawCards(up, size);
            if (up != null) DrawPickedCard(up, size);
        }

        // ---------- in-run ----------

        string lastObjective = "";
        float objectiveShownAt = -99f;

        /// <summary>
        /// Top centre: the countdown to the next upgrade moment. The objective only shows for a few seconds
        /// when it changes (the markers keep pointing the way); warnings show while they matter.
        /// </summary>
        void DrawObjective(RunDirector run, float W)
        {
            float y = 16f;
            var up = UpgradeDirector.Instance;
            if (up != null && up.Running)
            {
                string t = UIKit.Clock(up.TimeToNext);
                float w = 150f;
                var r = new Rect(W * 0.5f - w * 0.5f, y, w, 46);
                UIKit.Panel(r, null, 10f, UIKit.InkSoft);
                UIKit.Text(new Rect(r.x, r.y + 5, r.width, 12), "NEXT UPGRADE", 10, UIKit.Gold, true, TextAnchor.MiddleCenter);
                bool soon = up.TimeToNext < 5f;
                UIKit.Text(new Rect(r.x, r.y + 18, r.width, 24), t, 20, soon ? UIKit.Gold : UIKit.Cream, true, TextAnchor.MiddleCenter);
                y = r.yMax + 6;
            }

            if (run.PursuersLeft > 0)
            {
                string text = $"{run.PursuersLeft} {run.PursuerName.ToUpper()} ON YOUR TAIL" + (run.HavenLocked ? "  ·  HAVEN LOCKED" : "");
                float pw = UIKit.TextWidth(text, 11, true) + 16f;
                UIKit.Pill(W * 0.5f - pw * 0.5f, y, text, UIKit.WithAlpha(UIKit.Red, 0.9f), Color.white, 11);
                y += 27;
            }

            // The objective, briefly, whenever it changes.
            if (run.Objective != lastObjective) { lastObjective = run.Objective; objectiveShownAt = Time.unscaledTime; }
            float age = Time.unscaledTime - objectiveShownAt;
            if (age < 5f && !string.IsNullOrEmpty(run.Objective))
            {
                float a = Mathf.Clamp01(5f - age) * Mathf.Clamp01(age * 4f);
                UIKit.Text(new Rect(0, y + 4, W, 26), run.Objective, 18, UIKit.WithAlpha(UIKit.Cream, a), true, TextAnchor.MiddleCenter);
            }
        }

        /// <summary>Top left: level, XP bar and XP needed.</summary>
        void DrawCaptain(float W)
        {
            var r = new Rect(16, 16, 240, 46);
            UIKit.Panel(r, null, 10f, UIKit.InkSoft);
            var ink = new Color(0.2f, 0.12f, 0.03f);
            var badge = new Rect(r.x + 8, r.y + 7, 32, 32);
            UIKit.Box(badge, UIKit.Gold, 16f);
            var num = UIKit.Style(16, true, TextAnchor.MiddleCenter);
            num.normal.textColor = ink;
            GUI.Label(badge, me.Level.ToString(), num);

            float x = badge.xMax + 10, w = r.xMax - 12 - x;
            UIKit.Bar(new Rect(x, r.y + 12, w, 8), shownXP, UIKit.Gold);
            UIKit.Text(new Rect(x, r.y + 24, w, 14), $"{Mathf.FloorToInt(me.XP)} / {Mathf.RoundToInt(me.XPToNext)} XP", 11, UIKit.Muted);
            if (me.PendingLevels > 0)
                UIKit.Text(new Rect(x, r.y + 24, w, 14), $"+{me.PendingLevels} ready", 11, UIKit.Gold, true, TextAnchor.MiddleRight);
        }

        /// <summary>Top right: cargo as a fraction.</summary>
        void DrawCargo(RunDirector run, float W)
        {
            string text = $"CARGO  {me.Cargo} / {me.Capacity}";
            float w = UIKit.TextWidth(text, 15, true) + 28f;
            var r = new Rect(W - 16 - w, 16, w, 34);
            bool full = me.Cargo >= me.Capacity;
            UIKit.Panel(r, full ? UIKit.WithAlpha(UIKit.Gold, 0.9f) : null, 10f, UIKit.InkSoft);
            UIKit.Text(r, text, 15, full ? UIKit.Gold : UIKit.Cream, true, TextAnchor.MiddleCenter);

            // How far off escape is.
            int left = run.TargetsToHaven;
            string haven = run.HavenOpen ? (run.HavenLocked ? "HAVEN LOCKED" : "HAVEN OPEN") : $"HAVEN IN {left} TARGET{(left == 1 ? "" : "S")}";
            Color hc = run.HavenOpen ? (run.HavenLocked ? UIKit.Red : UIKit.Green) : UIKit.Muted;
            UIKit.Text(new Rect(r.x - 60, r.yMax + 4, r.width + 60, 16), haven, 11, hc, true, TextAnchor.MiddleRight);
        }

        /// <summary>The target (gold) and, once it's open, the haven (green).</summary>
        void DrawMarkers(RunDirector run, float W, float H)
        {
            if (cam == null || me == null) return;
            bool objectiveIsHaven = (run.ObjectivePoint - run.HavenPoint).sqrMagnitude < 1f;
            if (run.HasObjectivePoint)
            {
                string name = objectiveIsHaven ? (run.HavenLocked ? "HAVEN (LOCKED)" : "HAVEN") : run.BetweenMissions ? "LOOT" : run.EncounterType switch
                {
                    Encounter.Convoy => "CONVOY",
                    Encounter.Fleet => "FLEET",
                    _ => "FORT",
                };
                Marker(run.ObjectivePoint, objectiveIsHaven ? UIKit.Green : UIKit.Gold, name, true, W, H);
            }
            string haven = run.HavenLocked ? "HAVEN (LOCKED)" : "HAVEN";
            if (run.ShowHavenMarker && !(run.HasObjectivePoint && objectiveIsHaven))
                Marker(run.HavenPoint, run.HavenLocked ? UIKit.Muted : UIKit.Green, haven, false, W, H);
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
            const float m = 48f;
            float top = 120f, bottom = 190f;
            bool off = behind || p.x < m || p.x > W - m || p.y < top || p.y > H - bottom;
            float alpha = primary ? 1f : 0.8f;
            float s = primary ? 1f : 0.8f;

            if (off)
            {
                Vector2 c = new(W * 0.5f, (top + H - bottom) * 0.5f);
                Vector2 d = p - c;
                if (behind) d = -d;
                if (d.sqrMagnitude < 1f) d = Vector2.up;
                d.Normalize();
                float hx = W * 0.5f - m, hy = (H - bottom - top) * 0.5f;
                float t = Mathf.Min(hx / Mathf.Max(0.001f, Mathf.Abs(d.x)), hy / Mathf.Max(0.001f, Mathf.Abs(d.y)));
                p = c + d * t;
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
            UIKit.Box(lr, new Color(0.05f, 0.06f, 0.08f, 0.7f * alpha), 9f);
            UIKit.Text(lr, label, 11, UIKit.WithAlpha(color, alpha), true, TextAnchor.MiddleCenter);
        }

        void DrawFeed(float W)
        {
            float y = 76f; // below the cargo panel and the haven status
            int shown = 0;
            for (int i = RunLog.Entries.Count - 1; i >= 0 && shown < 6; i--)
            {
                var e = RunLog.Entries[i];
                float age = Time.unscaledTime - e.time;
                if (age > 6f) continue;
                float a = Mathf.Clamp01(6f - age) * Mathf.Clamp01(age * 6f + 0.3f);
                float slide = Mathf.Clamp01(1f - age * 5f) * 30f;
                float tw = Mathf.Min(UIKit.TextWidth(e.text, 13, true), W * 0.4f);
                var r = new Rect(W - 16 - tw - 24 + slide, y, tw + 24, 24);
                UIKit.Box(r, new Color(0.05f, 0.06f, 0.08f, 0.72f * a), 6f);
                UIKit.Box(new Rect(r.x, r.y + 4, 3, r.height - 8), UIKit.WithAlpha(e.color, a), 1.5f);
                UIKit.Text(new Rect(r.x + 12, r.y, r.width - 16, r.height), e.text, 13, UIKit.WithAlpha(e.color, a), true);
                y += 28;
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
            float cx = W * 0.5f, y = H - 74f;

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
                UIKit.Key(new Rect(cx - 30, y - 28, 60, 24), "SPACE");
                UIKit.Text(new Rect(0, y - 2, W, 18), "the wind is in the sails - trim now", 12, UIKit.Cream, true, TextAnchor.MiddleCenter);
            }
            else if (skill.GoodTrims == 0 && skill.CanTrim && me.Level <= 2 && skill.Gust <= 0f)
                UIKit.Text(new Rect(0, y - 2, W, 18), "Wait for a gust to fill the sails, then press Space", 12, UIKit.WithAlpha(UIKit.Muted, 0.8f), false, TextAnchor.MiddleCenter);

            if (skill.BoostRemaining > 0f && skill.LastTrimResult != "LUFFED")
                UIKit.Pill(cx - 42, H - 44, $"BOOST  {skill.BoostRemaining:0.0}s", UIKit.Gold, new Color(0.2f, 0.12f, 0.03f), 11);
        }

        static void CardLayout(int n, Vector2 size, out float cw, out float ch, out float gap, out float x0, out float y)
        {
            cw = n > 3 ? 220f : 250f; ch = 290f; gap = n > 3 ? 20f : 28f;
            y = size.y * 0.5f - ch * 0.5f + 30f;
            x0 = size.x * 0.5f - (n * cw + (n - 1) * gap) * 0.5f;
        }

        void DrawCards(UpgradeDirector up, Vector2 size)
        {
            float W = size.x;
            UIKit.Dim(size, 0.6f);
            int left = up.Chooser ? up.Chooser.PendingLevels : 0;
            int n = up.Offer.Count;
            CardLayout(n, size, out float cw, out float ch, out float gap, out float x0, out float y);
            UIKit.Text(new Rect(0, y - 120, W, 52), "LEVEL UP", 44, UIKit.Gold, true, TextAnchor.MiddleCenter);
            UIKit.Text(new Rect(0, y - 70, W, 24), "Choose an upgrade for your ship", 16, UIKit.Cream, false, TextAnchor.MiddleCenter);
            string keys = n > 3 ? "1 / 2 / 3 / 4" : "1 / 2 / 3";
            string sub = $"{left} to pick   ·   click or press {keys}   ·   auto-pick in {up.AutoPickRemaining:0}s";
            UIKit.Text(new Rect(0, y - 44, W, 20), sub, 12, UIKit.Muted, false, TextAnchor.MiddleCenter);

            // Every card looks the same: the roll may lean on the captain's situation,
            // but that is never shown. Reading the cards is the player's job.
            for (int i = 0; i < n; i++)
            {
                var hit = new Rect(x0 + i * (cw + gap), y, cw, ch);
                bool hover = hit.Contains(Event.current.mousePosition);
                var r = hover ? new Rect(hit.x, hit.y - 10, hit.width, hit.height) : hit;
                if (hover) UIKit.Box(new Rect(r.x - 6, r.y - 6, r.width + 12, r.height + 12), new Color(1f, 0.8f, 0.3f, 0.12f), 18f);
                DrawCardFace(r, up.Offer[i], i, hover);
                if (GUI.Button(hit, GUIContent.none, GUIStyle.none)) up.Pick(i);
            }
        }

        static void DrawCardFace(Rect r, UpgradeCard card, int i, bool lit)
        {
            UIKit.Panel(r, lit ? UIKit.Gold : UIKit.Edge, 14f, new Color(0.09f, 0.08f, 0.07f, 0.97f));
            // Inner border, like a printed card.
            UIKit.Outline(new Rect(r.x + 7, r.y + 7, r.width - 14, r.height - 14), new Color(UIKit.Edge.r, UIKit.Edge.g, UIKit.Edge.b, 0.25f), 1f, 9f);

            UIKit.Key(new Rect(r.x + r.width * 0.5f - 14, r.y + 20, 28, 28), (i + 1).ToString());
            if (card.rebuild)
            {
                // Tag cards that change the ship itself.
                bool hull = card.id == "hull";
                string tag = hull ? "NEW HULL" : "NEW GEAR";
                float pw = UIKit.TextWidth(tag, 10, true) + 16f;
                UIKit.Pill(r.x + (r.width - pw) * 0.5f, r.y + 58, tag,
                    hull ? UIKit.WithAlpha(UIKit.Sea, 0.85f) : new Color(0.55f, 0.4f, 0.18f, 0.9f),
                    hull ? new Color(0.03f, 0.1f, 0.18f) : UIKit.Cream, 10);
            }
            float ty = r.y + (card.rebuild ? 86 : 66);
            UIKit.Text(new Rect(r.x + 18, ty, r.width - 36, 50), card.title, 20, lit ? UIKit.Gold : UIKit.Cream, true, TextAnchor.MiddleCenter, true);
            UIKit.Line(new Rect(r.x + r.width * 0.5f - 40, ty + 56, 80, 1.5f), UIKit.WithAlpha(UIKit.Gold, 0.6f));
            UIKit.Text(new Rect(r.x + 22, ty + 68, r.width - 44, r.yMax - ty - 84), card.description, 14, UIKit.Cream, false, TextAnchor.UpperCenter, true);
        }

        static void DrawCardBack(Rect r)
        {
            UIKit.Panel(r, UIKit.Gold, 14f, new Color(0.12f, 0.09f, 0.05f, 0.98f));
            UIKit.Outline(new Rect(r.x + 7, r.y + 7, r.width - 14, r.height - 14), UIKit.WithAlpha(UIKit.Gold, 0.5f), 1.5f, 9f);
            UIKit.Outline(new Rect(r.x + 16, r.y + 16, r.width - 32, r.height - 32), UIKit.WithAlpha(UIKit.Gold, 0.25f), 1f, 6f);
            float d = r.width * 0.42f;
            var c = new Rect(r.center.x - d * 0.5f, r.center.y - d * 0.5f, d, d);
            UIKit.Box(c, UIKit.WithAlpha(UIKit.Gold, 0.85f), d * 0.5f);
            UIKit.Box(new Rect(c.x + 6, c.y + 6, d - 12, d - 12), new Color(0.12f, 0.09f, 0.05f, 1f), d * 0.5f - 6f);
            UIKit.Box(new Rect(c.center.x - d * 0.18f, c.center.y - d * 0.18f, d * 0.36f, d * 0.36f), UIKit.Gold, d * 0.18f);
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
            if (flip >= 0f) DrawCardFace(r, up.LastPicked, up.LastPickedIndex, true);
            else DrawCardBack(r);
            GUI.matrix = saved;
        }

        // ---------- haven and results ----------

        Vector2 havenScroll;

        void DrawHaven(RunDirector run, float W, float H)
        {
            UIKit.Dim(new Vector2(W, H), 0.35f);
            float ph = Mathf.Min(720f, H - 32f);
            var r = new Rect(W * 0.5f - 350, H * 0.5f - ph * 0.5f, 700, ph);
            UIKit.Panel(r, null, 16f, new Color(0.06f, 0.07f, 0.09f, 0.94f));

            UIKit.Text(new Rect(r.x, r.y + 20, r.width, 46), "SAFE HAVEN", 40, UIKit.Gold, true, TextAnchor.MiddleCenter);
            UIKit.Line(new Rect(r.x + r.width * 0.5f - 60, r.y + 70, 120, 1.5f), UIKit.WithAlpha(UIKit.Gold, 0.6f));
            // The ships' look: toon or realistic. Only changes what this player sees.
            UIKit.Text(new Rect(r.xMax - 152, r.y + 14, 132, 14), "LOOK", 10, UIKit.Muted, true, TextAnchor.MiddleCenter);
            if (UIKit.Button(new Rect(r.xMax - 152, r.y + 30, 132, 26), ArtStyle.Name, ArtStyle.Realistic, 11))
                ArtStyle.Realistic = !ArtStyle.Realistic;
            UIKit.Text(new Rect(r.x + 50, r.y + 80, r.width - 100, 44),
                $"Sail from target to target - there's no turning back. Each one beaten finds a trinket. After {run.havenOpensAfter} targets " +
                "a haven opens: escape into it to keep them all. If every ship sinks, half are lost.",
                14, UIKit.Cream, false, TextAnchor.MiddleCenter, true);

            float x = r.x + 32, w = r.width - 64, y = r.y + 140;
            UIKit.Heading(new Rect(x, y, w - 80, 14), "TRINKETS");
            int worn = 0;
            foreach (var t in Trinkets.Catalog) if (Trinkets.IsEquipped(t.id)) worn++;
            UIKit.Text(new Rect(x, y - 3, w, 20), $"wearing {worn} / {Trinkets.MaxEquipped}", 12, UIKit.Muted, false, TextAnchor.MiddleRight);
            y += 22;

            var owned = Trinkets.Owned;
            var listRect = new Rect(x, y, w, Mathf.Max(70f, r.yMax - 252 - y));
            UIKit.Box(listRect, new Color(0f, 0f, 0f, 0.3f), 10f);
            if (owned.Count == 0)
            {
                UIKit.Text(listRect, "None yet - bring cargo home to find some.", 14, UIKit.Muted, false, TextAnchor.MiddleCenter);
            }
            else
            {
                // Group copies of the same trinket.
                var seen = new List<string>();
                foreach (var id in owned) if (!seen.Contains(id)) seen.Add(id);
                const float rowH = 52f;
                var view = new Rect(0, 0, listRect.width - 18, seen.Count * rowH + 8);
                havenScroll = GUI.BeginScrollView(listRect, havenScroll, view);
                for (int i = 0; i < seen.Count; i++)
                {
                    var t = Trinkets.Get(seen[i]);
                    if (t == null) continue;
                    int copies = 0;
                    foreach (var id in owned) if (id == t.id) copies++;
                    bool on = Trinkets.IsEquipped(t.id);
                    var row = new Rect(8, i * rowH + 8, view.width - 14, rowH - 8);
                    UIKit.Box(row, on ? new Color(0.42f, 0.31f, 0.1f, 0.75f) : new Color(1f, 1f, 1f, 0.05f), 8f);
                    if (on) UIKit.Outline(row, UIKit.WithAlpha(UIKit.Gold, 0.7f), 1.5f, 8f);
                    UIKit.Text(new Rect(row.x + 14, row.y + 4, 360, 20), t.title + (copies > 1 ? $"  ×{copies}" : ""), 15, on ? UIKit.Gold : UIKit.Cream, true);
                    UIKit.Text(new Rect(row.x + 14, row.y + 23, row.width - 140, 18), t.description, 12, UIKit.Muted);
                    bool full = !on && worn >= Trinkets.MaxEquipped;
                    if (UIKit.Button(new Rect(row.xMax - 108, row.y + 8, 96, 28), on ? "WEARING" : "WEAR", on, 12, !full)) Trinkets.ToggleEquip(t.id);
                }
                GUI.EndScrollView();
            }

            DrawCrew(new Rect(x, r.yMax - 238, w, 124));

            var sail = new Rect(r.x + r.width * 0.5f - 140, r.yMax - 104, 280, 54);
            var ns = NetSession.Instance;
            if (Net.IsClient)
                UIKit.Text(sail, ns != null && ns.IsConnecting ? "Connecting..." : "Waiting for the host to set sail", 16, UIKit.Muted, true, TextAnchor.MiddleCenter);
            else if (UIKit.Button(sail, Net.Online ? $"SET SAIL  ·  {ns.PlayerCount} CAPTAIN{(ns.PlayerCount == 1 ? "" : "S")}" : "SET SAIL", true, Net.Online ? 18 : 22)) run.SetSail();

            // Controls strip.
            float cy = r.yMax - 36, cx = r.x + 34;
            void K(string key, string what)
            {
                float kw = Mathf.Max(20f, UIKit.TextWidth(key, 10, true) + 10f);
                UIKit.Key(new Rect(cx, cy, kw, 18), key);
                cx += kw + 5;
                UIKit.Text(new Rect(cx, cy, 80, 18), what, 11, UIKit.Muted);
                cx += UIKit.TextWidth(what, 11) + 14;
            }
            K("W S", "sails"); K("A D", "steer"); K("RMB", "aim"); K("LMB", "fire"); K("F", "swivel"); K("Q", "mortar"); K("Space", "trim in a gust"); K("H", "help");
        }

        void DrawResults(RunDirector run, Vector2 size)
        {
            float W = size.x, H = size.y;
            bool won = run.Phase == RunPhase.Won;
            UIKit.Dim(size, 0.55f);
            float ph = Mathf.Min(520f, H - 32f);
            var r = new Rect(W * 0.5f - 320, H * 0.5f - ph * 0.5f, 640, ph);
            UIKit.Panel(r, won ? UIKit.WithAlpha(UIKit.Gold, 0.8f) : UIKit.WithAlpha(UIKit.Red, 0.7f), 16f, new Color(0.06f, 0.07f, 0.09f, 0.95f));

            UIKit.Text(new Rect(r.x, r.y + 22, r.width, 48), won ? "ESCAPED" : "ALL HANDS LOST", 40, won ? UIKit.Gold : UIKit.Red, true, TextAnchor.MiddleCenter);
            UIKit.Text(new Rect(r.x, r.y + 70, r.width, 20),
                won ? "You slipped into the haven with your loot." : "Half the trinkets you found went down with the ship.",
                13, UIKit.Muted, false, TextAnchor.MiddleCenter);

            // Stat tiles.
            var stats = new List<(string label, string value, Color color)>
            {
                ("TIME", UIKit.Clock(run.Elapsed), UIKit.Cream),
                ("TARGETS BEATEN", run.MissionsCompleted.ToString(), UIKit.Cream),
                ("SHIPS SUNK", run.ShipsSunk.ToString(), UIKit.Cream),
                ("LEVEL", me != null ? me.Level.ToString() : "-", UIKit.Cream),
            };
            if (won) stats.Add(("GOLD", (run.CargoDelivered * 100).ToString(), UIKit.Gold));
            float tw = (r.width - 64 - (stats.Count - 1) * 10) / stats.Count, ty = r.y + 106;
            for (int i = 0; i < stats.Count; i++)
            {
                var t = new Rect(r.x + 32 + i * (tw + 10), ty, tw, 70);
                UIKit.Box(t, new Color(1f, 1f, 1f, 0.05f), 10f);
                UIKit.Text(new Rect(t.x, t.y + 8, t.width, 30), stats[i].value, 24, stats[i].color, true, TextAnchor.MiddleCenter);
                UIKit.Text(new Rect(t.x, t.y + 44, t.width, 16), stats[i].label, 10, UIKit.Muted, true, TextAnchor.MiddleCenter);
            }

            float y = ty + 92, x = r.x + 32, w = r.width - 64;
            string sub = won ? $"Cargo brought in: {run.CargoDelivered}" +
                               (run.CaptainsTotal > 1 ? $"   ·   captains escaped {run.CaptainsReturned}/{run.CaptainsTotal}" : "")
                             : $"Targets beaten: {run.MissionsCompleted}";
            UIKit.Text(new Rect(x, y, w, 18), sub, 12, UIKit.Muted, false, TextAnchor.MiddleCenter);
            y += 30;
            UIKit.Heading(new Rect(x, y, w, 14), "TRINKETS FOUND");
            y += 22;
            var rows = new List<(string id, bool ok)>();
            foreach (var id in run.TrinketsFound) rows.Add((id, true));
            foreach (var id in run.TrinketsBroken) rows.Add((id, false));
            float bottom = r.yMax - (won ? 90 : 120);
            for (int i = 0; i < rows.Count; i++)
            {
                if (y + 24 > bottom - 20 && i < rows.Count - 1)
                {
                    UIKit.Text(new Rect(x + 8, y, w, 20), $"+{rows.Count - i} more", 12, UIKit.Muted);
                    break;
                }
                var t = Trinkets.Get(rows[i].id);
                if (t == null) continue;
                Color c = rows[i].ok ? UIKit.Gold : UIKit.WithAlpha(UIKit.Red, 0.8f);
                UIKit.Text(new Rect(x + 8, y, 200, 20), t.title, 14, c, true);
                UIKit.Text(new Rect(x + 190, y, w - 190, 20), rows[i].ok ? t.description : (won ? "broken in the escape" : "lost with the ship"), 12,
                    rows[i].ok ? UIKit.Cream : c);
                y += 24;
            }
            if (run.TrinketsFound.Count + run.TrinketsBroken.Count == 0)
                UIKit.Text(new Rect(x + 8, y, w, 20), "None this time - each target beaten finds one.", 12, UIKit.Muted);
            if (!won)
                UIKit.Text(new Rect(x, r.yMax - 110, w, 18), $"Tip: after {run.havenOpensAfter} targets a haven opens - escape to keep every trinket.", 12, UIKit.Muted, false, TextAnchor.MiddleCenter);

            var again = new Rect(r.x + r.width * 0.5f - 140, r.yMax - 76, 280, 50);
            if (Net.IsClient)
            {
                UIKit.Text(again, "Waiting for the host to sail again", 14, UIKit.Muted, true, TextAnchor.MiddleCenter);
                if (UIKit.Button(new Rect(r.xMax - 112, r.yMax - 64, 92, 28), "LEAVE", false, 12)) NetSession.Instance.Leave();
            }
            else if (UIKit.Button(again, "SAIL AGAIN", true, 18)) run.Restart();
        }
    
        // ---------- multiplayer ----------

        GUIStyle fieldStyle;

        string Field(Rect r, string value, int max)
        {
            if (fieldStyle == null)
            {
                fieldStyle = UIKit.Style(14, false, TextAnchor.MiddleLeft);
                fieldStyle.padding = new RectOffset(10, 10, 0, 0);
                fieldStyle.normal.textColor = fieldStyle.focused.textColor = fieldStyle.hover.textColor = UIKit.Cream;
            }
            UIKit.Box(r, new Color(0f, 0f, 0f, 0.45f), 6f);
            UIKit.Outline(r, UIKit.WithAlpha(UIKit.Edge, 0.5f), 1f, 6f);
            return GUI.TextField(r, value ?? "", max, fieldStyle);
        }

        /// <summary>
        /// Haven: play with friends. Host a room (Relay: friends type a short code) or host on the LAN
        /// (friends type your IP); join with whichever they give you.
        /// </summary>
        void DrawCrew(Rect r)
        {
            var ns = NetSession.Ensure();
            UIKit.Heading(new Rect(r.x, r.y, r.width - 80, 14), "CREW");
            float y = r.y + 22;
            if (!Net.Online)
            {
                bool busy = ns.Busy;
                UIKit.Text(new Rect(r.x, y, 50, 30), "Name", 12, UIKit.Muted);
                ns.playerName = Field(new Rect(r.x + 44, y, 170, 30), ns.playerName, 16);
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
                UIKit.Box(pill, new Color(1f, 1f, 1f, 0.06f), 14f);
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
            if (haven && !vc.Talking)
            {
                string hint = $"Voice: {PirateVoice.Names[(int)VoiceChat.Preset]}   ·   hold V to talk to nearby crew   ·   B changes your voice";
                UIKit.Text(new Rect(0, 2f, W, 14f), hint, 11, UIKit.Muted, false, TextAnchor.MiddleCenter);
            }
            if (vc.Talking)
            {
                string t = "SPEAKING  ·  " + PirateVoice.Names[(int)VoiceChat.Preset].ToUpperInvariant() + (Net.Online ? "" : "  (only you hear this)");
                float w = UIKit.TextWidth(t, 11, true) + 34f;
                float pulse = 0.6f + 0.4f * Mathf.Sin(Time.unscaledTime * 12f);
                var r = new Rect(W * 0.5f - w * 0.5f, H - 150f, w, 24f);
                UIKit.Box(r, new Color(0.3f, 0.2f, 0.04f, 0.85f), 12f);
                UIKit.Box(new Rect(r.x + 10, r.y + 8, 8, 8), UIKit.WithAlpha(UIKit.Gold, pulse), 4f);
                UIKit.Text(new Rect(r.x + 24, r.y, r.width - 28, r.height), t, 11, UIKit.Gold, true, TextAnchor.MiddleCenter);
            }
            float age = Time.unscaledTime - VoiceChat.LastNoteAt;
            if (age < 2.5f && !string.IsNullOrEmpty(VoiceChat.LastNote))
            {
                string t = VoiceChat.LastNote + "   (hold V to talk, B to change)";
                float w = UIKit.TextWidth(t, 12, true) + 24f;
                float a = Mathf.Clamp01((2.5f - age) * 2f);
                var r = new Rect(W * 0.5f - w * 0.5f, H - 182f, w, 24f);
                UIKit.Box(r, new Color(0.05f, 0.06f, 0.08f, 0.75f * a), 12f);
                UIKit.Text(r, t, 12, UIKit.WithAlpha(UIKit.Cream, a), true, TextAnchor.MiddleCenter);
            }
        }

        void DrawCrewTags()
        {
            if (!Net.Online || cam == null) return;
            foreach (var c in Captain.All)
            {
                if (c == null || c.IsLocal || string.IsNullOrEmpty(c.displayName)) continue;
                var sp = UIKit.WorldToUI(cam, c.transform.position + Vector3.up * 36f);
                if (sp.z < 0f) continue;
                string text = c.IsSunk ? c.displayName + " (sunk)" : c.displayName;
                bool talking = VoiceChat.IsSpeaking(c);
                float w = UIKit.TextWidth(text, 12, true) + 16f + (talking ? 16f : 0f);
                var r = new Rect(sp.x - w * 0.5f, sp.y - 11, w, 22);
                UIKit.Box(r, talking ? new Color(0.35f, 0.25f, 0.05f, 0.8f) : new Color(0.05f, 0.06f, 0.08f, 0.6f), 11f);
                if (talking)
                {
                    // A pulsing dot while they speak.
                    float pulse = 0.6f + 0.4f * Mathf.Sin(Time.unscaledTime * 12f);
                    UIKit.Box(new Rect(r.x + 9, r.y + 7, 8, 8), UIKit.WithAlpha(UIKit.Gold, pulse), 4f);
                    r = new Rect(r.x + 14, r.y, r.width - 14, r.height);
                }
                UIKit.Text(r, text, 12, c.IsSunk ? UIKit.Muted : talking ? UIKit.Gold : UIKit.Cream, true, TextAnchor.MiddleCenter);
            }
        }
}
}
