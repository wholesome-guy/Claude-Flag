using System;
using System.Collections.Generic;
using UnityEngine;

namespace Naval
{
    public enum TrinketTier { Common, Rare, Epic, Legendary }

    public class Trinket
    {
        public string id, title, description;
        public TrinketTier tier = TrinketTier.Common;
        /// <summary>Extra trinket slots while this one is worn (it takes a slot itself).</summary>
        public int slots;
        /// <summary>Only won, never found in crates or sold in the shop (Fleet Support, from the Great War).</summary>
        public bool special;
        public Action<ShipLoadout> apply = _ => { };
    }

    /// <summary>
    /// Permanent captain upgrades found on runs. <see cref="Slots"/> can be worn at a time: 3, more with
    /// bags and chests (up to <see cref="MaxSlots"/>). Saved in PlayerPrefs, which also works in web builds.
    /// </summary>
    public static class Trinkets
    {
        /// <summary>Slots everyone has, before bags and chests.</summary>
        public const int MaxEquipped = 3;
        public const int MaxSlots = 6;
        const string SaveKey = "PirateRun.Trinkets";

        public static readonly List<Trinket> Catalog = new()
        {
            // Common
            new Trinket { id = "compass", title = "Lucky Compass", description = "Raid targets are 15% closer." },
            new Trinket { id = "earring", title = "Gunner's Earring", description = "Reload 10% faster.", apply = L => L.reloadMul *= 0.9f },
            new Trinket { id = "figurehead", title = "Carved Figurehead", description = "+15% hull strength.", apply = L => L.healthMul *= 1.15f },
            new Trinket { id = "seaglass", title = "Sea Glass Charm", description = "+200 cargo space.", apply = L => L.cargoBonus += 20 },
            new Trinket { id = "feather", title = "Storm Feather", description = "+6% top speed.", apply = L => L.speedMul *= 1.06f },
            new Trinket { id = "bell", title = "Barnacled Bell", description = "Rocks deal half damage.", apply = L => L.rockDamageMul *= 0.5f },
            new Trinket { id = "rivets", title = "Iron Rivets", description = "Take 8% less damage.", apply = L => L.damageTakenMul *= 0.92f },
            new Trinket { id = "anchor", title = "Brass Anchor", description = "Turn 10% faster.", apply = L => L.turnMul *= 1.1f },
            // Rare
            new Trinket { id = "powder", title = "Powder Horn", tier = TrinketTier.Rare, description = "+10% gun damage.", apply = L => L.damageMul *= 1.1f },
            new Trinket { id = "rum", title = "Rum Flask", tier = TrinketTier.Rare, description = "+25 hull repaired per second.", apply = L => L.regen += 2.5f },
            new Trinket { id = "sextant", title = "Weathered Sextant", tier = TrinketTier.Rare, description = "+25% XP from sailing skill.", apply = L => L.skillXpMul *= 1.25f },
            new Trinket { id = "hook", title = "Old Hook", tier = TrinketTier.Rare, description = "Start every run with a ram fitted.", apply = L => L.ram = true },
            new Trinket { id = "scale", title = "Mermaid's Scale", tier = TrinketTier.Rare, description = "+10 luck and +5% top speed.", apply = L => { L.luck += 10f; L.speedMul *= 1.05f; } },
            new Trinket { id = "tooth", title = "Kraken Tooth", tier = TrinketTier.Rare, description = "Every ship you sink repairs 4% of your hull.", apply = L => L.healOnKill += 0.04f },
            new Trinket { id = "doubloon", title = "Cursed Doubloon", tier = TrinketTier.Rare, description = "+15% XP from everything.", apply = L => L.xpMul *= 1.15f },
            new Trinket { id = "spyglass", title = "Admiral's Spyglass", tier = TrinketTier.Rare, description = "+25% mortar range and the mortar reloads 10% faster.", apply = L => { L.mortarRangeMul *= 1.25f; L.mortarReloadMul *= 0.9f; } },
            new Trinket { id = "keg", title = "Powder Keg", tier = TrinketTier.Rare, description = "Barrels deal 30% more damage.", apply = L => L.barrelMul *= 1.3f },
            // Epic
            new Trinket { id = "medal", title = "Tarnished Medal", tier = TrinketTier.Epic, description = "Start every run with a level ready." },
            new Trinket { id = "idol", title = "Sea Goddess Idol", tier = TrinketTier.Epic, description = "+20 luck. The sea seems to know what you need.", apply = L => L.luck += 20f },
            new Trinket { id = "logbook", title = "Captain's Logbook", tier = TrinketTier.Epic, description = "Choose from 4 cards instead of 3.", apply = L => L.extraOffers += 1 },
            new Trinket { id = "parrot", title = "Gold-Beaked Parrot", tier = TrinketTier.Epic, description = "+40% XP from sinking ships.", apply = L => L.killXpMul *= 1.4f },
            // Legendary
            new Trinket { id = "trident", title = "Poseidon's Trident", tier = TrinketTier.Legendary, description = "+25% gun damage and reload 10% faster.", apply = L => { L.damageMul *= 1.25f; L.reloadMul *= 0.9f; } },
            new Trinket { id = "heart", title = "Davy Jones' Heart", tier = TrinketTier.Legendary, description = "+25% hull strength and +30 hull repaired per second.", apply = L => { L.healthMul *= 1.25f; L.regen += 3f; } },
            new Trinket { id = "crown", title = "Pirate King's Crown", tier = TrinketTier.Legendary, description = "+40% XP from everything and +20 luck.", apply = L => { L.xpMul *= 1.4f; L.luck += 20f; } },

            // ---- patch 6 ----
            // Common
            new Trinket { id = "dittybag", title = "Ditty Bag", slots = 2, description = "Adds 2 trinket slots, but 10% less hull strength.", apply = L => L.healthMul *= 0.9f },
            new Trinket { id = "stormglass", title = "Storm Glass", description = "In rain or storm: +10% top speed.", apply = L => L.stormSpeed += 0.1f },
            new Trinket { id = "lantern", title = "Ghost Lantern", description = "At night, take 15% less damage.", apply = L => L.nightTakenMul *= 0.85f },
            new Trinket { id = "tinwhistle", title = "Tin Whistle", description = "+5% top speed.", apply = L => L.speedMul *= 1.05f },
            new Trinket { id = "tarredrope", title = "Tarred Rope", description = "+8% hull.", apply = L => L.healthMul *= 1.08f },
            new Trinket { id = "patch", title = "Sailcloth Patch", description = "Below half hull: +15 hull repaired per second.", apply = L => L.lowHullRegen += 1.5f },
            new Trinket { id = "flint", title = "Flint and Steel", description = "+20% damage to burning ships.", apply = L => L.burningDamageMul *= 1.2f },
            new Trinket { id = "chum", title = "Chum Bucket", description = "After a kill: +15% top speed for 6 s.", apply = L => { L.frenzyTime = Mathf.Max(L.frenzyTime, 6f); L.frenzySpeed += 0.15f; } },
            new Trinket { id = "conch", title = "Conch Horn", description = "You and crewmates within 150 m deal 5% more damage.", apply = L => L.warDrums += 0.05f },
            new Trinket { id = "gullfeather", title = "Gull Feather", description = "Gun crews fire at ships 20% further away.", apply = L => L.autoRangeMul *= 1.2f },
            new Trinket { id = "dice", title = "Bone Dice", description = "4% chance for a hit to deal triple damage.", apply = L => L.critChance += 0.04f },
            // Rare
            new Trinket { id = "bandolier", title = "Bandolier", tier = TrinketTier.Rare, slots = 2, description = "Adds 2 trinket slots." },
            new Trinket { id = "blackspot", title = "The Black Spot", tier = TrinketTier.Rare, description = "Cursed: +30% gun damage, but take 20% more damage.", apply = L => { L.damageMul *= 1.3f; L.damageTakenMul *= 1.2f; } },
            new Trinket { id = "sharktooth", title = "Shark Tooth Necklace", tier = TrinketTier.Rare, description = "+40% damage to ships below 30% hull.", apply = L => L.executeMul *= 1.4f },
            new Trinket { id = "eyepatch", title = "Lucky Eyepatch", tier = TrinketTier.Rare, description = "8% chance for a hit to deal triple damage.", apply = L => L.critChance += 0.08f },
            new Trinket { id = "urchin", title = "Urchin Spines", tier = TrinketTier.Rare, description = "Enemies that hit you take 20% of that damage back.", apply = L => L.thorns += 0.2f },
            new Trinket { id = "powderpouch", title = "Powder Pouch", tier = TrinketTier.Rare, description = "Reload 8% faster.", apply = L => L.reloadMul *= 0.92f },
            new Trinket { id = "albatross", title = "Albatross Feather", tier = TrinketTier.Rare, description = "+15 luck: better cards and finds.", apply = L => L.luck += 15f },
            new Trinket { id = "leechjar", title = "Leech Jar", tier = TrinketTier.Rare, description = "Repair hull equal to 4% of the damage you deal.", apply = L => L.lifesteal += 0.04f },
            new Trinket { id = "pipe", title = "Captain's Pipe", tier = TrinketTier.Rare, description = "While chased, take 20% less damage.", apply = L => L.chasedTakenMul *= 0.8f },
            new Trinket { id = "barometer", title = "Barometer", tier = TrinketTier.Rare, description = "In rain or storm: +15% damage and +10 hull repaired per second.", apply = L => { L.stormDamageMul *= 1.15f; L.stormRegen += 1f; } },
            new Trinket { id = "purse", title = "Heavy Purse", tier = TrinketTier.Rare, description = "Every ship you sink adds 5 cargo to your hold.", apply = L => L.cargoOnKill += 5 },
            new Trinket { id = "slowmatch", title = "Slow Match", tier = TrinketTier.Rare, description = "Barrels reload 25% faster and deal 15% more damage.", apply = L => { L.barrelReloadMul *= 0.75f; L.barrelMul *= 1.15f; } },
            new Trinket { id = "quadrant", title = "Bombardier's Quadrant", tier = TrinketTier.Rare, description = "The mortar fires 1 more shell, and blasts are 15% wider.", apply = L => { L.extraShells += 1; L.mortarRadiusMul *= 1.15f; } },
            // Epic
            new Trinket { id = "seachest", title = "Captain's Sea Chest", tier = TrinketTier.Epic, slots = 3, description = "Adds 3 trinket slots and +10% hull strength.", apply = L => L.healthMul *= 1.1f },
            new Trinket { id = "selkie", title = "Selkie Pelt", tier = TrinketTier.Epic, description = "Every 30 s, the next hit on you is blocked.", apply = L => L.wardInterval = L.wardInterval > 0f ? Mathf.Max(15f, L.wardInterval * 0.8f) : 30f },
            new Trinket { id = "phoenix", title = "Phoenix Feather", tier = TrinketTier.Epic, description = "Once a voyage, a killing blow leaves you at 40% hull instead.", apply = L => L.secondWind = Mathf.Max(L.secondWind, 0.4f) },
            new Trinket { id = "witchknot", title = "Witch's Knot", tier = TrinketTier.Epic, description = "Cursed: +20% top speed and turn 15% faster, but 25% less hull.", apply = L => { L.speedMul *= 1.2f; L.turnMul *= 1.15f; L.healthMul *= 0.75f; } },
            new Trinket { id = "moonpearl", title = "Moon Pearl", tier = TrinketTier.Epic, description = "At night: +25% damage and +20 hull repaired per second.", apply = L => { L.nightDamageMul *= 1.25f; L.nightRegen += 2f; } },
            new Trinket { id = "mobyharpoon", title = "Moby's Harpoon", tier = TrinketTier.Epic, description = "Once a voyage (E): Moby Dick breaches on your enemies. Extra copies add nothing.", apply = L => L.sumWhale = Mathf.Max(L.sumWhale, 1) },
            new Trinket { id = "krakenidol", title = "Kraken Idol", tier = TrinketTier.Epic, description = "Once a voyage (E): kraken arms slam your enemies. Extra copies add nothing.", apply = L => L.sumKraken = Mathf.Max(L.sumKraken, 1) },
            new Trinket { id = "ghostlantern", title = "Drowned Lantern", tier = TrinketTier.Epic, description = "Once a voyage (E): a ghost ship fights beside you. Extra copies add nothing.", apply = L => L.sumGhost = Mathf.Max(L.sumGhost, 1) },
            new Trinket { id = "thunderstone", title = "Thunderstone", tier = TrinketTier.Epic, description = "Once a voyage (E): lightning strikes your enemies. Extra copies add nothing.", apply = L => L.sumZeus = Mathf.Max(L.sumZeus, 1) },
            new Trinket { id = "serpentegg", title = "Serpent Egg", tier = TrinketTier.Epic, description = "A young sea serpent hunts beside you, striking an enemy every 16 s. Extra copies add nothing.", apply = L => L.leviathan = Mathf.Max(L.leviathan, 0.5f) },
            // Legendary
            new Trinket { id = "magpie", title = "Magpie's Hoard", tier = TrinketTier.Legendary, slots = 2, description = "Adds 2 trinket slots, and +3% damage for every trinket worn.", apply = L => L.damagePerTrinket += 0.03f },
            new Trinket { id = "leviathanpearl", title = "Leviathan Pearl", tier = TrinketTier.Legendary, description = "Your sea serpent strikes 50% more often. If you have none, a young one joins you.", apply = L => { L.leviathanRate = Mathf.Max(L.leviathanRate, 1.5f); L.leviathan = Mathf.Max(L.leviathan, 0.5f); } },
            new Trinket { id = "leviathanhorn", title = "Leviathan's Horn", tier = TrinketTier.Legendary, description = "Once a voyage (E): an enraged serpent strikes 8 times. Extra copies add nothing.", apply = L => L.sumFury = Mathf.Max(L.sumFury, 1) },
            new Trinket { id = "blackbeard", title = "Blackbeard's Fuse", tier = TrinketTier.Legendary, description = "Barrels deal 40% more damage, fly twice as far and reload 30% faster.", apply = L => { L.barrelMul *= 1.4f; L.barrelThrow *= 2f; L.barrelReloadMul *= 0.7f; } },
            new Trinket { id = FleetSupportId, title = "Fleet Support", tier = TrinketTier.Legendary, special = true,
                description = "Won in the Great War. Once a voyage (E): pirate ships sail to your aid for 60 s. Each extra copy brings more, stronger ships.",
                apply = L => { L.fleetSupport++; L.sumFleet = Mathf.Max(L.sumFleet, 1); } },
            new Trinket { id = "chronometer", title = "Golden Chronometer", tier = TrinketTier.Legendary, description = "Reload 15% faster. After a kill, reload 30% faster for 8 s.", apply = L => { L.reloadMul *= 0.85f; L.frenzyTime = Mathf.Max(L.frenzyTime, 8f); L.frenzyReloadMul *= 0.7f; } },
        };

