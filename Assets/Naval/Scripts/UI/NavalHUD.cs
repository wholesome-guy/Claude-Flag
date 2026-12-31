using UnityEngine;
using UnityEngine.InputSystem;

namespace Naval
{
    /// <summary>Ship HUD: hull, sails and speed card, weapons card, crosshair, enemy health bars, swivel lock, controls.</summary>
    public class NavalHUD : MonoBehaviour
    {
        // No script here uses GUILayout: skip IMGUI's extra Layout pass every frame.
        void Awake() => useGUILayout = true;

        /// <summary>The local player's HUD (the level-up screen draws the ship card under its tint).</summary>
        public static NavalHUD Instance { get; private set; }
        void OnEnable() => Instance = this;
        void OnDisable() { if (Instance == this) Instance = null; }

        public ShipController player;

        ShipWeapons weapons;
        Health health;
        Camera cam;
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
        }

        void Update()
        {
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
            // Draw order between scripts (a lower depth draws on top and sees clicks first). Unity only sorts by it
            // when the script takes the Layout pass, so every HUD script takes it and returns at once: no GUILayout here.
            // Behind RunHUD: the ship card and markers stay under the level-up cards and panels. On a phone also behind the
            // ability buttons beside the card, so the mortar's spyglass doesn't black them out.
            GUI.depth = TouchControls.On ? 2 : 1;
            if (Event.current.type == EventType.Layout) return;
            if (player == null || health == null) return;
            // The haven and results screens have the screen to themselves.
            var run = RunDirector.Instance;
            if (run != null && (run.Phase == RunPhase.Haven || run.Phase == RunPhase.Won || run.Phase == RunPhase.Lost)) return;
            // Behind RunHUD (a higher depth draws first): the ship card stays under the level-up cards and stats.
            var size = UIKit.Begin();
            float W = size.x, H = size.y;

            // World markers stay under menus: a card pick or the pause menu has the screen to itself.
            bool menu = GameUI.Blocking || PauseMenu.Open;
            if (cam && !menu) { DrawEnemyBars(); DrawSwivelLock(); DrawMark(); }
            if (weapons) DrawSpyglass(W, H);
            if (weapons && !(weapons.MortarAiming) && !menu && !AmmoWheel.IsOpen) DrawCrosshair(W, H);
            // While a level-up is open the cards screen draws the ship card itself, under its dark tint (like the
            // XP gauge), so the card never sits bright on top of the stats panel.
            var up = UpgradeDirector.Instance;
            if (up == null || !up.Choosing) DrawShipCard(W, H);
            if (TouchControls.On) TouchControls.Draw(W, H, weapons);

            if (run == null)
                UIKit.Pill(W - 16, 16, $"Ships sunk: {EnemyShipAI.Sunk}", UIKit.Ink, UIKit.Cream, 14, true);


            // The whirlpool and waterspout warnings were removed: the hazards read well enough on their own.
            if (!health.IsDead)
            {
                // The ammunition just loaded, or who has the gun (captain or crew): said up here with the warnings, in the stack under them.
                string note = weapons && !AmmoWheel.IsOpen ? weapons.Note : "";   // the wheel has the middle of the screen
                if (note.Length > 0)
                {
                    string text = note.ToUpperInvariant();
                    float w = UIKit.TextWidth(text, 15, true) + 40f;
                    float cy = UIKit.Banner(UIKit.Lane.Note, H * 0.2f, 40f) + 3f;
                    var r = new Rect(W * 0.5f - w * 0.5f, cy, w, 34f);
                    // Plain wine box with a brass edge: news, not danger, so no crimson.
                    UIKit.PlainPanel(r);
                    UIKit.Text(r, text, 15, UIKit.Cream, true, TextAnchor.MiddleCenter);
                }
            }

            // On a voyage RunHUD draws the ammunition wheel, over its own markers.
            if (run == null && !menu) AmmoWheel.Draw(W, H);

            if (health.IsDead && ShipCamera.Spectating == null)
            {
                float sy = UIKit.Banner(UIKit.Lane.Sinking, H * 0.28f, 64f);
                UIKit.Box(new Rect(0, sy, W, 64), new Color(0.3f, 0.02f, 0.02f, 0.45f));
                UIKit.Text(new Rect(0, sy, W, 64), run != null ? "YOUR SHIP IS GOING DOWN" : "YOUR SHIP IS GOING DOWN... REFITTING SHORTLY", 30, UIKit.Cream, true, TextAnchor.MiddleCenter);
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
                if (GhostVeil.Hidden(h)) continue;
                var p = UIKit.WorldToUI(cam, h.transform.position + Vector3.up * BarHeight(h));
                bool target = foe && TargetShip.Is(h);
                // Target ships carry a gold marker, seen from much further than the bars.
                if (target && p.z > 0f && p.z < 1600f) DrawTargetMarker(p);
                if (p.z <= 0f || p.z > 650f) continue;
                float bw = Mathf.Lerp(120f, 54f, p.z / 650f), bh = Mathf.Lerp(10f, 6f, p.z / 650f);
                var r = new Rect(p.x - bw * 0.5f, p.y, bw, bh);
                UIKit.Box(new Rect(r.x - 2, r.y - 2, r.width + 4, r.height + 4), new Color(0f, 0f, 0f, 0.45f), bh);
                UIKit.Bar(r, h.Normalized, foe ? UIKit.Red : UIKit.Green);
            }
        }

