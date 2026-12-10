# Access guidance: charter

**Draft, being written with Greg (started 2026-12-09).** This is the guiding philosophy for the design, not the design
itself. The current speculative design ([access-guidance.md](access-guidance.md)) and its wireframe are evidence for
this charter, not commitments: any of it may be discarded.

Each section below opens to more detail. The summary line of each is meant to stand on its own.

<details>
<summary><b>Purpose:</b> tell the user how healthy the timetable's placement is, and show them where a section can
go (and where anything it displaces can go), whether the reason to move it is ours or theirs.</summary>

1. **Assess health.** We assume the user has provided enough sections for the students they plan to enrol, but not
   that the sections are well *placed*. "Enough sections" only means something if students can reach them: placement
   decides how many sections are really usable. We point out the problems placement causes (see Kinds of problem).
2. **Guide moves.**
   - (a) To fix a problem we found.
   - (b) To move a section for the user's own reason, e.g. an instructor can't teach at that time.

   Both ask one question: where can this section go, and if others must move as a result, where can they go? The
   user needs a *route*, to some depth. (b) is the general case: there the user adds a constraint and health must be
   kept; in (a) health is the goal. Designing for (b) gives (a).

<details>
<summary><b>A route, as a conversation</b> (Greg, 2026-12-09)</summary>

- **User:** I need to move MATH 101.
- **TermPoint:** here's where it could go, with the estimated cost of each spot.
- **User:** moves MATH 101.
- **TermPoint:** now here's what needs fixing, with the sections that could move, and the estimated cost of each.
- **User:** has a look, and decides to back out and find MATH 101 a different home.
- …and so on, until the move is made and no problem is left that wasn't there at the start.

</details>

<details>
<summary><b>Kinds of problem:</b> possibility, capacity and robustness are in bounds; quality is not.</summary>

- **Possibility** (certain without seat data): no full slate; stranded section. Reported today.
- **Capacity** (needs sizes or an even-spread assumption): a section every slate uses; slates crowding into a few
  sections; watches competing for shared sections.
- **Robustness:** few slates; a watch one move away from having no full slate.
- **Quality** (out of bounds): students can attend, but badly (long days, big gaps). No safe assumptions hold across
  institutions and users.

</details>

</details>

<details>
<summary><b>Who it serves:</b> the scheduler, at every stage of the year: building, adjusting a rolled-over
timetable, and late changes.</summary>

The tool knows the timetable, not enrolment. Whether students have already registered in a section is the user's
concern.

</details>

<details>
<summary><b>The problem:</b> moving one section can quietly break another program's week, and nothing shows where a
section could go or what a move would knock on to.</summary>

Each section serves several programs' students, and a move that helps one can leave another with no workable week.
Fixing that may take a second move, and the second move can cause harm of its own. Today TermPoint can say after the
fact that a watch has no full slate. It can't say where a section could go, or what a move would knock on to.
Schedulers carry this in their heads, or find out at registration (first draft, Greg, 2026-12-09).

</details>

<details>
<summary><b>The loop:</b> problem, guideposts, move, the problem that move creates, guideposts again, until no problem is
left that the route didn't start with.</summary>

(Greg, 2026-12-09.) A problem names the sections whose move would fix it. TP answers with guideposts: those sections'
spots, each with its one-step cost (principle 6). The user makes a move, which creates the problem the cost predicted,
and the loop goes round. "A route, as a conversation" (under Purpose) is an example.

- **Two ways in, one engine.**
  - *TP finds the problem* in a watch, as the code already does: it may name several sections that could move.
  - *The user declares it* by saying "I need to move this" about one section, without saying why. That is a problem
    naming exactly one section, with its current spot ruled out.
- **Only these start a route.** A plain drag starts nothing and opens no guidance: at timetable construction most
  moves need none, and guidance popping up after each would distract.
- **A declared problem lasts until it's resolved.** Once the section has moved, it's gone; dragging it back later
  raises nothing. Nothing is stored (principles 4 and 5).
- **The user declares a section, not a rule.** "Never on Tuesdays" or "not before 10" are soft constraints the user
  applies by eye to the guideposts (principle 1).
