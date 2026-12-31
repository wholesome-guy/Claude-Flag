using System.Collections.Generic;
using UnityEngine;

namespace Naval
{
    /// <summary>
    /// The ship's stats down the left of the screen while upgrade cards are up: hull, speed and cargo, every
    /// gun with its damage, reload and who fires it (the crew or you), one-use abilities and summons, and the
    /// passive traits cards and trinkets gave. Hovering a card previews it: anything it would change shows
    /// the current value, an arrow and the new value in green, and new rows are marked NEW.
    /// </summary>
    public static class StatsPanel
    {
        public const float Width = 290f;
        const float RowH = 24f, HeadH = 26f, Pad = 18f;

        static bool draw;
        static float y, x0, w;
        /// <summary>Rows that would end below this are not drawn (the panel is full).</summary>
        static float limit;

        /// <summary>Draw it for <paramref name="c"/>; <paramref name="preview"/> is the hovered card (or null).
        /// <paramref name="top"/> and <paramref name="bottom"/> are the screen's usable edges.</summary>
        public static void Draw(Captain c, UpgradeCard preview, float top, float bottom, int rarity = 0)
        {
            if (c == null) return;
            var L = c.loadout;
            ShipLoadout P = null;
            if (preview != null) { P = L.Clone(); UpgradeCards.ApplyTo(P, preview, rarity); }

            // Measure, then draw in a panel that fits.
            draw = false; y = 0f; x0 = 0f; w = Width - Pad * 2f;
            Body(c, L, P);
            float h = y + Pad * 2f;
            // Always starts just under the kill counter (top left) and grows downward: when it outgrows the space
            // above the ship card it carries on over the dimmed card instead of jumping to a new spot (playtest
            // 28 Dec: it used to re-centre and slide down as cards were picked). A ship with more traits than the
            // whole height holds is drawn smaller (down to 75%) rather than cut off; past that the bottom is clipped.
            float lo = TouchControls.On ? UIKit.Pad : NavalHUD.UnderTopRow + (GameSettings.ShowFps ? 22f : 0f), hi = bottom;   // below the FPS readout when it's on
            float s = 1f;
            if (h > hi - lo) s = Mathf.Max(0.75f, (hi - lo) / h);
            float hu = Mathf.Min(h, (hi - lo) / s);   // panel height before the shrink
            var r = new Rect(UIKit.SafeL + UIKit.Pad, lo, Width, hu);
            var m = GUI.matrix;
            if (s < 1f)
                GUI.matrix = m * Matrix4x4.Translate(new Vector3(r.x, r.y, 0f)) * Matrix4x4.Scale(new Vector3(s, s, 1f)) * Matrix4x4.Translate(new Vector3(-r.x, -r.y, 0f));
            UIKit.Panel(r, preview != null ? UIKit.WithAlpha(UIKit.Gold, 0.8f) : null, 12f, UIKit.InkDeep);
            draw = true; y = r.y + Pad; x0 = r.x + Pad;
            // Overflow is cut row by row, not with GUI.BeginClip: UIKit draws text at screen resolution with the
            // matrix scale undone, so a clip rect in layout units hid every label below ~1/Scale of the panel
            // (playtest 12: weapon and special names missing at 1080p while their icons still drew).
            limit = r.yMax - Pad * 0.5f;
            Body(c, L, P);
            GUI.matrix = m;
        }

        /// <summary>The same stats as a page to scroll (the phone's pause menu), in bigger text.</summary>
        public static void DrawPage(Captain c, Rect view, UIKit.Scroller scroll)
        {
            if (c == null) return;
            UIKit.Boost = 3;
            w = view.width - 14f;
            draw = false; y = 0f; x0 = view.x;
            Body(c, c.loadout, null);
            float h = y + 8f;
            scroll.Update(view, h);
            UIKit.BeginClip(view);
            draw = true; y = view.y - scroll.Pos; limit = float.MaxValue;
            Body(c, c.loadout, null);
            UIKit.EndClip();
            scroll.Bar(new Rect(view.xMax - 6f, view.y, 6f, view.height), view.height, h);
            UIKit.Boost = 0;
        }

