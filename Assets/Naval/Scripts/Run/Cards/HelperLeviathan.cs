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
                // Every segment is placed, even the ones still under water: the body tube runs through all of them,
                // and one left behind from the last strike stretched the body across the sea to it.
                seg.position = ArcPoint(s);
                if (!show) continue;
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

        /// <summary>The path along the arc (0..1). Before 0 the body trails back and down under the water, past 1 it
        /// carries on down the way it dived, so the hidden part of the body stays close behind instead of bunching.</summary>
        Vector3 ArcPoint(float s)
        {
            if (s < 0f) return ArcEnd(0f) - strikeDir * (-s * ArcLength) + Vector3.down * (-s * 22f);
            if (s > 1f) return ArcEnd(1f) + strikeDir * ((s - 1f) * ArcLength) + Vector3.down * ((s - 1f) * 22f);
            return ArcEnd(s);
        }

        Vector3 ArcEnd(float s)
        {
            float a = s * Mathf.PI;
            Vector3 p = strikeFrom + strikeDir * (ArcLength * 0.5f * (1f - Mathf.Cos(a)));
            p.y = OceanWaves.SeaLevel - 3f + (ArcHeight + 3f) * Mathf.Sin(a);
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
        /// The serpent's look under <paramref name="parent"/>: the kit's sculpted head, dorsal sails, back plates and
        /// tail (world_creatures.py) on one smooth body tube.
        /// Returns its body segments head first; the animation places each one along the arc.
        /// </summary>
        public static List<Transform> BuildSerpentVisual(Transform parent)
        {
            // The body tube wears the head's own colours.
            var skin = ShipMaterials.Lit(new Color32(0x1f, 0x6b, 0x6e, 255), 0.35f);
            var belly = ShipMaterials.Lit(new Color32(0xd0, 0xbb, 0x78, 255), 0.35f);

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
                // The body itself is one smooth tube through all the segments (SerpentBody); a segment only
                // carries what sticks out of it.
                if (i == 0) Piece("SerpentHead", seg, 1f);
                else if (i == count - 1) Piece("SerpentTail", seg, 1f);
                else
                {
                    Piece("SerpentPlates", seg, r);
                    Piece("SerpentFin", seg, r);
                }
            }
            SerpentBody.Create(parent, list, radii, skin, belly);
            parent.gameObject.SetActive(false);
            return list;
        }

        static void Piece(string name, Transform seg, float scale)
            => ShipKit.Spawn(name, seg, Vector3.zero, Quaternion.identity, Vector3.one * scale, KitPalette.For, name);
    }
}
