using System;
using System.Collections.Generic;
using UnityEngine;

namespace Naval
{
    public class UpgradeCard
    {
        public string id, title, description;
        /// <summary>The card can only be offered from this level on, so leveling up widens the pool.</summary>
        public int minLevel = 1;
        public float weight = 1f;
        /// <summary>Changes guns, fittings or hull, so the ship model is rebuilt.</summary>
        public bool rebuild;
        public Func<ShipLoadout, bool> canOffer = _ => true;
        public Action<ShipLoadout> apply;
    }

    public static class UpgradeCards
    {
        public static readonly List<UpgradeCard> All = new()
        {
            new UpgradeCard
            {
                id = "guns", title = "Extra Guns", description = "+1 cannon on each side.", rebuild = true, weight = 1.2f,
                canOffer = L => L.extraCannons < L.Spec.maxExtraCannons, apply = L => L.extraCannons++,
            },
            // Auto-fire crews: guns that fire by themselves.
            new UpgradeCard
            {
                id = "autobroadside", title = "Gun Crew", description = "Your broadsides fire by themselves at any ship abeam.",
                weight = 1.8f,
                canOffer = L => !L.autoBroadside, apply = L => L.autoBroadside = true,
            },
            new UpgradeCard
            {
                id = "autochase", title = "Bow Gunners", description = "Chase guns on the bow that fire by themselves at ships ahead.",
                rebuild = true, weight = 1.4f,
                canOffer = L => !L.autoChase, apply = L => { L.chase = true; L.autoChase = true; },
            },
            new UpgradeCard
            {
                id = "autoswivel", title = "Swivel Gunners", description = "Swivel guns that fire by themselves at the nearest ship in range.",
                rebuild = true, weight = 1.4f,
                canOffer = L => !L.autoSwivel, apply = L => { L.swivels = true; L.autoSwivel = true; },
            },
            new UpgradeCard
            {
                id = "automortar", title = "Mortar Crew", description = "A deck mortar that lobs shells by itself at ships in range.",
                rebuild = true, minLevel = 4, weight = 1.2f,
                canOffer = L => !L.autoMortar && (L.HasMortar || L.hull != HullTier.Sloop), apply = L => { L.mortar = true; L.autoMortar = true; },
            },
            new UpgradeCard
            {
                id = "spotter", title = "Spotter", description = "Aim at a ship to mark it: your gun crews fire at it first. Range 260 m.",
                weight = 1.5f,
                canOffer = L => L.spotRange <= 0f && (L.autoBroadside || L.autoChase || L.autoSwivel || L.autoMortar),
                apply = L => L.spotRange = 260f,
            },
            new UpgradeCard
            {
                id = "longglass", title = "Long Glass", description = "Mark ships from 40% further away.",
                canOffer = L => L.spotRange > 0f, apply = L => L.spotRange *= 1.4f,
            },
            new UpgradeCard
            {
                id = "hooks", title = "Grappling Hooks", description = "Floating loot is pulled in from twice as far away.", weight = 0.6f,
                apply = L => L.lootPullMul *= 2f,
            },
            new UpgradeCard
            {
                id = "heavy", title = "Heavy Shot", description = "+20% damage on every gun.",
                // At most about 4 stacks: in playtests 6-7 stacks made the ship untouchable by mid-run.
                canOffer = L => L.damageMul < 2f, apply = L => L.damageMul *= 1.2f,
            },
            new UpgradeCard
            {
                id = "reload", title = "Quick Hands", description = "Reload 15% faster.",
                canOffer = L => L.reloadMul > 0.53f, apply = L => L.reloadMul *= 0.85f,
            },
            new UpgradeCard
            {
                id = "fire", title = "Fire Shot", description = "Cannonballs set ships on fire.", minLevel = 2, weight = 0.8f,
                canOffer = L => !L.fireShot, apply = L => L.fireShot = true,
            },
            new UpgradeCard
            {
                id = "ram", title = "Iron Ram", description = "Fit a ram to the bow. Ram ships bow-first at speed.", rebuild = true,
                canOffer = L => !L.ram, apply = L => L.ram = true,
            },
            new UpgradeCard
            {
                id = "ramplus", title = "Spiked Ram", description = "+40% ram damage.",
                canOffer = L => L.ram, apply = L => L.ramMul *= 1.4f,
            },
            new UpgradeCard
            {
                id = "swivel", title = "Swivel Mounts", description = "Fit swivel guns. Hold F to lock on, LMB to fire.", rebuild = true,
                canOffer = L => !L.HasSwivels, apply = L => L.swivels = true,
            },
            new UpgradeCard
            {
                id = "chase", title = "Chase Guns", description = "Fit bow chasers. Aim forward with RMB.", rebuild = true, minLevel = 2,
                canOffer = L => !L.HasChase, apply = L => L.chase = true,
            },
            new UpgradeCard
            {
                id = "mortar", title = "Deck Mortar", description = "Fit a mortar. Hold Q to aim, LMB to fire.", rebuild = true, minLevel = 4,
                canOffer = L => !L.HasMortar && L.hull != HullTier.Sloop, apply = L => L.mortar = true,
            },
            new UpgradeCard
            {
                id = "mortarrange", title = "Long Mortar", description = "+35% mortar range.",
                canOffer = L => L.HasMortar, apply = L => L.mortarRangeMul *= 1.35f,
            },
            new UpgradeCard
            {
                id = "hull", title = "New Hull", description = "Move up to a bigger ship: more guns, hull and hold. Slower to turn.",
                rebuild = true, minLevel = 3, weight = 1.4f,
                canOffer = L => L.hull != HullTier.Frigate, apply = L => L.hull++,
            },
            new UpgradeCard
            {
                id = "planks", title = "Oak Planking", description = "+20% hull strength, fully repaired.",
                apply = L => L.healthMul *= 1.2f,
            },
            new UpgradeCard
            {
                id = "winds", title = "Fair Winds", description = "+10% top speed.",
                apply = L => L.speedMul *= 1.1f,
            },
            new UpgradeCard
            {
                id = "rudder", title = "Sharp Rudder", description = "Turn 20% faster.", weight = 0.6f,
                apply = L => L.turnMul *= 1.2f,
            },
            new UpgradeCard
            {
                id = "carpenter", title = "Ship's Carpenter", description = "+30 hull repaired per second out of combat.",
                apply = L => L.regen += 3f,
            },
            new UpgradeCard
            {
                id = "hold", title = "Deep Hold", description = "+400 cargo space.", weight = 0.6f,
                apply = L => { L.cargoBonus += 40; },
            },
            new UpgradeCard
            {
                id = "sailmaster", title = "Sail Master", description = "Gusts hold their peak longer, and trim boosts are stronger.",
                apply = L => { L.trimWindow *= 1.35f; L.boostMul *= 1.15f; },
            },
            new UpgradeCard
            {
                id = "ironbands", title = "Iron Bands", description = "Take 12% less damage from everything.", weight = 1.1f,
                canOffer = L => L.damageTakenMul > 0.7f, apply = L => L.damageTakenMul *= 0.88f,
            },
            new UpgradeCard
            {
                id = "plunderer", title = "Plunderer", description = "Every ship you sink repairs 6% of your hull.",
                canOffer = L => L.healOnKill < 0.1f, apply = L => L.healOnKill += 0.06f,
            },
            new UpgradeCard
            {
                id = "copper", title = "Copper Sheathing", description = "Rocks hurt 75% less, and close shaves give +50% XP.",
                canOffer = L => L.rockDamageMul > 0.3f, apply = L => { L.rockDamageMul *= 0.25f; L.shaveXpMul *= 1.5f; },
            },
            new UpgradeCard
            {
                id = "runningwind", title = "Running Wind", description = "+20% top speed while an enemy ship is behind you.",
                canOffer = L => L.chasedSpeed <= 0f, apply = L => L.chasedSpeed += 0.2f,
            },
            new UpgradeCard
            {
                id = "laststand", title = "Last Stand", description = "Below 35% hull: reload 35% faster and take 15% less damage.", minLevel = 3,
                canOffer = L => !L.lastStand, apply = L => L.lastStand = true,
            },
            new UpgradeCard
            {
                id = "salvager", title = "Salvager", description = "Loot gives triple XP, and every crate repairs 3% hull.",
                canOffer = L => !L.salvager, apply = L => L.salvager = true,
            },
            // XP multipliers.
            new UpgradeCard
            {
                id = "study", title = "Quick Study", description = "+20% XP from everything.", weight = 1.1f,
                canOffer = L => L.xpMul < 1.7f, apply = L => L.xpMul *= 1.2f,
            },
            new UpgradeCard
            {
                id = "bounty", title = "Bounty Hunter", description = "+35% XP for every ship sunk.", minLevel = 2,
                canOffer = L => L.killXpMul < 2f, apply = L => L.killXpMul *= 1.35f,
            },
            new UpgradeCard
            {
                id = "oldsalt", title = "Wise Old Salt", description = "+40% XP from everything.", minLevel = 6, weight = 0.7f,
                canOffer = L => L.xpMul < 2.2f, apply = L => L.xpMul *= 1.4f,
            },
            // Mortar.
            new UpgradeCard
            {
                id = "shrapnel", title = "Shrapnel Shells", description = "Mortar shells burst high over the target and rain fragments over a wide circle.",
                minLevel = 4, weight = 1.2f,
                canOffer = L => L.HasMortar && !L.clusterMortar, apply = L => L.clusterMortar = true,
            },
            // Barrels.
            new UpgradeCard
            {
                id = "fragkegs", title = "Nail Kegs", description = "Carry fragment barrels too: a huge blast of nails. Look astern, LMB to drop, hold R to switch.",
                weight = 1.1f,
                canOffer = L => (L.barrelKinds & 2) == 0, apply = L => L.barrelKinds |= 2,
            },
            new UpgradeCard
            {
                id = "oilcasks", title = "Oil Casks", description = "Carry oil barrels too: ships in the slick slide and lose their steering. Fire lights it.",
                minLevel = 2, weight = 1.1f,
                canOffer = L => (L.barrelKinds & 4) == 0, apply = L => L.barrelKinds |= 4,
            },
            new UpgradeCard
            {
                id = "fireship", title = "Fire Ships", description = "Carry fire ships too: a blazing raft sails at the nearest enemy and explodes.",
                minLevel = 3, weight = 1.1f,
                canOffer = L => (L.barrelKinds & 8) == 0, apply = L => L.barrelKinds |= 8,
            },
            new UpgradeCard
            {
                id = "smokepots", title = "Smoke Pots", description = "Carry smoke barrels too: enemies can't fire through the cloud for 14 s.",
                minLevel = 2, weight = 1f,
                canOffer = L => (L.barrelKinds & 16) == 0, apply = L => L.barrelKinds |= 16,
            },
            // Weapons added 29 Dec.
            new UpgradeCard
            {
                id = "chainshot", title = "Chain Shot", description = "Broadside hits slow ships by 35% for 4 s.", weight = 1.1f,
                canOffer = L => !L.chainShot, apply = L => L.chainShot = true,
            },
            new UpgradeCard
            {
                id = "carronade", title = "Carronades", description = "Broadsides hit 70% harder, but reach 30% shorter and spread wider.",
                minLevel = 3, weight = 0.9f,
                canOffer = L => !L.carronade, apply = L => L.carronade = true,
            },
            new UpgradeCard
            {
                id = "spartorpedo", title = "Spar Torpedo", description = "Ramming a ship sets off a charge for heavy damage. Recharges in 10 s.",
                minLevel = 2, weight = 1f,
                canOffer = L => L.ram && L.sparTorpedo <= 0f, apply = L => L.sparTorpedo = 1f,
            },
            new UpgradeCard
            {
                id = "harpoon", title = "Harpoon Gun", description = "Aim ahead to fire a bow harpoon that reels a ship in for 3 s. Reloads in 8 s.",
                rebuild = true, minLevel = 3, weight = 1f,
                canOffer = L => !L.harpoon, apply = L => { L.chase = true; L.harpoon = true; },
            },
            new UpgradeCard
            {
                id = "rockets", title = "Rocket Battery", description = "Swivel guns fire 3 wild rockets that burst and set ships burning.",
                rebuild = true, minLevel = 4, weight = 1f,
                canOffer = L => !L.rockets, apply = L => { L.swivels = true; L.rockets = true; },
            },
            new UpgradeCard
            {
                id = "powdermonkeys", title = "Powder Monkeys", description = "Barrels reload 30% faster and go over two at a time.", minLevel = 3,
                canOffer = L => L.barrelsPerDrop < 2, apply = L => { L.barrelsPerDrop = 2; L.barrelReloadMul *= 0.7f; },
            },
            new UpgradeCard
            {
                id = "blackpowder", title = "Black Powder", description = "+40% barrel damage.",
                canOffer = L => L.barrelMul < 2f, apply = L => L.barrelMul *= 1.4f,
            },
            new UpgradeCard
            {
                id = "luckycoin", title = "Lucky Coin", description = "+15 luck. Fortune turns your way.", weight = 0.8f,
                canOffer = L => L.luck < 40f, apply = L => L.luck += 15f,
            },
            // ---------- patch 6 ----------
            // Guns.
            new UpgradeCard
            {
                id = "longswivels", title = "Long Swivels", description = "Swivel guns reach 40% further.", minLevel = 2,
                canOffer = L => L.HasSwivels && L.swivelRangeMul < 1.9f, apply = L => L.swivelRangeMul *= 1.4f,
            },
            new UpgradeCard
            {
                id = "doubleload", title = "Double Load", description = "Each cannon has a 20% chance to fire a second ball.", minLevel = 2,
                canOffer = L => L.doubleShot < 0.6f, apply = L => L.doubleShot += 0.2f,
            },
            new UpgradeCard
            {
                id = "longbarrels", title = "Long Barrels", description = "Cannonballs fly 20% faster, so they reach further.",
                canOffer = L => L.shotSpeedMul < 1.4f, apply = L => L.shotSpeedMul *= 1.2f,
            },
            new UpgradeCard
            {
                id = "heatedshot", title = "Heated Shot", description = "+35% damage to burning ships.", minLevel = 3,
                canOffer = L => L.fireShot && L.burningDamageMul < 1.5f, apply = L => L.burningDamageMul *= 1.35f,
            },
            new UpgradeCard
            {
                id = "marksman", title = "Marksman", description = "+30% damage to ships over 150 m away.", minLevel = 2,
                canOffer = L => L.farDamageMul < 1.5f, apply = L => L.farDamageMul *= 1.3f,
            },
            new UpgradeCard
            {
                id = "pointblank", title = "Point Blank", description = "+30% damage to ships within 60 m.",
                canOffer = L => L.nearDamageMul < 1.5f, apply = L => L.nearDamageMul *= 1.3f,
            },
            new UpgradeCard
            {
                id = "coupdegrace", title = "Coup de Grace", description = "+50% damage to ships below 30% hull.", minLevel = 3,
                canOffer = L => L.executeMul < 1.6f, apply = L => L.executeMul *= 1.5f,
            },
            new UpgradeCard
            {
                id = "luckyshot", title = "Lucky Shot", description = "10% chance for a hit to deal triple damage.", minLevel = 2,
                canOffer = L => L.critChance < 0.25f, apply = L => L.critChance += 0.1f,
            },
            new UpgradeCard
            {
                id = "crowsnest", title = "Crow's Nest", description = "Gun crews fire at ships 30% further away.", weight = 0.8f,
                canOffer = L => (L.autoBroadside || L.autoChase) && L.autoRangeMul < 1.6f, apply = L => L.autoRangeMul *= 1.3f,
            },
            // Mortar.
            new UpgradeCard
            {
                id = "bigshells", title = "Big Shells", description = "Mortar blasts are 40% wider.", minLevel = 4,
                canOffer = L => L.HasMortar && L.mortarRadiusMul < 1.8f, apply = L => L.mortarRadiusMul *= 1.4f,
            },
            new UpgradeCard
            {
                id = "extrashell", title = "Extra Shell", description = "The mortar fires one more shell every salvo.", minLevel = 5, weight = 0.8f,
                canOffer = L => L.HasMortar && L.extraShells < 2, apply = L => L.extraShells++,
            },
            new UpgradeCard
            {
                id = "mortardrill", title = "Mortar Drill", description = "The mortar reloads 30% faster.", minLevel = 4,
                canOffer = L => L.HasMortar && L.mortarReloadMul > 0.55f, apply = L => L.mortarReloadMul *= 0.7f,
            },
            // Ram and barrels.
            new UpgradeCard
            {
                id = "fireram", title = "Fire Ram", description = "Ramming a ship sets it on fire.", minLevel = 2,
                canOffer = L => L.ram && !L.ramFire, apply = L => L.ramFire = true,
            },
            new UpgradeCard
            {
                id = "ramreload", title = "Ram and Reload", description = "Ramming a ship reloads every gun at once.", minLevel = 2,
                canOffer = L => L.ram && !L.ramReload, apply = L => L.ramReload = true,
            },
            new UpgradeCard
            {
                id = "casktoss", title = "Cask Toss", description = "Barrels are thrown twice as far astern.",
                canOffer = L => L.barrelThrow < 1.9f, apply = L => L.barrelThrow *= 2f,
            },
            // Weather, night, hull.
            new UpgradeCard
            {
                id = "stormrider", title = "Storm Rider", description = "In rain or storm: +15% top speed and +20% damage.",
                canOffer = L => L.stormDamageMul < 1.3f, apply = L => { L.stormSpeed += 0.15f; L.stormDamageMul *= 1.2f; },
            },
            new UpgradeCard
            {
                id = "raincatchers", title = "Rain Catchers", description = "In rain or storm: +30 hull repaired per second.",
                canOffer = L => L.stormRegen < 3f, apply = L => L.stormRegen += 3f,
            },
            new UpgradeCard
            {
                id = "nightraiders", title = "Night Raiders", description = "At night: +25% damage and take 10% less damage.",
                canOffer = L => L.nightDamageMul < 1.3f, apply = L => { L.nightDamageMul *= 1.25f; L.nightTakenMul *= 0.9f; },
            },
            new UpgradeCard
            {
                id = "proudcolours", title = "Proud Colours", description = "+20% damage while your hull is above 90%.",
                canOffer = L => L.fullHullDamageMul < 1.3f, apply = L => L.fullHullDamageMul *= 1.2f,
            },
            new UpgradeCard
            {
                id = "ballast", title = "Ballast Stones", description = "Take 15% less damage, but 5% slower.",
                canOffer = L => L.damageTakenMul > 0.7f, apply = L => { L.damageTakenMul *= 0.85f; L.speedMul *= 0.95f; },
            },
            new UpgradeCard
            {
                id = "glasscannon", title = "Glass Cannon", description = "+35% gun damage, but 20% less hull.", minLevel = 4, weight = 0.8f,
                canOffer = L => L.healthMul > 0.7f && L.damageMul < 2.2f, apply = L => { L.damageMul *= 1.35f; L.healthMul *= 0.8f; },
            },
            new UpgradeCard
            {
                id = "studdingsails", title = "Studding Sails", description = "+12% top speed, but turn 8% slower.",
                canOffer = L => L.speedMul < 1.6f, apply = L => { L.speedMul *= 1.12f; L.turnMul *= 0.92f; },
            },
            // Being chased.
            new UpgradeCard
            {
                id = "cornered", title = "Cornered", description = "While chased, take 25% less damage.",
                canOffer = L => L.chasedTakenMul > 0.7f, apply = L => L.chasedTakenMul *= 0.75f,
            },
            new UpgradeCard
            {
                id = "sterngunners", title = "Stern Gunners", description = "While chased, reload 25% faster.", minLevel = 2,
                canOffer = L => L.chasedReloadMul > 0.7f, apply = L => L.chasedReloadMul *= 0.75f,
            },
            // Kills and plunder.
            new UpgradeCard
            {
                id = "bloodlust", title = "Bloodlust", description = "After a kill: reload 30% faster and +15% top speed for 8 s.", minLevel = 2,
                canOffer = L => L.frenzyReloadMul > 0.6f, apply = L => { L.frenzyTime = Mathf.Max(L.frenzyTime, 8f); L.frenzyReloadMul *= 0.7f; L.frenzySpeed += 0.15f; },
            },
            new UpgradeCard
            {
                id = "cargonet", title = "Cargo Net", description = "Every ship you sink adds 8 cargo to your hold.",
                canOffer = L => L.cargoOnKill < 16, apply = L => L.cargoOnKill += 8,
            },
            new UpgradeCard
            {
                id = "warchest", title = "War Chest", description = "+10% damage for every 25 cargo in your hold (up to +60%).", minLevel = 3,
                canOffer = L => L.warChest <= 0f, apply = L => L.warChest += 0.1f,
            },
            // Defence.
            new UpgradeCard
            {
                id = "spikedhull", title = "Spiked Hull", description = "Enemies that hit you take 25% of that damage back.", minLevel = 3,
                canOffer = L => L.thorns < 0.4f, apply = L => L.thorns += 0.25f,
            },
            new UpgradeCard
            {
                id = "leeches", title = "Bilge Leeches", description = "Repair hull equal to 5% of the damage you deal.", minLevel = 3,
                canOffer = L => L.lifesteal < 0.12f, apply = L => L.lifesteal += 0.05f,
            },
            new UpgradeCard
            {
                id = "weathereye", title = "Weather Eye", description = "10% chance to dodge a hit completely.", minLevel = 2,
                canOffer = L => L.dodge < 0.2f, apply = L => L.dodge += 0.1f,
            },
            new UpgradeCard
            {
                id = "seaward", title = "Sea Ward", description = "Every 20 s, the next hit on you is blocked.", minLevel = 4, weight = 0.8f,
                canOffer = L => L.wardInterval <= 0f || L.wardInterval > 20f, apply = L => L.wardInterval = L.wardInterval > 0f ? Mathf.Min(L.wardInterval, 20f) * 0.75f : 20f,
            },
            new UpgradeCard
            {
                id = "deadmanschest", title = "Dead Man's Chest", description = "If your ship sinks, it blows up: 1,500 damage to ships within 45 m.", minLevel = 3, weight = 0.7f,
                canOffer = L => L.deathBlast <= 0f, apply = L => L.deathBlast = 150f,
            },
            new UpgradeCard
            {
                id = "secondwind", title = "Second Wind", description = "Once a voyage, a killing blow leaves you at 25% hull instead.", minLevel = 6, weight = 0.8f,
                canOffer = L => L.secondWind <= 0f, apply = L => L.secondWind = 0.25f,
            },
            // Sailing skill.
            new UpgradeCard
            {
                id = "gustgunners", title = "Gust Gunners", description = "A perfect sail trim reloads your broadsides at once.",
                canOffer = L => !L.trimReload, apply = L => L.trimReload = true,
            },
            new UpgradeCard
            {
                id = "powderwind", title = "Powder Wind", description = "+20% damage while a sail-trim boost is on.",
                canOffer = L => L.trimDamageMul < 1.3f, apply = L => L.trimDamageMul *= 1.2f,
            },
            // Crew (co-op): auras that also work alone.
            new UpgradeCard
            {
                id = "wardrums", title = "War Drums", description = "You and crewmates within 150 m deal 10% more damage.",
                canOffer = L => L.warDrums < 0.2f, apply = L => L.warDrums += 0.1f,
            },
            new UpgradeCard
            {
                id = "surgeon", title = "Ship's Surgeon", description = "You and crewmates within 120 m repair 15 hull per second.", minLevel = 2,
                canOffer = L => L.surgeon < 3f, apply = L => L.surgeon += 1.5f,
            },
            // The helper serpent.
            // Abilities: press E to use; one use per card (it can be picked again).
            new UpgradeCard
            {
                id = "fly", title = "Kite Rig", description = "One use: press E and your ship leaps 20 m into the air for 6 s (your guns still fire), then lands with a crash that shoves and batters nearby ships.",
                minLevel = 2, weight = 1.1f,
                canOffer = L => !L.fly, apply = L => L.fly = true,
            },
            new UpgradeCard
            {
                id = "dive", title = "Diving Bell", description = "One use: press E and your ship dives under the sea for 5 s, where nothing can hit it.",
                minLevel = 2, weight = 1.1f,
                canOffer = L => !L.dive, apply = L => L.dive = true,
            },
            // More cards (27 Dec, evening): mixes of existing effects.
            new UpgradeCard
            {
                id = "seadoggrit", title = "Sea Dog's Grit", description = "+15% hull, and below half hull repair 10 hull per second.", minLevel = 2,
                canOffer = L => L.lowHullRegen < 2f, apply = L => { L.healthMul *= 1.15f; L.lowHullRegen += 1f; },
            },
            new UpgradeCard
            {
                id = "privateer", title = "Privateer's Charter", description = "+20% XP from sinking ships, and each one adds 4 cargo to your hold.", minLevel = 2,
                canOffer = L => L.cargoOnKill < 16, apply = L => { L.killXpMul *= 1.2f; L.cargoOnKill += 4; },
            },
            new UpgradeCard
            {
                id = "thunderguns", title = "Thunder Guns", description = "+15% chance a gun fires twice, and your shot flies 15% faster.", minLevel = 4,
                canOffer = L => L.doubleShot < 0.6f, apply = L => { L.doubleShot += 0.15f; L.shotSpeedMul *= 1.15f; },
            },
            new UpgradeCard
            {
                id = "ironhide", title = "Iron Hide", description = "Take 12% less damage, but sail 8% slower.", minLevel = 3,
                canOffer = L => L.damageTakenMul > 0.6f, apply = L => { L.damageTakenMul *= 0.88f; L.speedMul *= 0.92f; },
            },
            new UpgradeCard
            {
                id = "galeforce", title = "Gale Force", description = "+10% top speed; while chased, reload 10% faster.", minLevel = 2,
                canOffer = L => L.speedMul < 1.6f, apply = L => { L.speedMul *= 1.1f; L.chasedReloadMul *= 0.9f; },
            },
            new UpgradeCard
            {
                id = "bloodtide", title = "Blood Tide", description = "Repair hull equal to 3% of the damage you deal, and +5% damage.", minLevel = 5,
                canOffer = L => L.lifesteal < 0.12f, apply = L => { L.lifesteal += 0.03f; L.damageMul *= 1.05f; },
            },
            // One-time summons (Summons.cs): each card is one charge, used with E when you're in a deep mess.
            new UpgradeCard
            {
                id = "leviathan", title = "Leviathan's Call", description = "One use: press E to blow the horn. A sea serpent rises and strikes the nearest enemies 5 times, knocking them about.",
                minLevel = 4, weight = 0.9f,
                canOffer = L => L.sumLeviathan < 2, apply = L => L.sumLeviathan++,
            },
            new UpgradeCard
            {
                id = "leviathanhunger", title = "Leviathan's Hunger", description = "One use: press E and an enraged, bigger serpent strikes 8 times, faster and harder.", minLevel = 6, weight = 0.7f,
                canOffer = L => L.sumFury < 1, apply = L => L.sumFury++,
            },
            new UpgradeCard
            {
                id = "mobydick", title = "Moby Dick", description = "One use: press E. The white whale breaches 3 times and crashes down on your enemies, battering everything nearby.",
                minLevel = 5, weight = 0.8f,
                canOffer = L => L.sumWhale < 2, apply = L => L.sumWhale++,
            },
            new UpgradeCard
            {
                id = "krakenpact", title = "Kraken's Pact", description = "One use: press E. Kraken arms rise from the deep and slam down on the nearest enemies 6 times.",
                minLevel = 4, weight = 0.8f,
                canOffer = L => L.sumKraken < 2, apply = L => L.sumKraken++,
            },
            new UpgradeCard
            {
                id = "ghostship", title = "Ghost Ship", description = "One use: press E. A spectral galleon rises beside you for 20 s and fires broadsides at your enemies.",
                minLevel = 3, weight = 0.8f,
                canOffer = L => L.sumGhost < 2, apply = L => L.sumGhost++,
            },
            new UpgradeCard
            {
                id = "zeus", title = "Zeus's Prayer", description = "One use: press E. Lightning strikes the nearest enemies 6 times in quick succession.",
                minLevel = 3, weight = 0.8f,
                canOffer = L => L.sumZeus < 2, apply = L => L.sumZeus++,
            },
        };

