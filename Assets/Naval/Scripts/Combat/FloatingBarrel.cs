using System.Collections.Generic;
using UnityEngine;

namespace Naval
{
    /// <summary>
    /// A barrel dropped over the stern: it bobs on the swell as a mine and goes off when an enemy ship
    /// comes close (or after a while).
    /// <list type="bullet">
    /// <item>Fragment barrel: a big blast of splinters and nails.</item>
    /// <item>Fire barrel: sets everything nearby burning, and lights any oil on the water.</item>
    /// <item>Oil barrel: spills a slick; ships in it slide and lose their steering (see ShipController.Oil).</item>
    /// </list>
    /// Every machine floats its own copy; only the host's (not <see cref="visualOnly"/>) does damage.
    /// </summary>
    public class FloatingBarrel : MonoBehaviour
    {
        public const float TriggerRadius = 11f, Life = 25f;

        Projectile.Kind kind;
        float damage, born;
        int team;
        Health owner;
        bool visualOnly;
        Vector3 drift;

        static readonly List<Health> scratch = new();

        public static void Spawn(Projectile.Kind kind, Vector3 at, float damage, int team, Health owner, bool visualOnly)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = kind + " (floating)";
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.localScale = new Vector3(1.3f, 0.75f, 1.3f);
            var mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = ShipMaterials.Lit(Projectile.BarrelColor(kind), 0.2f);
            // An iron hoop, so it reads as a barrel and not a buoy.
            var hoop = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Object.DestroyImmediate(hoop.GetComponent<Collider>());
            hoop.transform.SetParent(go.transform, false);
            hoop.transform.localScale = new Vector3(1.06f, 0.08f, 1.06f);
            hoop.GetComponent<MeshRenderer>().sharedMaterial = ShipMaterials.Lit(new Color(0.1f, 0.1f, 0.1f), 0.5f);
            go.transform.position = at;
            go.transform.rotation = Quaternion.Euler(90f, Random.value * 360f, 0f);
            var b = go.AddComponent<FloatingBarrel>();
            b.kind = kind; b.damage = damage; b.team = team; b.owner = owner; b.visualOnly = visualOnly;
            b.born = Time.time;
            b.drift = new Vector3(Random.Range(-0.4f, 0.4f), 0f, Random.Range(-0.4f, 0.4f));
        }

        void Update()
        {
            Vector3 p = transform.position + drift * Time.deltaTime;
            p.y = OceanWaves.HeightAt(p) + 0.2f + Mathf.Sin(Time.time * 2.3f + born) * 0.12f;
            transform.position = p;
            transform.Rotate(0f, 0f, 25f * Time.deltaTime, Space.Self);

            bool go = Time.time - born > Life;
            if (!go)
                foreach (var h in Health.All)
                {
                    if (h == null || h.IsDead || h.team == team) continue;
                    var col = h.GetComponent<Collider>();
                    Vector3 c = col ? col.ClosestPoint(p) : h.transform.position;
                    c.y = p.y;
                    if ((c - p).sqrMagnitude < TriggerRadius * TriggerRadius) { go = true; break; }
                }
            if (go)
            {
                Detonate(kind, p, damage, team, owner, visualOnly);
                Destroy(gameObject);
            }
        }

        /// <summary>A barrel goes off here.</summary>
        public static void Detonate(Projectile.Kind kind, Vector3 at, float damage, int team, Health owner, bool visualOnly)
        {
            switch (kind)
            {
                case Projectile.Kind.BarrelFire:
                    FX.Explosion(at + Vector3.up, 1.6f);
                    FX.Splash(at, 1.4f, true);
                    Area(at, 12f, damage * 0.45f, team, owner, visualOnly, true);
                    OilSlick.IgniteNear(at, 18f);
                    OilSlick.Spawn(at, 9f, 7f, true, team, owner, visualOnly);   // a pool of burning pitch
                    break;
                case Projectile.Kind.BarrelOil:
                    FX.Splash(at, 1.6f);
                    OilSlick.Spawn(at, 17f, 18f, false, team, owner, visualOnly);
                    break;
                default:
                    FX.Explosion(at + Vector3.up, 2.3f);
                    FX.Splash(at, 2f);
                    FX.Splinters(at + Vector3.up, Vector3.up, 1.6f);
                    Area(at, 14f, damage, team, owner, visualOnly, false);
                    break;
            }
        }

        static void Area(Vector3 at, float radius, float damage, int team, Health owner, bool visualOnly, bool fire)
        {
            if (visualOnly || damage <= 0f) return;
            scratch.Clear();
            foreach (var col in Physics.OverlapSphere(at, radius, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                var h = col.GetComponentInParent<Health>();
                if (h == null || h.IsDead || scratch.Contains(h) || !h.CanBeHurtBy(team, owner)) continue;
                scratch.Add(h);
                float d = Vector3.Distance(at, col.ClosestPoint(at));
                h.TakeDamage(damage * Mathf.Lerp(0.4f, 1f, Mathf.Clamp01(1f - d / radius)), at, owner);
                if (fire) Burning.Ignite(h, owner);
            }
        }
    }
}
