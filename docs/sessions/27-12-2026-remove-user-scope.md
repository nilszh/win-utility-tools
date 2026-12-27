# Remove programs that are installed only for the account

**As of:** 27-12-2026 20:48:08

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
- **Changed files:** src/System.cs, src/Core.cs, tests/PackageTests.cs
- **Tests:** Program, setup, portable ZIP and tests built without a warning. WinGet, the second run, the uninstall entry and the waiting are simulated.
  - With the old behavior the new tests failed (`unelevated`: 86 failed).
  - Now, one after the other: `unelevated` 8312 passed, `winget` 16734 passed, `package` 9166 passed, 0 failed each.
- **Not checked:**
  - No program was really removed, installed or updated. So it is open whether AirDeck's uninstaller works without administrator rights, and what it does while AirDeck is running.
  - The appearance (no picture tests, as requested) and the full core test (GitHub does that after the push).
- **Still open:** The installation package only knows 0x8A150056. According to the source code, portable programs fail there with 0x8A15007D under WinGet 1.30. `winget show` lists seven programs as portable: Claude Code, Steam Achievement Manager, Autoruns, Process Explorer, Process Monitor, Rufus and Ventoy.
- **Steps for Nils:** After the next release, close AirDeck completely and remove it through WUT.
- **Commits:** (local, not pushed)
  - Uninstall: remove programs installed only for the account
  - Session log: remove user scope