        /// <summary>Up to <paramref name="count"/> different cards this captain can take, picked by weight.</summary>
        public static UpgradeCard Get(string id) => All.Find(x => x.id == id);

        /// <summary>Cards that add a new weapon or ammunition. Each is taken once (its canOffer says no after),
        /// and every offer holds one while any are left: the 29 Dec run reached level 52 with few weapons.</summary>
        public static readonly HashSet<string> WeaponIds = new()
        {
            "autobroadside", "autochase", "autoswivel", "automortar", "fire", "ram", "swivel", "chase", "mortar",
            "shrapnel", "fragkegs", "oilcasks", "fireship", "smokepots", "chainshot", "carronade", "spartorpedo",
            "harpoon", "rockets",
        };
        public static bool IsWeapon(UpgradeCard card) => card != null && WeaponIds.Contains(card.id);

        /// <summary>Cards offered in this captain's last two rolls. None of them comes back in the next roll, the
        /// rule targets already follow: no card twice in a row (XXY) or after one roll's pause (XYX).</summary>
        static readonly Dictionary<Captain, List<HashSet<string>>> recentOffers = new();
        const int RecentRolls = 2;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetRecent() => recentOffers.Clear();

        static bool OfferedRecently(Captain c, string id)
        {
            if (c == null || !recentOffers.TryGetValue(c, out var list)) return false;
            foreach (var set in list) if (set.Contains(id)) return true;
            return false;
        }

