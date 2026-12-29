using System.Collections.Generic;
using UnityEngine;

namespace Naval
{
    /// <summary>
    /// Crew value (CV): the one number difficulty follows (balance pass section 2). The host works it out
    /// every few seconds from each captain afloat: their damage per second (loadout or measured, whichever
    /// is higher), effective hull and Epic/Legendary trinkets. G, the highest CV reached this run, is the
    /// curve's x-axis; Shape(G) decides how many ships come, which kinds and how sharp they are. Enemy hull
    /// follows the crew's damage and enemy damage follows the crew's hull.
    /// Lives on the RunDirector. Host only (clients keep the defaults).
    /// </summary>
    public class CrewValue : MonoBehaviour
    {
        public static CrewValue Instance { get; private set; }

        public class Stats
        {
            public float loadoutDps, measuredDps, dps, ehp, dn, hn, pn;
            public int trinketScore;
            // measured DPS: per-second buckets over the window
            public float[] dealt;
            public bool[] combat;
            public int head;
            public float lastActive = -99f;
            public float damageTaken, damageDealt;
            public int deaths;
        }

        readonly Dictionary<Captain, Stats> stats = new();

        public float CV { get; private set; } = 1f;
        public float G { get; private set; } = 1f;
        public float Shape { get; private set; } = 0.30f;
        public float CrewDn { get; private set; } = 1f;
        public float CrewHn { get; private set; } = 1f;
        public float CrewPn { get; private set; } = 1f;
        public float CrewTrinkets { get; private set; }
        /// <summary>Captains afloat and connected.</summary>
        public int N { get; private set; } = 1;
        /// <summary>Crew size when the run set sail.</summary>
        public int N0 { get; private set; } = 1;

        public float HullScale => Mathf.Clamp(Mathf.Pow(Mathf.Max(CrewDn, 0.01f), Cfg.hullExp), 1f, Cfg.hullScaleMax);
        public float DmgScale => Mathf.Clamp(Mathf.Pow(Mathf.Max(CrewHn, 0.01f), Cfg.dmgExp), 1f, Cfg.dmgScaleMax);

        public bool MediumUnlocked { get; private set; }
        public bool LargeUnlocked { get; private set; }
        public bool FlagshipUnlocked { get; private set; }
        public bool RamsUnlocked { get; private set; }
        public bool TricksUnlocked { get; private set; }
        public bool EscortTortugaGhostUnlocked { get; private set; }
        public bool MonstersUnlocked { get; private set; }

        /// <summary>Dev: force G (balance.setG). Negative = off.</summary>
        public static float ForcedG = -1f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { ForcedG = -1f; Instance = null; }

        static BalanceConfig Cfg => BalanceConfig.I;
        bool running;
        float nextUpdate, nextBucket, lastRecompute;

        public string PhaseName
        {
            get
            {
                if (Tutorial.Active) return "Tutorial";
                var p = Cfg.shapePoints;
                if (p == null || p.Length < 6) return "?";
                if (G < p[1].x) return "Learn";
                if (G < p[3].x) return "Ramp up";
                if (G < p[4].x) return "Peak";
                if (G < p[5].x) return "Relief";
                return "Plateau";
            }
        }

        void Awake() => Instance = this;
        void OnEnable() { Instance = this; Health.AnyDamaged += OnAnyDamaged; }
        void OnDisable() { Health.AnyDamaged -= OnAnyDamaged; if (Instance == this) Instance = null; }

        public Stats Of(Captain c) => c != null && stats.TryGetValue(c, out var s) ? s : null;

        /// <summary>Host, at Set Sail: trinkets are fixed now, and the curve starts.</summary>
        public void OnSetSail()
        {
            running = true;
            stats.Clear();
            N0 = 0;
            foreach (var c in Captain.All)
            {
                if (c == null) continue;
                N0++;
                var s = Ensure(c);
                s.trinketScore = 0;
                foreach (var id in NetSession.EquippedOf(c))
                {
                    var t = Trinkets.Get(id);
                    if (t == null) continue;
                    if (t.tier == TrinketTier.Epic) s.trinketScore += 1;
                    else if (t.tier == TrinketTier.Legendary) s.trinketScore += 2;
                }
            }
            N0 = Mathf.Max(1, N0);
            G = 1f;
            lastRecompute = Time.time;
            UnlockedReset();
            Recompute();
            nextUpdate = Time.time + Cfg.updateInterval;
            nextBucket = Time.time + 1f;
        }

        void UnlockedReset()
        {
            MediumUnlocked = LargeUnlocked = FlagshipUnlocked = RamsUnlocked = TricksUnlocked = false;
            EscortTortugaGhostUnlocked = MonstersUnlocked = false;
        }

        Stats Ensure(Captain c)
        {
            if (!stats.TryGetValue(c, out var s))
            {
                int n = Mathf.Max(1, Mathf.RoundToInt(Cfg.measuredWindow));
                s = new Stats { dealt = new float[n], combat = new bool[n] };
                stats[c] = s;
                var cap = c;
                c.Health.Died += _ => { if (stats.TryGetValue(cap, out var st)) st.deaths++; };
            }
            return s;
        }

