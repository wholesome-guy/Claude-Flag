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
        /// <summary>Gives points without a direction (faces that cancel out, or none at all) a usable one. An empty
        /// normal lights as an infinitely bright pixel, which bloom spreads into a white ball.</summary>
        public static void FillNormals(Mesh mesh, Vector3 fallback)
        {
            var n = mesh.normals;
            bool changed = false;
            for (int i = 0; i < n.Length; i++)
                if (!(n[i].sqrMagnitude > 0.01f)) { n[i] = fallback; changed = true; }   // also catches NaN
            if (changed) mesh.normals = n;
        }

        struct Key
        {
            public Material mat; public bool shadows;
            public override int GetHashCode() => (mat ? mat.GetHashCode() : 0) * 2 + (shadows ? 1 : 0);
            public override bool Equals(object o) => o is Key k && k.mat == mat && k.shadows == shadows;
        }

        class Group { public int verts, tris; public bool anyColor; }

        /// <summary>One material's share of a part: only the vertices it uses.</summary>
        class Sub { public Vector3[] v, n; public Vector2[] uv; public Color[] col; public int[] tris; }

        /// <summary>A part's share to be written into the merged mesh.</summary>
        struct Use { public Sub sub; public Key key; public Matrix4x4 m, nm; public bool flip; }

        // Kit parts come back on every ship (a ship has some 36 gunports and 20 guns), so they are cut up once.
        static readonly Dictionary<Mesh, Sub[]> kitSubs = new Dictionary<Mesh, Sub[]>();
        static readonly List<Use> uses = new List<Use>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => kitSubs.Clear();

        static readonly List<Vector3> sv = new List<Vector3>(), sn = new List<Vector3>();
        static readonly List<Vector2> suv = new List<Vector2>();
        static readonly List<Color> scol = new List<Color>();
        static readonly List<int> stri = new List<int>(), used = new List<int>();
        static int[] remap = new int[1024];

        static Sub[] Cut(Mesh mesh)
        {
            if (kitSubs.TryGetValue(mesh, out var subs)) return subs;
            subs = new Sub[mesh.subMeshCount];
            mesh.GetVertices(sv);
            mesh.GetNormals(sn);
            mesh.GetUVs(0, suv);
            mesh.GetColors(scol);
            bool hasN = sn.Count == sv.Count, hasUV = suv.Count == sv.Count, hasCol = scol.Count == sv.Count;
            if (remap.Length < sv.Count) remap = new int[Mathf.NextPowerOfTwo(sv.Count)];
            for (int s = 0; s < subs.Length; s++)
            {
                // Only the vertices this submesh uses: a kit part has several materials, and copying all of its
                // vertices into each one made a ship's mesh several times bigger than its triangles needed.
                System.Array.Clear(remap, 0, sv.Count);
                mesh.GetTriangles(stri, s);
                var tris = new int[stri.Count];
                used.Clear();
                for (int i = 0; i < tris.Length; i++)
                {
                    int from = stri[i];
                    if (remap[from] == 0) { used.Add(from); remap[from] = used.Count; }
                    tris[i] = remap[from] - 1;
                }
                var sub = new Sub { tris = tris, v = new Vector3[used.Count], n = new Vector3[used.Count], uv = new Vector2[used.Count], col = hasCol ? new Color[used.Count] : null };
                for (int i = 0; i < used.Count; i++)
                {
                    int from = used[i];
                    sub.v[i] = sv[from];
                    sub.n[i] = hasN ? sn[from] : Vector3.zero;
                    if (hasUV) sub.uv[i] = suv[from];
                    if (hasCol) sub.col[i] = scol[from];
                }
                subs[s] = sub;
            }
            if (ShipKit.Owns(mesh)) kitSubs[mesh] = subs;
            return subs;
        }

        /// <summary>Writes every part of one material, moved into the ship's space, from <paramref name="start"/> on (indices count from there).</summary>
        static void Write(Key key, int start, Vector3[] v, Vector3[] n, Vector2[] uv, Color[] col, int[] tris)
        {
            int at = 0, t = 0;
            for (int u = 0; u < uses.Count; u++)
            {
                var use = uses[u];
                if (!use.key.Equals(key)) continue;
                var sub = use.sub;
                Vector3[] fv = sub.v, fn = sub.n;
                Matrix4x4 m = use.m, k = use.nm;
                for (int i = 0, o = start + at; i < fv.Length; i++, o++)
                {
                    // Written out: a call per vertex was most of the time a ship took to build.
                    float x = fv[i].x, y = fv[i].y, z = fv[i].z;
                    v[o].x = m.m00 * x + m.m01 * y + m.m02 * z + m.m03;
                    v[o].y = m.m10 * x + m.m11 * y + m.m12 * z + m.m13;
                    v[o].z = m.m20 * x + m.m21 * y + m.m22 * z + m.m23;
                    x = fn[i].x; y = fn[i].y; z = fn[i].z;
                    float nx = k.m00 * x + k.m01 * y + k.m02 * z, ny = k.m10 * x + k.m11 * y + k.m12 * z, nz = k.m20 * x + k.m21 * y + k.m22 * z;
                    float len = nx * nx + ny * ny + nz * nz;
                    if (len < 1e-12f) { n[o].y = 1f; continue; }
                    len = 1f / Mathf.Sqrt(len);
                    n[o].x = nx * len; n[o].y = ny * len; n[o].z = nz * len;
                }
                System.Array.Copy(sub.uv, 0, uv, start + at, fv.Length);
                if (col != null)
                {
                    if (sub.col != null) System.Array.Copy(sub.col, 0, col, start + at, fv.Length);
                    else for (int i = 0; i < fv.Length; i++) col[start + at + i] = Color.white;
                }
                var ft = sub.tris;
                int second = use.flip ? 2 : 1, third = 3 - second;   // mirrored parts turn their faces round
                for (int i = 0; i + 2 < ft.Length; i += 3)
                {
                    tris[t++] = ft[i] + at; tris[t++] = ft[i + second] + at; tris[t++] = ft[i + third] + at;
                }
                at += fv.Length;
            }
        }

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
            uses.Clear();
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

                var subs = Cut(mesh);
                for (int s = 0; s < subs.Length; s++)
                {
                    var mat = mats[Mathf.Min(s, mats.Length - 1)];
                    if (mat == null) continue;
                    var key = new Key { mat = mat, shadows = shadows };
                    if (!groups.TryGetValue(key, out var g)) { g = new Group(); groups[key] = g; order.Add(key); }
                    g.verts += subs[s].v.Length;
                    g.tris += subs[s].tris.Length;
                    g.anyColor |= subs[s].col != null;
                    uses.Add(new Use { sub = subs[s], key = key, m = m, nm = nm, flip = flip });
                }
                done.Add(mr);
            }
            if (done.Count < 2) { uses.Clear(); return 0; }

            // One renderer for the shadow casters, one for the rest.
            int made = 0;
            for (int pass = 0; pass < 2; pass++)
            {
                bool shadows = pass == 0;
                var keys = order.FindAll(k => k.shadows == shadows);
                if (keys.Count == 0) continue;
                var mesh = owner.Add(new Mesh { name = shadows ? "Merged" : "Merged (no shadow)" });
                int total = 0;
                bool anyColor = false;
                foreach (var k in keys) { total += groups[k].verts; anyColor |= groups[k].anyColor; }
                if (total > 65000) mesh.indexFormat = IndexFormat.UInt32;
                var v = new Vector3[total]; var n = new Vector3[total]; var uv = new Vector2[total];
                var col = anyColor ? new Color[total] : null;
                var tris = new int[keys.Count][];
                var starts = new int[keys.Count];
                var mats = new Material[keys.Count];
                for (int i = 0, start = 0; i < keys.Count; i++)
                {
                    var g = groups[keys[i]];
                    starts[i] = start;
                    mats[i] = keys[i].mat;
                    tris[i] = new int[g.tris];
                    Write(keys[i], start, v, n, uv, col, tris[i]);
                    start += g.verts;
                }
                mesh.SetVertices(v); mesh.SetNormals(n); mesh.SetUVs(0, uv);
                if (anyColor) mesh.SetColors(col);
                mesh.subMeshCount = keys.Count;
                for (int i = 0; i < keys.Count; i++) mesh.SetTriangles(tris[i], i, false, starts[i]);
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
            uses.Clear();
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
