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

        // ---------- conditional effects (worked out by CaptainPerks) ----------
        // Damage multipliers below act on hits this ship deals (the host applies them).

        /// <summary>Different trinkets worn this voyage (set when trinkets are applied).</summary>
        public int trinketsWorn;
        /// <summary>Damage added per trinket worn (Magpie Charm).</summary>
        public float damagePerTrinket;
        /// <summary>Hits on burning ships.</summary>
        public float burningDamageMul = 1f;
        /// <summary>In rain, storm or hurricane: damage dealt, extra top speed, hull repaired per second.</summary>
        public float stormDamageMul = 1f, stormSpeed, stormRegen;
        /// <summary>At night: damage dealt, damage taken, hull repaired per second.</summary>
        public float nightDamageMul = 1f, nightTakenMul = 1f, nightRegen;
        /// <summary>Hits on ships below 30% hull.</summary>
        public float executeMul = 1f;
        /// <summary>Own hull above 90%.</summary>
        public float fullHullDamageMul = 1f;
        /// <summary>Hull repaired per second while below half hull.</summary>
        public float lowHullRegen;
        /// <summary>Hits on ships over 150 m away / within 60 m.</summary>
        public float farDamageMul = 1f, nearDamageMul = 1f;
        /// <summary>Chance for a hit to deal triple damage.</summary>
        public float critChance;
        /// <summary>After a kill: seconds of frenzy, extra top speed and reload multiplier while it lasts.</summary>
        public float frenzyTime, frenzySpeed, frenzyReloadMul = 1f;
        /// <summary>Share of damage taken from an enemy that is dealt back to it.</summary>
        public float thorns;
        /// <summary>Share of damage dealt repaired on your own hull.</summary>
        public float lifesteal;
        /// <summary>Chance to shrug off a hit completely.</summary>
        public float dodge;
        /// <summary>Seconds between blocked hits (0 = none).</summary>
        public float wardInterval;
        /// <summary>While chased: damage taken multiplier and reload multiplier.</summary>
        public float chasedTakenMul = 1f, chasedReloadMul = 1f;
        /// <summary>Mortar blast size, extra shells per salvo, own mortar and swivel reload.</summary>
        public float mortarRadiusMul = 1f, mortarReloadMul = 1f;
        public int extraShells;
        public float swivelRangeMul = 1f;
        /// <summary>Cannon and chase shot speed (flatter and longer reaching).</summary>
        public float shotSpeedMul = 1f;
        /// <summary>Chance for each cannon to fire a second ball.</summary>
        public float doubleShot;
        /// <summary>Ramming sets the ship on fire / reloads every gun.</summary>
        public bool ramFire, ramReload;
        /// <summary>How far barrels are thrown astern.</summary>
        public float barrelThrow = 1f;
        /// <summary>Helper serpent: strength (0 = none), how often it strikes, and Leviathan's Hunger.</summary>
        public float leviathan, leviathanRate = 1f;
        public int leviathanHunger;
        /// <summary>Cargo added to your hold for every ship you sink.</summary>
        public int cargoOnKill;
        /// <summary>Damage added for every 25 cargo in the hold (War Chest).</summary>
        public float warChest;
        /// <summary>A perfect sail trim reloads the broadsides.</summary>
        public bool trimReload;
        /// <summary>Damage multiplier while a sail-trim boost is on.</summary>
        public float trimDamageMul = 1f;
        /// <summary>Damage of the blast when this ship sinks (0 = none).</summary>
        public float deathBlast;
        /// <summary>Once a voyage, a killing blow leaves this share of hull instead (0 = none).</summary>
        public float secondWind;
        /// <summary>Gun crews' range multiplier.</summary>
        public float autoRangeMul = 1f;
        /// <summary>Aura: this ship and crewmates within 150 m deal this much more damage.</summary>
        public float warDrums;
        /// <summary>Aura: this ship and crewmates within 120 m repair this much hull per second.</summary>
        public float surgeon;
        /// <summary>Once-a-voyage abilities on F: leap into the air, or dive under the sea.</summary>
        public bool fly, dive;
        /// <summary>One-time summons on E (see <see cref="Summons"/>): charges of each.</summary>
        public int sumLeviathan, sumFury, sumWhale, sumKraken, sumGhost, sumZeus, sumFleet;
        /// <summary>Fleet Support copies worn: how many and how strong the pirate ships it calls are.</summary>
        public int fleetSupport;

        // ---------- weapons added 29 Dec ----------
        /// <summary>Chain Shot: broadside hits slow ships. Carronades: harder, shorter, wider broadsides.</summary>
        public bool chainShot, carronade;
        /// <summary>Spar Torpedo: strength of the charge a ram sets off (0 = none).</summary>
        public float sparTorpedo;
        /// <summary>Harpoon Gun on the bow; Rocket Battery in the swivels.</summary>
        public bool harpoon, rockets;

        public HullSpec Spec => HullSpec.Of(hull);
        public int CannonsPerSide => Spec.cannonsPerSide + Mathf.Min(extraCannons, Spec.maxExtraCannons);
        public bool HasChase => chase || Spec.chase;
        public bool HasSwivels => swivels || Spec.swivels;
        public bool HasMortar => mortar || Spec.mortar;
        public bool HasBarrels => barrelKinds != 0;
        /// <summary>Holds are ten times the hull spec (29 Dec: holds should never be what stops a run's haul).</summary>
        public const int HoldScale = 10;
        public int CargoCapacity => (Spec.cargoCapacity + cargoBonus) * HoldScale;

        /// <summary>A copy to try a card on (the stats panel's preview). Every field is a value, so a shallow copy is a full one.</summary>
        public ShipLoadout Clone() => (ShipLoadout)MemberwiseClone();
    }
}