        void OnAnyDamaged(Health victim, float amount, Vector3 point, Health source)
        {
            if (!running || !Net.IsAuthority || victim == null || amount <= 0f) return;
            // Damage dealt by a captain to an enemy (any source the captain owns: balls, barrels, rams, fire...).
            if (source != null && source.team == 0 && victim.team != 0 && source.TryGetComponent(out Captain dealer))
            {
                var s = Ensure(dealer);
                s.dealt[s.head] += amount;
                s.damageDealt += amount;
                s.lastActive = Time.time;
            }
            if (victim.team == 0 && victim.TryGetComponent(out Captain hurt))
            {
                var s = Ensure(hurt);
                s.damageTaken += amount;
                s.lastActive = Time.time;
            }
        }

        void Update()
        {
            if (!Net.IsAuthority) return;
            var run = RunDirector.Instance;
            if (!running && run != null && run.Phase != RunPhase.Haven) OnSetSail();   // safety: a run started without us being told
            if (!running) return;

            // Close a measured-DPS bucket each second.
            while (Time.time >= nextBucket)
            {
                nextBucket += 1f;
                foreach (var kv in stats)
                {
                    var s = kv.Value;
                    s.combat[s.head] = Time.time - s.lastActive <= 5f;
                    s.head = (s.head + 1) % s.dealt.Length;
                    s.dealt[s.head] = 0f;
                    s.combat[s.head] = false;
                }
            }

            if (Time.time >= nextUpdate)
            {
                nextUpdate = Time.time + Cfg.updateInterval;
                Recompute();
            }
            else if (ForcedG >= 0f && !Mathf.Approximately(G, ForcedG)) Recompute();
        }

        /// <summary>Work out every captain's power, the crew's, CV and the curve.</summary>
        public void Recompute()
        {
            var b = Cfg;
            var dn = new List<float>(); var hn = new List<float>(); var pn = new List<float>();
            float trink = 0f;
            foreach (var c in Captain.All)
            {
                if (c == null || c.IsSunk || c.Escaped || c.Health == null) continue;
                var s = Ensure(c);
                s.loadoutDps = LoadoutDps(c);
                s.measuredDps = MeasuredDps(s);
                if (s.loadoutDps > 0f) s.measuredDps = Mathf.Min(s.measuredDps, b.measuredClamp * s.loadoutDps);
                s.dps = Mathf.Max(s.loadoutDps, s.measuredDps);
                float taken = Mathf.Max(0.05f, c.Health.damageTakenMul);
                s.ehp = c.Health.maxHealth / taken;
                s.dn = s.dps / Mathf.Max(0.01f, b.dpsRef);
                s.hn = s.ehp / Mathf.Max(0.01f, b.ehpRef);
                s.pn = Mathf.Sqrt(Mathf.Max(0f, s.dn * s.hn));
                dn.Add(s.dn); hn.Add(s.hn); pn.Add(s.pn);
                trink += s.trinketScore;
            }
            N = Mathf.Max(1, dn.Count);
            if (dn.Count > 0)
            {
                CrewDn = Blend(dn); CrewHn = Blend(hn); CrewPn = Blend(pn);
                CrewTrinkets = trink / dn.Count;
                CV = Mathf.Sqrt(CrewDn * CrewHn) * (1f + b.trinketNudge * Mathf.Min(CrewTrinkets, b.trinketNudgeCap));
                // Ratchet: a sinking captain or a quiet spell never rewinds the curve. G climbs at most
                // gRisePerMin, so one big upgrade (New Hull) can't jump straight over the peak: in the 28 Dec run
                // G went 2.4 -> 3.6 in one step and Shape never got above 0.86.
                float rise = b.gRisePerMin > 0f ? b.gRisePerMin * Mathf.Max(0f, Time.time - lastRecompute) / 60f : float.MaxValue;
                G = Mathf.Max(G, Mathf.Min(CV, G + rise));
            }
            var run = RunDirector.Instance;
            if (b.progressPerTarget > 0f && run != null) G = Mathf.Max(G, 1f + b.progressPerTarget * run.MissionsCompleted);
            if (ForcedG >= 0f) G = ForcedG;
            lastRecompute = Time.time;
            Shape =Tutorial.Active ? b.tutorialShape : b.Shape(G);
            UpdateGates();
        }

