# Access guidance: trial ledger

**Not a release.** A trial kept in the ledger structure on its own branch (Greg, 2026-12-10). If Greg likes the result,
it is pulled into an eventual 1.2.6 branch and this entry moves to that release's ledger.
**Goal:** Access guidance as the charter describes it, in the app, with verdicts users can trust.
**MinimumVersionToWrite:** Yes when this joins a release (a watch's size and checkbox, the overage setting and, once built, a reserve's tag and Maximum are
saved, which 1.2.5 keeps but can't edit; the reserve fields are now built). Nothing set on this trial branch.
**Updated:** 2026-12-30

## Work

<details>
<summary><b>Access guidance in the app: engine, map and route panel</b> · In progress · <b>ACTIVE</b></summary>

**Goal:** a user can start a route ("I need to move this", or "I want to fix this" on a watch's problem), drag a
meeting and see, while still holding it, what that place would fix and harm (how many of each watch's students can be
seated and where the limit is, registration risk included), see the net effect of the moves so far, back out one move
or all of them, walk the route step by step in a panel, and trust that what it says is true. The map that colours
every drop spot stays in the code, switched off, for later (Greg, 2026-12-21). Done
means it is in the app, tested in the charter's four layers, hand-checked by Greg and field-tested; then Greg decides
whether it goes into 1.2.6.

**State:** On branch access-guidance; nothing half-built. Building reserves (seats held in a section for a program): what is saved, the seat check, the simulated registrations and the other seat readers are built and tested (2026-12-29/30); the screens are next.
Alongside, Greg is touring the real schools and hasn't yet seen the newest enrolment figures on screen (what stranded sections cost, what a move or a fix did).
The charter is rewritten and the hovers and Help page corrected (2026-12-29); Greg still has to read the charter.

<details>
<summary>Steps (11 left)</summary>

1. Reserves: the screens (Maximum box on the card, the card line, the Reserves pane, tag link, watch page lines); wording to Greg first. The engine is built (2026-12-29/30).
2. Greg goes on touring the four real schools: looks again at UBC GEOE-Y2 (a freed lab says the room it gained) and ENVE-Y2, and Georgia Tech NRE-Y1; then UVic (MECH-Y3 and ELEC-Y3 now say the seats lost with capacities set) and Toronto.
3. On Toronto: does the wait after a drop feel all right (timed, item notes: about 2 s for ENG-Y1, 7-9 s with the box ticked, under 1 s elsewhere)?
4. If the method works for Greg: the same for seat shortages, bottlenecks and the rest of the drag wording.
5. Greg's eye pass goes on: the seven changes, the route under its problem and on its page, the watch's line with both figures (UVic shows none), the over-capacity box
   under the watches, a watch's problems and "I want to fix this" (UVic ENG-Y1: PHYS111 B07), and whether an undo now feels as quick as a move.
6. Charter: Greg reads the rewrite (drafted 2026-12-29: effect of a move, drag first, marks, "Also fix", seats as students) and answers its two new questions.
7. Greg's usability check goes on alongside.
8. Greg's hand check, then a field test.
9. Take the dropped "Exposure risk" note out of the engine and its tests (nothing shows it).
10. New pictures for the Access Help page, once the screens are settled: its pictures are from before guidance.
11. Later: make a slow Toronto drag's registration check faster, and the count of students after a drop (item notes).

</details>

**Open questions:**
- Charter: drop "not that"? Drop "check this too"?
- Draft wording to approve: "No move would seat any more students.", "Couldn't work this out.", "would have no seat limit", and the drag's line for a shortage shared by several watches.
- The Help page on registration risk needs a sentence for sections without capacities (draft in the item notes): OK?
- A watch's page folds after five warnings, so "Fewer seats" can be hidden: move it above the stranded sections? Show only one of it and "Registration risk" when both say the same?
- A drag that leaves a watch short of seats also gives its registration risk, though the page shows only the shortage: should the drag do the same?
- A new instructor or room clash now keeps a route from being "Done" and is named as what is next: OK?
- Wording drafts to approve (item notes): the rows by the pointer and their small line, "Counting seats…", the drag box's students figure.
- After a drop the map got wrong, the line says "the map didn't show this": what should it say now there is no map?
- Early-stopped signups stop against the harm line (built): the bad-year figure now rests on the first 20 runs and nothing shows it; what should it rest on?
- Registration risk as a watch problem (built, worded by Greg, item notes): is 1% of the goal, at least 2 students, the right point to list it? Should it offer "I want to fix this"?
- Signups: does a student register in one sitting (now), or a course at a time with others in between, late students taking whatever fits? Decide by comparing both on UVic's moves.
- Problem list: are the draft sentences for bottlenecks, one watch's seat shortage and no full slate OK, and the route's heading and hint (item notes)?
- A watch's line against its goal, "400/450 (325/450) students" (a trial): keep it?
- "…, still meets its goal of 400" in a plain drag: wording OK (item notes)?
- With "Show on grid" gone, should the grid's suggestion lines be removed from the code too?
- Should Boise Nursing (CSV only) be imported as a fifth school, and are real legal times wanted for GT, UofT, UVic?
- The brute-force check leaves registration risk to the after-drop check: is that enough?
- Should seat shortages be offered in "Also fix"?
- The slow undo is in 1.2.5 on the Store too: should its fix go out in an update before this trial does?
- A route with no legal start times for the meeting's length shows nothing and no word why: what should its page say?
- Should a pattern move to other days (the stored day patterns, e.g. MWF to TR)? Held until pattern maps are tried.

Notes, with the engine plan: [guidance-in-app/NOTES.md](guidance-in-app/NOTES.md) · Charter:
[access-guidance-charter.md](../../designs/access-guidance/access-guidance-charter.md) · Cause of a registration risk:
[registration-risk-cause.md](../../designs/access-guidance/registration-risk-cause.md) · The same answer in every drag:
[same-answer-every-drag.md](../../designs/access-guidance/same-answer-every-drag.md) · Reserves (approved):
[reserves.md](../../designs/access-guidance/reserves.md)

</details>

## Closed

None yet.
