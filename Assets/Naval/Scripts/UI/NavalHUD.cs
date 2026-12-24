using UnityEngine;
using UnityEngine.InputSystem;

namespace Naval
{
    /// <summary>Ship HUD: hull, sails and speed card, weapons card, crosshair, enemy health bars, swivel lock, controls.</summary>
    public class NavalHUD : MonoBehaviour
    {
        public ShipController player;

        ShipWeapons weapons;
        ShipBuilder builder;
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
                builder = player.GetComponent<ShipBuilder>();
                health = player.GetComponent<Health>();
            }
            cam = Camera.main;
            // In a run the haven screen lists the controls, so keep the help panel tucked away (H shows it).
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

            if (cam) { DrawEnemyBars(); DrawSwivelLock(); }
            if (weapons) DrawCrosshair(W, H);
            DrawShipCard(H);
            if (weapons) DrawWeaponsCard(W, H);

            if (run == null)
                UIKit.Pill(W - 16, 16, $"Ships sunk: {EnemyShipAI.Sunk}", UIKit.Ink, UIKit.Cream, 14, true);

            if (showHelp) DrawHelp(H);
            else UIKit.Text(new Rect(18, H - 186, 200, 18), "H  controls", 11, UIKit.WithAlpha(UIKit.Muted, 0.8f));

