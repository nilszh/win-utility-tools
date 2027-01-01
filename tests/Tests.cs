// Checks lists, core and texts. Only writes under HKCU\Software\WUT-Test… and into a temp folder of its own.
// Without arguments the quick checks run, with "setup" only setup, portable kind and self-update of them. Images: Tests.exe <folder> <run>, run = pages (all pages), flow (clicks through the user interface), setup (window of the setup) or access-pages (sizes, contrast, keyboard, names), in German with -de after it. All eight may run at the same time.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Win32;

namespace WinUtilityTools
{
    public static partial class Tests
    {
        const string B = @"HKCU\Software\WUT-Test";
        static int error, good; static string root = "WUT-Test";
        static string T(string en, string de) { return Localization.T(en, de); }
        static void Is(bool w, string what) { if (w) good++; else { error++; Console.WriteLine("FAILED  " + what); } }
        static void Gone() { using (var k = Registry.CurrentUser.OpenSubKey("Software", true)) k.DeleteSubKeyTree(root, false); }

        [STAThread]
        public static int Main(string[] a)
        {
            Console.OutputEncoding = System.Text.Encoding.UTF8;
            Log.Off = true; // The real log stays untouched.
            if (a.Length > 2 && a[0] == "--setup-probe") return SetupSample(a);
            if (a.Length == 2 && a[0] == "--file-sample") return FileSample(a[1]);
            if (a.Length == 2 && a[0] == "--package-example") { Localization.German = true; File.WriteAllText(a[1], Package.Script(new[] { "p:Brave.Brave", "p:Valve.Steam", "p:VideoLAN.VLC", "a:Clipchamp.Clipchamp", "t:standort", "t:kontextmenue", "t:ruhezustand", "u:update-sicherheit" }, new Version(0, 7, 0), false), new System.Text.UTF8Encoding(false)); return 0; }
            // No run asks the real GitHub API, otherwise its hourly limit is used up quickly.
            GitHub.Api = FakeWeb.Start();
            if (a.Length > 1) { root = "WUT-Test-" + a[1]; Gone(); try { if (a[1].StartsWith("setup")) SetupImages(a[0], a[1]); else Images(a[0], a[1]); } finally { Gone(); } Console.WriteLine(a[1] + ": " + error + " failed"); return error; }
            BackupStore.BaseDir = B + @"\Speicher"; MainWindow.Settings = B + @"\Einstellungen";
            Gone();
            try
            {
                var onlySetup = a.Length == 1 && a[0] == "setup"; if (onlySetup) { SourceCode(); foreach (var de in new[] { false, true }) { Localization.German = de; Setuptests(); Gone(); Portable(); Gone(); SelfUpdateTest(); Gone(); } Console.WriteLine(good + " passed, " + error + " failed"); return error == 0 ? 0 : 1; }
                if (a.Length == 1 && a[0] == "iso") { Texts(); SourceCode(); foreach (var de in new[] { false, true }) { Localization.German = de; Isos(); Downloads(); Gone(); } Console.WriteLine(good + " passed, " + error + " failed"); return error; }
                if (a.Length == 1 && a[0] == "unelevated") { Texts(); SourceCode(); foreach (var de in new[] { false, true }) { Localization.German = de; PackageContent(); WithoutAdminRights(); Gone(); } Console.WriteLine(good + " passed, " + error + " failed"); return error; }
                if (a.Length == 1 && a[0] == "leftovers") { Texts(); SourceCode(); foreach (var de in new[] { false, true }) { Localization.German = de; LeftoverSearch(); StartCheck(); StartupDelete(); StartupWarning(); Uninstall(); ReloadPage(); Gone(); } Console.WriteLine(good + " passed, " + error + " failed"); return error; }
                if (a.Length == 1 && a[0] == "startup") { Texts(); SourceCode(); foreach (var de in new[] { false, true }) { Localization.German = de; StartCheck(); StartupDelete(); StartupWarning(); Gone(); } Console.WriteLine(good + " passed, " + error + " failed"); return error; }
                if (a.Length == 1 && a[0] == "reload") { foreach (var de in new[] { false, true }) { Localization.German = de; ReloadPage(); Gone(); } Console.WriteLine(good + " passed, " + error + " failed"); return error; }
                if (a.Length == 1 && a[0] == "update") { SourceCode(); foreach (var de in new[] { false, true }) { Localization.German = de; SmallThings(); Versions(); RepoRename(); Queries(); Gone(); foreach (var name in RepoNames) { SelfUpdateTest(name); Gone(); } } Console.WriteLine(good + " passed, " + error + " failed"); return error; }
                if (a.Length == 1 && a[0] == "package") { Texts(); SourceCode(); foreach (var de in new[] { false, true }) { Localization.German = de; Selections(); Gone(); Packages(); Gone(); } Console.WriteLine(good + " passed, " + error + " failed"); return error; }
                if (a.Length == 1 && a[0] == "zip") { Texts(); SourceCode(); foreach (var de in new[] { false, true }) { Localization.German = de; ZipLaunch(); TempFolder(); TempFiles(); BackupFirst(); CheckMessage(); Gone(); } Console.WriteLine(good + " passed, " + error + " failed"); return error; }
                if (a.Length == 1 && a[0] == "update-results") { Texts(); SourceCode(); foreach (var de in new[] { false, true }) { Localization.German = de; UpdateResults(); Gone(); } Console.WriteLine(good + " passed, " + error + " failed"); return error; }
                if (a.Length == 1 && a[0] == "winget") { Texts(); SourceCode(); foreach (var de in new[] { false, true }) { Localization.German = de; InstallerLogs(); WingetRepairTest(); Gone(); Lists(); Explanations(); Gone(); DirectDownloads(); Gone(); } Console.WriteLine(good + " passed, " + error + " failed"); return error; }
                LanguageChoice(); Texts(); SourceCode(); AccessibilityChecks(); OldStyle();
                // Everything in both languages: the logic must not depend on it.
                foreach (var de in new[] { false, true }) { Localization.German = de; Lists(); Undo(); Scripts(); SmallThings(); MigrationTest(); Sorting(); Uninstall(); ReloadPage(); InstallDate(); TempFiles(); ZipLaunch(); TempFolder(); BackupFirst(); CheckMessage(); Gone(); UpdateResults(); Gone(); InstallerLogs(); WingetRepairTest(); Gone(); ButtonTexts(); Updates(); Versions(); RepoRename(); Queries(); DirectDownloads(); Folder(); Isos(); Downloads(); Selections(); Packages(); StartCheck(); StartupDelete(); StartupWarning(); Gone(); LeftoverSearch(); Gone(); Setuptests(); Gone(); Portable(); Gone(); foreach (var name in RepoNames) { SelfUpdateTest(name); Gone(); } Explanations(); Gone(); }
            }
            finally { Gone(); }
            Console.WriteLine(good + " passed, " + error + " failed");
            return error == 0 ? 0 : 1;
        }

        static string[] Pair(string s) { return new[] { s, s }; }
        // Words that give away a text in the wrong language.
        static readonly Regex GermanOnly = new Regex(@"[äöüÄÖÜß„]|\b(der|die|das|den|dem|des|ein|eine|einen|einem|einer|und|oder|nicht|nichts|kein|keine|wird|werden|wurde|ist|sind|mit|von|vom|auf|aus|bei|beim|zu|zum|zur|nach|vor|alle|alles|noch|sich|ohne|wenn|mehr|nur|dein|deine|deinem|du|es|gibt|programme|suchen|abbrechen|einstellungen|treiber|werkzeuge|deinstallieren|installiert|installieren|laden|verlauf|wiederherstellung|autostart|vorgemerkt|anwenden|entfernen|datenschutz|kern|kerne|speicher|sockel|spiele|dunkel|hell|protokolle)\b", RegexOptions.IgnoreCase);
        static readonly Regex EnglishOnly = new Regex(@"[“][^“”„]*[”]|\b(the|and|your|you|is|are|not|with|from|of|for|turn|this|that|will|when|after|before|been|can|programs|settings|overview|search|cancel|close|cleanup|restore|delete|queued|installed|apply|discard|checking|loading|available|drivers|dark|privacy|utilities|cores|socket|logs)\b", RegexOptions.IgnoreCase);
        static bool Wrong(string s, bool de) { return (de ? EnglishOnly : GermanOnly).IsMatch(ProperNames.Replace(s, " ")); }
        // Proper names and fixed English terms that occur in both languages.
        static readonly Regex ProperNames = new Regex(@"Display Driver Uninstaller|League of Legends|Battle\.net|Fast Startup|Startup Boost|Win Utility Tools|Windows Utility Tools|Language / Sprache|HKLM\\\S+|HKCU\\\S+|C:\\.*?\\Logs|C:\\\S+|Cleanup-Image", RegexOptions.IgnoreCase);

        // The texts of all lists: both languages each, none empty, each in its language.
        static void Texts()
        {
            var l = new List<KeyValuePair<string, string[]>>(); Action<string, string[]> add = (wo, p) => l.Add(new KeyValuePair<string, string[]>(wo, p));
            foreach (var t in Json.Load<Dictionary<string, Tweak[]>>("tweaks.json").Values.SelectMany(x => x)) { add("Tweak " + t.id, t.name); add("Tweak " + t.id, t.text); }
            foreach (var w in Json.Load<Dictionary<string, Tool[]>>("tools.json").Values.SelectMany(x => x)) { add("tool " + w.id, w.name); add("tool " + w.id, w.text); add("tool " + w.id, w.button); }
            foreach (var p in Json.Load<Dictionary<string, string[][]>>("programs.json").Values.SelectMany(x => x)) { add("program " + p[0], new[] { p[1], p[1] }); add("program " + p[0], p.Skip(2).Take(2).ToArray()); }
            foreach (var q in DirectDownload.Sources.Where(x => x.Value.after != null)) add(q.Key, q.Value.after);
            foreach (var a in Json.Load<string[][]>("windows-apps.json")) { Is(a.Length == 5, "Windows app complete: " + a[0]); add("App " + a[0], new[] { a[1], a[2] }); add("App " + a[0], new[] { a[3], a[4] }); }
            var gr = Json.Load<Dictionary<string, string[]>>("groups.json"); foreach (var g in gr) add("group " + g.Key, g.Value);
            foreach (var x in l)
            {
                Is(x.Value != null && x.Value.Length == 2 && x.Value.All(s => !string.IsNullOrWhiteSpace(s)), "both languages: " + x.Key); if (x.Value == null || x.Value.Length != 2) continue;
                Is(!Wrong(x.Value[0], false), "English text without German: " + x.Key + ": " + x.Value[0]); Is(!Wrong(x.Value[1], true), "German text without English: " + x.Key + ": " + x.Value[1]);
            }
            var names = new[] { "programs.json", "tweaks.json", "tools.json", "profiles.json" }.SelectMany(d => Json.Load<Dictionary<string, object>>(d).Keys).Distinct().ToList();
            Is(names.All(gr.ContainsKey) && gr.Count == names.Count, "every group has a name: " + string.Join(", ", names.Except(gr.Keys).Concat(gr.Keys.Except(names))));
            // In the middle of commands and addresses: «englisch|deutsch»
            foreach (var d in new[] { "programs.json", "icons.json", "tweaks.json", "tools.json", "vendors.json", "direct.json", "Package.ps1" })
            {
                var r = Json.Resource(d); var m = Regex.Matches(r, "«([^«»|]+)\\|([^«»|]+)»").Cast<Match>().ToList();
                Is(m.Count == r.Count(c => c == '«') && m.Count == r.Count(c => c == '»'), "«english|german» complete in " + d);
                foreach (var x in m) Is(!Wrong(x.Groups[1].Value, false) && !Wrong(x.Groups[2].Value, true), "language in " + d + ": " + x.Value);
                foreach (Match x in Regex.Matches(r, "throw (\\\\\"|')(.)")) Is(x.Groups[2].Value == "«", "message in a command in both languages: " + d);
            }
        }

        // Every call of Localization.T, Total and UserError in the source code. Outside of them there must be no German text, only keys.
        static void SourceCode()
        {
            var o = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, @"..\src"); Is(Directory.Exists(o), "source code found"); if (!Directory.Exists(o)) return;
            var key = new HashSet<string>(new[] { "Türkis", "Grün", "Dunkel", "Übersicht", "Aufräumen", "Programme", "Deinstallieren", "Programm-Updates", "Windows-Apps", "Autostart", "Werkzeuge", "Verlauf", "Wiederherstellung", "Einstellungen", "Sicherung", "Deutsch", "aus", "an", "Rot", "--nach-update", "Windows installiert alle Updates wie vorgesehen." }); int calls = 0;
            foreach (var file in Directory.GetFiles(o, "*.cs").Concat(Directory.GetFiles(System.IO.Path.Combine(o, @"..\setup"), "*.cs")))
            {
                var q = File.ReadAllText(file); var n = System.IO.Path.GetFileName(file); var texts = new List<KeyValuePair<int, string>>(); var empty = new System.Text.StringBuilder(q);
                // Remember literals and replace them with spaces in the skeleton, comments too.
                foreach (Match m in Regex.Matches(q, "//[^\\n]*|@\"(?:[^\"]|\"\")*\"|\"(?:[^\"\\\\\\n]|\\\\.)*\"|'(?:[^'\\\\\\n]|\\\\.)+'", RegexOptions.Singleline))
                {
                    if (m.Value.Contains("\"") && m.Value[0] != '/' && m.Value[0] != '\'') texts.Add(new KeyValuePair<int, string>(m.Index, m.Value.TrimStart('@').Trim('"')));
                    for (int i = m.Index; i < m.Index + m.Length; i++) empty[i] = ' ';
                }
                var g = empty.ToString(); var inCall = new HashSet<int>();
                foreach (Match m in Regex.Matches(g, @"(Localization\.T|Localization\.Total|new UserError|new UnusableException|new ExitCodeException|(?<=[=w] )no)\("))
                {
                    int depth = 1, i = m.Index + m.Length, from = i; var parts = new List<int[]>();
                    for (; depth > 0; i++) { var c = g[i]; if (c == '(' || c == '[' || c == '{') depth++; else if (c == ')' || c == ']' || c == '}') { if (--depth == 0) parts.Add(new[] { from, i }); } else if (c == ',' && depth == 1) { parts.Add(new[] { from, i }); from = i + 1; } }
                    if (!texts.Any(x => x.Key > m.Index && x.Key < i)) continue; // Localization.T(pair), both texts are somewhere else
                    var number = m.Value.Contains("Total"); if (number || m.Value.Contains("ExitCodeException")) parts.RemoveAt(0); calls++; Is(parts.Count == (number ? 4 : 2), "two texts per call: " + n + " " + q.Substring(m.Index, Math.Min(80, q.Length - m.Index)));
                    for (int k = 0; k < parts.Count; k++)
                    {
                        var de = k >= parts.Count / 2; var t = texts.Where(x => x.Key >= parts[k][0] && x.Key < parts[k][1]).ToList(); foreach (var x in t) inCall.Add(x.Key);
                        Is(t.Count > 0 && t.Any(x => x.Value.Trim().Length > 0), "text not empty: " + n + " " + q.Substring(m.Index, Math.Min(80, q.Length - m.Index)));
                        foreach (var x in t) Is(!Wrong(x.Value, de), (de ? "German" : "English") + " text in its language: " + n + ": " + x.Value);
                    }
                }
                if (n != "Localization.cs") foreach (var x in texts.Where(x => !inCall.Contains(x.Key) && GermanOnly.IsMatch(x.Value) && !key.Contains(x.Value))) Is(Regex.IsMatch(x.Value, @"^(HK|\\)"), "text without translation: " + n + ": " + x.Value);
            }
            Is(calls > 250, "calls found: " + calls);
        }

        // Up to 0.7.0 there were three styles and two brightnesses. What is stored of them changes nothing any more. The windows stay invisible.
        static void OldStyle()
        {
            var real = MainWindow.Settings; MainWindow.Settings = B + @"\AlterStil"; var german = Localization.German;
            try { OldStyles("Registry"); } finally { MainWindow.Settings = real; Localization.German = german; }
        }
        static void OldStyles(string wo)
        {
            Func<MainWindow, string> look = f => string.Join("|", f.Resources.Keys.OfType<string>().OrderBy(k => k, StringComparer.Ordinal).Select(k => k + "=" + f.Resources[k]));
            ValueStore.Delete(MainWindow.Settings, "Stil"); ValueStore.Delete(MainWindow.Settings, "Helligkeit"); ValueStore.Write(MainWindow.Settings, "Akzent", "Blau"); var fresh = new MainWindow(); var expected = look(fresh); fresh.Close(); Is(expected.Contains("Zm=0,0,0,6") && expected.Contains("Font=Bahnschrift"), "appearance read, " + wo);
            foreach (var style in new[] { "win", "kompakt", "technik", "unbekannt", "" }) foreach (var light in new[] { "light", "dark" })
            {
                ValueStore.Write(MainWindow.Settings, "Stil", style); ValueStore.Write(MainWindow.Settings, "Helligkeit", light); var f = new MainWindow(); var what = "old style “" + style + "“, " + light + ", " + wo + ": ";
                Is(look(f) == expected, what + "same appearance, accent color stays"); f.Open("Einstellungen"); var everything = (FrameworkElement)f.Content; everything.Measure(new Size(1240, 800)); everything.Arrange(new Rect(0, 0, 1240, 800)); var choice = All<System.Windows.Controls.RadioButton>(everything).GroupBy(x => x.GroupName).ToDictionary(g => g.Key, g => g.Count());
                Is(string.Join(" ", choice.OrderBy(x => x.Key, StringComparer.Ordinal).Select(x => x.Key + x.Value)) == "accent5 language2 size8", what + "choice in the settings: " + string.Join(" ", choice.Select(x => x.Key + x.Value)));
                f.Place("Rot", true); Is(ValueStore.Read(MainWindow.Settings, "Akzent") == "Rot", what + "accent color stored"); f.Place("Blau", true); f.Close();
            }
        }

        static void LanguageChoice()
        {
            var real = MainWindow.Settings; MainWindow.Settings = B + @"\Sprache";
            try
            {
                Localization.German = true; Localization.Read(); Is(!Localization.German, "English is the default"); Is(!RegistryAccess.Exists(MainWindow.Settings), "reading creates nothing");
                RegistryAccess.Write(MainWindow.Settings, "Stil", "win", RegistryValueKind.String); Localization.German = true; Localization.Read(); Is(!Localization.German, "settings of an older version: English");
                Localization.German = true; Localization.Remember(); Localization.German = false; Localization.Read(); Is(Localization.German, "stored choice German"); Localization.German = false; Localization.Remember(); Localization.Read(); Is(!Localization.German, "stored choice English");
                RegistryAccess.Write(MainWindow.Settings, "Sprache", "xx", RegistryValueKind.String); Localization.German = true; Localization.Read(); Is(!Localization.German, "unknown choice: English");
            }
            finally { MainWindow.Settings = real; }
            var missing = new UserError("English", "Deutsch"); Localization.German = false; Is(missing.Message == "English" && Localization.Total(1, "a", "b", "c", "d") == "1 a" && Localization.Total(0, "a", "b", "c", "d") == "0 b", "English message and plural"); Is(Localization.Set("x «a b|c» y «d|e»") == "x a b y d", "parts in English");
            Is(MainWindow.Size(1610612736) == "1.5 GB" && MainWindow.Size(5242880) == "5 MB", "English size"); var tw = Json.Load<Dictionary<string, Tweak[]>>("tweaks.json"); Func<string> row = () => string.Join("|", LetterGroups.Groups(tw, t => t.Name)["Explorer"].Select(t => t.id)); var en = row(); Is(en == "startseite|auswahlkaesten|dieserpc|dateiendungen|versteckte|ordnertyp", "English order: " + en);
            Localization.German = true; Is(missing.Message == "Deutsch" && Localization.Total(1, "a", "b", "c", "d") == "1 c" && Localization.Total(2, "a", "b", "c", "d") == "2 d", "German message and plural"); Is(Localization.Set("x «a b|c» y «d|e»") == "x c y e" && Localization.Set(null) == null, "parts in German");
            Is(MainWindow.Size(1610612736) == "1,5 GB", "German size"); Is(row() == "auswahlkaesten|ordnertyp|dateiendungen|dieserpc|startseite|versteckte", "German order: " + row());
            foreach (var de in new[] { true, false }) { Localization.German = de; Is(Clock.Full(new DateTime(2026, 12, 5, 7, 8, 9)) == "05-12-2026 07:08:09" && Clock.Date(new DateTime(2026, 12, 5)) == "05-12-2026", "date the same in both languages"); }
        }

        static void Lists()
        {
            var pr = Json.Load<Dictionary<string, string[][]>>("programs.json"); var all = pr.Values.SelectMany(x => x).ToList();
            Is(string.Join("|", pr.Keys) == "Browser|Kommunikation|Launcher & Spiele|Medien|Werkzeuge|Entwicklung|Runtimes & Treiber", "categories");
            Is(string.Join("|", pr["Launcher & Spiele"].Where(p => AppEntry.Section(p) == "Games").Select(p => p[1])) == "Valorant|League of Legends|Roblox", "games separated");
            Is(all.Select(p => p[0]).Distinct().Count() == all.Count, "program identifiers unique");
            foreach (var p in all) Is(p.Length >= 4 && (DirectDownload.Is(p[0]) || GitHub.Is(p[0]) || Winget.Valid(p[0])), "program " + p[0]);
            var ic = Json.Load<Dictionary<string, string>>("icons.json"); Is(all.All(p => ic.ContainsKey(p[0])) && ic.Count == all.Count, "icon source for every program");
            Is(ic.Values.SelectMany(IconStore.Addresses).All(a => { Uri u; return Uri.TryCreate(a, UriKind.Absolute, out u) && u.Scheme == "https"; }), "Icon-Adressen");
            Is(IconStore.Decode(new byte[] { 1, 2, 3 }) == null && IconStore.Decode(new byte[0]) == null, "broken icon is skipped");
            var tw = Json.Load<Dictionary<string, Tweak[]>>("tweaks.json"); var t = tw.Values.SelectMany(x => x).ToList();
            Is(tw.ContainsKey("Windows Update"), "Windows Update modes"); Is(t.Select(x => x.id).Distinct().Count() == t.Count, "tweak identifiers unique");
            foreach (var x in t)
            {
                Is(x.restart == null || x.restart == "pc" || x.restart == "explorer", "restart " + x.id);
                Is((x.command == null) == (x.undo == null) && (x.command == null || x.check != null), "command reversible " + x.id);
                Is((x.reg ?? new string[0]).Length + (x.services ?? new string[0]).Length + (x.command == null ? 0 : 1) > 0, "does something " + x.id);
                foreach (var r in x.reg ?? new string[0]) { var e = RegEntry.Read(r); e.AsValue(e.Value); if (e.DefaultValue != null) e.AsValue(e.DefaultValue); Is(e.Value != e.DefaultValue && !e.FullPath.Contains("{CDM}") && !e.FullPath.Contains("{ADV}"), "Registry " + r); }
                foreach (var d in x.services ?? new string[0]) { var s = d.Split('|'); Is(s.Length == 3 && ServiceControl.Known(s[1]) && ServiceControl.Known(s[2]), "Dienst " + d); }
                TweakCore.Active(x); TweakCore.Preview(x, true); TweakCore.Preview(x, false);
            }
            var w = Json.Load<Dictionary<string, Tool[]>>("tools.json").Values.SelectMany(x => x).ToList();
            // Windows Server, for example on GitHub, has no System Restore.
            var server = (RegistryAccess.Read(@"HKLM\SOFTWARE\Microsoft\Windows NT\CurrentVersion", "InstallationType") as string) != "Client";
            Is(w.Select(x => x.id).Distinct().Count() == w.Count, "tool identifiers unique");
            foreach (var x in w)
            {
                Is((x.command == null) != (x.launch == null), "tool " + x.id);
                if (x.launch != null && x.launch.StartsWith("shell:")) Is(RegistryAccess.Exists(@"HKLM\SOFTWARE\Classes\CLSID\" + x.launch.Substring(x.launch.IndexOf('{'))), "Ordner " + x.launch);
                else if (x.launch != null && !(server && x.launch == "rstrui.exe")) Is(File.Exists(Runner.System32(x.launch)), "Datei " + x.launch);
            }
            var sk = string.Join(",", w.Select(x => x.command).Concat(t.Select(x => x.command)).Concat(t.Select(x => x.undo)).Where(x => x != null).Select(Localization.Set).Select(s => "'" + Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(s)) + "'"));
            Runner.PowerShell("foreach($s in " + sk + "){$f=$null;[void][Management.Automation.Language.Parser]::ParseInput([Text.Encoding]::UTF8.GetString([Convert]::FromBase64String($s)),[ref]$null,[ref]$f);if($f){throw $f[0].Message}}", null);
            foreach (var p in all.Where(x => AppEntry.Extra(x) != null)) Is(all.Any(x => x[0] == AppEntry.Extra(p)), "additional program for " + p[1]);
            var ap = Json.Load<string[][]>("windows-apps.json");
            foreach (var p in Json.Load<Dictionary<string, string[]>>("profiles.json").SelectMany(x => x.Value))
                Is(t.Any(x => "t:" + x.id == p) || all.Any(x => "p:" + x[0] == p) || ap.Any(x => "a:" + x[0] == p), "profile entry " + p);
            Is(Json.Load<Vendor[]>("vendors.json").All(h => { Uri u; return Uri.TryCreate(Localization.Set(h.url), UriKind.Absolute, out u) && u.Scheme == "https"; }), "Hersteller-Adressen");
        }

        // OneDrive and power plan with dummies: registry paths point to the test key, programs are functions in the script. None of it reaches Windows.
        static void Scripts()
        {
            var w = Json.Load<Dictionary<string, Tool[]>>("tools.json").Values.SelectMany(x => x).ToDictionary(x => x.id);
            foreach (var x in w.Values.Where(x => x.id.StartsWith("dns-") && x.id != "dns-auto"))
            {
                var ip = Regex.Matches(x.command, "'([0-9a-f.:]+)'").Cast<Match>().Select(m => System.Net.IPAddress.Parse(m.Groups[1].Value)).ToList();
                Is(ip.Distinct().Count() == 4 && ip.Take(2).All(a => a.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork) && ip.Skip(2).All(a => a.AddressFamily == System.Net.Sockets.AddressFamily.InterNetworkV6) && x.text.All(t => t.StartsWith(ip[0].ToString())), "two IPv4 and two IPv6 addresses " + x.id);
            }

            const string single = B + @"\HKCU\Microsoft\Windows\CurrentVersion\Uninstall\OneDriveSetup.exe", all = B + @"\HKLM\Microsoft\Windows\CurrentVersion\Uninstall\OneDriveSetup.exe", folder = B + @"\HKCU\Microsoft\Windows\CurrentVersion\Explorer\User Shell Folders", profiles = B + @"\HKLM\Microsoft\Windows NT\CurrentVersion\ProfileList";
            var temp = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "wut-onedrive-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(temp); var exe = System.IO.Path.Combine(temp, "OneDriveSetup.exe"); File.WriteAllText(exe, "");
            var run = System.IO.Path.Combine(temp, "lauf.txt"); Func<string, string, string> one = (signatur, gone) =>
            {
                var s = Localization.Set(w["onedrive"].command).Replace("HKCU:\\Software", "HKCU:\\Software\\" + root + "\\HKCU").Replace("HKLM:\\SOFTWARE", "HKCU:\\Software\\" + root + "\\HKLM").Replace("'HKLM:*'", "'*\\HKLM\\*'");
                Is(!s.Contains("HKLM:"), "sample stays in the test key");
                s = "$env:OneDrive = 'C:\\Probe\\Wolke'; $env:OneDriveConsumer = $env:OneDriveCommercial = $null\nfunction Start-Sleep {}\nfunction Get-AuthenticodeSignature { [pscustomobject]@{ Status = '" + signatur + "'; SignerCertificate = [pscustomobject]@{ Subject = 'CN=x, O=Microsoft Corporation, C=US' } } }\nfunction Start-Process { param($FilePath, $ArgumentList, [switch]$PassThru) [IO.File]::WriteAllText('" + run + "', \"PROBE $ArgumentList\"); " + gone + "; $o = [pscustomobject]@{}; $o | Add-Member ScriptMethod WaitForExit { param($ms) $true }; $o }\n" + s;
                File.Delete(run); string off; try { off = Runner.PowerShell(s, null); } catch (InvalidOperationException x) { off = "ERROR " + x.Message; }
                return File.Exists(run) ? File.ReadAllText(run) + " " + off : off; // Whether the uninstaller would have been started comes first.
            };
            const string delete = "Remove-Item $e";
            try
            {
                RegistryAccess.Write(folder, "Desktop", @"C:\Probe\Desktop", RegistryValueKind.ExpandString); RegistryAccess.Write(profiles + @"\S-1-5-21-1", "ProfileImagePath", System.IO.Path.Combine(temp, "anderes"), RegistryValueKind.ExpandString);
                Is(one("Valid", delete).Contains(T("is not installed", "ist nicht installiert")), "OneDrive is missing");
                RegistryAccess.Write(single, "UninstallString", "\"" + exe + "\"  /uninstall ", RegistryValueKind.String);
                foreach (var p in new[] { @"C:\Probe\Wolke\Desktop", @"C:\Probe\OneDrive\Desktop", @"C:\Probe\OneDrive - Firma\Desktop", @"C:\Probe\Wolke" })
                {
                    RegistryAccess.Write(folder, "Desktop", p, RegistryValueKind.ExpandString); var r = one("Valid", delete); Is(r.Contains(p) && r.StartsWith("ERROR") && !r.Contains("PROBE") && RegistryAccess.Exists(single), "redirected folder stops it: " + p + ": " + r);
                }
                RegistryAccess.Write(folder, "Desktop", @"C:\Probe\Wolke7\Desktop", RegistryValueKind.ExpandString);
                var f = one("NotSigned", delete); Is(f.Contains(T("signature", "Signatur")) && !f.Contains("PROBE"), "not started without a signature: " + f);
                f = one("Valid", ""); Is(f.Contains("PROBE") && f.Contains(T("could not be removed", "ließ sich nicht entfernen")), "failure is reported: " + f);
                f = one("Valid", delete); Is(f.Trim() == "PROBE /uninstall" && !RegistryAccess.Exists(single), "OneDrive for one user: " + f);
                RegistryAccess.Write(all, "UninstallString", "\"" + exe + "\"  /uninstall  /allusers ", RegistryValueKind.String); Directory.CreateDirectory(System.IO.Path.Combine(temp, @"anderes\OneDrive\Dokumente"));
                f = one("Valid", delete); Is(f.StartsWith("ERROR") && !f.Contains("PROBE") && RegistryAccess.Exists(all), "files of another account stop it: " + f);
                Directory.Delete(System.IO.Path.Combine(temp, @"anderes\OneDrive\Dokumente")); f = one("Valid", delete); Is(f.Trim() == "PROBE /uninstall /allusers" && !RegistryAccess.Exists(all), "OneDrive for all users: " + f);
            }
            finally { Directory.Delete(temp, true); }

            const string on = "381b4222-f694-41f0-9685-ff5bb260df2e", ult = "e9a42b02-d5df-448d-aa00-03f14749eb61", own = "b5fe4c79-ec92-4e6d-9d57-5fcaf8e50879";
            // Returns "active plan|existing plans" after the script, before it a possible message.
            Func<string, string, string, bool, string> plan = (id, active, present, gate) =>
            {
                var s = "$global:present = [Collections.ArrayList]@('" + present.Replace(",", "','") + "'); $global:active = '" + active + "'\nfunction powercfg.exe {\n  $global:LASTEXITCODE = 0\n  switch ($args[0]) {\n    '/list' { $present }\n    '/getactivescheme' { \"GUID: $active (x)\" }\n    '/duplicatescheme' { [void]$present.Add($args[2]) }\n    '/setactive' { if ($present -contains $args[1] -and -not ($" + (gate ? "true" : "false") + " -and $args[1] -ne '" + on + "')) { $global:active = $args[1] } else { $global:LASTEXITCODE = 1 } }\n    '/delete' { if ($active -eq $args[1]) { $global:LASTEXITCODE = 1 } else { $present.Remove($args[1]) } }\n    default { throw 'unbekannt' }\n  }\n}\nif ((Get-Command powercfg.exe).CommandType -ne 'Function') { throw 'Attrappe fehlt' }\ntry {\n" + Localization.Set(w[id].command) + "\n} catch { Write-Output ('ERROR ' + $_.Exception.Message) }\nWrite-Output (\"END $active|\" + ($present -join ','))";
                return Runner.PowerShell(s, null);
            };
            Is(plan("ultimativ", on, on, false).Contains("END " + own + "|" + on + "," + own), "plan created and active"); Is(plan("ultimativ", on, on + "," + own, false).Contains("END " + own + "|" + on + "," + own), "plan not twice");
            Is(plan("ultimativ", on, on + "," + ult, false).Contains("END " + ult + "|" + on + "," + ult), "existing plan of Windows"); var z = plan("ultimativ", on, on, true); Is(z.Contains("ERROR " + T("Windows does not allow", "Windows lässt")) && z.TrimEnd().EndsWith("END " + on + "|" + on), "not allowed: everything as before: " + z);
            Is(plan("ultimativweg", own, on + "," + own, false).TrimEnd().EndsWith("END " + on + "|" + on), "plan removed"); Is(plan("ultimativweg", ult, on + "," + ult, false).TrimEnd().EndsWith("END " + on + "|" + on + "," + ult), "plan of Windows stays"); Is(plan("ultimativweg", "probe", on + ",probe", false).TrimEnd().EndsWith("END probe|" + on + ",probe"), "other plan stays active");

            // Every new registry tweak once there and back, redirected to the test key.
            foreach (var t in Json.Load<Dictionary<string, Tweak[]>>("tweaks.json").Values.SelectMany(x => x).Where(x => new[] { "startseite", "ordnertyp", "akkuprozent", "benachrichtigungen", "numlock", "spielmodus", "speicheroptimierung", "wpbt" }.Contains(x.id)))
            {
                var sample = new Tweak { id = t.id, name = t.name, text = t.text, reg = t.reg.Select(r => { var e = RegEntry.Read(r); return B + @"\Tweaks\" + e.FullPath + "|" + e.Name + "|" + e.Value + "|" + e.DefaultValue + (e.Text ? "|s" : ""); }).ToArray() };
                Is(!TweakCore.Active(sample), "off before " + t.id); TweakCore.Enable(sample); Is(TweakCore.Active(sample), "switched on " + t.id); TweakCore.Disable(sample); Is(!TweakCore.Active(sample) && !RegistryAccess.Exists(B + @"\Tweaks"), "traces gone " + t.id);
                var initial = RegEntry.Read(sample.reg[0]); RegistryAccess.Write(initial.FullPath, initial.Name, initial.Text ? (object)"77" : 77, initial.Text ? RegistryValueKind.String : RegistryValueKind.DWord); TweakCore.Enable(sample); TweakCore.Disable(sample);
                Is(RegistryAccess.ToText(RegistryAccess.Read(initial.FullPath, initial.Name)) == "77", "own value back " + t.id); Registry.CurrentUser.DeleteSubKeyTree(@"Software\" + root + @"\Tweaks", false);
            }
        }

        static void Undo()
        {
            var t = new Tweak { id = "probe", name = Pair("Probe"), reg = new[] { B + @"\Da|Zahl|1|0", B + @"\Da|Fehlt|1|", B + @"\Neu\Tief|Text|abc||s", B + @"\Neu\Tief||||s" } };
            RegistryAccess.Write(B + @"\Da", "Zahl", 7, RegistryValueKind.DWord);
            Is(!TweakCore.Active(t), "off before"); TweakCore.Enable(t);
            Is(TweakCore.Active(t) && BackupStore.Fetch("probe") != null, "on afterwards"); Is(TweakCore.Preview(t, false).Contains("1 → 7"), "preview states the backed-up value");
            TweakCore.Enable(t); TweakCore.Disable(t); // switching on twice must not overwrite the backup
            Is((int)RegistryAccess.Read(B + @"\Da", "Zahl") == 7, "old value back, not the Windows default");
            Is(RegistryAccess.Read(B + @"\Da", "Fehlt") == null, "new value removed"); Is(!RegistryAccess.Exists(B + @"\Neu"), "new keys removed"); Is(RegistryAccess.Exists(B + @"\Da"), "old key stays"); Is(BackupStore.Fetch("probe") == null, "backup used up");

            RegistryAccess.Write(B + @"\Neu\Tief", "Fremd", "x", RegistryValueKind.String); TweakCore.Enable(t); TweakCore.Disable(t);
            Is((string)RegistryAccess.Read(B + @"\Neu\Tief", "Fremd") == "x", "foreign values stay");
            TweakCore.Enable(t); BackupStore.Delete("probe"); TweakCore.Disable(t); Is((int)RegistryAccess.Read(B + @"\Da", "Zahl") == 0, "the default applies without a backup");

            foreach (var x in new Dictionary<RegistryValueKind, object> { { RegistryValueKind.DWord, -1 }, { RegistryValueKind.QWord, -5L }, { RegistryValueKind.Binary, new byte[] { 0, 255 } }, { RegistryValueKind.MultiString, new[] { "a", "b" } }, { RegistryValueKind.ExpandString, "%TEMP%\\x" }, { RegistryValueKind.String, "" } })
            {
                RegistryAccess.Write(B + @"\Art", "W", x.Value, x.Key); var e = new Tweak { id = "art", name = Pair("Art"), reg = new[] { B + @"\Art|W|1|" } };
                TweakCore.Enable(e); TweakCore.Disable(e);
                using (var k = Registry.CurrentUser.OpenSubKey(@"Software\WUT-Test\Art")) Is(k.GetValueKind("W") == x.Key && RegistryAccess.ToText(k.GetValue("W", null, RegistryValueOptions.DoNotExpandEnvironmentNames)) == RegistryAccess.ToText(x.Value), "type stays " + x.Key);
            }
            var corrupt = new Tweak { id = "kaputt", name = Pair("Kaputt"), reg = new[] { B + @"\Da|Zahl|1|0" }, command = "throw 'Absicht'", undo = "1" };
            RegistryAccess.Write(B + @"\Da", "Zahl", 7, RegistryValueKind.DWord); string m = null;
            try { TweakCore.Enable(corrupt); } catch (InvalidOperationException x) { m = x.Message; }
            Is(m == "Absicht" && (int)RegistryAccess.Read(B + @"\Da", "Zahl") == 7, "error resets: " + m);
            BackupStore.Note("a", "b", null); BackupStore.Note("c", "d", "t:x"); var v = BackupStore.History(); Is(v.Count == 2 && v[0].Name == "c" && Regex.IsMatch(v[0].Zeit, @"^\d\d-\d\d-\d{4} \d\d:\d\d:\d\d$"), "history and date format");
        }

        static void SmallThings()
        {
            var l = Winget.ReadTable("Name            ID              Version  Verfügbar\n------------------------------------------------\nMein Programm   Firma.Programm  < 1.0    2.0\nKurz            A.B             1        2\n2 Aktualisierungen verfügbar.\n");
            Func<string, string> lines = k => string.Join("|", Winget.ReadTable(k + "\n------------------------------------------------\nMein Programm   Firma.Programm  < 1.0       2.0        winget\n").Select(u => u.Name + "," + u.Id + "," + u.Old + "," + u.New));
            foreach (var k in new[] { "Name            Id              Version     Available  Source", "Name            ID              Version     Verfügbar  Quelle", "Nom             ID              Version     Disponible Source", "名前            ID              バージョン  利用可能   ソース" }) Is(lines(k) == "Mein Programm,Firma.Programm,< 1.0,2.0", "WinGet table in every Windows language: " + lines(k));
            Is(l.Count == 2 && l[0].Id == "Firma.Programm" && l[0].Old == "< 1.0" && l[0].New == "2.0" && l[1].Name == "Kurz", "update table");
            Is(Winget.ReadExport("{\"Sources\":[{\"Packages\":[{\"PackageIdentifier\":\"A.B\"}]}]}").Contains("a.b"), "Export");
            Is(!Winget.Valid("a b") && !Winget.Valid("--x") && !Winget.Valid("a\"b") && Winget.Valid("Notepad++.Notepad++"), "identifiers checked");
            Is(Startup.IsOn(null) && Startup.IsOn(Startup.Value(true)) && !Startup.IsOn(Startup.Value(false)) && Startup.Value(false).Length == 12, "startup storage");
            Is(Hardware.NvidiaVersion("32.0.15.9144") == "591.44", "NVIDIA version");
            var id = "github:A/B#^x-setup\\.exe$"; Func<string, string, string> gh = (url, dig) => { try { return GitHub.Choose(new GitHub.Release { assets = new[] { new GitHub.Asset { name = "x-setup.exe", browser_download_url = url, digest = dig } } }, id).name; } catch (InvalidOperationException) { return null; } };
            var ok = "sha256:" + new string('a', 64); Is(gh("https://github.com/A/B/x", ok) != null && gh("https://github.com/A/Bx/x", ok) == null && gh("https://github.com/A/B/x", null) == null, "GitHub installer only with checksum and correct address");
            Is(SelfUpdate.ReadVersion("v1.2.10") > SelfUpdate.ReadVersion("1.2.9") && SelfUpdate.ReadVersion("neu") == null && SelfUpdate.ReadVersion("v1.2.3-beta") == null, "compare versions");
            var time = RestorePoints.ReadTime("20261224232300.000000-000"); Is(time.ToUniversalTime() == new DateTime(2026, 12, 24, 23, 23, 0), "time of the restore points");
            var g = new Device { Model = "B650 X" }; Hardware.Link(g, "ASUSTeK COMPUTER INC.", Json.Load<Vendor[]>("vendors.json")); Is(g.Vendor == "ASUS" && g.Url.EndsWith("B650%20X"), "vendor link");
            var s = Runner.PowerShell("Write-Output 'äöü→'", null); Is(s.Trim() == "äöü→", "umlauts from PowerShell: " + s);
        }

        [System.Runtime.InteropServices.DllImport("advapi32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
        static extern int RegSetValueExW(Microsoft.Win32.SafeHandles.SafeRegistryHandle k, string name, int free, int kind, byte[] data, int length);
        [System.Runtime.InteropServices.DllImport("advapi32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
        static extern int RegQueryValueExW(Microsoft.Win32.SafeHandles.SafeRegistryHandle k, string name, IntPtr free, out int kind, byte[] data, ref int length);
        // Everything under a sample key: subkeys, names, type numbers and raw bytes.
        static string Content(string path)
        {
            string remainder; using (var w = RegistryAccess.Root(path, out remainder)) using (var k = w.OpenSubKey(remainder)) return k == null ? null : Content(k, "");
        }
        static string Content(RegistryKey k, string wo)
        {
            var z = "[" + wo + "]\n";
            foreach (var n in k.GetValueNames().OrderBy(x => x, StringComparer.Ordinal)) { int kind, l = 70000; var d = new byte[l]; Is(RegQueryValueExW(k.Handle, n, IntPtr.Zero, out kind, d, ref l) == 0, "value readable " + n); z += n + "|" + kind + "|" + Convert.ToBase64String(d, 0, l) + "\n"; }
            foreach (var n in k.GetSubKeyNames().OrderBy(x => x, StringComparer.Ordinal)) using (var u = k.OpenSubKey(n)) z += Content(u, wo + "\\" + n);
            return z;
        }

        // Move from the former name. Only in sample keys, the real places do not occur here.
        static void MigrationTest()
        {
            const string old = B + @"\Umzug\Alt", fresh = B + @"\Umzug\Neu", marker = fresh + Migration.Marker;
            Is(Migration.Location(fresh, old) == fresh && !RegistryAccess.Exists(fresh) && !RegistryAccess.Exists(marker), "nothing old: nothing created");

            RegistryAccess.Write(old, "Stil", "kompakt", RegistryValueKind.String); RegistryAccess.Write(old, "", "Standardwert", RegistryValueKind.String); RegistryAccess.Write(old, "Leer", "", RegistryValueKind.String);
            RegistryAccess.Write(old + @"\Sicherung\S-1-5-21-1", "tweak", "{\"Zeit\":\"ä→\"}", RegistryValueKind.String); RegistryAccess.Write(old + @"\Sicherung\S-1-5-21-2", "Lang", new string('x', 30000), RegistryValueKind.String);
            RegistryAccess.Write(old + @"\Arten", "DWord", -1, RegistryValueKind.DWord); RegistryAccess.Write(old + @"\Arten", "QWord", -5L, RegistryValueKind.QWord); RegistryAccess.Write(old + @"\Arten", "Binary", new byte[] { 0, 255 }, RegistryValueKind.Binary);
            RegistryAccess.Write(old + @"\Arten", "Multi", new[] { "a", "b" }, RegistryValueKind.MultiString); RegistryAccess.Write(old + @"\Arten", "Expand", "%TEMP%\\x", RegistryValueKind.ExpandString); RegistryAccess.Write(old + @"\Arten", "None", new byte[] { 1, 2 }, RegistryValueKind.None);
            using (var k = Registry.CurrentUser.OpenSubKey(old.Substring(5) + @"\Arten", true)) Is(RegSetValueExW(k.Handle, "BigEndian", 0, 5, new byte[] { 0, 0, 0, 7 }, 4) == 0 && RegSetValueExW(k.Handle, "OhneEnde", 0, 1, new byte[] { 65, 0 }, 2) == 0, "rare values created");
            using (Registry.CurrentUser.CreateSubKey(old.Substring(5) + @"\Leerer")) { }
            var expected = Content(old); Is(expected.Contains("BigEndian|5|") && expected.Contains(@"[\Leerer]"), "sample complete");

            // Stop before every single change, as in a crash: nothing is cleaned up. The half state never counts, the next start completes it.
            Action gone = () => { using (var k = Registry.CurrentUser.OpenSubKey(@"Software\WUT-Test\Umzug", true)) { k.DeleteSubKeyTree("Neu", false); k.DeleteSubKeyTree("Neu" + Migration.Marker, false); } };
            int steps = 0, place = 0; var real = Migration.beforeStep;
            try
            {
                Migration.beforeStep = () => steps++; Is(Migration.Location(fresh, old) == fresh && Content(fresh) == expected && !RegistryAccess.Exists(marker), "completely taken over, all types the same"); Is(steps >= 18, "steps: " + steps);
                for (int i = 1; i <= steps; i++)
                {
                    gone(); place = 0; Migration.beforeStep = () => { if (++place == i) throw new InvalidOperationException("Absichtlicher Abbruch."); };
                    Is(Migration.Location(fresh, old) == old && place == i && Content(old) == expected, "stop " + i + ": the old place applies");
                    Is(RegistryAccess.Exists(marker) || !RegistryAccess.Exists(fresh), "stop " + i + ": never half a key without a marker");
                    // The second attempt stops in the same place, only the third runs through.
                    place = 0; Is(Migration.Location(fresh, old) == old, "stop " + i + ": the old place the second time too");
                    Migration.beforeStep = real; Is(Migration.Location(fresh, old) == fresh && Content(fresh) == expected && !RegistryAccess.Exists(marker) && Content(old) == expected, "stop " + i + ": complete afterwards");
                }
            }
            finally { Migration.beforeStep = real; }

            // Remains and changes between stopping and the next start.
            gone(); RegistryAccess.Write(marker, "x", 1, RegistryValueKind.DWord); RegistryAccess.Write(fresh, "Stil", "halb", RegistryValueKind.String); RegistryAccess.Write(fresh + @"\Rest", "x", 1, RegistryValueKind.DWord);
            RegistryAccess.Write(old, "Dazu", "später", RegistryValueKind.String); expected = Content(old); Is(Migration.Location(fresh, old) == fresh && Content(fresh) == expected && !RegistryAccess.Exists(marker), "remains do not come along, new values from the old place do");
            // Marker there, old key missing: the half is neither used nor deleted.
            const string missing = B + @"\Umzug\Fehlt", without = B + @"\Umzug\Ohne"; RegistryAccess.Write(without, "x", 1, RegistryValueKind.DWord); RegistryAccess.Write(without + Migration.Marker, "x", 1, RegistryValueKind.DWord); var remainder = Content(without);
            Is(Migration.Location(without, missing) == missing && Content(without) == remainder && !RegistryAccess.Exists(missing), "half and nothing old: the half is not used");
            // Values with the name of the marker are ordinary values.
            const string same = B + @"\Umzug\Gleich"; RegistryAccess.Write(old, Migration.Marker, "fremd", RegistryValueKind.String); expected = Content(old); Is(Migration.Location(same, old) == same && Content(same) == expected && Migration.Location(same, missing) == same, "foreign value with the name of the marker does not matter");

            // From now on the new place alone counts.
            RegistryAccess.Write(fresh, "Stil", "win", RegistryValueKind.String); RegistryAccess.DeleteValue(fresh, "Leer"); RegistryAccess.Write(old, "Stil", "technik", RegistryValueKind.String); var state = Content(fresh);
            Is(Migration.Location(fresh, old) == fresh && Content(fresh) == state && !RegistryAccess.Exists(marker), "newer data not overwritten"); bool no;
            const string standalone = B + @"\Umzug\Einzeln"; RegistryAccess.Write(standalone, "x", 1, RegistryValueKind.DWord); state = Content(standalone); Is(Migration.Location(standalone, missing) == standalone && Content(standalone) == state, "only new things there: stay");

            // Failure: the name of the marker is too long for the registry. Then the old place applies until it works.
            var lengthy = B + @"\Umzug\" + new string('n', 252); expected = Content(old); Is(Migration.Location(lengthy, old) == old && !RegistryAccess.Exists(lengthy) && Content(old) == expected, "failed: continues with the old place");

            // Backup from the old version: after the move, undo brings back the original value.
            var baseDir = BackupStore.BaseDir; var t = new Tweak { id = "umzug", name = Pair("Umzug"), reg = new[] { B + @"\Umzug\Ziel|Zahl|1|0" } }; RegistryAccess.Write(B + @"\Umzug\Ziel", "Zahl", 7, RegistryValueKind.DWord);
            try { BackupStore.BaseDir = B + @"\Umzug\AltBasis"; TweakCore.Enable(t); BackupStore.Note("Umzug", "Probe", "t:umzug"); BackupStore.BaseDir = Migration.Location(B + @"\Umzug\NeuBasis", BackupStore.BaseDir); Is(BackupStore.BaseDir.EndsWith("NeuBasis") && BackupStore.History().Count == 1, "history taken over"); TweakCore.Disable(t); Is((int)RegistryAccess.Read(B + @"\Umzug\Ziel", "Zahl") == 7, "undo after the move"); }
            finally { BackupStore.BaseDir = baseDir; }

            Is(Project.Own("Win Utility Tools") && Project.Own("windows utility tools 0.3.1") && !Project.Own("Windows Terminal"), "own program under both names");
            foreach (var p in new[] { "\"programm\":\"Windows Utility Tools\",", "\"programm\":\"Win Utility Tools\",", "" }) Is(MainWindow.ReadSelection("{" + p + "\"version\":1,\"auswahl\":[\"t:a\",\"p:b\"]}").SequenceEqual(new[] { "t:a", "p:b" }), "selection file read: " + p);
            no = false; try { MainWindow.ReadSelection("{\"programm\":\"Win Utility Tools\"}"); } catch (InvalidDataException) { no = true; } Is(no, "file without a selection rejected");

            // The names here are invented so that a running real version is not disturbed.
            Is(InstanceLock.Names.SequenceEqual(new[] { @"Local\WindowsUtilityTools", @"Local\WinUtilityTools" }), "lock holds both names");
            var g = Guid.NewGuid().ToString("N"); var names = new[] { @"Local\WUT-Test-alt-" + g, @"Local\WUT-Test-neu-" + g }; bool free;
            using (new System.Threading.Mutex(true, names[0], out free)) Is(InstanceLock.Take(names, 0) == null, "old version is running: the new one does not start");
            using (new System.Threading.Mutex(true, names[1], out free)) Is(InstanceLock.Take(names, 0) == null, "new version is running: a second one does not start");
            using (var a = InstanceLock.Take(names, 0)) { Is(a != null, "free again after exiting"); using (new System.Threading.Mutex(true, names[0], out free)) Is(!free, "old version sees the running new one"); }
            var ready = new System.Threading.ManualResetEvent(false); var thread = new System.Threading.Thread(() => { var x = InstanceLock.Take(names, 0); ready.Set(); System.Threading.Thread.Sleep(400); GC.KeepAlive(x); }); thread.Start(); ready.WaitOne();
            using (var a = InstanceLock.Take(names, 5000)) Is(a != null, "after an update it waits for the end of the old one"); thread.Join();
        }

        static void Sorting()
        {
            Func<string, string> s = x => string.Join("|", x.Split('|').OrderBy(y => y, LetterGroups.Rule));
            Is(s("Zoom|ähnlich|Birne|apfel|Öl|Orange|Ofen|zebra") == "ähnlich|apfel|Birne|Ofen|Öl|Orange|zebra|Zoom", "A to Z with umlauts: " + s("Zoom|ähnlich|Birne|apfel|Öl|Orange|Ofen|zebra"));
            Is(s("Teil 10|teil 9|Teil 2|7-Zip") == "7-Zip|Teil 2|teil 9|Teil 10", "numbers count as a number"); Is(LetterGroups.Rule.Compare("STEAM", "steam") == 0 && LetterGroups.Rule.Compare(null, "a") < 0, "upper and lower case the same");
            var raw = Json.Load<Dictionary<string, string[][]>>("programs.json"); var pr = LetterGroups.Programs(raw);
            Is(pr.Keys.SequenceEqual(raw.Keys) && pr.All(g => g.Value.Length == raw[g.Key].Length), "categories stay in their order");
            foreach (var g in pr)
            {
                foreach (var t in g.Value.GroupBy(AppEntry.Section)) Is(Ascending(t.Select(p => p[1])), "programs sorted: " + g.Key + " " + t.Key);
                Is(g.Value.SkipWhile(p => AppEntry.Section(p) == null).All(p => AppEntry.Section(p) != null), "sections stay at the end: " + g.Key);
            }
            var tr = Json.Load<Dictionary<string, Tweak[]>>("tweaks.json"); var tw = LetterGroups.Groups(tr, t => t.Name, "Windows Update");
            Is(tw.Keys.SequenceEqual(tr.Keys) && tw.Where(g => g.Key != "Windows Update").All(g => Ascending(g.Value.Select(t => t.Name))), "tweaks sorted"); Is(tw["Windows Update"].SequenceEqual(tr["Windows Update"]), "Windows Update modes unchanged");
            Is(Ascending(Startup.Read().Select(a => a.Name)), "startup sorted");
        }
        static bool Ascending(IEnumerable<string> l) { var a = l.ToList(); return Enumerable.Range(1, Math.Max(0, a.Count - 1)).All(i => LetterGroups.Rule.Compare(a[i - 1], a[i]) <= 0); }

        static void Uninstall()
        {
            {
                // Fresh Windows: WinGet only answers after a moment.
                Func<int, string> patience = ready =>
                {
                    int n = 0; var ab = new List<string>();
                    try { Winget.Patient(() => { n++; ab.Add("ruf"); return new RunResult { Code = n >= ready ? 0 : 5, Text = "Data required by the source is missing" }; }, result => result.Code == 0, () => ab.Add("neu"), ms => ab.Add(ms.ToString())); }
                    catch (InvalidOperationException failed) { ab.Add(failed.Message); }
                    return string.Join(" ", ab);
                };
                Is(patience(1) == "ruf", "WinGet is ready right away: no waiting");
                Is(patience(2) == "ruf neu 2000 ruf" && patience(4) == "ruf neu 2000 ruf 5000 ruf 10000 ruf", "WinGet needs a moment");
                Is(patience(9).StartsWith("ruf neu 2000 ruf 5000 ruf 10000 ruf Data required by the source is missing (") && patience(9).Contains("0x00000005"), "WinGet stays silent: the real error");
            }
            {
                // WinGet offers an update but does not find the program by its package identifier (Opera GX).
                var og = new AppUpdate { Id = "Opera.OperaGX", Name = "Opera GX Stable 1.0", Old = "1.0", New = "1.1" }; const string ogArp = @"ARP\User\X64\Opera GX 1.0";
                Func<string, string> table = id => "Name                 Id             Version  Available\n---------------------------------------------------\nOpera GX Stable 1.0  " + id.PadRight(15) + "1.0      1.1\n";
                Func<string, int, int, string, string[], string> sample = (reported, first, next2, arp, names) =>
                {
                    var calls = new List<string>(); var end = "ok";
                    try
                    {
                        Winget.Update(og, null, (invoke, qu, za) => { calls.Add(invoke + "@" + qu); return invoke.StartsWith("list") ? new RunResult { Code = 0, Text = table(reported) } : new RunResult { Code = invoke.Contains("ARP") ? next2 : first, Text = "No installed package found." }; },
                            () => names.Select(n => new ArpEntry { Arp = arp, Name = n }).ToList());
                    }
                    catch (InvalidOperationException) { end = "Fehler"; }
                    return end + " " + string.Join("|", calls);
                };
                var input = new[] { "Opera GX Stable 1.0", "Anderes" }; const string begin = "upgrade --accept-package-agreements --id ", initial = begin + "Opera.OperaGX --exact --silent@winget", list = "|list --id \"" + ogArp + "\" --exact@winget", then = "|" + begin + "\"" + ogArp + "\" --exact --silent@winget";
                Is(sample("Opera.OperaGX", 0, 0, ogArp, input) == "ok " + initial, "update through the package identifier as before");
                Is(sample("Opera.OperaGX", Winget.NotFound, 0, ogArp, input) == "ok " + initial + list + then, "not found: update through its own entry");
                Is(sample("Opera.OperaGX", Winget.NotFound, 5, ogArp, input) == "Fehler " + initial + list + then, "if that fails too, the error comes");
                Is(sample("Fremd.Paket", Winget.NotFound, 0, ogArp, input) == "Fehler " + initial + list, "other package: no update");
                Is(sample("Opera.OperaGX", Winget.NotFound, 0, ogArp, new[] { input[0], input[0] }) == "Fehler " + initial && sample("Opera.OperaGX", Winget.NotFound, 0, ogArp, new[] { "Anderes" }) == "Fehler " + initial, "not unique or not there: no update");
                Is(sample("Opera.OperaGX", Winget.NotFound, 0, ogArp + "\" & x", input) == "Fehler " + initial, "unsafe key name: no update");
                Is(sample("Opera.OperaGX", 7, 0, ogArp, input) == "Fehler " + initial, "other error: no second attempt");
            }
            Is(Winget.RemoveCommand(@"ARP\Machine\X64\Probe App 10") == "uninstall --id \"ARP\\Machine\\X64\\Probe App 10\" --exact --silent", "command for removing");
            foreach (var g in new[] { @"ARP\Machine\X86\{0E3BB569-69D6-4C34-BFF9-C2F81DB5E5F0}", @"ARP\User\X64\Probe: Teil 1 (x64)_is1", @"ARP\Machine\X64\Notepad++", @"ARP\Machine\X64\Büro - de-de" }) Is(Winget.ArpValid(g), "valid: " + g);
            foreach (var g in new[] { "", "Probe", @"ARP\Machine\X64\", @"ARP\Machine\X64\a\b", @"ARP\Machine\X64\a"" --all ""b", "ARP\\Machine\\X64\\a\n", "ARP\\Machine\\X64\\a\0b", @"ARP\Machine\X64\-a", @"ARP\Machine\X64\%PATH%", @"ARP\Machine\X64\a|b", @"ARP\Andere\X64\a", "x" + @"ARP\Machine\X64\a", @"ARP\Machine\X64\" + new string('a', 300) })
            {
                bool no = false; try { Winget.RemoveCommand(g); } catch (ArgumentException) { no = true; } Is(no && !Winget.ArpValid(g), "rejected: " + g);
            }
            Is(InstalledApps.Packed("{12345678-9ABC-DEF0-1234-56789ABCDEF0}") == "87654321CBA90FED21436587A9CBED0F" && InstalledApps.Packed("Probe") == null, "product number packed");

            // Reads entries from the test branch, not from the real uninstall keys.
            Action<string, string, object> apply = (k, n, w) => RegistryAccess.Write(B + @"\Arp\" + k, n, w, w is int ? RegistryValueKind.DWord : RegistryValueKind.String);
            foreach (var k in new[] { "a", "b", "c", "d", "e", "f", "g", "h", "i", "j" }) { apply(k, "DisplayName", "Probe " + k); apply(k, "UninstallString", "x.exe"); }
            apply("a", "DisplayIcon", "\"C:\\P\\a.exe\",0"); apply("a", "DisplayVersion", "1.0"); apply("b", "SystemComponent", 1); apply("c", "ParentKeyName", "a"); apply("d", "DisplayName", " ");
            apply("e", "DisplayName", "Doppelt"); apply("e", "WindowsInstaller", 1); apply("f", "DisplayName", "DOPPELT"); apply("g", "DisplayName", "Win Utility Tools"); apply("j", "DisplayName", "Windows Utility Tools 0.3.1"); apply("h", "NoRemove", 1); apply("i", "UninstallString", "");
            var l = new List<ArpEntry>(); foreach (var k in "abcdefghij") using (var u = Registry.CurrentUser.OpenSubKey(@"Software\WUT-Test\Arp\" + k)) l.Add(InstalledApps.Read(u, @"ARP\User\X64\" + k));
            var r = InstalledApps.List(l); Is(string.Join("|", r.Select(p => p.Name)) == "DOPPELT|Probe a|Probe h|Probe i", "selection of the entries: " + string.Join("|", r.Select(p => p.Name)));
            Is(string.Join("|", r[0].Arp) == @"ARP\User\X64\f|ARP\User\X64\e" && !r[0].Pinned, "duplicates combined, package first"); Is(r[1].Version == "1.0" && r[1].Icon == @"C:\P\a.exe" && !r[1].Pinned, "version and icon"); Is(r[2].Pinned && r[3].Pinned, "non-removable ones detected");
            // Two programs with the same name: each is only addressed through its own key, never through a package identifier.
            var two = InstalledApps.List(new[] { new ArpEntry { Arp = @"ARP\Machine\X64\{A}_is1", Name = "Probe Hub", Version = "1.0", Vendor = "Firma A" }, new ArpEntry { Arp = @"ARP\Machine\X64\{B}_is1", Name = "Probe Hub", Version = "1.0", Vendor = "Firma B" } });
            Is(two.Count == 2 && two.All(p => p.Arp.Length == 1) && two[0].K != two[1].K, "same name, other vendor stays separate");
            Is(Winget.RemoveCommand(two[0].Arp[0]).Contains(@"""ARP\Machine\X64\{A}_is1""") && !Winget.RemoveCommand(two[0].Arp[0]).Contains("{B}"), "command only hits its own entry");
            foreach (var g in new[] { "Firma.ProbeHub", "Git.Git", "9MV0B5HZVK9Z", "github:A/B#x" }) { bool no = false; try { Winget.RemoveCommand(g); } catch (ArgumentException) { no = true; } Is(no, "package identifier for removing rejected: " + g); }
            var present = new[] { "Probe Hub", "Firma.App", "Claude", "Fest.Paket" };
            Is(MainWindow.AppPackage(new[] { "Firma.ProbeHub", "Probe Hub", "" }, present) == null, "app package never by the display name alone"); Is(MainWindow.AppPackage(new[] { "Firma.App", "x", "" }, present) == "Firma.App" && MainWindow.AppPackage(new[] { "Anthropic.Claude", "Claude", "" }, present) == "Claude" && MainWindow.AppPackage(new[] { "x", "x", "", "", "Fest.Paket" }, present) == "Fest.Paket", "app package through a fixed mapping");
            Is(MainWindow.AppPackage(new[] { "Microsoft.Teams", "Microsoft Teams", "" }, new[] { "MSTeams" }) == "MSTeams" && MainWindow.AppPackage(new[] { "SlackTechnologies.Slack", "Slack", "" }, new[] { "Slack" }) == null, "new app packages mapped");
            var network = Path.Combine(Path.GetTempPath(), "wut-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(Path.Combine(network, "8.0.34")); Directory.CreateDirectory(Path.Combine(network, "10.0.1"));
            const string lz = "Microsoft.DotNet.DesktopRuntime."; try { Is(Runtimes.Present(lz + "8", network) && Runtimes.Present(lz + "10", network) && !Runtimes.Present(lz + "9", network) && !Runtimes.Present(lz + "1", network) && !Runtimes.Present("Git.Git", network) && !Runtimes.Present(lz + "8", network + "x"), ".NET runtime detected by its folder"); } finally { Directory.Delete(network, true); }
            var real = InstalledApps.List(InstalledApps.All()); Is(Ascending(real.Select(p => p.Name)) && real.SelectMany(p => p.Arp).All(InstalledApps.Exists), "entries of this PC readable"); Is(real.Select(p => p.K).Distinct().Count() == real.Count, "identifiers unique");
            Is(!InstalledApps.Exists(@"ARP\User\X64\WUT-gibt-es-nicht"), "missing entry detected");
            foreach (var p in real.Where(p => p.Pinned)) Console.WriteLine("not removable: " + p.Name);
        }

        // The button in the popup only states the count if everything is a removal.
        // Every kind of change explains itself in whole sentences and states the technical part below.
        static void Explanations()
        {
            Action<QueueItem, string, string> explained = (p, what, technical) =>
            {
                var s = MainWindow.Consequences(p); var d = p.Details == null ? "" : p.Details() ?? ""; var wo = p.K + ": " + s;
                Is(s.Length > 18 && s.EndsWith(".") && !s.Contains("..") && !s.Contains("  ") && s != p.Kind(), "explanation in whole sentences: " + wo); Is(!Wrong(Regex.Replace(s, @"\([a-z.]+\.com\)", ""), Localization.German), "explanation in the right language: " + wo);
                Is(d.Trim().Length > 3 && !d.Contains("\n\n") && !d.EndsWith("\n"), "technical part with it: " + p.K + ": " + d); Is(s.Contains(what), "explanation states “" + what + "“: " + wo); Is(d.Contains(technical), "technical part states “" + technical + "“: " + p.K + ": " + d);
            };
            var pr = Json.Load<Dictionary<string, string[][]>>("programs.json").Values.SelectMany(x => x).ToList(); var window = T("own window", "eigenes Fenster");
            foreach (var p in pr)
            {
                var id = p[0]; var x = MainWindow.ItemApp(p); explained(x, window, DirectDownload.Is(id) ? DirectDownload.Sources[id].url : GitHub.Is(id) ? "github.com/" + GitHub.Project(id) : id); Is(MainWindow.Consequences(x).StartsWith(AppEntry.Text(p)), "says what the program is: " + id);
                explained(x, DirectDownload.Is(id) ? DirectDownload.Sources[id].vendor : GitHub.Is(id) ? "GitHub" : Winget.Source(id) == "msstore" ? "Microsoft Store" : "WinGet", DirectDownload.Is(id) ? DirectDownload.Sources[id].company : GitHub.Is(id) ? "github.com" : Winget.Source(id));
                if (DirectDownload.Is(id) && DirectDownload.Sources[id].version != null) explained(x, "Version " + DirectDownload.Sources[id].version, ""); if (!DirectDownload.Is(id)) explained(MainWindow.ItemUpdate(new AppUpdate { Id = id, Name = p[1], Old = "1.0", New = "2.5" }), T("Version 1.0 is replaced with 2.5.", "Version 1.0 wird durch 2.5 ersetzt."), "");
            }
            // A remembered version is shown with it, otherwise none.
            var gh = pr.First(p => GitHub.Is(p[0])); var known = T("Last known version: ", "Zuletzt bekannte Version: "); Is(!MainWindow.ItemApp(gh).Details().Contains(known), "nothing stated without a remembered version"); RegistryAccess.Write(GitHub.CacheKey, GitHub.Project(gh[0]), GitHub.Now + "|v3.2.1", RegistryValueKind.String); explained(MainWindow.ItemApp(gh), "GitHub", known + "3.2.1"); RegistryAccess.DeleteValue(GitHub.CacheKey, GitHub.Project(gh[0]));

            explained(MainWindow.ItemRemove(new InstalledApp { Name = "Probe", Version = "2.0", Vendor = "Probe GmbH", Arp = new[] { @"ARP\User\X64\WUT-Probe" } }), window, "Version 2.0\n" + T("Publisher: ", "Hersteller: ") + "Probe GmbH\n" + @"ARP\User\X64\WUT-Probe"); explained(MainWindow.ItemRemove(new InstalledApp { Name = "Probe", App = "Probe.App" }), T("for all users", "für alle Benutzer"), "Probe.App");
            foreach (var a in Json.Load<string[][]>("windows-apps.json")) { var x = MainWindow.ItemWindowsApp(a); explained(x, T("for all users", "für alle Benutzer"), a[0]); explained(x, "Microsoft Store", a[0]); }
            var all = Json.Load<Dictionary<string, Tweak[]>>("tweaks.json");
            foreach (var t in all.Values.SelectMany(x => x)) explained(MainWindow.ItemTweak(t), TweakCore.Active(t) ? "" : t.Text, "");
            foreach (var w in Json.Load<Dictionary<string, Tool[]>>("tools.json").Values.SelectMany(x => x).Where(x => x.command != null)) { explained(MainWindow.ItemTool(w), w.Text, Localization.Set(w.command)); Is(MainWindow.Consequences(MainWindow.ItemTool(w)).Contains(T("restart your PC", "Neustart des PCs")) || !w.restart, "restart stated: " + w.id); }
            foreach (var m in Cleanup.List()) { m.Size = 5242880; explained(MainWindow.ItemJunk(m), "5 MB", ""); explained(MainWindow.ItemJunk(m), T("can't be brought back", "lassen sich nicht zurückholen"), m.Location()); }

            // Switching on and off with old and new values, with and without a backup, only in the sample key.
            var sample = new Tweak { id = "wut-probe", name = Pair("Probe"), text = new[] { "Sample text.", "Beispieltext." }, reg = new[] { B + @"\Tweak|Wert|1|7" }, restart = "explorer" }; RegistryAccess.Write(B + @"\Tweak", "Wert", 5, RegistryValueKind.DWord);
            explained(MainWindow.ItemTweak(sample), T("File Explorer restarts", "Explorer neu gestartet"), "Wert: 5 → 1"); TweakCore.Enable(sample); explained(MainWindow.ItemTweak(sample), T("from the backup", "aus der Sicherung"), "Wert: 1 → 5"); BackupStore.Delete(sample.id); explained(MainWindow.ItemTweak(sample), T("Windows defaults", "Standardwerte von Windows"), "Wert: 1 → 7");
            var mode = new Tweak { id = "wut-modus", name = Pair("Modus"), text = new[] { "Sample text.", "Beispieltext." }, reg = new[] { B + @"\Tweak|Modus|3|" } }; explained(MainWindow.ItemMode(mode, new[] { sample, mode }), "“", "Wert: 1 → 7\n" + T("No backup", "Keine Sicherung")); Is(MainWindow.ItemMode(mode, new[] { sample, mode }).Details().Contains("Modus: " + T("not set", "nicht gesetzt") + " → 3"), "mode states the new value");
            explained(MainWindow.ItemMode(new Tweak { id = "standard", name = Pair("Standard"), text = new[] { "Sample text.", "Beispieltext." } }, new[] { sample, mode }), T("Sample text.", "Beispieltext."), "Wert: 1 → 7");

            Func<bool, string, Finding, StartupEntry> start = (on, b, s) => new StartupEntry { Name = "Probe", Command = b, On = on, Approval = "Probe", Source = () => "Probe", State = s, Reason = s == Finding.Good ? null : (Func<string>)(() => T("The command is empty.", "Der Befehl ist leer.")) };
            explained(MainWindow.ItemStartup(start(true, "a.exe", Finding.Good)), T("no longer starts", "startet nicht mehr"), "a.exe\n" + T("On → Off", "An → Aus")); explained(MainWindow.ItemStartup(start(false, "", Finding.Good)), T("starts together with Windows again", "startet wieder zusammen mit Windows"), T("(empty)", "(leer)") + "\n" + T("Off → On", "Aus → An"));
            explained(MainWindow.ItemDelete(start(true, "a.exe", Finding.Good)), T("not the program", "nicht das Programm"), "a.exe"); explained(MainWindow.ItemDelete(start(true, "", Finding.Broken)), T("from the history", "Über den Verlauf"), T("The command is empty.", "Der Befehl ist leer.")); explained(MainWindow.ItemUndo("start-1", new StartupBackup { Name = "Probe", Pfad = "Probe", Befehl = "a.exe" }), T("exactly as it was", "genau so zurück"), "a.exe");
        }

        static void ButtonTexts()
        {
            Func<string, string> text = l => MainWindow.ApplyText(l.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).Select(k => new QueueItem { K = k.TrimEnd('-'), Deletes = k.EndsWith("-") }).ToList());
            foreach (var x in new[] { new[] { "s:x-", "Delete 1 entry", "1 Eintrag löschen" }, new[] { "s:x- s:y-", "Delete 2 entries", "2 Einträge löschen" }, new[] { "s:x- a:y", "Remove 2 entries", "2 Einträge entfernen" }, new[] { "s:x- s:y", "Apply", "Anwenden" }, new[] { "s:x- p:y", "Apply", "Anwenden" }, new[] { "s:x", "Apply", "Anwenden" } }) Is(text(x[0]) == T(x[1], x[2]), "button at “" + x[0] + "“: " + text(x[0]));
            foreach (var x in new[] { new[] { "a:x", "Remove 1 app", "1 App entfernen" }, new[] { "a:x a:y", "Remove 2 apps", "2 Apps entfernen" }, new[] { "d:x", "Remove 1 program", "1 Programm entfernen" }, new[] { "d:x d:y d:z", "Remove 3 programs", "3 Programme entfernen" }, new[] { "a:x d:y", "Remove 2 entries", "2 Einträge entfernen" },
                new[] { "", "Apply", "Anwenden" }, new[] { "p:x", "Apply", "Anwenden" }, new[] { "a:x p:y", "Apply", "Anwenden" }, new[] { "d:x t:y", "Apply", "Anwenden" }, new[] { "c:x", "Apply", "Anwenden" } }) Is(text(x[0]) == T(x[1], x[2]), "button at “" + x[0] + "“: " + text(x[0]));
        }

        // Without a network: WinGet rows, entries and GitHub answers are given.
        static void Updates()
        {
            var pr = Json.Load<Dictionary<string, string[][]>>("programs.json").Values.SelectMany(x => x).ToList();
            foreach (var p in pr.Where(p => GitHub.Is(p[0]))) Is(GitHubUpdates.Known(p[0]), "identifying mark missing: " + p[1]);
            Func<string, string, string, string, ArpEntry> e = (k, n, v, h) => new ArpEntry { Arp = @"ARP\Machine\X64\" + k, Name = n, Version = v, Vendor = h };
            var hub = e("{7E0B5C2A-3F4D-4C8E-9B61-2D5A8F1C4E93}_is1", "BatteryHub", "1.1.5", "BatteryHub contributors");
            var side = e("aae8d241-3176-5e88-b5ce-91816d5c40f7", "Sidekick Monitor 1.0.11", "1.0.11", ""); var tail = e("TailRemote", "TailRemote", "2.4.0", "TailRemote");
            Func<string, string, string, ArpEntry[], bool> stays = (n, v, id, present) => GitHubUpdates.Clean(new[] { new AppUpdate { Name = n, Id = id, Old = v, New = "9.0" } }, present, pr).Count == 1;
            const string foreignId = "DORON177.BatteryHub"; Func<string, string, ArpEntry> foreign = (n, v) => e("3dbe5c54-f0bc-5ecd-8ed5-c18e28514bdd", n, v, "Battery Hub contributors");
            Is(!stays("BatteryHub", "1.1.5", foreignId, new[] { hub }), "wrong match dropped"); Is(!stays("BatteryHub", "< 2.0", foreignId, new[] { hub }) && !stays("Battery…", "1.1.5", foreignId, new[] { hub }), "with a different version or a shortened name too");
            Is(!stays("Sidekick Monitor 1.0.11", "1.0.11", "X.Y", new[] { side }) && !stays("TailRemote", "2.4.0", "X.Y", new[] { tail }), "Sidekick Monitor and TailRemote dropped");
            var air = e("{31AFA3D8-EA36-40DE-BA17-94CC616BF8D7}_is1", "AirMirror", "1.0.0", "AirMirror"); var airId = pr.First(p => p[1] == "AirMirror")[0];
            Is(!stays("AirMirror", "1.0.0", "X.Y", new[] { air }) && stays("AirMirror", "1.0.0", "X.Y", new[] { e("x", "AirMirror", "1.0.0", "Andere Firma") }), "AirMirror dropped, a foreign AirMirror stays");
            var airRel = new GitHub.Release { tag_name = "v1.0.0", assets = new[] { "AirMirror-1.0.0-source.zip", "AirMirror-Setup-1.0.0.exe", "SHA256SUMS.txt" }.Select(n => new GitHub.Asset { name = n, browser_download_url = "https://github.com/nilszh/AirMirror/releases/download/v1.0.0/" + n, digest = "sha256:" + new string('a', 64) }).ToArray() };
            Is(GitHub.Choose(airRel, airId).name == "AirMirror-Setup-1.0.0.exe", "AirMirror: the installer is chosen, not the source code");
            // AirDeck enters no vendor, and its key is named like the program. Other AirDecks must not pass for it.
            var deckP = pr.First(p => p[1] == "AirDeck"); var deckId = deckP[0]; Func<string, string, string, string, ArpEntry> de = (arp, n, v, h) => new ArpEntry { Arp = arp, Name = n, Version = v, Vendor = h }; const string deckArp = @"ARP\User\X64\AirDeck";
            var deck = de(deckArp, "AirDeck", "1.18.0", ""); var foreignDecks = new[] { de(deckArp, "AirDeck", "1.18.0", "Andere Firma"), de(@"ARP\Machine\X64\AirDeck", "AirDeck", "1.18.0", "Andere Firma"), de(@"ARP\User\X64\com.fremd.AirDeck", "AirDeck", "1.18.0", "Andere Firma") };
            Is(GitHubUpdates.Belongs(deck, deckP) == true && GitHubUpdates.Belongs(de(deckArp, "AirDeck", "1.18.0", null), deckP) == true, "AirDeck detected by its key");
            Is(foreignDecks.All(x => GitHubUpdates.Belongs(x, deckP) == false) && GitHubUpdates.Belongs(de(@"ARP\Machine\X64\AirDeck", "AirDeck", "1.18.0", ""), deckP) == null && GitHubUpdates.Belongs(de(@"ARP\User\X64\AirDeck Test", "AirDeck Test", "1.18.0", ""), deckP) == null, "foreign AirDeck not detected");
            Func<ArpEntry, bool> deckDa = x => { var i = new HashSet<string>(new[] { deckId }); Detection.Correct(i, new[] { x }); return i.Contains(deckId); }; Is(deckDa(deck) && !foreignDecks.Any(deckDa), "only the real AirDeck counts as installed");
            Is(!stays("AirDeck", "1.18.0", "X.Y", new[] { deck }) && stays("AirDeck", "1.18.0", "X.Y", new[] { foreignDecks[0] }), "AirDeck dropped, a foreign AirDeck stays");
            Func<string, GitHub.Release> deckRel = day => new GitHub.Release { tag_name = day, assets = new[] { "Source-AirDeck-Setup.exe.zip", "AirDeck-Setup.exe" }.Select(n => new GitHub.Asset { name = n, browser_download_url = "https://github.com/Hxze420/AirDeck/releases/download/" + day + "/" + n, digest = "sha256:" + new string('a', 64) }).ToArray() };
            Is(GitHub.Choose(deckRel("v1.19.0"), deckId).name == "AirDeck-Setup.exe", "AirDeck: the installer is chosen");
            Func<ArpEntry, string> deckNew = x => string.Join("|", GitHubUpdates.Search(new[] { x }, pr, id => deckRel("v1.19.0"), 5000, new List<UnverifiedException>()).Select(u => u.Name + " " + u.Old + ">" + u.New));
            Is(deckNew(deck) == "AirDeck 1.18.0>1.19.0" && deckNew(de(deckArp, "AirDeck", "1.19.0", "")) == "" && foreignDecks.All(x => deckNew(x) == ""), "AirDeck: update only for the real one and only to a newer version");
            Is(stays("Battery Hub 2.1.1", "2.1.1", foreignId, new[] { foreign("Battery Hub 2.1.1", "2.1.1") }) && stays("BatteryHub", "2.1.1", foreignId, new[] { foreign("BatteryHub", "2.1.1") }), "real foreign program stays");
            Is(stays("Battery Hub 2.1.1", "2.1.1", foreignId, new[] { hub, foreign("Battery Hub 2.1.1", "2.1.1") }) && stays("BatteryHub", "2.1.1", foreignId, new[] { hub, foreign("BatteryHub", "2.1.1") }), "foreign one stays if both are installed");
            Is(!stays("BatteryHub", "1.1.5", foreignId, new[] { hub, foreign("BatteryHub", "2.1.1") }) && !stays("BatteryHub", "1.1.5", foreignId, new[] { hub, foreign("BatteryHub", "1.1.5") }) && !stays("BatteryHub", "Unknown", foreignId, new[] { hub, foreign("BatteryHub", "2.1.1") }), "no update when in doubt");
            Is(!stays("BatteryHub", "1.1.5", foreignId, new[] { e("x", "BatteryHub", "1.1.5", "") }), "no update without a vendor"); Is(stays("Probe", "1.0", "Firma.Probe", new[] { hub, tail, side }), "other programs stay");

            foreach (var t in new[] { "1.1.5|v1.1.5|0", "1.1.5|1.1.5.0|0", "1.2|1.2.0|0", "1.10|1.9.9|1", "V2|1.9|1", "1.1.4|v1.1.5|-1", "1.1.5|1.1.5.1|-1" }) { var x = t.Split('|'); var c = GitHubUpdates.Compare(x[0], x[1]); Is(c != null && Math.Sign(c.Value) == int.Parse(x[2]), "version comparison " + t); }
            foreach (var t in new[] { null, "", "Unknown", "< 1.0", "v1.2-beta", "1..2", "99999999999" }) Is(GitHubUpdates.Compare(t, "1.0") == null, "version not readable: " + t);

            var asked = new System.Collections.Concurrent.ConcurrentBag<string>(); var isOpen = new List<UnverifiedException>();
            Func<string, string, GitHub.Release> rel = (id, day) => new GitHub.Release { tag_name = day, assets = new[] { "BatteryHub-Setup-x.exe", "TailRemote-windows-x64-setup.exe", "Sidekick.Monitor.Setup.x.exe" }.Select(n => new GitHub.Asset { name = n, browser_download_url = "https://github.com/" + GitHub.Project(id) + "/x", digest = "sha256:" + new string('a', 64) }).ToArray() };
            Func<ArpEntry[], Func<string, GitHub.Release>, string> search = (present, f) => { isOpen.Clear(); return string.Join("|", GitHubUpdates.Search(present, pr, id => { asked.Add(id); return f(id); }, 5000, isOpen).Select(u => u.Name + " " + u.Old + ">" + u.New)); };
            Is(search(new[] { hub }, id => rel(id, "v1.1.5")) == "" && isOpen.Count == 0 && asked.Count == 1 && asked.First().Contains("krisgfx9"), "up to date: no update, only installed ones asked");
            Is(search(new[] { hub }, id => rel(id, "v1.2.0")) == "BatteryHub 1.1.5>1.2.0" && search(new[] { hub }, id => rel(id, "v1.1.4")) == "", "only newer version shown"); asked = new System.Collections.Concurrent.ConcurrentBag<string>();
            Is(search(new[] { foreign("BatteryHub", "1.0"), e("x", "BatteryHub", "1.0", "") }, id => rel(id, "v9")) == "" && asked.IsEmpty, "GitHub not asked about a foreign program");
            Is(search(new[] { hub, tail, side }, id => { if (id.Contains("krisgfx9")) throw new System.Net.WebException("Limit"); return rel(id, "v9.0"); }) == "TailRemote 2.4.0>9.0|Sidekick Monitor 1.0.11>9.0" && isOpen.Count == 1 && isOpen[0].Name == "BatteryHub" && isOpen[0].Reason.Message == "Limit", "error at GitHub leaves the rest in place");
            Is(search(new[] { hub }, id => rel(id, "neu")) == "" && isOpen.Count == 1 && search(new[] { hub }, id => new GitHub.Release { tag_name = "v9", assets = new GitHub.Asset[0] }) == "" && isOpen.Count == 1, "unreadable version or no installer: no update");
            isOpen.Clear(); var timer = System.Diagnostics.Stopwatch.StartNew(); Is(GitHubUpdates.Search(new[] { hub }, pr, id => { System.Threading.Thread.Sleep(3000); return rel(id, "v9"); }, 200, isOpen).Count == 0 && isOpen.Count == 1 && isOpen[0].Reason.Message == T("GitHub did not answer in time.", "GitHub hat nicht rechtzeitig geantwortet.") && timer.ElapsedMilliseconds < 2000, "time limit holds");
            using (var both = new System.Threading.Barrier(3)) Is(search(new[] { hub, tail, side }, id => { if (!both.SignalAndWait(4000)) throw new TimeoutException(); return rel(id, "v1.0"); }) == "" && isOpen.Count == 0, "asked at the same time");
        }

        static GitHub.Release Rel(string day, string date = "2026-12-24T12:00:00Z", string digest = null, string file = "WinUtilityTools.exe", bool draft = false, bool upfront = false)
        {
            return new GitHub.Release { tag_name = day, published_at = date, draft = draft, prerelease = upfront, body = "Beispieltext " + day, assets = new[] { new GitHub.Asset { name = "SHA256.txt" }, new GitHub.Asset { name = file, browser_download_url = "https://github.com/nilszh/win-utility-tools/releases/download/" + day + "/" + file, digest = digest ?? "sha256:" + new string('a', 64) } } };
        }
        // Invented releases, unordered and with everything that must not be offered.
        static List<GitHub.Release> Invented()
        {
            return new List<GitHub.Release> { Rel("v0.3.0", file: "WindowsUtilityTools.exe"), Rel("v0.10.0"), Rel("v0.9.0", digest: ""), Rel("v0.8.0", draft: true), Rel("v0.7.0", upfront: true), Rel("v0.6.0", file: "Anderes.exe"), Rel("v0.5.0-beta"), new GitHub.Release { tag_name = "v0.4.5" },
                Rel("v0.4.0", "2026-12-23T12:00:00Z"), Rel("v0.4.1", file: "WindowsUtilityTools.exe"), Rel("v0.2.0"), Rel("v0.1.0", file: "WindowsUtilityTools.exe"), Rel("v0.11.0"), Rel("v0.12.0") };
        }
        static void Versions()
        {
            var l = SelfUpdate.Older(Invented(), new Version(0, 11, 0)); var s = string.Join("|", l.Select(r => r.tag_name));
            Is(s == "v0.10.0|v0.4.0", "older versions filtered and sorted: " + s);
            Is(SelfUpdate.Older(Invented(), new Version(0, 4, 0)).Count == 0, "nothing older than the first one under the new name"); Is(SelfUpdate.EarlierExists(Invented()) && !SelfUpdate.EarlierExists(new[] { Rel("v0.4.0"), Rel("neu"), Rel("v0.3.0", draft: true) }), "versions under the old name detected");
            Is(SelfUpdate.Date(l[1]) == "23-12-2026" && SelfUpdate.Date(new GitHub.Release()) == "", "date of the version");
            var foreign = Rel("v0.5.0"); foreign.assets[1].browser_download_url = "https://github.com/fremd/x/WinUtilityTools.exe"; Is(SelfUpdate.Older(new[] { foreign }, new Version(1, 0, 0)).Count == 0, "download from a foreign project dropped");
            var j = Json.Read<List<GitHub.Release>>("[{\"tag_name\":\"v0.3.0\",\"draft\":false,\"prerelease\":true,\"published_at\":\"2026-12-24T12:00:00Z\",\"id\":5,\"assets\":[{\"name\":\"a\",\"size\":1}]}]");
            Is(j.Count == 1 && j[0].prerelease && !j[0].draft && SelfUpdate.Date(j[0]) == "24-12-2026", "answer from GitHub read");
        }

        // An answer of the API with matching files for every program of the list.
        static string Answer(string day, string project = "nilszh/win-utility-tools")
        {
            return Json.Write(new { tag_name = day, body = "Beispieltext", published_at = "2026-12-24T12:00:00Z", assets = new[] { "WinUtilityTools.exe", "x-setup.exe", "BatteryHub-Setup-x.exe" }.Select(n => new { name = n, browser_download_url = "https://github.com/" + project + "/releases/download/" + day + "/" + n, digest = "sha256:" + new string('a', 64) }).ToArray() });
        }
        static string ErrorText(Action a) { try { a(); return ""; } catch (UserError x) { return x.Message; } }

        // All names of the repository, oldest first. Written out here so that a name missing in WUT is noticed.
        static readonly string[] RepoNames = { "nilszh/win-utility-tools", "nilszh/win-utility-tool", "nilszh/WinUtilityTool" };

        // After a rename the API redirects the old path and names the new project in the addresses.
        static void RepoRename() { foreach (var after in RepoNames.Skip(1)) RepoRename(after); }
        static void RepoRename(string after)
        {
            const string before = "nilszh/win-utility-tools"; Action free = () => { RegistryAccess.DeleteValue(GitHub.CacheKey, "Limit"); RegistryAccess.DeleteValue(GitHub.CacheKey, before); FakeWeb.Asked.Clear(); };
            var refused = T("expected GitHub project", "erwarteten GitHub-Projekt");
            try
            {
                Func<string, string> fetch = project => { free(); FakeWeb.Reply = p => FakeWeb.Json(200, Answer("v8.0.0", project)); return ErrorText(() => SelfUpdate.Fetch("v8.0.0")); };
                foreach (var good in new[] { before, after, after.ToUpperInvariant(), after.ToLowerInvariant() }) { var m = fetch(good); Is(m == "", "own project accepted: " + good + " " + m); }
                foreach (var bad in new[] { "fremd/x", "fremd/win-utility-tool", "fremd/win-utility-tools", "nilszh/win-utility-toolx", "nilszh/win-utility-toolsx", "nilszh/WinUtilityToolx", "nilszh/WinUtilityTools", "fremd/WinUtilityTool", "nilszh/WinUtility-Tool", "nilszh/WinUtilityToo", "x/nilszh/WinUtilityTool", "nilszh/win-utility-tool-s", "nilszh/win-utility-too", "nilszh/win-utility", "nilszh/AirMirror", "nilszh", "x/nilszh/win-utility-tool" }) Is(fetch(bad).Contains(refused), "foreign project refused: " + bad);

                // The other names only count for WUT itself, even next to a program of the same owner.
                Func<string, string, string> choose = (id, address) => ErrorText(() => GitHub.Choose(new GitHub.Release { assets = new[] { new GitHub.Asset { name = "WinUtilityTools.exe", browser_download_url = address, digest = "sha256:" + new string('a', 64) } } }, id));
                foreach (var project in new[] { "A/B", "nilszh/AirMirror" }) foreach (var own in RepoNames) Is(choose("github:" + project + @"#^WinUtilityTools\.exe$", "https://github.com/" + own + "/releases/download/v8.0.0/WinUtilityTools.exe").Contains(refused), project + " does not accept " + own);
                Func<string, string, string> older = (address, digest) => { var r = Rel("v0.9.0", digest: digest); r.assets[1].browser_download_url = address; return string.Join("|", SelfUpdate.Older(new[] { r }, new Version(1, 0, 0)).Select(x => x.tag_name)); };
                const string file = "/releases/download/v0.9.0/WinUtilityTools.exe"; Is(older("https://github.com/" + after + file, null) == "v0.9.0", "older version offered: " + after);
                Is(older("https://github.com/" + after + file, "") == "" && older("http://github.com/" + after + file, null) == "" && older("https://github.com.fremd.example/" + after + file, null) == "" && older("https://github.com/" + after, null) == "", "new name still needs checksum, https, GitHub and the slash");

                // Every request through the redirect that GitHub sends after a rename.
                FakeWeb.Reply = p =>
                {
                    const string old = "/repos/" + before + "/", moved = "/repositories/1/";
                    if (p.StartsWith(old)) return FakeWeb.Json(301, "{\"message\":\"Moved Permanently\"}", "Location: " + GitHub.Api.TrimEnd('/') + moved + p.Substring(old.Length));
                    if (!p.StartsWith(moved)) return FakeWeb.Json(404, "{}");
                    var a = Answer("v8.0.0", after); return FakeWeb.Json(200, p.EndsWith("/releases?per_page=100") ? "[" + a + "]" : a);
                };
                free(); GitHub.Release found = null; var error = ErrorText(() => found = SelfUpdate.Search(true)); Is(error == "" && found.tag_name == "v8.0.0" && string.Join("|", FakeWeb.Asked) == "/repos/" + before + "/releases/latest|/repositories/1/releases/latest", "search follows the redirect: " + error + string.Join("|", FakeWeb.Asked));
                var known = SelfUpdate.Remembered(); FakeWeb.Asked.Clear(); Is(known != null && known.tag_name == "v8.0.0" && SelfUpdate.Search(false).tag_name == "v8.0.0" && FakeWeb.Asked.Count == 0, "version remembered under the old name");
                error = ErrorText(() => found = SelfUpdate.Fetch("v8.0.0")); Is(error == "" && found.assets[0].browser_download_url.StartsWith("https://github.com/" + after + "/") && FakeWeb.Asked.Last() == "/repositories/1/releases/tags/v8.0.0", "exact version follows the redirect: " + error);
                List<GitHub.Release> all = null; error = ErrorText(() => all = SelfUpdate.All()); Is(error == "" && string.Join("|", SelfUpdate.Older(all, new Version(9, 0, 0)).Select(r => r.tag_name)) == "v8.0.0", "older versions follow the redirect: " + error);
            }
            finally { FakeWeb.Reply = FakeWeb.DefaultValue; free(); }
        }

        // Limit, other errors and remembering. Everything against the local substitute.
        static void Queries()
        {
            const string id = "github:A/B#^x-setup\\.exe$"; var location = GitHub.CacheKey; var api = GitHub.Api; string remainder; using (var w = RegistryAccess.Root(location, out remainder)) w.DeleteSubKeyTree(remainder, false);
            Action<string, string> put = (n, w) => RegistryAccess.Write(location, n, w, RegistryValueKind.String); Func<string, string> read = n => RegistryAccess.Read(location, n) as string; Action free = () => { RegistryAccess.DeleteValue(location, "Limit"); FakeWeb.Asked.Clear(); };
            Func<string> ask = () => ErrorText(() => GitHub.Latest(id, 5000)); var tooMany = T("Too many requests to GitHub", "zu viele Abfragen an GitHub");
            Action<long, string, string> limit = (seconds, text, what) =>
            {
                long until; Is(long.TryParse(read("Limit"), out until) && Math.Abs(until - GitHub.Now - seconds) <= 3, what + ": Zeitpunkt " + (until - GitHub.Now)); Is(text.Contains(tooMany) && text.Contains(Clock.Full(new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddSeconds(until).ToLocalTime())), what + ": " + text);
                Is(ask() == text && FakeWeb.Asked.Count == 1, what + ": not asked any further"); free();
            };
            try
            {
                // Recognize the limit and state the time.
                free(); FakeWeb.Reply = p => FakeWeb.Json(403, "{}", "X-RateLimit-Remaining: 0", "X-RateLimit-Reset: " + (GitHub.Now + 1200)); limit(1200, ask(), "403 with reset");
                FakeWeb.Reply = p => FakeWeb.Json(429, "{}", "X-RateLimit-Remaining: 0", "X-RateLimit-Reset: " + (GitHub.Now + 1200)); limit(1200, ask(), "429 with reset");
                FakeWeb.Reply = p => FakeWeb.Json(403, "{}", "Retry-After: 90", "X-RateLimit-Remaining: 12"); limit(90, ask(), "Retry-After in seconds");
                FakeWeb.Reply = p => FakeWeb.Json(429, "{}", "Retry-After: " + DateTime.UtcNow.AddSeconds(300).ToString("r")); limit(300, ask(), "Retry-After as a date");
                FakeWeb.Reply = p => FakeWeb.Json(403, "{}", "Retry-After: 90", "X-RateLimit-Remaining: 0", "X-RateLimit-Reset: " + (GitHub.Now + 600)); limit(600, ask(), "both: the later point in time");
                FakeWeb.Reply = p => FakeWeb.Json(429, "{}"); limit(60, ask(), "429 without a time"); FakeWeb.Reply = p => FakeWeb.Json(403, "{\"message\":\"You have exceeded a secondary rate limit.\"}"); limit(60, ask(), "second limit without a time");
                FakeWeb.Reply = p => FakeWeb.Json(403, "{}", "X-RateLimit-Remaining: 0", "X-RateLimit-Reset: " + (GitHub.Now - 5)); limit(60, ask(), "reset already over"); FakeWeb.Reply = p => FakeWeb.Json(403, "{}", "Retry-After: 9000000000000000000"); limit(GitHub.LongestLock, ask(), "nonsensically long");
                // The clock of the PC is three hours ahead: the distance to GitHub's clock counts.
                FakeWeb.Timer = -10800; FakeWeb.Reply = p => FakeWeb.Json(403, "{}", "X-RateLimit-Remaining: 0", "X-RateLimit-Reset: " + (GitHub.Now - 10800 + 900)); limit(900, ask(), "PC clock wrong"); FakeWeb.Timer = 0;

                // Other errors stay distinguishable and lock nothing.
                Action<string, string> differs = (what, expected) => { free(); var t = ask(); Is(t.Contains(expected) && !t.Contains(tooMany) && read("Limit") == null, what + ": " + t); };
                FakeWeb.Reply = p => FakeWeb.Json(403, "{\"message\":\"Forbidden\"}", "X-RateLimit-Remaining: 40", "X-RateLimit-Reset: " + (GitHub.Now + 900)); differs("other 403", T("rejected the request (error 403)", "abgelehnt (Fehler 403)"));
                FakeWeb.Reply = p => FakeWeb.Json(404, "{}", "X-RateLimit-Remaining: 0", "X-RateLimit-Reset: " + (GitHub.Now + 900)); differs("404", T("no public version", "keine öffentliche Version")); FakeWeb.Reply = p => FakeWeb.Json(503, "{}", "Retry-After: 90"); differs("503", "503");
                FakeWeb.Reply = p => FakeWeb.Json(200, "<html>"); differs("no JSON answer", T("not readable", "nicht lesbar")); FakeWeb.Reply = p => FakeWeb.Json(200, ""); differs("empty answer", T("not readable", "nicht lesbar"));
                FakeWeb.Reply = p => { System.Threading.Thread.Sleep(1500); return FakeWeb.Json(200, "{}"); }; var late = ErrorText(() => GitHub.Latest(id, 300)); Is(late == T("GitHub did not answer in time.", "GitHub hat nicht rechtzeitig geantwortet."), "timeout: " + late); System.Threading.Thread.Sleep(1500);
                GitHub.Api = "http://127.0.0.1:1/"; differs("no network", T("can't be reached", "nicht erreichbar")); GitHub.Api = api;

                // Remembering: one hour, per project, only version and time.
                free(); var day = "v1.0"; FakeWeb.Reply = p => FakeWeb.Json(200, Answer(day, "A/B")); Func<string> auto = () => GitHub.LatestOrRemembered(id, 5000).tag_name; Func<int> total = () => FakeWeb.Asked.Count;
                Is(auto() == "v1.0" && total() == 1 && Regex.IsMatch(read("A/B"), @"^\d+\|v1\.0$"), "first search asks and only remembers version and time: " + read("A/B")); day = "v2.0"; Is(auto() == "v1.0" && total() == 1, "second search takes what is remembered");
                Is(ErrorText(() => GitHub.Choose(GitHub.LatestOrRemembered(id), id)) != "", "remembered things cannot be installed"); put("A/B", (GitHub.Now - GitHub.CacheDuration + 30) + "|v1.0"); Is(auto() == "v1.0" && total() == 1, "shortly before expiry");
                put("A/B", (GitHub.Now - GitHub.CacheDuration) + "|v1.0"); Is(auto() == "v2.0" && total() == 2, "expired: asked again"); day = "v3.0"; Is(GitHub.Latest(id).tag_name == "v3.0" && total() == 3 && auto() == "v3.0" && total() == 3, "fresh search asks despite remembered things and renews them");
                var good = read("A/B"); foreach (var code in new[] { 500, 404, 403, 429 }) { free(); FakeWeb.Reply = p => FakeWeb.Json(code, "{}"); Is(ask() != "" && read("A/B") == good, "Fehler " + code + " leaves what is remembered in place"); }
                Is(auto() == "v3.0", "remembered things also apply during the limit"); free(); FakeWeb.Reply = p => FakeWeb.Json(200, "{\"tag_name\":\"v4.0\",\"assets\":[]}"); GitHub.Latest(id); Is(read("A/B") == good, "not remembered without an installer");

                // Damaged storage: is skipped and written anew.
                FakeWeb.Reply = p => FakeWeb.Json(200, Answer("v5.0", "A/B")); foreach (var x in new[] { "", "|", "abc", "123", (GitHub.Now + 500) + "|v9.0", GitHub.Now + "|v9.0\n", GitHub.Now + "|../../x", "99999999999999999999|v9.0", "-5|v9.0" }) { free(); put("A/B", x); Is(auto() == "v5.0" && total() == 1 && read("A/B").EndsWith("|v5.0"), "damaged: " + x); }
                RegistryAccess.Write(location, "A/B", 7, RegistryValueKind.DWord); free(); Is(auto() == "v5.0" && total() == 1, "wrong type");
                foreach (var x in new[] { "", "abc", "99999999999999999999999", "-1", (GitHub.Now - 1).ToString(), (GitHub.Now + 900000).ToString() }) { free(); put("Limit", x); Is(ask() == "" && total() == 1, "lock over or nonsensical: " + x); }

                // Self-update: automatically at most once, by click always. Before installing, the version comes fresh.
                free(); FakeWeb.Reply = p => FakeWeb.Json(200, Answer("v8.0.0")); Is(SelfUpdate.Search(false).tag_name == "v8.0.0" && SelfUpdate.Search(false).assets == null && total() == 1 && SelfUpdate.Search(true).assets != null && total() == 2, "self-update remembers, a click asks again");
                FakeWeb.Reply = p => FakeWeb.Json(500, "{}"); Is(ErrorText(() => SelfUpdate.Search(true)) != "" && SelfUpdate.Remembered().tag_name == "v8.0.0", "known update survives an error"); put("nilszh/win-utility-tools", GitHub.Now + "|v0.0.0"); Is(SelfUpdate.Remembered() == null && SelfUpdate.Search(false) == null, "same version is no update");
                free(); FakeWeb.Reply = p => FakeWeb.Json(200, Answer("v8.0.0")); var r = SelfUpdate.Fetch("v8.0.0"); Is(r.assets.Length == 3 && FakeWeb.Asked.Single() == "/repos/nilszh/win-utility-tools/releases/tags/v8.0.0", "exactly this version fetched afresh"); Is(ErrorText(() => SelfUpdate.Fetch("v7.0.0")) != "" && ErrorText(() => SelfUpdate.Fetch("../x")) != "", "other version rejected");
                FakeWeb.Reply = p => FakeWeb.Json(200, Answer("v8.0.0", "fremd/x")); Is(ErrorText(() => SelfUpdate.Fetch("v8.0.0")).Contains(T("expected GitHub project", "erwarteten GitHub-Projekt")), "foreign address rejected");

                // Program updates: a known update stays in the list despite the limit, the reason is shown with it.
                var hub = Json.Load<Dictionary<string, string[][]>>("programs.json").Values.SelectMany(x => x).First(p => p[1] == "BatteryHub"); var present = new[] { new ArpEntry { Arp = @"ARP\Machine\X64\{7E0B5C2A-3F4D-4C8E-9B61-2D5A8F1C4E93}_is1", Name = "BatteryHub", Version = "1.1.5", Vendor = "BatteryHub contributors" } };
                var isOpen = new List<UnverifiedException>(); Func<bool, string> list = latestList => { isOpen.Clear(); return string.Join("|", GitHubUpdates.Search(present, new[] { hub }, x => latestList ? GitHub.Latest(x) : GitHub.LatestOrRemembered(x), 9000, isOpen).Select(u => u.New)); };
                free(); FakeWeb.Reply = p => FakeWeb.Json(200, Answer("v2.0", GitHub.Project(hub[0]))); Is(list(false) == "2.0" && list(false) == "2.0" && total() == 1 && isOpen.Count == 0 && list(true) == "2.0" && total() == 2, "program updates remember, a click asks again");
                FakeWeb.Reply = p => FakeWeb.Json(403, "{}", "X-RateLimit-Remaining: 0", "X-RateLimit-Reset: " + (GitHub.Now + 1200)); Is(list(true) == "2.0" && isOpen.Count == 1 && isOpen[0].Reason.Message.Contains(tooMany), "known update stays in place at the limit");
                Is(ErrorText(() => GitHub.Install(hub[0], z => { })).Contains(tooMany) && ErrorText(() => SelfUpdate.All()).Contains(tooMany) && ErrorText(() => SelfUpdate.Fetch("v8.0.0")).Contains(tooMany), "limit on installation, older versions and switching");
            }
            finally { FakeWeb.Reply = FakeWeb.DefaultValue; FakeWeb.Timer = 0; GitHub.Api = api; free(); }
        }

        // Small web server on this PC that behaves like the GitHub API.
        static class FakeWeb
        {
            public static readonly Func<string, string> DefaultValue = p => Json(200, Answer("v0.0.0"));
            public static volatile Func<string, string> Reply = DefaultValue; public static int Timer;
            public static volatile Func<string, byte[]> Raw; // for answers that are not text
            public static readonly List Asked = new List(), Shortcuts = new List(); // paths and referers sent along
            public class List : IEnumerable<string>
            {
                readonly List<string> l = new List<string>(); public int Count { get { lock (l) return l.Count; } } public void Add(string s) { lock (l) l.Add(s); } public void Clear() { lock (l) l.Clear(); }
                public IEnumerator<string> GetEnumerator() { lock (l) return l.ToList().GetEnumerator(); } System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() { return GetEnumerator(); }
            }
            public static string Json(int code, string text, params string[] header)
            {
                return "HTTP/1.1 " + code + " Probe\r\nDate: " + DateTime.UtcNow.AddSeconds(Timer).ToString("r") + "\r\nContent-Length: " + System.Text.Encoding.UTF8.GetByteCount(text) + "\r\nConnection: close\r\n" + string.Concat(header.Select(k => k + "\r\n")) + "\r\n" + text;
            }
            public static string Start()
            {
                var s = new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback, 0); s.Start();
                new System.Threading.Thread(() => { while (true) { var c = s.AcceptTcpClient(); System.Threading.Tasks.Task.Run(() => Serve(c)); } }) { IsBackground = true }.Start();
                return "http://127.0.0.1:" + ((System.Net.IPEndPoint)s.LocalEndpoint).Port + "/";
            }
            static void Serve(System.Net.Sockets.TcpClient c)
            {
                try
                {
                    using (c) using (var n = c.GetStream()) using (var l = new StreamReader(n))
                    {
                        var first = l.ReadLine(); if (first == null) return; string header; while (!string.IsNullOrEmpty(header = l.ReadLine())) if (header.StartsWith("Referer:", StringComparison.OrdinalIgnoreCase)) Shortcuts.Add(header.Substring(8).Trim());
                        var path = first.Split(' ')[1]; Asked.Add(path); var raw = Raw; var b = (raw == null ? null : raw(path)) ?? System.Text.Encoding.UTF8.GetBytes(Reply(path)); n.Write(b, 0, b.Length);
                    }
                }
                catch (IOException) { } // The caller has given up.
            }
        }

        // ---------- Straight from the vendor ----------
        // A small Windows file that carries its signature by Microsoft inside.
        static readonly string Signed = Runner.System32(@"drivers\disk.sys");
        static byte[] Binary(byte[] content, string kind = "application/octet-stream") { return System.Text.Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\nContent-Type: " + kind + "\r\nContent-Length: " + content.Length + "\r\nConnection: close\r\n\r\n").Concat(content).ToArray(); }
        static byte[] Packed(byte[] b) { using (var m = new MemoryStream()) { using (var g = new System.IO.Compression.GZipStream(m, System.IO.Compression.CompressionMode.Compress)) g.Write(b, 0, b.Length); return m.ToArray(); } }
        static string Hash(byte[] b) { using (var s = System.Security.Cryptography.SHA256.Create()) return BitConverter.ToString(s.ComputeHash(b)).Replace("-", "").ToLowerInvariant(); }

        static void DirectDownloads()
        {
            var ids = Json.Load<Dictionary<string, string[][]>>("programs.json").Values.SelectMany(x => x).Select(p => p[0]).ToList();
            Is(ids.Where(DirectDownload.Is).OrderBy(x => x).SequenceEqual(DirectDownload.Sources.Keys.OrderBy(x => x)) && ids.Count(x => x.StartsWith("direkt:")) == 5, "every direct identifier has a source");
            foreach (var x in DirectDownload.Sources)
            {
                var q = x.Value; var u = new Uri(q.url); Is(u.Scheme == "https" && q.hosts.Contains(u.Host) && q.page.StartsWith("https://") && !string.IsNullOrEmpty(q.company) && !string.IsNullOrEmpty(q.vendor), "source complete: " + x.Key);
                Is((q.version == null) == (q.sha256 == null) && (q.version == null || (q.url.Contains(q.version) && Regex.IsMatch(q.sha256, "^[0-9a-f]{64}$"))), "version, address and checksum fit together: " + x.Key);
                Is((q.referer != null) == (x.Key == "direkt:amd-software"), "referer only for AMD: " + x.Key); Is(DirectDownload.Details(x.Key).Contains(q.vendor) && DirectDownload.Page(x.Key).IndexOf('«') < 0, "details: " + x.Key);
            }
            Is(DirectDownload.Sources["direkt:nvidia-app"].sha256 != null && DirectDownload.Sources["direkt:amd-software"].sha256 != null, "NVIDIA and AMD with a fixed checksum");
            Is(DirectDownload.State("direkt:roblox") == T("Always the latest version", "Immer die neueste Version") && DirectDownload.State("direkt:nvidia-app") == "Version 11.0.9.603", "state");
            Is(Winget.Source("XPDCJ80KGNRVSS") == "msstore" && Winget.Source("9NF8H0H7WMLT") == "msstore" && Winget.Source("shinchiro.mpv") == "winget" && Winget.Source("7zip.7zip") == "winget", "Store identifiers detected");
            foreach (var old in new[] { "https://teamspeak.com/«en|de»/downloads/", "https://mpv.io/installation/", "https://www.roblox.com/download", "https://www.nvidia.com/«en-us|de-de»/software/nvidia-app/", "https://www.amd.com/«en|de»/products/software/adrenalin.html" }) Is(ids.Contains(DirectDownload.Current("p:" + old).Substring(2)), "old web address mapped: " + old);
            Is(DirectDownload.Current(null) == null && DirectDownload.Current("p:Git.Git") == "p:Git.Git" && DirectDownload.Current("p:https://example.com") == "p:https://example.com", "other things stay");

            // Detect what is installed. "winget" is what WinGet thinks.
            Func<string, string, string, ArpEntry> e = (name, version, company) => new ArpEntry { Arp = "x", Name = name, Version = version, Vendor = company };
            Func<string, ArpEntry[], string> present = (winget, all) => { var i = new HashSet<string>(winget.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries), StringComparer.OrdinalIgnoreCase); Detection.Correct(i, all); return string.Join(" ", i.OrderBy(x => x, StringComparer.Ordinal)); };
            const string ts3 = "TeamSpeakSystems.TeamSpeakClient", ts6 = "XPDCJ80KGNRVSS"; var e3 = e("TeamSpeak 3 Client", "3.6.2", "TeamSpeak Systems GmbH"); var e6 = e("TeamSpeak", "6.0.0", "TeamSpeak");
            Is(present("", new[] { e6 }) == ts6 && present(ts3, new[] { e6 }) == ts6, "TeamSpeak 6 is not TeamSpeak 3"); Is(present("", new[] { e3 }) == ts3 && present(ts6, new[] { e3 }) == ts3, "TeamSpeak 3 is not TeamSpeak 6"); Is(present("", new[] { e3, e6 }) == ts3 + " " + ts6, "both TeamSpeak");
            Is(present("Git.Git", new[] { e("TeamSpeak", "6.0.0", "Fremd"), e("TeamSpeak", "5.0", "TeamSpeak") }) == "Git.Git", "foreign TeamSpeak does not count");
            Is(present("", new[] { e("NVIDIA App 11.0.9.603", "11.0.9.603", "NVIDIA Corporation") }) == "direkt:nvidia-app" && present("", new[] { e("NVIDIA App driver settings", "1.0", "NVIDIA Corporation"), e("NVIDIA MessageBus 3 for NvApp", "3", "NVIDIA Corporation"), e("NVIDIA App 1", "1", null) }) == "", "NVIDIA App detected");
            Is(present("", new[] { e("AMD Software", "2026.04.15", "Advanced Micro Devices, Inc.") }) == "direkt:amd-software" && present("", new[] { e("AMD Chipset Software", "8", "Advanced Micro Devices, Inc.") }) == "", "AMD Software detected");
            Is(present("", new[] { e("Roblox Player", "1", "Roblox Corporation") }) == "direkt:roblox" && present("", new[] { e("Roblox Studio", "1", "Roblox Corporation") }) == "", "Roblox detected");
            // Overwolf itself, not CurseForge and not the single apps. The entries are like this in Windows.
            Func<string, string, string, ArpEntry> arp = (key, name, company) => new ArpEntry { Arp = @"ARP\" + key, Name = name, Version = "1.0", Vendor = company };
            var wolf = arp(@"Machine\X86\Overwolf", "Overwolf", "Overwolf Ltd."); var forge = arp(@"User\X64\ca0e291c-abd4-5fc3-b6a0-3d4333eccbd7", "CurseForge 1.341.0-45244", "Overwolf"); var app = arp(@"User\X64\Overwolf_abcdefghijklmnop", "Outplayed", "Overwolf app"); var sameName = arp(@"User\X64\Overwolf_ponmlkjihgfedcba", "Overwolf", "Overwolf app");
            Is(present("", new[] { wolf }) == "direkt:overwolf" && present("", new[] { wolf, forge, app }) == "direkt:overwolf", "Overwolf detected"); Is(present("Overwolf.CurseForge", new[] { forge, app, sameName }) == "Overwolf.CurseForge" && present("direkt:overwolf", new[] { forge, app, sameName, e("Overwolf", "1", "Fremd"), e("Overwolf", "1", null), e("Overwolf Helper", "1", "Overwolf Ltd.") }) == "", "CurseForge, apps and foreign ones are not Overwolf");
            var path3 = InstalledApps.List(new[] { wolf, forge, app }); Is(string.Join("|", path3.Select(p => p.Name)) == "CurseForge 1.341.0-45244|Outplayed|Overwolf" && path3.All(p => !p.Pinned && p.Arp.Length == 1) && path3[2].K == @"d:ARP\Machine\X86\Overwolf" && Winget.RemoveCommand(path3[2].Arp[0]) == "uninstall --id \"ARP\\Machine\\X86\\Overwolf\" --exact --silent", "Overwolf removable on its own");
            // Blitz comes from WinGet, so its match applies.
            Is(Winget.Source("Blitz.Blitz") == "winget" && !DirectDownload.Is("Blitz.Blitz") && present("Blitz.Blitz", new[] { e("Blitz 3.0.41", "3.0.41", "Blitz, Inc.") }) == "Blitz.Blitz" && present("", new[] { wolf }).IndexOf("Blitz") < 0, "Blitz through WinGet");
            Is(DirectDownload.Sources["direkt:overwolf"].version == null && DirectDownload.Sources["direkt:overwolf"].company == "Overwolf Ltd" && DirectDownload.Details("direkt:overwolf").StartsWith(T("Always the latest version, updates itself afterwards.", "Immer die neueste Version, aktualisiert sich danach selbst.")), "Overwolf without a fixed version");
            // OP.GG has the version in its name. The version through Overwolf and namesakes do not count.
            var op = arp(@"User\X64\35c3f6f2-9851-552e-9b8e-cd08ef2d1674", "OP.GG 3.5.2", "OP.GG"); var opWolf = arp(@"User\X64\Overwolf_abcdefghijklmnop", "OP.GG", "OP.GG");
            Is(present("", new[] { op }) == "direkt:opgg" && present("", new[] { e("OP.GG", "3.5.2", "OP.GG Inc.") }) == "direkt:opgg", "OP.GG detected");
            Is(present("direkt:opgg", new[] { opWolf, e("OP.GG", "1", "Fremd"), e("OP.GG", "1", null), e("OP.GG Helper", "1", "OP.GG"), e("OPXGG 3.5.2", "1", "OP.GG") }) == "", "Overwolf edition and foreign ones are not OP.GG");
            Is(Leftovers.Core("OP.GG") == "opgg" && Leftovers.Usable("opgg") && string.Concat(Leftovers.Words("OP.GG 3.5.2", false)) == "OP.GG", "OP.GG in the leftover search");

            // Downloading and checking. The addresses are the real ones, the answers come from this PC. Instead of a start it only counts.
            var baseDir = GitHub.Api; var around = DirectDownload.Redirect; var execute = GitHub.Run; const string id = "direkt:probe"; var real = File.ReadAllBytes(Signed); int boots = 0, code = 0; string started = null; bool same = false, locked = false;
            DirectDownload.Redirect = u => new Uri(baseDir + u.Host + u.PathAndQuery); Signature.Revocation = false;
            GitHub.Run = d => { boots++; started = d; same = File.ReadAllBytes(d).SequenceEqual(real); try { File.WriteAllText(d, "böse"); } catch (IOException) { locked = true; } return code; };
            Func<DirectDownload.Source> fresh = () => DirectDownload.Sources[id] = new DirectDownload.Source { vendor = "Probe", company = "Microsoft Corporation", version = "1", url = "https://eins.example/a.exe", sha256 = Hash(real), hosts = new[] { "eins.example", "zwei.example" }, page = "https://eins.example/" };
            Func<string> run = () => { boots = 0; started = null; FakeWeb.Asked.Clear(); FakeWeb.Shortcuts.Clear(); try { DirectDownload.Install(id, z => { }); return null; } catch (UserError x) { return x.Message; } };
            Func<int> folder = () => Directory.GetDirectories(System.IO.Path.GetTempPath(), "wut-*").Count(o => File.Exists(System.IO.Path.Combine(o, "setup.exe"))); var before = folder();
            Action<string, string, string> no = (what, text, asked) => { var m = run(); Is(m != null && m.Contains(text), what + ": " + m); Is(boots == 0, what + ": nothing started"); Is(string.Join("|", FakeWeb.Asked) == asked, what + ", gefragt: " + string.Join("|", FakeWeb.Asked)); Is(folder() == before, what + ": file deleted"); };
            Func<int, string, string> next = (c, target) => FakeWeb.Json(c, "", "Location: " + target);
            try
            {
                const string a = "/eins.example/a.exe"; var gone = T("no longer offers this file", "bietet diese Datei nicht mehr an"); var signatur = T("signature is missing or not valid", "Signatur fehlt oder ist nicht gültig");
                FakeWeb.Raw = p => Binary(real); fresh(); var r = run(); Is(r == null && boots == 1 && same && locked, "checked file started and locked until then: " + r); Is(FakeWeb.Shortcuts.Count == 0, "no referer"); Is(started != null && !Directory.Exists(System.IO.Path.GetDirectoryName(started)), "folder gone afterwards");
                fresh().sha256 = null; Is(run() == null && boots == 1, "without a fixed checksum the signature counts");
                code = 3010; Is(run() == null, "restart needed is no error"); code = 2; r = run(); Is(r != null && r.Contains("2") && boots == 1 && !Directory.Exists(System.IO.Path.GetDirectoryName(started)), "cancellation in the installer reported: " + r); code = 0;

                fresh().sha256 = new string('0', 64); no("wrong checksum", T("checksum does not match", "Prüfsumme stimmt nicht"), a);
                fresh().company = "Microsoft"; no("wrong signer", "Microsoft Corporation", a); fresh().company = "microsoft corporation"; no("signer compared exactly", "Microsoft Corporation", a);
                var corrupt = (byte[])real.Clone(); corrupt[corrupt.Length / 3] ^= 1; FakeWeb.Raw = p => Binary(corrupt); fresh().sha256 = Hash(corrupt); no("modified file", signatur, a); fresh().sha256 = null; no("modified file without a fixed checksum", signatur, a);
                var without = File.ReadAllBytes(System.Reflection.Assembly.GetExecutingAssembly().Location); FakeWeb.Raw = p => Binary(without); fresh().sha256 = Hash(without); no("file without a signature", signatur, a);

                FakeWeb.Raw = null; foreach (var c in new[] { 404, 403, 410, 500 }) { var k = c; FakeWeb.Reply = p => FakeWeb.Json(k, "nein"); fresh(); no("answer " + c, "HTTP " + c, a); Is(run().Contains(gone), "clear at " + c); }
                FakeWeb.Raw = p => Binary(System.Text.Encoding.UTF8.GetBytes("<html>"), "text/html; charset=utf-8"); fresh(); no("help page instead of the file", gone, a); FakeWeb.Raw = null;
                fresh().url = "https://fremd.example/a.exe"; no("wrong host", "fremd.example", ""); fresh().url = "http://eins.example/a.exe"; no("without https", "http://eins.example", "");
                foreach (var target in new[] { "https://fremd.example/a.exe", "//fremd.example/a.exe", "http://zwei.example/a.exe", "https://zwei.example:444/a.exe", "https://zwei.example@fremd.example/a.exe", "https://x@zwei.example/a.exe", "https://zwei.example.fremd.example/a.exe", "file:///C:/Windows/notepad.exe" }) { var z = target; FakeWeb.Reply = p => next(302, z); fresh(); no("redirect to " + z, gone, a); }
                FakeWeb.Reply = p => next(302, "/a.exe"); fresh(); no("endless redirect", gone, string.Join("|", Enumerable.Repeat(a, 6)));
                FakeWeb.Reply = p => next(301, "https://zwei.example/b.exe"); FakeWeb.Raw = p => p == "/zwei.example/b.exe" ? Binary(real) : null; fresh(); r = run(); Is(r == null && boots == 1 && string.Join("|", FakeWeb.Asked) == a + "|/zwei.example/b.exe", "allowed redirect: " + r);
                FakeWeb.Raw = null; DirectDownload.Redirect = u => new Uri("http://127.0.0.1:1/"); fresh(); no("no network", T("can't be reached", "nicht erreichbar"), ""); DirectDownload.Redirect = u => new Uri(baseDir + u.Host + u.PathAndQuery);

                // Packed answers as Overwolf always sends them. The unpacked data counts.
                Func<byte[], string, long, byte[]> raw = (b, kind, length) => System.Text.Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\nContent-Type: application/octet-stream\r\n" + (kind == null ? "" : "Content-Encoding: " + kind + "\r\n") + (length < 0 ? "" : "Content-Length: " + length + "\r\n") + "Connection: close\r\n\r\n").Concat(b).ToArray();
                var small = Packed(real); Is(small.Length < real.Length, "sample is smaller when packed"); var lines = new List<string>(); var target2 = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "wut-test-" + Guid.NewGuid().ToString("N"));
                foreach (var kind in new[] { "gzip", "GZIP", "x-gzip" }) { var k = kind; FakeWeb.Raw = p => raw(small, k, small.Length); fresh(); r = run(); Is(r == null && boots == 1 && same, "packed answer (" + kind + ") unpacked, checksum and signature are right: " + r); }
                FakeWeb.Raw = p => raw(small, "gzip", -1); fresh(); r = run(); Is(r == null && boots == 1 && same, "packed without a stated size: " + r);
                FakeWeb.Raw = p => raw(real, "identity", real.Length); fresh(); r = run(); Is(r == null && boots == 1 && same, "not packed with identity: " + r);
                FakeWeb.Raw = p => raw(small, null, small.Length); fresh().sha256 = null; no("packed but not announced", signatur, a);
                FakeWeb.Raw = p => raw(small, "gzip", small.Length); fresh().sha256 = Hash(small); no("checksum of the packed data does not count", T("checksum does not match", "Prüfsumme stimmt nicht"), a); fresh().company = "Fremd"; no("packed, wrong signer", "Microsoft Corporation", a);
                var corruptSmall = Packed(corrupt); FakeWeb.Raw = p => raw(corruptSmall, "gzip", corruptSmall.Length); fresh().sha256 = null; no("packed, modified file", signatur, a);

                // Progress: never above 100 %, and the packed size is not shown as the file size.
                Func<List<int>> percent = () => lines.Select(z => int.Parse(Regex.Match(z, @"(\d+) ?%").Groups[1].Value)).ToList();
                foreach (var pack in new[] { true, false })
                {
                    // Easy to pack at the front, not packable at the back: this way packed and unpacked amounts drift far apart.
                    var much = new byte[3000000]; var random = new byte[600000]; new Random(7).NextBytes(random); random.CopyTo(much, much.Length - random.Length); var b = pack ? Packed(much) : much; FakeWeb.Raw = p => raw(b, pack ? "gzip" : null, b.Length); lines.Clear();
                    try { DirectDownload.Load(fresh(), target2, lines.Add); Is(File.ReadAllBytes(target2).SequenceEqual(much), "content is right, packed: " + pack); } finally { File.Delete(target2); }
                    var w = percent(); Is(w.Count > 1 && w.All(x => x >= 0 && x <= 100) && w.Last() == 100 && w.Zip(w.Skip(1), (x, y) => x < y).All(x => x), "progress rises to 100 %, packed: " + pack + ": " + string.Join(" ", w));
                    Is(lines.All(z => z.EndsWith(MainWindow.Size(much.Length)) == !pack && (!pack || !z.Contains("B"))), "size only if it is right, packed: " + pack + ": " + lines.Last());
                }

                // Too large: the download ends at the limit instead of filling the disk.
                var limit = DirectDownload.Limit; Is(limit > 400L << 20, "space for the real installers");
                try
                {
                    var bomb = Packed(new byte[20000000]); DirectDownload.Limit = 1000000; var tooLarge = T("is larger than", "ist größer als"); Is(bomb.Length < 100000, "tiny when packed");
                    foreach (var length in new[] { bomb.Length, -1 }) { var n = length; FakeWeb.Raw = p => raw(bomb, "gzip", n); fresh(); no("unpacked file too large", tooLarge, a); }
                    try { DirectDownload.Load(fresh(), target2, z => { }); Is(false, "downloaded too large"); } catch (UserError x) { Is(x.Message.Contains(tooLarge) && new FileInfo(target2).Length <= DirectDownload.Limit, "stopped at the limit: " + new FileInfo(target2).Length); } finally { File.Delete(target2); }
                    FakeWeb.Raw = p => Binary(new byte[1000001]); fresh(); no("file too large, not packed", tooLarge, a);
                    DirectDownload.Limit = real.Length; FakeWeb.Raw = p => raw(small, "gzip", small.Length); fresh(); Is(run() == null && boots == 1, "allowed exactly at the limit"); DirectDownload.Limit--; fresh(); no("one byte too many", tooLarge, a);
                }
                finally { DirectDownload.Limit = limit; }

                // Cancelled or damaged. Without a checksum and with a matching length it only shows on unpacking.
                var half = T("incomplete or damaged", "unvollständig oder beschädigt");
                foreach (var remainder in new[] { small.Length - 1, small.Length - 4, small.Length - 8, small.Length - 9, small.Length / 2, 12, 5, 0 }) foreach (var length in new[] { remainder, -1 })
                    { var part = small.Take(remainder).ToArray(); var n = length; FakeWeb.Raw = p => raw(part, "gzip", n); fresh().sha256 = null; no("cut off after " + remainder + " of " + small.Length + ", length " + length, half, a); }
                { var part = small.Take(small.Length / 2).ToArray(); FakeWeb.Raw = p => raw(part, "gzip", small.Length); fresh().sha256 = null; no("connection breaks off", "", a); }
                FakeWeb.Raw = p => raw(real, "gzip", real.Length); fresh().sha256 = null; no("announced as packed but is not", half, a);
                var wrong = (byte[])small.Clone(); wrong[small.Length - 6] ^= 1; FakeWeb.Raw = p => raw(wrong, "gzip", wrong.Length); fresh().sha256 = null; no("wrong checksum in the packed part", half, a);

                // Overwolf's way: redirect on the same host, then packed. Overwolf has to be the signer.
                const string ow = "direkt:overwolf"; var oq = DirectDownload.Sources[ow]; var offerCompany = oq.company; const string owFile = "/download.overwolf.com/installer/prod/0a1b/OverwolfInstaller.exe"; FakeWeb.Reply = p => next(302, "https://download.overwolf.com/installer/prod/0a1b/OverwolfInstaller.exe"); FakeWeb.Raw = p => p == owFile ? raw(small, "gzip", small.Length) : null;
                Func<string> owRun = () => { boots = 0; FakeWeb.Asked.Clear(); try { DirectDownload.Install(ow, z => { }); return null; } catch (UserError x) { return x.Message; } };
                r = owRun(); Is(r != null && r.Contains("Microsoft Corporation") && r.Contains("Overwolf Ltd") && boots == 0, "Overwolf only with its own signature: " + r);
                try { oq.company = "Microsoft Corporation"; r = owRun(); Is(r == null && boots == 1 && same && string.Join("|", FakeWeb.Asked) == "/download.overwolf.com/install/Download|" + owFile, "Overwolf downloaded: " + r + " " + string.Join("|", FakeWeb.Asked)); } finally { oq.company = offerCompany; }
                FakeWeb.Raw = null;

                // OP.GG's way: from op.gg to the download host, with real spaces in the redirect.
                var pq = DirectDownload.Sources["direkt:opgg"]; var packageCompany = pq.company; const string opFile = "/desktop-patch.op.gg/update/general/OP.GG%20Setup%203.5.2.exe"; FakeWeb.Reply = p => next(302, "https://desktop-patch.op.gg/update/general/OP.GG Setup 3.5.2.exe"); FakeWeb.Raw = p => p == opFile ? Binary(real) : null;
                Func<string> opRun = () => { boots = 0; FakeWeb.Asked.Clear(); try { DirectDownload.Install("direkt:opgg", z => { }); return null; } catch (UserError x) { return x.Message; } };
                r = opRun(); Is(r != null && r.Contains("Microsoft Corporation") && r.Contains("OP.GG") && boots == 0, "OP.GG only with its own signature: " + r);
                try { pq.company = "Microsoft Corporation"; r = opRun(); Is(r == null && boots == 1 && same && string.Join("|", FakeWeb.Asked) == "/op.gg/desktop/download/latest|" + opFile, "OP.GG downloaded: " + r + " " + string.Join("|", FakeWeb.Asked)); } finally { pq.company = packageCompany; }
                FakeWeb.Raw = null;

                // The real entries: only AMD gets the referer. If the file is missing, AMD redirects to a help page.
                FakeWeb.Reply = p => next(302, "https://www.amd.com/en/resources/support-articles/faqs/download-incomplete.html");
                foreach (var x in new[] { "direkt:nvidia-app", "direkt:amd-software", "direkt:roblox", "direkt:overwolf", "direkt:opgg" }) { FakeWeb.Shortcuts.Clear(); FakeWeb.Asked.Clear(); boots = 0; r = null; try { DirectDownload.Install(x, z => { }); } catch (UserError y) { r = y.Message; } Is(r != null && r.Contains("www.amd.com") && boots == 0 && FakeWeb.Asked.Count == 1, "foreign help page: " + x + ": " + r); Is(string.Join("|", FakeWeb.Shortcuts) == (x == "direkt:amd-software" ? "https://www.amd.com/" : ""), "referer: " + x + " " + string.Join("|", FakeWeb.Shortcuts)); }
            }
            finally { DirectDownload.Sources.Remove(id); DirectDownload.Redirect = around; GitHub.Run = execute; Signature.Revocation = true; FakeWeb.Raw = null; FakeWeb.Reply = FakeWeb.DefaultValue; }
        }

        static void Folder()
        {
            var o = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "wut-" + Guid.NewGuid().ToString("N")); var target = o + "-ziel";
            Directory.CreateDirectory(o + @"\alt"); Directory.CreateDirectory(target);
            try
            {
                File.WriteAllText(o + @"\alt\a.txt", "12345"); File.WriteAllText(o + @"\neu.txt", "123"); File.WriteAllText(target + @"\wichtig.txt", "x");
                var earlier = DateTime.Now.AddDays(-5); File.SetCreationTime(o + @"\alt\a.txt", earlier); File.SetLastWriteTime(o + @"\alt\a.txt", earlier); File.SetCreationTime(target + @"\wichtig.txt", earlier); File.SetLastWriteTime(target + @"\wichtig.txt", earlier);
                Is(Runner.Start(Runner.System32("cmd.exe"), "/c mklink /J \"" + o + "\\link\" \"" + target + "\"", null).Code == 0, "shortcut created");
                Directory.SetCreationTime(o + @"\alt", earlier); var until = DateTime.Now.AddDays(-1);
                Is(Cleanup.Go(o, "*", until, false) == 5, "measuring"); Cleanup.Go(o, "*", until, true);
                var exe = o + @"\WindowsUtilityTools (1) – Kopie & ä.exe"; // on the user's side the file may have any name
                File.WriteAllText(exe, "alt"); File.WriteAllText(exe + ".neu", "neu");
                var hash = "sha256:" + BitConverter.ToString(System.Security.Cryptography.SHA256.Create().ComputeHash(System.Text.Encoding.UTF8.GetBytes("neu"))).Replace("-", "").ToLowerInvariant();
                bool wrong = false; try { GitHub.Check(new GitHub.Asset { digest = "sha256:" + new string('0', 64) }, exe + ".neu", FileShare.Read).Dispose(); } catch (InvalidOperationException) { wrong = true; } Is(wrong, "wrong checksum rejected");
                using (GitHub.Check(new GitHub.Asset { digest = hash }, exe + ".neu", FileShare.Read | FileShare.Delete)) { bool closed = false; try { File.WriteAllText(exe + ".neu", "böse"); } catch (IOException) { closed = true; } Is(closed, "checked file locked"); SelfUpdate.Swap(exe, exe + ".neu"); }
                Is(File.ReadAllText(exe) == "neu" && File.ReadAllText(exe + ".alt") == "alt", "update swapped");
                bool missing = false; try { SelfUpdate.Swap(exe, exe + ".gibtsnicht"); } catch (IOException) { missing = true; } Is(missing && File.ReadAllText(exe) == "neu", "failed swap resets");
                Is(!Directory.Exists(o + @"\alt") && File.Exists(o + @"\neu.txt"), "only old things deleted"); Is(File.Exists(target + @"\wichtig.txt"), "links not entered");
            }
            finally { if (Directory.Exists(o + @"\link")) Directory.Delete(o + @"\link"); Directory.Delete(o, true); Directory.Delete(target, true); }
        }

        // ---------- Startup ----------
        // Only sample keys and sample folders. The real startup is never changed here.
        static StartupLocation[] SampleLocations(string baseDir, string folder)
        {
            return new[] { new StartupLocation { FullPath = baseDir + @"\Run", Approval = baseDir + @"\Frei\Run", Source = () => T("Only for you", "Nur für dich") }, new StartupLocation { Folder = folder, Approval = baseDir + @"\Frei\StartupFolder", Source = () => T("Startup folder", "Autostart-Ordner") } };
        }
        static void Link(string file, string target, string arguments = "")
        {
            var t = Type.GetTypeFromProgID("WScript.Shell"); var sh = Activator.CreateInstance(t); var invoke = System.Reflection.BindingFlags.InvokeMethod; var apply = System.Reflection.BindingFlags.SetProperty;
            var l = t.InvokeMember("CreateShortcut", invoke, null, sh, new object[] { file }); l.GetType().InvokeMember("TargetPath", apply, null, l, new object[] { target }); l.GetType().InvokeMember("Arguments", apply, null, l, new object[] { arguments }); l.GetType().InvokeMember("Save", invoke, null, l, null);
        }
        // A shortcut by hand: "network" with a share instead of a path, "environment" with a path including a variable.
        static byte[] Link(int attributes, string network = null, string environment = null)
        {
            var m = new MemoryStream(); var w = new BinaryWriter(m); w.Write(76); w.Write(new Guid("00021401-0000-0000-C000-000000000046").ToByteArray()); w.Write(attributes | (network != null ? 2 : 0) | (environment != null ? 0x200 : 0)); w.Write(new byte[52]);
            if (network != null) { var n = System.Text.Encoding.Default.GetBytes(network + "\0"); w.Write(28 + 20 + n.Length); w.Write(28); w.Write(2); w.Write(0); w.Write(0); w.Write(28); w.Write(0); w.Write(new byte[20]); w.Write(n); }
            if (environment != null) { w.Write(788); w.Write(0xA0000001); w.Write(new byte[260]); var u = new byte[520]; System.Text.Encoding.Unicode.GetBytes(environment).CopyTo(u, 0); w.Write(u); }
            w.Write(0); return m.ToArray();
        }

        static void StartCheck()
        {
            var o = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "wut start " + Guid.NewGuid().ToString("N")); var deep = o + @"\Mein Programm (x86)"; Directory.CreateDirectory(deep); var exe = deep + @"\Probe App.exe"; var gone = deep + @"\Fehlt hier.exe";
            foreach (var x in new[] { exe, deep + @"\ohne.cmd", deep + @"\bib liothek.dll", deep + @"\skript.ps1", deep + @"\skript.vbs" }) File.WriteAllText(x, "x");
            Action<string, Finding, string> isMatch = (b, expected, what) => { var p = Startup.Command(b); Is(p.State == expected && (expected == Finding.Good) == (p.Reason == null) && (expected != Finding.Good || File.Exists(p.Exe) || Directory.Exists(p.Exe)), "startup, " + what + ": " + p.State + (p.Reason == null ? "" : ", " + p.Reason())); };
            Action<string, string> good = (b, what) => isMatch(b, Finding.Good, what), broken = (b, what) => isMatch(b, Finding.Broken, what), isOpen = (b, what) => isMatch(b, Finding.Open, what);
            var free = "ZYXWVUTSRQPONMLKJIHGFED".First(c => new DriveInfo(c.ToString()).DriveType == DriveType.NoRootDirectory);
            try
            {
                // Spellings
                good("\"" + exe + "\"", "with quotation marks"); good("\"" + exe + "\" --leise \"C:\\gibt es nicht\"", "with arguments"); good(exe, "spaces without quotation marks"); good(exe + " --leise /x:\"a b\" http://probe", "without quotation marks with arguments"); good("  " + exe + "  ", "white space outside"); good(exe.Replace('\\', '/'), "slashes"); good(exe.ToUpperInvariant() + "/hintergrund", "argument directly after it"); good(deep + @"\ohne", "without an extension"); good("\"" + exe, "quotation mark not closed"); good("\"" + exe + " -x\"", "argument inside the quotation marks"); good(deep, "Ordner"); good(@"\\?\" + exe, "long path");
                Is(Startup.Command("\"" + exe + "\" -x").Exe == exe && Startup.Command(exe + " -x").Exe == exe, "path from the command");
                broken("\"" + gone + "\" -x", "file missing"); broken(gone + " -x", "file missing, without quotation marks"); broken(deep + @"\fehlt.exe /a:b", "folder on the way is not a find"); broken(o + @"\nichts\da\x.exe", "whole folder missing"); Is(Startup.Command(gone + " -x").Reason() == T("File not found: ", "Datei nicht gefunden: ") + gone, "reason only states the file");
                foreach (var b in new[] { "", "   ", "\"\"", " \" \" ", null }) broken(b, "leer");
                // Environment variables
                Environment.SetEnvironmentVariable("WUTPROBE", deep); good(@"%WUTPROBE%\Probe App.exe -x", "Variable"); good("\"%wutprobe%\\Probe App.exe\"", "variable in quotation marks"); broken(@"%WUTPROBE%\weg.exe", "variable, file missing"); isOpen(@"%WUTGIBTSNICHT%\x.exe", "unknown variable"); isOpen(@"C:\%WUTGIBTSNICHT%\x.exe", "unknown variable in the middle of the path");
                // Only a name
                foreach (var b in new[] { "notepad.exe", "notepad", "NOTEPAD.EXE C:\\x.txt", "\"notepad.exe\" -x", "explorer.exe shell:AppsFolder\\Probe_1!App", "rundll32", "cmd", "powershell" }) good(b, "only name " + b);
                var old = Environment.GetEnvironmentVariable("PATH"); try { Environment.SetEnvironmentVariable("PATH", old + ";" + deep); good("\"Probe App.exe\" -x", "Suchpfad"); good("ohne /x", "search path without an extension"); Environment.SetEnvironmentVariable("PATH", old + @";\\wut-probe.invalid\x"); isOpen("wut-gibt-es-nicht.exe", "network in the search path"); } finally { Environment.SetEnvironmentVariable("PATH", old); }
                var name = Startup.Command("wut-gibt-es-nicht.exe -x"); Is(name.State != Finding.Good && name.Reason().Contains("wut-gibt-es-nicht.exe"), "unknown name not good");
                using (var k = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths")) foreach (var n in k.GetSubKeyNames()) { var v = RegistryAccess.Read(@"HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths\" + n, "") as string; if (v == null || !File.Exists(Environment.ExpandEnvironmentVariables(v).Trim('"'))) continue; good(n + " -x", "App Paths"); break; }
                // Programs that only start another one
                good("rundll32.exe \"" + deep + "\\bib liothek.dll\",Start 1", "rundll32"); good("rundll32 " + deep + @"\bib liothek.dll,Start", "rundll32 without quotation marks"); good("rundll32.exe shell32.dll,Control_RunDLL", "rundll32 with a name"); broken(@"%windir%\system32\rundll32.exe " + deep + @"\weg.dll,Start", "rundll32, dll missing"); good("rundll32.exe " + deep + @"\weg,Start", "rundll32, cannot be determined safely");
                good("cmd /c \"" + deep + "\\ohne.cmd\"", "cmd"); good("cmd.exe /d /c start \"\" /min \"" + exe + "\" -x", "cmd start"); broken("cmd /c start \"\" \"" + gone + "\"", "cmd start, file missing"); broken("cmd.exe /q /c \"\"" + gone + "\" -x\"", "cmd, file missing"); foreach (var b in new[] { "cmd /c del \"" + gone + "\"", "cmd /c \"" + gone + "\" & echo x", "cmd /c if exist " + gone + " echo", "cmd /k", "cmd /c start \"" + gone + "\"" }) good(b, "cmd, cannot be determined safely");
                good("powershell -NoProfile -ExecutionPolicy Bypass -File \"" + deep + "\\skript.ps1\" -a", "PowerShell"); broken("powershell.exe -WindowStyle Hidden -ExecutionPolicy Bypass -File " + deep + @"\weg.ps1", "PowerShell, script missing"); good("powershell -Command \"& '" + gone + "' -File C:\\weg.ps1\"", "PowerShell with a command"); good("powershell -File skript.ps1", "PowerShell, relative path"); good("wscript.exe //B \"" + deep + "\\skript.vbs\"", "wscript"); broken("wscript //B //Nologo \"" + deep + "\\weg.vbs\"", "wscript, script missing"); isOpen("wscript \"" + free + ":\\x.vbs\"", "wscript on a missing drive");
                // 32 and 64 bit: what is only in the other folder never counts as broken.
                var s64 = Environment.SystemDirectory; var s32 = Environment.GetFolderPath(Environment.SpecialFolder.SystemX86); Func<string, string, string> only = (a, b) => System.IO.Path.GetFileName(Directory.GetFiles(a, "*.exe").First(x => !File.Exists(b + "\\" + System.IO.Path.GetFileName(x))));
                good("\"" + s64 + "\\" + only(s64, s32) + "\"", "System32 not redirected"); good(s32 + "\\" + only(s32, s64), "SysWOW64"); isOpen("\"" + s64 + "\\" + only(s32, s64) + "\"", "only in SysWOW64"); isOpen(s32 + "\\" + only(s64, s32), "only in System32"); isOpen(@"%windir%\Sysnative\notepad.exe", "Sysnative"); broken(s64 + @"\wut-gibt-es-nicht.exe", "in no system folder");
                var p32 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86); var p64 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles); var file = Directory.GetDirectories(p32).SelectMany(x => { try { return Directory.GetFiles(x, "*.exe", SearchOption.AllDirectories); } catch (UnauthorizedAccessException) { return new string[0]; } }).FirstOrDefault(x => !File.Exists(p64 + x.Substring(p32.Length)));
                if (file != null) isOpen("\"%ProgramFiles%" + file.Substring(p32.Length) + "\"", "%ProgramFiles% from a 32-bit program");
                // Store and addresses
                foreach (var b in new[] { "shell:AppsFolder\\Probe_1!App", "ms-settings:about", "probe://start?a=b", "https://example.org/a b" }) isOpen(b, "Adresse"); var alias = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData) + @"\Microsoft\WindowsApps"; foreach (var x in Directory.Exists(alias) ? Directory.GetFiles(alias, "*.exe").Take(2) : new string[0]) good("\"" + x + "\" -x", "execution alias");
                // Network, missing drive, incomplete, no access, redirection
                var timer = System.Diagnostics.Stopwatch.StartNew(); isOpen(@"\\wut-probe.invalid\freigabe\x.exe -a", "Netzwerkpfad"); isOpen("\"\\\\wut-probe.invalid\\frei gabe\\x.exe\"", "network path in quotation marks"); isOpen(@"\\?\UNC\wut-probe.invalid\x\x.exe", "long network path"); Is(timer.ElapsedMilliseconds < 500, "network paths are not touched: " + timer.ElapsedMilliseconds + " ms");
                isOpen(free + @":\Programme\x.exe", "drive missing"); isOpen("\"" + free + ":\\x y\\x.exe\" -a", "drive missing, with quotation marks"); isOpen(@"ordner\x.exe", "relative path"); isOpen(@"C:x.exe", "path without a root"); isOpen(@"\x\y.exe", "path without a drive");
                Directory.CreateDirectory(o + @"\ziel"); Is(Runner.Start(Runner.System32("cmd.exe"), "/c mklink /J \"" + o + "\\link\" \"" + o + "\\ziel\"", null).Code == 0, "shortcut created"); Directory.Delete(o + @"\ziel"); isOpen("\"" + o + "\\link\\x.exe\"", "folder points somewhere else");
                var closed = o + @"\zu"; Directory.CreateDirectory(closed + @"\innen"); var rule = new System.Security.AccessControl.FileSystemAccessRule(new System.Security.Principal.SecurityIdentifier("S-1-1-0"), System.Security.AccessControl.FileSystemRights.ReadAndExecute, System.Security.AccessControl.AccessControlType.Deny); var gate = Directory.GetAccessControl(closed + @"\innen"); gate.AddAccessRule(rule); Directory.SetAccessControl(closed + @"\innen", gate);
                try { var p = Startup.Command("\"" + closed + "\\innen\\x.exe\""); Is(p.State != Finding.Good, "locked folder not good"); File.WriteAllText(o + @"\gesperrt.lnk", "x"); using (new FileStream(o + @"\gesperrt.lnk", FileMode.Open, FileAccess.Read, FileShare.None)) Is(Startup.Check(new StartupEntry { Name = "gesperrt.lnk", FilePath = o + @"\gesperrt.lnk" }).State == Finding.Open, "locked file cannot be checked"); } finally { gate.RemoveAccessRule(rule); Directory.SetAccessControl(closed + @"\innen", gate); }

                // Shortcuts, once created by Windows and once by hand.
                Func<string, CheckResult> link = x => Startup.Check(new StartupEntry { Name = x, FilePath = o + "\\" + x }); Action<string, Finding, string> lnk = (x, expected, what) => { var p = link(x); Is(p.State == expected, "shortcut, " + what + ": " + p.State + (p.Reason == null ? "" : ", " + p.Reason())); };
                var around = deep + @"\Größe ß.exe"; File.WriteAllText(around, "x"); File.WriteAllText(gone, "x"); Link(o + @"\a.lnk", exe, "-x"); Link(o + @"\b.lnk", around); Link(o + @"\c.lnk", gone); Link(o + @"\d.lnk", deep); Link(o + @"\e.lnk", Runner.System32("wscript.exe"), "\"" + deep + "\\weg.vbs\""); lnk("c.lnk", Finding.Good, "target there"); File.Delete(gone);
                lnk("a.lnk", Finding.Good, "target with spaces"); lnk("b.lnk", Finding.Good, "target with umlauts"); lnk("c.lnk", Finding.Broken, "target missing"); lnk("d.lnk", Finding.Good, "Ordner"); lnk("e.lnk", Finding.Broken, "script behind it missing"); Is(link("c.lnk").Reason() == T("The target of the shortcut is missing: ", "Das Ziel der Verknüpfung fehlt: ") + gone, "reason states the target: " + link("c.lnk").Reason());
                File.WriteAllBytes(o + @"\f.lnk", new byte[0]); lnk("f.lnk", Finding.Broken, "leer"); File.WriteAllText(o + @"\g.lnk", new string('x', 200)); lnk("g.lnk", Finding.Broken, "not a shortcut"); File.WriteAllBytes(o + @"\h.lnk", File.ReadAllBytes(o + @"\c.lnk").Take(90).ToArray()); lnk("h.lnk", Finding.Open, "abgeschnitten");
                Func<byte[], Finding> raw = b => Startup.Shortcut(b).State; Is(raw(Link(0)) == Finding.Open, "shortcut without a file target"); Is(raw(Link(0x1000, null, @"C:\wut-weg\x.exe")) == Finding.Open, "shortcut by Windows Installer"); Is(raw(Link(0, @"\\wut-probe.invalid\x")) == Finding.Open, "shortcut into the network"); Is(raw(Link(0, null, @"%WUTPROBE%\Probe App.exe")) == Finding.Good && raw(Link(0, null, @"%WUTPROBE%\weg.exe")) == Finding.Broken && raw(Link(0, null, @"%WUTNICHT%\x.exe")) == Finding.Open && raw(Link(0, null, free + @":\x.exe")) == Finding.Open, "shortcut with a variable");
            }
            finally { Environment.SetEnvironmentVariable("WUTPROBE", null); if (Directory.Exists(o + @"\link")) Directory.Delete(o + @"\link"); Directory.Delete(o, true); }
        }

        static void StartupDelete()
        {
            var o = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "wut-" + Guid.NewGuid().ToString("N")); var folder = o + @"\Startup"; Directory.CreateDirectory(folder); var storage = Startup.Storage; Startup.Storage = o + @"\Ablage"; var s = B + @"\Start"; var run = s + @"\Run"; var free = s + @"\Frei\Run"; var approvalKey = s + @"\Frei\StartupFolder";
            Func<List<StartupEntry>> read = () => Startup.Read(SampleLocations(s, folder)); Func<string, StartupEntry> e = n => read().FirstOrDefault(x => x.Name == n); Func<Action, string> error = a => { try { a(); return null; } catch (InvalidOperationException x) { return x.Message; } };
            Func<string, string, string> raw = (p, n) => { var r = RegistryAccess.ReadRaw(p, n); return r == null ? null : r.Stamp; };
            try
            {
                var program = o + @"\Programm.exe"; File.WriteAllText(program, "x"); RegistryAccess.Write(run, "Gut", "\"" + program + "\" -x", RegistryValueKind.String); RegistryAccess.Write(run, "Weg", @"%TEMP%\wut-gibt-es-nicht\x.exe", RegistryValueKind.ExpandString); RegistryAccess.Write(run, "Leer", "", RegistryValueKind.String); RegistryAccess.Write(run, "Zahl", 7, RegistryValueKind.DWord); RegistryAccess.Write(run, "Netz", @"\\wut-probe.invalid\x\x.exe", RegistryValueKind.String); RegistryAccess.Write(run, "Mehrere", new[] { "a", "b" }, RegistryValueKind.MultiString);
                // Crooked bytes: odd length, no end, remains after the end.
                var crooked = new RawValue { Kind = 2, Data = System.Text.Encoding.Unicode.GetBytes(@"%TEMP%\wut-weg\y.exe" + "\0Rest").Concat(new byte[] { 65 }).ToArray() }; RegistryAccess.WriteRaw(run, "Krumm", crooked); RegistryAccess.Write(free, "Weg", Startup.Value(false), RegistryValueKind.Binary); RegistryAccess.Write(free, "Fremd", new byte[] { 2 }, RegistryValueKind.Binary);
                File.WriteAllText(folder + @"\desktop.ini", "x"); File.WriteAllText(folder + @"\Notiz.txt", "Inhalt"); File.WriteAllText(o + @"\Ziel.exe", "x"); Link(folder + @"\Kaputt.lnk", o + @"\Ziel.exe"); File.Delete(o + @"\Ziel.exe");
                var l = read(); Func<Finding, string> with = b => string.Join(" ", l.Where(x => x.State == b).Select(x => x.Name)); Is(with(Finding.Good) == "Gut Notiz.txt" && with(Finding.Broken) == "Kaputt.lnk Krumm Leer Weg Zahl" && with(Finding.Open) == "Mehrere Netz", "entries detected: " + with(Finding.Good) + " / " + with(Finding.Broken) + " / " + with(Finding.Open)); Is(!e("Weg").On && e("Gut").On && e("Krumm").Command == @"%TEMP%\wut-weg\y.exe", "on, off and command");
                Is(l.All(x => x.Name.Length > 0), "default value without content is missing"); RegistryAccess.Write(run, "", program, RegistryValueKind.String); Is(e("") == null, "intact default value not shown, as before"); RegistryAccess.Write(run, "", @"C:\wut-weg\x.exe", RegistryValueKind.String); Is(e("") != null && e("").Broken && e("").Display == T("(Default)", "(Standard)"), "broken default value shown"); Startup.Delete(e(""), "s0"); Is(e("") == null && raw(run, "") == null, "default value deleted");

                // Delete and bring back: exactly this value, bytes and switch unchanged.
                foreach (var n in new[] { "Weg", "Krumm", "Leer", "Zahl", "Gut", "Mehrere" })
                {
                    var before = Content(run); var approvalBefore = Content(free); var w = raw(run, n); Startup.Delete(e(n), "s1"); Is(raw(run, n) == null && raw(free, n) == null && File.Exists(program), "deleted: " + n); Is(Content(run) != before && Content(run).Split('\n').Length < before.Split('\n').Length && raw(free, "Fremd") != null, "only this entry: " + n);
                    Startup.Fetch("s1"); Is(raw(run, n) == w && Content(run) == before && Content(free) == approvalBefore, "back exactly the same: " + n); Is(Startup.BackedUp("s1") == null && error(() => Startup.Fetch("s1")) != null, "backup used up: " + n);
                }
                // Only empty the key, never remove it.
                RegistryAccess.Write(s + @"\Allein", "Eins", "", RegistryValueKind.String); Startup.Delete(Startup.Read(new[] { new StartupLocation { FullPath = s + @"\Allein", Approval = s + @"\AlleinFrei", Source = () => "" } }).Single(), "s2"); Is(RegistryAccess.Exists(s + @"\Allein") && !RegistryAccess.Exists(s + @"\AlleinFrei"), "key stays, nothing new created"); Startup.Fetch("s2"); Is((string)RegistryAccess.Read(s + @"\Allein", "Eins") == "" && !RegistryAccess.Exists(s + @"\AlleinFrei"), "last entry back");

                // Changed, disappeared, all right again: stop.
                var old = e("Weg"); RegistryAccess.Write(run, "Weg", @"%TEMP%\wut-gibt-es-nicht\x.exe", RegistryValueKind.String); var m = error(() => Startup.Delete(old, "s3")); Is(m != null && m.Contains(T("has changed in the meantime", "hat sich inzwischen geändert")) && RegistryAccess.Read(run, "Weg") != null && Startup.BackedUp("s3") == null, "different type counts as changed: " + m); RegistryAccess.Write(run, "Weg", @"%TEMP%\wut-gibt-es-nicht\x.exe", RegistryValueKind.ExpandString);
                old = e("Leer"); RegistryAccess.Write(run, "Leer", program, RegistryValueKind.String); Is(error(() => Startup.Delete(old, "s3")) != null && (string)RegistryAccess.Read(run, "Leer") == program, "changed command stays"); old = e("Leer"); RegistryAccess.DeleteValue(run, "Leer"); m = error(() => Startup.Delete(old, "s3")); Is(m != null && m.Contains(T("no longer exists", "gibt es nicht mehr")), "disappeared entry: " + m);
                RegistryAccess.Write(run, "Spät", o + @"\spaet.exe", RegistryValueKind.String); old = e("Spät"); File.WriteAllText(o + @"\spaet.exe", "x"); m = error(() => Startup.Delete(old, "s3")); Is(old.Broken && m != null && m.Contains(T("no longer broken", "nicht mehr defekt")) && RegistryAccess.Read(run, "Spät") != null, "no longer broken: " + m);
                // Same name on bringing back: overwrite nothing, the backup stays.
                Startup.Delete(e("Gut"), "s4"); RegistryAccess.Write(run, "Gut", "neu", RegistryValueKind.String); RegistryAccess.Write(free, "Gut", new byte[] { 3 }, RegistryValueKind.Binary); m = error(() => Startup.Fetch("s4")); Is(m != null && (string)RegistryAccess.Read(run, "Gut") == "neu" && ((byte[])RegistryAccess.Read(free, "Gut"))[0] == 3 && Startup.BackedUp("s4") != null, "entry with the same name stays: " + m);

                // Files
                var file = folder + @"\Notiz.txt"; var time = new DateTime(2026, 1, 2, 3, 4, 5, DateTimeKind.Utc); File.SetLastWriteTimeUtc(file, time); File.SetAttributes(file, FileAttributes.ReadOnly); RegistryAccess.Write(approvalKey, "Notiz.txt", Startup.Value(false), RegistryValueKind.Binary); var switches = raw(approvalKey, "Notiz.txt");
                Startup.Delete(e("Notiz.txt"), "s5"); Is(!File.Exists(file) && raw(approvalKey, "Notiz.txt") == null && File.Exists(folder + @"\Kaputt.lnk") && File.Exists(folder + @"\desktop.ini") && File.Exists(Startup.Storage + @"\s5"), "only this file deleted and stored");
                File.WriteAllText(file, "neu"); m = error(() => Startup.Fetch("s5")); Is(m != null && File.ReadAllText(file) == "neu" && raw(approvalKey, "Notiz.txt") == null, "file with the same name stays: " + m); File.Delete(file);
                Startup.Fetch("s5"); Is(File.ReadAllText(file) == "Inhalt" && File.GetLastWriteTimeUtc(file) == time && (File.GetAttributes(file) & FileAttributes.ReadOnly) != 0 && raw(approvalKey, "Notiz.txt") == switches && !File.Exists(Startup.Storage + @"\s5"), "file, time, write protection and switch back"); File.SetAttributes(file, FileAttributes.Normal);
                Startup.Delete(e("Notiz.txt"), "s6"); File.SetAttributes(Startup.Storage + @"\s6", FileAttributes.Normal); File.WriteAllText(Startup.Storage + @"\s6", "fremd"); m = error(() => Startup.Fetch("s6")); Is(m != null && !File.Exists(file), "modified backup not brought back: " + m); File.Delete(Startup.Storage + @"\s6"); Is(error(() => Startup.Fetch("s6")) != null, "missing backup reported");
                old = e("Kaputt.lnk"); File.SetLastWriteTimeUtc(old.FilePath, time); Is(error(() => Startup.Delete(old, "s7")) != null && File.Exists(old.FilePath), "changed file stays"); old = e("Kaputt.lnk"); using (new FileStream(old.FilePath, FileMode.Open, FileAccess.Read, FileShare.Read)) { bool closed = false; try { Startup.Delete(old, "s7"); } catch (IOException) { closed = true; } Is(closed && File.Exists(old.FilePath) && Startup.BackedUp("s7") == null && !File.Exists(Startup.Storage + @"\s7"), "file in use stays, no half backup"); }

                // What hangs does not hold up the others.
                var timer = System.Diagnostics.Stopwatch.StartNew(); l = Startup.Read(SampleLocations(s, folder), 400, x => { if (x.Name == "Weg") System.Threading.Thread.Sleep(4000); if (x.Name == "Zahl") throw new InvalidOperationException("Probe"); return Startup.Check(x); }); Is(timer.ElapsedMilliseconds < 3000 && l.First(x => x.Name == "Weg").State == Finding.Open && l.First(x => x.Name == "Zahl").State == Finding.Open && l.First(x => x.Name == "Kaputt.lnk").Broken, "hanging check cannot be checked, after " + timer.ElapsedMilliseconds + " ms");
                // If the entry drops out of the history, the backup goes too.
                var last = e("Kaputt.lnk"); Startup.Delete(last, "s8"); BackupStore.Note("a", "b", "l:s8"); for (int i = 0; i < 199; i++) BackupStore.Note("x", "y", null); Is(Startup.BackedUp("s8") != null, "backup as long as it is in the history"); BackupStore.Note("x", "y", null); Is(Startup.BackedUp("s8") == null && !File.Exists(Startup.Storage + @"\s8") && BackupStore.History().Count == 200, "backup goes with the history");
            }
            finally { Startup.Storage = storage; foreach (var f in Directory.GetFiles(o, "*", SearchOption.AllDirectories)) File.SetAttributes(f, FileAttributes.Normal); Directory.Delete(o, true); }
        }

        // ---------- Windows ISO ----------
        // Creates a small ISO, built like Microsoft's but without Windows inside. Names with "\" at the end are empty folders.
        static void TestIso(string file, Dictionary<string, byte[]> content, bool bootable = true)
        {
            // Several runs at once: IMAPI needs a separate folder for every operation.
            var o = NewFolder(); try { TestIso(file, content, bootable, o); } finally { GC.Collect(); GC.WaitForPendingFinalizers(); WindowsIso.Tidy(() => { if (Directory.Exists(o)) Directory.Delete(o, true); }); }
        }
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        static void TestIso(string file, Dictionary<string, byte[]> content, bool bootable, string own)
        {
            dynamic b = WindowsIso.NewImage(own); b.FileSystemsToCreate = 4; b.UDFRevision = 0x102; b.VolumeName = "PROBE_X64";
            if (bootable) { dynamic s = Activator.CreateInstance(Type.GetTypeFromProgID("IMAPI2FS.BootOptions")); s.AssignBootImage(SHCreateMemStream(new byte[2048], 2048)); b.BootImageOptions = s; }
            dynamic w = b.Root; var present = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var x in content)
            {
                for (int i = x.Key.IndexOf('\\'); i > 0; i = x.Key.IndexOf('\\', i + 1)) if (present.Add(x.Key.Substring(0, i))) w.AddDirectory(x.Key.Substring(0, i));
                if (!x.Key.EndsWith("\\")) w.AddFile(x.Key, SHCreateMemStream(x.Value, x.Value.Length));
            }
            var stream = (System.Runtime.InteropServices.ComTypes.IStream)b.CreateResultImage().ImageStream; var p = new byte[1 << 16]; var z = System.Runtime.InteropServices.Marshal.AllocCoTaskMem(4);
            try { using (var f = File.Create(file)) while (true) { stream.Read(p, p.Length, z); var n = System.Runtime.InteropServices.Marshal.ReadInt32(z); if (n == 0) break; f.Write(p, 0, n); } } finally { System.Runtime.InteropServices.Marshal.FreeCoTaskMem(z); }
        }
        [System.Runtime.InteropServices.DllImport("shlwapi.dll")]
        static extern System.Runtime.InteropServices.ComTypes.IStream SHCreateMemStream(byte[] b, int n);

        static byte[] TestImage(string kind = "WinNT", string arch = "9", string build = "26200", string xml = null)
        {
            Func<string, string> one = n => "<IMAGE INDEX=\"1\"><WINDOWS><ARCH>" + arch + "</ARCH><EDITIONID>x</EDITIONID><PRODUCTTYPE>" + kind + "</PRODUCTTYPE><VERSION><BUILD>" + build + "</BUILD></VERSION></WINDOWS><DISPLAYNAME>Windows 11 " + n + "</DISPLAYNAME></IMAGE>";
            var x = System.Text.Encoding.Unicode.GetPreamble().Concat(System.Text.Encoding.Unicode.GetBytes(xml ?? "<WIM><TOTALBYTES>1</TOTALBYTES>" + one("Home") + one("Pro") + "</WIM>")).ToArray();
            var b = new byte[70000 + x.Length]; new Random(5).NextBytes(b); Array.Clear(b, 0, 208); System.Text.Encoding.ASCII.GetBytes("MSWIM").CopyTo(b, 0); BitConverter.GetBytes(x.Length + (2L << 56)).CopyTo(b, 72); BitConverter.GetBytes(70000L).CopyTo(b, 80); x.CopyTo(b, 70000); return b;
        }
        static Dictionary<string, byte[]> TestContent(byte[] image = null)
        {
            var bios = new byte[4096]; new Random(1).NextBytes(bios); var uefi = new byte[1474560]; new Random(2).NextBytes(uefi);
            return new Dictionary<string, byte[]> { { "setup.exe", new byte[] { 1, 2, 3 } }, { "leer.txt", new byte[0] }, { @"boot\etfsboot.com", bios }, { @"efi\boot\bootx64.efi", new byte[5000] }, { @"efi\microsoft\boot\efisys.bin", uefi }, { @"sources\boot.wim", new byte[3000] }, { @"sources\install.wim", image ?? TestImage() }, { @"sources\de-de\Lizenz für Töne 日本.txt", new byte[] { 9 } }, { @"support\leer\", null } };
        }
        static string Hash(string file) { using (var f = File.OpenRead(file)) return BitConverter.ToString(System.Security.Cryptography.SHA256.Create().ComputeHash(f)); }

        // The answer file: only allowed entries, correct order and escaping, every value in the right place.
        static void Answers()
        {
            var tw = Json.Load<Dictionary<string, Tweak[]>>("tweaks.json").Where(g => g.Key != "Windows Update").SelectMany(g => g.Value).ToArray(); var ap = Json.Load<string[][]>("windows-apps.json").Select(a => a[0]).ToArray();
            System.Xml.Linq.XNamespace n = "urn:schemas-microsoft-com:unattend"; Func<IsoOptions, string, System.Xml.Linq.XElement> read = (w, arch) => { using (var r = System.Xml.XmlReader.Create(new StringReader(WindowsIso.AnswerFile(w, arch)))) return System.Xml.Linq.XDocument.Load(r).Root; };
            Func<System.Xml.Linq.XElement, string, List<string>> commands = (x, field) => x.Descendants(n + field).Select(e => e.Value).ToList();
            foreach (var arch in new[] { "amd64", "arm64" })
            {
                var x = read(new IsoOptions { Apps = ap, Tweaks = tw }, arch); var allowed = "unattend settings component UseConfigurationSet RunSynchronous RunSynchronousCommand FirstLogonCommands SynchronousCommand Order Path CommandLine".Split(' ');
                Is(x.Name == n + "unattend" && x.DescendantsAndSelf().All(e => e.Name.Namespace == n && allowed.Contains(e.Name.LocalName)), "answer file contains only commands: no disks, keys, passwords or accounts");
                Is(string.Join("|", x.Elements().Select(e => e.Attribute("pass").Value)) == "windowsPE|specialize|oobeSystem" && x.Descendants(n + "component").All(e => e.Attribute("processorArchitecture").Value == arch), "sections and processor type " + arch);
                Is(x.Elements().First().Descendants(n + "component").Single().Elements().Single().Name.LocalName == "UseConfigurationSet", "first section changes nothing");
                foreach (var l in new[] { "RunSynchronousCommand", "SynchronousCommand" }) { var o = x.Descendants(n + l).Select(e => (int)e.Element(n + "Order")).ToList(); Is(o.Count > 0 && o.SequenceEqual(Enumerable.Range(1, o.Count)), "order " + l); }
                var system = commands(x, "Path"); var logon = commands(x, "CommandLine"); Is(system.All(b => b.Length <= 259) && logon.All(b => b.Length <= 1024), "maximum lengths of Microsoft: " + system.Max(b => b.Length) + " und " + logon.Max(b => b.Length));
                Is(!system.Any(b => b.Contains("HKCU\\")) && !logon.Any(b => b.Contains("HKLM\\") || b.Contains("HKU\\")), "personal things at sign-in, the rest before");
                Is(!Regex.IsMatch(x.ToString(), @"diskpart|format(\.com|-volume)|clear-disk|remove-partition|labconfig|bypass(tpm|secureboot|ram|cpu|nro)|autologon|reg(\.exe)? (load|save|restore|copy|unload)|reg(\.exe)? delete", RegexOptions.IgnoreCase), "nothing forbidden in the answer file");
                foreach (var r in tw.SelectMany(t => t.reg ?? new string[0]).Select(RegEntry.Read)) Is((r.FullPath.StartsWith("HKCU") ? logon : system).Count(b => b.Contains(WindowsIso.RegCommand(r))) == 1, "tweak in the answer file: " + r.FullPath + " " + r.Name);
                foreach (var a in ap) Is(system.Count(b => b.Contains("'" + a + "'")) == 1, "app in the answer file: " + a); Is(system.Contains("sc.exe config \"DiagTrack\" start= disabled"), "service in the answer file");
                var encoded = logon.Single(b => b.Contains("-EncodedCommand ")); Is(System.Text.Encoding.Unicode.GetString(Convert.FromBase64String(encoded.Substring(encoded.LastIndexOf(' ') + 1))) == Localization.Set(tw.Single(t => t.id == "ruhezustand").command), "command in the answer file");
            }
            var onlyApps = read(new IsoOptions { Apps = ap }, "amd64"); Is(onlyApps.Elements().Count() == 2 && !onlyApps.ToString().Contains("reg.exe") && !onlyApps.ToString().Contains("PreventDeviceEncryption"), "without tweaks no settings, no protection switched off either");
            Is(read(new IsoOptions { Tweaks = tw.Where(t => t.id == "verschluesselung").ToArray() }, "amd64").ToString().Contains("PreventDeviceEncryption"), "protection only if queued by the user");
            foreach (var s in new[] { "a\"b", "a&b", "%TEMP%", "a|b", "a\nb", "a\\" }) { var closed = false; try { WindowsIso.RegCommand(new RegEntry { FullPath = @"HKCU\Software\x", Name = "n", Value = s, Text = true }); } catch (FormatException) { closed = true; } Is(closed, "value with special characters rejected: " + s); }
            foreach (var a in new[] { "x' ; y", "a b", "" }) { var closed = false; try { WindowsIso.AnswerFile(new IsoOptions { Apps = new[] { a } }, "amd64"); } catch (ArgumentException) { closed = true; } Is(closed, "app name rejected: " + a); }

            // Really run the finished command line once, redirected to the test key.
            var sample = new Tweak { id = "p", name = Pair("p"), reg = new[] { B + @"\Iso Ordner\{a-1}|Zahl|4294967295|", B + @"\Iso Ordner|Mit Leer|50|400|s", B + @"\Iso Ordner|||x|s" } };
            foreach (var b in commands(read(new IsoOptions { Tweaks = new[] { sample } }, "amd64"), "CommandLine")) { Is(b.StartsWith("cmd.exe /c "), "combined"); Is(Runner.Start(Runner.System32("cmd.exe"), b.Substring(8), null).Code == 0, "command line runs"); }
            Is(TweakCore.Active(sample) && RegistryAccess.Read(B + @"\Iso Ordner", "") as string == "", "values arrive correctly");
            // The app commands with dummies. None of it reaches Windows.
            var gone = Runner.PowerShell("function Get-AppxProvisionedPackage([switch]$Online) { 'Fremd.App','" + string.Join("','", ap) + "' | ForEach-Object { [pscustomobject]@{ DisplayName = $_ } } }\nfunction Remove-AppxProvisionedPackage([switch]$Online) { process { 'WEG ' + $_.DisplayName } }\n" + string.Join("\n", commands(onlyApps, "Path").Select(b => { var m = Regex.Match(b, "^powershell\\.exe -NoProfile -EP Bypass -C \"([^\"]+);exit 0\"$"); Is(m.Success, "app command: " + b); return m.Groups[1].Value; })), null);
            Is(gone.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries).OrderBy(x => x).SequenceEqual(ap.Select(a => "WEG " + a).OrderBy(x => x)), "exactly the apps from the list: " + gone);
        }

        static void AccountNames()
        {
            foreach (var s in new[] { "Max", "Max Muster", "Jörg Müßig", "Zoë", "O'Neil", "A&B", "M. Muster", ".max", "max-1_2", "a!b^c$(d)", "日本", "12345678901234567890", "Administrator2", "Gastgeber", "Common", "Com10" }) Is(WindowsIso.AccountError(s) == null, "account name allowed: " + s + ": " + WindowsIso.AccountError(s));
            Action<string, string> wrong = (text, names) => { foreach (var s in names.Split('~')) { var f = WindowsIso.AccountError(s) ?? ""; Is(f.Contains(text), "account name rejected: “" + s + "“: " + f); var closed = false; try { WindowsIso.AnswerFile(new IsoOptions { Account = s }, "amd64"); } catch (ArgumentException x) { closed = x.Message == f; } Is(closed, "rejected on creating too, without stating the name: " + s); } };
            wrong(T("Enter a name", "Gib einen Namen"), "~ ~   "); Is(WindowsIso.AccountError(null) != null, "ohne Namen");
            wrong(T("space", "Leerzeichen"), " Max~Max ~ Max "); wrong(T("up to 20", "höchstens 20"), "123456789012345678901~" + new string('x', 300));
            wrong(T("aren't allowed", "nicht erlaubt"), string.Join("~", "\"/\\[]:;|=,+*?<>@%".Select(c => "a" + c + "b")) + "~\" & calc & \"~</Name>~%TEMP%~a\" /add");
            wrong(T("invisible characters", "unsichtbaren Zeichen"), "a\nb~a\tb~a\0b~a\u200Eb~a\u00A0b~Max😀~a\uD800b~a\uE000b"); wrong(T("period", "Punkt"), "Max.~..~.");
            wrong(T("Windows uses this name", "verwendet Windows selbst"), "NONE~none~Administrator~administrator~GUEST~Gast~DefaultAccount~WDAGUtilityAccount~defaultuser0~System~Local Service~Administratoren~Benutzer~Gäste~Users~Jeder~Public~Default~con~NUL~com1~LPT9~COM²~nul.txt~Con .a");
        }

        // Every option of the Windows setup on its own and all combinations: exactly its own entries, everything else as without it.
        static void SetupFile()
        {
            System.Xml.Linq.XNamespace n = "urn:schemas-microsoft-com:unattend", wcm = "http://schemas.microsoft.com/WMIConfig/2002/State"; var tw = Json.Load<Dictionary<string, Tweak[]>>("tweaks.json").Where(g => g.Key != "Windows Update").SelectMany(g => g.Value).ToArray(); var ap = Json.Load<string[][]>("windows-apps.json").Select(a => a[0]).ToArray();
            Func<IsoOptions, string, System.Xml.Linq.XElement> read = (w, arch) => { using (var r = System.Xml.XmlReader.Create(new StringReader(WindowsIso.AnswerFile(w, arch)))) return System.Xml.Linq.XDocument.Load(r).Root; };
            Func<System.Xml.Linq.XElement, string, string, List<string>> commands = (x, pass, field) => x.Elements().Where(e => e.Attribute("pass").Value == pass).SelectMany(e => e.Descendants(n + field)).Select(e => e.Value).ToList();
            const string begin = "reg.exe add \"HKLM\\"; var lab = new[] { "TPM", "SecureBoot", "CPU", "RAM", "Storage" }.Select(p => begin + "SYSTEM\\Setup\\LabConfig\" /v \"Bypass" + p + "Check\" /t REG_DWORD /d \"1\" /f").ToList();
            var network = begin + "SOFTWARE\\Microsoft\\Windows\\CurrentVersion\\OOBE\" /v \"BypassNRO\" /t REG_DWORD /d \"1\" /f"; var plain = begin + "SYSTEM\\CurrentControlSet\\Control\\BitLocker\" /v \"PreventDeviceEncryption\" /t REG_DWORD /d \"1\" /f"; var ask = begin + "SOFTWARE\\Policies\\Microsoft\\Windows\\OOBE\" /v \"DisablePrivacyExperience\" /t REG_DWORD /d \"1\" /f";
            var answers = new[] { "werbeid", "angepasst", "eingabedaten" }.SelectMany(id => tw.Single(t => t.id == id).reg).Select(r => WindowsIso.RegCommand(RegEntry.Read(r))).ToList(); Is(answers.Count == 4 && answers.All(b => b.Contains("HKCU\\")), "personal answers: " + answers.Count);
            foreach (var arch in new[] { "amd64", "arm64" }) foreach (var withLeftovers in new[] { false, true })
            {
                var without = read(new IsoOptions { Apps = withLeftovers ? ap : new string[0], Tweaks = withLeftovers ? tw : new Tweak[0] }, arch); Is(!without.Descendants(n + "OOBE").Any() && !without.Descendants(n + "UserAccounts").Any(), "without options as before");
                for (int k = 1; k < 32; k++)
                {
                    bool account = (k & 1) > 0, offline = (k & 2) > 0, data = (k & 4) > 0, encryption = (k & 8) > 0, hardware = (k & 16) > 0; var wo = arch + (withLeftovers ? ", with apps and tweaks, " : ", ") + k; const string name = "Jörg & O'Neil";
                    var w = new IsoOptions { Apps = withLeftovers ? ap : new string[0], Tweaks = withLeftovers ? tw : new Tweak[0], Account = account ? name : null, WithoutInternet = offline, Privacy = data, WithoutEncryption = encryption, WithoutCheck = hardware }; Is(w.SetupPass && w.Answer, "writes an answer file, " + wo);
                    var raw = WindowsIso.AnswerFile(w, arch); var x = read(w, arch); var pe = commands(x, "windowsPE", "Path"); var system = commands(x, "specialize", "Path"); var logon = commands(x, "oobeSystem", "CommandLine");
                    var expected = new List<string> { "windowsPE" }; if (withLeftovers || offline || data || encryption) expected.Add("specialize"); if (withLeftovers || account || data) expected.Add("oobeSystem"); Is(x.Elements().Select(e => e.Attribute("pass").Value).SequenceEqual(expected), "sections, " + wo); Is(x.Elements().All(e => e.Elements().Count() == 1) && x.Descendants(n + "component").All(e => e.Attribute("processorArchitecture").Value == arch), "one component per section, " + wo);
                    Is(pe.SequenceEqual(hardware ? lab : new List<string>()) && x.Elements().First().Descendants(n + "UseConfigurationSet").Single().Value == "false", "hardware check before the installation, " + wo);
                    Is(system.Count(b => b == network) == (offline ? 1 : 0) && system.Count(b => b == ask) == (data ? 1 : 0) && system.Count(b => b == plain) == (encryption || withLeftovers ? 1 : 0), "values for all of Windows, none twice, " + wo);
                    var withoutSystem = commands(without, "specialize", "Path"); Is(withoutSystem.All(system.Contains) && system.Count == withoutSystem.Count + (offline ? 1 : 0) + (data ? 1 : 0) + (encryption && !withLeftovers ? 1 : 0), "apps and tweaks stay complete, " + wo);
                    var groups = string.Join("\n", logon); Is(answers.All(b => Regex.Matches(groups, Regex.Escape(b)).Count == (data || withLeftovers ? 1 : 0)), "sparing answers for the account, " + wo); if (withLeftovers) foreach (var r in tw.SelectMany(t => t.reg ?? new string[0]).Select(RegEntry.Read).Where(r => r.FullPath.StartsWith("HKCU"))) Is(groups.Contains(WindowsIso.RegCommand(r)), "tweak stays, " + wo + ": " + r.Name);
                    var pages = x.Descendants(n + "OOBE").SelectMany(e => e.Elements()).Select(e => e.Name.LocalName + "=" + e.Value).ToList(); Is(pages.SequenceEqual(new[] { account ? "HideOnlineAccountScreens=true" : null, data ? "ProtectYourPC=3" : null }.Where(s => s != null)), "pages of the setup, " + wo + ": " + string.Join("|", pages));
                    if (account)
                    {
                        var a = x.Descendants(n + "LocalAccount").Single(); Is(a.Attribute(wcm + "action").Value == "add" && string.Join("|", a.Elements().Select(e => e.Name.LocalName)) == "Password|Group|Name" && a.Element(n + "Name").Value == name && a.Element(n + "Group").Value == "Administrators" && a.Parent.Name == n + "LocalAccounts" && a.Parent.Parent.Name == n + "UserAccounts", "account with administrator rights, " + wo);
                        Is(logon[0] == "net.exe accounts /maxpwage:unlimited" && logon[1] == "net.exe user \"" + name + "\" /logonpasswordchg:yes" && logon.Count(b => b.StartsWith("net.exe")) == 2, "Windows asks for a password, first of all before all other commands, " + wo);
                        Is(raw.Contains("<Name>Jörg &amp; O'Neil</Name>") && Regex.Matches(raw, "O'Neil").Count == 2, "name escaped and only in two places, " + wo); Is(string.Join("|", x.Elements().Last().Elements().Single().Elements().Select(e => e.Name.LocalName)) == "OOBE|UserAccounts|FirstLogonCommands", "order of the setup, " + wo);
                    }
                    else Is(!x.Descendants(n + "UserAccounts").Any() && !groups.Contains("net.exe"), "no account, " + wo);
                    // No password, no disk, no automatic sign-in, no key, no license.
                    Is(x.Descendants(n + "Password").Count() == (account ? 1 : 0) && x.Descendants(n + "Password").All(e => e.Element(n + "Value").Value == "" && e.Element(n + "PlainText").Value == "true"), "no password in the file, " + wo);
                    var allowed = "unattend settings component UseConfigurationSet RunSynchronous RunSynchronousCommand FirstLogonCommands SynchronousCommand Order Path CommandLine OOBE HideOnlineAccountScreens ProtectYourPC UserAccounts LocalAccounts LocalAccount Password Value PlainText Group Name".Split(' '); Is(x.DescendantsAndSelf().All(e => e.Name.Namespace == n && allowed.Contains(e.Name.LocalName)), "only known entries, " + wo);
                    Is(!Regex.IsMatch(raw, @"DiskConfiguration|ImageInstall|InstallTo|ProductKey|AcceptEula|AutoLogon|AdministratorPassword|diskpart|format(\.com|-volume)|clear-disk|remove-partition|SkipMachineOOBE|reg(\.exe)? (load|save|restore|copy|unload|delete)", RegexOptions.IgnoreCase), "no drives, no automatic sign-in, " + wo);
                    Is(pe.Concat(system).All(b => b.Length <= 259) && logon.All(b => b.Length <= 1024), "maximum lengths, " + wo); foreach (var e in x.Descendants().Where(e => e.Name.LocalName == "RunSynchronous" || e.Name.LocalName == "FirstLogonCommands")) Is(e.Elements().Select(c => (int)c.Element(n + "Order")).SequenceEqual(Enumerable.Range(1, e.Elements().Count())), "order, " + wo);
                }
            }
            // A name with all allowed special characters arrives as one single argument. Only printed, no account is changed.
            foreach (var name in new[] { "Jörg & O'Neil", "a!b^c$(d)`e#~{}", "&calc&", "12345678901234567890" })
            {
                var b = commands(read(new IsoOptions { Account = name }, "amd64"), "oobeSystem", "CommandLine")[1]; int number; var z = CommandLineToArgvW(b, out number); var parts = Enumerable.Range(0, number).Select(i => System.Runtime.InteropServices.Marshal.PtrToStringUni(System.Runtime.InteropServices.Marshal.ReadIntPtr(z, i * IntPtr.Size))).ToArray(); LocalFree(z);
                Is(parts.SequenceEqual(new[] { "net.exe", "user", name, "/logonpasswordchg:yes" }), "name is exactly one argument: " + string.Join("|", parts));
            }
        }
        [System.Runtime.InteropServices.DllImport("shell32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)] static extern IntPtr CommandLineToArgvW(string s, out int n);
        [System.Runtime.InteropServices.DllImport("kernel32.dll")] static extern IntPtr LocalFree(IntPtr p);

        static void Isos()
        {
            Answers(); AccountNames(); SetupFile();
            var o = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "wut-isotest-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(o); Func<string, string> afterwards = d => System.IO.Path.Combine(o, d); var free = WindowsIso.Free; var export = WindowsIso.ExportDrivers;
            Func<string> leftovers = () => string.Join("|", Directory.GetFileSystemEntries(o).Select(System.IO.Path.GetFileName).Where(x => x.EndsWith(".tmp")).Concat(Directory.GetDirectories(System.IO.Path.GetTempPath(), "wut-iso-*").Select(System.IO.Path.GetFileName)));
            WindowsIso.ExportDrivers = (z, h) => { throw new InvalidOperationException("Tests do not export real drivers."); };
            try
            {
                // Detect
                var source = afterwards("Quelle.iso"); var content = TestContent(); TestIso(source, content); var i = WindowsIso.Check(source);
                Is(string.Join("|", i.Editions) == "Windows 11 Home|Windows 11 Pro" && MainWindow.IsoEditions(i) == "Windows 11 Home, Pro" && i.Architecture == "amd64" && i.Size == new FileInfo(source).Length, "editions read: " + string.Join("|", i.Editions));
                var esd = TestContent(); esd[@"sources\install.esd"] = esd[@"sources\install.wim"]; esd.Remove(@"sources\install.wim"); TestIso(afterwards("esd.iso"), esd); Is(WindowsIso.Check(afterwards("esd.iso")).Editions.Length == 2, "install.esd detected");
                var arm = TestContent(TestImage(arch: "12")); arm.Remove(@"boot\etfsboot.com"); arm.Remove(@"efi\boot\bootx64.efi"); arm[@"efi\boot\bootaa64.efi"] = new byte[9]; TestIso(afterwards("arm.iso"), arm); Is(WindowsIso.Check(afterwards("arm.iso")).Architecture == "arm64", "ARM detected");
                Action<string, string, Action> poor = (what, text, perform) => { var f = ErrorText(perform); Is(f.Contains(text), what + ": " + f); };
                Action<string, string, Action<Dictionary<string, byte[]>>> wrong = (what, text, change) => { var x = TestContent(); change(x); TestIso(afterwards("falsch.iso"), x); poor(what, text, () => WindowsIso.Check(afterwards("falsch.iso"))); };
                var corrupt = T("not a readable Windows ISO", "keine lesbare Windows-ISO"); var missing = T("Files that belong to it are missing", "Es fehlen Dateien"); var not11 = T("but not Windows 11", "aber nicht Windows 11"); var image = T("Windows image in this ISO", "Windows-Abbild in dieser ISO"); var already = T("already been customized", "schon angepasst");
                File.WriteAllBytes(afterwards("leer.iso"), new byte[0]); poor("empty file", corrupt, () => WindowsIso.Check(afterwards("leer.iso"))); var random = new byte[900000]; new Random(3).NextBytes(random); File.WriteAllBytes(afterwards("zufall.iso"), random); poor("Zufallsdaten", corrupt, () => WindowsIso.Check(afterwards("zufall.iso")));
                var fullArea = File.ReadAllBytes(source); foreach (var part in new[] { 300000, 600000, fullArea.Length / 2 }) { File.WriteAllBytes(afterwards("kurz.iso"), fullArea.Take(part).ToArray()); Is(ErrorText(() => WindowsIso.Check(afterwards("kurz.iso"))) != "", "cut off after " + part); }
                // Flip single bytes in the file system's own data: there is always a message or a valid result, never a crash.
                var zz = new Random(4); for (int k = 0; k < 150; k++) { var c = (byte[])fullArea.Clone(); for (int m = 0; m < 4; m++) c[zz.Next(32 * 2048, 340 * 2048)] ^= (byte)zz.Next(1, 256); File.WriteAllBytes(afterwards("kurz.iso"), c); try { WindowsIso.Check(afterwards("kurz.iso")); } catch (UserError) { } catch (Exception x) { Is(false, "damaged: " + x.GetType().Name + " " + x.StackTrace); } }
                wrong("without setup.exe", missing, x => x.Remove("setup.exe")); wrong("without BIOS boot", missing, x => x.Remove(@"boot\etfsboot.com")); wrong("without UEFI boot", missing, x => x.Remove(@"efi\microsoft\boot\efisys.bin")); wrong("without an image", missing, x => x.Remove(@"sources\install.wim"));
                wrong("Windows 10", not11, x => x[@"sources\install.wim"] = TestImage(build: "19045")); wrong("Windows Server", not11, x => x[@"sources\install.wim"] = TestImage("ServerNT")); wrong("wrong processor type", not11, x => x[@"sources\install.wim"] = TestImage(arch: "0"));
                wrong("broken image", image, x => x[@"sources\install.wim"] = new byte[5000]); wrong("broken description", image, x => x[@"sources\install.wim"] = TestImage(xml: "<WIM><IMAGE></WIM>")); wrong("DTD in the description", image, x => x[@"sources\install.wim"] = TestImage(xml: "<!DOCTYPE a [<!ENTITY b 'c'>]><WIM>&b;</WIM>"));
                wrong("foreign answer file", already, x => x["AutoUnattend.XML"] = new byte[1]); wrong("foreign drivers", already, x => x[@"$WinPEDriver$\a.inf"] = new byte[1]); wrong("foreign scripts", already, x => x[@"sources\$OEM$\"] = null);

                // Create
                var tw = Json.Load<Dictionary<string, Tweak[]>>("tweaks.json").Values.SelectMany(x => x).Where(x => x.id == "dateiendungen" || x.id == "diagnosedaten").ToArray(); var choice = new IsoOptions { Apps = new[] { "Microsoft.Todos" }, Tweaks = tw, Drivers = true };
                var prior = Hash(source); var target = afterwards("Neue ISO & mehr.iso"); var texts = new List<string>(); double last = 0; var rises = true; WindowsIso.ExportDrivers = (z, h) => { Directory.CreateDirectory(z + @"\probe.inf_amd64_1"); File.WriteAllText(z + @"\probe.inf_amd64_1\probe.inf", "x"); File.WriteAllText(z + @"\probe.inf_amd64_1\probe.sys", "yy"); File.SetAttributes(z + @"\probe.inf_amd64_1\probe.sys", FileAttributes.ReadOnly); };
                if (WindowsIso.ThisPc != "amd64") choice.Drivers = false;
                Action<string, bool, Func<bool>> build = (z, replace, halted) => WindowsIso.Create(source, z, replace, choice, texts.Add, a => { rises &= a >= last; last = a; }, halted); Func<bool> never = () => false;
                build(target, false, never); Is(File.Exists(target) && rises && last == 1 && texts.Count == (choice.Drivers ? 3 : 2), "new ISO with progress"); Is(leftovers() == "", "no working files: " + leftovers()); Is(Hash(source) == prior, "original unchanged");
                using (var l = new IsoReader(target))
                {
                    Is(content.Where(x => x.Value != null).All(x => l.Read(l.Files[x.Key]).SequenceEqual(x.Value)) && l.Folder.Contains(@"support\leer") && l.Name == "PROBE_X64", "content completely taken over"); Is(l.Files.Count == content.Count - 1 + (choice.Drivers ? 3 : 1), "only our own files added");
                    Is(System.Text.Encoding.UTF8.GetString(l.Read(l.Files["autounattend.xml"])) == WindowsIso.AnswerFile(choice, "amd64"), "answer file in the ISO"); if (choice.Drivers) Is(l.Read(l.Files[@"$WinPEDriver$\probe.inf_amd64_1\probe.sys"]).Length == 2, "drivers in the ISO");
                    var s = l.Boots(); Is(s.Count == 2 && s[0].Platform == 0 && s[1].Platform == 0xEF && l.Read(s[0].Location, 4096).SequenceEqual(content[@"boot\etfsboot.com"]) && l.Read(s[1].Location, 1474560).SequenceEqual(content[@"efi\microsoft\boot\efisys.bin"]), "starts through BIOS and UEFI");
                    // Boot catalog according to "El Torito": checksum, no floppy mode, length in blocks of 512 bytes.
                    var category = l.Read(BitConverter.ToUInt32(l.Read(17 * 2048, 2048), 71) * 2048L, 2048); Is(Enumerable.Range(0, 16).Sum(k => (int)BitConverter.ToUInt16(category, k * 2)) % 65536 == 0 && category[33] == 0 && BitConverter.ToUInt16(category, 38) == 8 && category[97] == 0 && BitConverter.ToUInt16(category, 102) == 2880, "boot catalog: " + BitConverter.ToString(category, 0, 128));
                }
                poor("own ISO not once more", already, () => WindowsIso.Check(target));
                TestIso(afterwards("groesser.iso"), arm); WindowsIso.Create(afterwards("groesser.iso"), afterwards("arm-neu.iso"), false, new IsoOptions { Apps = choice.Apps }, z => { }, a => { }, never); using (var l = new IsoReader(afterwards("arm-neu.iso"))) Is(l.Boots().Count == 1 && l.Boots()[0].Platform == 0xEF && System.Text.Encoding.UTF8.GetString(l.Read(l.Files["Autounattend.xml"])).Contains("\"arm64\""), "ARM only starts through UEFI");
                if (!Localization.German) Mounted(target, content);
                // Only options of the setup, without apps and tweaks: the answer file still has to go into the ISO.
                foreach (var q in new[] { "Quelle.iso", "arm.iso" }) foreach (var w in new[] { new IsoOptions { WithoutCheck = true }, new IsoOptions { Account = "Jörg & Söhne", WithoutInternet = true, Privacy = true, WithoutEncryption = true, WithoutCheck = true } })
                {
                    WindowsIso.Create(afterwards(q), afterwards("einrichtung.iso"), true, w, z => { }, a => { }, never); var arch = q == "arm.iso" ? "arm64" : "amd64"; using (var l = new IsoReader(afterwards("einrichtung.iso"))) Is(System.Text.Encoding.UTF8.GetString(l.Read(l.Files["Autounattend.xml"])) == WindowsIso.AnswerFile(w, arch), "setup options in the ISO, " + arch); Is(Hash(source) == prior, "original unchanged, " + arch);
                }
                WindowsIso.Create(source, afterwards("einrichtung.iso"), true, new IsoOptions(), z => { }, a => { }, never); using (var l = new IsoReader(afterwards("einrichtung.iso"))) Is(!l.Files.ContainsKey("Autounattend.xml"), "no answer file without a selection");
                { var logged = false; try { WindowsIso.Create(source, afterwards("einrichtung2.iso"), false, new IsoOptions { Account = "Geheim%Name" }, z => { }, a => { }, never); } catch (ArgumentException x) { logged = x.ToString().Contains("Geheim"); } Is(!logged && !File.Exists(afterwards("einrichtung2.iso")) && leftovers() == "", "wrong name: no ISO, name not in the message"); }

                // Overwrite nothing wrong
                var self = T("can't replace the original", "darf das Original nicht ersetzen"); foreach (var z in new[] { source, source.ToUpperInvariant(), afterwards(@"x\..\Quelle.iso") }) poor("source same as target", self, () => build(z, true, never));
                Is(Runner.Start(Runner.System32("cmd.exe"), "/c mklink /H \"" + afterwards("zweiter Name.iso") + "\" \"" + source + "\"", null).Code == 0, "second name created"); poor("source under another name", self, () => build(afterwards("zweiter Name.iso"), true, never)); Is(Hash(source) == prior, "original unchanged afterwards");
                var done = Hash(target); poor("existing file stays without a confirmation", T("could not be saved", "ließ sich nicht"), () => build(target, false, never)); Is(Hash(target) == done, "existing file unchanged");
                File.WriteAllText(afterwards("alt.iso"), "alt"); build(afterwards("alt.iso"), true, never); Is(new FileInfo(afterwards("alt.iso")).Length > 1000000, "replaced after a confirmation");

                // Cancelling, lack of space and errors leave nothing behind
                File.WriteAllText(afterwards("alt.iso"), "alt"); foreach (var ab in new[] { 1, 3, 12, 14 }) { int n = 0; var stopped = false; try { build(afterwards("alt.iso"), true, () => ++n >= ab); } catch (OperationCanceledException) { stopped = true; } Is(stopped && File.ReadAllText(afterwards("alt.iso")) == "alt" && leftovers() == "", "cancelled at " + ab + ": " + leftovers()); }
                { var state = 0.0; var stopped = false; try { WindowsIso.Create(source, afterwards("mitten.iso"), false, choice, z => { }, a => state = a, () => state > 0); } catch (OperationCanceledException) { stopped = true; } Is(stopped && state > 0 && !File.Exists(afterwards("mitten.iso")) && leftovers() == "", "cancelled in the middle of writing: " + leftovers()); }
                WindowsIso.Free = z => 1000000; var exported = false; var good = WindowsIso.ExportDrivers; WindowsIso.ExportDrivers = (z, h) => exported = true; poor("too little space", T("not enough free space", "Speicherplatz reicht nicht"), () => build(afterwards("platz.iso"), false, never)); Is(!exported && !File.Exists(afterwards("platz.iso")) && leftovers() == "", "nothing started when space is short"); WindowsIso.Free = free;
                Is(WindowsIso.Free(o) > 0, "free space read");
                if (choice.Drivers)
                {
                    WindowsIso.ExportDrivers = (z, h) => File.WriteAllText(z + @"\nur.txt", "x"); poor("no drivers", T("no additional drivers", "keine zusätzlichen Treiber"), () => build(afterwards("t.iso"), false, never)); WindowsIso.ExportDrivers = (z, h) => { File.WriteAllText(z + @"\halb.inf", "x"); throw new UserError("Probe 43", "Probe 43"); }; poor("export fails", "Probe 43", () => build(afterwards("t.iso"), false, never));
                    poor("drivers for another processor type", T("different processor type", "andere Prozessorart"), () => WindowsIso.Create(afterwards("arm.iso"), afterwards("t.iso"), false, choice, z => { }, a => { }, never)); Is(!File.Exists(afterwards("t.iso")) && leftovers() == "", "cleaned up after errors: " + leftovers()); WindowsIso.ExportDrivers = good;
                }
                // A running program can be ended on cancelling.
                var timer = System.Diagnostics.Stopwatch.StartNew(); Runner.Start(Runner.System32("ping.exe"), "-n 30 127.0.0.1", null, () => timer.ElapsedMilliseconds > 500); Is(timer.ElapsedMilliseconds < 10000, "program ended on cancelling");
            }
            finally { WindowsIso.Free = free; WindowsIso.ExportDrivers = export; Directory.Delete(o, true); }
        }

        // Windows itself reads the new ISO: mounted briefly, without a drive letter, always unmounted again afterwards.
        static void Mounted(string iso, Dictionary<string, byte[]> content)
        {
            var off = Runner.PowerShell("$p = '" + iso.Replace("'", "''") + "'\ntry {\n  $v = Mount-DiskImage -ImagePath $p -Access ReadOnly -NoDriveLetter -PassThru | Get-Volume\n  'NAME ' + $v.FileSystemLabel\n  $w = $v.Path\n  function Lies($o) { foreach ($d in [IO.Directory]::GetFiles($o)) { $s = [Security.Cryptography.SHA256]::Create(); $f = [IO.File]::OpenRead($d); try { 'D ' + $d.Substring($w.Length) + '|' + [BitConverter]::ToString($s.ComputeHash($f)) } finally { $f.Dispose() } }; foreach ($d in [IO.Directory]::GetDirectories($o)) { Lies $d } }\n  Lies $w\n} finally { Dismount-DiskImage -ImagePath $p | Out-Null }\n'AN ' + (Get-DiskImage -ImagePath $p).Attached", null);
            var present = off.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries).Where(x => x.StartsWith("D ")).Select(x => x.Substring(2).Split('|')).ToDictionary(x => x[0], x => x[1], StringComparer.OrdinalIgnoreCase); string h;
            Is(off.Contains("NAME PROBE_X64") && present.ContainsKey("Autounattend.xml") && content.Where(x => x.Value != null).All(x => present.TryGetValue(x.Key, out h) && h == BitConverter.ToString(System.Security.Cryptography.SHA256.Create().ComputeHash(x.Value))), "Windows reads the new ISO: " + off); Is(off.Contains("AN False"), "test ISO unmounted again");
        }

        // Choose, adapt, create and cancel on the "Windows ISO" page, with a small test ISO.
        static void IsoFlow(MainWindow f, string folder)
        {
            var o = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "wut-isotest-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(o); var source = System.IO.Path.Combine(o, "Win11.iso"); var target = System.IO.Path.Combine(o, "Win11_WUT.iso"); var free = WindowsIso.Free; var export = WindowsIso.ExportDrivers; var old = f.openPage; var targets = new List<string>();
            WindowsIso.ExportDrivers = (z, h) => { throw new InvalidOperationException("Tests do not export real drivers."); }; Func<string, string> image = n => System.IO.Path.Combine(folder, "flow-iso-" + n + ".png");
            string apps = T("Leave out preinstalled apps", "Vorinstallierte Apps weglassen"), drivers = T("Include the drivers of this PC", "Treiber dieses PCs übernehmen"), create = T("Create ISO", "ISO erstellen"), cancel = T("Cancel", "Abbrechen"), ask = T("Create ISO?", "ISO erstellen?");
            Action<string> waitFor = t => { var end = DateTime.Now.AddSeconds(20); while (!Stands(f, t) && DateTime.Now < end) Pump(100); Is(Stands(f, t), "appears: " + t); };
            Action go = () => { var l = All<System.Windows.Controls.Button>(f).Where(x => x.Content as string == create && x.IsVisible).ToList(); Is(l.Count == 2, "button in the confirmation"); var b = l.Last(); b.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent)); Pump(150); }; // on the page behind it a button has the same name
            try
            {
                TestIso(source, TestContent()); File.WriteAllText(System.IO.Path.Combine(o, "falsch.iso"), "x"); f.openPage = targets.Add; f.isoTarget = () => target;
                f.Open("Windows-ISO"); Pump(150); Is(Stands(f, T("No file chosen", "Keine Datei gewählt")) && !Stands(f, T("2. Customize", "2. Anpassen")), "only the first step without an ISO"); Click(f, T("Microsoft website", "Webseite von Microsoft")); Is(targets.Count == 1 && targets[0].StartsWith("https://www.microsoft.com/") && targets[0].EndsWith("/software-download/windows11"), "page of Microsoft: " + string.Join("|", targets));
                f.isoSource = () => null; Click(f, T("Choose file", "Datei wählen")); Is(f.iso == null, "choice cancelled"); f.isoSource = () => System.IO.Path.Combine(o, "falsch.iso"); Click(f, T("Choose file", "Datei wählen")); waitFor(T("not a readable Windows ISO", "keine lesbare Windows-ISO")); Click(f, T("Close", "Schließen")); Is(f.iso == null, "wrong ISO not taken over");
                f.isoSource = () => source; Click(f, T("Choose file", "Datei wählen")); waitFor("Windows 11 Home, Pro"); Is(Stands(f, "Win11.iso") && f.forIso.K.Count == 0 && Stands(f, T("Nothing selected yet", "Noch nichts ausgewählt")) && Present(f, create), "ISO taken over"); Click(f, apps); Is(!Present(f, create), "nothing to create without a selection"); Click(f, apps); Is(Present(f, create), "button enabled again");
                // Two tweaks with a warning that are still off on this PC. Queueing changes nothing.
                var isOpen = f.AllTweaks.Where(t => t.risk > 0 && t.reg != null && t.command == null && !f.UpdateTweaks.Contains(t) && !TweakCore.Active(t)).OrderByDescending(t => t.risk).Take(2).ToArray(); Is(isOpen.Length == 2, "two tweaks to queue"); f.Open("Tweaks"); Pump(150); foreach (var t in isOpen) Click(f, t.Name); f.Open("Windows-ISO"); Pump(150); Is(f.forIso.K.Count == 0, "queued tweaks are not included by themselves");
                // Only with "Take over queued items" do they get into the ISO.
                Click(f, create); Is(Stands(f, ask) && Stands(f, "Solitaire") && !isOpen.Any(t => Stands(f, t.Text)), "confirmation without tweaks"); Click(f, cancel); Is(!File.Exists(target), "Cancel creates nothing");
                Click(f, TakeOwnership); Is(Stands(f, T("Selected: 2 tweaks", "Ausgewählt: 2 Tweaks")), "both taken over"); Click(f, drivers); Capture(f, image("page")); Click(f, create); Is(isOpen.All(t => Stands(f, t.Text) && Stands(f, MainWindow.RiskText(t.risk))) && Stands(f, T("Nothing changes on this PC", "An diesem PC ändert sich nichts")) && Focus(f) == create, "confirmation with a warning about risky tweaks"); Capture(f, image("confirm")); Click(f, cancel); Click(f, drivers);
                Click(f, create); go(); waitFor(T("The new ISO is ready.", "Die neue ISO ist fertig.")); Capture(f, image("done")); targets.Clear(); Click(f, T("Open folder", "Ordner öffnen")); Pump(100); Is(targets.SequenceEqual(new[] { o }), "folder opened: " + string.Join("|", targets));
                using (var l = new IsoReader(target)) { var a = System.Text.Encoding.UTF8.GetString(l.Read(l.Files["Autounattend.xml"])); Is(isOpen.All(t => a.Contains(RegEntry.Read(t.reg[0]).Name)) && a.Contains("Clipchamp.Clipchamp") && !l.Files.Keys.Any(k => k.StartsWith("$")), "selection is in the ISO"); } Is(Stands(f, T("2 changes", "2 Änderungen")), "tweaks stay queued");
                SetupFlow(f, target, image, go, waitFor); AppFlow(f, target, image, go, waitFor);
                // Cancel during the operation: the existing file stays.
                var before = Hash(target); WindowsIso.Free = x => { while (!stopPressed) System.Threading.Thread.Sleep(20); return long.MaxValue; }; stopPressed = false; Click(f, create); Is(Stands(f, T("This file will be replaced", "Diese Datei wird ersetzt")), "confirmation before replacing"); go(); Pump(300); Is(Stands(f, T("Creating ISO", "ISO wird erstellt")), "progress"); Capture(f, image("running")); Click(f, cancel); Is(Stands(f, T("Cancelling …", "Wird abgebrochen …")), "cancellation accepted"); stopPressed = true;
                waitFor(T("Cancelled. The unfinished file", "Abgebrochen. Die unfertige Datei")); Is(Hash(target) == before && Directory.GetFiles(o).Length == 3, "cancelled: old file stays, nothing half-done next to it"); Pump(200);
                WindowsIso.Free = x => 5; Click(f, create); go(); waitFor(T("not enough free space", "Speicherplatz reicht nicht")); Capture(f, image("space")); Click(f, T("Close", "Schließen")); f.isoTarget = () => source; Click(f, create); go(); waitFor(T("can't replace the original", "darf das Original nicht ersetzen")); Click(f, T("Close", "Schließen"));
                Click(f, T("2 changes queued", "2 Änderungen vorgemerkt")); Click(f, T("Discard all", "Alle verwerfen")); Pump(150); Is(f.forIso.K.Count == 2 && Stands(f, T("Selected: 2 tweaks", "Ausgewählt: 2 Tweaks")), "the selection does not depend on the job"); Click(f, ClearSelection); Is(f.forIso.K.Count == 0, "selection cleared");
            }
            finally { stopPressed = true; WindowsIso.Free = free; WindowsIso.ExportDrivers = export; f.openPage = old; f.isoSource = f.isoTarget = null; f.iso = null; Directory.Delete(o, true); }
        }
        internal static string[] SetupOptions { get { return new[] { T("Create a local account", "Lokales Konto anlegen"), T("Set up without internet", "Ohne Internet einrichten"), T("Skip privacy questions", "Datenschutzfragen überspringen"), T("Prevent automatic device encryption", "Automatische Geräteverschlüsselung verhindern"), T("Bypass the hardware check", "Hardwareprüfung umgehen") }; } }
        internal static System.Windows.Controls.TextBox AccountBox(MainWindow f) { return All<System.Windows.Controls.TextBox>(f).FirstOrDefault(x => x.IsVisible && System.Windows.Automation.AutomationProperties.GetName(x) == T("Account name", "Kontoname")); }
        // The options of the Windows setup on the page, in the confirmation and in the finished ISO.
        static void SetupFlow(MainWindow f, string target, Func<string, string> image, Action go, Action<string> waitFor)
        {
            var o = SetupOptions; string create = T("Create ISO", "ISO erstellen"), cancel = T("Cancel", "Abbrechen"), apps = T("Leave out preinstalled apps", "Vorinstallierte Apps weglassen"), empty = T("Enter a name for the account.", "Gib einen Namen für das Konto ein.");
            Is(o.All(x => CheckBox(f, x) != null && CheckBox(f, x).IsChecked == false && CheckBox(f, x).IsEnabled) && AccountBox(f) == null, "setup options: everything off, no name box"); Click(f, create); Is(!o.Any(x => All<System.Windows.Controls.TextBlock>(f).Count(t => t.IsVisible && t.Text == x) > 1), "confirmation states no option that was not chosen"); Click(f, cancel);
            Click(f, o[1]); Click(f, create); Is(All<System.Windows.Controls.TextBlock>(f).Count(t => t.IsVisible && t.Text.Contains(T("Windows then asks for a name itself", "fragt Windows danach selbst nach einem Namen"))) == 2, "without an account the confirmation explains that Windows asks for a name"); Click(f, cancel); Click(f, o[1]);
            // Every option on its own is enough for a new ISO. Only the account needs a name first.
            Click(f, apps); Click(f, ClearSelection); Is(!Present(f, create), "nothing chosen"); foreach (var x in o) { Click(f, x); Is(Present(f, create) == (x != o[0]), "can be chosen on its own: " + x); Click(f, x); Is(!Present(f, create), "off again: " + x); }
            Click(f, o[0]); Pump(80); var field = AccountBox(f); Is(field != null && Stands(f, empty), "name box with a hint"); var spoken = new List<string>(); var real = Accessibility.Spoken; Accessibility.Spoken = spoken.Add;
            try
            {
                foreach (var x in new[] { Tuple.Create("Max<", T("aren't allowed", "nicht erlaubt")), Tuple.Create("Administrator", T("Windows uses this name", "verwendet Windows selbst")), Tuple.Create(new string('a', 21), T("too long", "zu lang")), Tuple.Create("Max.", T("end with a period", "Punkt enden")) }) { field.Text = x.Item1; Pump(80); Is(Stands(f, x.Item2) && !Present(f, create) && System.Windows.Automation.AutomationProperties.GetHelpText(field).Contains(x.Item2) && spoken.Any(s => s.Contains(x.Item2)), "reported at once, to the screen reader too: " + x.Item1); }
                Capture(f, image("account-wrong")); field.Text = " Max Muster "; Pump(80); Is(Present(f, create) && !Stands(f, T("end with a period", "Punkt enden")) && System.Windows.Automation.AutomationProperties.GetHelpText(field) == "", "valid name, spaces at the edge do not count");
            }
            finally { Accessibility.Spoken = real; }
            f.Open("Tweaks"); Pump(80); f.Open("Windows-ISO"); Pump(80); Is(AccountBox(f) != null && AccountBox(f).Text == "Max Muster" && Present(f, create), "name stays remembered in this session"); foreach (var x in o.Skip(1)) Click(f, x);
            Click(f, create); Is(o.All(x => All<System.Windows.Controls.TextBlock>(f).Count(t => t.IsVisible && t.Text == x) == 2) && All<System.Windows.Controls.TextBlock>(f).Any(t => t.Text == "Max Muster"), "confirmation states every option and the name");
            foreach (var x in new[] { T("asks for a new password", "verlangt Windows ein neues"), T("anyone can use the PC", "kommt jeder an den PC"), T("“I don't have internet”", "„Ich habe kein Internet“"), T("Check SmartScreen", "Prüfe danach SmartScreen"), T("your data is less protected", "sind deine Daten weniger geschützt"), T("Microsoft doesn't support this", "Microsoft unterstützt das nicht"), T("You choose the drive and the edition yourself", "Laufwerk und Edition wählst du") }) Is(Stands(f, x), "consequence stated: " + x);
            Is(All<System.Windows.Controls.TextBlock>(f).Count(t => t.IsVisible && t.Text.Contains(T("Windows then asks for a name itself", "fragt Windows danach selbst nach einem Namen"))) == 1, "with an account that is only on the page"); Capture(f, image("setup")); go(); waitFor(T("The new ISO is ready.", "Die neue ISO ist fertig.")); Click(f, T("Close", "Schließen"));
            using (var l = new IsoReader(target)) Is(System.Text.Encoding.UTF8.GetString(l.Read(l.Files["Autounattend.xml"])) == WindowsIso.AnswerFile(new IsoOptions { Account = "Max Muster", WithoutInternet = true, Privacy = true, WithoutEncryption = true, WithoutCheck = true }, "amd64"), "choice of the setup options is in the ISO");
            var location = MainWindow.Settings.Substring(5); using (var k = Registry.CurrentUser.OpenSubKey(location)) Is(!k.GetValueNames().Any(v => (k.GetValue(v) + "").Contains("Muster")), "name is in no setting");
            foreach (var x in o) Click(f, x); Click(f, apps); Click(f, TakeOwnership); Is(AccountBox(f) == null && Present(f, create), "as before again");
        }
        static volatile bool stopPressed; // holds the creation until the test has pressed cancel

        // Draws the window invisibly into PNG files. Reads real data for that, changes nothing.
        static void Images(string folder, string run)
        {
            var de = run.EndsWith("-de"); var flow = run.StartsWith("flow"); var accessibility = run.StartsWith("access-"); if (!new[] { "pages", "flow", "access-pages" }.Contains(de ? run.Substring(0, run.Length - 3) : run)) throw new ArgumentException("Unknown run: " + run);
            Directory.CreateDirectory(folder); new Application();
            // The window reads from empty sample keys here, never from the real ones. No migration may run on opening.
            var realOnes = new[] { MainWindow.Settings, BackupStore.BaseDir, MainWindow.Settings + Migration.Marker, BackupStore.BaseDir + Migration.Marker }; var before = realOnes.Select(RegistryAccess.Exists).ToList();
            MainWindow.Settings = @"HKCU\Software\" + root + @"\Einstellungen"; BackupStore.BaseDir = @"HKCU\Software\" + root + @"\Speicher";
            // Settings as from an older version: with a style that no longer exists, and without a language. Only the German run has a stored choice.
            RegistryAccess.Write(MainWindow.Settings, "Stil", "win", RegistryValueKind.String); RegistryAccess.Write(MainWindow.Settings, "Helligkeit", "light", RegistryValueKind.String); RegistryAccess.Write(MainWindow.Settings, "UpdateSuche", "aus", RegistryValueKind.String); /* otherwise GitHub's limit is reached quickly */ if (de) RegistryAccess.Write(MainWindow.Settings, "Sprache", "de", RegistryValueKind.String); Localization.German = !de; System.Threading.SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
            var f = new MainWindow { saveGroups = false, Left = -6000, Top = 0, WindowStartupLocation = WindowStartupLocation.Manual, ShowInTaskbar = false, ShowActivated = false }; MainWindow.Motion = () => false; /* otherwise an image shows a half faded-in dialog */ f.createPoint = n => { throw new InvalidOperationException("Tests create no restore point."); }; f.openPage = z => Is(false, "Test wanted to open: " + z);
            // Startup is invented or a sample too, never the real one.
            var start = @"HKCU\Software\" + root + @"\Start"; var startFolder = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "wut-" + Guid.NewGuid().ToString("N")); if (flow) { StartupSample(start, startFolder + @"\Startup"); Startup.Storage = startFolder + @"\Ablage"; f.fetchStartup = () => Startup.Read(SampleLocations(start, startFolder + @"\Startup"), 60000); /* After 5 seconds a place would otherwise count as not checkable, that is too tight on a busy PC. "StartCheck" checks the limit itself. */ } else f.fetchStartup = StartupSamples; f.Show();
            var end = DateTime.Now.AddSeconds(90); do Pump(300); while (!f.Ready && DateTime.Now < end);
            Is(f.Ready, "data loaded"); Is(Localization.German == de, "language from the settings, otherwise English"); Is(f.Title == "WUT – Win Utility Tools" && Stands(f, "WUT"), "abbreviation in title and menu");
            if (accessibility) { AccessibilityRun(f, folder); f.Close(); Is(realOnes.Select(RegistryAccess.Exists).SequenceEqual(before), "accessibility run created nothing at the real keys"); return; }
            if (flow) { try { Flow(f, folder); StartupFlow(f, folder, start); } finally { Directory.Delete(startFolder, true); } f.Close(); Is(realOnes.Select(RegistryAccess.Exists).SequenceEqual(before), "click run created nothing at the real keys"); return; }
            foreach (var a in MainWindow.Accents.Keys) { f.Place(a, false); Contrast(f, a); }
            f.Place("Türkis", false);
            foreach (var n in f.PageNames) { f.Open(n); Pump(120); Capture(f, System.IO.Path.Combine(folder, "page-" + n + ".png")); }
            // The ISO page with an invented file, first without a selection.
            f.iso = new IsoInfo { FullPath = @"C:\ISO\" + T("Win11_25H2_English_x64.iso", "Win11_25H2_German_x64.iso"), Size = 7730941133, Architecture = "amd64", Editions = "Home|Home N|Home Single Language|Education|Education N|Pro|Pro N|Pro Education|Pro for Workstations".Split('|').Select(e => "Windows 11 " + e).ToArray() };
            f.Open("Windows-ISO"); Pump(120); Is(f.forIso.K.Count == 0 && Present(f, ExpandAllTest) && CheckBox(f, T("Leave out preinstalled apps", "Vorinstallierte Apps weglassen")).IsChecked == true && CheckBox(f, T("Include the drivers of this PC", "Treiber dieses PCs übernehmen")).IsChecked == false, "ISO: preselection as in the mock-up"); Capture(f, System.IO.Path.Combine(folder, "iso.png")); SelectionImages(f, System.IO.Path.Combine(folder, "selection"));
            // With all options of the setup, completely visible in a high window.
            f.Height = 1500; foreach (var x in SetupOptions) Click(f, x); AccountBox(f).Text = "Max Muster"; Pump(150); Readable(f, "setup"); Capture(f, System.IO.Path.Combine(folder, "setup.png")); foreach (var x in SetupOptions) Click(f, x); Is(AccountBox(f) == null, "name box closed again"); f.Height = 800; Pump(100);
            // Every page in the smallest window.
            f.Width = f.MinWidth; f.Height = f.MinHeight; foreach (var n in f.PageNames) { f.Open(n); Pump(120); Capture(f, System.IO.Path.Combine(folder, "small-" + n + ".png")); } f.Width = 1240; f.Height = 800;
            f.Open("Einstellungen"); Pump(100); Is(Stands(f, T("not affiliated with Microsoft", "gehört nicht zu Microsoft")), "hint about Microsoft"); f.Height = 1300; Pump(200); foreach (RunMode x in Enum.GetValues(typeof(RunMode))) { AppLocation.Kind = x; f.Open("Übersicht"); f.Open("Einstellungen"); Pump(100); Is(Stands(f, AppLocation.KindName) && Stands(f, AppLocation.KindText) && Stands(f, AppLocation.DataText), "settings state kind and data location: " + x); Readable(f, "settings-" + x); } AppLocation.Kind = RunMode.Standalone; f.Open("Einstellungen"); Pump(100); Capture(f, System.IO.Path.Combine(folder, "settings-tall.png")); f.Height = 800; Pump(100);
            Boxes(f, System.IO.Path.Combine(folder, "boxes")); StartupImages(f, System.IO.Path.Combine(folder, "start")); PopupDetails(f, System.IO.Path.Combine(folder, "details")); PackageDialog(f, System.IO.Path.Combine(folder, "package")); DatePage(f, System.IO.Path.Combine(folder, "date"));
            Moves(); ToggleSwitch(f, de);
            Order(f, System.IO.Path.Combine(folder, "order"));
            BottomLeft(f, System.IO.Path.Combine(folder, "bottom"));
            f.Close();
            Is(realOnes.Select(RegistryAccess.Exists).SequenceEqual(before), "window created nothing at the real keys");
        }

        // Text needs at least 4.5:1 on every surface it can stand on. Check boxes, switches and focus borders need 3:1.
        static void Contrast(MainWindow f, string wo)
        {
            Func<string, Color> c = k => ((SolidColorBrush)f.Resources[k]).Color; Func<byte, double> l = b => { var x = b / 255.0; return x <= .04045 ? x / 12.92 : Math.Pow((x + .055) / 1.055, 2.4); };
            Func<string, double> light = k => .2126 * l(c(k).R) + .7152 * l(c(k).G) + .0722 * l(c(k).B);
            Action<string, double, string> check = (front, expected, back) => { foreach (var h in back.Split(' ')) { var a = light(front); var b = light(h); var w = (Math.Max(a, b) + .05) / (Math.Min(a, b) + .05); Is(w >= expected, "contrast " + wo + ": " + front + " on " + h + " " + w.ToString("0.00")); } };
            check("Text", 4.5, "Bg Surface Surface2 Raised Btn BtnHover BtnPressed Hover Soft NavHere NavHover RowSurface RedZone RedSoft"); check("Muted", 4.5, "Bg Surface Raised Btn BtnHover BtnPressed Hover Soft RowSurface RedSoft");
            check("Accent", 4.5, "Bg Surface Raised Hover Soft NavHere RowSurface"); check("OnAccent", 4.5, "Accent AccentHover Red RedHover"); check("Yellow", 4.5, "YellowZone"); check("Red", 4.5, "RedZone RedSoft Raised Bg Hover NavHover RowSurface BtnHover BtnPressed"); check("Accent", 3, "Btn BtnHover BtnPressed RedSoft");
        }
        // Windows puts the focus border over the window, it is missing in the other images. Here it is drawn over the rows.
        static void FocusImage(MainWindow f, string[] lines, string file)
        {
            var d = new DrawingVisual(); double y = 0, width = 0;
            using (var z = d.RenderOpen()) foreach (var n in lines)
            {
                var p = n.Split('|'); var c = CheckBox(f, T(p[0], p.Last())); Is(c != null && c.FocusVisualStyle == f.FindResource("FocusInner"), "row with focus border: " + n); if (c == null) continue; var r = new Rect(0, y, c.ActualWidth, c.ActualHeight); y += r.Height + 6; width = Math.Max(width, r.Width);
                var k = new System.Windows.Controls.Control(); k.Resources.MergedDictionaries.Add(f.Resources); k.Style = c.FocusVisualStyle; k.Measure(r.Size); k.Arrange(new Rect(r.Size)); k.UpdateLayout(); var frame = All<System.Windows.Shapes.Rectangle>(k).Single(); Is(frame.Margin.Left >= 2 && frame.StrokeThickness == 2 && Tint(frame.Stroke) == Tint((Brush)f.Resources["Accent"]), "focus border is free inside the box");
                foreach (var v in new Visual[] { c, k }) z.DrawRectangle(new VisualBrush(v) { ViewboxUnits = BrushMappingMode.Absolute, Viewbox = new Rect(r.Size) }, null, r);
            }
            var b = new RenderTargetBitmap((int)width, (int)y, 96, 96, PixelFormats.Pbgra32); b.Render(d); var e = new PngBitmapEncoder(); e.Frames.Add(BitmapFrame.Create(b)); using (var s = File.Create(file)) e.Save(s);
        }
        static Color Tint(Brush b) { return ((SolidColorBrush)b).Color; }
        // The boxes of all lists: round border, same height per row, marking of queued items and of removals. All entries are invented or are in the lists.
        static void Boxes(MainWindow f, string image)
        {
            var wait = DateTime.Now.AddSeconds(90); do Pump(300); while (!f.Ready && DateTime.Now < wait);
            var pc = f.onThisPc; var inst = f.installed; var present = f.presentApps; var up = f.updates; var auto = f.startup; f.WithoutLoadError();
            Func<string, Color> color = k => Tint((Brush)f.Resources[k]);
            Func<List<System.Windows.Controls.Border>> boxes = () => All<System.Windows.Controls.Border>(f).Where(x => x.IsVisible && !(x.TemplatedParent is System.Windows.Controls.Button) && x.CornerRadius == (CornerRadius)f.Resources["R2"] && x.BorderThickness == new Thickness(1) && x.Padding == (Thickness)f.Resources["Zp"]).ToList();
            Func<string, System.Windows.Controls.Border> box = name => { DependencyObject o = CheckBox(f, name); var h = o as System.Windows.Controls.CheckBox; if (h != null && h.Style == f.FindResource("RowCheck")) return All<System.Windows.Controls.Border>(h).First(); while (!(o is System.Windows.Controls.Border) || ((FrameworkElement)o).Style != f.FindResource("Row")) o = VisualTreeHelper.GetParent(o); return (System.Windows.Controls.Border)o; };
            Action<string, bool, string> status = (name, on, red) =>
            {
                Pump(80); var b = box(name); var c = CheckBox(f, name); var wo = image.Substring(image.LastIndexOf('\\') + 1) + ", " + name + (on ? ", on" : ", off"); var text = red != null ? T("Will be removed", "Wird entfernt") : T("Queued", "Vorgemerkt");
                Is(Tint(b.BorderBrush) == color(!on ? "Border" : red ?? "Accent") && Tint(b.Background) == color(!on ? "RowSurface" : red != null ? "RedSoft" : "Soft"), "border and tint: " + wo);
                Is(All<System.Windows.Controls.TextBlock>(b).Any(x => x.IsVisible && x.Text == text) == on, "text with it: " + wo);
                Is(System.Windows.Automation.AutomationProperties.GetItemStatus(c) == (on ? text : "") && System.Windows.Automation.AutomationProperties.GetHelpText(c) == (on ? text : red != null ? T("Check to remove", "Zum Entfernen anhaken") : ""), "for screen readers: " + wo);
            };
            Action<string> cross = name => { var c = CheckBox(f, name); var p = All<System.Windows.Shapes.Path>(c).First(x => x.Name == "h"); Is(p.IsVisible && Math.Abs(p.Data.Bounds.Width - p.Data.Bounds.Height) < .01 && Tint(((System.Windows.Controls.Border)VisualTreeHelper.GetParent(p)).Background) == color("Red"), "red cross instead of a check mark: " + name); };
            Func<string, System.Windows.Controls.Button> popup = text => All<System.Windows.Controls.Button>(f).FirstOrDefault(x => x.IsVisible && x.Content as string == text);
            Action<string, bool> button = (text, red) => { var b = popup(text); Is(b != null && Tint(b.Background) == color(red ? "Red" : "Accent"), "button in the popup: " + text); };
            Func<string, bool> warning = text => Stands(f, T("This page uninstalls, it doesn't install.", "Hier wird deinstalliert, nicht installiert.")) && Stands(f, text);

            var apps = Json.Load<string[][]>("windows-apps.json"); f.presentApps = new HashSet<string>(apps.Select(a => a[0]), StringComparer.OrdinalIgnoreCase); f.installed = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "Discord.Discord", "Brave.Brave" };
            f.onThisPc = new[] { "7-Zip 26.01|26.01", "Audacity|3.7.7", "Blender|5.0.1", "GIMP|3.0.6", "Inkscape|1.4.3", "KeePassXC|2.7.11", "Krita|5.2.14", "LibreOffice|25.8.4", "Notepad++|8.9", "OBS Studio|32.0.4", "VLC media player|3.0.22", "WinSCP|6.5.5" }.Select(x => x.Split('|')).Select(x => new InstalledApp { Name = x[0], Version = x[1], Arp = new[] { @"ARP\Machine\X64\WUT-Probe-" + x[0] } }).ToList(); f.onThisPc[0].Pinned = true;
            f.updates = new List<AppUpdate> { new AppUpdate { Id = "Probe.A", Name = "Probe A", Old = "1.0", New = "2.0" }, new AppUpdate { Id = "Probe.B", Name = "Probe B", Old = "1.0", New = "1.1" } };
            f.startup = new List<StartupEntry> { new StartupEntry { Name = "Probe A", Command = @"C:\Probe\a.exe", Exe = @"C:\Probe\a.exe", On = true, Approval = "Probe", Source = () => "Probe" }, new StartupEntry { Name = "Probe B", Command = @"C:\Probe\b.exe", Exe = @"C:\Probe\b.exe", Approval = "Probe", Source = () => "Probe" } };

            // Every row of every list has the same border, equally high per line in tiles.
            foreach (var page in new[] { "Programme", "Deinstallieren", "Programm-Updates", "Windows-Apps", "Autostart", "Tweaks", "Windows Update", "Werkzeuge" })
            {
                f.Open(page); Pump(150); f.ExpandAll(); Pump(150); var l = boxes(); var lines = All<System.Windows.Controls.Primitives.ToggleButton>(f).Count(x => x.IsVisible && (x is System.Windows.Controls.RadioButton || x is System.Windows.Controls.CheckBox));
                Is(l.Count >= Math.Max(2, lines) && l.All(x => Tint(x.BorderBrush) != color("Bg") && x.ActualHeight > 15), "border around every entry: " + page + " " + l.Count + " at " + lines);
                var locations = l.Select(x => Location(f, x)).ToList(); Is(locations.GroupBy(o => Math.Round(o.Top)).All(g => g.Max(o => o.Height) - g.Min(o => o.Height) < 1.1), "line equally high: " + page);
                Is(locations.All(o => !locations.Any(p => p != o && p.IntersectsWith(o))), "distance between the boxes: " + page);
            }
            // Without borders of their own inside the border: a single entry on a surface.
            f.Open("Windows-ISO"); Pump(150); Is(boxes().Count == 9, "no double border around single cards");

            // Windows apps
            f.Open("Windows-Apps"); Pump(200); Is(Stands(f, T("Remove Windows apps", "Windows-Apps entfernen")) && warning(T("removed for all users. You can get them back from the Microsoft Store.", "für alle Benutzer entfernt. Über den Microsoft Store bekommst du sie zurück.")), "Windows apps marked as removal");
            const string clip = "Clipchamp"; var second = AppEntry.AppName(apps.First(a => a[0] == "Microsoft.Copilot")); status(clip, false, "Red"); var high = box(clip).ActualHeight;
            Click(f, clip); status(clip, true, "Red"); cross(clip); button(T("Remove 1 app", "1 App entfernen"), true); Is(Math.Abs(box(clip).ActualHeight - high) < .1, "box does not jump on checking");
            Click(f, second); status(second, true, "Red"); button(T("Remove 2 apps", "2 Apps entfernen"), true); Click(f, T("2 changes queued", "2 Änderungen vorgemerkt")); Pump(100); Capture(f, image + "-apps.png");
            var kind = All<System.Windows.Controls.TextBlock>(f).Where(x => x.IsVisible && x.Text == T("Remove Windows app for all users", "Windows-App für alle Benutzer entfernen")).ToList(); Is(kind.Count == 2 && kind.All(x => Tint(x.Foreground) == color("Red")), "removals in the popup red and as text");
            FocusImage(f, new[] { clip, "Camera|Kamera" }, image + "-focus.png");
            // The confirmation stays.
            Click(f, T("Remove 2 apps", "2 Apps entfernen")); Is(Stands(f, T("This will be changed", "Das wird geändert")) && Present(f, T("Apply now", "Jetzt anwenden")), "confirmation before removing"); Capture(f, image + "-confirm.png"); Click(f, T("Cancel", "Abbrechen"));

            // Plus a program to remove, then one to install.
            f.Open("Deinstallieren"); Pump(200); Is(warning(T("you have to install it again", "wenn du sie neu installierst")) && !Stands(f, "Microsoft Store"), "uninstalling marked, without a hint about the Store"); Is(!CheckBox(f, "7-Zip 26.01 26.01").IsEnabled, "non-removable ones disabled");
            Click(f, "Audacity 3.7.7"); status("Audacity 3.7.7", true, "Red"); cross("Audacity 3.7.7"); button(T("Remove 3 entries", "3 Einträge entfernen"), true);
            f.Open("Programme"); Pump(200); status("Signal", false, null); high = box("Signal").ActualHeight; Click(f, "Signal"); status("Signal", true, null); Is(Math.Abs(box("Signal").ActualHeight - high) < .1, "tile does not jump"); button(T("Apply", "Anwenden"), false); Is(popup(T("Remove 3 entries", "3 Einträge entfernen")) == null, "mixed, the button is called Apply");
            var gone = All<System.Windows.Controls.TextBlock>(f).Where(x => x.IsVisible && (x.Text == T("Uninstall program", "Programm deinstallieren") || x.Text == T("Remove Windows app for all users", "Windows-App für alle Benutzer entfernen"))).ToList(); var add = All<System.Windows.Controls.TextBlock>(f).Where(x => x.IsVisible && x.Text == T("Install program", "Programm installieren")).ToList();
            Is(gone.Count == 3 && gone.All(x => Tint(x.Foreground) == color("Red")) && add.Count == 1 && Tint(add[0].Foreground) == color("Muted"), "mixed: only removals red"); Capture(f, image + "-mixed.png");
            var gray = CheckBox(f, T("Discord, installed", "Discord, installiert")); Is(!gray.IsEnabled && Tint(All<System.Windows.Controls.Border>(gray).First().Background).A == 0, "installed ones without a surface, so clearly different"); Click(f, T("Discard all", "Alle verwerfen")); status("Signal", false, null);

            // Images of the pages with a selection, normal and in the smallest window. In the small window with two digits too.
            foreach (var small in new[] { false, true })
            {
                var b = f.Width; var h = f.Height; if (small) { f.Width = f.MinWidth; f.Height = f.MinHeight; } Pump(150); Action<string, string[], string> capture = (page, l, name) => { f.Open(page); Pump(150); foreach (var x in l) Click(f, x); Pump(100); Capture(f, image + (small ? "-small-" : "-") + name + ".png"); };
                Action clear = () => { Click(f, All<System.Windows.Controls.Primitives.ToggleButton>(f).Select(x => System.Windows.Automation.AutomationProperties.GetName(x)).First(x => x.EndsWith(T(" queued", " vorgemerkt")))); Click(f, T("Discard all", "Alle verwerfen")); };
                capture("Programme", new[] { "Floorp", "LibreWolf", "Element" }, "programme"); clear(); capture("Deinstallieren", new[] { "Blender 5.0.1", "GIMP 3.0.6" }, "deinstallieren"); button(T("Remove 2 programs", "2 Programme entfernen"), true); clear(); capture("Windows-Apps", new[] { clip, second }, "apps-zu"); clear();
                capture("Tweaks", new[] { T("Turn off activity history", "Aktivitätsverlauf ausschalten"), T("Block location", "Standort sperren") }, "tweaks"); status(T("Block location", "Standort sperren"), true, null); clear(); status(T("Block location", "Standort sperren"), false, null);
                capture("Programm-Updates", new[] { "Probe A" }, "updates"); status("Probe A", true, null); clear(); capture("Autostart", new[] { "Probe B" }, "autostart"); status("Probe B", true, null); clear(); capture("Werkzeuge", new string[0], "tools"); capture("Windows Update", new string[0], "windowsupdate");
                if (small) { f.Open("Deinstallieren"); Pump(150); foreach (var x in f.onThisPc.Where(p => !p.Pinned)) Click(f, x.Name + " " + x.Version); button(T("Remove 11 programs", "11 Programme entfernen"), true); Capture(f, image + "-small-eleven.png"); clear(); }
                f.Width = b; f.Height = h; Pump(150);
            }
            f.onThisPc = pc; f.installed = inst; f.presentApps = present; f.updates = up; f.startup = auto; f.Open("Übersicht"); Pump(100);
        }

        // ---------- Startup in the user interface ----------
        // Invented so that no image shows real entries.
        static List<StartupEntry> StartupSamples()
        {
            Func<string, string, bool, Func<string>, StartupEntry> n = (name, command, on, wo) => new StartupEntry { Name = name, Command = command, Stamp = command, On = on, Approval = "Probe", Source = wo };
            Func<string> du = () => T("Only for you", "Nur für dich"), all = () => T("For all users", "Für alle Benutzer"), folder = () => T("Startup folder", "Autostart-Ordner");
            var l = new List<StartupEntry> { n("Backup Agent", @"""C:\Program Files\Backup Agent\agent.exe"" --tray", true, all), n("Beispiel Chat", @"C:\Program Files\Beispiel Chat\chat.exe --hidden", true, du), n("Example Cloud", @"""C:\Program Files\Example Cloud\cloud.exe"" /background", true, all), n("Music Player", @"""C:\Program Files\Music Player\player.exe""", false, du),
                n("Network Tool", @"\\server\tools\tool.exe", true, du), n("OldSync", @"""C:\Program Files\OldSync\OldSync.exe"" -startup", true, du), n("Photo Import.lnk", @"C:\ProgramData\Startup\Photo Import.lnk", true, folder), n("Updater", "", false, all) };
            Action<int, Finding, Func<string>> state = (i, b, g) => { l[i].State = b; l[i].Reason = g; }; state(4, Finding.Open, () => T("It is on the network.", "Liegt im Netzwerk.")); state(5, Finding.Broken, () => T("File not found: ", "Datei nicht gefunden: ") + @"C:\Program Files\OldSync\OldSync.exe"); state(6, Finding.Broken, () => T("The target of the shortcut is missing: ", "Das Ziel der Verknüpfung fehlt: ") + @"C:\Tools\PhotoImport.exe"); state(7, Finding.Broken, () => T("The command is empty.", "Der Befehl ist leer."));
            return l;
        }
        static string DeleteButton(string name) { return T("Delete " + name, name + " löschen"); }
        static string KeepButton(string name) { return T("Keep " + name, name + " behalten"); }
        static string CleanupButton(int n) { return T("Clean up broken entries (" + n + ")", "Defekte Einträge aufräumen (" + n + ")"); }
        static System.Windows.Controls.Button Button(MainWindow f, string name) { return All<System.Windows.Controls.Button>(f).FirstOrDefault(x => x.IsVisible && !IsRound(x) && (System.Windows.Automation.AutomationProperties.GetName(x) == name || x.Content as string == name)); }
        static System.Windows.Controls.Border StartupBox(MainWindow f, string switches) { DependencyObject o = CheckBox(f, switches); while (!(o is System.Windows.Controls.Border) || ((FrameworkElement)o).Style != f.FindResource("Row")) o = VisualTreeHelper.GetParent(o); return (System.Windows.Controls.Border)o; }
        static List<string> StartupRow(MainWindow f) { return All<System.Windows.Controls.CheckBox>(f).Where(x => x.IsVisible && x.Style == f.FindResource("Switch")).Select(x => System.Windows.Automation.AutomationProperties.GetName(x)).ToList(); }
        static void Clear(MainWindow f) { Click(f, All<System.Windows.Controls.Primitives.ToggleButton>(f).Select(x => System.Windows.Automation.AutomationProperties.GetName(x)).First(x => x.EndsWith(T(" queued", " vorgemerkt")))); Click(f, T("Discard all", "Alle verwerfen")); }

        // Markers, order, colors and button texts, with invented entries.
        static void StartupImages(MainWindow f, string image)
        {
            var old = f.startup; f.startup = StartupSamples(); var corrupt = T(", broken", ", defekt"); Func<string, Color> color = k => Tint((Brush)f.Resources[k]); f.Open("Autostart"); Pump(150);
            Is(string.Join("|", StartupRow(f)) == "OldSync" + corrupt + "|Photo Import.lnk" + corrupt + "|Updater" + corrupt + "|Backup Agent|Beispiel Chat|Example Cloud|Music Player|Network Tool", "broken ones on top: " + string.Join("|", StartupRow(f)));
            Is(All<System.Windows.Controls.TextBlock>(f).Count(x => x.IsVisible && x.Text == T("Broken", "Defekt")) == 3 && Stands(f, T("File not found: ", "Datei nicht gefunden: ") + @"C:\Program Files\OldSync\OldSync.exe") && Stands(f, T("The command is empty.", "Der Befehl ist leer.")) && Stands(f, T("Can't be checked: It is on the network.", "Nicht prüfbar: Liegt im Netzwerk.")), "marker and reasons"); Capture(f, image + ".png");
            Action<string, string> box = (name, kind) =>
            {
                var b = StartupBox(f, name); var c = CheckBox(f, name); var text = kind == "gone" ? T("Will be deleted", "Wird gelöscht") : kind == "on" ? T("Queued", "Vorgemerkt") : "";
                Is(Tint(b.BorderBrush) == color(kind == "gone" ? "Red" : kind == "on" ? "Accent" : "Border") && Tint(b.Background) == color(kind == "gone" ? "RedSoft" : kind == "on" ? "Soft" : "RowSurface"), "border and tint, " + name + " " + kind);
                Is(string.Join("", All<System.Windows.Controls.TextBlock>(b).Where(x => x.IsVisible && (x.Text == T("Will be deleted", "Wird gelöscht") || x.Text == T("Queued", "Vorgemerkt"))).Select(x => x.Text)) == text && System.Windows.Automation.AutomationProperties.GetItemStatus(c) == text, "text with it, " + name + " " + kind); Is(c.IsEnabled == (kind != "gone"), "switch only enabled without deletion, " + name + " " + kind);
            };
            // An intact entry: delete, keep, switch. Never both at once.
            box("Backup Agent", ""); var high = StartupBox(f, "Backup Agent").ActualHeight; Click(f, DeleteButton("Backup Agent")); box("Backup Agent", "gone"); Is(CheckBox(f, "Backup Agent").IsChecked == true && Math.Abs(StartupBox(f, "Backup Agent").ActualHeight - high) < .1, "switch stays in place, nothing jumps"); var p = Button(f, T("Delete 1 entry", "1 Eintrag löschen")); Is(p != null && Tint(p.Background) == color("Red"), "red button in the popup"); Is(f.Export().Count == 0, "deletion does not go into the export");
            Click(f, KeepButton("Backup Agent")); box("Backup Agent", ""); Is(Button(f, T("Delete 1 entry", "1 Eintrag löschen")) == null, "Keep takes it back"); Click(f, "Backup Agent"); box("Backup Agent", "on"); Is(Present(f, T("Apply", "Anwenden")), "switching is called Apply"); Click(f, DeleteButton("Backup Agent")); box("Backup Agent", "gone"); Is(Stands(f, T("1 change", "1 Änderung")) && CheckBox(f, "Backup Agent").IsChecked == true, "deletion replaces switching"); Click(f, KeepButton("Backup Agent"));
            // Cleaning up only queues broken ones. A click in the row enables the button again.
            Click(f, "OldSync" + corrupt); box("OldSync" + corrupt, "on"); Click(f, CleanupButton(3)); foreach (var x in new[] { "OldSync", "Photo Import.lnk", "Updater" }) box(x + corrupt, "gone"); foreach (var x in new[] { "Network Tool", "Backup Agent" }) box(x, ""); Is(Present(f, T("Delete 3 entries", "3 Einträge löschen")) && !Button(f, CleanupButton(3)).IsEnabled, "cleaning up queues the three broken ones");
            Click(f, T("3 changes queued", "3 Änderungen vorgemerkt")); Pump(80); Is(All<System.Windows.Controls.TextBlock>(f).Count(x => x.IsVisible && x.Text == T("Delete startup entry", "Autostart-Eintrag löschen") && Tint(x.Foreground) == color("Red")) == 3, "list in the popup red"); Capture(f, image + "-queued.png"); Click(f, T("3 changes queued", "3 Änderungen vorgemerkt"));
            Click(f, KeepButton("Updater")); Is(Button(f, CleanupButton(3)).IsEnabled && Present(f, T("Delete 2 entries", "2 Einträge löschen")), "enabled again after Keep"); Click(f, "Music Player"); box("Music Player", "on"); Is(Present(f, T("Apply", "Anwenden")) && Button(f, T("Delete 2 entries", "2 Einträge löschen")) == null, "mixed, the button is called Apply"); Clear(f); box("OldSync" + corrupt, "");
            // In the smallest window.
            var w = f.Width; var h = f.Height; f.Width = f.MinWidth; f.Height = f.MinHeight; Pump(150); Click(f, CleanupButton(3)); Click(f, "Beispiel Chat"); Pump(100); Capture(f, image + "-small.png"); Clear(f); f.Width = w; f.Height = h; Pump(100);
            f.Open("Übersicht"); Pump(100); Is(Stands(f, T("4 programs start with Windows, 3 broken", "4 Programme starten mit, 3 defekt")), "overview does not count broken ones");
            f.startup = f.startup.Where(x => !x.Broken).ToList(); f.Open("Autostart"); Pump(100); Is(!All<System.Windows.Controls.Button>(f).Any(x => (x.Content as string ?? "").StartsWith(T("Clean up broken", "Defekte Einträge"))), "no button without broken ones"); f.startup = new List<StartupEntry>(); f.Open("Autostart"); Pump(100); Is(Stands(f, T("Nothing starts on its own.", "Es startet nichts von selbst.")), "empty list"); f.startup = old; f.Open("Übersicht"); Pump(100);
        }

        // ---------- Details in the popup ----------
        static Disclosure Details(MainWindow f, string name) { return All<Disclosure>(f).FirstOrDefault(x => x.IsVisible && x.Style == f.FindResource("Collapse") /* in the popup, not the one on the "Tweaks" page */ && x.Content as string == "Details" && System.Windows.Automation.AutomationProperties.GetName(x) == T("Details about ", "Details zu ") + name); }
        static string CollapseState(Disclosure a) { var p = System.Windows.Automation.Peers.UIElementAutomationPeer.CreatePeerForElement(a); return ((System.Windows.Automation.Provider.IExpandCollapseProvider)p.GetPattern(System.Windows.Automation.Peers.PatternInterface.ExpandCollapse)).ExpandCollapseState.ToString(); }
        static void ClickDetails(MainWindow f, string name) { var b = Details(f, name); Is(b != null, "details of " + name); if (b == null) return; b.IsChecked = b.IsChecked != true; b.Focus(); b.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent)); Pump(80); }
        static System.Windows.Controls.ScrollViewer PopupScroller(MainWindow f) { return All<System.Windows.Controls.ScrollViewer>(f).First(x => x.IsVisible && System.Windows.Automation.AutomationProperties.GetName(x) == T("Queued changes", "Vorgemerkte Änderungen")); }
        // Everything is invented or is in the lists. Nothing is applied.
        static void PopupDetails(MainWindow f, string image)
        {
            var wait = DateTime.Now.AddSeconds(90); while (!f.Ready && DateTime.Now < wait) Pump(200); var inst = f.installed; var packages = f.presentApps; f.installed = new HashSet<string>(StringComparer.OrdinalIgnoreCase); f.presentApps = new HashSet<string>(StringComparer.OrdinalIgnoreCase); f.WithoutLoadError();
            Func<int, string> header = n => T(n + " changes queued", n + " Änderungen vorgemerkt"); var winget = T("WUT gets the latest version with WinGet", "WUT holt die neueste Version mit WinGet"); Func<string, bool> isOpen = id => All<System.Windows.Controls.TextBlock>(PopupScroller(f)).Any(x => x.IsVisible && x.Text.Contains(id));
            f.Open("Programme"); Pump(150); Click(f, "Brave"); Click(f, "Google Chrome"); Capture(f, image + "-collapsed.png"); Click(f, header(2)); Is(!isOpen(winget) && CollapseState(Details(f, "Brave")) == "Collapsed", "details are closed at first"); Capture(f, image + "-closed.png");
            var kn = Details(f, "Brave"); Is(kn.IsTabStop && kn.Focusable && kn.FocusVisualStyle != null && System.Windows.Input.KeyboardNavigation.GetAcceptsReturn(kn), "details reachable with the keyboard");
            ClickDetails(f, "Brave"); Is(isOpen(winget) && isOpen("Brave.Brave") && !isOpen("Google.Chrome") && CollapseState(Details(f, "Brave")) == "Expanded" && CollapseState(Details(f, "Google Chrome")) == "Collapsed", "only Brave expanded"); Capture(f, image + "-open.png");
            var words = All<System.Windows.Controls.TextBlock>(PopupScroller(f)).Where(x => x.IsVisible && x.Text.Contains(winget)).ToList(); var technology = All<System.Windows.Controls.TextBlock>(PopupScroller(f)).First(x => x.IsVisible && x.Text.Contains("Brave.Brave")); Is(words.Count == 1 && technology.FontSize < words[0].FontSize && technology.FontSize >= 11, "technical part smaller below");

            // Redraw, change page, language and state: details and focus stay.
            Details(f, "Brave").Focus(); f.DrawBottom(); Pump(80); Is(isOpen("Brave.Brave") && Focus(f) == T("Details about Brave", "Details zu Brave"), "open after redrawing, focus stays: " + Focus(f)); f.Open("Tweaks"); Pump(100); Is(isOpen("Brave.Brave") && !isOpen("Google.Chrome"), "open after changing the page");
            var de = Localization.German; f.Speak(!de, false); Pump(100); Is(isOpen("Brave.Brave") && isOpen(T("WUT gets the latest version", "WUT holt die neueste Version")) && CollapseState(Details(f, "Brave")) == "Expanded", "open and translated after changing the language"); f.Speak(de, false); f.Open("Programme"); Pump(100); Click(f, "Signal"); Is(isOpen("Brave.Brave"), "stays open if something is added"); Click(f, "Signal");
            Click(f, header(2)); Click(f, header(2)); Is(isOpen("Brave.Brave"), "stays open if the popup collapses and expands");
            // Screen reader and keys take the same path as a click.
            var peer = (System.Windows.Automation.Provider.IExpandCollapseProvider)System.Windows.Automation.Peers.UIElementAutomationPeer.CreatePeerForElement(Details(f, "Google Chrome")).GetPattern(System.Windows.Automation.Peers.PatternInterface.ExpandCollapse); peer.Expand(); peer.Expand(); Pump(80); Is(isOpen("Google.Chrome"), "screen reader expands"); peer.Collapse(); Pump(80); Is(!isOpen("Google.Chrome"), "and collapses again");
            Action<System.Windows.Input.Key> key = k => { Details(f, "Google Chrome").RaiseEvent(new System.Windows.Input.KeyEventArgs(System.Windows.Input.Keyboard.PrimaryDevice, PresentationSource.FromVisual(f), 0, k) { RoutedEvent = System.Windows.Input.Keyboard.KeyDownEvent }); Pump(80); }; key(System.Windows.Input.Key.Enter); Is(isOpen("Google.Chrome"), "Enter key expands"); key(System.Windows.Input.Key.Enter); Is(!isOpen("Google.Chrome"), "Enter key collapses");
            ClickDetails(f, "Brave"); Is(!isOpen("Brave.Brave") && CollapseState(Details(f, "Brave")) == "Collapsed", "collapsed again"); ClickDetails(f, "Brave"); Click(f, T("Discard: Brave", "Brave verwerfen")); Is(Focus(f) == T("Discard: Google Chrome", "Google Chrome verwerfen"), "focus after discarding: " + Focus(f)); Click(f, "Brave"); Is(!isOpen("Brave.Brave"), "queued anew starts collapsed"); Click(f, T("Discard all", "Alle verwerfen"));

            // Every kind that can be queued, all expanded.
            f.Open("Übersicht"); Pump(100); var sample = StartupSamples(); Action all = () =>
            {
                f.Remember(MainWindow.ItemApp(new[] { "Brave.Brave", "Brave", "Browser with an ad blocker", "Browser mit Werbeblocker" })); f.Remember(MainWindow.ItemApp(Json.Load<Dictionary<string, string[][]>>("programs.json").Values.SelectMany(x => x).First(x => x[0] == "direkt:nvidia-app")));
                f.Remember(MainWindow.ItemUpdate(new AppUpdate { Id = "Probe.A", Name = "Probe A", Old = "1.0", New = "2.0" })); f.Remember(MainWindow.ItemRemove(new InstalledApp { Name = "Probe B", Version = "2.0", Vendor = "Probe GmbH", Arp = new[] { @"ARP\User\X64\WUT-Probe" } })); f.Remember(MainWindow.ItemWindowsApp(Json.Load<string[][]>("windows-apps.json")[0]));
                var tw = Json.Load<Dictionary<string, Tweak[]>>("tweaks.json"); f.Remember(MainWindow.ItemTweak(tw.Values.SelectMany(x => x).First(x => x.id == "standort"))); f.Remember(MainWindow.ItemMode(tw["Windows Update"][1], tw["Windows Update"])); f.Remember(MainWindow.ItemStartup(sample[0])); f.Remember(MainWindow.ItemDelete(sample[5]));
                f.Remember(MainWindow.ItemJunk(new Junk { Id = "probe", Name = () => T("Thumbnails", "Miniaturansichten"), Text = () => T("Windows creates them again when needed", "Windows legt sie bei Bedarf neu an"), Location = () => @"C:\Probe\thumbcache_*.db", Size = 52428800 }));
            };
            all(); Pump(100); Click(f, header(10)); var buttons = All<Disclosure>(PopupScroller(f)).ToList(); Is(buttons.Count == 10 && buttons.Select(x => System.Windows.Automation.AutomationProperties.GetName(x)).Distinct().Count() == 10, "details for every kind, names unique: " + buttons.Count);
            var names = buttons.Select(x => System.Windows.Automation.AutomationProperties.GetName(x).Substring(T("Details about ", "Details zu ").Length)).ToList();
            foreach (var n in names) { ClickDetails(f, n); var r = PopupScroller(f); var o = Location(f, Details(f, n)); var v = Location(f, r); Is(o.Top >= v.Top - 1 && o.Bottom <= v.Bottom + 1, "name stays in view on expanding: " + n); }
            var texts = All<System.Windows.Controls.TextBlock>(PopupScroller(f)).Where(x => x.IsVisible).Select(x => x.Text).ToList(); foreach (var s in new[] { "Brave.Brave", "11.0.9.603", T("Version 1.0 is replaced with 2.0", "Version 1.0 wird durch 2.0 ersetzt"), "WUT-Probe", "Microsoft.Copilot", "DisableLocation", "NoAutoUpdate", T("On → Off", "An → Aus"), "OldSync.exe", "thumbcache" }) Is(texts.Any(x => x.Contains(s)), "is in the details: " + s);
            Is(texts.Contains(T("Has side effects", "Mit Nebenwirkung")) && texts.Contains(T("Risky", "Riskant")), "side effect and risk stated"); Is(All<System.Windows.Controls.TextBlock>(PopupScroller(f)).Count(x => x.IsVisible && x.FontWeight == FontWeights.SemiBold && Tint(x.Foreground) == Tint((Brush)f.Resources["Red"])) == 4, "three removals and the risk are red"); PopupScroller(f).ScrollToTop(); Pump(80); Capture(f, image + "-all.png");

            // In the smallest window: completely inside the window, a part of the page stays free, everything can be reached.
            var w = f.Width; var h = f.Height; f.Width = f.MinWidth; f.Height = f.MinHeight; Pump(200); Action<string> border = wo =>
            {
                var c = (FrameworkElement)f.Content; DependencyObject x = PopupScroller(f); while (!(x is System.Windows.Controls.Border) || ((System.Windows.Controls.Border)x).BorderThickness != new Thickness(1)) x = VisualTreeHelper.GetParent(x); var p = Location(f, (FrameworkElement)x);
                Is(p.Left >= 232 + 120 && p.Top >= 90 && p.Right <= c.ActualWidth - 20 && p.Bottom <= c.ActualHeight - 12, "popup in the window, " + wo + ": " + p + " in " + c.ActualWidth + " x " + c.ActualHeight); var r = PopupScroller(f); Is(r.ScrollableHeight > 0 && r.Focusable, "list scrolls, with keys too, " + wo); r.ScrollToEnd(); Pump(80); var last = Location(f, All<Disclosure>(r).Last()); var v = Location(f, r); Is(Math.Abs(r.VerticalOffset - r.ScrollableHeight) < 1 && last.Top < v.Bottom, "end reachable, " + wo);
            };
            border("all kinds"); Capture(f, image + "-small-end.png"); PopupScroller(f).ScrollToTop(); Pump(80); Capture(f, image + "-small.png"); f.QueueUp(new string[0], "Import"); Pump(100); Capture(f, image + "-small-message.png"); f.Width = w; f.Height = h; Pump(150);

            // The confirmation says the same word for word.
            var here = texts.Where(x => x.Length > 25).ToList(); Click(f, T("Apply", "Anwenden")); Pump(100); var there = All<System.Windows.Controls.TextBlock>(f).Where(x => x.IsVisible && !PopupScroller(f).IsAncestorOf(x)).Select(x => x.Text).ToList(); foreach (var s in here) Is(there.Contains(s), "is the same in the confirmation: " + s); Capture(f, image + "-confirm.png"); Click(f, T("Cancel", "Abbrechen")); Pump(100); Is(CollapseState(Details(f, "Probe A")) == "Expanded", "still open after cancelling"); Click(f, T("Discard all", "Alle verwerfen"));

            // Many entries.
            f.Width = f.MinWidth; f.Height = f.MinHeight; for (int i = 1; i <= 60; i++) f.Remember(MainWindow.ItemUpdate(new AppUpdate { Id = "Probe." + i, Name = "Probe " + i, Old = "1.0", New = "2.0" })); Pump(150); Click(f, header(60)); ClickDetails(f, "Probe 40"); var center = PopupScroller(f).VerticalOffset; f.DrawBottom(); Pump(80); Is(isOpen("Probe.40") && Math.Abs(PopupScroller(f).VerticalOffset - center) < 1, "scroll position stays on redrawing: " + center + " und " + PopupScroller(f).VerticalOffset); Is(center > 100, "expanded part moved into view"); border("60 entries"); Click(f, T("Discard all", "Alle verwerfen")); f.Width = w; f.Height = h;
            f.installed = inst; f.presentApps = packages; f.Open("Übersicht"); Pump(100); Is(!Present(f, T("Apply", "Anwenden")), "nothing queued at the end");
        }

        // Really delete and bring back through the history, only with a sample key and a sample folder.
        static void StartupSample(string baseDir, string folder)
        {
            Directory.CreateDirectory(folder); File.WriteAllText(folder + @"\Probe Datei.txt", "x"); Action<string, string> add = (n, b) => RegistryAccess.Write(baseDir + @"\Run", n, b, RegistryValueKind.ExpandString);
            add("Probe Gut", @"%windir%\System32\notepad.exe -x"); add("Probe Weg", @"%windir%\wut-weg\a.exe"); add("Probe Leer", ""); add("Probe Netz", @"\\wut-probe.invalid\x\x.exe"); RegistryAccess.Write(baseDir + @"\Frei\Run", "Probe Weg", Startup.Value(false), RegistryValueKind.Binary);
        }
        static void StartupFlow(MainWindow f, string folder, string baseDir)
        {
            Func<string, string> raw = n => { var r = RegistryAccess.ReadRaw(baseDir + @"\Run", n); return r == null ? null : r.Stamp; }; var corrupt = T(", broken", ", defekt"); Action<string> capture = n => Capture(f, System.IO.Path.Combine(folder, "flow-start-" + n + ".png")); Action<Func<bool>, string> until = (g, what) => { var timer = System.Diagnostics.Stopwatch.StartNew(); while (!g() && timer.Elapsed.TotalSeconds < 120) Pump(100); if (timer.Elapsed.TotalSeconds > 10) Console.WriteLine("slow: " + what + " after " + timer.Elapsed.TotalSeconds.ToString("0") + " s"); Is(g(), what + ", list: " + string.Join("|", StartupRow(f)) + (f.Ready ? "" : ", still loading")); };
            f.Open("Autostart"); until(() => StartupRow(f).Count == 5, "sample entries loaded"); Is(string.Join("|", StartupRow(f)) == "Probe Leer" + corrupt + "|Probe Weg" + corrupt + "|Probe Datei.txt|Probe Gut|Probe Netz", "order of the sample entries: " + string.Join("|", StartupRow(f)));
            f.everySecond = InstantSeconds;
            // Import and export transfer no deletion.
            Click(f, DeleteButton("Probe Gut")); Is(f.Export().Count == 0, "deletion not in the export"); Clear(f); var inst = f.installed; var packages = f.presentApps; f.installed = new HashSet<string>(); f.presentApps = new HashSet<string>(); f.QueueUp(MainWindow.ReadSelection("{\"auswahl\":[\"s:" + (baseDir + @"\Frei\Run|Probe Gut").Replace("\\", "\\\\") + "\",\"l:start-1\",\"r:start-1\"]}"), "Import"); f.installed = inst; f.presentApps = packages; Pump(100); Is(!Present(f, T("Apply", "Anwenden")) && !Present(f, T("Delete 1 entry", "1 Eintrag löschen")) && Stands(f, T("3 unknown entries skipped", "3 unbekannte Einträge übergangen")), "deletion from a file is skipped");
            // Confirmation for an intact entry
            Click(f, DeleteButton("Probe Gut")); Click(f, T("Delete 1 entry", "1 Eintrag löschen")); Is(Stands(f, T("Only the startup entry is deleted, not the program. Turning it off is often enough.", "Nur der Autostart-Eintrag wird gelöscht, nicht das Programm. Ausschalten reicht oft.")), "confirmation explains the deletion"); capture("nachfrage"); Click(f, T("Cancel", "Abbrechen")); Clear(f);
            // Clean up, one of them changes beforehand.
            var empty = raw("Probe Leer"); var gone = raw("Probe Weg"); Click(f, CleanupButton(2)); Is(Present(f, T("Delete 2 entries", "2 Einträge löschen")) && raw("Probe Leer") == empty && raw("Probe Weg") == gone, "only queued, nothing deleted yet"); RegistryAccess.Write(baseDir + @"\Run", "Probe Leer", "wut-anders.exe", RegistryValueKind.String); var differs = raw("Probe Leer");
            Click(f, T("Delete 2 entries", "2 Einträge löschen")); Is(!Stands(f, T("Turning it off is often enough", "Ausschalten reicht oft")), "without this explanation for broken ones"); Click(f, PointCheck); Click(f, T("Apply now", "Jetzt anwenden")); Click(f, T("Delete startup entries", "Autostart-Einträge löschen")); until(() => Stands(f, T("Not everything worked", "Nicht alles hat geklappt")), "result reported");
            Is(Stands(f, T("This entry has changed in the meantime", "Dieser Eintrag hat sich inzwischen geändert")) && !Stands(f, T("stays queued", "bleibt vorgemerkt")) && raw("Probe Leer") == differs && raw("Probe Weg") == null && RegistryAccess.ReadRaw(baseDir + @"\Frei\Run", "Probe Weg") == null && raw("Probe Gut") != null && raw("Probe Netz") != null, "changed one stays, broken one is gone, nothing else"); capture("ergebnis"); Click(f, T("Close", "Schließen"));
            until(() => StartupRow(f).Count == 4, "list fresh after deleting"); Is(!All<System.Windows.Controls.Button>(f).Any(x => x.IsVisible && (x.Content as string ?? "").StartsWith(T("Delete 1", "1 Eintrag"))), "job is empty");
            // A file
            Click(f, DeleteButton("Probe Datei.txt")); Click(f, T("Delete 1 entry", "1 Eintrag löschen")); Click(f, PointCheck); Click(f, T("Apply now", "Jetzt anwenden")); Click(f, T("Delete startup entries", "Autostart-Einträge löschen")); until(() => Stands(f, T("Probe Datei.txt: done.", "Probe Datei.txt: erledigt.")), "file deletion reported"); var file = f.startup.Where(x => x.FilePath != null).Select(x => x.FilePath).FirstOrDefault(); Click(f, T("Close", "Schließen")); until(() => StartupRow(f).Count == 3, "file missing in the list");
            // Undo through the history
            f.Open("Verlauf"); Pump(200); var back = T("Undo: Probe Weg", "Probe Weg rückgängig machen"); Is(Present(f, back) && Present(f, T("Undo: Probe Datei.txt", "Probe Datei.txt rückgängig machen")) && Stands(f, T("Startup entry deleted", "Autostart-Eintrag gelöscht")), "history offers undo"); capture("verlauf");
            foreach (var n in new[] { "Probe Weg", "Probe Datei.txt" }) { Click(f, T("Undo: " + n, n + " rückgängig machen")); Is(Stands(f, T("Restore startup entry", "Autostart-Eintrag wiederherstellen")), "confirmation before bringing back"); Click(f, PointCheck); Click(f, T("Apply now", "Jetzt anwenden")); until(() => Stands(f, n + T(": done.", ": erledigt.")), "brought back: " + n); Click(f, T("Close", "Schließen")); Pump(200); Is(!Present(f, T("Undo: " + n, n + " rückgängig machen")), "undone only once: " + n); }
            Is(raw("Probe Weg") == gone && !Startup.IsOn(RegistryAccess.Read(baseDir + @"\Frei\Run", "Probe Weg") as byte[]), "entry back with its switch"); f.Open("Autostart"); until(() => StartupRow(f).Count == 5 && StartupRow(f)[0].StartsWith("Probe Weg") && StartupRow(f).Contains("Probe Datei.txt"), "in the list again");
            var done = DateTime.Now.AddSeconds(90); while (!f.Ready && DateTime.Now < done) Pump(200);
        }

        // It only fades in if Windows allows animations, and afterwards everything is fully visible.
        static void Moves()
        {
            var old = MainWindow.Motion; var e = new System.Windows.Controls.Border(); var b = new System.Windows.Controls.ProgressBar();
            MainWindow.Motion = () => false; MainWindow.Fade(e); MainWindow.Endless(b, true); Is(!e.HasAnimatedProperties && !b.HasAnimatedProperties && b.IsIndeterminate, "without animations in Windows nothing moves"); MainWindow.Endless(b, false); Is(b.Opacity == 1 && !b.IsIndeterminate, "bar fully visible afterwards");
            MainWindow.Motion = () => true; MainWindow.Fade(e); MainWindow.Endless(b, true); Is(e.HasAnimatedProperties && b.HasAnimatedProperties, "with animations it fades in"); Pump(400); Is(e.Opacity == 1, "fading in ends fully visible"); MainWindow.Endless(b, false); Is(b.Opacity == 1, "bar stops"); MainWindow.Motion = old;
        }

        static IEnumerable<T> All<T>(DependencyObject o) where T : DependencyObject
        {
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(o); i++) { var k = VisualTreeHelper.GetChild(o, i); if (k is T) yield return (T)k; foreach (var x in All<T>(k)) yield return x; }
        }
        // The round button next to the version has the same name as the menu item and the button in the settings. Click, Present and Button never mean it, Focus calls it "round:".
        static bool IsRound(DependencyObject x) { var b = x as System.Windows.Controls.Button; return b != null && b.Style == b.TryFindResource("Round"); }
        static System.Windows.Controls.Button SearchButton(MainWindow f) { return All<System.Windows.Controls.Button>(f).Single(IsRound); }
        // Like a real click: a disabled button does nothing.
        static void ClickRound(MainWindow f) { var b = SearchButton(f); if (!b.IsEnabled) return; b.Focus(); b.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent)); }
        static void Click(MainWindow f, string name)
        {
            var b = All<System.Windows.Controls.Primitives.ButtonBase>(f).FirstOrDefault(x => !IsRound(x) && (System.Windows.Automation.AutomationProperties.GetName(x) == name || x.Content as string == name) && x.IsVisible && x.IsEnabled);
            Is(b != null, "button " + name); if (b == null) return;
            var c = b as System.Windows.Controls.Primitives.ToggleButton; if (c != null && !(c is System.Windows.Controls.RadioButton)) c.IsChecked = c.IsChecked != true;
            b.Focus(); b.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent)); Pump(80); // The timer behind it has low priority: drawing always comes first.
        }
        static System.Windows.Controls.CheckBox CheckBox(MainWindow f, string name) { return All<System.Windows.Controls.CheckBox>(f).FirstOrDefault(x => System.Windows.Automation.AutomationProperties.GetName(x) == name); }
        static bool Stands(MainWindow f, string text) { return All<System.Windows.Controls.TextBlock>(f).Any(x => x.IsVisible && x.Text.Contains(text)); }

        static bool Present(MainWindow f, string button) { return All<System.Windows.Controls.Primitives.ButtonBase>(f).Any(x => !IsRound(x) && (System.Windows.Automation.AutomationProperties.GetName(x) == button || x.Content as string == button) && x.IsVisible && x.IsEnabled); }
        static string Focus(MainWindow f) { var e = System.Windows.Input.FocusManager.GetFocusedElement(f) as DependencyObject; if (e == null) return ""; var n = (IsRound(e) ? "rund:" : "") + System.Windows.Automation.AutomationProperties.GetName(e); var c = e as System.Windows.Controls.ContentControl; return n != "" ? n : c == null ? "" : c.Content as string ?? ""; }
        static string PointCheck { get { return T("Create a restore point", "Wiederherstellungspunkt erstellen"); } }

        static Rect Location(MainWindow f, FrameworkElement e) { return e.TransformToAncestor((Visual)f.Content).TransformBounds(new Rect(0, 0, e.ActualWidth, e.ActualHeight)); }
        // The popup is completely inside the window at the bottom right, and the page can be scrolled out from under it.
        static void Floats(MainWindow f)
        {
            var c = (FrameworkElement)f.Content; DependencyObject o = All<System.Windows.Controls.Button>(f).First(x => x.IsVisible && x.Content as string == T("Apply", "Anwenden")); while (!(o is System.Windows.Controls.Border) || ((FrameworkElement)o).ActualWidth < 250) o = VisualTreeHelper.GetParent(o);
            var p = Location(f, (FrameworkElement)o); Is(p.Left > 232 && p.Top > 0 && p.Right < c.ActualWidth - 12 && p.Right > c.ActualWidth - 40 && p.Bottom < c.ActualHeight && p.Bottom > c.ActualHeight - 40, "popup at the bottom right: " + p);
            var page = All<System.Windows.Controls.ScrollViewer>(f).Where(x => x.IsVisible).OrderByDescending(x => x.ActualWidth * x.ActualHeight).First(); var state = page.VerticalOffset; page.ScrollToEnd(); Pump(100);
            var last = All<System.Windows.Controls.CheckBox>(page).Where(x => x.IsVisible).Max(x => Location(f, x).Bottom); Is(last <= p.Top, "last row free: " + last + " over " + p.Top); page.ScrollToVerticalOffset(state); Pump(100);
        }

        // The three links below the version: target, name, hint, keyboard and space.
        static void Shortcuts(MainWindow f, string image)
        {
            var names = new[] { T("Open GitHub project", "GitHub-Projekt öffnen"), T("Open website", "Webseite öffnen"), T("Donate on Ko-fi", "Auf Ko-Fi spenden") };
            var l = All<System.Windows.Controls.Button>(f).Where(x => names.Contains(System.Windows.Automation.AutomationProperties.GetName(x))).ToList();
            Is(l.Count == 3 && l.All(x => x.IsVisible && x.IsEnabled && x.ToolTip as string == System.Windows.Automation.AutomationProperties.GetName(x)), "three links with name and hint"); if (l.Count != 3) return;
            Is(l.All(x => x.Focusable && x.IsTabStop && x.FocusVisualStyle != null), "links reachable with Tab, focus visible");
            var targets = new List<string>(); var old = f.openPage; f.openPage = targets.Add; try { foreach (var n in names) { Click(f, n); Is(Focus(f) == n, "focus on " + n); } } finally { f.openPage = old; }
            Is(string.Join("|", targets) == "https://github.com/nilszh/win-utility-tools|https://wut.nilszh.de|https://ko-fi.com/nilszh", "addresses: " + string.Join("|", targets));
            var version = All<System.Windows.Controls.Button>(f).First(x => System.Windows.Automation.AutomationProperties.GetName(x).StartsWith("WUT ")); version.Focus(); var row = new List<string>();
            // Between version and links is the search button, after them the gear.
            names = new[] { "rund:" + T("Check for updates", "Nach Updates suchen") }.Concat(names).Concat(new[] { T("Settings", "Einstellungen") }).ToArray();
            foreach (var n in names) { ((UIElement)System.Windows.Input.FocusManager.GetFocusedElement(f)).MoveFocus(new System.Windows.Input.TraversalRequest(System.Windows.Input.FocusNavigationDirection.Next)); row.Add(Focus(f)); } Is(row.SequenceEqual(names), "tab order: " + string.Join("|", row));
            var b = f.Width; var h = f.Height; f.Width = f.MinWidth; f.Height = f.MinHeight; Pump(200);
            var c = (FrameworkElement)f.Content; var menu = Location(f, All<System.Windows.Controls.ScrollViewer>(f).First(x => x.IsVisible && Location(f, x).Left < 1)); var v = Location(f, version);
            Is(menu.Bottom <= v.Top && l.All(x => { var o = Location(f, x); return o.Top >= v.Bottom && o.Bottom <= c.ActualHeight && o.Left >= 0 && o.Right <= 232; }), "links free below menu and version in the smallest window");
            Capture(f, image + "-small-links.png"); f.Width = b; f.Height = h; Pump(200);
        }

        // The gear to the right of the links: the only way in the menu to the settings, space, active state, keys and screen reader.
        static void Gear(MainWindow f, string image)
        {
            var name = T("Settings", "Einstellungen"); Func<List<System.Windows.Controls.Button>> all = () => All<System.Windows.Controls.Button>(f).Where(x => x.IsVisible && System.Windows.Automation.AutomationProperties.GetName(x) == name).ToList();
            var l = all(); Is(l.Count == 1 && l[0] is NavButton, "settings only as a gear now: " + l.Count); if (l.Count != 1 || !(l[0] is NavButton)) return;
            var z = (NavButton)l[0]; Func<System.Windows.Controls.Button> neighbor = () => All<System.Windows.Controls.Button>(f).First(x => System.Windows.Automation.AutomationProperties.GetName(x) == T("Donate on Ko-fi", "Auf Ko-Fi spenden")); /* is created anew on switching the language */ var version = All<System.Windows.Controls.Button>(f).First(x => System.Windows.Automation.AutomationProperties.GetName(x).StartsWith("WUT "));
            var peer = System.Windows.Automation.Peers.UIElementAutomationPeer.CreatePeerForElement(z); var choice = (System.Windows.Automation.Provider.ISelectionItemProvider)peer.GetPattern(System.Windows.Automation.Peers.PatternInterface.SelectionItem);
            var glyph = (System.Windows.Shapes.Path)z.Content; Func<Color> reason = () => Tint(All<System.Windows.Controls.Border>(z).First().Background);
            Func<List<System.Windows.Controls.Button>> marked = () => All<System.Windows.Controls.Button>(f).Where(x => x.IsVisible && (x.Tag as string == "here" || x.Tag as string == "heregone")).ToList();
            Action<bool, string> state = (isOpen, wo) =>
            {
                var m = marked(); Is(m.Count == 1 && (m[0] == z) == isOpen, "exactly one page marked, " + wo + ": " + string.Join("|", m.Select(x => System.Windows.Automation.AutomationProperties.GetName(x))));
                Is(z.IsOpen == isOpen && choice.IsSelected == isOpen, "screen reader knows the state, " + wo); Is(Stands(f, T("Accent color", "Akzentfarbe")) == isOpen, "Einstellungen " + (isOpen ? "offen" : "zu") + ", " + wo);
                Is(isOpen ? reason() == Tint((Brush)f.Resources["NavHere"]) && glyph.StrokeThickness == 2 : glyph.StrokeThickness == 1.5 && reason() != Tint((Brush)f.Resources["NavHere"]), "gear " + (isOpen ? "" : "not ") + "highlighted, " + wo);
            };
            Action<string> space = wo =>
            {
                var o = Location(f, z); var n = Location(f, neighbor()); var c = (FrameworkElement)f.Content; Is(o.Size == n.Size && o.Top == n.Top && o.Left >= n.Right && Math.Abs(o.Right - 220) < 1, "gear as large as the links, in their row on the far right, " + wo + ": " + o + " next to " + n);
                Is(o.Top >= Location(f, version).Bottom && o.Bottom <= c.ActualHeight && Top(f, new Point(o.Left + 17, o.Top + 15)) == z, "gear free and clickable, " + wo);
            };
            Is(z.ToolTip as string == name && z.IsEnabled && z.IsTabStop && z.Focusable && z.Style == neighbor().Style && z.FocusVisualStyle == f.FindResource("FocusMenu"), "gear with hint, keyboard and visible focus"); Is(peer.GetName() == name && peer.GetAutomationControlType() == System.Windows.Automation.Peers.AutomationControlType.Button, "gear for screen readers: " + peer.GetName());

            f.Open("Tweaks"); Pump(100); state(false, "on another page"); space("large window"); Click(f, name); state(true, "after the click"); Is(Focus(f) == name, "focus stays on the gear: " + Focus(f)); Capture(f, image + "-gear.png"); Click(f, name); state(true, "after the second click");
            Click(f, "Tweaks"); state(false, "left through the menu"); f.Open("Einstellungen"); Pump(100); state(true, "opened without a click");
            // Keys and screen reader take the same path as a click.
            Action<System.Windows.Input.Key, bool> key = (k, ab) => { z.RaiseEvent(new System.Windows.Input.KeyEventArgs(System.Windows.Input.Keyboard.PrimaryDevice, PresentationSource.FromVisual(f), 0, k) { RoutedEvent = ab ? System.Windows.Input.Keyboard.KeyDownEvent : System.Windows.Input.Keyboard.KeyUpEvent }); };
            f.Open("Übersicht"); z.Focus(); key(System.Windows.Input.Key.Enter, true); Pump(80); state(true, "with the Enter key"); f.Open("Übersicht"); z.Focus(); SpaceKey(f, z); Pump(80); state(true, "with the space bar");
            f.Open("Übersicht"); Pump(80); state(false, "on the overview again"); choice.Select(); Pump(80); state(true, "with the screen reader");
            // Name and hint follow the language, the state stays.
            var de = Localization.German; f.Speak(!de, false); Pump(100); var differs = T("Settings", "Einstellungen"); Is(differs != name && System.Windows.Automation.AutomationProperties.GetName(z) == differs && z.ToolTip as string == differs && Top(f, new Point(Location(f, z).Left + 17, Location(f, z).Top + 15)) == z, "gear follows the language"); state(true, "after changing the language"); f.Speak(de, false); Pump(100);
            // Smallest window, update offered, version menu open above it.
            var b = f.Width; var h = f.Height; f.Width = f.MinWidth; f.Height = f.MinHeight; var fresh = f.newVersion; f.newVersion = Rel("v0.12.0"); f.DrawBottom(); Pump(200); space("smallest window with update"); state(true, "kleinstes Fenster");
            Click(f, System.Windows.Automation.AutomationProperties.GetName(version)); var entry = All<System.Windows.Controls.Button>(f).First(x => x.IsVisible && System.Windows.Automation.AutomationProperties.GetName(x) == T("Older version …", "Ältere Version …")); Is(Location(f, entry).Bottom < Location(f, version).Top + 5 && Location(f, z).Bottom <= ((FrameworkElement)f.Content).ActualHeight, "version menu does not cover the gear"); Capture(f, image + "-small-gear.png");
            f.OnKey(System.Windows.Input.Key.Escape, false); Pump(100); f.newVersion = fresh; f.Width = b; f.Height = h; f.Open("Tweaks"); Pump(200); state(false, "at the end");
        }

        // Popup, version menu, confirmation and older versions. Everything is cancelled, releases are invented.
        static void BottomLeft(MainWindow f, string image)
        {
            var wait = DateTime.Now.AddSeconds(90); do Pump(300); while (!f.Ready && DateTime.Now < wait);
            f.current = new Version(0, 11, 0); f.newVersion = null; f.verified = false; f.fetchReleases = Invented; f.fetchVersion = t => Rel(t); f.Open("Tweaks"); Pump(200); f.ExpandAll(); Pump(200);
            Is(!Present(f, T("Apply", "Anwenden")), "no popup without a selection"); Func<double> height = () => All<System.Windows.Controls.ScrollViewer>(f).Where(x => x.IsVisible).OrderByDescending(x => x.ActualWidth * x.ActualHeight).First().ExtentHeight; var before = height(); Is(Stands(f, T("Not checked", "Nicht geprüft")), "state: not checked"); f.verified = true; f.DrawBottom(); Pump(50); Is(Stands(f, T("Up to date", "Aktuell")), "state: up to date");
            Shortcuts(f, image); Gear(f, image);
            Click(f, T("WUT 0.11.0, Up to date, open menu", "WUT 0.11.0, Aktuell, Menü öffnen")); Is(Present(f, T("Check for updates", "Nach Updates suchen")) && Present(f, T("Older version …", "Ältere Version …")) && !All<System.Windows.Controls.Button>(f).Any(x => System.Windows.Automation.AutomationProperties.GetName(x).StartsWith(T("Install update to", "Update auf"))), "menu without update"); Is(Focus(f) == T("Check for updates", "Nach Updates suchen"), "focus in the menu: " + Focus(f));
            Is(f.OnKey(System.Windows.Input.Key.Escape, false), "Esc in the menu"); Pump(100); Is(!Present(f, T("Older version …", "Ältere Version …")) && Focus(f).StartsWith("WUT 0.11.0"), "Esc closes the menu, focus back: " + Focus(f));

            Click(f, T("Turn off activity history", "Aktivitätsverlauf ausschalten")); Click(f, T("Block location", "Standort sperren")); Is(Present(f, T("Apply", "Anwenden")) && Stands(f, T("2 changes", "2 Änderungen")) && !Present(f, T("Discard all", "Alle verwerfen")), "popup appears collapsed"); Floats(f); Capture(f, image + "-closed.png");
            Click(f, T("2 changes queued", "2 Änderungen vorgemerkt")); Is(Present(f, T("Discard all", "Alle verwerfen")) && Present(f, T("Discard: Block location", "Standort sperren verwerfen")), "popup expanded"); Capture(f, image + "-open.png");
            Click(f, T("Discard: Turn off activity history", "Aktivitätsverlauf ausschalten verwerfen")); Is(Stands(f, T("1 change", "1 Änderung")) && !Present(f, T("Discard: Turn off activity history", "Aktivitätsverlauf ausschalten verwerfen")) && Present(f, T("Discard: Block location", "Standort sperren verwerfen")), "single entry removed"); Is(Focus(f) == T("Discard: Block location", "Standort sperren verwerfen"), "focus on the next one: " + Focus(f));
            Click(f, T("Turn off activity history", "Aktivitätsverlauf ausschalten")); Is(Stands(f, T("2 changes", "2 Änderungen")), "switch and popup agree");

            Click(f, T("Apply", "Anwenden")); var h = CheckBox(f, PointCheck); Is(Stands(f, T("This will be changed", "Das wird geändert")) && Stands(f, "EnableActivityFeed") && Stands(f, " → ") && h != null && h.IsChecked == true, "confirmation with values and check mark set"); Is(Focus(f) == T("Apply now", "Jetzt anwenden"), "focus in the confirmation: " + Focus(f)); Is(f.OnKey(System.Windows.Input.Key.Enter, true) && !f.OnKey(System.Windows.Input.Key.Enter, false), "held Enter key does not confirm"); Capture(f, image + "-confirmation.png");
            Click(f, PointCheck); Is(h.IsChecked == false, "check mark can be cleared"); Click(f, T("Cancel", "Abbrechen")); Is(!Stands(f, T("This will be changed", "Das wird geändert")) && Stands(f, T("2 changes", "2 Änderungen")) && Present(f, T("Discard: Block location", "Standort sperren verwerfen")), "Cancel keeps the selection"); Is(Focus(f) == T("Apply", "Anwenden"), "focus back in the popup: " + Focus(f));
            Click(f, T("Apply", "Anwenden")); Is(CheckBox(f, PointCheck).IsChecked == true, "check mark is set again"); f.OnKey(System.Windows.Input.Key.Escape, false); Pump(100); Is(!Stands(f, T("This will be changed", "Das wird geändert")) && Stands(f, T("2 changes", "2 Änderungen")), "Esc cancels and keeps the selection");
            f.OnKey(System.Windows.Input.Key.Escape, false); Pump(100); Is(!Present(f, T("Discard all", "Alle verwerfen")) && Present(f, T("Apply", "Anwenden")), "Esc collapses the popup"); Click(f, T("2 changes queued", "2 Änderungen vorgemerkt")); Click(f, T("Discard all", "Alle verwerfen")); Is(!Present(f, T("Apply", "Anwenden")) && !Present(f, T("Discard all", "Alle verwerfen")), "popup disappears"); Is(Math.Abs(height() - before) < 1, "extra space gone again: " + before + " und " + height());

            // Many entries in the smallest window.
            f.newVersion = Rel("v0.12.0"); var b = f.Width; var g = f.Height; f.Width = f.MinWidth; f.Height = f.MinHeight; Pump(200); foreach (var t in All<System.Windows.Controls.CheckBox>(f).Where(x => x.IsVisible && x.IsEnabled).Take(12).ToList()) t.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent)); Pump(200);
            Click(f, T("12 changes queued", "12 Änderungen vorgemerkt")); Pump(200); Capture(f, image + "-small-open.png"); Floats(f);
            Click(f, T("Apply", "Anwenden")); Capture(f, image + "-small-confirmation.png"); Is(CheckBox(f, PointCheck) != null && Present(f, T("Apply now", "Jetzt anwenden")), "check mark and buttons stay visible"); Click(f, T("Cancel", "Abbrechen"));
            Is(Stands(f, T("Update available", "Update verfügbar")), "state: update available"); Click(f, T("WUT 0.11.0, Update available, open menu", "WUT 0.11.0, Update verfügbar, Menü öffnen")); Is(Present(f, T("Install update to 0.12.0", "Update auf 0.12.0 installieren")), "menu with update"); Capture(f, image + "-small-menu.png");
            Click(f, T("Older version …", "Ältere Version …")); Pump(400); var v = string.Join("|", All<System.Windows.Controls.Button>(f).Where(x => x.IsVisible).Select(x => System.Windows.Automation.AutomationProperties.GetName(x)).Where(x => x.StartsWith("Version ")));
            Is(v == T("Version 0.10.0 from 24-12-2026|Version 0.4.0 from 23-12-2026", "Version 0.10.0 vom 24-12-2026|Version 0.4.0 vom 23-12-2026"), "choice of older versions: " + v); Is(Stands(f, T("don't have newer features", "kennen neuere Funktionen nicht")) && Stands(f, T("Versions before 0.4.0 were released under the old name", "Versionen vor 0.4.0 sind noch unter dem alten Namen")), "hints about older versions"); Is(Focus(f).StartsWith("Version 0.10.0"), "focus on the newest: " + Focus(f)); Capture(f, image + "-small-older.png");
            Click(f, T("Version 0.4.0 from 23-12-2026", "Version 0.4.0 vom 23-12-2026")); Pump(400); Is(Stands(f, T("Switch to version 0.4.0?", "Zu Version 0.4.0 wechseln?")) && Stands(f, T("won't be installed on its own", "nicht von selbst installiert")) && Stands(f, T("12 changes queued", "12 Änderungen vorgemerkt")), "confirmation before switching"); Capture(f, image + "-small-switch.png"); Click(f, T("Cancel", "Abbrechen"));
            f.Width = b; f.Height = g; Pump(200); Click(f, T("WUT 0.11.0, Update available, open menu", "WUT 0.11.0, Update verfügbar, Menü öffnen")); Capture(f, image + "-menu.png"); Click(f, T("Install update to 0.12.0", "Update auf 0.12.0 installieren")); Pump(400); Is(Stands(f, T("Update to version 0.12.0?", "Auf Version 0.12.0 aktualisieren?")) && Stands(f, "Beispieltext v0.12.0"), "update from the menu"); Click(f, T("Cancel", "Abbrechen"));
            f.current = new Version(0, 4, 0); f.DrawBottom(); Click(f, T("WUT 0.4.0, Update available, open menu", "WUT 0.4.0, Update verfügbar, Menü öffnen")); Click(f, T("Older version …", "Ältere Version …")); Pump(400); Is(Stands(f, T("There is no older version", "Es gibt keine ältere Version")) && Stands(f, T("only download them manually from GitHub", "nur von Hand über GitHub")), "0.4.0: hint about the old name"); Capture(f, image + "-older-040.png"); Click(f, T("Close", "Schließen")); f.current = new Version(0, 11, 0); f.DrawBottom();
            f.fetchReleases = () => { throw new InvalidOperationException(T("GitHub can't be reached: Probe", "GitHub ist nicht erreichbar: Probe")); }; Click(f, T("WUT 0.11.0, Update available, open menu", "WUT 0.11.0, Update verfügbar, Menü öffnen")); Click(f, T("Older version …", "Ältere Version …")); Pump(400); Is(Stands(f, T("That didn't work", "Das hat nicht geklappt")) && Stands(f, T("can't be reached", "nicht erreichbar")), "error at GitHub reported"); Click(f, T("Close", "Schließen"));
            Click(f, T("Discard all", "Alle verwerfen")); Is(!Present(f, T("Apply", "Anwenden")), "nothing queued at the end");
            SearchImages(f, image);
        }

        // The search button: space next to text and menu arrow, and the popup in the smallest window.
        static void SearchImages(MainWindow f, string image)
        {
            var b = f.Width; var g = f.Height; f.Width = f.MinWidth; f.Height = f.MinHeight; f.verified = true; var k = SearchButton(f); var version = All<System.Windows.Controls.Button>(f).First(x => System.Windows.Automation.AutomationProperties.GetName(x).StartsWith("WUT "));
            Is(k.ToolTip as string == T("Check for updates", "Nach Updates suchen") && System.Windows.Automation.AutomationProperties.GetName(k) == k.ToolTip as string && k.IsTabStop && k.Focusable && k.FocusVisualStyle != null, "search button with name, hint and keyboard");
            foreach (var r in new[] { null, Rel("v0.12.0") })
            {
                f.newVersion = r; f.DrawBottom(); Pump(100); var o = Location(f, k); var arrow = Location(f, All<System.Windows.Shapes.Path>(version).Single()); var v = Location(f, version);
                Is(Math.Abs(o.Width - o.Height) < .1 && o.Top >= v.Top && o.Bottom <= v.Bottom && o.Right <= arrow.Left && arrow.Right <= v.Right, "search button round and to the left of the menu arrow: " + o + " in " + v); Is(All<System.Windows.Controls.TextBlock>(version).All(x => { var q = Location(f, x); return q.Right <= o.Left && x.ActualHeight < 25; }), "text on one line and free next to the search button");
                Is(IsRound(Top(f, new Point(o.Left + 14, o.Top + 14))) && !IsRound(Top(f, new Point(arrow.Left + 6, arrow.Top + 3))), "click area separate from the menu");
            }
            FakeWeb.Reply = p => { System.Threading.Thread.Sleep(500); return FakeWeb.Json(200, Answer("v0.12.0")); }; f.newVersion = null; f.DrawBottom(); ClickRound(f); Pump(200); Capture(f, image + "-searching.png");
            var end = DateTime.Now.AddSeconds(30); while (!Present(f, T("Install now", "Jetzt installieren")) && DateTime.Now < end) Pump(100); Pump(100); Capture(f, image + "-small-popup.png"); Click(f, T("Later", "Später")); f.Width = b; f.Height = g; Pump(200); Capture(f, image + "-available.png"); FakeWeb.Reply = FakeWeb.DefaultValue; f.newVersion = null; f.DrawBottom();
        }
        static DependencyObject Top(MainWindow f, Point p) { var x = ((UIElement)f.Content).InputHitTest(p) as DependencyObject; while (x != null && !(x is System.Windows.Controls.Button)) x = VisualTreeHelper.GetParent(x); return x; }

        // Clicks through the user interface. Never confirms real items, only harmless sample items are run.
        static void Flow(MainWindow f, string folder)
        {
            f.Open("Programme"); Pump(200); f.ExpandAll(); Capture(f, System.IO.Path.Combine(folder, "flow-open.png"));
            Console.WriteLine("without icon: " + string.Join(", ", f.WithoutIcon()));
            Click(f, Localization.Name("Browser")); Is(!Stands(f, "LibreWolf") && Stands(f, "Discord"), "Browser collapsed"); Capture(f, System.IO.Path.Combine(folder, "flow-closed.png")); Click(f, Localization.Name("Browser")); Is(Stands(f, "LibreWolf"), "Browser expanded");
            Click(f, T("Collapse all", "Alle einklappen")); Is(!Stands(f, "Discord") && !Stands(f, "Blender"), "all collapsed"); Capture(f, System.IO.Path.Combine(folder, "flow-all-closed.png")); Click(f, T("Expand all", "Alle ausklappen")); Is(Stands(f, "Discord"), "all expanded");
            var large = f.Height; f.Height = 3400; Pump(400); Capture(f, System.IO.Path.Combine(folder, "flow-long.png")); f.Open("Deinstallieren"); Pump(300); Capture(f, System.IO.Path.Combine(folder, "flow-uninstall.png")); f.Open("Windows-Apps"); Pump(300); Capture(f, System.IO.Path.Combine(folder, "flow-apps.png")); f.Height = large;
            Remove(f, folder); Update(f, folder); IsoFlow(f, folder); DownloadFlow(f, folder); FromVendor(f, folder);
            f.Open("Tweaks"); Pump(200); Click(f, T("Turn off activity history", "Aktivitätsverlauf ausschalten")); Click(f, T("Block location", "Standort sperren")); Is(Stands(f, T("2 changes", "2 Änderungen")), "two queued");
            f.Open("Programme"); Pump(200); if (!IconStore.Installed("TailRemote")) { Click(f, "TailRemote"); Is(Stands(f, T("3 changes", "3 Änderungen")) || Stands(f, T("4 changes", "4 Änderungen")), "TailRemote brings Tailscale along"); } Capture(f, System.IO.Path.Combine(folder, "flow-tailremote.png"));
            Click(f, T("Apply", "Anwenden")); Is(Stands(f, T("This will be changed", "Das wird geändert")) && Stands(f, "EnableActivityFeed"), "preview"); Capture(f, System.IO.Path.Combine(folder, "flow-preview.png")); Click(f, T("Cancel", "Abbrechen"));
            Click(f, IconStore.Installed("TailRemote") ? T("2 changes queued", "2 Änderungen vorgemerkt") : Stands(f, T("3 changes", "3 Änderungen")) ? T("3 changes queued", "3 Änderungen vorgemerkt") : T("4 changes queued", "4 Änderungen vorgemerkt")); Capture(f, System.IO.Path.Combine(folder, "flow-view.png")); Click(f, T("Discard all", "Alle verwerfen")); Is(!Present(f, T("Apply", "Anwenden")), "job empty");
            Click(f, T("Load profile", "Profil laden")); Capture(f, System.IO.Path.Combine(folder, "flow-profile.png")); Click(f, Localization.Name("Datenschutz")); Is(Present(f, T("Apply", "Anwenden")), "profile queued");
            var t = f.Run(new List<QueueItem> { new QueueItem { K = "x:1", Name = () => "Probe gut", Kind = () => "Probe", Action = z => { z("Probe"); System.Threading.Thread.Sleep(600); } }, new QueueItem { K = "x:2", Name = () => "Probe schlecht", Kind = () => "Probe", Action = z => { throw new InvalidOperationException("Deliberate error."); } } }, false);
            Pump(250); Is(Stands(f, T("Step 1 of 2", "Schritt 1 von 2")), "progress"); Is(!Present(f, T("Apply", "Anwenden")) && !All<System.Windows.Controls.Button>(f).Any(x => x.IsEnabled && System.Windows.Automation.AutomationProperties.GetName(x).StartsWith("WUT ")), "popup and version disabled while something is running"); Is(!SearchButton(f).IsEnabled, "searching disabled while something is running"); Capture(f, System.IO.Path.Combine(folder, "flow-running.png")); Pump(1200);
            Is(Stands(f, T("Not everything worked", "Nicht alles hat geklappt")) && Stands(f, "Deliberate error."), "error reported"); Capture(f, System.IO.Path.Combine(folder, "flow-result.png")); Click(f, T("Close", "Schließen"));
            f.Open("Werkzeuge"); Pump(200); Click(f, T("Check system files: Check", "Systemdateien prüfen: Prüfen")); Is(Stands(f, T("This will be run", "Das wird ausgeführt")) && Stands(f, "dism.exe") && CheckBox(f, PointCheck).IsChecked == true, "confirmation tool"); Capture(f, System.IO.Path.Combine(folder, "flow-tool.png")); Click(f, T("Cancel", "Abbrechen"));
            bool ran = false; var a1 = f.Run(new List<QueueItem> { new QueueItem { K = "x:3", Name = () => "Probe", Kind = () => "Probe", Action = z => { ran = true; } } }, true); Pump(250);
            Is(CheckBox(f, PointCheck) != null && !ran, "confirmation before the change"); Capture(f, System.IO.Path.Combine(folder, "flow-confirm.png")); Click(f, T("Cancel", "Abbrechen")); Pump(300); Is(!ran, "Cancel changes nothing");
            var a2 = f.Run(new List<QueueItem> { new QueueItem { K = "x:3", Name = () => "Probe", Kind = () => "Probe", Action = z => { ran = true; } } }, true); Pump(250); Click(f, PointCheck); Click(f, T("Apply now", "Jetzt anwenden")); Pump(600); Is(ran, "it runs without a point"); Click(f, T("Close", "Schließen"));
            // The point is only simulated here: once it fails, once it works.
            ran = false; string point = null; Func<System.Threading.Tasks.Task> sample = () => f.Run(new List<QueueItem> { new QueueItem { K = "x:3", Name = () => "Probe", Kind = () => "Probe", Action = z => { ran = true; } } }, true);
            f.createPoint = n => { throw new InvalidOperationException("Probe 42."); };
            var a3 = sample(); Pump(250); Click(f, T("Apply now", "Jetzt anwenden")); Pump(400); Is(Stands(f, "Probe 42.") && !ran, "nothing is changed without a point"); Capture(f, System.IO.Path.Combine(folder, "flow-no-point.png")); Click(f, T("Cancel", "Abbrechen")); Pump(300); Is(!ran && a3.IsCompleted, "Cancel after a failed point changes nothing");
            var a4 = sample(); Pump(250); Click(f, T("Apply now", "Jetzt anwenden")); for (var w = 0; w < 100 && !Present(f, T("Continue anyway", "Trotzdem fortfahren")); w++) Pump(100); Is(!ran, "without a point it waits for consent"); Click(f, T("Continue anyway", "Trotzdem fortfahren")); for (var w = 0; w < 100 && !ran; w++) Pump(100); Pump(500); Is(ran, "it only continues without a point with consent"); Click(f, T("Close", "Schließen"));
            ran = false; f.createPoint = n => { if (!ran) point = n; }; var a5 = sample(); Pump(250); Click(f, T("Apply now", "Jetzt anwenden")); for (var w = 0; w < 100 && !ran; w++) Pump(100); Pump(500); Is(ran && point == T("Win Utility Tools: before Probe", "Win Utility Tools: vor Probe"), "point comes before the change"); Click(f, T("Close", "Schließen"));
            Click(f, All<System.Windows.Controls.Primitives.ToggleButton>(f).Select(x => System.Windows.Automation.AutomationProperties.GetName(x)).First(x => x.EndsWith(T(" queued", " vorgemerkt")))); Click(f, T("Discard all", "Alle verwerfen")); Is(!Present(f, T("Apply", "Anwenden")), "profile discarded");
            var end = DateTime.Now.AddSeconds(60); do Pump(300); while (!f.Ready && DateTime.Now < end);
            f.points = new List<RestorePoint> { new RestorePoint { Number = 2, Name = "Win Utility Tools: vor 3 Änderungen", CreatedAt = new DateTime(2026, 12, 25, 1, 2, 3) }, new RestorePoint { Number = 3, Name = "Windows Utility Tools: vor Probe", CreatedAt = new DateTime(2026, 12, 24, 20, 0, 0) }, new RestorePoint { Number = 1, Name = "Eigener Punkt", CreatedAt = new DateTime(2026, 12, 24, 18, 0, 0) } }; f.WithoutLoadError();
            f.newVersion = new GitHub.Release { tag_name = "v9.0.0" }; f.fetchVersion = v => Rel(v);
            f.Open("Wiederherstellung"); Pump(200); Is(Present(f, T("Restore Windows Utility Tools: vor Probe from 24-12-2026 20:00:00", "Windows Utility Tools: vor Probe vom 24-12-2026 20:00:00 laden")) && Present(f, T("Restore Win Utility Tools: vor 3 Änderungen from 25-12-2026 01:02:03", "Win Utility Tools: vor 3 Änderungen vom 25-12-2026 01:02:03 laden")), "points under the old and the new name"); Capture(f, System.IO.Path.Combine(folder, "flow-points.png"));
            Click(f, T("Restore Eigener Punkt from 24-12-2026 18:00:00", "Eigener Punkt vom 24-12-2026 18:00:00 laden")); Is(Stands(f, T("will restart for this", "startet dafür neu")), "warning before loading"); Capture(f, System.IO.Path.Combine(folder, "flow-load.png")); Click(f, T("Cancel", "Abbrechen"));
            Click(f, T("Delete Eigener Punkt from 24-12-2026 18:00:00", "Eigener Punkt vom 24-12-2026 18:00:00 löschen")); Is(Stands(f, T("can't be undone", "nicht rückgängig")), "warning before deleting"); Click(f, T("Cancel", "Abbrechen"));
            f.Open("Übersicht"); Pump(200); Click(f, T("Update now", "Jetzt aktualisieren")); Pump(400); Is(Stands(f, T("Update to version 9.0.0?", "Auf Version 9.0.0 aktualisieren?")), "update confirmation"); Capture(f, System.IO.Path.Combine(folder, "flow-update.png")); Click(f, T("Cancel", "Abbrechen"));
            UpdateButton(f, folder);
            Limit(f, folder);
        }
        // The round button next to the version and the popup after the search. GitHub is the local substitute, installing is only pretended.
        static void UpdateButton(MainWindow f, string folder)
        {
            var name = T("Check for updates", "Nach Updates suchen"); var present = T("Version 0.12.0 is available", "Version 0.12.0 ist verfügbar"); var now = T("Install now", "Jetzt installieren"); var later = T("Later", "Später"); var free = T("Update available", "Update verfügbar");
            Action<Func<bool>, string> until = (w, what) => { var end = DateTime.Now.AddSeconds(30); while (!w() && DateTime.Now < end) Pump(50); Is(w(), "update button: " + what); };
            var fetch = f.fetchVersion; var install = f.install; var current = f.current; int loaded = 0, latestList = 0; until(() => f.Ready, "everything loaded");
            f.current = new Version(0, 11, 0); f.newVersion = null; f.verified = false; f.fetchVersion = t => { latestList++; return Rel(t); }; f.install = (r, z) => { loaded++; throw new InvalidOperationException("Sample: not installed."); }; f.Open("Übersicht"); Pump(100);
            var tor = new System.Threading.ManualResetEvent(false); var next = new System.Threading.ManualResetEvent(false); FakeWeb.Asked.Clear();
            try
            {
                // Double click during the search: one request, no menu, one popup.
                FakeWeb.Reply = p => { tor.WaitOne(20000); return FakeWeb.Json(200, Answer("v0.12.0")); }; MainWindow.Motion = () => true;
                ClickRound(f); ClickRound(f); Pump(200); var b = SearchButton(f); var glyph = (UIElement)b.Content; var rotation = glyph.RenderTransform as RotateTransform;
                Is(!b.IsEnabled && Stands(f, T("Checking …", "Wird gesucht …")) && !Present(f, T("Older version …", "Ältere Version …")) && !Present(f, now), "search is running: button disabled, no menu"); Is(rotation != null && rotation.HasAnimatedProperties, "arrow is turning"); Capture(f, System.IO.Path.Combine(folder, "update-searching.png"));
                ClickRound(f); tor.Set(); until(() => Present(f, now), "popup after the search"); MainWindow.Motion = () => false; Pump(300);
                Is(FakeWeb.Asked.Count == 1, "double click asks only once: " + FakeWeb.Asked.Count); Is(Stands(f, present) && Stands(f, T("You are using version 0.11.0.", "Du benutzt Version 0.11.0.")) && Stands(f, "Beispieltext") && Present(f, later), "popup states both versions"); Is(glyph.RenderTransform as RotateTransform == null, "arrow stands still again"); Is(Focus(f) == now, "focus in the popup: " + Focus(f)); Capture(f, System.IO.Path.Combine(folder, "update-popup.png"));
                Click(f, later); Pump(100); Is(!Stands(f, present) && Stands(f, free) && f.newVersion != null && loaded + latestList == 0, "Later changes nothing"); Is(Focus(f) == "rund:" + name, "focus back on the button: " + Focus(f)); Is(SearchButton(f).IsEnabled, "button enabled again");

                // Menu item and settings take the same path. Every search asks afresh although the result is remembered.
                Click(f, T("WUT 0.11.0, Update available, open menu", "WUT 0.11.0, Update verfügbar, Menü öffnen")); Click(f, name); until(() => Present(f, now) && Stands(f, present), "popup from the menu"); f.OnKey(System.Windows.Input.Key.Escape, false); Pump(100); Is(!Stands(f, present) && Stands(f, free), "Esc is Later");
                f.newVersion = null; f.Open("Einstellungen"); Pump(100); Click(f, name); until(() => Present(f, now) && Stands(f, present), "popup from the settings"); Click(f, later); Is(FakeWeb.Asked.Count == 3, "every click asks afresh: " + FakeWeb.Asked.Count); f.Open("Übersicht"); Pump(100);

                // Install now: ask afresh, download, no second question.
                // Installing stands still until the test has checked everything and releases it with "next". So nothing depends on the speed of the PC.
                f.install = (r, z) => { Is(r.tag_name == "v0.12.0" && r.assets.Length == 2, "the freshly fetched version is installed"); loaded++; if (!next.WaitOne(120000)) throw new InvalidOperationException("Sample: never released."); throw new InvalidOperationException("Sample: not installed."); };
                ClickRound(f); until(() => Present(f, now), "popup before installing"); Click(f, now); until(() => loaded == 1, "installing starts"); Is(latestList == 1 && !Present(f, T("Update", "Aktualisieren")) && !SearchButton(f).IsEnabled, "fetched afresh, no second question, button disabled"); Is(Stands(f, T("Downloading version 0.12.0 …", "Version 0.12.0 wird geladen …")) && !Stands(f, "Probe: "), "still installing"); next.Set(); until(() => Stands(f, "Sample: not installed."), "error while installing"); Click(f, T("Close", "Schließen")); Pump(100); Is(Stands(f, free) && loaded == 1, "the update stays offered after the error");
                // If it works, the window closes. Here that is only counted.
                var closed = 0; System.ComponentModel.CancelEventHandler halted = (o, e) => { closed++; e.Cancel = true; }; f.Closing += halted; f.install = (r, z) => loaded++; ClickRound(f); until(() => Present(f, now), "popup for the second time"); Click(f, now); until(() => closed == 1, "window closes after installing"); f.Closing -= halted; Is(loaded == 2 && latestList == 2, "installed exactly once");

                // If a dialog is open by now, no second popup appears, not after closing either.
                tor.Reset(); ClickRound(f); Click(f, T("Update now", "Jetzt aktualisieren")); until(() => Stands(f, T("Update to version 0.12.0?", "Auf Version 0.12.0 aktualisieren?")), "dialog during the search"); tor.Set(); until(() => SearchButton(f).IsEnabled, "search done"); Is(!Present(f, now) && Stands(f, T("Update to version 0.12.0?", "Auf Version 0.12.0 aktualisieren?")), "no two popups"); Click(f, T("Cancel", "Abbrechen")); Pump(200); Is(!Present(f, now) && Stands(f, free), "no late popup afterwards");
                // If changes are being applied right now, it also stays at the state at the bottom left.
                tor.Reset(); ClickRound(f); var t = f.Run(new List<QueueItem> { new QueueItem { K = "x:7", Name = () => "Probe", Kind = () => "Probe", Action = z => { tor.Set(); System.Threading.Thread.Sleep(1200); } } }, false); until(() => Stands(f, free), "search ends while applying"); Is(!SearchButton(f).IsEnabled && !Present(f, now), "disabled and without a popup while applying"); until(() => Present(f, T("Close", "Schließen")), "applying done"); Click(f, T("Close", "Schließen")); until(() => f.Ready, "loaded again"); Is(!Present(f, now), "no popup afterwards either");

                // Nothing new and errors: only the short message.
                f.newVersion = null; FakeWeb.Reply = FakeWeb.DefaultValue; ClickRound(f); until(() => Stands(f, T("You have the latest version.", "Du hast die neueste Version.")), "nothing new reported"); Is(!Present(f, now) && !Present(f, later) && Stands(f, T("Up to date", "Aktuell")), "nothing new without a popup"); Is(Focus(f) == "rund:" + name, "focus stays on the button: " + Focus(f));
                f.newVersion = Rel("v0.12.0"); FakeWeb.Reply = p => FakeWeb.Json(500, "{}"); ClickRound(f); Pump(50); until(() => SearchButton(f).IsEnabled && Stands(f, "500"), "error reported"); Is(!Present(f, now) && Stands(f, free), "error without a popup, known update stays");

                // The search on start only shows the state. A second window with the search switched on for that.
                RegistryAccess.Write(MainWindow.Settings, "UpdateSuche", "an", RegistryValueKind.String); RegistryAccess.DeleteValue(GitHub.CacheKey, "nilszh/win-utility-tools"); FakeWeb.Reply = p => FakeWeb.Json(200, Answer("v0.12.0")); FakeWeb.Asked.Clear();
                var g = new MainWindow { saveGroups = false, Left = -6000, Top = 0, WindowStartupLocation = WindowStartupLocation.Manual, ShowInTaskbar = false, ShowActivated = false }; g.fetchStartup = f.fetchStartup; g.openPage = f.openPage; g.createPoint = f.createPoint; g.install = f.install; g.Show();
                try { until(() => Stands(g, free), "search on start"); until(() => g.Ready, "second window loaded"); Pump(300); Is(g.newVersion != null && FakeWeb.Asked.Any(p => p.Contains("win-utility-tools")) && !Present(g, now) && !Present(g, later) && !Stands(g, present), "no popup on start"); } finally { g.Close(); }
            }
            finally
            {
                tor.Set(); next.Set(); MainWindow.Motion = () => false; RegistryAccess.Write(MainWindow.Settings, "UpdateSuche", "aus", RegistryValueKind.String); FakeWeb.Reply = FakeWeb.DefaultValue; f.fetchVersion = fetch; f.install = install; f.current = current; f.newVersion = null; f.DrawBottom();
            }
        }
        // The messages about the request limit in all places that ask GitHub. The answers come from the local substitute.
        static void Limit(MainWindow f, string folder)
        {
            var button = T("Check for updates", "Nach Updates suchen"); Action<Func<bool>> wait = w => { var end = DateTime.Now.AddSeconds(90); do Pump(200); while (!w() && DateTime.Now < end); }; Pump(200); wait(() => f.Ready);
            // First everything works. Every click asks anew although the result is remembered.
            f.newVersion = null; f.fetchVersion = SelfUpdate.Fetch; f.fetchReleases = SelfUpdate.All; f.current = SelfUpdate.CurrentVersion; FakeWeb.Reply = p => FakeWeb.Json(200, Answer("v0.0.0")); FakeWeb.Asked.Clear();
            f.Open("Einstellungen"); Pump(100); for (int i = 1; i < 3; i++) { Click(f, button); var n = i; wait(() => FakeWeb.Asked.Count == n && Present(f, button)); Is(FakeWeb.Asked.Count == n && f.verified && Stands(f, T("You have the latest version.", "Du hast die neueste Version.")), "click really asks again: " + FakeWeb.Asked.Count); }

            var reset = GitHub.Now + 1800; FakeWeb.Reply = p => FakeWeb.Json(403, "{}", "X-RateLimit-Remaining: 0", "X-RateLimit-Reset: " + reset); FakeWeb.Asked.Clear();
            Click(f, button); wait(() => Stands(f, T("Too many requests", "zu viele Abfragen")) && Present(f, button)); var text = All<System.Windows.Controls.TextBlock>(f).Where(x => x.IsVisible).Select(x => x.Text).FirstOrDefault(x => x.Contains(T("Too many requests", "zu viele Abfragen"))) ?? "";
            Is(Regex.IsMatch(text, @"\d\d-\d\d-\d{4} \d\d:\d\d:\d\d") && !text.Contains("403") && !text.Contains(T("can't be reached", "nicht erreichbar")), "limit with time: " + text); Is(Stands(f, T("Not checked", "Nicht geprüft")), "state at the limit");
            Capture(f, System.IO.Path.Combine(folder, "limit-settings.png")); var b = f.Width; var h = f.Height; f.Width = f.MinWidth; f.Height = f.MinHeight; f.Open("Übersicht"); Pump(200); Click(f, All<System.Windows.Controls.Button>(f).Select(x => System.Windows.Automation.AutomationProperties.GetName(x)).First(x => x.StartsWith("WUT "))); Click(f, button); Pump(400); Is(Stands(f, text), "message at the bottom in the smallest window"); Capture(f, System.IO.Path.Combine(folder, "limit-small.png"));
            Action closed = () => { wait(() => Stands(f, T("That didn't work", "Das hat nicht geklappt"))); Is(Stands(f, text), "limit in the dialog"); };
            Click(f, All<System.Windows.Controls.Button>(f).Select(x => System.Windows.Automation.AutomationProperties.GetName(x)).First(x => x.StartsWith("WUT "))); Click(f, T("Older version …", "Ältere Version …")); closed(); Capture(f, System.IO.Path.Combine(folder, "limit-older.png")); Click(f, T("Close", "Schließen"));
            f.newVersion = new GitHub.Release { tag_name = "v9.0.0" }; f.Open("Übersicht"); Pump(100); Click(f, T("Update now", "Jetzt aktualisieren")); closed(); Click(f, T("Close", "Schließen")); f.newVersion = null;
            Is(FakeWeb.Asked.Count == 1, "not asked any further after the limit: " + FakeWeb.Asked.Count);
            var id = Json.Load<Dictionary<string, string[][]>>("programs.json").Values.SelectMany(x => x).First(p => p[1] == "BatteryHub")[0]; Exception reason = null; try { GitHub.Latest(id); } catch (UserError x) { reason = x; }
            var real = f.updates; var isOpen = f.updatesPending; f.updates = new List<AppUpdate>(); f.updatesPending = new[] { "BatteryHub", "Sidekick Monitor", "TailRemote" }.Select(x => new UnverifiedException { Name = x, Reason = reason }).ToList();
            f.Open("Programm-Updates"); Pump(200); Is(Stands(f, "BatteryHub, Sidekick Monitor, TailRemote.\n" + text) && Present(f, T("Check again", "Neu suchen")), "limit for the program updates, search again even without a find"); Capture(f, System.IO.Path.Combine(folder, "limit-programs.png"));
            f.Width = b; f.Height = h; Pump(200); Capture(f, System.IO.Path.Combine(folder, "limit-programs-wide.png")); f.updates = real; f.updatesPending = isOpen;
            // Installing a GitHub program: the request fails before anything is downloaded.
            var t = f.Run(new List<QueueItem> { new QueueItem { K = "x:9", Name = () => "BatteryHub", Kind = () => "Probe", Action = z => GitHub.Install(id, z) } }, false); wait(() => Stands(f, T("Not everything worked", "Nicht alles hat geklappt"))); Is(Stands(f, "BatteryHub\n" + text), "limit while installing"); Capture(f, System.IO.Path.Combine(folder, "limit-install.png")); Click(f, T("Close", "Schließen"));
            FakeWeb.Reply = FakeWeb.DefaultValue;
        }
        // Programs straight from the vendor: old export, preview, error with the way to the website, history. Nothing is started.
        static void FromVendor(MainWindow f, string folder)
        {
            var inst = f.installed; var packages = f.presentApps; var around = DirectDownload.Redirect; var open = f.openPage; var targets = new List<string>(); var api = GitHub.Api; var execute = GitHub.Run; var amd = Detection.Rules["direkt:amd-software"];
            Func<string, bool> wait = s => { var end = DateTime.Now.AddSeconds(20); while (!Stands(f, s) && DateTime.Now < end) Pump(100); return Stands(f, s); };
            try
            {
                DirectDownload.Redirect = u => new Uri(api + u.Host + u.PathAndQuery); GitHub.Run = d => { Is(false, "installer started"); return 0; }; f.openPage = targets.Add; // The test must not depend on whether AMD Software is installed on this PC: then the queued item would drop out on reading.
                Detection.Rules["direkt:amd-software"] = e => false;
                f.installed = new HashSet<string>(StringComparer.OrdinalIgnoreCase); f.presentApps = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                f.Open("Programme"); Pump(200); Is(Stands(f, "Version 11.0.9.603") && Stands(f, "Version 26.12.1") && Stands(f, T("Always the latest version", "Immer die neueste Version")), "versions in the list");
                var scroller = All<System.Windows.Controls.ScrollViewer>(f).Where(x => x.IsVisible).OrderByDescending(x => x.ActualWidth * x.ActualHeight).First(); scroller.ScrollToEnd(); Pump(200); Capture(f, System.IO.Path.Combine(folder, "direct-list.png")); scroller.ScrollToTop();
                f.QueueUp(new[] { "p:https://www.nvidia.com/«en-us|de-de»/software/nvidia-app/", "p:direkt:nvidia-app", "p:https://www.roblox.com/download", "p:https://teamspeak.com/«en|de»/downloads/", "p:https://mpv.io/installation/", "p:https://example.com/", "p:9NF8H0H7WMLT" }, "Import"); Pump(150);
                Is(string.Join("|", f.Export()) == "p:direkt:nvidia-app|p:direkt:roblox|p:XPDCJ80KGNRVSS|p:shinchiro.mpv|p:9NF8H0H7WMLT", "old export with web addresses: " + string.Join("|", f.Export())); Is(Stands(f, T("1 unknown entry skipped", "1 unbekannter Eintrag übergangen")), "unknown ones skipped");
                Is(MainWindow.ReadSelection(Json.Write(new Selection { programm = Project.Name, version = 1, auswahl = f.Export() })).SequenceEqual(f.Export()), "new identifiers survive the file");
                Click(f, T("Apply", "Anwenden")); Pump(200); Is(Stands(f, T("Version 11.0.9.603, updates itself afterwards", "Version 11.0.9.603, aktualisiert sich danach selbst")), "version in the details"); Capture(f, System.IO.Path.Combine(folder, "direct-preview.png"));
                Click(f, T("NVIDIA App: open website", "NVIDIA App: Webseite öffnen")); Is(string.Join("|", targets) == T("https://www.nvidia.com/en-us/software/nvidia-app/", "https://www.nvidia.com/de-de/software/nvidia-app/"), "website from the details: " + string.Join("|", targets)); targets.Clear(); Click(f, T("Cancel", "Abbrechen")); Pump(200);
                Click(f, T("5 changes queued", "5 Änderungen vorgemerkt")); Click(f, T("Discard all", "Alle verwerfen")); Pump(100);

                // The real way through check mark and apply, only the vendor answers with 404.
                FakeWeb.Reply = p => FakeWeb.Json(404, "weg"); Click(f, "AMD Software (Adrenalin)"); Click(f, T("Apply", "Anwenden")); Pump(200); Click(f, PointCheck); Click(f, T("Apply now", "Jetzt anwenden"));
                Is(wait(T("Not everything worked", "Nicht alles hat geklappt")) && Stands(f, "HTTP 404") && Stands(f, T("AMD no longer offers this file", "AMD bietet diese Datei nicht mehr an")), "404 reported clearly"); Capture(f, System.IO.Path.Combine(folder, "direct-error.png"));
                Click(f, T("AMD Software (Adrenalin): open website", "AMD Software (Adrenalin): Webseite öffnen")); Is(string.Join("|", targets) == T("https://www.amd.com/en/products/software/adrenalin.html", "https://www.amd.com/de/products/software/adrenalin.html"), "website after the error: " + string.Join("|", targets)); Click(f, T("Close", "Schließen"));
                Is(f.Export().SequenceEqual(new[] { "p:direkt:amd-software" }) && !BackupStore.History().Any(v => v.Name.StartsWith("AMD")), "still queued after the error, nothing in the history"); Click(f, T("1 change queued", "1 Änderung vorgemerkt")); Click(f, T("Discard all", "Alle verwerfen"));

                // Succeeded, with a sample file by Microsoft instead of the installer.
                int boots = 0; var bytes = File.ReadAllBytes(Signed); var q = DirectDownload.Sources["direkt:roblox"]; var company = q.company; q.company = "Microsoft Corporation"; Signature.Revocation = false; GitHub.Run = d => { boots++; return 0; }; FakeWeb.Raw = p => Binary(bytes);
                try
                {
                    var end = DateTime.Now.AddSeconds(90); do Pump(300); while (!f.Ready && DateTime.Now < end); f.installed = new HashSet<string>(StringComparer.OrdinalIgnoreCase); f.presentApps = new HashSet<string>(StringComparer.OrdinalIgnoreCase); f.QueueUp(new[] { "p:direkt:roblox" }, "Import");
                    Click(f, T("Apply", "Anwenden")); Pump(200); Click(f, PointCheck); Click(f, T("Apply now", "Jetzt anwenden")); Is(wait(T("Roblox: done.", "Roblox: erledigt.")) && boots == 1, "installation succeeded: " + boots); Click(f, T("Close", "Schließen"));
                    Is(f.Export().Count == 0 && BackupStore.History().Any(v => v.Name == "Roblox" && v.Art == T("Program installed", "Programm installiert")), "history after the installation");
                }
                finally { q.company = company; Signature.Revocation = true; }
            }
            finally { Detection.Rules["direkt:amd-software"] = amd; FakeWeb.Raw = null; FakeWeb.Reply = FakeWeb.DefaultValue; DirectDownload.Redirect = around; GitHub.Run = execute; f.openPage = open; }
            var until = DateTime.Now.AddSeconds(90); do Pump(300); while (!f.Ready && DateTime.Now < until); f.installed = inst; f.presentApps = packages; f.WithoutLoadError(); f.Open("Programme"); Pump(100);
        }
        // Uses invented programs. The preview is always cancelled.
        static void Remove(MainWindow f, string folder)
        {
            var pc = f.onThisPc; var inst = f.installed;
            f.onThisPc = new List<InstalledApp> { new InstalledApp { Name = "Probe Zwei", Version = "2.0", Vendor = "Probe GmbH", Arp = new[] { @"ARP\User\X64\WUT-Probe-2" } }, new InstalledApp { Name = "Probe Fest", Version = "1.0", Arp = new[] { @"ARP\User\X64\WUT-Probe-1" }, Pinned = true } };
            f.installed = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "Discord.Discord" };
            f.Open("Programme"); Pump(200); var present = CheckBox(f, T("Discord, installed", "Discord, installiert")); var free = CheckBox(f, "Signal"); Is(present != null && !present.IsEnabled && free != null && free.IsEnabled && Stands(f, T("Installed", "Installiert")), "installed ones grayed out and disabled");
            f.Open("Deinstallieren"); Pump(200); var pinned = CheckBox(f, "Probe Fest 1.0"); Is(pinned != null && !pinned.IsEnabled && Stands(f, T("Can't be removed", "Nicht entfernbar")), "non-removable ones disabled");
            Click(f, "Probe Zwei 2.0"); Is(Stands(f, T("1 change", "1 Änderung")), "removal queued"); Click(f, T("Remove 1 program", "1 Programm entfernen"));
            Is(Stands(f, T("This will be changed", "Das wird geändert")) && Stands(f, T("Uninstall program", "Programm deinstallieren")) && Stands(f, "WUT-Probe-2") && Stands(f, "Probe GmbH") && !Stands(f, T("license terms", "Lizenzbedingungen")), "preview of the removal"); Capture(f, System.IO.Path.Combine(folder, "flow-remove.png")); Click(f, T("Cancel", "Abbrechen"));
            Is(Stands(f, T("1 change", "1 Änderung")) && CheckBox(f, "Probe Zwei 2.0").IsChecked == true, "Cancel leaves it queued"); Click(f, "Probe Zwei 2.0"); Is(!Present(f, T("Apply", "Anwenden")) && !Present(f, T("Remove 1 program", "1 Programm entfernen")), "deselected again");
            f.onThisPc = pc; f.installed = inst;
        }
        // What is on the Programs page, per category from top to bottom. Installed ones carry a *.
        static Dictionary<string, List<string>> ShownText(MainWindow f)
        {
            var d = new Dictionary<string, List<string>>(); List<string> l = null; var categories = Json.Load<Dictionary<string, string[][]>>("programs.json").Keys;
            foreach (var b in All<System.Windows.Controls.Primitives.ButtonBase>(f).Where(x => x.IsVisible))
            {
                var n = System.Windows.Automation.AutomationProperties.GetName(b);
                if (b is System.Windows.Controls.CheckBox) { if (l != null) l.Add(n.Replace(T(", installed", ", installiert"), "*")); }
                else if (b is System.Windows.Controls.Primitives.ToggleButton) { l = null; var category = categories.FirstOrDefault(k => Localization.Name(k) == n); if (category != null) d[category] = l = new List<string>(); }
            }
            return d;
        }
        // Installed ones come last in each section. The installation state is invented.
        static void Order(MainWindow f, string image)
        {
            var end = DateTime.Now.AddSeconds(90); do Pump(300); while (!f.Ready && DateTime.Now < end);
            var inst = f.installed; var apps = f.presentApps; f.WithoutLoadError();
            var present = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "Brave.Brave", "Mozilla.Firefox", "Discord.Discord", "Valve.Steam", "ElectronicArts.EADesktop", "RiotGames.LeagueOfLegends.EUW" };
            var xbox = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "Microsoft.GamingApp" }; var pr = LetterGroups.Programs(Json.Load<Dictionary<string, string[][]>>("programs.json"));
            const string games = "Launcher & Spiele", launcher = "Battle.net|Blitz|CurseForge|Epic Games Launcher|GeForce NOW|GOG Galaxy|Heroic Games Launcher|itch.io|Modrinth|Moonlight|OP.GG|Overwolf|Playnite|Prism Launcher|Rockstar Games Launcher|Sunshine|Ubisoft Connect";
            Func<string, string> show = k => { List<string> l; return ShownText(f).TryGetValue(k, out l) ? string.Join("|", l) : ""; }; Action<string, string, string> same = (k, expected, what) => { var s = show(k); Is(s == expected, what + ": " + s); };
            Func<bool> onlyLetters = () => { var a = ShownText(f); return a.Count == pr.Count && a.All(g => g.Value.Select(x => x.TrimEnd('*')).SequenceEqual(pr[g.Key].Select(p => p[1]))); };
            var scroller = All<System.Windows.Controls.ScrollViewer>(f).Where(x => x.IsVisible).OrderByDescending(x => x.ActualWidth * x.ActualHeight).First();
            Func<System.Windows.Controls.TextBox> field = () => All<System.Windows.Controls.TextBox>(f).First(x => System.Windows.Automation.AutomationProperties.GetName(x) == T("Search", "Suchen"));

            f.installed = null; f.presentApps = null; f.Open("Programme"); f.ExpandAll(); Pump(200); Is(onlyLetters(), "A to Z before loading");
            Click(f, Localization.Name("Medien")); var button = All<System.Windows.Controls.Button>(f).First(x => x.Content as string == T("Export", "Exportieren")); button.Focus(); Pump(100); scroller.ScrollToVerticalOffset(300); Pump(100); var state = scroller.VerticalOffset; Is(state == 300, "scroll position set: " + state);
            f.installed = present; f.Refresh(); Pump(200); same("Browser", "Brave*|Firefox*|Floorp|Google Chrome|LibreWolf|Opera|Opera GX|Tor Browser|Ungoogled Chromium|Vivaldi|Waterfox|Zen Browser", "no reordering while the apps are missing");
            f.presentApps = xbox; f.Refresh(); Pump(200);
            same("Browser", "Floorp|Google Chrome|LibreWolf|Opera|Opera GX|Tor Browser|Ungoogled Chromium|Vivaldi|Waterfox|Zen Browser|Brave*|Firefox*", "installed ones at the end");
            same("Kommunikation", "Element|Microsoft Teams|Proton Mail|Signal|Slack|TeamSpeak 3|TeamSpeak 6|Telegram|Thunderbird|WhatsApp|Zoom|Discord*", "TeamSpeak 3 and 6 separate");
            same(games, launcher + "|EA app*|Steam*|Xbox*|Roblox|Valorant|League of Legends*", "launchers and games separate");
            Is(ShownText(f).Keys.SequenceEqual(pr.Keys), "categories in the same order"); same("Medien", "", "Media stays collapsed");
            Is(scroller.VerticalOffset == state, "scroll position stays: " + scroller.VerticalOffset); Is(button.IsKeyboardFocused || Focus(f) == T("Export", "Exportieren"), "focus stays: " + Focus(f));
            scroller.ScrollToTop(); Pump(100); Capture(f, image + ".png"); Click(f, Localization.Name("Medien"));

            // All launchers installed: the games still stay below them.
            f.installed = new HashSet<string>(pr[games].Where(p => AppEntry.Section(p) == null).Select(p => p[0])); f.Refresh(); Pump(100); Is(show(games).EndsWith("|Xbox*|League of Legends|Roblox|Valorant"), "games stay at the bottom: " + show(games)); f.installed = present; f.Refresh(); Pump(100);

            // Search: before and after loading, with a selection and the focus in the search box.
            Click(f, "Google Chrome"); f.installed = null; f.presentApps = null; field().Text = "browser"; field().Focus(); Pump(200); same("Browser", "Brave|Firefox|Google Chrome|Opera|Opera GX|Tor Browser|Vivaldi|Zen Browser", "search before loading");
            f.installed = present; f.presentApps = xbox; f.Refresh(); Pump(200); same("Browser", "Google Chrome|Opera|Opera GX|Tor Browser|Vivaldi|Zen Browser|Brave*|Firefox*", "search after loading");
            Is(field().Text == "browser" && Focus(f) == T("Search", "Suchen"), "search text and focus stay: " + Focus(f)); Is(CheckBox(f, "Google Chrome").IsChecked == true && Stands(f, T("1 change", "1 Änderung")), "selection stays");
            Click(f, "Tor Browser"); f.Refresh(); Pump(100); Is(Focus(f) == "Tor Browser" && CheckBox(f, "Tor Browser").IsChecked == true, "focus on the row stays: " + Focus(f)); Click(f, "Tor Browser"); Click(f, "Google Chrome"); Is(!Present(f, T("Apply", "Anwenden")), "selection empty again");
            f.installed = inst; f.presentApps = apps; f.Open("Übersicht"); Pump(100);
        }
        // Real rows of this PC must never offer BatteryHub through WinGet. After that an invented GitHub update up to the preview, then cancel.
        static void Update(MainWindow f, string folder)
        {
            var real = f.updates; var isOpen = f.updatesPending; Is(real != null, "updates loaded"); if (real == null) return;
            if (InstalledApps.All().Any(e => e.Vendor == "BatteryHub contributors")) Is(!real.Any(u => u.Id == "DORON177.BatteryHub" && u.Name == "BatteryHub"), "BatteryHub not offered through WinGet");
            Console.WriteLine("BatteryHub in the real list: " + real.Count(u => u.Name.StartsWith("BatteryHub")) + ", not checked on GitHub: " + isOpen.Count);
            f.updates = new List<AppUpdate> { new AppUpdate { Id = Json.Load<Dictionary<string, string[][]>>("programs.json").Values.SelectMany(x => x).First(p => p[1] == "BatteryHub")[0], Name = "BatteryHub", Old = "1.1.5", New = "9.0" } }; f.updatesPending = new List<UnverifiedException> { new UnverifiedException { Name = "TailRemote", Reason = new UserError("Probe one.", "Probe eins.") } };
            f.Open("Programm-Updates"); Pump(200); Is(Stands(f, T("Not checked on GitHub: TailRemote", "Auf GitHub nicht geprüft: TailRemote")), "hint on a GitHub error"); Click(f, "BatteryHub"); Capture(f, System.IO.Path.Combine(folder, "flow-program-update.png")); Click(f, T("Apply", "Anwenden"));
            Is(Stands(f, T("This will be changed", "Das wird geändert")) && Stands(f, T("Update from 1.1.5 to 9.0", "Von 1.1.5 auf 9.0 aktualisieren")) && Stands(f, "github.com/krisgfx9/") && Stands(f, T("license terms", "Lizenzbedingungen")), "preview of the GitHub update"); Capture(f, System.IO.Path.Combine(folder, "flow-program-update-preview.png")); Click(f, T("Cancel", "Abbrechen"));
            Click(f, "BatteryHub"); Is(!Present(f, T("Apply", "Anwenden")), "update deselected again"); f.updates = real; f.updatesPending = isOpen;
        }
        // Switches in the running window: page, selection and job stay, a selection file is valid in both languages.
        static void ToggleSwitch(MainWindow f, bool de)
        {
            Func<string> saved = () => RegistryAccess.Read(MainWindow.Settings, "Sprache") as string; Action<bool, string> page = (w, what) => Is(Localization.German == w && Stands(f, T("What you switch is queued first", "Was du umlegst, wird erst vorgemerkt")) && Stands(f, T("Your PC", "Dein PC")), what);
            var input = "t:aktivitaet|t:standort"; f.Open("Tweaks"); f.ExpandAll(); Pump(200); Click(f, T("Turn off activity history", "Aktivitätsverlauf ausschalten")); Click(f, T("Block location", "Standort sperren")); Click(f, T("2 changes queued", "2 Änderungen vorgemerkt"));
            var l = f.Export(); Is(string.Join("|", l) == input, "selection before switching: " + string.Join("|", l)); var file = Json.Write(new Selection { programm = Project.Name, version = 1, auswahl = l });
            foreach (var w in new[] { !de, de })
            {
                f.Speak(w, false); Pump(200); page(w, "page stays on switching"); Is(string.Join("|", f.Export()) == input, "job stays");
                Is(Present(f, T("Discard: Block location", "Standort sperren verwerfen")) && Present(f, T("Discard all", "Alle verwerfen")) && Present(f, T("Apply", "Anwenden")) && Present(f, T("Open website", "Webseite öffnen")), "popup and links follow the language"); Is(CheckBox(f, T("Block location", "Standort sperren")).IsChecked == true, "switch stays flipped"); Readable(f, "switched");
            }
            Is(saved() == (de ? "de" : null), "switching without remembering stores nothing"); Click(f, T("Discard all", "Alle verwerfen")); Is(f.Export().Count == 0, "job empty");
            // Exported in one language, imported in the other.
            // With a fixed program list: under load WinGet sometimes delivers none, and without it WUT refuses the import.
            f.Speak(!de, false); var inst = f.installed; var packages = f.presentApps; f.installed = null; f.QueueUp(MainWindow.ReadSelection(file), "Import"); Pump(100); Is(f.Export().Count == 0 && Stands(f, T("the program list is still loading", "die Programmliste wird noch geladen")), "no import without a program list");
            f.installed = new HashSet<string>(StringComparer.OrdinalIgnoreCase); f.presentApps = new HashSet<string>(StringComparer.OrdinalIgnoreCase); f.QueueUp(MainWindow.ReadSelection(file), "Import"); f.installed = inst; f.presentApps = packages; Pump(100); Is(string.Join("|", f.Export()) == input && Present(f, T("2 changes queued", "2 Änderungen vorgemerkt")), "import from the other language"); Click(f, T("2 changes queued", "2 Änderungen vorgemerkt")); Click(f, T("Discard all", "Alle verwerfen"));
            // By hand in the settings, both names are always written in their own language.
            f.Open("Einstellungen"); Pump(100); foreach (var w in new[] { true, false, de }) { Is(Present(f, "English") && Present(f, "Deutsch"), "both languages can be chosen"); Click(f, w ? "Deutsch" : "English"); Is(Localization.German == w && saved() == (w ? "de" : "en") && Stands(f, w ? "Akzentfarbe" : "Accent color"), "choice takes effect at once and is stored"); }
            Localization.German = !de; Localization.Read(); Is(Localization.German == de, "stored choice applies at the next start");
        }

        static readonly HashSet<string> reported = new HashSet<string>();
        // Everything visible in the right language and nothing cut off. What comes from this PC does not count.
        static void Readable(MainWindow f, string image)
        {
            f.UpdateLayout(); var fromPc = new List<string>(); if (f.onThisPc != null) fromPc.AddRange(f.onThisPc.SelectMany(p => new[] { p.Name, p.Version })); if (f.updates != null) fromPc.AddRange(f.updates.Select(u => u.Name)); if (f.points != null) fromPc.AddRange(f.points.Select(p => p.Name)); if (f.iso != null) fromPc.Add(MainWindow.IsoEditions(f.iso));
            if (f.devices != null) fromPc.AddRange(f.devices.Select(g => g.Model)); fromPc.AddRange(f.startup.SelectMany(a => new[] { a.Command, a.Name })); fromPc = fromPc.Where(x => !string.IsNullOrEmpty(x)).Distinct().OrderByDescending(x => x.Length).ToList();
            Action<string, string> check = (s, wo) => { if (string.IsNullOrEmpty(s)) return; foreach (var x in fromPc) if (s.Contains(x)) s = s.Replace(x, " "); if (Wrong(s, Localization.German) && reported.Add(Localization.German + s)) Is(false, "wrong language (" + (Localization.German ? "de" : "en") + "), " + image + ", " + wo + ": " + s); };
            foreach (var e in All<FrameworkElement>(f).Where(x => x.IsVisible))
            {
                check(System.Windows.Automation.AutomationProperties.GetName(e), "Name"); check(e.ToolTip as string, "hint");
                var t = e as System.Windows.Controls.TextBlock; if (t == null || t.Text.Trim() == "") continue; check(t.Text, "Text"); if (t.TextTrimming != TextTrimming.None) continue;
                var gone = false;
                for (DependencyObject o = t; o != null && !gone && !(o is System.Windows.Controls.ScrollContentPresenter); o = VisualTreeHelper.GetParent(o))
                {
                    var u = o as FrameworkElement; var clip = u == null ? null : System.Windows.Controls.Primitives.LayoutInformation.GetLayoutClip(u); if (clip == null) continue;
                    var r = new Rect(0, 0, t.ActualWidth, t.ActualHeight); if (u != t) r = t.TransformToAncestor(u).TransformBounds(r); var c = clip.Bounds;
                    gone = r.Left < c.Left - 1 || r.Top < c.Top - 1 || r.Right > c.Right + 1 || r.Bottom > c.Bottom + 1;
                }
                // A break in the middle of a word counts too. Paths and identifiers may break.
                var words = string.Join(" ", t.Text.Split(' ', '\n').Where(x => x.Length < 32 && x.IndexOfAny(new[] { '\\', '/', '|', '{', '_' }) < 0)); var m = new FormattedText(words, Localization.Culture, FlowDirection.LeftToRight, new Typeface(t.FontFamily, t.FontStyle, t.FontWeight, t.FontStretch), t.FontSize, Brushes.Black, null, TextOptions.GetTextFormattingMode(t), 1);
                if ((gone || m.MinWidth > t.ActualWidth + 1.5 || Location(f, t).Right > ((FrameworkElement)f.Content).ActualWidth) && reported.Add(image + t.Text)) Is(false, "cut off, " + image + ": " + t.Text + " (" + t.ActualWidth.ToString("0") + " of " + m.MinWidth.ToString("0") + ")");
            }
        }

        static void Pump(int ms) { var r = new DispatcherFrame(); var u = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(ms) }; u.Tick += (o, e) => { u.Stop(); r.Continue = false; }; u.Start(); Dispatcher.PushFrame(r); }
        static void Capture(MainWindow f, string file)
        {
            Readable(f, System.IO.Path.GetFileNameWithoutExtension(file));
            var c = (FrameworkElement)f.Content; var b = new RenderTargetBitmap((int)c.ActualWidth, (int)c.ActualHeight, 96, 96, PixelFormats.Pbgra32); var d = new DrawingVisual();
            using (var z = d.RenderOpen()) { var r = new Rect(0, 0, c.ActualWidth, c.ActualHeight); z.DrawRectangle(f.Background, null, r); z.DrawRectangle(new VisualBrush(c) { ViewboxUnits = BrushMappingMode.Absolute, Viewbox = r }, null, r); }
            b.Render(d); var p = new PngBitmapEncoder(); p.Frames.Add(BitmapFrame.Create(b)); using (var s = File.Create(file)) p.Save(s);
        }
    }
}