        static void Body(Captain c, ShipLoadout L, ShipLoadout P)
        {
            var now = c.StatsFor(L);
            var then = P != null ? c.StatsFor(P) : now;
            bool pv = P != null;

            // Title: the hull and level.
            string hull = L.Spec.name, hullThen = pv ? P.Spec.name : hull;
            if (draw)
            {
                UIKit.Text(new Rect(x0, y, w, 22), "YOUR SHIP", 17, UIKit.Gold, true);
                string sub = hull != hullThen ? $"{hull}  →  {hullThen}" : hull;
                UIKit.Text(new Rect(x0, y + 22, w, 16), UIKit.Fit($"{sub}  ·  Level {c.Level}", 11, w, hull != hullThen), 11, hull != hullThen ? UIKit.Green : UIKit.Muted, hull != hullThen);
                if (pv) UIKit.Text(new Rect(x0, y + 2, w, 18), "PREVIEW", 10, UIKit.Gold, true, TextAnchor.MiddleRight);
            }
            y += 44f;

            Head("HULL");
            Row("CardIcons", "hull", "Max hull", Num.Show(now.maxHull), Num.Show(then.maxHull), worse: then.maxHull < now.maxHull);
            if (now.regen > 0.01f || then.regen > 0.01f)
                Row("CardIcons", "carpenter", "Repairs", $"{Num.Show(now.regen)}/s", $"{Num.Show(then.regen)}/s", now.regen <= 0.01f, worse: then.regen < now.regen);
            if (now.takenMul < 0.999f || then.takenMul < 0.999f)
                Row("CardIcons", "ironbands", "Damage taken", Pct(now.takenMul - 1f), Pct(then.takenMul - 1f), now.takenMul >= 0.999f, worse: then.takenMul > now.takenMul);   // lower is better
            Row("CardIcons", "winds", "Top speed", $"{now.speed * 1.944f:0} kn", $"{then.speed * 1.944f:0} kn", worse: then.speed < now.speed);
            Row("CardIcons", "rudder", "Turning", $"{now.turn:0}°/s", $"{then.turn:0}°/s", worse: then.turn < now.turn);
            Row("CardIcons", "hold", "Cargo hold", now.cargo.ToString(), then.cargo.ToString(), worse: then.cargo < now.cargo);

            Head("GUNS");
            var PL = pv ? P : L;
            Gun("broadside", "Broadsides", true, true,
                $"{Num.Show(now.broadside)} ×{now.cannonsPerSide}", $"{Num.Show(then.broadside)} ×{then.cannonsPerSide}",
                now.broadsideReload, then.broadsideReload, L.autoBroadside, PL.autoBroadside,
                now.broadside * now.cannonsPerSide, then.broadside * then.cannonsPerSide);
            Gun("chase", "Chase guns", L.HasChase, PL.HasChase, Num.Show(now.chase), Num.Show(then.chase),
                now.chaseReload, then.chaseReload, L.autoChase, PL.autoChase, now.chase, then.chase);
            Gun("swivel", "Swivel guns", L.HasSwivels, PL.HasSwivels, Num.Show(now.swivel), Num.Show(then.swivel),
                now.swivelReload, then.swivelReload, L.autoSwivel, PL.autoSwivel, now.swivel, then.swivel);
            Gun("mortar", "Mortar", L.HasMortar, PL.HasMortar,
                Num.Show(now.mortar) + (L.extraShells > 0 ? $" ×{1 + L.extraShells}" : ""),
                Num.Show(then.mortar) + (PL.extraShells > 0 ? $" ×{1 + PL.extraShells}" : ""),
                now.mortarReload, then.mortarReload, L.autoMortar, PL.autoMortar,
                now.mortar * (1 + L.extraShells), then.mortar * (1 + PL.extraShells));
            Gun("barrel", "Barrels", L.HasBarrels, PL.HasBarrels,
                Num.Show(now.barrel) + (L.barrelsPerDrop > 1 ? $" ×{L.barrelsPerDrop}" : ""),
                Num.Show(then.barrel) + (PL.barrelsPerDrop > 1 ? $" ×{PL.barrelsPerDrop}" : ""),
                now.barrelReload, then.barrelReload, false, false,
                now.barrel * L.barrelsPerDrop, then.barrel * PL.barrelsPerDrop);
            if (L.ram || PL.ram) Row("CardIcons", "ram", "Iron ram", "fitted", "fitted", !L.ram, "HAND");

            // One-use abilities (E) and summons.
            var a = Specials(L);
            var b = pv ? Specials(P) : a;
            if (a.Count > 0 || b.Count > 0)
            {
                Head(TouchControls.On ? "SPECIALS" : "SPECIALS  (E)");
                Merge(a, b);
            }

            var ta = Traits(L);
            var tb = pv ? Traits(P) : ta;
            if (ta.Count > 0 || tb.Count > 0)
            {
                Head("TRAITS");
                Merge(ta, tb);
            }
        }

