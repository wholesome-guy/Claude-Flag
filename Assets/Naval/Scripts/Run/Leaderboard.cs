using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Unity.Services.Authentication;
using Unity.Services.Leaderboards;
using UnityEngine;

namespace Naval
{
    /// <summary>
    /// The online kills leaderboard (Unity Leaderboards, the same Unity project and anonymous sign-in as co-op).
    /// Ranked by kills alone; each entry also stores the run's length and the captain's name as metadata.
    /// Every captain submits their own kills when a run ends (not the tutorial or the playground). The service
    /// keeps each player's best run, so the board is one row per player. A run that lands in the top 100 gets a
    /// notice on the results screen. The board itself is drawn by the haven's LEADERBOARD tab, and the record by
    /// the title screen.
    /// </summary>
    public class Leaderboard : MonoBehaviour
    {
        /// <summary>The leaderboard's id in the Unity Cloud dashboard.</summary>
        public const string Id = "kills";
        public const int Size = 100;

        public struct Row { public int rank; public string name; public int kills; public float seconds; public bool mine; }

        public static readonly List<Row> Top = new();
        /// <summary>This player's own entry (rank 0 = none yet), even outside the top 100.</summary>
        public static Row Mine;
        public static bool HasMine, Loading, Loaded;
        /// <summary>Why the board is empty, if it failed ("" when fine).</summary>
        public static string Problem = "";
        static float fetchedAt = -999f;

        // The "made the leaderboard" notice.
        static int noticeRank, noticeKills;
        static float noticeAt = -999f;
        const float NoticeTime = 7f;

        static Leaderboard instance;
        RunPhase lastPhase;
        bool seen;

        [Serializable] class Meta { public string name; public string time; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (instance) return;
            var go = new GameObject("Leaderboard");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<Leaderboard>();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Top.Clear(); HasMine = Loading = Loaded = false; Problem = ""; fetchedAt = -999f; noticeAt = -999f;
        }

        void Awake() => useGUILayout = false;

        /// <summary>"1:19:04" or "12:05".</summary>
        public static string Clock(float seconds)
        {
            int s = Mathf.Max(0, Mathf.RoundToInt(seconds));
            return s >= 3600 ? $"{s / 3600}:{s / 60 % 60:00}:{s % 60:00}" : $"{s / 60}:{s % 60:00}";
        }

        /// <summary>Fetch the board if it is older than <paramref name="maxAge"/> seconds (call it while it's on screen).</summary>
        public static void Refresh(float maxAge = 60f)
        {
            if (Loading || Time.unscaledTime - fetchedAt < maxAge) return;
            _ = Fetch();
        }

        void Update()
        {
            var run = RunDirector.Instance;
            if (run == null) return;
            bool ended = run.Phase is RunPhase.Won or RunPhase.Lost;
            bool wasEnded = lastPhase is RunPhase.Won or RunPhase.Lost;
            if (seen && ended && !wasEnded) OnRunEnded(run);
            lastPhase = run.Phase;
            seen = true;
        }

        static void OnRunEnded(RunDirector run)
        {
            var me = Captain.Local;
            if (me == null || Tutorial.Active || DebugPanel.Playground || me.Kills <= 0) return;
            string name = string.IsNullOrWhiteSpace(me.displayName) ? "Captain" : me.displayName.Trim();
            _ = Submit(me.Kills, run.Elapsed, name);
        }

        static async Task Submit(int kills, float seconds, string name)
        {
            try
            {
                await NetSession.SignIn();
                var meta = new Dictionary<string, string> { { "name", name }, { "time", Mathf.RoundToInt(seconds).ToString() } };
                var entry = await LeaderboardsService.Instance.AddPlayerScoreAsync(Id, kills, new AddPlayerScoreOptions { Metadata = meta });
                // The service keeps the player's best: the entry is this run only if its score is this run's kills.
                if (entry != null && Mathf.RoundToInt((float)entry.Score) == kills && entry.Rank < Size)
                {
                    noticeRank = entry.Rank + 1;
                    noticeKills = kills;
                    noticeAt = Time.unscaledTime;
                    Sfx.Play(Sfx.Kind.Fanfare, Camera.main ? Camera.main.transform.position : Vector3.zero, 0.8f);
                }
                fetchedAt = -999f;
                await Fetch();
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Leaderboard] couldn't submit the run: " + e.Message);
            }
        }

