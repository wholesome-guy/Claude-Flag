using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;

namespace Naval.ModelReview
{
    public enum Verdict { None, Perfect, NeedsRework }

    [Serializable]
    public class ModelNote
    {
        public string id;
        public string name;
        public string verdict = "";   // "", "Perfect", "NeedsRework" (a string so the JSON reads well)
        public string bad = "";
        public string better = "";
        /// <summary>Reference photos, as file names under images/&lt;id&gt;/.</summary>
        public List<string> images = new();
        /// <summary>A capture of the model as the library showed it (file name under shots/), or empty.</summary>
        public string snapshot = "";
        public string updated = "";

        public Verdict Verdict
        {
            get => verdict == "Perfect" ? Verdict.Perfect : verdict == "NeedsRework" ? Verdict.NeedsRework : Verdict.None;
            set => verdict = value == Verdict.None ? "" : value.ToString();
        }

        public bool HasContent => Verdict != Verdict.None || !string.IsNullOrWhiteSpace(bad) || !string.IsNullOrWhiteSpace(better) || images.Count > 0;
    }

    [Serializable]
    class NoteFile
    {
        public int version = 1;
        public List<ModelNote> models = new();
    }

    /// <summary>
    /// The library's notes: one JSON file plus copies of the reference photos, in ModelReview/ next to the
    /// project's Assets folder (outside Assets, so Unity never imports the photos). Saved on every change.
    /// </summary>
    public class ModelReviewStore
    {
        public static string Root
        {
            get
            {
#if UNITY_EDITOR
                return Path.GetFullPath(Path.Combine(Application.dataPath, "..", "ModelReview"));
#else
                // The standalone build (Naval > Model Library > Build Standalone) writes review_root.txt next to
                // its exe, naming the project's own ModelReview folder, so the editor and the build share one set
                // of notes. Without it (the build copied elsewhere), notes go in ModelReview next to the exe.
                string exeDir = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
                try
                {
                    string pointer = Path.Combine(exeDir, "review_root.txt");
                    if (File.Exists(pointer))
                    {
                        string dir = File.ReadAllText(pointer).Trim();
                        if (dir.Length > 0 && Directory.Exists(Path.GetDirectoryName(dir) ?? "")) return dir;
                    }
                }
                catch { }
                return Path.Combine(exeDir, "ModelReview");
#endif
            }
        }

        public static string NotesPath => Path.Combine(Root, "notes.json");
        public static string ImagesDir => Path.Combine(Root, "images");
        public static string ShotsDir => Path.Combine(Root, "shots");
        public static string ExportDir => Path.Combine(Root, "Export");

        readonly Dictionary<string, ModelNote> notes = new();
        public string LastError { get; private set; }

        public void Load()
        {
            notes.Clear();
            LastError = null;
            try
            {
                if (!File.Exists(NotesPath)) return;
                var file = JsonUtility.FromJson<NoteFile>(File.ReadAllText(NotesPath));
                if (file?.models == null) return;
                foreach (var n in file.models) if (n != null && !string.IsNullOrEmpty(n.id)) { n.images ??= new List<string>(); notes[n.id] = n; }
            }
            catch (Exception e)
            {
                // Never overwrite a notes file we couldn't read: keep a copy aside first.
                LastError = "Couldn't read notes.json: " + e.Message;
                try { File.Copy(NotesPath, NotesPath + ".unreadable-" + DateTime.Now.ToString("yyyyMMdd-HHmmss"), true); } catch { }
                Debug.LogError("[ModelLibrary] " + LastError);
            }
        }

        public ModelNote Get(ModelEntry e)
        {
            if (!notes.TryGetValue(e.id, out var n)) { n = new ModelNote { id = e.id, name = e.name }; notes[e.id] = n; }
            n.name = e.name;
            return n;
        }

        public bool TryGet(string id, out ModelNote n) => notes.TryGetValue(id, out n);

        public void Save()
        {
            try
            {
                Directory.CreateDirectory(Root);
                var file = new NoteFile { models = notes.Values.Where(n => n.HasContent || !string.IsNullOrEmpty(n.snapshot)).OrderBy(n => n.id).ToList() };
                string tmp = NotesPath + ".tmp";
                File.WriteAllText(tmp, JsonUtility.ToJson(file, true), Encoding.UTF8);
                if (File.Exists(NotesPath)) File.Replace(tmp, NotesPath, null);
                else File.Move(tmp, NotesPath);
                LastError = null;
            }
            catch (Exception e)
            {
                LastError = "Couldn't save notes: " + e.Message;
                Debug.LogError("[ModelLibrary] " + LastError);
            }
        }

