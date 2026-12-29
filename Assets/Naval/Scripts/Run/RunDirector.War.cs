using System.Collections.Generic;
using UnityEngine;

namespace Naval
{
    /// <summary>
    /// The Great War, the voyage's final mission: pirates against the nations. Once the curve reaches its plateau
    /// (and the haven has opened, and enough time has passed) the next target is the war. On arrival the Pirate
    /// Brotherhood's ships join the crew, then the nations come one at a time, each led by its flagship with an army
    /// sized by the target budget (so by the crew). Sink every nation and the war is won: a huge haul, Notoriety +1,
    /// the Fleet Support trinket, and a choice: sail into the haven for a victory, or sail on into endless mode,
    /// where every target is harder than the last.
    /// </summary>
    public partial class RunDirector
    {
        /// <summary>The war is won this voyage (every machine; the host decides).</summary>
        public bool WarWon { get; private set; }
        /// <summary>Targets beaten since the war, in endless mode.</summary>
        public int EndlessTier { get; private set; }
        /// <summary>Nations still to come plus flagships still afloat, and how many there were (host; clients read the timer).</summary>
        public int WarNationsLeft { get; private set; }
        public int WarNationsTotal { get; private set; }

        /// <summary>Everything that makes the sea harder: the host's Notoriety and, after the war, the endless tier.
        /// Multiplies enemy hull, damage and the threat budgets.</summary>
        public float HardMul => (1f + Cfg.notorietyStep * (sailNotoriety >= 0 ? sailNotoriety : Notoriety.Level) + (WarWon ? Cfg.endlessStep * EndlessTier : 0f))
                                * (warStarted && !WarWon ? Cfg.warHardMul : 1f);

        /// <summary>Notoriety as it was when this voyage set sail: winning the war raises it for the next voyage, not
        /// for the rest of this one (-1 until the host sets sail).</summary>
        int sailNotoriety = -1;

        readonly List<Navy> warQueue = new();
        readonly List<Health> warFlagships = new();
        readonly List<Health> warAllies = new();
        bool warFought, warStarted;
        float nextNationAt, lastNationAt, nextAlliesAt;
        int warAllyGoal;

        /// <summary>All nations have come and (with every encounter ship sunk, checked by CheckCleared) the war is over.</summary>
        bool WarFinished => warStarted && warQueue.Count == 0;

        /// <summary>Is it time for the war? Once a voyage, at the plateau, after the haven has opened.</summary>
        bool WarDue()
        {
            if (warFought || WarWon || gentle || Tutorial.Active || Crew == null) return false;
            if (MissionsCompleted < havenOpensAfter) return false;
            // At the plateau after warMinMinutes; or at warForceMinutes whatever the curve says, so a run with slow
            // targets still ends near 35 min (29 Dec: the plateau came at 49 min and the run lasted 58).
            if (Elapsed >= Cfg.warForceMinutes * 60f) return true;
            return Crew.PhaseName == "Plateau" && Elapsed >= Cfg.warMinMinutes * 60f;
        }

        /// <summary>The war is marked as the next target: line up the nations (nothing is at sea yet).</summary>
        void PrepareWar()
        {
            warFought = true;
            warStarted = false;
            warQueue.Clear(); warFlagships.Clear(); warAllies.Clear();
            var all = new List<Navy>(Navies.Warlike);
            for (int i = all.Count - 1; i > 0; i--) { int j = Random.Range(0, i + 1); (all[i], all[j]) = (all[j], all[i]); }
            int n = Mathf.Clamp(Cfg.warNations + Cfg.warNationsPerCaptain * (CrewN - 1), 1, all.Count);
            for (int i = 0; i < n; i++) warQueue.Add(all[i]);
            WarNationsTotal = WarNationsLeft = n;
            RunLog.Post("THE GREAT WAR! Every nation sails against the pirates. Sail to the battle!", new Color(1f, 0.45f, 0.3f));
        }

