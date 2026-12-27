# Tweaks and tools added

**As of:** 25-12-2026 16:26:01

## Topic
A comparison with similar programs showed gaps in tweaks and tools. New are 8 tweaks (68 instead of 60) and 17 tools (39 instead of 22). Texts and scripts are written by ourselves.

## Cause
Popular settings were missing, and there was no way to remove OneDrive safely.

## Solution: tweaks
"System file" means: The name of the value is in this file on the test system (26H2, build 26300), only read.

- **`startseite`** (Explorer): `System.IsPinnedToNameSpaceTree = 0` under `HKCU\Software\Classes\CLSID\{f874310e-…}`, as for `galerie`. Has no effect if "Show all folders" is on. In October 2025 a user reported that it no longer helped after the upgrade to 25H2, others confirm the effect there (https://www.elevenforum.com/t/25h2-home-and-desktop-reappear-in-explorer-navigation-pane.40649/). The guide was updated in July 2026.
  - https://www.elevenforum.com/t/add-or-remove-home-in-navigation-pane-of-file-explorer-in-windows-11.2449/
- **`ordnertyp`** (Explorer): `FolderType = NotSpecified` under `…\Shell\Bags\AllFolders\Shell`. No deletion of stored views: Folders already opened keep them, that is in the text. System file: `windows.storage.dll`.
  - https://www.thewindowsclub.com/disable-folder-type-discovery-in-file-explorer-in-windows-11
  - https://itstechbased.com/make-windows-11-25h2-file-explorer-faster/ (25H2)
- **`akkuprozent`** (Taskbar): `IsBatteryPercentageEnabled = 1` under `Explorer\Advanced`. From 24H2 build 26100.7019 and 25H2 build 26200.7019, rolled out gradually. System file: `SystemTray.dll` and the settings. The sources disagree on whether Explorer must restart, so it is offered.
  - https://www.askvg.com/tip-how-to-show-battery-percentage-in-windows-11-taskbar-tray/
  - https://www.itechguides.com/how-to-show-battery-percentage-on-the-taskbar-in-windows-11/
- **`benachrichtigungen`** (Taskbar, with side effect): policy `NoToastApplicationNotification = 1`. According to the description without a restart, notices from Windows itself stay. The value `ToastEnabled` from the settings would not be documented. System file: `wpncore.dll`, plus `WPN.admx`.
  - https://learn.microsoft.com/en-us/windows/client-management/mdm/policy-csp-admx-wpn
- **`numlock`** (Input): `InitialKeyboardIndicators` = `2147483650` for the sign-in (`HKU\.DEFAULT`) and `2` for the user. Fast startup can prevent it, that is in the text. Windows stores the current state on signing out, so the tweak can later appear as off again. System file: `win32kfull.sys`.
  - https://winaero.com/enable-numlock-logon-screen-windows-10/
  - https://learn.microsoft.com/en-us/answers/questions/3241245/
- **`spielmodus`** (Input): `AutoGameModeEnabled = 0`. Only switching off is a tweak because game mode is on by default. It helps at most with troubleshooting, so it is not in the "Gaming" profile.
  - https://learn.microsoft.com/en-us/windows/apps/develop/settings/settings-windows-11
  - https://support.xbox.com/en-US/help/games-apps/game-setup-and-play/use-game-mode-gaming-on-pc
- **`speicheroptimierung`** (System): policy `AllowStorageSenseGlobal = 0` and the user's switch `01 = 0`. The policy also prevents switching on automatically when the drive is full. Microsoft only names it from Pro on, the switch is meant for Home.
  - https://learn.microsoft.com/en-us/windows/client-management/mdm/policy-csp-storage
  - https://learn.microsoft.com/en-us/answers/questions/2761667/windows-10-storage-sense-registry-key
- **`wpbt`** (System, with side effect): `DisableWpbtExecution = 1` under `Session Manager`. Not documented by Microsoft, but `smss.exe` reads the value.
  - https://persistence-info.github.io/Data/wpbbin.html
  - https://noverse.dev/docs/win-config/security/wpbt/

## Solution: tools
- **Remove OneDrive (risky):** starts the registered uninstaller by Microsoft with `/uninstall`, for an installation for all users with `/allusers`. Before that it checks the signature. It stops without a change if a user folder is in OneDrive or, for an installation for all users, another account has files in it. It never deletes files. It does not count files that are only online, the text warns about that.
  - https://support.microsoft.com/en-us/onedrive/turn-off-disable-or-uninstall-onedrive
  - https://learn.microsoft.com/en-us/troubleshoot/sharepoint/installation-and-setup/how-to-block-onedrive-from-being-advertised-after-install-office-2016
- **Ultimate Performance and Remove Ultimate Performance:** uses the plan of Windows if present, otherwise a copy with a fixed identifier so that there are never duplicate plans. If Windows does not allow the plan (Modern Standby), everything is as before afterwards. Removing switches to Balanced and only deletes our own copy. Microsoft does not name the identifier `e9a42b02-…` in the command reference, but it is generally documented that way.
  - https://learn.microsoft.com/en-us/windows-hardware/design/device-experiences/powercfg-command-line-options
  - https://www.itechguides.com/how-to-enable-the-ultimate-performance-power-plan-in-windows-11-and-windows-10/
- **DirectPlay:** Windows feature `DirectPlay`, present on the test system.
- **DNS:** two IPv4 and two IPv6 addresses each from the providers' pages
  - Google: https://developers.google.com/speed/public-dns/docs/using
  - AdGuard: https://adguard-dns.io/en/public-dns.html
  - Cloudflare with filter: https://developers.cloudflare.com/1.1.1.1/setup/
  - OpenDNS: https://securitydocs.cisco.com/docs/umbrella-dns/olh/146414.dita
- **Classic windows:** Computer Management, mouse, power options, printers, Programs and Features, region, firewall, date and time. "Printers" is a folder of Windows (`shell:::{2227A280-…}`), for that `Seiten.cs` now also opens `shell:` addresses.

### DNS providers are withdrawing from countries
Because of court rulings some providers no longer answer there, then there is no internet. This is now stated, also for the entries Cloudflare and Quad9 that already existed:
- OpenDNS: not in France and Belgium. https://community.cisco.com/t5/umbrella-announcements/cisco-opendns-shutdown-in-belgium-will-not-impact-umbrella/ta-p/5591194
- Cloudflare: from 09-01-2027 no longer in Belgium. https://blog.cloudflare.com/1111-withdrawal-from-belgium/
- Quad9: since 24-11-2026 no longer in France. https://quad9.net/news/blog/quad9-service-deactivation-in-france/

## Left out
- **Blocking Razer/Logitech installers:** No clean way. `DisableCoInstallers` switches off the co-installers of all devices, not only of these manufacturers. A block by device identifier also prevents the driver itself. Microsoft has not signed new driver packages with such installers since January 2023 anyway. The tweak `geraeteapps` already blocks manufacturer apps through device metadata.
  - https://learn.microsoft.com/en-us/windows-hardware/drivers/develop/removing-coinstallers
- **Switching game mode on:** is already the default.

## Changed files
daten/tweaks.json, daten/werkzeuge.json, src/Seiten.cs, tests/Tests.cs, webseite/changelog.html, webseite/de/neuerungen.html

README and start pages are still right and stay the same.

## Tests
- 7896 checks passed, 0 failed. Normal build works.
- Newly checked: Every new tweak is switched on and off in the test key, also with a value of its own before. OneDrive and power plan run with dummies: redirected folders, other account, missing signature, failure, plan already there, plan not allowed.
- Eight picture runs (technik, win, kompakt, ablauf, each in English and German) without errors
- Went through the pages Tweaks and Tools in all three styles, English and German mixed: nothing cut off. The text check ran over the whole pages in all six combinations.
- `webseite/pruefen.sh` passes, only the known placeholders are open.
- Not checked: the real effect of the tweaks and tools, opening the new windows and the battery display. Nothing was applied on this PC.

## Steps for Nils
1. In the VM, switch on the 8 tweaks, restart, look at them and switch them off again.
2. In the VM, remove OneDrive: once with folder backup switched on (must stop), once without.
3. Look at the battery percentage on a laptop.
4. Open the eight new windows under Tools once.
5. You approve the push yourself.

## Commits
- 2feb827 Tweaks and tools: add 8 tweaks and 17 tools, including OneDrive removal and more DNS servers
- f67b931 Website: list the new tweaks and tools in the 0.4.0 changelog
