// Access to programs, apps, disk space and hardware of this PC.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Management;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

namespace WinUtilityTools
{
    // "Aside": WUT already tried exactly this offer, see TriedUpdates. null for a normal update.
    public class AppUpdate { public string Id, Name, Old, New, Aside; }

    public static class Winget
    {
        internal static string Exe = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Microsoft\WindowsApps\winget.exe");
        const string Silent = " --accept-source-agreements --disable-interactivity";
        // Identifiers such as 9MV0B5HZVK9Z and XPDCJ80KGNRVSS are in the Microsoft Store.
        internal static string Source(string id) { return Regex.IsMatch(id, "^(9[A-Z0-9]{11}|XP[A-Z0-9]{12})$") ? "msstore" : "winget"; }
        public static bool Present { get { return File.Exists(Exe); } }
        static readonly Regex IdPattern = new Regex(@"^[A-Za-z0-9][A-Za-z0-9.+_-]*\z");
        public static bool Valid(string id) { return IdPattern.IsMatch(id); }

        // Already up to date and already installed are not errors when installing. An update only worked with 0, see Update.
        internal static readonly int[] Done = { 0, unchecked((int)0x8A15002B), unchecked((int)0x8A150061) };
        internal const int RestartPending = unchecked((int)0x8A150109); // installed, a restart completes it

        internal const int UnelevatedOnly = unchecked((int)0x8A150056); // the installer refuses administrator rights, Spotify for example
        internal const int UserScope = unchecked((int)0x8A15007D); // only for the account: WinGet 1.30 does not remove that with administrator rights, and does not install or update portable programs there
        internal static readonly int[] WithoutAdminCodes = { UnelevatedOnly, UserScope }; // the same command once more without administrator rights, in WUT and in the install package
        internal const int RemoveFailed = unchecked((int)0x8A150030); // the program's own uninstaller reported an error

        // WUT calls these commands, and the same ones are in the install package.
        static string Arguments(string a, string source) { return a + Silent + (source == null ? "" : " --source " + source); }
        static string Command(string a, string id) { if (!Valid(id)) throw new ArgumentException(Localization.T("Invalid ID: ", "Ungültige Kennung: ") + id); return a + " --id " + id + " --exact"; }
        const string Fresh = "install --accept-package-agreements";
        internal static string Installation(string id) { return Arguments(Command(Fresh, id) + " --silent", Source(id)); }
        internal static string Search(string id) { return Arguments(Command("list", id), Source(id)); }

        static RunResult Invoke(string a, string source, Action<string> row, Action<System.Diagnostics.Process> started = null, Func<bool> halted = null)
        {
            if (!Present) throw new UserError("WinGet is missing. You can repair it under “Tools”.", "WinGet fehlt. Unter „Werkzeuge“ kannst du es reparieren.");
            var r = Launch(Arguments(a, source), row, halted, started);
            return WithoutAdminCodes.Contains(r.Code) ? WithoutAdmin(Arguments(a, source), r, row) : r;
        }

        // While WinGet itself is being updated, Windows cannot access winget.exe for a moment. Only this error is worth another try: nothing has run yet.
        internal const int NoAccess = 1920; // ERROR_CANT_ACCESS_FILE
        internal static Func<string, string, Action<string>, Func<bool>, Action<System.Diagnostics.Process>, RunResult> start = Runner.Start; internal static Action<int> pause = System.Threading.Thread.Sleep; // Tests put something else in here.
        static RunResult Launch(string arguments, Action<string> row, Func<bool> halted = null, Action<System.Diagnostics.Process> started = null)
        {
            var waits = new[] { 1000, 2000, 4000, 8000 };
            for (int i = 0; ; i++)
            {
                try { return start(Exe, arguments, row, halted, started); }
                catch (System.ComponentModel.Win32Exception x) { if (x.NativeErrorCode != NoAccess || i == waits.Length) throw; Log.Write(x.Message); }
                pause(waits[i]);
            }
        }

        // WUT always runs with administrator rights, and WinGet does not give them up itself. So the same command exactly once more without them. That result then counts.
        internal static Func<string, string, Action<string>, int, Unelevated.LaunchResult> unelevated = Unelevated.Start; // Tests put something else in here.
        internal static Func<bool> otherAccount = () => Account.Different;
        static RunResult WithoutAdmin(string arguments, RunResult first, Action<string> row)
        {
            Log.Write(first.Text); var text = Localization.T("This can't be done with administrator rights for this program. WinGet starts again without them …", "Bei diesem Programm geht das nicht mit Administratorrechten. WinGet startet noch einmal ohne …");
            Log.Write(text); if (row != null) row(text);
            Unelevated.LaunchResult e;
            try { e = otherAccount() ? new Unelevated.LaunchResult { Reason = "account" } : unelevated(Exe, arguments, row, 10); }
            catch (System.ComponentModel.Win32Exception x) { throw new UserError("This can't be done with administrator rights for this program, and WinGet could not be started without them: " + x.Message, "Bei diesem Programm geht das nicht mit Administratorrechten, und ohne sie ließ sich WinGet nicht starten: " + x.Message); }
            if (e.Reason == "account") throw new UserError("This can't be done with administrator rights for this program. Without them, WinGet would work in the wrong account, because WUT is running under a different one than you signed in with. Nothing was changed. Sign in with the administrator account that WUT is running under and start WUT there.", "Bei diesem Programm geht das nicht mit Administratorrechten. Ohne sie würde WinGet im falschen Konto arbeiten, denn WUT läuft unter einem anderen als dem angemeldeten. Es wurde nichts geändert. Melde dich mit dem Administratorkonto an, unter dem WUT läuft, und starte WUT dort.");
            if (e.Reason == "elevated") throw new UserError("This can't be done with administrator rights for this program, but Windows gives them to every program here. Either User Account Control (UAC) is turned off, or this is the built-in Administrator account. Turn UAC on and restart the PC, or use a different account.", "Bei diesem Programm geht das nicht mit Administratorrechten, aber Windows gibt sie hier jedem Programm. Entweder ist die Benutzerkontensteuerung (UAC) ausgeschaltet, oder das ist das eingebaute Administratorkonto. Schalte UAC ein und starte den PC neu, oder nimm ein anderes Konto.");
            if (e.Reason != null) throw new UserError("This can't be done with administrator rights for this program. To start WinGet without them, WUT needs the Windows desktop, and that isn't running. Sign in to Windows normally and try again.", "Bei diesem Programm geht das nicht mit Administratorrechten. Um WinGet ohne sie zu starten, braucht WUT den Windows-Desktop, und der läuft nicht. Melde dich normal bei Windows an und versuch es noch einmal.");
            Log.Write(Localization.T("End: code ", "Ende: Code ") + e.Code);
            return new RunResult { Code = e.Code, Text = e.Text, Unelevated = true };
        }

        public static HashSet<string> Installed()
        {
            HashSet<string> l = null;
            // Every attempt gets a new file: if the folder disappears in between, the next one creates it again.
            Patient(() => Export(out l, null), r => l != null || r.Code == NotFound, RenewSource, System.Threading.Thread.Sleep);
            return l ?? new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        }
        // The list stays null if WinGet has not written one.
        static RunResult Export(out HashSet<string> l, Func<bool> halted)
        {
            using (var file = new TempFile(".json"))
            {
                var r = Invoke("export -o \"" + file.FullPath + "\"", "winget", null, file.Started, halted);
                l = File.Exists(file.FullPath) ? ReadExport(File.ReadAllText(file.FullPath)) : null;
                return r;
            }
        }

        // ---------- For the repair ----------
        // null if WinGet works, otherwise the reason. The same call as for the "Programs" page, but only once.
        internal static Exception Check()
        {
            if (!Present) return new UserError("WinGet is missing.", "WinGet fehlt.");
            try { HashSet<string> l = null; var r = WithTimeout(180, h => Export(out l, h)); return l != null || r.Code == NotFound ? null : Error(r); }
            catch (Exception x) { return WithCode(x); }
        }
        // Resets only the source "winget". Without --name it would hit all of them, ones the user added too.
        internal static readonly string[] SourceRenewed = { "source reset --name winget --force --disable-interactivity", "source update --name winget --disable-interactivity" };
        internal static void ResetSource(Action<string> row)
        {
            RunResult wrong = null;
            foreach (var a in SourceRenewed)
            {
                RunResult r; try { r = WithTimeout(300, h => Launch(a, row, h)); } catch (System.ComponentModel.Win32Exception x) { throw WithCode(x); }
                Log.Write(r.Text); if (r.Code != 0 && wrong == null) wrong = r;
            }
            if (wrong != null) throw Error(wrong);
        }
        // A damaged WinGet can hang. Only the process that WUT itself started is ended.
        static RunResult WithTimeout(int seconds, Func<Func<bool>, RunResult> calls)
        {
            var until = DateTime.UtcNow.AddSeconds(seconds); var around = false; var r = calls(() => around = DateTime.UtcNow > until);
            if (around) { Log.Write(r.Text); throw new UserError("WinGet did not answer within " + seconds / 60 + " minutes.", "WinGet hat nach " + seconds / 60 + " Minuten nicht geantwortet."); }
            return r;
        }
        // If WinGet cannot be started at all, Windows only gives a text.
        static Exception WithCode(Exception x)
        {
            var w = x as System.ComponentModel.Win32Exception; if (w == null) return x;
            var c = " 0x" + (w.NativeErrorCode > 0 ? 0x80070000u | (uint)w.NativeErrorCode & 0xFFFF : (uint)w.NativeErrorCode).ToString("X8") + ")"; return new UserError("WinGet could not be started: " + w.Message + " (code" + c, "WinGet ließ sich nicht starten: " + w.Message + " (Code" + c);
        }

