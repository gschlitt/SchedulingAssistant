# Notices lost behind licence banners: item notes

Ledger: [RELEASE_1.2.5.md](../RELEASE_1.2.5.md). Design doc: none yet (a small design if the banner is restructured).

<details>
<summary>Files to read first</summary>

- `src/TermPoint/Services/AppNotificationService.cs`: one banner slot, a normal queue and a low-priority queue; `EnqueueUnseenAnnouncements` (~line 172) sets `LastAcknowledgedVersion` when it queues, not when shown.
- `src/TermPoint/Licensing/LicenseNotices.cs`: `ForOpen` and `ForDailyCheck`; expired, trial-ended and the "keep working" notices are `IsDismissable = false`.
- `src/TermPoint/MainWindow.axaml.cs` ~lines 735-765: the order notices are enqueued at startup (recovered-lock info, licence notice, then announcements).
- `src/TermPoint/Services/AppNotification.cs`: `IsDismissable`, `AutoDismissAfter`, `IsLowPriority`.

</details>

<details>
<summary>Decisions and why</summary>

- Greg (2026-11-16): add WN1 to 1.2.5 together with a concern that the trial advisory banner may hide other notifications.
- Greg (2026-12-03): **pin and yield.** A notice that cannot be closed stays in the one banner but gives way to every other notice, announcements included, and comes back once they are closed. A newer pinned notice replaces the older one. No new wording, no `.axaml` change. Rejected: a separate licence strip (an `.axaml` change and more screen space).
- 2026-12-03: an announcement counts as seen once it has been shown (became the current banner), not when queued. Each shown announcement advances `LastAcknowledgedVersion` to its own version; with nothing unseen, the pointer moves to the running version as before.

</details>

<details>
<summary>Build (2026-12-03)</summary>

- All in `AppNotificationService`: a `_pinned` field (shown when nothing else is; any dismissable notice takes the banner from it; `Dismiss` is a no-op on it), and `_announcementVersions` (each announcement acknowledges its own version when it becomes `Current`, through the `AcknowledgeVersion` seam tests replace). Doc comments carry the rationale.
- Tests: `Pinned_*`, `Announcement*` in `AppNotificationServiceTests`. Both compile checks pass; notification, licence and announcement tests pass (119). Full suite passed 2026-12-03: 5421 passed, 0 failed, 126 skipped (the expected local-DB and harness skips).
- `MinimumVersionToWrite`: **No** for this item. Only the local settings file changes (when `LastAcknowledgedVersion` moves), nothing in the database.
- Hand check PASSED (Greg, 2026-12-03), all four parts of [HAND_TEST.md](HAND_TEST.md); test databases and launch profiles removed afterwards. What it checked: expired or trial-ended database, then force an error (or wait for the two-hour notice on a "keep working" session) and see it take the banner and the licence notice return; on a trial, leave the countdown open and close TermPoint, then reopen: What's new must still come.

</details>

<details>
<summary>Dead ends</summary>

None yet.

</details>

<details>
<summary>Technical issues</summary>

- WN1 (backlog text, seen on TPW10, Store 1.2.3 to 1.2.4 flight, 2026-11-13): announcements are marked seen when queued and are low priority, so a trial countdown at startup hid them; after TermPoint closed they never came back. Expired and trial-ended notices cannot be dismissed, so those users never see them; an expiring licence's notice can hide them too. Licensed departments with no notice are fine. Fix: advance `LastAcknowledgedVersion` only once an announcement has been displayed or dismissed.
- Related, from reading the code only: a normal-priority undismissable notice stays `Current`; later normal notices go to the queue behind it. Not checked whether the trial countdown itself is dismissable, nor whether errors and lock or save warnings use this banner. Reproduce before designing.
- **Step 1 result (2026-12-03), reproduced with two scratch unit tests against the real `AppNotificationService` and `LicenseNotices` (deleted afterwards; step 4 writes the real ones):**
  - Trial countdown and expiring-licence notices ARE dismissable (default `IsDismissable = true`); the announcement shows once the user closes the countdown. WN1 needs only that the user never closes it in that session: the pointer was already advanced at queue time.
  - Expired, trial-ended and both daily-check "keep working until you close TermPoint" notices are NOT dismissable, normal priority. Behind them, forever for the session: every logged error (`IAppLogger.ErrorLogged` → banner), the two-hour unsaved-work notice, and all announcements.
  - Worst case is the "keep working" notice: the session can still edit, so a save-related error or the two-hour unsaved reminder is hidden while there is unsaved work. Expired / trial-ended sessions are read-only, so only errors and announcements are lost there.
  - Who uses the banner (all producers): logged errors, the two-hour unsaved notice (`MainWindowViewModel.ScheduleReminder`), the reclaimed-lock info (8 s auto-dismiss), licence notices at open and from `LicenseWatcher`, announcements. Save errors and save conflicts have their own banners on `MainWindowViewModel` (`SaveErrorMessage`, `HasSaveConflict`), outside this queue, so they are never hidden by a licence notice; lock loss goes through `SessionLifecycle`. So "a save-related error hidden" above means only errors that reach `LogError`.
  - The service is rebuilt with the DI container on every database switch, so the queue starts empty per database; announcements are not re-queued then because the pointer has already moved.

</details>