- **The finish line** is that no checked watch has a problem the route didn't start with ("no worse" isn't
  enough: Greg, 2026-12-09). A watch with no full slate has no stranded sections to count, so a fix can uncover some.
  Those that *every* fix uncovers were there from the start, only hidden: the route names them as it begins ("whichever
  way it's fixed, CIVL315 L1M and L1N will still be in no full slate; CIVL332 T1A clashes with them"), no spot is
  blamed for them, and they stay as the watch's next problem. A section stranded by some fixes and not others is a
  new problem of the fixes that strand it (Greg, 2026-12-09). The baseline is taken when
  the route starts (a detected problem picked, or a section declared), the same moment the trail starts (principle 7).
- **Solved means this problem is fixed and nothing new appears**, not just "nothing worse". A spot that fixes the
  problem but creates others is "one more move" (or more), and the bar names what it creates; after the move, those
  problems are the next step at once, never first seen after Done (Greg, 2026-12-09, from CIVL303 T1A to Thu 15:00,
  which fixed CIVL-Y3's clash but stranded CIVL315 L1M and L1N).

<details>
<summary><b>First shape for the wireframe</b> (Greg, 2026-12-09)</summary>

- **Ways in:** right-click a section (grid or section list), "I need to move this"; or "I want to fix this" on a
  problem a watch shows.
- **Tags that aren't programs:** no watches are created and no dialog asks. The route checks the watches the
  section is in, and lists its other tags as not watched, each with a "check this too" that lasts for the route
  only.
- **The map ranks each spot by what it leaves** (categories may be revised): solved (fixed, no new problem
  anywhere checked), one more move (fixed, but creates problems one more move would fix), two or more, blank (doesn't help), hatched (outside scheduling hours).
- **Making room:** pressing another section shows its map against the current problem: a spot is "one more move"
  where moving it there opens a solved spot for the problem's section.
- **Chaining:** a move that creates a problem makes it the next step; if it creates several, the step lists them
  and the user picks one.
- **A route panel** shows the chain: the current step open (its problem, the sections that could move), earlier
  steps one line each (problem, move, what it left), "back to here" on each. It's a view of the undo history plus
  which problem each step was for, kept in memory and forgotten when the route ends. Ways out: done (at the finish
  line), stop here (the moves stay), back to start (undo the route); a save also ends it.

</details>

</details>

<details>
<summary><b>Principles:</b> show implications, never choose a time; a program is a tag; flag, don't forbid;
fewest moves within what the user rules out; nothing hidden; one step ahead, walked; always know where you are on
the route; a route is ordinary edits; costs are honest; health is per watch.</summary>

1. **Show implications, never choose a time.** The user carries soft constraints that can't be coded. The tool shows
   what each choice would do. It may name the sections that could move; times are the user's.
2. **A program is a tag.** Defining a program must stay as easy as tagging its sections. No elaborate program rules.
   Electives get their own watch: the user clears the core watch first, then looks at the "with electives" one.
3. **Flag, don't forbid.** A move that clashes with the instructor's other teaching is allowed and flagged.
4. **Fewest moves, within what the user rules out.** When a route goes through something the user won't move, they
   say "not that" and the tool routes again. It isn't remembered: the user may be asked again next time.
5. **Nothing hidden, little to manage.** Prefer forgetting to storing: being asked again is cheaper than a list to
   maintain. Any state the user sets that changes what the tool says, even for one session, shows where its effect
   shows and is easy to clear. 1.2.5's "Don't suggest moving this" (grid right-click) breaks this: it lasts the
   session, applies to every watch and shows only in a hover. It goes, replaced by principle 4's on-the-spot
   "not that" (Greg, 2026-12-09).
6. **One step ahead, walked.** Depth is limited by what a user can hold in their head, not by what we can compute.
   The tool looks one move ahead; a longer route comes from walking it, each step with a fresh map. Before a move,
   every option shows its likely cost (its spots and what each would leave to fix), so the user can judge whether
   "move MANU330 L0A" is easy before trying it.
7. **Always know where you are on the route.** The steps so far are shown as a trail, and the user can back out to
   any step. The trail is the part of the app's undo history since the route began, shown in the guidance panel;
   backing out to a step is undoing to that point. Edits made elsewhere during a route are steps too, so they show in
   the trail. Save empties the undo history, so the trail ends at a save. A branch the user backs out of is
   forgotten, not kept for comparison: a new move clears redo, as it already does (Greg, 2026-12-09).
8. **A route is ordinary edits.** Each move is one step in the app's undo, saved only when the user saves; backing
   out is undo. 1.2.5's undo already keeps unsaved moves from colleagues and makes backing out free, so there is no
   separate draft of the schedule: a second copy would need its own answer for card edits, saves, exit, crash
   recovery and reloads, all under the four rules (Greg, 2026-12-09, replacing "a route is a draft"). So:
   - Working out a spot's cost happens in memory and writes nothing. Moves take the same path as a drag: no new write
     path (rules 1 and 2), and an unsaved route is unsaved work like any other, covered by crash recovery and the
     close prompt (rule 3).
   - No new messages (rule 4): a move from the panel while a section card is open is refused with the grid's
     existing "Finish editing … first".
   - The panel always recalculates from the sections as they are now, after any undo, card Apply or reload, never
     from what it remembers.
   - Only the lock holder writes; a reader sees changes when the writer saves. In read-only mode guidance is
     look-only: spots are shown, nothing can be moved.
9. **Costs are honest.** A spot's cost says only what one step ahead can show: clean, one more move, or more. Never a
   number we can't stand behind (Greg, 2026-12-09). A section no watch covers can't be judged: its cost says "no
   watch covers this", never "clean".
10. **Health is per watch.** Watches stand in for students, and students outside every watch are invisible. We accept
    that rather than guess at programs nobody tagged (principle 2). Health is always said per watch ("MECH-Y3:
    healthy"), never "the timetable is healthy", and what isn't covered is said plainly, e.g. "42 sections are in no
    watch" (principle 5) (Greg, 2026-12-09).

</details>

<details>
<summary><b>Out of bounds:</b> quality of a student's week; enrolment.</summary>

- **Quality** of a student's week (see Kinds of problem).
- **Enrolment:** who has already registered where.

</details>

<details>
<summary><b>Open questions:</b> 1 open.</summary>

- **How to measure a watch's health beyond yes/no.** "No new problem" ignores a drop in full slates. 60 to 2 is
  probably serious, 400 to 200 probably isn't, and a raw slate count means little to a user (the app's count is crude).
  Needs discussing (pinned 2026-12-09).

Settled 2026-12-09: the rest of the app during a route (principle 8); the watch as the unit of health (principle 10).

</details>