        // On a fresh Windows, WinGet is often not ready yet in the first minutes. Then its package list is fetched again and it is asked three more times.
        static void RenewSource() { Launch(SourceRenewed[1], null); }
        internal static RunResult Patient(Func<RunResult> calls, Func<RunResult, bool> good, Action renew, Action<int> pause)
        {
            for (int i = 0; ; i++)
            {
                var r = calls(); if (good(r)) return r;
                if (i == 3) throw Error(r);
                Log.Write(r.Text); if (i == 0) renew();
                pause(new[] { 2000, 5000, 10000 }[i]);
            }
        }

        public static HashSet<string> ReadExport(string json)
        {
            return new HashSet<string>(Regex.Matches(json, "\"PackageIdentifier\"\\s*:\\s*\"([^\"]+)\"").Cast<Match>().Select(m => m.Groups[1].Value), StringComparer.OrdinalIgnoreCase);
        }

        public static List<AppUpdate> Updates() { return ReadTable(Patient(() => Invoke("upgrade", "winget", null), r => Done.Contains(r.Code) || r.Code == NotFound || ReadTable(r.Text).Count > 0, RenewSource, System.Threading.Thread.Sleep).Text).OrderBy(u => u.Name, LetterGroups.Rule).ToList(); }

        // Chinese, Japanese and Korean characters are two columns wide in the table. A filler behind them lines everything up again.
        static string Columns(string s) { return Regex.Replace(s, @"[\u1100-\u115F\u2E80-\uA4CF\uAC00-\uD7A3\uF900-\uFAFF\uFE30-\uFE6F\uFF00-\uFF60\uFFE0-\uFFE6]", "$0\0"); }

        // WinGet only outputs a text table. The columns stand below the words of the header row.
        public static List<AppUpdate> ReadTable(string text)
        {
            var l = new List<AppUpdate>();
            var z = text.Replace("\r", "").Split('\n').Where(s => s.Trim().Length > 0).Select(Columns).ToArray();
            int[] sp = null;
            for (int i = 0; i < z.Length; i++)
            {
                if (i + 1 < z.Length && Regex.IsMatch(z[i + 1], "^-{20,}$"))
                {
                    sp = Regex.Matches(z[i], @"\S+").Cast<Match>().Select(m => m.Index).ToArray();
                    i++; continue;
                }
                if (sp == null || sp.Length < 4 || z[i].Length <= sp[3] || Enumerable.Range(1, 3).Any(n => z[i][sp[n] - 1] != ' ')) continue;
                Func<int, string> t = n => (n + 1 < sp.Length && z[i].Length > sp[n + 1] ? z[i].Substring(sp[n], sp[n + 1] - sp[n]) : z[i].Substring(sp[n])).Replace("\0", "").Trim();
                if (Valid(t(1)) && t(3).Length > 0) l.Add(new AppUpdate { Name = t(0), Id = t(1), Old = t(2), New = t(3) });
            }
            return l;
        }

        static void Run(string a, string id, Action<string> row)
        {
            var r = Invoke(Command(a, id) + " --silent", Source(id), row);
            if (!Done.Contains(r.Code)) throw Error(r);
        }
        static Exception Error(RunResult r)
        {
            Log.Write(r.Text);
            return InstallerLog.Explain(r);
        }
        public static void Install(string id, Action<string> z) { Run(Fresh, id, z); }
        // WinGet offers some programs, Opera GX for example, for updating but then does not find them by the package identifier.
        // Then their own uninstall entry counts, but only if it is unambiguous and WinGet matches it to the same package.
        const string Renew = "upgrade --accept-package-agreements"; internal const int NotFound = unchecked((int)0x8A150014);
        public static void Update(AppUpdate u, Action<string> z) { Update(u, z, (a, q, l) => Invoke(a, q, l), InstalledApps.All); }
        internal static void Update(AppUpdate u, Action<string> z, Func<string, string, Action<string>, RunResult> calls, Func<List<ArpEntry>> all)
        {
            var source = Source(u.Id); var r = calls(Command(Renew, u.Id) + " --silent", source, z);
            if (r.Code == NotFound)
            {
                var e = all().Where(x => x.Name == u.Name).ToArray();
                if (e.Length == 1 && ArpValid(e[0].Arp))
                {
                    var choice = " --id \"" + e[0].Arp + "\" --exact"; var present = ReadTable(calls("list" + choice, source, null).Text);
                    if (present.Count == 1 && present[0].Id == u.Id) r = calls(Renew + choice + " --silent", source, z);
                }
            }
            if (r.Code == 0) return;
            if (!Done.Contains(r.Code)) throw Error(r);
            Log.Write(r.Text); throw new NoUpdateException(new UserError("WinGet offers version " + u.New + ", but has no matching update for the installed program. Nothing was changed.", "WinGet bietet Version " + u.New + " an, hat aber kein passendes Update für das installierte Programm. Es wurde nichts geändert."));
        }
        // The version the program reports now if WinGet still offers the same update, otherwise null. Asks for the same table as the "Program updates" page.
        internal static string StillOffered(AppUpdate u)
        {
            var l = ReadTable(Invoke("upgrade", "winget", null).Text).Where(x => x.Id.Equals(u.Id, StringComparison.OrdinalIgnoreCase) && x.New == u.New).ToList();
            return l.Count == 1 ? l[0].Old : null; // Installed more than once: it is not clear which one is meant.
        }

        // The ARP identifier means exactly one uninstall key, and WinGet calls its command. The package identifier is no good for that:
        // WinGet partly guesses it by name only and can mean a foreign program. A source must not be stated here.
        // The name of the key comes from the registry. So quotation marks, slashes and control characters are forbidden.
        static readonly Regex ArpPattern = new Regex(@"^ARP\\(Machine\\X64|Machine\\X86|User\\X64)\\[\p{L}\p{N}{(][\p{L}\p{N} ._+(){}\[\],:;&'!@#~=-]{0,254}\z");
        public static bool ArpValid(string arp) { return ArpPattern.IsMatch(arp); }
        public static string RemoveCommand(string arp)
        {
            if (!ArpValid(arp)) throw new ArgumentException(Localization.T("Invalid ID: ", "Ungültige Kennung: ") + arp);
            return "uninstall --id \"" + arp + "\" --exact --silent";
        }
        public static void Remove(string arp, Action<string> z, Patience p) { Remove(arp, z, InstalledApps.Exists, p.Pause, p); }
        const int ShowAfter = 3; // seconds, most programs are gone by then
        // "p" lets the user stop waiting. Nothing tells reliably that an uninstaller is done: some continue in a copy of themselves or in a Windows service after they have reported back. So WUT does not stop early on its own.
        internal static void Remove(string arp, Action<string> z, Func<string, bool> exists, Action<int> pause, Patience p = null)
        {
            var command = RemoveCommand(arp); var r = SilentUninstall.Run(arp, z); var silent = r != null; if (!silent) r = Invoke(command, null, z);
            // Some programs report back before they are gone. What counts is whether the entry disappears.
            var most = silent ? 10 : 60;
            for (int i = 0; r.Code == 0 && i < most && (p == null || !p.Stopped) && exists(arp); i++)
            {
                if (i == ShowAfter && !silent) z(Localization.T("Is a window of the program open? Then finish removing it there.", "Ist ein Fenster des Programms offen? Dann schließe das Entfernen dort ab."));
                if (i >= ShowAfter && p != null) p.Show(most - i);
                pause(1000);
            }
            if (!exists(arp)) return; if (p != null && p.Stopped) Log.Write(Localization.T("Waiting was stopped.", "Das Warten wurde beendet."));
            // Without administrator rights an uninstaller cannot end its program if that runs with them. WUT does not end it either, so it only says what may help.
            var hint = Localization.T("The program may still be running with administrator rights. Its uninstaller can't close it then. Close it completely, also in the notification area next to the clock, and try again.", "Vielleicht läuft es noch mit Administratorrechten. Dann kann sein Deinstallationsprogramm es nicht beenden. Beende es ganz, auch im Infobereich neben der Uhr, und versuch es noch einmal.");
            if (silent) { Log.Write(r.Text); throw new UserError("The program is still there. " + hint, "Das Programm ist noch da. " + hint); }
            if (r.Code != 0) { var x = Error(r); throw r.Unelevated && r.Code == RemoveFailed ? new InvalidOperationException(x.Message + "\n" + hint, x) : x; }
            if (r.Unelevated) throw new UserError("The program is still there. " + hint + " Or a window is waiting for you, or the removal was canceled.", "Das Programm ist noch da. " + hint + " Oder ein Fenster wartet auf dich, oder das Entfernen wurde abgebrochen.");
            throw new UserError("The program is still there. A window may be waiting for you, or the removal was canceled.", "Das Programm ist noch da. Vielleicht wartet ein Fenster auf dich, oder das Entfernen wurde abgebrochen.");
        }
    }

    // WinGet offers a version but then has no update for it. Trying again right away is pointless, so it does not stay queued.
    public class NoUpdateException : InvalidOperationException { public NoUpdateException(UserError m) : base(null, m) { } public override string Message { get { return InnerException.Message; } } }

    // Updates that WUT has tried and that are still offered. They are remembered per program for exactly this offered and this installed version.
    public static class TriedUpdates
    {
        internal const string None = "none", Number = "version"; // no matching update, or it ran but the program reports a different version number
        static string Place { get { return MainWindow.Settings + @"\Updates"; } }

