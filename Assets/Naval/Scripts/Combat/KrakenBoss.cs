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
        const byte EvStrike = 1, EvInk = 2, EvGrab = 3;
        /// <summary>The grab (playtest 10): four tentacles round the hull drag the ship down, then let it go.</summary>
        const float GrabHold = 4f, GrabDamage = 45f, GrabDps = 22f, GrabChance = 0.35f;
        const float StrikeReach = 170f, SlamDamage = 95f, HoldTime = 3f;
        const float TelegraphTime = 1.4f, RiseTime = 0.7f, SinkTime = 1.1f;
        /// <summary>Rest after an attack has fully finished (tentacle gone) before the next warning starts,
        /// so a released ship has room to sail away. Attacks used to be timed from their start and chained.</summary>
        const float StrikeCooldown = 3.5f;
        const float StrikeLasts = TelegraphTime + RiseTime + HoldTime + SinkTime;
        const float GrabLasts = TelegraphTime + RiseTime + GrabHold + SinkTime + 0.36f;   // + the staggered rise of the 4 arms
        const int TentacleSegments = 12;

        Health health;
        Rigidbody rb;
        ShipBuoyancy buoy;
        ShipBuilder builder;
        EnemyShipAI ai;
        Transform rig, head;
        bool hidden;
        float nextStrike, inkedUntil, lastInkAt = 1f;
        Material skin, belly, sucker, armour, bone, glow, dark;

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
            public bool grab, primary, released;
            public Vector3 offset;          // grab: where round the hull, in the ship's own frame
            public float hold = HoldTime;
            public Telegraph mark;
        }

        struct Grab { public Health h; public float until, nextTick, startY, born; }
        readonly List<Grab> grabs = new();   // host: ships held in a grab, hurt and (navy ships) pulled down
        static float pulledUntil, pulledFrom = float.NaN, pulledBorn;   // our own ship is dragged under until then, from this height
        readonly List<Strike> strikes = new();
        static float heldUntil;   // our own ship is held by a tentacle until then

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { heldUntil = 0f; pulledUntil = 0f; pulledFrom = float.NaN; }

        const float PullDepth = 5f;   // how far under a grabbed ship is dragged

        /// <summary>How high a ship floats above the sea right now, kept to a sane range (a wave crest or a bounce isn't its float).</summary>
        static float FloatHeight(Transform t) => Mathf.Clamp(t.position.y - OceanWaves.HeightAt(t.position), -1.5f, 0.5f);

        /// <summary>Drag a held ship down to PullDepth below its float line, easing in over a second.</summary>
        static void DragUnder(Rigidbody b, float floatHeight, float born)
        {
            float t = Mathf.Clamp01((Time.time - born) / 1.2f);
            float sea = OceanWaves.HeightAt(b.position);
            float targetY = sea + floatHeight - PullDepth * t * t * (3f - 2f * t);
            // Never 5 m under the sea: ShipAbility.Protected treats anything deeper as diving and immune, so the
            // victim would become unhurtable, by the kraken's own grip too.
            targetY = Mathf.Max(targetY, sea - 4.5f);
            var v = b.linearVelocity;
            v.y = Mathf.Clamp((targetY - b.position.y) * 3f, -5f, 2f);
            b.linearVelocity = v;
        }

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
            if (rig)
            {
                // The merged detail meshes are made for this kraken alone.
                foreach (var mf in rig.GetComponentsInChildren<MeshFilter>(true))
                    if (mf.sharedMesh && mf.sharedMesh.name == DetailName) Destroy(mf.sharedMesh);
                Destroy(rig.gameObject);
            }
            foreach (var s in strikes) if (s.root) Destroy(s.root.gameObject);
            if (tentacleDetail != null) foreach (var m in tentacleDetail) if (m) Destroy(m);
        }

        // ---------- the model ----------

        const string DetailName = "Kraken Detail";
        /// <summary>The kraken's red, shared with the arms Kraken's Pact calls up.</summary>
        public static readonly Color SkinRed = new(0.66f, 0.075f, 0.065f);

        /// <summary>
        /// A blood-red, armoured deep-sea horror (red so it stands out from the sea and the dark hulls): a crimson hood plated with overlapping scutes and bristling with
        /// spines, a crown of spikes at its tip, a heavy V of brow over clusters of burning yellow eyes, a hooked
        /// bone beak with fangs and a beard of small face tentacles, faint ember light running in streaks over its
        /// skin, and thick arms with rows of suckers and spines. The hood's details are merged into one mesh on
        /// the head; each arm segment carries its own (turned along the arm in LateUpdate).
        /// </summary>
        void BuildKraken()
        {
            skin = ShipMaterials.Lit(SkinRed, 0.55f);
            belly = ShipMaterials.Lit(new Color(0.86f, 0.4f, 0.29f), 0.4f);
            sucker = ShipMaterials.Lit(new Color(0.96f, 0.76f, 0.62f), 0.35f);
            armour = ShipMaterials.Lit(new Color(0.42f, 0.045f, 0.06f), 0.6f);
            bone = ShipMaterials.Lit(new Color(0.9f, 0.78f, 0.6f), 0.3f);
            glow = ShipMaterials.Emissive(new Color(1f, 0.5f, 0.12f), 1.6f);
            dark = ShipMaterials.Lit(new Color(0.05f, 0.015f, 0.02f), 0.7f);
            var eyeGlow = ShipMaterials.Emissive(new Color(1f, 0.72f, 0.1f), 2.6f);
            var beak = ShipMaterials.Lit(new Color(0.2f, 0.15f, 0.14f), 0.6f);
            var face = ShipMaterials.Lit(new Color(0.74f, 0.17f, 0.14f), 0.45f);

            rig = new GameObject("Kraken").transform;
            head = BossEvents.Empty(rig, "Head", Vector3.zero);
            // The mantle: one long tapering hood that rises out of the water and leans back.
            var mantle = new List<Transform>();
            Vector3[] spinePts = { new(0f, -2f, 3f), new(0f, 5f, 0f), new(0f, 11f, -4f), new(0f, 16f, -8.5f), new(0f, 20f, -12.5f), new(0f, 23f, -16f), new(0f, 25f, -19f) };
            float[] mr = { 8.6f, 9f, 8.4f, 7f, 5.2f, 3.2f, 1.3f };
            for (int i = 0; i < spinePts.Length; i++) mantle.Add(BossEvents.Empty(head, "Mantle " + i, spinePts[i]));
            SerpentBody.Create(head, mantle, mr, skin, belly);

            var rnd = new System.Random(3);
            float Rr(float a, float b) => a + (b - a) * (float)rnd.NextDouble();
            // A point on the hood at t along its spine (0 at the waterline, 6 at the tip), deg round it
            // (90 faces forward, 270 is the back, 0 the right side); n is outward, axis runs up the hood.
            Vector3 Hood(float t, float deg, float lift, out Vector3 n, out Vector3 axis)
            {
                int last = spinePts.Length - 1;
                t = Mathf.Clamp(t, 0f, last);
                int i = Mathf.Min((int)t, last - 1);
                float f = t - i;
                Vector3 c = Vector3.Lerp(spinePts[i], spinePts[i + 1], f);
                float r = Mathf.Lerp(mr[i], mr[i + 1], f);
                int j = Mathf.RoundToInt(t);
                Vector3 fw = (spinePts[Mathf.Max(0, j - 1)] - spinePts[Mathf.Min(last, j + 1)]).normalized;
                Vector3 right = Vector3.Cross(Vector3.up, fw).normalized, up = Vector3.Cross(fw, right);
                float a = deg * Mathf.Deg2Rad, ca = Mathf.Cos(a), sa = Mathf.Sin(a);
                n = (right * (ca / r) + up * (sa / (0.88f * r))).normalized;
                axis = -fw;
                return c + right * ca * r + up * sa * r * 0.88f + n * lift;
            }
            float Mirror(float deg, float s) => s > 0f ? deg : 180f - deg;
            var k = new MeshKit();

            // Overlapping armour scutes over the back and sides of the hood.
            for (int row = 0; row < 5; row++)
            {
                float t = 1.1f + row * 0.85f;
                for (int c = 0; c < 8; c++)
                {
                    float deg = c * 45f + (row % 2) * 22.5f;
                    if (t < 2.2f && deg > 20f && deg < 160f) continue;   // leave the face clear
                    var p = Hood(t, deg, 0.15f, out var n, out var ax);
                    float sz = Mathf.Lerp(mr[Mathf.Min((int)t, 5)], mr[Mathf.Min((int)t + 1, 6)], t - (int)t) / 7f;
                    var fwd = (ax - Vector3.Dot(ax, n) * n).normalized;
                    k.Blob(armour, p, new Vector3(4.6f, 1.3f, 4.8f) * sz, Quaternion.LookRotation(fwd, n), 2.6f, 0.55f, 0.7f, true);
                    // A hooked thorn on each scute, raking back up the hood.
                    k.Cone(bone, p + n * 0.3f * sz, p + (n * 1.5f + fwd * 1.3f) * sz, 0.38f * sz, 5);
                }
            }
            // Spines: a jagged crest down the back, smaller rows beside it, a crown at the tip and side spikes.
            for (float t = 0.8f; t <= 5.4f; t += 0.55f)
            {
                float sz = Mathf.Clamp(1.2f - t * 0.1f, 0.6f, 1.2f);
                var p = Hood(t, 270f, -0.3f, out var n, out var ax);
                k.Cone(bone, p, p + (n * 2.6f + ax * 1.8f) * sz, 0.75f * sz);
                foreach (float s in new[] { -1f, 1f })
                {
                    if (t > 4.6f) continue;
                    p = Hood(t + 0.25f, Mirror(225f, -s), -0.2f, out n, out ax);
                    k.Cone(bone, p, p + (n * 1.7f + ax * 1.2f) * sz, 0.5f * sz);
                }
            }
            for (int i = 0; i < 7; i++)
            {
                float deg = i / 7f * 360f;
                var p = Hood(5.6f, deg, -0.2f, out var n, out var ax);
                k.Cone(bone, p, p + n * 2.6f + ax * 2.4f, 0.55f);
            }
            k.Cone(bone, spinePts[6], spinePts[6] + new Vector3(0f, 3.4f, -2.6f), 0.9f);
            foreach (float s in new[] { -1f, 1f })
                for (int i = 0; i < 4; i++)
                {
                    float t = 0.5f + i * 0.55f;
                    var p = Hood(t, Mirror(i % 2 == 0 ? 8f : 335f, s), -0.2f, out var n, out var ax);
                    k.Cone(bone, p, p + n * (3.4f - i * 0.4f) + ax * 2.2f, 0.65f - i * 0.06f);
                }
            // Faint ember light in broken streaks over the skin.
            for (int i = 0; i < 16; i++)
            {
                float t0 = Rr(0.5f, 4.6f), deg = Rr(150f, 390f);
                if (deg > 360f) deg -= 360f;
                var pts = new Vector3[5];
                for (int q = 0; q < pts.Length; q++) pts[q] = Hood(t0 + q * 0.13f, deg + Mathf.Sin(q * 1.9f + i) * 4f, 0.08f, out _, out _);
                k.Tube(glow, pts, f => 0.2f * (0.3f + 0.7f * Mathf.Sin(f * Mathf.PI)), 4);
            }

            // The face: a heavy V of armoured brow over clusters of burning eyes.
            foreach (float s in new[] { -1f, 1f })
            {
                var p = Hood(1.45f, Mirror(70f, s), 0.5f, out var n, out var ax);
                var rot = Quaternion.LookRotation(n, ax) * Quaternion.Euler(0f, 0f, s * 28f);
                k.Blob(armour, p, new Vector3(6.4f, 2f, 3.2f), rot, 2.6f, 1f, 1f);
                k.Cone(bone, p + rot * new Vector3(2.2f, 0.3f, 0f), p + rot * new Vector3(3.6f, 1.6f, -1.2f) + ax * 0.8f, 0.5f);
                (float t, float deg, float size)[] eyes = { (1.15f, 62f, 1.9f), (1.4f, 42f, 1.15f), (1.75f, 28f, 0.8f), (0.85f, 44f, 0.7f) };
                foreach (var e in eyes)
                {
                    var ep = Hood(e.t, Mirror(e.deg, s), 0f, out var en, out var eax);
                    var er = Quaternion.LookRotation(en, eax);
                    k.Blob(dark, ep, new Vector3(1.4f, 1.05f, 0.9f) * e.size, er, 2.2f, 1f, 1f, true);
                    k.Blob(eyeGlow, ep + en * 0.22f * e.size, new Vector3(1.05f, 0.72f, 0.7f) * e.size, er, 2.2f, 1f, 1f, true);
                    k.Blob(dark, ep + en * 0.48f * e.size, new Vector3(0.14f, 0.62f, 0.3f) * e.size, er, 2f, 1f, 1f, true);
                }
            }
            // A ridged nose plate running down between the eyes to the beak.
            {
                var p = Hood(1.05f, 90f, 0.2f, out var n, out var ax);
                k.Blob(armour, p, new Vector3(1.9f, 1f, 5.2f), Quaternion.LookRotation(-ax, n), 2.4f, 0.55f, 0.7f, true);
            }
            // A hooked bone beak with fangs, low on the face.
            Vector3 mouth = new(0f, 5f, 8.5f);
            k.Blob(dark, mouth + new Vector3(0f, -0.3f, 0f), new Vector3(3.2f, 2.6f, 1.8f), Quaternion.identity, 2.2f, 1f, 1f, true);
            k.Horn(beak, mouth + new Vector3(0f, 0.7f, -0.2f), mouth + new Vector3(0f, 0.8f, 2.2f), mouth + new Vector3(0f, -1.5f, 2.1f), 1.05f, 8, 8);
            k.Horn(beak, mouth + new Vector3(0f, -0.9f, -0.1f), mouth + new Vector3(0f, -1.4f, 1.4f), mouth + new Vector3(0f, -0.5f, 1.7f), 0.7f, 7, 6);
            foreach (float s in new[] { -1f, 1f })
                k.Horn(beak, mouth + new Vector3(s * 1.2f, 0.2f, 0.4f), mouth + new Vector3(s * 1.3f, -1f, 1.1f), mouth + new Vector3(s * 0.9f, -2.4f, 1.3f), 0.32f, 6, 5);
            // A beard of small tentacles round the beak, curling down into the sea.
            float[] beard = { 150f, 185f, 215f, 245f, 295f, 325f, 355f, 30f };
            for (int i = 0; i < beard.Length; i++)
            {
                float a = beard[i] * Mathf.Deg2Rad, cx = Mathf.Cos(a);
                var root = mouth + new Vector3(cx * 2f, Mathf.Sin(a) * 1.4f, -0.3f);
                var bend = root + new Vector3(cx * 1.3f, -1.8f, 1.6f);
                var tip = root + new Vector3(cx * 2.3f + (i % 2 == 0 ? 0.7f : -0.7f), -4.4f, 0.6f);
                var curl = tip + new Vector3(cx * 0.6f, 0.7f, 0.6f);
                var pts = new List<Vector3>(ShipOrnaments.Bez(root, bend, Vector3.Lerp(bend, tip, 0.5f) + new Vector3(0f, 0f, 0.5f), tip, 8));
                pts.Add(curl);
                k.Tube(face, pts, f => Mathf.Lerp(0.5f, 0.06f, f), 6);
            }
            k.Build(head, DetailName);

            // Eight idle arms around the head, half in the water.
            for (int i = 0; i < 8; i++)
            {
                float a = (i + 0.5f) / 8f * Mathf.PI * 2f;
                var arm = new Arm { phase = i * 1.3f, side = a };
                var root = BossEvents.Empty(rig, "Arm " + i, Vector3.zero);
                for (int s = 0; s < 9; s++) arm.segs.Add(BossEvents.Empty(root, "Seg " + s, Vector3.zero));
                var radii = new float[arm.segs.Count];
                for (int s = 0; s < radii.Length; s++) radii[s] = Mathf.Lerp(2.1f, 0.3f, s / (radii.Length - 1f));
                SerpentBody.Create(root, arm.segs, radii, skin, belly);
                for (int s = 0; s < arm.segs.Count; s++)
                {
                    ArmDetail(k, radii[s], s, arm.segs.Count, false, 2.6f);
                    k.Build(arm.segs[s], DetailName);
                }
                arms.Add(arm);
            }
        }

        /// <summary>
        /// Suckers, glowing streaks and spines for one arm segment, in the segment's own space: z runs along the
        /// arm towards the tip, y is its top (see <see cref="OrientChain"/>), so the suckers sit underneath.
        /// </summary>
        void ArmDetail(MeshKit k, float r, int seg, int count, bool hero, float spacing)
        {
            float rh = r * 0.88f;
            // Two staggered rows of suckers on the underside (a hero tentacle gets both rows at every step).
            if (seg > 0 && seg < count - 1)
                foreach (float s in new[] { -1f, 1f })
                {
                    float phi = s * (hero ? 42f : 55f) * Mathf.Deg2Rad;
                    for (int j = 0; j < (hero ? 2 : 1); j++)
                    {
                        float dz = hero ? (j - 0.5f) * spacing * 0.5f + s * 0.15f : s * spacing * 0.25f;
                        var n = new Vector3(Mathf.Sin(phi) / r, -Mathf.Cos(phi) / rh, 0f).normalized;
                        var p = new Vector3(Mathf.Sin(phi) * r, -Mathf.Cos(phi) * rh, dz);
                        float rs = r * (hero ? 0.27f : 0.32f);
                        k.Tube(sucker, new[] { p - n * r * 0.12f, p + n * r * 0.2f }, f => Mathf.Lerp(rs, rs * 0.72f, f), 6);
                        if (hero) k.Tube(dark, new[] { p + n * r * 0.16f, p + n * r * 0.23f }, rs * 0.38f, rs * 0.38f, 5);
                    }
                }
            // A broken streak of ember light along the top, another down the outer flank.
            if (seg < count - 1)
            {
                float x = (seg % 2 == 0 ? 0.2f : -0.25f) * r;
                var pts = new[] { new Vector3(x, rh * 0.98f, -spacing * 0.4f), new Vector3(x * 0.4f, rh * 1.02f, 0f), new Vector3(-x * 0.3f, rh * 0.98f, spacing * 0.35f) };
                k.Tube(glow, pts, f => r * 0.11f * (0.35f + 0.65f * Mathf.Sin(f * Mathf.PI)), 4);
                if (seg % 2 == 1 || hero)
                {
                    float s = seg % 4 < 2 ? 1f : -1f;
                    var q = new[] { new Vector3(s * r * 0.98f, rh * 0.2f, -spacing * 0.3f), new Vector3(s * r * 1.01f, 0f, 0f), new Vector3(s * r * 0.97f, -rh * 0.15f, spacing * 0.3f) };
                    k.Tube(glow, q, f => r * 0.08f * (0.35f + 0.65f * Mathf.Sin(f * Mathf.PI)), 4);
                }
            }
            // Spines along the top of the thick inner half.
            if (seg < count / 2)
                k.Cone(bone, new Vector3(0f, rh * 0.8f, 0.2f), new Vector3(0f, rh * 0.8f + r * 0.9f, -r * 0.7f), r * 0.26f, 5);
        }

        /// <summary>Suckers etc. for a striking tentacle, built once and shared by every strike.</summary>
        // NonSerialized: Unity hands a MonoBehaviour's Mesh[] field an empty array, not null, so the
        // build-once check below never ran and every strike threw (found in playtest 10 testing).
        [System.NonSerialized] Mesh[] tentacleDetail;
        [System.NonSerialized] Material[][] tentacleMats;

        Strike MakeTentacle()
        {
            var s = new Strike { root = new GameObject("Kraken Tentacle").transform };
            for (int k = 0; k < TentacleSegments; k++) s.segs.Add(BossEvents.Empty(s.root, "Seg " + k, Vector3.zero));
            var radii = new float[TentacleSegments];
            for (int k = 0; k < radii.Length; k++) radii[k] = Mathf.Lerp(2.3f, 0.3f, Mathf.Pow(k / (radii.Length - 1f), 0.8f));
            SerpentBody.Create(s.root, s.segs, radii, skin, belly);
            if (tentacleDetail == null || tentacleDetail.Length != TentacleSegments)
            {
                tentacleDetail = new Mesh[TentacleSegments];
                tentacleMats = new Material[TentacleSegments][];
                var kit = new MeshKit();
                for (int k = 0; k < TentacleSegments; k++)
                {
                    ArmDetail(kit, radii[k], k, TentacleSegments, true, 2.8f);
                    if (kit.IsEmpty) continue;
                    tentacleDetail[k] = kit.Bake(out tentacleMats[k], "Tentacle Detail");
                }
            }
            for (int k = 0; k < TentacleSegments; k++)
            {
                if (tentacleDetail[k] == null) continue;
                var go = new GameObject("Detail");
                go.transform.SetParent(s.segs[k], false);
                go.AddComponent<MeshFilter>().sharedMesh = tentacleDetail[k];
                go.AddComponent<MeshRenderer>().sharedMaterials = tentacleMats[k];
            }
            return s;
        }

        /// <summary>
        /// Turn every arm and tentacle segment to face along its chain (z towards the tip), carrying its up
        /// smoothly from the base, so the suckers and streaks on it follow whatever pose the arm is in. Runs after
        /// all posing (idle sway, strikes, anything added later) and only sets rotations, never positions.
        /// </summary>
        void LateUpdate()
        {
            if (rig == null) return;
            foreach (var arm in arms) OrientChain(arm.segs, Vector3.up);
            // A striking tentacle curls towards its ship: keep the suckers on the inside of the curl.
            foreach (var s in strikes) OrientChain(s.segs, -s.toward);
        }

        static void OrientChain(List<Transform> segs, Vector3 baseUp)
        {
            Vector3 up = baseUp;
            int n = segs.Count;
            for (int k = 0; k < n; k++)
            {
                Vector3 d = segs[Mathf.Min(n - 1, k + 1)].position - segs[Mathf.Max(0, k - 1)].position;
                if (d.sqrMagnitude < 1e-6f) continue;
                d.Normalize();
                up -= Vector3.Dot(up, d) * d;
                if (up.sqrMagnitude < 1e-6f) up = Vector3.Cross(d, Vector3.right);
                up.Normalize();
                segs[k].rotation = Quaternion.LookRotation(d, up);
            }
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

        /// <summary>Animate one strike or grab tentacle. Returns false when it's finished.</summary>
        bool UpdateStrike(Strike s, bool dead)
        {
            float age = Time.time - s.born;
            float end = TelegraphTime + RiseTime + s.hold + SinkTime;
            if (age > end || (dead && age > TelegraphTime)) { if (s.mark) s.mark.Stop(); return false; }
            // A grabbing tentacle stays at its place around the ship, wherever the ship goes (and however deep).
            if (s.grab && s.target)
            {
                Vector3 off = s.target.transform.rotation * s.offset; off.y = 0f;
                s.at = s.target.transform.position + off;
                Vector3 to = Ballistics.Flat(s.target.transform.position - s.at);
                if (to.sqrMagnitude > 0.01f) s.toward = to;
            }
            float sea = OceanWaves.HeightAt(s.at);

            if (age < TelegraphTime)
            {
                // The water boils where it will come up.
                if (Time.frameCount % 4 == 0) FX.SplashSilent(new Vector3(s.at.x, sea, s.at.z) + Random.insideUnitSphere * 3f, 0.7f);
                foreach (var seg in s.segs) seg.position = new Vector3(s.at.x, sea - 30f, s.at.z);
                return true;
            }

            // Where the tip reaches: a slam comes down on the middle of the deck; a grab wraps over the rail.
            Vector3 deck = s.target ? s.target.transform.position + Vector3.up * (s.grab ? 2.2f : 3f) + (s.grab ? s.toward * 1.5f : Vector3.zero)
                                    : s.at + s.toward * 12f;
            float rise = Mathf.Clamp01((age - TelegraphTime) / RiseTime);
            float sink = Mathf.Clamp01((age - TelegraphTime - RiseTime - s.hold) / SinkTime);
            // A slam rears up high and whips down at the very end; a grab curls straight over.
            float overDeck = s.grab
                ? Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((rise - 0.35f) / 0.65f)) * (1f - sink)
                : Mathf.Pow(Mathf.Clamp01((rise - 0.7f) / 0.3f), 2f) * (1f - sink);
            float up = Mathf.SmoothStep(0f, 1f, rise) * (1f - sink);

            if (!s.slammed && rise >= 1f)
            {
                s.slammed = true;
                FX.Splash(deck, s.grab ? 1.1f : 2f);
                FX.Splinters(deck, Vector3.up, s.grab ? 0.8f : 1.8f);
                Sfx.Play(Sfx.Kind.Wood, deck, 1f);
                Sfx.Play(Sfx.Kind.HeavySplash, s.at, 0.7f);
                ShipCamera.Shake(deck, s.grab ? 0.25f : 0.5f, 120f);
                if (s.target && Net.IsAuthority && !s.target.IsDead)
                {
                    if (!s.grab) s.target.TakeDamage(SlamDamage, deck, health, "slam");
                    else if (s.primary) { Health.TelegraphedHit = true; try { s.target.TakeDamage(GrabDamage, deck, health, "grab"); } finally { Health.TelegraphedHit = false; } grabs.Add(new Grab { h = s.target, until = Time.time + s.hold, startY = FloatHeight(s.target.transform), born = Time.time }); }
                }
                var me = Captain.Local;
                if (me && s.target == me.Health)
                {
                    heldUntil = Mathf.Max(heldUntil, Time.time + s.hold);
                    if (s.grab)
                    {
                        if (Time.time >= pulledUntil) { pulledFrom = FloatHeight(me.transform); pulledBorn = Time.time; }
                        pulledUntil = Mathf.Max(pulledUntil, Time.time + s.hold);
                    }
                }
            }
            // Letting go: a burst of foam as the ship comes free.
            if (s.grab && s.primary && !s.released && sink > 0f)
            {
                s.released = true;
                if (s.target) FX.Splash(s.target.transform.position, 2.5f);
                Sfx.Play(Sfx.Kind.HeavySplash, s.at, 0.8f);
            }

            // A curve from the base in the water, up high, then over onto the deck.
            Vector3 b0 = new Vector3(s.at.x, sea - 4f, s.at.z);
            float rear = s.grab ? 10f : 30f;
            Vector3 high = s.at + s.toward * 3f;
            high.y = sea + rear * up;
            Vector3 tip = Vector3.Lerp(high + s.toward * 4f + Vector3.up * 6f * up, deck, overDeck);
            tip.y = Mathf.Lerp(sea - 6f, tip.y, up);
            float sway = Mathf.Sin(Time.time * 7f + s.offset.x) * 0.6f * (s.slammed ? 1f : 0.3f);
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
                // Red on the water round the ship it's coming for (playtest 10).
                float r = target && target.GetComponent<ShipBuilder>() ? target.GetComponent<ShipBuilder>().beam * 0.5f + 8f : 12f;
                s.mark = Telegraph.Disc(target ? target.transform.position : pos, target ? target.transform : null, r, TelegraphTime + RiseTime);
                strikes.Add(s);
                Sfx.Play(Sfx.Kind.CreatureSurface, pos, 0.7f);
            }
            else if (kind == EvGrab && target)
            {
                var b = target.GetComponent<ShipBuilder>();
                float len = b ? b.length : 30f, beam = b ? b.beam : 8f;
                var offsets = new[] { new Vector3(beam * 0.5f + 5f, 0f, len * 0.12f), new Vector3(-beam * 0.5f - 5f, 0f, -len * 0.12f),
                                      new Vector3(0f, 0f, len * 0.5f + 5f), new Vector3(0f, 0f, -len * 0.5f - 5f) };
                for (int i = 0; i < offsets.Length; i++)
                {
                    var s = MakeTentacle();
                    s.target = target; s.grab = true; s.primary = i == 0; s.offset = offsets[i]; s.hold = GrabHold;
                    s.at = target.transform.position + target.transform.rotation * offsets[i];
                    s.toward = Ballistics.Flat(target.transform.position - s.at);
                    s.born = Time.time + i * 0.12f;   // they come up one after another
                    if (i == 0) s.mark = Telegraph.Disc(target.transform.position, target.transform, len * 0.5f + 10f, TelegraphTime + RiseTime);
                    strikes.Add(s);
                }
                Sfx.Play(Sfx.Kind.CreatureSurface, target.transform.position, 1f);
                Sfx.Play(Sfx.Kind.CreatureRoar, transform.position, 0.8f);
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
            // A dead kraken lets go at once: no invisible hold or drag-under after its tentacles are gone.
            if (health && health.IsDead) { heldUntil = 0f; pulledUntil = 0f; }
            if (me && Time.time < heldUntil && !me.IsSunk)
            {
                var mrb = me.GetComponent<Rigidbody>();
                if (mrb) { mrb.linearVelocity = Vector3.Lerp(mrb.linearVelocity, new Vector3(0f, mrb.linearVelocity.y, 0f), 0.12f); mrb.angularVelocity *= 0.9f; }
            }
            // In a grab: dragged down into the sea until it lets go.
            if (me && Time.time < pulledUntil && !me.IsSunk)
            {
                var mrb = me.GetComponent<Rigidbody>();
                if (mrb && !float.IsNaN(pulledFrom)) DragUnder(mrb, pulledFrom, pulledBorn);
            }
            if (Net.IsAuthority) UpdateGrabs();

            if (!Net.IsAuthority || rb == null || health == null || health.IsDead) return;
            float sea = OceanWaves.HeightAt(rb.position);
            bool inked = Time.time < inkedUntil;
            if (ai) ai.speedBoost = inked ? 1.6f : 0.55f;   // slow when fighting, fast while hidden in its ink

            // Badly hurt: ink, and sink out of reach for a while. At two thirds and one third health.
            float h = health.Normalized;
            if (!inked && ((lastInkAt > 0.67f && h <= 0.67f) || (lastInkAt > 0.34f && h <= 0.34f)))
            {
                // Remember the threshold crossed, not the health: one big hit from above 2/3 to below 1/3
                // must still leave the second ink to come.
                lastInkAt = lastInkAt > 0.67f ? 0.67f : 0.34f;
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
            // Pirates first; navy ships nearby are fair game too (playtest 10).
            var captain = BossEvents.NearestPirate(rb.position, StrikeReach);
            Health prey = captain ? captain.Health : BossEvents.NearestNavy(rb.position, StrikeReach);
            if (prey == null) { nextStrike = Time.time + 1f; return; }
            // The next attack waits for this one to end, then rests (a little shorter when it's hurt).
            float rest = StrikeCooldown * (0.8f + Random.value * 0.4f) * Mathf.Lerp(0.7f, 1f, h);
            nextStrike = Time.time + StrikeLasts + rest;
            if (grabs.Count == 0 && Random.value < GrabChance)
            {
                nextStrike = Time.time + GrabLasts + rest;   // it's busy holding on
                BossEvents.Send(this, health, EvGrab, prey, prey.transform.position);
                return;
            }
            // Out of the water a few metres off the side of their hull that faces us.
            Vector3 c = prey.transform.position;
            Vector3 side = Vector3.Dot(prey.transform.right, rb.position - c) > 0f ? prey.transform.right : -prey.transform.right;
            var pb = prey.GetComponent<ShipBuilder>();
            float beam = pb ? pb.beam : 8f;
            Vector3 at = c + side * (beam * 0.5f + 6f) + prey.transform.forward * Random.Range(-6f, 6f);
            at.y = sea;
            BossEvents.Send(this, health, EvStrike, prey, at);
        }

        /// <summary>Host: hurt every ship held in a grab, and drag held navy ships down (pirates drag their own).</summary>
        void UpdateGrabs()
        {
            for (int i = grabs.Count - 1; i >= 0; i--)
            {
                var g = grabs[i];
                if (g.h == null || g.h.IsDead || Time.time > g.until || (health && health.IsDead)) { grabs.RemoveAt(i); continue; }
                if (Time.time >= g.nextTick)
                {
                    g.nextTick = Time.time + 0.5f;
                    g.h.TakeDamage(GrabDps * 0.5f, g.h.transform.position + Vector3.up * 2f, health, "hold");
                    grabs[i] = g;
                }
                if (g.h.team == 1 && g.h.TryGetComponent(out Rigidbody grb))
                {
                    DragUnder(grb, g.startY, g.born);
                    grb.linearVelocity = Vector3.Lerp(grb.linearVelocity, new Vector3(0f, grb.linearVelocity.y, 0f), 0.12f);
                }
            }
        }
    }
}
