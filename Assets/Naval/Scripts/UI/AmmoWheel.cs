using System.Collections.Generic;
using UnityEngine;

namespace Naval
{
    /// <summary>
    /// The ammunition wheel: hold R, point the mouse, let go. Every weapon the ship carries has its own place
    /// (chase guns on top, mortar right, barrels at the bottom, swivels left) and one slice per kind of ammunition,
    /// so any gun can be switched without aiming it first. Weapons and ammunition you don't have aren't drawn.
    /// ShipWeapons opens, steers and closes it; RunHUD draws it. Solo, the sea slows while it's open (UpgradeDirector).
    /// </summary>
    public class AmmoWheel
    {
        struct Slice
        {
            public ShipWeapons.AmmoGun gun;
            public int ammo;
            /// <summary>Middle and half-width in degrees, clockwise from the top.</summary>
            public float mid, half;
        }

        static AmmoWheel current;
        /// <summary>The local player has the wheel up: the camera holds still and LMB doesn't fire.</summary>
        public static bool IsOpen => current != null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => current = null;

        const int GunCount = 4;
        /// <summary>How far (px of mouse travel) the pointer reaches, and how far it must go to count as pointing.</summary>
        const float Reach = 70f, DeadZone = 22f;
        const float FadeTime = 0.1f;
        /// <summary>The wood knock for pointing at a slice and for loading it: near its natural pitch, barely varied,
        /// because it is heard many times in a row.</summary>
        internal static float KnockPitch => Random.Range(0.95f, 1.05f);

        readonly List<Slice> slices = new();
        readonly List<(float mid, float half)> gaps = new();
        ShipWeapons weapons;
        Vector2 pointer;   // y down, like the UI
        int hovered = -1;
        readonly List<float> swell = new();   // per slice: 0 at rest, 1 pointed at
        float iconSize;
        float openedAt;

        // ---------- open, steer, close ----------

        /// <summary>Bring the wheel up, starting on what <paramref name="gun"/> has loaded. Nothing to show: stays shut.</summary>
        public void Open(ShipWeapons w, ShipWeapons.AmmoGun gun)
        {
            weapons = w;
            Layout();
            if (slices.Count == 0) return;
            pointer = Vector2.zero;
            openedAt = Time.unscaledTime;
            hovered = 0;
            for (int i = 0; i < slices.Count; i++)
                if (slices[i].gun == gun && slices[i].ammo == w.LoadedAmmo(gun)) hovered = i;
            // Every picture the same size: what fits the narrowest slice.
            iconSize = 92f;
            swell.Clear();
            foreach (var s in slices)
            {
                swell.Add(0f);
                iconSize = Mathf.Min(iconSize, 1.8f * IconAt * Mathf.Sin(Mathf.Min(s.half, 90f) * Mathf.Deg2Rad));
                var (folder, id) = ShipWeapons.AmmoIcon(s.gun, s.ammo);
                var art = TrinketIcons.Load(folder, id);
                if (art != null) Ink(art);
            }
            current = this;
        }

        /// <summary>The mouse moved by <paramref name="delta"/> px (y up). The cursor is locked, so its travel is added
        /// up into a pointer on a short leash: a flick the other way crosses the wheel at once.</summary>
        public void Steer(Vector2 delta)
        {
            // With only one thing aboard there's nothing to pick out.
            for (int i = 0; i < swell.Count; i++)
                swell[i] = Mathf.MoveTowards(swell[i], i == hovered && slices.Count > 1 ? 1f : 0f, Time.unscaledDeltaTime / SwellTime);
            delta *= GameSettings.MouseScale;
            pointer = Vector2.ClampMagnitude(pointer + new Vector2(delta.x, -delta.y), Reach);
            if (pointer.magnitude < DeadZone) return;
            int over = At(PointerAngle);
            if (over == hovered) return;
            hovered = over;
            Sfx.Play(Sfx.Kind.Wood, weapons.transform.position, 0.2f, KnockPitch);
        }

        /// <summary>A finger on the wheel at <paramref name="at"/> (from its middle, y down). False off the ring.</summary>
        public bool Point(Vector2 at)
        {
            at /= Size;
            float d = at.magnitude;
            if (d < Inner * 0.8f || d > Outer * 1.12f) return false;
            pointer = at.normalized * Reach;
            int over = At(PointerAngle);
            if (over != hovered) { hovered = over; Sfx.Play(Sfx.Kind.Wood, weapons.transform.position, 0.2f, KnockPitch); }
            return true;
        }

