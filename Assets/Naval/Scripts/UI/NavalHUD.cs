using UnityEngine;
using UnityEngine.InputSystem;

namespace Naval
{
    /// <summary>Ship HUD: hull, sails and speed card, weapons card, crosshair, enemy health bars, swivel lock, controls.</summary>
    public class NavalHUD : MonoBehaviour
    {
        public ShipController player;

        ShipWeapons weapons;
        Health health;
        Camera cam;
        bool showHelp = true;
        float shownHull = 1f, hurtFlash;

        void Start()
        {
            if (player == null)
            {
                var p = FindAnyObjectByType<PlayerShipInput>();
                if (p) player = p.GetComponent<ShipController>();
            }
            if (player)
            {
                weapons = player.GetComponent<ShipWeapons>();
                health = player.GetComponent<Health>();
            }
            cam = Camera.main;
            if (health)
            {
                var dn = GetComponent<DamageNumbers>();
                if (dn == null) dn = gameObject.AddComponent<DamageNumbers>();
                dn.player = health;
            }
            // In a run the tutorial teaches the controls, so keep the help panel tucked away (H shows it).
            if (FindAnyObjectByType<RunDirector>()) showHelp = false;
        }

        void Update()
        {
            var kb = Keyboard.current;
            if (kb != null && kb.hKey.wasPressedThisFrame) showHelp = !showHelp;
            if (health)
            {
                // The hull bar drains smoothly, leaving a red trail behind it when hit.
                float n = health.Normalized;
                if (n < shownHull - 0.001f) hurtFlash = 1f;
                shownHull = n > shownHull ? n : Mathf.MoveTowards(shownHull, n, Time.unscaledDeltaTime * 0.35f);
                hurtFlash = Mathf.Max(0f, hurtFlash - Time.unscaledDeltaTime * 2.5f);
            }
        }

        void OnGUI()
        {
            if (player == null || health == null) return;
            // The haven and results screens have the screen to themselves.
            var run = RunDirector.Instance;
            if (run != null && (run.Phase == RunPhase.Haven || run.Phase == RunPhase.Won || run.Phase == RunPhase.Lost)) return;
            var size = UIKit.Begin();
            float W = size.x, H = size.y;

            if (cam) { DrawEnemyBars(); DrawSwivelLock(); DrawMark(); }
            if (weapons) DrawSpyglass(W, H);
            if (weapons && !(weapons.MortarAiming)) DrawCrosshair(W, H);
            DrawShipCard(H);
            if (!health.IsDead) DrawSailCard(W, H);

            if (run == null)
                UIKit.Pill(W - 16, 16, $"Ships sunk: {EnemyShipAI.Sunk}", UIKit.Ink, UIKit.Cream, 14, true);

            if (showHelp) DrawHelp(H);

            // Caught by the weather: say how to get out.
            if (!health.IsDead)
            {
                float pool = Whirlpool.PullAt(player.transform.position), spout = Tornado.PullAt(player.transform.position);
                string warn = pool > 0.12f ? "CAUGHT IN A WHIRLPOOL  ·  FULL SAIL, HEAD OUTWARD" : spout > 0.15f ? "WATERSPOUT  ·  STEER CLEAR" : null;
                if (warn != null)
                {
                    float pulse = 0.65f + 0.35f * Mathf.Sin(Time.time * 8f);
                    float w = UIKit.TextWidth(warn, 15, true) + 40f;
                    var r = new Rect(W * 0.5f - w * 0.5f, H * 0.2f, w, 34f);
                    UIKit.Box(r, new Color(0.3f, 0.08f, 0.05f, 0.8f), 12f);
                    UIKit.Outline(r, UIKit.WithAlpha(UIKit.Red, pulse), 1.5f, 12f);
                    UIKit.Text(r, warn, 15, UIKit.WithAlpha(UIKit.Cream, pulse + 0.2f), true, TextAnchor.MiddleCenter);
                }
            }

            if (health.IsDead && ShipCamera.Spectating == null)
            {
                UIKit.Box(new Rect(0, H * 0.28f, W, 64), new Color(0.3f, 0.02f, 0.02f, 0.45f));
                UIKit.Text(new Rect(0, H * 0.28f, W, 64), run != null ? "YOUR SHIP IS GOING DOWN" : "YOUR SHIP IS GOING DOWN... REFITTING SHORTLY", 30, UIKit.Cream, true, TextAnchor.MiddleCenter);
            }
        }

