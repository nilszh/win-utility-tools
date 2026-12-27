// Leftovers after uninstalling: find, back up, delete and bring back from the backup. The window for it is in LeftoversPage.cs.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Xml.Linq;
using Microsoft.Win32;
using Microsoft.Win32.SafeHandles;

namespace WinUtilityTools
{
    // The order is also the one used for deleting: first what starts, folders last.
    // The names are stored in backups, so they stay German.
    public enum LeftoverKind { Autostart, Dienst, Aufgabe, Regel, Verknuepfung, Schluessel, Ordner }

    public class Leftover
    {
        public LeftoverKind Kind; public string Root, Sub, Program; // Wurzel: fixed key, Unter: the part after it
        public string FullPath; public bool Safe; public long Size;
        public bool Container { get { return Kind == LeftoverKind.Ordner || Kind == LeftoverKind.Schluessel; } }
        public HashSet<ulong> Seen; public List<string> Pinned; public Dictionary<string, long> Sizes; // from Leftovers.Look: how everything looked when it was shown, what WUT does not touch in it, size per folder
        public List<LeftoverPart> Parts; // only this of it, null: everything
        public Func<string> Reason, ShowOnly; // ShowOnly: why WUT does not delete it
        public StartupEntry Start; public ScheduledTask Task;
        public string K { get { return Kind + "|" + FullPath.ToUpperInvariant(); } }
        public string KindName
        {
            get
            {
                switch (Kind)
                {
                    case LeftoverKind.Autostart: return Localization.T("Startup entry", "Autostart-Eintrag");
                    case LeftoverKind.Dienst: return Localization.T("Service", "Dienst");
                    case LeftoverKind.Aufgabe: return Localization.T("Scheduled task", "Geplante Aufgabe");
                    case LeftoverKind.Regel: return Localization.T("Firewall rule", "Firewall-Regel");
                    case LeftoverKind.Verknuepfung: return Localization.T("Shortcut", "Verknüpfung");
                    case LeftoverKind.Schluessel: return Localization.T("Registry key", "Registry-Schlüssel");
                    default: return Localization.T("Folder", "Ordner");
                }
            }
        }
    }

    // What is remembered about a program before uninstalling. After that it is not stored anywhere any more.
    public class Trace
    {
        public string Name, Vendor; public string[] Arp;
        public bool UserOnly; // Entry only under HKCU: every user can write it, so it never leads to protected places.
        public List<string> Folder = new List<string>(), Alongside = new List<string>(), Direct = new List<string>(), Exes = new List<string>(), Removers = new List<string>(); // install folder, other folders from icon and command, folders with its own icon or uninstaller, names of its files, uninstallers in the install folder
        public bool Present(IEnumerable<ArpEntry> all) { return all.Any(e => Arp.Contains(e.Arp, StringComparer.OrdinalIgnoreCase) || (Name != "" && string.Equals(e.Name, Name, StringComparison.OrdinalIgnoreCase))); }
    }

    // Where to search. Tests put in their own folders and keys.
    public class LeftoverLocations
    {
        public class Location { public string FullPath; public bool User, Programs; } // User: belongs only to this user. Programs: every program has a folder of its own here.
        public Location[] Folder = new Location[0], Software = new Location[0]; public string[] AppPaths = new string[0], Shortcuts = new string[0];
        public StartupLocation[] Startup = new StartupLocation[0]; public string Services, Rules; public bool Tasks;

        internal static string FullPath(Environment.SpecialFolder x) { return Environment.GetFolderPath(x, Environment.SpecialFolderOption.DoNotVerify); }
        internal static string LocalLow { get { return Path.Combine(Path.GetDirectoryName(FullPath(Environment.SpecialFolder.LocalApplicationData)), "LocalLow"); } }
        public static LeftoverLocations Real()
        {
            const string app = @"\Microsoft\Windows\CurrentVersion\App Paths"; Func<string, bool, bool, Location> o = (p, b, g) => new Location { FullPath = p, User = b, Programs = g }; var local = FullPath(Environment.SpecialFolder.LocalApplicationData);
            return new LeftoverLocations
            {
                Folder = new[] { o(FullPath(Environment.SpecialFolder.ProgramFiles), false, true), o(FullPath(Environment.SpecialFolder.ProgramFilesX86), false, true), o(FullPath(Environment.SpecialFolder.CommonApplicationData), false, false), o(local, true, false), o(Path.Combine(local, "Programs"), true, true), o(LocalLow, true, false), o(FullPath(Environment.SpecialFolder.ApplicationData), true, false), o(FullPath(Environment.SpecialFolder.Programs), true, false), o(FullPath(Environment.SpecialFolder.CommonPrograms), false, false) },
                Shortcuts = new[] { FullPath(Environment.SpecialFolder.StartMenu), FullPath(Environment.SpecialFolder.CommonStartMenu), FullPath(Environment.SpecialFolder.DesktopDirectory), FullPath(Environment.SpecialFolder.CommonDesktopDirectory) },
                Software = new[] { o(@"HKCU\Software", true, false), o(@"HKLM\SOFTWARE", false, false), o(@"HKLM\SOFTWARE\WOW6432Node", false, false) },
                AppPaths = new[] { @"HKCU\Software" + app, @"HKLM\SOFTWARE" + app, @"HKLM\SOFTWARE\WOW6432Node" + app },
                Startup = WinUtilityTools.Startup.Locations(), Services = @"HKLM\SYSTEM\CurrentControlSet\Services", Rules = @"HKLM\SYSTEM\CurrentControlSet\Services\SharedAccess\Parameters\FirewallPolicy\FirewallRules", Tasks = true
            };
        }
    }

