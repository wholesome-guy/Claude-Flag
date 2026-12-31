using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Unity.Services.Authentication;
using Unity.Services.Leaderboards;
using UnityEngine;

namespace Naval
{
    /// <summary>
    /// The online leaderboards (Unity Leaderboards, the same Unity project and anonymous sign-in as co-op): two
    /// boards, each set up in the Unity Cloud dashboard as highest first, best score kept (one row per player).
    /// <list type="bullet">
    /// <item><b>kills</b>: the most kills in one run.</item>
    /// <item><b>kills_per_min</b>: kills per minute of the run, for runs of at least <see cref="MinSeconds"/>, so
    /// one lucky early kill can't top it.</item>
    /// </list>
    /// Each entry also stores the captain's name, the run's length and its kills as metadata. Every captain submits
    /// their own run when it ends (not the tutorial or the playground). A run that lands in a top 100 gets a notice
    /// on the results screen. The boards are drawn by the haven's LEADERBOARD tab (a sub-tab each), and the kills
    /// record by the title screen.
    /// </summary>
    public class Leaderboard : MonoBehaviour
    {
        public const int Size = 100;
        /// <summary>Shortest run that counts for kills per minute (seconds).</summary>
        public const float MinSeconds = 180f;

        public struct Row { public int rank; public string name; public float score; public int kills; public float seconds; public bool mine; }

        /// <summary>One board on the service and what we last fetched from it.</summary>
        public class Board
        {
            /// <summary>The leaderboard's id in the Unity Cloud dashboard.</summary>
            public readonly string Id;
            public readonly string Tab, Column;
            public readonly bool PerMinute;
            public readonly List<Row> Top = new();
            /// <summary>This player's own entry, even outside the top 100 (valid when HasMine).</summary>
            public Row Mine;
            public bool HasMine, Loading, Loaded;
            /// <summary>Why the board is empty, if it failed ("" when fine).</summary>
            public string Problem = "";
            public float fetchedAt = -999f;
            public Vector2 scroll;
            public readonly UIKit.Scroller Glide = new();   // the same by finger, on a phone

            public Board(string id, string tab, string column, bool perMinute) { Id = id; Tab = tab; Column = column; PerMinute = perMinute; }

            /// <summary>The score as shown: "423" or "7.61".</summary>
            public string Show(float score) => PerMinute ? score.ToString("0.00") : Mathf.RoundToInt(score).ToString();

            public void Reset() { Top.Clear(); HasMine = Loading = Loaded = false; Problem = ""; fetchedAt = -999f; scroll = Vector2.zero; Glide.Reset(); }
        }

        public static readonly Board Kills = new("kills", "KILLS", "KILLS", false);
        public static readonly Board Rate = new("kills_per_min", "KILLS / MIN", "KILLS / MIN", true);
        static readonly Board[] Boards = { Kills, Rate };
        /// <summary>The sub-tab open in the haven's LEADERBOARD tab.</summary>
        static int shown;

        // The "made the leaderboard" notice: one line per board the run placed on.
        static readonly List<string> noticeLines = new();
        static float noticeAt = -999f;
        const float NoticeTime = 7f;

        static Leaderboard instance;
        RunPhase lastPhase;
        bool seen;

        [Serializable] class Meta { public string name; public string time; public string kills; }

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
            foreach (var b in Boards) b.Reset();
            shown = 0; noticeLines.Clear(); noticeAt = -999f;
        }

        void Awake() => useGUILayout = true;

        /// <summary>"1:19:04" or "12:05".</summary>
        public static string Clock(float seconds)
        {
            int s = Mathf.Max(0, Mathf.RoundToInt(seconds));
            return s >= 3600 ? $"{s / 3600}:{s / 60 % 60:00}:{s % 60:00}" : $"{s / 60}:{s % 60:00}";
        }

        /// <summary>Fetch a board if it is older than <paramref name="maxAge"/> seconds (call it while it's on screen).</summary>
        public static void Refresh(Board b, float maxAge = 60f)
        {
            if (b.Loading || Time.unscaledTime - b.fetchedAt < maxAge) return;
            _ = Fetch(b);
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
            _ = SubmitAll(me.Kills, run.Elapsed, MyName());
        }