        // ---------- rows ----------

        static void Head(string text)
        {
            y += 6f;
            if (draw && y + HeadH - 6f <= limit)
            {
                UIKit.Text(new Rect(x0, y, w, 16), text, 10, UIKit.Muted, true);
                UIKit.Line(new Rect(x0, y + 18, w, 1f), UIKit.WithAlpha(UIKit.Gold, 0.3f));
            }
            y += HeadH - 6f;
        }

        /// <summary>A gun row: icon, name, damage and CREW or HAND, with its reload on a small line under the name;
        /// anything the card changes shows old → new.</summary>
        static void Gun(string icon, string label, bool has, bool hasThen, string dmg, string dmgThen, float reload, float reloadThen, bool crew, bool crewThen,
            float total, float totalThen)
        {
            if (!has && !hasThen) return;
            string rl = $"{reload:0.0}s", rlThen = $"{reloadThen:0.0}s";
            // Losing the gun, or less damage per shot (all balls counted), is worse; a longer reload is worse too.
            bool worse = has && (!hasThen || totalThen < total - 0.01f);
            Row("GunIcons", icon, label, dmg, dmgThen, !has, crew ? "CREW" : "HAND", crewThen ? "CREW" : "HAND", rl != rlThen && has, worse);
            if (draw && y + 11f <= limit)
            {
                float lx = x0 + 26f, ly = y - 3f;
                if (rl == rlThen || !has) UIKit.Text(new Rect(lx, ly, 140f, 13f), $"reload {rlThen}", 10, UIKit.Muted);
                else UIKit.Text(new Rect(lx, ly, 160f, 13f), $"reload {rl}  →  {rlThen}", 10, reloadThen > reload ? UIKit.Red : UIKit.Green, true);
            }
            y += 11f;
        }

