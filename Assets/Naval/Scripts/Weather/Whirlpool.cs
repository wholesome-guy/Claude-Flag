using UnityEngine;

namespace Naval
{
    /// <summary>
    /// A whirlpool: the sea sinks into a deep spinning funnel (see OceanWaves.Whirlpools). Ships caught in it
    /// are carried round faster and faster on a spiral that tightens towards the middle, heeling into the
    /// funnel and dragged down the slope; the core grinds the hull. At full sail, heading outward, you can
    /// claw your way out of the outer rings, but the further in you're drawn the harder it fights you.
    /// It grows, holds, then dies away.
    /// </summary>
    public class Whirlpool : MonoBehaviour
    {
        public float radius = 70f;
        public float depth = 12f;
        public float lifetime = 60f;
        public float growTime = 6f;
        [Tooltip("Pull reaches this many radii out.")]
        public float reach = 1.7f;
        [Tooltip("Speed (m/s) the water carries a ship round at the core, and inward at the edge / core.")]
        public float spinSpeed = 22f;
        public Vector2 inflow = new(1.2f, 4.5f);
        [Tooltip("Seconds a ship is ground in the core before the whirlpool spits it out.")]
        public float spitAfter = 4f;
        [Tooltip("Hull damage per second in the core.")]
        public float coreDamage = 12f;
        public float coreFraction = 0.3f;

        float born;
        int slot = -1;
        public static readonly System.Collections.Generic.List<Whirlpool> all = new();
        void OnEnable() => all.Add(this);
        void OnDisable() => all.Remove(this);

        /// <summary>0..1: how hard any whirlpool is pulling at this spot (for the HUD warning).</summary>
        public static float PullAt(Vector3 p)
        {
            float best = 0f;
            foreach (var w in all)
            {
                if (w == null) continue;
                float r = Ballistics.FlatDistance(p, w.center), outer = w.radius * w.reach;
                if (r < outer) best = Mathf.Max(best, (1f - r / outer) * w.Strength);
            }
            return best;
        }
        Vector3 center;

        /// <summary>Strength 0..1: grows in, holds, fades out.</summary>
        public float Strength
        {
            get
            {
                float age = Time.time - born;
                return Mathf.Clamp01(age / growTime) * Mathf.Clamp01((lifetime - age) / growTime);
            }
        }

        public static Whirlpool Spawn(Vector3 pos, float radius, float depth, float lifetime)
        {
            if (Net.IsClient && !Net.Replaying) return null;
            if (Net.IsServing) NetSession.Instance.HostSpawnedWhirlpool(pos, radius, depth, lifetime);
            var go = new GameObject("Whirlpool");
            go.transform.position = new Vector3(pos.x, 0f, pos.z);
            var w = go.AddComponent<Whirlpool>();
            w.radius = radius;
            w.depth = depth * 1.8f;   // a real funnel to fight out of
            w.lifetime = lifetime;
            return w;
        }

        void Start()
        {
            born = Time.time;
            center = transform.position;
            if (OceanWaves.Whirlpools.Count < OceanWaves.MaxWhirlpools)
            {
                slot = OceanWaves.Whirlpools.Count;
                OceanWaves.Whirlpools.Add(Vector4.zero);
            }
            else { Destroy(gameObject); return; }
            Sfx.Play(Sfx.Kind.Splash, center, 1f);
        }

        void OnDestroy()
        {
            if (slot < 0) return;
            // Free the slot: rebuild the list from whirlpools still alive.
            OceanWaves.Whirlpools.Clear();
            foreach (var w in FindObjectsByType<Whirlpool>())
            {
                if (w == this || w.slot < 0) continue;
                w.slot = OceanWaves.Whirlpools.Count;
                OceanWaves.Whirlpools.Add(Vector4.zero);
            }
        }

