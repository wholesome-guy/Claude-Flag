using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Naval.EditorTools
{
    /// <summary>
    /// Brings in the images made by Tools/ImageGen/cf_generate.py (Cloudflare Workers AI).
    /// Icons are generated on a flat background, which is cut out here (flood fill from the edges,
    /// with a soft fringe), then saved as PNGs in Resources/TrinketIcons, GunIcons (gun_&lt;id&gt;) and
    /// CardIcons (card_&lt;id&gt;), scaled down to 256 px. The title art is copied to
    /// Resources/UI/TitleArt. Import settings for both folders are set by <see cref="GeneratedArtImport"/>.
    /// </summary>
    public static class GeneratedArt
    {
        const string RawFolder = "Tools/ImageGen/out";
        const string IconFolder = "Assets/Naval/Resources/TrinketIcons";
        const string UIFolder = "Assets/Naval/Resources/UI";
        const string GunFolder = "Assets/Naval/Resources/GunIcons";
        const string CardFolder = "Assets/Naval/Resources/CardIcons";
        /// <summary>HUD and goods icons (hud_&lt;id&gt;): the kill skull, the cargo crate, the six goods.</summary>
        const string HudFolder = "Assets/Naval/Resources/HudIcons";
        const int IconSize = 256;

        [MenuItem("Naval/Import Generated Art")]
        public static void Import()
        {
            if (!Directory.Exists(RawFolder)) { Debug.LogWarning($"No {RawFolder} folder: run Tools/ImageGen/cf_generate.py first."); return; }
            Directory.CreateDirectory(IconFolder);
            Directory.CreateDirectory(UIFolder);
            Directory.CreateDirectory(GunFolder);
            Directory.CreateDirectory(CardFolder);
            Directory.CreateDirectory(HudFolder);
            int icons = 0, titles = 0;
            foreach (var path in Directory.GetFiles(RawFolder))
            {
                string ext = Path.GetExtension(path).ToLowerInvariant();
                if (ext != ".png" && ext != ".jpg" && ext != ".jpeg") continue;
                string name = Path.GetFileNameWithoutExtension(path);
                var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                if (!tex.LoadImage(File.ReadAllBytes(path))) { Debug.LogWarning("Couldn't read " + path); continue; }
                if (name == "TitleArt")
                {
                    File.WriteAllBytes(Path.Combine(UIFolder, "TitleArt.png"), tex.EncodeToPNG());
                    titles++;
                }
                else
                {
                    string folder = null, id = name;
                    if (name.StartsWith("gun_")) { folder = GunFolder; id = name.Substring(4); }
                    else if (name.StartsWith("card_")) { folder = CardFolder; id = name.Substring(5); }
                    else if (name.StartsWith("hud_")) { folder = HudFolder; id = name.Substring(4); }
                    else if (Trinkets.Get(name) != null) folder = IconFolder;
                    if (folder == null) Debug.LogWarning($"{name}: not a trinket, gun_, card_ or TitleArt, skipped.");
                    else
                    {
                        // A JPG loads as RGB24 with no alpha channel, which would silently drop the cut-out.
                        if (tex.format != TextureFormat.RGBA32)
                        {
                            var rgba = new Texture2D(tex.width, tex.height, TextureFormat.RGBA32, false);
                            rgba.SetPixels32(tex.GetPixels32());
                            rgba.Apply();
                            Object.DestroyImmediate(tex);
                            tex = rgba;
                        }
                        CutOut(tex);
                        var small = Shrink(tex, IconSize);
                        File.WriteAllBytes(Path.Combine(folder, id + ".png"), small.EncodeToPNG());
                        if (small != tex) Object.DestroyImmediate(small);
                        icons++;
                    }
                }
                Object.DestroyImmediate(tex);
            }
            AssetDatabase.Refresh();
            Debug.Log($"Generated art imported: {icons} icons, {titles} title.");
        }

        /// <summary>A copy scaled down (box filter) so its longest side is at most <paramref name="size"/>.</summary>
        static Texture2D Shrink(Texture2D src, int size)
        {
            int f = Mathf.Max(1, Mathf.Max(src.width, src.height) / size);
            if (f == 1) return src;
            int w = src.width / f, h = src.height / f;
            var px = src.GetPixels32();
            var o = new Color32[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    // Premultiplied average so transparent pixels don't darken the edges.
                    float r = 0, g = 0, b = 0, a = 0;
                    for (int j = 0; j < f; j++)
                        for (int i = 0; i < f; i++)
                        {
                            var c = px[(y * f + j) * src.width + x * f + i];
                            float ca = c.a / 255f;
                            r += c.r * ca; g += c.g * ca; b += c.b * ca; a += ca;
                        }
                    float n = f * f;
                    o[y * w + x] = a > 0.0001f
                        ? new Color32((byte)(r / a), (byte)(g / a), (byte)(b / a), (byte)(a / n * 255f))
                        : new Color32(0, 0, 0, 0);
                }
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false);
            t.SetPixels32(o);
            t.Apply();
            return t;
        }

        /// <summary>
        /// Makes the background transparent: the colour along the edges is taken as the background,
        /// and everything connected to the edges that's close to it is removed. Pixels a little further
        /// off fade out, which keeps a soft edge without a halo.
        /// </summary>
        public static void CutOut(Texture2D tex, float tolerance = 0.13f, float feather = 0.1f)
        {
            int w = tex.width, h = tex.height;
            var px = tex.GetPixels32();

            // Background colour: the median of the border pixels, per channel.
            var rs = new List<byte>(); var gs = new List<byte>(); var bs = new List<byte>();
            for (int x = 0; x < w; x += 2) { Add(px[x]); Add(px[(h - 1) * w + x]); }
            for (int y = 0; y < h; y += 2) { Add(px[y * w]); Add(px[y * w + w - 1]); }
            void Add(Color32 c) { rs.Add(c.r); gs.Add(c.g); bs.Add(c.b); }
            rs.Sort(); gs.Sort(); bs.Sort();
            var bg = new Color(rs[rs.Count / 2] / 255f, gs[gs.Count / 2] / 255f, bs[bs.Count / 2] / 255f);

            float Dist(Color32 c)
            {
                float dr = c.r / 255f - bg.r, dg = c.g / 255f - bg.g, db = c.b / 255f - bg.b;
                return Mathf.Sqrt(dr * dr + dg * dg + db * db);
            }

            // Flood fill from every edge pixel through background-coloured pixels (soft band included).
            var alpha = new float[w * h];
            for (int i = 0; i < alpha.Length; i++) alpha[i] = 1f;
            var seen = new bool[w * h];
            var stack = new Stack<int>();
            for (int x = 0; x < w; x++) { stack.Push(x); stack.Push((h - 1) * w + x); }
            for (int y = 0; y < h; y++) { stack.Push(y * w); stack.Push(y * w + w - 1); }
            while (stack.Count > 0)
            {
                int i = stack.Pop();
                if (seen[i]) continue;
                seen[i] = true;
                float d = Dist(px[i]);
                if (d > tolerance + feather) continue;
                alpha[i] = Mathf.Clamp01((d - tolerance) / feather);
                if (d > tolerance) continue;   // the soft band doesn't spread the fill
                int x = i % w, y = i / w;
                if (x > 0) stack.Push(i - 1);
                if (x < w - 1) stack.Push(i + 1);
                if (y > 0) stack.Push(i - w);
                if (y < h - 1) stack.Push(i + w);
            }

            for (int i = 0; i < px.Length; i++)
            {
                if (alpha[i] >= 1f) continue;
                var c = px[i];
                // Take the background colour out of the fringe so it doesn't glow grey on dark UI.
                float a = alpha[i];
                if (a > 0.01f)
                {
                    c.r = (byte)Mathf.Clamp((c.r / 255f - bg.r * (1f - a)) / a * 255f, 0f, 255f);
                    c.g = (byte)Mathf.Clamp((c.g / 255f - bg.g * (1f - a)) / a * 255f, 0f, 255f);
                    c.b = (byte)Mathf.Clamp((c.b / 255f - bg.b * (1f - a)) / a * 255f, 0f, 255f);
                }
                c.a = (byte)(a * 255f);
                px[i] = c;
            }
            tex.SetPixels32(px);
            tex.Apply();
        }
    }

    /// <summary>Import settings for generated UI art: icons small with alpha, the title big and crisp.</summary>
    public class GeneratedArtImport : AssetPostprocessor
    {
        void OnPreprocessTexture()
        {
            var ti = (TextureImporter)assetImporter;
            if (assetPath.StartsWith("Assets/Naval/Resources/TrinketIcons/") || assetPath.StartsWith("Assets/Naval/Resources/GunIcons/")
                || assetPath.StartsWith("Assets/Naval/Resources/CardIcons/") || assetPath.StartsWith("Assets/Naval/Resources/HudIcons/"))
            {
                ti.textureType = TextureImporterType.Default;
                ti.alphaIsTransparency = true;
                ti.mipmapEnabled = true;
                ti.maxTextureSize = 256;
                ti.wrapMode = TextureWrapMode.Clamp;
                ti.textureCompression = TextureImporterCompression.CompressedHQ;
            }
            else if (assetPath == "Assets/Naval/Resources/UI/TitleArt.png")
            {
                ti.textureType = TextureImporterType.Default;
                ti.mipmapEnabled = false;
                ti.npotScale = TextureImporterNPOTScale.None;
                ti.maxTextureSize = 2048;
                ti.wrapMode = TextureWrapMode.Clamp;
                ti.textureCompression = TextureImporterCompression.CompressedHQ;
            }
            else if (assetPath == "Assets/Naval/Resources/UI/TitleLogo.png")
            {
                // The JACKDAW logo (transparent), drawn smaller than its source: mipmaps keep it smooth.
                ti.textureType = TextureImporterType.Default;
                ti.alphaIsTransparency = true;
                ti.mipmapEnabled = true;
                ti.npotScale = TextureImporterNPOTScale.None;
                ti.maxTextureSize = 2048;
                ti.wrapMode = TextureWrapMode.Clamp;
                ti.textureCompression = TextureImporterCompression.CompressedHQ;
            }
            else if (assetPath == "Assets/Naval/Resources/UI/ButtonFrame.png" || assetPath == "Assets/Naval/Resources/UI/ButtonFace.png")
            {
                // The button plate split into its brass ring and a tintable face (Tools/ImageGen/make_button_layers.py).
                // Nine-sliced like the pack's sprite: uncompressed and unmipped so the two layers line up exactly.
                ti.textureType = TextureImporterType.Default;
                ti.alphaIsTransparency = true;
                ti.mipmapEnabled = false;
                ti.npotScale = TextureImporterNPOTScale.None;
                ti.wrapMode = TextureWrapMode.Clamp;
                ti.filterMode = FilterMode.Bilinear;
                ti.textureCompression = TextureImporterCompression.Uncompressed;
            }
        }
    }
}
