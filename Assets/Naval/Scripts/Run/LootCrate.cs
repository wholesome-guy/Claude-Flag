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

            crate.visual = BuildVisual(go.transform).transform;
            if (Net.IsServing) NetSession.Instance.HostSpawnedCrate(crate);
            return crate;
        }

        // ---------- the model ----------

        internal const float CrateW = 1.6f, CrateH = 1.1f, CrateD = 1.2f;
        /// <summary>The lid's hinge (the top back edge): the lid mesh is built around it, so it swings open from there.</summary>
        internal static readonly Vector3 Hinge = new Vector3(0f, CrateH * 0.5f, CrateD * 0.5f);

        static readonly Mesh[] crateMeshes = new Mesh[3];
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { for (int i = 0; i < crateMeshes.Length; i++) crateMeshes[i] = null; }

        /// <summary>A worn plank crate, 1.6 x 1.1 x 1.2 m: one shared mesh, one renderer.</summary>
        internal static GameObject BuildVisual(Transform parent)
        {
            var box = new GameObject("Crate");
            box.transform.SetParent(parent, false);
            box.AddComponent<MeshFilter>().sharedMesh = CrateMesh;
            box.AddComponent<MeshRenderer>().sharedMaterials = Materials();
            return box;
        }

        /// <summary>The crate's six materials, in submesh order.</summary>
        internal static Material[] Materials()
        {
            return new[]
            {
                ShipMaterials.Lit(new Color(0.46f, 0.34f, 0.21f), 0.12f),   // planks
                ShipMaterials.Lit(new Color(0.37f, 0.27f, 0.17f), 0.12f),   // darker planks
                ShipMaterials.Lit(new Color(0.58f, 0.49f, 0.35f), 0.1f),    // sun-bleached planks
                ShipMaterials.Lit(new Color(0.25f, 0.17f, 0.1f), 0.15f),    // corner battens
                ShipMaterials.Lit(new Color(0.07f, 0.06f, 0.06f), 0.45f),   // nails, and the dark between the boards
                ShipMaterials.Emissive(new Color(1f, 0.8f, 0.25f), 3f),     // gold label on the lid, so it reads from far away
            };
        }

        static Mesh CrateMesh => PartMesh(0);

        /// <summary>The crate: 0 whole, 1 without its lid, 2 the lid alone (around <see cref="Hinge"/>), for the results screen's crate that opens.</summary>
        internal static Mesh PartMesh(int part)
        {
            {
                if (crateMeshes[part] != null) return crateMeshes[part];
                const float W = CrateW, H = CrateH, D = CrateD, e = 0.13f, proud = 0.03f, gap = 0.028f, thick = 0.05f;
                var v = new System.Collections.Generic.List<Vector3>();
                var n = new System.Collections.Generic.List<Vector3>();
                var subs = new System.Collections.Generic.List<int>[6];
                for (int i = 0; i < subs.Length; i++) subs[i] = new System.Collections.Generic.List<int>();
                var rnd = new System.Random(11);
                float R(float s) => ((float)rnd.NextDouble() - 0.5f) * 2f * s;

                void Box(int sub, Vector3 c, Vector3 s, Quaternion r, bool lid = false)
                {
                    if ((part == 1 && lid) || (part == 2 && !lid)) return;
                    if (part == 2) c -= Hinge;
                    Vector3 h = s * 0.5f;
                    Vector3[] axes = { Vector3.right, Vector3.up, Vector3.forward };
                    for (int ax = 0; ax < 3; ax++)
                        foreach (float sg in new[] { -1f, 1f })
                        {
                            Vector3 N = axes[ax] * sg, U = axes[(ax + 1) % 3], V = axes[(ax + 2) % 3];
                            float hn = h[ax], hu = h[(ax + 1) % 3], hv = h[(ax + 2) % 3];
                            int b = v.Count;
                            v.Add(c + r * (N * hn - U * hu - V * hv));
                            v.Add(c + r * (N * hn + U * hu - V * hv));
                            v.Add(c + r * (N * hn + U * hu + V * hv));
                            v.Add(c + r * (N * hn - U * hu + V * hv));
                            Vector3 wn = r * N;
                            for (int k = 0; k < 4; k++) n.Add(wn);
                            bool flip = Vector3.Dot(Vector3.Cross(v[b + 1] - v[b], v[b + 2] - v[b]), wn) < 0f;
                            if (flip) subs[sub].AddRange(new[] { b, b + 2, b + 1, b, b + 3, b + 2 });
                            else subs[sub].AddRange(new[] { b, b + 1, b + 2, b, b + 2, b + 3 });
                        }
                }

                // A dark core: what you see in the gaps between the boards. Left out of the crate that opens, so it's
                // hollow inside (plank walls and floor) when the lid comes off.
                if (part == 0) Box(4, Vector3.zero, new Vector3(W - 0.1f, H - 0.1f, D - 0.1f), Quaternion.identity);

                // Boards on every face, inside the corner battens, each a little crooked and its own shade.
                Vector3 size = new Vector3(W, H, D);
                for (int ax = 0; ax < 3; ax++)
                    foreach (float sg in new[] { -1f, 1f })
                    {
                        // Boards run along `run`, stacked across `across`.
                        int run = ax == 0 ? 2 : 0, across = ax == 1 ? 2 : 1;
                        int count = ax == 1 ? 5 : 4;
                        float runLen = size[run] - e * 2f + 0.02f, span = size[across] - e * 2f;
                        float w = span / count;
                        for (int i = 0; i < count; i++)
                        {
                            Vector3 c = Vector3.zero, s = Vector3.zero;
                            c[ax] = sg * (size[ax] * 0.5f - thick * 0.5f + R(0.006f));
                            c[across] = -span * 0.5f + w * (i + 0.5f) + R(0.008f);
                            c[run] = R(0.01f);
                            s[ax] = thick;
                            s[across] = w - gap;
                            s[run] = runLen - Mathf.Abs(R(0.02f));
                            Vector3 tiltAxis = Vector3.zero; tiltAxis[ax] = 1f;
                            var r = Quaternion.AngleAxis(R(1.6f), tiltAxis);
                            double pick = rnd.NextDouble();
                            Box(pick < 0.45 ? 0 : pick < 0.8 ? 1 : 2, c, s, r, ax == 1 && sg > 0f);
                        }
                    }

                // Square battens along all twelve edges, standing proud of the boards.
                for (int ax = 0; ax < 3; ax++)
                    foreach (float s1 in new[] { -1f, 1f })
                        foreach (float s2 in new[] { -1f, 1f })
                        {
                            int a1 = (ax + 1) % 3, a2 = (ax + 2) % 3;
                            Vector3 c = Vector3.zero, s = Vector3.zero;
                            c[a1] = s1 * (size[a1] * 0.5f - e * 0.5f + proud);
                            c[a2] = s2 * (size[a2] * 0.5f - e * 0.5f + proud);
                            s[ax] = size[ax] + proud * 2f - (ax == 1 ? e * 0.4f : 0f);
                            s[a1] = e; s[a2] = e;
                            Box(3, c, s, Quaternion.identity, (ax == 0 && s1 > 0f) || (ax == 2 && s2 > 0f));
                        }

                // Nail heads at each face's corners, on the battens.
                for (int ax = 0; ax < 3; ax++)
                    foreach (float sg in new[] { -1f, 1f })
                        foreach (float s1 in new[] { -1f, 1f })
                            foreach (float s2 in new[] { -1f, 1f })
                            {
                                int a1 = (ax + 1) % 3, a2 = (ax + 2) % 3;
                                Vector3 c = Vector3.zero;
                                c[ax] = sg * (size[ax] * 0.5f + proud + 0.008f);
                                c[a1] = s1 * (size[a1] * 0.5f - e * 0.5f + proud);
                                c[a2] = s2 * (size[a2] * 0.5f - e * 1.6f);
                                Box(4, c, Vector3.one * 0.04f, Quaternion.identity, (ax == 1 && sg > 0f) || (ax == 0 && s1 > 0f));
                            }

                // A gold shipping label tacked to the lid.
                Box(5, new Vector3(0.06f, H * 0.5f + 0.015f, -0.04f), new Vector3(0.6f, 0.04f, 0.42f), Quaternion.Euler(0f, 6f, 0f), true);

                var mesh = new Mesh { name = part == 0 ? "Loot Crate" : part == 1 ? "Loot Crate Body" : "Loot Crate Lid" };
                mesh.SetVertices(v);
                mesh.SetNormals(n);
                mesh.subMeshCount = subs.Length;
                for (int i = 0; i < subs.Length; i++) mesh.SetTriangles(subs[i], i);
                mesh.RecalculateBounds();
                crateMeshes[part] = mesh;
                return mesh;
            }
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
                if (c.IsSunk || c.Escaped || c.Cargo >= c.Capacity) continue;
                var col = c.Health ? c.Health.HullCollider : null;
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
            var rb = best.Health.Body;
            var pup = best.Health.Puppet;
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
