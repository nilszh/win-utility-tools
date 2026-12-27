// Turns a selection into an install package: a single .bat that runs on another PC without WUT.
// The same script also goes into the Windows ISO. The flow is in Package.ps1, only the data for it is made here.
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;

namespace WinUtilityTools
{
    public static class Package
    {
        internal const string Folder = @"%ProgramFiles%\WUT Package", FilePath = "WUT-Package.bat"; // are also in Package.ps1
        // Only tests put something in here. In the script it comes after the functions and can replace them.
        internal static string Preamble = "";

        // ---------- Selection ----------
        // Why an entry does not go into the package. null = it goes in.
        public static string Reason(QueueItem p)
        {
            var kind = p.K.Substring(0, 2); var id = p.K.Substring(2);
            if (kind == "p:") return GitHub.Is(id) || DirectDownload.Is(id) ? Localization.T("Comes straight from the developer. WUT checks the download and signature itself, a package can't do that as strictly.", "Kommt direkt vom Hersteller. Download und Signatur prüft WUT selbst, so streng kann es ein Paket nicht.") : null;
            if (kind == "a:") return null;
            if (kind == "t:") return p.Export ? null : Localization.T("Undoing a tweak needs the backup on this PC.", "Zum Rückgängigmachen braucht es die Sicherung auf diesem PC.");
            if (kind == "u:") return id != "standard" ? null : Localization.T("Switches this PC back to the default. A new PC already has it.", "Stellt diesen PC auf den Standard zurück. Ein neuer PC hat ihn schon.");
            if (kind == "s:" || kind == "r:") return Localization.T("Startup entries only exist on this PC.", "Autostart-Einträge gibt es so nur auf diesem PC.");
            if (kind == "v:") return Localization.T("Updates are for programs on this PC. The package always installs the latest version.", "Updates gelten Programmen auf diesem PC. Das Paket installiert immer die neueste Version.");
            if (kind == "d:") return Localization.T("Uninstalls a program from this PC.", "Deinstalliert ein Programm von diesem PC.");
            return Localization.T("Only makes sense on this PC.", "Ergibt nur auf diesem PC Sinn.");
        }

        // ---------- Script ----------
        // Accepts only identifiers and looks everything else up in the built-in lists. So a modified selection cannot smuggle anything in.
        public static string Script(IEnumerable<string> identifiers, Version version, bool iso)
        {
            var programs = Json.Load<Dictionary<string, string[][]>>("programs.json").Values.SelectMany(x => x).ToList(); var apps = Json.Load<string[][]>("windows-apps.json");
            var groups = Json.Load<Dictionary<string, Tweak[]>>("tweaks.json"); var modes = groups["Windows Update"]; var tweaks = groups.Where(g => g.Key != "Windows Update").SelectMany(g => g.Value).ToList();
            var repair = Json.Load<Dictionary<string, Tool[]>>("tools.json").Values.SelectMany(x => x).First(w => w.id == "winget").command;
            var lines = new List<string>(); var content = new List<string>();
            foreach (var k in identifiers)
            {
                var id = k.Length > 2 ? k.Substring(2) : ""; string name = null, row = null, kind = null;
                if (k.StartsWith("p:")) { var p = programs.FirstOrDefault(x => x[0] == id); if (p != null && !GitHub.Is(id) && !DirectDownload.Is(id)) { name = p[1]; row = Program(p); kind = Localization.T("Install", "Installieren"); } }
                else if (k.StartsWith("a:")) { var a = apps.FirstOrDefault(x => x[0] == id); if (a != null) { name = AppEntry.AppName(a); row = App(a); kind = Localization.T("Remove Windows app", "Windows-App entfernen"); } }
                else if (k.StartsWith("t:") || k.StartsWith("u:")) { var l = k[0] == 't' ? (IEnumerable<Tweak>)tweaks : modes; var t = l.FirstOrDefault(x => x.id == id); if (t != null) { name = t.Name; row = Setting(t, k[0] == 't' ? new Tweak[0] : modes.Where(x => x != t).ToArray()); kind = k[0] == 't' ? "Tweak" : "Windows Update"; } }
                if (row == null) throw new ArgumentException(Localization.T("Invalid ID: ", "Ungültige Kennung: ") + k);
                lines.Add(row); content.Add("::   " + Clean(kind + ": " + name));
            }
            if (lines.Count == 0) throw new ArgumentException(Localization.T("Nothing to save.", "Nichts zum Speichern."));
            var values = new Dictionary<string, string>
            {
                { "HEAD", "::   " + version.ToString(3) + ", " + Clock.Now() + "\n::\n" + string.Join("\n", content) }, { "VERSION", Text(version.ToString(3)) }, { "ISO", iso ? "$true" : "$false" },
                { "DONE", "@(" + string.Join(", ", Winget.Done.Concat(new[] { Winget.RestartPending })) + ")" }, { "RESTART", Winget.RestartPending.ToString() }, { "WINGET", Text(repair) }, { "UNELEVATED", "@(" + Winget.UnelevatedOnly + ", " + Winget.UserScope + ")" }, { "SOURCE", Source },
                { "CONTENT", string.Join("\n", lines.Select(z => "    " + z)) }, { "PREAMBLE", Preamble }
            };
            // Replaced in one pass: what was put in is not searched again.
            var s = Regex.Replace(Localization.Set(Json.Resource("Package.ps1").TrimStart('\uFEFF')), "##([A-Z]+)##", m => values[m.Groups[1].Value]);
            return s.Replace("\r\n", "\n").Replace("\n", "\r\n");
        }