        /// <summary>
        /// The name this player goes by. In co-op the roster sets the ship's displayName; in solo it stays the
        /// default "Captain", so fall back to the name saved in the haven.
        /// </summary>
        static string MyName()
        {
            var me = Captain.Local;
            string n = me != null ? me.displayName : null;
            if (string.IsNullOrWhiteSpace(n) || n.Trim() == "Captain")
                n = NetSession.Instance ? NetSession.Instance.playerName : PlayerPrefs.GetString("PirateRun.Name", "");
            return string.IsNullOrWhiteSpace(n) ? "Captain" : n.Trim();
        }

        // ---------- names ----------
        // The captain's name lives on the player's Unity account (the dashboard's player name), so every machine
        // and the dashboard show the same, current name, renames included. The service allows no spaces and adds
        // a #1234 tag: "Captain Palak" is stored as "Captain_Palak#1234" and shown as "Captain Palak".

        /// <summary>The name as the service stores it: spaces become underscores.</summary>
        static string ServiceName(string n) => (string.IsNullOrWhiteSpace(n) ? "Captain" : n.Trim()).Replace(' ', '_');

        /// <summary>A service player name as shown in the game: no #tag, underscores back to spaces.</summary>
        static string ShownName(string playerName)
        {
            if (string.IsNullOrWhiteSpace(playerName)) return null;
            int hash = playerName.LastIndexOf('#');
            string n = (hash > 0 ? playerName.Substring(0, hash) : playerName).Replace('_', ' ').Trim();
            return n.Length > 0 ? n : null;
        }

        static string syncedName;

        /// <summary>Put this captain's current name on their Unity account, if it changed (after signing in).</summary>
        static async Task SyncName()
        {
            string want = ServiceName(MyName());
            if (want == syncedName) return;
            try
            {
                string have = AuthenticationService.Instance.PlayerName;
                if (string.IsNullOrEmpty(have)) have = await AuthenticationService.Instance.GetPlayerNameAsync();
                int hash = have != null ? have.LastIndexOf('#') : -1;
                if (hash > 0) have = have.Substring(0, hash);
                if (have != want) await AuthenticationService.Instance.UpdatePlayerNameAsync(want);
                syncedName = want;
            }
            catch (Exception e) { Debug.LogWarning("[Leaderboard] couldn't set the player name: " + e.Message); }
        }

        /// <summary>Settings > User: this captain's own best on a board ("42  ·  #3"), or why there's none.</summary>
        public static string MyBest(Board b)
        {
            if (b.HasMine) return $"{b.Show(b.Mine.score)}   ·   #{b.Mine.rank}";
            if (!string.IsNullOrEmpty(b.Problem)) return "offline";
            if (!b.Loaded) return "loading...";
            return "no runs yet";
        }

        /// <summary>Kills per minute, to two decimals (the score sent and shown).</summary>
        public static float PerMinute(int kills, float seconds) => Mathf.Round(kills / Mathf.Max(1f, seconds / 60f) * 100f) / 100f;

        static async Task SubmitAll(int kills, float seconds, string name)
        {
            noticeLines.Clear();
            await Submit(Kills, kills, kills, seconds, name);
            if (seconds >= MinSeconds) await Submit(Rate, PerMinute(kills, seconds), kills, seconds, name);
            if (noticeLines.Count > 0)
            {
                noticeAt = Time.unscaledTime;
                Sfx.Play(Sfx.Kind.Fanfare, Camera.main ? Camera.main.transform.position : Vector3.zero, 0.8f);
            }
        }

        static async Task Submit(Board b, float score, int kills, float seconds, string name)
        {
            try
            {
                await NetSession.SignIn();
                await SyncName();
                var meta = new Dictionary<string, string> { { "name", name }, { "time", Mathf.RoundToInt(seconds).ToString() }, { "kills", kills.ToString() } };
                var entry = await LeaderboardsService.Instance.AddPlayerScoreAsync(b.Id, score, new AddPlayerScoreOptions { Metadata = meta });
                // The service keeps the player's best: the entry is this run only if its score is this run's.
                if (entry != null && Mathf.Abs((float)entry.Score - score) < 0.005f && entry.Rank < Size)
                    noticeLines.Add($"#{entry.Rank + 1} for {b.Tab.ToLowerInvariant()}   ·   {b.Show(score)}");
                b.fetchedAt = -999f;
                await Fetch(b);
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[Leaderboard] couldn't submit the run to {b.Id}: " + e.Message);
            }
        }

