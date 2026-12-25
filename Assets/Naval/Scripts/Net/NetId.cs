using System.Collections.Generic;
using UnityEngine;

namespace Naval
{
    public enum NetKind : byte { Captain = 1, Enemy, Fort, Crate, Rock, Island, Whirlpool, RogueWave, Wreck, Tornado }

    /// <summary>
    /// Gives a networked thing an id that every machine agrees on, so messages can name it.
    /// The host hands out ids; clients take the id the host sends with each spawn.
    /// </summary>
    public class NetId : MonoBehaviour
    {
        static readonly Dictionary<int, NetId> byId = new();
        public static IEnumerable<NetId> All => byId.Values;
        static int nextId = 1000;

        public int id;
        public NetKind kind;
        public Health Health { get; private set; }

        public static NetId Get(int id) => byId.TryGetValue(id, out var n) && n != null ? n : null;

        public static int IdOf(Component c)
        {
            if (c == null) return 0;
            var n = c.GetComponent<NetId>();
            return n ? n.id : 0;
        }

        public static Health HealthOf(int id)
        {
            var n = Get(id);
            return n ? n.Health : null;
        }

        /// <summary>Host: give <paramref name="go"/> a fresh id.</summary>
        public static NetId Assign(GameObject go, NetKind kind) => Register(go, nextId++, kind);

        /// <summary>Tag <paramref name="go"/> with a known id (captains, and clients mirroring the host).</summary>
        public static NetId Register(GameObject go, int id, NetKind kind)
        {
            var n = go.GetComponent<NetId>();
            if (n == null) n = go.AddComponent<NetId>();
            if (n.id != 0 && byId.TryGetValue(n.id, out var old) && old == n) byId.Remove(n.id);
            n.id = id;
            n.kind = kind;
            n.Health = go.GetComponent<Health>();
            byId[id] = n;
            return n;
        }

        void OnDestroy()
        {
            if (byId.TryGetValue(id, out var n) && n == this) byId.Remove(id);
            if (Net.IsServing && kind != NetKind.Captain && NetSession.Instance) NetSession.Instance.HostDespawned(id);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { byId.Clear(); nextId = 1000; }
    }
}