        public static string ImagePath(ModelNote n, string file) => Path.Combine(ImagesDir, Safe(n.id), file);

        /// <summary>Copies a JPG or PNG into the notes folder and adds it to the model. Returns an error, or null.</summary>
        public string AddImage(ModelNote n, string source)
        {
            source = source?.Trim().Trim('"');
            if (string.IsNullOrEmpty(source)) return "No file given.";
            if (!File.Exists(source)) return "File not found: " + source;
            string ext = Path.GetExtension(source).ToLowerInvariant();
            if (ext != ".png" && ext != ".jpg" && ext != ".jpeg") return "Only JPG and PNG images: " + Path.GetFileName(source);
            try
            {
                string dir = Path.Combine(ImagesDir, Safe(n.id));
                Directory.CreateDirectory(dir);
                string name = Safe(Path.GetFileNameWithoutExtension(source));
                string file = name + ext;
                for (int i = 2; File.Exists(Path.Combine(dir, file)); i++) file = $"{name}_{i}{ext}";
                File.Copy(source, Path.Combine(dir, file));
                n.images.Add(file);
                Touch(n);
                Save();
                return null;
            }
            catch (Exception e) { return "Couldn't copy the image: " + e.Message; }
        }

        public void RemoveImage(ModelNote n, string file)
        {
            n.images.Remove(file);
            try { var p = ImagePath(n, file); if (File.Exists(p)) File.Delete(p); } catch { }
            Touch(n);
            Save();
        }

        public static void Touch(ModelNote n) => n.updated = DateTime.Now.ToString("yyyy-MM-dd HH:mm");

        public static string Safe(string s)
        {
            var sb = new StringBuilder();
            foreach (char c in s ?? "") sb.Append(char.IsLetterOrDigit(c) || c == '-' || c == '_' || c == '.' ? c : '_');
            return sb.Length > 0 ? sb.ToString() : "_";
        }

        // ---------- export ----------

        [Serializable] class ExportModel
        {
            public string id, name, category, assetPath, verdict, whatIsBad, whatCouldBeBetter, snapshot;
            public List<string> referenceImages = new();
        }
        [Serializable] class ExportFile
        {
            public string title, exported, project, howToUse;
            public int total, perfect, needsRework, notReviewed;
            public List<ExportModel> models = new();
            public List<string> notReviewedModels = new();
        }

        /// <summary>
        /// Writes the rework brief: brief.md and brief.json, the reference photos under images/&lt;id&gt;/ and the
        /// library's captures under shots/, into a new dated folder, then zips that folder beside it.
        /// Returns the folder path.
        /// </summary>
        public string Export(IReadOnlyList<ModelEntry> catalogue, out string zipPath)
        {
            string stamp = DateTime.Now.ToString("yyyy-MM-dd_HHmm");
            string dir = Path.Combine(ExportDir, "ModelReworkBrief_" + stamp);
            for (int i = 2; Directory.Exists(dir); i++) dir = Path.Combine(ExportDir, $"ModelReworkBrief_{stamp}_{i}");
            Directory.CreateDirectory(dir);

            var data = new ExportFile
            {
                title = "Jackdaw model rework brief",
                exported = DateTime.Now.ToString("yyyy-MM-dd HH:mm"),
                project = Path.GetFullPath(Path.Combine(Application.dataPath, "..")),
                howToUse = "One entry per model reviewed in the in-editor Model Library (Naval > Model Library). assetPath is the file or the script that builds the model. Image paths are relative to this folder.",
                total = catalogue.Count,
            };

            foreach (var e in catalogue)
            {
                if (!notes.TryGetValue(e.id, out var n) || !n.HasContent) { data.notReviewedModels.Add($"{e.name} [{e.category}]"); continue; }
                var m = new ExportModel
                {
                    id = e.id, name = e.name, category = e.category, assetPath = e.source,
                    verdict = n.Verdict == Verdict.Perfect ? "Perfect" : n.Verdict == Verdict.NeedsRework ? "Needs rework" : "No verdict",
                    whatIsBad = n.bad?.Trim() ?? "", whatCouldBeBetter = n.better?.Trim() ?? "", snapshot = "",
                };
                foreach (var img in n.images)
                {
                    string src = ImagePath(n, img);
                    if (!File.Exists(src)) continue;
                    string rel = $"images/{Safe(e.id)}/{img}";
                    Directory.CreateDirectory(Path.Combine(dir, "images", Safe(e.id)));
                    File.Copy(src, Path.Combine(dir, rel), true);
                    m.referenceImages.Add(rel);
                }
                if (!string.IsNullOrEmpty(n.snapshot) && File.Exists(Path.Combine(ShotsDir, n.snapshot)))
                {
                    Directory.CreateDirectory(Path.Combine(dir, "shots"));
                    File.Copy(Path.Combine(ShotsDir, n.snapshot), Path.Combine(dir, "shots", n.snapshot), true);
                    m.snapshot = "shots/" + n.snapshot;
                }
                if (n.Verdict == Verdict.Perfect) data.perfect++;
                else if (n.Verdict == Verdict.NeedsRework) data.needsRework++;
                data.models.Add(m);
            }
            data.notReviewed = data.notReviewedModels.Count;
            // Rework first: that's the brief's work list.
            data.models = data.models.OrderBy(m => m.verdict == "Needs rework" ? 0 : m.verdict == "No verdict" ? 1 : 2).ToList();

            File.WriteAllText(Path.Combine(dir, "brief.json"), JsonUtility.ToJson(data, true), Encoding.UTF8);
            File.WriteAllText(Path.Combine(dir, "brief.md"), Markdown(data), Encoding.UTF8);

            zipPath = dir + ".zip";
            try
            {
                if (File.Exists(zipPath)) File.Delete(zipPath);
                System.IO.Compression.ZipFile.CreateFromDirectory(dir, zipPath);
            }
            catch (Exception ex) { Debug.LogWarning("[ModelLibrary] Zip failed (the folder is complete): " + ex.Message); zipPath = null; }
            return dir;
        }

