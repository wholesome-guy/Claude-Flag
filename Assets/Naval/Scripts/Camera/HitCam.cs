using System.Collections.Generic;
using UnityEngine;

namespace Naval
{
    /// <summary>
    /// Cinematic hits:
    /// <list type="bullet">
    /// <item>A new record hit (a merged damage number past <see cref="BalanceConfig.recordHitFirst"/>, then every
    /// <see cref="BalanceConfig.recordHitStep"/> more).</item>
    /// <item>The killing blow on the last ship of a target.</item>
    /// </list>
    /// Both play the same shot, with no cuts: the sea eases into slow motion over two seconds (like the upgrade
    /// moment), the camera glides from the player's view out to the ship that was hit and orbits it for a beat,
    /// glides back to the player's view, and the sea eases back to full speed.
    /// The host spots both (it applies all damage) for every captain; the record is the crew's. Online the host's
    /// time scale is everyone's, so the host slows the game and tells every client to play the same shot, with the
    /// captain's name under it. The host's Cinematic hits setting decides whether the crew's game slows at all;
    /// each player's own setting decides whether their camera swings and the banner shows.
    /// Times are real seconds (the shot runs on unscaled time).
    /// </summary>
    public class HitCam : MonoBehaviour
    {
        // No script here uses GUILayout: skip IMGUI's extra Layout pass every frame.
        void Awake() => useGUILayout = true;

        const float MergeWindow = 0.6f;

        // The shot's timeline, in real seconds from the hit.
        const float SlowIn = 2f;          // the sea eases into slow motion; the camera stays with the player
        const float TravelOut = 1.2f;     // the camera glides out to the ship that was hit
        const float HoldTime = 1.4f;      // a slow orbit of it
        const float TravelBack = 1.2f;    // the camera glides back to the player's view
        const float SlowOut = 1f;         // the sea eases back to full speed, starting halfway through the trip back
        const float OutAt = SlowIn, HoldAt = OutAt + TravelOut, BackAt = HoldAt + HoldTime, HomeAt = BackAt + TravelBack;
        const float RecoverAt = BackAt + TravelBack * 0.5f;
        const float EndAt = RecoverAt + SlowOut > HomeAt ? RecoverAt + SlowOut : HomeAt;
        const float AbortTime = 0.7f;     // a menu cut in: glide back this fast
        const float Cooldown = 2.5f;      // no shot straight after another
        const float PendingFor = 4f;      // a final blow that landed during a shot waits this long for its turn
        const float SlowScale = 0.2f;

        static HitCam instance;
        static float nextRecord = -1f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { instance = null; nextRecord = -1f; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (instance != null) return;
            var go = new GameObject("Hit Cam");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<HitCam>();
        }

        /// <summary>A new run: records start again from the first threshold, and any shot under way is dropped.</summary>
        public static void ResetRun()
        {
            nextRecord = -1f;
            if (instance == null) return;
            if (Active && instance.ownsTime) UpgradeDirector.ApplyTimeScale(UpgradeDirector.NormalScale);
            instance.shotStart = -1f;
            instance.focus = null;
            instance.restoreTime = false;
            instance.pendingTarget = null;
            instance.lastEnd = -100f;
        }

        // The shot under way.
        Transform focus;
        Vector3 focusPoint;
        float shotStart = -1f, yaw0, distance;
        string banner, bannerWho;
        float bannerAmount;
        bool restoreTime;
        float lastEnd = -100f;

        // A menu cut the shot short: glide back from where the camera was, and hand time back.
        bool aborting;
        float abortAt, abortWeight, abortScale;

        // A final blow that landed while another shot had the camera.
        Health pendingTarget;
        Captain pendingBy;
        float pendingAt;

        // The machine that owns time (solo, or the host) slows it; a client follows the host's time scale.
        bool ownsTime;

        public const byte KindRecord = 0, KindLastHit = 1;

        // Merging hits on one target into one number, like the damage numbers do; one per captain.
        class Merge { public Health target; public float amount, last; }
        readonly Dictionary<Health, Merge> merges = new();

        void OnEnable() => Health.AnyDamaged += OnDamaged;
        void OnDisable() => Health.AnyDamaged -= OnDamaged;

        static bool LocalAllowed => GameSettings.CinematicHits && !Tutorial.Active;

