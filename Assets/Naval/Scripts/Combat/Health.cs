using System;
using System.Collections.Generic;
using UnityEngine;

namespace Naval
{
    public class Health : MonoBehaviour
    {
        public static readonly List<Health> All = new();

        /// <summary>The Health a collider belongs to: the one a <see cref="Hitbox"/> stands in for, else its parent's.</summary>
        public static Health Of(Component c)
        {
            if (!c) return null;
            var box = c.GetComponentInParent<Hitbox>();
            return box ? box.owner : c.GetComponentInParent<Health>();
        }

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

        // Parts other scripts look up on every ship every frame (loot crates, barrels, slicks, AI), cached here.
        Collider hullCol; Rigidbody body; ShipController shipCtl; NetPuppet puppet;
        /// <summary>The ship's own collider (the hull box on ships). Refreshed when a rebuild replaces it.</summary>
        public Collider HullCollider { get { if (!hullCol) hullCol = GetComponent<Collider>(); return hullCol; } }
        public Rigidbody Body { get { if (!body) body = GetComponent<Rigidbody>(); return body; } }
        /// <summary>How fast this ship really moves, for leading shots and leaps. A co-op copy of another machine's
        /// ship is kinematic, so its rigidbody reads zero: the copy's reported velocity is used instead.</summary>
        public Vector3 Velocity => Puppet ? Puppet.Velocity : Body ? Body.linearVelocity : Vector3.zero;
        public static Vector3 VelocityOf(Component c) => c && c.TryGetComponent(out Health h) ? h.Velocity
            : c && c.TryGetComponent(out Rigidbody rb) ? rb.linearVelocity : Vector3.zero;
        public ShipController Ship { get { if (!shipCtl) shipCtl = GetComponent<ShipController>(); return shipCtl; } }
        /// <summary>The network puppet (another machine simulates this ship), or null.</summary>
        public NetPuppet Puppet { get { if (!puppet) puppet = GetComponent<NetPuppet>(); return puppet; } }

        float hazardPending, hazardSentAt;

        /// <summary>
        /// Damage from the sea itself (waterspouts, whirlpools, rogue waves). Each machine only moves the ships
        /// it simulates, so the host hurts those and a client hurts its own ship (sent on to the host).
        /// A steady trickle (<paramref name="steady"/>) is gathered on clients and sent a few times a second.
        /// </summary>
        public void HazardDamage(float amount, Vector3 point, bool steady = false)
        {
            if (amount <= 0f || IsDead) return;
            if (Net.IsAuthority) { TakeDamage(amount, point, null); return; }
            var me = Naval.Captain.Local;
            if (me == null || me.Health != this) return;
            if (!steady) { TakeDamage(amount, point, null); return; }
            hazardPending += amount;
            if (Time.time - hazardSentAt < 0.25f) return;
            hazardSentAt = Time.time;
            float a = hazardPending; hazardPending = 0f;
            TakeDamage(a, point, null);
        }

        /// <summary>No single enemy hit takes more than a share of a captain's max hull (balance pass).</summary>
        public float CapHit(float amount, Health source)
        {
            if (team == 0 && source != null && source.team != 0 && IsCaptain)
            {
                var b = BalanceConfig.I;
                amount = Mathf.Min(amount, maxHealth * (TelegraphedHit ? b.telegraphedHitCap : b.hitCap));
            }
            return amount;
        }

        void Awake() => Current = maxHealth;
        void OnEnable() => All.Add(this);
        void OnDisable() => All.Remove(this);

        void Update()
        {
            // Clients are told the health; the host does the regenerating.
            if (!Net.IsAuthority) return;
            if (IsDead || regenPerSecond <= 0f || Current >= maxHealth) return;
            if (Time.time - lastDamageTime < regenDelay) return;
            Current = Mathf.Min(maxHealth, Current + regenPerSecond * Time.deltaTime);
        }

        /// <summary>Incoming damage is multiplied by this (armour cards and trinkets).</summary>
        public float damageTakenMul = 1f;

        /// <summary>Host: changes a hit before armour (conditional card and trinket effects, see CaptainPerks).</summary>
        public static Func<Health, float, Vector3, Health, float> Modify;

        /// <summary>Host: repair some hull (Plunderer, Salvager).</summary>
        public void Heal(float amount)
        {
            if (IsDead || amount <= 0f || Net.IsClient) return;
            Current = Mathf.Min(maxHealth, Current + amount);
        }

