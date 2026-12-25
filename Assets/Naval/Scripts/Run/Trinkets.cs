using System;
using System.Collections.Generic;
using UnityEngine;

namespace Naval
{
    public class Trinket
    {
        public string id, title, description;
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
            new Trinket { id = "compass", title = "Lucky Compass", description = "Raid targets are 15% closer." },
            new Trinket { id = "earring", title = "Gunner's Earring", description = "Reload 10% faster.", apply = L => L.reloadMul *= 0.9f },
            new Trinket { id = "powder", title = "Powder Horn", description = "+10% gun damage.", apply = L => L.damageMul *= 1.1f },
            new Trinket { id = "figurehead", title = "Carved Figurehead", description = "+15% hull strength.", apply = L => L.healthMul *= 1.15f },
            new Trinket { id = "rum", title = "Rum Flask", description = "+2 hull repaired per second.", apply = L => L.regen += 2f },
            new Trinket { id = "sextant", title = "Weathered Sextant", description = "+25% XP from sailing skill.", apply = L => L.skillXpMul *= 1.25f },
            new Trinket { id = "seaglass", title = "Sea Glass Charm", description = "+20 cargo space.", apply = L => L.cargoBonus += 20 },
            new Trinket { id = "feather", title = "Storm Feather", description = "+6% top speed.", apply = L => L.speedMul *= 1.06f },
            new Trinket { id = "hook", title = "Old Hook", description = "Start every run with a ram fitted.", apply = L => L.ram = true },
            new Trinket { id = "medal", title = "Tarnished Medal", description = "Start every run with a level ready." },
            new Trinket { id = "idol", title = "Sea Goddess Idol", description = "+20 luck: the goddess picks a card for your situation more often.", apply = L => L.luck += 20f },
            new Trinket { id = "scale", title = "Mermaid's Scale", description = "+10 luck and +5% top speed.", apply = L => { L.luck += 10f; L.speedMul *= 1.05f; } },
            new Trinket { id = "logbook", title = "Captain's Logbook", description = "Choose from 4 cards instead of 3.", apply = L => L.extraOffers += 1 },
            new Trinket { id = "bell", title = "Barnacled Bell", description = "Rocks deal half damage.", apply = L => L.rockDamageMul *= 0.5f },
            new Trinket { id = "tooth", title = "Kraken Tooth", description = "Every ship you sink repairs 3% of your hull.", apply = L => L.healOnKill += 0.03f },
            new Trinket { id = "rivets", title = "Iron Rivets", description = "Take 8% less damage.", apply = L => L.damageTakenMul *= 0.92f },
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

        public static string RandomId() => Catalog[UnityEngine.Random.Range(0, Catalog.Count)].id;

        public static void ApplyEquipped(ShipLoadout loadout) => ApplyList(Data.equipped, loadout);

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
