using System.Collections.Generic;
using UnityEngine;

namespace Naval
{
    /// <summary>
    /// The results screen's reveal. One big crate (the real loot crate model, rendered into the window) drops in at
    /// 45 degrees, a crowbar prises its lid until it bursts open, and white-gold light pours out. Then, one at a
    /// time, each kind of goods and each trinket rises out of it big: goods count up their amount, trinkets glow in
    /// their tier's colour, and a trinket that broke cracks and snaps while it's still big. Each then shrinks and
    /// flies to its small place in the list, where it stays. A click (or Space, Enter) skips to the end.
    /// <see cref="RunHUD"/> draws the list and asks here what has landed; this draws everything in flight on top.
    /// </summary>
    public class ResultsReveal
    {
        public struct Item
        {
            public bool isGoods;
            public Goods goods;
            public int amount;
            public Trinket trinket;
            public bool broken;
            public float start, hold;
            public float LandAt => start + Rise + hold + Fly;
        }

        const float Rise = 0.4f, Fly = 0.45f, FirstItem = 1.95f, Big = 170f;
        // The crate's beats (seconds from the start).
        internal const float CrateLands = 0.45f, BarIn = 0.45f, PryStart = 0.85f, PrySecond = 1.2f, Pop = 1.55f;

        readonly List<Item> items = new();
        readonly List<int> trinketItems = new();
        readonly Dictionary<int, Rect> targets = new();
        readonly HashSet<int> fired = new();
        float startedAt = -1f, doneAt;
        bool skipped;
        CrateStage stage;

        /// <summary>For screenshots and tuning: when 0 or more, the reveal holds at this many seconds in.</summary>
        internal static float FreezeAt = -1f;
        /// <summary>For tuning: plays the reveal slower (0.25 is quarter speed). Set it before the reveal starts.</summary>
        internal static float Speed = 1f;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { FreezeAt = -1f; Speed = 1f; }

        float T => startedAt < 0f ? 0f : FreezeAt >= 0f ? FreezeAt : (Time.unscaledTime - startedAt) * Speed;

        /// <summary>The reveal is still playing (not finished, not skipped).</summary>
        public bool Active => startedAt >= 0f && !skipped && T < doneAt;

        /// <summary>The trinkets, as item indices, in list order (by tier, Common first).</summary>
        public List<int> TrinketItems => trinketItems;
        public Item Get(int index) => items[index];

        public void Begin(int[] haul, List<string> found, List<string> broken)
        {
            Stop();
            items.Clear(); trinketItems.Clear(); targets.Clear(); fired.Clear();
            skipped = false;
            if (haul != null)
                foreach (var g in Hold.All)
                {
                    int n = (int)g < haul.Length ? haul[(int)g] : 0;
                    if (n > 0) items.Add(new Item { isGoods = true, goods = g, amount = n });
                }
            // Trinkets build up: Common first, Legendary last (lost ones in among them, by their tier).
            var trinkets = new List<(Trinket t, bool broke)>();
            foreach (var id in found) { var t = Trinkets.Get(id); if (t != null) trinkets.Add((t, false)); }
            foreach (var id in broken) { var t = Trinkets.Get(id); if (t != null) trinkets.Add((t, true)); }
            for (int i = 1; i < trinkets.Count; i++)   // stable insertion sort by tier
                for (int j = i; j > 0 && trinkets[j].t.tier < trinkets[j - 1].t.tier; j--)
                    (trinkets[j], trinkets[j - 1]) = (trinkets[j - 1], trinkets[j]);
            foreach (var (t, broke) in trinkets) { trinketItems.Add(items.Count); items.Add(new Item { trinket = t, broken = broke }); }
            startedAt = Time.unscaledTime;
            if (items.Count == 0) { doneAt = 0f; return; }   // nothing to open: straight to the screen
            // A big haul goes quicker, so the whole reveal stays watchable.
            float pace = Mathf.Clamp(9f / items.Count, 0.55f, 1f);
            float s = FirstItem;
            for (int i = 0; i < items.Count; i++)
            {
                var it = items[i];
                it.hold = it.broken ? 1.7f * Mathf.Max(pace, 0.8f) : (it.isGoods ? 1.0f : 1.05f) * pace;
                it.start = s;
                s += Rise + it.hold;
                items[i] = it;
            }
            doneAt = items[items.Count - 1].LandAt + 0.6f;
        }