        static async Task Fetch(Board b)
        {
            b.Loading = true;
            b.fetchedAt = Time.unscaledTime;
            try
            {
                await NetSession.SignIn();
                await SyncName();
                string me = AuthenticationService.Instance.PlayerId;
                var page = await LeaderboardsService.Instance.GetScoresAsync(b.Id, new GetScoresOptions { Limit = Size, IncludeMetadata = true });
                b.Top.Clear();
                b.HasMine = false;
                foreach (var e in page.Results)
                {
                    var row = ToRow(b, e, me);
                    b.Top.Add(row);
                    if (row.mine) { b.Mine = row; b.HasMine = true; }
                }
                if (!b.HasMine)
                {
                    // Outside the top 100, or no run yet (the service answers "not found").
                    try
                    {
                        var e = await LeaderboardsService.Instance.GetPlayerScoreAsync(b.Id, new GetPlayerScoreOptions { IncludeMetadata = true });
                        if (e != null) { b.Mine = ToRow(b, e, me); b.HasMine = true; }
                    }
                    catch (Exception) { }
                }
                b.Problem = "";
                b.Loaded = true;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[Leaderboard] couldn't load {b.Id}: " + e.Message);
                b.Problem = Application.internetReachability == NetworkReachability.NotReachable
                    ? "No internet connection" : "The leaderboard can't be reached right now";
            }
            finally { b.Loading = false; }
        }

        static Row ToRow(Board b, Unity.Services.Leaderboards.Models.LeaderboardEntry e, string me)
        {
            float score = (float)e.Score;
            // Kills-board entries from before the kills metadata: the score is the kills.
            var row = new Row { rank = e.Rank + 1, score = score, kills = b.PerMinute ? 0 : Mathf.RoundToInt(score), mine = e.PlayerId == me, name = "Captain" };
            if (!string.IsNullOrEmpty(e.Metadata))
            {
                try
                {
                    var m = JsonUtility.FromJson<Meta>(e.Metadata);
                    if (m != null)
                    {
                        if (!string.IsNullOrWhiteSpace(m.name)) row.name = m.name;
                        if (float.TryParse(m.time, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float t)) row.seconds = t;
                        if (int.TryParse(m.kills, out int k)) row.kills = k;
                    }
                }
                catch (Exception) { }
            }
            // The account's player name wins: it's the current name (the metadata is the best run's, maybe older).
            string account = ShownName(e.PlayerName);
            if (account != null) row.name = account;
            if (row.mine) row.name = MyName();
            return row;
        }

        // ---------- drawing ----------

        /// <summary>The haven's LEADERBOARD tab: a sub-tab per board over its scrolling table.</summary>
        public static void DrawTable(Rect r)
        {
            // Sub-tabs, centred: the open one is crimson, like the haven's own tabs.
            bool touch = TouchControls.On;
            float tw = touch ? 180f : 150f, th = touch ? 42f : 30f;
            float tx = r.center.x - (Boards.Length * tw + (Boards.Length - 1) * UIKit.Gap) * 0.5f;
            for (int i = 0; i < Boards.Length; i++)
                if (UIKit.Button(new Rect(tx + i * (tw + UIKit.Gap), r.y, tw, th), Boards[i].Tab, shown == i, touch ? 15 : 12)) shown = i;
            DrawBoard(Boards[shown], new Rect(r.x, r.y + th + UIKit.Gap, r.width, r.height - th - UIKit.Gap));
        }

