using UnityEngine;
using UnityEngine.InputSystem;

namespace Naval
{
    /// <summary>Ship HUD: hull, sails and speed card, weapons card, crosshair, enemy health bars, swivel lock, controls.</summary>
    public class NavalHUD : MonoBehaviour
    {
        // No script here uses GUILayout: skip IMGUI's extra Layout pass every frame.
        void Awake() => useGUILayout = false;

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
            // Nothing here takes input (no buttons, no fields): it only draws, and drawing only shows on
            // Repaint. Skip the mouse and key events instead of laying out the whole HUD for each of them.
            if (Event.current.type != EventType.Repaint) return;
            // The haven and results screens have the screen to themselves.
            var run = RunDirector.Instance;
            if (run != null && (run.Phase == RunPhase.Haven || run.Phase == RunPhase.Won || run.Phase == RunPhase.Lost)) return;
            var size = UIKit.Begin();
            float W = size.x, H = size.y;

            // World markers stay under menus: a card pick or the pause menu has the screen to itself.
            bool menu = GameUI.Blocking || PauseMenu.Open;
            if (cam && !menu) { DrawEnemyBars(); DrawSwivelLock(); DrawMark(); }
            if (weapons) DrawSpyglass(W, H);
            if (weapons && !(weapons.MortarAiming) && !menu) DrawCrosshair(W, H);
            DrawShipCard(H);