        static void Remember(Captain c, List<UpgradeCard> picks)
        {
            if (c == null) return;
            if (!recentOffers.TryGetValue(c, out var list)) recentOffers[c] = list = new List<HashSet<string>>();
            var set = new HashSet<string>();
            foreach (var p in picks) set.Add(p.id);
            list.Add(set);
            while (list.Count > RecentRolls) list.RemoveAt(0);
        }

        static UpgradeCard Draw(List<UpgradeCard> pool)
        {
            float total = 0f;
            foreach (var card in pool) total += card.weight;
            float r = UnityEngine.Random.value * total;
            int i = 0;
            for (; i < pool.Count - 1; i++)
            {
                r -= pool[i].weight;
                if (r <= 0f) break;
            }
            var pick = pool[i];
            pool.RemoveAt(i);
            return pick;
        }

        /// <summary>Up to <paramref name="count"/> different cards this captain can take, picked by weight: one
        /// weapon while any are left, and nothing from the last two offers unless the deck runs short.</summary>
        public static List<UpgradeCard> Roll(Captain c, int count)
        {
            var fresh = new List<UpgradeCard>();
            var stale = new List<UpgradeCard>();
            foreach (var card in All)
                if (c.Level >= card.minLevel && card.canOffer(c.loadout)) (OfferedRecently(c, card.id) ? stale : fresh).Add(card);
            var picks = new List<UpgradeCard>();
            // The weapon slot: a fresh weapon if there is one, else a recent one (a weapon beats a repeat stat card).
            var weapons = fresh.FindAll(IsWeapon);
            if (weapons.Count == 0) weapons = stale.FindAll(IsWeapon);
            if (weapons.Count > 0 && count > 0)
            {
                var w = Draw(weapons);
                picks.Add(w);
                fresh.Remove(w); stale.Remove(w);
            }
            while (picks.Count < count && fresh.Count > 0) picks.Add(Draw(fresh));
            // A thin deck late in a run: fill from the recent cards rather than offer fewer.
            while (picks.Count < count && stale.Count > 0) picks.Add(Draw(stale));
            // Shuffle, so the weapon is not always the first card.
            for (int i = picks.Count - 1; i > 0; i--) { int j = UnityEngine.Random.Range(0, i + 1); (picks[i], picks[j]) = (picks[j], picks[i]); }
            return picks;
        }

