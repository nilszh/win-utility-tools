// Tests for "Repair WinGet". WinGet, PowerShell and GitHub are simulated. None of it changes the real App Installer, and no window is shown.
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Threading;
using System.Windows.Automation;
using System.Windows.Controls;

namespace WinUtilityTools
{
    public static partial class Tests
    {
        // A PC with a broken WinGet. "Helps" is the stage that heals it.
        class BrokenPc : IDisposable
        {
            public readonly string O = NewFolder(), FallbackFolder; public int Helps; public bool Missing; public readonly List<string> Scripts = new List<string>(); public string Error1, Error3; public int CodeSource;
            public byte[] Package = File.ReadAllBytes(Signed), Zip; public string Processor = "amd64", HashPackage, HashZip, Release; public Action<DownloadServer.Request, Stream> Instead; public readonly DownloadServer Server = new DownloadServer(); public bool AllPresent; public int Points;
            readonly string exe = Winget.Exe, baseDir = AppLocation.FallbackBase; readonly Func<string, Action<string>, string> script = WingetRepair.Script; readonly Action<int> pause = WingetRepair.Pause; readonly Func<string> processor = WingetRepair.Processor; readonly Func<bool> account = Winget.otherAccount; readonly Func<Uri, Uri> around = DirectDownload.Redirect; readonly Func<string, long> free = WindowsIso.Free;
            string Intact { get { return Path.Combine(O, "heil"); } }
            public string[] Calls { get { var d = Path.Combine(O, "aufrufe.txt"); return File.Exists(d) ? File.ReadAllLines(d).Select(x => x.Trim()).ToArray() : new string[0]; } }
            public BrokenPc()
            {
                FallbackFolder = Path.Combine(O, "Ersatz"); Directory.CreateDirectory(FallbackFolder); AppLocation.FallbackBase = FallbackFolder; Winget.Exe = Path.Combine(O, "winget.cmd"); Winget.otherAccount = () => false; Signature.Revocation = false; WingetRepair.Pause = ms => { }; WingetRepair.Processor = () => Processor;
                Zip = ZipFrom("x64/Microsoft.VCLibs.140.00_14.0.33519.0_x64.appx", @"x64\Microsoft.WindowsAppRuntime.1.8_8000.616.304.0_x64.appx", "arm64/Microsoft.VCLibs.140.00_14.0.33519.0_arm64.appx", "x86/Microsoft.VCLibs.140.00_14.0.33519.0_x86.appx");
                DirectDownload.Redirect = u => new Uri(Server.Address + u.Host + u.PathAndQuery); FakeWeb.Reply = p => FakeWeb.Json(200, Release ?? Answer(this));
                WingetRepair.Script = (s, z) =>
                {
                    if (s.StartsWith("Get-AppxPackage")) return "Paketstand 77\r\n"; Scripts.Add(s); var three = s.Contains("-DependencyPath"); if ((three ? Error3 : Error1) != null) throw new InvalidOperationException(three ? Error3 : Error1);
                    if (three) { AllPresent = System.Text.RegularExpressions.Regex.Matches(s, "'([A-Z]:[^']+)'").Cast<System.Text.RegularExpressions.Match>().All(m => File.Exists(m.Groups[1].Value)); if (Missing) Prepare(); }
                    if (Helps == (three ? 3 : 1)) File.WriteAllText(Intact, "x"); return "Skriptausgabe " + (three ? 3 : 1);
                };
                Server.Reply = (f, n) =>
                {
                    if (Instead != null) { Instead(f, n); return; }
                    if (f.FullPath.StartsWith("/github.com/")) DownloadServer.FullArea(n, "302 Found", new byte[0], "Location: https://release-assets.githubusercontent.com/x/" + Path.GetFileName(f.FullPath) + "?sig=1"); else DownloadServer.FilePath(f, n, f.FullPath.Contains(".zip") ? Zip : Package);
                };
            }
            // Like the real WinGet: "export" writes a file or reports the code from the colleague's PC.
            public BrokenPc Prepare()
            {
                File.WriteAllText(Winget.Exe, "@echo off\r\necho %*>>\"%~dp0aufrufe.txt\"\r\nif \"%1\"==\"source\" goto quelle\r\nif not exist \"%~dp0heil\" (echo Pfad fehlt& exit /b -2147024893)\r\necho {\"PackageIdentifier\": \"Probe.App\"}>%3\r\nexit /b 0\r\n:quelle\r\necho Quellenausgabe %2\r\n" + (Helps == 2 ? "if \"%2\"==\"update\" echo x>\"%~dp0heil\"\r\n" : "") + "exit /b " + CodeSource + "\r\n"); return this;
            }
            static string Answer(BrokenPc p)
            {
                Func<string, byte[], string, string> file = (n, b, hash) => "{\"name\":\"" + n + "\",\"size\":" + b.Length + ",\"digest\":\"sha256:" + (hash ?? Hash(b)) + "\",\"browser_download_url\":\"https://github.com/microsoft/winget-cli/releases/download/v1.30.320/" + n + "\"}";
                return "{\"tag_name\":\"v1.30.320\",\"draft\":false,\"prerelease\":false,\"assets\":[" + file("DesktopAppInstaller_Dependencies.json", new byte[3], null) + "," + file("DesktopAppInstaller_Dependencies.zip", p.Zip, p.HashZip) + "," + file("Microsoft.DesktopAppInstaller_8wekyb3d8bbwe.msixbundle", p.Package, p.HashPackage) + "]}";
            }
            public int Leftovers { get { return Directory.GetFileSystemEntries(FallbackFolder).Length; } }
            public void Dispose()
            {
                Winget.Exe = exe; AppLocation.FallbackBase = baseDir; WingetRepair.Script = script; WingetRepair.Pause = pause; WingetRepair.Processor = processor; Winget.otherAccount = account; DirectDownload.Redirect = around; WindowsIso.Free = free; Signature.Revocation = true; FakeWeb.Reply = FakeWeb.DefaultValue; Server.Dispose(); Directory.Delete(O, true);
            }
        }
        static byte[] ZipFrom(params string[] names) { return ZipWith(File.ReadAllBytes(Signed), names); }
        static byte[] ZipWith(byte[] content, params string[] names)
        {
            using (var m = new MemoryStream()) { using (var z = new ZipArchive(m, ZipArchiveMode.Create, true)) foreach (var n in names) using (var s = z.CreateEntry(n).Open()) s.Write(content, 0, content.Length); return m.ToArray(); }
        }