        /// <summary>Jump to the finished screen.</summary>
        public void Skip()
        {
            skipped = true;
            DropStage();
        }

        /// <summary>The results are gone (a new run): drop the crate.</summary>
        public void Stop()
        {
            startedAt = -1f;
            DropStage();
        }

        void DropStage()
        {
            stage?.Destroy();
            stage = null;
        }

        /// <summary>Where an item ends up in the list (its small icon), so it can fly there.</summary>
        public void Target(int index, Rect r) => targets[index] = r;

        /// <summary>Has the item reached its place in the list? <paramref name="ago"/> is how long since it did.</summary>
        public bool Landed(int index, out float ago)
        {
            if (startedAt < 0f || skipped || index < 0 || index >= items.Count) { ago = 99f; return true; }
            ago = T - items[index].LandAt;
            return ago >= 0f;
        }

        /// <summary>The goods row's numbers so far, by place in <see cref="Hold.All"/>, and when each landed (for its pop).</summary>
        public void GoodsShown(int[] counts, float[] popAt)
        {
            System.Array.Clear(counts, 0, counts.Length);
            for (int k = 0; k < popAt.Length; k++) popAt[k] = -10f;
            for (int i = 0; i < items.Count; i++)
            {
                if (!items[i].isGoods || !Landed(i, out float ago)) continue;
                int slot = System.Array.IndexOf(Hold.All, items[i].goods);
                if (slot < 0 || slot >= counts.Length) continue;
                counts[slot] = items[i].amount;
                if (ago < 5f) popAt[slot] = Time.unscaledTime - ago;
            }
        }

        /// <summary>Index of the goods item for this kind of goods, or -1.</summary>
        public int GoodsItem(Goods g)
        {
            for (int i = 0; i < items.Count; i++) if (items[i].isGoods && items[i].goods == g) return i;
            return -1;
        }

        // ---------- drawing ----------

        float Fade(float t) => Mathf.Clamp01((doneAt - t) / 0.6f) * Mathf.Clamp01(t / 0.25f);

        /// <summary>Dims the window's lists while the crate plays, so what rises out of it reads clearly; drawn before the
        /// lists, so what has landed stays bright.</summary>
        public void DrawBackdrop(Rect area)
        {
            if (!Active) return;
            UIKit.Box(area, new Color(0.05f, 0.02f, 0.03f, 0.82f * Fade(T)), 10f);
        }

        /// <summary>Everything in flight, over the results window <paramref name="win"/>.</summary>
        public void Draw(Rect win)
        {
            if (startedAt < 0f || skipped) return;
            float t = T;
            if (t >= doneAt) { DropStage(); return; }
            if (stage == null) stage = CrateStage.Create();
            if (stage == null) return;
            bool repaint = Event.current.type == EventType.Repaint;
            if (repaint) stage.Pose(t);
            Sounds(t, repaint);

            float fade = Fade(t);

            var crateRect = new Rect(win.center.x - 170f, win.y + win.height * 0.5f - 10f, 340f, 272f);
            Vector2 mouth = stage.MouthIn(crateRect);
            Vector2 show = new Vector2(win.center.x, crateRect.y - 30f);

            // The light from inside, behind the crate's lid and the goods.
            float light = stage.Light(t);
            if (light > 0f) DrawLight(mouth, show, light * fade, t);

            var old = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, fade);
            GUI.DrawTexture(crateRect, stage.Texture, ScaleMode.StretchToFill, true);
            GUI.color = old;
            // A glow over the crate's mouth so the light reads as coming out of it.
            if (light > 0f)
            {
                float a = Mathf.Min(1f, light) * fade;
                for (int k = 0; k < 4; k++)
                {
                    float w = 150f - k * 30f, h = 34f - k * 6f;
                    UIKit.Box(new Rect(mouth.x - w * 0.5f, mouth.y - h * 0.5f, w, h), new Color(1f, 0.9f, 0.6f, 0.1f * a + k * 0.04f * a), h * 0.5f);
                }
            }

