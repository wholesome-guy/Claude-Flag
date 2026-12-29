using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Naval
{
    /// <summary>
    /// Development tool: an autopilot that plays whole runs like a reasonable player and keeps
    /// the books (time sailing, fighting, at low health, XP sources, levels, card offers and picks,
    /// trims...). Start it from code in play mode with <see cref="Begin"/>; it writes one JSON file per
    /// run to Logs/Playtest. It plays at a sped-up time scale and restarts the scene between runs.
    /// </summary>
    public class PlaytestBot : MonoBehaviour
    {
        // ---------- what gets recorded ----------

        [Serializable] public class CardPick
        {
            public float t; public int level; public string offer; public string pick; public string why;
            public float hp; public bool deadOffer; public float thinkReal;
            public bool blessed; public string blessing; public bool tookBlessing;
        }
        [Serializable] public class XpLine { public string reason; public float xp; public int count; }
        [Serializable] public class Sample { public float t; public float hp; public int enemiesNear; public int level; public int cargo; public string weather; }
        [Serializable] public class MissionLine { public int mission; public string type; public float start; public float reached; public float beaten; }

        [Serializable] public class RunStats
        {
            public int run; public string policy; public string outcome; public float duration;
            public int missionsBeaten; public int finalLevel; public int shipsSunk; public int deaths;
            public int cargoPeak; public int cargoDelivered; public int trinketsEarned; public int trinketsBroken;
            public float sailing, combat, quiet, lowHp, critHp, longestQuiet, longestCombat, firstCombatAt = -1f, firstLevelAt = -1f;
            public int combatStretches;
            public float dmgDealt, dmgTaken, xpCombat, xpSkill;
            public int trimsPerfect, trimsGood, trimsLuffed, gustsIgnored;
            public int upgradeMoments, emptyMoments, levelsBanked; public float levelWait, choosingReal;
            public int rogueWaves, whirlpools;
            public int stuckEvents; public float stuckTime, agroundTime;
            public List<float> levelTimes = new();
            public List<MissionLine> missions = new();
            public List<CardPick> cards = new();
            public List<XpLine> xp = new();
            public List<Sample> samples = new();
            public List<string> weather = new();
            public List<string> events = new();
            public List<string> damageBy = new();    // "source: total (hits, biggest)", largest first
            public List<string> lastHits = new();    // the final hits before the run ended
        }

        public static PlaytestBot Instance { get; private set; }
        public static readonly List<RunStats> Finished = new();

        public float speed = 2.5f;
        public int runsWanted = 4;
        public bool Done { get; private set; }
        public string LogDir { get; private set; }

        RunStats cur;
        int runIndex;
        float runStartGame, endedReal = -1f, nextSample, quietStart = -1f, combatStart = -1f, lastDamageAt = -99f;
        float thinkUntil = -1f, choiceSeenReal = -1f, trimAt = -1f, setSailAt = -1f;
        bool wasPeak, wasChoosing, combatNow, finalized;
        Captain cap; RunDirector run; SailingSkill skill; ShipWeapons guns; ShipController ship;
        readonly HashSet<Health> sunk = new();
        readonly Dictionary<string, XpLine> xpLines = new();
        readonly List<float> pendingSince = new();
        Weather lastWeather = (Weather)(-1);
        int lastMission = -1, lastPerfect, lastRogues, lastWhirls;
        float inArcLeft, inArcRight, inArcChase;
        LootCrate[] crates = Array.Empty<LootCrate>();
        float slowFor, unstickUntil; Vector3 unstickDir, lastStuckAt = new(1e9f, 0f, 0f); int stuckStreak;
        float nextCrateScan;
        readonly Dictionary<string, Vector3> dmgBy = new();   // x total, y hits, z biggest
        readonly Queue<string> recentHits = new();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Instance = null; Finished.Clear(); }

        // ---------- safeguards ----------
        // The bot stops itself, restores the player's trinkets and leaves Play mode when any of these trips.
        public float maxRealMinutes = 20f;      // hard wall-clock limit for the whole session
        public float maxRunGameMinutes = 25f;   // a single voyage that drags on this long is abandoned
        public int maxExceptions = 3;
        const string TrinketKey = "PirateRun.Trinkets", GoodsKey = "PirateRun.Goods";
        string goodsBackup;
        string trinketBackup, logPath, stopReason;
        float startReal, nextHeartbeat;
        int exceptions;
        bool stopping;
        UnityEngine.Events.UnityAction<Scene, LoadSceneMode> onLoaded;

        /// <summary>When set (> 0), every run raids this many targets and then escapes (balance-pass sets of 3/10/15/20).</summary>
        public int targetsWanted = -1;

        public static PlaytestBot Begin(int runs, float speed, float maxRealMinutes = 20f, int targetsWanted = -1)
        {
            // At once, not at end of frame: the old bot must put the real save back before the new one backs it up.
            if (Instance) DestroyImmediate(Instance.gameObject);
            var go = new GameObject("Playtest Bot");
            DontDestroyOnLoad(go);
            var bot = go.AddComponent<PlaytestBot>();
            bot.runsWanted = runs;
            bot.speed = Mathf.Clamp(speed, 1f, 3f);
            bot.maxRealMinutes = Mathf.Clamp(maxRealMinutes, 1f, 30f);
            bot.targetsWanted = targetsWanted;
            // A long voyage is allowed about 4 game minutes per target before it's abandoned.
            if (targetsWanted > 0) bot.maxRunGameMinutes = Mathf.Max(25f, targetsWanted * 4f);
            Finished.Clear();
            bot.Log($"begin: {runs} runs at {bot.speed}x, hard limit {bot.maxRealMinutes} real minutes");
            return bot;
        }

        void Awake()
        {
            Instance = this;
            LogDir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Logs", "Playtest"));
            Directory.CreateDirectory(LogDir);
            logPath = Path.Combine(LogDir, "bot.log");
            File.WriteAllText(logPath, "");
            startReal = Time.realtimeSinceStartup;
            trinketBackup = PlayerPrefs.GetString(TrinketKey, null);
            goodsBackup = PlayerPrefs.GetString(GoodsKey, null);   // escaped runs add goods to the hold
            File.WriteAllText(Path.Combine(LogDir, "trinkets_backup.json"), trinketBackup ?? "");
            Health.AnyDamaged += OnDamaged;
            Captain.AnyXP += OnXP;
            onLoaded = (_, _) => { cap = null; run = null; };
            SceneManager.sceneLoaded += onLoaded;
            Application.logMessageReceived += OnUnityLog;
        }

        void OnDestroy()
        {
            Health.AnyDamaged -= OnDamaged;
            Captain.AnyXP -= OnXP;
            SceneManager.sceneLoaded -= onLoaded;
            Application.logMessageReceived -= OnUnityLog;
            Time.timeScale = 1f;
            Time.fixedDeltaTime = 0.02f;
            RestoreTrinkets();
            if (Instance == this) Instance = null;
        }

        void OnApplicationQuit() => RestoreTrinkets();

        void RestoreTrinkets()
        {
            if (trinketBackup == null) PlayerPrefs.DeleteKey(TrinketKey);
            else PlayerPrefs.SetString(TrinketKey, trinketBackup);
            if (goodsBackup == null) PlayerPrefs.DeleteKey(GoodsKey);
            else PlayerPrefs.SetString(GoodsKey, goodsBackup);
            PlayerPrefs.Save();
            // Drop the in-memory copies too, or the next Save() writes the bot's state back over the real one.
            Trinkets.ResetCache();
            Hold.ResetCache();
        }

        void Log(string line)
        {
            try { File.AppendAllText(logPath, $"[{Time.realtimeSinceStartup - startReal,7:F1}s real] {line}\n"); } catch { }
        }

        void OnUnityLog(string msg, string stack, LogType type)
        {
            if (type != LogType.Exception && type != LogType.Error) return;
            Log($"UNITY {type}: {msg}");
            if (type == LogType.Exception && ++exceptions >= maxExceptions) Stop($"{exceptions} exceptions");
        }

        /// <summary>Stop everything: write what we have, put the trinkets back and leave Play mode.</summary>
        public void Stop(string reason)
        {
            if (stopping) return;
            stopping = true; Done = true; stopReason = reason;
            if (cur != null && !finalized && run != null && cap != null) { cur.outcome = "stopped: " + reason; Finish(); }
            Time.timeScale = 1f; Time.fixedDeltaTime = 0.02f;
            RestoreTrinkets();
            Log($"STOP: {reason}. Runs finished: {Finished.Count}. Trinkets restored.");
            File.WriteAllText(Path.Combine(LogDir, "DONE.txt"), $"{reason}\nruns={Finished.Count}\n");
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#endif
        }

        string Policy => targetsWanted > 0 ? $"raid {targetsWanted} targets, then escape"
            : (runIndex % 2 == 0) ? "cautious: escape when the haven opens" : "greedy: raid 2 more targets before escaping";
        int EscapeAfter => targetsWanted > 0 ? targetsWanted : (runIndex % 2 == 0) ? 3 : 5;
        float Now => Time.time - runStartGame;

        // ---------- events ----------

        void OnDamaged(Health target, float amount, Vector3 point, Health source)
        {
            if (cur == null || cap == null || finalized) return;
            if (target == cap.Health)
            {
                cur.dmgTaken += amount; lastDamageAt = Time.time;
                string who = source == null ? (ship && ship.Aground ? "world (aground/rock)" : $"world ({(WeatherDirector.Instance ? WeatherDirector.Instance.Current.ToString() : "?")})")
                    : source.name.Replace("(Clone)", "").Trim();
                if (Burning.Ticking) who += " [fire]";
                else if (Health.SplashHit) who += " [splash]";
                else if (Health.TelegraphedHit) who += " [telegraphed]";
                dmgBy.TryGetValue(who, out var v);
                dmgBy[who] = new Vector3(v.x + amount, v.y + 1, Mathf.Max(v.z, amount));
                recentHits.Enqueue($"{Now:F1}s {who} {amount:F0} (hp {target.Current:F0}/{target.maxHealth:F0})");
                while (recentHits.Count > 20) recentHits.Dequeue();
            }
            else if (source == cap.Health)
            {
                cur.dmgDealt += amount; lastDamageAt = Time.time;
                sunk.Add(target);
            }
        }

        void OnXP(Captain c, float amount, string reason, bool isSkill)
        {
            if (cur == null || c != cap || finalized) return;
            if (isSkill) cur.xpSkill += amount; else cur.xpCombat += amount;
            if (reason.StartsWith("Sank")) cur.shipsSunk++;
            string key = reason;
            int digit = key.IndexOfAny("0123456789".ToCharArray());
            if (digit > 0) key = key.Substring(0, digit).Trim();
            if (!xpLines.TryGetValue(key, out var line)) { line = new XpLine { reason = key }; xpLines[key] = line; cur.xp.Add(line); }
            line.xp += amount; line.count++;
        }

        // ---------- loop ----------

        void Update()
        {
            if (Done) return;
            float realMin = (Time.realtimeSinceStartup - startReal) / 60f;
            if (realMin >= maxRealMinutes) { Stop($"hard time limit {maxRealMinutes} min"); return; }
            if (Time.realtimeSinceStartup >= nextHeartbeat)
            {
                nextHeartbeat = Time.realtimeSinceStartup + 30f;
                Log(cap != null && run != null && cur != null
                    ? $"run {runIndex} {run.Phase} t={Now:F0}s hp={cap.Health.Normalized:P0} lvl={cap.Level} missions={run.MissionsCompleted} enemies<300m={EnemiesWithin(300f)} sunk={run.ShipsSunk} G={(CrewValue.Instance ? CrewValue.Instance.G : 1f):F2}"
                    : "waiting for the scene");
            }
            try { Tick(); }
            catch (Exception e)
            {
                Log($"bot exception: {e.GetType().Name}: {e.Message}");
                if (++exceptions >= maxExceptions) Stop($"{exceptions} exceptions");
            }
        }

        void Tick()
        {
            if (cap == null || run == null)
            {
                cap = Captain.Local; run = RunDirector.Instance;
                if (cap == null || run == null) return;
                skill = cap.GetComponent<SailingSkill>(); guns = cap.Weapons; ship = cap.Ship;
                var input = cap.GetComponent<PlayerShipInput>();
                if (input) input.enabled = false;
                setSailAt = Time.unscaledTime + 1.5f;
            }

            if (run.Phase == RunPhase.Haven)
            {
                if (setSailAt > 0f && Time.unscaledTime >= setSailAt) { setSailAt = -1f; StartRun(); }
                return;
            }
            if (run.Phase == RunPhase.Won || run.Phase == RunPhase.Lost)
            {
                if (!finalized) Finish();
                if (Time.unscaledTime - endedReal > 3f)
                {
                    if (runIndex >= runsWanted) { Stop("all runs done"); return; }
                    Log("restarting the scene for the next voyage");
                    run.Restart();
                }
                return;
            }

            var up = UpgradeDirector.Instance;
            bool choosing = up && up.Choosing && up.Chooser == cap;
            if (Now > maxRunGameMinutes * 60f && !finalized)
            {
                Log($"run {runIndex} passed {maxRunGameMinutes} game minutes: abandoning it");
                cur.outcome = "abandoned (too long)";
                Finish();
                if (runIndex >= runsWanted) Stop("all runs done"); else run.Restart();
                return;
            }
            if (choosing) { Choose(up); return; }
            if (wasChoosing) { wasChoosing = false; }
            Time.timeScale = speed;
            Time.fixedDeltaTime = 0.02f;

            Record();
            Drive();
        }

        /// <summary>(Re)hook the game's events. Unity can reset static events while entering Play mode,
        /// so this runs at the start of every voyage, not just once.</summary>
        void Hook()
        {
            Instance = this;
            Health.AnyDamaged -= OnDamaged; Health.AnyDamaged += OnDamaged;
            Captain.AnyXP -= OnXP; Captain.AnyXP += OnXP;
            SceneManager.sceneLoaded -= onLoaded; SceneManager.sceneLoaded += onLoaded;
            Application.logMessageReceived -= OnUnityLog; Application.logMessageReceived += OnUnityLog;
        }

        void StartRun()
        {
            Hook();
            runIndex++;
            cur = new RunStats { run = runIndex, policy = Policy };
            sunk.Clear(); xpLines.Clear(); pendingSince.Clear(); dmgBy.Clear(); recentHits.Clear();
            finalized = false; quietStart = combatStart = -1f; lastDamageAt = -99f; lastMission = -1;
            lastWeather = (Weather)(-1); lastPerfect = 0;
            lastRogues = RogueWave.All.Count; lastWhirls = 0;
            run.SetSail();
            runStartGame = Time.time;
            Log($"run {runIndex} set sail ({Policy})");
            nextSample = 0f;
        }

        void Finish()
        {
            finalized = true;
            endedReal = Time.unscaledTime;
            Time.timeScale = 1f;
            if (string.IsNullOrEmpty(cur.outcome)) cur.outcome = run.Phase == RunPhase.Won ? "escaped" : "sunk";
            cur.duration = run.Elapsed;
            cur.missionsBeaten = run.MissionsCompleted;
            cur.finalLevel = cap.Level;
            cur.cargoDelivered = run.CargoDelivered;
            cur.trinketsEarned = run.TrinketsEarned;
            cur.trinketsBroken = run.TrinketsBroken.Count;
            cur.levelsBanked = cap.PendingLevels;
            CloseStretches();
            var byDmg = new List<KeyValuePair<string, Vector3>>(dmgBy);
            byDmg.Sort((a, b) => b.Value.x.CompareTo(a.Value.x));
            foreach (var kv in byDmg) cur.damageBy.Add($"{kv.Key}: {kv.Value.x:F0} ({kv.Value.y:F0} hits, biggest {kv.Value.z:F0})");
            cur.lastHits.AddRange(recentHits);
            Finished.Add(cur);
            File.WriteAllText(Path.Combine(LogDir, $"run_{runIndex}.json"), JsonUtility.ToJson(cur, true));
            Log($"run {runIndex} {cur.outcome} after {cur.duration:F0}s: {cur.missionsBeaten} targets, level {cur.finalLevel}, {cur.shipsSunk} sunk, combat {cur.combat:F0}s, low hp {cur.lowHp:F0}s");
        }

        void CloseStretches()
        {
            if (quietStart >= 0f) { cur.longestQuiet = Mathf.Max(cur.longestQuiet, Now - quietStart); quietStart = -1f; }
            if (combatStart >= 0f) { cur.longestCombat = Mathf.Max(cur.longestCombat, Now - combatStart); combatStart = -1f; }
        }

        // ---------- bookkeeping ----------

        Health NearestEnemy(out float dist)
        {
            Health best = null; dist = float.MaxValue;
            Vector3 p = cap.transform.position;
            foreach (var h in Health.All)
            {
                if (h == null || h.IsDead || h.team == cap.Health.team) continue;
                float d = Flat(h.transform.position - p).magnitude;
                if (d < dist) { dist = d; best = h; }
            }
            return best;
        }

        int EnemiesWithin(float r)
        {
            int n = 0; Vector3 p = cap.transform.position;
            foreach (var h in Health.All)
                if (h != null && !h.IsDead && h.team != cap.Health.team && Flat(h.transform.position - p).magnitude < r) n++;
            return n;
        }

        void Record()
        {
            float dt = Time.deltaTime;
            if (cap.IsSunk) return;
            NearestEnemy(out float d);
            bool fighting = d < 250f || Time.time - lastDamageAt < 4f;
            bool quiet = d > 400f && Time.time - lastDamageAt > 8f;
            if (fighting) cur.combat += dt; else cur.sailing += dt;
            if (fighting && !combatNow) { cur.combatStretches++; combatStart = Now; if (cur.firstCombatAt < 0f) cur.firstCombatAt = Now; }
            if (!fighting && combatNow && combatStart >= 0f) { cur.longestCombat = Mathf.Max(cur.longestCombat, Now - combatStart); combatStart = -1f; }
            combatNow = fighting;
            if (quiet) { cur.quiet += dt; if (quietStart < 0f) quietStart = Now; }
            else if (quietStart >= 0f) { cur.longestQuiet = Mathf.Max(cur.longestQuiet, Now - quietStart); quietStart = -1f; }

            float hp = cap.Health.Normalized;
            if (hp < 0.35f) cur.lowHp += dt;
            if (hp < 0.15f) cur.critHp += dt;
            cur.cargoPeak = Mathf.Max(cur.cargoPeak, cap.Cargo);

            // Levels waiting for an upgrade moment.
            while (pendingSince.Count < cap.PendingLevels) { pendingSince.Add(Now); cur.levelTimes.Add(Now); if (cur.firstLevelAt < 0f) cur.firstLevelAt = Now; }
            while (pendingSince.Count > cap.PendingLevels) { cur.levelWait += Now - pendingSince[0]; pendingSince.RemoveAt(0); }

            if (skill)
            {
                if (skill.LastTrimTime > Time.time - dt - 0.001f && skill.LastTrimTime <= Time.time)
                {
                    if (skill.LastTrimResult == "PERFECT") cur.trimsPerfect++;
                    else if (skill.LastTrimResult == "GOOD") cur.trimsGood++;
                    else cur.trimsLuffed++;
                }
            }

            var wd = WeatherDirector.Instance;
            if (wd && wd.Current != lastWeather) { lastWeather = wd.Current; cur.weather.Add($"{Now:F0}s {wd.Current}"); }
            if (RogueWave.All.Count > lastRogues) cur.rogueWaves += RogueWave.All.Count - lastRogues;
            lastRogues = RogueWave.All.Count;

            if (run.Mission != lastMission)
            {
                lastMission = run.Mission;
                cur.missions.Add(new MissionLine { mission = run.Mission, type = run.EncounterType.ToString(), start = Now, reached = -1f, beaten = -1f });
            }
            if (cur.missions.Count > 0)
            {
                var m = cur.missions[^1];
                if (m.reached < 0f && run.Phase == RunPhase.Raid) m.reached = Now;
                if (m.beaten < 0f && run.BetweenMissions) { m.beaten = Now; cur.events.Add($"{Now:F0}s beat mission {m.mission} ({m.type})"); }
            }

            if (Now >= nextSample)
            {
                nextSample = Now + 5f;
                cur.samples.Add(new Sample { t = Now, hp = hp, enemiesNear = EnemiesWithin(300f), level = cap.Level, cargo = cap.Cargo, weather = wd ? wd.Current.ToString() : "" });
            }
        }

        // ---------- cards ----------

        void Choose(UpgradeDirector up)
        {
            if (!wasChoosing)
            {
                wasChoosing = true;
                cur.upgradeMoments++;
                choiceSeenReal = Time.unscaledTime;
                // People read three cards and think: 2–5 seconds of real time.
                thinkUntil = Time.unscaledTime + UnityEngine.Random.Range(2f, 5f);
            }
            if (Time.unscaledTime < thinkUntil || !up.CanPick) return;   // the cards are still being revealed

            int best = 0; float bestScore = float.MinValue; string why = "";
            var names = new List<string>();
            float hp = cap.Health.Normalized;
            for (int i = 0; i < up.Offer.Count; i++)
            {
                var c = up.Offer[i];
                float s = Score(c, hp, out string w);
                if (i == up.BlessedIndex) { s += 1.5f; w += " (blessed)"; }   // the glow draws the eye
                if (i < up.OfferRarity.Count && up.OfferRarity[i] > 0) { s += up.OfferRarity[i]; w += $" ({UpgradeCards.RarityName[up.OfferRarity[i]].ToLower()})"; }
                names.Add($"{c.title} ({s:F0})");
                if (s > bestScore) { bestScore = s; best = i; why = w; }
            }
            float think = Time.unscaledTime - choiceSeenReal;
            cur.choosingReal += think;
            cur.cards.Add(new CardPick
            {
                t = Now, level = cap.Level, offer = string.Join(" | ", names), pick = up.Offer[best].title, why = why,
                hp = hp, deadOffer = bestScore <= 3f, thinkReal = think,
                blessed = up.BlessedIndex >= 0, blessing = up.Blessing, tookBlessing = best == up.BlessedIndex,
            });
            if (up.BlessedIndex >= 0) Log($"blessing: {up.Offer[up.BlessedIndex].title} ({up.Blessing}), took it: {best == up.BlessedIndex}");
            up.Pick(best);
            thinkUntil = Time.unscaledTime + UnityEngine.Random.Range(1.5f, 3f);   // next card if more levels are banked
            choiceSeenReal = Time.unscaledTime;
        }

        /// <summary>How much a sensible player wants this card right now (0..10), and why.</summary>
        float Score(UpgradeCard c, float hp, out string why)
        {
            var L = cap.loadout;
            bool autos = L.autoBroadside || L.autoChase || L.autoSwivel || L.autoMortar;
            float cargoFull = cap.Capacity > 0 ? cap.Cargo / (float)cap.Capacity : 0f;
            why = "solid";
            switch (c.id)
            {
                case "autobroadside": why = "frees me to steer and trim"; return 9f;
                case "automortar": why = "big area damage, no aiming"; return 7.5f;
                case "autochase": why = "free damage while chasing"; return 6.5f;
                case "autoswivel": why = "free close-range damage"; return 6f;
                case "hull": why = "more guns, hull and hold"; return cap.Level >= 3 ? 7.5f : 5f;
                case "heavy": why = "flat damage"; return 6f;
                case "reload": why = "more volleys"; return 6f;
                case "guns": why = "more cannons per volley"; return 6f;
                case "planks": why = hp < 0.5f ? "hull is low: repair now" : "tankier"; return hp < 0.5f ? 9.5f : 5f;
                case "carpenter": why = "sustain between fights"; return hp < 0.6f ? 6.5f : 4.5f;
                case "fire": why = "damage over time"; return 5f;
                case "spotter": why = "focus fire for gun crews"; return autos ? 3.5f : 0f;
                case "longglass": why = "only range for marking"; return 1f;
                case "hold": why = cargoFull > 0.75f ? "hold is nearly full" : "cargo space"; return cargoFull > 0.75f ? 6f : 2.5f;
                case "hooks": why = "loot pickup"; return 2f;
                case "winds": why = "speed"; return 3.5f;
                case "rudder": why = "turning"; return 2.5f;
                case "sailmaster": why = "trim boosts"; return 3f;
                case "ram": why = "a second way to hit"; return 3f;
                case "ramplus": why = "ram damage"; return 3.5f;
                case "swivel": why = "manual swivels (needs F + aim)"; return 2.5f;
                case "chase": why = "manual chasers (needs aim)"; return 3f;
                case "mortar": why = "manual mortar (needs Q + aim)"; return 3f;
                case "mortarrange": why = "mortar range"; return 2.5f;
                case "ironbands": why = hp < 0.5f ? "hull is low: armour" : "armour"; return hp < 0.5f ? 7.5f : 5.5f;
                case "plunderer": why = "sustain from kills"; return 6f;
                case "copper": why = "rocks and close shaves"; return 3.5f;
                case "runningwind": why = cap.Chased ? "being chased" : "outrun pursuers"; return cap.Chased ? 7f : 4f;
                case "laststand": why = "comeback when low"; return 5f;
                case "salvager": why = "loot heals"; return 4.5f;
                case "luckycoin": why = "more blessings"; return 3.5f;
            }
            return 3f;
        }

        // ---------- driving ----------

        static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }

        void Drive()
        {
            if (cap.IsSunk || !ship.controlsEnabled) return;
            Vector3 p = cap.transform.position;
            Vector3 fwd = Flat(cap.transform.forward).normalized;
            ship.sailLevel = ship.MaxSailLevel;

            var enemy = NearestEnemy(out float d);
            Vector3 goal;
            bool escaping = run.HavenOpen && run.MissionsCompleted >= EscapeAfter;
            if (escaping && run.HavenLocked && run.NearestPursuer) { enemy = run.NearestPursuer.GetComponent<Health>(); d = Flat(enemy.transform.position - p).magnitude; }

            Vector3 desired;
            // Like a player with a goal: at the target (or when the haven is locked) fight; on the way,
            // keep sailing and only turn on ships that come close. Guns still fire at anything in arc.
            bool atTarget = run.Phase == RunPhase.Raid && !run.BetweenMissions && !escaping;
            float engageAt = atTarget || (escaping && run.HavenLocked) ? 260f : 130f;
            var loosePrize = TowedPrize.Active;
            if (run.EncounterType == Encounter.Escort && loosePrize != null && !loosePrize.Hooked && !escaping && run.Phase == RunPhase.Raid) engageAt = 90f;
            // Like a player with a job: at the target, go after the ships that count (fleeing merchants
            // included) and only turn on passers-by that come really close.
            if (atTarget && enemy && !TargetShip.Is(enemy))
            {
                Health tgt = null; float td = float.MaxValue;
                foreach (var t in TargetShip.All)
                {
                    if (t == null || t.IsDead) continue;
                    float dd = Flat(t.transform.position - p).magnitude;
                    if (dd < td) { td = dd; tgt = t; }
                }
                if (tgt && d > 90f)
                {
                    if (td < engageAt) { enemy = tgt; d = td; }
                    else { desired = Flat(tgt.transform.position - p).normalized; goto steer; }
                }
            }
            if (enemy && d < engageAt)
                desired = CombatHeading(enemy, d, fwd);
            else
            {
                goal = escaping ? run.HavenPoint : run.TargetPoint;
                // At the target, follow the objective marker (Tortuga swims, the treasure galleon runs, an
                // escort's rendezvous moves the goal). A loose prize: sail for its bow to throw the chain.
                if (!escaping && run.Phase == RunPhase.Raid && run.HasObjectivePoint) goal = run.ObjectivePoint;
                var prize = TowedPrize.Active;
                bool needHook = !escaping && run.EncounterType == Encounter.Escort && prize != null && !prize.Hooked
                    && Flat(prize.transform.position - p).magnitude < 600f;
                if (needHook)
                {
                    var pb = prize.GetComponent<ShipBuilder>();
                    goal = prize.transform.position + Flat(prize.transform.forward).normalized * ((pb ? pb.length * 0.5f : 20f) + 6f);
                }
                if (needHook) { desired = Flat(goal - p).normalized; goto steer; }
                if (Time.time >= nextCrateScan) { nextCrateScan = Time.time + 1f; crates = FindObjectsByType<LootCrate>(FindObjectsInactive.Exclude); }
                if (cap.Cargo < cap.Capacity)
                {
                    float bestD = 160f;
                    foreach (var c in crates)
                    {
                        if (c == null) continue;
                        float cd = Flat(c.transform.position - p).magnitude;
                        if (cd < bestD) { bestD = cd; goal = c.transform.position; }
                    }
                }
                desired = Flat(goal - p).normalized;
            }
            // Low on hull with enemies close: pull away to let the carpenter work, like a player would.
            if (cap.Health.Current < cap.Health.maxHealth * 0.3f && enemy && d < 200f && !(escaping && run.HavenLocked))
                desired = Flat(p - enemy.transform.position).normalized;
            steer:
            desired = Avoid(p, desired);

            // Stuck (barely moving at full sail): note it, then steer away from the nearest obstacle for a while.
            float speedNow = ship.ForwardSpeed;
            if (ship.Aground) cur.agroundTime += Time.deltaTime;
            if (Time.time < unstickUntil) desired = unstickDir;
            else if (speedNow < 1.5f)
            {
                slowFor += Time.deltaTime;
                cur.stuckTime += Time.deltaTime;
                if (slowFor > 2.5f)
                {
                    cur.stuckEvents++;
                    cur.events.Add($"{Now:F0}s stuck at {p.x:F0},{p.z:F0}");
                    Obstacle near = null; float nd = float.MaxValue;
                    foreach (var o in Obstacle.All) { if (o == null) continue; float od = Flat(o.Center - p).magnitude - o.radius; if (od < nd) { nd = od; near = o; } }
                    unstickDir = near ? Flat(p - near.Center).normalized : -fwd;
                    // Stuck in the same spot again: that way didn't work (it may not be an obstacle at all,
                    // say a coast or another hull), so swing the escape round a bit further each time.
                    stuckStreak = Flat(p - lastStuckAt).magnitude < 40f ? stuckStreak + 1 : 0;
                    lastStuckAt = p;
                    if (stuckStreak > 0)
                        unstickDir = Quaternion.Euler(0f, (stuckStreak % 2 == 1 ? 1f : -1f) * (60f + 45f * ((stuckStreak - 1) / 2)), 0f) * -fwd;
                    unstickUntil = Time.time + 4f + Mathf.Min(stuckStreak, 4);
                    slowFor = 0f;
                }
            }
            else slowFor = 0f;
            float angle = Vector3.SignedAngle(fwd, desired, Vector3.up);
            ship.steerInput = Mathf.Clamp(angle / 25f, -1f, 1f);

            Shoot(enemy, d, fwd);
            Trim();
        }

        /// <summary>Put the enemy abeam at a good range; ram if we have a ram and it's close.</summary>
        Vector3 CombatHeading(Health enemy, float d, Vector3 fwd)
        {
            Vector3 to = Flat(enemy.transform.position - cap.transform.position).normalized;
            if (cap.loadout.ram && d < 90f) return to;
            float side = Mathf.Sign(Vector3.Cross(fwd, to).y);   // + = enemy on the right
            // Prefer the side whose guns are loaded.
            bool rightReady = guns.RightReady01 >= 1f, leftReady = guns.LeftReady01 >= 1f;
            if (side > 0f && !rightReady && leftReady && d > 90f) side = -1f;
            else if (side < 0f && !leftReady && rightReady && d > 90f) side = 1f;
            float turn = d > 170f ? 55f : d < 70f ? 120f : 90f;
            return Quaternion.Euler(0f, -turn * side, 0f) * to;
        }

        Vector3 Avoid(Vector3 p, Vector3 desired)
        {
            foreach (var o in Obstacle.All)
            {
                if (o == null) continue;
                Vector3 to = Flat(o.Center - p);
                float clear = to.magnitude - o.radius;
                if (clear > 110f) continue;
                float a = Vector3.SignedAngle(desired, to, Vector3.up);
                if (Mathf.Abs(a) > 50f) continue;
                float push = Mathf.Lerp(80f, 20f, Mathf.InverseLerp(20f, 110f, clear));
                desired = Quaternion.Euler(0f, a > 0f ? -push : push, 0f) * desired;
            }
            return desired;
        }

        void Shoot(Health enemy, float d, Vector3 fwd)
        {
            float dt = Time.deltaTime;
            if (enemy == null || d > 215f) { inArcLeft = inArcRight = inArcChase = 0f; return; }
            Vector3 to = Flat(enemy.transform.position - cap.transform.position).normalized;
            Vector3 right = Vector3.Cross(Vector3.up, fwd);
            inArcRight = Vector3.Angle(right, to) < 40f ? inArcRight + dt : 0f;
            inArcLeft = Vector3.Angle(-right, to) < 40f ? inArcLeft + dt : 0f;
            inArcChase = Vector3.Angle(fwd, to) < 30f ? inArcChase + dt : 0f;
            // A player needs a moment to line up the arc.
            if (inArcRight > 0.35f) guns.BotFire(ShipWeapons.BotGun.Right, enemy, 1.8f);
            if (inArcLeft > 0.35f) guns.BotFire(ShipWeapons.BotGun.Left, enemy, 1.8f);
            if (inArcChase > 0.35f && !cap.loadout.autoChase) guns.BotFire(ShipWeapons.BotGun.Chase, enemy, 1.8f);
            if (!cap.loadout.autoSwivel && d < 110f) guns.BotFire(ShipWeapons.BotGun.Swivel, enemy, 1.8f);
        }

        void Trim()
        {
            if (skill == null) return;
            bool peak = skill.GustPeak && skill.CanTrim;
            if (peak && !wasPeak)
            {
                // Sometimes busy fighting and misses the gust; otherwise a human reaction time.
                float missChance = combatNow ? 0.35f : 0.1f;
                if (UnityEngine.Random.value < missChance) { cur.gustsIgnored++; trimAt = -1f; }
                else trimAt = Time.time + UnityEngine.Random.Range(0.18f, 0.7f);   // human reaction, in game seconds as if played at 1x
            }
            wasPeak = peak;
            if (trimAt > 0f && Time.time >= trimAt) { trimAt = -1f; skill.BotTrim(); }
        }
    }
}
