using UnityEngine;

namespace Naval
{
    /// <summary>
    /// Procedural animation for the captain at the wheel. The realistic captain comes in four parts
    /// (body, head, two arms, see ShipBuilder.BuildCaptain); the toon captain is one piece, so it
    /// gets only the body motions.
    /// <list type="bullet">
    /// <item>Breathes, shifts their weight and keeps their balance as the deck rolls and pitches.</item>
    /// <item>Hands follow the wheel as it turns; leans into turns and looks where the ship is heading.</item>
    /// <item>Looks around, or keeps an eye on the nearest enemy ship.</item>
    /// <item>Points to the side that just fired a broadside, and flinches at the blast.</item>
    /// <item>Staggers when the ship is hit, cheers when an enemy sinks, slumps when the ship is lost.</item>
    /// </list>
    /// Everything is worked out from the ship's own motion and events, so it plays the same for
    /// enemies and for other players' ships in multiplayer.
    /// </summary>
    public class CaptainRig : MonoBehaviour
    {
        Transform body, head, armL, armR;
        Quaternion bodyRest, headRest, armLRest, armRRest;
        Vector3 bodyRestPos, bodyRestScale;
        Transform ship;
        ShipController controller;
        Health health;
        Renderer seen;
        bool player;

        float seed, prevYaw, yawRate, rudder;
        // Balance and stagger: a damped spring on the body's lean (x: forward, z: sideways), in degrees.
        Vector2 lean, leanVel;
        // Head aim (yaw, pitch) in degrees, relative to the body.
        Vector2 look, lookGoal;
        float nextGlance, nextScan;
        Transform enemy;
        // Gestures, each 0..1 and fading.
        float point, pointSide, flinch, cheer, slump;
        int sunkSeen;

        public void Setup(Transform body, Transform head, Transform armL, Transform armR)
        {
            this.body = body; this.head = head; this.armL = armL; this.armR = armR;
            bodyRest = body.localRotation; bodyRestPos = body.localPosition; bodyRestScale = body.localScale;
            if (head) headRest = head.localRotation;
            if (armL) armLRest = armL.localRotation;
            if (armR) armRRest = armR.localRotation;
            seen = body.GetComponent<Renderer>();
        }

        void Start()
        {
            var builder = GetComponentInParent<ShipBuilder>();
            ship = builder ? builder.transform : transform.parent;
            controller = GetComponentInParent<ShipController>();
            health = GetComponentInParent<Health>();
            player = GetComponentInParent<Captain>() != null;
            seed = Random.value * 100f;
            prevYaw = ship ? ship.eulerAngles.y : 0f;
            sunkSeen = EnemyShipAI.Sunk;
            nextGlance = Time.time + Random.Range(1f, 3f);
        }

        void OnEnable()
        {
            FX.Fired += OnFired;
            if (health == null) health = GetComponentInParent<Health>();
            if (health) health.Damaged += OnDamaged;
        }

        void OnDisable()
        {
            FX.Fired -= OnFired;
            if (health) health.Damaged -= OnDamaged;
        }

        void OnFired(Vector3 pos, Vector3 dir)
        {
            if (ship == null || body == null) return;
            // Only this ship's own guns: the muzzle is on board.
            Vector3 local = ship.InverseTransformPoint(pos);
            if (Mathf.Abs(local.x) > 6f || Mathf.Abs(local.z) > 30f || Mathf.Abs(local.y) > 12f) return;
            float side = Vector3.Dot(dir, ship.right);
            if (Mathf.Abs(side) > 0.35f)
            {
                pointSide = Mathf.Sign(side);
                point = 1f;
            }
            flinch = 1f;
            leanVel += new Vector2(-25f, -pointSide * 20f);
        }

