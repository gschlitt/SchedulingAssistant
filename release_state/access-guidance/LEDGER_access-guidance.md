# Access guidance: trial ledger

**Not a release.** A trial kept in the ledger structure on its own branch (Greg, 2026-12-10). If Greg likes the result,
it is pulled into an eventual 1.2.6 branch and this entry moves to that release's ledger.
**Goal:** Access guidance as the charter describes it, in the app, with verdicts users can trust.
**MinimumVersionToWrite:** Yes when this joins a release (a watch's size and checkbox and the overage setting are
saved, which 1.2.5 keeps but can't edit). Nothing set on this trial branch.
**Updated:** 2026-12-27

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

**State:** On branch access-guidance. The route is a page of the Access tab (what it checks, its
steps, ways back); it follows Undo, and a save ends it. Undo and redo refresh only the changed card (they lagged behind moves).
Full suite 2026-12-25: one failure, a fault in a new test, since fixed. Nothing since the drag map was switched off has been checked on screen.

<details>
<summary>Steps (5 left)</summary>

1. Greg's eye pass on GT: the route's page, the watch's line with both figures (UVic shows none), and whether an undo
   now feels as quick as a move.
2. Route panel, the rest: the overage setting, the problem list with its "Why", options ranked by reach (slow for
   seat harms, so in the background).
3. Charter: rewrite the ranks and what guidance is for (effect of a move, drag first, "Also fix", seats as students).
4. Greg's usability check goes on alongside.
5. Greg's hand check, then a field test.

</details>

**Open questions:**
- A new instructor or room clash now keeps a route from being "Done" and is named as what is next: OK?
- Wording drafts to approve (item notes): the rows by the pointer and their small line, "Counting seats…", "No seat limit" and its hover, the drag box's students figure.
- After a drop the map got wrong, the line says "the map didn't show this": what should it say now there is no map?
- Early-stopped signups stop against the harm line (built): the bad-year figure now rests on the first 20 runs and nothing shows it; what should it rest on?
- Signups: most simulated losses come from outside students filling every part exactly (the watch's own choices lose 0-5): keep assuming every course fills?
- Signups: does a student register in one sitting (now), or a course at a time with others in between, late students taking whatever fits? Decide by comparing both on UVic's moves.
- Seats: harms still count the fewest extra seats; the watch's figure counts students seated (Greg, 2026-12-21). Should harms switch to students too?
- Overage setting: is its draft label OK, and may the students hovers say "at most 10% over capacity" when one is set?
- Are "Reserve Codes" numbers reserved seats? If so, the seat check should use them.
- Should Boise Nursing (CSV only) be imported as a fifth school, and are real legal times wanted for GT, UofT, UVic?
- The brute-force check leaves registration risk and exposure notes to the after-drop check: is that enough?
- Should seat shortages be offered in "Also fix"?
- The slow undo is in 1.2.5 on the Store too: should its fix go out in an update before this trial does?
- A route with no legal start times for the meeting's length shows nothing and no word why: what should its page say?
- Should a pattern move to other days (the stored day patterns, e.g. MWF to TR)? Held until pattern maps are tried.

Notes, with the engine plan: [guidance-in-app/NOTES.md](guidance-in-app/NOTES.md) · Charter:
[access-guidance-charter.md](../../designs/access-guidance/access-guidance-charter.md)

</details>

## Closed

None yet.
