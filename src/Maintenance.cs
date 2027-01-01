// Self-update through GitHub and restore points.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Management;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;

namespace WinUtilityTools
{
    public static class SelfUpdate
    {
        // The only place for our own GitHub project and the name of the .exe in the releases.
        internal const string Id = @"github:nilszh/win-utility-tools#^WinUtilityTools\.exe$";
        // Later names of the repository. GitHub redirects the requests but names the new project in the download addresses.
        internal static readonly string[] NextProjects = { "nilszh/win-utility-tool", "nilszh/WinUtilityTool" };
        public static string Page { get { return "https://github.com/" + GitHub.Project(Id); } }
        // Older versions start the new one with this switch, so its name stays. The same goes for the endings ".neu" and ".alt".
        public const string Switches = "--nach-update";
        // From here on project and .exe have their current names. Earlier versions would not find the way back.
        public static readonly Version First = new Version(0, 4, 0);
        // From here on WUT knows the portable kind. Earlier ones would use the settings of the PC and write there.
        public static readonly Version FirstPortable = new Version(0, 7, 0);
        static Version Smallest { get { return AppLocation.Kind == RunMode.Portable ? FirstPortable : First; } }
        static string Exe { get { return AppLocation.Exe; } }
        internal static Action<string> Restart = exe => { using (Process.Start(new ProcessStartInfo(exe, Switches) { UseShellExecute = false })) { } }; // Tests start nothing.
        public static Version CurrentVersion { get { var v = Assembly.GetExecutingAssembly().GetName().Version; return new Version(v.Major, v.Minor, v.Build); } }

        public static Version ReadVersion(string day)
        {
            var m = Regex.Match(day ?? "", @"^v?(\d{1,6}\.\d{1,6}\.\d{1,6})$");
            return m.Success ? new Version(m.Groups[1].Value) : null;
        }

        // Newer version or null. "latestList": the user started the search, then nothing remembered counts.
        public static GitHub.Release Search(bool latestList)
        {
            var r = latestList ? GitHub.Latest(Id) : GitHub.LatestOrRemembered(Id);
            var v = ReadVersion(r.tag_name);
            if (v == null) throw new UserError("The version on GitHub is not readable: " + r.tag_name, "Die Version auf GitHub ist nicht lesbar: " + r.tag_name);
            return v > CurrentVersion ? r : null;
        }

        // A newer version from an earlier search or null. For the case that GitHub does not answer right now.
        public static GitHub.Release Remembered()
        {
            var r = GitHub.Remembered(Id); return r != null && ReadVersion(r.tag_name) > CurrentVersion ? r : null;
        }

        public static List<GitHub.Release> All() { return GitHub.All(Id, 10000); }

        // Exactly this version, fresh from GitHub. Checksum and address for the download only come from here.
        public static GitHub.Release Fetch(string day)
        {
            var v = ReadVersion(day); var r = v == null ? null : GitHub.With(Id, day);
            if (r == null || ReadVersion(r.tag_name) != v) throw new UserError("GitHub returned a different version.", "GitHub hat eine andere Version geliefert.");
            GitHub.Choose(r, Id); return r;
        }

        // What is older than "now" and can be checked and swapped just like an update. Newest first.
        public static List<GitHub.Release> Older(IEnumerable<GitHub.Release> all, Version now)
        {
            return all.Where(r => !r.draft && !r.prerelease).Select(r => new { R = r, V = ReadVersion(r.tag_name) })
                .Where(x => x.V != null && x.V < now && x.V >= Smallest && Loadable(x.R)).OrderByDescending(x => x.V).Select(x => x.R).ToList();
        }
        // Are there releases under the old name?
        public static bool EarlierExists(IEnumerable<GitHub.Release> all) { return all.Any(r => !r.draft && ReadVersion(r.tag_name) != null && ReadVersion(r.tag_name) < First); }
        static bool Loadable(GitHub.Release r)
        {
            try { return r.assets != null && GitHub.Choose(r, Id) != null; } catch (InvalidOperationException) { return false; }
        }
        public static string Date(GitHub.Release r)
        {
            DateTime d; return DateTime.TryParse(r.published_at, System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out d) ? Clock.Date(d) : "";
        }