        void DrawEnemyBars()
        {
            foreach (var h in Health.All)
            {
                if (h == null || h == health || h.IsDead) continue;
                bool foe = h.team != health.team;
                // Only show allies' bars when they're hurt; enemies always.
                if (!foe && h.Normalized > 0.99f) continue;
                var p = UIKit.WorldToUI(cam, h.transform.position + Vector3.up * BarHeight(h));
                if (p.z <= 0f || p.z > 650f) continue;
                float bw = Mathf.Lerp(120f, 54f, p.z / 650f), bh = Mathf.Lerp(10f, 6f, p.z / 650f);
                var r = new Rect(p.x - bw * 0.5f, p.y, bw, bh);
                UIKit.Box(new Rect(r.x - 2, r.y - 2, r.width + 4, r.height + 4), new Color(0f, 0f, 0f, 0.45f), bh);
                UIKit.Bar(r, h.Normalized, foe ? UIKit.Red : UIKit.Green);
            }
        }

        readonly System.Collections.Generic.Dictionary<Health, float> barHeights = new();

        /// <summary>
        /// Where a ship's health bar sits: a little over halfway up its masts (it used to float at a
        /// fixed 36 m, far above small ships). Measured once from the renderers' bounds.
        /// </summary>
        float BarHeight(Health h)
        {
            if (barHeights.TryGetValue(h, out float y)) return y;
            float top = 0f;
            foreach (var r in h.GetComponentsInChildren<Renderer>())
                if (r is MeshRenderer || r is SkinnedMeshRenderer) top = Mathf.Max(top, r.bounds.max.y - h.transform.position.y);
            if (top <= 1f) return 18f;   // not built yet: measure again next time
            y = Mathf.Clamp(top * 0.6f, 8f, 26f);
            if (barHeights.Count > 300) barHeights.Clear();
            barHeights[h] = y;
            return y;
        }

        /// <summary>Spotter card: a red diamond over the ship your crews are told to fire at.</summary>
        void DrawMark()
        {
            if (!weapons || weapons.MarkedTarget == null) return;
            var p = UIKit.WorldToUI(cam, weapons.MarkedTarget.transform.position + Vector3.up * 44f);
            if (p.z <= 0f) return;
            var old = GUI.matrix;
            float bob = Mathf.Sin(Time.time * 5f) * 2f;
            GUI.matrix = old * Matrix4x4.TRS(new Vector3(p.x, p.y + bob, 0f), Quaternion.Euler(0, 0, 45f), Vector3.one);
            UIKit.Box(new Rect(-8, -8, 16, 16), new Color(0f, 0f, 0f, 0.5f), 3f);
            UIKit.Box(new Rect(-6, -6, 12, 12), UIKit.Red, 2f);
            GUI.matrix = old;
            UIKit.Text(new Rect(p.x - 40, p.y - 26 + bob, 80, 14), "MARKED", 10, UIKit.Red, true, TextAnchor.MiddleCenter);
        }

        void DrawSwivelLock()
        {
            if (!weapons || !weapons.SwivelTarget) return;
            var p = UIKit.WorldToUI(cam, ShipWeapons.TargetCenter(weapons.SwivelTarget));
            if (p.z <= 0f) return;
            bool hot = weapons.SwivelInRange && weapons.SwivelReady01 >= 1f;
            Color c = hot ? UIKit.Gold : new Color(0.7f, 0.7f, 0.7f, 0.8f);
            float s = 38f, k = 11f, t = 2.5f;
            var r = new Rect(p.x - s * 0.5f, p.y - s * 0.5f, s, s);
            // Four corner brackets.
            UIKit.Box(new Rect(r.x, r.y, k, t), c); UIKit.Box(new Rect(r.x, r.y, t, k), c);
            UIKit.Box(new Rect(r.xMax - k, r.y, k, t), c); UIKit.Box(new Rect(r.xMax - t, r.y, t, k), c);
            UIKit.Box(new Rect(r.x, r.yMax - t, k, t), c); UIKit.Box(new Rect(r.x, r.yMax - k, t, k), c);
            UIKit.Box(new Rect(r.xMax - k, r.yMax - t, k, t), c); UIKit.Box(new Rect(r.xMax - t, r.yMax - k, t, k), c);
            UIKit.Text(new Rect(r.x - 60, r.yMax + 2, s + 120, 18), weapons.SwivelInRange ? "LMB  SWIVEL" : "OUT OF RANGE", 11, c, true, TextAnchor.MiddleCenter);
        }

