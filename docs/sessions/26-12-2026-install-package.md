# Installation package and programs in the ISO

**As of:** 26-12-2026 04:57:53

## Topic
Queued programs, tweaks and apps should be storable as a finished .bat that runs on another PC without WUT. The same programs should also come directly after an installation with our own ISO. Part of 0.7.0.

## Solution
One generator for both: `src/Paket.cs` looks up the queued identifiers in the built-in lists, `src/Paket.ps1` is the template with the procedure. Commands for WinGet, removing apps, services, registry values and setting up WinGet come from the same places as in WUT.

### The .bat
- One readable file: comment header, a short batch part in pure ASCII, then PowerShell. No `EncodedCommand`.
- Shows what it does, asks once (`/S` skips that), checks for Windows 11 and then gets admin rights.
- For the admin rights it puts a copy into the temp folder because network drives are missing in the elevated window. The elevated part checks the SHA-256 and runs exactly the checked bytes.
- Installs one after the other, skips existing things and continues after errors. Without internet or WinGet, tweaks and apps still run.
- Old registry values and the start type of the services go into a .reg file beforehand. If it cannot be written, the package changes nothing in the registry. For commands (hibernation) the log states the way back.
- Log and backup are under `%ProgramFiles%\WUT Package`, only administrators can write there.
- Never restarts the PC but only points it out.
- Return value: 0 everything fine, 1 something went wrong, 2 canceled, 3 not Windows 11.

### What does not go in
WUT shows it with a reason before saving.

| Kind | Reason |
|---|---|
| Programs from GitHub or straight from the manufacturer | WUT checks download and signature itself. Besides, their installers open windows of their own. |
| Startup, uninstalling, updates, cleanup | only concerns this PC |
| Undoing a tweak | needs the backup on this PC |
| Windows Update "Default" | already applies on a new PC |

Tools cannot be queued in WUT. Nor can programs already installed and tweaks already active, so they cannot go into the package.

### In the ISO
- New option "Install queued programs", off at first. Tweaks and apps stay with their own options and are not in it twice.
- The packed script is in short commands directly in the `Autounattend.xml` (section specialize). They store it under `%ProgramFiles%\WUT Package` and unpack it. A file from the medium is not needed, so it does not depend on the drive letter or on the tool for the stick.
- The last command of the first sign-in starts it in a window of its own. The sign-in does not wait for it.
- It waits up to 10 minutes each for internet and WinGet. As long as something is missing, the shortcut "WUT finish setup" stays on the desktop.
- `$OEM$` is dropped: According to Microsoft the folder is only copied with a configuration set, and then the whole content of the medium ends up on the PC.

### Own decisions
- The button is a link below "Apply" so that this button stays the most important one.
- If WinGet reports "installed, restart needed" (0x8A150109), that counts as success with a hint in the package. WUT itself still shows it as a message.
- If a different account confirms, the package warns because personal settings then end up there.
- Identifiers can no longer have a line break at the end, in WUT either.

## Sources
Read on 26-12-2026. Under `learn.microsoft.com/en-us/`:
- `windows/package-manager/winget/`: WinGet only comes after the first sign-in, command to trigger it
- `windows-hardware/customize/desktop/unattend/microsoft-windows-deployment-runsynchronous`, plus `-runsynchronouscommand-path`: system context, one after the other, at most 259 characters
- `windows-hardware/customize/desktop/unattend/microsoft-windows-shell-setup-firstlogoncommands`: with admin rights, before the desktop
- `windows-hardware/customize/desktop/wsim/distribution-shares-and-configuration-sets-overview`: `$OEM$`
- `windows-hardware/manufacture/desktop/windows-setup-automation-overview`: Windows takes over the answer file by itself

In addition `returnCodes.md` in github.com/microsoft/winget-cli and the ChangeLog of github.com/pbatard/rufus: Rufus does not ask about its own customizations if an answer file is already there.

## Changed files
- **New:** src/Paket.cs, src/Paket.ps1, tests/PaketTests.cs
- **Changed:** build.ps1, src/Fenster.cs, src/Iso.cs, src/IsoSeite.cs, src/Kern.cs, src/System.cs, src/Unten.cs, tests/Tests.cs, tests/ZugangTests.cs, README.md, README.de.md, webseite/changelog.html, webseite/de/neuerungen.html

## Tests
- First one after the other with low priority, after approval up to four picture runs at once with high priority.
- **Quick tests:** 39508 passed, 0 failed (before 38142).
- **Picture runs:** all 16 without errors, looked at pictures in all three styles. `ablauf-de` broke off once because it wrote the same picture file at the same time as `ablauf`. Repeated on its own without errors.
- **The .bat really run, but simulated:** WinGet is a dummy, the registry is under `HKCU\Software\WUT-Test`, services, apps and hibernation are replaced, admin rights are not requested. Checked in both languages: all tweaks, errors in the middle of the run, second start, without internet, without WinGet, WinGet appearing later, no Windows 11, cancellation, declined rights, swapped copy, path with spaces, parentheses, `&`, `%`, `!` and umlauts.
- **Injection:** the generator rejects invented identifiers. 15 difficult texts arrive unchanged, nothing of them is run.
- **ISO:** with and without package, account and the remaining options. The commands for storing really ran, into a test folder, the script arrived byte for byte.
- **Real WinGet:** only the search for installed packages, its return values fit.
- **Defender:** finds nothing in the sample file.
- **Changed existing test:** The number of boxes on the ISO page is higher by the new row.
- **Normal build** 0.7.0 with setup and ZIP without errors.
- `pruefen.sh`: version the same everywhere, only the known placeholders open.

**Message by Defender:** At 04:40:15 Defender reported `Trojan:PowerShell/PsAttack.B`. The trigger was a command line of this session with a helper script for the check, not the package. It was blocked and did not run. The approach was dropped, the sample is now created by `Tests.exe --paket-beispiel <file>`.

## Not checked
- A run with real admin rights including the question from Windows, also the return value from the elevated window.
- Real installations, real tweaks and really removing apps by the package.
- A real Windows installation with the package in the ISO, whether WinGet comes in time there, and a stick created with Rufus.
- Start from a real USB stick or network drive and the SmartScreen warning.
- Virus scanners other than Defender.

## Steps for Nils in a VM
1. In a VM with Windows 11, start a package with two programs, one app and two tweaks from a network drive. Decline the question from Windows once, confirm it once.
2. Look at the log and .reg file under `C:\Program Files\WUT Package`, double-click the .reg file and check the old values.
3. Start the package once more. Everything must be skipped. Then start with `/S` and look at `echo %errorlevel%`.
4. Create and install an ISO with a local account, tweaks and programs. After the first sign-in the window opens, at the end the shortcut is gone.
5. The same without a network card: The shortcut stays. Connect the network and start it.
6. Repeat step 4 with a Rufus stick.

## Commits
- a74403d Installation package: save the queue as a .bat and install queued programs from the ISO
- ddf373d Website: installation package in the 0.7.0 changelog

Only local on `main`, not pushed.