        /// <summary>A bobbing gold chevron over a ship that belongs to the target.</summary>
        static void DrawTargetMarker(Vector3 p)
        {
            float s = Mathf.Lerp(1f, 0.6f, p.z / 1600f);
            float bob = Mathf.Sin(Time.time * 4f) * 2f;
            float y = p.y - 22f * s + bob;
            var old = GUI.matrix;
            GUI.matrix = old * Matrix4x4.TRS(new Vector3(p.x, y, 0f), Quaternion.Euler(0, 0, 45f), Vector3.one * s);
            UIKit.Box(new Rect(-9, -9, 18, 18), new Color(0f, 0f, 0f, 0.55f), 3f);
            UIKit.Box(new Rect(-6.5f, -6.5f, 13, 13), UIKit.Gold, 2f);
            GUI.matrix = old;
            // On a phone the word is left out where the edge would cut it: the marker is enough.
            bool cut = TouchControls.On && (p.x < 40f || p.x > Screen.width / UIKit.Scale - 40f);
            if (p.z < 900f && !cut) UIKit.Text(new Rect(p.x - 40, y - 26 * s, 80, 14), "TARGET", Mathf.RoundToInt(11 * s), UIKit.Gold, true, TextAnchor.MiddleCenter);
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
            UIKit.Text(new Rect(r.x - 60, r.yMax + 2, s + 120, 18), weapons.SwivelInRange ? (TouchControls.On ? "SWIVEL" : "LMB  SWIVEL") : "OUT OF RANGE", 11, c, true, TextAnchor.MiddleCenter);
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

        // ---------- the ship card: a black top-down hull that fills with red as it takes damage, with every gun on it ----------

        static Texture2D hullTex, hullEdgeTex, lensTex;

        /// <summary>Half the hull's width (0..1) at <paramref name="t"/> from stern (0) to bow (1). The hull runs to
        /// t = 0.9; the bowsprit beyond it is drawn as a detail. A flat transom, straight sides, a pointed bow.</summary>
        static float HullHalf(float t)
        {
            if (t >= 0.9f) return 0f;
            if (t < 0.07f) return Mathf.Lerp(0.82f, 0.93f, Mathf.Sqrt(t / 0.07f));
            if (t < 0.52f) return Mathf.Lerp(0.93f, 1f, Mathf.SmoothStep(0f, 1f, (t - 0.07f) / 0.3f));
            float u = (t - 0.52f) / 0.38f;
            return Mathf.Pow(Mathf.Max(0f, 1f - Mathf.Pow(u, 1.7f)), 0.62f);
        }

        /// <summary>
        /// Top-down ship textures, made once: the hull fill (white, for tinting), and a detail layer — outline,
        /// inner rail, deck planks, quarterdeck and forecastle breaks, two masts, a hatch grating and the bowsprit.
        /// </summary>
        static void EnsureHullTextures()
        {
            if (hullTex != null) return;
            const int w = 96, h = 224;
            hullTex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            hullEdgeTex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var fill = new Color32[w * h];
            var edge = new Color32[w * h];
            float cx = w * 0.5f, maxHalf = w * 0.5f - 3f;
            float Circle(float x, float y, float px, float py, float r, float width)
                => Mathf.Clamp01(1f - Mathf.Abs(Mathf.Sqrt((x - px) * (x - px) + (y - py) * (y - py)) - r) / width);
            for (int y = 0; y < h; y++)
            {
                float t = (y + 0.5f) / h;   // rows run bottom (stern) to top (bow)
                float half = HullHalf(t) * maxHalf;
                for (int x = 0; x < w; x++)
                {
                    float px = x + 0.5f, dx = Mathf.Abs(px - cx), py = y + 0.5f;
                    float inside = t < 0.004f ? 0f : Mathf.Clamp01(half - dx + 0.5f);
                    float a = 0f;
                    if (inside > 0f)
                    {
                        float fromEdge = half - dx;
                        a = Mathf.Max(a, Mathf.Clamp01(1f - Mathf.Abs(fromEdge - 1.2f) / 1.3f));                  // outline
                        if (y < 2) a = Mathf.Max(a, inside);                                                          // transom
                        float rail = half - 5f;
                        if (rail > 2f && t > 0.03f && t < 0.86f) a = Mathf.Max(a, 0.5f * Mathf.Clamp01(1f - Mathf.Abs(dx - rail) / 0.9f));
                        if (dx < rail - 1f && t > 0.05f && t < 0.84f && (x % 6) == 0) a = Mathf.Max(a, 0.12f);     // planks
                        if (dx < rail && Mathf.Abs(t - 0.22f) < 0.004f) a = Mathf.Max(a, 0.55f);                     // quarterdeck break
                        if (dx < rail && Mathf.Abs(t - 0.72f) < 0.004f) a = Mathf.Max(a, 0.45f);                     // forecastle break
                        if (t > 0.47f && t < 0.53f && dx < 7f)                                                          // hatch grating
                            a = Mathf.Max(a, ((x % 3) == 0 || (y % 3) == 0 || dx > 6f || t < 0.475f || t > 0.525f) ? 0.4f : 0.08f);
                    }
                    // Masts, with a ring round each.
                    foreach (float mt in new[] { 0.36f, 0.62f })
                    {
                        float my = mt * h;
                        a = Mathf.Max(a, 0.85f * Circle(px, py, cx, my, 4.2f, 1.2f));
                        if ((px - cx) * (px - cx) + (py - my) * (py - my) < 9f) a = Mathf.Max(a, 0.55f);
                    }
                    // Bowsprit: a thin spar from the bow tip to the top edge.
                    if (t > 0.86f && dx < Mathf.Lerp(1.8f, 0.6f, (t - 0.86f) / 0.14f)) a = Mathf.Max(a, 0.8f);
                    fill[y * w + x] = new Color32(255, 255, 255, (byte)(inside * 255f));
                    edge[y * w + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(a) * 255f));
                }
            }
            hullTex.SetPixels32(fill); hullTex.Apply();
            hullEdgeTex.SetPixels32(edge); hullEdgeTex.Apply();
        }

