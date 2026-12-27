using System.Collections.Generic;
using UnityEngine;

namespace Naval
{
    /// <summary>
    /// Limits how many ships may attack each captain at once (balance pass section 6). Every captain has
    /// attack tokens (2 while learning, 8 at the peak, fewer for a captain weaker than the crew); an
    /// attacking ship uses tokens equal to its threat cost. Ships without a token wait in standby, holding
    /// off without firing. Shooting a standby ship makes it attack at once (self-defence); the director then
    /// stands another ship down when one can be, so the total settles back to the limit.
    /// Host only. Lives on the RunDirector during a run.
    /// </summary>
    public class AttackDirector : MonoBehaviour
    {
        public static AttackDirector Instance { get; private set; }

        public class Budget { public int tokens; public float used; public bool bossHalved; }
        /// <summary>Tokens and attack cost in use per captain, from the last tick (for the debug overlay and the run log).</summary>
        public readonly Dictionary<Captain, Budget> PerCaptain = new();
        public int AllyTokens { get; private set; }
        public float AllyUsed { get; private set; }
        public int ActiveCount { get; private set; }

        static BalanceConfig Cfg => BalanceConfig.I;
        float nextTick;
        readonly Dictionary<Captain, int> splashFrame = new();
        readonly Dictionary<Captain, List<EnemyShipAI>> candidates = new();
        readonly List<EnemyShipAI> allyCandidates = new();
        readonly List<EnemyShipAI> scratch = new();
        readonly HashSet<Captain> bossOn = new();

        void OnEnable() { Instance = this; Health.AnyDamaged += OnAnyDamaged; }
        void OnDisable()
        {
            Health.AnyDamaged -= OnAnyDamaged;
            if (Instance == this) Instance = null;
            // Without a director every ship fights as it used to.
            foreach (var ai in EnemyShipAI.All) if (ai) ai.SetMode(EnemyShipAI.AttackMode.Active, null);
        }

        void Update()
        {
            if (!Net.IsAuthority) return;
            if (Time.time < nextTick) return;
            nextTick = Time.time + 1f;
            Tick();
        }

        static bool Afloat(Captain c) => c != null && !c.IsSunk && !c.Escaped;

        void Tick()
        {
            var cv = CrewValue.Instance;
            if (cv == null) return;
            foreach (var l in candidates.Values) l.Clear();
            allyCandidates.Clear();
            bossOn.Clear();
            ActiveCount = 0;

            foreach (var ai in EnemyShipAI.All)
            {
                if (ai == null || ai.Hull == null || ai.Hull.IsDead) continue;
                if (ai.IsBoss)
                {
                    // A boss always fights and uses no tokens, but halves its captain's tokens for everyone else.
                    var bt = ai.Candidate;
                    if (Afloat(bt) && Vector3.Distance(bt.transform.position, ai.transform.position) < ai.EngageRange) bossOn.Add(bt);
                    continue;
                }
                if (!ai.Managed) continue;
                // A captain who sank or escaped releases their attackers; next tick they're candidates again.
                if (ai.Mode == EnemyShipAI.AttackMode.Active && ai.Assigned != null && !Afloat(ai.Assigned))
                    ai.SetMode(EnemyShipAI.AttackMode.Patrol, null);
                if (ai.FightingOthers) continue;   // rivals busy with the monster: outside the system
                if (ai.AllyFocus) { allyCandidates.Add(ai); continue; }
                var c = ai.Candidate;
                if (!Afloat(c))
                {
                    if (ai.Mode != EnemyShipAI.AttackMode.Patrol) ai.SetMode(EnemyShipAI.AttackMode.Patrol, null);
                    continue;
                }
                if (!candidates.TryGetValue(c, out var list)) candidates[c] = list = new List<EnemyShipAI>();
                list.Add(ai);
            }

            // Forget captains who left.
            scratch.Clear();
            var gone = new List<Captain>();
            foreach (var k in PerCaptain.Keys) if (!Afloat(k)) gone.Add(k);
            foreach (var k in gone) PerCaptain.Remove(k);

            foreach (var c in Captain.All)
            {
                if (!Afloat(c)) continue;
                int tokens = cv.TokensFor(c);
                bool halved = bossOn.Contains(c);
                if (halved) tokens = Mathf.Max(1, Mathf.CeilToInt(tokens * 0.5f));
                candidates.TryGetValue(c, out var list);
                float used = Allocate(list, tokens, c, Overflow(cv));
                if (!PerCaptain.TryGetValue(c, out var bud)) PerCaptain[c] = bud = new Budget();
                bud.tokens = tokens; bud.used = used; bud.bossHalved = halved;
            }

            // Ally targets (Tortuga, the prize): their own pool for besiegers and raiders.
            AllyTokens = Mathf.Max(1, Mathf.RoundToInt(Cfg.allyTokenMult * cv.SoloTokens * cv.CrewFactor));
            AllyUsed = Allocate(allyCandidates, AllyTokens, null, Overflow(cv));

            foreach (var ai in EnemyShipAI.All)
                if (ai && ai.Managed && ai.Hull && !ai.Hull.IsDead && ai.Mode == EnemyShipAI.AttackMode.Active) ActiveCount++;
        }

        int Overflow(CrewValue cv) => cv.Shape >= Cfg.overflowLateShape ? Cfg.overflowLate : Cfg.overflow;

