using UnityEngine;
using UnityEngine.Rendering;

namespace Naval
{
    /// <summary>
    /// Builds a huge grid that is dense near the centre and sparse at the horizon, and keeps it
    /// centred under the camera. The shader displaces it in world space, so the waves stay put
    /// while the grid slides along with you.
    /// </summary>
    [ExecuteAlways]
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public class OceanSurface : MonoBehaviour
    {
        [Range(64, 600)] public int resolution = 400;
        [Tooltip("Half the width of the ocean grid in metres.")]
        public float halfSize = 2000f;
        [Tooltip("Lower = more vertices packed near the camera.")]
        [Range(0.01f, 1f)] public float centerDensity = 0.06f;
        [Tooltip("The grid moves in steps of this size to stop vertices swimming.")]
        public float snapSize = 2f;
        [Tooltip("Defaults to the main camera.")]
        public Transform followTarget;

        Mesh mesh;
        int builtRes = -1;
        float builtSize, builtDensity;

        void OnEnable() => Rebuild();

        void OnValidate() => builtRes = -1;

        void OnDisable()
        {
            if (mesh == null) return;
            if (Application.isPlaying) Destroy(mesh); else DestroyImmediate(mesh);
            mesh = null;
            builtRes = -1;
        }

        /// <summary>The grid's size in play: the Effects setting thins it (Potato draws about a fifth of the vertices,
        /// and every one of them runs the wave maths twice a frame, once for the depth-normals pass).</summary>
        int Res => Application.isPlaying ? Mathf.Min(resolution, EffectsQuality.By(180, 260, 330, 600)) : resolution;

        float Map(float u) => halfSize * u * (centerDensity + (1f - centerDensity) * u * u * u * u);

        void Rebuild()
        {
            if (mesh == null)
            {
                mesh = new Mesh { name = "Ocean Grid", hideFlags = HideFlags.DontSave, indexFormat = IndexFormat.UInt32 };
            }
            mesh.Clear();

            int n = Res;
            var verts = new Vector3[(n + 1) * (n + 1)];
            var coords = new float[n + 1];
            for (int i = 0; i <= n; i++) coords[i] = Map(i / (float)n * 2f - 1f);

            for (int z = 0; z <= n; z++)
                for (int x = 0; x <= n; x++)
                    verts[z * (n + 1) + x] = new Vector3(coords[x], 0f, coords[z]);

            var tris = new int[n * n * 6];
            int t = 0;
            for (int z = 0; z < n; z++)
            {
                for (int x = 0; x < n; x++)
                {
                    int a = z * (n + 1) + x;
                    int b = a + n + 1;
                    tris[t++] = a; tris[t++] = b; tris[t++] = a + 1;
                    tris[t++] = a + 1; tris[t++] = b; tris[t++] = b + 1;
                }
            }

            mesh.vertices = verts;
            mesh.triangles = tris;
            var normals = new Vector3[verts.Length];
            for (int i = 0; i < normals.Length; i++) normals[i] = Vector3.up;
            mesh.normals = normals;
            mesh.bounds = new Bounds(Vector3.zero, new Vector3(halfSize * 2f, 80f, halfSize * 2f));

            GetComponent<MeshFilter>().sharedMesh = mesh;
            var mr = GetComponent<MeshRenderer>();
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = true;

            builtRes = Res; builtSize = halfSize; builtDensity = centerDensity;
        }

        void LateUpdate()
        {
            if (mesh == null || builtRes != Res || !Mathf.Approximately(builtSize, halfSize) || !Mathf.Approximately(builtDensity, centerDensity))
                Rebuild();

            if (!Application.isPlaying) return;

            Transform target = followTarget;
            if (target == null && Camera.main != null) target = Camera.main.transform;
            if (target == null) return;

            float s = Mathf.Max(0.01f, snapSize);
            Vector3 p = target.position;
            transform.position = new Vector3(Mathf.Round(p.x / s) * s, OceanWaves.SeaLevel, Mathf.Round(p.z / s) * s);
        }
    }
}
