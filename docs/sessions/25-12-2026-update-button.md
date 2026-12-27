# Update button at the bottom left (0.6.0)

**As of:** 25-12-2026 23:39:14

## Topic
A new version of WUT could only be searched for through the version menu or the settings. If one was found, only a short message appeared. Nils wanted a button right next to the version and, on a find, immediately the question whether to install it.

## Solution
- **Button:** round, with a circular arrow, between version and menu arrow. It is next to the version button in the same box, not inside it. So a click on it does not open the menu. With Tab it comes after the version and before the three links.
- **During the search:** The arrow turns (not if animations are off in Windows), the button is disabled, below it says "Checking …". After that the button gets the keyboard focus back.
- **Popup on a find:** states the new and the running version, plus the hints about checksum and restart, a queued job that would be lost, and the text of the release. Buttons "Install now" and "Later", Esc counts as "Later".
- **Install now:** the same way as before in `Wechsle`, with a fresh request and checksum, only without the second confirmation.
- **One way for all:** Button, menu item and settings call the same method `SucheUpdate(true)`. The search on start still only shows the state.
- **Never two popups:** If a dialog is already open at the end of the search, also a file picker of Windows, only the short message comes. If changes are being applied, only the state at the bottom left changes.

### Own decisions
- The button has a surface of its own and a fine edge so that it can be recognized as a button without hovering.
- During the search the disabled button stays fully visible, otherwise the turning arrow would be pale.
- "Install update to …" in the menu and "Update now" still ask with the existing dialog.
- The READMEs do not mention the search and stay unchanged.

## Changed files
src/Unten.cs, src/Seiten.cs, src/Fenster.cs, src/Stil.xaml, tests/Tests.cs, webseite/changelog.html, webseite/de/neuerungen.html, webseite/bilder (6 images `-060`, the cropped ones do not show the area and stayed the same)

## Tests
- 10531 checks passed, 0 failed. All eight picture runs (technik, win, kompakt, ablauf, also with `-de`) without errors.
- `ablauf-de` reported five errors in one of four passes. The first was "Punkt kommt vor der Änderung", the others followed from it. This older test waits a fixed 600 ms for the result, which is not always enough under load. Two repetitions, one of them under the same load, were free of errors. The test is not changed.
- Newly checked, in both languages: found, nothing found, error, "Later", Esc, "Install now" (dummy, failed and succeeded), double click, menu and settings, start without a popup, open dialog and running application of changes during the search.
- In every style, light and dark, in the smallest window: space next to text and menu arrow, separate click areas, name and keyboard.
- The round button has the same name as the menu item and the button in the settings. So that the existing tests still mean exactly these two, their helper functions skip the round button. The check of the tab order additionally contains it.
- GitHub was replaced by the small web server on this PC in all runs.
- `webseite/pruefen.sh` passes, the new pictures were looked at.

## Not checked
- A real search at GitHub and a real update.
- Use with a real mouse and keyboard, screen reader, Windows scaling above 100 %.
- The file picker of Windows being open during the search.

## Steps for Nils
After the release of 0.6.0, click the button once. Expected is the message "You have the latest version." The popup only appears when there is a newer version.

## Commits
- 7df72e4 Version area: add a round button that checks for updates, and ask right away whether to install a new version
- d1c951d Website: update button in the 0.6.0 changelog
- fe6e8e1 Website: app screenshots with the update button
