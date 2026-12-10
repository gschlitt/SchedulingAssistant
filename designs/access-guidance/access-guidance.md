# Access guidance: problems, problem lines and a placement map

**Speculative: not slated for a release** (Greg, 2026-12-09). It grew out of 1.2.5's Access Analyzer while untangling
MECH-Y3 on the UBC import. Nothing here is built in the app. When it is slated, move this file to `designs/<release>/`
and give it a ledger entry.

- **Wireframe:** [wireframes/access-plan-r1.html](../wireframes/access-plan-r1.html) (round 1). It uses real MECH-Y3
  data with MANU-Y3 and IGEN-Y3, the watches that share its sections, and invented instructor initials. Its own JS
  engine recomputes everything after each drag.
- **How it got here** (probes, timings, Greg's reactions round by round):
  [release_state/1.2.5/access-analyzer/NOTES.md](../../release_state/1.2.5/access-analyzer/NOTES.md), "Guidance past
  two moves". Probes: [probes/knots-ubc-2026-12-08.txt](../../release_state/1.2.5/access-analyzer/probes/knots-ubc-2026-12-08.txt).
- **Related, in the backlog:** even spread (balance without capacities), enough seats.

## The story

**Today (1.2.5).** Alice schedules third-year Mechanical. She opens the MECH-Y3 watch: no full slate, "3 or more
moves". With Mark all conflicts on, the grid draws 15 conflict lines, and nothing says which ones matter. She moves a
section and the summary still says "3 or more moves", so she can't tell whether she helped. The drag box tells her
what each spot does, but only one spot at a time, as she hovers. She drops MECH368 101 (shared with Manufacturing,
MANU-Y3) where it helps MECH-Y3, and finds out afterwards that MANU-Y3 has lost one of its two MANU330 labs.

**With this.**
- The panel says MECH-Y3 needs 3 moves, shown as 3 problems. Each problem names the sections whose move would fix
  it ("MECH366 L1A or MECH375 101") and says how many good times each has.
- The grid draws only the 6 conflicts that make up those problems.
- When she presses on MECH368 101, the whole week is shaded at once:
  - green where the move fixes a problem and harms nobody;
  - amber where it harms another watch;
  - red where it makes things worse.
- An amber spot says how bad the harm is, in seat terms ("MANU-Y3 would lose MANU330 L0A, 1 of its 2 MANU330
  labs"), and whether one more move would put it right ("12 repairs").
- She drops it at Tue 12:00. The panel lists the harm to MANU-Y3 and puts MANU330 L0A on the grid (dashed) so she
  can drag it to one of its good times.
- The count reads "2 problems left". A few drags later MECH-Y3 has full slates and no other watch is worse off.

**The gap round 1 found.** The panel then says "All problems are solved", though 6 MECH-Y3 sections are stranded
(open question 1).

## What the user sees

1. **Problems.**
   - The fewest moves, split into problems that each need one section moved.
   - Each problem lists the sections whose move keeps to the fewest moves, with how many good times each has.
   - A problem that only appears once another is fixed is shown from the start, marked "after that".
   - When the best plans don't split into separate problems, they are listed as plans instead.
   - The count ticks down with each fix (today's "3 or more moves" never moves).
2. **Problem lines.** Only the conflicts that make up the problems are drawn (MECH-Y3: 6 of 15). MECH360 101's
   triangle goes, because MECH360 102 makes it harmless. Hovering a problem shows its lines. Mark all conflicts still
   draws every conflict.
3. **Good times.** The number beside each section counts the spots where moving it fixes its problem and harms no
   other watch. Spots are taken meeting by meeting, on every day and every half hour within scheduling hours.
4. **Placement map.** Pressing on a meeting shades every spot it could move to. Alt moves all the section's meetings
   that start at the same time, changing their start only.
   - **Green:** fewer problems, or another watch's harm repaired, with no harm.
   - **Light amber:** fewer problems, but a small harm to another watch (it loses under half of a component, e.g.
     1 of its 3 labs).
   - **Dark amber:** fewer problems, but a serious harm to another watch: it loses half or more of a component, has
     no full slate left, or needs more moves.
   - **Red:** more problems.
   - **Blank:** no change.
   - **Hatched:** outside scheduling hours.

   A bar says what the spot under the pointer would do, in seat terms. The map never picks a time.
5. **One move further.** Each amber spot carries "n repairs" or "no repair". A repair is a single move of another
   section's meeting that puts the harmed watch right, keeps the gain and harms nothing else. The bar names the
   repairs: "One more move would put MANU-Y3 right: MANU330 L0A (12 good times)."
6. **Harm to other watches.** After a harmful drop, the panel lists what each harmed watch has lost compared with the
   real timetable, and the moves that would put it right. Those sections appear on the grid (dashed, amber marker)
   so they can be dragged. Their map shows green where the watch gets back what it had.

## Rules

- **Full slate and stranded** mean what they mean in 1.2.5: a stranded section is one that no full slate can use.
- **Knot:** a smallest set of courses that can't be taken together. Any fix has to move a section of a knot's
  courses.
- **Fewest moves:** "smallest knot first" branching with iterative deepening. Free one of the knot's sections by
  moving it to a free time, then recurse. This is exact and finds every best plan. Knots on their own mislead: a
  bigger knot can hide behind a smaller one on the same courses (MECH327 + MECH328 + MECH368 behind
  MECH328 + MECH368).
- **Problems** come from factoring the best plans. A section's class is the set of sections that can replace it in
  every best plan; MECH-Y3's 16 plans factor into 2 × 2 × 4.
- **A problem's lines** are every conflict that belongs to some minimal cause: a set of conflicts that alone keeps
  the courses apart, with none spare. This doesn't depend on order. A narrower test, "ignoring this one conflict
  fixes it", misses some of the lines.
- **Harm** is measured against how things stand before the drag. A watch is harmed if it loses its full slate, has a
  section newly stranded, or needs more moves. "Harm to other watches" in the panel compares with the real timetable
  (the database as opened).
- **Repair:**
  - A single move of another section's meeting, within scheduling hours.
  - Afterwards, the harmed watch is no worse than before the first move, the main watch keeps its gain, and no
    other watch is worse.
  - Sections that wouldn't fix the harm even if moved to a free time are skipped first.
  - It looks one step ahead only (a repair must itself be clean), so the cascade stops by construction.
- **Scheduling hours:** 8:00 to 18:00, and a meeting must end by 18:00 (fixed in the wireframe).
- **Instructor clashes:** switched off (Greg, 2026-12-08) and kept behind one switch (`CHECK_INSTRUCTORS`). When on,
  a spot where an instructor is busy is light amber and hatched, and good times and repairs need the instructor to
  be free.
- **Cost (UBC):**
  - Knots plus branching take 9-83 ms per watch, and 0.8 s for all 24 watches with no full slate.
  - ELEC-Y4 needs 8 or more moves; there, a summary is the honest answer.
  - A watch's result depends only on which of its sections the moved meeting clashes with, so spots share answers.
    One pickup takes 0.25-0.6 s in the browser, and the look-ahead for 32 amber spots about 0.3 s.
  - All of it runs in the background: fill the map in as results arrive, and cancel on drop.

## Open questions

1. **Stranded sections as the next round.**
   - Proposed: say "All problems are solved" only when there is a full slate and nothing is stranded.
   - Otherwise each stranded section becomes a problem, with sections stranded for the same reason grouped into one.
     It is solved by the same search, with that section required in the slate.
   - The map counts the main watch's own stranding as harm, and freeing a section as a gain.
   - Open: does every stranded section count? MECH360 101 serves IGEN-Y3, and MECH-Y3 may be meant to take 102.
     Under even spread it still matters.
2. **What it replaces in 1.2.5:** the "3 or more moves" summary, the suggestion lines and the suggested moves, and
   how it fits beside the drag box.
3. **Scheduling hours and start times:** should the hours be a setting per database? The academic year's legal start
   times could replace the 30-minute grid.
4. **Instructor clashes:** turn them back on, and decide how to show them.
5. **Deeper chains:** a repair that itself needs a repair isn't counted.
6. **Balance:** should the map also count harm to even spread (backlog)?
7. **Round 1 questions not yet answered:** is "after that" on a later problem clear or confusing? Are good times
   useful, or noise?
8. **IGEN-Y3:** 1.2.5 says 0 moves ("doesn't apply"), but branching finds 1. Unexplained.
9. **Wording:** all of it is draft and needs Greg's approval before coding.

## Not covered

- Rooms.
- Changing a meeting pattern (days, length).
- Moving several sections to make room, beyond one repair.
- Students outside any watch.
- Seats.
