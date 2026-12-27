# WinGet in drei Stufen reparieren

**Stand:** 27-12-2026 00:29:25

- **Thema:** Auf dem PC eines Kollegen meldet die Seite „Programme“ „WinGet antwortet nicht … (Code 0x80070003)“, auch nach dem Entpacken der ZIP. „WinGet reparieren“ meldete bisher nur den App-Installer neu an. Jetzt sind es drei Stufen. Noch nicht veröffentlicht, die Versionsnummer ist unverändert.
- **Ursache:**
  - **Belegt:** Der Code kommt von WinGet selbst. `winget export -o` meldet ihn, wenn der Zielordner fehlt oder der Pfad zu lang ist. Das fängt 0.9.0 schon ab, siehe `26-12-2026-zip-start.md`.
  - **Nicht bekannt:** warum er auf dem anderen PC trotzdem kommt. Ob die Reparatur dort hilft, ist deshalb offen. Das Protokoll soll es zeigen.
- **Lösung:**
  - **Prüfen:** Vor Stufe 1 und nach jeder Stufe läuft derselbe Aufruf wie auf der Seite „Programme“ (`export`), bis zu dreimal mit kurzer Pause. Arbeitet WinGet schon, sagt WUT das und ändert nichts. Antwortet WinGet nach 3 Minuten nicht (beim Zurücksetzen und Aktualisieren der Quelle nach 5), gilt das als Fehler. Beendet wird dann nur der von WUT gestartete Aufruf.
  - **Stufe 1:** App-Installer für das Konto neu anmelden, wie bisher.
  - **Stufe 2:** `winget source reset --name winget --force`, dann `winget source update --name winget`. Mit `--name` betrifft es nur diese Quelle, ohne träfe es alle (Doku von Microsoft und Quelltext von WinGet 1.30.320). Fehlt WinGet, wird diese Stufe übersprungen.
  - **Stufe 3:** App-Installer neu installieren. WUT fragt vorher mit Version und echter Größe nach, zurzeit 1.30.320 und 302 MB (317 Millionen Byte). Beim Laden gibt es Fortschritt und „Abbrechen“.
    - Geladen wird nur über HTTPS von `github.com`, `release-assets.githubusercontent.com` und `objects.githubusercontent.com`. Jede Weiterleitung wird vorher geprüft.
    - Beide Dateien müssen zur Prüfsumme des Releases passen. Das App-Paket und jedes Zusatzpaket brauchen außerdem eine gültige Signatur der Microsoft Corporation.
    - Aus der ZIP kommen nur `.appx` und `.msix` aus dem Ordner für den Prozessor dieses PCs. Pfade nach außen werden übergangen.
    - Alles liegt in einem Ordner in `Windows\Temp`, in den nur Administratoren und Windows kommen. Danach ist er weg.
  - **Anderes Konto:** Läuft WUT nicht unter dem angemeldeten Konto, erklärt es das und ändert nichts.
  - **Meldungen:** „wird gerade benutzt“, „neuere Version“, „dieselbe Version“ und „nicht vorhanden“ stehen in einfachen Worten da, mit Code. Andere Programme beendet WUT nicht.
  - **Bericht:** Am Ende steht, welche Stufe geholfen hat, sonst der letzte Fehlercode. Ins Protokoll kommen die Ausgabe jedes Schritts und die installierte Fassung des App-Installers.
  - **Seite „Programme“:** Bei der Fehlermeldung steht jetzt ein Knopf „WinGet reparieren“. Danach lädt die Liste neu.
  - Das Installationspaket nutzt weiterhin nur Stufe 1.
- **Geänderte Dateien:** src/WingetReparatur.cs (neu), src/System.cs, src/Direkt.cs, src/Lage.cs, src/Fenster.cs, src/Seiten.cs, daten/werkzeuge.json, build.ps1, tests/WingetTests.cs (neu), tests/Tests.cs, README.md, README.de.md
- **Tests:** Programm, Setup, portable ZIP und Tests ohne Warnung gebaut.
  - `ausgabe\Tests.exe winget` (neu, etwa 40 Sekunden): 16627 bestanden, 0 fehlgeschlagen. Nachgestellt sind: schon in Ordnung, Hilfe nach Stufe 1, 2 und 3, keine hilft, WinGet fehlt, Abbruch am Anfang, vor dem Laden und beim Laden, fehlende und kaputte Signatur, falsche Prüfsumme, fremde Weiterleitung, kaputte und bösartige ZIP, falscher Prozessor, zu wenig Platz, anderes Konto, Knopf auf beiden Seiten. Dazu die vorhandenen Prüfungen für Listen, Erklärungen und Direktdownloads.
  - `zip`: 7671 bestanden, 0 fehlgeschlagen. `paket`: 8693 bestanden, 0 fehlgeschlagen. Danach änderte sich nur noch ein Startwert (`= null`), damit das Programm ohne Warnung baut.
  - Die Signaturprüfung las bei echten `.appx`- und `.msixbundle`-Dateien von Microsoft, die schon auf dem PC lagen, den richtigen Unterzeichner.
- **Nicht geprüft:**
  - Keine Stufe lief echt, auch `Add-AppxPackage` mit den echten Dateien nicht. Die 302 MB wurden nicht geladen, nur Angaben und Kopfzeilen abgefragt.
  - Der Aufbau der ZIP stammt aus dem Quelltext von WinGet, nicht aus der Datei selbst.
  - Ob Windows die Pakete aus dem geschützten Ordner annimmt. Das zeigt erst die VM.
  - ARM64, echter Lauf unter einem anderen Konto, voller Kerntest (macht GitHub) und das Aussehen (keine Bildtests, wie gewünscht).
- **Bekannte Grenze:** Ist schon eine neuere, aber beschädigte Fassung installiert, lehnt Windows die ältere ab. WUT meldet das und erzwingt nichts.
- **Schritte für Nils in der VM:** Vorher einen Snapshot anlegen und nach jedem Versuch dorthin zurück.
  1. WUT starten, „Werkzeuge“, „WinGet reparieren“: Es muss „WinGet arbeitet. Es wurde nichts geändert.“ erscheinen.
  2. App-Installer nur für das Konto entfernen: `Get-AppxPackage Microsoft.DesktopAppInstaller | Remove-AppxPackage`. Dann reparieren. Vermutlich hilft Stufe 1.
  3. Für alle entfernen: `Get-AppxPackage -AllUsers Microsoft.DesktopAppInstaller | Remove-AppxPackage -AllUsers`. Dann reparieren, erst beim Laden abbrechen, dann noch einmal ganz. Stufe 3 muss helfen, in `Windows\Temp` darf kein Ordner `wut-…` bleiben.
  4. Nach dem Release beim Kollegen auf der Seite „Programme“ auf „WinGet reparieren“ klicken. Hilft nichts, das Protokoll schicken lassen („Einstellungen“, „Protokolle“, „Ordner öffnen“).
- **Commits:** (lokal, nicht gepusht)
  - Tools: repair WinGet in three steps, also from the Programs page
  - Session log: WinGet repair