        // ---------- the sea goddess's blessing ----------

        /// <summary>Chance that one card in an offer is the one this captain's situation calls for.</summary>
        public const float BaseBlessing = 0.2f;
        public static float BlessingChance(Captain c) => Mathf.Clamp01(BaseBlessing + c.loadout.luck / 100f);

        /// <summary>
        /// Roll an offer; sometimes (more often with luck) the goddess swaps one card for what the
        /// captain needs right now. <paramref name="blessed"/> is that card's index (-1 if none).
        /// </summary>
        public static List<UpgradeCard> Roll(Captain c, int count, out int blessed, out string blessing)
        {
            var picks = Roll(c, count);
            blessed = -1; blessing = null;
            if (picks.Count > 0 && UnityEngine.Random.value < BlessingChance(c))
            {
                foreach (var (id, why) in Needs(c))
                {
                    var card = Get(id);
                    if (card == null || c.Level < card.minLevel || !card.canOffer(c.loadout)) continue;
                    int at = picks.IndexOf(card);
                    // The goddess follows the no-repeat rule too, unless the card is already in this offer.
                    if (at < 0 && OfferedRecently(c, id)) continue;
                    if (at < 0)
                    {
                        // Never swap out the offer's only weapon.
                        var slots = new List<int>();
                        for (int k = 0; k < picks.Count; k++) if (!IsWeapon(picks[k]) || IsWeapon(card)) slots.Add(k);
                        if (slots.Count == 0) continue;
                        at = slots[UnityEngine.Random.Range(0, slots.Count)];
                        picks[at] = card;
                    }
                    blessed = at; blessing = why;
                    break;
                }
            }
            Remember(c, picks);
            return picks;
        }

