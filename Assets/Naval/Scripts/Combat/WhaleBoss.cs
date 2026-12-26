using System.Collections.Generic;
using UnityEngine;

namespace Naval
{
    /// <summary>
    /// The giant whale boss. Like the Leviathan it is an enemy ship with its hull hidden, so it moves,
    /// rams, takes damage and sinks over the network like any ship; a 60 m whale built in code rides on it.
    /// The host runs its cycle: it cruises at the surface (hittable) and blows a spout that throws
    /// nearby ships aside, then sounds (dives, can't be hurt) and closes in, then breaches: it leaps clear
    /// of the water and crashes down beside you. Every machine sees the leap from the synced height and
    /// shoves its own ship when it lands; the host deals the damage.
    /// </summary>
    public class WhaleBoss : MonoBehaviour, IBossEvents
    {
        const float CruiseTime = 11f, SoundTime = 7f, Depth = 16f;
        const float SpoutRange = 30f, SlamRange = 30f, SlamDamage = 220f;
        const byte EvSpout = 1;

        Health health;
        Rigidbody rb;
        ShipBuoyancy buoy;
        ShipBuilder builder;
        EnemyShipAI ai;
        Transform rig, spout;
        readonly List<Transform> spine = new();
        readonly List<float> spineZ = new();
        bool hidden, airborne;
        enum Phase { Cruise, Sound, Breach }
        Phase phase = Phase.Cruise;
        float phaseStart, nextSpout, pitch, lastY;
        Vector3 lastPos;

        void Start()
        {
            health = GetComponent<Health>();
            rb = GetComponent<Rigidbody>();
            buoy = GetComponent<ShipBuoyancy>();
            builder = GetComponent<ShipBuilder>();
            ai = GetComponent<EnemyShipAI>();
            phaseStart = Time.time;
            nextSpout = Time.time + 4f;
            BuildWhale();
            lastPos = transform.position;
            Sfx.Play(Sfx.Kind.CreatureRoar, transform.position, 1f);
        }

        void OnDestroy() { if (rig) Destroy(rig.gameObject); }

        // ---------- the model ----------

