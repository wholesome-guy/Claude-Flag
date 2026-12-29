using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace Naval.ModelReview
{
    /// <summary>
    /// The model library (Naval > Model Library): every model the game shows, one at a time, in the game's own
    /// lighting, sea, sky, materials and post-processing, with an orbit camera and a review panel per model
    /// (verdict, two notes, reference photos). Notes save as you type to ModelReview/notes.json; EXPORT BRIEF
    /// writes a Markdown + JSON brief with the photos to ModelReview/Export.
    /// </summary>
    [DefaultExecutionOrder(-40)]
    public class ModelLibrary : MonoBehaviour
    {
        // ---------- state ----------
        Camera cam;
        Transform stage;
        WeatherDirector weather;
        Renderer oceanRenderer;
        List<ModelEntry> models;
        ModelReviewStore store;
        int index, variant;
        ModelEntry Current => models[index];

        readonly List<GameObject> tracked = new();
        HashSet<GameObject> baseline = new();
        GameObject spawnedRoot;
        int spawnFrame = -1;
        float spawnTime;
        int reframes;
        bool userMoved, keepView;
        int startFrame;
        string spawnError;

        // camera
        float yaw = 215f, pitch = 16f, dist = 60f;
        Vector3 pivot;
        bool dragging, panning;

        // settings
        bool showSea = true, calm = true, allFittings = true, turntable, showList, showHelp = true;
        int timeOfDay = 1, weatherIdx;
        ModelQuality.Level quality;   // which model set is on show (the player's own setting is left alone)
        static readonly string[] TimeNames = { "MORNING", "DAY", "DUSK", "NIGHT" };
        static readonly string[] WeatherNames = { "CLEAR", "RAIN", "STORM" };

        // UI
        Rect panelRect, listRect, toolbarRect, previewRect;
        float listScroll;
        int thumbPage;
        string pastePath = "";
        string preview;           // full path of the photo shown large, or null
        string status;
        float statusUntil;
        Color statusColor = UIKit.Cream;
        string lastExportDir;
        bool pickImage, snapshotWanted, exportWanted;
        float editedAt = -1f;
        readonly Dictionary<string, Texture2D> thumbs = new();
        GUIStyle areaStyle, fieldStyle;

        const string PrefIndex = "ModelLibrary.Model", PrefYaw = "ModelLibrary.Yaw", PrefPitch = "ModelLibrary.Pitch";

        // ---------- lifecycle ----------

        void Start()
        {
            cam = Camera.main;
            stage = new GameObject("Stage").transform;
            stage.SetParent(transform, false);
            weather = GetComponent<WeatherDirector>();
            if (weather)
            {
                weather.randomWeather = false;
                weather.hazards = false;
                weather.freezeClock = true;
                weather.blendTime = 1.5f;
            }
            var ocean = GameObject.Find("Ocean");
            oceanRenderer = ocean ? ocean.GetComponent<Renderer>() : null;

            store = new ModelReviewStore();
            store.Load();
            if (store.LastError != null) Say(store.LastError, UIKit.Red, 12f);
            models = ModelCatalogue.All;
            index = Mathf.Max(0, models.FindIndex(m => m.id == PlayerPrefs.GetString(PrefIndex, "")));
            yaw = PlayerPrefs.GetFloat(PrefYaw, yaw);
            pitch = PlayerPrefs.GetFloat(PrefPitch, pitch);
            quality = ModelQuality.Saved;
            startFrame = Time.frameCount;
            ApplyTime();
        }

        void OnDisable() => SaveNow();
        void OnApplicationQuit() => SaveNow();

        void OnDestroy()
        {
            ModelQuality.Force(null);
            foreach (var t in thumbs.Values) if (t) Destroy(t);
            thumbs.Clear();
        }

        void SaveNow()
        {
            if (store == null) return;
            store.Save();
            editedAt = -1f;
            if (models != null && models.Count > 0) PlayerPrefs.SetString(PrefIndex, models[index].id);
            PlayerPrefs.SetFloat(PrefYaw, yaw);
            PlayerPrefs.SetFloat(PrefPitch, pitch);
        }

        void Update()
        {
            // Let the weather add its fog banks and horizon islands first, so they never count as the model.
            if (spawnFrame < 0 && Time.frameCount - startFrame >= 3) Spawn();

            if (spawnFrame >= 0)
            {
                int age = Time.frameCount - spawnFrame;
                // Bosses build their bodies in Start, a frame or two later, outside the ship.
                if (age <= 30) TrackNewRoots();
                if (age == 2 && !keepView) Frame(true);
                // Bosses rise and unfold over a second or so: frame again, unless you've moved the camera.
                float since = Time.unscaledTime - spawnTime;
                if (!userMoved && reframes < 2 && since > (reframes == 0 ? 0.6f : 1.6f)) { reframes++; Frame(false); }
            }

            if (editedAt >= 0f && Time.unscaledTime - editedAt > 0.6f) { store.Save(); editedAt = -1f; }

            if (pickImage) { pickImage = false; PickImage(); }
            if (exportWanted) { exportWanted = false; DoExport(); }

            Keys();
        }

        void LateUpdate()
        {
            if (calm && OceanWaves.Instance) OceanWaves.Instance.waveScale = 0f;
            if (oceanRenderer) oceanRenderer.enabled = showSea;
            if (cam == null) return;
            MouseLook();
            if (turntable && !dragging) yaw += 14f * Time.unscaledDeltaTime;
            var rot = Quaternion.Euler(pitch, yaw, 0f);
            cam.transform.SetPositionAndRotation(pivot + rot * new Vector3(0f, 0f, -dist), rot);
            cam.nearClipPlane = Mathf.Clamp(dist * 0.01f, 0.01f, 0.3f);
            if (snapshotWanted) { snapshotWanted = false; Snapshot(true); }
            CentreInView();
        }

        /// <summary>Shifts the picture so the model sits in the middle of the space left of the panel.</summary>
        void CentreInView()
        {
            cam.ResetProjectionMatrix();
            if (panelRect.width <= 0f || UIKit.Scale <= 0f) return;
            float free = (showList ? (listRect.xMax + panelRect.x) * 0.5f : panelRect.x * 0.5f) * UIKit.Scale;
            float ndc = free / Screen.width * 2f - 1f;
            var m = cam.projectionMatrix;
            m[0, 2] = -ndc;
            cam.projectionMatrix = m;
        }

        // ---------- spawning ----------

        void Spawn()
        {
            Despawn();
            spawnError = null;
            baseline = new HashSet<GameObject>(SceneManager.GetActiveScene().GetRootGameObjects());
            ModelCatalogue.AllFittings = allFittings;
            ModelQuality.Force(quality);
            var e = Current;
            int v = e.variants != null ? Mathf.Clamp(variant, 0, e.variants.Length - 1) : 0;
            try
            {
                spawnedRoot = e.spawn(v, stage);
                if (spawnedRoot == null) spawnError = quality != ModelQuality.Level.High
                    ? "This part doesn't exist in the " + quality.ToString().ToUpperInvariant() + " set."
                    : "This model didn't build (its kit part or prefab is missing).";
            }
            catch (Exception ex)
            {
                var inner = ex is System.Reflection.TargetInvocationException t && t.InnerException != null ? t.InnerException : ex;
                spawnError = inner.GetType().Name + ": " + inner.Message;
                Debug.LogException(inner);
            }
            if (spawnedRoot && spawnedRoot.transform.parent == null) spawnedRoot.transform.SetParent(stage, true);
            spawnFrame = Time.frameCount;
            spawnTime = Time.unscaledTime;
            reframes = 0;
            userMoved = keepView = false;
            TrackNewRoots();
            Frame(true);
        }

        void Despawn()
        {
            foreach (var go in tracked) if (go) Destroy(go);
            tracked.Clear();
            for (int i = stage.childCount - 1; i >= 0; i--) Destroy(stage.GetChild(i).gameObject);
            spawnedRoot = null;
        }

        /// <summary>Picks up what the model made outside the stage (boss bodies), and keeps it all still.</summary>
        void TrackNewRoots()
        {
            foreach (var go in SceneManager.GetActiveScene().GetRootGameObjects())
            {
                if (go == gameObject || baseline.Contains(go) || tracked.Contains(go)) continue;
                // Pools of effects and sounds are the game's, not the model's: only take things with meshes.
                if (go.GetComponentInChildren<MeshRenderer>(true) == null && go.GetComponentInChildren<SkinnedMeshRenderer>(true) == null) { baseline.Add(go); continue; }
                tracked.Add(go);
            }
            Still(stage.gameObject);
            foreach (var go in tracked) if (go) Still(go);
        }

        /// <summary>A model, not a ship at sea: no physics, no steering, no AI, no warnings on the water.</summary>
        static void Still(GameObject go)
        {
            // Frozen rather than kinematic: the bosses set their own velocity every step, which a kinematic
            // body refuses with a warning each time.
            foreach (var rb in go.GetComponentsInChildren<Rigidbody>(true))
            {
                rb.useGravity = false;
                rb.constraints = RigidbodyConstraints.FreezeAll;
                rb.interpolation = RigidbodyInterpolation.None;
            }
            foreach (var mb in go.GetComponentsInChildren<MonoBehaviour>(true))
                if (mb is EnemyShipAI or ShipController or ShipBuoyancy or ShipTelegraph or PlayerShipInput or ShipWeapons)
                    mb.enabled = false;
        }

        Bounds? ModelBounds()
        {
            IEnumerable<Renderer> rs;
            Transform focus = null;
            if (Current.focus != null && spawnedRoot) { try { focus = Current.focus(spawnedRoot); } catch { } }
            if (focus) rs = focus.GetComponentsInChildren<Renderer>();
            else rs = stage.GetComponentsInChildren<Renderer>().Concat(tracked.Where(t => t).SelectMany(t => t.GetComponentsInChildren<Renderer>()));
            Bounds? b = null;
            foreach (var r in rs)
            {
                if (!r.enabled || !r.gameObject.activeInHierarchy || r is ParticleSystemRenderer or TrailRenderer or LineRenderer) continue;
                if (b == null) b = r.bounds; else { var bb = b.Value; bb.Encapsulate(r.bounds); b = bb; }
            }
            return b;
        }

        void Frame(bool lift)
        {
            var b = ModelBounds();
            if (b == null) { pivot = Vector3.up * 2f; dist = 20f; return; }
            if (lift && Current.lift && spawnedRoot)
            {
                // Loose props float on the water instead of sinking into it.
                float up = 0.15f - b.Value.min.y;
                spawnedRoot.transform.position += Vector3.up * up;
                var bb = b.Value; bb.center += Vector3.up * up; b = bb;
            }
            pivot = b.Value.center;
            dist = FitDistance(b.Value);
        }

        /// <summary>How far back the camera must be, at the current angle, to fit the box in the free view.</summary>
        float FitDistance(Bounds b)
        {
            float tanV = Mathf.Tan((cam ? cam.fieldOfView : 60f) * 0.5f * Mathf.Deg2Rad);
            // The space left of the panel (and right of the list), not the whole screen.
            float freeW = Screen.width;
            if (panelRect.width > 0f) freeW = (panelRect.x - (showList ? listRect.xMax : 0f)) * UIKit.Scale;
            float tanH = tanV * Mathf.Max(0.3f, freeW / Mathf.Max(1f, Screen.height));
            var inv = Quaternion.Inverse(Quaternion.Euler(pitch, yaw, 0f));
            float need = 0.3f;
            for (int i = 0; i < 8; i++)
            {
                var c = b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                var v = inv * (c - b.center);   // x right, y up, z away from the camera (depth = dist + z)
                need = Mathf.Max(need, Mathf.Abs(v.x) / tanH - v.z, Mathf.Abs(v.y) / tanV - v.z, 0.05f - v.z);
            }
            return Mathf.Clamp(need * 1.2f, 0.3f, 2000f);
        }

        /// <summary>The same model from another set, with the camera left where it is so the two are easy to compare.</summary>
        void SetQuality(ModelQuality.Level q)
        {
            if (quality == q) return;
            quality = q;
            float y = yaw, p = pitch, d = dist;
            var at = pivot;
            Spawn();
            userMoved = true;   // no reframing
            keepView = true;
            yaw = y; pitch = p; dist = d; pivot = at;
        }

        void Go(int newIndex)
        {
            SaveNow();
            index = (newIndex % models.Count + models.Count) % models.Count;
            variant = 0;
            thumbPage = 0;
            preview = null;
            pastePath = "";
            GUIUtility.keyboardControl = 0;
            Spawn();
        }

        // ---------- time and weather ----------

        void ApplyTime()
        {
            if (!weather) return;
            float day = weather.dayLength, night = weather.nightLength;
            weather.Clock = timeOfDay switch { 0 => day * 0.12f, 1 => day * 0.32f, 2 => day * 0.94f, _ => day + night * 0.5f };
        }

        void ApplyWeather()
        {
            if (!weather) return;
            weather.SetWeather(weatherIdx switch { 1 => Weather.Rain, 2 => Weather.Storm, _ => Weather.Clear }, false);
        }

        // ---------- input ----------

        bool Typing => GUIUtility.keyboardControl != 0;

        Vector2 MouseUI()
        {
            var m = Mouse.current;
            if (m == null) return new Vector2(-1, -1);
            Vector2 p = m.position.ReadValue();
            return new Vector2(p.x / UIKit.Scale, (Screen.height - p.y) / UIKit.Scale);
        }

        bool OverUI(Vector2 p) => panelRect.Contains(p) || toolbarRect.Contains(p) || (showList && listRect.Contains(p)) || (preview != null && previewRect.Contains(p));

        void MouseLook()
        {
            var m = Mouse.current;
            if (m == null) return;
            Vector2 ui = MouseUI();
            bool over = OverUI(ui);
            bool shift = Keyboard.current != null && Keyboard.current.shiftKey.isPressed;
            if (m.leftButton.wasPressedThisFrame && !over) { if (shift) panning = true; else dragging = true; }
            if ((m.rightButton.wasPressedThisFrame || m.middleButton.wasPressedThisFrame) && !over) panning = true;
            if (!m.leftButton.isPressed) dragging = false;
            if (!m.leftButton.isPressed && !m.rightButton.isPressed && !m.middleButton.isPressed) panning = false;

            Vector2 d = m.delta.ReadValue();
            if ((dragging || panning) && d.sqrMagnitude > 0.5f) userMoved = true;
            if (dragging && !panning) { yaw += d.x * 0.25f; pitch = Mathf.Clamp(pitch - d.y * 0.25f, -35f, 89f); }
            if (panning)
            {
                var rot = Quaternion.Euler(pitch, yaw, 0f);
                float k = dist * 0.0016f;
                pivot += (rot * Vector3.right) * (-d.x * k) + (rot * Vector3.up) * (-d.y * k);
            }
            float scroll = m.scroll.ReadValue().y;
            if (Mathf.Abs(scroll) > 0.01f && !over) userMoved = true;
            if (Mathf.Abs(scroll) > 0.01f && !over) dist = Mathf.Clamp(dist * Mathf.Pow(0.88f, scroll / 120f * (Mathf.Abs(scroll) < 10f ? 120f : 1f)), 0.2f, 2000f);
        }

        void Keys()
        {
            var k = Keyboard.current;
            if (k == null) return;
            if (k.escapeKey.wasPressedThisFrame) { if (preview != null) preview = null; GUIUtility.keyboardControl = 0; }
            if (Typing) return;
            if (k.rightArrowKey.wasPressedThisFrame || k.pageDownKey.wasPressedThisFrame) Go(index + 1);
            if (k.leftArrowKey.wasPressedThisFrame || k.pageUpKey.wasPressedThisFrame) Go(index - 1);
            if (k.fKey.wasPressedThisFrame) Frame(false);
            if (k.tKey.wasPressedThisFrame) turntable = !turntable;
            if (k.lKey.wasPressedThisFrame) showList = !showList;
            if (k.digit1Key.wasPressedThisFrame) SetQuality(ModelQuality.Level.Low);
            if (k.digit2Key.wasPressedThisFrame) SetQuality(ModelQuality.Level.Medium);
            if (k.digit3Key.wasPressedThisFrame) SetQuality(ModelQuality.Level.High);
        }

        // ---------- notes ----------

        ModelNote Note => store.Get(Current);

        void Edited(ModelNote n)
        {
            ModelReviewStore.Touch(n);
            editedAt = Time.unscaledTime;
        }

        void SetVerdict(ModelNote n, Verdict v)
        {
            n.Verdict = n.Verdict == v ? Verdict.None : v;
            Edited(n);
            store.Save();
            editedAt = -1f;
            // Keep a picture of the model as it looks now, for the brief.
            if (n.Verdict != Verdict.None) snapshotWanted = true;
        }

        void PickImage()
        {
#if UNITY_EDITOR
            string dir = PlayerPrefs.GetString("ModelLibrary.LastImageDir", Environment.GetFolderPath(Environment.SpecialFolder.MyPictures));
            string path = UnityEditor.EditorUtility.OpenFilePanelWithFilters("Add a reference photo (JPG or PNG)", dir, new[] { "Images", "png,jpg,jpeg" });
            if (string.IsNullOrEmpty(path)) return;
            PlayerPrefs.SetString("ModelLibrary.LastImageDir", Path.GetDirectoryName(path));
            AddImages(path);
#else
            string dir = PlayerPrefs.GetString("ModelLibrary.LastImageDir", Environment.GetFolderPath(Environment.SpecialFolder.MyPictures));
            string paths = NativeFileDialog.Available ? NativeFileDialog.PickImages("Add reference photos (JPG or PNG)", dir) : null;
            if (!NativeFileDialog.Available) { Say("Paste the image path in the box and press ADD.", UIKit.Gold); return; }
            if (string.IsNullOrEmpty(paths)) return;
            PlayerPrefs.SetString("ModelLibrary.LastImageDir", Path.GetDirectoryName(paths.Split('\n')[0]));
            AddImages(paths);
#endif
        }

        void AddImages(string paths)
        {
            var n = Note;
            int added = 0;
            // One path per line from the file picker; ';' and '|' only separate pasted lists ("a.png;b.png").
            // A line that is itself a file is kept whole: ';' is legal in Windows file names.
            var list = new List<string>();
            foreach (var line in paths.Split(new[] { '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries))
            {
                if (System.IO.File.Exists(line.Trim())) list.Add(line.Trim());
                else list.AddRange(line.Split(new[] { ';', '|' }, StringSplitOptions.RemoveEmptyEntries));
            }
            foreach (var p in list)
            {
                if (string.IsNullOrWhiteSpace(p)) continue;
                string err = store.AddImage(n, p);
                if (err != null) Say(err, UIKit.Red, 6f); else added++;
            }
            if (added > 0)
            {
                Say(added == 1 ? "Photo added." : $"{added} photos added.", UIKit.Green);
                thumbPage = Mathf.Max(0, (n.images.Count - 1) / ThumbsPerPage);
            }
        }

        Texture2D Thumb(string path)
        {
            if (thumbs.TryGetValue(path, out var t) && t) return t;
            t = null;
            try
            {
                if (File.Exists(path))
                {
                    t = new Texture2D(2, 2, TextureFormat.RGBA32, false) { name = Path.GetFileName(path) };
                    if (!t.LoadImage(File.ReadAllBytes(path))) { Destroy(t); t = null; }
                }
            }
            catch { t = null; }
            thumbs[path] = t;
            return t;
        }

        /// <summary>The model as the camera sees it, centred, without the UI.</summary>
        Texture2D Render(int w, int h)
        {
            var rt = RenderTexture.GetTemporary(w, h, 24, RenderTextureFormat.ARGB32);
            var was = cam.targetTexture;
            cam.ResetProjectionMatrix();
            cam.targetTexture = rt;
            cam.aspect = (float)w / h;
            cam.Render();
            cam.targetTexture = was;
            cam.ResetAspect();
            cam.ResetProjectionMatrix();
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;
            RenderTexture.ReleaseTemporary(rt);
            return tex;
        }

        void Snapshot(bool quiet)
        {
            try
            {
                var tex = Render(1600, 900);
                Directory.CreateDirectory(ModelReviewStore.ShotsDir);
                var n = Note;
                n.snapshot = ModelReviewStore.Safe(n.id) + ".png";
                File.WriteAllBytes(Path.Combine(ModelReviewStore.ShotsDir, n.snapshot), tex.EncodeToPNG());
                Destroy(tex);
                string full = Path.Combine(ModelReviewStore.ShotsDir, n.snapshot);
                if (thumbs.TryGetValue(full, out var old) && old) Destroy(old);
                thumbs.Remove(full);
                store.Save();
                if (!quiet) Say("View captured for the brief.", UIKit.Green);
            }
            catch (Exception e) { Say("Couldn't capture the view: " + e.Message, UIKit.Red, 6f); }
        }

        void DoExport()
        {
            try
            {
                store.Save();
                lastExportDir = store.Export(models, out string zip);
                Say("Brief exported to " + lastExportDir + (zip != null ? " (and .zip)" : ""), UIKit.Green, 20f);
                Debug.Log("[ModelLibrary] Exported the rework brief to " + lastExportDir + (zip != null ? "\nZip: " + zip : ""));
            }
            catch (Exception e)
            {
                Say("Export failed: " + e.Message, UIKit.Red, 10f);
                Debug.LogException(e);
            }
        }

        /// <summary>
        /// Builds every model in turn, checks it built and has something to see, and saves contact sheets of
        /// them all to ModelReview/check/ (for checking the library itself; notes are untouched).
        /// </summary>
        [ContextMenu("Check every model")]
        public void CheckAll() { if (!checking) StartCoroutine(CheckRoutine()); }

        bool checking;
        public string CheckReport { get; private set; }

        System.Collections.IEnumerator CheckRoutine()
        {
            checking = true;
            int start = index;
            const int cols = 5, rows = 4, tw = 384, th = 216;
            var report = new System.Text.StringBuilder();
            var dir = Path.Combine(ModelReviewStore.Root, "check");
            Directory.CreateDirectory(dir);
            Texture2D sheet = null;
            int sheetNo = 0, cell = 0, failures = 0;
            for (int i = 0; i < models.Count; i++)
            {
                index = i; variant = 0;
                Spawn();
                float until = Time.unscaledTime + 1.5f;   // bosses rise and unfold over a second or so
                while (Time.unscaledTime < until) yield return null;
                var b = ModelBounds();
                bool ok = spawnError == null && b != null && b.Value.size.sqrMagnitude > 1e-6f;
                if (!ok) failures++;
                report.AppendLine($"{(ok ? "ok  " : "FAIL")} {i + 1,3} {models[i].id,-28} {(b != null ? b.Value.size.ToString("0.0") : "no renderers")} {spawnError}");
                if (sheet == null) { sheet = new Texture2D(cols * tw, rows * th, TextureFormat.RGB24, false); }
                var shot = Render(tw, th);
                int cx = cell % cols, cy = rows - 1 - cell / cols;
                sheet.SetPixels(cx * tw, cy * th, tw, th, shot.GetPixels());
                Destroy(shot);
                cell++;
                if (cell == cols * rows || i == models.Count - 1)
                {
                    sheet.Apply();
                    File.WriteAllBytes(Path.Combine(dir, $"sheet_{++sheetNo:00}.png"), sheet.EncodeToPNG());
                    Destroy(sheet); sheet = null; cell = 0;
                }
            }
            File.WriteAllText(Path.Combine(dir, "report.txt"), report.ToString());
            CheckReport = $"{models.Count - failures}/{models.Count} built, {sheetNo} sheets in {dir}";
            Debug.Log("[ModelLibrary] Check: " + CheckReport + "\n" + report);
            index = start; variant = 0;
            Spawn();
            checking = false;
        }

        void Say(string text, Color c, float seconds = 4f) { status = text; statusColor = c; statusUntil = Time.unscaledTime + seconds; }

        // ---------- UI ----------

        const int ThumbsPerPage = 8;

        void OnGUI()
        {
            if (models == null || store == null) return;
            GUI.depth = 0;
            Vector2 size = UIKit.Begin();

            // Clicking the view drops focus from the text boxes, so the arrow keys move between models again.
            var ev = Event.current;
            if (ev.type == EventType.MouseDown && !OverUI(ev.mousePosition)) GUIUtility.keyboardControl = 0;

            DrawToolbar(size);
            DrawPanel(size);
            if (showList) DrawList(size);
            DrawPreview(size);
            DrawHelp(size);
        }

        void DrawToolbar(Vector2 size)
        {
            float x = 14f, y = 12f, h = 28f;
            float right = size.x - 470f;
            toolbarRect = new Rect(8f, 6f, right - 8f, h * 3f + 24f);

            if (UIKit.Button(new Rect(x, y, 86f, h), showList ? "HIDE LIST" : "ALL MODELS", showList, 12)) showList = !showList;
            x += 96f;
            for (int i = 0; i < TimeNames.Length; i++)
            {
                if (UIKit.Choice(new Rect(x, y, 74f, h), TimeNames[i], timeOfDay == i, 11)) { timeOfDay = i; ApplyTime(); }
                x += 78f;
            }
            x += 10f;
            for (int i = 0; i < WeatherNames.Length; i++)
            {
                if (UIKit.Choice(new Rect(x, y, 64f, h), WeatherNames[i], weatherIdx == i, 11)) { weatherIdx = i; ApplyWeather(); }
                x += 68f;
            }

            // The three model sets of the game's Graphics setting (keys 1, 2, 3).
            x = 14f; y += h + 6f;
            UIKit.Text(new Rect(x, y, 86f, h), "MODELS", 12, UIKit.Muted, true);
            x += 96f;
            for (int i = 0; i < 3; i++)
            {
                var q = (ModelQuality.Level)i;
                if (UIKit.Choice(new Rect(x, y, 100f, h), $"{i + 1}  {q.ToString().ToUpperInvariant()}", quality == q, 11)) SetQuality(q);
                x += 104f;
            }

            x = 14f; y += h + 6f;
            if (UIKit.Choice(new Rect(x, y, 86f, h), showSea ? "SEA ON" : "SEA OFF", showSea, 11)) showSea = !showSea;
            x += 90f;
            if (UIKit.Choice(new Rect(x, y, 96f, h), calm ? "CALM SEA" : "WAVES", calm, 11)) calm = !calm;
            x += 100f;
            if (UIKit.Choice(new Rect(x, y, 116f, h), allFittings ? "ALL FITTINGS" : "AS SPAWNED", allFittings, 11))
            {
                allFittings = !allFittings;
                if (Current.ship) Spawn();
            }
            x += 120f;
            if (UIKit.Choice(new Rect(x, y, 100f, h), "TURNTABLE", turntable, 11)) turntable = !turntable;
            x += 104f;
            if (UIKit.Button(new Rect(x, y, 70f, h), "FRAME", false, 11)) Frame(false);
            x += 74f;
            if (UIKit.Button(new Rect(x, y, 56f, h), "HELP", showHelp, 11)) showHelp = !showHelp;
        }

        void DrawPanel(Vector2 size)
        {
            float w = 450f;
            panelRect = new Rect(size.x - w - 10f, 10f, w, size.y - 20f);
            UIKit.Panel(panelRect);
            var r = panelRect;
            float x = r.x + 18f, cw = r.width - 36f, y = r.y + 14f;
            var e = Current;
            var n = Note;

            // Progress through the library.
            int done = 0, perfect = 0, rework = 0;
            foreach (var m in models)
                if (store.TryGet(m.id, out var mn))
                {
                    if (mn.Verdict == Verdict.Perfect) { done++; perfect++; }
                    else if (mn.Verdict == Verdict.NeedsRework) { done++; rework++; }
                }
            UIKit.Text(new Rect(x, y, cw, 18f), "MODEL LIBRARY", 13, UIKit.Muted, true);
            UIKit.Text(new Rect(x, y, cw, 18f), $"{index + 1} / {models.Count}", 13, UIKit.Muted, true, TextAnchor.MiddleRight);
            y += 22f;
            UIKit.Bar(new Rect(x, y, cw, 8f), models.Count > 0 ? done / (float)models.Count : 0f, UIKit.Gold);
            y += 12f;
            UIKit.Text(new Rect(x, y, cw, 16f), $"{done} reviewed   ·   {perfect} perfect   ·   {rework} to rework   ·   {models.Count - done} to go", 11, UIKit.Muted);
            y += 24f;

            // The model.
            UIKit.Text(new Rect(x, y, cw, 26f), e.name, 20, UIKit.Gold, true);
            y += 28f;
            UIKit.Text(new Rect(x, y, cw, 16f), e.category.ToUpperInvariant(), 11, UIKit.Sea, true);
            y += 18f;
            float sh = Mathf.Min(48f, UIKit.TextHeight(e.source, 11, cw) + 2f);
            UIKit.Text(new Rect(x, y, cw, sh), e.source, 11, UIKit.Muted, false, TextAnchor.UpperLeft, true);
            y += sh + 6f;
            if (spawnError != null)
            {
                float eh = Mathf.Min(44f, UIKit.TextHeight(spawnError, 11, cw) + 2f);
                UIKit.Text(new Rect(x, y, cw, eh), "Couldn't build: " + spawnError, 11, UIKit.Red, false, TextAnchor.UpperLeft, true);
                y += eh + 4f;
            }

            if (e.variants != null)
            {
                float vw = (cw - 4f * (e.variants.Length - 1)) / e.variants.Length;
                for (int i = 0; i < e.variants.Length; i++)
                    if (UIKit.Choice(new Rect(x + i * (vw + 4f), y, vw, 26f), e.variants[i].ToUpperInvariant(), variant == i, 11) && variant != i) { variant = i; Spawn(); }
                y += 34f;
            }

            // Verdict.
            float half = (cw - 8f) * 0.5f;
            var perfectR = new Rect(x, y, half, 36f);
            var reworkR = new Rect(x + half + 8f, y, half, 36f);
            if (UIKit.Button(perfectR, "PERFECT", n.Verdict == Verdict.Perfect, 15)) SetVerdict(n, Verdict.Perfect);
            if (UIKit.Button(reworkR, "NEEDS REWORK", n.Verdict == Verdict.NeedsRework, 15)) SetVerdict(n, Verdict.NeedsRework);
            if (n.Verdict == Verdict.Perfect) UIKit.Outline(Grow(perfectR, 3f), UIKit.Green, 2.5f, 10f);
            if (n.Verdict == Verdict.NeedsRework) UIKit.Outline(Grow(reworkR, 3f), UIKit.Red, 2.5f, 10f);
            y += 46f;

            // Notes.
            // Everything under the two boxes (labels, photos, add row, capture row, the pinned buttons) needs about
            // 400 px; the boxes share what's left.
            float thumbH = (cw - 18f) / 4f * 0.68f;
            float areaH = Mathf.Clamp((r.yMax - y - 252f - 2f * (thumbH + 6f)) * 0.5f, 40f, 140f);
            UIKit.Text(new Rect(x, y, cw, 16f), "WHAT'S BAD ABOUT IT", 11, UIKit.Muted, true);
            y += 18f;
            string bad = Area(new Rect(x, y, cw, areaH), n.bad, "ModelLibrary.Bad");
            if (bad != n.bad) { n.bad = bad; Edited(n); }
            y += areaH + 8f;
            UIKit.Text(new Rect(x, y, cw, 16f), "WHAT COULD BE DONE BETTER", 11, UIKit.Muted, true);
            y += 18f;
            string better = Area(new Rect(x, y, cw, areaH), n.better, "ModelLibrary.Better");
            if (better != n.better) { n.better = better; Edited(n); }
            y += areaH + 10f;

            // Reference photos.
            UIKit.Text(new Rect(x, y, cw, 16f), $"REFERENCE PHOTOS ({n.images.Count})", 11, UIKit.Muted, true);
            int pages = Mathf.Max(1, (n.images.Count + ThumbsPerPage - 1) / ThumbsPerPage);
            thumbPage = Mathf.Clamp(thumbPage, 0, pages - 1);
            if (pages > 1)
            {
                if (UIKit.Button(new Rect(x + cw - 92f, y - 3f, 28f, 20f), "<", false, 11)) thumbPage = Mathf.Max(0, thumbPage - 1);
                UIKit.Text(new Rect(x + cw - 64f, y - 3f, 36f, 20f), $"{thumbPage + 1}/{pages}", 11, UIKit.Muted, false, TextAnchor.MiddleCenter);
                if (UIKit.Button(new Rect(x + cw - 28f, y - 3f, 28f, 20f), ">", false, 11)) thumbPage = Mathf.Min(pages - 1, thumbPage + 1);
            }
            y += 20f;
            const int perRow = 4;
            float tw = (cw - 6f * (perRow - 1)) / perRow, th = tw * 0.68f;
            string remove = null;
            for (int i = 0; i < ThumbsPerPage; i++)
            {
                int k = thumbPage * ThumbsPerPage + i;
                var tr = new Rect(x + (i % perRow) * (tw + 6f), y + (i / perRow) * (th + 6f), tw, th);
                if (k >= n.images.Count)
                {
                    UIKit.Box(tr, new Color(0f, 0f, 0f, 0.22f), 5f);
                    continue;
                }
                string path = ModelReviewStore.ImagePath(n, n.images[k]);
                var tex = Thumb(path);
                UIKit.Box(tr, new Color(0f, 0f, 0f, 0.5f), 5f);
                if (tex) GUI.DrawTexture(tr, tex, ScaleMode.ScaleAndCrop);
                else UIKit.Text(tr, "missing", 10, UIKit.Red, false, TextAnchor.MiddleCenter);
                UIKit.Outline(tr, UIKit.WithAlpha(UIKit.Edge, 0.6f), 1f, 5f);
                var xr = new Rect(tr.xMax - 20f, tr.y + 2f, 18f, 18f);
                UIKit.Box(xr, new Color(0.3f, 0.04f, 0.05f, 0.9f), 9f);
                UIKit.Text(xr, "x", 12, UIKit.Cream, true, TextAnchor.MiddleCenter);
                if (GUI.Button(xr, GUIContent.none, GUIStyle.none)) remove = n.images[k];
                else if (GUI.Button(tr, GUIContent.none, GUIStyle.none) && tex) preview = path;
            }
            if (remove != null)
            {
                string full = ModelReviewStore.ImagePath(n, remove);
                if (thumbs.TryGetValue(full, out var t) && t) Destroy(t);
                thumbs.Remove(full);
                if (preview == full) preview = null;
                store.RemoveImage(n, remove);
                Say("Photo removed.", UIKit.Muted);
            }
            y += 2f * (th + 6f) + 2f;

            float px = x;
            if (Application.isEditor || NativeFileDialog.Available)
            {
                if (UIKit.Button(new Rect(x, y, 140f, 28f), "ADD PHOTO...", false, 12)) pickImage = true;
                px = x + 148f;
            }
            pastePath = Field(new Rect(px, y, x + cw - 62f - px, 28f), pastePath, "ModelLibrary.Paste", "or paste a path");
            if (UIKit.Button(new Rect(x + cw - 56f, y, 56f, 28f), "ADD", false, 12) && !string.IsNullOrWhiteSpace(pastePath)) { AddImages(pastePath); pastePath = ""; }
            y += 36f;

            // Capture and the model's own picture.
            if (UIKit.Button(new Rect(x, y, 140f, 26f), "CAPTURE VIEW", false, 11)) snapshotWanted = true;
            string shot = string.IsNullOrEmpty(n.snapshot) ? null : Path.Combine(ModelReviewStore.ShotsDir, n.snapshot);
            UIKit.Text(new Rect(x + 148f, y, cw - 148f, 26f), shot != null && File.Exists(shot) ? "view captured for the brief" : "captured when you pick a verdict", 11, UIKit.Muted);
            y += 34f;

            // Navigation and export, pinned to the bottom.
            float by = r.yMax - 92f;
            if (UIKit.Button(new Rect(x, by, 120f, 36f), "< PREV", false, 14)) Go(index - 1);
            bool reviewed = n.Verdict != Verdict.None;
            if (UIKit.Button(new Rect(x + cw - 120f, by, 120f, 36f), "NEXT >", reviewed, 14)) Go(index + 1);
            int next = NextUnreviewed();
            if (next >= 0 && UIKit.Button(new Rect(x + 128f, by, cw - 256f, 36f), "NEXT UNREVIEWED", false, 12)) Go(next);
            by += 44f;
            if (lastExportDir != null)
            {
                if (UIKit.Button(new Rect(x, by, cw * 0.62f - 4f, 36f), "EXPORT BRIEF", true, 15)) exportWanted = true;
                if (UIKit.Button(new Rect(x + cw * 0.62f + 4f, by, cw * 0.38f - 4f, 36f), "OPEN FOLDER", false, 12))
                {
#if UNITY_EDITOR
                    UnityEditor.EditorUtility.RevealInFinder(lastExportDir);
#else
                    NativeFileDialog.OpenFolder(lastExportDir);
#endif
                }
            }
            else if (UIKit.Button(new Rect(x, by, cw, 36f), "EXPORT BRIEF", true, 15)) exportWanted = true;

            if (status != null && Time.unscaledTime < statusUntil)
            {
                float sw = UIKit.TextHeight(status, 12, cw);
                var sr = new Rect(x - 8f, r.yMax - 100f - sw - 12f, cw + 16f, sw + 10f);
                UIKit.Box(sr, new Color(0.05f, 0.02f, 0.02f, 0.92f), 6f);
                UIKit.Text(new Rect(sr.x + 8f, sr.y + 5f, cw, sw), status, 12, statusColor, false, TextAnchor.UpperLeft, true);
            }
        }

        int NextUnreviewed()
        {
            for (int i = 1; i < models.Count; i++)
            {
                int k = (index + i) % models.Count;
                if (!store.TryGet(models[k].id, out var n) || n.Verdict == Verdict.None) return k;
            }
            return -1;
        }

        void DrawList(Vector2 size)
        {
            float top = toolbarRect.yMax + 6f;
            listRect = new Rect(10f, top, 340f, size.y - top - 10f);
            UIKit.Panel(listRect);
            const float row = 24f;
            // Rows: category headings plus one per model.
            var rows = new List<(string head, int model)>();
            string cat = null;
            for (int i = 0; i < models.Count; i++)
            {
                if (models[i].category != cat) { cat = models[i].category; rows.Add((cat, -1)); }
                rows.Add((null, i));
            }
            float viewH = listRect.height - 24f;
            float contentH = rows.Count * row;
            var ev = Event.current;
            if (ev.type == EventType.ScrollWheel && listRect.Contains(ev.mousePosition)) { listScroll += ev.delta.y * 20f; ev.Use(); }
            listScroll = Mathf.Clamp(listScroll, 0f, Mathf.Max(0f, contentH - viewH));

            float x = listRect.x + 14f, w = listRect.width - 28f, y0 = listRect.y + 12f;
            for (int i = 0; i < rows.Count; i++)
            {
                float y = y0 + i * row - listScroll;
                if (y < y0 - 1f || y + row > y0 + viewH + 1f) continue;
                var (head, m) = rows[i];
                var rr = new Rect(x, y, w, row - 2f);
                if (head != null) { UIKit.Text(new Rect(x, y + 4f, w, row - 4f), head.ToUpperInvariant(), 11, UIKit.Sea, true); continue; }
                bool cur = m == index;
                bool hover = rr.Contains(ev.mousePosition);
                if (cur) UIKit.Box(rr, new Color(0.5f, 0.09f, 0.1f, 0.75f), 4f);
                else if (hover) UIKit.Box(rr, new Color(1f, 1f, 1f, 0.06f), 4f);
                Color dot = new Color(1f, 1f, 1f, 0.18f);
                if (store.TryGet(models[m].id, out var n))
                    dot = n.Verdict == Verdict.Perfect ? UIKit.Green : n.Verdict == Verdict.NeedsRework ? UIKit.Red : n.HasContent ? UIKit.Gold : dot;
                UIKit.Box(new Rect(x + 6f, y + row * 0.5f - 5f, 9f, 9f), dot, 4.5f);
                UIKit.Text(new Rect(x + 22f, y, w - 24f, row - 2f), UIKit.Fit(models[m].name, 12, w - 26f), 12, cur ? UIKit.Gold : UIKit.Cream);
                if (GUI.Button(rr, GUIContent.none, GUIStyle.none) && m != index) Go(m);
            }
            // Scroll position.
            if (contentH > viewH)
            {
                float th = Mathf.Max(30f, viewH * viewH / contentH);
                float ty = y0 + (viewH - th) * (listScroll / (contentH - viewH));
                UIKit.Box(new Rect(listRect.xMax - 9f, ty, 4f, th), UIKit.WithAlpha(UIKit.Edge, 0.6f), 2f);
            }
        }

        void DrawPreview(Vector2 size)
        {
            if (preview == null) { previewRect = default; return; }
            var tex = Thumb(preview);
            if (!tex) { preview = null; return; }
            float maxW = panelRect.x - 40f, maxH = size.y - toolbarRect.yMax - 40f;
            float s = Mathf.Min(maxW / tex.width, maxH / tex.height);
            float w = tex.width * s, h = tex.height * s;
            previewRect = new Rect((panelRect.x - w) * 0.5f, toolbarRect.yMax + (size.y - toolbarRect.yMax - h) * 0.5f, w, h);
            UIKit.Box(Grow(previewRect, 6f), new Color(0.04f, 0.015f, 0.02f, 0.95f), 8f);
            GUI.DrawTexture(previewRect, tex, ScaleMode.ScaleToFit);
            UIKit.Text(new Rect(previewRect.x, previewRect.yMax + 6f, w, 18f), "Click or press Esc to close", 11, UIKit.Muted, false, TextAnchor.MiddleCenter);
            if (GUI.Button(previewRect, GUIContent.none, GUIStyle.none)) preview = null;
        }

        void DrawHelp(Vector2 size)
        {
            if (!showHelp || preview != null) return;
            float x = showList ? listRect.xMax + 12f : 14f;
            var r = new Rect(x, size.y - 34f, panelRect.x - x - 14f, 22f);
            UIKit.Text(r, "Drag: orbit   ·   Right/middle drag or Shift+drag: pan   ·   Wheel: zoom   ·   F: frame   ·   T: turntable   ·   L: list   ·   Left/Right: previous/next",
                11, UIKit.Cream);
        }

        static Rect Grow(Rect r, float by) => new Rect(r.x - by, r.y - by, r.width + by * 2f, r.height + by * 2f);

        /// <summary>A multi-line text box, drawn at screen resolution so the typing stays crisp.</summary>
        string Area(Rect r, string value, string name)
        {
            if (areaStyle == null)
            {
                areaStyle = new GUIStyle(GUI.skin.textArea) { wordWrap = true, richText = false };
                areaStyle.normal.background = areaStyle.focused.background = areaStyle.hover.background = areaStyle.active.background = null;
                areaStyle.onNormal.background = areaStyle.onFocused.background = null;
                UIKit.SetColor(areaStyle, UIKit.Cream);
            }
            bool focused = GUI.GetNameOfFocusedControl() == name;
            UIKit.Box(r, new Color(0f, 0f, 0f, focused ? 0.55f : 0.4f), 6f);
            UIKit.Outline(r, focused ? UIKit.Gold : UIKit.WithAlpha(UIKit.Edge, 0.5f), focused ? 1.5f : 1f, 6f);
            float k = UIKit.Scale;
            int pad = Mathf.RoundToInt(8f * k);
            areaStyle.fontSize = Mathf.Max(1, Mathf.RoundToInt(13f * k));
            areaStyle.padding = new RectOffset(pad, pad, pad, pad);
            var m = GUI.matrix;
            GUI.matrix = m * Matrix4x4.Scale(new Vector3(1f / k, 1f / k, 1f));
            GUI.SetNextControlName(name);
            string result = GUI.TextArea(new Rect(r.x * k, r.y * k, r.width * k, r.height * k), value ?? "", 4000, areaStyle);
            GUI.matrix = m;
            return result;
        }

        string Field(Rect r, string value, string name, string hint)
        {
            if (fieldStyle == null)
            {
                fieldStyle = UIKit.Style(12, false, TextAnchor.MiddleLeft);
                UIKit.SetColor(fieldStyle, UIKit.Cream);
            }
            bool focused = GUI.GetNameOfFocusedControl() == name;
            UIKit.Box(r, new Color(0f, 0f, 0f, 0.45f), 6f);
            UIKit.Outline(r, focused ? UIKit.Gold : UIKit.WithAlpha(UIKit.Edge, 0.5f), 1f, 6f);
            if (string.IsNullOrEmpty(value) && !focused) UIKit.Text(new Rect(r.x + 8f, r.y, r.width - 10f, r.height), hint, 11, UIKit.WithAlpha(UIKit.Muted, 0.7f));
            float k = UIKit.Scale;
            int pad = Mathf.RoundToInt(8f * k);
            fieldStyle.fontSize = Mathf.Max(1, Mathf.RoundToInt(12f * k));
            fieldStyle.padding = new RectOffset(pad, pad, 0, 0);
            var m = GUI.matrix;
            GUI.matrix = m * Matrix4x4.Scale(new Vector3(1f / k, 1f / k, 1f));
            GUI.SetNextControlName(name);
            string result = GUI.TextField(new Rect(r.x * k, r.y * k, r.width * k, r.height * k), value ?? "", 2000, fieldStyle);
            GUI.matrix = m;
            return result;
        }
    }
}
