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

        /// <summary>A client's copy: the host moves it and decides who gets it.</summary>
        [HideInInspector] public bool remote;
        [HideInInspector] public Vector3 netTarget;

        public static LootCrate Spawn(Vector3 pos, int amount = 1)
        {
            // Loot is the host's to hand out; clients make crates only when the host says so.
            if (Net.IsClient && !Net.Replaying) return null;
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
            if (Net.IsServing) NetSession.Instance.HostSpawnedCrate(crate);
            return crate;
        }

        void Start()
        {
            spawnTime = Time.time;
            phase = Random.value * 10f;
        }

        void Update()
        {
            if (!remote && Time.time - spawnTime > lifetime) { Destroy(gameObject); return; }

            Vector3 p = transform.position;
            if (remote)
            {
                Vector3 goal = new Vector3(netTarget.x, p.y, netTarget.z);
                p = Vector3.Lerp(p, goal, 1f - Mathf.Exp(-12f * Time.deltaTime));
            }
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
                RunLog.PostFor(best, $"+{taken} cargo  ({best.Cargo}/{best.Capacity})", new Color(0.6f, 0.9f, 1f));
                best.AddXP((best.loadout.salvager ? 9f : 3f) * taken, "Loot");
                if (best.loadout.salvager) best.Health.Heal(best.Health.maxHealth * 0.03f * taken);
                Sfx.Play(Sfx.Kind.Loot, p, 0.7f);
                if (best.IsLocal) Sfx.Play(Sfx.Kind.Sparkle, p, 0.5f);
                FX.Splash(p, 0.5f, true);
                FX.Sparkle(p + Vector3.up * 1.5f, 1f);
                amount -= taken;
                if (amount <= 0) { Destroy(gameObject); return; }
                return;
            }
            // Reel it in: it speeds up as it comes, and keeps pace with the ship.
            var rb = best.GetComponent<Rigidbody>();
            var pup = best.GetComponent<NetPuppet>();
            Vector3 v = pup ? pup.Velocity : rb ? rb.linearVelocity : Vector3.zero;
            Vector3 shipV = new Vector3(v.x, 0f, v.z);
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
