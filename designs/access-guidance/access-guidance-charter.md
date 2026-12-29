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
  sections; watches competing for shared sections; narrowing (below).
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
    "won't fit". Where watches have sizes and sections have caps, seats settle both catches (see Seats).
- **Robustness:** few slates; a watch one move away from having no full slate; a section open to students who don't
  need it when the program has nowhere else to go (a quiet note: see How students get their sections).
- **Quality** (out of bounds): students can attend, but badly (long days, big gaps). No safe assumptions hold across
  institutions and users.
- **Names users see** (Greg, 2026-12-11): every problem has one name, said first, the same on every card, in the map's
  bar and in the route panel, with the detail after it and a simple picture for each in Help. Recurring names give the
  user a hook instead of a paragraph to read each time. **No full slate** (1.2.5's word) · **Stranded** ·
  **Bottleneck** (this charter's narrowing) · **Seat shortage** (with its cause: stranded, a bottleneck, shared with
  another watch, or a course smaller than the watch) · **Registration risk** (the typical signup's students left
  without a full slate) · **Exposure risk** (an exposure, inside or outside the watch; a quiet note) ·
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
  moves need none, and guidance popping up after each would distract. The box by the pointer says the same in every
  drag, though: a route keeps track, it doesn't decide what a drag shows (Greg, 2026-12-28).
- **A declared problem lasts until it's resolved.** Once the section has moved, it's gone; dragging it back later
  raises nothing. Nothing is stored (principles 4 and 5).
- **The user declares a section, not a rule.** "Never on Tuesdays" or "not before 10" are soft constraints the user
  applies by eye to the guideposts (principle 1).
- **The finish line** is that no checked watch has a problem the route didn't start with ("no worse" isn't
  enough: Greg, 2026-12-09). A watch with no full slate has no stranded sections to count, so a fix can uncover some.
  Those that *every* fix uncovers were there from the start, only hidden, and no spot is blamed for them. A section
  stranded by some fixes and not others is a new problem of the fixes that strand it (Greg, 2026-12-09). The baseline is taken when
  the route starts (a detected problem picked, or a section declared), the same moment the trail starts (principle 7).
