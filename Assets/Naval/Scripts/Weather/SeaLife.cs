using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Naval
{
    /// <summary>
    /// Whales and dolphins around the player's ship. Dolphins come in pods that race the ship and
    /// leap; whales cruise slowly, blow, dive with their flukes up and now and then breach in a huge
    /// splash. Purely for looks and local to each player. Added by WeatherDirector.
    /// </summary>
    public class SeaLife : MonoBehaviour
    {
        public int dolphinPods = 2;
        public Vector2Int podSize = new(3, 6);
        public int whales = 2;
        public float despawnDistance = 520f;

        class Creature
        {
            public Transform body, tail;
            public bool whale;
            public Vector3 pos;          // x/z on the sea; y is worked out each frame
            public float heading, speed, cruise;
            public float depth, depthTarget;
            public float tailPhase, nextAct, nextBlow;
            public float jumpT = -1f, jumpDur, jumpHeight, jumpEntry;
            public bool diving;
            public Pod pod;
            public Vector3 offset;       // place in the pod
        }

        class Pod { public Vector3 centre; public float heading; public float wanderT; }

        readonly List<Creature> all = new();
        readonly List<Pod> pods = new();
        Transform cam;

        static readonly Dictionary<string, Material> mats = new();
        static Material Slot(string s)
        {
            if (mats.TryGetValue(s, out var m) && m != null) return m;
            m = s switch
            {
                "whale" => ShipMaterials.Lit(new Color(0.25f, 0.31f, 0.4f), 0.45f),
                "whaleBelly" => ShipMaterials.Lit(new Color(0.8f, 0.82f, 0.8f), 0.35f),
                "dolphin" => ShipMaterials.Lit(new Color(0.42f, 0.5f, 0.6f), 0.55f),
                "dolphinBelly" => ShipMaterials.Lit(new Color(0.88f, 0.9f, 0.92f), 0.45f),
                "dark" => ShipMaterials.Lit(new Color(0.04f, 0.04f, 0.05f), 0.7f),
                _ => ShipMaterials.Lit(Color.gray),
            };
            mats[s] = m;
            return m;
        }

        void Start()
        {
            cam = Camera.main ? Camera.main.transform : null;
            for (int i = 0; i < dolphinPods; i++) pods.Add(new Pod());
            foreach (var pod in pods)
            {
                int n = Random.Range(podSize.x, podSize.y + 1);
                for (int i = 0; i < n; i++)
                {
                    var c = Make(false);
                    if (c == null) return;
                    c.pod = pod;
                    c.offset = new Vector3(Random.Range(-9f, 9f), 0f, Random.Range(-10f, 10f));
                    all.Add(c);
                }
                Respawn(pod, true);
            }
            for (int i = 0; i < whales; i++)
            {
                var c = Make(true);
                if (c == null) return;
                all.Add(c);
                RespawnWhale(c, true);
            }
        }

        Creature Make(bool whale)
        {
            var body = ShipKit.Spawn(whale ? "WhaleBody" : "DolphinBody", transform, Vector3.zero, Quaternion.identity, Vector3.one, Slot, whale ? "Whale" : "Dolphin");
            if (body == null) return null;
            body.transform.SetParent(null, true);
            Vector3 joint = whale ? new Vector3(0f, 0.25f, -5f) : new Vector3(0f, 0.08f, -1.05f);
            var tail = ShipKit.Spawn(whale ? "WhaleTail" : "DolphinTail", body.transform, joint, Quaternion.identity, Vector3.one, Slot, "Tail");
            float s = whale ? Random.Range(0.9f, 1.25f) : Random.Range(0.85f, 1.15f);
            // Longer and sleeker than the kit's chunky proportions, with bigger flukes.
            body.transform.localScale = whale ? new Vector3(s, s, s * 1.15f) : new Vector3(s * 0.8f, s * 0.8f, s * 1.15f);
            if (tail) tail.transform.localScale = Vector3.one * (whale ? 1.6f : 1.5f);
            foreach (var r in body.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = whale ? ShadowCastingMode.On : ShadowCastingMode.Off;
            return new Creature
            {
                body = body.transform, tail = tail ? tail.transform : null, whale = whale,
                cruise = whale ? Random.Range(3.5f, 5f) : Random.Range(11f, 15f),
                tailPhase = Random.value * 10f,
                nextAct = Time.time + Random.Range(1f, 5f), nextBlow = Time.time + Random.Range(2f, 6f),
                depth = whale ? -0.6f : -1.5f, depthTarget = whale ? -0.6f : -1.5f,
            };
        }

        static Transform Anchor()
        {
            var cap = Captain.Local;
            if (cap) return cap.transform;
            return Camera.main ? Camera.main.transform : null;
        }

        void Respawn(Pod pod, bool first)
        {
            var a = Anchor();
            if (a == null) return;
            Vector3 fwd = Flat(a.forward);
            float ang = Random.Range(-70f, 70f) + (first ? 0f : 0f);
            Vector3 dir = Quaternion.Euler(0f, ang, 0f) * fwd;
            pod.centre = a.position + dir * Random.Range(first ? 90f : 200f, first ? 160f : 300f);
            pod.heading = Mathf.Atan2(-dir.x, -dir.z) * Mathf.Rad2Deg + Random.Range(-30f, 30f);
            foreach (var c in all)
                if (c.pod == pod)
                {
                    c.pos = pod.centre + c.offset;
                    c.heading = pod.heading;
                    c.speed = c.cruise;
                    c.jumpT = -1f;
                }
        }

        void RespawnWhale(Creature c, bool first)
        {
            var a = Anchor();
            if (a == null) return;
            Vector3 dir = Quaternion.Euler(0f, Random.Range(-120f, 120f), 0f) * Flat(a.forward);
            c.pos = a.position + dir * Random.Range(first ? 120f : 220f, first ? 260f : 340f);
            c.heading = Random.value * 360f;
            c.speed = c.cruise;
            c.diving = false;
            c.depth = c.depthTarget = -0.6f;
            c.jumpT = -1f;
            c.nextAct = Time.time + Random.Range(12f, 22f);
        }

        static Vector3 Flat(Vector3 v) { v.y = 0f; return v.sqrMagnitude > 1e-4f ? v.normalized : Vector3.forward; }

        void Update()
        {
            var anchor = Anchor();
            if (anchor == null) return;
            float dt = Time.deltaTime;
            Vector3 ship = anchor.position;
            var shipBody = anchor.GetComponent<Rigidbody>();
            Vector3 shipVel = shipBody ? shipBody.linearVelocity : Vector3.zero;

            // Pods: if the ship is under way they come and ride alongside the bow, otherwise they wander.
            foreach (var pod in pods)
            {
                Vector3 toShip = ship - pod.centre; toShip.y = 0f;
                if (toShip.magnitude > despawnDistance) { Respawn(pod, false); continue; }
                float shipSpeed = new Vector2(shipVel.x, shipVel.z).magnitude;
                Vector3 goal;
                if (shipSpeed > 3f)
                {
                    Vector3 fwd = Flat(shipVel);
                    Vector3 side = Vector3.Cross(Vector3.up, fwd) * (Mathf.Sin(Time.time * 0.05f + pod.GetHashCode()) > 0 ? 22f : -22f);
                    goal = ship + fwd * 35f + side;
                }
                else
                {
                    pod.wanderT += dt * 0.1f;
                    goal = ship + new Vector3(Mathf.Cos(pod.wanderT), 0f, Mathf.Sin(pod.wanderT)) * 90f;
                }
                Vector3 to = goal - pod.centre; to.y = 0f;
                float want = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
                pod.heading = Mathf.MoveTowardsAngle(pod.heading, want, 25f * dt);
                float sp = Mathf.Clamp(to.magnitude * 0.25f, 6f, Mathf.Max(14f, shipSpeed * 1.2f));
                pod.centre += Quaternion.Euler(0f, pod.heading, 0f) * Vector3.forward * sp * dt;
            }

            foreach (var c in all)
            {
                if (c.whale) UpdateWhale(c, ship, dt);
                else UpdateDolphin(c, dt);
                Pose(c, dt);
            }
        }

        void UpdateDolphin(Creature c, float dt)
        {
            var pod = c.pod;
            Vector3 slot = pod.centre + Quaternion.Euler(0f, pod.heading, 0f) * c.offset;
            Vector3 to = slot - c.pos; to.y = 0f;
            float want = to.magnitude > 2f ? Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg : pod.heading;
            c.heading = Mathf.MoveTowardsAngle(c.heading, want, 90f * dt);
            c.speed = Mathf.MoveTowards(c.speed, Mathf.Clamp(to.magnitude * 0.6f + 10f, 8f, 22f), 6f * dt);
            c.pos += Quaternion.Euler(0f, c.heading, 0f) * Vector3.forward * c.speed * dt;

            if (c.jumpT < 0f && Time.time > c.nextAct)
            {
                // Leap: low porpoising hops, and now and then a big spinning-free arc.
                bool big = Random.value < 0.2f;
                c.jumpT = 0f;
                c.jumpDur = big ? 1.5f : Random.Range(0.8f, 1.1f);
                c.jumpHeight = big ? Random.Range(3f, 4.5f) : Random.Range(1.4f, 2.4f);
                c.jumpEntry = c.depth;
                c.nextAct = Time.time + c.jumpDur + Random.Range(1.2f, 4.5f);
                Splash(c, 0.35f);
            }
            else if (c.jumpT < 0f)
            {
                // Between leaps they cruise just under the surface, fins breaking the water now and then.
                if (Random.value < dt * 0.4f) c.depthTarget = Random.value < 0.5f ? -0.3f : -1.6f;
                c.depth = Mathf.MoveTowards(c.depth, c.depthTarget, 1.2f * dt);
            }
        }

        void UpdateWhale(Creature c, Vector3 ship, float dt)
        {
            Vector3 toShip = ship - c.pos; toShip.y = 0f;
            if (toShip.magnitude > despawnDistance + 80f) { RespawnWhale(c, false); return; }
            // Keep a respectful distance, but don't wander off.
            float want = c.heading;
            if (toShip.magnitude < 70f) want = Mathf.Atan2(-toShip.x, -toShip.z) * Mathf.Rad2Deg;
            else if (toShip.magnitude > 320f) want = Mathf.Atan2(toShip.x, toShip.z) * Mathf.Rad2Deg;
            c.heading = Mathf.MoveTowardsAngle(c.heading, want + Mathf.Sin(Time.time * 0.07f + c.cruise) * 20f, 6f * dt);
            c.pos += Quaternion.Euler(0f, c.heading, 0f) * Vector3.forward * c.speed * dt;

            if (c.jumpT >= 0f) return;
            if (!c.diving)
            {
                c.depth = Mathf.MoveTowards(c.depth, -0.6f, 0.8f * dt);
                if (Time.time > c.nextBlow)
                {
                    FX.Spout(SurfacePoint(c, 4.5f) + Vector3.up * 1.2f, c.body.localScale.x);
                    c.nextBlow = Time.time + Random.Range(5f, 9f);
                }
                if (Time.time > c.nextAct)
                {
                    if (Random.value < 0.3f)
                    {
                        // Breach: launch nearly straight up and crash down on its side.
                        c.jumpT = 0f;
                        c.jumpDur = 3.2f;
                        c.jumpHeight = Random.Range(8f, 11f);
                        c.jumpEntry = -9f;
                        Splash(c, 1.6f);
                    }
                    else c.diving = true;
                    c.nextAct = Time.time + Random.Range(14f, 22f);
                }
            }
            else
            {
                c.depth = Mathf.MoveTowards(c.depth, -16f, 2.2f * dt);
                if (Time.time > c.nextAct) { c.diving = false; c.nextBlow = Time.time + 1.5f; c.nextAct = Time.time + Random.Range(16f, 26f); }
            }
        }

        Vector3 SurfacePoint(Creature c, float ahead)
        {
            Vector3 p = c.pos + Quaternion.Euler(0f, c.heading, 0f) * Vector3.forward * ahead * c.body.localScale.x;
            p.y = OceanWaves.HeightAt(p);
            return p;
        }

        /// <summary>Sea life splashes softly; only some dolphin leaps make a sound at all, so a pod
        /// playing by the bow is a gentle patter rather than a constant noise.</summary>
        void Splash(Creature c, float scale)
        {
            Vector3 p = SurfacePoint(c, 0f);
            if (c.whale || Random.value < 0.35f) FX.Splash(p, scale * c.body.localScale.x, true);
            else FX.SplashSilent(p, scale * c.body.localScale.x);
        }

        void Pose(Creature c, float dt)
        {
            float sea = OceanWaves.HeightAt(c.pos);
            float y, vy;
            float pitchBias = 0f;
            if (c.jumpT >= 0f)
            {
                c.jumpT += dt;
                float s = Mathf.Clamp01(c.jumpT / c.jumpDur);
                float h = c.jumpHeight - c.jumpEntry;   // rise from the entry depth to the top
                y = c.jumpEntry + 4f * h * s * (1f - s) + (c.whale ? 0f : 0f);
                vy = 4f * h * (1f - 2f * s) / c.jumpDur;
                if (c.whale) pitchBias = Mathf.Lerp(0f, 25f, s);   // tips over as it falls
                if (s >= 1f)
                {
                    c.jumpT = -1f;
                    c.depth = c.whale ? -6f : -1.5f;
                    Splash(c, c.whale ? 2.4f : 0.45f);
                    if (c.whale) Sfx.Play(Sfx.Kind.SoftSplash, c.pos, 1f);
                }
            }
            else
            {
                y = c.depth;
                vy = (c.whale && c.diving) ? -2.2f : 0f;
            }
            c.body.position = new Vector3(c.pos.x, sea + y, c.pos.z);
            float horiz = Mathf.Max(0.5f, c.speed);
            float pitch = -Mathf.Atan2(vy, horiz) * Mathf.Rad2Deg + pitchBias;
            if (c.whale && c.jumpT >= 0f) pitch = Mathf.Lerp(-70f, 40f, Mathf.Clamp01(c.jumpT / c.jumpDur));
            float roll = c.whale && c.jumpT >= 0f ? Mathf.Lerp(0f, 80f, Mathf.Clamp01(c.jumpT / c.jumpDur - 0.3f)) : 0f;
            c.body.rotation = Quaternion.Euler(Mathf.Clamp(pitch, -75f, 75f), c.heading, roll);

            if (c.tail)
            {
                float freq = c.whale ? 1.1f : 6f, amp = c.whale ? 16f : 22f;
                if (c.whale && c.diving && c.depth < -3f) amp = 28f;
                c.tailPhase += dt * freq * (c.jumpT >= 0f ? 0.4f : 1f);
                c.tail.localRotation = Quaternion.Euler(Mathf.Sin(c.tailPhase) * amp, 0f, 0f);
            }
        }

        void OnDestroy()
        {
            foreach (var c in all) if (c.body) Destroy(c.body.gameObject);
        }
    }
}
