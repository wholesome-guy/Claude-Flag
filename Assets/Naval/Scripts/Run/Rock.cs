using System.Collections.Generic;
using UnityEngine;

namespace Naval
{
    /// <summary>A rock. Hitting it hurts; sailing past it very close at speed earns XP (see SailingSkill).</summary>
    public class Rock : Obstacle
    {
        public static readonly List<Rock> Rocks = new();
        public float damagePerMps = 3.5f;

        readonly Dictionary<Health, float> lastHit = new();

        protected override void OnEnable() { base.OnEnable(); Rocks.Add(this); }
        protected override void OnDisable() { base.OnDisable(); Rocks.Remove(this); }

        /// <summary>Called by the ship that hit this rock (the rock's collider sits on a child, so
        /// the rock itself never hears about the collision).</summary>
        public void Struck(Health h, Collision c)
        {
            if (h == null || h.IsDead) return;
            if (lastHit.TryGetValue(h, out float t) && Time.time - t < 1f) return;
            float speed = c.relativeVelocity.magnitude;
            if (speed < 2f) return;
            lastHit[h] = Time.time;
            Vector3 p = c.contactCount > 0 ? c.GetContact(0).point : transform.position;
            var cap = h.GetComponent<Captain>();
            float mul = cap ? cap.loadout.rockDamageMul : 1f;
            h.TakeDamage(speed * damagePerMps * mul, p);
            FX.Splinters(p, -c.relativeVelocity.normalized, 1.2f);
            Sfx.Play(Sfx.Kind.Wood, p, 1f);
            var skill = h.GetComponent<SailingSkill>();
            if (skill) skill.HitRock(this);
        }
    }
}