        /// <summary>Wearing a trinket you own several copies of applies it once per copy, up to this many.</summary>
        public const int MaxStack = 3;

        public static string TierName(TrinketTier t) => t switch
        {
            TrinketTier.Rare => "RARE",
            TrinketTier.Epic => "EPIC",
            TrinketTier.Legendary => "LEGENDARY",
            _ => "COMMON",
        };

        public static Color TierColor(TrinketTier t) => t switch
        {
            TrinketTier.Rare => new Color(0.35f, 0.65f, 1f),
            TrinketTier.Epic => new Color(0.78f, 0.48f, 1f),
            TrinketTier.Legendary => new Color(1f, 0.6f, 0.15f),
            _ => new Color(0.78f, 0.8f, 0.82f),
        };

        /// <summary>How often each tier drops (out of 100).</summary>
        static float TierWeight(TrinketTier t) => t switch
        {
            TrinketTier.Rare => 28f,
            TrinketTier.Epic => 10f,
            TrinketTier.Legendary => 2.5f,
            _ => 60f,
        };

        public static Trinket Get(string id) => Catalog.Find(t => t.id == id);
        /// <summary>The Great War's prize.</summary>
        public const string FleetSupportId = "fleetsupport";

        static readonly List<Trinket> byTier = new();
        /// <summary>The catalog for display: Common first, Legendary last, catalog order within a tier.</summary>
        public static List<Trinket> ByTier
        {
            get
            {
                if (byTier.Count != Catalog.Count)
                {
                    byTier.Clear();
                    for (int tier = 0; tier <= (int)TrinketTier.Legendary; tier++)
                        foreach (var t in Catalog) if ((int)t.tier == tier) byTier.Add(t);
                }
                return byTier;
            }
        }

