using UnityEngine;
using UnityEngine.InputSystem;

namespace Naval
{
    /// <summary>Lightweight IMGUI HUD: hull, sails, speed, ram, weapon reloads, enemy health bars, controls.</summary>
    public class NavalHUD : MonoBehaviour
    {
        public ShipController player;

        ShipWeapons weapons;
        Health health;
        Camera cam;
        Texture2D white;
        GUIStyle label, small, big, center;
        bool showHelp = true;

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
            white = Texture2D.whiteTexture;
            // In a run the haven screen lists the controls, so keep the help panel tucked away (H shows it).
            if (FindAnyObjectByType<RunDirector>()) showHelp = false;
        }

        void Update()
        {
            var kb = Keyboard.current;
            if (kb != null && kb.hKey.wasPressedThisFrame) showHelp = !showHelp;
        }

        void Styles()
        {
            if (label != null) return;
            label = new GUIStyle(GUI.skin.label) { fontSize = 15, fontStyle = FontStyle.Bold };
            label.normal.textColor = new Color(0.95f, 0.9f, 0.78f);
            small = new GUIStyle(label) { fontSize = 12, fontStyle = FontStyle.Normal };
            big = new GUIStyle(label) { fontSize = 24, alignment = TextAnchor.MiddleCenter };
            center = new GUIStyle(label) { alignment = TextAnchor.MiddleCenter };
        }

        void Bar(Rect r, float v, Color fill)
        {
            GUI.color = new Color(0f, 0f, 0f, 0.55f);
            GUI.DrawTexture(r, white);
            GUI.color = fill;
            GUI.DrawTexture(new Rect(r.x + 2, r.y + 2, (r.width - 4) * Mathf.Clamp01(v), r.height - 4), white);
            GUI.color = Color.white;
        }

        void Panel(Rect r)
        {
            GUI.color = new Color(0.05f, 0.04f, 0.03f, 0.55f);
            GUI.DrawTexture(r, white);
            GUI.color = Color.white;
        }