            for (int i = 0; i < items.Count; i++) DrawItem(i, t, mouth, show, win);

            float hint = Mathf.Clamp01((t - 0.6f) / 0.4f) * fade;
            if (hint > 0f)
                UIKit.Text(new Rect(win.x, win.yMax - 30f, win.width, 18f), "click to skip", 11, UIKit.WithAlpha(UIKit.Muted, hint), false, TextAnchor.MiddleCenter);
        }

        void DrawItem(int i, float t, Vector2 mouth, Vector2 show, Rect win)
        {
            var it = items[i];
            float local = t - it.start;
            if (local < 0f || local >= Rise + it.hold + Fly) return;
            Rect target = targets.TryGetValue(i, out var tr) ? tr : new Rect(show.x - 13f, win.yMax - 60f, 26f, 26f);
            Vector2 pos; float size, show01;
            float h = local - Rise;
            if (local < Rise)
            {
                float k = 1f - (1f - local / Rise) * (1f - local / Rise);
                pos = Vector2.Lerp(mouth, show, k);
                size = Mathf.Lerp(24f, Big, k);
                show01 = k;
            }
            else if (h < it.hold)
            {
                pos = show + new Vector2(0f, Mathf.Sin(h * 3f) * 3f);
                size = Big * (1f + 0.14f * Mathf.Exp(-h * 7f) * Mathf.Cos(h * 24f));
                show01 = 1f;
            }
            else
            {
                float k = Mathf.SmoothStep(0f, 1f, (h - it.hold) / Fly);
                pos = Vector2.Lerp(show, target.center, k);
                size = Mathf.Lerp(Big, target.width, k);
                show01 = 1f - k;
            }
            var icon = new Rect(pos.x - size * 0.5f, pos.y - size * 0.5f, size, size);
            Color hue = it.isGoods ? Hold.Colour(it.goods) : Trinkets.TierColor(it.trinket.tier);

            // Broken trinkets: whole, then cracks spread, then it snaps (seconds into the hold).
            float crackFrom = it.hold * 0.25f, snapAt = it.hold * 0.6f;
            bool snapped = it.broken && h >= snapAt;
            if (show01 > 0f && !snapped) DrawBurst(pos, size, hue, show01, t + i);

            if (it.isGoods) DrawGoods(icon, it.goods);
            else if (!it.broken) DrawTrinket(icon, it.trinket, false);
            else if (!snapped)
            {
                float k = Mathf.Clamp01((h - crackFrom) / (snapAt - crackFrom));
                var shaken = icon;
                if (h > crackFrom) shaken.x += Mathf.Sin(h * 70f) * 5f * k;
                DrawTrinket(shaken, it.trinket, false);
                if (h > crackFrom) RunHUD.DrawCracks(shaken, k, it.trinket.id.GetHashCode());
            }
            else
            {
                // Snapped: the two halves spring apart, tip, and go grey; they stay that way to the list.
                float q = Mathf.Clamp01((h - snapAt) / 0.25f);
                q = 1f - (1f - q) * (1f - q);
                var tex = TrinketIcons.Get(it.trinket.id);
                if (tex != null)
                {
                    var oldc = GUI.color; var m = GUI.matrix;
                    GUI.color = Color.Lerp(Color.white, new Color(0.58f, 0.46f, 0.46f), q);
                    for (int side = -1; side <= 1; side += 2)
                    {
                        var half = new Rect(icon.x + (side > 0 ? icon.width * 0.5f : 0f) + side * icon.width * 0.07f * q, icon.y + icon.height * 0.04f * q, icon.width * 0.5f, icon.height);
                        GUIUtility.RotateAroundPivot(side * 9f * q, new Vector2(icon.center.x, icon.yMax));
                        GUI.DrawTextureWithTexCoords(half, tex, new Rect(side > 0 ? 0.5f : 0f, 0f, 0.5f, 1f));
                        GUI.matrix = m;
                    }
                    GUI.color = oldc;
                }
                else DrawTrinket(icon, it.trinket, true);
                float flash = Mathf.Clamp01(1f - (h - snapAt) / 0.3f);
                if (flash > 0f)
                {
                    UIKit.Box(Grow(icon, 1.5f), UIKit.WithAlpha(UIKit.Red, 0.45f * flash), size);
                    // Splinters flying out of the break.
                    for (int k = 0; k < 10; k++)
                    {
                        float ang = k * 36f * Mathf.Deg2Rad + i;
                        float d = (1f - flash) * size * 0.9f + size * 0.1f;
                        var sp = new Rect(icon.center.x + Mathf.Cos(ang) * d - 3f, icon.center.y + Mathf.Sin(ang) * d - 3f, 6f, 6f);
                        UIKit.Box(sp, UIKit.WithAlpha(k % 2 == 0 ? Color.white : UIKit.Red, flash), 3f);
                    }
                }
            }

            // Its name, above it, while it's held up.
            if (h >= 0f && h < it.hold)
            {
                float a = Mathf.Clamp01(h / 0.15f) * Mathf.Clamp01((it.hold - h) / 0.15f);
                var top = new Rect(show.x - 250f, show.y - Big * 0.5f - 44f, 500f, 18f);
                var big = new Rect(show.x - 250f, show.y - Big * 0.5f - 26f, 500f, 30f);
                UIKit.Box(new Rect(show.x - 170f, top.y - 6f, 340f, 62f), new Color(0.06f, 0.02f, 0.03f, 0.85f * a), 12f);
                if (it.isGoods)
                {
                    int n = Mathf.RoundToInt(it.amount * Mathf.SmoothStep(0f, 1f, h / Mathf.Max(0.05f, it.hold * 0.6f)));
                    UIKit.Text(top, Hold.Name(it.goods).ToUpperInvariant(), 13, UIKit.WithAlpha(hue, a), true, TextAnchor.MiddleCenter);
                    UIKit.Text(big, "×" + n, 26, UIKit.WithAlpha(Color.white, a), true, TextAnchor.MiddleCenter);
                }
                else
                {
                    UIKit.Text(top, snapped ? "BROKEN" : Trinkets.TierName(it.trinket.tier), 13, UIKit.WithAlpha(snapped ? UIKit.Red : hue, a), true, TextAnchor.MiddleCenter);
                    UIKit.Text(big, it.trinket.title, 24, UIKit.WithAlpha(snapped ? UIKit.Red : hue, a), true, TextAnchor.MiddleCenter);
                }
            }
        }

