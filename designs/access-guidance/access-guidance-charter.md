# Access guidance: charter

**Draft, being written with Greg (started 2026-12-09; rewritten 2026-12-29 for what guidance became once it was tried on
real timetables; the rewrite awaits Greg's OK).** This is the guiding philosophy for the design, not the design itself. The
older speculative design ([access-guidance.md](access-guidance.md)) and the wireframes are evidence for this charter, not
commitments: any of it may be discarded.

**What the rewrite changes:** TermPoint reports what a move does instead of proposing where to move; the answer comes while
dragging, the same in every drag; marks (red, yellow, green) replace the map's ranks; the effect is told in students.

Each section below opens to more detail. The summary line of each is meant to stand on its own.

<details>
<summary><b>Purpose:</b> tell the user how healthy the timetable's placement is, and what any move would do to it, above all
to how many students it can hold, before they commit to it.</summary>

1. **Assess health.** We assume the user has provided enough sections for the students they plan to enrol, but not
   that the sections are well *placed*. "Enough sections" only means something if students can reach them: placement
   decides how many sections are really usable. We point out the problems placement causes (see Kinds of problem).
2. **Report the effect of a move.** The user picks the section and the place; TermPoint says what the move would do for
   every watch it touches, while the meeting is still held.
   - (a) To fix a problem we found.
   - (b) To move a section for the user's own reason, e.g. an instructor can't teach at that time.

   Both need the same answer: what does this place fix, what does it harm, and what is the net effect so far? In (b) the
   user adds a constraint and health must be kept; in (a) health is the goal.
3. **Make trying things painless.** A good answer at once, and an easy way back, let the user experiment. That is worth more
   than advice on where to start.

**Why not suggest where to move?** (Greg, 2026-12-14 and 21.) On UVic, PHYS111 B07 is stranded, and both Monday 14:30 and
Friday 18:30 un-strand it. What tells them apart is partly the effect on enrolment, which TermPoint can work out, and partly
things only the scheduler knows: is a lab bench free on Monday, will anyone accept a Friday evening? And "no place works"
would mislead, since it only ever meant "no single move from here". So TermPoint gives good feedback on the user's idea
rather than an idea of its own.

<details>
<summary><b>A route, as a conversation</b> (Greg, 2026-12-09; revised 2026-12-29)</summary>

- **User:** I need to move MATH 101. (Holds it over Tuesday 10:00.)
- **TermPoint:** there, it would strand a lab in CIVL-Y2, which would hold 72 students, down from 96.
- **User:** holds it over Thursday 9:00 instead.
- **TermPoint:** nothing worse in CIVL-Y2; ENVE-Y3 would hold 8 more students.
- **User:** drops it there, then moves a tutorial to tidy up, and doesn't like the result.
- **TermPoint:** two moves so far, and here is what they add up to. Go back one, or back to the start?
- …and so on, until the user is content, and nothing is left that wasn't there at the start.

</details>

<details>
<summary><b>Kinds of problem:</b> possibility, capacity and robustness are in bounds; quality is not.</summary>

- **Possibility** (certain without seat data): no full slate; stranded section. Reported today.
- **Capacity** (needs seat numbers or an even-size assumption): too few seats for the Registration Goal; seats lost to
  stranded sections; watches competing for shared sections; narrowing (below).
- **Narrowing** (Greg, 2026-12-10): a section still fits, but now goes with fewer of another part's sections. Before a
  move, CIVL311 101's students had 6 labs that fit their week; after it, only 2 do. The other 4 still fit someone, so
  nothing is stranded, but 101's students must all fit into 2 labs. It needs no enrolment: assuming sister sections
  (all of CIVL311's labs) are the same size, a section needs its *fair share* of the other part. With 2 lectures and 6
  labs, each lecture's students need about 3 labs; with one lecture, it needs all 6. Entered capacities replace the
  assumption where they exist. Two catches:
  - **Shared labs.** 101 and 102 may each reach 3 labs, but the same 3: each passes alone, yet together they need 6.
    The test looks at sister sections together, not one at a time.
  - **Program share.** The test assumes the watched program is most of the course's students. If it is a small slice
    of CIVL311, 2 labs may be plenty, and without enrolment we can't tell. So the wording says "can reach", never
    "won't fit". Where watches have goals and sections have capacities, seats settle both
    catches (see Seats).
- **Robustness:** few slates; a watch one move away from having no full slate; students who choose their own
  sections filling the ones others needed (registration risk: see How students get their sections).
- **Quality** (out of bounds): students can attend, but badly (long days, big gaps). No safe assumptions hold across
  institutions and users.
- **Names users see** (Greg, 2026-12-11): every problem has one name, said first, the same in the Access tab, in the drag's
  box and on a route, with the detail after it and a simple picture for each in Help. Recurring names give the user a hook
  instead of a paragraph to read each time. **No full slate** (1.2.5's word) · **Stranded** · **Bottleneck** (this charter's
  narrowing) · **Seat shortage** (fewer seats than the Registration Goal, with its cause) · **Fewer seats** (what stranding
  and bad fits cost, goal or not: "this watch can hold 72 of the 96 students it could hold") · **Registration risk**
  (students a typical signup leaves without a full slate) ·
  **Instructor clash** · **Room clash** · **Not checked**. Elsewhere this charter keeps its working terms.

</details>

</details>

<details>
<summary><b>Who it serves:</b> the scheduler, at every stage of the year: building, adjusting a rolled-over
timetable, and late changes.</summary>

The tool knows the timetable, not enrolment. Whether students have already registered in a section is the user's
concern.

</details>

<details>
<summary><b>The problem:</b> moving one section can quietly break another program's week, and nothing shows
what it cost or what it knocks on to.</summary>

Each section serves several programs' students, and a move that helps one can leave another with no workable week.
Fixing that may take a second move, and the second move can cause harm of its own. Before guidance, TermPoint could say that
a watch had no full slate, but not how many students a move would gain or lose, or what it would knock on to.
Schedulers carry this in their heads, or find out at registration (first draft, Greg, 2026-12-09).

</details>

<details>
<summary><b>The loop:</b> try a place, read its effect, drop or move on; keep the net effect in view, until no problem is left
that the start didn't have.</summary>

- **Drag first** (Greg, 2026-12-21). The answer comes while the user holds a meeting over a place, before the drop. It
  arrives in stages, the quick parts first: slates, stranding, bottlenecks and clashes, then seats, then registration risk. A
  drop never waits for them.
- **The same answer in every drag** (Greg, 2026-12-28). The box by the pointer says the same with a route or without: a
  route keeps track, it doesn't decide what a drag shows. A plain drag starts nothing and opens nothing, since most moves
  made while building a timetable need no guidance.
- **Two ways to start a route, one engine:**
  - *"I want to fix this"* on a problem a watch shows. The problem lists the sections that could move, the one that would
    open the most first (how many of the blocking sections its students could then take, or how many more could have a seat).
    It says what moving each *could* open, never where to put it.
  - *"I need to move this"* on a section, for the user's own reason and without saying why. Its current place is the problem.
- **"Also fix"** (Greg, 2026-12-15). A section the user wants to move may have problems of its own. They are offered
  unticked; the ticked ones become part of what the route sets out to fix. Unticked, because a user moving a section for their
  own reasons may not care about its problems, and insisting would call a good place a failure.
- **A route keeps three things a drag can't:** the net effect since it began, the moves so far with a way back to any of them
  (principle 7), and whether what the user set out to fix is fixed.
- **When no move helps, say so and offer none** (Greg, 2026-12-29). If a course simply has too few seats, the line says "No
  move adds seats" and there is nothing to press.
- **A declared problem lasts until it's resolved.** Once the section has moved, it's gone; dragging it back later
  raises nothing. Nothing is stored (principles 4 and 5).
- **The user declares a section, not a rule.** "Never on Tuesdays" or "not before 10" are soft constraints the user
  applies by eye (principle 1).
- **The finish line** is that what the user set out to fix is fixed, and no checked watch has a problem the route didn't start
  with ("no worse" isn't enough: Greg, 2026-12-09). A new instructor or room clash counts too. A watch with no full slate
  has no stranded sections to count, so a fix can uncover some. Those that *every* fix uncovers were there from the start, only
  hidden, and no move is blamed for them. A section stranded by some fixes and not others is a new problem of the fixes that
  strand it (Greg, 2026-12-09). The starting point is taken when the route starts, the same moment the trail starts.
- **A move that creates a problem makes it the next step at once,** never first seen after Done (Greg, 2026-12-09, from
  CIVL303 T1A to Thu 15:00, which fixed CIVL-Y3's clash but stranded CIVL315 L1M and L1N). If it creates several, the route
  lists them and the user picks one.
- **One flat list of problems.** A watch lists every problem it has, the inevitable ones included: those that every
  fix of its other problems would leave are listed up front, worded on their own terms, not as a second level
  (Greg, 2026-12-09). Each is one section, with that section and its blocker as the sections that could move. Bundling two
  sections meant only their shared blocker could fix them, and moving one of them (real progress) looked like none. Problems
  that depend on how something is fixed appear only in a route.

<details>
<summary><b>What a drag shows: marks, not ranks</b> (Greg, 2026-12-21 to 29; replaces the map's ranks)</summary>

One row for each watch that covers the held section, with a mark and always a few words of why:

| Mark | Means |
|---|---|
| Red dot | Something gets worse |
| Yellow dot | Every check has run, and nothing gets better or worse |
| Green dot | Something gets better, and nothing worse |
| Green check | Fixes what the user set out to fix (only in a route) |
| Grey dot | Not known: a check is still running, or this watch can't be checked |

- **No overall verdict.** A place can help one watch and hurt another. The user sees both and weighs them; TermPoint doesn't
  add them up into "good" or "bad".
- **Students first** (Greg, 2026-12-27 and 29). Where TermPoint can count, the row says what the move does to enrolment: "No
  longer strands EOSC220 L1A; holds 96 students (was 80)". Without capacities it is a share: "room for about 83% of the students
  it could hold (was 67%)". Slate counts come last, if at all: 8 slates or 24 says little about how many students fit.
- **Red means a loss the user would mind.** A watch that would hold fewer students but still meets its Registration Goal is
  yellow, and the row says so; with no goal, fewer students is red. A newly stranded section, or losing the last full
  slate, is always red.
- **What was fixed doesn't hide what was harmed:** in a route, a watch with both gets both rows.
- **Watches with no change share one line,** so the rows that matter stand out.
- **Clashes** with the instructor's other teaching or the room's other bookings get a row of their own. The drop is still allowed
  (principle 3).

</details>

<details>
<summary><b>The map, kept but switched off</b> (the first shape, Greg, 2026-12-09; switched off 2026-12-21)</summary>

The first design coloured every place a held meeting could go. Tried on real timetables, it was put off:
- Its places came from the legal start times, and real timetables stray from those (at UVic only about 60% of lectures sit
  exactly on a standard block). A drag needs no list of places: the answer works for any time.
- It only ever answered "one move, or one trade, from here", so an empty map read as "nothing works", which is rarely true.
- "One more move" took most of the work and asked the user to trust a two-step chain they couldn't see.

The code and its tests stay behind a developer setting, so it can come back. What it means by its ranks, all measured
against every watch checked: **solved** (fixes the problem, nothing new appears) · **swap** (the same, by trading times with
another section's meeting of the same day, start and length, as one undo step) · **fixes with new problems** ·
**worse** · **harms nothing** (but doesn't fix it) · **not checked** (no watch covers the section). Solved and swap are green,
everything else yellow, and a place not worked out yet is only outlined. If it returns, it uses the same judge as a drag, never a
second, simpler one: they could disagree.

</details>

</details>

<details>
<summary><b>How students get their sections:</b> each watch says whether its students choose their own sections; if not,
TermPoint asks only whether a placement can seat everyone; if so, a typical signup says how many could be left
out. No "time varies" option.</summary>

(Greg, 2026-12-11.) An alarmist tool goes unused, so what TermPoint checks depends on one fact the user knows about
each program.

- **A checkbox on each watch: "Students choose their own sections",** unticked by default; its tooltip (approved
  wording, Greg, 2026-12-11 and 29): "Ticked: students register themselves, so TermPoint also checks registration
  risk. Unticked: the department places students. Saved with the watch." It is stored with the
  watch, so colleagues share it.
- **Unticked (managed enrolment):** the department places students, so the question is whether a placement can seat
  everyone: stranded sections, no full slate, and how much bigger some sections would have to be ("fits if lab L1A and
  discussion T0A are a third bigger than the others"). A move that makes that worse is harm. Where watches have goals
  and sections have capacities, this is counted in seats, all programs together (see Seats).
- **Ticked (students choose):** also the risk of free choice (Greg, 2026-12-11), in students where the
  watch has a goal, as a share where the sections have no capacities.
  - **A typical signup decides and ranks harm:** how many students random signup orders leave without a workable
    week. The same random signups are used before and after a move, so an unchanged timetable gives exactly the same
    number, and a move is harm when it leaves at least one more student without a week. It is an estimate and says
    so ("about 10 of 117"). The program's students, up to its Registration Goal, are assumed to register before the rest of
    the class, so only watches that share courses compete (Greg, 2026-12-28; counting outsiders filled every course and
    blamed nearly every watch).
  - **It is a problem on the watch's page too,** with its cause where one stands out ("A02 students can register only in
    CHEM150 B01, B05 or B06, and A01 students can take those as well"), and "no single cause stood out" where none does
    (Greg, 2026-12-28).
  - **No separate warning for risky shapes** (Greg, 2026-12-29). A section a program can't do without, which others can take
    too, was once to be a quiet "Exposure risk" note. It is dropped: registration risk counts the students such a shape
    costs in a typical signup, and names the sections where one cause stands out.
  - **The worst signup order is not worked out.** A trial on UBC Engineering found it took minutes per place and left
    whole cohorts without a week where random signups lost almost none (MECH-Y3: 33 to 67 of 125, against at most 3
    in 1,000 random signups). It needs every student with a choice to pile into the one section a program depends
    on.
- **No "time varies" option.** A section whose time differs by day or week is entered as it is (TermPoint already holds
  different times per day and per week). One whose time isn't known yet is left unscheduled: a section with no time
  never clashes. Only the scraped demo data lacked real times (UBC's "Time varies" sections, which made MECH-Y2 look
  badly squeezed); that is fixed at import, not in the app. A "time not final" flag waits until a user asks for one.

</details>

<details>
<summary><b>Seats:</b> told in students: how many a watch can hold, and what a move does to that number. With capacities
TermPoint counts; without them it estimates a share and says so.</summary>

(Greg, 2026-12-11, after a trial on UBC Engineering's Winter Term 1 with caps and program sizes he estimated from
real enrolments; approved by Greg the same day. Details and numbers: the item notes.)

**Why seats** (UBC Engineering):
- BMEG230 T1C clashes with another BMEG-Y2 course. *Times alone:* "T1C is stranded for BMEG-Y2", and nothing says
  whether that matters, so the scheduler may let it go. *With seats:* BMEG-Y2's 84 students have seats for only 72, and
  T1C would make room.
- *Times alone:* MECH-Y3 looks at risk when students choose their own sections (about 18 students without a week),
  because every section is assumed to be its even share. *With seats:* its sections have room to spare, and the warning
  goes away.
- ELEC-Y4's watch includes ELEC481, which only some of its students take. *Times alone:* nothing shows. *With seats:*
  there aren't enough seats in ELEC481 for the goal. If not all of ELEC-Y4 takes it, make a watch for those who do.

**Seats are told as students** (Greg, 2026-12-27): "Seats for 402 of 410 students", not "8 seats short". A student short in
three courses is one student, not three seats, and the number compares directly with the goal.

**What it needs:**
- **Capacities** as entered today on sections (with the course and default fallbacks). They are enough by themselves for how many
  students a watch can hold and what stranding costs it.
- **A Registration Goal on the watch,** optional: the fewest students who should be able to register in a full slate. Needed to say
  "short", to count registration risk in students, and to see watches compete. Blank means none of those are claimed.
- **Over capacity:** one setting for the timetable, default 0%: sections may run that much over.
- **Students in no watch** are left out: they are taken to enrol after the watches' students (Greg, 2026-12-28).
- **Choices and term splits:** a watch per option, each with its own goal (principle 2 holds: no "one of" rules).

**Alone, and together.** Programs share sections, so a watch's line gives two figures: the students it can hold by itself, and
in brackets, with the watches it shares courses with meeting their goals too. Whether a goal can be met is judged with every
watch that has one at once, never one alone. A shortage that watches share shows on each of them, naming the others.

**What counts as harm in seats, for a watch with a goal:** it is short of at least one more seat than before (alone or
shared), or, where
students choose, a typical signup leaves at least one more of them without a full slate.

**Without capacities:**
- **Stated as fact:** no full slate, stranded sections, the fewest moves, and
  instructor and room clashes. None of these need seats.
- **Estimated, assuming each course's sections of the same type are similar in size (said once, under the warnings):**
  narrowing, the typical signup as shares, and the room a watch loses to sections its students can't use
  (Greg, 2026-12-29: 3 of 4 discussions stranded leaves room for about 1 in 4 of the students it could hold).
- **Not said at all:** students as a number, spare seats, programs competing, a course not every student takes.
- **Between the two,** with capacities but no goal: registration risk isn't guessed, and the page says a goal is needed.

</details>

<details>
<summary><b>Principles:</b> show implications, never choose a time; a program is a tag; flag, don't forbid;
fewest moves; nothing hidden; one step at a time, tried before it's made; always know where you are on
the route; a route is ordinary edits; claims are honest; health is per watch; check only what the user has entered; the
verdict must be true.</summary>

1. **Show implications, never choose a time.** The user carries soft constraints that can't be coded. The tool shows
   what each choice would do. It may name the sections that could move, and what moving each could open; times are the user's.
2. **A program is a tag.** Defining a program must stay as easy as tagging its sections. No elaborate program rules.
   Electives get their own watch: the user clears the core watch first, then looks at the "with electives" one.
3. **Flag, don't forbid.** A move that clashes with the instructor's other teaching is allowed and flagged.
4. **Fewest moves.** TermPoint says how many moves a watch is from a full slate, and puts first the sections whose move would open
   the most. The user passes over a section they won't move simply by not moving it: nothing to tell TermPoint, and nothing
   for it to remember.
5. **Nothing hidden, little to manage.** Prefer forgetting to storing: being asked again is cheaper than a list to
   maintain. Any state the user sets that changes what the tool says, even for one session, shows where its effect
   shows and is easy to clear. 1.2.5's "Don't suggest moving this" (grid right-click) breaks this: it lasts the
   session, applies to every watch and shows only in a hover. It goes (Greg, 2026-12-09).
6. **One step at a time, tried before it's made.** Depth is limited by what a user can hold in their head, not by what we can
   compute. TermPoint answers for the one move in the user's hand. A longer route comes from walking it, each move tried first,
   and cheap to take back.
7. **Always know where you are on the route.** The steps so far are shown as a trail with their net effect, and the user can
   back out to any step, or all of them. The trail is the part of the app's undo history since the route began, shown in
   the Access tab;
   backing out to a step is undoing to that point. Edits made elsewhere during a route are steps too, so they show in
   the trail. Save empties the undo history, so the trail ends at a save. A branch the user backs out of is
   forgotten, not kept for comparison: a new move clears redo, as it already does (Greg, 2026-12-09).
8. **A route is ordinary edits.** Each move is one step in the app's undo, saved only when the user saves; backing
   out is undo. 1.2.5's undo already keeps unsaved moves from colleagues and makes backing out free, so there is no
   separate draft of the schedule: a second copy would need its own answer for card edits, saves, exit, crash
   recovery and reloads, all under the four rules (Greg, 2026-12-09, replacing "a route is a draft"). So:
   - Working out what a place would do happens in memory and writes nothing. Moves take the same path as a drag: no new write
     path (rules 1 and 2), and an unsaved route is unsaved work like any other, covered by crash recovery and the
     close prompt (rule 3).
   - No new messages (rule 4): a move while a section card is open is refused with the grid's
     existing "Finish editing … first".
   - The route always recalculates from the sections as they are now, after any undo, card Apply or reload, never
     from what it remembers.
   - Only the lock holder writes; a reader sees changes when the writer saves. In read-only mode guidance is
     look-only: problems are shown, nothing can be moved.
9. **Claims are honest.** An answer says only what has been checked so far: "No change so far" while a check runs, and "No
   change" once all have. An estimate says it is one, and what it assumes, once. What can't be checked is said, never counted
   as harmless: a section no watch covers can't be judged (Greg, 2026-12-09).
10. **Health is per watch.** Watches stand in for students, and students outside every watch are invisible. We accept
    that rather than guess at programs nobody tagged (principle 2). Health is always said per watch ("MECH-Y3:
    healthy"), never "the timetable is healthy", and what isn't covered is said plainly, e.g. "42 sections are in no
    watch" (principle 5) (Greg, 2026-12-09). A seat problem can belong to several watches at once; it shows on each,
    naming the others (see Seats; Greg, 2026-12-11).
11. **Check only what the user has already entered; promise no more.** TermPoint checks what it can work out from
    what is already there: watches (and whether their students choose their own sections), instructors, rooms, legal
    start times, and capacities, Registration Goals and the over-capacity setting where entered. Other harm is the
    user's judgement: a section placed on purpose (the evening section for working students), lost variety,
    protected free time, links across terms, exam slots, sections that must move together, groups no watch covers.
    Checking those would mean the user entering many more constraints, and TermPoint is meant to stay simple, not
    become a student records system (Greg, 2026-12-10). Because of that line, the wording never claims more than was
    checked: "Nothing TermPoint checks got worse", never "your problems are over".
12. **The verdict must be true.** Most use won't be rescuing a broken timetable but adjusting one that already ran in an
    earlier term. There the answer while dragging is the value, and above all "nothing checked got worse": if users can trust it,
    they are free to play, moving sections well beyond the ones a problem names (Greg, 2026-12-10). So:
    - A move is judged against every watch the moved section is in, not only the watches the route started with; such
      a watch joins "Checking" for the rest of the route, measured from where the route began. (The wireframe judged
      only the route's own watches: during a MECH-Y2 route, moving CHBE364 101 to Mon 8:00 took ENVE-Y3 from 60 full
      slates to none, and the map showed blank.)
    - After every drop, the verdict is worked out again from scratch, without cached results, and compared with what
      the drag promised, as far as its checks had got. A disagreement is shown plainly, never hidden.
    - Every mark means one thing everywhere, with words beside it. Yellow is "no change", so a place that harms anything, an
      instructor's clash included, is never only yellow.
    - The drag, the route and the watch's page rest on the same checks. One may say less than another, never the opposite.

</details>

<details>
<summary><b>How we'll know it's right:</b> tests built from the charter, not from one institution's data: small
hand-built cases, a slow obvious version to check against, rules that must always hold, and several institutions' data
for shape.</summary>

(Greg, 2026-12-10.) The wireframe ran on UBC data only, and three of the bugs found while building it (a cache key,
un-stranding counted as harm, a problem counted twice) turned up by luck, not by design. Built for real, it is tested in
four layers:

1. **Hand-built cases, one per idea, with a known answer.** Two lectures and six labs; two lectures sharing the same
   three labs; un-stranding a lab; a swap; an instructor clash; every-fix stranding; odd and even weeks; sections with
   no time; permitted overlaps; the campus rule; a part of more than 12 sections; a move that harms a watch the route
   didn't start with; a watch already worse getting worse still (the last four added by Greg, 2026-12-10). They come
   from this charter, not from any institution, and act as the spec.
2. **A slow, obvious version to check against.** On small random timetables the fast engine (caches, pruning,
   shortcuts) must agree with brute force: list every slate, make the move, work everything out again.
3. **Rules that must always hold,** on random timetables: undo restores exactly; dropping on a place that fixes the
   problem and harms nothing leaves no new
   problem when everything is worked out again; un-stranding never adds narrowing; a verdict doesn't depend on the
   order places are worked out; renaming sections or shifting the whole week changes nothing.
4. **Several institutions' real data, for shape, not answers:** a small college, a large lab-heavy program, many
   lecture sections, online sections, courses shared by several programs. They are looked at for surprises and
   slowness, never tuned to.

Random timetables deliberately take shapes the real data lacks. The wireframe already has one overfit: narrowing skips
a part of more than 12 sections, because none at UBC came close.

</details>

<details>
<summary><b>Out of bounds:</b> quality of a student's week; enrolment; harm that needs constraints the user hasn't
entered.</summary>

- **Quality** of a student's week (see Kinds of problem).
- **Enrolment:** who has already registered where. (A watch's Registration Goal is in bounds: see Seats.)
- **Harm that needs constraints the user hasn't entered** (principle 11).

</details>

<details>
<summary><b>Open questions:</b> 3 open.</summary>

- **"Not that"** (telling a route you won't move a section) is taken out of principle 4 in this rewrite: it made sense when TermPoint
  proposed routes. Agreed?
- **Tags that aren't programs:** the first shape let a route check a section's unwatched tags too, for that route only ("check this
  too"). It has no place on screen. Drop it, or keep it for later?
- **Reserves:** seats set aside in a section for a program, or the most it can have there. The seat check should use them:
  design [reserves.md](reserves.md), approved 2026-12-29, not built.

Settled 2026-12-09: the rest of the app during a route (principle 8); the watch as the unit of health (principle 10).
Settled 2026-12-11: how to measure a watch's health beyond yes/no, by seats where entered (see Seats); candidates
were slate counts, narrowing and the even-share measures. Also settled 2026-12-11, after a trial on UBC data: when
students choose, a typical signup decides harm for every watch; the worst order is
not worked out (see How students get their sections). Settled 2026-12-29: no "Exposure risk" note.

</details>
