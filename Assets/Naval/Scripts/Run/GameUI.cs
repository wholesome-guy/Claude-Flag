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
    /// Who owns the game state. Single-player: always this machine. In multiplayer only the host is the
    /// authority; game rules (spawning, XP, loot, damage, win/lose) only run where this is true.
    /// Clients steer their own ship and see everything else as the host reports it (see NetSession).
    /// </summary>
    public static class Net
    {
        /// <summary>Connected to (or hosting) a multiplayer game.</summary>
        public static bool Online;
        /// <summary>This machine hosts the game (or plays alone).</summary>
        public static bool IsHost = true;
        public static bool IsAuthority => !Online || IsHost;
        /// <summary>Connected to someone else's game.</summary>
        public static bool IsClient => Online && !IsHost;
        /// <summary>Hosting with clients possibly connected: things the host does must be sent on.</summary>
        public static bool IsServing => Online && IsHost;
        /// <summary>True while a client is recreating something the host told it about.</summary>
        public static bool Replaying;

        [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() { Online = false; IsHost = true; Replaying = false; }
    }
}
