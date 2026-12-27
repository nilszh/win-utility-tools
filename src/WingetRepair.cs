// Repairs WinGet in three stages and stops as soon as it works again. The flow with the questions is further down in the window.
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Controls;

namespace WinUtilityTools
{
    public class WingetRepair
    {
        // What stage 3 downloads. Checksum, size and address come fresh from GitHub.
        public class Offer { public string Version; public GitHub.Asset Package, Extra; public long Size { get { return Package.size + Extra.size; } } }

        const string PackageName = "Microsoft.DesktopAppInstaller_8wekyb3d8bbwe.msixbundle", ExtraName = "DesktopAppInstaller_Dependencies.zip", Company = "Microsoft Corporation";
        static string Identifier(string file) { return "github:microsoft/winget-cli#^" + Regex.Escape(file) + "$"; }

        // Tests put something else in here. They never change the real App Installer.
        internal static Func<string, Action<string>, string> Script = Runner.PowerShell;
        internal static Action<int> Pause = Thread.Sleep;
        internal static Func<string> Processor = () => WindowsIso.ThisPc;

        readonly string register; string folder, package; List<string> extra;
        public readonly List<string> Steps = new List<string>(); // for the report at the end
        public Exception Error { get; private set; } // what WinGet reported last
        public int Help { get; private set; } // the stage after which WinGet worked again, otherwise 0
        public bool Cancelled; // before or in stage 3
        public WingetRepair(string register) { this.register = register; }

        static string Name(int level)
        {
            return level == 1 ? Localization.T("Step 1 (register App Installer again)", "Schritt 1 (App-Installer neu anmelden)") : level == 2 ? Localization.T("Step 2 (reset the winget source)", "Schritt 2 (Quelle „winget“ zurücksetzen)") : Localization.T("Step 3 (reinstall App Installer)", "Schritt 3 (App-Installer neu installieren)");
        }
        // For the confirmation: what every stage does exactly.
        internal static string Details(string register)
        {
            return Name(1) + ":\n" + register + "\n" + Name(2) + ":\n" + string.Join("\n", Winget.SourceRenewed.Select(a => "winget " + a)) + "\n" + Name(3) + ":\ngithub.com/" + GitHub.Project(Identifier(PackageName)) + ", Add-AppxPackage";
        }

        // ---------- Check ----------
        // Right after a change WinGet sometimes needs a moment.
        public bool Works()
        {
            for (int i = 0; ; i++)
            {
                Error = Winget.Check(); Log.Write(Localization.T("WinGet check: ", "WinGet-Prüfung: ") + (Error == null ? "OK" : Error.Message));
                if (Error == null || i == 2) return Error == null;
                Pause(i == 0 ? 2000 : 5000);
            }
        }

        bool Level(int n, Action<string> row, Action perform)
        {
            row(Name(n) + " …"); Log.Write(Name(n)); string error = null;
            try { perform(); } catch (Exception x) { error = Remember(n, x); }
            row(Localization.T("Checking WinGet …", "WinGet wird geprüft …")); if (Works()) { Help = n; return true; }
            if (error == null) Steps.Add(Name(n) + ": " + Localization.T("done, but WinGet still doesn't work.", "ausgeführt, aber WinGet arbeitet noch nicht.")); return false;
        }
        string Remember(int n, Exception x) { Log.Write(Name(n) + ": " + x); var s = Name(n) + ": " + Interpret(x.Message); Steps.Add(s); return s; }
        void Run(string script, Action<string> row) { Log.Write(script); var off = Script(script, row); if (!string.IsNullOrWhiteSpace(off)) Log.Write(off); }

