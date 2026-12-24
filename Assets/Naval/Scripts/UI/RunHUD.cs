using UnityEngine;

namespace Naval
{
    /// <summary>
    /// IMGUI for the roguelike run: objective and marker, run clock, XP and cargo, the sail-trim meter,
    /// the message feed, the upgrade card pick, the haven (trinkets) screen and the results screen.
    /// </summary>
    public class RunHUD : MonoBehaviour
    {
        Camera cam;
        Texture2D white;
        GUIStyle label, small, big, title, center, cardTitle, cardText, button;

        Captain me;
        SailingSkill skill;

        void Start()
        {
            cam = GetComponent<Camera>() ? GetComponent<Camera>() : Camera.main;
            white = Texture2D.whiteTexture;
        }

        void FindMe()
        {
            if (me != null) return;
            foreach (var c in Captain.All)
                if (c.GetComponent<PlayerShipInput>()) { me = c; skill = c.GetComponent<SailingSkill>(); return; }
        }

        void Styles()
        {
            if (label != null) return;
            var cream = new Color(0.95f, 0.9f, 0.78f);
            label = new GUIStyle(GUI.skin.label) { fontSize = 15, fontStyle = FontStyle.Bold };
            label.normal.textColor = cream;
            small = new GUIStyle(label) { fontSize = 12, fontStyle = FontStyle.Normal };
            center = new GUIStyle(label) { alignment = TextAnchor.MiddleCenter };
            big = new GUIStyle(label) { fontSize = 22, alignment = TextAnchor.MiddleCenter };
            title = new GUIStyle(label) { fontSize = 34, alignment = TextAnchor.MiddleCenter };
            cardTitle = new GUIStyle(label) { fontSize = 19, alignment = TextAnchor.UpperCenter, wordWrap = true };
            cardText = new GUIStyle(small) { fontSize = 14, alignment = TextAnchor.UpperCenter, wordWrap = true };
            button = new GUIStyle(GUI.skin.button) { fontSize = 16, fontStyle = FontStyle.Bold };
        }

        void Fill(Rect r, Color c)
        {
            GUI.color = c;
            GUI.DrawTexture(r, white);
            GUI.color = Color.white;
        }

        void Bar(Rect r, float v, Color fill)
        {
            Fill(r, new Color(0f, 0f, 0f, 0.55f));
            Fill(new Rect(r.x + 2, r.y + 2, (r.width - 4) * Mathf.Clamp01(v), r.height - 4), fill);
        }

        static string Clock(float seconds)
        {
            int s = Mathf.Max(0, Mathf.FloorToInt(seconds));
            return $"{s / 60}:{s % 60:00}";
        }

        void OnGUI()
        {
            var run = RunDirector.Instance;
            if (run == null) return;
            FindMe();
            Styles();
            float W = Screen.width, H = Screen.height;

            if (run.Phase == RunPhase.Haven) { DrawHaven(run, W, H); return; }

            DrawTop(run, W);
            DrawMarker(run, W, H);
            DrawFeed(W, H);
            if (me != null && !me.IsSunk) DrawTrim(W, H);

            var up = UpgradeDirector.Instance;
            if (up != null && up.Choosing) DrawCards(up, W, H);
            if (run.Phase == RunPhase.Won || run.Phase == RunPhase.Lost) DrawResults(run, W, H);
        }

        // ---------- in-run ----------

