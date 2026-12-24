using UnityEngine;

namespace Naval
{
    /// <summary>
    /// Single source of truth for the Gerstner wave field. The same maths runs on the GPU
    /// (Naval/Ocean shader) and on the CPU (buoyancy, projectiles, camera), so ships ride
    /// exactly the waves you see.
    /// </summary>
    [ExecuteAlways]
    [DefaultExecutionOrder(-100)]
    public class OceanWaves : MonoBehaviour
    {
        [System.Serializable]
        public struct Wave
        {
            [Tooltip("Travel direction in degrees (0 = +X, 90 = +Z).")]
            public float directionDeg;
            [Range(0f, 1f)] public float steepness;
            [Min(0.5f)] public float wavelength;

            public Wave(float dir, float steep, float length)
            {
                directionDeg = dir; steepness = steep; wavelength = length;
            }
        }

        public const int MaxWaves = 8;
        const float Gravity = 9.81f;

        public static OceanWaves Instance { get; private set; }

        [Tooltip("Untick for a flat, calm sea. The wave settings below are kept for later.")]
        public bool wavesEnabled = true;
        [Tooltip("Scales every wave's steepness (weather drives this: calm 0.4, storm 1, hurricane 1.25).")]
        [Range(0f, 1.4f)] public float waveScale = 1f;
        public float seaLevel = 0f;

        public const int MaxWhirlpools = 4;
        /// <summary>Active whirlpools: x, z, radius, depth. They sink the surface into a funnel, on the GPU and CPU alike.</summary>
        public static readonly System.Collections.Generic.List<Vector4> Whirlpools = new();
        [Tooltip("Speeds up or slows down the whole sea.")]
        public float timeScale = 1f;
        [Tooltip("Keep total steepness under ~0.8 or crests will loop over themselves.")]
        public Wave[] waves =
        {
            new Wave(20f, 0.13f, 72f),
            new Wave(-15f, 0.11f, 41f),
            new Wave(55f, 0.12f, 23f),
            new Wave(-60f, 0.10f, 13f),
            new Wave(100f, 0.08f, 7.5f),
            new Wave(5f, 0.06f, 4.2f),
        };

        readonly Vector4[] packed = new Vector4[MaxWaves];
        static readonly int WavesId = Shader.PropertyToID("_OceanWaves");
        static readonly int CountId = Shader.PropertyToID("_OceanWaveCount");
        static readonly int TimeId = Shader.PropertyToID("_OceanTime");
        static readonly int WhirlId = Shader.PropertyToID("_Whirlpools");
        static readonly int WhirlCountId = Shader.PropertyToID("_WhirlpoolCount");
        readonly Vector4[] packedWhirl = new Vector4[MaxWhirlpools];

        int ActiveWaveCount => !wavesEnabled || waves == null ? 0 : Mathf.Min(waves.Length, MaxWaves);

        /// <summary>Clients add this so their waves match the host's (multiplayer).</summary>
        public static float NetTimeOffset;

        public float CurrentTime
        {
            get
            {
#if UNITY_EDITOR
                if (!Application.isPlaying) return (float)UnityEditor.EditorApplication.timeSinceStartup * timeScale;
#endif
                return (Time.time + NetTimeOffset) * timeScale;
            }
        }

        // No domain reload between play sessions: start each one with no whirlpools.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetWhirlpools() => Whirlpools.Clear();

        void OnEnable()
        {
            Instance = this;
            PushToShader();
        }

        void OnDisable()
        {
            if (Instance == this) Instance = null;
        }

        void OnValidate() => PushToShader();
        void Update() => PushToShader();
        void LateUpdate() => Shader.SetGlobalFloat(TimeId, CurrentTime);

        void PushToShader()
        {
            int count = ActiveWaveCount;
            for (int i = 0; i < MaxWaves; i++)
            {
                if (i < count)
                {
                    float r = waves[i].directionDeg * Mathf.Deg2Rad;
                    packed[i] = new Vector4(Mathf.Cos(r), Mathf.Sin(r), waves[i].steepness * waveScale, Mathf.Max(0.5f, waves[i].wavelength));
                }
                else packed[i] = new Vector4(1f, 0f, 0f, 1f);
            }
            Shader.SetGlobalVectorArray(WavesId, packed);
            Shader.SetGlobalFloat(CountId, count);
            Shader.SetGlobalFloat(TimeId, CurrentTime);

            int wc = Mathf.Min(Whirlpools.Count, MaxWhirlpools);
            for (int i = 0; i < MaxWhirlpools; i++) packedWhirl[i] = i < wc ? Whirlpools[i] : Vector4.zero;
            Shader.SetGlobalVectorArray(WhirlId, packedWhirl);
            Shader.SetGlobalFloat(WhirlCountId, wc);
        }

        /// <summary>How far a whirlpool sinks the surface at (x, z): a smooth funnel.</summary>
        public static float WhirlpoolDepression(float x, float z)
        {
            float y = 0f;
            int wc = Mathf.Min(Whirlpools.Count, MaxWhirlpools);
            for (int i = 0; i < wc; i++)
            {
                var w = Whirlpools[i];
                if (w.z <= 0f) continue;
                float dx = x - w.x, dz = z - w.y;
                float r = Mathf.Sqrt(dx * dx + dz * dz);
                if (r >= w.z) continue;
                float f = 1f - r / w.z;
                y += w.w * f * f;
            }
            return y;
        }

        /// <summary>Horizontal + vertical displacement of the undisplaced point (x, z).</summary>
        public Vector3 Displacement(float x, float z, float t)
        {
            Vector3 d = Vector3.zero;
            int count = ActiveWaveCount;
            for (int i = 0; i < count; i++)
            {
                Wave w = waves[i];
                float len = Mathf.Max(0.5f, w.wavelength);
                float k = 2f * Mathf.PI / len;
                float c = Mathf.Sqrt(Gravity / k);
                float r = w.directionDeg * Mathf.Deg2Rad;
                float dx = Mathf.Cos(r), dz = Mathf.Sin(r);
                float f = k * (dx * x + dz * z - c * t);
                float a = w.steepness * waveScale / k;
                float cos = Mathf.Cos(f);
                d.x += dx * a * cos;
                d.z += dz * a * cos;
                d.y += a * Mathf.Sin(f);
            }
            return d;
        }

        /// <summary>Water surface height at a world position (inverts the horizontal Gerstner shift).</summary>
        public float GetHeight(Vector3 worldPos)
        {
            float t = CurrentTime;
            float px = worldPos.x, pz = worldPos.z;
            Vector3 d = Vector3.zero;
            for (int i = 0; i < 4; i++)
            {
                d = Displacement(px, pz, t);
                px = worldPos.x - d.x;
                pz = worldPos.z - d.z;
            }
            d = Displacement(px, pz, t);
            return seaLevel + d.y - WhirlpoolDepression(px, pz);
        }

        public static float HeightAt(Vector3 worldPos) => Instance ? Instance.GetHeight(worldPos) : 0f;
        public static float SeaLevel => Instance ? Instance.seaLevel : 0f;
    }
}
