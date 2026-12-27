# Choose programs and tweaks directly for the installation package and Windows ISO

**As of:** 26-12-2026 12:19:24

## Topic
On the "Windows ISO" page it should be possible to choose tweaks and programs directly without queueing them first. Plus a menu item "Installation package" of its own above "Windows ISO". Comes in 0.8.0.

## Problem
- Package and ISO only took what was queued at the bottom right.
- But what this PC already has cannot be queued: installed programs are disabled, and a click on an active tweak undoes it. Exactly that is mostly what one wants again on a new PC.

## Solution
- New page "Installation package" in the group "Windows" with an icon of its own: choose and save as a .bat.
- Both pages use the same list: programs and tweaks by groups, with search, collapsible, with the number of chosen entries. For the package, Windows apps to remove are added, the ISO still has its own option for that.
- Whether installed or active does not matter, nor does a running check or a silent WinGet. Only what is technically impossible is disabled. It is at the end of the group with the reason.
- Every page has its own selection, separate from the job at the bottom right. It changes nothing on the PC, stays when changing the page and is gone after closing.
- "Add queued entries" copies the job into the selection and states what does not fit. "Clear selection" resets.
- The link in the popup is now called "Add to installation package" and leads to the new page. There is only one way to save left.
- The two switches for queued items on the ISO page are gone, there it now says "3. Programs and tweaks".
- A tweak always goes in as "switch on", with the values from the tweak list and never with those of this PC.

## Decisions
- The two modes for Windows Update can be chosen on both pages, so now also for the ISO. Only one applies at a time.
- The groups are collapsed at first.
- The order in the result is fixed: programs, Windows apps, tweaks, mode for Windows Update.

## Changed files
- New: src/Zusammenstellung.cs, tests/AuswahlTests.cs
- src/IsoSeite.cs, src/Paket.cs, src/Seiten.cs, src/Unten.cs
- tests/PaketTests.cs, tests/Tests.cs, tests/ZugangTests.cs
- README.md, README.de.md, webseite/changelog.html, webseite/de/neuerungen.html

## Tests
- Build without a warning, core checks: 37398 passed, 0 failed.
- New: everything possible can be chosen during a running check, a loading error and when everything is installed, disabled ones with a reason, separation from the job and between the pages, taking over and clearing, an active tweak ends up as "switch on" with the values from the list, content of .bat and answer file, everything at once within Microsoft's limits.
- Picture runs `technik`, `technik-de`, `ablauf` and `zugang-technik` without errors. `ablauf` ran once, the other three a second time because the first attempt showed two errors in the tests: "Boxen" still used a value that no longer exists since the styles were removed, and "Dialoge" did not wait for the short message after taking over.
- Looked at pictures of both pages: German and English, smallest window, 200 % and high contrast. `pruefen.sh` passes, only the known placeholders are open.

## Not checked
- A real installation from the ISO and a real run of the .bat on another PC or in a VM.
- Real mouse and keyboard in the finished .exe, real screen reader, Windows scaling above 100 %.
- Website in the browser.

## Steps for Nils
- On both pages, choose something that is already installed or active here, and try out package and ISO in a VM.
- On the release, renew the app pictures of the website, the new menu item is missing in them.

## Commits
- 255be47 Installation package and Windows ISO: choose programs and tweaks directly on the page
- 893dcb5 Website and README: direct selection for package and ISO
