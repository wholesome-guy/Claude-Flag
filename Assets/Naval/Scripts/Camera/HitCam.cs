using System.Collections.Generic;
using UnityEngine;

namespace Naval
{
    /// <summary>
    /// Cinematic hits:
    /// <list type="bullet">
    /// <item>A new record hit (a merged damage number past <see cref="BalanceConfig.recordHitFirst"/>, then every
    /// <see cref="BalanceConfig.recordHitStep"/> more): the sea slows, the camera swings round the ship that was hit
    /// so you see the number big, and snaps back.</item>
    /// <item>The killing blow on the last ship of a target: a freeze frame, then a slow orbit of the wreck.</item>
    /// </list>
    /// The host spots both (it applies all damage) for every captain; the record is the crew's. Online the host's
    /// time scale is everyone's, so the host slows the game and tells every client to play the same shot, with the
    /// captain's name under it. The host's Cinematic hits setting decides whether the crew's game slows at all;
    /// each player's own setting decides whether their camera swings and the banner shows.
    /// Times are real seconds (the shot runs on unscaled time).
    /// </summary>
    public class HitCam : MonoBehaviour
    {
        // No script here uses GUILayout: skip IMGUI's extra Layout pass every frame.
        void Awake() => useGUILayout = false;

        const float MergeWindow = 0.6f;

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

        /// <summary>A new run: records start again from the first threshold.</summary>
        public static void ResetRun() => nextRecord = -1f;

        // The shot under way.
        Transform focus;
        Vector3 focusPoint;
        float shotStart = -1f, shotLength, freezeLength, slowScale, yaw0, distance;
        string banner, bannerWho;
        float bannerAmount;
        bool restoreTime;

        // The machine that owns time (solo, or the host) slows it; a client follows the host's time scale.
        bool ownsTime;

        public const byte KindRecord = 0, KindLastHit = 1;

        // Merging hits on one target into one number, like the damage numbers do; one per captain.
        class Merge { public Health target; public float amount, last; }
        readonly Dictionary<Health, Merge> merges = new();

        void OnEnable() => Health.AnyDamaged += OnDamaged;
        void OnDisable() => Health.AnyDamaged -= OnDamaged;

        static bool LocalAllowed => GameSettings.CinematicHits && !Tutorial.Active;

        public static bool Active => instance != null && instance.shotStart >= 0f;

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
            else if (dead && run != null && run.IsLastTargetShip(victim) && HostCanStart())
                Trigger(KindLastHit, victim, 0f, by);
        }

        /// <summary>Solo or host: nothing else has the moment (menus, cards, a slow-down already on).</summary>
        static bool HostCanStart()
        {
            if (instance == null || Active || GameUI.Blocking || PauseMenu.Open || DramaticEntry.Active) return false;
            var up = UpgradeDirector.Instance;
            if (up != null && (up.CrewChoosing || up.Warning)) return false;
            return Time.timeScale >= 0.99f;
        }

        static string NameOf(Captain c) => c == null || string.IsNullOrEmpty(c.displayName) ? "Captain" : c.displayName;

        void Trigger(byte kind, Health target, float amount, Captain by)
        {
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
            float length = record ? 1.5f : 1.6f, freeze = record ? 0f : 0.14f, slow = record ? 0.2f : 0.25f;
            string label = record ? "NEW RECORD HIT" : (who != null ? "FINAL BLOW" : null);
            var cam = Camera.main;
            focus = target.transform;
            focusPoint = focus.position;
            shotStart = Time.unscaledTime;
            shotLength = length;
            freezeLength = freeze;
            slowScale = slow;
            banner = label;
            bannerAmount = amount;
            bannerWho = who;
            ownsTime = owner;
            // Start from the side the camera already looks from, so the swing reads as one move.
            Vector3 fromCam = cam ? cam.transform.position - focusPoint : -target.transform.forward;
            yaw0 = Mathf.Atan2(fromCam.x, fromCam.z) * Mathf.Rad2Deg + 35f;
            var b = target.GetComponent<ShipBuilder>();
            distance = Mathf.Clamp((b ? b.length * target.transform.lossyScale.z : 30f) * 1.4f, 32f, 90f);
            if (ownsTime)
            {
                UpgradeDirector.ApplyTimeScale(freeze > 0f ? 0.02f : slow);
                restoreTime = true;
            }
            var at = focusPoint;
            Sfx.Play(Sfx.Kind.DeepImpact, at, label != null ? 0.6f : 0.8f);
            if (record) Sfx.Play(Sfx.Kind.Fanfare, at, 0.5f);
            ShipCamera.Shake(at, 0.35f);
        }

