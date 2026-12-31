using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Naval
{
    /// <summary>
    /// The haven laid out for a phone: the whole screen, what's worn and SET SAIL down the left, the open tab on the right.
    /// The collection and the shop scroll under the finger (<see cref="UIKit.Scroller"/>), and their cards are as tall as
    /// their text at a size that can be read.
    /// </summary>
    public partial class RunHUD
    {
        readonly UIKit.Scroller collectionScroll = new(), shopScroll = new();
        readonly CardGrid collectionGrid = new(), shopGrid = new();

        /// <summary>Where each card of a scrolling grid goes: every row is as tall as its tallest card. Measuring all the
        /// texts takes a while, so it's kept until the width or what's in the grid changes.</summary>
        class CardGrid
        {
            const float Gap = 10f;
            public int Cols { get; private set; } = 1;
            public float CardW { get; private set; }
            public float Height { get; private set; }
            readonly List<float> tops = new(), heights = new();
            int key = int.MinValue;

            public void Measure(float width, float least, int count, int contents, System.Func<int, float, float> height)
            {
                int k = (Mathf.RoundToInt(width), Mathf.RoundToInt(UIKit.Scale * 100f), count, contents).GetHashCode();
                if (k == key) return;
                key = k;
                Cols = Mathf.Max(2, Mathf.FloorToInt((width + Gap) / (least + Gap)));
                CardW = (width - (Cols - 1) * Gap) / Cols;
                tops.Clear(); heights.Clear();
                float y = 0f;
                for (int i = 0; i < count; i += Cols)
                {
                    float h = 0f;
                    for (int j = i; j < Mathf.Min(count, i + Cols); j++) h = Mathf.Max(h, height(j, CardW));
                    tops.Add(y); heights.Add(h);
                    y += h + Gap;
                }
                Height = Mathf.Max(0f, y - Gap);
            }

            public Rect At(int i, Rect view, float scrolled) =>
                new(view.x + (i % Cols) * (CardW + Gap), view.y + tops[i / Cols] - scrolled, CardW, heights[i / Cols]);
        }

        void DrawHavenTouch(RunDirector run, float W, float H)
        {
            UIKit.Dim(new Vector2(W, H), 0.45f);
            var p = UIKit.FullPanel(new Vector2(W, H));
            const float side = 236f;
            float x = p.x + UIKit.Pad, y = p.y + 12f;

            // The left column: back and settings, the title, what's worn, SET SAIL.
            if (UIKit.Button(new Rect(x, y, side - 68f, 46f), "BACK", false, 17)) titlePassed = false;
            var gearR = new Rect(x + side - 60f, y, 60f, 46f);
            if (UIKit.Button(gearR, "", havenSettings, 11)) havenSettings = !havenSettings;
            var gear = TrinketIcons.Load("UI", "SettingsGear");
            if (gear != null)
            {
                var old = GUI.color; GUI.color = UIKit.Cream;
                GUI.DrawTexture(new Rect(gearR.center.x - 14f, gearR.center.y - 14f, 28f, 28f), gear, ScaleMode.ScaleToFit, true);
                GUI.color = old;
            }
            if (GameSettings.NeedsName) GameSettings.HintDiamond(gearR.xMax - 8f, gearR.y + 6f, 12f);
            y += 54f;
            UIKit.Text(new Rect(x, y, side, 30f), "SAFE HAVEN", 24, UIKit.Gold, true, TextAnchor.MiddleCenter);
            y += 32f;
            string line = Notoriety.Level > 0
                ? $"{Notoriety.Label}: every voyage is {Mathf.RoundToInt(BalanceConfig.I.notorietyStep * Notoriety.Level * 100f)}% harder."
                : $"Beat {run.havenOpensAfter} targets, then escape into a haven to keep every trinket you find.";
            float lineH = UIKit.TextHeight(line, 13, side);
            UIKit.Text(new Rect(x, y, side, lineH + 2f), line, 13, UIKit.Muted, false, TextAnchor.UpperCenter, true);
            y += lineH + 12f;

            var sail = new Rect(x, p.yMax - UIKit.Pad - 64f, side, 64f);
            DrawWorn(new Rect(x, y, side, sail.y - 12f - y));
            var ns = NetSession.Instance;
            if (UIKit.Button(sail, "SET SAIL", true, 24, enabled: !(ns != null && ns.Busy))) run.SetSail();

            // The right side: the tabs, then the open one.
            float rx = x + side + UIKit.Pad;
            UIKit.Box(new Rect(rx - UIKit.Pad * 0.5f - 0.75f, p.y + UIKit.Pad, 1.5f, p.height - UIKit.Pad * 2f), UIKit.WithAlpha(UIKit.Edge, 0.35f));
            float rw = p.xMax - UIKit.Pad - rx;
            if (havenTab == HavenTab.Crew) havenTab = HavenTab.Equipment;   // a phone sails alone
            const float th = 46f;
            float tw = (rw - 2f * UIKit.Gap) / 3f;
            for (int i = 0; i < 3; i++)
            {
                var id = i == 0 ? HavenTab.Equipment : i == 1 ? HavenTab.Shop : HavenTab.Leaderboard;
                if (UIKit.Button(new Rect(rx + i * (tw + UIKit.Gap), p.y + 12f, tw, th), id.ToString().ToUpperInvariant(), havenTab == id, 16)) havenTab = id;
            }
            float cy = p.y + 12f + th + 12f;
            var c = new Rect(rx, cy, rw, p.yMax - UIKit.Pad - cy);
            switch (havenTab)
            {
                case HavenTab.Shop: DrawShopTouch(c); break;
                case HavenTab.Leaderboard: Leaderboard.DrawTable(c); break;
                default: DrawCollectionTouch(c); break;
            }
        }

        /// <summary>The slots, one under the other; with more than three (bags and chests) in two columns.</summary>
        void DrawWorn(Rect r)
        {
            int slots = Trinkets.Slots, cols = slots > 3 ? 2 : 1, rows = Mathf.CeilToInt(slots / (float)cols);
            var equipped = Trinkets.Equipped;
            UIKit.Heading(new Rect(r.x, r.y, r.width, 16f), equipped.Count > 0 ? $"WORN {equipped.Count} / {slots}  ·  TAP TO REMOVE" : $"WORN 0 / {slots}");
            float top = r.y + 22f, gap = 6f, w = (r.width - (cols - 1) * gap) / cols, h = Mathf.Min(58f, (r.yMax - top - (rows - 1) * gap) / rows);
            for (int i = 0; i < slots; i++)
            {
                var sr = new Rect(r.x + (i % cols) * (w + gap), top + (i / cols) * (h + gap), w, h);
                var t = i < equipped.Count ? Trinkets.Get(equipped[i]) : null;
                if (t == null)
                {
                    UIKit.Box(sr, new Color(0f, 0f, 0f, 0.3f), 10f);
                    UIKit.Outline(sr, new Color(1f, 1f, 1f, 0.1f), 1f, 10f);
                    UIKit.Text(sr, "empty slot", 14, UIKit.Muted, false, TextAnchor.MiddleCenter);
                    continue;
                }
                UIKit.Box(sr, UIKit.Over(sr) ? UIKit.WithAlpha(UIKit.Crimson, 0.9f) : UIKit.WithAlpha(UIKit.CrimsonDeep, 0.92f), 10f);
                UIKit.Outline(sr, UIKit.WithAlpha(UIKit.Gold, 0.7f), 1.5f, 10f);
                float icon = Mathf.Min(h - 10f, cols > 1 ? 34f : 46f);
                TrinketIcons.Draw(new Rect(sr.x + 6f, sr.center.y - icon * 0.5f, icon, icon), t);
                float tx = sr.x + icon + 12f, room = sr.xMax - 4f - tx;
                int size = cols > 1 ? 13 : 16;
                UIKit.Text(new Rect(tx, sr.y, room, h), UIKit.FitBlock(t.title, size, room, h, true), size, UIKit.Gold, true, TextAnchor.MiddleLeft, true);
                if (UIKit.Tap(sr)) { Trinkets.ToggleEquip(t.id); return; }
            }
        }

        const float CardIcon = 50f, CardText = 14f;

        static int CollectionKey()
        {
            int k = 17;
            foreach (var id in Trinkets.Owned) k = k * 31 + id.GetHashCode();
            return k;
        }

        static float DescHeight(Trinket t, float cw) => UIKit.TextHeight(TouchControls.Words(t.description), (int)CardText, cw - 20f);

        /// <summary>Equipment: every trinket there is, the ones found first to read and to put on.</summary>
        void DrawCollectionTouch(Rect c)
        {
            var owned = Trinkets.Owned;
            var equipped = Trinkets.Equipped;
            var sorted = Trinkets.ByTier;
            int found = 0;
            foreach (var t in sorted) if (owned.Contains(t.id)) found++;
            UIKit.Heading(new Rect(c.x, c.y, c.width - 120f, 18f), "COLLECTION  ·  TAP TO WEAR");
            UIKit.Text(new Rect(c.x, c.y, c.width, 18f), $"found {found} / {sorted.Count}", 14, UIKit.Muted, false, TextAnchor.MiddleRight);

            var view = new Rect(c.x, c.y + 26f, c.width - 14f, c.yMax - c.y - 26f);
            collectionGrid.Measure(view.width, 220f, sorted.Count, CollectionKey(),
                (i, cw) => 10f + CardIcon + (owned.Contains(sorted[i].id) ? 6f + DescHeight(sorted[i], cw) : 0f) + 12f);
            collectionScroll.Update(view, collectionGrid.Height, !havenSettings);
            bool full = equipped.Count >= Trinkets.Slots;
            UIKit.BeginClip(view);
            string toggle = null;
            for (int i = 0; i < sorted.Count; i++)
            {
                var cr = collectionGrid.At(i, view, collectionScroll.Pos);
                if (cr.yMax < view.y || cr.y > view.yMax) continue;
                var t = sorted[i];
                int copies = 0;
                foreach (var id in owned) if (id == t.id) copies++;
                bool have = copies > 0, on = have && Trinkets.IsEquipped(t.id), hover = have && UIKit.Over(cr);
                Color tier = Trinkets.TierColor(t.tier);
                UIKit.Box(cr, on ? UIKit.WithAlpha(UIKit.CrimsonDeep, 0.92f) : new Color(1f, 0.86f, 0.76f, !have ? 0.02f : hover ? 0.12f : 0.05f), 10f);
                if (have) UIKit.Outline(cr, on ? UIKit.WithAlpha(UIKit.Gold, 0.75f) : UIKit.WithAlpha(tier, hover ? 0.9f : 0.5f), 1.5f, 10f);
                TrinketIcons.Draw(new Rect(cr.x + 8f, cr.y + 8f, CardIcon, CardIcon), t, !have);
                float tx = cr.x + CardIcon + 16f, tw = cr.xMax - 8f - tx;
                string name = have ? (copies > 1 ? $"{t.title} ×{copies}" : t.title) : "Undiscovered";
                int ns = UIKit.FitSizeLine(name, 16, tw, true, 13);
                UIKit.Text(new Rect(tx, cr.y + 10f, tw, 22f), UIKit.Fit(name, ns, tw, true), ns, on ? UIKit.Gold : have ? UIKit.Cream : UIKit.Muted, true);
                UIKit.Text(new Rect(tx, cr.y + 33f, tw, 18f), Trinkets.TierName(t.tier), 13, have ? tier : UIKit.WithAlpha(tier, 0.5f), true);
                if (!have) continue;
                bool blocked = !on && full && (t.slots == 0 || equipped.Count >= Trinkets.MaxSlots);
                string state = on ? (copies > 1 ? $"WORN ×{Mathf.Min(copies, Trinkets.MaxStack)}" : "WORN") : blocked ? "slots full" : "TAP TO WEAR";
                if (tw - UIKit.TextWidth(Trinkets.TierName(t.tier), 13, true) - 10f > UIKit.TextWidth(state, 13, true))
                    UIKit.Text(new Rect(tx, cr.y + 33f, tw, 18f), state, 13, on ? UIKit.Gold : UIKit.Muted, true, TextAnchor.MiddleRight);
                float dy = cr.y + 14f + CardIcon;
                UIKit.Text(new Rect(cr.x + 10f, dy, cr.width - 20f, cr.yMax - dy - 4f), TouchControls.Words(t.description), (int)CardText, UIKit.Cream, false, TextAnchor.UpperLeft, true);
                if (UIKit.Tap(cr)) toggle = t.id;
            }
            UIKit.EndClip();
            collectionScroll.Bar(new Rect(c.xMax - 6f, view.y, 6f, view.height), view.height, collectionGrid.Height);
            if (toggle != null) Trinkets.ToggleEquip(toggle);
        }

        void DrawShopTouch(Rect c)
        {
            var have = new int[Hold.All.Length];
            for (int i = 0; i < have.Length; i++) have[i] = Hold.Count(Hold.All[i]);
            DrawGoodsRow(new Rect(c.x, c.y, c.width, 46f), have, false);
            float y = c.y + 56f;
            UIKit.Heading(new Rect(c.x, y, c.width - 250f, 18f), "FOR TRADE");
            UIKit.Text(new Rect(c.x, y, c.width, 18f), "new stock after every voyage home", 13, UIKit.Muted, false, TextAnchor.MiddleRight);
            y += 26f;

            var stock = Hold.Stock;
            int key = 17;
            foreach (var id in stock) key = key * 31 + id.GetHashCode();
            const float foot = 58f;   // the price and TRADE
            var view = new Rect(c.x, y, c.width - 14f, c.yMax - y);
            shopGrid.Measure(view.width, 236f, stock.Count, key, (i, cw) => { var t = Trinkets.Get(stock[i]); return t == null ? 0f : 14f + CardIcon + DescHeight(t, cw) + 8f + foot; });
            shopScroll.Update(view, shopGrid.Height, !havenSettings);
            UIKit.BeginClip(view);
            Trinket bought = null;
            for (int i = 0; i < stock.Count; i++)
            {
                var t = Trinkets.Get(stock[i]);
                if (t == null) continue;
                var cr = shopGrid.At(i, view, shopScroll.Pos);
                if (cr.yMax < view.y || cr.y > view.yMax) continue;
                bool sold = Hold.Sold(t.id), afford = Hold.CanAfford(t);
                Color tier = Trinkets.TierColor(t.tier);
                UIKit.Box(cr, sold ? new Color(0f, 0f, 0f, 0.3f) : new Color(1f, 0.86f, 0.76f, 0.05f), 10f);
                UIKit.Outline(cr, UIKit.WithAlpha(tier, sold ? 0.2f : 0.6f), 1.5f, 10f);
                TrinketIcons.Draw(new Rect(cr.x + 8f, cr.y + 8f, CardIcon, CardIcon), t, sold);
                float tx = cr.x + CardIcon + 16f, tw = cr.xMax - 8f - tx;
                int ns = UIKit.FitSizeLine(t.title, 16, tw, true, 13);
                UIKit.Text(new Rect(tx, cr.y + 10f, tw, 22f), UIKit.Fit(t.title, ns, tw, true), ns, sold ? UIKit.Muted : UIKit.Cream, true);
                UIKit.Text(new Rect(tx, cr.y + 33f, tw, 18f), Trinkets.TierName(t.tier), 13, UIKit.WithAlpha(tier, sold ? 0.5f : 1f), true);
                float dy = cr.y + 14f + CardIcon, by = cr.yMax - foot;
                UIKit.Text(new Rect(cr.x + 10f, dy, cr.width - 20f, by - dy), TouchControls.Words(t.description), (int)CardText, sold ? UIKit.Muted : UIKit.Cream, false, TextAnchor.UpperLeft, true);

                var buy = new Rect(cr.xMax - 88f, cr.yMax - 52f, 82f, 44f);
                float px = cr.x + 8f;
                foreach (var (g, n) in Hold.Price(t))
                {
                    DrawGoodsIcon(new Rect(px, buy.center.y - 9f, 18f, 18f), g, sold ? 0.3f : 1f);
                    UIKit.Text(new Rect(px + 21f, buy.y, 26f, buy.height), n.ToString(), 15, sold ? UIKit.Muted : Hold.Count(g) >= n ? UIKit.Cream : UIKit.Red, true);
                    px += 21f + UIKit.TextWidth(n.ToString(), 15, true) + 6f;
                }
                if (sold) UIKit.Text(buy, "SOLD", 15, UIKit.Muted, true, TextAnchor.MiddleCenter);
                else if (UIKit.Button(buy, "TRADE", afford, 14, afford)) bought = t;
            }
            UIKit.EndClip();
            shopScroll.Bar(new Rect(c.xMax - 6f, view.y, 6f, view.height), view.height, shopGrid.Height);
            if (bought == null || !Hold.Buy(bought)) return;
            Sfx.Play(Sfx.Kind.Fanfare, Camera.main ? Camera.main.transform.position : Vector3.zero, 0.5f);
            RunLog.PostLocal($"Traded for the {bought.title}", Trinkets.TierColor(bought.tier));
        }
    }
}
