using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Naval
{
    /// <summary>
    /// Enemy captain. Patrols round a guard point until a pirate comes in range, then fights the way
    /// its navy does:
    /// - Eagle: works round behind you and fires into your stern, keeping out of your broadsides.
    /// - Lion: sails straight at you, then slugs it out broadside to broadside at close range.
    /// - Rhino: charges to ram, breaks away, and comes round to ram again.
    /// - Merchant: runs.
    /// Sinks when destroyed.
    /// </summary>
    [RequireComponent(typeof(ShipController), typeof(ShipBuilder), typeof(Health))]
    public class EnemyShipAI : MonoBehaviour
    {
        public Navy navy = Navy.Lion;
        public ShipSize size = ShipSize.Medium;

        [Header("Engagement")]
        public float engageRange = 280f;
        public float preferredRange = 80f;
        public float fireRangeMin = 25f, fireRangeMax = 210f;
        public float broadsideReload = 7f;
        public float damagePerBall = 5f;
        public float cannonSpeed = 80f;
        public float inaccuracyDeg = 3f;
        [Tooltip("Chance that a whole volley is badly aimed.")]
        [Range(0f, 1f)] public float wildVolleyChance = 0.35f;
        public float fireArc = 22f;
        public float sinkRemoveTime = 18f;

        [Header("Patrol")]
        [Tooltip("Where this ship patrols when it has no target (its convoy, fort or patrol area).")]
        public Vector3 guardPoint;
        public float guardRadius = 160f;
        public bool hasGuardPoint;
        /// <summary>Tutorial practice target: sits still and never fires.</summary>
        [HideInInspector] public bool dummy;

        public static int Sunk { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Sunk = 0;

        ShipController ship;
        ShipBuilder builder;
        Health health;
        ShipBuoyancy buoyancy;
        Captain target;
        Vector3 wanderTarget;
        float nextLeft, nextRight, deathTime, nextRetarget;
        // Rhino state
        float breakAwayUntil, lastRamCheck;

        void Start()
        {
            ship = GetComponent<ShipController>();
            builder = GetComponent<ShipBuilder>();
            health = GetComponent<Health>();
            buoyancy = GetComponent<ShipBuoyancy>();
            builder.EnsureBuilt();
            if (!hasGuardPoint) { guardPoint = transform.position; hasGuardPoint = true; }
            health.Died += OnDied;
            health.Damaged += (_, _) => { if (navy == Navy.Merchant) engageRange = Mathf.Max(engageRange, 400f); };
            nextLeft = Time.time + Random.Range(2f, 5f);
            nextRight = Time.time + Random.Range(2f, 5f);
            PickWander();
        }

        void OnDied(Health h)
        {
            deathTime = Time.time;
            Sunk++;
            ship.controlsEnabled = false;
            if (buoyancy) buoyancy.Sink();
            FX.Explosion(transform.position + Vector3.up * 3f, 2.2f);
            var b = GetComponent<ShipBuilder>();
            FX.ShipSinks(transform.position, b ? b.length : 30f, b ? b.beam : 8f);
        }

        void PickWander()
        {
            Vector2 r = Random.insideUnitCircle * guardRadius;
            wanderTarget = guardPoint + new Vector3(r.x, 0f, r.y);
        }

        Captain FindTarget()
        {
            Captain best = null;
            float bestD = engageRange;
            foreach (var c in Captain.All)
            {
                if (c.IsSunk) continue;
                float d = Vector3.Distance(c.transform.position, transform.position);
                if (d < bestD) { bestD = d; best = c; }
            }
            return best;
        }

        void Update()
        {
            if (health.IsDead)
            {
                if (Time.time - deathTime > sinkRemoveTime) Destroy(gameObject);
                return;
            }
            if (!Net.IsAuthority) return;
            if (dummy) { ship.sailLevel = 0; ship.steerInput = 0f; return; }

            if (Time.time >= nextRetarget || (target && target.IsSunk))
            {
                nextRetarget = Time.time + 1.5f;
                // Keep chasing a target a bit beyond engage range once committed.
                if (target == null || target.IsSunk || Vector3.Distance(target.transform.position, transform.position) > engageRange * 1.4f)
                    target = FindTarget();
            }

            Vector3 pos = transform.position;
            Vector3 fwd = Ballistics.Flat(transform.forward);
            Vector3 right = Vector3.Cross(Vector3.up, fwd);
            Vector3 desired;
            int sail;

            if (target != null)
            {
                Vector3 toP = target.transform.position - pos;
                toP.y = 0f;
                float dist = Mathf.Max(toP.magnitude, 0.01f);
                Vector3 dirP = toP / dist;
                switch (navy)
                {
                    case Navy.Eagle: Eagle(pos, dirP, dist, right, out desired, out sail); break;
                    case Navy.Rhino: Rhino(pos, dirP, dist, out desired, out sail); break;
                    case Navy.Merchant: desired = Ballistics.Flat(-dirP + right * 0.3f); sail = 2; break;
                    default: Lion(dirP, dist, right, out desired, out sail); break;
                }
                TryFire(dist, dirP, right);
            }
            else
            {
                if ((wanderTarget - pos).sqrMagnitude < 40f * 40f) PickWander();
                desired = Ballistics.Flat(wanderTarget - pos);
                sail = 1;
            }

            desired = Avoid(pos, fwd, desired);
            float ang = Vector3.SignedAngle(fwd, desired, Vector3.up);
            ship.steerInput = Mathf.Clamp(ang / 25f, -1f, 1f);
            ship.sailLevel = Mathf.Min(sail, ship.MaxSailLevel);
        }

        // ---------- navy behaviours ----------

        /// <summary>Circle at a set range with the target abeam (the classic broadside duel).</summary>
        Vector3 Circle(Vector3 dirP, float dist, Vector3 right, float range)
        {
            float s = Mathf.Sign(Vector3.Dot(right, dirP));
            float bias = Mathf.Clamp((dist - range) * 0.6f, -45f, 45f);
            return Quaternion.AngleAxis((-90f + bias) * s, Vector3.up) * dirP;
        }

        void Lion(Vector3 dirP, float dist, Vector3 right, out Vector3 desired, out int sail)
        {
            // Straight at you until close, then a close-range broadside duel.
            if (dist > preferredRange + 25f) { desired = dirP; sail = 2; }
            else { desired = Circle(dirP, dist, right, preferredRange); sail = 1; }
        }

        void Eagle(Vector3 pos, Vector3 dirP, float dist, Vector3 right, out Vector3 desired, out int sail)
        {
            Vector3 tFwd = Ballistics.Flat(target.transform.forward);
            Vector3 fromT = -dirP; // target -> me
            float astern = Vector3.Angle(-tFwd, fromT);  // 0 = dead astern
            float abeam = Mathf.Abs(90f - Vector3.Angle(tFwd, fromT)); // 0 = right in their broadside arc
            if (astern < 55f && dist < 170f)
            {
                // In position: lay our broadside across their stern.
                desired = Circle(dirP, dist, right, preferredRange);
                sail = 1;
            }
            else
            {
                // Swing wide round to a point behind them.
                Vector3 sternPoint = target.transform.position - tFwd * (preferredRange + 20f);
                desired = Ballistics.Flat(sternPoint - pos);
                // Inside their broadside arc and close: veer out of it.
                if (abeam < 30f && dist < 200f) desired = Ballistics.Flat(desired + Vector3.Cross(Vector3.up, fromT) * 0.8f);
                sail = 2;
            }
        }

        void Rhino(Vector3 pos, Vector3 dirP, float dist, out Vector3 desired, out int sail)
        {
            sail = 2;
            if (Time.time < breakAwayUntil)
            {
                // Peel off, then come round for another run.
                desired = Quaternion.AngleAxis(50f, Vector3.up) * -dirP;
                return;
            }
            // Charge: aim where they'll be.
            var rb = target.GetComponent<Rigidbody>();
            float closing = Mathf.Max(4f, ship.ForwardSpeed + 2f);
            Vector3 lead = rb ? rb.linearVelocity * Mathf.Min(dist / closing, 6f) : Vector3.zero;
            desired = Ballistics.Flat(target.transform.position + lead - pos);
            // After a hit, or after a near pass, break away for a bit.
            if (dist < builder.length * 0.6f + 6f && Time.time - lastRamCheck > 1f)
            {
                lastRamCheck = Time.time;
                breakAwayUntil = Time.time + Random.Range(5f, 7f);
            }
        }

        /// <summary>Steer round other ships, rocks and islands.</summary>
        Vector3 Avoid(Vector3 pos, Vector3 fwd, Vector3 desired)
        {
            foreach (var h in Health.All)
            {
                if (h == null || h == health || h.IsDead) continue;
                if (navy == Navy.Rhino && target && h == target.Health) continue; // that's the point
                Vector3 away = pos - h.transform.position;
                away.y = 0f;
                float d = away.magnitude;
                if (d < 45f && d > 0.01f) desired += away / d * (1f - d / 45f) * 1.5f;
            }
            float look = builder.length * 0.5f + 60f;
            foreach (var o in Obstacle.All)
            {
                Vector3 to = o.Center - pos;
                to.y = 0f;
                float d = to.magnitude;
                float clear = o.radius + builder.beam + 12f;
                if (d - o.radius > look) continue;
                float ahead = Vector3.Dot(to, fwd);
                if (ahead < -o.radius) continue;
                float side = Vector3.Dot(to, Vector3.Cross(Vector3.up, fwd));
                if (Mathf.Abs(side) > clear) continue;
                // Turn away from the side the obstacle is on, harder the closer it is.
                float urgency = Mathf.Clamp01(1f - (d - o.radius) / look) * 2.5f;
                Vector3 sideDir = Vector3.Cross(Vector3.up, fwd) * (side > 0f ? -1f : 1f);
                desired += sideDir * urgency;
            }
            return Ballistics.Flat(desired);
        }

        void TryFire(float dist, Vector3 dirP, Vector3 right)
        {
            if (dist < fireRangeMin || dist > fireRangeMax) return;
            if (Time.time >= nextRight && Vector3.Angle(right, dirP) < fireArc)
            {
                nextRight = Time.time + broadsideReload * Random.Range(0.9f, 1.2f);
                StartCoroutine(Volley(builder.RightCannons));
            }
            else if (Time.time >= nextLeft && Vector3.Angle(-right, dirP) < fireArc)
            {
                nextLeft = Time.time + broadsideReload * Random.Range(0.9f, 1.2f);
                StartCoroutine(Volley(builder.LeftCannons));
            }
        }

        IEnumerator Volley(List<Transform> cannons)
        {
            yield return new WaitForSeconds(Random.Range(0.2f, 0.6f));
            // Gun crews misjudge: the lead is rarely perfect, and some volleys go well wide.
            bool wild = Random.value < wildVolleyChance;
            float spread = inaccuracyDeg * (wild ? 3f : 1f);
            float leadFactor = wild ? Random.Range(0.2f, 1.4f) : Random.Range(0.7f, 1.1f);
            Vector3 volleyOffset = wild ? Random.insideUnitSphere * 12f : Vector3.zero;
            foreach (var m in cannons)
            {
                if (health.IsDead || target == null || target.IsSunk) yield break;
                Vector3 aim = target.transform.position + Vector3.up * 1.5f + volleyOffset;
                float t = Vector3.Distance(m.position, aim) / (cannonSpeed * 0.9f);
                var prb = target.GetComponent<Rigidbody>();
                if (prb) aim += prb.linearVelocity * t * leadFactor;
                Vector3 v = Ballistics.LaunchVelocity(m.position, aim, cannonSpeed);
                v = Quaternion.Euler(Random.Range(-spread, spread) * 0.5f, Random.Range(-spread, spread), 0f) * v;
                FX.MuzzleFlash(m.position, v.normalized, 1f);
                Projectile.Launch(m.position, v, damagePerBall, health.team, Projectile.Kind.Cannonball).Owner = health;
                yield return new WaitForSeconds(Random.Range(0.06f, 0.14f));
            }
        }
    }
}
