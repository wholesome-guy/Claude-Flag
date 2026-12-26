using System.Collections.Generic;
using UnityEngine;

namespace Naval
{
    /// <summary>Frees the meshes an island built for itself when the island goes away.</summary>
    public class IslandMeshes : MonoBehaviour
    {
        readonly List<Mesh> meshes = new();

        public void Add(Mesh m) { if (m != null) meshes.Add(m); }

        void OnDestroy()
        {
            foreach (var m in meshes)
                if (m != null) Destroy(m);
            meshes.Clear();
        }
    }
}
