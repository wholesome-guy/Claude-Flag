using System.Collections.Generic;
using UnityEngine;

namespace Naval
{
    /// <summary>
    /// A barrel dropped over the stern: it bobs on the swell as a mine and goes off when an enemy ship
    /// comes close (or after a while).
    /// <list type="bullet">
    /// <item>Fragment barrel: a big blast of splinters and nails.</item>
    /// <item>Fire barrel: sets everything nearby burning, and lights any oil on the water.</item>
    /// <item>Oil barrel: spills a slick; ships in it slide and lose their steering (see ShipController.Oil).</item>
    /// </list>
    /// Every machine floats its own copy; only the host's (not <see cref="visualOnly"/>) does damage.
    /// </summary>
    public class FloatingBarrel : MonoBehaviour
    {
        public const float TriggerRadius = 11f, Life = 25f;

        Projectile.Kind kind;
        float damage, born;
        int team;
        Health owner;
        bool visualOnly;
        Vector3 drift;
        Telegraph ring;   // enemy barrels: a red disc the size of the blast, brightening as it's about to go
        bool fireShip;    // Fire Ships card: sails at the nearest enemy instead of waiting
        Health prey;
        float nextPreyScan;
        public const float FireShipSpeed = 15f, FireShipLife = 22f, FireShipHunt = 170f;

        static readonly List<Health> scratch = new();

        public static void Spawn(Projectile.Kind kind, Vector3 at, float damage, int team, Health owner, bool visualOnly)
        {
            var go = kind == Projectile.Kind.BarrelFireShip ? FireShipModel.Create("Fire ship (floating)") : BarrelModel.Create(kind, 1.4f, kind + " (floating)");
            go.transform.position = at;
            go.transform.rotation = Quaternion.Euler(90f, Random.value * 360f, 0f);
            var b = go.AddComponent<FloatingBarrel>();
            b.kind = kind; b.damage = damage; b.team = team; b.owner = owner; b.visualOnly = visualOnly;
            b.born = Time.time;
            b.drift = new Vector3(Random.Range(-0.4f, 0.4f), 0f, Random.Range(-0.4f, 0.4f));
            if (team != 0) b.ring = Telegraph.Disc(at, go.transform, BlastRadius(kind), Life + 1f);
            if (kind == Projectile.Kind.BarrelFireShip)
            {
                // A boat full of powder and dynamite, already burning (FireShipModel), sitting upright and steering itself.
                b.fireShip = true;
                go.transform.rotation = Quaternion.Euler(0f, Random.value * 360f, 0f);
            }
        }

        static float BlastRadius(Projectile.Kind kind) => kind switch
        {
            Projectile.Kind.BarrelFire => 12f,
            Projectile.Kind.BarrelOil => 17f,
            Projectile.Kind.BarrelFireShip => 15f,
            _ => 14f,
        };

        void OnDestroy() { if (ring) ring.Stop(); }

        void Update()
        {
            if (fireShip) Hunt();
            Vector3 p = transform.position + drift * Time.deltaTime;
            p.y = OceanWaves.HeightAtVisual(p) + 0.2f + Mathf.Sin(Time.time * 2.3f + born) * 0.12f;
            transform.position = p;
            if (!fireShip) transform.Rotate(0f, 0f, 25f * Time.deltaTime, Space.Self);

            bool go = Time.time - born > (fireShip ? FireShipLife : Life);
            float nearest = float.MaxValue;
            if (!go)
                foreach (var h in Health.All)
                {
                    if (h == null || h.IsDead || h.team == team) continue;
                    var col = h.HullCollider;
                    Vector3 c = col ? col.ClosestPoint(p) : h.transform.position;
                    c.y = p.y;
                    float d2 = (c - p).sqrMagnitude;
                    if (d2 < nearest) nearest = d2;
                    if (d2 < TriggerRadius * TriggerRadius) { go = true; break; }
                }
            // The ring grows hotter as a ship closes on it, or as its fuse runs out.
            if (ring)
            {
                float near = 1f - Mathf.Clamp01((Mathf.Sqrt(nearest) - TriggerRadius) / 45f);
                float fuse = Mathf.InverseLerp(Life - 6f, Life, Time.time - born);
                ring.Intensity = Mathf.Max(near, fuse);
            }
            if (go)
            {
                Detonate(kind, p, damage, team, owner, visualOnly);
                Destroy(gameObject);
            }
        }

