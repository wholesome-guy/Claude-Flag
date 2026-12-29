using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Naval
{
    public enum RunPhase { Haven, Outbound, Raid, Won, Lost }
    public enum Encounter { Convoy, Fleet, Fort, Treasure, Cove, Ghost, Leviathan, GiantWhale, Kraken, Escort, Tortuga, GreatWar }

    /// <summary>
    /// Runs one voyage: pick trinkets at the start, then sail from target to target (merchant convoy,
    /// navy fleet or fort), each one further out. There is no going back. After a few targets a haven
    /// opens near the last one beaten: sail into it to escape with what you found, or keep raiding.
    /// Every captain who escapes improves the odds the trinkets survive; if every captain sinks,
    /// half the trinkets found this run are lost with the ships.
    /// Game rules only run on the authority (the host, in multiplayer).
    /// </summary>
    public partial class RunDirector : MonoBehaviour
    {
        public static RunDirector Instance { get; private set; }

        [Header("Layout")]
        [Tooltip("Distance from the haven to the first target (m). About 1.5 minutes at full sail.")]
        public float targetDistance = 1500f;
        [Tooltip("Distance from one target to the next (m).")]
        public float nextMissionDistance = 1100f;
        [Tooltip("Seconds between beating a target and the next one being marked.")]
        public float nextMissionDelay = 5f;
        [Tooltip("Most targets in one run: after the last one no new target is marked and the haven opens. 0 = endless.")]
        public int chainLength = 0;
        [Tooltip("How far (deg) either side of straight ahead the target can be.")]
        public float bearingSpread = 60f;
        public float havenRadius = 90f;
        [Tooltip("Targets to beat before a haven opens and you can escape.")]
        public int havenOpensAfter = 3;
        [Tooltip("How far from the last target beaten the haven opens (m).")]
        public float havenDistance = 650f;
        [Tooltip("Cargo carried into the haven per extra trinket.")]
        public int cargoPerTrinket = 40;
        [Tooltip("Within this distance of the target the raid starts.")]
        public float raidRadius = 380f;

        [Header("Route hazards")]
        public float routeHalfWidth = 240f;
        public float featureSpacing = 95f;

        [Header("Pursuit")]
        [Tooltip("Seconds after beating a target before its avengers turn up.")]
        public float pursuitDelay = 10f;
        [Tooltip("Most pursuers alive at once.")]
        public int maxPursuers = 6;

        [Header("Roaming packs")]
        [Tooltip("Seconds between packs of enemy ships turning up near you (how many come is the threat budget's call).")]
        public float waveInterval = 40f;

        /// <summary>The tutorial always raids a convoy; -1 picks at random.</summary>
        [HideInInspector] public int forcedEncounter = -1;
        /// <summary>Playground: the nation every target's warships come from (-1 = random).</summary>
        [HideInInspector] public int forcedNavy = -1;
        /// <summary>Tutorial: a smaller target, a single hunter, softer hulls and worse gunners.</summary>
        [HideInInspector] public bool gentle;
        /// <summary>Tutorial: the first target's ships wait for <see cref="ReleaseEncounter"/>.</summary>
        [HideInInspector] public bool holdEncounter;
        bool encounterHeld;

        /// <summary>The last target of the chain is beaten: no more targets, only the haven.</summary>
        public bool ChainDone => chainLength > 0 && MissionsCompleted >= chainLength;

        public RunPhase Phase { get; private set; } = RunPhase.Haven;
        public Encounter EncounterType { get; private set; }
        public Navy EnemyNavy { get; private set; }
        /// <summary>Current mission, from 1. Each one is a little tougher.</summary>
        public int Mission { get; private set; } = 1;
        public int MissionsCompleted { get; private set; }
        public bool BetweenMissions => Net.IsClient ? netBetween : nextMissionAt > 0f;
        /// <summary>Where the open haven is. Only meaningful once <see cref="HavenOpen"/>.</summary>
        public Vector3 HavenPoint { get; private set; }
        /// <summary>A haven has opened: sail into it to end the run with your trinkets.</summary>
        public bool HavenOpen { get; private set; }
        /// <summary>Targets still to beat before the haven opens.</summary>
        public int TargetsToHaven => Mathf.Max(0, havenOpensAfter - MissionsCompleted);
        public Vector3 TargetPoint { get; private set; }
        public float Elapsed => Net.IsClient ? netElapsed : Phase == RunPhase.Haven ? 0f : (endTime > 0f ? endTime : Time.time) - runStart;

        public string Objective { get; private set; } = "";
        public Vector3 ObjectivePoint { get; private set; }
        public bool HasObjectivePoint { get; private set; }
        /// <summary>A timed or measured objective's countdown, shown in its own box under the objective
        /// (e.g. "STORM PASSES IN" / "2:14"). Empty when the objective has none.</summary>
        public string ObjectiveTimerLabel { get; private set; } = "";
        public string ObjectiveTimerValue { get; private set; } = "";
        /// <summary>The current mission was lost (galleon escaped, prize sunk, Tortuga fallen) until the next begins.</summary>
        public bool MissionFailed { get; private set; }
        /// <summary>Why it failed, for the HUD's MISSION FAILED box.</summary>
        public string MissionFailedReason { get; private set; } = "";
        /// <summary>Show the haven as a second marker.</summary>
        public bool ShowHavenMarker => HavenOpen;
        /// <summary>Ships hunting you after you beat a target. An open haven stays shut while any are afloat.</summary>
        public int PursuersLeft { get; private set; }
        public bool HavenLocked => HavenOpen && PursuersLeft > 0;
        public string PursuerName { get; private set; } = "";
        /// <summary>The closest pursuer to the lead captain, for the HUD marker.</summary>
        public Transform NearestPursuer { get; private set; }

        // Results
        public int CargoDelivered { get; private set; }
        /// <summary>Goods found when the hold was opened in the haven (indexed by <see cref="Goods"/>), or null.</summary>
        public int[] Haul { get; private set; }
        public int ShipsSunk { get; private set; }
        public int CaptainsReturned { get; private set; }
        public int TrinketsEarned { get; private set; }
        public int CaptainsTotal { get; private set; }
        public readonly List<string> TrinketsFound = new();
        public readonly List<string> TrinketsBroken = new();
        /// <summary>Results: the break chance that applied (escaped with losses) or the share lost (all sunk).</summary>
        public float BreakChanceApplied { get; private set; }
        /// <summary>Results: how much less broke for a deep run (0.47 = 47% less).</summary>
        public float EffortSaving { get; private set; }

        // ---------- balance pass: threat budget ----------
        static BalanceConfig Cfg => BalanceConfig.I;
        CrewValue Crew => CrewValue.Instance;
        float HullScale => Crew ? Crew.HullScale : 1f;
        /// <summary>What XP grows with: G, the crew's progress, which climbs at most gRisePerMin. Kill XP used to follow
        /// enemy hull, which follows crew damage: in the 29 Dec run that loop paid 61,000 XP in the last 8 minutes
        /// (level 27 to 52) against 19,000 in the 49 before.</summary>
        float XpScale => Crew ? Mathf.Max(1f, Crew.G) : 1f;
        float DmgScale => Crew ? Crew.DmgScale : 1f;
        int CrewN => Crew ? Crew.N : Mathf.Max(1, Captain.All.Count);
        bool Unl(System.Func<CrewValue, bool> gate) => Crew == null || gate(Crew);
        /// <summary>Ambient ships afloat (patrols, packs, pursuers, raiders) and their threat cost.</summary>
        readonly Dictionary<Health, float> ambientShips = new();
        /// <summary>Target ships afloat (the target's own, rivals, besiegers) and their threat cost.</summary>
        readonly Dictionary<Health, float> targetShips = new();
        readonly Dictionary<Health, float> farSince = new();
        class PatrolLeg { public Vector3 point, dir; public bool spawned, done; public readonly List<Health> ships = new(); }
        readonly List<PatrolLeg> legs = new();
        float nextHousekeeping;
        int siegeWavesLeft;
        public float AmbientThreat => Sum(ambientShips);
        public float TargetThreat => Sum(targetShips);
        public float AmbientBudget => (Crew ? Crew.AmbientBudget : 99f) * HardMul;
        public float TargetBudget => (Crew ? Crew.TargetBudget : 99f) * HardMul;
        static float Sum(Dictionary<Health, float> d)
        {
            float t = 0f;
            foreach (var kv in d) if (kv.Key != null && !kv.Key.IsDead) t += kv.Value;
            return t;
        }
        static void Prune(Dictionary<Health, float> d)
        {
            List<Health> dead = null;
            foreach (var kv in d) if (kv.Key == null || kv.Key.IsDead) (dead ??= new List<Health>()).Add(kv.Key);
            if (dead != null) foreach (var h in dead) d.Remove(h);
        }
        /// <summary>Enemy ships afloat (not Tortuga, the prize or the practice hulk), for the safety cap.</summary>
        public static int AliveEnemies()
        {
            int n = 0;
            foreach (var ai in EnemyShipAI.All)
                if (ai && ai.Hull && !ai.Hull.IsDead && ai.navy != Navy.Tortuga && !ai.PirateAlly && !ai.towed && !ai.dummy) n++;
            return n;
        }
        bool RoomUnderCap => AliveEnemies() < Cfg.maxEnemiesAlive;
        /// <summary>Can an ambient ship of this cost come now?</summary>
        bool AmbientRoom(float cost) => RoomUnderCap && AmbientThreat + cost <= AmbientBudget + 0.001f;

        Transform world;
        /// <summary>Parent for everything laid out during the run.</summary>
        public Transform World => world;
        GameObject targetBeacon;
        Transform havenProps;
        Vector3 nextDir, lastTargetFrom, havenSide, beaconAt = new(float.NaN, 0f, 0f), havenBuiltAt = new(float.NaN, 0f, 0f);
        // What clients are told instead of working out themselves.
        bool netBetween;
        float netElapsed;
        int netNearestPursuer;
        float nextWaveAt, runStart, endTime = -1f, allSunkAt = -1f, nextMissionAt = -1f, pursuitAt = -1f, lockedNoticeAt = -99f;
        readonly List<Health> pursuers = new();
        readonly List<Health> encounterShips = new();
        readonly HashSet<Captain> returned = new();
        bool encounterCleared;
        // Treasure galleon: it slips away when the storm passes.
        Health treasureShip;
        float treasureEscapeAt = -1f;
        bool treasureLost;
        const float TreasureTime = 150f;
        // Escort: tow the captured prize to the rendezvous.
        TowedPrize prize;
        Vector3 rendezvous;
        bool escortStarted, prizeDelivered;
        float nextRaidersAt;
        const float RendezvousDistance = 700f, RendezvousRadius = 70f;
        // Tortuga: hold off the navies until the turtle dives.
        Tortuga tortuga;
        bool tortugaSafe;
        float nextSiegeWaveAt;
        const float TortugaDefendTime = 120f;

        public string EncounterName => EncounterType switch
        {
            Encounter.Convoy => "merchant convoy",
            Encounter.Fleet => Navies.Style(EnemyNavy).name + " fleet",
            Encounter.Treasure => "treasure galleon",
            Encounter.Cove => "smuggler's cove",
            Encounter.Ghost => "ghost fleet",
            Encounter.Leviathan => "Leviathan",
            Encounter.GiantWhale => "giant whale",
            Encounter.Kraken => "kraken",
            Encounter.Escort => "captured prize",
            Encounter.Tortuga => "Tortuga",
            Encounter.GreatWar => "Great War",
            _ => Navies.Style(EnemyNavy).name + " fort",
        };

        void Awake()
        {
            Instance = this;
            if (!GetComponent<CrewValue>()) gameObject.AddComponent<CrewValue>();
            Time.timeScale = 1f;
            Time.fixedDeltaTime = 0.02f;
            GameUI.OpenMenus = 0;
            RunLog.Entries.Clear();
        }

        // Re-register after a script reload in the editor (statics are cleared, Awake doesn't run again).
        void OnEnable() => Instance = this;

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        void Start()
        {
            if (FindAnyObjectByType<WeatherDirector>() == null) gameObject.AddComponent<WeatherDirector>();
            if (!GetComponent<TitleShowcase>()) gameObject.AddComponent<TitleShowcase>();   // the title screen's backdrop
            world = new GameObject("Run World").transform;
            // The starting harbour, where trinkets are chosen. There's no sailing back to it.
            WorldProps.Haven(new Vector3(0f, 0f, -150f), Vector3.zero, havenRadius, world);
            WorldProps.Beacon(new Vector3(0f, 0f, -150f), new Color(0.3f, 1f, 0.45f), world);

            foreach (var c in Captain.All) c.Ship.controlsEnabled = false;
            GameUI.OpenMenus++;
            SetObjective("Choose your trinkets, then set sail", HavenPoint, false);
            NetSession.Ensure().OnRunStarted();
        }

        // ---------- phases ----------

        /// <summary>Leave the haven: lock in trinkets, lay out the sea and start the clock.</summary>
        public void SetSail()
        {
            if (Phase != RunPhase.Haven || !Net.IsAuthority) return;
            GameUI.OpenMenus = Mathf.Max(0, GameUI.OpenMenus - 1);
            Haul = null;
            sailNotoriety = Notoriety.Level;

            float distance = targetDistance;
            // Any captain's Compass (each wears their own player's trinkets; this used to read only the host's save).
            foreach (var c in Captain.All) if (c != null && NetSession.EquippedOf(c).Contains("compass")) { distance *= 0.85f; break; }
            Vector3 dir = Quaternion.Euler(0f, Random.Range(-bearingSpread, bearingSpread), 0f) * Vector3.forward;

            // Everyone starts together in a line abreast, whatever odd place the haven left them. Now and
            // then the crew makes an entrance instead: dropped from the sky or rising from the deep.
            Entry = gentle ? StartEntry.Normal : Random.value < 0.15f ? (Random.value < 0.5f ? StartEntry.Sky : StartEntry.Deep) : StartEntry.Normal;
            int slot = 0;
            Vector3 across = Vector3.Cross(Vector3.up, dir);
            foreach (var c in Captain.All)
            {
                StartPositions[c] = (slot - (Captain.All.Count - 1) * 0.5f) * 50f * across;
                slot++;
            }
            foreach (var c in Captain.All)
            {
                // Each captain wears their own player's trinkets.
                var worn = NetSession.EquippedOf(c);
                Trinkets.ApplyList(worn, c.loadout);
                c.ApplyLoadout(c.Builder.IsBuilt, true);
                if (worn.Contains("medal")) c.PendingLevels++;
                c.Ship.controlsEnabled = true;
                // Point the ship roughly at the target to start.
                if (c.IsLocal) PlaceAtStart(c, StartPositions[c], dir, Entry);
                // A sunk captain's cargo floats free for the rest of the crew to pick up.
                var cap = c;
                c.Health.Died += _ =>
                {
                    if (cap.Escaped) return;   // its haul is already safe in the haven
                    int lost = cap.TakeAllCargo();
                    if (lost > 0) LootCrate.Scatter(cap.transform.position, lost, 12f);
                };
            }
            CaptainsTotal = Captain.All.Count;
            if (Entry != StartEntry.Normal) DramaticEntry.GuardRemoteCrew();
            if (Net.IsServing) NetSession.Instance.HostSail(dir);

            // The balance pass: crew value starts counting, and the attack director limits attackers per captain.
            Crew.OnSetSail();
            var director = GetComponent<AttackDirector>();
            if (!director) director = gameObject.AddComponent<AttackDirector>();
            director.enabled = true;

            recentEncounters.Clear();
            StartMission(Vector3.zero, dir, distance);
            runStart = Time.time;
            nextWaveAt = runStart + waveInterval;
            if (UpgradeDirector.Instance) UpgradeDirector.Instance.Running = true;
            HitCam.ResetRun();
        }

        /// <summary>Client: the host set sail. Trinkets are already on the ships.</summary>
        public void ClientSailed(Vector3 dir, Vector3 start, StartEntry entry)
        {
            if (Phase != RunPhase.Haven) return;
            GameUI.OpenMenus = Mathf.Max(0, GameUI.OpenMenus - 1);
            Phase = RunPhase.Outbound;
            Entry = entry;
            var me = Captain.Local;
            if (me != null)
            {
                me.Ship.controlsEnabled = true;
                PlaceAtStart(me, start, dir, entry);
            }
        }

        public enum StartEntry : byte { Normal, Sky, Deep }
        /// <summary>How this run's crew arrived (sky and deep are rare, for show).</summary>
        public StartEntry Entry { get; private set; }
        /// <summary>Host: where each captain starts this run.</summary>
        public readonly Dictionary<Captain, Vector3> StartPositions = new();

        /// <summary>Put our own ship at its start, facing the first target (each machine moves its own ship).</summary>
        static void PlaceAtStart(Captain c, Vector3 start, Vector3 dir, StartEntry entry)
        {
            var rot = Quaternion.LookRotation(dir);
            var rb = c.GetComponent<Rigidbody>();
            Vector3 p = new Vector3(start.x, c.transform.position.y, start.z);
            if (rb) { rb.position = p; rb.rotation = rot; rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero; }
            c.transform.SetPositionAndRotation(p, rot);
            if (entry != StartEntry.Normal) DramaticEntry.Begin(c, entry == StartEntry.Sky);
        }

        /// <summary>Playground / dev: force the curve's progress G (negative = back to the crew's own).</summary>
        public void PlaygroundSetG(float g)
        {
            if (!Net.IsAuthority) return;
            CrewValue.ForcedG = g;
            if (Crew) Crew.Recompute();
        }

        /// <summary>Playground: scrap the current target and put a fresh one (the forced type) ahead of the ship.</summary>
        public void PlaygroundRetarget(Vector3 from, Vector3 dir, float distance)
        {
            if (!Net.IsAuthority || Phase == RunPhase.Haven || Phase == RunPhase.Won || Phase == RunPhase.Lost) return;
            foreach (var h in encounterShips) if (h && !h.IsDead) Destroy(h.gameObject);
            encounterShips.Clear();
            if (prize) Destroy(prize.gameObject);   // the old escort's prize isn't in that list
            if (tortuga) Destroy(tortuga.gameObject);
            nextMissionAt = -1f;
            from.y = 0f; dir.y = 0f;
            StartMission(from, dir.normalized, distance);
            // Testing a monster or the ghosts: clear away every ship left over from earlier targets too.
            if (PlaygroundCalm)
            {
                var keep = new HashSet<Health>(encounterShips);
                foreach (var ai in FindObjectsByType<EnemyShipAI>(FindObjectsSortMode.None))
                {
                    var h = ai.GetComponent<Health>();
                    if (h && !keep.Contains(h) && h.team != 0) Destroy(ai.gameObject);
                }
            }
        }

        // Playtest 27 Dec: a voyage opens with a set ladder so the good targets come early, then picks at
        // random, never the same target twice in a row nor one from two targets ago (XYZ fine; XXY, XYX not).
        static readonly Encounter[] FirstTargets = { Encounter.Convoy, Encounter.Fleet };
        static readonly Encounter[] SecondTargets = { Encounter.Cove, Encounter.Treasure, Encounter.Fort, Encounter.Ghost };
        static readonly Encounter[] ThirdTargets = { Encounter.Tortuga, Encounter.Leviathan, Encounter.GiantWhale, Encounter.Kraken, Encounter.Treasure, Encounter.Escort };
        static readonly Encounter[] LaterTargets =
        {
            Encounter.Convoy, Encounter.Fleet, Encounter.Fort, Encounter.Treasure, Encounter.Cove, Encounter.Ghost,
            Encounter.Escort, Encounter.Tortuga, Encounter.Leviathan, Encounter.GiantWhale, Encounter.Kraken,
        };
        static bool IsMonster(Encounter e) => e == Encounter.Leviathan || e == Encounter.GiantWhale || e == Encounter.Kraken;
        readonly List<Encounter> recentEncounters = new();
        readonly List<Encounter> encounterPool = new();

        Encounter PickEncounter()
        {
            int n = recentEncounters.Count;
            var pool = n == 0 ? FirstTargets : n == 1 ? SecondTargets : n == 2 ? ThirdTargets : LaterTargets;
            encounterPool.Clear();
            foreach (var e in pool)
            {
                bool recent = false;
                for (int k = Mathf.Max(0, n - 2); k < n; k++)
                    if (recentEncounters[k] == e || (IsMonster(e) && IsMonster(recentEncounters[k]))) recent = true;
                // Each sea monster once a voyage: the 29 Dec run met the Leviathan twice.
                if (IsMonster(e) && recentEncounters.Contains(e)) recent = true;
                if (!recent) encounterPool.Add(e);
            }
            if (encounterPool.Count == 0) encounterPool.AddRange(pool);
            // The third target's sea monsters count as one pick among four (Tortuga, monster, treasure, escort).
            if (n == 2)
            {
                bool monsterOk = encounterPool.Exists(IsMonster);
                encounterPool.RemoveAll(IsMonster);
                if (monsterOk) encounterPool.Add((Encounter)(-1));
            }
            var pick = encounterPool[Random.Range(0, encounterPool.Count)];
            if ((int)pick == -1) pick = encounterPool.Count > 0 ? PickMonster() : Encounter.Leviathan;
            return pick;
        }

        /// <summary>A sea monster not yet met this voyage (any, once all three have been).</summary>
        Encounter PickMonster()
        {
            var left = new List<Encounter>();
            foreach (var m in new[] { Encounter.Leviathan, Encounter.GiantWhale, Encounter.Kraken })
                if (!recentEncounters.Contains(m)) left.Add(m);
            if (left.Count == 0) left.AddRange(new[] { Encounter.Leviathan, Encounter.GiantWhale, Encounter.Kraken });
            return left[Random.Range(0, left.Count)];
        }

        /// <summary>Lay out a route from <paramref name="from"/> and put a new target at the end of it.</summary>
        void StartMission(Vector3 from, Vector3 dir, float distance)
        {
            lastTargetFrom = from;
            TargetPoint = from + dir * distance;
            EncounterType = forcedEncounter >= 0 ? (Encounter)forcedEncounter : WarDue() ? Encounter.GreatWar : PickEncounter();
            if (WarWon) EndlessTier++;   // endless mode: every target after the war is harder
            recentEncounters.Add(EncounterType);
            EnemyNavy = forcedNavy >= 0 ? (Navy)forcedNavy : Threat.PickNavy();
            encounterShips.Clear();
            encounterCleared = false;
            treasureShip = null; treasureEscapeAt = -1f; treasureLost = false;
            MissionFailed = false; MissionFailedReason = "";
            prize = null; escortStarted = false; prizeDelivered = false;
            tortuga = null; tortugaSafe = false;

            BuildRoute(from, dir, distance);
            if (holdEncounter && !encounterHeld && Mission == 1) encounterHeld = true;
            else SpawnEncounter();
            if (!encounterHeld) UpdateTargetBeacon();

            Phase = RunPhase.Outbound;
            RunLog.Post($"Mission {Mission}: a new target is marked!", new Color(1f, 0.85f, 0.4f));
        }

        void Update()
        {
            if (!Net.IsAuthority || Phase == RunPhase.Haven || Phase == RunPhase.Won || Phase == RunPhase.Lost) return;

            // Lose: everyone sunk.
            bool anyAfloat = false;
            foreach (var c in Captain.All) if (!c.IsSunk && !returned.Contains(c)) anyAfloat = true;
            if (!anyAfloat && returned.Count == 0)
            {
                if (allSunkAt < 0f) allSunkAt = Time.time;
                if (Time.time - allSunkAt > 4f) End(false);
                return;
            }

            // The next mission, a few seconds after the last target fell.
            if (nextMissionAt > 0f && Time.time >= nextMissionAt && !ChainDone)
            {
                nextMissionAt = -1f;
                Mission++;
                StartMission(TargetPoint, nextDir, nextMissionDistance);
            }

            var lead = LeadCaptain();
            if (pursuitAt > 0f && Time.time >= pursuitAt) { pursuitAt = -1f; SpawnPursuers(lead); }
            UpdatePursuers(lead);
            if (lead != null) UpdateObjective(lead);

            // Captains who reach an open haven escape, whenever they choose to go.
            foreach (var c in Captain.All)
            {
                if (!HavenOpen || c.IsSunk || returned.Contains(c)) continue;
                if (Flat(c.transform.position - HavenPoint).magnitude > havenRadius) continue;
                if (HavenLocked)
                {
                    if (Time.time - lockedNoticeAt > 6f)
                    {
                        lockedNoticeAt = Time.time;
                        RunLog.Post($"Haven locked - sink the {PursuerName} first!", new Color(1f, 0.45f, 0.35f));
                    }
                    continue;
                }
                returned.Add(c);
                c.Escaped = true;
                c.Ship.sailLevel = 0;
                c.Ship.controlsEnabled = false;
                RunLog.Post($"{c.displayName} escaped with {c.Cargo} cargo!", new Color(0.5f, 1f, 0.6f));
            }
            // Done once nobody is still out at sea.
            bool stillOut = false;
            foreach (var c in Captain.All) if (!c.IsSunk && !returned.Contains(c)) stillOut = true;
            if (returned.Count > 0 && !stillOut) { End(true); return; }

            if (Time.time >= nextWaveAt && lead != null && !QuietSite(lead))
            {
                nextWaveAt = Time.time + waveInterval;
                SpawnWave(lead);
            }
            // Patrols come last in the order (pursuers > raiders > packs > patrols); then the clean-up.
            if (Time.time >= nextHousekeeping)
            {
                nextHousekeeping = Time.time + 1f;
                Prune(ambientShips); Prune(targetShips);
                UpdatePatrols();
                DespawnStrays();
            }
        }

        /// <summary>A leg's patrol turns up when the crew comes within range of it, paid from the ambient budget,
        /// and leaves (refunding its cost) once the crew is well past.</summary>
        void UpdatePatrols()
        {
            var b = Cfg;
            foreach (var leg in legs)
            {
                if (leg.done) continue;
                bool near = false, allPassed = true;
                foreach (var c in Captain.All)
                {
                    if (c == null || c.IsSunk || c.Escaped) continue;
                    Vector3 rel = Flat(c.transform.position - leg.point);
                    if (rel.magnitude < b.patrolSpawnRange) near = true;
                    if (Vector3.Dot(rel, leg.dir) < b.patrolDespawnPassed) allPassed = false;
                }
                if (!leg.spawned && near && !QuietSiteAny())
                {
                    float room = AmbientBudget - AmbientThreat;
                    var navy = Threat.PickNavy();
                    if (room >= Threat.Cost(navy, ShipSize.Small) - 0.001f && RoomUnderCap)
                    {
                        leg.spawned = true;
                        var sizes = Threat.Fill(navy, room, true, Unl(c => c.LargeUnlocked) && Random.value < 0.25f ? ShipSize.Large : ShipSize.Medium, 3);
                        Vector3 perp = Vector3.Cross(Vector3.up, leg.dir);
                        Vector3[] offs = { perp * 30f, -perp * 30f, leg.dir * 40f };
                        for (int i = 0; i < sizes.Count; i++)
                        {
                            if (!AmbientRoom(Threat.Cost(navy, sizes[i]))) break;
                            var go = SpawnShip(navy, sizes[i], leg.point + offs[i % offs.Length], leg.point, 220f, 1, false, ambient: true);
                            leg.ships.Add(go.GetComponent<Health>());
                        }
                    }
                }
                if (allPassed)
                {
                    // Left behind: patrols that aren't attacking go home.
                    leg.done = true;
                    foreach (var h in leg.ships)
                    {
                        if (h == null || h.IsDead) continue;
                        var ai = h.GetComponent<EnemyShipAI>();
                        if (ai && ai.Mode == EnemyShipAI.AttackMode.Active && ai.Assigned != null) continue;
                        Despawn(h);
                    }
                }
            }
        }

        /// <summary>Any ambient ship far from every captain for a while sails off (and refunds its cost).</summary>
        void DespawnStrays()
        {
            var b = Cfg;
            var list = new List<Health>(ambientShips.Keys);
            foreach (var h in list)
            {
                if (h == null || h.IsDead) { farSince.Remove(h); continue; }
                float best = float.MaxValue;
                foreach (var c in Captain.All)
                    if (c && !c.IsSunk && !c.Escaped) best = Mathf.Min(best, Ballistics.FlatDistance(c.transform.position, h.transform.position));
                if (best < b.strayDespawnRange) { farSince.Remove(h); continue; }
                if (!farSince.TryGetValue(h, out float since)) { farSince[h] = Time.time; continue; }
                if (Time.time - since >= b.strayDespawnTime) Despawn(h);
            }
        }

        void Despawn(Health h)
        {
            ambientShips.Remove(h);
            targetShips.Remove(h);
            farSince.Remove(h);
            pursuers.Remove(h);
            if (h) Destroy(h.gameObject);
        }

        void UpdateObjective(Captain lead)
        {
            if (encounterHeld)
            {
                // Tutorial: nothing to sail to until the convoy is released.
                SetObjective("Learn the ropes", lead.transform.position, false);
                return;
            }
            if (ChainDone && encounterCleared)
            {
                SetObjective(HavenLocked ? $"Sink the {PursuerName} - the haven is locked" : "Sail into the haven to escape", HavenPoint, true);
                return;
            }
            if (BetweenMissions)
            {
                SetObjective(MissionFailed ? "" : "Target beaten! Grab the Loot", TargetPoint, !MissionFailed);   // failed: the MISSION FAILED box says it all
                return;
            }
            float toTarget = Flat(lead.transform.position - TargetPoint).magnitude;
            // Any captain reaching the target starts the raid, not only the one the objective follows (co-op).
            bool anyArrived = toTarget < raidRadius;
            if (Phase == RunPhase.Outbound && !anyArrived)
                foreach (var c in Captain.All)
                    if (c && !c.IsSunk && !c.Escaped && Flat(c.transform.position - TargetPoint).magnitude < raidRadius) { anyArrived = true; break; }
            if (Phase == RunPhase.Outbound && anyArrived)
            {
                Phase = RunPhase.Raid;
                RunLog.Post($"The {EncounterName} is in sight!", new Color(1f, 0.6f, 0.4f));
                var weather = WeatherDirector.Instance;
                if (EncounterType == Encounter.Treasure)
                {
                    // The weather is the clock: the galleon hides in the storm and slips away when it passes.
                    treasureEscapeAt = Time.time + TreasureTime;
                    if (weather) weather.Hold(Weather.Storm, TreasureTime + 5f);
                }
                if (EncounterType == Encounter.Ghost && weather) { weather.Nightfall(); weather.Hold(Weather.Storm, 120f); }
            }
            if (EncounterType == Encounter.Treasure && treasureEscapeAt > 0f && !encounterCleared && treasureShip != null && !treasureShip.IsDead)
            {
                float left = treasureEscapeAt - Time.time;
                if (left <= 0f) TreasureEscapes();
                else
                {
                    SetObjective("Sink the treasure galleon before the storm passes",
                        treasureShip && !treasureShip.IsDead ? treasureShip.transform.position : TargetPoint, true);
                    SetTimer("STORM PASSES IN", $"{Mathf.CeilToInt(left)} s");
                    return;
                }
            }
            if (EncounterType == Encounter.Escort && UpdateEscort()) return;
            if (EncounterType == Encounter.Tortuga && UpdateTortuga()) return;
            if (EncounterType == Encounter.GreatWar && UpdateWar()) return;
            // No spoilers: until someone is in range it's just "the target"; the real job shows on arrival.
            string what = Phase != RunPhase.Raid ? (EncounterType == Encounter.GreatWar ? "The Great War: sail to the battle" : "Sail to the target") : EncounterType switch
            {
                Encounter.Convoy => "Sink the merchant ships and grab their cargo",
                Encounter.Fleet => "Defeat the fleet and take its pay chests",
                Encounter.Treasure => "Sink the treasure galleon",
                Encounter.Cove => "Clear out the smugglers. Barrels and oil work best among the rocks",
                Encounter.Ghost => "Sink the ghost fleet. You'll only see them close up, or in the lightning",
                Encounter.Leviathan => "Slay the Leviathan. It can only be hurt when it surfaces",
                Encounter.GiantWhale => "Slay the giant whale. Keep moving when it dives: it breaches under you",
                Encounter.Kraken => "Slay the kraken. Only its head can be hurt; its tentacles hold ships fast",
                Encounter.Tortuga => "Follow Tortuga and defend it from the navies",
                _ => "Destroy the fort and take its treasure",
            };
            SetObjective(what, TargetPoint, true);
        }

        void End(bool escaped)
        {
            Phase = escaped ? RunPhase.Won : RunPhase.Lost;
            endTime = Time.time;
            if (UpgradeDirector.Instance) UpgradeDirector.Instance.StopRun();
            CaptainsReturned = returned.Count;
            foreach (var c in returned) CargoDelivered += c.Cargo;
            // Home with cargo: the hold is opened into trade goods for the shop. Sunk: it's lost.
            Haul = escaped && !Tutorial.Active ? Hold.Open(CargoDelivered) : null;

            // Trinkets: one per target beaten, one for escaping, one per load of cargo brought in.
            int count = MissionsCompleted;
            if (escaped) count += 1 + CargoDelivered / Mathf.Max(1, cargoPerTrinket);
            TrinketsEarned = count;
            var ids = new List<string>();
            for (int i = 0; i < count; i++) ids.Add(Trinkets.RandomId());

            // Breaking (balance pass section 8): on the share of the crew lost, less for a deep run. A captain who
            // disconnected counts neither as sunk nor in the crew.
            int crew = Mathf.Max(1, Mathf.Min(CaptainsTotal, Captain.All.Count));
            int sunk = 0;
            foreach (var c in Captain.All) if (c && c.IsSunk && !returned.Contains(c)) sunk++;
            var roll = TrinketBreak.Roll(ids, escaped, sunk, crew, MissionsCompleted, () => Random.value,
                id => Trinkets.Get(id)?.tier ?? TrinketTier.Common, Cfg.effortPerTarget, Cfg.effortFloor);
            foreach (var id in roll.kept) { TrinketsFound.Add(id); Trinkets.Add(id); }
            // The war's prize never breaks and is kept even if the crew went down later in endless mode.
            if (WarWon && !Tutorial.Active) { TrinketsFound.Add(Trinkets.FleetSupportId); Trinkets.Add(Trinkets.FleetSupportId); }
            TrinketsBroken.AddRange(roll.broken);
            BreakChanceApplied = roll.chance;
            EffortSaving = 1f - roll.effort;
            GameUI.OpenMenus++;
            SetObjective(escaped ? "Escaped!" : "All hands lost", HavenPoint, false);
            if (Net.IsServing) NetSession.Instance.HostResults();
        }


        public void Restart()
        {
            // In multiplayer the host starts the next voyage for everyone.
            if (Net.IsClient) return;
            if (Net.IsServing) { NetSession.Instance.HostRestart(); return; }
            LocalRestart();
        }

        public void LocalRestart()
        {
            GameUI.OpenMenus = 0;
            Time.timeScale = 1f;
            SceneManager.LoadScene(SceneManager.GetActiveScene().name);
        }

        // ---------- world ----------

        /// <summary>True when nothing already in the sea comes within <paramref name="gap"/> of a feature this big.</summary>
        static bool OpenWater(Vector3 c, float footprint, float gap)
        {
            foreach (var o in Obstacle.All)
            {
                if (o == null) continue;
                // Measured to the real shape, so long islands don't block a whole stretch of sea.
                if (o.SignedDistance(c) - footprint < gap) return false;
            }
            return true;
        }

        void BuildRoute(Vector3 from, Vector3 dir, float distance)
        {
            if (Tutorial.Active) return;   // open water only: no rocks, reefs, wrecks or islands to learn around
            Vector3 perp = Vector3.Cross(Vector3.up, dir);
            int n = 0;
            for (float d = 260f; d < distance - raidRadius * 0.6f; d += featureSpacing * Random.Range(0.7f, 1.3f), n++)
            {
                // Every third feature sits close to the straight line, so the quick route is a rocky one.
                float lateral = n % 3 == 0 ? Random.Range(-40f, 40f) : Random.Range(-routeHalfWidth, routeHalfWidth);
                Vector3 c = from + dir * d + perp * lateral;
                int kind = Random.Range(0, 3);
                // Keep a hull-length of open water around every feature (earlier routes included), so
                // two features never leave a crack a ship can sail into and wedge.
                float footprint = kind == 0 ? 12f : kind == 1 ? 14f : 30f;
                if (!OpenWater(c, footprint, 35f)) continue;
                switch (kind)
                {
                    case 0:
                        NetWorld.Rock(c, Random.Range(14f, 22f), world);
                        break;
                    case 1:
                        // A reef: rocks packed into one lump, with no pockets between them.
                        int count = Random.Range(3, 6);
                        for (int i = 0; i < count; i++)
                        {
                            Vector2 r = Random.insideUnitCircle * 6f;
                            NetWorld.Rock(c + new Vector3(r.x, 0f, r.y), Random.Range(7f, 12f), world);
                        }
                        break;
                    default:
                        // A gate: two rocks with a gap to thread for a close shave. The clear gap is
                        // about 17-29 m, wide enough for a frigate (10.5 m beam) but close enough to earn XP.
                        float half = Random.Range(17f, 21f);
                        Vector3 across = Quaternion.Euler(0f, Random.Range(-25f, 25f), 0f) * perp;
                        NetWorld.Rock(c + across * half, Random.Range(10f, 13f), world);
                        NetWorld.Rock(c - across * half, Random.Range(10f, 13f), world);
                        break;
                }
            }
            // A wreck or two along the way: a reminder of what the reefs do to careless captains.
            int wrecks = Random.Range(1, 3);
            for (int i = 0; i < wrecks; i++)
            {
                float d = distance * Random.Range(0.2f, 0.8f);
                Vector3 w = from + dir * d + perp * Random.Range(-routeHalfWidth, routeHalfWidth);
                if (OpenWater(w, 22f, 35f)) NetWorld.Wreck(w, world);
            }
            // Islands off to the sides, from small cays to long or chained ones (radius is the bounding circle).
            for (int i = 0; i < 3; i++)
            {
                float d = distance * (i < 2 ? Random.Range(0.25f, 0.75f) : Random.Range(0.1f, 0.9f));
                float radius = Random.value < 0.35f ? Random.Range(28f, 45f) : Random.Range(45f, 95f);
                float side = (i % 2 == 0 ? 1f : -1f) * (Random.Range(320f, 480f) + radius * 0.5f);
                Vector3 at = from + dir * d + perp * side;
                // The bounding circle keeps a wide channel to everything already placed.
                if (OpenWater(at, radius, 45f)) NetWorld.Island(at, radius, world);
            }
            // Patrol posts along the way (none in the tutorial: it gets exactly the enemies it asks for). Their
            // ships come when the crew gets near (UpdatePatrols), paid from the ambient budget.
            if (!gentle && !PlaygroundCalm)
            foreach (float f in new[] { 0.3f, 0.55f, 0.8f })
            {
                Vector3 p = from + dir * (distance * f) + perp * Random.Range(-200f, 200f);
                legs.Add(new PatrolLeg { point = new Vector3(p.x, 0f, p.z), dir = dir });
            }
        }

        /// <summary>Ships around a point in a loose ring, the first at <paramref name="first"/> if given.</summary>
        static Vector3 Ring(Vector3 t, int i, int n, float radius, float turn = 0f)
        {
            float a = (i + 0.5f) / Mathf.Max(1, n) * 360f + turn;
            return t + Quaternion.Euler(0f, a, 0f) * Vector3.forward * radius;
        }

        /// <summary>A target's own ships from its budget (balance pass 5.2): the lead at <paramref name="leadAt"/>,
        /// escorts in a ring. Returns the ships made.</summary>
        List<GameObject> SpawnTargetGroup(Navy navy, float budget, Vector3 t, Vector3 leadAt, bool withLead, ShipSize leadCap,
            float guard, int leadLoot, int escortLoot, float ring)
        {
            var made = new List<GameObject>();
            var sizes = Threat.Fill(navy, budget, withLead, leadCap);
            int escorts = withLead ? sizes.Count - 1 : sizes.Count;
            float turn = Random.Range(0f, 360f);
            for (int i = 0; i < sizes.Count; i++)
            {
                if (!RoomUnderCap) break;
                bool lead = withLead && i == 0;
                Vector3 at = lead ? leadAt : Ring(t, withLead ? i - 1 : i, escorts, ring, turn);
                made.Add(SpawnShip(navy, sizes[i], at, t, guard, lead ? leadLoot : escortLoot, true, target: true));
            }
            return made;
        }

        void SpawnEncounter()
        {
            Vector3 t = TargetPoint;
            // The target's ships come from its budget: how many and how big follow the curve, not the mission.
            float budget = TargetBudget;
            switch (EncounterType)
            {
                case Encounter.Convoy when gentle:
                    // Two ships: one to plunder, one small escort.
                    SpawnShip(Navy.Merchant, ShipSize.Medium, t, t, 140f, 4, true);
                    SpawnShip(EnemyNavy, ShipSize.Small, t + new Vector3(0f, 0f, -90f), t, 160f, 1, true, target: true);
                    break;
                case Encounter.Convoy:
                    // The merchants are the prize (no budget); their escorts are paid for.
                    SpawnShip(Navy.Merchant, ShipSize.Large, t, t, 140f, 4, true);
                    SpawnShip(Navy.Merchant, ShipSize.Medium, t + new Vector3(50f, 0f, 30f), t, 140f, 3, true);
                    SpawnShip(Navy.Merchant, ShipSize.Small, t + new Vector3(-50f, 0f, 20f), t, 140f, 2, true);
                    SpawnTargetGroup(EnemyNavy, budget, t, t + new Vector3(0f, 0f, -90f), true, ShipSize.Large, 160f, 1, 1, 95f);
                    break;
                case Encounter.Fleet when gentle:
                    // The tutorial: two small warships, no merchants. Their loot teaches cargo.
                    SpawnShip(EnemyNavy, ShipSize.Small, t, t, 150f, 2, true, target: true);
                    SpawnShip(EnemyNavy, ShipSize.Small, t + new Vector3(60f, 0f, -70f), t, 150f, 2, true, target: true);
                    break;
                case Encounter.Fleet:
                    // Later on the fleet is led by its nation's great galleon (when the budget runs to one).
                    SpawnTargetGroup(EnemyNavy, budget, t, t, true, ShipSize.Flagship, 150f, 5, 2, 90f);
                    break;
                case Encounter.Treasure:
                {
                    // A fat, fast merchant galleon full of gold, with escorts. It runs.
                    var g = SpawnShip(Navy.Merchant, ShipSize.Flagship, t, t, 420f, 14, true);
                    treasureShip = g.GetComponent<Health>();
                    var gai = g.GetComponent<EnemyShipAI>();
                    gai.engageRange = 500f;
                    SpawnTargetGroup(EnemyNavy, budget, t, t + new Vector3(70f, 0f, -60f), true, ShipSize.Large, 220f, 1, 1, 90f);
                    break;
                }
                case Encounter.Cove:
                {
                    // A ring of rocks and wrecks with smugglers lying in wait among them, and their stash in the middle.
                    for (int i = 0; i < 18; i++)
                    {
                        float a = i / 18f * Mathf.PI * 2f + Random.Range(-0.15f, 0.15f);
                        float r = Random.Range(55f, 170f);
                        NetWorld.Rock(t + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * r, Random.Range(6f, 15f), world);
                    }
                    NetWorld.Wreck(t + new Vector3(30f, 0f, 20f), world);
                    NetWorld.Wreck(t + new Vector3(-40f, 0f, -25f), world);
                    var ambushers = SpawnTargetGroup(EnemyNavy, budget, t, Ring(t, 0, 5, 110f), true, ShipSize.Large, 170f, 2, 2, 110f);
                    foreach (var s in ambushers) s.GetComponent<EnemyShipAI>().tactic = Tactic.Ambush;
                    LootCrate.Scatter(t, 6, 25f);
                    break;
                }
                case Encounter.Leviathan:
                case Encounter.GiantWhale:
                case Encounter.Kraken:
                {
                    var beast = EncounterType == Encounter.Leviathan ? Navy.Leviathan : EncounterType == Encounter.GiantWhale ? Navy.GiantWhale : Navy.Kraken;
                    // The boss is free; it costs no budget and uses no tokens.
                    var m = SpawnShip(beast, ShipSize.Flagship, t, t, 320f, EncounterType == Encounter.Leviathan ? 20 : 22, true);
                    m.GetComponent<EnemyShipAI>().engageRange = 600f;
                    // Navy ships are already fighting it when the pirates arrive (playtest 10): half the budget.
                    if (!PlaygroundCalm) Rivals(m.transform, t, null, budget * 0.5f);
                    break;
                }
                case Encounter.Escort:
                {
                    // A merchant prize taken by another crew, adrift with its captors still guarding it.
                    var go = NetWorld.Enemy(new Vector3(t.x, 0f, t.z), Quaternion.Euler(0f, Random.value * 360f, 0f), Navy.Merchant, ShipSize.Large);
                    go.transform.SetParent(world, true);
                    go.name = "Captured Prize";
                    var ph = go.GetComponent<Health>();
                    // An ally: its hull grows with the enemies' damage, and with the crew that guards it.
                    ph.SetMaxHealth(ph.maxHealth * 1.6f * DmgScale * BalanceConfig.ByCrew(Cfg.allyCrew, CrewN), true);
                    prize = go.AddComponent<TowedPrize>();
                    BossEvents.Send(prize, ph, TowedPrize.EvPrize, null, t);
                    ph.Died += _ => PrizeLost();
                    SpawnTargetGroup(EnemyNavy, budget, t, t + new Vector3(70f, 0f, -50f), true, ShipSize.Large, 150f, 2, 1, 80f);
                    // The rendezvous lies further on, roughly the way the voyage is heading.
                    Vector3 on = Flat(t - lastTargetFrom);
                    on = on.sqrMagnitude > 1f ? on.normalized : Vector3.forward;
                    rendezvous = t + Quaternion.Euler(0f, Random.Range(-40f, 40f), 0f) * on * RendezvousDistance;
                    break;
                }
                case Encounter.GreatWar:
                    PrepareWar();
                    break;
                case Encounter.Tortuga:
                {
                    // The old turtle and its castle, with the first of the navies already closing in.
                    var go = NetWorld.Enemy(new Vector3(t.x, 0f, t.z), Quaternion.Euler(0f, Random.value * 360f, 0f), Navy.Tortuga, ShipSize.Flagship);
                    go.transform.SetParent(world, true);
                    go.name = "Tortuga";
                    var th = go.GetComponent<Health>();
                    th.SetMaxHealth(500f * DmgScale * BalanceConfig.ByCrew(Cfg.allyCrew, CrewN), true);   // was 2600, 1600, then 1000: it should be able to fall
                    tortuga = go.GetComponent<Tortuga>();
                    th.Died += _ => TortugaLost();
                    // Five siege waves, each a quarter of the target budget: this one and four more later.
                    siegeWavesLeft = 4;
                    SpawnBesiegers(t, budget * 0.25f, 260f);
                    break;
                }
                case Encounter.Ghost:
                {
                    // The ghost lead is the "boss" (free); its escorts and the rival navy share the budget.
                    var leadSize = Unl(c => c.FlagshipUnlocked) ? ShipSize.Flagship : Unl(c => c.LargeUnlocked) ? ShipSize.Large : ShipSize.Medium;
                    var lead = SpawnShip(Navy.Ghost, leadSize, t, t, 220f, 6, true);
                    var escorts = SpawnTargetGroup(Navy.Ghost, budget * 0.5f, t, t, false, leadSize > ShipSize.Small ? leadSize - 1 : ShipSize.Small, 220f, 3, 3, 90f);
                    if (!PlaygroundCalm) Rivals(lead.transform, t, escorts.ToArray(), budget * 0.5f);
                    break;
                }
                default:
                    var fort = NetWorld.Fort(t, world);
                    var fh = fort.GetComponent<Health>();
                    // A single structure takes fire from every captain: its hull grows with the crew's damage and size.
                    fh.SetMaxHealth(fh.maxHealth * HullScale * BalanceConfig.ByCrew(Cfg.bossCrew, CrewN), true);
                    fh.outgoingDamageMul = DmgScale;
                    var fg = fort.GetComponent<Fort>();
                    if (fg && Crew)
                    {
                        float k = Crew.AccuracyT;
                        fg.inaccuracyDeg *= Mathf.Lerp(Cfg.spreadMul.x, Cfg.spreadMul.y, k);
                        fg.wildShotChance *= Mathf.Lerp(1f, Cfg.wildVolley.y / Mathf.Max(0.01f, Cfg.wildVolley.x), k);
                    }
                    encounterShips.Add(fh);
                    float fortXp = 200f * Mathf.Pow(XpScale, Cfg.xpExp);
                    fh.Died += _ =>
                    {
                        OnShipSunk();
                        AwardKill(fh, fortXp, "the fort");
                        CheckCleared();
                    };
                    SpawnTargetGroup(EnemyNavy, budget, t, t + new Vector3(0f, 0f, -110f), true, ShipSize.Large, 180f, 1, 1, 105f);
                    break;
            }
        }

        /// <summary>Monster and ghost targets: navy ships already locked in a fight with <paramref name="foe"/>
        /// at the site, from <paramref name="budget"/>. They don't have to be sunk to clear the target. Ghost ships
        /// in <paramref name="hunters"/> turn on the navy ships in return (until a pirate comes close).</summary>
        void Rivals(Transform foe, Vector3 t, GameObject[] hunters, float budget)
        {
            var navy = Threat.PickNavy();
            var sizes = Threat.Fill(navy, Mathf.Max(budget, Threat.Cost(navy, ShipSize.Small)), true, ShipSize.Large, 4);
            for (int i = 0; i < sizes.Count; i++)
            {
                if (!RoomUnderCap) break;
                float a = Random.Range(0f, 360f) + i * (360f / sizes.Count);
                Vector3 p = t + Quaternion.Euler(0f, a, 0f) * Vector3.forward * 110f;
                var go = SpawnShip(navy, sizes[i], p, t, 200f, 2, false, target: true);
                var ai = go.GetComponent<EnemyShipAI>();
                ai.siegeTarget = foe;
                ai.engageRange = 300f;
                if (hunters != null && i < hunters.Length && hunters[i] != null)
                    hunters[i].GetComponent<EnemyShipAI>().siegeTarget = go.transform;
            }
        }

        /// <summary>No reinforcement waves while the pirates fight a sea monster or the ghost fleet:
        /// the enemies are on the way there and at the site, not piling in mid-fight.</summary>
        /// <summary>
        /// Playground only: a sea monster or ghost target comes with no other ships at all (no patrols on the way,
        /// no waves, no rival navies, no avengers after), so the monster can be tested alone.
        /// </summary>
        bool PlaygroundCalm => DebugPanel.Playground
            && EncounterType is Encounter.Ghost or Encounter.Leviathan or Encounter.GiantWhale or Encounter.Kraken;

        bool QuietSite(Captain lead)
        {
            if (PlaygroundCalm) return true;
            if (encounterCleared || lead == null) return false;
            // The war brings its own nations: no packs or pursuers piling in (and over the ship cap) mid-battle.
            if (EncounterType == Encounter.GreatWar && Phase == RunPhase.Raid) return true;
            if (EncounterType is not (Encounter.Ghost or Encounter.Leviathan or Encounter.GiantWhale or Encounter.Kraken)) return false;
            return Ballistics.FlatDistance(lead.transform.position, TargetPoint) < 700f;
        }

        /// <summary>Tutorial: bring the held target's ships in now, a short sail ahead of <paramref name="near"/>.</summary>
        public void ReleaseEncounter(Vector3 near, Vector3 forward)
        {
            if (!encounterHeld) return;
            encounterHeld = false;
            Vector3 f = Flat(forward).sqrMagnitude > 0.01f ? Flat(forward).normalized : Vector3.forward;
            Vector3 p = near + f * 450f;
            TargetPoint = new Vector3(p.x, 0f, p.z);
            lastTargetFrom = near;
            SpawnEncounter();
            UpdateTargetBeacon();
        }

        /// <summary>Tutorial: a harmless practice hulk that sits still and never fires.</summary>
        public Health SpawnDummy(Vector3 pos, Vector3 facing)
        {
            var rot = Quaternion.LookRotation(Flat(facing).sqrMagnitude > 0.01f ? Flat(facing) : Vector3.forward);
            var go = NetWorld.Enemy(new Vector3(pos.x, 0f, pos.z), rot, EnemyNavy, ShipSize.Small);
            go.transform.SetParent(world, true);
            go.name = "Practice Target";
            go.GetComponent<EnemyShipAI>().dummy = true;
            var h = go.GetComponent<Health>();
            h.SetMaxHealth(h.maxHealth * 2.5f, true);   // lasts through swivel and mortar practice
            return h;
        }

        /// <summary>No packs or patrols near a monster or ghost site while it's being fought (any captain's view).</summary>
        bool QuietSiteAny() => QuietSite(LeadCaptain());

        /// <summary>How sharp the gunners are follows the curve (balance pass 4.4; infamy no longer counts):
        /// tighter spread, fewer wild volleys and quicker reloads towards the peak, easing off in the relief.</summary>
        void ApplyShape(EnemyShipAI ai)
        {
            if (Crew == null) return;
            var b = Cfg;
            float k = Crew.AccuracyT;
            ai.inaccuracyDeg *= Mathf.Lerp(b.spreadMul.x, b.spreadMul.y, k);
            ai.wildVolleyChance *= Mathf.Lerp(1f, b.wildVolley.y / Mathf.Max(0.01f, b.wildVolley.x), k);
            float reload = Mathf.Lerp(b.reloadMul.x, b.reloadMul.y, k);
            ai.broadsideReload *= reload;
            ai.swivelReload *= reload;
            ai.mortarReload *= reload;
            ai.chaseReload *= reload;
        }

        /// <summary>Ships sunk this run (a stat for the HUD; it no longer touches any enemy value).</summary>
        void OnShipSunk() => ShipsSunk++;

        /// <param name="ambient">Patrol, pack, pursuer or raider: paid from the ambient budget, refunded when it goes.</param>
        /// <param name="target">One of the target's own ships (paid from the target budget; counted for the overlay).</param>
        GameObject SpawnShip(Navy navy, ShipSize size, Vector3 pos, Vector3 guard, float guardRadius, int loot, bool encounter, bool ambient = false, bool target = false)
        {
            var rot = Quaternion.Euler(0f, Random.value * 360f, 0f);
            // Extra weapons are rolled less often while the crew is learning (sent to clients with the ship).
            float weaponMul = Crew ? Mathf.Lerp(Cfg.extraWeaponMul.x, Cfg.extraWeaponMul.y, Crew.AccuracyT) : 1f;
            var go = NetWorld.Enemy(new Vector3(pos.x, 0f, pos.z), rot, navy, size, encounter, weaponMul);
            go.transform.SetParent(world, true);
            var ai = go.GetComponent<EnemyShipAI>();
            ai.guardPoint = guard;
            ai.guardRadius = guardRadius;
            ai.hasGuardPoint = true;
            ApplyShape(ai);
            var h = go.GetComponent<Health>();
            // Hull follows the crew's damage and damage follows the crew's hull (balance pass 4.1, 4.2), read
            // once now and never changed on a live ship. A boss takes fire from every captain, so it grows with the crew.
            float nationMult = h.maxHealth / Threat.BaseHull(size);
            float hp = HullScale;
            // A monster's hull follows the crew's damage one to one (not to the 0.7 power), so the fight takes about
            // the same time however strong the crew is. 29 Dec run: two Leviathans took 17 and 14 minutes.
            if (Threat.IsMonster(navy))
                hp = Cfg.monsterHullMul * Mathf.Clamp(Crew ? Crew.CrewDn : 1f, 1f, Cfg.monsterScaleMax) * BalanceConfig.ByCrew(Cfg.bossCrew, CrewN);
            float gentleMul = gentle ? 0.6f : 1f;
            if (gentle) { ai.inaccuracyDeg *= 1.8f; ai.broadsideReload *= 1.5f; }
            h.SetMaxHealth(h.maxHealth * hp * gentleMul * HardMul, true);
            h.outgoingDamageMul = DmgScale * HardMul;
            float cost = Threat.Cost(navy, size);
            ai.ThreatCost = cost;
            ai.Ambient = ambient;
            if (ambient) ambientShips[h] = cost;
            else if (target) targetShips[h] = cost;
            if (encounter) encounterShips.Add(h);
            // XP follows how tough the ship really is: its nation's hull and the crew's scaling (balance pass 7.1).
            float xp = Threat.BaseXP(size) * Mathf.Pow(Mathf.Max(0.05f, nationMult * XpScale), Cfg.xpExp);
            if (navy == Navy.Merchant) xp *= 0.7f;
            xp *= 1f + 0.12f * ai.ExtraWeapons;
            string what = Threat.IsMonster(navy) ? $"the {Navies.Style(navy).name}" : $"a {size.ToString().ToLower()} {Navies.Style(navy).name} ship";
            h.Died += _ =>
            {
                OnShipSunk();
                AwardKill(h, xp, what);
                if (loot > 0) LootCrate.Scatter(h.transform.position, loot, 10f);
                if (encounter) CheckCleared();
            };
            return go;
        }


        /// <summary>
        /// A pack of ships turns up a few hundred metres off, as many as the ambient budget allows: a steady
        /// stream of things to sink that never piles up past what the crew can take.
        /// </summary>
        void SpawnWave(Captain lead)
        {
            var navy = Threat.PickNavy();
            bool flock = navy == Navy.Penguin || navy == Navy.Dolphin;
            int most = flock ? 6 : 4;
            // From off to one side or astern, never straight ahead into the route.
            Vector3 back = -Ballistics.Flat(lead.transform.forward);
            Vector3 dir = Quaternion.Euler(0f, Random.Range(-110f, 110f), 0f) * back;
            Vector3 p = lead.transform.position + dir * Random.Range(260f, 340f);
            Vector3 across = Vector3.Cross(Vector3.up, dir);
            var sizes = new List<ShipSize>();
            float room = AmbientBudget - AmbientThreat;
            for (int i = 0; i < most; i++)
            {
                var size = ShipSize.Small;
                float r = Random.value;
                if (!flock && Threat.Unlocked(ShipSize.Large) && r < 0.12f) size = ShipSize.Large;
                else if (Threat.Unlocked(ShipSize.Medium) && r < (flock ? 0.15f : 0.4f)) size = ShipSize.Medium;
                float cost = Threat.Cost(navy, size);
                if (cost > room + 0.001f) { size = ShipSize.Small; cost = Threat.Cost(navy, size); }
                if (cost > room + 0.001f) break;   // the budget is spent: skip, never queue
                sizes.Add(size);
                room -= cost;
            }
            for (int i = 0; i < sizes.Count; i++)
            {
                if (!AmbientRoom(Threat.Cost(navy, sizes[i]))) break;
                var go = SpawnShip(navy, sizes[i], p + across * ((i - (sizes.Count - 1) * 0.5f) * 40f), lead.transform.position, 260f, 1, false, ambient: true);
                go.GetComponent<EnemyShipAI>().engageRange = 450f;
            }
        }

        /// <summary>Beating a target brings avengers: they chase you down, and the haven stays shut until they're sunk.</summary>
        void SpawnPursuers(Captain lead)
        {
            if (lead == null) return;
            int alive = 0;
            foreach (var h in pursuers) if (h != null && !h.IsDead) alive++;
            int room = Mathf.Max(0, maxPursuers - alive);
            if (room == 0) return;
            // As many as the ambient budget allows (pursuers come first when sources fire together), up to three,
            // led by a flagship once the curve has unlocked them.
            var navy = Threat.PickNavy();
            float money = AmbientBudget - AmbientThreat;
            if (money < Threat.Cost(navy, ShipSize.Small) - 0.001f || !RoomUnderCap) return;   // skipped, never queued
            var sizes = gentle ? new List<ShipSize> { ShipSize.Small } : Threat.Fill(navy, money, true, ShipSize.Flagship, 3);
            PursuerName = Random.value < 0.5f ? "bounty hunters" : $"{Navies.Style(navy).name} hunters";
            // They come from astern, out of sight.
            Vector3 back = -Ballistics.Flat(lead.transform.forward);
            if (back.sqrMagnitude < 0.01f) back = Vector3.back;
            Vector3 p = lead.transform.position + Quaternion.Euler(0f, Random.Range(-35f, 35f), 0f) * back.normalized * 340f;
            Vector3 across = Vector3.Cross(Vector3.up, back.normalized);
            for (int i = 0; i < sizes.Count && i < room; i++)
            {
                if (!AmbientRoom(Threat.Cost(navy, sizes[i])) && !(gentle && i == 0)) break;
                var go = SpawnShip(navy, sizes[i], p + across * ((i - (sizes.Count - 1) * 0.5f) * 45f), lead.transform.position, 250f, 1, false, ambient: true);
                go.GetComponent<EnemyShipAI>().engageRange = 5000f;
                pursuers.Add(go.GetComponent<Health>());
            }
            RunLog.Post($"The {PursuerName} are on your tail!", new Color(1f, 0.45f, 0.35f));
            if (HavenOpen) RunLog.Post("Sink them - the haven won't open while they hunt you.", new Color(1f, 0.75f, 0.6f));
        }

        void UpdatePursuers(Captain lead)
        {
            int before = PursuersLeft;
            PursuersLeft = 0;
            NearestPursuer = null;
            float best = float.MaxValue;
            for (int i = pursuers.Count - 1; i >= 0; i--)
            {
                var h = pursuers[i];
                if (h == null || h.IsDead) { pursuers.RemoveAt(i); continue; }
                PursuersLeft++;
                if (lead == null) continue;
                float d = (h.transform.position - lead.transform.position).sqrMagnitude;
                if (d < best) { best = d; NearestPursuer = h.transform; }
            }
            if (before > 0 && PursuersLeft == 0)
                RunLog.Post(HavenOpen ? $"The {PursuerName} are sunk - the haven is open." : $"The {PursuerName} are sunk.", new Color(0.5f, 1f, 0.6f));
        }

        /// <summary>The storm passes and the treasure galleon slips away (its escorts give up too).</summary>
        void TreasureEscapes()
        {
            treasureEscapeAt = -1f;
            if (treasureShip == null || treasureShip.IsDead) return;
            treasureLost = true;
            RunLog.Post("The storm is passing... the treasure galleon has slipped away!", new Color(1f, 0.55f, 0.4f));
            FX.Splash(treasureShip.transform.position, 3f);
            encounterShips.Remove(treasureShip);
            Destroy(treasureShip.gameObject);
            treasureShip = null;
            // The escorts break off and sail home: nothing left here to fight for.
            foreach (var h in encounterShips) if (h != null && !h.IsDead) { FX.Splash(h.transform.position, 2f); Destroy(h.gameObject); }
            encounterShips.Clear();
            CheckCleared();
        }

        /// <summary>Is this one of the current target's ships, and the last one still afloat?</summary>
        public bool IsLastTargetShip(Health h)
        {
            if (h == null || encounterCleared || !encounterShips.Contains(h)) return false;
            if (EncounterType is Encounter.Escort or Encounter.Tortuga) return false;
            foreach (var o in encounterShips) if (o != null && o != h && !o.IsDead) return false;
            return true;
        }

        void CheckCleared()
        {
            if (encounterCleared) return;
            // An escort is only over when the prize is delivered or lost, not when its guards are sunk.
            if (EncounterType == Encounter.Escort && !prizeDelivered && !treasureLost) return;
            if (EncounterType == Encounter.Tortuga && !tortugaSafe && !treasureLost) return;
            if (EncounterType == Encounter.GreatWar && !WarFinished) return;
            foreach (var h in encounterShips) if (h != null && !h.IsDead) return;
            encounterCleared = true;
            MissionsCompleted++;
            if (treasureLost)
            {
                MissionFailed = true;
                MissionFailedReason = EncounterType == Encounter.Escort ? "The prize went down with its cargo"
                    : EncounterType == Encounter.Tortuga ? "Tortuga has fallen" : "The treasure galleon got away";
            }
            nextMissionAt = ChainDone ? -1f : Time.time + nextMissionDelay;
            pursuitAt = PlaygroundCalm ? -1f : Time.time + pursuitDelay;
            if (EncounterType == Encounter.GreatWar) { OnWarWon(); pursuitAt = -1f; nextMissionAt = Time.time + 20f; }   // no avengers: the nations are broken
            RunLog.Post(treasureLost ? (EncounterType == Encounter.Escort ? $"The prize is lost. Mission {Mission} over." : EncounterType == Encounter.Tortuga ? $"Tortuga is lost. Mission {Mission} over." : $"The galleon got away. Mission {Mission} over.") : $"The {EncounterName} is beaten! Mission {Mission} complete.", treasureLost ? new Color(1f, 0.4f, 0.38f) : new Color(0.5f, 1f, 0.6f));

            // The next target lies further on, turning up to 75 degrees either way.
            Vector3 onward = Flat(TargetPoint - lastTargetFrom).normalized;
            if (onward.sqrMagnitude < 0.5f) onward = Vector3.forward;
            nextDir = Quaternion.Euler(0f, Random.Range(-75f, 75f), 0f) * onward;

            if (MissionsCompleted >= havenOpensAfter || ChainDone)
            {
                bool first = !HavenOpen;
                OpenHaven();
                RunLog.Post(ChainDone ? "That was the last target - make for the haven!"
                    : first ? "A haven has opened! Sail in to escape with your trinkets - or keep raiding." : "The haven has moved closer.",
                    new Color(0.5f, 1f, 0.6f));
            }
            else
            {
                int left = TargetsToHaven;
                RunLog.Post($"{(treasureLost ? "Push on." : "Grab the loot and push on.")} {left} more target{(left == 1 ? "" : "s")} until a haven opens.", new Color(0.85f, 0.95f, 1f));
            }
        }

        /// <summary>Host: the escort's objective. Returns true while it sets the objective itself.</summary>
        bool UpdateEscort()
        {
            if (encounterCleared || BetweenMissions) return false;
            if (prize == null || prize.Health == null || prize.Health.IsDead) return false;
            Vector3 at = prize.transform.position;
            if (prize.Hooked && !escortStarted)
            {
                escortStarted = true;
                Phase = RunPhase.Raid;
                TargetPoint = rendezvous;
                UpdateTargetBeacon();
                nextRaidersAt = Time.time + 15f;
                RunLog.Post("The prize is in tow! Bring it to the rendezvous.", new Color(0.5f, 1f, 0.6f));
            }
            if (escortStarted && Time.time >= nextRaidersAt)
            {
                nextRaidersAt = Time.time + 30f;
                SpawnRaiders(at);
            }
            if (!escortStarted && Phase != RunPhase.Raid) return false;   // "Sail to the target" until you're there
            if (!prize.Hooked)
            {
                SetObjective(escortStarted ? "The chain is cut! Sail alongside the prize's bow to hook it again"
                    : "Sail alongside the captured prize's bow to throw it a chain", at, true);
                return true;
            }
            float left = Ballistics.FlatDistance(at, rendezvous);
            if (left < RendezvousRadius) { DeliverPrize(); return false; }
            SetObjective("Tow the prize to the rendezvous", rendezvous, true);
            SetTimer(prize.Cutting01 > 0.05f ? "BOARDERS AT THE CHAIN!" : "RENDEZVOUS", $"{Mathf.CeilToInt(left)} m");
            return true;
        }

        /// <summary>Host: Tortuga's objective. Returns true while it sets the objective itself.</summary>
        bool UpdateTortuga()
        {
            if (encounterCleared || BetweenMissions || tortuga == null || tortuga.Health == null || tortuga.Health.IsDead) return false;
            Vector3 at = tortuga.transform.position;
            if (Phase != RunPhase.Raid) return false;   // "Sail to Tortuga" until you're there
            if (!tortuga.Defending && !tortuga.Diving)
            {
                // It swims on the way the voyage is heading; the pirates escort it.
                Vector3 on = Flat(TargetPoint - lastTargetFrom);
                tortuga.heading = on.sqrMagnitude > 1f ? on.normalized : Ballistics.Flat(tortuga.transform.forward);
                tortuga.BeginDefence(TortugaDefendTime);
                nextSiegeWaveAt = Time.time + 22f;
            }
            if (tortuga.Diving)
            {
                if (!tortugaSafe) TortugaSafe(at);
                return false;
            }
            if (Time.time >= nextSiegeWaveAt && tortuga.SecondsLeft > 15f && siegeWavesLeft > 0)
            {
                nextSiegeWaveAt = Time.time + 24f;
                siegeWavesLeft--;
                SpawnBesiegers(at, TargetBudget * 0.25f, 320f);
            }
            SetObjective("Escort Tortuga until it dives", at, true);
            SetTimer("DIVES IN", $"{Mathf.CeilToInt(tortuga.SecondsLeft)} s");
            return true;
        }

        /// <summary>A squadron that lays siege to Tortuga, coming in from one side: <paramref name="budget"/> of
        /// the target budget (a quarter per wave).</summary>
        void SpawnBesiegers(Vector3 at, float budget, float distance)
        {
            Vector3 from = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward;
            Vector3 p = at + from * distance;
            Vector3 across = Vector3.Cross(Vector3.up, from);
            var navy = Threat.PickNavy();
            var sizes = Threat.Fill(navy, Mathf.Max(budget, Threat.Cost(navy, ShipSize.Small)), true, ShipSize.Large, 5);
            int n = sizes.Count;
            for (int i = 0; i < n; i++)
            {
                if (!RoomUnderCap) break;
                var size = sizes[i];
                var go = SpawnShip(navy, size, p + across * ((i - (n - 1) * 0.5f) * 45f), at, 200f, 1, false, target: true);
                var ai = go.GetComponent<EnemyShipAI>();
                ai.engageRange = 300f;
                if (tortuga) ai.siegeTarget = tortuga.transform;
            }
            RunLog.Post($"The {Navies.Style(navy).name} is laying siege to Tortuga!", new Color(1f, 0.55f, 0.3f));
        }

        void TortugaSafe(Vector3 at)
        {
            tortugaSafe = true;
            RunLog.Post("Tortuga dives to safety! Its keepers leave you their thanks.", new Color(0.5f, 1f, 0.6f));
            LootCrate.Scatter(at, 16 + 2 * Mission, 45f);
            foreach (var c in Captain.All)
            {
                if (c == null || c.IsSunk) continue;
                c.AddXP(220f * Mathf.Pow(XpScale, Cfg.xpExp), "Tortuga saved");
                c.Health.Heal(c.Health.maxHealth);   // the castle's shipwrights patch you up
            }
            CheckCleared();
        }

        void TortugaLost()
        {
            if (tortugaSafe || encounterCleared) return;
            treasureLost = true;
            RunLog.Post("Tortuga has fallen - the old turtle sinks with its castle!", new Color(1f, 0.45f, 0.35f));
            CheckCleared();
        }

        /// <summary>Raiders sent to cut the prize loose: they make for its chain, firing as they come.</summary>
        void SpawnRaiders(Vector3 at)
        {
            Vector3 from = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward;
            Vector3 p = at + from * 300f;
            Vector3 across = Vector3.Cross(Vector3.up, from);
            // Paid from the ambient budget: if it's spent, this wave of raiders is skipped.
            float money = AmbientBudget - AmbientThreat;
            if (money < Threat.Cost(EnemyNavy, ShipSize.Small) - 0.001f || !RoomUnderCap) return;
            var sizes = Threat.Fill(EnemyNavy, money, true, ShipSize.Medium, 3);
            int n = sizes.Count;
            for (int i = 0; i < n; i++)
            {
                var size = sizes[i];
                if (!AmbientRoom(Threat.Cost(EnemyNavy, size))) break;
                var go = SpawnShip(EnemyNavy, size, p + across * ((i - (n - 1) * 0.5f) * 40f), at, 250f, 1, false, ambient: true);
                var ai = go.GetComponent<EnemyShipAI>();
                ai.engageRange = 400f;
                ai.cutTarget = prize.transform;
            }
            RunLog.Post($"{Navies.Style(EnemyNavy).name} raiders are coming to cut the prize loose!", new Color(1f, 0.55f, 0.3f));
        }

        void DeliverPrize()
        {
            prizeDelivered = true;
            Vector3 at = prize.transform.position;
            RunLog.Post("The prize is delivered! Its cargo is yours.", new Color(0.5f, 1f, 0.6f));
            LootCrate.Scatter(at, 12 + 2 * Mission, 20f);
            foreach (var c in Captain.All) if (c != null && !c.IsSunk) c.AddXP(180f * Mathf.Pow(XpScale, Cfg.xpExp), "Prize delivered");
            FX.Splash(at, 2.5f);
            Destroy(prize.gameObject);
            prize = null;
            TargetPoint = rendezvous;
            encounterShips.Clear();   // its old guards don't need sinking any more
            CheckCleared();
        }

        void PrizeLost()
        {
            if (prizeDelivered || encounterCleared) return;
            treasureLost = true;
            RunLog.Post("The prize has gone down with all its cargo!", new Color(1f, 0.45f, 0.35f));
            if (escortStarted) TargetPoint = rendezvous;
            encounterShips.Clear();
            CheckCleared();
        }

        /// <summary>Put the haven off to one side of the target just beaten, away from the next one.</summary>
        void OpenHaven()
        {
            havenSide = Quaternion.Euler(0f, (Random.value < 0.5f ? -1f : 1f) * Random.Range(100f, 150f), 0f) * nextDir;
            HavenPoint = TargetPoint + havenSide * havenDistance;
            HavenPoint = new Vector3(HavenPoint.x, 0f, HavenPoint.z);
            HavenOpen = true;
            BuildHavenProps();
        }

        /// <summary>The island, buoys and beacon of the open haven (every machine builds its own).</summary>
        void BuildHavenProps()
        {
            if (havenBuiltAt == HavenPoint && havenProps) return;
            if (havenProps) Destroy(havenProps.gameObject);
            havenBuiltAt = HavenPoint;
            havenProps = new GameObject("Escape Haven").transform;
            havenProps.SetParent(world, false);
            Vector3 island = HavenPoint + havenSide * (havenRadius + 60f);
            WorldProps.Haven(island, HavenPoint, havenRadius, havenProps);
            WorldProps.Beacon(island, new Color(0.3f, 1f, 0.45f), havenProps);
        }

        void UpdateTargetBeacon()
        {
            if (beaconAt == TargetPoint && targetBeacon) return;
            if (targetBeacon) Destroy(targetBeacon);
            beaconAt = TargetPoint;
            targetBeacon = WorldProps.Beacon(TargetPoint, new Color(1f, 0.75f, 0.25f), world);
        }

        // ---------- multiplayer ----------

        public void NetWrite(System.IO.BinaryWriter w)
        {
            w.Write((byte)Phase); w.Write((short)Mission); w.Write((short)MissionsCompleted);
            w.Write(Objective ?? ""); NetIO.Write(w, ObjectivePoint); w.Write(HasObjectivePoint);
            NetIO.Write(w, TargetPoint); w.Write((byte)EncounterType); w.Write((byte)EnemyNavy);
            w.Write(HavenOpen); NetIO.Write(w, HavenPoint); NetIO.Write(w, havenSide);
            w.Write((short)PursuersLeft); w.Write(PursuerName ?? ""); w.Write(NetId.IdOf(NearestPursuer));
            w.Write((short)ShipsSunk); w.Write(Elapsed); w.Write(BetweenMissions); w.Write((short)CaptainsTotal);
            w.Write(ObjectiveTimerLabel ?? ""); w.Write(ObjectiveTimerValue ?? ""); w.Write(MissionFailed); w.Write(MissionFailedReason ?? "");
            w.Write(WarWon); w.Write((short)EndlessTier);
        }

        /// <summary>Client: take the host's view of the run.</summary>
        public void NetRead(System.IO.BinaryReader r)
        {
            var phase = (RunPhase)r.ReadByte();
            Mission = r.ReadInt16(); MissionsCompleted = r.ReadInt16();
            string objective = r.ReadString(); Vector3 objPoint = NetIO.ReadV3(r); bool hasPoint = r.ReadBoolean();
            TargetPoint = NetIO.ReadV3(r); EncounterType = (Encounter)r.ReadByte(); EnemyNavy = (Navy)r.ReadByte();
            HavenOpen = r.ReadBoolean(); HavenPoint = NetIO.ReadV3(r); havenSide = NetIO.ReadV3(r);
            PursuersLeft = r.ReadInt16(); PursuerName = r.ReadString(); netNearestPursuer = r.ReadInt32();
            ShipsSunk = r.ReadInt16(); netElapsed = r.ReadSingle(); netBetween = r.ReadBoolean(); CaptainsTotal = r.ReadInt16();
            SetObjective(objective, objPoint, hasPoint);
            ObjectiveTimerLabel = r.ReadString(); ObjectiveTimerValue = r.ReadString(); MissionFailed = r.ReadBoolean(); MissionFailedReason = r.ReadString();
            bool warWon = r.ReadBoolean(); EndlessTier = r.ReadInt16();
            if (warWon && !WarWon) ClientWarWon();
            var np = NetId.Get(netNearestPursuer);
            NearestPursuer = np ? np.transform : null;

            // Leaving the haven comes with the Sail message, the end with the Results message.
            // Backstop: if the host is at sea and we're still in the haven, the Sail message never took effect here
            // (lost, or it failed part way). Sail anyway, from where we are, toward the first target.
            if (Phase == RunPhase.Haven && (phase == RunPhase.Outbound || phase == RunPhase.Raid))
            {
                Debug.LogWarning("[Net] the host is at sea but we're still in the haven: sailing without the Sail message");
                var me = Captain.Local;
                Vector3 from = me ? me.transform.position : Vector3.zero;
                ClientSailed(Ballistics.Flat(TargetPoint - from), from, StartEntry.Normal);
            }
            bool ended = Phase == RunPhase.Won || Phase == RunPhase.Lost;
            if (Phase != RunPhase.Haven && !ended && (phase == RunPhase.Outbound || phase == RunPhase.Raid)) Phase = phase;
            if (Phase != RunPhase.Haven && world)
            {
                UpdateTargetBeacon();
                if (HavenOpen) BuildHavenProps();
            }
        }

        public void NetWriteResults(System.IO.BinaryWriter w)
        {
            w.Write((byte)Phase); w.Write((short)CaptainsReturned); w.Write(CargoDelivered); w.Write((short)TrinketsEarned);
            w.Write(string.Join(",", TrinketsFound)); w.Write(string.Join(",", TrinketsBroken));
            w.Write(BreakChanceApplied); w.Write(EffortSaving);
        }

        /// <summary>Client: the run is over. The trinkets found are this player's to keep too.</summary>
        public void NetReadResults(System.IO.BinaryReader r)
        {
            var phase = (RunPhase)r.ReadByte();
            CaptainsReturned = r.ReadInt16(); CargoDelivered = r.ReadInt32(); TrinketsEarned = r.ReadInt16();
            string found = r.ReadString(), broken = r.ReadString();
            BreakChanceApplied = r.ReadSingle(); EffortSaving = r.ReadSingle();
            TrinketsFound.Clear(); TrinketsBroken.Clear();
            if (found.Length > 0) TrinketsFound.AddRange(found.Split(','));
            if (broken.Length > 0) TrinketsBroken.AddRange(broken.Split(','));
            foreach (var id in TrinketsFound) Trinkets.Add(id);
            // The host closes its picker in End; a crewmate mid-pick must not keep theirs over the results.
            UpgradeDirector.Instance?.StopRun();
            if (Phase != RunPhase.Won && Phase != RunPhase.Lost)
            {
                GameUI.OpenMenus++;
                Haul = phase == RunPhase.Won ? Hold.Open(CargoDelivered) : null;   // each crewmate opens their own hold
            }
            Phase = phase;
        }

        /// <summary>The killer gets the full XP; the rest of the crew gets a share, so nobody falls far behind.</summary>
        void AwardKill(Health victim, float xp, string what)
        {
            var killer = victim.LastAttacker ? victim.LastAttacker.GetComponent<Captain>() : null;
            foreach (var c in Captain.All)
            {
                if (c.IsSunk) continue;
                if (c == killer)
                {
                    c.Kills++;
                    c.NoteKills();
                    c.AddXP(xp * c.loadout.killXpMul * c.StreakXpMul, c.Streak >= 2 ? $"Sank {what}  (streak x{c.Streak})" : $"Sank {what}");
                    int plunder = c.StreakCargo;
                    if (plunder > 0)
                    {
                        int took = c.AddCargo(plunder);
                        if (took > 0) RunLog.PostFor(c, $"+{took} streak plunder", new Color(1f, 0.85f, 0.35f));
                    }
                    if (c.loadout.healOnKill > 0f) c.Health.Heal(c.Health.maxHealth * c.loadout.healOnKill);
                }
                else c.AddXP(xp * (killer ? 0.3f : 0.5f) * c.loadout.killXpMul, killer ? "Crew share" : $"{what} sunk");
            }
        }

        // ---------- helpers ----------

        /// <summary>The captain the objective follows: the local player while afloat, else anyone afloat.</summary>
        Captain LeadCaptain()
        {
            Captain any = null;
            foreach (var c in Captain.All)
            {
                if (c.IsSunk || returned.Contains(c)) continue;
                if (c.IsLocal) return c;
                any ??= c;
            }
            return any;
        }

        void SetObjective(string text, Vector3 point, bool showPoint)
        {
            Objective = text;
            ObjectivePoint = point;
            HasObjectivePoint = showPoint;
            ObjectiveTimerLabel = ""; ObjectiveTimerValue = "";   // a timed objective sets its own right after
        }

        void SetTimer(string label, string value) { ObjectiveTimerLabel = label; ObjectiveTimerValue = value; }

        static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }
    }
}
