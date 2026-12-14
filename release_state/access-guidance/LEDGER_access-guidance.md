# Access guidance: trial ledger

**Not a release.** A trial kept in the ledger structure on its own branch (Greg, 2026-12-10). If Greg likes the result,
it is pulled into an eventual 1.2.6 branch and this entry moves to that release's ledger.
**Goal:** Access guidance as the charter describes it, in the app, with verdicts users can trust.
**MinimumVersionToWrite:** Yes when this joins a release (a watch's size and checkbox and the overage setting are
saved, which 1.2.5 keeps but can't edit). Nothing set on this trial branch.
**Updated:** 2026-12-13

## Work

<details>
<summary><b>Access guidance in the app: engine, map and route panel</b> · In progress · <b>ACTIVE</b></summary>

**Goal:** a user can start a route ("I need to move this", or "I want to fix this" on a watch's problem), see every drop
spot coloured by what it would leave, walk the route step by step in a panel, and trust that what it says (for example
"TermPoint's estimate of access improved") is true. Done means it is in the app, tested in the charter's four layers,
hand-checked by Greg and field-tested; then Greg decides whether it goes into 1.2.6.

**State:** On branch `access-guidance`, full suite passing. Engine done 2026-12-12 (seats, signups, exposure notes,
improved; wording approved; seat settings stored, not yet used by the app); demo data done. Brute-force check and
must-hold rules done 2026-12-12: the engine agrees on 18,509 random spots. Next: real data.

<details>
<summary>Steps (5 left)</summary>

1. Engine: speed and surprises on several institutions' real data, seats and signups included; UBC is now over the
   speed budget for every watch at once (item notes).
2. The Access tab: the watch's checkbox and Students box, the overage setting, seat and risk lines on the watch
   cards (wording approved by Greg); the seat settings reach the engine.
3. The map: spots coloured during a drag, worked out in the background, legend and bar (wording approved by Greg).
4. The route panel: the ways in, the problem list with a narrowing's "Why", the trail on the undo history, and the
   ways out.
5. Greg's hand check, then a field test.

</details>

**Open questions:**
- Are "Reserve Codes" numbers reserved seats? If so, the seat check should use them.
- Other institutions' data: which candidates did the search session find, and which does Greg pick?
- The brute-force check leaves registration risk and exposure notes to the after-drop check: is that enough?

Notes, with the engine plan: [guidance-in-app/NOTES.md](guidance-in-app/NOTES.md) · Charter:
[access-guidance-charter.md](../../designs/access-guidance/access-guidance-charter.md)

</details>

## Closed

None yet.
