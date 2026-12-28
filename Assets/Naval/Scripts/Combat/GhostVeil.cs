using System.Collections.Generic;
using UnityEngine;

namespace Naval
{
    /// <summary>
    /// A ghost ship: you only see it up close, or for a moment in a lightning flash. Each machine
    /// decides what its own camera can see; the ship itself sails and fights as normal on the host.
    /// It moans now and then, so you can hear it before you see it.
    /// </summary>
    public class GhostVeil : MonoBehaviour
    {
        const float SeeRange = 150f;

        readonly List<Renderer> renderers = new();
        readonly List<Material> owned = new();
        Health health;
        float nextScan, nextMoan, fade = 1f;
        bool shown = true, tinted;
        Light glow;

        static readonly HashSet<Health> hidden = new();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => hidden.Clear();

        /// <summary>Is this ship veiled from the local camera (so the HUD doesn't give it away)?</summary>
        public static bool Hidden(Health h) => h != null && hidden.Contains(h);

        void Start()
        {
            builder = GetComponent<ShipBuilder>();
            if (builder) builder.Rebuilt += () => { FreeTint(); tinted = false; nextScan = 0f; };   // new model, new materials
            health = GetComponent<Health>();
            nextMoan = Time.time + Random.Range(4f, 9f);
            var g = new GameObject("Ghost Light");
            g.transform.SetParent(transform, false);
            g.transform.localPosition = Vector3.up * 8f;
            glow = g.AddComponent<Light>();
            glow.type = LightType.Point;
            glow.color = new Color(0.4f, 1f, 0.7f);
            glow.range = 45f;
            glow.intensity = 0f;
            glow.shadows = LightShadows.None;
        }

        void OnDestroy()
        {
            if (health) hidden.Remove(health);
            FreeTint();
        }

        /// <summary>The material copies made by <see cref="Tint"/>.</summary>
        void FreeTint()
        {
            foreach (var m in owned) if (m) Destroy(m);
            owned.Clear();
        }

        ShipBuilder builder;

        void Update()
        {
            // The ship's model is built a frame after it spawns, and sinking adds debris: rescan now and then.
            if (Time.time >= nextScan)
            {
                nextScan = Time.time + 1.5f;
                renderers.Clear();
                GetComponentsInChildren(true, renderers);
                renderers.RemoveAll(r => r is ParticleSystemRenderer || r is TrailRenderer);
                if (!tinted && builder && builder.IsBuilt && builder.HullRenderer) Tint();   // after the merge a ship has only ~20 renderers
                // Newly found parts start in whatever state the ship is in now.
                bool want = fade > 0.02f;
                shown = !want;
                Apply(want);
            }

            var cam = Camera.main;
            float d = cam ? Vector3.Distance(cam.transform.position, transform.position) : 0f;
            bool sunk = health && health.IsDead;
            float flash = WeatherDirector.Flash;
            bool see = sunk || d < SeeRange || flash > 0.35f;
            // Ease in at the edge of sight so it seems to loom out of the dark.
            fade = Mathf.MoveTowards(fade, see ? 1f : 0f, Time.deltaTime * 2.5f);
            Apply(fade > 0.02f);
            if (glow) glow.intensity = see && !sunk ? Mathf.Lerp(0f, 2.5f, Mathf.InverseLerp(SeeRange, SeeRange * 0.4f, d)) : 0f;
            if (health) { if (fade > 0.5f) hidden.Remove(health); else hidden.Add(health); }

            if (!sunk && Time.time >= nextMoan && d < 400f)
            {
                nextMoan = Time.time + Random.Range(7f, 14f);
                Sfx.Play(Sfx.Kind.GhostMoan, transform.position, 0.8f);
            }
        }

        /// <summary>A sickly green glow through the whole ship, so it reads as dead even in the dark.</summary>
        void Tint()
        {
            tinted = true;
            var glowCol = new Color(0.12f, 0.45f, 0.3f);
            foreach (var r in renderers)
            {
                if (r == null) continue;
                foreach (var m in r.materials)
                {
                    owned.Add(m);
                    if (m == null || !m.HasProperty("_EmissionColor")) continue;
                    m.EnableKeyword("_EMISSION");
                    m.SetColor("_EmissionColor", glowCol);
                }
            }
        }

        void Apply(bool on)
        {
            if (on == shown) return;
            shown = on;
            foreach (var r in renderers) if (r) r.enabled = on;
        }
    }
}
