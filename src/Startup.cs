// Startup: read entries, detect broken ones, switch, delete and bring them back from the backup.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Media;
using Microsoft.Win32;

namespace WinUtilityTools
{
    public enum Finding { Good, Broken, Open } // Open: cannot be said for sure and therefore never counts as broken.
    public class CheckResult { public Finding State; public Func<string> Reason; public string Exe, Remainder = ""; }

    // A place Windows starts things from: a Run key or a folder. "Approval" is the key in which Windows remembers on and off.
    public class StartupLocation { public string FullPath, Folder, Approval; public Func<string> Source; }

    public class StartupEntry
    {
        public string Name, Command, Approval, Exe;
        public string FullPath, FilePath, Stamp; // Run key or file, plus the state when it was read
        public RawValue Raw;
        public Func<string> Source, Reason;
        public bool On;
        public Finding State;
        public ImageSource Picture;
        public bool Broken { get { return State == Finding.Broken; } }
        public string Key { get { return Approval + "|" + Name; } }
        public string Display { get { return string.IsNullOrWhiteSpace(Name) ? Localization.T("(Default)", "(Standard)") : Name; } }
    }

    // Everything needed to bring a deleted entry back exactly as it was.
    public class StartupBackup
    {
        // Stored as JSON, so the member names stay German.
        public string Zeit, Name, Befehl, Freigabe, FreiWert, Pfad, Wert, Datei, Summe;
        public int Art, FreiArt;
    }

    // The entry is no longer the one that was queued. It drops out of the job.
    public class OutdatedException : InvalidOperationException { public OutdatedException(UserError m) : base(null, m) { } public override string Message { get { return InnerException.Message; } } }

    public static class Startup
    {
        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        const string Free = @"\Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\";