- **Solved means this problem is fixed and nothing new appears**, not just "nothing worse". A spot that fixes the
  problem but creates others is "one more move" (or more), and the bar names what it creates; after the move, those
  problems are the next step at once, never first seen after Done (Greg, 2026-12-09, from CIVL303 T1A to Thu 15:00,
  which fixed CIVL-Y3's clash but stranded CIVL315 L1M and L1N). "New" includes a section that every fix of a watch
  with no full slate would now strand (CIVL301 101 to Wed 14:00 did that, and was wrongly called Solved), and an
  instructor newly teaching two sections at once. Not yet counted: fewer full slates and narrowing (see Open
  questions).
- **One flat list of problems.** A watch lists every problem it has, the inevitable ones included: those that every
  fix of its other problems would leave are listed up front, worded on their own terms, not as a second level
  (Greg, 2026-12-09). Each is one section ("CIVL315 L1M clashes with CIVL332 T1A, CIVL332's only discussion"), with
  that section and its blocker as the sections that could move. Bundling two sections meant only their shared blocker
  could fix them, and moving one of them (real progress) showed a blank map. Sections with the same cause sit
  together. Problems that depend on how something is fixed appear only in a route.

<details>
<summary><b>First shape for the wireframe</b> (Greg, 2026-12-09)</summary>

- **Ways in:** right-click a section (grid or section list), "I need to move this"; or "I want to fix this" on a
  problem a watch shows.
- **Tags that aren't programs:** no watches are created and no dialog asks. The route checks the watches the
  section is in, and lists its other tags as not watched, each with a "check this too" that lasts for the route
  only.
- **The map ranks each spot by what it leaves** (categories may be revised): solved (fixed, no new problem
  anywhere checked), swap, one more move (fixed, but creates problems one more move would fix), two or more, blank (doesn't help), hatched (outside scheduling hours).
- **Colours mark start times.** Each band is the verdict for starting there, so an hour-long meeting covers two
  verdicts; the outline being dragged takes its start's colour over its whole length, and the legend says so
  (Greg, 2026-12-09).
- **Swaps** (Greg, 2026-12-09). Trading times with another section is often the first thing a user reaches for,
  especially for an instructor's reason, and would otherwise hide behind "one more move". A spot where another
  section's meeting sits (same day, start and length) is marked ⇄ when trading is checked to fix the problem and give
  no watch, the partner's included, a new problem. Dropping there makes both moves as one undo step. Any section can
  be the partner. For now a swap trades one meeting, not a whole meeting pattern.
- **Instructor clashes** (Greg, 2026-12-09). A spot that would newly put an instructor in two sections at once is
  never solved or one more move, unless a checked swap is available there; clashes that exist already block nothing
  (the Section List shows them). Per principle 3 the drop is still allowed. One that doesn't fix the problem is red,
  not blank: blank means it harms nothing (principle 12, 2026-12-10).
- **Making room:** pressing another section shows its map against the current problem: a spot is "one more move"
  where moving it there opens a *new* solved spot for a *different* section, never the pressed section itself, which
  would only be moving it twice (Greg, 2026-12-09).
- **Say why.** In a route, the meetings that are part of the problem are outlined, and pressing another meeting of
  the same section says which one to press. A blank spot names what still blocks it ("at this time CIVL315 L1M would
  clash with CIVL303 101, CIVL303's only lecture") (Greg, 2026-12-09).
- **Chaining:** a move that creates a problem makes it the next step; if it creates several, the step lists them
  and the user picks one.
- **A route panel** shows the chain: the current step open (its problem, the sections that could move), earlier
  steps one line each (problem, move, what it left), "back to here" on each. It's a view of the undo history plus
  which problem each step was for, kept in memory and forgotten when the route ends. Ways out: done (at the finish
  line), stop here (the moves stay), back to start (undo the route); a save also ends it.

</details>

</details>

<details>
<summary><b>How students get their sections:</b> each watch says whether its students choose their own sections; if not,
TermPoint asks only whether a placement can seat everyone; if so, a typical signup decides harm and vulnerable shapes
are quiet notes. No "time varies" option.</summary>

(Greg, 2026-12-11.) An alarmist tool goes unused, so what TermPoint checks depends on one fact the user knows about
each program.

- **A checkbox on each watch: "Students choose their own sections",** unticked by default; its tooltip (approved
  wording, Greg, 2026-12-11): "Ticked: students register themselves, so TermPoint also checks registration risk and
  exposure risk. Unticked: the department places students. Saved with the watch." It is stored with the
  watch, so colleagues share it.
- **Unticked (managed enrolment):** the department places students, so the question is whether a placement can seat
  everyone: stranded sections, no full slate, and how much bigger some sections would have to be ("fits if lab L1A and
  discussion T0A are a third bigger than the others"). A move that makes that worse is harm. Where watches have sizes
  and sections have caps, this is counted in seats, all programs together (see Seats).
- **Ticked (students choose):** also the risks of free choice, in two parts (Greg, 2026-12-11), the same for every
  watch, with a size or without.
  - **A typical signup decides and ranks harm:** how many students random signup orders leave without a workable
    week. The same random signups are used before and after a move, so an unchanged timetable gives exactly the same
    number, and a move is harm when it leaves at least one more student without a week. It is an estimate and says
    so ("about 10 of 117"), with a bad year beside it for scale (1 signup in 20: "in a bad year, 18"). It assumes the
    program fills its sections, which overstates it for service courses: hence the default.
  - **Vulnerable shapes are quiet notes,** never harm, never counted: an *exposure inside the watch* (once called exact fit and shared; Greg's two drawings:
    lab 4's only tutorial, tut 4, is also open to labs 1 and 2), and the same from outside the watch: a section the
    program can't do without (or a group with exactly its share, as in the drawing) that another watch's students, or
    outside students where caps are entered, can also take while they have other options. (MTRL-Y2's only usable
    MECH260 lecture is 101; ENPH-Y3 can take it though it has 102.) These bite when something draws students to a
    section: an earlier registration window, a popular time or instructor.
  - **The worst signup order is not worked out.** A trial on UBC Engineering found it took minutes per spot and left
    whole cohorts without a week where random signups lost almost none (MECH-Y3: 33 to 67 of 125, against at most 3
    in 1,000 random signups). It needs every student with a choice to pile into the one section a program depends
    on, which the quiet notes point out instead.
- **No "time varies" option.** A section whose time differs by day or week is entered as it is (TermPoint already holds
  different times per day and per week). One whose time isn't known yet is left unscheduled: a section with no time
  never clashes. Only the scraped demo data lacked real times (UBC's "Time varies" sections, which made MECH-Y2 look
  badly squeezed); that is fixed at import, not in the app. A "time not final" flag waits until a user asks for one.

</details>

<details>
<summary><b>Seats:</b> where watches have sizes and sections have caps, TermPoint counts seats, with all programs
together; elsewhere the time checks stay facts and the even-share checks say "if the sections are similar in
size".</summary>

(Greg, 2026-12-11, after a trial on UBC Engineering's Winter Term 1 with caps and program sizes he estimated from
real enrolments; approved by Greg the same day. Details and numbers: the item notes.)

**Today and with seats:**
- BMEG230 T1C clashes with another BMEG-Y2 course. *Today:* "T1C is stranded for BMEG-Y2", and nothing says
  whether that matters, so the scheduler may let it go. *With seats:* "BMEG-Y2's 84 students fit only 72 tutorial
  seats: 12 short. T1C would make room."
- *Today:* MECH-Y3 looks at risk when students choose their own sections (about 18 students without a week),
  because every section is assumed to be its even share. *With seats:* once every program signs up together into
  real seats, its sections have room to spare, and the warning goes away.
- ELEC-Y4's watch includes ELEC481, which only some of its students take. *Today:* nothing shows. *With seats:*
  "ELEC481 holds 58; ELEC-Y4 has 140 students. If not all of them take it, make a watch for those who do."

**What it needs:**
- **A size on the watch:** an optional "Students" number beside "Students choose their own sections". Blank means
  no seat claims for that watch, only the checks below under "Without numbers".
- **Caps** as entered today on sections (with the course and default fallbacks). A section with no cap is never short.
- **Overage:** one setting for the timetable, default 0%: sections may run that much over their cap.
- **Outside students:** a course's seats, less overage, minus the sized watches' students, on the assumption that caps
  are set for expected enrolment. They may take any section of the course with room. Where the sized watches already
  need more than the course's seats, there are none, and that shortfall is itself reported.
- **Choices and term splits:** a watch per option, each with its own size (principle 2 holds: no "one of" rules). When
  a watch needs more seats than a course has, the message suggests it.

**All programs together.** Programs share sections, so one program's fit depends on the others: seats are checked
with every sized watch at once, never one watch alone (alone is too hopeful, a fixed slice each too gloomy). A seat
problem names the section that runs out and the watches that compete for it, and shows on each of those watches
("MECH-Y3, with MANU-Y3: MECH360 102 is 20 seats short"). In the trial one check for all of UBC Engineering took well
under a second.

**The measures, for sized watches:**
- **Students placed** (box unticked): can everyone be seated? If not, the fewest extra seats, by section, that would
  seat everyone ("fits if L1A gets 5 more seats"). This replaces narrowing as the problem; narrowing stays as the
  "Why".
- **Students choose** (box ticked): how many students a typical signup leaves without a workable week, all programs
  signing up together, in students (see How students get their sections). Vulnerable shapes are quiet notes.
- A move is harm when it adds a shortfall on any sized watch, or leaves at least one more of its students without a
  week in a typical signup.

**Without numbers** (no size on the watch, or no caps):
- **Stated as fact:** no full slate, stranded sections, the fewest moves, and the map's verdicts on weeks and on
  instructor and room clashes. None of these need seats.
- **Estimated, assuming each course's sections of the same type are similar in size (said once, under the warnings):** narrowing, the inside-exposure note when several
  sections are depended on, the typical signup as shares, and the room a watch loses to sections its students can't use
  (Greg, 2026-12-29: 3 of 4 discussions stranded leaves room for about 1 in 4 of the students it could hold).
- **A quiet nudge** on a watch without a size, to add one (approved wording in the item notes).
- **Not said at all:** spare seats, programs competing, a course not every
  student takes.

</details>

<details>
<summary><b>Principles:</b> show implications, never choose a time; a program is a tag; flag, don't forbid;
fewest moves within what the user rules out; nothing hidden; one step ahead, walked; always know where you are on
the route; a route is ordinary edits; costs are honest; health is per watch; check only what the user has entered; the verdict must be true.</summary>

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
    watch" (principle 5) (Greg, 2026-12-09). A seat problem can belong to several watches at once; it shows on each,
    naming the others (see Seats; Greg, 2026-12-11).
11. **Check only what the user has already entered; promise no more.** TermPoint checks what it can work out from
    what is already there: watches (and whether their students choose their own sections), instructors, rooms, legal
    start times, and capacities, watch sizes and the overage setting where entered. Other harm is the user's judgement: a section placed on purpose (the evening section for working students), lost variety,
    protected free time, links across terms, exam slots, sections that must move together, groups no watch covers.
    Checking those would mean the user entering many more constraints, and TermPoint is meant to stay simple, not
    become a student records system (Greg, 2026-12-10). Because of that line, the wording never claims more than was
    checked: a solved spot says "Solved. TermPoint's estimate of access improved." (approved wording, item notes), never
    "your problems are over".
12. **The verdict must be true.** Most use won't be rescuing a broken timetable but adjusting one that already ran in an
    earlier term. There the map is the value, and above all "nothing checked got worse": if users can trust it, they
    are free to play, moving sections well beyond the ones suggested (Greg, 2026-12-10). So:
    - A move is judged against every watch the moved section is in, not only the watches the route started with; such
      a watch joins "Checking" for the rest of the route, measured from where the route began. (The wireframe judged
      only the route's own watches: during a MECH-Y2 route, moving CHBE364 101 to Mon 8:00 took ENVE-Y3 from 60 full
      slates to none, and the map showed blank.)
    - After every drop, the verdict is worked out again from scratch, without cached results, and compared with what
      the map promised. A disagreement is shown plainly, never hidden.
    - Every colour means exactly what the legend says. Blank is "harms nothing", so a spot that harms anything, an
      instructor's clash included, is never blank.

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
3. **Rules that must always hold,** on random timetables: undo restores exactly; dropping on a solved spot leaves no new
   problem when everything is worked out again; un-stranding never adds narrowing; a verdict doesn't depend on the
   order spots are worked out; renaming sections or shifting the whole week changes nothing.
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
- **Enrolment:** who has already registered where. (A watch's planned size is in bounds: see Seats.)
- **Harm that needs constraints the user hasn't entered** (principle 11).

</details>

<details>
<summary><b>Open questions:</b> 1 open.</summary>

- **Reserve Codes:** sections already carry them (a reserve and a number). If the number is reserved seats, it is a
  program's share of a section, which the seat check should use.

Settled 2026-12-09: the rest of the app during a route (principle 8); the watch as the unit of health (principle 10).
Settled 2026-12-11: how to measure a watch's health beyond yes/no, by seats where entered (see Seats); candidates
were slate counts, narrowing and the even-share measures. Also settled 2026-12-11, after a trial on UBC data: when
students choose, a typical signup decides harm for every watch and vulnerable shapes are quiet notes; the worst order
is not worked out (see How students get their sections).

</details>
