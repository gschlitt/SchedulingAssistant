# 1.2.5 release testing: item notes

Ledger: [RELEASE_1.2.5.md](../RELEASE_1.2.5.md).

<details>
<summary>Files to read first</summary>

- `docs/dev/field-testing.md`: the test database and its reset, real logs, faking sleeps and bad networks, MSIX installs.
- Each item's field-test notes: [../click-drag-meetings/NOTES.md](../click-drag-meetings/NOTES.md) (drops around saves,
  readers, takeover, lock loss; detached view), [../undo/NOTES.md](../undo/NOTES.md),
  [../custom-week-ranges/NOTES.md](../custom-week-ranges/NOTES.md), [../access-analyzer/NOTES.md](../access-analyzer/NOTES.md).
- `UPDATE_NUMBERING_README.md`: the `MinimumVersionToWrite` procedure.

</details>

<details>
<summary>Decisions and why</summary>

- Greg, 2026-12-03: one combined field test for the release, its own entry, instead of one per item.
- What Access needs in it (2026-12-03): upgrade a copy of a real database with old program watches (the conversion
  writes on the first save, with the version stamp); a 1.2.4 copy alongside, which should open read-only and say why;
  lock loss with the Access tab open; permit an overlap, then save, undo and save again.
- `MinimumVersionToWrite` is raised to 1.2.5 in code; reason approved by Greg 2026-12-03 ("Access watches are now
  stored on tags, with course components, delivery types and overlaps students may take together."). Store submission
  must be marked mandatory.

</details>

<details>
<summary>Dead ends</summary>

None yet.

</details>
