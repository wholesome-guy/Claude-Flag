using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Naval.EditorTools
{
    /// <summary>
    /// The phone build: solo only (the Crew tab, voice chat and microphone are left out under UNITY_ANDROID), played with
    /// <see cref="TouchControls"/>. Makes an APK signed with Unity's debug key, for installing on your own phone; a store
    /// release needs its own keystore and an app bundle.
    /// Batch mode: Unity.exe -batchmode -quit -projectPath . -buildTarget Android -executeMethod Naval.EditorTools.AndroidBuild.Build
    /// </summary>
    public static class AndroidBuild
    {
        const string OutPath = "Builds/Android/Jackdaw.apk";
        const string PackageId = "com.wholesomeguy.jackdaw";
        const string PendingKey = "Naval.AndroidBuild.Pending";
        const string ToggleMenu = "Naval/Touch controls in the editor";

        /// <summary>Play mode with the phone's controls and HUD; the mouse is the finger. Takes effect on the next Play.</summary>
        [MenuItem(ToggleMenu)]
        static void ToggleTouch() => EditorPrefs.SetBool(TouchControls.EditorKey, !EditorPrefs.GetBool(TouchControls.EditorKey, false));

        [MenuItem(ToggleMenu, true)]
        static bool ToggleTouchTick()
        {
            Menu.SetChecked(ToggleMenu, EditorPrefs.GetBool(TouchControls.EditorKey, false));
            return true;
        }

        [MenuItem("Naval/Build/Android (APK)")]
        public static void Build()
        {
            // URP strips shader variants for the editor's ACTIVE target, not the one being built (see WebBuild).
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
            {
                if (Application.isBatchMode)
                {
                    Debug.LogError("[AndroidBuild] Failed: start batch mode with -buildTarget Android");
                    EditorApplication.Exit(1);
                    return;
                }
                SessionState.SetBool(PendingKey, true);
                if (!EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android))
                {
                    SessionState.EraseBool(PendingKey);
                    Debug.LogError("[AndroidBuild] Failed: could not switch the editor to the Android target");
                    return;
                }
                ResumeAfterSwitch();
                return;
            }

            var android = NamedBuildTarget.Android;
            PlayerSettings.SetApplicationIdentifier(android, PackageId);
            PlayerSettings.SetScriptingBackend(android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            // Sideways only, either way up. These are shared settings, but Windows and the web ignore them.
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;
            // The sea runs under the camera hole; the HUD keeps clear of it (UIKit.SafeL and SafeR).
            PlayerSettings.Android.renderOutsideSafeArea = true;
            EditorUserBuildSettings.buildAppBundle = false;
            SetIcons();

            Directory.CreateDirectory(Path.GetDirectoryName(OutPath));
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { "Assets/Scenes/NavalCombat.unity" },
                locationPathName = OutPath,
                target = BuildTarget.Android,
                targetGroup = BuildTargetGroup.Android,
                options = BuildOptions.None,
            });

            var s = report.summary;
            Debug.Log($"[AndroidBuild] {s.result}: {s.totalErrors} errors, {s.totalTime.TotalMinutes:0.0} min");
            if (s.result != BuildResult.Succeeded)
            {
                if (Application.isBatchMode) EditorApplication.Exit(1);
                return;
            }
            Debug.Log($"[AndroidBuild] {Path.GetFullPath(OutPath)} ({new FileInfo(OutPath).Length / (1024f * 1024f):0.0} MB)");
        }

        /// <summary>The app icon. Without this Android shows Unity's logo: it doesn't fall back on the game's own icon.
        /// The phone cuts it to a circle or a squircle two thirds as wide, so the art has a margin round it.</summary>
        static void SetIcons()
        {
#if UNITY_ANDROID
            Texture2D back = Icon("AndroidIcon"), front = Icon("AndroidIconFront"), mono = Icon("AndroidIconMono");   // mono: the bird, for themed icons
            var android = NamedBuildTarget.Android;
            var adaptive = PlayerSettings.GetPlatformIcons(android, UnityEditor.Android.AndroidPlatformIconKind.Adaptive);
            foreach (var i in adaptive) i.SetTextures(back, front, mono);
            PlayerSettings.SetPlatformIcons(android, UnityEditor.Android.AndroidPlatformIconKind.Adaptive, adaptive);

            static Texture2D Icon(string name)
            {
                var tex = AssetDatabase.LoadAssetAtPath<Texture2D>($"Assets/Naval/Art/{name}.png");
                if (tex == null) Debug.LogError($"[AndroidBuild] Icon missing: Assets/Naval/Art/{name}.png");
                return tex;
            }
#endif
        }

        /// <summary>Switching target recompiles the scripts, so the build carries on once that has settled.</summary>
        [InitializeOnLoadMethod]
        static void ResumeAfterSwitch()
        {
            if (!SessionState.GetBool(PendingKey, false)) return;
            EditorApplication.update -= BuildWhenReady;
            EditorApplication.update += BuildWhenReady;
        }

        static void BuildWhenReady()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            EditorApplication.update -= BuildWhenReady;
            if (!SessionState.GetBool(PendingKey, false)) return;
            SessionState.EraseBool(PendingKey);
            if (EditorUserBuildSettings.activeBuildTarget == BuildTarget.Android) Build();
            else Debug.LogError("[AndroidBuild] Failed: the editor is not on the Android target");
        }
    }
}