        void OnDamaged(float amount, Vector3 at)
        {
            if (body == null) return;
            // Knocked away from the hit, harder for bigger hits.
            Vector3 away = body.InverseTransformDirection(body.position - at);
            away.y = 0f;
            away = away.sqrMagnitude > 0.001f ? away.normalized : Vector3.back;
            float k = Mathf.Clamp(amount * 3f, 40f, 160f);
            leanVel += new Vector2(away.z, -away.x) * k;
            flinch = 1f;
        }

        void LateUpdate()
        {
            if (body == null || ship == null) return;
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            if (dt <= 0f) return;
            float t = Time.time + seed;

            // The ship's motion.
            float yaw = ship.eulerAngles.y;
            yawRate = Mathf.Lerp(yawRate, Mathf.DeltaAngle(prevYaw, yaw) / dt, 1f - Mathf.Exp(-dt * 4f));
            prevYaw = yaw;
            float turn = Mathf.Clamp(yawRate / 25f, -1f, 1f);
            rudder = controller ? controller.Rudder : Mathf.Lerp(rudder, turn, 1f - Mathf.Exp(-dt * 3f));
            Vector3 up = ship.InverseTransformDirection(Vector3.up);
            float roll = Mathf.Atan2(up.x, up.y) * Mathf.Rad2Deg;   // deck tilted to starboard -> +
            float pitch = Mathf.Atan2(up.z, up.y) * Mathf.Rad2Deg;  // bow down -> +

            bool dead = health && health.IsDead;
            slump = Mathf.MoveTowards(slump, dead ? 1f : 0f, dt * 0.8f);

            // Cheer when an enemy goes down (player ships only).
            if (EnemyShipAI.Sunk != sunkSeen)
            {
                if (EnemyShipAI.Sunk > sunkSeen && player && !dead) cheer = 1f;
                sunkSeen = EnemyShipAI.Sunk;
            }

            // Balance: lean back toward true vertical (partly), and into the turn. The spring
            // carries staggers from hits and the kick of the guns.
            Vector2 goal = new Vector2(-pitch * 0.55f, roll * 0.6f - turn * 5f);
            goal.x += Mathf.Sin(t * 0.31f) * 1.2f;
            Vector2 accel = (goal - lean) * 60f - leanVel * 9f;
            leanVel += accel * dt;
            lean += leanVel * dt;
            lean = Vector2.ClampMagnitude(lean, 30f);

            // When the camera can't see the captain, keep the spring going but skip the posing.
            if (seen && !seen.isVisible) { Decay(dt); return; }

            // Body: weight shifts, breathing, balance, slump.
            float breathe = Mathf.Sin(t * 1.7f);
            float shift = Mathf.Sin(t * 0.23f) * 0.6f + Mathf.Sin(t * 0.61f) * 0.4f;
            Quaternion bodyRot = Quaternion.Euler(lean.x + slump * 28f + flinch * 3f, shift * 4f - turn * 6f, lean.y + shift * 1.5f);
            body.localRotation = bodyRest * bodyRot;
            body.localPosition = bodyRestPos + new Vector3(0f, -slump * 0.25f + Mathf.Abs(leanVel.y) * -0.0004f, 0f);
            body.localScale = new Vector3(bodyRestScale.x * (1f + breathe * 0.006f), bodyRestScale.y * (1f + breathe * 0.004f), bodyRestScale.z * (1f + breathe * 0.008f));

            if (head) AimHead(dt, t, turn, dead);
            if (armL || armR) PoseArms(dt, t);
            Decay(dt);
        }

        void Decay(float dt)
        {
            point = Mathf.MoveTowards(point, 0f, dt * 0.75f);
            flinch = Mathf.MoveTowards(flinch, 0f, dt * 2.5f);
            cheer = Mathf.MoveTowards(cheer, 0f, dt * 0.45f);
        }

