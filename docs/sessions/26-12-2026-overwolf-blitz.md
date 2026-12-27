# Overwolf and Blitz

**As of:** 26-12-2026 00:40:47

## Topic
Nils wished for Overwolf and Blitz.gg in the program list. Part 3 for 0.7.0. Both are now under "Launchers & games".

## Cause
- Overwolf does not exist in WinGet, only CurseForge by the same vendor.
- Overwolf's server always sends the file packed with gzip. So far WUT did not unpack and would have rejected the file because of the signature.

## Solution
- **Blitz:** WinGet package `Blitz.Blitz`. Detection, updates and removal go through WinGet, the package states a unique product code.
- **Overwolf:** `direkt:overwolf` from `download.overwolf.com`, without a fixed version. The signature of "Overwolf Ltd" counts, as with Roblox.
- **Unpacking:** Only if the server announces gzip. Signature and checksum apply to the unpacked file.
- **Progress:** It counts what comes from the network and so stays at 100 % at most. For packed files no size is shown because the server only states the packed one.
- **Size limit:** New, at most 1 GB unpacked. So far there was none for direct downloads. It applies to all four programs, the largest installer (NVIDIA) has about 185 MB.
- **Cut-off packed file:** .NET does not reliably report a missing end. So WUT compares the size stated at the end of the packed data and reports "incomplete or damaged".
- **Detection of Overwolf:** The entry must be called exactly "Overwolf", the vendor must begin with "Overwolf". CurseForge and single apps (key `Overwolf_…`) do not count.

### Own decisions
- For Overwolf it says "updates itself afterwards" because it brings an update service of its own. So it does not appear on the "Program updates" page, like NVIDIA App, AMD Software and Roblox.
- The icon of Overwolf comes through `dev.overwolf.com`. It is the same wolf but 64 instead of 16 pixels in size.
- WUT does not touch packing methods other than gzip. Then the signature check rejects the file.
- The READMEs and start pages name Overwolf among the downloads straight from the manufacturer. A total number of programs is nowhere.

## Changed files
daten/direkt.json, daten/icons.json, daten/programme.json, src/Direkt.cs, tests/Tests.cs, README.md, README.de.md, webseite/index.html, webseite/changelog.html, webseite/de/index.html, webseite/de/neuerungen.html

## Tests
- 18297 quick checks passed, 0 failed. All eight picture runs without errors, at most four at once.
- New, with a local substitute server: packed and not packed, progress, too large (packed and not packed), exactly at the limit, cut off at eight places, damaged, announced wrongly, way and signature of Overwolf, detection and removal.
- Really downloaded once with WUT's code: 3078272 bytes unpacked, signature of Overwolf Ltd valid, not started, deleted afterwards.
- Looked at pictures of the section in "technik" and "win" (dark), both icons are there. For that a copy of the tests outside the repo ran that only scrolls to another place.
- This copy reported five errors in `win-de` once, among them "Zahnrad nicht hervorgehoben". The other messages were not recorded. It did not occur in the repetition, the real run `win-de` passed twice. The cause is open.
- Normal build 0.7.0 and `webseite/pruefen.sh` pass, only the known placeholders are open.

## Not checked
- No installer was started. It is open whether that of Overwolf exits before everything is installed. Then "done" would appear too early.
- The entry of Overwolf in Windows. Name, vendor and key come from statements on the internet, only CurseForge is installed on this PC.
- Installing, updating and removing Blitz, removing Overwolf.
- Website in the browser. Its app pictures are deliberately not renewed.

## Steps for Nils
- On a test PC, install both programs through WUT, watch for "Installed" and remove them again.
- On the release, enter the date in both changelog pages and renew the app pictures.

## Commits
- d837308 Programs: add Overwolf and Blitz, unpack gzip downloads and limit their size
- b976470 Website and README: Overwolf and Blitz
