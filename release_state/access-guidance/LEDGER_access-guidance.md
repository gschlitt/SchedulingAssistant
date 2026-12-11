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

**State:** Decided 2026-12-11 and in the charter: a typical signup decides harm, vulnerable shapes are quiet notes, the
worst order isn't built; problem names and the checkbox tooltip settled from a range wireframe. Next: the engine step.
Trial code, docs and wireframe uncommitted. On branch `access-guidance`.

<details>
<summary>Steps (7 left)</summary>

1. Engine: the watch checkbox and size, the overage setting; seats with all programs together (fewest extra seats;
   a typical signup's students left without a week); exact fit as a quiet note, and the note from outside the watch;
   without numbers, even-share checks marked as such. Solver (for the seat LP) in the desktop build only.
2. Demo data: UBC "Time varies" sections imported with no time, or their watches set aside in the real-data tests.
3. Engine: the from-scratch check after a drop; brute-force comparison and must-hold rules on random timetables.
4. Engine: speed and surprises on several institutions' real data.
5. The map: spots coloured during a drag, worked out in the background, legend and bar (wording approved by Greg).
6. The route panel: the ways in, the problem list with a narrowing's "Why", the trail on the undo history, and the
   ways out.
7. Greg's hand check, then a field test.

</details>

**Open questions:**
- Are "Reserve Codes" numbers reserved seats? If so, the seat check should use them.
- Other institutions' data: which candidates did the search session find, and which does Greg pick?

Notes, with the engine plan: [guidance-in-app/NOTES.md](guidance-in-app/NOTES.md) · Charter:
[access-guidance-charter.md](../../designs/access-guidance/access-guidance-charter.md)

</details>

## Closed

None yet.
