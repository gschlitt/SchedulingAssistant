# Access guidance: trial ledger

**Not a release.** A trial kept in the ledger structure on its own branch (Greg, 2026-12-10). If Greg likes the result,
it is pulled into an eventual 1.2.6 branch and this entry moves to that release's ledger.
**Goal:** Access guidance as the charter describes it, in the app, with verdicts users can trust.
**MinimumVersionToWrite:** not asked yet (the charter stores nothing; ask before it joins a release).
**Updated:** 2026-12-10

## Work

<details>
<summary><b>Access guidance in the app: engine, map and route panel</b> · In progress · <b>ACTIVE</b></summary>

**Goal:** a user can start a route ("I need to move this", or "I want to fix this" on a watch's problem), see every drop
spot coloured by what it would leave, walk the route step by step in a panel, and trust that "nothing TermPoint checks
got worse" is true. Done means it is in the app, tested in the charter's four layers, hand-checked by Greg and
field-tested; then Greg decides whether it goes into 1.2.6.

**State:** The starting facts and narrowing are built and tested (five hand-built cases now run and pass; narrowing is
exact at any size). Next: each spot's verdict. A separate session is searching for other institutions' data (step 3).
On branch `access-guidance`: the starting facts are committed, narrowing is not; nothing pushed.

<details>
<summary>Steps (6 left)</summary>

1. Engine: each spot's verdict, judged against every watch of a moved section, with new instructor and room clashes
   and swaps.
2. Engine: the from-scratch check after a drop; brute-force comparison and must-hold rules on random timetables.
3. Engine: speed and surprises on several institutions' real data.
4. The map: spots coloured during a drag, worked out in the background, legend and bar (wording approved by Greg).
5. The route panel: the ways in, the problem list with a narrowing's "Why", the trail on the undo history, and the
   ways out.
6. Greg's hand check, then a field test.

</details>

**Open questions:**
- How to measure a watch's health beyond yes or no (the charter's one open question).

Notes, with the engine plan: [guidance-in-app/NOTES.md](guidance-in-app/NOTES.md) · Charter:
[access-guidance-charter.md](../../designs/access-guidance/access-guidance-charter.md)

</details>

## Closed

None yet.
