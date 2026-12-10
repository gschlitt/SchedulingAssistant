# Access guidance in the app: item notes

Ledger entry: [LEDGER_access-guidance.md](../LEDGER_access-guidance.md). Design: the charter
[designs/access-guidance/access-guidance-charter.md](../../../designs/access-guidance/access-guidance-charter.md) (the
philosophy; principle 12, "the verdict must be true", comes first). The older speculative design beside it,
[access-guidance.md](../../../designs/access-guidance/access-guidance.md), is evidence only and may be discarded.

<details>
<summary>Files to read first</summary>

- **The charter** (link above), in full. Principle 12 is the top priority; "How we'll know it's right" sets the four
  test layers; principle 8 says a route is ordinary edits (no draft copy, no new write path).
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
to fix this" on a watch's problem. The problem list, one flat list per watch. The trail is the undo history since the
route began ("back to here" is undo to that step); ways out: done, stop here, back to start; a save ends it. "Not
that" replaces 1.2.5's "Don't suggest moving this" (a separate backlog line removes the old one).

**Production risks to watch:** moves must go through `SectionHistory.Record` like a drag, so there is no new write
path (`SectionWritePathTests` will catch a new one); a swap is two section writes in one step; the map's work must
never block the UI; nothing is stored, so `MinimumVersionToWrite` is expected to stay No. The four rules for the
shared database are unchanged: a route is unsaved work like any other.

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
- **The charter is the design.** Its principles decide; the wireframe shows one way to meet them; the older
  speculative design is evidence only.

</details>

<details>
<summary>Dead ends</summary>

None yet in the app.

</details>

<details>
<summary>Technical issues</summary>

- **Known gaps in the wireframe** (2026-12-10): no narrowing check for a watch with no full slate; narrowing looks at
  pairs of parts only; it skips a part of more than 12 sections; a watch already worse isn't checked for getting worse
  still; few swaps were tried.
- **The wireframe has no campus rule;** the app's slate search does. Verdicts must use the app's rules.
- **The wireframe numbers courses with bit masks** (`1 << i`), so it can't take more than about 30 courses in a
  watch. Don't carry that over.
- **Three wireframe bugs were found by luck,** not by tests (a cache key, un-stranding counted as harm, a problem
  counted twice): the reason for the charter's four test layers.

</details>
