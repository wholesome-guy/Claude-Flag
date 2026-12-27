using System;
using System.Collections.Generic;
using UnityEngine;

namespace Naval
{
    /// <summary>
    /// Which trinkets found this run break (balance pass section 8). Pure functions so they can be tested
    /// without a run. Breaking depends on the share of the crew lost and on how far the run got.
    /// </summary>
    public static class TrinketBreak
    {
        public struct Result
        {
            public List<string> kept, broken;
            /// <summary>The chance each trinket broke (escaped with losses), or the share broken (all sunk).</summary>
            public float chance;
            /// <summary>The "deep run" factor applied (1 = none, 0.4 at most saved).</summary>
            public float effort;
        }

        /// <summary>A deep run breaks fewer: 1 / (1 + 0.15 x targets), never below 0.40.</summary>
        public static float Effort(int targetsCleared, float perTarget = 0.15f, float floor = 0.40f)
            => Mathf.Max(floor, 1f / (1f + perTarget * Mathf.Max(0, targetsCleared)));

        /// <summary>Chance each trinket breaks when this share of the crew sank and the rest escaped
        /// (straight lines through 1/4 10%, 1/3 15%, 1/2 25%, 2/3 32%, 3/4 35%, all 45%).</summary>
        public static float BreakLine(float share)
        {
            if (share <= 0f) return 0f;
            float[] x = { 0f, 0.25f, 1f / 3f, 0.5f, 2f / 3f, 0.75f, 1f };
            float[] y = { 0f, 0.10f, 0.15f, 0.25f, 0.32f, 0.35f, 0.45f };
            share = Mathf.Clamp01(share);
            for (int i = 1; i < x.Length; i++)
                if (share <= x[i] + 1e-5f) return Mathf.Lerp(y[i - 1], y[i], (share - x[i - 1]) / (x[i] - x[i - 1]));
            return y[y.Length - 1];
        }

        /// <summary>floor(x), plus one with chance frac(x): fair on small hauls, unlike rounding up.</summary>
        public static int FairRound(float x, float random01)
        {
            int f = Mathf.FloorToInt(x);
            return f + (random01 < x - f ? 1 : 0);
        }

        /// <param name="escaped">Someone made it to the haven.</param>
        /// <param name="sunk">Captains who sank (disconnects are left out of both this and the crew).</param>
        /// <param name="crew">Crew size at Set Sail, less any who disconnected.</param>
        public static Result Roll(List<string> found, bool escaped, int sunk, int crew, int targetsCleared,
            Func<float> random, Func<string, TrinketTier> tierOf, float perTarget = 0.15f, float floor = 0.40f)
        {
            var r = new Result { kept = new List<string>(), broken = new List<string>(), effort = Effort(targetsCleared, perTarget, floor) };
            crew = Mathf.Max(1, crew);
            if (escaped)
            {
                // Everyone home: nothing breaks. Otherwise each trinket breaks on the share lost, less for a deep run.
                r.chance = sunk <= 0 ? 0f : BreakLine(sunk / (float)crew) * r.effort;
                foreach (var id in found)
                {
                    if (r.chance > 0f && random() < r.chance) r.broken.Add(id);
                    else r.kept.Add(id);
                }
                return r;
            }
            // Everyone sank: about half go down (less for a deep run), the least rare first, and one is always kept.
            int count = found.Count;
            int breaks = count == 0 ? 0 : Mathf.Clamp(FairRound(count * 0.5f * r.effort, random()), 0, count - 1);
            r.chance = count == 0 ? 0f : 0.5f * r.effort;
            var order = new List<(string id, int tier, float key)>();
            foreach (var id in found) order.Add((id, (int)tierOf(id), random()));
            order.Sort((a, b) => a.tier != b.tier ? a.tier.CompareTo(b.tier) : a.key.CompareTo(b.key));
            var breakSet = new HashSet<int>();
            for (int i = 0; i < breaks; i++) breakSet.Add(i);
            // Keep the found order for the list on the results screen.
            var broken = new List<string>();
            for (int i = 0; i < order.Count; i++) if (breakSet.Contains(i)) broken.Add(order[i].id);
            var pool = new List<string>(broken);
            foreach (var id in found)
            {
                int at = pool.IndexOf(id);
                if (at >= 0) { pool.RemoveAt(at); r.broken.Add(id); }
                else r.kept.Add(id);
            }
            return r;
        }

