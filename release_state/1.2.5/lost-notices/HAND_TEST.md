# Lost notices: hand test

Checks pin and yield and the What's new fix in the real app. About 15 minutes. Item notes: [NOTES.md](NOTES.md).

## Set-up (done 2026-12-03)

- **Test databases** (local copies of MATHSTAT-TT.db, nothing shared):
  - `C:\temp\lost-notices\Licensed\LN-Licensed.db`, with a licence that expires 2027-07-01.
  - `C:\temp\lost-notices\Trial\LN-Trial.db`, with no licence.
- **VS launch profiles** (in the Debug target dropdown; local file, not tracked). Each fakes the licensing date:
  - `TermPoint`: today.
  - `LN1 trial countdown (2026-11-15)`: about 12 days left in the trial.
  - `LN2 trial ended (2026-12-15)`: the trial is over.
  - `LN3 expired licence (2027-07-10)`: the licence is past its expiry.
- **Scripts** (run them in your own PowerShell with TermPoint closed):
  - `C:\temp\lost-notices\reset-whats-new.ps1` makes the 1.2.4 What's new unseen again and prints your trial start.
    The fake dates assume the trial started 2026-10-28; if it prints another date, tell Claude.
  - `C:\temp\lost-notices\show-whats-new-state.ps1` prints `LastAcknowledgedVersion`.
- **Raising an error:** Ctrl+Shift+E (Debug builds) logs a fake error, which shows in the red banner. It also empties
  the grid until it reloads; switching semester brings it back.

Before you start: close the TermPoint that is running now (it is the old build), then run from VS so the new code is
built.

## A. Trial countdown hides What's new until it shows (WN1)

1. Run `reset-whats-new.ps1`. Start the `LN1` profile and open `LN-Trial.db`.
2. Expect the trial countdown in the banner, with a close button. What's new is waiting behind it.
3. Close TermPoint **without** closing the banner. Run `show-whats-new-state.ps1`: expect `1.2.3.0` (not seen yet).
4. Start `LN1` again. Close the countdown: What's new shows. Close TermPoint.
5. `show-whats-new-state.ps1`: expect `1.2.4`. Start `LN1` once more: only the countdown, no What's new.

## B. Trial ended: everything else goes in front

1. Run `reset-whats-new.ps1`. Start the `LN2` profile and open `LN-Trial.db`.
2. Expect What's new first. Close it: "Your trial has ended. Editing is disabled." shows, with **no** close button.
3. Press Ctrl+Shift+E: the red error takes the banner. Close it: the trial-ended notice comes back.
4. Press Ctrl+Shift+E twice: two errors, one after the other, then the trial-ended notice again.

## C. Expired licence: same as B

1. Start the `LN3` profile and open `LN-Licensed.db`.
2. Expect "Your license has expired. Editing is disabled.", with no close button.
3. Ctrl+Shift+E: the error takes the banner; close it and the expired notice returns.

## D. Licensed: nothing changes

1. Start the `TermPoint` profile and open `LN-Licensed.db`.
2. No licence notice. Ctrl+Shift+E: the error shows; close it and the banner goes away.

## Not covered by hand

- The "You can keep working until you close TermPoint" notices need the date to change while TermPoint is open,
  which the fake date can't do. They are pinned the same way as B and C; the unit tests cover them.
- The two-hour unsaved-work notice takes two hours; it goes in front of a pinned notice like the error in B.

## Clean-up

Delete `C:\temp\lost-notices` and remove the three `LN` profiles from `src\TermPoint\Properties\launchSettings.json`.
Your real `LastAcknowledgedVersion` ends at `1.2.4` or `1.2.4.0`, where it was before.
