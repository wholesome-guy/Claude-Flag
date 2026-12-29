using System;
using System.Collections.Generic;
using UnityEngine;

namespace Naval
{
    /// <summary>Trade goods found in the cargo hold.</summary>
    public enum Goods { Wood, Metal, Cloth, Spices, Gold, Gems }

    /// <summary>
    /// The goods you've brought home. Cargo carried into the haven is opened there, a crate per
    /// <see cref="CargoPerCrate"/> cargo, each crate holding one kind of goods. Goods buy trinkets in the
    /// haven's shop, whose stock changes after every voyage. Saved in PlayerPrefs beside the trinkets
    /// (under its own key: the trinket save is never touched here).
    /// </summary>
    public static class Hold
    {
        const string SaveKey = "PirateRun.Goods";
        public const int CargoPerCrate = 10;
        public const int ShopSize = 6;

        public static readonly Goods[] All = (Goods[])Enum.GetValues(typeof(Goods));

        public static string Name(Goods g) => g switch
        {
            Goods.Wood => "Wood", Goods.Metal => "Metal", Goods.Cloth => "Cloth",
            Goods.Spices => "Spices", Goods.Gold => "Gold", _ => "Gems",
        };

        public static Color Colour(Goods g) => g switch
        {
            Goods.Wood => new Color(0.72f, 0.5f, 0.3f),
            Goods.Metal => new Color(0.72f, 0.76f, 0.82f),
            Goods.Cloth => new Color(0.92f, 0.88f, 0.76f),
            Goods.Spices => new Color(0.95f, 0.45f, 0.2f),
            Goods.Gold => new Color(1f, 0.8f, 0.25f),
            _ => new Color(0.45f, 0.95f, 0.75f),
        };

        // How often a crate holds each kind, and how much of it.
        static float Weight(Goods g) => g switch { Goods.Wood => 30f, Goods.Metal => 22f, Goods.Cloth => 22f, Goods.Spices => 14f, Goods.Gold => 8f, _ => 4f };
        static Vector2Int Amount(Goods g) => g switch { Goods.Wood => new(4, 8), Goods.Metal => new(3, 6), Goods.Cloth => new(3, 6), Goods.Spices => new(2, 5), Goods.Gold => new(2, 3), _ => new(1, 2) };

        [Serializable]
        class SaveData
        {
            public int[] counts = new int[6];
            public List<string> shop = new();
            public List<string> sold = new();
        }

        static SaveData data;

        static SaveData Data
        {
            get
            {
                if (data != null) return data;
                string json = PlayerPrefs.GetString(SaveKey, "");
                data = string.IsNullOrEmpty(json) ? new SaveData() : JsonUtility.FromJson<SaveData>(json) ?? new SaveData();
                if (data.counts == null || data.counts.Length != All.Length) Array.Resize(ref data.counts, All.Length);
                data.shop ??= new List<string>();
                data.sold ??= new List<string>();
                return data;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        internal static void ResetCache() => data = null;

        static void Save()
        {
            PlayerPrefs.SetString(SaveKey, JsonUtility.ToJson(Data));
            PlayerPrefs.Save();
        }

        public static int Count(Goods g) => Data.counts[(int)g];

        /// <summary>Open the hold: one crate per <see cref="CargoPerCrate"/> cargo (rounded up). Returns what
        /// was found (indexed by <see cref="Goods"/>), adds it to the store and restocks the shop.</summary>
        /// <summary>The crates the last <see cref="Open"/> found, in order, for the results screen's crate-opening animation.</summary>
        public static readonly List<(Goods goods, int amount)> LastCrates = new();

        public static int[] Open(int cargo)
        {
            var haul = new int[All.Length];
            LastCrates.Clear();
            int crates = cargo <= 0 ? 0 : Mathf.CeilToInt(cargo / (float)CargoPerCrate);
            float total = 0f;
            foreach (var g in All) total += Weight(g);
            for (int i = 0; i < crates; i++)
            {
                float r = UnityEngine.Random.value * total;
                var pick = Goods.Wood;
                foreach (var g in All) { r -= Weight(g); if (r <= 0f) { pick = g; break; } }
                var a = Amount(pick);
                int n = UnityEngine.Random.Range(a.x, a.y + 1);
                haul[(int)pick] += n;
                LastCrates.Add((pick, n));
            }
            for (int i = 0; i < haul.Length; i++) Data.counts[i] += haul[i];
            Restock();
            Save();
            return haul;
        }

        // ---------- the shop ----------

        /// <summary>The trinkets on sale this visit (sold ones stay listed, marked sold).</summary>
        public static IReadOnlyList<string> Stock
        {
            get
            {
                if (Data.shop.Count == 0) { Restock(); Save(); }
                return Data.shop;
            }
        }

        public static bool Sold(string id) => Data.sold.Contains(id);

        /// <summary>New stock: one legendary-or-epic, two rare, the rest common or rare, no repeats.</summary>
        static void Restock()
        {
            Data.shop.Clear();
            Data.sold.Clear();
            void Pick(Predicate<Trinket> ok)
            {
                var pool = Trinkets.Catalog.FindAll(t => ok(t) && !t.special && !Data.shop.Contains(t.id));
                if (pool.Count > 0) Data.shop.Add(pool[UnityEngine.Random.Range(0, pool.Count)].id);
            }
            Pick(t => t.tier >= TrinketTier.Epic);
            Pick(t => t.tier == TrinketTier.Rare);
            Pick(t => t.tier == TrinketTier.Rare);
            while (Data.shop.Count < ShopSize) Pick(t => t.tier <= TrinketTier.Rare);
        }

        /// <summary>The price of a trinket in goods: higher tiers cost rarer goods. Which goods depends on
        /// the trinket, so prices vary within a tier.</summary>
        public static List<(Goods goods, int amount)> Price(Trinket t)
        {
            int h = 0;
            foreach (char ch in t.id) h = h * 31 + ch;
            h = Mathf.Abs(h);
            Goods common = (Goods)(h % 3);            // wood, metal or cloth
            Goods common2 = (Goods)((h / 3 + 1) % 3);
            if (common2 == common) common2 = (Goods)(((int)common + 1) % 3);
            var p = new List<(Goods, int)>();
            switch (t.tier)
            {
                case TrinketTier.Common: p.Add((common, 10)); p.Add((common2, 6)); break;
                case TrinketTier.Rare: p.Add((common, 14)); p.Add((common2, 8)); p.Add((Goods.Spices, 6)); break;
                case TrinketTier.Epic: p.Add((common, 16)); p.Add((Goods.Spices, 10)); p.Add((Goods.Gold, 6)); break;
                default: p.Add((Goods.Spices, 12)); p.Add((Goods.Gold, 10)); p.Add((Goods.Gems, 5)); break;
            }
            return p;
        }

        public static bool CanAfford(Trinket t)
        {
            foreach (var (g, n) in Price(t)) if (Count(g) < n) return false;
            return true;
        }

        /// <summary>Buy a trinket from the shop: pay its price and add it to the collection.</summary>
        public static bool Buy(Trinket t)
        {
            if (t == null || Sold(t.id) || !Data.shop.Contains(t.id) || !CanAfford(t)) return false;
            foreach (var (g, n) in Price(t)) Data.counts[(int)g] -= n;
            Data.sold.Add(t.id);
            Save();
            Trinkets.Add(t.id);
            return true;
        }

        /// <summary>Debug panel: add some of every kind.</summary>
        public static void Grant(int each)
        {
            for (int i = 0; i < Data.counts.Length; i++) Data.counts[i] += each;
            Save();
        }
    }
}
