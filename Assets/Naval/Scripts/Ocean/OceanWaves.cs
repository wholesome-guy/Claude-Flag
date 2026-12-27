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

        [Tooltip("Long, slow swells rolling under the wind waves. They go first, so they're never dropped.")]
        public Wave[] swells =
        {
            new Wave(35f, 0.075f, 230f),
            new Wave(-25f, 0.06f, 135f),
        };

        public const int MaxRogues = 4;
        /// <summary>
        /// Active rogue waves, a lone wall of water rolling across the sea, on the GPU and CPU alike.
        /// A = origin x, origin z, direction x, direction z. B = crest distance travelled along the
        /// direction, height, front width (the back is 2.2x as long), half length of the crest.
        /// </summary>
        public static readonly System.Collections.Generic.List<Vector4> RogueA = new(), RogueB = new();
        const float RogueBack = 2.2f, RogueTrough = 0.3f;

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
        static readonly int RogueAId = Shader.PropertyToID("_RogueA");
        static readonly int RogueBId = Shader.PropertyToID("_RogueB");
        static readonly int RogueCountId = Shader.PropertyToID("_RogueCount");
        readonly Vector4[] packedWhirl = new Vector4[MaxWhirlpools];
        readonly Vector4[] packedRogueA = new Vector4[MaxRogues], packedRogueB = new Vector4[MaxRogues];

        // Swells then wind waves, up to MaxWaves: what both the shader and the CPU use.
        readonly Wave[] active = new Wave[MaxWaves];
        int activeCount;

        int ActiveWaveCount => activeCount;

        // Per-wave constants for the CPU maths, worked out once a frame instead of on every height query
        // (buoyancy, foam and floating wreckage ask thousands of times a frame).
        readonly float[] waveKx = new float[MaxWaves], waveKz = new float[MaxWaves], waveKc = new float[MaxWaves];
        readonly float[] waveAx = new float[MaxWaves], waveAz = new float[MaxWaves], waveA = new float[MaxWaves];
        readonly float[] waveLen = new float[MaxWaves], waveFade = new float[MaxWaves];

        void BuildActive()
        {
            activeCount = 0;
            if (!wavesEnabled) return;
            if (swells != null) foreach (var w in swells) if (activeCount < MaxWaves) active[activeCount++] = w;
            if (waves != null) foreach (var w in waves) if (activeCount < MaxWaves) active[activeCount++] = w;
            for (int i = 0; i < activeCount; i++)
            {
                Wave w = active[i];
                float k = 2f * Mathf.PI / Mathf.Max(0.5f, w.wavelength);
                float c = Mathf.Sqrt(Gravity / k);
                float r = w.directionDeg * Mathf.Deg2Rad;
                float dx = Mathf.Cos(r), dz = Mathf.Sin(r);
                float a = w.steepness * waveScale / k;
                waveKx[i] = k * dx; waveKz[i] = k * dz; waveKc[i] = k * c;
                waveAx[i] = dx * a; waveAz[i] = dz * a; waveA[i] = a;
                waveLen[i] = Mathf.Max(0.5f, w.wavelength);
                waveFade[i] = 1f;
            }
        }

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
        static void ResetWhirlpools() { Whirlpools.Clear(); RogueA.Clear(); RogueB.Clear(); }

        void OnEnable()
        {
            Instance = this;
            BuildActive();
            PushToShader();
        }

        void OnDisable()
        {
            if (Instance == this) Instance = null;
        }

        void OnValidate() => PushToShader();
        void Update() => PushToShader();
        void LateUpdate()
        {
            Shader.SetGlobalFloat(TimeId, CurrentTime);
            if (!viewCam || !viewCam.isActiveAndEnabled) viewCam = Camera.main;
            if (viewCam) ViewPoint = viewCam.transform.position;
        }

        void PushToShader()
        {
            BuildActive();
            int count = ActiveWaveCount;
            for (int i = 0; i < MaxWaves; i++)
            {
                if (i < count)
                {
                    float r = active[i].directionDeg * Mathf.Deg2Rad;
                    packed[i] = new Vector4(Mathf.Cos(r), Mathf.Sin(r), active[i].steepness * waveScale, Mathf.Max(0.5f, active[i].wavelength));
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

            int rc = Mathf.Min(Mathf.Min(RogueA.Count, RogueB.Count), MaxRogues);
            for (int i = 0; i < MaxRogues; i++)
            {
                packedRogueA[i] = i < rc ? RogueA[i] : new Vector4(0f, 0f, 1f, 0f);
                packedRogueB[i] = i < rc ? RogueB[i] : new Vector4(0f, 0f, 1f, 1f);
            }
            Shader.SetGlobalVectorArray(RogueAId, packedRogueA);
            Shader.SetGlobalVectorArray(RogueBId, packedRogueB);
            Shader.SetGlobalFloat(RogueCountId, rc);
        }

        /// <summary>
        /// How high rogue waves lift the sea at (x, z). Matches Rogue() in Ocean.shader: a steep-fronted
        /// crest with a shallow trough just ahead of it, tapering off at both ends.
        /// </summary>
        public static float RogueHeight(float x, float z)
        {
            float y = 0f;
            int rc = Mathf.Min(Mathf.Min(RogueA.Count, RogueB.Count), MaxRogues);
            for (int i = 0; i < rc; i++)
            {
                Vector4 a = RogueA[i], b = RogueB[i];
                if (b.y <= 0f) continue;
                float rx = x - a.x, rz = z - a.y;
                float along = rx * a.z + rz * a.w - b.x;
                float lat = -rx * a.w + rz * a.z;
                float w = along > 0f ? b.z : b.z * RogueBack;
                float g = Mathf.Exp(-along * along / (w * w));
                float u = (along - b.z * RogueBack) / b.z;
                float trough = -RogueTrough * Mathf.Exp(-u * u);
                float side = Mathf.Exp(-lat * lat / (b.w * b.w));
                y += b.y * side * (g + trough);
            }
            return y;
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
            float sx = 0f, sy = 0f, sz = 0f;
            int count = ActiveWaveCount;
            for (int i = 0; i < count; i++)
            {
                float fade = waveFade[i];
                if (fade <= 0f) continue;
                float f = waveKx[i] * x + waveKz[i] * z - waveKc[i] * t;
                float cos = Mathf.Cos(f) * fade;
                sx += waveAx[i] * cos;
                sz += waveAz[i] * cos;
                sy += waveA[i] * Mathf.Sin(f) * fade;
            }
            return new Vector3(sx, sy, sz);
        }

        /// <summary>Water surface height at a world position (inverts the horizontal Gerstner shift).</summary>
        public float GetHeight(Vector3 worldPos) => GetHeight(worldPos, 3);

        /// <summary>As <see cref="GetHeight(Vector3)"/>, with <paramref name="passes"/> passes to find the undisplaced point.</summary>
        public float GetHeight(Vector3 worldPos, int passes)
        {
            float t = CurrentTime;
            float px = worldPos.x, pz = worldPos.z;
            Vector3 d = Vector3.zero;
            // Three passes find the undisplaced point to well under a centimetre at these steepnesses.
            for (int i = 0; i < passes; i++)
            {
                d = Displacement(px, pz, t);
                px = worldPos.x - d.x;
                pz = worldPos.z - d.z;
            }
            d = Displacement(px, pz, t);
            return seaLevel + d.y - WhirlpoolDepression(px, pz) + RogueHeight(px, pz);
        }

        public static float HeightAt(Vector3 worldPos) => Instance ? Instance.GetHeight(worldPos) : 0f;

        /// <summary>
        /// The height of the sea as drawn from this machine's camera. Ocean.shader fades out waves its grid
        /// can't resolve (fewer vertices further out), so far away the drawn sea is calmer than the physics sea.
        /// Visual things resting on the water (wake, foam, debris) use this so they sit on what you see; ship
        /// physics keeps <see cref="HeightAt"/>, the same on every machine. Cheaper too: faded waves are skipped.
        /// </summary>
        public static float HeightAtVisual(Vector3 worldPos) => HeightAtVisual(worldPos, 3);

        /// <summary>
        /// <see cref="HeightAtVisual(Vector3)"/> with fewer passes, for hundreds of foam particles a frame: one pass
        /// lands within a few centimetres, which nobody sees on foam (and costs half as much).
        /// </summary>
        public static float HeightAtVisualFast(Vector3 worldPos) => HeightAtVisual(worldPos, 1);

        static float HeightAtVisual(Vector3 worldPos, int passes)
        {
            var o = Instance;
            if (!o) return 0f;
            float dist = Mathf.Sqrt((worldPos.x - ViewPoint.x) * (worldPos.x - ViewPoint.x) + (worldPos.z - ViewPoint.z) * (worldPos.z - ViewPoint.z));
            float spacing = Mathf.Max(0.6f, dist * 0.03f);   // as in Ocean.shader SampleWaves
            int count = o.ActiveWaveCount;
            for (int i = 0; i < count; i++) o.waveFade[i] = Mathf.Clamp01(o.waveLen[i] / (4f * spacing) - 1f);
            try { return o.GetHeight(worldPos, passes); }
            finally { for (int i = 0; i < count; i++) o.waveFade[i] = 1f; }
        }

        /// <summary>
        /// Sets a batch of particles on the drawn sea (<see cref="HeightAtVisualFast"/> for each), with vertical
        /// speed zeroed. The shader's distance fades are worked out once, at <paramref name="centre"/>: a ship's
        /// foam spans a few tens of metres, over which they barely change, and per particle they were a large
        /// share of the cost with hundreds of particles a ship.
        /// </summary>
        public static void RideParticles(ParticleSystem.Particle[] buf, int n, float offset, Vector3 centre)
        {
            var o = Instance;
            if (n <= 0) return;
            if (!o)
            {
                for (int i = 0; i < n; i++) { var q = buf[i].position; q.y = offset; buf[i].position = q; }
                return;
            }
            float dx = centre.x - ViewPoint.x, dz = centre.z - ViewPoint.z;
            float spacing = Mathf.Max(0.6f, Mathf.Sqrt(dx * dx + dz * dz) * 0.03f);   // as in Ocean.shader SampleWaves
            int count = o.ActiveWaveCount;
            for (int i = 0; i < count; i++) o.waveFade[i] = Mathf.Clamp01(o.waveLen[i] / (4f * spacing) - 1f);
            try
            {
                for (int i = 0; i < n; i++)
                {
                    var q = buf[i].position;
                    q.y = o.GetHeight(q, 1) + offset;
                    buf[i].position = q;
                    var v = buf[i].velocity; v.y = 0f; buf[i].velocity = v;
                }
            }
            finally { for (int i = 0; i < count; i++) o.waveFade[i] = 1f; }
        }

        /// <summary>Where the main camera is (the shader fades waves by distance from it).</summary>
        public static Vector3 ViewPoint;
        Camera viewCam;
        public static float SeaLevel => Instance ? Instance.seaLevel : 0f;
    }
}
