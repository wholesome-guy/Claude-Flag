using System.Collections.Generic;
using UnityEngine;

namespace Naval
{
    /// <summary>
    /// The hull's look: lapped strakes, a painted bulwark, wales and cap rails, a planked deck with its frames,
    /// the carved stern, and the standing rigging. The shape itself (HalfWidth, Sheer, ProfileX) is unchanged,
    /// so guns, colliders, carvings and shot holes still fit it.
    /// </summary>
    public partial class ShipBuilder
    {
        /// <summary>How far the bulwark stands above the sheer line, so the gunports sit under an unbroken rail.</summary>
        const float BulwarkRise = 0.42f;
        const float CourseBillow = 2.1f;
        bool Simple => level == ModelQuality.Level.Low;

        // ---------- colours ----------

        /// <summary>Lifts near-black paint just enough for its planks and carving to show, keeping the hue.</summary>
        static Color Lifted(Color c)
        {
            float v = Mathf.Max(c.r, c.g, c.b);
            const float floor = 0.2f, knee = 0.38f;
            if (v >= knee) return c;
            float to = Mathf.Lerp(floor, knee, v / knee);
            var o = c * (to / Mathf.Max(v, 0.01f));
            o.a = 1f;
            return o;
        }

        static Color Shade(Color c, float k) => new Color(c.r * k, c.g * k, c.b * k, 1f);

        void PickMaterials()
        {
            var hull = Lifted(hullColor);
            var timber = Color.Lerp(Lifted(hullColor * 1.3f), new Color(0.4f, 0.25f, 0.14f), 0.6f);
            timber.a = 1f;
            var accent = Color.Lerp(Lifted(flagColor), hull, 0.25f);
            var dark = Shade(hull, 0.55f);
            hullMat = ShipMaterials.Lit(hull, 0.25f, true);
            hullDarkMat = ShipMaterials.Lit(dark, 0.2f, true);
            accentMat = ShipMaterials.Lit(accent, 0.25f, true);
            trimMat = ShipMaterials.Lit(trimColor, 0.35f, true);
            deckMat = ShipMaterials.Lit(deckColor, 0.15f, true);
            woodMat = ShipMaterials.Lit(timber, 0.2f);
            woodLightMat = ShipMaterials.Lit(Color.Lerp(timber, new Color(0.66f, 0.46f, 0.27f), 0.6f), 0.2f);
            ironMat = ShipMaterials.Lit(new Color(0.1f, 0.1f, 0.115f), 0.55f);
            sailMat = ShipMaterials.Lit(sailColor, 0.05f, true);
            ropeMat = ShipMaterials.Lit(new Color(0.14f, 0.1f, 0.07f), 0.1f);
            coilMat = ShipMaterials.Lit(new Color(0.62f, 0.49f, 0.31f), 0.1f);
            var planks = ToonTextures.Planks;
            plankMat = ShipMaterials.Patterned(hull, 0.22f, planks, 0);
            plankDarkMat = ShipMaterials.Patterned(dark, 0.22f, planks, 0);
            plankAccentMat = ShipMaterials.Patterned(accent, 0.25f, planks, 0);
            deckPlankMat = ShipMaterials.Patterned(Color.Lerp(deckColor, new Color(0.7f, 0.52f, 0.33f), 0.45f), 0.12f, planks, 0);
            canvasMat = ShipMaterials.Patterned(sailColor, 0.05f, ToonTextures.Canvas, 1, false);
        }

        // ---------- a small mesh builder ----------

        class Shell
        {
            public readonly List<Vector3> v = new();
            public readonly List<Vector2> uv = new();
            public readonly List<int> t = new();

            public int Add(Vector3 p, Vector2 q) { v.Add(p); uv.Add(q); return v.Count - 1; }

            public void Quad(int a, int b, int c, int d) { t.Add(a); t.Add(b); t.Add(c); t.Add(a); t.Add(c); t.Add(d); }

            /// <summary>A flat four-sided face with its own corners (hard edges).</summary>
            public void Face(Vector3 a, Vector3 b, Vector3 c, Vector3 d) =>
                Quad(Add(a, Vector2.zero), Add(b, Vector2.zero), Add(c, Vector2.zero), Add(d, Vector2.zero));

