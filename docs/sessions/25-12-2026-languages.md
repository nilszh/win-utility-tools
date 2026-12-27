# English as the default, German selectable

**As of:** 25-12-2026 02:28:57

## Topic
WUT was only in German. Now it always starts in English, also after an update from an older version. German can be chosen at the very top of "Settings" ("Language / Sprache"), applies immediately and stays stored.

## Solution
- **Technique (src/Sprache.cs):** Both texts are next to each other in the code, without a library.
- **Keys:** The old German names of pages, groups and colors stay as internal keys. So stored values, selection files and backups keep applying, also across languages. The setting is called `Sprache` (`en` or `de`).
- **WinGet:** The table is now read by display width. Before, it would have been split wrongly with Japanese headings.
- **Layout:** In a narrow window the buttons move below the search box. The compact style wraps descriptions instead of shortening them.
- **Changed in the German:** "Visual C++ 2015 bis 2026" is now called "2015–2026". The log folder is called `Logs`.
- **Unchanged:** old entries in the history and old restore points.

## Adding new texts
- **In the code:** `Sprache.T("English", "Deutsch")`. Singular and plural: `Sprache.Anzahl(n, "change", "changes", "Änderung", "Änderungen")`, the number is put in front automatically. Errors: `throw new Meldung("English", "Deutsch")`. Texts that already exist when switching are stored as `Func<string>`.
- **Program:** `["WinGet identifier", "Name", "English", "German"]` in `daten/programme.json`, plus the website in `icons.json`.
- **Windows app:** `["Package", "English name", "German name", "English text", "German text"]`
- **Tweak or tool:** `"name": ["English", "German"]`, likewise `text` and `knopf`. Never change the `id`.
- **New group:** German key in the list, both names in `daten/gruppen.json`.
- **Commands and addresses:** `«englisch|deutsch»`

## Changed files
src/ (new: Sprache.cs), daten/ (new: gruppen.json), tests/Tests.cs, README.md, README.de.md (new), start.ps1, build.ps1, .github/workflows/build.yml

## Tests
- 6987 checks passed, 0 failed. Normal build works.
- Eight runs without errors, each under 60 s: `Tests.exe <folder> technik|win|kompakt|ablauf`, for German with `-de` after the name. They may run at the same time.
- Every picture run looks for text in the wrong language and for cut-off text. Both triggered in a deliberately broken copy.
- Not checked: really applying, pages with administrator rights, file dialogs, the real .exe, start.ps1 and the workflow on GitHub. The English pages of Gigabyte, Dell, Lenovo and Intel reject automatic requests (403).

## Known limits
Messages and names that come from Windows itself stay in the Windows language (e.g. "USB-Audiogerät" or a connection named "WLAN").

## Open for Nils
- **LICENSE** is still in German because it is not certain that a translation is legally exactly the same. Suggestion: "Copyright (c) 2026 nilszh. All rights reserved. You may view the source code. Copying, modifying, distributing, or selling it is not permitted without written permission. You may download and use the finished program from the releases free of charge. Use it at your own risk. There is no warranty, to the extent permitted by law."
- **Description on GitHub** (suggestion): "Install programs, tweak Windows, clean up, and find drivers. All in one window for Windows 11, in English or German."
- Nils approves the push and version.

## Commits
- 6dae4a4 Add English as the default language with German as an option
- 5d0993b Translate README, start script and build messages to English
