using System.Collections.Generic;
using UnityEngine;

namespace Naval
{
    /// <summary>
    /// A red warning painted on the sea where an attack is about to land (playtest 10): a lane for a
    /// broadside, chase guns or a ram, a disc for a barrel or a monster's strike. It is a flat mesh that
    /// follows the swell, soft at the edges, brightening and pulsing faster as the moment comes.
    /// Purely visual: every machine draws its own.
    /// </summary>
    public class Telegraph : MonoBehaviour
    {
        enum Shape { Lane, Disc }

        public static readonly Color Red = new(1f, 0.16f, 0.1f);
        const int Along = 18, DiscSegments = 40;

        Shape shape;
        Transform from;               // lane start (a ship), or the disc centre when it follows something
        Transform toward;             // where the lane points (a ship), if it follows one
        Vector3 fromOffset;           // lane start, in the ship's local space
        Vector3 fixedPoint;           // lane end or disc centre when nothing is followed
        Vector3 fixedDir;             // lane direction when nothing is followed (world)
        bool forwardLane;             // lane runs along the ship's own heading (a ram)
        float length, width, radius, born, until;
        public float Intensity = -1f; // 0..1 set by the owner each frame (barrels); <0 = by time

        Mesh mesh;
        readonly List<Vector3> verts = new();
        readonly List<Color> cols = new();
        readonly List<int> tris = new();

        /// <summary>A lane from <paramref name="ship"/> (at a local offset) toward <paramref name="target"/>, for <paramref name="seconds"/>.</summary>
        public static Telegraph Lane(Transform ship, Vector3 localOffset, Transform target, Vector3 fallbackDir, float length, float width, float seconds)
        {
            var t = Make("Telegraph Lane", seconds);
            t.shape = Shape.Lane; t.from = ship; t.fromOffset = localOffset; t.toward = target;
            t.fixedDir = Ballistics.Flat(fallbackDir); t.length = length; t.width = width;
            return t;
        }

        /// <summary>A lane straight ahead of a ship (its ram run), until <see cref="Stop"/> or the time runs out.</summary>
        public static Telegraph Path(Transform ship, Vector3 localOffset, float length, float width, float seconds)
        {
            var t = Make("Telegraph Path", seconds);
            t.shape = Shape.Lane; t.from = ship; t.fromOffset = localOffset; t.forwardLane = true;
            t.length = length; t.width = width;
            return t;
        }

        /// <summary>A disc on the water, following <paramref name="follow"/> if given.</summary>
        public static Telegraph Disc(Vector3 at, Transform follow, float radius, float seconds)
        {
            var t = Make("Telegraph Disc", seconds);
            t.shape = Shape.Disc; t.fixedPoint = at; t.from = follow; t.radius = radius;
            return t;
        }

        MeshRenderer rend;

        static Telegraph Make(string name, float seconds)
        {
            var go = new GameObject(name);
            var t = go.AddComponent<Telegraph>();
            t.born = Time.time;
            t.until = Time.time + Mathf.Max(0.1f, seconds);
            t.mesh = new Mesh { name = name };
            t.mesh.MarkDynamic();
            go.AddComponent<MeshFilter>().sharedMesh = t.mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = FX.LineMaterial;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return t;
        }

        public void Stop() { if (this) Destroy(gameObject); }

        /// <summary>Keep a disc or path alive a little longer (it is re-armed every frame by its owner).</summary>
        public void Extend(float seconds) { until = Mathf.Max(until, Time.time + seconds); }

        public void SetLength(float l) { length = l; }

        void OnDestroy() { if (mesh) Destroy(mesh); }

