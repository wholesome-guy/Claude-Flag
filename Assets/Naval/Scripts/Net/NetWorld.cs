using System.IO;
using UnityEngine;

namespace Naval
{
    /// <summary>Small helpers for packing positions and colours into network messages.</summary>
    public static class NetIO
    {
        public static void Write(BinaryWriter w, Vector3 v) { w.Write(v.x); w.Write(v.y); w.Write(v.z); }
        public static Vector3 ReadV3(BinaryReader r) => new(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
        public static void Write(BinaryWriter w, Quaternion q) { w.Write(q.x); w.Write(q.y); w.Write(q.z); w.Write(q.w); }
        public static Quaternion ReadQ(BinaryReader r) => new(r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
        public static void Write(BinaryWriter w, Color c) { w.Write(c.r); w.Write(c.g); w.Write(c.b); }
        public static Color ReadColor(BinaryReader r) => new(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
    }

    /// <summary>
    /// The host's way of putting things into the world so clients get the same things: each piece is
    /// built from a random seed that is sent along, so a client rebuilding it gets the same shape.
    /// </summary>
    public static class NetWorld
    {
        static int NewSeed() => Random.Range(int.MinValue, int.MaxValue);

        static T Seeded<T>(int seed, System.Func<T> make)
        {
            var state = Random.state;
            Random.InitState(seed);
            try { return make(); }
            finally { Random.state = state; }
        }

        public static Rock Rock(Vector3 pos, float size, Transform parent)
        {
            int seed = NewSeed();
            var rock = Seeded(seed, () => WorldProps.Rock(pos, size, parent));
            if (Net.IsServing) NetSession.Instance.HostSpawned(NetKind.Rock, 0, seed, w => { NetIO.Write(w, pos); w.Write(size); });
            return rock;
        }

        public static GameObject Island(Vector3 pos, float radius, Transform parent)
        {
            int seed = NewSeed();
            var island = Seeded(seed, () => WorldProps.Island(pos, radius, parent));
            if (Net.IsServing) NetSession.Instance.HostSpawned(NetKind.Island, 0, seed, w => { NetIO.Write(w, pos); w.Write(radius); });
            return island;
        }

        public static Rock Wreck(Vector3 pos, Transform parent)
        {
            int seed = NewSeed();
            var wreck = Seeded(seed, () => WorldProps.Wreck(pos, parent));
            if (Net.IsServing) NetSession.Instance.HostSpawned(NetKind.Wreck, 0, seed, w => NetIO.Write(w, pos));
            return wreck;
        }

        public static Fort Fort(Vector3 pos, Transform parent)
        {
            int seed = NewSeed();
            var fort = Seeded(seed, () => WorldProps.FortIsland(pos, parent));
            var id = NetId.Assign(fort.gameObject, NetKind.Fort);
            if (Net.IsServing) NetSession.Instance.HostSpawned(NetKind.Fort, id.id, seed, w => NetIO.Write(w, pos));
            return fort;
        }

        /// <param name="weaponMul">Multiplies the chance of each extra weapon (balance pass: fewer while learning).</param>
        public static GameObject Enemy(Vector3 pos, Quaternion rot, Navy navy, ShipSize size, bool target = false, float weaponMul = 1f)
        {
            int seed = NewSeed();
            byte wm = (byte)Mathf.Clamp(Mathf.RoundToInt(weaponMul * 100f), 0, 255);
            var go = Seeded(seed, () => ShipFactory.CreateEnemy(pos, rot, navy, size, wm / 100f));
            if (target) go.AddComponent<TargetShip>();
            var id = NetId.Assign(go, NetKind.Enemy);
            if (Net.IsServing)
                NetSession.Instance.HostSpawned(NetKind.Enemy, id.id, seed, w =>
                {
                    NetIO.Write(w, pos); NetIO.Write(w, rot); w.Write((byte)navy); w.Write((byte)size); w.Write(target); w.Write(wm);
                });
            return go;
        }

        /// <summary>Client: build what the host described.</summary>
        public static void Replay(NetKind kind, int id, int seed, BinaryReader r, Transform parent)
        {
            Net.Replaying = true;
            try
            {
                switch (kind)
                {
                    case NetKind.Rock:
                    {
                        Vector3 pos = NetIO.ReadV3(r); float size = r.ReadSingle();
                        Seeded(seed, () => WorldProps.Rock(pos, size, parent));
                        break;
                    }
                    case NetKind.Island:
                    {
                        Vector3 pos = NetIO.ReadV3(r); float radius = r.ReadSingle();
                        Seeded(seed, () => WorldProps.Island(pos, radius, parent));
                        break;
                    }
                    case NetKind.Wreck:
                    {
                        Vector3 pos = NetIO.ReadV3(r);
                        Seeded(seed, () => WorldProps.Wreck(pos, parent));
                        break;
                    }
                    case NetKind.Fort:
                    {
                        Vector3 pos = NetIO.ReadV3(r);
                        var fort = Seeded(seed, () => WorldProps.FortIsland(pos, parent));
                        NetId.Register(fort.gameObject, id, NetKind.Fort);
                        break;
                    }
                    case NetKind.Enemy:
                    {
                        Vector3 pos = NetIO.ReadV3(r); Quaternion rot = NetIO.ReadQ(r);
                        var navy = (Navy)r.ReadByte(); var size = (ShipSize)r.ReadByte(); bool target = r.ReadBoolean();
                        float wm = r.ReadByte() / 100f;
                        var go = Seeded(seed, () => ShipFactory.CreateEnemy(pos, rot, navy, size, wm));
                        if (target) go.AddComponent<TargetShip>();
                        go.transform.SetParent(parent, true);
                        NetId.Register(go, id, NetKind.Enemy);
                        NetPuppet.Make(go, Unity.Netcode.NetworkManager.ServerClientId);
                        break;
                    }
                    case NetKind.Crate:
                    {
                        Vector3 pos = NetIO.ReadV3(r); int amount = r.ReadInt16();
                        var crate = LootCrate.Spawn(pos, amount);
                        crate.remote = true;
                        crate.netTarget = pos;
                        NetId.Register(crate.gameObject, id, NetKind.Crate);
                        break;
                    }
                    case NetKind.Whirlpool:
                    {
                        Vector3 pos = NetIO.ReadV3(r); float radius = r.ReadSingle(), depth = r.ReadSingle(), life = r.ReadSingle();
                        Whirlpool.Spawn(pos, radius, depth, life);
                        break;
                    }
                    case NetKind.Tornado:
                    {
                        Vector3 pos = NetIO.ReadV3(r), dir = NetIO.ReadV3(r);
                        float life = r.ReadSingle();
                        Tornado.Spawn(pos, dir, life);
                        break;
                    }
                    case NetKind.RogueWave:
                    {
                        Vector3 origin = NetIO.ReadV3(r), dir = NetIO.ReadV3(r);
                        float height = r.ReadSingle(), life = r.ReadSingle();
                        RogueWave.Spawn(origin, dir, height, life);
                        break;
                    }
                }
            }
            finally { Net.Replaying = false; }
        }
    }
}
