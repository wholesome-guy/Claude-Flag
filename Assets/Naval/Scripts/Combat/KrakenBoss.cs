using System.Collections.Generic;
using UnityEngine;

namespace Naval
{
    /// <summary>
    /// The kraken boss. Like the Leviathan it is an enemy ship with its hull hidden (that's the head you
    /// can hit: only the head can be hurt), with a giant squid built in code on top. It drifts after the
    /// crew while its tentacles do the fighting: the host picks a pirate, the water boils beside their
    /// hull, and a tentacle rises, slams down across the deck and holds the ship for a few seconds.
    /// Badly hurt, it squirts a cloud of ink and sinks out of reach for a while. Every strike and ink cloud
    /// is sent to the crew, so everyone sees the same tentacles; each machine holds its own ship.
    /// </summary>
    public class KrakenBoss : MonoBehaviour, IBossEvents
    {
        const byte EvStrike = 1, EvInk = 2;
        const float StrikeEvery = 4.2f, StrikeReach = 170f, SlamDamage = 95f, HoldTime = 3f;
        const float TelegraphTime = 1.4f, RiseTime = 0.7f, SinkTime = 1.1f;
        const int TentacleSegments = 12;

        Health health;
        Rigidbody rb;
        ShipBuoyancy buoy;
        ShipBuilder builder;
        EnemyShipAI ai;
        Transform rig, head;
        bool hidden;
        float nextStrike, inkedUntil, lastInkAt = 1f;
        Material skin, belly, sucker;

        /// <summary>Idle arms around the head: roots fixed to the head, swaying in the water.</summary>
        class Arm { public List<Transform> segs = new(); public float phase, side; }
        readonly List<Arm> arms = new();

        /// <summary>A striking tentacle: rises out of the sea beside a ship, slams down and holds it.</summary>
        class Strike
        {
            public Transform root;
            public List<Transform> segs = new();
            public Health target;
            public Vector3 at;       // where it comes out of the water
            public Vector3 toward;   // flat direction from there to the ship
            public float born;
            public bool slammed;
        }
        readonly List<Strike> strikes = new();
        static float heldUntil;   // our own ship is held by a tentacle until then

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => heldUntil = 0f;

        void Start()
        {
            health = GetComponent<Health>();
            rb = GetComponent<Rigidbody>();
            buoy = GetComponent<ShipBuoyancy>();
            builder = GetComponent<ShipBuilder>();
            ai = GetComponent<EnemyShipAI>();
            nextStrike = Time.time + 3f;
            BuildKraken();
            Sfx.Play(Sfx.Kind.CreatureRoar, transform.position, 1f);
        }

        void OnDestroy()
        {
            if (rig) Destroy(rig.gameObject);
            foreach (var s in strikes) if (s.root) Destroy(s.root.gameObject);
        }

        // ---------- the model ----------