        /// <summary>A shot has the camera (and, on the machine that owns time, the time scale).</summary>
        public static bool Active => instance != null && instance.shotStart >= 0f;

        float T => Time.unscaledTime - shotStart;

        void OnDamaged(Health victim, float amount, Vector3 point, Health source)
        {
            // Only the machine that applies damage judges it: solo, or the host for the whole crew.
            if (!Net.IsAuthority || source == null || victim == null || victim == source || amount <= 0f) return;
            var by = source.GetComponent<Captain>();
            if (by == null || victim.GetComponent<Captain>() != null) return;
            float now = Time.time;
            if (!merges.TryGetValue(source, out var m)) merges[source] = m = new Merge();
            if (victim == m.target && now - m.last < MergeWindow) m.amount += amount;
            else { m.target = victim; m.amount = amount; }
            m.last = now;
            if (!LocalAllowed) return;

            bool dead = victim.IsDead || victim.Current <= 0f;
            var run = RunDirector.Instance;
            var cfg = BalanceConfig.I;
            if (nextRecord < 0f) nextRecord = cfg.recordHitFirst;
            // Thresholds are in the numbers you see on screen (ten times the game's own, see Num).
            float shown = Num.Of(m.amount);
            if (shown >= nextRecord)
            {
                if (!HostCanStart()) return;   // the record waits for a hit that can be shown
                float step = Mathf.Max(1f, cfg.recordHitStep);
                nextRecord = Mathf.Max(cfg.recordHitFirst, (Mathf.Floor(shown / step) + 1f) * step);
                Trigger(KindRecord, victim, m.amount, by);
            }
            else if (dead && run != null && run.IsLastTargetShip(victim))
            {
                if (HostCanStart()) Trigger(KindLastHit, victim, 0f, by);
                else if (Active || AmmoWheel.IsOpen || Time.unscaledTime - lastEnd < Cooldown)
                {
                    // Another shot has the camera (or the ammunition wheel is up): play this one when it's done, if the wreck is still there.
                    pendingTarget = victim; pendingBy = by; pendingAt = Time.unscaledTime;
                }
            }
        }

        /// <summary>Solo or host: nothing else has the moment (menus, cards, a slow-down already on, a shot just played).</summary>
        static bool HostCanStart()
        {
            if (instance == null || Active || GameUI.Blocking || PauseMenu.Open || DramaticEntry.Active) return false;
            if (Time.unscaledTime - instance.lastEnd < Cooldown) return false;
            var up = UpgradeDirector.Instance;
            if (up != null && (up.CrewChoosing || up.Warning)) return false;
            return Time.timeScale >= 0.99f;
        }

        static string NameOf(Captain c) => c == null || string.IsNullOrEmpty(c.displayName) ? "Captain" : c.displayName;

        void Trigger(byte kind, Health target, float amount, Captain by)
        {
            pendingTarget = null;
            string who = Net.Online ? NameOf(by) : null;
            Begin(kind, target, amount, who, true);
            if (Net.Online) NetSession.HostHitCam(target, kind, amount, who ?? "");
        }

        /// <summary>Client: the host started a cinematic hit; play the same shot (time follows the host).</summary>
        public static void OnNet(byte kind, Health target, float amount, string who)
        {
            if (instance == null || target == null || Active || !LocalAllowed) return;
            if (GameUI.Blocking || PauseMenu.Open || DramaticEntry.Active) return;
            instance.Begin(kind, target, amount, string.IsNullOrEmpty(who) ? null : who, false);
        }

        void Begin(byte kind, Health target, float amount, string who, bool owner)
        {
            bool record = kind == KindRecord;
            string label = record ? "NEW RECORD HIT" : (who != null ? "FINAL BLOW" : null);
            focus = target.transform;
            focusPoint = focus.position;
            shotStart = Time.unscaledTime;
            aborting = false;
            banner = label;
            bannerAmount = amount;
            bannerWho = who;
            ownsTime = owner;
            AimFromCamera();
            var b = target.GetComponent<ShipBuilder>();
            distance = Mathf.Clamp((b ? b.length * target.transform.lossyScale.z : 30f) * 1.4f, 32f, 90f);
            if (ownsTime) restoreTime = true;   // time eases down from here (Update)
            var at = focusPoint;
            Sfx.Play(Sfx.Kind.DeepImpact, at, label != null ? 0.6f : 0.8f);
            if (record) Sfx.Play(Sfx.Kind.Fanfare, at, 0.5f);
            ShipCamera.Shake(at, 0.35f);
        }

