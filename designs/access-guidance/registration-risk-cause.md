# Naming the cause of a registration risk

**Status:** approved and built 2026-12-28 (steps 1 and 2), not yet seen in the running app. Step 3 is left out for now.

## What it is for

A watch's page says how many students could be left without a full slate. Today it names a cause only when the same
sections run short in most simulated registrations. Five real watches show a risk and no cause.

**GEOE-Y2 (UBC, no capacities).**
- *Today:* "Registration risk: assuming the sections are similar in size, about 1 in 77 students could be left without a
  full slate." Nothing says where to look.
- *With this design:* the same line, then a moment later: "The main cause is how EOSC210 labs and EOSC220 labs fit
  together. …" Bob knows which two sets of labs to look at.

**ENG-Y1 (Toronto, 1,272 students).**
- *Today:* "about 51 of 1,272 students could be left without a full slate", and no cause.
- *With this design:* the line shows at once, with "Looking for the cause…" under it. Later that becomes: "The main cause is
  that APS110H1 tutorials have no seats to spare: 1,272 seats for 1,272 students. …"

## The three steps

Each step runs only when the one before it found nothing.

| Step | How | What it can name | State |
|---|---|---|---|
| 1. Sections | Look at the sections still open when a student gets stuck | Sections of two course parts | Built, wording approved |
| 2. Prices | Work out what each student's choice costs the others | Two course parts, or one tight part | Built |
| 3. Stuck pair | Count which two parts clash when a student gets stuck | Two course parts | Left out for now |

A *course part* is one component of a course: EOSC210's labs, say.

## Step 2: prices

**The idea.** After each simulated student registers, the solver works out the most students who could still be placed. If
that falls by more than the one student just placed, the choice was *costly*: it took a place from someone. The prices say
which seats were scarce at that moment, so they show which of the student's sections made the choice costly.

**The rule.** Every costly choice counts by how many places it cost. For each one, take the course parts where the student
used a scarce seat.

1. **A pair:** the two parts found together in the most loss. Named when that is over half of all the loss.
2. **Otherwise one tight part:** the part found in the most loss. Named when that is over half of the loss **and** the part's
   spare seats are under half the number of students left out (Greg, 2026-12-28; Toronto's MAT188H1 lectures, 49 spare for 51
   left out, would otherwise only just pass). Never used without capacities: the sizes are then made up, and
   every part looks tight.
3. **Otherwise nothing**, and step 3 runs.