        void DrawTop(RunDirector run, float W)
        {
            var r = new Rect(W * 0.5f - 300, 10, 600, 92);
            Fill(r, new Color(0.05f, 0.04f, 0.03f, 0.55f));
            string clock = Clock(run.Elapsed) + " / " + Clock(run.runTimeLimit);
            GUI.color = run.Overtime ? new Color(1f, 0.45f, 0.35f) : Color.white;
            GUI.Label(new Rect(r.x, r.y + 4, r.width, 22), run.Overtime ? $"{clock}   THE NAVY IS HUNTING YOU" : clock, center);
            GUI.color = Color.white;
            GUI.Label(new Rect(r.x + 10, r.y + 26, r.width - 20, 22), run.Objective, center);

            if (me == null) return;
            // XP
            float xpFrac = me.XP / me.XPToNext;
            Bar(new Rect(r.x + 12, r.y + 54, 330, 14), xpFrac, new Color(0.95f, 0.78f, 0.25f));
            GUI.Label(new Rect(r.x + 12, r.y + 68, 340, 20), $"Level {me.Level}   {Mathf.FloorToInt(me.XP)}/{Mathf.RoundToInt(me.XPToNext)} XP" +
                (me.PendingLevels > 0 ? $"   +{me.PendingLevels} upgrade ready" : ""), small);
            var up = UpgradeDirector.Instance;
            if (up != null && up.Running)
                GUI.Label(new Rect(r.x + 350, r.y + 50, 240, 20), $"Next upgrade moment {Clock(up.TimeToNext)}", small);
            // Cargo
            float load = me.Capacity > 0 ? me.Cargo / (float)me.Capacity : 0f;
            GUI.Label(new Rect(r.x + 350, r.y + 68, 240, 20), $"Cargo {me.Cargo}/{me.Capacity}   {me.loadout.Spec.name}", small);
            Bar(new Rect(r.x + 500, r.y + 70, 88, 12), load, new Color(0.55f, 0.85f, 1f));
        }

        /// <summary>Diamond over the objective, or an arrow at the screen edge when it's off screen.</summary>
        void DrawMarker(RunDirector run, float W, float H)
        {
            if (!run.HasObjectivePoint || cam == null || me == null) return;
            Vector3 world = run.ObjectivePoint + Vector3.up * 30f;
            Vector3 sp = cam.WorldToScreenPoint(world);
            float dist = Vector3.Distance(new Vector3(world.x, 0f, world.z), new Vector3(me.transform.position.x, 0f, me.transform.position.z));
            bool behind = sp.z < 0f;
            Vector2 p = new Vector2(sp.x, H - sp.y);
            if (behind) p = new Vector2(W - p.x, H - p.y);
            const float m = 40f;
            bool offscreen = behind || p.x < m || p.x > W - m || p.y < m + 100 || p.y > H - m;
            if (offscreen)
            {
                Vector2 c = new Vector2(W * 0.5f, H * 0.5f);
                Vector2 d = (p - c);
                if (behind) d = -d;
                if (d.sqrMagnitude < 1f) d = Vector2.up;
                d.Normalize();
                float t = Mathf.Min((W * 0.5f - m) / Mathf.Max(0.001f, Mathf.Abs(d.x)), (H * 0.5f - m - 50) / Mathf.Max(0.001f, Mathf.Abs(d.y)));
                p = c + d * t;
            }
            Color gold = new Color(1f, 0.8f, 0.3f);
            var matrix = GUI.matrix;
            GUIUtility.RotateAroundPivot(45f, p);
            Fill(new Rect(p.x - 9, p.y - 9, 18, 18), new Color(0f, 0f, 0f, 0.6f));
            Fill(new Rect(p.x - 6, p.y - 6, 12, 12), gold);
            GUI.matrix = matrix;
            GUI.Label(new Rect(p.x - 60, p.y + 12, 120, 20), $"{dist:0} m", center);
        }

        void DrawFeed(float W, float H)
        {
            float y = H * 0.32f;
            for (int i = RunLog.Entries.Count - 1; i >= 0; i--)
            {
                var e = RunLog.Entries[i];
                float age = Time.unscaledTime - e.time;
                if (age > 5f) continue;
                var c = e.color;
                c.a = Mathf.Clamp01(5f - age);
                GUI.color = new Color(0f, 0f, 0f, c.a * 0.6f);
                GUI.Label(new Rect(W - 401, y + 1, 380, 22), e.text, label);
                GUI.color = c;
                GUI.Label(new Rect(W - 402, y, 380, 22), e.text, label);
                y += 24;
            }
            GUI.color = Color.white;
        }

