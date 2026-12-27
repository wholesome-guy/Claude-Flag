using System.Collections.Generic;
using UnityEngine;

namespace Naval
{
    /// <summary>
    /// Plays one crewmate's voice from their ship, in 3D: it fades out with distance (proximity chat).
    /// Packets go into a small jitter buffer; playback waits until ~120 ms is queued so a late packet
    /// doesn't stutter, and fades quiet if the stream runs dry. Full volume within 200 m, then a fade to
    /// silence at the voice range; a soft limiter rounds off only the loudest peaks, and AudioMix ducks the
    /// guns, sea and music under the voice so it carries over cannon fire. A sunk or escaped player (spectating) hears everyone at full volume, unpositioned.
    /// </summary>
    public class VoicePlayer : MonoBehaviour
    {
        const int Prime = 1920;          // 120 ms at 16 kHz
        const int MaxQueued = 8000;      // half a second: drop the oldest beyond this, so lag can't build up
        const float FadeStep = 1f / 80f; // 5 ms fades in and out, so a late packet doesn't click
        /// <summary>Below this the voice passes untouched; above it a soft limiter rounds the peaks off.</summary>
        const float Knee = 0.5f;

        readonly Queue<float> queue = new();
        readonly object gate = new();
        AudioSource source;
        bool primed;
        ushort lastSeq;
        bool anySeq;
        float lastPacket = -99f;
        Captain speaker;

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
            source.spatialBlend = 0.8f;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.minDistance = 200f;   // full volume across a whole fight, fading only beyond
            source.maxDistance = Mathf.Max(range, 240f);
            source.dopplerLevel = 0f;
            source.spread = 60f;
            source.priority = 0;   // never dropped for a cannon
            source.volume = 1f;
            gain = Gain;
            source.Play();
        }

        // The streaming clip is made for this player alone: free it with the player (one per crewmate per run).
        void OnDestroy() { if (source && source.clip) Destroy(source.clip); }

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

        // The sender already levels the voice (PirateVoice), so only a modest boost here. It used to be
        // 2.5x into tanh, which squashed every word into distortion; the mix now makes room instead
        // (AudioMix ducks the guns and sea under a voice).
        volatile float gain = 1.6f;
        static float Gain => 1.6f * VoiceChat.Volume;
        float fade, last;   // audio thread only

        void Update()
        {
            gain = Gain;
            if (!source) return;
            // Spectating (sunk or escaped) on either end turns proximity chat into plain crew chat:
            // the dead hear everyone, and everyone hears the dead, at full volume.
            var me = Captain.Local;
            speaker ??= GetComponentInParent<Captain>();
            bool flat = (me != null && (me.IsSunk || me.Escaped)) || (speaker != null && (speaker.IsSunk || speaker.Escaped));
            source.spatialBlend = flat ? 0f : 0.8f;
        }

        static float Limit(float x)
        {
            float a = System.Math.Abs(x);
            if (a <= Knee) return x;
            float y = Knee + (1f - Knee) * (float)System.Math.Tanh((a - Knee) / (1f - Knee));
            return x < 0f ? -y : y;
        }

        /// <summary>Called by the audio system for more samples.</summary>
        void Read(float[] data)
        {
            float g = gain;
            lock (gate)
            {
                if (!primed && queue.Count >= Prime) primed = true;
                for (int i = 0; i < data.Length; i++)
                {
                    if (primed && queue.Count > 0)
                    {
                        // Fade in after a gap, boost, then soft-limit only the loudest peaks.
                        fade = System.Math.Min(1f, fade + FadeStep);
                        last = queue.Dequeue() * g * fade;
                    }
                    else
                    {
                        // Ran dry: let the last sample die away instead of snapping to zero (a click).
                        primed = false;
                        fade = 0f;
                        last *= 0.94f;
                    }
                    data[i] = Limit(last);
                }
            }
        }
    }
}