        // Every program without admin rights can change this place. So what is read is only compared and never shown or used in a command.
        internal static string Read(AppUpdate u)
        {
            string s; try { s = ValueStore.Read(Place, u.Id); } catch (Exception x) { Log.Write("Updates: " + x.Message); return null; }
            return new[] { None, Number }.FirstOrDefault(k => s == Value(k, u.New, u.Old));
        }
        static string Value(string kind, string offered, string installed) { return kind + "|" + offered + "|" + installed; }
        static void Remember(AppUpdate u, string kind, string installed) { try { ValueStore.Write(Place, u.Id, Value(kind, u.New, installed)); } catch (Exception x) { Log.Write("Updates: " + x.Message); } }

        // Updates and then checks the result. Returns the version the program reports if the same update is still offered, otherwise null.
        internal static string Update(AppUpdate u, Action<string> row)
        {
            var github = GitHub.Is(u.Id);
            try { if (github) GitHub.Install(u.Id, row); else Winget.Update(u, row); }
            catch (NoUpdateException) { Remember(u, None, u.Old); throw; }
            string now; try { now = github ? GitHubUpdates.StillOlder(u, InstalledApps.All()) : Winget.StillOffered(u); }
            catch (Exception x) { Log.Write(u.Name + ": " + x); return null; } // The update itself worked.
            if (now != null) Remember(u, Number, now);
            return now;
        }
    }

    // Waiting that shows how long it still takes at most, and that the user can end. It never ends a program.
    public class Patience
    {
        readonly System.Threading.ManualResetEvent stop = new System.Threading.ManualResetEvent(false); Action<int> show = s => { };
        public void Begin(Action<int> seconds) { stop.Reset(); show = seconds; }
        public void Stop() { stop.Set(); }
        public bool Stopped { get { return stop.WaitOne(0); } }
        internal void Pause(int ms) { stop.WaitOne(ms); }
        internal void Show(int seconds) { show(seconds); }
    }

    // When a program was installed. Fallback: that is not known, the day is the last change of the entry or the folder.
    public class DateFormat
    {
        public readonly DateTime Day; public readonly bool Fallback;
        DateFormat(DateTime day, bool fallback) { Day = day; Fallback = fallback; }
        public string Text { get { return (Fallback ? Localization.T("Last changed on ", "Zuletzt geändert am ") : Localization.T("Installed on ", "Installiert am ")) + Clock.Date(Day); } }

        // Before 1995 there was no Windows with this list, and nobody has installed anything in the future. Both are errors of the installer.
        public static DateFormat From(DateTime d, bool fallback) { return d.Year >= 1995 && d <= DateTime.Now ? new DateFormat(d.Date, fallback) : null; }
        // Every installer writes "InstallDate" itself: YYYYMMDD, some as seconds since 1970 or as M/DD/YYYY.
        public static DateFormat Read(string value)
        {
            DateTime d;
            if (Regex.IsMatch(value, @"^[0-9]{10}\z")) return From(new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddSeconds(long.Parse(value)).ToLocalTime(), false);
            return DateTime.TryParseExact(value, new[] { "yyyyMMdd", "M/d/yyyy" }, System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out d) ? From(d, false) : null;
        }
        // From several entries of a program: the oldest installation, otherwise the latest change.
        public static DateFormat From(IEnumerable<DateFormat> all)
        {
            var l = all.Where(d => d != null).OrderBy(d => d.Day).ToList();
            return l.FirstOrDefault(d => !d.Fallback) ?? l.LastOrDefault();
        }
    }

    // An entry from the uninstall keys as it is in the registry. Location: install folder, Gone: command for uninstalling.
    public class ArpEntry { public DateFormat Date; public string Arp, Name, Version, Vendor, Icon, Location, Gone; public bool Hidden, Pinned, Msi; }
    // A program on the "Uninstall" page. App is set if it is an Appx package.
    public class InstalledApp { public DateFormat Date; public string Name, Version, Vendor, Icon, App, IconImage; public string[] Arp = new string[0]; public bool Pinned; public string K { get { return "d:" + (App ?? Arp[0]); } } }

