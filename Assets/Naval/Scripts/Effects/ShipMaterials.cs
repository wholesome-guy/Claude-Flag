using System.Collections.Generic;
using UnityEngine;

namespace Naval
{
    /// <summary>Runtime URP materials, cached so every ship shares them.</summary>
    public static class ShipMaterials
    {
        static readonly Dictionary<string, Material> cache = new();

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
            string key = $"lit{color}{smoothness}{doubleSided}";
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

        /// <summary>
        /// A material from the realistic texture set (Resources/Realistic/&lt;set&gt;_albedo and _normal),
        /// tinted. Meshes carry UVs in metres / 2.5 so every set tiles at the same scale.
        /// Falls back to a plain lit colour if the textures are missing.
        /// </summary>
        public static Material Textured(string set, Color tint, float smoothness = 0.2f, bool doubleSided = false, float normalStrength = 1f)
        {
            string key = $"tex{set}{tint}{smoothness}{doubleSided}{normalStrength}";
            if (cache.TryGetValue(key, out var m) && m != null) return m;
            var albedo = Resources.Load<Texture2D>("Realistic/" + set + "_albedo");
            if (albedo == null) return Lit(tint, smoothness, doubleSided);
            var normal = Resources.Load<Texture2D>("Realistic/" + set + "_normal");
            m = new Material(LitShader) { name = "Ship " + set };
            m.SetTexture("_BaseMap", albedo);
            m.SetTexture("_MainTex", albedo);
            m.SetColor("_BaseColor", tint);
            m.SetColor("_Color", tint);
            m.SetFloat("_Smoothness", smoothness);
            if (normal != null)
            {
                m.SetTexture("_BumpMap", normal);
                m.SetFloat("_BumpScale", normalStrength);
                m.EnableKeyword("_NORMALMAP");
            }
            if (doubleSided)
            {
                m.SetFloat("_Cull", 0f);
                m.doubleSidedGI = true;
            }
            cache[key] = m;
            return m;
        }

        public static Material Emissive(Color color, float intensity)
        {
            string key = $"emi{color}{intensity}";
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
