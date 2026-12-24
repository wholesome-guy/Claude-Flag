using System;
using System.Collections.Generic;
using UnityEngine;

namespace Naval
{
    /// <summary>
    /// A pirate captain and their ship for one run: XP and levels, the cargo hold, and the loadout
    /// (hull + cards + trinkets) applied to the ship's components.
    /// </summary>
    [RequireComponent(typeof(ShipBuilder), typeof(ShipController), typeof(Health))]
    public class Captain : MonoBehaviour
    {
        public static readonly List<Captain> All = new();

        public string displayName = "Captain";
        public ShipLoadout loadout = new();

        public int Level { get; private set; } = 1;
        public float XP { get; private set; }
        public int PendingLevels { get; set; }
        public int Cargo { get; private set; }
        public int Capacity => loadout.CargoCapacity;
        /// <summary>Gentle at first (40, 63, 96, 139, 192...) so upgrades keep coming.</summary>
        public float XPToNext => 40f + 18f * (Level - 1) + 5f * (Level - 1) * (Level - 1);
        public bool IsSunk => Health.IsDead;
        /// <summary>Speed multiplier from sail trimming, written by SailingSkill.</summary>
        public float BoostMultiplier { get; set; } = 1f;

        public Health Health { get; private set; }
        public ShipController Ship { get; private set; }
        public ShipBuilder Builder { get; private set; }
        public ShipWeapons Weapons { get; private set; }

        public event Action<Captain> LeveledUp;

        // Weapon numbers before any upgrades, so multipliers never stack on themselves.
        float baseBroadsideReload, baseChaseReload, baseSwivelReload, baseMortarReload;
        float baseBroadsideDamage, baseChaseDamage, baseSwivelDamage, baseMortarDamage, baseMortarRange;
        float baseRamDamage, baseRegen;

        void Awake()
        {
            Health = GetComponent<Health>();
            Ship = GetComponent<ShipController>();
            Builder = GetComponent<ShipBuilder>();
            Weapons = GetComponent<ShipWeapons>();
            if (Weapons)
            {
                baseBroadsideReload = Weapons.broadsideReload; baseChaseReload = Weapons.chaseReload;
                baseSwivelReload = Weapons.swivelReload; baseMortarReload = Weapons.mortarReload;
                baseBroadsideDamage = Weapons.broadsideDamage; baseChaseDamage = Weapons.chaseDamage;
                baseSwivelDamage = Weapons.swivelDamage; baseMortarDamage = Weapons.mortarDamage;
                baseMortarRange = Weapons.mortarMaxRange;
            }
            baseRamDamage = Ship.ramDamagePerMps;
            baseRegen = Health.regenPerSecond;
            // Build the starting hull before the builder's own Start runs.
            ApplyLoadout(false, true);
        }

        void OnEnable() => All.Add(this);
        void OnDisable() => All.Remove(this);

        void Update()
        {
            // Cargo never slows the ship: only the loadout and trim boosts set its speed.
            // Wind (weather) adds up to ~12% speed.
            Ship.speedMultiplier = loadout.speedMul * BoostMultiplier * (1f + 0.08f * WeatherDirector.Wind);
            Ship.turnMultiplier = loadout.turnMul;
        }

        // ---------- XP ----------

        public void AddXP(float amount, string reason, bool skill = false)
        {
            if (!Net.IsAuthority || amount <= 0f || IsSunk) return;
            if (skill) amount *= loadout.skillXpMul;
            XP += amount;
            RunLog.Post($"+{Mathf.RoundToInt(amount)} XP  {reason}", new Color(1f, 0.85f, 0.35f));
            while (XP >= XPToNext)
            {
                XP -= XPToNext;
                Level++;
                PendingLevels++;
                RunLog.Post($"LEVEL {Level}!  Upgrade ready", new Color(0.5f, 1f, 0.6f));
                LeveledUp?.Invoke(this);
            }
        }

        // ---------- cargo ----------

        /// <summary>Takes as much as fits; returns how much was taken.</summary>
        public int AddCargo(int amount)
        {
            int take = Mathf.Clamp(amount, 0, Capacity - Cargo);
            Cargo += take;
            return take;
        }

        /// <summary>Empties the hold (on sinking or delivery) and returns what was in it.</summary>
        public int TakeAllCargo()
        {
            int c = Cargo;
            Cargo = 0;
            return c;
        }

        // ---------- loadout ----------

        /// <summary>Push the loadout onto the ship. <paramref name="rebuild"/> regenerates the model
        /// (needed when guns, fittings or the hull change).</summary>
        public void ApplyLoadout(bool rebuild, bool fillHealth)
        {
            var L = loadout;
            var spec = L.Spec;

            Builder.length = spec.length; Builder.beam = spec.beam;
            Builder.freeboard = spec.freeboard; Builder.draft = spec.draft;
            Builder.mastCount = spec.masts; Builder.mastHeight = spec.mastHeight;
            Builder.cannonsPerSide = L.CannonsPerSide;
            Builder.chaseCannons = L.HasChase;
            Builder.swivelGuns = L.HasSwivels;
            Builder.mortar = L.HasMortar;
            Builder.ram = L.ram;
            if (rebuild && Builder.IsBuilt)
            {
                Builder.Rebuild();
                var buoy = GetComponent<ShipBuoyancy>();
                if (buoy) buoy.GeneratePoints();
            }

            var rb = GetComponent<Rigidbody>();
            if (rb) rb.mass = spec.mass;

            Ship.sailSpeeds = new[] { 0f, spec.halfSail, spec.fullSail };
            Ship.turnRate = spec.turnRate;
            Ship.ramDamagePerMps = baseRamDamage * L.ramMul;

            Health.SetMaxHealth(spec.health * L.healthMul, fillHealth);
            Health.regenPerSecond = baseRegen + L.regen;

            if (Weapons)
            {
                Weapons.broadsideReload = baseBroadsideReload * L.reloadMul;
                Weapons.chaseReload = baseChaseReload * L.reloadMul;
                Weapons.swivelReload = baseSwivelReload * L.reloadMul;
                Weapons.mortarReload = baseMortarReload * L.reloadMul;
                Weapons.broadsideDamage = baseBroadsideDamage * L.damageMul;
                Weapons.chaseDamage = baseChaseDamage * L.damageMul;
                Weapons.swivelDamage = baseSwivelDamage * L.damageMul;
                Weapons.mortarDamage = baseMortarDamage * L.damageMul;
                Weapons.mortarMaxRange = baseMortarRange * L.mortarRangeMul;
                Weapons.fireShot = L.fireShot;
                Weapons.autoBroadside = L.autoBroadside;
                Weapons.autoChase = L.autoChase && L.HasChase;
                Weapons.autoSwivel = L.autoSwivel && L.HasSwivels;
                Weapons.autoMortar = L.autoMortar && L.HasMortar;
                Weapons.spotRange = L.spotRange;
            }
        }
    }
}
