using System.Collections.Generic;
using UnityEngine;

namespace Naval
{
    /// <summary>
    /// The sound of the sea and the music.
    /// <para>Ambience: looping sea wash, wind and rain, built in code and mixed by the weather.</para>
    /// <para>Music: any clips put in <c>Resources/Audio/Music/Calm</c>, <c>Battle</c>, <c>Storm</c> or
    /// <c>Haven</c> are picked up automatically and cross-faded by what's happening (in the haven,
    /// sailing, fighting, a storm). With no clips there is simply no music.</para>
    /// Added by WeatherDirector; one per scene.
    /// </summary>
    public class AudioDirector : MonoBehaviour
    {
        public enum Mood { Haven, Calm, Battle, Storm }

        [Range(0f, 1f)] public float musicVolume = 0.8f;
        [Tooltip("Battle tracks play a little louder still.")] [Range(0f, 1f)] public float battleVolume = 0.95f;
        [Range(0f, 1f)] public float ambienceVolume = 0.7f;
        public float fadeTime = 3f;
        public float battleRange = 260f;

        public Mood Current { get; private set; } = Mood.Haven;

        readonly Dictionary<Mood, AudioClip[]> music = new();
        AudioSource musicA, musicB, sea, wind, rain;
        // Each source's level before AudioMix scales it (voice ducking, quieter ambience in a fight).
        // Kept apart from AudioSource.volume so the slow fades here and the fast duck don't fight.
        float seaLevel, windLevel, rainLevel, levelA, levelB;
        bool aActive = true;
        bool synthAmbience;
        float lastBattle = -100f;
        Mood playing = (Mood)(-1);
        int lastIndex = -1;

        const string MusicPath = "Audio/Music/";
        const int Rate = 44100;

        void Start()
        {
            var lib = AssetLibrary.I;
            foreach (Mood m in System.Enum.GetValues(typeof(Mood)))
            {
                // The library's tracks plus anything dropped in Resources/Audio/Music/<Mood>.
                var list = new List<AudioClip>(Resources.LoadAll<AudioClip>(MusicPath + m));
                if (lib) foreach (var c in lib.Music(m)) if (c && !list.Contains(c)) list.Add(c);
                music[m] = list.ToArray();
            }

            musicA = Source("Music A", null, true);
            musicB = Source("Music B", null, true);
            // Recorded loops when there are any; the synthesised ones are a soft, low rumble.
            synthAmbience = !(lib && lib.seaLoop);
            sea = Source("Sea", lib && lib.seaLoop ? lib.seaLoop : Made(Loop("sea", 7f, 260f, 0.18f, 0.12f, 11)), true);
            wind = Source("Wind", lib && lib.windLoop ? lib.windLoop : Made(Loop("wind", 6f, 520f, 0.35f, 0.4f, 12)), true);
            rain = Source("Rain", lib && lib.rainLoop ? lib.rainLoop : Made(Loop("rain", 4f, 2600f, 0f, 0f, 13)), true);
            // Start each loop somewhere different, so the sea doesn't sound the same every voyage.
            foreach (var s in new[] { sea, wind, rain }) if (s.clip) s.time = Random.value * s.clip.length * 0.9f;
            sea.Play(); wind.Play(); rain.Play();
        }

        AudioSource Source(string name, AudioClip clip, bool loop)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var s = go.AddComponent<AudioSource>();
            s.clip = clip;
            s.loop = loop;
            s.spatialBlend = 0f;
            s.volume = 0f;
            s.playOnAwake = false;
            return s;
        }

