using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Naval
{
    /// <summary>
    /// Simple enemy captain: patrols, then circles the player at broadside range and
    /// fires a volley whenever the player sits abeam. Sinks when destroyed.
    /// </summary>
    [RequireComponent(typeof(ShipController), typeof(ShipBuilder), typeof(Health))]
    public class EnemyShipAI : MonoBehaviour
    {
        public float engageRange = 280f;
        public float preferredRange = 80f;
        public float fireRangeMin = 25f, fireRangeMax = 210f;
        public float broadsideReload = 7f;
        public float damagePerBall = 5f;
        public float cannonSpeed = 80f;
        public float inaccuracyDeg = 2.2f;
        public float fireArc = 22f;
        public float sinkRemoveTime = 18f;

        public static int Sunk { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Sunk = 0;

        ShipController ship;
        ShipBuilder builder;
        Health health;
        ShipBuoyancy buoyancy;
        Transform player;
        Health playerHealth;
        Vector3 wanderTarget;
        float nextLeft, nextRight, deathTime;

        void Start()
        {
            ship = GetComponent<ShipController>();
            builder = GetComponent<ShipBuilder>();
            health = GetComponent<Health>();
            buoyancy = GetComponent<ShipBuoyancy>();
            builder.EnsureBuilt();
            var p = FindAnyObjectByType<PlayerShipInput>();
            if (p) { player = p.transform; playerHealth = p.GetComponent<Health>(); }
            health.Died += OnDied;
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
        }

        void PickWander()
        {
            Vector3 c = player ? player.position : transform.position;
            Vector2 r = Random.insideUnitCircle.normalized * Random.Range(120f, 260f);
            wanderTarget = c + new Vector3(r.x, 0f, r.y);
        }

        void Update()
        {
            if (health.IsDead)
            {
                if (Time.time - deathTime > sinkRemoveTime) Destroy(gameObject);
                return;
            }

            Vector3 pos = transform.position;
            Vector3 fwd = Ballistics.Flat(transform.forward);
            Vector3 right = Vector3.Cross(Vector3.up, fwd);
            Vector3 desired;
            int sail;

            bool engage = player && playerHealth && !playerHealth.IsDead;
            Vector3 toP = engage ? player.position - pos : Vector3.zero;
            toP.y = 0f;
            float dist = toP.magnitude;
            engage &= dist < engageRange;

            if (engage)
            {
                Vector3 dirP = toP / Mathf.Max(dist, 0.01f);
                float s = Mathf.Sign(Vector3.Dot(right, dirP));
                float bias = Mathf.Clamp((dist - preferredRange) * 0.6f, -45f, 45f);
                desired = Quaternion.AngleAxis((-90f + bias) * s, Vector3.up) * dirP;
                sail = dist > 110f ? 2 : 1;
                TryFire(dist, dirP, right);
            }
            else
            {
                if ((wanderTarget - pos).sqrMagnitude < 40f * 40f) PickWander();
                desired = Ballistics.Flat(wanderTarget - pos);
                sail = 1;
            }

            desired = AvoidOthers(pos, desired);
            float ang = Vector3.SignedAngle(fwd, desired, Vector3.up);
            ship.steerInput = Mathf.Clamp(ang / 25f, -1f, 1f);
            ship.sailLevel = Mathf.Min(sail, ship.MaxSailLevel);
        }

        Vector3 AvoidOthers(Vector3 pos, Vector3 desired)
        {
            foreach (var h in Health.All)
            {
                if (h == null || h == health || h.IsDead) continue;
                Vector3 away = pos - h.transform.position;
                away.y = 0f;
                float d = away.magnitude;
                if (d < 45f && d > 0.01f) desired += away / d * (1f - d / 45f) * 1.5f;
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
            var prb = player ? player.GetComponent<Rigidbody>() : null;
            foreach (var m in cannons)
            {
                if (health.IsDead || player == null) yield break;
                Vector3 aim = player.position + Vector3.up * 1.5f;
                float t = Vector3.Distance(m.position, aim) / (cannonSpeed * 0.9f);
                if (prb) aim += prb.linearVelocity * t;
                Vector3 v = Ballistics.LaunchVelocity(m.position, aim, cannonSpeed);
                v = Quaternion.Euler(Random.Range(-inaccuracyDeg, inaccuracyDeg) * 0.5f, Random.Range(-inaccuracyDeg, inaccuracyDeg), 0f) * v;
                FX.MuzzleFlash(m.position, v.normalized, 1f);
                Projectile.Launch(m.position, v, damagePerBall, health.team, Projectile.Kind.Cannonball);
                yield return new WaitForSeconds(Random.Range(0.06f, 0.14f));
            }
        }
    }
}