        /// <summary>What this captain needs right now, most urgent first, with the reason shown on the card.</summary>
        static IEnumerable<(string id, string why)> Needs(Captain c)
        {
            var L = c.loadout;
            float hp = c.Health ? c.Health.Normalized : 1f;
            Vector3 p = c.transform.position;
            int near = 0;
            foreach (var h in Health.All)
                if (h != null && !h.IsDead && h.team != c.Health.team && !h.GetComponent<Captain>() && Ballistics.FlatDistance(h.transform.position, p) < 300f) near++;

            if (hp < 0.4f)
            {
                yield return ("planks", "Your hull is breaking");
                yield return ("surgeon", "Your hull is breaking");
                yield return ("carpenter", "Your hull is breaking");
                yield return ("ironbands", "Your hull is breaking");
            }
            if (c.Chased)
            {
                var ai = c.Chaser ? c.Chaser.GetComponent<EnemyShipAI>() : null;
                string why = ai && ai.tactic == Tactic.Ram ? "A ram is on your stern" : "Enemies on your stern";
                yield return ("runningwind", why);
                yield return ("winds", why);
                yield return ("cornered", why);
            }
            if (near >= 3)
            {
                yield return ("autobroadside", "You are outnumbered");
                yield return ("automortar", "You are outnumbered");
                yield return ("fire", "You are outnumbered");
                yield return ("leviathan", "You are outnumbered");
                yield return ("ironbands", "You are outnumbered");
            }
            if (c.Capacity > 0 && c.Cargo >= c.Capacity * 0.8f) yield return ("hold", "Your hold is nearly full");
            if (CaptainPerks.Stormy) { yield return ("stormrider", "A storm is on you"); yield return ("raincatchers", "A storm is on you"); }
            if (CaptainPerks.Night) yield return ("nightraiders", "Night has fallen");
            foreach (var o in Obstacle.All)
                if (o != null && o.SignedDistance(p) < 60f) { yield return ("copper", "Rocks all around"); break; }
            if (!L.autoBroadside) yield return ("autobroadside", "Too many guns to aim alone");
        }