        void BuildWhale()
        {
            rig = new GameObject("Giant Whale").transform;
            var skin = ShipMaterials.Lit(new Color(0.2f, 0.25f, 0.31f), 0.35f);
            var belly = ShipMaterials.Lit(new Color(0.72f, 0.7f, 0.66f), 0.25f);
            var pale = ShipMaterials.Lit(new Color(0.84f, 0.8f, 0.7f), 0.15f);
            var scar = ShipMaterials.Lit(new Color(0.78f, 0.8f, 0.8f), 0.1f);
            var dark = ShipMaterials.Lit(new Color(0.05f, 0.05f, 0.06f), 0.6f);

            // A spine of 11 points from the blunt head back to the tail stock, and a tube over it.
            float[] z = { 27f, 22f, 16f, 10f, 4f, -2f, -8f, -14f, -19f, -23f, -26f };
            // A sperm whale: a huge blunt head a third of its length, then the body narrows to the tail.
            float[] radii = { 4.8f, 5.7f, 5.9f, 5.7f, 4.9f, 4.4f, 3.8f, 3.1f, 2.3f, 1.5f, 0.9f };
            for (int i = 0; i < z.Length; i++)
            {
                var t = BossEvents.Empty(rig, "Spine " + i, new Vector3(0f, 0f, z[i]));
                spine.Add(t); spineZ.Add(z[i]);
            }
            SerpentBody.Create(rig, spine, radii, skin, belly);

            // The great square-ish head: a blunt cap over the front of the tube.
            BossEvents.Ball(spine[0], skin, new Vector3(0f, 0.4f, 1.4f), new Vector3(9.4f, 9.2f, 6.4f));
            // The mouth line: a dark crease along each side of the head.
            foreach (float s in new[] { -1f, 1f })
                BossEvents.Ball(spine[1], dark, new Vector3(s * 3.9f, -2.6f, -1f), new Vector3(0.3f, 0.35f, 14f), new Vector3(-4f, s * 6f, 0f));
            // Long narrow lower jaw with a row of teeth.
            var jaw = BossEvents.Ball(spine[1], belly, new Vector3(0f, -3.7f, 0f), new Vector3(3.4f, 1.5f, 15f));
            for (int i = 0; i < 7; i++)
                foreach (float s in new[] { -1f, 1f })
                    BossEvents.Ball(spine[1], pale, new Vector3(s * 0.95f, -2.9f, 5.5f - i * 1.4f), new Vector3(0.45f, 0.9f, 0.45f));
            // Small eyes far back on the head, with a pale rim.
            foreach (float s in new[] { -1f, 1f })
            {
                BossEvents.Ball(spine[2], pale, new Vector3(s * 4.55f, -1.4f, 0f), new Vector3(1.1f, 1f, 1.3f));
                BossEvents.Ball(spine[2], dark, new Vector3(s * 4.8f, -1.4f, 0.1f), new Vector3(0.75f, 0.7f, 0.85f));
                // Pectoral fins.
                BossEvents.Ball(spine[3], skin, new Vector3(s * 6.2f, -3.2f, -1f), new Vector3(6.5f, 0.6f, 2.6f), new Vector3(0f, s * -25f, s * -22f));
            }
            // Blowhole at the front left of the head (sperm whales blow forward and to the left).
            BossEvents.Ball(spine[0], dark, new Vector3(-1.4f, 4.6f, -0.5f), new Vector3(1.1f, 0.4f, 0.7f));
            spout = BossEvents.Empty(spine[0], "Spout", new Vector3(-1.4f, 5f, -0.5f));
            // A low dorsal hump and the knuckles along the back towards the tail.
            BossEvents.Ball(spine[6], skin, new Vector3(0f, 3.6f, 0f), new Vector3(2.6f, 2.2f, 4.5f));
            for (int i = 7; i < 10; i++) BossEvents.Ball(spine[i], skin, new Vector3(0f, radii[i] * 0.85f, 0f), new Vector3(1.2f, 1f, 1.6f));
            // Flukes: two broad flat lobes on the tail stock.
            foreach (float s in new[] { -1f, 1f })
            {
                BossEvents.Ball(spine[10], skin, new Vector3(s * 5f, 0.3f, -2.4f), new Vector3(11f, 0.8f, 4.6f), new Vector3(0f, s * 28f, s * 6f));
                BossEvents.Ball(spine[10], belly, new Vector3(s * 5f, 0.1f, -2.4f), new Vector3(10.4f, 0.7f, 4.2f), new Vector3(0f, s * 28f, s * 6f));
            }
            // Old battles: white scars across the head and barnacle crusts.
            var rnd = new System.Random(7);
            for (int i = 0; i < 6; i++)
            {
                int seg = rnd.Next(0, 4);
                float side = rnd.Next(0, 2) == 0 ? -1f : 1f;
                BossEvents.Ball(spine[seg], scar, new Vector3(side * (3.4f + (float)rnd.NextDouble()), 1f + (float)rnd.NextDouble() * 2f, (float)rnd.NextDouble() * 3f - 1.5f),
                    new Vector3(0.25f, 0.35f, 4f + (float)rnd.NextDouble() * 3f), new Vector3((float)rnd.NextDouble() * 40f - 20f, side * 70f, 0f));
            }
            for (int i = 0; i < 26; i++)
            {
                int seg = rnd.Next(0, 6);
                float a = (float)rnd.NextDouble() * 2.6f - 1.3f;
                float r = radii[seg] * 0.96f;
                BossEvents.Ball(spine[seg], pale, new Vector3(Mathf.Sin(a) * r, Mathf.Cos(a) * r * 0.88f, (float)rnd.NextDouble() * 4f - 2f),
                    Vector3.one * (0.35f + (float)rnd.NextDouble() * 0.5f));
            }
        }

        // ---------- every frame, on every machine ----------

        Vector3 HeadPoint() => rig ? spine[0].position : transform.position;

        void Update()
        {
            if (!hidden && builder && builder.Sails.Count > 0) HideHull();
            if (rig == null) return;
            float sea = OceanWaves.HeightAt(transform.position);
            float y = transform.position.y - sea;

            // Pitch from how fast it rises or falls (read from movement, so clients match the host).
            float dt = Mathf.Max(Time.deltaTime, 1e-4f);
            float vy = (transform.position.y - lastY) / dt;
            float vflat = Ballistics.FlatDistance(transform.position, lastPos) / dt;
            lastY = transform.position.y; lastPos = transform.position;
            float targetPitch = Mathf.Atan2(vy, Mathf.Max(6f, vflat)) * Mathf.Rad2Deg;
            pitch = Mathf.Lerp(pitch, Mathf.Clamp(-targetPitch, -55f, 55f), dt * 3f);

            // Rides with its back just above the water; dives and leaps follow the hidden hull's height.
            // Seated on the sea, not on the hidden hull (which floats a little high); dives and leaps still
            // follow the hull's height.
            float vis = y < 0f ? y : Mathf.Max(0f, y - 4f);
            rig.position = new Vector3(transform.position.x, sea - 2.4f + vis, transform.position.z);
            rig.rotation = Quaternion.LookRotation(Ballistics.Flat(transform.forward), Vector3.up) * Quaternion.Euler(pitch, 0f, Mathf.Sin(Time.time * 0.6f) * 2f);
            // The tail beats up and down, harder when it's sounding or charging.
            float beat = health && health.IsDead ? 0.3f : (phase == Phase.Cruise ? 1f : 1.8f);
            // Cruising, the tail stock arches up now and then so the flukes lift clear of the water.
            float arch = health && health.IsDead ? 0f : Mathf.Max(0f, Mathf.Sin(Time.time * 0.45f)) * 3.5f;
            for (int i = 0; i < spine.Count; i++)
            {
                float k = Mathf.Clamp01((i - 4f) / 6f);
                float lift = Mathf.Sin(Time.time * 1.6f * beat - i * 0.5f) * 1.8f * k * k + arch * k * k * k;
                spine[i].localPosition = new Vector3(0f, lift, spineZ[i]);
                spine[i].localRotation = Quaternion.Euler(Mathf.Cos(Time.time * 1.6f * beat - i * 0.5f) * 14f * k * k - arch * 6f * k * k, 0f, 0f);
            }

            // The crash: it was up in the air and is back in the water.
            if (y > 5f) airborne = true;
            else if (airborne && y < 1.5f)
            {
                airborne = false;
                Slam(new Vector3(transform.position.x, sea, transform.position.z));
            }
        }

