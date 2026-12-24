using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Naval
{
    /// <summary>
    /// Sailing well earns XP:
    /// - Gusts of wind fill the sails every few seconds (they swell and streaks of wind blow past).
    ///   Press Space as a gust peaks to trim the sails for a speed boost; trim on a slack sail and it luffs.
    /// - Pass a rock very close at speed without touching it for a "close shave".
    /// </summary>
    [RequireComponent(typeof(Captain))]
    public class SailingSkill : MonoBehaviour
    {
        [Header("Wind gusts (Space)")]
        [Tooltip("Seconds a gust takes to build.")]
        public float gustRise = 1.3f;
        [Tooltip("Seconds the gust holds at full strength: the perfect window.")]
        public float gustPeak = 0.6f;
        public float gustFall = 1.0f;
        public Vector2 gustGap = new(1.5f, 3.5f);
        [Tooltip("Seconds after a trim before the next gust can come.")]
        public float cooldown = 2.5f;
        public float perfectBoost = 1.3f, perfectDuration = 5f, perfectXP = 15f;
        public float goodBoost = 1.12f, goodDuration = 3f, goodXP = 5f;
        public float missSlow = 0.85f, missDuration = 1.5f;

        [Header("Close shaves")]
        [Tooltip("Gap (m) between hull and rock that counts as a close shave.")]
        public float closeGap = 7f;
        public float minSpeed = 5f;
        public float maxShaveXP = 30f, minShaveXP = 8f;

        /// <summary>0..1: how full the current gust has the sails.</summary>
        public float Gust { get; private set; }
        /// <summary>The gust is at its peak: trim now for a perfect.</summary>
        public bool GustPeak { get; private set; }
        bool wasPeak;
        public bool CanTrim => ship.sailLevel > 0 && ship.controlsEnabled && !captain.IsSunk;
        public float BoostRemaining => Mathf.Max(0f, boostEnd - Time.time);
        public string LastTrimResult { get; private set; }
        public float LastTrimTime { get; private set; } = -99f;
        /// <summary>Good or perfect trims so far, for the first-time hint.</summary>
        public int GoodTrims { get; private set; }

        Captain captain;
        ShipController ship;
        Collider hull;
        float boostEnd, boostValue = 1f, gustStart = -99f, nextGustAt, luffEnd;
        bool gustUsed;
        ParticleSystem streaks, deckStreaks;
        bool streaksGolden;
        static readonly Color Gold = new(1f, 0.76f, 0.22f);

        float PeakTime => gustPeak * (captain ? captain.loadout.trimWindow : 1f);
        float GustLength => gustRise + PeakTime + gustFall;

        class Pass { public float minGap = float.MaxValue; public float speed; public bool touched; }
        readonly Dictionary<Rock, Pass> passes = new();
        readonly List<Rock> done = new();

        void Start()
        {
            captain = GetComponent<Captain>();
            ship = GetComponent<ShipController>();
            nextGustAt = Time.time + 2f;
            streaks = FX.CreateWindStreaks(transform);
            // A second, lower stream past the helm, so the captain can read the wind without looking up.
            deckStreaks = FX.CreateWindStreaks(transform, 0.32f); // bolder ribbons: it's the cue
            deckStreaks.name = "Helm Wind";
            PlaceStreaks();
            if (captain.Builder) captain.Builder.Rebuilt += PlaceStreaks;
        }

        /// <summary>Fit the wind streaks around the sails.</summary>
        void PlaceStreaks()
        {
            var b = captain.Builder;
            if (streaks == null || b == null || b.Sails.Count == 0) return;
            float lo = float.MaxValue, hi = float.MinValue;
            foreach (var sail in b.Sails)
            {
                float y = transform.InverseTransformPoint(sail.position).y;
                lo = Mathf.Min(lo, y); hi = Mathf.Max(hi, y);
            }
            streaks.transform.localPosition = new Vector3(0f, (lo + hi) * 0.5f - 2f, -b.length * 0.3f);
            var shape = streaks.shape;
            shape.scale = new Vector3(b.beam * 2.2f, Mathf.Max(6f, hi - lo + 6f), b.length * 0.6f);

            if (deckStreaks && b.Captain)
            {
                // Around and just ahead of the captain, at head height, where the chase camera looks.
                Vector3 helm = transform.InverseTransformPoint(b.Captain.position);
                deckStreaks.transform.localPosition = helm + new Vector3(0f, 2.2f, 3f);
                var ds = deckStreaks.shape;
                ds.scale = new Vector3(b.beam * 1.3f, 3f, 8f);
            }
        }

        /// <summary>Gold while the gust peaks (trim now!), white otherwise. Colour over lifetime
        /// tints particles already in flight, so the change is instant.</summary>
        void TintStreaks(bool golden)
        {
            if (golden == streaksGolden) return;
            streaksGolden = golden;
            Color c = golden ? Gold : Color.white;
            foreach (var ps in new[] { streaks, deckStreaks })
            {
                if (!ps) continue;
                var col = ps.colorOverLifetime;
                col.color = FX.WindGradient(c);
                // The ribbons already in the air change colour too.
                var tr = ps.trails;
                tr.colorOverTrail = FX.TrailGradient(c);
            }
        }

        void Update()
        {
            UpdateGust();

            var kb = Keyboard.current;
            if (kb != null && kb.spaceKey.wasPressedThisFrame && CanTrim && !GameUI.Blocking)
                Trim();

            captain.BoostMultiplier = Time.time < boostEnd ? boostValue : 1f;

            // Drive the sails: a gust (or a boost) fills them, a bad trim sets them flapping.
            float boosting = Time.time < boostEnd && boostValue > 1f ? 0.45f : 0f;
            ship.windFill = Mathf.Max(Gust, boosting);
            ship.sailLuff = Time.time < luffEnd ? 1f : 0f;
            if (streaks)
            {
                var em = streaks.emission;
                em.rateOverTime = CanTrim ? (Gust * 70f + boosting * 30f + WeatherDirector.Wind * 18f) * ship.SailAmount : 0f;
            }
            if (deckStreaks)
            {
                // Only gusts blow past the helm, so a stream there always means "a gust is coming".
                var em = deckStreaks.emission;
                em.rateOverTime = CanTrim && !gustUsed ? Gust * (GustPeak ? 110f : 40f) : 0f;
            }
            TintStreaks(GustPeak && CanTrim);
            // A soft whoosh as the golden window opens, so you can trim by ear too.
            bool peakNow = GustPeak && CanTrim;
            if (peakNow && !wasPeak && captain && captain.IsLocal) Sfx.Play(Sfx.Kind.Gust, transform.position, 0.7f);
            wasPeak = peakNow;
            TrackRocks();
        }

        void UpdateGust()
        {
            float now = Time.time;
            if (now - gustStart > GustLength)
            {
                // Between gusts: wait, then start the next one if the sails are up.
                Gust = 0f;
                GustPeak = false;
                if (now >= nextGustAt && CanTrim)
                {
                    gustStart = now;
                    gustUsed = false;
                    // Windy weather brings gusts more often.
                    nextGustAt = now + GustLength + Random.Range(gustGap.x, gustGap.y) / (1f + 0.7f * WeatherDirector.Wind);
                }
                return;
            }
            float t = now - gustStart;
            float peak = PeakTime;
            if (t < gustRise) Gust = Mathf.SmoothStep(0f, 1f, t / gustRise);
            else if (t < gustRise + peak) Gust = 1f;
            else Gust = Mathf.SmoothStep(1f, 0f, (t - gustRise - peak) / gustFall);
            // A little grace either side of the peak.
            GustPeak = !gustUsed && t >= gustRise - 0.1f && t <= gustRise + peak + 0.1f;
            if (gustUsed) Gust *= 0.6f;
        }

        /// <summary>Trim as if Space was pressed (used by the playtest bot).</summary>
        public void BotTrim() { if (CanTrim && !GameUI.Blocking && Time.time >= LastTrimTime + cooldown) Trim(); }

        void Trim()
        {
            float boostMul = captain.loadout.boostMul;
            bool inGust = !gustUsed && Time.time - gustStart <= GustLength;
            if (inGust && GustPeak)
            {
                Boost(1f + (perfectBoost - 1f) * boostMul, perfectDuration);
                captain.AddXP(perfectXP, "Perfect trim!", true);
                LastTrimResult = "PERFECT";
                GoodTrims++;
            }
            else if (inGust && Gust > 0.45f)
            {
                Boost(1f + (goodBoost - 1f) * boostMul, goodDuration);
                captain.AddXP(goodXP, "Good trim", true);
                LastTrimResult = "GOOD";
                GoodTrims++;
            }
            else
            {
                Boost(missSlow, missDuration);
                luffEnd = Time.time + missDuration;
                LastTrimResult = "LUFFED";
            }
            LastTrimTime = Time.time;
            gustUsed = true;
            // The next gust comes a little after this one would have ended.
            nextGustAt = Mathf.Max(nextGustAt, Time.time + cooldown);
        }

        void Boost(float value, float duration)
        {
            boostValue = value;
            boostEnd = Time.time + duration;
        }

        // ---------- close shaves ----------

        public void HitRock(Rock r)
        {
            if (!passes.TryGetValue(r, out var p)) passes[r] = p = new Pass();
            p.touched = true;
        }

        void TrackRocks()
        {
            if (hull == null) hull = GetComponent<BoxCollider>();
            if (hull == null || captain.IsSunk) return;
            Vector3 pos = transform.position;
            float speed = Mathf.Abs(ship.ForwardSpeed);

            foreach (var r in Rock.Rocks)
            {
                Vector3 c = r.Center;
                if ((c - pos).sqrMagnitude > 70f * 70f) continue;
                Vector3 onHull = hull.ClosestPoint(new Vector3(c.x, pos.y + 1f, c.z));
                float gap = Vector3.Distance(new Vector3(onHull.x, 0f, onHull.z), new Vector3(c.x, 0f, c.z)) - r.radius;
                if (gap > closeGap * 3f && !passes.ContainsKey(r)) continue;
                if (!passes.TryGetValue(r, out var p)) passes[r] = p = new Pass();
                if (gap < p.minGap) { p.minGap = gap; p.speed = speed; }
            }

            // A pass is over once we're well clear again.
            done.Clear();
            foreach (var kv in passes)
            {
                var r = kv.Key;
                if (r == null) { done.Add(r); continue; }
                Vector3 d = r.Center - pos;
                d.y = 0f;
                if (d.magnitude - r.radius < closeGap * 3.5f + captain.Builder.length * 0.5f) continue;
                var p = kv.Value;
                if (!p.touched && p.minGap < closeGap && p.speed >= minSpeed)
                {
                    float xp = Mathf.Lerp(maxShaveXP, minShaveXP, Mathf.Clamp01(p.minGap / closeGap));
                    captain.AddXP(xp, p.minGap < closeGap * 0.35f ? "Razor-close shave!" : "Close shave!", true);
                }
                done.Add(r);
            }
            foreach (var r in done) passes.Remove(r);
        }
    }
}