        [Serializable]
        class SaveData
        {
            public List<string> owned = new();
            public List<string> equipped = new();
        }

        static SaveData data;

        static SaveData Data
        {
            get
            {
                if (data != null) return data;
                string json = PlayerPrefs.GetString(SaveKey, "");
                data = string.IsNullOrEmpty(json) ? new SaveData() : JsonUtility.FromJson<SaveData>(json) ?? new SaveData();
                return data;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        internal static void ResetCache() => data = null;

        /// <summary>Every trinket owned (an id appears once per copy).</summary>
        public static IReadOnlyList<string> Owned => Data.owned;
        public static IReadOnlyList<string> Equipped => Data.equipped;
        public static bool IsEquipped(string id) => Data.equipped.Contains(id);

        /// <summary>How many trinkets can be worn with these on: 3, plus slots from bags and chests, up to <see cref="MaxSlots"/>.</summary>
        public static int SlotsFor(IEnumerable<string> worn)
        {
            int n = MaxEquipped;
            foreach (var id in worn) n += Get(id)?.slots ?? 0;
            return Mathf.Clamp(n, MaxEquipped, MaxSlots);
        }

        /// <summary>Slots open right now, with what is worn.</summary>
        public static int Slots => SlotsFor(Data.equipped);

        public static void ToggleEquip(string id)
        {
            if (Data.equipped.Remove(id))
            {
                // Taking off a bag can leave more worn than fits: the last ones put on come off too.
                while (Data.equipped.Count > Slots) Data.equipped.RemoveAt(Data.equipped.Count - 1);
                Save();
                return;
            }
            if (!Data.owned.Contains(id)) return;
            // A bag always fits: it brings its own room.
            var t = Get(id);
            bool room = Data.equipped.Count < Slots || (t != null && t.slots > 0 && Data.equipped.Count < MaxSlots);
            if (!room) return;
            Data.equipped.Add(id);
            Save();
        }

        public static void Add(string id)
        {
            Data.owned.Add(id);
            Save();
        }

        /// <summary>A random trinket: first its tier (common is likeliest), then one of that tier.</summary>
        public static string RandomId()
        {
            float total = 0f;
            foreach (TrinketTier t in Enum.GetValues(typeof(TrinketTier))) total += TierWeight(t);
            float r = UnityEngine.Random.value * total;
            var tier = TrinketTier.Common;
            foreach (TrinketTier t in Enum.GetValues(typeof(TrinketTier)))
            {
                r -= TierWeight(t);
                if (r <= 0f) { tier = t; break; }
            }
            var pool = Catalog.FindAll(x => x.tier == tier && !x.special);
            if (pool.Count == 0) pool = Catalog.FindAll(x => !x.special);
            return pool[UnityEngine.Random.Range(0, pool.Count)].id;
        }

        public static int Copies(string id)
        {
            int n = 0;
            foreach (var o in Data.owned) if (o == id) n++;
            return n;
        }

        /// <summary>
        /// The worn trinkets with each repeated once per copy owned (up to <see cref="MaxStack"/>):
        /// two Powder Horns worn = +10% twice. This is the list applied to the ship and sent to the crew.
        /// </summary>
        public static List<string> Effective()
        {
            var list = new List<string>();
            int slots = Slots, worn = 0;
            foreach (var id in Data.equipped)
            {
                if (worn++ >= slots) break;   // only as many as fit (older saves, catalog changes)
                int n = Mathf.Clamp(Copies(id), 1, MaxStack);
                for (int i = 0; i < n; i++) list.Add(id);
            }
            return list;
        }

        public static void ApplyEquipped(ShipLoadout loadout) => ApplyList(Effective(), loadout);

        /// <summary>Apply a list of trinket ids, e.g. the ones another player is wearing.</summary>
        public static void ApplyList(IEnumerable<string> ids, ShipLoadout loadout)
        {
            var distinct = new HashSet<string>();
            foreach (var id in ids) if (Get(id) != null) distinct.Add(id);
            loadout.trinketsWorn = distinct.Count;
            foreach (var id in ids) Get(id)?.apply(loadout);
        }

        static void Save()
        {
            PlayerPrefs.SetString(SaveKey, JsonUtility.ToJson(Data));
            PlayerPrefs.Save();
        }
    }
}
