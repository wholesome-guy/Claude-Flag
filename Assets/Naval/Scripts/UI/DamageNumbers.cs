using System.Collections.Generic;
using UnityEngine;

namespace Naval
{
    /// <summary>
    /// Floating damage numbers: gold for damage you deal, red for damage you take.
    /// Hits on the same target in quick succession (a broadside) add up into one number that pops.
    /// </summary>
    public class DamageNumbers : MonoBehaviour
    {
        public Health player;
        [Tooltip("Hits on one target within this many seconds merge into one number.")]
        public float mergeWindow = 0.35f;
        public float lifetime = 1.2f;

        class Pop
        {
            public Health target;
            public Vector3 point;
            public float amount, born, lastHit;
            public bool mine; // dealt by the player (else: taken by the player)
            public Vector2 drift;
        }

        readonly List<Pop> pops = new();
        Camera cam;

        void OnEnable() => Health.AnyDamaged += OnDamaged;
        void OnDisable() => Health.AnyDamaged -= OnDamaged;

        void Start() => cam = Camera.main;

        void OnDamaged(Health victim, float amount, Vector3 point, Health source)
        {
            if (player == null || amount <= 0f) return;
            bool mine = source == player && victim != player;
            bool taken = victim == player;
            if (!mine && !taken) return;

            float now = Time.time;
            foreach (var p in pops)
            {
                if (p.target == victim && p.mine == mine && now - p.lastHit < mergeWindow)
                {
                    p.amount += amount;
                    p.lastHit = now;
                    p.born = Mathf.Max(p.born, now - 0.15f); // keep it on screen while hits keep coming
                    return;
                }
            }
            Vector3 at = taken ? victim.transform.position + Vector3.up * 8f : point + Vector3.up * 2f;
            pops.Add(new Pop
            {
                target = victim, point = at, amount = amount, born = now, lastHit = now, mine = mine,
                drift = new Vector2(Random.Range(-18f, 18f), 0f),
            });
        }

        void OnGUI()
        {
            if (cam == null) cam = Camera.main;
            if (cam == null || pops.Count == 0) return;
            UIKit.Begin();
            float now = Time.time;
            for (int i = pops.Count - 1; i >= 0; i--)
            {
                var p = pops[i];
                float age = now - p.born;
                if (age > lifetime) { pops.RemoveAt(i); continue; }
                // Follow the ship that was hit, so numbers don't slide off a moving target.
                Vector3 world = p.point;
                if (p.target != null && !p.mine) world = p.target.transform.position + Vector3.up * 8f;
                var sp = UIKit.WorldToUI(cam, world);
                if (sp.z <= 0f) continue;

                float t = age / lifetime;
                float rise = 40f * t + 10f;
                // Pop: big for a moment after each hit, then settle.
                float sinceHit = now - p.lastHit;
                float pop = 1f + 0.5f * Mathf.Clamp01(1f - sinceHit * 6f);
                int size = Mathf.RoundToInt(Mathf.Clamp(14f + Mathf.Sqrt(p.amount) * 1.6f, 15f, 34f) * pop);
                float a = t < 0.7f ? 1f : 1f - (t - 0.7f) / 0.3f;
                Color c = p.mine ? (p.amount >= 60f ? new Color(1f, 0.55f, 0.2f) : UIKit.Gold) : UIKit.Red;
                string text = p.mine ? Mathf.RoundToInt(p.amount).ToString() : "-" + Mathf.RoundToInt(p.amount);
                var r = new Rect(sp.x - 100 + p.drift.x * t, sp.y - rise - size, 200, size + 8);
                UIKit.Text(r, text, size, UIKit.WithAlpha(c, a), true, TextAnchor.MiddleCenter);
            }
        }
    }
}
