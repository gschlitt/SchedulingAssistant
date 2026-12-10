# Access Analyzer and easy access watches: item notes

Ledger: [RELEASE_1.2.5.md](../RELEASE_1.2.5.md). Design: [designs/1.2.5/access-analyzer.md](../../../designs/1.2.5/access-analyzer.md).

<details>
<summary>Files to read first</summary>

- `designs/1.2.5/access-analyzer.md`: the spec. Status block at the top; Terms (D2); decisions D1-D29; Phase 2 rules 1-41; Phase 3 wireframe rounds table; Phase 4 (what is stored, the watch upgrade) and Phase 5 (layers, saving, tests) at the end.
- `designs/1.2.5/access-analyzer-handoff.md`: older handoff (written 2026-11-10). Its branch and release notes are out of date; the ledger replaces it for state. Its summary of the method and working agreements still holds.
- `designs/wireframes/`: the clickable HTML wireframes (rounds 1-8 settled; r8 is components in Courses, the setup wizard and D28; r9, Check all courses, settled 2026-11-23; all planned rounds done). Each round starts as a copy of the last and keeps its own file as the record. Reviewing them in Claude's browser pane: see `docs/dev/dev-machines.md` (to load an edited file afresh, close the tab and open the `file:///` URL again; reload and a same-tab navigate can keep the old page and its test clicks). `window.__access` exposes the mock's engine (`proposal`, `accessChanges`, `analysesFor`) for checking scenarios from the console.
- For the suggested moves (lines and panel, 2026-11-27): `Services/Access/MoveRanking.cs` (its options come from
  `FewestMoves.cs`, the fewest-moves search, renamed from `MoveSuggestions` on 2026-11-28), then the sections "User
  axioms, suggestions, tiles and lines" and "Code health" below.
- `src/TermPoint/Services/Access/`: the engine (piece C); start with `AccessAnalyzer.cs`, `AccessInputs.cs`, `ConflictMarks.cs`. Shape in "Piece C: engine shape" below. Tests: `src/TermPoint.Tests/Access*Tests.cs`; `AccessEngineMeasurementTests` times it on a copy of the UBC demo database.
- Piece D's session state and UI (to build E on): `Services/Access/AccessState.cs` (invalidate it after any change to
  component types, courses' components or the set-up mark), `AccessWatchToggler.cs`, `ViewModels/Access/`
  (`AccessText` holds all user wording; `AccessTabViewModel`), `Views/AccessTabView.axaml`, `Views/BottomLeftTabs.axaml`.
  Piece E's steps are Phase 6 "E. Components" in the spec; its code starts at `Services/Access/AccessSetupService.cs`
  and `ViewModels/Access/AccessSetupWizardViewModel.cs`.
