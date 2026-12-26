// Tests für „WinGet reparieren“. WinGet, PowerShell und GitHub sind nachgestellt. Nichts davon ändert den echten App-Installer, und kein Fenster wird gezeigt.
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
        // Ein PC mit kaputtem WinGet. „Hilft“ ist die Stufe, die es heilt.
        class KaputterPc : IDisposable
        {
            public readonly string O = NeuerOrdner(), Ersatzordner; public int Hilft; public bool Fehlt; public readonly List<string> Skripte = new List<string>(); public string Fehler1, Fehler3; public int CodeQuelle;
            public byte[] Paket = File.ReadAllBytes(Signiert), Zip; public string Prozessor = "amd64", SummePaket, SummeZip, Release; public Action<LadeServer.Frage, Stream> Statt; public readonly LadeServer Server = new LadeServer(); public bool AllesDa; public int Punkte;
            readonly string exe = Winget.Exe, basis = Lage.ErsatzBasis; readonly Func<string, Action<string>, string> skript = WingetReparatur.Skript; readonly Action<int> pause = WingetReparatur.Pause; readonly Func<string> prozessor = WingetReparatur.Prozessor; readonly Func<bool> konto = Winget.anderesKonto; readonly Func<Uri, Uri> um = Direkt.Umleitung; readonly Func<string, long> frei = WindowsIso.Frei;
            string Heil { get { return Path.Combine(O, "heil"); } }
            public string[] Aufrufe { get { var d = Path.Combine(O, "aufrufe.txt"); return File.Exists(d) ? File.ReadAllLines(d).Select(x => x.Trim()).ToArray() : new string[0]; } }
            public KaputterPc()
            {
                Ersatzordner = Path.Combine(O, "Ersatz"); Directory.CreateDirectory(Ersatzordner); Lage.ErsatzBasis = Ersatzordner; Winget.Exe = Path.Combine(O, "winget.cmd"); Winget.anderesKonto = () => false; Signatur.Widerruf = false; WingetReparatur.Pause = ms => { }; WingetReparatur.Prozessor = () => Prozessor;
                Zip = ZipAus("x64/Microsoft.VCLibs.140.00_14.0.33519.0_x64.appx", @"x64\Microsoft.WindowsAppRuntime.1.8_8000.616.304.0_x64.appx", "arm64/Microsoft.VCLibs.140.00_14.0.33519.0_arm64.appx", "x86/Microsoft.VCLibs.140.00_14.0.33519.0_x86.appx");
                Direkt.Umleitung = u => new Uri(Server.Adresse + u.Host + u.PathAndQuery); Ersatz.Antworte = p => Ersatz.Json(200, Release ?? Antwort(this));
                WingetReparatur.Skript = (s, z) =>
                {
                    if (s.StartsWith("Get-AppxPackage")) return "Paketstand 77\r\n"; Skripte.Add(s); var drei = s.Contains("-DependencyPath"); if ((drei ? Fehler3 : Fehler1) != null) throw new InvalidOperationException(drei ? Fehler3 : Fehler1);
                    if (drei) { AllesDa = System.Text.RegularExpressions.Regex.Matches(s, "'([A-Z]:[^']+)'").Cast<System.Text.RegularExpressions.Match>().All(m => File.Exists(m.Groups[1].Value)); if (Fehlt) Bereite(); }
                    if (Hilft == (drei ? 3 : 1)) File.WriteAllText(Heil, "x"); return "Skriptausgabe " + (drei ? 3 : 1);
                };
                Server.Antworte = (f, n) =>
                {
                    if (Statt != null) { Statt(f, n); return; }
                    if (f.Pfad.StartsWith("/github.com/")) LadeServer.Ganz(n, "302 Found", new byte[0], "Location: https://release-assets.githubusercontent.com/x/" + Path.GetFileName(f.Pfad) + "?sig=1"); else LadeServer.Datei(f, n, f.Pfad.Contains(".zip") ? Zip : Paket);
                };
            }
            // Wie das echte WinGet: „export“ schreibt eine Datei oder meldet den Code vom PC des Kollegen.
            public KaputterPc Bereite()
            {
                File.WriteAllText(Winget.Exe, "@echo off\r\necho %*>>\"%~dp0aufrufe.txt\"\r\nif \"%1\"==\"source\" goto quelle\r\nif not exist \"%~dp0heil\" (echo Pfad fehlt& exit /b -2147024893)\r\necho {\"PackageIdentifier\": \"Probe.App\"}>%3\r\nexit /b 0\r\n:quelle\r\necho Quellenausgabe %2\r\n" + (Hilft == 2 ? "if \"%2\"==\"update\" echo x>\"%~dp0heil\"\r\n" : "") + "exit /b " + CodeQuelle + "\r\n"); return this;
            }
            static string Antwort(KaputterPc p)
            {
                Func<string, byte[], string, string> datei = (n, b, summe) => "{\"name\":\"" + n + "\",\"size\":" + b.Length + ",\"digest\":\"sha256:" + (summe ?? Summe(b)) + "\",\"browser_download_url\":\"https://github.com/microsoft/winget-cli/releases/download/v1.30.320/" + n + "\"}";
                return "{\"tag_name\":\"v1.30.320\",\"draft\":false,\"prerelease\":false,\"assets\":[" + datei("DesktopAppInstaller_Dependencies.json", new byte[3], null) + "," + datei("DesktopAppInstaller_Dependencies.zip", p.Zip, p.SummeZip) + "," + datei("Microsoft.DesktopAppInstaller_8wekyb3d8bbwe.msixbundle", p.Paket, p.SummePaket) + "]}";
            }
            public int Reste { get { return Directory.GetFileSystemEntries(Ersatzordner).Length; } }
            public void Dispose()
            {
                Winget.Exe = exe; Lage.ErsatzBasis = basis; WingetReparatur.Skript = skript; WingetReparatur.Pause = pause; WingetReparatur.Prozessor = prozessor; Winget.anderesKonto = konto; Direkt.Umleitung = um; WindowsIso.Frei = frei; Signatur.Widerruf = true; Ersatz.Antworte = Ersatz.Standard; Server.Dispose(); Directory.Delete(O, true);
            }
        }
        static byte[] ZipAus(params string[] namen) { return ZipMit(File.ReadAllBytes(Signiert), namen); }
        static byte[] ZipMit(byte[] inhalt, params string[] namen)
        {
            using (var m = new MemoryStream()) { using (var z = new ZipArchive(m, ZipArchiveMode.Create, true)) foreach (var n in namen) using (var s = z.CreateEntry(n).Open()) s.Write(inhalt, 0, inhalt.Length); return m.ToArray(); }
        }

        // Klickt durch die ganze Reparatur und liefert alle gezeigten Dialoge, getrennt mit „#“. „abbruch“: 1 = bei der ersten Nachfrage, 2 = vor dem Download, 3 = beim Laden.
        static string Repariere(KaputterPc pc, int abbruch = 0, ManualResetEventSlim laedt = null, bool punkt = false, Action<Fenster> dazu = null)
        {
            SynchronizationContext.SetSynchronizationContext(new System.Windows.Threading.DispatcherSynchronizationContext()); var de = Sprache.Deutsch; Merker.Schreib(Fenster.Einstellungen, "Sprache", de ? "de" : "en"); var f = new Fenster { merkeGruppen = false }; var geladen = 0; var l = new List<string>();
            f.ladeNeu = () => geladen++; f.machePunkt = n => { pc.Punkte++; }; string los = T("Repair", "Reparieren"), laden = T("Download and install", "Laden und installieren"), zu = T("Close", "Schließen"), halt = T("Cancel", "Abbrechen");
            try
            {
                f.ladefehler["Programme"] = new InvalidOperationException("Probe 0x80070003"); if (dazu != null) dazu(f); var t = f.RepariereWinget(); Action lies = () => l.Add(string.Join("\n", Alle<TextBlock>(f.Content as System.Windows.DependencyObject).Select(x => x.Text)));
                for (var ende = DateTime.Now.AddSeconds(40); !t.IsCompleted && DateTime.Now < ende; Pumpe(15))
                {
                    if (Suchknopf(f, los) != null) { lies(); if (!punkt) Wahl(f, Punkthaken).IsChecked = false; Druecke(f, abbruch == 1 ? halt : los); }
                    else if (Suchknopf(f, laden) != null) { lies(); Druecke(f, abbruch == 2 ? halt : laden); }
                    else if (abbruch == 3 && laedt.IsSet && Suchknopf(f, halt) != null) { if (Suchknopf(f, halt).IsEnabled) Druecke(f, halt); }
                    else if (Suchknopf(f, zu) != null) { lies(); Druecke(f, zu); }
                }
                Ist(t.IsCompleted && !t.IsFaulted, "Reparatur läuft bis zum Ende: " + t.Exception); return string.Join("\n#\n", l) + "\n#geladen " + geladen;
            }
            finally { f.Close(); Sprache.Deutsch = de; }
        }

        static void Wingetreparatur()
        {
            const string neu = "source reset --name winget --force --disable-interactivity", auf = "source update --name winget --disable-interactivity"; Func<int, string> hilfe = n => T("This helped: Step ", "Geholfen hat: Schritt ") + n; Func<string, int> dialoge = s => s.Split('#').Length - 1;
            string keiner = T("None of the steps helped", "Keiner der Schritte hat geholfen"), frage = T("Download App Installer?", "App-Installer herunterladen?"), los = T("This will be run", "Das wird ausgeführt"), code = "0x80070003";
            Func<KaputterPc, string> quellen = pc => string.Join("|", pc.Aufrufe.Where(x => x.StartsWith("source")));

            using (var pc = new KaputterPc().Bereite())
            {
                File.WriteAllText(Path.Combine(pc.O, "heil"), "x"); var s = Repariere(pc);
                Ist(s.Contains(T("Nothing was changed", "Es wurde nichts geändert")) && dialoge(s) == 2 - 1 && pc.Skripte.Count == 0 && pc.Aufrufe.Length == 1 && pc.Aufrufe[0].StartsWith("export -o ") && pc.Aufrufe[0].Contains("--source winget") && pc.Punkte == 0 && s.EndsWith("geladen 1"), "schon in Ordnung: nur geprüft, Liste neu geladen: " + s.Length + " " + string.Join("|", pc.Aufrufe));
            }
            using (var pc = new KaputterPc { Hilft = 1 }.Bereite())
            {
                var s = Repariere(pc, 0, null, true); Ist(s.Contains(los) && s.Contains(neu) && s.Contains("RegisterByFamilyName") && s.Contains(hilfe(1)) && !s.Contains(frage) && s.EndsWith("geladen 1"), "Stufe 1 hilft: " + s);
                Ist(pc.Skripte.Count == 1 && pc.Skripte[0] == "Add-AppxPackage -RegisterByFamilyName -MainPackage Microsoft.DesktopAppInstaller_8wekyb3d8bbwe" && quellen(pc) == "" && pc.Punkte == 1, "nach Stufe 1 ist Schluss, vorher ein Punkt"); Ist(Speicher.Verlauf().Count == 1 && Speicher.Verlauf()[0].Art == T("Tool run", "Werkzeug ausgeführt"), "steht im Verlauf");
            }
            using (var pc = new KaputterPc { Hilft = 2, Fehler1 = "HRESULT: 0x80073D02 Probe" }.Bereite())
            {
                var s = Repariere(pc); Ist(s.Contains(hilfe(2)) && s.Contains("0x80073D02") && s.Contains(T("in use right now", "wird gerade benutzt")) && !s.Contains(frage), "Stufe 2 hilft, auch wenn Stufe 1 scheitert: " + s); Ist(quellen(pc) == neu + "|" + auf && pc.Skripte.Count == 1 && pc.Server.Gefragt.Count == 0 && pc.Punkte == 0, "nur die Quelle winget, kein Download: " + quellen(pc));
            }
            using (var pc = new KaputterPc { Hilft = 3 }.Bereite())
            {
                var s = Repariere(pc); var groesse = Fenster.Groesse(pc.Paket.Length + pc.Zip.Length); Ist(s.Contains(hilfe(3)) && s.Contains(frage) && s.Contains("1.30.320") && s.Contains("Download: " + groesse), "Stufe 3 hilft: " + s); Ist(pc.AllesDa && pc.Reste == 0, "Dateien da beim Installieren, danach weg");
                var k = pc.Skripte.Last(); Ist(pc.Skripte.Count == 2 && k.Contains("8wekyb3d8bbwe.msixbundle' -DependencyPath '") && k.Contains("_x64.appx','") && !k.Contains("arm64") && !k.Contains("_x86") && !k.Contains("Shutdown"), "nur Pakete für diesen PC, nichts wird beendet: " + k);
                Ist(string.Join("|", pc.Server.Gefragt.Select(x => x.Pfad.Split('/')[1])) == "github.com|release-assets.githubusercontent.com|github.com|release-assets.githubusercontent.com", "nur GitHub gefragt");
            }
            // Das Protokoll enthält die Ausgabe jedes Schritts.
            using (var pc = new KaputterPc { Fehler3 = "HRESULT: 0x80073D06 Probe 88", CodeQuelle = 5 }.Bereite())
            {
                var daten = Lage.Daten; string s, log; try { Lage.Daten = Path.Combine(pc.O, "Daten"); Protokoll.Aus = false; s = Repariere(pc); log = string.Concat(Directory.GetFiles(Protokoll.Ordner).Select(File.ReadAllText)); } finally { Protokoll.Aus = true; Lage.Daten = daten; }
                Ist(s.Contains(keiner) && s.Contains("(") && s.Contains(code) && s.Contains("0x80073D06") && s.Contains("0x00000005") && s.Contains(T("newer version", "neuere Version")) && !s.Contains(hilfe(3)) && pc.Reste == 0, "keine Stufe hilft, mit allen Codes: " + s);
                foreach (var x in new[] { "Paketstand 77", "Skriptausgabe 1", neu, auf, "Quellenausgabe reset", "Quellenausgabe update", "Probe 88", "Pfad fehlt", "1.30.320", code, "RegisterByFamilyName", "DependencyPath" }) Ist(log.Contains(x), "im Protokoll: " + x);
            }
            using (var pc = new KaputterPc { Hilft = 3, Fehlt = true, Fehler1 = "HRESULT: 0x80073CF1" })
            {
                var s = Repariere(pc); Ist(s.Contains(hilfe(3)) && s.Contains(T("because WinGet is missing", "weil WinGet fehlt")) && quellen(pc) == "" && pc.Reste == 0, "WinGet fehlt ganz: Stufe 3 richtet es ein: " + s);
            }
            using (var pc = new KaputterPc { Fehlt = true, Fehler3 = "HRESULT: 0x80073CF3" }) { var s = Repariere(pc); Ist(s.Contains(keiner) && s.Contains(T("WinGet is missing.", "WinGet fehlt.")) && s.Contains("0x80073CF3"), "WinGet fehlt und bleibt weg: " + s); }

            // Abbrechen: bei der ersten Nachfrage, vor dem Download, beim Laden.
            using (var pc = new KaputterPc { Hilft = 1 }.Bereite()) { var s = Repariere(pc, 1); Ist(dialoge(s) == 1 && pc.Skripte.Count == 0 && quellen(pc) == "" && s.EndsWith("geladen 0"), "Abbruch am Anfang ändert nichts"); }
            var abgebrochen = T("You canceled step 3", "Du hast Schritt 3 abgebrochen");
            using (var pc = new KaputterPc { Hilft = 3 }.Bereite()) { var s = Repariere(pc, 2); Ist(s.Contains(frage) && s.Contains(abgebrochen) && s.Contains(code) && pc.Skripte.Count == 1 && pc.Server.Gefragt.Count == 0 && pc.Reste == 0, "Abbruch vor dem Laden: " + s); }
            using (var pc = new KaputterPc { Hilft = 3 }.Bereite()) using (var laedt = new ManualResetEventSlim()) using (var ende = new ManualResetEventSlim())
            {
                pc.Statt = (f, n) => { LadeServer.Kopf(n, "200 OK", "Content-Type: application/octet-stream", "Content-Length: 1000000"); n.Write(new byte[50000], 0, 50000); n.Flush(); laedt.Set(); ende.Wait(20000); };
                var uhr = System.Diagnostics.Stopwatch.StartNew(); var s = Repariere(pc, 3, laedt); ende.Set(); Ist(s.Contains(abgebrochen) && pc.Skripte.Count == 1 && pc.Reste == 0 && uhr.ElapsedMilliseconds < 15000, "Abbruch beim Laden: " + s);
            }

            // Unbrauchbare Downloads werden nie installiert.
            Action<string, string, Action<KaputterPc>> nein = (was, text, aendere) => { using (var pc = new KaputterPc { Hilft = 3 }) { aendere(pc); pc.Bereite(); var s = Repariere(pc); Ist(s.Contains(text) && s.Contains(keiner) && pc.Skripte.Count == 1 && pc.Reste == 0, was + ": " + s); } };
            var ohne = File.ReadAllBytes(System.Reflection.Assembly.GetExecutingAssembly().Location); var signatur = T("signature is missing or not valid", "Signatur fehlt oder ist nicht gültig"); var summe = T("checksum does not match", "Prüfsumme stimmt nicht"); const string x64 = "x64/Probe_1.0_x64.appx";
            nein("Paket ohne Signatur", signatur, pc => pc.Paket = ohne); nein("Zusatzpaket ohne Signatur", signatur, pc => pc.Zip = ZipMit(ohne, x64)); nein("Zusatzpaket verändert", signatur, pc => { var b = File.ReadAllBytes(Signiert); b[b.Length / 3] ^= 1; pc.Zip = ZipMit(b, x64); });
            nein("falsche Prüfsumme", summe, pc => pc.SummePaket = new string('0', 64)); nein("falsche Prüfsumme der ZIP", summe, pc => pc.SummeZip = new string('0', 64));
            nein("Weiterleitung nach außen", "fremd.example", pc => pc.Statt = (f, n) => LadeServer.Ganz(n, "302 Found", new byte[0], "Location: https://fremd.example/x")); nein("Weiterleitung ohne https", "http://github.com", pc => pc.Statt = (f, n) => LadeServer.Ganz(n, "302 Found", new byte[0], "Location: http://github.com/x")); nein("Datei weg", "HTTP 404", pc => pc.Statt = (f, n) => LadeServer.Ganz(n, "404 Not Found", new byte[0]));
            nein("kaputte ZIP", T("ZIP file is damaged", "ZIP-Datei ist beschädigt"), pc => pc.Zip = Encoding.ASCII.GetBytes("keine ZIP")); nein("falscher Prozessor", "(x86)", pc => { pc.Prozessor = "x86"; pc.Zip = ZipAus(x64); }); nein("zu wenig Platz", T("not enough free space", "Speicherplatz reicht nicht"), pc => WindowsIso.Frei = o => 5);
            Action<string, string, string> auskunft = (was, text, release) => { using (var pc = new KaputterPc { Hilft = 3, Release = release }.Bereite()) { var s = Repariere(pc); Ist(s.Contains(text) && s.Contains(keiner) && !s.Contains(frage) && pc.Skripte.Count == 1 && pc.Server.Gefragt.Count == 0, was + ": " + s); } };
            auskunft("Release ohne Dateien", T("no matching installer", "keinen passenden Installer"), "{\"tag_name\":\"v1.0\",\"assets\":[]}"); using (var pc = new KaputterPc()) { var r = Ersatz.Antworte(""); auskunft("Vorabversion", T("different than expected", "anders aus als erwartet"), r.Substring(r.IndexOf("\r\n\r\n") + 4).Replace("\"prerelease\":false", "\"prerelease\":true")); }

            // Anderes Konto: Es wird erklärt und nicht einmal geprüft.
            using (var pc = new KaputterPc { Hilft = 1 }.Bereite()) { Winget.anderesKonto = () => true; var s = Repariere(pc); Ist(s.Contains(T("different account", "anderen Konto")) && dialoge(s) == 1 && pc.Aufrufe.Length == 0 && pc.Skripte.Count == 0 && s.EndsWith("geladen 0"), "anderes Konto: " + s); }

            Entpacken(); Reparaturknopf();
            foreach (var x in new[] { "0x80073d02", "0x80073CFB", "0x80073CF1" }) Ist(WingetReparatur.Deute("Fehler HRESULT: " + x + ", y").EndsWith(x + ")") && !WingetReparatur.Deute("HRESULT: " + x).Contains("HRESULT"), "verständlich: " + x); Ist(WingetReparatur.Deute("Probe 0x80070003") == "Probe 0x80070003" && WingetReparatur.Deute("Probe") == "Probe", "Unbekanntes im Wortlaut");
            // Lässt sich nicht starten: Der Code von Windows steht dabei.
            using (var pc = new KaputterPc()) { Winget.Exe = Path.Combine(pc.O, "winget.exe"); File.WriteAllText(Winget.Exe, "kein Programm"); var x = Winget.Pruefe(); Ist(x != null && x.Message.Contains("0x800700"), "nicht startbar: " + (x == null ? "" : x.Message)); }
        }

        static void Entpacken()
        {
            var o = NeuerOrdner(); var grenze = Direkt.Grenze; Func<string, byte[], string, string> lauf = (name, zip, art) => { var ziel = Path.Combine(o, name, "ziel"); Directory.CreateDirectory(ziel); try { using (var m = new MemoryStream(zip)) return string.Join("|", WingetReparatur.Entpacke(m, ziel, art, CancellationToken.None).Select(Path.GetFileName)); } catch (Meldung x) { return x.Message; } };
            try
            {
                var boese = new[] { @"..\..\boese.appx", "../boese.appx", "x64/../../boese.appx", @"x64\..\boese.appx", "C:/boese.appx", "/x64/boese.appx", "x64/unter/boese.appx", "x64/boese.appx:strom.appx", "x64/..appx", "x64/liesmich.txt", "x64/", "arm64/boese.appx", "x640/boese.appx" };
                Ist(lauf("a", ZipMit(new byte[9], boese.Concat(new[] { "x64/gut_1.0_x64.appx", @"X64\auch-gut.MSIX" }).ToArray()), "x64") == "gut_1.0_x64.appx|auch-gut.MSIX", "nur Pakete direkt im passenden Ordner"); Ist(Directory.GetFiles(o, "*", SearchOption.AllDirectories).Length == 2, "nichts landet außerhalb");
                Ist(lauf("b", ZipMit(new byte[9], boese.Where(x => !x.StartsWith("arm64")).ToArray()), "arm64").Contains("(arm64)"), "nichts Passendes wird gemeldet"); var defekt = T("damaged or too large", "beschädigt oder zu groß");
                Direkt.Grenze = 1000; Ist(lauf("c", ZipMit(new byte[600], "x64/a.appx", "x64/b.appx"), "x64").Contains(defekt), "Grenze gilt für alles zusammen"); Direkt.Grenze = grenze;
                var z2 = ZipMit(new byte[9], "x64/a.appx"); Ist(lauf("d", z2.Take(z2.Length - 30).ToArray(), "x64").Contains(defekt), "abgeschnittene ZIP");
                Ist(WingetReparatur.Art("amd64") == "x64" && WingetReparatur.Art("arm64") == "arm64" && WingetReparatur.Art("x86") == "x86", "Ordnernamen je Prozessor");
            }
            finally { Direkt.Grenze = grenze; Directory.Delete(o, true); }
        }

        // Der Knopf steht nur bei der Fehlermeldung und startet dieselbe Reparatur wie „Werkzeuge“.
        static void Reparaturknopf()
        {
            SynchronizationContext.SetSynchronizationContext(new System.Windows.Threading.DispatcherSynchronizationContext()); var de = Sprache.Deutsch; Merker.Schreib(Fenster.Einstellungen, "Sprache", de ? "de" : "en"); var name = T("Repair WinGet", "WinGet reparieren"); var zu = T("Close", "Schließen");
            using (var pc = new KaputterPc().Bereite())
            {
                File.WriteAllText(Path.Combine(pc.O, "heil"), "x"); var f = new Fenster { merkeGruppen = false }; var geladen = 0; f.ladeNeu = () => geladen++;
                try
                {
                    Action<string, int> klick = (knopf, soll) => { var vorher = pc.Aufrufe.Length; Druecke(f, knopf); for (int i = 0; i < 300 && Suchknopf(f, zu) == null; i++) Pumpe(15); Ist(Liest(f, T("WinGet works.", "WinGet arbeitet.")) && pc.Aufrufe.Length == vorher + 1 && geladen == soll, "Reparatur gestartet: " + knopf); Druecke(f, zu); Pumpe(30); };
                    f.installiert = new HashSet<string>(); f.vorhandeneApps = new HashSet<string>(); f.Oeffne("Programme"); Ist(Suchknopf(f, name) == null, "ohne Fehler kein Knopf"); f.Oeffne("Werkzeuge"); klick(name + ": " + T("Repair", "Reparieren"), 0);
                    f.installiert = null; f.ladefehler["Programme"] = new InvalidOperationException("Probe 0x80070003"); f.Oeffne("Programme"); Ist(Suchknopf(f, T("Try again", "Neu versuchen")) != null, "Neu versuchen bleibt"); klick(name, 1);
                    f.updates = new List<ProgrammUpdate>(); f.Oeffne("Programme"); Ist(Suchknopf(f, name) != null, "auch wenn nur die Prüfung scheitert");
                }
                finally { f.Close(); Sprache.Deutsch = de; }
            }
        }
    }
}
