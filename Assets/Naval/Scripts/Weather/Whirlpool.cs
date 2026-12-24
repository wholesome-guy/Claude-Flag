using UnityEngine;

namespace Naval
{
    /// <summary>
    /// A whirlpool: the sea sinks into a spinning funnel (see OceanWaves.Whirlpools), and every ship nearby is
    /// dragged round and inward. Ships caught in the core take damage. Sail hard away to escape.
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
        [Tooltip("Hull damage per second in the core.")]
        public float coreDamage = 12f;
        public float coreFraction = 0.3f;

        float born;
        int slot = -1;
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
            w.depth = depth;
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
            foreach (var w in FindObjectsByType<Whirlpool>(FindObjectsSortMode.None))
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
                Vector3 accel = inward * Mathf.Lerp(pull.x, pull.y, f * f) + tangent * swirl * f;
                rb.AddForce(accel * s, ForceMode.Acceleration);
                // Spin the ship round with the water a little.
                rb.AddTorque(Vector3.up * 0.25f * f * s, ForceMode.Acceleration);

                if (r < radius * coreFraction && Net.IsAuthority)
                    h.TakeDamage(coreDamage * s * Time.fixedDeltaTime, rb.position, null);
            }
        }
    }
}
