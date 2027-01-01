# Honest results on the "Program updates" page

**As of:** 01-01-2027 02:35:16

- **Topic:** WUT 0.10.1 reported success on the "Program updates" page, but the same programs stayed in the list. Meant for 0.10.2, not published yet, the version number is unchanged.
- **Cause:**
  - **No matching update:** For Bonjour (3.0.0.10 → 3.1.0.1) and Epic Games Launcher (0.139.0 → 1.3.210.0) `winget upgrade` ends with 0x8A15002B (no applicable update). WUT used one list of good codes for installing and updating, so this counted as success.
  - **Different version numbers:** Adobe Express Photos was really updated (6.7.5.0 → 6.11.11.0), but the package source calls the version 2026.1202.658.0. TailRemote 2.6.1 from GitHub enters itself as 2.6.0. Both are offered again forever.
  - **WinGet updated in the middle of a run:** Right after the update of `Microsoft.AppInstaller`, Windows could not access `winget.exe` for a moment (error 1920). The next program, AutoHotkey, failed because of that.
- **Solution:**
  - **Update codes:** For an update only code 0 is a success. 0x8A15002B and 0x8A150061 (already installed) now say that WinGet offers the version but has no matching update and that nothing was changed. There is no history entry, and the program does not stay queued. Installing and the installation package keep the old list of codes.
  - **Check after every update:** WUT asks WinGet for the same table the page is made from, about one second per program. If exactly this version is still offered, the result says which version the program reports instead, and so does the history. This also covers code 0 with an unchanged version. For GitHub programs the uninstall entry is compared with the release. If only this check fails, the update still counts. If a program is listed twice, WUT makes no statement.
  - **"Already tried":** These programs are in a section of their own at the end of the page, with the reason. They can be checked to try again. "Select all" leaves them out, and the overview does not count them. If only such programs are left, the overview says "No new updates" instead of "Everything is up to date". The reason is part of the name for screen readers.
  - **Memory:** One value per program under `Updates` in WUT's settings, with the reason, the offered and the installed version. A newer offer or another installed version makes the program normal again. Any program can write there, so the value is only compared with the three exact parts. It is never shown or used in a command.
  - **Order and start:** `Microsoft.AppInstaller` always comes last in a run. Starting `winget.exe` is tried again up to four times (after 1, 2, 4 and 8 seconds), only for error 1920. This applies to every WinGet call with administrator rights, so also to the search after the run.
- **Changed files:** src/System.cs, src/MainWindow.cs, src/Pages.cs, tests/UpdateTests.cs (new), tests/PackageTests.cs, tests/Tests.cs
- **Tests:** Built without a warning. WinGet is a dummy, nothing was updated. New short run: `output\Tests.exe update-results`.
  - In a copy, eight parts of the solution were switched off one at a time. Each time the new tests failed (2 to 18 failures).
  - Now, one after the other: `update-results` 7659 passed, `unelevated` 8639, `winget` 17031, `leftovers` 9485, `update` 5708, 0 failed each. Program, setup and portable ZIP were built in a copy without a warning.
- **Not checked:**
  - No real update was run. Only the real table of WinGet was read.
  - The whole path of a GitHub update: only the comparison with the uninstall entry is tested.
  - The appearance (no picture tests, as requested) and the full test run. The built program was not started.
  - An installer that goes on in the background after code 0 can still report the old version at first. Then the program is under "Already tried" until the next search.
- **Steps for Nils:** None before the release. After it, Bonjour, Epic Games Launcher, Adobe Express Photos and TailRemote appear once more as normal updates, because nothing is remembered yet. After one more try they move to "Already tried".
- **Commit:** (local, not pushed) Program updates: honest results and a section for updates already tried
