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
            RunLog.PostLocal("ROGUE WAVE! Turn your bow into it!", new Color(1f, 0.5f, 0.35f));   // every machine builds the wave, so each says it once
            Sfx.Play(Sfx.Kind.WaveRoar, Camera.main ? Camera.main.transform.position : origin, 0.8f);
            spray = MakeSpray();
        }

        ParticleSystem lip, veil, faceFoam;

        /// <summary>
        /// The breaking crest, in three layers along its whole length: droplets thrown off the lip
        /// (stretched, falling down the face), a thin veil of spindrift blown back over the top, and
        /// foam streaming down the steep front.
        /// </summary>
        ParticleSystem MakeSpray()
        {
            float len = halfLength * 1.5f;
            lip = Layer("Crest Lip", 1400, FX.SmokeMaterial, new Vector3(len, 0.4f, 1.5f), new Vector3(-35f, 0f, 0f));
            var m = lip.main;
            m.startLifetime = new ParticleSystem.MinMaxCurve(0.9f, 1.7f);
            m.startSpeed = new ParticleSystem.MinMaxCurve(5f, 11f);
            m.startSize = new ParticleSystem.MinMaxCurve(0.25f, 0.6f);
            m.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 1f, 1f, 0.95f), new Color(0.84f, 0.93f, 0.97f, 0.85f));
            m.gravityModifier = 1.2f;
            var lr = lip.GetComponent<ParticleSystemRenderer>();
            lr.renderMode = ParticleSystemRenderMode.Stretch;
            lr.velocityScale = 0.08f;
            lr.lengthScale = 1.5f;

            veil = Layer("Crest Veil", 500, FX.SprayMaterial, new Vector3(len, 0.6f, 2f), new Vector3(-150f, 0f, 0f));
            m = veil.main;
            m.startLifetime = new ParticleSystem.MinMaxCurve(1.6f, 3f);
            m.startSpeed = new ParticleSystem.MinMaxCurve(3f, 7f);
            m.startSize = new ParticleSystem.MinMaxCurve(2f, 4.5f);
            m.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            m.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 1f, 1f, 0.5f), new Color(0.88f, 0.94f, 0.98f, 0.35f));
            m.gravityModifier = 0.12f;
            var sol = veil.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.5f, 1f, 1.6f));
            var rol = veil.rotationOverLifetime;
            rol.enabled = true;
            rol.z = new ParticleSystem.MinMaxCurve(-0.6f, 0.6f);

            faceFoam = Layer("Crest Foam", 700, FX.FoamMaterial, new Vector3(len, 0.3f, 1f), new Vector3(60f, 0f, 0f));
            m = faceFoam.main;
            m.startLifetime = new ParticleSystem.MinMaxCurve(0.9f, 1.6f);
            m.startSpeed = new ParticleSystem.MinMaxCurve(4f, 8f);
            m.startSize = new ParticleSystem.MinMaxCurve(2.5f, 5f);
            m.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            m.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 1f, 1f, 0.85f), new Color(0.9f, 0.96f, 1f, 0.7f));
            m.gravityModifier = 0.6f;
            sol = faceFoam.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.7f, 1f, 1.4f));
            return lip;
        }

        ParticleSystem Layer(string name, int max, Material mat, Vector3 box, Vector3 tilt)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = max;
            var em = ps.emission;
            em.rateOverTime = 0f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = box;
            shape.rotation = tilt;
            // Spray rides on with the wave for a moment before it falls behind.
            var inherit = ps.inheritVelocity;
            inherit.enabled = true;
            inherit.mode = ParticleSystemInheritVelocityMode.Initial;
            inherit.curve = 0.8f;
            var col = ps.colorOverLifetime;
            col.enabled = true;
            col.color = FX.WindGradient(Color.white);
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat;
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
                var rot = Quaternion.LookRotation(direction);
                float e2 = Envelope * Envelope;
                // Each layer rides the crest, so its spray inherits the wave's speed.
                Layer(lip, crest, rot, e2 * 420f, 0f);
                Layer(veil, crest, rot, e2 * 90f, 0.6f);
                Layer(faceFoam, crest, rot, e2 * 160f, -height * 0.25f);
            }
        }

        void Layer(ParticleSystem ps, Vector3 crest, Quaternion rot, float rate, float dy)
        {
            if (!ps) return;
            ps.transform.SetPositionAndRotation(crest + Vector3.up * dy * Envelope, rot);
            var em = ps.emission;
            em.rateOverTime = rate;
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
                if (Mathf.Abs(along) < front * 0.6f && c > 0.4f && struck.Add(h))
                {
                    float broadside = 1f - Mathf.Abs(Vector3.Dot(Ballistics.Flat(rb.transform.forward), direction));
                    float dmg = height * broadsideDamage * broadside * Envelope;
                    if (dmg > 1f)
                    {
                        h.HazardDamage(dmg, rb.position);
                        Sfx.Play(Sfx.Kind.Splash, rb.position, 1f);
                    }
                }
            }
        }
    }
}