            /// <summary>A box between two points, w wide and h tall.</summary>
            public void Beam(Vector3 a, Vector3 b, float w, float h, Vector3 up)
            {
                var f = (b - a).normalized;
                if (Mathf.Abs(Vector3.Dot(f, up)) > 0.98f) up = Vector3.right;
                var r = Vector3.Cross(up, f).normalized * w * 0.5f;
                var u = Vector3.Cross(f, r).normalized * h * 0.5f;
                Face(a - r + u, b - r + u, b + r + u, a + r + u);
                Face(a + r - u, b + r - u, b - r - u, a - r - u);
                Face(a - r - u, b - r - u, b - r + u, a - r + u);
                Face(a + r + u, b + r + u, b + r - u, a + r - u);
                Face(a - r - u, a - r + u, a + r + u, a + r - u);
                Face(b + r - u, b + r + u, b - r + u, b - r - u);
            }

            public Mesh Bake(string name)
            {
                var m = Own(new Mesh { name = name });
                if (v.Count > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                m.SetVertices(v);
                m.SetUVs(0, uv);
                m.SetTriangles(t, 0);
                m.RecalculateNormals();
                m.RecalculateBounds();
                return m;
            }
        }

        // ---------- hull ----------

        /// <summary>Strake edges as a fraction of the way from the sheer to the keel (negative is the bulwark).</summary>
        static readonly float[] StrakeAt = { 0f, 0.105f, 0.21f, 0.315f, 0.42f, 0.53f, 0.66f, 0.82f, 1f };

        static readonly float[] StrakesLow = { 0f, 0.42f, 0.66f, 0.85f, 1f };

        float YAt(float zn, float f) => Mathf.Lerp(Sheer(zn), Keel(zn), f);

