using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Naval
{
    /// <summary>
    /// What sits between the ship and the sky: banks of sea fog drifting low over the water, and big
    /// islands on the horizon that show as hazy silhouettes beyond the fog. Purely visual and local
    /// (each player has their own), so nothing here is networked. Added by WeatherDirector.
    /// </summary>
    public class SeaAtmosphere : MonoBehaviour
    {
        [Header("Fog banks")]
        public int maxBanks = 110;
        public float bankRadius = 420f;
        public Vector2 bankSize = new(45f, 110f);

        [Header("Horizon islands")]
        public int horizonIslands = 7;
        public Vector2 horizonDistance = new(1250f, 1750f);
        public float recycleDistance = 2150f;

        static readonly int FogColorId = Shader.PropertyToID("_HorizonFogColor");
        static readonly int HazeId = Shader.PropertyToID("_HorizonHaze");
        static readonly int FadeId = Shader.PropertyToID("_HorizonFade");
        // Playtest 11: they used to jump away when you sailed within ~700 m and reappear ahead in plain view.
        // Now they drift along with the camera (so you close on them slowly, like a far coast), fade into the
        // fog at both ends, and are only moved while fully faded.
        const float Follow = 0.7f, CloseGone = 760f, CloseWhole = 1000f;
        Vector3 lastCam;
        bool haveLastCam;
        static readonly string[] FarKinds = { "IslandFarA", "IslandFarB", "IslandFarC" };

        ParticleSystem banks;
        Material bankMat;
        Transform cam;
        readonly List<Transform> islands = new();
        static readonly Dictionary<string, Material> horizonMats = new();

        void Start()
        {
            cam = Camera.main ? Camera.main.transform : null;
            banks = MakeBanks();
            for (int i = 0; i < horizonIslands; i++)
            {
                var t = MakeHorizonIsland(i);
                if (t == null) break;
                islands.Add(t);
                Place(t, (i + Random.value * 0.6f) / horizonIslands * 360f, Random.Range(horizonDistance.x, horizonDistance.y));
            }
        }

        /// <summary>0 in clear weather up to 1 in a storm, from how thick the fog is.</summary>
        static float Thickness => Mathf.Clamp01((RenderSettings.fogDensity - 0.0009f) / 0.0055f);

        void LateUpdate()
        {
            if (cam == null) { cam = Camera.main ? Camera.main.transform : null; if (cam == null) return; }
            Vector3 c = cam.position;
            Color fog = RenderSettings.fogColor;
            float thick = Thickness;

            // Fog banks: always a little morning mist, much more in rain and storms.
            if (banks)
            {
                banks.transform.position = new Vector3(c.x, OceanWaves.SeaLevel + 5f, c.z);
                float amount = Mathf.Lerp(0.3f, 1f, thick);
                var em = banks.emission;
                em.rateOverTime = maxBanks / 40f * amount;
                // Whiter than the fog itself, or it vanishes against the horizon it matches.
                Color tint = Color.Lerp(fog, Color.white, Mathf.Lerp(0.6f, 0.35f, thick));
                tint.a = Mathf.Lerp(0.4f, 0.7f, thick);
                bankMat.SetColor("_BaseColor", tint);
                var vel = banks.velocityOverLifetime;
                Vector3 drift = WindDrift() * Mathf.Lerp(2.5f, 7f, thick);
                vel.x = drift.x; vel.y = 0f; vel.z = drift.z;
            }

            // Horizon islands: hazier as the weather closes in, until storms hide them altogether.
            float near = Mathf.Lerp(0.42f, 0.95f, thick), far = Mathf.Lerp(0.62f, 0.99f, thick);
            Shader.SetGlobalColor(FogColorId, fog);
            Shader.SetGlobalVector(HazeId, new Vector4(near, far, horizonDistance.x * 0.8f, recycleDistance));

            Shader.SetGlobalVector(FadeId, new Vector4(CloseGone, CloseWhole, recycleDistance * 0.82f, recycleDistance));

            Vector3 moved = haveLastCam ? c - lastCam : Vector3.zero;
            moved.y = 0f;
            lastCam = c; haveLastCam = true;
            float yaw = cam.eulerAngles.y;
            foreach (var t in islands)
            {
                t.position += moved * Follow;
                Vector3 d = t.position - c; d.y = 0f;
                float dist = d.magnitude;
                if (dist < recycleDistance && dist > CloseGone) continue;
                // Faded out behind (or right up close): put it back out ahead, still faded, away from the others.
                for (int tries = 0; tries < 8; tries++)
                {
                    float a = yaw + Random.Range(-80f, 80f);
                    if (FarFromOthers(t, c, a)) { Place(t, a, Random.Range(recycleDistance * 0.9f, recycleDistance * 0.97f)); break; }
                }
            }
        }

        /// <summary>Fog drifts with the weather: a slow, slowly turning breeze that strengthens with the wind.</summary>
        static Vector3 WindDrift()
        {
            float a = 35f + Mathf.Sin(Time.time * 0.01f) * 40f;
            return Quaternion.Euler(0f, a, 0f) * Vector3.forward * (1f + WeatherDirector.Wind);
        }

        bool FarFromOthers(Transform self, Vector3 c, float angle)
        {
            foreach (var o in islands)
            {
                if (o == self) continue;
                Vector3 d = o.position - c;
                float oa = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
                if (Mathf.Abs(Mathf.DeltaAngle(oa, angle)) < 28f) return false;
            }
            return true;
        }

        void Place(Transform t, float angle, float dist)
        {
            Vector3 c = cam ? cam.position : Vector3.zero;
            Vector3 dir = Quaternion.Euler(0f, angle, 0f) * Vector3.forward;
            t.position = new Vector3(c.x + dir.x * dist, OceanWaves.SeaLevel - 3f, c.z + dir.z * dist);
            t.rotation = Quaternion.Euler(0f, Random.value * 360f, 0f);
            float r = Random.Range(220f, 430f);
            t.localScale = new Vector3(r, Random.Range(0.32f, 0.55f) * r, r * Random.Range(0.75f, 1.1f));
        }

        // ---------- building ----------

        static Material HorizonSlot(string slot)
        {
            if (horizonMats.TryGetValue(slot, out var m) && m != null) return m;
            var shader = Shader.Find("Naval/Horizon");
            if (shader == null) return ShipMaterials.Lit(Color.gray);
            Color c = slot switch
            {
                "sand" => new Color(0.82f, 0.76f, 0.6f),
                "grass" => new Color(0.3f, 0.45f, 0.27f),
                "grassDark" => new Color(0.24f, 0.37f, 0.23f),
                "rockLight" => new Color(0.5f, 0.5f, 0.5f),
                _ => new Color(0.37f, 0.38f, 0.41f),
            };
            m = new Material(shader) { name = "Horizon " + slot };
            m.SetColor("_BaseColor", c);
            horizonMats[slot] = m;
            return m;
        }

        Transform MakeHorizonIsland(int i)
        {
            var go = ShipKit.Spawn(FarKinds[i % FarKinds.Length], transform, Vector3.zero, Quaternion.identity, Vector3.one, HorizonSlot, "Horizon Island");
            if (go == null) return null;
            go.transform.SetParent(null, true);
            foreach (var r in go.GetComponentsInChildren<Renderer>())
            {
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
            }
            return go.transform;
        }

        ParticleSystem MakeBanks()
        {
            var go = new GameObject("Fog Banks");
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.loop = true;
            main.duration = 10f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(30f, 50f);
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(bankSize.x, bankSize.y);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = Color.white;
            main.maxParticles = maxBanks;
            main.prewarm = true;
            main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = bankRadius;
            shape.radiusThickness = 0.82f;           // leave a clear patch around the ship
            shape.rotation = new Vector3(90f, 0f, 0f); // lie flat on the sea

            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = 0f; vel.y = 0f; vel.z = 0f;

            var rot = ps.rotationOverLifetime;
            rot.enabled = true;
            rot.z = new ParticleSystem.MinMaxCurve(-0.03f, 0.03f);

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.25f), new GradientAlphaKey(1f, 0.7f), new GradientAlphaKey(0f, 1f) });
            col.color = g;

            var sol = ps.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.8f, 1f, 1.2f));

            var r = go.GetComponent<ParticleSystemRenderer>();
            bankMat = new Material(FX.FogMaterial) { name = "Fog Banks" };
            r.sharedMaterial = bankMat;
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.sortMode = ParticleSystemSortMode.Distance;
            r.alignment = ParticleSystemRenderSpace.View;
            r.maxParticleSize = 3f;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;

            ps.Play();
            return ps;
        }

        void OnDestroy()
        {
            foreach (var t in islands) if (t) Destroy(t.gameObject);
            if (bankMat) Destroy(bankMat);   // made per scene load
        }
    }
}
