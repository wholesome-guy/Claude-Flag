using Naval.ModelReview;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Naval.EditorTools
{
    /// <summary>
    /// Naval > Model Library: opens the library scene and presses Play. The scene is a copy of the game's own
    /// NavalCombat scene (same sun, sky, fog, ocean, camera and post-processing volume), with the run and the
    /// player's ship taken out and the library and the weather put in.
    /// </summary>
    public static class ModelLibraryMenu
    {
        const string GameScene = "Assets/Scenes/NavalCombat.unity";
        const string LibraryScene = "Assets/Scenes/ModelLibrary.unity";

        [MenuItem("Naval/Model Library/Open (Play)", priority = 40)]
        public static void Open()
        {
            if (EditorApplication.isPlaying)
            {
                if (Object.FindAnyObjectByType<ModelLibrary>() != null) return;
                EditorApplication.isPlaying = false;
                EditorApplication.delayCall += Open;
                return;
            }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(LibraryScene) == null) BuildScene();
            EditorSceneManager.OpenScene(LibraryScene);
            EditorApplication.isPlaying = true;
        }

        [MenuItem("Naval/Model Library/Rebuild Scene", priority = 41)]
        public static void BuildScene()
        {
            if (EditorApplication.isPlaying) { Debug.LogWarning("[ModelLibrary] Stop Play mode first."); return; }
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(LibraryScene) != null) AssetDatabase.DeleteAsset(LibraryScene);
            if (!AssetDatabase.CopyAsset(GameScene, LibraryScene)) { Debug.LogError("[ModelLibrary] Couldn't copy " + GameScene); return; }
            var scene = EditorSceneManager.OpenScene(LibraryScene);

            foreach (var root in scene.GetRootGameObjects())
            {
                // The run, the player's ship and anything else that plays the game.
                if (root.GetComponent<RunDirector>() || root.GetComponent<ShipBuilder>()) { Object.DestroyImmediate(root); continue; }
                if (root.CompareTag("MainCamera"))
                {
                    foreach (var mb in root.GetComponents<MonoBehaviour>())
                        if (mb is ShipCamera or NavalHUD or RunHUD) Object.DestroyImmediate(mb);
                }
            }

            var lib = new GameObject("Model Library");
            // The game's weather drives the sun, ambient, fog and sky; the library holds it on a clear day.
            var weather = lib.AddComponent<WeatherDirector>();
            weather.randomWeather = false;
            weather.hazards = false;
            weather.freezeClock = true;
            // Present but switched off, so the weather doesn't add them: no dolphins swimming through the
            // model, and no music.
            lib.AddComponent<SeaLife>().enabled = false;
            lib.AddComponent<AudioDirector>().enabled = false;
            lib.AddComponent<ModelLibrary>();

            EditorSceneManager.SaveScene(scene);
            Debug.Log("[ModelLibrary] Built " + LibraryScene + " from " + GameScene + ".");
        }

        public const string BuildDir = "Builds/ModelLibrary";

        /// <summary>
        /// Builds the library as its own Windows app (Builds/ModelLibrary/ModelLibrary.exe), so the review
        /// doesn't need the editor. The game scene goes in as a second, never-loaded scene so every asset it
        /// references is in the build too. review_root.txt next to the exe points the app at this project's
        /// ModelReview folder, so editor and app share the same notes.
        /// </summary>
        [MenuItem("Naval/Model Library/Build Standalone", priority = 43)]
        public static void BuildStandalone()
        {
            if (EditorApplication.isPlaying) { Debug.LogWarning("[ModelLibrary] Stop Play mode first."); return; }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(LibraryScene) == null) BuildScene();

            string dir = System.IO.Path.GetFullPath(BuildDir);
            var options = new BuildPlayerOptions
            {
                scenes = new[] { LibraryScene, GameScene },
                locationPathName = System.IO.Path.Combine(dir, "ModelLibrary.exe"),
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None,
            };
            var report = BuildPipeline.BuildPlayer(options);
            var s = report.summary;
            if (s.result != UnityEditor.Build.Reporting.BuildResult.Succeeded)
            {
                Debug.LogError($"[ModelLibrary] Build {s.result}: {s.totalErrors} error(s). See the console above.");
                return;
            }
            System.IO.File.WriteAllText(System.IO.Path.Combine(dir, "review_root.txt"), ModelReviewStore.Root);
            Debug.Log("[ModelLibrary] Built " + options.locationPathName + " (notes: " + ModelReviewStore.Root + ").");
            EditorUtility.RevealInFinder(options.locationPathName);
        }

        [MenuItem("Naval/Model Library/Show Notes Folder", priority = 42)]
        public static void ShowNotes()
        {
            System.IO.Directory.CreateDirectory(ModelReviewStore.Root);
            EditorUtility.RevealInFinder(ModelReviewStore.NotesPath);
        }
    }
}
