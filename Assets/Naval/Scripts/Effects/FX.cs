using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Naval
{
    /// <summary>Particle effects built in code (no assets needed): muzzle smoke, splashes, explosions, bow spray.</summary>
    public static class FX
    {
        static Texture2D softTex;
        static Material smokeMat, fireMat, lineMat;

        static Texture2D SoftTexture
        {
            get
            {
                if (softTex != null) return softTex;
                const int s = 64;
                softTex = new Texture2D(s, s, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "FX Soft" };
                var px = new Color[s * s];
                for (int y = 0; y < s; y++)
                    for (int x = 0; x < s; x++)
                    {
                        float dx = (x + 0.5f) / s * 2f - 1f, dy = (y + 0.5f) / s * 2f - 1f;
                        float a = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                        a = a * a * (3f - 2f * a);
                        px[y * s + x] = new Color(1f, 1f, 1f, a);
                    }
                softTex.SetPixels(px);
                softTex.Apply();
                return softTex;
            }
        }

        static Texture2D dropTex, foamTex, glintTex;
        static Material sprayMat, foamMat, glintMat;

        /// <summary>A loose cluster of droplets: a few hard-ish dots of different sizes in a soft haze.</summary>
        static Texture2D DropTexture
        {
            get
            {
                if (dropTex != null) return dropTex;
                const int s = 64;
                dropTex = new Texture2D(s, s, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, name = "FX Droplets" };
                var px = new Color[s * s];
                var rng = new System.Random(7);
                var dots = new Vector3[14];
                for (int i = 0; i < dots.Length; i++)
                {
                    float a = (float)rng.NextDouble() * Mathf.PI * 2f, r = Mathf.Sqrt((float)rng.NextDouble()) * 0.62f;
                    dots[i] = new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, Mathf.Lerp(0.05f, 0.17f, (float)rng.NextDouble()) * (1f - r * 0.6f));
                }
                for (int y = 0; y < s; y++)
                    for (int x = 0; x < s; x++)
                    {
                        float u = (x + 0.5f) / s * 2f - 1f, v = (y + 0.5f) / s * 2f - 1f;
                        float haze = Mathf.Clamp01(1f - Mathf.Sqrt(u * u + v * v)) * 0.28f;
                        float a = haze;
                        foreach (var d in dots)
                        {
                            float k = Mathf.Sqrt((u - d.x) * (u - d.x) + (v - d.y) * (v - d.y)) / d.z;
                            a = Mathf.Max(a, Mathf.Clamp01((1f - k) * 2.2f));
                        }
                        px[y * s + x] = new Color(1f, 1f, 1f, a);
                    }
                dropTex.SetPixels(px);
                dropTex.Apply(true);
                return dropTex;
            }
        }

        /// <summary>Lacy sea foam: a ragged blob of bubbles with holes, like the white water behind a hull.</summary>
        static Texture2D FoamTexture
        {
            get
            {
                if (foamTex != null) return foamTex;
                const int s = 128;
                foamTex = new Texture2D(s, s, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, name = "FX Foam" };
                var px = new Color[s * s];
                for (int y = 0; y < s; y++)
                    for (int x = 0; x < s; x++)
                    {
                        float u = (x + 0.5f) / s, v = (y + 0.5f) / s;
                        float dx = u * 2f - 1f, dy = v * 2f - 1f;
                        float r = Mathf.Sqrt(dx * dx + dy * dy);
                        // Ridged noise makes the lace; a second octave breaks it into bubbles.
                        float n1 = 1f - Mathf.Abs(Mathf.PerlinNoise(u * 6f + 3.1f, v * 6f + 1.7f) * 2f - 1f);
                        float n2 = Mathf.PerlinNoise(u * 19f + 8.3f, v * 19f + 4.4f);
                        float lace = Mathf.Clamp01((n1 * n1 * 1.25f + n2 * 0.45f) - 0.55f) * 2.2f;
                        float edge = Mathf.Clamp01((1f - r) * 2.2f) * Mathf.Clamp01(1.05f - r + Mathf.PerlinNoise(u * 4f, v * 4f) * 0.4f);
                        float a = Mathf.Clamp01(lace * edge + Mathf.Clamp01(0.35f - r) * 0.8f * n2);
                        px[y * s + x] = new Color(1f, 1f, 1f, a);
                    }
                foamTex.SetPixels(px);
                foamTex.Apply(true);
                return foamTex;
            }
        }

        /// <summary>A four-point star glint, for gold and sparkles.</summary>
        static Texture2D GlintTexture
        {
            get
            {
                if (glintTex != null) return glintTex;
                const int s = 64;
                glintTex = new Texture2D(s, s, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, name = "FX Glint" };
                var px = new Color[s * s];
                for (int y = 0; y < s; y++)
                    for (int x = 0; x < s; x++)
                    {
                        float dx = Mathf.Abs((x + 0.5f) / s * 2f - 1f), dy = Mathf.Abs((y + 0.5f) / s * 2f - 1f);
                        float core = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy) * 2.6f);
                        float rays = Mathf.Clamp01(1f - dx * 12f) * Mathf.Clamp01(1f - dy) + Mathf.Clamp01(1f - dy * 12f) * Mathf.Clamp01(1f - dx);
                        float a = Mathf.Clamp01(core * core + rays * 0.9f);
                        px[y * s + x] = new Color(1f, 1f, 1f, a);
                    }
                glintTex.SetPixels(px);
                glintTex.Apply(true);
                return glintTex;
            }
        }

        static Material Textured(bool additive, Texture2D tex, string name)
        {
            var m = MakeMaterial(additive);
            m.name = name;
            m.SetTexture("_BaseMap", tex);
            m.mainTexture = tex;
            return m;
        }

        public static Material SprayMaterial => sprayMat != null ? sprayMat : sprayMat = Textured(false, DropTexture, "FX Spray");
        public static Material FoamMaterial => foamMat != null ? foamMat : foamMat = Textured(false, FoamTexture, "FX Foam");
        public static Material GlintMaterial => glintMat != null ? glintMat : glintMat = Textured(true, GlintTexture, "FX Glint");

        static Texture2D fogTex;
        static Material fogMat;

        /// <summary>A billowy puff: soft round falloff broken up by layered noise.</summary>
        static Texture2D FogTexture
        {
            get
            {
                if (fogTex != null) return fogTex;
                const int s = 128;
                fogTex = new Texture2D(s, s, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, name = "FX Fog" };
                var px = new Color[s * s];
                for (int y = 0; y < s; y++)
                    for (int x = 0; x < s; x++)
                    {
                        float u = (x + 0.5f) / s, v = (y + 0.5f) / s;
                        float dx = u * 2f - 1f, dy = v * 2f - 1f;
                        float n = 0f, amp = 0.5f, f = 3f;
                        for (int o = 0; o < 4; o++, amp *= 0.5f, f *= 2.1f) n += Mathf.PerlinNoise(u * f + 17.3f * o, v * f + 5.1f * o) * amp;
                        float r = Mathf.Sqrt(dx * dx + dy * dy * 1.6f);
                        float a = Mathf.Clamp01(1f - r) * Mathf.Clamp01(n * 1.9f - 0.35f);
                        a = a * a * (3f - 2f * a);
                        px[y * s + x] = new Color(1f, 1f, 1f, a);
                    }
                fogTex.SetPixels(px);
                fogTex.Apply(true);
                return fogTex;
            }
        }

        /// <summary>Alpha-blended fog puffs that fade where they meet the sea and as the camera nears them.</summary>
        public static Material FogMaterial
        {
            get
            {
                if (fogMat != null) return fogMat;
                fogMat = MakeMaterial(false);
                fogMat.name = "FX Fog Bank";
                fogMat.SetTexture("_BaseMap", FogTexture);
                fogMat.mainTexture = FogTexture;
                fogMat.EnableKeyword("_SOFTPARTICLES_ON");
                fogMat.EnableKeyword("_FADING_ON");
                fogMat.SetFloat("_SoftParticlesEnabled", 1f);
                fogMat.SetFloat("_CameraFadingEnabled", 1f);
                fogMat.SetVector("_SoftParticleFadeParams", new Vector4(0f, 1f / 14f, 0f, 0f));
                fogMat.SetVector("_CameraFadeParams", new Vector4(8f, 1f / 40f, 0f, 0f));
                return fogMat;
            }
        }

        static Material MakeMaterial(bool additive, bool textured = true)
        {
            var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (shader == null) shader = Shader.Find("Sprites/Default");
            var m = new Material(shader) { name = additive ? "FX Fire" : "FX Smoke" };
            var tex = textured ? SoftTexture : Texture2D.whiteTexture;
            m.SetTexture("_BaseMap", tex);
            m.mainTexture = tex;
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", additive ? 2f : 0f);
            m.SetOverrideTag("RenderType", "Transparent");
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", additive ? (float)BlendMode.One : (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)RenderQueue.Transparent;
            return m;
        }

        public static Material SmokeMaterial => ArtStyle.Realistic ? RealSmoke : smokeMat != null ? smokeMat : smokeMat = MakeMaterial(false);
        public static Material FireMaterial => ArtStyle.Realistic ? RealFire : fireMat != null ? fireMat : fireMat = MakeMaterial(true);

        // ---------- realistic look (ArtStyle) ----------

        static Texture2D billowTex, flameTex;
        static Material realSmokeMat, realFireMat;

        /// <summary>
        /// A cauliflower puff of smoke: overlapping lumps broken by noise, lit from above in the
        /// texture itself (bright crowns, shaded undersides), since particles here are unlit.
        /// </summary>
        static Texture2D BillowTexture
        {
            get
            {
                if (billowTex != null) return billowTex;
                const int s = 128;
                billowTex = new Texture2D(s, s, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, name = "FX Billow" };
                var px = new Color[s * s];
                var rng = new System.Random(11);
                var lumps = new Vector3[9];
                for (int i = 0; i < lumps.Length; i++)
                {
                    float a = (float)rng.NextDouble() * Mathf.PI * 2f, r = Mathf.Sqrt((float)rng.NextDouble()) * 0.38f;
                    lumps[i] = new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, Mathf.Lerp(0.3f, 0.5f, (float)rng.NextDouble()));
                }
                for (int y = 0; y < s; y++)
                    for (int x = 0; x < s; x++)
                    {
                        float u = (x + 0.5f) / s * 2f - 1f, v = (y + 0.5f) / s * 2f - 1f;
                        float d = 0f, top = 0f;
                        foreach (var l in lumps)
                        {
                            float k = 1f - Mathf.Sqrt((u - l.x) * (u - l.x) + (v - l.y) * (v - l.y)) / l.z;
                            if (k <= 0f) continue;
                            d = Mathf.Max(d, k);
                            // How far up this lump's dome the pixel sits: its crown catches the light.
                            top = Mathf.Max(top, k * Mathf.Clamp01((v - l.y) / l.z * 0.5f + 0.5f));
                        }
                        float n = 0f, amp = 0.5f, f = 4f;
                        for (int o = 0; o < 4; o++, amp *= 0.5f, f *= 2.2f) n += Mathf.PerlinNoise(x / (float)s * f + 31.7f * o, y / (float)s * f + 9.3f * o) * amp;
                        float a = Mathf.Clamp01(d * 1.6f) * Mathf.Clamp01(n * 1.8f - 0.25f);
                        a = a * a * (3f - 2f * a);
                        float shade = Mathf.Lerp(0.58f, 1f, Mathf.Clamp01(top * 1.6f + (v + 1f) * 0.2f)) * Mathf.Lerp(0.85f, 1.05f, n);
                        px[y * s + x] = new Color(shade, shade, shade * 0.98f, a);
                    }
                billowTex.SetPixels(px);
                billowTex.Apply(true);
                return billowTex;
            }
        }

        /// <summary>Flame: a hot core that tears into tongues of fire at its edges.</summary>
        static Texture2D FlameTexture
        {
            get
            {
                if (flameTex != null) return flameTex;
                const int s = 64;
                flameTex = new Texture2D(s, s, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, name = "FX Flame" };
                var px = new Color[s * s];
                for (int y = 0; y < s; y++)
                    for (int x = 0; x < s; x++)
                    {
                        float u = (x + 0.5f) / s * 2f - 1f, v = (y + 0.5f) / s * 2f - 1f;
                        float n = Mathf.PerlinNoise(x * 0.11f + 3.3f, y * 0.07f + 1.1f) * 0.65f + Mathf.PerlinNoise(x * 0.27f, y * 0.21f + 7.7f) * 0.35f;
                        float r = Mathf.Sqrt(u * u + v * v * 0.7f) + (n - 0.5f) * 0.7f;
                        float a = Mathf.Clamp01(1f - r);
                        a = a * a;
                        float hot = Mathf.Clamp01(1f - r * 1.8f);
                        px[y * s + x] = new Color(1f, Mathf.Lerp(0.75f, 1f, hot), Mathf.Lerp(0.55f, 1f, hot), a);
                    }
                flameTex.SetPixels(px);
                flameTex.Apply(true);
                return flameTex;
            }
        }

        static Material RealSmoke
        {
            get
            {
                if (realSmokeMat != null) return realSmokeMat;
                realSmokeMat = Textured(false, BillowTexture, "FX Smoke Realistic");
                realSmokeMat.EnableKeyword("_SOFTPARTICLES_ON");
                realSmokeMat.SetFloat("_SoftParticlesEnabled", 1f);
                realSmokeMat.SetVector("_SoftParticleFadeParams", new Vector4(0f, 1f / 1.5f, 0f, 0f));
                return realSmokeMat;
            }
        }

        static Material RealFire => realFireMat != null ? realFireMat : realFireMat = Textured(true, FlameTexture, "FX Fire Realistic");

        /// <summary>Realistic smoke is unlit, so it takes the light of the hour: dim at night, grey in storms.</summary>
        static Color Daylit(Color c)
        {
            Color f = RenderSettings.fogColor;
            float k = Mathf.Clamp((f.r * 0.3f + f.g * 0.59f + f.b * 0.11f) / 0.72f, 0.2f, 1.05f);
            return new Color(c.r * k, c.g * k, c.b * k, c.a);
        }
        /// <summary>Flat, untextured alpha-blended material for aim lines (colour comes from the LineRenderer).</summary>
        public static Material LineMaterial
        {
            get
            {
                if (lineMat != null) return lineMat;
                var s = Shader.Find("Naval/AimLine");
                lineMat = s != null ? new Material(s) { name = "Aim Line" } : MakeMaterial(false, false);
                return lineMat;
            }
        }

        struct Burst
        {
            public int count;
            public Vector2 life, speed, size;
            public Color c0, c1;
            public float gravity, coneAngle, radius, drag;
            public float startScale;   // size-over-life starts at this fraction
            public bool sphere;
            public float stretch;      // > 0: stretched along velocity (droplets)
            public bool flat;          // lies on the sea
            public float endScale;     // size-over-life ends at this (0 means 1)
            public float spin;         // degrees per second, random sign
            public bool cosmetic;      // skipped when the screen is already busy
        }

        // How many one-shot effects are alive, so big fights don't pile up hundreds of particle systems.
        const int Budget = 140;
        static readonly List<float> live = new();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetBudget() => live.Clear();

        static bool Busy()
        {
            float now = Time.time;
            live.RemoveAll(t => t <= now);
            return live.Count >= Budget;
        }

        static GameObject Emit(string name, Vector3 pos, Quaternion rot, Material mat, Burst b)
        {
            if (b.cosmetic && Busy()) return null;
            live.Add(Time.time + b.life.y);
            if (ArtStyle.Realistic && mat == RealSmoke) { b.c0 = Daylit(b.c0); b.c1 = Daylit(b.c1); }
            var go = new GameObject(name);
            go.transform.SetPositionAndRotation(pos, rot);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.duration = 0.2f;
            main.loop = false;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(b.life.x, b.life.y);
            main.startSpeed = new ParticleSystem.MinMaxCurve(b.speed.x, b.speed.y);
            main.startSize = new ParticleSystem.MinMaxCurve(b.size.x, b.size.y);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new ParticleSystem.MinMaxGradient(b.c0, b.c1);
            main.gravityModifier = b.gravity;
            main.maxParticles = b.count + 4;

            var em = ps.emission;
            em.rateOverTime = 0f;
            em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)b.count) });

            var shape = ps.shape;
            shape.enabled = true;
            if (b.sphere)
            {
                shape.shapeType = ParticleSystemShapeType.Sphere;
                shape.radius = Mathf.Max(0.01f, b.radius);
            }
            else
            {
                shape.shapeType = ParticleSystemShapeType.Cone;
                shape.angle = b.coneAngle;
                shape.radius = Mathf.Max(0.01f, b.radius);
            }

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.6f, 0.4f), new GradientAlphaKey(0f, 1f) });
            col.color = g;

            var sol = ps.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, b.startScale, 1f, b.endScale > 0f ? b.endScale : 1f));
            if (b.spin > 0f)
            {
                var rol = ps.rotationOverLifetime;
                rol.enabled = true;
                rol.z = new ParticleSystem.MinMaxCurve(-b.spin * Mathf.Deg2Rad, b.spin * Mathf.Deg2Rad);
            }

            if (b.drag > 0f)
            {
                var lv = ps.limitVelocityOverLifetime;
                lv.enabled = true;
                lv.drag = b.drag;
                lv.multiplyDragByParticleSize = false;
                lv.multiplyDragByParticleVelocity = false;
            }

            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat;
            r.renderMode = b.stretch > 0f ? ParticleSystemRenderMode.Stretch
                : b.flat ? ParticleSystemRenderMode.HorizontalBillboard : ParticleSystemRenderMode.Billboard;
            if (b.stretch > 0f) { r.velocityScale = b.stretch; r.lengthScale = 1.4f; }
            r.shadowCastingMode = ShadowCastingMode.Off;

            ps.Play();
            Object.Destroy(go, b.life.y + 0.5f);
            return go;
        }

        static Quaternion Facing(Vector3 dir) => Quaternion.LookRotation(dir.sqrMagnitude > 1e-6f ? dir : Vector3.up);

        static AssetLibrary Lib => AssetLibrary.I;

        /// <summary>Spawn an imported effect prefab, scaled, and clean it up when it's done.</summary>
        static GameObject Spawn(GameObject prefab, Vector3 pos, Quaternion rot, float scale, Transform parent = null)
        {
            if (prefab == null) return null;
            var go = parent ? Object.Instantiate(prefab, parent) : Object.Instantiate(prefab);
            go.transform.SetPositionAndRotation(pos, rot);
            go.transform.localScale = prefab.transform.localScale * scale;
            float life = 0f;
            bool loops = false;
            foreach (var ps in go.GetComponentsInChildren<ParticleSystem>(true))
            {
                var main = ps.main;
                main.scalingMode = ParticleSystemScalingMode.Hierarchy;
                loops |= main.loop;
                life = Mathf.Max(life, main.duration + main.startLifetime.constantMax);
            }
            // Effects bring their own sounds sometimes: keep them positional and quiet.
            foreach (var a in go.GetComponentsInChildren<AudioSource>(true))
            {
                a.spatialBlend = 1f;
                a.volume *= 0.5f;
                a.rolloffMode = AudioRolloffMode.Linear;
                a.minDistance = 8f;
                a.maxDistance = 120f;
            }
            if (!loops) Object.Destroy(go, Mathf.Max(1f, life) + 0.5f);
            return go;
        }

        /// <summary>Any gun fired somewhere (position, direction): captains react to their own broadsides.</summary>
        public static event System.Action<Vector3, Vector3> Fired;

        public static void MuzzleFlash(Vector3 pos, Vector3 dir, float scale = 1f)
        {
            Fired?.Invoke(pos, dir);
            Spawn(Lib ? Lib.muzzle : null, pos, Facing(dir), 0.45f * scale);
            Emit("Muzzle Flash", pos, Facing(dir), FireMaterial, new Burst
            {
                count = 8, life = new Vector2(0.06f, 0.14f), speed = new Vector2(2f, 9f) * scale, size = new Vector2(1.4f, 2.6f) * scale,
                c0 = new Color(1f, 0.75f, 0.35f), c1 = new Color(1f, 0.5f, 0.15f), coneAngle = 10f, radius = 0.1f, startScale = 0.6f
            });
            if (ArtStyle.Realistic)
            {
                // Black powder: a thick white-grey bank that rolls out of the muzzle and hangs in the air.
                Emit("Muzzle Smoke", pos, Facing(dir), SmokeMaterial, new Burst
                {
                    count = Mathf.RoundToInt(30 * Mathf.Max(0.3f, scale)), life = new Vector2(5f, 9f), speed = new Vector2(3f, 18f) * scale,
                    size = new Vector2(3f, 6.5f) * scale, c0 = new Color(0.92f, 0.91f, 0.88f, 0.75f), c1 = new Color(0.7f, 0.7f, 0.68f, 0.6f),
                    gravity = -0.015f, coneAngle = 18f, radius = 0.25f, drag = 3f, startScale = 0.25f, endScale = 1.6f, spin = 12f
                });
                Sfx.Play(scale < 0.6f ? Sfx.Kind.Swivel : Sfx.Kind.Cannon, pos, Mathf.Clamp01(0.55f + scale * 0.45f));
                return;
            }
            Emit("Muzzle Smoke", pos, Facing(dir), SmokeMaterial, new Burst
            {
                count = Mathf.RoundToInt(22 * Mathf.Max(0.3f, scale)), life = new Vector2(2.5f, 4.5f), speed = new Vector2(4f, 16f) * scale,
                size = new Vector2(2.5f, 5f) * scale, c0 = new Color(0.82f, 0.82f, 0.8f, 0.65f), c1 = new Color(0.65f, 0.65f, 0.63f, 0.55f),
                gravity = -0.02f, coneAngle = 14f, radius = 0.2f, drag = 2.5f, startScale = 0.3f
            });
            Sfx.Play(scale < 0.6f ? Sfx.Kind.Swivel : Sfx.Kind.Cannon, pos, Mathf.Clamp01(0.55f + scale * 0.45f));
        }

        /// <summary>A splash with no sound at all.</summary>
        public static void SplashSilent(Vector3 pos, float scale = 1f) => SplashFx(pos, scale);

        /// <param name="quiet">Gentle splashes (dolphins, crates): a soft sound, and no big plume.</param>
        public static void Splash(Vector3 pos, float scale = 1f, bool quiet = false)
        {
            SplashFx(pos, quiet ? scale * 0.7f : scale);
            if (quiet) Sfx.Play(Sfx.Kind.SoftSplash, pos, Mathf.Clamp01(0.25f + scale * 0.2f));
            else Sfx.Play(Sfx.Kind.Splash, pos, Mathf.Clamp01(0.4f + scale * 0.3f));
        }

        /// <summary>
        /// Water thrown up by something hitting the sea: a crown of droplets, a broken column of spray,
        /// a drifting mist, and a ring of foam left on the surface.
        /// </summary>
        static void SplashFx(Vector3 pos, float scale)
        {
            float k = Mathf.Max(0.3f, scale), root = Mathf.Sqrt(k);
            var up = Facing(Vector3.up);
            Emit("Splash Crown", pos, up, SmokeMaterial, new Burst
            {
                count = Mathf.RoundToInt(30 * k), life = new Vector2(0.6f, 1.25f), speed = new Vector2(5f, 12f) * root,
                size = new Vector2(0.14f, 0.34f) * k, c0 = new Color(1f, 1f, 1f, 1f), c1 = new Color(0.84f, 0.93f, 0.97f, 0.9f),
                gravity = 1.7f, coneAngle = 30f, radius = 0.35f * k, startScale = 1f, stretch = 0.08f
            });
            Emit("Splash Column", pos, up, SprayMaterial, new Burst
            {
                count = Mathf.RoundToInt(14 * k), life = new Vector2(0.8f, 1.5f), speed = new Vector2(6f, 13f) * root,
                size = new Vector2(0.9f, 2f) * k, c0 = new Color(1f, 1f, 1f, 0.95f), c1 = new Color(0.86f, 0.94f, 0.98f, 0.85f),
                gravity = 1.3f, coneAngle = 9f, radius = 0.3f * k, startScale = 0.5f, endScale = 1.3f, spin = 90f
            });
            Emit("Splash Mist", pos + Vector3.up * 0.5f, up, SmokeMaterial, new Burst
            {
                count = Mathf.RoundToInt(6 * k), life = new Vector2(1.6f, 2.8f), speed = new Vector2(1f, 3.5f) * k,
                size = new Vector2(2.4f, 4.4f) * k, c0 = new Color(1f, 1f, 1f, 0.32f), c1 = new Color(0.9f, 0.95f, 1f, 0.22f),
                gravity = -0.02f, coneAngle = 60f, radius = 0.5f * k, drag = 1.5f, startScale = 0.4f, endScale = 1.2f, cosmetic = true
            });
            FoamPatch(pos, 2.4f * k, Mathf.Clamp(Mathf.RoundToInt(2 + k), 2, 5), new Vector2(3f, 5f));
        }

        /// <summary>White water left on the surface, riding the waves while it fades.</summary>
        public static void FoamPatch(Vector3 pos, float size, int count, Vector2 life)
        {
            pos.y = OceanWaves.HeightAt(pos) + 0.12f;
            var go = Emit("Foam", pos, Quaternion.identity, FoamMaterial, new Burst
            {
                count = count, life = life, speed = new Vector2(0.2f, 0.9f), size = new Vector2(size * 0.8f, size * 1.2f),
                c0 = new Color(1f, 1f, 1f, 0.9f), c1 = new Color(0.88f, 0.95f, 0.98f, 0.75f),
                sphere = true, radius = size * 0.2f, startScale = 0.3f, endScale = 1.5f, spin = 15f, flat = true, drag = 0.5f, cosmetic = true
            });
            if (go) go.AddComponent<SurfaceParticles>();
        }

        /// <summary>Gold glints rising around a ship that just levelled up, and a warm flash on the water.</summary>
        public static void LevelUp(Transform ship, float radius, bool sound = true)
        {
            var p = ship.position + Vector3.up * 2f;
            var glints = Emit("Level Up Glints", p, Facing(Vector3.up), GlintMaterial, new Burst
            {
                count = 46, life = new Vector2(1.1f, 2.2f), speed = new Vector2(1.5f, 5.5f), size = new Vector2(0.5f, 1.3f),
                c0 = new Color(1f, 0.85f, 0.4f, 1f), c1 = new Color(1f, 0.65f, 0.25f, 0.9f),
                gravity = -0.25f, coneAngle = 25f, radius = radius, startScale = 1f, endScale = 0.2f, spin = 180f
            });
            glints.transform.SetParent(ship, true);
            SetLocal(glints);
            var flash = Emit("Level Up Flash", new Vector3(p.x, OceanWaves.HeightAt(p) + 0.3f, p.z), Quaternion.identity, FireMaterial, new Burst
            {
                count = 2, life = new Vector2(0.7f, 0.9f), speed = Vector2.zero, size = new Vector2(radius * 3.2f, radius * 3.6f),
                c0 = new Color(1f, 0.78f, 0.35f, 0.55f), c1 = new Color(1f, 0.7f, 0.3f, 0.45f),
                sphere = true, radius = 0.1f, startScale = 0.2f, endScale = 1.2f, flat = true
            });
            flash.transform.SetParent(ship, true);
            SetLocal(flash);
            if (sound) Sfx.Play(Sfx.Kind.LevelUp, p, 0.9f);
        }

        static void SetLocal(GameObject go)
        {
            var ps = go.GetComponent<ParticleSystem>();
            var main = ps.main;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
        }

        /// <summary>A small burst of gold glints (loot pulled aboard).</summary>
        public static void Sparkle(Vector3 pos, float scale = 1f)
        {
            Emit("Sparkle", pos, Facing(Vector3.up), GlintMaterial, new Burst
            {
                count = Mathf.RoundToInt(14 * scale), life = new Vector2(0.5f, 1f), speed = new Vector2(2f, 6f) * scale,
                size = new Vector2(0.4f, 0.9f) * scale, c0 = new Color(1f, 0.88f, 0.45f), c1 = new Color(1f, 0.7f, 0.3f),
                gravity = 0.6f, coneAngle = 45f, radius = 0.3f, startScale = 1f, endScale = 0.1f, spin = 240f
            });
        }

        /// <summary>A ship going down: a boil of foam over the wreck and planks floating free.</summary>
        public static void ShipSinks(Vector3 pos, float length, float beam)
        {
            float k = Mathf.Clamp(length / 30f, 0.5f, 1.6f);
            SplashFx(pos, 1.8f * k);
            FoamPatch(pos, beam * 1.1f, Mathf.RoundToInt(6 * k), new Vector2(6f, 9f));

            pos.y = OceanWaves.HeightAt(pos) + 0.2f;
            var go = new GameObject("Wreckage");
            go.transform.position = pos;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.duration = 0.2f;
            main.loop = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(12f, 18f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.5f, 2.5f);
            main.startSize3D = true;
            main.startSizeX = new ParticleSystem.MinMaxCurve(0.35f, 0.7f);
            main.startSizeY = new ParticleSystem.MinMaxCurve(1.8f, 4f);
            main.startSizeZ = 1f;
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.42f, 0.28f, 0.16f), new Color(0.3f, 0.2f, 0.12f));
            main.maxParticles = 40;
            var em = ps.emission;
            em.rateOverTime = 0f;
            em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)Mathf.RoundToInt(18 * k)) });
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = length * 0.3f;
            var rol = ps.rotationOverLifetime;
            rol.enabled = true;
            rol.z = new ParticleSystem.MinMaxCurve(-0.3f, 0.3f);
            var lv = ps.limitVelocityOverLifetime;
            lv.enabled = true;
            lv.drag = 0.4f;
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.8f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.HorizontalBillboard;
            r.sharedMaterial = TrailMaterial;
            r.shadowCastingMode = ShadowCastingMode.Off;
            go.AddComponent<SurfaceParticles>().offset = 0.25f;
            ps.Play();
            Object.Destroy(go, 19f);
            Sfx.Play(Sfx.Kind.Sink, pos, 1f);
        }

        /// <summary>A whale's blow: a tall, misty column that drifts away.</summary>
        public static void Spout(Vector3 pos, float scale = 1f)
        {
            Emit("Spout", pos, Facing(Vector3.up), SmokeMaterial, new Burst
            {
                count = Mathf.RoundToInt(40 * scale), life = new Vector2(1.2f, 2.2f), speed = new Vector2(7f, 12f) * scale,
                size = new Vector2(0.8f, 2f) * scale, c0 = new Color(1f, 1f, 1f, 0.7f), c1 = new Color(0.85f, 0.92f, 0.96f, 0.5f),
                gravity = 0.35f, coneAngle = 7f, radius = 0.3f * scale, drag = 0.8f, startScale = 0.5f
            });
        }

        public static void Explosion(Vector3 pos, float scale = 1f)
        {
            if (Lib && Lib.explosion)
            {
                Spawn(Lib.explosion, pos, Quaternion.identity, 0.6f * scale);
                Emit("Blast Smoke", pos, Facing(Vector3.up), SmokeMaterial, new Burst
                {
                    count = Mathf.RoundToInt(10 * Mathf.Max(0.4f, scale)), life = new Vector2(3f, 5f), speed = new Vector2(1f, 4f) * scale,
                    size = new Vector2(3f, 6f) * scale, c0 = new Color(0.25f, 0.23f, 0.22f, 0.6f), c1 = new Color(0.4f, 0.38f, 0.36f, 0.5f),
                    gravity = -0.05f, coneAngle = 40f, radius = 0.6f * scale, drag = 1f, startScale = 0.3f
                });
                Splinters(pos, Vector3.up, scale);
                Sfx.Play(Sfx.Kind.Explosion, pos, Mathf.Clamp01(0.5f + scale * 0.3f));
                return;
            }
            Emit("Blast", pos, Quaternion.identity, FireMaterial, new Burst
            {
                count = Mathf.RoundToInt(14 * Mathf.Max(0.4f, scale)), life = new Vector2(0.2f, 0.5f), speed = new Vector2(3f, 10f) * scale,
                size = new Vector2(2f, 4f) * scale, c0 = new Color(1f, 0.7f, 0.3f), c1 = new Color(1f, 0.35f, 0.1f),
                radius = 0.5f * scale, sphere = true, startScale = 0.5f
            });
            Emit("Blast Smoke", pos, Facing(Vector3.up), SmokeMaterial, new Burst
            {
                count = Mathf.RoundToInt(14 * Mathf.Max(0.4f, scale)), life = new Vector2(3f, 5f), speed = new Vector2(1f, 5f) * scale,
                size = new Vector2(3f, 6f) * scale, c0 = new Color(0.25f, 0.23f, 0.22f, 0.7f), c1 = new Color(0.4f, 0.38f, 0.36f, 0.6f),
                gravity = -0.05f, coneAngle = 40f, radius = 0.6f * scale, drag = 1f, startScale = 0.3f
            });
            Splinters(pos, Vector3.up, scale);
            Sfx.Play(Sfx.Kind.Explosion, pos, Mathf.Clamp01(0.5f + scale * 0.3f));
        }

        public static void Splinters(Vector3 pos, Vector3 normal, float scale = 1f)
        {
            Spawn(Lib ? Lib.hitSmoke : null, pos, Facing(normal), 0.8f * scale);
            Emit("Splinters", pos, Facing(normal), SmokeMaterial, new Burst
            {
                count = Mathf.RoundToInt(22 * Mathf.Max(0.3f, scale)), life = new Vector2(0.8f, 1.8f), speed = new Vector2(5f, 15f) * scale,
                size = new Vector2(0.18f, 0.5f) * scale, c0 = new Color(0.35f, 0.22f, 0.12f, 1f), c1 = new Color(0.55f, 0.4f, 0.25f, 1f),
                gravity = 1.2f, coneAngle = 50f, radius = 0.2f, startScale = 1f
            });
            Sfx.Play(Sfx.Kind.Wood, pos, 0.6f * Mathf.Clamp01(scale + 0.3f));
        }

        /// <summary>Thin streaks of wind blowing forward past the sails. Caller drives emission and fits the box shape.</summary>
        static Material trailMat;
        /// <summary>Flat alpha-blended material for ribbon trails (colour from the trail).</summary>
        public static Material TrailMaterial => trailMat != null ? trailMat : trailMat = MakeMaterial(false, false);

        /// <summary>
        /// Wind as curling ribbons: each gust of air is an invisible particle trailing a tapered
        /// ribbon. It blows astern-to-ahead and swings on a sine path with a little noise, so the
        /// ribbons sweep in S-curves and curls. Tint it through colorOverLifetime / colorOverTrail.
        /// </summary>
        public static ParticleSystem CreateWindStreaks(Transform parent, float width = 0.16f)
        {
            var go = new GameObject("Wind Streaks");
            go.transform.SetParent(parent, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.9f, 1.4f);
            main.startSpeed = 0f;
            main.startSize = 0.001f; // the head is invisible: only the ribbon shows
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 1f, 1f, 0.8f), new Color(0.85f, 0.95f, 1f, 0.6f));
            main.maxParticles = 220;
            var em = ps.emission;
            em.rateOverTime = 0f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(18f, 14f, 20f);

            // Forward, with a sideways swing and a smaller up/down swing a quarter turn behind:
            // together they draw S-curves and loose spirals. Random between a curve and its mirror,
            // so neighbouring ribbons swing opposite ways.
            AnimationCurve Wave(float sign, float phase)
            {
                var c = new AnimationCurve();
                for (int i = 0; i <= 8; i++)
                {
                    float t = i / 8f;
                    c.AddKey(t, sign * Mathf.Sin((t * 1.6f + phase) * Mathf.PI * 2f));
                }
                return c;
            }
            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.Local;
            vel.x = new ParticleSystem.MinMaxCurve(9f, Wave(1f, 0f), Wave(-1f, 0f));
            vel.y = new ParticleSystem.MinMaxCurve(4f, Wave(1f, 0.25f), Wave(-1f, 0.25f));
            vel.z = new ParticleSystem.MinMaxCurve(30f, AnimationCurve.Constant(0f, 1f, 0.85f), AnimationCurve.Constant(0f, 1f, 1.15f));

            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 1.4f;
            noise.frequency = 0.45f;
            noise.scrollSpeed = 0.6f;
            noise.damping = true;
            noise.quality = ParticleSystemNoiseQuality.Medium;

            var col = ps.colorOverLifetime;
            col.enabled = true;
            col.color = WindGradient(Color.white);

            var trails = ps.trails;
            trails.enabled = true;
            trails.mode = ParticleSystemTrailMode.PerParticle;
            trails.ratio = 1f;
            trails.lifetime = new ParticleSystem.MinMaxCurve(0.35f);
            trails.minVertexDistance = 0.35f;
            trails.dieWithParticles = true;
            trails.sizeAffectsWidth = false;
            trails.inheritParticleColor = true;
            trails.widthOverTrail = new ParticleSystem.MinMaxCurve(width, new AnimationCurve(
                new Keyframe(0f, 0f), new Keyframe(0.25f, 1f), new Keyframe(0.7f, 0.8f), new Keyframe(1f, 0f)));
            trails.colorOverTrail = TrailGradient(Color.white);

            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = SmokeMaterial;
            r.trailMaterial = TrailMaterial;
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.shadowCastingMode = ShadowCastingMode.Off;
            ps.Play();
            return ps;
        }

        /// <summary>Fade in, hold, fade out, in <paramref name="c"/>.</summary>
        public static Gradient WindGradient(Color c)
        {
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(c, 0f), new GradientColorKey(c, 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(1f, 0.7f), new GradientAlphaKey(0f, 1f) });
            return g;
        }

        /// <summary>Ribbon colour from head (0) to tail (1): solid head, fading tail.</summary>
        public static Gradient TrailGradient(Color c)
        {
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(c, 0f), new GradientColorKey(c, 1f) },
                      new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
            return g;
        }

        /// <summary>Looping flames with smoke, parented to <paramref name="parent"/>. Stop or destroy it to put it out.</summary>
        public static ParticleSystem CreateFire(Transform parent, Vector3 localPos, float scale = 1f)
        {
            if (Lib && Lib.fire)
            {
                var fx = Spawn(Lib.fire, parent.TransformPoint(localPos), Quaternion.identity, 1.6f * scale, parent);
                // Callers stop the fire through one ParticleSystem; give the root one that leads the rest.
                var root = fx.GetComponent<ParticleSystem>();
                if (root == null)
                {
                    root = fx.AddComponent<ParticleSystem>();
                    root.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                    var rootEm = root.emission; rootEm.enabled = false;
                    var rr = fx.GetComponent<ParticleSystemRenderer>(); if (rr) rr.enabled = false;
                    var m = root.main; m.loop = true;
                    root.Play(true);
                }
                if (ArtStyle.Realistic) SmokeColumn(root.transform, scale);
                return root;
            }
            var go = new GameObject("Fire");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.rotation = Quaternion.LookRotation(Vector3.up);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.5f, 1.1f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(2f * scale, 4.5f * scale);
            main.startSize = new ParticleSystem.MinMaxCurve(1.2f * scale, 2.6f * scale);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.55f, 0.15f, 0.9f), new Color(1f, 0.85f, 0.35f, 0.8f));
            main.maxParticles = 120;
            var em = ps.emission;
            em.rateOverTime = 28f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 12f;
            shape.radius = 1.6f * scale;
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(0.3f, 0.25f, 0.22f), 1f) },
                      new[] { new GradientAlphaKey(0.95f, 0f), new GradientAlphaKey(0.5f, 0.5f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = FireMaterial;
            r.shadowCastingMode = ShadowCastingMode.Off;
            if (ArtStyle.Realistic) SmokeColumn(go.transform, scale);
            ps.Play();
            return ps;
        }

        /// <summary>
        /// Realistic look: a burning ship sends up a tall column of dark, oily smoke that leans with
        /// the wind. A child of the fire, so stopping the fire stops the smoke too.
        /// </summary>
        static void SmokeColumn(Transform fire, float scale)
        {
            var go = new GameObject("Smoke Column");
            go.transform.SetParent(fire, false);
            go.transform.position = fire.position + Vector3.up * 1.5f * scale;
            go.transform.rotation = Quaternion.LookRotation(Vector3.up);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(5f, 9f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(3f * scale, 5.5f * scale);
            main.startSize = new ParticleSystem.MinMaxCurve(2.5f * scale, 4.5f * scale);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new ParticleSystem.MinMaxGradient(Daylit(new Color(0.16f, 0.15f, 0.14f, 0.8f)), Daylit(new Color(0.3f, 0.28f, 0.26f, 0.65f)));
            main.maxParticles = 90;
            var em = ps.emission;
            em.rateOverTime = 10f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 8f;
            shape.radius = 1.2f * scale;
            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            float lean = 1.5f + WeatherDirector.Wind * 4f;
            vel.x = new ParticleSystem.MinMaxCurve(lean * 0.7f);
            vel.y = new ParticleSystem.MinMaxCurve(0f);
            vel.z = new ParticleSystem.MinMaxCurve(lean * 0.7f);
            var sol = ps.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.5f, 1f, 3.2f));
            var rol = ps.rotationOverLifetime;
            rol.enabled = true;
            rol.z = new ParticleSystem.MinMaxCurve(-0.3f, 0.3f);
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(1.2f, 1.2f, 1.2f), 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.12f), new GradientAlphaKey(0.6f, 0.6f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = RealSmoke;
            r.sortMode = ParticleSystemSortMode.Distance;
            r.shadowCastingMode = ShadowCastingMode.Off;
            ps.Play();
        }
    }
}
