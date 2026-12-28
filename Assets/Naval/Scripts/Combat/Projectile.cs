using System.Collections.Generic;
using UnityEngine;

namespace Naval
{
    /// <summary>Ballistic shot integrated by hand with ray sweeps, so fast balls never tunnel.</summary>
    public class Projectile : MonoBehaviour
    {
        public enum Kind { Cannonball, Swivel, Mortar, Fragment, BarrelFire, BarrelFrag, BarrelOil }

        public static bool IsBarrel(Kind k) => k == Kind.BarrelFire || k == Kind.BarrelFrag || k == Kind.BarrelOil;
        /// <summary>Damage tag for the balance run log.</summary>
        public static string TagOf(Kind k) => k switch { Kind.Cannonball => "cannon", Kind.Swivel => "swivel", Kind.Mortar => "mortar", Kind.Fragment => "fragment", _ => "barrel" };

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
        /// <summary>Mortar shell (Shrapnel Shells card): bursts high over the target into a rain of fragments.</summary>
        public bool Cluster;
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

        static readonly Dictionary<Health, float> nearest = new();

        static Mesh sphereMesh;
        static Material shotMat;
        static Gradient shotTrail, swivelTrail;
        static readonly Dictionary<Kind, AnimationCurve> widthCurves = new();
        static readonly Dictionary<Kind, string> shotNames = new();
        static string ShotName(Kind k) { if (!shotNames.TryGetValue(k, out var n)) shotNames[k] = n = k + " Shot"; return n; }
        static Mesh SphereMesh
        {
            get
            {
                if (!sphereMesh)
                {
                    var tmp = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    sphereMesh = tmp.GetComponent<MeshFilter>().sharedMesh;
                    DestroyImmediate(tmp);
                }
                return sphereMesh;
            }
        }

