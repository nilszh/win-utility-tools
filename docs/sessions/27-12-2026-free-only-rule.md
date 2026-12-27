# Regel: nur kostenlose Programme

**Stand:** 27-12-2026 04:04:01

- **Thema:** In die Programmliste kommen nur komplett kostenlose Programme. Ausnahme sind große, bekannte Programme mit kostenloser Nutzung ohne Zeitlimit, z. B. AnyDesk für private Nutzung.
- **Ursache:** Es wurde ein Programm vorgeschlagen, das nur drei Tage testbar ist und danach Geld kostet. Das Formular nannte dazu bisher keine Regel.
- **Lösung:** Das Formular für Programmvorschläge nennt die Regel auf Englisch und Deutsch, fragt in einem Pflichtfeld „Is it free?“ und hat ein zweites Pflichtkästchen. `CLAUDE.md` hat einen Abschnitt „Programme in der Liste“ mit derselben Regel.
- **Geänderte Dateien:** .github/ISSUE_TEMPLATE/program-request.yml, CLAUDE.md, docs/sitzungen/27-12-2026-kostenlos-regel.md
- **Tests:** Aufbau und Einrückung des Formulars gegen die vorhandenen Felder gelesen, `id`-Werte sind eindeutig, `git diff --check` ohne Meldung.
- **Nicht geprüft:** Kein YAML-Parser lief. Ob GitHub das Formular richtig anzeigt, zeigt sich erst nach dem Push.
- **Schritte für Nils:**
  1. Nach dem Push das Formular auf GitHub einmal öffnen und ansehen.
  2. Entscheiden, ob vorhandene Programme, die nicht komplett kostenlos sind, in der Liste bleiben. Hier wurde keines geändert.
- **Commits:** Program requests: only accept free programs
