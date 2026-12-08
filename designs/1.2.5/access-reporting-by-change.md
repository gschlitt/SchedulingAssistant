# Access: reporting by change (design revision, 2026-11-30)

**Status:** APPROVED by Greg 2026-11-30, wording included; ready to build. Revises Phase 3's Access panel (§1), a
watch's detail (§3) and the notices of [access-analyzer.md](access-analyzer.md); the analysis itself stays.
Discussion: the item notes, "Reporting rework" (2026-11-30). Greg's answers are at the end.

## Why

We built the Access tab as if each watch were optimised on its own: click into it, work through its problems and
suggestions. But most edits touch several watches, and the others' summaries go out of sight once a watch is open.
The user works across the watches that are on (all the 2nd-year watches, then the 3rd-year ones), and what they
want to see is **change**: did that make things better or worse, and for whom.

## The story

Alice schedules UBC's 2nd year. She has CPEN-Y2, ELEC-Y2, MECH-Y2 and BMEG-Y2 on, and the schedule is saved.

**Today.** She opens MECH-Y2. The panel turns into MECH-Y2's page; the other three watches are gone from view. She
moves MECH220 101 as suggested. MECH-Y2's page improves. A notice says what that one edit did. BMEG-Y2 lost a
tutorial, but Alice only finds out if she reads the notice or goes back to the list. She makes three more moves.
Each gets its own notice, and none of them shows where the four watches stand now compared with the saved schedule.

**With this revision.** All four watches stay in the panel. Alice clicks MECH-Y2 and it expands where it is; the
other three stay visible above and below. She drags MECH220 101. While she holds it over Tuesday 10:00, a small box
by the pointer says:

> **MECH-Y2:** would add access to 9 sections
> **BMEG-Y2:** would lose access to CPEN221B T1A

She drops it on Thursday 10:00 instead, where the box said only MECH-Y2 would change. The panel now shows, in blue,
under MECH-Y2's name: "Added access to 9 sections ▸". She tries one more move, which costs ELEC-Y2 a lab. ELEC-Y2's
row turns blue: "Lost access to ELEC201 L2B". She presses Undo, and ELEC-Y2's line disappears. MECH-Y2's line stays,
because it describes the change since the save, not the last edit. She saves, and all the blue lines go: this is her
new starting point.

Bob, a reader, refreshes onto Alice's save: his panel starts fresh too, with no blue lines.

## The panel

1. **Every watch that is on stays in the list**, in the same order as now. The summary on each row stays what it is
   today; we'll revisit it later.
2. **Clicking a row expands it in place.** Its detail is what the detail page shows today. Several rows can be
   expanded at once, and the panel scrolls. Expanding doesn't hide anything.
3. **Schedule View still follows one watch,** chosen with a "Show on grid" eye on each row; only one is on at a time,
   and expanding a row doesn't change the grid. The marks and suggestion lines that are left stay as they are.
4. **Shares line on every row** (under the summary, expanded or not): the watches that are on and share sections with
   it, named without counts: "Shares sections with CPEN-Y3 and ELEC-Y2." Each watch name is a link that expands that
   watch and scrolls to it. Hover: "Sections both watches can use." Omitted when none are shared.
5. **Notices go entirely**, both the list and its wording. The change lines replace them.

## Change since the last save

**Where it shows.** One line under the watch's name, in a single "changed" colour (a bright blue in
`AppColors.axaml`), whether the change is a gain or a loss. A watch with no change shows no line.

**What it compares.** The watch now against the watch at the **starting point**: the database as opened, saved,
refreshed (reader), taken over or switched to. It is the net change, so an edit that puts back what an earlier edit
took away cancels out. Undo and redo just recompute it. A save makes a new starting point and every line goes.

**Resetting one watch.** When a watch's definition changes, its own starting point resets: ticking or unticking a
course, editing its filter, turning it on, or changing a course's components. (Those edits aren't schedule moves, so
a "change" line would mislead.)

**What counts, in this order** (losses and gains are symmetrical):