        void DrawTrim(float W, float H)
        {
            if (skill == null) return;
            var r = new Rect(W * 0.5f - 170, H - 92, 340, 62);
            Fill(r, new Color(0.05f, 0.04f, 0.03f, 0.5f));
            var bar = new Rect(r.x + 12, r.y + 26, r.width - 24, 16);
            Fill(bar, new Color(0f, 0f, 0f, 0.6f));
            float zw = skill.ZoneWidth;
            bool ready = skill.TrimReady;
            // Good zone, then perfect zone.
            Fill(new Rect(bar.x + bar.width * (skill.ZoneCenter - zw * 1.1f), bar.y, bar.width * zw * 2.2f, bar.height), new Color(0.9f, 0.7f, 0.2f, ready ? 0.45f : 0.15f));
            Fill(new Rect(bar.x + bar.width * (skill.ZoneCenter - zw * 0.5f), bar.y, bar.width * zw, bar.height), new Color(1f, 0.9f, 0.4f, ready ? 0.95f : 0.3f));
            Fill(new Rect(bar.x + bar.width * skill.Needle - 2, bar.y - 4, 4, bar.height + 8), ready ? Color.white : new Color(1f, 1f, 1f, 0.35f));

            string head = ready ? "SPACE  trim the sails" : skill.BoostRemaining > 0f ? $"Boost {skill.BoostRemaining:0.0}s" : "Trimming...";
            if (Time.time - skill.LastTrimTime < 1.2f) head = skill.LastTrimResult + "!";
            GUI.Label(new Rect(r.x, r.y + 3, r.width, 22), head, center);
        }

        void DrawCards(UpgradeDirector up, float W, float H)
        {
            Fill(new Rect(0, 0, W, H), new Color(0f, 0f, 0f, 0.45f));
            int left = up.Chooser ? up.Chooser.PendingLevels : 0;
            GUI.Label(new Rect(0, H * 0.18f, W, 44), "LEVEL UP - choose an upgrade", title);
            GUI.Label(new Rect(0, H * 0.18f + 44, W, 24), $"{left} to pick   -   click or press 1 / 2 / 3   -   auto-pick in {up.AutoPickRemaining:0}s", center);

            float cw = 230f, ch = 250f, gap = 26f;
            float total = up.Offer.Count * cw + (up.Offer.Count - 1) * gap;
            float x = W * 0.5f - total * 0.5f, y = H * 0.5f - ch * 0.5f + 20f;
            for (int i = 0; i < up.Offer.Count; i++)
            {
                var card = up.Offer[i];
                var r = new Rect(x + i * (cw + gap), y, cw, ch);
                bool hover = r.Contains(Event.current.mousePosition);
                Fill(r, hover ? new Color(0.95f, 0.8f, 0.35f, 0.95f) : new Color(0.75f, 0.6f, 0.3f, 0.9f));
                Fill(new Rect(r.x + 4, r.y + 4, r.width - 8, r.height - 8), new Color(0.12f, 0.09f, 0.06f, 0.96f));
                GUI.Label(new Rect(r.x, r.y + 14, r.width, 22), $"[{i + 1}]", center);
                GUI.Label(new Rect(r.x + 14, r.y + 44, r.width - 28, 54), card.title, cardTitle);
                GUI.Label(new Rect(r.x + 16, r.y + 104, r.width - 32, 130), card.description, cardText);
                if (GUI.Button(r, GUIContent.none, GUIStyle.none)) up.Pick(i);
            }
        }

        // ---------- haven and results ----------

        Vector2 havenScroll;

