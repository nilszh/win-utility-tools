// Which kind of WUT is running (installed, portable, single file) and where its data is.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
using Microsoft.Win32;

namespace WinUtilityTools
{
    public enum RunMode { Standalone, Installed, Portable }

    public static class AppLocation
    {
        // If this file is next to the .exe, WUT is portable and puts everything of its own into the folder next to it.
        public const string Marker = "WinUtilityTools.portable", DataName = "WUT-Data";
        internal static string Exe = Assembly.GetExecutingAssembly().Location; // Tests put simulated places in here and below.
        internal static Func<string> Pc = () => RegistryAccess.Read(@"HKLM\SOFTWARE\Microsoft\Cryptography", "MachineGuid") as string + "|" + System.Security.Principal.WindowsIdentity.GetCurrent().User.Value;
        public static string Folder { get { return Path.GetDirectoryName(Exe); } }

        public static RunMode Kind { get; internal set; }
        // Data: logs and icons. PerPc: what serves undoing and therefore only applies on the PC on which it was made.
        public static string Data { get; internal set; }
        public static string PerPc { get; internal set; }
        public static string Temp { get; internal set; }
        static AppLocation() { Data = PerPc = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), Project.Name); Temp = Path.GetTempPath(); }

        // Once at the very beginning, before settings are read for the first time.
        public static void Determine()
        {
            if (!File.Exists(Path.Combine(Folder, Marker))) { Kind = Installation.Is(Folder) ? RunMode.Installed : RunMode.Standalone; return; }
            Kind = RunMode.Portable; Data = Path.Combine(Folder, DataName); PerPc = Path.Combine(Data, "PCs", Identifier(Pc())); Temp = Path.Combine(Data, "Temp");
            MainWindow.Settings = ValueStore.Prepare + Path.Combine(Data, "Settings"); BackupStore.BaseDir = ValueStore.Prepare + Path.Combine(PerPc, "Backups"); Startup.Storage = Path.Combine(PerPc, "Startup");
        }

        // A checksum is made from the Windows identifier and the account. Neither can be calculated back from it.
        public static string Identifier(string pc)
        {
            using (var s = System.Security.Cryptography.SHA256.Create()) return BitConverter.ToString(s.ComputeHash(Encoding.UTF8.GetBytes("WUT|" + pc))).Replace("-", "").Substring(0, 32).ToLowerInvariant();
        }

        // Only for the portable kind: null if its own folder is writable, otherwise the reason. Also cleans up remains of a crash.
        public static string Locked()
        {
            try
            {
                foreach (var o in new[] { Data, Temp }) { Directory.CreateDirectory(o); var p = Path.Combine(o, Guid.NewGuid().ToString("N") + ".tmp"); File.WriteAllText(p, "WUT"); File.Delete(p); }
                foreach (var d in Directory.GetFiles(Temp, "wut-*")) File.Delete(d);
                return null;
            }
            catch (IOException x) { return x.Message; }
            catch (UnauthorizedAccessException x) { return x.Message; }
        }
        public static string LockedText(string reason)
        {
            return Localization.T("This portable version of WUT keeps its settings next to the program, but it can't write to this folder:\n\n" + Folder + "\n\nIt may be on a write-protected drive or a disc. Copy the whole folder to a place where you can save files, then start WUT there.\n\nMessage from Windows: " + reason,
                "Diese portable Version von WUT speichert ihre Einstellungen neben dem Programm, kann in diesem Ordner aber nicht schreiben:\n\n" + Folder + "\n\nVielleicht liegt er auf einem schreibgeschützten Datenträger. Kopiere den ganzen Ordner an einen Ort, an dem du speichern kannst, und starte WUT dort.\n\nMeldung von Windows: " + reason);
        }

        // ---------- Space for temporary files ----------
        internal static string FallbackBase = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Temp"); // Tests put a folder of their own in here.

        // Can a file whose name has "space" characters be created in Temp? If the folder is missing, it is created anew. WinGet fails from 260 characters in the whole path on.
        internal static bool TempUsable(int space)
        {
            if (Temp.TrimEnd('\\').Length + 1 + space >= 260) return false;
            try
            {
                Directory.CreateDirectory(Temp);
                using (new FileStream(Path.Combine(Temp, "wut-" + Guid.NewGuid().ToString("N") + ".tmp"), FileMode.CreateNew, FileAccess.Write, FileShare.None, 1, FileOptions.DeleteOnClose)) return true;
            }
            catch (IOException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
        }
        // A new folder with a unique name that leaves "space" characters for everything inside. The caller deletes it.
        internal static string NewFolder(string name, int space)
        {
            if (!TempUsable(name.Length + 1 + space)) return Fallback(name);
            var o = Path.Combine(Temp, name); Directory.CreateDirectory(o); return o;
        }
        // Anybody may create things in Windows\Temp. So this folder is created in one step with rights of its own: only administrators and Windows get in.
        internal static string Fallback(string name)
        {
            var o = Path.Combine(FallbackBase, name); Log.Write(Localization.T("Temporary folder can't be used, using instead: ", "Zwischenordner nicht nutzbar, stattdessen: ") + o);
            return ProtectedFolder(name);
        }
        internal static string ProtectedFolder(string name) { var o = Path.Combine(FallbackBase, name); Directory.CreateDirectory(o, Permissions(MainWindow.Admin())); return o; }
        internal static DirectorySecurity Permissions(bool admin)
        {
            var r = new DirectorySecurity(); r.SetAccessRuleProtection(true, false); var manager = new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null);
            var who = new List<SecurityIdentifier> { manager, new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null) };
            if (admin) r.SetOwner(manager); else who.Add(WindowsIdentity.GetCurrent().User); // Only the tests run without admin rights.
            foreach (var w in who) r.AddAccessRule(new FileSystemAccessRule(w, FileSystemRights.FullControl, InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit, PropagationFlags.None, AccessControlType.Allow));
            return r;
        }

        // For the settings: which kind is running and where the data is.
        public static string KindName { get { return Kind == RunMode.Portable ? Localization.T("Portable", "Portabel") : Kind == RunMode.Installed ? Localization.T("Installed", "Installiert") : Localization.T("Single file", "Einzelne Datei"); } }
        public static string KindText
        {
            get
            {
                if (Kind == RunMode.Portable) return Localization.T("Settings apply on every PC. History and backups are kept separately for each PC.", "Einstellungen gelten auf jedem PC. Verlauf und Sicherungen sind für jeden PC getrennt.");
                return Kind == RunMode.Installed ? Localization.T("You can remove WUT in Windows under “Installed apps”.", "Entfernen kannst du WUT in Windows unter „Installierte Apps“.") : Localization.T("WUT is not installed. You can delete the file at any time.", "WUT ist nicht installiert. Du kannst die Datei jederzeit löschen.");
            }
        }
        public static string DataText
        {
            get { return Kind == RunMode.Portable ? Data : MainWindow.Settings + "\n" + BackupStore.BaseDir + "\n" + Data; }
        }
    }

    // Small texts under a name: in the registry or, with the portable kind, in a JSON file. The place then starts with "file:".
    public static class ValueStore
    {
        public const string Prepare = "file:";
        static readonly object mutex = new object();
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern bool MoveFileExW(string from, string afterwards, int kind);

        public static bool ToFile(string location) { return location.StartsWith(Prepare, StringComparison.Ordinal); }
        internal static string FilePath(string location) { return location.Substring(Prepare.Length) + ".json"; }

        public static string Read(string location, string name)
        {
            if (!ToFile(location)) return RegistryAccess.Read(location, name) as string;
            string w; lock (mutex) return All(FilePath(location), false).TryGetValue(name, out w) ? w : null;
        }
        public static void Write(string location, string name, string value)
        {
            if (!ToFile(location)) { RegistryAccess.Write(location, name, value, RegistryValueKind.String); return; }
            lock (mutex) { var d = All(FilePath(location), true); d[name] = value; BackUp(FilePath(location), d); }
        }
        public static void Delete(string location, string name)
        {
            if (!ToFile(location)) { RegistryAccess.DeleteValue(location, name); return; }
            lock (mutex) { var d = All(FilePath(location), true); if (d.Remove(name)) BackUp(FilePath(location), d); }
        }

        // An unreadable file counts as empty. Before it is overwritten, a copy of it is kept.
        static Dictionary<string, string> All(string file, bool reloadSoon)
        {
            if (!File.Exists(file)) return new Dictionary<string, string>();
            var text = File.ReadAllText(file, Encoding.UTF8); Dictionary<string, string> d = null;
            try { d = Json.Read<Dictionary<string, string>>(text); } catch (ArgumentException) { } catch (InvalidOperationException) { }
            if (d == null && reloadSoon) File.Copy(file, file + ".damaged", true);
            return d ?? new Dictionary<string, string>();
        }
        // Write next to it first, then replace in one step. So there is never half a file, even if the stick is pulled out.
        static void BackUp(string file, Dictionary<string, string> d)
        {
            var fresh = file + ".neu";
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(file));
                using (var f = new FileStream(fresh, FileMode.Create, FileAccess.Write)) { var b = new UTF8Encoding(false).GetBytes(Json.Write(d)); f.Write(b, 0, b.Length); f.Flush(true); }
                if (File.Exists(file)) File.SetAttributes(file, FileAttributes.Normal);
                if (!MoveFileExW(fresh, file, 1 | 8)) throw new IOException(new System.ComponentModel.Win32Exception().Message);
            }
            catch (IOException x) { throw Error(file, x); }
            catch (UnauthorizedAccessException x) { throw Error(file, x); }
        }
        static UserError Error(string file, Exception x) { return new UserError("WUT can't save to " + file + ": " + x.Message, "WUT kann nicht in " + file + " speichern: " + x.Message); }
    }

    // What the setup enters under "Installed apps". WUT keeps the version there up to date after a self-update.
    public static class Installation
    {
        public const string ExeName = "WinUtilityTools.exe", UninstallName = "Uninstall.exe";
        internal static string Key = @"HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\WinUtilityTools";

        public static string Folder { get { var o = RegistryAccess.Read(Key, "InstallLocation") as string; return string.IsNullOrWhiteSpace(o) ? null : o; } }
        public static bool Same(string a, string b) { return a != null && b != null && string.Equals(Path.GetFullPath(a).TrimEnd('\\'), Path.GetFullPath(b).TrimEnd('\\'), StringComparison.OrdinalIgnoreCase); }
        public static bool Is(string folder) { try { return Same(Folder, folder); } catch (ArgumentException) { return false; } catch (NotSupportedException) { return false; } }
        public static int SizeKB(string folder) { return (int)(new[] { ExeName, UninstallName }.Select(n => new FileInfo(Path.Combine(folder, n))).Where(f => f.Exists).Sum(f => f.Length) / 1024); }

        // Only with the installed kind. If it does not work, neither the start nor the update is affected.
        public static void Note(Version v)
        {
            try
            {
                if (!Is(AppLocation.Folder) || RegistryAccess.Read(Key, "DisplayVersion") as string == v.ToString()) return;
                RegistryAccess.Write(Key, "VersionMajor", v.Major, RegistryValueKind.DWord); RegistryAccess.Write(Key, "VersionMinor", v.Minor, RegistryValueKind.DWord);
                RegistryAccess.Write(Key, "EstimatedSize", SizeKB(AppLocation.Folder), RegistryValueKind.DWord);
                RegistryAccess.Write(Key, "DisplayVersion", v.ToString(), RegistryValueKind.String); // last: if it is missing, the next start catches up on everything
            }
            catch (Exception x) { Log.Write(Localization.T("Installed apps: ", "Installierte Apps: ") + x.Message); }
        }
    }
}
