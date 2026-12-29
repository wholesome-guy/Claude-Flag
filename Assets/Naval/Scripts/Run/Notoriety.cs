using UnityEngine;

namespace Naval
{
    /// <summary>
    /// How feared this captain is: +1 for every Great War won, saved between voyages. Each level makes every later
    /// voyage harder (enemy hull, damage and numbers, see <see cref="BalanceConfig.notorietyStep"/>). In co-op the
    /// host's notoriety sets the sea; every captain who wins the war gains a level of their own.
    /// </summary>
    public static class Notoriety
    {
        const string Key = "PirateRun.Notoriety";

        public static int Level => Mathf.Max(0, PlayerPrefs.GetInt(Key, 0));

        public static void Raise()
        {
            if (DebugPanel.Playground) return;   // test wars don't count, like the leaderboard
            PlayerPrefs.SetInt(Key, Level + 1);
            PlayerPrefs.Save();
        }

        /// <summary>Haven and results: "NOTORIETY 3", or nothing before the first war is won.</summary>
        public static string Label => Level > 0 ? $"NOTORIETY {Level}" : null;
    }
}
