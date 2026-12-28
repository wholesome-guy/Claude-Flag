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
        /// <summary>Spawn the fleet nearly sunk (damage stages 3 and 4: smoke, fires, wreckage), the dearest look a ship has.</summary>
        static bool battered;

        enum Step { Idle, WaitPlay, Sail, WarmCalm, SampleCalm, Spawn, WarmBattle, SampleBattle, Ablate, Done }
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
        public static void Run() { battered = false; Run(new string[0]); }

        /// <summary>The same battle with every enemy at damage stage 3 or 4.</summary>
        [MenuItem("Naval/Stress Test (battered fleet)")]
        public static void RunBattered() { battered = true; Run(new string[0]); }

        /// <summary>The stress test, then the A/B timing of the usual per-ship and HUD scripts.</summary>
        [MenuItem("Naval/Stress Test (with A-B timing)")]
        public static void RunWithAblation() => Run(new[]
        {
            "CaptainRig", "ShipWake", "SurfaceParticles", "Telegraph", "ShipCamera", "SeaAtmosphere",
            "RunHUD", "NavalHUD", "DamageNumbers", "ShipController", "ShipWeapons", "EnemyShipAI", "LootCrate",
        });

        public static void Run(string[] ablations)
        {
            Ablations = ablations;
            if (step != Step.Idle) return;
            report.Clear();
            report.AppendLine($"Stress test {System.DateTime.Now:yyyy-MM-dd HH:mm:ss}  fleet={FleetSize}{(battered ? " battered" : "")}  models={ModelQuality.Saved}  gpu={SystemInfo.graphicsDeviceName}");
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
                    run.waveInterval = 1e9f;   // no natural packs: the load is ours alone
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
                    var spawn = System.Diagnostics.Stopwatch.StartNew();
                    SpawnFleet();
                    report.AppendLine($"SPAWN: {spawn.Elapsed.TotalMilliseconds / FleetSize:F1} ms a ship to build and place");
                    Go(Step.WarmBattle);
                    break;
                case Step.WarmBattle:
                    if (InStep > 5f) { Begin(); Go(Step.SampleBattle); }
                    break;
                case Step.SampleBattle:
                    Sample();
                    if (InStep > SampleSeconds)
                    {
                        End($"BATTLE ({FleetSize} enemy ships closing and firing)");
                        if (Ablations.Length == 0) Finish();
                        else { report.AppendLine("ABLATION (1.5 s with each type on, then 1.5 s with it switched off; ms saved when off)"); abl = 0; Go(Step.Ablate); }
                    }
                    break;
                case Step.Ablate:
                    TickAblation();
                    break;
            }
        }

        /// <summary>
        /// Opt-in A/B timing (set before running, e.g. from code): Unity gives per-script costs only to a full
        /// profiler capture, which is heavy, so instead each listed type is switched off for a moment and the
        /// frame time compared. Switching a type off changes the game, so this comes after the real samples.
        /// </summary>
        public static string[] Ablations = new string[0];
        static int abl;
        static readonly List<Behaviour> ablated = new List<Behaviour>();
        static double ablOn, ablOff, ablLateOn, ablLateOff, ablUpdOn, ablUpdOff, ablGuiOn, ablGuiOff; static int ablNOn, ablNOff;

        static void TickAblation()
        {
            if (abl >= Ablations.Length) { Finish(); return; }
            float t = InStep;
            if (Time.frameCount == lastFrame) return;
            lastFrame = Time.frameCount;
            double ms = Time.unscaledDeltaTime * 1000.0;
            double late = markerRecs.Length > 1 && markerRecs[1].Valid ? markerRecs[1].LastValue / 1e6 : 0;
            double upd = markerRecs.Length > 0 && markerRecs[0].Valid ? markerRecs[0].LastValue / 1e6 : 0;
            double gui = markerRecs.Length > 6 && markerRecs[6].Valid ? markerRecs[6].LastValue / 1e6 : 0;
            if (t < 0.3f) { ablOn = ablOff = ablLateOn = ablLateOff = ablUpdOn = ablUpdOff = ablGuiOn = ablGuiOff = 0; ablNOn = ablNOff = 0; return; }
            if (t < 1.8f) { ablOn += ms; ablLateOn += late; ablUpdOn += upd; ablGuiOn += gui; ablNOn++; return; }
            if (ablated.Count == 0 && t < 2.0f)
            {
                var type = System.Type.GetType("Naval." + Ablations[abl] + ", Assembly-CSharp");
                if (type != null)
                    foreach (var o in Object.FindObjectsByType(type, FindObjectsInactive.Exclude))
                        if (o is Behaviour b && b.enabled) { b.enabled = false; ablated.Add(b); }
                if (ablated.Count == 0) ablated.Add(null);   // nothing to switch off: still sample, to show the noise
                return;
            }
            if (t < 2.3f) return;
            if (t < 3.8f) { ablOff += ms; ablLateOff += late; ablUpdOff += upd; ablGuiOff += gui; ablNOff++; return; }
            int count = 0;
            foreach (var b in ablated) if (b) { b.enabled = true; count++; }
            ablated.Clear();
            if (ablNOn > 0 && ablNOff > 0)
                report.AppendLine($"  {Ablations[abl],-18} x{count,-3} frame {ablOn / ablNOn:F2}->{ablOff / ablNOff:F2} (saves {ablOn / ablNOn - ablOff / ablNOff:F2})  update saves {ablUpdOn / ablNOn - ablUpdOff / ablNOff:F2}  late saves {ablLateOn / ablNOn - ablLateOff / ablNOff:F2}  gui saves {ablGuiOn / ablNOn - ablGuiOff / ablNOff:F2}");
            abl++;
            Go(Step.Ablate);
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
                if (battered && go.TryGetComponent(out Health h)) h.NetSet(h.maxHealth * (i % 2 == 0 ? 0.2f : 0.08f), h.maxHealth, null, false);
            }
            Random.state = state;
        }

        /// <summary>
        /// Stops the recorders and forgets them. They are structs over a native handle and outlive Play mode here (no
        /// domain reload), so one disposed a second time, on the next run, crashes the editor.
        /// </summary>
        static void FreeRecorders()
        {
            gcRec.Dispose(); mainRec.Dispose();
            foreach (var r in markerRecs) r.Dispose();
            gcRec = mainRec = default;
            markerRecs = new ProfilerRecorder[0];
        }

        static void Begin()
        {
            frames.Clear(); batches = draws = setPass = tris = gcBytes = mainNs = casters = 0; n = 0;
            FreeRecorders();
            gcRec = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame");
            mainRec = ProfilerRecorder.StartNew(ProfilerCategory.Internal, "Main Thread", 15);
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
            FreeRecorders();
            foreach (var b in ablated) if (b) b.enabled = true;
            ablated.Clear();
            step = Step.Idle;
            LastReport = report.ToString();
            Directory.CreateDirectory("Logs");
            File.WriteAllText($"Logs/stress-{System.DateTime.Now:yyyyMMdd-HHmmss}.txt", LastReport);
            Debug.Log("[StressTest]\n" + LastReport);
            if (EditorApplication.isPlaying) EditorApplication.isPlaying = false;
        }
    }
}
