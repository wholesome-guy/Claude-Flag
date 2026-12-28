using System.Collections.Generic;
using UnityEngine;

namespace Naval
{
    /// <summary>
    /// Helper Leviathan card (and the Serpent Egg / Leviathan Pearl trinkets): a sea serpent that bursts up
    /// under the nearest enemy every few seconds, arcs over it and dives.
    /// No messages of its own: the strikes follow the host's clock, so every machine shows the serpent at
    /// the same moment for the same captain, and only the host does the damage and the knock.
    /// The look is built in <see cref="BuildSerpentVisual"/> alone, so a real model can replace it.
    /// </summary>
    public class HelperLeviathan : MonoBehaviour
    {
        public const float Period = 16f, Reach = 170f, BaseDamage = 50f;   // 16 s (was 10): the serpent sits outside the crew-value scaling
        const float Duration = 2.4f, ArcHeight = 16f, ArcLength = 34f;

        Captain captain;
        long lastStrike = long.MinValue;
        Transform rig;
        List<Transform> segments;
        float strikeStart = -99f;
        Vector3 strikeFrom, strikeDir;
        Health strikeTarget;
        bool hitDone, diveSplashed;
        float offset;

        void Awake() => captain = GetComponent<Captain>();

        void Start() => offset = (NetId.IdOf(captain) % 7) * 1.37f;

        void OnDestroy() => FreeRig(rig);

        /// <summary>Destroy a serpent rig and the one-off meshes it made (tubes and fans; blobs are a shared cache).</summary>
        public static void FreeRig(Transform rig)
        {
            if (!rig) return;
            foreach (var mf in rig.GetComponentsInChildren<MeshFilter>(true))
                if (mf.sharedMesh && (mf.sharedMesh.name == "Tube" || mf.sharedMesh.name == "Fan")) Destroy(mf.sharedMesh);
            Destroy(rig.gameObject);
        }

        /// <summary>The host's clock (clients estimate it), so every machine strikes together.</summary>
        static double HostTime => Net.IsClient ? NetSession.RemoteNow(Unity.Netcode.NetworkManager.ServerClientId) : Time.timeAsDouble;

        void Update()
        {
            if (!captain) return;
            var L = captain.loadout;
            if (L.leviathan > 0f && !captain.IsSunk)
            {
                float period = Period / Mathf.Max(0.25f, L.leviathanRate);
                long k = (long)System.Math.Floor((HostTime + offset) / period);
                if (lastStrike == long.MinValue) lastStrike = k;   // the first strike comes a full period after joining
                if (k != lastStrike)
                {
                    lastStrike = k;
                    if (Time.time - strikeStart > Duration) TryStrike();
                }
            }
            Animate();
        }

        void TryStrike()
        {
            Health best = null;
            float bestD = Reach;
            Vector3 p = transform.position;
            foreach (var h in Health.All)
            {
                if (h == null || h.IsDead || h.team == captain.Health.team || h.GetComponent<Captain>()) continue;
                if (ShipAbility.Protected(h) || DramaticEntry.Protects(h)) continue;   // dived or mid-entrance: nothing to bite
                float d = Ballistics.FlatDistance(h.transform.position, p);
                if (d < bestD) { bestD = d; best = h; }
            }
            if (best == null) return;

            strikeTarget = best;
            strikeDir = Ballistics.Flat(best.transform.position - p);
            if (strikeDir.sqrMagnitude < 0.01f) strikeDir = transform.forward;
            strikeDir = Ballistics.Flat(strikeDir).normalized;
            // Rises just short of the ship, so its jaws come up under the hull.
            strikeFrom = best.transform.position - strikeDir * 6f;
            strikeFrom.y = OceanWaves.SeaLevel;
            strikeStart = Time.time;
            hitDone = diveSplashed = false;

            if (rig == null)
            {
                rig = new GameObject($"Helper Leviathan ({captain.displayName})").transform;
                segments = BuildSerpentVisual(rig);
            }
            rig.gameObject.SetActive(true);
            FX.Splash(strikeFrom, 2.6f);
            FX.FoamPatch(strikeFrom, 12f, 10, new Vector2(2f, 4f));
            Sfx.Play(Sfx.Kind.WaveRoar, strikeFrom, 0.8f);
        }

