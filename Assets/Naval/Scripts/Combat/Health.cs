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

        public event Action<Health> Died;
        public event Action<float, Vector3> Damaged;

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

        public void TakeDamage(float amount, Vector3 point)
        {
            if (IsDead || amount <= 0f) return;
            Current -= amount;
            lastDamageTime = Time.time;
            Damaged?.Invoke(amount, point);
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
        }
    }
}
