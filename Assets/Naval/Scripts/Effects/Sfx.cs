using System.Collections.Generic;
using UnityEngine;

namespace Naval
{
    /// <summary>Sound effects. Uses clips from Resources/Audio/Sfx/&lt;Kind&gt; when there are any, and otherwise
    /// synthesises them (filtered noise), so the game needs no audio files.</summary>
    public static class Sfx
    {
        // Append new kinds at the end: the asset library stores them by number.
        public enum Kind { Cannon, Swivel, Splash, Explosion, Wood, Mortar, Thunder, SoftSplash, Gust,
            LevelUp, CardPick, CardFly, Loot, Sparkle, Sink, WaveRoar, SailFill, Creak,
            /// <summary>A bright rising arpeggio for a level up (always synthesised). New kinds go last:
            /// the asset library stores kinds by number.</summary>
            Fanfare,
            /// <summary>Something huge hitting the sea (a ship dropped from the sky), and the deep boom under it.</summary>
            HeavySplash, DeepImpact,
            FlyLaunch, DiveSubmerge, CreatureRoar, CreatureSurface, GhostMoan, TurtleGroan,
            /// <summary>Summon cues: a blown horn (Leviathan), a whale's moan, an eldritch horn (kraken), ghostly whispers.</summary>
            WarHorn, WhaleMoan, EldritchHorn, GhostWhispers,
            /// <summary>Other ammunition loaded from the wheel (Resources/Audio/Sfx/AmmoSwitch).</summary>
            AmmoSwitch }

        /// <summary>Looping sounds that things hold on to (fire on a burning ship, water along the hull).</summary>
        public enum Loop { Fire, Wash }

        public static AudioClip LoopClip(Loop loop)
        {
            var lib = AssetLibrary.I;
            if (lib == null) return null;
            return loop == Loop.Fire ? lib.fireLoop : lib.washLoop;
        }

        /// <summary>Kinds heard the same wherever the camera is (interface and big events).</summary>
        static bool Flat(Kind k) => k is Kind.WarHorn or Kind.WhaleMoan or Kind.EldritchHorn or Kind.GhostWhispers or Kind.DeepImpact or Kind.Thunder or Kind.Gust or Kind.LevelUp or Kind.Fanfare or Kind.CardPick or Kind.CardFly or Kind.WaveRoar or Kind.SailFill or Kind.AmmoSwitch;

        static readonly Dictionary<Kind, AudioClip[]> clips = new();
        const int Rate = 44100;

        // Play mode starts without a domain reload in this project, so this cache outlives the clips,
        // which Unity destroys when play mode ends. Start each session with an empty cache.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetCache() { clips.Clear(); ladders.Clear(); }

        /// <param name="pitch">Fixed pitch; 0 keeps the usual small random spread.</param>
        public static void Play(Kind kind, Vector3 pos, float volume = 1f, float pitch = 0f)
        {
            if (!Application.isPlaying) return;
            // Imported recordings (Resources/AssetLibrary) first, then Resources/Audio/Sfx, then synthesised.
            var lib = AssetLibrary.I ? AssetLibrary.I.Find(kind) : null;
            var set = lib != null ? lib.clips : Get(kind);
            var clip = set[Random.Range(0, set.Length)];
            for (int i = 0; clip == null && i < set.Length; i++) clip = set[i];
            if (clip == null) return;
            var src = Voice(kind);
            if (src == null) return;
            src.transform.position = pos;
            src.clip = clip;
            float level = Mathf.Clamp01(volume * (lib != null ? lib.volume : SynthVolume(kind)));
            poolLevel[src] = level;
            src.volume = level * (Heavy(kind) ? heavyGain : sfxGain);
            src.pitch = pitch > 0f ? pitch
                : lib != null ? Random.Range(lib.pitch.x, lib.pitch.y)
                : kind == Kind.Thunder ? Random.Range(0.7f, 1f) : Random.Range(0.9f, 1.1f);
            bool flat = Flat(kind);
            src.spatialBlend = flat ? 0f : 1f;
            src.rolloffMode = AudioRolloffMode.Linear;
            src.minDistance = kind == Kind.SoftSplash ? 6f : 15f;
            src.maxDistance = kind == Kind.SoftSplash ? 140f : kind == Kind.Splash || kind == Kind.Wood ? 220f : 600f;
            src.dopplerLevel = 0f;
            src.Play();
        }

