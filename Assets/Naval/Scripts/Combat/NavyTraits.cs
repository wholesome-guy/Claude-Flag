using UnityEngine;

namespace Naval
{
    /// <summary>
    /// Each nation's signature trick, built on its carved ornaments (<see cref="ShipFeatures"/>):
    /// dragons breathe fire, whales blow you aside, octopuses ink, pufferfish puff up, crabs and
    /// scorpions pinch, peacocks fan out and spray swivel shot. It runs on every machine and only
    /// ever hurts that machine's own ship (Captain.Local), so co-op needs no new messages; the
    /// peacock's shots come from the host, like every other enemy shot.
    /// </summary>
    public class NavyTraits : MonoBehaviour
    {
        public Navy navy;
        public bool flagship;

        Health health;
        ShipBuilder builder;
        ShipFeatures feat;
        OrnamentAnimator anim;
        float phase, nextBite, nextSpout, nextBurst, nextInk, lastHealth = 1f, puff, fanOpen;
        Vector3 fanRest = Vector3.one, inflateRest = Vector3.one;
        bool breathing, restKnown;

        float Power => flagship ? 1.6f : 1f;

        void Start()
        {
            health = GetComponent<Health>();
            builder = GetComponentInChildren<ShipBuilder>();
            feat = GetComponentInChildren<ShipFeatures>();
            anim = GetComponentInChildren<OrnamentAnimator>();
            phase = Mathf.Repeat(transform.position.x * 0.37f + transform.position.z * 0.11f, 9f);
            FindRest();
        }

        /// <summary>
        /// The fan's and spikes' size at rest, read once: after a rebuild (another model detail) this script may already
        /// have swelled the new ones by the time they are found.
        /// </summary>
        void FindRest()
        {
            if (restKnown || !feat) return;
            restKnown = true;
            if (feat.fan) fanRest = feat.fan.localScale;
            if (feat.inflate) inflateRest = feat.inflate.localScale;
        }

        void Update()
        {
            if (health == null || health.IsDead) return;
            // The carvings may be built after our Start: look again until they are there.
            if ((!feat || !anim) && Time.frameCount % 30 == 0)
            {
                if (!anim) anim = GetComponentInChildren<OrnamentAnimator>();
                feat = GetComponentInChildren<ShipFeatures>();
                FindRest();
            }
            var me = Captain.Local;
            float dist = me && !me.IsSunk && !me.Escaped ? Vector3.Distance(me.transform.position, transform.position) : 1e9f;
            float h = health.Normalized;
            bool hurt = h < lastHealth - 0.005f;

            if (anim) anim.energy = Mathf.MoveTowards(anim.energy, dist < 260f ? 1.6f : 1f, Time.deltaTime);

            switch (navy)
            {
                case Navy.Dragon: Dragon(me, dist); break;
                case Navy.Whale: Whale(me, dist); break;
                case Navy.Octopus: if (hurt && h < lastInk - 0.1f && Time.time > nextInk) Ink(h); break;
                case Navy.Pufferfish: Puff(me, dist, h); break;
                case Navy.Peacock: Peacock(hurt); break;
                case Navy.Crab: case Navy.Scorpion: Pinch(me, dist); break;
            }
            lastHealth = h;
        }

        float lastInk = 1f;

        /// <summary>How far the fire jet carries at Power 1 (matches the particles in FX.FireBreath).</summary>
        const float BreathReach = 30f;
        Collider[] myColliders;
        Captain myCollidersOf;

