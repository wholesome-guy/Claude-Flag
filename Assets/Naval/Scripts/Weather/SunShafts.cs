using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace Naval
{
    /// <summary>
    /// Light shafts for the realistic look (ArtStyle). The bright sky around the sun is smeared
    /// toward it at half resolution, then added back before bloom and tonemapping, so sails, masts,
    /// rigging and clouds throw beams of light across the screen. Queued into the main camera each
    /// frame from code, so the renderer asset needs no extra feature.
    /// </summary>
    public class SunShafts : ScriptableRenderPass
    {
        /// <summary>Overall brightness of the beams.</summary>
        public static float Intensity = 1.1f;

        static readonly int SunScreenId = Shader.PropertyToID("_SunScreen");
        static readonly int ColorId = Shader.PropertyToID("_ShaftColor");
        static readonly int ParamsId = Shader.PropertyToID("_ShaftParams");

        static SunShafts pass;
        static Material mat;

        class PassData
        {
            public TextureHandle src;
            public Material mat;
            public int pass;
        }

        SunShafts()
        {
            renderPassEvent = RenderPassEvent.BeforeRenderingPostProcessing;
            ConfigureInput(ScriptableRenderPassInput.Depth);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Hook()
        {
            RenderPipelineManager.beginCameraRendering -= OnBeginCamera;
            RenderPipelineManager.beginCameraRendering += OnBeginCamera;
        }

#if UNITY_EDITOR
        /// <summary>Lets editor renders (no Play mode) show the shafts too.</summary>
        public static void HookForEditor() => Hook();
        public static void UnhookForEditor() => RenderPipelineManager.beginCameraRendering -= OnBeginCamera;
#endif

        static void OnBeginCamera(ScriptableRenderContext ctx, Camera cam)
        {
            if (!ArtStyle.Realistic || cam.cameraType != CameraType.Game) return;
            var sun = WeatherDirector.SunLight;
            if (sun == null) sun = RenderSettings.sun;
            if (sun == null || !sun.isActiveAndEnabled) return;

            Vector3 toSun = -sun.transform.forward;
            float facing = Mathf.InverseLerp(0.05f, 0.45f, Vector3.Dot(cam.transform.forward, toSun));
            if (facing <= 0f) return;
            Vector3 vp = cam.WorldToViewportPoint(cam.transform.position + toSun * (cam.farClipPlane * 0.5f));
            if (vp.z <= 0f) return;
            // Fade the beams out as the sun leaves the screen.
            float off = Mathf.Max(Mathf.Max(-vp.x, vp.x - 1f), Mathf.Max(-vp.y, vp.y - 1f));
            float vis = Mathf.Clamp01(1f - Mathf.Max(0f, off) * 1.6f) * facing;
            float shine = WeatherDirector.Instance ? WeatherDirector.SunShine : 1f;
            float strength = vis * shine * Intensity;
            if (strength < 0.01f) return;

            if (mat == null)
            {
                var src = Resources.Load<Material>("BuildShaders/SunShafts");
                if (src == null || src.shader == null || !src.shader.isSupported) return;
                mat = new Material(src) { hideFlags = HideFlags.HideAndDontSave };
            }
            Color tint = WeatherDirector.Instance ? WeatherDirector.SunTint : sun.color;
            mat.SetVector(SunScreenId, new Vector4(vp.x, vp.y, strength, 0f));
            mat.SetColor(ColorId, tint * 2.6f);
            mat.SetVector(ParamsId, new Vector4(0.78f, 0.97f, 0.9f, 0f));

            var data = cam.GetUniversalAdditionalCameraData();
            if (data == null || data.scriptableRenderer == null) return;
            pass ??= new SunShafts();
            data.scriptableRenderer.EnqueuePass(pass);
        }

        public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
        {
            if (mat == null) return;
            var res = frameData.Get<UniversalResourceData>();
            if (res.isActiveTargetBackBuffer) return;
            var color = res.activeColorTexture;
            if (!color.IsValid()) return;

            var desc = renderGraph.GetTextureDesc(color);
            desc.name = "_SunShafts";
            desc.clearBuffer = false;
            desc.width = Mathf.Max(1, desc.width / 2);
            desc.height = Mathf.Max(1, desc.height / 2);
            desc.filterMode = FilterMode.Bilinear;
            var half = renderGraph.CreateTexture(desc);

            using (var b = renderGraph.AddRasterRenderPass<PassData>("Sun Shafts March", out var d))
            {
                d.src = color; d.mat = mat; d.pass = 0;
                b.UseTexture(color);
                if (res.cameraDepthTexture.IsValid()) b.UseTexture(res.cameraDepthTexture);
                b.UseAllGlobalTextures(true);
                b.SetRenderAttachment(half, 0);
                b.SetRenderFunc((PassData p, RasterGraphContext c) => Blitter.BlitTexture(c.cmd, p.src, new Vector4(1f, 1f, 0f, 0f), p.mat, p.pass));
            }
            using (var b = renderGraph.AddRasterRenderPass<PassData>("Sun Shafts Add", out var d))
            {
                d.src = half; d.mat = mat; d.pass = 1;
                b.UseTexture(half);
                b.SetRenderAttachment(color, 0);
                b.SetRenderFunc((PassData p, RasterGraphContext c) => Blitter.BlitTexture(c.cmd, p.src, new Vector4(1f, 1f, 0f, 0f), p.mat, p.pass));
            }
        }
    }
}