        void DrawCrosshair(float W, float H)
        {
            Vector2 c = new(W * 0.5f, H * 0.5f);
            var ch = new Color(1f, 1f, 1f, 0.85f);
            var shadow = new Color(0f, 0f, 0f, 0.4f);
            UIKit.Box(new Rect(c.x - 3, c.y - 3, 6, 6), shadow, 3f);
            UIKit.Box(new Rect(c.x - 2, c.y - 2, 4, 4), ch, 2f);
            foreach (var d in new[] { Vector2.up, Vector2.down, Vector2.left, Vector2.right })
            {
                Vector2 a = c + d * 7f;
                var r = d.x == 0f ? new Rect(a.x - 1, Mathf.Min(a.y, a.y + d.y * 6f), 2, 6) : new Rect(Mathf.Min(a.x, a.x + d.x * 6f), a.y - 1, 6, 2);
                UIKit.Box(r, ch);
            }

            // Only say something when a held weapon can't fire; the gun icon shows which gun is up.
            string note = weapons.SwivelAiming && !weapons.SwivelInRange
                ? (weapons.SwivelTarget ? "out of range" : "point at a ship") : "";
            if (note.Length > 0) UIKit.Text(new Rect(c.x - 100, c.y + 18, 200, 18), note, 12, UIKit.Muted, true, TextAnchor.MiddleCenter);
        }

        // ---------- the ship card: a top-down hull that fills with red as health, with every gun on it ----------

        static Texture2D hullTex, hullEdgeTex, lensTex;

        /// <summary>Half the hull's width (0..1) at <paramref name="t"/> from stern (0) to bow (1).</summary>
        static float HullHalf(float t)
        {
            if (t > 0.42f) { float u = (t - 0.42f) / 0.58f; return Mathf.Sqrt(Mathf.Max(0f, 1f - u * u * u * 1.0f)) * (1f - 0.15f * u); }
            return Mathf.Lerp(0.74f, 1f, Mathf.SmoothStep(0f, 1f, t / 0.42f));
        }

        /// <summary>White silhouette textures of the hull seen from above (fill, and a thin edge), made once.</summary>
        static void EnsureHullTextures()
        {
            if (hullTex != null) return;
            const int w = 96, h = 224;
            hullTex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            hullEdgeTex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var fill = new Color32[w * h];
            var edge = new Color32[w * h];
            for (int y = 0; y < h; y++)
            {
                float t = (y + 0.5f) / h;   // texture rows run bottom (stern) to top (bow)
                float half = HullHalf(t) * (w * 0.5f - 2f);
                for (int x = 0; x < w; x++)
                {
                    float dx = Mathf.Abs(x + 0.5f - w * 0.5f);
                    // Soft edges, and fade the very stern/bow rows in.
                    float inside = Mathf.Clamp01(half - dx + 0.5f);
                    if (t < 0.01f || t > 0.995f) inside = 0f;
                    float ring = Mathf.Clamp01(1f - Mathf.Abs(half - 1.6f - dx) / 1.6f) * (half > 2f ? 1f : 0f);
                    if (y < 3) ring = Mathf.Max(ring, inside);   // the transom
                    fill[y * w + x] = new Color32(255, 255, 255, (byte)(inside * 255f));
                    edge[y * w + x] = new Color32(255, 255, 255, (byte)(Mathf.Min(inside, ring) * 255f));
                }
            }
            hullTex.SetPixels32(fill); hullTex.Apply();
            hullEdgeTex.SetPixels32(edge); hullEdgeTex.Apply();
        }

