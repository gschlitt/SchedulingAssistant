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

**State:** On branch access-guidance. The plain version (with the map) is on screen and tested; seats are worked out
quickly without a slate limit (not on screen yet); signups still list slates. New direction (Greg, 2026-12-21): drag
first, with answers while holding and easy back-out; the map stays, switched off. None of that is built yet.

<details>
<summary>Steps (6 left)</summary>

1. Engine: signups without a slate list (the limiting sections and a moved section's reach are in); more seat
   speed if wanted. Speed options noted in the item notes.
2. Engine for drag first: judge the place under a resting pointer (dropped when it moves), quick parts first, then
   seats with a progress mark; one seat solver kept open across places and into the drop; the map behind a
   developer switch, its tests kept.
3. Greg's usability check goes on alongside.
4. Charter: rewrite the ranks and what guidance is for (effect of a move, not suggestions, drag first, "Also fix"),
   for Greg's OK.
5. The Access tab and route panel: the watch's checkbox and Students box, the overage setting, seat and risk lines
   (wording approved by Greg); the ways in, the problem list with its "Why", options ranked by reach, the trail and
   the ways out; the answer while holding, the "since you started" summary and putting it all back; the draft
   wording approved.
6. Greg's hand check, then a field test.

</details>

**Open questions:**
- Drag first: the wording while holding and of the summary, where "put it all back" sits, and whether the 1.2.5 drag box becomes this or sits beside it?
- Registration risk while the pointer rests, or only after the drop?
- Seats: count the fewest extra seats (the charter) or the students that can be seated (the goal)?
- Are "Reserve Codes" numbers reserved seats? If so, the seat check should use them.
- Should Boise Nursing (CSV only) be imported as a fifth school, and are real legal times wanted for GT, UofT, UVic?
- The brute-force check leaves registration risk and exposure notes to the after-drop check: is that enough?
- Should seat shortages be offered in "Also fix", and should "Done" or a save end a route?
- Should the route panel (step 4) come before the signups and the charter? Greg is holding it.
- Should a pattern move to other days (the stored day patterns, e.g. MWF to TR)? Held until pattern maps are tried.

Notes, with the engine plan: [guidance-in-app/NOTES.md](guidance-in-app/NOTES.md) · Charter:
[access-guidance-charter.md](../../designs/access-guidance/access-guidance-charter.md)

</details>

## Closed

None yet.
