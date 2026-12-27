// Move from the former name "Windows Utility Tools": take over stored values and never let two versions run at once.
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Threading;
using Microsoft.Win32;
using Microsoft.Win32.SafeHandles;

namespace WinUtilityTools
{
    public static class Migration
    {
        // This key lies next to the new one while copying. It is created before it and disappears last of all.
        // Do not rename instead of copying: renaming registry keys triggered a blue screen in Windows (error in the kernel, 25-12-2026).
        internal const string Marker = ".Umzug";
        internal static Action beforeStep = () => { }; // Tests stop here, before every single change.
        [DllImport("advapi32.dll", CharSet = CharSet.Unicode)]
        static extern int RegQueryValueExW(SafeRegistryHandle k, string name, IntPtr free, out int kind, byte[] data, ref int length);
        [DllImport("advapi32.dll", CharSet = CharSet.Unicode)]
        static extern int RegSetValueExW(SafeRegistryHandle k, string name, int free, int kind, byte[] data, int length);

        // Returns the key this run works with. The old one is copied into the new one once and stays where it is.
        // The new one only counts without the marker, then it is never overwritten again. With the marker it is half done and is started anew.
        // If that fails, the old one stays valid for this run. So nothing is lost, and the next start tries again.
        public static string Location(string fresh, string old)
        {
            try
            {
                var marker = fresh + Marker;
                if (!RegistryAccess.Exists(marker) && (RegistryAccess.Exists(fresh) || !RegistryAccess.Exists(old))) return fresh;
                // Half done, but the old key is missing: the half stays where it is and is not used.
                if (!RegistryAccess.Exists(old)) return old;
                string a, n, m;
                using (var wa = RegistryAccess.Root(old, out a)) using (var wn = RegistryAccess.Root(fresh, out n))
                {
                    m = n + Marker;
                    beforeStep(); using (wn.CreateSubKey(m)) { }
                    beforeStep(); wn.DeleteSubKeyTree(n, false);
                    beforeStep(); using (var from = wa.OpenSubKey(a)) using (var afterwards = wn.CreateSubKey(n)) Copy(from, afterwards);
                    beforeStep(); wn.DeleteSubKey(m);
                }
                Log.Write(Localization.T("Migrated: " + old + " to " + fresh, "Übernommen: " + old + " nach " + fresh));
                return fresh;
            }
            catch (Exception x) { Log.Write(Localization.T("Migrating " + old + " failed, the old location stays in use: ", "Übernahme von " + old + " gescheitert, der alte Ort gilt weiter: ") + x); return old; }
        }

        // Type number and raw bytes instead of the .NET values so that rare types are kept exactly too.
        static void Copy(RegistryKey from, RegistryKey afterwards)
        {
            foreach (var n in from.GetValueNames())
            {
                beforeStep(); int kind, l = 0; Check(RegQueryValueExW(from.Handle, n, IntPtr.Zero, out kind, null, ref l));
                var d = new byte[l]; Check(RegQueryValueExW(from.Handle, n, IntPtr.Zero, out kind, d, ref l)); Check(RegSetValueExW(afterwards.Handle, n, 0, kind, d, l));
            }
            foreach (var n in from.GetSubKeyNames()) { beforeStep(); using (var v = from.OpenSubKey(n)) using (var z = afterwards.CreateSubKey(n)) Copy(v, z); }
        }

        static void Check(int code) { if (code != 0) throw new Win32Exception(code); }
    }

    // Holds all names at once, that of versions before 0.4.0 too. Those only check their own.
    public sealed class InstanceLock : IDisposable
    {
        public static readonly string[] Names = { @"Local\WindowsUtilityTools", @"Local\WinUtilityTools" };
        readonly List<Mutex> all = new List<Mutex>();

        // null if a version is already running and does not end in time.
        public static InstanceLock Take(string[] names, int waiting)
        {
            var s = new InstanceLock();
            foreach (var n in names)
            {
                bool free; var m = new Mutex(true, n, out free); s.all.Add(m);
                if (!free && waiting > 0) try { free = m.WaitOne(waiting); } catch (AbandonedMutexException) { free = true; }
                if (!free) { s.Dispose(); return null; }
            }
            return s;
        }
        public void Dispose() { foreach (var m in all) m.Dispose(); all.Clear(); }
    }
}