        // The most common reasons from Windows in simple words, everything else word for word.
        internal static string Interpret(string text)
        {
            var c = Regex.Match(text, "0x[0-9A-Fa-f]{8}"); if (!c.Success) return text; string s;
            switch (c.Value.Substring(2).ToUpperInvariant())
            {
                case "80073D02": s = Localization.T("App Installer or something it needs is in use right now. Close all programs or restart the PC, then try again.", "Der App-Installer oder etwas, das er braucht, wird gerade benutzt. Schließe alle Programme oder starte den PC neu und versuch es noch einmal."); break;
                case "80073D06": s = Localization.T("A newer version is already installed. Windows doesn't replace it with an older one.", "Es ist schon eine neuere Version installiert. Windows ersetzt sie nicht durch eine ältere."); break;
                case "80073CFB": s = Localization.T("The same version is already installed. Windows refuses to install it again.", "Dieselbe Version ist schon installiert. Windows lehnt es ab, sie noch einmal zu installieren."); break;
                case "80073CF1": s = Localization.T("App Installer is not on this PC.", "Der App-Installer ist auf diesem PC nicht vorhanden."); break;
                default: return text;
            }
            return s + Localization.T(" (code ", " (Code ") + c.Value + ")";
        }

        // ---------- Stage 1 and 2 ----------
        public bool RegisterPackage(Action<string> row)
        {
            // Only read, for the log: which version is there for this account.
            try { Run("Get-AppxPackage Microsoft.DesktopAppInstaller | Format-List PackageFullName, Status, Dependencies | Out-String -Width 300", null); } catch (Exception x) { Log.Write(x.Message); }
            return Level(1, row, () => Run(register, row));
        }
        public bool ResetSource(Action<string> row)
        {
            if (!Winget.Present) { Steps.Add(Name(2) + ": " + Localization.T("skipped, because WinGet is missing.", "übersprungen, weil WinGet fehlt.")); Log.Write(Steps.Last()); return false; }
            return Level(2, row, () => Winget.ResetSource(row));
        }

        // ---------- Stage 3 ----------
        // Only asks, downloads nothing yet. null if that fails.
        public Offer Search()
        {
            try
            {
                var r = GitHub.Latest(Identifier(PackageName)); var a = new Offer { Version = r.tag_name.TrimStart('v'), Package = GitHub.Choose(r, Identifier(PackageName)), Extra = GitHub.Choose(r, Identifier(ExtraName)) };
                if (r.draft || r.prerelease || a.Package.size <= 0 || a.Extra.size <= 0) throw new UserError("GitHub's answer looks different than expected.", "Die Antwort von GitHub sieht anders aus als erwartet.");
                return a;
            }
            catch (Exception x) { Remember(3, x); return null; }
        }

        // Downloads, checks and unpacks. Nothing is installed after that yet. After false everything is gone again.
        public bool Load(Offer a, Action<string> row, Action<double> share, CancellationToken halted)
        {
            try
            {
                Log.Write("GitHub: winget-cli " + a.Version + ", " + a.Package.digest + ", " + a.Extra.digest);
                // Only administrators get into this folder. So nobody can swap anything after the check.
                folder = AppLocation.ProtectedFolder("wut-" + Guid.NewGuid().ToString("N")); WindowsIso.CheckSpace(folder, a.Size * 3);
                package = Path.Combine(folder, PackageName); var zip = Path.Combine(folder, ExtraName);
                Fetch(a.Package, package, w => share((double)w / a.Size), halted); Fetch(a.Extra, zip, w => share((double)(a.Package.size + w) / a.Size), halted);
                row(Localization.T("Checking the files …", "Die Dateien werden geprüft …"));
                Check(package, a.Package.digest); halted.ThrowIfCancellationRequested();
                using (var f = GitHub.Check(a.Extra, zip, FileShare.Read)) extra = Unpack(f, folder, Kind(Processor()), halted);
                foreach (var d in extra) { halted.ThrowIfCancellationRequested(); Check(d, null); }
                halted.ThrowIfCancellationRequested(); return true;
            }
            catch (OperationCanceledException) { Cancelled = true; }
            catch (Exception x) { Remember(3, x); }
            Tidy(); return false;
        }
        static void Fetch(GitHub.Asset d, string target, Action<long> state, CancellationToken halted)
        {
            DirectDownload.Load(new DirectDownload.Source { vendor = "GitHub", url = d.browser_download_url, hosts = new[] { "github.com", "release-assets.githubusercontent.com", "objects.githubusercontent.com" } }, target, z => { }, state, halted);
        }
        static void Check(string file, string digest) { using (DirectDownload.Check(new DirectDownload.Source { company = Company, sha256 = digest == null ? null : digest.Substring(7) }, file)) { } }

