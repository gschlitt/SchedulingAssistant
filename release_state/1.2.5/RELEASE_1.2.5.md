# TermPoint 1.2.5: release ledger

**Goal:** to be set by Greg (the unassigned candidate work is in [backlog-1.2.5.md](backlog-1.2.5.md)).
**MinimumVersionToWrite:** Yes: permitted overlaps store a new section field; raised to 1.2.5 in code (2026-12-02). Mark the Store submission mandatory.
**Updated:** 2026-12-03

## Work

<details>
<summary><b>Undo and rollback before saving</b> · In progress</summary>

**Goal:** an administrator can experiment freely. Until they press Save they can step back through section changes (drags, right-click edits, card Applies, creates, deletes, copies) or throw them all away. The shared database changes only when they save; closing with unsaved changes asks Save / Don't save / Cancel. Done means the feature in the app, field-tested, with a "What's new" line for the changed behaviour.

**State:** On branch 1.2.5: built and committed; full suite and harness pass; all wording approved, one 1.2.5 What's-new entry.
Every app check done: Greg has used it throughout 1.2.5 and it works well (2026-12-03). Its field test is in the release-testing entry; it closes with that.

<details>
<summary>Steps (0 left)</summary>

None: the field test lives in the release-testing entry.

</details>

**Open questions:** none.

Notes: [undo/NOTES.md](undo/NOTES.md). Design: [designs/1.2.5/undo.md](../../designs/1.2.5/undo.md).

</details>

<details>
<summary><b>Access Analyzer and easy access watches</b> · In progress · **ACTIVE**</summary>

**Goal:** administrators see at a glance whether students can still take every course of a watched set (a full "slate" of one section per component), see what each change does for students, and create watches easily. Done means the feature in the app, field-tested.

**State:** On branch 1.2.5. Built and every app check done; all wording and the version reason approved. Added 2026-12-03:
a change line for new sections no slate can use, and the eye above "Access watch" (not yet seen in the app).
Nothing left to build; it closes with the help-rethink and release-testing entries. The demo shows Access as it is until then.

<details>
<summary>Steps (0 left)</summary>

None: help and checks live in their own entries.

</details>

**Open questions:** which entry becomes ACTIVE next (help rethink or release testing). Left open on purpose: Q18 (extra component names), Q28 (components set up as separate courses; a later feature).

Notes: [access-analyzer/NOTES.md](access-analyzer/NOTES.md). Design: [designs/1.2.5/access-analyzer.md](../../designs/1.2.5/access-analyzer.md); revision [access-reporting-by-change.md](../../designs/1.2.5/access-reporting-by-change.md).

</details>

<details>
<summary><b>User help rethink for 1.2.5</b> · Not started</summary>

**Goal:** users learn what 1.2.5 changed (Save and Undo, access watches, dragging meetings, the other new features) from one coherent set of help: What's new, help pages, tours and demo data. Done means it is in the app and the WASM demo, with wording approved by Greg.

**State:** Not started. Set up by Greg on 2026-12-03 so help is written once for the release, after the other items are done. Collected so far in the notes: Access's teaching plan, drafts and agreed sentences.

<details>
<summary>Steps (4 left)</summary>