- `designs/1.2.5/slot-browser.md`: related; its D3 level 2 is judged by whole slates.
- Memory note `project_access_analyzer` (Greg's own working notes).

</details>

<details>
<summary>Decisions and why</summary>

- Method: Progressive Design Spec, six phases, each locked by Greg before the next. Phase 3 is settled one screen per round with a clickable HTML wireframe, not signed off as a batch.
- D17 (agreed): the Access panel is a tab beside Workload; each tab detaches on its own.
- D25 (agreed): an access watch is a filter preset you choose to watch. D26 (agreed): a custom tag can be watched directly.
- Round 5 (2026-11-18): Greg approved the wireframes' wording for coding but expects to fine-tune it once the feature runs; don't treat it as final at the Phase 3 lock.
- Round 6 (2026-11-18): Greg chose conflict marks ("teal boxes") plus delivery type, the first piece to ship. Review
  the same day: costly-only marks by default, plus a **Mark all conflicts** box (off by default) that marks every conflict
  as today, because removing one may still help and the user may know things about two sections that TermPoint
  can't (built as 6b); tag watches same as presets; red stays; Delivery Type beside Campus; the reworded Section
  Type and Meeting Type descriptions work. What's new: the upgrade banner, kept, pointing to the box.
- 6c (Greg, 2026-11-19): a watch covers exactly the sections its filter shows (cohort tags on chosen sections), so
  the Courses list must say which sections each course offers the slates; and a watch of one section per component should
  say "fit together" / "X conflicts with Y", not "1 slate" or a best partial. Built as 6c.
- 6d (Greg, 2026-11-20): a missing component counts as no full slate.
- 6e (Greg, 2026-11-20): a Multi-campus box per watch, off by default, quiet, under the course list, shown only when
  the watch spans campuses. Tried first: mixed slates always allowed and flagged, but that was noisy and counted slates
  most users don't want, and watch setup should be as easy as picking four courses. Off keeps 6d's one-campus rule
  (stranding names the box); ticked counts mixed slates quietly and flags them when every slate mixes. A stored field
  on the watch. Greg agreed the box as built (2026-11-20).
- Round 6 closed (Greg, 2026-11-20): 6b-6e approved, including the section phrases, the one-section wording, the
  mixed-campus notice and the Lost notice wordings; Mark all conflicts got Greg's own hover. Like round 5's, the
  wording may be fine-tuned once the feature runs.
- Round 7 answered by Greg (2026-11-20): wording agreed; with the other advisories; stranded speaks too; no ghost
  on the grid; new notice wordings agreed; try the lines during a meeting drag (built as 7b, with a switch: floating
  message bar or by the pointer). Found while testing: a bar that takes its own row pushes the grid down under the
  pointer mid-drag, so it must float. 7b also keeps one line per watch (its worst change). Greg chose the message
  bar over "by the pointer" (2026-11-20); the switch is gone from the page. Round 7 closed (Greg, 2026-11-20):
  stranded wording and one line per watch approved.
- Round 8 (built 2026-11-20, awaiting review; `access-panel-r8.html`): confirmed one-or-none components read "Any one
  section", not "One section" (round 2's count-like wording); inferred one-or-none is blank because it changes nothing;
  the form's advisory has no Open because Courses is a flyout; rule 36 drawn as Q32's recommended answer only. Found
  while building: in the mock, `.cs-body .new::after` (round 6) badges anything marked `new` inside a flyout body, so
  round 8 uses an explicit `.nw` badge.
- Round 8, Greg's first look (2026-11-20): "part" renamed **component** everywhere (spec, ledger, notes, r8's text;
  r1-r7 left as records; the mock's code keeps `parts`; the rename skipped plain English like "part of any slate").
  The column always lists components, "(inferred)" until confirmed, replacing the blank and "Any one section" above
  (Greg's reason: CHEM 213 and CHBE 201 behaved the same but looked different). Quick confirm: Confirm per row and
  Confirm all inferred, asked once. The heading hover was hidden behind the flyout in the mock (tooltip z-index). Built
  as 8b, awaiting review.
- 8c (Greg, 2026-11-20): the Components column folds (◂/▸ in its heading), remembered per computer; starts folded
  when no course has two or more components (an all-"Lecture" English department), open otherwise.
- 8d (Greg, 2026-11-21; D27): each section type says whether it is a component, asked once per database at the point
  of need (top of Access; a dialog when a watch is made first), pre-ticked from the component-name list; courses follow
  their section types unless set for the course. Replaces 8b's inferred/Confirm/Confirm all; Phase 2 rules 4-6
  revised in the spec. Rejected: a hard gate before any watch (breaks existing users' conflict boxes; friction at the
  moment watches should be easy); writing the inferred ticks when a database opens (changes a database just by opening
  it; read-only opens can't save). Unanswered = not stored, so readers and writers work it out the same way. In the
  mock, STAT 104 D got the section type "Online" (left from before delivery types) so the question has a type to leave
  unticked; ticking it shows the advisory.
- 8e (Greg, 2026-11-21): no Edit components links in the watch detail; with components set per department, per-course
  exceptions are rare and made in Courses.
- 8f (Greg, 2026-11-23; agreed, not yet built; supersedes 8d's model): a setup wizard the first time a watch is made, in
  Greg's terms ("do students register in more than one section of a course?"). No: done. Yes: mark the component
  section types, then check ALL courses' components (pre-filled), saved together. Each course owns its components; the
  course editor has the final say; inference is only a pre-fill. Greg rejected an "only multi-component courses" filter
  (assumes TermPoint is right; could hide things) and suggestions for Add Course (no sections yet). After a section type
  is newly marked Component, the follow-up goes to the course list, not the section editor (Greg: the course decides).
  Rule 8a (agreed): name a section whose component type its course doesn't list, since rule 7 would otherwise count it
  as an alternative and make access look better than it is. Open: suggestions for courses created by a section import.
  Built 2026-11-23 in `access-panel-r8.html`. Found while testing: unmarking a type silently rewrote every course's
  stored list when no watch changed, so unmarking now always asks in the row when any course has the type.
  Greg's review (2026-11-23): no this-term section counts or round-7 lines inside the wizard (cross-semester,
  once-for-all decisions); he'll fine-tune wording himself. Removed.
- D28 (Greg, 2026-11-23; supersedes D25, keeps D26): **filter presets go; the one way to make a watch is Watch on a
  tag**, as built. Reason: two sources of watches confused Greg himself (a watched tag plus a watched preset of the same
  tag); too much load, people give up. Accepted loss of capability for comprehensibility. Stays: the components
  machinery (8f wizard, courses own components, rule 8a), since a tag on a program's sections must still catch missing
  labs; marks, notices, pointer, Multi-campus box, subsets. Greg's answers (2026-11-23): (1) on upgrade each course-list
  watch becomes a tag named as the watch, put on its courses and their sections (stored data changes, so
  `MinimumVersionToWrite` Yes); (2) no new tagging helper, tagging stays as it is today; (3) when a watched course has
  sections without the tag, the watch detail shows one very quiet line, approved wording "Some sections of these courses
  are not tagged", never a list, so it can't mushroom. Accepted loss: other departments' (shared-schedule) courses can't
  carry the tag. Found: `Course.TagIds` exists and is applied to new sections of the course (not checked: existing ones).
  Built as 8g in `access-panel-r8.html` (2026-11-23), awaiting review; spec section "Revision 8g" and D28 row. The mock
  keeps its preset code inert (`presets: []`, no button). Found while building: the watch detail's section list holds
  only the watch's sections, so the untagged check reads the semester's (`secsSem`). Upgrade rule extended in the spec
  to tag watches with several tags or levels (same treatment); Greg agreed (2026-11-23).
- 8f and 8g approved by Greg (2026-11-23). Same day, round 8 closed: Q32 as recommended (Copy Semester copies section
  types anyway for multi-component courses, with a line); new rule 8b: a course created by a section import gets its
  components pre-filled from its imported sections' component types, said in one line of the import summary (wording
  still to draft for Greg; not in the mock). Existing courses' components are never changed by an import.
- Round 9 (Greg's answers 2026-11-23, before building): settle the results screen, a course on the grid, before setup,
  and Q28; missing components and rule 8a sections in a quiet "Worth a look" list; button stays in the Access header.
  Built 2026-11-23 in `access-panel-r9.html`, awaiting review (spec: "Round 9" under the rounds table). Choices made
  while building, for Greg to confirm: a course alone follows the one-campus rule (so BIOL 201 L3 is reported stranded);
  out of date keeps the old results; a course with a missing
  component isn't also judged for slates (rule 40). Mock data: BIOL 340 (untagged, lab L1 on its only lecture) added;
  Semester changes 8 drops BMEG 230's tutorials and adds ENGL 105 T1 (Discussion); the suggestion now reads this term
  plus "an earlier term" (As planned), so a component not offered this term is still suggested. Found: "(Multi-campus
  is off)" in the stranded reason makes no sense for a course alone, so the check drops it.
- Round 9, Greg (2026-11-23): before setup the check doesn't run on the suggestion, since new watches don't either;
  the button opens the wizard first (as making a watch does). Read-only before setup: no check, a quiet comment that
  someone who can edit needs to set up first (draft wording). Built. Greg kept the other three as built (one-campus
  rule for a course alone, missing components quiet, out of date keeps old results): **round 9 settled 2026-11-23**.
- **Phase 3 locked by Greg (2026-11-23).** Q29: slot fine, `DetachablePanel` can do tabs; Q30 and Q31 as recommended
  (keep ▲ / ● / ○; no app notification for notices); Q32 answered earlier; Q33 moot; Q34: stable order, course then
  section code.
- **Phase 4 drafted (2026-11-23), awaiting Greg.** No new table: `isAccessWatch` and `watchMultiCampus` on the tag's
  record, `isComponent` on section types, `componentTypeIds` (null = never set) on courses, `deliveryTypeId` on sections,
  `AccessChecksSetUp` in `AppConfiguration`. The watch conversion goes in `DatabaseContext.Migrate` (schema version 2),
  so a reader's snapshot converts too and nothing new decides when; new tag IDs = old watch IDs (deterministic); old
  rows deleted (semester delete counts them). Found: `ReinitializeConnection` skips `Migrate` (must fix); Copy Semester
  without "Include all tags" would empty every watch (Q40); Edit Course's "apply tags to all sections" overwrites
  cohort tags (existing hazard). Local test databases hold 6 watches, 3 disabled, only one a course list.
- Q37-Q40 answered by Greg as recommended (2026-11-23): "(watch)" suffix on a name clash; own semester plus courses;
  disabled watches become unwatched tags; Copy Semester always copies watched tags, with a line (wording to approve).
  **Phase 4 locked by Greg (2026-11-23).**
- **Phase 5 drafted (2026-11-23), awaiting Greg.** Four layers: data; a pure engine in `Services/Access/` (WASM-safe);
  `AccessState` (session analyses, notices, what-if); UI. The editor pointer hooks in like `editVm.CheckConflicts`
  (`SectionListViewModel`). Found: today's grid scans only visible sections on purpose (comment in
  `ScheduleGridViewModel`), now Q41; multi-semester mode was never designed (Q43); `DetachablePanel` has no tabs yet
  (tab strip hosting two panels). To confirm before building: migration writes skip `MarkDirty`, but check
  `CheckoutService`'s unchanged-save logic.
- Q41-Q43 answered by Greg as recommended (2026-11-23): hidden partner = mark the visible tile, hover names it, no
  line; seats a later piece; several semesters analysed separately (worst named in the row, switch in the detail).
  Q44 recorded as D29 (engine static in `Services/Access/`, only `AccessState` registered). **Phase 5 locked by Greg
  (2026-11-23).** For Phase 6: measure the engine on UBC's real database before building UI; confirm the migration's
  writes reach D with the first save (`CheckoutService` unchanged-save logic); `ReinitializeConnection` must run the
  conversion.
- **Phase 6 drafted (2026-11-23), awaiting Greg.** Pieces A-H in the spec: A delivery type; B data layer and conversion;
  C engine, then measure on UBC; D `AccessState`, marks, eye, first Access tab (list plus Mark all conflicts, since
  What's new points to it); E components; F analyzer screens; G pointer and drag line; H release. A-E is the smallest
  unit that includes the conversion; F-G store nothing new. Confirmed by code read: `ContentHashAtCheckout` is taken
  before the version gate and before `DatabaseContext` opens D' (so before `Migrate`), so a converted D' is never an
  "unchanged" save; the first save carries conversion and stamp together. `ReinitializeConnection`'s three callers
  (reader refresh, `SessionLifecycle.OnWriteLockLost`, `MainWindowViewModel` refresh) all pass `readOnly: true`.
  Open: Q45 (what ships, after C), Q46 (B and D released together), Q47 (Edit Course tag overwrite, backlog), Q48
  (delivery type details as a half-page).
- **Phase 6 locked by Greg (2026-11-24)**, Q45-Q48 as recommended: what ships decided after C's measurement; B and D
  committed separately on 1.2.5 but never released apart; Edit Course tag overwrite went to `release_state/backlog.md`;
  delivery type's details as a half-page at the start of A. **Next: piece A.**
- **Piece A details (A.1) drafted (2026-11-24), awaiting Greg.** Round 6's agreed parts kept; round 6's "round 5's
  preset rule" for deleting is moot (presets gone), so delete follows section types'. Found: Scheduling Environment's
  shared `Delete` (`SchedulingEnvironmentListViewModel`) rewrites sections and reloads the list without
  `OpenCardMessages.WhyRefused`, so deleting any type with a card open drops the typing (Q49). Code map for building A:
  type strings in `SchedulingEnvironmentTypes`; categories and descriptions in `SchedulingEnvironmentViewModel`; filter
  in `GridFilterViewModel` (shared via `SectionStore.FilteredSectionIds`); card text `SectionListItemViewModel.SectionTypeName`;
  right-click `SectionContextMenuViewModel.DetailSectionType`; Copy Semester options in `CopySemesterViewModel`; import
  columns `SectionImport/SectionImportColumns` (plus planner, writer, counts, messages, near-miss); backup CSV in
  `BackupService`; demo lists in `Demo/DemoData.SchedulingEnvironment.cs`. Nothing is seeded for new databases today.
- **A.1 approved (Greg, 2026-11-24), Q49-Q51 as recommended. Piece A built 2026-11-24** (Sonnet the C#, Opus the views;
  `DeliveryTypeTests` plus extended import, clone, context-menu tests). Choices made while building, for Greg's hand
  check: (1) the Delivery Type import column may be left out of a file (`ImportColumn.HeaderOptional`, only that
  column), since every column was required and old templates and the scraper's CSVs would otherwise be rejected;
  (2) the filter has no "No delivery type" entry, mirroring Section Type, which has none (round 6 drew one; adding it
  would be new for both); (3) the filter's Delivery Type button is hidden while the list is empty
  (`GridFilterView.UpdateAllHeaders`); (4) the right-click details label is "Delivery:" beside "Type:"; (5) the
  section Copy command doesn't copy it (it doesn't copy section type either); (6) editor layout (Greg, 2026-11-24, after
  a five-column row overran its headings at 400 px): Tags, Reserve Codes, Resources on one row; Campus and Delivery
  Type side by side on a row below.
  (7) cards (Greg, 2026-11-24): a collapsed card's top line shows the section type only; open cards add the delivery
  type and capacity in the same columns (`SummaryTypeText`, `SummaryCapacity`). Property lines (tags etc.) wrap at
  384 px (`SectionPropertyLinesMaxWidth`) instead of widening the card. Full suite 2026-11-24: one failure,
  `NetworkHangTests.AHungWrite_TimesOutByTheDeadline...` (file in use in its temp folder), passed on rerun: a flake.
  **Piece A hand-checked by Greg and committed 2026-11-24.** Next: piece B (Phase 6 steps B.1-B.6; write the
  fix-on-fix check into these notes before coding). `tools/section-import/README.md` says 19 columns.
- **Piece B built and committed 2026-11-24** (Sonnet the C#, Opus reviewed; full suite with the harness: 4912
  passed, 0 failed). Must not be released without D (Q46): the old watch UI still reads `ProgramWatches`, now empty.
  Conversion is `Data/Migrations/WatchConversion.cs` (excluded from the browser build), called from `Migrate`;
  tests `WatchConversionTests`, `AccessChecksDataTests`, `Harness/WatchConversionHarnessTests`. Choices made while
  building, where the spec left room: old rows store `mode` as a number (0 tag, 1 course; a string or the `mode`
  column is also accepted); "first watch by semester order" = academic year name, then semester sort order, then id,
  missing semesters last; a name shared by single-tag and other watches: single-tag rows mark their own tag, the rest
  share one new tag; a watch that covered nothing still gets its tag (nothing the user made disappears); the name
  clash check includes tags made earlier in the same run; a blank name becomes "Watch"; an old watch ID already used
  by a value row (practically impossible) gets a repeatable derived GUID; only `tagIds` is edited in section and
  course JSON, and only rows whose tags change are rewritten. `AccessChecksSetUp` lives behind
  `IAccessChecksSetupRepository` (demo version for WASM). Found: `IsMigrationNeeded` returned false for every
  version-1 file (the legacy column checks all say "up to date"), so the conversion would never have run; it now
  returns true for any stamped version below current. `ReinitializeConnection` also runs `InitializeSchema`
  (idempotent) before converting, only below version 2. Consequence for release: every 1.2.3/1.2.4 database is version
  1, so the first 1.2.5 open runs the migration (with its backup) even with no watches; 1.2.4 accepts version 2.
  Extension-data and clone tests now skip only unconditional `[JsonIgnore]`, so the written-only-when-set fields are
  covered. **Next: piece C.**
- **Piece C.1–C.2 built 2026-11-24, not committed** (Sonnet the C#, Opus reviewed): `Services/Access/` (14 files),
  `GetSectionTypeIdsByCourse` on the section repositories, `ProgramConflictService` now uses `SectionOverlap`; 124
  new tests (`Access*Tests`, fixtures `AccessTestKit`, `AccessMockSemester` = the r9 mock's data, variants 0–8, with a
  brute-force slate-count cross-check). Full suite 4914 passed, 0 failed; both compile checks clean. Choices made
  where the spec left room (for Greg's eye): Q18 names match as whole words anywhere in a type name ("Lab Section");
  two pins in one component both stay candidates; nothing covered = no slate but health Ok unless findings; Check all
  courses doesn't check setup itself (its caller does, round 9).
- **C.3 measured 2026-11-24** (`AccessEngineMeasurementTests`, self-skips without `DEMO\Test-TT.db`; numbers also in
  `%TEMP%\access-engine-measurement.txt`). 561 sections, 45 tags as watches (43 program-years, 2 converted):
  **every watch, analysis + marks, 23 ms** (budget 30); worst single watch 3 ms (GEOE-Y3: 7 courses, 15 components);
  Check all courses 4 ms; suggestion query 6 ms. **The one real cost: best partial is exponential in courses** when
  there is no full slate: 12 courses 9 ms, 14 courses 76 ms, 16 courses 790 ms, 18 courses 1.6 s. No program has
  over 9 courses, but a user can tag more. → Q52.
- **Q52 answered by Greg (2026-11-24): bound the search.** Built: a greedy pass gives a lower bound, then the exact
  top-down search runs until 300 subset tests (`AccessReasons.BestPartialSubsetBudget`, rationale in its doc);
  out of tests, it keeps the best found, `BestPartial.Complete = false` (wording later: "at least", F).
  `AccessBestPartialBoundTests`. Re-measured: every watch 25 ms; analysis ≤ 7 ms up to 32 courses, ≤ 70 ms at 126.
  Every real program is still searched exactly. **New, for Greg (Q53):** at that size the conflict marks cost
  instead: 32 courses 19 ms, 110+ courses about 0.5 s (one search per conflict with a can't-fit course). A tag on
  100+ courses can't describe a student's term, so the proposal is a course limit per watch (say 30): above it, no
  analysis or marks, and the watch says it is too big to check (wording for Greg).
- **Q53 answered by Greg (2026-11-24): cap at 30 courses.** Built: `AccessAnalyzer.MaxCourses` (rationale in its
  doc); over it, `AccessHealth.TooLarge` and nothing else, and no marks. The cap counts the chosen courses, so a
  subset of a large watch can still be analysed. `AccessWatchSizeTests`. Wording for the too-big watch: F (draft
  for Greg). Final: every watch 16–25 ms (varies run to run), at 30 courses 14 ms, over 30 nothing. Full suite
  4922 passed, 0 failed.
- **Q45 answered by Greg (2026-11-24): the whole feature (A–H) ships in 1.2.5.** No split into 1.2.6; F and G
  stay in this release.
- Found on real data: 25 of the 45 watches have no full slate, mostly from the scrape (CHBE-Y4: CHBE 453's only
  Studio overlaps its only lecture, Tue/Fri 14:00; before setup Studio counts as a component, Q18). The engine is
  right; expect UBC users to untick types like Studio in the setup wizard, and expect "No full slate" to be common
  on first open of scraped data.
- **D-core built 2026-11-24, not committed** (Sonnet the C#, Opus reviewed; plan in "Piece D: build plan"):
  `AccessState`, `AccessSnapshot`, `GridConflict` (the drawing record, moved and renamed), `ViewModels/Access/AccessText`
  and `GridAccessMarks`. Full suite 4943 passed, 0 failed; both compile checks clean. Choices: the analysis is lazy
  per watch (the grid pays only for marks); a failure computing marks logs and draws the grid without them; a tile's
  tooltip merges its entries' lines; "visible" = on the grid in any section block. Found: a database switch builds a
  new service provider, so `AccessState` can't serve another database; saves and reader refreshes both end in
  `SectionStore.Reload`. Changed on purpose: `GridWatchFocusTests` now asserts a conflict with a hidden subject IS
  marked, with the Q41 line (old rule: not reported). The old popup's badge stays at 0 until D-ui removes it. Not
  audited: which Scheduling Environment edits raise `GridContentChanged` (a tag rename must, for names in hovers).
  D-ui wording approved by Greg (2026-11-24): What's new as the r9 banner ("Access watches now mark only conflicts
  that cost students something: a section no one taking the watch's courses can use, or no way to take every course.
  To see every conflict as before, tick Mark all conflicts in the Access tab."); Q41 "<section> is hidden by the
  filters."; too big "Too many courses to check (more than 30)"; empty tab "No access watches yet. An access watch is
  a tag you watch: TermPoint then shows whether students can take all its courses together. [+ Add a watch]";
  Add a watch note, Greg's own: "An access watch is a tag watched for student access, to ensure that students can
  register in a full slate of sections without time conflicts. If your tag describes courses (or specific sections)
  you wish students to take together, you can enable the watch by clicking the eye."
- **D-ui built 2026-11-24; hand-checked by Greg and committed with D-core the same day.** Next: piece E. (Sonnet the C#, Opus the views and review).
  Access tab beside Workload: the tab strip is both panels' title (`BottomLeftTabs`; empty `Header`, window titles
  passed to `DetachSlot`), each tab detaches alone, a detached tab hides from the strip, a red dot on Access when a
  watch needs a look. List rows: Path marks (not Unicode, WASM), name, health line (`AccessText.HealthLine`, the
  mock's `healthSegs` without seats, cautions, pins, subsets). Eye in the Tags popup and Scheduling Environment → Tags
  (`AccessWatchToggler`: one tag `Update`, then invalidate and redraw; refuses read-only). Add a watch opens the Tags
  popup with Greg's note. What's new entry for 1.2.5. Old popup, `AccessPanelViewModel`, `WatchCreationViewModel`,
  `ProgramConflictService`, the `ProgramWatch` model and repositories deleted (table and schema kept; the conversion
  reads rows as JSON); Semester contents no longer counts watches. Full suite 4904 passed, 0 failed. Found and fixed:
  Scheduling Environment edit and delete never told the grid (no `GridContentChanged`), so a renamed tag stayed stale.
  Choices for Greg's eye: "N conflicts" only in the general health line (as the mock); "A or B can't fit" sorted by
  course code; the Header's 12 px margin leaves a small gap before the tabs (`DetachablePanel` not edited). Not done:
  campus and course renames don't refresh Access names until the next reload; the old ProgramWatches rows of a
  semester emptied in 1.2.5 are no longer deleted (always empty after the conversion).
- Greg's hand check, first comment (2026-11-24): a partner hidden by the chosen Subjects (top banner), not the
  filters, was said to be "hidden by the filters". Now the hover names the reason (`HiddenReason`, from
  `FocusService.Matches`); draft wording for that case: "<section> isn't shown: its subject isn't one of your chosen
  Subjects." Approved by Greg (2026-11-24).
- Round 7 as first built (2026-11-20): the pointer reads "Access: <clause>" like the
  editor's "Room conflict:" lines, because the draft's "Affects access for Enviro Y2" makes the user click to learn
  anything; at most two lines (the editor is tight; no single edit in the mock touches four watches, so the fold is at
  three); worst first; the open watch's what-if line shows any change to its line, while the pointer speaks only for
  rule 31's kinds; the grid stays on the saved schedule (the real grid shows only saved sections while editing).
  The real editor already has a live advisory box (`ConflictWarning`, from a throwaway draft section) at the top of the
  card: the pointer can follow that pattern.
- Wording (Greg, 2026-11-19): "conflicts", never "clashes"; unconfirmed components are "inferred", never "guessed". In
  user-facing text, docs and code.
- Greg (2026-11-16): add the feature to the 1.2.5 ledger. Earlier it was "release undecided, probably not 1.2.4".
- **Open questions answered (Greg, 2026-12-02).** Agreed, not yet built unless marked:
  - "If applied:" stays at the top of the card, by Apply (as built).
  - A watch with no full slate (nothing missing) compares its best partial: change line "Access: fewer (more) of W's
    courses would fit together."; notice "Moving X means fewer of W's courses fit together. Open W for more detail."
    Only when both before and after are `Complete` (see "Reporting" above).
  - Ranking ties are broken by the gain to the other watches that are on.
  - Why list keeps the number when it is every one: "10 sections stranded, 10 of them trace back to …" (as built).
  - Two moves that only work together get a line: "CIVL303 T1A conflicts with CIVL315 101, so **CIVL-Y3** has no full
    slate. Fixing this alone isn't enough: CIVL332 T1A's conflict with CIVL320 101 must be fixed too."
  - Two separate problems: panel line approved as drafted ("Move X or Y to a free time: fixes one of 2 separate
    problems keeping W from a full slate.").
  - The other end of the first suggestion's conflict stays as the second suggestion (as built).
  - A course checked alone: "Students taking CIVL315 can't take …" approved (as built).
  - "Show sections with the same tags" gets a right-click menu on section list cards, in 1.2.5.
  - A watch gaining a full slate may show stranded sections for the first time: acceptable, announced by the change line.
  - Loose tags ("take some of these" watches): later release (backlog). Round 6d's day widths: backlog.
  - Wizard question 2 keeps ticking from the component-name list.
  - Converted watches with no setup: show Add a watch and Mark all conflicts; clicking opens the setup wizard first.
  - Empty Access tab after setup: "No watches yet. Add a watch to see whether students can take every course of a set."
  - Greying: outside stepping, faded = stranded (unchanged). While stepping, faded means only "not in the slate shown";
    its hover says "Not in slate 3 of 34" plus the reason ("…and in no full slate" / "course unticked" / "pinned
    out"). Hover wording to show Greg before coding. Opening another watch turns stepping off, and it stays off on
    coming back (Greg); already so (`AccessPicture.Begin`), now pinned by `OpeningAnotherWatch_TurnsSteppingOff`.
  - **Watch open = its tag ticked, both ways (Greg, 2026-12-02; built).** Unticking the watch's tag,
    "Clear all tags" or the overall Clear closes the watch (`AccessWatchFilter.OnFilterChanged`); a semester switch
    closes it too (Greg chose closing over keeping it with its tag re-ticked), before the filters clear
    (`ScheduleGridViewModel.ReloadCore`). A course checked alone is not closed by its course filter. Tests in
    `AccessGridPictureTests`.
- **Building the 2026-12-02 answers (Sonnet, reviewed by Opus).** Tie-break by gain to the other
  watches BUILT (`MoveRanking.GainElsewhere`, `Analysis.SetOtherWatches`, set in `AccessState.Compute`; "on" = every
  other watch of the semester; UBC copy: +4 ms for 15 watches). Two-problems line: already built as "Try moving X or
  Y: fixes one of 2 separate problems …". No-full-slate comparison: already built as the design's "Closer/Further
  from a full slate" lines; the "fewer of W's courses" wording and notice were the 11-30 draft (notices were removed
  by reporting by change): asked Greg. Paired-moves line: only the tangled `FewestMoves([], 2)` case lacks a line,
  and it can have many equal pairs (GEOE-Y3: 31): asked Greg which way. **Greg chose option 1** (line only when
  exactly one pair works; tangled cases stay silent). That case IS the two-separate-problems case, whose line hover
  (`AccessText.SeparateProblemTip`, approved 2026-11-26) already says it, so nothing more to build.
  Stepping hovers BUILT (wording approved 2026-12-02): `AccessText.NotInSlateTip` / `NotInSlateUntickedTip` /
  `NotInSlatePinnedTip`, from `GridAccessPicture.LookOf` (new `slatePosition` argument). Stepping already faded only
  the sections not in the slate shown; only the hovers were missing. Test
  `WhileStepping_FadedTilesSayTheyAreNotInTheSlateShown`.
  UI items BUILT: (1) section cards' right-click "Show sections with the same tags" via new
  `Behaviors/ItemContextMenuBehavior` on the ListBox (one menu built on right-click, none per card; a right-click
  inside a TextBox is left alone; the press is handled so selection doesn't change), command
  `SectionListViewModel.ShowSameTagsCommand` → `ShowTagsRequested` → `Filter.ShowSectionsWithTags`. (2) Add a watch
  shows once set up or when watches already exist (`AccessTabViewModel.ShowAddWatch`); before setup it opens the
  wizard first. Mark all conflicts needed nothing: it already shows whenever a watch has conflicts. (3) Empty list
  line `ShowNoWatchesLine` / `AccessText.NoWatchesText`. Greg checked all of the above in the app (17-item list), 2026-12-02: all good.
- **Hush idea: probe (2026-12-02).** Greg asked whether users could quiet conflicts students don't really have
  (sections taught together; components that may overlap). Probe on the UBC copy, Winter Term 1, last saved state
  ([probes/hush-ubc-2026-12-02.txt](probes/hush-ubc-2026-12-02.txt), code beside it): 280 conflicts inside watches;
  221 are none of the hushable kinds; same course 26 (mostly matching-letter tutorial/lab pairs like BMEG230 T1A x
  L1A, which look like alternate-week or linked sections); taught together 5 (CPEN481/ELEC481, ELEC491F/ELEC494,
  MTRL466/467); identical times only 28. Of the 32 drawn without the conflict switch, 27 are "other".
  BMEG230 T1A and L1A both meet every week, Tue 15:00–17:00 (Greg checked the public site): not alternate weeks.
- **Decided (Greg, 2026-12-02): the user "permits" a conflict by hand, at least for this release.** No inference
  (identical-times links were considered and set aside: too clever for now). A permitted pair counts as no conflict
  for students: slates may hold both, stranding and suggestions treat them as compatible, and no conflict mark is
  drawn. Goal, like the last few days' work: cut noise to what matters. The UI is still to be discussed. Stored, so it
  raises `MinimumVersionToWrite`; storage can share Part B of `designs/1.2.5/conflict-muting.md` (a new Kind for
  students, no resource), so muting and permitting cost one version raise between them.
  - **Greg, 2026-12-02: permits live on the section and should survive copying semesters**, because many are
    permanent ("in BIO 301 the lecture and labs always run together"). Lec-A lists Lab-1 and Lab-2; each lab lists
    Lec-A; the labs don't list each other. Proposed: name the other section by course + section code (courses are not
    per-semester, so that name survives a copy where an ID would not). Under discussion, not settled.
  - **Greg, 2026-12-02:** always two-way (both sections list each other; permitting and undoing write both). Not in
    the section editor (a picker would be hundreds long). Permitting and undoing both live in the Access panel and/or
    on the grid, never permit-in-one-place, undo-in-another.
  - **Settled (Greg, 2026-12-02):** a permit is a "schedule fact" about two sections, stored on both sections (named
    by course + section code). **Copy Semester carries permits over; copying one section does not.** The section card
    shows a quiet line stating it, with a hover saying where it is set (wording to Greg first). Proposed UI, not yet
    confirmed: grid tile right-click "Students may also take ▸" (overlapping sections, ticked = permitted) and, in the
    Access panel, Permit on each conflict line plus a "N permitted" line with Undo.
  - Code paths (checked 2026-12-02): `SectionListViewModel.CloneSection` (editing copies, grid moves) must keep
    permits; the Copy command (`SectionListViewModel` ~1655, `new Section`) must not; `CopySemesterViewModel` ~307
    (`new Section`) must copy them. The card line is on every card: set values directly, no class-conditioned style.
  - **Greg, 2026-12-02:** Copy Semester gets a checkbox for it, default on, like its other "Include …" options.
    Card wording approved: line "Overlaps with Lab-1, Lab-2"; hover "These sections overlap this one, but students are
    allowed to take them together, so they don't count as a conflict in access watches. Change this by right-clicking
    the section on the schedule grid, or in an access watch's panel." Checkbox approved: "Include any permitted
    overlaps", under "Include all section meeting times and:", ticked by default (its neighbours start unticked).
  - **Controls, proposed 2026-12-02 (awaiting Greg):** the panel names conflicts in sentences and hovers, not a list
    of lines, so there is nowhere natural for a Permit button there. Proposed: act only on the grid, read everywhere
    else. Grid section menu, beside Pin/Keep, shown while a watch is open and something in it overlaps the section:
    "Overlaps with…", expanding in place to a checklist of those sections (ticked = permitted); a tick saves at once,
    both sections, one undo step; same gating as other grid edits (write lock; `OpenCardMessages.WhyRefused`; inside
    `SectionHistory.Record`). Panel: a quiet "N permitted overlaps" line in the open watch, hover lists the pairs.
    The approved card hover names the panel as a place to change it, so it needs rewording if this is accepted.
  - **Approved (Greg, 2026-12-02): the grid-only controls and wording above.** Menu item "Overlaps with…"; checklist
    heading "Students may take this with:", rows "BMEG230 L1A  Tue 15:00–17:00". Panel line "2 permitted overlaps",
    hover "BMEG230 T1A overlaps with L1A. BMEG230 T1B overlaps with L1B. Change these by right-clicking a section on
    the schedule grid." Card hover now ends "Change this by right-clicking the section on the schedule grid while an
    access watch is open." Greg stressed: a permit is a real change (unsaved until Save, marks the database changed),
    writers only (hidden for readers), and one undo step per tick or untick (both sections in one `SectionHistory.Record`).
  - The "uncommitted wizard example wording" question is moot: the tree was clean on 2026-12-02.
  - **Decided (Greg, 2026-12-02): a permit names the other section by ID, not course + code**, because renaming a
    section code would silently break code-named permits; Copy Semester translates old IDs to the copies' IDs.
  - **Built and committed 2026-12-02:** `Section.PermittedOverlaps` (list of `PermittedOverlap { SectionId }`,
    each a `PersistedRecord`); `Services/Access/OverlapPermits.cs` (a pair counts only when BOTH list each other, so a
    half-written pair never hides a conflict); `SectionOverlap.Conflicts`/`OverlappingMeetings` honour permits (one
    hook covers slates, stranding, suggestions, reasons, marks), `SectionOverlap.Overlaps` is the raw test. Grid menu
    "Overlaps with…" (`SectionContextMenuViewModel.FillOverlaps`/`ToggleOverlap`): lists covered sections that
    overlap, minus same course + same section type (parallel labs); a tick saves both, one step; the menu stays open (Greg: closing it was irritating).
    Card line via `SectionListViewModel.ApplyPermittedOverlaps` + `CardPropertyKind.PermittedOverlaps` (built in
    `PropertyLinesBehavior`, no AXAML); card and panel show only permits that still overlap. Panel: the last phrase of the open watch's status line, bold with its own hover (Greg),
    `AccessWatchDetailViewModel.PermittedOverlapsPhrase`; closed rows don't show it. Copy Semester box under the meeting sub-options.
    `MinimumVersionToWrite` raised to 1.2.5. Tests: `PermittedOverlapTests.cs`, a step test in `SectionWritePathTests`.
  - Approved (Greg, 2026-12-02): the undo labels ("Permit overlap of X and Y" / "Remove permitted overlap of X and Y")
    and leaving parallel labs out of the list. Greg checked it in the app: "looking very good".
  - After the app check (Greg, 2026-12-02): the panel's count moved into the open watch's status line, bold with its
    own hover (added in the detail view model, not in `AccessText.HealthPhrases`, so closed rows stay as they were);
    the "Overlaps with..." menu stays open after a tick (closing it was irritating; the popup hangs off the grid, not a
    tile, so the reload leaves it alone). Commit db8c257.
  - **Teaching the feature (Greg asked how users would learn it, 2026-12-02).** Agreed plan, cheapest first: (1) hovers
    explain the panel already; the one gap was finding permits, closed by `AccessText.PermitHintTip` ("If students can
    take these at the same time, right-click either section and choose Overlaps with…", approved), the last conflict
    line before hidden-partner lines, writers only, open watch's marks only (`GridAccessMarks.Build(canPermit)`;
    commit da05f69; not yet seen in the app). (2) A 5–7 step first-time tour on demo data (tour skill): open a watch,
    read the status line, step slates, a conflict mark and its move, permit an overlap; offered on first opening Access,
    replayable from Help. (3) The "What's an access watch?" page with a 2–3 minute recording, best on the WASM demo.
    Build (2) and (3) together at release; "full slate" is the idea to teach first. All wording to Greg first.
- Greg (2026-12-03): the "Access watch" heading stacks the green eye centred above the words, in both places: the filter
  bar's Tags popup and the Tags list's column header (which makes that grid's header row slightly taller). Not yet
  seen in the app; not committed.
- Greg (2026-12-03): a section new to a watch (tagged, or created tagged) that no slate can use gets its own change line,
  approved wording "CHEM 101 L5 joined the watch, but no slate can use it" (would form "would join ... could use"; over 4
  named sections it collapses to "6 sections joined the watch, but ..." with a ▸ list). Before, the box stayed silent though
  the panel listed the section. Only with a full slate at both points (a gain's "N sections stranded" already counts it);
  not a loss, so the drag box keeps its colour; untagging an unusable section says nothing. `WatchChange.JoinedUnusable`,
  tests in `AccessChangesTests`; design table row added. Access tests pass (557); not seen in the app; not committed.

</details>

<details>
<summary>Piece B: fix-on-fix check for ReinitializeConnection (B.6, 2026-11-24)</summary>

The conversion runs inside `ReinitializeConnection` only when `user_version` < 2, before `ApplyReadOnly`, in
`Migrate`'s own transaction, without the pre-migration backup. Code callers are two (all `readOnly: true`); the
writer's fresh-copy path (`RefreshLocalCopyAfterFailedCheckAsync`) rebuilds the services, so it goes through the
constructor's `Migrate`, not here.

- **Reader refresh** (`MainWindowViewModel.RefreshData`, user-clicked; no automatic refresh exists). At that moment:
  the connection is closed (BeforeOverwrite) and D'' swapped; no save, heartbeat or backup touches D'' (readers don't
  save or back up). The poll compares D against `HashAtCheckout` (D's bytes, set at the swap), never D'''s content,
  so converting D'' can't make the poll see a change and loop. A throwing conversion rolls back and counts as a failed
  reopen: 3 attempts, then the existing "connection lost" line. D'' is a throw-away copy: rule 3 doesn't arise.
- **Demotion after lock loss** (`SessionLifecycle.HandleWriteLockLostAsync` → `DemoteCoreAsync` AfterOpen). Usually
  reopens on a fresh D'' copied from D (unconverted if the last writer was 1.2.4 or Bob never saved): converted as
  above. If the snapshot failed, it reopens on the kept D' (the only copy of unsaved work): that file was opened by
  this session's constructor, so it is already version 2 and the conversion writes nothing. Pinned by a test
  (reopening a version-2 file leaves its bytes unchanged). The poll timer starts just before AfterOpen, but a refresh
  needs the user's click and Mode is already ReadOnly, so this is today's window, made no wider except for an
  unconverted D''.
- **Writer save paths:** untouched. `ContentHashAtCheckout` is taken before the constructor's `Migrate`, so the first
  save after a conversion is a real one (test pins it).
- **Tests:** conversion cases (unit); twice = identical rows; first save real; harness: reader refreshing onto a file a
  1.2.4 writer saved, and a demotion onto an unconverted D.

</details>

<details>
<summary>Piece C: engine shape (Opus, 2026-11-24)</summary>

Reference implementation: the r9 mock's script (`designs/wireframes/access-panel-r9.html`, `groupsFor` … `analyse`,
`conflictMarksFor`, `runCheck`, `mismatches`, `derivedParts`). The engine ports its logic, returns **structured results
only** (ids, kinds, lists; no sentences: wording is F's), and fixes the mock's shortcuts listed here.

- `Services/Access/`, namespace `TermPoint.Services.Access`, static/immutable (D29), models only (WASM).
- `SectionOverlap.Conflicts(a, b)` and `OverlappingMeetings(a, b)` (rule 13); `ProgramConflictService` calls it until D
  deletes that class.
- `ComponentNames.LooksLikeComponent(name)`: Q18's list (Lecture/LEC, Laboratory/Lab, Tutorial/TUT, Discussion/DIS,
  Recitation/REC, Seminar/SEM, Studio/STU, Workshop/WKS, Practicum/PRA), ignoring case, whole words.
- `AccessInputs`: one semester's saved sections + `Proposal` (upserts, removed ids; empty = saved), courses by id,
  section types in sort order, `SetUp`, the suggestion source (section type ids seen per course, every semester).
  Component types: `SetUp` ? `IsComponent` : name list. A course's components: `SetUp` and stored list not null →
  stored ∩ component types; else suggestion = (seen ∪ this view's types) ∩ component types. Sorted by type order.
- Suggestion query: `ISectionRepository.GetSectionTypeIdsByCourse()` (one SQL query, orphans excluded; demo version
  in memory).
- Grouping (rules 7–10, 8a): ≤ 1 component → one group of all sections; ≥ 2 → one group per component, others not
  counted, any empty group → course missing and left out. Mismatches (8a, set up only) over the course's semester
  sections, not just covered ones. Pins narrow a group.
- In person (campus rule 15/6e): has a non-remote meeting and a campus. Mix = two in-person sections, different campus.
- Search on an index-based compatibility matrix built once per analysis. Fix to the mock: when the count hits the cap,
  the used set is incomplete, so each unused section gets an existence search with it fixed (roles stay right).
  Costly marks test only the stranded sections with the pair ignored, not a full recount.
- Stable order (Q34): courses by calendar code, components by type order, sections by code.
- `AccessAnalyzer.Analyze(inputs, covered, multiCampus, subset, pins, cap)` plus a watch overload (tag coverage, D28;
  untagged flag 8g). `ConflictMarks.For(...)` (rule 33, Q22, 6b; Harmless only with Mark all conflicts).
  `CheckAllCourses.Run(inputs)` (rules 39–41, round 9: one-campus rule, missing components quiet).
- Measurement vehicle (Greg, 2026-11-24): `C:\ProgramData\TermPoint\DEMO\Test-TT.db` (always a copy): UBC
  Engineering Winter Term 1, 562 sections, 228 courses, 43 program-year tags (BMEG-Y2 … MINE-Y4, 2–9 courses each)
  to treat as watched tags, plus 2 old watches (schema version 0, so the copy also runs the piece B conversion).
- Not in C: notices (F), what-if (G), seats (Q42: later), cautions (F, from per-section slate counts kept on the
  result), all wording.

</details>

<details>
<summary>Piece D: build plan (Opus, 2026-11-24)</summary>

Split in two because D.3–D.5 edit `.axaml` (Greg closes the files in VS first) and wait on wording.

**D-core (no `.axaml`):**
- `Services/Access/AccessState.cs`, singleton, both DI paths. Holds one snapshot per loaded semester (`AccessInputs`,
  each watched tag's `Analysis` and `ConflictMarks`). **Lazy:** handlers only mark it stale and raise `Changed`;
  `Current` recomputes when stale. Stale on `SectionStore.SectionsChanged` (semester switches, saves and reader
  refreshes all end in a reload), `GridChangeNotifier.GridContentChanged` (tag rename etc.), and `Invalidate()`
  (eye, Mark all, later components). Ordering: `ScheduleGridViewModel` takes `AccessState` as a constructor
  dependency, so DI builds it first and its handlers run before the grid's reload (the codebase's existing pattern
  for `FocusService`, `SubjectColorPresenter`). The suggestion query runs once per recompute.
- **Mark all conflicts:** `AppSettings.MarkAllAccessConflicts` (per computer, default off), set through `AccessState`.
- Grid: `AccessState`'s marks replace `DetectConflicts`, over the whole semester (rule 29), every watched tag. The
  drawing record keeps today's shape (moved out of `ProgramConflictService`); glow and lines unchanged. Hover lines
  (port of the r9 mock's `conflictTips`, approved round 6 wording) go on the tile's existing tooltip. Q41: a partner
  that is filtered off gets the mark on the visible tile, no line, and one hover line (draft wording, for Greg).
- Wording lives in one UI-side static class (`ViewModels/Access/AccessText.cs`), never in the engine (D29).
- Tests: `AccessState` (stale after reload / invalidate, a semester switch, multi-semester separate, Mark all);
  grid marks after a save and after a reader refresh; hover texts.

**D-ui (`.axaml`, after Greg closes the files):** the eye in the Tags popup and Scheduling Environment → Tags
(disabled read-only; calls `Invalidate()` and redraws); the Access tab beside Workload (tab strip over two
`DetachablePanel`s; list rows ▲/●/○, name, health line with conflict count, ported from the mock's `healthSegs`
without seats, cautions, pins or subsets; Mark all conflicts at the foot); remove the filter-bar popup,
`AccessPanelViewModel`, `WatchCreationViewModel`, `ProgramWatchItemViewModel`, `ProgramConflictService`, the
`ProgramWatch` repository (the conversion reads JSON) and their tests; What's new entry. Files: `MainView.axaml`,
`ScheduleGridView.axaml`, `AccessPanelView.axaml` (deleted), the Tags popup's and Scheduling Environment's views.

</details>

<details>
<summary>Piece E: build plan (Opus, 2026-11-24)</summary>

Split like D: **E-core** (Sonnet: services, view models, tests; no `.axaml`) then **E-ui** (Opus: the views, after
Greg closes them in VS: `CourseListView`, `SchedulingEnvironmentListView`, `CopySemesterView`, `ImportSectionsView`,
`AccessTabView`, the Tags popup's view; new `AccessSetupWizardView`).

- **Writes:** one `AccessSetupService` (singleton, both DI paths; refuses without the write lock, like
  `AccessWatchToggler`): wizard No (types unmarked, set-up mark), wizard Yes (type flags, every course's list, mark),
  mark a type, unmark a type (with its affected courses), save several courses' lists. Each in one transaction
  (nullable-tx pattern), only changed rows written; then `AccessState.Invalidate` and `NotifyGridContentChanged`.
- **Wizard as a flyout page** (like Courses), not a window: WASM-safe and no picker/dispose deadlock. Same view model in
  "new type" mode for the follow-up after ticking Component. Wording from the r9 mock (approved for coding, 8f).
- **First eye before setup** (Tags popup, Scheduling Environment → Tags): opens the wizard; the watch is made only
  when it finishes. Access tab: the invite (editing) or the quiet read-only line until set up.
- **Courses:** Components column only after setup, folds (`AppSettings`, null = open when any course has 2+), ▲ with
  rule 8a's sentence. Edit Course group only after setup; Add Course then starts with an empty list (before setup:
  null). A course save invalidates `AccessState`.
- **Copy Semester:** section types kept for courses with 2+ components (rule 36) and watched tags kept (Q40) whenever
  the option that would copy them is off, in both copy modes (choice for Greg); lines before Copy.
- **Import (8b):** after setup, each new course stores its imported sections' component types; existing courses
  untouched; summary line names the courses with 2+.
- Not in E: round 7's what-if lines and notices (F, G).
- **Approved by Greg (2026-11-24):** Q40 "Watched tags are still copied, so access watches carry over."; rule 8b
  "Components were filled in for BMEG 230 and CHEM 201 from their sections' types. You can change them under
  Courses." (up to three named, else "12 new courses"); Copy Semester keeps them in both copy modes.
- **E-core built 2026-11-24** (Sonnet; Opus reviewed): `AccessSetupService`, `ComponentSuggestion`,
  `AccessInputsFactory`, `AccessSetupWizardViewModel`, `AccessTextSetup` (wording from the r9 mock, marked approved),
  `SectionTypeRowViewModel`, `CourseComponentsContext`; 53 tests (`AccessSetup*Tests`). Choices: rule 8b runs in
  the planner (`SectionImportPlanningRun`), so plan, summary and rows agree; "this term" counts and the Courses
  column read every loaded semester; a never-set course opens in Edit Course on the suggestion; the wizard keeps
  course ticks across Back. Not covered: rule 8b through the writer; demo saves aren't one transaction (no tx).
- **E-ui built 2026-11-24** (Opus): wizard view (`Views/Access/AccessSetupWizardView`), Access tab invite, Courses
  column (DataGrid columns can't bind width, so `CourseListView.SyncComponentsColumn` sets it), Edit Course group,
  Copy Semester and import lines, Section Type's Component column. Change from the mock: the "Stop counting it?" ask
  shows under the list, not in the row (the list is a DataGrid of stored values); the box only changes after a save.
- **Greg's hand check (2026-11-24/25), all built; E committed:**
  - "Access checks" is "access watches" in all user text (code comments still say checks).
  - Wizard: his new wording for the parallel-courses note (italics via `InlineFormatter`'s new `*word*`), question 2
    and the course check; course headings stay put (the flyout hosts pages in a ScrollViewer, so the rows' own
    ScrollViewer is capped by `WizardCourseTableMaxHeight`).
  - "Any one section" removed everywhere (wizard rows, Courses column now blank, Edit Course hint): it describes how
    the analyzer counts, not the course, and confused next to a lone ticked type.
  - Section Type description: his two paragraphs.
  - **Component boxes work before the setup** (a user who never makes a watch can still mark types). They show the
    guess (`ComponentBoxChecked`, display only, `[JsonIgnore]`) under a line saying so; the first click saves guess
    plus change as the setup (`SetComponentBeforeSetup`), courses stay null. A tick asks "which courses have it?"
    only when some course has a stored list; that step then returns to Scheduling Environment, not the main panels.
  - Access tab: invite is just "Two quick questions before using access watches" + Set up + "What's an access
    watch?" link (URL is a placeholder, `AccessText.WhatIsAWatchUri`: set in H); the empty-tab paragraph is gone;
    Add a watch and Mark all conflicts hide until set up. Workload | Access tabs: panel-title size, a divider.
  - Test DB: Greg's demo DB is `C:\ProgramData\TermPoint\DEMO\Test-TT.db`; to see the wizard again, delete the
    `AccessChecksSetUp` row of `AppConfiguration` and strip `isComponent` / `componentTypeIds` from the JSON (backup
    first; done once 2026-11-24).

</details>

<details>
<summary>Piece F: build plan (Opus, 2026-11-25)</summary>

Reference: the r9 mock (`listView`, `detailView`, `candText`, `cautionsFor`, `grid`/`entry`, `ctxMenu`, the legend bar in
`render`, `accessChanges`/`causeOf`/`noticeText`, `runCheck`/`checkView`). Its wording was approved for coding in
rounds 5–9. Split like D and E: **F-core** (Sonnet; no `.axaml`) then **F-ui** (Opus, after Greg closes
`AccessTabView.axaml` and `ScheduleGridView.axaml` in VS).

- **Notices (F.2).** Pure `Services/Access/Notices.cs`: `Compare(before, after)` per watch present in both, kinds as
  the mock's `accessChanges` (lost, left, mixes, essential, stranded, restored; one per watch, its worst). `AccessState`
  keeps the previous snapshot and compares **per semester present in both**, so a semester switch never makes one
  (no reason flag needed). Compares only after a section reload or a components/setup save
  (`AccessSetupService` says which courses); not after the eye, Mark all, Multi-campus or ticks. Session-only list,
  newest first; a new notice replaces the watch's older one; ✕ dismisses; a notice that stops being true (rechecked
  after each recompute) goes by itself. Cause from the semester's section diff: one section changed → the mock's
  `causeOf`; several (a reader refresh, an import) → a general cause (draft).
- **Open watch state.** A small singleton (`AccessPicture`) holds the open watch or checked course, ticks, pins,
  stepping index and Show other courses, and raises `Changed`; the tab's detail, the grid's legend bar, the grid's
  tiles and the right-click menu all read it. The analysis with ticks and pins is `AccessAnalyzer.Analyze(inputs,
  watch, subset, pins)` on the snapshot's inputs; slates listed by `SlateSearch.List`.
- **Detail VM (F.1):** port of `detailView` (health, flags incl. stranded, cautions ◆, missing, not counted, rule 8a,
  untagged line, courses with `candText` phrases and ticks, Multi-campus box (a tag write beside the eye in
  `AccessWatchToggler`), the fold of quieter facts, Watching button). Check-mode variant for a course alone.
- **Grid (F.3):** per-entry looks set directly on `TileEntry` (faded, stranded, essential ●, can't fit ▲, caution ◆,
  in-slate ghost, pinned), built by a pure `GridAccessPicture` with the mock's hovers. While a watch is open the grid
  shows its sections only, unless Show other courses (then the usual filter result plus them). Legend bar VM: name,
  subset, pin pill, Step through slates / stepper, Mark all, Show other courses, ✕ Close. Pin / Unpin in the section
  right-click menu while a watch is open.
- **Check all courses (F.4):** `CheckAllCourses.Run` per semester, results a snapshot that goes out of date on any
  `AccessState.Changed`; before setup it opens the wizard first (editing) or shows the read-only comment; a problem
  line opens the course alone (check mode).
- **Drafts for Greg:** read-only comment "Access watches aren't set up for this database yet. Someone who can edit it
  needs to set them up before courses can be checked." (the mock's, with "access checks" → "access watches"); general
  cause "The latest changes mean …"; components cause "Changing BMEG 230's components" (round 8) and, for several
  courses, "Changing courses' components".
- **Not in F:** round 6d's day widths while a watch is open (ask Greg); seats; what-if lines (G); clickable section
  names inside messages (later, if wanted).
- **F-core built 2026-11-25, not committed** (Sonnet; Opus reviewed): `Notices.cs` (`AccessNotices`), `AccessPicture`,
  `Cautions`, `AccessWatchDetailViewModel`, `AccessLegendViewModel` (`ScheduleGridViewModel.AccessLegend`),
  `AccessCheckViewModel`, `GridAccessPicture` (`AccessTileLook` on `TileEntry.Access`), wording partials
  `AccessTextNotices/Detail/Picture/Check`; tab VM pages List/Detail/Check with notices; context-menu Pin
  (`HasPinItem`, `TogglePinCommand`); `AccessWatchToggler.SetMultiCampus`. 102 new tests; full suite 5038 passed,
  0 failed; both compile checks clean. Choices for Greg's eye: notices keyed by watch and semester; a watch open shows
  only its sections (no meetings, commitments, shared schedules) unless Show other courses; an Edit Course components
  change makes a notice too ("Changing X's components"); health phrases plain (no warn colour or hovers yet); list
  lines leave cautions out; Check's Open in Courses doesn't select the course. More drafts: "Adding X", "Deleting X",
  "Changing X's tags", "Changing X's course", the separate-labs footer, and three failure lines "… couldn't be saved /
  checked / changed. Your work is safe; try again." **Next: F-ui** (Opus; Greg closes `AccessTabView.axaml` and
  `ScheduleGridView.axaml` first): detail and check pages, notices box, legend bar, tile looks in
  `ScheduleGridView.axaml.cs`, Pin menu item.
- **F-ui built 2026-11-25, not committed** (Opus): `AccessTabView.axaml` has three pages (list with notices and
  clickable rows; detail; check) and Check all courses beside Add a watch; the legend bar sits in the grid's row 1
  above the error banner (`ScheduleGridView.axaml`); Pin / Unpin under Clear All Marks in the right-click menu; tile
  looks in `ScheduleGridView.axaml.cs` (`AccessOpacity`, `AccessFrame`, `NewAccessMark`: faded and stranded by
  opacity, the essential outline, the slate's ghost fill and outline, ▲ ◆ ● and pin icons after the label). New
  resources: `Access*` brushes in `AppColors`, `Access*` sizes in `AppLayout`, `AccessMarkCautionIcon` and
  `Chevron*Icon` in `Icons` (paths, since the WASM fonts lack ‹ › ▸ ▾). Not hand-checked yet. Not done: Escape to
  close the detail; a few labels in the view, not `AccessText` ("All watches" on the check page, "Unpin all", "Open").
- **Greg's first hand check (2026-11-25), both built:** (1) rows didn't look clickable → hover tint and a ▸ on each
  row (Open and ✕ are only on notices). (2) An open watch replaced the grid's sections privately while the filter bar
  still showed the user's filters, and hid all filtering. **Decided (Greg): opening a watch sets the real filter bar
  to its tag** (a course checked alone: Course), so the header says so and other filters and overlays combine as
  usual (`AccessWatchFilter`; `GridFilterViewModel.CaptureSelection` / `ApplySelection`). Opening remembers and
  replaces the user's filters; Close restores them only if the filters are still just what opening set (changed
  meanwhile = theirs, left alone); switching watches with untouched filters keeps the remembered ones. Show other
  courses is gone (remove the tag filter instead; other sections are drawn faded). The grid draws what the filters
  show, events and shared schedules included. Legend bar: quiet line when filters or the subject focus hide some of
  the watch's sections, DRAFT "2 of Cohort 1's sections are hidden by the filters." (+ " or the chosen Subjects").
  The Section View narrows too (it shares the filter). Full suite 5040 passed, 0 failed.
- **Greg, tile hover (2026-11-25), built:** a tile the Access marks or an open watch speak about is hovered with
  their lines alone, no time range (other tiles keep it); each line's watch name in bold when several watches speak
  (`**W:**`, `InlineFormatter`, `TileTooltip.Markup`); lines 6 px apart (`TileTooltipNoticeSpacing`).
- **Greg (2026-11-25), built:** every mention of a watch's name in the grid's hovers is bold (`AccessText.Bold`, in
  `ConflictTips` and `GridAccessPicture`; a course checked alone stays plain). A section of a course left out for a
  missing component (rules 10, 6d) was faded with the wrong hover ("no section type"); now DRAFT "MANU330 L0A isn't
  counted: MANU330's lecture sections aren't in **CHBE-Y2**." (`MissingComponentTip`). Full suite 5041 passed.
  Found by Greg the same day: with no full slate that case was drawn plainly, with no hover, because the no-slate
  branch returned first; the not-in-any-group check now runs before the slates. Full suite 5043 passed.
  Then (Greg): still no hover. Cause: tiles showed a tooltip only with more than one line (the time used to be line
  one), so a single Access line was dropped after the time was removed. Now `TileTooltip.IsShownOnTile`.
- **Greg (2026-11-25), built:** the hover repeated itself when the open watch's own line and its
  conflict-mark line said the same thing. The look's line is now left out on that day (`AccessTileLook.IsRepeatedBy`,
  `GridAccessMarks.RepeatedLooks`): stranded/Stranded mark on it, can't fit/no-full-slate mark, usable/harmless mark.
  Essential or only section with an Other mark keeps both. Left as is (Greg): two conflicting co-scheduled sections on
  one tile get mirror-image no-full-slate or harmless lines ("A conflicts with B…", "B conflicts with A…"). Full
  suite 5045 passed.
- **Greg, CHBE-Y3 on the UBC import (2026-11-25), built:** ▲ "can't fit" sat on every section of
  CHBE346 and CHBE352, lectures included, with no conflict in sight. Cause (diagnosed first): their only
  discussions (both T1A, Monday 14:00–16:00) clash, so there is no full slate, and the best partial drops either
  course, so both are "can't fit"; the grid then marked the whole course. The analysis was right, the picture misled.
  Greg chose "mark blocking sections": ▲ now goes only on a can't-fit course's sections in a time conflict with
  another component (`GridAccessPicture.BlockingSections`); the course's other sections are drawn plainly. A course
  with no such section (a clash of three or more at once) or a campus-rule cause keeps the ▲ on all its sections.
  Not addressed: nothing on the tiles says "either one" (dropping either course fixes it). Full suite 5045 passed.
  This rule is too broad too (see the next section): it marks any section of the course that clashes with anything.
- **F leftovers built and committed 2026-11-26, not hand-checked** (Opus; while Greg's trial verdict is pending):
  (1) Escape backs out one page as in the mock (`AccessTabViewModel.GoBack`/`EscapeCommand` on the tab's root; off on
  the list so Escape still reaches a flyout). The detail and Check pages take focus when shown
  (`FocusWhenShownBehavior`, why in its doc): the clicked row hides, and Avalonia moves focus out of hidden controls,
  so Escape would otherwise never reach the tab. Not done on purpose: Escape with focus on the grid doesn't close the
  watch (the legend's Close does); a main-window Escape would mean overloading `CloseFlyout`, which tours call too.
  (2) The view's last literal labels moved to `AccessText` ("+ Add a watch", Mark all conflicts and its hover, the
  notice's Open and Dismiss, Unpin, Unpin all, All watches, Previous/Next slate), in both `AccessTabView` and the
  legend bar. (3) Open in Courses selects the course (`CourseListViewModel.SelectCourse`; the grid scrolls to it when
  it appears, in `CourseListView.axaml.cs`); an inactive course hidden by Show only active selects nothing.
  Left: health-line styling (the mock's warn colour and hovers per phrase), held until step 2 settles the
  no-full-slate line. Built 2026-11-26: `HealthPhrase` (text, tip, warn; a string converts to a plain one) from
  `AccessText.HealthPhrases`, with the mock's tips (more conflicts, depends on, campus reasons, mix counts, can't fit);
  the detail draws `HealthPhraseItem`s in a WrapPanel (dotted underline + help cursor on tipped phrases, warn colour =
  `AccessMarkFragile` as no caution brush exists; " · " rides on the phrase before it). The list rows stay plain, as
  in the mock. "try moving" has no tip (not in the mock; the grid explains). Full suite 5061 passed, 0 failed; both compile checks and a full AXAML build clean.
  Styling round, Greg 2026-11-26 (checked in the app): health lines use `FontSizeAccessHealth` (12; row line now
  TextPrimary, wraps, no hover since it only repeated the line). Section names in the detail (health line, flags,
  course rows, expanded lines, facts) are links that select the section: `AccessText.LinkSections()` (thread-static
  scope, used only by the detail's Rebuild) makes `SectionLabel`/`CodeOf` emit `[label](section:id)`; hovers, the
  one-text `HealthLine` and pin chips go through `AccessText.Plain`. `InlineFormatter` draws a non-web link as a plain
  Run found by hit-testing (an inline box sat off the baseline and lost the host's colour) and sends its target to
  `InlineFormatter.LinkCommand` (bound to the detail's `SelectSectionCommand`). A "missing" health line in an open
  watch was a stale hot reload, not a bug.
  Second round (checked): no "Access · semester" title (Title removed); detail text at `FontSizeAccessText` 12 like
  the list (labels TextSecondary, values TextPrimary; quiet lines stay 11 faint); "All watches" and the watch's name
  at `FontSizeAccessHeading` 14, the name once in bold; the "Watching the tag" line dropped (`SourceText` only for a
  course checked alone).
  Third round (2026-11-26, Greg checked the panels): list heading "Access Watches"; Check all courses below the
  last row; the green eye at each row's left stops a watch (`AccessTabViewModel.UnwatchCommand`, tag stays) and the
  detail's Watching button is gone; Mark all conflicts also at the detail's foot, and with a watch open
  `GridAccessMarks.Build` adds only that watch's extra (Harmless/Plain) marks. The grid's legend banner is GONE
  (`AccessLegendViewModel` deleted): the stepper (‹ Slate i of N ›, selectable slate text, "mixes campuses"), the
  pin hint and the hidden-sections line live in the detail (`AccessWatchDetailViewModel.RebuildStepper`; hidden
  counts come from `AccessPicture.SetHiddenSections`, set by the grid). DECISION: stepping now starts by itself
  whenever `AccessPicture.Slates.Count > 1` (no Step through slates button, no Clear), so the grid always ghosts
  slate 1 and fades the rest when there are 2+ slates; four grid tests were updated for it. Greg may want the old
  "all usable shown until first chevron click" overview back: say so if he does. The "Sections Watched" title sits
  above the courses. `SelectableTextBlock` is not matched by `TextBlock.body`: set its size and colour directly.
  Unused leftovers: the `AccessLegend*` resources in AppColors/AppLayout (could be deleted).

</details>

<details>
<summary>No full slate: what to mark (fewest moves, adopted 2026-11-26)</summary>

**What Greg saw.** CIVL-Y3 on the UBC import (`UBC_Engineering_WinterTerm1_import_tagged.csv` in the UBC demo
folder): red marks and ▲ on Monday, Tuesday, Wednesday and Thursday. Moving CIVL303's Friday meeting to 11:30 cleared
them all except Thursday's. Greg: "highly misleading now, suggesting problems all over the place when there's really
only one."

**Cause.** CIVL303 T1A (Tue/Fri 12:30–13:30, its only discussion) clashes on Friday with CIVL315 101 (MWF 13:00–14:00,
its only lecture): no full slate. Best partial (course-level, `AccessReasons.Best`: tries every set of courses from
the largest down, asking `SlateSearch.ExistsForCourses`) covers 5 of 6, two alternatives, so both courses are
"can't fit". `ConflictMarks.For` then, with no full slate, marks EVERY clash touching a can't-fit course: NoFull when
ignoring that one clash brings a slate back (only Friday's), else NoSingleFix (Q22). So CIVL315's lab clashes with
CIVL311's labs and discussions, which students can get around, all got "Fixing only one of these conflicts isn't
enough", which is false here. The bug: Q22 marks fire per clash without asking whether some OTHER single clash already
fixes the watch. Thursday is a real separate problem: CIVL332 T1A (Thu 12:30–14:30, only discussion) strands CIVL315
L1M/L1N (Thu 14:00–16:00); with a full slate the Stranded rule marks it, rightly.

**Proposal (not agreed; Greg wants a strategy and UI conversation first).** Principle: mark only what's essential: the
conflicts in the SMALLEST fixes, where a fix is a set of clashes whose removal brings a full slate back.
- One problem: only single-clash fixes are marked (here Friday only). Cheap: `ConflictMarks` already runs that test.
- Two problems: no single fix, so test pairs; mark the clashes in every pair that works.
- Q22's CHEM/PSYCH/GEOG example gives the same two marks Greg agreed on 2026-11-10, so the principle includes Q22.
- Pruning: a clash in any fix must touch a can't-fit course (dropping that course would remove the clash), so pairs
  come only from the clashes `ConflictMarks` already considers; a couple of hundred tests for CIVL-Y3. Budget it, and
  time it with `AccessEngineMeasurementTests`.
- ▲ follows the marks (sections in marked clashes), replacing `GridAccessPicture.BlockingSections`'s rule.
- `SlateSearch` ignores one pair today (`Compatible`'s ignoreA/ignoreB); extending to two is small.
- Open: when no fix of size 1–2 is found within budget, no marks (recommended: the detail panel names the courses) or
  today's mark-everything? DRAFT wording for a two-clash fix whose clashes share no section: "CIVL303 T1A conflicts
  with CIVL315 101, so **CIVL-Y3** has no full slate. Fixing this alone isn't enough: CIVL332 T1A's conflict with
  CIVL320 101 must be fixed too." The same gap exists with a full slate: a stranded section freed only by removing two
  clashes gets no mark today.
- Also open from the CHBE-Y3 case: nothing on the tiles says "either course" when the best partial has alternatives.

**Greg's reframe (2026-11-25, replaces the proposal above as the direction to explore).** Schedulers adjust an
existing schedule; they need the least they can do about a problem, not every conflict. Think of slates as cliques
(sections adjacent when they don't conflict): with no N-clique, take an (N-1)-clique C and show the conflicts from
the candidates for the missing component to C, suggesting a move. In user terms: **the fewest sections to move**.
Counting moves, not conflicts: one section that conflicts with two others (Q22's CHEM 213 A) is ONE move. Moves
needed = components minus the most components that can be filled together (component level, not
`AccessReasons.Best`'s course level).

**Probe (2026-11-25, UBC, Greg's section-level tags in `C:\ProgramData\TermPoint\UBC\FAS-TT.db`, a copy):**
[probes/](probes/) holds the code (a test, moved out of the project) and its output. 43 watches, 11 with no full
slate. 9 need one move: mostly two options, the two ends of one conflict (one line, two ▲); ENVE-Y4 and MINE-Y4 one
section conflicting with two (one ▲, two lines); MANU-Y4 three ▲, three lines. Against today: CIVL-Y3 18 marks and
12 ▲ → 1 line and 2 ▲; ENVE-Y4 10 marks and 7 ▲ → 2 lines and 1 ▲. Two need two moves: GEOE-Y4 is two separate
one-move problems (CPEN481 × ELEC481, CIVL410 × MECH431); GEOE-Y3 is genuinely crowded (15 components, afternoon
labs, 31 different two-move fixes over 10 components: nothing to single out; today 59 marks, 19 ▲). Whole run under
half a second. Several breaks look like data quirks, not scheduling errors: CPEN481 and ELEC481 meet at the same
time (cross-listed); CHBE453/454's and MANU430's lectures sit inside their own studio or lab hours; MINE491 meets
8 h a week; EOSC323 L1E has no meetings (so always fits).

**Built for a trial (2026-11-25, Greg: "just try it", UBC as the test case; committed as a trial, Greg's verdict pending).** Read first:
`Services/Access/MoveSuggestions.cs` (the rules and why, in its doc comment), `SlateSearch.ExistsWithout` and
`FewestConflictsOf`. One move: one problem, every option across every way of leaving a component out; two moves that
split into two separate one-move problems: two problems; anything else: nothing marked. `ConflictMarkKind.Move`
replaces NoFull and NoSingleFix (Q22's rule is gone); the ▲ goes on the sections to move (the campus-reason case keeps
the old ▲ on every section of the courses that can't fit). Keep in place: right-click "Don't suggest moving this", a
session-only set in `AccessState` shared by every watch; keeping every one-move option falls through to two moves.
The new wording (`MoveTip`, `KeptInPlaceTip`, the two menu texts) was approved by Greg on 2026-11-26, with one change: the one-problem hover ends "Try moving X or Y." instead of "Moving X or Y brings one back." (unclear when, why, or whether there was a full slate before). Checked on the UBC copy:
same counts as the probe; marks for all 43 tags as watches about 16 ms. Settled 2026-11-26 (Greg): the Access tab line names the same suggestion ("try moving X or Y", "2 separate problems";
best partial when nothing is suggested; `HealthPhrases` takes the kept-in-place set); Mark all conflicts with no full
slate adds `ConflictMarkKind.Plain` marks, hover "X conflicts with Y." (no "get around" claim); spec rule 33 and Q22
rewritten; `MinimumVersionToWrite`: No (nothing saved).

**Help text:** a short user explanation was drafted in chat only (Greg asked for no separate doc; no verdict yet). The
help page in H must explain the ▲, the lines, the two-problem and nothing-marked cases, and "Don't suggest moving this".

</details>

<details>
<summary>Uniform findings and clarity (2026-11-27)</summary>

**Built (uncommitted at time of writing):**
- Sections outside an open watch are no longer faded: they are on screen because the filter bar shows them.
- Every watch reports stranded / depends on / cautions, full slate or not (Greg: problems appeared and disappeared
  as unrelated changes were made, and CIVL-Y3 said nothing about its stranded labs while ENVE-Y4 did). With no full
  slate they are judged against the most complete partial slates: the smallest sets of 1-2 components whose leaving
  out lets the rest fill (`SlateSearch.FewestSkipSets`, `Analysis.CountingSkipSets`). A component every such slate
  leaves out holds the sections to move: not called stranded. Notices are unchanged (only with a full slate).
- Stranded marks with no full slate: `SlateSearch.FreeingConflicts` (one search per stranded section, allowing one
  conflict) replaced one search per conflict, which took GEOE-Y3's marks from 2 ms to 25 ms; back to 18 ms for all
  43 UBC watches.
- No-full-slate wording approved by Greg ("Even with the suggested move, X couldn't be part of a slate for W: … which
  every slate would use."; flag, essential and only-section variants). Not yet: the conflict-mark hovers
  ("Because of this conflict …", "so they can't be part of any slate") still say "any slate" with no full slate.
- Outer list rows (`HealthLine`, brief) drop the self-fail sentence when a move is suggested; the detail keeps it.

**Clarity problem (Greg: "clarity clarity clarity").** Hover lines on GEOE-Y3 are three different kinds drawn alike:
1. True no matter what: X clashes with a section every slate must hold (CIVL311 L1B vs EOSC323 101, the only lecture).
2. True only if the suggested move lands somewhere clear: stranded by the overall pattern, judged against the partial
   slates that IGNORE EOSC331 101 (optimistic: a real move puts it at one time, which may strand more; the list is a floor).
3. What-ifs: "Because of this conflict …" = if this one conflict were removed, these could be used. Opportunities, not
   problems; and "conflicts with T1A, so they can't" is a false "so" when the section has other clashes too.
Also the move hover names only the direct clash ("EOSC331 101 conflicts with EOSC329 L1B …"), inviting "why not
EOSC329 L1A?" (answer: Monday and Friday afternoons are always taken). Direction discussed, not designed: problems
(▲ and kind 1) on the tiles; kind 2 stated with its condition; kind 3 off the tiles, ranked by what each frees.

**Narrative probe ([probes/](probes/), 2026-11-27).** Propagation with recorded reasons over the slates that count:
FORCED (one section left), CLASH (clashes with a forced section), FOOTPRINT (every combination of 1-3 components
clashes with a section; the common times shown). Result on UBC: 53 of 53 stranded sections and 14 of 14 move options
explained, every step checked sound by brute force, 0.17 s for all watches. Only GEOE-Y3 needs a multi-component
footprint ("every way of taking CIVL311 discussion, CIVL311 lab, EOSC350 lab (3 different times) fills Mon, Tue,
Wed 16:00-17:00"); the rest is FORCED/CLASH chains, longest 7 steps. UFV BIOL has no watches to test. Next: decide
the UI (kinds 1-3, where narratives go), then templates for Greg's wording.

**Clarity design (AGREED by Greg 2026-11-27: principle, W1–W3 approved wording as drafted, the "why" in the Access panel, what-ifs dropped with the ranked list on the backlog; that list became the ranked suggestions, see "User axioms" below).**

*Finding that simplifies it:* kind 2 mostly isn't. A stranded section with no full slate is judged against slates
that leave out the component to move. Every slate the move could bring, minus that component, is one of those, so
the section stays stranded whichever suggested move is made and wherever it lands. Its narrative never mentions the
moved section (FORCED, CLASH, FOOTPRINT are facts about the other sections). So "stranded" is a fact now and after
the move; the list is a floor (where the moved section lands may strand more). The only conditional statement left
on the tiles is the suggestion itself, "Try moving X" (it needs a clear time). Harmless ("students can get around
it") is the one claim that would be conditional, and with no full slate it is already the plain "X conflicts with Y."

*Principle:* the tiles carry two voices only. **Problems** (facts, ▲ and red lines) and **the one suggestion**
(Try moving). What-ifs ("if this conflict were removed …") leave the tiles.

*Marks follow the reasons, not the what-ifs.* Today a Stranded mark is a conflict whose removal frees the section
(a what-if; none when two conflicts each suffice, and a false "so" when the section has other clashes). Instead each
stranded section's line goes to the section in its narrative's last step (CLASH); a FOOTPRINT section gets no line,
its hover says why. Other marks (frees someone else) go. `FreeingConflicts` would be replaced by the narrative.

*Where the narratives go (recommended):* the hover gives the last step only, with a qualifier saying why the other
section can't be avoided. The whole chain shows in the Access panel's detail for the selected section (clicking a
tile selects it), as a short numbered "Why" list. Alternative: a longer hover (GEOE-Y3's longest is 4 lines merged).

*Wording (approved as drafted, Greg 2026-11-27):*
- W1 stranded, tile and line, full slate or not (replaces "can't be part of any slate" and "Even with the suggested
  move …"): "Students in **CIVL-Y3** can't take CIVL315 L1M: it conflicts with CIVL332 T1A, CIVL332's only
  discussion." Chain variant: "… it conflicts with EOSC321 L1C, the only EOSC321 lab they can take." Footprint
  variant: "Students in **GEOE-Y3** can't take EOSC329 L1A: whichever CIVL311 discussion, CIVL311 lab and EOSC350 lab
  they take, Mon, Tue and Wed 16:00–17:00 are taken." Campus variant unchanged.
- W2 move (adds the qualifier, answers "why not EOSC329 L1A?"): "EOSC331 101 conflicts with EOSC329 L1B and L1C, the
  only EOSC329 labs students can take, so **GEOE-Y3** has no full slate. Try moving EOSC331 101." CIVL-Y3:
  "CIVL303 T1A conflicts with CIVL315 101, CIVL315's only lecture, so **CIVL-Y3** has no full slate. Try moving
  CIVL303 T1A or CIVL315 101."
- W3 the "Why" list for EOSC323 L1B (GEOE-Y3): 1. EOSC323 101 is EOSC323's only lecture, so students can't take
  CIVL311 L1A or L1B, which conflict with it. 2. Whichever CIVL311 discussion, CIVL311 lab and EOSC350 lab they take,
  Mon, Tue and Wed 16:00–17:00 are taken. That rules out EOSC321 L1A, EOSC323 L1A and L1D, EOSC329 L1A, EOSC330 L1A
  and EOSC331 L1A. 3. That leaves EOSC331 L1B as the only EOSC331 lab, which rules out EOSC321 L1B, EOSC323 L1C and
  EOSC329 L1D. 4. That leaves EOSC321 L1C as the only EOSC321 lab, which rules out EOSC323 L1B.

*Also approved for the build (Greg 2026-11-27):* merged line "Students in **CIVL-Y3** can't take CIVL315 L1M or
L1N: they conflict with CIVL332 T1A, CIVL332's only discussion."; plural qualifier "CPEN223's only labs" / "the only
CPEN223 labs they can take"; Why lines "That leaves CPEN223 L1A and L1B as the only CPEN223 labs, and both
conflict with …" and "CPEN223 L1A and L1B are CPEN223's only labs, and both conflict with …"; no common time
"whichever A and B they take, one of them conflicts with it."; the detail's stranded flag always "No student taking
all of W can use it." (the "Even with the suggested move … could" form goes). The Why list shows under the selected
section's stranded flag, only when its chain has 2+ steps. Stranded reasons use one propagation over the union of the
counting skip sets (sound for every suggested move); move reasons use the option's own skip set.

*Built (2026-11-27, committed by that day's /handoff; Greg's eye check pending):* `Services/Access/StrandedReasons.cs` (the engine, lazy
`Analysis.Reasons`), `ViewModels/Access/AccessTextReasons.cs` (the wording), marks from reasons in `ConflictMarks`
(Other kind, `FreedSectionIds`, `SlateSearch.FreeingConflicts` removed), `MoveOption.Reason`, Why list under the
selected stranded flag (`AccessFlagViewModel.WhyLines`/`IsWhyShown`, `AccessTabView.axaml`). Narrative lists name
one course's sections with "and" ("EOSC329 L1B and L1C", `NamesAnd`); `ByCourse` keeps its commas for older
approved text. Stranded mark lines aren't led by "**W**: " (the sentence names the watch). UBC copy: 52 of 53
stranded explained (46 clash, 6 footprint); MANU430 L0A in MANU-Y4 isn't (its group is left out by only some
counting slates, so the union run can't reach it) and keeps the old wording; 14 of 14 move options; ~200 ms for all
watches. Both compile checks clean; full suite passed after updating tests (5240 pass). Output of every GEOE-Y3 and
CIVL-Y3 hover: side-session notes folder, clarity-build-output.txt. Not yet approved: a course checked alone says
"Students taking CIVL315 can't take …".

*Move Why list (2026-11-27, Greg: the EOSC331 101 hover begs "why not EOSC329's other labs?"):* selecting a
section to move shows, under the health line, the steps that took the partner group's other sections away, then
"That leaves EOSC329 L1B and L1C, and EOSC331 101 conflicts with both." ("it" for one; "all of them" for 3+, not
seen by Greg). Tile hovers end "Click it to see why." when the section has a Why list (stranded or move), once per
tile. Approved wording. `MoveReason.Chain`, `AccessText.MoveWhyLines`, `ClickForWhyText`, `AccessTileLook.HasWhy`.

*"Show sections with the same tags" (2026-11-27, Greg; approved wording, also "This section has no tags."):* in the
grid's section menu, adds the section's tags to the Tags filter, keeping those ticked, and switches the filter to "any".
Story: CIVL-Y3 open, CIVL311 L1A glows for GEOE-Y3; one click brings GEOE-Y3's sections in. No marks change was needed:
the grid already builds every watch's marks and draws them where both sections are shown. Adding a tag counts as the
user changing the filters (closing the watch leaves them). Section list has no menu yet (not done). Not saved:
`MinimumVersionToWrite` No. `GridFilterViewModel.ShowSectionsWithTags`, `SectionContextMenuViewModel.ShowSameTags`.

*Decided (before the build):* all of the above. To build: narrative engine in `Services/Access` (from the probe), marks from reasons
(Other kind and `FreeingConflicts` go), W1/W2 in `AccessText*`, the Why list in the Access panel (`.axaml`: warn
Greg first). `MinimumVersionToWrite`: No (nothing saved).

</details>

<details>
<summary>User axioms, suggestions, tiles and lines (2026-11-27; built, not committed)</summary>

**What Greg saw.** CIVL-Y3 and GEOE-Y3 in the filter. He moved EOSC323 101 (Mon/Wed 14:00) to Mon/Wed 12:00, where it
clashes with nothing. New red lines appeared (CIVL311 labs and discussions, EOSC329 L1A, EOSC330 L1A …). Greg: "I moved
a section to a block which conflicts with literally nothing else, all of a sudden there are conflicts? That just won't
work, psychologically."

**Probe** ([probes/move-eosc323-ubc-2026-11-27.txt](probes/move-eosc323-ubc-2026-11-27.txt), a copy of the UBC DB):
GEOE-Y3's stranded sections fell from 13 to 2, as they should. The new lines are all Move marks: freeing CIVL311's labs
made 8 different single moves able to fix GEOE-Y3 (EOSC330 L1A–D, EOSC331 101, EOSC350 L1A/B) where before only
EOSC331 101 could, and every option's conflicts are drawn in red. More ways to fix it drew as more problems.

**Greg's user axioms (2026-11-27; these lead, A1-A4 below are the engine's reading of them).** The user may be
scheduling interlocking programs (UBC) or one department with a loose tag ("4th year": keep its courses apart as far
as possible, though no student takes them all); the simple case must stay simple.
1. The fewer conflicts the better, though zero may not be achievable.
2. Conflicts are fine where there are paths through them (slates, sub-slates). The real point is seats; with no
   enrolment data, the proxy is few stranded sections.
3. Avoid stranded sections; but a section stranded for one watch may be usable for another watch that includes it.
4. No surprises: a careless move may generate new conflicts, but a move must not uncover conflicts that were there
   and not shown.
5. The necessary information is surfaced at all times.
6. The fewer sections to move to solve a problem, the better.
7. Show me a move or two that would improve access greatly.
8. Don't overwhelm me; with many issues, summarize.
9. On request, a full explanation in English of why something doesn't work.

Reading (Claude, for discussion): (4) is monotonicity: every new mark after a move traces to a conflict the moved
section now has. (3) a section's seats are wasted only when it is stranded for every watch covering it (dim only
then?). (7) applies with a full slate too: "moving EOSC323 101 to a time clear of GEOE-Y3 frees N stranded sections"
(12 of GEOE-Y3's 13 trace to EOSC323 101; Greg's move freed 11), ranked in the panel, never on the grid. (8)
summaries come from the reasons' roots. A loose tag may need "students take some of these" (pairs of courses that
can't be taken together) rather than full slates. Open tension: (4) at the moment a watch gains a full slate.

**Suggested moves and summaries (axioms 7, 8; DRAFT 2026-11-27, awaiting Greg).** Probe:
[probes/suggest-ubc-2026-11-27.txt](probes/suggest-ubc-2026-11-27.txt) (code beside it). For every watch, each section
moved to a time clear of everything (simulated by no meetings): does it fix the watch, how many stranded does it free,
does it newly strand anything; plus the roots of the stranded sections' reasons. 740 analyses, 1.1 s for all watches
(one open watch: about 60-100 analyses). Findings:
- Roots summarize well: GEOE-Y3 12 of 13 stranded trace to EOSC323 101; MECH-Y2 10 of 10 to MECH220 101 (moving it
  frees 9, 4 -> 112 slates); ELEC-Y3, CPEN-Y3, ENVE-Y4 all-of-them to one section.
- The best non-fixing move is usually the root, but not always: GEOE-Y3's EOSC350 L1A (a lab in the Mon-Wed 16:00
  pattern) frees 12, EOSC323 101 frees 11.
- Axiom 4's tension is real and comes from equal-looking fixes: BMEG-Y2 "try moving CPEN221B B_T1A or CPEN223 101";
  T1A fixes it but 5 -> 11 stranded and 4 slates; CPEN223 101 fixes it with 5 stranded and 68 slates. Today both are
  offered as equals, so picking T1A surprises. MANU-Y4's L0A likewise. With no full slate, today's stranded list is
  the union over fixes, so it hides what a particular fix leaves.
- The "try moving" list grows huge after a helpful move (GEOE-Y3 after moving EOSC350 L1A: 24 sections named).
Proposed: one ranked Suggestions list in the watch panel, at most two shown: fixes first (6), then stranded freed,
then slates gained; each states its effect, including on other watches it touches (3). It replaces the Access line's
"try moving A, B or C" and the move ▲ and lines on the grid (A4; section names are links, so a click shows it).
With no full slate, stranded is judged against the top suggestion's fix, so following it never uncovers anything,
and choosing another fix was warned about. The summary: "13 sections stranded, 12 of them trace back to EOSC323 101".
Open: name an actual clear time (same days, legal starts, clear of every watch it's in) or just "a time clear of W";
pairs of moves (greedy) now or later; whether anything of the suggestion stays on the grid.
**Decided (Greg, 2026-11-27):** try it; at most two shown (can add later); never name a time (instructors and much
else bear on it); one-move suggestions only; nothing of a suggestion on the grid; keep Mark all conflicts working
throughout. Build notes: fix suggestions are ranked from per-skip-set outcomes in the engine (a fix to a free time is
the partial slates skipping its group); improvement candidates can be pruned to the sections in the stranded
sections' reason chains (a section outside a proof can't break it); red Move marks only where every fix clears the
conflict (options within one pair), hover without "Try moving".

**Tiles show what is, lines show what you could do (ADOPTED as the direction, Greg 2026-11-27: "I'd like to try
this").** Replaces the "red only where every fix must touch it" rule and the problem/opportunity split (Greg: every
red line is an opportunity too, so why divide there?). Tiles: facts, always shown, never uncovered by a move that
adds flexibility (faded = stranded for this watch, ◆ depends on). Lines: the two best single moves, the same two as
the panel's suggestions, ranked: brings back a full slate, then sections freed, then slates gained; each line's
hover gives its gain. A line appearing after the user makes room means a new or better way (good news, not axiom 4's
surprise). Explanations on demand: the faded tile's hover, the Why list on selection (maybe its reason lines drawn
while selected). Mark all conflicts: every conflict as a plain line. One line colour (red, people already read it as
"look here"). Not yet: line counts on the UBC copy.
**Wording approved (Greg, 2026-11-27, all as drafted):** line hovers: "EOSC331 101 conflicts with EOSC329 L1B and
L1C, the only EOSC329 labs students can take. Moving EOSC331 101 to a free time gives **GEOE-Y3** a full slate (24
slates, 13 sections stranded)." / pair: "CIVL303 T1A conflicts with CIVL315 101. Moving either to a free time gives
**CIVL-Y3** a full slate (214 slates, 2 sections stranded)." / frees: "EOSC323 101 conflicts with CIVL311 L1A and L1B.
Moving EOSC323 101 to a free time frees 11 stranded sections in **GEOE-Y3**." plus "(4 → 112 slates)" with a full
slate (dropped when a count is capped) / other watch: "It also frees 2 in **CIVL-Y3**." or "It also gives **CIVL-Y3**
a full slate." Panel: heading "Moves that would help:"; "Move CIVL303 T1A or CIVL315 101 to a free time: **CIVL-Y3**
gets a full slate (214 slates, 2 sections stranded)." (no stranded: "(68 slates)"); "Move MECH220 101 to a free time:
frees 9 stranded sections (4 → 112 slates)."; "free time" hover: "A time when it conflicts with no other section of
the watches it's in. Instructors, rooms and other courses aren't checked." Health line: "13 sections stranded, 12 of
them trace back to EOSC323 101" (one root covering at least half and at least 2). Outer list: "No full slate · try
moving CPEN223 101" (top suggestion only). Lines drawn for a "frees" move: the moved section's conflicts that appear
in the freed sections' reason chains.
**Built (2026-11-27, uncommitted; full suite 5293 passed, 0 failed; the panel's list added to `AccessTabView.axaml`
under the health line, full build clean, not yet seen in the app; Greg's eye check pending).** Read first:
`Services/Access/MoveRanking.cs` (rules, ranking, axiom 4 and pruning in its doc). Pieces: `SlateSearch.WithFree`
(a move to a free time = the section's time conflicts set aside, campus rule kept; replaces the probe's "no meetings",
which also dropped the campus rule); `AccessAnalyzer` ranks the one-move fixes (`MoveRanking.RankFixes`, exact
outcome per option) and judges the roles against the top fix's group (`CountingSkipSets`); `Analysis.Suggestions`
(lazy; also `KeptInPlace`, so the analysis is made with the kept set: `AccessState` passes a copy, `AccessPicture`
reuses the snapshot's analysis when nothing is unticked or pinned); `ConflictMarks` kinds are now Suggestion /
Harmless / Plain (Move and Stranded marks gone; Harmless only when neither end is stranded); no ▲ on sections to move
(campus and pin ▲ stay); `StrandedReasons.MainRoot` for the health line's "N of them trace back to X";
`MoveReasonFor` falls back to the option's own group (a lower-ranked fix); `SemesterAccess.EffectsElsewhere` for "It
also frees 2 in W"; panel `AccessWatchDetailViewModel.Suggestions`. Wording in `AccessTextPicture` (`SuggestionTip`,
`SuggestionLine`, `TryMovingText`, `MovesHeadingText`, `FreeTimeTip`). Tests: `AccessMoveRankingTests`,
`AccessSuggestionTextTests` plus the old ones adapted (Sonnet; reviewed).
Choices made while building, for Greg's eye: a frees move with no full slate is judged with the top fix assumed
(the stranded shown are the top fix's); either end of one conflict merges only when the outcome is identical (same
slates, same stranded sections), else both show, ranked (BMEG-Y2, and the frees pairs ENVE-Y4, CPEN-Y3, MECH-Y2,
whose second suggestion is the other end of the first's line); frees ties go to a move with a line, then the root
(GEOE-Y3: EOSC323 101, not one of CIVL311's six discussions); two separate problems keep today's hover, one panel
line each (DRAFT "Move X or Y to a free time: fixes one of 2 separate problems keeping W from a full slate."); the
detail's health line no longer says "try moving" (the list below says it), the outer row does; "Don't suggest moving
this" now also shows on full-slate watches with stranded sections; a fix's line goes to its reason's sections
(the hover names them), so a section clashing with two forced sections draws one line (single-section watches, which
have no narrative, draw both).
UBC check ([probes/ranking-ubc-2026-11-27.txt](probes/ranking-ubc-2026-11-27.txt), code beside it): GEOE-Y3 24
slates / 13 stranded then EOSC323 101 frees 10 (approved example said 11, from the probe's shifting basis); CIVL-Y3
the pair (214, 2); BMEG-Y2 CPEN223 101 (68, 5) above T1A (4, 11); MECH-Y2 4 → 112. After Greg's EOSC323 101 move:
3 lines (was a flood), 13 → 3 stranded, the top fix now 100 slates. Every watch, analysis and marks: 126 ms.
Not done: the What's new entry still says watches "mark only conflicts that cost students something: a section no
one … can use, or no way to take every course", no longer what the lines are (Greg to reword); help text in H.
**Stepper off by default (done 2026-11-27):** stepping through slates waits for a "Step through slates" box (approved
wording, round 3) in the watch panel, shown with 2+ slates; it faded sections by itself, which clashed with fading
meaning stranded. `AccessPicture.SetStepping`/`HasSlatesToStep`.

**Superseded (kept for the reasoning): the engine's first reading.** A1 More flexibility (a change that only removes conflicts) never adds a mark. A2 Red is a fact
about now, never a what-if. A3 No arbitrary choices: a mark never depends on which of several equal reasons or
options the engine picked. A4 A suggestion is not a problem: it never draws as a conflict.

**What breaks them today.** Move marks draw every option (A1, A4). Stranded lines go to the FIRST reason found (A3; a
move that removes it uncovers the next, A1). The basis switches when the number of moves needed changes (fewest skip
sets, or a full slate appears), so stranded can grow (A1).

**Superseded by tiles and lines (Greg: why divide problems from opportunities there?).** Red conflict = every fix clears it (intersection over the fewest-move fixes; monotone, since more
flexibility only adds fixes). ▲ = a section every fix moves. Stranded lines = every conflict with a section all
counting slates use (not the first reason). Options themselves live in the Access panel's suggestion line, not on the
grid. CIVL-Y3: one red line T1A × 101, no ▲. GEOE-Y3 before: EOSC331 101's conflicts red, ▲ on it; after Greg's move:
nothing red from the move, the panel says one move of any of 8 sections fixes it. Known limit: when the watch gains a
full slate (or needs fewer moves) the basis changes and newly judgeable stranded sections can appear; to discuss.

</details>

<details>
<summary>Code health (assessment and cleanup, 2026-11-28)</summary>

Greg asked whether the Access code had become a patchwork after many rounds. Assessment: the layering holds (pure
static engine, one stateful `AccessState`, all wording in `AccessText`) and the core (grouping, slate search,
counting, roles) has been stable since piece C. The "why" and "what to do" layer had sediment: older approaches left
beside their replacements.

**Done (no behaviour change):** `MoveSuggestions` renamed `FewestMoves` and made internal (only `MoveRanking` and the
analyzer use it; its tests-only `For` and the never-read `MoveOption.Reason` removed); `Analysis.Moves` is
`FewestMoves`; the one-problem `MoveTip` became `SeparateProblemTip` (the only form still shown); deleted the unused
`AccessText.ClashTip` (its test now pins `Qualifier` directly), `SlateSearch.GroupCount`, and the Check page's
"Set up" button with its command and wording (unreachable since round 9: an editor gets the wizard, a reader the
quiet line); two hard-coded failure lines moved into `AccessText` (`CheckFailedText`, `MultiCampusNotSavedText`,
DRAFT); "today's wording" in comments now names the older path. `CountingSkipSets` kept its name: "the slates that
count" is the vocabulary used consistently across the engine; only which slates count changed.

**Left for after the next round of work (it may reshape them):**
1. Two explanations of a stranded section: the older `Analysis.StrandedReasonFor` / `AccessText.StrandedWhy` and the
   narrative `StrandedReasons` (the grid falls back to the older one for the few sections the narrative can't explain,
   e.g. MANU430 L0A). Retire one, or make the fallback explicit.
2. Best partial (`AccessReasons.Best`, its bounded search, `CantFitText`) now serves only the health phrase when
   nothing is suggested and the campus-rule ▲.
3. `AccessWatchDetailViewModel` (~800 lines: health, flags, Why lists, suggestions, stepper, courses, semester switch)
   wants splitting into child view models.
4. `Analysis` mixes results with engine working data (`FewestMoves`, `FixRanking`, `Search`, `Cap`).
5. Small: `IsRepeatedBy`/`RepeatedLooks` now serve one case (harmless line vs usable hover); the unused `AccessLegend*`
   resources in `AppColors.axaml`/`AppLayout.axaml`; `SchedulingEnvironmentListView.axaml` hard-codes "Stop counting
   it" instead of binding `AccessText.StopCountingButton` (both need Greg to close those files in VS).

</details>

**Piece G narrowed to the drag line (Greg, 2026-11-29).** The editor pointer went to the backlog; the drag line (round
7b: "Access: …" lines in a bar floating over the grid while a meeting is held over a spot; no Open) is G now.

**Drag what-if measured (2026-11-29, `AccessDragWhatIfMeasurementTests`, the UBC copy `UBC\FAS-TT.db` via
`TERMPOINT_ACCESS_MEASURE_DB`).** One what-if = move the meeting, lay the section over the saved ones as a proposal,
analyse the watches covering it, compare. Every meeting of every watched section, every weekday, half-hour starts:
- 9 watched tags: 18,918 spots, median 0.64 ms, p90 1.7, p99 6.3, max 139 ms; 36% of spots would show a line.
- All 43 tags as watches (`TERMPOINT_ACCESS_ALL_TAGS=1`): 56,461 spots, median 0.49, p90 2.0, p99 7.4, max 157 ms.
- The slow spots repeat for the same few sections (mostly lecture 101s in one watch each): real search cost, not GC.
- So: nearly always inside a frame, but about 1 spot in 100 would stutter the drag if run on the UI thread.

**Drag line built (2026-11-29, Greg chose "in the background").** Read first: `AccessNotices.WhatIf` (Notices.cs:
analyse only the watches covering the moved section on the proposal, compare with the saved analyses),
`AccessText.WhatIfLines`/`WhatIfLine` (AccessTextNotices.cs, round 7's approved clauses), the drag-line block in
`ScheduleGridViewModel` (`UpdateDragAccess`, `RunDragAccessAsync`: thread pool, newest spot wins, cancel on a new
spot or drag end), and in `ScheduleGridView.axaml.cs` the box (`UpdateDragAccessBox`, `PlaceDragAccessBox`) under
the drag's time label. Greg moved it there from 7b's bar over the top of the grid (2026-11-29: "float near the mouse").
Tests: `AccessDragWhatIfTests`.
- Thread safety: the saved snapshot is only read; `Analysis` fields are init-only, its lazies use
  `LazyInitializer`, and `StrandedReasons`' one mutable cache is locked. In WASM (no threads) `Task.Run` runs on the
  main thread later: the same cost as before, no worse.
- The drop is unchanged: it saves and the save makes the notices.
- In the app (2026-11-30) Greg found it silent on a watch with no full slate (see the next section); not yet seen
  showing a line.

**Reporting rework discussion (2026-11-30; nothing decided or built).** Greg, picturing a user's first import of last
year's schedule (which "sort of worked"): most of what the Access tab says is negative, chiefly stranded sections; on a
busy schedule that becomes overwhelming noise, and users would flounder or rebel. Negative detail should stay
available on demand (like Show all conflicts); suggested moves should come forward. He wants "yet another rework":
hear it before building anything.
- Stranded in one watch may not matter. Two separate questions: does the watch still have enough choices; and is the
  section any use to watch students at all (stranded in every watch that has it)?
- A measure instead of a list. Seat ceiling: per component, add up the capacities of the sections the watch can use;
  take the smallest. It is an upper bound (sections pair up through their times; the exact figure needs a packing
  calculation), so a low figure is always right and a high one can flatter; users can check it by hand. The widest
  single slate (its smallest section) is a floor. An optional cohort size per watch was floated; shelved until
  capacities exist.
- Capacity data: UBC publishes none; the UFV BIOL copy has none on any of its 336 sections, 80 courses or 4 rooms
  (a section's capacity is filled from its course or the default setting only when it is created). So seats would
  show nothing today; a share of sections ("can use 3 of 5 CHEM 213 labs") needs no data.
- Greg: temper good news with sharing, e.g. "uses 3 of 5 CHEM 213 labs, which share students with GEOG Y2". Shared
  should mean sections both watches can use.
- Claude proposed staying silent unless the watch's weakest component moves. Greg disagreed: a move that takes 1 of 2
  labs is significant even when tutorials are weaker.
- Greg: report change in words, not numbers ("80% of labs"); his message was cut off at that point.
- Claude considered a baseline (accept the imported state, warn only about new faults) and did not pursue it: a
  positive headline makes it unneeded, and it would mean saving something new.
- Watches with no full slate are silent: `AccessNotices.WorstChange` checks only Left and Restored when there is no
  full slate before (stranded and essential are undefined then), so drags and saves on such a watch say nothing. Greg
  hit this in the app. `Analysis.BestPartial` (`Covers` of `Of`, `CantFit`, `Complete`) is already computed then and
  could be compared, only when both are `Complete`. DRAFT wording: "Access: fewer (more) of W's courses would fit
  together."; notice: "Moving X means fewer of W's courses fit together. Open W for more detail."

**Reporting rework: Greg's outline (2026-11-30; direction agreed, design revision not yet written).** Where we erred:
treating each watch as something to optimise on its own (click in, work its problems), while most edits affect other
watches whose summaries sit out of sight. The work is across the watches that are on (e.g. all 2nd-year watches,
then 3rd-year), and what matters is change (better/worse), not the overall state. Mostly presentation; the analysis
classes stay.
- **Panel:** every watch's summary always shown (summary content unchanged for now); clicking a watch expands it in
  place, others stay visible; several can be expanded (scroll); stable order; no watch groups. Expanded content as now.
- **Change since last save:** at the top of each changed watch, one line in one "changed" colour (bright blue, from
  AppColors), e.g. "CHEM-Y2: Added access to CHEM 213 L1A, TU3. Lost access to TU1." Net change since the last save
  (a later edit undoing a loss removes it); follows undo; cleared on save; updated as each edit completes. Big changes
  get a summary line that expands. Access = a section stops or starts being stranded, plus full slate gained/lost,
  courses leaving, campus mixing. No full slate: movement towards or away from a slate.
- **Starting point:** the database as opened, saved, refreshed (reader) or taken over. Other edits that change results
  (ticks, a watch's filter, course components) reset that watch's starting point.
- **Save notices go entirely.**
- **Live, while editing:** the drag box shows the drag's own full change per affected watch (including the meeting
  leaving its old place), not the accumulated one; trimming decided later. The section editor before Apply shows the
  same at the bottom of the card, driven by day/time, tags and section type.
- **Grid:** keep the remaining suggestion lines; they still follow the one watch clicked into for Schedule View
  (expanded in the panel ≠ selected for the grid).
- **Other watches (Greg chose, 2026-11-30):** the expanded watch gets a line naming the watches it shares sections
  with, each a link that opens that watch, e.g. "Shares 6 sections with CPEN-Y3, 2 with ELEC-Y2" (DRAFT wording).
  Shared = sections both watches can use (Greg, earlier the same day). Rejected for now: hovering a panel row to light up
  its sections on the grid; tile hovers naming every watch; markers on tiles.
- **Revision written and approved (Greg, 2026-11-30, wording included):**
  [designs/1.2.5/access-reporting-by-change.md](../../../designs/1.2.5/access-reporting-by-change.md). Changes from the
  outline: a "Show on grid" eye picks the grid's watch; the shares line names watches without counts and sits on every
  row; the card's lines go above Apply. Next: build it (Opus plans, Sonnet codes; `AccessTabView.axaml` and the card's
  view need Greg to close them in VS).

**Reporting by change: build, part 1 (2026-11-30; engine, session state, view models; no AXAML yet).**
- Engine: `Services/Access/AccessChanges.cs` (`WatchChange`, `AccessChanges.Compare` per watch and per semester,
  `WhatIf`). `Notices.cs`, `AccessTextNotices.cs` and the notice tests are gone; `CompactSections` moved to
  `AccessTextChanges.cs` (`ChangeLine`, `WhatIfLines`, collapse past 4 named sections).
- Choices made while building (check with Greg if they matter): lost access also lists a deleted section that a slate
  could use; "no longer all use X" only when X is now usable but not essential (not when it became its component's
  only section); "closer/further" compares the count of courses that can't fit; sections row puts Added before Lost
  (as the revision's collapsed example). The "would" forms beyond "would add access to" are derived, not approved.
- Session state (`AccessState`): starting point per semester and watch; `ChangesSinceStart(semesterId)`. Restarts:
  first results (open/switch/takeover build new services), `ISaveSignals.SaveCompleted` (now registered in DI from
  `App.Checkout`; restarts from the results in hand when not stale), `ISectionChangeLog.Reset` then the next section
  reload (refresh, demotion), a semester newly loaded, a watch newly watched or with its Multi-campus box changed, and
  `InvalidateAfterComponentsChange` for watches of those courses (empty list: all). Results stay lazy: the starting
  point is the first results computed, which the grid and the tab ask for on every `Changed` (tests read `Current`
  after each reload for that reason).
- Not covered: "ticking or unticking a course" resets nothing, because the change lines compare whole watches (ticks
  live in `AccessPicture`). An edit made while a save runs counts as saved.
- View models: each `AccessWatchRowViewModel` has `Changes` (`AccessChangeLineViewModel`: text, ▸ list); the tab's
  notices are gone; the drag box shows "W: would ..." lines for every changed watch (plain text: the bold name needs
  `ScheduleGridView.axaml`). The list still sorts attention first, which moves rows as edits change health; the
  revision says "the same order as now", the outline said "stable order": ask Greg.
**Reporting by change: build, part 2 (2026-11-30; the panel, eye, shares, drag box, card).**
- List: rows are kept by tag and updated in place (`AccessWatchRowViewModel.Update`), so an expanded detail survives
  edits. Clicking a row expands it; several can be open. The detail markup moved to `Views/AccessWatchDetailView.axaml`
  (styles come from `AccessTabView`, which reach descendants); the course-alone page uses it too.
- Grid eye ("Show on grid", `EyeIcon` at the row's right; the green unwatch eye stays at the left: ask Greg). The
  registered `AccessPicture` is the grid's watch; its expanded row shows the registered detail (ticks, pins, stepping
  act on the grid). Other expanded rows get a private picture and detail (`showsOnGrid: false`: no stepper), disposed
  when the row collapses or goes, or when its watch goes onto the grid (ticks and pins of a private picture are not
  carried over). Opening a watch no longer shows a detail page; only a course checked alone does.
- Shares line: other watches of the row's semester with overlapping `AccessChanges.UsableSectionIds` (usable with a
  full slate; every group section without one, since nothing has a role then). Names are links that expand and scroll
  (`ScrollIntoViewBehavior`). Brushes: `AccessChanged`, `AccessGridEyeOn`; the notice brushes became `AccessDragBox*`.
- Drag box: `WhatIfLine(Watch, Text)`, name in bold. Card: `SectionEditViewModel.CheckAccess` (set by
  `SectionListViewModel`, like `CheckConflicts`), newest wins and cancels; refreshed on meetings, course, section type,
  campus and tags; nothing while course or meetings are invalid. The card's Apply is at its top, so "above Apply" puts
  "If applied:" at the very top of the card: check with Greg.
- Not checked in the app yet (Greg's step).

**Greg's first look (2026-11-30/12-01).** Rows sort by name only (a watch that gained a slate jumped down the list).
Hovers are off on the grid while a meeting is lifted (`ScheduleGridView.SetTileHoversEnabled`; they covered the drag
box). A cancelled what-if returns null rather than throwing (VS broke on it under Just My Code). A light rule
(`GridRuleLine`) and 7px separate watches.

**Conflict switch per watch (Greg, 2026-12-01).** The one Mark all conflicts box (list foot and detail foot) is gone;
each row has a switch (two arrows meeting, red on, faint off) under its "Show on grid" eye. On marks all that watch's
conflicts whether or not it is on the grid; the old rule "a watch on the grid hides the others' extra marks" went.
Per computer: `AppSettings.MarkAllConflictsWatchIds` (the box never shipped, so nothing migrates); no database write.
A switch never restarts the change lines. A course checked alone has no switch (Greg approved the plan without one).
Hover and What's new wording approved the same day.

**What's new draft for the change lines (Opus, 2026-12-01; awaiting Greg).** Answers the two open questions
("new wording around the change lines" and "the lines are now the best moves: reword?"). Today's access bullet
predates both the change lines and the suggested-move lines. Draft, replacing that one bullet with two (the save
bullet, `HistoryText.WhatsNew`, unchanged):
- "Access watches show what your edits did: since your last save, each watch says in blue which sections students
  gained or lost, and while you drag a meeting a box by the pointer says the same before you drop it."
- "Watches now mark only the conflicts that cost students something, and suggest the moves that help most. To see
  every conflict of a watch, turn on its conflict switch (→←) in the Access tab."
Shorter alternative for the first: "Access watches now show, in blue, what your edits have gained or lost for
students since your last save." Greg (2026-12-01): hold off, other changes are coming; keep it as a task.

**Missing components stop the analysis (Greg's proposal, 2026-12-01; built and committed).** IGEN-Y3 has no
full slate because ELEC203's lectures and discussions aren't in the watch, yet MECH-Y3's hover on MECH375 101 said
moving it or ELEC341 101 "gives IGEN-Y3 a full slate". Untrue: no move can supply a missing component. Proposal: a
watch with a missing component reports only that, and takes no part in suggestions, marks, drag box or card lines,
or other watches' hovers, until it is fixed. Greg's answers (2026-12-01): the philosophy is that a watch missing a
component on any course is **broken**, is marked as such, and offers help. The conflict switch still marks its
conflicts; "the other sections fit together" (and the slate count without the course) goes, it is clutter; no change
lines while broken, and when it is restored it gets the blue line; one wording whatever the cause (the user works it
out), with better hover help; nothing else in the hovers. Lead word **"Incomplete:"** approved (Greg, 2026-12-01),
replacing "No full slate" on such rows. Row approved (Greg, 2026-12-01): "Incomplete: ELEC203's lectures and
discussions aren't in this watch", a course's components joined, the one wording even when no such section exists
(the "has no lectures this term" variant goes; the user can figure it out). Hover approved (Greg, 2026-12-01).
**Built and committed 2026-12-01** (`Analysis.IsIncomplete`; the analyzer counts no slates and judges no roles
when a component is missing; `MoveRanking.For`/`EffectOn` and `AccessChanges.Compare` skip it; `AccessText.HealthPhrases`
gains `watchName`/`courseAlone`, `IncompleteTip`). The cause of the false hover: `EffectOn` saw an Incomplete watch's
remaining groups gain a slate. A course checked alone keeps round 6d's "No full slate · X has no labs this term". The
hover shows on the expanded detail's phrase and on the row's line (`AccessText.RowTip`, `HealthTip`; no other row has
a hover). A
restore to no full slate (other conflicts) shows no blue line. Tests: `AccessIncompleteTests`; three old tests
re-pinned. Approved hover text:
"Students taking ELEC203 take one lecture and one discussion, but none of its lectures or discussions are in this
watch. Until they are, TermPoint can't check whether students can take all of IGEN-Y3's courses. / To fix it, tag an
ELEC203 lecture and discussion IGEN-Y3. If ELEC203 doesn't need them, change its components in Courses." (preset
watch: "change the watch's filter so it shows them").

**Change box (Greg, 2026-12-01; built and committed).** The blue change lines sit in a framed box (light blue
`AccessChangedBackground`, `AccessChanged` border), semibold (`AccessChangedFontWeight`), with a hover
(`AccessText.ChangesTip`, approved): "Changes since your last save: what your edits have done for this watch's
students, compared with the schedule as it was last saved (or opened, or refreshed). Undo and redo update it, and an
edit that puts something back cancels out. Saving starts afresh and clears it." Not yet seen in the app.

**When a grid mark is drawn (worked out 2026-12-01 from `ConflictMarks.For`, `MoveRanking`, `GridAccessMarks`).** A line
joins two sections when, for some watch whose eye is on (expanded or on the grid doesn't matter): both are counted
candidates of the watch, in different component groups (two components of one course count); their meetings overlap
(one line per overlapping meeting pair); and either the watch's conflict switch is on (every such conflict), or the
pair is a line of one of the watch's top two suggestions (`MaxShown`). Suggestions: with no full slate, a single move
that brings one back (or two separate one-move problems, each drawn); otherwise a move that frees stranded sections,
whose lines go only to conflicts named in the freed sections' Why chains. None when the watch is Incomplete, over 30
courses, or the section is kept in place. Pins and unticked courses don't affect the grid; marks cover the whole
semester, not just what the filters show. "A free time" is checked against the watch's own sections only.

**One open watch, shown on the grid (Greg, 2026-12-01; built, checked by Greg in the app, not committed).** Back to the earlier model: only
one watch is open (expanded) at a time, and the open watch is the one on the grid. The row's right-hand "Show on grid"
eye is gone (the conflict switch stays there alone), and so are the private pictures of expanded rows that weren't on
the grid. Clicking a row opens its watch (closing any other); clicking again, the legend bar's close, or Back closes
it; a watch opened from elsewhere expands its row (`AccessTabViewModel.SyncDetails`). The "Filtered by:" header shows
a large eye (`AccessGridEyeOn`, `FilterSummaryEye*` in AppLayout) before the open watch's tag, even among several
ticked tags: `GridFilterViewModel.SummaryPieces` / `WatchedTagId` (set by `AccessWatchFilter`), drawn by the new
`Views/GridView/FilterSummaryView` in the main header and the detached one. `ActiveSummary` text is unchanged.
Tests: `AccessCheckAndTabPagesTests` (open, second watch closes the first, legend close, opened elsewhere),
`AccessGridPictureTests` (the eye piece).

**Closed and open rows; moves behind a "Show on grid" box (Greg, 2026-12-01; built, not seen in the app, not
committed).** Closed row: eye, mark, name, status line, chevron; then the change box and shares line. The status line
no longer says "try moving X" (the help part): `HealthPhrases` lost its `brief` flag and `TryMovingText` went, so the
row and the detail say the same (the detail adds cautions and pins). Open row: eye, mark, name, conflict switch (→←,
now shown only on the open row), chevron; the row's status line hides and the detail's comes first, bold in the
standard colour (no attention red; `IsHealthAttention`, `HealthPhraseItem.Attention` and the `hattn` style went).
Heading now "Moves that might help:" (Greg's word) with a "Show on grid" box beside it: only the open watch's moves
are drawn, and only while ticked (`AccessState.ShowMovesWatchId`, session only, off by default; `ConflictMarks.For`
takes `showMoves`; the tab clears it when the watch closes or another opens). Before, every watched watch's top two
moves were drawn. Order below is unchanged: moves, explanations, step through slates, Sections watched, More about
this watch. Tests: `AccessConflictMarksTests.ShowMovesOff_DrawsNoSuggestionLines`,
`AccessCheckAndTabPagesTests.TheMovesShowOnGridBox_…`, health-line tests re-pinned.

**Landing map (discussed 2026-12-01, not decided).** Greg: "a free time" rarely exists (CHBE370 T1A for ENVE-Y3), and
users want to move sections nothing flags. Idea: when any meeting of a watched section is lifted, shade every drop spot
by its access effect, the open watch first and the others second. Opus proposal: an ordered ladder per watch, no
numeric weights (gains full slate > frees sections > no longer fragile > none > becomes fragile > strands sections >
loses full slate; counts rank within a step); the open watch and the others shown in separate channels, never blended
(two thin strips down each day's left edge, since tiles are opaque and packed); others: harm wins; baseline is leaving
it where it is; slate counts ignored except through fragility. Cost: the drag what-if is ~0.6 ms a spot (median), so
a week of spots is usually 0.1-0.3 s, but some sections run 100+ ms a spot: compute off the UI thread, fill in, cancel
on drop. The moves list could name the best spots ("Tue 2:30 or Thu 4:00 cost nothing"). Next if Greg agrees: a
design revision and a wireframe round.

**Enough seats, not just a slate (Greg, 2026-12-01; future work, in the backlog).** Greg: no slate is bad, and 100
vs 140 slates makes no difference, but one slate may not seat the cohort: a 90-student lecture with three 30-seat labs
must route students through all three labs, so the watch needs at least 3 slates, more when those labs are shared with
other watches. Opus: the slate count is the wrong yardstick; reachable seats are the right one. Per component (lecture,
lab, tutorial), add the capacities of the sections that are in some full slate; the smallest total bounds how many
students can get a full timetable. It is an upper bound (pairings can lower it: two labs that both fit only one 30-seat
tutorial), exact for two components as a max flow. No slate = 0 seats, so on the landing-map ladder this one number
could replace "gains a full slate" and "frees sections", weighted by seats instead of section count. Needs: section
capacities (Section and Course Capacity exist, nullable; the Access code reads none today); a cohort size per watch, or
a stand-in such as the lecture's capacity (a saved size raises `MinimumVersionToWrite`); seats of shared sections
split between watches (a joint check, later).
Greg: counting sections would do only if every lecture (and every lab) were the same size; they aren't, so real
capacities are required. A blank one falls back to the course's capacity, then the default section capacity setting;
still blank: say so, never guess. A room smaller than the section caps its seats.
Greg: requiring capacities is one more barrier to adoption. Opus (proposed, not decided): capacities stay optional and
only sharpen the answer. With none, the analyzer works as today on section counts, assuming the sections of one
component of one course are about the same size (a far weaker assumption than all labs everywhere); "stranded
sections" already flags 1 of 3 labs reachable. Where every section of a component has a capacity, seats replace
counts for that component; never a prompt to enter them.

**Slate share as a balance measure (Greg, 2026-12-03; in the backlog with "Enough seats").** Greg: once nothing is
stranded, measure for each section (say each of a course's 4 labs) the share of slates that contain it; 70/10/10/10
suggests trouble. A proxy short of real enrolment capacity? Opus: a useful hint of imbalance, a poor health score.
(1) The count multiplies through the other components: a lab that fits 3 tutorials has 3x the slates of one that fits
1, though every student still has a path; it measures fit, not demand. (2) It assumes students pick slates at random.
(3) Slate counts are capped on big watches, so shares would skew. (4) It ignores seats. The better proxy, already
close: the most students who can take the whole set, slates filled within section capacities (a small linear
program, joint across watches that share sections). That gives one headline number per watch, compared with the
program size, and the bottleneck sections that limit it, which are the natural ones to suggest moving or enlarging.
It is an upper bound, so a shortfall is real. Slate share could serve only as a hint where capacities are blank.

**Balance without capacities: even spread vs today's cautions (Greg and Opus, 2026-12-08; proposed, not decided).**
Note: slate share already shipped in 1.2.5 as the yellow ◆ cautions (round 3 point 5: hard to reach under ⅓ of fair
share, heavy load over 2x in a component of 3+). Greg's premise: the user has resourced each watch (enough sections
per component for the intake), so the question is only whether the timetable lets students reach the seats. Sister
sections (same course and component) are assumed equal, so no capacities and no program size are needed.
- **Even spread (within a watch):** for each pair of components, each section's students spread evenly over the
  sections of the other component they can take (pairs that share some full slate); a section's expected load is
  compared with its share of the usable sisters. Flag when it is over a threshold AND some students can take nothing
  else there (captive students). Doesn't compound across courses (slate share does), needs no slate count or cap.
- **Lopsided sharing (across watches):** a section is the only choice of some students of watch W, and students of
  watch V can take it but have other choices. Sharing as such is not flagged (it would flood UBC's first-year courses).
- Not covered: how much trouble (needs cohort sizes, the seats item); students outside any watch; joint fits
  across three components; the coordinated "smallest overfill" (the backlog's measure), which needs no program size
  under Greg's premise either.

**Probe, UBC copy (2026-12-08; every tag treated as a watch, T = 1.25):**
[probes/balance-ubc-2026-12-08.txt](probes/balance-ubc-2026-12-08.txt) (code beside it, 134 ms for all watches).
UFV BIOL could not take part (its 3 tags cover no sections of its main semester; not set up).
- 24 of 43 tags have no full slate, so neither check applies there; 19 judged.
- Today: 6 cautions in 2 watches (0 hard to reach anywhere). New: 7 flags in 4 watches, plus 1 across watches; 11
  overloaded sections without captive students were rightly left alone. Agreement: 1 (BMEG-Y2 CPEN221B B_L1C).
- **Today only (5, all GEOE-Y2): an artifact.** Fair share counts stranded sisters (EOSC210 has 10 labs, 4 stranded),
  so the usable labs that fit everything read 2.14x "heavy load". The real problem is the stranded labs, already
  flagged; among the usable ones nobody is captive.
- **New only (6), the kind Greg described.** MANU-Y3 (56 slates, nothing stranded, no caution): MANU330 L0A students
  can take only CPEN223 L1C, and CPEN223 L1A/L1B students only MANU330 L0B. With equal sisters even perfectly
  coordinated registration needs at least 20% overfill: impossible, not just fragile. MECH-Y2: MECH221 T1D can take only
  L1A (2.00x; today's heavy load needs over 2x, so it just missed); coordinated it fits, so fragile. Also BMEG-Y2
  CPEN223 L1C, ENPH-Y2 ENPH259 L1A, MANU-Y3 MECH360 T1B (1.33-1.5x).
- Across: 1 (CPEN221B B_L1C: the only lab for 4 BMEG-Y2 sections; ENPH-Y2 can take it and has others).
- Thresholds: over 1.0: 9, 1.25: 7, 1.5: 3, 2.0: 0. A handful, not a flood.

**Guidance past two moves: plans, problem lines, placement maps (Greg and Opus, 2026-12-08; proposed, not
decided).** Greg, playing the user on MECH-Y3: "too many moves" ends the guidance just where it's needed; with Mark
all conflicts on, the critical conflicts aren't singled out. Asked: what general analysis would guide the user?
- **Knot:** a smallest set of courses that can't be taken together (MECH366 + MECH375). Cheap: subsets of courses by
  size, `ExistsForCourses`, skipping supersets of knots found. Any fix must move a section of a knot's courses, so
  **"smallest knot first" branching** (free one of its sections, recurse, iterative deepening, pruned by knots that
  share no course) gives the exact fewest moves and every best plan.
- **Knots alone mislead:** fixing MECH328 + MECH368 uncovers MECH327 + MECH328 + MECH368 (MECH368's labs: L1A and L1B
  clash with MECH327 101, L1C with MECH328 101 and T1A), hidden because it contains the smaller knot. The plan
  (branching) sees it; a count of knots does not. "Critical" as "ignoring one conflict fixes it" also fails there
  (no single conflict does): draw all of a problem's conflicts among its courses instead.
- **Proposed for the user:** (1) the plan as separate problems, each with the options that keep to the fewest moves
  (MANU-Y4: only MECH467 101 for its first problem, since that one move also clears a second clash); (2) on the grid,
  only the problems' conflicts, like today's suggestion lines (MECH-Y3: 6 lines of 15; MECH360 101's triangle goes,
  since MECH360 102 makes it harmless); (3) progress you can see: "3 problems left" ticks down per fix, where today
  "3+ moves" never moves; (4) when a section is picked up to drag, a **placement map** shading every slot: fewer
  problems / no change / worse / harms another watch (named) / instructor busy. Never names a time (Greg's rule);
  shows the landscape. Options could be ordered by how many clean places they have.
- Not covered: moving other sections out of the way (chains; the map's "busy" and "harms" cells are where one would
  start), rooms, legal start times (the probe used a 30-minute grid), changing a meeting pattern.

**Probe, UBC copy (2026-12-08):** [probes/knots-ubc-2026-12-08.txt](probes/knots-ubc-2026-12-08.txt) (code beside it).
- Branching finds the exact fewest moves for every watch where today says 3+ (MECH-Y3, IGEN-Y4, MTRL-Y4, CHBE-Y4,
  CHML-Y4: 3 each) in 9-83 ms; all 24 no-slate watches in 0.8 s. ELEC-Y4: over 6 (20 two-course knots, at least 8
  moves), where a summary is the honest answer. Agrees with today's 1 and 2 everywhere; IGEN-Y3 (today 0, "doesn't
  apply") branches to 1, unexplained.
- MECH-Y3: 3 moves, 16 best plans: MECH366 L1A or MECH375 101; MECH328 L1A or MECH368 101 (or a MECH368 lab); and
  MECH327 101 or a MECH368 lab.
- Placement maps (every 30-minute start; single-meeting sections on every day): MECH366 L1A has 33 of 115 slots that
  leave 2 moves, all clean; MECH375 101 8 of 25; MECH327 101 6 of 24; MECH328 L1A 7 of 23 (mornings: instructor
  busy). Every MECH368 section is shared with MANU-Y3: most of its better slots strand a MANU-Y3 section or end its
  full slate (MECH368 101: 2 clean of 25). The map steers the user off MECH368 without being told.
- Cost: 1-1.8 s per single-meeting section for MECH-Y3 (full analysis of this and every other watch per slot), 0.2-0.3 s
  for multi-day ones, about 0.1 s per section for MANU-Y4. Fine on pickup in the background; could be cut a lot.

**Wireframe, round 1 (built 2026-12-08, awaiting Greg):** [designs/wireframes/access-plan-r1.html](../../../designs/wireframes/access-plan-r1.html).
Real MECH-Y3 data with MANU-Y3 and IGEN-Y3 (the watches sharing its sections); instructors replaced by invented
initials, their busy times kept. Its own JS engine (knots, branching, factoring best plans into problems), so drags
recompute everything; Undo and Back to the real timetable.
- **Problems** come from factoring the best plans (a section's class = the sections that can replace it in every
  best plan; MECH-Y3's 16 plans = 2 x 2 x 4). When plans don't factor, the panel lists them instead.
- **A problem's lines** = every conflict that belongs to some minimal cause (a set of conflicts that alone keeps the
  courses apart, none spare): order-independent. "Ignoring one conflict fixes it" left out L1C's half of problem 3.
- **Map:** per meeting (any day, any start), Alt for same-start meetings (start only). A watch's result depends only
  on which of its sections the moved meeting clashes with, so slots share answers: 0.25-0.6 s per uncached pickup in
  the browser. "Good times" per option computed in the background.
- Solved by hand in three drags guided by the map (MECH366 L1A to Wed 11:00, MECH328 L1A's Monday meeting to 18:00,
  MECH327 101's Monday meeting to Tue 11:00): 4 full slates, 6 stranded, no other watch harmed.
- **Greg's first look (2026-12-08), playing a user** who won't move labs or use evenings and early mornings (soft
  rules, not to build): only amber slots were left for MECH368 101; how much harm? "Could no longer be used" =
  stranded in the other watch; "loses its full slate" = none of its 56 left (and in every such slot one more move,
  sometimes of another section, would bring one back: a chain the map can't show yet). By slate count Tue 12:00
  looked least bad (56 -> 42), but every instructor-free daytime option takes 1 of 2 labs from MANU-Y3.
- **Revised the same day (Greg: points 1 and 2):** harm in seat terms, per watch in one sentence ("MANU-Y3 would lose
  MANU330 L0A, 1 of its 2 MANU330 labs"; "MANU-Y3 would have no full slate (it has 56 now); one more move would fix it:
  MECH463 101"), and two ambers: light = under half of every component lost; dark = half or more of one, no full slate
  left, or more moves needed. MECH368 101's map is now 38 dark amber, 3 light amber (Wed 9:00 among them, where its
  instructor is busy) and 19 green (mostly early and late).
- **Look one move further (Greg, 2026-12-08):** an amber move hides a second move (with cross-listed sections, every
  daytime slot for MECH368 101 harms MANU-Y3), so the map should follow it through. Built the same day:
  - Moves only within scheduling hours, 8:00-18:00 (a meeting ends by 18:00); good times count only those.
  - Each amber cell carries "n repairs" / "no repair": single moves of another section's meeting, within hours, that
    put the harmed watch back, keep MECH-Y3's gain, harm nothing else, instructor free. One step only, so the cascade
    stops by construction (a repair must itself be clean). Pruned first: a section that wouldn't fix the harm even
    moved to a free time is skipped. All 32 amber cells for MECH368 101 take about 0.3 s in the browser.
  - MECH368 101's Monday meeting: 19 of its 32 amber cells have a repair (Tue 12:00: MANU330 L0A, 12 ways; Mon 14:00:
    MECH463 101, 5; Wed 9:00: MECH368 L1B, 14), 13 have none.
  - After a harmful drop the panel shows "Harm to other watches" (vs the real timetable) with the repair sections and
    their good times, and puts those sections on the grid (dashed) so they can be dragged. The look-ahead's count
    matched the follow-up map (MANU330 L0A: 12 both ways); Tue 12:00 then MANU330 L0A to Mon 8:00 = MECH-Y3 down to 2
    problems with MANU-Y3 back as it was.
- **Instructor clashes switched off (Greg, 2026-12-08), kept for later:** one switch in the script
  (`CHECK_INSTRUCTORS`); while off, no hatching, and good times and repairs ignore who teaches when. Good times rose
  (MECH328 L1A 3 -> 11, MECH366 L1A -> 15, MECH327 101 -> 24, MECH375 101 -> 38); MECH368 101 still has 4, and
  19 of its 32 amber cells still have a repair (Wed 9:00: MECH368 L1B, 14 -> 20 ways).
- **Written up as a speculative design (Greg, 2026-12-09), not slated for a release:**
  [designs/access-guidance/access-guidance.md](../../../designs/access-guidance/access-guidance.md) (moved out of
  `designs/backlog/` on 2026-12-10, when Access guidance got its own trial ledger). What the user sees, the rules
  and the open questions now live there (first among them: stranded sections still left when the panel says "All
  problems are solved"); this section keeps the history.


**Program size per watch (Greg, 2026-12-01; proposed, not decided).** Bad news: without capacities the analyzer can
mislead badly: 4 watches sharing a course with one tutorial can each show dozens of slates, all through that one
tutorial (today each shows only fragile). Greg's fix: the user gives each watch a program size; for each course, each
component's sections are assumed equal, sharing the sizes of the watches that take the course (BMEG-Y3 100 + CHEML-Y3
40, CHEM 300 with 2 lectures: 70 each; with 4 labs: 35 each, shown in the Access panel so the user sees labs may be
short). Programs need not split evenly across sections. A capacity set on a section overrides. Then check whether all
watches can reach their size together. Opus points: (1) assumed sizes add up to exactly the demand, so every section
must fill exactly and any imbalance shows; (2) watches sharing sections are checked together. Greg: "why a linear
program, we're not optimizing"; right, no LP: counting proves "no" (per component, the demand of each group of watches
taking it vs. the seats they can reach), and placing students greedily into slates proves "yes" when it succeeds;
only when counting passes and placing fails is the answer unsure ("may be short"). Counting alone misses pairings: a
60-seat tutorial that fits only the 40-seat lab, and the reverse, seat at most 80 of 100. The landing map uses counting;
Gap: with assumed sizes, a course's only tutorial is assumed to hold every watched student (4 watches of 30: one
tutorial of 120), so the checks pass; only the panel's "1 tutorial for 120 students" or a real capacity shows it.
Greg: counting first (are there even enough seats), then a simulation that places students. When placing is wrong:
only ever a false "short" (a seating it finds is real), because it never takes back an early choice (BMEG spread over
L1 and L2 leaves CHEML, which can use only L2 or L3, short, though BMEG all in L1 would fit). Likely exactly where we
look: watches competing for shared sections, and assumed sizes leave no slack. Fix: when a student can't be seated,
move already-seated students to other slates to make room (as matching does); exact for one component, rare misses
across several. Inputs can mislead both ways (students in no watch, assumed sizes, programs whose students don't all
take every course).
The abstraction (asked by Greg): integer feasibility of a capacitated packing. Slates are sets of sections; choose a
number of each program's students per slate so every program is seated and no section is over capacity. Timetabling
name: student sectioning (UniTime, open source, has a solver; PATAT literature). It contains 3-dimensional matching
(lectures, labs, tutorials of one seat each), so no fast exact algorithm is known in general; with two components it
is a max flow, exact and fast. Exact in general: integer programming or a backtracking search, slow only in the worst
case, likely fast at our size (students of a program are interchangeable: count per slate, not per student). Plan:
count, place and repair, then a time-limited search for what's left; WASM rules out native solvers.
Greg's summary of the direction (2026-12-01): with a program size per watch, the app says whether all watches can be
seated at once (the global problem, better than "a slate exists" one watch at a time); the landing map shades each
spot by whether every watch can still be seated; enrolments within one component of a course kept as even as possible.
Opus refinements (proposed): watches sharing no sections are checked apart; a watch without a size keeps the slate
check (the same check with one student); a shortfall belongs to the group of watches sharing a section, not to one
watch, so the map's two strips become one, with the hover naming the section and the watches competing for it;
"as even as possible" as a measure: the smallest overfill at which everyone fits ("Everyone fits if CHEM 300 labs
take up to 38; even share 35"), found by rerunning the yes/no check, not by optimizing; it gives the map its scale
(fits at even share / needs some overfill / needs a lot or can't fit); real capacities stay hard limits.
Greg agreed (2026-12-01): "as even as we can" means the smallest overfill at which everyone fits. Opus recommends the
seat check for the release after 1.2.5 (a rework of the analyzer's core).

**Decision: ship the slate analyzer, narrowed (Greg, 2026-12-02).** Greg doubted the slate analyzer was good enough to
ship: it could disappoint or confuse and undermine interest in later work. Agreed split: what it says is certain
whatever the capacities (no full slate, stranded, fragile, which conflicts cost access); what overclaims is ○ (reads as
"fine"), slate counts ("140 slates" suggests strength) and "move to a free time" (often none exists). So 1.2.5 ships it
saying only what is certain; seats (program sizes) and the landing map go to a later release, as a natural upgrade
rather than a correction. Fallback if it still feels thin: hide Access in 1.2.5.
Approved wording (Greg, 2026-12-02): a watch with a full slate leads "34 full slates" (not "accessible": suggests
seats; not "fit together"); slate counts stay; stranded comes before "depends on".
Built 2026-12-02 (not seen in the app, not committed; Access tests pass, both compile checks): "34 full slates" lead
(`AccessText.FullSlatesText`), stranded first, B "the other courses: 214 full slates", the ○ hover (`OkMarkTip`, on
the mark's panel), the shares line "Shares sections with X and Y" + "Add to view" (adds the tags as "any" through
`GridFilterViewModel.ShowSectionsWithTags`; names no longer open the other watch; the row's ScrollRequest removed;
adding tags makes the filters the user's own, so closing the watch leaves them), and the conflict switch framed, off
in TextFaint. Free-time check (F) not built: bigger than thought (the free time must be checked against every watch
the section is in, which the per-watch suggestion code doesn't see; the top fix also sets how stranded sections are
counted, axiom 4; candidate times need allowed start times and the meeting pattern).
Greg's answer (2026-12-02): no free-time check; the moves say "Try moving BMEG 330: …" and never promise a free time.
Built: the grid hover says "Moving X out of the way gives …"; the panel hover says what the move gives if the section no
longer clashes, "There may be no such time" (both approved by Greg). Five GridWatchFocusTests had failed since the
"Show on grid" box (no move lines unless ticked); their setup now ticks it. Access + grid tests pass.
Greg's app check (2026-12-02), built: the conflict switch has no frame, bold blue when off (`AccessMarkAllOff`),
and shows only on an open watch with conflicts (`ShowsMarkAll`); a compact `CheckBox.small` style in App.axaml (box
about the text's height) for Step through slates and Show on grid; the stepped slate's grid frame is 3 px
(`AccessSlateBorderThickness`, was 2, shared with the essential outline); the move hover is on the "Moves that might
help" heading, not on each move. Access + grid tests pass, both compile checks.
Sections watched (approved wording, Greg 2026-12-02): "L1A, the only lab" (was "only L1A", which read the same as one
of several); with sections left out, "L1A, L1B · not in this watch: L2" when each side has at most 3, else "4 of 8 ▸"
as before; no font change for the left-out part. "all but" is gone.

**Stranded = a section no slate can reach (Greg, 2026-12-02; replaces the 2026-11-27 partial-slate rule).** Greg found
the old definition (judged against partial slates when there is no full slate, the top fix's group left out for axiom
4) too hard to explain. Now roles are judged against the full slates only (`AccessAnalyzer`: skip sets `[[]]` or none);
with no full slate nothing is stranded, depends on anything, carries a caution or fades, and no "frees" move is
suggested (only full-slate fixes, each stating what it would strand). `StrandedReasons` still gives a no-slate fix its
move reason (an instance with no steps). `SlateSearch.FewestSkipSets` and the partial tally removed. Change box: a
gain says "Has a full slate now · 3 sections stranded" (`WatchChange.StrandedNow`), so later moves after gaining show as
that count changing (Greg had made a move that gave ENVE-Y3 a full slate, then one that freed sections, and the second
showed nothing); "again" became "now" (the watch may never have had one). Tests rewritten to pin the new rule.

**"Can't fit" says what is in the way; "three or more moves" (Greg, 2026-12-02; built).** On MANU-Y3 (UBC copy,
Winter Term 1) the line said "MECH368 can't fit" with the hover "No MECH368 section fits with the other courses",
which Greg found misleading, and no moves showed. Cause: every MECH368 component is blocked separately (its only
lecture by MANU380's only lecture, its only discussion by MANU380's only discussion, every lab by MTRL455's only
lecture or discussion), so three moves are needed and `FewestMoves` stops at two. Built: when one course alone can't
fit, the hover names each component whose every section clashes with another course's only section of a component
(`AccessReasons.CantFitBlocks`, `AccessText.CantFitWhy`): "MECH368's lecture clashes with MANU380 102, its discussion
with MANU380 T1A, and every lab with MTRL455." (a blocker by section when it is its course's only one, else by
course); with none, "No mix of MECH368's sections fits around the other courses." The detail shows "It would take
three or more moves to give a full slate." when `Analysis.NeedsThreeOrMoreMoves` (moves searched, none in two, no
sections kept in place). Not covered: `FewestMoves` can find that two moves work only together (not two separate
problems); then nothing is suggested or said (open question).

**Small fixes (Greg, 2026-12-02; built).** The filter bar lists tags in the Tags list's order (as the section's
right-click tag menu does; other filter lists stay alphabetical) and the Tags button reads "Tags and Watches". The
change box's hover wraps (`AccessTipMaxWidth`). Sections watched: course codes share one column and each course's
first detail line sits on its code's line (they were centred and drifted).

**Conflict switch on closed watches too (Greg, 2026-12-02; built).** A closed watch whose conflicts are all marked
still draws red lines on the grid, so its switch now shows on every watch with conflicts, open or closed, in its own
column between the name and the health line (it had shared the health line's column and overlapped it).

**Checked in the app (Greg, 2026-12-02): "looks good".** The narrowing and every fix above (Sections watched, "can't fit"
hover, three or more moves, tag order, "Tags and Watches", change box wrapping, conflict switch on closed watches).

**What the drag box says and doesn't (Greg, 2026-12-02; decided, nothing to build).** Greg checked the drag line on a
watch with full slates: speed and placement fine. Then MECH-Y3 (UBC copy; "best partial covers 6 of 8 · 2 of MECH328,
MECH366, MECH368 and MECH375 can't fit") was silent for every MECH328 L1A spot. Cause: with no full slate the box only
compares how many *courses* fit at best (`BestPartial.Covers`); some best sets of 6 leave MECH328 out, so no MECH328
move can make it "further", and "closer" needs 7 of 8. Not the two-moves limit (that is only the suggestions list).
Decision: keep closer/further (Greg finds it useful; getting a slate comes first) and explain it honestly. Help-page
sentences agreed in chat (wording to confirm at release):
- "On a watch with no full slate, the box speaks only when a drop changes how many of its courses can fit together."
  (*courses*, not sections: Greg stressed it.)
- "If no box appears, the drop doesn't cost any watch all of its full slates" plus a note that watches too big to check
  (over 30 courses) or marked Incomplete aren't checked.
Known silences, for the help page or later: fewer full slates with no section losing its place (34 to 3 says nothing);
a different set of courses fitting, same count; a bounded search; a refused drop; conflicts that cost no access. The box
compares with the schedule as it is now (unsaved edits included), not the last save.

**The drag box always answers (Greg, 2026-12-02; built, see below; supersedes the help sentences above).**
Silence was too hard to explain (MECH-Y3; and slates can drop 34 to 31 silently when only pairings are lost; going to
1 slate always shows a lost section). New rule: every drag of a watched section shows one line per watch covering it;
each line leads with the count, then the access events joined with " · ". Agreed forms (watch name once, bold):
- "still 34 full slates" (Greg chose this over "no change to the number of full slates (34)")
- "still 34 full slates · would lose access to CIVL 312 L1" (same count, access changed)
- "34 → 12 full slates · would lose access to MECH 328 L1B · every slate would use MECH 328 L1A"
- "34 → 31 full slates" (pairings lost only)
- "would have no full slate · …" / "would have 4 full slates · 3 sections stranded"
- "still no full slate · 6 of 8 courses fit" / "still no full slate · 7 of 8 courses would fit"
- "too big to check"
Counts are capped at 10,000 ("more than 10,000"). Greg, same day: yes to all three: a count drop alone stays neutral
(not red); the card's "If applied:" always answers too; the blue lines lead with the count only when it changed.
**Built 2026-12-02 (not seen in the app, not committed; both compile checks; Access + grid tests pass):**
`WatchChange` carries `SlatesWas/SlatesNow/CappedWas/CappedNow`, `BestNow` (the level with no full slate),
`TooLarge`/`Incomplete`; `SlateCountChanged` counts as an event (so `IsEmpty` is false for 34 → 31), `HasLoss`
unchanged. `AccessChanges.WhatIf` returns every touched watch, empty or not. `AccessText.ChangeLine` leads the would
form with the level, the plain form with "34 → 12 full slates" only when changed. Pinned in
`AccessChangesTests.TheNumberOfFullSlates_LeadsEveryWhatIf_AndAChangedCountLeadsTheBlueLine`.
Derived wording for Greg to confirm: "would have 4 full slates" (was "would have a full slate"), "closer: 7 of 8
courses would fit · only MECH328 couldn't fit" / "further: 5 of 8 … · … couldn't fit" (names restored, Greg 2026-12-03; not on the unchanged level, Greg's choice: the panel already names them),
"its sections still fit together" / "still don't fit together", "incomplete: not checked". Greg, 2026-12-03: an opened card shows
no "If applied:" until an edit: `SectionEditViewModel.SameForAccess` (course, type, campus, tags, meetings incl.
frequency); a new section always checks. No test drives the card's check; if "still 34" shows on an unedited card, a
field's round trip differs (suspect frequency or an empty-string id).

**Moves needed in the drag box: measured (2026-12-03; dropped, see the end).** Greg asked what fixing the first of
two separate problems changes if no more courses fit: the watch goes from two moves to one (both problems can run
through one course, so the best partial count stays). `FewestMoves.Find` already runs in every what-if analysis of a
watch with no full slate (`AccessAnalyzer`), so reporting it costs no search time. `AccessDragWhatIfMeasurementTests`
now also counts it; UBC copy, Winter Term 1, 561 sections, 11 watches, 23,857 spots: what-if median 0.45 ms, p90 1.2,
p99 2.1, max 22 ms (faster than 2026-11-29); fewest-moves alone median 0.28 ms, max 6.3 ms. Of 6,347 no-full-slate
watch analyses, moves needed changed in 576, and in 340 of those the courses that fit did not change (today's box
reads them as "still … 6 of 8 courses fit"). **Dropped (Greg, 2026-12-03):** the drag box stays as it is;
"would be one move from a full slate" says little without naming the move. Kept: `AccessSuggestions.MaxShown` = 3
(was 2; Greg, 2026-12-03), not yet seen in the app; it does not affect MECH-Y3 (no suggestions: three or more moves).

**Wrap-up of the feature work (Greg, 2026-12-03).** Every app check done. Approved: the seven draft strings left from
F and D (check failed, watch not changed, Multi-campus not saved, read-only before setup, hidden sections, missing
component hover) as written, and the Check all courses footer reworded by Greg ("Components set up as separate courses
rather than as sections (e.g. two courses BIOL 111 and BIOL 111 Lab) are checked together only by a watch: tag both
courses and watch the tag."; the constant keeps its name `SeparateLabsText` to avoid an AXAML edit); the drag box's
"too many courses to check" and "Incomplete: not checked"; the version reason "Access watches are now stored on tags,
with course components, delivery types and overlaps students may take together." Help, tours, What's new and the
demo data moved to the help-rethink entry (the demo shows Access as it is in 1.2.5, no watches; hiding every entry point was too wide; Greg: "do a proper job of it"); the checks
and field test to the release-testing entry.
(3) students in no watch are not counted; (4) a new section copies the course's or the default capacity, so a filled-in
capacity may be a seed nobody chose; (5) program size is new saved data: raises `MinimumVersionToWrite`. Open: do the
unset sections share what an override leaves (Opus) or keep the even split; treat seeded capacities as real?; which
release.

**Suggestions behind a checkbox (Greg, 2026-12-01; discussed, set aside, not built; superseded by the entry above).** Greg proposed hiding
suggestions (panel list and grid lines) behind a "Suggestions" checkbox on an open watch, under the summary and
shares lines, off by default and not saved, and dropping the open watch's repeated summary line. Then he paused
("roll back on my thoughts"). Points found: suggestions appear in three places (the detail's "Moves that would help",
the grid's lines and their other-watch hovers, and the closed row's "try moving X" from the brief health line,
`AccessText.HealthPhrases`); the detail's summary line differs from the row's when pins are set and carries phrase
hovers and links, so removing it means the row line takes the detail's version while open. Open choices: closing a
watch turns Suggestions off?; drop "try moving X" from the row?; drop the "Moves that would help" heading? Draft hover
(not approved): "Suggestions: moves that would help this watch's students, listed here and drawn as red lines between
the sections on the schedule. • With no full slate: a single move that brings one back. If two separate problems each
need a move, both are shown. • Otherwise: a move that frees stranded sections. At most two moves are shown, best
first. "A free time" is a time when the section conflicts with no other section in this watch; rooms, instructors
and allowed start times aren't checked. Sections you keep in place are never moved."


<details>
<summary>Dead ends</summary>

- Separate course-list and tag watches (Q35, Q36): superseded by D25.

</details>

<details>
<summary>Technical issues</summary>

- `DetachablePanel` tabs: Greg (2026-11-23) says it can do tabs, so the splitter fallback isn't needed (Q29).
- The "teal boxes" are red in the app: `ScheduleGridView.axaml.cs` gives each conflicting entry row a radial glow
  (`ProgramConflictGlowCenter`/`Edge`) and joins cross-tile pairs with a 2 px `ProgramConflictBrush` line; no hover
  today. Pairs come from `ProgramConflictService.DetectConflicts` (any overlap between two courses of a watch).
- Today's Section Type description in `SchedulingEnvironmentViewModel` gives "Online" as an example, and Meeting Type
  says "In-Person, Hybrid, Remote": both overlap delivery type (r6 rewords them).
- Data risk: components on courses, a delivery type field on sections and watches stored as presets will change what is saved; the `MinimumVersionToWrite` question is almost certainly Yes for the stored pieces. Persisted classes must derive from `PersistedRecord`.
- Real-data checks: UFV BIOL and UBC databases (dev machine only, read from a copy) model labs differently; do not treat one as representative.

</details>
