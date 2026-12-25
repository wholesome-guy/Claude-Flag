using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Naval
{
    /// <summary>
    /// Every minute the sea slows down, and a captain with a level ready picks
    /// 1 of 3 upgrade cards. In multiplayer every captain picks at the same moment: the host calls the
    /// moment, each player picks on their own machine, and the sea stays slow until everyone is done.
    /// </summary>
    public class UpgradeDirector : MonoBehaviour
    {
        public static UpgradeDirector Instance { get; private set; }

        [Tooltip("Seconds of sailing between upgrade moments.")]
        public float interval = 60f;
        [Tooltip("Seconds of sailing before the first upgrade moment.")]
        public float firstMomentAfter = 30f;
        [Tooltip("Game speed while choosing.")]
        public float slowTimeScale = 0.15f;
        [Tooltip("Real seconds before a card is picked for you.")]
        public float autoPickAfter = 25f;

        public bool Running { get; set; }
        public bool Choosing { get; private set; }
        public float TimeToNext => Mathf.Max(0f, interval - timer);
        public float AutoPickRemaining => Mathf.Max(0f, autoPickAfter - (Time.unscaledTime - choiceStart));
        public List<UpgradeCard> Offer { get; } = new();
        /// <summary>The card the sea goddess picked for this captain's situation (-1 if none), and why.</summary>
        public int BlessedIndex { get; private set; } = -1;
        public string Blessing { get; private set; }
        public Captain Chooser { get; private set; }
        /// <summary>The card just taken, for the HUD's fly-away animation (unscaled time).</summary>
        public UpgradeCard LastPicked { get; private set; }
        public int LastPickedIndex { get; private set; }
        public int LastPickedCount { get; private set; }
        public float LastPickedAt { get; private set; } = -99f;

        float timer;
        float choiceStart;
        const float BaseFixedDelta = 0.02f;
        bool slowed;
        // Host: other players still choosing, and when they started (real time), so a lost player can't stall the game.
        readonly Dictionary<ulong, float> remoteChoosers = new();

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
            SetSlow(false);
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
                    else if (kb.digit4Key.wasPressedThisFrame) Pick(3);
                }
                if (Choosing && AutoPickRemaining <= 0f) Pick(Random.Range(0, Offer.Count));
            }

            if (!Net.IsAuthority) return;

            // Drop players who never answered (left, or lost connection).
            if (remoteChoosers.Count > 0)
            {
                var stale = new List<ulong>();
                foreach (var kv in remoteChoosers) if (Time.unscaledTime - kv.Value > autoPickAfter + 8f) stale.Add(kv.Key);
                foreach (var id in stale) remoteChoosers.Remove(id);
            }
            SetSlow(Choosing || remoteChoosers.Count > 0);

            if (!Running || Choosing || remoteChoosers.Count > 0) return;
            timer += Time.deltaTime;
            if (timer < interval) return;
            timer = 0f;
            StartMoment();
        }

        /// <summary>Host: every captain with a level ready picks now.</summary>
        void StartMoment()
        {
            bool anyone = false;
            foreach (var c in Captain.All)
            {
                if (c.IsSunk || c.Escaped || c.PendingLevels <= 0) continue;
                anyone = true;
                if (c.IsLocal) BeginChoosing(c);
                else if (Net.IsServing)
                {
                    remoteChoosers[c.OwnerClientId] = Time.unscaledTime;
                    NetSession.Instance.SendUpgradeMoment(c.OwnerClientId);
                }
            }
            var me = Captain.Local;
            if (me != null && !me.IsSunk && me.PendingLevels <= 0)
                RunLog.PostLocal(anyone ? "Upgrade moment: the crew is choosing" : "Upgrade moment: no level ready yet", new Color(0.8f, 0.8f, 0.8f));
        }

        /// <summary>Client: the host called an upgrade moment.</summary>
        public void OnNetMoment()
        {
            var c = Captain.Local;
            if (c != null && !c.IsSunk && c.PendingLevels > 0) BeginChoosing(c);
            else NetSession.Instance.SendChoosingDone();
        }

        /// <summary>Host: a client finished choosing.</summary>
        public void OnNetChoosingDone(ulong client) => remoteChoosers.Remove(client);

        void BeginChoosing(Captain c)
        {
            Chooser = c;
            Offer.Clear();
            Offer.AddRange(UpgradeCards.Roll(c, 3 + Mathf.Max(0, c.loadout.extraOffers), out int blessed, out string blessing));
            BlessedIndex = blessed;
            Blessing = blessing;
            if (Offer.Count == 0) { c.PendingLevels = 0; EndChoosing(); return; }
            if (!Choosing)
            {
                Choosing = true;
                GameUI.OpenMenus++;
            }
            choiceStart = Time.unscaledTime;
        }

        public void Pick(int index)
        {
            if (!Choosing || index < 0 || index >= Offer.Count) return;
            var card = Offer[index];
            LastPicked = card; LastPickedIndex = index; LastPickedCount = Offer.Count; LastPickedAt = Time.unscaledTime;
            var at = Chooser ? Chooser.transform.position : Vector3.zero;
            Sfx.Play(Sfx.Kind.CardPick, at, 0.9f);
            Sfx.Play(Sfx.Kind.CardFly, at, 0.7f);
            UpgradeCards.Apply(Chooser, card);
            if (Net.Online) NetSession.Instance.CardPicked(Chooser, card.id);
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
            if (Net.IsClient) NetSession.Instance.SendChoosingDone();
        }

        /// <summary>The host decides when the sea is slow; clients copy the host's time scale.</summary>
        void SetSlow(bool slow)
        {
            if (slow == slowed) return;
            slowed = slow;
            ApplyTimeScale(slow ? slowTimeScale : 1f);
        }

        public static void ApplyTimeScale(float scale)
        {
            Time.timeScale = scale;
            Time.fixedDeltaTime = BaseFixedDelta * scale;
        }

        public void NetWrite(System.IO.BinaryWriter w)
        {
            w.Write(Running);
            w.Write(timer);
            w.Write(Time.timeScale);
        }

        /// <summary>Client: the host's countdown and time scale.</summary>
        public void NetRead(System.IO.BinaryReader r)
        {
            Running = r.ReadBoolean();
            timer = r.ReadSingle();
            float scale = r.ReadSingle();
            if (!Mathf.Approximately(scale, Time.timeScale)) ApplyTimeScale(scale);
        }
    }
}
