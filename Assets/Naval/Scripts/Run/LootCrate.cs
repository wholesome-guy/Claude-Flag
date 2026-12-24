using UnityEngine;

namespace Naval
{
    /// <summary>Floating cargo. Sail through it to haul it aboard, if your hold has room.</summary>
    public class LootCrate : MonoBehaviour
    {
        public int amount = 1;
        public float pickupRadius = 10f;
        public float lifetime = 240f;

        float spawnTime, phase;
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
            foreach (var c in Captain.All)
            {
                if (c.IsSunk) continue;
                var col = c.GetComponent<BoxCollider>();
                Vector3 nearest = col ? col.ClosestPoint(p) : c.transform.position;
                if ((nearest - p).sqrMagnitude > pickupRadius * pickupRadius) continue;
                if (c.Cargo >= c.Capacity) continue;
                int taken = c.AddCargo(amount);
                RunLog.Post($"+{taken} cargo  ({c.Cargo}/{c.Capacity})", new Color(0.6f, 0.9f, 1f));
                c.AddXP(3f * taken, "Loot");
                Sfx.Play(Sfx.Kind.Wood, p, 0.6f);
                FX.Splash(p, 0.5f);
                amount -= taken;
                if (amount <= 0) { Destroy(gameObject); return; }
            }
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