        // The same code WUT uses to start a program without admin rights. The package does not need the comments, so they are left out.
        static string Source { get { return Regex.Replace(Json.Resource("Unelevated.cs").TrimStart('\uFEFF').Replace("\r", ""), @"^[ \t]*//.*\n|[ \t]+//.*$", "", RegexOptions.Multiline).Trim(); } }
        static string Program(string[] p) { return "@{ Kind = 'Program'; Name = " + Text(p[1]) + "; Search = " + Text(Winget.Search(p[0])) + "; Command = " + Text(Winget.Installation(p[0])) + " }"; }
        static string App(string[] a) { return "@{ Kind = 'App'; Name = " + Text(AppEntry.AppName(a)) + "; Id = " + Text(a[0]) + "; Command = " + Text(WindowsApps.Script(a[0]).Replace("\n", "; ")) + " }"; }
        // "before" are the other modes of Windows Update. Their values are removed if they are set.
        static string Setting(Tweak t, Tweak[] before)
        {
            Func<Tweak, IEnumerable<RegEntry>> reg = x => (x.reg ?? new string[0]).Select(RegEntry.Read).Select(Check);
            var parts = new List<string> { "Kind = 'Tweak'", "Name = " + Text(t.Name) };
            Action<string, IEnumerable<string>> list = (n, l) => { var x = l.ToList(); if (x.Count > 0) parts.Add(n + " = @(" + string.Join(", ", x.Select(Text)) + ")"); };
            Action<string, string> value = (n, x) => { if (!string.IsNullOrEmpty(x)) parts.Add(n + " = " + Text(Localization.Set(x))); };
            list("Entries", reg(t).Select(e => e.FullPath + "|" + e.Name + "|" + e.Value + "|" + (e.Text ? "REG_SZ" : "REG_DWORD")));
            list("Before", before.SelectMany(reg).Where(e => !reg(t).Any(x => x.FullPath == e.FullPath && x.Name == e.Name)).Select(e => e.FullPath + "|" + e.Name + "|" + e.Value));
            list("Services", (t.services ?? new string[0]).Select(d => d.Split('|')).Select(d => d[0] + "|" + ServiceControl.Number(d[1]) + "|" + ServiceControl.Arguments(d[0], d[1])));
            if (t.check != null) list("Check", new[] { Check(RegEntry.Read(t.check)) }.Select(e => e.FullPath + "|" + e.Name + "|" + e.Value));
            value("Command", t.command); value("Undo", t.undo); value("Restart", t.restart);
            return "@{ " + string.Join("; ", parts) + " }";
        }
        static RegEntry Check(RegEntry e)
        {
            uint n; if (!Regex.IsMatch(e.FullPath, @"^(HKCU|HKLM|HKU)\\[^\\]") || !e.Text && !uint.TryParse(e.Value, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out n)) throw new FormatException(e.FullPath);
            return e;
        }