        void DrawHaven(RunDirector run, float W, float H)
        {
            float ph = Mathf.Min(540f, H - 24f);
            var r = new Rect(W * 0.5f - 330, H * 0.5f - ph * 0.5f, 660, ph);
            Fill(r, new Color(0.06f, 0.05f, 0.04f, 0.9f));
            GUI.Label(new Rect(r.x, r.y + 14, r.width, 44), "SAFE HAVEN", title);
            GUI.Label(new Rect(r.x + 30, r.y + 62, r.width - 60, 60),
                "Sail out, raid the target, and bring the cargo home. Sailing well earns XP: trim the sails on time (Space) " +
                "and shave past rocks. Every 2 minutes you can spend levels on upgrades.", new GUIStyle(small) { wordWrap = true, fontSize = 13 });

            GUI.Label(new Rect(r.x + 30, r.y + 124, 400, 24), $"Trinkets  (wear up to {Trinkets.MaxEquipped})", label);
            var owned = Trinkets.Owned;
            var listRect = new Rect(r.x + 30, r.y + 152, r.width - 60, Mathf.Max(80f, r.height - 250f));
            Fill(listRect, new Color(0f, 0f, 0f, 0.35f));
            if (owned.Count == 0)
            {
                GUI.Label(listRect, "None yet - bring cargo home to find some.", center);
            }
            else
            {
                // Group copies of the same trinket.
                var seen = new System.Collections.Generic.List<string>();
                foreach (var id in owned) if (!seen.Contains(id)) seen.Add(id);
                var view = new Rect(0, 0, listRect.width - 20, seen.Count * 46);
                havenScroll = GUI.BeginScrollView(listRect, havenScroll, view);
                for (int i = 0; i < seen.Count; i++)
                {
                    var t = Trinkets.Get(seen[i]);
                    if (t == null) continue;
                    int copies = 0;
                    foreach (var id in owned) if (id == t.id) copies++;
                    bool on = Trinkets.IsEquipped(t.id);
                    var row = new Rect(6, i * 46 + 4, view.width - 12, 40);
                    Fill(row, on ? new Color(0.45f, 0.35f, 0.12f, 0.8f) : new Color(1f, 1f, 1f, 0.05f));
                    GUI.Label(new Rect(row.x + 10, row.y + 2, 300, 20), t.title + (copies > 1 ? $"  x{copies}" : ""), label);
                    GUI.Label(new Rect(row.x + 10, row.y + 20, 420, 20), t.description, small);
                    if (GUI.Button(new Rect(row.xMax - 100, row.y + 6, 92, 28), on ? "Wearing" : "Wear", button)) Trinkets.ToggleEquip(t.id);
                }
                GUI.EndScrollView();
            }

            if (GUI.Button(new Rect(r.x + r.width * 0.5f - 120, r.yMax - 76, 240, 50), "SET SAIL", button)) run.SetSail();
            GUI.Label(new Rect(r.x, r.yMax - 22, r.width, 20), "W/S sails   A/D steer   RMB aim   LMB fire   Space trim   H help", new GUIStyle(small) { alignment = TextAnchor.MiddleCenter });
        }

        void DrawResults(RunDirector run, float W, float H)
        {
            bool won = run.Phase == RunPhase.Won;
            Fill(new Rect(0, 0, W, H), new Color(0f, 0f, 0f, 0.5f));
            float ph = Mathf.Min(460f, H - 24f);
            var r = new Rect(W * 0.5f - 280, H * 0.5f - ph * 0.5f, 560, ph);
            Fill(r, new Color(0.06f, 0.05f, 0.04f, 0.92f));
            GUI.Label(new Rect(r.x, r.y + 18, r.width, 44), won ? "HOME SAFE" : "ALL HANDS LOST", title);

            float y = r.y + 80;
            void Line(string text) { GUI.Label(new Rect(r.x + 40, y, r.width - 80, 24), text, label); y += 28; }
            Line($"Target: {run.EncounterName}");
            Line($"Time: {Clock(run.Elapsed)}");
            Line($"Ships and forts sunk: {run.ShipsSunk}");
            if (me != null) Line($"Level reached: {me.Level}   ({me.loadout.Spec.name})");
            if (won)
            {
                Line($"Cargo delivered: {run.CargoDelivered}   ({run.CargoDelivered * 100} gold)");
                if (run.CaptainsTotal > 1) Line($"Captains home: {run.CaptainsReturned}/{run.CaptainsTotal}");
                y += 8;
                GUI.Label(new Rect(r.x + 40, y, r.width - 80, 24), "Trinkets found:", label); y += 26;
                foreach (var id in run.TrinketsFound)
                {
                    var t = Trinkets.Get(id);
                    GUI.Label(new Rect(r.x + 60, y, r.width - 100, 22), $"{t.title} - {t.description}", small); y += 22;
                }
                foreach (var id in run.TrinketsBroken)
                {
                    var t = Trinkets.Get(id);
                    GUI.color = new Color(1f, 0.5f, 0.45f);
                    GUI.Label(new Rect(r.x + 60, y, r.width - 100, 22), $"{t.title} - broken on the way home", small); y += 22;
                    GUI.color = Color.white;
                }
            }
            else
            {
                y += 8;
                GUI.Label(new Rect(r.x + 40, y, r.width - 80, 44), "Your trinkets are safe in the haven. The cargo is at the bottom of the sea.",
                    new GUIStyle(small) { wordWrap = true, fontSize = 13 });
            }

            if (GUI.Button(new Rect(r.x + r.width * 0.5f - 120, r.yMax - 72, 240, 48), "BACK TO THE HAVEN", button)) run.Restart();
        }
    }
}
