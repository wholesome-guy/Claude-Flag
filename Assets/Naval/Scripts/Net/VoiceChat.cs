using System;
using System.Collections.Generic;
using System.IO;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Naval
{
    /// <summary>
    /// Proximity voice chat for the crew, with a pirate voice.
    /// <para>Push to talk (hold <b>V</b>) or open mic (Settings): open mic sends whenever you speak
    /// above a noise gate. Press <b>B</b> to change your voice (Captain, Old Salt, Parrot, Plain).
    /// A sunk or escaped captain is heard by the whole crew wherever they are, and hears everyone.</para>
    /// <para>The voice is changed on the speaker's machine, squeezed to 4-bit ADPCM at 16 kHz
    /// (about 8 KB/s), and sent to the host on its own message channel. The host plays it and
    /// passes it on to crewmates within range. Everyone hears it from the speaker's ship, fading
    /// with distance. Offline, holding V plays your pirate voice back to you to try it out.</para>
    /// </summary>
    public class VoiceChat : MonoBehaviour
    {
        public static VoiceChat Instance { get; private set; }

        const string Channel = "naval.voice";
        const byte Version = 1;
        const int Rate = PirateVoice.Rate;
        const int PacketSamples = 960;           // 60 ms
        const float Tail = 0.2f;                 // keep sending briefly after V is released
        const float MicIdleClose = 4f;

        /// <summary>Beyond this distance (m) you can't hear a crewmate at all.</summary>
        public float range = DefaultRange;
        /// <summary>Playtests found 280 m too short: crewmates drift apart in a fight.</summary>
        public const float DefaultRange = 600f;
        /// <summary>The voice slider goes up to 200%: louder than the raw mic.</summary>
        public const float MaxVolume = 2f;

        public static PirateVoice.Preset Preset
        {
            get => (PirateVoice.Preset)Mathf.Clamp(PlayerPrefs.GetInt("PirateRun.Voice", 0), 0, 3);
            set { PlayerPrefs.SetInt("PirateRun.Voice", (int)value); if (Instance) Instance.fx.Set(value); }
        }

        /// <summary>Open mic instead of push to talk (Settings). Offline it stays push to talk, so
        /// practice doesn't echo your own voice back at you all the time.</summary>
        public static bool OpenMic
        {
            get => PlayerPrefs.GetInt("PirateRun.VoiceOpenMic", 0) != 0;
            set { PlayerPrefs.SetInt("PirateRun.VoiceOpenMic", value ? 1 : 0); PlayerPrefs.Save(); }
        }

        /// <summary>Open mic sends only above this loudness (RMS), and for a moment after.</summary>
        const float OpenGate = 0.018f, GateHold = 0.5f;

        /// <summary>
        /// How well you hear this crewmate, as signal bars: 3 = well inside range (over half the range
        /// left), 2 = 20-50% left, 1 = the last 20%, 0 = out of range. Spectators hear everyone (3).
        /// </summary>
        public static int Signal(Captain c)
        {
            var me = Captain.Local;
            if (c == null || me == null || c == me) return 3;
            if (me.IsSunk || me.Escaped || c.IsSunk || c.Escaped) return 3;
            float range = Instance ? Instance.range : DefaultRange;
            float left = 1f - Vector3.Distance(c.transform.position, me.transform.position) / range;
            return left > 0.5f ? 3 : left > 0.2f ? 2 : left > 0f ? 1 : 0;
        }

        public static float Volume
        {
            get => PlayerPrefs.GetFloat("PirateRun.VoiceVolume", 1f);
            set => PlayerPrefs.SetFloat("PirateRun.VoiceVolume", Mathf.Clamp(value, 0f, MaxVolume));
        }

        /// <summary>True while the local player is sending their voice.</summary>
        public bool Talking { get; private set; }
        public bool MicMissing { get; private set; }
        public static string LastNote = "";
        public static float LastNoteAt = -99f;

        PirateVoice fx;
        AudioClip mic;
        string device;
        int micPos;
        float holdUntil, lastUse, gateUntil, lastMicTry = -99f;
        readonly List<float> outgoing = new();
        float[] resampleTail = Array.Empty<float>();
        float resamplePhase;
        // Anti-alias low-pass ahead of the resampler (4th-order Butterworth as two biquads).
        Biquad aa1, aa2;
        int aaRate;
        VoiceCodec.State encoder;
        ushort seq;
        NetworkManager hookedOn;
        CustomMessagingManager hookedMessages;
        readonly Dictionary<ulong, VoicePlayer> players = new();
        VoicePlayer loopback;
        float[] decodeBuf = new float[PacketSamples * 2];

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Instance = null; LastNote = ""; LastNoteAt = -99f; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Create()
        {
            if (Instance) return;
            var go = new GameObject("Voice Chat");
            DontDestroyOnLoad(go);
            go.AddComponent<VoiceChat>();
        }

        void Awake()
        {
            range = Mathf.Max(range, DefaultRange);   // older scenes saved the short 280 m
            Instance = this;
            fx = new PirateVoice(Preset);
        }

        void OnDestroy()
        {
            StopMic();
            if (Instance == this) Instance = null;
        }

        /// <summary>Is this captain's player talking right now? (For the name tags.)</summary>
        public static bool IsSpeaking(Captain c)
        {
            if (!Instance || c == null) return false;
            if (c.IsLocal) return Instance.Talking;
            return Instance.players.TryGetValue(c.OwnerClientId, out var p) && p && p.Speaking;
        }

        /// <summary>
        /// Is a crewmate's voice coming in right now? <see cref="AudioMix"/> ducks the rest of the sound under
        /// it. Online only: the offline try-out (your own voice played back) doesn't duck anything.
        /// </summary>
        public static bool AnyCrewSpeaking
        {
            get
            {
                if (!Instance || !Net.Online) return false;
                foreach (var p in Instance.players.Values) if (p && p.Speaking) return true;
                return false;
            }
        }

        static void Note(string text) { LastNote = text; LastNoteAt = Time.unscaledTime; }

        void Update()
        {
            Hook();
            var kb = Keyboard.current;
            // Not while typing a name or address in a text field.
            bool typing = RunHUD.Typing;
            if (kb != null && !typing)
            {
                if (kb.bKey.wasPressedThisFrame)
                {
                    var next = (PirateVoice.Preset)(((int)Preset + 1) % 4);
                    Preset = next;
                    Note("Voice: " + PirateVoice.Names[(int)next]);
                }
                if (kb.vKey.isPressed) holdUntil = Time.unscaledTime + Tail;
            }

            bool open = OpenMic && Net.Online;
            bool held = Time.unscaledTime < holdUntil;
            bool want = open || held;
            if (want && mic == null && Time.unscaledTime - lastMicTry > 2f) { lastMicTry = Time.unscaledTime; StartMic(); }
            bool sending = false;
            if (mic != null)
            {
                // Open mic: the gate decides (V still forces it open). Push to talk: V decides.
                Capture(open, held);
                sending = held || (open && Time.unscaledTime < gateUntil);
                if (want) lastUse = Time.unscaledTime;
            }
            Talking = sending;
            if (mic != null && !want && Time.unscaledTime - lastUse > MicIdleClose) StopMic();
        }

        // ---------- microphone ----------

        void StartMic()
        {
#if UNITY_WEBGL || UNITY_ANDROID
            // Unity has no microphone in web builds, and the web and phone builds are solo only: with no Microphone
            // call left in it, the phone app never asks for the recording permission.
            MicMissing = true;
            holdUntil = 0f;
            return;
#else
            if (Microphone.devices.Length == 0)
            {
                if (!MicMissing) Note("No microphone found");
                MicMissing = true;
                holdUntil = 0f;
                return;
            }
            MicMissing = false;
            device = Microphone.devices[0];
            Microphone.GetDeviceCaps(device, out int min, out int max);
            int freq = min == 0 && max == 0 ? Rate : Mathf.Clamp(Rate, min, max);
            mic = Microphone.Start(device, true, 1, freq);
            micPos = 0;
            outgoing.Clear();
            resampleTail = Array.Empty<float>();
            resamplePhase = 0f;
            aaRate = 0;
            encoder = default;
            lastUse = Time.unscaledTime;
#endif
        }

        void StopMic()
        {
#if !UNITY_WEBGL && !UNITY_ANDROID
            if (mic != null && device != null && Microphone.IsRecording(device)) Microphone.End(device);
#endif
            if (mic) Destroy(mic);
            mic = null;
        }

        void Capture(bool open, bool held)
        {
#if UNITY_ANDROID
            int pos = -1;
#else
            int pos = Microphone.GetPosition(device);
#endif
            if (pos < 0 || pos == micPos) return;
            int len = mic.samples;
            int count = (pos - micPos + len) % len;
            var raw = new float[count];
            if (micPos + count <= len) mic.GetData(raw, micPos);
            else
            {
                var a = new float[len - micPos];
                var b = new float[count - a.Length];
                mic.GetData(a, micPos);
                if (b.Length > 0) mic.GetData(b, 0);
                Array.Copy(a, raw, a.Length);
                Array.Copy(b, 0, raw, a.Length, b.Length);
            }
            micPos = pos;
            if (open)
            {
                double sum = 0;
                for (int i = 0; i < raw.Length; i++) sum += raw[i] * raw[i];
                if (raw.Length > 0 && Math.Sqrt(sum / raw.Length) > OpenGate) gateUntil = Time.unscaledTime + GateHold;
            }
            bool send = held || (open && Time.unscaledTime < gateUntil);
            if (!send) { outgoing.Clear(); return; }

            var at16 = Resample(raw, mic.frequency);
            fx.Process(at16, 0, at16.Length);
            outgoing.AddRange(at16);
            while (outgoing.Count >= PacketSamples)
            {
                var frame = outgoing.GetRange(0, PacketSamples).ToArray();
                outgoing.RemoveRange(0, PacketSamples);
                SendFrame(frame);
            }
        }

        /// <summary>
        /// Resampling from the mic's rate to 16 kHz (most mics give 44.1 or 48 kHz). Going down, everything
        /// above 8 kHz is filtered out first: plain linear interpolation folded the mic's highs back down
        /// as a metallic fizz over the voice (aliasing), which the 4-bit codec then made worse.
        /// </summary>
        float[] Resample(float[] input, int fromRate)
        {
            if (fromRate == Rate) return input;
            if (fromRate > Rate)
            {
                if (aaRate != fromRate)
                {
                    // Cut at 7 kHz: just under the 8 kHz limit, and above anything speech needs.
                    aa1 = Biquad.LowPass(fromRate, 7000f, 0.5412f);
                    aa2 = Biquad.LowPass(fromRate, 7000f, 1.3066f);
                    aaRate = fromRate;
                }
                for (int i = 0; i < input.Length; i++) input[i] = aa2.Run(aa1.Run(input[i]));
            }
            float step = fromRate / (float)Rate;
            var src = new float[resampleTail.Length + input.Length];
            Array.Copy(resampleTail, src, resampleTail.Length);
            Array.Copy(input, 0, src, resampleTail.Length, input.Length);
            var outList = new List<float>(Mathf.CeilToInt(src.Length / step) + 2);
            float p = resamplePhase;
            while (p + 1f < src.Length)
            {
                int i = (int)p;
                float f = p - i;
                outList.Add(src[i] * (1f - f) + src[i + 1] * f);
                p += step;
            }
            int keep = Mathf.Max(0, (int)p);
            resampleTail = new float[src.Length - keep];
            Array.Copy(src, keep, resampleTail, 0, resampleTail.Length);
            resamplePhase = p - keep;
            return outList.ToArray();
        }

        /// <summary>A biquad filter (RBJ cookbook), direct form I.</summary>
        struct Biquad
        {
            float b0, b1, b2, a1, a2, x1, x2, y1, y2;

            public static Biquad LowPass(float rate, float cutoff, float q)
            {
                double w = 2.0 * Math.PI * cutoff / rate, cos = Math.Cos(w), alpha = Math.Sin(w) / (2.0 * q);
                double a0 = 1.0 + alpha;
                return new Biquad
                {
                    b0 = (float)((1.0 - cos) / 2.0 / a0),
                    b1 = (float)((1.0 - cos) / a0),
                    b2 = (float)((1.0 - cos) / 2.0 / a0),
                    a1 = (float)(-2.0 * cos / a0),
                    a2 = (float)((1.0 - alpha) / a0),
                };
            }

            public float Run(float x)
            {
                float y = b0 * x + b1 * x1 + b2 * x2 - a1 * y1 - a2 * y2;
                x2 = x1; x1 = x; y2 = y1; y1 = y;
                return y;
            }
        }

        // ---------- network ----------

        void Hook()
        {
            var nm = NetworkManager.Singleton;
            if (!Net.Online || nm == null || !nm.IsListening || nm.CustomMessagingManager == null) { hookedOn = null; hookedMessages = null; return; }
            // A fresh connection gets a fresh messaging manager: register again whenever it changes.
            if (hookedOn == nm && hookedMessages == nm.CustomMessagingManager) return;
            nm.CustomMessagingManager.RegisterNamedMessageHandler(Channel, OnMessage);
            hookedOn = nm;
            hookedMessages = nm.CustomMessagingManager;
        }

        void SendFrame(float[] frame)
        {
            var start = encoder;
            var bytes = VoiceCodec.Encode(frame, 0, frame.Length, ref encoder);
            seq++;
            var nm = NetworkManager.Singleton;
            bool online = Net.Online && hookedOn != null && nm != null && nm.IsListening;
            ulong me = online ? nm.LocalClientId : 0;
            var packet = Pack(me, seq, start, frame.Length, bytes);

            if (!online)
            {
                // Practice: hear your own pirate voice from your ship.
                var cap = Captain.Local;
                if (cap == null) return;
                if (!loopback) loopback = VoicePlayer.On(cap.transform, range);
                Play(loopback, packet);
                return;
            }
            if (nm.IsServer) Relay(me, packet);
            else Send(nm, NetworkManager.ServerClientId, packet);
        }

        static byte[] Pack(ulong speaker, ushort seq, VoiceCodec.State state, int samples, byte[] body)
        {
            using var ms = new MemoryStream(body.Length + 20);
            using var w = new BinaryWriter(ms);
            w.Write(Version);
            w.Write(speaker);
            w.Write(seq);
            w.Write(state.predictor);
            w.Write(state.index);
            w.Write((ushort)samples);
            w.Write(body);
            w.Flush();
            return ms.ToArray();
        }

        static void Send(NetworkManager nm, ulong to, byte[] packet)
        {
            var writer = new FastBufferWriter(packet.Length + 8, Allocator.Temp);
            try
            {
                writer.WriteValueSafe(packet.Length);
                writer.WriteBytesSafe(packet);
                nm.CustomMessagingManager.SendNamedMessage(Channel, to, writer, NetworkDelivery.UnreliableSequenced);
            }
            finally { writer.Dispose(); }
        }

        void OnMessage(ulong sender, FastBufferReader reader)
        {
            try
            {
                reader.ReadValueSafe(out int len);
                if (len <= 0 || len > 4096) return;
                var buf = new byte[len];
                reader.ReadBytesSafe(ref buf, len);
                if (buf[0] != Version || len < 16) return;
                var nm = NetworkManager.Singleton;
                if (nm != null && nm.IsServer)
                {
                    if (!NetSession.InCrew(sender)) return;   // refused, or not let in yet
                    // Trust the connection, not the packet, for who is speaking.
                    BitConverter.GetBytes(sender).CopyTo(buf, 1);
                    Relay(sender, buf);
                }
                else Receive(buf);
            }
            catch (Exception e) { Debug.LogWarning("[Voice] " + e.Message); }
        }

        /// <summary>Host: play it here if in range, and pass it to every other client in range.</summary>
        void Relay(ulong speaker, byte[] packet)
        {
            var nm = NetworkManager.Singleton;
            var from = NetSession.CaptainFor(speaker);
            if (speaker != nm.LocalClientId && InRange(from, NetSession.CaptainFor(nm.LocalClientId))) Receive(packet);
            foreach (var id in nm.ConnectedClientsIds)
            {
                if (id == nm.LocalClientId || id == speaker || !NetSession.InCrew(id)) continue;
                if (InRange(from, NetSession.CaptainFor(id))) Send(nm, id, packet);
            }
        }

        bool InRange(Captain a, Captain b)
        {
            if (a == null || b == null) return true;   // not afloat yet (in the haven): everyone hears
            if (b.IsSunk || b.Escaped) return true;     // spectators hear the whole crew
            if (a.IsSunk || a.Escaped) return true;     // ...and the whole crew hears them
            return (a.transform.position - b.transform.position).sqrMagnitude < range * range;
        }

        void Receive(byte[] packet)
        {
            ulong speaker = BitConverter.ToUInt64(packet, 1);
            var cap = NetSession.CaptainFor(speaker);
            if (cap == null) return;
            if (!players.TryGetValue(speaker, out var p) || !p)
                players[speaker] = p = VoicePlayer.On(cap.transform, range);
            Play(p, packet);
        }

        void Play(VoicePlayer p, byte[] packet)
        {
            ushort s = BitConverter.ToUInt16(packet, 9);
            var state = new VoiceCodec.State { predictor = BitConverter.ToInt16(packet, 11), index = packet[13] };
            int n = BitConverter.ToUInt16(packet, 14);
            if (n <= 0 || n > decodeBuf.Length || 16 + (n + 1) / 2 > packet.Length) return;
            VoiceCodec.Decode(packet, 16, n, state, decodeBuf, 0);
            p.Push(s, decodeBuf, n);
        }
    }
}
