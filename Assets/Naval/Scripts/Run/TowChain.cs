using UnityEngine;

namespace Naval
{
    /// <summary>
    /// An iron chain between two anchors: the stern of the towing ship and the bow of the prize.
    /// Built on the Verlet rope you wrote (points that remember where they were, then a few passes
    /// that pull each pair back to one link's length), with three changes for the sea:
    /// real gravity (scaled by dt²), damping, and water that floats sagging links back up to the surface.
    /// Purely visual: every machine runs its own; the pull itself is in <see cref="TowedPrize"/>.
    /// </summary>
    public class TowChain : MonoBehaviour
    {
        const int Nodes = 26;
        const int ConstraintRuns = 24;
        const float Gravity = -16f;
        const float Damping = 0.985f;

        Transform from, to;
        float segment;
        readonly Vector3[] current = new Vector3[Nodes];
        readonly Vector3[] previous = new Vector3[Nodes];
        readonly Transform[] links = new Transform[Nodes - 1];

        static Mesh linkMesh;
        static Material iron;

        /// <summary>Lay a chain of <paramref name="length"/> metres between two anchors.</summary>
        public static TowChain Create(Transform from, Transform to, float length)
        {
            var go = new GameObject("Tow Chain");
            var c = go.AddComponent<TowChain>();
            c.from = from; c.to = to;
            c.segment = length / (Nodes - 1);
            if (linkMesh == null) linkMesh = BuildLinkMesh(c.segment * 1.42f, 0.62f, 0.12f);
            if (iron == null) iron = ShipMaterials.Lit(new Color(0.22f, 0.21f, 0.2f), 0.55f, true);   // double-sided: winding unchecked on paper
            // Start as a straight line between the anchors, so it doesn't whip into place.
            for (int i = 0; i < Nodes; i++)
            {
                Vector3 p = Vector3.Lerp(from.position, to.position, i / (Nodes - 1f));
                c.current[i] = c.previous[i] = p;
            }
            for (int i = 0; i < Nodes - 1; i++)
            {
                var link = new GameObject("Link");
                link.transform.SetParent(go.transform, false);
                link.AddComponent<MeshFilter>().sharedMesh = linkMesh;
                var r = link.AddComponent<MeshRenderer>();
                r.sharedMaterial = iron;
                c.links[i] = link.transform;
            }
            return c;
        }

        /// <summary>Where the chain is now, for the snap effect when it is cut.</summary>
        public Vector3 Middle => current[Nodes / 2];

        void LateUpdate()
        {
            if (from == null || to == null) { Destroy(gameObject); return; }
            // Simulate in the frame, against the rendered ship positions, so the ends never lag a frame behind.
            float dt = Mathf.Min(Time.deltaTime, 1f / 30f);
            if (dt <= 0f) { Draw(); return; }
            Simulate(dt);
            Draw();
        }

        void Simulate(float dt)
        {
            for (int i = 1; i < Nodes - 1; i++)
            {
                Vector3 velocity = (current[i] - previous[i]) * Damping;
                previous[i] = current[i];
                current[i] += velocity + Vector3.up * (Gravity * dt * dt);
                // The sea: links that sag below the surface float back up, and drag in the water.
                float sea = OceanWaves.HeightAt(current[i]) - 0.35f;
                if (current[i].y < sea)
                {
                    current[i].y = Mathf.Lerp(current[i].y, sea, 0.35f);
                    previous[i] = Vector3.Lerp(previous[i], current[i], 0.25f);
                }
            }
            for (int run = 0; run < ConstraintRuns; run++) Constrain();
        }

        void Constrain()
        {
            current[0] = from.position;
            current[Nodes - 1] = to.position;
            for (int i = 0; i < Nodes - 1; i++)
            {
                Vector3 between = current[i] - current[i + 1];
                float distance = between.magnitude;
                if (distance < 1e-5f) continue;
                Vector3 change = between / distance * (distance - segment);
                // A pinned end doesn't move: its neighbour takes the whole correction.
                bool firstPinned = i == 0, secondPinned = i + 1 == Nodes - 1;
                if (firstPinned && secondPinned) continue;
                if (firstPinned) current[i + 1] += change;
                else if (secondPinned) current[i] -= change;
                else { current[i] -= change * 0.5f; current[i + 1] += change * 0.5f; }
            }
        }

        void Draw()
        {
            for (int i = 0; i < Nodes - 1; i++)
            {
                Vector3 a = current[i], b = current[i + 1];
                Vector3 d = b - a;
                if (d.sqrMagnitude < 1e-6f) d = Vector3.forward * 0.01f;
                // Every other link turned a quarter round, so they interlock like a real chain.
                links[i].SetPositionAndRotation((a + b) * 0.5f,
                    Quaternion.LookRotation(d, Vector3.up) * Quaternion.Euler(0f, 0f, i % 2 == 0 ? 0f : 90f));
            }
        }

        /// <summary>One oval chain link along +Z: a tube swept round a stadium (two half circles and two straights).</summary>
        static Mesh BuildLinkMesh(float length, float width, float thickness)
        {
            const int pathSteps = 28, ringSteps = 8;
            float r = width * 0.5f;
            float straight = Mathf.Max(0f, length - width) * 0.5f;
            var path = new Vector3[pathSteps];
            var tangent = new Vector3[pathSteps];
            // Walk the stadium: a half circle at +Z, the -X straight, a half circle at -Z, the +X straight.
            for (int i = 0; i < pathSteps; i++)
            {
                float a = i / (float)pathSteps * Mathf.PI * 2f;
                float x = Mathf.Cos(a) * r, z = Mathf.Sin(a) * r;
                z += Mathf.Sign(z) * straight;
                path[i] = new Vector3(x, 0f, z);
            }
            for (int i = 0; i < pathSteps; i++)
                tangent[i] = (path[(i + 1) % pathSteps] - path[(i + pathSteps - 1) % pathSteps]).normalized;

            var verts = new Vector3[pathSteps * ringSteps];
            var normals = new Vector3[verts.Length];
            for (int i = 0; i < pathSteps; i++)
            {
                Vector3 outward = Vector3.Cross(tangent[i], Vector3.up).normalized;
                if (Vector3.Dot(outward, path[i]) < 0f) outward = -outward;
                for (int j = 0; j < ringSteps; j++)
                {
                    float b = j / (float)ringSteps * Mathf.PI * 2f;
                    Vector3 n = outward * Mathf.Cos(b) + Vector3.up * Mathf.Sin(b);
                    verts[i * ringSteps + j] = path[i] + n * thickness;
                    normals[i * ringSteps + j] = n;
                }
            }
            var tris = new int[pathSteps * ringSteps * 6];
            int t = 0;
            for (int i = 0; i < pathSteps; i++)
            {
                int i2 = (i + 1) % pathSteps;
                for (int j = 0; j < ringSteps; j++)
                {
                    int j2 = (j + 1) % ringSteps;
                    int a = i * ringSteps + j, b = i2 * ringSteps + j, c = i2 * ringSteps + j2, d = i * ringSteps + j2;
                    tris[t++] = a; tris[t++] = d; tris[t++] = b;
                    tris[t++] = b; tris[t++] = d; tris[t++] = c;
                }
            }
            var mesh = new Mesh { name = "Chain Link", vertices = verts, normals = normals, triangles = tris };
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