        void Dragon(Captain me, float dist)
        {
            if (!feat || !feat.mouth) return;
            // Breathes in bursts: three seconds of fire, then a pause to draw breath.
            float cycle = Mathf.Repeat(Time.time + phase, 8f);
            bool inRange = dist < 75f * Power;   // it starts breathing a little before the flames can reach
            breathing = cycle < 3f && inRange;
            if (!breathing) return;
            Vector3 mouth = feat.mouth.position;
            Vector3 dir = Ballistics.Flat(feat.mouth.forward);
            if (me && Vector3.Angle(dir, Ballistics.Flat(me.transform.position - mouth)) < 45f)
                dir = (me.transform.position + Vector3.up * 3f - mouth).normalized;
            if (Time.frameCount % 3 == 0) FX.FireBreath(mouth, dir, Power);
            if (me == null || Time.time < nextBite) return;
            // Burn only what the flames actually touch: walk along the jet (as far as FX.FireBreath carries
            // it) and test each point against the hull of our ship, with the cone widening as it goes.
            float reach = BreathReach * Power;
            bool hit = false;
            for (float s = 2f; s <= reach && !hit; s += 3f)
                hit = Touches(me, mouth + dir * s, 1.5f * Power + s * 0.16f);
            if (hit)
            {
                nextBite = Time.time + 0.5f;
                me.Health.TakeDamage(28f * Power, me.transform.position, health);
                if (Random.value < 0.3f) Burning.Ignite(me.Health, health);
            }
        }

        void Whale(Captain me, float dist)
        {
            if (Time.time < nextSpout) return;
            nextSpout = Time.time + 6f + Mathf.Repeat(phase, 3f);
            Vector3 at = feat && feat.spout ? feat.spout.position : transform.position + Vector3.up * 6f;
            FX.Spout(at, 1.6f * Power);
            FX.Splash(new Vector3(at.x, OceanWaves.HeightAt(at), at.z), 2.2f * Power);
            Sfx.Play(Sfx.Kind.Splash, at, 1f);
            // Too close and the blow throws you clear: a real shove, not a nudge.
            float reach = (builder ? builder.beam * 0.5f : 8f) + 30f * Power;
            if (me && dist < reach)
            {
                var rb = me.Ship ? me.Ship.GetComponent<Rigidbody>() : null;
                float k = 1f - 0.5f * Mathf.Clamp01(dist / reach);   // harder the closer you are
                if (rb) rb.AddForce(Ballistics.Flat(me.transform.position - transform.position).normalized * 30f * k * Power + Vector3.up * 5f, ForceMode.VelocityChange);
                ShipCamera.Shake(me.transform.position, 0.35f);
                // The shove reaches far, but only a ship the falling water actually lands on is hurt.
                if (Touches(me, EdgeToward(me.transform.position), 12f * Power))
                    me.Health.TakeDamage(60f * Power, me.transform.position, health);
            }
        }

        void Ink(float h)
        {
            lastInk = h;
            nextInk = Time.time + 7f;
            Vector3 at = feat && feat.spout ? feat.spout.position : transform.position;
            FX.Ink(new Vector3(at.x, 1.5f, at.z), (builder ? builder.length / 30f : 1f) * Power);
        }

        void Puff(Captain me, float dist, float h)
        {
            puff = Mathf.MoveTowards(puff, h < 0.5f ? 1f : 0f, Time.deltaTime * 1.5f);
            if (feat && feat.inflate) feat.inflate.localScale = inflateRest * (1f + 0.45f * puff);
            if (feat) foreach (var s in feat.spikes) if (s) s.localScale = Vector3.one * Mathf.Lerp(0.6f, 1.6f, puff);
            // Only the host's copy owns the hull; puffed up, it shrugs off a third of the damage.
            if (Net.IsAuthority) health.damageTakenMul = Mathf.Lerp(1f, 0.67f, puff);
            // The spikes stick out about 3 m: they hurt a hull that touches them, measured hull to hull.
            if (puff > 0.5f && me && dist < 150f && Time.time > nextBite && Touches(me, EdgeToward(me.transform.position), 4f * Power))
            {
                nextBite = Time.time + 1f;
                me.Health.TakeDamage(35f * Power, me.transform.position, health);
                FX.Splinters(me.transform.position + Vector3.up * 2f, Vector3.up, 0.6f);
            }
        }

