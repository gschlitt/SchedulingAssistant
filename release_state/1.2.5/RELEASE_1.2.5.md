# TermPoint 1.2.5: release ledger

**Goal:** to be set by Greg (the unassigned candidate work is in [backlog-1.2.5.md](backlog-1.2.5.md)).
**MinimumVersionToWrite:** Yes: permitted overlaps store a new section field; raised to 1.2.5 in code (2026-12-02). Mark the Store submission mandatory.
**Updated:** 2026-12-07

## Work

<details>
<summary><b>1.2.5 release testing</b> · In progress · **ACTIVE**</summary>

**Goal:** 1.2.5 is fit to ship: the full suite and the harness pass, and one combined field test on the network share covers every 1.2.5 change that touches saving, locking or stored data. Done means a clean run, recorded in the notes.

**State:** In progress; ACTIVE 2026-12-07. Compile checks, full suite and harness pass at ea0f74f; the combined field
test passed on 2026-12-07 (every step, in the notes), and each item's `MinimumVersionToWrite` answer is confirmed.

<details>
<summary>Steps (1 left)</summary>

1. At submission, Greg marks the Store submission mandatory.

</details>

**Open questions:** none.

Notes: [release-testing/NOTES.md](release-testing/NOTES.md)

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
<summary><b>User help rethink for 1.2.5</b> · Done</summary>

**Goal:** users learn what 1.2.5 changed (Save and Undo, access watches, dragging meetings, the other new features) from one coherent set of help: What's new, help pages and a video. Done means it is in the app, with wording approved by Greg.

**Outcome:** 2026-12-07 (5acee6e, 56a8f3f, ea0f74f): out-of-date help pages fixed and three unlisted pages added to the Help flyout; the Access page rebuilt from Greg's text with a Quick Start, tips, pictures and Greg's 4K video; What's new in Greg's wording (bold, wrapping, links to the Access page). Moved to the backlog: demo data and the first-time Access tour, and the labeled Schedule View picture ("Renovate Help"). Notes: [help-rethink/NOTES.md](help-rethink/NOTES.md).

</details>

<details>
<summary><b>Undo and rollback before saving</b> · Done</summary>

**Goal:** an administrator can experiment freely. Until they press Save they can step back through section changes (drags, right-click edits, card Applies, creates, deletes, copies) or throw them all away. The shared database changes only when they save; closing with unsaved changes asks Save / Don't save / Cancel. Done means the feature in the app, field-tested, with a "What's new" line for the changed behaviour.

**Outcome:** 2026-12-07 (ea0f74f, the 1.2.5 release candidate): built, full suite and harness pass, Greg's hand checks and the combined field test passed (release-testing notes: C7-C10, D11-D14, E15-E17). Learned there: undoing everything still lets the close save (the dirty marker is kept on purpose). `MinimumVersionToWrite`: No. Notes: [undo/NOTES.md](undo/NOTES.md).

</details>

<details>
<summary><b>Access Analyzer and easy access watches</b> · Done</summary>

**Goal:** administrators see at a glance whether students can still take every course of a watched set (a full "slate" of one section per component), see what each change does for students, and create watches easily. Done means the feature in the app, field-tested.

**Outcome:** 2026-12-07 (ea0f74f): built, every app check done, the old program watches' conversion and the 1.2.5 stamp checked on a real database copy, and the combined field test passed. `MinimumVersionToWrite`: Yes (raised to 1.2.5). Q18 and Q28 left open on purpose; later work is in the backlog. Notes: [access-analyzer/NOTES.md](access-analyzer/NOTES.md).

</details>

<details>
<summary><b>Click-and-drag moving of meetings in Schedule View</b> · Done</summary>

**Goal:** on a busy schedule, an administrator can rearrange existing meetings by mouse in Schedule View, in the way people expect from other click-and-drag tools, smoothly and reliably. Sections are still created and fully edited in the Section List; the grid only moves meetings (the common quick edits, like today's right-click ones). Done means the feature is in the app and field-tested.

**Outcome:** 2026-12-07 (ea0f74f): built, hand-checked by Greg on a busy real schedule, and the combined field test passed (readers, saves, lock loss, detached view). macOS not tried. `MinimumVersionToWrite`: No, confirmed from the saved data (day and start only). Notes: [click-drag-meetings/NOTES.md](click-drag-meetings/NOTES.md).

</details>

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

**Outcome:** 2026-11-17 (8478980 and the closing commit): two upright blue tags with the approved hover, plus a "Clear all tags" button in the Tags popup. Full suite passes, Greg's hand check passed. `MinimumVersionToWrite`: No (nothing saved). Section View cards were left without the mark (later, if at all). Notes: [multi-tag-mark/NOTES.md](multi-tag-mark/NOTES.md).

</details>

<details>
<summary><b>Avalonia bug post: section list "jump" under virtualization</b> · Done</summary>

**Goal:** a well-written, reproducible Avalonia bug post (a tiny stand-alone repro plus the text), ready for Greg to file.

**Outcome:** 2026-11-16 (ce663d6): stand-alone repro in the tools folder, bug confirmed on 12.1.6 and on main's nightly; a short comment for the matching open Avalonia issue is ready for Greg to post. Retiring the workaround once Avalonia fixes it is a backlog line. Notes: [avalonia-list-jump-bug/NOTES.md](avalonia-list-jump-bug/NOTES.md).

</details>