    public static class InstalledApps
    {
        static readonly Dictionary<string, string> Branches = new Dictionary<string, string>
        {
            { @"ARP\Machine\X64\", @"HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall" },
            { @"ARP\Machine\X86\", @"HKLM\SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall" },
            { @"ARP\User\X64\", @"HKCU\Software\Microsoft\Windows\CurrentVersion\Uninstall" }
        };
        public static bool Exists(string arp) { var z = Branches.First(x => arp.StartsWith(x.Key)); return RegistryAccess.Exists(z.Value + "\\" + arp.Substring(z.Key.Length)); }

        public static List<ArpEntry> All()
        {
            var l = new List<ArpEntry>();
            foreach (var z in Branches)
            {
                string remainder;
                using (var w = RegistryAccess.Root(z.Value, out remainder))
                using (var k = w.OpenSubKey(remainder))
                    if (k != null) foreach (var n in k.GetSubKeyNames()) using (var u = k.OpenSubKey(n)) if (u != null) l.Add(Read(u, z.Key + n));
            }
            return l;
        }
        public static ArpEntry Read(RegistryKey u, string arp)
        {
            Func<string, string> t = n => Convert.ToString(u.GetValue(n)).Trim();
            var msi = t("WindowsInstaller") == "1"; var i = Regex.Replace(t("DisplayIcon"), @",\s*-?\d+\s*$", "").Trim('"', ' ');
            if (i.Length == 0) i = FromFolder(t("InstallLocation").Trim('"', ' '));
            if (i.Length == 0 && msi) i = MsiIcon(arp.Substring(arp.LastIndexOf('\\') + 1));
            return new ArpEntry { Date = DateFormat.Read(t("InstallDate")) ?? DateFormat.From(RegistryAccess.Changed(u), true), Arp = arp, Name = t("DisplayName"), Version = t("DisplayVersion"), Vendor = t("Publisher"), Icon = Regex.IsMatch(i, @"\.(exe|ico)$", RegexOptions.IgnoreCase) ? i : null, Msi = msi, Location = t("InstallLocation"), Gone = t("UninstallString"),
                Hidden = t("SystemComponent") == "1" || t("ParentKeyName") != "", Pinned = t("NoRemove") == "1" || (!msi && t("UninstallString") == "" && t("QuietUninstallString") == "") };
        }
        static string FromFolder(string o) { try { var p = o.Length == 0 ? "" : Path.Combine(o, "app.ico"); return p.Length > 0 && File.Exists(p) ? p : ""; } catch (ArgumentException) { return ""; } }

        // Windows Installer stores icons under the product number with swapped digits.
        public static string Packed(string guid)
        {
            Guid g; if (!Guid.TryParseExact(guid, "B", out g)) return null;
            var s = g.ToString("N").ToUpperInvariant(); int i = 0;
            return string.Concat(new[] { 8, 4, 4, 2, 2, 2, 2, 2, 2, 2, 2 }.Select(n => { var x = new string(s.Substring(i, n).Reverse().ToArray()); i += n; return x; }));
        }
        static string MsiIcon(string guid) { var p = Packed(guid); return p == null ? "" : RegistryAccess.Read(@"HKLM\SOFTWARE\Classes\Installer\Products\" + p, "ProductIcon") as string ?? ""; }

        // What can be removed. Only same name, same version and same vendor count as one program, the bundle before its MSI parts.
        public static List<InstalledApp> List(IEnumerable<ArpEntry> all)
        {
            return all.Where(e => e.Name != "" && !e.Hidden && !Project.Own(e.Name))
                .GroupBy(e => e.Name.ToUpperInvariant() + "\n" + e.Version + "\n" + e.Vendor)
                .Select(g => { var t = g.OrderBy(e => e.Msi).ToList(); return new InstalledApp { Date = DateFormat.From(t.Select(e => e.Date)), Name = t[0].Name, Version = t[0].Version, Vendor = t[0].Vendor, Icon = t.Select(e => e.Icon).FirstOrDefault(x => x != null), Arp = t.Select(e => e.Arp).ToArray(), Pinned = t.Any(e => e.Pinned || !Winget.ArpValid(e.Arp)) }; })
                .OrderBy(p => p.Name, LetterGroups.Rule).ThenBy(p => p.Version, LetterGroups.Rule).ToList();
        }

        // On the same day and without a date, the name decides.
        public static List<InstalledApp> Sorted(IEnumerable<InstalledApp> l, bool latest)
        {
            return l.OrderByDescending(p => latest && p.Date != null ? p.Date.Day : DateTime.MinValue).ThenBy(p => p.Name, LetterGroups.Rule).ThenBy(p => p.Version, LetterGroups.Rule).ToList();
        }

        public static void Remove(InstalledApp p, Action<string> z, Patience w)
        {
            if (p.App != null) { WindowsApps.Remove(p.App); return; }
            foreach (var a in p.Arp) if (Exists(a)) Winget.Remove(a, z, w);
        }
    }

    // Programs that only exist as an installer in a GitHub release: "github:owner/project#pattern of the file".
    public static class GitHub
    {
        public class Asset { public string name, browser_download_url, digest; public long size; }
        public class Release { public string tag_name, body, published_at; public bool draft, prerelease; public Asset[] assets; }
        static readonly Regex Format = new Regex(@"^github:([\w.-]+/[\w.-]+)#(.+)$");
        public static bool Is(string id) { return Format.IsMatch(id); }
        public static string Project(string id) { return Format.Match(id).Groups[1].Value; }

        internal static Func<string, string> Redirect = u => u; // Tests download from a substitute on this PC.
        internal static Stream Fetch(string url, int waiting = 30000) { return Request(Redirect(url), waiting).GetResponse().GetResponseStream(); }
        internal static System.Net.HttpWebRequest Request(string url, int waiting = 30000)
        {
            var a = (System.Net.HttpWebRequest)System.Net.WebRequest.Create(url);
            a.UserAgent = "WinUtilityTools"; a.Timeout = waiting; a.ReadWriteTimeout = waiting * 2; a.ServicePoint.ConnectionLimit = 8;
            return a;
        }

        static bool From(Asset d, string project) { return d.browser_download_url.StartsWith("https://github.com/" + project + "/", StringComparison.OrdinalIgnoreCase); }
        public static Asset Choose(Release r, string id)
        {
            var m = new Regex(Format.Match(id).Groups[2].Value, RegexOptions.IgnoreCase);
            var d = (r.assets ?? new Asset[0]).FirstOrDefault(x => m.IsMatch(x.name));
            if (d == null) throw new UserError("The latest version has no matching installer.", "Die neueste Version enthält keinen passenden Installer.");
            if (!From(d, Project(id)) && !(id == SelfUpdate.Id && SelfUpdate.NextProjects.Any(p => From(d, p)))) throw new UserError("The download is not in the expected GitHub project.", "Der Download liegt nicht im erwarteten GitHub-Projekt.");
            if (d.digest == null || !Regex.IsMatch(d.digest, "^sha256:[0-9a-f]{64}$")) throw new UserError("GitHub gives no checksum for the installer.", "GitHub nennt keine Prüfsumme für den Installer.");
            return d;
        }

        // Always asks afresh and remembers the version for LatestOrRemembered.
        public static Release Latest(string id, int waiting = 30000)
        {
            var r = Ask<Release>("repos/" + Project(id) + "/releases/latest", waiting);
            // Do not remember it without a matching installer: maybe it is just being uploaded.
            try { Choose(r, id); Remember(Project(id), Now + "|" + r.tag_name); } catch (InvalidOperationException) { }
            return r;
        }
        // For the automatic search. At most one request per project and hour.
        public static Release LatestOrRemembered(string id, int waiting = 30000) { return Remembered(id, CacheDuration) ?? Latest(id, waiting); }

        // The last 100 releases, newest first.
        public static List<Release> All(string id, int waiting = 30000) { return Ask<List<Release>>("repos/" + Project(id) + "/releases?per_page=100", waiting); }
        public static Release With(string id, string day, int waiting = 30000) { return Ask<Release>("repos/" + Project(id) + "/releases/tags/" + Uri.EscapeDataString(day), waiting); }

        // ---------- Requests to the GitHub API ----------
        // Without signing in, GitHub allows 60 requests per hour and internet connection. An answer "not modified" (304) counts too.
        internal static string Api = "https://api.github.com/"; // Tests put in a local substitute.
        internal const int CacheDuration = 3600, LongestLock = 86400;
        internal static long Now { get { return DateTimeOffset.UtcNow.ToUnixTimeSeconds(); } }

        // Only time and version are remembered per project, never checksum or address: every program without admin rights can change this place.
        internal static string CacheKey { get { return MainWindow.Settings + @"\GitHub"; } }
        static void Remember(string name, string value) { try { ValueStore.Write(CacheKey, name, value); } catch (Exception x) { Log.Write("GitHub: " + x.Message); } }
        static string ReadRemembered(string name) { try { return ValueStore.Read(CacheKey, name) ?? ""; } catch (Exception x) { Log.Write("GitHub: " + x.Message); return ""; } }

        // null if there is nothing readable or it is too old. The result has no files and therefore cannot be installed.
        public static Release Remembered(string id, long atMost = long.MaxValue)
        {
            var m = Regex.Match(ReadRemembered(Project(id)), @"^([0-9]{1,11})\|(v?[0-9][0-9.]{0,40})\z", RegexOptions.IgnoreCase); if (!m.Success) return null;
            var old = Now - long.Parse(m.Groups[1].Value);
            return old >= 0 && old < atMost ? new Release { tag_name = m.Groups[2].Value } : null;
        }

        // Until when GitHub accepts nothing more, otherwise 0. An absurdly late time does not count, for example after changing the clock.
        static long LockedUntil { get { long until; return long.TryParse(ReadRemembered("Limit"), out until) && until > Now && until <= Now + LongestLock + 1 ? until : 0; } }
        static UserError TooMany(long until)
        {
            var z = Clock.Full(DateTimeOffset.FromUnixTimeSeconds(until).LocalDateTime);
            return new UserError("Too many requests to GitHub came from your internet connection. You can try again from " + z + ".", "Von deinem Internetanschluss kamen zu viele Abfragen an GitHub. Ab " + z + " geht es wieder.");
        }

        static T Ask<T>(string path, int waiting) where T : class
        {
            var until = LockedUntil; if (until > 0) throw TooMany(until);
            string text;
            try { using (var l = new StreamReader(Fetch(Api + path, waiting), Encoding.UTF8)) text = l.ReadToEnd(); }
            catch (System.Net.WebException x) { Log.Write("GitHub, " + path + ": " + x.Message); using (var a = x.Response as System.Net.HttpWebResponse) throw Interpret(x, a); }
            catch (IOException x) { throw Unreachable(x); }
            T r = null; try { r = Json.Read<T>(text); } catch (ArgumentException) { } catch (InvalidOperationException) { }
            if (r == null) throw new UserError("GitHub's answer is not readable.", "Die Antwort von GitHub ist nicht lesbar.");
            return r;
        }
        static UserError Unreachable(Exception x) { return new UserError("GitHub can't be reached: " + x.Message, "GitHub ist nicht erreichbar: " + x.Message); }
        static UserError Interpret(System.Net.WebException x, System.Net.HttpWebResponse a)
        {
            if (a == null) return x.Status == System.Net.WebExceptionStatus.Timeout ? new UserError("GitHub did not answer in time.", "GitHub hat nicht rechtzeitig geantwortet.") : Unreachable(x);
            var code = (int)a.StatusCode; var waiting = code == 403 || code == 429 ? WaitTime(a) : 0;
            if (waiting > 0) { var until = Now + waiting + 1; Remember("Limit", until.ToString()); return TooMany(until); }
            if (code == 404) return new UserError("There is no public version on GitHub.", "Auf GitHub gibt es keine öffentliche Version.");
            return new UserError("GitHub rejected the request (error " + code + ").", "GitHub hat die Abfrage abgelehnt (Fehler " + code + ").");
        }
        // Seconds until the next allowed request, 0 for another error. GitHub's clock is used because the PC's can be wrong.
        static long WaitTime(System.Net.HttpWebResponse a)
        {
            var culture = System.Globalization.CultureInfo.InvariantCulture; DateTimeOffset d; long n, waiting = 0;
            var now = DateTimeOffset.TryParse(a.Headers["Date"], culture, System.Globalization.DateTimeStyles.None, out d) ? d.ToUnixTimeSeconds() : Now;
            var afterwards = a.Headers["Retry-After"]; var empty = a.Headers["X-RateLimit-Remaining"] == "0";
            if (afterwards != null) waiting = long.TryParse(afterwards, out n) ? n : DateTimeOffset.TryParse(afterwards, culture, System.Globalization.DateTimeStyles.None, out d) ? d.ToUnixTimeSeconds() - now : 0;
            if (empty && long.TryParse(a.Headers["X-RateLimit-Reset"], out n)) waiting = Math.Max(waiting, n - now);
            if (afterwards == null && !empty && (int)a.StatusCode != 429)
                try { using (var l = new StreamReader(a.GetResponseStream(), Encoding.UTF8)) if (l.ReadToEnd().IndexOf("rate limit", StringComparison.OrdinalIgnoreCase) < 0) return 0; }
                catch (IOException) { return 0; } catch (System.Net.WebException) { return 0; }
            // If GitHub states no time, the docs demand a pause of at least one minute.
            return waiting <= 0 ? 60 : Math.Min(waiting, LongestLock);
        }

        // Downloads to a file and checks it. The returned handle prevents anybody from swapping it before the start.
        public static FileStream LoadVerified(Asset d, string target, FileShare divide)
        {
            using (var q = Fetch(d.browser_download_url)) using (var z = File.Create(target)) q.CopyTo(z);
            return Check(d, target, divide);
        }
        public static FileStream Check(Asset d, string target, FileShare divide)
        {
            var f = new FileStream(target, FileMode.Open, FileAccess.Read, divide);
            string h; using (var s = System.Security.Cryptography.SHA256.Create()) h = "sha256:" + BitConverter.ToString(s.ComputeHash(f)).Replace("-", "").ToLowerInvariant();
            if (h == d.digest) return f;
            f.Dispose();
            throw new UserError("The checksum does not match. Nothing was started.", "Die Prüfsumme stimmt nicht. Es wurde nichts gestartet.");
        }

        public static void Install(string id, Action<string> row)
        {
            var r = Latest(id); var d = Choose(r, id);
            InFolder(file =>
            {
                row(Localization.T("Downloading " + d.name + " …", d.name + " wird geladen …"));
                using (LoadVerified(d, file, FileShare.Read))
                {
                    Log.Write("GitHub: " + Project(id) + " " + r.tag_name + " " + d.digest);
                    Start(file, row);
                }
            });
        }

        // A separate folder for an installer. Afterwards it is gone, after an error too.
        internal static void InFolder(Action<string> perform)
        {
            var folder = AppLocation.NewFolder("wut-" + Guid.NewGuid().ToString("N"), 60);
            try { perform(Path.Combine(folder, "setup.exe")); }
            finally { try { Directory.Delete(folder, true); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
        }

        internal static Func<string, int> Run = file => // Tests never start an installer.
        {
            using (var p = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(file) { UseShellExecute = false })) { p.WaitForExit(); return p.ExitCode; }
        };
        internal static void Start(string file, Action<string> row)
        {
            row(Localization.T("The installer is open. Follow the steps there.", "Der Installer ist geöffnet. Folge dort den Schritten."));
            var code = Run(file);
            // In Windows 3010 and 1641 mean: done, a restart is still missing.
            if (code != 0 && code != 3010 && code != 1641) throw new UserError("The installer was canceled or reported an error (code " + code + ").", "Der Installer wurde abgebrochen oder meldet einen Fehler (Code " + code + ").");
        }
    }

    // A program whose version could not be checked on GitHub, and why.
    public class UnverifiedException { public string Name; public Exception Reason; }

    // Updates for the programs with a GitHub identifier. WinGet does not know them and partly matches them to a foreign package by name only.
    public static class GitHubUpdates
    {
        // How to recognize the installer of a project: name of the uninstall key if it is unambiguous, and vendor if it enters one.
        // An empty vendor means: the installer never enters one. If there is one, it is a foreign program.
        // The vendor has to match exactly: "Battery Hub contributors" is the foreign Battery Hub.
        static readonly Dictionary<string, string[]> TagFormat = new Dictionary<string, string[]>
        {
            { "krisgfx9/Wireless-Device-Battery-Monitor", new[] { "{7E0B5C2A-3F4D-4C8E-9B61-2D5A8F1C4E93}_is1", "BatteryHub contributors" } },
            { "LewisOrton/tailremote", new[] { null, "TailRemote" } },
            { "nilszh/AirMirror", new[] { "{31AFA3D8-EA36-40DE-BA17-94CC616BF8D7}_is1", "AirMirror" } },
            // The key is just called "AirDeck". So it only counts for the user and without a vendor, the way the setup creates it.
            { "Hxze420/AirDeck", new[] { @"User\X64\AirDeck", "" } },
            { "PilzNagel/Sidekick-Monitor", new[] { "aae8d241-3176-5e88-b5ce-91816d5c40f7", null } }
        };
        public static bool Known(string id) { return TagFormat.ContainsKey(GitHub.Project(id)); }

        // true: the entry belongs to this program, false: it does not, null: same name without a vendor, so unclear.
        public static bool? Belongs(ArpEntry e, string[] p)
        {
            var k = TagFormat[GitHub.Project(p[0])];
            if (k[0] != null && e.Arp.EndsWith("\\" + k[0], StringComparison.OrdinalIgnoreCase) && (k[1] != "" || string.IsNullOrEmpty(e.Vendor))) return true;
            if (!e.Name.StartsWith(p[1], StringComparison.OrdinalIgnoreCase)) return false;
            if (string.IsNullOrEmpty(e.Vendor)) return null;
            return k[1] != null && e.Vendor.Equals(k[1], StringComparison.OrdinalIgnoreCase);
        }

        // Discards WinGet rows that mean one of these programs. WinGet states name and version of the installed entry.
        // If a foreign program has the same name, the version counts. If that is equal or unknown too, the row is left out.
        public static List<AppUpdate> Clean(IEnumerable<AppUpdate> winget, IEnumerable<ArpEntry> all, IEnumerable<string[]> programs)
        {
            var own = programs.Where(p => GitHub.Is(p[0])).ToList(); var present = all.Where(e => e.Name != "" && !e.Hidden).ToList();
            return winget.Where(u =>
            {
                var shortened = u.Name.EndsWith("…"); var name = u.Name.TrimEnd('…', ' ');
                var same = present.Where(e => shortened ? e.Name.StartsWith(name, StringComparison.OrdinalIgnoreCase) : e.Name.Equals(name, StringComparison.OrdinalIgnoreCase)).ToLookup(e => own.Any(p => Belongs(e, p) != false));
                return !same[true].Any() || (same[false].Any(e => Compare(e.Version, u.Old) == 0) && !same[true].Any(e => Compare(e.Version, u.Old) == 0));
            }).ToList();
        }

        // Compares number by number, missing parts count as 0. null if a version is not readable.
        public static int? Compare(string a, string b)
        {
            var x = Numbers(a); var y = Numbers(b); if (x == null || y == null) return null;
            for (int i = 0; i < Math.Max(x.Length, y.Length); i++)
            {
                var c = (i < x.Length ? x[i] : 0).CompareTo(i < y.Length ? y[i] : 0); if (c != 0) return c;
            }
            return 0;
        }
        static int[] Numbers(string s)
        {
            var m = Regex.Match((s ?? "").Trim(), @"^v?([0-9]{1,9}(\.[0-9]{1,9})*)\z", RegexOptions.IgnoreCase);
            return m.Success ? m.Groups[1].Value.Split('.').Select(int.Parse).ToArray() : null;
        }

        // The highest version of the entries that belong to the program, null if there is none.
        static string Installed(IEnumerable<ArpEntry> all, string[] p) { return all.Where(e => Belongs(e, p) == true).Select(e => e.Version).Aggregate((string)null, (a, b) => a == null || Compare(b, a) > 0 ? b : a); }
        // After an update: the installed version if it is still below the offered one, otherwise null.
        internal static string StillOlder(AppUpdate u, IEnumerable<ArpEntry> all) { var now = Installed(all, new[] { u.Id, u.Name }); return Compare(now, u.New) < 0 ? now : null; }

        // Asks only for installed programs, all at the same time. What fails or takes too long ends up in "isOpen".
        public static List<AppUpdate> Search(IEnumerable<ArpEntry> all, IEnumerable<string[]> programs, Func<string, GitHub.Release> latest, int waiting, List<UnverifiedException> isOpen)
        {
            var present = all.ToList();
            var l = programs.Where(p => GitHub.Is(p[0])).Select(p => new { P = p, Old = Installed(present, p) })
                .Where(x => x.Old != null).Select(x => new { x.P, Ask = System.Threading.Tasks.Task.Run(() => Check(x.P, x.Old, latest)) }).ToList();
            System.Threading.Tasks.Task.WaitAll(l.Select(x => (System.Threading.Tasks.Task)x.Ask).ToArray(), waiting);
            var good = new List<AppUpdate>();
            foreach (var x in l)
            {
                var r = x.Ask.IsCompleted ? x.Ask.Result : Tuple.Create((Exception)new UserError("GitHub did not answer in time.", "GitHub hat nicht rechtzeitig geantwortet."), (AppUpdate)null);
                if (r.Item1 != null) isOpen.Add(new UnverifiedException { Name = x.P[1], Reason = r.Item1 });
                if (r.Item2 != null) good.Add(r.Item2);
            }
            return good;
        }
        // The error or null, plus the update or null. After an error an update that was already known stays valid.
        static Tuple<Exception, AppUpdate> Check(string[] p, string old, Func<string, GitHub.Release> latest)
        {
            try
            {
                return Tuple.Create((Exception)null, Newer(p, old, latest(p[0])));
            }
            // An error here must never prevent the rest of the list.
            catch (Exception x)
            {
                Log.Write("GitHub-Update " + p[1] + ": " + x.Message); var g = GitHub.Remembered(p[0]);
                return Tuple.Create(x, g == null || Compare(g.tag_name, old) == null ? null : Newer(p, old, g));
            }
        }
        static AppUpdate Newer(string[] p, string old, GitHub.Release r)
        {
            var c = Compare(r.tag_name, old);
            if (c == null) throw new UserError("Version not readable: " + old + " and " + r.tag_name, "Version nicht lesbar: " + old + " und " + r.tag_name);
            if (c <= 0) return null;
            // Only what had a matching installer is remembered. Before installing it asks anew anyway.
            if (r.assets != null) GitHub.Choose(r, p[0]);
            return new AppUpdate { Id = p[0], Name = p[1], Old = old, New = r.tag_name.Trim().TrimStart('v', 'V') };
        }

        // Everything for the "Program updates" page. GitHub is asked while WinGet is still searching. "latestList": the user started the search.
        public static List<AppUpdate> All(IEnumerable<string[]> programs, List<UnverifiedException> isOpen, bool latestList)
        {
            var present = InstalledApps.All(); var list = programs.ToList();
            var g = System.Threading.Tasks.Task.Run(() => Search(present, list, id => latestList ? GitHub.Latest(id, 8000) : GitHub.LatestOrRemembered(id, 8000), 12000, isOpen));
            var w = Clean(Winget.Updates(), present, list);
            var l = w.Concat(g.Result).OrderBy(u => u.Name, LetterGroups.Rule).ToList(); foreach (var u in l) u.Aside = TriedUpdates.Read(u);
            return l;
        }
    }

    // The .NET SDK brings the desktop runtime along but does not list it among the programs. Then the folder counts.
    public static class Runtimes
    {
        const string Identifier = "Microsoft.DotNet.DesktopRuntime.";
        public static readonly string Folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), @"dotnet\shared\Microsoft.WindowsDesktop.App");
        public static bool Present(string id, string folder = null)
        {
            folder = folder ?? Folder;
            return id.StartsWith(Identifier) && Directory.Exists(folder) && Directory.GetDirectories(folder, id.Substring(Identifier.Length) + ".*").Length > 0;
        }
    }

    public static class WindowsApps
    {
        public static HashSet<string> Existing(bool allUsers)
        {
            var t = Runner.PowerShell("Get-AppxPackage " + (allUsers ? "-AllUsers " : "") + "| ForEach-Object Name | Sort-Object -Unique", null);
            return new HashSet<string>(t.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries).Select(s => s.Trim()), StringComparer.OrdinalIgnoreCase);
        }
        // When the packages were installed. Windows states it per package, otherwise the last change of the package folder counts.
        public static Dictionary<string, DateFormat> Data(IEnumerable<string> names)
        {
            var l = new HashSet<string>(names, StringComparer.OrdinalIgnoreCase); var times = Times(l);
            return l.ToDictionary(n => n, n => DateFormat.From(times[n].Select(z => DateFormat.From(z, false)).Concat(Folder(n).Select(FolderDate))), StringComparer.OrdinalIgnoreCase);
        }
        internal static DateFormat FolderDate(string folder)
        {
            // If the folder is missing, Windows states the year 1601. DateFormat.From sorts that out.
            try { return DateFormat.From(Directory.GetLastWriteTime(folder), true); } catch (IOException) { return null; } catch (UnauthorizedAccessException) { return null; } catch (ArgumentException) { return null; } catch (NotSupportedException) { return null; }
        }
        static IEnumerable<string> Folder(string name)
        {
            var l = new List<string>();
            try
            {
                using (var k = Registry.CurrentUser.OpenSubKey(IconStore.Packages))
                    if (k != null) foreach (var n in k.GetSubKeyNames().Where(x => x.StartsWith(name + "_", StringComparison.OrdinalIgnoreCase))) using (var u = k.OpenSubKey(n)) { var o = u == null ? null : u.GetValue("PackageRootFolder") as string; if (!string.IsNullOrEmpty(o)) l.Add(o); }
            }
            catch (IOException) { } catch (UnauthorizedAccessException) { } catch (System.Security.SecurityException) { }
            return l;
        }
        // The package manager of Windows, used without a reference at build time. If something fails, only the date is missing.
        static ILookup<string, DateTime> Times(ICollection<string> names)
        {
            var l = new List<KeyValuePair<string, DateTime>>();
            try
            {
                Func<string, string, Type> kind = (room, name) => Type.GetType(room + "." + name + ", " + room + ", ContentType=WindowsRuntime", true);
                var management = kind("Windows.Management.Deployment", "PackageManager"); var package = kind("Windows.ApplicationModel", "Package"); var identifier = kind("Windows.ApplicationModel", "PackageId");
                foreach (var p in (System.Collections.IEnumerable)management.GetMethod("FindPackagesForUser", new[] { typeof(string) }).Invoke(Activator.CreateInstance(management), new object[] { "" }))
                {
                    try { var n = (string)identifier.GetProperty("Name").GetValue(package.GetProperty("Id").GetValue(p, null), null); if (names.Contains(n)) l.Add(new KeyValuePair<string, DateTime>(n, ((DateTimeOffset)package.GetProperty("InstalledDate").GetValue(p, null)).LocalDateTime)); }
                    catch (System.Reflection.TargetInvocationException) { } // a damaged package
                }
            }
            catch (Exception x) { Log.Write(Localization.T("Install dates of the apps: ", "Installationsdaten der Apps: ") + x.Message); }
            return l.ToLookup(x => x.Key, x => x.Value, StringComparer.OrdinalIgnoreCase);
        }
        public static void Remove(string name) { Runner.PowerShell(Script(name), null); }
        // Is in the install package exactly like this. Every line is a whole statement.
        internal static string Script(string name)
        {
            if (!Winget.Valid(name)) throw new ArgumentException(Localization.T("Invalid app name: ", "Ungültiger App-Name: ") + name);
            return "Get-AppxPackage -AllUsers -Name '" + name + "' | Remove-AppxPackage -AllUsers\nGet-AppxProvisionedPackage -Online | Where-Object DisplayName -eq '" + name + "' | Remove-AppxProvisionedPackage -Online -AllUsers | Out-Null\nif (Get-AppxPackage -Name '" + name + "') { throw '" + Localization.T("Windows does not allow removing this app.", "Windows lässt diese App nicht entfernen.") + "' }";
        }
    }

    public class Junk { public string Id; public Func<string> Name, Text, Location; public int Risk; public long Size; public Func<long> Measure; public Action Delete; }

    public static class Cleanup
    {
        [StructLayout(LayoutKind.Sequential)]
        struct BinInfo { public int Length; public long Size; public long Total; }
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        static extern int SHQueryRecycleBin(string path, ref BinInfo k);
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        static extern int SHEmptyRecycleBin(IntPtr window, string path, int flags);

        public static List<Junk> List()
        {
            var win = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
            var temp = new[] { Path.GetTempPath(), Path.Combine(win, "Temp") };
            var update = Path.Combine(win, @"SoftwareDistribution\Download");
            var images = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Microsoft\Windows\Explorer");
            var old = Path.Combine(Path.GetPathRoot(win), "Windows.old");
            var yesterday = DateTime.Now.AddDays(-1);
            return new List<Junk>
            {
                new Junk { Id = "temp", Name = () => Localization.T("Temporary files", "Temporäre Dateien"), Text = () => Localization.T("Program leftovers, older than one day", "Reste von Programmen, älter als ein Tag"), Location = () => string.Join("\n", temp),
                    Measure = () => temp.Sum(o => Go(o, "*", yesterday, false)), Delete = () => { foreach (var o in temp) Go(o, "*", yesterday, true); } },
                new Junk { Id = "update", Name = () => Localization.T("Update leftovers", "Update-Reste"), Text = () => Localization.T("Downloaded installation files from Windows Update", "Heruntergeladene Installationsdateien von Windows Update"), Location = () => update + Localization.T("\nStopped for this: ", "\nDafür angehalten: ") + "wuauserv, bits",
                    Measure = () => Go(update, "*", DateTime.MaxValue, false),
                    Delete = () => { Runner.PowerShell("Stop-Service wuauserv,bits -Force", null); try { Go(update, "*", DateTime.MaxValue, true); } finally { Runner.PowerShell("Start-Service bits -ErrorAction SilentlyContinue", null); } } },
                new Junk { Id = "bilder", Name = () => Localization.T("Thumbnails", "Miniaturansichten"), Text = () => Localization.T("Windows creates them again when needed", "Windows legt sie bei Bedarf neu an"), Location = () => Path.Combine(images, "thumbcache_*.db"),
                    Measure = () => Go(images, "thumbcache_*.db", DateTime.MaxValue, false), Delete = () => Go(images, "thumbcache_*.db", DateTime.MaxValue, true) },
                new Junk { Id = "korb", Name = () => Localization.T("Recycle Bin", "Papierkorb"), Text = () => Localization.T("Its contents can't be recovered afterwards", "Der Inhalt lässt sich danach nicht wiederherstellen"), Location = () => Localization.T("Recycle Bin on all drives", "Papierkorb auf allen Laufwerken"), Risk = 1,
                    Measure = () => { var k = new BinInfo { Length = Marshal.SizeOf(typeof(BinInfo)) }; return SHQueryRecycleBin(null, ref k) == 0 ? k.Size : 0; },
                    Delete = () => { var r = SHEmptyRecycleBin(IntPtr.Zero, null, 7); if (r != 0) throw new UserError("The Recycle Bin could not be emptied (code 0x" + r.ToString("X8") + ").", "Der Papierkorb ließ sich nicht leeren (Code 0x" + r.ToString("X8") + ")."); } },
                new Junk { Id = "windowsalt", Name = () => Localization.T("Previous Windows version", "Vorherige Windows-Version"), Text = () => Localization.T("You can't go back to the old version afterwards", "Danach kannst du nicht mehr zur alten Version zurück"), Location = () => old + Localization.T("\nCommand: ", "\nBefehl: ") + "cleanmgr.exe /sagerun:417", Risk = 1,
                    Measure = () => Go(old, "*", DateTime.MaxValue, false),
                    Delete = () => { // Only Disk Cleanup has the rights needed for this.
                        RegistryAccess.Write(@"HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\VolumeCaches\Previous Installations", "StateFlags0417", 2, RegistryValueKind.DWord);
                        Runner.Start(Runner.System32("cleanmgr.exe"), "/sagerun:417", null);
                        if (Directory.Exists(old)) throw new UserError("Windows did not delete the old version completely.", "Windows hat die alte Version nicht vollständig gelöscht."); } }
            };
        }

        // Measures or deletes. Linked folders are never entered, files in use are left alone.
        public static long Go(string folder, string pattern, DateTime prepare, bool delete)
        {
            long hash = 0;
            var o = new DirectoryInfo(folder);
            if (!o.Exists || (o.Attributes & FileAttributes.ReparsePoint) != 0) return 0;
            try
            {
                foreach (var f in o.GetFiles(pattern))
                {
                    try
                    {
                        if ((f.Attributes & FileAttributes.ReparsePoint) != 0 || f.LastWriteTime >= prepare || f.CreationTime >= prepare) continue;
                        var g = f.Length;
                        if (delete) { f.IsReadOnly = false; f.Delete(); }
                        hash += g;
                    }
                    catch (IOException) { }
                    catch (UnauthorizedAccessException) { }
                }
                if (pattern == "*") foreach (var u in o.GetDirectories())
                {
                    if ((u.Attributes & FileAttributes.ReparsePoint) != 0) continue;
                    var old = u.CreationTime < prepare;
                    hash += Go(u.FullName, pattern, prepare, delete);
                    if (delete && old) try { u.Delete(); } catch (IOException) { } catch (UnauthorizedAccessException) { }
                }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            return hash;
        }
    }

    public class Device { public string Model, Vendor, Url; public Func<string> Kind, Details, Drivers; public bool Missing, Drive; public string Title { get { return Model ?? Localization.T("Unknown device", "Unbekanntes Gerät"); } } }

    public static class Hardware
    {
        static List<Dictionary<string, object>> Ask(string region, string wql)
        {
            var l = new List<Dictionary<string, object>>();
            try
            {
                using (var s = new ManagementObjectSearcher(region, wql))
                using (var c = s.Get())
                    foreach (ManagementBaseObject o in c) using (o)
                        l.Add(o.Properties.Cast<PropertyData>().ToDictionary(p => p.Name, p => p.Value));
            }
            catch (ManagementException x) { Log.Write("Hardware: " + x.Message + " " + wql); }
            return l;
        }
        static string T(Dictionary<string, object> d, string k) { object v; return d.TryGetValue(k, out v) && v != null ? Regex.Replace(Convert.ToString(v, System.Globalization.CultureInfo.InvariantCulture), @"\s+", " ").Trim() : ""; }
        static double Z(Dictionary<string, object> d, string k) { double v; return double.TryParse(T(d, k), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out v) ? v : 0; }
        static Func<string> Fixed(string s) { return () => s; } // the same in both languages
        static string Short(string s) { return Regex.Replace(Regex.Replace(s, @"\((R|TM|C)\)|®|™", "", RegexOptions.IgnoreCase), @"\s+", " ").Trim(); }

        public static string NvidiaVersion(string v)
        {
            var z = v.Replace(".", "");
            return z.Length < 5 ? v : z.Substring(z.Length - 5, 3) + "." + z.Substring(z.Length - 2);
        }

        public static void Link(Device g, string vendor, Vendor[] list)
        {
            var h = list.FirstOrDefault(x => Regex.IsMatch(vendor, @"\b" + Regex.Escape(x.search), RegexOptions.IgnoreCase));
            if (h == null) return;
            g.Vendor = h.name;
            g.Url = h.url.Replace("{0}", Uri.EscapeDataString(g.Model));
        }

        public static List<Device> Read()
        {
            var hl = Json.Load<Vendor[]>("vendors.json");
            var l = new List<Device>();
            Action<Device, string> add = (g, h) => { Link(g, h, hl); l.Add(g); };
            var drivers = Ask(@"root\cimv2", "SELECT DeviceID,DriverVersion,DriverDate FROM Win32_PnPSignedDriver WHERE DeviceClass='DISPLAY' OR DeviceClass='NET' OR DeviceClass='MEDIA'")
                .GroupBy(d => T(d, "DeviceID").ToUpperInvariant()).ToDictionary(g => g.Key, g => g.First());
            Func<string, string> from = dat => dat.Length > 7 ? Localization.T(" from ", " vom ") + Clock.Date(ManagementDateTimeConverter.ToDateTime(dat)) : "";
            Func<string, bool, Func<string>> state = (id, nv) =>
            {
                Dictionary<string, object> d;
                if (!drivers.TryGetValue(id.ToUpperInvariant(), out d) || T(d, "DriverVersion") == "") return null;
                var v = T(d, "DriverVersion"); var dat = T(d, "DriverDate");
                if (nv) v = NvidiaVersion(v); return () => Localization.T("Driver ", "Treiber ") + v + from(dat);
            };

            foreach (var d in Ask(@"root\cimv2", "SELECT Caption,OSArchitecture FROM Win32_OperatingSystem"))
                l.Add(new Device { Kind = () => Localization.T("System", "System"), Model = T(d, "Caption").Replace("Microsoft ", ""), Details = () => "Version " + RegistryAccess.Read(@"HKLM\SOFTWARE\Microsoft\Windows NT\CurrentVersion", "DisplayVersion") + ", " + (T(d, "OSArchitecture").StartsWith("ARM") ? "ARM, " : "") + (Environment.Is64BitOperatingSystem ? "64" : "32") + Localization.T("-bit", "-Bit") });

            var bios = Ask(@"root\cimv2", "SELECT SMBIOSBIOSVersion,ReleaseDate FROM Win32_BIOS").FirstOrDefault();
            Func<string> biosText = () => bios == null ? "" : "BIOS " + T(bios, "SMBIOSBIOSVersion") + from(T(bios, "ReleaseDate"));
            foreach (var d in Ask(@"root\cimv2", "SELECT Manufacturer,Product FROM Win32_BaseBoard").Take(1))
            {
                var g = new Device { Kind = () => Localization.T("Motherboard", "Mainboard"), Model = T(d, "Product"), Details = biosText };
                add(g, T(d, "Manufacturer"));
                g.Model = (g.Vendor ?? T(d, "Manufacturer")) + " " + g.Model;
            }
            var store = new Dictionary<string, double>();
            using (var k = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}"))
                if (k != null) foreach (var n in k.GetSubKeyNames().Where(x => Regex.IsMatch(x, @"^\d{4}$")))
                    try { using (var u = k.OpenSubKey(n)) { var q = u.GetValue("HardwareInformation.qwMemorySize"); if (q is long) store[Convert.ToString(u.GetValue("DriverDesc"))] = (long)q; } }
                    catch (System.Security.SecurityException) { }
            foreach (var d in Ask(@"root\cimv2", "SELECT Name,AdapterCompatibility,PNPDeviceID,AdapterRAM FROM Win32_VideoController").Where(x => T(x, "PNPDeviceID").StartsWith("PCI", StringComparison.OrdinalIgnoreCase)))
            {
                double b; if (!store.TryGetValue(T(d, "Name"), out b)) b = Z(d, "AdapterRAM");
                var nv = T(d, "Name").IndexOf("nvidia", StringComparison.OrdinalIgnoreCase) >= 0;
                add(new Device { Kind = () => Localization.T("Graphics card", "Grafikkarte"), Model = Short(T(d, "Name")), Details = () => b > 0 ? Math.Round(b / 1073741824, 1).ToString(Localization.Culture) + Localization.T(" GB memory", " GB Speicher") : "", Drivers = state(T(d, "PNPDeviceID"), nv) }, T(d, "AdapterCompatibility") + " " + T(d, "Name"));
            }
            foreach (var d in Ask(@"root\cimv2", "SELECT Name,Manufacturer,NumberOfCores,NumberOfLogicalProcessors,SocketDesignation FROM Win32_Processor"))
                add(new Device { Kind = () => Localization.T("Processor", "Prozessor"), Model = Regex.Replace(Short(T(d, "Name")), @" (\d+-Core Processor|CPU @.*)$", ""), Details = () => Localization.Total((int)Z(d, "NumberOfCores"), "core", "cores", "Kern", "Kerne") + ", " + T(d, "NumberOfLogicalProcessors") + Localization.T(" threads, socket ", " Threads, Sockel ") + T(d, "SocketDesignation") }, T(d, "Name") + " " + T(d, "Manufacturer"));
            foreach (var g in Ask(@"root\cimv2", "SELECT Manufacturer,PartNumber,Capacity,ConfiguredClockSpeed,SMBIOSMemoryType FROM Win32_PhysicalMemory").GroupBy(d => T(d, "Manufacturer") + "|" + T(d, "PartNumber") + "|" + T(d, "Capacity")))
            {
                var d = g.First(); var type = (int)Z(d, "SMBIOSMemoryType");
                l.Add(new Device { Kind = () => Localization.T("Memory", "Arbeitsspeicher"), Model = (T(d, "Manufacturer") + " " + T(d, "PartNumber")).Trim(), Details = Fixed(g.Count() + " × " + Math.Round(Z(d, "Capacity") / 1073741824) + " GB" + (type == 26 ? " DDR4" : type == 34 ? " DDR5" : type == 24 ? " DDR3" : "") + (Z(d, "ConfiguredClockSpeed") > 0 ? ", " + T(d, "ConfiguredClockSpeed") + " MT/s" : "")) });
            }
            foreach (var d in Ask(@"root\Microsoft\Windows\Storage", "SELECT FriendlyName,Size,BusType,FirmwareVersion FROM MSFT_PhysicalDisk"))
            {
                var bus = (int)Z(d, "BusType"); if (bus == 7) continue; // leave out USB drives
                add(new Device { Drive = true, Kind = () => Localization.T("Drive", "Laufwerk"), Model = T(d, "FriendlyName"), Details = Fixed(Math.Round(Z(d, "Size") / 1e9) + " GB" + (bus == 17 ? ", NVMe" : bus == 11 ? ", SATA" : "") + (T(d, "FirmwareVersion") == "" ? "" : ", Firmware " + T(d, "FirmwareVersion"))) }, T(d, "FriendlyName"));
            }
            foreach (var d in Ask(@"root\cimv2", "SELECT Name,Manufacturer,PNPDeviceID,NetConnectionID FROM Win32_NetworkAdapter WHERE PhysicalAdapter=TRUE").Where(x => Regex.IsMatch(T(x, "PNPDeviceID"), "^(PCI|USB)", RegexOptions.IgnoreCase)))
                add(new Device { Kind = () => Localization.T("Network", "Netzwerk"), Model = Short(T(d, "Name")), Details = Fixed(T(d, "NetConnectionID")), Drivers = state(T(d, "PNPDeviceID"), false) }, T(d, "Name") + " " + T(d, "Manufacturer"));
            foreach (var d in Ask(@"root\cimv2", "SELECT Name,Manufacturer,PNPDeviceID FROM Win32_SoundDevice").Where(x => Regex.IsMatch(T(x, "PNPDeviceID"), "^(HDAUDIO|INTELAUDIO|USB)", RegexOptions.IgnoreCase)).GroupBy(x => T(x, "Name")).Select(x => x.First()))
                add(new Device { Kind = () => Localization.T("Audio", "Audio"), Model = Short(T(d, "Name")), Details = Fixed(""), Drivers = state(T(d, "PNPDeviceID"), false) }, T(d, "Name") + " " + T(d, "Manufacturer"));
            foreach (var d in Ask(@"root\cimv2", "SELECT Name,PNPDeviceID FROM Win32_PnPEntity WHERE ConfigManagerErrorCode=28"))
            {
                var id = Regex.Match(T(d, "PNPDeviceID"), @"^[^\\]+\\[^\\]*?((VEN|VID)_[0-9A-F]{4}&(DEV|PID)_[0-9A-F]{4})", RegexOptions.IgnoreCase);
                l.Insert(0, new Device { Kind = () => Localization.T("Device", "Gerät"), Model = T(d, "Name") == "" ? null : T(d, "Name"), Details = () => Localization.T("Hardware ID ", "Hardware-ID ") + (id.Success ? id.Groups[1].Value : T(d, "PNPDeviceID")), Missing = true, Url = id.Success ? "https://www.catalog.update.microsoft.com/Search.aspx?q=" + Uri.EscapeDataString(id.Groups[1].Value) : null });
            }
            return l;
        }
    }

    public static class IconStore
    {
        static volatile Dictionary<string, string> display;
        // The program brings no foreign logos. They come from this PC, otherwise from the internet (see Network).
        static Dictionary<string, string> Display()
        {
            var done = display;
            if (done == null)
            {
                var fresh = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                foreach (var e in InstalledApps.All()) if (e.Name != "" && (!fresh.ContainsKey(e.Name) || fresh[e.Name] == null)) fresh[e.Name] = e.Icon;
                display = done = fresh;
            }
            return done;
        }
        // WinGet does not match some things, games for example. Then the exact name counts.
        public static bool Installed(string name, bool exact = false) { return exact ? Display().ContainsKey(name) : Display().Keys.Any(x => x.StartsWith(name, StringComparison.OrdinalIgnoreCase)); }
        public static string PathFor(string name) { return Display().Where(x => x.Value != null && x.Key.StartsWith(name, StringComparison.OrdinalIgnoreCase)).OrderBy(x => x.Key.Length).Select(x => x.Value).FirstOrDefault(); }
        public static void Forget() { display = null; }

        internal const string Packages = @"Software\Classes\Local Settings\Software\Microsoft\Windows\CurrentVersion\AppModel\Repository\Packages";
        // Icon of a Windows app from its package folder.
        public static ImageSource App(string name)
        {
            try
            {
                using (var k = Registry.CurrentUser.OpenSubKey(Packages))
                {
                    if (k == null) return null;
                    foreach (var n in k.GetSubKeyNames().Where(x => x.StartsWith(name + "_", StringComparison.OrdinalIgnoreCase)))
                    using (var u = k.OpenSubKey(n))
                    {
                        var o = u.GetValue("PackageRootFolder") as string; if (o == null || !File.Exists(Path.Combine(o, "AppxManifest.xml"))) continue;
                        var m = Regex.Match(File.ReadAllText(Path.Combine(o, "AppxManifest.xml")), "Square44x44Logo=\"([^\"]+)\""); if (!m.Success) continue;
                        var image = Path.Combine(o, m.Groups[1].Value); var folder = Path.GetDirectoryName(image); if (!Directory.Exists(folder)) continue;
                        var d = Directory.GetFiles(folder, Path.GetFileNameWithoutExtension(image) + "*.png").Where(x => !Regex.IsMatch(x, "contrast|lightunplated", RegexOptions.IgnoreCase))
                            .OrderBy(x => { var g = Regex.Match(x, @"targetsize-(\d+)"); return g.Success ? Math.Abs(int.Parse(g.Groups[1].Value) - 64) : 1000; }).ThenBy(x => x.Contains("unplated") ? 0 : 1).ThenByDescending(x => new FileInfo(x).Length).FirstOrDefault();
                        if (d != null) return Decode(File.ReadAllBytes(d));
                    }
                }
            }
            catch (IOException) { } catch (UnauthorizedAccessException) { } catch (System.Security.SecurityException) { }
            return null;
        }

        public static string Cache { get { return Path.Combine(AppLocation.Data, "Icons"); } }

        // The source is a domain (Google's icon service, DuckDuckGo as a fallback) or a fixed address.
        public static string[] Addresses(string source)
        {
            if (source.StartsWith("https://")) return new[] { source };
            return new[] { "https://www.google.com/s2/favicons?sz=64&domain_url=" + Uri.EscapeDataString("https://" + source), "https://icons.duckduckgo.com/ip3/" + source.Split('/')[0] + ".ico" };
        }

        // Downloads missing icons at the same time and keeps them on the disk. What fails is missing in the result.
        public static Dictionary<string, ImageSource> Network(IEnumerable<string> sources)
        {
            var d = new System.Collections.Concurrent.ConcurrentDictionary<string, ImageSource>();
            System.Net.ServicePointManager.DefaultConnectionLimit = Math.Max(8, System.Net.ServicePointManager.DefaultConnectionLimit);
            try { Directory.CreateDirectory(Cache); } catch (IOException) { } catch (UnauthorizedAccessException) { }
            int error = 0;
            System.Threading.Tasks.Parallel.ForEach(sources.Distinct(), new System.Threading.Tasks.ParallelOptions { MaxDegreeOfParallelism = 8 }, q =>
            {
                string name; using (var s = System.Security.Cryptography.SHA256.Create()) name = BitConverter.ToString(s.ComputeHash(Encoding.UTF8.GetBytes(q))).Replace("-", "").Substring(0, 32);
                var file = Path.Combine(Cache, name + ".img"); ImageSource b = null;
                try { if (File.Exists(file)) b = Decode(File.ReadAllBytes(file)); } catch (IOException) { } catch (UnauthorizedAccessException) { }
                foreach (var a in Addresses(q))
                {
                    // After many failures there is probably no internet. Then do not wait any longer.
                    if (b != null || System.Threading.Volatile.Read(ref error) > 12) break;
                    try
                    {
                        var raw = Bytes(a); b = Decode(raw);
                        if (b != null) File.WriteAllBytes(file, raw);
                    }
                    catch (System.Net.WebException x) { System.Threading.Interlocked.Increment(ref error); Log.Write("Icon " + q + ": " + x.Message); }
                    catch (IOException) { } catch (UnauthorizedAccessException) { }
                }
                if (b != null) d[q] = b;
            });
            return new Dictionary<string, ImageSource>(d);
        }
        static byte[] Bytes(string url)
        {
            using (var q = GitHub.Fetch(url, 8000)) using (var z = new MemoryStream())
            {
                var p = new byte[16384]; int n;
                while ((n = q.Read(p, 0, p.Length)) > 0) { z.Write(p, 0, n); if (z.Length > 1048576) throw new IOException(Localization.T("The image is too large.", "Das Bild ist zu groß.")); }
                return z.ToArray();
            }
        }

        public static ImageSource Decode(byte[] raw)
        {
            try
            {
                using (var m = new MemoryStream(raw))
                {
                    var images = BitmapDecoder.Create(m, BitmapCreateOptions.None, BitmapCacheOption.OnLoad).Frames.OrderBy(x => x.PixelWidth).ToList();
                    var b = images.FirstOrDefault(x => x.PixelWidth >= 64) ?? images.LastOrDefault();
                    if (b == null || b.PixelWidth > 2048 || b.PixelHeight > 2048) return null;
                    b.Freeze(); return b;
                }
            }
            catch (NotSupportedException) { return null; }
            catch (FileFormatException) { return null; }
            catch (ArgumentException) { return null; }
            catch (OverflowException) { return null; }
            catch (COMException) { return null; }
            catch (IOException) { return null; }
        }

        // Average brightness (0 to 255) of a cut-out icon, -1 if it has a background of its own.
        public static double Brightness(BitmapSource b)
        {
            var c = new FormatConvertedBitmap(b, PixelFormats.Bgra32, null, 0); var w = c.PixelWidth; var p = new byte[w * 4 * c.PixelHeight]; c.CopyPixels(p, w * 4, 0);
            double hash = 0; int opaque = 0, free = 0;
            for (int i = 0; i < p.Length; i += 4)
                if (p[i + 3] < 40) free++; else if (p[i + 3] > 160) { opaque++; hash += .114 * p[i] + .587 * p[i + 1] + .299 * p[i + 2]; }
            return opaque == 0 || free * 6 < p.Length / 4 ? -1 : hash / opaque;
        }

        public static ImageSource Load(string file)
        {
            try
            {
                if (file == null || file.StartsWith(@"\\") || !File.Exists(file)) return null;
                using (var i = Icon.ExtractAssociatedIcon(file))
                {
                    if (i == null) return null;
                    var b = Imaging.CreateBitmapSourceFromHIcon(i.Handle, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
                    b.Freeze();
                    return b;
                }
            }
            catch (ArgumentException) { return null; }
            catch (IOException) { return null; }
            catch (UnauthorizedAccessException) { return null; }
        }
    }

    public static class Account
    {
        [DllImport("wtsapi32.dll", CharSet = CharSet.Unicode)]
        static extern bool WTSQuerySessionInformation(IntPtr server, int session, int className, out IntPtr buffer, out int length);
        [DllImport("wtsapi32.dll")]
        static extern void WTSFreeMemory(IntPtr p);

        // Who is signed in on the PC. If that differs from the running account, user tweaks would hit the wrong account.
        public static string SignedIn()
        {
            IntPtr p; int n;
            if (!WTSQuerySessionInformation(IntPtr.Zero, -1, 5, out p, out n)) return null;
            try { return Marshal.PtrToStringUni(p); } finally { WTSFreeMemory(p); }
        }
        public static bool Different { get { var a = SignedIn(); return !string.IsNullOrEmpty(a) && !a.Equals(Environment.UserName, StringComparison.OrdinalIgnoreCase); } }
    }
}
