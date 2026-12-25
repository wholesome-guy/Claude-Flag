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
        [Tooltip("Inward pull (m/s²) at the edge of the reach and at the centre.")]
        public Vector2 pull = new(1f, 4.5f);
        [Tooltip("Swirl (m/s²) at full strength.")]
        public float swirl = 4f;
        [Tooltip("Speed (m/s) the water carries a ship round at the core, and inward at the edge / core.")]
        public float spinSpeed = 15f;
        public Vector2 inflow = new(2.5f, 9f);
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
                float r = Ballistics.Flat(p - w.center).magnitude, outer = w.radius * w.reach;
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

        void FixedUpdate()
        {
            float s = Strength;
            if (s <= 0f) return;
            float outer = radius * reach;
            foreach (var h in Health.All)
            {
                if (h == null || h.IsDead) continue;
                var rb = h.GetComponent<Rigidbody>();
                if (rb == null || rb.isKinematic) continue;
                Vector3 d = rb.position - center;
                d.y = 0f;
                float r = d.magnitude;
                if (r > outer || r < 0.01f) continue;
                float f = 1f - r / outer;
                Vector3 inward = -d / r;
                Vector3 tangent = Vector3.Cross(Vector3.up, inward); // spins anticlockwise seen from above
                // The water moves: round at a speed that climbs towards the core, and inward. The ship is
                // dragged towards the water's motion, so it spirals in unless its sails beat the inflow.
                Vector3 v = rb.linearVelocity; v.y = 0f;
                float wantRound = spinSpeed * Mathf.Pow(f, 0.7f);
                float wantIn = Mathf.Lerp(inflow.x, inflow.y, f * f);
                float round = Vector3.Dot(v, tangent), inSpeed = Vector3.Dot(v, inward);
                Vector3 accel = tangent * (wantRound - round) * 0.9f + inward * Mathf.Max(0f, wantIn - inSpeed) * 0.9f;
                accel += inward * Mathf.Lerp(pull.x, pull.y, f * f) * 0.5f;
                // Sucked down the funnel's slope, heeling in towards the middle.
                accel += Vector3.down * 5f * f * f;
                rb.AddForce(accel * s, ForceMode.Acceleration);
                rb.AddTorque(Vector3.up * 0.35f * f * s + Vector3.Cross(Vector3.up, inward) * 0.8f * f * s, ForceMode.Acceleration);

                if (r < radius * coreFraction && Net.IsAuthority)
                    h.TakeDamage(coreDamage * s * Time.fixedDeltaTime, rb.position, null);
            }
        }
    }
}
