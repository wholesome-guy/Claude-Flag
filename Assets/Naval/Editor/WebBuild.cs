using System.IO;
using System.IO.Compression;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Naval.EditorTools
{
    /// <summary>
    /// The itch.io web build: solo only (the Crew tab and voice chat are left out under UNITY_WEBGL).
    /// Gzip with the decompression fallback, because itch.io doesn't send the Content-Encoding headers
    /// Unity's compressed files need; the loader then unpacks them in the browser.
    /// Batch mode: Unity.exe -batchmode -quit -projectPath . -buildTarget WebGL -executeMethod Naval.EditorTools.WebBuild.Build
    /// </summary>
    public static class WebBuild
    {
        const string OutDir = "Builds/Web";
        const string ZipPath = "Builds/Jackdaw-Web.zip";

        const string PendingKey = "Naval.WebBuild.Pending";

        [MenuItem("Naval/Build/Web (itch.io)")]
        public static void Build()
        {
            // URP strips shader variants for the editor's ACTIVE target, not the one being built. Built from the
            // Windows target it keeps only the PC asset's variants, and every ship is invisible on the web.
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.WebGL)
            {
                if (Application.isBatchMode)
                {
                    Debug.LogError("[WebBuild] Failed: start batch mode with -buildTarget WebGL");
                    EditorApplication.Exit(1);
                    return;
                }
                SessionState.SetBool(PendingKey, true);
                if (!EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.WebGL, BuildTarget.WebGL))
                {
                    SessionState.EraseBool(PendingKey);
                    Debug.LogError("[WebBuild] Failed: could not switch the editor to the Web target");
                    return;
                }
                ResumeAfterSwitch();
                return;
            }

            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
            PlayerSettings.WebGL.decompressionFallback = true;
            PlayerSettings.WebGL.dataCaching = true;
            PlayerSettings.WebGL.nameFilesAsHashes = false;
            PlayerSettings.runInBackground = true;
            // itch.io's embed size should match: 1280 x 720, with its fullscreen button on.
            PlayerSettings.defaultWebScreenWidth = 1280;
            PlayerSettings.defaultWebScreenHeight = 720;

            var scenes = new[] { "Assets/Scenes/NavalCombat.unity" };
            if (Directory.Exists(OutDir)) Directory.Delete(OutDir, true);
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = OutDir,
                target = BuildTarget.WebGL,
                options = BuildOptions.None,
            });

            var s = report.summary;
            Debug.Log($"[WebBuild] {s.result}: {s.totalErrors} errors, {s.totalSize / (1024f * 1024f):0.0} MB, {s.totalTime.TotalMinutes:0.0} min");
            if (s.result != BuildResult.Succeeded)
            {
                if (Application.isBatchMode) EditorApplication.Exit(1);
                return;
            }

            QuietPointerLockErrors(Path.Combine(OutDir, "index.html"));

            // itch.io wants a zip with index.html at its top level.
            if (File.Exists(ZipPath)) File.Delete(ZipPath);
            ZipFile.CreateFromDirectory(OutDir, ZipPath, System.IO.Compression.CompressionLevel.Optimal, false);
            Debug.Log($"[WebBuild] Zipped to {Path.GetFullPath(ZipPath)} ({new FileInfo(ZipPath).Length / (1024f * 1024f):0.0} MB)");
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
            if (EditorUserBuildSettings.activeBuildTarget == BuildTarget.WebGL) Build();
            else Debug.LogError("[WebBuild] Failed: the editor is not on the Web target");
        }

        /// <summary>
        /// A browser can refuse to lock the mouse (the camera locks it on a click), and Unity's loader shows any
        /// unhandled promise error as a "An error occurred running the Unity content" alert. That one is harmless,
        /// so the page swallows it before the loader's own handler sees it (ours is registered first).
        /// </summary>
        static void QuietPointerLockErrors(string indexPath)
        {
            const string marker = "<!-- jackdaw: pointer lock -->";
            string html = File.ReadAllText(indexPath);
            if (html.Contains(marker)) return;
            const string guard = marker + @"
    <script>
      window.addEventListener('unhandledrejection', function (e) {
        var r = e.reason, text = String(r && (r.message || r));
        if ((r && r.name === 'WrongDocumentError') || /pointer ?lock/i.test(text)) {
          e.preventDefault();
          e.stopImmediatePropagation();
          console.warn('Pointer lock refused (ignored): ' + text);
        }
      });
    </script>
  </head>";
            int at = html.IndexOf("</head>", System.StringComparison.OrdinalIgnoreCase);
            if (at < 0) { Debug.LogWarning("[WebBuild] No </head> in index.html; pointer lock guard not added"); return; }
            File.WriteAllText(indexPath, html.Substring(0, at) + guard + html.Substring(at + "</head>".Length));
        }
    }
}
