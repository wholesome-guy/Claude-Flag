using System.Collections.Generic;
using UnityEngine;

namespace Naval
{
    /// <summary>
    /// The Leviathan boss. Under the hood it is an enemy ship with no guns, its hull hidden: that way
    /// it moves, rams, takes damage and sinks over the network like any ship. On top sits a huge sea
    /// serpent whose body follows the path the "ship" has swum.
    /// The host makes it dive (no damage gets through below 5 m, see ShipAbility.Protected), chase
    /// the nearest pirate under water, then surface beside them with a bite. Every machine reads
    /// how deep it is from its synced position, so the serpent rises and sinks the same everywhere.
    /// </summary>
    public class LeviathanBoss : MonoBehaviour
    {
        const float UnderTime = 9f, UpTime = 8f, Depth = 14f, BiteRange = 14f, ShoveRange = 26f, BiteDamage = 240f;
        const float Scale = 2.6f, Spacing = 6f;

        Health health;
        Rigidbody rb;
        ShipBuoyancy buoy;
        ShipBuilder builder;
        EnemyShipAI ai;
        Transform rig;
        List<Transform> segments;
        readonly List<Vector3> path = new();
        bool hidden, under, wasUp;
        Telegraph biteMark;   // the red disc over its jaws as it rises to bite
        Transform jaws;
        float prevDepth;
        bool bitThisRise = true;   // it starts surfaced to show itself, not mid-bite: the first bite comes after a dive
        float phaseStart, surfaced;

        void Start()
        {
            health = GetComponent<Health>();
            rb = GetComponent<Rigidbody>();
            buoy = GetComponent<ShipBuoyancy>();
            builder = GetComponent<ShipBuilder>();
            ai = GetComponent<EnemyShipAI>();
            phaseStart = Time.time + 3f;   // surfaced for a moment first, so you see what you're up against

            rig = new GameObject("Leviathan Body").transform;
            rig.localScale = Vector3.one * Scale;
            segments = HelperLeviathan.BuildSerpentVisual(rig);
            AddHitboxes();
            rig.gameObject.SetActive(true);
            path.Add(Head());
            Sfx.Play(Sfx.Kind.CreatureRoar, transform.position, 1f);
        }

        void OnDestroy() { HelperLeviathan.FreeRig(rig); if (biteMark) biteMark.Stop(); }

        Vector3 Head() => transform.position + Ballistics.Flat(transform.forward) * (builder ? builder.length * 0.45f : 20f);

        void Update()
        {
            // The ship model is built in its own Start: hide it once it exists (the colliders stay).
            if (!hidden && builder && builder.Sails.Count > 0) HideHull();

            float sea = OceanWaves.HeightAt(transform.position);
            float y = transform.position.y - sea;
            float up = health && health.IsDead ? 0f : Mathf.Clamp01(Mathf.InverseLerp(-9f, -2f, y));
            surfaced = Mathf.MoveTowards(surfaced, up, Time.deltaTime * 0.8f);

            // Breaching: a roar and a wall of water, heard by everyone.
            bool isUp = surfaced > 0.5f;
            if (isUp && !wasUp)
            {
                var at = Head(); at.y = sea;
                FX.Splash(at, 4f);
                FX.Spout(at, 2.5f);
                Sfx.Play(Sfx.Kind.CreatureSurface, at, 1f);
                Sfx.Play(Sfx.Kind.CreatureRoar, at, 1f);
                ShipCamera.Shake(at, 0.4f, 250f);
                // Each machine shoves its own ship: a player's ship is simulated by that player, so a
                // shove from the host would be overwritten by the owner's next update.
                var me = Captain.Local;
                if (me && !me.IsSunk && !me.Escaped && Ballistics.HullDistance(me, at) <= ShoveRange)
                {
                    var mrb = me.GetComponent<Rigidbody>();
                    Vector3 away = Ballistics.Flat(me.transform.position - at);
                    if (mrb) mrb.AddForce((away * 9f + Vector3.up * 3f) * mrb.mass, ForceMode.Impulse);
                }
            }
            // Rising from the deep to bite: paint the bite on the water first (playtest 10).
            bool ascending = y > prevDepth + 0.005f;
            prevDepth = y;
            bool rising = !isUp && up > 0.05f && (ascending || biteMark != null) && !(health && health.IsDead);
            if (rising)
            {
                if (jaws == null) { jaws = new GameObject("Leviathan Jaws").transform; jaws.SetParent(transform, false); jaws.localPosition = Vector3.forward * (builder ? builder.length * 0.45f : 20f); }
                if (biteMark == null) biteMark = Telegraph.Disc(jaws.position, jaws, BiteRange + 4f, 30f);
                biteMark.Intensity = Mathf.Max(up, surfaced * 2f);
                biteMark.Extend(1f);
            }
            else if (biteMark) { biteMark.Stop(); biteMark = null; }
            if (!isUp && wasUp) { var at = Head(); at.y = sea; FX.Splash(at, 3f); Sfx.Play(Sfx.Kind.DiveSubmerge, at, 0.9f); }
            wasUp = isUp;

            UpdatePath();
            Pose(sea);
        }

        void HideHull()
        {
            hidden = true;
            foreach (var r in GetComponentsInChildren<Renderer>(true))
                if (r is not ParticleSystemRenderer && !r.transform.IsChildOf(rig)) r.enabled = false;
            // The hidden hull still floats it and rams, but shots go through it: they hit the serpent's body
            // (AddHitboxes) instead. On a sharp turn the body curls away from the straight hull, and shots
            // used to land on empty water where the hull was (29 Dec run).
            foreach (var col in GetComponentsInChildren<Collider>(true))
                if (!col.transform.IsChildOf(rig)) col.gameObject.layer = 2;   // Ignore Raycast
        }