        void UpdateGates()
        {
            var b = Cfg;
            if (Tutorial.Active) return;
            float s = Shape;
            if (s >= b.gateMedium) MediumUnlocked = true;
            if (s >= b.gateLarge) LargeUnlocked = true;
            if (s >= b.gateFlagship || G >= b.peakG) FlagshipUnlocked = true;
            if (s >= b.gateRamNations) RamsUnlocked = true;
            if (s >= b.gateTrickNations) TricksUnlocked = true;
            if (s >= b.gateEscortTortugaGhost) EscortTortugaGhostUnlocked = true;
            if (s >= b.gateMonsters) MonstersUnlocked = true;
            // A forced G (playtesting) may also lock things again, so each phase can be tried from scratch.
            if (ForcedG >= 0f)
            {
                MediumUnlocked = s >= b.gateMedium || G >= b.peakG;
                LargeUnlocked = s >= b.gateLarge || G >= b.peakG;
                FlagshipUnlocked = s >= b.gateFlagship || G >= b.peakG;
                RamsUnlocked = s >= b.gateRamNations || G >= b.peakG;
                TricksUnlocked = s >= b.gateTrickNations || G >= b.peakG;
                EscortTortugaGhostUnlocked = s >= b.gateEscortTortugaGhost || G >= b.peakG;
                MonstersUnlocked = s >= b.gateMonsters || G >= b.peakG;
            }
        }

        /// <summary>0.6 x mean + 0.4 x min: averages hide a weak captain, and enemies go for the nearest.</summary>
        public static float Blend(List<float> xs)
        {
            if (xs.Count == 0) return 1f;
            float sum = 0f, min = float.MaxValue;
            foreach (var x in xs) { sum += x; min = Mathf.Min(min, x); }
            var b = Cfg;
            return b.crewMeanWeight * (sum / xs.Count) + b.crewMinWeight * min;
        }

        /// <summary>Always-on damage: broadside plus (weighted) mortar, with crits and double shots as expected value.
        /// Conditional bonuses are left to the measured part.</summary>
        public static float LoadoutDps(Captain c)
        {
            var w = c.Weapons;
            var L = c.loadout;
            if (L == null) return Cfg.dpsRef;
            if (w == null)
            {
                // Host's copy of a co-op crewmate: no guns here, so work it out from the loadout. Before this
                // fix it returned dpsRef, so every client rated as a fresh sloop (Dn 1.00) all run (playtest 27 Dec).
                var st = c.StatsFor(L);
                if (st.broadside <= 0f) return Cfg.dpsRef;
                float k = (1f + L.damagePerTrinket * L.trinketsWorn) * (1f + 2f * Mathf.Clamp01(L.critChance));
                // As CaptainPerks fits them on a real ship: Double Load's extra ball and Extra Shell's shells.
                float bs = st.cannonsPerSide * st.broadside * k * (1f + Mathf.Min(L.doubleShot, 0.8f)) / Mathf.Max(0.2f, st.broadsideReload);
                float mo = L.HasMortar ? (c.BaseMortarShells + Mathf.Clamp(L.extraShells, 0, 4)) * st.mortar * k / Mathf.Max(0.5f, st.mortarReload) * Cfg.mortarWeight : 0f;
                return bs + mo;
            }
            int guns = c.Builder ? c.Builder.cannonsPerSide : 5;
            float stat = (1f + L.damagePerTrinket * L.trinketsWorn) * (1f + 2f * Mathf.Clamp01(L.critChance));
            float broadside = guns * w.broadsideDamage * stat * (1f + w.extraShotChance) / Mathf.Max(0.2f, w.broadsideReload);
            float mortar = 0f;
            if (L.HasMortar) mortar = w.mortarShells * w.mortarDamage * stat / Mathf.Max(0.5f, w.mortarReload) * Cfg.mortarWeight;
            return broadside + mortar;
        }

        static float MeasuredDps(Stats s)
        {
            float dealt = 0f; int secs = 0;
            for (int i = 0; i < s.dealt.Length; i++)
            {
                if (i == s.head) continue;   // the open bucket
                if (s.combat[i]) { secs++; dealt += s.dealt[i]; }
            }
            if (secs < Cfg.measuredMin) return 0f;
            return dealt / secs;
        }

        /// <summary>Attack tokens for one average captain right now.</summary>
        public int SoloTokens => Tutorial.Active ? Cfg.tutorialTokens : Cfg.AttackTokens(Shape);

        public float CrewFactor => BalanceConfig.ByCrew(Cfg.crewFactor, N);
        public float TargetBudget => Tutorial.Active ? Cfg.targetBudgetMin : Mathf.Max(Cfg.targetBudgetMin, Cfg.targetBudgetMult * SoloTokens * CrewFactor);
        public float AmbientBudget => Cfg.ambientBudgetMult * SoloTokens * CrewFactor;

        /// <summary>Tokens for one captain: fewer for a captain weaker than the crew, more for a stronger one.</summary>
        public int TokensFor(Captain c)
        {
            if (Tutorial.Active) return Cfg.tutorialTokens;
            var s = Of(c);
            float ratio = s != null && CrewPn > 0.0001f ? s.pn / CrewPn : 1f;
            ratio = Mathf.Clamp(ratio, Cfg.tokenPowerClamp.x, Cfg.tokenPowerClamp.y);
            return Mathf.Max(1, Mathf.RoundToInt(SoloTokens * ratio));
        }

        /// <summary>Accuracy and reload from Shape (replaces infamy): 0 at Shape 0.30, 1 at 1.00.</summary>
        public float AccuracyT => BalanceConfig.ShapeT(Shape);
    }
}
