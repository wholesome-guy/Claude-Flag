using System.Collections.Generic;
using UnityEngine;

namespace Naval
{
    /// <summary>
    /// A slick of oil (from an oil barrel) or burning pitch (a fire barrel) on the water. Ships inside
    /// an oil slick lose their grip and steering. Fire lights a slick: then it burns everything in it.
    /// Each machine applies the slip to the ships it steers itself (its own captain, and the AI on the host);
    /// only the host deals burn damage.
    /// </summary>
    public class OilSlick : MonoBehaviour
    {
        static readonly List<OilSlick> all = new();

        float radius, life, born;
        bool burning, visualOnly;
        int team;
        Health owner;
        MeshRenderer disc;
        readonly List<ParticleSystem> flames = new();
        float nextBurn;

        public static void Spawn(Vector3 at, float radius, float life, bool burning, int team, Health owner, bool visualOnly)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = burning ? "Burning Pitch" : "Oil Slick";
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.position = new Vector3(at.x, OceanWaves.HeightAt(at) + 0.15f, at.z);
            go.transform.localScale = new Vector3(radius * 2f, 0.02f, radius * 2f);
            var s = go.AddComponent<OilSlick>();
            s.radius = radius; s.life = life; s.born = Time.time; s.team = team; s.owner = owner; s.visualOnly = visualOnly;
            s.disc = go.GetComponent<MeshRenderer>();
            s.disc.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            s.SetBurning(burning);
        }

        /// <summary>Fire near a slick sets it alight.</summary>
        public static void IgniteNear(Vector3 at, float range)
        {
            foreach (var s in all)
                if (s && !s.burning && Ballistics.FlatDistance(s.transform.position, at) < range + s.radius) s.SetBurning(true);
        }

        void OnEnable() => all.Add(this);
        void OnDisable() => all.Remove(this);

        void SetBurning(bool on)
        {
            burning = on;
            disc.sharedMaterial = on ? ShipMaterials.Emissive(new Color(1f, 0.45f, 0.1f), 1.6f) : ShipMaterials.Lit(new Color(0.05f, 0.045f, 0.04f), 0.9f);
            if (on && flames.Count == 0)
            {
                int n = Mathf.Clamp(Mathf.RoundToInt(radius / 3f), 3, 7);
                for (int i = 0; i < n; i++)
                {
                    var holder = new GameObject("Flame").transform;
                    holder.SetParent(transform.parent, false);
                    Vector2 r = Random.insideUnitCircle * radius * 0.7f;
                    holder.position = transform.position + new Vector3(r.x, 0.3f, r.y);
                    flames.Add(FX.CreateFire(holder, Vector3.zero, 1.6f));
                }
                // Burning slicks don't last as long.
                life = Mathf.Min(life, Time.time - born + 9f);
            }
        }

        void Update()
        {
            float age = Time.time - born;
            if (age > life) { Cleanup(); return; }
            Vector3 c = transform.position;
            c.y = OceanWaves.HeightAt(c) + 0.15f;
            transform.position = c;
            // Spread out a little and fade at the end.
            float grow = Mathf.Lerp(0.85f, 1.1f, Mathf.Clamp01(age / 3f));
            float fade = Mathf.Clamp01((life - age) / 2f);
            transform.localScale = new Vector3(radius * 2f * grow, 0.02f, radius * 2f * grow) * Mathf.Lerp(0.6f, 1f, fade);

            float r = radius * grow * Mathf.Lerp(0.6f, 1f, fade);   // the size you see
            bool burnTick = burning && Time.time >= nextBurn;
            if (burnTick) nextBurn = Time.time + 0.5f;
            foreach (var h in Health.All)
            {
                if (h == null || h.IsDead) continue;
                // Measured to the hull: a long ship with its bow in the flames is in them.
                if (Ballistics.FlatDistance(h.transform.position, c) > r + 80f) continue;
                if (Ballistics.HullDistance(h, c) > r) continue;
                var ship = h.GetComponent<ShipController>();
                if (ship && !ship.remote && !burning) ship.Oil(0.7f);
                if (burnTick && !visualOnly && h.CanBeHurtBy(team, owner))
                {
                    Burning.Ticking = true;
                    try { h.TakeDamage(3f, c, owner); } finally { Burning.Ticking = false; }
                    Burning.Ignite(h, owner);
                }
            }
        }

        void Cleanup()
        {
            foreach (var f in flames) if (f) Destroy(f.transform.parent ? f.transform.parent.gameObject : f.gameObject, 0.1f);
            Destroy(gameObject);
        }
    }
}
