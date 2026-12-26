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
        public const float Period = 10f, Reach = 170f, BaseDamage = 50f;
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

        void OnDestroy()
        {
            if (rig) Destroy(rig.gameObject);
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
            target.TakeDamage(dmg, target.transform.position + Vector3.up * 2f, captain.Health);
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
                    Part(seg, PrimitiveType.Sphere, skin, new Vector3(0f, 0.2f, 0.6f), new Vector3(2.6f, 2.2f, 4.2f));
                    // Long snout and open lower jaw.
                    Part(seg, PrimitiveType.Cube, skin, new Vector3(0f, 0.5f, 2.9f), new Vector3(1.8f, 0.9f, 2.8f));
                    var jaw = Part(seg, PrimitiveType.Cube, belly, new Vector3(0f, -0.6f, 2.5f), new Vector3(1.5f, 0.5f, 2.6f));
                    jaw.localRotation = Quaternion.Euler(22f, 0f, 0f);
                    // Teeth along the upper jaw.
                    for (int t = 0; t < 4; t++)
                        for (int side = -1; side <= 1; side += 2)
                        {
                            var tooth = Part(seg, PrimitiveType.Cube, horn, new Vector3(side * 0.7f, 0.05f, 2f + t * 0.6f), new Vector3(0.18f, 0.5f, 0.18f));
                            tooth.localRotation = Quaternion.Euler(0f, 0f, 45f);
                        }
                    // Swept-back horns, glowing eyes, a frilled crest.
                    for (int side = -1; side <= 1; side += 2)
                    {
                        var h = Part(seg, PrimitiveType.Cube, horn, new Vector3(side * 0.8f, 1.4f, -0.6f), new Vector3(0.35f, 0.35f, 2.6f));
                        h.localRotation = Quaternion.Euler(-28f, side * 14f, 0f);
                        Part(seg, PrimitiveType.Sphere, eye, new Vector3(side * 1.05f, 0.75f, 1.3f), Vector3.one * 0.5f);
                        var frill = Part(seg, PrimitiveType.Cube, fin, new Vector3(side * 1.4f, 0.3f, -0.4f), new Vector3(0.1f, 1.6f, 1.4f));
                        frill.localRotation = Quaternion.Euler(0f, side * 30f, side * 35f);
                    }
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
