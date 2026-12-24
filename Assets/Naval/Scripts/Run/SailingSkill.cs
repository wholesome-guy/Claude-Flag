using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Naval
{
    /// <summary>
    /// Sailing well earns XP:
    /// - Trim the sails (Space) while the needle is in the bright zone for a speed boost.
    /// - Pass a rock very close at speed without touching it for a "close shave".
    /// </summary>
    [RequireComponent(typeof(Captain))]
    public class SailingSkill : MonoBehaviour
    {
        [Header("Sail trim (Space)")]
        public float needleSpeed = 0.75f;
        public float perfectWidth = 0.12f;
        public float cooldown = 4f;
        public float perfectBoost = 1.3f, perfectDuration = 5f, perfectXP = 15f;
        public float goodBoost = 1.12f, goodDuration = 3f, goodXP = 5f;
        public float missSlow = 0.85f, missDuration = 1.5f;

        [Header("Close shaves")]
        [Tooltip("Gap (m) between hull and rock that counts as a close shave.")]
        public float closeGap = 7f;
        public float minSpeed = 5f;
        public float maxShaveXP = 30f, minShaveXP = 8f;

        /// <summary>0..1 position of the trim needle.</summary>
        public float Needle { get; private set; }
        public float ZoneCenter { get; private set; } = 0.5f;
        public float ZoneWidth => perfectWidth * (captain ? captain.loadout.trimWindow : 1f);
        public bool TrimReady => Time.time >= nextTrim && ship.sailLevel > 0 && ship.controlsEnabled;
        public float BoostRemaining => Mathf.Max(0f, boostEnd - Time.time);
        public string LastTrimResult { get; private set; }
        public float LastTrimTime { get; private set; } = -99f;

        Captain captain;
        ShipController ship;
        Collider hull;
        float nextTrim, boostEnd, boostValue = 1f, needleT;

        class Pass { public float minGap = float.MaxValue; public float speed; public bool touched; }
        readonly Dictionary<Rock, Pass> passes = new();
        readonly List<Rock> done = new();

        void Start()
        {
            captain = GetComponent<Captain>();
            ship = GetComponent<ShipController>();
            NewZone();
        }

        void NewZone() => ZoneCenter = Random.Range(0.2f, 0.8f);

        void Update()
        {
            needleT += Time.deltaTime * needleSpeed;
            Needle = Mathf.PingPong(needleT, 1f);

            var kb = Keyboard.current;
            if (kb != null && kb.spaceKey.wasPressedThisFrame && TrimReady && !GameUI.Blocking && !captain.IsSunk)
                Trim();

            captain.BoostMultiplier = Time.time < boostEnd ? boostValue : 1f;
            TrackRocks();
        }

        void Trim()
        {
            float off = Mathf.Abs(Needle - ZoneCenter);
            float half = ZoneWidth * 0.5f;
            float boostMul = captain.loadout.boostMul;
            if (off <= half)
            {
                Boost(1f + (perfectBoost - 1f) * boostMul, perfectDuration);
                captain.AddXP(perfectXP, "Perfect trim!", true);
                LastTrimResult = "PERFECT";
            }
            else if (off <= half * 2.2f)
            {
                Boost(1f + (goodBoost - 1f) * boostMul, goodDuration);
                captain.AddXP(goodXP, "Good trim", true);
                LastTrimResult = "GOOD";
            }
            else
            {
                Boost(missSlow, missDuration);
                LastTrimResult = "LUFFED";
            }
            LastTrimTime = Time.time;
            nextTrim = Time.time + cooldown;
            NewZone();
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
