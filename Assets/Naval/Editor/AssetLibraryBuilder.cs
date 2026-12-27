using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Naval.EditorTools
{
    /// <summary>
    /// Builds Resources/AssetLibrary.asset from the imported Asset Store packs, by path, so the
    /// choice of clips and effects lives in code and can be rebuilt after re-importing a pack.
    /// Missing files are skipped; the game falls back to its own effects for anything left empty.
    /// </summary>
    public static class AssetLibraryBuilder
    {
        const string LibPath = "Assets/Naval/Resources/AssetLibrary.asset";
        const string Music = "Assets/ThirdParty/Pirate Music Pack/mp3/Pirate ";
        const string Nature = "Assets/ThirdParty/Nature Sound FX/";
        const string FreePack = "Assets/ThirdParty/Free Pack/";
        const string Kit = "Assets/ThirdParty/Small Sound Kit/";
        const string Cc0 = "Assets/Naval/Audio/CC0/";
        const string Cfxr = "Assets/ThirdParty/JMO Assets/Cartoon FX Remaster/CFXR Prefabs/";
        const string Pirate = "Assets/ThirdParty/Pirate/";
        const string LowPoly = "Assets/ThirdParty/LowPolyPirate/Character/";

        [MenuItem("Naval/Rebuild Asset Library")]
        public static void Build()
        {
            var lib = AssetDatabase.LoadAssetAtPath<AssetLibrary>(LibPath);
            if (lib == null)
            {
                lib = ScriptableObject.CreateInstance<AssetLibrary>();
                AssetDatabase.CreateAsset(lib, LibPath);
            }

            // Music: sorted by how loud and driving each track is (see Docs/GameDesign.md, Audio).
            lib.musicCalm = Clips(Music + "1.mp3", Music + "4.mp3", Music + "5.mp3", Music + "7.mp3");
            lib.musicBattle = Clips(Music + "2.mp3", Music + "8.mp3", Music + "6.mp3");
            lib.musicStorm = Clips(Music + "3.mp3", Music + "6.mp3");
            lib.musicHaven = Clips(Music + "7.mp3", Music + "5.mp3");
            foreach (var c in lib.musicCalm) Stream(c);
            foreach (var c in lib.musicBattle) Stream(c);
            foreach (var c in lib.musicStorm) Stream(c);
            foreach (var c in lib.musicHaven) Stream(c);

            lib.seaLoop = Clip(Nature + "Beach/Beach (9) Loop.wav");
            lib.windLoop = Clip("Assets/ThirdParty/Vefects/Wind VFX URP/SFX/SFX_Vefects_Wind_VFX_Wind_Environmental_Loop_01.wav");
            lib.rainLoop = Clip(Nature + "Rain/Rain (1) Loop.wav");
            lib.fireLoop = Clip(Nature + "Fire/Fire (2) Loop.wav");
            lib.washLoop = Clip(Nature + "Water/Water (3) Loop.wav");

            lib.sfx = new[]
            {
                Set(Sfx.Kind.Cannon, 1f, 0.9f, 1.05f, "Assets/ThirdParty/ShootingSound/cannon_01.wav", "Assets/ThirdParty/ShootingSound/cannon_02.wav"),
                Set(Sfx.Kind.Mortar, 1f, 0.6f, 0.7f, "Assets/ThirdParty/ShootingSound/cannon_01.wav", "Assets/ThirdParty/ShootingSound/cannon_02.wav"),
                Set(Sfx.Kind.Swivel, 0.6f, 0.9f, 1.1f, FreePack + "Hand Gun 1.wav", FreePack + "Hand Gun 2.wav", FreePack + "Hand Gun_6.wav"),
                Set(Sfx.Kind.Explosion, 0.8f, 0.9f, 1.1f, FreePack + "Explosion 1.wav", FreePack + "Explosion 2.wav", FreePack + "Cannon impact 9.wav"),
                Set(Sfx.Kind.Wood, 0.7f, 0.85f, 1.1f, FreePack + "Heavy Object Impact 4.wav", FreePack + "Bullet Impact 21.wav"),
                Set(Sfx.Kind.Splash, 0.7f, 0.85f, 1.1f, Kit + "Magic/Mgc_Water_Hit_01.wav", Kit + "Magic/Mgc_Water_Impact_01.wav", Kit + "Magic/Mgc_Water_Hit_Short_01.wav"),
                Set(Sfx.Kind.SoftSplash, 0.35f, 0.9f, 1.15f, Kit + "Magic/Mgc_Water_Hit_Short_01.wav", Kit + "Magic/Mgc_Water_Throw_01.wav", Kit + "Magic/Mgc_Water_Throw_02.wav"),
                Set(Sfx.Kind.Thunder, 0.9f, 0.9f, 1.05f, Nature + "Lighting/Lighting (1).wav", Nature + "Lighting/Lighting (2).wav", Nature + "Lighting/Lighting (4).wav",
                    Nature + "Lighting/Lighting (6).wav", Nature + "Lighting/Lighting (7).wav"),
                Set(Sfx.Kind.Gust, 0.5f, 0.95f, 1.05f, "Assets/ThirdParty/Vefects/Wind VFX URP/SFX/SFX_Vefects_Wind_VFX_Wind_On_OneShot.wav"),
                Set(Sfx.Kind.LevelUp, 0.8f, 1f, 1f, "Assets/ThirdParty/ShootingSound/heal.wav"),
                Set(Sfx.Kind.CardPick, 0.8f, 0.95f, 1.05f, "Assets/ThirdParty/ShootingSound/card.wav"),
                Set(Sfx.Kind.CardFly, 0.6f, 1f, 1.15f, FreePack + "Magic Spell_Simple Swoosh_6.wav"),
                Set(Sfx.Kind.Loot, 0.7f, 0.9f, 1.1f, Kit + "Doors/Drs_Chest_Open_01.wav", Kit + "Doors/Drs_Open_Box_01.wav"),
                Set(Sfx.Kind.Sparkle, 0.45f, 1f, 1.25f, "Assets/ThirdParty/ShootingSound/magic_01.wav", "Assets/ThirdParty/ShootingSound/magic_03.wav"),
                Set(Sfx.Kind.Sink, 0.9f, 0.85f, 1f, FreePack + "Heavy Object Impact 10.wav", Kit + "Magic/Mgc_Water_Cast_01.wav"),
                Set(Sfx.Kind.WaveRoar, 0.9f, 0.85f, 0.95f, Nature + "Beach/Beach (8) Loop.wav"),
                Set(Sfx.Kind.SailFill, 0.6f, 0.85f, 1.1f, Kit + "Clothes/Shirt_RUN_01.wav", Kit + "Clothes/Shirt_RUN_02.wav", Kit + "Clothes/Pants_RUN_01.wav"),
                Set(Sfx.Kind.Creak, 0.5f, 0.6f, 0.8f, Kit + "Doors/Drs_Wood_Door_Open_01.wav", Kit + "Doors/Drs_Wood_DoubleDoor_Open_01.wav"),
                // CC0 recordings from Freesound (see Assets/Naval/Audio/CC0/LICENSES.md). Pitched down for weight.
                Set(Sfx.Kind.HeavySplash, 1f, 0.72f, 0.82f, Cc0 + "heavy_splash/big_splash_long.mp3", Cc0 + "heavy_splash/big_splash.mp3"),
                Set(Sfx.Kind.DeepImpact, 1f, 0.75f, 0.85f, Cc0 + "heavy_splash/deep_impact_layer.mp3"),
                Set(Sfx.Kind.FlyLaunch, 0.9f, 0.9f, 1.05f, Cc0 + "fly_launch/whoosh_deep_heavy.mp3", Cc0 + "fly_launch/bass_rumble_whoosh.mp3"),
                Set(Sfx.Kind.DiveSubmerge, 1f, 0.85f, 1f, Cc0 + "dive_submerge/submerge_deep.mp3", Cc0 + "dive_submerge/submerge_short.mp3"),
                Set(Sfx.Kind.CreatureRoar, 1f, 0.85f, 1f, Cc0 + "creature_roar/deep_sea_monster.mp3", Cc0 + "creature_roar/sea_creature_roar.mp3"),
                Set(Sfx.Kind.CreatureSurface, 1f, 0.9f, 1f, Cc0 + "creature_surface/giant_water_creature.mp3"),
                Set(Sfx.Kind.GhostMoan, 0.8f, 0.9f, 1.05f, Cc0 + "ghost_ambience/ghost_moan.mp3", Cc0 + "ghost_ambience/spectral_whoosh.mp3"),
                Set(Sfx.Kind.TurtleGroan, 0.9f, 0.8f, 0.9f, Cc0 + "turtle/deep_beast_groan.mp3"),
            };

            // The Namu water effects read as magic (blue orbs and swirls), so splashes use Cartoon FX's
            // white splash, layered over the game's own plume.
            lib.splash = Prefab(Cfxr + "Liquids/CFXR Water Splash (Smaller).prefab");
            lib.splashBig = null;
            lib.explosion = Prefab(Cfxr + "Explosions/CFXR Explosion 1.prefab");
            lib.muzzle = Prefab(Cfxr + "Explosions/CFXR3 Fire Explosion B.prefab");
            lib.hitSmoke = Prefab(Cfxr + "Misc/CFXR3 Hit Misc F Smoke.prefab");
            // Vefects' fire doesn't render with this project's renderer settings; Cartoon FX's does.
            lib.fire = Prefab(Cfxr + "Fire/CFXR Fire.prefab");

            // Captains for the realistic look: "Pirate Customized" (Maksim Bugrimov). Of its four
            // outfits only Pirate_01 (long coat, tricorn) reads as a captain; 02 to 04 are a deckhand,
            // a shirtless sailor and the bare body, left for a crew later.
            // Its materials ship for the Built-in pipeline; convert them to URP Lit first.
            PirateImport.ConvertMaterials(Pirate + "Materials");
            var captains = new List<GameObject>();
            foreach (var n in new[] { "Pirate_01" })
            {
                var g = Prefab(Pirate + "Prefabs/" + n + ".prefab");
                if (g) captains.Add(g);
            }
            lib.captains = captains.ToArray();

            // Captain for the toon look: "Low Poly Pirate Starter Pack" (tt-3D), humanoid rig.
            PirateImport.ConvertMaterials(LowPoly + "Materials");
            var toon = Prefab(LowPoly + "Prefabs/Captain_Male.prefab");
            lib.toonCaptains = toon ? new[] { toon } : new GameObject[0];

            // HUD art from the "Steampunk UI" pack (Gentleland), copied to Assets/ThirdParty/SteampunkUI.
            lib.uiCardBacking = Sprite(SteamArt + "Steampunk_UI_Frames_2.png", "Steampunk_UI_Frames_2_1");
            lib.uiCardFrame = Sprite(SteamArt + "Steampunk_UI_Frames_2.png", "Steampunk_UI_Frames_2_0");
            lib.uiPanelFrame = Sprite(SteamArt + "Steampunk_UI_Buttons_1.png", "Steampunk_UI_Buttons_1_3");
            lib.uiButton = Sprite(SteamArt + "Steampunk_UI_Buttons_4.png", "Steampunk_UI_Buttons_4_2");
            lib.uiButtonHover = Sprite(SteamArt + "Steampunk_UI_Buttons_4.png", "Steampunk_UI_Buttons_4_0");
            lib.uiButtonPrimary = Sprite(SteamArt + "Steampunk_UI_Buttons_1.png", "Steampunk_UI_Buttons_1_0");
            lib.uiBarTrack = Sprite(SteamArt + "Steampunk_UI_HP_Bars.png", "Steampunk_UI_HP_Bars_13");
            lib.uiBarFill = Sprite(SteamArt + "Steampunk_UI_HP_Bars.png", "Steampunk_UI_HP_Bars_14");
            lib.uiGear = Sprite(SteamArt + "Steampunk_UI_Buttons_1.png", "Steampunk_UI_Buttons_1_15");
            lib.uiGauge = Sprite(SteamArt + "Steampunk_UI_Loading_Bars.png", "Steampunk_UI_Loading_Bars_3");
            lib.uiGaugeNeedle = Sprite(SteamArt + "Steampunk_UI_Loading_Bars.png", "Steampunk_UI_Loading_Bars_10");
            lib.numberFont = AssetDatabase.LoadAssetAtPath<Font>("Assets/ThirdParty/SteampunkUI/Fonts/BebasNeue/BebasNeue.ttf");

            EditorUtility.SetDirty(lib);
            AssetDatabase.SaveAssets();
            Debug.Log($"Asset library rebuilt: {lib.musicCalm.Length + lib.musicBattle.Length + lib.musicStorm.Length + lib.musicHaven.Length} music slots, {lib.sfx.Length} sound sets.");
        }

        const string SteamArt = "Assets/ThirdParty/SteampunkUI/Art/";

        static Sprite Sprite(string sheet, string name)
        {
            foreach (var o in AssetDatabase.LoadAllAssetsAtPath(sheet))
                if (o is Sprite s && s.name == name) return s;
            Debug.LogWarning($"Asset library: no sprite {name} in {sheet} (pack not imported?)");
            return null;
        }

        static AudioClip Clip(string path)
        {
            var c = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
            if (c == null) Debug.LogWarning("Asset library: missing " + path);
            return c;
        }

        static AudioClip[] Clips(params string[] paths)
        {
            var list = new List<AudioClip>();
            foreach (var p in paths) { var c = Clip(p); if (c) list.Add(c); }
            return list.ToArray();
        }

        static GameObject Prefab(string path)
        {
            var g = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (g == null) Debug.LogWarning("Asset library: missing " + path);
            return g;
        }

        static AssetLibrary.SfxSet Set(Sfx.Kind kind, float volume, float pitchMin, float pitchMax, params string[] paths)
            => new() { kind = kind, clips = Clips(paths), volume = volume, pitch = new Vector2(pitchMin, pitchMax) };

        /// <summary>Long music tracks stream from disk instead of sitting in memory.</summary>
        static void Stream(AudioClip clip)
        {
            var imp = AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(clip)) as AudioImporter;
            if (imp == null) return;
            var s = imp.defaultSampleSettings;
            if (s.loadType == AudioClipLoadType.Streaming) return;
            s.loadType = AudioClipLoadType.Streaming;
            s.compressionFormat = AudioCompressionFormat.Vorbis;
            s.quality = 0.6f;
            imp.defaultSampleSettings = s;
            imp.SaveAndReimport();
        }
    }
}