    // What never becomes a hit, no matter what an uninstall entry claims.
    public class BlockList
    {
        // Exact: the folder itself and everything above. Tree: everything inside as well.
        readonly List<string> exact = new List<string>(), tree = new List<string>(), roof = new List<string>();
        readonly string profile, user;
        static readonly HashSet<string> Names = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "Common Files", "Internet Explorer", "dotnet", "Reference Assemblies", "MSBuild", "Uninstall Information", "InstallShield Installation Information", "ModifiableWindowsApps", "Package Cache", "Packages", "ssh", "USOShared", "USOPrivate", "Comms", "ConnectedDevicesPlatform", "CrashDumps", "D3DSCache", "Diagnostics", "VirtualStore", "Publishers", "SoftwareDistribution", "Application Data", "History", "Temporary Internet Files", "regid.1991-06.com.microsoft" };
        static readonly HashSet<string> Top = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "$Recycle.Bin", "System Volume Information", "Recovery", "Boot", "EFI", "PerfLogs", "Config.Msi", "MSOCache", "Windows", "Windows.old", "$WinREAgent", "$Windows.~BT", "$Windows.~WS", "inetpub", "Documents and Settings" };
        static readonly HashSet<string> Key = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "Classes", "Policies", "Microsoft", "WOW6432Node", "Clients", "RegisteredApplications", "ODBC", "AppDataLow", "Khronos", "OEM", "Partner", "Setup", "dotnet", "OpenSSH", "DefaultUserEnvironment", "CVSM", "WinUtilityTools" };

        public BlockList()
        {
            Func<Environment.SpecialFolder, string> o = LeftoverLocations.FullPath; profile = Leftovers.Normal(o(Environment.SpecialFolder.UserProfile)); user = Path.GetDirectoryName(profile);
            foreach (var x in LeftoverLocations.Real().Folder) { Add(exact, x.FullPath); Add(roof, x.FullPath); }
            foreach (var x in LeftoverLocations.Real().Shortcuts) Add(exact, x);
            foreach (var x in new[] { Environment.SpecialFolder.Startup, Environment.SpecialFolder.CommonStartup, Environment.SpecialFolder.UserProfile }) Add(exact, o(x));
            Add(exact, Path.GetTempPath()); Add(exact, Path.Combine(o(Environment.SpecialFolder.LocalApplicationData), "Temp"));
            foreach (var x in new[] { Environment.SpecialFolder.Windows, Environment.SpecialFolder.CommonProgramFiles, Environment.SpecialFolder.CommonProgramFilesX86, Environment.SpecialFolder.MyDocuments, Environment.SpecialFolder.MyPictures, Environment.SpecialFolder.MyMusic, Environment.SpecialFolder.MyVideos, Environment.SpecialFolder.DesktopDirectory, Environment.SpecialFolder.Favorites, Environment.SpecialFolder.Templates, Environment.SpecialFolder.SendTo, Environment.SpecialFolder.Recent }) Add(tree, o(x));
            foreach (var x in new[] { "Documents", "Desktop", "Downloads", "Pictures", "Music", "Videos", "Favorites", "Contacts", "Links", "Searches", "Saved Games", "3D Objects", "OneDrive" }) Add(tree, Path.Combine(profile, x));
            // Only the registry knows relocated folders for downloads and saved games.
            foreach (var x in new[] { "{374DE290-123F-4565-9164-39C4925E467B}", "{4C5C32FF-BB9D-43B0-B5B4-2D72E54EAAA4}" }) Add(tree, RegistryAccess.Read(@"HKCU\Software\Microsoft\Windows\CurrentVersion\Explorer\User Shell Folders", x) as string);
            Add(tree, Environment.GetEnvironmentVariable("OneDrive")); foreach (var x in new[] { AppLocation.Folder, AppLocation.Data, AppLocation.PerPc }) Add(tree, x);
        }
        static void Add(List<string> l, string p) { p = Leftovers.Normal(p); if (p != null) l.Add(p); }
        static bool Windows(string s) { return s.StartsWith("Microsoft", StringComparison.OrdinalIgnoreCase) || s.StartsWith("Windows", StringComparison.OrdinalIgnoreCase); }

        // "p" comes from Leftovers.Normal. null means: no ordinary path, so blocked.
        public bool Closed(string p)
        {
            if (p == null || p.Length < 4 || new DriveInfo(p.Substring(0, 1)).DriveType != DriveType.Fixed) return true;
            if (exact.Any(x => Leftovers.In(x, p)) || tree.Any(x => Leftovers.In(x, p) || Leftovers.In(p, x))) return true;
            if (Top.Contains(p.Split('\\')[1]) || (Leftovers.In(p, user) && !Leftovers.In(p, profile))) return true;
            return roof.Where(x => Leftovers.In(p, x)).Any(x => { var s = p.Substring(x.Length + 1).Split('\\')[0]; return Names.Contains(s) || Windows(s); });
        }
        // Under "Software" at most two levels deep, under "App Paths" exactly one.
        public static bool KeyClosed(string root, string sub, LeftoverLocations o)
        {
            var t = (sub ?? "").Split('\\'); if (t.Any(string.IsNullOrWhiteSpace)) return true;
            if (o.AppPaths.Contains(root, StringComparer.OrdinalIgnoreCase)) return t.Length != 1;
            return !o.Software.Any(x => x.FullPath.Equals(root, StringComparison.OrdinalIgnoreCase)) || t.Length > 2 || Key.Contains(t[0]) || Windows(t[0]) || Project.Own(t[0]);
        }
    }

    // All programs that are still installed: their names, vendors and folders.
    public class Surroundings
    {
        readonly HashSet<string> names = new HashSet<string>(); readonly List<string> folder = new List<string>(); readonly string text; public readonly BlockList BlockList = new BlockList();
        public Surroundings(IEnumerable<ArpEntry> all)
        {
            var t = new StringBuilder();
            foreach (var e in all)
            {
                var h = Leftovers.Vendor(e.Vendor);
                foreach (var w in new[] { h, Leftovers.Words(e.Name, true), Leftovers.Words(e.Name, false), Leftovers.WithoutVendor(Leftovers.Words(e.Name, false), h) }) for (int i = 1; i <= w.Length; i++) names.Add(Leftovers.Core(string.Concat(w.Take(i))));
                foreach (var p in new[] { Leftovers.Normal(e.Location), Leftovers.FolderOf(e.Icon), Leftovers.FolderOf(Leftovers.ProgramFile(e.Gone)) }) if (p != null) folder.Add(p);
                foreach (var p in new[] { e.Location, e.Icon, e.Gone }) t.Append(Environment.ExpandEnvironmentVariables(p ?? "").Replace('/', '\\')).Append('\n');
            }
            text = t.ToString();
        }
        // If the name or vendor of another program starts with these whole words, the folder may belong to it.
        public bool Claimed(string core) { return names.Contains(core); }
        // Contains another program, lies inside one or appears in its entry.
        public bool Foreign(string p) { return folder.Any(x => Leftovers.In(x, p) || (Leftovers.In(p, x) && !BlockList.Closed(x))) || text.IndexOf(p + "\\", StringComparison.OrdinalIgnoreCase) >= 0; }
    }

    // Stored as JSON in the backup of deleted leftovers, so the member names stay German.
    public class ValueOld { public string Name, Daten; public int Art; }
    public class KeyOld { public string Unter, Rechte; public List<ValueOld> Werte = new List<ValueOld>(); }
    // Everything needed to bring a deleted entry back exactly as it was.
    public class LeftoverBackup { public string Art, Wurzel, Unter, Xml, Rechte, Konto; public int Anmeldung; public ValueOld Wert; public List<KeyOld> Schluessel; }

    public class LeftoverResult { public int Gone, Total; public bool Bin; public List<string> Error = new List<string>(); }

    public static partial class Leftovers
    {
        public const string Ident = "x:"; // the key in the history starts like this
        const int AtMost = 2 * 1024 * 1024; // bytes per registry backup

        // ---------- Paths ----------
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        static extern int GetLongPathNameW(string brief, StringBuilder lengthy, int length);

        public static bool In(string p, string folder) { return p.Equals(folder, StringComparison.OrdinalIgnoreCase) || p.StartsWith(folder + "\\", StringComparison.OrdinalIgnoreCase); }

        // An unambiguous path without "..", short names and a backslash at the end. null if it is not a path on a drive.
        public static string Normal(string s)
        {
            if (string.IsNullOrWhiteSpace(s)) return null;
            s = Environment.ExpandEnvironmentVariables(s).Trim(' ', '\t', '"').Replace('/', '\\');
            if (s.StartsWith(@"\\?\") || s.StartsWith(@"\??\")) s = s.Substring(4);
            if (!Regex.IsMatch(s, @"^[A-Za-z]:\\") || s.IndexOf(':', 2) >= 0 || s.IndexOfAny(new[] { '*', '?', '"', '<', '>', '|', '\0' }) >= 0) return null;
            try { s = Path.GetFullPath(s); } catch (ArgumentException) { return null; } catch (NotSupportedException) { return null; } catch (IOException) { return null; }
            return (s.IndexOf('~') < 0 ? s : LongPath(s)).TrimEnd('\\');
        }
        // Resolves short names as far as the path still exists.
        static string LongPath(string s)
        {
            for (var p = s; p != null; p = Path.GetDirectoryName(p))
            {
                var b = new StringBuilder(32768); if (GetLongPathNameW(p, b, b.Capacity) > 0) return b + s.Substring(p.Length);
            }
            return s;
        }
        public static string FolderOf(string file) { var p = Normal(file); return p == null || p.Length < 4 ? null : Path.GetDirectoryName(p).TrimEnd('\\'); }

        // The file at the start of a command.
        public static string ProgramFile(string command)
        {
            var s = Environment.ExpandEnvironmentVariables(command ?? "").Trim(); var m = Regex.Match(s, "^\"([^\"]+)\""); if (m.Success) return m.Groups[1].Value;
            m = Regex.Match(s, @"^(.+?\.(?:exe|com|bat|cmd|dll|sys|scr|vbs|ps1|msi))(?=[\s,""]|$)", RegexOptions.IgnoreCase); return m.Success ? m.Groups[1].Value : s;
        }

        // Does the folder itself or one above it point elsewhere? What cannot be checked counts as yes.
        public static bool HasLink(string p)
        {
            for (var o = p; o != null; o = Path.GetDirectoryName(o))
                try { if (o.Length > 3 && (File.GetAttributes(o) & FileAttributes.ReparsePoint) != 0) return true; }
                catch (FileNotFoundException) { } catch (DirectoryNotFoundException) { } catch (IOException) { return true; } catch (UnauthorizedAccessException) { return true; }
            return false;
        }
        static List<string> Subfolders(string p)
        {
            try { return new DirectoryInfo(p).GetDirectories().Where(d => (d.Attributes & FileAttributes.ReparsePoint) == 0).Select(d => d.Name).ToList(); }
            catch (IOException) { } catch (UnauthorizedAccessException) { }
            return new List<string>();
        }

        // ---------- Names ----------
        // Only whole names are compared. These here say nothing about a particular program.
        static readonly HashSet<string> Generic = new HashSet<string>(("update updater updates player apps application setup install installer uninstall uninstaller launcher client server desktop software tool tools toolbox driver drivers data common shared temp cache program programs windows microsoft system service services game games studio office browser editor viewer reader manager helper test user users public default packages plugins runtime core main start home media video music audio photo photos camera mail chat calendar notes explorer notepad paint terminal console control panel security backup recovery network internet online free utility utilities config settings logs bin lib python java javaw node ffmpeg curl git unzip crashpad crashhandler crashreporter engine framework library documents downloads pictures unins000 local roaming google adobe intel amd nvidia realtek").Split(' '));
        static readonly HashSet<string> LegalForm = new HashSet<string>("inc incorporated llc ltd limited gmbh corp corporation co company ag kg ug mbh se sa sas sarl srl spa bv nv ab as oy aps plc pty pte sro zoo ev foundation the".Split(' '));
        static readonly HashSet<string> BuildKind = new HashSet<string>("x64 x86 64bit 32bit win64 win32 version".Split(' '));

        public static string Core(string s) { return Regex.Replace(Regex.Replace((s ?? "").ToLowerInvariant(), @"(?<!\d)\.|\.(?!\d)", ""), @"[^\p{L}\p{N}+#.]", ""); }
        public static bool Usable(string core) { return core.Length >= 4 && core.Count(char.IsLetter) >= 3 && !Generic.Contains(core); }
        // The words of a name without brackets, on request without version and build type too.
        public static string[] Words(string name, bool withVersion)
        {
            var w = Regex.Replace(name ?? "", @"\([^)]*\)|\[[^\]]*\]", " ").Split(new[] { ' ', '\t', '\u00a0' }, StringSplitOptions.RemoveEmptyEntries).Where(x => Core(x) != "").ToArray();
            return withVersion ? w : w.Where((x, i) => i == 0 || !(BuildKind.Contains(Core(x)) || Regex.IsMatch(x, @"^v?\d+(\.\d+)*[a-z]?,?$", RegexOptions.IgnoreCase))).ToArray();
        }
        public static string[] Vendor(string s) { return Words(s, true).Where(x => !LegalForm.Contains(Core(x))).ToArray(); }
        public static string[] WithoutVendor(string[] name, string[] vendor)
        {
            var h = Core(string.Concat(vendor)); if (h != "") for (int i = 1; i < name.Length; i++) if (Core(string.Concat(name.Take(i))) == h) return name.Skip(i).ToArray();
            return name;
        }
        static HashSet<string> NamesOf(Trace s)
        {
            var brief = Words(s.Name, false); var l = new List<string> { string.Concat(brief), string.Concat(Words(s.Name, true)), string.Concat(WithoutVendor(brief, Vendor(s.Vendor))) };
            return new HashSet<string>(l.Concat(s.Exes).Select(Core));
        }

        // ---------- Remember beforehand ----------
        public static Trace Remember(InstalledApp p, IEnumerable<ArpEntry> all)
        {
            var s = new Trace { Name = p.Name ?? "", Vendor = p.Vendor ?? "", Arp = p.Arp, UserOnly = p.Arp.All(a => a.StartsWith(@"ARP\User\", StringComparison.OrdinalIgnoreCase)) }; Action<List<string>, string> add = (l, x) => { if (x != null && !l.Contains(x, StringComparer.OrdinalIgnoreCase)) l.Add(x); };
            var real = LeftoverLocations.Real(); foreach (var e in all.Where(e => p.Arp.Contains(e.Arp, StringComparer.OrdinalIgnoreCase)))
            {
                // Next to an entry for all users too, the one under HKCU only counts for places of the user.
                var only = e.Arp.StartsWith(@"ARP\User\", StringComparison.OrdinalIgnoreCase); Func<string, string> allowed = x => x != null && only && !ForUser(x, real) ? null : x;
                add(s.Folder, allowed(Normal(e.Location))); var icon = Normal(e.Icon); if (icon != null && icon.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) add(s.Exes, Path.GetFileNameWithoutExtension(icon));
                foreach (var o in new[] { FolderOf(e.Icon), FolderOf(ProgramFile(e.Gone)) }) add(s.Direct, allowed(o));
            }
            var names = NamesOf(s);
            foreach (var o in s.Direct.Where(o => !s.Folder.Any(x => In(o, x)))) add(names.Contains(Core(Path.GetFileName(o))) ? s.Folder : s.Alongside, o);
            foreach (var e in all.Where(e => p.Arp.Contains(e.Arp, StringComparer.OrdinalIgnoreCase))) { var g = Normal(ProgramFile(e.Gone)); if (g != null && s.Folder.Any(o => In(g, o))) add(s.Removers, g); }
            // If the folder contains exactly one program with a name of its own, that name can lead to leftovers too.
            foreach (var o in s.Folder)
                try { var n = Directory.GetFiles(o, "*.exe").Select(Path.GetFileNameWithoutExtension).Where(x => Usable(Core(x)) && !Regex.IsMatch(x, "^unins|setup|update|crash|helper", RegexOptions.IgnoreCase)).Take(2).ToList(); if (n.Count == 1) add(s.Exes, n[0]); }
                catch (IOException) { } catch (UnauthorizedAccessException) { }
            return s;
        }

        // Some uninstallers keep deleting in the background when the entry is already gone. It waits until nothing changes in the folders any more.
        public static void WaitUntilQuiet(IEnumerable<Trace> traces, int pause, Action check)
        {
            // An uninstaller cannot delete itself while it is running. Something else does that a few seconds later.
            Action wait = () => { for (int j = 0; j < 10; j++) { check(); Thread.Sleep(pause / 10); } }; for (int i = 0; i < 10 && traces.Any(s => s.Removers.Any(File.Exists)); i++) wait();
            var gate = new BlockList(); var l = traces.SelectMany(s => s.Folder).Where(o => !gate.Closed(o)).ToList(); Func<string> state = () => string.Join("|", l.Select(o => Measure(o, check)));
            var old = state(); for (int i = 0; i < 15; i++) { wait(); var fresh = state(); if (fresh == old) return; old = fresh; }
        }
        // Size in bytes. Linked folders are never entered.
        public static long Measure(string folder, Action check)
        {
            check(); long g = 0; var o = new DirectoryInfo(folder);
            try
            {
                if (!o.Exists || (o.Attributes & FileAttributes.ReparsePoint) != 0) return 0;
                foreach (var f in o.EnumerateFiles()) g += f.Length;
                foreach (var u in o.EnumerateDirectories()) if ((u.Attributes & FileAttributes.ReparsePoint) == 0) g += Measure(u.FullName, check);
            }
            catch (IOException) { } catch (UnauthorizedAccessException) { }
            return g;
        }

        // ---------- Search ----------
        // Only reads. "check" stops with OperationCanceledException. The same search runs once more before deleting: what it no longer finds is left alone.
        public static List<Leftover> Search(IEnumerable<Trace> traces, LeftoverLocations o, List<ArpEntry> all, Action check)
        {
            var d = new Dictionary<string, Leftover>(); var around = new Surroundings(all); Action<Leftover> add = r => { Leftover present; if (!d.TryGetValue(r.K, out present) || (r.Safe && !present.Safe)) d[r.K] = r; };
            foreach (var s in traces.Where(s => !s.Present(all)))
            {
                check(); var anchor = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase); var names = NamesOf(s); var company = Core(string.Concat(Vendor(s.Vendor))); var name = s.Name;
                Func<string, bool> free = p => !around.BlockList.Closed(p) && !around.Foreign(p) && !HasLink(p) && (!s.UserOnly || ForUser(p, o));
                foreach (var p in s.Folder.Where(free)) { var k = Core(Path.GetFileName(p)); if (k != company || !around.Claimed(company)) anchor[p] = Own(p, s, o, names, company); }
                Action<string, bool, Func<string>> folder = (p, safe, reason) => { if (Directory.Exists(p) && free(p)) add(new Leftover { Kind = LeftoverKind.Ordner, FullPath = p, Safe = safe, Reason = reason, Program = name }); };
                foreach (var a in anchor) folder(a.Key, a.Value, () => Localization.T("The program was installed here.", "Hier war das Programm installiert."));
                foreach (var p in s.Alongside) folder(p, false, () => Localization.T("The icon or uninstaller was here.", "Hier lag das Icon oder der Deinstallierer."));

                Func<string> same = () => Localization.T("Same name as the program.", "Heißt wie das Programm."), fromVendor = () => Localization.T("Same name as the publisher. No other installed program is from there.", "Heißt wie der Hersteller. Kein anderes installiertes Programm ist von dort.");
                foreach (var w in o.Folder.Where(w => w.User || !s.UserOnly)) { check(); ByName(Subfolders(w.FullPath), n => Subfolders(Path.Combine(w.FullPath, n)), names, company, around, (u, h) => folder(Path.Combine(w.FullPath, u), false, h ? fromVendor : same)); }
                foreach (var w in o.Software.Where(w => w.User || !s.UserOnly))
                {
                    check(); var x = w.FullPath;
                    ByName(SubKeys(x, null), n => SubKeys(x, n), names, company, around, (u, h) => { if (!BlockList.KeyClosed(x, u, o)) add(new Leftover { Kind = LeftoverKind.Schluessel, Root = x, Sub = u, FullPath = x + "\\" + u, Reason = h ? fromVendor : same, Program = name }); });
                }
                if (anchor.Count > 0) Shortcuts(o, anchor, name, add, check);
            }
            return d.Values.OrderByDescending(r => r.Safe).ThenByDescending(r => r.Kind).ThenBy(r => r.FullPath, LetterGroups.Rule).ToList();
        }

        // An entry under HKCU may only lead to places that belong to the user anyway, or to another drive.
        static bool ForUser(string p, LeftoverLocations o)
        {
            if (o.Folder.Any(x => x.User && In(p, Normal(x.FullPath)))) return true; if (o.Folder.Any(x => !x.User && In(p, Normal(x.FullPath)))) return false;
            return In(p, LeftoverLocations.FullPath(Environment.SpecialFolder.UserProfile)) || !In(p, Path.GetPathRoot(LeftoverLocations.FullPath(Environment.SpecialFolder.Windows)).TrimEnd('\\'));
        }

        // Does the install folder belong only to this program? Some entries name a collective folder such as D:\Spiele or the vendor's folder.
        // Generic and too short names such as D:\Tools prove nothing, even if there is a tools.exe inside.
        static bool Own(string p, Trace s, LeftoverLocations o, HashSet<string> names, string company)
        {
            var k = Core(Path.GetFileName(p)); if (!Usable(k)) return false; if (names.Contains(k)) return true; if (k == company) return false;
            var w = o.Folder.Where(x => x.Programs).Select(x => Normal(x.FullPath)).FirstOrDefault(x => x != null && In(p, x)); if (w == null) return false;
            return p.Substring(w.Length).Count(c => c == '\\') > 1 || s.Direct.Contains(p, StringComparer.OrdinalIgnoreCase);
        }

        // The same for folders and keys: name, vendor\name and vendor. "hit" receives the path and whether it is the vendor.
        static void ByName(List<string> here, Func<string, List<string>> inside, HashSet<string> names, string company, Surroundings around, Action<string, bool> hit)
        {
            Func<string, bool> matches = n => { var k = Core(n); return names.Contains(k) && Usable(k) && !around.Claimed(k); };
            foreach (var n in here)
            {
                if (matches(n)) hit(n, false);
                if (company == "" || Core(n) != company || company == "microsoft") continue;
                var l = inside(n); foreach (var u in l.Where(matches)) hit(n + "\\" + u, false);
                if (Usable(company) && !around.Claimed(company) && !l.Any(u => around.Claimed(Core(u)))) hit(n, true);
            }
        }

        // Everything that points to a file in the old install folder.
        static void Shortcuts(LeftoverLocations o, Dictionary<string, bool> anchor, string program, Action<Leftover> add, Action check)
        {
            Func<string, bool?> hits = command => { var p = Normal(ProgramFile(command)); if (p == null) return null; foreach (var a in anchor) if (p.Length > a.Key.Length && In(p, a.Key)) return a.Value; return null; };
            Func<string> reason = () => Localization.T("Points to the old installation folder.", "Zeigt auf den alten Installationsordner."), portable = () => Localization.T("The portable version can't back this up securely.", "Die portable Version kann das nicht sicher genug sichern."); var isOpen = ValueStore.ToFile(BackupStore.BaseDir); // Every user can change the file next to it.
            foreach (var w in o.Shortcuts) foreach (var f in Links(w, o, check))
            {
                try
                {
                    if (new FileInfo(f).Length > 1048576) continue; var z = Startup.Targets(File.ReadAllBytes(f)).Select(hits).ToList();
                    if (z.Count > 0 && z.All(x => x != null)) add(new Leftover { Kind = LeftoverKind.Verknuepfung, FullPath = f, Safe = z.All(x => x == true), Reason = reason, Program = program });
                }
                catch (IOException) { } catch (UnauthorizedAccessException) { }
            }
            foreach (var w in o.AppPaths) foreach (var n in SubKeys(w, null))
            {
                var t = hits(RegistryAccess.Read(w + "\\" + n, "") as string); if (t != null && !BlockList.KeyClosed(w, n, o)) add(new Leftover { Kind = LeftoverKind.Schluessel, Root = w, Sub = n, FullPath = w + "\\" + n, Safe = t.Value, Reason = reason, Program = program });
            }
            check();
            foreach (var x in Startup.Read(o.Startup, 5000, y => new CheckResult { State = Finding.Open }))
            {
                var e = x; bool? t; if (e.FilePath == null) t = hits(e.Command); else { try { var z = Startup.Targets(File.ReadAllBytes(e.FilePath)).Select(hits).ToList(); t = z.Count > 0 && z.All(y => y != null) ? z.All(y => y == true) : (bool?)null; } catch (IOException) { continue; } catch (UnauthorizedAccessException) { continue; } }
                if (t != null) add(new Leftover { Kind = LeftoverKind.Autostart, FullPath = e.FilePath ?? e.FullPath + "\\" + e.Name, Start = e, Safe = t.Value, Reason = reason, Program = program });
            }
            check();
            if (o.Services != null) foreach (var n in SubKeys(o.Services, null))
            {
                var p = o.Services + "\\" + n; var t = hits(RegistryAccess.Read(p, "ImagePath") as string); if (t == null) continue;
                add(new Leftover { Kind = LeftoverKind.Dienst, Root = o.Services, Sub = n, FullPath = p, Safe = t.Value, Reason = reason, Program = program, ShowOnly = isOpen ? portable : ServiceProtected(n, RegistryAccess.Read(p, "Type"), RegistryAccess.Read(p, "ObjectName") as string) });
            }
            if (o.Rules != null) foreach (var n in Values(o.Rules))
            {
                var m = Regex.Match(RegistryAccess.Read(o.Rules, n) as string ?? "", @"\|App=([^|]+)\|", RegexOptions.IgnoreCase); var t = m.Success ? hits("\"" + m.Groups[1].Value + "\"") : null; if (t == null) continue;
                add(new Leftover { Kind = LeftoverKind.Regel, Root = o.Rules, Sub = n, FullPath = n + " → " + m.Groups[1].Value, Safe = t.Value, Reason = reason, Program = program, ShowOnly = isOpen ? portable : RuleValid(n) ? (Func<string>)null : () => Localization.T("The name of the rule is unusual.", "Der Name der Regel ist ungewöhnlich.") });
            }
            check();
            if (o.Tasks) foreach (var a in ScheduledTask.All(check))
            {
                var t = a.Commands.Select(hits).ToList(); if (t.Count == 0 || t.Any(x => x == null)) continue;
                add(new Leftover { Kind = LeftoverKind.Aufgabe, FullPath = a.FullPath, Task = a, Safe = t.All(x => x == true), Reason = reason, Program = program, ShowOnly = isOpen ? portable : a.Pinned });
            }
        }
        static IEnumerable<string> Links(string folder, LeftoverLocations o, Action check)
        {
            check(); if (HasLink(folder) || o.Startup.Any(x => x.Folder != null && Installation.Same(x.Folder, folder))) yield break; // The startup folder comes with startup.
            var l = new string[0]; try { l = Directory.GetFiles(folder, "*.lnk"); } catch (IOException) { } catch (UnauthorizedAccessException) { }
            foreach (var f in l.Where(f => f.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase))) yield return f;
            foreach (var u in Subfolders(folder)) foreach (var f in Links(Path.Combine(folder, u), o, check)) yield return f;
        }

        // Drivers and services with their own account cannot be brought back reliably from the registry alone.
        internal static Func<string> ServiceProtected(string name, object type, string account)
        {
            if (!Regex.IsMatch(name, @"^[\w .\-{}()$@+]+\z")) return () => Localization.T("The name of the service is unusual.", "Der Name des Dienstes ist ungewöhnlich.");
            if (!(type is int) || ((int)type & 0x30) == 0 || ((int)type & 0xC0) != 0) return () => Localization.T("Drivers can't be restored reliably.", "Treiber lassen sich nicht verlässlich zurückholen.");
            if (!string.IsNullOrEmpty(account) && !Regex.IsMatch(account, @"^(LocalSystem|(\.|NT AUTHORITY)\\(System|LocalSystem|LocalService|NetworkService|Local Service|Network Service))\z", RegexOptions.IgnoreCase)) return () => Localization.T("It uses its own account, and its password can't be backed up.", "Er nutzt ein eigenes Konto, dessen Passwort sich nicht sichern lässt.");
            return null;
        }
        internal static bool RuleValid(string name) { return name.Length > 0 && !name.Any(char.IsControl) && name.IndexOfAny("'‘’‚‛`*?[]".ToCharArray()) < 0; }

        // ---------- Registry, without following links ----------
        [DllImport("advapi32.dll", CharSet = CharSet.Unicode)]
        static extern int RegOpenKeyExW(SafeRegistryHandle k, string name, int kind, int permissions, out SafeRegistryHandle fresh);

        static RegistryKey Pinned(string root, bool write) { string remainder; using (var w = RegistryAccess.Root(root, out remainder)) return w.OpenSubKey(remainder, write); }
        // null if the key does not exist. If it links to another one, it is never opened.
        static RegistryKey Child(RegistryKey k, string name, bool write)
        {
            SafeRegistryHandle h; var c = RegOpenKeyExW(k.Handle, name, 8, (write ? 0xF003F : 0x20019) | 0x100, out h); if (c == 2) return null; if (c != 0) throw new System.ComponentModel.Win32Exception(c);
            var n = RegistryKey.FromHandle(h, RegistryView.Registry64);
            if (RegistryAccess.ReadRaw(n, "SymbolicLinkValue") != null) { n.Dispose(); throw new UserError("This key points to another one. It was left alone.", "Dieser Schlüssel verweist auf einen anderen. Er blieb unverändert."); }
            return n;
        }
        // Walks the path below "root" step by step. "create" creates what is missing.
        static RegistryKey Gone(string root, string sub, bool write, bool create = false)
        {
            var k = Pinned(root, write); if (string.IsNullOrEmpty(sub)) return k;
            foreach (var t in sub.Split('\\'))
            {
                if (k == null) return null;
                using (var old = k) { k = Child(old, t, write); if (k == null && create) { old.CreateSubKey(t).Dispose(); k = Child(old, t, write); } }
            }
            return k;
        }
        static bool Access(Exception x) { return x is UnauthorizedAccessException || x is System.Security.SecurityException || x is IOException || x is System.ComponentModel.Win32Exception || x is UserError; }
        static List<string> SubKeys(string root, string sub) { try { using (var k = Gone(root, sub, false)) if (k != null) return k.GetSubKeyNames().ToList(); } catch (Exception x) { if (!Access(x)) throw; } return new List<string>(); }
        static List<string> Values(string root) { try { using (var k = Pinned(root, false)) if (k != null) return k.GetValueNames().ToList(); } catch (Exception x) { if (!Access(x)) throw; } return new List<string>(); }

        static void Read(RegistryKey k, string sub, List<KeyOld> l, ref int bytes)
        {
            var s = new KeyOld { Unter = sub }; l.Add(s); s.Rechte = OwnPermissions(k);
            foreach (var n in k.GetValueNames())
            {
                var w = n.IndexOf('\0') >= 0 ? null : RegistryAccess.ReadRaw(k, n); if (w == null) throw new UserError("A value could not be backed up. Nothing was deleted here.", "Ein Wert ließ sich nicht sichern. Hier wurde nichts gelöscht.");
                s.Werte.Add(new ValueOld { Name = n, Art = w.Kind, Daten = Convert.ToBase64String(w.Data) }); bytes += w.Data.Length + n.Length * 2 + 16;
            }
            if ((bytes += 64) > AtMost) throw TooLarge();
            foreach (var n in k.GetSubKeyNames()) using (var u = Child(k, n, false)) { if (u == null) throw new UserError("A key could not be backed up. Nothing was deleted here.", "Ein Schlüssel ließ sich nicht sichern. Hier wurde nichts gelöscht."); Read(u, sub + "\\" + n, l, ref bytes); }
        }
        static string OwnPermissions(RegistryKey k)
        {
            var r = k.GetAccessControl(AccessControlSections.Access);
            // Inherited rights come back by themselves when it is brought back.
            return r.AreAccessRulesProtected || r.GetAccessRules(true, false, typeof(System.Security.Principal.SecurityIdentifier)).Count > 0 ? r.GetSecurityDescriptorSddlForm(AccessControlSections.Access) : null;
        }
        // Only adds what is missing. "differs" counts what is there but deviates from the backup. That stays as it is.
        // A locked key does not hold up the others, the first error comes at the end.
        static int Write(LeftoverBackup s, out int differs)
        {
            int fresh = 0, ab = 0; Exception error = null; var latestList = new HashSet<string>(); Action<Action> attempts = perform => { try { perform(); } catch (Exception x) { if (!Access(x)) throw; error = error ?? x; } };
            foreach (var y in s.Schluessel)
            {
                var x = y;
                attempts(() =>
                {
                    var missing = new List<ValueOld>(); bool present;
                    using (var k = Gone(s.Wurzel, x.Unter, false))
                    {
                        present = k != null;
                        foreach (var w in x.Werte) { var j = present ? RegistryAccess.ReadRaw(k, w.Name) : null; if (j == null) missing.Add(w); else if (j.Kind != w.Art || Convert.ToBase64String(j.Data) != w.Daten) ab++; }
                    }
                    if (present && missing.Count == 0) return;
                    using (var k = Gone(s.Wurzel, x.Unter, true, true)) { if (!present) { fresh++; latestList.Add(x.Unter); } foreach (var w in missing) { RegistryAccess.WriteRaw(k, w.Name, new RawValue { Kind = w.Art, Data = Convert.FromBase64String(w.Daten) }); fresh++; } }
                });
            }
            // Rights last and from the inside out, otherwise WUT might lock itself out.
            foreach (var y in Enumerable.Reverse(s.Schluessel).Where(x => x.Rechte != null))
            {
                var x = y;
                attempts(() =>
                {
                    string now; using (var k = Gone(s.Wurzel, x.Unter, false)) { if (k == null) return; now = OwnPermissions(k); }
                    if (now == x.Rechte) return; if (now != null && !latestList.Contains(x.Unter)) { ab++; return; }
                    using (var k = Gone(s.Wurzel, x.Unter, true)) { var r = new RegistrySecurity(); r.SetSecurityDescriptorSddlForm(x.Rechte, AccessControlSections.Access); k.SetAccessControl(r); fresh++; }
                });
            }
            differs = ab; if (error != null) throw new UserError(error.Message, error.Message); return fresh;
        }
        static void DeleteTree(RegistryKey parents, string name)
        {
            using (var k = Child(parents, name, true)) { if (k == null) return; foreach (var n in k.GetSubKeyNames()) DeleteTree(k, n); }
            parents.DeleteSubKey(name, false);
        }
        static void DeleteTree(string root, string sub)
        {
            var i = sub.LastIndexOf('\\'); using (var k = Gone(root, i < 0 ? null : sub.Substring(0, i), true)) if (k != null) DeleteTree(k, sub.Substring(i + 1));
        }
        static bool KeyExists(string root, string sub) { using (var k = Gone(root, sub, false)) return k != null; }

        // ---------- Back up, delete, bring back ----------
        // Tests put something else in here: they never change real services or firewall rules.
        internal static Action<string> serviceGone = name =>
        {
            try { using (var d = new System.ServiceProcess.ServiceController(name)) if (d.Status != System.ServiceProcess.ServiceControllerStatus.Stopped && d.CanStop) { d.Stop(); d.WaitForStatus(System.ServiceProcess.ServiceControllerStatus.Stopped, TimeSpan.FromSeconds(20)); } }
            catch (InvalidOperationException x) { Log.Write(name + ": " + x.Message); } catch (System.ServiceProcess.TimeoutException x) { Log.Write(name + ": " + x.Message); }
            var r = Runner.Start(Runner.System32("sc.exe"), "delete \"" + name + "\"", null); if (r.Code != 0) throw new UserError("The service could not be deleted (code " + r.Code + ").", "Der Dienst ließ sich nicht löschen (Code " + r.Code + ").");
        };
        internal static Action<string, string> treeGone = DeleteTree;
        internal static Action<string> ruleGone = name => Runner.PowerShell("Remove-NetFirewallRule -Name '" + name + "'", null);
        internal static Func<List<ArpEntry>> all = InstalledApps.All;
        internal static Func<string, string> toRecycleBin = RecycleBin.Put;

        // "cuts": only these keys and values of it. The format is the same, bringing back only adds what is missing anyway.
        internal static LeftoverBackup BackUp(Leftover r, List<Spot> cuts = null)
        {
            var s = new LeftoverBackup { Art = r.Kind.ToString(), Wurzel = r.Root, Unter = r.Sub };
            if (r.Kind == LeftoverKind.Aufgabe) { s.Unter = r.FullPath; r.Task.BackUp(s); return s; }
            if (r.Kind == LeftoverKind.Regel) { var w = RegistryAccess.ReadRaw(r.Root, r.Sub); if (w == null) throw Missing(); s.Wert = new ValueOld { Name = r.Sub, Art = w.Kind, Daten = Convert.ToBase64String(w.Data) }; return s; }
            int bytes = 0; s.Schluessel = new List<KeyOld>();
            foreach (var sub in cuts == null ? new[] { r.Sub } : cuts.Where(c => c.Container).Select(c => SubOf(r, c.Id))) using (var k = Gone(r.Root, sub, false)) { if (k == null) throw Missing(); Read(k, sub, s.Schluessel, ref bytes); }
            // The key of a single value stays, so its permissions are not part of the backup.
            if (cuts != null) foreach (var g in cuts.Where(c => !c.Container).GroupBy(c => SubOf(r, c.Id)))
            {
                var o = new KeyOld { Unter = g.Key }; s.Schluessel.Add(o); if ((bytes += 64) > AtMost) throw TooLarge();
                foreach (var c in g) { var w = RegistryValue(r, c.Id); if (w == null) throw Missing(); if ((bytes += w.Data.Length + c.Name.Length * 2 + 16) > AtMost) throw TooLarge(); o.Werte.Add(new ValueOld { Name = c.Name, Art = w.Kind, Daten = Convert.ToBase64String(w.Data) }); }
            }
            return s;
        }
        static UserError TooLarge() { return new UserError("This is too large to back up. Nothing was deleted here.", "Das ist zu groß für die Sicherung. Hier wurde nichts gelöscht."); }
        static UserError Missing() { return new UserError("It is no longer there or has changed. It was left alone.", "Es ist nicht mehr da oder hat sich geändert. Es blieb unverändert."); }
        static bool Exists(LeftoverBackup s)
        {
            if (s.Art == LeftoverKind.Aufgabe.ToString()) return ScheduledTask.Exists(s.Unter);
            return s.Art == LeftoverKind.Regel.ToString() ? RegistryAccess.ReadRaw(s.Wurzel, s.Unter) != null : KeyExists(s.Wurzel, s.Unter);
        }

        // Is everything demonstrably still or again as it is in the backup? What cannot be read counts as no.
        static bool Unchanged(Leftover r, string text, List<Spot> cuts) { try { return Json.Sorted(BackUp(r, cuts)) == text; } catch (Exception x) { Log.Write(r.FullPath + ": " + x.Message); return false; } }

        // Returns the key for the history or null if the recycle bin is the backup.
        static string Remove(Leftover r, List<Spot> cuts = null)
        {
            if (r.Kind == LeftoverKind.Ordner || r.Kind == LeftoverKind.Verknuepfung) { toRecycleBin(r.FullPath); return null; }
            var id = "rest-" + Guid.NewGuid().ToString("N"); if (r.Kind == LeftoverKind.Autostart) { Startup.Delete(r.Start, id); return "l:" + id; }
            var s = BackUp(r, cuts); if (cuts != null && !Known(r, s, cuts)) throw Missing(); var text = Json.Sorted(s); BackupStore.Put(id, s);
            try
            {
                // The backup has to be readable and still match exactly what is there now.
                var back = BackupStore.Fetch<LeftoverBackup>(id); if (back == null || Json.Sorted(back) != text) throw new UserError("The backup is faulty. Nothing was deleted here.", "Die Sicherung ist fehlerhaft. Hier wurde nichts gelöscht."); if (Json.Sorted(BackUp(r, cuts)) != text) throw Missing();
                try
                {
                    if (cuts != null) foreach (var c in cuts) { if (c.Container) treeGone(r.Root, SubOf(r, c.Id)); else using (var k = Gone(r.Root, SubOf(r, c.Id), true)) if (k != null) k.DeleteValue(c.Name, false); } else if (r.Kind == LeftoverKind.Dienst) serviceGone(r.Sub); else if (r.Kind == LeftoverKind.Regel) ruleGone(r.Sub); else r.Task.Delete();
                    // Windows removes a service that somebody still holds open only at the restart.
                    if (cuts != null ? cuts.Any(c => SpotOf(r, c.Id) != null) : r.Kind != LeftoverKind.Dienst && Exists(s)) throw new UserError("Windows did not delete it.", "Windows hat es nicht gelöscht.");
                }
                catch (Exception x)
                {
                    // Half deleted would be worse than not at all.
                    int differs; if (r.Kind == LeftoverKind.Schluessel) try { Write(s, out differs); } catch (Exception y) { Log.Write(r.FullPath + ": " + x); throw new UserError(x.Message + " It could not be put back completely: " + y.Message, x.Message + " Es ließ sich nicht ganz zurückschreiben: " + y.Message); }
                    throw;
                }
            }
            catch (Exception x)
            {
                if (Unchanged(r, text, cuts)) { BackupStore.Delete(id); throw; }
                Log.Write(r.FullPath + ": " + x); BackupStore.Note(r.FullPath, Localization.T("Deleting stopped, backup kept", "Löschen abgebrochen, Sicherung behalten"), Ident + id);
                throw new UserError(x.Message + " The backup is in the history.", x.Message + " Die Sicherung steht im Verlauf.");
            }
            return Ident + id;
        }

        // If something lies in a folder or key that is to go as well, the outer one is enough.
        static List<Leftover> WithoutNested(List<Leftover> l) { return l.Where(r => !l.Any(x => x != r && x.Parts == null && x.FullPath.Length < r.FullPath.Length && In(r.FullPath, x.FullPath) && (x.Kind == LeftoverKind.Ordner || (x.Kind == LeftoverKind.Schluessel && r.Kind == LeftoverKind.Schluessel)))).ToList(); }

        // Without a fresh point nothing is deleted. There is no switch for that.
        public static LeftoverResult Delete(List<Trace> traces, List<Leftover> selection, LeftoverLocations o, Action<string> point, Action<string> row)
        {
            var e = new LeftoverResult(); if (selection.Count == 0) return e; var programs = string.Join(", ", selection.Select(r => r.Program).Distinct());
            row(Localization.T("Creating a restore point …", "Wiederherstellungspunkt wird erstellt …"));
            try { point(Project.Name + Localization.T(": before deleting leftovers of ", ": vor dem Löschen der Reste von ") + programs); }
            catch (Exception x) { Log.Write(Localization.T("Restore point: ", "Wiederherstellungspunkt: ") + x); throw new UserError("Nothing was deleted, because there is no fresh restore point. " + x.Message, "Es wurde nichts gelöscht, weil es keinen frischen Wiederherstellungspunkt gibt. " + x.Message); }
            row(Localization.T("Checking the leftovers again …", "Die Reste werden noch einmal geprüft …"));
            var now = Search(traces, o, all(), () => { }).ToDictionary(r => r.K);
            foreach (var r in WithoutNested(selection).OrderBy(r => r.Kind))
            {
                row(r.FullPath); e.Total += r.Parts == null ? 1 : r.Parts.Count; var left = new List<KeyValuePair<string, string>>();
                Action still = () => { var present = all(); if (traces.Any(s => s.Name == r.Program && s.Present(present))) throw new UserError("The program is installed again. Nothing was deleted here.", "Das Programm ist wieder installiert. Hier wurde nichts gelöscht."); };
                Action<string> note = k =>
                {
                    if (k == null) e.Bin = true; BackupStore.Note(Title(r), k == null ? Localization.T("Leftover moved to the Recycle Bin", "Rest in den Papierkorb verschoben") : Localization.T("Leftover deleted", "Rest gelöscht"), k); Log.Write(Localization.T("Leftover deleted: ", "Rest gelöscht: ") + Title(r));
                };
                try
                {
                    Leftover q; still(); if (!now.TryGetValue(r.K, out q) || r.Seen == null) throw Missing(); if (q.ShowOnly != null) throw new UserError(q.ShowOnly(), q.ShowOnly());
                    // What counts is how it looked when it was shown.
                    q.Seen = r.Seen; if (!q.Container) { if (!r.Seen.Contains(State(q))) throw Missing(); note(Remove(q)); e.Gone++; }
                    else e.Gone += RemoveParts(q, r.Parts ?? new List<LeftoverPart> { new LeftoverPart { Id = q.FullPath } }, left, still, note);
                }
                catch (Exception x) { Log.Write(r.FullPath + ": " + x); left.Insert(0, new KeyValuePair<string, string>(r.FullPath, x.Message)); }
                if (left.Count > 0) e.Error.Add(r.FullPath + "\n" + Stayed(r, left));
            }
            return e;
        }

        public static LeftoverBackup BackedUp(string id) { return BackupStore.Fetch<LeftoverBackup>(id); }
        public static bool NeedsRestart(LeftoverBackup s) { return s.Art == LeftoverKind.Dienst.ToString() || s.Art == LeftoverKind.Regel.ToString(); }
        public static void Fetch(string id, LeftoverLocations o)
        {
            var s = BackedUp(id); if (s == null) throw new UserError("There is no backup for this entry anymore.", "Für diesen Eintrag gibt es keine Sicherung mehr.");
            var kind = (LeftoverKind)Enum.Parse(typeof(LeftoverKind), s.Art); var system = kind == LeftoverKind.Dienst || kind == LeftoverKind.Regel || kind == LeftoverKind.Aufgabe;
            // A modified backup too may only write where WUT can have deleted something.
            if ((system && ValueStore.ToFile(BackupStore.BaseDir)) || (kind == LeftoverKind.Schluessel && BlockList.KeyClosed(s.Wurzel, s.Unter, o)) || (kind == LeftoverKind.Dienst && (s.Wurzel != o.Services || ServiceProtected(s.Unter, 16, null) != null)) || (kind == LeftoverKind.Regel && s.Wurzel != o.Rules) || (s.Schluessel != null && s.Schluessel.Any(x => !In(x.Unter, s.Unter)))) throw new UserError("The backup is not valid.", "Die Sicherung ist nicht gültig.");
            int differs = 0; var present = Exists(s);
            // After a cancelled deletion a part of a key can be missing. Then only the missing part is added.
            if (present && (kind != LeftoverKind.Schluessel || Write(s, out differs) == 0)) throw new UserError("It already exists again and was not overwritten. If it was a service, restart your PC first.", "Es ist schon wieder da und wurde nicht überschrieben. War es ein Dienst, starte erst den PC neu.");
            if (present) { if (differs > 0) throw new UserError("What was missing is back. Anything that is different now was not overwritten, and the backup is kept.", "Was fehlte, ist wieder da. Was jetzt anders ist, wurde nicht überschrieben, und die Sicherung bleibt."); BackupStore.Delete(id); return; }
            if (kind == LeftoverKind.Aufgabe) ScheduledTask.Fetch(s);
            else if (kind == LeftoverKind.Regel) RegistryAccess.WriteRaw(s.Wurzel, s.Wert.Name, new RawValue { Kind = s.Wert.Art, Data = Convert.FromBase64String(s.Wert.Daten) });
            else try { Write(s, out differs); } catch { DeleteTree(s.Wurzel, s.Unter); throw; }
            BackupStore.Delete(id);
        }
    }

    // A scheduled task through the Windows interface. Its XML is the same backup as when exporting in Task Scheduler.
    public class ScheduledTask
    {
        public string FullPath, Xml, Account; public List<string> Commands = new List<string>(); public int Logon; public Func<string> Pinned;
        dynamic task;

        public static ScheduledTask Read(string path, string xml)
        {
            var a = new ScheduledTask { FullPath = path, Xml = xml }; var x = XDocument.Parse(xml).Root; Func<XElement, string, XElement> child = (e, n) => e == null ? null : e.Elements().FirstOrDefault(y => y.Name.LocalName == n);
            var action = child(x, "Actions"); if (action == null || action.Elements().Any(e => e.Name.LocalName != "Exec")) return a; // Also starts something other than programs.
            a.Commands = action.Elements().Select(e => child(e, "Command")).Select(e => e == null ? "" : e.Value).ToList();
            var who = child(child(x, "Principals"), "Principal"); var account = child(who, "UserId"); var kind = child(who, "LogonType"); a.Account = account == null ? null : account.Value;
            if (child(who, "GroupId") != null) a.Logon = 4;
            else if (a.Account != null && Regex.IsMatch(a.Account, @"^(S-1-5-(18|19|20)|(NT AUTHORITY\\)?(SYSTEM|LOCAL SERVICE|NETWORK SERVICE|LocalService|NetworkService))\z", RegexOptions.IgnoreCase)) a.Logon = 5;
            else if (kind != null && kind.Value == "InteractiveToken") a.Logon = 3;
            else a.Pinned = () => Localization.T("It runs with a saved sign-in that can't be backed up.", "Sie läuft mit einer gespeicherten Anmeldung, die sich nicht sichern lässt.");
            return a;
        }

        static dynamic Scheduler() { dynamic p = Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service")); p.Connect(); return p; }
        public static List<ScheduledTask> All(Action check)
        {
            var l = new List<ScheduledTask>();
            try { Collect(Scheduler().GetFolder("\\"), l, check); }
            catch (OperationCanceledException) { throw; } catch (Exception x) { Log.Write(Localization.T("Scheduled tasks: ", "Geplante Aufgaben: ") + x.Message); }
            return l;
        }
        static void Collect(dynamic folder, List<ScheduledTask> l, Action check)
        {
            check();
            foreach (dynamic t in folder.GetTasks(1))
                try { ScheduledTask a = Read((string)t.Path, (string)t.Xml); a.task = t; l.Add(a); } catch (System.Xml.XmlException) { } catch (COMException) { } catch (IOException) { } catch (UnauthorizedAccessException) { }
            foreach (dynamic o in folder.GetFolders(0)) if (!((string)o.Path).Equals(@"\Microsoft", StringComparison.OrdinalIgnoreCase)) Collect(o, l, check);
        }
        static string Folder(string path) { var i = path.LastIndexOf('\\'); return i < 1 ? "\\" : path.Substring(0, i); }
        static string Name(string path) { return path.Substring(path.LastIndexOf('\\') + 1); }

        internal void BackUp(LeftoverBackup s)
        {
            s.Xml = (string)task.Xml; s.Rechte = (string)task.GetSecurityDescriptor(4); s.Konto = Account; s.Anmeldung = Logon; if (s.Xml != Xml) throw new UserError("The task has changed. It was left alone.", "Die Aufgabe hat sich geändert. Sie blieb unverändert.");
            Check(s); // Windows says in advance whether it accepts this backup again.
        }
        internal static void Check(LeftoverBackup s) { Register(Scheduler().GetFolder("\\"), Name(s.Unter), s, 1); }
        // 1 only checks, 2 creates and never overwrites.
        static void Register(dynamic folder, string name, LeftoverBackup s, int kind) { folder.RegisterTask(name, s.Xml, kind, s.Anmeldung == 5 ? s.Konto : null, null, s.Anmeldung, kind == 1 ? null : s.Rechte); }
        internal void Delete() { Scheduler().GetFolder(Folder(FullPath)).DeleteTask(Name(FullPath), 0); }
        internal static bool Exists(string path)
        {
            try { return Scheduler().GetFolder(Folder(path)).GetTask(Name(path)) != null; } catch (FileNotFoundException) { return false; } catch (DirectoryNotFoundException) { return false; }
        }
        internal static void Fetch(LeftoverBackup s)
        {
            var p = Scheduler(); dynamic o; try { o = p.GetFolder(Folder(s.Unter)); } catch (IOException) { o = p.GetFolder("\\").CreateFolder(Folder(s.Unter), null); }
            Register(o, Name(s.Unter), s, 2);
        }
    }

    // Moves to the recycle bin and never deletes permanently.
    public static class RecycleBin
    {
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern SafeFileHandle CreateFileW(string path, uint access, int divide, IntPtr security, int kind, uint attribute, IntPtr template);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern int GetFinalPathNameByHandleW(SafeFileHandle h, StringBuilder path, int length, int kind);
        [DllImport("shell32.dll", CharSet = CharSet.Unicode, PreserveSig = false)]
        static extern void SHCreateItemFromParsingName(string path, IntPtr bind, ref Guid iid, [MarshalAs(UnmanagedType.Interface)] out IShellItem item);

        // Holds all folders above an entry: meanwhile they can neither be renamed nor deleted, and the own file in the innermost one prevents it from being turned into a link.
        // Otherwise a program without admin rights could swap a folder between checking and deleting and steer WUT to protected files.
        internal sealed class Hold : IDisposable
        {
            readonly List<SafeFileHandle> handles = new List<SafeFileHandle>();
            public Hold(string path)
            {
                try
                {
                    var parents = Path.GetDirectoryName(path); var l = new List<string>(); for (var o = parents; o != null; o = Path.GetDirectoryName(o)) l.Insert(0, o);
                    foreach (var o in l) { Take(CreateFileW(o, 1, 3, IntPtr.Zero, 3, 0x02200000, IntPtr.Zero)); if (o.Length > 3 && (File.GetAttributes(o) & FileAttributes.ReparsePoint) != 0) throw Redirected(); }
                    var file = Path.Combine(parents, "wut-" + Guid.NewGuid().ToString("N") + ".tmp"); var h = Take(CreateFileW(file, 0x40010000, 0, IntPtr.Zero, 1, 0x04000102, IntPtr.Zero));
                    var b = new StringBuilder(32768); if (GetFinalPathNameByHandleW(h, b, b.Capacity, 0) == 0 || !b.ToString().Equals(@"\\?\" + file, StringComparison.OrdinalIgnoreCase)) throw Redirected();
                }
                catch { Dispose(); throw; }
            }
            SafeFileHandle Take(SafeFileHandle h) { var c = Marshal.GetLastWin32Error(); if (h.IsInvalid) throw new System.ComponentModel.Win32Exception(c); handles.Add(h); return h; }
            public void Dispose() { for (int i = handles.Count - 1; i >= 0; i--) handles[i].Dispose(); }
        }
        static UserError Redirected() { return new UserError("The path leads somewhere else. It was left alone.", "Der Pfad führt woandershin. Es blieb unverändert."); }

        // Returns the new place in the recycle bin.
        public static string Put(string path)
        {
            var p = Leftovers.Normal(path); var link = p != null && p.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase) && File.Exists(p);
            if (p == null || (!link && new BlockList().Closed(p))) throw new UserError("This place is protected. It was left alone.", "Dieser Ort ist geschützt. Er blieb unverändert.");
            string location = null; Exception error = null;
            var t = new Thread(() => { try { using (new Hold(p)) { if (Leftovers.HasLink(p)) throw Redirected(); location = Move(p); } } catch (Exception x) { error = x; } }); t.SetApartmentState(ApartmentState.STA); t.IsBackground = true; t.Start(); t.Join();
            if (error != null) { if (error is UserError) throw error; throw new InvalidOperationException(error.Message, error); }
            return location;
        }
        static string Move(string p)
        {
            IShellItem item; var iid = typeof(IShellItem).GUID; SHCreateItemFromParsingName(p, IntPtr.Zero, ref iid, out item);
            var perform = (IFileOperation)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("3AD05575-8857-4850-9277-11B85BDB8E09"))); var listen = new Listener(); int hr;
            try
            {
                perform.SetOperationFlags(0x00080000 | 0x2000 | 0x40 | 0x10 | 0x400 | 0x4); // only recycle bin, without connected files, undo, without questions, error windows and progress
                perform.DeleteItem(item, listen); hr = perform.PerformOperations();
            }
            finally { Marshal.FinalReleaseComObject(perform); Marshal.FinalReleaseComObject(item); }
            if (listen.Permanent) throw new UserError("It doesn't fit into the Recycle Bin, or the Recycle Bin is turned off. WUT never deletes it for good, so it was left alone.", "Es passt nicht in den Papierkorb, oder der Papierkorb ist ausgeschaltet. Endgültig löscht WUT es nie, deshalb blieb es liegen.");
            if (File.Exists(p) || Directory.Exists(p) || listen.Location == null) throw new UserError("It could not be moved to the Recycle Bin completely. A file may still be in use. (code 0x" + (listen.Code != 0 ? listen.Code : hr).ToString("X8") + ")", "Es ließ sich nicht vollständig in den Papierkorb verschieben. Vielleicht ist noch eine Datei in Benutzung. (Code 0x" + (listen.Code != 0 ? listen.Code : hr).ToString("X8") + ")");
            return listen.Location;
        }

        // Windows asks here before every deletion. Without the flag for the recycle bin it would be permanent, then WUT stops.
        internal class Listener : IFileOperationProgressSink
        {
            public bool Permanent; public int Code; public string Location;
            public int PreDeleteItem(uint kind, IShellItem x) { if ((kind & 0x80) != 0) return 0; Permanent = true; return unchecked((int)0x80004004); }
            public int PostDeleteItem(uint kind, IShellItem x, int hr, IShellItem fresh) { if (hr < 0) Code = hr; if (fresh != null) { string s; if (fresh.GetDisplayName(0x80058000, out s) == 0) Location = s; } return 0; }
            public int StartOperations() { return 0; } public int FinishOperations(int hr) { return 0; }
            public int PreRenameItem(uint kind, IShellItem x, string n) { return 0; } public int PostRenameItem(uint kind, IShellItem x, string n, int hr, IShellItem fresh) { return 0; }
            public int PreMoveItem(uint kind, IShellItem x, IShellItem target, string n) { return 0; } public int PostMoveItem(uint kind, IShellItem x, IShellItem target, string n, int hr, IShellItem fresh) { return 0; }
            public int PreCopyItem(uint kind, IShellItem x, IShellItem target, string n) { return 0; } public int PostCopyItem(uint kind, IShellItem x, IShellItem target, string n, int hr, IShellItem fresh) { return 0; }
            public int PreNewItem(uint kind, IShellItem target, string n) { return 0; } public int PostNewItem(uint kind, IShellItem target, string n, string template, uint attribute, int hr, IShellItem fresh) { return 0; }
            public int UpdateProgress(uint everything, uint done) { return 0; } public int ResetTimer() { return 0; } public int PauseTimer() { return 0; } public int ResumeTimer() { return 0; }
        }

        [ComImport, Guid("43826D1E-E718-42EE-BC55-A1E261C37BFE"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        internal interface IShellItem
        {
            [PreserveSig] int BindToHandler(IntPtr bind, ref Guid what, ref Guid iid, out IntPtr p);
            [PreserveSig] int GetParent(out IShellItem x);
            [PreserveSig] int GetDisplayName(uint kind, [MarshalAs(UnmanagedType.LPWStr)] out string name);
            [PreserveSig] int GetAttributes(uint mask, out uint attribute);
            [PreserveSig] int Compare(IShellItem x, uint kind, out int result);
        }
        [ComImport, Guid("04B0F1A7-9490-44BC-96E1-4296A31252E2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        internal interface IFileOperationProgressSink
        {
            [PreserveSig] int StartOperations();
            [PreserveSig] int FinishOperations(int hr);
            [PreserveSig] int PreRenameItem(uint kind, IShellItem x, [MarshalAs(UnmanagedType.LPWStr)] string n);
            [PreserveSig] int PostRenameItem(uint kind, IShellItem x, [MarshalAs(UnmanagedType.LPWStr)] string n, int hr, IShellItem fresh);
            [PreserveSig] int PreMoveItem(uint kind, IShellItem x, IShellItem target, [MarshalAs(UnmanagedType.LPWStr)] string n);
            [PreserveSig] int PostMoveItem(uint kind, IShellItem x, IShellItem target, [MarshalAs(UnmanagedType.LPWStr)] string n, int hr, IShellItem fresh);
            [PreserveSig] int PreCopyItem(uint kind, IShellItem x, IShellItem target, [MarshalAs(UnmanagedType.LPWStr)] string n);
            [PreserveSig] int PostCopyItem(uint kind, IShellItem x, IShellItem target, [MarshalAs(UnmanagedType.LPWStr)] string n, int hr, IShellItem fresh);
            [PreserveSig] int PreDeleteItem(uint kind, IShellItem x);
            [PreserveSig] int PostDeleteItem(uint kind, IShellItem x, int hr, IShellItem fresh);
            [PreserveSig] int PreNewItem(uint kind, IShellItem target, [MarshalAs(UnmanagedType.LPWStr)] string n);
            [PreserveSig] int PostNewItem(uint kind, IShellItem target, [MarshalAs(UnmanagedType.LPWStr)] string n, [MarshalAs(UnmanagedType.LPWStr)] string template, uint attribute, int hr, IShellItem fresh);
            [PreserveSig] int UpdateProgress(uint everything, uint done);
            [PreserveSig] int ResetTimer();
            [PreserveSig] int PauseTimer();
            [PreserveSig] int ResumeTimer();
        }
        [ComImport, Guid("947AAB5F-0A5C-4C13-B4D6-4BF7836FC9F8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IFileOperation
        {
            uint Advise(IFileOperationProgressSink listen);
            void Unadvise(uint number);
            void SetOperationFlags(uint kind);
            void SetProgressMessage([MarshalAs(UnmanagedType.LPWStr)] string text);
            void SetProgressDialog(IntPtr dialog);
            void SetProperties(IntPtr values);
            void SetOwnerWindow(IntPtr window);
            void ApplyPropertiesToItem(IShellItem x);
            void ApplyPropertiesToItems(IntPtr l);
            void RenameItem(IShellItem x, [MarshalAs(UnmanagedType.LPWStr)] string n, IFileOperationProgressSink listen);
            void RenameItems(IntPtr l, [MarshalAs(UnmanagedType.LPWStr)] string n);
            void MoveItem(IShellItem x, IShellItem target, [MarshalAs(UnmanagedType.LPWStr)] string n, IFileOperationProgressSink listen);
            void MoveItems(IntPtr l, IShellItem target);
            void CopyItem(IShellItem x, IShellItem target, [MarshalAs(UnmanagedType.LPWStr)] string n, IFileOperationProgressSink listen);
            void CopyItems(IntPtr l, IShellItem target);
            void DeleteItem(IShellItem x, IFileOperationProgressSink listen);
            void DeleteItems(IntPtr l);
            void NewItem(IShellItem target, uint attribute, [MarshalAs(UnmanagedType.LPWStr)] string n, [MarshalAs(UnmanagedType.LPWStr)] string template, IFileOperationProgressSink listen);
            [PreserveSig] int PerformOperations();
            [PreserveSig] int GetAnyOperationsAborted(out bool yes);
        }
    }
}