        // ---------- rarity ----------
        // Every card in an offer rolls a rarity: the same card, stronger. Its numbers (every float and int the card
        // changes on the loadout) are scaled: added amounts by the multiplier, "...Mul" factors by the power. A card
        // with nothing to scale (an on/off card like Gun Crew, or +1 that rounds back to +1) adds a flat damage bonus.

        public const int Common = 0, Rare = 1, Epic = 2, Legendary = 3;
        public static readonly float[] RarityMul = { 1f, 1.3f, 1.7f, 2.2f };
        /// <summary>Damage bonus for a card whose effect can't be scaled.</summary>
        public static readonly float[] RarityFlatDamage = { 0f, 0.05f, 0.12f, 0.2f };
        public static readonly string[] RarityName = { "COMMON", "RARE", "EPIC", "LEGENDARY" };
        /// <summary>Base odds of rare, epic and legendary (the rest is common). Luck moves odds up.</summary>
        public const float RareOdds = 0.26f, EpicOdds = 0.09f, LegendaryOdds = 0.03f;
        /// <summary>Chance that a revealed card cracks and turns into the next rarity up.</summary>
        public const float UpgradeOnReveal = 0.05f;

        /// <summary>Grey, blue, purple, gold.</summary>
        public static Color RarityColor(int r) => r switch
        {
            Rare => new Color(0.42f, 0.68f, 1f),
            Epic => new Color(0.74f, 0.47f, 1f),
            Legendary => new Color(1f, 0.79f, 0.32f),
            _ => new Color(0.74f, 0.74f, 0.78f),
        };

