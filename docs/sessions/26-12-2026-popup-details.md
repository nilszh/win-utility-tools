# Popup of the queued changes: larger and with "Details"

**As of:** 26-12-2026 00:13:58

## Topic
The popup at the bottom right should be a little larger and show for each entry what the change does. Part 1 of 4 for 0.7.0.

## Cause
The popup only stated the name and kind of the change. There was only an explanation in the confirmation, in varying detail depending on the kind and often only technical.

## Solution
- Popup wider (430, in kompakt 384) with larger type and more spacing. Long lists scroll. In the smallest window it stays in view and becomes narrower.
- Button "Details" per entry: at the top simple words, below them smaller the technical details. This applies to installing, uninstalling, updates, Windows apps, tweaks, Windows Update, startup and cleanup.
- Popup and confirmation show the same explanation from the same function (`Erklaerung` in `src/Fenster.cs`).
- Expanded details stay open on redrawing, the focus is kept.
- For screen readers the button is called for example "Details of Brave" and reports expanded or collapsed. Space bar and Enter work.
- Short messages are next to the popup, above it when space is short.
- Tools and "Restore startup entry" start directly and are never in the popup. Their explanation is in the confirmation.
- Website: section 0.7.0 in both languages with a placeholder for the date, download version 0.7.0.

## Changed files
build.ps1 (two references to .NET libraries for screen readers), src/Direkt.cs, src/Fenster.cs, src/Seiten.cs, src/Stil.xaml, src/System.cs, src/Unten.cs, tests/Tests.cs, webseite/changelog.html, webseite/index.html, webseite/de/neuerungen.html, webseite/de/index.html

## Tests
- 17929 quick checks passed, 0 failed. New: explanations of all kinds in both languages.
- All eight picture runs without errors, `ablauf-de` only at the second attempt. New: expanding and collapsing, redrawing, many entries, smallest window.
- In the first attempt of `ablauf-de`, "frisch geholt, keine zweite Frage, Knopf gesperrt" failed. This older test has to catch a state of only 400 ms. Presumably the PC was too slow because of four runs at once. Repeated on its own everything passed, the test is unchanged.
- Looked at pictures in all three styles, plus normal build 0.7.0 and `pruefen.sh` without errors.
- Not checked: real mouse and keyboard in the finished .exe, real screen reader, Windows scaling above 100 %, really applying the changes, website in the browser.

## Steps for Nils
- Take a short look at the popup in the finished .exe.
- On the release, enter the date in both changelog pages and renew the app pictures of the website.

## Commits
- b2fd2d1 Popup: larger list of queued changes with a Details button per entry
- 12183da Website: 0.7.0 changelog and download version
