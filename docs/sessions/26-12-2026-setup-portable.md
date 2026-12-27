# Setup and portable version

**As of:** 26-12-2026 01:06:30

## Topic
Nils wished for a setup.exe to install and a portable version. Part of 0.7.0. So far there was only the single `WinUtilityTools.exe` and `start.ps1`.

## Solution
- **`WinUtilityTools-Setup.exe`** (written by ourselves, `setup/`): puts WUT into `%ProgramFiles%\Win Utility Tools`, enters it in the Start menu and under "Installed apps", on request with an icon on the desktop. Running it again updates. If something breaks off, the previous state is restored.
- **Uninstalling:** only removes what the setup created. Foreign files stay. Settings, logs and backups only on request.
- **Silent:** `/S`, folder with `/D=C:\Folder` at the end, for both. Return values: 0 good, 87 wrong arguments, 1602 canceled, 1603 error, 1605 not installed, 1618 WUT is still running.
- **`WinUtilityTools-Portable.zip`:** the same .exe with the marker `WinUtilityTools.portable` and a readme file in both languages. Everything of its own is in `WUT-Data` next to it, nothing in the registry or AppData. History and backups are separate per PC, settings apply everywhere. In a write-protected folder a clear message comes.
- **Settings:** The section "About this copy" shows the kind and where the data is.
- **Self-update:** works for all three kinds. For an installed WUT the version under "Installed apps" is adapted too.
- **Building and release:** `build.ps1` builds all three files and `SHA256.txt`, the workflow uploads them.
- **Website and README:** setup as the main download, below it portable version and single file.

### Own decisions
- The setup copies itself into the program folder as `Uninstall.exe`. So uninstalling also works after switching to 0.4.0 to 0.6.0.
- Installing only works on built-in drives with NTFS or ReFS and only where exclusively administrators may write. WUT runs with admin rights, otherwise someone could swap the .exe.
- A different folder only works after uninstalling. The setup rejects folders with foreign files.
- Shortcuts apply to all users. The desktop icon is preselected the first time, after that it stays as it is.
- Silent uninstalling always keeps the data. Backups of other Windows accounts also stay when the data is deleted.
- The portable version only switches back as far as 0.7.0 because older ones do not know the marker and would store on the PC.
- The identifier of a PC is a checksum of the Windows identifier and the account. Only in this form is it on the stick, two accounts on one PC are separate too.
- A WUT from `start.ps1` in `%LOCALAPPDATA%\Programs` stays untouched and uses the same settings as an installed one.
- The publisher under "Installed apps" is "nilszh", as in the license.

### Limit
The folder of the portable version is mostly writable for everyone. The note is in the readme file.

## Changed files
- **New:** setup/Setup.cs, setup/SetupFenster.cs, portabel/WinUtilityTools.portable, portabel/README - LIESMICH.txt, src/Lage.cs, tests/SetupTests.cs
- **Changed:** .github/workflows/build.yml, build.ps1, src/Autostart.cs, src/Fenster.cs, src/Iso.cs, src/Kern.cs, src/Programm.cs, src/Seiten.cs, src/Sprache.cs, src/System.cs, src/Wartung.cs, tests/Tests.cs, README.md, README.de.md, webseite (both start pages, both changelogs, stil.css)

## Tests
- 20120 quick checks passed, 0 failed. After that only a spacing on the uninstall page changed, for that the 4815 checks of `Tests.exe setup` and the picture runs `setup` and `setup-de` ran once more without errors.
- All eight picture runs. `technik-de` and `win-de` first reported 4 and 5 errors, all when using the gear with the space bar. Repeated individually, both passed with the same test file. Presumably another window took the keyboard focus, this is not proven for sure. The same spot is already in the log about Overwolf and Blitz.
- Breaking off before every single change while installing, updating and uninstalling, plus locked file, running WUT, foreign files, silent, two PCs, write-protected and updates of all three kinds, in English and German each.
- Found and fixed along the way: After breaking off at the very end, the uninstallation could not be started once more.
- The finished setup installed and removed in a temp folder with a sample key. Both files were the same as the built ones, nothing was left afterwards.
- A portable test copy (only with different lock names, without admin rights and without network) ran for 25 seconds. WUT's registry keys and AppData folders stayed unchanged.
- `sha256sum -c SHA256.txt` confirms all three files. `webseite/pruefen.sh` passes, only the known placeholders are open. Looked at the start pages in the internal browser, English on the desktop, German in phone width.

## Not checked
- A real installation with admin rights to `Program Files`, including Start menu, "Installed apps" and uninstalling from Windows.
- SmartScreen and a real USB stick on two PCs.
- The changed workflow on GitHub.
- An update through the real GitHub.

## Steps for Nils
In a virtual machine:
1. Start `WinUtilityTools-Setup.exe`, install and open WUT from the Start menu.
2. Look at name, version, icon and size under "Installed apps".
3. Start the setup once more, once with WUT open and once closed.
4. Put a file of your own into the program folder and uninstall WUT from Windows. The file must stay.
5. Unpack the ZIP onto a USB stick, start it on two PCs and compare the history.

The download links on the website and in the READMEs are only right once 0.7.0 has been published on GitHub. So only update the website after that.

## Commits
- 929bc7d Add a setup and a portable version, self-update for all three kinds
- ac18b2d Website and README: setup as main download, portable version and single file

Only local on `main`, not pushed.
