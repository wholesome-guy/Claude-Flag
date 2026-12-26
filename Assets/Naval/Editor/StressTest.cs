using System.Collections.Generic;
using System.IO;
using System.Text;
using Unity.Profiling;
using UnityEditor;
using UnityEngine;

namespace Naval.EditorTools
{
    /// <summary>
    /// Naval/Stress Test: a fixed, repeatable load to compare performance before and after a change.
    /// Enters Play mode, sets sail in god mode, samples a calm sea, then spawns a large enemy fleet around
    /// the player and samples the battle. Writes a report to Logs/stress-*.txt and leaves Play mode itself.
    /// Safety: hard 120 s limit, no MCP calls, its own log file, automatic exit.
    /// </summary>
    public static class StressTest
    {
        const float HardLimit = 120f;
        const float SampleSeconds = 10f;
        public static int FleetSize = 24;

        enum Step { Idle, WaitPlay, Sail, WarmCalm, SampleCalm, Spawn, WarmBattle, SampleBattle, Done }
        static Step step;
        static double stepStart, runStart;
        static readonly List<float> frames = new List<float>();
        static long batches, draws, setPass, tris, gcBytes, mainNs, casters; static int n;
        static readonly StringBuilder report = new StringBuilder();
        static ProfilerRecorder gcRec, mainRec;
        // Where the main thread goes: cheap recorders on Unity's own markers (no profiler capture needed).
        static readonly (ProfilerCategory cat, string name)[] Markers =
        {
            (ProfilerCategory.Scripts, "BehaviourUpdate"), (ProfilerCategory.Scripts, "LateBehaviourUpdate"),
            (ProfilerCategory.Scripts, "FixedBehaviourUpdate"), (ProfilerCategory.Physics, "Physics.Simulate"),
            (ProfilerCategory.Scripts, "CoroutinesDelayedCalls"), (ProfilerCategory.Particles, "ParticleSystem.Update"),
            (ProfilerCategory.Gui, "GUI.Repaint"), (ProfilerCategory.Scripts, "UGUI.Rendering.UpdateBatches"),
            (ProfilerCategory.Render, "RenderPipelineManager.DoRenderLoop_Internal()"), (ProfilerCategory.Render, "Gfx.WaitForPresentOnGfxThread"),
        };
        static ProfilerRecorder[] markerRecs = new ProfilerRecorder[0];
        static double[] markerNs = new double[0];
        public static string LastReport;

        [MenuItem("Naval/Stress Test")]
        public static void Run()
        {
            if (step != Step.Idle) return;
            report.Clear();
            report.AppendLine($"Stress test {System.DateTime.Now:yyyy-MM-dd HH:mm:ss}  fleet={FleetSize}  gpu={SystemInfo.graphicsDeviceName}");
            Go(Step.WaitPlay);
            runStart = EditorApplication.timeSinceStartup;
            EditorApplication.update += Tick;
            Random.InitState(1234);   // the same sea and weather each run, as far as Unity's Random decides them
            if (!EditorApplication.isPlaying) EditorApplication.isPlaying = true;
        }

        static void Go(Step s) { step = s; stepStart = EditorApplication.timeSinceStartup; }
        static float InStep => (float)(EditorApplication.timeSinceStartup - stepStart);

        static void Tick()
        {
            if (EditorApplication.timeSinceStartup - runStart > HardLimit) { report.AppendLine("ABORTED: hard time limit"); Finish(); return; }
            if (step != Step.WaitPlay && !EditorApplication.isPlaying) { report.AppendLine("ABORTED: Play mode ended"); Finish(); return; }
            switch (step)
            {
                case Step.WaitPlay:
                    if (EditorApplication.isPlaying && InStep > 3f && RunDirector.Instance != null && Captain.Local != null) Go(Step.Sail);
                    break;
                case Step.Sail:
                    DebugPanel.God = true;
                    RunHUD.PassTitle();
                    var run = RunDirector.Instance;
                    run.maxEnemiesAlive = 0;   // no natural waves: the load is ours alone
                    if (run.Phase == RunPhase.Haven) run.SetSail();
                    Go(Step.WarmCalm);
                    break;
                case Step.WarmCalm:
                    if (InStep > 4f) { Begin(); Go(Step.SampleCalm); }
                    break;
                case Step.SampleCalm:
                    Sample();
                    if (InStep > SampleSeconds) { End("CALM (player ship, sea, weather)"); Go(Step.Spawn); }
                    break;
                case Step.Spawn:
                    SpawnFleet();
                    Go(Step.WarmBattle);
                    break;
                case Step.WarmBattle:
                    if (InStep > 5f) { Begin(); Go(Step.SampleBattle); }
                    break;
                case Step.SampleBattle:
                    Sample();
                    if (InStep > SampleSeconds) { End($"BATTLE ({FleetSize} enemy ships closing and firing)"); Finish(); }
                    break;
            }
        }

