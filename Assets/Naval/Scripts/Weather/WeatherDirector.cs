using UnityEngine;

namespace Naval
{
    public enum Weather { Clear, Windy, Rain, Storm, Hurricane }

    /// <summary>
    /// Day and night, and weather that changes every minute or so: clear, windy, rain, storm, hurricane.
    /// Everything blends: waves, wind, rain, fog, light, sky, the sea's colour, lightning and thunder.
    /// Storms and hurricanes open whirlpools near you.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public class WeatherDirector : MonoBehaviour
    {
        public static WeatherDirector Instance { get; private set; }

        [Header("Day and night")]
        [Tooltip("Seconds of daylight, sunrise to sunset.")]
        public float dayLength = 300f;
        [Tooltip("Seconds of night, sunset to sunrise.")]
        public float nightLength = 150f;
        [Range(0f, 1f)] public float startOfDay = 0.15f;

        [Header("Weather")]
        public Vector2 weatherDuration = new(55f, 95f);
        public float blendTime = 14f;
        [Tooltip("No hurricanes before this many seconds of sailing.")]
        public float hurricaneAfter = 180f;
        public bool randomWeather = true;
        [Tooltip("Off: no whirlpools, rogue waves or tornadoes (the model library's calm stage).")]
        public bool hazards = true;
        [Tooltip("A flat sea with no waves at all (the tutorial).")]
        public bool calmSea;
        [Tooltip("Hold the time of day where it is (the model library).")]
        public bool freezeClock;

        /// <summary>Seconds into the day-night cycle: 0 is sunrise, dayLength sunset, then night.</summary>
        public float Clock { get => clock; set => clock = value; }

        /// <summary>0..1.5: how hard the wind blows. Sails gust more often and the ship runs faster.</summary>
        public static float Wind => Instance ? Instance.cur.wind : 0f;
        public Weather Current { get; private set; } = Weather.Clear;
        public bool IsNight => dayFactor < 0.3f;

        struct Look
        {
            public float waves, wind, rain, fog, sun, lightning, whirlpools, foam, gloom, rogues, tornadoes;
            public Color fogColor, sky;

            public static Look Lerp(Look a, Look b, float t) => new()
            {
                waves = Mathf.Lerp(a.waves, b.waves, t), wind = Mathf.Lerp(a.wind, b.wind, t), rain = Mathf.Lerp(a.rain, b.rain, t),
                fog = Mathf.Lerp(a.fog, b.fog, t), sun = Mathf.Lerp(a.sun, b.sun, t), lightning = Mathf.Lerp(a.lightning, b.lightning, t),
                whirlpools = Mathf.Lerp(a.whirlpools, b.whirlpools, t), tornadoes = Mathf.Lerp(a.tornadoes, b.tornadoes, t), rogues = Mathf.Lerp(a.rogues, b.rogues, t), foam = Mathf.Lerp(a.foam, b.foam, t), gloom = Mathf.Lerp(a.gloom, b.gloom, t),
                fogColor = Color.Lerp(a.fogColor, b.fogColor, t), sky = Color.Lerp(a.sky, b.sky, t),
            };
        }

        static Look LookOf(Weather w) => w switch
        {
            Weather.Windy => new Look { waves = 0.95f, rogues = 0.7f, tornadoes = 0.3f, wind = 1f, fog = 0.0013f, sun = 0.95f, foam = 0.75f, fogColor = new Color(0.62f, 0.71f, 0.78f), sky = new Color(0.5f, 0.5f, 0.5f) },
            Weather.Rain => new Look { waves = 0.85f, rogues = 0.6f, tornadoes = 0.15f, wind = 0.5f, rain = 0.55f, fog = 0.0035f, sun = 0.45f, foam = 0.7f, gloom = 0.45f, fogColor = new Color(0.5f, 0.55f, 0.6f), sky = new Color(0.42f, 0.44f, 0.47f) },
            Weather.Storm => new Look { waves = 1.1f, rogues = 1.6f, tornadoes = 0.6f, wind = 1.1f, rain = 1f, fog = 0.0055f, sun = 0.25f, lightning = 1f, whirlpools = 0.6f, foam = 0.95f, gloom = 0.75f, fogColor = new Color(0.3f, 0.34f, 0.38f), sky = new Color(0.35f, 0.36f, 0.38f) },
            Weather.Hurricane => new Look { waves = 1.25f, rogues = 2.4f, tornadoes = 1.1f, wind = 1.5f, rain = 1f, fog = 0.0075f, sun = 0.15f, lightning = 1.6f, whirlpools = 1.6f, foam = 1.15f, gloom = 0.9f, fogColor = new Color(0.22f, 0.26f, 0.29f), sky = new Color(0.3f, 0.31f, 0.33f) },
            _ => new Look { waves = 0.65f, rogues = 0.4f, wind = 0f, fog = 0.0011f, sun = 1f, foam = 0.6f, fogColor = new Color(0.62f, 0.71f, 0.78f), sky = new Color(0.5f, 0.5f, 0.5f) },
        };

        Look from, to, cur;
        float blendStart, nextChange, clock, dayFactor, flash, nextFlash, nextWhirlpool, nextRogue, nextTornado, sunElev;
        bool wasNight;
        Light sun, moon, bolt;
        float sunBase = 1.6f;

        /// <summary>How strongly the sun shines through right now (0 at night or under heavy cloud), for flares and shafts.</summary>
        public static float SunShine { get; private set; }
        /// <summary>The colour of the sunlight, warmer as it sinks.</summary>
        public static Color SunTint { get; private set; } = Color.white;
        public static Light SunLight => Instance ? Instance.sun : null;
        Color sunColorBase;
        LightShadows sunShadowsBase = LightShadows.Soft;
        Material sky, oceanMat, skyCopy;
        Color deepBase, scatterBase;
        float reflBase = 1f;
        ParticleSystem rain;
        Transform camT;

        void Awake() { Instance = this; WarRed = 0f; }   // a lost war mustn't paint the next haven red
        void OnEnable() => Instance = this;
        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            // The per-run copies (skybox, ocean material instance) die with the run.
            if (skyCopy) Destroy(skyCopy);
            if (oceanMat) Destroy(oceanMat);
        }