        static string Clean(string s) { if (s.Any(c => char.IsControl(c) || c == '\u2028' || c == '\u2029')) throw new FormatException(Localization.T("Invalid character in the package.", "Ungültiges Zeichen im Paket.")); return s; }
        // Text in single quotation marks. Inside, only the quotation mark itself has a meaning for PowerShell, in its typographic forms too.
        internal static string Text(string s) { return "'" + Regex.Replace(Clean(s), "['\u2018-\u201B]", "$0$0") + "'"; }

        // ---------- In the ISO ----------
        // An answer file cannot bring files along. So short commands store the packed script piece by piece, the last one unpacks it.
        // GZip itself checks that everything arrived intact. Only administrators can write to this folder.
        internal static List<string> Storage(string script)
        {
            var b = new MemoryStream(); using (var z = new GZipStream(b, CompressionLevel.Optimal)) { var t = new UTF8Encoding(false).GetBytes(script); z.Write(t, 0, t.Length); }
            var s = Convert.ToBase64String(b.ToArray()); var l = new List<string> { "cmd.exe /c md \"" + Folder + "\"" };
            for (int i = 0; i < s.Length; i += 196) l.Add("cmd.exe /c >>\"" + Folder + "\\p\" echo " + s.Substring(i, Math.Min(196, s.Length - i)));
            l.Add("powershell -NoP -C \"cd $env:ProgramFiles'\\WUT Package';$f=[IO.File]::Create($pwd.Path+'\\" + FilePath + "');(New-Object IO.Compression.GZipStream([IO.MemoryStream][Convert]::FromBase64String((gc p)),[IO.Compression.CompressionMode]0)).CopyTo($f);$f.Close()\""); l.Add("cmd.exe /c del \"" + Folder + "\\p\"");
            return l;
        }
        // Continues in a window of its own. So the first sign-in does not wait for it.
        internal static string Start { get { var d = Folder + "\\" + FilePath; return "cmd.exe /c if exist \"" + d + "\" start \"WUT\" cmd.exe /c \"\"" + d + "\" /ISO\""; } }
    }

    public partial class MainWindow
    {
        // Tests put a fixed file in here.
        internal Func<string> packageTarget = null;

        void PagePackage()
        {
            Header(Page("Installationspaket"), Localization.T("Choose programs, tweaks, and Windows apps for another PC with Windows 11. WUT puts them into one file that runs there without WUT. It doesn't matter what is already installed or active here.", "Wähle Programme, Tweaks und Windows-Apps für einen anderen PC mit Windows 11. WUT packt sie in eine Datei, die dort auch ohne WUT läuft. Was hier schon installiert oder aktiv ist, spielt keine Rolle."));
            var go = Button(Localization.T("Save package", "Paket speichern"), () => { var x = PackageSave(); }, "Primary"); go.IsEnabled = forPackage.K.Count > 0;
            var row = Row(null, Localization.T("Your selection", "Deine Auswahl"), ChoiceState(forPackage), 0, go); List(content).Children.Add(Card(row, true)); var state = RevealState((TextBlock)row.Tag, forPackage);
            SelectionList(forPackage, () => { state(); go.IsEnabled = forPackage.K.Count > 0; });
        }

