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
            if (weapons) DrawCrosshair(W, H);
            DrawShipCard(H);
            if (weapons) DrawGunIcon(W, H);

            if (run == null)
                UIKit.Pill(W - 16, 16, $"Ships sunk: {EnemyShipAI.Sunk}", UIKit.Ink, UIKit.Cream, 14, true);

            if (showHelp) DrawHelp(H);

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

        /// <summary>Bottom-left: hull health and which sail is set. Nothing else.</summary>
        void DrawShipCard(float H)
        {
            var r = new Rect(16, H - 78, 250, 62);
            UIKit.Panel(r, null, 10f, UIKit.InkSoft);
            float x = r.x + 14, w = r.width - 28;

            var hull = new Rect(x, r.y + 12, w, 16);
            UIKit.Box(hull, UIKit.Track, 8f);
            if (shownHull > health.Normalized) UIKit.Box(new Rect(hull.x, hull.y, Mathf.Max(16f, hull.width * shownHull), hull.height), new Color(0.95f, 0.35f, 0.25f, 0.8f), 8f);
            Color hc = health.Normalized > 0.5f ? UIKit.Green : health.Normalized > 0.25f ? new Color(1f, 0.75f, 0.3f) : UIKit.Red;
            UIKit.Bar(hull, health.Normalized, Color.Lerp(hc, Color.white, hurtFlash * 0.6f));
            UIKit.Text(hull, $"{Mathf.CeilToInt(health.Current)} / {Mathf.RoundToInt(health.maxHealth)}", 11, UIKit.Cream, true, TextAnchor.MiddleCenter);

            string sail = player.sailLevel == 0 ? "FURLED" : player.sailLevel == player.MaxSailLevel ? "FULL SAIL" : "HALF SAIL";
            UIKit.Text(new Rect(x, r.y + 36, 90, 16), sail, 11, UIKit.Gold, true);
            UIKit.Pips(new Rect(x + 90, r.y + 40, w - 90, 8), player.sailLevel, Mathf.Max(1, player.MaxSailLevel), UIKit.Cream, 4f);
        }

        /// <summary>Bottom-right: an icon of the gun you'd fire now, filling up as it reloads.</summary>
        void DrawGunIcon(float W, float H)
        {
            Gun gun;
            float ready;
            if (weapons.MortarAiming) { gun = Gun.Mortar; ready = weapons.MortarReady01; }
            else if (weapons.SwivelAiming) { gun = Gun.Swivel; ready = weapons.SwivelReady01; }
            else switch (weapons.Zone)
            {
                case ShipWeapons.AimZone.Left when weapons.HasBattery(ShipWeapons.AimZone.Left):
                    gun = Gun.Port; ready = weapons.LeftReady01; break;
                case ShipWeapons.AimZone.Right when weapons.HasBattery(ShipWeapons.AimZone.Right):
                    gun = Gun.Starboard; ready = weapons.RightReady01; break;
                case ShipWeapons.AimZone.Front when weapons.HasBattery(ShipWeapons.AimZone.Front):
                    gun = Gun.Chase; ready = weapons.ChaseReady01; break;
                default: return;
            }

            const float s = 64f;
            var r = new Rect(W - 16 - s, H - 16 - s, s, s);
            bool up = ready >= 1f;
            UIKit.Panel(r, up ? UIKit.WithAlpha(UIKit.Gold, 0.9f) : UIKit.Edge, 12f, UIKit.InkSoft);
            // Reload fills from the bottom.
            if (!up)
            {
                float fh = (r.height - 6) * ready;
                UIKit.Box(new Rect(r.x + 3, r.yMax - 3 - fh, r.width - 6, fh), new Color(1f, 0.8f, 0.3f, 0.18f), 9f);
            }
            DrawGunGlyph(gun, new Rect(r.x + 10, r.y + 10, r.width - 20, r.height - 20), up ? UIKit.Cream : UIKit.WithAlpha(UIKit.Muted, 0.7f));
        }

        enum Gun { Port, Starboard, Chase, Swivel, Mortar }

        /// <summary>Simple drawn icons: cannon barrels seen from above.</summary>
        static void DrawGunGlyph(Gun gun, Rect r, Color c)
        {
            float cx = r.center.x, cy = r.center.y;
            var dark = new Color(0f, 0f, 0f, 0.35f);
            switch (gun)
            {
                case Gun.Port:
                case Gun.Starboard:
                    // Three barrels pointing out of the side.
                    bool left = gun == Gun.Port;
                    // Ship's side (the hull plank) on the inboard edge.
                    float side = left ? r.xMax - 6 : r.x + 2;
                    UIKit.Box(new Rect(side, r.y, 4, r.height), c, 2f);
                    float dir = left ? -1f : 1f;
                    for (int i = -1; i <= 1; i++)
                    {
                        float y = cy + i * 13f;
                        float breechX = left ? r.xMax - 16 : r.x + 16;
                        float len = 16f;
                        // Round breech, stubby barrel, flared muzzle.
                        UIKit.Box(new Rect(breechX - 6, y - 6, 12, 12), c, 6f);
                        var barrel = new Rect(left ? breechX - len : breechX, y - 3.5f, len, 7);
                        UIKit.Box(barrel, c, 3f);
                        float mx = breechX + dir * len;
                        UIKit.Box(new Rect(mx - 2.5f, y - 5, 5, 10), c, 2f);
                        if (i == 0) UIKit.Box(new Rect(mx + dir * 9 - 3.5f, y - 3.5f, 7, 7), c, 3.5f); // the ball
                        UIKit.Box(new Rect(breechX - 3, y - 3, 6, 6), dark, 3f);
                    }
                    break;
                case Gun.Chase:
                    // Two barrels pointing ahead.
                    foreach (float dx in new[] { -8f, 8f })
                    {
                        var barrel = new Rect(cx + dx - 3.5f, r.y, 7, r.height * 0.7f);
                        UIKit.Box(barrel, c, 3.5f);
                        UIKit.Box(new Rect(barrel.x - 1, r.y, 9, 4), c, 2f);
                    }
                    UIKit.Box(new Rect(r.x + 4, r.yMax - 8, r.width - 8, 4), c, 2f);
                    break;
                case Gun.Swivel:
                    // A small gun on a post.
                    UIKit.Box(new Rect(cx - 2.5f, cy, 5, r.height * 0.5f), c, 2f);
                    UIKit.Box(new Rect(cx - 11, cy - 10, 22, 8), c, 4f);
                    UIKit.Box(new Rect(cx - 6, cy - 3, 12, 6), c, 3f);
                    break;
                default:
                    // A squat mortar pointing up.
                    UIKit.Box(new Rect(cx - 9, cy - 12, 18, 22), c, 7f);
                    UIKit.Box(new Rect(cx - 6, cy - 12, 12, 6), dark, 3f);
                    UIKit.Box(new Rect(cx - 14, cy + 9, 28, 7), c, 3f);
                    break;
            }
        }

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
                { "Q", "hold to aim the mortar" },
                { "Space", "trim as a gust fills the sails (boost)" },
                { "1 2 3", "pick an upgrade card" },
                { "Scroll", "zoom" },
                { "Esc", "free the cursor" },
                { "H", "hide this" },
            };
            int n = rows.GetLength(0);
            var r = new Rect(16, Mathf.Max(16f, H - 190 - n * 21 - 44), 340, n * 21 + 40);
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
