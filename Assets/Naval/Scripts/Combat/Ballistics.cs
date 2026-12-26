using System.Collections.Generic;
using UnityEngine;

namespace Naval
{
    public static class Ballistics
    {
        public const float G = 9.81f;

        /// <summary>Low-arc launch angle (radians) to cover horizontal distance x and rise y at speed v.</summary>
        public static bool SolveAngle(float v, float x, float y, out float angle)
        {
            float v2 = v * v;
            float disc = v2 * v2 - G * (G * x * x + 2f * y * v2);
            if (disc < 0f || x < 0.01f)
            {
                angle = 45f * Mathf.Deg2Rad;
                return false;
            }
            angle = Mathf.Atan((v2 - Mathf.Sqrt(disc)) / (G * x));
            return true;
        }

        /// <summary>Velocity that hits 'to' from 'from' at the given speed (falls back to 45° if out of range).</summary>
        public static Vector3 LaunchVelocity(Vector3 from, Vector3 to, float speed)
        {
            Vector3 d = to - from;
            Vector3 flat = new Vector3(d.x, 0f, d.z);
            float x = flat.magnitude;
            if (x < 0.01f) return Vector3.up * speed;
            SolveAngle(speed, x, d.y, out float a);
            Vector3 dir = flat / x * Mathf.Cos(a) + Vector3.up * Mathf.Sin(a);
            return dir * speed;
        }

        /// <summary>Velocity that lands on 'to' after exactly t seconds (used by the mortar).</summary>
        public static Vector3 VelocityForTime(Vector3 from, Vector3 to, float t)
        {
            return new Vector3((to.x - from.x) / t, (to.y - from.y) / t + 0.5f * G * t, (to.z - from.z) / t);
        }

        /// <summary>The horizontal DIRECTION of <paramref name="v"/>: normalized (forward if it has none).
        /// Never use its length; for horizontal offsets and distances use <see cref="FlatVec"/> / <see cref="FlatDistance"/>.</summary>
        public static Vector3 Flat(Vector3 v)
        {
            v.y = 0f;
            return v.sqrMagnitude > 1e-6f ? v.normalized : Vector3.forward;
        }

        /// <summary><paramref name="v"/> with its height dropped, length kept.</summary>
        public static Vector3 FlatVec(Vector3 v) { v.y = 0f; return v; }

        /// <summary>Distance between two points measured across the water (heights ignored).</summary>
        public static float FlatDistance(Vector3 a, Vector3 b) { float x = a.x - b.x, z = a.z - b.z; return Mathf.Sqrt(x * x + z * z); }

        /// <summary>Distance from point p to the nearest solid collider of a ship (its hull), not to its
        /// middle: a long ship can be touched at the bow while its centre is far away. Infinity if none.</summary>
        public static float HullDistance(Component ship, Vector3 p)
        {
            float best = float.PositiveInfinity;
            if (!ship) return best;
            foreach (var col in HullColliders(ship))
            {
                if (!col || !col.enabled || col.isTrigger) continue;
                float d = (col.ClosestPoint(p) - p).magnitude;
                if (d < best) best = d;
            }
            return best;
        }

        /// <summary>The nearest point of a ship's hull to <paramref name="p"/> (p itself if it has none).</summary>
        public static Vector3 ClosestOnHull(Component ship, Vector3 p)
        {
            Vector3 best = p; float bestD = float.PositiveInfinity;
            if (!ship) return best;
            foreach (var col in HullColliders(ship))
            {
                if (!col || !col.enabled || col.isTrigger) continue;
                Vector3 q = col.ClosestPoint(p);
                float d = (q - p).sqrMagnitude;
                if (d < bestD) { bestD = d; best = q; }
            }
            return best;
        }

        /// <summary>Gap between two ships' hulls (approximate: a's hull to the point of b's hull nearest a's centre).</summary>
        public static float HullGap(Component a, Component b) => HullDistance(a, ClosestOnHull(b, a.transform.position));

        // Hull colliders per ship, cached: HullDistance runs per ship per frame in many places, and
        // GetComponentsInChildren allocated a new array each time. Refreshed when a cached collider is gone
        // (a rebuilt hull destroys its old ones).
        static readonly Dictionary<GameObject, Collider[]> hulls = new Dictionary<GameObject, Collider[]>();
        static readonly List<Collider> scratch = new List<Collider>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetCache() => hulls.Clear();

        /// <summary>Drop a ship's cached colliders after it adds or rebuilds them.</summary>
        public static void ForgetHull(GameObject ship) { if (ship) hulls.Remove(ship); }

        static Collider[] HullColliders(Component ship)
        {
            var id = ship.gameObject;
            if (hulls.TryGetValue(id, out var cols))
            {
                bool ok = cols.Length > 0;   // never trust an empty result: the ship may not be built yet
                foreach (var c in cols) if (!c) { ok = false; break; }
                if (ok) return cols;
            }
            if (hulls.Count > 512) hulls.Clear();   // old ships' entries
            ship.GetComponentsInChildren(scratch);
            cols = scratch.ToArray();
            hulls[id] = cols;
            return cols;
        }
    }
}