        // ---------- pitch ladders ----------
        // Pickups in quick succession climb a major scale, one note each, and drop back after a short gap:
        // the classic trick that makes picking things up feel good. Each ladder is keyed by a name.

        static readonly float[] Scale = { 0, 2, 4, 5, 7, 9, 11, 12, 14, 16, 17, 19, 21, 23, 24 };
        static readonly Dictionary<string, (int step, float at)> ladders = new();

        /// <summary>The next pitch on the ladder <paramref name="key"/>: one note higher than the last call if it came
        /// within <paramref name="gap"/> seconds (real time), otherwise back to the bottom. <paramref name="baseP"/> is the bottom note.</summary>
        public static float Ladder(string key, float baseP = 0.9f, float gap = 1.1f)
        {
            float now = Time.unscaledTime;
            int step = 0;
            if (ladders.TryGetValue(key, out var l) && now - l.at <= gap) step = Mathf.Min(l.step + 1, Scale.Length - 1);
            ladders[key] = (step, now);
            return baseP * Mathf.Pow(2f, Scale[step] / 12f);
        }

        /// <summary>How far up the ladder <paramref name="key"/> is (0 at the bottom), for visuals that grow with it.</summary>
        public static int LadderStep(string key, float gap = 1.1f)
            => ladders.TryGetValue(key, out var l) && Time.unscaledTime - l.at <= gap ? l.step : 0;

        // ---------- voice pool ----------
        // One-shot sounds reuse a fixed set of AudioSources instead of making a GameObject each time.

        const int PoolSize = 48;
        const int MaxPerKind = 6;          // a broadside of nine guns sounds the same with six, and clearer
        static readonly List<AudioSource> pool = new();
        static readonly Dictionary<AudioSource, Kind> poolKind = new();
        /// <summary>Each pooled sound's own volume, before the mix (voice ducking) scales it.</summary>
        static readonly Dictionary<AudioSource, float> poolLevel = new();
        static GameObject poolRoot;
        static float sfxGain = 1f, heavyGain = 1f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetPool() { pool.Clear(); poolKind.Clear(); poolLevel.Clear(); poolRoot = null; sfxGain = heavyGain = 1f; }

        /// <summary>Guns and blasts: ducked hardest under voice chat so a broadside can't bury a callout.</summary>
        static bool Heavy(Kind k) => k is Kind.Cannon or Kind.Mortar or Kind.Explosion or Kind.Swivel or Kind.Thunder or Kind.DeepImpact or Kind.HeavySplash;

        /// <summary>
        /// Called every frame by <see cref="AudioMix"/>: scales the sounds already playing (and the next
        /// ones) by the voice-chat duck. Does nothing while the gains are steady.
        /// </summary>
        public static void ApplyMix(float sfx, float heavy)
        {
            if (Mathf.Approximately(sfx, sfxGain) && Mathf.Approximately(heavy, heavyGain)) return;
            sfxGain = sfx; heavyGain = heavy;
            foreach (var s in pool)
            {
                if (s == null || !s.isPlaying) continue;
                if (!poolLevel.TryGetValue(s, out float level) || !poolKind.TryGetValue(s, out var k)) continue;
                s.volume = level * (Heavy(k) ? heavy : sfx);
            }
        }

