# Week ranges in Custom frequency: item notes

Ledger: [RELEASE_1.2.5.md](../RELEASE_1.2.5.md). No design doc (small enhancement and bug fix; design and wording
approved in session by Greg, 2026-11-29).

<details>
<summary>Files to read first</summary>

- `Services/ScheduleText.cs`: `ParseWeekList` (the syntax, the messages, why ranges are stored spelled out),
  `FormatWeekList` (ranges for display), `WeekListHelp` (hover help).
- `Models/SectionDaySchedule.cs`: `LastWeek` (18), `DisplayFrequency` / `FormatFrequency` (every display goes through these).
- `ViewModels/Management/SectionMeetingViewModel.cs`: `CustomWeeksError` (when the message shows), `CheckCustomWeeks`,
  `CommitCustomWeeksCommand`, `LoadFrequency`.
- `ViewModels/Management/MeetingTimeValidator.cs`: Apply refuses blank or wrong Custom weeks (both editors).
- The weeks box in `Views/Management/SectionListView.axaml` and `MeetingListView.axaml` (width pinned to the Frequency ComboBox).
- Tests: `ScheduleTextTests`, `SectionMeetingCustomWeeksTests`, `SectionImportMeetingRulesTests`, `SectionImportWarningTests`.

</details>

<details>
<summary>Decisions and why</summary>

- Greg, 2026-11-29: syntax is a comma list of weeks (3), ranges (1-5) and open ranges (8+), mixable; overlaps merge
  (the old "Duplicate week numbers" error is gone). Weeks 1 to 18.
- Stored spelled out ("1,2,3,4,5"; "8+" as 8..18), shown with ranges. Why: 1.2.4 and older read only plain lists; a
  stored "1-5" would show an error there, miss conflicts, and be saved back as weekly. So `MinimumVersionToWrite`: No.
- "8+" means week 8 to `LastWeek` (18), the same term length odd/even already assume; so "8-18" reopens as "8+".
- Bug fixed (was in every version with Custom): blank or invalid Custom weeks were saved silently as weekly. Apply now
  refuses, with the message under the box and in the editor's banner.
- The message under the box appears when the box is left (or on Apply), and while typing is only cleared, never set:
  so choosing Custom doesn't nag, and the line doesn't come and go per keystroke.
- Imports (Files → Import Sections, shared-schedule CSVs) accept the same forms; weeks past 18 are now rejected
  (shared-schedule rows: treated as weekly with a warning, as before for bad values). Exports stay spelled out, so
  older versions can read them.
- Approved wording (Greg, 2026-11-29): hover help and the five messages, pinned in `ScheduleTextTests`.

</details>

<details>
<summary>How this was found</summary>

- Greg saw the section editor jump and the weeks box lose focus while typing. Cause: the "Faster section list"
  (virtualized) setting; with it off the box behaves. That is the Avalonia list-jump bug (see
  [avalonia-list-jump-bug/NOTES.md](../avalonia-list-jump-bug/NOTES.md)); this item only removed the box's own
  layout churn (unwrapped message widening the shared column, message toggling per keystroke).

</details>

<details>
<summary>Technical issues</summary>

- The import "isn't a frequency" message (for text like "fortnightly") still says "week numbers like 1,6,7"; it does
  not mention ranges. Changing it needs Greg's wording approval.
- Not yet seen in the app: hover help, message placement, and that the weeks box no longer widens the row.

</details>
