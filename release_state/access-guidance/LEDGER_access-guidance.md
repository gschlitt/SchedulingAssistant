# Access guidance: trial ledger

**Not a release.** A trial kept in the ledger structure on its own branch (Greg, 2026-12-10). If Greg likes the result,
it is pulled into an eventual 1.2.6 branch and this entry moves to that release's ledger.
**Goal:** Access guidance as the charter describes it, in the app, with verdicts users can trust.
**MinimumVersionToWrite:** Yes when this joins a release (a watch's size and checkbox and the overage setting are
saved, which 1.2.5 keeps but can't edit). Nothing set on this trial branch.
**Updated:** 2026-12-21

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

**State:** On branch access-guidance, not committed. Drag first is in and tested: the map is off (a developer switch
brings it back), and a held meeting's place is judged when the pointer rests, in stages (quick, seats, registration
risk), with draft wording. Not tried in the running app. Signups still take 2-5 s a timetable.

<details>
<summary>Steps (6 left)</summary>

1. Engine: signups' speed, and whether they run while the pointer rests (now, last) or only after the drop (Greg);
   more seat speed if wanted.
2. Engine for drag first, what is left: one seat solver kept open across places and into the drop; time the stages
   on real data.
3. Greg's usability check of drag first (map off) goes on alongside.
4. Charter: rewrite the ranks and what guidance is for (effect of a move, not suggestions, drag first, "Also fix"),
   for Greg's OK.
5. The Access tab and route panel (now, Greg 2026-12-21; the watch's checkbox and Students box are built): the overage setting, seat and risk lines
   (wording approved by Greg); the ways in, the problem list with its "Why", options ranked by reach, the trail and
   the ways out; the answer while holding, the "since you started" summary and putting it all back; the draft
   wording approved.
6. Greg's hand check, then a field test.

</details>

**Open questions:**
- Drag first: the wording while holding (drafts in the item notes) and of the summary, and where "put it all back" sits? (The route's verdict now replaces the 1.2.5 box by the pointer: Greg, 2026-12-21.)
- After a drop the bar got wrong, the line says "the map didn't show this": what should it say now there is no map?
- Signups take 2-5 s a timetable. Decided (Greg, 2026-12-21): early-stopped signups (batches of 10 runs, at least 20, stop when clearly one side of the line; probed 2026-12-18) are the route to feasible registration checks. Not built yet.
- Signups: most simulated losses come from outside students filling every part exactly (the watch's own choices lose 0-5): keep assuming every course fills?
- Signups: does a student register in one sitting (now), or a course at a time with others in between, late students taking whatever fits? Decide by comparing both on UVic's moves.
- Seats: harms still count the fewest extra seats; the watch's figure counts students seated (Greg, 2026-12-21). Should harms switch to students too?
- Are "Reserve Codes" numbers reserved seats? If so, the seat check should use them.
- Should Boise Nursing (CSV only) be imported as a fifth school, and are real legal times wanted for GT, UofT, UVic?
- The brute-force check leaves registration risk and exposure notes to the after-drop check: is that enough?
- Should seat shortages be offered in "Also fix", and should "Done" or a save end a route?
- Should the route panel (step 4) come before the signups and the charter? Greg is holding it.
- A route with no legal start times for the meeting's length shows an empty map and no word why: what should the bar say (wording for Greg)?
- Should a pattern move to other days (the stored day patterns, e.g. MWF to TR)? Held until pattern maps are tried.

Notes, with the engine plan: [guidance-in-app/NOTES.md](guidance-in-app/NOTES.md) · Charter:
[access-guidance-charter.md](../../designs/access-guidance/access-guidance-charter.md)

</details>

## Closed

None yet.
