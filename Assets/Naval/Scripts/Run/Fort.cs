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

        /// <summary>Muzzles of the yard mortars (WorldProps.FortIsland). Two at most fire in a volley; the next
        /// volley waits for those shells to land.</summary>
        public readonly List<Transform> Mortars = new();
        [Header("Mortars in the yard")]
        public float mortarRangeMin = 60f, mortarRangeMax = 340f;
        public float mortarReload = 13f, mortarDamage = 14f, mortarRadius = 9f;
        [Tooltip("Seconds between one volley's shells landing and the next volley.")]
        public float mortarGap = 4f;
        public const int MortarsAtOnce = 2;
        float[] nextMortar;
        float nextVolley;

        Health health;
        float[] nextShot;

        void Start()
        {
            health = GetComponent<Health>();
            health.Died += OnDied;
            nextShot = new float[Guns.Count];
            for (int i = 0; i < nextShot.Length; i++) nextShot[i] = Time.time + Random.Range(1f, reload);
            nextMortar = new float[Mortars.Count];
            for (int i = 0; i < nextMortar.Length; i++) nextMortar[i] = Time.time + Random.Range(2f, mortarReload);
            nextVolley = Time.time + Random.Range(5f, 9f);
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
            UpdateMortars();
        }

        // ---------- mortars ----------

        static readonly List<int> loaded = new();

        /// <summary>A volley of at most <see cref="MortarsAtOnce"/> loaded mortars at the nearest captain in mortar range.
        /// The next volley waits until these shells are down, so never more than two are in the air.</summary>
        void UpdateMortars()
        {
            if (Mortars.Count == 0 || Time.time < nextVolley) return;
            var target = NearestCaptain(transform.position, mortarRangeMin, mortarRangeMax);
            if (target == null) { nextVolley = Time.time + 1f; return; }

            loaded.Clear();
            for (int i = 0; i < Mortars.Count; i++) if (Mortars[i] && Time.time >= nextMortar[i]) loaded.Add(i);
            if (loaded.Count == 0) { nextVolley = Time.time + 0.5f; return; }

            float landed = 0f;
            for (int n = 0; n < MortarsAtOnce && loaded.Count > 0; n++)
            {
                int pick = Random.Range(0, loaded.Count);
                int i = loaded[pick];
                loaded.RemoveAt(pick);
                nextMortar[i] = Time.time + mortarReload * Random.Range(0.9f, 1.2f);
                landed = Mathf.Max(landed, FireMortar(Mortars[i], target, n * 0.45f));
            }
            nextVolley = Time.time + landed + mortarGap;
        }

        /// <summary>Lobs one shell (after <paramref name="delay"/> s) and returns when it will land, counted from now.</summary>
        float FireMortar(Transform muzzle, Captain target, float delay)
        {
            float dist = Ballistics.FlatDistance(muzzle.position, target.transform.position);
            float flight = Mathf.Lerp(4f, 6f, Mathf.InverseLerp(mortarRangeMin, mortarRangeMax, dist));
            StartCoroutine(Lob(muzzle, target, flight, delay));
            return delay + flight;
        }

        IEnumerator Lob(Transform muzzle, Captain target, float flight, float delay)
        {
            if (delay > 0f) yield return new WaitForSeconds(delay);
            if (health.IsDead || muzzle == null || target == null || target.IsSunk) yield break;
            // Lead the target, badly: the red ring on the water gives time to dodge. Spread follows the fort's
            // accuracy, which the difficulty already tunes.
            Vector3 tPos = target.transform.position;
            tPos += Ballistics.FlatVec(VelocityOf(target)) * flight * Random.Range(0.5f, 1.1f);
            Vector2 off = Random.insideUnitCircle * inaccuracyDeg * 2.6f;
            Vector3 p = new Vector3(tPos.x + off.x, OceanWaves.SeaLevel, tPos.z + off.y);
            Vector3 from = muzzle.position;
            Vector3 v = Ballistics.VelocityForTime(from, p, flight);
            FX.MuzzleFlash(from, v.normalized, 1.6f);
            Sfx.Play(Sfx.Kind.Mortar, from, 1f);
            Projectile.Launch(from, v, mortarDamage, health.team, Projectile.Kind.Mortar, mortarRadius).Owner = health;
        }

        static Captain NearestCaptain(Vector3 from, float min, float max)
        {
            Captain best = null;
            float bestD = max;
            foreach (var c in Captain.All)
            {
                if (c.IsSunk || c.Escaped) continue;
                float d = Ballistics.FlatDistance(from, c.transform.position);
                if (d >= min && d < bestD) { bestD = d; best = c; }
            }
            return best;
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

        /// <summary>How fast the target sails. A co-op client's ship is a kinematic copy on the host: its rigidbody
        /// reads zero, the copy knows the real speed.</summary>
        static Vector3 VelocityOf(Captain target) => Health.VelocityOf(target);

        void Fire(Transform gun, Captain target)
        {
            Vector3 aim = target.transform.position + Vector3.up * 1.5f;
            float t = Vector3.Distance(gun.position, aim) / (shotSpeed * 0.9f);
            bool wild = Random.value < wildShotChance;
            float spread = inaccuracyDeg * (wild ? 3f : 1f);
            aim += VelocityOf(target) * t * (wild ? Random.Range(0.2f, 1.4f) : Random.Range(0.7f, 1.1f));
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