        /// <summary>Start the orbit from the side the player's camera already looks from, so the glide reads as one move.</summary>
        void AimFromCamera()
        {
            var cam = Camera.main;
            Vector3 fromCam = cam ? cam.transform.position - focusPoint : (focus ? -focus.forward : Vector3.back);
            yaw0 = Mathf.Atan2(fromCam.x, fromCam.z) * Mathf.Rad2Deg + 35f;
        }

        void Update()
        {
            if (shotStart < 0f)
            {
                // A shot that was cut short by a menu leaves time slowed: put it back once the menu is gone.
                if (restoreTime && !GameUI.Blocking && !PauseMenu.Open && Time.timeScale > 0f)
                {
                    var up = UpgradeDirector.Instance;
                    if (up == null || (!up.Choosing && !up.Warning)) UpgradeDirector.ApplyTimeScale(UpgradeDirector.NormalScale);
                    restoreTime = false;
                }
                // A final blow that waited for the last shot to finish.
                if (!ReferenceEquals(pendingTarget, null))
                {
                    if (pendingTarget == null || Time.unscaledTime - pendingAt > PendingFor || !LocalAllowed) pendingTarget = null;
                    else if (HostCanStart()) Trigger(KindLastHit, pendingTarget, 0f, pendingBy);
                }
                return;
            }

            // Solo, frozen (the Esc menu): the shot holds where it is and carries on when the game does.
            if (!Net.Online && Time.timeScale <= 0f)
            {
                shotStart += Time.unscaledDeltaTime;
                if (aborting) abortAt += Time.unscaledDeltaTime;
                return;
            }

            float t = T;
            // Any menu but the (online, unfrozen) Esc menu cuts the shot short; glide back rather than cut.
            bool menu = GameUI.Blocking && !(PauseMenu.Open && GameUI.OpenMenus <= 1);
            if (menu && !aborting) Abort(t);

            if (focus != null) focusPoint = Vector3.Lerp(focusPoint, focus.position, 1f - Mathf.Exp(-6f * Time.unscaledDeltaTime));
            if (!aborting && t < OutAt) AimFromCamera();   // keep the orbit's start on the player's side until we leave

            bool done = aborting ? t - abortAt >= AbortTime : t >= EndAt;
            if (ownsTime) SetTime(t, menu);
            if (done) End();
        }

        void Abort(float t)
        {
            abortWeight = Weight(t);
            abortScale = Time.timeScale;
            abortAt = t;
            aborting = true;
        }

        /// <summary>Solo or host: ease into slow motion, hold it, ease back out.</summary>
        void SetTime(float t, bool menu)
        {
            var up = UpgradeDirector.Instance;
            // The upgrade moment is waiting in the wings: leave the sea slow for it rather than speed up and drop again.
            bool upgradeWantsSlow = up != null && (up.CrewChoosing || up.Warning);
            float scale;
            if (aborting)
            {
                if (menu) return;   // the menu (cards, results) sets its own time; Update puts it back after if not
                scale = Mathf.Lerp(abortScale, upgradeWantsSlow ? Mathf.Min(abortScale, SlowScale) : 1f, Mathf.SmoothStep(0f, 1f, (t - abortAt) / AbortTime));
            }
            else if (t < SlowIn) scale = Mathf.Lerp(1f, SlowScale, Mathf.SmoothStep(0f, 1f, t / SlowIn));
            else if (t < RecoverAt || upgradeWantsSlow) scale = SlowScale;
            else scale = Mathf.Lerp(SlowScale, 1f, Mathf.SmoothStep(0f, 1f, (t - RecoverAt) / SlowOut));
            if (Mathf.Abs(Time.timeScale - scale) > 0.003f) UpgradeDirector.ApplyTimeScale(scale);
        }

