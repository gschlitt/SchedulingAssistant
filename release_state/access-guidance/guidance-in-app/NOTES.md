# Access guidance in the app: item notes

Ledger entry: [LEDGER_access-guidance.md](../LEDGER_access-guidance.md). Design: the charter
[designs/access-guidance/access-guidance-charter.md](../../../designs/access-guidance/access-guidance-charter.md) (the
philosophy; principle 12, "the verdict must be true", comes first). The older speculative design beside it,
[access-guidance.md](../../../designs/access-guidance/access-guidance.md), is evidence only and may be discarded.

<details>
<summary>Files to read first</summary>

- **Start here (2026-12-29): reserves, the next thing to build.** The design [reserves.md](../../../designs/access-guidance/reserves.md), then the last section of this file,
  which lists the code to read.
- **What stranding costs in students (2026-12-29)**, the sections "A fix says what it did to enrolment" and "With capacities, the page says what stranding costs too". Code: `Seats/LostSeats.cs` (with capacities), `Seats/EvenRoom.cs` (the estimate and when two can be
  compared), `RouteSession.HostedSinceStart`, `AccessState.RoomChange`, `AccessTextChanges.cs` (`HoldsText`, `RoomText`, `RoomChangeText`),
  `GuidanceText.Rows` (what a fixed row adds), `PlaceNotes.cs`; tests `GuidanceEvenRoomTests`.
- **The practice database (2026-12-28)** (built), its section near the end of this file, with its
  [checklist](PRACTICE_CHECKLIST.md) and `PracticeWatches.cs` in the test project, then the design
  [registration-risk-cause.md](../../../designs/access-guidance/registration-risk-cause.md) (its wording section), then
  `ViewModels/Access/AccessTextProblems.cs` (`RiskLine`, `PartsCauseText`) and `Seats/RegistrationTuning.cs` (when each sentence appears).
- **The problem list (2026-12-27):** the last three sections of this file ("Options ranked by reach" onwards): what is built
  (`OptionReach.Rank`, `Spot.FreedCopy`; tests `GuidanceOptionReachTests`) and the drafts Greg must approve before the
  problem list goes on screen.
- **The route's page and the undo fix (2026-12-22):** the two sections before it, "Route panel, next slice: the route in
  the Access tab" and "Undo lagged behind the move it undid". Code: `GuidanceRouteViewModel` (class remarks, `OnHistoryChanged`,
  `TakeTimetableAsync`), `RouteSession.Standing`, `GuidanceText.CheckingRows`, page 4 of `Views/AccessTabView.axaml`,
  `SectionHistory.ShowApplied`. Next is Greg's eye pass on GT, then the rest of the route panel (ledger steps 1 and 2).
- **The watch's line and the after-drop wait (2026-12-21):** the two sections before those. Code:
  `SeatCheck.MostHostedWithOthers`, `SeatSolver.Open`, `AccessText.HostedPhrase`, `DeferredList`.
- **The seat figures and the rows by the pointer (2026-12-21):** read the sections at the end of this file
  from "The answer by the pointer" on: the rows by the pointer, the watch's own settings, the seat figure on a watch
  and its line, the drag box's students figure, signups on every core. Code: `GuidanceText.PlaceRows`/`PlaceFooter`,
  `ScheduleGridView.MarkedLine` and `UpdateDragAccessBox`, `AccessWatchDetailViewModel` (`SaveSetting`,
  `CommitStudents`), `Seats/SeatCheck.cs` (`MostSeated`, `MostHosted`, the `mostSeated` program), `AccessState`
  (`HostedOf`, seat rules in `Compute`), `ScheduleGridViewModel.RunDragAccessAsync`.
- **Early-stopped signups (built 2026-12-21):** "Early-stopped signups for the route's harm check" near the end of this file, then
  `Seats/SignupRuns.cs`, `TypicalSignup.Compare` and `FirstLook`, `SeatHarm.Since`/`New`; tests
  `GuidanceEarlyStopTests`.
- **Drag first (Greg, 2026-12-21; ledger step 2):** read "Direction: drag first, the map switched off" and "Drag
  first: judging in stages, the map switched off (built 2026-12-21)" at the end of this file, then `JudgeStage.cs`,
  `SpotJudge.cs` (`Judge` with a stage; `Effective`), `SpotCache.cs` (`SeatsOnlyIn`), `Seats/SeatState.cs`
  (`SeatsOnly`, `WithSignups`), `VerdictCheck.cs` (a promise checked as far as it went), and in
  `ViewModels/GridView/GuidanceRouteViewModel.cs` `Hold`, `HoverInStagesAsync` and the switch
  (`MapSwitchVariable`). The warm seat solver is built: `Seats/SeatSolver.cs`
  (`Open`) and `Seats/SeatCheck.cs`; see "The watch's line" at the end of this file.
