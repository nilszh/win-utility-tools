# Name the programs that block an installer

**As of:** 27-12-2026 15:12:00

- **Topic:** An update of Git through WUT failed because bash.exe, tail.exe and sed.exe were running. WUT only showed the path of the installer log and the code 0x8A150006. Also, the icon of AirMirror was missing. Not published yet, the version number is unchanged.
- **Cause:**
  - WUT took the last line of WinGet's output as the message. If an installer fails, that is the line with the log path.
  - The image address of AirMirror returns 404, the file is no longer in its repository.
- **Solution:**
  - **Git:** WUT reads the log and names the programs, sorted, without duplicates and PID: "Git is being used by: bash.exe, sed.exe, tail.exe. Close these programs and try again. (code 0x8A150006)". WUT does not end other programs.
  - **Other Inno Setup installers:** "These programs are using files that need to be replaced: …". Only if the log also says "Some applications could not be shut down.", because Inno Setup lists programs that it could close as well.
  - **Nothing found:** WinGet's own sentence with the code, below it "Installer log: <path>".
  - **WinGet translates its output**, so WUT recognizes the line by the path and not by the English sentence. The messages in the logs are not translated (source code of Git for Windows and Inno Setup).
  - **Reading safely:** only `.log` files directly in WinGet's `DiagOutputDir`, at most 2 MB, no network paths. The final path of the opened file is checked, so links and junctions are rejected. Names are limited in number and length, control characters are removed. If reading fails, the normal message stays.
  - **AirMirror:** the icon now comes from `assets/AirMirror.ico` in its repository. All 21 image addresses on GitHub in `data/icons.json` were checked with HEAD requests, only this one was dead.
- **Unchanged on purpose:**
  - Uninstalling uses the same message, but WinGet names no log there.
  - The install package shows WinGet's output directly in its window and does not have this problem.
  - MSI and other installers: no message that proves reliably what blocks them.
- **Changed files:** src/InstallerLog.cs (new), src/System.cs, data/icons.json, tests/InstallerLogTests.cs (new), tests/Tests.cs
- **Tests:** Program, setup, portable ZIP and tests built without a warning.
  - With the old message the new tests failed. Now `output\Tests.exe winget`: 16722 passed, 0 failed. `unelevated`: 7852 passed, 0 failed.
  - Simulated are: Git and Inno Setup logs, duplicates, retry, encodings, empty, missing, too large and locked log, foreign and network paths, junction, German and English WinGet, both languages of WUT.
  - Real Git logs of failed updates gave the right message. WUT's decoder read the new icon with 64 pixels.
- **Not checked:** a real failing update in the WUT window, the appearance (no picture tests, as requested) and the full core test (GitHub does that after the push).
- **Steps for Nils:** none. To see it: keep Git Bash open and update Git through WUT.
- **Commits:** (local, not pushed)
  - Programs: name what blocks a failed installer
  - Icons: new address for AirMirror
  - Session log: blocked installers
