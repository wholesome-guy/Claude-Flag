using UnityEngine;

namespace Naval
{
    /// <summary>
    /// Which look the ships are built in: the chunky toon kit, or the realistic kit with textured
    /// wood, iron and canvas (Tools/Blender/ship_kit_realistic.py and realistic_textures.py).
    /// Purely visual and per player: crewmates can sail together in different looks.
    /// Chosen in the haven, kept in PlayerPrefs, and can be forced with -realistic or -toon.
    /// </summary>
    public static class ArtStyle
    {
        const string Key = "PirateRun.ArtStyle";
        static int state = -1;   // -1 unread, 0 toon, 1 realistic

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => state = -1;

        public static bool Realistic
        {
            get
            {
                if (state < 0)
                {
                    state = PlayerPrefs.GetInt(Key, 0) != 0 ? 1 : 0;
                    foreach (var arg in System.Environment.GetCommandLineArgs())
                    {
                        if (arg == "-realistic") state = 1;
                        else if (arg == "-toon") state = 0;
                    }
                }
                return state == 1;
            }
            set
            {
                if (value == Realistic) return;
                state = value ? 1 : 0;
                PlayerPrefs.SetInt(Key, state);
                PlayerPrefs.Save();
                // Rebuild every ship in the new look; their gameplay state is untouched.
                foreach (var ship in Object.FindObjectsByType<ShipBuilder>())
                    if (ship.IsBuilt) ship.Rebuild();
            }
        }

        public static string Name => Realistic ? "REALISTIC" : "TOON";
    }
}
