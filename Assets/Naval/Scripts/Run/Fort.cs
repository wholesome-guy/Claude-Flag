using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Naval
{
    /// <summary>A naval fort on an island: guns on the walls fire at any captain in range.
    /// Destroying it spills its treasure into the sea.</summary>
    [RequireComponent(typeof(Health))]
    public class Fort : MonoBehaviour
    {
        public float range = 280f;
        public float reload = 5f;
        public float damage = 8f;
        public float shotSpeed = 85f;
        public float inaccuracyDeg = 3.5f;
        [Tooltip("Chance that a shot is badly aimed.")]
        [Range(0f, 1f)] public float wildShotChance = 0.35f;
        public int treasure = 8;

        public readonly List<Transform> Guns = new();
        public Transform Keep;

        Health health;
        float[] nextShot;

        void Start()
        {
            health = GetComponent<Health>();
            health.Died += OnDied;
            nextShot = new float[Guns.Count];
            for (int i = 0; i < nextShot.Length; i++) nextShot[i] = Time.time + Random.Range(1f, reload);
        }

        void Update()
        {
            if (health.IsDead || !Net.IsAuthority) return;
            for (int i = 0; i < Guns.Count; i++)
            {
                if (Time.time < nextShot[i]) continue;
                var gun = Guns[i];
                var target = Nearest(gun.position);
                if (target == null) { nextShot[i] = Time.time + 1f; continue; }
                nextShot[i] = Time.time + reload * Random.Range(0.85f, 1.2f);
                Fire(gun, target);
            }
        }

        Captain Nearest(Vector3 from)
        {
            Captain best = null;
            float bestD = range;
            foreach (var c in Captain.All)
            {
                if (c.IsSunk || c.Escaped) continue;
                float d = Vector3.Distance(from, c.transform.position);
                if (d < bestD) { bestD = d; best = c; }
            }
            return best;
        }

        void Fire(Transform gun, Captain target)
        {
            Vector3 aim = target.transform.position + Vector3.up * 1.5f;
            float t = Vector3.Distance(gun.position, aim) / (shotSpeed * 0.9f);
            var rb = target.GetComponent<Rigidbody>();
            bool wild = Random.value < wildShotChance;
            float spread = inaccuracyDeg * (wild ? 3f : 1f);
            if (rb) aim += rb.linearVelocity * t * (wild ? Random.Range(0.2f, 1.4f) : Random.Range(0.7f, 1.1f));
            if (wild) aim += Random.insideUnitSphere * 12f;
            Vector3 v = Ballistics.LaunchVelocity(gun.position, aim, shotSpeed);
            v = Quaternion.Euler(Random.Range(-spread, spread) * 0.5f, Random.Range(-spread, spread), 0f) * v;
            gun.rotation = Quaternion.LookRotation(Ballistics.Flat(v));
            FX.MuzzleFlash(gun.position, v.normalized, 1.2f);
            Sfx.Play(Sfx.Kind.Cannon, gun.position, 0.9f);
            Projectile.Launch(gun.position, v, damage, health.team, Projectile.Kind.Cannonball).Owner = health;
        }

        void OnDied(Health h)
        {
            StartCoroutine(Collapse());
        }

        IEnumerator Collapse()
        {
            for (int i = 0; i < 5; i++)
            {
                Vector3 p = transform.position + new Vector3(Random.Range(-14f, 14f), Random.Range(6f, 16f), Random.Range(-14f, 14f));
                FX.Explosion(p, 2.2f);
                Sfx.Play(Sfx.Kind.Explosion, p, 1f);
                yield return new WaitForSeconds(0.35f);
            }
            if (Keep) FX.CreateFire(Keep, Vector3.up * 2f, 2.5f);
            // Treasure tumbles into the sea around the island.
            for (int i = 0; i < treasure; i++)
            {
                float a = Random.value * Mathf.PI * 2f;
                float r = Random.Range(48f, 62f);
                LootCrate.Spawn(transform.position + new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r));
            }
            if (Keep)
            {
                Vector3 start = Keep.localPosition;
                for (float t = 0f; t < 3f; t += Time.deltaTime)
                {
                    Keep.localPosition = start + Vector3.down * (t * 2.5f);
                    yield return null;
                }
            }
        }
    }
}