        void Animate()
        {
            if (rig == null || !rig.gameObject.activeSelf) return;
            float t = (Time.time - strikeStart) / Duration;
            if (t >= 1f) { rig.gameObject.SetActive(false); return; }

            // The arc follows the target for the first moment, then stays put.
            if (!hitDone && strikeTarget != null && !strikeTarget.IsDead)
            {
                Vector3 to = strikeTarget.transform.position - strikeDir * 6f;
                strikeFrom = new Vector3(to.x, OceanWaves.SeaLevel, to.z);
            }

            // The body slides along one arc out of the sea and back in: segments off either end are under water.
            int n = segments.Count;
            const float spacing = 0.045f;
            float head = Mathf.SmoothStep(0f, 1f, t) * (1f + spacing * n) - 0.02f;
            for (int i = 0; i < n; i++)
            {
                float s = head - i * spacing;
                var seg = segments[i];
                bool show = s > -0.02f && s < 1.02f;
                if (seg.gameObject.activeSelf != show) seg.gameObject.SetActive(show);
                if (!show) continue;
                seg.position = ArcPoint(s);
                Vector3 tangent = ArcPoint(s + 0.01f) - ArcPoint(s - 0.01f);
                if (tangent.sqrMagnitude > 1e-4f)
                    seg.rotation = Quaternion.LookRotation(tangent, Vector3.up) * Quaternion.Euler(0f, 0f, Mathf.Sin(Time.time * 6f + i) * 6f);
            }

            if (!hitDone && head >= 0.12f)
            {
                hitDone = true;
                Strike();
            }
            if (!diveSplashed && head >= 1f)
            {
                diveSplashed = true;
                Vector3 end = ArcPoint(1f);
                end.y = OceanWaves.SeaLevel;
                FX.Splash(end, 2.2f);
            }
        }

        Vector3 ArcPoint(float s)
        {
            float a = Mathf.Clamp01(s) * Mathf.PI;
            Vector3 p = strikeFrom + strikeDir * (ArcLength * 0.5f * (1f - Mathf.Cos(a)));
            p.y = OceanWaves.SeaLevel - 3f + (ArcHeight + 3f) * Mathf.Sin(a);
            if (s < 0f || s > 1f) p.y -= 4f;
            return p;
        }

        /// <summary>The bite: everyone sees the burst, the host deals the damage and the knock.</summary>
        void Strike()
        {
            var target = strikeTarget;
            Vector3 at = strikeFrom + strikeDir * 4f;
            FX.Splash(at, 3.2f);
            FX.Spout(at, 1.6f);
            Sfx.Play(Sfx.Kind.Splash, at, 1f);
            Sfx.Play(Sfx.Kind.Wood, at, 0.8f);
            if (!Net.IsAuthority || target == null || target.IsDead || captain == null) return;
            float dmg = BaseDamage * captain.loadout.leviathan * captain.LevelDamageMul;
            target.TakeDamage(dmg, target.transform.position + Vector3.up * 2f, captain.Health, "helper serpent");
            var rb = target.GetComponent<Rigidbody>();
            if (rb)
            {
                rb.AddForce((strikeDir * 7f + Vector3.up * 4f) * rb.mass, ForceMode.Impulse);
                rb.AddTorque(Vector3.Cross(Vector3.up, strikeDir) * rb.mass * 6f, ForceMode.Impulse);
            }
        }

        /// <summary>
        /// The serpent's look: a low-poly sea serpent built from primitives under <paramref name="parent"/>.
        /// Returns its body segments head first; the animation places each one along the arc.
        /// Swap this method out to use a real model.
        /// </summary>
        public static List<Transform> BuildSerpentVisual(Transform parent)
        {
            var skin = ShipMaterials.Lit(new Color(0.08f, 0.36f, 0.38f), 0.55f);
            var belly = ShipMaterials.Lit(new Color(0.75f, 0.68f, 0.42f), 0.4f);
            var fin = ShipMaterials.Lit(new Color(0.85f, 0.3f, 0.18f), 0.3f, true);
            var horn = ShipMaterials.Lit(new Color(0.9f, 0.86f, 0.72f), 0.3f);
            var eye = ShipMaterials.Emissive(new Color(1f, 0.85f, 0.2f), 2.5f);

            var list = new List<Transform>();
            const int count = 18;
            var radii = new float[count];
            for (int i = 0; i < count; i++)
            {
                var seg = new GameObject(i == 0 ? "Head" : "Segment " + i).transform;
                seg.SetParent(parent, false);
                list.Add(seg);
                float k = i / (float)(count - 1);
                // Thick behind the head, tapering to a thin tail.
                float r = i == 0 ? 1.25f : Mathf.Lerp(2.3f, 0.3f, k) * (1f + 0.15f * Mathf.Sin(k * Mathf.PI));
                if (i == 1) r *= 0.72f;   // a neck that swells into the body
                else if (i == 2) r *= 0.9f;
                radii[i] = r;
                if (i == 0)
                {
                    BuildSerpentHead(seg, skin, belly, fin, horn, eye);
                    continue;
                }
                // The body itself is one smooth tube through all the segments (SerpentBody); a segment only
                // carries what sticks out of it.
                // A dorsal fin on every other segment, and a forked tail at the end.
                if (i % 2 == 1 && i < count - 1)
                {
                    var f = Part(seg, PrimitiveType.Cube, fin, new Vector3(0f, r * 1.05f, -r * 0.2f), new Vector3(0.12f, r * 1.1f, r * 1.4f));
                    f.localRotation = Quaternion.Euler(-25f, 0f, 0f);
                }
                if (i == count - 1)
                    for (int side = -1; side <= 1; side += 2)
                    {
                        var tail = Part(seg, PrimitiveType.Cube, fin, new Vector3(side * 0.9f, 0f, -1.2f), new Vector3(1.8f, 0.12f, 1.4f));
                        tail.localRotation = Quaternion.Euler(0f, side * 35f, 0f);
                    }
            }
            SerpentBody.Create(parent, list, radii, skin, belly);
            parent.gameObject.SetActive(false);
            return list;
        }

