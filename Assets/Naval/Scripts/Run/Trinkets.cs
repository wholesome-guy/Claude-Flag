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
        public Action<ShipLoadout> apply = _ => { };
    }

    /// <summary>
    /// Permanent captain upgrades found on runs. Up to <see cref="MaxEquipped"/> are worn at a time.
    /// Saved in PlayerPrefs, which also works in web builds.
    /// </summary>
    public static class Trinkets
    {
        public const int MaxEquipped = 3;
        const string SaveKey = "PirateRun.Trinkets";

        public static readonly List<Trinket> Catalog = new()
        {
            // Common
            new Trinket { id = "compass", title = "Lucky Compass", description = "Raid targets are 15% closer." },
            new Trinket { id = "earring", title = "Gunner's Earring", description = "Reload 10% faster.", apply = L => L.reloadMul *= 0.9f },
            new Trinket { id = "figurehead", title = "Carved Figurehead", description = "+15% hull strength.", apply = L => L.healthMul *= 1.15f },
            new Trinket { id = "seaglass", title = "Sea Glass Charm", description = "+20 cargo space.", apply = L => L.cargoBonus += 20 },
            new Trinket { id = "feather", title = "Storm Feather", description = "+6% top speed.", apply = L => L.speedMul *= 1.06f },
            new Trinket { id = "bell", title = "Barnacled Bell", description = "Rocks deal half damage.", apply = L => L.rockDamageMul *= 0.5f },
            new Trinket { id = "rivets", title = "Iron Rivets", description = "Take 8% less damage.", apply = L => L.damageTakenMul *= 0.92f },
            new Trinket { id = "anchor", title = "Brass Anchor", description = "Turn 10% faster.", apply = L => L.turnMul *= 1.1f },
            // Rare
            new Trinket { id = "powder", title = "Powder Horn", tier = TrinketTier.Rare, description = "+10% gun damage.", apply = L => L.damageMul *= 1.1f },
            new Trinket { id = "rum", title = "Rum Flask", tier = TrinketTier.Rare, description = "+20 hull repaired per second.", apply = L => L.regen += 2f },
            new Trinket { id = "sextant", title = "Weathered Sextant", tier = TrinketTier.Rare, description = "+25% XP from sailing skill.", apply = L => L.skillXpMul *= 1.25f },
            new Trinket { id = "hook", title = "Old Hook", tier = TrinketTier.Rare, description = "Start every run with a ram fitted.", apply = L => L.ram = true },
            new Trinket { id = "scale", title = "Mermaid's Scale", tier = TrinketTier.Rare, description = "+10 luck and +5% top speed.", apply = L => { L.luck += 10f; L.speedMul *= 1.05f; } },
            new Trinket { id = "tooth", title = "Kraken Tooth", tier = TrinketTier.Rare, description = "Every ship you sink repairs 3% of your hull.", apply = L => L.healOnKill += 0.03f },
            new Trinket { id = "doubloon", title = "Cursed Doubloon", tier = TrinketTier.Rare, description = "+15% XP from everything.", apply = L => L.xpMul *= 1.15f },
            new Trinket { id = "spyglass", title = "Admiral's Spyglass", tier = TrinketTier.Rare, description = "+25% mortar range.", apply = L => L.mortarRangeMul *= 1.25f },
            new Trinket { id = "keg", title = "Powder Keg", tier = TrinketTier.Rare, description = "Barrels deal 30% more damage.", apply = L => L.barrelMul *= 1.3f },
            // Epic
            new Trinket { id = "medal", title = "Tarnished Medal", tier = TrinketTier.Epic, description = "Start every run with a level ready." },
            new Trinket { id = "idol", title = "Sea Goddess Idol", tier = TrinketTier.Epic, description = "+20 luck. The sea seems to know what you need.", apply = L => L.luck += 20f },
            new Trinket { id = "logbook", title = "Captain's Logbook", tier = TrinketTier.Epic, description = "Choose from 4 cards instead of 3.", apply = L => L.extraOffers += 1 },
            new Trinket { id = "parrot", title = "Gold-Beaked Parrot", tier = TrinketTier.Epic, description = "+30% XP from sinking ships.", apply = L => L.killXpMul *= 1.3f },
            // Legendary
            new Trinket { id = "trident", title = "Poseidon's Trident", tier = TrinketTier.Legendary, description = "+25% gun damage and reload 10% faster.", apply = L => { L.damageMul *= 1.25f; L.reloadMul *= 0.9f; } },
            new Trinket { id = "heart", title = "Davy Jones' Heart", tier = TrinketTier.Legendary, description = "+30% hull strength and +40 hull repaired per second.", apply = L => { L.healthMul *= 1.3f; L.regen += 4f; } },
            new Trinket { id = "crown", title = "Pirate King's Crown", tier = TrinketTier.Legendary, description = "+40% XP from everything and +20 luck.", apply = L => { L.xpMul *= 1.4f; L.luck += 20f; } },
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
        static void ResetCache() => data = null;

        /// <summary>Every trinket owned (an id appears once per copy).</summary>
        public static IReadOnlyList<string> Owned => Data.owned;
        public static IReadOnlyList<string> Equipped => Data.equipped;
        public static bool IsEquipped(string id) => Data.equipped.Contains(id);

        public static void ToggleEquip(string id)
        {
            if (Data.equipped.Remove(id)) { Save(); return; }
            if (Data.equipped.Count >= MaxEquipped || !Data.owned.Contains(id)) return;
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
            var pool = Catalog.FindAll(x => x.tier == tier);
            if (pool.Count == 0) pool = Catalog;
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
            foreach (var id in Data.equipped)
            {
                int n = Mathf.Clamp(Copies(id), 1, MaxStack);
                for (int i = 0; i < n; i++) list.Add(id);
            }
            return list;
        }

        public static void ApplyEquipped(ShipLoadout loadout) => ApplyList(Effective(), loadout);

        /// <summary>Apply a list of trinket ids, e.g. the ones another player is wearing.</summary>
        public static void ApplyList(IEnumerable<string> ids, ShipLoadout loadout)
        {
            foreach (var id in ids) Get(id)?.apply(loadout);
        }

        static void Save()
        {
            PlayerPrefs.SetString(SaveKey, JsonUtility.ToJson(Data));
            PlayerPrefs.Save();
        }
    }
}