        void BuildKraken()
        {
            skin = ShipMaterials.Lit(new Color(0.48f, 0.12f, 0.14f), 0.45f);
            belly = ShipMaterials.Lit(new Color(0.86f, 0.55f, 0.5f), 0.3f);
            sucker = ShipMaterials.Lit(new Color(0.95f, 0.78f, 0.7f), 0.3f);
            var eyeWhite = ShipMaterials.Emissive(new Color(1f, 0.78f, 0.15f), 1.4f);
            var dark = ShipMaterials.Lit(new Color(0.03f, 0.02f, 0.02f), 0.7f);
            var spot = ShipMaterials.Lit(new Color(0.32f, 0.07f, 0.09f), 0.3f);

            rig = new GameObject("Kraken").transform;
            head = BossEvents.Empty(rig, "Head", Vector3.zero);
            // The mantle: one long tapering hood that rises out of the water and leans back, like a giant
            // squid's, with a pair of fins at the top.
            var mantle = new List<Transform>();
            Vector3[] spinePts = { new(0f, -2f, 3f), new(0f, 5f, 0f), new(0f, 11f, -4f), new(0f, 16f, -8.5f), new(0f, 20f, -12.5f), new(0f, 23f, -16f), new(0f, 25f, -19f) };
            float[] mr = { 8.6f, 9f, 8.4f, 7f, 5.2f, 3.2f, 1.3f };
            for (int i = 0; i < spinePts.Length; i++) mantle.Add(BossEvents.Empty(head, "Mantle " + i, spinePts[i]));
            SerpentBody.Create(head, mantle, mr, skin, belly);
            foreach (float s in new[] { -1f, 1f })
                BossEvents.Ball(mantle[4], skin, new Vector3(s * 5.5f, 0f, -1f), new Vector3(9f, 0.8f, 5.5f), new Vector3(-35f, s * -20f, s * 15f));
            var rnd = new System.Random(3);
            for (int i = 0; i < 18; i++)
            {
                int seg = 1 + rnd.Next(0, 4);
                float a = (float)rnd.NextDouble() * Mathf.PI * 2f;
                float r = mr[seg] * 0.93f;
                BossEvents.Ball(mantle[seg], spot, new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r * 0.88f, (float)rnd.NextDouble() * 3f - 1.5f), Vector3.one * (0.9f + (float)rnd.NextDouble() * 1.4f));
            }
            // The face low on the front of the hood: huge glowing eyes with slit pupils under heavy,
            // angry brows that slope down to the middle.
            foreach (float s in new[] { -1f, 1f })
            {
                BossEvents.Ball(head, eyeWhite, new Vector3(s * 4.4f, 6.3f, 6.3f), new Vector3(4.2f, 3.6f, 2.6f), new Vector3(0f, s * 25f, 0f));
                BossEvents.Ball(head, dark, new Vector3(s * 4.75f, 6.3f, 7.45f), new Vector3(0.8f, 3f, 0.6f), new Vector3(0f, s * 25f, 0f));
                BossEvents.Ball(head, skin, new Vector3(s * 4.2f, 8.5f, 6.7f), new Vector3(5.6f, 1.6f, 2.6f), new Vector3(0f, s * 25f, s * 22f));
            }
            // A beak between the arms.
            BossEvents.Part(head, PrimitiveType.Capsule, dark, new Vector3(0f, 3.2f, 8.4f), new Vector3(1.8f, 1.6f, 1.8f), new Vector3(70f, 0f, 0f));

            // Eight idle arms around the head, half in the water.
            for (int i = 0; i < 8; i++)
            {
                float a = (i + 0.5f) / 8f * Mathf.PI * 2f;
                var arm = new Arm { phase = i * 1.3f, side = a };
                var root = BossEvents.Empty(rig, "Arm " + i, Vector3.zero);
                for (int k = 0; k < 9; k++) arm.segs.Add(BossEvents.Empty(root, "Seg " + k, Vector3.zero));
                var radii = new float[arm.segs.Count];
                for (int k = 0; k < radii.Length; k++) radii[k] = Mathf.Lerp(2.1f, 0.3f, k / (radii.Length - 1f));
                SerpentBody.Create(root, arm.segs, radii, skin, belly);
                arms.Add(arm);
            }
        }

        Strike MakeTentacle()
        {
            var s = new Strike { root = new GameObject("Kraken Tentacle").transform };
            for (int k = 0; k < TentacleSegments; k++) s.segs.Add(BossEvents.Empty(s.root, "Seg " + k, Vector3.zero));
            var radii = new float[TentacleSegments];
            for (int k = 0; k < radii.Length; k++) radii[k] = Mathf.Lerp(2.3f, 0.3f, Mathf.Pow(k / (radii.Length - 1f), 0.8f));
            SerpentBody.Create(s.root, s.segs, radii, skin, belly);
            // A few suckers along the underside of the outer half.
            for (int k = 5; k < TentacleSegments - 1; k++)
                BossEvents.Ball(s.segs[k], sucker, new Vector3(0f, -radii[k] * 0.8f, 0f), new Vector3(1f, 0.35f, 1f) * radii[k] * 0.7f);
            return s;
        }

        // ---------- every frame, on every machine ----------

