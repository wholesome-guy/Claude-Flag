using System.Collections.Generic;
using UnityEngine;

namespace Naval
{
    /// <summary>
    /// Threat costs (balance pass section 5.1) and the helpers that pick ships and nations from what the
    /// curve has unlocked. A ship's cost is what it takes from a spawn budget and the attack tokens it uses.
    /// </summary>
    public static class Threat
    {
        /// <summary>Ram nations: unlock later and cost one more.</summary>
        public static bool IsRam(Navy n) => n is Navy.Rhino or Navy.Elephant or Navy.Whale or Navy.Narwhal
            || Navies.Style(n).tactic is Tactic.Ram or Tactic.Lance or Tactic.Breach;

        /// <summary>Close-range trick nations: unlock later and cost one more.</summary>
        public static bool IsTrick(Navy n) => n is Navy.Dragon or Navy.Scorpion or Navy.Crab or Navy.Pufferfish or Navy.Peacock or Navy.Sabertooth;

        public static bool IsMonster(Navy n) => n is Navy.Leviathan or Navy.GiantWhale or Navy.Kraken;

        public static float SizeCost(ShipSize s)
        {
            var b = BalanceConfig.I;
            return s switch { ShipSize.Small => b.costSmall, ShipSize.Medium => b.costMedium, ShipSize.Large => b.costLarge, _ => b.costFlagship };
        }

        /// <summary>Threat cost of one ship: size, +1 ram, +1 trick, x0.7 in a flock or pod, x0.5 merchant;
        /// rounded to the nearest 0.5.</summary>
        public static float Cost(Navy navy, ShipSize size)
        {
            var b = BalanceConfig.I;
            float c = SizeCost(size);
            if (IsRam(navy)) c += b.costRam;
            if (IsTrick(navy)) c += b.costTrick;
            if (navy is Navy.Penguin or Navy.Dolphin) c *= b.costPackMul;
            if (navy == Navy.Merchant) c *= b.costMerchantMul;
            return Mathf.Max(0.5f, Mathf.Round(c * 2f) / 2f);
        }

        /// <summary>Base hull of each size before nation and scaling (as built in <see cref="ShipFactory"/>).</summary>
        public static float BaseHull(ShipSize s) => s switch { ShipSize.Small => 120f, ShipSize.Medium => 190f, ShipSize.Large => 300f, _ => 900f };

        public static float BaseXP(ShipSize s) => s switch { ShipSize.Small => 50f, ShipSize.Medium => 95f, ShipSize.Large => 170f, _ => 420f };

        static readonly List<Navy> pool = new();
        /// <summary>The last nations picked, newest first: the next pick avoids them so fights don't repeat.</summary>
        static readonly List<Navy> recent = new();
        const int RecentMemory = 3;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => recent.Clear();

        /// <summary>A warlike nation the curve has unlocked (rams and tricks come later), never one of the
        /// last three picked while others are available, so the same way of fighting doesn't come back to back.</summary>
        public static Navy PickNavy()
        {
            var cv = CrewValue.Instance;
            pool.Clear();
            foreach (var n in Navies.Warlike)
            {
                if (cv != null && IsRam(n) && !cv.RamsUnlocked) continue;
                if (cv != null && IsTrick(n) && !cv.TricksUnlocked) continue;
                if (recent.Contains(n)) continue;
                pool.Add(n);
            }
            if (pool.Count == 0) pool.AddRange(Navies.Warlike);
            var pick = pool[Random.Range(0, pool.Count)];
            recent.Insert(0, pick);
            if (recent.Count > RecentMemory) recent.RemoveAt(recent.Count - 1);
            return pick;
        }

        /// <summary>Is this ship size unlocked yet?</summary>
        public static bool Unlocked(ShipSize s)
        {
            var cv = CrewValue.Instance;
            if (cv == null) return true;
            return s switch
            {
                ShipSize.Small => true,
                ShipSize.Medium => cv.MediumUnlocked,
                ShipSize.Large => cv.LargeUnlocked,
                _ => cv.FlagshipUnlocked,
            };
        }

        /// <summary>The largest unlocked size whose cost (for <paramref name="navy"/>) is at most <paramref name="max"/>,
        /// no bigger than <paramref name="cap"/>; Small when nothing fits.</summary>
        public static ShipSize Largest(Navy navy, float max, ShipSize cap = ShipSize.Flagship)
        {
            for (int s = (int)cap; s > 0; s--)
                if (Unlocked((ShipSize)s) && Cost(navy, (ShipSize)s) <= max + 0.001f) return (ShipSize)s;
            return ShipSize.Small;
        }

        /// <summary>
        /// Fill a target's template from its budget: a lead (the largest unlocked size costing at most half the
        /// budget, never above <paramref name="leadCap"/>), then escorts, each a size smaller than the lead or
        /// smaller still, until the budget runs out. With <paramref name="withLead"/> false every ship is an escort.
        /// Solo, once flagships are unlocked, a flagship-capped lead may now and then take a bigger share
        /// (<see cref="BalanceConfig.soloLeadShare"/>): at the peak half of 12 never fits a flagship.
        /// </summary>
        public static List<ShipSize> Fill(Navy navy, float budget, bool withLead, ShipSize leadCap = ShipSize.Flagship, int maxShips = -1)
        {
            var b = BalanceConfig.I;
            if (maxShips < 0) maxShips = b.maxTargetShips;
            var list = new List<ShipSize>();
            float left = budget;
            ShipSize top;
            if (withLead)
            {
                float share = 0.5f;
                var cv = CrewValue.Instance;
                if (leadCap == ShipSize.Flagship && cv != null && cv.N == 1 && cv.FlagshipUnlocked && !Tutorial.Active
                    && Random.value < b.soloFlagshipChance)
                    share = b.soloLeadShare;
                var lead = Largest(navy, budget * share, leadCap);
                list.Add(lead);
                left -= Cost(navy, lead);
                top = lead > ShipSize.Small ? lead - 1 : ShipSize.Small;
            }
            else top = Largest(navy, budget * 0.5f, leadCap > ShipSize.Small ? leadCap - 1 : ShipSize.Small);
            float small = Cost(navy, ShipSize.Small);
            while (left >= small - 0.001f && list.Count < maxShips)
            {
                var s = Largest(navy, left, top);
                // Mix it up: now and then a size smaller, so escorts aren't all one kind.
                if (s > ShipSize.Small && Random.value < 0.35f) s--;
                list.Add(s);
                left -= Cost(navy, s);
            }
            if (list.Count == 0) list.Add(ShipSize.Small);
            return list;
        }

        public static float TotalCost(Navy navy, List<ShipSize> sizes)
        {
            float t = 0f;
            foreach (var s in sizes) t += Cost(navy, s);
            return t;
        }
    }
}