        internal static string Kind(string processor) { return processor == "amd64" ? "x64" : processor; } // otherwise arm64 or x86, the folders in the ZIP have these names too

        // Takes only packages for this PC, for example "x64/Microsoft.VCLibs.140.00_14.0.33519.0_x64.appx". The file name comes without any folder, so nothing ends up outside.
        internal static List<string> Unpack(Stream zip, string target, string kind, CancellationToken halted)
        {
            var l = new List<string>(); long hash = 0; var format = new Regex(@"^" + kind + @"[\\/]([A-Za-z0-9][A-Za-z0-9._-]{0,150}\.(appx|msix))\z", RegexOptions.IgnoreCase);
            try
            {
                using (var z = new ZipArchive(zip, ZipArchiveMode.Read, true))
                    foreach (var e in z.Entries)
                    {
                        var m = format.Match(e.FullName); if (!m.Success) continue; var file = Path.Combine(target, m.Groups[1].Value);
                        using (var input = e.Open()) using (var off = new FileStream(file, FileMode.CreateNew))
                        {
                            var p = new byte[81920]; int n;
                            while ((n = input.Read(p, 0, p.Length)) > 0)
                            {
                                halted.ThrowIfCancellationRequested(); hash += n; if (hash > DirectDownload.Limit) throw new InvalidDataException(); // The size stated in the ZIP can be wrong.
                                off.Write(p, 0, n);
                            }
                        }
                        l.Add(file);
                    }
            }
            catch (InvalidDataException) { throw new UserError("The ZIP file is damaged or too large. Nothing was installed.", "Die ZIP-Datei ist beschädigt oder zu groß. Es wurde nichts installiert."); }
            if (l.Count == 0) throw new UserError("The download contains nothing for this PC's processor (" + kind + "). Nothing was installed.", "Der Download enthält nichts für den Prozessor dieses PCs (" + kind + "). Es wurde nichts installiert.");
            return l;
        }

        // This does not end open programs. If Windows refuses because of that, it is in the report.
        public bool Install(Action<string> row)
        {
            Func<string, string> text = s => "'" + s.Replace("'", "''") + "'";
            try
            {
                // "UsePreference" only exists in newer Windows versions. With it Windows does not keep a short version if the account wanted the full one.
                return Level(3, row, () => Run("$o = @{}\nif ((Get-Command Add-AppxPackage).Parameters.ContainsKey('StubPackageOption')) { $o.StubPackageOption = 'UsePreference' }\nAdd-AppxPackage -Path " + text(package) + " -DependencyPath " + string.Join(",", extra.Select(text)) + " @o", row));
            }
            finally { Tidy(); }
        }
        void Tidy()
        {
            if (folder == null) return;
            // Windows sometimes releases the files only a moment later.
            for (int i = 0; ; i++)
                try { Directory.Delete(folder, true); break; }
                catch (DirectoryNotFoundException) { break; }
                catch (Exception x) { if (!(x is IOException || x is UnauthorizedAccessException)) throw; if (i == 5) { Log.Write(x.Message); break; } Pause(500); }
            folder = null;
        }

        // ---------- Report ----------
        public string Result
        {
            get
            {
                if (Help > 0) return Localization.T("WinGet works again. This helped: ", "WinGet arbeitet wieder. Geholfen hat: ") + Name(Help) + ".";
                return (Cancelled ? Localization.T("You canceled step 3. App Installer was not reinstalled. WinGet still doesn't work: ", "Du hast Schritt 3 abgebrochen. Der App-Installer wurde nicht neu installiert. WinGet arbeitet noch nicht: ")
                    : Localization.T("None of the steps helped. WinGet still doesn't work: ", "Keiner der Schritte hat geholfen. WinGet arbeitet noch nicht: ")) + (Error == null ? "" : Error.Message);
            }
        }
    }

    public partial class MainWindow
    {
        internal Action reload = null; // Tests put something in here so that they do not read the PC anew.
        void Reload() { if (reload != null) reload(); else LoadAll(); }