        // Downloads, checks, swaps the .exe and starts it. After that the program has to end.
        public static void Install(GitHub.Release r, Action<string> row)
        {
            var v = ReadVersion(r.tag_name); if (v == null || v < Smallest) throw new UserError("This version doesn't fit the way WUT is set up here.", "Diese Version passt nicht dazu, wie WUT hier eingerichtet ist.");
            var d = GitHub.Choose(r, Id); var fresh = Exe + ".neu";
            try
            {
                row(Localization.T("Downloading version " + ReadVersion(r.tag_name) + " …", "Version " + ReadVersion(r.tag_name) + " wird geladen …"));
                using (GitHub.LoadVerified(d, fresh, FileShare.Read | FileShare.Delete))
                {
                    Swap(Exe, fresh);
                    Log.Write(Localization.T("Switching to ", "Wechsel auf ") + r.tag_name + ", " + d.digest);
                    row(Localization.T("Starting version " + ReadVersion(r.tag_name) + " …", "Version " + ReadVersion(r.tag_name) + " wird gestartet …"));
                    Installation.Note(v); // already now, because an older version does not enter itself
                    try { Restart(Exe); }
                    catch (Exception) { File.Move(Exe, fresh); File.Move(Exe + ".alt", Exe); Installation.Note(CurrentVersion); throw; }
                }
            }
            finally { try { File.Delete(fresh); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
        }

        // Windows allows renaming a running .exe but not overwriting it.
        public static void Swap(string exe, string fresh)
        {
            var old = exe + ".alt";
            File.Delete(old);
            File.Move(exe, old);
            try { File.Move(fresh, exe); }
            catch (Exception) { File.Move(old, exe); throw; }
        }

        public static void CleanUp()
        {
            for (int i = 0; i < 10 && File.Exists(Exe + ".alt"); i++)
                try { File.Delete(Exe + ".alt"); } catch (IOException) { Thread.Sleep(500); } catch (UnauthorizedAccessException) { Thread.Sleep(500); }
        }
    }

    public class RestorePoint { public uint Number; public string Name; public DateTime CreatedAt; }

    public static class RestorePoints
    {
        const string FullPath = @"HKLM\SOFTWARE\Microsoft\Windows NT\CurrentVersion\SystemRestore";
        [DllImport("srclient.dll")]
        static extern int SRRemoveRestorePoint(int number);

        static string Drive { get { return Path.GetPathRoot(Environment.GetFolderPath(Environment.SpecialFolder.Windows)); } }
        public static bool ProtectionOn { get { var v = RegistryAccess.Read(FullPath, "RPSessionInterval"); return v is int && (int)v == 1; } }

        public static List<RestorePoint> List()
        {
            try
            {
                using (var s = new ManagementObjectSearcher(@"root\default", "SELECT SequenceNumber,Description,CreationTime FROM SystemRestore"))
                using (var c = s.Get())
                    return c.Cast<ManagementBaseObject>().Select(o => new RestorePoint { Number = (uint)o["SequenceNumber"], Name = Convert.ToString(o["Description"]), CreatedAt = ReadTime(Convert.ToString(o["CreationTime"])) }).OrderByDescending(p => p.Number).ToList();
            }
            catch (ManagementException x)
            {
                if (x.ErrorCode == ManagementStatus.AccessDenied) throw new UserError("This needs administrator rights.", "Dafür sind Administratorrechte nötig.");
                throw;
            }
        }
        // Windows returns the time in UTC.
        public static DateTime ReadTime(string s) { return DateTime.SpecifyKind(DateTime.ParseExact(s.Substring(0, 14), "yyyyMMddHHmmss", System.Globalization.CultureInfo.InvariantCulture), DateTimeKind.Utc).ToLocalTime(); }

        static uint Invoke(string method, params object[] values)
        {
            using (var k = new ManagementClass(@"root\default", "SystemRestore", null)) return Convert.ToUInt32(k.InvokeMethod(method, values));
        }

        public static void Create(string name)
        {
            if (!ProtectionOn) throw new UserError("System protection is turned off. You can turn it on under “Restore”.", "Der Systemschutz ist ausgeschaltet. Unter „Wiederherstellung“ kannst du ihn einschalten.");
            // Otherwise Windows silently skips the point if there already was one in the last 24 hours.
            var gate = RegEntry.Read(FullPath + "|SystemRestorePointCreationFrequency|0|"); var old = RegistryAccess.Remember(gate);
            var before = Highest(); uint r;
            RegistryAccess.Set(gate, "0");
            try { r = Invoke("CreateRestorePoint", name.Length > 200 ? name.Substring(0, 200) : name, 12u, 100u); }
            finally { RegistryAccess.Place(gate, old); }
            if (r != 0) throw new UserError("Windows reported error " + r + ".", "Windows meldet Fehler " + r + ".");
            for (int i = 0; i < 20; i++) { if (Highest() > before) return; Thread.Sleep(500); }
            throw new UserError("Windows did not create a new restore point.", "Windows hat keinen neuen Punkt angelegt.");
        }
        static uint Highest() { return List().Select(p => p.Number).DefaultIfEmpty(0u).Max(); }

        public static void Delete(RestorePoint p)
        {
            var r = SRRemoveRestorePoint((int)p.Number);
            if (r != 0) throw new UserError("The restore point could not be deleted (code " + r + ").", "Der Punkt ließ sich nicht löschen (Code " + r + ").");
        }

        // Schedules the restore and restarts the PC. Windows restores while starting up.
        public static void Load(RestorePoint p)
        {
            var r = Invoke("Restore", p.Number);
            if (r != 0) throw new UserError("Windows can't restore this point (error " + r + ").", "Windows kann diesen Punkt nicht laden (Fehler " + r + ").");
            var n = Runner.Start(Runner.System32("shutdown.exe"), "/r /t 15 /c \"" + Localization.T("Restoring your PC to the restore point.", "Der Wiederherstellungspunkt wird geladen.") + "\"", null);
            if (n.Code != 0) throw new UserError("The restore point is ready, but the restart failed. Please restart your PC yourself.", "Der Punkt ist vorbereitet, aber der Neustart klappte nicht. Starte den PC bitte selbst neu.");
        }

        public static void EnableProtection() { Runner.PowerShell("Enable-ComputerRestore -Drive '" + Drive + "'", null); if (!ProtectionOn) throw new UserError("Windows did not turn on system protection.", "Windows hat den Systemschutz nicht eingeschaltet."); }
    }
}
