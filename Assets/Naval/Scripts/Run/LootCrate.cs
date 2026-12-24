using UnityEngine;

namespace Naval
{
    /// <summary>Floating cargo. Sail near it and it's pulled aboard, if your hold has room.</summary>
    public class LootCrate : MonoBehaviour
    {
        public int amount = 1;
        [Tooltip("Hauled aboard within this distance of the hull.")]
        public float pickupRadius = 6f;
        [Tooltip("Pulled toward a ship within this distance of its hull (times the captain's loot-pull upgrades).")]
        public float pullRadius = 45f;
        public float lifetime = 240f;

        float spawnTime, phase, pullSpeed;
        Transform visual;

        public static LootCrate Spawn(Vector3 pos, int amount = 1)
        {
            var go = new GameObject("Loot Crate");
            go.transform.position = new Vector3(pos.x, OceanWaves.SeaLevel, pos.z);
            var crate = go.AddComponent<LootCrate>();
            crate.amount = amount;

            var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(box.GetComponent<Collider>());
            box.name = "Crate";
            box.transform.SetParent(go.transform, false);
            box.transform.localScale = new Vector3(1.6f, 1.1f, 1.2f);
            box.GetComponent<MeshRenderer>().sharedMaterial = ShipMaterials.Lit(new Color(0.55f, 0.38f, 0.18f), 0.2f);
            // Gold glint on top so it reads from far away.
            var glint = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(glint.GetComponent<Collider>());
            glint.transform.SetParent(box.transform, false);
            glint.transform.localPosition = new Vector3(0f, 0.6f, 0f);
            glint.transform.localScale = new Vector3(0.5f, 0.35f, 0.6f);
            glint.GetComponent<MeshRenderer>().sharedMaterial = ShipMaterials.Emissive(new Color(1f, 0.8f, 0.25f), 3f);
            crate.visual = box.transform;
            return crate;
        }

        void Start()
        {
            spawnTime = Time.time;
            phase = Random.value * 10f;
        }

        void Update()
        {
            if (Time.time - spawnTime > lifetime) { Destroy(gameObject); return; }

            Vector3 p = transform.position;
            p.y = OceanWaves.HeightAt(p) + 0.1f + Mathf.Sin(Time.time * 1.7f + phase) * 0.12f;
            transform.position = p;
            if (visual) visual.localRotation = Quaternion.Euler(Mathf.Sin(Time.time + phase) * 8f, Time.time * 20f + phase * 30f, 0f);

            if (!Net.IsAuthority) return;

            // The nearest captain with room in the hold pulls the crate in.
            Captain best = null;
            float bestD = float.MaxValue;
            Vector3 bestPoint = p;
            foreach (var c in Captain.All)
            {
                if (c.IsSunk || c.Cargo >= c.Capacity) continue;
                var col = c.GetComponent<BoxCollider>();
                Vector3 nearest = col ? col.ClosestPoint(p) : c.transform.position;
                float d = Vector3.Distance(new Vector3(nearest.x, 0f, nearest.z), new Vector3(p.x, 0f, p.z));
                if (d > pullRadius * c.loadout.lootPullMul || d >= bestD) continue;
                bestD = d; best = c; bestPoint = nearest;
            }
            if (best == null) { pullSpeed = 0f; return; }

            if (bestD <= pickupRadius)
            {
                int taken = best.AddCargo(amount);
                RunLog.Post($"+{taken} cargo  ({best.Cargo}/{best.Capacity})", new Color(0.6f, 0.9f, 1f));
                best.AddXP(3f * taken, "Loot");
                Sfx.Play(Sfx.Kind.Wood, p, 0.6f);
                FX.Splash(p, 0.5f);
                amount -= taken;
                if (amount <= 0) { Destroy(gameObject); return; }
                return;
            }
            // Reel it in: it speeds up as it comes, and keeps pace with the ship.
            var rb = best.GetComponent<Rigidbody>();
            Vector3 shipV = rb ? new Vector3(rb.linearVelocity.x, 0f, rb.linearVelocity.z) : Vector3.zero;
            pullSpeed = Mathf.Min(pullSpeed + Time.deltaTime * 30f, 45f);
            Vector3 to = new Vector3(bestPoint.x - p.x, 0f, bestPoint.z - p.z).normalized;
            transform.position += (to * pullSpeed + shipV) * Time.deltaTime;
        }

        /// <summary>Scatter <paramref name="count"/> crates around a point.</summary>
        public static void Scatter(Vector3 center, int count, float radius = 12f)
        {
            for (int i = 0; i < count; i++)
            {
                Vector2 r = Random.insideUnitCircle * radius;
                Spawn(center + new Vector3(r.x, 0f, r.y));
            }
        }
    }
}