        /// <summary>Put the wheel away, loading the slice pointed at if <paramref name="take"/>.</summary>
        public void Close(bool take)
        {
            if (current != this) return;
            current = null;
            if (take && hovered >= 0 && hovered < slices.Count) weapons.LoadAmmo(slices[hovered].gun, slices[hovered].ammo);
        }

        float PointerAngle => Mathf.Atan2(pointer.x, -pointer.y) * Mathf.Rad2Deg;

        /// <summary>The slice at this angle, or the nearest one if it falls in a gap.</summary>
        int At(float angle)
        {
            int best = -1;
            float least = float.MaxValue;
            for (int i = 0; i < slices.Count; i++)
            {
                float off = Mathf.Abs(Mathf.DeltaAngle(angle, slices[i].mid)) - slices[i].half;
                if (off < least) { least = off; best = i; }
            }
            return best;
        }

        // ---------- layout ----------

        static readonly int[] counts = new int[GunCount];

        /// <summary>Each gun keeps its own quarter (AmmoGun order: top, right, bottom, left) and has a share of the wheel
        /// round it. Two neighbours split the arc between them by how much each has to show. Beside a gun you don't
        /// have, a share grows no wider than on its other side, so everything stays where you learnt it.</summary>
        void Layout()
        {
            slices.Clear();
            for (int g = 0; g < GunCount; g++) counts[g] = weapons.AmmoCount((ShipWeapons.AmmoGun)g);
            for (int g = 0; g < GunCount; g++)
            {
                if (counts[g] == 0) continue;
                var gun = (ShipWeapons.AmmoGun)g;
                float after = Share(g, 1, out bool nextAfter), before = Share(g, -1, out bool nextBefore);
                if (nextAfter && !nextBefore) before = Mathf.Min(before, after);
                else if (nextBefore && !nextAfter) after = Mathf.Min(after, before);

                float each = (before + after) * 0.5f / counts[g];   // half a slice
                int n = 0;
                for (int a = 0; a < ShipWeapons.AmmoKinds(gun); a++)
                {
                    if (!weapons.HasAmmo(gun, a)) continue;
                    // The bottom of the wheel runs right to left: fill it from the far end so the barrels read left to right.
                    int place = gun == ShipWeapons.AmmoGun.Barrel ? counts[g] - 1 - n : n;
                    slices.Add(new Slice { gun = gun, ammo = a, mid = g * 90f - before + each * (2 * place + 1), half = each });
                    n++;
                }
            }

            // What's left of the ring: from each slice's end to the nearest start after it.
            gaps.Clear();
            foreach (var s in slices)
            {
                float end = s.mid + s.half, room = 360f;
                foreach (var o in slices) room = Mathf.Min(room, Mathf.Repeat(o.mid - o.half - end + 0.05f, 360f) - 0.05f);
                if (room > 0.5f) gaps.Add((end + room * 0.5f, room * 0.5f));
            }
        }

        /// <summary>Degrees gun <paramref name="g"/> gets on one side, up to its border with the next gun that way.
        /// <paramref name="adjacent"/>: that gun is in the very next quarter.</summary>
        static float Share(int g, int way, out bool adjacent)
        {
            adjacent = false;
            for (int step = 1; step < GunCount; step++)
            {
                int other = counts[(g + way * step + GunCount) % GunCount];
                if (other == 0) continue;
                adjacent = step == 1;
                // +1 each, so a gun with one kind next to five barrels still gets a slice worth aiming at.
                return step * 90f * (counts[g] + 1f) / (counts[g] + other + 2f);
            }
            return 180f;
        }

        // ---------- drawing ----------

        const float Outer = 290f, Inner = 116f, Hub = 100f;
        const float IconAt = 208f;
        /// <summary>The phone's sea HUD is only 560 units tall: the wheel is drawn smaller to fit it.</summary>
        static float Size => TouchControls.On ? 0.86f : 1f;
        /// <summary>How much the slice pointed at grows, and its picture on top of that, over this many seconds.</summary>
        const float SliceSwell = 1.12f, IconSwell = 1.3f, SwellTime = 0.09f;

