using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;
using UnityEngine.Experimental.Rendering;

namespace Naval.EditorTools
{
    /// <summary>
    /// Store-page capture: records the running game to numbered JPGs plus a WAV at a fixed frame rate (the game
    /// waits for every frame, so the footage is always smooth), and takes stills at any size. Driven from code
    /// while in Play mode. With <see cref="Cam"/> set it films with its own camera and no HUD; without it, it
    /// records the Game view exactly as a player sees it. Never posts scores: see <see cref="Prepare"/>.
    /// </summary>
    public static class SteamCapture
    {
        public struct View
        {
            public Vector3 pos, look; public float fov, roll;
            public View(Vector3 pos, Vector3 look, float fov = 50f, float roll = 0f) { this.pos = pos; this.look = look; this.fov = fov; this.roll = roll; }
        }

        const BindingFlags Any = BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance;
        public static string Root = "Captures/Steam";
        public static string Status = "idle";
        public static bool Busy;
        /// <summary>Seconds into the shot -> where the camera is. Null: the player's own camera, with the HUD.</summary>
        public static Func<float, View> Cam;
        /// <summary>Runs every recorded frame, before the camera is placed.</summary>
        public static Action<float> OnFrame;
        /// <summary>The player's camera turns to look at this (game camera shots only).</summary>
        public static Func<Vector3> LookAt;
        public static float LookPitch = 10f, LookZoom = 26f, LookTurn = 70f, LookSide = 0f;
        /// <summary>Keep the HUD on screen while filming with <see cref="Cam"/>.</summary>
        public static bool Hud;
        /// <summary>No card picks or cinematic hits during a shot (a level waits until it's over).</summary>
        public static bool Quiet = true;

        static MonoBehaviour host;
        static float gameYaw;
        static bool gameYawSet;

        /// <summary>Safe to call again at any time: no scores posted, no debug labels, nothing reads the real mouse.</summary>
        public static string Prepare(int width = 1920, int height = 1080)
        {
            if (!EditorApplication.isPlaying) return "not playing";
            Application.runInBackground = true;
            DebugPanel.Playground = true;      // playground voyages are never sent to the leaderboard...
            DebugPanel.CoopTimer = false;
            var board = UnityEngine.Object.FindAnyObjectByType<Leaderboard>();
            if (board) board.enabled = false;  // ...and with this off nothing can be
            var panel = UnityEngine.Object.FindAnyObjectByType<DebugPanel>();
            if (panel) panel.enabled = false;
            var fps = UnityEngine.Object.FindAnyObjectByType<FpsCounter>();
            if (fps) fps.enabled = false;
            host = board;
            // The trailer lays its own music over the recorded sea and guns.
            var music = UnityEngine.Object.FindAnyObjectByType<AudioDirector>();
            if (music) { music.musicVolume = 0f; typeof(AudioDirector).GetField("battleVolume", Any)?.SetValue(music, 0f); }
            PlayModeWindow.SetViewType(PlayModeWindow.PlayModeViewTypes.GameView);
            PlayModeWindow.SetCustomRenderingResolution((uint)width, (uint)height, "Steam");
            return $"ready, host {(host ? host.name : "MISSING")}, {Screen.width}x{Screen.height}";
        }

        public static void Record(string name, float seconds, int width = 1920, int height = 1080, int fps = 60, bool audio = true)
        {
            if (Busy) { Status = "busy"; return; }
            Busy = true;
            host.StartCoroutine(RecordRoutine(name, seconds, width, height, fps, audio));
        }

        static void SteerGameCamera(float dt)
        {
            Cursor.lockState = CursorLockMode.None;
            var cam = Camera.main ? Camera.main.GetComponent<ShipCamera>() : null;
            if (!cam || LookAt == null) { gameYawSet = false; return; }
            Vector3 to = LookAt() - cam.FollowTarget.position;
            float want = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg + LookSide;
            if (!gameYawSet) { gameYaw = cam.TargetYaw; gameYawSet = true; }
            float gap = Mathf.DeltaAngle(gameYaw, want);
            gameYaw += Mathf.Clamp(gap * 2.2f, -LookTurn, LookTurn) * dt;
            var T = typeof(ShipCamera);
            T.GetField("targetYaw", Any).SetValue(cam, gameYaw);
            T.GetField("targetPitch", Any).SetValue(cam, LookPitch);
            T.GetField("zoom", Any).SetValue(cam, LookZoom);
        }

