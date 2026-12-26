using System;
using System.Runtime.InteropServices;
using UnityEngine;

namespace Naval
{
    /// <summary>
    /// The game was renamed from "Claude Flag" to "Jackdaw". On Windows, PlayerPrefs live in a registry key
    /// named after the product, so after the rename the trinkets, name, voice and settings saved under the old
    /// name would seem to vanish. Before anything reads PlayerPrefs, copy every value from the old key into the
    /// new one, once. The old key is left untouched, so nothing is ever lost.
    /// </summary>
    static class SaveMigration
    {
        const string OldProduct = "Claude Flag";
        const string Marker = "PirateRun.MigratedFromClaudeFlag";

#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        static readonly UIntPtr HKCU = new UIntPtr(0x80000001u);
        const int KEY_READ = 0x20019, KEY_ALL = 0xF003F;

        [DllImport("advapi32.dll", CharSet = CharSet.Unicode)]
        static extern int RegOpenKeyEx(UIntPtr hKey, string subKey, int options, int sam, out UIntPtr result);
        [DllImport("advapi32.dll", CharSet = CharSet.Unicode)]
        static extern int RegCreateKeyEx(UIntPtr hKey, string subKey, int reserved, string cls, int options, int sam,
            IntPtr security, out UIntPtr result, out int disposition);
        [DllImport("advapi32.dll", CharSet = CharSet.Unicode)]
        static extern int RegCopyTree(UIntPtr src, string subKey, UIntPtr dest);
        [DllImport("advapi32.dll", CharSet = CharSet.Unicode)]
        static extern int RegQueryValueEx(UIntPtr hKey, string name, IntPtr reserved, out int type, IntPtr data, ref int size);
        [DllImport("advapi32.dll", CharSet = CharSet.Unicode)]
        static extern int RegSetValueEx(UIntPtr hKey, string name, int reserved, int type, byte[] data, int size);
        [DllImport("advapi32.dll")]
        static extern int RegCloseKey(UIntPtr hKey);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Run()
        {
            try
            {
                string company = Application.companyName, product = Application.productName;
                if (product == OldProduct) return;
                string root = Application.isEditor ? @"Software\Unity\UnityEditor\" : @"Software\";
                string oldPath = root + company + "\\" + OldProduct, newPath = root + company + "\\" + product;

                if (RegOpenKeyEx(HKCU, oldPath, 0, KEY_READ, out var src) != 0) return;   // nothing saved under the old name
                if (RegCreateKeyEx(HKCU, newPath, 0, null, 0, KEY_ALL, IntPtr.Zero, out var dst, out _) == 0)
                {
                    int type, size = 0;
                    if (RegQueryValueEx(dst, Marker, IntPtr.Zero, out type, IntPtr.Zero, ref size) != 0)
                    {
                        if (RegCopyTree(src, null, dst) == 0)
                            RegSetValueEx(dst, Marker, 0, 4 /* REG_DWORD */, new byte[] { 1, 0, 0, 0 }, 4);
                        else Debug.LogWarning("[SaveMigration] couldn't copy the old save");
                    }
                    RegCloseKey(dst);
                }
                RegCloseKey(src);
            }
            catch (Exception e) { Debug.LogWarning("[SaveMigration] " + e.Message); }
        }
#endif
    }
}
