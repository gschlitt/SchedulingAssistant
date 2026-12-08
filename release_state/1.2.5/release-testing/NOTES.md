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
<summary>Field-test plan (Claude 2026-12-07; approved by Greg the same day)</summary>

Built from each item's notes. Replaces the click-and-drag plan of 2026-11-16, whose "drop as the 10-minute autosave
fires" no longer exists (Undo removed autosave). Setup per `docs/dev/field-testing.md`: reset the test database;
1.2.5 at the release-candidate commit on both computers. **Alice** = GregDesktop, **Bob** = GregSurface. Each step
says what to do and what to expect; a failure is fixed or filed before going on. Before each part, check Help → About shows 1.2.5
on both computers (the Surface also has the Store 1.2.4 installed beside the test build).

**A. Install and upgrade (Alice, local copies in `C:\TermPointTest\`, not the share)**

Revised 2026-12-07: `build-msix.ps1` without `-Store` signs as `CN=Academic-Solutions`
(`AcademicSolutions.TermPoint_d3gb38k4yrz2r`), the same identity as GregDesktop's installed TermPoint, which is a
**sideload 1.2.4**, not a Store install. So the MSIX upgrades it, after which no 1.2.4 is left to check the read-only
gate; and a sideload never writes the `MinimumVersionToWrite` stamp. Order: **step 3 first** (stamp with a Debug
build acting as a Store install, `TERMPOINT_INSTALL_CHANNEL=Store`, the README's method; check in the installed
1.2.4), then 1 and 2.
1. Install the 1.2.5 MSIX beside the Store 1.2.4 and start it. Expect: settings kept (the Store app's); What's new
   shows once, wrapped, "Changed behavior" in bold; its link opens the Access help page, and the page's video link
   opens YouTube.
2. Open `BIOL-msix\BIOL-TT.db`. Expect: "Cohort 1" (by tag) and "BIO105" (by course) appear as access watches. Save.
   Expect: the conversion is written (schema version 2, no `ProgramWatches` rows); no stamp (a sideload).
3. Debug build with `TERMPOINT_INSTALL_CHANNEL=Store`: open `BIOL-stamp\BIOL-TT.db`, make an edit, save. Expect the
   stamp 1.2.5 and its reason. Then open that copy in the Store 1.2.4. Expect: read-only, with the approved reason
   and the Open Microsoft Store button.

**B. Ordinary use on the share (Alice writer, Bob reader)**
4. Alice: plain drags, an Alt drag of a Tue/Thu section, a Shift drag to an odd time, an auto-scrolled drag, two
   right-click edits, marks; a Custom meeting set to "1-5, 8+"; an overlap permitted ("Overlaps with…"); an access
   watch started from a tag. Don't save yet.
5. Bob opens read-only. Expect: none of Alice's unsaved work shows, even after Refresh View; his tiles don't lift;
   he can mark (his alone); edit items greyed.
6. Alice saves; Bob clicks Refresh View (readers don't refresh by themselves). Expect: Bob sees every change: moved meetings, "1-5, 8+", the permitted overlap, the
   watch and its marks.

**C. Undo against the share (Alice)**
7. Alice undoes a few steps (Ctrl+Z, then back to a point with the edit list), redoes one, saves. Expect: Bob sees
   exactly the result after the save.
8. Alice makes changes, then undoes back to her last save. Expect: no "Unsaved changes"; closing asks nothing. (The
   close still saves, with the same data: undo keeps the dirty marker by design.)
9. Permit an overlap, save, undo it, save again. Expect: Bob sees it come and go; the Access marks follow.
10. Detached Schedule View on a second monitor: drag, Alt, auto-scroll, the open-card refusal, Ctrl+Z and Ctrl+Y.

**D. Closing and switching (Alice)**
11. With unsaved changes: close and answer Cancel (nothing happens), then Don't Save (closes; reopen shows the last
    save, and the share is unchanged), then Save (closes; reopen shows the changes).
12. Unsaved changes plus a section card with unapplied changes: close. Expect: one question, naming the card.
13. Unsaved changes, then File → Open another database, and Restore from Backup. Expect: the same question first.
14. A drop during a save: clumsy on ("degraded"); Alice saves and drops a meeting while "Saving…" shows. Expect: the
    save finishes; the drop is never lost: in this save if made before its snapshot, otherwise unsaved and in the
    next save (check from Bob).

**E. Lock loss and takeover**
15. Alice has unsaved work, Access tab open. Suspend her TermPoint (Resource Monitor) until Bob can take over; Bob
    takes over and saves a change; resume Alice. Expect: the lost-lock message; her work is kept and offered as a
    separate copy (Bob changed the database); the Access tab shows no error; nothing lifts in her grid.
16. Same, but Bob takes over, changes nothing and closes. Expect: on resume Alice quietly re-acquires the lock (no
    message) and carries on; her next save works. 16b: Bob saves before closing. Expect: Alice's next save is
    refused with one plain message; her work is kept.
17. Crash: with unsaved work, end Alice's TermPoint in Task Manager (by process, never by name). Reopen. Expect:
    "Restore Unsaved Changes?"; the work comes back unsaved, with no undo steps; a save works.

**F. Afterwards**
18. Copy the shared database to the scratchpad (never query it in place) and check moved meetings, the stored weeks
    (spelled out: "1,2,3,4,5,8,…,18"), permitted overlaps and watches against what was done.
19. Read both computers' logs for errors and "Meeting drag dropped without saving".
20. `MinimumVersionToWrite`: Yes for 1.2.5 (Access); confirm No for click-and-drag, Undo and week ranges against what
    step 18 found; mark the Store submission mandatory.

macOS (Option for the group drag, trackpad, auto-scroll) only if a Mac is handy.

**Step 1's database (Greg, 2026-12-07):** a copy of `C:\ProgramData\TermPoint\UFV\BIOL\BIOL-TT.db`. Checked on a
copy: schema version 0, two old program watches ("Cohort 1", by tag; "BIO105", by course), so both kinds convert.
Always a copy: Greg's Store 1.2.4 uses that file daily, and once 1.2.5 saves it, 1.2.4 opens it read-only.

</details>

<details>
<summary>Test runs</summary>

- 2026-12-07 field test A3 **passed**: a Debug build acting as a Store install opened `BIOL-stamp`, edited, saved:
  schema 2, `ProgramWatches` empty, stamp 1.2.5 with the approved reason. GregDesktop's sideload 1.2.4 then opened
  it read-only with the red banner and reason (no Store button: a sideload).
- 2026-12-07 field test A1 **passed**: the 1.2.5 MSIX (ea0f74f plus the version bump) installed over the sideload
  1.2.4; What's new showed; its Access help link and the page's video link work.
- 2026-12-07 field test A2 **passed**: the installed 1.2.5 opened `BIOL-msix`; Cohort 1 and BIO105 came through as
  access watches; after an edit and save: schema 2, `ProgramWatches` empty, no stamp (a sideload). Part A done.
- 2026-12-07 Part B setup: GregSurface on the same 1.2.5 MSIX; the share's test database reset from its master
  (hash 925AD29A, matching).
- 2026-12-07 B5-B6 **passed**: Bob (reader) didn't see Alice's unsaved edits; after Alice's save and Bob's Refresh
  View, they came through. The plan's "next poll" was wrong (copied from the 2026-11-16 drag plan): a reader
  refreshes only with Refresh View. **Finding:** Bob's right-click on a section tile shows no menu at all, though
  the code opens it for readers (marks; edit items disabled). Open: an error while loading, or a popup placed
  off-screen at the Surface's display scaling; probe: the Surface's log after a right-click.
  **Resolved:** the log shows Bob ran the **Store 1.2.4** (`v1.2.4.0`, channel Store) from 12:55: on the Surface
  the sideload MSIX installs beside the Store app, so two TermPoints are installed. 1.2.4 readers have no
  right-click menu (reader marks are new in 1.2.5), so not a bug. B5-B6 to redo with Bob on 1.2.5 (check About).
- 2026-12-07 B5 **passed** with Bob on 1.2.5: the right-click menu opens for a reader; Mark Section works; Bob's
  marks are his alone.
- 2026-12-07 B6 and C7 **passed** on 1.2.5: Alice's edits, undos (Ctrl+Z and back to a point), a redo and a save
  reached Bob exactly, after his Refresh View.
- 2026-12-07 C8 **passed, as designed** (after a detour). Both tries: Alice edited, undid everything ("Unsaved
  changes" went away), closed, and was asked nothing. Each close still logged "Save completed successfully" and
  rewrote the shared file: the first time with different bytes (fingerprint 76D7… to 2FD9…), the second time
  identical (EAEF…). By design: undo never removes the dirty marker (`SectionHistory` remarks; no new path that
  deletes unsaved work, rule 3), so the close's save is a real one, of the same data. The plan's "file unchanged"
  expectation was wrong. Left as is for 1.2.5 (no save-path change late in a release); harmless, one extra write.
  **Detour, for next time:** the share's clock runs ~92 s ahead of GregDesktop's, so a share timestamp looked like
  a write after Alice closed and was blamed on a second TermPoint (a Store 1.2.4) on the Surface. Wrong: the
  Surface log shows its 1.2.4 closed at 13:06 and its 1.2.5 only read; the desktop log shows the close-saves.
  Allow for the clock skew, and read Greg's real logs (he copies them; Claude's shell sees a merged view).
- 2026-12-07 C9 and C10 **passed**: a permitted overlap saved, undone and saved again reached Bob each time, Access
  marks following; detached Schedule View: drag, Alt, auto-scroll, open-card refusal, Ctrl+Z and Ctrl+Y. Part C done.
- 2026-12-07 D11-D13 **passed**: Cancel / Don't Save / Save at close; one question naming an open card's unapplied
  changes; the same question before File → Open and Restore from Backup.
- 2026-12-07 D14 **passed** (safety): with clumsy (110 ms, 2 %) several saves failed before one worked; the drop made
  while "Saving…" showed went out with that save. Expected: the save checks the lock and D over the network before
  its local snapshot, so a drop then is in the snapshot (and a failed try's later retry carries everything). A drop
  after the snapshot (during the upload) can't be timed by hand; `CheckoutServiceMidSaveEditTests` covers both
  (`EditBeforeTheSnapshot…`, `EditDuringTheUpload…`), passing in the 2026-12-07 run. Plan's expectation corrected.
  The failed saves' messages were clear (Greg). Part D done.
- 2026-12-07 E15 **passed**: Alice suspended 4 min with unsaved work and the Access tab open; Bob took over and saved;
  on resume Alice got the lost-lock message, her changes kept.
- 2026-12-07 E16 **passed, as designed**: Bob took over, changed nothing, closed; Alice resumed with **no** message
  and kept writing; her save went through and Bob saw her edits. By design (`CheckoutService.TryRecoverRemovedLockAsync`):
  a missing lock with no new holder is quietly re-acquired; the next save's check that D is as last seen is the
  guard. The plan's expectation (lost-lock message, changes offered back on reopen) was wrong; Greg spotted it.
- 2026-12-07 E16b and E17 **passed**: Bob saved before closing, so Alice's next save was refused with one plain
  message, work kept; a crash (Task Manager) gave Restore Unsaved Changes, the edits back unsaved with an empty
  edit list, and a save worked. Part E done.
- 2026-12-07 F18 **passed** (a copy of the shared file against its master): the Custom meeting stored spelled out
  ("1,2,3,4,5"); two permitted overlaps; a tag with `isAccessWatch`; 10 sections' meetings changed only in day,
  start/end (plus the room and frequency edits made); new section fields only `permittedOverlaps` and
  `deliveryTypeId`.
- 2026-12-07 F20 **confirmed**: Access Yes (already raised; new fields `permittedOverlaps`, `deliveryTypeId`,
  `isAccessWatch`); click-and-drag No (day and start only); week ranges No (spelled out); Undo No (existing fields
  written back). Left for Greg at submission: mark the Store submission mandatory.
- 2026-12-07 F19 **passed**: both computers' final logs have no ERROR or WARN line and no "Meeting drag dropped
  without saving"; the desktop's 6 REPORT entries each match a test (crash, clumsy saves, takeovers); no leftover
  temporary file on the share. **The combined field test is complete.**
- 2026-12-07 Store package: `build-msix.ps1 -Store` with the Partner Center identity from `dev-console\config.ps1`,
  from 6b370f5: `Academic-Solutions.TermPoint` 1.2.5.0, unsigned, no .pdb, all 33 Help files. Submitted as a
  **package flight** (Greg: to avoid last release's trouble; a flight has its own Packages page and submission,
  separate from the public one). A "doesn't include packages for all device families" warning showed only before
  the upload. Next: certification, Greg's check on both computers, then Promote to non-flighted submission.
- 2026-12-07: the flight passed certification and Greg's check; the same package went public as a mandatory
  update, with the release notes in `store-release-notes-draft.txt`. 1.2.5 is out on the Microsoft Store.
- 2026-12-07 at ea0f74f: both compile checks clean; full suite with the harness (`TERMPOINT_HARNESS=1`), 5552
  passed, 0 failed, 4 skipped (all on-demand: the random-walk shard, which the harness spawns itself, two UBC
  measurements and the import stress kit). 33.5 min. The .trx was kept in that session's scratchpad only.

</details>

<details>
<summary>Dead ends</summary>

None yet.

</details>