| Event | Loss | Gain |
|---|---|---|
| Full slate | "No full slate now." | "Has a full slate again." |
| One-section watch | "Its sections no longer fit together." | "Its sections fit together again." |
| No full slate, either way | "Further from a full slate: CIVL315 and EOSC323 can't fit now." | "Closer to a full slate: only CIVL315 can't fit now." |
| A course leaves or joins | "CIVL315 left the watch." | "CIVL315 joined the watch." |
| New sections no slate can use (Greg, 2026-12-03) | | "CHEM101 L5 joined the watch, but no slate can use it." (neutral: not a loss, not shown when the watch had no full slate before) |
| Depends on a section | "Every slate now uses MECH220 101." | "Slates no longer all use MECH220 101." |
| Campuses (Multi-campus on) | "Every slate now mixes campuses." | "Slates no longer all mix campuses." |
| Sections | "Lost access to CHEM213 TU1." | "Added access to CHEM213 L1A and TU3." |

"Access to a section" means a slate that counts can use it (it isn't stranded). Section names are grouped by course,
as the notices group them now ("CHEM213 L1A and TU3"). When a watch has a full slate at only one of the two points,
its section gains and losses aren't listed: "Has a full slate again" or "No full slate now" says it.

Several events join with " · " (for example "Has a full slate again · CIVL315 joined the watch").

**Big changes.** When a line would name more than 4 sections, it is collapsed:
"Added access to 9 sections in 3 courses · Lost access to 2 ▸". Clicking ▸ opens the full list, one course per line.

## While editing (the change of this one edit, not the accumulated one)

**Drag box** (replaces today's drag line, in the same place by the pointer). For each watch the held spot would
change, the same events as the table above, with "would": "**MECH-Y2:** would add access to 9 sections". The comparison
is with the schedule just before the drag, so the meeting leaving its old place counts as part of the change. Every
changed watch is shown in full; we'll decide on trimming once we've seen it in use. Nothing is shown when no watch
would change.

**Section card before Apply.** The same lines, near the bottom of the open card just above Apply, under a small
heading "If applied:".
They update as the day and time, tags or section type change. Tags and section type change which watches the section
belongs to, so the watches checked are those covering the section before the edit and those covering it after. When
the card's fields are incomplete or invalid, no lines are shown.

## What changes underneath (compact)

- **Engine:** `AccessNotices.Compare` reports only the worst loss today. It gains a full comparison: every event in
  the table, both ways, per watch, still structured data only. "Closer/further" compares `BestPartial` when both
  points have it complete. `WhatIf` returns the full comparison too, and takes the pre-edit section so that tags
  changing are covered.
- **Session state:** `AccessState` keeps a starting point per semester (the `SemesterAccess` at open, save, refresh,
  takeover or semester switch) and per-watch resets. Today's `Notices` and `NoticesChanged` are replaced by change
  lines, rebuilt whenever the current snapshot is rebuilt (after each edit completes, and after undo and redo).
- **UI:** `AccessTabView.axaml` goes from three pages to one list with expandable rows (one detail view model per
  expanded row). This is also the moment to split `AccessWatchDetailViewModel` (code health item 3). The section card
  gets an "If applied" area. The drag box keeps its place and only changes its lines.
- **Wording:** all of it in `AccessText`. The notice wording retires.
- **Cost:** a comparison against the starting point after each edit is what notices already do (all watches on the
  UBC copy take about 0.13 s, run off the UI thread as the drag line is). The card's lines run like the drag's:
  newest edit wins, cancelled when superseded.

## The four rules and the version question

Nothing here writes the database or stores anything new: the starting point lives in memory only. Rules 1–3 aren't
touched. Rule 4 (never confuse the user) is the one this serves: one line per watch, in plain words, and the lines
clear when saving, the moment the user would expect them to. `MinimumVersionToWrite`: No for this revision.

**What runs at the same time:** the change lines are rebuilt from the snapshot each edit already makes. A refresh,
takeover or demotion resets the starting point at the same place where today's code rebuilds the snapshot. The tests
pin each reset point and undo/redo.

## Greg's answers (2026-11-30)

1. Grid watch: a "Show on grid" eye on each row, one on at a time.
2. What's new: yes, reword the 1.2.5 entry around the change lines (new wording for Greg).
3. Collapse a change line past 4 named sections.
4. The card's "If applied:" lines go above Apply.
5. A watch turned on mid-session starts with no line: fine.
6. The shares line names the watches without counts, and shows on every row under its summary, not only when expanded.
7. The wording table is approved.
