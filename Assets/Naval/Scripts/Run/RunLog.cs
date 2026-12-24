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

        public static void Post(string text, Color color)
        {
            Entries.Add(new Entry { text = text, color = color, time = Time.unscaledTime });
            if (Entries.Count > 8) Entries.RemoveAt(0);
        }

        public static void Post(string text) => Post(text, Color.white);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() => Entries.Clear();
    }
}