        static AudioSource Voice(Kind kind)
        {
            if (poolRoot == null)
            {
                pool.Clear(); poolKind.Clear(); poolLevel.Clear();
                poolRoot = new GameObject("Sfx Pool");
                Object.DontDestroyOnLoad(poolRoot);
            }
            AudioSource free = null, oldest = null;
            int same = 0;
            float oldestLeft = float.MaxValue;
            foreach (var s in pool)
            {
                if (s == null) continue;
                if (!s.isPlaying) { free ??= s; continue; }
                if (poolKind.TryGetValue(s, out var k) && k == kind)
                {
                    same++;
                    float left = s.clip ? (s.clip.length - s.time) / Mathf.Max(0.01f, s.pitch) : 0f;
                    if (left < oldestLeft) { oldestLeft = left; oldest = s; }
                }
            }
            if (same >= MaxPerKind) { oldest.Stop(); free = oldest; }   // replace the one nearly done
            if (free == null && pool.Count < PoolSize)
            {
                var go = new GameObject("Sfx");
                go.transform.SetParent(poolRoot.transform, false);
                free = go.AddComponent<AudioSource>();
                free.playOnAwake = false;
                pool.Add(free);
            }
            if (free == null) return null;   // everything busy: skip it rather than cut a big sound short
            poolKind[free] = kind;
            return free;
        }

        /// <summary>The synthesised fallbacks are harsh, so the gentle kinds play quieter.</summary>
        static float SynthVolume(Kind kind) => kind switch
        {
            Kind.SoftSplash => 0.25f, Kind.Gust => 0.3f, Kind.Splash => 0.6f, Kind.SailFill => 0.35f,
            Kind.CardPick or Kind.CardFly or Kind.Sparkle or Kind.LevelUp => 0.4f, Kind.Fanfare => 0.55f, _ => 1f
        };

        static AudioClip[] Get(Kind kind)
        {
            if (clips.TryGetValue(kind, out var c) && c.Length > 0 && c[0] != null) return c;
            // Real recordings win: any clips in Resources/Audio/Sfx/<Kind> (e.g. Audio/Sfx/Cannon).
            var imported = Resources.LoadAll<AudioClip>("Audio/Sfx/" + kind);
            if (imported.Length > 0) { clips[kind] = imported; return imported; }
            if (kind == Kind.Fanfare) { clips[kind] = c = new[] { Arpeggio() }; return c; }
            c = new AudioClip[3];
            for (int i = 0; i < c.Length; i++)
            {
                int seed = (int)kind * 100 + i;
                c[i] = kind switch
                {
                    Kind.Cannon => Make("cannon", 2.2f, 3.2f, 260f, 900f, 42f, 0.9f, seed),
                    Kind.Mortar => Make("mortar", 2.6f, 2.6f, 180f, 600f, 35f, 1.0f, seed),
                    Kind.Swivel => Make("swivel", 0.7f, 9f, 1400f, 3000f, 90f, 0.4f, seed),
                    Kind.Splash => Make("splash", 1.0f, 4.5f, 1400f, 3000f, 0f, 0f, seed),
                    // Low, soft and short: no hiss.
                    Kind.SoftSplash => Make("softsplash", 0.6f, 6f, 500f, 1200f, 0f, 0f, seed),
                    Kind.Gust => Make("gust", 1.2f, 2f, 500f, 900f, 0f, 0f, seed),
                    Kind.Explosion => Make("explosion", 2.6f, 2.2f, 350f, 1200f, 38f, 0.8f, seed),
                    Kind.Thunder => Make("thunder", 5f, 0.8f, 110f, 700f, 24f, 0.5f, seed),
                    Kind.WaveRoar => Make("roar", 5f, 0.6f, 300f, 900f, 0f, 0f, seed),
                    Kind.Sink => Make("sink", 3f, 1.2f, 200f, 700f, 30f, 0.6f, seed),
                    Kind.SailFill => Make("sail", 0.5f, 8f, 700f, 1600f, 0f, 0f, seed),
                    Kind.CardFly => Make("whoosh", 0.8f, 4f, 2500f, 600f, 0f, 0f, seed),
                    Kind.HeavySplash => Make("heavysplash", 2.4f, 1.4f, 700f, 1600f, 28f, 0.7f, seed),
                    Kind.DeepImpact => Make("boom", 2.2f, 1.6f, 120f, 400f, 30f, 1f, seed),
                    Kind.FlyLaunch => Make("whoosh", 1.6f, 1.5f, 900f, 300f, 0f, 0f, seed),
                    Kind.DiveSubmerge => Make("sink", 2f, 1.2f, 300f, 700f, 20f, 0.4f, seed),
                    Kind.CreatureRoar or Kind.CreatureSurface or Kind.TurtleGroan => Make("roar", 3f, 0.9f, 140f, 500f, 45f, 0.8f, seed),
                    Kind.GhostMoan => Make("roar", 3f, 0.7f, 600f, 900f, 220f, 0.5f, seed),
                    Kind.LevelUp or Kind.CardPick or Kind.Sparkle => Make("chime", 0.6f, 6f, 5000f, 7000f, 880f, 0.6f, seed),
                    Kind.Loot or Kind.Creak => Make("wood", 0.45f, 14f, 1800f, 4000f, 160f, 0.25f, seed),
                    _ => Make("wood", 0.45f, 14f, 1800f, 4000f, 160f, 0.25f, seed),
                };
            }
            clips[kind] = c;
            return c;
        }