        /// <summary>Draw the wheel mid-screen if it's up (inside UIKit.Begin's matrix, W by H).</summary>
        public static void Draw(float W, float H) => current?.DrawSelf(new Vector2(W * 0.5f, H * 0.5f));

        void DrawSelf(Vector2 c)
        {
            if (weapons == null || Event.current.type != EventType.Repaint) return;
            float a = Mathf.SmoothStep(0f, 1f, (Time.unscaledTime - openedAt) / FadeTime);
            float k = Mathf.Lerp(0.88f, 1f, a) * Size;

            // See-through black slices, fainter where a missing weapon leaves room. The one pointed at turns yellow and
            // swells out of the wheel, picture and all; it's drawn last so it lies over its neighbours. Nothing is drawn
            // behind the slices: a black one left under the yellow showed round its edges.
            foreach (var (mid, half) in gaps) Turned(c, Outer * k, mid, half, new Color(0f, 0f, 0f, 0.4f * a));
            for (int i = 0; i < slices.Count; i++) if (i != hovered) DrawSlice(c, i, k, a);
            if (hovered >= 0 && hovered < slices.Count) DrawSlice(c, hovered, k, a);

            // The hub: a yellow ring round the ammunition you'd get by letting go now.
            float h = Hub * k;
            var hub = new Rect(c.x - h, c.y - h, h * 2f, h * 2f);
            UIKit.Box(hub, new Color(0f, 0f, 0f, 0.7f * a), h);
            UIKit.Outline(hub, UIKit.WithAlpha(UIKit.Gold, a), 5f, h);
            if (pointer.magnitude >= DeadZone)
            {
                var p = c + pointer.normalized * (h - 2.5f);
                UIKit.Box(new Rect(p.x - 8f, p.y - 8f, 16f, 16f), UIKit.WithAlpha(UIKit.Gold, a), 8f);
            }
            if (hovered < 0 || hovered >= slices.Count) return;
            var pick = slices[hovered];
            bool loaded = weapons.LoadedAmmo(pick.gun) == pick.ammo;
            UIKit.Text(new Rect(c.x - h, c.y - 70f * k, h * 2f, 16f), ShipWeapons.GunName(pick.gun), 11, UIKit.WithAlpha(UIKit.Muted, a), true, TextAnchor.MiddleCenter);
            Icon(new Vector2(c.x, c.y - 6f * k), 74f * k, pick, a);
            UIKit.Text(new Rect(c.x - h, c.y + 42f * k, h * 2f, 18f), ShipWeapons.AmmoName(pick.gun, pick.ammo), 14, UIKit.WithAlpha(UIKit.Cream, a), true, TextAnchor.MiddleCenter);
            if (loaded) UIKit.Text(new Rect(c.x - h, c.y + 60f * k, h * 2f, 14f), "LOADED", 10, UIKit.WithAlpha(UIKit.Green, a), true, TextAnchor.MiddleCenter);
        }

        /// <summary>One piece of the ring, turned to <paramref name="mid"/>.</summary>
        static void Turned(Vector2 c, float r, float mid, float half, Color color)
        {
            var old = GUI.matrix;
            UIKit.RotateAround(mid, c);
            GUI.DrawTexture(new Rect(c.x - r, c.y - r, r * 2f, r * 2f), Wedge(half), ScaleMode.StretchToFill, true, 0f, color, 0f, 0f);
            GUI.matrix = old;
        }

        void DrawSlice(Vector2 c, int i, float k, float a)
        {
            var s = slices[i];
            float up = Mathf.SmoothStep(0f, 1f, swell[i]);
            float r = Outer * k * Mathf.Lerp(1f, SliceSwell, up);
            var tint = Color.Lerp(new Color(0f, 0f, 0f, 0.75f), UIKit.WithAlpha(UIKit.Gold, 0.7f), up);
            tint.a *= a;
            Turned(c, r, s.mid, s.half, tint);

            float rad = s.mid * Mathf.Deg2Rad;
            var dir = new Vector2(Mathf.Sin(rad), -Mathf.Cos(rad));
            Icon(c + dir * (IconAt / Outer * r), iconSize * k * Mathf.Lerp(1f, IconSwell, up), s, Mathf.Lerp(0.9f, 1f, up) * a);
            // A green dot on the rim: what that weapon has loaded now.
            if (weapons.LoadedAmmo(s.gun) == s.ammo)
            {
                var p = c + dir * (r - 13f * k);
                UIKit.Box(new Rect(p.x - 6f, p.y - 6f, 12f, 12f), new Color(0f, 0f, 0f, 0.6f * a), 6f);
                UIKit.Box(new Rect(p.x - 4f, p.y - 4f, 8f, 8f), UIKit.WithAlpha(UIKit.Green, a), 4f);
            }
        }