        void LateUpdate()
        {
            if (Time.time >= until) { Destroy(gameObject); return; }
            // A ship that sank or was destroyed takes its warning with it.
            if ((shape == Shape.Lane && from == null)) { Destroy(gameObject); return; }
            // Settings can turn the red warnings off (a crowded fight could paint the sea red).
            if (rend == null) rend = GetComponent<MeshRenderer>();
            bool show = GameSettings.AttackWarnings;
            if (rend && rend.enabled != show) rend.enabled = show;
            if (!show) return;

            float k = Intensity >= 0f ? Mathf.Clamp01(Intensity) : Mathf.InverseLerp(born, until, Time.time);
            float pulse = 0.7f + 0.3f * Mathf.Sin((Time.time - born) * Mathf.Lerp(7f, 24f, k));
            float alpha = Mathf.Lerp(0.18f, 0.55f, k) * pulse * Mathf.Clamp01((Time.time - born) * 6f);

            verts.Clear(); cols.Clear(); tris.Clear();
            if (shape == Shape.Lane) BuildLane(alpha); else BuildDisc(alpha, k);
            mesh.Clear();
            mesh.SetVertices(verts);
            mesh.SetColors(cols);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
        }

        void BuildLane(float alpha)
        {
            Vector3 start = from.TransformPoint(fromOffset);
            Vector3 dir;
            if (forwardLane) dir = Ballistics.Flat(from.forward);
            else if (toward != null) dir = Ballistics.Flat(toward.position - start);
            else dir = fixedDir;
            if (dir.sqrMagnitude < 0.01f) dir = Ballistics.Flat(from.forward);
            Vector3 side = Vector3.Cross(Vector3.up, dir);
            // Four strips across: transparent outer edges, solid middle, so the edge reads soft.
            for (int i = 0; i <= Along; i++)
            {
                float f = i / (float)Along;
                // Fades in from the ship and out at the far end.
                float fade = Mathf.Clamp01(f * 6f) * Mathf.Clamp01((1f - f) * 3f);
                Vector3 c = start + dir * (length * f);
                for (int j = 0; j < 4; j++)
                {
                    Vector3 p = c + side * (across[j] * width);
                    p.y = OceanWaves.HeightAt(p) + 0.35f;
                    verts.Add(p);
                    var col = Red; col.a = alpha * edge[j] * fade;
                    cols.Add(col);
                }
                if (i == 0) continue;
                int b = (i - 1) * 4, n = i * 4;
                for (int j = 0; j < 3; j++) Quad(b + j, b + j + 1, n + j + 1, n + j);
            }
        }

        // Fixed profiles (were new arrays every frame for every warning on screen).
        static readonly float[] across = { -0.5f, -0.36f, 0.36f, 0.5f };
        static readonly float[] edge = { 0f, 1f, 1f, 0f };
        static readonly float[] ring = { 0f, 0.82f, 0.94f, 1.06f };
        static readonly float[] ringAlpha = { 0.35f, 0.55f, 1f, 0f };

        void BuildDisc(float alpha, float k)
        {
            Vector3 c = from != null ? from.position : fixedPoint;
            // Rings: the middle faint, a bright band near the rim, soft outside.
            for (int s = 0; s < DiscSegments; s++)
            {
                float ang = s / (float)DiscSegments * Mathf.PI * 2f;
                Vector3 d = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
                for (int j = 0; j < 4; j++)
                {
                    Vector3 p = c + d * (radius * ring[j]);
                    p.y = OceanWaves.HeightAt(p) + 0.3f;
                    verts.Add(p);
                    var col = Red; col.a = alpha * ringAlpha[j] * (j == 0 ? Mathf.Lerp(0.3f, 1f, k) : 1f);
                    cols.Add(col);
                }
            }
            for (int s = 0; s < DiscSegments; s++)
            {
                int b = s * 4, n = ((s + 1) % DiscSegments) * 4;
                for (int j = 0; j < 3; j++) Quad(b + j, b + j + 1, n + j + 1, n + j);
            }
        }

        void Quad(int a, int b, int c, int d)
        {
            tris.Add(a); tris.Add(b); tris.Add(c);
            tris.Add(a); tris.Add(c); tris.Add(d);
        }
    }
}
