using System.Collections.Generic;
using UnityEngine;

namespace Naval
{
    /// <summary>
    /// The pirate bay on the haven island: a planked quay along the shore with a tavern, two shops and a crane, piers
    /// with ships moored alongside, rowing boats, landed plunder and lamps, and stilt houses on the hill behind.
    /// Pieces come from the Blender world kit. The quay and the moored ships are solid.
    /// </summary>
    public static class PirateBay
    {
        const float QuayY = 2.7f;
        /// <summary>Each stretch of quay is centred this far from the island's middle (it is 14 m deep).</summary>
        const float QuayZ = 50f;
        const float WingAngle = 27.5f;

        public static void Build(GameObject island, Vector3 toSea)
        {
            // Local space: +z out to sea, y = 0 at the water, origin at the island's middle.
            var bay = new GameObject("Pirate Bay").transform;
            bay.SetParent(island.transform, false);
            bay.localRotation = Quaternion.LookRotation(toSea);

            Transform Stretch(string name, float yaw)
            {
                var t = new GameObject(name).transform;
                t.SetParent(bay, false);
                t.localRotation = Quaternion.Euler(0f, yaw, 0f);
                Put("BayQuay", t, 0f, QuayY, QuayZ, 0f);
                Solid(t, new Vector3(0f, 0f, QuayZ), new Vector3(24f, QuayY * 2f, 14f));
                return t;
            }
            var mid = Stretch("Quay", 0f);
            var left = Stretch("Quay West", -WingAngle);
            var right = Stretch("Quay East", WingAngle);

            // ---- on the quay ----
            Put("BayTavern", mid, -4f, QuayY, 48.2f, 0f);
            Put("BayLamp", mid, 5.5f, QuayY, 55.5f, 0f);
            Put("BayLamp", mid, -10.8f, QuayY, 55.5f, 0f);
            Put("BayCargo", mid, 8.2f, QuayY, 53.2f, 15f);
            Put("BayShopA", left, -2f, QuayY, 47.6f, 0f);
            Put("BayCargo", left, 6.5f, QuayY, 51.5f, 160f);
            Put("BayLamp", left, 3.4f, QuayY, 55.5f, 0f);
            Put("BayShopB", right, -1f, QuayY, 47.6f, 0f);
            Put("BayCrane", right, 7.6f, QuayY, 52.2f, 20f);
            Put("BayLamp", right, -7f, QuayY, 55.5f, 0f);

            // ---- the piers ----
            void Pier(Transform t, float x, int lengths)
            {
                for (int i = 0; i < lengths; i++) Put("BayPier", t, x, QuayY - 0.05f, QuayZ + 12f + i * 10f, 0f);
                Solid(t, new Vector3(x, 0f, QuayZ + 7f + lengths * 5f), new Vector3(5f, QuayY * 2f, lengths * 10f));
                Put("BayLamp", t, x - 2.1f, QuayY, QuayZ + 6f + lengths * 10f, 90f);
            }
            Pier(mid, 0f, 3);
            Pier(left, -4f, 1);

            // ---- ships in harbour ----
            Moor(mid, HullTier.Brig, new Vector3(-8.2f, 0f, 75f), 180f, new Color(0.3f, 0.12f, 0.1f), new Color(0.62f, 0.16f, 0.12f), 11);
            Moor(mid, HullTier.Sloop, new Vector3(7.4f, 0f, 72f), 0f, new Color(0.16f, 0.24f, 0.24f), new Color(0.72f, 0.66f, 0.52f), 12);
            Boat(left, new Vector3(-8.2f, 0f, 62f), 8f, 1);
            Boat(left, new Vector3(0.4f, 0f, 63.5f), -12f, 2);
            Boat(right, new Vector3(3f, 0f, 60.5f), 82f, 3);

            // ---- houses up the hill, and the palms cleared out of their way ----
            var taken = new List<Vector3>();
            void House(float yaw, float r, float face, float s)
            {
                Vector3 at = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward * r;
                Vector3 onIsland = bay.localRotation * at;
                at.y = WorldProps.GroundY(island, onIsland) + 0.9f;
                Put("BayHouse", bay, at.x, at.y, at.z, yaw + face, s);
                taken.Add(onIsland);
            }
            House(-34f, 33f, 10f, 1.1f);
            House(-9f, 29f, -8f, 1.25f);
            House(16f, 32f, 6f, 1.1f);
            House(42f, 31f, -12f, 1.2f);
            taken.Add(bay.localRotation * new Vector3(-4f, 0f, 44f));
            foreach (Transform c in island.transform)
            {
                if (c.name != "Palm" && c.name != "Bush") continue;
                foreach (var t in taken)
                    if (Ballistics.FlatDistance(c.localPosition, t) < (c.name == "Palm" ? 6.5f : 5f)) { Kill(c.gameObject); break; }
            }

            // Ships steering by obstacles keep clear of the harbour as well as the island.
            if (island.TryGetComponent(out Obstacle ob))
            {
                float r = ob.radius;
                ob.SetLobes(new[] { new Vector3(0f, r, 0f), bay.localRotation * new Vector3(0f, 0f, 74f) + Vector3.up * 24f });
            }
        }