        /// <summary>
        /// The serpent's head, all smooth shapes: a skull tapering to a long snout, an open jaw of fangs, scowling
        /// brow ridges over slit eyes, swept-back horns and spined cheek frills. Built round the body tube's open
        /// front end (radius 1.25 at the head segment), which the skull covers.
        /// </summary>
        static void BuildSerpentHead(Transform seg, Material skin, Material belly, Material fin, Material horn, Material eye)
        {
            var mouth = ShipMaterials.Lit(new Color(0.35f, 0.05f, 0.08f), 0.5f);
            var dark = ShipMaterials.Lit(new Color(0.03f, 0.03f, 0.04f), 0.4f);
            Blob(seg, skin, new Vector3(0f, 0.15f, 0.5f), new Vector3(2.9f, 2.6f, 3.6f), 2.2f, 0.75f, 0.8f);
            // Upper snout, pitched a touch down, with nostril ridges at the tip.
            Blob(seg, skin, new Vector3(0f, 0.35f, 2.2f), new Vector3(2.3f, 1.5f, 4.6f), 2.2f, 0.4f, 0.55f, Quaternion.Euler(4f, 0f, 0f));
            for (int side = -1; side <= 1; side += 2)
                Blob(seg, dark, new Vector3(side * 0.2f, 0.62f, 4.15f), new Vector3(0.16f, 0.1f, 0.25f), 2f, 1f, 1f);
            // Gaping mouth and the lower jaw, hinged open.
            Blob(seg, mouth, new Vector3(0f, -0.25f, 1.9f), new Vector3(1.6f, 0.7f, 2.8f), 2.2f, 0.6f, 0.8f, Quaternion.Euler(12f, 0f, 0f));
            var jaw = new GameObject("Jaw").transform;
            jaw.SetParent(seg, false);
            jaw.localPosition = new Vector3(0f, -0.35f, 0.7f);
            jaw.localRotation = Quaternion.Euler(26f, 0f, 0f);
            Blob(jaw, belly, new Vector3(0f, -0.15f, 1.5f), new Vector3(1.7f, 0.6f, 3.2f), 2.3f, 0.55f, 0.75f);
            for (int side = -1; side <= 1; side += 2)
            {
                // Upper fangs, longest at the front, and smaller teeth up from the jaw.
                for (int t = 0; t < 4; t++)
                {
                    float f = t / 3f;
                    float z = Mathf.Lerp(1.5f, 3.7f, f), x = side * Mathf.Lerp(0.82f, 0.36f, f);
                    float len = t == 2 ? 1.1f : 0.55f;
                    Cone(seg, horn, new Vector3(x, 0.05f - 0.15f * f, z), new Vector3(x * 1.05f, 0.05f - 0.15f * f - len, z + 0.15f), t == 2 ? 0.17f : 0.13f);
                }
                for (int t = 0; t < 3; t++)
                {
                    float f = t / 2f;
                    float z = Mathf.Lerp(1.2f, 2.7f, f), x = side * Mathf.Lerp(0.68f, 0.4f, f);
                    Cone(jaw, horn, new Vector3(x, 0f, z), new Vector3(x, t == 1 ? 0.85f : 0.5f, z + 0.1f), 0.12f);
                }
                // A heavy brow ridge slanting down to the snout, over a burning slit eye.
                Blob(seg, skin, new Vector3(side * 0.72f, 0.98f, 1.2f), new Vector3(0.7f, 0.5f, 2.6f), 2.2f, 0.45f, 0.6f, Quaternion.Euler(10f, -side * 10f, side * 20f));
                Blob(seg, dark, new Vector3(side * 0.98f, 0.72f, 1.45f), new Vector3(0.4f, 0.42f, 0.8f), 2.2f, 0.8f, 0.8f, Quaternion.Euler(0f, side * 15f, side * 12f));
                Blob(seg, eye, new Vector3(side * 1.05f, 0.73f, 1.5f), new Vector3(0.32f, 0.3f, 0.62f), 2.2f, 0.7f, 0.8f, Quaternion.Euler(0f, side * 15f, side * 12f));
                Blob(seg, dark, new Vector3(side * 1.16f, 0.73f, 1.55f), new Vector3(0.08f, 0.26f, 0.12f), 2.2f, 1f, 1f);
                // Swept-back horns: a long pair from the brow and a short pair below.
                Horn(seg, horn, new Vector3(side * 0.6f, 1.2f, 0.4f), new Vector3(side * 1.0f, 1.8f, -1.2f), new Vector3(side * 1.35f, 1.6f, -3.1f), 0.32f);
                Horn(seg, horn, new Vector3(side * 1.05f, 0.75f, 0f), new Vector3(side * 1.5f, 0.9f, -0.9f), new Vector3(side * 1.75f, 0.6f, -1.9f), 0.2f);
                // A spined frill fanning out behind each cheek.
                // The membrane is a fan stretched between the spines, its edge scalloped between their tips.
                var frillRoot = new Vector3(side * 1.1f, 0.05f, 0f);
                var rim = new List<Vector3>();
                for (int sp = 0; sp < 5; sp++)
                {
                    float a = Mathf.Lerp(-40f, 60f, sp / 4f) * Mathf.Deg2Rad;
                    var tip = frillRoot + new Vector3(side * (0.9f + 0.3f * Mathf.Cos(a)), Mathf.Sin(a) * 1.7f, -1.3f - 0.15f * sp);
                    Horn(seg, horn, frillRoot, Vector3.Lerp(frillRoot, tip, 0.5f) + new Vector3(side * 0.15f, 0f, 0f), tip, 0.09f);
                    if (sp > 0) rim.Add(Vector3.Lerp(frillRoot, (tip + rim[rim.Count - 1]) * 0.5f, 0.75f));
                    rim.Add(tip);
                }
                Fan(seg, fin, frillRoot, rim);
            }
            // A short crest of spines down the back of the skull.
            for (int t = 0; t < 3; t++)
            {
                var r = new Vector3(0f, 1.25f - t * 0.05f, 0.9f - t * 0.75f);
                Cone(seg, fin, r, r + new Vector3(0f, 0.75f - t * 0.1f, -0.6f), 0.18f);
            }
        }

