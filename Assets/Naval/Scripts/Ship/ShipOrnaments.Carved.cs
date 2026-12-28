using System.Collections.Generic;
using UnityEngine;

namespace Naval
{
    /// <summary>
    /// The nations' carvings, placed from the sculpted parts of Tools/Blender/carving_kit.py. Parts are modelled in
    /// metres for the 34 m hull and scaled by <c>c.k</c>; pivots, swings and feature points are set here.
    /// </summary>
    public static partial class ShipOrnaments
    {
        static readonly float[] Sides = { -1f, 1f };

        /// <summary>A sculpted part. <paramref name="s"/> = -1 mirrors it to the other side of the ship.</summary>
        static GameObject Carve(Ctx c, string piece, Vector3 pos, Quaternion rot, float scale, Transform parent = null, float s = 1f)
            => ShipKit.Spawn(piece, parent != null ? parent : c.root, pos, rot, new Vector3(s * scale, scale, scale), c.b.Mat, piece);

        static GameObject Carve(Ctx c, string piece, Vector3 pos, float scale, Transform parent = null, float s = 1f)
            => Carve(c, piece, pos, Quaternion.identity, scale, parent, s);

        /// <summary>
        /// A part modelled flat (x out of the hull, y up, z forward) bent onto the ship's side: its origin at height
        /// <paramref name="y"/> on section <paramref name="zn"/>, turned by <paramref name="pitch"/> degrees in the hull's plane.
        /// </summary>
        static void Wrap(Ctx c, string piece, float s, float zn, float y, float scale, float @out = 0.05f, float pitch = 0f)
        {
            if (!ShipKit.TryGet(piece, out var p) || !p.Mesh.isReadable) return;
            var v = p.Mesh.vertices;
            var n = p.Mesh.normals;
            float z0 = c.Z(zn), half = Mathf.Abs(c.BowZ);
            var turn = Quaternion.Euler(pitch, 0f, 0f);
            float At(float yy, float zz) => c.Side(Mathf.Clamp(zz / half, -0.99f, 0.985f), Mathf.Max(yy, 0.1f));
            for (int i = 0; i < v.Length; i++)
            {
                var q = turn * v[i] * scale;
                var m = turn * n[i];
                float yy = y + q.y, zz = z0 + q.z;
                const float e = 0.25f;
                float x = At(yy, zz), dy = (At(yy + e, zz) - At(yy - e, zz)) / (2f * e), dz = (At(yy, zz + e) - At(yy, zz - e)) / (2f * e);
                v[i] = new Vector3(s * (x + @out + q.x), yy, zz);
                var t = new Vector3(m.x, m.y - m.x * dy, m.z - m.x * dz).normalized;
                n[i] = new Vector3(s * t.x, t.y, t.z);
            }
            var mesh = new Mesh { name = "Wrapped " + piece };
            if (v.Length > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.vertices = v;
            mesh.normals = n;
            mesh.uv = p.Mesh.uv;
            mesh.subMeshCount = p.Mesh.subMeshCount;
            for (int i = 0; i < p.Mesh.subMeshCount; i++)
            {
                var t = p.Mesh.GetTriangles(i);
                if (s < 0f) for (int j = 0; j < t.Length; j += 3) (t[j + 1], t[j + 2]) = (t[j + 2], t[j + 1]);
                mesh.SetTriangles(t, i);
            }
            mesh.RecalculateBounds();
            MeshOwner.Of(c.b.gameObject).Add(mesh);
            var go = new GameObject(piece);
            go.transform.SetParent(c.root, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mats = new Material[p.Slots.Length];
            for (int i = 0; i < mats.Length; i++) mats[i] = KitPalette.For(p.Slots[i]) ?? c.b.Mat(p.Slots[i]);
            go.AddComponent<MeshRenderer>().sharedMaterials = mats;
        }

        static void Eagle(Ctx c)
        {
            float k = c.k;
            Carve(c, "EagleHead", new Vector3(0f, c.Rail(1f) + 0.4f * k, c.BowZ + 0.6f * k), k);
            foreach (float s in Sides) Wrap(c, "EagleWing", s, 0.66f, c.Rail(0.66f) - 1.2f * k, k, 0.12f);
            var tail = Pivot(c, "Tail Feathers", new Vector3(0f, c.SternTop - 0.6f, c.SternZ + 0.4f), Quaternion.identity);
            Carve(c, "EagleTail", Vector3.zero, k, tail);
            c.anim.Add(tail, Vector3.forward, 6f, 1.3f, 0f);
        }

        static void Lion(Ctx c)
        {
            float k = c.k;
            Carve(c, "LionHead", new Vector3(0f, c.Rail(1f) + 0.2f * k, c.BowZ + 0.6f * k), k);
            var tail = Pivot(c, "Tail", new Vector3(0f, c.SternTop - 0.5f, c.SternZ + 0.3f), Quaternion.identity);
            Carve(c, "LionTail", Vector3.zero, k, tail);
            c.anim.Add(tail, Vector3.up, 18f, 1.1f, 0f);
        }

        static void Rhino(Ctx c)
        {
            float k = c.k;
            Carve(c, "RhinoHead", new Vector3(0f, c.Rail(1f) - 0.9f * k, c.BowZ + 0.1f * k), k);
            foreach (float s in Sides)
                for (int i = 0; i < 4; i++)
                {
                    float zn = Mathf.Lerp(0.5f, -0.76f, i / 3f);
                    Wrap(c, "RhinoPlate", s, zn, c.Rail(zn) - 2.05f, k * 0.86f, 0.04f);
                }
        }

        static void Merchant(Ctx c)
        {
            // A deck crowded with goods either side of a clear centre walkway (the masts and guns stay free):
            // crate stacks under cargo nets, barrels standing and racked, and piles of sacks.
            float u = Mathf.Lerp(1f, c.k, 0.5f);     // props grow a little with the ship, not as fast as the hull
            float hb = c.b.beam * 0.5f, cs = 1.05f * u;

            Vector3 At(float zn, float side) => new Vector3(side * hb, c.Deck(zn), c.Z(zn));
            void Crate(Vector3 p, float size, float yaw) => Carve(c, "Crate", p, Quaternion.Euler(0f, yaw, 0f), size);
            void Sack(Vector3 p, float yaw) => Carve(c, "Sack", p, Quaternion.Euler(0f, yaw, 0f), 1.05f * u);
            void Barrel(Vector3 p, bool lying, float yaw)
                => Carve(c, "Barrel", p + Vector3.up * (lying ? 0.45f : 0.55f) * u, Quaternion.Euler(0f, yaw, 0f) * Quaternion.Euler(lying ? 90f : 0f, 0f, 0f), u);
            void Net(Vector3 p, float w, float d, float h)
                => ShipKit.Spawn("CargoNet", c.root, p, Quaternion.identity, new Vector3(w, h, d), c.b.Mat, "Net");

            foreach (float s in Sides)
            {
                // Forward: a netted crate stack (or barrels on the other side).
                var fwd = At(0.27f, s * 0.42f);
                if (s < 0f)
                {
                    for (int i = 0; i < 4; i++) Crate(fwd + new Vector3((i % 2 - 0.5f) * 1.04f, 0f, (i / 2 - 0.5f) * 1.04f) * cs, cs, 3f - i * 2f + (i % 2) * 90f);
                    Crate(fwd + new Vector3(0f, cs, 0f), cs * 0.95f, 12f);
                    Net(fwd, cs * 2.15f, cs * 2.15f, cs * 1.02f);
                }
                else
                {
                    for (int i = 0; i < 4; i++) Barrel(fwd + new Vector3((i % 2 - 0.5f) * 0.95f, 0f, (i / 2 - 0.5f) * 0.95f) * u, false, i * 65f);
                    Barrel(fwd + Vector3.up * 1.1f * u, false, 10f);
                    Sack(fwd + new Vector3(-0.2f, 0f, 1.3f) * u, 20f);
                }
                // Midships: sacks heaped against crates.
                var mid = At(-0.02f, s * 0.4f);
                Crate(mid + Vector3.back * 0.6f * u, cs, s * 8f);
                Crate(mid + new Vector3(0f, cs, -0.6f * u), cs * 0.8f, s * -14f);
                for (int i = 0; i < 4; i++)
                    Sack(mid + new Vector3((i % 2 - 0.5f) * 0.9f, (i / 3) * 0.5f, 0.75f + (i / 2) * 0.7f) * u, i * 37f + s * 15f);
                // Aft: barrels racked on their sides, a pyramid lashed down.
                var aft = At(-0.42f, s * 0.42f);
                for (int i = 0; i < 3; i++) Barrel(aft + Vector3.forward * (i - 1) * 0.9f * u, true, 90f);
                for (int i = 0; i < 2; i++) Barrel(aft + new Vector3(0f, 0.75f, (i - 0.5f) * 0.9f) * u, true, 90f);
                Net(aft, 1.2f * u, 2.6f * u, 1.62f * u);
                Crate(aft + Vector3.forward * 1.95f * u, cs * 0.8f, 30f);
            }
        }
    }
}
