# Message at GitHub's request limit and fewer requests (0.4.1)

**As of:** 25-12-2026 16:53:23

## Problem
After starting, 0.4.0 reported "GitHub can't be reached: … (403) Forbidden." although GitHub was reachable.

## Cause
Without signing in, GitHub allows 60 API requests per hour and internet connection. They were used up. WUT took every error except 404 for "not reachable" and asked again on every start and after every applied change.

## Solution
- **Message:** At the limit (403 or 429) WUT states the date and time from which it works again. This applies to self-update, older versions, program updates and installing GitHub programs. Other 403, 404, timeouts and "not reachable" have texts of their own.
- **Point in time:** from `Retry-After` and `X-RateLimit-Reset`, the later one counts. The calculation uses GitHub's clock so that a wrong PC clock does not matter. Without a statement WUT waits one minute, as the GitHub docs require.
- **Lock:** Until then WUT does not ask any further, also not on a click and after a restart.
- **Remembering:** per project 1 hour in `HKCU\Software\Win Utility Tools\GitHub`. So on its own WUT normally asks at most four times per hour (WUT and three programs; earlier again after an error or without a matching installer), and a new release stays hidden for at most one hour. "Check for updates" and "Check again" always ask afresh. "Check again" now also exists when everything is up to date.
- **Errors:** They overwrite nothing that is remembered. An update already known stays visible.

### Why this way and not with ETag
According to the GitHub docs, a "not modified" answer (304) is only exempt from the limit when signed in. Without signing in it saves nothing. A point in time with a version number is simpler and really saves.

### Security
- Every program without admin rights can change HKCU. So only the point in time and the version are remembered, never the checksum, address or version text. Technically, remembered things cannot be installed.
- Before every switch, WUT fetches exactly the chosen version afresh from GitHub, before the confirmation. Checksum and address are checked as before.
- Anyone who forges the store can at most show a wrong version or delay the search.

### Flaky test "Import aus der anderen Sprache"
The assumption was only half right. The program list was not too slow: According to the log of 16:36:14, WinGet delivered none at all with four runs at once. Waiting longer would not have helped. The test now uses a fixed list and additionally checks that WUT rejects the import without a list.

## Changed files
src/System.cs, src/Wartung.cs, src/Seiten.cs, tests/Tests.cs, README.md, README.de.md, webseite/ (index.html, changelog.html, de/index.html, de/neuerungen.html)

The note for 0.3.1 and older now says "the latest version" instead of 0.4.0 because the download button always loads the latest one. "Older versions from 0.4.0" is still right.

## Tests
- 8090 checks passed, 0 failed. All eight picture runs (technik, win, kompakt, ablauf, also with `-de`) without errors, four at a time.
- The GitHub API is replaced by a small web server on this PC in all runs. Tests no longer use up the hourly limit.
- Looked at the message in German and English in the pictures, also in the smallest window: nothing cut off.
- Normal build with 0.4.1 and `webseite/pruefen.sh` pass.
- Not checked: the real limit at GitHub, a real update or a real installation through GitHub, the start of the finished .exe.

## Noticed, not changed
- If the program list fails, WUT still says "is still loading" on import.
- `start.ps1` still shows the raw 403 message at the limit.

## Steps for Nils
1. Approve the push and version 0.4.1.
2. Before the release, enter the date in `webseite/changelog.html` and `webseite/de/neuerungen.html`.

## Commits
- 4b33d7a GitHub: explain the request limit, remember versions for an hour, and fetch fresh data before installing
- a0f9d02 Website: add the 0.4.1 changelog and update the download version
