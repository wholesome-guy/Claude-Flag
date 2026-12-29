using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Naval
{
    /// <summary>
    /// Balance pass section 10: the debug overlay (F6 in the editor and dev builds: CV, G, phase, Shape, the
    /// scales, tokens per captain, threat against the budgets, and a coloured ring round each enemy:
    /// red = attacking, amber = standby, grey = patrol), the forced-G dev keys (F7 / F8 step G down and up,
    /// F9 back to the crew's own), and the run log: a CSV the host writes every 30 s and at each target
    /// cleared, to tune the curve from real runs.
    /// </summary>
    public class BalanceOverlay : MonoBehaviour
    {
        // No script here uses GUILayout: skip IMGUI's extra Layout pass every frame.
        void Awake()
        {
            useGUILayout = true;
            Health.AnyDamaged += OnAnyDamaged;
        }

        static BalanceOverlay instance;
        bool show;
        static readonly float[] GSteps = { 1.0f, 1.4f, 1.8f, 2.2f, 2.6f, 3.0f, 3.6f, 4.0f, 4.5f };

        // run log
        StreamWriter log;
        float nextLog;
        int lastCleared = -1;
        string targetName = "";
        int targetKills;
        float targetStart;

        static int TotalKills()
        {
            int n = 0;
            foreach (var c in Captain.All) if (c != null) n += c.Kills;
            return n;
        }

        /// <summary>Ships sunk this run, in all and by each captain.</summary>
        static string KillsNote()
        {
            var sb = new StringBuilder($"sunk total {TotalKills()}");
            foreach (var c in Captain.All)
                if (c != null) sb.Append($" {c.displayName.Replace(' ', '_')}={c.Kills}");
            return sb.ToString();
        }
        RunDirector logRun;
        public static string LogPath { get; private set; }
        // Damage per (captain, what dealt it) and per (captain, who/what hurt them), this run.
        readonly Dictionary<(string cap, string tag), float> dealt = new();
        readonly Dictionary<(string cap, string from), float> taken = new();
        readonly Dictionary<Health, string> captainOf = new(), labelOf = new();

        /// <summary>An event row for the run log (card picks, summons...): the host only, while a run is logged.</summary>
        public static void Note(string evt, string note)
        {
            if (instance == null || instance.log == null || !Net.IsAuthority) return;
            instance.Write(evt, note);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (instance) return;
            var go = new GameObject("Balance Overlay");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<BalanceOverlay>();
        }

        static bool DevBuild => Application.isEditor || Debug.isDebugBuild;

        void Update()
        {
            var kb = Keyboard.current;
            if (DevBuild && kb != null)
            {
                if (kb.f6Key.wasPressedThisFrame) show = !show;
                var run = RunDirector.Instance;
                if (run != null && Net.IsAuthority)
                {
                    if (kb.f7Key.wasPressedThisFrame) StepG(-1);
                    if (kb.f8Key.wasPressedThisFrame) StepG(1);
                    if (kb.f9Key.wasPressedThisFrame) { run.PlaygroundSetG(-1f); RunLog.Post("Balance: G follows the crew again", UIKit.Muted); }
                }
            }
            UpdateLog();
        }

        /// <summary>balance.setG: step the forced G through the phases.</summary>
        static void StepG(int dir)
        {
            var run = RunDirector.Instance;
            var cv = CrewValue.Instance;
            if (run == null || cv == null) return;
            float g = CrewValue.ForcedG >= 0f ? CrewValue.ForcedG : cv.G;
            int i = 0;
            float best = float.MaxValue;
            for (int k = 0; k < GSteps.Length; k++) if (Mathf.Abs(GSteps[k] - g) < best) { best = Mathf.Abs(GSteps[k] - g); i = k; }
            if (CrewValue.ForcedG >= 0f || dir > 0) i = Mathf.Clamp(i + dir, 0, GSteps.Length - 1);
            SetG(GSteps[i]);
        }

        /// <summary>Dev command: force G (playtest a phase). Negative goes back to the crew's own G.</summary>
        public static void SetG(float g)
        {
            var run = RunDirector.Instance;
            if (run == null) return;
            run.PlaygroundSetG(g);
            var cv = CrewValue.Instance;
            if (cv) RunLog.Post($"Balance: G = {g:0.0} ({cv.PhaseName}, Shape {cv.Shape:0.00})", UIKit.Muted);
        }

        // ---------- overlay ----------

        void OnGUI()
        {
            // Draw order between scripts (a lower depth draws on top and sees clicks first). Unity only sorts by it
            // when the script takes the Layout pass, so every HUD script takes it and returns at once: no GUILayout here.
            GUI.depth = -90;   // developer overlay
            if (Event.current.type == EventType.Layout) return;
            if (!show || !DevBuild) return;
            var cv = CrewValue.Instance;
            var run = RunDirector.Instance;
            var ad = AttackDirector.Instance;
            if (cv == null || run == null) return;
            if (!Net.IsAuthority) { Panel(new[] { "BALANCE (host only: crew value is worked out on the host)" }); return; }

            var lines = new List<string>
            {
                $"BALANCE   CV {cv.CV:0.00}   G {cv.G:0.00}{(CrewValue.ForcedG >= 0f ? " (forced)" : "")}   {cv.PhaseName}   Shape {cv.Shape:0.00}",
                $"crewDn {cv.CrewDn:0.00}   crewHn {cv.CrewHn:0.00}   crewPn {cv.CrewPn:0.00}   trinkets {cv.CrewTrinkets:0.0}   N {cv.N}",
                $"HULL x{cv.HullScale:0.00}   DMG x{cv.DmgScale:0.00}   tokens/solo {cv.SoloTokens}",
                $"target threat {run.TargetThreat:0.#} / {run.TargetBudget:0.#}   ambient {run.AmbientThreat:0.#} / {run.AmbientBudget:0.#}   ships {RunDirector.AliveEnemies()}/{BalanceConfig.I.maxEnemiesAlive}",
                $"unlocked: {(cv.MediumUnlocked ? "M " : "")}{(cv.LargeUnlocked ? "L " : "")}{(cv.FlagshipUnlocked ? "F " : "")}{(cv.RamsUnlocked ? "rams " : "")}{(cv.TricksUnlocked ? "tricks " : "")}{(cv.EscortTortugaGhostUnlocked ? "esc/tort/ghost " : "")}{(cv.MonstersUnlocked ? "monsters" : "")}",
            };
            foreach (var c in Captain.All)
            {
                if (c == null) continue;
                var s = cv.Of(c);
                var bud = ad ? ad.Of(c) : null;
                string tok = bud != null ? $"{bud.used:0.#}/{bud.tokens}{(bud.bossHalved ? " (boss)" : "")}" : "-";
                lines.Add(s == null ? $"  {c.displayName}: -" :
                    $"  {c.displayName}: Pn {s.pn:0.00}  Dn {s.dn:0.00} (load {s.loadoutDps:0.0} meas {s.measuredDps:0.0})  Hn {s.hn:0.00}  tokens {tok}{(c.IsSunk ? "  SUNK" : "")}");
            }
            if (ad) lines.Add($"  ally pool {ad.AllyUsed:0.#}/{ad.AllyTokens}   attacking {ad.ActiveCount}");
            lines.Add("F6 overlay  F7/F8 G down/up  F9 crew G");
            Panel(lines.ToArray());

            // Rings round the enemies.
            var cam = Camera.main;
            if (cam == null) return;
            foreach (var ai in EnemyShipAI.All)
            {
                if (ai == null || ai.Hull == null || ai.Hull.IsDead) continue;
                Vector3 sp = cam.WorldToScreenPoint(ai.transform.position + Vector3.up * 4f);
                if (sp.z <= 0f) continue;
                float size = Mathf.Clamp(2400f / Mathf.Max(20f, sp.z), 14f, 70f);
                Color col = ai.Exempt ? new Color(0.6f, 0.6f, 1f) :
                    ai.Mode == EnemyShipAI.AttackMode.Active ? new Color(1f, 0.25f, 0.2f) :
                    ai.Mode == EnemyShipAI.AttackMode.Standby ? new Color(1f, 0.68f, 0.12f) : new Color(0.6f, 0.6f, 0.6f);
                var r = new Rect(sp.x - size * 0.5f, Screen.height - sp.y - size * 0.5f, size, size);
                Outline(r, col, 2f);
                UIKit.Text(new Rect(r.x, r.yMax, 60, 14), $"{ai.ThreatCost:0.#}", 10, col, true);
            }
        }

        static void Panel(string[] lines)
        {
            float h = 8 + lines.Length * 16, w = 640;
            var r = new Rect(12, Screen.height * 0.5f - h * 0.5f, w, h);
            UIKit.Box(r, new Color(0f, 0f, 0f, 0.72f), 4f);
            for (int i = 0; i < lines.Length; i++)
                UIKit.Text(new Rect(r.x + 8, r.y + 4 + i * 16, w - 16, 16), lines[i], 11, i == 0 ? UIKit.Gold : UIKit.Cream, i == 0);
        }

        static void Outline(Rect r, Color c, float t)
        {
            UIKit.Box(new Rect(r.x, r.y, r.width, t), c);
            UIKit.Box(new Rect(r.x, r.yMax - t, r.width, t), c);
            UIKit.Box(new Rect(r.x, r.y, t, r.height), c);
            UIKit.Box(new Rect(r.xMax - t, r.y, t, r.height), c);
        }

        // ---------- run log ----------

        void UpdateLog()
        {
            var run = RunDirector.Instance;
            var cv = CrewValue.Instance;
            bool running = run != null && cv != null && Net.IsAuthority && !Tutorial.Active
                && run.Phase is RunPhase.Outbound or RunPhase.Raid;
            bool ended = run != null && run == logRun && run.Phase is RunPhase.Won or RunPhase.Lost;
            if (log != null && (run != logRun || ended))
            {
                Write(ended ? (run.Phase == RunPhase.Won ? "escaped" : "lost") : "end", KillsNote());
                Write("damage", DamageNote());
                CloseLog();
            }
            if (!running) return;
            if (log == null && logRun != run) OpenLog(run);
            if (run.MissionsCompleted != lastCleared)
            {
                if (lastCleared >= 0)
                {
                    // Which target it was (named the frame before, in case the next one is already chosen) and the ships sunk on it.
                    int kills = TotalKills();
                    Write("target", $"{targetName} in {run.Elapsed - targetStart:0}s / sunk on it {kills - targetKills} / {KillsNote()}");
                    Write("damage", DamageNote());
                    targetKills = kills; targetStart = run.Elapsed;
                }
                lastCleared = run.MissionsCompleted;
            }
            targetName = run.EncounterName;
            if (Time.time >= nextLog) { nextLog = Time.time + 30f; Write("tick"); }
        }

        void OpenLog(RunDirector run)
        {
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "BalanceLogs");
                Directory.CreateDirectory(dir);
                LogPath = Path.Combine(dir, $"run_{System.DateTime.Now:yyyyMMdd_HHmmss}.csv");
                // Shared, so the file can be opened mid-run.
                log = new StreamWriter(new FileStream(LogPath, FileMode.Create, FileAccess.Write, FileShare.ReadWrite), Encoding.UTF8);
                log.WriteLine("time,event,N,CV,G,Shape,phase,crewDn,crewHn,hullScale,dmgScale,targetsCleared,targetThreat,targetBudget,ambientThreat,ambientBudget,aliveShips,activeAttackers,captains(name:Pn:Dn:Hn:tokens:used:damageTaken:deaths),note");
                logRun = run;
                lastCleared = run.MissionsCompleted;
                targetName = run.EncounterName; targetKills = TotalKills(); targetStart = run.Elapsed;
                dealt.Clear(); taken.Clear(); captainOf.Clear(); labelOf.Clear();
                nextLog = Time.time + 30f;
                Debug.Log("[Balance] run log: " + LogPath);
                Write("start");
                foreach (var c in Captain.All)
                    if (c != null) Write("trinkets", $"{c.displayName}:{string.Join("|", NetSession.EquippedOf(c))}");
            }
            catch (System.Exception e) { Debug.LogWarning("[Balance] can't write the run log: " + e.Message); log = null; logRun = run; }
        }

        void Write(string evt, string note = null)
        {
            if (log == null) return;
            var run = logRun;
            var cv = CrewValue.Instance;
            var ad = AttackDirector.Instance;
            if (run == null || cv == null) return;
            var caps = new StringBuilder();
            foreach (var c in Captain.All)
            {
                if (c == null) continue;
                var s = cv.Of(c);
                var bud = ad ? ad.Of(c) : null;
                if (caps.Length > 0) caps.Append(' ');
                string name = c.displayName.Replace(',', ' ').Replace(':', ' ').Replace(' ', '_');
                caps.Append(s == null ? $"{name}:-" :
                    $"{name}:{s.pn:0.00}:{s.dn:0.00}:{s.hn:0.00}:{(bud != null ? bud.tokens : 0)}:{(bud != null ? bud.used : 0f):0.#}:{s.damageTaken:0}:{s.deaths}");
            }
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            log.WriteLine(string.Format(inv, "{0:0},{1},{2},{3:0.000},{4:0.000},{5:0.000},{6},{7:0.000},{8:0.000},{9:0.000},{10:0.000},{11},{12:0.#},{13:0.#},{14:0.#},{15:0.#},{16},{17},{18},{19}",
                run.Elapsed, evt, cv.N, cv.CV, cv.G, cv.Shape, cv.PhaseName, cv.CrewDn, cv.CrewHn, cv.HullScale, cv.DmgScale,
                run.MissionsCompleted, run.TargetThreat, run.TargetBudget, run.AmbientThreat, run.AmbientBudget,
                RunDirector.AliveEnemies(), ad ? ad.ActiveCount : 0, caps, note == null ? "" : note.Replace(',', ';').Replace('\n', ' ')));
            log.Flush();
        }

        void CloseLog()
        {
            try { log?.Dispose(); } catch { }
            log = null;
        }

        void OnDestroy() { Health.AnyDamaged -= OnAnyDamaged; CloseLog(); }
        void OnApplicationQuit() { Write("quit"); Write("damage", DamageNote()); CloseLog(); }

        // ---------- damage by source ----------

        void OnAnyDamaged(Health victim, float amount, Vector3 point, Health source)
        {
            if (log == null || victim == null || amount <= 0f || !Net.IsAuthority) return;
            string tag = Health.Tag;
            string from = source ? CaptainOf(source) : null;
            if (from != null && victim.team != 0) Add(dealt, (from, tag ?? "other"), amount);
            string vic = CaptainOf(victim);
            if (vic == null) return;
            string by = source == null ? (tag ?? "hazard")
                : (CaptainOf(source) ?? LabelOf(source)) + (tag != null ? "/" + tag : "");
            Add(taken, (vic, by), amount);
        }

        static void Add<K>(Dictionary<K, float> d, K key, float v) { d.TryGetValue(key, out float cur); d[key] = cur + v; }

        string CaptainOf(Health h)
        {
            if (captainOf.TryGetValue(h, out var n)) return n;
            var c = h.GetComponent<Captain>();
            n = c ? c.displayName.Replace(':', ' ').Replace('|', ' ') : null;
            captainOf[h] = n;
            return n;
        }

        string LabelOf(Health h)
        {
            if (labelOf.TryGetValue(h, out var n)) return n;
            n = h.gameObject.name;
            int cut = n.IndexOf('(');
            if (cut > 0) n = n.Substring(0, cut);
            n = n.Trim().Replace(':', ' ').Replace('|', ' ').Replace('=', ' ');
            labelOf[h] = n;
            return n;
        }

        /// <summary>"dealt cap:tag=amount|... / taken cap:from=amount|...", running totals, biggest first.</summary>
        string DamageNote()
        {
            var sb = new StringBuilder("dealt ");
            AppendSorted(sb, dealt);
            sb.Append(" / taken ");
            AppendSorted(sb, taken);
            return sb.ToString();
        }

        static void AppendSorted(StringBuilder sb, Dictionary<(string, string), float> d)
        {
            var rows = new List<KeyValuePair<(string, string), float>>(d);
            rows.Sort((a, b) => b.Value.CompareTo(a.Value));
            for (int i = 0; i < rows.Count; i++)
            {
                if (i > 0) sb.Append('|');
                sb.Append(rows[i].Key.Item1).Append(':').Append(rows[i].Key.Item2).Append('=').Append(rows[i].Value.ToString("0", System.Globalization.CultureInfo.InvariantCulture));
            }
        }
    }
}