        void Update()
        {
            if (!hidden && builder && builder.Sails.Count > 0) HideHull();
            if (rig == null) return;
            float sea = OceanWaves.HeightAt(transform.position);
            bool dead = health && health.IsDead;
            // Seated on the sea, the hood rising out of it; sinks with the hidden hull when it dives.
            rig.position = new Vector3(transform.position.x, sea - 4.5f + Mathf.Min(0f, transform.position.y - sea), transform.position.z);
            rig.rotation = Quaternion.LookRotation(Ballistics.Flat(transform.forward), Vector3.up);
            // The head breathes: the mantle swells and settles.
            float breathe = 1f + Mathf.Sin(Time.time * 1.3f) * 0.04f;
            head.localScale = new Vector3(breathe, 1f / breathe, breathe);
            PoseArms(sea - rig.position.y, dead);
            for (int i = strikes.Count - 1; i >= 0; i--)
                if (!UpdateStrike(strikes[i], dead)) { Destroy(strikes[i].root.gameObject); strikes.RemoveAt(i); }
        }

        void PoseArms(float seaLocalY, bool dead)
        {
            float t = Time.time;
            foreach (var arm in arms)
            {
                Vector3 outward = new Vector3(Mathf.Sin(arm.side), 0f, Mathf.Cos(arm.side));
                Vector3 p = outward * 7.5f + Vector3.up * 4.1f; // just under the waterline
                Vector3 dir = outward;
                for (int k = 0; k < arm.segs.Count; k++)
                {
                    arm.segs[k].localPosition = p;
                    // Curl: each joint bends a little more, waving over time, lifting tips out of the water.
                    float wave = Mathf.Sin(t * (dead ? 0.4f : 1.4f) + arm.phase - k * 0.5f);
                    float lift = Mathf.Sin(t * 0.7f + arm.phase) * 0.5f + 0.5f;
                    dir = Quaternion.AngleAxis(wave * 14f, Vector3.up) * dir;
                    dir = (dir + Vector3.up * (k > 3 ? 0.26f * lift : -0.03f)).normalized;
                    p += dir * 2.6f;
                }
            }
        }

        /// <summary>Animate one strike. Returns false when it's finished.</summary>
        bool UpdateStrike(Strike s, bool dead)
        {
            float age = Time.time - s.born;
            float end = TelegraphTime + RiseTime + HoldTime + SinkTime;
            if (age > end || (dead && age > TelegraphTime)) return false;
            float sea = OceanWaves.HeightAt(s.at);

            if (age < TelegraphTime)
            {
                // The water boils where it will come up.
                if (Time.frameCount % 4 == 0) FX.SplashSilent(new Vector3(s.at.x, sea, s.at.z) + Random.insideUnitSphere * 3f, 0.7f);
                foreach (var seg in s.segs) seg.position = new Vector3(s.at.x, sea - 30f, s.at.z);
                return true;
            }

            // Where the tip reaches: up out of the water, then down over the ship's deck.
            Vector3 deck = s.target ? s.target.transform.position + Vector3.up * 3f : s.at + s.toward * 12f;
            float rise = Mathf.Clamp01((age - TelegraphTime) / RiseTime);
            float sink = Mathf.Clamp01((age - TelegraphTime - RiseTime - HoldTime) / SinkTime);
            float overDeck = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((rise - 0.55f) / 0.45f)) * (1f - sink);
            float up = Mathf.SmoothStep(0f, 1f, rise) * (1f - sink);

            if (!s.slammed && rise >= 1f)
            {
                s.slammed = true;
                FX.Splash(deck, 1.6f);
                FX.Splinters(deck, Vector3.up, 1.4f);
                Sfx.Play(Sfx.Kind.Wood, deck, 1f);
                Sfx.Play(Sfx.Kind.HeavySplash, s.at, 0.7f);
                ShipCamera.Shake(deck, 0.35f, 120f);
                if (s.target && Net.IsAuthority && !s.target.IsDead) s.target.TakeDamage(SlamDamage, deck, health);
                var me = Captain.Local;
                if (me && s.target == me.Health) heldUntil = Time.time + HoldTime;
            }

