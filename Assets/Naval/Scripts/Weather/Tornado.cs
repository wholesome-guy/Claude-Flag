using UnityEngine;

namespace Naval
{
    /// <summary>
    /// A waterspout: a spinning column of cloud and spray that wanders across the sea. Ships near it are
    /// whipped round and dragged in; close to the core they're lifted off the water, battered, and
    /// flung out. Spawned by the weather in wind and storms. Its path comes from its spawn parameters, so
    /// every machine moves its copy the same way; each machine pushes the ships it steers itself.
    /// </summary>
    public class Tornado : MonoBehaviour
    {
        public float reach = 95f, coreRadius = 22f, speed = 6f, lifetime = 50f;
        public float coreDamage = 14f;

        Vector3 start, dir;
        float born, seed;
        ParticleSystem column, spray;
        public static readonly System.Collections.Generic.List<Tornado> all = new();
        void OnEnable() => all.Add(this);
        void OnDisable() => all.Remove(this);

        public static Tornado Spawn(Vector3 pos, Vector3 dir, float lifetime)
        {
            if (Net.IsClient && !Net.Replaying) return null;
            if (Net.IsServing) NetSession.Instance.HostSpawnedTornado(pos, dir, lifetime);
            var go = new GameObject("Tornado");
            go.transform.position = new Vector3(pos.x, 0f, pos.z);
            var t = go.AddComponent<Tornado>();
            t.start = go.transform.position;
            t.dir = Ballistics.Flat(dir).sqrMagnitude > 0.01f ? Ballistics.Flat(dir).normalized : Vector3.forward;
            t.lifetime = lifetime;
            t.seed = pos.x * 0.013f + pos.z * 0.007f;
            return t;
        }

        float Strength
        {
            get
            {
                float age = Time.time - born;
                return Mathf.Clamp01(age / 5f) * Mathf.Clamp01((lifetime - age) / 5f);
            }
        }

        void Start()
        {
            born = Time.time;
            column = MakeColumn();
            spray = MakeSpray();
            Sfx.Play(Sfx.Kind.Splash, start, 1f);
        }

        ParticleSystem MakeColumn()
        {
            var go = new GameObject("Funnel");
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.duration = 5f;
            main.startLifetime = 4.5f;
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(9f, 20f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.9f, 0.95f, 1f, 0.6f), new Color(0.66f, 0.8f, 0.96f, 0.6f));   // white spray to sea-blue
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.maxParticles = 700;
            var em = ps.emission;
            em.rateOverTime = 140f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 5f;
            shape.rotation = new Vector3(90f, 0f, 0f);
            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.Local;
            vel.x = new ParticleSystem.MinMaxCurve(0f);
            vel.y = new ParticleSystem.MinMaxCurve(34f);
            vel.z = new ParticleSystem.MinMaxCurve(0f);
            vel.orbitalX = new ParticleSystem.MinMaxCurve(0f);
            vel.orbitalY = new ParticleSystem.MinMaxCurve(2.6f);
            vel.orbitalZ = new ParticleSystem.MinMaxCurve(0f);
            vel.radial = new ParticleSystem.MinMaxCurve(4.5f);
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.5f), new Keyframe(1f, 1.8f)));
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(0.72f, 0.86f, 1f), 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0.8f, 0.7f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = FX.SmokeMaterial;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ps.Play();
            return ps;
        }

        ParticleSystem MakeSpray()
        {
            var go = new GameObject("Spray");
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.startLifetime = 1.6f;
            main.startSpeed = new ParticleSystem.MinMaxCurve(6f, 14f);
            main.startSize = new ParticleSystem.MinMaxCurve(2.5f, 6f);
            main.startColor = new Color(0.9f, 0.95f, 1f, 0.7f);
            main.gravityModifier = 0.6f;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.maxParticles = 400;
            var em = ps.emission;
            em.rateOverTime = 90f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 55f;
            shape.radius = 14f;
            shape.rotation = new Vector3(-90f, 0f, 0f);
            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.Local;
            vel.x = new ParticleSystem.MinMaxCurve(0f);
            vel.y = new ParticleSystem.MinMaxCurve(0f);
            vel.z = new ParticleSystem.MinMaxCurve(0f);
            vel.orbitalX = new ParticleSystem.MinMaxCurve(0f);
            vel.orbitalY = new ParticleSystem.MinMaxCurve(3f);
            vel.orbitalZ = new ParticleSystem.MinMaxCurve(0f);
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = FX.SprayMaterial;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ps.Play();
            return ps;
        }

        /// <summary>Where it is: drifting along its heading with a slow weave.</summary>
        Vector3 PositionAt(float age)
        {
            Vector3 side = Vector3.Cross(Vector3.up, dir);
            return start + dir * speed * age + side * Mathf.Sin(age * 0.23f + seed) * 40f;
        }

        void Update()
        {
            float age = Time.time - born;
            if (age > lifetime) { Destroy(gameObject); return; }
            Vector3 p = PositionAt(age);
            p.y = OceanWaves.HeightAt(p);
            transform.position = p;
            float s = Strength;
            transform.localScale = Vector3.one * Mathf.Lerp(0.3f, 1f, s);
            var em = column.emission;
            em.rateOverTime = 140f * Mathf.Max(0.15f, s);
        }

        void FixedUpdate()
        {
            float s = Strength;
            if (s <= 0f) return;
            Vector3 c = transform.position;
            foreach (var h in Health.All)
            {
                if (h == null || h.IsDead) continue;
                var rb = h.GetComponent<Rigidbody>();
                if (rb == null || rb.isKinematic) continue;
                Vector3 d = rb.position - c;
                d.y = 0f;
                float r = d.magnitude;
                if (r > reach || r < 0.01f) continue;
                float f = 1f - r / reach;
                Vector3 inward = -d / r;
                Vector3 tangent = Vector3.Cross(Vector3.up, inward);
                Vector3 accel = inward * (2.5f + 9f * f * f) + tangent * 13f * f;
                // In the core: hauled up off the water (not too high), then the spin flings it out.
                if (r < coreRadius)
                {
                    float k = 1f - r / coreRadius;
                    float above = rb.position.y - OceanWaves.HeightAt(rb.position);
                    if (above < 18f) accel += Vector3.up * (Physics.gravity.magnitude * 0.9f + 7f) * k;
                    accel -= inward * 8f * k;   // the spin throws it back out
                    if (Net.IsAuthority) h.TakeDamage(coreDamage * s * Time.fixedDeltaTime, rb.position, null);
                }
                rb.AddForce(accel * s, ForceMode.Acceleration);
                rb.AddTorque(Vector3.up * 0.6f * f * s, ForceMode.Acceleration);
            }
        }

        /// <summary>0..1: how hard any tornado is pulling at this spot (for the HUD warning).</summary>
        public static float PullAt(Vector3 p)
        {
            float best = 0f;
            foreach (var t in all)
            {
                float r = Ballistics.Flat(p - t.transform.position).magnitude;
                if (r < t.reach) best = Mathf.Max(best, (1f - r / t.reach) * t.Strength);
            }
            return best;
        }
    }
}
