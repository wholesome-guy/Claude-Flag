using UnityEngine;

namespace Naval
{
    /// <summary>
    /// The sound of the trim gusts, for the local captain only. One continuous wind bed swells and
    /// rises in pitch as a gust builds (no more one-shot whoosh that cuts off); while the golden window
    /// is open the wind climbs a little higher and wind chimes ring over it, so you can trim by ear.
    /// Both loops are synthesised once and crossfaded at the seam so they loop without a click.
    /// </summary>
    public class GustAudio : MonoBehaviour
    {
        const int Rate = 44100;
        static AudioClip windClip, chimeClip;

        SailingSkill skill;
        AudioSource wind, chimes;
        float windVol, windPitch = 0.85f, chimeVol;

        public static GustAudio Attach(SailingSkill skill)
        {
            var go = new GameObject("Gust Audio");
            go.transform.SetParent(skill.transform, false);
            var g = go.AddComponent<GustAudio>();
            g.skill = skill;
            return g;
        }

        void Start()
        {
            if (windClip == null) windClip = MakeWind();
            if (chimeClip == null) chimeClip = MakeChimes();
            wind = MakeSource(windClip);
            chimes = MakeSource(chimeClip);
        }

        AudioSource MakeSource(AudioClip clip)
        {
            var s = gameObject.AddComponent<AudioSource>();
            s.clip = clip;
            s.loop = true;
            s.spatialBlend = 0f;
            s.volume = 0f;
            s.playOnAwake = false;
            s.Play();
            return s;
        }

        void Update()
        {
            if (skill == null || wind == null) return;
            bool up = skill.CanTrim;
            bool golden = up && skill.GustPeak;
            float gust = up ? skill.Gust : 0f;

            // Steady breeze while sailing, swelling with each gust; louder and higher when golden.
            float wantVol = up ? 0.06f + gust * 0.32f + (golden ? 0.08f : 0f) : 0f;
            float wantPitch = 0.85f + gust * 0.22f + (golden ? 0.22f : 0f);
            float dt = Time.unscaledDeltaTime;
            windVol = Mathf.MoveTowards(windVol, wantVol, dt * 0.9f);
            windPitch = Mathf.Lerp(windPitch, wantPitch, 1f - Mathf.Exp(-6f * dt));
            // In a fight the chimes drop back so they don't ring over the guns; they swell again after.
            float chimeWant = golden ? (AudioDirector.InBattle ? 0.18f : 0.55f) : 0f;
            chimeVol = Mathf.MoveTowards(chimeVol, chimeWant, dt * (chimeWant > chimeVol ? 3f : 1.2f));

            // Quieter in a fight, and under a crewmate's voice (AudioMix).
            wind.volume = windVol * AudioMix.GustWindGain;
            wind.pitch = windPitch;
            chimes.volume = chimeVol * AudioMix.AmbienceGain;
        }

        // ---------- synthesis ----------

        /// <summary>Four seconds of soft low-passed noise with a slow, uneven swell, looped seamlessly.</summary>
        static AudioClip MakeWind()
        {
            const float len = 4f, fade = 0.6f;
            int n = Mathf.RoundToInt(len * Rate), f = Mathf.RoundToInt(fade * Rate);
            var raw = new float[n + f];
            var rng = new System.Random(4242);
            float y1 = 0f, y2 = 0f, y3 = 0f;
            for (int i = 0; i < raw.Length; i++)
            {
                float t = i / (float)Rate;
                // The cutoff wanders, so it whistles and breathes rather than hisses.
                float cutoff = 420f + 260f * Mathf.Sin(t * 1.7f) + 140f * Mathf.Sin(t * 4.3f + 1f);
                float a = 1f - Mathf.Exp(-2f * Mathf.PI * cutoff / Rate);
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                y1 += a * (white - y1); y2 += a * (y1 - y2); y3 += a * (y2 - y3);
                float swell = 0.75f + 0.25f * Mathf.Sin(t * 2.1f) * Mathf.Sin(t * 0.9f + 0.4f);
                raw[i] = y3 * swell;
            }
            return Loop("wind", raw, n, f);
        }

        /// <summary>Four seconds of random high bell strikes on a pentatonic scale, looped seamlessly.</summary>
        static AudioClip MakeChimes()
        {
            const float len = 4f, fade = 0.5f;
            int n = Mathf.RoundToInt(len * Rate), f = Mathf.RoundToInt(fade * Rate);
            var raw = new float[n + f];
            float[] scale = { 1046.5f, 1174.7f, 1318.5f, 1568f, 1760f, 2093f, 2349.3f };
            var rng = new System.Random(77);
            float when = 0f;
            while (when < len + fade - 0.2f)
            {
                float freq = scale[rng.Next(scale.Length)];
                float amp = 0.5f + (float)rng.NextDouble() * 0.5f;
                int start = Mathf.RoundToInt(when * Rate);
                for (int i = start; i < raw.Length; i++)
                {
                    float t = (i - start) / (float)Rate;
                    float env = Mathf.Clamp01(t * 500f) * Mathf.Exp(-t * 3.2f);
                    if (env < 0.0005f && t > 0.1f) break;
                    float w = 2f * Mathf.PI * freq * t;
                    // A bell: the fundamental plus inharmonic partials that die away faster.
                    raw[i] += amp * env * (Mathf.Sin(w) + 0.4f * Mathf.Sin(w * 2.76f) * Mathf.Exp(-t * 6f) + 0.2f * Mathf.Sin(w * 5.4f) * Mathf.Exp(-t * 10f));
                }
                when += 0.12f + (float)rng.NextDouble() * 0.28f;
            }
            return Loop("chimes", raw, n, f);
        }

        /// <summary>Fold the extra tail over the start so the clip loops without a seam, then normalise.</summary>
        static AudioClip Loop(string name, float[] raw, int n, int f)
        {
            var data = new float[n];
            for (int i = 0; i < n; i++) data[i] = raw[i];
            for (int i = 0; i < f; i++)
            {
                float k = i / (float)f;
                data[i] = raw[i] * k + raw[n + i] * (1f - k);
            }
            float peak = 1e-4f;
            foreach (var v in data) peak = Mathf.Max(peak, Mathf.Abs(v));
            for (int i = 0; i < n; i++) data[i] *= 0.8f / peak;
            var clip = AudioClip.Create(name, n, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { windClip = null; chimeClip = null; }
    }
}
