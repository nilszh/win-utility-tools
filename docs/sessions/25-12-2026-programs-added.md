# Programs added

**As of:** 25-12-2026 16:12:29

## Topic
A comparison with similar tools showed gaps in the program list. 54 entries are new, the list now has 173 instead of 119. Descriptions are written by ourselves, nothing is copied.

## Cause
Popular programs were missing. Besides, WUT would not always have detected some of them as installed: WinGet does not match the Store editions of iTunes and EarTrumpet, and the .NET runtime from the SDK is not among the programs.

## Solution
Every identifier was confirmed individually with `winget show --id <identifier> -e`.

- **Browser:** Zen-Team.Zen-Browser, Waterfox.Waterfox, Ablaze.Floorp, eloston.ungoogled-chromium
- **Communication:** 9NKSQGP7F2NH (WhatsApp, Store), SlackTechnologies.Slack, Microsoft.Teams, Proton.ProtonMail
- **Launchers & games:** HeroicGamesLauncher.HeroicGamesLauncher, Nvidia.GeForceNow, ItchIo.Itch, MoonlightGameStreamingProject.Moonlight, LizardByte.Sunshine, Roblox (website, under "Games")
- **Media:** PeterPawlowski.foobar2000, clsid2.mpc-hc, Apple.iTunes, Jellyfin.Server, Plex.Plex, XBMCFoundation.Kodi, mpv (website)
- **Tools:** AgileBits.1Password, Proton.ProtonPass, Dropbox.Dropbox, Google.GoogleDrive, qBittorrent.qBittorrent, WinDirStat.WinDirStat, AntibodySoftware.WizTree, Devolutions.UniGetUI, M2Team.NanaZip, Giorgiotani.Peazip, File-New-Project.EarTrumpet, geeksoftwareGmbH.PDF24Creator, Joplin.Joplin, DigitalScholar.Zotero, LocalSend.LocalSend, BillStewart.SyncthingWindowsSetup, OpenRGB.OpenRGB, CPUID.HWMonitor, 9PGZKJC81Q7J (Cinebench, Store), Proton.ProtonVPN, MullvadVPN.MullvadVPN, OpenVPNTechnologies.OpenVPN, Microsoft.Sysinternals.ProcessExplorer, Microsoft.Sysinternals.Autoruns, Microsoft.Sysinternals.ProcessMonitor
- **Development:** Postman.Postman, SublimeHQ.SublimeText.4, VSCodium.VSCodium, Neovim.Neovim, WiresharkFoundation.Wireshark
- **Runtimes & drivers:** Microsoft.DotNet.DesktopRuntime.8, .9 and .10

### Decisions
- **Roblox as a website:** In WinGet only the installer is entered, as "portable". WinGet would store it but not run it.
- **mpv as a website:** The only WinGet package (shinchiro.mpv) is an installer built by a third party. mpv.io does not mention it.
- **Cinebench from the Store:** Otherwise WinGet only knows R23 from 2021. The Store has Cinebench 2026.
- **Jellyfin Server instead of the client:** The client in WinGet is from March 2025, the server is current. Playing works in the browser.
- **Syncthing with installer:** Syncthing.Syncthing is only a ZIP file without Start menu and startup.
- **UniGetUI:** The former identifier MartiCliment.UniGetUI no longer exists.

### Detection
- According to WinGet's index, all WinGet entries can be matched through product code, name with vendor, or app package.
- WhatsApp and Cinebench are detected by their app package. Teams, Slack, 1Password, Proton Pass, NanaZip, EarTrumpet, LocalSend and iTunes additionally, then they are also under "Uninstall".
- The .NET Desktop Runtime also counts if only its folder is there.

### Icons
As before through the website or a fixed address in `icons.json`, no logos in the repo. Fixed addresses: project repos on GitHub (Chromium, MPC-HC, Proton Mail, Proton Pass, Sunshine, PeaZip, EarTrumpet, UniGetUI, NanaZip), Store images from Microsoft (WhatsApp, iTunes, Cinebench), DuckDuckGo (HWMonitor, .NET).
Without an icon of their own: Process Explorer, Autoruns and Process Monitor show the Microsoft logo, HWMonitor that of CPUID (like CPU-Z).

## Changed files
daten/programme.json, daten/icons.json, src/Seiten.cs, src/System.cs, tests/Tests.cs, webseite/changelog.html, webseite/de/neuerungen.html

README and start pages state neither a number nor examples and stay the same. The pictures of the website are still right.

## Tests
- 7423 checks passed, 0 failed. Normal build works.
- Eight picture runs (technik, win, kompakt, ablauf, each in English and German) without errors, no program without an icon
- Looked at the programs page in all three styles, English and German mixed: icons right, nothing cut off. Programs already present were grayed out and at the end.
- `webseite/pruefen.sh` passes. The changelog states 57 new programs since 0.3.1 (54 from here, plus Opera, Tor Browser and TeamSpeak 6).
- Not checked: real installations, also not the two Store entries. The detection of the programs that are not installed is based on the WinGet index.

## Known limit
Another Chromium with the same name and vendor can count as Ungoogled Chromium because WinGet does not tell the two apart.

## Steps for Nils
- Install a few new programs in the VM, above all WhatsApp and Cinebench (Store), Syncthing and Slack.
- You approve the push yourself.

## Commits
- e2a55af Programs: add 54 entries and detect app packages and SDK runtimes as installed
- 66c06e8 Website: list the new programs in the 0.4.0 changelog