        /// <summary>
        /// Level-up jingle: four bell notes rising (C5 E5 G5 C6), each a sine with a quiet octave and
        /// fifth for shimmer, a fast attack and a ringing decay; the last note holds.
        /// </summary>
        static AudioClip Arpeggio()
        {
            float[] notes = { 523.25f, 659.25f, 783.99f, 1046.5f };
            const float step = 0.085f, dur = 1.4f;
            int n = Mathf.CeilToInt(dur * Rate);
            var data = new float[n];
            for (int k = 0; k < notes.Length; k++)
            {
                int start = Mathf.RoundToInt(k * step * Rate);
                float decay = k == notes.Length - 1 ? 2.2f : 7f;
                float f = notes[k];
                for (int i = start; i < n; i++)
                {
                    float t = (i - start) / (float)Rate;
                    float env = Mathf.Clamp01(t * 300f) * Mathf.Exp(-t * decay);
                    float w = 2f * Mathf.PI * f * t;
                    data[i] += env * (Mathf.Sin(w) + 0.35f * Mathf.Sin(2f * w) + 0.15f * Mathf.Sin(1.5f * w) * Mathf.Exp(-t * 6f));
                }
            }
            float peak = 1e-4f;
            foreach (var v in data) peak = Mathf.Max(peak, Mathf.Abs(v));
            for (int i = 0; i < n; i++) data[i] *= 0.85f / peak;
            var clip = AudioClip.Create("fanfare", n, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        /// <summary>Noise through a two-pole low-pass with a cutoff that falls over time, plus an optional thump.</summary>
        static AudioClip Make(string name, float duration, float decay, float cutoffEnd, float cutoffStart, float thumpHz, float thumpGain, int seed)
        {
            int n = Mathf.CeilToInt(duration * Rate);
            var data = new float[n];
            var rng = new System.Random(seed);
            float y1 = 0f, y2 = 0f, peak = 1e-4f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float cutoff = Mathf.Lerp(cutoffStart, cutoffEnd, Mathf.Clamp01(t * 4f));
                float a = 1f - Mathf.Exp(-2f * Mathf.PI * cutoff / Rate);
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                y1 += a * (white - y1);
                y2 += a * (y1 - y2);
                float env = Mathf.Exp(-t * decay) * Mathf.Clamp01(t * 400f);
                float thump = thumpGain * Mathf.Sin(2f * Mathf.PI * thumpHz * t * (1f - t * 0.15f)) * Mathf.Exp(-t * 7f);
                float s = y2 * env * 6f + thump * Mathf.Clamp01(t * 400f);
                data[i] = s;
                peak = Mathf.Max(peak, Mathf.Abs(s));
            }
            float norm = 0.9f / peak;
            for (int i = 0; i < n; i++) data[i] *= norm;
            var clip = AudioClip.Create(name, n, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