            if (health.IsDead)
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
                var p = UIKit.WorldToUI(cam, h.transform.position + Vector3.up * 36f);
                if (p.z <= 0f || p.z > 650f) continue;
                float bw = Mathf.Lerp(120f, 54f, p.z / 650f), bh = Mathf.Lerp(10f, 6f, p.z / 650f);
                var r = new Rect(p.x - bw * 0.5f, p.y, bw, bh);
                UIKit.Box(new Rect(r.x - 2, r.y - 2, r.width + 4, r.height + 4), new Color(0f, 0f, 0f, 0.45f), bh);
                UIKit.Bar(r, h.Normalized, foe ? UIKit.Red : UIKit.Green);
            }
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

            string zone = weapons.MortarAiming ? "MORTAR  ·  LMB fire"
                : weapons.SwivelAiming ? (weapons.SwivelInRange ? "SWIVEL GUN  ·  LMB fire" : weapons.SwivelTarget ? "SWIVEL GUN  ·  out of range" : "SWIVEL GUN  ·  point at a ship")
                : !weapons.HasBattery(weapons.Zone) ? ""
                : weapons.Zone switch
                {
                    ShipWeapons.AimZone.Left => "PORT BROADSIDE",
                    ShipWeapons.AimZone.Right => "STARBOARD BROADSIDE",
                    ShipWeapons.AimZone.Front => "CHASE CANNONS",
                    _ => "",
                };
            if (zone.Length == 0) return;
            float ready = weapons.MortarAiming ? weapons.MortarReady01 : weapons.SwivelAiming ? weapons.SwivelReady01 : weapons.Zone switch
            {
                ShipWeapons.AimZone.Left => weapons.LeftReady01,
                ShipWeapons.AimZone.Right => weapons.RightReady01,
                _ => weapons.ChaseReady01,
            };
            float w = UIKit.TextWidth(zone, 12, true) + 22f;
            var pill = new Rect(c.x - w * 0.5f, c.y + 26, w, 22);
            UIKit.Box(pill, weapons.Aiming || weapons.MortarAiming || weapons.SwivelAiming ? UIKit.Ink : UIKit.InkSoft, 11f);
            UIKit.Text(pill, zone, 12, ready >= 1f ? UIKit.Gold : UIKit.Muted, true, TextAnchor.MiddleCenter);
            if (ready < 1f) UIKit.Bar(new Rect(pill.x + 10, pill.yMax + 4, pill.width - 20, 4), ready, UIKit.Muted);
        }

        void DrawShipCard(float H)
        {
            var r = new Rect(16, H - 166, 300, 150);
            UIKit.Panel(r);
            float x = r.x + 16, w = r.width - 32, y = r.y + 12;

            // Hull
            UIKit.Heading(new Rect(x, y, w, 14), $"HULL  ·  {(builder ? HullName() : "")}".TrimEnd(' ', '·'));
            y += 20;
            var hull = new Rect(x, y, w, 18);
            UIKit.Box(hull, UIKit.Track, 9f);
            if (shownHull > health.Normalized) UIKit.Box(new Rect(hull.x, hull.y, Mathf.Max(18f, hull.width * shownHull), hull.height), new Color(0.95f, 0.35f, 0.25f, 0.8f), 9f);
            Color hc = health.Normalized > 0.5f ? UIKit.Green : health.Normalized > 0.25f ? new Color(1f, 0.75f, 0.3f) : UIKit.Red;
            UIKit.Bar(hull, health.Normalized, Color.Lerp(hc, Color.white, hurtFlash * 0.6f));
            UIKit.Text(hull, $"{Mathf.CeilToInt(health.Current)} / {Mathf.RoundToInt(health.maxHealth)}", 11, UIKit.Cream, true, TextAnchor.MiddleCenter);
            y += 30;

            // Speed, big, with the sail setting next to it.
            float kn = Mathf.Max(0f, player.ForwardSpeed) * 1.944f;
            UIKit.Text(new Rect(x, y - 4, 90, 36), $"{kn:0.0}", 30, UIKit.Cream, true);
            UIKit.Text(new Rect(x + UIKit.TextWidth($"{kn:0.0}", 30, true) + 4, y + 10, 30, 16), "kn", 12, UIKit.Muted, true);

            float sx = x + 120, sw = w - 120;
            string sailName = player.sailLevel == 0 ? "FURLED" : player.sailLevel == player.MaxSailLevel ? "FULL SAIL" : "HALF SAIL";
            UIKit.Text(new Rect(sx, y - 2, sw, 14), sailName, 11, UIKit.Gold, true);
            UIKit.Pips(new Rect(sx, y + 16, sw, 10), player.sailLevel, Mathf.Max(1, player.MaxSailLevel), UIKit.Cream, 4f);
            y += 40;

            // Keys
            UIKit.Key(new Rect(x, y, 20, 20), "W"); UIKit.Key(new Rect(x + 23, y, 20, 20), "S");
            UIKit.Text(new Rect(x + 48, y, 60, 20), "sails", 11, UIKit.Muted);
            UIKit.Key(new Rect(x + 96, y, 20, 20), "A"); UIKit.Key(new Rect(x + 119, y, 20, 20), "D");
            UIKit.Text(new Rect(x + 144, y, 60, 20), "steer", 11, UIKit.Muted);
            if (player.HasRam) UIKit.Pill(r.xMax - 16, y + 1, "RAM", new Color(0.55f, 0.35f, 0.15f, 0.9f), UIKit.Cream, 10, true);
        }

        string HullName()
        {
            var cap = player.GetComponent<Captain>();
            return cap ? cap.loadout.Spec.name.ToUpper() : "";
        }

        void DrawWeaponsCard(float W, float H)
        {
            var r = new Rect(W - 316, H - 166, 300, 150);
            UIKit.Panel(r);
            float x = r.x + 16, w = r.width - 32, y = r.y + 12;
            UIKit.Heading(new Rect(x, y, w, 14), "GUNS");
            y += 20;
            bool broadsides = builder == null || builder.LeftCannons.Count + builder.RightCannons.Count > 0;
            Row(x, ref y, w, "LMB", "Port broadside", weapons.LeftReady01, broadsides);
            Row(x, ref y, w, "LMB", "Starboard broadside", weapons.RightReady01, broadsides);
            Row(x, ref y, w, "LMB", "Chase cannons", weapons.ChaseReady01, builder != null && builder.ChaseCannons.Count > 0);
            Row(x, ref y, w, "F", "Swivel gun", weapons.SwivelReady01, builder != null && builder.Swivels.Count > 0);
            Row(x, ref y, w, "Q", "Mortar", weapons.MortarReady01, builder != null && builder.Mortar != null);
        }

        static void Row(float x, ref float y, float w, string key, string name, float ready, bool fitted)
        {
            float kw = key.Length > 1 ? 30f : 18f;
            UIKit.Key(new Rect(x, y + 1, kw, 18), key, fitted);
            UIKit.Text(new Rect(x + kw + 8, y, 130, 20), name, 12, fitted ? UIKit.Cream : UIKit.WithAlpha(UIKit.Muted, 0.6f), fitted);
            var bar = new Rect(x + w - 92, y + 6, 92, 8);
            if (!fitted) UIKit.Text(new Rect(bar.x, y, bar.width, 20), "not fitted", 11, UIKit.WithAlpha(UIKit.Muted, 0.6f), false, TextAnchor.MiddleRight);
            else if (ready >= 1f) UIKit.Text(new Rect(bar.x, y, bar.width, 20), "READY", 11, UIKit.Gold, true, TextAnchor.MiddleRight);
            else UIKit.Bar(bar, ready, new Color(0.65f, 0.58f, 0.45f));
            y += 23;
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