        void AimHead(float dt, float t, float turn, bool dead)
        {
            // Every half second, find the nearest enemy ship worth watching.
            if (Time.time >= nextScan)
            {
                nextScan = Time.time + 0.5f + Random.value * 0.2f;
                enemy = null;
                if (health)
                {
                    float best = 140f * 140f;
                    foreach (var h in Health.All)
                    {
                        if (h == null || h.IsDead || h.team == health.team || h.transform == ship) continue;
                        float d = (h.transform.position - ship.position).sqrMagnitude;
                        if (d < best) { best = d; enemy = h.transform; }
                    }
                }
            }

            if (point > 0.4f) lookGoal = new Vector2(pointSide * 70f, -4f);
            else if (cheer > 0.3f) lookGoal = new Vector2(0f, 18f);
            else if (enemy)
            {
                Vector3 d = body.InverseTransformDirection(enemy.position + Vector3.up * 4f - head.position);
                lookGoal = new Vector2(Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg);
            }
            else if (Time.time >= nextGlance)
            {
                // Idle: glance around the horizon, often back ahead, sometimes up at the sails.
                nextGlance = Time.time + Random.Range(2.5f, 6f);
                float r = Random.value;
                lookGoal = r < 0.4f ? new Vector2(Random.Range(-10f, 10f), Random.Range(-3f, 3f))
                         : r < 0.85f ? new Vector2(Random.Range(-65f, 65f), Random.Range(-6f, 4f))
                         : new Vector2(Random.Range(-20f, 20f), Random.Range(15f, 25f));
            }
            Vector2 g = lookGoal + new Vector2(turn * 25f, 0f);
            g.x = Mathf.Clamp(g.x, -80f, 80f);
            g.y = Mathf.Clamp(g.y, -25f, 30f);
            if (dead) g = new Vector2(0f, -35f);
            // Heads turn fast and settle: quick exponential chase.
            look = Vector2.Lerp(look, g, 1f - Mathf.Exp(-dt * (point > 0.4f ? 9f : 4.5f)));
            float nod = Mathf.Sin(t * 1.7f) * 0.8f;
            head.localRotation = headRest * Quaternion.Euler(-look.y + nod + flinch * 6f, look.x, -lean.y * 0.4f);
        }

        void PoseArms(float dt, float t)
        {
            // The wheel turns about the ship's forward axis by Rudder * 160 degrees: a positive rudder
            // brings the left side of the rim down and the right side up, and the hands go with it.
            float r = Mathf.Clamp(rudder, -1f, 1f) * 22f;
            float grip = Mathf.Sin(t * 0.9f) * 1.5f;
            Quaternion onWheelL = Quaternion.Euler(r + grip, 0f, 0f);
            Quaternion onWheelR = Quaternion.Euler(-r - grip, 0f, 0f);

            // Gestures that take a hand off the wheel.
            float pointW = Smooth(point * 1.6f);
            float cheerW = Smooth(cheer * 1.8f);
            float slumpW = Smooth(slump);
            // Pointing: the arm on the firing side swings out and up toward the target.
            Quaternion pointPose = Quaternion.Euler(-35f, pointSide * 70f, 0f);
            // Cheering: the right fist thrust overhead, pumping.
            Quaternion cheerPose = Quaternion.Euler(-105f + Mathf.Sin(Time.time * 9f) * 12f, 15f, 0f);
            // Slumped: arms hanging.
            Quaternion hang = Quaternion.Euler(60f, 0f, 0f);

            if (armL)
            {
                Quaternion q = onWheelL;
                if (pointSide < 0f) q = Quaternion.Slerp(q, pointPose, pointW);
                q = Quaternion.Slerp(q, hang, slumpW);
                armL.localRotation = armLRest * q;
            }
            if (armR)
            {
                Quaternion q = onWheelR;
                if (pointSide > 0f) q = Quaternion.Slerp(q, pointPose, pointW);
                q = Quaternion.Slerp(q, cheerPose, cheerW);
                q = Quaternion.Slerp(q, hang, slumpW);
                armR.localRotation = armRRest * q;
            }
        }

        static float Smooth(float x) { x = Mathf.Clamp01(x); return x * x * (3f - 2f * x); }
    }
}