        /// <summary>One line. When <paramref name="then"/> differs from <paramref name="now"/> it shows "now → then",
        /// green when it's better and red when <paramref name="worse"/>; <paramref name="isNew"/> marks a row the card
        /// adds. <paramref name="tag"/> is CREW/HAND.</summary>
        static void Row(string folder, string icon, string label, string now, string then, bool isNew = false, string tag = null, string tagThen = null,
            bool alsoChanged = false, bool worse = false)
        {
            // Laid out right to left, measured at the size the text is drawn at (font sizes round differently at
            // 1280x720, 1920x1080 and 2560x1440): the CREW/HAND tag, the value, the NEW badge; the label gets what's
            // left and wraps onto a second line rather than run under the value (playtest 11: long special and trait
            // names overlapped their values at 1920x1080). Both passes run this, so the measured height is exact.
            float lx = x0 + 26f, right = x0 + w;
            string tg = tagThen ?? tag;
            float tagW = tg != null ? UIKit.TextWidth(tg, 9, true) + 10f : 0f;
            if (tg != null) right -= tagW + 6f;
            bool arrow = now != then && !isNew;
            float thenW = UIKit.TextWidth(then, 12, true);
            float nowW = arrow ? UIKit.TextWidth(now, 11) : 0f;
            float newW = isNew ? UIKit.TextWidth("NEW", 9, true) + 10f : 0f;
            float labelW = UIKit.TextWidth(label, 12);
            float LabelRoom(float valueW) => right - valueW - 8f - lx - (isNew ? newW + 6f : 0f);
            float room = LabelRoom(arrow ? thenW + 24f + nowW : thenW);
            // Tight: the old value goes (the arrow and its colour still say it changed) before the label wraps.
            bool showOld = arrow;
            if (arrow && labelW > room) { showOld = false; room = LabelRoom(thenW + 24f); }
            room = Mathf.Max(60f, room);
            bool wraps = labelW > room;
            float h = RowH - 2f;
            if (wraps) h = Mathf.Max(h, UIKit.TextHeight(label, 12, room) + 4f);
            float mid = y + h * 0.5f;

            if (draw && y + h + (alsoChanged || folder == "GunIcons" ? 11f : 0f) <= limit)
            {
                bool changed = now != then || isNew || alsoChanged || (tagThen != null && tag != tagThen);
                var hue = worse ? UIKit.Red : UIKit.Green;
                var row = new Rect(x0 - 6f, y, w + 12f, h + (alsoChanged || folder == "GunIcons" ? 11f : 0f));
                if (changed) UIKit.Box(row, new Color(hue.r, hue.g, hue.b, 0.14f), 6f);
                var tex = TrinketIcons.Load(folder, icon);
                if (tex != null) GUI.DrawTexture(new Rect(x0, mid - 10f, 20f, 20f), tex, ScaleMode.ScaleToFit, true);
                UIKit.Text(new Rect(lx, y, wraps ? room : labelW + 4f, h), label, 12, UIKit.Cream, false, TextAnchor.MiddleLeft, wraps);

                if (tg != null)
                {
                    bool tagChanged = tag != tg;
                    var tc = tg == "CREW" ? (tagChanged ? UIKit.Green : new Color(0.62f, 0.8f, 0.86f)) : UIKit.Muted;
                    var pr = new Rect(x0 + w - tagW, mid - 7f, tagW, 14f);
                    UIKit.Box(pr, UIKit.WithAlpha(tc, 0.18f), 7f);
                    UIKit.Outline(pr, UIKit.WithAlpha(tc, 0.7f), 1f, 7f);
                    UIKit.Text(pr, tg, 9, tc, true, TextAnchor.MiddleCenter);
                }
                if (isNew)
                {
                    var nr = new Rect(lx + Mathf.Min(labelW, room) + 6f, mid - 7f, newW, 14f);
                    UIKit.Box(nr, UIKit.WithAlpha(UIKit.Green, 0.85f), 7f);
                    UIKit.Text(nr, "NEW", 9, new Color(0.04f, 0.15f, 0.06f), true, TextAnchor.MiddleCenter);
                }
                if (!arrow)
                    UIKit.Text(new Rect(right - thenW - 2f, y, thenW + 2f, h), then, 12, isNew ? UIKit.Green : UIKit.Gold, true, TextAnchor.MiddleRight);
                else
                {
                    // "old → new": the new value in green (red if worse), the old one muted before it.
                    UIKit.Text(new Rect(right - thenW - 2f, y, thenW + 2f, h), then, 12, hue, true, TextAnchor.MiddleRight);
                    UIKit.Text(new Rect(right - thenW - 22f, y, 20f, h), "→", 12, hue, true, TextAnchor.MiddleCenter);
                    if (showOld) UIKit.Text(new Rect(right - thenW - 24f - nowW, y, nowW + 2f, h), now, 11, UIKit.Muted, false, TextAnchor.MiddleRight);
                }
            }
            y += h + 2f;
        }

        struct Line { public string folder, icon, label, value; }

        /// <summary>Rows from both lists by label: unchanged, changed (now → then) or new.</summary>
        static void Merge(List<Line> now, List<Line> then)
        {
            foreach (var t in then)
            {
                var n = now.Find(x => x.label == t.label);
                bool found = n.label != null;
                Row(t.folder, t.icon, t.label, found ? n.value : t.value, t.value, !found, worse: found && Lead(t.value) < Lead(n.value));
            }
            // Anything a card would take away (a hull change can drop a fitting) still shows, unchanged.
            foreach (var n in now)
                if (!then.Exists(x => x.label == n.label)) Row(n.folder, n.icon, n.label, n.value, n.value);
        }

