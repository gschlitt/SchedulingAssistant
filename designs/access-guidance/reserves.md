# Reserves in the seat check

**Status:** approved by Greg 2026-12-29, the wording in quotes included. Nothing is built yet.

## What it is for

Greg, 2026-12-29: at UVic, ENG-Y1's courses include many Math sections that serve far more than engineering. TermPoint
counts all of their seats as available to ENG-Y1, when in fact they are not.

**Today.** Bob schedules Engineering at UVic. ENG-Y1 has 1000 students, and MATH 101 has ten lecture sections of 250.
Two of them clash with the rest of ENG-Y1's courses. TermPoint counts 8 × 250 = 2000 seats and reports no shortage. But
most of those seats go to science and business students, so some engineers get no MATH 101.

**With this design.** Bob reserves 120 seats for ENG-Y1 in each section and ticks **Maximum**. TermPoint counts
8 × 120 = 960 and says ENG-Y1 has seats for 960 of its 1000 students.

## The words

- **Reserve:** a number of seats in one section, set aside for a program. A section can have several.
- **Ordinary reserve:** a guaranteed minimum. The program's students may also take open seats.
- **Maximum:** a checkbox on a reserve, unticked by default. The seats are held for the program, and it gets no more
  than those.
- **Open seats:** the section's capacity less every reserve that counts.

## The rule (agreed with Greg)

What ENG-Y1 can use in a 100-seat section with no other reserves:

| Bob enters | Seats for ENG-Y1 | Seats left for other watches |
|---|---|---|
| Nothing | up to 100, shared | up to 100, shared |
| ENG-Y1 40 | 40 kept, and any of the 60 open seats | the 60 open seats, shared with ENG-Y1 |
| ENG-Y1 40, Maximum | 40 | 60 |

**Whether students choose matters:**

| | Scheduler places the students | Students choose their own sections |
|---|---|---|
| Ordinary reserve | ignored: there is no race for seats | counts |
| Maximum | counts: the other seats are not Bob's to use | counts |

**A section can mix reserves for tags with today's kind, which belong to no watch** (Greg, 2026-12-29). Today's kind stays
available, and its number means seats: "Athletes 10" keeps 10 seats for athletes. It always counts, however the watches'
students register, because the scheduler doesn't place athletes. In a 100-seat section with "ENG-Y1 40, Maximum" and
"Athletes 10", ENG-Y1 can use 40 and the other watches share 50.

**A section without a capacity** works as today: its reserves are ignored.

**Reserves are counted as in force,** though many schools lift them late in registration. TermPoint doesn't model the date.

## What Bob sees

1. **On the section card,** each reserve row has its number and a "Maximum" checkbox. The card's reserve line says
   "ENG-Y1 120 max".
2. **In the Reserves pane** (Scheduling Environment), a reserve can be put on many sections at once (Greg, 2026-12-29), much
   as "Apply tags to all sections" does for a course's tags. Bob picks the reserve, one or more courses and the section type,
   types 120, ticks Maximum and presses "Add to sections".
   - It is **added** to whatever reserves a section has; none is removed. ("Apply tags" overwrites.)
   - A section never gets the same reserve twice. One that already has it keeps its own number, and TermPoint says so:
     "Added to 8 sections. 2 already have this reserve and were left as they are." If their number or Maximum differs, it
     offers "Change these to 120 too", which is also how Bob later lowers 120 to 110 everywhere (Greg, 2026-12-29).
   - Only the semester being viewed. ("Apply tags" changes every semester, past ones included.)
   - One undo takes it all back. Each section can still be changed by itself. Sections created later don't get it.
3. **On the reserve,** under Scheduling Environment, it can be linked to a tag. A reserve can also be made from a tag,
   which links it. With no tag, its seats are for students in no watch.
4. **On the watch's page,** one line says what a blank means: "Counts every seat as open to ENG-Y1 in 14 of its 32
   sections." Opened, it lists them by course: "MATH 100: 4 sections. Set a maximum if other students will take some."
5. **A shortage names its cause:** "Seats for 960 of 1000 students: MATH 101 is limited to 120 a section for ENG-Y1."
   If the usable and unusable sections together hold too few, no move helps and none is offered.
6. **Too many reserved:** "Reserves add up to 110, but this section has 100 seats." It warns and still saves.

7. **Copy Semester** already has "Include all reserves", unticked by default. It would copy Maximum too.

"Stranded" doesn't change: it is about times only.

## Settled with Greg (2026-12-29)

1. **A reserve already entered as "Engineering 40", with no tag,** counts as seats for students in no watch, so ENG-Y1 loses
   40 seats until someone links it to the tag. The watch's page names such reserves, for example "40 seats in A01 are
   held for Engineering", so the user sees why and can link it.
