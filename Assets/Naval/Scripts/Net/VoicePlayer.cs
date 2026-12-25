using System.Collections.Generic;
using UnityEngine;

namespace Naval
{
    /// <summary>
    /// Plays one crewmate's voice from their ship, in 3D: it fades out with distance (proximity chat).
    /// Packets go into a small jitter buffer; playback waits until ~120 ms is queued so a late packet
    /// doesn't stutter, and goes quiet if the stream runs dry.
    /// </summary>
    public class VoicePlayer : MonoBehaviour
    {
        const int Prime = 1920;          // 120 ms at 16 kHz
        const int MaxQueued = 16000;     // a second: drop the oldest beyond this

        readonly Queue<float> queue = new();
        readonly object gate = new();
        AudioSource source;
        bool primed;
        ushort lastSeq;
        bool anySeq;
        float lastPacket = -99f;

        /// <summary>True while this crewmate is talking (for the HUD).</summary>
        public bool Speaking => Time.unscaledTime - lastPacket < 0.35f;

        public static VoicePlayer On(Transform ship, float range)
        {
            var existing = ship.GetComponentInChildren<VoicePlayer>();
            if (existing) return existing;
            var go = new GameObject("Voice");
            go.transform.SetParent(ship, false);
            go.transform.localPosition = Vector3.up * 6f;   // about where the captain stands
            var p = go.AddComponent<VoicePlayer>();
            p.Setup(range);
            return p;
        }

        void Setup(float range)
        {
            source = gameObject.AddComponent<AudioSource>();
            source.clip = AudioClip.Create("Voice", PirateVoice.Rate, 1, PirateVoice.Rate, true, Read);
            source.loop = true;
            source.spatialBlend = 1f;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.minDistance = 25f;
            source.maxDistance = range;
            source.dopplerLevel = 0f;
            source.spread = 40f;
            source.volume = VoiceChat.Volume;
            source.Play();
        }

        public void Push(ushort seq, float[] samples, int count)
        {
            // Unreliable delivery can reorder: drop anything older than what has played.
            if (anySeq && (short)(seq - lastSeq) <= 0) return;
            anySeq = true;
            lastSeq = seq;
            lastPacket = Time.unscaledTime;
            lock (gate)
            {
                for (int i = 0; i < count; i++) queue.Enqueue(samples[i]);
                while (queue.Count > MaxQueued) queue.Dequeue();
            }
        }

        void Update()
        {
            if (source) source.volume = VoiceChat.Volume;
        }

        /// <summary>Called by the audio system for more samples.</summary>
        void Read(float[] data)
        {
            lock (gate)
            {
                if (!primed && queue.Count >= Prime) primed = true;
                for (int i = 0; i < data.Length; i++)
                {
                    if (primed && queue.Count > 0) data[i] = queue.Dequeue();
                    else { data[i] = 0f; primed = false; }
                }
            }
        }
    }
}