        /// <summary>
        /// Bottom-left: the ship from above in see-through black; lost hull fills in soft red from the bow down. Each gun sits where it is aboard (broadsides at the sides, chase guns at the bow,
        /// the mortar amidships, swivels at the four corners, barrels at the stern), and fills up as it reloads;
        /// the one you'd fire now is ringed in gold. Hull numbers and sail setting underneath.
        /// </summary>
        /// <summary>The level-up screen: the ship card, drawn before (so under) its tint and stats panel.</summary>
        public void DrawShipCardUnderMenu(float H)
        {
            // On a phone the upgrade cards take the whole width: leave it out.
            if (player != null && health != null && !TouchControls.On) DrawShipCard(0f, H);
        }

        /// <summary>Where the ship card goes: bottom left, or on a phone the middle of the bottom edge, between the
        /// thumbs (raised when the abilities queue under it).</summary>
        public static Rect ShipCardRect(float W, float H)
        {
            if (!TouchControls.On) return new Rect(UIKit.Pad, H - UIKit.Pad - ShipCardH, ShipCardW, ShipCardH);
            return new Rect(UIKit.SafeL + UIKit.Pad, UIKit.Pad, TouchCardW, TouchCardH);   // a phone: top left
        }

        /// <summary>The phone's card: a little shorter, with a wider hull so the guns are big enough to tap.</summary>
        const float TouchCardW = 150f, TouchCardH = 194f;

