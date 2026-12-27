# Direct installation instead of a website (0.6.0)

**As of:** 25-12-2026 23:03:14

## Topic
Five programs only pointed to a website: TeamSpeak 6, mpv, NVIDIA App, AMD Software and Roblox. They can now be queued and installed like all others. The NVIDIA Control Panel is new.

## Solution
- **TeamSpeak 6:** Store ID `XPDCJ80KGNRVSS`. So far WUT only recognized Store IDs with 12 characters, this one has 14. Without the correction in `Winget.Quelle`, WUT would have searched in the wrong source.
- **mpv:** WinGet package `shinchiro.mpv`, the description calls it unofficial.
- **NVIDIA Control Panel:** Store ID `9NF8H0H7WMLT`, package `NVIDIACorp.NVIDIAControlPanel`, icon from the Store. In the list it is called "NVIDIA Control Panel" in both languages, the German name is in the description.
- **NVIDIA App, AMD Software, Roblox:** new identifier `direkt:name`. Address, version, checksum, allowed servers and company are in `daten/direkt.json`. The identifier stays the same for new versions, so exports stay valid.
- **Check before starting:** only https and only the allowed servers, also on every redirect, before WUT calls them. Then the fixed SHA256 (NVIDIA, AMD), the signature through WinVerifyTrust including the revocation check, and the exact company name from the checked certificate. The file stays locked until the installer is finished. If something is wrong, nothing starts and the file is gone.
- **Start:** visible and without switches, through the same code as for the GitHub programs.
- **Fallback:** clear message with the button "Official website". The same button is in the details before applying.
- **"Installed":** For TeamSpeak 3 and 6, NVIDIA App, AMD Software and Roblox only the uninstall entry counts (name, vendor, for TeamSpeak 6 the version too). WinGet assigns TeamSpeak 6 differently depending on the source.
- **Old exports:** The former web addresses are mapped to the new identifiers.

### Own decisions
- For AMD it says "later updates are available in the program", not "updates itself". According to AMD, automatic updating is an option.
- "still beta" for TeamSpeak 6 is gone, the Store states version 6.0.0.
- For installed programs the list shows no version because a different one may be on the PC.
- The codes 3010 and 1641 (restart needed) count as success, also for the GitHub programs.
- If the revocation check of the signature is not possible, for example because of a firewall, nothing starts.
- The code for pure website entries is removed, there are none left.
- The privacy page is unchanged, it only covers the website. The note about the connections to NVIDIA, AMD and Roblox is in the READMEs and on the start page.

## Files
daten/direkt.json (new), src/Direkt.cs (new), daten/programme.json, daten/icons.json, src/System.cs, src/Seiten.cs, src/Fenster.cs, tests/Tests.cs, README.md, README.de.md, webseite/index.html, webseite/de/index.html, webseite/changelog.html, webseite/de/neuerungen.html

## Tests
- 9554 checks passed, 0 failed. All eight picture runs without errors. After that only one picture capture in the run `ablauf` changed, which ran once more in both languages.
- New: wrong server, redirect to foreign servers, missing, damaged and foreign signature, wrong checksum, 403, 404, 410, 500, help page instead of the file, referer only for AMD, no network, detection, old exports, history, button to the website. All with dummies.
- Adapted: The check "Fokus bleibt" used the website button of the NVIDIA App. It no longer exists, now the check uses "Export".
- Really downloaded and checked once, not started, deleted afterwards: NVIDIA App (184787896 bytes), AMD Software (48353808 bytes), Roblox (13890000 bytes). Without a referer AMD redirects, and WUT rejects it.
- Looked at pictures of the "Programs" page. Build with 0.6.0 and `webseite/pruefen.sh` pass.

## Not checked
- No installer was started. So it is open which code the three report at the end and whether they exit before everything is installed. Then "done" would appear too early.
- WUT runs with administrator rights, so the Roblox installer does too.
- Installing TeamSpeak 6, mpv and NVIDIA Control Panel from within WUT.
- The uninstall entry of Roblox. "Roblox Player" by Roblox Corporation is assumed. The names of NVIDIA App, AMD Software and TeamSpeak 6 match this PC.

## Steps for Nils
1. Install Roblox, NVIDIA App and AMD Software once each through WUT on a test PC and then watch for "Installed".
2. Check the fixed versions before every release, see below.

## Updating the fixed versions
Only concerns NVIDIA App and AMD Software. Roblox always delivers the latest version.

1. Start the download on the official website and copy the address of the .exe. The server must be in `hosts` (`us.download.nvidia.com`, `drivers.amd.com`).
2. Look at the signature and checksum of the downloaded file. The status must be `Valid` and the company must be right:
   ```powershell
   Get-AuthenticodeSignature .\datei.exe | Format-List Status, SignerCertificate
   (Get-FileHash .\datei.exe).Hash.ToLower()
   ```
3. In `daten/direkt.json`, change `version`, `url` and `sha256` together.
4. The tests name the versions too: in `tests/Tests.cs`, search for `11.0.9.603` and `26.12.1` and replace them.
5. `build.ps1 -Test`, then `ausgabe\Tests.exe`. A new version counts as a mini change (third position).

If an old version stays entered, WUT keeps downloading it as long as the manufacturer offers it. After that the message with the button to the website appears.

## Commits
- 1734447 Install every listed program directly: NVIDIA App, AMD Software, and Roblox from the manufacturer with signature checks, TeamSpeak 6 and mpv through WinGet, plus NVIDIA Control Panel
- b0b83da Website: direct installs in the 0.6.0 changelog and in the notes on network access
