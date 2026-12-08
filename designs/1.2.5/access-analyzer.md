# Access Analyzer and Easy Access Watches — Progressive Design Spec

## Status
Current phase: **Build.** Phase 6 locked 2026-11-24 (Q45–Q48 as recommended). Phase 5 locked 2026-11-23 (Q41–Q43 as recommended; D29). Phase 4 locked 2026-11-23 (Q37–Q40 as recommended). Phase 3 locked 2026-11-23 (wireframe rounds 1–9 settled; D17, D26, D28 agreed; D25
superseded by D28; Q29–Q34 answered; where the draft sections and a round differ, the round wins). Phase 2 locked 2026-11-10
(Q18's extra component names and Q28 left open, not blocking); Phase 1 locked 2026-11-06.
Last session: 2026-11-24
Next step: piece B (data layer and the watch conversion). Piece A done 2026-11-24. State of the work: the 1.2.5 release ledger.
Release: 1.2.5 (added 2026-11-16); whether the whole feature or only the first piece ships in it is still open

---

## Phase 1: Problem Statement

### The problem
TermPoint measures a timetable's quality mainly by **student access**: can the students who need a set of courses
in a term actually take all of them, and how many of them can? Two things stand in the way today.

**1. Access is hard to judge.** Access watches draw a teal box around any two overlapping sections from different
courses. That says "these overlap", even when students have other sections that don't. It does not say whether the
overlap matters: whether students still have a way through, how many of them, or which single section everything
hangs on. Timetables are in flux; sections move for instructors, rooms and emergencies, and each move can quietly cut
students off. Nobody finds out until registration.

**2. Access watches cost too much to set up, so they go unused.** Users want to get in, get the job done and get out.
Some departments don't use custom tags at all. Today a watch:
- lives in a popup off the grid's Access group, where many users will never look;
- opens on **tag mode**, with lists labelled "Tags (AND)" and "Levels (OR)", which is empty for a department without tags;
- in course mode, means ticking boxes in a short scrolling list of every course, with no search;
- belongs to **one semester**: Copy Semester copies sections only, so every watch is rebuilt by hand every term.

Every feature that serves student access (the conflict boxes, this analyzer, the Slot Browser's access check) depends
on watches existing. If setting them up is a chore, none of those features gets used, and timetables are worse for
students. **So this spec treats easy watches as half of the feature, not a side issue.** The course sets the user
sets up in advance are what tell the app what matters (D4).

### Terms (D2)
*"Part" was renamed **component** throughout by Greg on 2026-11-20 (user-facing text, this spec, the ledger and the
current wireframe). Wireframes r1–r7 keep "part" as the record of their rounds; the mock's code keeps `parts`.*

| Term | Meaning |
|---|---|
| **Access watch** | What the user defines: a named watch over a course set, for whatever group of students needs those courses together in one term (a year of a program, a cohort, a specialised niche) |
| **Course set** | The courses an access watch covers |
| **Slate** (full slate) | A selection of sections, one for each course in the course set, none of them conflicting. Two slates differ if they differ in at least one section |
| **Partial slate** | A selection of non-conflicting sections covering *some* of the courses in the course set. A partial slate for a chosen subset of courses is exactly a full slate of that smaller set |
| **Essential section** | In every full slate. If it moves badly, students may be cut off |
| **Usable section** | In at least one full slate |
| **Stranded section** | In no full slate. Students of the watch can never use it as part of a full slate, so its seats don't count for them |
| **Seats** | The most students who could each hold a full slate at once, within the sections' capacities |
| **Access Watch panel** | Where watches are listed, created and edited, and where each watch's health and notices are shown |

"Program" is not used for any of these: a university program spans several semesters, and course sets also serve
cohorts and niches that are not programs (D2).

### Stories

**Today.** Alice copies last fall's semester into Fall 2027. Last year someone built an "Enviro Y2" watch (BIOL 201,
CHEM 213, GEOG 250, PSYCH 101, STAT 104); it didn't come along, and Alice doesn't know it ever existed. In August,
PSYCH 101 A's instructor changes and Alice moves it to Tue 10:00. It now overlaps CHEM 213 A, the only CHEM 213
section. No box appears. Enviro Y2 students can no longer take all five courses, and the first anyone hears of it is
a student at registration.

**With the feature.**
- Copying the semester brings the Enviro Y2 watch along.
- Alice changes PSYCH 101 A to Tue 10:00 in the editor. A short line appears under the meeting rows: "Affects
  access for Enviro Y2. See the Access Watch panel." The details are not crammed into the editor (D6). Alice glances
  at the panel: "Enviro Y2: this change would leave no full slate. PSYCH 101 A would overlap CHEM 213 A, the only CHEM
  213 section." She tries the finder instead and picks Thu 10:00.
- Had she saved anyway, the panel's notice for Enviro Y2 would say: "Students can no longer take all 5 courses.
  PSYCH 101 A now overlaps CHEM 213 A, the only CHEM 213 section. Move one of them, or open Enviro Y2 to see what's
  left."

**A course isn't offered this term.** Copying Fall 2026 into Fall 2027 brings Enviro Y2 along, but GEOG 250 has no
sections in Fall 2027 (it alternates years). The app does not silently report "no full slate" for the watch. Instead
the Access Watch panel flags it: "Enviro Y2: GEOG 250 isn't offered in Fall 2027." Alice can remove GEOG 250 from the
watch for this semester, or leave it there if a section is still to be added (Q6).

**How much access is there?** Before finalising the timetable, Alice opens the Access Watch panel. Each watch has one
line: "Enviro Y2: 12 slates · up to 40 students · depends on PSYCH 101 A". Clicking it colours the grid: PSYCH 101 A
stands out as the section everything depends on, and GEOG 250 C is dimmed because it can't be part of any full slate.
Alice can step through the slates one at a time.

**No full slate.** Another watch reads: "First-year Science: no full slate · best partial slate covers 3 of 4 ·
CHEM 101 can't fit with the rest". Alice knows which course to look at.

**A component-time student.** Many students don't take every course in their semester's course set, even when full
slates exist. Dana, an advisor, is helping a student who will take only BIOL 201, GEOG 250 and STAT 104 of the five
Enviro Y2 courses, and who wants BIOL 201 B because a friend is in it. Dana opens the Enviro Y2 watch, ticks those
three courses, pins BIOL 201 B, and pages through the partial slates on the grid that contain it: "Slate 1 of 4:
BIOL 201 B, GEOG 250 A, STAT 104 C". Slates 1–2 use Tuesday mornings, when the student works; slate 3 suits. A
minute, not a session with three printouts.

**The seats trap.** A watch on BIOL 201 + CHEM 213. BIOL 201 A has 10 seats and B has 100; CHEM 213 A has 10 and
B has 100; both B sections meet MWF 10:00. On paper each course has 110 seats. In truth everyone in BIOL B must take
CHEM A, and everyone in CHEM B must take BIOL A: **20 students** can hold a full slate, not 110.

**Shared seats.** PSYCH 101 A is in both Enviro Y2 and First-year Science. Each watch's "up to 40 students" counts
its 40 seats as if they were all its own. The panel says so: "PSYCH 101 A's seats are also counted by First-year
Science." The two numbers can't simply be added (Q4).

**A department with no watches.** Bob schedules a department that has never set one up. He opens the Access Watch
panel and clicks "Add an access watch". He can paste "BIOL 201, CHEM 213, GEOG 250, PSYCH 101, STAT 104" from the
academic calendar, or type "BIO" and pick courses from an autocomplete list. Done. The health line appears at once.

### What "done" looks like

**A. Access watches are easy**
1. A watch set up once carries forward when a semester is copied. Courses in its course set that the new semester
   doesn't offer are flagged, and the user decides what to do with them (Q6).
2. A watch is created by pasting course codes or picking courses with autocomplete. No mode choice up front; tags and
   levels are an advanced option (Q7).
3. Users see the D2 terms, never "tag mode" or "AND/OR".

(Creating a watch from sections selected on the grid is deferred (D5). The app does not prompt users to create
watches (D4).)

**B. Access is visible**
1. Each watch shows one line in the Access Watch panel: how many full slates; up to how many students; which
   section(s) it depends on. With no full slate, the best partial slate and the course(s) that can't fit. Seats
   shared with other watches are flagged (Q4).
2. Saving an edit that makes a watch's access worse puts a notice on that watch in the Access Watch panel: what
   happened and what to do (Q5).
3. While a section is being edited, the editor shows only a short pointer when the unsaved change affects a watch;
   the details are in the Access Watch panel (D6).
4. One grid picture shows essential, usable and stranded sections. The user can step through slates, and pin one or
   more sections to step through only the slates that contain them (Q11).
5. From a watch, the user ticks any subset of its course set and pages through the partial slates for that subset on
   the grid, whether or not full slates exist (D3). Pinning works here too. Nothing is saved: the subset and pins are
   a view, not a new watch.
6. The teal boxes on the grid stop flagging overlaps that leave students other choices (Q16).
7. The Slot Browser ranks placements with the same engine (Q12).
8. Nothing to set up beyond listing the courses.
9. *(Added 2026-11-10, Phase 2 D16.)* "Check all courses" lists courses whose own components can't all be taken together
   (a lab that conflicts with the only lecture), with no watch needed.

### How the analysis works (proposed)
- **The graph.** The sections of the course set are the points. Two sections are joined when they belong to
  *different* courses and don't overlap. (Same-course sections are never joined, or a slate could take two PSYCH
  101 sections.) A full slate is then one section from every course, all joined to each other: an n-clique in an
  n-partite graph. A partial slate is a smaller clique.
- **The search is small.** Because every slate takes exactly one section per course, no general clique algorithm is
  needed: pick one section per course, starting with the course that has the fewest sections, and drop any candidate
  that conflicts with what's already picked. Five courses of four sections each is at most 1,024 combinations. The count
  is capped ("more than 10,000").
- **Pins narrow the search.** A pinned section is the only candidate for its course, so pinning makes the search
  smaller still.
- **Essential, usable and stranded don't need the full count.** A section is usable if one full slate with it exists
  (search with it fixed; stop at the first). It is essential if no full slate exists without it. Each is a short search.
- **Partial slates cost nothing extra.** The slates for a chosen subset are the same search run on that subset
  (D3). When no full slate exists, the same search, allowed to skip courses, also finds the largest partial slate and
  which courses are left out (the health line).
- **Courses not offered.** A course in the course set with no sections this semester is reported as "not offered",
  never folded silently into "no full slate" (Q6).
- **Seats.** Two courses: an exact max-flow. Three or more: a packing problem, hard in general but small here; a
  linear program over the slates gives a close upper bound, enough given that capacities are estimates. Never the
  smallest course total, which overstates (the seats trap above). Each watch is computed on its own, so a section in
  several watches is counted by each; that overlap is flagged, not resolved (Q4). Phase 2/5 checks the cost for large
  watches.
- **One conflict test, one coverage rule.** "Do these two sections overlap" is the conflict detector's existing test
  (same day, half-open times, odd/even weeks). Which sections a watch covers is the detector's rule. Both live in one
  place that the detector, the analyzer and the Slot Browser share.
- **A general API, not panel code (D8).** Everything above lives behind one UI-free service that any caller can use:
  which watches cover a section; slates (full or partial, for any subset, with pins); essential / usable / stranded;
  best partial slate; seats; and "what if" — the same answers for a proposed set of sections (a section moved, added
  or removed, unsaved). The Access Watch panel, the editor pointer, the teal boxes and later the Slot Browser all
  call it; none of them computes access on its own.
- **Whole semester.** The analysis ignores grid filters. A filter must never change how much access a watch reports.
- **When it runs.** On section save and semester change (filters don't affect it, so not on every grid redraw), and
  on the unsaved section while the editor is open (B3).

### Design principles
- **Few nouns, used exactly.** Access watch, course set, slate. Everything else follows from those.
- **Nothing set up twice.** What the user tells the app stays told, across semesters.
- **The user says what matters, in advance.** Course sets are the user's statement of what must fit together. The app
  doesn't infer them or prompt for them (D4).
- **Speak when it matters, otherwise stay quiet.** The app speaks only when an edit changes access for a watch.
- **Details in one place.** The editor points; the Access Watch panel explains (D6).
- **Exact rather than misleading.** Whole slates, not pairs of sections; real seats, not course totals.
- **Honest about limits.** Seats are shared with other students and other watches; courses scheduled elsewhere are
  invisible; courses not offered this term are named; sections without times are assumed to fit. Each limit is said
  in plain words where it affects a number.
- **Informational, not prescriptive.** Shows access; the user decides.

### Relationship to existing and planned features
- **Program conflict detector (teal boxes).** Today it boxes any overlap between sections of two courses in a watch,
  even when each course has other sections that fit. That is useful, but only somewhat: most boxes may not matter. With
  slates available, the boxes should show only overlaps that cost students something (Q16). This changes what existing
  users see, so it needs a What's-new line. (The code's `ProgramWatch` names can stay; only user-facing words follow D2.)
- **Slot Browser** (`designs/slot-browser.md`). Its D2 (the program check uses watches) is unchanged and gains most
  from easy watches; its labels should follow these terms. **Its D3 level 2 is a pairwise shortcut that can be
  wrong.** Story: a watch on STAT 104, GEOG 250 (A, B) and CHEM 213 (A only), where GEOG 250 B conflicts with CHEM 213
  A. The finder offers STAT 104 a time that overlaps GEOG 250 A and calls it level 2 because 250 B is free. But no
  slate can hold 250 B with CHEM 213, so no full slate is left. Judged by slates, that placement is level 3. See Q12.

### Not in this feature (proposed)
- Auto-scheduling or optimising a timetable for access.
- Enrolment data, demand forecasting, or waitlists.
- Electives as a watch rule: course sets that *mean* "any two of these five". The watch still means "all of these";
  choosing a subset is something the user does when browsing (D3), and the health line, notices and seats stay
  about full slates.
- A student record: the analyzer never stores who a student is or what they chose.
- A student's year across terms (Fall and Winter together).
- Courses scheduled by other departments, which aren't in the database (possible later, through shared schedules).
- The app suggesting or prompting for watches (D4).
- Creating watches from grid selections or the section editor (D5; possible later).

