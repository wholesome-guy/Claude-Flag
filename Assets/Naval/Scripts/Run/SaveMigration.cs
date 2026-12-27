using System;
using System.Runtime.InteropServices;
using UnityEngine;

namespace Naval
{
    /// <summary>
    /// The game was renamed from "Claude Flag" to "Jackdaw", and the company from "DefaultCompany" to
    /// "WholesomeGuy&amp;Co". On Windows, PlayerPrefs live in a registry key named after company and product, so after a rename the trinkets, name, voice and settings saved under the old
    /// name would seem to vanish. Before anything reads PlayerPrefs, copy each value the new key lacks from the old key into the
    /// new one, once. The old key is left untouched, so nothing is ever lost.
    /// </summary>
    static class SaveMigration
    {
        // Older names the save may sit under, newest first: values already copied from a newer one win.
        static readonly (string company, string product, string marker)[] OldNames =
        {
            ("DefaultCompany", "Jackdaw", "PirateRun.MigratedFromDefaultCompanyJackdaw"),
            ("DefaultCompany", "Claude Flag", "PirateRun.MigratedFromClaudeFlag"),
        };

#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        static readonly UIntPtr HKCU = new UIntPtr(0x80000001u);
        const int KEY_READ = 0x20019, KEY_ALL = 0xF003F;

        [DllImport("advapi32.dll", CharSet = CharSet.Unicode)]
        static extern int RegOpenKeyEx(UIntPtr hKey, string subKey, int options, int sam, out UIntPtr result);
        [DllImport("advapi32.dll", CharSet = CharSet.Unicode)]
        static extern int RegCreateKeyEx(UIntPtr hKey, string subKey, int reserved, string cls, int options, int sam,
            IntPtr security, out UIntPtr result, out int disposition);
        [DllImport("advapi32.dll", CharSet = CharSet.Unicode)]
        static extern int RegEnumValue(UIntPtr hKey, int index, System.Text.StringBuilder name, ref int nameLen, IntPtr reserved,
            out int type, byte[] data, ref int dataLen);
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
                string root = Application.isEditor ? @"Software\Unity\UnityEditor\" : @"Software\";
                string newPath = root + company + "\\" + product;
                foreach (var (oldCompany, oldProduct, marker) in OldNames)
                {
                    if (oldCompany == company && oldProduct == product) continue;
                    string oldPath = root + oldCompany + "\\" + oldProduct;
                    if (RegOpenKeyEx(HKCU, oldPath, 0, KEY_READ, out var src) != 0) continue;   // nothing saved under that name
                    if (RegCreateKeyEx(HKCU, newPath, 0, null, 0, KEY_ALL, IntPtr.Zero, out var dst, out _) == 0)
                    {
                        int type, size = 0;
                        if (RegQueryValueEx(dst, marker, IntPtr.Zero, out type, IntPtr.Zero, ref size) != 0)
                        {
                            if (CopyMissing(src, dst))
                                RegSetValueEx(dst, marker, 0, 4 /* REG_DWORD */, new byte[] { 1, 0, 0, 0 }, 4);
                            else Debug.LogWarning("[SaveMigration] couldn't copy the save from " + oldPath);
                        }
                        RegCloseKey(dst);
                    }
                    RegCloseKey(src);
                }
            }
            catch (Exception e) { Debug.LogWarning("[SaveMigration] " + e.Message); }
        }

        /// <summary>
        /// Copy each old value only where the new key has no value of that name: anything already saved under the
        /// new name (a build played between the rename and this migration) is newer, and must not be overwritten.
        /// </summary>
        static bool CopyMissing(UIntPtr src, UIntPtr dst)
        {
            var name = new System.Text.StringBuilder(16384);
            var data = new byte[64 * 1024];
            for (int i = 0; ; i++)
            {
                int nameLen = name.Capacity, dataLen = data.Length;
                int err = RegEnumValue(src, i, name, ref nameLen, IntPtr.Zero, out int type, data, ref dataLen);
                if (err == 259 /* ERROR_NO_MORE_ITEMS */) return true;
                if (err == 234 /* ERROR_MORE_DATA */)
                {
                    data = new byte[Math.Max(dataLen, data.Length * 2)];
                    i--; continue;
                }
                if (err != 0) return false;
                string n = name.ToString(0, nameLen);
                int existing = 0;
                if (RegQueryValueEx(dst, n, IntPtr.Zero, out _, IntPtr.Zero, ref existing) == 0) continue;   // newer value kept
                if (RegSetValueEx(dst, n, 0, type, data, dataLen) != 0) return false;
            }
        }
#endif
    }
}