        // Clicks through the whole repair and returns all dialogs shown, separated by "#". "cancellation": 1 = at the first question, 2 = before the download, 3 = while downloading.
        static string Repair(BrokenPc pc, int cancellation = 0, ManualResetEventSlim loading = null, bool point = false, Action<MainWindow> add = null)
        {
            SynchronizationContext.SetSynchronizationContext(new System.Windows.Threading.DispatcherSynchronizationContext()); var de = Localization.German; ValueStore.Write(MainWindow.Settings, "Sprache", de ? "de" : "en"); var f = new MainWindow { saveGroups = false }; var loaded = 0; var l = new List<string>();
            f.reload = () => loaded++; f.createPoint = n => { pc.Points++; }; string go = T("Repair", "Reparieren"), doLoad = T("Download and install", "Laden und installieren"), closed = T("Close", "Schließen"), halted = T("Cancel", "Abbrechen");
            try
            {
                f.loadError["Programme"] = new InvalidOperationException("Probe 0x80070003"); if (add != null) add(f); var t = f.RepairWinget(); Action read = () => l.Add(string.Join("\n", All<TextBlock>(f.Content as System.Windows.DependencyObject).Select(x => x.Text)));
                for (var end = DateTime.Now.AddSeconds(40); !t.IsCompleted && DateTime.Now < end; Pump(15))
                {
                    if (SearchButton(f, go) != null) { read(); if (!point) Choice(f, PointCheck).IsChecked = false; Press(f, cancellation == 1 ? halted : go); }
                    else if (SearchButton(f, doLoad) != null) { read(); Press(f, cancellation == 2 ? halted : doLoad); }
                    else if (cancellation == 3 && loading.IsSet && SearchButton(f, halted) != null) { if (SearchButton(f, halted).IsEnabled) Press(f, halted); }
                    else if (SearchButton(f, closed) != null) { read(); Press(f, closed); }
                }
                Is(t.IsCompleted && !t.IsFaulted, "repair runs to the end: " + t.Exception); return string.Join("\n#\n", l) + "\n#geladen " + loaded;
            }
            finally { f.Close(); Localization.German = de; }
        }