        static void DrawBoard(Board b, Rect r)
        {
            Refresh(b);
            bool touch = TouchControls.On;
            float rowH = touch ? 38f : 30f;
            // Kills per minute also shows the run's kills; the kills board's score already is them.
            float colRank = 64f, colScore = 110f, colKills = b.PerMinute ? 80f : 0f, colTime = 120f;

            // Your own best, pinned above the table.
            var mine = new Rect(r.x, r.y, r.width, 40f);
            UIKit.Plate(mine, UIKit.WithAlpha(UIKit.FaceWine, 0.7f), 8f);
            string mineText;
            if (b.HasMine)
                mineText = b.PerMinute
                    ? $"YOUR BEST   #{b.Mine.rank}   ·   {b.Show(b.Mine.score)} KILLS/MIN   ·   {b.Mine.kills} in {Clock(b.Mine.seconds)}"
                    : $"YOUR BEST   #{b.Mine.rank}   ·   {b.Mine.kills} KILL{(b.Mine.kills == 1 ? "" : "S")}   ·   {Clock(b.Mine.seconds)}";
            else if (b.Loading && !b.Loaded) mineText = "Loading...";
            else mineText = b.PerMinute ? $"No run on the board yet: runs of {MinSeconds / 60f:0}+ minutes count" : "No run on the board yet: sink ships, then end a run";
            UIKit.Text(mine, mineText, touch ? UIKit.FitSizeLine(mineText, 16, mine.width - 16f, true, 13) : 14, b.HasMine ? UIKit.Gold : UIKit.Muted, true, TextAnchor.MiddleCenter);

            var head = new Rect(r.x, mine.yMax + UIKit.Gap, r.width - (touch ? 14f : 0f), 22f);
            float nameW = head.width - colRank - colScore - colKills - colTime - 24f;
            UIKit.Text(new Rect(head.x + 12f, head.y, colRank, head.height), "RANK", 11, UIKit.Muted, true);
            UIKit.Text(new Rect(head.x + 12f + colRank, head.y, nameW, head.height), "CAPTAIN", 11, UIKit.Muted, true);
            UIKit.Text(new Rect(head.xMax - 12f - colTime - colKills - colScore, head.y, colScore, head.height), b.Column, 11, UIKit.Muted, true, TextAnchor.MiddleRight);
            if (b.PerMinute) UIKit.Text(new Rect(head.xMax - 12f - colTime - colKills, head.y, colKills, head.height), "KILLS", 11, UIKit.Muted, true, TextAnchor.MiddleRight);
            UIKit.Text(new Rect(head.xMax - 12f - colTime, head.y, colTime, head.height), "RUN LENGTH", 11, UIKit.Muted, true, TextAnchor.MiddleRight);

            var view = new Rect(r.x, head.yMax + 4f, r.width, r.yMax - head.yMax - 4f);
            var top = b.Top;
            if (top.Count == 0)
            {
                string msg = b.Problem.Length > 0 ? b.Problem : b.Loading ? "Loading the leaderboard..." : "No runs yet. Be the first!";
                UIKit.Text(view, msg, 14, UIKit.Muted, false, TextAnchor.MiddleCenter);
                return;
            }

            // Scrolled by whole rows and drawn in place, not in a GUI.BeginScrollView: UIKit draws text at screen
            // resolution with the matrix scale undone, so inside a scroll view's clip every label landed off the
            // panel (same cause as StatsPanel's playtest 12 bug).
            int visible = Mathf.Max(1, Mathf.FloorToInt(view.height / rowH));
            int maxFirst = Mathf.Max(0, top.Count - visible);
            var ev = Event.current;
            if (ev.type == EventType.ScrollWheel && view.Contains(ev.mousePosition))
            {
                b.scroll.y += Mathf.Sign(ev.delta.y) * 3f;
                ev.Use();
            }
            if (touch)
            {
                float all = top.Count * rowH;
                b.Glide.Update(view, all);
                UIKit.BeginClip(view);
                for (int i = Mathf.Max(0, Mathf.FloorToInt(b.Glide.Pos / rowH)); i < top.Count && i * rowH < b.Glide.Pos + view.height; i++)
                    DrawRow(b, i, new Rect(view.x, view.y + i * rowH - b.Glide.Pos, view.width - 14f, rowH - 2f), colRank, colScore, colKills, colTime);
                UIKit.EndClip();
                b.Glide.Bar(new Rect(view.xMax - 6f, view.y, 6f, view.height), view.height, all);
                return;
            }
            b.scroll.y = Mathf.Clamp(Mathf.Round(b.scroll.y), 0f, maxFirst);
            int first = (int)b.scroll.y;
            bool bar = maxFirst > 0;
            float rowW = view.width - (bar ? 14f : 0f);
            if (bar)
            {
                var track = new Rect(view.xMax - 6f, view.y, 6f, visible * rowH - 2f);
                UIKit.Box(track, UIKit.WithAlpha(Color.black, 0.3f));
                float thumbH = Mathf.Max(24f, track.height * visible / top.Count);
                float thumbY = track.y + (track.height - thumbH) * first / maxFirst;
                UIKit.Box(new Rect(track.x, thumbY, track.width, thumbH), UIKit.WithAlpha(UIKit.Gold, 0.6f));
            }
            for (int i = first; i < Mathf.Min(top.Count, first + visible); i++)
                DrawRow(b, i, new Rect(view.x, view.y + (i - first) * rowH, rowW, rowH - 2f), colRank, colScore, colKills, colTime);
        }

