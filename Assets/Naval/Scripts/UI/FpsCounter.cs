using UnityEngine;

namespace Naval
{
    /// <summary>
    /// Frames per second and the time one frame takes, averaged over half a second, beside the kill count.
    /// On every screen, menus included, while <see cref="GameSettings.ShowFps"/> is on.
    /// </summary>
    public class FpsCounter : MonoBehaviour
    {
        const float Interval = 0.5f;

        float since;
        int frames;
        string text;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Create()
        {
            if (FindAnyObjectByType<ModelReview.ModelLibrary>()) return;   // it has its own buttons in this corner
            var go = new GameObject("FpsCounter");
            DontDestroyOnLoad(go);
            go.AddComponent<FpsCounter>().useGUILayout = false;
        }

        void Update()
        {
            if (!GameSettings.ShowFps) { text = null; since = 0f; frames = 0; return; }
            // Unscaled: slow motion and the pause menu don't change the frame rate.
            since += Time.unscaledDeltaTime;
            frames++;
            if (since < Interval) return;
            text = $"{frames / since:0} FPS  ·  {since / frames * 1000f:0.0} ms";
            since = 0f;
            frames = 0;
        }

        void OnGUI()
        {
            GUI.depth = -110;   // over every window
            if (text == null || Event.current.type != EventType.Repaint) return;
            UIKit.Begin();
            var r = new Rect(UIKit.Pad + 94f, UIKit.Pad, UIKit.TextWidth(text, 13, true) + 20f, 24f);
            UIKit.Box(r, UIKit.WithAlpha(UIKit.Ink, 0.7f), 4f);   // reads over bright sky too
            UIKit.Text(r, text, 13, UIKit.Cream, true, TextAnchor.MiddleCenter);
        }
    }
}
