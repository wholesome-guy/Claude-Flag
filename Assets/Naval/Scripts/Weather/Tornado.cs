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
        void OnDestroy() { foreach (var k in caught) if (k.rb) thrownUntil[k.rb] = Time.time + 3f; }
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
            em.rateOverTime = 140f * EffectsQuality.By(0.4f, 0.6f, 0.85f, 1f);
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
            em.rateOverTime = 90f * EffectsQuality.By(0.4f, 0.6f, 0.85f, 1f);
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
            em.rateOverTime = 140f * Mathf.Max(0.15f, s) * EffectsQuality.By(0.4f, 0.6f, 0.85f, 1f);
        }

        // Ships the funnel has caught: spun up the column for a few seconds, then thrown.
        class Caught { public Health h; public Rigidbody rb; public float t, angle, radius; }
        readonly System.Collections.Generic.List<Caught> caught = new();
        // Ships recently thrown (by any tornado) are left alone until they land.
        static readonly System.Collections.Generic.Dictionary<Rigidbody, float> thrownUntil = new();
        static readonly System.Collections.Generic.List<Rigidbody> airborne = new();
        const float CarryTime = 2.8f, CarryHeight = 42f, ThrowSpeed = 34f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { all.Clear(); thrownUntil.Clear(); airborne.Clear(); }

        bool IsCaught(Rigidbody rb) { foreach (var c in caught) if (c.rb == rb) return true; return false; }

        void FixedUpdate()
        {
            float s = Strength;
            float dt = Time.fixedDeltaTime;
            Vector3 c = transform.position;

            // Pull in from the outer reach; anything that reaches the core is caught.
            if (s > 0f)
                foreach (var h in Health.All)
                {
                    if (h == null || h.IsDead) continue;
                    var rb = h.GetComponent<Rigidbody>();
                    if (rb == null || rb.isKinematic || IsCaught(rb)) continue;
                    if (thrownUntil.TryGetValue(rb, out float until) && Time.time < until) continue;
                    Vector3 d = rb.position - c;
                    d.y = 0f;
                    float r = d.magnitude;
                    if (r > reach || r < 0.01f) continue;
                    float f = 1f - r / reach;
                    Vector3 inward = -d / r;
                    Vector3 tangent = Vector3.Cross(Vector3.up, inward);
                    // Strong enough to beat a keel's grip: you have to sail hard to break free.
                    rb.AddForce((inward * (7f + 30f * f * f) + tangent * 16f * f) * s, ForceMode.Acceleration);
                    rb.AddTorque(Vector3.up * 0.8f * f * s, ForceMode.Acceleration);
                    if (r < coreRadius * 1.3f && s > 0.3f)
                    {
                        caught.Add(new Caught { h = h, rb = rb, t = 0f, angle = Mathf.Atan2(d.z, d.x), radius = r });
                        Sfx.Play(Sfx.Kind.Splash, rb.position, 1f);
                        FX.Splash(rb.position, 2.4f);
                        if (h.GetComponent<Captain>() && h.GetComponent<Captain>().IsLocal) RunLog.PostLocal("Caught in the waterspout!", new Color(0.7f, 0.85f, 1f));
                    }
                }

            // Carry the caught round and up the funnel, then throw them out along the spin.
            for (int i = caught.Count - 1; i >= 0; i--)
            {
                var k = caught[i];
                if (k.rb == null || k.h == null || k.h.IsDead || k.rb.isKinematic) { caught.RemoveAt(i); continue; }
                k.t += dt;
                float u = Mathf.Clamp01(k.t / CarryTime);
                k.angle += Mathf.Lerp(1.6f, 3.2f, u) * dt;
                k.radius = Mathf.Lerp(k.radius, 9f, dt * 1.5f);
                float sea = OceanWaves.HeightAt(c);
                Vector3 want = c + new Vector3(Mathf.Cos(k.angle), 0f, Mathf.Sin(k.angle)) * k.radius
                             + Vector3.up * (sea + Mathf.SmoothStep(1f, CarryHeight, u));
                // Steer the body onto the path with its velocity, so collisions and physics still apply.
                Vector3 v = (want - k.rb.position) / Mathf.Max(dt, 0.001f);
                k.rb.linearVelocity = Vector3.Lerp(k.rb.linearVelocity, Vector3.ClampMagnitude(v, 60f), 0.25f);
                // Spin with the wind and roll about, more the higher it goes.
                k.rb.angularVelocity = new Vector3(Mathf.Sin(k.t * 2.3f) * 1.2f * u, 2.2f + 1.5f * u, Mathf.Cos(k.t * 1.7f) * 1.4f * u);
                k.h.HazardDamage(coreDamage * dt, k.rb.position, true);

                if (k.t >= CarryTime)
                {
                    Vector3 outward = new Vector3(Mathf.Cos(k.angle), 0f, Mathf.Sin(k.angle));
                    Vector3 spin = Vector3.Cross(Vector3.up, -outward);   // the direction the funnel turns
                    k.rb.linearVelocity = (outward * 0.55f + spin * 0.85f).normalized * ThrowSpeed + Vector3.up * 9f;
                    k.rb.angularVelocity = new Vector3(Random.Range(-1.5f, 1.5f), Random.Range(-2f, 2f), Random.Range(-2f, 2f));
                    thrownUntil[k.rb] = Time.time + 7f;
                    if (!airborne.Contains(k.rb)) airborne.Add(k.rb);
                    k.h.HazardDamage(coreDamage * 1.5f, k.rb.position);
                    caught.RemoveAt(i);
                }
            }
        }

        // Thrown ships hit the sea with a big splash (checked every frame by whichever tornado runs first).
        static int splashFrame = -1;
        void LateUpdate()
        {
            if (splashFrame == Time.frameCount) return;
            splashFrame = Time.frameCount;
            for (int i = airborne.Count - 1; i >= 0; i--)
            {
                var rb = airborne[i];
                if (rb == null) { airborne.RemoveAt(i); continue; }
                float sea = OceanWaves.HeightAt(rb.position);
                if (rb.position.y < sea + 1.5f && rb.linearVelocity.y < -4f)
                {
                    FX.Splash(rb.position, 3f);
                    FX.Splash(rb.position + rb.transform.forward * 7f, 2f);
                    airborne.RemoveAt(i);
                }
            }
        }

        /// <summary>Inside a funnel, where ships are caught and carried (by distance, so it also holds for the
        /// host's copy of a crewmate's ship, which the funnel doesn't carry itself).</summary>
        public static bool InFunnel(Vector3 p)
        {
            foreach (var t in all)
                if (t && Ballistics.FlatDistance(p, t.transform.position) < t.coreRadius * 1.5f) return true;
            return false;
        }

        /// <summary>0..1: how hard any tornado is pulling at this spot (for the HUD warning).</summary>
        public static float PullAt(Vector3 p)
        {
            float best = 0f;
            foreach (var t in all)
            {
                float r = Ballistics.FlatDistance(p, t.transform.position);
                if (r < t.reach) best = Mathf.Max(best, (1f - r / t.reach) * t.Strength);
            }
            return best;
        }
    }
}