        public static Projectile Launch(Vector3 position, Vector3 velocity, float damage, int team, Kind kind, float splashRadius = 0f)
        {
            bool barrel = IsBarrel(kind);
            float size = kind switch { Kind.Mortar => 0.75f, Kind.Swivel => 0.16f, Kind.Fragment => 0.22f, _ when barrel => 1.1f, _ => 0.36f };
            GameObject go;
            if (barrel) go = BarrelModel.Create(kind, size * 1.15f, kind + " Shot");
            else
            {
                // A plain mesh renderer (CreatePrimitive made a collider only to destroy it, every shot).
                go = new GameObject(ShotName(kind));
                go.AddComponent<MeshFilter>().sharedMesh = SphereMesh;
                go.transform.localScale = Vector3.one * size;
                if (!shotMat) shotMat = ShipMaterials.Lit(new Color(0.06f, 0.06f, 0.06f), 0.5f);
                go.AddComponent<MeshRenderer>().sharedMaterial = shotMat;
            }
            go.transform.position = position;
            var mr = go.GetComponent<MeshRenderer>();
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            var trailGo = new GameObject("Trail");
            trailGo.transform.SetParent(go.transform, false);
            var tr = trailGo.AddComponent<TrailRenderer>();
            tr.sharedMaterial = FX.SmokeMaterial;
            tr.time = kind == Kind.Mortar ? 2.4f : barrel ? 0.25f : kind == Kind.Fragment ? 0.35f : 0.7f;
            tr.minVertexDistance = 0.5f;
            // Shared per kind (the setters copy them): built once, not on every shot.
            if (!widthCurves.TryGetValue(kind, out var curve))
                widthCurves[kind] = curve = new AnimationCurve(new Keyframe(0f, size * 1.4f), new Keyframe(1f, size * 4f));
            tr.widthCurve = curve;
            var grad = kind == Kind.Swivel ? swivelTrail : shotTrail;
            if (grad == null)
            {
                grad = new Gradient();
                grad.SetKeys(
                    new[] { new GradientColorKey(new Color(0.85f, 0.85f, 0.85f), 0f), new GradientColorKey(new Color(0.7f, 0.7f, 0.7f), 1f) },
                    new[] { new GradientAlphaKey(kind == Kind.Swivel ? 0.25f : 0.5f, 0f), new GradientAlphaKey(0f, 1f) });
                if (kind == Kind.Swivel) swivelTrail = grad; else shotTrail = grad;
            }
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

        public static Color BarrelColor(Kind k) => k switch
        {
            Kind.BarrelFire => new Color(0.7f, 0.18f, 0.08f),
            Kind.BarrelOil => new Color(0.12f, 0.1f, 0.08f),
            _ => new Color(0.5f, 0.32f, 0.14f),
        };

        // By Start the shooter has set Owner and Incendiary, so the shot can be sent on whole.
        void Start()
        {
            if (sendOnStart) NetSession.ShotFired(this);
            // Enemy mortar shells show where they'll land, so there's time to steer out of the way.
            if (kind == Kind.Mortar && team != 0) ImpactMarker.Show(PredictLanding(LaunchPosition, LaunchVelocity), Mathf.Max(6f, splashRadius), FlightTime(LaunchPosition, LaunchVelocity));
        }

        /// <summary>Where a shot meets the sea (flat sea), and how long it takes to get there.</summary>
        public static Vector3 PredictLanding(Vector3 p, Vector3 v)
        {
            const float step = 0.05f;
            for (int i = 0; i < 600; i++)
            {
                v += Ballistics.G * step * Vector3.down;
                p += v * step;
                if (p.y < OceanWaves.SeaLevel && v.y < 0f) break;
            }
            p.y = OceanWaves.SeaLevel;
            return p;
        }

        static float FlightTime(Vector3 p, Vector3 v)
        {
            // Solve p.y + v.y t - g t^2 / 2 = sea for the later root.
            float g = Ballistics.G, h = p.y - OceanWaves.SeaLevel;
            float disc = v.y * v.y + 2f * g * h;
            return disc < 0f ? 3f : (v.y + Mathf.Sqrt(disc)) / g;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            age += dt;
            if (age > 15f) { Finish(); return; }

            Vector3 pos = transform.position;
            // Shrapnel shells burst on the way down, high over the target.
            if (Cluster && velocity.y < 0f && pos.y - OceanWaves.SeaLevel < 45f) { Burst(pos); return; }
            if (IsBarrel(kind)) transform.Rotate(220f * dt, 90f * dt, 0f, Space.Self);
            Vector3 next = pos + velocity * dt + 0.5f * Ballistics.G * dt * dt * Vector3.down;
            velocity += Ballistics.G * dt * Vector3.down;

            Vector3 delta = next - pos;
            float len = delta.magnitude;
            if (len > 1e-4f)
            {
                // No allocation per projectile per frame: a shared buffer, sorted by distance in place.
                int n = Physics.RaycastNonAlloc(pos, delta / len, rayHits, len, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                for (int i = 1; i < n; i++)
                {
                    var x = rayHits[i]; int j = i - 1;
                    while (j >= 0 && rayHits[j].distance > x.distance) { rayHits[j + 1] = rayHits[j]; j--; }
                    rayHits[j + 1] = x;
                }
                for (int i = 0; i < n; i++)
                {
                    var hit = rayHits[i];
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
            // A barrel's blast (Detonate, below) already hurts the ship it lands on: no second hit.
            if (!VisualOnly && target != null && !target.IsDead && !IsBarrel(kind))
            {
                target.TakeDamage(damage, point, Owner, TagOf(kind));
                if (Incendiary) Burning.Ignite(target, Owner);
            }

            if (IsBarrel(kind))
            {
                // Dropped onto a ship: it goes off right there.
                FloatingBarrel.Detonate(kind, point, damage, team, Owner, VisualOnly);
            }
            else if (kind == Kind.Mortar || kind == Kind.Fragment)
            {
                FX.Explosion(point, kind == Kind.Mortar ? 1.6f : 0.7f);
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
            if (IsBarrel(kind))
            {
                // Barrels float: a mine that goes off when an enemy ship comes close.
                FX.Splash(point, 0.8f, true);
                FloatingBarrel.Spawn(kind, point, damage, team, Owner, VisualOnly);
            }
            else if (kind == Kind.Mortar || kind == Kind.Fragment)
            {
                FX.Splash(point, kind == Kind.Mortar ? 2.2f : 0.8f, kind == Kind.Fragment);
                FX.Explosion(point + Vector3.up * 0.5f, kind == Kind.Mortar ? 1f : 0.5f);
                AreaDamage(point, null);
            }
            else
            {
                FX.Splash(point, kind == Kind.Swivel ? 0.4f : 1f);
            }
            Finish();
        }

        static readonly RaycastHit[] rayHits = new RaycastHit[32];

        void AreaDamage(Vector3 point, Health alreadyHit)
        {
            if (splashRadius <= 0f || VisualOnly) return;
            // Nearest part of each ship's hull, whichever of its colliders that is.
            nearest.Clear();
            foreach (var col in Physics.OverlapSphere(point, splashRadius, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                var h = col.GetComponentInParent<Health>();
                if (h == null || h == alreadyHit || !h.CanBeHurtBy(team, Owner) || h.IsDead) continue;
                float dist = Vector3.Distance(point, col.ClosestPoint(point));
                if (!nearest.TryGetValue(h, out float had) || dist < had) nearest[h] = dist;
            }
            // A copy: a ship sinking here can set off another blast that reuses the dictionary.
            foreach (var kv in new List<KeyValuePair<Health, float>>(nearest))
            {
                var h = kv.Key;
                if (h == null || h.IsDead) continue;
                float d = kv.Value;
                float falloff = Mathf.Clamp01(1f - d / splashRadius);
                Health.SplashHit = true;
                try { h.TakeDamage(damage * Mathf.Lerp(0.35f, 1f, falloff), point, Owner, TagOf(kind)); } finally { Health.SplashHit = false; }
                if (Incendiary) Burning.Ignite(h, Owner);
            }
        }

        /// <summary>Shrapnel shell: an airburst that rains fragments over a wide circle. Every machine bursts its
        /// own copy (the fragments aren't sent); only the host's fragments do damage.</summary>
        void Burst(Vector3 pos)
        {
            FX.Explosion(pos, 1.4f);
            Sfx.Play(Sfx.Kind.Mortar, pos, 0.8f);
            const int n = 9;
            Vector3 drift = new Vector3(velocity.x, 0f, velocity.z) * 0.35f;
            // Seeded from the launch, which every machine shares, so the fragments fall in the same places.
            var rng = new System.Random(LaunchPosition.GetHashCode() ^ (LaunchVelocity.GetHashCode() * 31));
            float Rand(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            bool was = FromNetwork;
            FromNetwork = true;   // not sent on: everyone makes their own
            try
            {
                for (int i = 0; i < n; i++)
                {
                    float a = (i + Rand(0f, 0.6f)) / n * Mathf.PI * 2f;
                    float spread = Rand(5f, 11f);
                    Vector3 v = drift + new Vector3(Mathf.Cos(a) * spread, Rand(-14f, -6f), Mathf.Sin(a) * spread);
                    var f = Launch(pos, v, damage * 0.4f, team, Kind.Fragment, Mathf.Max(4f, splashRadius * 0.5f));
                    f.Owner = Owner;
                    f.Incendiary = Incendiary;
                    f.VisualOnly = VisualOnly;
                }
            }
            finally { FromNetwork = was; }
            Finish();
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