### Production and data safety
- **The analyzer itself** only reads sections and watches and computes. No new persisted data, no save-path change:
  the four shared-database rules are untouched and the `MinimumVersionToWrite` answer is No. *(Phase 2 adds a
  user-edited components list on courses, D9/D13, which is a Yes; see Phase 2's Production section.)*
- **Copying watches with a semester (Q6)** adds rows to an existing table inside the existing copy, with no new
  field, and older versions read, edit and delete those rows correctly. Courses and tags are shared across semesters,
  so a copied watch's course and tag IDs stay valid even when a course isn't offered. The copy should write watches in
  the same transaction as the sections, so a failed copy leaves neither. **For Greg:** the `MinimumVersionToWrite`
  question taken literally ("could the new version save anything the old version wouldn't have?") says Yes, since
  copying now saves extra rows; the intent (nothing an older version would damage) suggests No. If Q6 stores a
  per-semester "not offered, keep anyway" mark, that is new data and a Yes.
- **Paste-a-list and the course picker (Q7)** are new ways to fill in the existing model: No.
- **Changing the teal boxes (Q16)** is display only: No. It does change what existing users see.
- **Anything newly stored is a Yes:** an expected intake per watch (Q4), a "students take all of these" mark (Q1),
  a link from reserves to watches (Q4). `ProgramWatch` already derives from `PersistedRecord`; any future code that
  rebuilds a watch (an edit form) must call `WithExtensionDataFrom`.
- **No new save path** anywhere: every write goes through the existing save.

### Decisions made

| # | Decision | Rationale |
|---|---|---|
| D1 | **One combined spec (2026-10-30).** Easy access watches and the Access Analyzer are designed together | Every access feature depends on watches existing; an analyzer nobody sets up produces nothing |
| D2 | **Terms (Q10, 2026-11-06).** The user defines **access watches**; each specifies a **course set**; a **slate** (full slate) is a selection of non-conflicting sections, one for each course in the set; a **partial slate** covers some of the courses. "Program" and "timetable" are not used for these | A university program spans several semesters, and course sets also serve cohorts and niches. The many section combinations for one course set must not each be called by the course set's name; "slate" is a specific noun for one combination |
| D3 | **Partial slates are first-class (2026-11-06).** The user can pick any subset of a watch's course set and page through its partial slates, even when full slates exist | Students often study component-time and don't take everything in their semester's course set. An advisor helping a student who takes 3 of 5 courses wants to page through the options quickly |
| D4 | **The app does not prompt for watches (Q9, 2026-11-06).** No "do students take these together?" questions. Instead, setting up course sets in advance is made very easy | There is bound to be a lot of overlap, so users would turn the prompt off at once. The course sets the user sets up are the statement of what matters |
| D5 | **Creating watches from the grid or the section editor is deferred (Q8, 2026-11-06)** | Appealing, but not needed at this stage; the Access Watch panel with paste and autocomplete is enough |
| D6 | **The editor points, the panel explains (2026-11-06).** While a section is edited, the editor shows only a short line when the change affects a watch ("Affects access for Enviro Y2. See the Access Watch panel"). Details and notices live in the Access Watch panel | The editor has little room; a full explanation per watch would crowd it |
| D7 | **Pinning is for stepping (2026-11-06).** The user can pin one or more sections and step through only the full or partial slates that contain them | The advisor's case: the student says "I want that one"; show every slate that keeps it |
| D8 | **The access-watch code is a general API (2026-11-06).** Watch coverage, the conflict test and the slate analysis are one UI-free service with a "what if" entry point for unsaved or proposed changes (see "How the analysis works") | The Slot Browser will need it later to rank placements (Q12); one engine means the finder and the panel never disagree |

### Questions settled at lock (2026-11-06)
At the Phase 1 lock Greg adopted each recommendation below as the answer, except **Q2**, which has no recommendation
to adopt and is carried into Phase 2. Later phases may still refine the details each answer leaves to them.

| Q | Question | Answer (recommendation adopted) |
|---|---|---|
| Q1 | **Which watches does the analyzer judge?** "Students take every course" fits an explicit course list. It doesn't fit a tag-mode watch like "all 300-level BIOL". Worse, in tag mode the course set is implicit: untag the only tagged section of a course and the course drops out, so access looks *better* | Course-list watches only. Tag-mode watches keep their boxes but get no health line, with a quiet note saying why |
| Q2 | **Lectures and labs.** If a course has lecture and lab sections, a slate needs one of each: one section per course *and section type*, not per course. How is this modelled in real data: sections of the same course with a section type, separate courses, or meetings inside one section? Are particular labs tied to particular lectures? | Needs Greg's knowledge of the data. If labs are sections with a section type, group by (course, section type); tied labs are a later step |
| Q3 | **Sections with no meeting times** overlap nothing, so they fit every slate. Right for asynchronous online, misleading for "not scheduled yet" | Count them as fitting, and say so in the health line ("assumes 2 sections without times fit anywhere") |
| Q4 | **Seats.** Capacity is shared with other students (40 seats in PSYCH 101 A aren't 40 Enviro seats) and with other watches (PSYCH 101 A may be in two watches, each counting all 40). Some sections have no capacity set. A number means more against an expected intake, and reserved seats could give a guaranteed number | Show "up to N students", worded as a ceiling. Flag any section whose seats another watch also counts, naming the watch. If a usable section has no capacity, say "seats unknown" and name it. Splitting shared seats between watches, expected intake and the reserves link wait for a later release |
| Q5 | **What puts a notice on a watch?** | Only a change that matters: no full slate left; a course in the set not offered; seats fall below expected intake (once that exists); a section becomes newly essential. Also a notice when a watch that had no full slate gets one back. Each notice names the sections and a next step |
| Q6 | **Carrying watches forward.** Copy Semester copies watches. A semester with none, whose same-named semester last year had some, gets a one-time offer to bring them over. A course in a copied watch may not be offered in the new semester | Copy both ways. After the copy, one message lists the watches with courses not offered ("Enviro Y2: GEOG 250 isn't offered in Fall 2027"), and the panel keeps flagging them. The user removes the course from the watch, or leaves it while a section is still to be added. Until then the watch's health is about the courses that are offered, clearly labelled ("4 of 5 courses offered") |
| Q7 | **Creating a watch.** Paste course codes, or type and pick from an autocomplete course picker; name filled in automatically; tags and levels under "more options". Codes the department doesn't schedule get a plain note | Yes. Course list becomes the default mode |
| Q11 | **Viewing slates.** One grid picture (essential / usable / stranded) first, then stepping through slates with the Room Browser's ghost tiles and stepper, with pins (D7) to narrow | Yes; details in Phase 3 |
| Q12 | **Slot Browser D3.** Judge access levels by whole slates (level 1: no overlap; level 2: overlaps, but every watch still has a full slate; level 3: some watch loses its last full slate), using this engine | Yes, one shared engine. Settle it in the Slot Browser spec, whose Phase 1 is still open |
| Q14 | **The student's own constraints.** Dana's student works Tuesday mornings. Should the user be able to block out times so that slates using them are hidden or sorted last? | Not in the first version: paging plus pins is enough to start. If advisors ask, add a simple "student is busy" time block, held in memory only, never saved |
| Q15 | **Who browses slates?** Advisors may not be TermPoint's usual schedulers, and may open the database read-only (or a copy). Browsing slates changes nothing, so it must work read-only | Yes: browsing and paging work in read-only mode and in the WASM demo. Whether advisors are a target audience (install, licensing) is Greg's call, outside this spec |
| Q16 | **What the teal boxes should show.** Today any overlap between two courses in a watch is boxed, even when both sections can still be part of other full slates | Box an overlap only when it costs students something: it leaves a section stranded, or leaves the watch with no full slate. Other overlaps get no box (or a faint one; Phase 3). Hovering a box says what it costs, in D2 terms |

### Delivery order (proposed)
0. **Delivery type** (Phase 2 D14). A small section field of its own; the analyzer doesn't depend on it, so it can
   ship in the analyzer's release or earlier. Its details (editor, filter, import column, export, Copy Semester) are
   outside this spec.
1. **Easy access watches** (Q6, Q7, D2 terms). Small, improves the feature users already have, ships alone.
2. **The analyzer** (health line, panel notices, editor pointer, grid picture, pins, subset paging, revised teal
   boxes).
3. **The Slot Browser** uses the engine for D3.
4. Later: expected intake, shared-seat splitting and reserves (Q4); creating watches from the grid (D5).

---

## Phase 2: Domain Model (LOCKED 2026-11-10)

Entities, relationships and the rules that always hold. No code, tables or screens (Phases 5, 4, 3).

### What the real data says about labs (Q2 probe, 2026-11-06)
Two databases, two opposite models. Section types are user-defined, so **what a section type means differs by
institution**.

**UFV BIOL** (336 sections, 15 semesters): labs are **separate courses** (BIO 111 and BIO 111LAB). Section type
means **delivery mode** (F2F, Blend, Online Asynch, Online Synch); BIO 105 has F2F and online sections, which are
alternatives. "Lab" is a meeting type, occasionally inside a lecture section. Codes suggest a campus tie (AB/A# at
Abbotsford, CH/C# at Chilliwack). No capacities set.

**UBC** (563 sections, Winter Term 1 2026-27, from the Workday scrape): labs and tutorials are **sections of the
lecture's course**, told apart by section type (Lecture, Laboratory, Discussion, Studio, Seminar, Workshop, Thesis,
Independent Study). Of 228 courses, 59 are Lecture + Discussion, 51 Lecture + Laboratory, 28 all three. BMEG 230:
lecture 101, labs L1A–L1D, tutorials T1A–T1D; a student takes one of *each*. Seven courses have two or more lectures
(MECH 463: 101, 102, two labs, four tutorials). Nothing links a lab to a lecture. No capacities set; 52 sections have
no times; one watch exists ("Prior Biomed Sequence", course list of six).

Consequences:
- "One section per course" is right for UFV and **wrong for UBC**: a BMEG 230 slate needs a lecture, a lab and a
  tutorial.
- "One per (course, section type)" is right for UBC and **wrong for UFV**: it would demand one F2F *and* one online
  BIO 105.
- So each **course** says which section types are its **components** (students take one of each: Lecture, Laboratory,
  Discussion). Any other section type, such as F2F or Online, is just a description. The app infers each course's
  components from its sections and the user confirms or corrects them under Courses (D9, D13).
- How section type is used elsewhere: Greg's survey of about 20 institutions found that their uses fit into a section
  type, a delivery type and perhaps a tag or two. So sections gain an optional **delivery type** (D14), and section
  type can mean "which component" everywhere.
- Data caveat: in 4 UBC courses a lab and a tutorial meet at exactly the same time (BMEG 230 L1A and T1A, Tue
  15:00). They probably alternate weeks, which the scrape doesn't record; as entered they conflict, and the analyzer will
  say so.

### Stories

**Labs as components of a course (UBC).** Bob's "Biomed Y2" watch lists BMEG 230, CHBE 201 and ELEC 203. A slate for it holds
five sections: BMEG 230's lecture, one of its labs and one of its tutorials, plus a CHBE 201 lecture and an ELEC 203
lecture. Bob moves BMEG 230 L1C to Wed 13:00, onto CHBE 201's only free lecture slot. L1A, L1B and L1D still fit, so
nothing is lost and no notice appears. Had L1C been the only lab free of CHBE 201, it would have been *essential by
timing*, and the panel would have said so before he saved.

**Labs as courses (UFV).** Alice's "Bio Y1" watch lists BIO 111, BIO 111LAB, CHEM 113 and MATH 111. Here the lab is
its own course, so it is in the course set by name. BIO 111's sections are typed F2F and Online; neither name looks
like a component, so the inference gives BIO 111 no components, and a slate takes any one of its sections. Same engine, same
answers. Nothing in Alice's database changes.

**Checking the inferred components.** Bob opens Biomed Y2 for the first time. The watch's detail lists "BMEG 230: lecture + lab +
tutorial (inferred) · CHBE 201: lecture (inferred) · ELEC 203: lecture (inferred)". They look right; he clicks "These
are right", which saves them to the three courses, and the "(inferred)" marks go. Nothing was written before he
clicked.

**A component goes missing.** BMEG 230's components are lecture, lab and tutorial. Bob deletes the last lab section by
mistake. Without a rule, slates would get *easier* (no lab needed). Instead the panel says: "BMEG 230 has no lab
sections in Winter Term 1. Add one, or edit BMEG 230's components if it no longer has a lab."

**A first-time user.** Carla starts with an empty database, then imports her sections a week later. The components are
inferred as soon as the sections exist. She never sees a setup step.

**Chilliwack.** Bio Y1 shows "32 slates". Most of them pair an Abbotsford lecture with a Chilliwack lab, a 30-minute
drive away. Nobody takes those. Whether the app should count them is Q17.

**Only section vs. essential by timing.** CHEM 213 has one section, A. It is in every slate simply because it is the
only one; Alice knows that already. PSYCH 101 has three sections, but B and C both conflict with CHEM 213 A, so every
slate uses PSYCH 101 A. *That* is news. The health line names PSYCH 101 A, not CHEM 213 A (Q19).

**What if.** Alice has PSYCH 101 A open in the editor at Tue 10:00, not yet saved. The panel and the editor pointer
both answer from the same picture: the saved semester with that one change laid over it. Bob, viewing the same
database, sees the saved semester only.

### Entities

| Entity | What it is | Relationships |
|---|---|---|
| **Course** | A catalogue course (BIO 111, BMEG 230). Shared by all semesters | Has sections, per semester; has a **components** list, confirmed or not set (rules 4–6) |
| **Section type** | User-defined kind of section (Lecture, Laboratory, Discussion…; at some institutions still F2F, Online) | Shared by all semesters; a section has at most one; a course's components are drawn from them |
| **Component** | One section type a student of the course takes one section of (BMEG 230: lecture, lab, tutorial). A course with no components or one component asks for one section, of any type | Belongs to a course; confirmed by the user or inferred |
| **Delivery type** | User-defined description of how a section is taught (F2F, Online, Blend) | Shared by all semesters; a section has at most one; plays no component in access (D14) |
| **Section** | One offering of a course in one semester | Belongs to one course and one semester; has meetings; may have a section type, a delivery type, a capacity and a campus |
| **Meeting** | One weekly time a section meets: day, start, end, which weeks (every week, odd, even, or a week list). In person or remote | Part of one section |
| **Access watch** | A named, user-defined statement that some students need these courses together this term. Enabled or not | Belongs to one semester; has one course set (or, the advanced kind, a tag/level rule) |
| **Course set** | The courses a course-list watch names | Part of one watch; refers to courses |
| **Semester view** | The semester's sections as the analyzer sees them: the saved sections, with any *proposal* laid over them | One per question asked; never stored |
| **Proposal** | Changes not yet saved: a section moved or edited, added, or removed | Part of a semester view; may be empty |
| **Slate / partial slate** | A choice of sections, one for each component of some courses, none conflicting (D2) | Drawn from one semester view, for one watch |
| **Analysis** | Everything reported about one watch in one view: slates, roles, best partial slate, seats, flags | Derived; never stored (D10) |
| **Notice** | A message on a watch saying its access got worse (or came back) after a change | Derived by comparing two analyses (Q21) |

Subsets and pins are not entities: they are choices made while browsing, held only by the screen (D3, D7).

### Rules (invariants)

**Coverage**
1. A course-list watch covers every section in the view whose course is in its course set. A tag/level watch covers
   sections by today's rule (all listed tags, any listed level). One coverage rule, used by every caller.
2. Only **enabled course-list watches** are analysed (Q1). Disabled watches get no analysis, no notices, no boxes.
   Tag/level watches keep today's pairwise boxes and get no health line.
3. A course in the course set is **offered** if the view has at least one section of it, **not offered** otherwise.
   "Offered" is computed every time, never stored. Analysis runs on the offered courses and says so ("4 of 5 courses
   offered"). A course whose sections all lack times is offered.

**Course components** (D9, D13)
*Rules 4–6 revised 2026-11-23 by round 8's revision 8f (Greg; D27). Before 8d: each course's list was inferred from the
component-name list until confirmed course by course. 8d (superseded): courses followed their section types.*
4. Each **section type** is a component type or not (Scheduling Environment → Section Type, **Component**). Stored.
5. Each **course stores its own components** (Edit Course), chosen from the component types; empty means "students take
   one section". The course editor has the final say. The inference (the section types found among the course's
   sections in every semester; for types, the component-name list, Q18) is only a **suggestion**: it pre-fills the setup
   wizard and the course list shown after a type is newly marked Component. It is never shown as "inferred" and never
   used by the analyzer once the setup is done.
6. Only a user's action stores anything: the setup wizard (D27), ticking Component, or Edit Course / Add Course (a new
   course's boxes start unticked: it has no sections). Ordinary edits and saves. Until the setup is done, existing watches
   run on the suggestion and Access invites the setup.
7. A course with **no components or one component**: every section of it counts as a choice, whatever its section type (UFV's
   F2F and Online sections; a Lecture-only course with one Online section).
8. A course with **two or more components**: each section fills the component matching its section type. A section with no
   type, or a type that isn't one of the components, fills no component. It isn't counted, and the watch's detail names it
   ("BMEG 210 ab1 has no section type, so it isn't counted").
8a. *(8f, Greg 2026-11-23.)* **A section of a component type its course doesn't list** is named, because rule 7 would
   otherwise count it as an alternative and make access look better than it is (BIOL 305 saved as "Lecture"; labs added
   later in the Section List): "BIOL 305 L1 is a Laboratory section, but Laboratory isn't one of BIOL 305's components."
   In the watch detail and on the course's row in Courses. A plain fact about the data, not a guess.
8b. *(Greg 2026-11-23.)* **A course created by a section import,** once access checks are set up, gets its components
   pre-filled from its imported sections' component types, and the import summary says so in one line (wording for
   Greg). The user changes them in Edit Course as usual. Without this, rule 8a would flag every new course's labs at
   once. Courses that already exist keep their components; an import never changes them.
9. A section has one section type, so it fills at most one component (D15).
10. A component with no sections in the view is **missing**. The course is then treated like a course not offered (rule 3):
    left out of the analysis and named ("BMEG 230 has no lab sections in Winter Term 1"), never quietly made easier.

**Delivery type** (D14)
11. A section may have a delivery type. It describes the section; components, slates and the conflict test ignore it. It is
    separate from a meeting's remote flag.
12. Existing data is never moved: where section type holds delivery mode (UFV), the inference finds no components, every
    course asks for one section, and that is correct. Users may re-enter delivery modes as delivery types if they
    wish; the app offers no tool for it.

**The conflict test**
13. Two sections **conflict** if some meeting of one and some meeting of the other fall on the same day, overlap in time
    (half-open: one ending at 10:00 and one starting at 10:00 don't conflict), and share at least one week (every week
    shares with everything; odd and even never share; week lists share if they have a week in common). One test, used
    by the detector, the analyzer and the Slot Browser.
14. Remote meetings with times are ordinary meetings. A section with **no meeting times** conflicts with nothing; it is
    reported wherever it affects a number (Q3).
15. Campus and travel time play no component in the conflict test. But a slate's in-person sections must all be at one
    campus; online sections and sections with no campus fit any campus (Q17). *(Reopened by revision 6e: a per-watch
    Multi-campus box, off by default, allows mixed slates and flags them.)*

**Slates**
16. A **slate** for a set of courses has exactly one section for each component of each course, and no two of its sections
    conflict. Two sections of the same component are never in one slate; sections of different components of one course (a lecture
    and its lab) must be. For a course with no components or one component, this is "one section of the course".
17. A **full slate** is a slate for all offered, complete courses of the course set (rules 3, 10). A **partial slate**
    for a subset is exactly a full slate of that subset (D3); nothing else distinguishes them. Subsets are chosen by
    course, never by component: a student taking BMEG 230 takes all of it.
18. A **pin** is a section that must be in every slate shown. A pinned section is the only candidate for its component.
    Pinning a section whose course isn't in the chosen subset adds nothing; pinning two conflicting sections leaves no
    slate, and the screen says why.
19. Slates are counted up to a cap; beyond it the count is "more than N".

**Section roles** (always relative to a set of courses and pins)
20. **Usable:** in at least one slate. **Stranded:** in none. **Essential:** in every slate (only defined when at
    least one slate exists).
21. An essential section is either the **only section** of its component (BMEG 230's single lecture), or **essential by
    timing**: its component has other sections, but each of them is in no slate (Q19).
22. The health line and notices are always about the **full course set with no pins**. The grid picture and stepping
    follow whatever subset and pins the user has chosen (D12).

**Best partial slate**
23. When no full slate exists, the **best partial slate** is a slate for the largest subset that has one. The
    courses outside it are "the courses that can't fit". When several subsets tie, all their left-out courses are
    named ("CHEM 101 or MATH 111 can't fit with the rest").

**Seats**
24. **Seats** for a set of courses is the largest number of students who can each be given a slate such that no
    section is given to more students than its capacity. Never the smallest course total (the seats trap). With components,
    the smallest component (often the labs) usually sets the limit; the definition covers that without a special case.
25. A section's capacity is a ceiling on *all* its students, not just the watch's: seats is a ceiling, worded "up to".
26. Each watch's seats are computed on their own. A section covered by two analysed watches has its seats counted by
    both; that is flagged, naming the other watch, never split (Q4).
27. Sections with no capacity: see Q20. Reserves play no component yet (Q4).

**What if (D8)**
28. Every answer is a function of (semester view, watch, subset, pins). The saved state is the view with an empty
    proposal; there is no second code path for it.
29. The view is the **whole semester**: grid filters never change it.
30. A proposal can move a section between courses or change its section type; coverage and components follow the change.

**Notices** (Q5)
31. A notice compares the analysis before a change with the analysis after it, for each analysed watch the change
    touches. Only these count:
    - **Lost:** had a full slate, now has none.
    - **Not offered:** a course in the set lost its last section.
    - **Component missing:** a course lost the last section of one of its components (rule 10).
    - **Newly essential by timing:** a section is essential by timing now and wasn't before.
    - **Restored:** had no full slate, now has one (good news; it replaces a Lost notice).
    - *(Later)* seats fall below an expected intake.
    A drop in slate count or seats alone is not a notice. Each notice names the sections involved and a next step.
32. Unsaved changes produce the editor pointer, never a notice. Notices come from saved changes.

**Costly overlaps (teal boxes, Q16)**
33. A conflict between two covered sections of different components (different courses, or a lecture and a lab of one
    course) **costs something** if, with that one conflict ignored, a stranded section would become usable. Only costly
    conflicts are boxed. **With no full slate (fewest moves, Greg 2026-11-25/26; replaces the best-partial test and
    Q22's answer):** the marks show the fewest sections to move. Moves needed = components minus the most components
    that can be filled together; a section conflicting with two others is one move. One move: every option is marked
    (its conflicts as lines, a ▲ on each section to move), hover "CIVL303 T1A conflicts with CIVL315 101, so CIVL-Y3
    has no full slate. Try moving CIVL303 T1A or CIVL315 101." Two moves that split into two separate one-move
    problems: both are marked, hover "… This is one of 2 separate problems keeping CIVL-Y3 from a full slate; moving
    X or Y fixes it." Anything else (a crowded watch): nothing marked. Right-click "Don't suggest moving this" keeps a
    section in place (session only, every watch; hover "X is kept in place: suggestions won't ask to move it.").
    With the campus rule alone to blame, no time conflict is marked. The Access tab line follows the same suggestion:
    "No full slate · try moving X or Y", or "No full slate · 2 separate problems"; with nothing suggested it keeps the
    best partial ("best partial covers 5 of 6 · X or Y can't fit"). Mark all conflicts with no full slate adds the
    other conflicts with the plain hover "X conflicts with Y." (no claim that students can get around them). Code:
    `MoveSuggestions`, `ConflictMarks`.
    **Superseded 2026-11-27 (Greg: "tiles show what is, lines show what you could do"; item notes, "User axioms").**
    Tiles carry the facts (faded = stranded, ◆, ●); lines are the watch's **two best single moves** to a free time,
    the same two as the Access panel's "Moves that would help", ranked: brings back a full slate (fewest stranded
    after, then most slates), then most stranded sections freed, then most slates. No ▲ on sections to move, no
    stranded lines. With no full slate the roles are judged against the top move (following it uncovers nothing).
    Two separate one-move problems keep their two-problem hover. Mark all conflicts: every other conflict, "harmless"
    only when both sections are in some full slate. Code: `MoveRanking`, `ConflictMarks`.

**Carrying forward (Q6)**
34. A copied watch is the same watch (name, enabled, course set, tag/level rule) in the new semester, with its own
    identity. Courses and tags are shared across semesters, so its references stay valid.
35. A course "kept while not offered" is simply a course left in the course set; rule 3 flags it every time. Nothing
    extra is recorded (Q23).
36. Components live on courses, so they carry across semesters by themselves. But Copy Semester can copy sections without
    their section types; a copied course with two or more components would then have no section counted (rule 8). Copying
    must keep section types for such courses, or warn first (how: Phase 3). *Answered (Q32, Greg 2026-11-23): copy
    section types anyway for those courses, with one line before Copy saying so.*

**Checking inferred components**
37. Wherever an inferred component changes an answer, the user can see it: a watch's detail lists the components of each of its
    courses, marked inferred or confirmed, with a way to edit each course and to confirm all of the watch's inferred components at
    once. No banner, no setup step, no prompt outside the watch.
38. The app speaks up about an inferred component only when it looks doubtful, naming the course: a missing component (rule 10);
    and sections not counted (rule 8). Each goes away once that course's components are confirmed. (A prompt for courses
    with several section types but at most one inferred component was dropped, Q26.)

**Check all courses** (D16)
39. A course set may hold a single course; every rule above applies to it unchanged.
40. "Check all courses" analyses each offered, complete course of the semester view as its own course set, with no
    pins, and reports only courses with no slate or with stranded sections. Only courses with two or more components can
    have such findings. Courses with a missing component (rule 10) are listed separately and less prominently, since components
    inferred from earlier semesters can be out of date. It runs when the user asks; its results are never stored.
41. The section editor does **not** point out conflicts within a course on its own: it speaks only when a watch is
    affected, as Phase 1 says (D6; Q27).

### Decisions (confirmed by Greg at the Phase 2 lock, 2026-11-10)

| # | Decision | Rationale |
|---|---|---|
| D9 | **One section per component, and components belong to the course (answers Q2's main component, 2026-11-10).** Each course lists the section types students take one of each of; a slate takes one section of every component of every course (rule 16) | UBC models labs as typed sections of the lecture's course; UFV models them as separate courses and uses section type for delivery mode. Neither "per course" nor "per section type" is right for both. Per course, the app also knows when a component is missing, and the same type can be a component in one course and not in another |
| D10 | **Nothing the analyzer reports is stored.** Slates, roles, seats, flags, subsets and pins are recomputed from the view | No save-path change; nothing to go stale between users |
| D11 | **One view for saved and what-if (rule 28)** | The editor pointer, the panel and the Slot Browser can never disagree with each other |
| D12 | **Health and notices are about the whole course set; the grid picture follows the browsing choices** | An advisor's pins must not change what Alice is told about the watch's health |
| D13 | **Inferred components are never stored (2026-11-10).** Only the user's confirm or edit stores a course's components. No migration, no write at open | A write at open is a write the user didn't make, on a shared database, and fails read-only. A stored inference also goes stale: a first-time user with no sections yet would never get inferred components. Worked out every time, the inference is always current |
| D14 | **Delivery type is a separate, optional section field (2026-11-10).** User-defined list like section types; access ignores it; existing data is not moved, and there is no tool to move it | Greg's survey of about 20 institutions found section type, delivery type and a tag or two cover their uses. Moving data automatically would rewrite production sections on an inference. A small feature of its own that the analyzer doesn't depend on; it may ship earlier |
| D15 | **One section type per section (2026-11-10).** Several types per section was considered and set aside | It touches every reader of `SectionTypeId` (26 files: filters, list, export, import, Copy Semester, section code patterns tied to one type), and older versions would show sections with no type. Delivery type covers the main reason for wanting two |
| D16 | **Check all courses (Greg, 2026-11-10).** A built-in, on-demand check of each course on its own (rules 39–41), not stored watches | No setup, so it serves departments with no watches. Hundreds of one-course watches would clutter the panel, be copied with every semester and store rows for nothing |

### Open questions

| Q | Question | Recommendation |
|---|---|---|
| Q17 | **Campus. ANSWERED 2026-11-10: one campus per slate (recommendation adopted).** Should a slate be allowed to mix in-person sections at different campuses (an Abbotsford lecture with a Chilliwack lab)? Counting them inflates slates and seats with choices nobody takes | Don't mix campuses by default: a slate's in-person sections share one campus; online and campus-less sections fit any campus. Is that right at UFV, and do some students genuinely split campuses? (UBC has one campus, so it's unaffected. If it must be switchable per watch, that is a stored setting: `MinimumVersionToWrite` Yes) |
| Q18 | **The component-name list. PARTLY ANSWERED 2026-11-10: the proposed list, plus more names Greg will add from his survey later; this need not block the Phase 2 lock (the list is a detail of the inference, settled by Phase 5 at the latest).** Which section type names does the inference treat as components? | Matched ignoring case, as whole words or common short forms: Lecture/LEC, Laboratory/Lab/LAB, Tutorial/TUT, Discussion/DIS, Recitation/REC, Seminar/SEM, Studio/STU, Workshop/WKS, Practicum/PRA. Greg's survey may add others (Clinical? Activity?). A stand-alone seminar course just gets one component, which is harmless *8d (2026-11-21): the list now only pre-ticks the one-time question and stands in until it is answered (rule 4), so its exact names matter much less.* |
| Q19 | **Which essential sections to name. ANSWERED 2026-11-10: only those essential by timing (recommendation adopted).** Every single-section component is trivially essential | The health line names only sections *essential by timing*; only-sections are mentioned in the watch's detail, not the line. Newly-essential notices are for timing only |
| Q20 | **Seats with no capacities. ANSWERED 2026-11-10: no number, one quiet hint (recommendation adopted).** Neither UFV nor UBC has any set, so "seats unknown" would be all either ever shows | If any usable section lacks a capacity, show no seat number; say once, quietly, "Set section capacities to see how many students fit." Treating unknown as unlimited gives numbers that look real and aren't |
| Q21 | **How long notices live, and whose saves make them. ANSWERED 2026-11-10: session only, from any saves (recommendation adopted).** | Kept in memory for the session; cleared when dismissed or when no longer true. They come from any change this app sees (own saves, and other users' saves when the semester reloads). Not stored: the health line already shows the current state after a restart. Storing them would be new data (Yes) |
| Q22 | **Teal boxes when no single conflict is to blame. ANSWERED 2026-11-10: box every conflict involving a course that can't fit (recommendation adopted). SUPERSEDED 2026-11-26 by the fewest-moves marks (rule 33): it marked conflicts all over the grid when one was to blame. In this example CHEM 213 A is the one section to move.** Rule 33 boxes a conflict only if ignoring *that one conflict* would help. Example: each of PSYCH 101, CHEM 213 and GEOG 250 has one section. CHEM 213 A (Tue 10:00–11:20) conflicts with PSYCH 101 A (Tue 9:00–10:20) and with GEOG 250 A (Tue 10:30–11:50); PSYCH and GEOG don't conflict. There's no full slate. Ignore the CHEM–PSYCH conflict and CHEM–GEOG still blocks it; ignore CHEM–GEOG and CHEM–PSYCH still blocks it. So neither conflict counts as costly, and the grid would show **no boxes** while the watch is broken | Box every conflict that involves a course that can't fit (here both CHEM 213 conflicts). Hover: "CHEM 213 A conflicts with PSYCH 101 A and GEOG 250 A; fixing only one of these isn't enough." Alternative: for such a watch, box every overlap as today, including harmless ones |
| Q23 | **"Keep anyway" for not-offered courses. ANSWERED 2026-11-10: no mark (recommendation adopted).** Phase 1's Q6 mentioned a possible per-semester mark | No mark: leaving the course in the list *is* keeping it, and the flag is computed (rule 35). Phase 1's "one-time offer" to bring watches over needs remembering that it was declined; that is Phase 4's to settle |
| Q24 | **Tied components. ANSWERED 2026-11-10: no ties in the first version (recommendation adopted).** Is a particular lab ever tied to a particular lecture (MECH 463: lectures 101 and 102; are labs L1A/L1B open to both)? Same question for UFV's AB lectures and A# labs | Leave ties out of the first version: any section of a component goes with any section of another component. Add ties later if real data needs them |
| Q26 | **The "several types, one component" prompt (rule 38). ANSWERED 2026-11-10: dropped (recommendation adopted).** "BIO 105 has F2F and Online sections; they're counted as alternatives. Is that right?" catches a component name the list doesn't know, but at UFV it would come up for many courses | Drop it; rely on the components being visible in the watch's detail (rule 37). The other two prompts point at a real problem and stay |
| Q27 | **Editor pointer for conflicts within a course. ANSWERED 2026-11-10: no; the editor speaks only about watches (rule 41).** | — |
| Q28 | **"Taken together with" list on courses (left open 2026-11-10).** At UFV, lecture and lab are separate courses, so "Check all courses" can't see lecture–lab conflicts | Later: a course-level list (BIO 111LAB with BIO 111), inferred from codes and confirmed like components. Another stored course field (`MinimumVersionToWrite` Yes; best shipped with components) |

(Q25, untyped sections in a multi-component course, is settled by rule 8.)

### Check all courses (Greg, adopted 2026-11-10)
A course set may hold a single course: a slate for BMEG 230 alone is a lecture, a lab and a tutorial that don't conflict.
**"Check all courses"** is a one-click check in the Access Watch panel that treats every offered course in the
semester as its own course set and lists only the courses with a problem. Nothing to set up, nothing stored, works
read-only. See rules 39–41 and D16.

Story: Bob moves BMEG 230's only lecture to Tue 15:00, where lab L1A also meets. He clicks "Check all courses":
"BMEG 230: lab L1A conflicts with the only lecture, so no student can take it." Further down, less prominent: "BMEG 310
has no tutorial sections this term (inferred from earlier terms)."

**Gap, left open (Q28):** at UFV, lecture and lab are separate courses (BIO 111, BIO 111LAB), so checking each course
alone never sees a lecture–lab conflict; the check finds almost nothing there. A course-level **"taken together with"**
list, inferred from codes and confirmed like components, would close it. It would be another stored course field.

### Production and data safety (Phase 2)
- **Stored changes, all additive:** a components list on courses (D9, D13) and a delivery type on sections (D14). Both are
  new kinds of edit, so the release that ships them answers **Yes** to the `MinimumVersionToWrite` question. If they
  ship in one release, that is one Yes. Courses and sections already derive from `PersistedRecord`, so older versions
  keep both fields when they read and write. Code that rebuilds courses or sections (editors, Copy Semester, clones)
  must copy the new fields and call `WithExtensionDataFrom`; `SectionCloneTests` and the extension-data tests should
  cover them.
- **Nothing is written without the user:** no migration, no write at open, no inference stored (D13), no data moved
  (D14). The four shared-database rules are untouched: every new write is an ordinary edit through the existing save.
- **Copy Semester** must not strip section types from multi-component courses (rule 36).
- Two answers would add stored data if chosen: a per-watch campus switch (Q17) and stored notices (Q21); both
  recommendations avoid it. *(Revision 6e, 2026-11-20: the campus switch is chosen, as the Multi-campus box.)*

---

## Phase 3: UX Sketch (LOCKED 2026-11-23)

Screens, words and interactions. No code, tables or classes (Phases 4–5). Sketches are ASCII; sizes are
indicative. Decisions D17 onward are **proposed** until Greg locks the phase.

**How Phase 3 is being settled (Greg, 2026-11-10):** one screen per round, with a clickable HTML wireframe on mock
data (`designs/wireframes/`), rather than signing off the sections below as a batch. Each round settles only what it
shows; the sections below are ideas to try until a round confirms them.

### Wireframe rounds
| Round | Covers | Status |
|---|---|---|
| 1 | The Access tab's watch list, the filter-bar summary, popping tabs out (`access-panel-r1.html`) | **Settled 2026-11-10** |
| 2 | Opening a watch: what its line and detail say, and the grid picture (`access-panel-r2.html`; numbers computed from a mock semester by a miniature slate search) | Reviewed 2026-11-10; revision 2b built (folded detail, health-line hovers, "any 1 of 3 sections" wording, per-line marks, grey-out-or-keep toggle for other grid marks); 2b reviewed; 2c built (fewer hovers, help icon, other courses hidden while a watch is open). **Settled 2026-11-10** |
| 3 | Stepping through slates, pins, ticking a subset, stranded and yellow cautions, clickable names (`access-panel-r3.html`) | **Settled 2026-11-13** (after 3b revisions, points 1–8 below) |
| 4 | Saving a filter preset and watching it, at the filter bar (D25); ticking Watch on a tag (D26); picking several courses easily (`access-panel-r4.html`) | **Settled 2026-11-18** (after 4b revisions, points 1–7 below) |
| 5 | Finishing presets: rename and delete, shared presets, deleting a tag a preset uses, the Access watch column in Scheduling Environment → Tags, the open watch's eye (`access-panel-r5.html`) | **Settled 2026-11-18** (points 1–5 below) |
| 6 | Conflict marks (the "teal boxes", rule 33, Q16, Q22, D24) with a Today / Round 6 switch, and delivery type (D14): editor, card, filter, Scheduling Environment, Copy Semester (`access-panel-r6.html`) | Reviewed 2026-11-18 (points below); 6b built (Mark all conflicts); 6c built 2026-11-19 (which sections a watch uses; one-section wording); 6d built 2026-11-19 (why no full slate; missing component, agreed 2026-11-20); 6e built 2026-11-20 (Multi-campus box per watch, off by default); **6b–6e settled by Greg 2026-11-20** |
| 7 | The editor pointer (D6, D22, rule 32): the pointer, its Open, the open watch's what-if line, Apply turning it into a notice; 7b: the same lines during a meeting drag (`access-panel-r7.html`) | Built 2026-11-20; Greg answered the six questions the same day (below); 7b built and approved; **settled 2026-11-20** |
| 8 | Components in Courses (D23, rules 4-8, 36-38): the Components column, the Components group in Edit Course, Edit components from a watch, Copy Semester's rule 36 line (`access-panel-r8.html`) | Built 2026-11-20; Greg's first look the same day; 8b built (components, always listed, quick confirm); 8c (the column folds); 8d (section types say which are components; replaces inferred, Confirm and Confirm all); 8e (no Edit components in a watch); 8f (setup wizard; courses own their components; rule 8a), built 2026-11-23; 8g (D28: presets gone, watches only on tags; the untagged line), built 2026-11-23; 8f and 8g approved by Greg 2026-11-23 (wording to be fine-tuned by Greg); rule 36 (Q32) and import pre-fill (rule 8b) agreed the same day. **Settled 2026-11-23** |
| 9 | Check all courses (D16, rules 39-41): the results screen, a course's picture on the grid, before setup and setup answered No, Q28's line (`access-panel-r9.html`) | Built 2026-11-23; before-setup changed by Greg the same day (wizard first; read-only comment); campus rule, quiet missing components and out-of-date results kept as built. **Settled 2026-11-23** (Copy Semester's access-watch box went with D25: presets have no semester.) |

**Round 9 (built and settled 2026-11-23).** Greg's answers before building (2026-11-23): settle all four pieces
(the results screen, clicking a course to see it on the grid, what happens before setup, Q28); a component with no
sections this term goes in a quiet second list; rule 8a's sections are listed there too; the button stays in the
Access tab header. As built:
- *Results* open inside the Access tab like a watch's detail: "‹ All watches", "Check all courses · Fall 2027",
  **Check again**. Heading "2 courses need a look:", then one red ▲ line per problem, in a watch's detail wording: "BMEG
  230 can't be taken: its labs all conflict with its only lecture (101)."; "BIOL 340 L1 is stranded: it conflicts with
  BIOL 340 A, which every slate uses. No student taking BIOL 340 can use it." Nothing found: "No problems in 4 courses
  with more than one component."
- *Worth a look* (grey, below): "BMEG 230 has no Discussion sections this term, but Discussion is one of its
  components."; rule 8a's sentence; "BMEG 230 X01 has no section type, so it isn't counted." Each has **Open in
  Courses** (Edit Course for that course) or **Show** (selects the section). A course with a missing component is not
  also judged for slates (rule 40).
- *A problem line* opens that course as a one-course watch (rule 39): its picture on the grid, health line, flags,
  costly-conflict marks, pins and stepping; "‹ Check all courses" or ✕ Close goes back to the results. Its header says
  "BMEG 230 checked on its own: all its sections this term. Not a watch; nothing is saved." Never counted in the
  filter-bar summary or listed as a watch.
- *Out of date:* after any change the results stay, under "These results are from before the last change. Click Check
  again to update them."
- *Before setup* (Greg, 2026-11-23, replacing a first build that ran on the suggestion): clicking Check all courses
  opens the setup wizard first, as making a watch does; the check runs when it finishes, not if it's cancelled.
  Read-only: no check, one quiet comment (draft) "Access checks aren't set up for this database yet. Someone who can
  edit it needs to set them up before courses can be checked." *Setup answered No:* "Nothing to check: when access checks were set up, each course was said to take just one section." plus how to
  change it.
- *Foot:* "Checked each of the 4 courses with more than one component on its own (14 courses offered this term)." and
  always (Q28) "Labs set up as separate courses (such as BIOL 111 and BIOL 111LAB) are checked together only by a watch:
  tag both courses and watch the tag."
- *Settled by Greg (2026-11-23):* a course on its own follows the one-campus rule (BIOL 201 L3 at Chilliwack is
  reported stranded, its only lecture being at Abbotsford); missing components stay quiet although a watch calls them
  "No full slate" (6d); out of date keeps the old results. Wording as built, to be fine-tuned like rounds 5-8.

**Round 8, Greg's first look (2026-11-20).**
1. **"Part" becomes "component"** everywhere (done throughout; see the note under Terms).
2. **The column always lists components:** "Lecture" when confirmed, "Lecture (inferred)" while not. Replaces the
   first build's blank for inferred one-or-none and "Any one section" for confirmed one (below).
3. **A quick way to confirm inferences** without opening the editor for each, to reduce the noise fast.
4. **The heading's hover didn't show** (the mock drew it behind the flyout).

**Revision 8b (built 2026-11-20), awaiting review.**
- *Column:* confirmed, the list ("Lecture", "Lecture, Laboratory"); inferred, faint, "Lecture (inferred)". Confirmed
  with no box ticked still reads "Any one section"; inferred with nothing found (no section type on the
  component-name list, as with UFV's F2F) stays blank. The mock's data now infers each unconfirmed course from its
  section types (as rule 5 does); CHBE 201 is confirmed and CHEM 213 inferred, as in Greg's example.
- *Quick confirm:* **Confirm** beside each inferred row's components (hover: "Confirms these components as shown. They
  then stay as they are, even if this course gets new section types later."), and **Confirm all inferred (11)** under the
  list, which asks once in place: "Confirm the inferred components of 11 courses as shown? They then stay as they are,
  even if those courses get new section types later. No watch changes." [Confirm 11 courses] [Cancel]. Then "Confirmed
  the components of 11 courses." Confirming as shown changes no answer, so no notices. Read-only: disabled.
- *Hover:* fixed (the mock's tooltip now sits above flyouts).

**Revision 8c (Greg, 2026-11-20): the Components column folds.** An English department whose courses are all
"Lecture" shouldn't be cluttered by it. ◂ in the heading folds it to a narrow strip; ▸ opens it again. The choice is a
view setting remembered on the computer, never in the database. Until the user chooses, it starts folded when no course
has two or more components, and open otherwise. Confirm all inferred stays under the list while folded.

**Revision 8d (Greg, 2026-11-21): section types say which are components (D27).** Greg: much of 8b's explaining and
confirming goes away if each section type says whether it is a component. Considered: a hard gate (no watch until the
types are marked) breaks the watches existing users already have (today's conflict boxes) and puts a strange question
in front of someone who just wants to watch four courses; writing the inferred ticks into every database when the new
version opens it would change and save a database just by opening it (and a read-only open can't save). Chosen, the
middle way, asked once per database at the point of need:
- *The question,* at the top of Access until answered: "Which of your section types are components?" One box per
  section type with its number of sections, pre-ticked from the component-name list (Q18). "Students take one section of
  each component, such as one lecture and one lab. Types that only say how a section is taught (F2F, Online) aren't
  components. TermPoint has ticked the ones it inferred from their names." Ticks that differ from the inferred ones show
  round 7's lines before OK ("Access: Cohort 1 would have no full slate."). OK stores the answer; notices follow if it
  changes a watch ("Changing which section types are components means …"). "Asked once for this database. To change it
  later: Scheduling Environment → Section Type."
- *Making a watch first* (any eye) asks the same as a dialog: OK stores the answer and makes the watch; Cancel makes none.
  Existing watches keep working on the inferred answer until then.
- *Read-only:* no question (it can't be saved); a quiet line: "Access counts Lecture, Laboratory and Discussion as
  components, inferred from their names, until someone editing this database says which section types are components."
- *Scheduling Environment → Section Type* gains a **Component** column, saved when ticked (like the Tags eye). A change
  that affects watches asks in the row first, with the same lines: "Mark Online as a component?" [Mark it] [Cancel].
  Ticking there before the question is answered counts as answering it.
- *Courses:* no "(inferred)", Confirm or Confirm all. The column shows what counts ("Lecture", "Lecture, Laboratory",
  "Any one section"), plus a faint "(set for this course)" where a course doesn't follow its section types. Heading hover:
  "…the course's section types that are marked Component (Scheduling Environment → Section Type), unless set for this
  course." The column still folds (8c).
- *Edit Course* lists only the component types (and any the course already has that has since been unmarked). Ticks that
  match its section types store nothing ("Follows this course's section types."); anything else is stored for the course
  ("Set for this course, so changes to which section types are components won't affect it. From its section types it
  would be: Lecture, Laboratory."). Ticking back to match returns it to following them (Q33 moot). The F2F hint is gone.
- *Watch detail:* "components inferred" and "These are right" go. **8e (Greg, 2026-11-21):** so do its *Edit components*
  links (beside each course and on the missing-component and not-counted lines); components are now a department-level
  setting with rare per-course exceptions, made in Courses. The missing-component line reads "…Add one, or change BIOL
  201's components under Courses if it no longer has one." (Earlier drafts below that show the links are superseded.)
- *Data:* a stored Component answer per section type (absent = not set) and a stored list per course only where set. Both
  are new saved fields: the `MinimumVersionToWrite` answer for the feature stays Yes.

**Revision 8f (Greg, 2026-11-23; built the same day; approved by Greg 2026-11-23): a short setup wizard; courses own their components.** Greg, on
uptake: users shouldn't keep meeting "inferred" and "These are right". Supersedes 8d's single question and its
"courses follow their section types" / "set for this course".
- *When:* the first time someone makes a watch. Existing watches (today's conflict boxes) aren't blocked: the top of
  Access reads "Two quick questions to set up access checks", and the watches run on the suggestion until then.
  Read-only: never the wizard; 8d's quiet line.
- *Question 1 (Greg's wording, to polish in the mock):* "Do any of your courses require that students register in more than
  one section of the course (usually representing different components)? For example, students registering in CHEM 101
  might have to register in a lecture section, CHEM 101 A, and a lab section, CHEM 101 L1. … Some institutions instead
  have students register in parallel courses (CHEM 101 and CHEM 101Lab); this question is about parallel sections of
  the same course." **No, each needs one section:** stored (no component types); go on to the watch. Departments with
  separate lab courses answer No, rightly: both courses are in the watch.
- *Yes → question 2:* every section type, with likely ones pre-ticked from the name list; the user adjusts (MUSIC 390's
  Theory and Recital aren't on any list). Or **"I need to revise my section types first…"**, which ends the wizard with:
  TermPoint uses section types to tell a course's components apart; set them up under Scheduling Environment → Section
  Type and give them to the right sections, then make the watch. The same message when there are no section types.
- *Proceed → the course check:* **all courses** (a course not offered lately still needs its components; no "only
  multi-component" filter, which assumes TermPoint is right and could hide things), each pre-filled from every semester's
  sections, Edit on each row, one **These are right** saving them all. Courses with no sections start unticked.
- *Later:* Add Course starts unticked. Marking a section type Component, after Apply, invites the user to the course
  list, opened on the courses that have sections of that type with the box pre-ticked as a suggestion, and round 7's
  lines before saving; all courses a click away. Courses created by a section import (which arrive with sections) get
  the suggestion too: rule 8b (Greg, 2026-11-23).
- *The mismatch check (rule 8a)* replaces any need to show inference afterwards.
- *Goes:* "(inferred)", Confirm, Confirm all, "These are right" in a watch, "(set for this course)", "follows its section
  types". Kept from 8b–8e: "components", the column folding, no Edit components in a watch, the form's advisory, rule 36.
- *As built:* the course check is one table, every course, one box column per component type, plus each course's
  sections this term; round 7's lines under it. Picking No shows its lines before Finish. Before setup, Courses hides the
  Components column and the Component boxes are disabled. Unmarking a type always asks in the row when any course has it
  ("It comes off BMEG 230 and CHEM 201."): found while testing that a silent unmark rewrote courses' stored lists. The mock
  adds BIOL 305 (no sections) to show an unticked course.
- *Greg's review (2026-11-23):* wording he'll edit himself later. No section counts in question 2, and no round-7 lines
  in the wizard (question 1's No, the course check, the "which courses have it?" step): these are cross-semester,
  mostly once-for-all decisions, and this term's numbers would confuse. Notices after saving stay. Removed; the course
  check also lost its "N sections this term" column. Reported: course names very faint on a second open (not
  reproduced yet).

**Revision 8g (Greg, 2026-11-23; D28; built and approved the same day): filter presets go; a watch is a watched
tag.** Greg, after working through the mock as a user: two sources of watches (watched tags and watched presets) confused
him too, when he found a watched tag and a watched preset of that same tag. Too much to learn, and people who give up
lose something useful. Capability is traded for comprehensibility on purpose.
- *Today vs. with 8g.* Today (and in rounds 4–8f) Alice can watch a tag, or save a filter preset and watch that; both
  show in Access, and the same courses can be watched twice under two names. With 8g there is one way: Alice tags the
  sections (or the courses, whose tags go on their new sections) that her 3rd-year Chemistry students take, and clicks
  the tag's eye. Nothing else makes a watch.
- *Goes:* filter presets entirely (D25): the Presets button and popup, saving, renaming, updating and deleting presets,
  the eye on a preset, "Edit filters" in a watch, presets in the delete-tag confirmation, round 4's "set the filters,
  save, watch" setup. The filter bar stays as it is today.
- *Stays:* Watch on a tag (D26) in the Tags popup and Scheduling Environment → Tags; everything inside a watch
  (slates, marks, notices, the editor pointer, subsets, the Multi-campus box); all of round 8's components work (the
  wizard, courses own their components, rule 8a). A tag on a program's lecture sections must still catch missing labs:
  the course's components say it needs a Laboratory, and none carry the tag, so "CHEM 301's laboratory sections aren't
  in this watch" and no full slate (6d).
- *Untagged sections (Greg's approved wording):* when any section of a watched course doesn't carry the tag, the watch
  detail shows one very quiet line, "Some sections of these courses are not tagged". Never a list, so it can't mushroom
  when many sections are untagged on purpose (a cohort tag).
- *Making a watch* (the Access panel's add): opens the Tags popup with one line, draft wording: "A watch is a tag you
  watch. Tag the sections (or courses) students take together, then click the tag's eye." Tagging works as it does
  today; no new tagging helper (Greg).
- *Upgrade (Greg's answer):* each of today's course-list watches becomes a tag with the watch's name, put on its courses
  and their sections, and watched. Today's tag watches with more than one tag, or with levels, become a tag the same
  way, put on the sections they covered (Greg agreed, 2026-11-23). Stored data changes: `MinimumVersionToWrite` Yes (Phase 4 decides the details).
- *Lost:* other departments' courses (shared-schedule overlays) can't carry this database's tags, so a watch can't
  include them (the cost noted at Q36). Watches that read a filter (a campus, a delivery type, a level) are gone; a
  campus-specific cohort is a tag on that campus's sections.
- *Not checked yet:* whether adding a tag to a course puts it on the course's existing sections, or only on new ones.

**Round 8 as first built (2026-11-20).**
- **Components column** after Title in Courses: confirmed two or more, "Lecture, Laboratory"; confirmed one or none, "Any
  one section" (faint; not "One section", which round 2 found reads as a count); inferred two or more, "Lecture,
  Laboratory (inferred)" (faint); inferred one or none, blank (it changes nothing, rule 7). Heading hover: "The kinds of
  section a student takes one of each of, such as a lecture and a lab. Inferred from section types until you confirm
  them."
- **Edit Course** gains a Components group below Level: "Components (students take one section of each)", one box per section
  type with "3 this term" / "none this term" beside it, then "Inferred from this course's sections in every semester.
  Apply confirms them." (or "Confirmed."), "One box or none: students take one section, of any type.", "Section types
  that only say how a section is taught (F2F, Online) aren't components." With two or more ticked, in the attention colour:
  "Not counted with these components: BMEG 230 X01 (no section type)." Apply stores the list as confirmed even if
  unchanged (D13); Cancel stores nothing; no way back to inferred (Q33).
- **Round 7's advisory in the form:** a components change that would make a notice says so before Apply ("Access: Enviro
  Y2 would have no full slate."), without Open since the form is in a flyout. Apply's notices name the cause:
  "Changing BIOL 201's components means Cohort 3's sections fit together again."
- **Edit components** in an open watch (each course, the missing-component and not-counted lines) opens that course's form in
  Courses; closing Courses returns to the watch, still open.
- **Copy Semester (rule 36, Q32's recommended answer):** unticking "Include any section type assignments" shows "Section
  types are still copied for CHEM 201 and BMEG 230, which have more than one component (such as Lecture and Laboratory), so
  access watches can count their sections." (named up to three, else "12 courses").
- *Questions on the page:* the column's four looks; the group's place, counts and hints; Apply confirming unchanged
  components without a separate Confirm; the advisory without Open; rule 36's three options.

**Round 7 as built (2026-11-20), awaiting review.** The section editor in the mock now edits what access reads:
meeting rows (day, start; length as is; + Meeting and ✕), section type and campus.
- **The pointer:** an advisory box like the editor's conflict box, one line per watch, each "Access: …" (like the
  editor's "Room conflict: …" lines) plus **Open**. Only rule 31's kinds speak, compared on whole watches (no ticks or
  pins): "Access: Enviro Y2 would have no full slate." · one-section watch: "Access: Cohort 2's sections would no
  longer fit together." · "Access: every Enviro Y2 slate would use PSYCH 101 B." · "Access: every Enviro Y2 slate would
  mix campuses." · "Access: PSYCH 101 would leave Enviro Y2." · good news, plain colour: "…would have a full slate
  again." / "…would fit together again." A smaller drop in slates or seats says nothing. Worst first (lost, a course
  leaving, mixed campuses, depends on, good news); at most two lines, else the worst and "Access: and 2 more watches."
  with **Open Access**. Section names clickable, as in every Access message. It updates on every field change.
- **Place:** a switch on the page: with the editor's other advisories at the top (under Apply/Cancel, where the
  capacity and room/instructor conflict boxes are today) or under the meeting rows (the draft's place). To settle.
- **Open:** the Access tab comes forward with that watch open (its filters on the bar, round 4); the card stays open.
  Under the health line, a **what-if line**: "With your unsaved change to PSYCH 101 A:" then the line the watch would
  have, in the same words (same analysis, ticks and pins; rule 28). Shown for any change that alters the open watch's
  line, even one too small for the pointer. Grid, marks and list keep the saved schedule.
- **Apply** saves; each pointer line becomes a notice at the top of the watch list (round 1's box; Open, ✕), in round
  6's wording: "The conflict between PSYCH 101 A and CHEM 213 A means Cohort 2's sections no longer fit together. Open
  Cohort 2 for more detail." New wordings proposed: "…means every Enviro Y2 slate now uses PSYCH 101 B.", "…means Enviro
  Y2 has a full slate again.", "…means Cohort 2's sections fit together again.", "…means CHEM 213 is no longer in
  Enviro Y2." A newer notice for a watch replaces its older one. The filter-bar summary reads "8 watches · 2 notices".
  **Cancel** removes the pointer; nothing saved.
- *Questions on the page:* the wording ("Access:" + clause vs. the draft's "Affects access for Enviro Y2. See the
  Access panel."); the place; whether a newly stranded section should speak too; whether the grid should show the
  edited meeting as a ghost while the what-if line shows; the new notice wordings; whether a **meeting drag** in
  Schedule View (saves on drop, so it only ever makes a notice) should show the pointer's line in its message bar while
  the meeting is held over a spot.

**Round 7, Greg's answers (2026-11-20).**
1. **Wording agreed:** "Access:" plus one short clause per watch.
2. **Place: with the editor's other advisories,** under the top Apply/Cancel. The switch is gone.
3. **A newly stranded section speaks too** (pointer and notice). This adds a kind to rule 31.
4. **No ghost** of the edited meeting on the grid; the grid keeps the saved schedule.
5. **The new notice wordings agreed.**
6. **Meeting drag: try it** (built as 7b).

**Revision 7b (built 2026-11-20).**
- *Stranded* (proposed wording): "Access: PSYCH 101 A and STAT 104 A would be stranded in Enviro Y2."; notice "…means
  PSYCH 101 A and STAT 104 A are stranded in Enviro Y2. Open Enviro Y2 for more detail." Only while the watch still
  has a full slate (otherwise "no full slate" says it).
- *One line per watch,* its worst change (lost, a course leaving, mixed campuses, depends on, stranded, good news), in
  the pointer and in notices: a drop that both makes a "depends on" and strands a section said two things about one
  watch.
- *Meeting drag:* the mock gains 1.2.5's drag, cut down (any day, half-hour snapping, Alt for the group, Esc or a drop
  outside the grid cancels, refused while a card is open with 1.2.5's message). While the meeting is held over a spot,
  the pointer's lines show, recomputed when the snapped spot changes, without Open (a click would end the drag). A page
  switch tries two places: a **message bar floating over the top of the grid** (it must float: taking its own row,
  it pushed the grid down under the pointer the moment it appeared, found while testing the mock) or **under the time
  label by the pointer**. The drop saves at once and the lines become notices, as with Apply.
- **Greg chose the message bar (2026-11-20),** floating over the top of the grid; the switch is gone from the page.
- **Settled (Greg, 2026-11-20):** the stranded wording and one line per watch approved; round 7 closed.
- *Phase 5 note:* the drag's what-if runs the engine once per new snapped spot; it has to stay well inside a frame on
  a large semester, or run after a short pause.

**Round 6 as built (2026-11-18), awaiting review.**
- **Not teal:** today's "teal boxes" are a red glow on each conflicting section's line (`ProgramConflictGlowCenter`)
  plus a red line joining the two lines across tiles (`ProgramConflictBrush`). Round 6 keeps that look; user-facing
  words say "mark" and "conflict", never "box".
- **Marks follow rule 33** for every watch, tag watches included (since D25/D26 every watch is the same kind; the
  earlier "tag/level watches keep today's boxes" no longer applies). Shown for all watches when none is open, only
  the open watch's when one is. Computed on the saved schedule: ticks and pins don't change them.
- **Hovers** (one sentence per kind, merged per section; led by the watch's name when several speak): "PSYCH 101 C
  conflicts with CHEM 213 A, so PSYCH 101 C can't be part of any slate for Enviro Y2." · "PSYCH 101 A, C conflict with
  CHEM 213 A, so they can't be part of any slate for Enviro Y2." · "CHEM 213 A conflicts with PSYCH 101 A, B, C, so
  Enviro Y2 has no full slate." · Q22: "CHEM 213 A conflicts with GEOG 250 A, B and PSYCH 101 A, B, C, so Enviro Y2
  has no full slate. Fixing only one of these conflicts isn't enough." The line between tiles has the pair's hover.
  (The no-full-slate hovers here were replaced on 2026-11-26 by rule 33's fewest-moves hovers.)
  (Clarity design, 2026-11-27: the stranded hovers above and the "Because of this conflict" what-if marks were
  replaced. Marks follow each stranded section's reason, and hovers state facts with that reason: "Students in
  **CIVL-Y3** can't take CIVL315 L1M: it conflicts with CIVL332 T1A, CIVL332's only discussion." Wording and rules:
  release_state/1.2.5/access-analyzer/NOTES.md, "Clarity design".)
  (Direction 2026-11-27, not built: tiles show facts; the grid's lines show only the two best single moves, the same
  two as a ranked "Moves that would help:" list in the watch panel; the move ▲ goes. Greg's user axioms, the approved
  wording and the build notes: same NOTES.md, "User axioms, suggestions, tiles and lines".)
- **What's new** goes in the app's announcement banner (`AppAnnouncements`), once.
- **Delivery type:** optional "Delivery Type" box beside Campus in the section editor (hover: "How this section is
  taught. Delivery types are set under Scheduling Environment."); cards show "Lecture · Blended"; the filter bar's
  "Delivery Type" follows Section Type ("No delivery type" for none); Scheduling Environment gains "Delivery Types"
  after Section Type, and Section Type and Meeting Type get rewritten descriptions that say how the three differ;
  deleting one follows round 5's preset rule; Copy Semester gains "Include any delivery type assignments", ticked.
  Not drawn: an optional Import Sections column (new names added, as for Section Type) and an export column.
- *Questions on the page:* the marks against today's; the hover wording; tag watches too; the name (red, not teal);
  What's new and its place; Delivery Type beside Campus or in the top row; Meeting Type vs. Delivery Type.

**Round 6, Greg's review (2026-11-18).**
1. **Costly-only marks, plus a way to see them all.** A **Mark all conflicts** box in the Access panel, off by
   default; ticked, every conflict is marked as today, even ones students can route around. Why: removing them may still
   improve the schedule a little, and some may matter in ways TermPoint can't anticipate (the user may know more about
   those two sections). This revises D24 (no mark for harmless overlaps) into the default, not the only view.
   The box's hover (Greg, 2026-11-20): "Marks all conflicts, even those students can avoid by registering in different
   slates. Removing them can still improve access."
2. **Hover wording:** fine for now; Greg will adjust it later.
3. **Tag watches are the same as preset watches:** they get the same marks.
4. **Red, not teal.**
5. **What's new:** Greg asked what it is for. Answer: the existing upgrade banner (`AppAnnouncements`, once per
   version), so users used to every overlap glowing don't think marks went missing. **Kept** (Greg, 2026-11-18).
6. **Delivery Type beside Campus:** good.
7. **Meeting Type vs. Delivery Type:** clear with the new descriptions.

**Revision 6b (built 2026-11-18).** *Mark all conflicts* sits in an open watch's legend bar above the schedule (with
Step through slates), and at the foot of the watch list for when no watch is open: one setting, remembered on the
computer like other view settings, never in the database. **The health line ends with the watch's conflict count**
("· 7 conflicts"; every conflict between two components, as Mark all conflicts would mark; plain text, no hover; left out at 0;
Greg, 2026-11-18). Ticked, it
marks every conflict between two components of a watch (different courses, or a lecture and a lab of one course: 22 instead
of 2 in the mock's As planned; 30 instead of 12 after 6c-6d). The extra marks look the same; hover: "PSYCH 101 B conflicts with STAT 104 A. Other
sections still let students in Enviro Y2 get around this conflict." Box hover: "Also mark conflicts that students can get
around with other sections. Removing them may still improve the schedule." What's new now ends "To see every conflict as
before, tick Mark all conflicts in the Access tab."

**Revision 6c (built 2026-11-19, Greg's request).** *Which sections a watch uses.* Since a watch covers exactly the
sections its filter shows (rule 1 as D25 rewords it), a tag on chosen sections is a cohort watch. The detail's Courses
list replaces "Lecture + Lab" / "any 1 of 3 sections" with one phrase per component, the shortest that is exact: "all 4
sections" (every section of that component this semester; never affected by grid filters), "only A", "all but L2" (at most
two left out, and fewer than are in), "LEC1, LEC2" (up to three named), else "4 of 8 ▸", which opens a line under the
course: "Lab: LAB-B, LAB-C, LAB-E, LAB-F · not in this watch: LAB-A, …" (left-out ones faint). A course with components
labels each ("Lecture: only A · Lab: all but L2"), with "· components inferred" after while unconfirmed; a component with
nothing in the watch reads "none" in the attention colour, beside its flag. *One section per component:* when every component
of every course has exactly one section in the watch, there is one slate or none, so the health line reads "All 3
sections fit together" (with seats) or "CHEM 213 A conflicts with PSYCH 101 A" (more pairs: "· 1 more conflict",
hover lists them), with no slate count, best partial, conflict count, "Only sections" fact or Step through slates.
Mock: tag watches *Cohort 1* (some sections of four courses) and *Cohort 2* (one section each of three). Wording
proposed, for Greg.

**Revision 6d (built 2026-11-19, Greg's request): why there's no full slate.** The full set of explanations was
reviewed (health line, detail flags, grid hovers, notices, Check all courses); Greg asked for three gaps closed and a
mock of a fourth.
1. *A course that can't be taken even alone* is named from its own sections and left out before the best partial:
   "No full slate · BMEG 230's labs all conflict with its only lecture (101)" (one lab: "BMEG 230's only lab (L1)
   conflicts with its only lecture (101)"; else "no set of BMEG 230's lecture, lab sections fits together"). Grid hover: "BMEG 230 can't be
   taken: …". Before, it read "BMEG 230 can't fit", blaming the other courses.
2. *Campus (rule 15)*, applied in the mock: when a slate exists only if the campus rule is ignored, the line reads
   "No full slate · CHEM 213 A is at Chilliwack, but BIOL 201 A is at Abbotsford" (the only sections on the less
   common campus first); with no such sections, "the slates that fit in time mix campuses". No time conflict is marked
   then (none is to blame). Side effect: a Chilliwack section in an otherwise Abbotsford watch is always stranded
   (Enviro Y2 drops from 11 slates to 6). Revision 6e makes this the default of a per-watch Multi-campus box.
3. *More than one course left out:* one way: "CHEM 213 and GEOG 250 can't fit" (hover "Students can take all but
   CHEM 213 and GEOG 250."); either of single courses: "CHEM 101 or MATH 111 can't fit"; all but one of a group:
   "only one of CHEM 213, GEOG 250 and BIOL 201 fits"; otherwise "2 of A, B, C and D can't fit". The hover lists the
   ways. Before, any of these read "A or B can't fit".
4. *Mock: a missing component counts as no full slate.* Tag watch Cohort 3 has BIOL 201's lecture but no lab: "▲ No full
   slate · BIOL 201's labs aren't in this watch · the other sections fit together" (otherwise "· 6 slates without
   BIOL 201"; a component with no sections at all this term: "BIOL 201 has no labs this term"). Before, the line showed the
   slate count of the other courses and only the ▲ and the detail flag said anything. Fits rule 10's "never quietly
   made easier". **Agreed by Greg 2026-11-20.**

**Revision 6e (built 2026-11-20, Greg's request): a Multi-campus box per watch, off by default.** Greg first asked
for mixed-campus slates allowed and flagged, but that was noisy (most watches mixed campuses in the mock) and counted
slates most users don't want; a watch made by picking four courses should just work. So each watch gets a quiet
**Multi-campus** checkbox under its course list (light font), shown only when the watch's in-person sections are on
more than one campus (UBC never sees it). Hover: "Ticked: count slates whose in-person sections are on more than one
campus. Unticked: a slate keeps to one campus. Saved with the watch." Disabled read-only.
- *Off (default):* rule 15 as in 6d. A stranded section's reason ends "(Multi-campus is off)"; the no-full-slate
  hover says "A slate keeps its in-person sections at one campus. Tick Multi-campus, under the courses, to count
  slates across campuses."
- *Ticked:* slates may mix campuses. The analyzer also counts the slates that keep to one campus, and:
- *Some slates mix campuses:* a quiet count, "11 slates · 5 mix campuses" (hover "5 of 11 slates put in-person
  sections on more than one campus; the other 6 keep to one. Step through slates to see which."). While stepping,
  each such slate shows "mixes campuses" in yellow (hover names the campuses).
- *Every slate mixes campuses:* the watch gets the yellow ● (like "depends on") and the line says why, in yellow:
  "11 slates · every slate mixes campuses · CHEM 213 A is at Chilliwack, but BIOL 201 A is at Abbotsford" (the only
  sections on the less common campus first; hover "Every slate uses these sections, so a student taking every course
  has classes on more than one campus."; with no such sections, "no slate keeps to one campus"). One section per
  component: "All 3 sections fit together · CHEM 213 A is at Chilliwack, but BIOL 111 A and PSYCH 101 A are at Abbotsford".
- With the box ticked, campus never strands a section, blocks a slate or draws a conflict mark. Online and
  campus-less sections fit any campus either way.
- *Stored data:* the box is a field on the watch, so it rides with the watch's own stored record (already a
  `MinimumVersionToWrite` Yes; it must derive from `PersistedRecord`).
- **The box, its name, place and hover: agreed by Greg 2026-11-20.**
- *Notice (agreed by Greg 2026-11-20):* losing the last one-campus slate (box ticked) sends one: "Moving CHEM 213 A to Chilliwack means every Enviro Y2 slate now mixes campuses. Open Enviro Y2
  for more detail."

**Lost notice wording (Greg, 2026-11-19):** a Lost notice points at the conflict that caused it: "The conflict
between PSYCH 101 A and CHEM 213 A means Enviro Y2 has no full slate. Open Enviro Y2 for more detail." [Open].
For the causes that are not one new conflict (agreed by Greg 2026-11-20): several at once, "The conflicts between
CHEM 213 A and PSYCH 101 A and B mean…"; a section deleted, "Deleting PSYCH 101 C means…"; a section leaving the watch (tag removed, filter no longer matches), "PSYCH 101 C
leaving Enviro Y2 means…"; a section type change, "Changing BMEG 230 L1A's section type means…".

**Wording (Greg, 2026-11-19):** "conflicts", never "clashes"; components not yet confirmed are "inferred", never "guessed".
Throughout: user-facing text, this spec and the code.

**Round 1, settled by Greg (2026-11-10).** Judged at the level of the list, not the wording of each health line or
the opened watch (round 2).
1. At the default 250 px height, the list shows at a glance which watches need attention.
2. One line per watch, **wrapping to the tab's width** rather than being cut off. (Two-line rows dropped.)
3. Marks help. ▲ (needs a look) and ○ (fine) stay. The ● for "depends on one section" isn't intuitive; it stays as a
   placeholder. **Parked idea:** a "fragile" icon like the broken-glass packaging symbol, drawn as an AXAML path.
4. The notices box at the top of the list is the right weight.
5. The filter-bar summary ("6 watches · 1 notice") points to the tab well enough.
6. The pop-out icon on the tab strip pops out the tab in front; closing its window puts it back.

**Round 2, Greg's review (2026-11-10).** A good start. Points:
1. The detail is busy with everything shown: **open it folded**. But some facts now behind the fold must be
   brought forward (point 2).
2. The health line is useful; some of its statements need **hover help**. Above all, "up to 40 students" should
   say on hover what else those sections serve that the app knows of (other watches: "PSYCH 101 A's seats are also
   counted by First-year Science"), rather than leaving that to the fold. "Depends on PSYCH 101 B" also needs a
   hover: what it means and how the watch depends on it.
3. **Wording bug found:** the course list said "STAT 104 · One section" although STAT 104 has three sections. "One
   section" meant "students take any one section", but it reads as a count. Reword (e.g. "any 1 of 3 sections";
   for components "1 of 1 lecture + 1 of 3 labs").
4. Components and These are right: fine.
5. The legend is useful. **Marks must be per section, not per tile:** co-scheduled sections share a tile (PSYCH 101
   A with STAT 104 C), so fading, hatching and outlining apply to each section's line in a tile.
6. Outlining courses that can't fit (no full slate) is a good idea, subject to the same per-section rule.
7. **The grid picture must fit with the grid's other decorations** (subject colour fill and markers, semester
   borders, shared-schedule overlays in purple outline, flags, teal boxes). Its colours and formats can't fight them.
8. The tile hover giving the reason ("conflicts with CHEM 213 A, which every slate uses") is liked.

**Round 2b, Greg's review (2026-11-10).**
1. **Hovers: much less.** Too much detail is flashy, busy and irritating. One help icon covers the whole Access idea;
   users aren't told what a slate is every time. Hovers stay only where needed, one short sentence:
   "up to 60 students" → "Seats shared with First-year Science (PSYCH 101 and STAT 104)"; "depends on PSYCH 101 B" →
   what's wrong with the other sections ("PSYCH 101 A conflicts with CHEM 213 A; …"). No hover for "4 of 5 courses
   offered" or "without times": the detail below already says it.
2. **Keep subject colours and the grid's other marks** while a watch is open (no greying out).
3. **Question raised:** why show sections of courses not in the watch at all? 2c tries hiding them while a watch is
   open, with "Show other courses" in the legend to bring them back, faded.

**Round 3, Greg's review (2026-11-11).**
1. **Drop the "any 3 of these 5" line.** Users care about specific cases, which they reach by ticking courses.
2. **Right-click to pin is good.**
3. **The stepper goes in the grid's legend bar,** not the panel: *Step through slates*, then ‹ Slate i of N › with
   the slate's sections, and a **Clear** button back to the overview.
4. **Flag stranded sections** (sections no one taking the watch's courses can use), not only hatch them on the
   grid. 3b: "1 section stranded" in the health line, and a ▲ line in the detail with the reason ("PSYCH 101 C is
   stranded: it conflicts with CHEM 213 A, which every slate uses."). **Agreed:** the watch's list mark doesn't change
   for stranded sections alone, since one may be meant for other students.
5. **Yellow cautions from slate shares (Greg, 2026-11-11).** Nothing stranded doesn't mean balanced: CHEM 201 with 4
   lectures and 8 labs can have LAB-A in some slates but only with LEC1. The measure, in the graph picture (one group
   of vertices per course component, an edge between sections that don't conflict, a slate = a clique with one vertex per
   group): **c(v)** = the slates section v is in. Within a group every slate uses exactly one section, so the shares
   c(v) ÷ N add to 1 and the **fair share** is 1 ÷ (sections in the group). Compared with it:
   - 0 → **stranded** (▲, point 4); all of it → **depends on** (●, existing).
   - under ⅓ of fair share → **hard to reach** (yellow ◆): "CHEM 201 LAB-A fits only with LEC1: it conflicts with
     LEC2, LEC3 and LEC4." The reason is the other group where it fits with the fewest sections.
   - over 2× fair share, in a group of 3 or more → **carries a heavy load** (yellow ◆): "LEC1 carries a heavy load:
     LAB-A and LAB-B fit only with it", or, when no section leans on it alone, "…it is in far more slates than the
     other CHEM 201 labs, which conflict more."
   - Never for a single section (its share is always fair), a pinned group, or a section with no times (online
     sections fit anything; flagging them was noise in the mock).
   - Health line: "1 section hard to reach", "2 sections carry a heavy load"; one ◆ line each in the detail; ◆ on the
     section's grid line with the same text on hover. Like stranded sections, cautions don't change the list mark.
   - Shown in 3b (watch Chem Y2; last Semester changes option for heavy loads).
   - For Phases 4–5: shares need exact slate counts, but the search stops at 10,000. Exact per-section counts stay
     cheap because courses that don't interact multiply. Thresholds (⅓, 2×) to be tuned on UBC and UFV copies. The
     measure counts ways to build a slate, not students; a seat-based version could fold into the seats calculation
     if slate share proves not enough. The heavy-load fallback wording is vague and needs a better reason.
6. **Section names in Access messages are clickable (Greg, 2026-11-11).** In ▲ and ◆ lines, pin chips and the
   stepper's slate, a section name selects that section exactly as clicking it anywhere else does
   (`SectionStore.SetSelection`): highlighted on the grid and in Workload, and Section View scrolls to its card
   (`ListScrollAnchorBehavior.ScrollItemIntoView`, item 23). Selecting doesn't open the editor. Light touch: names look
   like the text around them; underline and hand cursor on hover only (dotted underline stays "hover for help").
   For Phases 4–5: the engine returns messages as pieces (text + section id), not finished strings, and one reusable
   view piece shows text with clickable names (Avalonia runs take no clicks: link-styled buttons inline). Read-only
   safe; nothing saved. Shown in 3b.
7. **No key to the marks in the grid's legend bar (Greg, 2026-11-11):** "every slate uses it", "hard to reach" and
   the rest made the reader hunt. The bar holds only the watch's name (and "3 of 5 courses"), Step through slates /
   the stepper, Show other courses and Close. Each mark explains itself on hover; the help article has the key.
8. **Pins must be hard to miss (Greg, 2026-11-12),** or users wonder where their slates went. 3b: the health line
   starts "1 section pinned"; a tinted banner at the top of the open watch says "Only slates with PSYCH 101 B are
   shown" with **Unpin all**; the legend bar carries the same pinned chips (✕ unpins one) and **Unpin all**, in the
   overview and while stepping; pinned sections are bold with a pin on the grid and in the stepper's slate. Pins get
   their own colour (indigo in the mock: purple is shared overlays, blue is selection); to settle with the theme.
   The legend bar wraps to a second row when it's full.

**Round 4, Greg's review (2026-11-13 and 2026-11-17/18). Settled 2026-11-18.**
1. **+ Add a watch has no flow of its own;** it opens Presets (below).
2. **"Presets" is the right word; it stays in the Filters group,** at least for now.
3. **The eye in the Tags popup reads fine as "watch this tag" (2026-11-17). Presets use the same eye,** not a Watch
   tick box (4b, built).
4. **No course count on preset rows (2026-11-17):** a preset can be any Filter Set (all lectures on one campus), so a
   count is beside the point and can mislead. The one sentence shown when watching starts keeps its count ("all 5 of
   these courses"), since that is how a pool reveals itself.
5. **The eye column in both Presets and Tags is headed "Access watch" (2026-11-17)**, on the popup's title row
   ("Presets" / "Tags") at the title's size and weight, in the watched eye's green, led by the green eye, with the superscript circled ? that
   opens the Access help page. Hover on the words (approved wording): "An access watch
   monitors a selection of courses for student access."
6. **+ Add a watch opening Presets is enough** for a department that never uses tags (2026-11-18).
7. **Opening a watch puts its filters on the bar, and changing a filter closes it:** natural (2026-11-18).

**Round 4 as settled:**

- **Presets** is the first button in the Filters group (bookmark icon). Its label names the preset the bar's filters
  match, or "Enviro Y2 (changed)" after a change; the popup then offers **Update Enviro Y2**. Clicking a preset's name
  applies it. **Save current filters as a preset** (name + Save) is at the bottom; with no filters it says to choose
  some first.
- Each preset row: name, **Watch** eye (as on tags), ⋯ (rename, delete: stubs). Watching
  shows once: "Watching Enviro Y2. TermPoint will check that students can take all 5 of these courses in one
  term. Open it". Clicking the eye again: "Stopped watching. The preset stays." Both popups head the eye column
  "Access watch" (point 5).
- **Tags popup:** an eye beside each tag watches it (D26), with the same one sentence. Tag-made watches never appear
  among presets.
- **Course popup:** a box at the top narrows the list as you type; pasting several codes ("biol201, CHEM-213; STAT
  104") ticks every one found and names any not found.
- **+ Add a watch** (Access tab) has **no flow of its own** (Greg, round 4 review: a watch is exactly a watched
  Filter Set, made and edited that way; a second way would confuse). It opens Presets with one line at the top: "A
  watch is a preset you watch. Set the filters on the bar (in Course you can paste course codes), save them here as
  a preset, then click its eye."
- **An open watch** shows its source ("Watching the preset Enviro Y2: Course: …" or "Watching the tag …"), **Edit
  filters** (presets only: leaves its filters on the bar and points to Update in Presets) and a **Watch** tick
  (untick = stop watching; the preset or tag stays). Edit / On / Delete are gone.
- **Opening a watch puts its Filter Set on the bar; closing it puts the user's own filters back.** Changing a filter
  while a watch is open closes the watch, and the bar reads "Enviro Y2 (changed)".

**Round 5 as settled (2026-11-18). Wording approved for building; Greg expects to fine-tune it once the feature runs.**
- **⋯ beside a preset:** *Rename…* and *Delete…*, both in the row. Rename: a box in the row, Enter saves, Esc
  cancels; names are unique ignoring case ("A preset already has that name.", also on Save); a watched preset's watch
  takes the new name (one thing). Delete asks in the row: "Delete Enviro Y2? It is an access watch, so TermPoint will
  stop checking it. Your filters on the bar stay as they are." Then "Deleted Enviro Y2. TermPoint no longer checks it."
- **Shared:** all presets live in the database; none are personal. A faint line at the bottom of Presets: "Presets
  are shared: everyone using this database sees them." Read-only: "Read-only: you can use presets, but not save or
  change them."; eyes and ⋯ disabled, applying still works.
- **Watching something with no sections this term:** "Watching Co-op. No sections show for it this term, so there is
  nothing to check yet." (D25: no "not offered").
- **Scheduling Environment → Tags** gains an *Access watch* column (eye, same heading as the popups), D26's second
  place.
- **Deleting a tag a preset names (rule proposed):** the preset drops the tag, unless that would widen it (it was the
  preset's only tag, or "all of the checked tags" is on); then the preset no longer means what it did and is deleted
  too. A watched tag stops being watched. Today's confirmation keeps its two lines and gains one per kind: "The preset
  Writing 100 (an access watch) depends on this tag, so it will be deleted too." / "The preset Science or writing will
  no longer include it." / "This tag is an access watch, so TermPoint will stop checking it."
- **Afterwards, only when a watch ended,** the Access tab says once (other computers on their next reload): "The tag
  Writing intensive was deleted, and with it the preset Writing 100, which was an access watch." / "…The tag was an
  access watch, so TermPoint no longer checks it."
- **The same rule for anything else a preset names** (instructor, room, campus, section type, meeting type): drop
  it, or delete the preset if dropping would widen it, said in that delete's confirmation. Courses and subjects can't
  be deleted while they have sections, so they seldom matter.
- **Open watch:** a green *Watching* eye replaces the Watch tick box; clicking it stops watching (the preset or tag
  stays).
- *Questions on the page:* Delete in the row or a dialog; shared only; the widen rule vs. always delete or always
  drop; the wording; the Watching eye.

**Round 5, Greg's review (2026-11-18). Settled.**
1. **Deleting a tag: keep it as built.** The tag's Delete confirmation advises on each preset (dropped from it, or
   deleted with it by the widen rule); nothing more is needed.
2. **Deleting a preset asks in the row,** not in a dialog: fine.
3. **All presets shared, none personal:** enough for now.
4. **The wording as built is approved for coding;** Greg will fine-tune it once the feature runs and he can
   judge it whole.
5. **The open watch's Watching eye** is clear enough as a stop-watching control.

**Keep the interfaces open for other departments' data (Greg, 2026-11-10).** Proper sharing with other departments
is coming: their courses will be filterable like the department's own, and the analyzer must handle that data. Not
built now, but nothing in Phases 4–5 may close the door. Concretely, for Data Design and Architecture:
- **The semester view takes sections from more than one source** (this database, plus shared schedules), each
  section saying where it came from. The engine, the conflict test and coverage never assume a section is local.
- **A course set may name courses this database doesn't hold** (another department's), identified by calendar code
  rather than only by a local course ID, so a watch can include them once their sections arrive.
- **Components and capacities may come from elsewhere** or be missing for outside courses; the "not set" and "no
  capacity" paths already cover that and must stay the default, not an error.
- **Outside sections are read-only:** browsing, pins and slates work with them; the editor pointer, notices and
  Check all courses speak about them but never offer to edit them.
- **Display:** the grid picture and "Show other courses" treat shared sections like any others; today's purple
  outline stays their mark.

*Superseded by D28 (2026-11-23, revision 8g): presets are gone and a watch is a watched tag. Kept as the record.*

**An access watch is a filter preset you choose to watch (D25, Greg, 2026-11-10).** Course-list watches and
tag watches were two things to learn, and both overlap with tags. The fix is one thing users already make all the time.
- **Filter Set:** the combination of choices active on the Schedule View's filter bar at once. Inside one choice it
  means "or" (Level 300 or 400); between choices "and" (Upper level *and* Vancouver).
- **Filter preset:** a Filter Set the user names and saves, kept near the filter bar, applied with one click. Useful
  on its own.
- **Watching:** the same place lets the user tick **Watch** on a preset. A watched preset *is* an access watch. Users
  create one thing, not two.

*Why it fits (code read 2026-11-10).* The bar has nine choices: Instructor, Room, Subject, Campus, Section type, Tag,
Meeting type, Level, Course. The Course choice lists every course, not only those offered this term. Tags already
offers "all / any of the checked tags"; Level is "any of these". Both kinds of watch that exist today translate
directly: a course-list watch is Course = those courses; a tag watch is Tags (all) + Level (any). UBC's two watches
("Prior Biomed Sequence", "Mech") convert with no meaning lost.

*What follows:*
- **Course set** (D2 term kept) = the courses of the sections the watched preset *shows* this semester: the result
  of the Filter Set, not what is ticked in it (Greg, 2026-11-10). Tag "BIOMED3" and Subject BIOMED + Level 3 show
  the same sections, so they make the same watch.
- **No "not offered" (Greg, 2026-11-10).** A course with no sections this term isn't in the result, so the watch
  can't know it's missing, and there is no exception for courses named in the Course choice. The only signal is
  the drop-out notice below, when a course leaves the result. This drops Phase 1's "copied watches flag courses not
  offered" and the "4 of 5 courses offered" wording (the round 2 wireframe still shows GEOG 250 as not offered).
- **Components checks run on the result too.** If BIOMED 310's labs don't carry BIOMED3, the watch has none; the
  message says "BIOMED 310's labs aren't in this watch", never "no labs offered", since they exist but don't match.
- **Slates use only the sections the preset shows,** so section-level picking comes free (Campus = Chilliwack keeps
  slates at Chilliwack).
- **What watching checks is said once, in one sentence, when the user ticks Watch:** "TermPoint will check that
  students can take all 5 of these courses in one term." A pool preset ("Upper level + Vancouver", 23 courses) reads
  absurdly there, so the user doesn't watch it. No "take all / choose from" setting (Q35 closed).
- **Drop-outs:** a course that leaves a tag-based preset (its last tagged section untagged) gets the before-and-after
  notice ("BIOL 310 left 300-level BIOL: no tagged sections"), so access never looks better silently.
- **No semester in a preset,** so a watch applies to whatever semester is open. Copying watches in Copy Semester and
  the "Bring them over" offer go away (most of Q6 and D21).
- **Opening a watch applies its preset to the grid** (what 2c's "hide other courses" reached for); "Show other
  courses" clears it. Closing the watch puts back the filter the user had. Detail for round 3.
- **Other departments' data:** when the bar learns to filter their courses (by calendar code), watches get them
  with no separate design.
- **Easy setup** becomes: pick courses in the Course choice (pasting codes should work), save, Watch (round 4).

*For later rounds:*
- **Shared or personal presets?** Watches must be shared, since everyone should see the same warnings. Simplest:
  all presets live in the database, shared by the department.
- **What a preset saves:** recommend the nine choices plus Tags all/any (today not saved; a preset would save it);
  not overlays or the Meetings toggle.
- **A tag or course a preset names is deleted:** the preset drops it and says so once.
- **Choices that mean little for a watch** (Instructor, Room, Meeting type): allowed; they just narrow the sections.

*Production (Phase 4):* a new stored thing (presets; readable columns to be agreed with Greg) and a lossless
translation of `ProgramWatches`. Older versions read and write `ProgramWatches`, so this is a `MinimumVersionToWrite`
**Yes**, and Phase 4 must decide between a one-time translation (older versions then open read-only) and writing
both. Rules 1–2 untouched: presets ride in the same database file and save path.

**Tags can be watched directly (D26, Greg, 2026-11-11).** Many departments declare a whole focus as one custom tag
("3rd yr CIVL") rather than Subject + Level. A single tag is already a one-choice Filter Set, so:
- **The Watch tick appears on a tag too:** in the Tags list where tags are managed, and in the Tags popup on the
  filter bar.
- **Ticking it quietly creates the one-choice preset behind it** (Tags = that tag); unticking removes it. Underneath
  there is still one kind of watch, so the analyzer, the Access panel and production are unchanged.
- **The watch's name is the tag's, read live:** renaming the tag renames the watch; deleting the tag ends the watch
  with one notice.
- **Tag-made presets do not appear in the presets list** (Greg: it might confuse). Their watch shows in the Access
  panel and on the tag only.

**Subsets (round 3 brief, Greg, 2026-11-11).** Many students don't take every course. In an open watch each course
has a tick box; unticking re-runs the whole analysis (line, slates, weight-bearing sections, seats, grid picture) on
the ticked courses, and the line says so ("3 of 5 courses"). Ticks are never saved: they reset when the watch closes,
so nothing new is stored and no one sees another user's ticks as the watch's state. To try in round 3, at risk of
over-complicating: one line answering "can a 3-course student find *some* 3?". Dropped after round 3.

*Locked items D25 reopens* (to be reworded at the start of Phase 4, not silently contradicted):
- Phase 1 **Q1** (only course-list watches analysed) → every enabled watch is analysed.
- Phase 1 **Q6** and Phase 3 **D21** (copying watches between semesters, flagging courses not offered) → gone.
- Phase 2 entity **Course set** ("the courses a course-list watch names") and **rule 2** ("only enabled course-list
  watches are analysed") → as defined above.
- Phase 3 **D18** (one box for course codes, tags under More options) → setup moves to the filter bar.
- Phase 2 **rule 1** (a course-list watch covers every section of its courses) → a watch covers exactly the sections
  that pass its preset's filter, whatever the filter is: a tag on chosen sections (a cohort), a campus, a delivery
  type (Greg confirmed 2026-11-19, with the cohort example: "Cohort 1" on the sections that cohort takes).
- Phase 2 **rule 3** ("offered" / "not offered") and the **Not offered** notice in **rule 31** → no "not offered";
  the drop-out notice above takes their place.
- Phase 2 **rules 34–35** (copied watches, courses kept while not offered) → gone; presets have no semester.
- Phase 2 **rule 33** → marks, not boxes; red, not teal; plus Mark all conflicts (round 6, 6b).
- Phase 2 **rule 15** and **Q17** (one campus per slate, no switch) → one campus by default, plus a per-watch
  Multi-campus box that allows and flags mixed slates (Greg 2026-11-20, revision 6e; a stored field on the watch).

### What exists today (read from the code, 2026-11-10)
- **Main window:** left column 440 px wide: Section View on top, **Workload View** (250 px, detachable) below;
  Schedule View on the right. Management screens (Courses, Copy Semester…) are flyouts from the top menu.
- **Watches** live in a popup off the **Access** group on the grid's filter bar. Its button reads "3 watches,
  2 conflicts". The popup lists watches (name, "Courses: 3", conflict pairs in teal), each with an on/off box, edit
  and delete, then "+ New Watch": a form with a "Tag/Level-based / Course-based" choice, "Tags (AND)" and
  "Levels (OR)" lists, a ticked list of every course, and an auto-generated name.
- **Room Browser** (in the section editor): a button, then a stepper "‹ 3 of 12 ›" with a tier label and Accept;
  each solution is drawn as green semi-transparent **ghost tiles** in a light overlay that steps instantly.
- **Section editor** already has one-line warning boxes (capacity, conflict): small text, attention colour.
- **Copy Semester:** "Copy section designations and: ☐ Include any section type assignments ☐ tags ☐ staff…".
- **Courses flyout:** columns Calendar Code, Title, Tags, Capacity, Active; Add / Edit / Delete; an edit form.

### Stories (today vs. with Phase 3)

**Alice sees access without looking for it.** *Today* her watches sit behind "3 watches, 2 conflicts" on the filter
bar; she has never opened it. *With the feature* the bottom-left panel has two tabs, **Workload** and **Access**.
Access shows one line per watch, in view while she works:
```
 Access — Fall 2027                    [+ Add a watch] [Check all courses]
 ● Enviro Y2       12 slates · up to 40 students · depends on PSYCH 101 A
 ▲ First-year Sci  No full slate · best partial covers 3 of 4 · CHEM 101 can't fit
 ○ Bio Y1          32 slates
```
The filter bar's Access group stays as a short summary that brings the tab forward: "3 watches · 1 needs a look".

**Alice moves PSYCH 101 A.** In the editor she sets Tue 10:00. One line appears under the meeting rows: "Affects
access for Enviro Y2. See the Access panel." She clicks it; the Access tab comes forward with Enviro Y2 open and,
above its saved health line, "With your unsaved change: no full slate. PSYCH 101 A would overlap CHEM 213 A, the only
CHEM 213 section." She picks another day. Nothing else in the editor changed.

**Bob checks Biomed Y2's inferred components.** He clicks Biomed Y2. The panel shows its detail and the grid takes on the watch's
picture. The detail says "BMEG 230: Lecture + Lab + Tutorial (inferred)", and so on. He clicks **These are right**;
the "(inferred)" marks go.

**Dana pages slates for a component-time student.** She opens Enviro Y2, unticks CHEM 213 and PSYCH 101, right-clicks
BIOL 201 B on the grid and picks **Pin in slates**, then clicks **Step through slates**: "Slate 1 of 4", drawn in the
Room Browser's ghost style; she pages with ‹ ›. Closing the watch clears it all. Nothing was saved, and it worked on
a read-only copy.

**Carla copies Fall into next Fall.** Copy Semester now has "☑ Include access watches". After the copy one message
names the watches with courses that aren't offered; the panel keeps flagging them until she deals with them.

**Bob checks all courses.** He clicks **Check all courses**: "BMEG 230: lab L1A conflicts with the only lecture, so no
student can take it." He clicks the line and the grid shows BMEG 230's picture.

### 1. The Access panel (D17)

**Where:** a second tab, **Access**, beside **Workload** in the bottom-left panel, detachable like Workload. That
slot is always on screen, so the health lines are seen without a click, which the popup never achieved. The panel can
be dragged taller, or detached for a large detail view. The filter-bar popup goes away (Q29).

**Filter-bar summary** (replaces "3 watches, 2 conflicts"): "No watches" · "3 watches" · "3 watches · 1 needs a
look" (attention colour) · "3 watches · 2 notices". Clicking brings the Access tab forward.

**The list (top level of the tab):**
```
 Access — Fall 2027                    [+ Add a watch] [Check all courses]
 ┌ Notices ───────────────────────────────────────────────────────────────┐
 │ Enviro Y2: students can no longer take all 5 courses. PSYCH 101 A now    │
 │ overlaps CHEM 213 A, the only CHEM 213 section. Move one of them, or     │
 │ open Enviro Y2 to see what's left.                        [Open] [✕]     │
 └────────────────────────────────────────────────────────────────────────┘
 ▲ Enviro Y2       No full slate · best partial covers 4 of 5 · CHEM 213 can't fit
 ● First-year Sci  12 slates · up to 40 students · depends on PSYCH 101 A
 ○ Bio Y1          32 slates · 4 of 5 courses offered
   300-level BIOL  Tags and levels: overlaps boxed on the grid
   Old Y2          Off                                              (greyed)
                        Set section capacities to see how many students fit.
```
- **One line per watch**, ▲ first, then by name: mark, name, health line (trimmed; full line on hover). On/off,
  edit and delete move into the detail.
- **Marks (Q30):** ▲ attention colour: no full slate, a course not offered, a component missing, or sections not counted.
  ● a section is essential by timing. ○ nothing to report. Colours from AppColors.
- **Health line** (Phase 1/2 rules; segments dropped when they don't apply):
  - "12 slates · up to 40 students · depends on PSYCH 101 A" (essential by timing only, Q19; two named, then
    "+2 more"). At the cap: "More than 10,000 slates".
  - "No full slate · best partial covers 3 of 4 · CHEM 101 can't fit" (tie: "CHEM 101 or MATH 111 can't fit").
  - "· 4 of 5 courses offered" when a course isn't offered or has a missing component. "· 2 sections without times" (Q3).
  - Seats only when every usable section has a capacity (Q20); otherwise one quiet footer hint for the whole panel.
  - Tag/level watch: "Tags and levels: overlaps boxed on the grid"; hover "Slates are counted only for watches that
    list courses." (Q1). Disabled: "Off", greyed.
- **Notices** (rule 31, Q21): a box at the top, newest first, each ending with a next step, with **Open** (that
  watch's detail) and ✕ (dismiss for this session). Restored notices are plain, not attention-coloured: "Bio Y1:
  students can take all 5 courses again." A notice that stops being true goes by itself. No popup or toast (Q31).
- **Empty state:** "No access watches for Fall 2027. An access watch lists courses students take together in one
  term; TermPoint then shows whether they still fit. [+ Add a watch]". If the same-named semester of the previous
  academic year had watches, also: "Fall 2026 had 3 access watches. [Bring them over]" (D21).
- **Read-only:** list, detail, picture, stepping and Check all courses work. Add, Edit, Delete, on/off, These are
  right, Edit components and Bring them over are disabled with the usual read-only hover (Q15).

### 2. Adding and editing a watch (D18)

Opens inside the tab in place of the list ("‹ Back" returns). No mode choice.
```
 ‹ Back          Add an access watch
 Courses
 ┌─────────────────────────────────────────────────────────────┐
 │ [BIOL 201 ✕] [CHEM 213 ✕] [GEOG 250 ✕] [PSYCH 101 ✕] gene_  │
 └─────────────────────────────────────────────────────────────┘
   BIOL 202  Genetics                     ← autocomplete while typing
 Type or paste course codes, e.g. "BIOL 201, CHEM 213".
 Not found: GEOG 999.                     (only when needed)
 GEOG 250 isn't offered in Fall 2027.     (only when needed; it stays in the list)

 Name  [BIOL 201, CHEM 213 + 2 more   ]   (filled in until you type one)
 With these courses: 12 slates · up to 40 students        (live preview)
 ▸ More options
 [Save]  [Cancel]
```
- **One box** for typing and pasting. Pasting splits on commas, semicolons, new lines and tabs, accepts "BIOL201" or
  "biol 201", matches calendar codes, and makes each match a chip; leftovers are listed once under "Not found:".
  Duplicates are dropped silently.
- **Autocomplete** matches code and title; Enter adds the top match. Inactive courses aren't suggested; a pasted one
  is added with "(inactive)" on its chip.
- **Name** follows the courses until the user types one. Editing keeps the existing name.
- **Live preview:** the health line for the courses in the box, on the saved semester.
- **More options ▸:** "Choose sections by tags and levels instead", today's lists relabelled "Sections with **all**
  of these tags" and "at **any** of these levels"; choosing it replaces the course box and says the watch won't get a
  slate count (Q1). Existing tag/level watches open with it expanded.
- **Save** needs at least one course (or tag/level). "Tag mode", "AND", "OR" and "program" appear nowhere.

### 3. A watch's detail (D19)

Clicking a line opens the watch inside the tab and turns on its **grid picture** (section 4). "‹ All watches" or
Escape closes both: what's on the grid always matches what's open in the panel.
```
 ‹ All watches    Enviro Y2                         [Edit] [☑ On] [Delete]
 No full slate · best partial covers 4 of 5 · CHEM 213 can't fit
 With your unsaved change: …                    (only while the editor has one)

 ⚠ GEOG 250 isn't offered in Fall 2027. Remove it from the watch, or leave it
   if a section is still to be added.                     [Remove from watch]
 ⚠ BMEG 230 has no lab sections in Fall 2027. Add one, or edit BMEG 230's
   components if it no longer has a lab.                       [Edit components]
 ⚠ BMEG 210 ab1 has no section type, so it isn't counted. [Edit components]

 Courses
 ☑ BIOL 201   Lecture + Lab (inferred)          [Edit components]
 ☑ CHEM 213   One section                       only section: CHEM 213 A
 ☑ PSYCH 101  One section
 ☐ STAT 104   One section                       (unticked: faded on the grid)
 ☐ GEOG 250   not offered
 [These are right]  saves the 1 inferred course as shown

 Pinned: [BIOL 201 B ✕]       right-click a section on the grid to pin it
 Slates with these choices: 4      [Step through slates]

 Seats: up to 40 students. PSYCH 101 A's seats are also counted by First-year Science.
 Assumes 2 sections without times fit anywhere: STAT 104 D, STAT 104 E.
 Slates keep in-person sections at one campus.   (only when sections span campuses)
```
- **Order:** health line; what-if line; flags (rule 38, not offered, missing component, not counted); courses; browsing
  (ticks, pins, stepping); the quieter facts (seats, shared seats, no times, campus).
- **Components per course** (rule 37): "Lecture + Lab (inferred)" with "(inferred)" in the faint colour; "One section" for
  a confirmed empty list or a course with nothing inferred. **Edit components** opens that course's components editor (section 6)
  and returns here.
- **These are right** shows only while some course in the watch is inferred; it stores each inferred course's components as
  shown, through the ordinary save. Hover: "Saves these components to the courses. Other watches with these courses use
  them too."
- **Ticks** choose the subset (D3, rule 17); all ticked on opening. The health line never changes with ticks or pins
  (D12); the "Slates with these choices" line does.
- **Pins** are chips; ✕ removes. Two conflicting pins: "BIOL 201 B and CHEM 213 A conflict, so no slate has both." A pin
  in an unticked course shows "(course not ticked)" and does nothing.
- Only-sections are named here, never in the health line (Q19).

### 4. The grid picture and stepping (D20)

**Picture** (on while a detail is open), for the ticked courses and pins:
- Sections outside the ticked courses fade, as the grid already fades non-matching sections.
- **Usable:** drawn normally.
- **Essential by timing:** a heavier outline in the access colour; hover "Every slate for Enviro Y2 uses PSYCH
  101 A. If it moves badly, students may be cut off." Only-sections get no mark.
- **Stranded:** dimmed; hover "Can't be part of any slate for Enviro Y2: it conflicts with CHEM 213 A, the only
  CHEM 213 section." (First reason, then "and N other reasons".)
- A one-line legend on the grid while the picture is on: "Enviro Y2: ▣ every slate uses it · ▢ can be used ·
  ░ can't be used · [✕]". The ✕ closes the detail too.

**Pinning:** while a detail is open, right-clicking a section tile (or one entry of a co-scheduled tile) adds **Pin
in slates** / **Unpin** to the existing menu. Otherwise the item isn't there.

**Stepping:** **Step through slates** swaps the picture for one slate at a time:
```
 ‹  Slate 1 of 4  ›                                  [Back to overview]
 BIOL 201 B, BIOL 201 L2, GEOG 250 A, STAT 104 C
```
- The stepper sits in the panel under the courses, laid out like the Room Browser's.
- The slate's sections get the **Room Browser's ghost look** over their tiles; other ticked-course sections fade.
  Steps are instant (ghost overlay, no grid reload).
- Order is stable: course order in the watch, then section code (Q34). Over the cap: "Slate 1 of more than 10,000".
- No slate: "No slate with these choices · CHEM 101 can't fit with the rest"; the stepper hides.
- A save keeps ticks and pins and goes back to slate 1.

**Teal boxes (rule 33, Q16, Q22).** Drawn only for costly conflicts, for every enabled course-list watch, whether or
not a detail is open. Tag/level watches keep today's boxes. No box for harmless overlaps (D24). Hover:
- "PSYCH 101 A conflicts with CHEM 213 A. Because of this conflict Enviro Y2 has no full slate."
- "PSYCH 101 B conflicts with CHEM 213 A, so PSYCH 101 B can't be part of any slate for Enviro Y2."
- "CHEM 213 A conflicts with PSYCH 101 A and GEOG 250 A; fixing only one of these isn't enough." (Q22; superseded
  2026-11-26 by rule 33's fewest-moves marks)
- One line per watch when several are involved.
- **What's new:** "Access watches now box only overlaps that cost students something: a section nobody in the watch
  can use, or no way to take every course. Other overlaps are no longer boxed."

### 5. The editor pointer (D6, D22)
- One line in the editor's existing warning style, **under the meeting rows**, only when the unsaved change would
  make a notice (rule 31's kinds) for an analysed watch. A smaller drop in slates or seats says nothing.
- "Affects access for Enviro Y2. See the Access panel." · "Affects access for Enviro Y2 and Bio Y1." · "Affects
  access for Enviro Y2 and 2 other watches." · good news: "Restores access for Enviro Y2."
- Clicking it brings the Access tab forward with that watch open and its what-if line showing.
- Save or Cancel removes it. It never blocks saving.

### 6. Courses flyout: components (D23)
*Superseded by round 8 (revision 8d) in the rounds above; kept as the first draft.*
- New column **Components** after Title: "Lecture, Lab"; inferred "Lecture, Lab (inferred)" in the faint colour; confirmed
  empty "One section". Nothing confirmed and nothing inferred shows blank (UFV's usual case), so the column is quiet
  where components don't apply. Header hover: "The kinds of section a student takes one of each of, such as a lecture and
  a lab. Inferred from section types until you confirm them."
- **Edit Course** gains one group below Level:
```
 Components (students take one section of each)
 ☑ Lecture  ☑ Laboratory  ☐ Discussion  ☐ Seminar  …     (every section type)
 Inferred from this course's sections. Applying confirms them.
 No boxes ticked: students take one section, of any type.
 Section types that only say how a section is taught (F2F, Online) aren't components.
```
- Ticks start from the confirmed list or the inferred one. Apply stores the list, even if unchanged; Cancel stores nothing
  (D13). No way back to "inferred" in the first version (Q33).

### 7. Copy Semester (D21; Q32)
- New box under "Copy section designations and:": **☑ Include access watches**, ticked by default. Copied in the
  same transaction as the sections; a watch whose name already exists in the target isn't copied again.
- **Rule 36:** when "Include any section type assignments" is unticked and some copied courses have two or more
  components, a line shows under it before Copy: "Section types are still copied for 12 courses with more than one component
  (such as Lecture and Lab), so access watches can count their sections."
- **After the copy**, only if a copied watch has courses with no sections in the target, one message:
  > Copied 3 access watches. Some of their courses have no sections in Fall 2027:
  > Enviro Y2: GEOG 250 · Bio Y1: BIO 111LAB.
  > Nothing is lost. In the Access panel, remove these courses from the watches, or leave them if sections are still
  > to be added. [OK]
- **Bring them over** (empty panel only) copies the previous year's same-named semester's watches, with the same
  message. Because it's never pushed, there's no offer to decline and nothing to remember (settles Q23's leftover).

### 8. Delivery type (only where the analyzer touches it)
- The analyzer never shows or uses it (rule 11). The components editor lists section types only, with the "how a section
  is taught" hint. The "isn't counted" flag names section type only. The rest is delivery type's own small spec.

### 9. Check all courses (D16, rules 39–41)
*Superseded by round 9 (`access-panel-r9.html`, above); kept as the first sketch.*
Opens inside the tab like a detail:
```
 ‹ All watches    Check all courses — Winter Term 1 2026-27     [Check again]
 2 courses can't be taken as scheduled:
 ▲ BMEG 230: lab L1A conflicts with the only lecture, so no student can take it.
 ▲ MECH 463: no lab fits with either lecture.
 Missing components (inferred from earlier terms):
   BMEG 310 has no tutorial sections this term.            [Edit components]
 Checked 228 courses on their own. Lectures and labs set up as separate
 courses are checked together only by an access watch.
```
- Clicking a course line shows that course's picture on the grid, as a one-course detail would.
- Results are a snapshot: after a save they show "Out of date · [Check again]" rather than rerunning.
- Nothing found: "No problems in 228 courses." No multi-component courses: "No course this term has more than one component,
  so there's nothing to check. Lectures and labs set up as separate courses are checked together by an access watch."

### Production and data safety (Phase 3)
- The UX stores nothing beyond Phases 1–2 (copied watches, course components, delivery type). Ticks, pins, stepping,
  notices and Check-all results are memory only; which tab is in front is a local app setting, not database data.
- Every write (watch add/edit/delete/on-off, These are right, Edit components, Bring them over, Copy) is an ordinary edit
  through the existing save: the four shared-database rules are untouched. Rule 4 is the one in play: the Copy
  message and every flag say what happened, that nothing is lost, and what to do next.
- Watch edits rebuild the watch and course edits rebuild the course: both must call `WithExtensionDataFrom`.
- Per-tile marks (essential, stranded, pins) must not use class-conditioned styles (CLAUDE.md gotcha; Phase 5).

### Decisions proposed (Phase 3, awaiting Greg)

| # | Decision | Rationale |
|---|---|---|
| D17 | **AGREED by Greg 2026-11-10: the Access panel is a tab beside Workload in the bottom-left panel. Each tab detaches on its own,** so Workload and Access can be open at once (Access in its own window, Workload left in the slot, or both out). The filter-bar Access group becomes a summary that brings it forward (Q29). The rest of Phase 3 is to be worked out one screen at a time with a clickable HTML wireframe on mock data, not signed off as a batch | Always on screen, so health is seen without a click; the popup is where users never look (Phase 1). Detaching reuses today's per-panel mechanism (`DetachSlot`); tabs are new |
| D18 | **One box for typing and pasting course codes,** chips, autocomplete on code and title, name filled in, live health preview, tags/levels under More options | Phase 1 Q7; a department without tags never sees them |
| D19 | **Opening a watch's detail turns on its grid picture; closing one closes both** | What's on the grid always matches what's open; no stray colouring left behind |
| D20 | **Picture first, then "Step through slates" with the Room Browser's stepper and ghost look;** pins via the grid's right-click menu, only while a detail is open | Phase 1 Q11/D7; reuses a look users know; nothing new on section cards |
| D21 | **Copy Semester copies watches (ticked by default); "Bring them over" lives only in the empty panel** | Q6; an offer that is never pushed needs no "declined" memory and no stored data |
| D22 | **The editor pointer appears only for changes that would make a notice;** clicking it opens the watch with its what-if line | D6; speak when it matters |
| D23 | **Components appear as a Courses column and an Edit Course group of section-type boxes;** Apply confirms | Rule 37; quiet where components don't apply |
| D24 | **No box for harmless overlaps** | A faint box on many tiles is clutter; the hover on real boxes says what they cost |
| D25 | **AGREED by Greg 2026-11-10: an access watch is a filter preset you choose to watch.** Users name and save Filter Sets (combinations of filter-bar choices) as presets near the filter bar; ticking Watch on one makes it an access watch. Replaces separate course-list and tag watches; supersedes Q35 and Q36 | One thing to learn, which users already make. Both existing watch kinds are already Filter Sets. Settles the pool problem (watching is the user's statement), section-level picking, semester carry-over and outside departments' courses in one move. Details under "An access watch is a filter preset you choose to watch" |
| D26 | **AGREED by Greg 2026-11-11: a custom tag can be watched directly,** by the same Watch tick, which quietly creates a one-choice preset behind it; named live from the tag; not listed among presets | Departments that declare their focus as one tag never have to meet presets; still one kind of watch underneath |
| D28 | **AGREED by Greg 2026-11-23 (revision 8g): filter presets go; the one way to make a watch is Watch on a tag.** Supersedes D25. On upgrade each course-list watch becomes a tag of its name on its courses and their sections. A quiet line in the watch detail says "Some sections of these courses are not tagged" | Two sources of watches confused even Greg; one concept is easier to learn. Loses filter-based watches and other departments' courses |
| D27 | **AGREED by Greg 2026-11-21, revised 2026-11-23 (round 8f): a setup wizard the first time a watch is made.** "Do students register in more than one section of a course?" No: done. Yes: mark the component section types (pre-ticked suggestion), then check every course's components (pre-filled suggestion), saved together. Each course stores its components; section types marked Component are the menu. A section of a component type its course doesn't list is named (rule 8a) | No standing "inferred" or per-course confirming; the user, not the inference, has the final say; existing watches keep working until setup |

### Open questions (Phase 3)

| Q | Question | Recommendation |
|---|---|---|
| Q29 | **Where the panel lives.** Tab beside Workload (bottom-left, 440 × 250 by default) vs. its own panel right of the grid vs. a bigger popup | Tab beside Workload (D17). Phase 5 risk: `DetachablePanel` may not do tabs today; fallback is a third panel stacked in the left column with a splitter. Is that slot big enough in your daily use? **Answered by Greg 2026-11-23: the slot is fine, and `DetachablePanel` can do tabs (no fallback needed)** |
| Q30 | **Marks.** ▲ / ● / ○; ● (essential by timing) may be too loud for "fine, but fragile" | ▲ attention, ● access colour, ○ faint. Or drop ● and let "depends on" in the line say it. **Answered by Greg 2026-11-23: as recommended (keep ▲ / ● / ○)** |
| Q31 | **Should a new notice do more than change the summary and the tab?** (e.g. an app notification, mainly for other users' saves arriving on reload) | No: the pointer already warned before one's own save, and interrupting for others' saves is what D4 avoids. Revisit if testers miss notices. **Answered by Greg 2026-11-23: as recommended (No)** |
| Q32 | **Rule 36 in Copy Semester.** Copy section types anyway for multi-component courses (line shown before Copy), warn and let the user choose, or tick-and-lock the box | Copy anyway with the line: unticking section types means "don't carry these labels", not "break access". **Answered: Greg agreed 2026-11-23** |
| Q33 | **Un-confirming components. MOOT after 8d (2026-11-21):** ticking a course's boxes back to what its section types give returns it to following them. Can a confirmed course go back to inferred? | Not in the first version; editing the boxes covers real cases |
| Q35 | **Reopens Q1 (Greg, 2026-11-10): analyse tag/level watches too?** Tags pick sections and the courses follow, but a pool ("300-level BIOL") would read "No full slate" forever, and untagging a course's last section drops it silently | **Superseded by D25 (2026-11-10).** Every watched preset is analysed; watching is the user's statement that students take all its courses, said in one sentence when Watch is ticked; drop-outs get a before-and-after notice |
| Q36 | **One concept, not two? (Greg, 2026-11-10).** Is the split between course-list and tag watches helping? First proposal: an access watch is a tag you choose to watch (course tags as course lists) | **Superseded by D25 (2026-11-10):** a watch is a filter preset you choose to watch. Keeps the tag idea's gains (one idea, no semester copying, section-level picking) without its costs (outside courses can't carry this database's tags; on/off living on a tag) |
| Q34 | **Stepping order.** Stable (course, then section code) or by usefulness (fewest days, earliest finish)? | Stable first; preference ordering belongs with Q14. **Answered by Greg 2026-11-23: stable, by course then section code** |

---

## Phase 4: Data design (LOCKED 2026-11-23)

*Written from Phases 1–3 as locked (D28: a watch is a watched tag; 8f: the setup wizard, courses own their components;
6e: the Multi-campus box) and from the code (read 2026-11-23). Supersedes the stored-data notes in earlier phases where
they differ (presets, copied watch rows, per-semester watches).*

### Stories (today vs. with Phase 4)

**Alice upgrades.** Today Alice's database has two watches in Fall 2026: "CIVL Y3 T1" (the tag CIVL Y3 T1) and
"MATH111, MATH152" (two courses). With 1.2.5, the first time anyone opens the database the app turns them into tags in
the same step that upgrades the file's format (the existing open-time migration, with its backup first): CIVL Y3 T1 is
simply marked watched; a new tag "MATH111, MATH152" goes on both courses and on their Fall 2026 sections, and is
watched. The old watch rows go. Alice sees the same two watches, by the same names, covering the same sections.

**Bob opens read-only first.** Bob, read-only, opens the database before any 1.2.5 writer has saved. His private
snapshot gets the same conversion (it is a copy; nothing reaches the shared file), so he sees the same two watches.
When Alice later saves, the shared file holds the converted data and Bob's next refresh needs no conversion.

**Carol on 1.2.4.** Once Alice's 1.2.5 has saved, the database is stamped 1.2.5 and Carol's 1.2.4 opens it read-only
(today's mechanism, with its "update from the Store" banner). She can never write old-style watches into a converted
database.

**Dana sets up access checks.** Dana answers the wizard's Yes, marks Lecture and Laboratory as components, and clicks
These are right. One save stores: the "set up" mark, Component on the two section types, and a components list on every
course. Nothing else is written, before or after.

### What is stored (all additive, all in existing tables)

| Where | Field (JSON in `data`) | Meaning | Absent / default |
|---|---|---|---|
| `SchedulingEnvironmentValues`, type `tag` | `isAccessWatch` (bool) | The tag is watched: an access watch named by the tag, read live (D26, D28) | Not watched |
| same | `watchMultiCampus` (bool) | The watch's Multi-campus box (6e) | Off |
| `SchedulingEnvironmentValues`, type `sectionType` | `isComponent` (bool) | Rule 4: this section type is a component type | Not a component |
| `Courses` | `componentTypeIds` (list of section-type IDs, or null) | Rule 5: the course's components; empty = one section of any type | null = never set: the analyzer uses the suggestion (before setup, or a course made by a path that didn't set it) |
| `Sections` | `deliveryTypeId` (ID or null) | D14; its own small spec | No delivery type |
| `SchedulingEnvironmentValues`, new type `deliveryType` | (name, sort order, as other types) | D14's user-defined list | — |
| `AppConfiguration` | key `AccessChecksSetUp`, value `1` | The wizard was finished (either answer). Before it: the suggestion, and Access invites the setup (rule 6) | Not set up |

- **No new table, so no readable-column question** (the tables keep their readable `type`/`name`, `calendar_code`,
  `section_code` columns). `AppConfiguration` is already a readable key/value table.
- **Why on the tag, not a watch table:** the watch's name is the tag's (renaming renames it), deleting the tag ends the
  watch with nothing left dangling, and there is nothing to keep in step. The cost is two tag-only fields on the shared
  `SchedulingEnvironmentValue` class, as `SectionCodeAbbreviation` already is campus-only. They are written only when
  true, so other types' rows don't grow.
- **Read-time tolerance:** a `componentTypeIds` entry whose section type is deleted or no longer a component is ignored.
  Unmarking a type rewrites the affected courses in the same save (the mock's "It comes off BMEG 230 and CHEM 201"), so
  the stored lists say what the user was told.
- **Never stored** (unchanged from earlier phases): slates, roles, seats, notices, Check-all results, subsets, pins, the
  suggestion. Local view settings (Components column folded, front tab) go in the computer's app settings.

### The upgrade of today's watches (D28)

A step in `DatabaseContext.Migrate` (schema version 1 → 2), inside its transaction, after its pre-migration backup.
It runs wherever that migration runs: a writer's working copy (reaching the shared file with the next ordinary save,
as the `MinimumVersionToWrite` stamp does) and a reader's private snapshot (never written back).

For each `ProgramWatches` row:
1. **One tag, no levels:** mark that tag watched (if the watch is enabled). No new tag, no section writes.
2. **A course list:** a new tag named as the watch, added (never replacing) to each course's `TagIds` (so new sections
   get it) and to the `TagIds` of those courses' sections in the watch's semester (Q38). Watched if enabled.
3. **Several tags, or levels:** a new tag named as the watch, added to the sections the watch covered in its semester
   (today's rule: all the tags, any level). Not on courses. Watched if enabled.
4. **Same name in several semesters:** one tag; each row tags its own semester's sections; watched if any row is enabled.
5. **New tag IDs are the old watch IDs** (for rows of the same name, the first by semester order), so every copy that
   converts gives the same result.
6. **Name clash** with an existing tag of another meaning: Q37. **Disabled watches:** Q39.
7. **The rows are deleted** in the same transaction. Kept rows would be dead data, and today's semester delete refuses
   while a semester has watch rows ("still contains 2 access watches"), naming watches the user can no longer find. The pre-migration backup holds them.
8. Multi-campus is off for every converted watch (today's behaviour is pairwise, campus-blind; one campus is the new
   default, 6e).

### Copy Semester (gap found while writing this phase)
Watches now live on sections' tags, and Copy Semester copies tags only when "Include all tags" is ticked. Unticked, the
new semester's sections carry no watched tag, so every watch is empty there: Phase 1's "rebuilt by hand every term"
problem, back in a new form. Q40.

### Production and data safety (Phase 4)
- **`MinimumVersionToWrite`: Yes** (watched tags, Multi-campus, components, the set-up mark, delivery type; and the
  conversion itself). Set `ThisReleaseRequires`/`ThisReleaseReason` for the release that ships it, and make the Store
  submission mandatory. Reason wording for Greg at release time.
- **Four rules.** (1) The conversion and every new field reach the shared file only through the existing checked copy
  and atomic rename. (2) Only a session holding the lock, with the file as last seen, ever saves them; a reader converts
  only its own snapshot. (3) No one's unsaved work is involved: the conversion runs at open, before any edit, after the
  backup. (4) The upgrade asks nothing; the What's-new banner says in one line that watches are now watched tags
  (wording for Greg).
- **Must fix with it (Phase 5):** `ReinitializeConnection` (snapshot refresh, D' replaced) skips `Migrate`, so a reader
  refreshing onto a file a 1.2.4 writer saved would see unconverted rows and no watches. Every path that opens a fresh
  copy must run the conversion when the schema version is below 2.
- **Edge accepted:** versions before 1.2.3 ignore the stamp and could still add old watch rows to a converted file; the
  new version never reads them. (Store installs auto-update; very old installs are unlikely.)
- **Persisted-record rules:** code that rebuilds a course (`CourseListViewModel`'s copy, Edit Course), a tag or section
  type (Scheduling Environment editor) or a section must copy the new fields and call `WithExtensionDataFrom`; extend
  `SectionCloneTests` and the extension-data tests to the new fields.
- **Rewrites of many rows,** all user-started and all ordinary saves: the wizard's These are right (every course),
  unmarking a component type (affected courses), and the conversion (affected sections). Phase 5 checks their save time
  on a large database (UBC).
- **WASM demo:** demo repositories build their sample watches as watched tags directly; no conversion there.
- **Existing hazard noted, not changed:** Edit Course's "apply tags to all sections" overwrites every section's tags in
  every semester, so it would strip cohort tags (watches) from sections. It predates this feature; Phase 3 kept tagging
  as it is. Worth a line in Phase 5's risk list.

### Questions (Phase 4)
*Greg, 2026-11-23: Q37–Q40 answered as recommended. Q40's line before Copy is draft wording, still to approve.*


| Q | Question | Recommendation |
|---|---|---|
| Q37 | **A converted watch's name is already a tag** with a different meaning (watch "Civil" on tags CIVL Y3 + CIVL Y4, and a tag "Civil" exists) | Don't reuse it: name the new tag "Civil (watch)" (then "(watch 2)"…). Reusing would add sections to someone else's tag and change what it filters. A single-tag watch of the same name is case 1, so no clash arises there |
| Q38 | **Which semesters' sections** a course-list watch's new tag goes on | Its own semester only, plus the courses (for new sections). That is exactly what the watch covered; later semesters had no watch before, so nothing is lost. Tagging every semester would rewrite past terms and guess at future ones |
| Q39 | **Disabled watches** (3 of the 6 in your test databases) | Convert them too, as unwatched tags (single-tag ones: nothing to do), so nothing the user made disappears; they can delete the tag. Alternative: drop them (the backup holds them) |
| Q40 | **Copy Semester and watched tags** (above) | Like rule 36: copy watched tags even when "Include all tags" is unticked, with one line before Copy ("Watched tags are still copied, so access watches carry over"). Wording for Greg |

---

## Phase 5: Architecture (LOCKED 2026-11-23)

*From Phases 1–4 as locked and the code as read on 2026-11-23. Names are working names; Phase 6 may adjust them.*

### Stories (today vs. with Phase 5)

**Alice drags PSYCH 101 A onto CHEM 213 A.** Today the grid scans only the sections on screen, pair by pair, after the
save. With Phase 5, while she drags, the drag asks the engine one what-if question (the semester with that one meeting
moved) and the message bar says "Access: Enviro Y2 would have no full slate." She drops anyway; the save reloads the
section store, the engine reruns every watch on the saved semester, compares with the run before, and the Access tab
gets one Lost notice. The editor, the drag, the panel and the marks all asked the same engine, so they agree.

**Bob saves on another computer.** Alice's reader refresh brings Bob's change in. The same reload path reruns the
analysis and compares, so Alice gets Bob's notice too (Q21: notices from any saves the app sees).

### Layers

| Layer | What | Where (proposed) | Depends on |
|---|---|---|---|
| **1. Data** | Phase 4's fields; the migration step; a way to read and write the set-up mark; one query for the suggestion | `Models/`, `Data/DatabaseContext.Migrate`, repositories | SQLite |
| **2. Engine** (D8) | Pure, UI-free, no database: the conflict test, coverage, components, slates, roles, best partial, costly conflicts, seats, notices, Check all courses | `Services/Access/` | Models only, so it builds for WASM |
| **3. Session state** | `AccessState`: the current analyses of every watch for the loaded semester(s), the session's notices, invalidation | `Services/Access/AccessState.cs` (singleton) | Engine, `SectionStore`, `SemesterContext`, repositories |
| **4. UI** | The Access tab (list, detail, Check all courses), the setup wizard, the grid marks and picture, stepping, the editor pointer, the drag line, the eye on tags, Courses' components, Copy Semester, import | ViewModels + views | Session state and engine; never computes access itself |

### Layer 2: the engine (`Services/Access/`)

All static or immutable, unit-testable on plain lists, like `RoomConflictService` today.

- **`SectionOverlap.Conflicts(a, b)`** (rule 13): moved out of `ProgramConflictService.FindOverlappingMeetings`, plus a
  meeting-level variant that returns the overlapping meeting pairs for drawing marks. The one conflict test; the Slot
  Browser will call it too.
- **`AccessInputs`** (the semester view, rules 28–30): the semester's saved sections with a **`Proposal`** laid over
  them (sections replaced, added, removed), plus lookups the engine needs (courses with their components, which
  section types are component types, campuses, whether setup is done, the suggestion). Built once per question; an
  empty proposal is the saved state, so there is no second code path (D11).
- **`AccessWatch`**: tag ID, name (read live from the tag), Multi-campus. Coverage (rule 1, D28): the view's sections
  that carry the tag.
- **`Components.Resolve(course, inputs)`** (rules 4–10, 8a): the course's components (stored list, or the suggestion
  when null), and per component its candidate sections; plus the findings: missing components, sections not counted
  (no type), sections of a component type the course doesn't list. The **suggestion** is computed from one query (the
  distinct course and section type pairs over every semester) cached by `AccessState` and refreshed on save.
- **`SlateSearch`** (rules 16–23, 15/6e): one section per component of each chosen course, smallest group first,
  pruning conflicts and (Multi-campus off) campus mixes. Entry points: count up to the cap; first slate with a section
  fixed (usable); any slate without a section (essential); best partial over subsets; step through slates in the
  stable order (Q34); pins narrow a group to one candidate.
- **`Analysis`** (immutable result of `Analyze(inputs, watch, subset, pins)`): health, slate count, roles per section,
  best partial and left-out courses, costly conflicts (rule 33 and Q22) and all conflicts (Mark all conflicts),
  campus-mix counts (6e), untagged-sections flag (8g), findings. Never stored (D10).
- **`Notices.Compare(before, after)`** (rule 31): Lost, Component missing, Newly essential by timing, Restored, every
  slate mixes campuses (6e). The pointer's lines (7b) are the same comparison on a what-if.
- **`CheckAllCourses.Run(inputs)`** (rules 39–41, round 9): each offered, complete course alone.
- **`Seats`** (rules 24–27): see Q42.

### Layer 3: session state (`AccessState`)

- **Owns** the analyses for the loaded semester(s) and the session's notices (memory only, Q21), and raises `Changed`.
- **Recomputes** on `SectionStore.SectionsChanged` (own saves, reader refreshes, reloads after other users' saves), on
  semester change, and when a watched tag, a component type or a course's components change. Not on filter changes:
  the analysis is the whole semester (rule 29). After a recompute caused by a save or reload it runs
  `Notices.Compare` against the previous analyses; after a semester change it doesn't (that is not a change to the
  schedule).
- **What-if:** `WhatIf(proposal)` returns the pointer lines for a proposal without touching the saved analyses. The
  section editor gets it through the same hook as its live room and instructor check (`editVm.CheckConflicts` in
  `SectionListViewModel`); the meeting drag calls it on each new drop target.
- **Replaces** the grid's `ProgramConflictService.DetectConflicts` call: the grid asks `AccessState` for the marks of
  the loaded semester(s) and draws those on visible tiles (Q41). `ProgramConflictService`, `ProgramWatch`'s repository,
  `WatchCreationViewModel` and the popup's VM go once the migration step exists (the class stays only as the shape
  the migration reads, or the migration reads the JSON directly).

### Layer 4: UI (one line each; the screens are Phase 3's)

- **Access tab** beside Workload, each detachable on its own (D17). `DetachablePanel` has no tabs today: a small tab
  strip in the bottom-left slot hosting two `DetachablePanel`s, each still using today's detach mechanism.
- **Setup wizard:** one VM; These are right writes the set-up mark, the section types' Component flags and every
  course's components in **one transaction** through the ordinary repositories (as Copy Semester does).
- **Eye on tags** (Tags popup, Scheduling Environment → Tags): a tag update. Read-only: disabled, as in the mock.
- **Grid:** marks from `AccessState`; the open watch's picture and stepping use the Room Browser's ghost-tile look.
  Per-tile marks are set directly, never class-conditioned styles (CLAUDE.md).
- **Courses:** the Components column and Edit Course's group; Copy Semester's rule 36 and Q40 lines; import's rule 8b.

### Saving and the four rules

New writes, all ordinary edits through the existing save: the eye (one tag row), Multi-campus (one tag row), the
wizard (one transaction), unmarking a component type (the type and the affected courses, one transaction), Edit
Course, import's pre-fill (inside the import's own transaction). **No section is written by any new UI**, so the
`OpenCardMessages.WhyRefused` rule (saving sections from outside the card) doesn't arise. The analysis only reads
memory.

- **Rules 1–2:** unchanged: every write goes into D' and reaches D only through the checked copy and the atomic
  rename, while the lock is ours. A reader's eye, wizard and Multi-campus are disabled.
- **Rule 3:** nothing new holds unsaved work. The what-if never writes.
- **Rule 4:** the notices and lines are the approved wordings; nothing asks twice.
- **The migration (Phase 4)** reaches D with the writer's first save, together with the `MinimumVersionToWrite` stamp,
  because migration writes don't call `MarkDirty` (to confirm against `CheckoutService`'s unchanged-save logic before
  building). So 1.2.4 turns read-only exactly when converted data lands.
  A writer who opens and edits nothing leaves D unconverted; the next open converts again with the same IDs.
- **Fix-on-fix check (working agreement).** What else runs when the migration runs: at open, nothing (the UI isn't up).
  At a reader refresh or a D' replacement (`ReinitializeConnection`, which must now run the migration when the schema
  version is below 2): the reader poll triggered it, so no save or heartbeat is in the same connection; the swap
  already closes and reopens the connection; the pre-migration backup is skipped for a reader's snapshot (it is a
  throw-away copy). Tests: a harness case for a reader refreshing onto an unconverted file a 1.2.4 writer saved; a
  writer whose D' is replaced by an unconverted copy; converting twice gives identical rows.

### Performance

- Typical watch (5 courses, a few components, under 50 sections): well under a millisecond per analysis. The budget for
  recomputing every watch after a save is 30 ms (the Phase D lockup baseline for bulk work); the slate count is capped
  (rule 19) and the role searches stop at the first slate.
- **Measure on UBC's real database** (dev machine, read from a copy) before building the UI: the largest watch, every
  watch at once, and Check all courses. If a watch exceeds the budget, the analysis moves off the UI thread with the
  result posted back; the design keeps that possible because the engine is pure.
- The what-if during a drag runs only the watches covering the dragged section, once per new drop target.
- The suggestion query (distinct course and section type pairs, every semester) runs once per reload, not per watch.

### Tests (by layer)

- **Engine:** unit tests on hand-built sections for every rule (1–41, 8a, 8b, 6e), including Q22's three-course case,
  pins, subsets, the cap, odd/even weeks, sections without times, Multi-campus on and off. The mock's scenarios
  (`window.__access`) become test cases.
- **Data:** migration tests for each conversion case (one tag; course list; several tags or levels; same name in
  several semesters; name clash, Q37; disabled, Q39; run twice); extension-data and clone tests for the new fields;
  `MinimumVersionToWrite`'s pinned test when it is set.
- **Session state:** notices from a save, from a reader refresh, none from a semester change; what-if leaves saved
  analyses alone.
- **Harness:** the refresh and D'-replacement cases above.

### Decisions (Phase 5)

| # | Decision | Rationale |
|---|---|---|
| D29 | **The engine lives in `Services/Access/`: static and immutable types, models only, no DI; only `AccessState` is a registered service** (Greg, 2026-11-23) | Matches `RoomConflictService` and its siblings; pure functions test on hand-built lists with nothing to fake; no SQLite reference, so it builds for WASM; every caller (pointer, drag, panel, marks, later the Slot Browser) reaches the same engine with no wiring, so they can't disagree (D8); all session memory (notices, last analyses) sits in the one service. Settings such as the slate cap are passed as parameters |

### Questions (Phase 5)
*Greg, 2026-11-23: Q41–Q43 answered as recommended; Q44 became decision D29.*


| Q | Question | Recommendation |
|---|---|---|
| Q41 | **Marks when the other section is filtered off the grid.** Today's code deliberately scans only visible sections (out-of-view conflicts were puzzles). The analysis is now the whole semester (rule 29) | Mark the visible section; its hover names the other section and says it's hidden by the filters; no joining line. Health and notices never depend on filters |
| Q42 | **Seats in the first analyzer piece?** Three or more courses need a small linear-program solver (no library today), and neither real database has capacities set (Q20) | A later piece: the first analyzer shows the "set section capacities" hint only. Avoids a solver nobody can see working yet |
| Q43 | **Several semesters selected** (multi-semester view). Not covered by Phases 1–4. A slate is within one term | Analyse each selected semester separately. A watch's row shows its worst semester, named ("Winter: no full slate"); the detail has a semester switch when more than one is selected; marks follow each semester's sub-column |

---

## Phase 6: Implementation plan (LOCKED 2026-11-24)

*From Phases 1–5 as locked and the code as read on 2026-11-23. Each piece is built, tested and compile-checked before
the next starts, and ends in a state that could be committed without breaking the app. Opus briefs and reviews,
Sonnet codes (working agreements); `.axaml` edits are Opus's, after asking Greg to close the file in VS.*

### Stories (today vs. with Phase 6)

**Greg's next sessions.** Today the spec says what to build but not in what order, nor where a piece could stop and
ship. With Phase 6 each session picks up the next piece by its letter, with its steps, its tests and the questions it
waits on; the ledger's steps become these pieces.

**Release day, if 1.2.5 must ship before the analyzer is done.** Pieces A–E form a unit that can ship alone: the same
watches as today, now watched tags, with costly-only marks and components. Pieces F–G add the analyzer screens and the
pointer. F–G store nothing new, so shipping them later needs no second `MinimumVersionToWrite` raise.

### Confirmed from the code before planning (Phase 5's two "to confirm" items)

- **The conversion reaches D with the writer's first save.** `CheckoutService` takes D's content fingerprint
  (`ContentHashAtCheckout`) right after the copy is verified, *before* the version gate and before `DatabaseContext`
  opens D' (so before `Migrate`). A converted D' never looks "unchanged", so the first save (the exit save included) is
  a real one and carries the conversion and the stamp together, as the stamp travels today. Piece B pins this with a
  test.
- **`ReinitializeConnection` skips `Migrate`** (its comment: "the new file already has the schema"). Callers: the
  reader refresh, the demotion after lock loss (`SessionLifecycle.OnWriteLockLost`) and `MainWindowViewModel`'s
  refresh. All three reopen with `readOnly: true`, so the conversion there is a snapshot-only step with no backup.

### The pieces, in delivery order

| Piece | What | Stores data? | Ships alone? |
|---|---|---|---|
| **A** | Delivery type (D14) | Yes (new type, section field) | Yes |
| **B** | Data layer: Phase 4's fields, the watch conversion, `ReinitializeConnection` | Yes | No: only with C–E |
| **C** | Engine core (`Services/Access/`), then measured on UBC | No | Nothing visible |
| **D** | `AccessState`, grid marks, the eye on tags, a first Access tab; the old watch UI goes | Yes (tag fields) | With B, C, E |
| **E** | Components: setup wizard, Courses column, Edit Course, Copy Semester, import | Yes | With B–D |
| **F** | Analyzer screens: watch detail, notices, picture and stepping, Check all courses, several semesters | No | Yes, after E |
| **G** | Editor pointer and drag line (what-if) | No | Yes, after F |
| **H** | Release: version stamp, WASM demo, help, field test | — | — |

#### A. Delivery type (D14)
1. A half-page of details for Greg first (Phase 1 left them outside this spec): the list's defaults (empty or seeded),
   import/export column name, filter placement, the card. Round 6's agreed placement (beside Campus) and reworded
   Section Type and Meeting Type descriptions stand.
2. Model: `deliveryTypeId` on `Section` (clone, `WithExtensionDataFrom`, `SectionCloneTests`); `deliveryType` rows in
   `SchedulingEnvironmentValues`.
3. Scheduling Environment list; editor combo beside Campus; section filter; import/export column; Copy Semester copies it.
4. Tests: clone and extension data, import round trip, filter. Both compile checks; full suite.
*Touches `.axaml`:* section editor, Scheduling Environment, filter bar.

**A.1 Delivery type details (approved by Greg 2026-11-24, Q49–Q51 as recommended).** Drawn from round 6 (agreed) and the code as read today.
Items marked *agreed* are round 6's; the rest are recommendations.

*Story.* Today UFV's Pat records "Online" as a section type, so an online lab can't also be a Lab. With A, Pat adds
Online under Scheduling Environment → Delivery Types, sets it on the section beside Campus, and the card reads
"Lab · Online". Existing sections are untouched (rule 12).

| # | Where | Behaviour |
|---|---|---|
| 1 | **The list** | Starts **empty** in every database, new or upgraded; no seeding. Rule 12: never guess at someone's data. (Alternative: seed F2F, Blended, Online for new databases only.) |
| 2 | **Scheduling Environment** | *Agreed:* "Delivery Types" after Section Type, description "How a section is taught: e.g. F2F, Blended, Online live, Online self-paced. A section has at most one. Shown on section cards and used for filtering in the schedule grid." Section Type's description becomes "What kind of section it is: e.g. Lecture, Lab, Tutorial. Used for filtering in the schedule grid. How a section is taught goes in Delivery Types." Meeting Type's becomes "How one meeting is held: e.g. In-Person, Remote. Set for each meeting of a section, so a section can meet in person on Tuesday and online on Thursday. For the section as a whole, use Delivery Types." |
| 3 | **Deleting one** | As section types today: "Delete "Online"? This will also remove it from all sections in all semesters that reference it." (Round 6 said "round 5's preset rule"; presets are gone, D28.) |
| 4 | **Section editor** | *Agreed:* optional "Delivery Type" box beside Campus; hover "How this section is taught. Delivery types are set under Scheduling Environment." Blank = none. Not part of the editor's step-gate (any order). |
| 5 | **Section card** | *Agreed:* "Lecture · Blended"; the delivery type alone when there's no section type. Set directly on the card's text, no class-conditioned style. |
| 6 | **Schedule View right-click details** | One more line under the section type, same look ("Blended"); nothing when none. |
| 7 | **Filter bar** (both views) | *Agreed:* "Delivery Type" after Section Type, with "No delivery type" for none; the summary reads "Delivery: …". |
| 8 | **Copy Semester** | *Agreed:* "Include any delivery type assignments", ticked by default. |
| 9 | **Import Sections** | Optional section-level column "Delivery Type", after Section Type in the template. Unknown names are created, counted ("2 delivery types") and listed ("Delivery types: …") exactly as section types; the same near-miss warning for close spellings. Template and instructions page updated. |
| 10 | **Export** | The backup CSV gains "DeliveryType" after "SectionType". The shared-schedule export is unchanged (it carries no section type either). |
| 11 | **Not included** | Section code patterns (tied to section type), sorting the list by delivery type, Workload, the analyzer (rule 11). The WASM demo keeps its sample section types "F2F"/"Remote" as they are (rule 12); a demo delivery type list is optional. |

*Safety.* Stored: `deliveryTypeId` on sections and the new list's rows; part of the release's `MinimumVersionToWrite`
Yes. A 1.2.4 reader opening a database with delivery types ignores the field, and any section it can't write anyway.
Every write is an ordinary save (four rules unchanged). Deleting a type rewrites sections in one transaction, as today.

*Found while reading (existing, all types):* Scheduling Environment's Delete rewrites sections and reloads the section
list without checking `OpenCardMessages.WhyRefused`, so deleting a tag, section type, meeting type, reserve or resource
while a section card is open closes the card and silently drops what was typed (the CLAUDE.md rule for saving sections
from outside the card). Q49.

| Q | Question | Recommendation |
|---|---|---|
| Q49 | **Delete with an open card** (above) | Fix it in A, once, in the shared Delete (refuse with `WhyRefused`'s message, for every type): A adds another type that would inherit the hole, and the fix is one check in one place |
| Q50 | **Seed a starter list?** (row 1) | No: empty everywhere |
| Q51 | **Right-click details line** (row 6) | Yes, one line |

#### B. Data layer and the watch conversion
1. Fields: `IsAccessWatch`, `WatchMultiCampus` on `SchedulingEnvironmentValue` (written only when true); `IsComponent`
   on section types; `ComponentTypeIds` (nullable list) on `Course`. Every rebuild path copies them and calls
   `WithExtensionDataFrom` (course copy, Edit Course, Scheduling Environment editor); extend the extension-data and
   clone tests.
2. `AccessChecksSetUp` read and write in `AppConfiguration` (as `MinimumVersionToWrite`'s key is).
3. `Migrate` step for schema version 2: Phase 4's eight conversion rules, Q37 and Q39, in the existing transaction
   after the backup. It reads the `ProgramWatches` JSON directly, so the old model class can go in D.
4. `ReinitializeConnection` runs the same step when `user_version` is below 2, without the backup.
5. Tests: one per conversion case; converting twice gives identical rows; the first save after a conversion is a real
   save. Harness: a reader refreshing onto an unconverted file a 1.2.4 writer saved; a writer whose D' is replaced by an
   unconverted copy. Full suite **and the harness**.
6. Before coding, the fix-on-fix check goes in the item notes: what runs at the same moment as each
   `ReinitializeConnection` caller.
*No `.axaml`.* Nothing visible yet: watches are converted but the old UI still reads `ProgramWatches` (now empty), so
B and D must not be released apart (Q46).

#### C. Engine core, then measure
1. `SectionOverlap` (moved from `ProgramConflictService`, plus the meeting-pair variant); `AccessInputs` with
   `Proposal`; `AccessWatch`; `Components.Resolve` with the suggestion query; `SlateSearch`; `Analysis` (health,
   roles, best partial, costly and all conflicts, campus mix, untagged flag, findings).
2. Unit tests for rules 1–23, 33, 6e, 8a, Q22's three-course case, the cap, odd/even weeks, sections without times; the
   mock's `window.__access` scenarios as test cases.
3. **Measure on UBC's real database** (a copy, dev machine): the largest watch, every watch, Check all courses. Over the
   30 ms budget: the off-UI-thread variant goes into D's design before D starts.
*No `.axaml`.* The WASM compile check matters here (no SQLite in the engine).

#### D. Session state, marks and watched tags
1. `AccessState` (singleton): recomputes on `SectionsChanged`, semester change, watched-tag or component change; caches
   the suggestion per reload. (Notices come in F.)
2. Grid: `AccessState`'s marks replace `DetectConflicts`; costly-only by default; round 6's hovers; Q41's
   hidden-partner hover; marks set directly per tile, never class-conditioned styles.
3. The eye on tags (Tags popup; Scheduling Environment → Tags), disabled when read-only.
4. A first Access tab beside Workload (a tab strip hosting two `DetachablePanel`s): the watch list (▲ / ● / ○, health
   line with its conflict count) and the **Mark all conflicts** box at the list's foot, because What's new points to
   it. The open watch's detail comes in F.
5. Remove `ProgramWatch`'s repository, `WatchCreationViewModel`, the watch popup and `ProgramConflictService`. What's
   new entry (wording for Greg).
6. Tests: marks after a save and after a reader refresh; eye disabled when read-only. Full suite.
*Touches `.axaml`:* grid, Tags popup, Scheduling Environment, main window's bottom-left slot.

#### E. Components
1. Setup wizard (8f): the question, the component section types, every course's components pre-filled; These are right
   is one transaction (set-up mark, flags, courses). Offered at the top of Access and when the first eye is ticked.
2. Courses: the Components column (folds, remembered per computer, 8c) and Edit Course's group; unmarking a type asks in
   the row and rewrites the affected courses in one transaction; rule 8a findings.
3. Copy Semester: rule 36 and Q40's line. Import: rule 8b's pre-fill and its summary line.
4. Tests: the wizard saves in one transaction; unmarking rewrites; Copy Semester keeps watched tags with "Include all
   tags" unticked; import pre-fills new courses only. Full suite.
*Waits on wording:* Q40's line, rule 8b's line. *Touches `.axaml`:* wizard, Courses flyout, Edit Course, Copy Semester,
import summary.

#### F. Analyzer screens
1. Watch detail: Courses (which sections each offers), slates, roles, best partial, subsets, pins, Multi-campus box,
   the untagged line (8g), the one-section wording (6c), why no full slate (6d).
2. `Notices.Compare` in `AccessState` after saves and reloads, not semester changes: Lost, Component missing, Newly
   essential, Restored, every slate mixes campuses; shown with the other advisories.
3. Grid picture and stepping (the Room Browser's ghost look); the legend bar with Mark all conflicts and Step through
   slates.
4. Check all courses (round 9), with the read-only "not set up" comment; several semesters (Q43).
5. Tests: notices from a save and from a reader refresh, none from a semester change; detail VM tests.
*Waits on wording:* Check all courses' read-only comment.

#### G. Editor pointer and drag line
1. `AccessState.WhatIf(proposal)`; the section editor hooks in beside `editVm.CheckConflicts`; the meeting drag asks
   once per new drop target, only for watches covering the dragged section; the floating message bar (7b).
2. Tests: what-if leaves the saved analyses alone; at most two lines, worst first.

#### H. Release
1. `MinimumVersionToWrite`: `ThisReleaseRequires` and `ThisReleaseReason` (reason wording for Greg), the pinned test,
   Store submission mandatory.
2. WASM demo repositories build their sample watches as watched tags.
3. Help articles and tours that point at the old watch popup.
4. Both compile checks, full suite, harness; field test: upgrading a copy of a real database with watches, a 1.2.4
   reader alongside, lock loss with the Access tab open.

### Risks (watched during the build)
- **Save and lock paths:** only B touches them (`Migrate`, `ReinitializeConnection`); everything else writes through
  ordinary saves. B gets the harness and the fix-on-fix check.
- **Edit Course's "apply tags to all sections"** can strip a watch's cohort tag (existing hazard, Phase 4). Q47.
- **Performance:** settled by C's measurement before any UI depends on the engine.
- **Wording waits:** What's new (D), Q40 and rule 8b (E), Check all courses' comment (F), the version reason (H). None
  blocks A–C.

### Questions (Phase 6)
*Greg, 2026-11-24: Q45–Q48 answered as recommended; Phase 6 locked.*


| Q | Question | Recommendation |
|---|---|---|
| Q45 | **What ships in 1.2.5?** | Decide after C's measurement. A can ship at any time; A–E is the smallest unit that includes the conversion; F–G can follow in 1.2.6 with no new stored data |
| Q46 | **B and D must not be released apart** (converted data with no UI to show it) | Commit them on branch 1.2.5 as separate commits, but merge or release only once D passes |
| Q47 | **Edit Course's tag overwrite** | A backlog line; fixing it changes an unrelated editor during this feature |
| Q48 | **Delivery type's details** (A.1) | A half-page for Greg at the start of A, not a new phase |