        /// <summary>The ammunition's picture centred on <paramref name="at"/>, <paramref name="size"/> across as the eye
        /// sees it: the empty space round the art differs from card to card, so it goes by what's painted.</summary>
        static void Icon(Vector2 at, float size, in Slice s, float alpha)
        {
            var (folder, id) = ShipWeapons.AmmoIcon(s.gun, s.ammo);
            var art = TrinketIcons.Load(folder, id);
            if (art == null) return;
            var ink = Ink(art);
            float side = size / Mathf.Sqrt(ink.width * ink.height);
            GUI.DrawTexture(new Rect(at.x - ink.center.x * side, at.y - ink.center.y * side, side, side), art, ScaleMode.StretchToFill, true, 0f, new Color(1f, 1f, 1f, alpha), 0f, 0f);
        }

        static readonly Dictionary<Texture2D, Rect> inks = new();

        /// <summary>The part of a picture that's painted (0..1, y down). The icons aren't readable from script, so a
        /// small copy is drawn and read back, once each (from Open, not in the middle of drawing the HUD).</summary>
        static Rect Ink(Texture2D art)
        {
            if (inks.TryGetValue(art, out var ink)) return ink;
            const int n = 128;
            var rt = RenderTexture.GetTemporary(n, n, 0, RenderTextureFormat.ARGB32);
            var was = RenderTexture.active;
            Graphics.Blit(art, rt);
            RenderTexture.active = rt;
            var copy = new Texture2D(n, n, TextureFormat.RGBA32, false);
            copy.ReadPixels(new Rect(0, 0, n, n), 0, 0);
            RenderTexture.active = was;
            RenderTexture.ReleaseTemporary(rt);
            var px = copy.GetPixels32();
            Object.Destroy(copy);
            int x0 = n, x1 = -1, y0 = n, y1 = -1;
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    if (px[y * n + x].a < 90) continue;
                    x0 = Mathf.Min(x0, x); x1 = Mathf.Max(x1, x);
                    y0 = Mathf.Min(y0, y); y1 = Mathf.Max(y1, y);
                }
            ink = x1 < 0 ? new Rect(0f, 0f, 1f, 1f) : new Rect(x0 / (float)n, (n - 1 - y1) / (float)n, (x1 - x0 + 1) / (float)n, (y1 - y0 + 1) / (float)n);
            inks[art] = ink;
            return ink;
        }

        // One white wedge per slice width, pointing up and turned into place. Few widths ever come up in a run.
        static readonly Dictionary<int, Texture2D> wedges = new();

        static Texture2D Wedge(float half)
        {
            int key = Mathf.RoundToInt(half * 10f);
            if (wedges.TryGetValue(key, out var tex) && tex != null) return tex;
            const int n = 512;
            const float outer = n * 0.5f - 1f, inner = outer * Inner / Outer, gap = 2f;
            tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.DontSave };
            var px = new Color32[n * n];
            bool whole = half >= 179.9f;
            float sin = Mathf.Sin(half * Mathf.Deg2Rad), cos = Mathf.Cos(half * Mathf.Deg2Rad);
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = Mathf.Abs(x + 0.5f - n * 0.5f), dy = y + 0.5f - n * 0.5f;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    // Pixels inside each edge: rim, hole and (both sides are alike) the straight side.
                    float inside = Mathf.Min(outer - d, d - inner);
                    if (!whole) inside = Mathf.Min(inside, sin * dy - cos * dx - gap);
                    px[y * n + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(inside + 0.5f) * 255f));
                }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            wedges[key] = tex;
            return tex;
        }
    }
}