        // Starts under "Tools" and from the error message on the "Programs" page.
        internal async Task RepairWinget()
        {
            if (busy) return;
            var w = tools.Values.SelectMany(x => x).First(x => x.id == "winget"); var p = ItemTool(w); var title = w.Name; var closed = Localization.T("Close", "Schließen");
            if (Winget.otherAccount())
            {
                await Ask(title, Text(Localization.T("WUT is running under a different account than the one that is signed in. WinGet belongs to each account separately, so the repair would reach the wrong one. Nothing was changed. Sign in to Windows with an administrator account and start WUT there.",
                    "WUT läuft unter einem anderen Konto als dem angemeldeten. WinGet gehört zu jedem Konto einzeln, die Reparatur träfe also das falsche. Es wurde nichts geändert. Melde dich bei Windows mit einem Administratorkonto an und starte WUT dort.")), closed, null); return;
            }
            var r = new WingetRepair(w.command); var works = false;
            if (!await Wait(title, Localization.T("Checking WinGet …", "WinGet wird geprüft …"), z => works = r.Works())) return;
            if (works)
            {
                if (loadError.ContainsKey("Programme")) Reload();
                await Ask(title, Text(Localization.T("WinGet works. Nothing was changed.", "WinGet arbeitet. Es wurde nichts geändert.")), closed, null); return;
            }

            var choice = await Confirm(new List<QueueItem> { p }); if (choice < 0 || busy) return;
            if (choice == 1)
            {
                string reason = null; await Wait(title, Localization.T("Creating a restore point …", "Wiederherstellungspunkt wird erstellt …"), z => { try { createPoint(Project.Name + Localization.T(": before ", ": vor ") + p.Name()); } catch (Exception x) { reason = x.Message; Log.Write(Localization.T("Restore point: ", "Wiederherstellungspunkt: ") + reason); } });
                if (reason != null && !await WithoutPoint(reason)) return;
            }
            await Wait(title, "", z => { works = r.RegisterPackage(z) || r.ResetSource(z); BackupStore.Note(p.Name(), p.HistoryKind(), null); });
            if (!works) await InstallWinget(r, title);

            Reload(); var e = new StackPanel(); e.Children.Add(Text(r.Result)); foreach (var s in r.Steps) e.Children.Add(Box(s));
            if (r.Help == 0) e.Children.Add(Hint(Localization.T("The log contains the output of every step. You can find it under “Settings”.", "Im Protokoll steht die Ausgabe jedes Schritts. Du findest es unter „Einstellungen“.")));
            await Ask(r.Help > 0 ? Localization.T("Done", "Fertig") : Localization.T("That didn't work", "Das hat nicht geklappt"), e, closed, null);
        }

        async Task InstallWinget(WingetRepair r, string title)
        {
            WingetRepair.Offer a = null; await Wait(title, Localization.T("Asking GitHub for the current version …", "Die aktuelle Version wird bei GitHub abgefragt …"), z => a = r.Search()); if (a == null) return;
            var s = new StackPanel(); s.Children.Add(Text(Localization.T("WinGet still doesn't work. WUT can now reinstall App Installer, which contains WinGet.", "WinGet arbeitet noch nicht. WUT kann jetzt den App-Installer neu installieren, in dem WinGet steckt.")));
            s.Children.Add(Box(Localization.T("Download: ", "Download: ") + Size(a.Size) + "\nVersion " + a.Version + "\ngithub.com/microsoft/winget-cli"));
            s.Children.Add(Hint(Localization.T("WUT checks the checksum and Microsoft's signature before anything is installed. If you cancel, nothing else is changed.", "Bevor etwas installiert wird, prüft WUT die Prüfsumme und die Signatur von Microsoft. Brichst du ab, wird nichts weiter geändert.")));
            if (!await Ask(Localization.T("Download App Installer?", "App-Installer herunterladen?"), s, Localization.T("Download and install", "Laden und installieren"))) { r.Cancelled = true; return; }
            var present = false;
            using (var halted = new CancellationTokenSource()) await Wait(title, Localization.T("Downloading App Installer …", "Der App-Installer wird geladen …"), (z, share) => present = r.Load(a, z, share, halted.Token), halted.Cancel);
            if (present) await Wait(title, "", z => r.Install(z));
        }
    }
}