        void Update()
        {
            if (Time.time - born > lifetime) { Destroy(gameObject); return; }
            float s = Strength;
            if (slot >= 0 && slot < OceanWaves.Whirlpools.Count)
                OceanWaves.Whirlpools[slot] = new Vector4(center.x, center.z, radius * Mathf.Lerp(0.4f, 1f, s), depth * s);
        }

        // Time each ship has spent in the core, and ships just spat out (left alone for a moment).
        readonly System.Collections.Generic.Dictionary<Rigidbody, float> inCore = new();
        readonly System.Collections.Generic.Dictionary<Rigidbody, float> spatUntil = new();

        void FixedUpdate()
        {
            float s = Strength;
            if (s <= 0f) return;
            float dt = Time.fixedDeltaTime;
            float outer = radius * reach;
            foreach (var h in Health.All)
            {
                if (h == null || h.IsDead) continue;
                var rb = h.GetComponent<Rigidbody>();
                if (rb == null || rb.isKinematic) continue;
                if (spatUntil.TryGetValue(rb, out float until) && Time.time < until) continue;
                Vector3 d = rb.position - center;
                d.y = 0f;
                float r = d.magnitude;
                if (r > outer || r < 0.01f) { inCore.Remove(rb); continue; }
                float f = 1f - r / outer;
                Vector3 inward = -d / r;
                Vector3 tangent = Vector3.Cross(Vector3.up, inward);   // anticlockwise seen from above

                // The water itself goes round fast and creeps inward slowly, so a ship caught in it laps the
                // funnel again and again, each lap a little tighter and lower down the slope.
                float wantRound = spinSpeed * Mathf.Lerp(0.45f, 1f, Mathf.Pow(f, 0.6f));
                float wantIn = Mathf.Lerp(inflow.x, inflow.y, f * f);
                Vector3 water = tangent * wantRound + inward * wantIn;
                // Ships float in the moving water: their sails and keel push against it, so with sails furled
                // they go wherever it goes, and at full sail heading out they can still beat the slow inflow
                // near the rim. The water also turns them, as it turns round the centre.
                var sc = h.GetComponent<ShipController>();
                if (sc && !sc.remote)
                {
                    sc.AddCurrent(water * s, -wantRound / Mathf.Max(r, 8f) * s);   // anticlockwise = negative yaw in Unity
                    // Going round needs a pull to the centre (v²/r), or the ship would slide out of the turn.
                    rb.AddForce(inward * (wantRound * wantRound / Mathf.Max(r, 8f)) * s * s, ForceMode.Acceleration);
                }
                else
                {
                    Vector3 v = rb.linearVelocity; v.y = 0f;
                    rb.AddForce((water * s - v) * 1.5f, ForceMode.Acceleration);
                }
                // Heel in towards the middle, and get dragged down the slope.
                rb.AddTorque(Vector3.Cross(Vector3.up, inward) * 1.1f * f * s, ForceMode.Acceleration);
                rb.AddForce(Vector3.down * 6f * f * f * s, ForceMode.Acceleration);

                if (r < radius * coreFraction)
                {
                    // The core: the hull grinds, the ship rides half under, and after a few seconds it's spat out.
                    if (Net.IsAuthority) h.TakeDamage(coreDamage * s * dt, rb.position, null);
                    rb.AddForce(Vector3.down * 7f * s, ForceMode.Acceleration);
                    inCore.TryGetValue(rb, out float t);
                    t += dt;
                    inCore[rb] = t;
                    if (t > spitAfter)
                    {
                        rb.linearVelocity = -inward * 22f + tangent * 12f + Vector3.up * 7f;
                        rb.angularVelocity = new Vector3(Random.Range(-1f, 1f), Random.Range(-1.5f, 1.5f), Random.Range(-1f, 1f));
                        FX.Splash(rb.position, 3f);
                        inCore.Remove(rb);
                        spatUntil[rb] = Time.time + 5f;
                    }
                }
                else inCore.Remove(rb);
            }
        }
    }
}
