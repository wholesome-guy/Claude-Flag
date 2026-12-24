using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Naval.EditorTools
{
    public static class NavalSceneBuilder
    {
        const string Root = "Assets/Naval";
        const string ScenePath = "Assets/Scenes/NavalCombat.unity";

        [MenuItem("Tools/Naval Combat/Build Demo Scene")]
        public static void Build()
        {
            EditorSceneManager.SaveOpenScenes();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            EnsureFolder(Root, "Materials");
            EnsureFolder(Root, "Settings");

            // Sun
            var sunGo = new GameObject("Sun");
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1f, 0.93f, 0.82f);
            sun.intensity = 1.6f;
            sun.shadows = LightShadows.Soft;
            sunGo.transform.rotation = Quaternion.Euler(24f, 200f, 0f);

            // Sky, ambient and fog
            var sky = new Material(Shader.Find("Skybox/Procedural"));
            sky.SetFloat("_SunSize", 0.035f);
            sky.SetFloat("_SunSizeConvergence", 6f);
            sky.SetFloat("_AtmosphereThickness", 0.9f);
            sky.SetColor("_SkyTint", new Color(0.45f, 0.55f, 0.65f));
            sky.SetColor("_GroundColor", new Color(0.12f, 0.2f, 0.26f));
            sky.SetFloat("_Exposure", 1.25f);
            AssetDatabase.CreateAsset(sky, $"{Root}/Materials/Sky.mat");
            RenderSettings.skybox = sky;
            RenderSettings.sun = sun;
            RenderSettings.ambientMode = AmbientMode.Skybox;
            RenderSettings.ambientIntensity = 1f;
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Skybox;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = 0.0011f;
            RenderSettings.fogColor = new Color(0.62f, 0.71f, 0.78f);

            // Ocean
            var oceanMat = new Material(Shader.Find("Naval/Ocean"));
            AssetDatabase.CreateAsset(oceanMat, $"{Root}/Materials/Ocean.mat");
            var ocean = new GameObject("Ocean");
            ocean.AddComponent<OceanWaves>().wavesEnabled = false; // calm sea while we work on combat
            ocean.AddComponent<MeshFilter>();
            ocean.AddComponent<MeshRenderer>().sharedMaterial = oceanMat;
            ocean.AddComponent<OceanSurface>();

            // Player ship
            var player = new GameObject("Player Ship");
            ShipFactory.SetupPlayer(player);

            // Camera
            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            var cam = camGo.AddComponent<Camera>();
            cam.nearClipPlane = 0.3f;
            cam.farClipPlane = 4000f;
            cam.fieldOfView = 60f;
            camGo.AddComponent<AudioListener>();
            var camData = cam.GetUniversalAdditionalCameraData();
            camData.renderPostProcessing = true;
            camData.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            var shipCam = camGo.AddComponent<ShipCamera>();
            shipCam.target = player.transform;
            camGo.transform.position = new Vector3(0f, 12f, -30f);
            camGo.transform.LookAt(player.transform.position + Vector3.up * 5f);
            player.GetComponent<ShipWeapons>().cam = shipCam;
            camGo.AddComponent<NavalHUD>().player = player.GetComponent<ShipController>();
            camGo.AddComponent<RunHUD>();

            // The roguelike run: haven, voyage, raid and return, plus the upgrade moments.
            var director = new GameObject("Run Director");
            director.AddComponent<RunDirector>();
            director.AddComponent<UpgradeDirector>();

            // Post-processing
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, $"{Root}/Settings/NavalPostFX.asset");
            var tone = profile.Add<Tonemapping>(true);
            tone.mode.Override(TonemappingMode.ACES);
            var bloom = profile.Add<Bloom>(true);
            bloom.intensity.Override(0.45f);
            bloom.threshold.Override(1.05f);
            bloom.scatter.Override(0.65f);
            var color = profile.Add<ColorAdjustments>(true);
            color.postExposure.Override(0.25f);
            color.contrast.Override(10f);
            color.saturation.Override(6f);
            var vignette = profile.Add<Vignette>(true);
            vignette.intensity.Override(0.22f);
            foreach (var c in profile.components) AssetDatabase.AddObjectToAsset(c, profile);
            EditorUtility.SetDirty(profile);
            var volGo = new GameObject("Global Volume");
            var vol = volGo.AddComponent<Volume>();
            vol.isGlobal = true;
            vol.sharedProfile = profile;

            // Longer shadows so ships shade the water further out.
            if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp && urp.shadowDistance < 150f)
            {
                urp.shadowDistance = 150f;
                EditorUtility.SetDirty(urp);
            }

            AssetDatabase.SaveAssets();
            EditorSceneManager.SaveScene(scene, ScenePath);

            var list = new System.Collections.Generic.List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            if (!list.Exists(s => s.path == ScenePath))
            {
                list.Insert(0, new EditorBuildSettingsScene(ScenePath, true));
                EditorBuildSettings.scenes = list.ToArray();
            }

            Debug.Log("[Naval] Demo scene built at " + ScenePath + ". Press Play.");
        }

        static void EnsureFolder(string parent, string name)
        {
            if (!AssetDatabase.IsValidFolder($"{parent}/{name}")) AssetDatabase.CreateFolder(parent, name);
        }
    }
}