- **Next: signups' speed (Greg's choice of options), then more seat speed if wanted.** Read "Signups without a slate
  list (built 2026-12-15)" at the end of this file first. Background for the seat engine: the three 2026-12-15 sections before it
  ("Seating by column generation", its seeding and speed, the limiting sections, a moved section's reach), then the
  decision "Signups without a slate list" (2026-12-14, under Decisions), then `Seats/TypicalSignup.cs`,
  `SignupSimulation.cs` (the student builds their own slate), `SeatMemo.cs`, `SeatState.cs`, and
  `SlateSearch.cs` (`ExistsWithAll`, `CheapestSlate`, `IsFullSlate`). The seat check itself: `SeatModel.cs`,
  `SeatCheck.cs`, `SeatSeeds.cs`, `LpModel.cs`, `SeatSolver.cs`; the seat decisions are in the charter's "Seats".
  Real-data databases: `C:\ProgramData\TermPoint\` (GT, UOFT, UVIC; the UBC demo through `TERMPOINT_ACCESS_MEASURE_DB`, see CLAUDE.md). Real-data tests:
  `GuidanceRealDataTests` (opt-in with `TERMPOINT_GUIDANCE_SWEEP=1`). For timing, write a throwaway probe test with
  step timers (removed before commit): it is quicker than the sweep (see "Layer 4 findings"). The usability check goes on alongside: "On screen (2026-12-15)" at the end of this file holds what it
  changed. Screen code: `ViewModels/GridView/GuidanceRouteViewModel.cs` (route bar, "Also fix" box, the map:
  `ShowMap`/`HideMap`, workers, drop), `ViewModels/Access/GuidanceText.cs` (wording; approved lines are marked),
  `Services/Access/Guidance/RouteSession.cs` (one route's state; the after-drop sequence), the map and route hooks in
  `Views/GridView/ScheduleGridView.axaml.cs` (`RedrawSpotLayer`, `HoverMap`, `OnMapKeyDown`, `UpdateRoute`, release),
  `ScheduleGridViewModel.CommitMeetingDrag` (swap save) and `StartRoute`. Screen tests: `GuidanceRouteViewModelTests`
  (drives the view model over a temp database), `GuidanceAlsoFixTests`, `GuidanceDropSpotTests`.
- **For seats, signups and quiet notes (built 2026-12-11 and 12):** the charter's "How students get their sections" and
  "Seats" (the decisions), then `Services/Access/Guidance/Seats/` in this order: `SeatModel.cs`, `SeatCheck.cs` (its
  class remarks say why outside students are left out of the LPs), `SeatFacts.cs`, `TypicalSignup.cs`,
  `SignupSimulation.cs`, `SeatState.cs`, `SeatMemo.cs`, `SeatHarm.cs`; then `OutsideExposureFinder.cs`,
  `InsideExposure.cs`, `ExposureFinding.cs` and `Improvement.cs`. Stored settings: the
  watch's tag (`Models/SchedulingEnvironmentValue.cs`, beside `WatchMultiCampus`), `Services/Access/AccessWatch.cs`,
  `AccessSeatSettingsRepository.cs`, `SeatRules.cs`. Tests: `GuidanceSeatTests`, `GuidanceSeatOracleTests`,
  `GuidanceTypicalSignupTests`, `GuidanceSeatHarmTests`, `GuidanceSeatProblemTests`, `GuidanceOutsideExposureTests`,
  `GuidanceInsideExposureTests`, `GuidanceInsideExposureOracleTests`, `GuidanceImprovedTests`,
  `AccessSeatSettingsTests`. The trial tool `tools/RegistrationSafetySpike/` is evidence only now.
- **The charter** (link above), in full. Principle 12 is the top priority; "How we'll know it's right" sets the four
  test layers; principle 8 says a route is ordinary edits (no draft copy, no new write path).
- **What users see:** `designs/wireframes/access-guidance-range-r1.html` (static, 2026-12-11): every kind of line on
  the watch cards, the map's bar and the route panel, each led by the agreed problem names. The engine must produce
  the data behind every line there (for example a seat shortage's cause, the bad-year figure).
- **The wireframe** `designs/wireframes/access-route-r2.html` (round 2, real UBC data, commit 09514d8). Its script is
  the working prototype; the engine is between `==ENGINE==` and `==UI==`. In reading order:
  - the slate search: `ctx`, `exists`, `existsFix`, `stranded`, `fewest` (fewest moves, iterative deepening);
  - narrowing: `narrowings`, `newNarrow`, and the long comment above `narrowings` on demand versus seats;
  - a route's baseline and "worse": `baseFacts`, `worseThanRaw`, `everyFixStranded`, `harmItems`;
  - the watches a move is judged against: `judgedWatches`, `worseList` (every watch of a moved section);
  - the map's ranks: `stage1`, `stage2`, `findSwap`, `repairFor`, `roomFor`, `newIClash`;
  - the from-scratch check after a drop: `promiseOf`, `verdictCheck`, `endDrag`;
  - the "Why" lines: `narrowWhy`, `whyApart`, `noHelpWhy`, `blockersOf`;
  - caches: `graphKey` / `graphMemo` (keyed by a watch's clash graph) and `noCache` (set during the check).
- **The 1.2.5 Access engine it builds on** (`src/TermPoint/Services/Access/`; pure and static, decision D29):
  `SlateSearch.cs` and `ComponentGroup.cs` (slates, existence with a section fixed, used sections), `CampusRule.cs`,
  `OverlapPermits.cs`, `SectionOverlap.cs` (shared weeks), `AccessAnalyzer.cs` and `Analysis.cs`, `FewestMoves.cs`,
  `MoveRanking.cs` (`EffectOn`), `AccessChanges.cs` (`Compare`, `WhatIf`, `UsableSectionIds`), `Proposal.cs` and
  `AccessInputs.cs` (the what-if layer), `StrandedReasons.cs` and `AccessReasons.cs` (reasons as data),
  `AccessState.cs` (the one stateful service). Instructor clashes: `Services/InstructorConflictService.cs`.
- **The grid and undo it plugs into:** `ViewModels/GridView/MeetingDragSession.cs`, `Services/MeetingMover.cs`, the drag
  what-if in `ScheduleGridViewModel.cs` (`DragAccessLines`), `Services/SectionHistory.cs` (`Record`, `UndoTo`),
  `ViewModels/GridView/SectionContextMenuViewModel.cs` (where "Don't suggest moving this" lives today).
- **Wording and the Access tab:** `ViewModels/Access/AccessText*.cs`, `AccessTabViewModel.cs`,
  `AccessWatchDetailViewModel.cs`, `Views/AccessTabView.axaml`.
- **Tests to build on:** `AccessTestKit.cs`, `AccessMockSemester.cs`, `AccessDragWhatIfTests.cs`,
  `AccessFewestMovesTests.cs`, `AccessEngineMeasurementTests.cs` (times the engine on a copy of the UBC demo database).
- `release_state/1.2.5/access-analyzer/NOTES.md`: the 1.2.5 engine's shape ("Piece C: engine shape"), and the history
  behind guidance ("Balance without capacities", "Enough seats", the placement-map section near the end).
- **For the engine steps** (after the engine plan below): `Services/MeetingMover.cs` (which meetings move, legal
  starts), `Services/RoomConflictService.cs`, `Services/InstructorConflictService.cs` and `Services/DraftConflictCheck.cs`
  (what counts as a clash), and the knot probe `release_state/1.2.5/access-analyzer/probes/AccessKnotProbe.cs.txt`
  (a C# start on the deeper fewest moves).

</details>

<details>
<summary>Order of work (approved by Greg, 2026-12-10)</summary>

Engine first, with tests; then the map; then the route panel. Each stage is usable and testable before the next
starts. Opus plans and reviews; Sonnet codes.

**A. Engine** (new pure, static classes beside the 1.2.5 engine; nothing stored).
1. *Engine plan.* Map each wireframe function onto the C# engine. Expected reuse: `SlateSearch` for the slate search
   (it already has the campus rule, which the wireframe lacks, plus permits and shared weeks); `FewestMoves` for the
   fewest moves (today it stops at two split moves; the wireframe goes deeper); `AccessChanges.Compare` as the model
   for "worse than at the start"; `Proposal` and `AccessInputs` to judge a move without writing; `StrandedReasons` for
   the "Why" lines; `InstructorConflictService` for new instructor clashes. New: narrowing, spot verdicts, swaps,
   repairs and room, the clash-graph cache, the route's starting facts. Greg OKs the plan.
2. *Hand-built cases first* (test layer 1), one per idea: the charter's list of thirteen ("How we'll know it's
   right"), each with a known answer.
3. *Starting facts and "worse"*, judged against every watch of a moved section.
4. *Narrowing*, sister sections together, without the wireframe's 12-section limit (or with a limit that says so).
5. *Spot verdicts*: solved, swap, one more move, fixes with new problems, worse, harms nothing.
6. *The from-scratch check*, with no caches; then a brute-force version on small random timetables that the fast
   engine must agree with (layer 2), and must-hold rules (layer 3: undo restores exactly, order of working doesn't
   matter, renaming or shifting the week changes nothing).
7. *Real data from several institutions* (layer 4), for speed and surprises, never tuned to.

**B. The map.** Colours over the grid while a meeting is dragged (same drag as today), worked out off the UI thread
and cancelled when the pointer moves on, the spot under the pointer first; spots not yet worked out say so. Legend and
bar wording approved by Greg before coding. After each drop the engine's check runs; a disagreement is shown plainly.
A swap drop is two moves recorded as one undo step. Read-only mode: look only.

**C. The route panel.** Ways in: "I need to move this" on the grid's and the section list's right-click, and "I want
to fix this" on a watch's problem. The problem list, one flat list per watch, each problem with its "Why" (a stranded
section's names the blocking part: see "Decisions and why", 2026-12-14). The trail is the undo history since the
route began ("back to here" is undo to that step); ways out: done, stop here, back to start; a save ends it. "Not
that" replaces 1.2.5's "Don't suggest moving this" (a separate backlog line removes the old one).

**Production risks to watch:** moves must go through `SectionHistory.Record` like a drag, so there is no new write
path (`SectionWritePathTests` will catch a new one); a swap is two section writes in one step; the map's work must
never block the UI; nothing is stored, so `MinimumVersionToWrite` is expected to stay No. The four rules for the
shared database are unchanged: a route is unsaved work like any other.

</details>

<details>
<summary>Engine plan (step 1, Opus, 2026-12-10; approved as proposed by Greg the same day)</summary>

**Shape.** New classes go in `Services/Access/Guidance/` (namespace `TermPoint.Services.Access.Guidance`), so the
trial stays in one folder and can be dropped or merged whole. They follow the 1.2.5 engine's rules (D29): pure and
static or immutable records, data only (sections, ids, kinds), no sentences. Wording goes in a UI-side
`ViewModels/Access/GuidanceText*.cs` at the map and panel steps, with Greg approving it. Everything works on immutable
`AccessInputs`, so a press's map can run on the thread pool with a cancellation token, like today's drag what-if.

**Reused as they are:** `AccessInputs` with `Proposal` (a spot is a proposal: the moved section's copy with its new
meetings); `SectionOverlap.Conflicts` (weeks and permits); `CampusRule`; `ComponentGrouping.Build` (a missing component
makes a watch Incomplete); `AccessWatch.FromTag` (an unwatched tag's "check this too"); `SlateSearch`'s `Exists`,
`ExistsWith`, `ExistsForCourses` and `Count`; `StrandedReasons` and `AccessReasons` for why a section is stranded;
`MeetingMover` (which meetings move together, legal starts); `AccessEngineMeasurementTests`' pattern for real data.
1.2.5's `FewestMoves`, `MoveRanking` and `AccessChanges` are left alone: the Access tab keeps working as it does, and
`AccessChanges.Compare` is the model for "worse than at the start", not the code.

**Extended (shared 1.2.5 code, additions only, its own tests guard it):**
- `SlateSearch`: several sections freed at once (today one), a section replaced by its moved copy (recomputes that
  section's row of the compatibility matrix only, which is what makes a spot cheap), and a slate holding several fixed
  sections (the wireframe's `existsFix`, for narrowing). A freed section keeps its campus, as `WithFree` does today.
- `InstructorConflictService` and `RoomConflictService`: a structured pair test beside the existing text, so the map,
  the section cards and the editor's `DraftConflictCheck` agree on what a clash is.
- `SectionListViewModel.CloneSection` moves to a shared static the engine can call (a spot needs a copy of the section
  with new meetings; the engine must not reach into view models). Copies are judged and dropped, never saved.

**New, mapped from the wireframe** (functions between `==ENGINE==` and `==UI==`):

| Wireframe | App class | What it does |
|---|---|---|
| `smallestKnot`, `smallKnots`, `fewest`, `combos` | `DeepFewestMoves` | Fewest moves past two (smallest knot first, deepening to 5, every best plan up to a cap). A port of the wireframe and the 2026-12-08 knot probe (`release_state/1.2.5/access-analyzer/probes/AccessKnotProbe.cs.txt`), freeing sections with the campus rule kept |
| `factsOf`, `baseFacts`, `everyFixStranded`, `usableAfterFix` | `WatchFacts` | One watch at one state: full slate or not, stranded, moves needed, sections every fix strands, narrowing. The route's starting facts are this at the route's start |
| `narrowings`, `newNarrow` | `Narrowing` | Fair share per pair of parts, sister sections together. Max flow instead of trying every subset: exact for any part size, so the 12-section limit goes |
| `worseThanRaw`, `harmItems`, `newLatent` | `WatchHarm` | What a state has that the start didn't: no full slate, newly stranded, more moves, a new every-fix section, new or deeper narrowing. Compared with both the start and now, so "worse still" shows |
| `judgedWatches`, `worseList`, joining in `record` | `RouteScope` | The route's watches plus every watch of a section changed since the route began, found by comparing the start with now (no hook on edits, so it survives undo, card edits and reloads) |
| `declaredProblem` … `lostProblem`, `watchProblems`, `factor`, `problemConflicts`, `fixedOf` | `RouteProblem`, `WatchProblems` | The flat problem list per watch, each with the sections that could move, and whether a state fixes it |
| `analyze` | `RouteAnalysis` | The route as the timetable is now: what is worse, whether the root is fixed, the current problem, the finish line. Recomputed from scratch after any change |
| `placementsOf` | `Placements` | The spots a pressed meeting can go: the app's drag rules (meetings sharing a start move together and keep their days; one meeting alone may change day) at the legal start times for its length |
| `stage1`, `stage2`, `cleanAfter` | `SpotJudge` → `SpotVerdict` | A spot's rank (solved, swap, one more move, fixes with new problems, worse, harms nothing) and the facts behind it |
| `swapCands`, `findSwap` | `Swaps` | Trading one meeting with any section's meeting at the same day, start and length, checked against every watch of both |
| `repairFor`, `roomFor`, `solvingNow`, `roomMovers` | `Repairs`, `MakingRoom` | "One more move": a single further move that puts it right, or that opens a new solved spot for another section |
| `newIClash`, `iclashSince` | `NewClashes` | Instructors (and rooms, if Greg agrees) newly double-booked by a move |
| `graphKey`, `graphMemo`, `memo`, `sig` | `SpotCache` | Results keyed by the moved section's clash row in each watch. One cache per press and state, never carried across states (the wireframe's cross-step cache gave one of its three bugs) |
| `promiseOf`, `verdictCheck`, `noCache` | `VerdictCheck` | After a drop, everything worked out again with no cache, compared with what the map promised; the differences as data |
| `blockersOf`, `whyApart`, `narrowWhy`, `noHelpWhy` | `GuidanceReasons` | The "Why" facts; stranded sections reuse `StrandedReasons` |

Not engine: the route's trail and back-to-here are `SectionHistory` (the route panel step); the background order,
time budget and "not worked out" are the map's scheduler (the map step); wording helpers (`narrowText`, `compactLabels`) are `GuidanceText`.

**Fixes to the wireframe built in:** the campus rule; no bit masks over sections or parts (course sets stay within
`AccessAnalyzer.MaxCourses`, 30, and a larger watch is "not checked"); worse still; spots as the app's drag makes
them; an Incomplete or too-large watch is "not checked", never counted as harmless (principle 9).

**The thirteen hand-built cases become `GuidanceCaseTests`** (layer 1), one test per case. Each builds a small
timetable with `AccessTestKit` (plus new builders for instructors, rooms, permits and a route), asserts the engine's
data (ranks, harm kinds, sections named), never wording, and also runs `VerdictCheck` to confirm the promise holds.
1. *Two lectures, six labs:* one lecture reaching 2 labs gets a narrowing (needs 3); with one lecture, an unreached lab
   is stranded, not narrowing.
2. *Shared labs:* three lectures, six labs; 101 and 102 reach the same three. Each passes alone; together they're short.
3. *Un-stranding a lab:* freeing a stranded lab harms nothing and adds no narrowing (the GEOE-Y3 bug), and its seat counts.
4. *A swap:* moving A alone clashes, trading with B fixes it, so the spot is a swap; not offered when it harms B's watch.
5. *An instructor clash:* a spot that fixes it but double-books the instructor is never solved; one that doesn't fix it
   is worse, never blank; a clash that already existed blocks nothing.
6. *Every-fix stranding:* with no full slate, a lab every fix strands is listed at the start and blamed on no spot; a
   spot adding another such lab is harm (the CIVL301 101 case).
7. *Odd and even weeks:* odd and even meetings at one time don't clash; a moved meeting keeps its weeks.
8. *No time:* a section with no time is never moved or stranded by time, and counts as a seat.
9. *Permitted overlaps:* a spot that overlaps only a permitted partner is harmless; taking the permit away during a
   route shows as a problem.
10. *The campus rule:* a move that clears the time clash but leaves the campus split doesn't fix it.
11. *A part of more than 12 sections:* two lectures and fourteen labs; the narrowing is found.
12. *A watch the route didn't start with:* moving a section also in W2 ends W2's full slate, so the spot is worse, not
    blank, and W2 is checked from then on, measured from the route's start.
13. *Worse still:* a watch already worse (one lab stranded) gets a second lab stranded; that spot shows harm.

**Written 2026-12-10** (the hand-built cases step): `src/TermPoint.Tests/GuidanceCaseTests.cs`, sixteen tests (cases 1,
4, 5, 6, 9 and 10 have an a and a b), each skipped with the name of the step that makes it pass (`GuidanceSteps`); the
timetables and expected answers in that file are now the spec, and each test's doc comment says the idea in a sentence.
`GuidanceKit.cs` holds the builders (watch, instructors, room, permit, route, spot) and `Judge`, which always runs
`VerdictCheck` after a verdict, so every spot a case judges also tests the promise. The engine's outlines (records,
enums and signatures, every body throwing "Not built yet") are in `src/TermPoint/Services/Access/Guidance/`. Exact ranks
are asserted only where the rank is the point (swap, solved, an instructor clash, worse vs. harms nothing); elsewhere
the tests assert what is fixed and which harms appear, so the one-more-move search can rank as it finds.
**Starting facts built 2026-12-10** (Opus brief, Sonnet code, Opus review): `WatchSearch` (one watch grouped and
searchable, with sections freed), `DeepFewestMoves`, `WatchFacts` (narrowings left empty for the narrowing step),
`WatchHarm` (`Since`, and `New` for "worse still"), `WatchProblems` (with `IsFixed`), `RouteScope`, `RouteStart`,
`RouteAnalysis`, `RouteProblem.Declared`, `PlacementGrid.Weekdays`; `SlateSearch` gained `WithFreed`, `ExistsForGroups`
and `GroupCount` (additions only). Cases 6a and 9b run and pass; `GuidanceFactsTests` (62 tests) covers each rule,
including agreement with 1.2.5's `FewestMoves` on 300 seeded random timetables. Outline changes: `RouteProblem` has
`MovesNeeded` (for "fewer moves" fixes); `RouteAnalysis` has `WorseProblems` and takes the watch the user picked when
several are worse (none picked: `Current` is null and the panel asks, as in the wireframe).
**Narrowing built 2026-12-10:** `Narrowing.Find` is exact at any size by max flow (source → each demand section with
capacity b, → each seat it shares a full slate with, unbounded, → sink with capacity a; worst value = b·|A| − max flow;
the worst set is what the source still reaches, the smallest such set), compared exactly in integers. `SlateSearch`
gained `ExistsWithAll` (additions only). Facts carry narrowings, harm treats a pair as unordered (the short direction
can flip), and Narrowed problems list S, then the out-of-reach sections, then any section whose move alone clears it
(as the wireframe). Cases 1b, 8 and 11 run and pass; `GuidanceNarrowingTests` compares every field of every finding
with a literal subset-enumerating oracle on 400 random timetables.
**Spot verdicts built 2026-12-10** (Opus brief, Sonnet code, Opus review): `Placements` (the app's drag rules at the
legal starts for the meeting's length), `Spot.ApplyTo` (laid over the inputs' own proposal), `NewClashes` (instructor
and room clashes a move adds, via new pair tests on the two conflict services), `SpotJudge` (ranks as the wireframe's
`stage1`/`stage2`, plus `FurtherMove`: the repair or room-making move behind One more move, so the claim can be
tested), `SpotCache` (facts keyed by the moved sections' clash rows per watch; refuses another state), `JudgedState`
(a state holds only its moved copies and builds the timetable lazily) and `VerdictCheck` (from scratch). Harm is
measured against the timetable now (`WatchHarm.New`), so a spot is blamed only for harm it adds or deepens. A swap or
further move never goes through a section in a watch that isn't checked, unless the verdict already names that
watch. `SectionListViewModel.CloneSection` moved to `Section.Clone()`. All thirteen cases pass; `GuidanceSpotTests`
(35 tests) checks every verdict of 40 random timetables against `VerdictCheck`. Speed on small timetables: about 4 ms
a spot uncached, and a shared cache is about 6.6 times faster; real semesters are measured in the real-data step.
**Exact fit and shared built 2026-12-11** (now called inside exposure: the names below became `InsideExposure`,
`WatchFacts.InsideExposures` and `GuidanceInsideExposure*Tests` on 2026-12-12) (Opus brief, Sonnet code, Opus review):
`Narrowing.FindAll` adds, for each
pair with no narrowing, the trapped pairings (max flow from every seat with the demand sizes, then strongly connected
components of the leftover network; slack means none), each described from the smaller side and merged into
`ExactFitFinding`s; `FlowGraph` moved to its own file. `WatchFacts.ExactFits`, `HarmKind.ExactFit` (not counted
where the baseline narrowed that pair), `RouteProblemKind.ExactFit` (fixed when the pair has neither). The
note-or-problem switch was `WatchHarm.ExactFitIsHarm` (removed with the engine step: exact fit is now a quiet note, see
"Seats, signups and notes built" below). Tests: `GuidanceExactFitTests` (Greg's two drawings, two
lectures/six labs, slack, narrowed, the GEOE-Y3 shape, spots, problems), `GuidanceExactFitOracleTests` (400 random
timetables against a force-one-unit max flow written separately), `GuidanceExactFitCountTests` (real data, reports
only). `Problems_Narrowed_OptionsAreSThenOutOfReachThenFixers` now expects the exact fit its timetable has. 144 Guidance
tests pass. **UBC count:** 2 of 61 checked Engineering watches (ENPH-Y3: MECH260 101's only discussion T1A is open to
102; MANU-Y3: MANU386 L1B's only MECH463 tutorials are open to L1A) and 2 of 29 Science watches. The default UBC demo
path (`DEMO\Test-TT.db`) is missing on this machine; set `TERMPOINT_ACCESS_MEASURE_DB` to `DEMO\FAS-TT.db`.
**Trial run of the full registration test, 2026-12-11** (Sonnet, `tools/RegistrationSafetySpike`, Highs.Native
1.15.1, plus one `InternalsVisibleTo` line in `src/TermPoint/AssemblyInfo.cs`; report kept in
[probes/registration-safety-spike-2026-12-11.txt](probes/registration-safety-spike-2026-12-11.txt)). One
mixed-integer solve per watch, and the split version beside it. All six worked examples (Greg's drawings, results 4–6)
come out as proven; whole and split agree on every watch; no contradiction with narrowing or exact fit. **Speed:** 90
UBC watches (FAS and FOS demo databases) in 9 s; slowest 2.2 s whole, 0.7 s split; at most 380 slates (UBC watches
are small; other institutions untested). **Finding:** 20 of 90 watches are unsafe in the worst signup order, losing
17–50% of the cohort; narrowing and exact fit flag only 5 of them. Typical gap shape: two sections of one part with
some options of their own and some shared (an incomplete block), where the first section's students take the shared
options. The 70 safe watches are all cograph all-clears. **Caveat:** worst order and equal shares; real signups are
more random, so real losses are likely smaller.
**Typical signups, same day** (`--typical`; report in
[probes/registration-safety-typical-2026-12-11.txt](probes/registration-safety-typical-2026-12-11.txt)): random
orders, cohort of 120–140, 2000 runs per watch with students taking any open full week (A) and 500 picking part by part
while looking ahead (B). Safe watches never lost anyone. Every unsafe watch still loses students on average: A's mean
1–42% (12 of 20 over 5%), B's a little lower (10 over 5%). The worst are the narrowed MECH-Y2 (no fair split at all, so
much of its loss is unavoidable) and the four exact-fit watches (about 23%: half of 102's students take 101's only
option). So the worst case is not just alarm: under equal shares and free registration the losses are real. Not
separated yet: loss no placement could avoid (no fair split of whole slates) versus loss caused by signup order; one
LP gives the best possible seating.
**MECH-Y2 explained** (`--explain`; [probes/mech-y2-explain-2026-12-11.txt](probes/mech-y2-explain-2026-12-11.txt)):
its five narrowings are one squeeze seen from five pairs. MECH224 101 (Mon, Wed 11:00) overlaps MECH221 T1A and T1B,
so its students can only take T1C; T1C (Mon, Tue, Thu 14:00) shares the 14:00 hour with the afternoon labs and
MECH226's discussions, so it fits only lab L1A and discussion T0A. Half the cohort is funnelled into one week whose
sections hold a quarter: best placement 75%, worst order 50%, typical about 42% lost. MECH224 1RM has no time, so the
equal split between 101 and 1RM is a guess that matters a lot here.
**But probably not real (Greg asked for the charitable reading, 2026-12-11):** every MECH221 section and MECH220 101
carry the scraper's "Time varies" tag: UBC's site shows "Varies" for their time. Its public feed still stores one
time and a day list per section, and the scraper wrote that time on every listed day (checked for MECH221 against
`courses.students.ubc.ca/jsonapi`, 2026-12-12: days, times and dates match the demo data exactly). The days are UBC's;
the time is the one the site won't show. Nor are the weekly amounts real (Greg, 2026-12-12): the calendar's hours code
for MECH221 is [11-2-1], 11 lecture, 2 lab and 1 tutorial hours a week, against the stored 5 lecture hours, 2 or 8 lab
hours and 3 or 4 tutorial hours. So invented times should take a section's weekly hours from its course's hours code
(the scraper already reads it), not from the stored time times its days. **All 50 checked** the same day
([probes/time-varies-hours-check-2026-12-12.txt](probes/time-varies-hours-check-2026-12-12.txt), from
`probes/time_varies_hours_check.py`, the scraper's rule for which part a section is): 30 match their code exactly,
so for them "varies" means only the time of day; 4 topics courses have no code (BMEG400Q, ELEC400O, MECH410G,
MECH410Q); 16 are off. MECH 2 is most of it: MECH221's lecture stores 5 h against 11, labs L1B–D 8 against 2,
tutorials 3–4 against 1; MECH220 stores 15 h a week for weeks 1–4 against 1-3-3 (a compressed practicum, so a weekly
code doesn't map). Project courses: ENVE401 (lecture 3 against 2, studios 8 against 4), MINE491 (8 against 2),
MANU430 L0B (2 against 4), IGEN330 (lecture 2 against 1, lab 2 against 4), IGEN230 and ENPH459 (2 against 1). Three
lectures look like a tutorial hour folded in or 80 minutes on three days: CPEN416 and MECH460 (4.5 against 3),
CHBE352 (4.5 against 4). Every clash behind the squeeze involves a MECH221 section. 50 of the 561
Engineering demo sections carry the tag (none in Science). So real-data verdicts resting on "Time varies" sections
are not trustworthy: set such watches aside or label them. Even if the clashes were real, managed enrolment copes
with unequal sizes: worked by hand, it fits with MECH224 101 at a third of the cohort and no section more than a third
over an even share. Idea for managed departments: "fits if no section runs more than X% over an even share", one LP,
as the counterpart of the shut-out number.
**Time varies: invented times (Greg, 2026-12-12).** Asked "no time, or set their watches aside?", Greg chose
neither: a special project, worked through together, to invent a sensible spread of times for those sections, so the
demo is reasonable data of UBC's complexity without claiming UBC's exact times. Facts (Winter Term 1 CSV): 50 of 561
sections carry the tag; 28 of 75 program tags include one; 23 clash with nothing in their own programs today
(BMEG400Q, CHBE201 ×3, CHBE263 ×2, CHBE352, CIVL432, CIVL435, CPEN491F, ELEC402, ELEC491F, ENPH459, ENPH479,
IGEN230, IGEN330 ×2, IGEN450, MECH220, MECH221 101 and L1A, MECH410G, MECH431). The 27 that clash fall in four kinds:
a course's own parts overlap (CHBE453, CHBE454, ENVE401, MANU430 lecture against studio or lab); required courses in
a fixed program-year (MANU231/261 in MANU-Y2, MINE491 against MINE402/432, ENVE401 against EOSC329, MANU430 L0A
against MECH491, CIVL303 T1A against CIVL315, ELEC494 L1A against ELEC471); electives against other electives
(CHBE476, CPEN416, ELEC400O, MECH410Q, MECH460: normal at UBC); and the MECH 2 block (MECH221's labs and tutorials
against each other, MECH224 101 and MECH226's discussions). Term 2 has 54 such rows, and the anonymized MountainView
file 50, for later.
*Rules (as used for the draft):* (1) keep weeks, instructors and section type; weekly hours come from the calendar
hours code where there is one, else the stored amount; a course running only part of the term fits its term's hours
into its weeks (MECH220, weeks 1–4: 3 lecture hours a week); meetings fall on UBC's listed days, using fewer of them
or shorter meetings where the code asks for less; (2) UBC's standard starts, and a day may differ from the next,
which is what "varies" means; (3) leave alone the ones that clash with nothing, students or teachers, and match their
code; (4) second-year programs as cohorts, third year and up all-fit (Greg, 2026-12-12): no invented section clashes
with anything in its program tags, electives included; (5) no teacher in two places; sections of one course with the
same teaching team may overlap (team teaching), and identical sections sharing a team meet together (CHBE453 with
CHBE454, as UBC's stored times already had them); (6) changed sections keep UBC's "Time varies" tag and gain
"Invented time"; (7) a hand-made table in a script writes a new CSV beside the original; originals untouched.
**Draft, 2026-12-12 (awaiting Greg's review):** `probes/time_varies_invent.py` holds the table and writes
`C:\ProgramData\TermPoint\DEMO\UBC_Engineering_WinterTerm1_import-oddeven_tagged_invented.csv` (584 rows, the same
561 sections). 36 changed, 14 kept UBC's time; before and after:
[probes/time-varies-invented-table-2026-12-12.txt](probes/time-varies-invented-table-2026-12-12.txt); checks:
[probes/time-varies-invented-2026-12-12.txt](probes/time-varies-invented-2026-12-12.txt). Every changed section has
its code's hours; no teacher overlaps except the co-scheduled pairs; the only clashes inside a program tag are MECH 2's
cohort design. Program-years with a full slate: CHBE-Y4, CHML-Y4, CIVL-Y3, CPEN-Y4-TE, ELEC-Y4-BIO, ENVE-Y4, MANU-Y2,
MANU-Y4 and MINE-Y4 go from none to at least one; CHBE-Y4-TE, ELEC-Y4-TE and MECH-Y4-TE stay at none because of
electives that keep their real times. *MECH 2 (weeks 5–15):* lecture T 9–12, Th and F 8–12 (11 h); cohort A = lab M
15–17, tutorial Th 13, discussion W 14; B = lab T 14–16, tutorial M 15, discussion Th 14; C = lab W 15–17, tutorial
Th 14, discussion M 14; D = lab Th 14–16, tutorial W 15, discussion T 14. Each lab or tutorial sits on another
cohort's day, so 42 of the 64 mixes fit and every same-letter cohort does. Its teachers' other courses (MECH224,
MECH260, MECH360 on M and W mornings and early afternoons, ELEC205) shaped it. **Imported by Greg** into
`DEMO\FAS-TT.db` the same evening (checked on a copy: 561 sections, the 36 tagged "Invented time" with the drafted
meetings). The real-data tests (`AccessEngineMeasurementTests`, `AccessDragWhatIfMeasurementTests`,
`GuidanceInsideExposureCountTests`) take it through `TERMPOINT_ACCESS_MEASURE_DB`. **Rerun on it 2026-12-12, all 3
passed:** no watch has a narrowing (MECH-Y2 had five), MECH-Y2 has 336 full slates, 70 of 77 tags have a full slate,
2 inside exposures remain (ENPH-Y3 with MECH260, MANU-Y3 with MANU386 and MECH463), drag what-if median 0.42 ms and
max 14 ms. **For step 3:** every watch together took 63 ms, then 43 ms on a second run, against the 30 ms budget
(1.2.5 measured 16–25 ms); the worst is GEOE-Y3, about 14 ms, almost all in marks, and GEOE-Y3 has no "Time varies"
section, so the invented times are not the cause. `UBC\FAS-TT.db` (stand-in times) is no comparison: only one of its
tags covers sections. The probe that splits code from data: the same measurement on master's code with this database.
**Seats, signups and notes built 2026-12-11** (the engine step; Opus plan approved by Greg, Opus briefs, Sonnet code
in parts a to e, Opus review). All of it in `Services/Access/Guidance/` and `Guidance/Seats/`, pure and static:
- **(a) Stored settings:** a watch's tag carries `WatchStudentsChoose` and `WatchStudents` (written only when set);
  `AccessWatch` reads them; `AccessWatchToggler.SetStudentsChoose` / `SetStudents`. The overage is one row in
  `AppConfiguration` (`AccessSeatOveragePercent`, 0 to 100, default 0) through `AccessSeatSettingsRepository`.
  `AccessInputs` takes `SeatRules` (overage, default capacity): `CapOf` (section, else course, else the default),
  `SeatsOf` (whole seats with overage, rounded down), `SectionsOfPart`.
- **(b) Exposure off as harm** (then called exact fit): its harm kind, problem kind and switch are gone;
  `WatchFacts.InsideExposures` stays. `OutsideExposureFinder` makes the quiet notes outside the watch (inside ones
  come from `InsideExposure`, part f): a full-slate
  group's usable sections U, in a part that has sections outside U, which the watch depends on (one section without
  a size; with a size, U's seats at most its students) and which another watch, or outside students, can take while
  having other options.
- **(c) Seats:** `SeatModel` (the counted watches, their slates, the parts and their outside students, the groups of
  watches sharing a part), `SeatCheck` (HiGHS LPs: fewest extra seats alone per watch, together per group, shared =
  together less the alone ones; the cause: course smaller, stranded, else bottleneck), `SeatFacts`, `SeatSolver`
  (null in the browser build). `GuidanceSeatOracleTests`: 220 random timetables seated by brute force in whole
  students agree with the LP rounded up, so no integer solve is needed.
- **(d) Typical signup:** `TypicalSignup`, `SignupSimulation`, `StableRandom`: 500 runs; each student's arrival and
  choice come from a hash of their own key and the run number, so the same timetable always gives the same numbers
  and a move changes nothing for groups it doesn't touch. Mean and bad year (95th percentile). Harm when the mean
  rises by one student (seats) or one in a hundred (even shares, cohort a multiple of the parts' section counts, at
  least 100). Students of unticked watches and outside students sign up at random too. Speed: 6 watches of 300
  slates, 40 students each, 500 runs in 75 ms. Greg's open drawing: 12.4 of 100 left out typically, 17 in a bad year;
  closed: 0.
- **(e1) Wiring:** `SeatState` (seats, signups, exposures of one timetable), `SeatMemo` (a group a move doesn't touch
  is never solved or simulated again), `SeatHarm` (`Since`, `New` "worse still", `Unchecked`, narrowing dropped for
  watches counted in seats). `Harm` gains `SeatShortage`, `RegistrationRisk` and `Basis` (times, seats, even
  shares; narrowing is even shares). `SpotJudge`, `VerdictCheck` (from scratch, no memo), `RouteAnalysis` and
  `SpotVerdict.Notes` (new exposure of a ticked watch; never changes the rank) use them. The random verdict check
  with sizes, caps and ticked boxes (12 seeds, 1,669 spots) produced 68 seat shortages, 34 registration risks and 29
  notes, and `VerdictCheck` agreed on every spot.
- **(e2) Problems:** `RouteProblemKind.SeatShortage` with its cause. `WatchProblems.Of(inputs, watch, seats, watches)`:
  for a watch counted in seats, no Bottleneck (Narrowed) problem; an alone shortage's options come from its cause
  (stranded: the Stranded problems' options; bottleneck: the narrowing's options, or when there is no narrowing, the
  short sections of the best seating and every timed section of their parts; course smaller: none); a shared one is
  on every member's list (the short sections, then sections a member can't use in their parts). `IsFixed`
  recomputes the seat check. `SpotCache.Fixes` keys a shared problem by every watch of the route (a watch outside the
  group can join it). Tests: `GuidanceSeatProblemTests`.
- **(f) Exposure rename and inside notes, (g) Improved** (2026-12-12): see "'Exposure' everywhere" under Decisions.
  `SpotVerdict.Improved`: the verdict's timetable is better than now for access (`Improvement.InWatch` and `InSeats`:
  the harm comparison run from there to now; clashes don't count), worked out for every rank and verified by
  `VerdictCheck`. The screens read it: "improved" when true, "unchanged" when not. A must-hold rule in the random
  verdict checks: on a route from a watch's problem, every Solved or Swap spot is Improved (it caught the seat test
  building problems without seats, so a counted watch got a Bottleneck problem the app never shows). Tests:
  `GuidanceImprovedTests`.
**Layer 2:** `GuidanceOracle`, a slow and obvious version in the test project (list every slate, try every set of
moves, every subset for narrowing, work everything out after each move), against `SpotJudge` on seeded random
timetables shaped to reach what real data lacks (big parts, odd weeks, no times, permits, two campuses, shared
instructors). A failure prints its seed. **Layer 3:** `GuidanceRuleTests` on the same timetables: undo restores the
facts exactly, a solved drop leaves no new problem, un-stranding never adds narrowing, the order spots are worked out
changes nothing, renaming sections or shifting every time changes nothing.
**Layers 2 and 3 built 2026-12-12** (Opus plan and the shared generator `GuidanceRandom`, Sonnet code, Opus review). No
disagreement and no engine bug found. *Layer 2:* `GuidanceOracle` (partial files `GuidanceOracle`, `…Harm`, `…Seats`,
`…Route`) restates by brute force, from the doc comments: slates, fewest moves (every set up to 5) and every-fix over
all plans, narrowing (subsets) and inside exposures (its own max flow), `WatchHarm.Since` and `New`, clashes,
`IsFixed`, `Improvement`, seat statuses, groups and shortages (whole students), the clean test and the swap search. It
shares only 1.2.5 primitives (overlap, campus rule, a watch's candidates and status, placements, applying a spot), and
judges every watch of the route, not only the moved sections' (one of the engine's shortcuts under test). The
narrowing, inside-exposure and seat oracles moved into it from their own tests. Left out, as Opus proposed to Greg (no
answer yet): registration risk and exposure notes, since 500 random signups can't be brute-forced; `VerdictCheck` still
checks them on every spot. `GuidanceOracleTests`: plain seeds 1–100 and 21 chosen seat seeds (few seeds give seat
shortages), every second spot: 18,509 spots, every rank and every harm kind but registration risk reached, nothing
skipped. Fixes, harms, Improved, not-checked and rank agree; a clean swap the oracle finds must be ranked Swap; a
missed One more move is allowed. *Layer 3:* `GuidanceRuleTests`, 13 tests (each rule plain and with seats; un-stranding
plain only): undo restores facts, seats, problems, analysis and verdicts, and judging never changes the timetable; a
Solved or Swap drop leaves no new problem, worse watch or clash; moving a section stranded at the start never harms
that watch (3,031 checks); a shuffled order with a shared cache gives the same verdicts; renaming sections, shifting
the week an hour and rotating the weekdays change nothing. Time: about 1.5 minutes (oracle) and 1 minute (rules).
**Layer 4:** `GuidanceRealDataTests`, one
per institution's database under `C:\ProgramData\TermPoint\<school>\`, skipped where missing: every spot of every
problem's sections is dropped and checked from scratch (the wireframe's 1,423-drop sweep), times are reported, and a
test fails only on a disagreement, an exception or a runaway press.
**Layer 4 findings (2026-12-13 and 14).** Data: GT ME/NRE Spring (477 sections, 6 tags), UofT Engineering Fall
(1,091, 8), UVic Engineering Spring (373, 4), all with capacities; UBC demo (561, 77, no capacities). GT, UofT and
UVic have only the default legal times (1.5 h and 3 h). Boise Nursing is a CSV, not imported.
*The sweep* (`GuidanceRealDataTests`) on UVic took 7.5 hours and failed on 187 presses, all those shown runaway presses
on ENG-Y1 (ENGR120, 22 lecture sections): median 22 s per press plain, 44 s with seats, worst over 5 minutes. Ranks
looked plausible (40% Solved); seat harms and notes appeared. The report then listed only the first 25 failures, so
a broken promise among the other 162 was not ruled out; it now writes all of them, promises first.
*The probe* (a throwaway test with step timers in `SpotJudge`/`SpotCache`, removed at handoff): one spot of ENGR120 A01 on the
route for stranded PHYS111 B07 took 207 s with a fresh cache, then 3.5–4.5 s a spot. Nearly all of it is the
"One more move" making-room search: 203 s to learn where each of the other 22 options could already go (885 facts
at about 0.23 s), then about 300 trials a spot. The spot's own verdict is 0.1–0.2 s; the check after a drop 0.4 s.
*Why B07 is stranded:* every ENGR120 lecture has a 50-minute Tuesday meeting at 14:30, 15:30 or 16:30, inside B07's
Tue 14:30–17:20 (B08 likewise). Its 23 options are B07 and the 22 lectures; only moving B07 is a sensible fix.
*The shape survey* (`GuidanceRealDataShapeTests`, seconds per school): facts take at most 128 ms and problem lists at
most 1.9 s on every watch, but 9 of the 18 program watches of GT, UofT and UVic have over 20,000 full slates, so the
seat check and signups say "too many slates": UVic ENG-Y1 (2M+) and MECH-Y3 (80k); GT ME-Y1 and NRE-Y1 (2M+), ME-Y2
(449k) and ME-Y3 (24k); UofT ENG-Y1 (2M+), ENGSCI-Y1 (83k) and ENGSCI-Y2 (41k). UBC's largest has 336, which is why
nothing earlier caught it. GT ME-Y1 and NRE-Y1 have stranded sections with no options (not looked into). UofT has no
problems at all. Reports: `%TEMP%\guidance-realdata-uvic.txt`, `guidance-shape-<school>.txt`.

*After dropping One more move (2026-12-14):* the UVic sweep took 1.5 h (was 7.6), no broken promise; judging a
press median 3.8 s plain, 7.2 s with seats (was 22 and 44); 16 presses just over the 20 s limit (ENGR120 A16 to A19,
meeting #2, about 0.45 s a spot); the check after the drop unchanged (about 58 min wall). The 525 One more move spots
became 480 Harms nothing, 42 Fixes with new problems, 3 Worse. Report `%TEMP%\guidance-realdata-uvic.txt` (the old one
beside it as `-before`).
*Where a spot's time goes (probe, 2026-12-14, 36 UVic presses, step timers in `SpotJudge`/`SpotCache`/`WatchFacts`,
throwaway):* plain 87 ms a spot, of which 77 ms is narrowing on ENG-Y1 (`Narrowing.FindAll`, 98 ms a call: the
`together` matrix asks `ExistsWithAll` for every pair of sections of every pair of parts); stranded 6 ms, the fix 2 ms,
swaps 1.5 ms, all else under 1 ms. Seats 183 ms a spot: narrowing the same, plus the seat state 65 ms. ELEC-Y3 and
MECH-Y3 take 1 to 5 ms a spot plain. With seats, ENG-Y1's narrowing is worked out and then dropped as harm (a watch
counted in seats is judged on seat shortage); it is kept only as a shortage's "why" and for inside exposure notes,
neither of which changes the rank. Report `%TEMP%\guidance-probe-uvic.txt`.

*Proof slates for the narrowing check (built 2026-12-14, Greg's go-ahead):* `TogetherNow`/`TogetherHint` remember,
per press, one full slate now proving each pair of sections can be together, and whether one exists that avoids the
moved sections; in a moved timetable a pair whose proof avoids the moved sections needs no search, and a pair with no
such slate now is searched only with a moved section fixed (`SlateSearch.SlateWithAll`, `SameCandidatesAs`,
`Candidate`: additions only). Exact: `GuidanceTogetherHintTests` compares facts with and without it on 90 random
timetables, swaps included, and caught three deliberate mistakes. UVic, per spot: plain 87 to 25 ms (median press
1.8 to 0.75 s; ENGR120 A16 #2 436 to 30 ms a spot; CHEM150 A01 alone 207 to 54); seats 183 to 115 ms.
*Not built: skipping narrowing for watches counted in seats* during the drag. It would save nothing today: ENG-Y1
(over 20,000 slates) is not counted in seats, so its narrowing is real harm. Revisit after column generation.
*What is slow now, with seats:* the seat state, 69 ms of the 115, even for ELEC-Y3 and MECH-Y3 (1 to 4 ms a spot
plain, 110 to 120 with seats): every spot rebuilds the seat state of all the route's watches, ENG-Y1's listing up to
20,001 slates before giving up. Column generation (ledger step 2) replaces that code, so it is not tuned now.

*The quick green test (built 2026-12-14):* `SpotJudge.IsGreen` follows the judge's decisions and stops early.
`GuidanceGreenTests` (37,000 random spots, plain and seats) and `GreenTimesVictoria` (opt-in, 21 min: every UVic spot,
11,342) find no disagreement with the full judge; dropping the seat-harm check is caught. Cold presses (a fresh cache
per press, as on the first drag after a drop; one core): plain median 1.47 s, 90% 1.88 s, worst 2.27 s (PHYS111 B31,
49 spots); seats median 1.53 s, 90% 5.4 s, worst 6.1 s. Cold is slower than the warm probe's full judge (0.75 s):
each press starts by working out the timetable's own facts and proof slates, which do not depend on the press.
Report `%TEMP%\guidance-green-uvic.txt`.

**The ledger's engine steps in these terms:** *starting facts* = the `SlateSearch` additions, `DeepFewestMoves`,
`WatchFacts` (without narrowing), `WatchHarm`, `RouteScope`, `WatchProblems`, `RouteAnalysis`; *narrowing* =
`Narrowing` and its harm, problem and reasons; *spot verdicts* = `Placements`, `NewClashes`, `SpotJudge`, `Swaps`,
`Repairs`, `MakingRoom`, `SpotCache`; *from-scratch check* = `VerdictCheck`, the oracle and the rule tests; *real
data* = the real-data tests. Sonnet codes each from an Opus brief; Opus reviews.

**Settled with the plan** (Greg approved all four as proposed, 2026-12-10):
- **Rooms count.** The app flags a room booked twice on the section cards, and principle 11 lists rooms among what
  TermPoint checks, but the wireframe never looked at them. If a spot could put two sections in one room and still say
  "nothing TermPoint checks got worse", the verdict would be false. So a new room clash counts like a new instructor
  clash.
- **Gaps closed in the engine:** parts over 12, worse still and the campus rule. **Two stay as stated limits** that the
  wording says plainly: narrowing is checked between pairs of parts only, and not for a watch that started with no
  full slate.
- **Spots are the legal start times** for the meeting's length, as a normal drag snaps, with no separate scheduling
  hours; a free (Shift) drop off those times gets its verdict from the check after the drop.
- **Shared 1.2.5 code is extended, additions only** (`SlateSearch`, the two conflict services, the section copy),
  rather than copied; their existing tests guard the 1.2.5 behaviour.

</details>

<details>
<summary>Registration safety in graph terms (Opus with Greg, 2026-12-10 and 11; what users see decided 2026-12-11)</summary>

Full notes, with proofs and examples: [registration-safety.md](registration-safety.md). In short:
- **Safe** means no order of free choices (unrestricted registration) leaves anyone without a full slate. Directed
  registration only needs a fair split.
- **Exact test, proven:** safe exactly when a fair split exists and no pattern of empty seats can form a dead end.
  It can be computed as one mixed-integer solve per piece the cograph split leaves (under 2.2 s per UBC watch in the
  trial run). It also gives a worst-case shut-out measure.
- **Cheap all-clear, proven:** nothing stranded, the together graph a cograph (no induced path of four sections), and
  balanced splits. Exact for two parts; for three or more it proves safe but failing it proves nothing.
- **True problems:** stranded, narrowing and exact fit and shared. Not the pairwise block rule: for three or more parts
  a pair can fail it while the watch is safe.
- **Assumes equal shares within a part;** no enrolment sizes are needed, and the wording should state the assumption.
- **Where it went (2026-12-11):** exact fit and shared is built; the exact test, the split and typical signups were
  tried in the trial run; Greg then decided what users see by a per-watch checkbox (see "Decisions and why").

</details>

<details>
<summary>Decisions and why</summary>

- **Not a release yet** (Greg, 2026-12-10): Greg has other plans for 1.2.6, so this is a trial kept in the ledger
  structure under its own title, with its own ledger and design folder. If he likes it, it is pulled into an eventual
  1.2.6 branch.
- **Branch `access-guidance`** (Greg, 2026-12-10), not a release-numbered name.
- **One entry: engine, map and panel** (Greg, 2026-12-10), rather than ending at the map.
- **ACTIVE** (Greg, 2026-12-10).
- **Order of work approved** (Greg, 2026-12-10): engine first with tests, then the map, then the route panel.
- **Hand-built cases: thirteen** (Greg, 2026-12-10): to the charter's nine he added the campus rule, a part of more
  than 12 sections, a move that harms a watch the route didn't start with, and a watch already worse getting worse
  still (the last three are gaps the wireframe showed). The list lives in the charter.
- **Other institutions' data** (Greg, 2026-12-10): a separate Claude Code session is searching for candidates (a
  public schedule that can be scraped, plus program pages good enough to tag cohorts). Greg picks; the picks are
  saved under `C:\ProgramData\TermPoint\<school>\`, never in the repo, which is public.
- **Exact fit and shared is added** (Greg, 2026-12-10, from two drawings he made): a group of sections whose only
  options are exactly their fair share, where those options are also open to sections outside the group. With
  unrestricted registration every outsider who takes one of those seats leaves someone in the group with none; with
  directed registration it is no issue (Greg). Narrowing can't see it, because a fair split exists. The drawings: one
  lecture, labs 1 to 4, tuts 1 to 4; labs 1 to 3 fit tuts 1 to 3 and lab 4 fits only tut 4. If only lab 4 fits tut 4,
  the pair is closed and nothing is said. If labs 1 and 2 also fit tut 4, it is flagged ("lab 4's only tutorial, tut
  4, is also open to labs 1 and 2"). In graph terms (Opus, 2026-12-10): a pairing that no fair split uses, which a
  freely registering student can still pick; with equal-size parts a fair split is a perfect matching, and lab 1 to
  tut 4 is in none because lab 4 needs tut 4 (matching theory's Dulmage–Mendelsohn decomposition). Intended method
  (confirm when built), per pair of parts not narrowed: in narrowing's max flow, an unused pairing x to y is such a
  trap when y cannot get back to x in the leftover network; the trapped group is what y can still reach. This is
  equivalent to "a group with exactly its fair share whose options are also open to others". Counts sections, not
  seats, like narrowing. Open: note or problem, and how TermPoint knows a department's registration type. Proven a
  true claim for any number of parts on 2026-12-11 ([registration-safety.md](registration-safety.md), result 7).
- **Desktop first** (Greg, 2026-12-11): the WASM build mainly demonstrates the interface. A check that is really useful
  on the desktop but hard in WASM is fine; WASM can wait. So a solver library is allowed for the exact test.
- **How students get their sections** (Greg, 2026-12-11; recorded in the charter): "an alarmist tool would mean
  nobody would use it". Each watch gets a "Students choose their own sections" checkbox, unticked by default (managed
  enrolment: stranded, no full slate, and the stretch: how much bigger some sections must be for a placement to seat
  everyone). Ticked adds exact fit and the students-lost measure, which assume the program fills its sections (so they
  overstate service courses). No "time varies" option: real times are entered as they are, unknown ones left
  unscheduled; the demo data's "Time varies" sections are fixed at import. The checkbox is stored with the watch, so
  older versions keep it on save; ask the MinimumVersionToWrite question when it joins a release.
- **Go-ahead for the checkbox and measures** (Greg, 2026-12-11): HiGHS (`Highs.Native`, MIT) in the desktop build
  only; the WASM demo shows the measures as not checked. Checked: builds for win-x64 and osx-x64 (what we publish), the
  Windows DLL imports only KERNEL32 (no Visual C++ runtime to install), about +11.5 MB on Windows and +5 MB on macOS.
  Students lost: both orders shown; worst decides harm, typical beside it as "about" (recorded in the charter). During
  a drag only the worst order is worked out per spot. Checkbox wording approved as written: label "Students choose
  their own sections"; tooltip "Ticked: also check the risks of free registration, such as how many students a bad
  signup order could leave without a workable week. Unticked: the department places students. Saved with the watch."
  (The tooltip was replaced the same day: see "Problem names".)
- **Seat numbers before the measures** (proposed 2026-12-11, Greg asked how much capacities and program targets would
  help): Greg has UBC Engineering estimates under `C:\ProgramData\TermPoint\UBC\` (`*_course_sizes_checked_ubcfinder.csv`,
  `*_program_capacities_checked_ubcfinder.csv`, and the import file with caps, `*_import_tagged_checked_capped_ubcfinder.csv`,
  543 of 561 sections capped; the databases there hold no caps). What is real: course enrolments (UBCFinder grade
  counts, 2025-26). Inferred: program sizes (each program's tightest course, scaled down so the programs on a course
  fit its total, so whole-course checks are circular) and section caps (the course size split evenly across a
  component's sections plus 10%; only 8 of 68 multi-section components are unequal, all from tagging). So the data can
  test slack (seats above the cohort), seat counts in the measures and programs sharing a service course; it cannot
  test real unequal section sizes (MECH224 101 and 1RM are 70 each). The engine's max flows, LP and MIP take seats as
  easily as section counts.
- **Seat numbers trial, 2026-12-11** (Sonnet, `tools/RegistrationSafetySpike --seats`: `Seats.cs`, `SeatModels.cs`,
  `LpBuilder.cs`, `WatchPrep.cs`, `Csv.cs`, `Mip.SolveSeats`; Opus review: the LPs and the MIP are right, and E
  reproduces the old MIP on every watch). Database `DEMO\FAS-TT.db` with its own tags (Greg's working copy), caps and
  program sizes from Greg's files, set in memory. Report kept outside the repo (it rests on Greg's estimates), on
  GREGDESKTOP only: `%APPDATA%\Claude\side-session-notes\local_58b146a5-f091-4937-9afe-79e81d7d9fcc\
  registration-safety-seats-2026-12-11-db-tags.txt`; `--seats` rebuilds it. A first run swapped in the
  checked file's tags, which also tag both sides of a choice (CPEN223 "choice: one of CPEN 221 / CPEN 223"), so a
  watch had to take both: 16 programs looked blocked; its counts are void. With the database's tags 36 of 43 ran; the
  7 with no full slate all rest on "Time varies" sections (CHBE-Y4, CHML-Y4, CIVL-Y3, ENVE-Y4, MANU-Y2, MANU-Y4,
  MINE-Y4). Models: E even shares (today); S this program alone with every seat; F a fixed fair share of each
  section; joint: all programs together, with outside students and blocked programs free to take any section with
  room (one LP, under a second). **Findings:** (1) Seats clear false alarms: even shares' free-registration losses
  vanish for MECH-Y3 (typical 18.5 lost), ENPH-Y3 (14), MANU-Y3 (10), CPEN-Y2 and ELEC-Y2 once all programs register
  together into real seats; and sharpen real ones: BMEG-Y2 (15 to 26), GEOE-Y2 (4 to 14), ENPH-Y2 (9 to 17). (2) Seats
  find watches that can't seat their cohort even with every seat, which even shares calls fine. What stranding costs:
  BMEG-Y2 (BMEG230 T1C stranded, 72 tutorial seats for 84), GEOE-Y2 (3 of EOSC220's 6 labs usable, 42 seats for 49),
  CPEN-Y3 and ELEC-Y3 (a stranded CPEN391 or ELEC342 lab; both courses run in both terms, so if part of the cohort
  takes them in Term 2 there is no shortage). Watches listing a course not every student takes (the course file says
  "in part"): CPEN-Y4 (CPEN481, 29 seats for 87), ELEC-Y4 (ELEC481, 58 for 140), MECH-Y4 (MECH431, 53 for 125),
  IGEN-Y4 (MINE465, 43 for 54), GEOE-Y3 (EOSC321, labs of 8). (3) Competition between programs is modest here: jointly
  only BMEG-Y2 (72 to 48), ENPH-Y2 (62 to 56), IGEN-Y4 (43 to 25) and ENPH-Y5 (51 to 0, crowded out of ELEC481 by
  ELEC-Y4's over-claimed 140) lose seats to others. (4) A fixed fair share (F) is too pessimistic (19 of 36 stop
  fitting) and S alone too optimistic; the joint typical signup is the most realistic reading. (5) Two gaps in what a
  watch can say, both exposed by seats: "one of these courses" (choices, options) and "part of the cohort this term"
  (courses run in both terms). Caveats: caps are each course's real enrolment split evenly over its sections plus
  10%; program sizes are inferred. F's simulation floors fractional seats, so 12 small flags are rounding. TermPoint
  already stores "Reserve Codes" on sections (a reserve and a number); if the number is reserved seats, it is the
  natural source of a program's share.
- **Seats redesign, first answers** (Greg, 2026-12-11, after the trial; the design goes into the charter): measures
  move to seats with all programs together, designed before building. A program's size is an optional "Students"
  number on each watch (blank: today's checks, no seat claims). Outside students = a course's seats less overage,
  minus the sized watches' students (caps assumed set for expected enrolment). Overage is one setting for the
  timetable, default 0%. Choices and term splits get a watch per option, each with its own size (principle 2 kept).
  Greg then asked what the design offers without numbers; the answer (time checks stay facts, even-share checks are
  worded "if the sections are similar in size", a nudge to add a size) went into the charter's Seats section, written
  the same day and approved by Greg. Principles 10 and 11 and "Out of bounds" amended to match. Storing the watch size and the overage
  setting raises the MinimumVersionToWrite question when this joins a release.
- **Signup order with all programs together: trial, 2026-12-11** (Opus brief, Sonnet code, Opus review;
  `tools/RegistrationSafetySpike --orders`: `Orders.cs`, `OrdersMoves.cs`, `WorstOrder.cs`, with `SeatSetup.cs` and
  `JointModel.cs` taken out of `Seats.cs`, whose report is unchanged). Same data as the seats trial, 36 programs run.
  Report and brief kept outside the repo (they rest on Greg's estimates), on GREGDESKTOP only:
  `%APPDATA%\Claude\side-session-notes\local_ebbb3477-034a-45ba-9e85-8efa36a1dc7b\registration-safety-orders-2026-12-11.txt`
  (`orders-trial-brief.md` beside it). Readings: **W1** the worst order with every student free, outside students
  included (one mixed-integer solve per program); **W2** the worst order with outside students spread over each
  course's sections by seats, only the sized programs ordered badly; **T** typical signups (500 random orders, two
  seeds). Outside students three ways: the charter's (caps less sized students, overage 0), the same with 10% overage,
  and the seats trial's (real enrolments). Self-checks held: W1 for one program alone equals the seats trial's solve;
  W2 never above W1; no typical run worse than W1.
  **Realism** (charter's outsiders; students left without a week, all programs): best placement 501 (no order can
  help these), typical 606, W2 1,097, W1 1,345, so the order adds about 105 typically, 596 in W2, 844 in W1. The worst
  orders leave whole cohorts out where typical signups lose almost none: MECH-Y3 67 (W1) and 33 (W2) of 125, typical
  0 (at most 3 in 1,000 runs); ENPH-Y3 60 of 60 in W1, typical 0.3; MANU-Y3 41 and 33 of 41, typical 0; MTRL-Y2 51 of
  51 in both, typical 7 (at most 16). What it takes for MTRL-Y2: its only usable MECH260 lecture is 101, and in W2 all
  of ENPH-Y3 and part of MINE-Y2, who could use 102, take 101 first; W1 adds outside students filling a needed
  section. These are the false alarms seats were meant to clear. The other two scenarios look the same (10% overage:
  440 / 530 / 940 / 1,220; real enrolments: 501 / 546 / 852 / 1,023).
  **Speed:** per program, W1 median 9.5 s (max 23), W2 3.7 s (max 17); all programs once 444 s (W1) and 142 s (W2), so
  7 to 10 minutes per drag spot, and even only the moved section's watches took up to 63 s. Typical: 0.7 s per state
  for all programs. The single order worst for everyone at once did not finish in 60 s.
  **Noise:** with the same random signups before and after, an unchanged timetable gives exactly the same numbers;
  programs a move didn't touch drifted at most 0.3 student, and two seeds differ by at most 0.36, so a threshold of one
  student is above the noise.
  **Moves:** only 5 spots fitted the 40-minute budget (the solves); 2 did harm (ELEC342 L1D to Mon 15:00, ELEC-Y3
  +33 / +30 / +30 for W1 / W2 / T; EOSC210 L1G to Wed 13:00, CIVL-Y2 +16 / +24 / +14) and all three readings agreed
  on both; too few to measure how often they disagree.
  **Caveats:** students are fractional in the solves; typical is model A (a student takes a random open week; an
  outside student a random open section per course part, no clashes); one W1 solve on a move came back infeasible,
  which can't be right (a numerical slip; W1 is not proposed). The charter's outsider rule fills every course to its
  caps: with Greg's caps (enrolment plus 10%) that adds about 60 students lost typically, against real enrolments.
  **Proposed to Greg:** with seats, the typical signup decides harm and the worst order isn't worked out; a move is
  harm when a typical signup leaves at least one more student without a week, judged with the same random signups
  before and after. Greg's refinement and decision are the next entry.
- **Typical decides, vulnerable shapes are quiet notes** (Greg, 2026-12-11, after the signup-order trial; written into
  the charter's "How students get their sections", Seats, Kinds of problem and Open questions). Greg: unless
  something draws students to a section ("free beer"), the extreme orders are very unlikely; so a typical signup
  decides and ranks harm, and the vulnerable situations are pointed out quietly, without numbers. One rule for every
  watch, with a size or without (this replaces the earlier "worst decides, typical beside it"). The quiet notes:
  exact fit and shared, and the same from outside the watch (a section the program can't do without that another
  watch's students, or outside students where caps are entered, can take while they have other options; MTRL-Y2's
  MECH260 101 and ENPH-Y3 in the trial). A bad-year figure (1 signup in 20) sits beside the typical number for scale.
  **Consequences for the engine step:** `WatchHarm.ExactFitIsHarm` goes off and exact fit stops being a route problem
  (the exact-fit tests that expect harm change with it); the outside-the-watch note is new (cheap, no solver); the
  typical signup becomes engine code, deterministic (a fixed seed, the same random signups before and after); the
  worst-order MIP (`Mip.SolveSeats`, `WorstOrder`) is not built. HiGHS is still wanted for the managed seat check
  (an LP: fewest extra seats, all programs together). Why the bad-year figure: single signups spread widely around the
  average (CIVL-Y2 average 10.5, 1 in 20 at least 18, worst of 1,000 23), so the average alone understates a bad
  year. Note and bad-year wording comes to Greg before it is built.
- **Problem names** (Greg, 2026-12-11, after the range wireframe
  [designs/wireframes/access-guidance-range-r1.html](../../../designs/wireframes/access-guidance-range-r1.html)): Greg
  found the cards hard to read, because each problem was described afresh in a sentence, so six situations looked
  like twelve. Decided: one name per problem, said first, the same everywhere, with a picture for each in Help: No
  full slate, Stranded, Bottleneck (narrowing), Seat shortage (with its cause), Registration risk, Exposure risk
  (exact fit and shared), plus Instructor clash, Room clash, Not checked. Recorded in the charter's Kinds of problem.
  The code keeps its own names (`Narrowing`, `ExactFit`); the names belong to the `GuidanceText` wording layer.
  **Checkbox tooltip, approved wording** (Greg, 2026-12-11, replacing the earlier one): "Ticked: students register
  themselves, so TermPoint also checks registration risk and exposure risk. Unticked: the department places students.
  Saved with the watch." The label stays "Students choose their own sections".
  **Wireframe lessons:** a watch with no full slate gets no other line (CIVL-Y3); in the demo database CIVL-Y2 is
  tagged on only 6 of EOSC210's 10 labs, so the other 4 are outside its watch, not stranded.
- **Approved wording, line by line** (Greg, 2026-12-11; drafts from the range wireframe, examples are its UBC data;
  the problem name leads each line). Rules for every line: the assumption is always worded "Assuming the sections are
  similar in size"; signups are "a typical year" and "a bad year".
  - No full slate: "Fewest moves to make one: 2 (CIVL315 L1M, EOSC329 101). Nothing else is checked until there is a
    full slate." Beyond five moves: "It takes more than 5 moves to make one. Nothing else is checked until there is a
    full slate."
  - Stranded: "BMEG230 T1C: clashes with BMEG245 101, BMEG245's only lecture." (the reason is 1.2.5's stranded reason)
  - Bottleneck (no numbers): "MECH224 101's students reach only 1 of MECH221's 3 tutorials (T1C). Assuming the
    sections are similar in size, T1C needs to be about half again as big, or 101's students need access to another
    tutorial." (Greg added the second remedy: access is what a move gives.)
  - Registration risk, no numbers (Greg's words): "Assuming the sections are similar in size, about 1 in 7 students
    cannot register for a full slate in a typical year, about 1 in 4 in a bad year." With numbers: "About 10 of 117
    students cannot register for a full slate in a typical year; about 18 in a bad year."
  - Exposure risk inside the watch (Greg's words): "MECH260 T1A is the only discussion MECH260 101's students can
    take, but the discussion is also open to MECH260 102's students." Several sections: "MECH260 L1, L2 and L3 are the
    only labs MECH260 101's students can take, and assuming the sections are similar in size, just enough for them;
    but the labs are also open to MECH260 102's students."
  - Exposure risk from outside the watch, in the same pattern: "MECH260 101 is the only lecture MTRL-Y2's students can
    take, but the lecture is also open to ENPH-Y3's students, who could take 102 instead."
  - Seat shortage, with numbers: stranded "12 short in tutorials: 72 seats for 84 students. Cause: BMEG230 T1C is
    stranded." · bottleneck "20 short. Cause: a bottleneck: MECH224 101's students reach only MECH221 T1C (35 seats).
    More seats in T1C, or access to another tutorial for 101's students, would help." and, with no narrowing to name,
    "20 short. Cause: a bottleneck: the sections that fit together hold too few seats, for example MECH221 T1C." ·
    shared, on both cards: "20 short: MECH-Y3's students compete for the same seats, for example in MECH360 102." ·
    course smaller: "82 short in ELEC481: it holds 58. Cause: the course is smaller than the watch. If not all of
    ELEC-Y4 takes ELEC481, make a watch for those who do." Why "for example": the best seating isn't unique, so
    naming one section as "the" short one can be untrue (principle 12).
  - With numbers: "Registration risk · None in a typical year; about 3 in a bad year." · "Exposure risk · MECH260 101
    and 102 are the only lectures MTRL-Y2's students can take, with 60 seats for its 60 students; but the lectures are
    also open to ENPH-Y3's students, who could take 103 instead." (outside students: "…open to other students, who
    could take 103 instead.") · "No problems · All 117 students can be seated. 8 full slates." · Not checked:
    "MECH-Y3: more than 20,000 full slates, too many to check seats." · "MECH-Y3: TermPoint couldn't work out its
    seats in time." · "MECH-Y3: none of its sections has a cap, so seats aren't checked."
  - The map's bar with numbers: "Seat shortage · BMEG-Y2: 12 to 20 short." · "Seat shortage · BMEG-Y2 and MECH-Y3:
    0 to 6 short, competing for the same seats." · "Registration risk · CIVL-Y2: about 14 more students could not
    register for a full slate in a typical year." The route panel uses the short form ("Seat shortage · GEOE-Y2, 7
    short."); the card has the long form with the cause.
  - Settings: a watch's "Students [125]" box, hint "Blank: no seat checks for this watch." · the timetable's
    "Sections may run over their cap by [0] %", note "Used where watches have a number of students. Students outside
    the watches are assumed to fill the rest of each course's seats."
  - These supersede the lines in the range wireframe where they differ.
  - Nudge, in the watch's settings and on its card: "Add how many students CIVL-Y3 has, and TermPoint can check seats
    as well as times."
  - No problems, no numbers: "8 full slates."
  - Not checked: "MANU-Y4: MANU465 has a lab but no lecture this term." · "FAS-ALL: 41 courses, more than TermPoint
    checks at once (30)." · "Web demo: seat and registration checks need the desktop app."
  - The map's bar, no numbers: "Bottleneck · MECH-Y2: MECH224 101's students would reach only 1 of MECH221's 3
    tutorials, assuming the sections are similar in size." · "No full slate · MINE-Y2 would have no full slate." ·
    "Registration risk · CIVL-Y2: about 1 in 10 more students could not register for a full slate in a typical year,
    assuming the sections are similar in size." · "Stranded · EOSC210 L1C for GEOE-Y2; moving L1C to Fri 9:00 then
    puts it right." · "Instructor clash · J. Smith, with CIVL311 101." · "Room clash · EOSC 214, with EOSC220 L1C." ·
    "Exposure risk · L1G would be the only lab GEOE-Y2's students can take, but the lab is also open to CIVL-Y2's
    students." · "Not checked · MINE-Y4 (no full slate to compare with) has L1G too."
  - The map's verdicts: "Solved. TermPoint's estimate of access improved." · "Swap with EOSC210 L1D. TermPoint's
    estimate of access improved." · "One more move corrects it." · "Fixes it, but creates new problems." · "Harms
    nothing, but doesn't fix it." · "Worse." · "Can't judge." · "Working this out…" · Read only: "You can look, but not
    drop: someone else has the timetable open for editing." · Legend: "★ a spot with an Exposure risk note; it doesn't
    change the colour." Greg found "Nothing TermPoint checks got worse" negative: a fix is itself an improvement, so
    Solved and Swap say "improved". On an "I need to move this" route the move is the user's own reason, so the
    engine checks whether access got better (`SpotVerdict.Improved`, verified after the drop): "Moved. TermPoint's
    estimate of access improved." or "Moved. TermPoint's estimate of access is unchanged."
  - The route panel: "Sections that could move: EOSC210 L1G, CIVL230 T1A (press one to see its map)" · "Why:
    CIVL230 T1A now clashes with EOSC210 L1G for the CIVL-Y2 students who take L1G." · "Not that: don't suggest
    moving CIVL230 T1A" · "Done · Stranded is fixed, and TermPoint's estimate of access improved since you began."
    (a "move this" route: "Done · Moved, and TermPoint's estimate of access improved since you began." or "…is the
    same as when you began.") · Buttons "Stop here" and "Back to start", with "Stop here keeps the moves; Back to
    start undoes the route."
  - The route panel's frame (approved from a mock two moves into a route): "Route fixing GEOE-Y2 · 2 moves so far" ·
    "Checking: GEOE-Y2 (the route's watch), CIVL-Y2 (joined: a moved section is in it)." · each step "Step 1 · back
    to here", its move ("EOSC220 L1A to Thu 9:00."), "Fixed:" and "Left:" with problem lines · "Now: worse than where
    the route began" followed by the lines · "Two watches got worse: CIVL-Y2, MINE-Y2. Which do you want to fix next?"
  - After a drop, when the check finds something the map didn't promise: "Check · The map didn't show this:
    <the line>. Undo takes it back."
- **Engine step plan approved** (Greg, "Yes, build it", 2026-12-11), with three choices put to him:
  1. Seat figures are each watch's need alone plus each group's shared need (together less the alone ones), not one
     figure per watch from the solver's split. Why: an LP's split is not unique, so a split figure could rise after
     a move that changed nothing, and "harms nothing" would be false.
  2. The default capacity setting counts when neither the section nor its course has a cap. Catch: it is a
     per-computer setting, so two computers with different defaults can give different answers on one database.
  3. In a typical signup, students of unticked (managed) watches sign up at random like everyone else (managed
     placement isn't modelled).
  **MinimumVersionToWrite: Yes when this joins a release.** The watch's size and checkbox (on its tag) and the overage
  (one `AppConfiguration` row) are edits 1.2.5 can't make. 1.2.5 loses nothing: it keeps unknown tag fields and
  ignores the row.
- **"Exposure" everywhere** (Greg, 2026-12-11, asked for a better name than "exact fit"): users, code and notes use
  one word. In code: `InsideExposure` (inside the watch, by max flow; was `ExactFitFinding`), `OutsideExposureFinder`,
  and `ExposureFinding` as the one note type for both (`NeededByIds`, `OpenToIds` for the inside kind). Older entries
  in these notes keep the old name. Building the rename found a gap: inside exposures were worked out but never
  reached the verdict's notes; both kinds now do, and the after-drop check verifies them.
- **The charter is the design.** Its principles decide; the wireframe shows one way to meet them; the older
  speculative design is evidence only.
- **Engine plan approved as proposed** (Greg, 2026-12-10), with its four answers: rooms count as harm; parts over 12,
  worse still and the campus rule close in the engine, while pairs-only and no-full-slate narrowing stay as stated
  limits; spots are the legal start times; shared 1.2.5 code is extended, additions only. Why: principle 12 (the
  verdict must be true) needs everything TermPoint checks, rooms included, and one definition of each rule shared by
  the cards, the editor and the map. The plan is under "Engine plan" above.
- **A stranded problem's "Why" names the blocking part** (Greg, 2026-12-14, for step 4, the route panel). Found on UVic
  ENG-Y1: PHYS111 B07 (Tue 14:30–17:20) is stranded because every one of the 22 ENGR120 lectures has a 50-minute
  Tuesday meeting at 14:30, 15:30 or 16:30. Greg, reading the grid as a user would, couldn't see it: a lecture's
  Tuesday hour sits in another column from its Monday and Thursday meetings, and nothing links them. So the "Why" says
  it in one line, e.g. "B07 (Tue 14:30–17:20) clashes with all 22 ENGR120 lectures: each has a Tuesday hour between
  14:30 and 17:20", and selecting the problem highlights the blocking meetings on the grid. Start from the
  wireframe's `blockersOf` and `whyApart`, and `StrandedReasons`.
- **Seat capacity by linear program with column generation** (Greg, 2026-12-14). The seat check lists every full slate
  (one unknown per slate, limit 20,000), and half the real watches have more (see "Layer 4 findings"), so it is
  silent where it matters most. Instead: (1) start with a few slates that cover every section; (2) solve the seating
  over those (students per slate, each section within its seats); (3) read each section's *price*, defined only as
  the net loss in seated students if that section had one seat fewer, after the best re-shuffle (0 for a section with
  room); (4) search the timetable for the slate whose sections' prices add up to the least; if under 1, a student on
  it gains more than they push out, so add it and go back to (2); else stop, and the answer is the best over all
  slates. The search is a price-weighted `SlateSearch` that drops a branch once its prices reach 1. A best seating
  uses at most about one slate per section, so it ends near 130 slates for UVic ENG-Y1, not 2 million. The number
  (fits, or short by N) does not depend on the start or the order of additions; which seating, and so which sections
  are named short, can, so the start and tie-breaks are fixed. Worked example for the notes and any help text, the one
  Greg found clear: lectures A (50 seats) and B (30), labs 1 (20) and 2 (70); slates S1 = A+1 (20 students), S2 = A+2
  (30), S3 = B+2 (30). Prices: A 1, B 1, lab 1 0 (a seat taken from it loses an S1 student, but the freed lecture A
  seat goes to S2), lab 2 0. Trial slate S4 = B+1 costs 1 + 0 = 1, so it gains nothing, which walking through the
  moves confirms (+1, −1 from S3, −1 from S1, +1 to S2). Origin: Greg asked whether UVic ENG-Y1 could seat ENGR141's
  540 students as a sanity check of UVic's timetable. Plain totals already say no if all take CHEM150 (470 lecture
  and 483 lab seats); the seat check could not say anything with clashes counted. Signups also start from the slate
  list and need their own rethink.
- **Signups without a slate list: a student builds their own slate** (Greg, 2026-12-14, for ledger step 2). Today a
  student takes a uniformly random open slate from the full list, which cannot exist for ENG-Y1 (2 million slates).
  Instead, in each signup order, a student goes through their courses in random order and in each takes a random
  section that still has a seat and can still complete a full slate with what they already hold (the existence search
  with full sections left out); a student left with nothing is stranded. Greg: "with undirected registration that's
  all we can assume". The odds differ from the uniform model (sections that fit with many others are favoured less),
  so the signup tests' expected numbers change. Open: 500 orders of every student is likely seconds a timetable, too
  slow for the map during a drag; whether the drag's colours leave registration risk out (and say so) or the trial
  gets cheaper is decided with the map (step 5).
- **The drag map is green or yellow; the rest is on hover** (Greg, 2026-12-14). During a drag each legal start is
  green (Solved, or a clean Swap) or yellow (everything else: fixes with new problems, worse, harms nothing, not
  checked). The full verdict (which watches, which harms, seats, notes, improved) is worked out only for the spot
  hovered or dropped on. So the drag needs only "is it green?", which can stop early: a spot with a clash or no fix is
  yellow unless a clean swap exists there (only where a same-length meeting sits at that time), and a fixing spot is
  yellow at the first harm found. About half of UVic's spots do not fix, so they cost the fix test (about 2 ms) and no
  watch facts or seats. Replaces the five-colour map of the wireframe and the charter's "first shape" (step 3 rewrites
  it). Must hold: "green" from the quick path equals rank Solved or Swap from the full judge, on every spot tested.
- **Speed is measured on one core** (Greg, 2026-12-14): his machine must not make the engine look better or worse,
  so press and spot times are always reported single-threaded, and targets are set on one core. Running spots on
  several cores is a bonus on the user's machine, never counted toward a target (and the web demo has one core).
- **TermPoint reports the effect of a move instead of suggesting one** (Greg, 2026-12-14, after the UVic layer 4 run).
  Greg: the cheap first-level map (Solved and Swap) "may occasionally be useful, hence is worth keeping. But it may
  not be useful very often. Much more often there will be a move like the one you suggested … or more complicated
  swaps. A suggestion from TermPoint is just not going to be helpful. What would be helpful is high quality feedback
  as to the ultimate effect of the move, particularly on enrolment." So:
  - **Kept:** the map during a drag, first level only: Solved, Swap, Fixes with new problems, Worse, Harms nothing
    (0.1–0.2 s a spot on the largest real watch; the swap search under 1 ms), and the check after a drop.
  - **Dropped:** "One more move" and its searches (repair and making room): about 95% of the time on UVic ENG-Y1,
    and 9% of spots there, each a two-step chain the user must take on trust.
  - **Central:** the effect of a move on seating, before against after: how many of each watch's students can be
    seated, alone and with the watches it shares courses with (the linear program above); where the limit is (the
    sections with a price above 0); what the moved section now reaches ("B07 now fits all 22 ENGR120 lectures,
    was 0"); and, for a ticked watch, whether free registration can strand someone (signups, to be made to scale).
    Shown after a drop, and on hover where fast enough.
  - Also kept: the problem list with its "Why", and a problem's options ranked by reach (how much of the blocking
    part the moved section opens up), so the obvious section is the one pressed first.
  Why: on UVic, both Greg's move (PHYS111 B07 onto the B03/B04 slot, Mon 14:30) and Opus's (Fri 18:30) un-strand B07;
  only the seating effect tells them apart, and what TermPoint cannot know (a free lab bench, an evening slot's
  acceptability) stays with the scheduler. The charter's "first shape" of ranks needs this change written in.
- **Only work touched by a moved section is redone after a drop** (Greg, 2026-12-15: "why work out the whole conflict
  table after a drop?"). Facts of watches that cover no changed section, proof slates, "not together" answers and pair
  outcomes are carried; a proof that used the moved section is repaired within its group; "not together" stays so
  unless a slate through the moved section joins the pair. The route analysis takes the same cache. Exactness is kept:
  carried equals fresh (`GuidanceCacheCarryTests`, `GuidanceTogetherHintTests`).
- **The plain version on screen before column generation** (Greg, 2026-12-15): plain routes were fast enough to judge
  usability, and what Greg learns may change what the seat work must do.
- **Spots not worked out yet are a faint outline, not yellow** (Greg OK'd, 2026-12-15): painting them yellow first
  would claim "checked, not a clean fix" before it is known (rule 4, never confuse the user).
- **"Also fix", unticked** (Greg, 2026-12-15). Testing BMEG230 L1C on the UBC demo, Fri 13:00 was green although L1C
  stays stranded there: "I need to move this" only asked to leave the time with nothing worse, and an already stranded
  section staying stranded is not worse. A strict rule (every problem of the section must be fixed) was tried and
  dropped the same day: a user moving a section for their own reasons may not care about its problems, and insisting
  hides spots they'd take. Now the section's problems at the start (`RouteStart.SectionProblems`: stranded, bottleneck,
  no full slate when it is in a fix, every fix strands it; not seat shortages yet) are offered in a box, unticked; the
  ticked ones ride on the root (`RouteProblem.AlsoFix`) and must be fixed for green. Greg's later idea, not built: pale
  green for "no worse", bold for "also fixes the section's problems".
- **The drag map uses every core but one** (Greg, 2026-12-15: a one-core desktop is unrealistic). One core stays the
  way timings are measured, so numbers mean the same on any machine. The browser build stays on one thread.

</details>

<details>
<summary>Dead ends</summary>

None yet in the app.

- **"Checking every pair of parts is enough" for registration safety** (Opus, 2026-12-10; disproved 2026-12-11): for
  three or more parts every pair can pass while the watch is unsafe, and a pair can fail while the watch is safe.
  So the pairwise block rule must not be reported as a problem. Examples in
  [registration-safety.md](registration-safety.md), results 4 and 5.

</details>

<details>
<summary>Technical issues</summary>

- **A swap can hide the harm a case means to show** (found writing the cases, 2026-12-10). In the wireframe, a spot is
  a swap when another section's meeting sits there with the same day, start *and length* and trading fixes the
  problem cleanly; the verdict then describes both moves together, so it has no harm. Cases 7 and 9 first moved a
  meeting onto a same-length meeting and expected harm; they now use Tuesday 10 (case 7) and a longer PHIL 101 (case 9).
  Check any new case for an accidental swap.
- **Known gaps in the wireframe** (2026-12-10): no narrowing check for a watch with no full slate; narrowing looks at
  pairs of parts only; it skips a part of more than 12 sections; a watch already worse isn't checked for getting worse
  still; few swaps were tried.
- **The wireframe has no campus rule;** the app's slate search does. Verdicts must use the app's rules.
- **The wireframe numbers courses with bit masks** (`1 << i`), so it can't take more than about 30 courses in a
  watch. Don't carry that over.
- **Three wireframe bugs were found by luck,** not by tests (a cache key, un-stranding counted as harm, a problem
  counted twice): the reason for the charter's four test layers.
- **The wireframe never checked rooms** (found 2026-12-10, engine plan): the app flags a room booked twice
  (`RoomConflictService`, shown on section cards and in the editor through `DraftConflictCheck`), so a verdict that
  ignores rooms can claim "nothing TermPoint checks got worse" when that's false. Settled: a new room clash counts
  as harm (Greg, 2026-12-10).
- **The wireframe's drag differs from the app's** (2026-12-10): it moved one meeting to any day, and Alt moved the
  meetings sharing a start. The app does the reverse (`MeetingMover.MovingIndices`: meetings sharing a start move
  together and keep their days; moving one alone may change day), and snaps to legal start times, not every 30 minutes.
  The map must judge exactly what a drop would write.
- **The route's start doesn't drift** (checked 2026-12-10): the route keeps the `AccessInputs` it began with and copies
  nothing, which is safe because the app never changes a `Section` in place. Every save reloads fresh copies:
  `SectionRepository.GetById` deserialises, the editor works on a clone, and the drag and the permit toggle change
  repository copies. Recorded in `RouteStart`'s doc; a new code path that changes store sections in place would break it.
- **Possibly slow on big watches** (to measure in the real-data step): a WorseThanStart problem's options, and an
  every-fix problem's options, work out the watch's facts (or fewest moves) once per section of the watch. Caching per
  freed set in `WatchSearch` is the fix if it shows. Every-fix stranding is judged on the first 200 plans found.
- **One more move is a hint that can be missed, never a false claim** (Opus, 2026-12-10): the wireframe's two prunes
  (try a second section only if freeing it alone would help) can, rarely, skip a real further move, because freeing a
  section is not always better for narrowing. The spot then reads Fixes with new problems, Worse or Harms nothing,
  which are still true. The layer-2 oracle must check that every claim is true, and treat a missed One more move as
  allowed.
- **A narrowing's "Why" moves to the route-panel step** (Opus, 2026-12-10): the reasons each out-of-reach section can't
  be reached (the wireframe's `narrowWhy`, `whyApart`) exist only to be worded behind "Why", so they are built with
  the panel, when Greg approves that wording.
- **"Worse still" when the moves were unknown** (settled in review, 2026-12-10): when a watch needs more than five moves
  now, a spot can't be compared with it, so no MoreMoves or every-fix harm is claimed (as with an unknown start).
- **Exact fit and shared fires on the most ordinary shape** (Opus, 2026-12-11, worked by hand through the method): two
  lectures and six labs, 101 reaching exactly three labs and 102 reaching all six. 102 → L1 carries no flow and L1
  cannot get back to 102, so 101's three labs are flagged as also open to 102. True under free registration, but it may
  fire on many watches, and registration systems often restrict it already (linked sections), which TermPoint can't
  see. Hence the proposal to count it on the UBC demo database before deciding note or problem.
- **Exact fit in a route state with spare seats** (Opus, 2026-12-11): when a move un-strands a section, the pair has
  more seats than demand, so the max flow no longer fills every seat and "y can't get back to x" is not the whole test.
  Use the general one: a pairing with no flow is usable by some fair split exactly when both ends lie in one strongly
  connected component of the leftover network, sink included. Settle at build time what "fair split" means there.
- **Outside students never cause a seat shortage** (found building the seat check, 2026-12-11; proven, and the oracle
  agrees). A part's outside students are its caps less the counted watches' students, and they may take any section
  of the part, so the seats the watches leave always hold them. So they are left out of the LPs (the "outside
  students" cause was removed as unreachable). They still matter in a typical signup (they arrive in random order and
  can take seats a program needed) and in exposure notes.
- **Seat rules aren't wired into the app yet:** `AccessState` and `AccessInputsFactory` still build `AccessInputs`
  without `SeatRules`, so the overage and the default capacity reach only the tests. Wire them with the screens.
- **The Guidance tests got slower:** `GuidanceSpotTests` takes about 3 minutes, because `VerdictCheck` rebuilds two
  seat states with 500-run signups on every spot. The random seat check runs 12 seeds (40 took 300 s).
- **Swaps and repairs with an unchecked seat watch:** a state counts as clean unless a watch's seats become
  uncheckable compared with now; otherwise one watch that can never be checked would block every swap. The verdict
  still lists it as not checked.
- **Too many weeks in a spot** is tested through `SeatState` directly, not through the judge (it has no way to lower
  the limit).
- **Shared seat shortage, whole or fractional** (found building the oracle, 2026-12-12): the engine takes
  `Whole(together − sum alone)` of the solver's fractions; the oracle counts whole students (whole together − sum of
  whole alone). No seed differed (the LP answers came out whole), but a fractional solve could make them differ.
- **A seat shortage's named sections depend on section ids** (found by the rename rule, 2026-12-12): the best seating
  isn't unique and the solver breaks ties by column order, which follows the ids. The shortage itself doesn't change;
  the approved wording already says "for example" for this reason. The rename rule compares shortages without them.
- **Weak spots in layers 2 and 3:** a looser "deeper narrowing" tolerance in the oracle went unnoticed (deepening an
  already-narrowed pair is rare in the random timetables); rules 2 to 4 were not mutation-checked.
- **1.2.5's fewest moves works by component, not by section** (`FewestMoves` leaves whole groups out). That is enough
  to say whether a full slate exists, but not which sections every fix strands, which needs the section actually
  freed: one reason the route gets its own deeper search rather than extending it.
- **Screen layer gaps (2026-12-15):** the browser build judges spots on its single thread, which may freeze its UI
  during a drag (needs a field check, or a yield); `RouteSession.StillMatches` compares meetings only, so a change of
  instructors or tags made elsewhere keeps the old cache until the next rebase; a drop whose verdict was not worked
  out yet saves without a swap; a route ends only on Stop or a semester switch (not on save, read-only, or "Done").
- **Screen layer tests (2026-12-15, ledger step done):** `GuidanceRouteViewModelTests` drives the real route view
  model over a temp database (the "Also fix" box, its Cancel, a tick changing a spot's colour, the line after a drop:
  "Done" or "Next: ..."), polling what the view reads; `GuidanceAlsoFixTests` is the hand-built case (A1 stranded in
  two watches; Tuesday fixes one only); `GuidanceDropSpotTests` checks that every drop the preview saves maps to the
  spot the map judged, with the same schedule; the swap save is in `MeetingDragCommitTests` (saved, partner moved,
  partner gone) and `SectionWritePathTests` (one step, one undo puts both back). `GuidanceRandom.Routes` adds a route
  with a random part of "Also fix" ticked. Still untested: the parallel workers' order (nearest first), the flush timing, and the spot layer in the view (Greg's hand test only).
- **A route with no legal start times fails silently** (found 2026-12-18 on Camosun's `ELEC-TT.db`). The map's spots
  are the academic year's legal start times for the meeting's length, Monday to Friday
  (`ScheduleGridViewModel.StartRoute` → `PlacementGrid.Weekdays` → `Placements` via `MeetingMover.LegalStartsFor`).
  Camosun's sections were in Spring 2026-2027, but only 2027-2028 had legal times (1.5 h and 3 h only). The route
  started, but the map was empty and hovering said nothing, with no word why. The same happens for any meeting whose
  length has no legal times in its year. Wanted: the bar says why (no legal start times for a meeting of this length
  in this year) and where to add them; possibly also leave "I need to move this" off the menu then. The wording needs
  Greg's approval first. Not built.

</details>

## On screen (2026-12-15)

Built for Greg's usability check (Opus layout, Sonnet code, Opus review). Right-click a meeting, "I need to move this".
The route bar sits under the grid (heading, status, Stop). When the section has problems, an "Also fix" box opens
where the menu was, unticked. While a route is on, dragging any meeting outlines every legal start; worker threads
judge them nearest the pointer first and fill them green or yellow; the bar shows the full verdict of the spot under
the pointer; the 1.2.5 drag box is hidden. A drop saves through the usual path (one undo step; a known swap moves both
sections in that step), then the route works out the next problem and the bar shows it, "Done", or "Check: the map
didn't show this…" when the from-scratch check disagrees. Wording in `GuidanceText` is draft beyond the approved
problem names and the wireframe's bar lines; Greg approved building it, not the wording. Greg's first hand test found
the BMEG230 L1C case (see "Also fix" under Decisions); after the change he reported it "looking better".

**Usability check (Greg, 2026-12-15):** dragging a section no watch covers (shown because its instructor was
overlaid) said "Can't judge. Not checked:" with no watch named. It now says "No watch covers this section; only
clashes are checked." (approved wording, `GuidanceText.NoWatchLine`); the spot stays yellow. A new instructor or room clash on its
own is not a route problem as long as access didn't change (Greg, 2026-12-15): after such a drop the route says
"Done" and the next press is judged for itself. Open: the Done line ("nothing TermPoint checks got worse") is not
quite true after a clash; Greg: a spot that adds an instructor or room clash stays yellow.
**The done line names what was fixed** (Greg, 2026-12-15, approved wording): "Done: it's moved and no longer stranded
in BMEG-Y2. Nothing TermPoint checks got worse." for ticked problems; "Done: BMEG230 L1C is no longer stranded in
BMEG-Y2. ..." for a watch problem's route (Access panel, later). `DropResult.Fixed`, `GuidanceText.DoneLine`. A press
after "Done" is judged against the fixed root: in effect on its own, with the fix protected.
**The map shows on a click, not only on a drag** (Greg, 2026-12-15, as the wireframe's click on an option
section): the route's own meeting shows its map as soon as the route is ready; while a route is on, clicking a meeting
shows its map (Alt-click: with the meetings sharing its start); pointing at a spot gives its verdict; a drag of the
shown meeting keeps its colours; a drag's end, Esc or a click on empty grid hides it; after a drop nothing is
redrawn until the user clicks. `GuidanceRouteViewModel.ShowMap` / `HideMap` / `Unhover`; the view's `HoverMap`,
`OnMapKeyDown`, `OnCanvasPointerPressed`, `_sectionSubColumn`. Readers get no click map (no press tracking for them).
**Patterns (meetings of a section starting at the same time on several days)** (Greg, 2026-12-15): the default
stays one meeting alone. Alt held on the right-click starts the route with the pattern's map; with a map up and no
drag, an Alt press switches it between the meeting alone and its pattern; a drag of a meeting whose map shows its
pattern moves the pattern without Alt held. A pattern spot is one verdict for all its meetings and is drawn on every
day of the pattern (`MapOtherDays`). Not built, held until this is tried: "part A green here, part B there" (left
to separate moves) and moving a pattern to other days (the stored day patterns, e.g. MWF to TTh; same-time spots of
different patterns would overlap on shared days). Each map now has its own colour table, so a worker of the previous
map cannot colour the next. While a pattern map is shown the bar's heading ends ", moving the MWF pattern" ("... of
PHYS111 B07" for another section's; approved wording, `GuidanceText.PatternNote`, grid day letters M T W R F).

## Speed: where it stands and options for later (2026-12-15)

**Measured on UVic, one core.** Plain: starting a route about 0.85 s (almost all ENG-Y1); a warm press colours its
spots in a median 0.31 s (worst 0.89 s, about 9 ms a spot); all the work after a drop 23-65 ms (once 299 ms). With
seats: a median press 0.88 s, but presses with many greens 4-4.75 s (the seat state, about 80 ms a spot); after a drop
100-366 ms.

**On 3 workers (4-core machine, 2026-12-15):** plain median press 156 ms (worst 449 ms); seats median 357 ms (worst
3.3 s). About 2-2.5x: spots often wait on the same shared work first. Greens identical to one core.

**What got it there:** the cache is carried across a drop (`SpotCache.After`); proof slates, "not together" answers
and pair outcomes are carried, and a proof that used the moved section is repaired by swapping it within its group;
the route analysis takes the cache (`RouteAnalysis.Of(..., cache)`). Clash prechecks in the search gained nothing.

**Options not taken yet (Greg: note them for later):**
1. Several cores for the spots of a press: **built** (about 2-2.5x on 3 workers).
2. Start on hover: begin a section's spots when the cursor rests on it, and after a drop the next problem's sections.
3. Paint as answers arrive, nearest first: **built** (faint outline first, not yellow).
4. Column generation for seats: **built** (see "Seating by column generation" below).
5. A cheap seat bound before the exact seat state, so only spots near the line pay for it (with 4, or instead).
6. Route start: work out every watch's facts in the background on load and after each save, carried across saves as
   across a drop (Greg asked whether this was already so, 2026-12-15: it is not); or only the pairs of parts the
   problem touches first.
7. Not worth it: a faster slate search (the clash precheck gained nothing).
Untested guess: the slower after-drop cases (299 ms, 366 ms) are the options of a watch made worse, worked out by
freeing each of its sections without the cache.

## Seating by column generation (2026-12-15)

**Built** (Opus brief, Sonnet code, Opus review): the seat check no longer lists slates. Each counted watch starts
from a few slates that cover its usable sections (which also gives its usable sections exactly); the program is solved,
each capped section gets a price and each watch a value from the solver's duals, and the cheapest full slate at those
prices (`SlateSearch.CheapestSlate`, branch and bound) is added while it costs less than the watch's value. The program
is the same as before (fewest extra seats), so the answers are the same; only the 20,000-slate limit is gone, and with
it `SeatStatus.TooManyWeeks`. Dual signs (HiGHS, minimising): a watch's value is its row dual as is; a section's price is
minus its row dual. Prices are kept in `SeatCheck.Seating.Prices` but not yet in `SeatFacts`. The memo's alone key is
now the candidates with their seats plus `SlateSearch.ClashSignature()` (every pair that can't be together). At most
500 rounds, then `SolverFailed`. Tests: `GuidanceColumnGenerationTests` (Greg's worked example with its prices, a
65,536-slate watch, `CheapestSlate` against brute force, the signature); the oracle tests pass unchanged.
**Real data, GT (UVic is under `C:\ProgramData\TermPoint\UVIC`; Opus missed it, so it was not compared):** a throwaway probe compared it with the full listing
on every GT watch that can be listed, at five sizes each (including short ones): 15 checks, 0 mismatches; ME-Y3 (23,588
slates) 6–38 ms against 200 ms listed. The 2M+ watches are now counted: ME-Y1 0.3–0.9 s, NRE-Y1 0.16–1.3 s, ME-Y2
16–86 ms (one core, cold). Report kept in Claude's scratchpad only (`cgprobe-gt.txt`).
**What changes for users:** big watches (UVic ENG-Y1, GT ME-Y1 …) are now in the seat check, so their narrowing is no
longer harm (a seat shortage replaces it), and their students are taken off their parts' outside students. **Interim:**
signups still list slates (limit 20,000, now `TypicalSignup.MaxSlates`); a seat group with a bigger member says "too
many slates" for every ticked member, where before the big watch was simply left out of the group.
**Seeded from the route start (built 2026-12-15, same day).** A probe (step timers, throwaway; kept in Claude's
scratchpad only) timed drag-map presses with seats on, sizes "short" (the smallest part's seats + 10%, so watches are
short and the program needs rounds). Each spot took about 30 rounds, each re-solving from nothing at 4-10 ms; the
cheapest-slate search was negligible; the covering walk (~12 ms a state) and the exposure finder (~14 ms, the same
"usable" work again) were the rest. Now every seat program of a route starts from the slates the route's start found
(`SeatSeeds`, from `RouteStart.SeatsAtStart`; stale ones dropped by `SlateSearch.IsFullSlate`), the covering walk
runs only for candidates no seed covers, and the exposure finder takes counted watches' usable sections from the model.
**The seeds are fixed for the route, and the after-drop check uses them too:** the optimum never depends on the start,
but which best seating is found (and so which sections a harm names) can, and harms are compared field by field, so
the map and the check must start alike (seeds from spot states would also make answers depend on thread timing). A
`SeatMemo` belongs to one route, so its keys need no seed. Tests: `GuidanceSeatSeedTests` (any seeds, even stale or
junk, give the same optimum; identical facts twice and on 6 threads; `IsFullSlate` against brute force; exposure
reuse identical).
*Effect (one core, 18 UVic / 20 GT presses):* UVic short, median press 2.4 s to 1.1 s, worst 9.8 to 2.3 s (rounds
8,954 to 1,816); GT short, median 3.6 s to 0.17 s, worst 20 to 1.0 s; the exposure notes 3.8 s to 0.04 s in total.
With signups ticked, UVic's median is 2.0 s: the signups list 20,001 slates of ENG-Y1 per state before giving up
(gone with the signup rewrite). *What is left on UVic:* the covering walk, 3.5 s over 282 states: mostly candidates
that are in no full slate (stranded), each a failing search every state; and about 6 rounds a spot.
**Next, in order:** (1) more speed if wanted: carry "in no full slate" across states where no moved section could
change it, and fewer rounds (keep the solver warm between rounds); (2) ~~Surface the limiting sections~~ built, below. (3) ~~A moved section's reach~~ built, below. (4)
Signups without a slate list (decision of 2026-12-14).
**Open, for Greg: which measure.** The charter says "the fewest extra seats that would seat everyone"; the
2026-12-14 decisions and the ledger goal say "how many of each watch's students can be seated". They differ: one
student who can't be seated may need an extra seat in each of their sections. Column generation works the same for
either, so it was built on today's measure and the change is a small one once Greg picks.

**Limiting sections (built 2026-12-15).** `WatchSeats.Limits` (alone) and `SeatGroup.Limits` (together): the capped
sections with a price above 0, as `SectionPrice` (id, price 0..1), ordinal; empty unless short. What a price promises
(LP duality, no more): a section with no price is one where added seats cannot reduce the shortfall at all, so the
limits are the only places a seat can help; a section with price p would cost at least p more if it had one seat fewer,
and one seat more saves at most p (several limits may need seats together, as in Greg's example, A and B at 1).
Like the named short sections, prices can differ between equally good seatings; they are stable because the start is
fixed per route. Not yet in harms, problems or wording: whether a shortage's "why" should name its limits instead of one
seating's short sections is for the route panel and charter steps. Tests: `GuidanceLimitingSectionsTests` (Greg's
example; an oracle on 80 random timetables re-solving with a cap changed, which found no broken promise; determinism).

**A moved section's reach (built 2026-12-15).** `SpotVerdict.Reach` (`SectionReach`, `PartReach` in
`SectionReach.cs`): for each moved section (a swap partner too) and each judged watch covering it, whether it is in a
full slate before and at the spot, and for each other part of the watch how many of its sections it can share a full
slate with, before and after, out of the total ("B07 now fits 22 of 22 ENGR120 lectures, was 0"). Filled by `Judge`
only (hover and drop), never by `IsGreen`. "Before" is per press (`SpotCache.ReachBefore`), the spot side keyed like the
watch facts (`ReachIn`). `VerdictCheck` recomputes both sides from scratch with plain existence searches and reports
`DisagreementKind.ReachDiffers`. Tests: `GuidanceReachTests` (the B07 shape, a swap, a tampered promise, a brute-force
oracle on random timetables with and without seats, across a drop). The real case on UVic: ECE365 B07 dropped where
MECH-Y3 gets a full slate shows e.g. MECH330 lecture 0 to 11 of 11.
*Speed (UVic, probe, throwaway):* hovering a spot after the drag took a median 0.7 ms, 90% 7 ms. The before side first
cost ~0.83 s on ENGR120 in ENG-Y1 because it read the watch's status through `FactsNow`, which works out the watch's
whole facts with narrowing; it now reads the search's status (12-17 ms). The first hover of an ENGR120 press still
takes ~0.85 s: that is the verdict's own facts for ENG-Y1 (Speed option 6, facts worked out in the background).
Parts are listed per component group, so a course with a lecture and a lab appears twice; the wording step names the
component. Not yet: wording, the screen, and ranking a problem's options by reach.

## Signups without a slate list (built 2026-12-15)

**Built** (Opus brief, Sonnet code, Opus review), as decided on 2026-12-14: a watch's student goes through their
courses in a random order and, for each part, takes a random open section that can still complete a full slate with
what they hold (full sections left out); a student with no full slate on arrival is left out. Visiting a part's open
sections in random order and taking the first that can finish is a uniform pick among those that can. Draws are keyed
by student, run, course id and section id, so they survive a move. `TypicalSignup.MaxSlates` and
`SignupStatus.TooManyWeeks` are gone: every watch gets a figure. Outside students are unchanged. Speed-ups, all exact
(the figures are bit-for-bit the same with or without them): a witness slate per student (a pick in it, or one that fits
beside its other picks, needs no search); a watch with no slate left is dead for the rest of the run. New in
`SlateSearch` (additions only): index-based access, `TrySlateWith`, `FitsInSlate`. Tests in
`GuidanceTypicalSignupTests`: a 65,536-slate watch, every placed student holds a full slate and no section goes over
(random timetables), a uniform pick among the sections that can finish, nobody with a slate left is stranded. No
existing test's figures changed.

**Too slow (probe, one core, throwaway; sizes = each watch's median section cap, 500 runs):** one timetable's signups
with seats take about 4.0 s on GT and 4.6-4.9 s on UVic; with even shares (cohort up to 2,000) 73 s on GT and 101 s on UVic,
because the big watches, which had no figure before, now run 2,000 students 500 times. Real sizes are bigger than the
median caps, so seats would be slower still. The witness shortcut gained only about 20%, so the searches are not the main
cost; that guess was wrong (see the profile below). UofT was not timed (the probe ran out of time).
**Options for Greg (not taken):** fewer runs (500 to 100: five times faster; the bad year is then the 95th percentile of
100); a smaller even-share cohort (2,000 to 200: ten times faster for the big watches; coarser shares); signups left off
the drag map and worked out only after a drop (or on hover, in the background), saying so on the map; profiling the
per-student loop (unknown gain, perhaps 2-3 times). They combine.
**Profile (UVic, 100 runs, timers in the loop, throwaway; 2026-12-15).** The searches are the cost. Even shares for
ENG-Y1 (cohort 2,000) take 19.3 s: 400,000 searches that find a slate (8.7 s, about 22 microseconds each) and
1,040,000 that find none (8.0 s, about 5 a student); sorting sections by draw 1.6 s, the fit shortcut 0.36 s, the
rest under 0.3 s. MECH-Y3 3.0 s, the small watches about 0.1 s. With seats (all four watches, 100 runs) 1.06 s: searches
0.44 s, and sorting the arrival order 0.28 s (many outside students, sorted with a comparison function every run).
**Exact fixes this points to (none changes a figure):** (a) a search made for this question: each section keeps a
bit set of the sections it can share a slate with, and the search narrows every unfilled part as it goes, so a dead
end shows several steps sooner (forward checking; the shared walk stays as it is); (b) a section found in no open full
slate is set aside for the rest of the run, since sections only fill (it could never be picked again); (c) the arrival
order sorted on plain number keys, with the rare tie put right by rank.
**Built the same day** (Opus): `SlateBits` (bit sets per candidate, forward checking, the part with fewest choices
first; built once per `SlateSearch`, `SlateSearch.Bits`); a section in no open full slate for a student holding
nothing is set aside for the run; the arrival sort on plain keys. `SlateSearch.TrySlateWith` (added earlier the same
day) is gone again. Test: `SlateBitsTests` (agrees with the walk on 80 random timetables, both campus rules, a freed
section, random fixed and closed sections). *Effect (500 runs, one core, figures identical to before):* UVic even
shares 101 s to 26 s, seats 4.9 s to 2.0 s; GT even shares 74 s to 48 s, seats 4.0 s to 3.2 s. Still far too slow for
a drag; GT's remaining cost is not profiled yet.
**Even-share cohort capped at 200** (Greg, 2026-12-15; was 2,000): the cohort is made up, so its size only sets how
finely the share is measured. *Effect (500 runs, one core):* even shares GT 48 s to 5 s, UVic 26 s to 3 s; seats
unchanged (GT 3.2 s, UVic 2.0 s). Shares left out barely move, e.g. UVic ENG-Y1 15.1% to 14.9%, MECH-Y3 7.4% to 7.5%,
GT NRE-Y1 8.0% to 7.5%, ME-Y2 6.2% to 5.5%. Still too slow for a drag: whether signups run during one is open.
**Open: one sitting or a course at a time** (Greg, 2026-12-15, undecided). Now a student registers in one sitting,
so nobody is blocked part-way: they only take a section that keeps an open slate, and only an arrival with no open slate
is left out. Greg's alternative: a course at a time with other students in between, late students taking whatever
fits rather than only full slates (more realistic). It needs more assumptions (courses per turn, rounds, re-picking),
a new figure ("missing a course") with approved wording, and more runs for the same steadiness. Opus recommended
keeping one sitting for now and later running both on UVic's real moves in a probe: if they always agree on which move
is worse, the simpler one is enough.
**Probe: clusters and repeated questions (2026-12-15, throwaway, kept in Claude's scratchpad only).** Two exact ideas,
both rejected by the data. (1) Parts no section of which clashes with another's are independent, so a search could be
limited to its cluster: the big watches are one cluster (UVic ENG-Y1 10 parts in 1; GT ME-Y1, ME-Y2, ME-Y3, NRE-Y1,
NRE-Y2 all one); only small ones split (CIVE-Y3 15 parts in 13). (2) Keeping answers ("no" holds for the rest of the
run, "yes" while its slate stays open): on the big watches 0-2% of questions repeat since the last fill and 0-1% repeat
an earlier "no" of the run (ENG-Y1 147,000 searches per 100 runs); only small watches repeat much (NRE-Y3 up to 56%),
and they are cheap already. What is left: the cost of each search (not profiled since the bit sets), fewer runs (a move
is judged by before against after with the same students' draws, so the difference is far steadier than either figure
and could stop early once it is clear), and where signups run (a drag map needs a few ms a spot: out of reach).
**Probe: does the seat program see registration risk? (2026-12-15, throwaway, kept in Claude's scratchpad only).**
Greg's idea: use the seat program's prices (a slate costing more than the watch's value pushes others out) to spot
registration risk without simulating. Per watch alone on UVic and GT, at its median cap and at "tight" (the most
students that just fit), 25 random students' slates (built as the signup builds them, every seat open) each had their
seats taken away and the program re-solved: the exact waste of that choice. **Every waste was 0** on all 10 watches
(sanity check: taking a slate's seats while keeping every student leaves the program 1-3 seats short, so the test
works). A random student's choice, made with every seat open, never costs another student a seat on this data.
**Most simulated losses come from outside students.** At tight, signups left out (with outside students / without):
UVic ENG-Y1 50.8 / 4.1, MECH-Y3 26.2 / 0, ELEC-Y3 15.7 / 0, CIVE-Y3 2.7 / 0; GT NRE-Y1 48.6 / 0.3, ME-Y1 19.5 / 2.8,
ME-Y3 8.8 / 4.9, ME-Y2 8.6 / 0. The model makes outside students the seats left over in each part (caps less the
watch's students), so every part ends exactly full, and they take any section at random: they crowd the watch out of
the sections it has fewest alternatives to. The watch's own random choices lose 0-5 students. So the signup figure
mostly measures the assumption "every course fills, the rest of the class registers at random".
**Ideas this suggests (not built):** (1) a cheap estimate from the seat program's best placement (where the watch must
sit) against where outside students would land at random (an even spread over the part): expected overflow per
section, which also names the sections; (2) Greg to decide whether every part should be assumed full.
**Probe: waste on made-up bad shapes (2026-12-15, throwaway, kept in Claude's scratchpad only).** The watch alone at
its maximum, no outside students: waste of a random first choice (200 samples) against 500 signups. Shapes built by
hand, each clash its own half-hour. Controls (everything fits; two separate blocks): waste 0, nobody left out. Zigzag
(A1 fits B1 and B2, A2 fits B2 only, 30 seats each): 29% of first choices waste a seat, signups lose 18%; same with
uneven sizes (10/50): waste still 29%, loss 6.6%. Ladder of 5: waste 48%, loss 10.5%. Chain through 3 courses (each
pair looks safe): 28%, 19%. Greg's drawing (caps 25): 12%, 11%. 15 random small timetables: every one with waste lost
students (4-15%); of the eight with no waste, six lost nobody and two lost some (0.02 and 5.5%).
**What it shows.** (1) Waste flags sharp bad shapes, where a choice is wrong even with every seat open, and can name
the choice (which sections, together). (2) It misses shapes that only bite as seats fill: "one lab misses half the
tutorials" (L1 fits T3 and T4 only, all 25 seats) has waste 0 but loses 6.3%; at the start T3 and T4 have room to
spare, and the squeeze comes when others have filled them. The real timetables' small losses are probably this kind.
(3) It does not give the amount: n x waste overstates (zigzag 17 against 11, ladder 48 against 10.5), and equal
waste gives different losses as sizes change. Not built: waste measured part-way through (after placing half the
students), which would catch the squeeze at the cost of simulating again.

**Can the seat program spot registration traps without simulating? (2026-12-18, Greg with Opus; no code changed).**
Greg's own write-up of the program, its dual and column generation: `docs/dev/LPstrategy.tex`. In his terms a watch is
a multipartite graph, a slate an N-clique (one section per part), and his program maximises the number of slates
within the caps; the app's seat check instead fixes the students and minimises extra seats.
*Greg's decisions:* caps are hard, so "add seats here" is not realistic advice; the flag is "the students placed would
likely fall below a fraction of the target the user sets" (a flag for one student lost is useless); the user's
reserves are the capacities and the rest of the class is left out (do not assume every course fills); the objective
is watch students placed, not seats filled. Still open (Greg): flag on the average loss, or on the risk of a bad year.
*Literature:* the price test is standard: network revenue management's bid-price control (Talluri and van Ryzin 1998;
a leg = a section, an itinerary = a slate, accept if fare >= the sum of bid prices). It is built to refuse customers,
not to predict uncontrolled losses, and non-unique prices (degeneracy) are a known problem there. Müller and Murray,
"Comprehensive approach to student sectioning" (2010, UniTime) place students themselves; they judge free
self-registration by simulation (10 runs) and steer with per-section "expected space". Nothing found predicts an
unguided registration's loss for a given timetable without simulating.
*Findings (throwaway probes, removed; details in Claude's scratchpad only):*
(1) Early-stopped signups work: batches of 10, at least 20 runs, stop when mean loss +- 2.58 standard errors is wholly
on one side of the cutoff. On UVic and GT watches alone (median and tight sizes) and the made-up shapes, at cutoffs
90/95/98/99%, it never disagreed with 500 runs; nearly all stop at 20 runs (about 1/25 of the cost); only losses within
a fraction of a percent of the cutoff run long (ENG-Y1 tight at 99%: 500). The watch's own choices lose little on real
data: 0 at median sizes, at most 2.6% at tight.
(2) A sampling flag (imaginary students with every seat open; flag a priced section whose expected demand is over its
seats) fails: it fires where nobody is lost and its size does not track the loss. Over-demand only says a section fills
early; students are lost when the seats left over cannot form slates. It cost no less than 20 signup runs.
(3) The app's prices at one student past the max price every full section at 1 (that student needs a seat in every full
part): they are not Greg's program's prices. Naming traps needs his program solved.
(4) Greg's program re-solved after every student of simulated signups (made-up shapes, every slate listed): every
wasteful choice (z before - 1 > z after) was priced above 1 at that moment by the most favourable optimal prices (the
LP "max y(S) over optimal prices"); the solver's one set caught 67-100%. Most traps bite from the first student; squeeze
shapes first waste 56-74% of the way through, where starting prices see nothing. Comparing the best allocations before
and after names who is shut out (3-course chain: one student on A1+B2+C2 costs an A1+B1+C1 place and an A2+B3+C2
place); the allocation is not unique either, so a stable comparison (least change) is needed.
*Where it stands (Opus's suggestion, not decided):* build the "whether" first (early-stopped signups, no outside
students, a cutoff). Before building the "why" (Greg's program with column generation, the best-price LP, the stable
comparison, approved wording), probe the real watches that lose students (ENG-Y1 and ME-Y3 tight) to see whether real
timetables have traps worth naming. Also open: whether to replace the app's extra-seats program with Greg's.

**Probe: what naming traps costs on real watches (2026-12-19, Opus; throwaway, removed; no other code changed).**
Report, probe code and raw output are outside the repo, on GregDesktop only: Claude's session notes folder,
`trap-cost-probe-2026-12-19.md` and `ZzTrapCostProbe.cs.txt`. Data: UVic `ENG-TT.db` and GT `ENGR-TT.db`, caps as
the seats, no outside students, tight sizes (each watch at the most students that just fit; watches sharing a usable
section register together, scaled down by one common factor until all fit: GT ME-Y1 311 + NRE-Y1 513). Debug build,
one core, 3 replays per group.
*Whether:* early-stopped signups with linked watches together take 0.16 s for 20 runs on ENG-Y1 (470 students) and
0.42 s on ME-Y1 + NRE-Y1 (824); 500 runs take 4-10 s. The early stop again never disagreed with 500 runs (ENG-Y1 at
99%: 140 runs; ME-Y3 at 98%: 50; everything else 20).
*Why:* Greg's program by column generation (slates priced by `SlateSearch.CheapestSlate` with the section duals), in
one `HighsLpSolver` kept open for the whole replay: after each student, lower the seats of that student's sections and
the watch's students by one (`changeRowsBoundsBySet`) and re-run from the last basis. A warm solve takes 0.1-0.8 ms
(the worst about 320 ms), a whole replay 0.04-1.2 s. Solving from scratch takes 7-360 ms each, 40 s to 5 min a replay,
so the warm solver is what makes the why affordable; the app's seat check does not solve this way today. Halving
(placed so far + most still placeable never rises, so its drops are found by bisection) found the same wasteful
choices as solving after every student in all 9 replays, and needs 2 solves when there are none; with warm solves it
saves little, without them it is the fallback. The best-price LP (row generation) takes 2-6 ms per wasteful choice
and priced all 53 above 1; the solver's own prices missed 3, each the first wasteful choice of its run. The dual
objective matched z in every solve.
*What real traps look like:* 53 wasteful choices (ENG-Y1 37, ME-Y3 16; ME-Y1 + NRE-Y1 none). Every one cost only the
chooser's own watch, none crossed watches, so the cross-watch check (one watch's only option, one of several for
another) explained none. In each run the first came 74-86% of the way through registration: squeezes, as the made-up
shapes predicted. Average losses at these tight sizes are small (ENG-Y1 0.9%, ME-Y3 2.7%). ENG-Y1: CHEM150 labs B03
and B04 fit only ENGR141 lecture A01, while B01, B02 and B05 fit A01 or A02; late on, students taking A01 with B01 use
the A01 seats B03 and B04 needed. Between the two sections the best prices name, the rule "the chosen lab also fits
another lecture; some other lab fits only this one" labelled 37 of 37 ("A student took CHEM150 B01 with ENGR141 A01.
B01 also fits A02; but CHEM150 B03 and B04 fit only A01."). ME-Y3: recitation ME3017R A01 fits only three of
ME3345R's five recitations, while C01 fits all five; the looser rule ("fits fewer" instead of "fits only") labelled 12
of 16, and 4 got no label.
*Not tested:* whether these zigzags can be found without the prices (the built inside-exposure finder may spot ENGR141
A01); real sizes (fewer traps expected); a Release build. UBC's linked watches were covered on 2026-12-18.
*Where it stands:* real watches have nameable traps, and the why step is affordable in the background, for flagged
watches only, with the warm solver. Still open: switching the seat check to Greg's program; the label wording (Greg
approves wording before coding).

**Fixing a section whose problem needs several meetings moved (Greg with Opus, 2026-12-20/21; probe, no code
changed).** The case: ECON101 A meets Mon, Wed, Fri 10:00 and is stranded because Mon and Wed clash with MATH100 001
(Mon, Wed 10:00, the only section). Moving one meeting alone never fixes it, so every spot of that meeting's map is
yellow ("Harms nothing, but doesn't fix it"), and a first drop reads as a dead end. The worked example with sister
tutorials STAT200 T1 (Mon 13:00, Thu 13:00) and T2 (Mon 15:00, Wed 13:00) and ENGL100 001 (Wed 15:00-17:50) shows
the pitfall: with Wednesday ignored, Mon 13:00 and Mon 15:00 both look fine, but only Mon 15:00 leads to a fix (then
Wed 13:00); Mon 13:00 forces T2, which takes Wednesday's only free time.
*Greg's proposal (not decided):* "I need to move this" stays one meeting at a time, colouring safety only. "I want to
fix this" knows the problem, so TermPoint finds which meetings are involved (leave each out and search again: cheap).
(1) If they follow a meeting pattern (same start; possibly a box "keep the pattern in any solution"), one map moves
them together, at the cost of one meeting's map. (2) Otherwise the meetings are numbered 1, 2 on the grid; meeting 1's
map marks a time if meeting 1 can move there without harm *and* some time for meeting 2 then completes a fix that
harms nothing. That mark is not today's green (fixed and nothing worse): it is "something to try", shown as a
separate look (a green frame), and step 2's map is today's exact map. Opus's additions: pointing at a framed spot
says where meeting 2 could then go; the user may start with either meeting.
*Shortcut idea:* a move's effect depends only on what the section then runs into (its clash list: watch sections,
instructor and room bookings), and a shorter list never does more harm (more slates, no new stranding or bottleneck,
seats no worse), so meeting 1 need only be paired with meeting 2's unbeaten times (no other time runs into a subset).
Not true for registration risk: an extra option can make a trap (the CHEM150 zigzag).
*Probe (throwaway, removed; report, code and raw output outside the repo, on GregDesktop only: Claude's session notes
folder, `two-meeting-probe-2026-12-21.md`, `ZzTwoMeetingProbe.cs.txt`).* UVic `ENG-TT.db` and GT `ENGR-TT.db`,
Spring; plain and seats (median section cap, students placed); one core, Debug build, cold caches.
(1) Real two-meeting problems: UVic none (its 7 stranded sections meet once); GT 12 (8 sections), every one with both
meetings at the same start. The together map found 3 greens for MATH2551 A01-A04 and none for ECE3710 R, MATH2551 R1
and R02, ME3017 R, where trying every pair of separate times found no fix either: on this data moving them separately
never found a fix that together missed. The together map costs 10-30 ms (about 100 ms with seats).
(2) The 1-2 map costs about 1.5-2 times today's map of one meeting: GT real 0.2-2.3 s (today's 0.04-0.14 s); made-up
"move both meetings" cases on ENG-Y1 sections 2.2-12.5 s (today's 1.3-6.1 s; nearly every spot there harms nothing,
so each pays the full harm check) and on GT ME-Y1 sections 1.2-3.0 s (0.7-1.7 s). Most of it is meeting 1's own harm
check; with a fix, the first or second partner time usually works; with none, every partner fails in about 0.3 ms.
(3) The shortcut never disagreed with trying every pair (22 cases), except where its only clean partner time
collided with meeting 1's new time (Fri 18:30 with a clean Fri 18:30 or 19:00): skip those and take the next best.
It saves little: trying every partner time and stopping at the first that works is nearly as fast, and at UVic most
times are unbeaten anyway (median 33 of 47); at GT a meeting has 2-3 (evening times that run into nothing).
(4) Seats are most of a joint check's cost (20-50 ms against 1-15 ms plain); the warm solver is the next saving.
*Not covered:* registration risk; Release-build times; caches carried between presses as the app does.

**Direction: drag first, the map switched off (Greg, 2026-12-21; decided, not built).**
*Why.* Real timetables stray from the official grid. UVic's Spring timetable against UVic's own sequence sheet:
about 60% of lectures sit exactly on one block, labs and tutorials much less (ENGR120's Wed/Fri 9:00 and 11:00,
ECE's Mon/Thu 1:30 labs, tutorials at 6:00 pm); full counts outside the repo, on GregDesktop only, Claude's session
notes folder, `uvic-sequence-adherence-2026-12-21.txt`. TermPoint's start-time lists are also the same every day (UVic's
differ: Mon/Thu 80-minute blocks, Tue/Wed/Fri hourly) and match a meeting only of exactly their length (backlog
line, 2026-12-21). The analysis needs neither: it works on actual times, to the minute. Only the map's list of places
to try does. And the map only ever answered "one move or one trade from here": "nothing works" would mislead, since
some fix always exists, often one only the user can see because it involves other considerations.
*Decision.* Put off proposing where to move (the map). Make experimentation painless instead: good answers while
dragging and after the drop, and easy back-out, so the map's first-move predictions are not much missed.
*Shape (example: Bob and ECON101 A, stranded by Mon and Wed 10:00).* (1) The answer while holding: the bar asks the
judge about the place under the pointer when it rests ("Still stranded: Wednesday 10:00 clashes too"), and drops the
question if the pointer moves on. A two-meeting problem says which other meeting must move too (the leave-out test).
(2) A running "since you started" summary: the net effect of the moves so far ("ECON101 A fixed, 3 moves, nothing
worse"); the judge already measures harms against the route's start. (3) Back-out at two sizes: Undo for one move,
one step to put the whole experiment back. (4) Order: instant parts first (stranding, new clashes, narrowing), then
seats with a small progress mark the user may wait for rather than drop (Greg's idea), then registration risk on a
longer rest or after the drop.
*Keep the map returnable.* One judge for the hover, the drop and, later, the map (never a second, simpler one: they
could disagree). The candidate lists (legal starts, patterns, trades) stay map-only. The map's code and tests stay,
switched off behind a developer setting, not deleted, so they keep compiling and passing.
*Engine as it stands.* The judge takes any day and start, off-grid included; the check after a drop works on any
before and after. The shared store keys seat answers by the moved section's clashes (places with the same clashes
share one answer), never re-solves seat groups a move doesn't touch, and keeps work finished for a place the pointer
has left. Missing: a warm seat solver kept open across hovered places and into the drop (each solve opens a fresh one;
2026-12-19 probe: a re-solve takes 0.1-0.8 ms warm against 7-360 ms fresh). Seats cost about 0.02-0.05 s a place fresh
at GT and UVic sizes, so the progress mark matters mainly on UBC-size watches and for registration risk.
*Open.* Wording (Greg approves before coding); the "put it all back" control and where the summary sits; whether the
1.2.5 drag box becomes this or sits beside it; whether registration risk waits for the drop. (The ledger's steps
were rewritten for drag first the same day.)

**Drag first: judging in stages, the map switched off (built 2026-12-21; Opus, with a Sonnet coder for the engine).**
*What a user sees (map off, the default).* Bob holds ECON101 A's Monday meeting and stops on Tuesday 14:00. After
150 ms at rest the bar shows the quick answer ("Tue 14:00 · Fixes it; nothing worse so far. Checking seats…"), then
the seat answer, then registration risk, each as it comes. If he moves on, the question is dropped; what was worked
out is kept for the drag, so coming back continues from there. Nothing is coloured, a click on a meeting shows nothing,
and no trade is offered. A route with no watch sized or ticked is complete at the first stage: no mark.
*Engine.* `JudgeStage`: Quick (watch facts, clashes, the fix, inside notes, reach; no seat state, and the narrowing of
a watch counted in seats now is held back, since seats judge it), Seats (plus the seat check, no signups), Full
(today's verdict, unchanged). The verdict carries its stage (`SpotVerdict.Stage`, `IsComplete`); `SpotJudge.Effective`
makes it Full when nothing more could change it (no seats; or Seats with no ticked watch). A seats-only seat state
(`SeatState.SeatsOnly`, `SignupsRun` false) is cached per key beside the full one, and the full one is finished from it
(`WithSignups`), so the seat program is solved once per key whichever comes first. `swaps: false` looks for no trade.
After a drop, `VerdictCheck` compares only what the promise's stage covered and never runs signups for a Quick or
Seats promise; a Quick promise that held narrowing back for a watch the drop leaves uncounted shows as a missing harm
(true: the bar never said it).
*The switch.* `TERMPOINT_GUIDANCE_MAP=1` brings the map back exactly as before; the map's tests run with it on. With it
off, `MapSectionId` is null, so the view's map keys, clicks and spot layer stay inert; a lift calls `Hold` instead of
`ShowMap`. In both modes the grid now tells the route "no place" over a place the drop would refuse, so the bar never
keeps the verdict of a place left behind.
*Tests.* `GuidanceStageTests` (6): each stage is Full less what later stages add, on about 3,500 spots of random seat
timetables; the stage is Full when nothing more could change; no trades changes nothing else; no disagreement for
Quick and Seats promises; a seats-only state lists no watch as unchecked for signups; seats then full solves once.
Four map-off tests in `GuidanceRouteViewModelTests`. Registration risk came up on only 6 of those spots, so the
Seats-against-Full risk path is lightly tested. Guidance and grid areas: 590 passed, 8 skipped (local-data ones).
*Draft wording (Greg to approve):* the hint "Drag the meeting and rest on a place to see what it would do."; "Fixes it;
nothing worse so far." and "Doesn't fix it; nothing worse so far." for an unfinished verdict; the marks "Checking
seats…" and "Checking registration…". The line after a wrong promise still says "the map didn't show this", though
there is no map now.
*Not done:* the warm seat solver (one model kept open across places and into the drop); timing the stages on real
data; registration risk runs last while the pointer rests (whether it should wait for the drop is Greg's question);
each seat key keeps its seat model for the press (memory, not measured). *Not checked in the running app.*
*The answer by the pointer (Greg, 2026-12-21, same day).* Trying it on UVic, Greg missed the 1.2.5 box beside the
pointer, which a route had hidden since the map days. With the map off, the route's verdict line now goes in that box
(`GuidanceRouteViewModel.PointerLine`, attention border when the place is worse, fixes with new problems or can't be
judged for a watch), wrapped at `AccessTipMaxWidth`; the bar keeps the heading and the route's state. One answer, not
two that measure different things. The line still starts with the place's time, which the drag label above it
already shows (wording later). With the map on, nothing changed.
*Watches in colour, not sentences (Greg, 2026-12-21, tentative).* On FAS-TT's ENVE-Y2, which reaches into many
watches, the sentence in the box was too much to keep reading while dragging. Now the box lists the route's watches
that cover the held section, in a fixed order, one row each: red when the move makes it worse, with why ("Strands
CIVL204 101", Greg's example), green only when it fixes a problem the user set out to fix (ticked in "Also fix", or
the route's current watch problem), grey for no change. So "I need to move this" with nothing ticked shows only grey
and red. A watch both harmed and fixed gets both rows; a shared seat shortage marks every watch of its group; a
clash is its own red row. What is still being checked or can't be checked goes in one small muted line under the rows,
never as a colour (Greg: "some other way", how not yet settled). Code: `GuidanceText.PlaceRows`, `PlaceFooter`,
`GuidanceRouteViewModel.PointerRows`; tests `GuidancePlaceRowsTests`. Draft reasons besides Greg's. Not settled:
whether the slate counts (the reach) belong anywhere now (Greg: of little interest once seats are in); a per-watch
green when one of several ticked problems is fixed (now green only when all are); the dot size has no AppLayout key yet
(a lookup with a fallback, `GuidancePlaceDotSize`).
*Marks revised (Greg, same day).* Grey reads as "not working" or "not applicable", but nothing worse is good news; and
a problem solved must stand apart from a steady green. So: red dot = worse, green dot = nothing worse, green check =
a problem the user set out to fix, solved. The plain 1.2.5 drag box (no route) gets the dots too: red when the
watch's change is a loss (`WatchChange.HasLoss`, now on each `WhatIfLine` as `IsLoss`), green otherwise. One helper
draws the mark for both (`ScheduleGridView.MarkedLine`).

## The route panel, slice 1: the watch's own settings (built 2026-12-21)

Greg chose the route panel next: seats and registration risk can't be judged in the app until a watch can be
given students. Built beside Multi-campus in the watch detail, saved through `AccessWatchToggler.SetStudentsChoose`
/ `SetStudents` (both existed, tested): the "Students choose their own sections" box (approved label and tooltip of
2026-12-11) and a Students box (approved 2026-12-21: label, tooltip, not-saved line). The Students box saves on
leaving it or Enter; blank clears the size; anything but a whole number of at least 1 turns it red and saves
nothing; a redraw for any other reason keeps what is typed (`_studentsSeen`). Read-only: both refused with the
read-only tip, the box goes back. The save code for the watch's settings is one helper now (`SaveSetting`).
`AccessStudentsBoxWidth` and `GuidancePlaceDotSize` are in AppLayout. MinimumVersionToWrite: both fields are in the
tag's JSON, kept by older versions (PersistedRecord) and harmless to them; no bump expected (to confirm when the
release question is asked). Next slices: the overage setting; the panel (problems with Why, options, trail, ways
out); the since-you-started summary and putting it all back.

## The seat figure on a watch (built 2026-12-21)

Greg, on UVic ENG-TT with 300 students and caps: a sized watch should show a seating number in the Access tab,
even when it is below the watch's students. This also settles the ledger's open question "fewest extra seats or
students seated": students seated, for the figure. `SeatCheck.MostSeated`: the same column generation as the
shortfall program, with an "unseated" column of cost 1 per watch and no extra seats; the pricing step is unchanged
(a watch's value is then at most 1). Per watch alone, so a true ceiling ("at most"); watches sharing sections may
seat fewer together, and per-watch figures for a group have no single answer. Why it differs from the shortfall: a
student short in three parts costs three extra seats (`MostSeated_CountsStudents_NotExtraSeats`).
`AccessState.SeatedOf` works it out on a worker thread once per snapshot (old figures drop at once; a result for a
stale snapshot is thrown away) and raises `SeatedChanged`; the tab's row line and the detail's health line add
"Seats all 300 students" or "Seats at most 248 of 300 students" (warning colour; approved wording; the hover is a
draft). Nothing for no caps, no full slate, or no solver (the browser demo).
**Found on the way:** the app never passed seat rules to the engine (`AccessInputs` got `SeatRules.None`), so the
stored overage and the default section capacity were ignored, in routes too. `AccessState.Compute` now passes the
stored overage (`IAccessSeatSettingsRepository`) and `AppSettings.DefaultSectionCapacity`. Not timed on UVic yet.
*The watch's line leads with its students (Greg, same day).* "ENG-Y1 · 470 students · 4 sections stranded · 1
section without times": the first figure is the most students the watch's sections can hold alone, goal or not
(`SeatCheck.MostHosted`: `MostSeated` with every watch given a million students; a full slate with no capped
section has no limit). It replaces the full-slate count, and conflicts are no longer said, in the Access tab's row
and the watch detail only (`HealthPhrases(seats:)`; both still counted, a course checked alone and every other
caller unchanged). The goal comparison ("Seats at most 248 of 300") is gone from the line for now; more figures
(with the other watches) to come. Drafts: "Counting seats…" while it is worked out, "No seat limit", the hovers;
with no solver (browser demo) the line keeps the full slates. `AccessState.HostedOf` / `SeatsPending` /
`SeatsChanged`; with no synchronization context (unit tests) it is worked out at once, with no event.
*The drag box shows the students figure (Greg, same day).* Without a route, each line of the 1.2.5 drag box leads
with the watch's students figure at the spot under the pointer instead of its full slates: "still 470 students",
"would hold 452 students (470 now)" (red dot: fewer), "would have no seat limit" (drafts, `AccessText.WouldHoldText`).
`RunDragAccessAsync` runs `SeatCheck.MostHosted` on the what-if view for the touched watches only, after the what-if,
off the UI thread; the figure now comes from `AccessState.HostedOf`. Not cancellable mid-solve (checked after), and
not timed: the what-if alone was under 2 ms, the seat programs may take far longer on UVic. The section card's
"If applied:" lines keep the slates (no `seats` given).

**Signups on every core (Greg, 2026-12-21, to get a feel for it in the app).** The plan for feasible registration
checks is early-stopped signups (ledger); meanwhile `SignupSimulation.RunOnCores` splits the 500 runs over every core
(one simulation per core, built one after another first; runs dealt out in turn). A run's draws come from its run
number alone, so the figures are exactly as before (the guidance tests pass unchanged). The seat programs, the drag
box's figure and the route's quick and seat stages stay on one core.

## Early-stopped signups for the route's harm check (built 2026-12-21)

Greg's chosen route to registration checks a route can afford (ledger step 1). Opus coded it (design-heavy, one
area). *What changed for a user:* nothing on screen; the registration stage after the seat stage and the check after
a drop come back several times sooner (below).
*How it works.* A typical signup is no longer 500 runs up front. It is made with a **first look** of 20 runs
(`TypicalSignup.FirstRuns`; the record's `Mean` and `BadYear` rest on those, `SignupRisk.Runs` says so), and keeps
its runs behind it (`SignupRisk.Source`, a `SignupRuns`: thread-safe, extended a batch at a time, simulations kept
until all 500 are done; shared through the memo per group key as before). The harm check compares two signups with
`TypicalSignup.Compare`: run i of each is paired (same students' draws), and it adds 10 runs at a time until the
average per-run difference, give or take 2.58 standard errors, lies wholly on one side of the harm line (one student;
one in a hundred of the cohort for even shares); at 500 the average alone decides, which is exactly the old rule. A
run never changes once made, so the answer is the same however much was worked out before (the check after a drop,
which starts from scratch, agrees with the promise). Two records with the same runs (a group the move doesn't touch)
are equal without a run more. A harm's `RiskWas`/`RiskNow` are now the comparison's averages over the runs it used.
`IsWorse` is `Compare(...).Worse`. `SignupSimulation.RunOnCores` is gone (`RunRange` replaces it).
*Equality.* `SignupRisk` equality ignores the runs behind it (two signups worked out separately for the same
timetable are equal), so the determinism tests still hold.
*Evidence.* Probe on UVic and GT (Spring; every watch ticked; median-cap and "tight" sizes; 284 moves, 1,462
comparisons): **no disagreement with 500 runs**; 1,434 stopped at the first look; the long ones sit within a fraction
of a student of the line (ME-Y1 1.02: 500 runs; ME-Y3 0.74: 270). Cost a move (after's first look plus the
comparisons; 4 cores, Debug): 86-239 ms against 0.7-3.3 s more for 500 runs. Report, code and raw output outside the
repo, on GregDesktop only: Claude's session notes folder, `early-stop-harm-probe-2026-12-21.md`,
`ZzEarlyStopProbe.cs.txt`, `zzes-*.txt`. Tests: `GuidanceEarlyStopTests` (5; on 296 random crowded timetables none
answered differently from 500 runs, average 49 runs); guidance area passes.
*Caveats.* The stop rule's error rate is about 1 in 200 per check, and it checks up to 49 times, so a wrong early stop
is possible very near the line, never far from it (the tests assert agreement beyond half a student). A comparison
that needs more runs can't be cancelled mid-batch (the old 500 runs couldn't either). The bad-year figure now rests on
20 runs (the second worst); nothing shows it, and what it should rest on is still Greg's question. Timed since: next section.

## The after-drop wait on UVic (timed and fixed 2026-12-21)

*What a user met.* Bob drops ENGR120 A08 on Thursday 11:30. The move is saved at once, but the route bar said it was
working this out for almost two minutes, and the next drag's checks waited behind it. Now: about 2 s.
*Cause.* When a drop makes a watch worse, `RouteAnalysis.Of` lists the sections whose move could put it right. If the
only harm is in seats or registration, that means freeing every section of the watch in turn, each with its own seat
state and signup comparison (up to 500 runs near the line). ENG-Y1 took 27-110 s. Nothing on screen reads the list.
*Fix.* The list is worked out when first read (`DeferredList`, `RouteAnalysis.Of`); the answer is the same. **The route
panel must read it off the UI thread**, and will need it faster, or shown as it comes, before it can rank options for a
seat or registration harm.
*Times* (probe calling `RouteSession` as the app does, Debug, 4 cores, 32 drops per setting; every watch ticked; "tight" =
the most students each watch can hold, "short" = 10% more):

| | tight: median / 90% / worst | short: median / 90% / worst |
|---|---|---|
| Route start | 0.73 / 0.81 / 1.3 s | 0.75 / 0.79 / 0.80 s |
| Resting on a place: quick | 3 / 29 / 55 ms | 3 / 35 / 66 ms |
| then seats | 29 / 44 / 57 ms | 27 / 42 / 55 ms |
| then registration | 0.14 / 0.26 / 2.0 s | 0.11 / 0.31 / 2.9 s |
| After a drop, before the fix | 0.29 / 0.87 / 32.7 s | 0.30 / 1.9 / 111.8 s |
| After a drop, now | 0.32 / 0.81 / 2.4 s | 0.30 / 0.75 / 3.4 s |

No promise was wrong in any run. *So a route didn't need the warm seat solver* (built later the same day for the watch's line). What is left of the worst waits is the
from-scratch check repeating a signup comparison that sits close to the harm line. The watch's students figure, alone:
ENG-Y1 0.30-0.36 s, the others under 0.1 s, so the drag box's figure trails the pointer by about that on ENG-Y1.
*Not covered:* the running app, where the Access tab recounts seats on the same cores after a save. The stored UVic
watches had no students and no tick when copied; the probe's sizes were set on the copy. Tests: the guidance area
passes (328, 8 skipped); `AGroupMateHarmedThroughSeats_IsWorseAndChecked` pins that the analysis does not list the
options. Probe code and raw output: Claude's session notes folder on GregDesktop (`ZzAfterDropProbe.cs.txt`, `zzad-*.txt`).

## The watch's line: alone, then with the others (Greg, built 2026-12-21)

Greg: how to trade seats between watches is the user's call, not the app's. "470 (410) students": the most the watch can
hold alone, then the most it can hold while every linked watch still seats its minimum. When they can't: "470 students
(note)", the note in red, the hover naming the watch. The minimum is the Students box (Opus's reading: Greg wrote
"minimum" and asked for no second box). The figures, the note and the
hovers are approved wording (Greg, 2026-12-21).
*Linked* = a watch with a number, sharing a capped section, directly or through another such watch. No linked watch with a
number: no second figure. A linked watch that can't be checked (too many courses, solver failed): no second figure
either, and nothing says why yet. The hovers say "at or below capacity"; with an overage set the figures count those
seats too (ledger question).
*Engine:* `SeatCheck.MostHostedWithOthers`. First the linked watches alone (anyone left over: `OthersShort`: those short on
their own, else all of them); then the watch filled with the others held (no unseated column), starting from the first
program's slates so it always has an answer. A price may be above 1 there (one seat can free several).
*Truth:* two watches' brackets are not reachable together.
The drag box still compares the figure alone ("would hold 452 students (470 now)").
*Tests:* `GuidanceHostedWithOthersTests`; on 300 random timetables the same as the whole program written out.
*Real data:* **UVic's four watches share no capped section, so no bracket ever shows there; use GT.** GT with minimums at
60%: ME-Y1 500 (330), NRE-Y1 824 (524). Time for all watches before the warm solver: UVic 0.4-0.5 s, GT 4.3 s.
*Why GT is slower (probe, first figure alone):* about 95% of the time is the solver, starting from nothing every round, 5-7 ms
a round on both schools; finding the next slate takes under 10 ms in all. GT needs more rounds, in two big first-year
watches: NRE-Y1 143 rounds, 0.95 s; ME-Y1 82, 0.57 s (one part of 96 sections, one of 50). UVic has one big watch, ENG-Y1:
61 rounds, 0.35 s (largest part 35). The number of slates is not the cause (ENG-Y1 2 billion combinations, NRE-Y1 38
million) (`zzwhy.txt`, session notes).
*The warm solver (built the same day):* the program is written once, each new slate is added as a column and the solver
goes on from its last answer (`SeatSolver.Open`, `OpenProgram`). GT 4.3 to 1.2 s (first figure 2.0 to 0.5 s), UVic to
0.14 s; every figure the same. Every seat check uses it, routes included (not timed again there). Which of several equally
good seatings is found may differ from before, so a harm may name other sections; a route and its after-drop check still
start alike, so they agree. The solver's 10 s limit is per solve, as before.
*The red note* comes from inline markup (`{AccessMarkAttention}`, `InlineFormatter` now takes a brush's resource key), on the
closed row and the open watch's line. Not checked on screen.

## Route panel, next slice: the route in the Access tab (built 2026-12-22, not seen on screen)

*Shape.* **In the Access tab, and the bar under the grid goes** (Greg, 2026-12-22: the wireframe `access-route-r2` has the
route so far in the Access panel; "I'm not sure why we need the bar at all"). Opus had proposed growing the bar, against
the wireframe and charter principle 7. The route is a page of the Access tab, like Check all courses: heading and what is
next; "Checking", one marked row per watch covered (the rows of the pointer's box, `GuidanceText.PlaceRows`, but measured
from the route's start to now); the steps, with "Back to here"; the ways out. Starting a route brings the Access tab to the
front (or its window, when detached). "Also fix" stays a popup by the pointer. The bar stays only for the developer map
switch, whose verdicts have no other place. While the Workload tab is in
front during a route, the Access tab shows its usual dot.
*Why it is small.* `SectionHistory` already has `UndoTo(stepId)` and `UndoableSteps`. The steps are those recorded
since the route began; "Back to here" is `UndoTo` of the step after it, "Back to start" is `UndoTo` of the first. So no
new write path, and the open-card refusal comes with it. Edits made elsewhere during the route are steps too, so
"Back to start" takes them back as well; its hover says so.
*Found by reading the code, fixed by this slice:* after an Undo the route's line keeps its old line ("Done: ...") until the next meeting is
lifted, since only a lift rebases the route. The slice must follow the history's `Changed`, off the UI thread, without
working a drop out twice (the drop's own save raises it too). A save doesn't end a route yet either; the charter says it does.
*Draft wording* (the wireframe's names): "Back to here", "Back to start", "Stop here", which reads "Done" at the finish;
hovers "Undoes the steps after this one.", "Undoes every change since you started, 3 steps.", "Ends this. Your moves
stay."
*Overage (separate, small):* the store and the engine are built, nothing in the app sets it. Draft: in the Access tab,
"Sections may go over capacity by [0] %". With one set, the students hovers' "at or below capacity" would become "at
most 10% over capacity".
*Built* (Greg: "Build it"). `GuidanceRouteViewModel` is a singleton shared by the grid and `AccessTabViewModel`
(`AccessTabPage.Route`); rationale in its class remarks.
- *Where the route stands:* `RouteSession.Standing()` returns the same `DropResult` a drop does; the rows come from
  `GuidanceText.CheckingRows`, sharing one row builder with `PlaceRows`. A watch that can't be judged gets no green dot
  and is named under "Not checked".
- *Following the timetable:* `AccessState.Changed` queues a check behind any drop being worked out. A drop's own save raises it
  before `Dropped` is called, hence the `Task.Yield`; the check then finds nothing left to do.
- *New clashes count against "Done"* (Opus, not asked of Greg yet): `RouteAnalysis` looks at watches only, so a move that
  double-booked an instructor was called "Done ... Nothing TermPoint checks got worse".
- *Back to start* ends the route, unless the undo was refused or left something out: then the route stays, with the undo's message.
- *Leaving the page* (back link, Escape) keeps the route on; the watch list shows the route's heading as a link back.
- Tests: `GuidanceRoutePageTests` drives it over a real `SectionHistory`. The views are compiled only: the tests can't draw them.
- *Full suite (2026-12-25):* 5,801 passed, 134 skipped, 1 failed: `AnUndo_IsFollowed` crashed closing its database. After an
  undo the route rereads the database (`BuildNames`, `AccessState.Current`), on the UI thread in the app but on a pool thread in
  the test, so two threads used one connection. No app change: the tests now run under `OneThread`. Repeats failed 1 in
  12 before and 0 in 43 after. The suite was not repeated, since only test code changed.

## Undo lagged behind the move it undid (2026-12-22, fixed; not guidance, in 1.2.5 too)

*Cause:* `SectionHistory` reloaded `SectionStore` without naming the edited section, so the section list rebuilt every card;
`adf5de0` (2026-11-28) had given grid drops that name and left undo out. A grid filter doesn't help (it only
highlights cards); the subject focus does. The app's log showed about 0.25 s per rebuild on GT before the cards are laid out.
*Fix:* undo and redo of an edit to one existing section name it, and undoing several steps reloads once, at the end or where
it was refused. Adds, deletes and swaps still rebuild the list. Nothing written to the database changed.
*Not timed in the app.* If an undo still lags, time its parts there next.

## Options ranked by reach (engine built 2026-12-27; on screen: see "The problem list")

The 2026-12-14 decision ("a problem's options ranked by reach"). `OptionReach.Rank(now, problem, watches)` gives every
option, the one that opens the most first; rationale in its class remarks. An option is freed (clashes with nothing), so
its figure is the most its move could open, not a promise about a place.
- *Stranded, bottleneck, no full slate one move away:* per course part, how many sections the problem's section could go
  with. Options are compared on their tightest part first, then the next, so a part that is tight whatever moves decides
  nothing and the blocking part need not be found separately.
- *Seat shortage:* by whole seats still short. Pairs would mislead: a lab can open to everyone and seat nobody more.
- *Unranked, in the problem's order:* a watch two or more moves from a full slate (one move opens nothing yet).
- *A worse watch's problem* is ranked like a stranded one, on its sections that are in no full slate now, **also when its
  harm is seats only**. Its problem doesn't carry its harms, so a seats-only one should be ranked by seats once the panel
  shows it. Reading its options is still the slow part (27 to 110 s on ENG-Y1), so that stays in the background.
*Real data (throwaway probe):* UVic PHYS111 B07: B07 first, then the 22 ENGR120 lectures at 1 of 22 each. Slowest ranking
20 ms for time problems (UVic, GT), 74 ms for a seat shortage (UVic; sizes set 20 above what each watch holds). Not
timed: seat shortages shared between watches, and a worse watch's problem.
*Flaw found on the way, fixed:* a section was "freed" for seats by removing its meetings, which also lifted the one-campus
rule, so a worse watch's options (`RouteAnalysis`) could name a section on another campus that no move can help.
`Spot.FreedCopy` keeps the campus; both callers use it.
*Tests:* 350 Guidance tests pass (8 skipped, needing opt-in real data); openings equal a brute-force count on 331 options.
The full suite was not run.

## The over-capacity setting (built 2026-12-27, not seen on screen)

"Sections may go over capacity by [0] %" (approved wording, Greg, 2026-12-27, replacing 2026-12-11's "run over their cap by"),
under the watches in the Access tab, shown once there is a watch. It works like the Students box: saved on Enter or on leaving
it, blank is 0, red when it is no whole percent from 0 to 100. `AccessWatchToggler.SetOveragePercent` saves it (write lock,
then the figures are worked out again); it is the existing `AppConfiguration` row, so no new storage.
- *Locked while a route is on* (Opus): a route compares now with its start, so a change would be credited to the moves. A
  watch's Students box has no such lock. Not covered: a colleague's change arriving in a read-only session during a route.
- *Wording approved* (Greg, 2026-12-27): the hover "Applies to every watch, wherever TermPoint counts seats. Students outside the watches are
  assumed to fill the rest of each course's seats." (the approved note said "Used where watches have a number of students",
  untrue since every watch shows a students figure); "This can't be changed while you're moving a section. Finish or stop
  that first."; "The over capacity setting couldn't be saved. Your work is safe; try again."; and in the students hovers "with
  each section at most 10% over capacity" when one is set.
- *Tests:* Access and Guidance areas, 940 passed, 10 skipped; both compile checks. The full suite was not run.

## The problem list (built 2026-12-27, not seen on screen)

Greg asked what "PHYS111 B07: could go with all 22 ENGR120 lectures" meant, so the draft failed: it didn't say who goes with
what, or that it is about moving. Approved instead (Greg, 2026-12-27), as UVic now shows it:
> PHYS111 B07 is stranded: it clashes with all 22 ENGR120 lectures.
> Move PHYS111 B07: its students could take any of the 22 ENGR120 lectures
> Move an ENGR120 lecture (22 to choose from): B07's students could take only that lecture
> Seats: "Move X: everyone could have a seat" / "Move X: still 2 seats short" (now in students, see below).

- *Where:* in the watch's detail, on the lines that were already there. A stranded section's flag gets "I want to fix this" and
  a folded "Sections that could move"; other problems get a line of their own after the flags. `WatchProblemList` finds them off
  the UI thread, once per timetable and watch. Not shown for a course checked alone, a few ticked courses, or with pins.
- *Why one line per part is true:* a slate with the stranded section must use the section that moved (else it wasn't stranded),
  so moving any lecture opens that one lecture and no other.
- *The stranded section's own line* names the part that blocks it, then the part it would still reach least of ("the only ME2110
  lecture and 9 of the 10 ECE3710 sections"). The tightest part alone named a course unrelated to the reason (seen on GT).
- *More than three blocking sections* are counted, not named ("clashes with all 22"), in the detail and the grid's hover.
- *The route:* `StartFixing`, root = the problem; no "Also fix" box. The page lists the same lines until the first step. The
  button hides in read-only mode and while a route is on. Sections kept in place are not offered.
- *"Moves that might help" removed* (Greg, 2026-12-27: it repeated the problem list), with its "Show on grid" box and their
  wording. "It would take three or more moves…" and the "Why" of a clicked section to move stay. Gone from the panel with it:
  slate counts after a move, and any advice on moves for a course checked alone, with a few courses ticked or with pins. The grid's own suggestion lines (`AccessState.SetShowMoves`,
  `ConflictMarks`' `showMoves`, `SuggestionTip`, the folded days' mark) can no longer be switched on; their code is kept until
  Greg decides.
- *What else a move could fix* (Greg, 2026-12-27: "Yes, add it"): a line ends ". The move could also fix 3 other problems and
  2 in CIVL-Y3, and give ENVE-Y3 a full slate" (`OptionGain`, `AccessText.AlsoFixes`). It counts stranded sections, missing full
  slates, bottlenecks (in watches not counted in seats) and seats, in the watches that are on (Greg, 2026-12-27: "Yes, add
  both"): "…, clear 1 bottleneck in CIVL-Y3, and let ENG-Y1 seat 402 of its 410 students, up from 372". A line that stands for several sections says only
  what each of them would do alike, seats as "at least" the fewest. It breaks ties in the ranking, never outranks what a move does for the problem itself.
- *Seats are counted in students* (`SeatCheck.MostSeatedTogether`, `StudentsSeated`), not extra seats: they compare with the
  Students box and the watch's own figure, and a student short in three courses is one student. A shortage watches share is
  counted for them together, and includes what each lacks alone.
- *The drag check counts students too* (Greg, 2026-12-27: "Yes, switch it"): "Seats for 402 of 410 students (was 410)", a shared one
  "… in ENG-Y1 and MANU-Y3 (was 410)". Only what is shown changed: what counts as harm is still one whole seat (`SeatHarm`), so
  `Harm.Seated` is left out of `SameAs`. When more seats are needed but no fewer students have one: "Needs 3 more seats to seat
  everyone" (never seen on real data). Wording approved (Greg, 2026-12-27). Worked out only for a reported harm: at most 11 ms on UVic; GT's trial drags gave no
  seat harm, so a shared one was not timed.
- *Moves that seat nobody more* share one line: on GT all 44 options of a shared shortage did, and each had read as an improvement.
- *Time* (probe, removed): every watch sized near its limit, ranking took at most 0.5 s on UVic and 2.2 s on GT (44 options, two
  watches sharing seats), in the background; typically 0.2 and 0.4 s.
- *A bottleneck's "Why"* (why each section can't be reached) is not built; a stranded section keeps its 1.2.5 "Why".
- *Drafts for Greg:* "PHYS111 B07 and B08 are a bottleneck: their students can take only 3 of the 22 ENGR120 lectures." · "Seats for
  372 of 410 students: the seats in 5 sections can't be used, because they are stranded." (the CHEM150 "more students than seats" draft
  was replaced, see below) · "Seats for 402 of 410 students in ENG-Y1 and
  MANU-Y3: they need the same sections." · "Move X: 402 of the 410 students could have a seat, up from 372" · "Move X: no more students
  would be seated" · "Moving any one of the other 39 sections would not seat any more students" (these two approved, Greg, 2026-12-27) · "Seats for 402 of 410 students: the sections that fit together don't have enough seats." · "No full slate: moving one section could
  fix it." · "No full slate: it takes 2 moves, one of them a section below." · "X would be stranded however the full slate is
  fixed." · route heading "Fixing PHYS111 B07, stranded in ENG-Y1" · hint "Drag one of these sections and rest on a place to see
  what it would do." · button hover "Then drag a section on the grid: TermPoint shows what each place would do."
- *Real data (throwaway probe, UVic and GT):* finding a watch's problems took at most 1.2 s, ranking a problem 0.12 s, each watch
  alone (watches sharing seats not timed).
- *Tests:* Access and Guidance areas, 951 passed, 10 skipped (`GuidanceProblemListTests` is new). The full suite was not run.

## Greg's first look at the Access tab (2026-12-27; seven changes built, seen only in an off-screen render)

- *Checkboxes* in an open watch use `CheckBox.small` (box as high as the text), which now also dims when disabled. The rule for
  every new checkbox is in `CLAUDE.md`, "UI Design Principles"; checkboxes elsewhere in the app were not changed.
- *Hovers wrap* on "Students choose their own sections", "Registration Goal", Multi-campus and the over-capacity box
  (`AccessTipMaxWidth`).
- *"Students" is now "Registration Goal"*, with Greg's hover. It no longer says that blank means seats aren't checked. The box's name
  followed into the "(note)" hover and the save-failed message. The field in the data is still `Students`.
- *A long problem list* shows five lines, then "17 more problems" (`MaxFlagsShown`; "Show fewer problems" once open; both approved). It counts every
  line, cautions (◆) included. A folded section's "Why" doesn't show when it is clicked on the grid.
- *"I want to fix this"* is always blue (`Button.afix`), darker under the pointer.
- *The route shows in place* under its problem, lightly shaded, instead of on its own page (`PlaceRoute`; the views
  `AccessRouteBodyView` and `AccessRouteEndView` are shared with the page). Until the first step it replaces the button and the
  folded sections, which it lists itself. Once the problem is fixed its line goes and the route keeps the place, so "Done" and
  "Back to start" stay in reach. With its watch closed, the list links to it. "I need to move this" has no problem line, so it
  keeps the page; so does a route whose watch is no longer watched, or it could not be ended.
- *Against the goal* (Greg, 2026-12-27, a trial): with a Registration Goal the watch's line reads "400/450 (325/450) students", each
  figure red when below it; without one, as before. The hover's last lines (approved): "This watch's Registration Goal is 450 students. A
  figure below it is red." A watch with no full slate or no seat limit says that instead, without the goal.
- *The second figure when the others can't meet their goals* (Greg, 2026-12-27: "Yes, build it"). It was dropped, so shared students
  vanished from the line just when seats were tightest. Now the related watches are held to as many of their goal students in all as
  they can seat, and this watch gets the most over every way to split that: "185 (185) students (note)". A related watch with no
  full slate takes no seats and is left out. `MostHostedWithOthers`, `heldShort`; equal to the whole program written out on 300
  random timetables. Approved wording (Greg, 2026-12-27): the hover's "This figure allows for registration in courses shared with other watches, with those
  watches as close to their minimums as they can get."
  *GT, every goal 20 above what the watch holds alone:* NRE-Y1 824 (324), ME-Y1 500 (0); the Y2 and Y3 pairs lose nothing (ME-Y3
  185 (185)): they share sections, but there are seats enough for both. 1.7 s for all six, in the background.
- *A watch with too few seats* read oddly (Greg, 2026-12-27: it is not that there are more students than seats, but not enough seats
  for the goal). Approved wording (Greg, 2026-12-27): "Seats for 45 of 52 students: there aren't enough seats in the NRE3026 supervised laboratories, NRE3316
  section and NRE3026 lecture to meet the Registration Goal. No move adds seats." GT's type names end in an asterisk ("Lecture*"):
  `PartWord` drops it, `PluralWord` makes "laboratories", and `InlineFormatter` no longer takes two such names for italics.
- *The grid hover "X can be part of a slate for W" is gone* (Greg, 2026-12-27: dimming already says it, and it cluttered). With it went
  the code that hid it beside a conflict line saying the same (`RepeatedLooks`). Such a tile now has a hover only for its conflicts.
- *One meaning for the dots, and a reason beside every one* (Greg, 2026-12-27: "Yes add grey, but we should also have brief text
  beside any dot"). Plain drag, route drag and the route page's "Checking" list: red worse, green dot better, yellow no change, grey
  not known (checks still running, or the watch not checked), green check for the user's own problem fixed. Yellow replaced a first
  grey for "no change" the same day (Greg). Grey was dropped on 2026-12-21 for reading as "not working"; it had no
  words then. Before, green covered "not checked", "still no full slate" and "no change". A verdict now carries what gets better
  (`SpotVerdict.Gains`, `DropResult.Gains`: the harms that going back would do). Red wins in a plain drag; a route shows both rows.
  "No change" is Greg's wording. Approved (Greg, 2026-12-27): "No change so far" (while checks run) · "Not checked: too many courses" / "a course is missing a
  component" / "no courses to take" · "Seats not checked" · "Needs 1 move (was 3)" · "Seats for 410 of 410 students (was 402)" ·
  "Needs 8 fewer seats to seat everyone". A registration risk gives both figures since 2026-12-28 (Greg: "27 more than what?"):
  "Registration risk: about 27 of 446 students could be left without a full slate (was 0)", approved. Drafts: "No registration risk now
  (was about 5 of 446 students)"; without a goal, a share: "about 12% of students could ... (was 5%)". The small line no longer lists unchecked watches.
  In a plain drag, fewer students is red only below the watch's goal, or with no goal (Greg, 2026-12-27: "Only below goal, but if it
  reduces while still above goal, note that by the yellow dot"); yellow wins over a gain then. Draft: "would hold 480 students (500
  now), still meets its goal of 400". Another loss (a section stranded) is still red.
- *Registration risk on real data* (Greg, 2026-12-27: never seen "in the wild"; wants it tested in the actual app). Why it was never
  seen: it is checked only for a watch with "Students choose their own sections" ticked, and no watch in the GT, UVic or Toronto
  data has it. It also shows only while fixing or moving on a route (by the pointer, and in "Checking" after a drop): not in a plain
  drag, and today's own risk is shown nowhere (UVic ELEC-Y3 at 24 of the 30 it holds: about 7.5 left out on average today). Probe,
  one watch ticked at a time, goal 80% or 95% of what it holds, about a minute a school: 34 of 348 moves raise it (GT 8 of 156, UVic
  20 of 132, Toronto 6 of 60), 11 of them with no other harm, all UVic. One judgement took up to 21 s (Toronto), 5.6 s (UVic), 2 s
  (GT). `GuidanceRegistrationRiskRealDataTests` pins two UVic moves through the watch's saved settings and the route's view model.
  (These moves and figures rested on outside students, since removed; see the next entry. The pinned move is now ENG-Y1's.)
  *Hand check (not done):* UVic, ENG-Y1, tick the box, goal 446, "I need to move this" on CHEM150 B02, drag Wed 13:30 to Thu 13:00:
  red, "Registration risk: about 27 of 446 students could be left without a full slate (was 0)". And GT, ME-Y3, box ticked, goal 185 and no other goals: the problem in its detail.
- *Registration risk as a watch problem, with its cause* (Greg, 2026-12-27: "should be registered as a problem on the access panel.
  And I believe we can diagnose ... the topology causing the problem"). Built 2026-12-28 (below).
  *Correction:* the figures in the entry above (ELEC-Y3 7.5 left out, the 34 moves) include outside students filling every course,
  which the code still assumes although Greg decided on 2026-12-18 to leave the rest of the class out. Throwaway probe, each watch
  alone, goal 80/90/95/100% of what it holds, 10-30 signups: with the rest of the class nearly every GT and UVic watch loses
  students at any goal (UVic ENG-Y1 37 of 376); without, none at 80-90%, two at 95% (ME-Y3 0.4, UofT MECH-Y2 2.2) and nine at 100%
  (ME-Y3 5.1 of 185, ME-Y1 3.0 of 500, NRE-Y1 0.9 of 824, UVic ENG-Y1 3.5 of 470, UofT MECH-Y2 14.2 of 251, ENGSCI-Y2 1.3 of 207,
  ENGSCI-Y1 1.8 of 358, ENG-Y1 50.8 of 1272).
  *The cause, without prices:* when a signup is stuck, look for two parts whose sections with seats left all clash with each other.
  Such a pair was there in every losing signup for ME-Y3, ME-Y1, UVic ENG-Y1 and ENGSCI-Y2, and in most for MECH-Y2 (25 of 30); not for
  ENGSCI-Y1, UofT ENG-Y1 or NRE-Y1 (three or more parts together). It names the same traps as the price method of 2026-12-19:
  ENG-Y1 CHEM150 B03, B04 against ENGR141 A02 (they fit only A01, which others filled); ME-Y3 ME3017R A01 against ME3345R C01.
  It costs almost nothing beyond the signups.
  *Decided (Greg, 2026-12-28):* the rest of the class (students in no watch linked by shared courses) is left out: they "enrol after
  the watch students, so there is no competition". Removed from `SignupSimulation`; `ModelPart.Outside` remains for the seat facts and
  the exposure note, neither on screen for it. A linked watch without a goal is not counted, so it does not compete either.
  *Built:* `RegistrationRiskFinder` (the risk and its cause), `RouteProblemKind.RegistrationRisk`, `WatchProblemList` (added after the
  other problems, off the UI thread; Toronto ENG-Y1, 1,272 students, 3 s; others about 0.1 s). Only with the box ticked and a goal; not
  when the watch is short of seats (that problem says it). A problem from 1% of the goal and at least 2 students left out on average
  (Claude's proposal, Greg has not confirmed). Wording of the cause: Greg's
  (2026-12-28; the first draft, "B03 fits only A01, which can fill with ...", didn't say what the problem was): "ENGR141 A02 students
  can register only in CHEM150 B01, B05 or B06. ENGR141 A01 students can also register in those sections, in addition to other
  options. If too many CHEM150 seats go to A01 students, A02 students will be left without a CHEM150 lab." Always told from the side
  with fewer sections. More than three sections are counted ("Students in 4 other ME3017R sections ... go to them"; approved).
  No cause is named
  when no pair explains most of the loss (Toronto ENG-Y1). No "I want to fix this" yet: ranking moves means a signup each.
  *Without numbers* (Greg, 2026-12-28, recalling the charter's "Without numbers"; the list had left it out): with no capacities the
  list uses the even-size signup, goal or not: "Registration risk: assuming the sections are similar in size, about 1 in 7 students
  could be left without a full slate." plus the cause (approved, Greg, 2026-12-28). With capacities and no goal
  it claims nothing and says "Registration risk not checked: set a Registration Goal." (approved). Why not even sizes there too:
  measured, they flag 9 of 10 UVic and GT watches (ENG-Y1 17%) where real seats at the watch's most flag one (ENG-Y1 0.9%); on UBC,
  without capacities, about 10 of 60. Drags match the page (Greg, 2026-12-28): with
  capacities and no goal the signup gives no figure (`SignupStatus.NeedsGoal`), and once every check has run the watch's row is grey,
  "Registration risk not checked: set a Registration Goal", in place of "No change" and under anything that got worse or better.
  *Reserves (Greg, 2026-12-28):* a minimum of a section's seats kept for a watch's students may come later. Signup and cause ask
  `SignupSimulation.IsOpenTo(watch, candidate)` and `Take(watch, candidate)`, so a reserve changes those two (and the seat program).
  *Prices for the risks with no cause: probe, 2026-12-28* (throwaway, removed; code `ZzPriceCauseProbe.cs.txt` in Claude's session notes
  on GregDesktop; no app change). Each watch alone, at the most it can hold, or even sizes without capacities. Listed without a cause:
  UofT ENG-Y1 and UBC CIVL-Y3, CPEN-Y2, GEOE-Y2, MECH-Y2. Greg's program re-solved after every student (40 replays on UBC's four):
  the best prices put nearly every costly choice above 1 (583 of 596), so each lost place has a reason; but there is no one story per
  watch. Share of the loss behind the most frequent set of priced sections: CPEN-Y2 57%, MECH-Y2 48%, GEOE-Y2 43%, CIVL-Y3 30%. So
  with "one story explains over half" prices would add a cause to one of the four. By course parts, not sections, prices and the
  price-free stuck pair nearly agree: GEOE-Y2 EOSC210 + EOSC220 labs 100% both; CPEN-Y2 57% / 50%; CIVL-Y3 53% / 46%; MECH-Y2
  50% (three parts) / 53%. Why the built check misses these: which sections are left differs from signup to signup.
  UofT ENG-Y1 (Greg asked why it was slow): the warm solver was not the cost (median 1.6 ms). The search for new slates between solves
  was, late in registration, because the probe let it look through full sections. Leaving those out (a full section costs 1 for
  free; same answer) took a replay from over 90 s unfinished to 18-34 s with the best prices (LP 8-9 s, search 4-19 s); UVic ENG-Y1
  0.6 s; UBC's four 0.03-0.14 s a replay. Not tried: starting from the seat check's slates (first solve 1.4 s), halving. Five full replays
  lost 39-60: no one story either. The most frequent parts, APS110H1 tutorials + MAT188H1 lectures, are about a third of the loss (14%
  and 54% in two batches), but the APS110H1 tutorials (1,272 seats for 1,272 students) are in at least two thirds of it. Without prices,
  about 70% of the loss needs six or more parts together, so only prices show that.
  Known causes (UVic ENG-Y1, GT ME-Y3): prices
  named the same pair in 100% of the loss.
  *Pair shares and speedups measured, 2026-12-28* (Greg OK'd; throwaway, removed; `ZzPriceCauseProbe-halving.cs.txt` and its output are in the
  same session notes). The first 20 registrations behind each figure; a trio counts for each of its pairs. Toronto: pair 57% (41-79% by
  group of registrations), APS110H1 tutorials 79% (69-93%). Pairs: GEOE-Y2 100%, MECH-Y2 69%, CPEN-Y2 65%, CIVL-Y3 only 45%. The loss found
  equalled the students left out in every watch. Halving plus the seat check's slates: about 12 s a Toronto registration. Skipping the
  proof when the answer is already known saved almost nothing. HiGHS once ended "unknown" in the student-by-student replay.
  Proposed to Greg: name the tight part unless the pair explains at least 90% of what it does.
  *Thresholds in one place* (Greg, 2026-12-28: "no magic numbers", easy to tune against other timetables): `RegistrationTuning.cs` holds
  every one of the registration-risk check and says how to run the tuning report (`RegistrationRiskReport`, a candidate dev tool).
  *Price step built, 2026-12-28.* `RegistrationPrices.Measure` gives plain figures (`PriceReport`), `PartsCause.Of` decides,
  `SeatingProgram` is Greg's program, `TypicalSignup.Trace` says who took what. The page shows "Looking for the cause…", then the
  sentence; the work is cancelled when the timetable, a setting or the watch changes. Results: Toronto ENG-Y1 names the APS110H1
  tutorials (5 registrations in 61 s, 78% against the pair's 58%); GEOE-Y2, MECH-Y2, CPEN-Y2 a pair; CIVL-Y3 none. Linked watches:
  the program seats this watch only, so the losses add up to its own students left out. Greg saw Toronto's in the app the same day and
  had the tight part reworded (approved, in the design). Left: seeing every other wording in the app ("The practice database", below).
  Stopping the price step returns nothing instead of throwing (Greg hit it in Visual Studio, which halts on a cancellation thrown
  on a background thread even though the page caught it). *Direction (Greg, 2026-12-28):* prices as the second step, after naming sections; design
  `designs/access-guidance/registration-risk-cause.md`, approved 2026-12-28. Greg, 2026-12-28: major engineering decisions are discussed with him first.
- *The blue change box* leads with students and ends with slates: "30 → 48 students · Added access to ECE340 B03 · 8 → 24 full slates"
  (approved, Greg, 2026-12-27). `AccessState.StudentsChange` compares the starting point's figure with now's; no full slate counts as 0.
  It also speaks when only the students changed (a new capacity). Nothing about students while they are being counted, with no seat
  limit, or once the over-capacity setting changed since the last save.
- *Tests:* the full suite passed on commit 700012f (5,835 passed, 134 skipped). The second figure came after it: Access and Guidance areas.

## The practice database (built 2026-12-28, Greg's walk-through under way)

**Why:** Greg wants to see every situation and its wording in the running app. Real timetables only show what they happen to hold:
none tried has a tight part with a few seats to spare, or one that several watches need.

**What:** one small watch per different sentence about registration risk, named and numbered after what it shows, and a
[checklist](PRACTICE_CHECKLIST.md): each watch, the lines to expect word for word, and the drags to try. 23 watches, 10 drags.
On GregDesktop it is `C:\ProgramData\TermPoint\DEMO\Practice-TT.db`; it is not in git, so another computer writes its own
(how: the remarks of `PracticeDatabase.cs`).

**Where (Greg, 2026-12-28):** the test project builds it, and the checklist is generated into this folder.
- `PracticeWatches.cs`: the watches, the only place to change one. `PracticeDatabase.cs`: fills the database and words the checklist.
- `PracticeDatabaseTests.cs`: every page and drag word for word, no listed wording without a watch, and the tracked checklist up to date.
  A brand-new wording is not noticed by itself: it needs a line in `Wordings`.

**Greg's decisions:** every different *sentence* once, plus singular and plural where the words change; real-looking course names and
few sections, so a claim can be checked by eye on the grid; registration risk first, then, if the method works for Greg, seat
shortages, bottlenecks and the rest of the drag wording.

**Found while building it (for Greg; no app code or wording was changed):**
- *The pair sentence is often not literally true.* "... until the seats left in one clash with the seats left in the other": in watches 10b
  and 19 the two parts never overlap; they exclude each other through a third part. Measured (throwaway probe, removed) at the moment
  the first student is stuck, how often the open sections of the two parts all clash directly: GEOE-Y2 22 of 22 registrations,
  CPEN-Y2 13 of 26, MECH-Y2 15 of 38; of 444 random small timetables with a pair, 3 did so in most registrations and in 147 the two
  parts never overlap at all. It follows from the order of the steps: a pair that clashes directly is mostly named by its sections first.
  Which two parts are named is not in doubt, only the reason given. 10a shows a pair where the words fit. A draft: "... until no full
  slate can use both the seats left in one and the seats left in the other."
- *A drag can say the same loss twice:* PHYS110 A02 (watch 10b) to Monday 08:30 gives "Seats for 30 of 50 students (was 50)" and also "Registration
  risk: about 20 of 50 ..." (figures from the first draft of the watch). The page leaves the risk out when seats are short.

**What it can't show:** "Looking for the cause…" flashes by on a small watch, so Toronto ENG-Y1 (goal 1,272) is the place to see it and to move
a section while it runs (the old answer must not appear). Failure messages: approve them from a list. Finish with a short tour of UBC, UVic,
Georgia Tech and Toronto, because small timetables read more neatly than real ones.

**Watch out for:**
- The simulated draws are seeded from the ids, which are fixed: renumbering a watch or renaming a course or section changes its figures.
- After a change in `RegistrationTuning` or the wording, the failing test says what each watch shows now. Closest to a line: 16 and 17
  (no cause; their top pair explains about 40% and 45%, the line is 50%).
- A default section capacity (Configuration, Scheduling) gives the "no capacities" watches one, and their sentences change.
- Watches must not share courses unless the situation is about sharing: linked watches change each other's figures.
- How the pair, tight-part and no-cause timetables were found: a search over random small ones, keeping those whose answer stayed the same under five
  different sets of ids.

## Greg's comments from the walk-through (2026-12-28; built the same day, not yet seen in the app)

In Greg's own copy, `PRACTICE_CHECKLIST_GREG.md`. All done, watch 19 and the drag of 21 included (Greg forgot to tick them).
1. *06, section names should be live* (a click selects the section): they already are on a watch's page (`AccessText.LinkSections`), drawn as plain
   text with an underline only under the pointer, so nothing showed it. **Now** a faint underline always (`InlineAppLinkUnderline`).
   *Greg then found that clicking did nothing:* Avalonia's `HitTestPoint` answers "not inside" everywhere in text that wraps, so a name worked
   only in a one-line sentence (since the links were first built). `InlineFormatter.AppLinkAt` now asks for the name's own rectangles.
   *For later:* "What changed" in the list and the route's rows are not live.
2. *08, prominent help on registration risk*, saying that the figure comes from simulated random registrations. **Now** a "Registration Risk" section in
   `Help/access.html`, and a hover with the line's own figure (`AccessText.RiskTip`), on the words
   "Registration risk" only: over the whole paragraph it was in Greg's way (`InlineFormatter.Tip`).
   The Access tab's dotted underline for words with a hover never showed (drawn just outside the text's box); it does now.
3. *10a, "Early students" / "later students"* become "Earlier registering students" / "later registering students" throughout.
   One place: `AccessText.PartsCauseText`, the sentence whose ending was also open (10b and 19, "The practice database"). **Now**
   "... until no full slate can use both the seats left in one and the seats left in the other."
4. *16, say when no cause was found.* Greg's draft: "Simulated enrolment showed the registration deficit, but could not identify any single cause." **Now**
   "Simulated registrations showed this risk, but no single cause stood out." Only when the cause was really looked for
   (`RegistrationRisk.NoCauseFound`); the browser has no solver for the second search, so its line stays as it was.
5. *17, "No registration goal set" in place of "No seat limit", here and elsewhere.* The words show when sections have no capacity
   (`HostedPhrase`, `Unlimited`), goal or not: watch 18 has a goal of 76 and shows them too, so those words would be wrong there. **Now** "Section capacities not set".
   The drag box still says "would have no seat limit" (a draft).

## The same answer in every drag (built 2026-12-28, not yet seen in the app)

Design: [same-answer-every-drag.md](../../../designs/access-guidance/same-answer-every-drag.md), mock-up
`designs/wireframes/drag-box-r1.html`.

**How it came up:** Greg dragged CHEM102 A01 (watch 02) plainly and got no red dot; the panel named the risk after the drop. The plain
box (`AccessText.WhatIfLines`) never looks at registration risk; only a route's does. Printed for all ten practice drags, the plain box
was yellow every time, though four make the risk worse and four better.

**Greg's view:** "I need to move this" sets up a route; it should not decide what a drag shows. If affordable, every drag shows the same,
without the green check, and a drop while a dot is still grey is fine.

**Measured** (throwaway probe: `RouteSession.Start` + `Warm`, then `Judge` stage by stage; copies of the UVic, GT and Toronto databases, 45 s
each; table in the design). Code kept outside the repo, on GregDesktop only: `ZzPlainDragProbe.cs.txt` in Claude's session notes
folder. Toronto rests on 5 drags and 20 places. Slowest: CIV100H1 LEC0107 to Monday 08:30, 12 s.

**Built.** Code: `PlainDragViewModel` (a drag with no route; its remarks say how it gets ready), `PlaceAnswer.WorkOutAsync` (the steps, shared
with the route), `PlaceNotes` and `AccessText.BeyondTheVerdict` (what the verdict leaves out: students figure, every slate using one
section or mixing campuses, closer or further), `GuidanceText.PlaceRows` (`Fold`, `QuickLosses`), `ScheduleGridView.UpdateDragAccessBox`
(one box). `TypicalSignup.Compare` can now be stopped, and `SignupRuns` rounds a batch up to whole runs per core.
The browser demo keeps the quick check (one thread).
- *A route's box gained the plain box's lines too*, so an unstranding can read "No longer strands A A1; slates would no longer all use A A2".
- *The quick red row against the full check* (throwaway probe, UVic and GT, 180 random places): the same every time but one, where only the
  order of the names differed. The box settled in 0.75-0.85 s, 1.5 s at worst (the databases' own settings, unoptimised build).
- *Bigger batches gave no measurable gain on Toronto; the optimised build halves it* (design, "Can we afford it?").

**To try by hand:** the checklist's drags without "I need to move this"; dropping on a grey dot; then Toronto ENG-Y1 with goals set and the box
ticked, CIV100H1 LEC0107 to Monday 08:30: does the drag stay smooth while the dot is grey?

**Greg on Toronto (2026-12-29):** with "Students choose their own sections" ticked, a drag sometimes waits 5-8 s, often much less. Accepted for now: Toronto is the
acid test; speed-ups come later. This fits the probe above (later places: median 0.2 s, 9 in 10 within 7.8 s). Why it varies: the comparison starts at 20 simulated
registrations and adds 10 at a time until the answer is clear, up to 500, so a place near the "worse" line (1 student) takes many times longer than a clear one.
*Where to start:* time it in an optimised (Release) build first, since the probe found that halves it; then count the runs a slow place takes.

## A seat shortage no move can fix (Greg on Georgia Tech, 2026-12-29; built)

- *What Greg saw:* NRE-Y1 (goal 400) with ME-Y1 (450): "Fixing the seat shortage", "Drag one of these sections", "Sections that could move", then
  "Moving any one of these 6 sections would not seat any more students".
- *Cause (throwaway probe, removed):* MATH1552 has 824 seats, lectures and labs alike, for 850 students. Freeing all 216 timed sections
  at once still seats 824 (44 ms); freeing each alone, none helps (6.6 s). `WatchProblems` tells "the course is too small" only for one watch's own
  shortage; a shared one always reads "they need the same sections" and always gets options.
- *Built* (`SeatRemedies`): every timed section is freed at once; if that seats nobody more, the line says the course is short of seats and offers
  no fix. Otherwise, in the background, the likely sections are freed one by one, then all the others if none helps: only those that
  help are listed, and if none does the line says so. Until that is known the line offers no fix. It holds for one watch's shortage too.
- *Approved wording (Greg, 2026-12-29):* "Seats for 824 of 850 students (the Registration Goals of NRE-Y1 and ME-Y1 together): there aren't enough
  seats in MATH1552 lectures and MATH1552 studios. No move adds seats." · "Seats for 402 of 410 students (the Registration Goals of ENG-Y1 and
  MANU-Y3 together): they need the same sections. Moving just one section would not seat any more students."
- *Gone:* "Moving any one of the other 39 sections would not seat any more students" and "no more students would be seated".
- *Draft:* " No move would seat any more students." ends the line when no move helps but no course part is too small by itself (not seen on real data).
- *Not changed:* the drag box still says "Seats for 402 of 410 students in ENG-Y1 and MANU-Y3 (was 410)".

## The hover of "Section capacities not set" (Greg, 2026-12-29; built)

- *What Greg saw:* UBC demo, GEOE-Y2: "Some full slate of this watch has no section with a cap." (a draft). No section of that database has a capacity.
- *Now two approved hovers* (`NoCapacitiesTip`, `SomeCapacitiesMissingTip`): none of the watch's sections has a capacity (`SeatStatus.NoCaps`), or some
  have but a full slate can be made only of sections without one (`Counted` and `Unlimited`).
- *The second case has its own heading* (Greg, 2026-12-29): "Some section capacities not set".

## Without capacities, stranding never lowers the estimate (Greg on UBC ENVE-Y2, 2026-12-29; built)

- *What Greg saw:* CHBE241 T1A to T1D moved one by one onto ENVE200 101 (Thu 11:00). Each is flagged stranded; nothing says the watch holds fewer students until the fourth.
- *Cause:* the made-up signup gives a stranded section no share (`TypicalSignup`, "Even shares": every *usable* section holds an even share), so the ones left
  grow to hold everyone. With 3 of 4 stranded, T1D is taken to hold the whole watch and the risk stays 0%.
- *It follows the charter* ("Without numbers ... Not said at all: whether a stranded section matters"), because other programs may fill the rest: CHBE-Y2 and CHML-Y2 can still use all four.
- *Probe (throwaway, removed):* every section of a part, stranded or not, given the same size, then `SeatCheck.MostHosted`, as a share of what the part holds:
  ENVE-Y2 100, 75, 50, 25, 0% after 0 to 4 moves; the two other watches stay at 100%. As the demo stands, of 12 watches it would flag GEOE-Y2 (67%) and
  MINE-Y2 (90%); BMEG-Y2 has no full slate; the other nine are at 100%.
- *Built* (`EvenRoom`, `RouteProblemKind.FewerSeats`, `PlaceNotes`), wording approved by Greg: a line on the watch's page after the stranded sections and
  bottlenecks and before the registration risk, whether or not "Students choose" is ticked, with nothing to press; and the drag box's "Room for about 25% ...
  (was 50%)". Only when no section of the watch has a capacity, the watch has a full slate and the share reads under 100%. The browser has no solver, so no estimate.
- *The assumption is said once* (Greg, 2026-12-29: the lines were long and repeated it): under the warnings, only when a "Fewer seats" or even-size
  "Registration risk" line shows, "Without section capacities set, TermPoint estimates seats and registration risk assuming each course's sections of the same
  type are similar in size." (`SizesAssumedText`). The lines and the drag box no longer say it. "Same type" within one course: a lecture holds 100%, each of
  two labs 50%. The line ends "if every section could be filled": with a bottleneck every section can be used, yet some can't be filled.
- *The page's fraction* is the nearest everyday one ("3 in 4", "2 in 3", "9 in 10"); the drag box gives the percentage.
- *To watch for:* with a bottleneck the registration risk counts some of the same lost students (practice watch 20: room for 3 in 5, risk 5 in 10). With
  capacities a seat shortage hides the risk; here both show.
- Practice watches 19 (one drag) and 20 (page) have the new words; their checklist lines are written again. The practice database itself is the same.

## A fix says what it did to enrolment (Greg on UBC GEOE-Y2, 2026-12-29; built, wording approved)

- *Before:* the blue line gave the change in students only with capacities. A route's rows, and the box of a drag that fixes the route's problem, gave
  neither with nor without them (a seat shortage's row said only "Seat shortage fixed").
- *Now.* Blue line without capacities: "Room for 67% → 83% of students" (`AccessState.RoomChange`), leading as "30 → 48 students" does. A route's rows
  and a fixing drag: "No longer strands X; room for about 83% of the students it could hold (was 67%)", with capacities "holds 96 students (was 80)"
  (`DropResult.Hosted`, `AccessText.HoldsText`). A fix that gains nothing says "still room for about 67% ..." or "still holds 80 students"; elsewhere an unchanged
  figure is not said. Fewer is a red reason, unless the watch still meets its goal.
- *Only while the watch has the same sections* (`EvenRoom.Change`): the share is of what its own sections could hold, so adding or removing one changes what 100% means.
- *Seen in a test on the UBC demo:* freeing EOSC220 L1A (to Monday 08:00) takes GEOE-Y2 from 67% to 83%.
- *Still drafts:* the Help sentence "If your sections have no capacities, TermPoint assumes each course's sections of the same type are similar in size, and gives a
  share, such as 'about 1 in 7 students'."
- *Cost:* each step of a route counts its checked watches' students again (the start once), in the background; timed on Toronto: last section.

## With capacities, the page says what stranding costs too (Greg, 2026-12-29; built, wording approved)

- *Before:* with capacities the cost showed only as a seat shortage, so a watch with no Registration Goal, or one that still met it, said nothing.
- *Now* (`LostSeats`, `RouteProblem.Lost`): "Fewer seats: this watch can hold 72 of the 96 students it could hold if every section could be filled." With a goal still met:
  "..., still enough for its goal of 70." The second number is the smallest course part's seats, stranded sections included; only parts with a capacity on every section count.
  Left out beside any seat shortage (its own or shared), so one problem doesn't give two seat counts.
- *Real schools (probe, removed):* UVic MECH-Y3 144 of 180 (36 of ECE365's 180 seats stranded) and ELEC-Y3 30 of 76 (48 of ECE320's 78 lab seats stranded). Georgia Tech's six watches and UVic
  ENG-Y1 have stranded sections but lose nothing: another course part is the limit. Toronto's database had no watch ticked. At most 0.3 s a watch, in the background.
- *To watch for:* it also shows with nothing stranded, when the sections don't combine to fill every seat (practice watches 10a, 12, 13, 15a, 16; as little as 70 of 71). No real watch did this.
  *Decided (Greg, 2026-12-29): it always shows.* These losses are real and come from section sizes: in 10a two MATH110 sections at one time have 60 seats, but the only ENGR110
  section their students can take has 50. Showing it only beside a stranded section or a bottleneck would hide them.

## What a drop costs on Toronto (timed 2026-12-29; nothing changed in the app)

Throwaway probe on a copy of the database, every watch on, each goal at the most the watch can hold; 4 cores, unoptimised build. 5 drops
with "Students choose their own sections" ticked, 10 without; a small sample. No disagreement after any drop. Code kept outside the repo, on GregDesktop
only: `ZzTorontoDropProbe.cs.txt` in Claude's session notes. All of it runs in the background.

| | ENG-Y1 (1,272 students) | the seven other watches |
|---|---|---|
| Watch's page: the "Fewer seats" line (`LostSeats`) | 1.5 s | up to 0.03 s |
| Route's page the first time (counts the start and now) | 3.0-3.2 s | up to 0.07 s |
| After a drop, box unticked | 1.8-2.2 s, 1.3-1.6 s of it counting students | 0.1-0.2 s |
| After a drop, box ticked | 6.8 and 9.3 s, 1.3-1.4 s of it counting students | 0.7-0.9 s |

- *So the new enrolment figures are most of the wait after an unticked ENG-Y1 drop*, and a small part of a ticked one, where the registration check takes the most.
- *Toronto's watches lose no seats:* no "Fewer seats" line shows on any of the eight as the timetable stands.
- *Where to start, if the wait bothers Greg:* `RouteSession.HostedSinceStart` counts from nothing each time (`SeatCheck.MostHosted`), and right after the route begins it counts
  the same timetable twice (start and now). Reusing the start's figure there halves the first wait; starting the later counts from the previous slates is untried.

## The charter's rewrite (drafted 2026-12-29, awaiting Greg)

- *Changed:* Purpose, The loop, Seats, principles 4, 6, 9 and 12, open questions. The map's ranks are now a closed piece under The loop
  ("The map, kept but switched off", still marked as the first shape); marks replace them. Principle numbers and section names are kept, because code comments cite them.
- *Gone from it:* "not that" (it made sense when TermPoint proposed routes) and "check this too"; both are questions to Greg in the charter. Also the bad-year figure ("in a bad year, 18"), which nothing on
  screen shows; the ledger already asks about it.
- *Found while checking it against the app (users see these):*
  1. The "Students choose their own sections" hover promised "exposure risk", which nothing on screen shows. Fixed 2026-12-29 (below).
  2. The over-capacity hover says "Students outside the watches are assumed to fill the rest of each course's seats"; since 2026-12-28 they are left out. Fixed 2026-12-29.
  3. `Help/access.html` still describes "up to three suggested moves" and "How TermPoint Decides What Moves to Suggest"; "Moves that might help" went on 2026-12-27.
     Fixed 2026-12-29 (new section "Fixing a Problem"), wording approved by Greg. The "Show on grid" bullet and its picture are out of the page too (the file `schedule-view-2.png` is still in the project, unused). Left: older pictures of the panel.
- *"Exposure risk" is dropped* (Greg, 2026-12-29), from the charter and the hover: registration risk counts what such a shape costs and names its cause.
  The engine still works it out: `InsideExposure`, `OutsideExposureFinder`, `ExposureFinding`, `SeatHarm.NewNotes`, `SpotVerdict.Notes`, `WatchFacts.InsideExposures`,
  the trapped pairings in `Narrowing`, and the note checks in `VerdictCheck`. Taking it out is its own step (about 12 engine files and their tests); narrowing itself must stay.

## Reserves in the seat check (designed with Greg 2026-12-29; what is saved built the same day)

Design, approved by Greg 2026-12-29 with its wording: [reserves.md](../../../designs/access-guidance/reserves.md).

- *Why:* a watch is counted as able to use every seat of a section that also serves students outside it (UVic's Math sections for ENG-Y1).
- *Settled by Greg:* an ordinary reserve is a guaranteed minimum, and its program may also take open seats. A Maximum both holds the seats and limits the program to them.
  Where the scheduler places the students an ordinary reserve is ignored; a Maximum counts either way.
- *Settled by Greg:* today's reserves already mean seats ("Athletes 10" keeps 10 for athletes), so with no tag they count against every watch. A section can mix them with
  reserves linked to tags. (Claude had taken the number for a possible registration-system code and proposed a "For" setting; dropped.)
- *Settled by Greg:* a reserve is put on many sections from the Reserves pane with a course selector, added to a section's reserves and never twice (a section that has it keeps its number, and TermPoint offers to change it); Copy Semester copies reserves as an option (it already can).
- *Turned down by Greg:* one reserve shared by several tags (complicated, hard to explain, rarely needed). A reserve links to one tag at most.
- *Asked for by Greg:* reserves already in production stay exactly as they are, and making a reserve from a tag first looks for one with the same name and offers to link it.
- *Dead end:* a checkbox on the course, "Open seats go to other students". For a section with no reserve it would claim 0 seats where today claims all of them, and Greg: the right number
  "would depend very much on the situation". So the user enters it, and the watch's page says what a blank means.
- *Checked:* no reserve is entered in the UVic, Toronto, Georgia Tech or UBC demo databases.
- *Read first when building:* `SignupSimulation` (`IsOpenTo`, `Take`), `SeatModel`, `SeatCheck` (the section rows of the LP), `SeatMemo`, `LostSeats`, `SeatRemedy`, `SectionReserve`.
- *Built 2026-12-29, slice 1 (what is saved):* `SectionReserve.Maximum` and `SchedulingEnvironmentValue.ReserveTagId`, both written only when set. One `SectionReserve.Clone()` now serves
  `Section.Clone`, the section editor (the original's clone, with the editor's number and Maximum written over it) and Copy Semester (which used to drop a reserve's unknown JSON fields).
  `SchedulingEnvironmentValue.Clone()` replaces the field-by-field copy in the list's Edit. Deleting a tag unlinks its reserve, in the same transaction.
  `ReserveSelectionViewModel.Maximum` exists and counts as an unapplied change, but no screen shows it yet. Tests: `ReserveSavedFieldsTests` (released reserves survive an edit, Maximum
  saved and removed, rename keeps the link or its absence, tag delete unlinks); the reflection guards in `SectionCloneTests` and `ExtensionDataSavePathTests` cover the new fields.
- *Built 2026-12-29, slice 2 (seat check and registrations):* the reserves' tag links ride on `SeatRules.ReserveTags` (built in `AccessState.Compute`; `SeatRules` now has value equality
  over them, since `SinceStart` compares rules). `Seats/SeatSplit.cs` splits a capped section into open seats and seats held per watch, and decides which reserves count (an ordinary one is
  ignored only when no watch choosing its students is on the section's course: course level, a superset of the candidates). `SeatModel.SplitOf`/`SeatsFor` give it out; the memo's alone
  key appends `SeatSplit.KeyText` (empty without reserves).
  - *The program:* a section without reserves keeps its one row, so the program is the same as before. With reserves it has an open pool and a pool per watch with held seats, each with
    its own extras column. A watch that may use both gets a choice row (its slates through the section, less a column into each pool, = 0). A watch's price of a section is the turned dual
    of the row its slates enter, so prices differ by watch. `Seating.Prices` takes the dearest watch's price; `ShortSections` adds a section's pool extras together.
  - *The cause:* `WhyShort` uses the seats the watch could take (`SeatsFor`), so a part limited by reserves reads as "course smaller" or "stranded". The wording that names the reserve is still for the screens.
  - *Registrations:* `SimWatch` carries held seats and Maximum per candidate; `Take` uses held seats first; a section is set aside for one watch at a time. `TypicalSignup.SimulationOf` feeds open seats.
  - *Tests:* `GuidanceReserveTests`: the tables (11 cases), a wasted ordinary reserve together, uncapped, Bob's story (2500/1200/1080/960), three signup cases, a brute force over whole
    students on 250 random timetables (its own reading of the rule; a mutation that let a Maximum take open seats failed 8 tests), and no signup run beats the seat check's optimum.
  - *Known simplification:* outside students stay out of the programs. With reserves the argument for that weakens (the seats left over may be held seats that outside students can't take); left as is.
- *Built 2026-12-30, slice 3 (the other seat readers):*
  - *Same seats whatever is asked:* slice 2 decided which reserves count from the watches a check was given, but `MostHosted` is called with one watch or a few (lost seats, place
    notes, the route's hosted figures), so an ordinary reserve of a left-out watch counted there and not in the full check. The timetable's watches (tag id to "Students choose") now ride on
    `SeatRules.Watches` (built in `AccessState.Compute`, value-compared), and `SeatSplit.Of(inputs, section)` reads only the rules. Seats held for a watch the check leaves out are used by no one.
    `RegistrationRiskFinder`'s what-if that turns other watches' "choose" off no longer changes which reserves count: the reserve rule follows the real settings.
  - *Readers:* `LostSeats.Whole` sums `SeatsFor` of the watch; `SeatRemedy.SmallParts` sums `SeatSplit.SeatsForAny` of the short watches; `RegistrationPrices.RoomOf` likewise.
    `TypicalSignup.Trace` starts from `SeatsFor`, and records another watch's student only where it took an open seat the watch could take (asked through `SignupSimulation.HasHeldLeft`
    from `OnPlaced`, before the seats are taken). `SeatingProgram` needed nothing: it reads the trace's seats.
  - *Left alone:* `EvenRoom` (no capacities), `OutsideExposureFinder` (being dropped).
  - *Tests:* `GuidanceReserveTests` 22 → 26 (same answer alone and together, lost seats 70/170, small part with athletes' seats, the trace's seats and others' takes). The test helper now
    gives the rules the timetable's watches. Guidance + AccessSeat 471 passed, 8 skipped; Access 587 passed.
- *Next:* the screens.