        static async Task Fetch()
        {
            Loading = true;
            fetchedAt = Time.unscaledTime;
            try
            {
                await NetSession.SignIn();
                string me = AuthenticationService.Instance.PlayerId;
                var page = await LeaderboardsService.Instance.GetScoresAsync(Id, new GetScoresOptions { Limit = Size, IncludeMetadata = true });
                Top.Clear();
                HasMine = false;
                foreach (var e in page.Results)
                {
                    var row = ToRow(e, me);
                    Top.Add(row);
                    if (row.mine) { Mine = row; HasMine = true; }
                }
                if (!HasMine)
                {
                    // Outside the top 100, or no run yet (the service answers "not found").
                    try
                    {
                        var e = await LeaderboardsService.Instance.GetPlayerScoreAsync(Id, new GetPlayerScoreOptions { IncludeMetadata = true });
                        if (e != null) { Mine = ToRow(e, me); HasMine = true; }
                    }
                    catch (Exception) { }
                }
                Problem = "";
                Loaded = true;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Leaderboard] couldn't load the board: " + e.Message);
                Problem = Application.internetReachability == NetworkReachability.NotReachable
                    ? "No internet connection" : "The leaderboard can't be reached right now";
            }
            finally { Loading = false; }
        }

        static Row ToRow(Unity.Services.Leaderboards.Models.LeaderboardEntry e, string me)
        {
            var row = new Row { rank = e.Rank + 1, kills = Mathf.RoundToInt((float)e.Score), mine = e.PlayerId == me, name = "Captain" };
            if (!string.IsNullOrEmpty(e.Metadata))
            {
                try
                {
                    var m = JsonUtility.FromJson<Meta>(e.Metadata);
                    if (m != null)
                    {
                        if (!string.IsNullOrWhiteSpace(m.name)) row.name = m.name;
                        if (float.TryParse(m.time, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float t)) row.seconds = t;
                    }
                }
                catch (Exception) { }
            }
            return row;
        }

        // ---------- drawing ----------

        /// <summary>The board as a scrolling table (the haven's LEADERBOARD tab).</summary>
        public static void DrawTable(Rect r, ref Vector2 scroll)
        {
            Refresh();
            const float rowH = 30f;
            float colRank = 64f, colKills = 110f, colTime = 120f;

            // Your own best, pinned above the table.
            var mine = new Rect(r.x, r.y, r.width, 40f);
            UIKit.Plate(mine, UIKit.WithAlpha(UIKit.FaceWine, 0.7f), 8f);
            string mineText = HasMine
                ? $"YOUR BEST   #{Mine.rank}   ·   {Mine.kills} KILL{(Mine.kills == 1 ? "" : "S")}   ·   {Clock(Mine.seconds)}"
                : Loading && !Loaded ? "Loading..." : "No run on the board yet: sink ships, then end a run";
            UIKit.Text(mine, mineText, 14, HasMine ? UIKit.Gold : UIKit.Muted, true, TextAnchor.MiddleCenter);

            var head = new Rect(r.x, mine.yMax + UIKit.Gap, r.width, 22f);
            float nameW = head.width - colRank - colKills - colTime - 24f;
            UIKit.Text(new Rect(head.x + 12f, head.y, colRank, head.height), "RANK", 11, UIKit.Muted, true);
            UIKit.Text(new Rect(head.x + 12f + colRank, head.y, nameW, head.height), "CAPTAIN", 11, UIKit.Muted, true);
            UIKit.Text(new Rect(head.xMax - 12f - colTime - colKills, head.y, colKills, head.height), "KILLS", 11, UIKit.Muted, true, TextAnchor.MiddleRight);
            UIKit.Text(new Rect(head.xMax - 12f - colTime, head.y, colTime, head.height), "RUN LENGTH", 11, UIKit.Muted, true, TextAnchor.MiddleRight);

            var view = new Rect(r.x, head.yMax + 4f, r.width, r.yMax - head.yMax - 4f);
            if (Top.Count == 0)
            {
                string msg = Problem.Length > 0 ? Problem : Loading ? "Loading the leaderboard..." : "No runs yet. Be the first!";
                UIKit.Text(view, msg, 14, UIKit.Muted, false, TextAnchor.MiddleCenter);
                return;
            }

            float innerH = Top.Count * rowH;
            var inner = new Rect(0, 0, view.width - 16f, innerH);
            scroll = GUI.BeginScrollView(view, scroll, inner, false, innerH > view.height);
            for (int i = 0; i < Top.Count; i++)
            {
                var row = Top[i];
                var rr = new Rect(0, i * rowH, inner.width, rowH - 2f);
                if (rr.yMax < scroll.y || rr.y > scroll.y + view.height) continue;   // off screen
                if (row.mine) UIKit.Plate(rr, UIKit.WithAlpha(UIKit.FaceCrimson, 0.55f), 6f);
                else if (i % 2 == 0) UIKit.Box(rr, UIKit.WithAlpha(Color.black, 0.18f));
                // The podium in gold, the rest in cream; your own row stands out by its crimson plate.
                var col = row.rank <= 3 ? UIKit.Gold : UIKit.Cream;
                int size = row.rank <= 3 ? 15 : 13;
                float nw = rr.width - colRank - colKills - colTime - 24f;
                UIKit.Text(new Rect(rr.x + 12f, rr.y, colRank, rr.height), $"#{row.rank}", size, col, true);
                UIKit.Text(new Rect(rr.x + 12f + colRank, rr.y, nw, rr.height), UIKit.Fit(row.name, size, nw, row.mine), size, col, row.mine);
                UIKit.Text(new Rect(rr.xMax - 12f - colTime - colKills, rr.y, colKills, rr.height), row.kills.ToString(), size, col, true, TextAnchor.MiddleRight);
                UIKit.Text(new Rect(rr.xMax - 12f - colTime, rr.y, colTime, rr.height), Clock(row.seconds), size, UIKit.Muted, false, TextAnchor.MiddleRight);
            }
            GUI.EndScrollView();
        }

        /// <summary>The record line under the title menu: the top run's kills, captain and length.</summary>
        public static void DrawRecord(Rect r)
        {
            Refresh(120f);
            if (Top.Count == 0) return;
            var best = Top[0];
            UIKit.Text(new Rect(r.x, r.y, r.width, 16f), "HIGHEST KILLS", 11, UIKit.Muted, true, TextAnchor.MiddleCenter);
            UIKit.Text(new Rect(r.x, r.y + 18f, r.width, 30f), $"{best.kills}", 26, UIKit.Gold, true, TextAnchor.MiddleCenter);
            UIKit.Text(new Rect(r.x, r.y + 50f, r.width, 18f), UIKit.Fit($"{best.name}  ·  {Clock(best.seconds)}", 13, r.width), 13, UIKit.Cream, false, TextAnchor.MiddleCenter);
        }

        // The notice: over the results screen, top centre, for a few seconds.
        void OnGUI()
        {
            float age = Time.unscaledTime - noticeAt;
            if (age < 0f || age > NoticeTime) return;
            GUI.depth = -15;
            var size = UIKit.Begin();
            float a = Mathf.Clamp01(age / 0.25f) * Mathf.Clamp01((NoticeTime - age) / 0.6f);
            float pop = 1f + 0.12f * Mathf.Exp(-age * 6f);
            float w = 460f * pop, h = 96f * pop;
            var r = new Rect(size.x * 0.5f - w * 0.5f, 40f, w, h);
            var prev = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, a);
            UIKit.Panel(r, UIKit.Edge, 12f, UIKit.InkDeep);
            UIKit.Text(new Rect(r.x, r.y + 12f, r.width, 30f), "YOU MADE THE LEADERBOARD!", 22, UIKit.Green, true, TextAnchor.MiddleCenter);
            UIKit.Text(new Rect(r.x, r.y + 50f, r.width, 30f), $"#{noticeRank} of the top {Size}   ·   {noticeKills} kill{(noticeKills == 1 ? "" : "s")}", 17, UIKit.Gold, true, TextAnchor.MiddleCenter);
            GUI.color = prev;
        }
    }
}
