# Intact backup reported as faulty

**As of:** 27-12-2026 15:20:40

- **Topic:** The build of eac028e on GitHub failed: 39558 passed, 2 failed, both in the test for a deletion that breaks off. 0.9.3 was not published because of that.
- **Cause:** Before deleting a leftover, WUT compares the JSON text of the backup. After a garbage collection .NET fills its cache of the fields again. If a backup is being read at that moment, the first text has the fields in the declared order and all later ones have another order. The data is the same, but WUT reported "The backup is faulty" and did not delete. The second failed check only followed from the additional entry in the history.
- **Effect:** Rare. Nothing was lost, the leftover stayed. The code has been there since the search for leftovers exists, not only since the switch to English.
- **Solution:** `Json.Sorted` sorts the fields by name, and all four comparisons use it. The stored format is unchanged.
- **Changed files:** src/Core.cs, src/Leftovers.cs, tests/LeftoversTests.cs, website/changelog.html, website/de/neuerungen.html
- **Tests:** Reproduced in a small program. The new test failed with the old code (2 failed) and passes now: `output\Tests.exe leftovers` 8438 passed, 0 failed.
- **Not checked:** the full core test (runs on GitHub after the push), picture tests.
- **Steps for Nils:** approve the push.
- **Commits:** Leftovers: compare backups regardless of the field order
