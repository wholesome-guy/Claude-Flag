using System.Collections.Generic;
using UnityEngine;

namespace Naval
{
    /// <summary>Ballistic shot integrated by hand with ray sweeps, so fast balls never tunnel.</summary>
    public class Projectile : MonoBehaviour
    {
        public enum Kind { Cannonball, Swivel, Mortar }

        Vector3 velocity;
        float damage;
        float splashRadius;
        int team;
        Kind kind;
        float age;
        TrailRenderer trail;

        /// <summary>The ship that fired this (gets the kill credit). Never hit by its own shot.</summary>
        public Health Owner;
        /// <summary>Sets what it hits on fire.</summary>
        public bool Incendiary;
        /// <summary>Only for show: a client's copy of a shot. The host's copy does the damage.</summary>
        public bool VisualOnly;
        /// <summary>Set while creating a copy of a shot that came over the network, so it isn't sent on again.</summary>
        public static bool FromNetwork;

        public Vector3 LaunchPosition { get; private set; }
        public Vector3 LaunchVelocity { get; private set; }
        public float Damage => damage;
        public int Team => team;
        public Kind ShotKind => kind;
        public float SplashRadius => splashRadius;
        bool sendOnStart;

        static readonly List<Health> scratch = new();

        public static Projectile Launch(Vector3 position, Vector3 velocity, float damage, int team, Kind kind, float splashRadius = 0f)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = kind + " Shot";
            DestroyImmediate(go.GetComponent<Collider>());
            float size = kind switch { Kind.Mortar => 0.75f, Kind.Swivel => 0.16f, _ => 0.36f };
            go.transform.localScale = Vector3.one * size;
            go.transform.position = position;
            var mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = ShipMaterials.Lit(new Color(0.06f, 0.06f, 0.06f), 0.5f);
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            var trailGo = new GameObject("Trail");
            trailGo.transform.SetParent(go.transform, false);
            var tr = trailGo.AddComponent<TrailRenderer>();
            tr.sharedMaterial = FX.SmokeMaterial;
            tr.time = kind == Kind.Mortar ? 1.4f : 0.7f;
            tr.minVertexDistance = 0.5f;
            tr.widthCurve = new AnimationCurve(new Keyframe(0f, size * 1.4f), new Keyframe(1f, size * 4f));
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(new Color(0.85f, 0.85f, 0.85f), 0f), new GradientColorKey(new Color(0.7f, 0.7f, 0.7f), 1f) },
                new[] { new GradientAlphaKey(kind == Kind.Swivel ? 0.25f : 0.5f, 0f), new GradientAlphaKey(0f, 1f) });
            tr.colorGradient = grad;
            tr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            var p = go.AddComponent<Projectile>();
            p.velocity = velocity;
            p.damage = damage;
            p.team = team;
            p.kind = kind;
            p.splashRadius = splashRadius;
            p.trail = tr;
            p.LaunchPosition = position;
            p.LaunchVelocity = velocity;
            p.VisualOnly = Net.IsClient;
            p.sendOnStart = Net.Online && !FromNetwork;
            return p;
        }

        // By Start the shooter has set Owner and Incendiary, so the shot can be sent on whole.
        void Start()
        {
            if (sendOnStart) NetSession.ShotFired(this);
        }

        void Update()
        {
            float dt = Time.deltaTime;
            age += dt;
            if (age > 15f) { Finish(); return; }

            Vector3 pos = transform.position;
            Vector3 next = pos + velocity * dt + 0.5f * Ballistics.G * dt * dt * Vector3.down;
            velocity += Ballistics.G * dt * Vector3.down;

            Vector3 delta = next - pos;
            float len = delta.magnitude;
            if (len > 1e-4f)
            {
                var hits = Physics.RaycastAll(pos, delta / len, len, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
                foreach (var hit in hits)
                {
                    var h = hit.collider.GetComponentInParent<Health>();
                    if (h != null && !h.CanBeHurtBy(team, Owner)) continue;
                    HitSolid(hit.point, hit.normal, h);
                    return;
                }
            }

            float water = OceanWaves.HeightAt(next);
            if (next.y < water)
            {
                HitWater(new Vector3(next.x, water, next.z));
                return;
            }

            transform.position = next;
        }

        void HitSolid(Vector3 point, Vector3 normal, Health target)
        {
            if (!VisualOnly && target != null && !target.IsDead)
            {
                target.TakeDamage(damage, point, Owner);
                if (Incendiary) Burning.Ignite(target, Owner);
            }

            if (kind == Kind.Mortar)
            {
                FX.Explosion(point, 1.6f);
                AreaDamage(point, target);
            }
            else
            {
                FX.Splinters(point, normal, kind == Kind.Swivel ? 0.5f : 1f);
                if (target != null) FX.Explosion(point, kind == Kind.Swivel ? 0.35f : 0.6f);
            }
            Finish();
        }

        void HitWater(Vector3 point)
        {
            if (kind == Kind.Mortar)
            {
                FX.Splash(point, 2.2f);
                FX.Explosion(point + Vector3.up * 0.5f, 1f);
                AreaDamage(point, null);
            }
            else
            {
                FX.Splash(point, kind == Kind.Swivel ? 0.4f : 1f);
            }
            Finish();
        }

        void AreaDamage(Vector3 point, Health alreadyHit)
        {
            if (splashRadius <= 0f || VisualOnly) return;
            scratch.Clear();
            foreach (var col in Physics.OverlapSphere(point, splashRadius, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                var h = col.GetComponentInParent<Health>();
                if (h == null || h == alreadyHit || !h.CanBeHurtBy(team, Owner) || h.IsDead || scratch.Contains(h)) continue;
                scratch.Add(h);
                float d = Vector3.Distance(point, col.ClosestPoint(point));
                float falloff = Mathf.Clamp01(1f - d / splashRadius);
                h.TakeDamage(damage * Mathf.Lerp(0.35f, 1f, falloff), point, Owner);
                if (Incendiary) Burning.Ignite(h, Owner);
            }
        }

        void Finish()
        {
            if (trail != null)
            {
                trail.transform.SetParent(null, true);
                trail.emitting = false;
                Destroy(trail.gameObject, trail.time + 0.1f);
            }
            Destroy(gameObject);
        }
    }
}
