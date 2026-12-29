using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Naval
{
    /// <summary>
    /// Playground mode (from the title screen) and its cheats, opened with F3 anywhere once the playground
    /// is on, even on the title screen: pick the next target, invincibility, one-shot kills, levels, any card, any weapon, any
    /// trinket, weather and hazards on demand, enemy spawns, teleports and game speed.
    /// Rules run on the host, so anything that changes the world is host or solo only.
    /// </summary>
    public class DebugPanel : MonoBehaviour
    {
        // No script here uses GUILayout: skip IMGUI's extra Layout pass every frame.
        void Awake() => useGUILayout = true;

        /// <summary>The local captain takes no damage (host or solo).</summary>
        public static bool God;
        /// <summary>The crew's shots sink anything they hit (host or solo).</summary>
        public static bool OneShot;
        /// <summary>Playground mode: the debug panel opens with F3 anywhere. Off in a normal game.</summary>
        public static bool Playground;
        /// <summary>Developer mode: shows the PLAYGROUND button on the title screen. Toggled with
        /// Ctrl + Shift + D on the title screen (no game controls use that), and remembered between sessions.</summary>
        public static bool DevMode;
        /// <summary>Playground: run the co-op upgrade timer (the stopwatch) even offline. On by default in the editor.</summary>
        public static bool CoopTimer;   // set in ResetStatics
        /// <summary>Playground: the game speed picked in the panel, kept through level-ups and hit shots.</summary>
        public static float Speed = 1f;
        /// <summary>When developer mode last changed, for the title screen's brief notice.</summary>
        public static float DevModeChangedAt = -99f;
        const string DevModeKey = "PirateRun.DevMode";

        static DebugPanel instance;
        bool open;
        int tab, page;
        Navy spawnNavy = Navy.Crocodile;
        ShipSize spawnSize = ShipSize.Medium;
        string note = "";
        float noteUntil;

        static readonly string[] Tabs = { "TARGETS", "CHEATS", "WEAPONS", "CARDS", "TRINKETS", "WORLD" };
        int pickEncounter = (int)Encounter.Treasure;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { God = false; OneShot = false; Playground = false; Speed = 1f; instance = null; DevMode = PlayerPrefs.GetInt(DevModeKey, 0) == 1; DevModeChangedAt = -99f; CoopTimer = Application.isEditor; }

        /// <summary>Turn the playground on and open the panel on its TARGETS tab.</summary>
        public static void EnterPlayground()
        {
            Playground = true;
            if (instance == null) return;
            instance.tab = 0;
            instance.SetOpen(true);
        }

        public static void Close() { if (instance) instance.SetOpen(false); }

        /// <summary>Leave the Playground and close its panel (another title button was pressed, or PLAYGROUND again).</summary>
        public static void ExitPlayground()
        {
            if (instance) instance.LeavePlayground();
            else Playground = false;
        }

        /// <summary>The panel is showing (Esc closes it before anything else).</summary>
        public static bool IsOpen => instance != null && instance.open;

        void SetOpen(bool on)
        {
            if (on == open) return;
            open = on;
            if (open) GameUI.OpenMenus++;
            else GameUI.OpenMenus = Mathf.Max(0, GameUI.OpenMenus - 1);
        }

        void LeavePlayground()
        {
            Playground = false; God = false; OneShot = false; Speed = 1f;
            var run = RunDirector.Instance;
            if (run) { run.forcedEncounter = -1; run.forcedNavy = -1; }
            UpgradeDirector.ApplyTimeScale(1f);   // fixedDeltaTime too, or physics stays on the slow-motion step
            SetOpen(false);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (instance) return;
            var go = new GameObject("Debug Panel");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<DebugPanel>();
        }

        /// <summary>Called by <see cref="Health.TakeDamage"/> on the authority: returns the damage to apply.</summary>
        public static float Filter(Health target, float amount, Health source)
        {
            if (DramaticEntry.Protects(target)) return 0f;   // ships making a sky/deep entrance can't be hurt
            if (ShipAbility.Protected(target)) return 0f;    // diving (or leaping) with an ability card
            if (target.team == 0 && target.TryGetComponent(out Captain cap) && cap.Escaped) return 0f;   // safe in the haven
            if (God && target.team == 0)
            {
                var me = Captain.Local;
                if (me && me.Health == target) return 0f;
            }
            if (OneShot && source && source.team == 0 && target.team != 0) return target.Current + target.maxHealth;
            return amount;
        }

        void Update()
        {
            var kb = Keyboard.current;
            // The secret: Ctrl + Shift + D on the title screen turns developer mode on or off.
            if (kb != null && RunHUD.OnTitle && kb.dKey.wasPressedThisFrame && kb.ctrlKey.isPressed && kb.shiftKey.isPressed)
            {
                DevMode = !DevMode;
                DevModeChangedAt = Time.unscaledTime;
                PlayerPrefs.SetInt(DevModeKey, DevMode ? 1 : 0);
                PlayerPrefs.Save();
                if (!DevMode && Playground) { Playground = false; SetOpen(false); }
            }
            if (!Playground) { if (open) SetOpen(false); return; }
            // The panel outlives scene loads, but a new run resets the menu count to 0: count ourselves again,
            // or clicks on the open panel would fire the guns and turn the camera.
            if (open && GameUI.OpenMenus <= 0) GameUI.OpenMenus = 1;
            if (kb == null || !kb.f3Key.wasPressedThisFrame) return;
            SetOpen(!open);
        }

        void OnDisable()
        {
            if (open) GameUI.OpenMenus = Mathf.Max(0, GameUI.OpenMenus - 1);
            open = false;
        }

        void Say(string s) { note = s; noteUntil = Time.unscaledTime + 3f; Debug.Log("[Debug] " + s); }

        void OnGUI()
        {
            // Draw order between scripts (a lower depth draws on top and sees clicks first). Unity only sorts by it
            // when the script takes the Layout pass, so every HUD script takes it and returns at once: no GUILayout here.
            GUI.depth = -100;   // the Playground panel, over everything but the FPS readout
            if (Event.current.type == EventType.Layout) return;
            if (!Playground) return;
            UIKit.Begin();
            if (!open)
            {
                // Under the level and kills cards, so it never covers them.
                UIKit.Pill(14f, RunHUD.OnTitle ? 14f : 64f, "PLAYGROUND  ·  F3", new Color(0.1f, 0.25f, 0.15f, 0.85f), UIKit.Cream, 12);
                return;
            }
            // On the title screen the menu sits on the left, so the panel goes to the right.
            float sw = Screen.width / UIKit.Scale;
            var r = new Rect(RunHUD.OnTitle ? sw - 600f : 20f, 90, 580, 640);
            UIKit.Panel(r, UIKit.Gold, 12f, UIKit.WithAlpha(UIKit.Ink, 0.95f));
            UIKit.Text(new Rect(r.x + 16, r.y + 10, 300, 26), "DEBUG PANEL", 18, UIKit.Gold, true);
            UIKit.Text(new Rect(r.x, r.y + 10, r.width - 16, 26), "F3 to close", 12, UIKit.Muted, false, TextAnchor.MiddleRight);

            float tw = (r.width - 32 - (Tabs.Length - 1) * 6) / Tabs.Length;
            for (int i = 0; i < Tabs.Length; i++)
                if (UIKit.Button(new Rect(r.x + 16 + i * (tw + 6), r.y + 42, tw, 30), Tabs[i], tab == i, 13)) { tab = i; page = 0; }

            var body = new Rect(r.x + 16, r.y + 86, r.width - 32, r.height - 130);
            var me = Captain.Local;
            if (me == null && tab != 0 && tab != 4) UIKit.Text(body, "Start a voyage first: there is no ship yet.", 14, UIKit.Muted, false, TextAnchor.UpperLeft);
            else
                switch (tab)
                {
                    case 0: DrawTargets(body, me); break;
                    case 1: DrawCheats(body, me); break;
                    case 2: DrawWeapons(body, me); break;
                    case 3: DrawCards(body, me); break;
                    case 4: DrawTrinkets(body); break;
                    case 5: DrawWorld(body, me); break;
                }

            string foot = Net.IsClient ? "You are a client: world cheats only work for the host." : Time.unscaledTime < noteUntil ? note : "";
            UIKit.Text(new Rect(r.x + 16, r.yMax - 36, r.width - 32, 24), Time.unscaledTime < noteUntil ? note : foot, 12,
                Net.IsClient && Time.unscaledTime >= noteUntil ? UIKit.Red : UIKit.Green);
            // Clicks on the panel's background must not reach the haven or card buttons under it.
            UIKit.SwallowPointer(r);
        }

        // ---------- layout helpers ----------

        float y0;
        Rect body;
        void Begin(Rect b) { body = b; y0 = b.y; }
        Rect Row(float h = 32f) { var r = new Rect(body.x, y0, body.width, h); y0 += h + 8f; return r; }
        static Rect Cell(Rect row, int i, int n) { float w = (row.width - (n - 1) * 8f) / n; return new Rect(row.x + i * (w + 8f), row.y, w, row.height); }
        void Label(string s) { UIKit.Text(Row(20f), s, 12, UIKit.Muted, true); }
        static bool Host => Net.IsAuthority;

        // ---------- tabs ----------

        static readonly string[] EncounterLabels = { "CONVOY", "FLEET", "FORT", "TREASURE", "COVE", "GHOSTS", "LEVIATHAN", "WHALE", "KRAKEN", "ESCORT", "TORTUGA" };

        void DrawTargets(Rect b, Captain me)
        {
            Begin(b);
            var run = RunDirector.Instance;
            if (run == null) { UIKit.Text(Row(), "No voyage director in this scene.", 14, UIKit.Muted); return; }
            if (Net.IsClient) { UIKit.Text(Row(), "Only the host can choose targets.", 14, UIKit.Muted); return; }

            Label("TARGET (every target this voyage is this kind until you change it)");
            for (int line = 0; line * 4 <= EncounterLabels.Length; line++)
            {
                var row = Row(36f);
                for (int i = 0; i < 4; i++)
                {
                    int e = line * 4 + i;
                    if (e > EncounterLabels.Length) break;
                    bool random = e == EncounterLabels.Length;
                    string text = random ? "RANDOM" : EncounterLabels[e];
                    int value = random ? -1 : e;
                    // The steel buttons look alike selected or not, so the chosen one is marked in the text.
                    if (UIKit.Button(Cell(row, i, 4), pickEncounter == value ? "» " + text + " «" : text, pickEncounter == value, 13)) { pickEncounter = value; run.forcedEncounter = value; Say(random ? "Targets: random" : "Targets: " + text.ToLower()); }
                }
            }

            Label("WARSHIPS' NATION");
            var r2 = Row();
            var war = Navies.Warlike;
            string navyName = run.forcedNavy < 0 ? "RANDOM" : ((Navy)run.forcedNavy).ToString().ToUpper();
            if (UIKit.Button(Cell(r2, 0, 2), navyName + "  >", run.forcedNavy >= 0, 13))
            {
                int idx = run.forcedNavy < 0 ? -1 : System.Array.IndexOf(war, (Navy)run.forcedNavy);
                idx++;
                run.forcedNavy = idx >= war.Length ? -1 : (int)war[idx];
            }
            // Difficulty: force the curve's progress G to try each phase (learn, ramp, peak, relief, plateau).
            float fg = CrewValue.ForcedG;
            string gLabel = fg < 0f ? "G: CREW" : $"G {fg:0.0}";
            if (UIKit.Button(Cell(r2, 1, 2), gLabel + "  >", fg >= 0f, 13))
            {
                float[] steps = { -1f, 1.0f, 1.4f, 2.2f, 3.0f, 3.6f, 4.5f };
                int i = 0;
                for (int k = 0; k < steps.Length; k++) if (Mathf.Approximately(steps[k], fg)) i = k;
                float next = steps[(i + 1) % steps.Length];
                run.PlaygroundSetG(next);
                var cv = CrewValue.Instance;
                Say(next < 0f ? "G follows the crew again" : $"G forced to {next:0.0}: {(cv ? cv.PhaseName : "")}, Shape {(cv ? cv.Shape : 0f):0.00}");
            }

            Label("GO");
            var r3 = Row(44f);
            run.forcedEncounter = pickEncounter;
            if (run.Phase == RunPhase.Haven)
            {
                if (UIKit.Button(r3, RunHUD.OnTitle ? "SAIL NOW" : "SET SAIL TO IT", true, 16, me != null))
                {
                    RunHUD.PassTitle();
                    SetOpen(false);
                    run.SetSail();
                    Say("Setting sail");
                }
            }
            else if (me != null && UIKit.Button(r3, "NEW TARGET 650 m AHEAD (scraps the current one)", true, 14))
            {
                run.PlaygroundRetarget(me.transform.position, me.transform.forward, 650f);
                Say("New target: " + run.EncounterName);
            }
            UIKit.Text(Row(40f), "Tip: CHEATS has god mode; WORLD has weather (try the storm and the night with the ghosts).", 11, UIKit.Muted, false, TextAnchor.UpperLeft, true);

            var nav = new Rect(body.x, body.yMax - 34, body.width, 32);
            if (UIKit.Button(nav, "LEAVE PLAYGROUND", false, 13)) { LeavePlayground(); Say("Playground off"); }
        }

        void DrawCheats(Rect b, Captain me)
        {
            Begin(b);
            Label("SURVIVAL AND DAMAGE (host / solo)");
            var row = Row();
            if (UIKit.Button(Cell(row, 0, 3), God ? "GOD MODE: ON" : "GOD MODE: OFF", God, 14, Host)) { God = !God; Say("God mode " + (God ? "on" : "off")); }
            if (UIKit.Button(Cell(row, 1, 3), OneShot ? "ONE-SHOT: ON" : "ONE-SHOT: OFF", OneShot, 14, Host)) { OneShot = !OneShot; Say("One-shot " + (OneShot ? "on" : "off")); }
            if (UIKit.Button(Cell(row, 2, 3), "FULL REPAIR", false, 14, Host)) { me.Health.Heal(me.Health.maxHealth); Say("Hull repaired"); }

            Label("UPGRADES (offline)");
            row = Row();
            if (UIKit.Button(Cell(row, 0, 1), CoopTimer ? "CO-OP UPGRADE TIMER: ON (stopwatch, cards every minute)" : "CO-OP UPGRADE TIMER: OFF (solo: cards at each level-up)", CoopTimer, 14, !Net.Online))
            { CoopTimer = !CoopTimer; Say(CoopTimer ? "Co-op upgrade timer on" : "Solo upgrades: cards at each level-up"); }

            Label("LEVELS (host / solo)");
            row = Row();
            int[] adds = { 1, 5, 10 };
            for (int i = 0; i < adds.Length; i++)
                if (UIKit.Button(Cell(row, i, 3), $"+{adds[i]} LEVEL{(adds[i] > 1 ? "S" : "")}", false, 14, Host))
                {
                    for (int k = 0; k < adds[i]; k++) me.AddXP(Mathf.Max(1f, me.XPToNext - me.XP + 0.5f), "debug");
                    Say(UpgradeDirector.Solo ? $"Now level {me.Level}" : $"Now level {me.Level}; card picks come at the next upgrade moment");
                }
            row = Row();
            if (UIKit.Button(Cell(row, 0, 2), "UPGRADE MOMENT NOW", false, 14, Host && UpgradeDirector.Instance))
            {
                var up = UpgradeDirector.Instance;
                up.firstMomentAfter = 0f;
                var f = typeof(UpgradeDirector).GetField("timer", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                if (f != null) { f.SetValue(up, up.interval - 0.1f); Say("Upgrade moment in a moment"); }
                else Say("Couldn't find the upgrade timer");
            }
            if (UIKit.Button(Cell(row, 1, 2), "+1000 XP", false, 14, Host)) { me.AddXP(1000f, "debug"); Say("+1000 XP"); }

            Label("GAME SPEED (solo; online it only changes your machine)");
            row = Row();
            float[] speeds = { 0.25f, 1f, 2f, 4f };
            for (int i = 0; i < speeds.Length; i++)
                if (UIKit.Button(Cell(row, i, 4), $"×{speeds[i]}", Mathf.Approximately(Speed, speeds[i])))
                { Speed = speeds[i]; UpgradeDirector.ApplyTimeScale(speeds[i]); Say($"Time ×{speeds[i]}"); }
        }

        void DrawWeapons(Rect b, Captain me)
        {
            Begin(b);
            // Refits here change only this machine's copy of the ship: online the crew would see a different one.
            if (Net.Online) { Label("Solo only: refits aren't sent to the crew online."); return; }
            var L = me.loadout;
            Label("FIT WEAPONS (rebuilds the ship)");
            var row = Row();
            if (UIKit.Button(Cell(row, 0, 4), L.HasSwivels ? "SWIVELS ON" : "SWIVELS", L.HasSwivels, 14)) { L.swivels = !L.swivels; Refit(me); }
            if (UIKit.Button(Cell(row, 1, 4), L.HasMortar ? "MORTAR ON" : "MORTAR", L.HasMortar, 14)) { L.mortar = !L.mortar; Refit(me); }
            if (UIKit.Button(Cell(row, 2, 4), L.HasChase ? "CHASE ON" : "CHASE", L.HasChase, 14)) { L.chase = !L.chase; Refit(me); }
            if (UIKit.Button(Cell(row, 3, 4), L.ram ? "RAM ON" : "RAM", L.ram, 14)) { L.ram = !L.ram; Refit(me); }

            Label("BARRELS");
            row = Row();
            string[] names = { "FIRE", "NAILS", "OIL", "FIRESHIP", "SMOKE" };
            for (int i = 0; i < 5; i++)
            {
                bool has = (L.barrelKinds & (1 << i)) != 0;
                if (UIKit.Button(Cell(row, i, 6), names[i] + (has ? " ON" : ""), has, 12)) { L.barrelKinds ^= 1 << i; Refit(me); }
            }
            if (UIKit.Button(Cell(row, 5, 6), $"DROP {L.barrelsPerDrop}", false, 12)) { L.barrelsPerDrop = L.barrelsPerDrop % 4 + 1; Refit(me); }

            Label("SHOT AND MORTAR");
            row = Row();
            if (UIKit.Button(Cell(row, 0, 3), L.fireShot ? "FIRE SHOT ON" : "FIRE SHOT", L.fireShot, 14)) { L.fireShot = !L.fireShot; Refit(me); }
            if (UIKit.Button(Cell(row, 1, 3), L.clusterMortar ? "SHRAPNEL ON" : "SHRAPNEL", L.clusterMortar, 14)) { L.clusterMortar = !L.clusterMortar; Refit(me); }
            if (UIKit.Button(Cell(row, 2, 3), $"+2 CANNONS ({L.CannonsPerSide})", false, 14)) { L.extraCannons += 2; Refit(me); }

            Label("HULL");
            row = Row();
            var tiers = (HullTier[])System.Enum.GetValues(typeof(HullTier));
            for (int i = 0; i < tiers.Length; i++)
                if (UIKit.Button(Cell(row, i, tiers.Length), tiers[i].ToString().ToUpper(), L.hull == tiers[i], 14))
                { L.hull = tiers[i]; me.ApplyLoadout(true, true); Say("Hull: " + tiers[i]); }

            Label("STATS");
            row = Row();
            if (UIKit.Button(Cell(row, 0, 3), $"DAMAGE ×2 ({L.damageMul:0.##})", false, 14)) { L.damageMul *= 2f; Refit(me); }
            if (UIKit.Button(Cell(row, 1, 3), $"RELOAD ×0.5 ({L.reloadMul:0.##})", false, 14)) { L.reloadMul *= 0.5f; Refit(me); }
            if (UIKit.Button(Cell(row, 2, 3), $"SPEED ×1.5 ({L.speedMul:0.##})", false, 14)) { L.speedMul *= 1.5f; Refit(me); }
        }

        void Refit(Captain me) { me.ApplyLoadout(true, false); Say("Refitted"); }

        void DrawCards(Rect b, Captain me)
        {
            Begin(b);
            if (Net.Online) { Label("Solo only: cards from here aren't sent to the crew online."); return; }
            var all = UpgradeCards.All;
            const int per = 10;
            int pages = Mathf.Max(1, (all.Count + per - 1) / per);
            page = Mathf.Clamp(page, 0, pages - 1);
            UIKit.Text(Row(20f), $"Click a card to apply it now ({all.Count} cards). Page {page + 1} / {pages}", 12, UIKit.Muted, true);
            for (int i = page * per; i < Mathf.Min(all.Count, (page + 1) * per); i++)
            {
                var c = all[i];
                var row = Row(34f);
                if (UIKit.Button(new Rect(row.x, row.y, 170, row.height), c.title, false, 13))
                {
                    UpgradeCards.Apply(me, c);
                    Say("Applied " + c.title);
                }
                UIKit.Text(new Rect(row.x + 180, row.y, row.width - 180, row.height), $"L{c.minLevel}  {c.description}", 11, UIKit.Cream, false, TextAnchor.MiddleLeft, true);
            }
            var nav = new Rect(body.x, body.yMax - 34, body.width, 32);
            if (UIKit.Button(Cell(nav, 0, 2), "< PREV", false, 14, page > 0)) page--;
            if (UIKit.Button(Cell(nav, 1, 2), "NEXT >", false, 14, page < pages - 1)) page++;
        }

        void DrawTrinkets(Rect b)
        {
            Begin(b);
            var all = Trinkets.Catalog;
            const int per = 10;
            int pages = Mathf.Max(1, (all.Count + per - 1) / per);
            page = Mathf.Clamp(page, 0, pages - 1);
            UIKit.Text(Row(20f), $"Add a trinket to your collection (saved). Wear it in the haven. Page {page + 1} / {pages}", 12, UIKit.Muted, true);
            for (int i = page * per; i < Mathf.Min(all.Count, (page + 1) * per); i++)
            {
                var t = all[i];
                var row = Row(34f);
                if (UIKit.Button(new Rect(row.x, row.y, 170, row.height), t.title, false, 13))
                {
                    Trinkets.Add(t.id);
                    Say($"Added {t.title} (you own {Count(t.id)})");
                }
                UIKit.Text(new Rect(row.x + 180, row.y, 70, row.height), Trinkets.TierName(t.tier), 11, Trinkets.TierColor(t.tier), true);
                UIKit.Text(new Rect(row.x + 252, row.y, row.width - 252, row.height), t.description, 11, UIKit.Cream, false, TextAnchor.MiddleLeft, true);
            }
            var nav = new Rect(body.x, body.yMax - 34, body.width, 32);
            if (UIKit.Button(Cell(nav, 0, 4), "< PREV", false, 14, page > 0)) page--;
            if (UIKit.Button(Cell(nav, 1, 4), "ONE OF EACH", false, 14)) { foreach (var t in all) Trinkets.Add(t.id); Say("Added one of every trinket"); }
            if (UIKit.Button(Cell(nav, 2, 4), "+25 GOODS", false, 14)) { Hold.Grant(25); Say("Added 25 of every trade good"); }
            if (UIKit.Button(Cell(nav, 3, 4), "NEXT >", false, 14, page < pages - 1)) page++;
        }

        static int Count(string id) { int n = 0; foreach (var o in Trinkets.Owned) if (o == id) n++; return n; }

        void DrawWorld(Rect b, Captain me)
        {
            Begin(b);
            var ship = me.transform;
            Vector3 ahead = ship.position + ship.forward * 160f;
            ahead.y = 0f;

            Label("WEATHER (host / solo)");
            var row = Row();
            var kinds = (Weather[])System.Enum.GetValues(typeof(Weather));
            var wd = WeatherDirector.Instance;
            for (int i = 0; i < kinds.Length; i++)
                if (UIKit.Button(Cell(row, i, kinds.Length), kinds[i].ToString().ToUpper(), wd && wd.Current == kinds[i], 12, Host && wd))
                { wd.randomWeather = false; wd.SetWeather(kinds[i]); Say($"Weather: {kinds[i]} (random weather off)"); }

            Label("HAZARDS AHEAD (host / solo)");
            row = Row();
            if (UIKit.Button(Cell(row, 0, 3), "TORNADO", false, 14, Host)) { Tornado.Spawn(ahead, -ship.forward, 60f); Say("Tornado 160 m ahead"); }
            if (UIKit.Button(Cell(row, 1, 3), "WHIRLPOOL", false, 14, Host)) { Vector3 wp = ship.position + ship.forward * 100f; wp.y = 0f; Whirlpool.Spawn(wp, 70f, 12f, 60f); Say("Whirlpool 100 m ahead: you're in its reach"); }
            if (UIKit.Button(Cell(row, 2, 3), "ROGUE WAVE", false, 14, Host))
            { RogueWave.Spawn(ship.position + ship.forward * 300f, -ship.forward, 9f, 30f); Say("Rogue wave incoming"); }

            Label("TEST HERE");
            row = Row();
            if (UIKit.Button(Cell(row, 0, 3), "DROP FROM SKY", false, 13)) { DramaticEntry.Begin(me, true); Say("Dropping from 500 m"); }
            if (UIKit.Button(Cell(row, 1, 3), "RISE FROM DEEP", false, 13)) { DramaticEntry.Begin(me, false); Say("Rising from 500 m down"); }
            if (UIKit.Button(Cell(row, 2, 3), "TORNADO ON ME", false, 13, Host))
            { Tornado.Spawn(ship.position + ship.right * 30f, ship.forward, 45f); Say("Tornado 30 m to starboard"); }

            Label("ENEMIES (host / solo)");
            row = Row();
            if (UIKit.Button(Cell(row, 0, 3), spawnNavy.ToString().ToUpper() + "  >", false, 13))
            {
                var navies = (Navy[])System.Enum.GetValues(typeof(Navy));
                spawnNavy = navies[((int)spawnNavy + 1) % navies.Length];
            }
            if (UIKit.Button(Cell(row, 1, 3), spawnSize.ToString().ToUpper() + "  >", false, 13))
                spawnSize = (ShipSize)(((int)spawnSize + 1) % 4);
            if (UIKit.Button(Cell(row, 2, 3), "SPAWN AHEAD", true, 13, Host))
            {
                Vector3 p = ship.position + ship.forward * 220f; p.y = 0f;
                NetWorld.Enemy(p, Quaternion.LookRotation(-ship.forward), spawnNavy, spawnSize);
                Say($"Spawned a {spawnSize} {spawnNavy} ship");
            }
            row = Row();
            if (UIKit.Button(Cell(row, 0, 2), "SINK ALL WITHIN 600 m", false, 13, Host))
            {
                var hits = new List<Health>();
                foreach (var h in Health.All)
                    if (h && h.team != 0 && !h.IsDead && (h.transform.position - ship.position).sqrMagnitude < 600f * 600f) hits.Add(h);
                foreach (var h in hits) h.TakeDamage(h.Current + h.maxHealth, h.transform.position, me.Health);
                Say($"Sank {hits.Count}");
            }
            if (UIKit.Button(Cell(row, 1, 2), "CLEAR ALL HAZARDS", false, 13, Host))
            {
                int n = 0;
                foreach (var t in new List<Tornado>(Tornado.all)) if (t) { Destroy(t.gameObject); n++; }
                foreach (var w in new List<Whirlpool>(Whirlpool.all)) if (w) { Destroy(w.gameObject); n++; }
                Say($"Removed {n} hazards (on this machine)");
            }

            Label("TELEPORT");
            row = Row();
            var run = RunDirector.Instance;
            if (UIKit.Button(Cell(row, 0, 2), "TO TARGET", false, 13, run && run.Phase != RunPhase.Haven))
                Teleport(me, run.TargetPoint - (run.TargetPoint - ship.position).normalized * 450f, run.TargetPoint);
            if (UIKit.Button(Cell(row, 1, 2), "TO HAVEN", false, 13, run && run.HavenOpen))
                Teleport(me, run.HavenPoint - (run.HavenPoint - ship.position).normalized * 150f, run.HavenPoint);
        }

        void Teleport(Captain me, Vector3 to, Vector3 face)
        {
            to.y = 0f;
            var rb = me.GetComponent<Rigidbody>();
            var rot = Quaternion.LookRotation(Ballistics.Flat(face - to).normalized);
            if (rb) { rb.position = to; rb.rotation = rot; rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero; }
            me.transform.SetPositionAndRotation(to, rot);
            Say("Teleported");
        }
    }
}
