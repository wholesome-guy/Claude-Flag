using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Naval
{
    public enum RunPhase { Haven, Outbound, Raid, Return, Won, Lost }
    public enum Encounter { Convoy, Fleet, Fort }

    /// <summary>
    /// Runs one raid: start in the safe haven, sail out past rocks and patrols to a random target
    /// (merchant convoy, navy fleet or fort), grab the cargo, and sail home.
    /// At least one captain back in the haven with cargo wins; every captain sunk loses.
    /// Game rules only run on the authority (the host, in multiplayer).
    /// </summary>
    public class RunDirector : MonoBehaviour
    {
        public static RunDirector Instance { get; private set; }

        [Header("Layout")]
        [Tooltip("Distance from the haven to the raid target (m). About 2.5 minutes at full sail.")]
        public float targetDistance = 2200f;
        [Tooltip("How far (deg) either side of straight ahead the target can be.")]
        public float bearingSpread = 60f;
        public float havenRadius = 90f;
        [Tooltip("Within this distance of the target the raid starts.")]
        public float raidRadius = 450f;

        [Header("Route hazards")]
        public float routeHalfWidth = 240f;
        public float featureSpacing = 95f;

        [Header("Time")]
        [Tooltip("After this many seconds the navies start hunting you down.")]
        public float runTimeLimit = 900f;
        public float overtimeSpawnInterval = 35f;

        public RunPhase Phase { get; private set; } = RunPhase.Haven;
        public Encounter EncounterType { get; private set; }
        public Navy EnemyNavy { get; private set; }
        public Vector3 HavenPoint { get; private set; }
        public Vector3 TargetPoint { get; private set; }
        public float Elapsed => Phase == RunPhase.Haven ? 0f : (endTime > 0f ? endTime : Time.time) - runStart;
        public bool Overtime => Elapsed > runTimeLimit;

        public string Objective { get; private set; } = "";
        public Vector3 ObjectivePoint { get; private set; }
        public bool HasObjectivePoint { get; private set; }

        // Results
        public int CargoDelivered { get; private set; }
        public int ShipsSunk { get; private set; }
        public int CaptainsReturned { get; private set; }
        public int CaptainsTotal { get; private set; }
        public readonly List<string> TrinketsFound = new();
        public readonly List<string> TrinketsBroken = new();

        Transform world;
        float runStart, endTime = -1f, nextOvertimeSpawn, allSunkAt = -1f;
        readonly List<Health> encounterShips = new();
        readonly HashSet<Captain> returned = new();
        bool encounterCleared;

        public string EncounterName => EncounterType switch
        {
            Encounter.Convoy => "merchant convoy",
            Encounter.Fleet => Navies.Style(EnemyNavy).name + " fleet",
            _ => Navies.Style(EnemyNavy).name + " fort",
        };

        void Awake()
        {
            Instance = this;
            Time.timeScale = 1f;
            Time.fixedDeltaTime = 0.02f;
            GameUI.OpenMenus = 0;
            RunLog.Entries.Clear();
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        void Start()
        {
            world = new GameObject("Run World").transform;
            HavenPoint = Vector3.zero;
            WorldProps.Haven(new Vector3(0f, 0f, -150f), HavenPoint, havenRadius, world);
            WorldProps.Beacon(new Vector3(0f, 0f, -150f), new Color(0.3f, 1f, 0.45f), world);

            EncounterType = (Encounter)Random.Range(0, 3);
            EnemyNavy = Navies.Warlike[Random.Range(0, Navies.Warlike.Length)];

            foreach (var c in Captain.All) c.Ship.controlsEnabled = false;
            GameUI.OpenMenus++;
            SetObjective("Choose your trinkets, then set sail", HavenPoint, false);
        }

        // ---------- phases ----------

        /// <summary>Leave the haven: lock in trinkets, lay out the sea and start the clock.</summary>
        public void SetSail()
        {
            if (Phase != RunPhase.Haven || !Net.IsAuthority) return;
            GameUI.OpenMenus = Mathf.Max(0, GameUI.OpenMenus - 1);

            float distance = targetDistance;
            if (Trinkets.IsEquipped("compass")) distance *= 0.85f;
            float bearing = Random.Range(-bearingSpread, bearingSpread);
            Vector3 dir = Quaternion.Euler(0f, bearing, 0f) * Vector3.forward;
            TargetPoint = HavenPoint + dir * distance;

            foreach (var c in Captain.All)
            {
                Trinkets.ApplyEquipped(c.loadout);
                c.ApplyLoadout(c.Builder.IsBuilt, true);
                if (Trinkets.IsEquipped("medal")) c.PendingLevels++;
                c.Ship.controlsEnabled = true;
                // Point the ship roughly at the target to start.
                var rb = c.GetComponent<Rigidbody>();
                if (rb) rb.rotation = Quaternion.LookRotation(dir);
                c.transform.rotation = Quaternion.LookRotation(dir);
                // A sunk captain's cargo floats free for the rest of the crew to pick up.
                var cap = c;
                c.Health.Died += _ =>
                {
                    int lost = cap.TakeAllCargo();
                    if (lost > 0) LootCrate.Scatter(cap.transform.position, lost, 12f);
                };
            }
            CaptainsTotal = Captain.All.Count;

            BuildRoute(dir, distance);
            SpawnEncounter();
            WorldProps.Beacon(TargetPoint, new Color(1f, 0.75f, 0.25f), world);

            runStart = Time.time;
            nextOvertimeSpawn = runStart + runTimeLimit;
            Phase = RunPhase.Outbound;
            if (UpgradeDirector.Instance) UpgradeDirector.Instance.Running = true;
            RunLog.Post($"Target: a {EncounterName}. Bring back its cargo!", new Color(1f, 0.85f, 0.4f));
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

            var lead = LeadCaptain();
            if (lead != null)
            {
                float toTarget = Flat(lead.transform.position - TargetPoint).magnitude;
                switch (Phase)
                {
                    case RunPhase.Outbound:
                        SetObjective($"Sail to the {EncounterName}", TargetPoint, true);
                        if (toTarget < raidRadius)
                        {
                            Phase = RunPhase.Raid;
                            RunLog.Post($"The {EncounterName} is in sight!", new Color(1f, 0.6f, 0.4f));
                        }
                        break;
                    case RunPhase.Raid:
                        UpdateRaidObjective(lead, toTarget);
                        break;
                    case RunPhase.Return:
                        SetObjective("Sail home to the haven with the cargo", HavenPoint, true);
                        break;
                }
            }

            // Captains with cargo who reach the haven are home safe.
            if (Phase == RunPhase.Raid || Phase == RunPhase.Return)
            {
                foreach (var c in Captain.All)
                {
                    if (c.IsSunk || returned.Contains(c) || c.Cargo <= 0) continue;
                    if (Flat(c.transform.position - HavenPoint).magnitude > havenRadius) continue;
                    returned.Add(c);
                    c.Ship.sailLevel = 0;
                    RunLog.Post($"{c.displayName} is home with {c.Cargo} cargo!", new Color(0.5f, 1f, 0.6f));
                }
                // Done once nobody is still out at sea.
                bool stillOut = false;
                foreach (var c in Captain.All) if (!c.IsSunk && !returned.Contains(c)) stillOut = true;
                if (returned.Count > 0 && !stillOut) End(true);
            }

            if (Overtime && Time.time >= nextOvertimeSpawn)
            {
                nextOvertimeSpawn = Time.time + overtimeSpawnInterval;
                SpawnHunters();
            }
        }

        void UpdateRaidObjective(Captain lead, float toTarget)
        {
            bool full = lead.Cargo >= lead.Capacity;
            if (lead.Cargo > 0 && (full || encounterCleared || toTarget > raidRadius + 150f))
            {
                Phase = RunPhase.Return;
                RunLog.Post(full ? "Hold's full - head home!" : "Head home with the loot!", new Color(0.5f, 1f, 0.6f));
                return;
            }
            string what = EncounterType switch
            {
                Encounter.Convoy => "Sink the merchant ships and grab their cargo",
                Encounter.Fleet => "Defeat the fleet and take its pay chests",
                _ => "Destroy the fort and take its treasure",
            };
            if (lead.Cargo > 0) what += $"  ({lead.Cargo}/{lead.Capacity} - sail away to head home)";
            SetObjective(what, TargetPoint, true);
        }

        void End(bool won)
        {
            Phase = won ? RunPhase.Won : RunPhase.Lost;
            endTime = Time.time;
            if (UpgradeDirector.Instance) UpgradeDirector.Instance.Running = false;
            CaptainsReturned = returned.Count;
            foreach (var c in returned) CargoDelivered += c.Cargo;

            if (won)
            {
                // Trinkets: one for coming home, more for a full haul or a cleared target.
                int count = 1;
                int capacity = 0;
                foreach (var c in returned) capacity += c.Capacity;
                if (capacity > 0 && CargoDelivered >= capacity * 0.6f) count++;
                if (encounterCleared) count++;
                // The fewer captains made it home, the likelier each trinket comes back broken.
                float breakChance = 1f - CaptainsReturned / (float)Mathf.Max(1, CaptainsTotal);
                for (int i = 0; i < count; i++)
                {
                    string id = Trinkets.RandomId();
                    if (Random.value < breakChance) TrinketsBroken.Add(id);
                    else { TrinketsFound.Add(id); Trinkets.Add(id); }
                }
            }
            GameUI.OpenMenus++;
            SetObjective(won ? "Home safe!" : "All hands lost", HavenPoint, false);
        }

        public void Restart()
        {
            GameUI.OpenMenus = 0;
            Time.timeScale = 1f;
            SceneManager.LoadScene(SceneManager.GetActiveScene().name);
        }

        // ---------- world ----------

        void BuildRoute(Vector3 dir, float distance)
        {
            Vector3 perp = Vector3.Cross(Vector3.up, dir);
            int n = 0;
            for (float d = 260f; d < distance - raidRadius * 0.6f; d += featureSpacing * Random.Range(0.7f, 1.3f), n++)
            {
                // Every third feature sits close to the straight line, so the quick route is a rocky one.
                float lateral = n % 3 == 0 ? Random.Range(-40f, 40f) : Random.Range(-routeHalfWidth, routeHalfWidth);
                Vector3 c = HavenPoint + dir * d + perp * lateral;
                switch (Random.Range(0, 3))
                {
                    case 0:
                        WorldProps.Rock(c, Random.Range(14f, 22f), world);
                        break;
                    case 1:
                        int count = Random.Range(3, 6);
                        for (int i = 0; i < count; i++)
                        {
                            Vector2 r = Random.insideUnitCircle * 30f;
                            WorldProps.Rock(c + new Vector3(r.x, 0f, r.y), Random.Range(6f, 12f), world);
                        }
                        break;
                    default:
                        // A gate: two rocks with a narrow gap to thread for a close shave.
                        float half = Random.Range(15f, 19f);
                        Vector3 across = Quaternion.Euler(0f, Random.Range(-25f, 25f), 0f) * perp;
                        WorldProps.Rock(c + across * half, Random.Range(10f, 13f), world);
                        WorldProps.Rock(c - across * half, Random.Range(10f, 13f), world);
                        break;
                }
            }
            // A couple of islands off to the sides.
            for (int i = 0; i < 2; i++)
            {
                float d = distance * Random.Range(0.25f, 0.75f);
                float side = (i == 0 ? 1f : -1f) * Random.Range(320f, 480f);
                WorldProps.Island(HavenPoint + dir * d + perp * side, Random.Range(35f, 60f), world);
            }
            // Patrols along the way.
            foreach (float f in new[] { 0.4f, 0.7f })
            {
                var navy = Navies.Warlike[Random.Range(0, Navies.Warlike.Length)];
                Vector3 p = HavenPoint + dir * (distance * f) + perp * Random.Range(-220f, 220f);
                SpawnShip(navy, ShipSize.Small, p + perp * 30f, p, 220f, 1, false);
                SpawnShip(navy, Random.value < 0.5f ? ShipSize.Small : ShipSize.Medium, p - perp * 30f, p, 220f, 1, false);
            }
        }

        void SpawnEncounter()
        {
            Vector3 t = TargetPoint;
            switch (EncounterType)
            {
                case Encounter.Convoy:
                    SpawnShip(Navy.Merchant, ShipSize.Large, t, t, 140f, 4, true);
                    SpawnShip(Navy.Merchant, ShipSize.Medium, t + new Vector3(50f, 0f, 30f), t, 140f, 3, true);
                    SpawnShip(Navy.Merchant, ShipSize.Small, t + new Vector3(-50f, 0f, 20f), t, 140f, 2, true);
                    SpawnShip(EnemyNavy, ShipSize.Small, t + new Vector3(0f, 0f, -90f), t, 160f, 1, true);
                    SpawnShip(EnemyNavy, ShipSize.Medium, t + new Vector3(80f, 0f, -60f), t, 160f, 1, true);
                    break;
                case Encounter.Fleet:
                    SpawnShip(EnemyNavy, ShipSize.Large, t, t, 150f, 5, true);
                    SpawnShip(EnemyNavy, ShipSize.Medium, t + new Vector3(70f, 0f, -40f), t, 150f, 2, true);
                    SpawnShip(EnemyNavy, ShipSize.Medium, t + new Vector3(-70f, 0f, -40f), t, 150f, 2, true);
                    break;
                default:
                    var fort = WorldProps.FortIsland(t, world);
                    var fh = fort.GetComponent<Health>();
                    encounterShips.Add(fh);
                    fh.Died += _ =>
                    {
                        ShipsSunk++;
                        AwardKill(fh, 200f, "the fort");
                        CheckCleared();
                    };
                    SpawnShip(EnemyNavy, ShipSize.Small, t + new Vector3(0f, 0f, -110f), t, 180f, 1, true);
                    break;
            }
        }

        GameObject SpawnShip(Navy navy, ShipSize size, Vector3 pos, Vector3 guard, float guardRadius, int loot, bool encounter)
        {
            var rot = Quaternion.Euler(0f, Random.value * 360f, 0f);
            var go = ShipFactory.CreateEnemy(new Vector3(pos.x, 0f, pos.z), rot, navy, size);
            go.transform.SetParent(world, true);
            var ai = go.GetComponent<EnemyShipAI>();
            ai.guardPoint = guard;
            ai.guardRadius = guardRadius;
            ai.hasGuardPoint = true;
            var h = go.GetComponent<Health>();
            if (encounter) encounterShips.Add(h);
            float xp = size switch { ShipSize.Small => 50f, ShipSize.Medium => 80f, _ => 120f };
            if (navy == Navy.Merchant) xp *= 0.7f;
            string what = $"a {Navies.Style(navy).name.ToLower()} {HullSpec.Of((HullTier)(int)size).name.ToLower()}";
            h.Died += _ =>
            {
                ShipsSunk++;
                AwardKill(h, xp, what);
                if (loot > 0) LootCrate.Scatter(h.transform.position, loot, 10f);
                if (encounter) CheckCleared();
            };
            return go;
        }

        void SpawnHunters()
        {
            var lead = LeadCaptain();
            if (lead == null) return;
            var navy = Navies.Warlike[Random.Range(0, Navies.Warlike.Length)];
            Vector3 back = -Ballistics.Flat(lead.transform.forward);
            Vector3 p = lead.transform.position + Quaternion.Euler(0f, Random.Range(-60f, 60f), 0f) * back * 300f;
            for (int i = 0; i < 2; i++)
            {
                var go = SpawnShip(navy, ShipSize.Medium, p + Vector3.right * (i * 50f), lead.transform.position, 200f, 1, false);
                go.GetComponent<EnemyShipAI>().engageRange = 600f;
            }
            RunLog.Post($"Out of time! The {Navies.Style(navy).name} is hunting you.", new Color(1f, 0.4f, 0.3f));
        }

        void CheckCleared()
        {
            if (encounterCleared) return;
            foreach (var h in encounterShips) if (h != null && !h.IsDead) return;
            encounterCleared = true;
            RunLog.Post($"The {EncounterName} is beaten! Grab the loot.", new Color(0.5f, 1f, 0.6f));
        }

        /// <summary>The killer gets the full XP; the rest of the crew gets a share, so nobody falls far behind.</summary>
        void AwardKill(Health victim, float xp, string what)
        {
            var killer = victim.LastAttacker ? victim.LastAttacker.GetComponent<Captain>() : null;
            foreach (var c in Captain.All)
            {
                if (c.IsSunk) continue;
                if (c == killer) c.AddXP(xp, $"Sank {what}");
                else c.AddXP(xp * (killer ? 0.3f : 0.5f), killer ? "Crew share" : $"{what} sunk");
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
                if (c.GetComponent<PlayerShipInput>()) return c;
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