        static string Markdown(ExportFile d)
        {
            var sb = new StringBuilder();
            sb.AppendLine("# " + d.title);
            sb.AppendLine();
            sb.AppendLine($"Exported {d.exported} from the Model Library. {d.total} models in the game: **{d.needsRework} to rework**, {d.perfect} perfect, {d.notReviewed} not reviewed.");
            sb.AppendLine();
            sb.AppendLine("Each model below was viewed in the game's own lighting, materials and post-processing. `Asset` is the file, or the script that builds the model in code. Reference photos and the library's capture of the model are in this folder (paths are relative).");
            sb.AppendLine();
            void Section(string title, IEnumerable<ExportModel> ms)
            {
                var list = ms.ToList();
                if (list.Count == 0) return;
                sb.AppendLine("## " + title);
                sb.AppendLine();
                foreach (var m in list)
                {
                    sb.AppendLine($"### {m.name}");
                    sb.AppendLine();
                    sb.AppendLine($"- **Verdict:** {m.verdict}");
                    sb.AppendLine($"- **Category:** {m.category}");
                    sb.AppendLine($"- **Asset:** `{m.assetPath}`");
                    sb.AppendLine($"- **Id:** `{m.id}`");
                    sb.AppendLine();
                    if (!string.IsNullOrEmpty(m.whatIsBad)) { sb.AppendLine("**What's bad about it**"); sb.AppendLine(); sb.AppendLine(Quote(m.whatIsBad)); sb.AppendLine(); }
                    if (!string.IsNullOrEmpty(m.whatCouldBeBetter)) { sb.AppendLine("**What could be done better**"); sb.AppendLine(); sb.AppendLine(Quote(m.whatCouldBeBetter)); sb.AppendLine(); }
                    if (!string.IsNullOrEmpty(m.snapshot)) { sb.AppendLine("**As it looks now**"); sb.AppendLine(); sb.AppendLine($"![{m.name} now]({m.snapshot})"); sb.AppendLine(); }
                    if (m.referenceImages.Count > 0)
                    {
                        sb.AppendLine("**Reference photos**");
                        sb.AppendLine();
                        foreach (var r in m.referenceImages) sb.AppendLine($"![reference]({r})");
                        sb.AppendLine();
                    }
                }
            }
            Section("Needs rework", d.models.Where(m => m.verdict == "Needs rework"));
            Section("Notes without a verdict", d.models.Where(m => m.verdict == "No verdict"));
            Section("Perfect", d.models.Where(m => m.verdict == "Perfect"));
            if (d.notReviewedModels.Count > 0)
            {
                sb.AppendLine("## Not reviewed");
                sb.AppendLine();
                foreach (var n in d.notReviewedModels) sb.AppendLine("- " + n);
                sb.AppendLine();
            }
            return sb.ToString();
        }

        static string Quote(string s) => string.Join("\n", s.Replace("\r", "").Split('\n').Select(l => "> " + l));
    }
}