        static Rect Grow(Rect r, float k)
        {
            float w = r.width * k, h = r.height * k;
            return new Rect(r.center.x - w * 0.5f, r.center.y - h * 0.5f, w, h);
        }

        /// <summary>Light behind an item: a soft disc and slowly turning rays in its colour.</summary>
        static void DrawBurst(Vector2 c, float size, Color hue, float a, float t)
        {
            for (int k = 0; k < 4; k++)
            {
                float d = size * (1.5f - k * 0.25f);
                UIKit.Box(new Rect(c.x - d * 0.5f, c.y - d * 0.5f, d, d), UIKit.WithAlpha(Color.Lerp(hue, Color.white, k * 0.15f), 0.08f * a), d * 0.5f);
            }
            var m = GUI.matrix;
            for (int k = 0; k < 10; k++)
            {
                float ang = k * 36f + t * 25f;
                float len = size * (k % 2 == 0 ? 0.95f : 0.75f);
                GUIUtility.RotateAroundPivot(ang, c);
                UIKit.Box(new Rect(c.x, c.y - size * 0.06f, len, size * 0.12f), UIKit.WithAlpha(hue, 0.13f * a), size * 0.06f);
                UIKit.Box(new Rect(c.x, c.y - size * 0.02f, len * 0.85f, size * 0.04f), UIKit.WithAlpha(Color.white, 0.12f * a), size * 0.02f);
                GUI.matrix = m;
            }
        }