        static void WingetRepairTest()
        {
            const string fresh = "source reset --name winget --force --disable-interactivity", up = "source update --name winget --disable-interactivity"; Func<int, string> help = n => T("This helped: Step ", "Geholfen hat: Schritt ") + n; Func<string, int> dialogs = s => s.Split('#').Length - 1;
            string nobody = T("None of the steps helped", "Keiner der Schritte hat geholfen"), ask = T("Download App Installer?", "App-Installer herunterladen?"), go = T("This will be run", "Das wird ausgeführt"), code = "0x80070003";
            Func<BrokenPc, string> sources = pc => string.Join("|", pc.Calls.Where(x => x.StartsWith("source")));

            using (var pc = new BrokenPc().Prepare())
            {
                File.WriteAllText(Path.Combine(pc.O, "heil"), "x"); var s = Repair(pc);
                Is(s.Contains(T("Nothing was changed", "Es wurde nichts geändert")) && dialogs(s) == 2 - 1 && pc.Scripts.Count == 0 && pc.Calls.Length == 1 && pc.Calls[0].StartsWith("export -o ") && pc.Calls[0].Contains("--source winget") && pc.Points == 0 && s.EndsWith("geladen 1"), "already fine: only checked, list loaded again: " + s.Length + " " + string.Join("|", pc.Calls));
            }
            using (var pc = new BrokenPc { Helps = 1 }.Prepare())
            {
                var s = Repair(pc, 0, null, true); Is(s.Contains(go) && s.Contains(fresh) && s.Contains("RegisterByFamilyName") && s.Contains(help(1)) && !s.Contains(ask) && s.EndsWith("geladen 1"), "stage 1 helps: " + s);
                Is(pc.Scripts.Count == 1 && pc.Scripts[0] == "Add-AppxPackage -RegisterByFamilyName -MainPackage Microsoft.DesktopAppInstaller_8wekyb3d8bbwe" && sources(pc) == "" && pc.Points == 1, "it ends after stage 1, a point before it"); Is(BackupStore.History().Count == 1 && BackupStore.History()[0].Art == T("Tool run", "Werkzeug ausgeführt"), "is in the history");
            }
            using (var pc = new BrokenPc { Helps = 2, Error1 = "HRESULT: 0x80073D02 Probe" }.Prepare())
            {
                var s = Repair(pc); Is(s.Contains(help(2)) && s.Contains("0x80073D02") && s.Contains(T("in use right now", "wird gerade benutzt")) && !s.Contains(ask), "stage 2 helps even if stage 1 fails: " + s); Is(sources(pc) == fresh + "|" + up && pc.Scripts.Count == 1 && pc.Server.Asked.Count == 0 && pc.Points == 0, "only the source winget, no download: " + sources(pc));
            }
            using (var pc = new BrokenPc { Helps = 3 }.Prepare())
            {
                var s = Repair(pc); var size = MainWindow.Size(pc.Package.Length + pc.Zip.Length); Is(s.Contains(help(3)) && s.Contains(ask) && s.Contains("1.30.320") && s.Contains("Download: " + size), "stage 3 helps: " + s); Is(pc.AllPresent && pc.Leftovers == 0, "files there while installing, gone afterwards");
                var k = pc.Scripts.Last(); Is(pc.Scripts.Count == 2 && k.Contains("8wekyb3d8bbwe.msixbundle' -DependencyPath '") && k.Contains("_x64.appx','") && !k.Contains("arm64") && !k.Contains("_x86") && !k.Contains("Shutdown"), "only packages for this PC, nothing is ended: " + k);
                Is(string.Join("|", pc.Server.Asked.Select(x => x.FullPath.Split('/')[1])) == "github.com|release-assets.githubusercontent.com|github.com|release-assets.githubusercontent.com", "only GitHub asked");
            }
            // The log contains the output of every step.
            using (var pc = new BrokenPc { Error3 = "HRESULT: 0x80073D06 Probe 88", CodeSource = 5 }.Prepare())
            {
                var data = AppLocation.Data; string s, log; try { AppLocation.Data = Path.Combine(pc.O, "Daten"); Log.Off = false; s = Repair(pc); log = string.Concat(Directory.GetFiles(Log.Folder).Select(File.ReadAllText)); } finally { Log.Off = true; AppLocation.Data = data; }
                Is(s.Contains(nobody) && s.Contains("(") && s.Contains(code) && s.Contains("0x80073D06") && s.Contains("0x00000005") && s.Contains(T("newer version", "neuere Version")) && !s.Contains(help(3)) && pc.Leftovers == 0, "no stage helps, with all codes: " + s);
                foreach (var x in new[] { "Paketstand 77", "Skriptausgabe 1", fresh, up, "Quellenausgabe reset", "Quellenausgabe update", "Probe 88", "Pfad fehlt", "1.30.320", code, "RegisterByFamilyName", "DependencyPath" }) Is(log.Contains(x), "in the log: " + x);
            }
            using (var pc = new BrokenPc { Helps = 3, Missing = true, Error1 = "HRESULT: 0x80073CF1" })
            {
                var s = Repair(pc); Is(s.Contains(help(3)) && s.Contains(T("because WinGet is missing", "weil WinGet fehlt")) && sources(pc) == "" && pc.Leftovers == 0, "WinGet is missing completely: stage 3 sets it up: " + s);
            }
            using (var pc = new BrokenPc { Missing = true, Error3 = "HRESULT: 0x80073CF3" }) { var s = Repair(pc); Is(s.Contains(nobody) && s.Contains(T("WinGet is missing.", "WinGet fehlt.")) && s.Contains("0x80073CF3"), "WinGet is missing and stays away: " + s); }

            // Cancel: at the first question, before the download, while downloading.
            using (var pc = new BrokenPc { Helps = 1 }.Prepare()) { var s = Repair(pc, 1); Is(dialogs(s) == 1 && pc.Scripts.Count == 0 && sources(pc) == "" && s.EndsWith("geladen 0"), "cancelling at the start changes nothing"); }
            var cancelled = T("You canceled step 3", "Du hast Schritt 3 abgebrochen");
            using (var pc = new BrokenPc { Helps = 3 }.Prepare()) { var s = Repair(pc, 2); Is(s.Contains(ask) && s.Contains(cancelled) && s.Contains(code) && pc.Scripts.Count == 1 && pc.Server.Asked.Count == 0 && pc.Leftovers == 0, "cancelling before the download: " + s); }
            using (var pc = new BrokenPc { Helps = 3 }.Prepare()) using (var loading = new ManualResetEventSlim()) using (var end = new ManualResetEventSlim())
            {
                pc.Instead = (f, n) => { DownloadServer.Header(n, "200 OK", "Content-Type: application/octet-stream", "Content-Length: 1000000"); n.Write(new byte[50000], 0, 50000); n.Flush(); loading.Set(); end.Wait(20000); };
                var timer = System.Diagnostics.Stopwatch.StartNew(); var s = Repair(pc, 3, loading); end.Set(); Is(s.Contains(cancelled) && pc.Scripts.Count == 1 && pc.Leftovers == 0 && timer.ElapsedMilliseconds < 15000, "cancelling while downloading: " + s);
            }

            // Unusable downloads are never installed.
            Action<string, string, Action<BrokenPc>> no = (what, text, change) => { using (var pc = new BrokenPc { Helps = 3 }) { change(pc); pc.Prepare(); var s = Repair(pc); Is(s.Contains(text) && s.Contains(nobody) && pc.Scripts.Count == 1 && pc.Leftovers == 0, what + ": " + s); } };
            var without = File.ReadAllBytes(System.Reflection.Assembly.GetExecutingAssembly().Location); var signatur = T("signature is missing or not valid", "Signatur fehlt oder ist nicht gültig"); var hash = T("checksum does not match", "Prüfsumme stimmt nicht"); const string x64 = "x64/Probe_1.0_x64.appx";
            no("package without a signature", signatur, pc => pc.Package = without); no("additional package without a signature", signatur, pc => pc.Zip = ZipWith(without, x64)); no("additional package modified", signatur, pc => { var b = File.ReadAllBytes(Signed); b[b.Length / 3] ^= 1; pc.Zip = ZipWith(b, x64); });
            no("wrong checksum", hash, pc => pc.HashPackage = new string('0', 64)); no("wrong checksum of the ZIP", hash, pc => pc.HashZip = new string('0', 64));
            no("redirect to the outside", "fremd.example", pc => pc.Instead = (f, n) => DownloadServer.FullArea(n, "302 Found", new byte[0], "Location: https://fremd.example/x")); no("redirect without https", "http://github.com", pc => pc.Instead = (f, n) => DownloadServer.FullArea(n, "302 Found", new byte[0], "Location: http://github.com/x")); no("file gone", "HTTP 404", pc => pc.Instead = (f, n) => DownloadServer.FullArea(n, "404 Not Found", new byte[0]));
            no("broken ZIP", T("ZIP file is damaged", "ZIP-Datei ist beschädigt"), pc => pc.Zip = Encoding.ASCII.GetBytes("not a ZIP")); no("wrong processor", "(x86)", pc => { pc.Processor = "x86"; pc.Zip = ZipFrom(x64); }); no("too little space", T("not enough free space", "Speicherplatz reicht nicht"), pc => WindowsIso.Free = o => 5);
            Action<string, string, string> reply = (what, text, release) => { using (var pc = new BrokenPc { Helps = 3, Release = release }.Prepare()) { var s = Repair(pc); Is(s.Contains(text) && s.Contains(nobody) && !s.Contains(ask) && pc.Scripts.Count == 1 && pc.Server.Asked.Count == 0, what + ": " + s); } };
            reply("release without files", T("no matching installer", "keinen passenden Installer"), "{\"tag_name\":\"v1.0\",\"assets\":[]}"); using (var pc = new BrokenPc()) { var r = FakeWeb.Reply(""); reply("Vorabversion", T("different than expected", "anders aus als erwartet"), r.Substring(r.IndexOf("\r\n\r\n") + 4).Replace("\"prerelease\":false", "\"prerelease\":true")); }

            // Other account: it is explained and not even checked.
            using (var pc = new BrokenPc { Helps = 1 }.Prepare()) { Winget.otherAccount = () => true; var s = Repair(pc); Is(s.Contains(T("different account", "anderen Konto")) && dialogs(s) == 1 && pc.Calls.Length == 0 && pc.Scripts.Count == 0 && s.EndsWith("geladen 0"), "other account: " + s); }

            Unpack(); RepairButton();
            foreach (var x in new[] { "0x80073d02", "0x80073CFB", "0x80073CF1" }) Is(WingetRepair.Interpret("Fehler HRESULT: " + x + ", y").EndsWith(x + ")") && !WingetRepair.Interpret("HRESULT: " + x).Contains("HRESULT"), "clear: " + x); Is(WingetRepair.Interpret("Probe 0x80070003") == "Probe 0x80070003" && WingetRepair.Interpret("Probe") == "Probe", "unknown ones verbatim");
            // Cannot be started: the code from Windows is shown with it.
            using (var pc = new BrokenPc()) { Winget.Exe = Path.Combine(pc.O, "winget.exe"); File.WriteAllText(Winget.Exe, "not a program"); var x = Winget.Check(); Is(x != null && x.Message.Contains("0x800700"), "cannot be started: " + (x == null ? "" : x.Message)); }
        }