        /// <summary>True during the damage events of a hit that rolled a critical (set by the perks).</summary>
        public static bool HitWasCrit;

        /// <summary>Multiplies all damage this ship deals (enemies: the crew's DMG_SCALE, read when it spawns).</summary>
        [System.NonSerialized] public float outgoingDamageMul = 1f;
        /// <summary>Set around a telegraphed big hit (Leviathan bite, whale slam, full-sprint narwhal ram...):
        /// such hits are capped at 60% of a captain's hull instead of 35%.</summary>
        public static bool TelegraphedHit;
        /// <summary>Set while a blast's splash is dealt (mortar, barrel): the attack director promotes at most one
        /// standby ship per splash.</summary>
        public static bool SplashHit;
        int isCaptain = -1;
        bool IsCaptain { get { if (isCaptain < 0) isCaptain = GetComponent<Captain>() ? 1 : 0; return isCaptain == 1; } }

        /// <summary>What dealt the damage being applied right now ("cannon", "fire", "thorns"...), for the balance run log.</summary>
        public static string Tag;

        /// <summary>TakeDamage with a tag naming what dealt it (read by the balance run log; restored afterwards, so nested hits keep theirs).</summary>
        public void TakeDamage(float amount, Vector3 point, Health source, string tag)
        {
            var prev = Tag;
            Tag = tag;
            try { TakeDamage(amount, point, source); } finally { Tag = prev; }
        }

        public void TakeDamage(float amount, Vector3 point, Health source = null)
        {
            if (IsDead || amount <= 0f) return;
            HitWasCrit = false;
            // Clients don't decide damage: report what concerns their own ship to the host.
            if (Net.IsClient) { NetSession.ClientDamage(this, amount, point, source); return; }
            // Tortuga is on the pirates' side: nothing a captain owns can hurt it (balls, splash, barrels, perks).
            if (team == 0 && source != null && source != this && source.team == 0 && !IsCaptain) return;
            if (source != null && source != this) LastAttacker = source;
            // Can't be touched right now (dived, leaping, mid-entrance): no ward spent, no thorns either.
            if (ShipAbility.Protected(this) || DramaticEntry.Protects(this)) return;
            // Enemy damage follows the crew's hull (balance pass 4.2): set on each enemy when it spawns.
            if (source != null && source != this && source.outgoingDamageMul != 1f) amount *= source.outgoingDamageMul;
            if (Modify != null) { amount = Modify(this, amount, point, source); if (amount <= 0f || IsDead) return; }
            amount *= damageTakenMul;
            // No single enemy hit takes more than 35% of a captain's max hull (60% for telegraphed big hits).
            amount = CapHit(amount, source);
            amount = DebugPanel.Filter(this, amount, source);
            if (amount <= 0f) return;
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

        /// <summary>Client: take the health the host reports, with the usual events for damage and death.</summary>
        public void NetSet(float current, float max, Health attacker, bool dead)
        {
            maxHealth = max;
            if (IsDead && !dead) { IsDead = false; Current = current; return; }
            if (IsDead) return;
            float lost = Current - current;
            if (attacker != null && attacker != this) LastAttacker = attacker;
            Current = current;
            if (lost > 0.05f)
            {
                Damaged?.Invoke(lost, transform.position);
                AnyDamaged?.Invoke(this, lost, transform.position + Vector3.up * 4f, attacker);
            }
            if (dead || Current <= 0f)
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
            if (IsDead) return;   // a sunk hull stays at zero; ResetHealth refills it from the new max
            Current = fill ? value : Mathf.Max(1f, value * frac);
        }

        /// <summary>Should a hit from <paramref name="attackerTeam"/> (fired by <paramref name="owner"/>) hurt this?
        /// Pirates (team 0) have friendly fire on; the AI navies don't shoot each other.</summary>
        public bool CanBeHurtBy(int attackerTeam, Health owner)
        {
            if (owner == this) return false;
            // Pirates' friendly fire is for captains only: Tortuga (team 0) can't be hurt by the crew it fights beside.
            if (team == 0 && attackerTeam == 0 && !IsCaptain) return false;
            // ...and the pirates' NPC ships never hurt a captain (friendly fire is between players only).
            if (team == 0 && attackerTeam == 0 && owner != null && !owner.IsCaptain) return false;
            return attackerTeam != team || team == 0;
        }
    }
}