        /// <summary>Keep the ships already attacking (standing down the eligible ones if over the limit), then let
        /// candidates attack by priority while tokens last; the rest wait in standby. Returns the cost in use.</summary>
        float Allocate(List<EnemyShipAI> list, int tokens, Captain c, int overflow)
        {
            if (list == null || list.Count == 0) return 0f;
            float used = 0f;
            scratch.Clear();
            foreach (var ai in list)
            {
                bool mine = ai.Mode == EnemyShipAI.AttackMode.Active && (c == null || ai.Assigned == c);
                if (mine) used += ai.ThreatCost;
                else scratch.Add(ai);
            }
            // Over the limit (a shot at a standby ship, or fewer tokens now): stand down whoever may be.
            while (used > tokens + 0.001f)
            {
                var d = PickDemotion(list, c, null);
                if (d == null) break;   // nobody eligible: overflow until one is
                d.SetMode(EnemyShipAI.AttackMode.Standby, null);
                used -= d.ThreatCost;
            }
            // Priority: ships this captain hit in the last 10 s, then the nearest, then the cheapest.
            Vector3 at = c != null ? c.transform.position : Vector3.zero;
            scratch.Sort((a, b) =>
            {
                bool ha = c != null && a.LastHitBy == c && Time.time - a.LastHitAt < 10f;
                bool hb = c != null && b.LastHitBy == c && Time.time - b.LastHitAt < 10f;
                if (ha != hb) return ha ? -1 : 1;
                if (c != null)
                {
                    float da = (a.transform.position - at).sqrMagnitude, db = (b.transform.position - at).sqrMagnitude;
                    if (Mathf.Abs(da - db) > 1f) return da.CompareTo(db);
                }
                return a.ThreatCost.CompareTo(b.ThreatCost);
            });
            foreach (var ai in scratch)
            {
                bool cooling = Time.time - ai.DemotedAt < Cfg.promoteCooldown;
                if (!cooling && ai.ThreatCost <= tokens - used + 0.001f)
                {
                    ai.SetMode(EnemyShipAI.AttackMode.Active, c);
                    used += ai.ThreatCost;
                }
                else if (ai.Mode != EnemyShipAI.AttackMode.Standby) ai.SetMode(EnemyShipAI.AttackMode.Standby, null);
            }
            return used;
        }

        /// <summary>The attacker to stand down: has gone longest without firing (6 s at least), has been attacking for
        /// MIN_ACTIVE_TIME, is not charging, ramming or showing a warning, and isn't a boss.</summary>
        EnemyShipAI PickDemotion(List<EnemyShipAI> list, Captain c, EnemyShipAI keep)
        {
            EnemyShipAI best = null;
            foreach (var ai in list)
            {
                if (ai == keep || ai.IsBoss || ai.Mode != EnemyShipAI.AttackMode.Active) continue;
                if (c != null && ai.Assigned != c) continue;
                if (Time.time - ai.ActiveSince < Cfg.minActiveTime) continue;
                if (Time.time - ai.LastFired < Cfg.demoteMinIdle) continue;
                if (ai.Telegraphing) continue;
                if (best == null || ai.LastFired < best.LastFired) best = ai;
            }
            return best;
        }

        /// <summary>A captain hit a ship: note it, and a standby ship turns to fight at once (self-defence).</summary>
        void OnAnyDamaged(Health victim, float amount, Vector3 point, Health source)
        {
            if (!Net.IsAuthority || victim == null || source == null || victim.team == 0 || source.team != 0) return;
            if (!source.TryGetComponent(out Captain c) || !Afloat(c)) return;
            if (!victim.TryGetComponent(out EnemyShipAI ai) || victim.IsDead) return;
            ai.LastHitBy = c;
            ai.LastHitAt = Time.time;
            if (!ai.Managed || ai.FightingOthers) return;
            if (ai.Mode == EnemyShipAI.AttackMode.Active && (ai.Assigned == c || ai.AllyFocus)) return;
            // One blast hitting several standby ships wakes only one of them.
            if (Health.SplashHit)
            {
                if (splashFrame.TryGetValue(c, out int f) && f == Time.frameCount) return;
                splashFrame[c] = Time.frameCount;
            }
            ai.Provoke(c);
            ai.SetMode(EnemyShipAI.AttackMode.Active, ai.AllyFocus ? null : c);

            // Over the limit now: stand one attacker down if any may be; otherwise overflow until the next tick.
            var cv = CrewValue.Instance;
            if (cv == null || ai.AllyFocus) return;
            int tokens = cv.TokensFor(c);
            float used = 0f;
            scratch.Clear();
            foreach (var o in EnemyShipAI.All)
            {
                if (o == null || !o.Managed || o.Hull == null || o.Hull.IsDead) continue;
                if (o.Mode == EnemyShipAI.AttackMode.Active && o.Assigned == c) { used += o.ThreatCost; scratch.Add(o); }
            }
            if (used > tokens + 0.001f)
            {
                var d = PickDemotion(new List<EnemyShipAI>(scratch), c, ai);
                if (d != null) d.SetMode(EnemyShipAI.AttackMode.Standby, null);
            }
        }

        /// <summary>Tokens in use against a captain, from the last tick.</summary>
        public Budget Of(Captain c) => c != null && PerCaptain.TryGetValue(c, out var b) ? b : null;
    }
}
