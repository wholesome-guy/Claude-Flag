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

        [MenuItem("Naval/Model Library/Show Notes Folder", priority = 42)]
        public static void ShowNotes()
        {
            System.IO.Directory.CreateDirectory(ModelReviewStore.Root);
            EditorUtility.RevealInFinder(ModelReviewStore.NotesPath);
        }
    }
}
