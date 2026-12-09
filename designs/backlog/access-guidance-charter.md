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
- …and so on, until the move is made and nothing is worse than at the start.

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
<summary><b>The problem:</b> <i>to be written</i></summary>

</details>

<details>
<summary><b>Principles:</b> show implications, never choose a time; a program is a tag; flag, don't forbid;
fewest moves within what the user rules out; nothing hidden; one step ahead, walked; always know where you are on
the route; a route is a draft; costs are honest.</summary>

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
   any step. This is separate from the app's undo. The trail is state, but visible by its nature, so it keeps to
   principle 5. A branch the user backs out of is forgotten, not kept for comparison (Greg, 2026-12-09).
8. **A route is a draft.** No section is written until the user decides: they apply the whole route as one change
   (one step in the app's undo), or abandon it. Backing out costs nothing, and nobody sees a half-walked route
   (Greg, 2026-12-09).
9. **Costs are honest.** A spot's cost says only what one step ahead can show: clean, one more move, or more. Never a
   number we can't stand behind (Greg, 2026-12-09).

</details>

<details>
<summary><b>Out of bounds:</b> quality of a student's week; enrolment.</summary>

- **Quality** of a student's week (see Kinds of problem).
- **Enrolment:** who has already registered where.

</details>

<details>
<summary><b>Open questions:</b> the rest of the app while a draft is open; the watch as the unit of
health.</summary>

1. **While a draft is open:** what happens to a section card edit, a save, or another user's changes arriving? Those
   paths fall under the four rules for the shared database, so the design must say how each is met.
2. **Unit of health:** watches stand in for students. Students outside every watch are invisible.

</details>