        void Peacock(bool hurt)
        {
            fanOpen = Mathf.MoveTowards(fanOpen, Time.time < nextBurst - 5f ? 1f : 0f, Time.deltaTime * 3f);
            if (feat && feat.fan) feat.fan.localScale = fanRest * (1f + 0.5f * fanOpen);
            if (!hurt || Time.time < nextBurst) return;
            nextBurst = Time.time + 9f;
            if (!Net.IsAuthority) return;
            // Hit: the fan flares and swivels fire at every pirate within reach.
            foreach (var c in Captain.All)
            {
                if (c.IsSunk || c.Escaped || Vector3.Distance(c.transform.position, transform.position) > 110f * Power) continue;
                for (int i = 0; i < 4; i++)
                {
                    Vector3 from = transform.position + Vector3.up * 4f + Random.insideUnitSphere * 3f;
                    Vector3 v = Ballistics.Flat(c.transform.position - from).normalized * 70f + Vector3.up * 4f + Random.insideUnitSphere * 4f;
                    var p = Projectile.Launch(from, v, 14f * Power, health.team, Projectile.Kind.Swivel);
                    p.Owner = health;
                }
            }
        }

        /// <summary>How far past the finger's hinge a pinch reaches (the finger is about 3 m long).</summary>
        const float ClawReach = 3.5f;

        /// <summary>True when point p is within r metres of the hull of ship me (its solid colliders).</summary>
        bool Touches(Captain me, Vector3 p, float r)
        {
            bool stale = myColliders == null || myCollidersOf != me || Time.time > collidersAt + 3f;
            if (!stale) foreach (var col in myColliders) if (!col) { stale = true; break; }
            if (stale) { myColliders = me.GetComponentsInChildren<Collider>(); myCollidersOf = me; collidersAt = Time.time; }
            foreach (var col in myColliders)
                if (col && col.enabled && !col.isTrigger && (col.ClosestPoint(p) - p).sqrMagnitude < r * r) return true;
            return false;
        }

        float collidersAt;
        Collider[] ownColliders;

        /// <summary>The point on our own hull nearest to p (our centre if we have no colliders).</summary>
        Vector3 EdgeToward(Vector3 p)
        {
            bool stale = ownColliders == null;
            if (!stale) foreach (var col in ownColliders) if (!col) stale = true;   // the hull was rebuilt
            if (stale) ownColliders = GetComponentsInChildren<Collider>();
            Vector3 best = transform.position; float bd = float.PositiveInfinity;
            foreach (var col in ownColliders)
            {
                if (!col || !col.enabled || col.isTrigger) continue;
                Vector3 q = col.ClosestPoint(p); float d = (q - p).sqrMagnitude;
                if (d < bd) { bd = d; best = q; }
            }
            return best;
        }

        void Pinch(Captain me, float dist)
        {
            if (me == null || feat == null) return;
            // Safety net: a ship spawned on the first frame of play was seen with its claws built but
            // not listed. Find them on the model (the finger hinges, which hold the finger mesh).
            if (feat.claws.Count == 0 && Time.frameCount % 30 == 0)
                foreach (var t in GetComponentsInChildren<Transform>())
                    if (t.name == "Finger" && t.childCount > 0) feat.claws.Add(t);
            if (feat.claws.Count == 0) return;
            if (Time.time < nextBite || dist > 150f) return;
            // The claw has to actually reach our hull: test the pincer against our colliders, not the
            // distance to the middle of our ship (which let a flagship bite from over 20 m away).
            foreach (var claw in feat.claws)
            {
                if (claw == null) continue;
                if (!Touches(me, claw.position, ClawReach * Power)) continue;
                nextBite = Time.time + 1.4f;
                me.Health.TakeDamage(45f * Power, claw.position, health);
                FX.Splinters(claw.position, Vector3.up, 0.8f);
                Sfx.Play(Sfx.Kind.Wood, claw.position, 0.8f);
                break;
            }
        }
    }
}
