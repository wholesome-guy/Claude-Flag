using UnityEngine;

namespace Naval
{
    /// <summary>
    /// Small greyscale textures painted once in code and multiplied by a ship's own colours, so one of each
    /// serves every navy: planking for hulls and decks, and sewn canvas for sails.
    /// The bottom-left texel of each is its plain colour, which is what a mesh without UVs picks up.
    /// </summary>
    public static class ToonTextures
    {
        static Texture2D planks, canvas;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { planks = canvas = null; }

        /// <summary>Planks stacked in one tile of <see cref="Planks"/>.</summary>
        public const int PlankRows = 16;
        /// <summary>Length of one tile of planking, in metres.</summary>
        public const float PlankTile = 11f;

        static float Hash(int a, int b)
        {
            unchecked
            {
                uint h = (uint)(a * 374761393 + b * 668265263);
                h = (h ^ (h >> 13)) * 1274126177;
                return ((h ^ (h >> 16)) & 0xffff) / 65535f;
            }
        }

        static Texture2D Make(string name, int w, int h, Color32[] px)
        {
            var t = new Texture2D(w, h, TextureFormat.RGBA32, true) { name = name, wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 8 };
            t.SetPixels32(px);
            t.Apply(true, true);
            return t;
        }

        static Color32 Tint(float v, float warm)
        {
            // Lighter planks lean warm, darker ones cool, so the wood doesn't read as grey dirt.
            v = Mathf.Clamp01(v);
            return new Color(Mathf.Clamp01(v * (1f + warm)), v, Mathf.Clamp01(v * (1f - warm)), 1f);
        }

        /// <summary>u runs along the planks (one tile is <see cref="PlankTile"/> m), v across <see cref="PlankRows"/> of them.</summary>
        public static Texture2D Planks
        {
            get
            {
                if (planks) return planks;
                const int w = 1024, rowH = 32, h = PlankRows * rowH;
                var px = new Color32[w * h];
                for (int r = 0; r < PlankRows; r++)
                {
                    // Two butt joints a row, staggered; each length of timber has its own shade.
                    int j0 = (int)((Hash(r, 1) * 0.35f + (r % 3) * 0.17f) * w), j1 = j0 + w / 2;
                    float s0 = 0.8f + 0.2f * Hash(r, 2), s1 = 0.8f + 0.2f * Hash(r, 3);
                    float w0 = 0.07f * (Hash(r, 4) - 0.3f), w1 = 0.07f * (Hash(r, 5) - 0.3f);
                    float g0 = Hash(r, 6) * 6f;
                    for (int y = 0; y < rowH; y++)
                    {
                        float fy = (y + 0.5f) / rowH;
                        float edge = Mathf.Min(fy, 1f - fy);
                        for (int x = 0; x < w; x++)
                        {
                            bool first = x >= j0 && x < j1;
                            float v = first ? s0 : s1, warm = first ? w0 : w1;
                            // A few long grain strokes, broad enough to look painted.
                            float wob = 0.035f * Mathf.Sin(x * Mathf.PI * 2f * 3f / w + g0) + 0.02f * Mathf.Sin(x * Mathf.PI * 2f * 7f / w + r);
                            for (int g = 1; g <= 3; g++)
                            {
                                float gy = g * 0.25f + 0.09f * (Hash(r, 10 + g) - 0.5f) + wob;
                                float on = Mathf.Sin(x * Mathf.PI * 2f * (1 + g % 2) / w + Hash(r, 20 + g) * 6.28f);
                                if (on > 0.1f && Mathf.Abs(fy - gy) < 0.022f) v *= 0.87f;
                            }
                            // A lit upper edge and a dark caulked seam.
                            if (fy > 0.86f && fy < 0.93f) v *= 1.07f;
                            if (edge < 0.055f) v *= 0.42f;
                            int dj = Mathf.Min(Mathf.Abs(x - j0), Mathf.Abs(x - j1));
                            if (dj < 2) v *= 0.45f;
                            // Treenails either side of each joint.
                            float nx = dj - 11f, ny = (Mathf.Abs(fy - 0.5f) - 0.24f) * rowH;
                            if (nx * nx + ny * ny < 5.5f) v *= 0.5f;
                            px[(r * rowH + y) * w + x] = Tint(v, warm);
                        }
                    }
                }
                px[0] = px[1] = px[w] = px[w + 1] = px[w - 1] = px[(h - 1) * w] = new Color32(228, 226, 222, 255);
                return planks = Make("Toon Planks", w, h, px);
            }
        }

        /// <summary>One sail: u across, v = 1 at the head. Sewn cloths, reef bands with their points, a hemmed edge.</summary>
        public static Texture2D Canvas
        {
            get
            {
                if (canvas) return canvas;
                const int n = 512, cloths = 8;
                var px = new Color32[n * n];
                for (int y = 0; y < n; y++)
                    for (int x = 0; x < n; x++)
                    {
                        float u = (x + 0.5f) / n, v = (y + 0.5f) / n;
                        int c = (int)(u * cloths);
                        float fu = u * cloths - c;
                        float s = 0.93f + 0.07f * Hash(c, 40);
                        // Soft folds hanging from the yard, and a little weathering toward the foot.
                        s *= 0.985f + 0.015f * Mathf.Sin(u * 50f + Mathf.Sin(v * 5f)) * v;
                        s *= 0.93f + 0.07f * Mathf.Clamp01(v * 3f);
                        float seam = Mathf.Min(fu, 1f - fu);
                        if (seam < 0.035f) s *= 0.8f;
                        else if (seam < 0.1f && seam > 0.075f && (y / 7) % 2 == 0) s *= 0.86f;   // stitching
                        foreach (float band in Bands)
                        {
                            float d = Mathf.Abs(v - band);
                            if (d < 0.02f) s *= d > 0.0155f ? 0.76f : 0.9f;
                            // Reef points: short cords hanging in front of the band.
                            float hang = band + 0.012f - v;
                            if (hang > 0f && hang < 0.07f && Mathf.Abs(fu - 0.5f) < 0.03f) s *= 0.6f;
                        }
                        float edge = Mathf.Min(Mathf.Min(u, 1f - u), Mathf.Min(v, 1f - v));
                        if (edge < 0.008f) s *= 0.55f;
                        else if (edge < 0.03f) s *= edge > 0.0255f ? 0.75f : 0.88f;
                        px[y * n + x] = Tint(s, 0.012f);
                    }
                px[0] = px[1] = px[n] = px[n + 1] = px[n - 1] = px[(n - 1) * n] = new Color32(240, 239, 236, 255);
                return canvas = Make("Toon Canvas", n, n, px);
            }
        }
        static readonly float[] Bands = { 0.8f, 0.63f };
    }
}
