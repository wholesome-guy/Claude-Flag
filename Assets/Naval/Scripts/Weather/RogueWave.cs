using System.Collections.Generic;
using UnityEngine;

namespace Naval
{
    /// <summary>
    /// A rogue wave: a lone wall of water that rolls across the sea (see OceanWaves.RogueA/B), lifting
    /// and shoving every ship it passes. Meet it bow-on and you ride over it; take it side-on and it
    /// smashes into the hull. The host spawns them (WeatherDirector) and sends them to clients.
    /// </summary>
    public class RogueWave : MonoBehaviour
    {
        public Vector3 direction = Vector3.forward;
        public float height = 9f;
        public float speed = 15f;
        public float lifetime = 45f;
        [Tooltip("Width of the steep front face (m); the back slope is 2.2x longer.")]
        public float front = 16f;
        [Tooltip("Half length of the crest (m): how far it reaches either side.")]
        public float halfLength = 150f;
        [Tooltip("Shove (m/s²) at the crest.")]
        public float push = 5f;
        [Tooltip("Hull damage per metre of wave height when taken fully side-on.")]
        public float broadsideDamage = 3f;

        float born;
        int slot = -1;
        Vector3 origin;
        readonly HashSet<Health> struck = new();
        ParticleSystem spray;

        public static readonly List<RogueWave> All = new();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => All.Clear();

        float Age => Time.time - born;
        /// <summary>0..1: rises out of the sea, rolls on, then flattens.</summary>
        public float Envelope => Mathf.Clamp01(Age / 5f) * Mathf.Clamp01((lifetime - Age) / 6f);

        public static RogueWave Spawn(Vector3 origin, Vector3 direction, float height, float lifetime)
        {
            if (Net.IsClient && !Net.Replaying) return null;
            if (Net.IsServing) NetSession.Instance.HostSpawnedRogueWave(origin, direction, height, lifetime);
            var go = new GameObject("Rogue Wave");
            go.transform.position = new Vector3(origin.x, 0f, origin.z);
            var w = go.AddComponent<RogueWave>();
            w.direction = Ballistics.Flat(direction);
            w.height = height;
            w.lifetime = lifetime;
            return w;
        }

        void Start()
        {
            born = Time.time;
            origin = transform.position;
            if (OceanWaves.RogueA.Count >= OceanWaves.MaxRogues) { Destroy(gameObject); return; }
            slot = OceanWaves.RogueA.Count;
            OceanWaves.RogueA.Add(Vector4.zero);
            OceanWaves.RogueB.Add(Vector4.zero);
            All.Add(this);
            RunLog.Post("ROGUE WAVE! Turn your bow into it!", new Color(1f, 0.5f, 0.35f));
            Sfx.Play(Sfx.Kind.Thunder, Camera.main ? Camera.main.transform.position : origin, 0.5f);
            spray = MakeSpray();
        }

        /// <summary>White spray torn off the lip of the crest along its whole length.</summary>
        ParticleSystem MakeSpray()
        {
            var go = new GameObject("Crest Spray");
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.2f, 2.4f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(4f, 9f);
            main.startSize = new ParticleSystem.MinMaxCurve(2.5f, 6f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 1f, 1f, 0.8f), new Color(0.85f, 0.93f, 0.96f, 0.6f));
            main.gravityModifier = 0.5f;
            main.maxParticles = 1500;
            var em = ps.emission;
            em.rateOverTime = 0f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(halfLength * 1.5f, 0.5f, 2f);
            shape.rotation = new Vector3(-50f, 0f, 0f);   // spray goes up and forward, with the wave
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.1f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var sol = ps.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 1.6f));
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = FX.SmokeMaterial;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ps.Play();
            return ps;
        }

        void OnDestroy()
        {
            All.Remove(this);
            if (slot < 0) return;
            // Free the slot: rebuild the lists from the waves still rolling.
            OceanWaves.RogueA.Clear();
            OceanWaves.RogueB.Clear();
            foreach (var w in All)
            {
                if (w.slot < 0) continue;
                w.slot = OceanWaves.RogueA.Count;
                OceanWaves.RogueA.Add(Vector4.zero);
                OceanWaves.RogueB.Add(Vector4.zero);
            }
        }

        /// <summary>Crest strength 0..1 at a point: 1 on the crest, falling off ahead, behind and at the ends.</summary>
        public float CrestAt(Vector3 p, out float along)
        {
            Vector3 r = p - origin;
            along = r.x * direction.x + r.z * direction.z - speed * Age;
            float lat = -r.x * direction.z + r.z * direction.x;
            float w = front * 1.6f;
            return Mathf.Exp(-along * along / (w * w)) * Mathf.Exp(-lat * lat / (halfLength * halfLength)) * Envelope;
        }

        void Update()
        {
            if (Age > lifetime) { Destroy(gameObject); return; }
            if (slot < 0 || slot >= OceanWaves.RogueA.Count) return;
            OceanWaves.RogueA[slot] = new Vector4(origin.x, origin.z, direction.x, direction.z);
            OceanWaves.RogueB[slot] = new Vector4(speed * Age, height * Envelope, front, halfLength);
            if (spray)
            {
                Vector3 crest = origin + direction * (speed * Age);
                crest.y = OceanWaves.SeaLevel + height * Envelope * 0.95f;
                spray.transform.SetPositionAndRotation(crest, Quaternion.LookRotation(direction));
                var em = spray.emission;
                em.rateOverTime = Envelope * Envelope * 260f;
            }
        }

        void FixedUpdate()
        {
            if (Envelope <= 0f) return;
            foreach (var h in Health.All)
            {
                if (h == null || h.IsDead) continue;
                var rb = h.GetComponent<Rigidbody>();
                if (rb == null || rb.isKinematic) continue;
                float c = CrestAt(rb.position, out float along);
                if (c < 0.03f) continue;
                rb.AddForce(direction * push * c, ForceMode.Acceleration);

                // The crest breaks over the ship once: side-on hurts, bow- or stern-on barely does.
                if (Mathf.Abs(along) < front * 0.6f && c > 0.4f && struck.Add(h) && Net.IsAuthority)
                {
                    float broadside = 1f - Mathf.Abs(Vector3.Dot(Ballistics.Flat(rb.transform.forward), direction));
                    float dmg = height * broadsideDamage * broadside * Envelope;
                    if (dmg > 1f)
                    {
                        h.TakeDamage(dmg, rb.position, null);
                        Sfx.Play(Sfx.Kind.Splash, rb.position, 1f);
                    }
                }
            }
        }
    }
}