        static void Unpack()
        {
            var o = NewFolder(); var limit = DirectDownload.Limit; Func<string, byte[], string, string> run = (name, zip, kind) => { var target = Path.Combine(o, name, "ziel"); Directory.CreateDirectory(target); try { using (var m = new MemoryStream(zip)) return string.Join("|", WingetRepair.Unpack(m, target, kind, CancellationToken.None).Select(Path.GetFileName)); } catch (UserError x) { return x.Message; } };
            try
            {
                var bad = new[] { @"..\..\boese.appx", "../boese.appx", "x64/../../boese.appx", @"x64\..\boese.appx", "C:/boese.appx", "/x64/boese.appx", "x64/unter/boese.appx", "x64/boese.appx:strom.appx", "x64/..appx", "x64/liesmich.txt", "x64/", "arm64/boese.appx", "x640/boese.appx" };
                Is(run("a", ZipWith(new byte[9], bad.Concat(new[] { "x64/gut_1.0_x64.appx", @"X64\auch-gut.MSIX" }).ToArray()), "x64") == "gut_1.0_x64.appx|auch-gut.MSIX", "only packages directly in the matching folder"); Is(Directory.GetFiles(o, "*", SearchOption.AllDirectories).Length == 2, "nothing ends up outside");
                Is(run("b", ZipWith(new byte[9], bad.Where(x => !x.StartsWith("arm64")).ToArray()), "arm64").Contains("(arm64)"), "nothing suitable is reported"); var broken = T("damaged or too large", "beschädigt oder zu groß");
                DirectDownload.Limit = 1000; Is(run("c", ZipWith(new byte[600], "x64/a.appx", "x64/b.appx"), "x64").Contains(broken), "limit applies to everything together"); DirectDownload.Limit = limit;
                var z2 = ZipWith(new byte[9], "x64/a.appx"); Is(run("d", z2.Take(z2.Length - 30).ToArray(), "x64").Contains(broken), "cut-off ZIP");
                Is(WingetRepair.Kind("amd64") == "x64" && WingetRepair.Kind("arm64") == "arm64" && WingetRepair.Kind("x86") == "x86", "folder names per processor");
            }
            finally { DirectDownload.Limit = limit; Directory.Delete(o, true); }
        }

