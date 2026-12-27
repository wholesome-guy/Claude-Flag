using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;

namespace Naval.ModelReview
{
    /// <summary>
    /// The Windows "Open" dialog for the model library's standalone build, where the editor's file panel
    /// doesn't exist. Returns the picked files, newline-separated, or null if cancelled or not on Windows.
    /// </summary>
    public static class NativeFileDialog
    {
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct OpenFileName
        {
            public int lStructSize;
            public IntPtr hwndOwner;
            public IntPtr hInstance;
            public string lpstrFilter;
            public IntPtr lpstrCustomFilter;
            public int nMaxCustFilter;
            public int nFilterIndex;
            public IntPtr lpstrFile;
            public int nMaxFile;
            public IntPtr lpstrFileTitle;
            public int nMaxFileTitle;
            public string lpstrInitialDir;
            public string lpstrTitle;
            public int Flags;
            public short nFileOffset;
            public short nFileExtension;
            public string lpstrDefExt;
            public IntPtr lCustData;
            public IntPtr lpfnHook;
            public IntPtr lpTemplateName;
            public IntPtr pvReserved;
            public int dwReserved;
            public int FlagsEx;
        }

        [DllImport("comdlg32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern bool GetOpenFileNameW(ref OpenFileName ofn);

        [DllImport("user32.dll")]
        static extern IntPtr GetActiveWindow();

        const int OFN_EXPLORER = 0x00080000, OFN_FILEMUSTEXIST = 0x00001000, OFN_PATHMUSTEXIST = 0x00000800,
                  OFN_ALLOWMULTISELECT = 0x00000200, OFN_NOCHANGEDIR = 0x00000008;
#endif

        public static bool Available =>
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            true;
#else
            false;
#endif

        public static string PickImages(string title, string initialDir)
        {
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            const int chars = 32768;
            IntPtr buffer = Marshal.AllocHGlobal(chars * 2);
            try
            {
                Marshal.WriteInt16(buffer, 0);
                var ofn = new OpenFileName
                {
                    lStructSize = Marshal.SizeOf<OpenFileName>(),
                    hwndOwner = GetActiveWindow(),
                    lpstrFilter = "Images (*.png, *.jpg)\0*.png;*.jpg;*.jpeg\0\0",
                    nFilterIndex = 1,
                    lpstrFile = buffer,
                    nMaxFile = chars,
                    lpstrInitialDir = initialDir,
                    lpstrTitle = title,
                    Flags = OFN_EXPLORER | OFN_FILEMUSTEXIST | OFN_PATHMUSTEXIST | OFN_ALLOWMULTISELECT | OFN_NOCHANGEDIR,
                };
                if (!GetOpenFileNameW(ref ofn)) return null;

                // One file: "C:\dir\a.png\0\0". Several: "C:\dir\0a.png\0b.png\0\0".
                var parts = new List<string>();
                int offset = 0;
                while (true)
                {
                    string s = Marshal.PtrToStringUni(buffer + offset * 2);
                    if (string.IsNullOrEmpty(s)) break;
                    parts.Add(s);
                    offset += s.Length + 1;
                }
                if (parts.Count == 0) return null;
                if (parts.Count == 1) return parts[0];
                var files = new List<string>();
                for (int i = 1; i < parts.Count; i++) files.Add(Path.Combine(parts[0], parts[i]));
                return string.Join("\n", files);
            }
            finally { Marshal.FreeHGlobal(buffer); }
#else
            return null;
#endif
        }

        /// <summary>Opens a folder in Explorer (standalone build only; the editor uses RevealInFinder).</summary>
        public static void OpenFolder(string path)
        {
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            try { System.Diagnostics.Process.Start("explorer.exe", "\"" + path + "\""); } catch { }
#endif
        }
    }
}