        // Where the two guns picked by touch were last drawn (UI units).
        readonly System.Collections.Generic.List<(Vector2 at, TouchControls.GunMode gun)> gunSpots = new();
        int gunSpotsFrame = -9;

        /// <summary>The mortar or swivel on the ship card under a finger, the nearest within reach.</summary>
        public TouchControls.GunMode GunAt(Vector2 p)
        {
            var best = TouchControls.GunMode.None;
            if (Time.frameCount - gunSpotsFrame > 2) return best;
            float least = 34f;
            foreach (var (at, gun) in gunSpots)
            {
                float d = (p - at).magnitude;
                if (d < least) { least = d; best = gun; }
            }
            return best;
        }

        /// <summary>The picture of the gun that would fire now (null: none) and how far it has reloaded.</summary>
        public string CurrentGunIcon(out float ready)
        {
            ready = 0f;
            if (weapons == null) return null;
            return CurrentGun(out ready) switch
            {
                Gun.Port or Gun.Starboard => "broadside",
                Gun.Chase => "chase",
                Gun.Swivel => "swivel",
                Gun.Mortar => "mortar",
                Gun.Barrel => BarrelIcons[Mathf.Clamp(weapons.BarrelChoice, 0, BarrelIcons.Length - 1)],
                _ => null,
            };
        }

        void DrawShipCard(float W, float H)
        {
            EnsureHullTextures();
            var lib = AssetLibrary.I;
            if (lib != null && lib.uiCardFrame != null) { DrawSteamCard(ShipCardRect(W, H), lib); return; }
            const float sw = 76f, sh = 176f;   // room under the hull for the barrel label, then the hull points
            var panel = ShipCardRect(W, H);
            UIKit.Panel(panel, null, 10f, UIKit.InkSoft);
            var ship = new Rect(panel.center.x - sw * 0.5f, panel.y + 18, sw, sh);

            // A black ship; damage fills in red from the stern up, with a brighter band where damage was just taken.
            GUI.DrawTexture(ship, hullTex, ScaleMode.StretchToFill, true, 0f, new Color(0f, 0f, 0f, 0.62f), 0f, 0f);
            float n = health.Normalized;
            float settled = Mathf.Max(n, shownHull);
            var dmg = Color.Lerp(new Color(0.62f, 0.2f, 0.17f, 0.55f), new Color(0.85f, 0.4f, 0.32f, 0.7f), hurtFlash * 0.6f);
            FillHullBand(ship, 0f, 1f - settled, dmg);
            if (shownHull > n) FillHullBand(ship, 1f - shownHull, 1f - n, new Color(0.9f, 0.5f, 0.4f, 0.5f));
            GUI.DrawTexture(ship, hullEdgeTex, ScaleMode.StretchToFill, true, 0f, new Color(1f, 0.85f, 0.55f, 0.65f), 0f, 0f);

            if (weapons) DrawShipGuns(ship);

            float ty = panel.yMax - UIKit.Pad - 18;
            UIKit.Text(new Rect(panel.x, ty, panel.width, 18), $"{Num.Show(Mathf.Ceil(health.Current))} / {Num.Show(health.maxHealth)}", 14,
                n > 0.25f ? UIKit.Cream : UIKit.Red, true, TextAnchor.MiddleCenter);
        }