        internal static StartupLocation[] Locations()
        {
            Func<string> all = () => Localization.T("For all users", "Für alle Benutzer"), folder = () => Localization.T("Startup folder", "Autostart-Ordner");
            Func<Environment.SpecialFolder, string> o = x => Environment.GetFolderPath(x, Environment.SpecialFolderOption.DoNotVerify);
            return new[]
            {
                new StartupLocation { FullPath = @"HKCU\" + RunKey, Approval = "HKCU" + Free + "Run", Source = () => Localization.T("Only for you", "Nur für dich") },
                new StartupLocation { FullPath = @"HKLM\" + RunKey, Approval = "HKLM" + Free + "Run", Source = all },
                new StartupLocation { FullPath = @"HKLM\SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Run", Approval = "HKLM" + Free + "Run32", Source = all },
                new StartupLocation { Folder = o(Environment.SpecialFolder.Startup), Approval = "HKCU" + Free + "StartupFolder", Source = folder },
                new StartupLocation { Folder = o(Environment.SpecialFolder.CommonStartup), Approval = "HKLM" + Free + "StartupFolder", Source = folder }
            };
        }

        // Every check runs on its own. One that takes too long, for example a folder that points to the network, does not hold up the others and counts as not checkable.
        public static List<StartupEntry> Read(IEnumerable<StartupLocation> locations = null, int waiting = 5000, Func<StartupEntry, CheckResult> check = null)
        {
            var l = new List<StartupEntry>(); check = check ?? Check;
            foreach (var x in locations ?? Locations())
            {
                var o = x; if (o.FullPath != null) { Run(l, o); continue; }
                var t = Beside(() => Folder(o)); if (Task.WaitAny(new Task[] { t }, waiting) == 0) l.AddRange(t.GetAwaiter().GetResult()); else Log.Write(Localization.T("A startup folder does not respond.", "Ein Autostart-Ordner antwortet nicht."));
            }
            var ask = l.Select(e => Beside(() =>
            {
                try { var p = check(e); return Tuple.Create(p, p.State == Finding.Good ? IconStore.Load(p.Exe) : null); }
                catch (Exception x) { Log.Write(Localization.T("Startup check: ", "Autostart-Prüfung: ") + x); return Tuple.Create(IsOpen(() => Localization.T("The check failed.", "Die Prüfung ist fehlgeschlagen.")), (ImageSource)null); }
            })).ToArray();
            Task.WaitAll(ask, waiting);
            for (int i = 0; i < l.Count; i++)
            {
                var p = ask[i].IsCompleted ? ask[i].Result : Tuple.Create(IsOpen(() => Localization.T("The location does not respond.", "Der Ort antwortet nicht.")), (ImageSource)null);
                l[i].State = p.Item1.State; l[i].Reason = p.Item1.Reason; l[i].Exe = p.Item1.Exe; l[i].Picture = p.Item2;
            }
            // The default value of a key has no name. It only counts if it is broken.
            return l.Where(e => e.Name.Length > 0 || e.Broken).OrderBy(e => e.Name, LetterGroups.Rule).ToList();
        }
        static Task<T> Beside<T>(Func<T> f) { return Task.Factory.StartNew(f, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default); }

        static void Run(List<StartupEntry> l, StartupLocation o)
        {
            string remainder; string[] names;
            using (var w = RegistryAccess.Root(o.FullPath, out remainder)) using (var k = w.OpenSubKey(remainder)) { if (k == null) return; names = k.GetValueNames(); }
            foreach (var n in names)
            {
                var r = RegistryAccess.ReadRaw(o.FullPath, n); if (r == null) continue;
                l.Add(new StartupEntry { Name = n, FullPath = o.FullPath, Raw = r, Stamp = r.Stamp, Command = r.Text ?? "", Source = o.Source, Approval = o.Approval, On = IsOn(RegistryAccess.Read(o.Approval, n) as byte[]) });
            }
        }

        static List<StartupEntry> Folder(StartupLocation o)
        {
            var l = new List<StartupEntry>(); if (!Directory.Exists(o.Folder)) return l;
            foreach (var f in Directory.GetFiles(o.Folder).Where(x => !x.EndsWith("desktop.ini", StringComparison.OrdinalIgnoreCase)))
            {
                var n = Path.GetFileName(f);
                l.Add(new StartupEntry { Name = n, Command = f, FilePath = f, Stamp = FileStamp(f), Source = o.Source, Approval = o.Approval, On = IsOn(RegistryAccess.Read(o.Approval, n) as byte[]) });
            }
            return l;
        }
        static string FileStamp(string f) { var i = new FileInfo(f); return i.Exists ? i.Length + ":" + i.LastWriteTimeUtc.Ticks : null; }

        // Same storage as in Task Manager: even first byte = on, odd = off.
        public static bool IsOn(byte[] b) { return b == null || b.Length == 0 || b[0] % 2 == 0; }
        public static byte[] Value(bool on)
        {
            var b = new byte[12];
            b[0] = (byte)(on ? 2 : 3);
            if (!on) BitConverter.GetBytes(DateTime.Now.ToFileTime()).CopyTo(b, 4);
            return b;
        }
        public static void Set(StartupEntry e, bool on) { RegistryAccess.Write(e.Approval, e.Name, Value(on), RegistryValueKind.Binary); }

        // ---------- Detect ----------
        static CheckResult IsOpen(Func<string> reason) { return new CheckResult { State = Finding.Open, Reason = reason }; }
        static CheckResult Broken(Func<string> reason) { return new CheckResult { State = Finding.Broken, Reason = reason }; }
        static CheckResult Network() { return IsOpen(() => Localization.T("It is on the network.", "Liegt im Netzwerk.")); }
        static CheckResult NoFile() { return IsOpen(() => Localization.T("It opens an app or an address, not a file.", "Öffnet eine App oder Adresse, keine Datei.")); }
        static CheckResult Empty() { return Broken(() => Localization.T("The command is empty.", "Der Befehl ist leer.")); }

        public static CheckResult Check(StartupEntry e)
        {
            if (e.FilePath != null)
            {
                if (e.FilePath.StartsWith(@"\\") || Drive(e.FilePath) == DriveType.Network) return Network();
                if (!e.FilePath.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase)) return new CheckResult { Exe = e.FilePath };
                byte[] b; try { b = File.ReadAllBytes(e.FilePath); } catch (IOException) { return Access(); } catch (UnauthorizedAccessException) { return Access(); }
                var p = Shortcut(b); if (p.State == Finding.Good) p.Exe = e.FilePath; return p;
            }
            // Windows only starts text (REG_SZ and REG_EXPAND_SZ).
            if (e.Raw.Kind == 1 || e.Raw.Kind == 2) return Command(e.Raw.Text);
            if (e.Raw.Kind == 7) return IsOpen(() => Localization.T("The entry has an unusual type.", "Der Eintrag hat einen ungewöhnlichen Typ."));
            return Broken(() => Localization.T("The entry contains no readable command.", "Der Eintrag enthält keinen lesbaren Befehl."));
        }

        public static CheckResult Command(string command)
        {
            var s = Environment.ExpandEnvironmentVariables(command ?? "").Trim();
            if (s.Trim('"', ' ', '\t').Length == 0) return Empty();
            var f = Find(s); if (f.State == Finding.Good) return Following(f.Exe, f.Remainder);
            // %ProgramFiles% is a different folder for 32-bit programs than for WUT.
            var differs = Regex.Replace(command, "%((?:Common)?ProgramFiles)%", "%$1(x86)%", RegexOptions.IgnoreCase);
            return f.State == Finding.Broken && differs != command && Find(Environment.ExpandEnvironmentVariables(differs).Trim()).State != Finding.Broken ? Bitness() : f;
        }

        // Some programs only start another one. That is only checked if its path is stated unambiguously.
        static CheckResult Following(string exe, string arguments)
        {
            var inside = Inner(Path.GetFileNameWithoutExtension(exe).ToLowerInvariant(), Environment.ExpandEnvironmentVariables(arguments).Trim());
            if (inside != null && Regex.IsMatch(inside, @"^""?([A-Za-z]:[\\/]|\\\\)")) { var g = Find(inside); if (g.State != Finding.Good) return g; }
            return new CheckResult { Exe = exe };
        }
        static string Inner(string host, string a)
        {
            Match m;
            switch (host)
            {
                case "rundll32": m = Regex.Match(a, @"^(""[^""]+\.(?:dll|cpl|ocx)""|[^"",]+?\.(?:dll|cpl|ocx)(?=[,\s]|$))", RegexOptions.IgnoreCase); return m.Success ? m.Value : null;
                case "wscript": case "cscript": return Regex.Replace(a, @"^(//\S+\s+)+", "");
                case "powershell": case "pwsh":
                    m = Regex.Match(a, @"(?:^|\s)-f(?:i|il|ile)?\s+(.+)$", RegexOptions.IgnoreCase);
                    return m.Success && !Regex.IsMatch(a.Substring(0, m.Index), @"(^|\s)-(c\w*|e|ec|en\w*)\s", RegexOptions.IgnoreCase) ? m.Groups[1].Value : null;
                case "cmd":
                    m = Regex.Match(a, @"^(?:/[abdqsuefv](?::\w+)?\s+)*/[ck]\s*(.+)$", RegexOptions.IgnoreCase | RegexOptions.Singleline); if (!m.Success) return null;
                    var r = m.Groups[1].Value.Trim(); if (r.IndexOfAny(new[] { '&', '|', '<', '>', '^', '%', '!' }) >= 0) return null;
                    if (r.StartsWith("\"\"") && r.EndsWith("\"") && r.Length > 3) r = r.Substring(1, r.Length - 2);
                    r = Regex.Replace(r, @"^@?call\s+", "", RegexOptions.IgnoreCase); m = Regex.Match(r, @"^start\s+(?:""[^""]*""\s*)?(?:/[a-z]+\s+)*(.*)$", RegexOptions.IgnoreCase);
                    return m.Success ? m.Groups[1].Value : r;
                default: return null;
            }
        }

        const string Extensions = "exe|com|bat|cmd|scr|pif|vbs|vbe|js|jse|wsf|ps1|lnk|dll|cpl|ocx|hta|msi|jar";
        static readonly string[] Executable = { ".exe", ".com", ".bat", ".cmd" };

        // Finds the program at the start of a command. Without quotation marks it is open where the path ends: Windows then tries every space, so WUT does too.
        static CheckResult Find(string s)
        {
            var m = Regex.Match(s, "^\"([^\"]*)\"?(.*)$", RegexOptions.Singleline); var header = (m.Success ? m.Groups[1].Value : s).Trim(); var back = m.Success ? m.Groups[2].Value : "";
            if (header.Length == 0) return IsOpen(() => Localization.T("The command is unusual.", "Der Befehl ist ungewöhnlich."));
            if (Regex.IsMatch(header, @"^\\(\\|\?)\?\\[A-Za-z]:\\")) header = header.Substring(4);
            if (header.StartsWith(@"\\")) return Network();
            if (Regex.IsMatch(header, @"^[A-Za-z]:[\\/]")) return Absolute(header, back);
            if (Regex.IsMatch(header, @"^(::|[A-Za-z][A-Za-z0-9+.-]+:)")) return NoFile();
            var word = Regex.Match(header, @"^\S+").Value;
            if (Regex.IsMatch(word, "%[^%]+%")) return Variable();
            if (word.IndexOfAny(new[] { '\\', '/', ':' }) >= 0) return IsOpen(() => Localization.T("The path is incomplete.", "Der Pfad ist unvollständig."));
            return Named(header, back, m.Success ? header : word);
        }
        static CheckResult Variable() { return IsOpen(() => Localization.T("It contains an unknown variable.", "Enthält eine unbekannte Variable.")); }
        static CheckResult Access() { return IsOpen(() => Localization.T("Windows denies access.", "Windows verweigert den Zugriff.")); }

        static IEnumerable<string> Prefixes(string s)
        {
            var locations = Regex.Matches(s, @"(?<=\S)(?=\s|$)|(?<=\.(" + Extensions + @"))(?![\w.])", RegexOptions.IgnoreCase).Cast<Match>().Select(x => x.Index).Distinct().Take(100);
            return locations.Select(i => s.Substring(0, i));
        }
        static IEnumerable<string> WithExtension(string p) { return new[] { p }.Concat(Regex.IsMatch(p, @"\.(" + Extensions + ")$", RegexOptions.IgnoreCase) ? new string[0] : Executable.Select(x => p + x)); }

        static CheckResult Absolute(string header, string back)
        {
            var kind = Drive(header); if (kind == DriveType.Network) return Network();
            if (kind == DriveType.NoRootDirectory || kind == DriveType.Unknown) return IsOpen(() => Localization.T("Drive " + header[0] + ": is not available right now.", "Laufwerk " + header[0] + ": ist gerade nicht vorhanden."));
            var unclear = false;
            foreach (var a in Prefixes(header)) foreach (var p in WithExtension(a))
            {
                // A folder only counts if it is the whole path. Otherwise "C:\Program Files" would already be a hit.
                var present = Present(p, p == header); if (present == true) return new CheckResult { Exe = p, Remainder = header.Substring(a.Length) + back }; if (present == null) unclear = true;
            }
            if (unclear) return Access();
            var m = Regex.Match(header, @"^.+?\.(" + Extensions + @")(?![\w.])", RegexOptions.IgnoreCase); var missing = m.Success ? m.Value : header;
            if (Regex.IsMatch(missing, "%[^%]+%")) return Variable();
            if (kind != DriveType.Fixed && kind != DriveType.Ram) return IsOpen(() => Localization.T("It is on a removable drive.", "Liegt auf einem Wechseldatenträger."));
            // 32-bit programs see some folders under a different name. If the file is there, the entry may be right.
            if (Differs(header).SelectMany(Prefixes).SelectMany(WithExtension).Any(p => Present(p, false) != false)) return Bitness();
            return Broken(() => Localization.T("File not found: ", "Datei nicht gefunden: ") + missing);
        }
        static CheckResult Bitness() { return IsOpen(() => Localization.T("The file is only in the folder for programs with a different bitness.", "Die Datei liegt nur im Ordner für Programme mit anderer Bitzahl.")); }
        static IEnumerable<string> Differs(string p)
        {
            var win = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
            foreach (var x in new[] { new[] { win + @"\System32", win + @"\SysWOW64" }, new[] { win + @"\SysWOW64", win + @"\System32" }, new[] { win + @"\Sysnative", win + @"\System32" } })
                if (p.StartsWith(x[0] + @"\", StringComparison.OrdinalIgnoreCase)) yield return x[1] + p.Substring(x[0].Length);
        }

        static DriveType Drive(string path) { return new DriveInfo(path.Substring(0, 1)).DriveType; }

        // true or false only if it is certain. null: no access, or a folder on the way points elsewhere, perhaps to a drive that is missing right now.
        static bool? Present(string path, bool folder)
        {
            try { return (File.GetAttributes(path) & FileAttributes.Directory) == 0 || folder; }
            catch (Exception x) { var f = Missing(x); if (f != true) return f == null ? (bool?)null : false; }
            path = path.Replace('/', '\\'); for (var o = path.LastIndexOf('\\'); o > 2; o = path.LastIndexOf('\\', o - 1))
                try { if ((File.GetAttributes(path.Substring(0, o)) & FileAttributes.ReparsePoint) != 0) return null; }
                catch (Exception x) { if (Missing(x) == null) return null; }
            return false;
        }
        // true: does not exist, false: cannot be a path at all, null: unclear.
        static bool? Missing(Exception x)
        {
            if (x is FileNotFoundException || x is DirectoryNotFoundException) return true;
            if (x is ArgumentException || x is NotSupportedException) return false;
            var c = x.HResult & 0xFFFF; if (x is IOException && (c == 123 || c == 161)) return false; // invalid name
            return null;
        }

        // Only a name: Windows looks in the search path and under "App Paths".
        static CheckResult Named(string header, string back, string word)
        {
            var unclear = false; var folder = new List<string>();
            foreach (var x in new[] { Environment.SystemDirectory, Environment.GetFolderPath(Environment.SpecialFolder.SystemX86), Environment.GetFolderPath(Environment.SpecialFolder.Windows), Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData) + @"\Microsoft\WindowsApps" }
                .Concat(new[] { EnvironmentVariableTarget.Process, EnvironmentVariableTarget.User, EnvironmentVariableTarget.Machine }.SelectMany(z => Environment.ExpandEnvironmentVariables(Environment.GetEnvironmentVariable("PATH", z) ?? "").Split(';'))).Select(x => x.Trim(' ', '"').TrimEnd('\\')).Distinct(StringComparer.OrdinalIgnoreCase))
            {
                if (x.StartsWith(@"\\")) { unclear = true; continue; }
                if (!Regex.IsMatch(x, @"^[A-Za-z]:(\\|$)")) continue;
                var kind = Drive(x); if (kind == DriveType.Fixed || kind == DriveType.Ram) folder.Add(x); else unclear = true;
            }
            foreach (var a in Prefixes(header)) foreach (var n in WithExtension(a))
            {
                foreach (var o in folder) { var present = Present(o + "\\" + n, false); if (present == true) return new CheckResult { Exe = o + "\\" + n, Remainder = header.Substring(a.Length) + back }; if (present == null) unclear = true; }
            }
            CheckResult poor = null;
            foreach (var n in WithExtension(word)) foreach (var w in new[] { @"HKCU\Software\", @"HKLM\SOFTWARE\", @"HKLM\SOFTWARE\WOW6432Node\" })
            {
                var v = RegistryAccess.Read(w + @"Microsoft\Windows\CurrentVersion\App Paths\" + n, "") as string; if (string.IsNullOrWhiteSpace(v)) continue;
                v = Environment.ExpandEnvironmentVariables(v).Trim(); if (!Regex.IsMatch(v, @"^""?([A-Za-z]:[\\/]|\\\\)")) { unclear = true; continue; }
                var p = Find(v); if (p.State != Finding.Broken) { p.Remainder = header.Substring(Math.Min(word.Length, header.Length)) + back; return p; } poor = p;
            }
            if (unclear) return IsOpen(() => Localization.T("“" + word + "” was not found, but not every folder could be searched.", "„" + word + "“ wurde nicht gefunden, aber nicht jeder Ordner ließ sich durchsuchen."));
            return poor ?? Broken(() => Localization.T("Program not found: ", "Programm nicht gefunden: ") + word);
        }

        // ---------- Shortcuts ----------
        // Reads a .lnk file itself (format: MS-SHLLINK). That way Windows does not search the network for the target on the side.
        internal static CheckResult Shortcut(byte[] b)
        {
            List<string> targets; string arguments; var unreadable = ReadShortcut(b, out targets, out arguments); if (unreadable != null) return unreadable;
            CheckResult poor = null;
            foreach (var z in targets)
            {
                var p = Find("\"" + z + "\""); if (p.State == Finding.Good) return Following(p.Exe, arguments);
                if (poor == null || p.State == Finding.Open) poor = p;
            }
            return poor.State == Finding.Open ? poor : Broken(() => Localization.T("The target of the shortcut is missing: ", "Das Ziel der Verknüpfung fehlt: ") + targets[0]);
        }
        // Where a shortcut points to, even if the target is missing. Empty if that cannot be said.
        internal static List<string> Targets(byte[] b) { List<string> z; string a; return ReadShortcut(b, out z, out a) == null ? z : new List<string>(); }
        // null if it is readable and points to a file.
        static CheckResult ReadShortcut(byte[] b, out List<string> found, out string arguments)
        {
            found = null; arguments = "";
            if (b.Length < 76 || BitConverter.ToInt32(b, 0) != 76 || new Guid(b.Skip(4).Take(16).ToArray()) != new Guid("00021401-0000-0000-C000-000000000046")) return Broken(() => Localization.T("The shortcut can't be read.", "Die Verknüpfung ist nicht lesbar."));
            var targets = new List<string>(); var f = BitConverter.ToInt32(b, 20);
            try
            {
                var i = 76; if ((f & 1) != 0) i += 2 + BitConverter.ToUInt16(b, i);
                if ((f & 2) != 0)
                {
                    var h = BitConverter.ToInt32(b, i + 4); var kind = BitConverter.ToInt32(b, i + 8); var from = i; Func<int, int> location = x => from + BitConverter.ToInt32(b, from + x);
                    if ((kind & 1) != 0) targets.Add(h >= 36 ? Glyph(b, location(28), true) + Glyph(b, location(32), true) : Glyph(b, location(16), false) + Glyph(b, location(24), false));
                    else if ((kind & 2) != 0) return Network();
                    i += BitConverter.ToInt32(b, i);
                }
                var wide = (f & 128) != 0;
                foreach (var x in new[] { 4, 8, 16, 32, 64 }.Where(x => (f & x) != 0))
                {
                    var n = BitConverter.ToUInt16(b, i) * (wide ? 2 : 1); if (x == 32) arguments = (wide ? Encoding.Unicode : Encoding.Default).GetString(b, i + 2, n); i += 2 + n;
                }
                for (int n; i + 8 <= b.Length && (n = BitConverter.ToInt32(b, i)) >= 8; i += n)
                    if (BitConverter.ToUInt32(b, i + 4) == 0xA0000001) targets.Add(Glyph(b, i + 268, true));
            }
            catch (ArgumentException) { return IsOpen(() => Localization.T("The shortcut is unusual.", "Die Verknüpfung ist ungewöhnlich.")); }
            // Managed by Windows Installer: the target is not in the file.
            targets = targets.Select(z => Environment.ExpandEnvironmentVariables(z).Trim()).Where(z => z.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).ToList(); if ((f & 0x1000) != 0 || targets.Count == 0) return NoFile();
            found = targets; return null;
        }
        static string Glyph(byte[] b, int i, bool wide)
        {
            if (i < 0 || i >= b.Length) throw new ArgumentException();
            var e = i; while (e + (wide ? 1 : 0) < b.Length && (b[e] != 0 || (wide && b[e + 1] != 0))) e += wide ? 2 : 1;
            return (wide ? Encoding.Unicode : Encoding.Default).GetString(b, i, e - i);
        }

        // ---------- Delete and bring back ----------
        // Deleted files are kept here so that the history can bring them back. Their checksum is stored with the backup under HKLM, so tampering with the file here achieves nothing.
        internal static string Storage = Path.Combine(AppLocation.PerPc, "Startup");
        static string Hash(Stream s) { using (var h = System.Security.Cryptography.SHA256.Create()) { s.Position = 0; return BitConverter.ToString(h.ComputeHash(s)); } }

        // Deletes exactly this value or this file and the remembered switch with it, nothing else.
        public static void Delete(StartupEntry e, string id)
        {
            var raw = e.FilePath == null ? RegistryAccess.ReadRaw(e.FullPath, e.Name) : null; var now = e.FilePath != null ? FileStamp(e.FilePath) : raw == null ? null : raw.Stamp;
            if (now == null) throw new OutdatedException(new UserError("This entry no longer exists. Nothing was deleted.", "Diesen Eintrag gibt es nicht mehr. Es wurde nichts gelöscht."));
            if (now != e.Stamp) throw new OutdatedException(new UserError("This entry has changed in the meantime. Nothing was deleted. Look at it again and queue it once more if you still want to delete it.", "Dieser Eintrag hat sich inzwischen geändert. Es wurde nichts gelöscht. Sieh ihn dir noch einmal an und merke ihn neu vor, wenn er weg soll."));
            if (e.Broken && Check(e).State != Finding.Broken) throw new OutdatedException(new UserError("This entry is no longer broken. Nothing was deleted. Queue it once more if you still want to delete it.", "Dieser Eintrag ist nicht mehr defekt. Es wurde nichts gelöscht. Merke ihn neu vor, wenn er trotzdem weg soll."));
            var free = RegistryAccess.ReadRaw(e.Approval, e.Name);
            var s = new StartupBackup { Zeit = Clock.Now(), Name = e.Name, Befehl = e.Command, Freigabe = e.Approval, Pfad = e.FullPath, Datei = e.FilePath };
            if (free != null) { s.FreiArt = free.Kind; s.FreiWert = Convert.ToBase64String(free.Data); }
            if (e.FilePath == null)
            {
                s.Art = raw.Kind; s.Wert = Convert.ToBase64String(raw.Data); BackupStore.Put(id, s);
                try { RegistryAccess.DeleteValue(e.FullPath, e.Name); } catch { Forget(id); throw; }
            }
            else
            {
                Directory.CreateDirectory(Storage); var copy = Path.Combine(Storage, id);
                // Nobody can change the file while it is open.
                using (var d = new FileStream(e.FilePath, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete))
                {
                    s.Summe = Hash(d); File.Copy(e.FilePath, copy, true);
                    using (var k = File.OpenRead(copy)) if (Hash(k) != s.Summe) throw new IOException(Localization.T("The backup copy is faulty. Nothing was deleted.", "Die Sicherungskopie ist fehlerhaft. Es wurde nichts gelöscht."));
                    BackupStore.Put(id, s); var a = File.GetAttributes(e.FilePath);
                    try { if ((a & FileAttributes.ReadOnly) != 0) File.SetAttributes(e.FilePath, a & ~FileAttributes.ReadOnly); File.Delete(e.FilePath); }
                    catch { if (File.Exists(e.FilePath)) File.SetAttributes(e.FilePath, a); Forget(id); throw; }
                }
            }
            // If the switch stayed, a new entry with this name might be born switched off. Then rather everything as before.
            try { RegistryAccess.DeleteValue(e.Approval, e.Name); } catch { Fetch(id); throw; }
        }

        public static StartupBackup BackedUp(string id) { return BackupStore.Fetch<StartupBackup>(id); }
        public static void Fetch(string id)
        {
            var s = BackedUp(id); if (s == null) throw new UserError("There is no backup for this entry anymore.", "Für diesen Eintrag gibt es keine Sicherung mehr.");
            if (s.Datei != null ? File.Exists(s.Datei) || Directory.Exists(s.Datei) : RegistryAccess.ReadRaw(s.Pfad, s.Name) != null)
                throw new UserError("There already is a startup entry with this name. It was not overwritten.", "Es gibt schon einen Autostart-Eintrag mit diesem Namen. Er wurde nicht überschrieben.");
            // The switch first, so that a switched-off entry is never on for a moment.
            Action switches = () => { if (s.FreiWert == null) RegistryAccess.DeleteValue(s.Freigabe, s.Name); else RegistryAccess.WriteRaw(s.Freigabe, s.Name, new RawValue { Kind = s.FreiArt, Data = Convert.FromBase64String(s.FreiWert) }); };
            if (s.Datei == null) { switches(); RegistryAccess.WriteRaw(s.Pfad, s.Name, new RawValue { Kind = s.Art, Data = Convert.FromBase64String(s.Wert) }); }
            else
            {
                var copy = Path.Combine(Storage, id); if (!File.Exists(copy)) throw new UserError("The backed-up file is missing.", "Die gesicherte Datei fehlt.");
                using (var d = new FileStream(copy, FileMode.Open, FileAccess.Read, FileShare.Read))
                {
                    if (Hash(d) != s.Summe) throw new UserError("The backed-up file was changed. It was not restored.", "Die gesicherte Datei wurde verändert. Sie wurde nicht zurückgeholt.");
                    switches(); Directory.CreateDirectory(Path.GetDirectoryName(s.Datei)); File.Copy(copy, s.Datei, false);
                }
            }
            Forget(id);
        }
        // Throws a backup away when the history no longer needs it.
        public static void Forget(string id)
        {
            BackupStore.Delete(id); var copy = Path.Combine(Storage, id);
            try { if (File.Exists(copy)) { File.SetAttributes(copy, FileAttributes.Normal); File.Delete(copy); } } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }
    }
}
