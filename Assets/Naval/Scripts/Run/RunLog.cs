using System.Collections.Generic;
using UnityEngine;

namespace Naval
{
    /// <summary>Short messages for the HUD feed ("+15 XP  Perfect trim!").</summary>
    public static class RunLog
    {
        public struct Entry
        {
            public string text;
            public Color color;
            public float time; // unscaled
        }

        public static readonly List<Entry> Entries = new();

        /// <summary>A message for everyone: shown here, and on every client when hosting.</summary>
        public static void Post(string text, Color color)
        {
            PostLocal(text, color);
            if (Net.IsServing) NetSession.BroadcastLog(text, color);
        }

        public static void Post(string text) => Post(text, Color.white);

        /// <summary>Shown on this machine only.</summary>
        public static void PostLocal(string text, Color color)
        {
            Entries.Add(new Entry { text = text, color = color, time = Time.unscaledTime });
            if (Entries.Count > 8) Entries.RemoveAt(0);
        }

        /// <summary>A message for one captain's player, wherever they are.</summary>
        public static void PostFor(Captain c, string text, Color color)
        {
            if (c == null || c.IsLocal) PostLocal(text, color);
            else if (Net.IsServing) NetSession.SendLog(c.OwnerClientId, text, color);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() => Entries.Clear();
    }
}