        /// <summary>
        /// Bottom-left: the ship from above in see-through black, filled from the stern up with see-through red
        /// as its hull health. Each gun sits where it is aboard (broadsides at the sides, chase guns at the bow,
        /// the mortar amidships, swivels at the four corners, barrels at the stern), and fills up as it reloads;
        /// the one you'd fire now is ringed in gold. Hull numbers and sail setting underneath.
        /// </summary>
        void DrawShipCard(float H)
        {
            EnsureHullTextures();
            const float sw = 92f, sh = 210f;
            var panel = new Rect(16, H - 16 - sh - 40, sw + 96, sh + 40);
            UIKit.Box(panel, new Color(0.02f, 0.03f, 0.05f, 0.35f), 14f);
            var ship = new Rect(panel.center.x - sw * 0.5f, panel.y + 10, sw, sh);

            // Silhouette, the red trail where damage was just taken, then the health fill from the stern.
            GUI.DrawTexture(ship, hullTex, ScaleMode.StretchToFill, true, 0f, new Color(0f, 0f, 0f, 0.5f), 0f, 0f);
            float n = health.Normalized;
            if (shownHull > n) FillHull(ship, shownHull, new Color(1f, 0.55f, 0.45f, 0.45f));
            FillHull(ship, n, Color.Lerp(new Color(0.9f, 0.12f, 0.08f, 0.6f), new Color(1f, 0.8f, 0.75f, 0.8f), hurtFlash * 0.6f));
            GUI.DrawTexture(ship, hullEdgeTex, ScaleMode.StretchToFill, true, 0f, new Color(1f, 0.92f, 0.8f, 0.55f), 0f, 0f);

            if (weapons) DrawShipGuns(ship);

            float ty = ship.yMax + 6;
            UIKit.Text(new Rect(panel.x, ty, panel.width, 20), $"{Num.Show(Mathf.Ceil(health.Current))} / {Num.Show(health.maxHealth)}", 14,
                n > 0.25f ? UIKit.Cream : UIKit.Red, true, TextAnchor.MiddleCenter);
        }

        /// <summary>Bottom-right: sail setting, speed in knots and how much faster the ship turns with less sail.</summary>
        void DrawSailCard(float W, float H)
        {
            var panel = new Rect(W - 16 - 196, H - 16 - 78, 196, 78);
            UIKit.Box(panel, new Color(0.02f, 0.03f, 0.05f, 0.35f), 14f);
            string sail = player.sailLevel == 0 ? "FURLED" : player.sailLevel == player.MaxSailLevel ? "FULL SAIL" : "HALF SAIL";
            UIKit.Text(new Rect(panel.x + 14, panel.y + 8, 110, 20), sail, 14, UIKit.Gold, true);
            float knots = Mathf.Max(0f, player.ForwardSpeed) * 1.94384f;
            UIKit.Text(new Rect(panel.x, panel.y + 6, panel.width - 14, 24), $"{knots:0} kn", 18, UIKit.Cream, true, TextAnchor.MiddleRight);
            UIKit.Pips(new Rect(panel.x + 14, panel.y + 36, panel.width - 28, 9), player.sailLevel, Mathf.Max(1, player.MaxSailLevel), UIKit.Cream, 4f);
            string turn = player.sailLevel == 0 ? $"TURNING  ×{player.furledTurnBoost:0.##}" : player.sailLevel < player.MaxSailLevel ? $"TURNING  ×{player.halfSailTurnBoost:0.##}" : "W / S  sails";
            UIKit.Text(new Rect(panel.x + 14, panel.y + 52, panel.width - 28, 16), turn, 11, UIKit.Muted, false);
        }

