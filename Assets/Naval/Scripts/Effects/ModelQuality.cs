using UnityEngine;

namespace Naval
{
    /// <summary>
    /// Which set of models the game draws (Settings, Graphics). One design at three levels
    /// of detail: High has about twice the polygons of Medium and three times those of Low. Hull shape, guns, drop points and colliders are the same in all three, so co-op players can each pick their own.
    /// Saved in PlayerPrefs.
    /// </summary>
    public static class ModelQuality
    {
        public enum Level { Low, Medium, High }

        const string Key = "PirateRun.Settings.Models";
        static bool loaded;
        static Level saved = Level.High;
        static Level? forced;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { loaded = false; forced = null; Changed = null; }

        /// <summary>Raised after the player picks another level.</summary>
        public static event System.Action Changed;

        /// <summary>The level models are built at now.</summary>
        public static Level Current => forced ?? Saved;

        /// <summary>The player's choice.</summary>
        public static Level Saved
        {
            get
            {
                if (!loaded)
                {
                    loaded = true;
                    // Never chosen: follow the Effects level the hardware got on the first launch (Potato draws Low models).
                    int fallback = Mathf.Max(0, (int)EffectsQuality.Current - 1);
                    saved = (Level)Mathf.Clamp(PlayerPrefs.GetInt(Key, fallback), 0, 2);
                }
                return saved;
            }
            set
            {
                if (Saved == value) return;
                saved = value;
                PlayerPrefs.SetInt(Key, (int)value);
                PlayerPrefs.Save();
                Changed?.Invoke();
            }
        }

        /// <summary>Build at this level without touching the player's choice (the Model Library). Null to stop.</summary>
        public static void Force(Level? level) => forced = level;

        /// <summary>One of three values by quality.</summary>
        public static T By<T>(T low, T medium, T high) => Current == Level.Low ? low : Current == Level.Medium ? medium : high;
        public static bool Low => Current == Level.Low;

        /// <summary>A segment count for round shapes: as given on High, about 70% on Medium and half on Low.</summary>
        public static int Sides(int n, int min = 5) => Mathf.Min(n, Mathf.Max(min, By((n + 1) / 2, (n * 7 + 5) / 10, n)));
    }
}
