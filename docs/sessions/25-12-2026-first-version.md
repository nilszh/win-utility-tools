# First version of Windows Utility Tools

**As of:** 25-12-2026 00:24:46

## Topic
Our own Windows program with functions similar to WinUtil, written completely from scratch, without copied code and without third-party libraries.

## Decisions
- C# with WPF on .NET Framework 4.8, built with the compiler from Windows
- Menu on the left, default style "Dark and technical" with turquoise, plus "Windows 11" and "Compact"; no orange
- Programs in six categories: Browser, Communication & media, Launchers, Tools, Development, Runtimes & drivers
- Icons only from the PC itself, otherwise a colored letter
- Backups are under HKLM so that only administrators can change them

## Problem, cause, solution
- The first GitHub build failed. Cause: Windows Server has no System Restore (rstrui.exe). The test skips this check there.
- NVIDIA App and AMD Software are missing in WinGet. They have a button to the manufacturer's page.
- BatteryHub, Sidekick Monitor and TailRemote only exist on GitHub. The installer is downloaded, compared with the checksum and opened.

## Changed files
All new: src/, daten/, tests/, build.ps1, start.ps1, .github/workflows/build.yml, README.md, LICENSE, docs/mockup/

## Tests
- 503 checks passed locally and on GitHub, among them backup and undo in a registry test area of its own
- User interface drawn in all three styles, usage flow clicked through automatically
- Not checked: start with administrator rights, real tweaks, installations, tools and the cleanup, start.ps1

## Steps for Nils
1. Test in a VM: apply and undo tweaks, install a program, clean up
2. Decide whether the repository becomes public. Only then do start.ps1 and the free download work.

## Open
Windows ISO creator

## Commits
- 5a4ae82 Test: Systemwiederherstellung fehlt auf Windows Server
- 54ff828 Windows Utility Tools: erste Version
