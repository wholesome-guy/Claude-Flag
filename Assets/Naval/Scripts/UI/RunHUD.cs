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

            if (run.Phase == RunPhase.Haven) { DrawHaven(run, W, H); return; }
            if (run.Phase == RunPhase.Won || run.Phase == RunPhase.Lost) { DrawResults(run, size); return; }

            DrawMarkers(run, W, H);
            DrawObjective(run, W);
            if (me != null)
            {
                DrawCaptain(W);
                DrawCargo(run, W);
                if (!me.IsSunk) DrawTrim(W, H);
            }
            DrawFeed(W);

            var up = UpgradeDirector.Instance;
            if (up != null && up.Choosing) DrawCards(up, size);
        }

        // ---------- in-run ----------

        void DrawObjective(RunDirector run, float W)
        {
            float w = Mathf.Min(600f, W - 680f);
            if (w < 360f) w = 360f;
            var r = new Rect(W * 0.5f - w * 0.5f, 14, w, 70);
            UIKit.Panel(r, run.Overtime ? UIKit.WithAlpha(UIKit.Red, 0.7f) : null);

            string head = run.Phase == RunPhase.Return ? "HEAD HOME" : $"MISSION {run.Mission}  ·  {run.EncounterName.ToUpper()}";
            UIKit.Heading(new Rect(r.x + 16, r.y + 10, r.width - 120, 14), head);

            // Clock on the right; red once the navies are hunting.
            string clock = UIKit.Clock(run.Elapsed);
            Color cc = run.Overtime ? UIKit.Red : UIKit.Cream;
            UIKit.Text(new Rect(r.xMax - 96, r.y + 6, 80, 22), clock, 18, cc, true, TextAnchor.MiddleRight);
            if (run.HavenLocked)
                UIKit.Pill(r.x + 16, r.yMax + 6, $"{run.PursuersLeft} {run.PursuerName.ToUpper()} ON YOUR TAIL  ·  HAVEN LOCKED", UIKit.WithAlpha(UIKit.Red, 0.9f), Color.white, 11);
            if (run.Overtime) UIKit.Pill(r.xMax - 16, r.yMax + 6, "OUT OF TIME - THE NAVY IS COMING", UIKit.WithAlpha(UIKit.Red, 0.9f), Color.white, 11, true);
            else UIKit.Text(new Rect(r.xMax - 96, r.y + 26, 80, 14), "of " + UIKit.Clock(run.runTimeLimit), 10, UIKit.Muted, false, TextAnchor.MiddleRight);

            UIKit.Text(new Rect(r.x + 16, r.y + 32, r.width - 32, 28), run.Objective, 17, UIKit.Cream, true);
        }

        void DrawCaptain(float W)
        {
            var r = new Rect(16, 16, 300, 84);
            UIKit.Panel(r);
            // Level medallion.
            var badge = new Rect(r.x + 12, r.y + 12, 60, 60);
            UIKit.Box(badge, new Color(0.35f, 0.25f, 0.08f, 0.95f), 30f);
            UIKit.Box(new Rect(badge.x + 4, badge.y + 4, 52, 52), UIKit.Gold, 26f);
            UIKit.Box(new Rect(badge.x + 5, badge.y + 5, 50, 22), new Color(1f, 1f, 1f, 0.2f), 25f);
            var ink = new Color(0.2f, 0.12f, 0.03f);
            UIKit.Text(new Rect(badge.x, badge.y + 5, badge.width, 14), "LVL", 9, ink, true, TextAnchor.MiddleCenter);
            var num = UIKit.Style(24, true, TextAnchor.MiddleCenter);
            num.normal.textColor = ink;
            GUI.Label(new Rect(badge.x, badge.y + 15, badge.width, 36), me.Level.ToString(), num);

            float x = badge.xMax + 12, w = r.xMax - 14 - x;
            UIKit.Text(new Rect(x, r.y + 10, w, 16), me.displayName, 13, UIKit.Cream, true);
            UIKit.Text(new Rect(x, r.y + 10, w, 16), $"{Mathf.FloorToInt(me.XP)} / {Mathf.RoundToInt(me.XPToNext)} XP", 11, UIKit.Muted, false, TextAnchor.MiddleRight);
            UIKit.Bar(new Rect(x, r.y + 31, w, 12), shownXP, UIKit.Gold);

            var up = UpgradeDirector.Instance;
            if (me.PendingLevels > 0)
            {
                UIKit.Pill(x, r.y + 52, $"+{me.PendingLevels} UPGRADE{(me.PendingLevels > 1 ? "S" : "")} READY", UIKit.Gold, ink, 10);
                if (up != null && up.Running)
                    UIKit.Text(new Rect(x, r.y + 52, w, 20), "in " + UIKit.Clock(up.TimeToNext), 11, UIKit.Muted, false, TextAnchor.MiddleRight);
            }
            else if (up != null && up.Running)
                UIKit.Text(new Rect(x, r.y + 52, w, 20), "Level up to earn an upgrade", 11, UIKit.Muted);
        }

        void DrawCargo(RunDirector run, float W)
        {
            var r = new Rect(W - 316, 16, 300, 84);
            UIKit.Panel(r);
            float x = r.x + 16, w = r.width - 32;
            UIKit.Heading(new Rect(x, r.y + 10, w - 90, 14), "CARGO HOLD");
            UIKit.Text(new Rect(x, r.y + 6, w, 22), $"{me.Cargo} / {me.Capacity}", 18, me.Cargo >= me.Capacity ? UIKit.Gold : UIKit.Cream, true, TextAnchor.MiddleRight);
            int cap = Mathf.Max(1, me.Capacity);
            if (cap <= 24) UIKit.Pips(new Rect(x, r.y + 34, w, 12), me.Cargo, cap, UIKit.Gold, 3f);
            else UIKit.Bar(new Rect(x, r.y + 34, w, 12), me.Cargo / (float)cap, UIKit.Gold);

            string note = run.MissionsCompleted > 0 ? $"Targets beaten: {run.MissionsCompleted}" : me.loadout.Spec.name;
            UIKit.Text(new Rect(x, r.y + 54, w, 18), note, 11, UIKit.Muted);
            if (me.Cargo > 0 && me.Cargo < me.Capacity)
                UIKit.Text(new Rect(x, r.y + 54, w, 18), "bank it at the haven any time", 11, UIKit.WithAlpha(UIKit.Green, 0.85f), false, TextAnchor.MiddleRight);
        }

        /// <summary>The target (gold) and, if you've cargo to bank, the haven (green).</summary>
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
            float y = 134f;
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

        void DrawCards(UpgradeDirector up, Vector2 size)
        {
            float W = size.x, H = size.y;
            UIKit.Dim(size, 0.6f);
            int left = up.Chooser ? up.Chooser.PendingLevels : 0;
            float cw = 250f, ch = 290f, gap = 28f;
            float y = H * 0.5f - ch * 0.5f + 30f;
            UIKit.Text(new Rect(0, y - 120, W, 52), "LEVEL UP", 44, UIKit.Gold, true, TextAnchor.MiddleCenter);
            UIKit.Text(new Rect(0, y - 70, W, 24), "Choose an upgrade for your ship", 16, UIKit.Cream, false, TextAnchor.MiddleCenter);
            string sub = $"{left} to pick   ·   click or press 1 / 2 / 3   ·   auto-pick in {up.AutoPickRemaining:0}s";
            UIKit.Text(new Rect(0, y - 44, W, 20), sub, 12, UIKit.Muted, false, TextAnchor.MiddleCenter);

            float total = up.Offer.Count * cw + (up.Offer.Count - 1) * gap;
            float x = W * 0.5f - total * 0.5f;
            for (int i = 0; i < up.Offer.Count; i++)
            {
                var card = up.Offer[i];
                var hit = new Rect(x + i * (cw + gap), y, cw, ch);
                bool hover = hit.Contains(Event.current.mousePosition);
                var r = hover ? new Rect(hit.x, hit.y - 10, hit.width, hit.height) : hit;

                if (hover) UIKit.Box(new Rect(r.x - 6, r.y - 6, r.width + 12, r.height + 12), new Color(1f, 0.8f, 0.3f, 0.12f), 18f);
                UIKit.Panel(r, hover ? UIKit.Gold : UIKit.Edge, 14f, new Color(0.09f, 0.08f, 0.07f, 0.97f));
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
                UIKit.Text(new Rect(r.x + 18, ty, r.width - 36, 50), card.title, 20, hover ? UIKit.Gold : UIKit.Cream, true, TextAnchor.MiddleCenter, true);
                UIKit.Line(new Rect(r.x + r.width * 0.5f - 40, ty + 56, 80, 1.5f), UIKit.WithAlpha(UIKit.Gold, 0.6f));
                UIKit.Text(new Rect(r.x + 22, ty + 68, r.width - 44, r.yMax - ty - 84), card.description, 14, UIKit.Cream, false, TextAnchor.UpperCenter, true);

                if (GUI.Button(hit, GUIContent.none, GUIStyle.none)) up.Pick(i);
            }
        }

        // ---------- haven and results ----------

        Vector2 havenScroll;

        void DrawHaven(RunDirector run, float W, float H)
        {
            UIKit.Dim(new Vector2(W, H), 0.35f);
            float ph = Mathf.Min(600f, H - 32f);
            var r = new Rect(W * 0.5f - 350, H * 0.5f - ph * 0.5f, 700, ph);
            UIKit.Panel(r, null, 16f, new Color(0.06f, 0.07f, 0.09f, 0.94f));

            UIKit.Text(new Rect(r.x, r.y + 20, r.width, 46), "SAFE HAVEN", 40, UIKit.Gold, true, TextAnchor.MiddleCenter);
            UIKit.Line(new Rect(r.x + r.width * 0.5f - 60, r.y + 70, 120, 1.5f), UIKit.WithAlpha(UIKit.Gold, 0.6f));
            UIKit.Text(new Rect(r.x + 50, r.y + 80, r.width - 100, 44),
                "Raid the marked target and take its cargo. Beat it and a new target is marked further out - " +
                "but hunters will come after you, and the haven stays shut until they're sunk.",
                14, UIKit.Cream, false, TextAnchor.MiddleCenter, true);

            float x = r.x + 32, w = r.width - 64, y = r.y + 140;
            UIKit.Heading(new Rect(x, y, w - 80, 14), "TRINKETS");
            int worn = 0;
            foreach (var t in Trinkets.Catalog) if (Trinkets.IsEquipped(t.id)) worn++;
            UIKit.Text(new Rect(x, y - 3, w, 20), $"wearing {worn} / {Trinkets.MaxEquipped}", 12, UIKit.Muted, false, TextAnchor.MiddleRight);
            y += 22;

            var owned = Trinkets.Owned;
            var listRect = new Rect(x, y, w, Mathf.Max(90f, r.yMax - 130 - y));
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

            if (UIKit.Button(new Rect(r.x + r.width * 0.5f - 140, r.yMax - 104, 280, 54), "SET SAIL", true, 22)) run.SetSail();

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

            UIKit.Text(new Rect(r.x, r.y + 22, r.width, 48), won ? "HOME SAFE" : "ALL HANDS LOST", 40, won ? UIKit.Gold : UIKit.Red, true, TextAnchor.MiddleCenter);
            UIKit.Text(new Rect(r.x, r.y + 70, r.width, 20),
                won ? "The cargo is banked and the crew is paid." : "Your trinkets are safe in the haven. The cargo is at the bottom of the sea.",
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
            if (won)
            {
                string sub = $"Cargo delivered: {run.CargoDelivered}" + (me != null ? $"   ·   {me.loadout.Spec.name}" : "") +
                             (run.CaptainsTotal > 1 ? $"   ·   captains home {run.CaptainsReturned}/{run.CaptainsTotal}" : "");
                UIKit.Text(new Rect(x, y, w, 18), sub, 12, UIKit.Muted, false, TextAnchor.MiddleCenter);
                y += 30;
                UIKit.Heading(new Rect(x, y, w, 14), "TRINKETS FOUND");
                y += 22;
                foreach (var id in run.TrinketsFound)
                {
                    var t = Trinkets.Get(id);
                    if (t == null) continue;
                    UIKit.Text(new Rect(x + 8, y, 200, 20), t.title, 14, UIKit.Gold, true);
                    UIKit.Text(new Rect(x + 190, y, w - 190, 20), t.description, 12, UIKit.Cream);
                    y += 24;
                }
                foreach (var id in run.TrinketsBroken)
                {
                    var t = Trinkets.Get(id);
                    if (t == null) continue;
                    UIKit.Text(new Rect(x + 8, y, 200, 20), t.title, 14, UIKit.WithAlpha(UIKit.Red, 0.8f), true);
                    UIKit.Text(new Rect(x + 190, y, w - 190, 20), "broken on the way home", 12, UIKit.WithAlpha(UIKit.Red, 0.8f));
                    y += 24;
                }
                if (run.TrinketsFound.Count + run.TrinketsBroken.Count == 0)
                    UIKit.Text(new Rect(x + 8, y, w, 20), "None this time.", 12, UIKit.Muted);
                if (run.MissionsCompleted == 0)
                    UIKit.Text(new Rect(x, r.yMax - 110, w, 18), "Tip: beat a target before heading home for an extra trinket each.", 12, UIKit.Muted, false, TextAnchor.MiddleCenter);
            }
            else
            {
                UIKit.Text(new Rect(x, y + 10, w, 40), "Tip: you can sail home with any cargo to bank it - you don't have to fill the hold.", 13, UIKit.Cream, false, TextAnchor.MiddleCenter, true);
            }

            if (UIKit.Button(new Rect(r.x + r.width * 0.5f - 140, r.yMax - 76, 280, 50), "BACK TO THE HAVEN", true, 18)) run.Restart();
        }
    }
}
