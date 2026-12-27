# AirMirror in the program list

**As of:** 26-12-2026 06:00:10

- **Topic:** Nils would like to have the program AirMirror (AirPlay receiver, modified version of AirGlass, GPL-3.0) in WUT as soon as it is published.
- **Solution:** Entry under "Media", installation and updates through the release on GitHub as with BatteryHub. The installer is compared with GitHub's checksum and opened. The program is detected by the uninstall key and by the vendor "AirMirror".
- **Note:** It is missing in the installation package (.bat) because only programs from WinGet go in there.
- **Changed files:** daten/programme.json, daten/icons.json, src/System.cs, tests/Tests.cs, webseite/changelog.html, webseite/de/neuerungen.html
- **Tests:** together with the Windows download 40384 quick checks passed, 0 failed. Picture runs technik, technik-de, win-de and kompakt-de without errors. The release 1.0.0 contains the installer with checksum, the icon is reachable.
- **Not checked:** the real installation through WUT and an update to a newer version
- **Steps for Nils:** install AirMirror once through WUT after the release of 0.7.0.
- **Commit:** b97bc1e Add AirMirror to the program list