        void BuildHull()
        {
            int sections = By(14, 24, 36);
            // Low: the seams between strakes are painted on by the plank texture, so a few broad bands will do.
            var strakes = Simple ? StrakesLow : StrakeAt;
            float Zn(int s)
            {
                float f = s / (float)sections;
                if (Simple) f = Mathf.Lerp(f, 1f - (1f - f) * (1f - f), 0.55f);   // closer together at the round bow
                return Mathf.Lerp(-1f, 1f, f);
            }
            var hull = new Shell(); var low = new Shell(); var paint = new Shell(); var trim = new Shell(); var cap = new Shell();

            for (int side = -1; side <= 1; side += 2)
            {
                // A strip of planking between two heights; tip > 0 leans its lower edge out over the strake below.
                void Strake(Shell sh, System.Func<float, float> top, System.Func<float, float> bottom, int rows, float tip, int plank)
                {
                    int b0 = sh.v.Count;
                    for (int s = 0; s <= sections; s++)
                    {
                        float zn = Zn(s), yt = top(zn), yb = bottom(zn);
                        for (int r = 0; r <= rows; r++)
                        {
                            float fr = r / (float)rows, y = Mathf.Lerp(yt, yb, fr);
                            float x = Mathf.Max(0.012f, ProfileX(zn, y) + Mathf.Lerp(-0.035f, tip, fr));
                            sh.Add(new Vector3(side * x, y, ZOf(zn)), new Vector2(ZOf(zn) / ToonTextures.PlankTile + plank * 0.37f, (plank + 0.95f - 0.9f * fr) / ToonTextures.PlankRows));
                        }
                    }
                    for (int s = 0; s < sections; s++)
                        for (int r = 0; r < rows; r++)
                        {
                            int a = b0 + s * (rows + 1) + r, b = a + rows + 1;
                            if (side > 0) sh.Quad(a, b, b + 1, a + 1); else sh.Quad(a, a + 1, b + 1, b);
                        }
                }

                Strake(paint, zn => Sheer(zn) + BulwarkRise, Sheer, 1, 0.045f, 15);
                for (int i = 0; i < strakes.Length - 1; i++)
                {
                    float f0 = strakes[i], f1 = strakes[i + 1];
                    // Tarred below the waterline.
                    Strake(f0 >= 0.4f ? low : hull, zn => YAt(zn, f0), zn => YAt(zn, f1), f0 >= 0.5f && !Simple ? By(1, 2, 3) : Simple && i == 0 ? 2 : 1, f0 >= 0.6f ? -0.03f : 0.045f, i);
                }

                // Planked lining inside the bulwark.
                {
                    int b0 = hull.v.Count;
                    for (int s = 0; s <= sections; s++)
                    {
                        float zn = Mathf.Min(Zn(s), 0.97f);
                        for (int r = 0; r <= 2; r++)
                        {
                            float y = Mathf.Lerp(Sheer(zn) + BulwarkRise, DeckY(zn) - 0.02f, r * 0.5f);
                            float x = Mathf.Max(0.01f, ProfileX(zn, y) - 0.09f);
                            hull.Add(new Vector3(side * x, y, ZOf(zn)), new Vector2(ZOf(zn) / ToonTextures.PlankTile, (12.95f - r * 0.9f) / ToonTextures.PlankRows));
                        }
                    }
                    for (int s = 0; s < sections; s++)
                        for (int r = 0; r < 2; r++)
                        {
                            int a = b0 + s * 3 + r, b = a + 3;
                            if (side > 0) hull.Quad(a, a + 1, b + 1, b); else hull.Quad(a, b, b + 1, a + 1);
                        }
                }

                // Moulded timbers running the length of the hull: h tall, standing out from the side.
                void Wale(Shell sh, float drop, float h, float from, float to, float outBy)
                {
                    for (int s = 0; s < sections; s++)
                    {
                        float za = Mathf.Lerp(from, to, s / (float)sections), zb = Mathf.Lerp(from, to, (s + 1f) / sections);
                        Vector3 P(float zn, float dy, float o)
                        {
                            float y = Sheer(zn) - drop + dy;
                            return new Vector3(side * (ProfileX(zn, y) + o), y, ZOf(zn));
                        }
                        void Strip(float y0, float o0, float y1, float o1)
                        {
                            Vector3 a = P(za, y0, o0), b = P(zb, y0, o0), c = P(zb, y1, o1), d = P(za, y1, o1);
                            if (side > 0) sh.Face(a, b, c, d); else sh.Face(a, d, c, b);
                        }
                        Strip(h * 0.5f, 0f, h * 0.28f, outBy);
                        Strip(h * 0.28f, outBy, -h * 0.28f, outBy);
                        Strip(-h * 0.28f, outBy, -h * 0.5f, 0f);
                    }
                }
                Wale(trim, 0.98f, 0.24f, -0.995f, 0.985f, 0.14f);
                Wale(trim, 2.05f, 0.2f, -0.99f, 0.95f, 0.11f);
                // Gilded bolts along the main wale.
                int bolts = Simple ? 0 : Mathf.RoundToInt(length / By(9f, 3.4f, 1.7f));
                for (int i = 0; i < bolts; i++)
                {
                    float zn = Mathf.Lerp(-0.93f, 0.86f, i / (bolts - 1f)), y = Sheer(zn) - 0.98f;
                    var c = new Vector3(side * (ProfileX(zn, y) + 0.14f), y, ZOf(zn));
                    var o = new Vector3(side * 0.06f, 0f, 0f);
                    const float r = 0.075f;
                    for (int k = 0; k < 6; k++)
                    {
                        float a0 = k * Mathf.PI / 3f, a1 = (k + 1) * Mathf.PI / 3f;
                        int i0 = cap.Add(c + new Vector3(0f, Mathf.Sin(a0) * r, Mathf.Cos(a0) * r), Vector2.zero);
                        int i1 = cap.Add(c + new Vector3(0f, Mathf.Sin(a1) * r, Mathf.Cos(a1) * r), Vector2.zero);
                        int i2 = cap.Add(c + o, Vector2.zero);
                        cap.t.Add(i0); cap.t.Add(side > 0 ? i2 : i1); cap.t.Add(side > 0 ? i1 : i2);
                    }
                }

                // Cap rail over the bulwark, and frames inside it between the guns.
                for (int s = 0; s < sections; s++)
                {
                    float za = Mathf.Min(Zn(s), 0.985f), zb = Mathf.Min(Zn(s + 1), 0.985f);
                    if (zb <= za) continue;
                    Vector3 C(float zn, float o, float dy) => new Vector3(side * Mathf.Max(0f, HalfWidth(zn) + o), Sheer(zn) + BulwarkRise + dy, ZOf(zn));
                    const float w = 0.17f;
                    void F(Vector3 a, Vector3 b, Vector3 c, Vector3 d) { if (side > 0) cap.Face(a, b, c, d); else cap.Face(a, d, c, b); }
                    F(C(za, -w, 0.1f), C(zb, -w, 0.1f), C(zb, w - 0.04f, 0.1f), C(za, w - 0.04f, 0.1f));
                    F(C(za, w - 0.04f, 0.1f), C(zb, w - 0.04f, 0.1f), C(zb, w, 0.05f), C(za, w, 0.05f));
                    F(C(za, w, 0.05f), C(zb, w, 0.05f), C(zb, w, -0.06f), C(za, w, -0.06f));
                    F(C(za, w, -0.06f), C(zb, w, -0.06f), C(zb, -w, -0.06f), C(za, -w, -0.06f));
                    F(C(za, -w, -0.06f), C(zb, -w, -0.06f), C(zb, -w, 0.1f), C(za, -w, 0.1f));
                }
                int guns = Mathf.Max(2, cannonsPerSide);
                float gap = 0.92f / (guns - 1);
                for (int i = 0; i <= guns && !Simple; i++)
                {
                    float zn = -0.5f + (i - 0.5f) * gap;
                    if (zn < -0.58f || zn > 0.49f) continue;
                    float x = ProfileX(zn, DeckY(zn)) - 0.13f;
                    low.Beam(new Vector3(side * x, DeckY(zn) - 0.02f, ZOf(zn)), new Vector3(side * (HalfWidth(zn) - 0.13f), Sheer(zn) + BulwarkRise - 0.04f, ZOf(zn)), 0.2f, 0.22f, Vector3.forward);
                }
            }

            // Stem: a deep cutwater sweeping up and forward to the bowsprit.
            Vector3 Stem(float t)
            {
                float y = Mathf.Lerp(Keel(1f) - 0.2f, Sheer(1f) + BulwarkRise + 0.12f, t);
                return new Vector3(0f, y, ZOf(1f) - 0.12f + 0.42f * t * t);
            }
            int stems = By(3, 5, 8);
            for (int i = 0; i < stems; i++)
                low.Beam(Stem(i / (float)stems), Stem((i + 1.15f) / stems), 0.34f, 0.5f, Vector3.forward);

            Transom(hull, low, paint);

            AddMesh("Hull", hull.Bake("Hull"), plankMat);
            AddMesh("Hull Below", low.Bake("Hull Below"), plankDarkMat);
            AddMesh("Bulwark", paint.Bake("Bulwark"), plankAccentMat);
            AddMesh("Wale", trim.Bake("Wale"), trimMat);
            AddMesh("Cap Rail", cap.Bake("Cap Rail"), woodLightMat);
            AddMesh("Deck", DeckMesh(), deckPlankMat);
        }