        /// <summary>Host, every frame of the war's raid: nations join, the Brotherhood reinforces, and the objective.</summary>
        bool UpdateWar()
        {
            if (encounterCleared || BetweenMissions || Phase != RunPhase.Raid) return false;
            if (!warStarted) StartWar();
            float now = Time.time;
            int alive = AliveEnemies();
            int cap = Mathf.Min(Cfg.maxEnemiesAlive, ModelQuality.Low ? Cfg.warCapLow : Cfg.warCap);
            bool due = now >= nextNationAt || alive < Cfg.warLowShips;
            if (warQueue.Count > 0 && due && now - lastNationAt >= 6f && alive < cap - 2)
            {
                var navy = warQueue[0];
                warQueue.RemoveAt(0);
                lastNationAt = now;
                nextNationAt = now + Cfg.warWaveInterval;
                NationJoins(navy, cap - alive);
            }

            warAllies.RemoveAll(h => h == null || h.IsDead);
            if (now >= nextAlliesAt && warAllies.Count <= warAllyGoal / 2)
            {
                nextAlliesAt = now + 40f;
                var lead = LeadCaptain();
                if (lead)
                {
                    warAllies.AddRange(SpawnPirates(lead.transform.position, Ballistics.Flat(lead.transform.forward), 2, 0, 1f, -1f, 1f));
                    RunLog.Post("Brotherhood reinforcements join the line!", new Color(0.95f, 0.4f, 0.3f));
                }
            }

            // Point at the nearest flagship still afloat.
            Health show = null;
            float best = float.MaxValue;
            var me = LeadCaptain();
            int flags = 0;
            foreach (var f in warFlagships)
            {
                if (f == null || f.IsDead) continue;
                flags++;
                float d = me ? Ballistics.FlatDistance(f.transform.position, me.transform.position) : 0f;
                if (d < best) { best = d; show = f; }
            }
            WarNationsLeft = warQueue.Count + flags;
            SetObjective(warQueue.Count == 0 && flags == 0 ? "The Great War: finish off the last of them" : "The Great War: sink every nation's flagship",
                show ? show.transform.position : TargetPoint, true);
            SetTimer("NATIONS LEFT", $"{WarNationsLeft} / {WarNationsTotal}");
            return true;
        }

        /// <summary>The crew has reached the battle: the Brotherhood sails in beside them, and the first nation comes soon after.</summary>
        void StartWar()
        {
            warStarted = true;
            var lead = LeadCaptain();
            warAllyGoal = Cfg.warAllies + CrewN;
            Vector3 at = lead ? lead.transform.position : TargetPoint;
            Vector3 fwd = lead ? Ballistics.Flat(lead.transform.forward) : Vector3.forward;
            warAllies.AddRange(SpawnPirates(at, fwd, warAllyGoal, CrewN > 2 ? 2 : 1, 1f, -1f, 1f));
            nextNationAt = Time.time + 6f;
            lastNationAt = Time.time - 10f;
            nextAlliesAt = Time.time + 45f;
            RunLog.Post("The Pirate Brotherhood sails with you! Hold the line!", new Color(0.95f, 0.4f, 0.3f));
        }

        /// <summary>A nation joins the war: its flagship and an army from the target budget, coming in from one side.
        /// Some escorts go for the Brotherhood's ships rather than the captains.</summary>
        void NationJoins(Navy navy, int room)
        {
            Vector3 c = TargetPoint;
            var lead = LeadCaptain();
            if (lead) c = Vector3.Lerp(c, lead.transform.position, 0.6f);
            Vector3 from = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward;
            Vector3 p = c + from * 480f;
            Vector3 across = Vector3.Cross(Vector3.up, from);

            var flag = SpawnShip(navy, ShipSize.Flagship, p, c, 450f, 10, true, target: true);
            var fh = flag.GetComponent<Health>();
            warFlagships.Add(fh);
            flag.GetComponent<EnemyShipAI>().engageRange = 700f;

            var sizes = Threat.Fill(navy, TargetBudget * Cfg.warEscortShare, false, ShipSize.Large, Mathf.Min(Cfg.maxTargetShips, Mathf.Max(0, room - 3)));
            int n = sizes.Count;
            for (int i = 0; i < n; i++)
            {
                if (!RoomUnderCap) break;
                Vector3 at = p + across * ((i - (n - 1) * 0.5f) * 55f) + from * 40f;
                var go = SpawnShip(navy, sizes[i], at, c, 450f, 2, true, target: true);
                var ai = go.GetComponent<EnemyShipAI>();
                ai.engageRange = 600f;
                if (i % 3 == 2 && warAllies.Count > 0)
                {
                    var foe = warAllies[Random.Range(0, warAllies.Count)];
                    if (foe && !foe.IsDead) ai.siegeTarget = foe.transform;
                }
            }
            RunLog.Post($"The {Navies.Style(navy).name} joins the war! Its flagship leads {n} ship{(n == 1 ? "" : "s")}.", new Color(1f, 0.55f, 0.35f));
            if (lead) Sfx.Play(Sfx.Kind.WarHorn, lead.transform.position, 0.5f);
        }