        /// <summary>Draw the lower <paramref name="frac"/> of the hull silhouette (stern first) in <paramref name="c"/>.</summary>
        static void FillHull(Rect ship, float frac, Color c)
        {
            frac = Mathf.Clamp01(frac);
            if (frac <= 0f) return;
            var r = new Rect(ship.x, ship.yMax - ship.height * frac, ship.width, ship.height * frac);
            var old = GUI.color;
            GUI.color = c;
            GUI.DrawTextureWithTexCoords(r, hullTex, new Rect(0f, 0f, 1f, frac), true);
            GUI.color = old;
        }

        void DrawShipGuns(Rect ship)
        {
            var b = player.GetComponent<ShipBuilder>();
            if (b == null) return;
            Gun current = CurrentGun(out _);
            const float s = 24f;
            float cx = ship.center.x;
            Rect At(float x01, float t) => new Rect(cx + x01 * ship.width * 0.5f - s * 0.5f, ship.yMax - t * ship.height - s * 0.5f, s, s);

            if (b.LeftCannons.Count > 0) MiniGun(At(-0.98f, 0.45f), Gun.Port, weapons.LeftReady01, current == Gun.Port, b.LeftCannons.Count);
            if (b.RightCannons.Count > 0) MiniGun(At(0.98f, 0.45f), Gun.Starboard, weapons.RightReady01, current == Gun.Starboard, b.RightCannons.Count);
            if (b.ChaseCannons.Count > 0) MiniGun(At(0f, 0.9f), Gun.Chase, weapons.ChaseReady01, current == Gun.Chase, 0);
            if (b.Mortar != null) MiniGun(At(0f, 0.5f), Gun.Mortar, weapons.MortarReady01, current == Gun.Mortar, 0);
            if (b.Swivels.Count > 0)
            {
                bool on = current == Gun.Swivel;
                foreach (var (x, t) in new[] { (-0.62f, 0.76f), (0.62f, 0.76f), (-0.7f, 0.14f), (0.7f, 0.14f) })
                    MiniGun(At(x, t), Gun.Swivel, weapons.SwivelReady01, on, 0, 0.8f);
            }
            if (weapons.HasBarrelRack)
            {
                var r = At(0f, 0.06f);
                MiniGun(r, Gun.Barrel, weapons.BarrelReady01, current == Gun.Barrel, 0);
                UIKit.Text(new Rect(r.x - 40, r.yMax + 1, r.width + 80, 12), ShipWeapons.BarrelNames[weapons.BarrelChoice] + (CarriesSeveralBarrels() ? "  ·  R" : ""), 9,
                    UIKit.WithAlpha(UIKit.Cream, 0.85f), true, TextAnchor.MiddleCenter);
            }
        }

        bool CarriesSeveralBarrels()
        {
            int k = weapons.barrelKinds;
            return (k & (k - 1)) != 0;
        }