1. Decide the shape with Greg: what each feature needs (What's new line, help page, tour, video) and in what order.
2. Rewrite What's new: the current 1.2.5 banner's access bullet is out of date and must not ship as it is.
3. Help pages and tours (the "What's an access watch?" page and a first-time Access tour first); wording to Greg before code.
4. Demo data that shows access watches properly (real components and program tags; teach the exporter the new fields).

</details>

**Open questions:**
- Which features get a tour, a page, a video, or only a What's new line?
- Demo data source: an anonymised slice of the UBC data, or hand-built?

Notes: [help-rethink/NOTES.md](help-rethink/NOTES.md)

</details>

<details>
<summary><b>1.2.5 release testing</b> · Not started</summary>

**Goal:** 1.2.5 is fit to ship: the full suite and the harness pass, and one combined field test on the network share covers every 1.2.5 change that touches saving, locking or stored data. Done means a clean run, recorded in the notes.

**State:** Not started. Set up by Greg on 2026-12-03 to replace each item's own field test. Runs once the items' app checks are done.

<details>
<summary>Steps (4 left)</summary>

1. Write the field-test plan from each item's notes (Access, Undo, click-and-drag, Custom week ranges); Greg approves it.
2. Both compile checks, the full suite and the harness, each with a .trx.
3. Run the field test (`docs/dev/field-testing.md`); fix or file what it finds.
4. Confirm each item's `MinimumVersionToWrite` answer against what was saved; mark the Store submission mandatory.

</details>

**Open questions:** none yet.

Notes: [release-testing/NOTES.md](release-testing/NOTES.md)

</details>

<details>
<summary><b>Click-and-drag moving of meetings in Schedule View</b> · In progress</summary>

**Goal:** on a busy schedule, an administrator can rearrange existing meetings by mouse in Schedule View, in the way people expect from other click-and-drag tools, smoothly and reliably. Sections are still created and fully edited in the Section List; the grid only moves meetings (the common quick edits, like today's right-click ones). Done means the feature is in the app and field-tested.

**State:** On branch 1.2.5: the whole feature is built and committed (drag, Alt group drag, marks, auto-scroll), hand-checked by Greg on a busy real schedule; full suite passes. Field test planned (notes) but postponed by Greg on 2026-11-16 while other work goes first.

<details>
<summary>Steps (1 left)</summary>

1. Field test (plan in the notes: drops around saves, readers, takeover, lock loss; detached view; macOS if handy); Greg confirms the `MinimumVersionToWrite` answer (proposed No: same fields as the section editor).

</details>

**Open questions:** none. (Undo: its own entry since 2026-11-26.)

Notes: [click-drag-meetings/NOTES.md](click-drag-meetings/NOTES.md). Design: [designs/1.2.5/click-drag-meetings.md](../../designs/1.2.5/click-drag-meetings.md).

</details>

<details>
<summary><b>Section details in Schedule View's right-click menu</b> · Done</summary>

**Goal:** right-clicking a section line in Schedule View shows its instructors' full names (always, even for one instructor), its section type and its tags. The tile keeps its shortened initials. Done means it is in the app and hand-checked by Greg.

**State:** Done 2026-11-16: built to Greg's approved mock-up, full suite passes, Greg's hand check passed. Also fixed: the menu jumped when its instructor list scrolled (bug since 1.2.4). `MinimumVersionToWrite`: No (nothing saved).

<details>
<summary>Steps (0 left)</summary>

None.

</details>

**Open questions:**
- Setting filters from the right-click (Greg's first idea): skipped for now; later in this entry, or its own entry?

Notes: [grid-right-click-details/NOTES.md](grid-right-click-details/NOTES.md)

</details>

## Closed

<details>
<summary><b>Notices lost behind licence banners (WN1 and related)</b> · Done</summary>

**Goal:** no notice can be lost for good, or hidden indefinitely, because a licence or trial banner is occupying the one banner slot. The "What's new" banner must be shown (or dismissed) before it counts as seen, and an undismissable licence notice must not block errors and warnings behind it.

**Outcome:** 2026-12-03 (the handoff commit of that day): pin and yield (Greg's choice): a notice that can't be closed gives way to every other notice and comes back after; What's new counts as seen only once shown. Full suite passes, Greg's hand test passed. `MinimumVersionToWrite`: No (only the local settings file). Notes: [lost-notices/NOTES.md](lost-notices/NOTES.md).

</details>

<details>
<summary><b>Week ranges in Custom frequency; blank weeks no longer saved as weekly</b> · Done</summary>

**Goal:** the meeting editors' Custom weeks box accepts ranges (1-5) and open ranges (8+) as well as lists, with hover help and a clear message for each mistake; every display of a frequency shows ranges; Apply refuses blank or wrong weeks instead of saving the meeting as weekly. Done means it is in the app and hand-checked by Greg.

**Outcome:** 2026-12-03 (1e75075): ranges and open ranges in the weeks box, Apply refuses blank weeks. Full suite passes, Greg's hand check passed. `MinimumVersionToWrite`: No. Field test in the release-testing entry. Left open: the import message for text like "fortnightly" mentions only plain week lists (reword to mention ranges?). Notes: [custom-week-ranges/NOTES.md](custom-week-ranges/NOTES.md).

</details>

<details>
<summary><b>Late lock acquire holds a lock nobody uses</b> · Deferred</summary>

**Goal:** a lock acquire that the app gave up on (5 s deadline) can never leave this computer holding a live lock it doesn't know about. Found by the 2026-11-14 hang/deadlock audit; backlog item N2.

**Outcome:** 2026-12-03: deferred by Greg to a later release (rare, no data at risk, touches every lock-taking path); now a line in [backlog.md](../backlog.md). Nothing built. Notes: [late-lock-acquire/NOTES.md](late-lock-acquire/NOTES.md).

</details>

<details>
<summary><b>Mark sections that carry more than one of the shown tags</b> · Done</summary>

**Goal:** when the Tags filter shows "any of the checked tags" with two or more ticked, a Schedule View section line carrying two or more of them gets a mark at its right edge, with a hover naming the tags; the line's instructor-names hover goes.

**Outcome:** 2026-11-17 (8478980 and the closing commit): two upright orange tags with the approved hover, plus a "Clear all tags" button in the Tags popup. Full suite passes, Greg's hand check passed. `MinimumVersionToWrite`: No (nothing saved). Section View cards were left without the mark (later, if at all). Notes: [multi-tag-mark/NOTES.md](multi-tag-mark/NOTES.md).

</details>

<details>
<summary><b>Avalonia bug post: section list "jump" under virtualization</b> · Done</summary>

**Goal:** a well-written, reproducible Avalonia bug post (a tiny stand-alone repro plus the text), ready for Greg to file.

**Outcome:** 2026-11-16 (ce663d6): stand-alone repro in the tools folder, bug confirmed on 12.1.6 and on main's nightly; a short comment for the matching open Avalonia issue is ready for Greg to post. Retiring the workaround once Avalonia fixes it is a backlog line. Notes: [avalonia-list-jump-bug/NOTES.md](avalonia-list-jump-bug/NOTES.md).

</details>
