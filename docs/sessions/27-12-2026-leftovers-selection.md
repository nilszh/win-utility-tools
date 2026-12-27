# Choose leftovers one by one, remove AirDeck without a window

**As of:** 27-12-2026 21:26:00

- **Topic:** After uninstalling, WUT should show what is left and where, and let every part of it be chosen on its own. AirDeck should be removed without opening its window. Test build 0.10.0, not published.
- **Before:**
  - A leftover folder or registry key could only be deleted as a whole.
  - WinGet uses `QuietUninstallString` by itself (`UninstallFlow.cpp`, version 1.30.320) and falls back to `UninstallString`. AirDeck has no quiet entry, so its window opened.
- **Removing without a window:**
  - `src/SilentUninstall.cs` holds a fixed list, so far only AirDeck with `--uninstall --silent` from its source code. No switches are guessed.
  - Name, install folder and command of the uninstall entry must match exactly, and the path must not contain a link. Otherwise, or if WUT runs under another account, WinGet removes it as before.
  - The file belongs to the user, so it is only started through `Unelevated.Start`, never with administrator rights.
  - WUT waits up to 10 seconds for the entry to disappear. If it stays, WUT says that the program may still be running. There is no second try with a window.
  - The uninstaller deletes itself a few seconds later. The leftover search waits up to 10 seconds for that.
- **Choosing:**
  - Sections "Files and folders", "Registry entries" and "Services, tasks, and firewall rules" with full paths, each split into "Clearly belongs to it" and "Unsure".
  - Folders and keys can be expanded down to single files and values. Contents are read only then, at most 200 lines per level. The rest has one common check mark.
  - A partly chosen folder shows a dash. "Select all" and "Deselect all" exist overall and per section. Count and size are always visible.
  - Only what clearly belongs to the program is preselected. The warning stays visible as soon as something unsure is chosen. Entries that are only shown can't be chosen.
- **Deleting:**
  - Right after the search WUT remembers a fingerprint of every file, folder, key and value. Only what still matches is deleted. New, changed or protected things and links stay and are listed.
  - Files and folders go to the Recycle Bin. Chosen keys and values of one leftover go into one backup in the history. The backup format is unchanged, so old backups can still be read.
  - The new search right before, the block list, the check for other programs and the restore point apply to parts as well.
- **Changed behavior:** A chosen folder that contains a link, or something new or changed, no longer goes as a whole. The unchanged parts go, the rest stays and is reported.
- **Changed files:** src/SilentUninstall.cs (new), src/LeftoverParts.cs (new), src/Leftovers.cs, src/LeftoversPage.cs, src/Pages.cs, src/Style.xaml, src/System.cs, tests/LeftoversTests.cs, tests/LeftoverPartsTests.cs (new), README.md, README.de.md
- **Tests:** Built without a warning. One after the other: `leftovers` 8879 passed, `winget` 16889 passed, `unelevated` 8497 passed, 0 failed each. Programs, folders and keys are samples, launches and the restore point are simulated.
- **Not checked:**
  - AirDeck was not really removed. Its real uninstall entry was only read and matches the list.
  - Deleting with a real restore point and administrator rights. The Recycle Bin is simulated in the new tests, except for one case in which nothing may be moved.
  - The appearance (no picture tests, as requested) and the full core test.
- **Test build:** `output\WinUtilityTools.exe` was locked by an open WUT. The build is in `output\0.10.0`, made from a copy of the same files.
- **Steps for Nils:** Close the open WUT, start `output\0.10.0\WinUtilityTools.exe` and try it with a program that is no longer needed.
- **Commits:** (local, not pushed)
  - Uninstall: choose leftovers one by one, remove AirDeck without a window
  - Session log: choosing leftovers
