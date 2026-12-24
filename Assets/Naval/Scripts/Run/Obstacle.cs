using System.Collections.Generic;
using UnityEngine;

namespace Naval
{
    /// <summary>Rocks and islands, as circles on the sea, so AI ships can steer round them.</summary>
    public class Obstacle : MonoBehaviour
    {
        public static readonly List<Obstacle> All = new();
        public float radius = 5f;

        public Vector3 Center => transform.position;

        protected virtual void OnEnable() => All.Add(this);
        protected virtual void OnDisable() => All.Remove(this);
    }
}
