# Programmliste: 1Password entfernt

**Stand:** 27-12-2026 04:42:25

- **Thema:** 1Password (`AgileBits.1Password`) steht nicht mehr in der Programmliste. Microsoft 365 (`Microsoft.Office`) bleibt als gewollte Ausnahme drin.
- **Ursache:** Seit Commit c527cd4 kommen nur kostenlose Programme in die Liste. 1Password braucht ein Abo. Microsoft 365 braucht eine eigene Lizenz und war zuerst auch entfernt (37bb1cf). Nils will es behalten, deshalb steht es wieder wie in c527cd4 in der Liste.
- **Lösung:** Eintrag und Symbol von 1Password sind entfernt. Die Zuordnung zum App-Paket in `src/Seiten.cs` diente nur dem Listeneintrag und ist auch weg. Die Liste hat jetzt 177 statt 178 Programme.
- **Alte Auswahlen:** War schon abgefangen, im Code nichts geändert.
  - Importierte Auswahl (.json): `Vormerken` übergeht unbekannte Kennungen und meldet „1 unbekannter Eintrag übergangen“. Der Rest wird vorgemerkt.
  - Eingebaute Profile (`daten/profile.json`) enthalten 1Password nicht.
  - Die Auswahl für Paket und ISO wird nicht gespeichert, sie gilt nur, solange WUT läuft.
  - Fertige Installationspakete (.bat) und ISOs bringen ihre Befehle selbst mit. Sie laufen unverändert und installieren 1Password weiter, wenn es darin steht.
- **Folge für installierte Programme:** 1Password als Store-/MSIX-App steht nicht mehr unter „Deinstallieren“, weil WUT solche Apps nur über die Programmliste findet. Normal installierte Fassungen stehen dort weiterhin.
- **Geänderte Dateien:** daten/programme.json, daten/icons.json, src/Seiten.cs, CLAUDE.md (Ausnahme für Microsoft 365), docs/sitzungen/27-12-2026-liste-bereinigen.md
- **Tests:** Beide JSON-Dateien mit Node gelesen: gültig, 177 Programme, 177 Symbole, keins fehlt. Gegen c527cd4 fehlt in beiden Dateien nur die Zeile von 1Password. `build.ps1 -Test` und `Tests.exe paket`: ohne Fehler, 8685 bestanden, 0 fehlgeschlagen, geprüft in einer Kopie des Commits 9602cee. Ein Lauf davor stürzte in `Paketablauf` ab, während eine andere Sitzung denselben Test laufen ließ. Beide schreiben unter `HKCU\Software\WUT-Test\Paket`, deshalb diese Tests nie gleichzeitig starten. Kein Test nennt 1Password oder erwartet eine feste Programmanzahl.
- **Nicht geprüft:** Voller Kerntest (läuft nach dem Push auf GitHub), Bildtests und Import einer Datei mit der alten Kennung im laufenden Fenster (nur im Code gelesen).
- **Schritte für Nils:** Keine für 1Password, die Änderung kommt mit dem nächsten Release.
- **Commits:** 37bb1cf Programs: remove 1Password and Microsoft 365; e4bb5f4 Programs: keep Microsoft 365, only 1Password is removed; 9602cee Programs: take out AirDeck entries committed too early (Zeilen einer anderen Sitzung waren kurz mit drin); 9158187 Session log: remove 1Password from the program list; danach Program rules: keep Microsoft 365 as an exception