        void Start()
        {
            sun = RenderSettings.sun;
            if (sun == null) foreach (var l in FindObjectsByType<Light>()) if (l.type == LightType.Directional) { sun = l; break; }
            if (sun) { sunBase = sun.intensity; sunColorBase = sun.color; sunShadowsBase = sun.shadows; }

            moon = MakeLight("Moon", new Color(0.55f, 0.65f, 1f), Quaternion.Euler(45f, 30f, 0f));
            bolt = MakeLight("Lightning", new Color(0.85f, 0.9f, 1f), Quaternion.Euler(75f, 120f, 0f));

            // Work on copies so the project's assets aren't changed by play.
            if (RenderSettings.skybox) { sky = skyCopy = new Material(RenderSettings.skybox); RenderSettings.skybox = sky; }
            if (sky && !sky.HasProperty("_ZenithColor")) sky = null; // only drive the stylised sky
            var ocean = GameObject.Find("Ocean");
            var or = ocean ? ocean.GetComponent<Renderer>() : null;
            if (or)
            {
                oceanMat = or.material;
                deepBase = oceanMat.GetColor("_DeepColor");
                scatterBase = oceanMat.GetColor("_ScatterColor");
                reflBase = oceanMat.GetFloat("_ReflectionStrength");
            }
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;

            var waves = OceanWaves.Instance;
            if (waves) waves.wavesEnabled = true;

            from = to = cur = LookOf(Weather.Clear);
            clock = startOfDay * dayLength;
            nextChange = Time.time + Random.Range(weatherDuration.x, weatherDuration.y) * 0.6f;
            nextFlash = Time.time + 5f;
            nextWhirlpool = Time.time + 20f;
            nextRogue = Time.time + 45f;
            nextTornado = Time.time + 60f;
            camT = Camera.main ? Camera.main.transform : null;
            if (!GetComponent<SeaAtmosphere>()) gameObject.AddComponent<SeaAtmosphere>();
            if (!GetComponent<SeaLife>()) gameObject.AddComponent<SeaLife>();
            if (!FindAnyObjectByType<AudioDirector>()) gameObject.AddComponent<AudioDirector>();
            rain = MakeRain();
        }

        static Light MakeLight(string name, Color c, Quaternion rot)
        {
            var go = new GameObject(name);
            go.transform.rotation = rot;
            var l = go.AddComponent<Light>();
            l.type = LightType.Directional;
            l.color = c;
            l.intensity = 0f;
            l.shadows = LightShadows.None;
            return l;
        }

