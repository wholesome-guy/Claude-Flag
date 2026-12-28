using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Naval.ModelReview;
using UnityEditor;
using UnityEngine;

namespace Naval.EditorTools
{
    /// <summary>
    /// Sunlit close-ups of Model Library models, for judging a rework: open the library (Play), then call
    /// <see cref="Run"/> with one shot per line: "id[@variant] name yaw pitch distance height". Yaw is measured from the sun
    /// (0 = sun behind the camera), distance is in model sizes, height is where to aim (0 = bottom, 1 = top).
    /// "id!low" or "id!medium" shows another model set. PNGs go to ModelReview/style/.
    /// </summary>
    public static class ModelShots
    {
        const BindingFlags Any = BindingFlags.NonPublic | BindingFlags.Instance;
        public static string Status = "idle";

        class Shot { public string id, name; public ModelQuality.Level quality; public int variant, stage; public float yaw, pitch, dist, height, side, turn; }

        public static string Run(string lines, int width = 960, int height = 540)
        {
            var lib = UnityEngine.Object.FindAnyObjectByType<ModelLibrary>();
            if (!EditorApplication.isPlaying || lib == null) return "Open the Model Library first.";
            var shots = new List<Shot>();
            var ci = System.Globalization.CultureInfo.InvariantCulture;
            foreach (var line in lines.Split('\n'))
            {
                var p = line.Trim().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                if (p.Length < 6) continue;
                var set = p[0].Split('!');
                var at = set[0].Split('@');
                shots.Add(new Shot
                {
                    quality = set.Length > 1 ? (ModelQuality.Level)Enum.Parse(typeof(ModelQuality.Level), set[1], true) : ModelQuality.Level.High,
                    id = at[0], variant = at.Length > 1 ? int.Parse(at[1]) : 0, name = p[1],
                    yaw = float.Parse(p[2], ci), pitch = float.Parse(p[3], ci), dist = float.Parse(p[4], ci), height = float.Parse(p[5], ci),
                    side = p.Length > 6 ? float.Parse(p[6], ci) : 0.5f, stage = p.Length > 7 ? int.Parse(p[7]) : 0,
                    turn = p.Length > 8 ? float.Parse(p[8], ci) : 0f,
                });
            }
            Application.runInBackground = true;
            float sun = 0f, brightest = 0f;
            foreach (var l in UnityEngine.Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
                if (l.type == LightType.Directional && l.enabled && l.intensity > brightest) { brightest = l.intensity; sun = l.transform.eulerAngles.y; }
            string dir = Path.GetFullPath("ModelReview/style");
            Directory.CreateDirectory(dir);
            var T = typeof(ModelLibrary);
            void Set(string f, object v) => T.GetField(f, Any).SetValue(lib, v);
            object Call(string m, params object[] a) => T.GetMethod(m, Any).Invoke(lib, a);
            int i = 0, phase = 0;
            string shown = null;
            double next = 0;
            Status = "running";
            void Tick()
            {
                if (!EditorApplication.isPlaying || lib == null) { EditorApplication.update -= Tick; Status = "stopped"; return; }
                if (EditorApplication.timeSinceStartup < next) return;
                if (i >= shots.Count) { EditorApplication.update -= Tick; Status = "done " + shots.Count; return; }
                var s = shots[i];
                try
                {
                    string key = s.id + "@" + s.variant + "#" + s.stage + "/" + s.turn + s.quality;
                    if (phase == 0)
                    {
                        phase = 1;
                        if (shown == key) return;
                        int idx = ModelCatalogue.All.FindIndex(m => m.id == s.id);
                        if (idx < 0) { Debug.LogWarning("[ModelShots] no model " + s.id); i++; phase = 0; return; }
                        Set("index", idx); Set("variant", s.variant); Set("quality", s.quality);
                        Call("Spawn");
                        shown = key;
                        // Turned to put another side in the sun.
                        var made = (GameObject)T.GetField("spawnedRoot", Any).GetValue(lib);
                        if (made) made.transform.rotation = Quaternion.Euler(0f, s.turn, 0f);
                        if (s.stage > 0)
                            foreach (var h in UnityEngine.Object.FindObjectsByType<Health>(FindObjectsSortMode.None))
                                h.NetSet(h.maxHealth * new[] { 1f, 0.7f, 0.45f, 0.2f, 0.06f }[s.stage], h.maxHealth, null, false);
                        next = EditorApplication.timeSinceStartup + (s.stage > 0 ? 4.0 : s.id.StartsWith("boss") ? 1.6 : 0.7);
                    }
                    else if (phase == 1)
                    {
                        var b = (Bounds?)Call("ModelBounds");
                        if (b != null)
                        {
                            var bb = b.Value;
                            Set("userMoved", true); Set("yaw", sun + s.yaw); Set("pitch", s.pitch);
                            Set("dist", bb.extents.magnitude * 1.7f * s.dist);
                            Set("pivot", new Vector3(bb.center.x, Mathf.Lerp(bb.min.y, bb.max.y, s.height), Mathf.Lerp(bb.min.z, bb.max.z, s.side)));
                        }
                        phase = 2;
                        next = EditorApplication.timeSinceStartup + 0.12;
                    }
                    else
                    {
                        var tex = (Texture2D)Call("Render", width, height);
                        File.WriteAllBytes(Path.Combine(dir, s.name + ".png"), tex.EncodeToPNG());
                        UnityEngine.Object.Destroy(tex);
                        i++; phase = 0;
                    }
                }
                catch (Exception e) { Debug.LogException(e); i++; phase = 0; }
            }
            EditorApplication.update += Tick;
            return "started " + shots.Count + " shots, sun yaw " + sun;
        }

        /// <summary>
        /// Builds every model in the library at every level, one a frame, and writes what each is made of (triangles,
        /// materials) and what failed: nothing visible, a missing material, or a level that isn't lighter than the one above.
        /// </summary>
        public static void Sweep(string file)
        {
            var lib = UnityEngine.Object.FindAnyObjectByType<ModelLibrary>();
            if (!EditorApplication.isPlaying || lib == null) { Status = "Open the Model Library first."; return; }
            var T = typeof(ModelLibrary);
            var sb = new System.Text.StringBuilder();
            int n = ModelCatalogue.All.Count, i = 0, phase = 0, bad = 0;
            var tris = new long[3];
            Application.runInBackground = true;
            Status = "sweeping";
            void Tick()
            {
                if (!EditorApplication.isPlaying || lib == null) { EditorApplication.update -= Tick; Status = "stopped"; return; }
                if (i >= n)
                {
                    EditorApplication.update -= Tick;
                    File.WriteAllText(file, sb.ToString());
                    Status = "swept " + n + " models at 3 levels, " + bad + " problems";
                    return;
                }
                var e = ModelCatalogue.All[i];
                int level = phase / 2;
                try
                {
                    if (phase % 2 == 0)
                    {
                        T.GetField("index", Any).SetValue(lib, i);
                        T.GetField("variant", Any).SetValue(lib, 0);
                        T.GetField("quality", Any).SetValue(lib, (ModelQuality.Level)level);
                        T.GetMethod("Spawn", Any).Invoke(lib, null);
                    }
                    else
                    {
                        long t = 0; int missing = 0;
                        var made = (GameObject)T.GetField("spawnedRoot", Any).GetValue(lib);
                        if (made)
                            foreach (var r in made.GetComponentsInChildren<Renderer>())
                            {
                                var mesh = r is SkinnedMeshRenderer sk ? sk.sharedMesh : r.TryGetComponent(out MeshFilter mf) ? mf.sharedMesh : null;
                                if (!mesh || !r.enabled) continue;
                                for (int k = 0; k < mesh.subMeshCount; k++) t += mesh.GetIndexCount(k) / 3;
                                foreach (var m in r.sharedMaterials) if (!m) missing++;
                            }
                        tris[level] = t;
                        if (t == 0 || missing > 0) { bad++; sb.AppendLine("PROBLEM " + e.id + " " + (ModelQuality.Level)level + ": " + t + " triangles, " + missing + " missing materials"); }
                        if (level == 2)
                        {
                            bool heavier = tris[0] > tris[1] || tris[1] > tris[2];
                            sb.AppendLine((heavier ? "HEAVIER " : "") + (tris[0] == tris[2] ? "SAME " : "") + e.id + " " + tris[0] + " " + tris[1] + " " + tris[2]);
                        }
                    }
                }
                catch (Exception x) { bad++; sb.AppendLine("PROBLEM " + e.id + " " + (ModelQuality.Level)level + ": " + (x.InnerException ?? x).Message); }
                if (++phase == 6) { phase = 0; i++; }
            }
            EditorApplication.update += Tick;
        }

        /// <summary>
        /// Every navy at every size: where its guns, drop points and helm sit, and its colliders, as text to compare
        /// before and after a rework. Two ships a frame, each freed before the next pair: building them all in one go
        /// once ran the machine out of memory. Watch <see cref="Status"/> for the average size and build time of a
        /// ship. Needs Play mode.
        /// </summary>
        public static void Geometry(string file, ModelQuality.Level level)
        {
            var sb = new System.Text.StringBuilder();
            var ci = System.Globalization.CultureInfo.InvariantCulture;
            string V(Vector3 p) => p.x.ToString("0.000", ci) + "," + p.y.ToString("0.000", ci) + "," + p.z.ToString("0.000", ci);
            int ships = 0; long verts = 0, tris = 0; double ms = 0;
            var navies = (Navy[])Enum.GetValues(typeof(Navy));
            int next = 0, frame = -1;
            Status = "measuring";
            void One(Navy n, int s)
            {
                UnityEngine.Random.InitState(42 + s);
                ModelQuality.Force(level);
                var sw = System.Diagnostics.Stopwatch.StartNew();
                var go = ShipFactory.CreateEnemy(new Vector3(0f, 500f, 0f), Quaternion.identity, n, (ShipSize)s, 5f);
                var b = go.GetComponent<ShipBuilder>();
                b.EnsureBuilt();
                ms += sw.Elapsed.TotalMilliseconds;
                ships++;
                var t0 = go.transform;
                void D(string k, Transform t) { if (t) sb.AppendLine("  " + k + " " + V(t0.InverseTransformPoint(t.position)) + " f " + V(t0.InverseTransformDirection(t.forward))); }
                sb.AppendLine(n + "/" + s);
                foreach (var t in b.LeftCannons) D("L", t);
                foreach (var t in b.RightCannons) D("R", t);
                foreach (var t in b.ChaseCannons) D("C", t);
                foreach (var t in b.Swivels) D("S", t);
                D("M", b.Mortar); D("B", b.BarrelDrop); D("bow", b.BowPoint); D("cap", b.Captain); D("wheel", b.Wheel);
                foreach (var c in go.GetComponentsInChildren<Collider>())
                    sb.AppendLine("  col " + c.name + " " + c.GetType().Name + " " + V(t0.InverseTransformPoint(c.transform.position))
                        + (c is BoxCollider bc ? " " + V(bc.center) + " " + V(bc.size) : c is CapsuleCollider cc ? " r" + cc.radius.ToString(ci) + " h" + cc.height.ToString(ci) : ""));
                foreach (var mf in go.GetComponentsInChildren<MeshFilter>())
                {
                    if (!mf.sharedMesh || !mf.TryGetComponent(out Renderer r) || !r.enabled) continue;
                    verts += mf.sharedMesh.vertexCount;
                    for (int k = 0; k < mf.sharedMesh.subMeshCount; k++) tris += mf.sharedMesh.GetIndexCount(k) / 3;
                }
                go.SetActive(false);
                UnityEngine.Object.Destroy(go);
            }
            void Tick()
            {
                if (!EditorApplication.isPlaying) { EditorApplication.update -= Tick; Status = "stopped"; return; }
                if (Time.frameCount == frame) return;   // let last frame's ships be freed first
                frame = Time.frameCount;
                try
                {
                    for (int i = 0; i < 2 && next < navies.Length * 4; i++, next++) One(navies[next / 4], next % 4);
                }
                catch (Exception e) { EditorApplication.update -= Tick; ModelQuality.Force(null); Status = "failed: " + e.Message; Debug.LogException(e); return; }
                if (next < navies.Length * 4) return;
                EditorApplication.update -= Tick;
                ModelQuality.Force(null);
                File.WriteAllText(file, sb.ToString());
                Status = $"{level}: {ships} ships, {verts / ships} vertices and {tris / ships} triangles each, {ms / ships:0.0} ms to build";
                File.AppendAllText(file + ".cost", Status + "\n");
            }
            Application.runInBackground = true;
            EditorApplication.update += Tick;
        }
    }
}
