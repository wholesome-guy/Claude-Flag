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

        // ---- helpers for the nations below

        /// <summary>A part 1 long (along z) stretched from a to b.</summary>
        static void Span(Ctx c, string piece, Vector3 a, Vector3 b, float width, float length = 1f, Transform parent = null)
            => ShipKit.Spawn(piece, parent != null ? parent : c.root, a, Quaternion.LookRotation(b - a), new Vector3(width, width, (b - a).magnitude / length), c.b.Mat, piece);

        /// <summary>A leg from the hull's side, turned towards <paramref name="dz"/> and stretched so its foot, modelled
        /// <paramref name="drop"/> below the root, reaches height <paramref name="footY"/>.</summary>
        static Transform Leg(Ctx c, string piece, float s, Vector3 root, float reach, float dz, float drop, float footY, float phase, Vector3 axis, float amp, float speed)
        {
            var leg = Pivot(c, "Leg", root, Quaternion.identity);
            ShipKit.Spawn(piece, leg, Vector3.zero, Quaternion.Euler(0f, -s * Mathf.Atan2(dz, reach) * Mathf.Rad2Deg, 0f),
                new Vector3(s * c.k, (root.y - footY) / drop, c.k), c.b.Mat, piece);
            c.anim.Add(leg, axis, amp, speed, phase);
            return leg;
        }

        /// <summary>Tail or flukes swinging on a pivot.</summary>
        static Transform Swing(Ctx c, string piece, Vector3 at, float scale, Vector3 axis, float amp, float speed, Quaternion? rot = null)
        {
            var t = Pivot(c, "Tail", at, Quaternion.identity);
            Carve(c, piece, Vector3.zero, rot ?? Quaternion.identity, scale, t);
            c.anim.Add(t, axis, amp, speed, 0f);
            return t;
        }

        static void Crocodile(Ctx c)
        {
            float k = c.k;
            Carve(c, "CrocHead", new Vector3(0f, 0.95f * k, c.BowZ - 1.2f * k), k);
            foreach (float s in Sides)
            {
                for (int i = 0; i < 10; i++)
                {
                    float zn = Mathf.Lerp(0.55f, -0.9f, i / 9f);
                    Carve(c, "CrocScute", OnSide(c, s, zn, c.Rail(zn) + 0.05f, -0.1f), k * 0.85f, null, s);
                }
                Carve(c, "CrocFoot", OnSide(c, s, 0.5f, 0.75f * k, -0.05f), k * 0.72f, null, s);
                Carve(c, "CrocFoot", OnSide(c, s, -0.62f, 0.75f * k, -0.05f), k * 0.72f, null, s);
            }
            Swing(c, "CrocTail", new Vector3(0f, 0.9f * k, c.SternZ + 0.5f), k, Vector3.up, 16f, 1.2f);
        }

        static void Bear(Ctx c)
        {
            float k = c.k;
            Carve(c, "BearHead", new Vector3(0f, c.Rail(1f) - 0.2f * k, c.BowZ + 0.2f * k), k);
            foreach (float s in Sides) Carve(c, "BearPaw", OnSide(c, s, 0.7f, 1.3f * k, -0.1f), k, null, s);
            Carve(c, "BearTail", new Vector3(0f, c.SternTop - 1f, c.SternZ - 0.2f), k);
        }

        static void Deer(Ctx c)
        {
            float k = c.k;
            Carve(c, "DeerHead", new Vector3(0f, c.Rail(1f) + 0.9f * k, c.BowZ + 0.9f * k), k);
            foreach (float s in Sides)
                for (int i = 0; i < 4; i++)
                {
                    float zn = Mathf.Lerp(0.52f, -0.66f, i / 3f);
                    Wrap(c, "Dapples", s, zn, c.Rail(zn) - 1.25f * k, k * 0.8f, 0.1f);
                }
            Swing(c, "DeerTail", new Vector3(0f, c.SternTop - 0.4f, c.SternZ + 0.2f), k, Vector3.right, 14f, 3f);
        }

        static void Tortoise(Ctx c)
        {
            float k = c.k;
            ShipKit.Spawn("TortoiseShell", c.root, new Vector3(0f, c.Deck(0f) + 0.2f, c.Z(-0.05f)), Quaternion.identity,
                new Vector3(c.b.beam * 1.05f, 7f * k, c.b.length * 0.62f), c.b.Mat, "Shell");
            Carve(c, "TortoiseHead", new Vector3(0f, c.Rail(1f) - 0.6f * k, c.BowZ - 0.5f * k), k);
            foreach (float s in Sides)
                foreach (float zn in new[] { 0.55f, -0.65f })
                {
                    var piv = Pivot(c, "Flipper", OnSide(c, s, zn, 0.45f, -0.2f), Quaternion.Euler(0f, s * (zn > 0f ? 8f : 30f), 0f));
                    Carve(c, zn > 0f ? "TurtleFlipper" : "TurtleHindFlipper", Vector3.zero, k, piv, s);
                    c.anim.Add(piv, Vector3.forward, 14f, 1.4f, zn > 0f ? 0f : Mathf.PI);
                }
        }

        static void Cat(Ctx c)
        {
            float k = c.k;
            Carve(c, "CatHead", new Vector3(0f, c.Rail(1f) + 0.9f * k, c.BowZ + 0.9f * k), k * 1.1f);
            Swing(c, "CatTail", new Vector3(0f, c.SternTop - 0.3f, c.SternZ + 0.3f), k, Vector3.forward, 14f, 1.6f);
        }

        static void Leopard(Ctx c)
        {
            float k = c.k;
            Carve(c, "LeopardHead", new Vector3(0f, c.Rail(1f) + 0.8f * k, c.BowZ + 0.9f * k), k * 1.1f);
            foreach (float s in Sides)
                for (int i = 0; i < 6; i++)
                {
                    float zn = Mathf.Lerp(0.66f, -0.82f, i / 5f);
                    Wrap(c, "Rosettes", s, zn, c.Rail(zn) - 1.25f * k, k * 0.85f, 0.09f);
                }
            Swing(c, "LeopardTail", new Vector3(0f, c.SternTop - 0.4f, c.SternZ + 0.3f), k, Vector3.up, 20f, 0.9f);
        }

        static void Sabertooth(Ctx c)
        {
            float k = c.k;
            Carve(c, "SaberHead", new Vector3(0f, c.Rail(1f) + 0.5f * k, c.BowZ + 0.8f * k), k * 1.2f);
            foreach (float s in Sides)
            {
                for (int i = 0; i < 6; i++)
                {
                    float zn = Mathf.Lerp(0.6f, -0.55f, i / 5f);
                    Carve(c, "SaberRib", OnSide(c, s, zn, c.Rail(zn) + 0.1f, -0.1f), k * 0.85f, null, s);
                }
                for (int i = 0; i < 7; i++)
                {
                    float zn = Mathf.Lerp(0.5f, -0.8f, i / 6f) + 0.07f;
                    Wrap(c, "SaberStripe", s, zn, c.Rail(zn) - 1.6f, k, 0.03f);
                }
            }
            Swing(c, "SaberTail", new Vector3(0f, c.SternTop - 0.4f, c.SternZ + 0.3f), k, Vector3.up, 16f, 1.5f);
        }

        static void Crane(Ctx c)
        {
            float k = c.k;
            var neck = Pivot(c, "Neck", new Vector3(0f, c.Rail(1f) - 0.6f, c.BowZ - 0.6f), Quaternion.identity);
            Carve(c, "CraneNeck", Vector3.zero, k, neck);
            c.anim.Add(neck, Vector3.right, 4f, 0.9f, 0f);
            foreach (float s in Sides) Wrap(c, "CraneWing", s, 0.5f, c.Rail(0.5f) - 0.7f * k, k, 0.1f);
            Swing(c, "CraneTail", new Vector3(0f, c.SternTop - 0.6f, c.SternZ + 0.4f), k, Vector3.forward, 6f, 1.3f);
        }

        static void Peacock(Ctx c)
        {
            float k = c.k;
            var fan = Pivot(c, "Fan", new Vector3(0f, c.SternTop - 0.2f, c.SternZ + 1f), Quaternion.Euler(-12f, 0f, 0f));
            const int n = 15;
            float len = c.b.mastHeight * 0.06f;   // the feather is 10 tall
            for (int i = 0; i < n; i++)
            {
                var piv = Pivot(c, "Feather", new Vector3(0f, 0f, (i % 2) * 0.22f * k), Quaternion.identity, fan);
                ShipKit.Spawn("PeacockFeather", piv, Vector3.zero, Quaternion.Euler(0f, 0f, Mathf.Lerp(-80f, 80f, i / (n - 1f))), new Vector3(k * 1.3f, len, k), c.b.Mat, "Feather");
                c.anim.Add(piv, Vector3.forward, 2.5f, 1.6f, i * 0.4f);
            }
            Carve(c, "PeacockFanFoot", new Vector3(0f, 0f, -0.3f * k), k * 1.5f, fan);
            c.feat.fan = fan;
            Carve(c, "PeacockNeck", new Vector3(0f, c.Rail(1f) - 0.6f, c.BowZ - 0.6f), k);
            foreach (float s in Sides) Wrap(c, "PeacockWing", s, 0.55f, c.Rail(0.55f) - 0.9f * k, k * 0.9f, 0.1f);
        }

        static void Spider(Ctx c)
        {
            float k = c.k;
            Carve(c, "SpiderFace", new Vector3(0f, c.Rail(1f) - 0.3f * k, c.BowZ - 0.1f * k), k * 1.1f);
            Carve(c, "SpiderAbdomen", new Vector3(0f, c.SternTop + 1.2f * k, c.SternZ - 1.5f * k), k);
            foreach (float s in Sides)
                for (int i = 0; i < 4; i++)
                {
                    float zn = Mathf.Lerp(0.55f, -0.45f, i / 3f);
                    Leg(c, "SpiderLeg", s, OnSide(c, s, zn, c.Rail(zn) - 0.3f, -0.3f), 9.5f, (1.5f - i) * 2.6f, 5.5f, -1.5f,
                        i * 1.3f + (s > 0f ? 0f : Mathf.PI), Vector3.up, 6f, 2.2f);
                }
        }

        static void Elephant(Ctx c)
        {
            float k = c.k;
            var h = new Vector3(0f, c.Rail(1f), c.BowZ - 0.3f * k);
            Carve(c, "ElephantHead", h, k);
            var trunk = Pivot(c, "Trunk", h + new Vector3(0f, -1.1f, 1.8f) * k, Quaternion.identity);
            Carve(c, "ElephantTrunk", Vector3.zero, k, trunk);
            c.anim.Add(trunk, Vector3.right, 12f, 0.8f, 0f);
            foreach (float s in Sides)
            {
                var ear = Pivot(c, "Ear", h + new Vector3(s * 1.6f, 0.4f, -0.3f) * k, Quaternion.Euler(0f, s * 32f, 0f));
                Carve(c, "ElephantEar", Vector3.zero, k, ear, s);
                c.anim.Add(ear, Vector3.up, 12f * s, 1.3f, 0f);
            }
        }

        static void Giraffe(Ctx c)
        {
            float k = c.k;
            var neck = Pivot(c, "Neck", new Vector3(0f, c.ForeTop, c.Z(0.72f)), Quaternion.identity);
            Carve(c, "GiraffeNeck", Vector3.zero, k, neck);
            c.anim.Add(neck, Vector3.right, 3f, 0.7f, 0f);
            foreach (float s in Sides)
                for (int i = 0; i < 6; i++)
                {
                    float zn = Mathf.Lerp(0.68f, -0.8f, i / 5f);
                    Wrap(c, "GiraffePatches", s, zn, c.Rail(zn) - 1.35f * k, k * 0.95f, 0.08f);
                }
        }

        static void Scorpion(Ctx c)
        {
            float k = c.k;
            Carve(c, "ScorpionFace", new Vector3(0f, c.Rail(1f) - 0.7f * k, c.BowZ - 0.1f * k), k);
            foreach (float s in Sides)
            {
                var sh = OnSide(c, s, 0.82f, c.Rail(0.82f) - 0.8f, -0.2f);
                var elbow = sh + new Vector3(s * 3f, 0.6f, 3f) * k;
                var wrist = elbow + new Vector3(-s * 0.8f, 0.4f, 4f) * k;
                Span(c, "ScorpionArm", sh, elbow, k);
                Span(c, "ScorpionArm", elbow, wrist, k * 0.88f);
                Carve(c, "ScorpionJoint", elbow, k * 0.95f, null, s);
                var hand = Pivot(c, "Pincer", wrist, Quaternion.identity);
                Carve(c, "ScorpionHand", Vector3.zero, k, hand, s);
                var finger = Pivot(c, "Finger", new Vector3(-s * 0.5f, 0f, 2.4f) * k, Quaternion.identity, hand);
                Carve(c, "ScorpionFinger", Vector3.zero, k, finger, s);
                c.anim.Add(finger, Vector3.up, 16f * s, 2.4f, 0f);
                c.anim.Add(hand, Vector3.right, 5f, 0.8f, s);
                c.feat.claws.Add(finger);
                for (int i = 0; i < 3; i++)
                {
                    float zn = Mathf.Lerp(0.35f, -0.35f, i / 2f);
                    Leg(c, "ScorpionLeg", s, OnSide(c, s, zn, c.Rail(zn) - 0.5f, -0.1f), 5.6f, (1f - i) * 1.6f, 2.6f, -0.5f, i * 1.4f + s, Vector3.right, 3f, 1.6f);
                }
                for (int i = 0; i < 5; i++)
                {
                    float zn = Mathf.Lerp(0.6f, -0.7f, i / 4f);
                    Wrap(c, "ScorpionPlate", s, zn, c.Rail(zn) - 0.95f, k * 0.9f, 0.02f);
                }
            }
            // The tail: a chain of segments from the stern, up and over, ending in a stinger.
            var t0 = new Vector3(0f, c.SternTop - 0.5f, c.SternZ + 0.4f);
            float up = c.b.mastHeight * 0.5f;
            var path = Bez(t0, t0 + new Vector3(0f, up * 0.35f, -6f * k), t0 + new Vector3(0f, up * 1.15f, -3f * k), t0 + new Vector3(0f, up * 0.95f, 5f * k), 9);
            var tail = Pivot(c, "Tail", t0, Quaternion.identity);
            for (int i = 0; i < path.Length; i++)
            {
                var dir = (path[Mathf.Min(i + 1, path.Length - 1)] - path[Mathf.Max(i - 1, 0)]).normalized;
                float gap = Vector3.Distance(path[Mathf.Min(i + 1, path.Length - 1)], path[Mathf.Max(i - 1, 0)]) / (i == 0 || i == path.Length - 1 ? 1f : 2f);
                float sz = Mathf.Lerp(1.2f, 0.72f, i / (path.Length - 1f)) * k;
                ShipKit.Spawn("ScorpionSegment", tail, path[i] - t0, Quaternion.LookRotation(dir, new Vector3(0f, dir.z, -dir.y)),
                    new Vector3(sz, sz, Mathf.Max(sz, gap / 1.95f)), c.b.Mat, "Tail Segment");
            }
            var bulb = path[path.Length - 1] - t0 + new Vector3(0f, -0.5f, 1.4f) * k;
            Carve(c, "ScorpionSting", bulb, k, tail);
            var stingTip = bulb + new Vector3(0f, -2.8f, 2.4f) * k;
            c.anim.Add(tail, Vector3.right, 4f, 1.1f, 0f);
            c.feat.tailTip = new GameObject("Stinger Tip").transform;
            c.feat.tailTip.SetParent(tail, false);
            c.feat.tailTip.localPosition = stingTip;
            // The mortar fires from the stinger (its muzzle is a ship mount, not part of the moving tail).
            c.b.MoveMortar(c.root.localPosition + t0 + stingTip, Quaternion.Euler(-60f, 0f, 0f));
        }

        static void Crab(Ctx c)
        {
            float k = c.k;
            Carve(c, "CrabFace", new Vector3(0f, c.Rail(1f) - 0.5f * k, c.BowZ + 0.2f * k), k * 1.1f);
            foreach (float s in Sides)
            {
                float big = s > 0f ? 1.45f : 1f;   // the right claw is the crusher
                var sh = OnSide(c, s, 0.85f, c.Rail(0.85f) - 1f, -0.4f);
                var elbow = sh + new Vector3(s * 3.5f, 1.2f, 2f) * k;
                var wrist = elbow + new Vector3(-s * 1.2f, 0.5f, 3.2f) * k;
                Span(c, "CrabArm", sh, elbow, k * big);
                Span(c, "CrabArm", elbow, wrist, k * big);
                Carve(c, "CrabJoint", elbow, k * big, null, s);
                var hand = Pivot(c, "Claw", wrist, Quaternion.Euler(0f, -s * 15f, 0f));
                Carve(c, "CrabClaw", Vector3.zero, k * big, hand, s);
                var finger = Pivot(c, "Finger", new Vector3(-s * 0.1f, 0.6f, 3.2f) * k * big, Quaternion.identity, hand);
                Carve(c, "CrabFinger", Vector3.zero, k * big, finger, s);
                c.anim.Add(finger, Vector3.right, 14f, 2.2f + big, s);
                c.anim.Add(hand, Vector3.up, 6f * s, 0.9f, 0f);
                c.feat.claws.Add(finger);
                for (int i = 0; i < 4; i++)
                {
                    float zn = Mathf.Lerp(0.45f, -0.6f, i / 3f);
                    Leg(c, "CrabLeg", s, OnSide(c, s, zn, c.Rail(zn) - 0.7f, -0.2f), 6.5f, (1.5f - i) * 1.2f, 4.5f, -1.2f,
                        i * 1.6f + (s > 0f ? 0f : 0.8f), Vector3.right, 10f, 2.6f);
                }
                for (int i = 0; i < 7; i++)
                {
                    float zn = Mathf.Lerp(0.7f, -0.85f, i / 6f);
                    Carve(c, "CrabSpike", OnSide(c, s, zn, c.Rail(zn) - 0.2f, 0f), k, null, s);
                }
            }
        }

        static void Shark(Ctx c)
        {
            float k = c.k;
            Carve(c, "SharkHead", new Vector3(0f, 1.7f * k, c.BowZ - 0.4f * k), k);
            foreach (float s in Sides) Carve(c, "SharkFin", OnSide(c, s, 0.35f, 0.7f * k, -0.2f), Quaternion.Euler(0f, 0f, -s * 20f), k, null, s);
            Carve(c, "SharkDorsal", new Vector3(0f, c.SternTop + 0.2f * k, c.Z(-0.82f)), k);
            Swing(c, "SharkTail", new Vector3(0f, 0.8f * k, c.SternZ + 0.5f), k, Vector3.up, 18f, 2f);
        }

        static void Dragon(Ctx c)
        {
            float k = c.k;
            var neck = Pivot(c, "Neck", new Vector3(0f, c.Rail(1f) - 0.8f, c.BowZ - 0.8f), Quaternion.identity);
            Carve(c, "DragonNeck", Vector3.zero, k, neck);
            c.anim.Add(neck, Vector3.right, 5f, 0.7f, 0f);
            c.anim.Add(neck, Vector3.up, 6f, 0.45f, 1f);
            // Fire comes out here.
            var mouth = new GameObject("Mouth").transform;
            mouth.SetParent(neck, false);
            mouth.localPosition = new Vector3(0f, 6.6f, 7.8f) * k;
            c.feat.mouth = mouth;
            foreach (float s in Sides)
            {
                Wrap(c, "DragonWing", s, 0.42f, c.Rail(0.42f) - 0.7f * k, k, 0.12f);
                for (int i = 0; i < 10; i++)
                {
                    float zn = Mathf.Lerp(0.65f, -0.85f, i / 9f);
                    Carve(c, "DragonSpine", OnSide(c, s, zn, c.Rail(zn) + 0.1f, -0.15f), k * 0.75f, null, s);
                }
            }
            Swing(c, "DragonTail", new Vector3(0f, c.SternTop - 0.6f, c.SternZ + 0.4f), k, Vector3.up, 14f, 1f);
        }

        static void Penguin(Ctx c)
        {
            float k = c.k;
            Carve(c, "PenguinHead", new Vector3(0f, c.Rail(1f) + 1.7f * k, c.BowZ + 0.2f * k), k * 1.2f);
            foreach (float s in Sides)
            {
                Wrap(c, "PenguinSide", s, -0.02f, 1.7f * k, k, 0.08f);
                var fl = Pivot(c, "Flipper", OnSide(c, s, 0.15f, c.Rail(0.15f) - 0.4f, 0.1f), Quaternion.identity);
                Carve(c, "PenguinFlipper", Vector3.zero, Quaternion.Euler(0f, 0f, -s * 52f), k, fl, s);
                c.anim.Add(fl, Vector3.forward, 22f * s, 3f, 0f);
                Carve(c, "PenguinFoot", new Vector3(s * 1.7f * k, 0.5f * k, c.SternZ + 0.2f * k), k * 1.1f, null, s);
            }
        }

        static void Whale(Ctx c)
        {
            float k = c.k;
            var head = new Vector3(0f, 0f, c.BowZ - 1.2f * k);
            ShipKit.Spawn("WhaleHead", c.root, head, Quaternion.identity, new Vector3(c.b.beam / 9.5f, k, k), c.b.Mat, "Whale Head");
            foreach (float s in Sides)
            {
                var fin = Pivot(c, "Flipper", OnSide(c, s, 0.42f, 0.5f * k, -0.2f), Quaternion.identity);
                Carve(c, "WhaleFlipper", Vector3.zero, Quaternion.Euler(0f, s * 14f, -s * 22f), k, fin, s);
                c.anim.Add(fin, Vector3.forward, 10f * s, 0.8f, 0f);
            }
            var spout = new GameObject("Spout").transform;
            spout.SetParent(c.b.transform, false);
            spout.localPosition = c.root.localPosition + head + new Vector3(0f, 4.4f, -3.6f) * k;
            c.feat.spout = spout;
            Swing(c, "WhaleFlukes", new Vector3(0f, 0.6f * k, c.SternZ + 0.4f), k, Vector3.right, 12f, 0.9f);
        }

        static void Dolphin(Ctx c)
        {
            float k = c.k;
            Carve(c, "DolphinHead", new Vector3(0f, c.Rail(1f) - 0.1f * k, c.BowZ + 0.6f * k), k);
            foreach (float s in Sides)
            {
                Carve(c, "DolphinFlipper", OnSide(c, s, 0.5f, 0.8f * k, -0.2f), Quaternion.Euler(0f, 0f, -s * 24f), k, null, s);
                for (int i = 0; i < 4; i++) Wrap(c, "DolphinWave", s, Mathf.Lerp(0.62f, -0.68f, i / 3f), 1.55f * k, k, 0.06f);
            }
            Swing(c, "DolphinFlukes", new Vector3(0f, 0.7f * k, c.SternZ + 0.4f), k, Vector3.right, 16f, 1.8f);
        }

        static void Narwhal(Ctx c)
        {
            float k = c.k;
            var root = new Vector3(0f, c.Rail(1f) - 1.2f * k, c.BowZ - 0.3f);
            Carve(c, "NarwhalHead", root + new Vector3(0f, 0.1f, 0.1f) * k, k);
            Span(c, "NarwhalLance", root + new Vector3(0f, 0.35f, 0.4f) * k, root + new Vector3(0f, -1.5f * k, c.b.length * 0.62f), k, 20f);
            foreach (float s in Sides)
                for (int i = 0; i < 5; i++)
                {
                    float zn = Mathf.Lerp(0.6f, -0.78f, i / 4f);
                    Wrap(c, "NarwhalMottle", s, zn, c.Rail(zn) - 1.4f * k, k * 0.95f, 0.09f);
                }
            Swing(c, "NarwhalFlukes", new Vector3(0f, 0.6f * k, c.SternZ + 0.4f), k, Vector3.right, 12f, 1.2f);
        }

        static void Octopus(Ctx c)
        {
            float k = c.k;
            ShipKit.Spawn("OctopusMantle", c.root, new Vector3(0f, c.SternTop + 3.5f * k, c.SternZ + 3f * k), Quaternion.identity,
                new Vector3(c.b.beam * 0.9f / 8.8f, k, k), c.b.Mat, "Mantle");
            foreach (float s in Sides)
            {
                for (int i = 0; i < 4; i++)
                {
                    float zn = Mathf.Lerp(0.6f, -0.7f, i / 3f);
                    var piv = Pivot(c, "Tentacle", OnSide(c, s, zn, 0.6f * k, -0.3f), Quaternion.identity);
                    Carve(c, i % 2 == 0 ? "OctopusArmA" : "OctopusArmB", Vector3.zero, Quaternion.Euler(0f, s * (i - 1.5f) * 16f, 0f), k, piv, s);
                    c.anim.Add(piv, Vector3.forward, 10f * s, 1f, i * 0.9f);
                    c.anim.Add(piv, Vector3.up, 8f, 0.7f, i * 1.7f);
                }
                // Two arms curl up at the bow like a figurehead.
                var bow = Pivot(c, "Bow Arm", new Vector3(s * 0.5f * k, c.Rail(1f) - 1.5f * k, c.BowZ - 0.6f), Quaternion.identity);
                Carve(c, "OctopusBowArm", Vector3.zero, k, bow, s);
                c.anim.Add(bow, Vector3.forward, 8f * s, 1.2f, s);
            }
            var ink = new GameObject("Ink").transform;
            ink.SetParent(c.b.transform, false);
            ink.localPosition = c.root.localPosition + new Vector3(0f, 0.5f, c.SternZ - 1f);
            c.feat.spout = ink;
        }

        static void Pufferfish(Ctx c)
        {
            float k = c.k;
            // Spikes all over the hull: NavyTraits makes them bristle when it puffs up.
            var inflate = Pivot(c, "Spikes", Vector3.zero, Quaternion.identity);
            c.feat.inflate = inflate;
            foreach (float s in Sides)
            {
                for (int i = 0; i < 8; i++)
                    for (int r = 0; r < 3; r++)
                    {
                        float zn = Mathf.Lerp(0.8f, -0.85f, (i + (r % 2) * 0.5f) / 8f);
                        var n = new Vector3(s, (1 - r) * 0.35f, zn * 0.4f).normalized;
                        var spike = Pivot(c, "Spike", OnSide(c, s, zn, c.Rail(zn) - 0.5f - r * 1.2f, 0f), Quaternion.FromToRotation(Vector3.up, n), inflate);
                        Carve(c, "PufferSpike", Vector3.zero, k, spike);
                        spike.localScale = new Vector3(1f, 0.45f, 1f);
                        c.feat.spikes.Add(spike);
                    }
                for (int i = 0; i < 4; i++)
                {
                    float zn = Mathf.Lerp(0.5f, -0.75f, i / 3f);
                    Wrap(c, "PufferSpots", s, zn, c.Rail(zn) - 1.3f * k, k, 0.08f);
                }
                var fin = Pivot(c, "Side Fin", OnSide(c, s, 0.45f, 1.9f * k, 0f), Quaternion.identity);
                Carve(c, "PufferFin", Vector3.zero, Quaternion.Euler(0f, s * 20f, -s * 18f), k, fin, s);
                c.anim.Add(fin, Vector3.forward, 18f * s, 5f, 0f);
            }
            Carve(c, "PufferFace", new Vector3(0f, c.Rail(1f) - 1.5f * k, c.BowZ - 0.2f * k), k);
            Swing(c, "PufferTail", new Vector3(0f, 1.6f * k, c.SternZ + 0.3f), k, Vector3.up, 25f, 3f, Quaternion.Euler(0f, 0f, 90f) * Quaternion.Euler(0f, 90f, 0f));
        }

        static void Ghost(Ctx c)
        {
            float k = c.k;
            Carve(c, "GhostCaptain", new Vector3(0f, c.Rail(1f) + 1.4f * k, c.BowZ + 0.9f * k), k * 1.1f);
            foreach (float s in Sides)
                for (int i = 0; i < 3; i++)
                {
                    float zn = Mathf.Lerp(0.5f, -0.6f, i / 2f);
                    Wrap(c, "GhostChain", s, zn, c.Rail(zn) - 0.5f, k * 1.05f, 0.05f);
                }
        }
    }
}
