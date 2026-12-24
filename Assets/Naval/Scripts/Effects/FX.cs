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

        public static Material SmokeMaterial => smokeMat != null ? smokeMat : smokeMat = MakeMaterial(false);
        public static Material FireMaterial => fireMat != null ? fireMat : fireMat = MakeMaterial(true);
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
        }

        static void Emit(string name, Vector3 pos, Quaternion rot, Material mat, Burst b)
        {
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
            sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, b.startScale, 1f, 1f));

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
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.shadowCastingMode = ShadowCastingMode.Off;

            ps.Play();
            Object.Destroy(go, b.life.y + 0.5f);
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

        public static void MuzzleFlash(Vector3 pos, Vector3 dir, float scale = 1f)
        {
            Spawn(Lib ? Lib.muzzle : null, pos, Facing(dir), 0.45f * scale);
            Emit("Muzzle Flash", pos, Facing(dir), FireMaterial, new Burst
            {
                count = 8, life = new Vector2(0.06f, 0.14f), speed = new Vector2(2f, 9f) * scale, size = new Vector2(1.4f, 2.6f) * scale,
                c0 = new Color(1f, 0.75f, 0.35f), c1 = new Color(1f, 0.5f, 0.15f), coneAngle = 10f, radius = 0.1f, startScale = 0.6f
            });
            Emit("Muzzle Smoke", pos, Facing(dir), SmokeMaterial, new Burst
            {
                count = Mathf.RoundToInt(22 * Mathf.Max(0.3f, scale)), life = new Vector2(2.5f, 4.5f), speed = new Vector2(4f, 16f) * scale,
                size = new Vector2(2.5f, 5f) * scale, c0 = new Color(0.82f, 0.82f, 0.8f, 0.65f), c1 = new Color(0.65f, 0.65f, 0.63f, 0.55f),
                gravity = -0.02f, coneAngle = 14f, radius = 0.2f, drag = 2.5f, startScale = 0.3f
            });
            Sfx.Play(scale < 0.6f ? Sfx.Kind.Swivel : Sfx.Kind.Cannon, pos, Mathf.Clamp01(0.55f + scale * 0.45f));
        }

        /// <summary>A splash with no sound at all.</summary>
        public static void SplashSilent(Vector3 pos, float scale = 1f)
        {
            if (Lib && Lib.splash) { Spawn(Lib.splash, pos, Quaternion.identity, Mathf.Max(0.5f, scale * 2.5f)); return; }
            Emit("Splash", pos, Facing(Vector3.up), SmokeMaterial, new Burst
            {
                count = Mathf.RoundToInt(30 * Mathf.Max(0.3f, scale)), life = new Vector2(0.8f, 1.5f), speed = new Vector2(5f, 11f) * Mathf.Sqrt(scale),
                size = new Vector2(0.5f, 1.3f) * scale, c0 = new Color(1f, 1f, 1f, 0.9f), c1 = new Color(0.85f, 0.93f, 0.95f, 0.8f),
                gravity = 1.4f, coneAngle = 12f, radius = 0.4f * scale, startScale = 0.6f
            });
        }

        /// <param name="quiet">Gentle splashes (dolphins, crates): a soft sound, and no big plume.</param>
        public static void Splash(Vector3 pos, float scale = 1f, bool quiet = false)
        {
            var lib = Lib;
            var prefab = lib ? (scale >= 1.8f && lib.splashBig ? lib.splashBig : lib.splash) : null;
            Spawn(prefab, pos, Quaternion.identity, Mathf.Max(0.5f, scale * 2.5f));
            Emit("Splash", pos, Facing(Vector3.up), SmokeMaterial, new Burst
            {
                count = Mathf.RoundToInt(36 * Mathf.Max(0.3f, scale)), life = new Vector2(0.9f, 1.7f), speed = new Vector2(6f, 13f) * Mathf.Sqrt(scale),
                size = new Vector2(0.6f, 1.5f) * scale, c0 = new Color(1f, 1f, 1f, 0.95f), c1 = new Color(0.85f, 0.93f, 0.95f, 0.85f),
                gravity = 1.4f, coneAngle = 12f, radius = 0.4f * scale, startScale = 0.6f
            });
            Emit("Splash Ring", pos, Facing(Vector3.up), SmokeMaterial, new Burst
            {
                count = Mathf.RoundToInt(16 * Mathf.Max(0.3f, scale)), life = new Vector2(1.5f, 2.5f), speed = new Vector2(1.5f, 4f) * scale,
                size = new Vector2(1.5f, 3f) * scale, c0 = new Color(1f, 1f, 1f, 0.6f), c1 = new Color(0.9f, 0.95f, 1f, 0.5f),
                coneAngle = 85f, radius = 0.5f * scale, drag = 1.5f, startScale = 0.4f
            });
            if (quiet) Sfx.Play(Sfx.Kind.SoftSplash, pos, Mathf.Clamp01(0.25f + scale * 0.2f));
            else Sfx.Play(Sfx.Kind.Splash, pos, Mathf.Clamp01(0.4f + scale * 0.3f));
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

        /// <summary>Looping spray at the bow; caller drives emission from ship speed.</summary>
        public static ParticleSystem CreateBowSpray(Transform parent, Vector3 localPos)
        {
            var go = new GameObject("Bow Spray");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(-55f, 0f, 0f);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1.3f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(3f, 7f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.6f, 1.8f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 1f, 1f, 0.8f), new Color(0.85f, 0.93f, 0.95f, 0.6f));
            main.gravityModifier = 1f;
            main.maxParticles = 400;
            var em = ps.emission;
            em.rateOverTime = 0f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 40f;
            shape.radius = 1.6f;
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(0.9f, 0f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = SmokeMaterial;
            r.shadowCastingMode = ShadowCastingMode.Off;
            ps.Play();
            return ps;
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
            ps.Play();
            return ps;
        }
    }
}
