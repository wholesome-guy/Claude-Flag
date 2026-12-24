using System;
using System.Collections.Generic;
using UnityEngine;

namespace Naval
{
    public class Health : MonoBehaviour
    {
        public static readonly List<Health> All = new();

        [Tooltip("0 = player, 1 = enemies. Shots never hurt their own team.")]
        public int team;
        public float maxHealth = 100f;
        public float regenPerSecond;
        public float regenDelay = 6f;

        public float Current { get; private set; }
        public bool IsDead { get; private set; }
        public float Normalized => maxHealth > 0f ? Current / maxHealth : 0f;

        /// <summary>Whoever dealt the most recent damage (null for rocks, forts without a Health, etc.).</summary>
        public Health LastAttacker { get; private set; }

        public event Action<Health> Died;
        public event Action<float, Vector3> Damaged;
        /// <summary>Any Health took damage: (victim, amount, point, source). For damage numbers.</summary>
        public static event Action<Health, float, Vector3, Health> AnyDamaged;

        float lastDamageTime = -999f;

        void Awake() => Current = maxHealth;
        void OnEnable() => All.Add(this);
        void OnDisable() => All.Remove(this);

        void Update()
        {
            if (IsDead || regenPerSecond <= 0f || Current >= maxHealth) return;
            if (Time.time - lastDamageTime < regenDelay) return;
            Current = Mathf.Min(maxHealth, Current + regenPerSecond * Time.deltaTime);
        }

        public void TakeDamage(float amount, Vector3 point, Health source = null)
        {
            if (IsDead || amount <= 0f) return;
            if (source != null && source != this) LastAttacker = source;
            Current -= amount;
            lastDamageTime = Time.time;
            Damaged?.Invoke(amount, point);
            AnyDamaged?.Invoke(this, Mathf.Min(amount, Current + amount), point, source);
            if (Current <= 0f)
            {
                Current = 0f;
                IsDead = true;
                Died?.Invoke(this);
            }
        }

        public void ResetHealth()
        {
            Current = maxHealth;
            IsDead = false;
            LastAttacker = null;
        }

        /// <summary>Change max health, keeping the same fraction of health (or filling up).</summary>
        public void SetMaxHealth(float value, bool fill)
        {
            float frac = Normalized;
            maxHealth = value;
            Current = fill ? value : Mathf.Max(1f, value * frac);
        }

        /// <summary>Should a hit from <paramref name="attackerTeam"/> (fired by <paramref name="owner"/>) hurt this?
        /// Pirates (team 0) have friendly fire on; the AI navies don't shoot each other.</summary>
        public bool CanBeHurtBy(int attackerTeam, Health owner)
        {
            if (owner == this) return false;
            return attackerTeam != team || team == 0;
        }
    }
}