        /// <summary>The flat stern, planked across in the same strakes as the sides.</summary>
        void Transom(Shell hull, Shell low, Shell paint)
        {
            float z = ZOf(-1f);
            void Strip(Shell sh, float yt, float yb, int plank)
            {
                const int rows = 2;
                for (int r = 0; r < rows; r++)
                {
                    float y0 = Mathf.Lerp(yt, yb, r / (float)rows), y1 = Mathf.Lerp(yt, yb, (r + 1f) / rows);
                    float x0 = ProfileX(-1f, y0), x1 = ProfileX(-1f, y1);
                    float v0 = (plank + 0.95f - 0.9f * r / rows) / ToonTextures.PlankRows, v1 = (plank + 0.95f - 0.9f * (r + 1f) / rows) / ToonTextures.PlankRows;
                    const float k = 1f / ToonTextures.PlankTile;
                    sh.Quad(sh.Add(new Vector3(-x0, y0, z), new Vector2(-x0 * k, v0)), sh.Add(new Vector3(x0, y0, z), new Vector2(x0 * k, v0)),
                        sh.Add(new Vector3(x1, y1, z), new Vector2(x1 * k, v1)), sh.Add(new Vector3(-x1, y1, z), new Vector2(-x1 * k, v1)));
                }
            }
            Strip(paint, Sheer(-1f) + BulwarkRise, Sheer(-1f), 15);
            for (int i = 0; i < StrakeAt.Length - 1; i++)
                Strip(StrakeAt[i] >= 0.4f ? low : hull, YAt(-1f, StrakeAt[i]), YAt(-1f, StrakeAt[i + 1]), i);
        }

        const float DeckPlank = 0.4f;   // plank width on deck, metres

