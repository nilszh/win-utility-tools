// Tests for starting from a ZIP, for missing or too long temporary folders and for the message on the "Programs" page.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text.RegularExpressions;
using System.Windows.Automation;
using Microsoft.Win32;

namespace WinUtilityTools
{
    public static partial class Tests
    {
        const string ZipFolder = "96d94559-bfab-4ea3-9b5b-eda6e0b6ba45_WinUtilityTools-Portable.zip.a45"; // measured like this on Windows 11

        static void ZipLaunch()
        {
            var old = ArchiveLaunch.Relocated; var temp = @"C:\Users\Probe\AppData\Local\Temp\";
            try
            {
                ArchiveLaunch.Relocated = () => new[] { @"D:\Tmp\", @"C:\Windows\Temp", null, "" };
                foreach (var x in new[] { ZipFolder, ZipFolder.ToUpperInvariant(), "Temp1_WinUtilityTools-Portable.zip", "Temp12_WUT (1).zip", "7zO4A8B2C1D", "7zO1234.tmp", "Rar$EXa3040.42090", "Rar$EXa3040.42090.rartemp", "Rar$EX00.123" })
                    foreach (var top in new[] { temp, temp.ToUpperInvariant(), temp + @"2\", @"D:\Tmp\", @"d:\tmp\", @"C:\Windows\Temp\", @"\\?\" + temp, temp.Replace('\\', '/') })
                    {
                        Is(ArchiveLaunch.Folder(top + x) != null, "start from the archive: " + top + x); Is(Path.GetFileName(ArchiveLaunch.Folder(top + x + @"\WUT\bin\")) == x, "in a subfolder too: " + top + x);
                    }
                foreach (var x in new[] { @"C:\Users\Probe\Downloads\WinUtilityTools-Portable", @"C:\Users\Probe\Downloads\WinUtilityTools-Portable.zip", @"C:\Users\Probe\Downloads\Temp1_WUT.zip", @"C:\Users\Probe\Downloads\" + ZipFolder, @"E:\7zO4A8B2C1D", @"E:\Rar$EXa3040.42090", @"E:\", @"C:\Program Files\Win Utility Tools",
                    temp, temp + "WUT", temp + "WinUtilityTools-Portable.zip", temp + "WinUtilityTools-Portable", temp + "wut-0123456789abcdef0123456789abcdef", temp + "96d94559-bfab-4ea3-9b5b-eda6e0b6ba45", temp + "Temp1_WUT", temp + "Temp_WUT.zip", temp + "7zOrdner", temp + "7-Zip", temp + "Rar$", temp + @"WUT\" + ZipFolder, @"D:\Tmp\WUT", @"\\server\Temp\" + ZipFolder, "", null })
                    Is(ArchiveLaunch.Folder(x) == null, "no false alarm: " + x);
            }
            finally { ArchiveLaunch.Relocated = old; }
            Is(ArchiveLaunch.Relocated().Any(x => Installation.Same(x, Path.GetTempPath())) && ArchiveLaunch.Folder(Path.GetDirectoryName(System.Reflection.Assembly.GetExecutingAssembly().Location)) == null, "own temp folder known, this program runs normally");

            // With real folders: without and with the marker, short name, old data stays untouched.
            var g = Guid.NewGuid().ToString(); var o = Path.Combine(Path.GetTempPath(), g + "_WUT-Test.zip.0ab"); Directory.CreateDirectory(o);
            try
            {
                var exe = Path.Combine(o, "WinUtilityTools.exe"); File.WriteAllText(exe, "x");
                Elsewhere(exe, () =>
                {
                    AppLocation.Determine(); Is(AppLocation.Kind == RunMode.Standalone && ArchiveLaunch.Folder(AppLocation.Folder) != null, "without the marker WUT takes itself for a single file, it is detected anyway");
                    File.WriteAllText(Path.Combine(o, AppLocation.Marker), ""); AppLocation.Determine(); Is(AppLocation.Kind == RunMode.Portable && ArchiveLaunch.Folder(AppLocation.Folder) != null, "detected with the marker too"); Localization.Read(); var de = Localization.German;
                    Is(!Directory.Exists(Path.Combine(o, AppLocation.DataName)), "detecting creates nothing"); Is(!ArchiveLaunch.Data(o).Any(x => x.Contains(g)) && ArchiveLaunch.Text(new List<string>()).IndexOf(AppLocation.DataName) < 0, "no sentence about it without data");
                    var data = Path.Combine(o, AppLocation.DataName); Directory.CreateDirectory(data); File.WriteAllText(Path.Combine(data, "Settings.json"), "{}"); var next2 = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + "_WUT-Test.zip.0ac"); Directory.CreateDirectory(next2);
                    try { var l = ArchiveLaunch.Data(next2); var t = ArchiveLaunch.Text(l); Is(l.Any(x => x.EndsWith(g + @"_WUT-Test.zip.0ab\WUT-Data")) && t.Contains(l[0]) && File.ReadAllText(Path.Combine(data, "Settings.json")) == "{}", "data of an earlier start stated in the hint and untouched"); } finally { Directory.Delete(next2); }
                });
                var brief = Runner.Start(Runner.System32("cmd.exe"), "/c for %I in (\"" + o + "\") do @echo %~sI", null).Text.Trim();
                if (brief.Contains("~")) Is(ArchiveLaunch.Folder(brief) != null, "short name: " + brief); else Console.WriteLine("There are no short names on this drive.");
            }
            finally { Directory.Delete(o, true); }
            foreach (var de in new[] { false, true }) { var oldLanguage = Localization.German; Localization.German = de; var t = ArchiveLaunch.Text(new List<string> { @"C:\x\WUT-Data" }); Localization.German = oldLanguage; Is(t.Contains(de ? "Alle extrahieren" : "Extract All") && t.Contains(@"C:\x\WUT-Data"), "hint in both languages"); }
        }

        static void TempFolder()
        {
            var o = NewFolder(); var temp = AppLocation.Temp; var baseDir = AppLocation.FallbackBase; var exe = Winget.Exe; var fallback = Path.Combine(o, "Ersatz"); Directory.CreateDirectory(fallback); Func<int> leftovers = () => Directory.GetFileSystemEntries(fallback).Length;
            try
            {
                Is(baseDir == Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Temp"), "fallback is in Windows\\Temp"); AppLocation.FallbackBase = fallback;
                // Folder missing: it is created anew.
                AppLocation.Temp = Path.Combine(o, @"WUT-Data\Temp"); using (var d = new TempFile(".json")) { File.WriteAllText(d.FullPath, "x"); Is(Path.GetDirectoryName(d.FullPath) == AppLocation.Temp && leftovers() == 0, "missing folder created anew"); } Is(Directory.GetFileSystemEntries(AppLocation.Temp).Length == 0, "nothing is left behind");
                Directory.Delete(Path.Combine(o, "WUT-Data"), true); GitHub.InFolder(d => { File.WriteAllText(d, "x"); Is(d.StartsWith(AppLocation.Temp), "installer in the newly created folder"); }); Is(Directory.GetFileSystemEntries(AppLocation.Temp).Length == 0 && leftovers() == 0, "installer folder gone");
                using (new TempFile(".json")) Directory.Delete(Path.Combine(o, "WUT-Data"), true); Is(true, "folder disappeared while in use: cleaning up does not fail");

                // Path too long: exactly at WinGet's limit, 259 characters work, 260 do not. The name has 41.
                foreach (var tooLong in new[] { false, true })
                {
                    var target = 259 - 41 - 1 + (tooLong ? 1 : 0); var lengthy = o; while (target - lengthy.Length > 101) lengthy += "\\" + new string('a', 60); lengthy += "\\" + new string('b', target - lengthy.Length - 1); AppLocation.Temp = lengthy; string p;
                    using (var d = new TempFile(".json")) { p = d.FullPath; File.WriteAllText(p, "x"); Is(p.StartsWith(tooLong ? fallback : lengthy) && p.Length < 260 && (tooLong || p.Length == 259), "length " + p.Length + ", Ersatz: " + tooLong); }
                    Is(!File.Exists(p) && leftovers() == 0, "cleaned up afterwards, fallback: " + tooLong);
                }
                GitHub.InFolder(d => { File.WriteAllText(d, "x"); Is(d.StartsWith(fallback) && Path.GetFileName(d) == "setup.exe", "installer in the fallback folder"); }); Is(leftovers() == 0, "installer fallback gone");

                // Cannot be created: a file is in its place.
                File.WriteAllText(Path.Combine(o, "Datei"), "x"); AppLocation.Temp = Path.Combine(o, @"Datei\Temp"); using (var d = new TempFile(".json")) { Is(d.FullPath.StartsWith(fallback), "cannot be created: fallback"); File.WriteAllText(d.FullPath, "x"); LockedDown(Path.GetDirectoryName(d.FullPath), MainWindow.Admin()); } Is(leftovers() == 0, "fallback gone");
                // Writing forbidden.
                AppLocation.Temp = Path.Combine(o, "Zu"); Directory.CreateDirectory(AppLocation.Temp); var ban = new FileSystemAccessRule(Self, FileSystemRights.CreateFiles | FileSystemRights.CreateDirectories, AccessControlType.Deny); var right = Directory.GetAccessControl(AppLocation.Temp); right.AddAccessRule(ban); Directory.SetAccessControl(AppLocation.Temp, right);
                try { using (var d = new TempFile(".json")) Is(d.FullPath.StartsWith(fallback), "write-protected: fallback"); } finally { right.RemoveAccessRule(ban); Directory.SetAccessControl(AppLocation.Temp, right); }
                // With admin rights only administrators and Windows remain. Nothing is inherited.
                Is(AppLocation.Permissions(true).GetSecurityDescriptorSddlForm(AccessControlSections.Owner | AccessControlSections.Access) == "O:BAD:P(A;OICI;FA;;;SY)(A;OICI;FA;;;BA)", "rights of the fallback folder: " + AppLocation.Permissions(true).GetSecurityDescriptorSddlForm(AccessControlSections.Owner | AccessControlSections.Access));

                // A simulated WinGet: on the first attempt WUT-Data disappears. It then reports the same code as the real one.
                var wrong = Path.Combine(o, "winget.cmd"); File.WriteAllText(wrong, "@echo off\r\nif not \"%1\"==\"export\" exit /b 0\r\nif not exist \"%~dp0schon\" (echo x>\"%~dp0schon\"& rd /s /q \"%~dp0WUT-Data\")\r\nif not exist \"%~dp3\" (echo Pfad fehlt& exit /b -2147024893)\r\necho {\"PackageIdentifier\": \"Probe.App\"}>%3\r\n");
                Winget.Exe = wrong; AppLocation.Temp = Path.Combine(o, @"WUT-Data\Temp"); Is(Winget.Installed().SetEquals(new[] { "Probe.App" }) && File.Exists(Path.Combine(o, "schon")), "WUT-Data disappears during the run: the list loads anyway"); Is(Directory.GetFileSystemEntries(AppLocation.Temp).Length == 0 && leftovers() == 0, "no remains afterwards either");
                AppLocation.Temp = Path.Combine(o, @"Datei\Temp"); Is(Winget.Installed().SetEquals(new[] { "Probe.App" }) && leftovers() == 0, "list through the fallback folder");
            }
            finally { AppLocation.Temp = temp; AppLocation.FallbackBase = baseDir; Winget.Exe = exe; Directory.Delete(o, true); }
        }
        // The real folder has exactly the rights demanded and inherits nothing.
        static void LockedDown(string folder, bool admin)
        {
            var r = Directory.GetAccessControl(folder); var isMatch = r.GetAccessRules(true, true, typeof(SecurityIdentifier)).Cast<FileSystemAccessRule>().ToList(); var expected = AppLocation.Permissions(admin).GetAccessRules(true, true, typeof(SecurityIdentifier)).Cast<FileSystemAccessRule>().Select(x => x.IdentityReference.Value);
            Is(r.AreAccessRulesProtected && isMatch.All(x => !x.IsInherited) && new HashSet<string>(expected).SetEquals(isMatch.Select(x => x.IdentityReference.Value)), "fallback folder inherits no rights");
        }

        // Without a stored backup WUT changes nothing, even if WUT-Data disappears during the run.
        static void BackupFirst()
        {
            var o = NewFolder(); var exe = Path.Combine(o, "WinUtilityTools.exe"); File.WriteAllText(exe, "x"); File.WriteAllText(Path.Combine(o, AppLocation.Marker), ""); var data = Path.Combine(o, AppLocation.DataName);
            try
            {
                Elsewhere(exe, () =>
                {
                    AppLocation.Determine(); Is(AppLocation.Locked() == null, "portable ready"); var t = new Tweak { id = "zipweg", name = Pair("Probe"), reg = new[] { B + @"\Zip|Zahl|1|0" } }; Func<int> number = () => (int)RegistryAccess.Read(B + @"\Zip", "Zahl"); RegistryAccess.Write(B + @"\Zip", "Zahl", 7, RegistryValueKind.DWord);
                    Directory.Delete(data, true); TweakCore.Enable(t); Is(number() == 1 && BackupStore.Fetch("zipweg").Registry[0].Wert == "7", "WUT-Data gone: folder and backup are created anew, only then the change"); BackupStore.Note("Probe", "an", "t:zipweg"); Is(BackupStore.History().Count == 1, "history too"); TweakCore.Disable(t); Is(number() == 7, "rückgängig");
                    Directory.Delete(data, true); File.WriteAllText(data, "im Weg"); Is(ErrorText(() => TweakCore.Enable(t)).Contains(T("can't save", "kann nicht")) && number() == 7, "no backup possible: tweak changes nothing"); Is(ErrorText(() => ValueStore.Write(MainWindow.Settings, "Stil", "win")) != "", "settings report the error");
                    var start = Path.Combine(o, "Autostart"); Directory.CreateDirectory(start); var bat = Path.Combine(start, "x.bat"); File.WriteAllText(bat, "rem"); var failed = false; try { Startup.Delete(Startup.Read(SampleLocations(B + @"\ZipStart", start)).Single(), "start-0123456789abcdef0123456789abcdef"); } catch (IOException) { failed = true; } catch (UserError) { failed = true; } Is(failed && File.Exists(bat), "no backup possible: startup file stays");
                });
            }
            finally { Directory.Delete(o, true); }
        }

        // The "Programs" page only claims what is true: installing works if WinGet works otherwise.
        static void CheckMessage()
        {
            var de = Localization.German; ValueStore.Write(MainWindow.Settings, "Sprache", de ? "de" : "en"); var exe = Winget.Exe; var f = new MainWindow { saveGroups = false }; var anyway = T("You can still install programs.", "Du kannst trotzdem Programme installieren."); var silent = T("WinGet is not responding: ", "WinGet antwortet nicht: ");
            try
            {
                Winget.Exe = Runner.System32("cmd.exe"); // only "existing", is not started
                Action<string, bool, bool> check = (what, works, reports) => { f.Open("Programme"); Is(Reads(f, anyway) == works && Reads(f, silent) == (reports && !works), "message: " + what); var c = Choice(f, "Brave"); Is(c != null && c.IsEnabled == works, "Brave can be chosen: " + what); };
                f.installed = null; f.presentApps = new HashSet<string>(); f.updates = null; check("check still running", false, false);
                f.loadError["Programme"] = new InvalidOperationException("Probe 0x80070003"); check("updates still open", false, true);
                f.updates = new List<AppUpdate>(); check("only the check fails", true, true); Is(Reads(f, "Probe 0x80070003"), "reason is shown with it"); f.QueueUp(new[] { "p:Brave.Brave" }, "Probe"); Is(f.Export().SequenceEqual(new[] { "p:Brave.Brave" }), "a profile can be loaded too"); f.Unqueue("p:Brave.Brave");
                Winget.Exe = @"C:\gibt es nicht\winget.exe"; check("WinGet is missing", false, true);
            }
            finally { Winget.Exe = exe; f.Close(); Localization.German = de; }
        }
    }
}
