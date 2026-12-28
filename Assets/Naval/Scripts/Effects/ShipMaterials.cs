using System.Collections.Generic;
using UnityEngine;

namespace Naval
{
    /// <summary>Runtime URP materials, cached so every ship shares them.</summary>
    public static class ShipMaterials
    {
        // Keyed by the colour rounded to 1/1000 (as the old string key did), without building a string per call:
        // projectiles ask for their material on every shot.
        static readonly Dictionary<(int, int, int, int, int, int), Material> cache = new();
        static (int, int, int, int, int, int) Key(Color c, float f, int kind) =>
            (Mathf.RoundToInt(c.r * 1000f), Mathf.RoundToInt(c.g * 1000f), Mathf.RoundToInt(c.b * 1000f), Mathf.RoundToInt(c.a * 1000f), Mathf.RoundToInt(f * 1000f), kind);

        static Shader LitShader
        {
            get
            {
                var s = Shader.Find("Universal Render Pipeline/Lit");
                return s != null ? s : Shader.Find("Standard");
            }
        }

        public static Material Lit(Color color, float smoothness = 0.2f, bool doubleSided = false)
        {
            var key = Key(color, smoothness, doubleSided ? 1 : 0);
            if (cache.TryGetValue(key, out var m) && m != null) return m;
            m = new Material(LitShader) { name = "Ship Lit" };
            m.SetColor("_BaseColor", color);
            m.SetColor("_Color", color);
            m.SetFloat("_Smoothness", smoothness);
            if (doubleSided)
            {
                m.SetFloat("_Cull", 0f);
                m.doubleSidedGI = true;
            }
            cache[key] = m;
            return m;
        }

        /// <summary>Timber or cloth: <paramref name="color"/> times a <see cref="ToonTextures"/> pattern.</summary>
        public static Material Patterned(Color color, float smoothness, Texture2D pattern, int kind, bool doubleSided = true)
        {
            var key = Key(color, smoothness, 10 + kind);
            if (cache.TryGetValue(key, out var m) && m != null) return m;
            m = new Material(Lit(color, smoothness, doubleSided)) { name = pattern.name };
            m.SetTexture("_BaseMap", pattern);
            m.SetTexture("_MainTex", pattern);
            cache[key] = m;
            return m;
        }

        public static Material Emissive(Color color, float intensity)
        {
            var key = Key(color, intensity, 2);
            if (cache.TryGetValue(key, out var m) && m != null) return m;
            m = new Material(LitShader) { name = "Ship Emissive" };
            m.SetColor("_BaseColor", color);
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", color * intensity);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            cache[key] = m;
            return m;
        }
    }
}