        static void SpawnFleet()
        {
            var me = Captain.Local;
            var state = Random.state;
            Random.InitState(1234);
            Vector3 c = me ? me.transform.position : Vector3.zero;
            for (int i = 0; i < FleetSize; i++)
            {
                float a = i * Mathf.PI * 2f / FleetSize;
                float r = 140f + (i % 3) * 60f;
                var pos = c + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * r;
                var navy = Navies.Warlike[i % Navies.Warlike.Length];
                var size = (ShipSize)(i % 3);
                var go = NetWorld.Enemy(new Vector3(pos.x, 0f, pos.z), Quaternion.LookRotation(c - pos), navy, size);
                var ai = go.GetComponent<EnemyShipAI>();
                if (ai) { ai.guardPoint = c; ai.guardRadius = 400f; ai.hasGuardPoint = true; ai.engageRange = 600f; }
            }
            Random.state = state;
        }

        static void Begin()
        {
            frames.Clear(); batches = draws = setPass = tris = gcBytes = mainNs = casters = 0; n = 0;
            gcRec.Dispose(); mainRec.Dispose();
            gcRec = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame");
            mainRec = ProfilerRecorder.StartNew(ProfilerCategory.Internal, "Main Thread", 15);
            foreach (var r in markerRecs) r.Dispose();
            markerRecs = new ProfilerRecorder[Markers.Length];
            markerNs = new double[Markers.Length];
            for (int i = 0; i < Markers.Length; i++) markerRecs[i] = ProfilerRecorder.StartNew(Markers[i].cat, Markers[i].name);
        }

        static int lastFrame = -1;
        static void Sample()
        {
            if (Time.frameCount == lastFrame) return;
            lastFrame = Time.frameCount;
            frames.Add(Time.unscaledDeltaTime * 1000f);
            batches += UnityStats.srpBatcherDrawCalls; draws += UnityStats.drawCalls; casters += UnityStats.shadowCasters; setPass += UnityStats.setPassCalls; tris += UnityStats.triangles;
            if (gcRec.Valid) gcBytes += gcRec.LastValue;
            if (mainRec.Valid) mainNs += mainRec.LastValue;
            for (int i = 0; i < markerRecs.Length; i++) if (markerRecs[i].Valid) markerNs[i] += markerRecs[i].LastValue;
            n++;
        }

        static void End(string label)
        {
            if (n == 0) { report.AppendLine(label + ": no frames sampled"); return; }
            frames.Sort();
            float avg = 0f; foreach (var f in frames) avg += f; avg /= frames.Count;
            float p95 = frames[Mathf.Min(frames.Count - 1, (int)(frames.Count * 0.95f))];
            float p50 = frames[frames.Count / 2];
            int ships = 0; foreach (var h in Health.All) if (h && !h.IsDead) ships++;
            var all = Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None);
            int renderers = all.Length;
            // Census: which renderers there are most of (enabled ones; names with digits trimmed).
            var census = new Dictionary<string, int>();
            foreach (var r in all)
            {
                if (!r.enabled || !r.gameObject.activeInHierarchy) continue;
                string k = r.GetType().Name + ":" + System.Text.RegularExpressions.Regex.Replace(r.name, @"[\d\(\)\s]+$", "");
                census.TryGetValue(k, out int c); census[k] = c + 1;
            }
            var top = new List<KeyValuePair<string, int>>(census);
            top.Sort((a, b) => b.Value.CompareTo(a.Value));
            report.AppendLine($"{label}");
            report.AppendLine($"  frames={frames.Count}  avg={avg:F2} ms ({1000f / avg:F0} fps)  p50={p50:F2}  p95={p95:F2}  max={frames[frames.Count - 1]:F2}");
            report.AppendLine($"  main thread={mainNs / (double)n / 1e6:F2} ms  GC/frame={gcBytes / (double)n / 1024:F1} KB");
            var sbm = new StringBuilder("  breakdown ms:");
            for (int i = 0; i < Markers.Length; i++) if (markerRecs.Length > i && markerRecs[i].Valid) if (markerNs[i] >= 0) sbm.Append($" {Markers[i].name}={markerNs[i] / n / 1e6:F2}");
            report.AppendLine(sbm.ToString());
            var sbc = new StringBuilder("  top renderers:");
            for (int i = 0; i < Mathf.Min(14, top.Count); i++) sbc.Append($" {top[i].Key}={top[i].Value}");
            report.AppendLine(sbc.ToString());
            report.AppendLine($"  drawCalls={draws / n}  srpBatched={batches / n}  setPass={setPass / n}  shadowCasters={casters / n}  tris={tris / n / 1000}k  renderers={renderers}  live hulls={ships}");
        }

        static void Finish()
        {
            EditorApplication.update -= Tick;
            gcRec.Dispose(); mainRec.Dispose();
            foreach (var r in markerRecs) r.Dispose();
            step = Step.Idle;
            LastReport = report.ToString();
            Directory.CreateDirectory("Logs");
            File.WriteAllText($"Logs/stress-{System.DateTime.Now:yyyyMMdd-HHmmss}.txt", LastReport);
            Debug.Log("[StressTest]\n" + LastReport);
            if (EditorApplication.isPlaying) EditorApplication.isPlaying = false;
        }
    }
}
