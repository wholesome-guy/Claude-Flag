using UnityEngine;

namespace Naval
{
    /// <summary>
    /// Spring-style buoyancy at a grid of hull points sampled against the Gerstner surface.
    /// The ship settles with its local y = 0 at the waterline and pitches/rolls with the swell.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class ShipBuoyancy : MonoBehaviour
    {
        [Tooltip("How deep the float points sit below the surface at rest.")]
        public float restDepth = 1.0f;
        public float maxDepth = 3.5f;
        [Tooltip("Vertical water damping per point (stops bobbing forever).")]
        public float verticalDamping = 2.2f;
        [Tooltip("Extra torque pulling the ship upright (0 = pure physics).")]
        public float uprightStrength = 3f;
        [Tooltip("Extra damping on roll and pitch.")]
        public float tiltDamping = 1.5f;
        [Tooltip("Generated from the ShipBuilder's size if left empty.")]
        public Vector3[] floatPoints;

        public float BuoyancyScale { get; private set; } = 1f;
        public float SubmergedFraction { get; private set; }

        const float FarSq = 250f * 250f;

        Rigidbody rb;
        bool sinking;
        float sinkTime;

        void Start()
        {
            rb = GetComponent<Rigidbody>();
            if (floatPoints == null || floatPoints.Length == 0) GeneratePoints();
        }

        /// <summary>Re-sample float points from the ShipBuilder (after a hull change).</summary>
        public void GeneratePoints()
        {
            var b = GetComponent<ShipBuilder>();
            float len = b ? b.length : 30f;
            float beam = b ? b.beam : 8f;
            float[] zs = { -0.42f, -0.21f, 0f, 0.21f, 0.4f };
            float[] xs = { -0.36f, 0f, 0.36f };
            floatPoints = new Vector3[zs.Length * xs.Length];
            int i = 0;
            foreach (float zn in zs)
            {
                float widthScale = b ? b.HalfWidth(zn * 2f) / (beam * 0.5f) : 1f;
                foreach (float xn in xs)
                    floatPoints[i++] = new Vector3(xn * beam * widthScale, -restDepth, zn * len);
            }
        }

        public void Sink()
        {
            // A boss that switches its buoyancy off to dive or leap and dies meanwhile never switches it back on:
            // it dropped like a stone instead of sinking. (Kinematic copies still skip it in FixedUpdate.)
            enabled = true;
            sinking = true;
            sinkTime = 0f;
        }

        public void Restore()
        {
            sinking = false;
            BuoyancyScale = 1f;
        }

        void FixedUpdate()
        {
            if (rb == null || floatPoints == null || floatPoints.Length == 0) return;
            // A kinematic body takes no forces: co-op copies of other machines' ships (every enemy on a client),
            // diving or scripted ships. Sampling the sea for them was 60 wave sums a step each, for nothing.
            if (rb.isKinematic) return;

            if (sinking)
            {
                sinkTime += Time.fixedDeltaTime;
                BuoyancyScale = Mathf.Lerp(0.6f, 0.08f, sinkTime / 6f);
                // List to one side and go down by the stern.
                rb.AddTorque(transform.forward * 0.08f + transform.right * -0.04f, ForceMode.Acceleration);
            }

            int n = floatPoints.Length;
            float perPointMass = rb.mass / n;
            float k = rb.mass * -Physics.gravity.y / (n * restDepth) * BuoyancyScale;
            int submerged = 0;
            var ocean = OceanWaves.Instance;
            // Three passes find the water under a point to under a centimetre; one to a few centimetres, at a
            // third of the cost. Far ships, and every ship at the two lowest Effects levels, take the cheap one.
            Vector3 pos = rb.position;
            float fx = pos.x - OceanWaves.ViewPoint.x, fz = pos.z - OceanWaves.ViewPoint.z;
            int passes = EffectsQuality.Current <= EffectsQuality.Level.Low || fx * fx + fz * fz > FarSq ? 1 : 3;

            for (int i = 0; i < n; i++)
            {
                Vector3 p = transform.TransformPoint(floatPoints[i]);
                float water = ocean ? ocean.GetHeight(p, passes) : 0f;
                float depth = water - p.y;
                if (depth <= 0f) continue;
                submerged++;

                float d = Mathf.Min(depth, maxDepth);
                Vector3 vel = rb.GetPointVelocity(p);
                Vector3 force = Vector3.up * (k * d);
                force += Vector3.up * (-vel.y * perPointMass * verticalDamping);
                rb.AddForceAtPosition(force, p, ForceMode.Force);
            }
            SubmergedFraction = submerged / (float)n;

            // Arcade stability: pull back toward upright and damp roll/pitch so the deck stays playable.
            if (!sinking && submerged > 0)
            {
                Vector3 righting = Vector3.Cross(transform.up, Vector3.up) * uprightStrength;
                Vector3 w = rb.angularVelocity;
                Vector3 tilt = w - Vector3.up * Vector3.Dot(w, Vector3.up);
                rb.AddTorque(righting - tilt * tiltDamping, ForceMode.Acceleration);
            }
        }

        void OnDrawGizmosSelected()
        {
            if (floatPoints == null) return;
            Gizmos.color = Color.cyan;
            foreach (var p in floatPoints) Gizmos.DrawSphere(transform.TransformPoint(p), 0.3f);
        }
    }
}
