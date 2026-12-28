using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Naval
{
    /// <summary>
    /// Meshes a ship (or creature) made for itself at runtime. They are not assets, so nothing frees them
    /// unless someone does: this component destroys them with the ship, or on <see cref="FreeAll"/> when
    /// the model is rebuilt. Without it every sunk ship leaked its hull, deck, sails and carvings.
    /// </summary>
    public class MeshOwner : MonoBehaviour
    {
        readonly List<Mesh> owned = new List<Mesh>();

        public static MeshOwner Of(GameObject go) => go.TryGetComponent(out MeshOwner o) ? o : go.AddComponent<MeshOwner>();

        public Mesh Add(Mesh m) { if (m) owned.Add(m); return m; }

        public void FreeAll()
        {
            foreach (var m in owned) if (m) Destroy(m);
            owned.Clear();
        }

        void OnDestroy() => FreeAll();
    }

    /// <summary>
    /// Merges the static parts under a model root into one renderer with a submesh per material (and one more
    /// renderer for parts that cast no shadow). A procedural ship is built from 150+ small parts (gun ports,
    /// balusters, rails, rigging, masts, kit pieces), each its own draw call twice over with shadows; merged it
    /// is about a dozen. Parts under a moving transform stay as they are.
    /// </summary>
    public static class MeshMerge
    {
        struct Key
        {
            public Material mat; public bool shadows;
            public override int GetHashCode() => (mat ? mat.GetHashCode() : 0) * 2 + (shadows ? 1 : 0);
            public override bool Equals(object o) => o is Key k && k.mat == mat && k.shadows == shadows;
        }

        class Group
        {
            public readonly List<Vector3> v = new List<Vector3>();
            public readonly List<Vector3> n = new List<Vector3>();
            public readonly List<Vector2> uv = new List<Vector2>();
            public readonly List<Color> col = new List<Color>();
            public readonly List<int> tris = new List<int>();
            public bool anyColor;
        }

        static readonly List<Vector3> sv = new List<Vector3>(), sn = new List<Vector3>();
        static readonly List<Vector2> suv = new List<Vector2>();
        static readonly List<Color> scol = new List<Color>();
        static readonly List<int> stri = new List<int>();
        static int[] remap = new int[1024];

        /// <summary>
        /// Merge every static <see cref="MeshRenderer"/> under <paramref name="root"/> into renderers on a new child.
        /// Skips anything under a transform in <paramref name="moving"/>, anything whose path to the root carries a
        /// script (it may animate itself), and unreadable meshes. The source renderers are removed; their
        /// GameObjects stay, so references to them (mounts, named parts) remain valid.
        /// </summary>
        public static int Merge(Transform root, ICollection<Transform> moving, MeshOwner owner)
        {
            var groups = new Dictionary<Key, Group>();
            var order = new List<Key>();
            var done = new List<MeshRenderer>();
            Matrix4x4 toRoot = root.worldToLocalMatrix;

            foreach (var mr in root.GetComponentsInChildren<MeshRenderer>())
            {
                if (!mr.enabled || mr.GetType() != typeof(MeshRenderer)) continue;
                if (!mr.TryGetComponent(out MeshFilter mf) || mf.sharedMesh == null || !mf.sharedMesh.isReadable) continue;
                if (!IsStatic(mr.transform, root, moving)) continue;
                var mesh = mf.sharedMesh;
                var mats = mr.sharedMaterials;
                if (mats.Length == 0) continue;

                Matrix4x4 m = toRoot * mr.transform.localToWorldMatrix;
                bool flip = m.determinant < 0f;   // mirrored parts: keep their faces pointing out
                Matrix4x4 nm = m.inverse.transpose;
                bool shadows = mr.shadowCastingMode != ShadowCastingMode.Off;

                mesh.GetVertices(sv);
                mesh.GetNormals(sn);
                mesh.GetUVs(0, suv);
                mesh.GetColors(scol);
                for (int s = 0; s < mesh.subMeshCount; s++)
                {
                    var mat = mats[Mathf.Min(s, mats.Length - 1)];
                    if (mat == null) continue;
                    var key = new Key { mat = mat, shadows = shadows };
                    if (!groups.TryGetValue(key, out var g)) { g = new Group(); groups[key] = g; order.Add(key); }
                    // Only the vertices this submesh uses: a kit part has several materials, and copying all of its
                    // vertices into each one made a ship's mesh several times bigger than its triangles needed.
                    if (remap.Length < sv.Count) remap = new int[Mathf.NextPowerOfTwo(sv.Count)];
                    System.Array.Clear(remap, 0, sv.Count);
                    bool hasN = sn.Count == sv.Count, hasUV = suv.Count == sv.Count, hasCol = scol.Count == sv.Count;
                    int At(int i)
                    {
                        if (remap[i] > 0) return remap[i] - 1;
                        g.v.Add(m.MultiplyPoint3x4(sv[i]));
                        g.n.Add(hasN ? nm.MultiplyVector(sn[i]).normalized : Vector3.up);
                        g.uv.Add(hasUV ? suv[i] : Vector2.zero);
                        g.col.Add(hasCol ? scol[i] : Color.white);
                        remap[i] = g.v.Count;
                        return g.v.Count - 1;
                    }
                    if (hasCol) g.anyColor = true;
                    mesh.GetTriangles(stri, s);
                    for (int i = 0; i + 2 < stri.Count; i += 3)
                    {
                        int a = At(stri[i]), b = At(stri[i + 1]), c = At(stri[i + 2]);
                        g.tris.Add(a);
                        g.tris.Add(flip ? c : b);
                        g.tris.Add(flip ? b : c);
                    }
                }
                done.Add(mr);
            }
            if (done.Count < 2) return 0;

            // One renderer for the shadow casters, one for the rest.
            int made = 0;
            for (int pass = 0; pass < 2; pass++)
            {
                bool shadows = pass == 0;
                var keys = order.FindAll(k => k.shadows == shadows);
                if (keys.Count == 0) continue;
                var mesh = owner.Add(new Mesh { name = shadows ? "Merged" : "Merged (no shadow)" });
                int total = 0;
                foreach (var k in keys) total += groups[k].v.Count;
                if (total > 65000) mesh.indexFormat = IndexFormat.UInt32;
                var v = new List<Vector3>(total); var n = new List<Vector3>(total);
                var uv = new List<Vector2>(total); var col = new List<Color>(total);
                bool anyColor = false;
                var starts = new int[keys.Count];
                for (int i = 0; i < keys.Count; i++)
                {
                    var g = groups[keys[i]];
                    starts[i] = v.Count;
                    v.AddRange(g.v); n.AddRange(g.n); uv.AddRange(g.uv); col.AddRange(g.col);
                    anyColor |= g.anyColor;
                }
                mesh.SetVertices(v); mesh.SetNormals(n); mesh.SetUVs(0, uv);
                if (anyColor) mesh.SetColors(col);
                mesh.subMeshCount = keys.Count;
                var mats = new Material[keys.Count];
                for (int i = 0; i < keys.Count; i++)
                {
                    mesh.SetTriangles(groups[keys[i]].tris, i, false, starts[i]);
                    mats[i] = keys[i].mat;
                }
                mesh.RecalculateBounds();
                mesh.UploadMeshData(false);   // keep it readable: other code reads ship bounds from renderers

                var go = new GameObject(mesh.name);
                go.transform.SetParent(root, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterials = mats;
                r.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
                made++;
            }

            foreach (var mr in done)
            {
                var mf = mr.GetComponent<MeshFilter>();
                Object.Destroy(mr);
                if (mf) Object.Destroy(mf);
                mr.enabled = false;   // Destroy waits for the end of the frame
            }
            return done.Count;
        }

        static bool IsStatic(Transform t, Transform root, ICollection<Transform> moving)
        {
            for (var p = t; p != null && p != root; p = p.parent)
            {
                if (moving != null && moving.Contains(p)) return false;
                if (p.TryGetComponent(out MonoBehaviour _)) return false;
            }
            return true;
        }
    }
}
