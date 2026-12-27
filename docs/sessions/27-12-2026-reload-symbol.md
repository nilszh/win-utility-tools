# Round arrow for the buttons that load or search again

**As of:** 27-12-2026 22:36:02

- **Topic:** The buttons that only load or search again now show the round arrow of the update search at the bottom left instead of their text. Part of 0.10.0, not published yet.
- **Cause:** The same kind of action looked different: an arrow at the bottom left, text on the pages.
- **Solution:**
  - **Changed:** "Reload" on "Uninstall", "Check again" on "Program updates", "Check for updates" in the settings.
  - **One glyph:** `ReloadGlyph` supplies the arrow for these buttons and for the button at the bottom left. `ReloadButton` builds the button in the normal button style, so colors, focus and keyboard are as before. An invisible line of text gives it the height of the text buttons next to it.
  - **Name:** The former text is the hint on hovering and the name for the screen reader, in both languages.
- **Unchanged on purpose:**
  - What the buttons do, and how loading is shown ("Reading installed programs …", "Checking for updates …").
  - Text stays on "Update now", "Try again", the menu entries, "Search at Microsoft" (opens a website) and everything that downloads, installs or changes something.
- **Changed files:** src/MainWindow.cs, src/BottomBar.cs, src/Pages.cs, tests/DateTests.cs, website/changelog.html, website/de/neuerungen.html
- **Tests:** Program, setup, portable ZIP and tests built without a warning.
  - `output\Tests.exe leftovers`: 9271 passed, 0 failed. It covers "Reload" with its behavior, and on all three pages in both languages: glyph, color, name, hint, keyboard, focus style and height, at every size and with high contrast at 100%.
  - `sh website/check.sh website`: passed.
- **Not checked:** the appearance by eye (no picture tests, as requested), a real screen reader, and the full core test (GitHub does that after the push).
- **Steps for Nils:** none.
- **Commits:** (local, not pushed)
  - Reload and search buttons: round arrow instead of text
  - Website: changelog fits the reload button
  - Session log: reload symbol

## Addendum 27-12-2026 22:47:58

- **Problem:** The full run on GitHub for c6765d8 failed in `ReloadPage` and stopped with "a different thread owns it".
- **Cause:** Only the test. It neither set the dispatcher context nor stored the language for its window. In the short run `leftovers` another test had done both before it.
- **Solution:** `ReloadPage` sets both itself. New short run `output\Tests.exe reload`, which runs only this test. WUT itself is unchanged.
- **Tests:** `reload` stopped with the same error before, and passes three times in a row now: 320 passed, 0 failed.
- **Changed files:** tests/DateTests.cs, tests/Tests.cs