        public static int RollRarity(Captain c)
        {
            // Each point of luck lifts the odds a little (luck 20: x1.4 the odds of each).
            float lk = 1f + Mathf.Max(0f, c ? c.loadout.luck : 0f) / 50f;
            lk = Mathf.Min(lk, 2.4f);   // common never drops below about 10%
            float r = UnityEngine.Random.value;
            if (r < LegendaryOdds * lk) return Legendary;
            if (r < (LegendaryOdds + EpicOdds) * lk) return Epic;
            if (r < (LegendaryOdds + EpicOdds + RareOdds) * lk) return Rare;
            return Common;
        }

        static readonly HashSet<string> NotScaled = new() { "barrelKinds", "trinketsWorn" };
        static System.Reflection.FieldInfo[] scalable;
        static System.Reflection.FieldInfo[] Scalable
        {
            get
            {
                if (scalable != null) return scalable;
                var list = new List<System.Reflection.FieldInfo>();
                foreach (var f in typeof(ShipLoadout).GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance))
                    if ((f.FieldType == typeof(float) || f.FieldType == typeof(int)) && !NotScaled.Contains(f.Name)) list.Add(f);
                return scalable = list.ToArray();
            }
        }

        /// <summary>Apply <paramref name="card"/> to <paramref name="L"/> at <paramref name="rarity"/>. Returns false when
        /// nothing could be scaled and the flat damage bonus was given instead. Deterministic: the same loadout and
        /// card give the same result on every machine.</summary>
        public static bool ApplyTo(ShipLoadout L, UpgradeCard card, int rarity)
        {
            if (rarity <= Common) { card.apply(L); return true; }
            var before = L.Clone();
            card.apply(L);
            float m = RarityMul[Mathf.Min(rarity, Legendary)];
            bool scaled = false;
            foreach (var f in Scalable)
            {
                if (f.FieldType == typeof(float))
                {
                    float a = (float)f.GetValue(before), b = (float)f.GetValue(L);
                    if (Mathf.Approximately(a, b)) continue;
                    float v;
                    if (f.Name.EndsWith("Interval") && b > 0f)
                        // Seconds between: shorter is better, so a rarer card shortens it more and never past zero
                        // (adding more of a negative change took the ward to -3 s at Legendary and switched it off).
                        v = Mathf.Max(5f, a > 0f ? a * Mathf.Pow(b / a, m) : b / m);
                    else v = f.Name.EndsWith("Mul") && a > 0f && b > 0f ? a * Mathf.Pow(b / a, m) : a + (b - a) * m;
                    f.SetValue(L, v);
                    scaled = true;
                }
                else
                {
                    int a = (int)f.GetValue(before), b = (int)f.GetValue(L);
                    if (a == b) continue;
                    int v = a + Mathf.RoundToInt((b - a) * m);
                    if (v != b) { f.SetValue(L, v); scaled = true; }
                }
            }
            if (!scaled) L.damageMul *= 1f + RarityFlatDamage[Mathf.Min(rarity, Legendary)];
            return scaled;
        }

