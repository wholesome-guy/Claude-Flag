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
                id = "hooks", title = "Grappling Hooks", description = "Floating loot is pulled in from 60% further away.", weight = 0.6f,
                apply = L => L.lootPullMul *= 1.6f,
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
                id = "winds", title = "Fair Winds", description = "+8% top speed.",
                apply = L => L.speedMul *= 1.08f,
            },
            new UpgradeCard
            {
                id = "rudder", title = "Sharp Rudder", description = "Turn 15% faster.", weight = 0.6f,
                apply = L => L.turnMul *= 1.15f,
            },
            new UpgradeCard
            {
                id = "carpenter", title = "Ship's Carpenter", description = "+30 hull repaired per second out of combat.",
                apply = L => L.regen += 3f,
            },
            new UpgradeCard
            {
                id = "hold", title = "Deep Hold", description = "+30 cargo space.", weight = 0.6f,
                apply = L => { L.cargoBonus += 30; },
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
                id = "fragkegs", title = "Nail Kegs", description = "Carry fragment barrels too: a huge blast of nails. Look astern, LMB to drop, R to switch.",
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
        };

        /// <summary>Up to <paramref name="count"/> different cards this captain can take, picked by weight.</summary>
        public static UpgradeCard Get(string id) => All.Find(x => x.id == id);

        public static List<UpgradeCard> Roll(Captain c, int count)
        {
            var pool = new List<UpgradeCard>();
            foreach (var card in All)
                if (c.Level >= card.minLevel && card.canOffer(c.loadout)) pool.Add(card);
            var picks = new List<UpgradeCard>();
            while (picks.Count < count && pool.Count > 0)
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
                picks.Add(pool[i]);
                pool.RemoveAt(i);
            }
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
            if (picks.Count == 0 || UnityEngine.Random.value >= BlessingChance(c)) return picks;
            foreach (var (id, why) in Needs(c))
            {
                var card = Get(id);
                if (card == null || c.Level < card.minLevel || !card.canOffer(c.loadout)) continue;
                int at = picks.IndexOf(card);
                if (at < 0) { at = UnityEngine.Random.Range(0, picks.Count); picks[at] = card; }
                blessed = at; blessing = why;
                return picks;
            }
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
                if (h != null && !h.IsDead && h.team != c.Health.team && !h.GetComponent<Captain>() && Ballistics.Flat(h.transform.position - p).magnitude < 300f) near++;

            if (hp < 0.4f)
            {
                yield return ("planks", "Your hull is breaking");
                yield return ("carpenter", "Your hull is breaking");
                yield return ("ironbands", "Your hull is breaking");
            }
            if (c.Chased)
            {
                var ai = c.Chaser ? c.Chaser.GetComponent<EnemyShipAI>() : null;
                string why = ai && ai.tactic == Tactic.Ram ? "A ram is on your stern" : "Enemies on your stern";
                yield return ("runningwind", why);
                yield return ("winds", why);
            }
            if (near >= 3)
            {
                yield return ("autobroadside", "You are outnumbered");
                yield return ("automortar", "You are outnumbered");
                yield return ("fire", "You are outnumbered");
                yield return ("ironbands", "You are outnumbered");
            }
            if (c.Capacity > 0 && c.Cargo >= c.Capacity * 0.8f) yield return ("hold", "Your hold is nearly full");
            foreach (var o in Obstacle.All)
                if (o != null && Ballistics.Flat(o.Center - p).magnitude - o.radius < 60f) { yield return ("copper", "Rocks all around"); break; }
            if (!L.autoBroadside) yield return ("autobroadside", "Too many guns to aim alone");
        }

        public static void Apply(Captain c, UpgradeCard card)
        {
            card.apply(c.loadout);
            c.ApplyLoadout(card.rebuild, card.id == "planks" || card.id == "hull");
            if (c.IsLocal) RunLog.PostLocal($"Upgrade: {card.title}", new Color(0.5f, 1f, 0.6f));
        }
    }
}
