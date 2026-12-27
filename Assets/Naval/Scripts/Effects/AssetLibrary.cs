using System;
using UnityEngine;

namespace Naval
{
    /// <summary>
    /// Imported sounds, music and effects the game uses, all in one place (Resources/AssetLibrary).
    /// Filled by the menu item Naval → Rebuild Asset Library, which picks the clips and prefabs from
    /// the Asset Store packs by path. Anything left empty falls back to the effects built in code.
    /// </summary>
    public class AssetLibrary : ScriptableObject
    {
        [Serializable]
        public class SfxSet
        {
            public Sfx.Kind kind;
            public AudioClip[] clips = Array.Empty<AudioClip>();
            [Range(0f, 2f)] public float volume = 1f;
            public Vector2 pitch = new(0.92f, 1.08f);
        }

        [Header("Music")]
        public AudioClip[] musicCalm = Array.Empty<AudioClip>();
        public AudioClip[] musicBattle = Array.Empty<AudioClip>();
        public AudioClip[] musicStorm = Array.Empty<AudioClip>();
        public AudioClip[] musicHaven = Array.Empty<AudioClip>();

        [Header("Ambience loops")]
        public AudioClip seaLoop;
        public AudioClip windLoop;
        public AudioClip rainLoop;
        [Tooltip("Crackle of a burning ship.")] public AudioClip fireLoop;
        [Tooltip("Water rushing along your own hull; louder with speed.")] public AudioClip washLoop;

        [Header("Sound effects")]
        public SfxSet[] sfx = Array.Empty<SfxSet>();

        [Header("Effects (prefabs)")]
        public GameObject splash;
        public GameObject splashBig;
        public GameObject explosion;
        public GameObject muzzle;
        public GameObject hitSmoke;
        public GameObject fire;

        [Header("Characters (prefabs)")]
        [Tooltip("Skinned pirates for the captain at the wheel in the realistic look; each ship picks one. Bones named like pelvis, spine_01, upperarm_l, hand_l... (see CaptainRig).")]
        public GameObject[] captains = Array.Empty<GameObject>();
        [Tooltip("Captains for the toon look: low-poly pirates with humanoid rigs.")]
        public GameObject[] toonCaptains = Array.Empty<GameObject>();

        [Header("UI (Steampunk UI pack)")]
        [Tooltip("Dark rust backing behind the ship card.")] public Sprite uiCardBacking;
        [Tooltip("Riveted copper frame around the ship card.")] public Sprite uiCardFrame;
        [Tooltip("Riveted copper frame; its border is drawn around every panel.")] public Sprite uiPanelFrame;
        [Tooltip("Dark plate with brass end caps: buttons.")] public Sprite uiButton;
        [Tooltip("The same plate, lighter: hovered buttons.")] public Sprite uiButtonHover;
        [Tooltip("Copper plate: the main button on a screen.")] public Sprite uiButtonPrimary;
        [Tooltip("Dark rounded track for bars.")] public Sprite uiBarTrack;
        [Tooltip("Copper fill for bars.")] public Sprite uiBarFill;
        [Tooltip("Brass gear ring: the level badge.")] public Sprite uiGear;
        [Tooltip("Brass gauge with a glass face and gears: the XP gauge (pack art version).")] public Sprite uiGauge;
        [Tooltip("Gold needle for the gauge.")] public Sprite uiGaugeNeedle;
        [Tooltip("Bold display font for damage and XP numbers.")] public Font numberFont;

        static AssetLibrary instance;
        static bool looked;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { instance = null; looked = false; }

        /// <summary>The library, or null if it hasn't been built.</summary>
        public static AssetLibrary I
        {
            get
            {
                if (!looked) { instance = Resources.Load<AssetLibrary>("AssetLibrary"); looked = true; }
                return instance;
            }
        }

        /// <summary>The set for a sound, or null if it has no clips that exist here (packs not imported
        /// on this machine), so the caller falls back to the synthesised sound.</summary>
        public SfxSet Find(Sfx.Kind kind)
        {
            foreach (var s in sfx)
            {
                if (s == null || s.kind != kind || s.clips == null) continue;
                foreach (var c in s.clips) if (c != null) return s;
            }
            return null;
        }

        public AudioClip[] Music(AudioDirector.Mood mood) => mood switch
        {
            AudioDirector.Mood.Battle => musicBattle,
            AudioDirector.Mood.Storm => musicStorm,
            AudioDirector.Mood.Haven => musicHaven,
            _ => musicCalm,
        };
    }
}
