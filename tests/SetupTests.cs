// Checks setup, portable kind and self-update. All places are simulated: its own temp folder and HKCU\Software\WUT-Test…
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

namespace WinUtilityTools
{
    public static partial class Tests
    {
        static string NewFolder() { var o = Path.Combine(Path.GetTempPath(), "wut-" + Guid.NewGuid().ToString("N").Substring(0, 8)); Directory.CreateDirectory(o); return o; }
        static readonly SecurityIdentifier Self = WindowsIdentity.GetCurrent().User;
        static byte[] Content(string text, int length) { return Encoding.UTF8.GetBytes(text.PadRight(length, '.')); }

        // Redirects the setup to a sample folder and below a sample key.
        static void PrepareSetup(string o, string key, string gate)
        {
            foreach (var x in new[] { "Programme", "Start", "Desktop", "Lokal" }) Directory.CreateDirectory(Path.Combine(o, x));
            Installation.Key = key + @"\Uninstall\WinUtilityTools"; Installer.DefaultValue = Path.Combine(o, "Programme", Project.Name); Installer.StartMenu = Path.Combine(o, "Start"); Installer.Desktop = Path.Combine(o, "Desktop"); Installer.Local = Path.Combine(o, "Lokal");
            using (Registry.CurrentUser.CreateSubKey(key.Substring(5) + @"\Uninstall")) { } // In Windows the key above always exists.
            Installer.LockDown = new[] { gate + "-1", gate + "-2" }; Installer.DataLocations = new[] { "Einstellungen", "EinstellungenAlt", "Speicher", "SpeicherAlt" }.Select(x => key + @"\Daten\" + x).ToArray();
            Installer.WeakSpot = x => null; Installer.CreateFolder = x => Directory.CreateDirectory(x); Installer.Program = () => Content("WUT 1", 5000); Installer.Version = new Version(0, 7, 0);
        }
        // Runs in a process of its own: Tests.exe --setup-probe <folder> <lock> <arguments for the setup>
        static int SetupSample(string[] a)
        {
            PrepareSetup(a[1], B + @"\Setup", a[2]); return Installer.Main(a.Skip(3).ToArray());
        }

        // Everything the setup could change: files with content, empty folders and the registry.
        static string State(string o)
        {
            return string.Join("\n", Directory.GetFileSystemEntries(o, "*", SearchOption.AllDirectories).OrderBy(x => x, StringComparer.Ordinal).Select(x => x.Substring(o.Length) + (File.Exists(x) ? " " + Hash(File.ReadAllBytes(x)) : ""))) + "\n" + Content(B + @"\Setup");
        }
        static int ErrorValue(Action a) { try { a(); return 0; } catch (ExitCodeException x) { return x.Value; } }

        static void Setuptests()
        {
            var o = NewFolder(); var gate = @"Local\WUT-Test-" + Guid.NewGuid().ToString("N"); var here = Environment.CurrentDirectory; Action<string> silent = z => { }; var real = Installer.beforeStep;
            PrepareSetup(o, B + @"\Setup", gate); Installer.OwnItems = Path.Combine(o, "WinUtilityTools-Setup.exe"); File.WriteAllBytes(Installer.OwnItems, Content("Setup 1", 3000));
            var target = Installer.DefaultValue; var exe = Path.Combine(target, "WinUtilityTools.exe"); var gone = Path.Combine(target, "Uninstall.exe"); Func<string, string> reg = n => RegistryAccess.ToText(RegistryAccess.Read(Installation.Key, n)); var dir = Path.Combine(o, "Programme");
            // Stops before every single change. After that the state has to be the same as before.
            Func<Action, string, int> cancel = (perform, what) =>
            {
                var expected = State(o); int n = 0, i = 0;
                for (i = 1; i < 100; i++)
                {
                    n = 0; Installer.beforeStep = () => { if (++n == i) throw new InvalidOperationException("Absicht"); }; var arrived = false;
                    try { perform(); } catch (InvalidOperationException x) { arrived = x.Message == "Absicht"; } finally { Installer.beforeStep = real; }
                    if (!arrived) break; var isMatch = State(o); Is(isMatch == expected, what + ", Abbruch " + i + ": voriger Stand" + (isMatch == expected ? "" : "\n" + expected + "\n---\n" + isMatch));
                }
                return i - 1; // In the end it ran through.
            };
            try
            {
                // Install, into an empty existing folder too.
                Is(Installer.Existing == null && Installer.DesktopDefault, "nothing installed yet"); Directory.CreateDirectory(target);
                var steps = cancel(() => Installer.Install(target, true, silent), "Installieren"); Is(steps > 20, "steps on installing: " + steps);
                Is(File.ReadAllBytes(exe).SequenceEqual(Content("WUT 1", 5000)) && File.ReadAllBytes(gone).SequenceEqual(Content("Setup 1", 3000)) && Directory.GetFiles(target).Length == 2, "exactly two files installed");
                Is(Shortcut.PointsTo(Installer.LinkStart, exe) && Shortcut.PointsTo(Installer.LinkDesktop, exe), "Start menu and desktop point to WUT");
                Is(reg("DisplayName") == "Win Utility Tools" && reg("DisplayVersion") == "0.7.0" && reg("Publisher") == "nilszh" && reg("DisplayIcon") == exe && reg("EstimatedSize") == "7" && reg("UninstallString") == "\"" + gone + "\"" && reg("QuietUninstallString") == "\"" + gone + "\" /S" && reg("InstallLocation") == target, "entry under “Installed apps”");
                using (var k = Registry.CurrentUser.OpenSubKey(Installation.Key.Substring(5))) { var e = InstalledApps.Read(k, @"ARP\User\X64\WinUtilityTools"); Is(e.Name == Project.Name && e.Icon == exe && !e.Pinned && !e.Hidden, "Windows can show and remove it"); }
                Is(ErrorValue(() => Installer.Install(Path.Combine(dir, "Anders"), true, silent)) == ExitCodes.Details && !Directory.Exists(Path.Combine(dir, "Anders")), "other folder rejected while WUT is installed");

                // Update: foreign files stay, a deleted desktop icon does not come back, an error restores everything.
                File.WriteAllText(Path.Combine(target, "eigenes.txt"), "fremd"); File.Delete(Installer.LinkDesktop); Installer.Program = () => Content("WUT 2", 9000); File.WriteAllBytes(Installer.OwnItems, Content("Setup 2", 3000)); Installer.Version = new Version(0, 8, 0);
                Is(!Installer.DesktopDefault && Installer.Existing == target, "existing installation detected"); steps = cancel(() => Installer.Install(target, Installer.DesktopDefault, silent), "Aktualisieren"); Is(steps > 20, "steps on updating: " + steps);
                Is(File.ReadAllBytes(exe).SequenceEqual(Content("WUT 2", 9000)) && File.ReadAllBytes(gone).SequenceEqual(Content("Setup 2", 3000)) && reg("DisplayVersion") == "0.8.0" && Directory.GetFiles(target).Length == 3 && !File.Exists(Installer.LinkDesktop), "updated, foreign things still there");
                Installer.Install(target, true, silent); Is(File.Exists(Installer.LinkDesktop), "icon on request"); Installer.Install(target, false, silent); Is(!File.Exists(Installer.LinkDesktop) && File.Exists(Installer.LinkStart), "icon deselected");
                // A file is in use: the setup fails and leaves everything as it is.
                var expected2 = State(o); using (new FileStream(exe, FileMode.Open, FileAccess.Read, FileShare.Read)) { var no = false; try { Installer.Install(target, false, silent); } catch (IOException) { no = true; } Is(no, "locked file: reported"); } Is(State(o) == expected2, "locked file: previous state");
                // Crash between the two renames.
                File.Move(exe, exe + ".alt"); Installer.Install(target, false, silent); Is(File.Exists(exe) && !File.Exists(exe + ".alt"), "repaired after a crash");

                // WUT is running: nothing happens, the message asks to close it.
                bool free; foreach (var n in Installer.LockDown) using (new System.Threading.Mutex(true, n, out free))
                {
                    expected2 = State(o); var m = ErrorText(() => Installer.Install(target, false, silent)); Is(m.Contains(T("Please close it", "Bitte schließe es")) && ErrorValue(() => Installer.Remove(target, true, silent)) == ExitCodes.Running, "still running: " + m);
                    Is(Installer.Run(new[] { "/S" }) == ExitCodes.Running && Installer.Run(new[] { "/uninstall", "/S" }) == ExitCodes.Running && State(o) == expected2, "still running, silent: return value and nothing changed");
                }

                // Uninstall with a foreign file. A cancellation can be continued at every point.
                var data = Installer.DataLocations; Action putData = () =>
                {
                    RegistryAccess.Write(data[0], "Stil", "win", RegistryValueKind.String); RegistryAccess.Write(data[0] + @"\GitHub", "Limit", "1", RegistryValueKind.String); RegistryAccess.Write(data[1], "Stil", "win", RegistryValueKind.String);
                    foreach (var d in data.Skip(2)) { RegistryAccess.Write(d + @"\Sicherung\" + Self.Value, "Verlauf", "[]", RegistryValueKind.String); RegistryAccess.Write(d + @"\Sicherung\S-1-5-21-9", "Verlauf", "[]", RegistryValueKind.String); }
                    foreach (var f in new[] { @"Logs\24-12-2026_10-11-12.log", @"Logs\meins.log", @"Icons\" + new string('a', 32) + ".img", @"Startup\start-" + new string('b', 32) }) { var p = Path.Combine(o, "Lokal", Project.Name, f); Directory.CreateDirectory(Path.GetDirectoryName(p)); File.WriteAllText(p, "x"); }
                };
                putData(); var dataState = Content(B + @"\Setup\Daten"); int step = 0, place = 0; Action<bool> remove = with => { for (place = 1; place < 60; place++) { step = 0; Installer.beforeStep = () => { if (++step == place) throw new InvalidOperationException("Absicht"); }; try { Is(Installer.Remove(target, with, silent), "folder stays because of a foreign file"); break; } catch (InvalidOperationException x) { if (x.Message != "Absicht") throw; Is(Installer.Target(null) == target, "after cancelling " + place + " possible once more"); } } Installer.beforeStep = real; };
                Directory.CreateDirectory(Path.Combine(target, "Unterordner")); File.WriteAllText(Path.Combine(target, "Unterordner", "auch.txt"), "fremd"); Installer.Install(target, true, silent); File.Delete(Installer.LinkDesktop); Shortcut.Write(Installer.LinkDesktop, Path.Combine(target, "eigenes.txt"));
                remove(false); Is(place > 5 && Directory.GetFileSystemEntries(target).Length == 2 && File.ReadAllText(Path.Combine(target, "eigenes.txt")) == "fremd" && File.Exists(Path.Combine(target, "Unterordner", "auch.txt")), "foreign files stay");
                Is(!RegistryAccess.Exists(Installation.Key) && !File.Exists(Installer.LinkStart) && File.Exists(Installer.LinkDesktop), "entry and own shortcut gone, redirected one stays"); File.Delete(Installer.LinkDesktop);
                Is(Content(B + @"\Setup\Daten") == dataState && Directory.GetFiles(Path.Combine(o, "Lokal"), "*", SearchOption.AllDirectories).Length == 4, "settings and backups kept");

                // Foreign files in the target folder: installing refused. Empty: the folder disappears completely on removal, the one created above it too.
                Is(ErrorValue(() => Installer.Install(target, true, silent)) == ExitCodes.Details, "folder with foreign files rejected"); Directory.Delete(target, true); var deep = Path.Combine(dir, "Neu", "Darin");
                Is(Installer.Run(new[] { "/S", "/D=" + deep }) == ExitCodes.Good && Installer.Existing == deep, "silent into a new folder"); Is(!Installer.Remove(deep, true, silent) && !Directory.Exists(Path.Combine(dir, "Neu")) && Directory.Exists(dir), "created folders gone, existing ones stay");
                Is(!RegistryAccess.Exists(data[0]) && !RegistryAccess.Exists(data[1]) && !RegistryAccess.Exists(data[2] + @"\Sicherung\" + Self.Value) && RegistryAccess.Exists(data[2] + @"\Sicherung\S-1-5-21-9") && RegistryAccess.Exists(data[3] + @"\Sicherung\S-1-5-21-9"), "own data deleted, that of other accounts not");
                var remainder = Directory.GetFiles(Path.Combine(o, "Lokal"), "*", SearchOption.AllDirectories); Is(remainder.Length == 1 && remainder[0].EndsWith("meins.log"), "only own things deleted in the data folders: " + string.Join("|", remainder));
                // A planted folder is not entered.
                var remote = Path.Combine(o, "Fern"); Directory.CreateDirectory(remote); File.WriteAllText(Path.Combine(remote, "24-12-2026_10-11-12.log"), "x"); Directory.Delete(Path.Combine(o, "Lokal", Project.Name), true); Directory.CreateDirectory(Path.Combine(o, "Lokal", Project.Name)); var fork = Path.Combine(o, "Lokal", Project.Name, "Logs");
                Is(Runner.Start(Runner.System32("cmd.exe"), "/c mklink /J \"" + fork + "\" \"" + remote + "\"", null).Code == 0, "shortcut created"); Installer.Install(target, true, silent); Installer.Remove(target, true, silent); Is(File.Exists(Path.Combine(remote, "24-12-2026_10-11-12.log")) && !Directory.Exists(target), "linked data folder not entered"); Directory.Delete(fork);

                // Silent, with return values.
                Func<string, int> run = s => Installer.Run(s.Split('~')); Is(run("/S~/uninstall") == ExitCodes.NotThere && run("/S~/x") == ExitCodes.Details && run("/S~/D=Ordner") == ExitCodes.Details && run(@"/S~/D=C:\") == ExitCodes.Details && run("/S~/D=" + Environment.GetFolderPath(Environment.SpecialFolder.Windows) + @"\WUT") == ExitCodes.Details, "silent: wrong arguments");
                Is(run("/s") == ExitCodes.Good && File.Exists(exe) && File.Exists(Installer.LinkDesktop), "silent at the usual place"); Is(run("/S~/uninstall~/D=" + dir) == ExitCodes.Details && File.Exists(exe), "uninstalling in the wrong folder rejected"); Is(run("/S~/uninstall~/D=" + target) == ExitCodes.Good && !Directory.Exists(target), "uninstalled silently");
                Installer.Program = () => { throw new IOException("Absicht"); }; Is(run("/S") == ExitCodes.Error && !Directory.Exists(target), "silent: error reported, nothing left"); Installer.Program = () => Content("WUT 1", 5000);
                Func<string, string> on = s => { var x = SetupArguments.Read(s.Split(' '), @"C:\x\setup.exe"); return x.Silent + "," + x.Uninstall + "," + x.Folder; }; Is(on(@"/S /D=C:\Program Files\Win Utility Tools") == @"True,False,C:\Program Files\Win Utility Tools" && on("/uninstall") == "False,True," && SetupArguments.Read(new string[0], @"C:\x\uninstall.EXE").Uninstall, "arguments read, without quotation marks too");

                // Real processes: Uninstall.exe is in the folder and cleans itself up at the end.
                File.Copy(typeof(Tests).Assembly.Location, Installer.OwnItems, true); var sample = "--setup-probe \"" + o + "\" \"" + gate + "\" ";
                Is(RunProcess(Installer.OwnItems, sample + "/S") == 0 && File.Exists(gone), "setup as a process"); Is(RunProcess(Installer.OwnItems, sample + "/S /D=" + Path.Combine(dir, "Anders")) == ExitCodes.Details, "return value arrives");
                Is(RunProcess(gone, sample + "/S") == 0 && !RegistryAccess.Exists(Installation.Key), "uninstalling as a process"); for (int i = 0; i < 100 && Directory.Exists(target); i++) System.Threading.Thread.Sleep(200); Is(!Directory.Exists(target) && Directory.Exists(dir), "Uninstall.exe and folder are gone afterwards");
                File.WriteAllBytes(Installer.OwnItems, Content("Setup 1", 3000));

                // Language: Windows sets it, on uninstalling the choice in WUT. The setup never changes an existing choice.
                var location = data[0]; Is(Installer.German(false, "de") && !Installer.German(false, "en") && !Installer.German(false, "fr") && Installer.German(true, "de"), "preselection as in Windows");
                Installer.RememberLanguage(); Is(ValueStore.Read(location, "Sprache") == T("en", "de") && Installer.German(true, "en") == Localization.German, "choice passed on to a fresh WUT"); ValueStore.Write(location, "Sprache", "xx"); Installer.RememberLanguage(); Is(ValueStore.Read(location, "Sprache") == "xx", "existing choice stays");
                using (var k = Registry.CurrentUser.OpenSubKey(location.Substring(5, location.LastIndexOf('\\') - 5), true)) k.DeleteSubKeyTree("Einstellungen"); RegistryAccess.Write(data[1], "Stil", "win", RegistryValueKind.String); Installer.RememberLanguage(); Is(!RegistryAccess.Exists(location), "migration from the former name not disturbed");
                Is(SetupWindow.Inside(@"D:\") == @"D:\Win Utility Tools" && SetupWindow.Inside(@"D:\win utility tools") == @"D:\win utility tools", "chosen folder gets a subfolder of its own");
                FolderPermissions(o);
            }
            finally { Installer.beforeStep = real; Environment.CurrentDirectory = here; Directory.Delete(o, true); Installation.Key = B + @"\Uninstall"; }
        }
        static int RunProcess(string exe, string details) { using (var p = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(exe, details) { UseShellExecute = false, CreateNoWindow = true })) { if (!p.WaitForExit(60000)) { p.Kill(); return -1; } return p.ExitCode; } }

        // Only administrators may change or swap the folder.
        static void FolderPermissions(string o)
        {
            Func<string, int, bool> isOpen = (s, g) => { var x = new DirectorySecurity(); x.SetSecurityDescriptorSddlForm(s); return Permissions.IsOpen(x, g); }; const string good = "O:BAD:(A;OICI;FA;;;SY)(A;OICI;FA;;;BA)";
            Is(!isOpen(good + "(A;OICI;0x1200a9;;;BU)", Permissions.Self), "reading for everybody is allowed"); Is(!isOpen("O:S-1-5-80-956008885-3418522649-1831038044-1853292631-2271478464D:(A;;FA;;;S-1-5-80-956008885-3418522649-1831038044-1853292631-2271478464)(A;OICIIO;FA;;;CO)", Permissions.Self), "Program Files counts as safe");
            foreach (var r in new[] { "FA", "0x1301bf", "0x2", "0x4", "0x100", "GW", "GA", "0x40000", "0x80000" }) Is(isOpen(good + "(A;OICI;" + r + ";;;AU)", Permissions.Self), "writing for others detected: " + r);
            Is(isOpen("O:" + Self.Value + "D:(A;OICI;FA;;;SY)", Permissions.Self), "foreign owner detected"); Is(!isOpen(good + "(A;OICIIO;0x1301bf;;;AU)(A;;0x4;;;AU)", Permissions.Above), "drive with the usual rights works as a place"); foreach (var r in new[] { "0x1301bf", "0x40", "FA" }) Is(isOpen(good + "(A;;" + r + ";;;AU)", Permissions.Above), "swappable folder above detected: " + r);
            Is(Permissions.WeakSpot(Path.Combine(o, "Neu")) != null, "temp folder rejected"); var admin = new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator);
            if (!admin) Is(Permissions.WeakSpot(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "WUT-Test-gibts-nicht")) == null, "Program Files on this PC is safe");
            var real = Installer.WeakSpot; try { Installer.WeakSpot = Permissions.WeakSpot; var m = ErrorText(() => Installer.Check(Path.Combine(o, "Neu"))); Is(m.Contains(T("only administrators", "nur Administratoren")), "rejection is clear: " + m); } finally { Installer.WeakSpot = real; }
            // The rights the setup sets. The owner here is our own account, because entering administrators needs admin rights.
            Is(!Permissions.IsOpen(Permissions.Strict(new SecurityIdentifier("S-1-5-32-544")), Permissions.Self), "rights set are strict"); var d = Path.Combine(o, "Streng"); Directory.CreateDirectory(d, Permissions.Strict(Self));
            try { if (!admin) { var closed = false; try { File.WriteAllText(Path.Combine(d, "x"), "x"); } catch (UnauthorizedAccessException) { closed = true; } Is(closed && Directory.GetFiles(d).Length == 0, "without admin rights: read yes, write no"); } }
            finally { var s = new DirectorySecurity(); s.AddAccessRule(new FileSystemAccessRule(Self, FileSystemRights.FullControl, AccessControlType.Allow)); Directory.SetAccessControl(d, s); }
        }

        // ---------- Portable kind ----------
        // Puts an .exe in another place and everything back afterwards.
        static void Elsewhere(string exe, Action perform)
        {
            var old = new { AppLocation.Exe, AppLocation.Pc, AppLocation.Kind, AppLocation.Data, AppLocation.PerPc, AppLocation.Temp, MainWindow.Settings, BackupStore.BaseDir, Startup.Storage, Installation.Key };
            try { AppLocation.Exe = exe; Installation.Key = B + @"\Uninstall"; perform(); }
            finally { AppLocation.Exe = old.Exe; AppLocation.Pc = old.Pc; AppLocation.Kind = old.Kind; AppLocation.Data = old.Data; AppLocation.PerPc = old.PerPc; AppLocation.Temp = old.Temp; MainWindow.Settings = old.Settings; BackupStore.BaseDir = old.BaseDir; Startup.Storage = old.Storage; Installation.Key = old.Key; }
        }

        static void Portable()
        {
            var o = NewFolder(); var exe = Path.Combine(o, "WinUtilityTools.exe"); var data = Path.Combine(o, "WUT-Data");
            try
            {
                File.WriteAllText(exe, "x"); Elsewhere(exe, () => { AppLocation.Determine(); Is(AppLocation.Kind == RunMode.Standalone && !ValueStore.ToFile(MainWindow.Settings) && !Directory.Exists(data), "without the marker: single file"); RegistryAccess.Write(Installation.Key, "InstallLocation", o.ToUpperInvariant() + "\\", RegistryValueKind.String); AppLocation.Determine(); Is(AppLocation.Kind == RunMode.Installed, "detected as installed"); });
                File.WriteAllText(Path.Combine(o, AppLocation.Marker), "");
                Elsewhere(exe, () =>
                {
                    // Settings of this PC, as from an installed WUT. They must neither apply nor change.
                    var value = Localization.German; Localization.German = !value; Localization.Remember(); Localization.German = value; ValueStore.Write(MainWindow.Settings, "Stil", "kompakt"); BackupStore.Note("vom PC", "x", null); RegistryAccess.Write(B + @"\Tweak", "Zahl", 7, RegistryValueKind.DWord);
                    Func<string> pc = () => Content(B + @"\Einstellungen") + Content(B + @"\Speicher"); var before = pc(); Action<string> on = k => { AppLocation.Pc = () => k; AppLocation.Determine(); };
                    on("GUID-EINS|S-1-5-21-111"); Is(AppLocation.Kind == RunMode.Portable && AppLocation.Locked() == null && AppLocation.Data == data, "detected as portable, folder writable");
                    Is(ValueStore.Read(MainWindow.Settings, "Stil") == null && BackupStore.History().Count == 0, "nothing taken over from the PC"); Localization.Read(); Is(!Localization.German, "language of the PC does not apply"); Localization.German = value; Localization.Remember();
                    ValueStore.Write(MainWindow.Settings, "Stil", "win"); ValueStore.Write(GitHub.CacheKey, "a/b", "1|v1"); var t = new Tweak { id = "tragbar", name = Pair("Tragbar"), reg = new[] { B + @"\Tweak|Zahl|1|0" } }; TweakCore.Enable(t); BackupStore.Note("Tragbar", "an", "t:tragbar");
                    var start = Path.Combine(o, "Autostart"); Directory.CreateDirectory(start); File.WriteAllText(Path.Combine(start, "x.bat"), "rem"); const string id = "start-0123456789abcdef0123456789abcdef"; Startup.Delete(Startup.Read(SampleLocations(B + @"\TragbarStart", start)).Single(), id); Is(File.Exists(Path.Combine(AppLocation.PerPc, "Startup", id)), "deleted startup file is with the PC");

                    // Second PC: same settings but nothing to undo.
                    var one = AppLocation.PerPc; on("GUID-ZWEI|S-1-5-21-111"); Is(AppLocation.PerPc != one && ValueStore.Read(MainWindow.Settings, "Stil") == "win" && ValueStore.Read(GitHub.CacheKey, "a/b") == "1|v1", "second PC: settings apply");
                    Is(BackupStore.Fetch("tragbar") == null && BackupStore.History().Count == 0 && Startup.BackedUp(id) == null, "second PC: no foreign history, no foreign backup"); BackupStore.Note("Zweiter", "x", null);
                    on("GUID-EINS|S-1-5-21-222"); Is(BackupStore.History().Count == 0, "other account on the first PC: separate too");
                    on("GUID-EINS|S-1-5-21-111"); Is(BackupStore.History().Count == 1 && BackupStore.History()[0].Name == "Tragbar", "first PC: history back"); TweakCore.Disable(t); Is((int)RegistryAccess.Read(B + @"\Tweak", "Zahl") == 7, "first PC: undo brings back the old value"); Startup.Fetch(id); Is(File.Exists(Path.Combine(start, "x.bat")), "first PC: startup file back");
                    Is(pc() == before, "registry of the PC unchanged"); var all = Directory.GetFileSystemEntries(data, "*", SearchOption.AllDirectories); Is(!all.Any(x => Regex.IsMatch(x + (File.Exists(x) ? File.ReadAllText(x) : ""), "GUID|S-1-5-21")), "identifier of the PC not readable anywhere");
                    Is(Directory.GetDirectories(Path.Combine(data, "PCs")).All(x => Regex.IsMatch(Path.GetFileName(x), "^[0-9a-f]{32}$")) && !all.Any(x => x.EndsWith(".neu") || x.EndsWith(".tmp")), "no remains"); Is(AppLocation.Pc().Contains("|") && Log.Folder == Path.Combine(data, "Logs") && IconFolder() == Path.Combine(data, "Icons") && AppLocation.Temp.StartsWith(data), "logs, icons and temporary files next to it");

                    // Damaged file: the presets apply, a copy is kept before overwriting.
                    var file = ValueStore.FilePath(MainWindow.Settings); File.WriteAllText(file, "{kaputt"); Is(ValueStore.Read(MainWindow.Settings, "Stil") == null && File.ReadAllText(file) == "{kaputt", "damaged: presets, reading changes nothing"); ValueStore.Write(MainWindow.Settings, "Stil", "win"); Is(ValueStore.Read(MainWindow.Settings, "Stil") == "win" && File.ReadAllText(file + ".damaged") == "{kaputt", "damaged: copy stays");
                    File.SetAttributes(file, FileAttributes.ReadOnly); ValueStore.Write(MainWindow.Settings, "Stil", "kompakt"); Is(ValueStore.Read(MainWindow.Settings, "Stil") == "kompakt", "copied from a CD: read-only file"); ValueStore.Delete(MainWindow.Settings, "Stil"); Is(ValueStore.Read(MainWindow.Settings, "Stil") == null, "value deleted"); OldStyles("portabel"); Is(ValueStore.ToFile(MainWindow.Settings) && pc() == before, "old style only in the file");

                    // Write-protected folder: a clear message instead of a crash.
                    var ban = new FileSystemAccessRule(Self, FileSystemRights.Write | FileSystemRights.Delete, InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit, PropagationFlags.None, AccessControlType.Deny); var right = Directory.GetAccessControl(o); right.AddAccessRule(ban); Directory.SetAccessControl(o, right);
                    try { var g = AppLocation.Locked(); var m = AppLocation.LockedText(g); Is(g != null && m.Contains(o) && m.Contains(T("write-protected", "schreibgeschützten")), "detected as write-protected"); Is(ErrorText(() => ValueStore.Write(MainWindow.Settings, "Stil", "win")).Contains(T("can't save", "kann nicht")), "saving reports the reason"); }
                    finally { right.RemoveAccessRule(ban); Directory.SetAccessControl(o, right); }
                    Is(AppLocation.Locked() == null, "writable again afterwards");
                });
            }
            finally { Directory.Delete(o, true); }
        }
        static string IconFolder() { return IconStore.Cache; }

        // ---------- Self-update of the three kinds ----------
        static void SelfUpdateTest(string project = "nilszh/win-utility-tools")
        {
            var o = NewFolder(); var api = GitHub.Redirect; var restart = SelfUpdate.Restart; var exe = Path.Combine(o, "WinUtilityTools.exe"); var fresh = Content("neue WUT", 4096);
            Func<string, string, GitHub.Release> rel = (day, hash) => new GitHub.Release { tag_name = day, assets = new[] { "SHA256.txt", "WinUtilityTools-Portable.zip", "WinUtilityTools-Setup.exe", "WinUtilityTools.exe" }.Select(n => new GitHub.Asset { name = n, browser_download_url = "https://github.com/" + project + "/releases/download/" + day + "/" + n, digest = "sha256:" + (n == "WinUtilityTools.exe" ? hash : new string('0', 64)) }).ToArray() };
            try
            {
                GitHub.Redirect = u => GitHub.Api + new Uri(u).AbsolutePath.TrimStart('/'); FakeWeb.Raw = p => p.EndsWith("/WinUtilityTools.exe") ? Binary(fresh) : null;
                foreach (RunMode kind in Enum.GetValues(typeof(RunMode))) Elsewhere(exe, () =>
                {
                    Gone(); File.WriteAllText(exe, "alte WUT"); File.Delete(exe + ".alt"); if (kind == RunMode.Portable) File.WriteAllText(Path.Combine(o, AppLocation.Marker), ""); if (kind == RunMode.Installed) { RegistryAccess.Write(Installation.Key, "InstallLocation", o, RegistryValueKind.String); RegistryAccess.Write(Installation.Key, "DisplayVersion", "0.7.0", RegistryValueKind.String); }
                    AppLocation.Pc = () => "probe"; AppLocation.Determine(); Is(AppLocation.Kind == kind, "kind: " + kind); ValueStore.Write(MainWindow.Settings, "Stil", "win"); Func<string> version = () => RegistryAccess.Read(Installation.Key, "DisplayVersion") as string; string started = null; SelfUpdate.Restart = x => started = x;
                    SelfUpdate.Install(rel("v0.9.0", Hash(fresh)), z => { }); Is(started == exe && File.ReadAllBytes(exe).SequenceEqual(fresh) && File.ReadAllText(exe + ".alt") == "alte WUT" && !File.Exists(exe + ".neu"), kind + ": swapped and restarted");
                    Is(version() == (kind == RunMode.Installed ? "0.9.0" : null), kind + ": version under “Installed apps”: " + version()); if (kind == RunMode.Installed) Is((int)RegistryAccess.Read(Installation.Key, "EstimatedSize") == 4 && (int)RegistryAccess.Read(Installation.Key, "VersionMinor") == 9, "size and number too");
                    SelfUpdate.CleanUp(); Is(!File.Exists(exe + ".alt"), kind + ": old file gone"); AppLocation.Determine(); Is(AppLocation.Kind == kind && ValueStore.Read(MainWindow.Settings, "Stil") == "win", kind + ": kind and data stay");

                    // A wrong checksum and a failed start leave everything as it was.
                    var state = File.ReadAllBytes(exe); started = null; Is(ErrorText(() => SelfUpdate.Install(rel("v0.9.1", new string('1', 64)), z => { })) != "" && started == null && File.ReadAllBytes(exe).SequenceEqual(state) && !File.Exists(exe + ".neu"), kind + ": wrong checksum");
                    File.WriteAllText(exe, "läuft"); SelfUpdate.Restart = x => { throw new IOException("Absicht"); }; var arrived = false; try { SelfUpdate.Install(rel("v0.9.1", Hash(fresh)), z => { }); } catch (IOException) { arrived = true; } Is(arrived && File.ReadAllText(exe) == "läuft" && version() == (kind == RunMode.Installed ? SelfUpdate.CurrentVersion.ToString() : null), kind + ": start failed, reset");

                    // Older version: the portable kind must not go back behind 0.7.0.
                    SelfUpdate.Restart = x => started = x; var list = string.Join("|", SelfUpdate.Older(new[] { "v0.6.0", "v0.7.0", "v0.3.0", "v0.8.0" }.Select(x => rel(x, Hash(fresh))), new Version(0, 8, 0)).Select(r => r.tag_name)); Is(list == (kind == RunMode.Portable ? "v0.7.0" : "v0.7.0|v0.6.0"), kind + ": older versions " + list);
                    var m = ErrorText(() => SelfUpdate.Install(rel("v0.6.0", Hash(fresh)), z => { })); Is((m != "") == (kind == RunMode.Portable) && File.ReadAllBytes(exe).SequenceEqual(fresh) == (kind != RunMode.Portable) && version() == (kind == RunMode.Installed ? "0.6.0" : null), kind + ": switch to 0.6.0");
                    // 0.6.0 does not enter itself after an update of its own. The next start catches up on that.
                    Installation.Note(new Version(0, 7, 1)); Is(version() == (kind == RunMode.Installed ? "0.7.1" : null), kind + ": version added at the start");
                });
                // The installed folder counts, not the mere existence of the entry.
                Elsewhere(Path.Combine(o, "anderswo", "WinUtilityTools.exe"), () => { Gone(); RegistryAccess.Write(Installation.Key, "InstallLocation", o, RegistryValueKind.String); AppLocation.Determine(); Installation.Note(new Version(9, 9, 9)); Is(AppLocation.Kind == RunMode.Standalone && RegistryAccess.Read(Installation.Key, "DisplayVersion") == null, "a single file next to an installation does not change its entry"); });
            }
            finally { GitHub.Redirect = api; SelfUpdate.Restart = restart; FakeWeb.Raw = null; Directory.Delete(o, true); }
        }

        // ---------- Window of the setup ----------
        static void CaptureSetup(SetupWindow f, string file)
        {
            f.UpdateLayout(); var name = Path.GetFileNameWithoutExtension(file);
            foreach (var t in All<System.Windows.Controls.TextBlock>(f).Where(x => x.IsVisible && x.Text.Trim() != ""))
            {
                if (t.Text != "English" && t.Text != "Deutsch") Is(!Wrong(Regex.Replace(t.Text, @"[A-Za-z]:\\[^""]*?(?=\. |$)", " "), Localization.German), "wrong language, " + name + ": " + t.Text);
                var r = t.TransformToAncestor(f).TransformBounds(new Rect(0, 0, t.ActualWidth, t.ActualHeight)); Is(r.Left >= 0 && r.Right <= f.ActualWidth, "cut off, " + name + ": " + t.Text);
                if (System.Windows.Controls.Primitives.LayoutInformation.GetLayoutClip(t) != null) Is(false, "cut off, " + name + ": " + t.Text);
            }
            var scroller = All<System.Windows.Controls.ScrollViewer>(f).First(x => x.Content is Region); Is(scroller.ScrollableHeight == 0, "page fits without scrolling, " + name + ": " + scroller.ScrollableHeight);
            var c = (FrameworkElement)f.Content; var b = new RenderTargetBitmap((int)c.ActualWidth, (int)c.ActualHeight, 96, 96, PixelFormats.Pbgra32); var d = new DrawingVisual();
            using (var z = d.RenderOpen()) { var r = new Rect(0, 0, c.ActualWidth, c.ActualHeight); z.DrawRectangle(f.Background, null, r); z.DrawRectangle(new VisualBrush(c) { ViewboxUnits = BrushMappingMode.Absolute, Viewbox = r }, null, r); }
            b.Render(d); var p = new PngBitmapEncoder(); p.Frames.Add(BitmapFrame.Create(b)); using (var s = File.Create(file)) p.Save(s);
        }

        static void SetupImages(string folder, string run)
        {
            var de = run.EndsWith("-de"); Localization.German = de; Directory.CreateDirectory(folder); new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown }; System.Threading.SynchronizationContext.SetSynchronizationContext(new System.Windows.Threading.DispatcherSynchronizationContext()); MainWindow.Motion = () => false;
            var o = NewFolder(); PrepareSetup(o, @"HKCU\Software\" + root, @"Local\WUT-Test-" + Guid.NewGuid().ToString("N")); Installer.OwnItems = Path.Combine(o, "WinUtilityTools-Setup.exe"); File.WriteAllText(Installer.OwnItems, "Setup"); var pointsTo = 0; var started = "";
            Func<string, SetupWindow> fresh = a => { var f = new SetupWindow(SetupArguments.Read(a == "" ? new string[0] : a.Split('~'), Installer.OwnItems)) { Left = -6000, Top = 0, WindowStartupLocation = WindowStartupLocation.Manual, ShowInTaskbar = false, ShowActivated = false }; f.Start = x => started = x; f.Show(); Pump(150); return f; };
            Action<SetupWindow, string> capture = (f, n) => { SetupAccessibility(f, n); CaptureSetup(f, Path.Combine(folder, run + "-" + (++pointsTo) + "-" + n + ".png")); };
            Action<SetupWindow, string> click = (f, n) => { var b = All<System.Windows.Controls.Primitives.ButtonBase>(f).FirstOrDefault(x => x.IsVisible && x.IsEnabled && ((x.Content as string) == n || System.Windows.Automation.AutomationProperties.GetName(x) == n)); Is(b != null, "button in the setup: " + n); if (b == null) return; var h = b as System.Windows.Controls.CheckBox; if (h != null) h.IsChecked = h.IsChecked != true; b.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent)); Pump(50); };
            Action<SetupWindow> wait = f => { var end = DateTime.Now.AddSeconds(20); do Pump(50); while (f.Busy && DateTime.Now < end); Pump(100); }; Func<SetupWindow, string, bool> stands = (f, s) => All<System.Windows.Controls.TextBlock>(f).Any(x => x.IsVisible && x.Text.Contains(s));
            try
            {
                var f = fresh(""); f.Close(); Is(f.Result == ExitCodes.Cancelled && !Directory.Exists(Installer.DefaultValue), "Cancel changes nothing");
                // The images show the usual place, it installs into the sample folder.
                var sample = Installer.DefaultValue; Installer.DefaultValue = @"C:\Program Files\Win Utility Tools"; f = fresh(""); Installer.DefaultValue = sample; Is(stands(f, T("Install WUT", "WUT installieren")), "start page"); capture(f, "start"); ColorChange(f); Is(f.Height <= SystemParameters.WorkArea.Height, "setup fits on the screen");
                click(f, de ? "English" : "Deutsch"); Is(Localization.German == !de && stands(f, T("Install WUT", "WUT installieren")), "language switched"); click(f, de ? "Deutsch" : "English"); Is(Localization.German == de, "language back");
                var field = All<System.Windows.Controls.TextBox>(f).Single(); field.Text = "Unsinn"; click(f, T("Install", "Installieren")); wait(f); Is(f.Result == ExitCodes.Details && stands(f, T("That didn't work", "Das hat nicht geklappt")), "wrong folder reported"); capture(f, "error"); click(f, T("Back", "Zurück")); field = All<System.Windows.Controls.TextBox>(f).Single(); field.Text = sample;
                bool free; using (new System.Threading.Mutex(true, Installer.LockDown[1], out free)) { click(f, T("Install", "Installieren")); wait(f); Is(f.Result == ExitCodes.Running && stands(f, T("Please close WUT first", "Bitte schließe zuerst WUT")), "request to close"); capture(f, "running"); }
                // Stop in the middle of the work so that the image shows it.
                var next = new System.Threading.ManualResetEvent(false); Installer.beforeStep = () => next.WaitOne(20000); click(f, T("Try again", "Erneut versuchen")); Pump(150); capture(f, "working"); f.Close(); Is(f.IsVisible && f.Busy, "closing waits for the setup"); next.Set(); wait(f); Installer.beforeStep = () => { };
                Is(f.Result == ExitCodes.Good && stands(f, T("WUT is installed", "WUT ist installiert")) && ValueStore.Read(Installer.DataLocations[0], "Sprache") == T("en", "de"), "installed, language passed on"); capture(f, "done"); click(f, T("Finish", "Fertig")); Is(started == Path.Combine(sample, "WinUtilityTools.exe"), "WUT started: " + started);
                started = ""; Installer.Version = new Version(0, 8, 0); f = fresh(""); Is(stands(f, T("Update WUT", "WUT aktualisieren")), "update detected"); capture(f, "update"); click(f, T("Create a desktop icon", "Symbol auf dem Desktop anlegen")); click(f, T("Update", "Aktualisieren")); wait(f); Is(!File.Exists(Installer.LinkDesktop) && Installer.ExistingVersion == "0.8.0", "updated without an icon");
                click(f, T("Start WUT now", "WUT jetzt starten")); click(f, T("Finish", "Fertig")); Is(started == "", "not started on request"); Installer.Version = new Version(0, 7, 0); f = fresh(""); Is(stands(f, T("Go back to an older version", "Zu einer älteren Version wechseln")), "older version clearly named"); f.Close();
                Installer.Program = () => { throw new IOException(T("The disk is full.", "Der Datenträger ist voll.")); }; f = fresh(""); click(f, T("Replace", "Ersetzen")); wait(f); Is(f.Result == ExitCodes.Error && stands(f, T("Nothing was changed", "Es wurde nichts geändert")), "error halfway reported"); f.Close();
                File.WriteAllText(Path.Combine(sample, "eigenes.txt"), "fremd"); f = fresh("/uninstall"); Is(All<System.Windows.Controls.CheckBox>(f).Single().IsChecked == false, "preset: keep data"); capture(f, "gone"); click(f, T("Uninstall", "Deinstallieren")); wait(f); Is(f.Result == ExitCodes.Good && stands(f, T("not part of WUT", "nicht zu WUT gehören")) && RegistryAccess.Exists(Installer.DataLocations[0]), "uninstalled, data and foreign file there"); capture(f, "gone-done"); f.Close();
            }
            finally { Installer.beforeStep = () => { }; Directory.Delete(o, true); }
        }
    }
}