        /// <summary>
        /// The ship card dressed in the Steampunk UI pack: a riveted copper frame on dark rust, the black hull
        /// (red rising from the stern as it's damaged) with its guns, and the hull points below.
        /// </summary>
        void DrawSteamCard(Rect panel, AssetLibrary lib)
        {
            bool touch = TouchControls.On;
            float pw = panel.width, ph = panel.height, sw = touch ? 78f : 72f, sh = touch ? 132f : 168f;
            UIKit.Box(new Rect(panel.x + 4, panel.y + 6, panel.width, panel.height), new Color(0f, 0f, 0f, 0.3f), 18f);
            if (lib.uiCardBacking != null) UIKit.Sprite(new Rect(panel.x + 10, panel.y + 10, pw - 20, ph - 20), lib.uiCardBacking, new Color(1f, 0.62f, 0.58f, 0.9f));
            UIKit.Sprite(panel, lib.uiCardFrame);

            var ship = new Rect(panel.center.x - sw * 0.5f, panel.y + (touch ? 20f : 26f), sw, sh);
            GUI.DrawTexture(ship, hullTex, ScaleMode.StretchToFill, true, 0f, new Color(0f, 0f, 0f, 0.75f), 0f, 0f);
            float n = health.Normalized;
            // Damage fills up from the stern: the settled loss, then a brighter band for the hit just taken.
            float settled = Mathf.Max(n, shownHull);
            FillHullBand(ship, 0f, 1f - settled, Color.Lerp(new Color(0.62f, 0.2f, 0.17f, 0.6f), new Color(0.85f, 0.4f, 0.32f, 0.75f), hurtFlash * 0.6f));
            if (shownHull > n) FillHullBand(ship, 1f - shownHull, 1f - n, new Color(0.9f, 0.5f, 0.4f, 0.55f));
            GUI.DrawTexture(ship, hullEdgeTex, ScaleMode.StretchToFill, true, 0f, new Color(0.95f, 0.75f, 0.5f, 0.7f), 0f, 0f);
            if (weapons) DrawShipGuns(ship);

            // No bar: the red rising through the hull already shows the damage.
            UIKit.Text(new Rect(panel.x, ship.yMax + (touch ? 11f : 22f), pw, 18), $"{Num.Show(Mathf.Ceil(health.Current))} / {Num.Show(health.maxHealth)}", 13,
                n <= 0.25f ? UIKit.Red : UIKit.Cream, true, TextAnchor.MiddleCenter);
        }

        /// <summary>The ship card in the bottom-left corner. There is no sail gauge: the ship's own sails show
        /// the setting.</summary>
        public const float ShipCardW = 180f, ShipCardH = 262f;

        /// <summary>Height of the top-left row (the kill counter); the crew list and stats panel go below it.</summary>
        public const float TopRowH = 56f;
        /// <summary>The kill-streak box beside the kill counter stands a little taller than the row.</summary>
        public const float StreakH = 68f;
        /// <summary>Where the FPS readout and the things under the top row start (clear of the streak box).</summary>
        public const float UnderTopRow = UIKit.Pad + StreakH + 4f;

