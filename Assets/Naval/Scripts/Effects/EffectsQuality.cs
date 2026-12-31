using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace Naval
{
    /// <summary>
    /// How much the GPU draws (Settings, Graphics, Effects): render scale, shadows, screen effects (ambient occlusion,
    /// ink outline, bloom and colour grading, anti-aliasing), the ocean grid, rain and storm particles. The Detail
    /// setting (<see cref="ModelQuality"/>) is the polygons of the models; this is everything else.
    /// High is the pipeline asset and the scene as they are saved. Potato is for integrated graphics such as an
    /// Intel HD laptop: about a third of the pixels, no screen effects, hard short shadows, a fifth of the ocean.
    /// The first launch picks a level from the hardware (<see cref="Detect"/>); the player's choice is saved in PlayerPrefs.
    /// Also owns the frame limit (default: vertical sync, so laptops don't run hot drawing frames nobody sees).
    /// </summary>
    public static class EffectsQuality
    {
        public enum Level { Potato, Low, Medium, High }
        public enum FrameLimit { VSync, Fps30, Fps60, Off }

        const string Key = "PirateRun.Settings.Effects";
        const string LimitKey = "PirateRun.Settings.FrameLimit";
        static bool loaded, limitLoaded;
        static Level saved = Level.High;
        static FrameLimit limit = FrameLimit.VSync;

        /// <summary>Raised after the player picks another level.</summary>
        public static event System.Action Changed;

        // The pipeline asset and renderer features as saved, put back on quit (the editor keeps assets changed in Play mode).
        static UniversalRenderPipelineAsset asset;
        static float renderScale, shadowDistance;
        static int cascades, shadowRes;
        static bool hdr, opaqueTex, ssaoOn, outlineOn;
        static ScriptableRendererFeature ssao, outline;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { loaded = false; limitLoaded = false; Changed = null; }

        public static Level Current
        {
            get
            {
                if (!loaded)
                {
                    loaded = true;
                    if (PlayerPrefs.HasKey(Key)) saved = (Level)Mathf.Clamp(PlayerPrefs.GetInt(Key), 0, 3);
                    else { saved = Detect(); PlayerPrefs.SetInt(Key, (int)saved); PlayerPrefs.Save(); }
                }
                return saved;
            }
            set
            {
                if (Current == value) return;
                saved = value;
                PlayerPrefs.SetInt(Key, (int)value);
                PlayerPrefs.Save();
                Apply();
                Changed?.Invoke();
            }
        }

        // A phone's screen can run at 144 Hz, which would only heat it up and drain it: 60 until the player says otherwise.
#if UNITY_ANDROID && !UNITY_EDITOR
        const FrameLimit DefaultLimit = FrameLimit.Fps60;
#else
        const FrameLimit DefaultLimit = FrameLimit.VSync;
#endif

        public static FrameLimit Limit
        {
            get
            {
                if (!limitLoaded) { limitLoaded = true; limit = (FrameLimit)Mathf.Clamp(PlayerPrefs.GetInt(LimitKey, (int)DefaultLimit), 0, 3); }
                return limit;
            }
            set
            {
                if (Limit == value) return;
                limit = value;
                PlayerPrefs.SetInt(LimitKey, (int)value);
                PlayerPrefs.Save();
                ApplyFrameLimit();
            }
        }

        /// <summary>One of four values by level.</summary>
        public static T By<T>(T potato, T low, T medium, T high) =>
            Current switch { Level.Potato => potato, Level.Low => low, Level.Medium => medium, _ => high };

        public static bool Potato => Current == Level.Potato;

        /// <summary>A starting level from the hardware. Integrated Intel (HD, UHD) and Qualcomm graphics, software
        /// renderers, two cores or under 4.5 GB of memory: Potato. Iris Xe, AMD integrated, four cores or under 7 GB:
        /// Low. A small discrete card: Medium.</summary>
        public static Level Detect()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            // In a browser the game runs slower and the browser often hides the real GPU's name: start no higher
            // than Low. The player can still raise it in Settings.
            var native = DetectNative();
            return native < Level.Low ? native : Level.Low;
        }

        static Level DetectNative()
        {
#elif UNITY_ANDROID && !UNITY_EDITOR
            // The rules below are for computers, where an Adreno means a weak laptop. An Adreno 735 (OnePlus Nord 5)
            // holds 60 fps on High; start it on Medium, which leaves room for big fights and heat.
            if (SystemInfo.systemMemorySize < 4500 || SystemInfo.processorCount <= 4) return Level.Potato;
            var model = System.Text.RegularExpressions.Regex.Match(SystemInfo.graphicsDeviceName ?? "", @"Adreno.*?(\d{3})");
            return model.Success && int.Parse(model.Groups[1].Value) >= 730 ? Level.Medium : Level.Low;
        }

        // Not used on a phone.
        static Level DetectNative()
        {
#endif
            string name = SystemInfo.graphicsDeviceName ?? "", vendor = SystemInfo.graphicsDeviceVendor ?? "";
            int vram = SystemInfo.graphicsMemorySize, ram = SystemInfo.systemMemorySize, cores = SystemInfo.processorCount;
            if (Has(name, "basic render") || Has(name, "llvmpipe") || Has(name, "swiftshader")) return Level.Potato;
            bool intel = Has(vendor, "intel") || Has(name, "intel");
            bool arc = Has(name, " arc");
            bool irisXe = Has(name, "iris") && Has(name, "xe");
            if ((intel && !arc && !irisXe) || Has(vendor, "qualcomm") || Has(name, "adreno")
                || cores <= 2 || (ram > 0 && ram < 4500) || (vram > 0 && vram < 1000)) return Level.Potato;
            bool amdIntegrated = Has(name, "radeon(tm) graphics") || Has(name, "radeon graphics") || (Has(name, "vega") && !Has(name, "rx "));
            if (irisXe || amdIntegrated || cores <= 4 || (ram > 0 && ram < 7000)) return Level.Low;
            if (vram > 0 && vram < 3000) return Level.Medium;
            return Level.High;
        }

        static bool Has(string s, string part) => s.IndexOf(part, System.StringComparison.OrdinalIgnoreCase) >= 0;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Init()
        {
            Restore();
            asset = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (asset)
            {
                renderScale = asset.renderScale;
                shadowDistance = asset.shadowDistance;
                cascades = asset.shadowCascadeCount;
                shadowRes = asset.mainLightShadowmapResolution;
                hdr = asset.supportsHDR;
                opaqueTex = asset.supportsCameraOpaqueTexture;
                foreach (var data in asset.rendererDataList)
                {
                    if (data == null) continue;
                    foreach (var f in data.rendererFeatures)
                    {
                        if (f == null) continue;
                        if (f is ScreenSpaceAmbientOcclusion) { ssao ??= f; }
                        else if (f.name.IndexOf("outline", System.StringComparison.OrdinalIgnoreCase) >= 0) { outline ??= f; }
                    }
                }
                if (ssao) ssaoOn = ssao.isActive;
                if (outline) outlineOn = outline.isActive;
                Application.quitting -= Restore;
                Application.quitting += Restore;
            }
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            Apply();
            ApplyFrameLimit();
        }

        static void OnSceneLoaded(Scene s, LoadSceneMode m) => ApplyScene();

        static void Apply()
        {
            if (asset)
            {
                asset.renderScale = Mathf.Min(renderScale, By(0.6f, 0.8f, 1f, 1f));
                asset.shadowDistance = shadowDistance * By(0.4f, 0.6f, 0.8f, 1f);
                asset.shadowCascadeCount = Mathf.Min(cascades, By(1, 2, 3, 4));
                asset.mainLightShadowmapResolution = Mathf.Min(shadowRes, By(1024, 1024, 2048, 4096));
                asset.supportsHDR = hdr && Current >= Level.Low;
                // Nothing of ours reads the opaque copy; bought-in effects might, so only the two lowest levels drop it.
                asset.supportsCameraOpaqueTexture = opaqueTex && Current >= Level.Medium;
            }
            if (ssao) ssao.SetActive(ssaoOn && Current >= Level.Medium);
            if (outline) outline.SetActive(outlineOn && Current >= Level.Low);
            ApplyScene();
        }

        /// <summary>The cameras and the sun of the loaded scenes (they come and go with scenes, the asset doesn't).</summary>
        static void ApplyScene()
        {
            var cams = Object.FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (var cam in cams)
            {
                if (cam.targetTexture != null || !cam.CompareTag("MainCamera")) continue;   // the results crate sets its own
                var extra = cam.GetUniversalAdditionalCameraData();
                if (extra == null) continue;
                extra.renderPostProcessing = Current != Level.Potato;
                extra.antialiasing = By(AntialiasingMode.None, AntialiasingMode.FastApproximateAntialiasing,
                    AntialiasingMode.SubpixelMorphologicalAntiAliasing, AntialiasingMode.SubpixelMorphologicalAntiAliasing);
                extra.antialiasingQuality = By(AntialiasingQuality.Low, AntialiasingQuality.Low, AntialiasingQuality.Medium, AntialiasingQuality.High);
            }
            var sun = RenderSettings.sun;
            if (sun != null && sun.shadows != LightShadows.None)
                sun.shadows = Current >= Level.Medium ? LightShadows.Soft : LightShadows.Hard;
        }

        static void ApplyFrameLimit()
        {
            QualitySettings.vSyncCount = Limit == FrameLimit.VSync ? 1 : 0;
            Application.targetFrameRate = Limit switch { FrameLimit.Fps30 => 30, FrameLimit.Fps60 => 60, _ => -1 };
#if UNITY_ANDROID && !UNITY_EDITOR
            // Android ignores vSyncCount, and -1 means 30 there: ask for the screen's fastest rate instead (not its
            // current one: the phone drops the screen to 60 Hz while the game runs at 60).
            if (Limit is FrameLimit.VSync or FrameLimit.Off)
            {
                double fastest = Screen.currentResolution.refreshRateRatio.value;
                foreach (var mode in Screen.resolutions) fastest = System.Math.Max(fastest, mode.refreshRateRatio.value);
                Application.targetFrameRate = Mathf.RoundToInt((float)fastest);
            }
#endif
        }

        static void Restore()
        {
            if (!asset) return;
            asset.renderScale = renderScale;
            asset.shadowDistance = shadowDistance;
            asset.shadowCascadeCount = cascades;
            asset.mainLightShadowmapResolution = shadowRes;
            asset.supportsHDR = hdr;
            asset.supportsCameraOpaqueTexture = opaqueTex;
            if (ssao) ssao.SetActive(ssaoOn);
            if (outline) outline.SetActive(outlineOn);
            asset = null; ssao = null; outline = null;
        }
    }
}
