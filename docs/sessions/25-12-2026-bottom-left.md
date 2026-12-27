# Bottom left: version, popup and confirmation

**As of:** 25-12-2026 01:27:50

## Topic
At the bottom left there is now the version with an update menu, at the bottom right a popup with the queued changes floats. The bar at the bottom edge is gone. Before applying there is only one dialog instead of two.

## Solution
- **Version:** "WUT x.y.z" with state (Up to date, Update available, Checking …, Not checked). The menu offers update, search and "Older version …". Settings and overview use the same methods.
- **Older version:** GitHub releases without drafts and pre-releases, only with a matching .exe and checksum, with date. Downloading, checking, swapping and fallback go the same way as the self-update.
- **Limit 0.2.0:** v0.1.0 does not know `--nach-update`. After switching it would only report "already running" and would have no self-update back. So it is not offered (`Aktualisierung.Erste`).
- **Popup:** floats at the bottom right above the page (at first it sat on the left in the menu column, Nils wanted it on the right). The list expands upwards. As long as it is there, the page gets so much extra space at the bottom that everything below can be scrolled into view. Short messages appear next to it.
- **Confirmation:** shows everything with values and risks. The check mark "Create a restore point" is set every time it opens. Also applies to tools and undo. If the point does not work, it only continues after "Continue anyway", as before.
- **Keyboard:** The focus returns after menu and dialog. Esc closes menu, dialog and popup. A held Enter key does not confirm the dialog that has just opened.
- Project name and name of the .exe are only in `Aktualisierung.Id` (src/Wartung.cs) in the program code.

## Changed files
src/Unten.cs (new), src/Fenster.cs, src/Seiten.cs, src/Stil.xaml, src/System.cs, src/Wartung.cs, tests/Tests.cs, README.md

## Tests
- 652 checks passed, plus the runs technik, win and kompakt (light and dark) without errors
- Releases and restore points are invented in the tests. Only sample items are confirmed.
- Not checked: a real switch to an older version, a real restore point through the new dialog, use with a real keyboard and mouse

## Steps for Nils
You approve the push and version yourself. Then try "Older version …" and the update back once.

## Commits
- 91e5b03 Bottom left: add version menu, pending changes popup and a single confirmation
- 1d91fc7 Move the pending changes popup to the bottom right