        static void DrawRow(Board b, int i, Rect rr, float colRank, float colScore, float colKills, float colTime)
        {
            var row = b.Top[i];
            if (row.mine) UIKit.Plate(rr, UIKit.WithAlpha(UIKit.FaceCrimson, 0.55f), 6f);
            else if (i % 2 == 0) UIKit.Box(rr, UIKit.WithAlpha(Color.black, 0.18f));
            // The podium in gold, the rest in cream; your own row stands out by its crimson plate.
            var col = row.rank <= 3 ? UIKit.Gold : UIKit.Cream;
            int size = (row.rank <= 3 ? 15 : 13) + (TouchControls.On ? 2 : 0);
            float nw = rr.width - colRank - colScore - colKills - colTime - 24f;
            UIKit.Text(new Rect(rr.x + 12f, rr.y, colRank, rr.height), $"#{row.rank}", size, col, true);
            UIKit.Text(new Rect(rr.x + 12f + colRank, rr.y, nw, rr.height), UIKit.Fit(row.name, size, nw, row.mine), size, col, row.mine);
            UIKit.Text(new Rect(rr.xMax - 12f - colTime - colKills - colScore, rr.y, colScore, rr.height), b.Show(row.score), size, col, true, TextAnchor.MiddleRight);
            if (b.PerMinute) UIKit.Text(new Rect(rr.xMax - 12f - colTime - colKills, rr.y, colKills, rr.height), row.kills.ToString(), size, UIKit.Muted, false, TextAnchor.MiddleRight);
            UIKit.Text(new Rect(rr.xMax - 12f - colTime, rr.y, colTime, rr.height), Clock(row.seconds), size, UIKit.Muted, false, TextAnchor.MiddleRight);
        }

        // The notice: over the results screen, top centre, for a few seconds. The results screen draws it itself,
        // after everything else, so it's always in front; this is only the fallback when no results are showing.
        void OnGUI()
        {
            // Draw order between scripts (a lower depth draws on top and sees clicks first). Unity only sorts by it
            // when the script takes the Layout pass, so every HUD script takes it and returns at once: no GUILayout here.
            GUI.depth = -15;   // the made-it banner, over the HUD
            if (Event.current.type == EventType.Layout) return;
            var run = RunDirector.Instance;
            if (run != null && (run.Phase == RunPhase.Won || run.Phase == RunPhase.Lost)) return;
            float age = Time.unscaledTime - noticeAt;
            if (age < 0f || age > NoticeTime) return;
            DrawNotice(UIKit.Begin());
        }

        /// <summary>"YOU MADE THE LEADERBOARD!", popping in at the top centre for a few seconds after a run places.</summary>
        public static void DrawNotice(Vector2 size)
        {
            float age = Time.unscaledTime - noticeAt;
            if (age < 0f || age > NoticeTime) return;
            float a = Mathf.Clamp01(age / 0.25f) * Mathf.Clamp01((NoticeTime - age) / 0.6f);
            float pop = 1f + 0.12f * Mathf.Exp(-age * 6f);
            int lines = Mathf.Max(1, noticeLines.Count);
            float w = 460f * pop, h = (66f + 30f * lines) * pop;
            var r = new Rect(size.x * 0.5f - w * 0.5f, 40f, w, h);
            var prev = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, a);
            UIKit.Panel(r, UIKit.Edge, 12f, UIKit.InkDeep);
            UIKit.Text(new Rect(r.x, r.y + 12f, r.width, 30f), "YOU MADE THE LEADERBOARD!", 22, UIKit.Green, true, TextAnchor.MiddleCenter);
            for (int i = 0; i < noticeLines.Count; i++)
                UIKit.Text(new Rect(r.x, r.y + 50f + i * 30f, r.width, 30f), noticeLines[i], 17, UIKit.Gold, true, TextAnchor.MiddleCenter);
            GUI.color = prev;
        }
    }
}