        void Update()
        {
            // Ambience follows the weather.
            float w = WeatherDirector.Wind;
            var wd = WeatherDirector.Instance;
            float rainAmt = wd && (wd.Current == Weather.Rain || wd.Current >= Weather.Storm) ? (wd.Current == Weather.Rain ? 0.55f : 1f) : 0f;
            // Ambience fades in gently at the start instead of starting at full blast.
            float k = Time.deltaTime * 0.12f;
            float bed = synthAmbience ? 0.4f : 1f;
            seaLevel = Mathf.MoveTowards(seaLevel, ambienceVolume * bed * (0.3f + w * 0.2f), k);
            windLevel = Mathf.MoveTowards(windLevel, ambienceVolume * bed * (0.05f + w * 0.35f), k);
            wind.pitch = 0.95f + Mathf.PerlinNoise(Time.time * 0.1f, 0f) * 0.15f + w * 0.05f;
            rainLevel = Mathf.MoveTowards(rainLevel, ambienceVolume * bed * rainAmt * 0.5f, k);
            // In a fight the sea bed (its gulls) and the wind drop back; all duck under a crewmate's voice.
            sea.volume = seaLevel * AudioMix.SeaGain;
            wind.volume = windLevel * AudioMix.WindGain;
            rain.volume = rainLevel * AudioMix.RainGain;

            // Music follows the action.
            Current = PickMood();
            var set = music[Current];
            if (set.Length == 0) set = music[Mood.Calm];
            var active = aActive ? musicA : musicB;
            var other = aActive ? musicB : musicA;
            bool ended = active.clip && !active.isPlaying;
            if (set.Length > 0 && (Current != playing || ended))
            {
                // New mood (or the track ended): cross-fade to another track.
                int i = Random.Range(0, set.Length);
                if (set.Length > 1 && i == lastIndex && Current == playing) i = (i + 1) % set.Length;
                lastIndex = i;
                playing = Current;
                aActive = !aActive;
                (active, other) = (other, active);
                active.clip = set[i];
                active.loop = false;
                if (aActive) levelA = 0f; else levelB = 0f;
                active.volume = 0f;
                active.Play();
            }
            float step = Time.deltaTime / Mathf.Max(0.1f, fadeTime) * musicVolume;
            float scale = GameSettings.MusicVolume;
            float want = (Current == Mood.Battle ? battleVolume : musicVolume) * scale;
            ref float activeLevel = ref aActive ? ref levelA : ref levelB;
            ref float otherLevel = ref aActive ? ref levelB : ref levelA;
            activeLevel = Mathf.MoveTowards(activeLevel, set.Length > 0 ? want : 0f, step);
            otherLevel = Mathf.MoveTowards(otherLevel, 0f, step);
            float duck = AudioMix.MusicGain;
            active.volume = activeLevel * duck;
            other.volume = otherLevel * duck;
            if (otherLevel <= 0f && other.isPlaying) other.Stop();
        }

        /// <summary>A fight is on near our ship (or just ended): the battle music is playing.</summary>
        public static bool InBattle { get; private set; }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetBattle() => InBattle = false;

        Mood PickMood()
        {
            var run = RunDirector.Instance;
            if (run == null || run.Phase == RunPhase.Haven) { InBattle = false; return Mood.Haven; }
            var me = Captain.Local;
            if (me)
            {
                Vector3 p = me.transform.position;
                foreach (var h in Health.All)
                {
                    if (h == null || h.IsDead || h.team == 0) continue;
                    if ((h.transform.position - p).sqrMagnitude < battleRange * battleRange) { lastBattle = Time.time; break; }
                }
            }
            InBattle = Time.time - lastBattle < 8f;
            if (InBattle) return Mood.Battle;   // linger a little after the fight
            var wd = WeatherDirector.Instance;
            if (wd && wd.Current >= Weather.Storm) return Mood.Storm;
            return Mood.Calm;
        }

        /// <summary>A seamless noise loop: low-passed noise with a slow swell, cross-faded at the seam.</summary>
        // Clips synthesised for this run (not the library's), freed with it.
        readonly List<AudioClip> made = new List<AudioClip>();
        AudioClip Made(AudioClip c) { made.Add(c); return c; }
        void OnDestroy() { foreach (var c in made) if (c) Destroy(c); }

        static AudioClip Loop(string name, float seconds, float cutoff, float swellDepth, float gustDepth, int seed)
        {
            int n = Mathf.CeilToInt(seconds * Rate), fade = Rate / 2;
            var raw = new float[n + fade];
            var rng = new System.Random(seed);
            float a = 1f - Mathf.Exp(-2f * Mathf.PI * cutoff / Rate);
            float y1 = 0f, y2 = 0f;
            for (int i = 0; i < raw.Length; i++)
            {
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                y1 += a * (white - y1);
                y2 += a * (y1 - y2);
                float t = i / (float)Rate;
                // Waves breaking every few seconds, gusts on top.
                float swell = 1f - swellDepth + swellDepth * Mathf.Pow(0.5f + 0.5f * Mathf.Sin(t * 2f * Mathf.PI / (seconds / 2f)), 2f);
                float gust = 1f - gustDepth + gustDepth * (0.5f + 0.5f * Mathf.Sin(t * 2f * Mathf.PI / seconds + 1.3f));
                raw[i] = y2 * swell * gust;
            }
            var data = new float[n];
            float peak = 1e-4f;
            for (int i = 0; i < n; i++)
            {
                float s = raw[i];
                if (i < fade) { float f = i / (float)fade; s = raw[i] * f + raw[n + i] * (1f - f); }
                data[i] = s;
                peak = Mathf.Max(peak, Mathf.Abs(s));
            }
            for (int i = 0; i < n; i++) data[i] *= 0.7f / peak;
            var clip = AudioClip.Create(name, n, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
