# Repair WinGet in three stages

**As of:** 27-12-2026 00:29:25

- **Topic:** On a colleague's PC the "Programs" page reports "WinGet is not responding … (Code 0x80070003)", also after unpacking the ZIP. So far "Repair WinGet" only registered the App Installer anew. Now there are three stages. Not published yet, the version number is unchanged.
- **Cause:**
  - **Proven:** The code comes from WinGet itself. `winget export -o` reports it if the target folder is missing or the path is too long. 0.9.0 already handles that, see `26-12-2026-zip-launch.md`.
  - **Not known:** why it still comes on the other PC. So it is open whether the repair helps there. The log should show it.
- **Solution:**
  - **Checking:** Before stage 1 and after every stage the same call runs as on the "Programs" page (`export`), up to three times with a short pause. If WinGet already works, WUT says so and changes nothing. If WinGet does not answer after 3 minutes (after 5 when resetting and updating the source), that counts as an error. Then only the call started by WUT is ended.
  - **Stage 1:** register the App Installer anew for the account, as before.
  - **Stage 2:** `winget source reset --name winget --force`, then `winget source update --name winget`. With `--name` it only concerns this source, without it would hit all (Microsoft docs and source code of WinGet 1.30.320). If WinGet is missing, this stage is skipped.
  - **Stage 3:** reinstall the App Installer. WUT asks beforehand with version and real size, currently 1.30.320 and 302 MB (317 million bytes). While downloading there is progress and "Cancel".
    - Downloads only go over HTTPS from `github.com`, `release-assets.githubusercontent.com` and `objects.githubusercontent.com`. Every redirect is checked beforehand.
    - Both files must match the checksum of the release. The app package and every additional package also need a valid signature of Microsoft Corporation.
    - Only `.appx` and `.msix` from the folder for the processor of this PC come out of the ZIP. Paths leading outside are skipped.
    - Everything is in a folder in `Windows\Temp` that only administrators and Windows can enter. Afterwards it is gone.
  - **Different account:** If WUT does not run under the signed-in account, it explains that and changes nothing.
  - **Messages:** "is being used", "newer version", "the same version" and "not present" are there in simple words, with the code. WUT does not end other programs.
  - **Report:** At the end it says which stage helped, otherwise the last error code. The output of every step and the installed version of the App Installer go into the log.
  - **"Programs" page:** There is now a button "Repair WinGet" at the error message. After that the list loads anew.
  - The installation package still only uses stage 1.
- **Changed files:** src/WingetReparatur.cs (new), src/System.cs, src/Direkt.cs, src/Lage.cs, src/Fenster.cs, src/Seiten.cs, daten/werkzeuge.json, build.ps1, tests/WingetTests.cs (new), tests/Tests.cs, README.md, README.de.md
- **Tests:** Program, setup, portable ZIP and tests built without a warning.
  - `ausgabe\Tests.exe winget` (new, about 40 seconds): 16627 passed, 0 failed. Simulated are: already fine, help after stage 1, 2 and 3, none helps, WinGet missing, cancelling at the start, before the download and while downloading, missing and broken signature, wrong checksum, foreign redirect, broken and malicious ZIP, wrong processor, too little space, different account, button on both pages. Plus the existing checks for lists, explanations and direct downloads.
  - `zip`: 7671 passed, 0 failed. `paket`: 8693 passed, 0 failed. After that only one initial value changed (`= null`) so that the program builds without a warning.
  - The signature check read the right signer from real `.appx` and `.msixbundle` files by Microsoft that were already on the PC.
- **Not checked:**
  - No stage ran for real, nor did `Add-AppxPackage` with the real files. The 302 MB were not downloaded, only details and headers requested.
  - The structure of the ZIP comes from WinGet's source code, not from the file itself.
  - Whether Windows accepts the packages from the protected folder. Only the VM will show that.
  - ARM64, a real run under a different account, full core test (GitHub does that) and the appearance (no picture tests, as requested).
- **Known limit:** If a newer but damaged version is already installed, Windows rejects the older one. WUT reports that and forces nothing.
- **Steps for Nils in the VM:** Create a snapshot beforehand and go back to it after every attempt.
  1. Start WUT, "Tools", "Repair WinGet": "WinGet works. Nothing was changed." must appear.
  2. Remove the App Installer only for the account: `Get-AppxPackage Microsoft.DesktopAppInstaller | Remove-AppxPackage`. Then repair. Presumably stage 1 helps.
  3. Remove it for everyone: `Get-AppxPackage -AllUsers Microsoft.DesktopAppInstaller | Remove-AppxPackage -AllUsers`. Then repair, first cancel while downloading, then once more completely. Stage 3 must help, no folder `wut-…` may stay in `Windows\Temp`.
  4. After the release, click "Repair WinGet" on the "Programs" page on the colleague's PC. If nothing helps, have the log sent ("Settings", "Logs", "Open folder").
- **Commits:** (local, not pushed)
  - Tools: repair WinGet in three steps, also from the Programs page
  - Session log: WinGet repair