        /// <summary>What the rarity adds, as a line for the card ("Effect x1.7", or "+12% damage" for a card that can't scale).</summary>
        public static string RarityNote(ShipLoadout L, UpgradeCard card, int rarity)
        {
            if (rarity <= Common || L == null) return null;
            bool scaled = ApplyTo(L.Clone(), card, rarity);
            int r = Mathf.Min(rarity, Legendary);
            return scaled ? $"Effect x{RarityMul[r]:0.0#}" : $"+{Mathf.RoundToInt(RarityFlatDamage[r] * 100f)}% damage";
        }

        public static void Apply(Captain c, UpgradeCard card, List<UpgradeCard> offered = null, int rarity = Common)
        {
            if (Net.IsAuthority)
            {
                var note = new System.Text.StringBuilder($"{c.displayName}:{card.id}{(rarity > Common ? "*" + RarityName[Mathf.Min(rarity, Legendary)] : "")}:L{c.Level}");
                if (offered != null)
                {
                    note.Append(" from ");
                    for (int i = 0; i < offered.Count; i++) { if (i > 0) note.Append('|'); note.Append(offered[i].id); }
                }
                BalanceOverlay.Note("card", note.ToString());
            }
            ApplyTo(c.loadout, card, rarity);
            c.ApplyLoadout(card.rebuild, card.id == "planks" || card.id == "hull");
            if (c.IsLocal) RunLog.PostLocal(rarity > Common ? $"Upgrade: {RarityName[Mathf.Min(rarity, Legendary)]} {card.title}" : $"Upgrade: {card.title}",
                rarity > Common ? RarityColor(rarity) : new Color(0.5f, 1f, 0.6f));
        }
    }
}