        void HideHull()
        {
            hidden = true;
            foreach (var r in GetComponentsInChildren<Renderer>(true))
                if (r is not ParticleSystemRenderer && (rig == null || !r.transform.IsChildOf(rig))) r.enabled = false;
        }

        void Slam(Vector3 at)
        {
            FX.Splash(at, 5f);
            FX.Splash(at + transform.forward * 20f, 3.5f);
            FX.Splash(at - transform.forward * 20f, 3.5f);
            FX.Spout(at + transform.right * 12f, 1.5f);
            FX.Spout(at - transform.right * 12f, 1.5f);
            Sfx.Play(Sfx.Kind.HeavySplash, at, 1f);
            Sfx.Play(Sfx.Kind.DeepImpact, at, 1f);
            ShipCamera.Shake(at, 0.6f, 260f);
            BossEvents.ShoveLocal(at, SlamRange + 12f, 16f, 4f);
            BossEvents.HurtNear(at, SlamRange, SlamDamage, health);
        }

        public void OnBossEvent(byte kind, Health target, Vector3 pos)
        {
            if (kind != EvSpout) return;
            FX.Spout(pos, 3.2f);
            FX.Splash(new Vector3(pos.x, OceanWaves.HeightAt(pos), pos.z), 3f);
            Sfx.Play(Sfx.Kind.Splash, pos, 1f);
            Sfx.Play(Sfx.Kind.CreatureSurface, pos, 0.8f);
            ShipCamera.Shake(pos, 0.25f, 150f);
            BossEvents.ShoveLocal(pos, SpoutRange, 22f, 5f);
            BossEvents.HurtNear(pos, 14f, 50f, health);
        }

        // ---------- the host's cycle ----------

        void FixedUpdate()
        {
            if (!Net.IsAuthority || rb == null || health == null || health.IsDead) return;
            float since = Time.time - phaseStart;
            float sea = OceanWaves.HeightAt(rb.position);
            switch (phase)
            {
                case Phase.Cruise:
                    if (ai) ai.speedBoost = 0.85f;
                    if (Time.time > nextSpout && rig)
                    {
                        nextSpout = Time.time + 6f + Random.value * 3f;
                        BossEvents.Send(this, health, EvSpout, null, spout.position);
                    }
                    if (since > CruiseTime) { phase = Phase.Sound; phaseStart = Time.time; if (buoy) buoy.enabled = false; }
                    break;
                case Phase.Sound:
                {
                    if (ai) ai.speedBoost = 1.45f;   // it closes in fast while you can't hit it
                    Vector3 v = rb.linearVelocity;
                    v.y = Mathf.Clamp((sea - Depth - rb.position.y) * 2f, -12f, 8f);
                    rb.linearVelocity = v;
                    // Breach once it's under a pirate (or when it has waited long enough).
                    var prey = BossEvents.NearestPirate(rb.position, 400f);
                    bool close = prey && Ballistics.FlatDistance(prey.transform.position, rb.position) < 45f;
                    if (since > SoundTime || (since > 3f && close))
                    {
                        phase = Phase.Breach; phaseStart = Time.time;
                        v = rb.linearVelocity; v.y = 26f;
                        rb.linearVelocity = v;
                    }
                    break;
                }
                case Phase.Breach:
                    // It flies on its own momentum; buoyancy back on once it has come down.
                    if (since > 1.2f && rb.position.y < sea + 1f)
                    {
                        if (buoy) buoy.enabled = true;
                        phase = Phase.Cruise; phaseStart = Time.time; nextSpout = Time.time + 3f;
                    }
                    else if (since > 1.2f && rb.linearVelocity.y > -30f)
                        rb.AddForce(Vector3.down * 10f, ForceMode.Acceleration);   // a heavier fall than a ship's
                    break;
            }
        }
    }
}