        static void Place(Camera cam, View v)
        {
            float water = OceanWaves.HeightAt(v.pos) + 0.7f;
            if (v.pos.y < water) v.pos.y = water;
            cam.transform.SetPositionAndRotation(v.pos, Quaternion.LookRotation(v.look - v.pos) * Quaternion.Euler(0f, 0f, v.roll));
            cam.fieldOfView = v.fov;
        }

        static IEnumerator RecordRoutine(string name, float seconds, int width, int height, int fps, bool audio)
        {
            string dir = Path.GetFullPath(Path.Combine(Root, name));
            Directory.CreateDirectory(dir);
            foreach (var old in Directory.GetFiles(dir, "f_*.jpg")) File.Delete(old);
            var cam = Camera.main;
            var game = cam.GetComponent<ShipCamera>();
            bool film = Cam != null && !Hud, own = Cam != null, gameWas = game && game.enabled;
            var hits = UnityEngine.Object.FindAnyObjectByType<HitCam>();
            if (hits) hits.enabled = !Quiet;
            var ups = UpgradeDirector.Instance;
            if (ups && Quiet) ups.Running = false;
            RenderTexture rt = null;
            if (own && game) game.enabled = false;
            if (film)
            {
                rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 1 };
                cam.targetTexture = rt;
            }
            var tex = new Texture2D(width, height, TextureFormat.RGB24, false);
            int total = Mathf.RoundToInt(seconds * fps), pending = 0, failed = 0;
            Time.captureFramerate = fps;
            // AudioRenderer gives silence in this Unity version, so log every sound the game starts instead: the
            // trailer mix plays the same clips back at the same moments.
            var cues = new System.Text.StringBuilder("t,clip,volume,pitch,pan\n");
            var heard = new Dictionary<AudioSource, float>();
            if (audio) Cues(heard, null, 0f, cam);
            float start = Time.time;
            for (int i = 0; i < total; i++)
            {
                yield return null;                        // after every Update, before the cameras' LateUpdate
                if (!cam) { failed++; break; }
                float t = i / (float)fps;
                Exception bad = null;
                try
                {
                    OnFrame?.Invoke(t);
                    if (HideMarks) Marks();
                    if (own) Place(cam, Cam(t)); else SteerGameCamera(1f / fps);
                }
                catch (Exception e) { bad = e; }
                if (bad != null) { Debug.LogException(bad); failed++; break; }
                yield return new WaitForEndOfFrame();
                Texture2D shot = tex;
                if (film)
                {
                    var was = RenderTexture.active;
                    RenderTexture.active = rt;
                    tex.ReadPixels(new Rect(0, 0, width, height), 0, 0, false);
                    RenderTexture.active = was;
                }
                else shot = ScreenCapture.CaptureScreenshotAsTexture();
                byte[] raw = shot.GetRawTextureData();
                var format = shot.graphicsFormat;
                uint w = (uint)shot.width, h = (uint)shot.height;
                if (shot != tex) UnityEngine.Object.Destroy(shot);
                string file = Path.Combine(dir, $"f_{i:00000}.jpg");
                while (Volatile.Read(ref pending) > 12) Thread.Sleep(2);
                Interlocked.Increment(ref pending);
                _ = Task.Run(() =>
                {
                    try { File.WriteAllBytes(file, ImageConversion.EncodeArrayToJPG(raw, format, w, h, 0, 95)); }
                    catch { Interlocked.Increment(ref failed); }
                    finally { Interlocked.Decrement(ref pending); }
                });
                if (audio) Cues(heard, cues, t, cam);
                Status = $"{name} {i + 1}/{total}";
            }
            if (audio) File.WriteAllText(Path.Combine(dir, "cues.csv"), cues.ToString());
            Time.captureFramerate = 0;
            while (Volatile.Read(ref pending) > 0) yield return null;
            UnityEngine.Object.Destroy(tex);
            if (film)
            {
                if (cam) cam.targetTexture = null;
                rt.Release();
                UnityEngine.Object.Destroy(rt);
            }
            if (own && game) game.enabled = gameWas;
            if (hits) hits.enabled = true;
            if (ups) ups.Running = true;
            File.WriteAllText(Path.Combine(dir, "info.txt"), $"fps={fps} frames={total} rate={AudioSettings.outputSampleRate} failed={failed} game={Time.time - start:F2}s\n");
            Cam = null; OnFrame = null; LookAt = null; Hud = false; Quiet = true; LookSide = 0f; HideMarks = false;
            Status = $"done {name}, {failed} failed";
            Busy = false;
        }

