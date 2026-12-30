using System.Collections.Generic;
using UnityEngine;

namespace Naval
{
    /// <summary>
    /// The ammunition wheel: hold R, point the mouse, let go. Every weapon the ship carries has its own place
    /// (chase guns on top, mortar right, barrels at the bottom, swivels left) and one slice per kind of ammunition,
    /// so any gun can be switched without aiming it first. Weapons and ammunition you don't have aren't drawn.
    /// ShipWeapons opens, steers and closes it; NavalHUD draws it. Solo, the sea slows while it's open (UpgradeDirector).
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

        readonly List<Slice> slices = new();
        ShipWeapons weapons;
        Vector2 pointer;   // y down, like the UI
        int hovered = -1;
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
            current = this;
        }

        /// <summary>The mouse moved by <paramref name="delta"/> px (y up). The cursor is locked, so its travel is added
        /// up into a pointer on a short leash: a flick the other way crosses the wheel at once.</summary>
        public void Steer(Vector2 delta)
        {
            delta *= GameSettings.MouseScale;
            pointer = Vector2.ClampMagnitude(pointer + new Vector2(delta.x, -delta.y), Reach);
            if (pointer.magnitude < DeadZone) return;
            int over = At(PointerAngle);
            if (over == hovered) return;
            hovered = over;
            Sfx.Play(Sfx.Kind.Wood, weapons.transform.position, 0.2f, 1.9f);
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
        const float IconAt = (Outer + Inner) * 0.5f;

        /// <summary>Draw the wheel mid-screen if it's up (inside UIKit.Begin's matrix, W by H).</summary>
        public static void Draw(float W, float H) => current?.DrawSelf(new Vector2(W * 0.5f, H * 0.5f));

        void DrawSelf(Vector2 c)
        {
            if (weapons == null || Event.current.type != EventType.Repaint) return;
            float a = Mathf.SmoothStep(0f, 1f, (Time.unscaledTime - openedAt) / FadeTime);
            float k = Mathf.Lerp(0.88f, 1f, a);
            var old = GUI.matrix;

            // See-through black, darker where there's a slice; the one pointed at glows yellow.
            Ring(c, Outer * k, Wedge(180f), new Color(0f, 0f, 0f, 0.4f * a));
            for (int i = 0; i < slices.Count; i++)
            {
                var s = slices[i];
                var wedge = Wedge(s.half);
                float grow = i == hovered && slices.Count > 1 ? 1.04f : 1f;
                float r = Outer * k * grow;
                UIKit.RotateAround(s.mid, c);
                Ring(c, r, wedge, new Color(0f, 0f, 0f, 0.6f * a));
                // With only one thing aboard there's nothing to pick out.
                if (i == hovered && slices.Count > 1) Ring(c, r, wedge, UIKit.WithAlpha(UIKit.Gold, 0.35f * a));
                GUI.matrix = old;
            }

            for (int i = 0; i < slices.Count; i++)
            {
                var s = slices[i];
                float rad = s.mid * Mathf.Deg2Rad;
                var dir = new Vector2(Mathf.Sin(rad), -Mathf.Cos(rad));
                // As large as the slice has room for.
                float size = Mathf.Min(124f, 2f * IconAt * Mathf.Sin(Mathf.Min(s.half, 90f) * Mathf.Deg2Rad) * 1.25f) * k * (i == hovered ? 1.15f : 1f);
                Icon(c + dir * IconAt * k, size, s, i == hovered ? a : 0.9f * a);
                // A green dot on the rim: what that weapon has loaded now.
                if (weapons.LoadedAmmo(s.gun) == s.ammo)
                {
                    var p = c + dir * (Outer - 13f) * k;
                    UIKit.Box(new Rect(p.x - 6f, p.y - 6f, 12f, 12f), new Color(0f, 0f, 0f, 0.6f * a), 6f);
                    UIKit.Box(new Rect(p.x - 4f, p.y - 4f, 8f, 8f), UIKit.WithAlpha(UIKit.Green, a), 4f);
                }
            }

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
            Icon(new Vector2(c.x, c.y - 6f * k), 100f * k, pick, a);
            UIKit.Text(new Rect(c.x - h, c.y + 42f * k, h * 2f, 18f), ShipWeapons.AmmoName(pick.gun, pick.ammo), 14, UIKit.WithAlpha(UIKit.Cream, a), true, TextAnchor.MiddleCenter);
            if (loaded) UIKit.Text(new Rect(c.x - h, c.y + 60f * k, h * 2f, 14f), "LOADED", 10, UIKit.WithAlpha(UIKit.Green, a), true, TextAnchor.MiddleCenter);
        }

        static void Ring(Vector2 c, float r, Texture2D tex, Color color) =>
            GUI.DrawTexture(new Rect(c.x - r, c.y - r, r * 2f, r * 2f), tex, ScaleMode.StretchToFill, true, 0f, color, 0f, 0f);

        static void Icon(Vector2 at, float size, in Slice s, float alpha)
        {
            var (folder, id) = ShipWeapons.AmmoIcon(s.gun, s.ammo);
            var art = TrinketIcons.Load(folder, id);
            if (art == null) return;
            GUI.DrawTexture(new Rect(at.x - size * 0.5f, at.y - size * 0.5f, size, size), art, ScaleMode.ScaleToFit, true, 0f, new Color(1f, 1f, 1f, alpha), 0f, 0f);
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