        /// <summary>White-gold shafts rising from the crate's mouth.</summary>
        static void DrawLight(Vector2 mouth, Vector2 show, float a, float t)
        {
            var m = GUI.matrix;
            float reach = Mathf.Max(120f, mouth.y - show.y + 90f);
            for (int k = 0; k < 7; k++)
            {
                float ang = -90f + (k - 3) * 10f + Mathf.Sin(t * 0.8f + k * 1.7f) * 2.5f;
                float len = reach * (0.75f + 0.25f * Mathf.Sin(k * 2.3f + 1f));
                GUIUtility.RotateAroundPivot(ang, mouth);
                UIKit.Box(new Rect(mouth.x, mouth.y - 15f, len, 30f), new Color(1f, 0.8f, 0.35f, 0.07f * a), 15f);
                UIKit.Box(new Rect(mouth.x, mouth.y - 6f, len * 0.9f, 12f), new Color(1f, 0.92f, 0.7f, 0.1f * a), 6f);
                UIKit.Box(new Rect(mouth.x, mouth.y - 1.5f, len * 0.8f, 3f), new Color(1f, 1f, 1f, 0.18f * a), 1.5f);
                GUI.matrix = m;
            }
        }

        static void DrawGoods(Rect r, Goods g)
        {
            var tex = TrinketIcons.Load("HudIcons", g.ToString().ToLowerInvariant());
            if (tex != null) { GUI.DrawTexture(r, tex, ScaleMode.ScaleToFit, true); return; }
            UIKit.Box(r, Hold.Colour(g), r.width * 0.2f);
        }

        static void DrawTrinket(Rect r, Trinket t, bool dark)
        {
            var tex = TrinketIcons.Get(t.id);
            if (tex == null) { TrinketIcons.Draw(r, t, dark); return; }
            var old = GUI.color;
            GUI.color = dark ? new Color(0f, 0f, 0f, 0.7f * old.a) : old;
            GUI.DrawTexture(r, tex, ScaleMode.ScaleToFit, true);
            GUI.color = old;
        }

        // ---------- sound ----------

        void Sounds(float t, bool repaint)
        {
            if (!repaint) return;
            var cam = Camera.main;
            Vector3 at = cam ? cam.transform.position : Vector3.zero;
            if (Once(1, t >= CrateLands - 0.05f)) Sfx.Play(Sfx.Kind.Wood, at, 0.55f);
            if (Once(2, t >= PryStart)) Sfx.Play(Sfx.Kind.Wood, at, 0.35f);
            if (Once(3, t >= PrySecond)) Sfx.Play(Sfx.Kind.Wood, at, 0.45f);
            if (Once(4, t >= Pop))
            {
                Sfx.Play(Sfx.Kind.Wood, at, 0.85f);
                Sfx.Play(Sfx.Kind.DeepImpact, at, 0.35f);
                Sfx.Play(Sfx.Kind.Loot, at, 0.5f);
            }
            for (int i = 0; i < items.Count; i++)
            {
                var it = items[i];
                if (Once(100 + i, t >= it.start))
                {
                    Sfx.Play(Sfx.Kind.Loot, at, 0.6f);
                    if (!it.isGoods && it.trinket.tier >= TrinketTier.Epic) Sfx.Play(Sfx.Kind.Fanfare, at, it.trinket.tier == TrinketTier.Legendary ? 0.55f : 0.3f);
                }
                if (it.broken && Once(300 + i, t >= it.start + Rise + it.hold * 0.6f))
                {
                    Sfx.Play(Sfx.Kind.Wood, at, 0.75f);
                    Sfx.Play(Sfx.Kind.Swivel, at, 0.3f);
                }
            }
        }