        async Task PackageSave()
        {
            var incoming = Chosen(forPackage); if (busy || incoming.Count == 0 || overlay.Visibility == Visibility.Visible) return;
            var title = Localization.T("Save installation package", "Installationspaket speichern"); var s = new StackPanel(); s.Children.Add(Text(Localization.T("WUT saves a file that you can run on another PC with Windows 11, without WUT. Nothing changes on this PC.", "WUT speichert eine Datei, die du auf einem anderen PC mit Windows 11 ausführen kannst, auch ohne WUT. An diesem PC ändert sich nichts.")));
            var h = Text(Localization.T("Included", "Kommt hinein") + " (" + incoming.Count + ")", "Text", true, "FsPopup"); h.Margin = new Thickness(0, 8, 0, 8); System.Windows.Automation.AutomationProperties.SetHeadingLevel(h, System.Windows.Automation.AutomationHeadingLevel.Level3); s.Children.Add(h);
            foreach (var p in incoming)
            {
                var k = new StackPanel { Orientation = Orientation.Horizontal }; k.Children.Add(Text(p.Name(), "Text", true)); if (p.Risk > 0) k.Children.Add(Marker(RiskText(p.Risk), p.Risk));
                var a = Text(p.Kind(), "Muted", false, "FsSmall"); a.Margin = new Thickness(0, 0, 0, 8); s.Children.Add(k); s.Children.Add(a);
            }
            s.Children.Add(Hint(Localization.T("The package asks for administrator rights and never restarts the PC by itself.", "Das Paket fragt selbst nach Adminrechten und startet den PC nie von allein neu.")
                + (incoming.Any(p => p.K[0] == 'p') ? Localization.T(" Programs need the internet. By installing, you accept their license terms.", " Programme brauchen Internet. Beim Installieren stimmst du ihren Lizenzbedingungen zu.") : "")
                + (incoming.Any(p => p.K[0] == 't' || p.K[0] == 'u') ? Localization.T(" Previous registry values are saved in a file first. Personal settings apply to the account that runs the package.", " Bisherige Registry-Werte werden vorher in einer Datei gesichert. Persönliche Einstellungen gelten für das Konto, das das Paket ausführt.") : "")));
            if (!await Ask(title, s, Localization.T("Choose location", "Speicherort wählen")) || busy) return;

            string target;
            if (packageTarget != null) target = packageTarget();
            else { var d = new SaveFileDialog { Filter = Localization.T("Installation package (*.bat)|*.bat", "Installationspaket (*.bat)|*.bat"), FileName = Localization.T("WUT package ", "WUT-Paket ") + Clock.Date(DateTime.Now) + ".bat", Title = title }; target = d.ShowDialog(this) == true ? d.FileName : null; }
            if (target == null) return;
            string error = null;
            try { File.WriteAllText(target, Package.Script(incoming.Select(p => p.K), current, false), new UTF8Encoding(false)); } catch (Exception x) { Log.Write(title + ": " + x); error = x.Message; }
            if (error != null) { await Ask(Localization.T("That didn't work", "Das hat nicht geklappt"), Box(error), Localization.T("Close", "Schließen"), null); return; }
            var f = new StackPanel(); f.Children.Add(Text(Localization.T("The installation package is ready.", "Das Installationspaket ist fertig."))); f.Children.Add(Box(target));
            f.Children.Add(Hint(Localization.T("Double-click it on the other PC. It first shows what it does and asks once. If you download it or send it by email, Windows may show a warning, because the file isn't signed.", "Starte es auf dem anderen PC mit einem Doppelklick. Es zeigt zuerst, was es tut, und fragt einmal nach. Lädst du es herunter oder verschickst es per E-Mail, warnt Windows eventuell, weil die Datei nicht signiert ist.")));
            if (await Ask(Localization.T("Saved", "Gespeichert"), f, Localization.T("Open folder", "Ordner öffnen"), Localization.T("Close", "Schließen"))) openPage(Path.GetDirectoryName(target));
        }
    }
}
