# Update of Opera GX failed

**As of:** 26-12-2026 06:46:29

- **Problem:** When testing 0.7.0, WUT offered an update for Opera GX. Applying it gave "No installed package found matching input criteria. (Code 0x8A150014)".
- **Cause:** WinGet only matches Opera GX by the name, which contains the version. So it is in the list, but WinGet does not find it again under the package identifier `Opera.OperaGX`. On the test PC only Opera GX was affected of all updates offered.
- **Solution:** If WinGet reports exactly this error, WUT uses the uninstall entry of the program. Condition: The entry is unique, and WinGet matches it to the same package. Otherwise the error stays.
- **Changed files:** src/System.cs, src/Seiten.cs, tests/Tests.cs, webseite/changelog.html, webseite/de/neuerungen.html
- **Tests:** 40405 quick checks passed, 0 failed. Picture runs technik, technik-de, win-de and ablauf without errors. Only read with the real WinGet: Opera GX is found through the entry, including the new version.
- **Confirmed:** The real update of Opera GX worked for Nils with the new build (26-12-2026).
- **Steps for Nils:** none
- **Commit:** Program updates: find programs by their own entry when WinGet loses the package ID
