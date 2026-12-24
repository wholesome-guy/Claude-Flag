using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Naval
{
    /// <summary>
    /// Every minute the sea slows down, and a captain with a level ready picks
    /// 1 of 3 upgrade cards. In multiplayer every captain picks at the same moment.
    /// </summary>
    public class UpgradeDirector : MonoBehaviour
    {
        public static UpgradeDirector Instance { get; private set; }

        [Tooltip("Seconds of sailing between upgrade moments.")]
        public float interval = 60f;
        [Tooltip("Seconds of sailing before the first upgrade moment.")]
        public float firstMomentAfter = 45f;
        [Tooltip("Game speed while choosing.")]
        public float slowTimeScale = 0.15f;
        [Tooltip("Real seconds before a card is picked for you.")]
        public float autoPickAfter = 25f;

        public bool Running { get; set; }
        public bool Choosing { get; private set; }
        public float TimeToNext => Mathf.Max(0f, interval - timer);
        public float AutoPickRemaining => Mathf.Max(0f, autoPickAfter - (Time.unscaledTime - choiceStart));
        public List<UpgradeCard> Offer { get; } = new();
        public Captain Chooser { get; private set; }

        float timer;
        float choiceStart;
        const float BaseFixedDelta = 0.02f;

        void Awake()
        {
            Instance = this;
            timer = interval - firstMomentAfter; // the first moment comes sooner
        }

        // Re-register after a script reload in the editor (statics are cleared, Awake doesn't run again).
        void OnEnable() => Instance = this;

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (Choosing) EndChoosing();
        }

        void Update()
        {
            if (Choosing)
            {
                var kb = Keyboard.current;
                if (kb != null)
                {
                    if (kb.digit1Key.wasPressedThisFrame) Pick(0);
                    else if (kb.digit2Key.wasPressedThisFrame) Pick(1);
                    else if (kb.digit3Key.wasPressedThisFrame) Pick(2);
                }
                if (Choosing && AutoPickRemaining <= 0f) Pick(Random.Range(0, Offer.Count));
                return;
            }

            if (!Running || !Net.IsAuthority) return;
            timer += Time.deltaTime;
            if (timer < interval) return;
            timer = 0f;

            var c = LocalCaptain();
            if (c != null && !c.IsSunk && c.PendingLevels > 0) BeginChoosing(c);
            else RunLog.Post("Upgrade moment: no level ready yet", new Color(0.8f, 0.8f, 0.8f));
        }

        static Captain LocalCaptain()
        {
            foreach (var c in Captain.All) if (c.GetComponent<PlayerShipInput>()) return c;
            return Captain.All.Count > 0 ? Captain.All[0] : null;
        }

        void BeginChoosing(Captain c)
        {
            Chooser = c;
            Offer.Clear();
            Offer.AddRange(UpgradeCards.Roll(c, 3));
            if (Offer.Count == 0) { c.PendingLevels = 0; return; }
            if (!Choosing)
            {
                Choosing = true;
                GameUI.OpenMenus++;
                Time.timeScale = slowTimeScale;
                Time.fixedDeltaTime = BaseFixedDelta * slowTimeScale;
            }
            choiceStart = Time.unscaledTime;
        }

        public void Pick(int index)
        {
            if (!Choosing || index < 0 || index >= Offer.Count) return;
            UpgradeCards.Apply(Chooser, Offer[index]);
            Chooser.PendingLevels--;
            if (Chooser.PendingLevels > 0 && !Chooser.IsSunk) BeginChoosing(Chooser);
            if (Offer.Count == 0 || Chooser.PendingLevels <= 0 || Chooser.IsSunk) EndChoosing();
        }

        void EndChoosing()
        {
            if (!Choosing) return;
            Choosing = false;
            Offer.Clear();
            GameUI.OpenMenus = Mathf.Max(0, GameUI.OpenMenus - 1);
            Time.timeScale = 1f;
            Time.fixedDeltaTime = BaseFixedDelta;
        }
    }
}
