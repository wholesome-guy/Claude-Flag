using System.Collections.Generic;
using UnityEngine;

namespace Naval
{
    /// <summary>
    /// Arcade sailing: sail settings (furled / half / full) drive a smoothed target speed, a keel kills
    /// sideways drift, and the rudder eases in and out so turns feel heavy.
    /// If the ShipBuilder has a ram fitted, hitting another ship bow-first deals damage based on speed.
    /// Fed by PlayerShipInput or EnemyShipAI.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class ShipController : MonoBehaviour
    {
        [Header("Sails")]
        [Tooltip("Target forward speed (m/s) for each sail setting. Index 0 = sails furled, last = full sail.")]
        public float[] sailSpeeds = { 0f, 8f, 15f };
        public int sailLevel;
        public float accelerationRate = 1.8f;
        public float decelerationRate = 2.2f;

        [Header("Steering")]
        public float turnRate = 24f;
        [Range(0f, 1f)] public float turnRateWhenStill = 0.35f;
        [Tooltip("Turn rate multiplier with sails furled / at half sail (full sail = 1). Shortening sail is how you turn tight.")]
        public float furledTurnBoost = 1.9f, halfSailTurnBoost = 1.35f;
        public float rudderSpeed = 1.6f;
        public float keelGrip = 1.8f;
        public float heelAmount = 0.5f;

        [Header("Ram (needs ShipBuilder.ram)")]
        [Tooltip("Damage per m/s of closing speed when the ram hits.")]
        public float ramDamagePerMps = 13f;
        /// <summary>A ram landed (on the machine that steers the ship): ship, the one rammed. For ram cards.</summary>
        public static event System.Action<ShipController, Health> Rammed;
        [Tooltip("Below this closing speed (m/s) a bump does nothing.")]
        public float minRamSpeed = 3f;

        [Header("Input (written by controllers)")]
        public float steerInput;
        [Tooltip("Degrees per second the helm spins at full rudder.")]
        public float wheelTurnSpeed = 200f;
        /// <summary>The helm's turn, 0-360 degrees; it spins on while steering.</summary>
        public float WheelAngle { get; private set; }
        float wheelSpinRate, lastYaw;
        public bool controlsEnabled = true;
        /// <summary>Driven by another machine (multiplayer): no physics or rams here, only the looks.</summary>
        [HideInInspector] public bool remote;

        [Header("Modifiers (written by upgrades, cargo and boosts)")]
        public float speedMultiplier = 1f;
        public float turnMultiplier = 1f;

        public int MaxSailLevel => sailSpeeds.Length - 1;
        public float ForwardSpeed { get; private set; }

        // Moving water under the hull (whirlpools): the ship sails, grips and turns relative to it.
        Vector3 current;
        float currentSpin;
        /// <summary>Hazards call this every physics step: the water's velocity here, and how fast it turns (rad/s).</summary>
        public void AddCurrent(Vector3 waterVelocity, float spin) { current += waterVelocity; currentSpin += spin; }
        public float Rudder { get; private set; }
        public float SailAmount { get; private set; }
        public bool HasRam => builder && builder.ram;
        public Rigidbody Body => rb;

        Rigidbody rb;
        ShipBuilder builder;
        Health health;
        float targetSpeed;
        float lastRamHit;
        float recentSpeed; // decaying peak, so the ram uses the speed from just before contact

        // Touching a rock: the hull is eased off it so a ship can never wedge between rocks.
        float rockContactUntil = -1f;
        Vector3 rockPush;
        Collider lastRockCollider;
        bool lastWasRock;
        public bool Aground => Time.time < rockContactUntil;

        // In an oil slick: the hull slides and the rudder barely bites.
        float oilUntil = -1f;
        public bool Oiled => Time.time < oilUntil;
        public void Oil(float seconds) => oilUntil = Mathf.Max(oilUntil, Time.time + seconds);

        // Chain shot in the rigging: top speed cut for a few seconds.
        float slowUntil = -1f, slowMul = 1f;
        public bool Slowed => Time.time < slowUntil;
        public void Slow(float seconds, float speedMul)
        {
            slowMul = Slowed ? Mathf.Min(slowMul, speedMul) : speedMul;
            slowUntil = Mathf.Max(slowUntil, Time.time + seconds);
        }

        // Held on a harpoon line: its own timer, so the line's hard slow ends with the line. Shared with chain shot,
        // the 20% took the chain's 4 s end, and every broadside pushed that end out again.
        float holdUntil = -1f;
        public void Hold(float seconds) => holdUntil = Mathf.Max(holdUntil, Time.time + seconds);

        void Start()
        {
            rb = GetComponent<Rigidbody>();
            builder = GetComponent<ShipBuilder>();
            health = GetComponent<Health>();
            if (builder) builder.EnsureBuilt();
            rb.centerOfMass = new Vector3(0f, -1.3f, 0f);
            if (!GetComponent<ShipWake>()) gameObject.AddComponent<ShipWake>();
            if (builder) builder.Rebuilt += OnRebuilt;
        }

        void OnRebuilt() => emblemSource = -1;   // new renderers: look them up again

        /// <summary>0..1, set by the sailing skill: how hard the wind is filling the sails right now.</summary>
        [HideInInspector] public float windFill;
        /// <summary>0..1: the sails are luffing (flapping) after a bad trim.</summary>
        [HideInInspector] public float sailLuff;
        float windFillShown;

        NetPuppet pup;

        const float EmblemCull = 350f, WheelCull = 150f;
        bool detailShown = true, wheelShown = true;
        readonly List<Renderer> emblemRenderers = new List<Renderer>();
        Renderer wheelRenderer;
        int emblemSource = -1;

        void ShowDetails(bool emblems, bool wheel)
        {
            // A hidden hull (a boss's invisible ship, a veiled ghost) is someone else's to show: hands off, and
            // look again once it's visible.
            if (builder.HullRenderer && !builder.HullRenderer.enabled) { emblemSource = -1; return; }
            // Re-collect after a rebuild (the layer list is refilled).
            if (emblemSource != builder.EmblemLayers.Count || (builder.Wheel && !wheelRenderer))
            {
                emblemRenderers.Clear();
                foreach (var (t, _) in builder.EmblemLayers) if (t && t.TryGetComponent(out Renderer r)) emblemRenderers.Add(r);
                emblemSource = builder.EmblemLayers.Count;
                wheelRenderer = builder.Wheel ? builder.Wheel.GetComponent<Renderer>() : null;
                detailShown = !emblems; wheelShown = !wheel;   // force the apply below
            }
            if (emblems != detailShown)
            {
                detailShown = emblems;
                foreach (var r in emblemRenderers) if (r) r.enabled = emblems;
            }
            if (wheel != wheelShown)
            {
                wheelShown = wheel;
                if (wheelRenderer) wheelRenderer.enabled = wheel;
            }
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (remote)
            {
                if (!pup) pup = GetComponent<NetPuppet>();
                if (pup) ForwardSpeed = Vector3.Dot(pup.Velocity, Ballistics.Flat(transform.forward));
            }
            float sailTarget = controlsEnabled ? sailLevel / (float)Mathf.Max(1, MaxSailLevel) : 0f;
            SailAmount = Mathf.MoveTowards(SailAmount, sailTarget, dt * 0.8f);

            if (builder)
            {
                // Gusts swell the sails; a luffed sail flaps.
                windFillShown = Mathf.MoveTowards(windFillShown, windFill, dt * 2.5f);
                float flutter = Mathf.Sin(Time.time * Mathf.Lerp(2.1f, 14f, sailLuff) + transform.position.x) * Mathf.Lerp(0.04f, 0.25f, sailLuff);
                float billow = Mathf.Lerp(0.15f, 1f, SailAmount) * (1f + flutter) * (1f + 0.7f * windFillShown * SailAmount);
                foreach (var s in builder.Sails)
                    s.localScale = new Vector3(1f, Mathf.Lerp(0.1f, 1f, SailAmount), billow);
                // Small details are a few pixels far off: stop drawing (and moving) them there. Each emblem layer
                // is its own draw call, about a dozen a ship. Hysteresis so they don't flicker at the edge.
                float camD2 = (OceanWaves.ViewPoint - transform.position).sqrMagnitude;
                bool emblemsOn = camD2 < (detailShown ? EmblemCull * EmblemCull : (EmblemCull - 20f) * (EmblemCull - 20f));
                bool wheelOn = camD2 < WheelCull * WheelCull;
                ShowDetails(emblemsOn, wheelOn);
                // Keep each emblem the same distance off the cloth however much the sail is swelled.
                float inv = 1f / Mathf.Max(0.05f, billow);
                if (emblemsOn)
                {
                    // Every emblem has a copy on the back of the cloth. Only the side facing the camera is drawn, or
                    // both when it's nearly edge-on, where a full sail shows some of each.
                    bool pick = emblemSource == builder.EmblemLayers.Count && emblemRenderers.Count == emblemSource;
                    Vector3 view = OceanWaves.ViewPoint;
                    for (int i = 0; i < builder.EmblemLayers.Count; i++)
                    {
                        var (t, lift) = builder.EmblemLayers[i];
                        if (!t) continue;
                        t.localPosition = new Vector3(0f, 0f, lift * inv);
                        if (!pick || !emblemRenderers[i]) continue;
                        Vector3 to = view - t.position;
                        bool seen = Vector3.Dot(to, t.forward) * Mathf.Sign(lift) > -0.3f * to.magnitude;
                        if (emblemRenderers[i].enabled != seen) emblemRenderers[i].enabled = seen;
                    }
                }
                if (builder.Wheel && wheelOn)
                {
                    // The helm spins for as long as the helmsman steers, at a rate set by the rudder,
                    // and coasts to a stop when the input ends. Other players' copies don't run the
                    // rudder here, so theirs spins from how fast the ship is turning.
                    float yaw = transform.eulerAngles.y;
                    float yawRate = Mathf.DeltaAngle(lastYaw, yaw) / Mathf.Max(dt, 1e-4f);
                    lastYaw = yaw;
                    float helm = remote ? Mathf.Clamp(yawRate / Mathf.Max(1f, turnRate * turnMultiplier), -1f, 1f) : Rudder;
                    wheelSpinRate = Mathf.Lerp(wheelSpinRate, helm * wheelTurnSpeed, 1f - Mathf.Exp(-dt * 8f));
                    WheelAngle = Mathf.Repeat(WheelAngle + wheelSpinRate * dt, 360f);
                    builder.Wheel.localRotation = builder.WheelBaseRotation * Quaternion.Euler(0f, WheelAngle, 0f);
                }
            }

        }

        void FixedUpdate()
        {
            if (remote) return;
            float dt = Time.fixedDeltaTime;
            Vector3 up = Vector3.up;
            Vector3 fwd = Ballistics.Flat(transform.forward);
            Vector3 right = Vector3.Cross(up, fwd);
            Vector3 vel = rb.linearVelocity;

            float topSpeed = controlsEnabled ? sailSpeeds[Mathf.Clamp(sailLevel, 0, MaxSailLevel)] * speedMultiplier : 0f;
            // The strongest of the chain-shot slow and the harpoon hold; the hit bites at once.
            float slow = Mathf.Min(Slowed ? slowMul : 1f, Time.time < holdUntil ? 0.2f : 1f);
            if (slow < 1f) { topSpeed *= slow; targetSpeed = Mathf.Min(targetSpeed, topSpeed); }
            bool aground = Aground;
            if (aground)
            {
                // Stop grinding forward into the rock, and slide away from it.
                topSpeed = Mathf.Min(topSpeed, 3f);
                rb.AddForce(rockPush * 6f, ForceMode.Acceleration);
            }
            float rate = topSpeed > targetSpeed ? accelerationRate : decelerationRate;
            targetSpeed = Mathf.MoveTowards(targetSpeed, topSpeed, rate * dt);

            ForwardSpeed = Vector3.Dot(vel, fwd);
            recentSpeed = Mathf.Max(ForwardSpeed, recentSpeed - 8f * dt);
            // Sails and keel work against the water, which may itself be moving (a whirlpool).
            Vector3 waterVel = current; waterVel.y = 0f;
            float waterSpin = currentSpin;
            current = Vector3.zero; currentSpin = 0f;
            Vector3 rel = vel - waterVel;
            float throughWater = Vector3.Dot(rel, fwd);
            float lateral = Vector3.Dot(rel, right);

            bool oiled = Oiled;
            rb.AddForce(fwd * ((targetSpeed - throughWater) * 0.8f), ForceMode.Acceleration);
            rb.AddForce(-right * (lateral * keelGrip * (oiled ? 0.12f : 1f)), ForceMode.Acceleration);

            float steer = controlsEnabled ? Mathf.Clamp(steerInput, -1f, 1f) : 0f;
            Rudder = Mathf.MoveTowards(Rudder, steer, rudderSpeed * dt);
            float speed01 = Mathf.Clamp01(Mathf.Abs(throughWater) / Mathf.Max(1f, sailSpeeds[MaxSailLevel]));
            // Aground, the crew can pole the bow round at the full turn rate.
            // Less sail turns tighter: furled ships pivot almost twice as fast as at full sail, so slowing
            // down is a real choice in a fight. Even dead in the water the crew can warp her round.
            float sailFrac = SailAmount;
            float sailBoost = sailFrac < 0.5f ? Mathf.Lerp(furledTurnBoost, halfSailTurnBoost, sailFrac * 2f) : Mathf.Lerp(halfSailTurnBoost, 1f, (sailFrac - 0.5f) * 2f);
            float turnFactor = aground ? 1f : Mathf.Lerp(Mathf.Max(turnRateWhenStill, 0.75f), 1f, speed01) * sailBoost;
            if (oiled) turnFactor *= 0.3f;
            float desiredYaw = Rudder * turnRate * turnMultiplier * turnFactor * Mathf.Deg2Rad;
            if (oiled) desiredYaw += Mathf.Sin(Time.time * 1.7f + transform.position.x * 0.1f) * 0.35f;   // spinning on the slick
            desiredYaw += waterSpin;   // turning water turns the ship with it
            float yawError = desiredYaw - rb.angularVelocity.y;
            rb.AddTorque(up * (yawError * 4f), ForceMode.Acceleration);

            // Lean out of the turn.
            rb.AddTorque(fwd * (Rudder * speed01 * heelAmount), ForceMode.Acceleration);
        }

        void OnCollisionStay(Collision c)
        {
            if (remote) return;
            if (c.collider != lastRockCollider)
            {
                lastRockCollider = c.collider;
                lastWasRock = c.collider.GetComponentInParent<Rock>() != null;
            }
            if (!lastWasRock) return;
            // Contact normals point from the rock towards this hull.
            Vector3 n = Vector3.zero;
            for (int i = 0; i < c.contactCount; i++) n += c.GetContact(i).normal;
            // FlatVec, not Flat: Flat never returns zero (it falls back to world forward), so a hull resting on
            // top of a rock (straight-up normals) was shoved north whatever side the rock was on.
            n = Ballistics.FlatVec(n);
            if (n.sqrMagnitude < 0.0001f) n = Ballistics.FlatVec(transform.position - c.collider.bounds.center);
            if (n.sqrMagnitude < 0.0001f) return;
            rockPush = n.normalized;
            rockContactUntil = Time.time + 0.25f;
        }

        void OnCollisionEnter(Collision c)
        {
            if (remote) return;
            var rock = c.collider.GetComponentInParent<Rock>();
            if (rock) { rock.Struck(health, c); return; }
            if (!HasRam || !controlsEnabled) return;
            var other = c.collider.GetComponentInParent<Health>();
            if (other == null || other == health || other.IsDead || (health && !other.CanBeHurtBy(health.team, health))) return;
            if (Time.time - lastRamHit < 0.6f) return;

            // Only counts if the contact is at the bow, where the ram is.
            Vector3 point = c.contactCount > 0 ? c.GetContact(0).point : transform.position;
            if (transform.InverseTransformPoint(point).z < builder.length * 0.3f) return;

            Vector3 fwd = Ballistics.Flat(transform.forward);
            Vector3 otherVel = Health.VelocityOf(other);   // a co-op copy's rigidbody reads zero
            float closing = recentSpeed - Vector3.Dot(otherVel, fwd);
            if (closing < minRamSpeed) return;

            lastRamHit = Time.time;
            // A full-sprint lance (narwhal) is a telegraphed big hit: capped at 60% of a captain's hull, not 35%.
            var ramAI = GetComponent<EnemyShipAI>();
            Health.TelegraphedHit = ramAI != null && ramAI.Lancing;
            try { other.TakeDamage(closing * ramDamagePerMps, point, health, "ram"); } finally { Health.TelegraphedHit = false; }
            Rammed?.Invoke(this, other);
            if (health) health.TakeDamage(closing * ramDamagePerMps * 0.05f, point);
            FX.Explosion(point, 1.2f);
            FX.Splash(point, 1.6f);

            var otherRb = c.rigidbody;
            // On a client the enemy is the host's ship (our copy only follows it): ask the host to push it.
            if (Net.IsClient) NetSession.ClientShove(other, fwd * closing * 0.5f);
            else if (otherRb) otherRb.AddForceAtPosition(fwd * (otherRb.mass * closing * 0.5f), point, ForceMode.Impulse);
            rb.AddForce(-fwd * (rb.mass * closing * 0.35f), ForceMode.Impulse);
        }
    }
}