        /// <summary>Self-check of the section 8 table, for N = 1-4 and 0, 3 and 10 targets cleared. Returns failures.</summary>
        public static List<string> SelfTest()
        {
            var fails = new List<string>();
            void Check(bool ok, string what) { if (!ok) fails.Add(what); }
            void Near(float a, float b, string what) => Check(Mathf.Abs(a - b) < 0.005f, $"{what}: got {a:0.###}, want {b:0.###}");

            Near(Effort(0), 1f, "effort 0"); Near(Effort(2), 0.769f, "effort 2"); Near(Effort(3), 0.690f, "effort 3");
            Near(Effort(4), 0.625f, "effort 4"); Near(Effort(6), 0.526f, "effort 6"); Near(Effort(10), 0.40f, "effort 10");
            Near(BreakLine(0.25f), 0.10f, "line 1/4"); Near(BreakLine(1f / 3f), 0.15f, "line 1/3"); Near(BreakLine(0.5f), 0.25f, "line 1/2");
            Near(BreakLine(2f / 3f), 0.32f, "line 2/3"); Near(BreakLine(0.75f), 0.35f, "line 3/4"); Near(BreakLine(1f), 0.45f, "line 1");
            Check(FairRound(2.3f, 0.2f) == 3 && FairRound(2.3f, 0.5f) == 2 && FairRound(2f, 0f) == 2, "fairRound");

            var rng = new System.Random(7);
            float Rand() => (float)rng.NextDouble();
            TrinketTier Tier(string id) => id[0] switch { 'C' => TrinketTier.Common, 'R' => TrinketTier.Rare, 'E' => TrinketTier.Epic, _ => TrinketTier.Legendary };
            var found = new List<string> { "L1", "C1", "E1", "R1", "C2", "C3", "E2", "R2" };
            foreach (int targets in new[] { 0, 3, 10 })
            {
                float eff = Effort(targets);
                for (int n = 1; n <= 4; n++)
                {
                    // Escaped, nobody sunk: nothing breaks.
                    var a = Roll(found, true, 0, n, targets, Rand, Tier);
                    Check(a.broken.Count == 0 && a.kept.Count == found.Count, $"N{n} T{targets} all home broke some");
                    // Escaped with k sunk: the chance is the line times effort.
                    for (int k = 1; k < n; k++)
                    {
                        var b = Roll(found, true, k, n, targets, Rand, Tier);
                        Near(b.chance, BreakLine(k / (float)n) * eff, $"N{n} T{targets} k{k} chance");
                        Check(b.broken.Count + b.kept.Count == found.Count, $"N{n} T{targets} k{k} lost a trinket");
                    }
                    // Everyone sunk: floor/ceil of found x 0.5 x effort, Commons first, one always kept.
                    var c = Roll(found, false, n, n, targets, Rand, Tier);
                    float x = found.Count * 0.5f * eff;
                    Check(c.broken.Count == Mathf.FloorToInt(x) || c.broken.Count == Mathf.FloorToInt(x) + 1, $"N{n} T{targets} sunk count {c.broken.Count} for {x:0.##}");
                    Check(c.kept.Count >= 1, $"N{n} T{targets} sunk kept none");
                    Check(!c.broken.Contains("L1") || c.broken.Count == found.Count - 1, $"N{n} T{targets} legendary broke before others");
                    int maxBrokenTier = -1, minKeptTier = 99;
                    foreach (var id in c.broken) maxBrokenTier = Mathf.Max(maxBrokenTier, (int)Tier(id));
                    foreach (var id in c.kept) minKeptTier = Mathf.Min(minKeptTier, (int)Tier(id));
                    Check(maxBrokenTier <= minKeptTier, $"N{n} T{targets} sunk broke a rarer one first");
                }
            }
            // One found, all sunk: it is kept.
            var one = Roll(new List<string> { "C1" }, false, 1, 1, 0, Rand, Tier);
            Check(one.kept.Count == 1, "single trinket kept");
            return fails;
        }
    }
}
