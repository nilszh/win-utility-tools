# Only one style left

**As of:** 26-12-2026 07:35:19

## Problem
WUT had three styles, two of them light and dark. Every change had to be checked in all of them, which made the picture runs long. Nils only wants to keep "Dark and technical" (`technik`).

## Solution
- The styles `win` and `kompakt` are deleted with their colors, texts, conditions and parameters, and so is the style choice in the settings.
- The section "Brightness" is gone too. For `technik` it only said "This style is always dark". So the light palettes and the light accent colors are dropped. Light contrast themes of Windows still apply, their colors come directly from Windows.
- WUT no longer reads the stored values "Stil" and "Helligkeit". They stay untouched, also in the portable version.
- `daten/tweaks.json` is unchanged: The hit "kompakt" belongs to the tweak "Compact view" for Explorer.
- Website: section "Three styles" with gallery, enlargement and eight pictures removed. There were no menu links to it. The picture of the tweaks page is further up on the start page.
- Changelog 0.8.0 created, date as a placeholder. Old entries are unchanged. The READMEs contained no styles, nothing had to be changed there.

## Changed files
src/Fenster.cs, src/IsoSeite.cs, src/Seiten.cs, src/Stil.xaml, src/Unten.cs, src/Zugang.cs, setup/SetupFenster.cs, tests/SetupTests.cs, tests/Tests.cs, tests/ZugangTests.cs, webseite/index.html, webseite/de/index.html, webseite/changelog.html, webseite/de/neuerungen.html, webseite/skript.js, webseite/stil.css, eight pictures under webseite/bilder deleted

## Tests
- `build.ps1 -Test` without a warning. 37112 quick checks passed, 0 failed.
- New: A stored old style (`win`, `kompakt`, `technik`, unknown, empty, light and dark each) changes neither colors nor sizes, the accent color stays. The settings only offer language, accent color and size. Checked in the registry and portable.
- Compared once: all colors, sizes and the font from `Faerbe`, before and after the change, for every accent color, with and without high contrast and clear focus, plus four contrast themes of Windows. 6000 values, no difference.
- `pruefen.sh` passes, only placeholders are open.
- Finished .exe built as 0.8.0 and started. Nils looked at the settings page and confirmed it.

### Dropped
- Picture runs `win`, `kompakt`, `zugang-win` and `zugang-kompakt`, each also `-de`. What remains is `technik`, `ablauf`, `setup` and `zugang-technik`, each also `-de`: eight instead of sixteen.
- Contrast measurements of the light colors and of the two styles, also in the quick checks.

### Moved
- Nothing. Every check from the removed runs is also in `technik` or `zugang-technik`.
- All runs now start with an old stored style (`win`, light). The pictures have shorter names, e.g. `seite-Tweaks.png`.

## Not checked
- Picture runs: Nils wanted no picture tests in this session. None of the eight runs ran, no pictures were looked at. The changed code of the picture runs is only built.
- So it is also not proven by picture that `technik` looks as before. Spacing that is directly in the pages is not covered by the comparison above.
- The remaining pages in the finished .exe and the website in the browser.

## Steps for Nils
- At some point also look at two or three other pages, e.g. Tweaks and Programs.
- Only take over the website with the release 0.8.0, before that enter the date in both changelogs.

## Commits
- 24989ce Settings: keep only the dark technical look, remove the other styles and brightness
- bf67088 Website: drop the styles section and start the 0.8.0 changelog
