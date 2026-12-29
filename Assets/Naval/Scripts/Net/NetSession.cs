using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Unity.Collections;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Relay;
using Unity.Services.Relay.Models;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Naval
{
    /// <summary>
    /// Multiplayer for up to 4 captains, over Netcode for GameObjects' transport and custom messages.
    ///
    /// The host runs the game exactly as in single-player: enemies, loot, damage, XP, the run. Each
    /// client steers and fires its own ship and reports where it is and what it fired; the host sends
    /// back everything else (what spawned, where things are, health, the run's state).
    /// Nothing uses NetworkObjects: the world is built procedurally, so the host sends how to build
    /// each piece (with a random seed) and clients build their own copy.
    /// </summary>
    [DefaultExecutionOrder(-200)]
    public class NetSession : MonoBehaviour
    {
        enum Msg : byte
        {
            Hello = 1, Roster, Equip, Sail, Spawn, Despawn, Snapshot, OwnState, Shot, Damage, Xp,
            Captains, Card, RunState, Results, Log, Moment, ChoosingDone, Restart, Refused,
            /// <summary>Host to clients: every captain's camera view, for spectators.</summary>
            Views,
            /// <summary>Client to host: shove a ship the host owns (a velocity change).</summary>
            Shove,
            /// <summary>Either way: a ship caught fire (the host passes it on to everyone else).</summary>
            Ignite,
            /// <summary>Host to clients: a boss did something everyone must see (a spout, a tentacle strike).</summary>
            BossEvent,
            /// <summary>Client to host: our captain used a one-time summon (the host plays it for everyone).</summary>
            Summon,
            /// <summary>Host to clients: a cinematic hit (a crew record or a final blow) for everyone to watch.</summary>
            HitCam,
        }

        public static NetSession Instance { get; private set; }
        public const ushort DefaultPort = 7777;
        public const int MaxPlayers = 4;
        /// <summary>
        /// Bump whenever a message's layout changes. A crewmate on another build would misread the host's messages
        /// (and could be left in the haven when the host sails), so the host turns them away with a clear reason.
        /// </summary>
        public const int Protocol = 26;   // 26: pending levels in the upgrade moment, crew-only traffic, perk events reach clients
        const string Channel = "naval";
        const int SnapshotBatch = 24;

        /// <summary>One line for the menu: hosting, connecting, errors.</summary>
        public static string Status = "";
        public string address = "127.0.0.1";
        public string playerName = "";

        public class Member
        {
            public ulong client;
            public int slot;
            public string name;
            public List<string> equipped = new();
        }

        public readonly List<Member> Roster = new();
        public bool IsConnecting => Net.Online && Net.IsClient && !connected;
        public int PlayerCount => Net.Online ? Roster.Count : 1;

        NetworkManager nm;
        bool connected, unloading;
        float nextSnapshot, nextState, nextOwn, nextEquip, autoSailAt = -1f;
        string lastEquip = "";
        readonly Dictionary<ulong, Captain> copies = new();
        static readonly Dictionary<ulong, double> clockOffset = new();
        static readonly Color[] SlotFlags =
        {
            new(0.65f, 0.08f, 0.06f), new(0.1f, 0.35f, 0.8f), new(0.15f, 0.6f, 0.2f), new(0.85f, 0.65f, 0.1f),
        };

        public static NetSession Ensure()
        {
            if (Instance) return Instance;
            var go = new GameObject("Net Session");
            DontDestroyOnLoad(go);
            return go.AddComponent<NetSession>();
        }

        void Awake()
        {
            Instance = this;
            SceneManager.sceneLoaded += OnSceneLoaded;
            if (string.IsNullOrEmpty(playerName)) playerName = PlayerPrefs.GetString("PirateRun.Name", "Captain " + UnityEngine.Random.Range(10, 99));
            address = PlayerPrefs.GetString("PirateRun.Address", address);
        }

        void OnDestroy()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            if (Instance == this) Instance = null;
        }

        static bool argsDone;
        /// <summary>Testing: the host sets sail by itself once this many captains are in (0 = off).</summary>
        static int autoSail;

        /// <summary>
        /// Called by RunDirector each time the harbour loads. The first time, command-line flags can host
        /// or join straight away (for testing builds): -room (Relay room), -host (direct), -join CODE or
        /// -join 192.168.1.5, -name Anne, -port 7777, -autosail 2.
        /// </summary>
        public void OnRunStarted()
        {
            if (argsDone) return;
            argsDone = true;
            var args = Environment.GetCommandLineArgs();
            ushort port = DefaultPort;
            string join = null;
            bool host = false, room = false;
            for (int i = 0; i < args.Length; i++)
            {
                string a = args[i].ToLowerInvariant();
                string next = i + 1 < args.Length ? args[i + 1] : null;
                if (a == "-host") host = true;
                else if (a == "-room") room = true;
                else if (a == "-join") join = next != null && !next.StartsWith("-") ? next : "127.0.0.1";
                else if (a == "-name" && next != null) playerName = next;
                else if (a == "-port" && next != null && ushort.TryParse(next, out var p)) port = p;
                else if (a == "-autosail" && next != null && int.TryParse(next, out var n)) autoSail = n;
            }
            if (room) StartCoroutine(NextFrame(HostRoom));
            else if (host) StartCoroutine(NextFrame(() => Host(port)));
            else if (join != null) StartCoroutine(NextFrame(() => { if (LooksLikeAddress(join)) Join(join, port); else JoinRoom(join); }));
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { argsDone = false; autoSail = 0; Status = ""; RoomCode = ""; Notice = ""; NoticeAt = -99f; clockOffset.Clear(); Instance = null; }

        static IEnumerator NextFrame(Action a) { yield return null; a(); }

        public static Color FlagOf(int slot) => SlotFlags[Mathf.Clamp(slot, 0, SlotFlags.Length - 1)];
        static int CaptainId(ulong client) => 1 + (int)client;

        // ---------- starting and stopping ----------

        NetworkManager Manager()
        {
            if (nm) return nm;
            var go = new GameObject("Network Manager");
            DontDestroyOnLoad(go);
            var transport = go.AddComponent<UnityTransport>();
            nm = go.AddComponent<NetworkManager>();
            nm.NetworkConfig ??= new NetworkConfig();
            nm.NetworkConfig.NetworkTransport = transport;
            nm.NetworkConfig.EnableSceneManagement = false;
            nm.NetworkConfig.ConnectionApproval = false;
            nm.RunInBackground = true;
            nm.OnClientConnectedCallback += OnConnected;
            nm.OnClientDisconnectCallback += OnDisconnected;
            nm.OnTransportFailure += () => { Status = "Network error"; GoOffline(); };
            return nm;
        }

        /// <summary>The room code friends type to join (Relay), while hosting one. Empty for direct IP games.</summary>
        public static string RoomCode = "";
        /// <summary>A message to show once back in the harbour (e.g. the host ended the game).</summary>
        public static string Notice = "";
        public static float NoticeAt = -99f;
        /// <summary>Signing in or opening/joining a room: the menu waits.</summary>
        public bool Busy { get; private set; }

        UnityTransport Transport => (UnityTransport)Manager().NetworkConfig.NetworkTransport;

#if UNITY_WEBGL && !UNITY_EDITOR
        const string RelayProtocol = "wss";
#else
        const string RelayProtocol = "dtls";
#endif

        /// <summary>Sign in to Unity's services (anonymously, once per run of the game). Also used by the leaderboard.</summary>
        public static Task SignIn()
        {
            // One sign-in at a time: the leaderboard and a co-op room can both ask at once.
            if (signing == null || signing.IsFaulted || signing.IsCanceled
                || (signing.IsCompleted && !AuthenticationService.Instance.IsSignedIn)) signing = DoSignIn();
            return signing;
        }
        static Task signing;

        static async Task DoSignIn()
        {
            if (UnityServices.State != ServicesInitializationState.Initialized)
            {
                var options = new InitializationOptions();
                // Two copies of the game on one computer need different players: -name gives each its own.
                string profile = ProfileFromArgs();
                if (profile != null) options.SetProfile(profile);
                await UnityServices.InitializeAsync(options);
            }
            if (!AuthenticationService.Instance.IsSignedIn) await AuthenticationService.Instance.SignInAnonymouslyAsync();
        }

        static string ProfileFromArgs()
        {
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (!string.Equals(args[i], "-name", StringComparison.OrdinalIgnoreCase)) continue;
                var sb = new System.Text.StringBuilder();
                foreach (char ch in args[i + 1]) if (char.IsLetterOrDigit(ch) && sb.Length < 30) sb.Append(ch);
                return sb.Length > 0 ? sb.ToString() : null;
            }
            return null;
        }

        static string Explain(Exception e)
        {
            if (e is RelayServiceException r && r.Reason == RelayExceptionReason.JoinCodeNotFound) return "no room with that code";
            if (e is RelayServiceException r2 && r2.Reason == RelayExceptionReason.InvalidRequest) return "that isn't a room code";
            if (e is AuthenticationException || e is RequestFailedException)
            {
                string msg = e.Message;
                if (msg.Length > 90) msg = msg.Substring(0, 90) + "...";
                return msg;
            }
            return "check your internet connection";
        }

        /// <summary>Open a room through Unity Relay: friends join with a short code, no port forwarding.</summary>
        public async void HostRoom()
        {
            if (Net.Online || Busy) return;
            Busy = true;
            SaveName();
            Status = "Opening a room...";
            try
            {
                await SignIn();
                var alloc = await RelayService.Instance.CreateAllocationAsync(MaxPlayers - 1);
                string code = await RelayService.Instance.GetJoinCodeAsync(alloc.AllocationId);
                if (Net.Online) return;
                if (!StillInHaven()) { Status = ""; return; }   // set sail solo while Relay was answering
                Transport.UseWebSockets = RelayProtocol == "wss";
                Transport.SetRelayServerData(alloc.ToRelayServerData(RelayProtocol));
                if (StartHosting($"Room code {code}: friends press JOIN and type it in."))
                {
                    RoomCode = code;
                    Debug.Log($"[Net] Room open: {code}");
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[Net] Couldn't open a room: {e}");
                Status = "Couldn't open a room: " + Explain(e);
            }
            finally { Busy = false; }
        }

        static bool StillInHaven() => RunDirector.Instance == null || RunDirector.Instance.Phase == RunPhase.Haven;

        /// <summary>Join a friend's room by its code.</summary>
        public async void JoinRoom(string code)
        {
            if (Net.Online || Busy) return;
            code = (code ?? "").Trim().ToUpperInvariant();
            if (code.Length == 0) { Status = "Type the host's room code first"; return; }
            Busy = true;
            SaveName();
            PlayerPrefs.SetString("PirateRun.Address", code);
            Status = $"Looking for room {code}...";
            try
            {
                await SignIn();
                var join = await RelayService.Instance.JoinAllocationAsync(code);
                if (Net.Online) return;
                if (!StillInHaven()) { Status = ""; return; }   // set sail solo while Relay was answering
                Transport.UseWebSockets = RelayProtocol == "wss";
                Transport.SetRelayServerData(join.ToRelayServerData(RelayProtocol));
                address = code;
                StartJoining($"Joining room {code}...");
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[Net] Couldn't join room {code}: {e}");
                Status = $"Couldn't join {code}: " + Explain(e);
            }
            finally { Busy = false; }
        }

        /// <summary>A room code or an IP address, whichever was typed.</summary>
        public void JoinAny(string text)
        {
            text = (text ?? "").Trim();
            if (LooksLikeAddress(text)) Join(text);
            else JoinRoom(text);
        }

        public static bool LooksLikeAddress(string text) =>
            text.Length == 0 || text.Contains(".") || text.Contains(":") || text.Equals("localhost", StringComparison.OrdinalIgnoreCase);

        /// <summary>Host directly on this machine's IP (LAN, or with the port forwarded).</summary>
        public void Host(ushort port = DefaultPort)
        {
            if (Net.Online || Busy) return;
            SaveName();
            Transport.UseWebSockets = false;
            Transport.SetConnectionData("127.0.0.1", port, "0.0.0.0");
            StartHosting($"Hosting on port {port}. Friends join with your IP: {LocalAddresses()}");
        }

        bool StartHosting(string status)
        {
            var m = Manager();
            if (!m.StartHost()) { Status = "Couldn't start hosting"; return false; }
            Net.Online = true; Net.IsHost = true; connected = true;
            Application.runInBackground = true;
            m.CustomMessagingManager.RegisterNamedMessageHandler(Channel, OnMessage);
            Roster.Clear();
            Roster.Add(new Member { client = m.LocalClientId, slot = 0, name = playerName, equipped = Trinkets.Effective() });
            EnsureCaptains();
            Status = status;
            return true;
        }

        public void Join(string addr, ushort port = DefaultPort)
        {
            if (Net.Online || Busy) return;
            address = string.IsNullOrWhiteSpace(addr) ? "127.0.0.1" : addr.Trim();
            SaveName();
            PlayerPrefs.SetString("PirateRun.Address", address);
            Transport.UseWebSockets = false;
            Transport.SetConnectionData(address, port);
            StartJoining($"Connecting to {address}...");
        }

        void StartJoining(string status)
        {
            var m = Manager();
            Net.Online = true; Net.IsHost = false; connected = false;
            Application.runInBackground = true;
            if (!m.StartClient()) { Status = "Couldn't start the connection"; GoOffline(); return; }
            m.CustomMessagingManager.RegisterNamedMessageHandler(Channel, OnMessage);
            Status = status;
        }

        public void Leave()
        {
            Status = "Left the game";
            GoOffline();
        }

        void GoOffline()
        {
            bool wasOnline = Net.Online;
            if (nm && nm.IsListening) nm.Shutdown();
            Net.Online = false; Net.IsHost = true; connected = false;
            RoomCode = "";
            Roster.Clear();
            copies.Clear();
            clockOffset.Clear();
            OceanWaves.NetTimeOffset = 0f;
            UpgradeDirector.ApplyTimeScale(1f);
            // Back to a clean single-player harbour.
            if (wasOnline) ReloadScene();
        }

        /// <summary>Tidy the name and keep it: the title screen's box sets it, rooms and the leaderboard use it.</summary>
        public void SaveName()
        {
            if (string.IsNullOrWhiteSpace(playerName)) playerName = "Captain";
            playerName = playerName.Trim();
            if (playerName.Length > 16) playerName = playerName.Substring(0, 16);
            PlayerPrefs.SetString("PirateRun.Name", playerName);
        }

        static string LocalAddresses()
        {
            try
            {
                var list = new List<string>();
                foreach (var a in System.Net.Dns.GetHostEntry(System.Net.Dns.GetHostName()).AddressList)
                    if (a.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork) list.Add(a.ToString());
                return list.Count > 0 ? string.Join(", ", list) : "unknown";
            }
            catch { return "unknown"; }
        }

        void OnConnected(ulong client)
        {
            if (Net.IsHost || client != nm.LocalClientId) return;
            connected = true;
            Status = $"Connected to {address}";
            lastEquip = string.Join(",", Trinkets.Effective());
            SendToHost(Pack(Msg.Hello, w => { w.Write(playerName); w.Write(lastEquip); w.Write(Protocol); }));
            Debug.Log($"[Net] connected to {address}, said hello as {playerName}");
        }

        void OnDisconnected(ulong client)
        {
            if (Net.IsHost)
            {
                if (client == nm.LocalClientId) return;
                var m = Roster.Find(x => x.client == client);
                if (m == null) return;
                Roster.Remove(m);
                if (UpgradeDirector.Instance) UpgradeDirector.Instance.OnNetChoosingDone(client);   // don't wait on a captain who left
                if (copies.TryGetValue(client, out var cap) && cap) Destroy(cap.gameObject);
                copies.Remove(client);
                RunLog.Post($"{m.name} left the crew", new Color(1f, 0.7f, 0.5f));
                BroadcastRoster();
                return;
            }
            if (!Net.Online) return;
            if (string.IsNullOrEmpty(Status) || !Status.StartsWith("Refused")) Status = connected ? "The host ended the game (or the connection dropped)" : $"Couldn't reach {address}";
            Notice = Status;
            NoticeAt = Time.unscaledTime;
            GoOffline();
        }

        void ReloadScene()
        {
            unloading = true;
            if (RunDirector.Instance) RunDirector.Instance.LocalRestart();
            else SceneManager.LoadScene(SceneManager.GetActiveScene().name);
        }

        void OnSceneLoaded(Scene s, LoadSceneMode mode)
        {
            unloading = false;
            slotOriginSet = false;
            placedNearHost = false;
            copies.Clear();
            if (Net.Online) StartCoroutine(AfterLoad());
        }

        IEnumerator AfterLoad()
        {
            yield return null; // let the scene's own Start methods run first
            EnsureCaptains();
        }

        // ---------- captains ----------

        Vector3 slotBase;
        Quaternion slotRot;
        bool slotBaseSet;

        Vector3 SlotPosition(int slot)
        {
            var local = Captain.Local;
            if (!slotBaseSet && local != null)
            {
                slotBase = local.transform.position - local.transform.right * 45f * MySlot();
                slotRot = local.transform.rotation;
                slotBaseSet = true;
            }
            return slotBase + slotRot * Vector3.right * 45f * slot;
        }

        int MySlot()
        {
            if (nm == null) return 0;
            var m = Roster.Find(x => x.client == nm.LocalClientId);
            return m != null ? m.slot : 0;
        }

        /// <summary>Make sure every player in the roster has a ship here, and ours has the right id and place.</summary>
        void EnsureCaptains()
        {
            var local = Captain.Local;
            if (local == null || nm == null) return;
            ulong me = nm.LocalClientId;
            local.OwnerClientId = me;
            NetId.Register(local.gameObject, CaptainId(me), NetKind.Captain);
            var run = RunDirector.Instance;
            bool inHaven = run == null || run.Phase == RunPhase.Haven;

            slotBaseSet = false;
            var mine = Roster.Find(x => x.client == me);
            if (mine != null)
            {
                local.displayName = mine.name;
                if (inHaven && mine.slot > 0)
                {
                    // Line up beside the host.
                    Vector3 p = SlotPositionForLocal(local, mine.slot);
                    var rb = local.GetComponent<Rigidbody>();
                    if (rb) { rb.position = p; rb.linearVelocity = Vector3.zero; }
                    local.transform.position = p;
                }
                if (mine.slot > 0 && local.Builder.flagColor != FlagOf(mine.slot))
                {
                    local.Builder.flagColor = FlagOf(mine.slot);
                    if (local.Builder.IsBuilt) local.Builder.Rebuild();
                }
            }

            foreach (var m in Roster)
            {
                if (m.client == me) continue;
                if (!copies.TryGetValue(m.client, out var cap) || cap == null)
                {
                    cap = ShipFactory.CreateRemoteCaptain(local, SlotPosition(m.slot), local.transform.rotation, FlagOf(m.slot));
                    cap.MarkRemote(m.client);
                    NetId.Register(cap.gameObject, CaptainId(m.client), NetKind.Captain);
                    NetPuppet.Make(cap.gameObject, Net.IsHost ? m.client : NetworkManager.ServerClientId);
                    copies[m.client] = cap;
                    if (run && run.Phase == RunPhase.Haven) cap.Ship.controlsEnabled = false;
                }
                cap.displayName = m.name;
                cap.gameObject.name = $"Captain {m.name}";
            }
            var gone = new List<ulong>();
            foreach (var kv in copies) if (Roster.Find(x => x.client == kv.Key) == null) gone.Add(kv.Key);
            foreach (var id in gone) { if (copies[id]) Destroy(copies[id].gameObject); copies.Remove(id); }
        }

        Vector3 slotOrigin;
        bool slotOriginSet;

        Vector3 SlotPositionForLocal(Captain local, int slot)
        {
            // Our scene ship starts where the host's does; step out to our slot from there, once.
            if (!slotOriginSet) { slotOrigin = local.transform.position; slotOriginSet = true; }
            return slotOrigin + local.transform.right * 45f * slot;
        }

        /// <summary>The trinkets a captain's player is wearing.</summary>
        public static List<string> EquippedOf(Captain c)
        {
            if (!Net.Online || Instance == null || c.IsLocal) return Trinkets.Effective();
            var m = Instance.Roster.Find(x => x.client == c.OwnerClientId);
            return m != null ? new List<string>(m.equipped) : new List<string>();
        }

        /// <summary>The ship a connected player sails (null if none yet).</summary>
        public static Captain CaptainFor(ulong client) => CaptainOf(client);

        static Captain CaptainOf(ulong client)
        {
            var n = NetId.Get(CaptainId(client));
            return n ? n.GetComponent<Captain>() : null;
        }

        // ---------- sending ----------

        static byte[] Pack(Msg type, Action<BinaryWriter> body)
        {
            using var ms = new MemoryStream();
            using var w = new BinaryWriter(ms);
            w.Write((byte)type);
            body?.Invoke(w);
            w.Flush();
            return ms.ToArray();
        }

        void SendTo(ulong client, byte[] data, bool reliable = true)
        {
            if (nm == null || !nm.IsListening) return;
            var writer = new FastBufferWriter(data.Length + 8, Allocator.Temp);
            try
            {
                writer.WriteValueSafe(data.Length);
                writer.WriteBytesSafe(data);
                nm.CustomMessagingManager.SendNamedMessage(Channel, client, writer,
                    reliable ? NetworkDelivery.ReliableFragmentedSequenced : NetworkDelivery.UnreliableSequenced);
            }
            finally { writer.Dispose(); }
        }

        void SendToClients(byte[] data, bool reliable = true, ulong except = ulong.MaxValue)
        {
            if (nm == null || !nm.IsListening || !nm.IsServer) return;
            // The crew, not every connection: a refused player waiting out its disconnect, or one whose hello hasn't
            // arrived, must not get the run's traffic (a RunState saying "at sea" would sail them off).
            foreach (var m in Roster)
                if (m.client != nm.LocalClientId && m.client != except) SendTo(m.client, data, reliable);
        }

        /// <summary>Host: is this connection a crew member (said hello and was let in)?</summary>
        public static bool InCrew(ulong client) => Instance != null && Instance.Roster.Exists(m => m.client == client);

        void SendToHost(byte[] data, bool reliable = true)
        {
            if (connected) SendTo(NetworkManager.ServerClientId, data, reliable);
        }

        void BroadcastRoster()
        {
            SendToClients(Pack(Msg.Roster, w =>
            {
                w.Write((byte)Roster.Count);
                foreach (var m in Roster) { w.Write(m.client); w.Write((byte)m.slot); w.Write(m.name); }
            }));
            EnsureCaptains();
        }

        // ---------- called by the game ----------

        public static void BroadcastLog(string text, Color color)
        {
            if (Instance == null) return;
            Instance.SendToClients(Pack(Msg.Log, w => { w.Write(text); NetIO.Write(w, color); }));
        }

        public static void SendLog(ulong client, string text, Color color)
        {
            if (Instance == null) return;
            Instance.SendTo(client, Pack(Msg.Log, w => { w.Write(text); NetIO.Write(w, color); }));
        }

        /// <summary>Client: damage worked out here that involves our own ship goes to the host to apply.</summary>
        public static void ClientDamage(Health target, float amount, Vector3 point, Health source)
        {
            if (Instance == null) return;
            var me = Captain.Local;
            if (me == null || (target != me.Health && source != me.Health)) return;
            int targetId = NetId.IdOf(target);
            if (targetId == 0) return;
            Instance.SendToHost(Pack(Msg.Damage, w =>
            {
                w.Write(targetId); w.Write(amount); NetIO.Write(w, point); w.Write(NetId.IdOf(source));
            }));
        }

        /// <summary>Client: a shove we caused on a ship the host simulates (an enemy).</summary>
        public static void ClientShove(Health target, Vector3 velocityChange)
        {
            if (Instance == null) return;
            int targetId = NetId.IdOf(target);
            if (targetId == 0) return;
            Instance.SendToHost(Pack(Msg.Shove, w => { w.Write(targetId); NetIO.Write(w, velocityChange); }));
        }

        /// <summary>A ship caught fire here: tell the others so they see it (and the host burns it).</summary>
        public static void SendIgnite(Health target, Health source)
        {
            if (Instance == null) return;
            int targetId = NetId.IdOf(target);
            if (targetId == 0) return;
            var data = Pack(Msg.Ignite, w => { w.Write(targetId); w.Write(NetId.IdOf(source)); });
            if (Net.IsHost) Instance.SendToClients(data); else Instance.SendToHost(data);
        }

        /// <summary>Host: a boss move, played on every machine (see <see cref="BossEvents"/>).</summary>
        public static void HostBossEvent(Health boss, byte kind, Health target, Vector3 pos)
        {
            if (Instance == null || !Net.IsHost) return;
            int id = NetId.IdOf(boss);
            if (id == 0) return;
            Instance.SendToClients(Pack(Msg.BossEvent, w => { w.Write(id); w.Write(kind); w.Write(NetId.IdOf(target)); NetIO.Write(w, pos); }));
        }

        /// <summary>Host: a cinematic hit everyone plays (see <see cref="Naval.HitCam"/>); who is the captain's name.</summary>
        public static void HostHitCam(Health target, byte kind, float amount, string who)
        {
            if (Instance == null || !Net.IsHost) return;
            int id = NetId.IdOf(target);
            if (id == 0) return;
            Instance.SendToClients(Pack(Msg.HitCam, w => { w.Write(id); w.Write(kind); w.Write(amount); w.Write(who ?? ""); }));
        }

        /// <summary>Client: we used a summon; the host runs it (and tells everyone).</summary>
        public static void ClientSummon(Captain c, Summon kind)
        {
            if (Instance == null || c == null) return;
            Instance.SendToHost(Pack(Msg.Summon, w => { w.Write(NetId.IdOf(c)); w.Write((byte)kind); }));
        }

        static void ReadIgnite(System.IO.BinaryReader r)
        {
            var target = NetId.HealthOf(r.ReadInt32());
            var source = NetId.HealthOf(r.ReadInt32());
            if (target) Burning.IgniteFromNetwork(target, source);
        }

        public static void ClientXP(float amount, string reason, bool skill)
        {
            if (Instance == null) return;
            Instance.SendToHost(Pack(Msg.Xp, w => { w.Write(amount); w.Write(reason ?? ""); w.Write(skill); }));
        }

        /// <summary>A shot was fired here: the host sends it to everyone, a client sends its own to the host.</summary>
        public static void ShotFired(Projectile p)
        {
            if (Instance == null || !Net.Online) return;
            int owner = NetId.IdOf(p.Owner);
            var data = Pack(Msg.Shot, w => WriteShot(w, p, owner));
            if (Net.IsHost) Instance.SendToClients(data);
            else if (p.Owner != null && Captain.Local != null && p.Owner == Captain.Local.Health) Instance.SendToHost(data);
        }

        static void WriteShot(BinaryWriter w, Projectile p, int owner)
        {
            NetIO.Write(w, p.LaunchPosition); NetIO.Write(w, p.LaunchVelocity);
            w.Write(p.Damage); w.Write((byte)p.Team); w.Write((byte)p.ShotKind); w.Write(p.SplashRadius);
            w.Write((byte)((p.Incendiary ? 1 : 0) | (p.Cluster ? 2 : 0) | (p.Chain ? 4 : 0))); w.Write(owner);
        }

        static Projectile ReadShot(BinaryReader r)
        {
            Vector3 pos = NetIO.ReadV3(r), vel = NetIO.ReadV3(r);
            float damage = r.ReadSingle(); int team = r.ReadByte(); var kind = (Projectile.Kind)r.ReadByte();
            float splash = r.ReadSingle(); int flags = r.ReadByte(); int owner = r.ReadInt32();
            bool fire = (flags & 1) != 0;
            Projectile.FromNetwork = true;
            try
            {
                var p = Projectile.Launch(pos, vel, damage, team, kind, splash);
                p.Owner = NetId.HealthOf(owner);
                p.Incendiary = fire;
                p.Cluster = (flags & 2) != 0;
                p.Chain = (flags & 4) != 0;
                float fx = kind switch { Projectile.Kind.Mortar => 1.6f, Projectile.Kind.Swivel => 0.4f, _ => 1f };
                FX.MuzzleFlash(pos, vel.normalized, fx);
                return p;
            }
            finally { Projectile.FromNetwork = false; }
        }

        public void HostSpawned(NetKind kind, int id, int seed, Action<BinaryWriter> body)
        {
            SendToClients(Pack(Msg.Spawn, w => { w.Write((byte)kind); w.Write(id); w.Write(seed); body(w); }));
        }

        public void HostSpawnedCrate(LootCrate crate)
        {
            var id = NetId.Assign(crate.gameObject, NetKind.Crate);
            Vector3 pos = crate.transform.position;
            int amount = crate.amount;
            HostSpawned(NetKind.Crate, id.id, 0, w => { NetIO.Write(w, pos); w.Write((short)amount); });
        }

        public void HostSpawnedWhirlpool(Vector3 pos, float radius, float depth, float lifetime)
        {
            HostSpawned(NetKind.Whirlpool, 0, 0, w => { NetIO.Write(w, pos); w.Write(radius); w.Write(depth); w.Write(lifetime); });
        }

        public void HostSpawnedTornado(Vector3 pos, Vector3 dir, float lifetime)
        {
            HostSpawned(NetKind.Tornado, 0, 0, w => { NetIO.Write(w, pos); NetIO.Write(w, dir); w.Write(lifetime); });
        }

        public void HostSpawnedRogueWave(Vector3 origin, Vector3 dir, float height, float lifetime)
        {
            HostSpawned(NetKind.RogueWave, 0, 0, w => { NetIO.Write(w, origin); NetIO.Write(w, dir); w.Write(height); w.Write(lifetime); });
        }

        public void HostDespawned(int id)
        {
            if (unloading) return;
            SendToClients(Pack(Msg.Despawn, w => w.Write(id)));
        }

        public void HostSail(Vector3 dir)
        {
            SendToClients(Pack(Msg.Sail, w =>
            {
                NetIO.Write(w, dir);
                var run = RunDirector.Instance;
                w.Write((byte)(run ? run.Entry : RunDirector.StartEntry.Normal));
                w.Write((byte)Captain.All.Count);
                foreach (var c in Captain.All)
                {
                    w.Write(NetId.IdOf(c));
                    w.Write(string.Join(",", EquippedOf(c)));
                    NetIO.Write(w, run && run.StartPositions.TryGetValue(c, out var sp) ? sp : c.transform.position);
                }
            }));
        }

        public void HostResults()
        {
            SendState();
            var run = RunDirector.Instance;
            SendToClients(Pack(Msg.Results, w => run.NetWriteResults(w)));
        }

        public void HostRestart()
        {
            SendToClients(Pack(Msg.Restart, null));
            ReloadScene();
        }

        public void SendUpgradeMoment(ulong client, int pending) => SendTo(client, Pack(Msg.Moment, w => w.Write((short)Mathf.Clamp(pending, 0, short.MaxValue))));

        public void SendChoosingDone() => SendToHost(Pack(Msg.ChoosingDone, null));

        /// <summary>A card was picked here: tell the others so every copy of the ship matches.</summary>
        public void CardPicked(Captain c, string cardId, int rarity = 0)
        {
            var data = Pack(Msg.Card, w => { w.Write(NetId.IdOf(c)); w.Write(cardId); w.Write((byte)rarity); });
            if (Net.IsHost) SendToClients(data);
            else SendToHost(data);
        }

        // ---------- receiving ----------

        void OnMessage(ulong sender, FastBufferReader reader)
        {
            reader.ReadValueSafe(out int len);
            var buf = new byte[len];
            reader.ReadBytesSafe(ref buf, len);
            using var r = new BinaryReader(new MemoryStream(buf));
            var type = (Msg)r.ReadByte();
            try
            {
                if (Net.IsHost) HostReceive(sender, type, r, buf);
                else ClientReceive(type, r);
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[Net] {type} from {sender}: {e}");
            }
        }

        void HostReceive(ulong sender, Msg type, BinaryReader r, byte[] raw)
        {
            var run = RunDirector.Instance;
            switch (type)
            {
                case Msg.Hello:
                {
                    string name = r.ReadString();
                    string equip = r.ReadString();
                    // Builds before the protocol number sent none.
                    int protocol = r.BaseStream.Position < r.BaseStream.Length ? r.ReadInt32() : 0;
                    Debug.Log($"[Net] hello from {name} (client {sender}, protocol {protocol})");
                    if (protocol != Protocol || (run && run.Phase != RunPhase.Haven) || Roster.Count >= MaxPlayers)
                    {
                        string why = protocol != Protocol ? "you're on a different version of the game: both captains need the same build"
                            : Roster.Count >= MaxPlayers ? "the crew is full" : "they've already set sail";
                        Debug.Log($"[Net] refused {name}: {why}");
                        SendTo(sender, Pack(Msg.Refused, w => w.Write(why)));
                        StartCoroutine(DisconnectSoon(sender));
                        return;
                    }
                    int slot = 0;
                    while (Roster.Exists(x => x.slot == slot)) slot++;
                    var m = new Member { client = sender, slot = slot, name = UniqueName(name) };
                    if (equip.Length > 0) m.equipped.AddRange(equip.Split(','));
                    Roster.Add(m);
                    BroadcastRoster();
                    RunLog.Post($"{m.name} joined the crew!", new Color(0.5f, 1f, 0.6f));
                    break;
                }
                case Msg.Equip:
                {
                    var m = Roster.Find(x => x.client == sender);
                    string equip = r.ReadString();
                    if (m != null) { m.equipped.Clear(); if (equip.Length > 0) m.equipped.AddRange(equip.Split(',')); }
                    break;
                }
                case Msg.OwnState:
                {
                    double t = r.ReadDouble();
                    UpdateClock(sender, t);
                    var c = CaptainOf(sender);
                    ReadOwnState(r, c, t);
                    break;
                }
                case Msg.Shot:
                {
                    ReadShot(r);
                    SendToClients(raw, true, sender);
                    break;
                }
                case Msg.Damage:
                {
                    var target = NetId.HealthOf(r.ReadInt32());
                    float amount = Mathf.Min(r.ReadSingle(), 2000f);
                    Vector3 point = NetIO.ReadV3(r);
                    var source = NetId.HealthOf(r.ReadInt32());
                    if (target) target.TakeDamage(amount, point, source, "co-op client");
                    break;
                }
                case Msg.Shove:
                {
                    var target = NetId.HealthOf(r.ReadInt32());
                    Vector3 dv = Vector3.ClampMagnitude(NetIO.ReadV3(r), 40f);
                    var trb = target ? target.GetComponent<Rigidbody>() : null;
                    if (trb && !trb.isKinematic && target.GetComponent<Captain>() == null) trb.AddForce(dv, ForceMode.VelocityChange);
                    break;
                }
                case Msg.Ignite:
                    ReadIgnite(r);
                    SendToClients(raw, true, sender);
                    break;
                case Msg.Xp:
                {
                    float amount = Mathf.Min(r.ReadSingle(), 500f);
                    string reason = r.ReadString();
                    bool skill = r.ReadBoolean();
                    var c = CaptainOf(sender);
                    if (c) c.AddXP(amount, reason, skill);
                    break;
                }
                case Msg.Card:
                {
                    var n = NetId.Get(r.ReadInt32());
                    var card = UpgradeCards.Get(r.ReadString());
                    int rarity = r.BaseStream.Position < r.BaseStream.Length ? r.ReadByte() : 0;
                    var c = n ? n.GetComponent<Captain>() : null;
                    if (c == null || card == null || c.OwnerClientId != sender) return;
                    UpgradeCards.Apply(c, card, null, rarity);
                    c.PendingLevels = Mathf.Max(0, c.PendingLevels - 1);
                    if (UpgradeDirector.Instance) UpgradeDirector.Instance.OnNetPicked(sender);
                    SendToClients(raw, true, sender);
                    break;
                }
                case Msg.ChoosingDone:
                    if (UpgradeDirector.Instance) UpgradeDirector.Instance.OnNetChoosingDone(sender);
                    break;
                case Msg.Summon:
                {
                    var n = NetId.Get(r.ReadInt32());
                    var kind = (Summon)r.ReadByte();
                    var c = n ? n.GetComponent<Captain>() : null;
                    if (c == null || c.OwnerClientId != sender || c.IsSunk || (int)kind >= Summons.Count) return;
                    var s = c.GetComponent<Summons>();
                    if (s) s.HostBegin(kind);
                    break;
                }
            }
        }

        string UniqueName(string name)
        {
            name = string.IsNullOrWhiteSpace(name) ? "Captain" : name.Trim();
            if (name.Length > 16) name = name.Substring(0, 16);
            string n = name;
            for (int i = 2; Roster.Exists(x => x.name == n); i++) n = $"{name} {i}";
            return n;
        }

        IEnumerator DisconnectSoon(ulong client)
        {
            yield return new WaitForSecondsRealtime(0.5f);
            if (nm && nm.IsServer) nm.DisconnectClient(client);
        }

        void ClientReceive(Msg type, BinaryReader r)
        {
            var run = RunDirector.Instance;
            switch (type)
            {
                case Msg.Roster:
                {
                    int n = r.ReadByte();
                    Roster.Clear();
                    for (int i = 0; i < n; i++)
                        Roster.Add(new Member { client = r.ReadUInt64(), slot = r.ReadByte(), name = r.ReadString() });
                    EnsureCaptains();
                    break;
                }
                case Msg.Sail:
                {
                    Vector3 dir = NetIO.ReadV3(r);
                    var entry = (RunDirector.StartEntry)r.ReadByte();
                    int n = r.ReadByte();
                    Debug.Log($"[Net] host set sail ({n} captains, run {(run ? run.Phase.ToString() : "missing")})");
                    Vector3 myStart = Captain.Local ? Captain.Local.transform.position : Vector3.zero;
                    try
                    {
                        for (int i = 0; i < n; i++)
                        {
                            int netId = r.ReadInt32();
                            string equip = r.ReadString();
                            Vector3 start = NetIO.ReadV3(r);
                            var id = NetId.Get(netId);
                            var c = id ? id.GetComponent<Captain>() : null;
                            if (c == null) { Debug.LogWarning($"[Net] sail: no captain {netId} here"); continue; }
                            if (c.IsLocal) myStart = start;
                            try
                            {
                                if (equip.Length > 0) Trinkets.ApplyList(equip.Split(','), c.loadout);
                                c.ApplyLoadout(c.Builder.IsBuilt, true);
                            }
                            catch (Exception e) { Debug.LogWarning($"[Net] sail: fitting out {c.displayName} failed: {e}"); }
                            if (!c.IsLocal) c.Ship.controlsEnabled = true;
                        }
                    }
                    catch (Exception e) { Debug.LogWarning($"[Net] sail: bad captain list: {e}"); }
                    // Whatever went wrong above, this crewmate leaves the haven with the host.
                    if (run) run.ClientSailed(dir, myStart, entry);
                    else Debug.LogWarning("[Net] sail: no run here to start");
                    break;
                }
                case Msg.Spawn:
                {
                    var kind = (NetKind)r.ReadByte();
                    int id = r.ReadInt32(), seed = r.ReadInt32();
                    NetWorld.Replay(kind, id, seed, r, run ? run.World : null);
                    break;
                }
                case Msg.Despawn:
                {
                    var n = NetId.Get(r.ReadInt32());
                    if (n) Destroy(n.gameObject);
                    break;
                }
                case Msg.Snapshot:
                    ReadSnapshot(r);
                    break;
                case Msg.Shot:
                    ReadShot(r);
                    break;
                case Msg.Views:
                {
                    int n = r.ReadByte();
                    for (int i = 0; i < n; i++)
                    {
                        var id = NetId.Get(r.ReadInt32());
                        var c = id ? id.GetComponent<Captain>() : null;
                        if (c && !c.IsLocal) c.ReadView(r);
                        else { NetIO.ReadV3(r); r.ReadSingle(); r.ReadSingle(); r.ReadSingle(); }
                    }
                    break;
                }
                case Msg.Captains:
                {
                    int n = r.ReadByte();
                    for (int i = 0; i < n; i++)
                    {
                        var id = NetId.Get(r.ReadInt32());
                        int size = r.ReadInt16();
                        long end = r.BaseStream.Position + size;
                        var c = id ? id.GetComponent<Captain>() : null;
                        if (c) c.NetRead(r);
                        r.BaseStream.Position = end; // unknown captain: skip its fields
                    }
                    break;
                }
                case Msg.Card:
                {
                    var id = NetId.Get(r.ReadInt32());
                    var card = UpgradeCards.Get(r.ReadString());
                    int rarity = r.BaseStream.Position < r.BaseStream.Length ? r.ReadByte() : 0;
                    var c = id ? id.GetComponent<Captain>() : null;
                    if (c && card != null && !c.IsLocal) UpgradeCards.Apply(c, card, null, rarity);
                    break;
                }
                case Msg.RunState:
                {
                    double t = r.ReadDouble();
                    UpdateClock(NetworkManager.ServerClientId, t);
                    if (run) run.NetRead(r); else return;
                    if (WeatherDirector.Instance) WeatherDirector.Instance.NetRead(r); else return;
                    if (UpgradeDirector.Instance) UpgradeDirector.Instance.NetRead(r);
                    break;
                }
                case Msg.Results:
                    if (run) run.NetReadResults(r);
                    break;
                case Msg.Log:
                {
                    string text = r.ReadString();
                    RunLog.PostLocal(text, NetIO.ReadColor(r));
                    break;
                }
                case Msg.Ignite:
                    ReadIgnite(r);
                    break;
                case Msg.BossEvent:
                {
                    var boss = NetId.HealthOf(r.ReadInt32());
                    byte kind = r.ReadByte();
                    var target = NetId.HealthOf(r.ReadInt32());
                    Vector3 pos = NetIO.ReadV3(r);
                    if (!boss) break;
                    // Attack warnings go to the ship's telegraph, not to any boss on it.
                    bool warning = kind >= ShipTelegraph.First && kind <= ShipTelegraph.Last;
                    IBossEvents events = null;
                    if (warning)
                    {
                        var tele = boss.GetComponent<ShipTelegraph>();
                        events = tele != null ? tele : boss.gameObject.AddComponent<ShipTelegraph>();
                    }
                    else foreach (var e in boss.GetComponents<IBossEvents>()) if (!(e is ShipTelegraph)) { events = e; break; }
                    // The escort's prize is an ordinary merchant until the host says otherwise.
                    if (events == null && kind >= TowedPrize.EvPrize) events = boss.gameObject.AddComponent<TowedPrize>();
                    events?.OnBossEvent(kind, target, pos);
                    break;
                }
                case Msg.HitCam:
                {
                    var target = NetId.HealthOf(r.ReadInt32());
                    byte kind = r.ReadByte();
                    float amount = r.ReadSingle();
                    string who = r.ReadString();
                    HitCam.OnNet(kind, target, amount, who);
                    break;
                }
                case Msg.Moment:
                {
                    int pending = r.BaseStream.Position < r.BaseStream.Length ? r.ReadInt16() : 0;
                    if (UpgradeDirector.Instance) UpgradeDirector.Instance.OnNetMoment(pending);
                }
                    break;
                case Msg.Restart:
                    ReloadScene();
                    break;
                case Msg.Refused:
                    Status = "Refused: " + r.ReadString();
                    Debug.Log($"[Net] {Status}");
                    break;
            }
        }

        // ---------- clocks ----------

        static void UpdateClock(ulong source, double remoteTime)
        {
            double est = remoteTime - Time.timeAsDouble;
            if (!clockOffset.TryGetValue(source, out var o) || Math.Abs(est - o) > 1.0) clockOffset[source] = est;
            else clockOffset[source] = o + (est - o) * 0.05;
        }

        /// <summary>Our best guess of <paramref name="source"/>'s clock right now.</summary>
        public static double RemoteNow(ulong source) =>
            Time.timeAsDouble + (clockOffset.TryGetValue(source, out var o) ? o : 0.0);

        // ---------- regular updates ----------

        void Update()
        {
            if (!Net.Online || nm == null || !nm.IsListening) return;
            float now = Time.unscaledTime;
            if (Net.IsHost)
            {
                if (now >= nextSnapshot) { nextSnapshot = now + 1f / 15f; SendSnapshot(); SendViews(); }
                if (now >= nextState) { nextState = now + 0.25f; SendState(); }
                var run = RunDirector.Instance;
                if (autoSail > 0 && Roster.Count >= autoSail && run && run.Phase == RunPhase.Haven)
                {
                    if (autoSailAt < 0f) autoSailAt = now + 3f;
                    else if (now >= autoSailAt) { autoSailAt = -1f; run.SetSail(); }
                }
            }
            else
            {
                if (clockOffset.TryGetValue(NetworkManager.ServerClientId, out var o)) OceanWaves.NetTimeOffset = (float)o;
                if (now >= nextOwn) { nextOwn = now + 0.05f; SendOwnState(); }
                if (now >= nextEquip && connected)
                {
                    nextEquip = now + 0.5f;
                    string eq = string.Join(",", Trinkets.Effective());
                    if (eq != lastEquip) { lastEquip = eq; SendToHost(Pack(Msg.Equip, w => w.Write(eq))); }
                }
            }
        }

        void SendState()
        {
            var run = RunDirector.Instance;
            if (run == null || WeatherDirector.Instance == null || UpgradeDirector.Instance == null) return;
            SendToClients(Pack(Msg.RunState, w =>
            {
                w.Write(Time.timeAsDouble);
                run.NetWrite(w);
                WeatherDirector.Instance.NetWrite(w);
                UpgradeDirector.Instance.NetWrite(w);
            }));
            SendToClients(Pack(Msg.Captains, w =>
            {
                w.Write((byte)Captain.All.Count);
                foreach (var c in Captain.All)
                {
                    w.Write(NetId.IdOf(c));
                    using var ms = new MemoryStream();
                    using (var cw = new BinaryWriter(ms)) c.NetWrite(cw);
                    var bytes = ms.ToArray();
                    w.Write((short)bytes.Length);
                    w.Write(bytes);
                }
            }));
        }

        /// <summary>Host: everyone's camera view, so a sunk player can watch through a crewmate's eyes.</summary>
        void SendViews()
        {
            var run = RunDirector.Instance;
            if (run == null || run.Phase == RunPhase.Haven) return;
            SendToClients(Pack(Msg.Views, w =>
            {
                int n = 0;
                foreach (var c in Captain.All) if (c && c.HasView) n++;
                w.Write((byte)n);
                foreach (var c in Captain.All)
                {
                    if (!c || !c.HasView) continue;
                    w.Write(NetId.IdOf(c));
                    c.WriteView(w);
                }
            }), false);
        }

        readonly List<NetId> batch = new();

        void SendSnapshot()
        {
            batch.Clear();
            foreach (var n in NetId.All)
                if (n != null && n.kind != NetKind.Rock && n.kind != NetKind.Island && n.kind != NetKind.Whirlpool) batch.Add(n);
            double t = Time.timeAsDouble;
            for (int start = 0; start < batch.Count; start += SnapshotBatch)
            {
                int count = Mathf.Min(SnapshotBatch, batch.Count - start);
                int from = start;
                SendToClients(Pack(Msg.Snapshot, w =>
                {
                    w.Write(t);
                    w.Write((byte)count);
                    for (int i = from; i < from + count; i++) WriteEntity(w, batch[i]);
                }), false);
            }
        }

        static void WriteEntity(BinaryWriter w, NetId n)
        {
            var tr = n.transform;
            w.Write(n.id);
            NetIO.Write(w, tr.position);
            NetIO.Write(w, tr.rotation);
            var h = n.Health;
            w.Write(h ? h.Current : 0f);
            w.Write(h ? h.maxHealth : 0f);
            w.Write(h ? NetId.IdOf(h.LastAttacker) : 0);
            byte flags = 0;
            if (h && h.IsDead) flags |= 1;
            var ship = n.GetComponent<ShipController>();
            if (ship) flags |= (byte)((Mathf.Clamp(ship.sailLevel, 0, 3) << 1) | (ship.controlsEnabled ? 8 : 0));
            w.Write(flags);
        }

        void ReadSnapshot(BinaryReader r)
        {
            double t = r.ReadDouble();
            UpdateClock(NetworkManager.ServerClientId, t);
            int count = r.ReadByte();
            for (int i = 0; i < count; i++)
            {
                int id = r.ReadInt32();
                Vector3 pos = NetIO.ReadV3(r);
                Quaternion rot = NetIO.ReadQ(r);
                float hp = r.ReadSingle(), max = r.ReadSingle();
                int attacker = r.ReadInt32();
                byte flags = r.ReadByte();
                var n = NetId.Get(id);
                if (n == null) continue;
                if (!placedNearHost && id == CaptainId(NetworkManager.ServerClientId)) PlaceNearHost(pos, rot);

                var cap = n.kind == NetKind.Captain ? n.GetComponent<Captain>() : null;
                bool mine = cap != null && cap.IsLocal;
                if (mine) HostViewOfMe = pos;
                if (n.kind == NetKind.Crate)
                {
                    var crate = n.GetComponent<LootCrate>();
                    if (crate) crate.netTarget = pos;
                    continue;
                }
                if (!mine)
                {
                    var pup = n.GetComponent<NetPuppet>();
                    if (pup) pup.Push(t, pos, rot);
                    var ship = n.GetComponent<ShipController>();
                    if (ship)
                    {
                        ship.sailLevel = (flags >> 1) & 3;
                        if (!n.Health || !n.Health.IsDead) ship.controlsEnabled = (flags & 8) != 0;
                    }
                }
                if (n.Health) n.Health.NetSet(hp, max, NetId.HealthOf(attacker), (flags & 1) != 0);
            }
        }

        bool placedNearHost;
        /// <summary>Client: where the host last saw our ship (for checking sync).</summary>
        public Vector3 HostViewOfMe { get; private set; }

        /// <summary>Client, in the haven: line up beside wherever the host's ship actually is.</summary>
        void PlaceNearHost(Vector3 hostPos, Quaternion hostRot)
        {
            var local = Captain.Local;
            var run = RunDirector.Instance;
            if (local == null || run == null || MySlot() == 0) return;
            placedNearHost = true;
            if (run.Phase != RunPhase.Haven) return;
            Vector3 p = hostPos + hostRot * Vector3.right * 45f * MySlot();
            p.y = local.transform.position.y;
            var rb = local.GetComponent<Rigidbody>();
            if (rb) { rb.position = p; rb.rotation = hostRot; rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero; }
            local.transform.SetPositionAndRotation(p, hostRot);
        }

        void SendOwnState()
        {
            var c = Captain.Local;
            if (c == null || !connected) return;
            var ship = c.Ship;
            SendToHost(Pack(Msg.OwnState, w =>
            {
                w.Write(Time.timeAsDouble);
                NetIO.Write(w, c.transform.position);
                NetIO.Write(w, c.transform.rotation);
                w.Write((byte)ship.sailLevel);
                w.Write(ship.controlsEnabled);
                w.Write(ship.windFill);
                w.Write(ship.sailLuff);
                c.WriteView(w);
            }), false);
        }

        static void ReadOwnState(BinaryReader r, Captain c, double t)
        {
            Vector3 pos = NetIO.ReadV3(r);
            Quaternion rot = NetIO.ReadQ(r);
            int sail = r.ReadByte();
            bool controls = r.ReadBoolean();
            float wind = r.ReadSingle(), luff = r.ReadSingle();
            if (c == null) return;
            c.ReadView(r);
            var pup = c.GetComponent<NetPuppet>();
            if (pup) pup.Push(t, pos, rot);
            c.Ship.sailLevel = sail;
            if (!c.IsSunk) c.Ship.controlsEnabled = controls;
            c.Ship.windFill = wind;
            c.Ship.sailLuff = luff;
        }
    }
}