        // The button is only next to the error message and starts the same repair as "Tools".
        static void RepairButton()
        {
            SynchronizationContext.SetSynchronizationContext(new System.Windows.Threading.DispatcherSynchronizationContext()); var de = Localization.German; ValueStore.Write(MainWindow.Settings, "Sprache", de ? "de" : "en"); var name = T("Repair WinGet", "WinGet reparieren"); var closed = T("Close", "Schließen");
            using (var pc = new BrokenPc().Prepare())
            {
                File.WriteAllText(Path.Combine(pc.O, "heil"), "x"); var f = new MainWindow { saveGroups = false }; var loaded = 0; f.reload = () => loaded++;
                try
                {
                    Action<string, int> click = (button, expected) => { var before = pc.Calls.Length; Press(f, button); for (int i = 0; i < 300 && SearchButton(f, closed) == null; i++) Pump(15); Is(Reads(f, T("WinGet works.", "WinGet arbeitet.")) && pc.Calls.Length == before + 1 && loaded == expected, "repair started: " + button); Press(f, closed); Pump(30); };
                    f.installed = new HashSet<string>(); f.presentApps = new HashSet<string>(); f.Open("Programme"); Is(SearchButton(f, name) == null, "no button without an error"); f.Open("Werkzeuge"); click(name + ": " + T("Repair", "Reparieren"), 0);
                    f.installed = null; f.loadError["Programme"] = new InvalidOperationException("Probe 0x80070003"); f.Open("Programme"); Is(SearchButton(f, T("Try again", "Neu versuchen")) != null, "Try again stays"); click(name, 1);
                    f.updates = new List<AppUpdate>(); f.Open("Programme"); Is(SearchButton(f, name) != null, "even if only the check fails");
                }
                finally { f.Close(); Localization.German = de; }
            }
        }
    }
}