            if (run == null)
            {
                if (EnemyShipAI.Sunk != shownSunk || sunkText == null) { shownSunk = EnemyShipAI.Sunk; sunkText = $"Ships sunk: {shownSunk}"; }
                UIKit.Pill(W - 16, 16, sunkText, UIKit.Ink, UIKit.Cream, 14, true);
            }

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
                    if (UIKit.Steam != null)
                    {
                        // The brass plate with a pulsing crimson inside.
                        r = new Rect(r.x - 20f, r.y - 3f, r.width + 40f, r.height + 6f);
                        UIKit.BrassPlate(r, Color.Lerp(UIKit.Crimson, UIKit.FaceCrimsonHover, pulse), Color.white);
                    }
                    else
                    {
                        UIKit.Plate(r, UIKit.WithAlpha(UIKit.CrimsonDeep, 0.9f), 10f);
                        UIKit.Outline(r, UIKit.WithAlpha(UIKit.Red, pulse), 1.5f, 10f);
                    }
                    UIKit.Text(r, warn, 15, UIKit.WithAlpha(UIKit.Cream, pulse + 0.2f), true, TextAnchor.MiddleCenter);
                }
            }

            if (health.IsDead && ShipCamera.Spectating == null)
            {
                UIKit.Box(new Rect(0, H * 0.28f, W, 64), new Color(0.3f, 0.02f, 0.02f, 0.45f));
                UIKit.Text(new Rect(0, H * 0.28f, W, 64), run != null ? "YOUR SHIP IS GOING DOWN" : "YOUR SHIP IS GOING DOWN... REFITTING SHORTLY", 30, UIKit.Cream, true, TextAnchor.MiddleCenter);
            }
        }

        int shownSunk = -1;
        string sunkText;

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
            if (p.z < 900f) UIKit.Text(new Rect(p.x - 40, y - 26 * s, 80, 14), "TARGET", Mathf.RoundToInt(11 * s), UIKit.Gold, true, TextAnchor.MiddleCenter);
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
            foreach (var d in CrossDirs)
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

        static readonly Vector2[] CrossDirs = { Vector2.up, Vector2.down, Vector2.left, Vector2.right };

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
        void DrawShipCard(float H)
        {
            EnsureHullTextures();
            var lib = AssetLibrary.I;
            if (lib != null && lib.uiCardFrame != null) { DrawSteamCard(H, lib); return; }
            const float sw = 76f, sh = 176f, pw = 176f, ph = 262f;   // room under the hull for the barrel label, then the hull points
            var panel = new Rect(UIKit.Pad, H - UIKit.Pad - ph, pw, ph);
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
            UIKit.Text(new Rect(panel.x, ty, panel.width, 18), HullText(), 14,
                n > 0.25f ? UIKit.Cream : UIKit.Red, true, TextAnchor.MiddleCenter);
        }

        /// <summary>
        /// The ship card dressed in the Steampunk UI pack: a riveted copper frame on dark rust, the black hull
        /// (red rising from the stern as it's damaged) with its guns, and the hull points below.
        /// </summary>
        void DrawSteamCard(float H, AssetLibrary lib)
        {
            const float pw = 180f, sw = 72f, sh = 168f, ph = 262f;
            var panel = new Rect(UIKit.Pad, H - UIKit.Pad - ph, pw, ph);
            UIKit.Box(new Rect(panel.x + 4, panel.y + 6, panel.width, panel.height), new Color(0f, 0f, 0f, 0.3f), 18f);
            if (lib.uiCardBacking != null) UIKit.Sprite(new Rect(panel.x + 10, panel.y + 10, pw - 20, ph - 20), lib.uiCardBacking, new Color(1f, 0.62f, 0.58f, 0.9f));
            UIKit.Sprite(panel, lib.uiCardFrame);

            var ship = new Rect(panel.center.x - sw * 0.5f, panel.y + 26, sw, sh);
            GUI.DrawTexture(ship, hullTex, ScaleMode.StretchToFill, true, 0f, new Color(0f, 0f, 0f, 0.75f), 0f, 0f);
            float n = health.Normalized;
            // Damage fills up from the stern: the settled loss, then a brighter band for the hit just taken.
            float settled = Mathf.Max(n, shownHull);
            FillHullBand(ship, 0f, 1f - settled, Color.Lerp(new Color(0.62f, 0.2f, 0.17f, 0.6f), new Color(0.85f, 0.4f, 0.32f, 0.75f), hurtFlash * 0.6f));
            if (shownHull > n) FillHullBand(ship, 1f - shownHull, 1f - n, new Color(0.9f, 0.5f, 0.4f, 0.55f));
            GUI.DrawTexture(ship, hullEdgeTex, ScaleMode.StretchToFill, true, 0f, new Color(0.95f, 0.75f, 0.5f, 0.7f), 0f, 0f);
            if (weapons) DrawShipGuns(ship);

            // No bar: the red rising through the hull already shows the damage.
            UIKit.Text(new Rect(panel.x, ship.yMax + 22, pw, 18), HullText(), 13,
                n <= 0.25f ? UIKit.Red : UIKit.Cream, true, TextAnchor.MiddleCenter);
        }

        float hullShownCur = float.NaN, hullShownMax = float.NaN;
        string hullText;

        /// <summary>"1,250 / 2,000": rebuilt only when the hull points change, not every frame.</summary>
        string HullText()
        {
            float cur = Mathf.Ceil(health.Current), max = health.maxHealth;
            if (hullText == null || cur != hullShownCur || max != hullShownMax)
            {
                hullShownCur = cur; hullShownMax = max;
                hullText = $"{Num.Show(cur)} / {Num.Show(max)}";
            }
            return hullText;
        }

        /// <summary>The ship card in the bottom-left corner. There is no sail gauge: the ship's own sails show
        /// the setting.</summary>
        public const float ShipCardW = 180f, ShipCardH = 262f;

        /// <summary>Height of the top-left row (the kill counter); the crew list and stats panel go below it.</summary>
        public const float TopRowH = 56f;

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
            if (builder == null || builderOf != player) { builder = player.GetComponent<ShipBuilder>(); builderOf = player; }
            var b = builder;
            if (b == null) return;
            Gun current = CurrentGun(out _);
            const float s = 26f;
            float cx = ship.center.x;
            Rect At(float x01, float t) => new Rect(cx + x01 * ship.width * 0.5f - s * 0.5f, ship.yMax - t * ship.height - s * 0.5f, s, s);

            if (b.LeftCannons.Count > 0) MiniGun(At(-0.98f, 0.45f), Gun.Port, weapons.LeftReady01, current == Gun.Port, b.LeftCannons.Count, 1f, "broadside");
            if (b.RightCannons.Count > 0) MiniGun(At(0.98f, 0.45f), Gun.Starboard, weapons.RightReady01, current == Gun.Starboard, b.RightCannons.Count, 1f, "broadside");
            if (b.ChaseCannons.Count > 0) MiniGun(At(0f, 0.9f), Gun.Chase, weapons.ChaseReady01, current == Gun.Chase, 0, 1f, "chase");
            if (b.Mortar != null) MiniGun(At(0f, 0.5f), Gun.Mortar, weapons.MortarReady01, current == Gun.Mortar, 0, 1f, "mortar");
            if (b.Swivels.Count > 0)
            {
                bool on = current == Gun.Swivel;
                foreach (var (x, t) in SwivelSpots)
                    MiniGun(At(x, t), Gun.Swivel, weapons.SwivelReady01, on, 0, 0.8f, "swivel");
            }
            if (weapons.HasBarrelRack)
            {
                var r = At(0f, 0.06f);
                MiniGun(r, Gun.Barrel, weapons.BarrelReady01, current == Gun.Barrel, 0, 1f, BarrelIcons[Mathf.Clamp(weapons.BarrelChoice, 0, 2)]);
                UIKit.Text(new Rect(r.x - 40, r.yMax + 1, r.width + 80, 12), ShipWeapons.BarrelNames[weapons.BarrelChoice] + (CarriesSeveralBarrels() ? "  ·  R" : ""), 9,
                    UIKit.WithAlpha(UIKit.Cream, 0.85f), true, TextAnchor.MiddleCenter);
            }
        }

        static readonly string[] BarrelIcons = { "barrel", "nails", "oil" };
        static readonly (float x, float t)[] SwivelSpots = { (-0.62f, 0.76f), (0.62f, 0.76f), (-0.7f, 0.14f), (0.7f, 0.14f) };
        // Looked up once, not every frame (and again only if the ship or camera is swapped).
        ShipBuilder builder;
        ShipController builderOf;
        ShipCamera shipCam;
        Camera shipCamOf;

        bool CarriesSeveralBarrels()
        {
            int k = weapons.barrelKinds;
            return (k & (k - 1)) != 0;
        }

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
                float g = r.width * 1.15f;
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
            if (cam && (shipCam == null || shipCamOf != cam)) { shipCam = cam.GetComponent<ShipCamera>(); shipCamOf = cam; }
            var sc = cam ? shipCam : null;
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
            float d2 = Ballistics.FlatDistance(weapons.MortarPoint, player.transform.position);
            bool ready = weapons.MortarReady01 >= 1f;
            string info = $"{Mathf.RoundToInt(d2)} m" + (d2 >= weapons.mortarMaxRange - 1f ? "  ·  MAX RANGE" : d2 <= weapons.mortarMinRange + 1f ? "  ·  TOO CLOSE" : "");
            UIKit.Text(new Rect(0, H * 0.5f + size * 0.33f, W, 22), info, 16, UIKit.WithAlpha(UIKit.Cream, a), true, TextAnchor.MiddleCenter);
            UIKit.Text(new Rect(0, H * 0.5f + size * 0.33f + 22, W, 18),
                ready ? (weapons.clusterMortar ? "LMB  FIRE SHRAPNEL SHELLS" : "LMB  FIRE") : "RELOADING", 12, UIKit.WithAlpha(ready ? UIKit.Gold : UIKit.Muted, a), true, TextAnchor.MiddleCenter);
        }

        enum Gun { None, Port, Starboard, Chase, Swivel, Mortar, Barrel }

        void DrawHelp(float H)
        {
            var rows = HelpRows;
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

        static readonly string[,] HelpRows =
            {
                { "W", "half sail, again for full (hold = full)" },
                { "S", "lower sails (hold = furl)" },
                { "A D", "steer" },
                { "Mouse", "look: sides = broadsides, ahead = chasers" },
                { "RMB", "aim (mouse up = further)" },
                { "LMB", "fire" },
                { "F", "hold to aim the swivel gun" },
                { "E", "one-time ability (Kite Rig / Diving Bell)" },
                { "Q", "hold to aim the mortar (spyglass)" },
                { "Astern", "look back + LMB drops a barrel" },
                { "R", "switch barrel type" },
                { "Space", "trim as a gust fills the sails (boost)" },
                { "1 2 3", "pick an upgrade card" },
                { "Scroll", "zoom" },
                { "Esc", "free the cursor" },
                { "H", "hide this" },
            };
    }
}
