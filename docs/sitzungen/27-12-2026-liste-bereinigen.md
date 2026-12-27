# Programmliste: 1Password und Microsoft 365 entfernt

**Stand:** 27-12-2026 04:33:53

- **Thema:** 1Password (`AgileBits.1Password`) und Microsoft 365 (`Microsoft.Office`) stehen nicht mehr in der Programmliste.
- **Ursache:** Seit Commit c527cd4 kommen nur kostenlose Programme in die Liste. 1Password braucht ein Abo, Microsoft 365 eine Lizenz. Nils hat entschieden, dass beide wegfallen.
- **Lösung:** Beide Einträge und ihre Symbole sind entfernt. Die Zuordnung von 1Password zum App-Paket in `src/Seiten.cs` diente nur dem Listeneintrag und ist auch weg. Die Liste hat jetzt 176 statt 178 Programme.
- **Alte Auswahlen:** War schon abgefangen, im Code nichts geändert.
  - Importierte Auswahl (.json): `Vormerken` übergeht unbekannte Kennungen und meldet „1 unbekannter Eintrag übergangen“. Der Rest wird vorgemerkt.
  - Eingebaute Profile (`daten/profile.json`) enthalten beide Kennungen nicht.
  - Die Auswahl für Paket und ISO wird nicht gespeichert, sie gilt nur, solange WUT läuft.
  - Fertige Installationspakete (.bat) und ISOs bringen ihre Befehle selbst mit. Sie laufen unverändert und installieren die beiden Programme weiter, wenn sie darin stehen.
- **Folge für installierte Programme:** 1Password als Store-/MSIX-App steht nicht mehr unter „Deinstallieren“, weil WUT solche Apps nur über die Programmliste findet. Normal installierte Fassungen stehen dort weiterhin.
- **Geänderte Dateien:** daten/programme.json, daten/icons.json, src/Seiten.cs, docs/sitzungen/27-12-2026-liste-bereinigen.md
- **Tests:** Beide JSON-Dateien mit Node gelesen: gültig, 176 Programme, 176 Symbole, keins fehlt. `build.ps1 -Test` ohne Fehler, `Tests.exe paket`: 8677 bestanden, 0 fehlgeschlagen. Kein Test nennt die Kennungen oder erwartet eine feste Programmanzahl.
- **Nicht geprüft:** Voller Kerntest (läuft nach dem Push auf GitHub), Bildtests und Import einer Datei mit den alten Kennungen im laufenden Fenster (nur im Code gelesen).
- **Schritte für Nils:** Keine. Die Änderung kommt mit dem nächsten Release.
- **Commits:** Programs: remove 1Password and Microsoft 365