        /// <summary>Host: the last nation is sunk.</summary>
        void OnWarWon()
        {
            if (WarWon) return;
            WarWon = true;
            WarNationsLeft = 0;
            Notoriety.Raise();
            var lead = LeadCaptain();
            Vector3 at = lead ? lead.transform.position : TargetPoint;
            LootCrate.Scatter(at, 30 + 4 * CrewN, 60f);
            foreach (var c in Captain.All)
            {
                if (c == null || c.IsSunk) continue;
                c.AddXP(600f * Mathf.Pow(XpScale, Cfg.xpExp), "The Great War won");   // on G like every other reward
                c.Health.Heal(c.Health.maxHealth);
            }
            // The Brotherhood sails home with the news.
            foreach (var h in warAllies)
                if (h && h.TryGetComponent(out EnemyShipAI ai)) ai.leaveAt = Time.time + 25f;
            RunLog.Post("THE NATIONS ARE BROKEN! The seas belong to the pirates!", new Color(1f, 0.85f, 0.35f));
            RunLog.Post("Sail into the haven for a VICTORY - or sail on into endless war, every target harder.", new Color(0.5f, 1f, 0.6f));
        }

        /// <summary>Client: the host says the war is won.</summary>
        void ClientWarWon()
        {
            WarWon = true;
            Notoriety.Raise();
        }

        /// <summary>
        /// Host: pirate ships on the captains' side, abreast behind <paramref name="near"/> facing <paramref name="facing"/>.
        /// The first <paramref name="flagships"/> are flagships, the rest large. Hull and guns follow the crew's scaling times
        /// <paramref name="strength"/>; <paramref name="lifetime"/> seconds later they sail off (below 0: they stay).
        /// </summary>
        public List<Health> SpawnPirates(Vector3 near, Vector3 facing, int count, int flagships, float strength, float lifetime, float weaponMul)
        {
            var made = new List<Health>();
            if (!Net.IsAuthority) return made;
            if (facing.sqrMagnitude < 0.01f) facing = Vector3.forward;
            facing = Ballistics.Flat(facing).normalized;
            Vector3 across = Vector3.Cross(Vector3.up, facing);
            for (int i = 0; i < count; i++)
            {
                var size = i < flagships ? ShipSize.Flagship : ShipSize.Large;
                Vector3 p = near - facing * 110f + across * ((i - (count - 1) * 0.5f) * 60f);
                var go = NetWorld.Enemy(new Vector3(p.x, 0f, p.z), Quaternion.LookRotation(facing), Navy.Pirate, size, false, weaponMul);
                if (go == null) continue;
                if (world) go.transform.SetParent(world, true);
                go.name = "Pirate Ally";
                var h = go.GetComponent<Health>();
                h.SetMaxHealth(h.maxHealth * HullScale * Cfg.allyHull * strength, true);
                h.outgoingDamageMul = DmgScale * Cfg.allyDamage * strength;
                var ai = go.GetComponent<EnemyShipAI>();
                ai.guardPoint = near; ai.guardRadius = 200f; ai.hasGuardPoint = true;
                ai.engageRange = 700f;
                ai.leaveAt = lifetime > 0f ? Time.time + lifetime : -1f;
                made.Add(h);
            }
            return made;
        }

        /// <summary>Host: a captain used Fleet Support. Two ships plus one per copy worn; extra copies make them
        /// flagships, tougher and better armed. They fight for 60 s, then sail off.</summary>
        public void SpawnFleetSupport(Captain c)
        {
            if (!Net.IsAuthority || c == null) return;
            int copies = Mathf.Clamp(c.loadout.fleetSupport, 1, Trinkets.MaxStack);
            SpawnPirates(c.transform.position, Ballistics.Flat(c.transform.forward), 2 + copies, copies - 1,
                1f + 0.35f * (copies - 1), 60f, 1f + 0.5f * copies);
        }
    }
}
