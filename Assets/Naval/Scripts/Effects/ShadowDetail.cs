using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Naval
{
    /// <summary>
    /// Shadows by the Detail setting. Every ship is drawn again into each shadow cascade that reaches it, so on a weak
    /// machine shadows cost more than the ships themselves: Low and Medium draw fewer cascades over a shorter distance.
    /// High is the pipeline asset as it is saved.
    /// </summary>
    public static class ShadowDetail
    {
        static UniversalRenderPipelineAsset asset;
        static float distance;
        static int cascades;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Init()
        {
            Restore();
            asset = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (!asset) return;
            distance = asset.shadowDistance;
            cascades = asset.shadowCascadeCount;
            Apply();
            ModelQuality.Changed += Apply;       // cleared by ModelQuality at the start of each session
            Application.quitting -= Restore;
            Application.quitting += Restore;     // the editor keeps the asset: leave it as it was
        }

        static void Apply()
        {
            if (!asset) return;
            asset.shadowDistance = distance * ModelQuality.By(0.6f, 0.8f, 1f);
            asset.shadowCascadeCount = Mathf.Min(cascades, ModelQuality.By(2, 3, 4));
        }

        static void Restore()
        {
            if (!asset) return;
            asset.shadowDistance = distance;
            asset.shadowCascadeCount = cascades;
            asset = null;
        }
    }
}
