# Uninstall: "Installed on" and sorting by date

**As of:** 26-12-2026 01:35:02

## Topic
Nils wished for the installation date on the "Uninstall" page. Part of 0.7.0. Clarified along the way: Where do the 17 files `wut-<32 characters>.json` in the temp folder come from?

## Solution
- **Date per entry:** "Installed on DD-MM-YYYY" small below the name, in "kompakt" next to it. It is also in the details in the popup and in the confirmation.
- **Source:** `InstallDate` in three notations (YYYYMMDD, seconds since 1970, M/DD/YYYY). Impossible dates, dates before 1995 and in the future do not count.
- **Fallback:** last change of the uninstall key, only read, labeled "Last changed on". For combined entries the oldest usable `InstallDate` applies.
- **Store apps:** installation time from the package management of Windows, otherwise the last change of the package folder. Without any source nothing is shown.
- **Sorting:** "Name" or "Newest first" next to the search box, preset name. The choice stays stored, also portable. An entry without a date is at the end, on the same day the name applies. Search, check marks and queued items stay.
- **Usage:** Tab and Enter work, screen readers learn the chosen order and the date per program.

### Temp files
- **Cause:** The file is the program list that WinGet writes for WUT. If the process ends while WinGet is still working, WinGet only writes it afterwards, and nobody deletes it. All 17 come from test runs on 25-12-2026 between 16:51 and 23:02, the logs show that. Anyone closing WUT while loading could cause the same.
- **Fixed:** On exit WUT stops this WinGet (it only reads) and deletes the file.
- The 17 existing files are still there.

### Own decisions
- Without an `InstallDate` in any of the combined entries, the newest change applies, matching "last changed".
- The limits 1995 and future also apply to the fallback.
- The vendor stays only in the details so that the rows stay calm.

### Limits
- For Store apps Windows states the day on which the current version was installed. After an update of the app that is the day of the update.
- Some programs set `InstallDate` anew on an update.
- If WUT is ended by force (Task Manager, crash), a temp file can still be left behind. The portable version clears it away on the next start.

## Changed files
- **New:** tests/DatumTests.cs
- **Changed:** src/System.cs, src/Seiten.cs, src/Kern.cs, src/Unten.cs, src/Stil.xaml, tests/Tests.cs, webseite/changelog.html, webseite/de/neuerungen.html

## Tests
- 20330 quick checks passed, 0 failed. New: all notations, invalid dates, fallback, combined entries, Store apps, order, details, both languages.
- All eight picture runs without errors, at most four at once. New: date, sorting with search and queued items, Enter key, screen reader, language change, smallest window, storing in the registry and the portable file.
- In the first attempts two new checks failed. They counted the letter in the substitute icon and an empty version field as well. The checks were corrected, not the page.
- `ablauf-de` failed once at the confirmation without a restore point. The older test waited a fixed 400 ms, presumably too short with four runs at once. It now waits for the state, like the line below it since 13f3a6c, and additionally checks that nothing is changed before. After that both flows passed.
- Temporary file: A test process of our own ends before the foreign program writes. Without the correction the file is left behind, with it not. After all runs there were still exactly 17 files in the temp folder.
- Speed on this PC: Reading the 316 uninstall entries takes about 35 to 50 ms, the change times make up at most 6 ms of that. The Store apps load in the background, 40 packages need 0.2 to 0.5 seconds.
- Looked at pictures in all three styles, also in the smallest window. Normal build 0.7.0 and `pruefen.sh` without errors, only the known placeholders are open.

## Not checked
- Finished .exe with a real mouse and keyboard, real screen reader, space bar on the new buttons, Windows scaling above 100 %.
- Store apps under a different administrator account. The date is presumably missing there.
- Really closing WUT while loading, only the simulated process is checked.
- Changelog pages in the browser.

## Steps for Nils
1. Look at the "Uninstall" page in the finished .exe and choose "Newest first" once.
2. You can delete the 17 files `wut-<32 characters>.json` in `%TEMP%`, WUT no longer needs them.
3. On the release, renew the app pictures of the website.

## Commits
- 13b5a9b Uninstall page: show install dates and sort by newest, clean up the WinGet export file on exit
- f6d7cef Website: install dates in the 0.7.0 changelog

Only local on `main`, not pushed.
