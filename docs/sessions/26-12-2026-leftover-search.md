# Leftover search after uninstalling

**As of:** 26-12-2026 22:46:39

- **Topic:** So far WUT only uninstalled programs. What the uninstaller left behind stayed on the PC.
- **Occasion:** Planned for 0.9.0. Not published yet, the version number is unchanged.
- **Solution:** The dialog before uninstalling now has the check mark "Look for leftovers afterwards" (preselected, not for Store apps).
  - **Remembering:** Before uninstalling, WUT remembers name, vendor, folder and program files from the uninstall entry. Afterwards the entry is gone.
  - **Searching:** only when the entry is really gone and detached uninstallers are finished. The search covers program and data folders, Start menu, desktop, software keys, App Paths, startup, services, scheduled tasks and firewall rules. The search only reads, runs in the background and can be cancelled.
  - **Selecting:** Only what surely belongs to the program is preselected. Folders with settings or saved games have a hint.
  - **Deleting:** only with a fresh restore point. If it does not work, nothing is deleted, there is no "Continue anyway". After that the search runs once more, and only what it finds again is deleted.
  - **Bringing back:** Folders and shortcuts go to the recycle bin, never away for good. Registry keys, services, tasks and firewall rules are backed up first and can be brought back through the history, services and rules take effect after a restart. What cannot be backed up is only shown.
  - **Deletion broken off:** If deleting a key breaks off in the middle, WUT writes it back at once. The backup only disappears if everything is demonstrably the same again afterwards. Otherwise it stays and is in the history. Bringing back then only adds what is missing and overwrites nothing.
  - **Safety:** A block list protects Windows, Microsoft and collective folders. Short or general names (also `D:\Tools` with a `tools.exe`), folders of common vendors and everything a still installed program uses never count as safe. Linked folders (junctions) and linked keys are rejected. Uninstall entries that only the user can write never lead to protected places.
- **Changed files:** src/Reste.cs (new), src/ResteSeite.cs (new), src/Autostart.cs, src/Fenster.cs, src/Kern.cs, src/Seiten.cs, src/System.cs, tests/ResteTests.cs (new), tests/Tests.cs, README.md, README.de.md
- **Tests:** Built without a warning. Full core test once with the final code: 38442 passed, 0 failed (142 seconds). Quick run: 8180 passed, 0 failed.
  - Newly checked: names, block list, matches, neighboring programs, junctions, backup and reading back, deleting and bringing back sample keys, deletion broken off in the middle with and without successful writing back, collective folders with a general name, recycle bin with a sample folder of our own, tasks (only checked by Windows, nothing created), selection window invisible. Quick run for it: `ausgabe\Tests.exe reste`.
  - Read-only at real places: 107 ms per program on average, at most 347 ms.
- **Not checked:**
  - A real uninstallation with a search afterwards and a real restore point.
  - The run with admin rights.
  - Really deleting and bringing back services, firewall rules and tasks, also the effect after a restart.
  - A switched-off or full recycle bin, only simulated.
  - Appearance, keyboard and scaling of the window. No picture tests, as requested.
- **Known limits:**
  - There is no search for Store apps, in folders of other programs (e.g. games in Steam) and in other Windows accounts.
  - Folders and keys with names of Microsoft or Windows are never offered.
  - If a program with the same name is still installed, the search is skipped.
  - Drivers, services with an account of their own and tasks with stored sign-in are only shown. In the portable version this applies to all services, rules and tasks.
  - Keys over 2 MB are not deleted.
- **Steps for Nils (only in the VM):**
  1. Uninstall a program with leftovers, leave the check mark set, look at the preselection and delete.
  2. Check whether the restore point is there, the folders are in the recycle bin and the rest is in the history.
  3. Bring back a service, a firewall rule and a task through the history, restart and check.
  4. Switch off system protection and try again. Nothing may be deleted.
  5. Cancel a search, use the window only with the keyboard and look at it at 150 % scaling.
- **Commits:** (local, not pushed)
  - Uninstall: look for leftovers afterwards and delete them safely
  - Session log: leftovers after uninstalling
