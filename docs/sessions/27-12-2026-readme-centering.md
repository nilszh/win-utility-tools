# Readme: Kopf zentriert

**Stand:** 27-12-2026 04:33:48

- **Thema:** Der Kopf der Readme soll auf GitHub mittig stehen.
- **Lösung:** In beiden Sprachen steht alles vom Logo bis zum Beschreibungssatz in `<div align="center">`. Leerzeilen um den Inhalt sorgen dafür, dass GitHub das Markdown darin weiter umsetzt. Listen, Codeblöcke und Anleitungen bleiben linksbündig. Texte, Links und Badges sind unverändert.
- **Geänderte Dateien:** README.md, README.de.md, docs/sitzungen/27-12-2026-readme-zentrieren.md
- **Tests:** Beide Dateien mit GitHubs Markdown-Schnittstelle umgesetzt: Überschrift, Sprachumschalter, Badges und Links kommen im zentrierten Block als HTML an, der Block endet vor „Get started“ bzw. „Starten“. `git diff --check` ohne Meldung, Zeilenenden weiter LF.
- **Nicht geprüft:** Die Ansicht auf der GitHub-Seite selbst, sie ändert sich erst nach dem Push.
- **Schritte für Nils:** Nach dem Push die Startseite des Repos einmal ansehen.
- **Commits:** Readme: center the header
