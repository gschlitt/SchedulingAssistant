# Access guidance: trial ledger

**Not a release.** A trial kept in the ledger structure on its own branch (Greg, 2026-12-10). If Greg likes the result,
it is pulled into an eventual 1.2.6 branch and this entry moves to that release's ledger.
**Goal:** Access guidance as the charter describes it, in the app, with verdicts users can trust.
**MinimumVersionToWrite:** not asked yet (the charter stores nothing; ask before it joins a release).
**Updated:** 2026-12-11

## Work

<details>
<summary><b>Access guidance in the app: engine, map and route panel</b> · Waiting on Greg · <b>ACTIVE</b></summary>

**Goal:** a user can start a route ("I need to move this", or "I want to fix this" on a watch's problem), see every drop
spot coloured by what it would leave, walk the route step by step in a panel, and trust that "nothing TermPoint checks
got worse" is true. Done means it is in the app, tested in the charter's four layers, hand-checked by Greg and
field-tested; then Greg decides whether it goes into 1.2.6.

**State:** Exact fit and shared is built and tested; a trial run showed the full registration test is fast on UBC data.
Decided (charter, 2026-12-11): a "Students choose their own sections" checkbox on each watch, unticked by default, and
no "time varies" option. Waiting on Greg: the go-ahead to build them. Nothing failing. On branch `access-guidance`.

<details>
<summary>Steps (8 left)</summary>

1. With Greg: go-ahead for the checkbox and both measures, with the solver library in the app.
2. Engine: the watch checkbox; unticked, the stretch measure (how much bigger sections must be); ticked, exact fit and
   the students-lost measure.
3. Demo data: UBC "Time varies" sections imported with no time, or their watches set aside in the real-data tests.
4. Engine: the from-scratch check after a drop; brute-force comparison and must-hold rules on random timetables.
5. Engine: speed and surprises on several institutions' real data.
6. The map: spots coloured during a drag, worked out in the background, legend and bar (wording approved by Greg).
7. The route panel: the ways in, the problem list with a narrowing's "Why", the trail on the undo history, and the
   ways out.
8. Greg's hand check, then a field test.

</details>

**Open questions:**
- How to measure a watch's health beyond yes or no (candidates in the charter, by the new checkbox).
- When students choose: judge moves by the worst signup order (exact) or the typical one (simulated)?
- Other institutions' data: which candidates did the search session find, and which does Greg pick?

Notes, with the engine plan: [guidance-in-app/NOTES.md](guidance-in-app/NOTES.md) · Charter:
[access-guidance-charter.md](../../designs/access-guidance/access-guidance-charter.md)

</details>

## Closed

None yet.
