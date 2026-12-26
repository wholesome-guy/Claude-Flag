using System.Collections.Generic;
using UnityEngine;

namespace Naval
{
    /// <summary>
    /// Marks a ship as part of the current target (the ships the mission asks you to beat), so the HUD can
    /// pick them out of a crowd. Added on every machine: the host's spawn message carries the flag.
    /// </summary>
    public class TargetShip : MonoBehaviour
    {
        public static readonly HashSet<Health> All = new();
        Health health;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => All.Clear();

        public static bool Is(Health h) => h != null && All.Contains(h);

        void OnEnable() { health = GetComponent<Health>(); if (health) All.Add(health); }
        void OnDisable() { if (health) All.Remove(health); }
    }
}
