using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Naval
{
    /// <summary>
    /// The camera side of the realistic look (ArtStyle): a filmic tonemap, bloom for the HDR sun and
    /// its glitter on the sea, split-tone grading, a touch of lens fringing and grain, a soft
    /// vignette, a lens flare on the sun and sky reflections kept up to date for shiny surfaces.
    /// Fades in and out with the LOOK switch, and tells the ocean, sky and outline shaders which
    /// look to draw. Added by WeatherDirector.
    /// </summary>
    public class RealisticGrade : MonoBehaviour
    {
        static readonly int RealisticId = Shader.PropertyToID("_NavalRealistic");

        Volume volume;
        VolumeProfile profile;
        ColorAdjustments grade;
        LensFlareComponentSRP flare;
        LensFlareDataSRP flareData;
        Texture2D starburst;
        ReflectionProbe probe;
        float nextProbe, flareBlock;
        /// <summary>Overall brightness of the sun's lens flare.</summary>
        public static float FlareStrength = 3f;

        void Start()
        {
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            profile.name = "Realistic Grade";
            var tone = profile.Add<Tonemapping>(true);
            tone.mode.Override(TonemappingMode.ACES);
            var bloom = profile.Add<Bloom>(true);
            bloom.threshold.Override(1.1f);
            bloom.intensity.Override(0.55f);
            bloom.scatter.Override(0.65f);
            grade = profile.Add<ColorAdjustments>(true);
            grade.postExposure.Override(0.35f);
            grade.contrast.Override(10f);
            grade.saturation.Override(-6f);
            var wb = profile.Add<WhiteBalance>(true);
            wb.temperature.Override(4f);
            var vig = profile.Add<Vignette>(true);
            vig.intensity.Override(0.2f);
            vig.smoothness.Override(0.45f);
            // Cool teal shadows against warm highlights, the usual film look.
            var split = profile.Add<SplitToning>(true);
            split.shadows.Override(new Color(0.36f, 0.47f, 0.56f));
            split.highlights.Override(new Color(0.62f, 0.54f, 0.43f));
            split.balance.Override(-15f);
            var ca = profile.Add<ChromaticAberration>(true);
            ca.intensity.Override(0.06f);
            var grain = profile.Add<FilmGrain>(true);
            grain.type.Override(FilmGrainLookup.Thin1);
            grain.intensity.Override(0.12f);
            grain.response.Override(0.85f);

            var go = new GameObject("Realistic Grade");
            go.transform.SetParent(transform, false);
            volume = go.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 50f;
            volume.sharedProfile = profile;
            volume.weight = ArtStyle.Realistic ? 1f : 0f;

            var pgo = new GameObject("Sky Reflections");
            pgo.transform.SetParent(transform, false);
            probe = pgo.AddComponent<ReflectionProbe>();
            probe.mode = ReflectionProbeMode.Realtime;
            probe.refreshMode = ReflectionProbeRefreshMode.ViaScripting;
            probe.timeSlicingMode = ReflectionProbeTimeSlicingMode.IndividualFaces;
            probe.resolution = 128;
            probe.size = Vector3.one * 20000f;
            probe.cullingMask = 0; // the sky only: cheap, and it follows the weather and time of day
            probe.clearFlags = ReflectionProbeClearFlags.Skybox;
            probe.hdr = true;
            pgo.SetActive(ArtStyle.Realistic);
        }

        /// <summary>A procedural flare for the sun: glow, starburst, a faint halo and hexagonal ghosts from the lens.</summary>
        public static LensFlareDataSRP MakeSunFlare(Texture2D starburst)
        {
            var data = ScriptableObject.CreateInstance<LensFlareDataSRP>();
            data.name = "Sun Flare";
            LensFlareDataElementSRP E(SRPLensFlareType type, float pos, float size, float intensity, Color tint, float soft, int sides = 6)
            {
                var e = new LensFlareDataElementSRP
                {
                    flareType = type,
                    position = pos,
                    uniformScale = size,
                    sizeXY = Vector2.one,
                    localIntensity = intensity,
                    tint = tint,
                    fallOff = 1f,
                    edgeOffset = soft,
                    sideCount = sides,
                    blendMode = SRPLensFlareBlendMode.Additive,
                    modulateByLightColor = true,
                    visible = true,
                    count = 1,
                    preserveAspectRatio = true,
                };
                return e;
            }
            var star = E(SRPLensFlareType.Image, 0f, 4.5f, 2.4f, new Color(1f, 0.97f, 0.9f), 0f);
            star.lensFlareTexture = starburst;
            var halo = E(SRPLensFlareType.Ring, 0f, 7f, 0.22f, new Color(0.9f, 0.85f, 1f), 0.4f);
            halo.ringThickness = 0.12f;
            var glow = E(SRPLensFlareType.Circle, 0f, 2.2f, 0.5f, new Color(1f, 0.92f, 0.78f), 1f);
            glow.fallOff = 5f;   // a bright core fading far out
            data.elements = new[]
            {
                glow,
                star,
                halo,
                E(SRPLensFlareType.Polygon, -0.22f, 0.3f, 0.22f, new Color(1f, 0.7f, 0.35f), 0.25f),
                E(SRPLensFlareType.Polygon, 0.45f, 0.42f, 0.2f, new Color(0.45f, 1f, 0.75f), 0.3f),
                E(SRPLensFlareType.Polygon, 0.72f, 0.2f, 0.3f, new Color(1f, 0.75f, 0.4f), 0.2f),
                E(SRPLensFlareType.Circle, 1.2f, 0.75f, 0.15f, new Color(0.7f, 0.55f, 1f), 0.7f),
                E(SRPLensFlareType.Polygon, 1.55f, 0.28f, 0.24f, new Color(0.4f, 0.85f, 1f), 0.25f),
                E(SRPLensFlareType.Circle, 2.0f, 1.4f, 0.1f, new Color(1f, 0.8f, 0.55f), 0.9f),
            };
            return data;
        }

        /// <summary>Thin rays of uneven length around a hot core, as a camera iris draws the sun.</summary>
        public static Texture2D MakeStarburst(int size = 256)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "Sun Starburst" };
            var rng = new System.Random(7);
            const int rays = 14;
            var len = new float[rays];
            var ang = new float[rays];
            for (int i = 0; i < rays; i++)
            {
                ang[i] = (i + (float)rng.NextDouble() * 0.3f) / rays * Mathf.PI * 2f;
                len[i] = 0.25f + (float)rng.NextDouble() * 0.6f;
            }
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float u = (x + 0.5f) / size * 2f - 1f, v = (y + 0.5f) / size * 2f - 1f;
                    float r = Mathf.Sqrt(u * u + v * v), a = Mathf.Atan2(v, u);
                    float val = Mathf.Exp(-r * 9f) * 1.2f;
                    for (int i = 0; i < rays; i++)
                    {
                        float d = Mathf.DeltaAngle(a * Mathf.Rad2Deg, ang[i] * Mathf.Rad2Deg) * Mathf.Deg2Rad;
                        float width = 0.012f + r * 0.01f;
                        val += Mathf.Exp(-d * d / (width * width)) * Mathf.Exp(-r / (len[i] * 0.35f)) * 0.7f;
                    }
                    val *= Mathf.Clamp01((1f - r) * 3f);
                    byte b = (byte)(Mathf.Clamp01(val) * 255f);
                    px[y * size + x] = new Color32(b, b, b, b);
                }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return tex;
        }

        void UpdateSun(bool real)
        {
            var sun = WeatherDirector.SunLight;
            if (sun == null) sun = RenderSettings.sun;
            if (sun == null) return;
            if (flare == null)
            {
                if (!real) return;
                starburst = MakeStarburst();
                flareData = MakeSunFlare(starburst);
                flare = sun.gameObject.AddComponent<LensFlareComponentSRP>();
                flare.lensFlareData = flareData;
                // The built-in depth test treats the sky at the far plane as in the way, so it's
                // off: a ray toward the sun dims the flare behind ships, rocks and islands instead.
                flare.useOcclusion = false;
                flare.allowOffScreen = false;
            }
            float shine = WeatherDirector.Instance ? WeatherDirector.SunShine : 1f;
            var cam = Camera.main;
            if (cam && real)
            {
                bool blocked = Physics.Raycast(cam.transform.position, -sun.transform.forward, 1500f, ~0, QueryTriggerInteraction.Ignore);
                flareBlock = Mathf.MoveTowards(flareBlock, blocked ? 1f : 0f, Time.unscaledDeltaTime * 6f);
            }
            flare.intensity = FlareStrength * shine * volume.weight * (1f - flareBlock);
            flare.enabled = real && shine > 0.01f;
        }

        void Update()
        {
            bool real = ArtStyle.Realistic;
            Shader.SetGlobalFloat(RealisticId, real ? 1f : 0f);
            if (volume == null) return;
            volume.weight = Mathf.MoveTowards(volume.weight, real ? 1f : 0f, Time.unscaledDeltaTime * 2f);
            UpdateSun(real);
            if (probe)
            {
                if (probe.gameObject.activeSelf != real) probe.gameObject.SetActive(real);
                if (real && Camera.main) probe.transform.position = Camera.main.transform.position;
                if (real && Time.unscaledTime >= nextProbe) { probe.RenderProbe(); nextProbe = Time.unscaledTime + 1.5f; }
            }
            if (real)
            {
                var cam = Camera.main;
                if (cam && cam.TryGetComponent<UniversalAdditionalCameraData>(out var data) && !data.renderPostProcessing)
                    data.renderPostProcessing = true;
            }
        }

        void OnDestroy()
        {
            if (profile) Destroy(profile);
            if (flare) Destroy(flare);
            if (flareData) Destroy(flareData);
            if (starburst) Destroy(starburst);
        }
    }
}
