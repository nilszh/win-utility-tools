// The install package. The generated .bat really runs here, but only simulated: WinGet is a dummy, the registry is under HKCU\Software\WUT-Test,
// services, apps and the power setting are replaced. Admin rights are never requested.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using Microsoft.Win32;

namespace WinUtilityTools
{
    public static partial class Tests
    {
        class PackageRun { public int Code; public string Text; }

        // A working folder with a simulated WinGet. "present" = installed, "code" = return value on installing.
        class PackageSample : IDisposable
        {
            public readonly string Location = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "wut-pakettest-" + Guid.NewGuid().ToString("N")); public string Extra = "";
            public string Storage { get { return Location + "\\WUT Package"; } } public string Winget { get { return Location + "\\winget.cmd"; } }
            public const string Tree = @"Software\WUT-Test\Paket";
            public PackageSample(bool winget = true) { Directory.CreateDirectory(Location + "\\Desktop"); if (winget) File.WriteAllText(Winget, Dummy, Encoding.ASCII); }
            const string Dummy = "@echo off\r\necho %*>>\"%~dp0rufe.txt\"\r\nif \"%1\"==\"source\" exit /b 0\r\nif not \"%1\"==\"list\" goto rein\r\nif exist \"%~dp0%3.da\" exit /b 0\r\nexit /b -1978335212\r\n:rein\r\necho Installiert %4\r\nset C=0\r\nif exist \"%~dp0%4.code\" set /p C=<\"%~dp0%4.code\"\r\nif \"%C%\"==\"0\" echo x>\"%~dp0%4.da\"\r\nexit /b %C%\r\n";
            public string[] Calls { get { return File.Exists(Location + "\\rufe.txt") ? File.ReadAllLines(Location + "\\rufe.txt") : new string[0]; } }
            public string[] Installed { get { return Calls.Where(r => r.StartsWith("install ")).Select(r => r.Split(' ')[3]).ToArray(); } }
            public void ForgetCalls() { File.Delete(Location + "\\rufe.txt"); }
            string Row(string name) { return File.Exists(Location + "\\" + name) ? File.ReadAllText(Location + "\\" + name) : ""; }
            public string Services { get { return Row("dienste.txt"); } } public string Gone { get { return Row("weg.txt"); } } public string Power { get { return Row("energie.txt"); } }
            // Everything that could touch the PC is replaced here. If a replacement does not take effect, the run stops at once.
            string Preamble { get { return @"
$Sample = '" + Location.Replace("'", "''") + @"'; $Folder = ""$Sample\WUT Package""; $WingetExe = ""$Sample\winget.cmd""; $SetUpWinget = ''; $Pause = 0; $WaitNetwork = 0; $WaitWinget = 0; $WaitDesktop = 0
function Test-Admin { $true }
function Test-Windows11 { $true }
function Test-Network { $true }
function Keep-Awake { }
function Request-Admin { throw 'Tests fordern keine Rechte an.' }
function Get-DesktopFolder { ""$Sample\Desktop"" }
function Open-Branch([string]$Path) { [Microsoft.Win32.Registry]::CurrentUser.CreateSubKey('" + Tree + @"\' + $Path.Split('\')[0]) }
function Call-ServiceControl([string]$A) { Add-Content ""$Sample\dienste.txt"" $A; $n = $A.Split('""')[1]; $k = [Microsoft.Win32.Registry]::CurrentUser.CreateSubKey(""" + Tree + @"\HKLM\SYSTEM\CurrentControlSet\Services\$n""); $k.SetValue('Start', 4, 'DWord'); $k.Close(); 0 }
function Halt-Service([string]$D) { Add-Content ""$Sample\dienste.txt"" ""halt $D"" }
function powercfg.exe { Add-Content ""$Sample\energie.txt"" ""$args""; $k = [Microsoft.Win32.Registry]::CurrentUser.CreateSubKey('" + Tree + @"\HKLM\SYSTEM\CurrentControlSet\Control\Power'); $k.SetValue('HibernateEnabled', 0, 'DWord'); $k.Close(); $global:LASTEXITCODE = 0 }
function Get-AppxPackage([switch]$AllUsers, $Name) { if (Test-Path ""$Sample\$Name.app"") { [pscustomobject]@{ Name = $Name } } }
function Remove-AppxPackage([switch]$AllUsers) { process { Add-Content ""$Sample\weg.txt"" $_.Name; Remove-Item ""$Sample\$($_.Name).app"" } }
function Get-AppxProvisionedPackage([switch]$Online) { }
function Remove-AppxProvisionedPackage([switch]$Online, [switch]$AllUsers) { process { } }
function Add-AppxPackage { throw 'Tests richten nichts ein.' }
foreach ($f in 'powercfg.exe', 'Get-AppxPackage', 'Remove-AppxPackage', 'Get-AppxProvisionedPackage', 'Remove-AppxProvisionedPackage', 'Add-AppxPackage', 'Stop-Computer', 'Restart-Computer', 'shutdown.exe') { if ($f -match 'Computer|shutdown') { Set-Item ""function:$f"" { throw 'Neustart' } }; if ((Get-Command $f).CommandType -ne 'Function') { exit 99 } }
" + Extra + "\r\n"; } }
            public string Script(bool iso, params string[] k) { Package.Preamble = Preamble; try { return Package.Script(k, new Version(0, 7, 0), iso); } finally { Package.Preamble = ""; } }
            public PackageRun RunWith(string script, string arguments = "/S", string input = null, string folder = "Paket", string name = "Paket.bat")
            {
                var o = Directory.CreateDirectory(System.IO.Path.Combine(Location, folder)).FullName; var d = System.IO.Path.Combine(o, name); File.WriteAllText(d, script, new UTF8Encoding(false));
                return Start("/d /s /c \"\"" + d + "\" " + arguments + "\"", input);
            }
            public static PackageRun Start(string arguments, string input)
            {
                // In a UTF-8 console .NET otherwise puts an invisible character before the input that nobody types.
                if (Console.InputEncoding.GetPreamble().Length > 0) Console.InputEncoding = new UTF8Encoding(false);
                var i = new ProcessStartInfo(Runner.System32("cmd.exe"), arguments) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true, StandardOutputEncoding = Encoding.UTF8, StandardErrorEncoding = Encoding.UTF8, WorkingDirectory = System.IO.Path.GetTempPath() };
                using (var p = Process.Start(i))
                {
                    var a = p.StandardOutput.ReadToEndAsync(); var b = p.StandardError.ReadToEndAsync(); if (input != null) p.StandardInput.WriteLine(input); p.StandardInput.Close();
                    if (!p.WaitForExit(180000)) { p.Kill(); return new PackageRun { Code = -1, Text = "time is up" }; } Task.WaitAll(a, b); return new PackageRun { Code = p.ExitCode, Text = a.Result + b.Result };
                }
            }
            public void Clear() { Registry.CurrentUser.DeleteSubKeyTree(Tree, false); }
            public void Dispose() { Clear(); for (int i = 0; ; i++) try { Directory.Delete(Location, true); return; } catch (IOException) { if (i > 20) throw; System.Threading.Thread.Sleep(200); } catch (UnauthorizedAccessException) { if (i > 20) throw; System.Threading.Thread.Sleep(200); } }
        }
        static object SampleValue(string path, string name) { using (var k = Registry.CurrentUser.OpenSubKey(PackageSample.Tree + "\\" + path)) return k == null ? null : k.GetValue(name); }
        static void SampleValue(string path, string name, object value) { using (var k = Registry.CurrentUser.CreateSubKey(PackageSample.Tree + "\\" + path)) k.SetValue(name, value); }

        static readonly string[] PackageModes = { "u:update-sicherheit", "u:update-aus" };
        static void Packages() { PackageContent(); PackageFlow(); WithoutAdminRights(); PackageErrors(); PackagePermissions(); PackageCharacters(); PackageIso(); }

        // ---------- What goes in ----------
        static void PackageContent()
        {
            var pr = Json.Load<Dictionary<string, string[][]>>("programs.json").Values.SelectMany(x => x).ToList(); var tw = Json.Load<Dictionary<string, Tweak[]>>("tweaks.json").Where(g => g.Key != "Windows Update").SelectMany(g => g.Value).ToList(); var ap = Json.Load<string[][]>("windows-apps.json");
            Func<string, bool, QueueItem> item = (k, off) => new QueueItem { K = k, Export = off }; var works = pr.Where(p => !GitHub.Is(p[0]) && !DirectDownload.Is(p[0])).Select(p => "p:" + p[0]).ToList();
            Is(pr.All(p => (Package.Reason(item("p:" + p[0], true)) == null) == works.Contains("p:" + p[0])) && works.Count < pr.Count, "programs straight from the vendor stay out"); Is(ap.All(a => Package.Reason(item("a:" + a[0], true)) == null) && tw.All(t => Package.Reason(item("t:" + t.id, true)) == null) && PackageModes.All(m => Package.Reason(item(m, false)) == null), "apps, tweaks and update modes go in");
            foreach (var k in new[] { "t:standort", "u:standard", "s:x", "r:x", "d:x", "v:Brave.Brave", "c:x", "w:winget" }) Is(!string.IsNullOrWhiteSpace(Package.Reason(item(k, false))), "left out with a reason: " + k);

            var all = works.Concat(ap.Select(a => "a:" + a[0])).Concat(tw.Select(t => "t:" + t.id)).Concat(PackageModes).ToArray(); var s = Package.Script(all, new Version(1, 2, 3), false);
            foreach (var p in pr.Where(p => works.Contains("p:" + p[0]))) Is(s.Contains("'" + Winget.Installation(p[0]) + "'") && s.Contains("'" + Winget.Search(p[0]) + "'"), "program in the package: " + p[0]);
            Is(Winget.Installation("Brave.Brave") == "install --accept-package-agreements --id Brave.Brave --exact --silent --accept-source-agreements --disable-interactivity --source winget" && Winget.Search("9MV0B5HZVK9Z") == "list --id 9MV0B5HZVK9Z --exact --accept-source-agreements --disable-interactivity --source msstore", "commands for WinGet");
            Is(s.StartsWith("@echo off & goto :wut\r\n:: ") && !Regex.IsMatch(s, "(?<!\r)\n|\r(?!\n)") && !s.Contains("\uFEFF") && !Regex.IsMatch(s, "##[A-Z]+##|[«»]"), "structure of the file"); Is(s.Contains("::   1.2.3, " + Clock.Date(DateTime.Now)), "version and date in the header");
            var batch = s.Substring(s.IndexOf("\r\n:wut\r\n"), s.IndexOf("#::: WUT") - s.IndexOf("\r\n:wut\r\n")); Is(batch.All(c => c < 128), "the batch part is pure ASCII"); Is(s.Substring(0, s.IndexOf("\r\n:wut\r\n")).Split('\n').Skip(1).All(z => z.StartsWith("::")), "the header consists of comments only");
            Is(!Regex.IsMatch(s, @"RenameKey|RegSaveKey|RegRestoreKey|RegLoadKey|RegReplaceKey|reg(\.exe)? (load|save|restore|unload)|Rename-Item|Mount-|EncodedCommand|Invoke-Expression|\biex\b|Restart-Computer|shutdown", RegexOptions.IgnoreCase), "nothing forbidden in the script");
            foreach (var x in new[] { Environment.UserName, Environment.MachineName, Environment.GetFolderPath(Environment.SpecialFolder.UserProfile) }) Is(!Regex.IsMatch(s, @"\b" + Regex.Escape(x) + @"\b", RegexOptions.IgnoreCase), "nothing about this PC in the script");
            Is(Runner.PowerShell("$f = $null; $null = [Management.Automation.Language.Parser]::ParseInput([Text.Encoding]::UTF8.GetString([IO.File]::ReadAllBytes('" + WriteOut(s) + "')).Substring(" + s.IndexOf("#::: WUT") + "), [ref]$null, [ref]$f); \"Fehler $($f.Count)\"", null).Contains("Fehler 0"), "PowerShell understands the script"); File.Delete(WriteOut(null));

            // The generator refuses invented, modified and unsuitable identifiers instead of taking them.
            var poor = new[] { "", "p", "p:", "p:x'; calc; '", "p:Brave.Brave\n", "p:Brave.Brave & calc", "P:Brave.Brave", "a:Fremd.App", "a:' ; calc", "t:gibtsnicht", "t:update-aus", "u:standard", "u:standort", "s:x", "r:x", "d:x", "v:Brave.Brave", "c:temp", "w:winget", "w:dns-google", "x:y" }.Concat(pr.Where(p => !works.Contains("p:" + p[0])).Select(p => "p:" + p[0]));
            foreach (var k in poor) { var closed = false; try { Package.Script(new[] { "t:standort", k }, new Version(1, 0, 0), false); } catch (ArgumentException) { closed = true; } Is(closed, "identifier rejected: " + k); } { var closed = false; try { Package.Script(new string[0], new Version(1, 0, 0), false); } catch (ArgumentException) { closed = true; } Is(closed, "empty package rejected"); }
            foreach (var x in new[] { "a\nb", "a\rb", "a\0b", "a\u2028b", "a\u0085b" }) { var closed = false; try { Package.Text(x); } catch (FormatException) { closed = true; } Is(closed, "control characters rejected"); }
            foreach (var x in new[] { "Brave.Brave\n", "a b", "a&b", "-x", "" }) Is(!Winget.Valid(x), "identifier invalid for WinGet: " + x);
        }
        static string WriteOut(string s) { var d = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "wut-paket-syntax.txt"); if (s != null) File.WriteAllText(d, s, new UTF8Encoding(false)); return d; }

        // ---------- A whole run ----------
        static void PackageFlow()
        {
            var tw = Json.Load<Dictionary<string, Tweak[]>>("tweaks.json"); var tweaks = tw.Where(g => g.Key != "Windows Update").SelectMany(g => g.Value).ToList(); var app = Json.Load<string[][]>("windows-apps.json").Take(2).ToArray();
            using (var o = new PackageSample())
            {
                o.Clear(); foreach (var d in new[] { "DiagTrack", "WSearch" }) SampleValue(@"HKLM\SYSTEM\CurrentControlSet\Services\" + d, "Start", 2);
                var safe = tw["Windows Update"].Single(t => t.id == "update-sicherheit").reg.Select(RegEntry.Read).ToList(); foreach (var e in safe) SampleValue(e.FullPath, e.Name, int.Parse(e.Value)); SampleValue(safe[0].FullPath, "Fremd", 7);
                var first = tweaks.SelectMany(t => t.reg ?? new string[0]).Select(RegEntry.Read).First(e => !e.Text && e.FullPath.StartsWith("HKCU") && e.Name != ""); SampleValue(first.FullPath, first.Name, 77);
                File.WriteAllText(o.Location + "\\Brave.Brave.da", ""); File.WriteAllText(o.Location + "\\Google.Chrome.code", "-1978335189"); File.WriteAllText(o.Location + "\\Mozilla.Firefox.code", "-1978334967"); File.WriteAllText(o.Location + "\\Valve.Steam.code", "1603"); File.WriteAllText(o.Location + "\\" + app[0][0] + ".app", "");
                var k = new[] { "p:Brave.Brave", "p:Google.Chrome", "p:Valve.Steam", "p:Mozilla.Firefox", "p:OpenWhisperSystems.Signal" }.Concat(app.Select(a => "a:" + a[0])).Concat(tweaks.Select(t => "t:" + t.id)).Concat(new[] { "u:update-aus" }).ToArray(); var script = o.Script(false, k);
                // A folder with everything that has a meaning in batch and PowerShell.
                const string folder = "Ä ö (1) & 100% ^ !PATH! [a] 'x' ’y’ $z `n; {0}"; var r = o.RunWith(script, "/S", null, folder, "Mein Päckchen (2) & Co.bat");
                Is(r.Code == 1, "an error results in the return value 1: " + r.Code + "\n" + (r.Code == 1 ? "" : r.Text)); Is(o.Installed.SequenceEqual(new[] { "Google.Chrome", "Valve.Steam", "Mozilla.Firefox", "OpenWhisperSystems.Signal" }), "in order, existing ones skipped, continues after the error: " + string.Join("|", o.Installed) + (o.Installed.Length == 4 ? "" : r.Text)); if (o.Installed.Length == 0) return;
                Is(o.Calls.Where(z => z.StartsWith("install")).First() == Winget.Installation("Google.Chrome") && o.Calls.Contains(Winget.Search("Brave.Brave")), "commands reach WinGet unchanged");
                foreach (var t in tweaks) foreach (var e in (t.reg ?? new string[0]).Select(RegEntry.Read)) { var w = SampleValue(e.FullPath, e.Name); Is(w != null && w.Equals(e.AsValue(e.Value)), "tweak set as in WUT: " + t.id + " " + e.FullPath + "|" + e.Name + ": " + w); }
                Is(safe.All(e => SampleValue(e.FullPath, e.Name) == null) && (int)SampleValue(safe[0].FullPath, "Fremd") == 7 && (int)SampleValue(safe[0].FullPath + "\\AU", "NoAutoUpdate") == 1, "Windows Update: the other mode is gone, foreign things stay");
                foreach (var d in tweaks.SelectMany(t => t.services ?? new string[0]).Select(d => d.Split('|'))) Is(o.Services.Contains(ServiceControl.Arguments(d[0], d[1])) && o.Services.Contains("halt " + d[0]), "service changed and stopped: " + d[0]);
                Is(o.Power.Trim() == "/hibernate off" && o.Gone.Trim() == app[0][0], "command and app: " + o.Power + o.Gone);
                Is(r.Text.Contains(T("failed: 1", "nicht geklappt: 1")) && r.Text.Contains("- Steam: ") && r.Text.Contains("0x00000643") && r.Text.Contains("[1/" + k.Length + "] Brave") && r.Text.Contains("[" + k.Length + "/" + k.Length + "]"), "progress and summary"); Is(r.Text.Contains(T("after you restart the PC", "wenn du den PC neu startest")) && r.Text.Contains(T("start the package again", "noch einmal starten")), "hints about the restart and another try");
                Is(r.Text.Contains(T("Already in place, skipped.", "Ist schon so, übersprungen.")), "umlauts arrive correctly");
                var reg = Directory.GetFiles(o.Storage, "Backup_*.reg"); var log = Directory.GetFiles(o.Storage, "Log_*.log"); Is(reg.Length == 1 && log.Length == 1 && Regex.IsMatch(System.IO.Path.GetFileName(log[0]), @"^Log_\d\d-\d\d-\d{4}_\d\d-\d\d-\d\d\.log$"), "log and backup"); var old = File.ReadAllText(reg[0]);
                Is(File.ReadAllLines(log[0]).All(z => Regex.IsMatch(z, @"^\d\d-\d\d-\d{4} \d\d:\d\d:\d\d  ")) && File.ReadAllText(log[0]).Contains("powercfg.exe /hibernate on"), "time format in the log, way back for the command");
                Is(old.StartsWith("Windows Registry Editor Version 5.00\r\n") && old.Contains("[HKEY_CURRENT_USER\\" + first.FullPath.Substring(5) + "]\r\n\"" + first.Name + "\"=dword:0000004d"), "old value backed up"); Is(old.Contains(@"[HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Services\DiagTrack]" + "\r\n\"Start\"=dword:00000002") && old.Contains("\"DeferQualityUpdates\"=dword:00000001"), "service and update mode backed up");
                Is(!old.Contains("WUT-Test") && Regex.IsMatch(old, @"\[-HKEY_CURRENT_USER\\[^\]]*\\CLSID\\") && old.Contains("=-\r\n"), "new things are removed on resetting");
                foreach (var e in tweaks.SelectMany(t => t.reg ?? new string[0]).Select(RegEntry.Read)) Is(old.Contains("\\" + e.FullPath.Split(new[] { '\\' }, 2)[1] + "]\r\n"), "backed up: " + e.FullPath);

                // Second start: only what is missing.
                o.ForgetCalls(); File.Delete(o.Location + "\\Valve.Steam.code"); var services = o.Services; foreach (var x in new[] { "Google.Chrome", "Mozilla.Firefox" }) File.WriteAllText(o.Location + "\\" + x + ".da", ""); r = o.RunWith(script, "/s", null, folder);
                Is(r.Code == 0 && o.Installed.SequenceEqual(new[] { "Valve.Steam" }) && o.Services == services, "second start only catches up on what is missing: " + r.Code + " " + string.Join("|", o.Installed)); Is(r.Text.Contains(T("Done: 1, already in place: " + (k.Length - 1) + ", failed: 0", "Fertig: 1, war schon so: " + (k.Length - 1) + ", nicht geklappt: 0")), "summary at the second start"); Is(Directory.GetFiles(o.Storage, "Backup_*.reg").Length == 1, "no new backup without a change");
            }
        }

        // ---------- Installers that allow no admin rights ----------
        // The first run is the dummy, the second one without admin rights is simulated. Nothing is ever installed.
        static void WithoutAdminRights()
        {
            var forbidden = Winget.UnelevatedOnly.ToString(); Is(Winget.UnelevatedOnly.ToString("X8") == "8A150056", "the right code"); const string id = "Spotify.Spotify"; string account = T("wrong account", "falschen Konto"), uac = "(UAC)", desktop = T("the Windows desktop", "den Windows-Desktop"), hint = T("starts again without", "startet noch einmal ohne");

            Is(Winget.WithoutAdminCodes.SequenceEqual(new[] { unchecked((int)0x8A150056), unchecked((int)0x8A15007D) }), "exactly these codes get a second run"); Is(Package.Script(new[] { "p:" + id }, new Version(0, 7, 0), false).Contains("$UnelevatedOnly = @(" + string.Join(", ", Winget.WithoutAdminCodes) + ")"), "the package uses the same list");
            // The messages have to be right for installing, updating and removing.
            var userScope = Winget.UserScope.ToString(); Is(Winget.UserScope.ToString("X8") == "8A15007D" && Winget.RemoveFailed.ToString("X8") == "8A150030", "the right codes for removing"); Func<string, bool> neutral = s => !Regex.IsMatch(s, "install|allow|erlaubt", RegexOptions.IgnoreCase);

            // In WUT: install, update and remove.
            var exe = Winget.Exe; var real = Winget.unelevated; var differs = Winget.otherAccount;
            using (var o = new PackageSample()) try
            {
                Winget.Exe = o.Winget; var second = new List<string>(); var lines = new List<string>(); Unelevated.LaunchResult result = null; Exception discard = null; Winget.otherAccount = () => false;
                Winget.unelevated = (x, a, z, w) => { Is(x == o.Winget && w > 0, "only starts WinGet"); second.Add(a); if (discard != null) throw discard; z("Zeile ohne Rechte"); return result; };
                var u = new AppUpdate { Id = id, Name = "Spotify", Old = "1", New = "2" };
                Func<string, Unelevated.LaunchResult, Action, string> run = (code, e, perform) => { o.ForgetCalls(); second.Clear(); lines.Clear(); result = e; File.WriteAllText(o.Location + "\\" + id + ".code", code); try { perform(); return "ok"; } catch (InvalidOperationException x) { return x.Message; } };
                Func<int, Unelevated.LaunchResult> with = c => new Unelevated.LaunchResult { Code = c, Text = "Text vom zweiten Lauf\n" }; Action incoming = () => Winget.Install(id, lines.Add), fresh = () => Winget.Update(u, lines.Add);
                // 0x8A15007D comes for portable packages too, on installing and updating.
                foreach (var first in new[] { forbidden, userScope }) foreach (var perform in new[] { incoming, fresh })
                {
                    var r = run(first, with(0), perform); Is(r == "ok" && o.Calls.Length == 1 && second.Count == 1 && second[0] == o.Calls[0] && lines.Any(z => z.Contains(hint)) && lines.Contains("Zeile ohne Rechte"), "the same command exactly once without admin rights: " + r + " " + string.Join("|", o.Calls) + " / " + string.Join("|", second));
                    r = run(first, with(1603), perform); Is(r.Contains("0x00000643") && r.Contains("Text vom zweiten Lauf") && second.Count == 1, "the result of the second run counts: " + r); r = run(first, with(int.Parse(first)), perform); Is(r.Contains("0x" + int.Parse(first).ToString("X8")) && second.Count == 1, "no third attempt: " + r);
                    foreach (var f in Winget.Done) { r = run(first, with(f), perform); Is(f == 0 || perform == incoming ? r == "ok" : r.Contains(T("Nothing was changed", "Es wurde nichts geändert")), "already up to date is no error when installing, but no success for an update: " + f.ToString("X8") + " " + r); }
                    foreach (var c in new[] { "0", "-1978335189", "1603", "5", "-1978335145", "-1978335147", "-1978335106", "-1978335108" }) { run(c, with(0), perform); Is(second.Count == 0 && o.Calls.Length == 1 && !lines.Any(z => z.Contains(hint)), "other code, no second way: " + c); }
                    foreach (var g in new[] { new[] { "account", account }, new[] { "elevated", uac }, new[] { "shell", desktop } }) { r = run(first, new Unelevated.LaunchResult { Reason = g[0] }, perform); Is(r.Contains(g[1]) && !r.Contains("0x") && neutral(r), "clear message, " + g[0] + ": " + r); }
                    discard = new System.ComponentModel.Win32Exception(1058); r = run(first, null, perform); discard = null; Is(neutral(r) && r.Contains(new System.ComponentModel.Win32Exception(1058).Message) && r.Contains(T("could not be started", "nicht starten")), "the start itself fails: " + r);
                    Winget.otherAccount = () => true; r = run(first, with(0), perform); Winget.otherAccount = () => false; Is(neutral(r) && r.Contains(account) && second.Count == 0, "other account: nothing started: " + r);
                }

                // Removing. The entry is simulated too, "gone" is the number of looks after which it has disappeared.
                const string arp = @"ARP\User\X64\WUT Probe"; int looks = 0, gone = 0, pauses = 0; string still = T("The program is still there", "Das Programm ist noch da"), running = T("may still be running", "Vielleicht läuft es noch"), window = T("window of the program", "Fenster des Programms");
                Func<string, Unelevated.LaunchResult, int, string> remove = (code, e, after) =>
                {
                    looks = pauses = 0; gone = after; File.WriteAllText(o.Location + "\\--exact.code", code);
                    return run("0", e, () => Winget.Remove(arp, lines.Add, x => { Is(x == arp, "only its own entry"); return looks++ < gone; }, ms => pauses++));
                };
                {
                    var r = remove(userScope, with(0), 0); Is(r == "ok" && o.Calls.Length == 1 && o.Calls[0].StartsWith(Winget.RemoveCommand(arp)) && second.SequenceEqual(o.Calls) && lines.Any(z => z.Contains(hint) && neutral(z)) && pauses == 0, "remove: the same command exactly once without admin rights: " + r + " " + string.Join("|", second));
                    r = remove(userScope, with(0), 5); Is(r == "ok" && pauses == 5 && second.Count == 1 && lines.Any(z => z.Contains(window)), "remove: waits until the entry is gone: " + r + pauses);
                    r = remove(userScope, with(0), 999); Is(r.Contains(still) && r.Contains(running) && pauses == 60 && second.Count == 1, "remove: still there after the second run: " + r);
                    r = remove(userScope, with(Winget.RemoveFailed), 999); Is(r.Contains("0x8A150030") && r.Contains("Text vom zweiten Lauf") && r.Contains(running) && pauses == 0 && second.Count == 1, "remove: its uninstaller fails without admin rights: " + r);
                    r = remove(userScope, with(5), 999); Is(r.Contains("0x00000005") && !r.Contains(running) && second.Count == 1, "remove: other error without a guess: " + r);
                    r = remove(userScope, with(Winget.RemoveFailed), 0); Is(r == "ok", "remove: gone despite the error: " + r);
                    r = remove(userScope, with(Winget.UserScope), 999); Is(r.Contains("0x8A15007D") && !r.Contains(running) && second.Count == 1 && o.Calls.Length == 1, "remove: no third attempt: " + r);
                    r = remove("0", with(0), 999); Is(r.Contains(still) && !r.Contains(running) && second.Count == 0, "remove: with admin rights the message stays: " + r);
                    r = remove(Winget.RemoveFailed.ToString(), with(0), 999); Is(r.Contains("0x8A150030") && !r.Contains(running) && second.Count == 0, "remove: other code, no second way: " + r);
                    foreach (var g in new[] { new[] { "account", account }, new[] { "elevated", uac }, new[] { "shell", desktop } }) { r = remove(userScope, new Unelevated.LaunchResult { Reason = g[0] }, 999); Is(r.Contains(g[1]) && !r.Contains("0x") && neutral(r) && pauses == 0, "remove: clear message, " + g[0] + ": " + r); }
                    discard = new System.ComponentModel.Win32Exception(1058); r = remove(userScope, null, 999); discard = null; Is(neutral(r) && r.Contains(new System.ComponentModel.Win32Exception(1058).Message), "remove: the start itself fails: " + r);
                    Winget.otherAccount = () => true; r = remove(userScope, with(0), 999); Winget.otherAccount = () => false; Is(r.Contains(account) && neutral(r) && second.Count == 0, "remove: other account, nothing started: " + r);
                }
                bool no = false; try { Winget.Install("a & calc", lines.Add); } catch (ArgumentException) { no = true; } Is(no, "invalid identifier does not even get that far");
            }
            finally { Winget.Exe = exe; Winget.unelevated = real; Winget.otherAccount = differs; }

            // Command line and pipe as in the real second run, only with the rights of this test.
            Func<string, string, List<string>, RunResult> raw = (x, a, z) =>
            {
                using (var p = Process.Start(new ProcessStartInfo(Runner.System32("cmd.exe"), Unelevated.Command(x, a)) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true }))
                { var t = Unelevated.Read(((FileStream)p.StandardOutput.BaseStream).SafeFileHandle.DangerousGetHandle(), p.Handle, z.Add); return new RunResult { Code = p.ExitCode, Text = t }; }
            };
            using (var o = new PackageSample())
            {
                var folder = Directory.CreateDirectory(o.Location + "\\Ä b & (c) ^ 'd'").FullName; var x = folder + "\\winget.cmd"; File.Copy(o.Winget, x); File.WriteAllText(folder + "\\" + id + ".code", forbidden); var z = new List<string>();
                var r = raw(x, Winget.Installation(id), z); Is(r.Code == Winget.UnelevatedOnly && File.ReadAllText(folder + "\\rufe.txt").Trim() == Winget.Installation(id) && z.SequenceEqual(new[] { "Installiert " + id }), "command, return value and lines arrive correctly: " + r.Code + r.Text);
                var arp = "upgrade --id \"ARP\\User\\X64\\A & b! (c)\" --exact"; raw(x, arp, z); Is(File.ReadAllLines(folder + "\\rufe.txt").Last().Trim() == arp, "with special characters in the name too");
                File.WriteAllText(o.Location + "\\viel.cmd", "@echo off\r\nfor /l %%i in (1,1,6) do type \"%~dp0viel.txt\"\r\nexit /b 7\r\n", Encoding.ASCII); File.WriteAllText(o.Location + "\\viel.txt", new string('x', 5000) + "\u001b[31m Ä\u0007\r\n12 %\r" + "Zeile ü\n" + string.Concat(Enumerable.Repeat(new string('y', 1000) + "\n", 250)), new UTF8Encoding(false)); z.Clear();
                r = raw(o.Location + "\\viel.cmd", "", z); Is(r.Code == 7 && r.Text.Length <= (1 << 20) + 5000 && r.Text.Length > 1000000 && z.All(q => q.Length <= 2000) && z[0] == new string('x', 2000) && z[1] == "Zeile ü" && r.Text.Contains("12 %") && !r.Text.Any(c => char.IsControl(c) && c != '\r' && c != '\n'), "output is limited and without control characters: " + r.Code + " " + r.Text.Length);
                // A program that the installer leaves open still holds the pipe.
                File.WriteAllText(o.Location + "\\offen.cmd", "@echo off\r\nstart \"\" /b ping.exe -n 6 127.0.0.1\r\necho Fertig\r\nexit /b 0\r\n", Encoding.ASCII); var timer = Stopwatch.StartNew(); r = raw(o.Location + "\\offen.cmd", "", z); Is(r.Code == 0 && r.Text.Contains("Fertig") && timer.ElapsedMilliseconds < 4000, "does not wait for a program that stays open: " + timer.ElapsedMilliseconds);
                // The link to the app, only with the question for the version.
                if (Winget.Present) { r = raw(Winget.Exe, "--version", z); Is(r.Code == 0 && Regex.IsMatch(r.Text, @"v\d+\.\d+"), "WinGet starts this way: " + r.Code + r.Text); }
            }

            // In the package. "next2" is what the second run results in.
            Func<string, string> fallback = next2 => "function Start-Unelevated($Exe, $A) { if ($Exe -ne $WingetExe) { exit 98 }; Add-Content \"$Sample\\zweite.txt\" $A; " + next2 + " }\n";
            using (var o = new PackageSample())
            {
                Func<string, string, string, PackageRun> run = (code, next2, extra) => { o.Clear(); o.ForgetCalls(); File.Delete(o.Location + "\\zweite.txt"); File.WriteAllText(o.Location + "\\" + id + ".code", code); o.Extra = fallback(next2) + extra; return o.RunWith(o.Script(false, "p:" + id, "p:Valve.Steam")); };
                Func<string[]> second = () => File.Exists(o.Location + "\\zweite.txt") ? File.ReadAllLines(o.Location + "\\zweite.txt") : new string[0]; Action gone = () => { foreach (var d in Directory.GetFiles(o.Location, "*.da")) File.Delete(d); };
                PackageRun r;
                // 0x8A15007D comes for portable programs, Rufus for example.
                foreach (var first in new[] { forbidden, userScope })
                {
                    r = run(first, "@{ Code = 0 }", ""); Is(r.Code == 0 && second().SequenceEqual(new[] { Winget.Installation(id) }) && o.Installed.SequenceEqual(new[] { id, "Valve.Steam" }) && r.Text.Contains(hint), "package: the same command exactly once without admin rights, then it continues: " + r.Code + r.Text); gone();
                    r = run(first, "@{ Code = 1603 }", ""); Is(r.Code == 1 && r.Text.Contains("0x00000643") && second().Length == 1, "package: the result of the second run counts: " + r.Code + r.Text); gone();
                    r = run(first, "@{ Code = $RestartPending }", ""); Is(r.Code == 0 && r.Text.Contains(T("after you restart the PC", "wenn du den PC neu startest")), "package: restart after the second run: " + r.Code + r.Text); gone();
                    r = run(first, "@{ Code = 0 }", "$WutSid = 'S-1-5-18'"); Is(r.Code == 1 && second().Length == 0 && r.Text.Contains(account) && r.Text.Contains(T("failed: 1", "nicht geklappt: 1")), "package: other account, nothing started: " + r.Code + r.Text); gone();
                    foreach (var g in new[] { new[] { "account", account }, new[] { "elevated", uac }, new[] { "shell", desktop } }) { r = run(first, "@{ Reason = '" + g[0] + "' }", ""); Is(r.Code == 1 && r.Text.Contains(g[1]) && !r.Text.Contains("0x" + int.Parse(first).ToString("X8")) && !r.Text.Contains(T("does not allow", "erlaubt keine")), "package: clear message, " + g[0] + ": " + r.Code + r.Text); gone(); }
                    r = run(first, "@{ Code = " + first + " }", ""); Is(r.Code == 1 && r.Text.Contains("0x" + int.Parse(first).ToString("X8")) && second().Length == 1, "package: no third attempt: " + r.Code + r.Text); gone();
                }
                foreach (var c in new[] { "1603", "-1978335145", "-1978335147", "-1978335106", "-1978335108" }) { r = run(c, "@{ Code = 0 }", ""); Is(r.Code == 1 && second().Length == 0 && r.Text.Contains("0x" + int.Parse(c).ToString("X8")), "package: other code, no second way: " + r.Code + r.Text); gone(); }
                // The real code from the package, only with "whoami". Without admin rights this test may not start a process with a foreign token, then the message from Windows counts.
                o.Clear(); o.Extra = "$Steps = @(@{ Kind = 'Sample'; Name = 'x' })\nfunction Do-Sample($s) { try { $e = Start-Unelevated (Join-Path $env:SystemRoot 'System32\\whoami.exe') '/groups' } catch { $x = $_.Exception.GetBaseException(); $e = @{ Reason = $x.GetType().Name + $x.NativeErrorCode } }; Write-Host \"<$($e.Reason)|$($e.Code)|$($e.Text -match 'S-1-16-8192')>\"; 'done' }"; r = o.RunWith(o.Script(false, "p:" + id));
                Is(Regex.IsMatch(r.Text, @"<(\|0\|True|(shell|account|elevated)\|0\|False|Win32Exception1314\|\|False)>"), "package: the real code runs: " + r.Code + r.Text); Is(Directory.GetFiles(o.Storage).All(d => d.EndsWith(".log")), "and leaves nothing behind: " + string.Join("|", Directory.GetFiles(o.Storage)));
            }
            var script = Package.Script(new[] { "p:" + id }, new Version(1, 0, 0), false); var core = script.Substring(script.IndexOf("$UnelevatedCode = @'")); core = core.Substring(0, core.IndexOf("\r\n'@\r\n")); Is(core.Contains("CreateProcessWithTokenW(token") && !core.Contains("//"), "the same code as in WUT, without comments");
        }

        // ---------- When something is missing ----------
        static void PackageErrors()
        {
            var t = Json.Load<Dictionary<string, Tweak[]>>("tweaks.json").Values.SelectMany(x => x).First(x => x.id == "standort"); var e = RegEntry.Read(t.reg[0]); Func<bool> wasSet = () => { var w = SampleValue(e.FullPath, e.Name); return w != null && w.Equals(e.AsValue(e.Value)); }; var k = new[] { "p:Brave.Brave", "p:Valve.Steam", "t:standort" };
            using (var o = new PackageSample { Extra = "function Test-Network { $false }" }) { o.Clear(); var r = o.RunWith(o.Script(false, k)); Is(r.Code == 1 && o.Calls.Length == 0 && wasSet() && r.Text.Contains(T("There is no internet connection.", "Es gibt keine Internetverbindung.")) && r.Text.Contains(T("failed: 2", "nicht geklappt: 2")), "without internet: programs missing, the tweak works: " + r.Code + r.Text); }
            using (var o = new PackageSample(false)) { o.Clear(); var r = o.RunWith(o.Script(false, k)); Is(r.Code == 1 && wasSet() && r.Text.Contains(T("WinGet is missing.", "WinGet fehlt.")) && r.Text.Contains(T("App Installer", "App-Installer")), "without WinGet: explains what is missing: " + r.Code + r.Text); }
            using (var o = new PackageSample(false)) { o.Clear(); File.WriteAllText(o.Location + "\\spaeter.txt", ""); var a = new PackageSample(); File.Copy(a.Winget, o.Location + "\\spaeter.txt", true); a.Dispose(); o.Extra = "$WaitWinget = 60; $SetUpWinget = 'if ($global:n++ -ge 2) { Copy-Item \"$Sample\\spaeter.txt\" $WingetExe }'"; var r = o.RunWith(o.Script(false, k)); Is(r.Code == 0 && o.Installed.Length == 2 && r.Text.Contains(T("Waiting for WinGet", "Es wird auf WinGet gewartet")), "waits until WinGet is there: " + r.Code + r.Text); }
            using (var o = new PackageSample { Extra = "function Test-Windows11 { $false }" }) { o.Clear(); var r = o.RunWith(o.Script(false, k)); Is(r.Code == 3 && !wasSet() && o.Calls.Length == 0 && !Directory.Exists(o.Storage), "nothing happens without Windows 11: " + r.Code); }
            using (var o = new PackageSample())
            {
                o.Clear(); var s = o.Script(false, k); foreach (var no in new[] { "n", "", null }) { var r = o.RunWith(s, "", no); Is(r.Code == 2 && !wasSet() && o.Calls.Length == 0 && !Directory.Exists(o.Storage), "nothing happens without consent: " + r.Code); Is(r.Text.Contains("- Brave") && r.Text.Contains("- " + t.Name) && r.Text.Contains(T("does not restart by itself", "startet nicht von selbst neu")), "shows beforehand what it does"); }
                var yes = o.RunWith(s, "", T("y", "J")); Is(yes.Code == 0 && wasSet() && o.Installed.Length == 2, "one consent is enough: " + yes.Code + yes.Text);
            }
            // The backup cannot be written: then the tweak stays off.
            using (var o = new PackageSample { Extra = "$Folder = \"$Sample\\winget.cmd\\gehtnicht\"" }) { o.Clear(); var r = o.RunWith(o.Script(false, k)); Is(r.Code == 1 && !wasSet() && o.Installed.Length == 2, "no change to the registry without a backup: " + r.Code + r.Text); }
        }

        // ---------- Admin rights, simulated without a question from Windows ----------
        static void PackagePermissions()
        {
            // "Start-Process" starts the same command line here without "RunAs". The second part then believes it is elevated.
            const string without = "Remove-Item function:Request-Admin; function Test-Admin { [bool]$WutYes }\nfunction Start-Process($A, $B, $Verb, [switch]$PassThru, [switch]$NoNewWindow) { if ($Verb) { Add-Content \"$Sample\\verb.txt\" $Verb; $env:TEMP_WUT = 1; if ($Sample_Swap) { Get-ChildItem ([IO.Path]::GetTempPath()) -Filter 'wut-*.txt' | Where-Object { $_.Name -match '^wut-[0-9a-f]{32}\\.txt$' -and $_.LastWriteTime -gt (Get-Date).AddMinutes(-1) } | ForEach-Object { Add-Content $_.FullName 'x' } } }; Microsoft.PowerShell.Management\\Start-Process $A $B -NoNewWindow -PassThru }\n";
            var real = Package.Script(new[] { "p:Brave.Brave" }, new Version(1, 0, 0), false); var i = real.IndexOf("function Request-Admin"); var permissions = real.Substring(i, real.IndexOf("\r\n}\r\n", i) + 5 - i); Is(permissions.Contains("-Verb RunAs"), "gets admin rights through Windows");
            Func<string> leftovers = () => string.Join("|", Directory.GetFiles(System.IO.Path.GetTempPath(), "wut-*.txt").Where(x => Regex.IsMatch(x, @"\\wut-[0-9a-f]{32}\.txt$")).OrderBy(x => x)); var before = leftovers();
            using (var o = new PackageSample { Extra = without + permissions }) { o.Clear(); File.WriteAllText(o.Location + "\\Valve.Steam.code", "5"); var r = o.RunWith(o.Script(false, "p:Brave.Brave", "p:Valve.Steam"), "/S", null, "Bär & Söhne (x) 'q'"); Is(r.Code == 1 && o.Installed.Length == 2 && File.ReadAllText(o.Location + "\\verb.txt").Trim() == "RunAs", "continues with rights, the return value comes back: " + r.Code + r.Text); }
            using (var o = new PackageSample { Extra = "$Sample_Swap = $true\n" + without + permissions }) { o.Clear(); var r = o.RunWith(o.Script(false, "p:Brave.Brave")); Is(r.Code == 1 && o.Calls.Length == 0, "a swapped copy is not run: " + r.Code + r.Text); }
            using (var o = new PackageSample { Extra = without + permissions + "function Start-Process { throw 'abgelehnt' }" }) { o.Clear(); var r = o.RunWith(o.Script(false, "p:Brave.Brave")); Is(r.Code == 2 && o.Calls.Length == 0 && r.Text.Contains(T("Without administrator rights", "Ohne Adminrechte")), "question from Windows declined: " + r.Code + r.Text); }
            Is(leftovers() == before, "no copy is left behind");
            using (var o = new PackageSample { Extra = "$WutSid = 'S-1-5-18'" }) { o.Clear(); var r = o.RunWith(o.Script(false, "p:Brave.Brave")); Is(r.Text.Contains(T("a different account", "einem anderen Konto")), "warns about a different account"); }
        }

        // ---------- Special characters ----------
        static void PackageCharacters()
        {
            var bad = new[] { "'; exit 77; '", "’; exit 77; ’", "‘‚‛'", "$(exit 77)", "`$x \"; exit 77", "%PATH% ^& calc !x!", "Ä ö ü ß € 日本 😀", "#::: WUT", "##HEAD##", "a|b", "'@", "@'", "<# #>", "-x --id y", "«a|b»" };
            using (var o = new PackageSample())
            {
                o.Extra = "$Steps = @(" + string.Join(", ", bad.Select(x => "@{ Kind = 'Sample'; Name = " + Package.Text(x) + " }")) + ")\nfunction Do-Sample($s) { [IO.File]::AppendAllText(\"$Sample\\namen.txt\", $s.Name + \"`n\"); 'done' }"; o.Clear(); var r = o.RunWith(o.Script(false, "p:Brave.Brave"));
                Is(r.Code == 0 && File.ReadAllText(o.Location + "\\namen.txt") == string.Join("\n", bad) + "\n", "every text arrives unchanged and nothing is run: " + r.Code + r.Text); Is(bad.All(x => r.Text.Contains(x)), "and is correct in the console");
                // Difficult values in the registry: the same rules for writing, reading and backing up.
                o.Extra = "$Steps = @(@{ Kind = 'Tweak'; Name = 'x'; Entries = @(" + string.Join(", ", bad.Where(x => !x.Contains("|")).Select((x, i) => Package.Text(@"HKCU\Software\Probe '1' & {a}|Name " + i + " \"\\|" + x + "|REG_SZ"))) + ", 'HKLM\\Zahl|n|4294967295|REG_DWORD') })"; SampleValue(@"HKLM\Zahl", "n", new byte[] { 1, 255 }); SampleValue(@"HKCU\Software\Probe '1' & {a}", "Name 0 \"\\", "alt Ä"); r = o.RunWith(o.Script(false, "p:Brave.Brave"));
                Is(r.Code == 0 && bad.Where(x => !x.Contains("|")).Select((x, i) => (string)SampleValue(@"HKCU\Software\Probe '1' & {a}", "Name " + i + " \"\\") == x).All(x => x) && (int)SampleValue(@"HKLM\Zahl", "n") == -1, "values with special characters: " + r.Code + r.Text);
                var old = File.ReadAllText(Directory.GetFiles(o.Storage, "Backup_*.reg").Single()); Is(old.Contains("\"n\"=hex(3):01,ff\r\n") && old.Contains("\"Name 0 \\\"\\\\\"=hex(1):61,00,6c,00,74,00,20,00,c4,00,00,00\r\n"), "backup with type and special characters: " + old);
            }
        }

        // ---------- In the ISO ----------
        static void PackageIso()
        {
            System.Xml.Linq.XNamespace n = "urn:schemas-microsoft-com:unattend"; Func<IsoOptions, System.Xml.Linq.XElement> read = w => System.Xml.Linq.XDocument.Parse(WindowsIso.AnswerFile(w, "amd64").Substring(WindowsIso.AnswerFile(w, "amd64").IndexOf("<unattend"))).Root; Func<System.Xml.Linq.XElement, string, List<string>> commands = (x, field) => x.Descendants(n + field).Select(e => e.Value).ToList();
            var tw = Json.Load<Dictionary<string, Tweak[]>>("tweaks.json").Where(g => g.Key != "Windows Update").SelectMany(g => g.Value).ToArray(); var ap = Json.Load<string[][]>("windows-apps.json").Select(a => a[0]).ToArray(); var all = Json.Load<Dictionary<string, string[][]>>("programs.json").Values.SelectMany(x => x).Select(p => p[0]).Where(p => !GitHub.Is(p) && !DirectDownload.Is(p)).Select(p => "p:" + p).ToArray(); var large = Package.Script(all, new Version(0, 7, 0), true);
            foreach (var account in new[] { null, "Max Muster" }) foreach (var remainder in new[] { false, true })
            {
                var wo = (account == null ? "without account" : "with account") + (remainder ? ", with everything" : ""); Func<string, IsoOptions> w = p => new IsoOptions { Package = p, Account = account, Apps = remainder ? ap : new string[0], Tweaks = remainder ? tw : new Tweak[0], WithoutInternet = remainder, Privacy = remainder, WithoutEncryption = remainder, WithoutCheck = remainder }; Is(w(large).Answer, "needs an answer file");
                var with = read(w(large)); var without = read(w(null)); var s = commands(with, "Path"); var a = commands(with, "CommandLine"); var parts = Package.Storage(large);
                Is(s.SequenceEqual(commands(without, "Path").Concat(parts)) && a.SequenceEqual(commands(without, "CommandLine").Concat(new[] { Package.Start })), "the package comes last, everything else stays the same, " + wo); Is(s.All(b => b.Length <= 259) && a.All(b => b.Length <= 1024) && s.Count <= 500, "limits of Microsoft, " + wo + ": " + s.Count + " commands, at most " + s.Max(b => b.Length));
                foreach (var l in new[] { "RunSynchronousCommand", "SynchronousCommand" }) { var nr = with.Descendants(n + l).Select(e => (int)e.Element(n + "Order")).ToList(); Is(nr.SequenceEqual(with.Elements().SelectMany(e => Enumerable.Range(1, e.Descendants(n + l).Count()))), "order " + l + ", " + wo); }
            }
            Is(!new IsoOptions().Answer && !large.Contains("Kind = 'Tweak'; Name") && !large.Contains("Kind = 'App'; Name"), "no answer file without a package, tweaks and apps not twice");

            // Really run the commands, only with another folder instead of "Program Files".
            using (var o = new PackageSample { Extra = "function Wait-ForEnd { [IO.File]::WriteAllText(\"$Sample\\ende.txt\", \"$WutKind $WaitNetwork $($State.Code)\") }" })
            {
                o.Clear(); var script = o.Script(true, "p:Brave.Brave", "p:Valve.Steam"); Func<string, int> go = b => { b = b.Replace("%ProgramFiles%", o.Location).Replace("cd $env:ProgramFiles", "cd " + o.Location); var c = "cmd.exe "; if (!b.StartsWith(c)) b = c + "/d /s /c \"" + b + "\""; Is(!b.Contains("ProgramFiles"), "only writes to the test folder in the test"); return PackageSample.Start(b.Substring(c.Length), null).Code; };
                Is(Package.Storage(script).All(b => go(b) == 0), "storing works"); var d = o.Storage + "\\" + Package.FilePath; Is(File.Exists(d) && File.ReadAllBytes(d).SequenceEqual(new UTF8Encoding(false).GetBytes(script)) && !File.Exists(o.Storage + "\\p"), "the script arrives byte for byte");
                var end = o.Location + "\\ende.txt"; Func<string> runWith = () => { File.Delete(end); var timer = Stopwatch.StartNew(); go(Package.Start); var immediately = timer.ElapsedMilliseconds; while (!File.Exists(end) && timer.ElapsedMilliseconds < 30000) System.Threading.Thread.Sleep(100); System.Threading.Thread.Sleep(300); return File.Exists(end) ? File.ReadAllText(end) : "nichts"; };
                var button = o.Location + "\\Desktop\\" + T("WUT finish setup", "WUT Einrichtung fortsetzen") + ".lnk"; File.WriteAllText(o.Location + "\\Valve.Steam.code", "5"); var e1 = runWith(); Is(e1 == "ISO 0 1" && o.Installed.Length == 2 && File.Exists(button), "first sign-in without a question, on an error the shortcut stays: " + e1);
                File.Delete(o.Location + "\\Valve.Steam.code"); o.ForgetCalls(); var e2 = runWith(); Is(e2 == "ISO 0 0" && o.Installed.SequenceEqual(new[] { "Valve.Steam" }) && !File.Exists(button) && File.Exists(d), "second attempt: only what is missing, then the shortcut is gone: " + e2);
                File.Delete(d); Is(go(Package.Start) == 0, "if the script is missing, signing in continues anyway"); Is(Directory.GetFiles(o.Location + "\\Desktop").Length == 0, "the package from the popup creates no shortcut");
            }
            Is(Regex.IsMatch(large, @"'ISO'\) \{ 600 \}") && large.Contains("$FromIso = $true") && Package.Script(all.Take(1), new Version(1, 0, 0), false).Contains("$FromIso = $false"), "in the ISO it waits up to 10 minutes");
        }

        // ---------- User interface ----------
        static QueueItem AppItem(string id) { return MainWindow.ItemApp(Json.Load<Dictionary<string, string[][]>>("programs.json").Values.SelectMany(x => x).First(x => x[0] == id)); }
        static string PackageButton { get { return T("Add to installation package", "Ins Installationspaket übernehmen"); } }

        // From the popup to the page, the overview before it and saving to a test folder.
        static void PackageDialog(MainWindow f, string image)
        {
            var tw = Json.Load<Dictionary<string, Tweak[]>>("tweaks.json"); var o = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "wut-paketdialog-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(o); var file = System.IO.Path.Combine(o, "Paket.bat"); var old = f.openPage; var targets = new List<string>(); f.openPage = targets.Add;
            string save = T("Save package", "Paket speichern"), next = T("Choose location", "Speicherort wählen"), cancel = T("Cancel", "Abbrechen"), incoming = T("Included", "Kommt hinein"), outgoing = T("Not everything fits", "Nicht alles passt hinein"), apply = T("Apply", "Anwenden");
            try
            {
                f.forPackage.K.Clear(); f.Open("Werkzeuge"); Pump(100); Is(!Present(f, PackageButton), "no button without a job"); f.Remember(AppItem("Brave.Brave")); f.Remember(AppItem("Valve.Steam")); f.Remember(MainWindow.ItemWindowsApp(Json.Load<string[][]>("windows-apps.json")[0])); f.Remember(MainWindow.ItemMode(tw["Windows Update"][1], tw["Windows Update"])); f.Remember(AppItem("direkt:nvidia-app")); f.Remember(MainWindow.ItemUpdate(new AppUpdate { Id = "Probe.A", Name = "Probe A", Old = "1.0", New = "2.0" })); Pump(150);
                Is(Present(f, PackageButton) && Present(f, apply), "button next to Apply"); var k = All<Button>(f).Single(x => x.IsVisible && x.Content as string == PackageButton); var on = All<Button>(f).Single(x => x.IsVisible && x.Content as string == apply); Is(k.TabIndex > on.TabIndex && k.Focusable && k.FocusVisualStyle != null && Location(f, k).Top >= Location(f, on).Bottom - 1, "is below Apply and comes after it with Tab");
                Click(f, PackageButton); Is(Stands(f, outgoing) && Stands(f, "NVIDIA App") && Stands(f, "Probe A") && Stands(f, T("Comes straight from the developer", "Kommt direkt vom Hersteller")) && Stands(f, T("Updates are for programs on this PC", "Updates gelten Programmen auf diesem PC")), "states everything that does not fit, with a reason"); Capture(f, image + "-left-out.png"); Click(f, T("Close", "Schließen"));
                Is(Stands(f, T("Selected: 2 programs, 1 Windows app to remove, 1 tweak", "Ausgewählt: 2 Programme, 1 Windows-App zum Entfernen, 1 Tweak")) && Present(f, save), "the page is open and has taken over the rest");
                f.packageTarget = () => null; Click(f, save); Is(Stands(f, incoming + " (4)") && Stands(f, T("Nothing changes on this PC", "An diesem PC ändert sich nichts")) && Stands(f, T("Risky", "Riskant")), "overview states everything"); Capture(f, image + "-overview.png");
                Click(f, cancel); Click(f, save); Click(f, next); Pump(100); Is(!File.Exists(file) && Present(f, save) && !Present(f, next), "Cancel saves nothing"); f.packageTarget = () => file; Click(f, save); Click(f, next); Pump(150); Is(Stands(f, T("The installation package is ready.", "Das Installationspaket ist fertig.")), "stored");
                var b = File.ReadAllBytes(file); var s = new UTF8Encoding(false, true).GetString(b); var expected = Package.Script(new[] { "p:Brave.Brave", "p:Valve.Steam", "a:" + Json.Load<string[][]>("windows-apps.json")[0][0], "u:update-aus" }, f.current, false); Func<string, string> withoutTime = x => Regex.Replace(x, @"\d\d-\d\d-\d{4} \d\d:\d\d:\d\d", ""); Is(b[0] == '@' && withoutTime(s) == withoutTime(expected), "saved is exactly what the overview states");
                Click(f, T("Open folder", "Ordner öffnen")); Pump(80); Is(targets.SequenceEqual(new[] { o }) && Stands(f, T("6 changes", "6 Änderungen")) && f.forPackage.K.Count == 4, "folder opened, job and selection stay");
                f.packageTarget = () => System.IO.Path.Combine(o, "fehlt", "x.bat"); Click(f, save); Click(f, next); Pump(100); Is(Stands(f, T("That didn't work", "Das hat nicht geklappt")), "error while saving reported"); Click(f, T("Close", "Schließen")); Clear(f); Pump(80); Is(f.forPackage.K.Count == 4, "Discard leaves the selection alone"); Click(f, ClearSelection);
                f.Remember(AppItem("direkt:nvidia-app")); Pump(80); Click(f, PackageButton); Is(Stands(f, outgoing) && f.forPackage.K.Count == 0, "if nothing fits, there are only the reasons"); Click(f, T("Close", "Schließen")); Is(!Present(f, save), "nothing to save without a selection"); Clear(f); Pump(80);
            }
            finally { f.packageTarget = null; f.openPage = old; Directory.Delete(o, true); }
        }

        // Both pages with an open list and with a selection, plus a long view with everything.
        static void SelectionImages(MainWindow f, string image)
        {
            var large = f.Height; foreach (var page in new[] { "Installationspaket", "Windows-ISO" })
            {
                var n = image + (page == "Windows-ISO" ? "-iso" : "-package"); var z = page == "Windows-ISO" ? f.forIso : f.forPackage; z.IsOpen.Add("t:Windows Update"); /* the menu contains the same name */ f.Open(page); Pump(80); Click(f, Localization.Name("Browser")); Click(f, Localization.Name("Launcher & Spiele")); Click(f, "Brave"); Click(f, "Steam"); Click(f, f.UpdateTweaks[0].Name); if (page != "Windows-ISO") { Click(f, T("Preinstalled apps", "Vorinstallierte Apps")); Click(f, T("Remove Clipchamp", "Clipchamp entfernen")); }
                Capture(f, n + ".png"); f.Height = 3400; Pump(300); Capture(f, n + "-long.png"); f.Height = large; Pump(100); z.K.Clear(); z.IsOpen.Clear(); f.Open(page);
            }
        }

        // Programs in the ISO: selection, confirmation and finished file. Two tweaks are queued and taken over.
        static void AppFlow(MainWindow f, string target, Func<string, string> image, Action go, Action<string> waitFor)
        {
            string create = T("Create ISO", "ISO erstellen"), apps = T("Leave out preinstalled apps", "Vorinstallierte Apps weglassen"), button = T("shortcut “WUT finish setup”", "Verknüpfung „WUT Einrichtung fortsetzen“");
            Click(f, ClearSelection); Click(f, apps); Is(!Present(f, create), "nothing chosen"); foreach (var g in new[] { "Browser", "Launcher & Spiele", "Runtimes & Treiber" }) Click(f, Localization.Name(g)); Is(!CheckBox(f, "NVIDIA App").IsEnabled && Stands(f, T("Not possible here. ", "Hier nicht möglich. ")), "unsuitable ones are disabled, with a reason");
            // "installed" and "not checked yet" do not matter.
            var present = f.installed; foreach (var x in new[] { null, new HashSet<string>(new[] { "Brave.Brave", "Valve.Steam" }) }) { f.installed = x; f.Open("Windows-ISO"); Pump(80); Is(CheckBox(f, "Brave").IsEnabled && CheckBox(f, "Steam").IsEnabled, "installed ones can be chosen"); } Click(f, "Brave"); Is(Present(f, create), "is enough on its own for an ISO"); Click(f, "Steam"); f.installed = present; Capture(f, image("programs-page"));
            Click(f, create); Is(Stands(f, button) && Stands(f, "Brave, Steam") && Stands(f, T("Nothing changes on this PC", "An diesem PC ändert sich nichts")), "confirmation explains programs and second attempt"); Capture(f, image("programs-confirm")); go(); waitFor(T("The new ISO is ready.", "Die neue ISO ist fertig.")); Is(Stands(f, T("connect the PC to the internet", "Verbinde den PC nach der Installation")), "hint about the internet"); Click(f, T("Close", "Schließen"));
            string answer; using (var l = new IsoReader(target)) answer = Encoding.UTF8.GetString(l.Read(l.Files["Autounattend.xml"])); var a = System.Xml.Linq.XDocument.Parse(answer.TrimStart('\uFEFF')); System.Xml.Linq.XNamespace n = "urn:schemas-microsoft-com:unattend"; var parts = a.Descendants(n + "Path").Select(x => x.Value).ToList();
            var raw = string.Concat(parts.Where(x => x.Contains("\\p\" echo ")).Select(x => x.Substring(x.LastIndexOf(' ') + 1))); string s; using (var g = new StreamReader(new System.IO.Compression.GZipStream(new MemoryStream(Convert.FromBase64String(raw)), System.IO.Compression.CompressionMode.Decompress), Encoding.UTF8)) s = g.ReadToEnd();
            Is(s.Contains("Brave.Brave") && s.Contains("Valve.Steam") && !s.Contains("NVIDIA") && s.Contains("$FromIso = $true") && a.Descendants(n + "CommandLine").Single().Value == Package.Start && !parts.Any(x => x.StartsWith("reg.exe")), "the package is in the ISO, nothing else");
            foreach (var g in new[] { "Browser", "Launcher & Spiele", "Runtimes & Treiber" }) Click(f, Localization.Name(g)); Click(f, ClearSelection); Click(f, TakeOwnership); Click(f, create); Is(!Stands(f, button), "without programs the confirmation says nothing about it"); Click(f, T("Cancel", "Abbrechen")); Click(f, apps); Is(Stands(f, T("2 changes", "2 Änderungen")) && Present(f, create), "as before again");
        }
    }
}
