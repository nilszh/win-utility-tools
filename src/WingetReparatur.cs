// Repariert WinGet in drei Stufen und hört auf, sobald es wieder arbeitet. Der Ablauf mit den Rückfragen steht unten im Fenster.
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
    public class WingetReparatur
    {
        // Was Stufe 3 lädt. Prüfsumme, Größe und Adresse kommen frisch von GitHub.
        public class Angebot { public string Version; public GitHub.Datei Paket, Zusatz; public long Groesse { get { return Paket.size + Zusatz.size; } } }

        const string PaketName = "Microsoft.DesktopAppInstaller_8wekyb3d8bbwe.msixbundle", ZusatzName = "DesktopAppInstaller_Dependencies.zip", Firma = "Microsoft Corporation";
        static string Kennung(string datei) { return "github:microsoft/winget-cli#^" + Regex.Escape(datei) + "$"; }

        // Tests setzen hier etwas anderes ein. Sie ändern nie den echten App-Installer.
        internal static Func<string, Action<string>, string> Skript = Ausfuehrer.PowerShell;
        internal static Action<int> Pause = Thread.Sleep;
        internal static Func<string> Prozessor = () => WindowsIso.DieserPc;

        readonly string anmelden; string ordner, paket; List<string> zusatz;
        public readonly List<string> Schritte = new List<string>(); // für den Bericht am Ende
        public Exception Fehler { get; private set; } // was WinGet zuletzt gemeldet hat
        public int Hilfe { get; private set; } // die Stufe, nach der WinGet wieder arbeitete, sonst 0
        public bool Abgebrochen; // vor oder in Stufe 3
        public WingetReparatur(string anmelden) { this.anmelden = anmelden; }

        static string Name(int stufe)
        {
            return stufe == 1 ? Sprache.T("Step 1 (register App Installer again)", "Schritt 1 (App-Installer neu anmelden)") : stufe == 2 ? Sprache.T("Step 2 (reset the winget source)", "Schritt 2 (Quelle „winget“ zurücksetzen)") : Sprache.T("Step 3 (reinstall App Installer)", "Schritt 3 (App-Installer neu installieren)");
        }
        // Für die Nachfrage: was jede Stufe genau tut.
        internal static string Details(string anmelden)
        {
            return Name(1) + ":\n" + anmelden + "\n" + Name(2) + ":\n" + string.Join("\n", Winget.QuelleNeu.Select(a => "winget " + a)) + "\n" + Name(3) + ":\ngithub.com/" + GitHub.Projekt(Kennung(PaketName)) + ", Add-AppxPackage";
        }

        // ---------- Prüfen ----------
        // Direkt nach einer Änderung braucht WinGet manchmal einen Moment.
        public bool Geht()
        {
            for (int i = 0; ; i++)
            {
                Fehler = Winget.Pruefe(); Protokoll.Schreib(Sprache.T("WinGet check: ", "WinGet-Prüfung: ") + (Fehler == null ? "OK" : Fehler.Message));
                if (Fehler == null || i == 2) return Fehler == null;
                Pause(i == 0 ? 2000 : 5000);
            }
        }

        bool Stufe(int n, Action<string> zeile, Action tu)
        {
            zeile(Name(n) + " …"); Protokoll.Schreib(Name(n)); string fehler = null;
            try { tu(); } catch (Exception x) { fehler = Merke(n, x); }
            zeile(Sprache.T("Checking WinGet …", "WinGet wird geprüft …")); if (Geht()) { Hilfe = n; return true; }
            if (fehler == null) Schritte.Add(Name(n) + ": " + Sprache.T("done, but WinGet still doesn't work.", "ausgeführt, aber WinGet arbeitet noch nicht.")); return false;
        }
        string Merke(int n, Exception x) { Protokoll.Schreib(Name(n) + ": " + x); var s = Name(n) + ": " + Deute(x.Message); Schritte.Add(s); return s; }
        void Fuehre(string skript, Action<string> zeile) { Protokoll.Schreib(skript); var aus = Skript(skript, zeile); if (!string.IsNullOrWhiteSpace(aus)) Protokoll.Schreib(aus); }

        // Die häufigsten Gründe von Windows in einfachen Worten, alles andere im Wortlaut.
        internal static string Deute(string text)
        {
            var c = Regex.Match(text, "0x[0-9A-Fa-f]{8}"); if (!c.Success) return text; string s;
            switch (c.Value.Substring(2).ToUpperInvariant())
            {
                case "80073D02": s = Sprache.T("App Installer or something it needs is in use right now. Close all programs or restart the PC, then try again.", "Der App-Installer oder etwas, das er braucht, wird gerade benutzt. Schließe alle Programme oder starte den PC neu und versuch es noch einmal."); break;
                case "80073D06": s = Sprache.T("A newer version is already installed. Windows doesn't replace it with an older one.", "Es ist schon eine neuere Version installiert. Windows ersetzt sie nicht durch eine ältere."); break;
                case "80073CFB": s = Sprache.T("The same version is already installed. Windows refuses to install it again.", "Dieselbe Version ist schon installiert. Windows lehnt es ab, sie noch einmal zu installieren."); break;
                case "80073CF1": s = Sprache.T("App Installer is not on this PC.", "Der App-Installer ist auf diesem PC nicht vorhanden."); break;
                default: return text;
            }
            return s + Sprache.T(" (code ", " (Code ") + c.Value + ")";
        }

        // ---------- Stufe 1 und 2 ----------
        public bool MeldeAn(Action<string> zeile)
        {
            // Nur gelesen, fürs Protokoll: welche Fassung für dieses Konto da ist.
            try { Fuehre("Get-AppxPackage Microsoft.DesktopAppInstaller | Format-List PackageFullName, Status, Dependencies | Out-String -Width 300", null); } catch (Exception x) { Protokoll.Schreib(x.Message); }
            return Stufe(1, zeile, () => Fuehre(anmelden, zeile));
        }
        public bool SetzeQuelleZurueck(Action<string> zeile)
        {
            if (!Winget.Da) { Schritte.Add(Name(2) + ": " + Sprache.T("skipped, because WinGet is missing.", "übersprungen, weil WinGet fehlt.")); Protokoll.Schreib(Schritte.Last()); return false; }
            return Stufe(2, zeile, () => Winget.SetzeQuelleZurueck(zeile));
        }

        // ---------- Stufe 3 ----------
        // Fragt nur, lädt noch nichts. null, wenn das nicht klappt.
        public Angebot Suche()
        {
            try
            {
                var r = GitHub.Neueste(Kennung(PaketName)); var a = new Angebot { Version = r.tag_name.TrimStart('v'), Paket = GitHub.Waehle(r, Kennung(PaketName)), Zusatz = GitHub.Waehle(r, Kennung(ZusatzName)) };
                if (r.draft || r.prerelease || a.Paket.size <= 0 || a.Zusatz.size <= 0) throw new Meldung("GitHub's answer looks different than expected.", "Die Antwort von GitHub sieht anders aus als erwartet.");
                return a;
            }
            catch (Exception x) { Merke(3, x); return null; }
        }

        // Lädt, prüft und entpackt. Installiert ist danach noch nichts. Nach false ist wieder alles weg.
        public bool Lade(Angebot a, Action<string> zeile, Action<double> anteil, CancellationToken halt)
        {
            try
            {
                Protokoll.Schreib("GitHub: winget-cli " + a.Version + ", " + a.Paket.digest + ", " + a.Zusatz.digest);
                // Nur Administratoren kommen in diesen Ordner. Deshalb kann nach der Prüfung niemand etwas austauschen.
                ordner = Lage.Geschuetzt("wut-" + Guid.NewGuid().ToString("N")); WindowsIso.PruefePlatz(ordner, a.Groesse * 3);
                paket = Path.Combine(ordner, PaketName); var zip = Path.Combine(ordner, ZusatzName);
                Hole(a.Paket, paket, w => anteil((double)w / a.Groesse), halt); Hole(a.Zusatz, zip, w => anteil((double)(a.Paket.size + w) / a.Groesse), halt);
                zeile(Sprache.T("Checking the files …", "Die Dateien werden geprüft …"));
                Pruefe(paket, a.Paket.digest); halt.ThrowIfCancellationRequested();
                using (var f = GitHub.Pruefe(a.Zusatz, zip, FileShare.Read)) zusatz = Entpacke(f, ordner, Art(Prozessor()), halt);
                foreach (var d in zusatz) { halt.ThrowIfCancellationRequested(); Pruefe(d, null); }
                halt.ThrowIfCancellationRequested(); return true;
            }
            catch (OperationCanceledException) { Abgebrochen = true; }
            catch (Exception x) { Merke(3, x); }
            Raeume(); return false;
        }
        static void Hole(GitHub.Datei d, string ziel, Action<long> stand, CancellationToken halt)
        {
            Direkt.Lade(new Direkt.Quelle { hersteller = "GitHub", url = d.browser_download_url, hosts = new[] { "github.com", "release-assets.githubusercontent.com", "objects.githubusercontent.com" } }, ziel, z => { }, stand, halt);
        }
        static void Pruefe(string datei, string digest) { using (Direkt.Pruefe(new Direkt.Quelle { firma = Firma, sha256 = digest == null ? null : digest.Substring(7) }, datei)) { } }

        internal static string Art(string prozessor) { return prozessor == "amd64" ? "x64" : prozessor; } // sonst arm64 oder x86, so heißen auch die Ordner in der ZIP

        // Nimmt nur Pakete für diesen PC, zum Beispiel „x64/Microsoft.VCLibs.140.00_14.0.33519.0_x64.appx“. Der Dateiname kommt ohne jeden Ordner daher, deshalb landet nichts außerhalb.
        internal static List<string> Entpacke(Stream zip, string ziel, string art, CancellationToken halt)
        {
            var l = new List<string>(); long summe = 0; var form = new Regex(@"^" + art + @"[\\/]([A-Za-z0-9][A-Za-z0-9._-]{0,150}\.(appx|msix))\z", RegexOptions.IgnoreCase);
            try
            {
                using (var z = new ZipArchive(zip, ZipArchiveMode.Read, true))
                    foreach (var e in z.Entries)
                    {
                        var m = form.Match(e.FullName); if (!m.Success) continue; var datei = Path.Combine(ziel, m.Groups[1].Value);
                        using (var ein = e.Open()) using (var aus = new FileStream(datei, FileMode.CreateNew))
                        {
                            var p = new byte[81920]; int n;
                            while ((n = ein.Read(p, 0, p.Length)) > 0)
                            {
                                halt.ThrowIfCancellationRequested(); summe += n; if (summe > Direkt.Grenze) throw new InvalidDataException(); // Die Größenangabe in der ZIP kann falsch sein.
                                aus.Write(p, 0, n);
                            }
                        }
                        l.Add(datei);
                    }
            }
            catch (InvalidDataException) { throw new Meldung("The ZIP file is damaged or too large. Nothing was installed.", "Die ZIP-Datei ist beschädigt oder zu groß. Es wurde nichts installiert."); }
            if (l.Count == 0) throw new Meldung("The download contains nothing for this PC's processor (" + art + "). Nothing was installed.", "Der Download enthält nichts für den Prozessor dieses PCs (" + art + "). Es wurde nichts installiert.");
            return l;
        }

        // Offene Programme beendet das nicht. Lehnt Windows deshalb ab, steht es im Bericht.
        public bool Installiere(Action<string> zeile)
        {
            Func<string, string> text = s => "'" + s.Replace("'", "''") + "'";
            try
            {
                // „UsePreference“ gibt es erst ab neueren Windows-Versionen. Windows behält damit eine Kurzfassung nicht bei, wenn das Konto die volle wollte.
                return Stufe(3, zeile, () => Fuehre("$o = @{}\nif ((Get-Command Add-AppxPackage).Parameters.ContainsKey('StubPackageOption')) { $o.StubPackageOption = 'UsePreference' }\nAdd-AppxPackage -Path " + text(paket) + " -DependencyPath " + string.Join(",", zusatz.Select(text)) + " @o", zeile));
            }
            finally { Raeume(); }
        }
        void Raeume()
        {
            if (ordner == null) return;
            // Windows gibt die Dateien manchmal erst einen Moment später frei.
            for (int i = 0; ; i++)
                try { Directory.Delete(ordner, true); break; }
                catch (DirectoryNotFoundException) { break; }
                catch (Exception x) { if (!(x is IOException || x is UnauthorizedAccessException)) throw; if (i == 5) { Protokoll.Schreib(x.Message); break; } Pause(500); }
            ordner = null;
        }

        // ---------- Bericht ----------
        public string Ergebnis
        {
            get
            {
                if (Hilfe > 0) return Sprache.T("WinGet works again. This helped: ", "WinGet arbeitet wieder. Geholfen hat: ") + Name(Hilfe) + ".";
                return (Abgebrochen ? Sprache.T("You canceled step 3. App Installer was not reinstalled. WinGet still doesn't work: ", "Du hast Schritt 3 abgebrochen. Der App-Installer wurde nicht neu installiert. WinGet arbeitet noch nicht: ")
                    : Sprache.T("None of the steps helped. WinGet still doesn't work: ", "Keiner der Schritte hat geholfen. WinGet arbeitet noch nicht: ")) + (Fehler == null ? "" : Fehler.Message);
            }
        }
    }

    public partial class Fenster
    {
        internal Action ladeNeu = null; // Tests setzen hier etwas ein, damit sie den PC nicht neu einlesen.
        void LadeNeu() { if (ladeNeu != null) ladeNeu(); else LadeAlles(); }

        // Startet unter „Werkzeuge“ und von der Fehlermeldung auf der Seite „Programme“.
        internal async Task RepariereWinget()
        {
            if (beschaeftigt) return;
            var w = werkzeuge.Values.SelectMany(x => x).First(x => x.id == "winget"); var p = PostenWerkzeug(w); var titel = w.Name; var zu = Sprache.T("Close", "Schließen");
            if (Winget.anderesKonto())
            {
                await Frage(titel, Text(Sprache.T("WUT is running under a different account than the one that is signed in. WinGet belongs to each account separately, so the repair would reach the wrong one. Nothing was changed. Sign in to Windows with an administrator account and start WUT there.",
                    "WUT läuft unter einem anderen Konto als dem angemeldeten. WinGet gehört zu jedem Konto einzeln, die Reparatur träfe also das falsche. Es wurde nichts geändert. Melde dich bei Windows mit einem Administratorkonto an und starte WUT dort.")), zu, null); return;
            }
            var r = new WingetReparatur(w.befehl); var geht = false;
            if (!await Warte(titel, Sprache.T("Checking WinGet …", "WinGet wird geprüft …"), z => geht = r.Geht())) return;
            if (geht)
            {
                if (ladefehler.ContainsKey("Programme")) LadeNeu();
                await Frage(titel, Text(Sprache.T("WinGet works. Nothing was changed.", "WinGet arbeitet. Es wurde nichts geändert.")), zu, null); return;
            }

            var wahl = await Bestaetige(new List<Posten> { p }); if (wahl < 0 || beschaeftigt) return;
            if (wahl == 1)
            {
                string grund = null; await Warte(titel, Sprache.T("Creating a restore point …", "Wiederherstellungspunkt wird erstellt …"), z => { try { machePunkt(Projekt.Name + Sprache.T(": before ", ": vor ") + p.Name()); } catch (Exception x) { grund = x.Message; Protokoll.Schreib(Sprache.T("Restore point: ", "Wiederherstellungspunkt: ") + grund); } });
                if (grund != null && !await OhnePunkt(grund)) return;
            }
            await Warte(titel, "", z => { geht = r.MeldeAn(z) || r.SetzeQuelleZurueck(z); Speicher.Vermerke(p.Name(), p.VerlaufArt(), null); });
            if (!geht) await InstalliereWinget(r, titel);

            LadeNeu(); var e = new StackPanel(); e.Children.Add(Text(r.Ergebnis)); foreach (var s in r.Schritte) e.Children.Add(Kasten(s));
            if (r.Hilfe == 0) e.Children.Add(Hinweis(Sprache.T("The log contains the output of every step. You can find it under “Settings”.", "Im Protokoll steht die Ausgabe jedes Schritts. Du findest es unter „Einstellungen“.")));
            await Frage(r.Hilfe > 0 ? Sprache.T("Done", "Fertig") : Sprache.T("That didn't work", "Das hat nicht geklappt"), e, zu, null);
        }

        async Task InstalliereWinget(WingetReparatur r, string titel)
        {
            WingetReparatur.Angebot a = null; await Warte(titel, Sprache.T("Asking GitHub for the current version …", "Die aktuelle Version wird bei GitHub abgefragt …"), z => a = r.Suche()); if (a == null) return;
            var s = new StackPanel(); s.Children.Add(Text(Sprache.T("WinGet still doesn't work. WUT can now reinstall App Installer, which contains WinGet.", "WinGet arbeitet noch nicht. WUT kann jetzt den App-Installer neu installieren, in dem WinGet steckt.")));
            s.Children.Add(Kasten(Sprache.T("Download: ", "Download: ") + Groesse(a.Groesse) + "\nVersion " + a.Version + "\ngithub.com/microsoft/winget-cli"));
            s.Children.Add(Hinweis(Sprache.T("WUT checks the checksum and Microsoft's signature before anything is installed. If you cancel, nothing else is changed.", "Bevor etwas installiert wird, prüft WUT die Prüfsumme und die Signatur von Microsoft. Brichst du ab, wird nichts weiter geändert.")));
            if (!await Frage(Sprache.T("Download App Installer?", "App-Installer herunterladen?"), s, Sprache.T("Download and install", "Laden und installieren"))) { r.Abgebrochen = true; return; }
            var da = false;
            using (var halt = new CancellationTokenSource()) await Warte(titel, Sprache.T("Downloading App Installer …", "Der App-Installer wird geladen …"), (z, anteil) => da = r.Lade(a, z, anteil, halt.Token), halt.Cancel);
            if (da) await Warte(titel, "", z => r.Installiere(z));
        }
    }
}