        /// <summary>The first number in a trait or special's value ("3 uses", "+12%"), for telling a drop from a rise.</summary>
        static float Lead(string v)
        {
            var m = System.Text.RegularExpressions.Regex.Match((v ?? "").Replace(",", ""), @"-?\d+(\.\d+)?");
            return m.Success && float.TryParse(m.Value, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var f) ? f : 0f;
        }

        static readonly string[] SummonIcons = { "leviathan", "leviathanhunger", "mobydick", "krakenpact", "ghostship", "zeus", "privateer" };
        /// <summary>The card picture for a <see cref="Summon"/> by its number.</summary>
        public static string SummonIcon(int i) => i >= 0 && i < SummonIcons.Length ? SummonIcons[i] : "privateer";

        static List<Line> Specials(ShipLoadout L)
        {
            var list = new List<Line>();
            if (L.fly) list.Add(new Line { folder = "CardIcons", icon = "fly", label = "Kite Rig (leap)", value = "1 use" });
            if (L.dive) list.Add(new Line { folder = "CardIcons", icon = "dive", label = "Diving Bell", value = "1 use" });
            // One icon per Summon, in enum order. Fleet Support (the war's summon) was added without one, and holding
            // it threw here every frame, so the card picker stopped drawing after its title (host, 29 Dec co-op test).
            for (int i = 0; i < Summons.Count; i++)
            {
                int n = Summons.Charges(L, (Summon)i);
                if (n > 0) list.Add(new Line { folder = "CardIcons", icon = SummonIcon(i), label = Summons.Of((Summon)i).name, value = n == 1 ? "1 use" : $"{n} uses" });
            }
            return list;
        }

        /// <summary>Passive effects worth knowing, from cards and trinkets.</summary>
        static List<Line> Traits(ShipLoadout L)
        {
            var list = new List<Line>();
            void Add(string icon, string label, string value) => list.Add(new Line { folder = "CardIcons", icon = icon, label = label, value = value });
            if (L.critChance > 0f) Add("luckyshot", "Critical hits", $"{L.critChance * 100f:0}%");
            if (L.doubleShot > 0f) Add("doubleload", "Double shot", $"{L.doubleShot * 100f:0}%");
            if (L.fireShot) Add("heatedshot", "Fire shot", "on");
            if (L.lifesteal > 0f) Add("leeches", "Lifesteal", $"{L.lifesteal * 100f:0}%");
            if (L.healOnKill > 0f) Add("plunderer", "Repair on kill", $"{L.healOnKill * 100f:0}%");
            if (L.dodge > 0f) Add("seaward", "Dodge", $"{L.dodge * 100f:0}%");
            if (L.thorns > 0f) Add("spikedhull", "Thorns", $"{L.thorns * 100f:0}%");
            if (L.lastStand) Add("laststand", "Last Stand", "on");
            if (L.secondWind > 0f) Add("secondwind", "Second Wind", "once");
            if (L.spotRange > 0f) Add("spotter", "Spotter", $"{L.spotRange:0} m");
            if (L.warDrums > 0f) Add("wardrums", "War drums aura", Pct(L.warDrums));
            if (L.surgeon > 0f) Add("surgeon", "Surgeon aura", $"{Num.Show(L.surgeon)}/s");
            if (L.leviathan > 0f) Add("leviathan", "Helper serpent", "on");
            if (L.salvager) Add("salvager", "Salvager", "on");
            if (L.xpMul > 1.001f) Add("study", "XP bonus", Pct(L.xpMul - 1f));
            if (L.killXpMul > 1.001f) Add("bounty", "Kill XP bonus", Pct(L.killXpMul - 1f));
            if (L.luck > 0f) Add("luckycoin", "Luck", $"{L.luck:0}");
            return list;
        }

        static string Pct(float v) => (v >= 0f ? "+" : "−") + $"{Mathf.Abs(v) * 100f:0}%";
    }
}
