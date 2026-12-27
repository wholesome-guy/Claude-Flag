using System.Collections.Generic;
using UnityEngine;

namespace Naval
{
    /// <summary>
    /// Floating damage numbers with game juice: they punch in big, settle with a wobble, arc up and away
    /// with a tilt, and shrink as they fade. Damage you deal is gold, turning orange and red as it grows;
    /// damage you take is red and shakes. Hits on the same target in quick succession (a broadside) add up
    /// into one number that punches again with every hit. A crit is gold with a CRIT tag, and the blow
    /// that sinks a ship adds SUNK!
    /// </summary>
    public class DamageNumbers : MonoBehaviour
    {
        // No script here uses GUILayout: skip IMGUI's extra Layout pass every frame.
        void Awake() => useGUILayout = false;

        public Health player;
        [Tooltip("Hits on one target within this many seconds merge into one number.")]
        public float mergeWindow = 0.6f;
        public float lifetime = 1.25f;

        class Pop
        {
            public Health target;
            public Vector3 point;
            public float amount, shown, born, lastHit, tilt;
            public bool mine; // dealt by the player (else: taken by the player)
            public bool crit, sunk;
            public Vector2 drift;
            public int hits;
            // The label as last built, and the shown value it was built for (rebuilt only when it changes).
            public string text;
            public int textValue = int.MinValue;
            public bool textBang;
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
            bool crit = mine && Health.HitWasCrit;

            float now = Time.time;
            foreach (var p in pops)
            {
                if (p.target == victim && p.mine == mine && now - p.lastHit < mergeWindow)
                {
                    p.amount += amount;
                    p.lastHit = now;
                    p.hits++;
                    p.crit |= crit;
                    p.sunk |= victim.IsDead || victim.Current <= 0f;
                    p.born = Mathf.Max(p.born, now - 0.15f); // keep it on screen while hits keep coming
                    return;
                }
            }
            Vector3 at = taken ? victim.transform.position + Vector3.up * 8f : point + Vector3.up * 2f;
            float side = Random.value < 0.5f ? -1f : 1f;
            pops.Add(new Pop
            {
                target = victim, point = at, amount = amount, born = now, lastHit = now, mine = mine,
                drift = new Vector2(side * Random.Range(20f, 55f), 0f),
                tilt = side * Random.Range(4f, 11f),
                crit = crit, sunk = victim.IsDead || victim.Current <= 0f, hits = 1,   // the event comes just before it's marked dead
            });
        }

        /// <summary>Colour by how hard the hit was: gold, then orange, then hot red. Crits are white-gold.</summary>
        static Color Tier(Pop p)
        {
            if (!p.mine) return new Color(0.86f, 0.36f, 0.3f);
            if (p.crit) return new Color(0.96f, 0.88f, 0.62f);
            if (p.amount >= 150f) return new Color(0.9f, 0.5f, 0.34f);
            if (p.amount >= 60f) return new Color(0.92f, 0.68f, 0.44f);
            return new Color(0.93f, 0.86f, 0.7f);
        }

        /// <summary>Scale over time: punches in past full size, then settles with a springy wobble.</summary>
        static float Punch(float t)
        {
            if (t < 0.07f) return Mathf.Lerp(0.2f, 1.5f, t / 0.07f);
            float s = t - 0.07f;
            return 1f + 0.5f * Mathf.Exp(-s * 11f) * Mathf.Cos(s * 34f);
        }

        void OnGUI()
        {
            if (cam == null) cam = Camera.main;
            if (cam == null || pops.Count == 0) return;
            // Only draws (no input): the mouse and key events have nothing to do here, so only Repaint runs it.
            // That also keeps the count-up below to once a frame.
            if (Event.current.type != EventType.Repaint) return;
            UIKit.Begin();
            float now = Time.time;
            for (int i = pops.Count - 1; i >= 0; i--)
            {
                var p = pops[i];
                float life = lifetime + (p.amount >= 150f || p.crit || p.sunk ? 0.45f : 0f);
                float age = now - p.born;
                if (age > life) { pops.RemoveAt(i); continue; }
                // Follow the ship that was hit, so numbers don't slide off a moving target.
                Vector3 world = p.point;
                if (p.target != null && !p.mine) world = p.target.transform.position + Vector3.up * 8f;
                var sp = UIKit.WorldToUI(cam, world);
                if (sp.z <= 0f) continue;

                float t = age / life;
                // An arc: thrown up and out, slowing as it rises.
                float up = 95f * age - 45f * age * age;
                Vector2 c = new Vector2(sp.x + p.drift.x * age, sp.y - 16f - up);

                float sinceHit = now - p.lastHit;
                float baseSize = Mathf.Clamp(20f + Mathf.Sqrt(p.amount) * 2.6f, 22f, 62f);
                if (p.crit) baseSize *= 1.25f;
                float scale = Punch(sinceHit) * (t > 0.75f ? Mathf.Lerp(1f, 0.6f, (t - 0.75f) / 0.25f) : 1f);
                float a = t < 0.75f ? 1f : 1f - (t - 0.75f) / 0.25f;

                // Shake for a moment after each hit: harder for bigger hits, and always when it's you.
                float shake = Mathf.Clamp01(1f - sinceHit * 5f) * (p.mine ? Mathf.Clamp(p.amount / 40f, 1f, 5f) : 5f);
                c += new Vector2(Mathf.Sin(now * 91f) * shake, Mathf.Cos(now * 77f) * shake);
                float angle = p.tilt * Mathf.Clamp01(age * 4f) + Mathf.Sin(sinceHit * 30f) * 6f * Mathf.Clamp01(1f - sinceHit * 4f);

                // Shown ten times larger (see Num), counting up quickly to the total as a volley lands.
                // Once per frame: OnGUI runs for every event (layout, repaint, mouse), which used to speed it up.
                p.shown = Mathf.MoveTowards(p.shown, p.amount, Mathf.Max(p.amount, 1f) * Time.deltaTime * 7f);
                int value = Num.Of(p.shown);
                bool bang = p.mine && p.amount >= 150f;
                if (p.text == null || value != p.textValue || bang != p.textBang)
                {
                    p.textValue = value; p.textBang = bang;
                    p.text = p.mine ? Num.Show(p.shown) : "-" + Num.Show(p.shown);
                    if (bang) p.text += "!";
                }
                string text = p.text;
                Color col = Tier(p);
                UIKit.Juicy(c, text, baseSize * scale, col, a, angle);

                float tagSize = Mathf.Max(14f, baseSize * 0.42f) * Mathf.Min(scale, 1.2f);
                if (p.crit)
                    UIKit.Juicy(c + new Vector2(0f, -baseSize * 0.85f), "CRIT", tagSize, new Color(0.96f, 0.88f, 0.62f), a, angle * 0.5f);
                if (p.sunk)
                    UIKit.Juicy(c + new Vector2(0f, baseSize * 0.8f), "SUNK", tagSize * 1.15f, new Color(0.72f, 0.82f, 0.86f), a, -angle * 0.5f);
            }
        }
    }
}
