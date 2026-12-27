# Start from the ZIP and folder for temporary files

**As of:** 26-12-2026 23:08:16

- **Topic:** On another PC the "Programs" page showed "WinGet is not responding … (Code 0x80070003)". WUT had been started there directly from the portable ZIP. Not published yet, the version number is unchanged.
- **Cause:**
  - **Proven:** `winget export -o <file>` reports exactly that if the target folder is missing or the path has more than 260 characters.
  - **Not proven:** why the folder was missing on the other PC. The assumption was that Windows clears it away. In a measurement it stayed with `WUT-Data` as long as the program was running.
- **What Explorer does** (measured under Windows 11, `zipfldr.dll` 10.0.26100.9949, with a sample .exe of our own):
  - When opening the .exe in the ZIP it asks "Extract all", "Run" or "Cancel".
  - "Run" unpacks **only the .exe**, to `%TEMP%\<GUID>_<name>.zip.<three characters>\`, for example `…_WinUtilityTools-Portable.zip.a45`. The file `WinUtilityTools.portable` is missing there, so WUT took itself for "Single file".
  - If the program had already ended, the folder was gone afterwards.
  - `zipfldr.dll` also contains the template `Temp%1_%2\` and the choice of unpacking all files of the level or only the selected ones. When Windows 11 takes this way is not measured.
  - 7-Zip: prefix `7zO` is in the source code (`PanelItemOpen.cpp`). WinRAR: `Rar$EXa3040.42090` is in a report by ANY.RUN. The extension `.rartemp` is an assumption. We have not tried either program ourselves.
- **Solution:**
  - **Start from the ZIP:** WUT detects the folder at the very beginning, shows a hint about unpacking and exits. It creates nothing and changes nothing.
    - Only the folder counts, not the marker. The name must fit **and** it must be directly in a temp folder: that of any account, `Windows\Temp` or a moved temp folder of a signed-in account.
    - If there is already a `WUT-Data` from an earlier start, the hint names up to three of these folders to take along. Nothing is deleted.
  - **Temporary files:** Before every use WUT checks whether the folder is there and writable and the path stays short enough. If it is missing, it is created anew. Otherwise WUT uses a folder of its own in `Windows\Temp` to which only administrators and Windows have access. This applies to WinGet's list, installers and Windows ISO. Afterwards it is gone again.
  - **Program list:** Each of the four attempts gets a new file. If `WUT-Data` disappears in the middle of the run, the next attempt works.
  - **Message:** If only the check of what is installed fails, it now says so, with the addition that installing is possible anyway. So far that was not true because all check boxes were disabled. In this case they are now enabled, profiles can be loaded too. The successful search for updates counts as proof that WinGet works otherwise. If WinGet is missing or this fails too, it stays at "WinGet is not responding" and disabled check boxes.
  - **Backups:** WUT already stored the backup first and changed afterwards. This is now proven with tests, also for a `WUT-Data` that has disappeared and one that cannot be created. But earlier backups from a disappeared `WUT-Data` are lost.
- **Changed files:** src/Archivstart.cs (new), src/Programm.cs, src/Lage.cs, src/Kern.cs, src/System.cs, src/Iso.cs, src/Seiten.cs, tests/ZipstartTests.cs (new), tests/Tests.cs, README.md, README.de.md
- **Tests:** Built without a warning. Full core test once with the final code: 38890 passed, 0 failed (150 seconds). Quick run `ausgabe\Tests.exe zip`: 7456 passed, 0 failed.
  - The built `WinUtilityTools.exe` started once from the real ZIP, without admin rights and on an invisible desktop: The hint appeared, nothing was created in the folder, the settings in the registry stayed the same.
- **Not checked:**
  - The run with admin rights, also the fallback folder in the real `Windows\Temp`. Its rights are checked in a sample folder.
  - 7-Zip, WinRAR and other archivers. WUT does not detect any other than these two.
  - A different Windows account and a moved temp folder, only simulated.
  - Appearance of the new message. No picture tests, as requested.
- **Known limit:** If you choose an already installed program when the check has failed, WinGet may update it.
- **Steps for Nils:**
  1. On the next release, follow up on the website: `webseite/index.html` and `webseite/de/index.html`, line 41 each (portable version), add "unpack first".
  2. On the other PC, start the new ZIP once without unpacking and then unpacked.
- **Commits:** (local, not pushed)
  - Portable: ask to extract the ZIP first, keep the temporary folder usable
  - Session log: start from the ZIP
