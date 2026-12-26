using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Naval
{
    public enum RunPhase { Haven, Outbound, Raid, Won, Lost }
    public enum Encounter { Convoy, Fleet, Fort, Treasure, Cove, Ghost, Leviathan, GiantWhale, Kraken, Escort, Tortuga }

    /// <summary>
    /// Runs one voyage: pick trinkets at the start, then sail from target to target (merchant convoy,
    /// navy fleet or fort), each one further out. There is no going back. After a few targets a haven
    /// opens near the last one beaten: sail into it to escape with what you found, or keep raiding.
    /// Every captain who escapes improves the odds the trinkets survive; if every captain sinks,
    /// half the trinkets found this run are lost with the ships.
    /// Game rules only run on the authority (the host, in multiplayer).
    /// </summary>
    public class RunDirector : MonoBehaviour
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
        [Tooltip("Seconds between packs of enemy ships turning up near you.")]
        public float waveInterval = 40f;
        [Tooltip("No new packs while this many enemy ships are afloat.")]
        public int maxEnemiesAlive = 18;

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
        const float TortugaDefendTime = 110f;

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
            _ => Navies.Style(EnemyNavy).name + " fort",
        };

        void Awake()
        {
            Instance = this;
            killsForFullInfamy = Mathf.Min(killsForFullInfamy, 45);   // patch 3: gunners sharpen faster as you sink ships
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

            float distance = targetDistance;
            if (Trinkets.IsEquipped("compass")) distance *= 0.85f;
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

            StartMission(Vector3.zero, dir, distance);
            runStart = Time.time;
            nextWaveAt = runStart + waveInterval;
            if (UpgradeDirector.Instance) UpgradeDirector.Instance.Running = true;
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

        /// <summary>Playground: which mission the voyage is on (bigger escorts, flagships from 3).</summary>
        public void PlaygroundSetMission(int mission) { if (Net.IsAuthority) Mission = Mathf.Max(1, mission); }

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

        /// <summary>Lay out a route from <paramref name="from"/> and put a new target at the end of it.</summary>
        void StartMission(Vector3 from, Vector3 dir, float distance)
        {
            lastTargetFrom = from;
            TargetPoint = from + dir * distance;
            // Ghost fleets only from the second target on.
            EncounterType = forcedEncounter >= 0 ? (Encounter)forcedEncounter : (Encounter)Random.Range(0, Mission >= 2 ? 6 : 5);
            // Escorts: now and then the target is a prize to tow home.
            // ...and now and then Tortuga needs defending.
            if (forcedEncounter < 0 && Mission >= 2)
            {
                float roll = Random.value;
                if (roll < 0.18f) EncounterType = Encounter.Escort;
                else if (roll < 0.32f) EncounterType = Encounter.Tortuga;
            }
            // Sea monsters: a rare boss (the Leviathan, the giant whale or the kraken), only deep into a voyage.
            if (forcedEncounter < 0 && Mission >= 3 && Random.value < 0.25f)
                EncounterType = new[] { Encounter.Leviathan, Encounter.GiantWhale, Encounter.Kraken }[Random.Range(0, 3)];
            EnemyNavy = forcedNavy >= 0 ? (Navy)forcedNavy : Navies.Warlike[Random.Range(0, Navies.Warlike.Length)];
            encounterShips.Clear();
            encounterCleared = false;
            treasureShip = null; treasureEscapeAt = -1f; treasureLost = false;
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
                SetObjective("Target beaten! Grab the loot - next target coming up", TargetPoint, true);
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
                    SetObjective($"Sink the treasure galleon before the storm passes: {Mathf.CeilToInt(left)} s",
                        treasureShip && !treasureShip.IsDead ? treasureShip.transform.position : TargetPoint, true);
                    return;
                }
            }
            if (EncounterType == Encounter.Escort && UpdateEscort()) return;
            if (EncounterType == Encounter.Tortuga && UpdateTortuga()) return;
            // No spoilers: until someone is in range it's just "the target"; the real job shows on arrival.
            string what = Phase != RunPhase.Raid ? "Sail to the target" : EncounterType switch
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

            if (escaped)
            {
                // Everyone home: every trinket survives. Each crewmate lost adds to the chance each one
                // breaks, on a curve set by the share of the crew lost (in a crew of four: one lost 10%,
                // two 25%, three 35%), so a crew of two that loses one has the same odds as four losing two.
                float breakChance = BreakChance(CaptainsTotal - CaptainsReturned, CaptainsTotal);
                foreach (var id in ids)
                {
                    if (Random.value < breakChance) TrinketsBroken.Add(id);
                    else { TrinketsFound.Add(id); Trinkets.Add(id); }
                }
            }
            else
            {
                // Everyone sank: half of what was found goes down with the ships.
                int broken = Mathf.CeilToInt(ids.Count * 0.5f);
                for (int i = 0; i < ids.Count; i++)
                {
                    if (i < broken) TrinketsBroken.Add(ids[i]);
                    else { TrinketsFound.Add(ids[i]); Trinkets.Add(ids[i]); }
                }
            }
            GameUI.OpenMenus++;
            SetObjective(escaped ? "Escaped!" : "All hands lost", HavenPoint, false);
            if (Net.IsServing) NetSession.Instance.HostResults();
        }

        /// <summary>Chance each trinket found breaks when <paramref name="lost"/> of <paramref name="crew"/> captains sank
        /// but the rest escaped: 0 with nobody lost, then 10% / 25% / 35% at a quarter / half / three
        /// quarters of the crew lost (straight lines between).</summary>
        public static float BreakChance(int lost, int crew)
        {
            if (lost <= 0 || crew <= 0) return 0f;
            float f = Mathf.Clamp01(lost / (float)crew);
            if (f <= 0.25f) return Mathf.Lerp(0f, 0.10f, f / 0.25f);
            if (f <= 0.5f) return Mathf.Lerp(0.10f, 0.25f, (f - 0.25f) / 0.25f);
            if (f <= 0.75f) return Mathf.Lerp(0.25f, 0.35f, (f - 0.5f) / 0.25f);
            return Mathf.Lerp(0.35f, 0.45f, (f - 0.75f) / 0.25f);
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
            // Patrols along the way (none in the tutorial: it gets exactly the enemies it asks for).
            if (!gentle && !PlaygroundCalm)
            foreach (float f in new[] { 0.3f, 0.55f, 0.8f })
            {
                var navy = Navies.Warlike[Random.Range(0, Navies.Warlike.Length)];
                Vector3 p = from + dir * (distance * f) + perp * Random.Range(-200f, 200f);
                SpawnShip(navy, ShipSize.Small, p + perp * 30f, p, 220f, 1, false);
                SpawnShip(navy, Random.value < 0.5f ? ShipSize.Small : ShipSize.Medium, p - perp * 30f, p, 220f, 1, false);
                if (Random.value < 0.5f || Mission >= 2) SpawnShip(navy, ShipSize.Small, p + dir * 40f, p, 220f, 1, false);
            }
        }

        void SpawnEncounter()
        {
            Vector3 t = TargetPoint;
            // Later missions bring bigger escorts.
            ShipSize escort = Mission >= 3 ? ShipSize.Large : Mission == 2 ? ShipSize.Medium : ShipSize.Small;
            switch (EncounterType)
            {
                case Encounter.Convoy when gentle:
                    // Two ships: one to plunder, one small escort.
                    SpawnShip(Navy.Merchant, ShipSize.Medium, t, t, 140f, 4, true);
                    SpawnShip(EnemyNavy, ShipSize.Small, t + new Vector3(0f, 0f, -90f), t, 160f, 1, true);
                    break;
                case Encounter.Convoy:
                    SpawnShip(Navy.Merchant, ShipSize.Large, t, t, 140f, 4, true);
                    SpawnShip(Navy.Merchant, ShipSize.Medium, t + new Vector3(50f, 0f, 30f), t, 140f, 3, true);
                    SpawnShip(Navy.Merchant, ShipSize.Small, t + new Vector3(-50f, 0f, 20f), t, 140f, 2, true);
                    SpawnShip(EnemyNavy, escort, t + new Vector3(0f, 0f, -90f), t, 160f, 1, true);
                    SpawnShip(EnemyNavy, ShipSize.Medium, t + new Vector3(80f, 0f, -60f), t, 160f, 1, true);
                    SpawnShip(EnemyNavy, ShipSize.Small, t + new Vector3(-80f, 0f, -60f), t, 160f, 1, true);
                    break;
                case Encounter.Fleet:
                    // Later on the fleet is led by its nation's great galleon.
                    SpawnShip(EnemyNavy, Mission >= 4 || (Mission >= 3 && Random.value < 0.5f) ? ShipSize.Flagship : ShipSize.Large, t, t, 150f, 5, true);
                    SpawnShip(EnemyNavy, ShipSize.Medium, t + new Vector3(70f, 0f, -40f), t, 150f, 2, true);
                    SpawnShip(EnemyNavy, ShipSize.Medium, t + new Vector3(-70f, 0f, -40f), t, 150f, 2, true);
                    SpawnShip(EnemyNavy, ShipSize.Small, t + new Vector3(0f, 0f, -110f), t, 150f, 1, true);
                    if (Mission >= 2) SpawnShip(EnemyNavy, ShipSize.Small, t + new Vector3(0f, 0f, 110f), t, 150f, 1, true);
                    break;
                case Encounter.Treasure:
                {
                    // A fat, fast merchant galleon full of gold, with a pair of escorts. It runs.
                    var g = SpawnShip(Navy.Merchant, ShipSize.Flagship, t, t, 420f, 14, true);
                    treasureShip = g.GetComponent<Health>();
                    var gai = g.GetComponent<EnemyShipAI>();
                    gai.engageRange = 500f;
                    SpawnShip(EnemyNavy, escort, t + new Vector3(70f, 0f, -60f), t, 220f, 1, true);
                    SpawnShip(EnemyNavy, ShipSize.Medium, t + new Vector3(-70f, 0f, -60f), t, 220f, 1, true);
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
                    int n = Mission >= 3 ? 5 : 4;
                    for (int i = 0; i < n; i++)
                    {
                        float a = (i + 0.5f) / n * Mathf.PI * 2f;
                        var s = SpawnShip(EnemyNavy, i == 0 ? escort : ShipSize.Small, t + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 110f, t, 170f, 2, true);
                        s.GetComponent<EnemyShipAI>().tactic = Tactic.Ambush;
                    }
                    LootCrate.Scatter(t, 6, 25f);
                    break;
                }
                case Encounter.Leviathan:
                case Encounter.GiantWhale:
                case Encounter.Kraken:
                {
                    var beast = EncounterType == Encounter.Leviathan ? Navy.Leviathan : EncounterType == Encounter.GiantWhale ? Navy.GiantWhale : Navy.Kraken;
                    var m = SpawnShip(beast, ShipSize.Flagship, t, t, 320f, EncounterType == Encounter.Leviathan ? 20 : 22, true);
                    m.GetComponent<EnemyShipAI>().engageRange = 600f;
                    // Two navy ships are already fighting it when the pirates arrive (playtest 10).
                    if (!PlaygroundCalm) Rivals(m.transform, t, null);
                    break;
                }
                case Encounter.Escort:
                {
                    // A merchant prize taken by another crew, adrift with its captors still guarding it.
                    var go = NetWorld.Enemy(new Vector3(t.x, 0f, t.z), Quaternion.Euler(0f, Random.value * 360f, 0f), Navy.Merchant, ShipSize.Large);
                    go.transform.SetParent(world, true);
                    go.name = "Captured Prize";
                    var ph = go.GetComponent<Health>();
                    ph.SetMaxHealth(ph.maxHealth * 1.6f * Toughness, true);
                    prize = go.AddComponent<TowedPrize>();
                    BossEvents.Send(prize, ph, TowedPrize.EvPrize, null, t);
                    ph.Died += _ => PrizeLost();
                    SpawnShip(EnemyNavy, escort, t + new Vector3(70f, 0f, -50f), t, 150f, 2, true);
                    SpawnShip(EnemyNavy, ShipSize.Small, t + new Vector3(-70f, 0f, -40f), t, 150f, 1, true);
                    // The rendezvous lies further on, roughly the way the voyage is heading.
                    Vector3 on = Flat(t - lastTargetFrom);
                    on = on.sqrMagnitude > 1f ? on.normalized : Vector3.forward;
                    rendezvous = t + Quaternion.Euler(0f, Random.Range(-40f, 40f), 0f) * on * RendezvousDistance;
                    break;
                }
                case Encounter.Tortuga:
                {
                    // The old turtle and its castle, with the first of the navies already closing in.
                    var go = NetWorld.Enemy(new Vector3(t.x, 0f, t.z), Quaternion.Euler(0f, Random.value * 360f, 0f), Navy.Tortuga, ShipSize.Flagship);
                    go.transform.SetParent(world, true);
                    go.name = "Tortuga";
                    var th = go.GetComponent<Health>();
                    th.SetMaxHealth(2600f * Toughness, true);
                    tortuga = go.GetComponent<Tortuga>();
                    th.Died += _ => TortugaLost();
                    SpawnBesiegers(t, Mission >= 3 ? 4 : 3, 260f);
                    break;
                }
                case Encounter.Ghost:
                {
                    var lead = SpawnShip(Navy.Ghost, Mission >= 3 ? ShipSize.Flagship : ShipSize.Large, t, t, 220f, 6, true);
                    var g1 = SpawnShip(Navy.Ghost, ShipSize.Medium, t + new Vector3(80f, 0f, -50f), t, 220f, 3, true);
                    var g2 = SpawnShip(Navy.Ghost, ShipSize.Medium, t + new Vector3(-80f, 0f, -50f), t, 220f, 3, true);
                    if (!PlaygroundCalm) Rivals(lead.transform, t, new[] { g1, g2 });
                    break;
                }
                default:
                    var fort = NetWorld.Fort(t, world);
                    var fh = fort.GetComponent<Health>();
                    fh.SetMaxHealth(fh.maxHealth * Toughness * InfamyHealth, true);
                    var fg = fort.GetComponent<Fort>();
                    if (fg) { fg.inaccuracyDeg *= Mathf.Lerp(1f, 0.45f, Infamy01); fg.wildShotChance = Mathf.Lerp(fg.wildShotChance, 0.08f, Infamy01); }
                    encounterShips.Add(fh);
                    fh.Died += _ =>
                    {
                        OnShipSunk();
                        AwardKill(fh, 200f * Toughness, "the fort");
                        CheckCleared();
                    };
                    SpawnShip(EnemyNavy, escort, t + new Vector3(0f, 0f, -110f), t, 180f, 1, true);
                    SpawnShip(EnemyNavy, ShipSize.Small, t + new Vector3(90f, 0f, -80f), t, 180f, 1, true);
                    break;
            }
        }

        /// <summary>Monster and ghost targets: two navy ships already locked in a fight with <paramref name="foe"/>
        /// at the site. They don't have to be sunk to clear the target. Ghost ships in <paramref name="hunters"/>
        /// turn on the navy ships in return (until a pirate comes close).</summary>
        void Rivals(Transform foe, Vector3 t, GameObject[] hunters)
        {
            var navy = Navies.Warlike[Random.Range(0, Navies.Warlike.Length)];
            var sizes = new[] { Mission >= 3 ? ShipSize.Large : ShipSize.Medium, ShipSize.Medium };
            for (int i = 0; i < 2; i++)
            {
                float a = Random.Range(0f, 360f) + i * 180f;
                Vector3 p = t + Quaternion.Euler(0f, a, 0f) * Vector3.forward * 110f;
                var go = SpawnShip(navy, sizes[i], p, t, 200f, 2, false);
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
            var go = NetWorld.Enemy(new Vector3(pos.x, 0f, pos.z), rot, Navy.Merchant, ShipSize.Small);
            go.transform.SetParent(world, true);
            go.name = "Practice Target";
            go.GetComponent<EnemyShipAI>().dummy = true;
            var h = go.GetComponent<Health>();
            h.SetMaxHealth(h.maxHealth * 2.5f, true);   // lasts through swivel and mortar practice
            return h;
        }

        /// <summary>Enemy health and XP multiplier for the current mission.</summary>
        float Toughness => 1f + 0.2f * (Mission - 1);

        [Header("Infamy")]
        [Tooltip("Every ship sunk makes the navies send tougher ships: this much extra health per kill.")]
        public float healthPerKill = 0.02f;
        [Tooltip("Kills at which infamy is full: the most health, the best gunners.")]
        public int killsForFullInfamy = 45;

        /// <summary>0..1: how hard the navies are trying, from the ships sunk this run.</summary>
        public float Infamy01 => Mathf.Clamp01(ShipsSunk / (float)Mathf.Max(1, killsForFullInfamy));

        /// <summary>Extra health for ships that spawn now (up to +120% at full infamy).</summary>
        float InfamyHealth => 1f + Mathf.Min(ShipsSunk, killsForFullInfamy) * healthPerKill;

        /// <summary>Sharper gunners as infamy grows: tighter spread, fewer wild volleys, quicker reloads.</summary>
        void ApplyInfamy(EnemyShipAI ai)
        {
            float f = Infamy01;
            ai.inaccuracyDeg *= Mathf.Lerp(1f, 0.45f, f);
            ai.wildVolleyChance = Mathf.Lerp(ai.wildVolleyChance, 0.08f, f);
            ai.broadsideReload *= Mathf.Lerp(1f, 0.75f, f);
            ai.swivelReload *= Mathf.Lerp(1f, 0.75f, f);
            ai.mortarReload *= Mathf.Lerp(1f, 0.7f, f);
            ai.chaseReload *= Mathf.Lerp(1f, 0.75f, f);
        }

        void OnShipSunk()
        {
            ShipsSunk++;
            int tier = killsForFullInfamy / 4;
            if (tier > 0 && ShipsSunk % tier == 0 && ShipsSunk <= killsForFullInfamy)
            {
                string msg = ShipsSunk >= killsForFullInfamy
                    ? "Your infamy is legend: the navies send their finest crews."
                    : "Your infamy grows: the navies send tougher ships and sharper gunners.";
                RunLog.Post(msg, new Color(1f, 0.55f, 0.3f));
            }
        }

        GameObject SpawnShip(Navy navy, ShipSize size, Vector3 pos, Vector3 guard, float guardRadius, int loot, bool encounter)
        {
            var rot = Quaternion.Euler(0f, Random.value * 360f, 0f);
            var go = NetWorld.Enemy(new Vector3(pos.x, 0f, pos.z), rot, navy, size, encounter);
            go.transform.SetParent(world, true);
            var ai = go.GetComponent<EnemyShipAI>();
            ai.guardPoint = guard;
            ai.guardRadius = guardRadius;
            ai.hasGuardPoint = true;
            ApplyInfamy(ai);
            var h = go.GetComponent<Health>();
            float hp = Toughness * InfamyHealth;
            if (gentle) { hp *= 0.6f; ai.inaccuracyDeg *= 1.8f; ai.broadsideReload *= 1.5f; }
            h.SetMaxHealth(h.maxHealth * hp, true);
            if (encounter) encounterShips.Add(h);
            // Tougher ships are worth more: XP follows the hull they spawn with (mission and infamy) and
            // how many guns they carry, so late-game kills keep levels coming.
            float xp = size switch { ShipSize.Small => 50f, ShipSize.Medium => 95f, ShipSize.Large => 170f, _ => 420f };
            if (navy == Navy.Merchant) xp *= 0.7f;
            xp *= hp / (gentle ? 0.6f : 1f);
            xp *= 1f + 0.12f * ai.ExtraWeapons;
            string what = $"a {size.ToString().ToLower()} {Navies.Style(navy).name} ship";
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
        /// A pack of ships turns up a few hundred metres off, and the packs grow as the run goes on:
        /// a steady stream of things to sink.
        /// </summary>
        void SpawnWave(Captain lead)
        {
            int alive = 0;
            foreach (var h in Health.All) if (h != null && !h.IsDead && h.team != 0) alive++;
            if (alive >= maxEnemiesAlive) return;

            float minutes = Elapsed / 60f;
            // Waves grow every 3 minutes (was 2): by minute 4 the old curve brought more hull than a sloop can sink.
            int count = Mathf.Min(1 + Mathf.FloorToInt(minutes / 3f) + Random.Range(0, 2), 4);
            count = Mathf.Min(count, maxEnemiesAlive - alive);
            float mediumChance = Mathf.Clamp01(minutes / 10f);

            var navy = Navies.Warlike[Random.Range(0, Navies.Warlike.Length)];
            // Penguins and dolphins come in flocks and pods; smaller ships, but more of them.
            if (navy == Navy.Penguin || navy == Navy.Dolphin) { count = Mathf.Min(count + 2, maxEnemiesAlive - alive + 1); mediumChance *= 0.4f; }
            // From off to one side or astern, never straight ahead into the route.
            Vector3 back = -Ballistics.Flat(lead.transform.forward);
            Vector3 dir = Quaternion.Euler(0f, Random.Range(-110f, 110f), 0f) * back;
            Vector3 p = lead.transform.position + dir * Random.Range(260f, 340f);
            Vector3 across = Vector3.Cross(Vector3.up, dir);
            for (int i = 0; i < count; i++)
            {
                var size = Random.value < mediumChance ? ShipSize.Medium : ShipSize.Small;
                var go = SpawnShip(navy, size, p + across * ((i - (count - 1) * 0.5f) * 40f), lead.transform.position, 260f, 1, false);
                go.GetComponent<EnemyShipAI>().engageRange = 450f;
            }
        }

        /// <summary>Beating a target brings avengers: they chase you down, and the haven stays shut until they're sunk.</summary>
        void SpawnPursuers(Captain lead)
        {
            if (lead == null) return;
            int alive = 0;
            foreach (var h in pursuers) if (h != null && !h.IsDead) alive++;
            var sizes = new List<ShipSize>();
            int m = MissionsCompleted;
            if (gentle) sizes.Add(ShipSize.Small);
            else if (m <= 1) { sizes.Add(ShipSize.Small); sizes.Add(ShipSize.Small); }
            else if (m == 2) { sizes.Add(ShipSize.Small); sizes.Add(ShipSize.Medium); }
            else { sizes.Add(ShipSize.Medium); sizes.Add(ShipSize.Medium); if (m >= 4) sizes.Add(m >= 6 && Random.value < 0.35f ? ShipSize.Flagship : ShipSize.Large); }
            int room = Mathf.Max(0, maxPursuers - alive);
            if (room == 0) return;

            var navy = Navies.Warlike[Random.Range(0, Navies.Warlike.Length)];
            PursuerName = Random.value < 0.5f ? "bounty hunters" : $"{Navies.Style(navy).name} hunters";
            // They come from astern, out of sight.
            Vector3 back = -Ballistics.Flat(lead.transform.forward);
            if (back.sqrMagnitude < 0.01f) back = Vector3.back;
            Vector3 p = lead.transform.position + Quaternion.Euler(0f, Random.Range(-35f, 35f), 0f) * back.normalized * 340f;
            Vector3 across = Vector3.Cross(Vector3.up, back.normalized);
            for (int i = 0; i < sizes.Count && i < room; i++)
            {
                var go = SpawnShip(navy, sizes[i], p + across * ((i - (sizes.Count - 1) * 0.5f) * 45f), lead.transform.position, 250f, 1, false);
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

        void CheckCleared()
        {
            if (encounterCleared) return;
            // An escort is only over when the prize is delivered or lost, not when its guards are sunk.
            if (EncounterType == Encounter.Escort && !prizeDelivered && !treasureLost) return;
            if (EncounterType == Encounter.Tortuga && !tortugaSafe && !treasureLost) return;
            foreach (var h in encounterShips) if (h != null && !h.IsDead) return;
            encounterCleared = true;
            MissionsCompleted++;
            nextMissionAt = ChainDone ? -1f : Time.time + nextMissionDelay;
            pursuitAt = PlaygroundCalm ? -1f : Time.time + pursuitDelay;
            RunLog.Post(treasureLost ? (EncounterType == Encounter.Escort ? $"The prize is lost. Mission {Mission} over." : EncounterType == Encounter.Tortuga ? $"Tortuga is lost. Mission {Mission} over." : $"The galleon got away. Mission {Mission} over.") : $"The {EncounterName} is beaten! Mission {Mission} complete.", new Color(0.5f, 1f, 0.6f));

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
                RunLog.Post($"Grab the loot and push on. {left} more target{(left == 1 ? "" : "s")} until a haven opens.", new Color(0.85f, 0.95f, 1f));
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
            string warn = prize.Cutting01 > 0.05f ? "  BOARDERS AT THE CHAIN!" : "";
            SetObjective($"Tow the prize to the rendezvous: {Mathf.CeilToInt(left)} m, prize hull {Mathf.RoundToInt(prize.Health.Normalized * 100f)}%{warn}", rendezvous, true);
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
            if (Time.time >= nextSiegeWaveAt && tortuga.SecondsLeft > 15f)
            {
                nextSiegeWaveAt = Time.time + 24f;
                SpawnBesiegers(at, Mission >= 3 ? 3 : 2, 320f);
            }
            SetObjective($"Escort Tortuga until it dives: {Mathf.CeilToInt(tortuga.SecondsLeft)} s, Tortuga hull {Mathf.RoundToInt(tortuga.Health.Normalized * 100f)}%", at, true);
            return true;
        }

        /// <summary>A squadron that lays siege to Tortuga, coming in from one side.</summary>
        void SpawnBesiegers(Vector3 at, int n, float distance)
        {
            Vector3 from = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward;
            Vector3 p = at + from * distance;
            Vector3 across = Vector3.Cross(Vector3.up, from);
            var navy = Navies.Warlike[Random.Range(0, Navies.Warlike.Length)];
            for (int i = 0; i < n; i++)
            {
                var size = i == 0 && Mission >= 3 ? ShipSize.Large : i == 0 ? ShipSize.Medium : ShipSize.Small;
                var go = SpawnShip(navy, size, p + across * ((i - (n - 1) * 0.5f) * 45f), at, 200f, 1, false);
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
                c.AddXP(220f * Toughness, "Tortuga saved");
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
            int n = Mission >= 3 ? 3 : 2;
            for (int i = 0; i < n; i++)
            {
                var size = i == 0 && Mission >= 3 ? ShipSize.Medium : ShipSize.Small;
                var go = SpawnShip(EnemyNavy, size, p + across * ((i - (n - 1) * 0.5f) * 40f), at, 250f, 1, false);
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
            foreach (var c in Captain.All) if (c != null && !c.IsSunk) c.AddXP(180f * Toughness, "Prize delivered");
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
            var np = NetId.Get(netNearestPursuer);
            NearestPursuer = np ? np.transform : null;

            // Leaving the haven comes with the Sail message, the end with the Results message.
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
        }

        /// <summary>Client: the run is over. The trinkets found are this player's to keep too.</summary>
        public void NetReadResults(System.IO.BinaryReader r)
        {
            var phase = (RunPhase)r.ReadByte();
            CaptainsReturned = r.ReadInt16(); CargoDelivered = r.ReadInt32(); TrinketsEarned = r.ReadInt16();
            string found = r.ReadString(), broken = r.ReadString();
            TrinketsFound.Clear(); TrinketsBroken.Clear();
            if (found.Length > 0) TrinketsFound.AddRange(found.Split(','));
            if (broken.Length > 0) TrinketsBroken.AddRange(broken.Split(','));
            foreach (var id in TrinketsFound) Trinkets.Add(id);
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
                    c.AddXP(xp * c.loadout.killXpMul, $"Sank {what}");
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
        }

        static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }
    }
}
