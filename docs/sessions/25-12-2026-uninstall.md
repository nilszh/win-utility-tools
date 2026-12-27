# Uninstall page, installed programs grayed out, sorting A to Z

**As of:** 25-12-2026 01:07:03

- **Topic:** New page "Uninstall" for all programs of the PC. The "Programs" page only installs now, installed programs are grayed out there. Lists are sorted from A to Z.
- **Problem:** Removing only worked through a checkbox in the program list and only for programs that are in it.
- **Cause:** Removal went through the WinGet identifier. Many programs have none, and two versions of a program can share one.
- **Solution:**
  - The list comes from the three uninstall keys. Only the same name, same version and same vendor count as one program.
  - Removal always uses `winget uninstall --id "ARP\…" --exact`, without a source. This identifier means exactly one entry, even if the program has a WinGet identifier.
  - WinGet partly guesses the package identifier by name only: For BatteryHub by krisgfx9 it reports `DORON177.BatteryHub`, a foreign program. So the package identifier is never used for removing. App packages are no longer matched by display name either.
  - Only a fixed set of characters is allowed. Everything else appears as "Can't be removed", as do entries with `NoRemove` or without an uninstall command.
  - A program only counts as done when its entry is gone. WUT waits up to 60 seconds for that because some programs open a window of their own.
  - Programs from our own list that are installed as an Appx package (Xbox, Claude, Windows Terminal) are on the page too.
  - What WinGet does not match counts as installed if the name matches exactly.
  - Sorting uses the Windows function `CompareStringEx` for German, numbers count as a number.
- **Changed files:** src/Kern.cs, src/System.cs, src/Seiten.cs, src/Stil.xaml, tests/Tests.cs, README.md
- **Tests:** 572 checks passed, plus the picture runs for all three styles without errors. Checked read-only: `winget list` finds every entry of the test PC exactly once through its ARP identifier.
- **Not checked:** Really uninstalling, also not that of Appx packages. Windows on ARM.
- **Steps for Nils:** Remove an unimportant program through "Uninstall". Then set the version and publish.
- **Commit:** 76e9ec7 Add Uninstall page, gray out installed programs, sort everything A to Z
- **Commit:** 981ee5a Uninstall: never match programs by name alone