        /// <summary>A round gun badge: dark while reloading (filling up from the bottom), bright when ready,
        /// ringed gold when it's the gun LMB would fire.</summary>
        static void MiniGun(Rect r, Gun gun, float ready, bool selected, int count, float scale = 1f)
        {
            if (scale != 1f) r = new Rect(r.center.x - r.width * scale * 0.5f, r.center.y - r.height * scale * 0.5f, r.width * scale, r.height * scale);
            bool up = ready >= 1f;
            float rad = r.width * 0.5f;
            if (selected) UIKit.Box(new Rect(r.x - 3, r.y - 3, r.width + 6, r.height + 6), UIKit.WithAlpha(UIKit.Gold, 0.95f), rad + 3);
            UIKit.Box(r, new Color(0.05f, 0.06f, 0.08f, 0.9f), rad);
            if (!up)
            {
                float fh = r.height * ready;
                UIKit.Box(new Rect(r.x, r.yMax - fh, r.width, fh), new Color(1f, 0.8f, 0.3f, 0.35f), Mathf.Min(rad, fh * 0.5f));
            }
            Color c = up ? UIKit.Cream : UIKit.WithAlpha(UIKit.Muted, 0.8f);
            float cx = r.center.x, cy = r.center.y, k = r.width / 24f;
            switch (gun)
            {
                case Gun.Port:
                case Gun.Starboard:
                    float dir = gun == Gun.Port ? -1f : 1f;
                    UIKit.Box(new Rect(cx - 4 * k, cy - 4 * k, 8 * k, 8 * k), c, 4 * k);
                    UIKit.Box(new Rect(dir < 0 ? cx - 9 * k : cx, cy - 2.5f * k, 9 * k, 5 * k), c, 2 * k);
                    break;
                case Gun.Chase:
                    UIKit.Box(new Rect(cx - 5 * k, cy - 7 * k, 3.5f * k, 13 * k), c, 1.5f * k);
                    UIKit.Box(new Rect(cx + 1.5f * k, cy - 7 * k, 3.5f * k, 13 * k), c, 1.5f * k);
                    break;
                case Gun.Mortar:
                    UIKit.Box(new Rect(cx - 6 * k, cy - 6 * k, 12 * k, 12 * k), c, 6 * k);
                    UIKit.Box(new Rect(cx - 3.5f * k, cy - 3.5f * k, 7 * k, 7 * k), new Color(0f, 0f, 0f, 0.6f), 3.5f * k);
                    break;
                case Gun.Swivel:
                    UIKit.Box(new Rect(cx - 3 * k, cy - 3 * k, 6 * k, 6 * k), c, 3 * k);
                    UIKit.Box(new Rect(cx - 1 * k, cy - 8 * k, 2 * k, 6 * k), c, 1 * k);
                    break;
                case Gun.Barrel:
                    UIKit.Box(new Rect(cx - 5 * k, cy - 6.5f * k, 10 * k, 13 * k), c, 4 * k);
                    UIKit.Box(new Rect(cx - 5.5f * k, cy - 3 * k, 11 * k, 1.6f * k), new Color(0f, 0f, 0f, 0.55f));
                    UIKit.Box(new Rect(cx - 5.5f * k, cy + 1.6f * k, 11 * k, 1.6f * k), new Color(0f, 0f, 0f, 0.55f));
                    break;
            }
            if (count > 0) UIKit.Text(new Rect(r.xMax - 8, r.yMax - 10, 16, 12), count.ToString(), 9, UIKit.Gold, true, TextAnchor.MiddleCenter);
        }

        /// <summary>The gun LMB would fire right now.</summary>
        Gun CurrentGun(out float ready)
        {
            ready = 0f;
            if (weapons.MortarAiming) { ready = weapons.MortarReady01; return Gun.Mortar; }
            if (weapons.SwivelAiming) { ready = weapons.SwivelReady01; return Gun.Swivel; }
            switch (weapons.Zone)
            {
                case ShipWeapons.AimZone.Left when weapons.HasBattery(ShipWeapons.AimZone.Left): ready = weapons.LeftReady01; return Gun.Port;
                case ShipWeapons.AimZone.Right when weapons.HasBattery(ShipWeapons.AimZone.Right): ready = weapons.RightReady01; return Gun.Starboard;
                case ShipWeapons.AimZone.Front when weapons.HasBattery(ShipWeapons.AimZone.Front): ready = weapons.ChaseReady01; return Gun.Chase;
                case ShipWeapons.AimZone.Rear when weapons.HasBattery(ShipWeapons.AimZone.Rear): ready = weapons.BarrelReady01; return Gun.Barrel;
            }
            return Gun.None;
        }

        // ---------- spyglass ----------

