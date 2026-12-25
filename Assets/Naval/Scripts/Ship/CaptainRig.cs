using UnityEngine;

namespace Naval
{
    /// <summary>
    /// Procedural animation for the captain at the wheel. Three kinds of captain:
    /// <list type="bullet">
    /// <item>A skinned pirate from the asset library (realistic look): spine, neck and head are
    /// turned bone by bone, and two-bone IK puts the hands on the wheel's rim, where they turn with it.</item>
    /// <item>The Blender kit captain in four parts (body, head, two arms), turned at the joints.</item>
    /// <item>The one-piece toon captain, which gets only the body motions.</item>
    /// </list>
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

        // Skinned pirate (SetupSkeleton).
        Skeleton skel;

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
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            if (dt > 0f) Tick(dt);
        }

        /// <summary>One step of the animation (LateUpdate; also callable from editor tools).</summary>
        public void Tick(float dt)
        {
            if (body == null || ship == null) return;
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

            if (skel != null)
            {
                // Far away the captain is a few pixels: hide the heavy skinned model altogether.
                var cam = Camera.main;
                bool near = cam == null || (cam.transform.position - body.position).sqrMagnitude < skel.hideDistance * skel.hideDistance;
                if (near != skel.shown) skel.Show(near);
                if (!near || (seen && !seen.isVisible)) { Decay(dt); return; }
                AimHead(dt, t, turn, dead, skel.head, false);
                PoseSkeleton(dt, t, turn, dead);
                Decay(dt);
                return;
            }

            // When the camera can't see the captain, keep the spring going but skip the posing.
            if (seen && !seen.isVisible) { Decay(dt); return; }

            // Body: weight shifts, breathing, balance, slump.
            float breathe = Mathf.Sin(t * 1.7f);
            float shift = Mathf.Sin(t * 0.23f) * 0.6f + Mathf.Sin(t * 0.61f) * 0.4f;
            Quaternion bodyRot = Quaternion.Euler(lean.x + slump * 28f + flinch * 3f, shift * 4f - turn * 6f, lean.y + shift * 1.5f);
            body.localRotation = bodyRest * bodyRot;
            body.localPosition = bodyRestPos + new Vector3(0f, -slump * 0.25f + Mathf.Abs(leanVel.y) * -0.0004f, 0f);
            body.localScale = new Vector3(bodyRestScale.x * (1f + breathe * 0.006f), bodyRestScale.y * (1f + breathe * 0.004f), bodyRestScale.z * (1f + breathe * 0.008f));

            if (head) AimHead(dt, t, turn, dead, head, true);
            if (armL || armR) PoseArms(dt, t);
            Decay(dt);
        }

        void Decay(float dt)
        {
            point = Mathf.MoveTowards(point, 0f, dt * 0.75f);
            flinch = Mathf.MoveTowards(flinch, 0f, dt * 2.5f);
            cheer = Mathf.MoveTowards(cheer, 0f, dt * 0.45f);
        }

        void AimHead(float dt, float t, float turn, bool dead, Transform head, bool apply)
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
            if (!apply) return;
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

        // ------------------------------------------------------------------ skinned pirate

        class Arm
        {
            public Transform clavicle, upper, lower, hand;
            public Quaternion clavicleRest, upperRest, lowerRest, handRest;
            public Transform[][] fingers;      // each finger's joints, base to tip
            public Quaternion[][] fingerRest;
            public Vector3 curlAxis;           // in the hand's space: turning about it curls the fingers into the palm
            public float side;                 // -1 left, +1 right
            public float reach;                // upper + lower arm length
            // Hand over hand on the wheel: holding a spot on the rim (in the wheel's own space), or
            // moving between holds along an arc lifted off the rim.
            public bool holding = true;
            public Vector3 gripLocal;
            public float holdTime, moveFrom, moveTo, moveT;
            public bool gripped;               // gripLocal has been set
            public float Home => side * 80f;   // just above nine and three o'clock, out of the way of the head
        }

        class Skeleton
        {
            public Transform model, pelvis, neck, head;
            public Transform[] spine;
            public Quaternion pelvisRest, neckRest, headRest;
            public Quaternion[] spineRest;
            public Arm left, right;
            public Transform wheel;
            public Quaternion wheelBase;
            public float wheelRadius;
            public float lastSpinRaw, spinRate, stillTime;
            public Renderer[] renderers;
            public bool shown = true;
            public float hideDistance = 90f;

            public void Show(bool on)
            {
                shown = on;
                foreach (var r in renderers) if (r) r.enabled = on;
            }
        }

        static Transform Bone(Transform root, string name)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true)) if (t.name == name) return t;
            return null;
        }

        /// <summary>
        /// Rigs a skinned pirate (bones named like pelvis, spine_01..03, neck_01, head, clavicle_l,
        /// upperarm_l, lowerarm_l, hand_l, index_01_l...) standing in its bind pose. Moves it up to
        /// the wheel so the hands can reach the rim. Returns false if the bones aren't there.
        /// </summary>
        public bool SetupSkeleton(Transform model, Transform wheel, Quaternion wheelBase, Animator humanoid = null)
        {
            System.Func<string, Transform> find = name => Bone(model, name);
            if (humanoid && humanoid.avatar && humanoid.avatar.isHuman)
                find = name => HumanBone(humanoid, name) ?? Bone(model, name);
            var k = new Skeleton { model = model, wheel = wheel, wheelBase = wheelBase };
            k.pelvis = find("pelvis");
            k.neck = find("neck_01");
            k.head = find("head");
            var spine = new System.Collections.Generic.List<Transform>();
            foreach (var n in new[] { "spine_01", "spine_02", "spine_03" }) { var b = find(n); if (b && !spine.Contains(b)) spine.Add(b); }
            k.spine = spine.ToArray();
            k.left = MakeArm(model, "l", -1f, find);
            k.right = MakeArm(model, "r", 1f, find);
            if (k.pelvis == null || k.head == null || k.neck == null || k.left == null || k.right == null || k.spine.Length == 0) return false;
            k.pelvisRest = k.pelvis.localRotation; k.neckRest = k.neck.localRotation; k.headRest = k.head.localRotation;
            k.spineRest = System.Array.ConvertAll(k.spine, b => b.localRotation);
            k.renderers = model.GetComponentsInChildren<Renderer>(true);

            // The rim's radius, from the wheel's mesh (it spins about its local Y).
            k.wheelRadius = 0.5f;
            var mf = wheel ? wheel.GetComponent<MeshFilter>() : null;
            if (mf && mf.sharedMesh)
            {
                Vector3 e = Vector3.Scale(mf.sharedMesh.bounds.extents, wheel.localScale);
                k.wheelRadius = Mathf.Max(e.x, e.z) * 0.74f;
            }

            // Stand close enough to the wheel to hold it with the elbows a little bent.
            if (wheel)
            {
                Transform me = transform;
                Vector3 shoulders = me.InverseTransformPoint((k.left.upper.position + k.right.upper.position) * 0.5f);
                Vector3 hub = me.InverseTransformPoint(wheel.position);
                float reach = (k.left.reach + k.right.reach) * 0.5f;
                float want = reach * 0.68f;
                model.localPosition += new Vector3(0f, 0f, (hub.z - want) - shoulders.z);
            }

            skel = k;
            body = model;
            bodyRest = model.localRotation; bodyRestPos = model.localPosition; bodyRestScale = model.localScale;
            head = armL = armR = null;
            // The head mesh tells whether the captain is on screen.
            seen = null;
            foreach (var r in k.renderers) if (r.name.Contains("Head")) { seen = r; break; }
            if (seen == null && k.renderers.Length > 0) seen = k.renderers[0];
            return true;
        }

        /// <summary>The bones named as in the Pirate Customized rig, found through a humanoid avatar instead.</summary>
        static Transform HumanBone(Animator an, string name)
        {
            bool left = name.EndsWith("_l");
            string n = name.Length > 2 && (name.EndsWith("_l") || name.EndsWith("_r")) ? name.Substring(0, name.Length - 2) : name;
            HumanBodyBones? b = n switch
            {
                "pelvis" => HumanBodyBones.Hips,
                "spine_01" => HumanBodyBones.Spine,
                "spine_02" => HumanBodyBones.Chest,
                "spine_03" => HumanBodyBones.UpperChest,
                "neck_01" => HumanBodyBones.Neck,
                "head" => HumanBodyBones.Head,
                "clavicle" => left ? HumanBodyBones.LeftShoulder : HumanBodyBones.RightShoulder,
                "upperarm" => left ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm,
                "lowerarm" => left ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm,
                "hand" => left ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand,
                _ => null,
            };
            if (b == null)
            {
                // Fingers: index_01_l -> LeftIndexProximal, _02 Intermediate, _03 Distal.
                string[] parts = n.Split('_');
                if (parts.Length == 2)
                {
                    string finger = char.ToUpper(parts[0][0]) + parts[0].Substring(1);
                    string joint = parts[1] == "01" ? "Proximal" : parts[1] == "02" ? "Intermediate" : "Distal";
                    if (System.Enum.TryParse((left ? "Left" : "Right") + finger + joint, out HumanBodyBones fb)) b = fb;
                }
            }
            return b.HasValue ? an.GetBoneTransform(b.Value) : null;
        }

        static Arm MakeArm(Transform model, string s, float side, System.Func<string, Transform> find)
        {
            var a = new Arm
            {
                clavicle = find("clavicle_" + s),
                upper = find("upperarm_" + s),
                lower = find("lowerarm_" + s),
                hand = find("hand_" + s),
                side = side,
            };
            if (a.upper == null || a.lower == null || a.hand == null) return null;
            a.clavicleRest = a.clavicle ? a.clavicle.localRotation : Quaternion.identity;
            a.upperRest = a.upper.localRotation; a.lowerRest = a.lower.localRotation; a.handRest = a.hand.localRotation;
            a.reach = Vector3.Distance(a.upper.position, a.lower.position) + Vector3.Distance(a.lower.position, a.hand.position);

            var names = new[] { "index", "middle", "ring", "pinky", "thumb" };
            var chains = new System.Collections.Generic.List<Transform[]>();
            foreach (var n in names)
            {
                var j = new[] { find(n + "_01_" + s), find(n + "_02_" + s), find(n + "_03_" + s) };
                if (j[0] != null && j[1] != null && j[2] != null) chains.Add(j);
            }
            a.fingers = chains.ToArray();
            a.fingerRest = System.Array.ConvertAll(a.fingers, c => System.Array.ConvertAll(c, b => b.localRotation));

            // Bind pose: arms out, palms down. Curling turns the fingers toward the palm (down).
            var index = find("middle_01_" + s) ?? (a.fingers.Length > 0 ? a.fingers[0][0] : null);
            Vector3 fingerDir = index ? (index.position - a.hand.position).normalized : (a.hand.position - a.lower.position).normalized;
            Vector3 palm = model.TransformDirection(Vector3.down);
            Vector3 axis = Vector3.Cross(fingerDir, palm).normalized;
            // Pick the sense that brings the fingertips toward the palm.
            if (Vector3.Dot(Quaternion.AngleAxis(10f, axis) * fingerDir, palm) < 0f) axis = -axis;
            a.curlAxis = Quaternion.Inverse(a.hand.rotation) * axis;
            return a;
        }

        void PoseSkeleton(float dt, float t, float turn, bool dead)
        {
            var k = skel;
            Transform me = transform;
            Vector3 right = me.right, up = me.up, fwd = me.forward;

            // Back to the bind pose, then build the pose up from the hips.
            k.pelvis.localRotation = k.pelvisRest;
            for (int i = 0; i < k.spine.Length; i++) k.spine[i].localRotation = k.spineRest[i];
            k.neck.localRotation = k.neckRest; k.head.localRotation = k.headRest;
            ResetArm(k.left); ResetArm(k.right);

            // Whole body: balance on the rolling deck and staggers, about the feet.
            float shift = Mathf.Sin(t * 0.23f) * 0.6f + Mathf.Sin(t * 0.61f) * 0.4f;
            k.model.localRotation = bodyRest * Quaternion.Euler(lean.x * 0.7f, 0f, lean.y * 0.7f);
            k.model.localPosition = bodyRestPos + new Vector3(0f, -slump * 0.18f, 0f);

            // Hips sway with the weight shifts; the spine leans toward the wheel, breathes, slumps.
            Turn(k.pelvis, up, shift * 4f - turn * 5f);
            Turn(k.pelvis, fwd, -shift * 1.5f);
            float breathe = Mathf.Sin(t * 1.7f);
            float bend = 7f + slump * 30f + flinch * 6f + lean.x * 0.3f;
            for (int i = 0; i < k.spine.Length; i++)
            {
                Turn(k.spine[i], right, bend / 3f + (i == 2 ? -breathe * 1.2f : 0f));
                Turn(k.spine[i], fwd, (lean.y * 0.3f + turn * 3f) / 3f);
                Turn(k.spine[i], up, -turn * 3f);
            }

            // Head and neck share the look.
            float nod = Mathf.Sin(t * 1.7f) * 0.8f;
            Turn(k.neck, up, look.x * 0.4f);
            Turn(k.neck, right, (-look.y + nod) * 0.4f);
            Turn(k.head, up, look.x * 0.6f);
            Turn(k.head, right, (-look.y + nod) * 0.6f + flinch * 8f);

            // Hands: on the wheel, or off it for a gesture.
            if (k.wheel)
            {
                float raw = (Quaternion.Inverse(k.wheelBase) * k.wheel.localRotation).eulerAngles.y;
                float d = Mathf.DeltaAngle(k.lastSpinRaw, raw);
                k.lastSpinRaw = raw;
                k.spinRate = Mathf.Lerp(k.spinRate, d / Mathf.Max(dt, 1e-4f), 1f - Mathf.Exp(-dt * 10f));
                k.stillTime = Mathf.Abs(k.spinRate) < 5f ? k.stillTime + dt : 0f;
            }
            Vector3 gl = WheelHand(k, k.left, k.right, dt, out float curlL);
            Vector3 gr = WheelHand(k, k.right, k.left, dt, out float curlR);
            PoseArm(k, k.left, gl, curlL);
            PoseArm(k, k.right, gr, curlR);
        }

        const float RegripAt = 38f;    // a hand lets go this far from home, if the other is holding
        const float MaxReach = 65f;    // and never rides further: past this it slides along the rim
        const float RegripTime = 0.3f;

        /// <summary>
        /// Hand over hand: a hand holds its spot on the rim and turns with the wheel; once it has been
        /// carried <see cref="RegripAt"/> degrees from home (and the other hand holds), it lets go and
        /// reaches back past home to take a new hold, so the wheel can spin on as long as it likes
        /// while the arms stay in comfortable reach. With the wheel still, hands drift back home.
        /// </summary>
        Vector3 WheelHand(Skeleton k, Arm a, Arm other, float dt, out float curl)
        {
            curl = 1f;
            if (k.wheel == null) return transform.TransformPoint(new Vector3(a.side * 0.25f, 1.2f, 0.5f));
            if (!a.gripped) { a.gripLocal = k.wheel.InverseTransformPoint(RimPoint(k, a.Home)); a.gripped = true; a.holding = true; }

            if (a.holding)
            {
                a.holdTime += dt;
                float ang = RimAngle(k, k.wheel.TransformPoint(a.gripLocal));
                float off = Mathf.DeltaAngle(a.Home, ang);
                bool otherSteady = other.holding && other.holdTime > 0.08f;
                bool settle = k.stillTime > 0.8f && Mathf.Abs(off) > 12f;
                if (otherSteady && (Mathf.Abs(off) > RegripAt || settle))
                {
                    // Let go; reach back past home, against the turn, to ride it again.
                    a.holding = false;
                    a.moveFrom = ang;
                    a.moveTo = settle ? a.Home : a.Home - Mathf.Sign(off) * 25f;
                    a.moveT = 0f;
                }
                else if (Mathf.Abs(off) > MaxReach)
                {
                    ang = a.Home + Mathf.Sign(off) * MaxReach;
                    a.gripLocal = k.wheel.InverseTransformPoint(RimPoint(k, ang));
                }
                if (a.holding) return k.wheel.TransformPoint(a.gripLocal);
            }

            a.moveT += dt / RegripTime;
            float s = Smooth(a.moveT);
            float at = a.moveFrom + Mathf.DeltaAngle(a.moveFrom, a.moveTo) * s;
            Vector3 p = RimPoint(k, at);
            // Lift the hand off the rim, toward the body, on the way.
            float lift = Mathf.Sin(Mathf.Clamp01(a.moveT) * Mathf.PI);
            Vector3 toShoulder = (a.upper.position - p).normalized;
            p += toShoulder * lift * 0.12f + transform.up * lift * 0.04f;
            curl = Mathf.Lerp(1f, 0.25f, lift);
            if (a.moveT >= 1f)
            {
                a.holding = true;
                a.holdTime = 0f;
                a.gripLocal = k.wheel.InverseTransformPoint(RimPoint(k, a.moveTo));
            }
            return p;
        }

        /// <summary>A point on the rim, <paramref name="deg"/> degrees from the top toward the captain's right, in the wheel's unturned frame.</summary>
        static Vector3 RimPoint(Skeleton k, float deg)
        {
            float r = deg * Mathf.Deg2Rad;
            // The wheel spins about its local Y; local +X is the captain's right and -Z is up.
            Vector3 local = new Vector3(Mathf.Sin(r), 0f, -Mathf.Cos(r)) * k.wheelRadius;
            var parent = k.wheel.parent;
            Vector3 p = k.wheel.localPosition + k.wheelBase * local;
            return parent ? parent.TransformPoint(p) : p;
        }

        /// <summary>Where a world point sits around the rim, as <see cref="RimPoint"/> measures it.</summary>
        static float RimAngle(Skeleton k, Vector3 world)
        {
            var parent = k.wheel.parent;
            Vector3 p = parent ? parent.InverseTransformPoint(world) : world;
            Vector3 local = Quaternion.Inverse(k.wheelBase) * (p - k.wheel.localPosition);
            return Mathf.Atan2(local.x, -local.z) * Mathf.Rad2Deg;
        }

        void PoseArm(Skeleton k, Arm a, Vector3 grip, float gripCurl)
        {
            Transform me = transform;
            Vector3 right = me.right, up = me.up, fwd = me.forward;
            Vector3 shoulder = a.upper.position;

            float pointW = a.side == pointSide ? Smooth(point * 1.6f) : 0f;
            float cheerW = a.side > 0f ? Smooth(cheer * 1.8f) : 0f;
            float slumpW = Smooth(slump);

            // The wrist sits a hand's width short of the hold.
            Vector3 target = grip - (grip - shoulder).normalized * 0.08f;
            Vector3 pole = shoulder - up * 0.45f + right * a.side * 0.4f - fwd * 0.2f;
            float curl = gripCurl;

            Vector3 pointAt = shoulder + right * a.side * a.reach * 0.85f + up * a.reach * 0.35f + fwd * a.reach * 0.3f;
            target = Vector3.Lerp(target, pointAt, pointW);
            curl = Mathf.Lerp(curl, 0.15f, pointW);

            Vector3 fist = shoulder + up * (a.reach * 0.92f + Mathf.Sin(Time.time * 9f) * 0.05f) + fwd * 0.12f + right * a.side * 0.1f;
            target = Vector3.Lerp(target, fist, cheerW);
            pole = Vector3.Lerp(pole, shoulder + right * a.side * 0.5f + fwd * 0.3f, cheerW);

            Vector3 hang = shoulder - up * a.reach * 0.95f + right * a.side * 0.12f + fwd * 0.1f;
            target = Vector3.Lerp(target, hang, slumpW);
            curl = Mathf.Lerp(curl, 0.35f, slumpW);

            // Shrug the clavicle a little toward a raised hand.
            if (a.clavicle) Turn(a.clavicle, fwd, -a.side * 12f * Mathf.Max(cheerW, pointW * 0.5f));

            // Never lock the arm straight: past 93% of its length the hand falls a little short
            // instead, keeping a bend in the elbow (a straight arm reads as a dislocated shoulder).
            Vector3 reachVec = target - shoulder;
            if (reachVec.magnitude > a.reach * 0.93f) target = shoulder + reachVec.normalized * a.reach * 0.93f;

            AimBone(a.upper, a.lower, target);
            SolveTwoBone(a.upper, a.lower, a.hand, target, pole);
            // The hand carries on the line of the forearm; the fingers close on the rim.
            Quaternion handFrame = a.hand.rotation;
            Vector3 axis = handFrame * a.curlAxis;
            for (int f = 0; f < a.fingers.Length; f++)
            {
                bool thumb = f == a.fingers.Length - 1 && a.fingers[f][0].name.ToLowerInvariant().Contains("thumb");
                float c = curl * (thumb ? 25f : 55f);
                foreach (var j in a.fingers[f]) j.rotation = Quaternion.AngleAxis(c, axis) * j.rotation;
            }
        }

        static void ResetArm(Arm a)
        {
            if (a.clavicle) a.clavicle.localRotation = a.clavicleRest;
            a.upper.localRotation = a.upperRest; a.lower.localRotation = a.lowerRest; a.hand.localRotation = a.handRest;
            for (int f = 0; f < a.fingers.Length; f++)
                for (int j = 0; j < a.fingers[f].Length; j++) a.fingers[f][j].localRotation = a.fingerRest[f][j];
        }

        /// <summary>Turns a bone about a world axis, whatever its own axes are.</summary>
        static void Turn(Transform b, Vector3 worldAxis, float degrees)
        {
            if (Mathf.Abs(degrees) > 0.001f) b.rotation = Quaternion.AngleAxis(degrees, worldAxis) * b.rotation;
        }

        /// <summary>Swings <paramref name="b"/> so its child points at <paramref name="target"/>.</summary>
        static void AimBone(Transform b, Transform child, Vector3 target)
        {
            Vector3 from = child.position - b.position, to = target - b.position;
            if (from.sqrMagnitude < 1e-6f || to.sqrMagnitude < 1e-6f) return;
            b.rotation = Quaternion.FromToRotation(from, to) * b.rotation;
        }

        /// <summary>
        /// Two-bone IK: bends the upper and lower arm so the hand reaches <paramref name="target"/>,
        /// with the elbow toward <paramref name="pole"/>. Uses the law of cosines on the bone lengths.
        /// </summary>
        static void SolveTwoBone(Transform a, Transform b, Transform c, Vector3 target, Vector3 pole)
        {
            Vector3 pa = a.position, pb = b.position, pc = c.position;
            float lab = (pb - pa).magnitude, lcb = (pb - pc).magnitude;
            float lat = Mathf.Clamp((target - pa).magnitude, 0.01f, lab + lcb - 0.001f);

            float ac_ab0 = Angle(pc - pa, pb - pa);
            float ba_bc0 = Angle(pa - pb, pc - pb);
            float ac_at0 = Angle(pc - pa, target - pa);
            float ac_ab1 = Mathf.Acos(Mathf.Clamp((lcb * lcb - lab * lab - lat * lat) / (-2f * lab * lat), -1f, 1f));
            float ba_bc1 = Mathf.Acos(Mathf.Clamp((lat * lat - lab * lab - lcb * lcb) / (-2f * lab * lcb), -1f, 1f));

            Vector3 axis0 = Vector3.Cross(pc - pa, pole - pa);
            if (axis0.sqrMagnitude < 1e-8f) axis0 = Vector3.Cross(pc - pa, Vector3.up);
            axis0.Normalize();
            Vector3 axis1 = Vector3.Cross(pc - pa, target - pa);
            axis1 = axis1.sqrMagnitude < 1e-8f ? axis0 : axis1.normalized;

            a.rotation = Quaternion.AngleAxis((ac_ab1 - ac_ab0) * Mathf.Rad2Deg, axis0) * a.rotation;
            b.rotation = Quaternion.AngleAxis((ba_bc1 - ba_bc0) * Mathf.Rad2Deg, axis0) * b.rotation;
            a.rotation = Quaternion.AngleAxis(ac_at0 * Mathf.Rad2Deg, axis1) * a.rotation;
        }

        static float Angle(Vector3 u, Vector3 v)
        {
            float d = u.magnitude * v.magnitude;
            return d < 1e-8f ? 0f : Mathf.Acos(Mathf.Clamp(Vector3.Dot(u, v) / d, -1f, 1f));
        }
    }
}