        // ---------- weather ----------

        /// <summary>Change the weather now (blends over a few seconds).</summary>
        public void SetWeather(Weather w) => SetWeather(w, true);

        /// <summary>Host: set the weather and keep it for <paramref name="seconds"/> (a target's storm).</summary>
        public void Hold(Weather w, float seconds)
        {
            SetWeather(w, true);
            nextChange = Time.time + seconds;
        }

        /// <summary>Host: bring on nightfall now, if it's day (the clock is shared with clients).</summary>
        public void Nightfall()
        {
            if (IsNight) return;
            clock = dayLength + nightLength * 0.12f;
            RunLog.Post("Night falls early. Something is out there...", new Color(0.6f, 0.95f, 0.8f));
        }

        /// <summary>How bright the current lightning flash is (0 to 1).</summary>
        public static float Flash => Instance ? Instance.flash : 0f;

        public void SetWeather(Weather w, bool announce)
        {
            from = cur;
            to = LookOf(w);
            blendStart = Time.time;
            if (w != Current && announce) Announce(w);
            Current = w;
            nextChange = Time.time + Random.Range(weatherDuration.x, weatherDuration.y);
        }

        void Announce(Weather w)
        {
            string msg = w switch
            {
                Weather.Windy => "The wind is picking up - the sails fill faster.",
                Weather.Rain => "Rain is sweeping in.",
                Weather.Storm => "A storm is rolling in! Watch for whirlpools.",
                Weather.Hurricane => "HURRICANE! Whirlpools are opening up all around.",
                _ => "The skies are clearing.",
            };
            RunLog.Post(msg, w >= Weather.Storm ? new Color(1f, 0.55f, 0.4f) : new Color(0.75f, 0.88f, 1f));
        }

        Weather PickNext()
        {
            float sailing = RunDirector.Instance != null ? RunDirector.Instance.Elapsed : Time.timeSinceLevelLoad;
            // Weights: mostly fair weather, storms now and then, hurricanes rarely and only later on.
            float[] wts = { 3f, 2.5f, 2f, 1.3f, sailing > hurricaneAfter ? 0.6f : 0f };
            wts[(int)Current] *= 0.3f; // usually change
            float total = 0f;
            foreach (var x in wts) total += x;
            float r = Random.value * total;
            for (int i = 0; i < wts.Length; i++) { r -= wts[i]; if (r <= 0f) return (Weather)i; }
            return Weather.Clear;
        }

        void Update()
        {
            float now = Time.time;
            if (randomWeather && Net.IsAuthority && now >= nextChange) SetWeather(PickNext());
            float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((now - blendStart) / blendTime));
            cur = Look.Lerp(from, to, t);