2. **A reserve is linked to one tag at most.** Sharing one between several tags was turned down: complicated, hard to
   explain and rarely needed. *Known limit:* when the same students are in two watches (a core one and one with
   electives), a reserve linked to one tag is held away from the other watch.
3. **Two watches share a section and only one has "Students choose" ticked:** an ordinary reserve there counts, since those
   students could take the seats. It is ignored only when the scheduler places the students of every watch using it.
4. **Over capacity:** the extra seats are open seats. A reserve, Maximum or not, stays as entered.
5. **In a simulated registration** a student takes a seat reserved for them first, then an open one.
6. **The watch page's line on what a blank means** (4 above) goes in, as one line that opens. Judge it on a real school.
7. **"Add to sections"** changes only the semester being viewed.

## How it works underneath

- **Seat check (LP).** Full slates and the search for them don't change. In each section, each watch's students are split
  into reserved seats, at most its number, and open seats, which all watches share. A Maximum gets no open seats. The
  prices that guide the search then differ by watch.
- **Alone figure.** A watch counted by itself still can't use seats held for others.
- **Simulated registrations** use the same split. `SignupSimulation.IsOpenTo` and `Take` were written with this in mind.
  A section can now be closed to one watch and open to another, so "full" becomes a fact about a watch and a section.
- **Everything else that reads a section's seats** must ask for the watch's seats: `LostSeats`, `SeatRemedy`,
  `RegistrationPrices` and the rest. The saved seat answers (`SeatMemo`, `SeatKeys`) must include reserves, or an edit to
  one would show an old figure.
- **Speed** is unmeasured. Toronto's ENG-Y1 is the one to time.

## Reserves already in use

Greg, 2026-12-29: schools in production probably have a few basic reserves with numbers and no tags. All of them must
still be there after the update.

- **Nothing is converted.** The update rewrites no reserve and no section. Each keeps its name, its sections and its numbers.
  Maximum reads as unticked and the tag as none until someone sets them.
- **What does change is the figures,** and only for a watch that uses those sections, with capacities.

**Bob has a reserve "ENPH", 23 seats in one section and 30 in another, and makes a reserve from his ENPH tag.**
*Without a check:* there are two reserves called ENPH. The new one belongs to the watch; the old one still holds 23 and 30
seats away from it. *With the check:* TermPoint finds the old one and asks: "There is already a reserve called ENPH, on
2 sections. Link it to the tag ENPH?" Linking keeps every section and number, and makes no second reserve.

- **The check** compares names ignoring capitals and spaces at the ends. It runs when a reserve is made from a tag, and when
  a reserve is added or renamed to a tag's name.
- **If Bob says no,** nothing is made. If they really are different students, he renames one first, so no two reserves
  share a name.
- **Names that differ** ("ENPH" and "ENPH-Y2") can't be matched safely, so TermPoint doesn't guess. Bob can link any existing
  reserve to a tag himself.
- **If nobody ever makes one from the tag,** the watch's page already names the unlinked reserve. When its name matches the
  watch's tag, the line offers "Link it to ENPH".
- TermPoint already refuses to add or rename a reserve to a name another reserve has. Making one from a tag uses the same
  rule, with the offer to link in place of the plain refusal.

## What is saved

- `SectionReserve` gains `Maximum`, false by default. It is copied in `Section.Clone`, the section editor and Copy Semester,
  which each build reserves by hand; one shared `Clone()` should replace the three.
- The reserve itself (`SchedulingEnvironmentValue`) gains the tag it is linked to, if any.
  `SchedulingEnvironmentListViewModel.Edit` copies the record field by field, so the link must be copied there, or a rename loses it.
- Both are written only when set, so a database that doesn't use them is unchanged.
- **`MinimumVersionToWrite`:** Yes, as already recorded for guidance.
- Deleting a tag unlinks its reserve, which then holds its seats for students in no watch.
- "Add to sections" writes sections, so it runs inside `SectionHistory.Record` and refuses while a card
  with unsaved changes would be closed by it.
- The save to the shared database doesn't change, so its four rules are not affected.

## Checks

- Each line of the two tables above, as a test with whole numbers.
- Bob's story: 2500, 1200, 1080 and 960 seats with 0, 0, 1 and 2 clashing sections (the first with no reserve).
- Small random timetables with reserves, compared with a brute-force count, for the seat check and the simulation.
- A database with today's reserves, saved by the released version: opened, edited and saved, every reserve and number is still there.
- Making a reserve from a tag whose name is taken: no second reserve, and no section changes.
- No reserves: every figure is the same as before. A reserve with no tag takes its seats from every watch.
- None of the real schools' databases has a reserve, so practice watches are needed in the practice database.