        static GameObject Put(string piece, Transform parent, float x, float y, float z, float yaw, float scale = 1f)
            => WorldProps.Kit(piece, parent, new Vector3(x, y, z), Quaternion.Euler(0f, yaw, 0f), Vector3.one * scale, piece);

        static void Solid(Transform parent, Vector3 centre, Vector3 size)
        {
            var box = parent.gameObject.AddComponent<BoxCollider>();
            box.center = centre;
            box.size = size;
        }

        /// <summary>A pirate ship tied up with its sails furled: only a look (no health, guns or AI), but solid.</summary>
        static void Moor(Transform parent, HullTier tier, Vector3 at, float yaw, Color hull, Color sail, int seed)
        {
            var spec = HullSpec.Of(tier);
            var go = new GameObject("Moored " + spec.name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = at;
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            var b = go.AddComponent<ShipBuilder>();
            b.length = spec.length; b.beam = spec.beam; b.freeboard = spec.freeboard; b.draft = spec.draft;
            b.mastCount = spec.masts; b.mastHeight = spec.mastHeight * 0.85f; b.cannonsPerSide = spec.cannonsPerSide - 1;
            b.chaseCannons = tier != HullTier.Sloop; b.mortar = false; b.swivelGuns = false;
            b.hullColor = hull; b.sailColor = sail; b.flagColor = new Color(0.05f, 0.05f, 0.06f);
            b.EnsureBuilt();
            foreach (var s in b.Sails)
            {
                var k = s.localScale;
                s.localScale = new Vector3(k.x, k.y * 0.14f, k.z * 0.15f);   // rolled up under the yard
            }
            go.AddComponent<HarbourBob>().phase = seed;
        }

        static void Boat(Transform parent, Vector3 at, float yaw, int seed)
        {
            var boat = Put("BayBoat", parent, at.x, at.y, at.z, yaw);
            if (boat) boat.AddComponent<HarbourBob>().phase = seed * 1.7f;
        }

        static void Kill(GameObject go)
        {
            if (Application.isPlaying) Object.Destroy(go);
            else Object.DestroyImmediate(go);
        }
    }

    /// <summary>A moored hull rocking gently on the harbour swell.</summary>
    public class HarbourBob : MonoBehaviour
    {
        public float phase;
        Quaternion rest;
        float y;

        void Start() { rest = transform.localRotation; y = transform.localPosition.y; }

        void Update()
        {
            float t = Time.time + phase;
            var p = transform.localPosition;
            // Follows the real sea, softened: the harbour is sheltered.
            float sea = OceanWaves.HeightAt(transform.position) - OceanWaves.SeaLevel;
            p.y = Mathf.Lerp(p.y, y + Mathf.Clamp(sea, -1.2f, 1.2f) * 0.6f, Time.deltaTime * 1.5f);
            transform.localPosition = p;
            transform.localRotation = rest * Quaternion.Euler(Mathf.Sin(t * 0.5f) * 0.8f, 0f, Mathf.Sin(t * 0.7f) * 1.8f);
        }
    }
}
