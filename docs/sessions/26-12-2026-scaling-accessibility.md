# Scaling and accessibility

**As of:** 26-12-2026 03:08:55

## Topic
WUT should be adjustable in size and usable without a mouse, with high contrast and with a screen reader. Part of 0.7.0. Plus a flaky test: The gear with the space bar sometimes failed.

## Solution
### Size
- **Steps:** 80, 90, 100, 110, 125, 150, 175 and 200 %, preset 100 %. They come on top of the scaling of Windows, apply immediately and stay stored, also portable.
- **Ways:** settings, Ctrl + plus, Ctrl + minus, Ctrl + 0 and Ctrl + mouse wheel. A short message states the step and the way back. Ctrl + 0 also works while a confirmation is open.
- **Everything scales along:** menu, pages, popup, confirmations, tooltips and the context menu of the input boxes. The context menu is new, that of Windows follows neither size nor colors.
- **Small screens:** window size and minimum size depend on the screen. If there is not enough space, buttons move below the text, the rest scrolls.

### Accessibility (section of its own in the settings)
- **High contrast:** colors of its own for all styles, light and dark. If a contrast theme is on in Windows, its colors apply, also when changing it while running.
- **Animations:** as in Windows or always off. **Focus border:** normal or twice as thick in the text color.
- **Never color alone:** In the menu, a minus is in front of the number for removals. Selected things are additionally bold or have a bar, dot or text.

### Keyboard and screen readers
- Tab goes through menu, page and job, F6 jumps between these three areas. Confirmations hold the focus, Escape cancels, after that it is on the same button again. It also stays there on redrawing.
- Everything usable has a name, role and state. Headings, areas and confirmations can be recognized as such. Messages, progress, results and the number of matches when searching are reported.
- **Setup:** focus after every page change, names, reported progress, contrast theme of Windows, height fits on small screens.

### Gear test
- **Cause:** On the space bar WPF asks for the real mouse and for Alt. If someone is holding a mouse button during the test, the click rightly does not happen. This follows from the behavior of WPF, it was not reproduced.
- **Solution:** Only an attempt without a pressed mouse button and without Alt counts. If the click does not happen then, that is still an error. Newly checked is also that the button looks pressed and clicks exactly once.

### Test "wieder in der Liste" in the run `ablauf`
- **Symptom:** Failed once when several runs were running at the same time.
- **Probable cause:** WUT waits 5 seconds for the check of the startup entries, after that an entry counts as not checkable and no longer as broken. With an artificially slow check exactly this test fails in the same way. Whether it was the same the first time can no longer be proven.
- **Solution:** The flow test gives the check 60 seconds and waits up to 120 seconds for the state. A test of its own still checks the limit itself, the app is unchanged.

### Measured contrast
Smallest value for text per style, over all accent colors and surfaces:

| Style | light | dark |
|---|---|---|
| technik | – | 5.13 |
| win | 4.73 | 4.62 |
| kompakt | 4.78 | 5.88 |
| high contrast, all styles | 7.20 | 7.67 |

Letter symbols without an icon have become a little darker so that 4.5:1 applies there too. The colors of `technik` are unchanged.

### Own decisions
- `technik` stays dark with high contrast too.
- When changing the size the window only grows if it would otherwise be smaller than the new minimum size.
- Disabled things are exempt from the contrast values, but with high contrast clearly stronger than otherwise.
- Contrast themes of Windows decide themselves how strong they are. There the test checks 4.5:1.
- The setup has no size of its own, it follows the scaling of Windows.
- "Details" at tweaks is now a button with the state open or closed.

### Limits
- Between the full steps (110 to 175 %) lines begin exactly on a pixel and fade out inside within at most one pixel. Below 100 % they are one pixel wide and a little weaker.

## Changed files
- **New:** src/Zugang.cs, tests/ZugangTests.cs
- **Changed:** src/Fenster.cs, src/Seiten.cs, src/Unten.cs, src/Stil.xaml, setup/SetupFenster.cs, tests/Tests.cs, tests/SetupTests.cs, webseite/changelog.html, webseite/de/neuerungen.html

## Tests
- All runs one after the other with low priority because four at once slowed the PC down.
- **Quick tests:** 26678 passed, 0 failed (before 20330).
- **Picture runs:** all 16 without errors: technik, win, kompakt, ablauf, setup, zugang-technik, zugang-win and zugang-kompakt, each in English and German.
- **New:** all styles at 80, 100, 150 and 200 % in the smallest and normal window size, Tab path forwards and backwards, names and roles on all pages and in all confirmations, focus, contrast values, sharp borders, setup.
- **Normal build** 0.7.0 without errors. `pruefen.sh` of the website: version the same everywhere, only the known placeholders open.

## Not checked
- Real screen reader. Checked is the tree that Windows gets for it.
- Real change of contrast theme, scaling or animations in Windows. The theme is simulated with the colors of Windows 11, the message only went to the test window.
- Finished .exe with a real mouse and keyboard, moving between screens with different scaling.
- Changelog pages in the browser.

## Steps for Nils
1. In the finished .exe, try Ctrl + plus, Ctrl + mouse wheel and Ctrl + 0 once.
2. Go through the window with Tab and F6, if you like with the Narrator of Windows (Ctrl + Windows + Enter).
3. Switch on a contrast theme in Windows while WUT is open.
4. On the release, renew the app pictures of the website.

## Commits
- f11628c Add adjustable size, high contrast, and full keyboard and screen reader support
- b9b9379 Website: size and accessibility in the 0.7.0 changelog

Only local on `main`, not pushed.