A costly choice that used scarce seats in three parts counts for each pair among them. Measured 2026-12-28 on the first 20
registrations behind each risk figure (these replace the first draft's estimates, which were too high for CIVL-Y3 and MECH-Y2):

| Watch | Top pair | Its share | Top single part | Its share |
|---|---|---|---|---|
| GEOE-Y2 | EOSC210 labs, EOSC220 labs | 100% | either | 100% |
| MECH-Y2 | one MECH221 part, one MECH226 part | 69% (two other pairs: 65%, 55%) | a MECH221 part | 87% |
| CPEN-Y2 | CPEN211 labs, CPEN281 sections | 65% | CPEN211 labs | 92% |
| CIVL-Y3 | a CIVL311 part, a CIVL315 part | 45%: not named | a CIVL311 part | 79% |
| Toronto ENG-Y1 | APS110H1 tutorials, MAT188H1 lectures | 57% | APS110H1 tutorials, none to spare | 79% |
| UVic ENG-Y1, GT ME-Y3 (known causes) | the known pair | 100% | either | 100% |

**What Toronto shows.** In groups of two to four registrations the pair's share ran from 41% to 79%, so "over half" would come and
go with the registrations replayed. The tutorials' ran from 69% to 93%: always over half.

**The rule as built.** When a part passes the tight-part test, it is named unless the pair explains at least
90% of what that part explains. Toronto then names the tutorials in every group (the pair reached at most 85%); GT ME-Y3 keeps its
pair although one of its parts has no seat to spare (100%). Only Toronto tells the two apart so far, so the 90% rests on one case.

**With cognate watches.** A part's spare seats are its seats less all
the students who need it, not only this watch's. When either the watch alone or all of them together have less room, the smaller figure is used.
Only places lost by this watch's students count, whoever's choice cost them: after each choice the solver is asked for the most of *this*
watch's students who can still be placed. These losses add up to exactly the watch's students left out. Checked against a plain count
on small random linked timetables. On real files (each linked group at the largest goals that fit) only one listed watch
has a linked one, Georgia Tech ME-Y3 with NRE-Y3: the same pair, 100%, and none of its loss came from the other watch's
choices. So no real case yet where another watch's choices do the damage.

**Which registrations.** The same simulated students and choices the risk figure rests on, so the cause explains the number
beside it. Only registrations that left someone out are replayed. Linked watches register together, as they do for the
figure; only parts of the watch on the page are named.

**When it runs**
- Only on a watch's page, for a watch with a listed risk that step 1 could not explain. Never during a drag.
- In the background, on one thread. The risk line never waits for it.
- It stops when the timetable, the watch or its settings change, or the page moves to another watch.
- It replays up to 20 registrations and stops at the time limit. ("Stops early once the answer is clear" was dropped: it would need
  one more threshold, and only Toronto-sized watches would gain.)
- The answer is kept until the timetable or the watches change, so going back to a page is instant.

**How long it takes** (Debug build, several probes running at once)

| Watch | One registration |
|---|---|
| UBC's four | 0.03–0.14 s |
| UVic ENG-Y1 | 0.6 s |
| Toronto ENG-Y1 | 3–25 s, about 12 s on average (was 18–34 s) |

The two speedups, measured on Toronto: halving solves about 90 to 160 timetable states instead of 1,231 and finds exactly the same loss;
starting from the seat check's slates cuts the first solve from 1.5 s to 0.06 s. Together, on the one registration timed both ways,
9 s instead of 16. Most of the rest is the search for cheaper slates. In 60 s Toronto gets through about three to six registrations.

The solver's ordinary prices named the same top pair and part as the "best prices" on Toronto (compared on two registrations), CPEN-Y2, GEOE-Y2, MECH-Y2, UVic and GT.
CIVL-Y3's top pair differed, and neither reached half. So the best prices are needed only for choices the ordinary ones leave unexplained.

The solver once stopped without an answer, in the old way (every student in turn), not with halving. The built step must treat that as
"no cause found", never as an error on the page.

## Thresholds

Greg, 2026-12-28: no magic numbers; every threshold easy to find and adjust. They all live in `RegistrationTuning.cs`, each with what
raising it does. The built ones are there now; the price step adds these when it is built, and uses no other number:

| Threshold | Value | Raising it |
|---|---|---|
| Share of the loss a pair or a tight part must explain | over 50% | fewer causes, surer ones |
| Spare seats of a tight part, as a share of the students left out | under 50% | more parts count as tight |
| Share of a tight part's loss a pair must explain to be named instead | 90% | the tight part is named more often |
| Fewest registrations replayed before a cause is named | 3 | steadier cause, later |
| Time limit | 60 s | more registrations on big watches |

The tuning report (`RegistrationRiskReportTests`; how to run it is in `RegistrationTuning.cs`) prints, for each watch, the shares these
are compared with, so a new timetable shows at once which threshold decided. It holds no rule of its own and can become a dev tool.

## Step 3: the stuck pair

When a student gets stuck, find two course parts whose open sections all clash with each other. Name the pair behind more
than half of the loss. It needs no solver, so it is what the browser demo uses. On the five watches it names GEOE-Y2's pair
(100%) and MECH-Y2's (53%); CPEN-Y2 is at 50%, CIVL-Y3 at 46%, and Toronto has none.

## Wording (approved with the design, 2026-12-28)

Each follows the approved risk line.

- **A pair:** "The main cause is how EOSC210 labs and EOSC220 labs fit together. Earlier registering students can
  take seats that later registering students needed, until no full slate can use both the seats left in one and the seats left in the other."
  (Greg, 2026-12-28, after the practice database: the two parts often never overlap.)
- **One tight part:** "The main cause is that APS110H1 tutorials have no seats to spare: 1,272 seats for 1,272 students. Everyone gets
  a full slate only if every one of those seats is used, but as sections fill, some of the tutorial seats left no longer fit with
  the other sections still open." (Greg, 2026-12-28, after seeing the first version in the app: "later than what?")
  With a few spare: "… have only 8 seats to spare: 1,280 seats for 1,272 students. Everyone gets a full slate only if nearly every …"
  When other watches need the part too: "… 1,280 seats for the 1,272 students of 2 watches. …"
- **While step 2 runs:** "Looking for the cause…"
- **Nothing found:** "Simulated registrations showed this risk, but no single cause stood out." (Greg, 2026-12-28; the line alone before.)

## Risks

- **A wrong cause is worse than none.** Hence "over half" in every step, and the checks below.
- **Prices are not unique:** two equally good answers can price different sections. The probe picked the prices that best
  explain the choice, and naming parts instead of sections hides most of the difference. The same timetable always gives
  the same answer.
- **Load:** Toronto-sized watches keep one core busy for up to the time limit.
- **The database is not touched.** Nothing is saved, so the save and lock rules and `MinimumVersionToWrite` are not affected.

## How it is checked

1. Small made-up timetables where the most students who can be placed is counted by brute force: every costly choice found,
   none invented.
2. UVic ENG-Y1 and Georgia Tech ME-Y3, which step 1 already explains: prices must name the same two parts.
3. The five watches above, on copies of the real files.
4. A moved section while it runs: the old answer never appears. (Only stopping the work is tested; the page needs a look in the app.)
5. Greg looks at GEOE-Y2 and Toronto ENG-Y1 in the app.

## Build order

1. Measure the rule and the two speedups on Toronto (throwaway). *Done 2026-12-28.*
2. The price step, with checks 1 and 2, first trying the cognate rule on a real linked group. *Done.*
3. The page: "Looking for the cause…", the sentences, stopping when something changes. *Done; check 5 is left.*
4. Step 3: left out.

**Technical:** the program is the one probed on 2026-12-19 and 2026-12-28: maximise students placed, with a row per section
(seats left) and a row per watch (students still to come), and slates added by `SlateSearch.CheapestSlate`. Full sections cost
1 in that search, or it wastes nearly all its time on them. `SeatSolver.OpenProgram` already stays warm as slates are added; it
needs one new method, to lower a row's limit. The students' choices come from `SignupSimulation.OnPlaced`. Reserved seats, if
they come, only change the seats a watch's rows see.

## Decisions (Greg, 2026-12-28: as suggested, with the "under half" line)

1. **The rule:** pair first, then one tight part, each only when over half of the loss, with the 90% change above?
   *Suggested: yes.*
2. **Time limit:** stop after 60 seconds, and name a cause only if at least three registrations were replayed? *Suggested: yes.*
3. **Step 3:** counted the new way, prices name every pair the stuck pair names on these five watches. That leaves step 3 useful
   mainly in the browser demo and when time runs out. *Suggested: leave it out for now.*
4. **The wording above.**
