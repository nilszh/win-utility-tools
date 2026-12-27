# Program list: 1Password removed

**As of:** 27-12-2026 04:42:25

- **Topic:** 1Password (`AgileBits.1Password`) is no longer in the program list. Microsoft 365 (`Microsoft.Office`) stays in it as an intended exception.
- **Cause:** Since commit c527cd4 only free programs go into the list. 1Password needs a subscription. Microsoft 365 needs a license of its own and was also removed at first (37bb1cf). Nils wants to keep it, so it is in the list again as in c527cd4.
- **Solution:** Entry and icon of 1Password are removed. The mapping to the app package in `src/Seiten.cs` only served the list entry and is gone too. The list now has 177 instead of 178 programs.
- **Old selections:** Were already handled, nothing changed in the code.
  - Imported selection (.json): `Vormerken` skips unknown identifiers and reports "1 unknown entry skipped". The rest is queued.
  - Built-in profiles (`daten/profile.json`) do not contain 1Password.
  - The selection for package and ISO is not stored, it only applies as long as WUT is running.
  - Finished installation packages (.bat) and ISOs bring their commands themselves. They run unchanged and still install 1Password if it is in them.
- **Consequence for installed programs:** 1Password as a Store/MSIX app is no longer under "Uninstall" because WUT only finds such apps through the program list. Normally installed editions are still there.
- **Changed files:** daten/programme.json, daten/icons.json, src/Seiten.cs, CLAUDE.md (exception for Microsoft 365), docs/sitzungen/27-12-2026-liste-bereinigen.md
- **Tests:** Both JSON files read with Node: valid, 177 programs, 177 icons, none missing. Compared with c527cd4 only the line of 1Password is missing in both files. `build.ps1 -Test` and `Tests.exe paket`: without errors, 8685 passed, 0 failed, checked in a copy of commit 9602cee. A run before that crashed in `Paketablauf` while another session was running the same test. Both write under `HKCU\Software\WUT-Test\Paket`, so never start these tests at the same time. No test names 1Password or expects a fixed number of programs.
- **Not checked:** Full core test (runs on GitHub after the push), picture tests and import of a file with the old identifier in the running window (only read in the code).
- **Steps for Nils:** None for 1Password, the change comes with the next release.
- **Commits:** 37bb1cf Programs: remove 1Password and Microsoft 365; e4bb5f4 Programs: keep Microsoft 365, only 1Password is removed; 9602cee Programs: take out AirDeck entries committed too early (lines of another session were briefly in it); 9158187 Session log: remove 1Password from the program list; then Program rules: keep Microsoft 365 as an exception