        /// <summary>While aiming the mortar: the view through a brass spyglass, with the range to the strike point.</summary>
        void DrawSpyglass(float W, float H)
        {
            var sc = cam ? cam.GetComponent<ShipCamera>() : null;
            float a = sc ? sc.Spyglass01 : 0f;
            if (a <= 0.01f || !weapons) return;
            if (lensTex == null)
            {
                const int n = 256;
                lensTex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
                var px = new Color32[n * n];
                for (int y = 0; y < n; y++)
                    for (int x = 0; x < n; x++)
                    {
                        float d = new Vector2(x + 0.5f - n * 0.5f, y + 0.5f - n * 0.5f).magnitude / (n * 0.5f);
                        float alpha = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.9f, 0.99f, d));
                        px[y * n + x] = new Color32(0, 0, 0, (byte)(alpha * 255f));
                    }
                lensTex.SetPixels32(px); lensTex.Apply();
            }
            float size = H * 0.96f;
            var lens = new Rect(W * 0.5f - size * 0.5f, H * 0.5f - size * 0.5f, size, size);
            var col = new Color(1f, 1f, 1f, a * 0.97f);
            GUI.DrawTexture(lens, lensTex, ScaleMode.StretchToFill, true, 0f, col, 0f, 0f);
            var black = new Color(0f, 0f, 0f, a * 0.97f);
            UIKit.Box(new Rect(0, 0, lens.x + 1, H), black);
            UIKit.Box(new Rect(lens.xMax - 1, 0, W - lens.xMax + 1, H), black);
            UIKit.Outline(new Rect(lens.x + size * 0.035f, lens.y + size * 0.035f, size * 0.93f, size * 0.93f), new Color(0.75f, 0.58f, 0.25f, 0.8f * a), 3f, size * 0.465f);

            // Fine crosshair and range read-out.
            var line = new Color(1f, 1f, 1f, 0.35f * a);
            UIKit.Box(new Rect(W * 0.5f - size * 0.3f, H * 0.5f - 0.5f, size * 0.6f, 1f), line);
            UIKit.Box(new Rect(W * 0.5f - 0.5f, H * 0.5f - size * 0.3f, 1f, size * 0.6f), line);
            float d2 = Ballistics.Flat(weapons.MortarPoint - player.transform.position).magnitude;
            bool ready = weapons.MortarReady01 >= 1f;
            string info = $"{Mathf.RoundToInt(d2)} m" + (d2 >= weapons.mortarMaxRange - 1f ? "  ·  MAX RANGE" : d2 <= weapons.mortarMinRange + 1f ? "  ·  TOO CLOSE" : "");
            UIKit.Text(new Rect(0, H * 0.5f + size * 0.33f, W, 22), info, 16, UIKit.WithAlpha(UIKit.Cream, a), true, TextAnchor.MiddleCenter);
            UIKit.Text(new Rect(0, H * 0.5f + size * 0.33f + 22, W, 18),
                ready ? (weapons.clusterMortar ? "LMB  FIRE SHRAPNEL SHELLS" : "LMB  FIRE") : "RELOADING", 12, UIKit.WithAlpha(ready ? UIKit.Gold : UIKit.Muted, a), true, TextAnchor.MiddleCenter);
        }

        enum Gun { None, Port, Starboard, Chase, Swivel, Mortar, Barrel }

        void DrawHelp(float H)
        {
            string[,] rows =
            {
                { "W", "half sail, again for full (hold = full)" },
                { "S", "lower sails (hold = furl)" },
                { "A D", "steer" },
                { "Mouse", "look: sides = broadsides, ahead = chasers" },
                { "RMB", "aim (mouse up = further)" },
                { "LMB", "fire" },
                { "F", "hold to aim the swivel gun" },
                { "Q", "hold to aim the mortar (spyglass)" },
                { "Astern", "look back + LMB drops a barrel" },
                { "R", "switch barrel type" },
                { "Space", "trim as a gust fills the sails (boost)" },
                { "1 2 3", "pick an upgrade card" },
                { "Scroll", "zoom" },
                { "Esc", "free the cursor" },
                { "H", "hide this" },
            };
            int n = rows.GetLength(0);
            var r = new Rect(16, Mathf.Max(16f, H - 300 - n * 21 - 44), 340, n * 21 + 40);
            UIKit.Panel(r);
            UIKit.Heading(new Rect(r.x + 16, r.y + 12, r.width - 32, 14), "CONTROLS");
            for (int i = 0; i < n; i++)
            {
                float y = r.y + 32 + i * 21;
                float kw = Mathf.Max(20f, UIKit.TextWidth(rows[i, 0], 10, true) + 10f);
                UIKit.Key(new Rect(r.x + 16, y, kw, 18), rows[i, 0]);
                UIKit.Text(new Rect(r.x + 74, y, r.width - 90, 18), rows[i, 1], 12, UIKit.Cream);
            }
        }
    }
}