        /// <summary>Where crew volleys and the swivel aim: the thick front of the body (shots go through the hidden hull).</summary>
        public bool TryAimPoint(out Vector3 p)
        {
            p = default;
            if (!hidden || segments == null || segments.Count == 0) return false;
            var s = segments[Mathf.Min(segments.Count - 1, segments.Count / 5)];
            if (!s) return false;
            p = s.position;
            return true;
        }

        /// <summary>A sphere on every body segment, sized to the body, standing in for this Health.</summary>
        void AddHitboxes()
        {
            Hitbox.PrepareLayer();
            rig.gameObject.AddComponent<Hitbox>().owner = health;
            int n = segments.Count;
            for (int i = 0; i < n; i++)
            {
                float k = i / (float)Mathf.Max(1, n - 1);
                // Local radius under the rig's scale; a little fuller than the tube so near misses still count.
                float r = i == 0 ? 1.8f : Mathf.Lerp(2.6f, 0.6f, k);
                var col = segments[i].gameObject.AddComponent<SphereCollider>();
                col.radius = r;
                segments[i].gameObject.layer = Hitbox.Layer;
            }
        }

        void UpdatePath()
        {
            Vector3 h = Head(); h.y = 0f;
            if (Ballistics.FlatDistance(h, path[0]) > 1f) path.Insert(0, h);
            else path[0] = h;
            int keep = Mathf.CeilToInt(segments.Count * Spacing) + 4;
            if (path.Count > keep * 2) path.RemoveRange(keep * 2, path.Count - keep * 2);
        }

        /// <summary>A point <paramref name="dist"/> metres back along the swum path.</summary>
        Vector3 Along(float dist)
        {
            float acc = 0f;
            for (int i = 0; i + 1 < path.Count; i++)
            {
                float seg = Ballistics.FlatDistance(path[i], path[i + 1]);
                if (acc + seg >= dist) return Vector3.Lerp(path[i], path[i + 1], (dist - acc) / Mathf.Max(0.001f, seg));
                acc += seg;
            }
            // Not swum that far yet: stretch out straight behind.
            Vector3 last = path[path.Count - 1];
            return last - Ballistics.Flat(transform.forward) * (dist - acc);
        }

        void Pose(float sea)
        {
            float t = Time.time;
            int n = segments.Count;
            for (int i = 0; i < n; i++)
            {
                float d = i * Spacing;
                Vector3 p = Along(d);
                // Surfaced, the back rolls through the waves in humps; dived, the whole body is deep down.
                float hump = 1.2f + 2.6f * Mathf.Sin(i * 0.55f - t * 2.2f) + (i == 0 ? 4f : i == 1 ? 2f : 0f);
                p.y = sea + Mathf.Lerp(-Depth - 6f, hump, surfaced);
                var seg = segments[i];
                seg.position = p;
                Vector3 ahead = i == 0 ? p + Ballistics.Flat(transform.forward) : segments[i - 1].position;
                Vector3 dir = ahead - p;
                if (dir.sqrMagnitude > 1e-3f) seg.rotation = Quaternion.LookRotation(dir, Vector3.up) * Quaternion.Euler(0f, 0f, Mathf.Sin(t * 3f + i) * 5f);
            }
        }

        void FixedUpdate()
        {
            // The dive cycle runs on the host; clients follow its position.
            if (!Net.IsAuthority || rb == null || health == null || health.IsDead) return;
            float since = Time.time - phaseStart;
            if (since < 0f) return;
            if (under && since > UnderTime) { under = false; phaseStart = Time.time; bitThisRise = false; if (buoy) buoy.enabled = true; }
            else if (!under && since > UpTime) { under = true; phaseStart = Time.time; if (buoy) buoy.enabled = false; }

            float sea = OceanWaves.HeightAt(rb.position);
            if (under)
            {
                Vector3 v = rb.linearVelocity;
                v.y = Mathf.Clamp((sea - Depth - rb.position.y) * 2f, -12f, 8f);
                rb.linearVelocity = v;
                if (ai) ai.speedBoost = 1.5f;   // it closes the distance fast while you can't hit it
            }
            else
            {
                if (ai) ai.speedBoost = 0.8f;
                if (!bitThisRise && surfaced > 0.5f) Bite();   // on the same moment the breach is seen
            }
        }

        /// <summary>Breaching beside a pirate: a bite and a shove.</summary>
        void Bite()
        {
            bitThisRise = true;
            Vector3 head = Head();
            head.y = OceanWaves.HeightAt(head);
            // Measured from the jaws to the hull of each ship, not to its middle (45 m from the centre
            // used to bite ships the head never came near).
            foreach (var c in Captain.All)
            {
                if (c.IsSunk || c.Escaped || Ballistics.HullDistance(c, head) > BiteRange) continue;   // safe in the haven
                Health.TelegraphedHit = true;
                try { c.Health.TakeDamage(BiteDamage, c.transform.position + Vector3.up * 2f, health); } finally { Health.TelegraphedHit = false; }   // the shove is local, on breach
            }
            // Navy ships in reach are bitten too (playtest 10: monsters attack everyone).
            var navy = BossEvents.NearestNavy(head, BiteRange + 30f);
            if (navy && Ballistics.HullDistance(navy, head) <= BiteRange) navy.TakeDamage(BiteDamage, navy.transform.position + Vector3.up * 2f, health);
        }
    }
}
