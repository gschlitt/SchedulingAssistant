# Access guidance: trial ledger

**Not a release.** A trial kept in the ledger structure on its own branch (Greg, 2026-12-10). If Greg likes the result,
it is pulled into an eventual 1.2.6 branch and this entry moves to that release's ledger.
**Goal:** Access guidance as the charter describes it, in the app, with verdicts users can trust.
**MinimumVersionToWrite:** Yes when this joins a release (a watch's size and checkbox and the overage setting are
saved, which 1.2.5 keeps but can't edit). Nothing set on this trial branch.
**Updated:** 2026-12-14

## Work

<details>
<summary><b>Access guidance in the app: engine, map and route panel</b> · In progress · <b>ACTIVE</b></summary>

**Goal:** a user can start a route ("I need to move this", or "I want to fix this" on a watch's problem), see every drop
spot coloured green where it puts things right, see the effect of a move on seating (how many of each watch's students can be
seated, and where the limit is), walk the route step by step in a panel, and trust that what it says is true. Done
means it is in the app, tested in the charter's four layers, hand-checked by Greg and field-tested; then Greg decides
whether it goes into 1.2.6.

**State:** "One more move" dropped and the narrowing check sped up (UVic, one core: 25 ms a spot plain, 115 with
seats); verdicts unchanged. Greg decided the drag map is green or yellow, with the full verdict on hover, and that
signups build each student's slate course by course. Work continues on UVic only until it is fast enough.

<details>
<summary>Steps (7 left)</summary>

1. Engine: the quick "is it green?" test for the drag map, checked against the full verdict; probe UVic cold presses.
2. Engine: seating by column generation (students seated per watch and together, the limiting sections, a moved
   section's reach), replacing the slate list; then make signups scale.
3. Charter: rewrite the ranks and what guidance is for (effect of a move, not suggestions), for Greg's OK.
4. The Access tab: the watch's checkbox and Students box, the overage setting, seat and risk lines on the watch
   cards (wording approved by Greg); the seat settings reach the engine.
5. The map: green or yellow during a drag, worked out in the background, legend and bar; the full verdict and the
   seating effect on hover and after a drop (wording approved by Greg).
6. The route panel: the ways in, the problem list with a narrowing's and a stranding's "Why", options ranked by
   reach, the trail on the undo history, and the ways out.
7. Greg's hand check, then a field test.

</details>

**Open questions:**
- Are "Reserve Codes" numbers reserved seats? If so, the seat check should use them.
- Should Boise Nursing (CSV only) be imported as a fifth school, and are real legal times wanted for GT, UofT, UVic?
- The brute-force check leaves registration risk and exposure notes to the after-drop check: is that enough?

Notes, with the engine plan: [guidance-in-app/NOTES.md](guidance-in-app/NOTES.md) · Charter:
[access-guidance-charter.md](../../designs/access-guidance/access-guidance-charter.md)

</details>

## Closed

None yet.
