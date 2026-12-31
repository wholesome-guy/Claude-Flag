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
        [Tooltip("Playing alone: game speed while the ammunition wheel is up (hold R).")]
        public float wheelTimeScale = 0.25f;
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
        /// <summary>The auto-pick clock starts once every card has been revealed.</summary>
        public float AutoPickRemaining => Mathf.Max(0f, autoPickAfter - Mathf.Max(0f, RevealClock - RevealEnd));
        /// <summary>The cards have been up long enough to take a deliberate pick, and all of them are face up.</summary>
        public bool CanPick => RevealClock >= Mathf.Max(pickGuard, RevealEnd + 0.15f);

        // ---------- the reveal ----------
        // Cards come up face down. One at a time each glows in its rarity's colour (longer for rarer cards, so the
        // hope builds), then flips; each flip a note higher. Now and then a card's glow swells into the next rarity's colour before it flips, and it
        // into the next rarity up. A click, Space or Enter skips to the end.

        /// <summary>Each offered card's rarity (after any upgrade on reveal).</summary>
        public List<int> OfferRarity { get; } = new();
        /// <summary>The rarity each card first shows (lower than <see cref="OfferRarity"/> if it upgrades on reveal).</summary>
        public List<int> OfferShownRarity { get; } = new();
        /// <summary>When each card's glow starts and when it flips (seconds of <see cref="RevealClock"/>).</summary>
        public List<float> GlowAt { get; } = new();
        public List<float> FlipAt { get; } = new();
        /// <summary>When every card is face up (seconds of <see cref="RevealClock"/>).</summary>
        public float RevealEnd { get; private set; }
        /// <summary>Real seconds since these cards came up (held while the Esc menu is open solo).</summary>
        public float RevealClock => Time.unscaledTime - choiceStart;
        public bool Revealing => Choosing && RevealClock < RevealEnd;
        // Playtest: the old reveal (0.22 deal, 0.14 flip, 0.08 glow) was over before you could read it.
        public const float DealTime = 0.55f, DealStagger = 0.12f, FlipTime = 0.38f, FlipGap = 0.18f, ShiftHold = 0.55f;
        public bool UpgradesOnReveal(int i) => i >= 0 && i < OfferRarity.Count && OfferRarity[i] != OfferShownRarity[i];
        /// <summary>When card <paramref name="i"/>'s glow changes to its upgraded rarity (face down, before it flips).</summary>
        public List<float> ShiftAt { get; } = new();
        public float UpgradeAt(int i) => i < ShiftAt.Count ? ShiftAt[i] : FlipAt[i];
        /// <summary>The rarity card <paramref name="i"/> shows right now.</summary>
        public int RarityNow(int i) => UpgradesOnReveal(i) && RevealClock < UpgradeAt(i) ? OfferShownRarity[i] : OfferRarity[i];
        public int LastPickedRarity { get; private set; }
        int flipsPlayed, upgradesPlayed;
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
            SetScale(NormalScale);
        }

        void Update()
        {
            // Solo, the Esc menu freezes the game, so it stops the auto-pick clock too (that runs on real time).
            // Online the sea doesn't stop for one player: the clock runs on, or the crew would wait in slow motion.
            bool held = PauseMenu.Open && !Net.Online;
            if (Choosing && held) choiceStart += Time.unscaledDeltaTime;
            if (Choosing && !held) UpdateReveal();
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
                foreach (var kv in remoteChoosers) if (Time.unscaledTime - kv.Value > autoPickAfter + 20f) stale.Add(kv.Key);   // + the reveal, which can run ~10 s
                foreach (var id in stale) remoteChoosers.Remove(id);
            }
            UpdateWaitingFor();
            // Something else has the game frozen (the Esc menu, a tutorial card): leave time alone.
            if (Time.timeScale <= 0f) return;
            // Offline the sea slows under the ammunition wheel; a crew keeps sailing at full speed.
            wheelBlend = Mathf.MoveTowards(wheelBlend, AmmoWheel.IsOpen && !Net.Online ? 1f : 0f, Time.unscaledDeltaTime / 0.12f);
            if (Solo) { UpdateSolo(); return; }
            bool choosingNow = Choosing || remoteChoosers.Count > 0;
            // The warning: in the last seconds, if anyone has a level to spend, ease into slow motion.
            Warning = Running && !choosingNow && TimeToNext <= warnTime && AnyoneReady();
            // A cinematic hit holds time for its moment; afterwards the scale is set afresh.
            if (HitCam.Active) appliedScale = -1f;
            else if (choosingNow) SetScale(slowTimeScale);
            else if (Warning) SetScale(Mathf.Lerp(SailingScale, slowTimeScale, Mathf.SmoothStep(0f, 1f, 1f - TimeToNext / Mathf.Max(0.01f, warnTime))));
            else SetScale(SailingScale);

            if (!Running || choosingNow) return;
            // The warning counts down in real seconds, even as the sea slows.
            timer += Warning ? Time.unscaledDeltaTime : Time.deltaTime;
            if (timer < interval) return;
            timer = 0f;
            Warning = false;
            StartMoment();
        }

        /// <summary>Lay out the reveal for a new offer: rarities, glows and flips.</summary>
        void PlanReveal()
        {
            OfferRarity.Clear(); OfferShownRarity.Clear(); GlowAt.Clear(); FlipAt.Clear(); ShiftAt.Clear();
            flipsPlayed = upgradesPlayed = 0;
            // Late in a run levels come every few seconds: commons flip at once there, and only rare or better get a glow.
            bool fast = Chooser && Chooser.Level >= 40;
            float t = DealTime + DealStagger * (Offer.Count - 1);   // every card is in place before the first glow
            for (int i = 0; i < Offer.Count; i++)
            {
                int shown = UpgradeCards.RollRarity(Chooser);
                int final = shown < UpgradeCards.Legendary && Random.value < UpgradeCards.UpgradeOnReveal ? shown + 1 : shown;
                OfferShownRarity.Add(shown); OfferRarity.Add(final);
                float glow = shown switch
                {
                    UpgradeCards.Legendary => 1.6f,
                    UpgradeCards.Epic => 1.15f,
                    UpgradeCards.Rare => 0.8f,
                    _ => fast ? 0f : 0.45f,
                };
                GlowAt.Add(t);
                t += glow;
                if (final != shown)
                {
                    // An upgrade: the glow first reads as its own rarity, then swells into the next one up and holds there.
                    if (glow < 0.45f) t += 0.45f - glow;
                    ShiftAt.Add(t);
                    t += ShiftHold + 0.4f * (final - UpgradeCards.Common);
                }
                else ShiftAt.Add(t);
                FlipAt.Add(t);
                t += FlipTime + (fast && shown == UpgradeCards.Common ? -0.2f : FlipGap);
            }
            RevealEnd = t;
        }

        /// <summary>The reveal's sounds and shakes, and skipping it.</summary>
        void UpdateReveal()
        {
            float clock = RevealClock;
            var at = Chooser ? Chooser.transform.position : Vector3.zero;
            if (clock < RevealEnd)
            {
                var kb = Keyboard.current; var mouse = Mouse.current;
                bool skip = !PauseMenu.Open && ((TouchControls.On && TouchControls.AnyTap && clock > DealTime + 0.1f) || (mouse != null && mouse.leftButton.wasPressedThisFrame && clock > DealTime + 0.1f)
                    || (kb != null && (kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame)));
                if (skip)
                {
                    choiceStart = Time.unscaledTime - RevealEnd;
                    flipsPlayed = upgradesPlayed = Offer.Count;
                    int best = 0;
                    foreach (var r in OfferRarity) best = Mathf.Max(best, r);
                    Sfx.Play(Sfx.Kind.CardFly, at, 0.6f);
                    if (best >= UpgradeCards.Epic) Sfx.Play(Sfx.Kind.Fanfare, at, best == UpgradeCards.Legendary ? 0.5f : 0.3f);
                    return;
                }
            }
            while (flipsPlayed < FlipAt.Count && clock >= FlipAt[flipsPlayed])
            {
                int i = flipsPlayed++;
                Sfx.Play(Sfx.Kind.CardFly, at, 0.65f, Sfx.Ladder("flip", 0.9f, 1.5f));
                RarityBurst(OfferRarity[i], at, UpgradesOnReveal(i));
            }
            // The glow changing colour: a rising shimmer and a nudge, the payoff saved for the flip.
            while (upgradesPlayed < FlipAt.Count && (!UpgradesOnReveal(upgradesPlayed) || clock >= UpgradeAt(upgradesPlayed)))
            {
                if (UpgradesOnReveal(upgradesPlayed)) { Sfx.Play(Sfx.Kind.Sparkle, at, 0.7f, 0.9f + 0.2f * OfferRarity[upgradesPlayed]); ShipCamera.Shake(at, 0.1f); }
                upgradesPlayed++;
            }
        }

        /// <summary>A card turned face up at <paramref name="rarity"/>: rare stings, epic and legendary blow the fanfare and shake.</summary>
        static void RarityBurst(int rarity, Vector3 at, bool upgraded)
        {
            if (upgraded) Sfx.Play(Sfx.Kind.CardPick, at, 0.9f, 1.2f);
            switch (rarity)
            {
                case UpgradeCards.Rare: Sfx.Play(Sfx.Kind.Sparkle, at, 0.6f, 1.2f); ShipCamera.Shake(at, 0.12f); break;
                case UpgradeCards.Epic: Sfx.Play(Sfx.Kind.Sparkle, at, 0.7f, 1.4f); Sfx.Play(Sfx.Kind.Fanfare, at, 0.3f); ShipCamera.Shake(at, 0.25f); break;
                case UpgradeCards.Legendary:
                    Sfx.Play(Sfx.Kind.Fanfare, at, 0.6f); Sfx.Play(Sfx.Kind.DeepImpact, at, 0.4f); Sfx.Play(Sfx.Kind.Sparkle, at, 0.8f, 1.6f);
                    ShipCamera.Shake(at, 0.5f);
                    break;
            }
        }

        /// <summary>Solo: as soon as a level is ready (and the run is on), ease into slow motion and show its cards.</summary>
        void UpdateSolo()
        {
            Warning = false;
            if (Choosing) { soloWait = 0f; SetScale(slowTimeScale); return; }
            // A cinematic hit has time for a moment: the cards wait until it's over.
            if (HitCam.Active) { soloWait = 0f; appliedScale = -1f; return; }
            // So do they while the ammunition wheel is up, rather than snatch the mouse from it.
            if (!Running || !AnyoneReady() || AmmoWheel.IsOpen) { soloWait = 0f; SetScale(SailingScale); return; }
            soloWait += Time.unscaledDeltaTime;
            SetScale(Mathf.Lerp(SailingScale, slowTimeScale, Mathf.SmoothStep(0f, 1f, soloWait / Mathf.Max(0.01f, soloDelay))));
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
                    NetSession.Instance.SendUpgradeMoment(c.OwnerClientId, c.PendingLevels);
                }
            }
            var me = Captain.Local;
            if (me != null && !me.IsSunk && me.PendingLevels <= 0)
                RunLog.PostLocal(anyone ? "Upgrade moment: the crew is choosing" : "Upgrade moment: no level ready yet", new Color(0.8f, 0.8f, 0.8f));
        }

        /// <summary>Client: the host called an upgrade moment. <paramref name="hostPending"/> is the levels the host
        /// counts for us: a level gained just before the moment may not have reached us yet (state goes out 4 times a second).</summary>
        public void OnNetMoment(int hostPending = 0)
        {
            if (Choosing) return;   // still picking from the last one: don't re-roll the open offer
            var c = Captain.Local;
            if (c != null && hostPending > c.PendingLevels) c.PendingLevels = hostPending;
            if (c != null && !c.IsSunk && c.PendingLevels > 0) BeginChoosing(c);
            else NetSession.Instance.SendChoosingDone();
        }

        static readonly List<ulong> staleScratch = new List<ulong>();

        /// <summary>Host: a client finished choosing.</summary>
        public void OnNetChoosingDone(ulong client) => remoteChoosers.Remove(client);

        /// <summary>Host: a client picked a card. Each card has its own reveal and auto-pick clock, so the wait for
        /// a stuck client restarts per card (it was per moment: two or more cards ran past it, and the sea sped up
        /// under a client still choosing).</summary>
        public void OnNetPicked(ulong client) { if (remoteChoosers.ContainsKey(client)) remoteChoosers[client] = Time.unscaledTime; }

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
            PlanReveal();
        }

        public void Pick(int index)
        {
            if (!Choosing || index < 0 || index >= Offer.Count) return;
            if (!CanPick && AutoPickRemaining > 0f) return;   // a stray click from firing, not a choice
            var card = Offer[index];
            int rarity = index < OfferRarity.Count ? OfferRarity[index] : UpgradeCards.Common;
            LastPickedRarity = rarity;
            LastPicked = card; LastPickedIndex = index; LastPickedCount = Offer.Count; LastPickedAt = Time.unscaledTime;
            var at = Chooser ? Chooser.transform.position : Vector3.zero;
            Sfx.Play(Sfx.Kind.CardPick, at, 0.9f);
            Sfx.Play(Sfx.Kind.CardFly, at, 0.7f);
            UpgradeCards.Apply(Chooser, card, Offer, rarity);
            if (Net.Online) NetSession.Instance.CardPicked(Chooser, card.id, rarity);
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
        void SetSlow(bool slow) => SetScale(slow ? slowTimeScale : NormalScale);

        /// <summary>The sea's speed when nothing slows it: 1, or the speed picked in the Playground panel.</summary>
        public static float NormalScale => DebugPanel.Playground ? DebugPanel.Speed : 1f;

        /// <summary>The sea's speed with no cards about: normal, or slowed under the ammunition wheel.</summary>
        float SailingScale => Mathf.Lerp(NormalScale, NormalScale * wheelTimeScale, wheelBlend);
        float wheelBlend;

        float appliedScale = 1f;

        void SetScale(float scale)
        {
            slowed = scale < 0.999f;
            // Steps too small to see are skipped, but never the last one back to normal: the sea would stay a touch slow.
            if (scale == appliedScale || (Mathf.Abs(scale - appliedScale) < 0.005f && scale != NormalScale)) return;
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
