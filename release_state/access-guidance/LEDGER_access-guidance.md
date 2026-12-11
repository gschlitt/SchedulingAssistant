# Access guidance: trial ledger

**Not a release.** A trial kept in the ledger structure on its own branch (Greg, 2026-12-10). If Greg likes the result,
it is pulled into an eventual 1.2.6 branch and this entry moves to that release's ledger.
**Goal:** Access guidance as the charter describes it, in the app, with verdicts users can trust.
**MinimumVersionToWrite:** not asked yet (the charter stores nothing; ask before it joins a release).
**Updated:** 2026-12-11

## Work

<details>
<summary><b>Access guidance in the app: engine, map and route panel</b> · In progress · <b>ACTIVE</b></summary>

**Goal:** a user can start a route ("I need to move this", or "I want to fix this" on a watch's problem), see every drop
spot coloured by what it would leave, walk the route step by step in a panel, and trust that "nothing TermPoint checks
got worse" is true. Done means it is in the app, tested in the charter's four layers, hand-checked by Greg and
field-tested; then Greg decides whether it goes into 1.2.6.

**State:** Starting facts, narrowing and spot verdicts are built, tested and committed; nothing is broken or failing.
Registration safety (students choosing their own sections) is worked out in graph terms, with proofs, in the notes.
Next: discuss with Greg which of its checks to build. On branch `access-guidance`.

<details>
<summary>Steps (7 left)</summary>

1. With Greg: decide which registration-safety checks to build, from the proposal in the notes.
2. Engine: the checks decided, starting with "exact fit and shared" (Greg's two drawings as a hand-built case).
3. Engine: the from-scratch check after a drop; brute-force comparison and must-hold rules on random timetables.
4. Engine: speed and surprises on several institutions' real data, including how often registration safety is undecided.
5. The map: spots coloured during a drag, worked out in the background, legend and bar (wording approved by Greg).
6. The route panel: the ways in, the problem list with a narrowing's "Why", the trail on the undo history, and the
   ways out.
7. Greg's hand check, then a field test.

</details>

**Open questions:**
- Registration safety: which checks to build (proposal in the notes).
- How to measure a watch's health beyond yes or no (the charter's one open question; proposal in the notes).
- Exact fit and shared: shown as a note or as a problem?
- Registration safety matters only when students choose their own sections: how does TermPoint know which a department
  uses?
- Other institutions' data: which candidates did the search session find, and which does Greg pick?

Notes, with the engine plan: [guidance-in-app/NOTES.md](guidance-in-app/NOTES.md) · Charter:
[access-guidance-charter.md](../../designs/access-guidance/access-guidance-charter.md)

</details>

## Closed

None yet.