            UpdateClock();
            UpdateLightning();
            UpdateWarSky();
            Apply();
            UpdateRain();
            if (!hazards) return;
            UpdateWhirlpools();
            UpdateRogueWaves();
            UpdateTornadoes();
        }

        // ---------- multiplayer ----------

        public void NetWrite(System.IO.BinaryWriter w)
        {
            w.Write((byte)Current);
            w.Write(clock);
        }

        /// <summary>Client: follow the host's weather and time of day.</summary>
        public void NetRead(System.IO.BinaryReader r)
        {
            var w = (Weather)r.ReadByte();
            float hostClock = r.ReadSingle();
            if (w != Current) SetWeather(w, false);
            float total = dayLength + nightLength;
            float diff = Mathf.Repeat(hostClock - clock + total * 0.5f, total) - total * 0.5f;
            clock = Mathf.Abs(diff) > 5f ? hostClock : clock + diff * 0.2f;
        }

        // ---------- day and night ----------

        void UpdateClock()
        {
            if (!freezeClock) clock += Time.deltaTime;
            float total = dayLength + nightLength;
            clock = Mathf.Repeat(clock, total);
            // Day runs sun elevation 0 -> 70 -> 0 over dayLength, night 0 -> -60 -> 0 over nightLength.
            float elev, azim;
            if (clock < dayLength)
            {
                float p = clock / dayLength;
                elev = Mathf.Sin(p * Mathf.PI) * 70f;
                azim = Mathf.Lerp(110f, 290f, p);
            }
            else
            {
                float p = (clock - dayLength) / nightLength;
                elev = -Mathf.Sin(p * Mathf.PI) * 60f;
                azim = Mathf.Lerp(290f, 470f, p);
            }
            dayFactor = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-8f, 12f, elev));
            sunElev = elev;
            if (sun) sun.transform.rotation = Quaternion.Euler(elev, azim, 0f);
            // The moon rides opposite the sun, a little lower.
            if (moon) moon.transform.rotation = Quaternion.Euler(Mathf.Max(15f, -elev * 0.8f + 20f), azim + 180f, 0f);

            bool night = IsNight;
            if (night != wasNight && Time.timeSinceLevelLoad > 2f)
                RunLog.PostLocal(night ? "Night falls." : "Dawn breaks.", new Color(0.75f, 0.8f, 1f));
            wasNight = night;

            if (sun)
            {
                float low = Mathf.InverseLerp(0f, 25f, elev);
                sun.color = Color.Lerp(new Color(1f, 0.55f, 0.3f), sunColorBase, low);
                SunTint = sun.color;
            }
        }

        // ---------- lightning ----------

        void UpdateLightning()
        {
            flash = Mathf.Max(0f, flash - Time.deltaTime * 6f);
            if (cur.lightning > 0.05f && Time.time >= nextFlash)
            {
                flash = 1f;
                // A second flicker shortly after.
                Invoke(nameof(Flicker), Random.Range(0.08f, 0.18f));
                float delay = Random.Range(0.4f, 2.2f);
                Invoke(nameof(Thunder), delay);
                float gap = Mathf.Lerp(9f, 2.5f, Mathf.Clamp01(cur.lightning / 1.6f));
                nextFlash = Time.time + Random.Range(gap * 0.5f, gap * 1.5f);
                if (bolt) bolt.transform.rotation = Quaternion.Euler(Random.Range(40f, 80f), Random.Range(0f, 360f), 0f);
            }
            else if (cur.lightning <= 0.05f) nextFlash = Mathf.Max(nextFlash, Time.time + 2f);
        }

        void Flicker() => flash = Mathf.Max(flash, 0.8f);

        void Thunder()
        {
            Vector3 at = camT ? camT.position : Vector3.zero;
            Sfx.Play(Sfx.Kind.Thunder, at, Mathf.Clamp01(0.45f + cur.lightning * 0.35f));
        }

        // ---------- apply ----------

        // ---------- the Great War's red sky ----------

        // 0..1: eases in while the crew fights the Great War and out once the nations fall.
        // Every machine works it out from synced run state, so co-op skies match.
        public static float WarRed { get; private set; }

        void UpdateWarSky()
        {
            var run = RunDirector.Instance;
            bool war = run && run.EncounterType == Encounter.GreatWar && run.Phase == RunPhase.Raid && !run.WarWon;
            WarRed = Mathf.MoveTowards(WarRed, war ? 1f : 0f, Time.deltaTime / (war ? 6f : 10f));
        }

        void Apply()
        {
            var waves = OceanWaves.Instance;
            if (waves) { waves.wavesEnabled = !calmSea; waves.waveScale = cur.waves; }

            float day = dayFactor;
            if (sun)
            {
                sun.intensity = sunBase * day * cur.sun;
                sun.shadowStrength = Mathf.Lerp(0.3f, 1f, cur.sun);
                sun.shadows = sunShadowsBase == LightShadows.None ? LightShadows.None : EffectsQuality.Current >= EffectsQuality.Level.Medium ? LightShadows.Soft : LightShadows.Hard;   // the Effects level can change mid-voyage
            }
            SunShine = sun ? day * cur.sun * (1f - cur.gloom * 0.85f) * Mathf.InverseLerp(-2f, 6f, sunElev) : 0f;
            if (moon) moon.intensity = (1f - day) * Mathf.Lerp(0.3f, 0.75f, cur.sun);
            if (bolt) bolt.intensity = flash * 2.6f;

            // Ambient: bright and blue by day, deep blue at night, grey under cloud.
            Color skyAmb = Color.Lerp(new Color(0.16f, 0.21f, 0.34f), new Color(0.55f, 0.62f, 0.72f), day);
            Color eqAmb = Color.Lerp(new Color(0.11f, 0.14f, 0.24f), new Color(0.45f, 0.5f, 0.55f), day);
            Color groundAmb = Color.Lerp(new Color(0.02f, 0.03f, 0.05f), new Color(0.22f, 0.24f, 0.26f), day);
            Color grey = new(0.45f, 0.47f, 0.5f);
            float g = cur.gloom * 0.6f;
            skyAmb = Color.Lerp(skyAmb, grey * Mathf.Lerp(0.25f, 1f, day), g);
            eqAmb = Color.Lerp(eqAmb, grey * Mathf.Lerp(0.2f, 0.8f, day), g);
            Color flashAmb = new Color(0.6f, 0.65f, 0.8f) * flash;
            RenderSettings.fogDensity = cur.fog * Mathf.Lerp(1.4f, 1f, day);

            // Sky palette: clear day, sunset, night, then greyed by the weather.
            float sunset = (1f - Mathf.InverseLerp(0f, 22f, Mathf.Abs(sunElev))) * Mathf.Clamp01(day * 1.6f);
            Color zenith = Color.Lerp(new Color(0.04f, 0.07f, 0.19f), new Color(0.2f, 0.47f, 0.86f), day);
            Color horizon = Color.Lerp(new Color(0.13f, 0.19f, 0.33f), new Color(0.7f, 0.85f, 0.95f), day);
            zenith = Color.Lerp(zenith, new Color(0.3f, 0.33f, 0.62f), sunset * 0.6f);
            horizon = Color.Lerp(horizon, new Color(1f, 0.6f, 0.38f), sunset * 0.8f);
            float gl = cur.gloom;
            Color stormZen = cur.fogColor * 0.75f * Mathf.Lerp(0.25f, 1f, day);
            Color stormHor = cur.fogColor * Mathf.Lerp(0.25f, 1f, day);
            zenith = Color.Lerp(zenith, stormZen, gl * 0.85f);
            horizon = Color.Lerp(horizon, stormHor, gl * 0.85f);
            Color flashCol = new Color(0.55f, 0.6f, 0.75f) * flash;

            float red = Mathf.SmoothStep(0f, 1f, WarRed);
            if (red > 0f)
            {
                float lightLvl = Mathf.Lerp(0.55f, 1f, day);
                zenith = Color.Lerp(zenith, new Color(0.32f, 0.04f, 0.04f) * lightLvl, red);
                horizon = Color.Lerp(horizon, new Color(0.85f, 0.22f, 0.12f) * lightLvl, red);
                skyAmb = Color.Lerp(skyAmb, new Color(0.6f, 0.25f, 0.2f) * lightLvl, red * 0.8f);
                eqAmb = Color.Lerp(eqAmb, new Color(0.5f, 0.22f, 0.17f) * lightLvl, red * 0.8f);
                if (sun) { sun.color = Color.Lerp(sun.color, new Color(1f, 0.45f, 0.3f), red * 0.7f); SunTint = sun.color; }
            }

            RenderSettings.ambientSkyColor = skyAmb + flashAmb;
            RenderSettings.ambientEquatorColor = eqAmb + flashAmb * 0.7f;
            RenderSettings.ambientGroundColor = groundAmb;

            // The fog is the horizon, so the sea melts into the sky.
            RenderSettings.fogColor = horizon + flashCol;
            Shader.SetGlobalColor("_NavalSkyZenith", zenith + flashCol * 0.6f);

            if (sky)
            {
                sky.SetColor("_ZenithColor", zenith + flashCol * 0.6f);
                sky.SetColor("_HorizonColor", horizon + flashCol);
                sky.SetColor("_GroundColor", Color.Lerp(horizon, zenith, 0.35f) * 0.9f + flashCol);
                if (sun) sky.SetVector("_SunDir", -sun.transform.forward);
                if (moon) sky.SetVector("_MoonDir", -moon.transform.forward);
                sky.SetColor("_SunColor", Color.Lerp(new Color(1f, 0.97f, 0.84f), new Color(1f, 0.7f, 0.42f), sunset));
                sky.SetFloat("_SunGlow", Mathf.Lerp(0.35f, 1.2f, sunset) * (1f - gl));
                sky.SetFloat("_Night", Mathf.Clamp01(1f - day * 1.4f) * (1f - gl * 0.8f));
                sky.SetFloat("_CloudCover", Mathf.Lerp(0.38f, 0.97f, gl));
                sky.SetFloat("_CloudSpeed", 0.012f + cur.wind * 0.03f);
                Color lit = Color.Lerp(new Color(1f, 1f, 1f), new Color(1f, 0.8f, 0.65f), sunset * 0.7f);
                lit = Color.Lerp(lit, new Color(0.62f, 0.65f, 0.7f), gl);
                Color shade = Color.Lerp(new Color(0.66f, 0.74f, 0.88f), new Color(0.75f, 0.55f, 0.6f), sunset * 0.6f);
                shade = Color.Lerp(shade, new Color(0.3f, 0.33f, 0.37f), gl);
                // Moonlit clouds: cool blue-grey at night.
                lit = Color.Lerp(new Color(0.3f, 0.36f, 0.52f), lit, day);
                shade = Color.Lerp(new Color(0.13f, 0.16f, 0.26f), shade, day);
                lit = Color.Lerp(lit, new Color(1f, 0.5f, 0.38f), red * 0.8f);
                shade = Color.Lerp(shade, new Color(0.45f, 0.12f, 0.1f), red * 0.8f);
                sky.SetColor("_CloudLit", lit + flashCol);
                sky.SetColor("_CloudShade", shade + flashCol * 0.6f);
                sky.SetFloat("_Exposure", 1f);
            }
            if (oceanMat)
            {
                Color stormy = new Color(0.06f, 0.12f, 0.15f);
                Color deep = deepBase;
                Color scatter = scatterBase;
                deep = Color.Lerp(deep, new Color(0.14f, 0.05f, 0.05f), red * 0.5f);
                oceanMat.SetColor("_DeepColor", Color.Lerp(deep, stormy, gl * 0.7f));
                oceanMat.SetColor("_ScatterColor", Color.Lerp(scatter, new Color(0.12f, 0.2f, 0.2f), gl * 0.7f));
                oceanMat.SetColor("_HorizonColor", horizon);
                oceanMat.SetFloat("_ReflectionStrength", reflBase);
                oceanMat.SetFloat("_FoamAmount", cur.foam);
                oceanMat.SetFloat("_LightLevel", Mathf.Lerp(0.42f, 1f, day) * Mathf.Lerp(1f, 0.7f, gl) + flash * 0.6f);
            }
        }

        // ---------- rain ----------

        ParticleSystem MakeRain()
        {
            var go = new GameObject("Rain");
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = 1.1f;
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.09f);
            main.startColor = new Color(0.8f, 0.85f, 0.9f, 0.35f);
            main.maxParticles = 8000;
            var em = ps.emission;
            em.rateOverTime = 0f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(110f, 1f, 110f);
            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(-2f, 2f);
            vel.y = new ParticleSystem.MinMaxCurve(-48f, -40f);
            vel.z = new ParticleSystem.MinMaxCurve(-2f, 2f);
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = FX.SmokeMaterial;
            r.renderMode = ParticleSystemRenderMode.Stretch;
            r.velocityScale = 0.035f;
            r.lengthScale = 1f;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ps.Play();
            return ps;
        }

        void UpdateRain()
        {
            if (rain == null) return;
            if (camT == null && Camera.main) camT = Camera.main.transform;
            if (camT) rain.transform.position = camT.position + Vector3.up * 32f + Ballistics.Flat(camT.forward) * 25f;
            var em = rain.emission;
            em.rateOverTime = cur.rain * 4500f * EffectsQuality.By(0.25f, 0.5f, 0.8f, 1f);   // stretched see-through streaks: heavy overdraw on weak GPUs
            // Wind slants the rain.
            var vel = rain.velocityOverLifetime;
            float slant = cur.wind * 9f;
            vel.x = new ParticleSystem.MinMaxCurve(slant - 2f, slant + 2f);
        }

        // ---------- whirlpools ----------

        void UpdateWhirlpools()
        {
            if (cur.whirlpools < 0.2f || Time.time < nextWhirlpool) return;
            // Roughly 'whirlpools' per minute.
            nextWhirlpool = Time.time + Random.Range(0.6f, 1.4f) * 60f / Mathf.Max(0.2f, cur.whirlpools);
            if (!Net.IsAuthority) return;

            Transform near = null;
            foreach (var c in Captain.All) if (!c.IsSunk && !c.Escaped) { near = c.transform; break; }
            if (near == null) return;
            // Off to one side and ahead, so you see it coming.
            Vector3 fwd = Ballistics.Flat(near.forward);
            Vector3 dir = Quaternion.Euler(0f, Random.Range(-70f, 70f), 0f) * fwd;
            Vector3 p = near.position + dir * Random.Range(170f, 300f);
            float radius = Random.Range(55f, 80f) * (Current == Weather.Hurricane ? 1.25f : 1f);
            Whirlpool.Spawn(p, radius, radius * 0.17f, Random.Range(45f, 70f));
            RunLog.Post("A whirlpool is opening! Steer clear of its pull.", new Color(1f, 0.6f, 0.4f));
        }

        // ---------- tornadoes ----------

        void UpdateTornadoes()
        {
            if (cur.tornadoes < 0.1f || Time.time < nextTornado) return;
            nextTornado = Time.time + Random.Range(0.7f, 1.3f) * 60f / Mathf.Max(0.1f, cur.tornadoes);
            if (!Net.IsAuthority || RunDirector.Instance == null || (RunDirector.Instance.Phase != RunPhase.Outbound && RunDirector.Instance.Phase != RunPhase.Raid)) return;
            Transform near = null;
            foreach (var c in Captain.All) if (!c.IsSunk && !c.Escaped) { near = c.transform; break; }
            if (near == null) return;
            // Starts well off to one side and crosses ahead of the crew, so it can be seen and dodged.
            Vector3 fwd = Ballistics.Flat(near.forward);
            Vector3 side = Vector3.Cross(Vector3.up, fwd) * (Random.value < 0.5f ? -1f : 1f);
            Vector3 p = near.position + fwd * Random.Range(150f, 260f) + side * Random.Range(220f, 300f);
            Vector3 dir = Quaternion.Euler(0f, Random.Range(-25f, 25f), 0f) * -side;
            Tornado.Spawn(p, dir, Random.Range(45f, 70f));
            RunLog.Post("A waterspout is coming! Keep clear or it'll throw you about.", new Color(1f, 0.6f, 0.4f));
        }

        // ---------- rogue waves ----------

        void UpdateRogueWaves()
        {
            if (cur.rogues < 0.05f || Time.time < nextRogue) return;
            // Roughly 'rogues' per minute, never two on top of each other.
            nextRogue = Time.time + Random.Range(0.7f, 1.3f) * 60f / Mathf.Max(0.05f, cur.rogues);
            if (!Net.IsAuthority || RunDirector.Instance == null || (RunDirector.Instance.Phase != RunPhase.Outbound && RunDirector.Instance.Phase != RunPhase.Raid)) return;
            if (RogueWave.All.Count >= 3) return;

            var targets = new System.Collections.Generic.List<Captain>();
            foreach (var c in Captain.All) if (!c.IsSunk && !c.Escaped) targets.Add(c);
            if (targets.Count == 0) return;
            Transform near = targets[Random.Range(0, targets.Count)].transform;

            // Rolls in from ahead or the side so you can see it coming and turn into it.
            const float speed = 15f;
            for (int attempt = 0; attempt < 8; attempt++)
            {
                Vector3 fwd = Ballistics.Flat(near.forward);
                Vector3 from = Quaternion.Euler(0f, Random.Range(-100f, 100f), 0f) * fwd;
                Vector3 origin = near.position + from * Random.Range(280f, 360f);
                Vector3 dir = Quaternion.Euler(0f, Random.Range(-12f, 12f), 0f) * Ballistics.Flat(near.position - origin);
                float life = (Vector3.Distance(origin, near.position) * 2f) / speed;
                if (!PathClear(origin, dir, speed * life, 170f)) continue;
                float height = Random.Range(7f, 11f) * Mathf.Lerp(0.85f, 1.3f, Mathf.InverseLerp(0.6f, 1.25f, cur.waves));
                RogueWave.Spawn(origin, dir, height, life);
                return;
            }
        }

        /// <summary>True if a wave this wide rolling this far won't wash over an island.</summary>
        static bool PathClear(Vector3 origin, Vector3 dir, float length, float halfWidth)
        {
            foreach (var o in Obstacle.All)
            {
                if (o == null || o.radius < 15f) continue; // rocks are fine: it washes over them
                Vector3 r = o.Center - origin;
                float along = r.x * dir.x + r.z * dir.z;
                float lat = Mathf.Abs(-r.x * dir.z + r.z * dir.x);
                if (along > -o.radius && along < length + o.radius && lat < halfWidth + o.radius) return false;
            }
            return true;
        }
    }
}