        static Vector2 DeckUV(float x, float z) => new Vector2(z / ToonTextures.PlankTile, (x / DeckPlank + 0.5f) / ToonTextures.PlankRows);

        Mesh DeckMesh()
        {
            int sections = By(12, 20, 32);
            var sh = new Shell();
            for (int s = 0; s <= sections; s++)
            {
                float zn = Mathf.Lerp(-0.99f, 0.97f, s / (float)sections), y = DeckY(zn), w = ProfileX(zn, y) * 0.99f, z = ZOf(zn);
                sh.Add(new Vector3(-w, y, z), DeckUV(-w, z));
                sh.Add(new Vector3(w, y, z), DeckUV(w, z));
            }
            for (int s = 0; s < sections; s++) { int l = s * 2; sh.Quad(l, l + 2, l + 3, l + 1); }
            return sh.Bake("Deck");
        }

        /// <summary>The planked top of a castle, y at its surface.</summary>
        void DeckPlate(string name, float w, float len, float y, float cz)
        {
            var sh = new Shell();
            float x = w * 0.5f, z0 = cz - len * 0.5f, z1 = cz + len * 0.5f;
            sh.Quad(sh.Add(new Vector3(-x, y, z0), DeckUV(-x, z0)), sh.Add(new Vector3(-x, y, z1), DeckUV(-x, z1)),
                sh.Add(new Vector3(x, y, z1), DeckUV(x, z1)), sh.Add(new Vector3(x, y, z0), DeckUV(x, z0)));
            AddMesh(name, sh.Bake(name), deckPlankMat);
        }

        // ---------- fittings ----------

        void BuildSternCarving(float castleW, float topY, float zA)
        {
            float z = ZOf(-1f), w = ProfileX(-1f, Sheer(-1f)) * 2f, top = Sheer(-1f) + BulwarkRise;
            Kit("SternGallery", new Vector3(0f, top + 0.05f, z), Quaternion.identity, new Vector3(w / 6f, Mathf.Clamp(top / 2.75f, 0.75f, 1.5f), 1f), "Stern Gallery");
            float rs = Mathf.Clamp(draft / 2.3f, 0.8f, 1.4f);
            Kit("Rudder", new Vector3(0f, 0.75f, z), Quaternion.identity, new Vector3(rs, (0.75f - Keel(-1f)) / 3.6f, rs), "Rudder");
            float cs = Mathf.Clamp(castleW / 8.5f, 0.7f, 1.6f);
            Kit("SternCrest", new Vector3(0f, topY + 0.1f, zA - 0.12f), Quaternion.identity, new Vector3(cs, cs, 1f), "Stern Crest");
        }

        void BuildAnchors()
        {
            const float zn = 0.8f;
            float s = Mathf.Clamp(length / 34f, 0.75f, 1.5f);
            float y = Sheer(zn) - 0.15f;
            foreach (float side in new[] { -1f, 1f })
            {
                // Lies along the flare of the bow.
                float dx = (ProfileX(zn + 0.03f, y) - ProfileX(zn - 0.03f, y)) / (ZOf(zn + 0.03f) - ZOf(zn - 0.03f));
                Kit("Anchor", new Vector3(side * (ProfileX(zn, y) + 0.24f), y, ZOf(zn)), Quaternion.LookRotation(new Vector3(side * dx, 0f, 1f)), Vector3.one * s, "Anchor");
            }
        }

        void BuildHatch()
        {
            // In whichever gap between masts the mortar leaves free.
            float zn = mastCount switch { 1 => 0.27f, 2 => -0.135f, 3 => 0.22f, _ => 0.335f };
            float half = ProfileX(zn, DeckY(zn));
            float s = Mathf.Clamp((half - 1.75f) / 1.2f, 0.55f, 1.3f);
            Kit("Hatch", new Vector3(0f, DeckY(zn), ZOf(zn)), Quaternion.identity, new Vector3(s, 1f, s), "Hatch");
        }

        // ---------- rigging ----------

        Shell ropes;

        void Rope(Vector3 a, Vector3 b) => Rope(a, b, 0.065f);

