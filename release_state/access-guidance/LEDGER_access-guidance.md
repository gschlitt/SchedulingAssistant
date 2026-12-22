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

**State:** On branch access-guidance, committed and pushed. In the app: drag first with coloured watch rows, watch settings,
the watch's line with both students figures ("470 (410) students", or a red note), a faster seat solver, and no more
minutes-long stall after a drop (usual wait 0.3 s, worst 3.4 s, by probe). Today's work has not been seen on screen.

<details>
<summary>Steps (5 left)</summary>

1. The watch's line, both figures: Greg's eye pass on GT (UVic's watches share no capped sections, so nothing shows there).
2. Route panel, the rest: the overage setting, the problem list with its "Why", options ranked by reach (slow for
   seat harms, so in the background), the trail and the ways out, the "since you started" summary and putting it all back; draft wording approved.
3. Charter: rewrite the ranks and what guidance is for (effect of a move, drag first, "Also fix", seats as students).
4. Greg's usability check goes on alongside.
5. Greg's hand check, then a field test.

</details>

**Open questions:**
- Wording drafts to approve (item notes): the rows by the pointer and their small line, "Counting seats…", "No seat limit" and its hover, the drag box's students figure.
- After a drop the bar got wrong, the line says "the map didn't show this": what should it say now there is no map?
- Early-stopped signups stop against the harm line (built): the bad-year figure now rests on the first 20 runs and nothing shows it; what should it rest on?
- Signups: most simulated losses come from outside students filling every part exactly (the watch's own choices lose 0-5): keep assuming every course fills?
- Signups: does a student register in one sitting (now), or a course at a time with others in between, late students taking whatever fits? Decide by comparing both on UVic's moves.
- Seats: harms still count the fewest extra seats; the watch's figure counts students seated (Greg, 2026-12-21). Should harms switch to students too?
- The students hovers say "at or below capacity", but the figures count overage seats when an overage is set: reword then?
- Are "Reserve Codes" numbers reserved seats? If so, the seat check should use them.
- Should Boise Nursing (CSV only) be imported as a fifth school, and are real legal times wanted for GT, UofT, UVic?
- The brute-force check leaves registration risk and exposure notes to the after-drop check: is that enough?
- Should seat shortages be offered in "Also fix", and should "Done" or a save end a route?
- A route with no legal start times for the meeting's length shows nothing and no word why: what should the bar say?
- Should a pattern move to other days (the stored day patterns, e.g. MWF to TR)? Held until pattern maps are tried.

Notes, with the engine plan: [guidance-in-app/NOTES.md](guidance-in-app/NOTES.md) · Charter:
[access-guidance-charter.md](../../designs/access-guidance/access-guidance-charter.md)

</details>

## Closed

None yet.
