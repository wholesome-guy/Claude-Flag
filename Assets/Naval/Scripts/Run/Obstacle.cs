using System.Collections.Generic;
using UnityEngine;

namespace Naval
{
    /// <summary>Rocks and islands on the sea, so AI ships can steer round them. A plain obstacle is
    /// one circle of <see cref="radius"/>; a long or odd-shaped island is a set of circles (lobes).
    /// <see cref="radius"/> always stays a bounding circle round <see cref="Center"/>.</summary>
    public class Obstacle : MonoBehaviour
    {
        public static readonly List<Obstacle> All = new();
        public float radius = 5f;

        // Lobes in local x/z: x, z = centre, y = radius. Null means one circle of radius.
        Vector3[] lobes;

        public Vector3 Center => transform.position;

        protected virtual void OnEnable() => All.Add(this);
        protected virtual void OnDisable() => All.Remove(this);

        /// <summary>Gives the obstacle a shape made of circles (local x/z centre, y = radius) and
        /// sets <see cref="radius"/> to the circle that holds them all.</summary>
        public void SetLobes(IList<Vector3> local)
        {
            lobes = new Vector3[local.Count];
            float bound = 0f;
            for (int i = 0; i < local.Count; i++)
            {
                lobes[i] = local[i];
                bound = Mathf.Max(bound, new Vector2(local[i].x, local[i].z).magnitude + local[i].y);
            }
            radius = bound;
        }

        /// <summary>Number of circles in the shape (1 for a plain obstacle).</summary>
        public int LobeCount => lobes == null || lobes.Length == 0 ? 1 : lobes.Length;

        /// <summary>One circle of the shape, in world space.</summary>
        public void Lobe(int i, out Vector3 center, out float r)
        {
            if (lobes == null || lobes.Length == 0) { center = Center; r = radius; return; }
            var l = lobes[i];
            center = transform.position + transform.rotation * new Vector3(l.x, 0f, l.z);
            r = l.y;
        }

        /// <summary>Flat distance from <paramref name="p"/> to the shape's edge; negative inside.</summary>
        public float SignedDistance(Vector3 p)
        {
            float best = float.MaxValue;
            for (int i = 0; i < LobeCount; i++)
            {
                Lobe(i, out var c, out float r);
                float dx = p.x - c.x, dz = p.z - c.z;
                best = Mathf.Min(best, Mathf.Sqrt(dx * dx + dz * dz) - r);
            }
            return best;
        }

        /// <summary>The nearest point on the shape's edge to <paramref name="p"/>, at the obstacle's height.</summary>
        public Vector3 ClosestPoint(Vector3 p)
        {
            Nearest(p, out var c, out float r);
            Vector3 away = Away(p, c);
            return new Vector3(c.x, Center.y, c.z) + away * r;
        }

        /// <summary>Flat unit direction from the nearest part of the shape out towards <paramref name="p"/>.</summary>
        public Vector3 AwayFrom(Vector3 p)
        {
            Nearest(p, out var c, out _);
            return Away(p, c);
        }

        void Nearest(Vector3 p, out Vector3 center, out float r)
        {
            center = Center; r = radius;
            float best = float.MaxValue;
            for (int i = 0; i < LobeCount; i++)
            {
                Lobe(i, out var c, out float lr);
                float dx = p.x - c.x, dz = p.z - c.z;
                float d = Mathf.Sqrt(dx * dx + dz * dz) - lr;
                if (d < best) { best = d; center = c; r = lr; }
            }
        }

        static Vector3 Away(Vector3 p, Vector3 c)
        {
            var v = new Vector3(p.x - c.x, 0f, p.z - c.z);
            return v.sqrMagnitude > 0.0001f ? v.normalized : Vector3.forward;
        }
    }
}
