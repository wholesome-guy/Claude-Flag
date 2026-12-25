using UnityEditor;
using UnityEngine;

namespace Naval.EditorTools
{
    /// <summary>
    /// Import rules for the captains' Asset Store packs (Assets/ThirdParty, not in git). For
    /// "Pirate Customized" (Assets/ThirdParty/Pirate):
    /// its 4K textures come in at 2K, and its Built-in "Standard" materials can be converted to
    /// URP Lit (called from AssetLibraryBuilder), keeping their maps, smoothness and cutout hair;
    /// the low-poly toon captain's materials go the same way.
    /// </summary>
    public class PirateImport : AssetPostprocessor
    {
        const string Folder = "Assets/ThirdParty/Pirate/";
        const int MaxSize = 2048;

        void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(Folder)) return;
            var ti = (TextureImporter)assetImporter;
            if (ti.maxTextureSize > MaxSize) ti.maxTextureSize = MaxSize;
            if (assetPath.Contains("_Normals")) { ti.textureType = TextureImporterType.NormalMap; }
            if (assetPath.Contains("_Metallic") || assetPath.Contains("_Ao") || assetPath.Contains("_Normals")) ti.sRGBTexture = false;
        }

        public static int ConvertMaterials(string folder)
        {
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            if (lit == null || !AssetDatabase.IsValidFolder(folder)) return 0;
            int n = 0;
            foreach (var guid in AssetDatabase.FindAssets("t:Material", new[] { folder }))
            {
                var m = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guid));
                if (m == null || m.shader == lit) continue;
                var albedo = m.HasProperty("_MainTex") ? m.GetTexture("_MainTex") : null;
                var color = m.HasProperty("_Color") ? m.GetColor("_Color") : Color.white;
                var metal = m.HasProperty("_MetallicGlossMap") ? m.GetTexture("_MetallicGlossMap") : null;
                var normal = m.HasProperty("_BumpMap") ? m.GetTexture("_BumpMap") : null;
                var ao = m.HasProperty("_OcclusionMap") ? m.GetTexture("_OcclusionMap") : null;
                float gloss = metal != null
                    ? (m.HasProperty("_GlossMapScale") ? m.GetFloat("_GlossMapScale") : 0.5f)
                    : (m.HasProperty("_Glossiness") ? m.GetFloat("_Glossiness") : 0.3f);
                float metallic = m.HasProperty("_Metallic") ? m.GetFloat("_Metallic") : 0f;
                float cutoff = m.HasProperty("_Cutoff") ? m.GetFloat("_Cutoff") : 0.5f;
                bool clip = m.IsKeywordEnabled("_ALPHATEST_ON");

                m.shader = lit;
                m.SetTexture("_BaseMap", albedo);
                m.SetColor("_BaseColor", color);
                m.SetTexture("_MetallicGlossMap", metal);
                m.SetFloat("_Metallic", metal != null ? 1f : metallic);
                m.SetFloat("_Smoothness", gloss);
                m.SetFloat("_SmoothnessTextureChannel", 0f);
                m.SetTexture("_BumpMap", normal);
                m.SetFloat("_BumpScale", 1f);
                m.SetTexture("_OcclusionMap", ao);
                m.SetFloat("_OcclusionStrength", 1f);
                m.SetKeyword(new UnityEngine.Rendering.LocalKeyword(lit, "_METALLICSPECGLOSSMAP"), metal != null);
                m.SetKeyword(new UnityEngine.Rendering.LocalKeyword(lit, "_NORMALMAP"), normal != null);
                m.SetKeyword(new UnityEngine.Rendering.LocalKeyword(lit, "_OCCLUSIONMAP"), ao != null);
                m.SetFloat("_AlphaClip", clip ? 1f : 0f);
                m.SetFloat("_Cutoff", cutoff);
                m.SetKeyword(new UnityEngine.Rendering.LocalKeyword(lit, "_ALPHATEST_ON"), clip);
                // Cutout cloth and hair are single sheets: draw both faces.
                m.SetFloat("_Cull", clip ? 0f : 2f);
                m.doubleSidedGI = clip;
                m.renderQueue = clip ? (int)UnityEngine.Rendering.RenderQueue.AlphaTest : -1;
                EditorUtility.SetDirty(m);
                n++;
            }
            AssetDatabase.SaveAssets();
            Debug.Log($"Pirate materials converted to URP Lit: {n}");
            return n;
        }
    }
}
