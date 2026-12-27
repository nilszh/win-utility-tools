# Remove programs that are installed only for the account

**As of:** 27-12-2026 21:01:45

- **Topic:** On the "Uninstall" page WUT could not remove AirDeck: "The package installed for user scope cannot be uninstalled when running with administrator privileges. (Code 0x8A15007D)". Not published yet, the version number is unchanged.
- **Cause:**
  - WUT always runs with administrator rights. WinGet 1.30 then refuses to remove EXE, Inno Setup, NSIS, Burn and portable programs that are installed only for the account.
  - WUT started WinGet a second time without these rights only for 0x8A150056, not for 0x8A15007D.
- **Evidence:** WinGet's `returnCodes.md` and source code
  - 0x8A15007D is `APPINSTALLER_CLI_ERROR_ADMIN_CONTEXT_ACTION_PROHIBITED`: "The requested operation is not permitted from an administrator context on packages installed within the user scope."
  - In version 1.30.320 it is set in `UninstallFlow.cpp` and in `PortableFlow.cpp`. So it also comes when a portable program is installed or updated without the scope "machine".
  - 0x8A150056 is `APPINSTALLER_CLI_ERROR_INSTALLER_PROHIBITS_ELEVATION`. No other code in this list refuses administrator rights, so none was added.
- **Solution:**
  - **Second run:** For 0x8A15007D the same WinGet command now runs exactly once more without administrator rights, in the same way as for 0x8A150056. Its result counts. This applies to removing, installing and updating.
  - **Messages:** They said "This program doesn't allow administrator rights" and "Nothing was installed", which is wrong when removing. Now they fit all three cases: "This can't be done with administrator rights for this program" and "Nothing was changed".
  - **Different account:** The advice now names the administrator account that WUT is running under. A program to be removed is installed there, not in just any administrator account.
  - **Waiting for the entry:** unchanged, also after the second run: up to 60 seconds, and what counts is whether the entry disappears.
  - **Program still running with administrator rights:** Without them its uninstaller can't close it. If the entry is still there after the second run, or WinGet reports 0x8A150030 (uninstaller failed), WUT says that this may be the reason and asks to close the program completely. WUT does not end other programs.
  - **Installation package:** It only knew 0x8A150056, so portable programs would fail there with 0x8A15007D under WinGet 1.30. It now repeats the command for both codes, exactly once, with the same neutral wording. WUT and the package take the codes from one list, `Winget.WithoutAdminCodes`. `winget show` lists seven programs as portable: Claude Code, Steam Achievement Manager, Autoruns, Process Explorer, Process Monitor, Rufus and Ventoy.
- **Changed files:** src/System.cs, src/Core.cs, src/Package.cs, src/Package.ps1, tests/PackageTests.cs
- **Tests:** Program, setup, portable ZIP and tests built without a warning. WinGet, the second run, the uninstall entry and the waiting are simulated.
  - With the old behavior the new tests failed (`unelevated`: 86 failed, for the package 22 failed).
  - Now, one after the other: `unelevated` 8342 passed, `winget` 16734 passed, `package` 9196 passed, 0 failed each. The generated package runs in Windows PowerShell 5.1 there.
- **Not checked:**
  - No program was really removed, installed or updated. So it is open whether AirDeck's uninstaller works without administrator rights, and what it does while AirDeck is running.
  - No portable program was really installed, neither through WUT nor through a package or an ISO.
  - The appearance (no picture tests, as requested) and the full core test (GitHub does that after the push).
- **Steps for Nils:** After the next release, close AirDeck completely and remove it through WUT. Save installation packages and ISOs again, older ones keep the old behavior.
- **Commits:** (local, not pushed)
  - Uninstall: remove programs installed only for the account
  - Session log: remove user scope
  - Package: install portable programs without administrator rights
  - Session log: portable programs in the package
  - Winget: one list of codes for the run without administrator rights
  - Session log: shared list of codes
