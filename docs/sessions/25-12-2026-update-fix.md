# Wrong entries in program updates

**As of:** 25-12-2026 01:12:26

## Problem
BatteryHub 1.1.5 (GitHub krisgfx9) was up to date, still the page offered 2.1.2. That is the version of the foreign package DORON177.BatteryHub. Updating would have installed a different program.

## Cause
WinGet does not know BatteryHub and matches it by name and vendor. The vendors are called "BatteryHub contributors" and "Battery Hub contributors", WinGet apparently takes that for the same.

## Solution
- The three programs with a `github:` identifier are detected by the uninstall key or by the exact vendor with name. The identifying marks are in `GitHubUpdates.Kennzeichen` in src/System.cs. A new GitHub program needs an entry there, otherwise a test fails.
- WinGet rows that mean such an entry are dropped. The real foreign Battery Hub stays. When in doubt no update appears.
- Updates of these programs come from GitHub: only for installed ones, at the same time, at most 12 seconds. Only a newer version with a matching installer and checksum is shown.
- If GitHub does not work, the rest of the list stays and a hint names the programs not checked.

## Changed files
src/System.cs, src/Seiten.cs, tests/Tests.cs

## Tests
- 604 checks passed, plus the three runs technik, win and kompakt without errors
- Only read with real data: BatteryHub no longer appears, GitHub was reachable
- Not checked: a real update through GitHub and an installed Sidekick Monitor. Its key is calculated from the appId, the calculation matches the WinGet manifest for the foreign Battery Hub.

## Steps for Nils
None. You approve the push and version yourself.

## Commits
- faab1d3 Program updates: stop matching GitHub programs to unrelated WinGet packages
