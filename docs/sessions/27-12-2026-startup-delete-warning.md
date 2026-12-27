# Second question before startup entries are deleted

**As of:** 27-12-2026 22:41:56

- **Topic:** Deleting startup entries is only meant for broken or wrong entries. WUT now says so in a window of its own and only lets you confirm after five seconds. Part of 0.10.0, not published yet.
- **Cause:** The normal confirmation treats deleting like every other change, so an intact entry was deleted quickly although turning it off is enough.
- **Solution:**
  - **When:** After the normal confirmation and before the restore point, once per run, as soon as at least one startup entry is to be deleted. "Clean up broken entries" is included. Only switching entries shows nothing new.
  - **Content:** What deleting is for, that turning off is enough, and that the history brings entries back. The entries are listed separately: "Looks fine" first and in red, then "Broken". If WUT can't check an entry, it is in the first group with the reason. Long lists scroll.
  - **Buttons:** "Cancel" works at once and has the focus, Escape cancels too. "Delete (5)" counts down and is locked for the mouse, keyboard and screen reader until then. Afterwards the focus stays on "Cancel", and "Cancel" does not move. Every opening starts at five again.
  - **Screen reader:** hears the waiting time once and once that deleting is possible. The name of the button has no number.
  - **Clock:** stops on deleting, cancelling, Escape and when the window closes. Tests replace it through `everySecond`.
- **Changed files:** src/MainWindow.cs, src/Pages.cs, tests/StartupWarningTests.cs (new), tests/Tests.cs, website/changelog.html, website/de/neuerungen.html
- **Tests:** Program, setup, portable ZIP and tests built without a warning.
  - `output\Tests.exe leftovers`: 9437 passed, 0 failed.
  - `output\Tests.exe startup` (new, short run for startup): 8273 passed, 0 failed.
  - Covered in both languages with sample keys and an invisible window: locked before and free after the time, Cancel and Escape without a change and without a restore point, restart of the time, mixed selection, only switching off, cleaning up, 40 entries, messages for the screen reader, closing the window. The real clock is only checked for one tick and for stopping.
  - `sh website/check.sh website`: passed.
- **Not checked:** the appearance by eye, a real screen reader, the full core test (GitHub does that after the push), and the picture run, whose startup flow was adapted to the new question but not run.
- **Steps for Nils:** none.
- **Commits:** (local, not pushed)
  - Startup: second question with a wait before deleting entries
  - Website: changelog for the question before deleting startup entries
  - Session log: startup delete warning