        /// <summary>All the lines go into one mesh: thin boxes, no shadows.</summary>
        void Rope(Vector3 a, Vector3 b, float w)
        {
            if ((b - a).sqrMagnitude < 1e-4f) return;
            ropes ??= new Shell();
            var f = (b - a).normalized;
            var up = Mathf.Abs(f.y) > 0.95f ? Vector3.right : Vector3.up;
            var r = Vector3.Cross(up, f).normalized * w * 0.5f;
            var u = Vector3.Cross(f, r).normalized * w * 0.5f;
            ropes.Face(a - r + u, b - r + u, b + r + u, a + r + u);
            ropes.Face(a + r - u, b + r - u, b - r - u, a - r - u);
            ropes.Face(a - r - u, b - r - u, b - r + u, a - r + u);
            ropes.Face(a + r + u, b + r + u, b + r - u, a + r - u);
        }

        void FinishRopes()
        {
            if (ropes == null) return;
            AddMesh("Rigging", ropes.Bake("Rigging"), ropeMat);
            root.Find("Rigging").GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ropes = null;
        }

        /// <summary>Three shrouds a side from the channels up to the top, with ratlines to climb.</summary>
        void Shrouds(float zn, Vector3 top)
        {
            // The channel sits between two gunports, the first pair abaft the mast.
            int guns = Mathf.Max(2, cannonsPerSide);
            float gap = 0.92f / (guns - 1), want = zn - 1.1f / (length * 0.5f);
            float znc = -0.5f + (Mathf.Round((want + 0.5f) / gap - 0.5f) + 0.5f) * gap;
            float zc = ZOf(znc);
            float y = Sheer(znc) - 0.02f;
            float slope = (ProfileX(znc + 0.03f, y) - ProfileX(znc - 0.03f, y)) / (ZOf(znc + 0.03f) - ZOf(znc - 0.03f));
            foreach (float s in new[] { -1f, 1f })
            {
                float x = ProfileX(znc, y);
                // The part faces +x; on the port side it is turned about, which only swaps its ends.
                var rot = Quaternion.LookRotation(new Vector3(s * slope, 0f, 1f)) * (s < 0f ? Quaternion.Euler(0f, 180f, 0f) : Quaternion.identity);
                var at = new Vector3(s * x, y, zc);
                Kit("Channel", at, rot, Vector3.one, "Channel");
                var feet = new Vector3[3];
                for (int k = 0; k < 3; k++)
                {
                    feet[k] = at + rot * new Vector3(0.26f, 0.7f, (k - 1) * 0.5f * s);
                    Rope(feet[k], top, 0.075f);
                }
                float len = (top - feet[1]).magnitude;
                for (float d = 0.7f; d < len * 0.86f; d += By(1.9f, 0.95f, 0.62f))
                {
                    float f = d / len;
                    Rope(Vector3.Lerp(feet[0], top, f), Vector3.Lerp(feet[2], top, f), 0.045f);
                }
            }
        }

        /// <summary>A swallow-tailed ensign with a ripple in it; the hoist is at +z.</summary>
        GameObject FlagObject(Vector3 at, Quaternion rot)
        {
            int n = By(5, 7, 10);
            const float w = 3f, h = 1.5f;
            var sh = new Shell();
            for (int i = 0; i <= n; i++)
            {
                float f = i / (float)n, z = 1.3f - f * w;
                float x = 0.2f * Mathf.Sin(f * 7.5f) * Mathf.Sqrt(f), droop = -0.18f * f * f;
                float notch = f > 0.72f ? (f - 0.72f) / 0.28f : 0f;
                float hh = h * 0.5f * (1f - 0.12f * f);
                sh.Add(new Vector3(x, droop + hh, z), Vector2.zero);
                sh.Add(new Vector3(x, droop + hh * notch * 0.5f, z), Vector2.zero);
                sh.Add(new Vector3(x, droop - hh * notch * 0.5f, z), Vector2.zero);
                sh.Add(new Vector3(x, droop - hh, z), Vector2.zero);
            }
            for (int i = 0; i < n; i++)
            {
                int a = i * 4;
                sh.Quad(a, a + 4, a + 5, a + 1);
                sh.Quad(a + 2, a + 6, a + 7, a + 3);
            }
            AddMesh("Flag", sh.Bake("Flag"), ShipMaterials.Lit(flagColor, 0.1f, true));
            var go = root.Find("Flag").gameObject;
            go.transform.localPosition = at;
            go.transform.localRotation = rot;
            return go;
        }
    }
}