        // ---------- staging: the same things the Playground panel does ----------

        public static Captain Me => Captain.Local;

        /// <summary>The late-voyage ship: a frigate with every gun, a ram and fire shot.</summary>
        public static void Arm(bool ram = true)
        {
            var L = Me.loadout;
            L.hull = HullTier.Frigate; L.extraCannons = 3; L.ram = ram; L.fireShot = true; L.barrelKinds = 7;
            Me.ApplyLoadout(true, true);
        }

        /// <summary>Weather and time of day at once and held. Day runs 0..1 (0.5 noon), night 1..2.</summary>
        public static void Sky(Weather w, float day)
        {
            var wd = WeatherDirector.Instance;
            wd.randomWeather = false; wd.hazards = false; wd.freezeClock = true; wd.blendTime = 0.5f;
            wd.SetWeather(w, false);
            wd.Clock = day <= 1f ? day * wd.dayLength : wd.dayLength + (day - 1f) * wd.nightLength;
        }

        public static void Put(Transform t, Vector3 at, Vector3 facing, float speed = 0f)
        {
            at.y = OceanWaves.HeightAt(at);
            facing.y = 0f;
            var rot = Quaternion.LookRotation(facing.normalized);
            var rb = t.GetComponent<Rigidbody>();
            if (rb) { rb.position = at; rb.rotation = rot; rb.linearVelocity = facing.normalized * speed; rb.angularVelocity = Vector3.zero; }
            t.SetPositionAndRotation(at, rot);
        }

        /// <summary>A point in a ship's level frame: x starboard, y up from the sea, z ahead, in metres.</summary>
        public static Vector3 At(Transform t, float x, float y, float z)
        {
            Vector3 f = Ballistics.Flat(t.forward).normalized, r = Vector3.Cross(Vector3.up, f), o = t.position;
            return new Vector3(o.x, 0f, o.z) + r * x + Vector3.up * y + f * z;
        }

        /// <summary>An enemy (or, as Navy.Pirate, an ally) placed in our ship's frame, heading turned from ours by yaw.</summary>
        public static Health Foe(Navy navy, ShipSize size, float x, float z, float yaw, float hull = 1f)
        {
            Vector3 p = At(Me.transform, x, 0f, z);
            var go = NetWorld.Enemy(p, Quaternion.Euler(0f, Me.transform.eulerAngles.y + yaw, 0f), navy, size);
            var h = go.GetComponent<Health>();
            h.SetMaxHealth(h.maxHealth * hull, true);
            return h;
        }

        public static Health Nearest(float within = 500f)
        {
            Health best = null; float bd = within;
            foreach (var h in Health.All)
            {
                if (!h || h.IsDead || h.team == 0) continue;
                float d = Ballistics.FlatDistance(h.transform.position, Me.transform.position);
                if (d < bd) { bd = d; best = h; }
            }
            return best;
        }

        /// <summary>Remove every enemy and ally ship, for a clean stage.</summary>
        public static int Clear()
        {
            int n = 0;
            foreach (var ai in UnityEngine.Object.FindObjectsByType<EnemyShipAI>(FindObjectsSortMode.None)) { UnityEngine.Object.Destroy(ai.gameObject); n++; }
            return n;
        }

