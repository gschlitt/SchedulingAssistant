# Access guidance: trial ledger

**Not a release.** A trial kept in the ledger structure on its own branch (Greg, 2026-12-10). If Greg likes the result,
it is pulled into an eventual 1.2.6 branch and this entry moves to that release's ledger.
**Goal:** Access guidance as the charter describes it, in the app, with verdicts users can trust.
**MinimumVersionToWrite:** not asked yet (the charter stores nothing; ask before it joins a release).
**Updated:** 2026-12-10

## Work

<details>
<summary><b>Access guidance in the app: engine, map and route panel</b> · Not started · <b>ACTIVE</b></summary>

**Goal:** a user can start a route ("I need to move this", or "I want to fix this" on a watch's problem), see every drop
spot coloured by what it would leave, walk the route step by step in a panel, and trust that "nothing TermPoint checks
got worse" is true. Done means it is in the app, tested in the charter's four layers, hand-checked by Greg and
field-tested; then Greg decides whether it goes into 1.2.6.

**State:** set up 2026-12-10 from the round 2 wireframe (UBC data, no false verdicts in a sweep of 1,423 drops); Greg
approved the order of work the same day. A separate session is searching for other institutions' data (step 7).
On branch `access-guidance` (set up in 90a2d0f), not pushed. Next: the engine plan.

<details>
<summary>Steps (10 left)</summary>

1. Engine plan: map the wireframe's engine onto the 1.2.5 Access engine (what is reused, what is new); Greg OKs it.
2. Hand-built test cases from the charter, one per idea, written first as the spec.
3. Engine: a route's starting facts for each watch (full slate, stranded, every-fix stranded, fewest moves).
4. Engine: narrowing, for sister sections together.
5. Engine: each spot's verdict, judged against every watch of a moved section, with new instructor clashes and swaps.
6. Engine: the from-scratch check after a drop; brute-force comparison and must-hold rules on random timetables.
7. Engine: speed and surprises on several institutions' real data.
8. The map: spots coloured during a drag, worked out in the background, legend and bar (wording approved by Greg).
9. The route panel: the ways in, the problem list, the trail on the undo history, and the ways out.
10. Greg's hand check, then a field test.

</details>

**Open questions:**
- Which of the wireframe's known gaps must close before the map ships?
- How to measure a watch's health beyond yes or no (the charter's one open question).

Notes: [guidance-in-app/NOTES.md](guidance-in-app/NOTES.md) · Charter:
[access-guidance-charter.md](../../designs/access-guidance/access-guidance-charter.md)

</details>

## Closed

None yet.