            // A curve from the base in the water, up high, then over onto the deck.
            Vector3 b0 = new Vector3(s.at.x, sea - 4f, s.at.z);
            Vector3 high = s.at + Vector3.up * (20f * up) + s.toward * 3f;
            high.y = sea + 22f * up;
            Vector3 tip = Vector3.Lerp(high + s.toward * 4f + Vector3.up * 4f * up, deck, overDeck);
            tip.y = Mathf.Lerp(sea - 6f, tip.y, up);
            float sway = Mathf.Sin(Time.time * 7f) * 0.6f * (s.slammed ? 1f : 0.3f);
            for (int k = 0; k < s.segs.Count; k++)
            {
                float u = k / (s.segs.Count - 1f);
                // Quadratic Bezier from the base through "high" to the tip.
                Vector3 p = (1 - u) * (1 - u) * b0 + 2 * (1 - u) * u * high + u * u * tip;
                p += Vector3.Cross(s.toward, Vector3.up) * sway * u * u * 3f;
                s.segs[k].position = p;
            }
            return true;
        }

        void HideHull()
        {
            hidden = true;
            foreach (var r in GetComponentsInChildren<Renderer>(true))
                if (r is not ParticleSystemRenderer && (rig == null || !r.transform.IsChildOf(rig))) r.enabled = false;
        }

        public void OnBossEvent(byte kind, Health target, Vector3 pos)
        {
            if (kind == EvStrike)
            {
                var s = MakeTentacle();
                s.target = target;
                s.at = pos;
                Vector3 to = target ? Ballistics.Flat(target.transform.position - pos) : transform.forward;
                s.toward = to.sqrMagnitude > 0.01f ? to.normalized : Vector3.forward;
                s.born = Time.time;
                strikes.Add(s);
                Sfx.Play(Sfx.Kind.CreatureSurface, pos, 0.7f);
            }
            else if (kind == EvInk)
            {
                FX.Ink(new Vector3(pos.x, 1.5f, pos.z), 4f);
                FX.Ink(new Vector3(pos.x, 1.5f, pos.z) + transform.right * 25f, 3f);
                FX.Ink(new Vector3(pos.x, 1.5f, pos.z) - transform.right * 25f, 3f);
                Sfx.Play(Sfx.Kind.CreatureRoar, pos, 1f);
                Sfx.Play(Sfx.Kind.DiveSubmerge, pos, 1f);
            }
        }

        // ---------- physics: the host's attacks, and our own ship held fast ----------

        void FixedUpdate()
        {
            // Held by a tentacle: our own ship (simulated here) is dragged to a crawl.
            var me = Captain.Local;
            if (me && Time.time < heldUntil && !me.IsSunk)
            {
                var mrb = me.GetComponent<Rigidbody>();
                if (mrb) { mrb.linearVelocity = Vector3.Lerp(mrb.linearVelocity, new Vector3(0f, mrb.linearVelocity.y, 0f), 0.12f); mrb.angularVelocity *= 0.9f; }
            }

            if (!Net.IsAuthority || rb == null || health == null || health.IsDead) return;
            float sea = OceanWaves.HeightAt(rb.position);
            bool inked = Time.time < inkedUntil;
            if (ai) ai.speedBoost = inked ? 1.6f : 0.55f;   // slow when fighting, fast while hidden in its ink

            // Badly hurt: ink, and sink out of reach for a while. At two thirds and one third health.
            float h = health.Normalized;
            if (!inked && ((lastInkAt > 0.67f && h <= 0.67f) || (lastInkAt > 0.34f && h <= 0.34f)))
            {
                lastInkAt = h;
                inkedUntil = Time.time + 6f;
                if (buoy) buoy.enabled = false;
                BossEvents.Send(this, health, EvInk, null, rb.position);
            }
            if (inked)
            {
                Vector3 v = rb.linearVelocity;
                v.y = Mathf.Clamp((sea - 14f - rb.position.y) * 2f, -12f, 8f);
                rb.linearVelocity = v;
                return;
            }
            if (buoy && !buoy.enabled) buoy.enabled = true;

            if (Time.time < nextStrike) return;
            var prey = BossEvents.NearestPirate(rb.position, StrikeReach);
            if (prey == null) { nextStrike = Time.time + 1f; return; }
            nextStrike = Time.time + StrikeEvery * (0.8f + Random.value * 0.4f) * Mathf.Lerp(0.75f, 1f, h);
            // Out of the water a few metres off the side of their hull that faces us.
            Vector3 c = prey.transform.position;
            Vector3 side = Vector3.Dot(prey.transform.right, rb.position - c) > 0f ? prey.transform.right : -prey.transform.right;
            float beam = prey.Builder ? prey.Builder.beam : 8f;
            Vector3 at = c + side * (beam * 0.5f + 6f) + prey.transform.forward * Random.Range(-6f, 6f);
            at.y = sea;
            BossEvents.Send(this, health, EvStrike, prey.Health, at);
        }
    }
}
