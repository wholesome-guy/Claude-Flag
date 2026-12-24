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
            public int rogueWaves, whirlpools; public float overtimeAt = -1f;
            public List<float> levelTimes = new();
            public List<MissionLine> missions = new();
            public List<CardPick> cards = new();
            public List<XpLine> xp = new();
            public List<Sample> samples = new();
            public List<string> weather = new();
            public List<string> events = new();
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
        bool wasPeak, wasChoosing, combatNow, finalized, sawOvertime;
        Captain cap; RunDirector run; SailingSkill skill; ShipWeapons guns; ShipController ship;
        readonly HashSet<Health> sunk = new();
        readonly Dictionary<string, XpLine> xpLines = new();
        readonly List<float> pendingSince = new();
        Weather lastWeather = (Weather)(-1);
        int lastMission = -1, lastPerfect, lastRogues, lastWhirls;
        float inArcLeft, inArcRight, inArcChase;
        LootCrate[] crates = Array.Empty<LootCrate>();
        float nextCrateScan;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Instance = null; Finished.Clear(); }

        public static PlaytestBot Begin(int runs, float speed)
        {
            if (Instance) Destroy(Instance.gameObject);
            var go = new GameObject("Playtest Bot");
            DontDestroyOnLoad(go);
            var bot = go.AddComponent<PlaytestBot>();
            bot.runsWanted = runs;
            bot.speed = speed;
            Finished.Clear();
            return bot;
        }

        void Awake()
        {
            Instance = this;
            LogDir = Path.Combine(Application.dataPath, "..", "Logs", "Playtest");
            Directory.CreateDirectory(LogDir);
            Health.AnyDamaged += OnDamaged;
            Captain.AnyXP += OnXP;
            SceneManager.sceneLoaded += (_, _) => { cap = null; run = null; };
        }

        void OnDestroy()
        {
            Health.AnyDamaged -= OnDamaged;
            Captain.AnyXP -= OnXP;
            Time.timeScale = 1f;
            Time.fixedDeltaTime = 0.02f;
            if (Instance == this) Instance = null;
        }

        string Policy => (runIndex % 2 == 0) ? "cautious: escape when the haven opens" : "greedy: raid 2 more targets before escaping";
        int EscapeAfter => (runIndex % 2 == 0) ? 3 : 5;
        float Now => Time.time - runStartGame;

        // ---------- events ----------

        void OnDamaged(Health target, float amount, Vector3 point, Health source)
        {
            if (cur == null || cap == null || finalized) return;
            if (target == cap.Health) { cur.dmgTaken += amount; lastDamageAt = Time.time; }
            else if (source == cap.Health)
            {
                cur.dmgDealt += amount; lastDamageAt = Time.time;
                if (target.IsDead && sunk.Add(target)) cur.shipsSunk++;
            }
        }

        void OnXP(Captain c, float amount, string reason, bool isSkill)
        {
            if (cur == null || c != cap || finalized) return;
            if (isSkill) cur.xpSkill += amount; else cur.xpCombat += amount;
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
                    if (runIndex >= runsWanted) { Done = true; Time.timeScale = 1f; Time.fixedDeltaTime = 0.02f; return; }
                    run.Restart();
                }
                return;
            }

            var up = UpgradeDirector.Instance;
            bool choosing = up && up.Choosing && up.Chooser == cap;
            if (choosing) { Choose(up); return; }
            if (wasChoosing) { wasChoosing = false; }
            Time.timeScale = speed;
            Time.fixedDeltaTime = 0.02f;

            Record();
            Drive();
        }

        void StartRun()
        {
            runIndex++;
            cur = new RunStats { run = runIndex, policy = Policy };
            sunk.Clear(); xpLines.Clear(); pendingSince.Clear();
            finalized = false; quietStart = combatStart = -1f; lastDamageAt = -99f; lastMission = -1; sawOvertime = false;
            lastWeather = (Weather)(-1); lastPerfect = 0;
            lastRogues = RogueWave.All.Count; lastWhirls = 0;
            run.SetSail();
            runStartGame = Time.time;
            nextSample = 0f;
        }

        void Finish()
        {
            finalized = true;
            endedReal = Time.unscaledTime;
            Time.timeScale = 1f;
            cur.outcome = run.Phase == RunPhase.Won ? "escaped" : "sunk";
            cur.duration = run.Elapsed;
            cur.missionsBeaten = run.MissionsCompleted;
            cur.finalLevel = cap.Level;
            cur.cargoDelivered = run.CargoDelivered;
            cur.trinketsEarned = run.TrinketsEarned;
            cur.trinketsBroken = run.TrinketsBroken.Count;
            cur.levelsBanked = cap.PendingLevels;
            CloseStretches();
            Finished.Add(cur);
            File.WriteAllText(Path.Combine(LogDir, $"run_{runIndex}.json"), JsonUtility.ToJson(cur, true));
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
            if (run.Overtime && !sawOvertime) { sawOvertime = true; cur.overtimeAt = Now; cur.events.Add($"{Now:F0}s overtime: hunters"); }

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
            if (Time.unscaledTime < thinkUntil) return;

            int best = 0; float bestScore = float.MinValue; string why = "";
            var names = new List<string>();
            float hp = cap.Health.Normalized;
            for (int i = 0; i < up.Offer.Count; i++)
            {
                var c = up.Offer[i];
                float s = Score(c, hp, out string w);
                names.Add($"{c.title} ({s:F0})");
                if (s > bestScore) { bestScore = s; best = i; why = w; }
            }
            float think = Time.unscaledTime - choiceSeenReal;
            cur.choosingReal += think;
            cur.cards.Add(new CardPick
            {
                t = Now, level = cap.Level, offer = string.Join(" | ", names), pick = up.Offer[best].title, why = why,
                hp = hp, deadOffer = bestScore <= 3f, thinkReal = think,
            });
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
            if (enemy && d < 260f && (!escaping || run.HavenLocked || d < 120f))
                desired = CombatHeading(enemy, d, fwd);
            else
            {
                goal = escaping ? run.HavenPoint : run.TargetPoint;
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

            desired = Avoid(p, desired);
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
                else trimAt = Time.time + Mathf.Clamp(0.25f + (UnityEngine.Random.value - 0.5f) * 0.4f, 0.08f, 0.6f);
            }
            wasPeak = peak;
            if (trimAt > 0f && Time.time >= trimAt) { trimAt = -1f; skill.BotTrim(); }
        }
    }
}