        /// <summary>Draw the hull silhouette between <paramref name="from"/> and <paramref name="to"/>
        /// (0 = stern, 1 = bow) in <paramref name="c"/>.</summary>
        static void FillHullBand(Rect ship, float from, float to, Color c)
        {
            from = Mathf.Clamp01(from); to = Mathf.Clamp01(to);
            if (to <= from) return;
            var r = new Rect(ship.x, ship.yMax - ship.height * to, ship.width, ship.height * (to - from));
            var old = GUI.color;
            GUI.color = c;
            GUI.DrawTextureWithTexCoords(r, hullTex, new Rect(0f, from, 1f, to - from), true);
            GUI.color = old;
        }

        void DrawShipGuns(Rect ship)
        {
            var b = player.GetComponent<ShipBuilder>();
            if (b == null) return;
            Gun current = CurrentGun(out _);
            bool touch = TouchControls.On;
            float s = touch ? 29f : 26f;   // the mortar and swivels are buttons on a phone
            float cx = ship.center.x;
            if (Event.current.type == EventType.Repaint) { gunSpots.Clear(); gunSpotsFrame = Time.frameCount; }
            Rect At(float x01, float t) => new Rect(cx + x01 * ship.width * 0.5f - s * 0.5f, ship.yMax - t * ship.height - s * 0.5f, s, s);

            if (b.LeftCannons.Count > 0) MiniGun(At(-0.98f, 0.45f), Gun.Port, weapons.LeftReady01, current == Gun.Port, b.LeftCannons.Count, 1f, "broadside");
            if (b.RightCannons.Count > 0) MiniGun(At(0.98f, 0.45f), Gun.Starboard, weapons.RightReady01, current == Gun.Starboard, b.RightCannons.Count, 1f, "broadside");
            if (b.ChaseCannons.Count > 0) MiniGun(At(0f, 0.9f), Gun.Chase, weapons.ChaseReady01, current == Gun.Chase, 0, 1f, "chase");
            if (b.Mortar != null)
            {
                var r = At(0f, 0.5f);
                MiniGun(r, Gun.Mortar, weapons.MortarReady01, current == Gun.Mortar, 0, touch ? 1.35f : 1f, "mortar");
                gunSpots.Add((r.center, TouchControls.GunMode.Mortar));
                if (TouchControls.Hint == TouchControls.Part.Mortar) TouchControls.Pulse(r.center, 22f);
            }
            if (b.Swivels.Count > 0)
            {
                bool on = current == Gun.Swivel;
                foreach (var (x, t) in new[] { (-0.62f, 0.76f), (0.62f, 0.76f), (-0.7f, 0.14f), (0.7f, 0.14f) })
                {
                    var r = At(x, t);
                    MiniGun(r, Gun.Swivel, weapons.SwivelReady01, on, 0, touch ? 1f : 0.8f, "swivel");
                    gunSpots.Add((r.center, TouchControls.GunMode.Swivel));
                    if (TouchControls.Hint == TouchControls.Part.Swivel) TouchControls.Pulse(r.center, 16f);
                }
            }
            if (weapons.HasBarrelRack)
            {
                var r = At(0f, 0.06f);
                MiniGun(r, Gun.Barrel, weapons.BarrelReady01, current == Gun.Barrel, 0, 1f, BarrelIcons[Mathf.Clamp(weapons.BarrelChoice, 0, BarrelIcons.Length - 1)]);
                // The barrel type shows in the note box at the top when the ammunition wheel changes it (ShipWeapons.SayMode).
            }
        }

        static readonly string[] BarrelIcons = { "barrel", "nails", "oil", "fireship", "smoke" };

