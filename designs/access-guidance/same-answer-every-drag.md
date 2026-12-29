# The same answer in every drag

**Status:** approved by Greg and built 2026-12-28; not yet seen in the running app. Mock-up:
[drag-box-r1.html](../wireframes/drag-box-r1.html).

## What it is for

Greg, 2026-12-28, on the practice database: moving CHEM102 A01 to Tuesday creates a registration risk, and the drag gave no
red dot. The Access panel named the risk only after the drop.

**Today.** Bob picks up CHEM102 A01 and holds it over Tuesday 08:30. The box says "still 80 students" with a yellow dot, so
Bob drops it. About 3 of 78 students could now be left without a full slate. Had Bob started from "I need to move this",
the same place would have shown a red dot and said so.

**With this design.** The box says it either way, while Bob still holds the meeting.

The plain box is not wrong about what it counts, but it never looks at registration risk and doesn't say so. In all ten drags
of the practice checklist it shows a yellow dot: four of them make the risk worse, four make it better, one changes nothing and
one can't be checked.

## What changes for the user

1. **Every drag shows the same box**, with the same checks: stranded sections, bottlenecks, clashes, seats, registration risk.
2. **No green check in a plain drag.** The check means "fixes the problem you set out to fix", and none was set. Something
   that gets better has a green dot.
3. **Yellow only when every check has run.** Until then a watch with nothing found is grey: "No change so far". A red dot
   shows as soon as something is found.
4. **A drop never waits.** Bob can drop on a grey dot; the check stops and the move is saved as today.
5. **Nothing opens after the drop.** No panel, no route, no question. The panel lists new problems, as it does now.
6. **Watches with no change share one line:** "No change: ELEC-Y3, CIVE-Y3".
7. **The students figure stays, when it changes:** "would hold 452 students (470 now)". Left out when the row already says how many
   students have seats. A route's box gains it too: today it says "No change" when a watch holds fewer students but still meets its goal.
8. **What only the plain box says today is kept:** every slate would use one section, every slate would mix campuses, a watch without a
   full slate gets closer to one or further from it.

A section in no watch shows no box, as today. The browser demo keeps today's box (see "Risks").

## What "I need to move this" is then for

Keeping track, not showing more:

| | Any drag | "I need to move this" |
|---|---|---|
| What this place would do | Yes | Yes |
| Compared with | The timetable now | The timetable now and where the route started |
| Green check for what you set out to fix | No | Yes, for what "Also fix" ticks |
| The moves so far and their net effect, in the panel | No | Yes |
| Back out one move, or all | Undo only | Yes |
| Says what is left to do, and when it is done | No | Yes |

The charter's "a plain drag starts nothing and opens no guidance" stays true and gets one sentence: the box by the pointer says the
same in every drag.

## Can we afford it?

Mostly yes. Measured 2026-12-28 on this 4-core machine (Debug build, every watch's box ticked, each goal as high as its seats allow,
random sections and places). All of it runs in the background.

| Median / 9 in 10 within / worst | UVic | Georgia Tech | Toronto |
|---|---|---|---|
| Getting ready, on picking up | 0.6 / 0.6 / 0.8 s | 1.0 / 1.0 / 1.1 s | 1.3 / 1.5 / 1.5 s |
| Stranded, bottlenecks, clashes | 3 / 19 / 320 ms | 15 / 46 / 53 ms | 9 / 43 / 256 ms |
| Seats | 22 / 39 / 87 ms | 44 / 63 / 89 ms | 42 / 187 / 201 ms |
| Registration risk, first place | 0.07 / 0.3 / 1.2 s | 0.1 / 0.2 / 5.6 s | 0.5 / 12 / 12 s |
| Registration risk, later places | 0.01 / 0.2 / 3.3 s | 0.1 / 0.1 / 5.0 s | 0.2 / 7.8 / 8.8 s |

(Places tried: 124, 79 and 20. Toronto's figures rest on 5 drags only.)

So on most drags the last dot settles within a second or two of picking up. Toronto's big first year can stay grey for about
12 s; the slow places are those close to the line between "worse" and "not worse", which need more simulated registrations.

**An optimised build, as the Store version is, halves that:** Toronto's four slowest places took 1.8 to 6.6 s instead of 4.3 to 14.7 s, with
about a third of the machine busy with other programs.

## How it is built

- **One engine.** A plain drag uses what a route uses (`RouteSession`, `SpotJudge` in stages), without a route: nothing is shown in the
  panel and nothing is remembered after the drop. One piece of code runs the stages for both, taken out of `GuidanceRouteViewModel.HoverInStagesAsync`.
- **One box.** `GuidanceText.PlaceRows` makes the rows for both; the second branch of `ScheduleGridView.UpdateDragAccessBox` goes.
- **Getting ready** happens on picking up, and is kept for that section until the timetable changes. If that second
  annoys in use, a later step does it in the background after each save.
- **While getting ready**, today's quick check still answers at once: a loss it finds is red straight away, anything else is grey.
- **Stopping.** The signup comparison (`TypicalSignup.Compare`) looks at the cancel between batches (before this it ran to its end, on
  every core). Measured on Toronto: stopped within 0.25 s, 0.11 s in an optimised build. The runs already made stay good.

## Risks

- **Data:** none new. Nothing is saved and the save path is not touched, so `MinimumVersionToWrite` needs nothing.
- **Speed after a drop:** a check still running competes with the save's own recount. The fix under "Stopping" comes first.
- **The browser demo** has one thread, so these checks would freeze it. It keeps today's quick box.
- **Two answers at once:** the box and the panel must agree after the drop. The practice drags test it.

## Tests

- Every practice drag gives the same row held plainly and on a route (a green check on a route is a green dot plainly).
- A drop during a check saves at once, and the check stops.
- After a plain drop there is no route, no panel page opened and no step listed.
- By hand: the checklist's drags as plain drags, then a slow one on Toronto ENG-Y1 (CIV100H1 LEC0107 to Monday 08:30).

## Questions for Greg (answered 2026-12-28 by "build it" as recommended: fold; stay grey; not in this piece)

1. The folded "No change: …" line: fine, or a row for each watch as today?
2. Toronto's slow places: is staying grey for up to about 12 s fine, or should the box stop at a limit and say it couldn't tell?
3. Should a drag also warn of an instructor or room clash when no watch covers the section? Recommended: not in this piece.

New wording: "No change: ELEC-Y3, CIVE-Y3" and, while checking, "No change so far: …" (approved with this design). Still a draft: "Couldn't
work this out." when a check fails in a plain drag. The rest was on screen before, some of it still marked draft.