        /// <summary>Fire ship: steer for the nearest enemy within <see cref="FireShipHunt"/> m, picking again now and then.</summary>
        void Hunt()
        {
            Vector3 p = transform.position;
            if (Time.time >= nextPreyScan || prey == null || prey.IsDead)
            {
                nextPreyScan = Time.time + 0.5f;
                prey = null;
                float best = FireShipHunt;
                foreach (var h in Health.All)
                {
                    if (h == null || h.IsDead || h.team == team || !h.CanBeHurtBy(team, owner)) continue;
                    float d = Ballistics.FlatDistance(h.transform.position, p);
                    if (d < best) { best = d; prey = h; }
                }
            }
            // Eases up to speed after the drop, then holds a course for the prey (or just drifts on).
            float speed = FireShipSpeed * Mathf.Clamp01((Time.time - born) / 1.5f);
            Vector3 want = prey ? Ballistics.FlatVec(prey.transform.position - p).normalized * speed : Ballistics.FlatVec(drift).normalized * speed * 0.4f;
            drift = Vector3.MoveTowards(drift, want, 12f * Time.deltaTime);
            if (drift.sqrMagnitude > 0.1f) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(drift), 4f * Time.deltaTime);
        }

        /// <summary>A barrel goes off here.</summary>
        public static void Detonate(Projectile.Kind kind, Vector3 at, float damage, int team, Health owner, bool visualOnly)
        {
            switch (kind)
            {
                case Projectile.Kind.BarrelFire:
                    FX.Explosion(at + Vector3.up, 1.6f);
                    FX.Splash(at, 1.4f, true);
                    Area(at, 12f, damage * 0.45f, team, owner, visualOnly, true);
                    OilSlick.IgniteNear(at, 18f);
                    OilSlick.Spawn(at, 9f, 7f, true, team, owner, visualOnly);   // a pool of burning pitch
                    break;
                case Projectile.Kind.BarrelOil:
                    FX.Splash(at, 1.6f);
                    OilSlick.Spawn(at, 17f, 18f, false, team, owner, visualOnly);
                    break;
                case Projectile.Kind.BarrelFireShip:
                    // A fire ship goes up bigger than a fire barrel: blast, burning, and a wide pool of pitch.
                    FX.Explosion(at + Vector3.up, 2.2f);
                    FX.Splash(at, 1.8f, true);
                    Area(at, 15f, damage * 0.8f, team, owner, visualOnly, true);
                    OilSlick.IgniteNear(at, 22f);
                    OilSlick.Spawn(at, 12f, 8f, true, team, owner, visualOnly);
                    break;
                case Projectile.Kind.BarrelSmoke:
                    FX.Splash(at, 1f, true);
                    SmokeCloud.Spawn(at, team);
                    break;
                default:
                    FX.Explosion(at + Vector3.up, 2.3f);
                    FX.Splash(at, 2f);
                    FX.Splinters(at + Vector3.up, Vector3.up, 1.6f);
                    Area(at, 14f, damage, team, owner, visualOnly, false);
                    break;
            }
        }

        static void Area(Vector3 at, float radius, float damage, int team, Health owner, bool visualOnly, bool fire)
        {
            if (visualOnly || damage <= 0f) return;
            scratch.Clear();
            foreach (var col in Physics.OverlapSphere(at, radius, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                var h = col.GetComponentInParent<Health>();
                if (h == null || h.IsDead || scratch.Contains(h) || !h.CanBeHurtBy(team, owner)) continue;
                scratch.Add(h);
                float d = Mathf.Min(Ballistics.HullDistance(h, at), radius);   // nearest part of the hull, not the first collider found
                Health.SplashHit = true;
                try { h.TakeDamage(damage * Mathf.Lerp(0.4f, 1f, Mathf.Clamp01(1f - d / radius)), at, owner, "barrel"); } finally { Health.SplashHit = false; }
                if (fire) Burning.Ignite(h, owner);
            }
        }
    }
}
