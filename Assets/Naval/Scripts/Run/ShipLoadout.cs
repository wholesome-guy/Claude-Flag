using System;
using UnityEngine;

namespace Naval
{
    public enum HullTier { Sloop, Brig, Frigate }

    /// <summary>Base numbers for each hull size. "New hull" cards move a captain up a tier.</summary>
    public struct HullSpec
    {
        public string name;
        public float length, beam, freeboard, draft, mastHeight, mass;
        public int masts, cannonsPerSide, maxExtraCannons, cargoCapacity;
        public float health, halfSail, fullSail, turnRate;
        public bool swivels, chase, mortar; // fitted as standard on this hull

        public static HullSpec Of(HullTier t) => t switch
        {
            HullTier.Sloop => new HullSpec
            {
                name = "Sloop", length = 24f, beam = 7f, freeboard = 2f, draft = 2f, masts = 2, mastHeight = 24f, mass = 700f,
                cannonsPerSide = 5, maxExtraCannons = 2, cargoCapacity = 100,
                health = 220f, halfSail = 8.5f, fullSail = 16f, turnRate = 30f,
            },
            HullTier.Brig => new HullSpec
            {
                name = "Brig", length = 32f, beam = 8.5f, freeboard = 2.3f, draft = 2.3f, masts = 2, mastHeight = 27f, mass = 1000f,
                cannonsPerSide = 7, maxExtraCannons = 2, cargoCapacity = 130,
                health = 340f, halfSail = 8f, fullSail = 15f, turnRate = 25f, swivels = true,
            },
            _ => new HullSpec
            {
                name = "Frigate", length = 40f, beam = 10.5f, freeboard = 2.8f, draft = 2.7f, masts = 3, mastHeight = 31f, mass = 1400f,
                cannonsPerSide = 9, maxExtraCannons = 3, cargoCapacity = 160,
                health = 480f, halfSail = 7.5f, fullSail = 14f, turnRate = 20f, swivels = true, chase = true, mortar = true,
            },
        };
    }

    /// <summary>
    /// Everything that makes one captain's ship theirs this run: the hull plus every card and trinket.
    /// Plain data, so it can be sent over the network later.
    /// </summary>
    [Serializable]
    public class ShipLoadout
    {
        public HullTier hull = HullTier.Sloop;
        public int extraCannons;
        public bool ram, chase, swivels, mortar, fireShot;
        /// <summary>Barrel kinds carried (1 fire, 2 fragment, 4 oil). Every hull has a rack of fire barrels.</summary>
        public int barrelKinds = 1;
        public float barrelReloadMul = 1f;
        public int barrelsPerDrop = 1;
        /// <summary>Shrapnel Shells: mortar shells burst into fragments over the target.</summary>
        public bool clusterMortar;
        /// <summary>Auto-fire crews: these guns fire by themselves.</summary>
        public bool autoBroadside, autoChase, autoSwivel, autoMortar;
        /// <summary>Multiplies how far floating loot is pulled in from.</summary>
        public float lootPullMul = 1f;
        /// <summary>Spotter card: range (m) at which aiming marks a target for the crews. 0 = none.</summary>
        public float spotRange;

        public float damageMul = 1f, reloadMul = 1f, healthMul = 1f, speedMul = 1f, turnMul = 1f;
        public float mortarRangeMul = 1f, ramMul = 1f;
        public float regen;
        public int cargoBonus;
        public float skillXpMul = 1f;
        /// <summary>All XP (Cursed Doubloon, Pirate King's Crown, XP cards) and XP from kills only (Gold-Beaked Parrot, Bounty cards).</summary>
        public float xpMul = 1f, killXpMul = 1f;
        /// <summary>Barrel damage (Powder Keg, cards).</summary>
        public float barrelMul = 1f;
        [Tooltip("How long a gust holds at its peak: the perfect-trim window.")]
        public float trimWindow = 1f;
        public float boostMul = 1f;

        /// <summary>Incoming damage is multiplied by this (Iron Bands, Iron Rivets).</summary>
        public float damageTakenMul = 1f;
        /// <summary>Share of max hull repaired for each ship you sink (Plunderer, Kraken Tooth).</summary>
        public float healOnKill;
        /// <summary>Rock damage multiplier (Copper Sheathing, Barnacled Bell) and close-shave XP multiplier.</summary>
        public float rockDamageMul = 1f, shaveXpMul = 1f;
        /// <summary>Running Wind: extra top speed while an enemy is behind you.</summary>
        public float chasedSpeed;
        /// <summary>Last Stand: below 35% hull, reload faster and take less damage.</summary>
        public bool lastStand;
        /// <summary>Salvager: loot gives triple XP and repairs the hull.</summary>
        public bool salvager;
        /// <summary>Luck: each point adds 1% to the goddess's blessing on card offers.</summary>
        public float luck;
        /// <summary>Extra cards in every offer (Captain's Logbook).</summary>
        public int extraOffers;

        public HullSpec Spec => HullSpec.Of(hull);
        public int CannonsPerSide => Spec.cannonsPerSide + Mathf.Min(extraCannons, Spec.maxExtraCannons);
        public bool HasChase => chase || Spec.chase;
        public bool HasSwivels => swivels || Spec.swivels;
        public bool HasMortar => mortar || Spec.mortar;
        public bool HasBarrels => barrelKinds != 0;
        public int CargoCapacity => Spec.cargoCapacity + cargoBonus;
    }
}
