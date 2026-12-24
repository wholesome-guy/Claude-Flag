namespace Naval
{
    /// <summary>Shared UI state. While a menu is open the mouse is freed and the guns stop listening.</summary>
    public static class GameUI
    {
        /// <summary>Number of open menus (haven, card pick, results).</summary>
        public static int OpenMenus;
        public static bool Blocking => OpenMenus > 0;

        [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() => OpenMenus = 0;
    }

    /// <summary>
    /// Who owns the game state. Single-player: always this machine. Multiplayer will make only the
    /// host the authority; game rules (spawning, XP, loot, win/lose) only run where this is true.
    /// </summary>
    public static class Net
    {
        public static bool IsAuthority => true;
    }
}