        void OnGUI()
        {
            if (player == null || health == null) return;
            // The haven and results screens have the screen to themselves.
            var run = RunDirector.Instance;
            if (run != null && (run.Phase == RunPhase.Haven || run.Phase == RunPhase.Won || run.Phase == RunPhase.Lost)) return;
            Styles();
            float W = Screen.width, H = Screen.height;

            // Enemy health bars
            if (cam)
            {
                foreach (var h in Health.All)
                {
                    if (h == null || h.team == health.team || h.IsDead) continue;
                    Vector3 sp = cam.WorldToScreenPoint(h.transform.position + Vector3.up * 36f);
                    if (sp.z <= 0f || sp.z > 600f) continue;
                    float bw = Mathf.Lerp(110f, 50f, sp.z / 600f);
                    Bar(new Rect(sp.x - bw * 0.5f, H - sp.y, bw, 9f), h.Normalized, new Color(0.85f, 0.2f, 0.15f));
                }
            }

            // Swivel lock
            if (weapons && weapons.SwivelTarget && cam)
            {
                Vector3 sp = cam.WorldToScreenPoint(ShipWeapons.TargetCenter(weapons.SwivelTarget));
                if (sp.z > 0f)
                {
                    float s = 34f;
                    var r = new Rect(sp.x - s * 0.5f, H - sp.y - s * 0.5f, s, s);
                    Color c = weapons.SwivelInRange && weapons.SwivelReady01 >= 1f ? new Color(1f, 0.85f, 0.3f) : new Color(0.6f, 0.6f, 0.6f);
                    GUI.color = c;
                    GUI.DrawTexture(new Rect(r.x, r.y, s, 2), white);
                    GUI.DrawTexture(new Rect(r.x, r.yMax - 2, s, 2), white);
                    GUI.DrawTexture(new Rect(r.x, r.y, 2, s), white);
                    GUI.DrawTexture(new Rect(r.xMax - 2, r.y, 2, s), white);
                    GUI.color = Color.white;
                    GUI.Label(new Rect(r.x - 30, r.yMax, s + 60, 20), weapons.SwivelInRange ? "LMB: SWIVEL" : "OUT OF RANGE", small);
                }
            }

            // Crosshair and active battery
            if (weapons)
            {
                GUI.color = new Color(1f, 1f, 1f, 0.8f);
                GUI.DrawTexture(new Rect(W * 0.5f - 1, H * 0.5f - 8, 2, 16), white);
                GUI.DrawTexture(new Rect(W * 0.5f - 8, H * 0.5f - 1, 16, 2), white);
                GUI.color = Color.white;
                string zone = weapons.MortarAiming ? "MORTAR - LMB to fire" : weapons.SwivelAiming ? (weapons.SwivelInRange ? "SWIVEL GUN - LMB to fire" : weapons.SwivelTarget ? "SWIVEL GUN - target out of range" : "SWIVEL GUN - point at a ship") : weapons.Zone switch
                {
                    ShipWeapons.AimZone.Left => "PORT BROADSIDE",
                    ShipWeapons.AimZone.Right => "STARBOARD BROADSIDE",
                    ShipWeapons.AimZone.Front => "CHASE CANNONS",
                    _ => "",
                };
                GUI.Label(new Rect(W * 0.5f - 200, H * 0.5f + 24, 400, 24), zone, center);
            }

            // Bottom-left: ship status
            var panel = new Rect(16, H - 150, 300, 134);
            Panel(panel);
            GUI.Label(new Rect(28, H - 144, 200, 22), "HULL", label);
            Bar(new Rect(90, H - 140, 210, 16), health.Normalized, new Color(0.3f, 0.75f, 0.35f));
            GUI.Label(new Rect(28, H - 116, 200, 22), "SAILS", label);
            float seg = 210f / Mathf.Max(1, player.MaxSailLevel);
            for (int i = 0; i < player.MaxSailLevel; i++)
                Bar(new Rect(90 + i * seg, H - 112, seg - 6, 16), player.sailLevel > i ? 1f : 0f, new Color(0.92f, 0.88f, 0.75f));
            string sailName = player.sailLevel == 0 ? "furled" : player.sailLevel == player.MaxSailLevel ? "full" : "half";
            GUI.Label(new Rect(28, H - 62, 270, 22), $"SAIL   {sailName}", label);
            GUI.Label(new Rect(28, H - 88, 270, 22), $"SPEED  {Mathf.Max(0f, player.ForwardSpeed) * 1.944f:0.0} kn", label);
            if (player.HasRam) GUI.Label(new Rect(28, H - 38, 280, 20), "Ram fitted - hit ships bow-first at speed", small);

            // Bottom-right: weapons
            if (weapons)
            {
                var wp = new Rect(W - 316, H - 150, 300, 134);
                Panel(wp);
                var b = weapons.GetComponent<ShipBuilder>();
                Row(wp, 0, "Port broadside  [LMB]", weapons.LeftReady01, true);
                Row(wp, 1, "Starboard broadside", weapons.RightReady01, true);
                Row(wp, 2, "Chase cannons", weapons.ChaseReady01, b.ChaseCannons.Count > 0);
                Row(wp, 3, "Swivel gun  [hold F]", weapons.SwivelReady01, b.Swivels.Count > 0);
                Row(wp, 4, "Mortar  [hold Q]", weapons.MortarReady01, b.Mortar != null);
            }

            if (run == null) GUI.Label(new Rect(W - 220, 16, 200, 24), $"Ships sunk: {EnemyShipAI.Sunk}", label);

            if (showHelp)
            {
                var hp = new Rect(16, 16, 330, 240);
                Panel(hp);
                GUI.Label(new Rect(28, 24, 310, 200),
                    "W          half sail, again for full (hold = full)\n" +
                    "S           lower sails (hold = furl)\n" +
                    "A / D    steer\n" +
                    "Mouse    look - left/right = broadside,\n" +
                    "             forward = chase cannons\n" +
                    "RMB      aim (white arcs, mouse up = further)\n" +
                    "LMB      fire\n" +
                    "Hold F   aim swivel gun (LMB fires)\n" +
                    "Hold Q   aim mortar (LMB fires)\n" +
                    "Space    trim sails (time it for a boost)\n" +
                    "1/2/3    pick an upgrade card\n" +
                    "Scroll   zoom     Esc  free cursor     H  hide", small);
            }

            if (health.IsDead)
                GUI.Label(new Rect(0, H * 0.3f, W, 40), run != null ? "Your ship is going down!" : "Your ship is going down... refitting shortly", big);
        }

        void Row(Rect panel, int i, string name, float ready, bool fitted)
        {
            float y = panel.y + 8 + i * 25;
            GUI.color = fitted ? Color.white : new Color(1f, 1f, 1f, 0.35f);
            GUI.Label(new Rect(panel.x + 12, y, 180, 22), name, small);
            GUI.color = Color.white;
            if (!fitted) { GUI.Label(new Rect(panel.x + 188, y, 100, 22), "not fitted", small); return; }
            Bar(new Rect(panel.x + 188, y + 4, 100, 14), ready, ready >= 1f ? new Color(0.95f, 0.8f, 0.3f) : new Color(0.55f, 0.5f, 0.4f));
        }
    }
}
