using UnityEngine;

namespace Naval
{
    /// <summary>
    /// Frames per second and the time one frame takes, averaged over half a second, under the kill count.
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
            go.AddComponent<FpsCounter>().useGUILayout = true;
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
            // Draw order between scripts (a lower depth draws on top and sees clicks first). Unity only sorts by it
            // when the script takes the Layout pass, so every HUD script takes it and returns at once: no GUILayout here.
            GUI.depth = -110;   // over every window
            if (Event.current.type == EventType.Layout) return;
            if (text == null || Event.current.type != EventType.Repaint) return;
            float H = UIKit.Begin().y;
            // Under the kill counter, so the top row is free for the kill streak beside it.
            // On a phone the cargo count is there: it goes in the bottom left corner, under the joystick and clear of every window.
            var r = new Rect(TouchControls.On ? UIKit.SafeL + UIKit.Pad : UIKit.Pad, TouchControls.On ? H - UIKit.SafeB - 24f : NavalHUD.UnderTopRow, UIKit.TextWidth(text, 11, true) + 16f, 18f);
            UIKit.Box(r, UIKit.WithAlpha(UIKit.Ink, 0.7f), 4f);   // reads over bright sky too
            UIKit.Text(r, text, 11, UIKit.Cream, true, TextAnchor.MiddleCenter);
        }
    }
}
