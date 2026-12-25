using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Naval
{
    /// <summary>
    /// The camera side of the realistic look (ArtStyle): a filmic tonemap, bloom for the HDR sun and
    /// its glitter on the sea, gentle grading and a soft vignette. Fades in and out with the LOOK
    /// switch, and tells the ocean and sky shaders which look to draw. Added by WeatherDirector.
    /// </summary>
    public class RealisticGrade : MonoBehaviour
    {
        static readonly int RealisticId = Shader.PropertyToID("_NavalRealistic");

        Volume volume;
        VolumeProfile profile;
        ColorAdjustments grade;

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

            var go = new GameObject("Realistic Grade");
            go.transform.SetParent(transform, false);
            volume = go.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 50f;
            volume.sharedProfile = profile;
            volume.weight = ArtStyle.Realistic ? 1f : 0f;
        }

        void Update()
        {
            bool real = ArtStyle.Realistic;
            Shader.SetGlobalFloat(RealisticId, real ? 1f : 0f);
            if (volume == null) return;
            volume.weight = Mathf.MoveTowards(volume.weight, real ? 1f : 0f, Time.unscaledDeltaTime * 2f);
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
        }
    }
}