        void End()
        {
            shotStart = -1f;
            focus = null;
            aborting = false;
            lastEnd = Time.unscaledTime;
            if (ownsTime && !GameUI.Blocking && !PauseMenu.Open)
            {
                var up = UpgradeDirector.Instance;
                if (up == null || (!up.CrewChoosing && !up.Warning)) UpgradeDirector.ApplyTimeScale(UpgradeDirector.NormalScale);
                restoreTime = false;
            }
        }

        static float Smoother(float x) { x = Mathf.Clamp01(x); return x * x * x * (x * (x * 6f - 15f) + 10f); }

        /// <summary>How far the camera is from the player's view (0) to the shot (1) at time t.</summary>
        float Weight(float t)
        {
            if (aborting) return abortWeight * (1f - Smoother((t - abortAt) / AbortTime));
            if (t < OutAt) return 0f;
            if (t < HoldAt) return Smoother((t - OutAt) / TravelOut);
            if (t < BackAt) return 1f;
            return 1f - Smoother((t - BackAt) / TravelBack);
        }

        /// <summary>
        /// The shot's camera while one runs (ShipCamera asks every frame, then blends from the player's own view by
        /// weight); false when there's none, or the camera is still with the player.
        /// </summary>
        public static bool Pose(out Vector3 pos, out Vector3 look, out float weight)
        {
            pos = look = default; weight = 0f;
            if (!Active || !LocalAllowed) return false;
            var h = instance;
            float t = h.T;
            weight = h.Weight(t);
            if (weight <= 0f) return false;
            float k = Mathf.InverseLerp(OutAt, HomeAt, t);
            // A slow orbit, pushing in a little, looking a touch down on the ship.
            float yaw = h.yaw0 + 40f * Mathf.SmoothStep(0f, 1f, k);
            float dist = h.distance * Mathf.Lerp(1.1f, 0.85f, k);
            look = h.focusPoint + Vector3.up * 5f;
            Vector3 dir = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
            pos = look + dir * dist + Vector3.up * dist * 0.35f;
            float water = OceanWaves.HeightAt(pos) + 2f;
            if (pos.y < water) pos.y = water;
            return true;
        }

        void OnGUI()
        {
            // Draw order between scripts (a lower depth draws on top and sees clicks first). Unity only sorts by it
            // when the script takes the Layout pass, so every HUD script takes it and returns at once: no GUILayout here.
            GUI.depth = -5;   // the hit shot's banner: over the HUD, under the tutorial and menus
            if (Event.current.type == EventType.Layout) return;
            if (!Active || banner == null || aborting || GameUI.Blocking || !LocalAllowed) return;
            float t = T;
            // The banner shows while the camera is out at the ship.
            float showFrom = OutAt + TravelOut * 0.5f, showTo = BackAt + TravelBack * 0.3f;
            if (t < showFrom || t > showTo) return;
            var size = UIKit.Begin();
            float s = t - showFrom;
            float a = Mathf.Clamp01(s / 0.2f) * Mathf.Clamp01((showTo - t) / 0.4f);
            float punch = 1f + 0.35f * Mathf.Exp(-s * 9f) * Mathf.Cos(s * 30f);
            int big = Mathf.RoundToInt(44f * punch);
            var r = new Rect(0f, UIKit.Banner(UIKit.Lane.Cinematic, size.y * 0.16f, 104f), size.x, 60f);
            UIKit.Text(new Rect(r.x, r.y, r.width, 22), banner, 16, UIKit.WithAlpha(UIKit.Gold, a), true, TextAnchor.MiddleCenter);
            // A record shows the number big and who hit it; a final blow shows who landed it big.
            string main = bannerAmount > 0f ? Num.Show(bannerAmount)   /* rounded after the display scale, as the popup is */ : bannerWho;
            if (!string.IsNullOrEmpty(main))
                UIKit.Text(new Rect(r.x, r.y + 22, r.width, 56), main, bannerAmount > 0f ? big : Mathf.RoundToInt(34f * punch), UIKit.WithAlpha(new Color(1f, 0.85f, 0.4f), a), true, TextAnchor.MiddleCenter);
            if (bannerAmount > 0f && !string.IsNullOrEmpty(bannerWho))
                UIKit.Text(new Rect(r.x, r.y + 80, r.width, 22), bannerWho, 16, UIKit.WithAlpha(UIKit.Cream, a), true, TextAnchor.MiddleCenter);
        }
    }
}
