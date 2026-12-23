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