        static Transform MeshPart(Transform parent, Mesh mesh, Material mat, Vector3 pos, Vector3 scale, Quaternion rot)
        {
            var go = new GameObject("Head Part");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = rot;
            go.transform.localScale = scale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            return go.transform;
        }

        static void Blob(Transform parent, Material mat, Vector3 pos, Vector3 size, float power, float taperX, float taperY, Quaternion? rot = null)
            => MeshPart(parent, ShipOrnaments.BlobMesh(power, taperX, taperY), mat, pos, size, rot ?? Quaternion.identity);

        /// <summary>A flat fan of triangles from <paramref name="root"/> through the <paramref name="rim"/> points (a double-sided material shows both faces).</summary>
        static void Fan(Transform parent, Material mat, Vector3 root, List<Vector3> rim)
        {
            var v = new List<Vector3> { root };
            v.AddRange(rim);
            var t = new List<int>();
            for (int i = 1; i < v.Count - 1; i++) { t.Add(0); t.Add(i); t.Add(i + 1); }
            var m = new Mesh { name = "Fan" };
            m.SetVertices(v);
            m.SetTriangles(t, 0);
            m.RecalculateNormals();
            m.RecalculateBounds();
            MeshPart(parent, m, mat, Vector3.zero, Vector3.one, Quaternion.identity);
        }

        static void Cone(Transform parent, Material mat, Vector3 a, Vector3 b, float r)
            => MeshPart(parent, ShipOrnaments.TubeMesh(new[] { a, b }, f => Mathf.Lerp(r, 0.001f, f), 7), mat, Vector3.zero, Vector3.one, Quaternion.identity);

        static void Horn(Transform parent, Material mat, Vector3 a, Vector3 bend, Vector3 tip, float r)
            => MeshPart(parent, ShipOrnaments.TubeMesh(ShipOrnaments.Bez(a, Vector3.Lerp(a, bend, 0.7f), Vector3.Lerp(bend, tip, 0.3f), tip, 8), f => Mathf.Lerp(r, 0.001f, f), 7),
                mat, Vector3.zero, Vector3.one, Quaternion.identity);

        static Transform Part(Transform parent, PrimitiveType type, Material mat, Vector3 pos, Vector3 scale)
        {
            var go = GameObject.CreatePrimitive(type);
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            return go.transform;
        }
    }
}