        /// <summary>Hide the target beacon and the red danger marks (cinematic shots only).</summary>
        public static bool HideMarks;

        static void Marks()
        {
            foreach (var g in UnityEngine.Object.FindObjectsByType<Telegraph>(FindObjectsSortMode.None))
                { g.enabled = false; if (g.TryGetComponent(out Renderer r)) r.enabled = false; }   // it switches its own renderer back on otherwise
            foreach (var r in UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
                if (r.name == "Beacon") r.enabled = false;
        }

        static readonly HashSet<string> exported = new();

        /// <summary>Note every pooled effect that started since the last frame, as loud as the camera would hear it.</summary>
        static void Cues(Dictionary<AudioSource, float> heard, System.Text.StringBuilder log, float t, Camera cam)
        {
            var root = GameObject.Find("Sfx Pool");
            if (!root) return;
            var ci = System.Globalization.CultureInfo.InvariantCulture;
            foreach (var a in root.GetComponentsInChildren<AudioSource>())
            {
                if (!a.isPlaying || !a.clip) { heard.Remove(a); continue; }
                bool fresh = !heard.TryGetValue(a, out float last) || a.time < last;
                heard[a] = a.time;
                if (!fresh || log == null) continue;
                Vector3 to = a.transform.position - cam.transform.position;
                float fall = a.spatialBlend < 0.5f ? 1f : 1f - Mathf.Clamp01((to.magnitude - a.minDistance) / Mathf.Max(1f, a.maxDistance - a.minDistance));
                float pan = a.spatialBlend < 0.5f ? 0f : Vector3.Dot(to.normalized, cam.transform.right) * 0.7f;
                log.AppendLine(string.Format(ci, "{0:F4},{1},{2:F4},{3:F4},{4:F3}", t, a.clip.name.Replace(',', ' '), a.volume * fall, a.pitch, pan));
                Export(a.clip);
            }
        }

        /// <summary>The clip's samples, for the mix (raw floats, and their rate and channels beside them).</summary>
        public static void Export(AudioClip c)
        {
            if (!exported.Add(c.name)) return;
            string dir = Path.GetFullPath(Path.Combine(Root, "clips"));
            Directory.CreateDirectory(dir);
            c.LoadAudioData();
            var data = new float[c.samples * c.channels];
            bool ok = c.GetData(data, 0);
            var bytes = new byte[data.Length * 4];
            Buffer.BlockCopy(data, 0, bytes, 0, bytes.Length);
            string name = c.name.Replace(',', ' ');
            File.WriteAllBytes(Path.Combine(dir, name + ".f32"), bytes);
            File.WriteAllText(Path.Combine(dir, name + ".txt"), $"{c.frequency} {c.channels} {ok} {AssetDatabase.GetAssetPath(c)}");
        }

        /// <summary>One frame from its own camera, no HUD, at any size (rendered larger and scaled down for clean edges).</summary>
        public static void Still(string file, View v, int width, int height, int supersample = 2)
        {
            var cam = Camera.main;
            Vector3 p = cam.transform.position; Quaternion q = cam.transform.rotation; float f = cam.fieldOfView;
            int W = width * supersample, H = height * supersample;
            var big = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var small = new RenderTexture(width, height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            big.filterMode = FilterMode.Bilinear;
            var target = cam.targetTexture;
            cam.targetTexture = big;
            Place(cam, v);
            cam.Render();
            Graphics.Blit(big, small);
            var tex = new Texture2D(width, height, TextureFormat.RGB24, false);
            var was = RenderTexture.active;
            RenderTexture.active = small;
            tex.ReadPixels(new Rect(0, 0, width, height), 0, 0, false);
            RenderTexture.active = was;
            cam.targetTexture = target;
            cam.transform.SetPositionAndRotation(p, q); cam.fieldOfView = f;
            string path = Path.GetFullPath(Path.Combine(Root, file));
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllBytes(path, tex.EncodeToPNG());
            UnityEngine.Object.Destroy(tex);
            big.Release(); small.Release();
            UnityEngine.Object.Destroy(big); UnityEngine.Object.Destroy(small);
        }
    }
}