        /// <summary>A round gun badge: dark while reloading (filling up from the bottom), bright when ready,
        /// ringed gold when it's the gun LMB would fire.</summary>
        static void MiniGun(Rect r, Gun gun, float ready, bool selected, int count, float scale = 1f, string icon = null)
        {
            if (scale != 1f) r = new Rect(r.center.x - r.width * scale * 0.5f, r.center.y - r.height * scale * 0.5f, r.width * scale, r.height * scale);
            bool up = ready >= 1f;
            float rad = r.width * 0.5f;
            if (selected) UIKit.Box(new Rect(r.x - 3, r.y - 3, r.width + 6, r.height + 6), UIKit.WithAlpha(UIKit.Gold, 0.95f), rad + 3);
            UIKit.Box(r, UIKit.WithAlpha(UIKit.Ink, 0.92f), rad);
            UIKit.Outline(r, UIKit.WithAlpha(UIKit.Edge, 0.5f), 1f, rad);
            if (!up)
            {
                float fh = r.height * ready;
                UIKit.Box(new Rect(r.x, r.yMax - fh, r.width, fh), new Color(1f, 0.8f, 0.3f, 0.35f), Mathf.Min(rad, fh * 0.5f));
            }
            Color c = up ? UIKit.Cream : UIKit.WithAlpha(UIKit.Muted, 0.8f);
            float cx = r.center.x, cy = r.center.y, k = r.width / 24f;
            var art = TrinketIcons.Load("GunIcons", icon);
            if (art != null)
            {
                // Generated gun picture, a little larger than the badge so it reads; grey while reloading.
                // The swivel is thin: on a phone it needs the extra size to read as a button.
                float g = r.width * (gun == Gun.Swivel && TouchControls.On ? 1.6f : 1.15f);
                var old = GUI.color;
                GUI.color = up ? Color.white : new Color(0.55f, 0.55f, 0.55f, 0.85f);
                GUI.DrawTexture(new Rect(cx - g * 0.5f, cy - g * 0.5f, g, g), art, ScaleMode.ScaleToFit, true);
                GUI.color = old;
                if (count > 0) UIKit.Text(new Rect(r.xMax - 8, r.yMax - 10, 16, 12), count.ToString(), 9, UIKit.Gold, true, TextAnchor.MiddleCenter);
                return;
            }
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
            // The lens is a little shorter than the screen: close the strips above and below it too.
            UIKit.Box(new Rect(lens.x, 0, size, lens.y + 1), black);
            UIKit.Box(new Rect(lens.x, lens.yMax - 1, size, H - lens.yMax + 1), black);
            UIKit.Outline(new Rect(lens.x + size * 0.035f, lens.y + size * 0.035f, size * 0.93f, size * 0.93f), new Color(0.75f, 0.58f, 0.25f, 0.8f * a), 3f, size * 0.465f);

            // Fine crosshair and range read-out.
            var line = new Color(1f, 1f, 1f, 0.35f * a);
            UIKit.Box(new Rect(W * 0.5f - size * 0.3f, H * 0.5f - 0.5f, size * 0.6f, 1f), line);
            UIKit.Box(new Rect(W * 0.5f - 0.5f, H * 0.5f - size * 0.3f, 1f, size * 0.6f), line);
            float d2 = Ballistics.FlatDistance(weapons.MortarPoint, player.transform.position);
            bool ready = weapons.MortarReady01 >= 1f;
            string info = $"{Mathf.RoundToInt(d2)} m" + (d2 >= weapons.mortarMaxRange - 1f ? "  ·  MAX RANGE" : d2 <= weapons.mortarMinRange + 1f ? "  ·  TOO CLOSE" : "");
            UIKit.Text(new Rect(0, H * 0.5f + size * 0.33f, W, 22), info, 16, UIKit.WithAlpha(UIKit.Cream, a), true, TextAnchor.MiddleCenter);
            UIKit.Text(new Rect(0, H * 0.5f + size * 0.33f + 22, W, 18),
                ready ? (TouchControls.On ? (weapons.ClusterOn ? "SHRAPNEL SHELLS READY" : "READY") : (weapons.ClusterOn ? "LMB  FIRE SHRAPNEL SHELLS" : "LMB  FIRE") + (weapons.clusterMortar ? "   ·   HOLD R  AMMO" : "")) : "RELOADING", 12, UIKit.WithAlpha(ready ? UIKit.Gold : UIKit.Muted, a), true, TextAnchor.MiddleCenter);
        }

        enum Gun { None, Port, Starboard, Chase, Swivel, Mortar, Barrel }
    }
}
