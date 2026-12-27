using UnityEngine;

namespace Naval
{
    /// <summary>
    /// The game's mixer, in code (there is no AudioMixer asset). Two things move the mix:
    /// <para><b>Voice first.</b> While a crewmate is talking (voice chat, online only) everything else
    /// ducks under them, like a radio sidechain: in fast (0.1 s), out slowly (0.5 s) so the sea doesn't
    /// pump between words. Gunfire ducks the most, so a broadside can't bury a callout.</para>
    /// <para><b>Calm vs combat.</b> In a fight the sea bed (its gulls) and the wind drop well back, crossfaded
    /// over two seconds, and come up again when the sea is calm. "In a fight" is
    /// <see cref="AudioDirector.InBattle"/>: a live enemy within 260 m of our ship, lingering 8 s after.</para>
    /// The sound scripts read the gains here: <see cref="AudioDirector"/> (sea, wind, rain, music),
    /// <see cref="GustAudio"/> (trim wind), <see cref="ShipWake"/> (hull wash) and <see cref="Sfx"/> (one-shots).
    /// Solo there is no voice, so only the combat ambience change applies.
    /// </summary>
    public class AudioMix : MonoBehaviour
    {
        // ---------- voice ducking (sidechain) ----------
        /// <summary>Seconds to fully duck when a voice starts, and to recover after it stops.</summary>
        public const float DuckAttack = 0.1f, DuckRelease = 0.5f;
        /// <summary>Gain while a voice is heard: ordinary effects -6 dB, guns and blasts about -10 dB,
        /// the ambience beds -9 dB and music -8 dB.</summary>
        public const float SfxDucked = 0.5f, HeavyDucked = 0.32f, AmbienceDucked = 0.35f, MusicDucked = 0.4f;

        // ---------- combat ambience ----------
        /// <summary>Seconds to crossfade the ambience between calm and combat.</summary>
        public const float CombatFade = 2f;
        /// <summary>Gain in a fight: the sea bed (with its gulls) about -10 dB, the wind about -12 dB,
        /// the trim-gust wind -6 dB (it's a cue for trimming by ear, so it stays audible), rain -4 dB.</summary>
        public const float CombatSea = 0.3f, CombatWind = 0.25f, CombatGustWind = 0.5f, CombatRain = 0.6f;

        /// <summary>0 = nobody talking, 1 = fully ducked under a voice.</summary>
        public static float Duck { get; private set; }
        /// <summary>0 = calm sailing, 1 = in a fight (smoothed over <see cref="CombatFade"/>).</summary>
        public static float Combat { get; private set; }

        public static float SfxGain => Mathf.Lerp(1f, SfxDucked, Duck);
        public static float HeavyGain => Mathf.Lerp(1f, HeavyDucked, Duck);
        public static float AmbienceGain => Mathf.Lerp(1f, AmbienceDucked, Duck);
        public static float MusicGain => Mathf.Lerp(1f, MusicDucked, Duck);
        public static float SeaGain => Mathf.Lerp(1f, CombatSea, Combat) * AmbienceGain;
        public static float WindGain => Mathf.Lerp(1f, CombatWind, Combat) * AmbienceGain;
        public static float RainGain => Mathf.Lerp(1f, CombatRain, Combat) * AmbienceGain;
        public static float GustWindGain => Mathf.Lerp(1f, CombatGustWind, Combat) * AmbienceGain;

        static AudioMix instance;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { instance = null; Duck = 0f; Combat = 0f; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Create()
        {
            if (instance) return;
            var go = new GameObject("Audio Mix");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<AudioMix>();
        }

        void OnDestroy() { if (instance == this) instance = null; }

        void Update()
        {
            // Unscaled: the mix must keep moving through slow motion and pauses.
            float dt = Time.unscaledDeltaTime;
            bool voice = VoiceChat.AnyCrewSpeaking;
            Duck = Mathf.MoveTowards(Duck, voice ? 1f : 0f, dt / (voice ? DuckAttack : DuckRelease));
            Combat = Mathf.MoveTowards(Combat, AudioDirector.InBattle ? 1f : 0f, dt / CombatFade);
            Sfx.ApplyMix(SfxGain, HeavyGain);
        }
    }
}
