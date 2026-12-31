# Accept the new repository name

**As of:** 31-12-2026 02:16:11

- **Topic:** The repository will later be renamed from `nilszh/win-utility-tools` to `nilszh/win-utility-tool`. WUT has to keep updating itself after that. The rename itself is not part of this change.
- **Cause:** `GitHub.Choose` only accepted downloads under `https://github.com/nilszh/win-utility-tools/`. After a rename GitHub redirects the old API path but names the new project in the download addresses, so WUT would refuse its own update.
- **Solution:** For WUT's own identifier (`SelfUpdate.Id`), `Choose` accepts exactly one second project, `SelfUpdate.NextProject`, also with the trailing slash. All other programs keep the single exact check. The SHA256 check is unchanged. `Id`, links, README, website, `start.ps1` and stored names stay as they are.
- **Changed files:** src/System.cs, src/Maintenance.cs, tests/Tests.cs, tests/SetupTests.cs

## Every step of the self-update

| Step | Depends on the name? |
| --- | --- |
| Search (`Latest`) | Asks under the old name. `HttpWebRequest` follows the 301 by itself. The answer goes through `Choose`; when refused, the version was shown but not remembered. |
| Remembered version | Stored under the old project name. The name stays, so nothing is lost. |
| Older versions (`All`, `Older`) | The request follows the 301. `Choose` silently dropped every version, so the list would have been empty. |
| Exact version (`Fetch`) | The request follows the 301. `Choose` refused with an error. This is where the update would have stopped. |
| Download and swap (`Install`) | `Choose` again, then the address from the answer and the checksum. The same code for installed, portable and single file. |
| Setup | Contains the .exe and downloads nothing. Only the link under "Installed apps" uses the old name. |
| `start.ps1` | Asks under the old name and does not check the project of the address, only the checksum. |

## Limits

- Versions up to 0.10.0 cannot update themselves after the rename. This also applies to somebody who goes back from 0.10.1 to an older version: they have to download the next version manually.
- The redirect only works as long as no new repository is created under the old name.

## Tests

- New short run `Tests.exe update`: address check, versions, rename, requests and the swap of all three kinds under both names, in English and German.
- Without the fix: 5586 passed, 10 failed (the five checks for the new name, in both languages). With the fix and the swap also tested under the new name: 5660 passed, 0 failed.
- The redirect was tested against the local substitute with a 301 to `/repositories/1/...`.
- **Not checked:** the full test run (runs on GitHub), picture tests, the real GitHub redirect after the rename, a real update of an installed WUT, `start.ps1` through a redirect, and a build of the finished .exe, setup and ZIP. The test build compiles all sources of WUT and the setup.
- **Next steps:** release 0.10.1, wait until enough users have updated, then rename the repository.
- **Commits:** Self-update: accept the future repository name
