# Repository renamed to WinUtilityTool

**As of:** 01-01-2027

- **Topic:** The repository is now called `nilszh/WinUtilityTool`. Before, it was `win-utility-tools` and, for a short time, `Win-Utility-Tool`. The program is still called Win Utility Tools.
- **Solution:** Renamed after 0.10.2 was released and the self-update from 0.10.1 to 0.10.2 had worked through a redirect on a real PC. Links in README, start command, website and the portable readme use the new name.
- **Changed files:** README.md, README.de.md, start.ps1, portable/README - LIESMICH.txt, all pages and the README in website/
- **Tests:** Release page, three downloads, start.ps1 and the API answer with 200 under all three names, and the API names the new project. `website/check.sh` passed, start.ps1 has no syntax error.
- **Not checked:** start.ps1 was not run. A real self-update from 0.10.2 under the final name is only possible with the next version.
- **Limits:** Versions up to 0.10.1 cannot update themselves anymore, the latest one has to be downloaded manually once. Never create a new repository under an old name, otherwise the redirects end.
- **Left for the next version:** `SelfUpdate.Id` in src/Maintenance.cs still uses the oldest name. That works through the redirect. When it is changed, the version remembered under the old name is no longer read.
- **Commits:** Links: the repository is now called WinUtilityTool
