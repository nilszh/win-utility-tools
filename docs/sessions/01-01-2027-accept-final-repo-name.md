# Accept the final repository name

**As of:** 01-01-2027 02:36:52

- **Problem:** The repository is called `nilszh/Win-Utility-Tool` since 01-01-2027 and will get its final name `nilszh/WinUtilityTool` later. WUT has to keep updating itself after that, so a version that knows the name must be released before the rename.
- **Cause:** After a rename GitHub redirects the old API path but names the new project in the download addresses. `GitHub.Choose` accepted only `nilszh/win-utility-tools` and `nilszh/win-utility-tool` for WUT, so it would refuse its own update under the final name.
- **Solution:** `SelfUpdate.NextProject` is now the list `SelfUpdate.NextProjects` with `nilszh/win-utility-tool` and `nilszh/WinUtilityTool`. Together with the project in `SelfUpdate.Id`, WUT accepts exactly three projects, always with the trailing slash and ignoring case. All other programs keep the single exact check. The SHA256 check is unchanged.
- **Deliberately not changed:** `Id`, links in the app, README, website, `start.ps1` and stored registry names. They work through the redirects and are adapted after the final rename.
- **Changed files:** src/Maintenance.cs, src/System.cs, tests/Tests.cs

## Important

- **Never create a new repository under an old name** (`nilszh/win-utility-tools` or `nilszh/win-utility-tool`). GitHub then ends the redirect, and every WUT that asks under the old name no longer finds its updates.
- Versions up to 0.10.1 do not know the final name and cannot update themselves after the final rename. They have to be updated before it, or the next version has to be downloaded manually.

## Tests

- The short run `Tests.exe update` now checks each name: accepted in any case, older versions, the requests through a 301, and the swap of all three kinds. The names are written out in the tests, so a name missing in WUT is noticed.
- Refused: `nilszh/WinUtilityToolx`, `nilszh/WinUtilityTools`, `nilszh/WinUtilityToo`, `nilszh/WinUtility-Tool`, `fremd/WinUtilityTool`, `x/nilszh/WinUtilityTool`. Other programs accept none of the three names.
- Without the final name in the list: 7 checks failed in English, then the swap test stopped the run with the same refusal. With it: 5858 passed, 0 failed, in English and German.
- **Not checked:** the full test run, picture tests, the real GitHub redirect after the final rename, a real update of an installed WUT, `start.ps1` through a redirect, and a build of the finished .exe, setup and ZIP. The test build compiles all sources of WUT and the setup.
- **Next steps:** release 0.10.2, wait until enough users have updated, then rename the repository and adapt the links.
- **Commits:** Self-update: accept the final repository name