        bool Once(int key, bool now) => now && fired.Add(key);
    }

    /// <summary>
    /// The 3D crate for <see cref="ResultsReveal"/>: the loot crate with its lid split off, a crowbar, and a light
    /// inside, far above the sea on a layer only its own camera sees, rendered into a texture the window draws.
    /// </summary>
    class CrateStage
    {
        const int Layer = 31;
        static readonly Vector3 Origin = new Vector3(0f, 9000f, 0f);

        GameObject root;
        Camera cam;
        Transform crate, lid, bar;
        Light inner;
        GameObject glow;
        RenderTexture rt;
        bool fogWas;

        public RenderTexture Texture => rt;

        public static CrateStage Create()
        {
            var s = new CrateStage();
            s.root = new GameObject("Results Crate") { hideFlags = HideFlags.DontSave };
            s.root.transform.position = Origin;
            var mats = LootCrate.Materials();

            s.crate = new GameObject("Crate").transform;
            s.crate.SetParent(s.root.transform, false);
            var body = new GameObject("Body");
            body.transform.SetParent(s.crate, false);
            body.AddComponent<MeshFilter>().sharedMesh = LootCrate.PartMesh(1);
            body.AddComponent<MeshRenderer>().sharedMaterials = mats;
            s.lid = new GameObject("Lid").transform;
            s.lid.SetParent(s.crate, false);
            s.lid.localPosition = LootCrate.Hinge;
            s.lid.gameObject.AddComponent<MeshFilter>().sharedMesh = LootCrate.PartMesh(2);
            s.lid.gameObject.AddComponent<MeshRenderer>().sharedMaterials = mats;

            // The light inside: a glowing floor under the lid.
            s.glow = Part(s.crate, new Vector3(0f, LootCrate.CrateH * 0.5f - 0.07f, 0f), new Vector3(LootCrate.CrateW - 0.22f, 0.01f, LootCrate.CrateD - 0.22f),
                Quaternion.identity, ShipMaterials.Emissive(new Color(1f, 0.88f, 0.55f), 5f));
            s.glow.SetActive(false);

            // The crowbar: pivots at its claw, which goes under the lid's front edge.
            s.bar = new GameObject("Crowbar").transform;
            s.bar.SetParent(s.crate, false);
            var iron = ShipMaterials.Lit(new Color(0.17f, 0.17f, 0.19f), 0.6f);
            Part(s.bar, new Vector3(0f, 0f, -0.6f), new Vector3(0.055f, 0.055f, 1.2f), Quaternion.identity, iron);
            Part(s.bar, new Vector3(0f, -0.035f, 0.05f), new Vector3(0.05f, 0.04f, 0.17f), Quaternion.Euler(-30f, 0f, 0f), iron);
            Part(s.bar, new Vector3(0f, 0f, -1.08f), new Vector3(0.08f, 0.08f, 0.22f), Quaternion.identity, ShipMaterials.Lit(new Color(0.55f, 0.13f, 0.1f), 0.2f));
            s.bar.gameObject.SetActive(false);

            var li = new GameObject("Inner Light");
            li.transform.SetParent(s.crate, false);
            li.transform.localPosition = new Vector3(0f, LootCrate.CrateH * 0.5f + 0.1f, -0.1f);
            s.inner = li.AddComponent<Light>();
            s.inner.type = LightType.Point;
            s.inner.color = new Color(1f, 0.85f, 0.5f);
            s.inner.range = 4f;
            s.inner.intensity = 0f;
            s.inner.shadows = LightShadows.None;
            s.inner.cullingMask = 1 << Layer;

            var kl = new GameObject("Key Light");
            kl.transform.SetParent(s.root.transform, false);
            kl.transform.localRotation = Quaternion.Euler(38f, -25f, 0f);
            var key = kl.AddComponent<Light>();
            key.type = LightType.Directional;
            key.color = new Color(1f, 0.93f, 0.82f);
            key.intensity = 0.9f;
            key.shadows = LightShadows.None;
            key.cullingMask = 1 << Layer;

            var cg = new GameObject("Crate Camera");
            cg.transform.SetParent(s.root.transform, false);
            cg.transform.localPosition = new Vector3(0f, 2.1f, -4.6f);
            cg.transform.LookAt(Origin + Vector3.up * 0.45f);
            s.cam = cg.AddComponent<Camera>();
            s.cam.fieldOfView = 30f;
            s.cam.nearClipPlane = 0.1f;
            s.cam.farClipPlane = 25f;
            s.cam.clearFlags = CameraClearFlags.SolidColor;
            s.cam.backgroundColor = new Color(0f, 0f, 0f, 0f);
            s.cam.cullingMask = 1 << Layer;
            s.cam.allowHDR = false;
            s.cam.depth = -50f;
            s.rt = new RenderTexture(680, 544, 24, RenderTextureFormat.ARGB32) { name = "Results Crate", antiAliasing = 4 };
            s.cam.targetTexture = s.rt;

            SetLayer(s.root.transform);
            // The sea's camera never sees it (it's far above anyway).
            var main = Camera.main;
            if (main) main.cullingMask &= ~(1 << Layer);
            Camera.onPreRender += s.PreRender;
            Camera.onPostRender += s.PostRender;
            return s;
        }

        static GameObject Part(Transform parent, Vector3 pos, Vector3 scale, Quaternion rot, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = rot;
            go.transform.localScale = scale;
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            return go;
        }

        static void SetLayer(Transform t)
        {
            t.gameObject.layer = Layer;
            foreach (Transform c in t) SetLayer(c);
        }

        // No fog up here: the crate should be crisp whatever the weather.
        void PreRender(Camera c)
        {
            if (c != cam) return;
            fogWas = RenderSettings.fog;
            RenderSettings.fog = false;
        }

        void PostRender(Camera c)
        {
            if (c == cam) RenderSettings.fog = fogWas;
        }

        static float Ease(float k) { k = Mathf.Clamp01(k); return 1f - (1f - k) * (1f - k); }

        static float Bounce(float k)
        {
            k = Mathf.Clamp01(k);
            if (k < 0.6f) return (k / 0.6f) * (k / 0.6f);
            float b = (k - 0.8f) / 0.2f;
            return 1f - 0.12f * (1f - b * b);
        }

        static float Lid(float t)
        {
            if (t < ResultsReveal.PryStart) return 0f;
            if (t < ResultsReveal.PrySecond) return Mathf.Lerp(0f, 4f, Ease((t - ResultsReveal.PryStart) / 0.2f));
            if (t < ResultsReveal.Pop) return Mathf.Lerp(4f, 9f, Ease((t - ResultsReveal.PrySecond) / 0.2f));
            // Bursts open past upright, then settles back.
            float k = Mathf.Clamp01((t - ResultsReveal.Pop) / 0.4f);
            const float c1 = 2.2f, c3 = c1 + 1f;
            float back = 1f + c3 * Mathf.Pow(k - 1f, 3f) + c1 * Mathf.Pow(k - 1f, 2f);
            return Mathf.LerpUnclamped(9f, 105f, back);
        }

        /// <summary>How bright the light from inside is: a sliver while it's prised, a flare as it bursts, then steady.</summary>
        public float Light(float t)
        {
            if (t < ResultsReveal.PryStart) return 0f;
            if (t < ResultsReveal.Pop) return 0.15f * Mathf.Clamp01(Lid(t) / 9f);
            float since = t - ResultsReveal.Pop;
            return Mathf.Clamp01(since / 0.12f) * (0.75f + 1.1f * Mathf.Exp(-since * 4f));
        }

        public void Pose(float t)
        {
            float H = LootCrate.CrateH, D = LootCrate.CrateD;
            // Drops in and bounces.
            float y = (1f - Bounce(t / ResultsReveal.CrateLands)) * 2.4f;
            crate.localPosition = new Vector3(0.1f, y, 0f);
            float ang = Lid(t);
            bool prying = t >= ResultsReveal.PryStart && t < ResultsReveal.Pop;
            float jitter = prying ? Mathf.Sin(t * 95f) * 0.9f : 0f;
            float popWobble = t >= ResultsReveal.Pop && t < ResultsReveal.Pop + 0.4f ? Mathf.Sin((t - ResultsReveal.Pop) * 45f) * 2.5f * (1f - (t - ResultsReveal.Pop) / 0.4f) : 0f;
            // Turned 45 degrees so its front faces left.
            crate.localRotation = Quaternion.Euler(0f, 45f, 0f) * Quaternion.Euler(jitter * 0.4f + popWobble, 0f, popWobble * 0.5f);
            lid.localRotation = Quaternion.Euler(ang + jitter, 0f, 0f);

            // The crowbar slides in, levers the lid in two heaves, then drops away as it bursts.
            Vector3 tip = new Vector3(-0.3f, H * 0.5f - 0.04f, -D * 0.5f - 0.04f);
            bool show = t >= ResultsReveal.BarIn && t < ResultsReveal.Pop + 0.7f;
            bar.gameObject.SetActive(show);
            if (show)
            {
                Vector3 pos = tip; float pitch, roll = 0f;
                if (t < ResultsReveal.PryStart)
                {
                    float k = Ease((t - ResultsReveal.BarIn) / (ResultsReveal.PryStart - ResultsReveal.BarIn));
                    pos = Vector3.Lerp(tip + new Vector3(-1.4f, 0.9f, -0.9f), tip, k);
                    pitch = 38f;
                }
                else if (t < ResultsReveal.PrySecond) pitch = Mathf.Lerp(38f, 24f, Ease((t - ResultsReveal.PryStart) / 0.2f));
                else if (t < ResultsReveal.Pop) pitch = Mathf.Lerp(24f, 12f, Ease((t - ResultsReveal.PrySecond) / 0.2f));
                else
                {
                    float k = t - ResultsReveal.Pop;
                    pitch = 12f - 40f * Mathf.Clamp01(k / 0.12f) - k * 90f;
                    roll = k * 160f;
                    pos = tip + new Vector3(-0.9f * k, -4.5f * k * k, -0.7f * k);
                }
                bar.localPosition = pos;
                bar.localRotation = Quaternion.Euler(pitch, -35f, roll);
            }

            float open = Mathf.Clamp01(ang / 35f);
            float flare = t >= ResultsReveal.Pop ? 3f * Mathf.Exp(-(t - ResultsReveal.Pop) * 5f) : 0f;
            inner.intensity = 3.2f * open + flare;
            glow.SetActive(ang > 1f);
        }

        /// <summary>The crate's open top, in the GUI rect the texture is drawn into.</summary>
        public Vector2 MouthIn(Rect r)
        {
            Vector3 world = crate.TransformPoint(new Vector3(0f, LootCrate.CrateH * 0.5f, 0f));
            Vector3 vp = cam.WorldToViewportPoint(world);
            return new Vector2(r.x + vp.x * r.width, r.y + (1f - vp.y) * r.height);
        }

        public void Destroy()
        {
            Camera.onPreRender -= PreRender;
            Camera.onPostRender -= PostRender;
            if (cam) cam.targetTexture = null;
            if (rt) { rt.Release(); Object.Destroy(rt); }
            if (root) Object.Destroy(root);
        }
    }
}