        void Update()
        {
            if (shotStart < 0f)
            {
                // A shot that was cut short (a menu opened) leaves time slowed: put it back once the menu is gone.
                if (restoreTime && !GameUI.Blocking && !PauseMenu.Open && Time.timeScale > 0f)
                {
                    var up = UpgradeDirector.Instance;
                    if (up == null || (!up.Choosing && !up.Warning)) UpgradeDirector.ApplyTimeScale(1f);
                    restoreTime = false;
                }
                return;
            }
            float t = Time.unscaledTime - shotStart;
            if (GameUI.Blocking || (PauseMenu.Open && ownsTime) || t >= shotLength)
            {
                End();
                return;
            }
            if (focus != null) focusPoint = Vector3.Lerp(focusPoint, focus.position, 1f - Mathf.Exp(-6f * Time.unscaledDeltaTime));
            if (!ownsTime) return;
            // Freeze, then slow motion easing back to full speed over the last third.
            float scale = t < freezeLength ? 0.02f : Mathf.Lerp(slowScale, 1f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(shotLength * 0.65f, shotLength, t)));
            if (Mathf.Abs(Time.timeScale - scale) > 0.005f) UpgradeDirector.ApplyTimeScale(scale);
        }

        void End()
        {
            shotStart = -1f;
            focus = null;
            if (ownsTime && !GameUI.Blocking && !PauseMenu.Open)
            {
                UpgradeDirector.ApplyTimeScale(1f);
                restoreTime = false;
            }
        }

        /// <summary>The camera's pose while a shot runs (ShipCamera asks every frame); false when there's none.</summary>
        public static bool Pose(out Vector3 pos, out Quaternion rot)
        {
            pos = default; rot = Quaternion.identity;
            if (!Active) return false;
            var h = instance;
            float t = Time.unscaledTime - h.shotStart;
            float k = t / h.shotLength;
            // A slow orbit, pushing in a little, looking a touch down on the ship.
            float yaw = h.yaw0 + 40f * Mathf.SmoothStep(0f, 1f, k);
            float dist = h.distance * Mathf.Lerp(1.1f, 0.85f, k);
            Vector3 look = h.focusPoint + Vector3.up * 5f;
            Vector3 dir = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
            pos = look + dir * dist + Vector3.up * dist * 0.35f;
            float water = OceanWaves.HeightAt(pos) + 2f;
            if (pos.y < water) pos.y = water;
            rot = Quaternion.LookRotation(look - pos, Vector3.up);
            return true;
        }

        void OnGUI()
        {
            if (!Active || banner == null) return;
            var size = UIKit.Begin();
            float t = Time.unscaledTime - shotStart;
            float a = Mathf.Clamp01(t / 0.15f) * Mathf.Clamp01((shotLength - t) / 0.3f);
            float punch = 1f + 0.35f * Mathf.Exp(-t * 9f) * Mathf.Cos(t * 30f);
            int big = Mathf.RoundToInt(44f * punch);
            var r = new Rect(0f, size.y * 0.16f, size.x, 60f);
            UIKit.Text(new Rect(r.x, r.y, r.width, 22), banner, 16, UIKit.WithAlpha(UIKit.Gold, a), true, TextAnchor.MiddleCenter);
            // A record shows the number big and who hit it; a final blow shows who landed it big.
            string main = bannerAmount > 0f ? Num.Show(Mathf.Round(bannerAmount)) : bannerWho;
            if (!string.IsNullOrEmpty(main))
                UIKit.Text(new Rect(r.x, r.y + 22, r.width, 56), main, bannerAmount > 0f ? big : Mathf.RoundToInt(34f * punch), UIKit.WithAlpha(new Color(1f, 0.85f, 0.4f), a), true, TextAnchor.MiddleCenter);
            if (bannerAmount > 0f && !string.IsNullOrEmpty(bannerWho))
                UIKit.Text(new Rect(r.x, r.y + 80, r.width, 22), bannerWho, 16, UIKit.WithAlpha(UIKit.Cream, a), true, TextAnchor.MiddleCenter);
        }
    }
}
