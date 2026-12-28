using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Naval
{
    /// <summary>
    /// Every minute the sea slows down, and a captain with a level ready picks
    /// 1 of 3 upgrade cards. In multiplayer every captain picks at the same moment: the host calls the
    /// moment, each player picks on their own machine, and the sea stays slow until everyone is done.
    /// The last few seconds before a moment the sea eases into slow motion as a warning, so nobody is
    /// mid-broadside (clicking) when the cards appear; cards also ignore input for a moment after they
    /// show. Players who've picked see who the crew is still waiting for (<see cref="WaitingFor"/>).
    /// Solo has no timer: a level-up brings its cards at once (after a short ease into slow motion),
    /// since there's no crew to keep in step.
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
        [Tooltip("Real seconds before a moment that the sea starts slowing down, as a warning.")]
        public float warnTime = 3f;
        [Tooltip("Cards ignore clicks and keys for this long after they appear (stray clicks from firing).")]
        public float pickGuard = 0.7f;
        [Tooltip("Solo: real seconds from a level-up to its cards, while the sea eases into slow motion (the XP sparks land, the gauge blows and the LEVEL burst reads; nobody is mid-click).")]
        public float soloDelay = 1.1f;

        /// <summary>Playing alone: no upgrade timer, a level-up's cards come at once.</summary>
        /// <summary>Solo: no timer, cards at each level-up. The Playground can run the co-op timer offline instead
        /// (<see cref="DebugPanel.CoopTimer"/>), to see and test it without a crew.</summary>
        public static bool Solo => !Net.Online && !(DebugPanel.Playground && DebugPanel.CoopTimer);

        public bool Running { get; set; }
        public bool Choosing { get; private set; }
        public float TimeToNext => Mathf.Max(0f, interval - timer);
        public float AutoPickRemaining => Mathf.Max(0f, autoPickAfter - (Time.unscaledTime - choiceStart));
        /// <summary>The cards have been up long enough to take a deliberate pick.</summary>
        public bool CanPick => Time.unscaledTime - choiceStart >= pickGuard;
        /// <summary>The countdown is in its last seconds and someone will choose: the sea is slowing.</summary>
        public bool Warning { get; private set; }
        /// <summary>Names of the captains still choosing (everyone sees it; the HUD shows it to those done).</summary>
        public List<string> WaitingFor { get; } = new();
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
        float soloWait;
        float choiceStart;
        const float BaseFixedDelta = 0.02f;
        bool slowed;
        // Host: other players still choosing, and when they started (real time), so a lost player can't stall the game.
        readonly Dictionary<ulong, float> remoteChoosers = new();

        void Awake()
        {
            Instance = this;
            warnTime = Mathf.Min(warnTime, 3f);   // playtest: 5 s of slow-down before the cards was too long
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
            // Solo, the Esc menu freezes the game, so it stops the auto-pick clock too (that runs on real time).
            // Online the sea doesn't stop for one player: the clock runs on, or the crew would wait in slow motion.
            bool held = PauseMenu.Open && !Net.Online;
            if (Choosing && held) choiceStart += Time.unscaledDeltaTime;
            if (Choosing)
            {
                var kb = Keyboard.current;
                // The Esc menu is over the cards: no picks through it.
                if (kb != null && !PauseMenu.Open)
                {
                    if (kb.digit1Key.wasPressedThisFrame) Pick(0);
                    else if (kb.digit2Key.wasPressedThisFrame) Pick(1);
                    else if (kb.digit3Key.wasPressedThisFrame) Pick(2);
                    else if (kb.digit4Key.wasPressedThisFrame) Pick(3);
                }
                if (Choosing && !held && AutoPickRemaining <= 0f) Pick(Random.Range(0, Offer.Count));
            }

            if (!Net.IsAuthority) return;

            // Drop players who never answered (left, or lost connection).
            if (remoteChoosers.Count > 0)
            {
                var stale = staleScratch; stale.Clear();
                foreach (var kv in remoteChoosers) if (Time.unscaledTime - kv.Value > autoPickAfter + 8f) stale.Add(kv.Key);
                foreach (var id in stale) remoteChoosers.Remove(id);
            }
            UpdateWaitingFor();
            // Something else has the game frozen (the Esc menu, a tutorial card): leave time alone.
            if (Time.timeScale <= 0f) return;
            if (Solo) { UpdateSolo(); return; }
            bool choosingNow = Choosing || remoteChoosers.Count > 0;
            // The warning: in the last seconds, if anyone has a level to spend, ease into slow motion.
            Warning = Running && !choosingNow && TimeToNext <= warnTime && AnyoneReady();
            // A cinematic hit holds time for its moment; afterwards the scale is set afresh.
            if (HitCam.Active) appliedScale = -1f;
            else if (choosingNow) SetScale(slowTimeScale);
            else if (Warning) SetScale(Mathf.Lerp(1f, slowTimeScale, Mathf.SmoothStep(0f, 1f, 1f - TimeToNext / Mathf.Max(0.01f, warnTime))));
            else SetScale(1f);

            if (!Running || choosingNow) return;
            // The warning counts down in real seconds, even as the sea slows.
            timer += Warning ? Time.unscaledDeltaTime : Time.deltaTime;
            if (timer < interval) return;
            timer = 0f;
            Warning = false;
            StartMoment();
        }

        /// <summary>Solo: as soon as a level is ready (and the run is on), ease into slow motion and show its cards.</summary>
        void UpdateSolo()
        {
            Warning = false;
            if (Choosing) { soloWait = 0f; SetScale(slowTimeScale); return; }
            // A cinematic hit has time for a moment: the cards wait until it's over.
            if (HitCam.Active) { soloWait = 0f; appliedScale = -1f; return; }
            if (!Running || !AnyoneReady()) { soloWait = 0f; SetScale(1f); return; }
            soloWait += Time.unscaledDeltaTime;
            SetScale(Mathf.Lerp(1f, slowTimeScale, Mathf.SmoothStep(0f, 1f, soloWait / Mathf.Max(0.01f, soloDelay))));
            if (soloWait < soloDelay) return;
            soloWait = 0f;
            StartMoment();
        }

        /// <summary>Host: someone in the crew has cards open.</summary>
        public bool CrewChoosing => Choosing || remoteChoosers.Count > 0;

        static bool AnyoneReady()
        {
            foreach (var c in Captain.All) if (c && !c.IsSunk && !c.Escaped && c.PendingLevels > 0) return true;
            return false;
        }

        /// <summary>Host: who is still choosing, by name.</summary>
        void UpdateWaitingFor()
        {
            WaitingFor.Clear();
            if (Choosing && Chooser) WaitingFor.Add(NameOf(Chooser));
            foreach (var kv in remoteChoosers)
            {
                var c = NetSession.CaptainFor(kv.Key);
                WaitingFor.Add(c ? NameOf(c) : "a crewmate");
            }
        }

        static string NameOf(Captain c) => string.IsNullOrEmpty(c.displayName) ? "Captain" : c.displayName;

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

        static readonly List<ulong> staleScratch = new List<ulong>();

        /// <summary>Host: a client finished choosing.</summary>
        public void OnNetChoosingDone(ulong client) => remoteChoosers.Remove(client);

        void BeginChoosing(Captain c)
        {
            Chooser = c;
            Offer.Clear();
            Offer.AddRange(UpgradeCards.Roll(c, 3 + Mathf.Max(0, c.loadout.extraOffers), out int blessed, out string blessing));
            BlessedIndex = blessed;
            Blessing = blessing;
            if (Offer.Count == 0)
            {
                c.PendingLevels = 0;
                // Nothing to offer: a client must still tell the host, or the sea stays slow until the time-out.
                if (!Choosing && Net.IsClient) NetSession.Instance.SendChoosingDone();
                EndChoosing();
                return;
            }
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
            if (!CanPick && AutoPickRemaining > 0f) return;   // a stray click from firing, not a choice
            var card = Offer[index];
            LastPicked = card; LastPickedIndex = index; LastPickedCount = Offer.Count; LastPickedAt = Time.unscaledTime;
            var at = Chooser ? Chooser.transform.position : Vector3.zero;
            Sfx.Play(Sfx.Kind.CardPick, at, 0.9f);
            Sfx.Play(Sfx.Kind.CardFly, at, 0.7f);
            UpgradeCards.Apply(Chooser, card, Offer);
            if (Net.Online) NetSession.Instance.CardPicked(Chooser, card.id);
            Chooser.PendingLevels--;
            if (Chooser.PendingLevels > 0 && !Chooser.IsSunk) BeginChoosing(Chooser);
            if (Offer.Count == 0 || Chooser.PendingLevels <= 0 || Chooser.IsSunk) EndChoosing();
        }

        /// <summary>The run is over: close any open pick so the results screen isn't left in slow motion.</summary>
        public void StopRun()
        {
            Running = false;
            Warning = false;
            remoteChoosers.Clear();
            EndChoosing();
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
        void SetSlow(bool slow) => SetScale(slow ? slowTimeScale : 1f);

        float appliedScale = 1f;

        void SetScale(float scale)
        {
            slowed = scale < 0.999f;
            if (Mathf.Abs(scale - appliedScale) < 0.005f) return;
            appliedScale = scale;
            ApplyTimeScale(scale);
        }

        public static void ApplyTimeScale(float scale)
        {
            Time.timeScale = scale;
            // Slow motion shrinks the physics step; fast-forward keeps the normal step so contacts stay stable.
            Time.fixedDeltaTime = BaseFixedDelta * Mathf.Clamp(scale, 0.01f, 1f);
        }

        public void NetWrite(System.IO.BinaryWriter w)
        {
            w.Write(Running);
            w.Write(timer);
            w.Write(Time.timeScale);
            w.Write(Warning);
            w.Write((byte)Mathf.Min(WaitingFor.Count, 8));
            for (int i = 0; i < WaitingFor.Count && i < 8; i++) w.Write(WaitingFor[i]);
        }

        /// <summary>Client: the host's countdown and time scale.</summary>
        public void NetRead(System.IO.BinaryReader r)
        {
            Running = r.ReadBoolean();
            timer = r.ReadSingle();
            float scale = r.ReadSingle();
            if (!Mathf.Approximately(scale, Time.timeScale)) ApplyTimeScale(scale);
            Warning = r.ReadBoolean();
            WaitingFor.Clear();
            int n = r.ReadByte();
            for (int i = 0; i < n; i++) WaitingFor.Add(r.ReadString());
        }
    }
}
