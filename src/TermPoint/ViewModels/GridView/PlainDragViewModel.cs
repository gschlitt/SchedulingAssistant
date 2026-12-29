using CommunityToolkit.Mvvm.ComponentModel;
using TermPoint.Data.Repositories;
using TermPoint.Models;
using TermPoint.Services.Access;
using TermPoint.Services.Access.Guidance;
using TermPoint.ViewModels.Access;

namespace TermPoint.ViewModels.GridView;

/// <summary>
/// What the box by the pointer says while a meeting is dragged with no route on. It is the same answer, from the same
/// engine and in the same words, as on a route ("I need to move this"; <see cref="GuidanceRouteViewModel"/>): a route adds
/// keeping track (the steps, the way back, "Done"), it does not decide what a drag shows (Greg, 2026-12-28; design
/// <c>designs/access-guidance/same-answer-every-drag.md</c>). Nothing was set out to be fixed, so there is no green check.
///
/// <para><b>Nothing waits for it.</b> Everything runs on the thread pool; a drop stops it and saves as always, and nothing
/// opens or is remembered afterwards. Only the newest place's answer is shown.</para>
///
/// <para><b>Getting ready.</b> The engine needs about a second per section (<see cref="RouteSession.Warm"/>), done when a
/// section is first dragged and kept until the timetable changes or another section is dragged. Until then the
/// quick check (<see cref="AccessChanges.WhatIf"/>, a few milliseconds) shows a watch that would lose access in red at
/// once; the rest stays "Working this out…", never yellow.</para>
///
/// <para><b>The browser demo</b> has a single thread, which these checks would freeze: it shows the quick check's lines
/// only.</para>
/// </summary>
/// <param name="accessState">The app's access results.</param>
/// <param name="instructorRepo">Names instructors in clash rows.</param>
/// <param name="roomRepo">Names rooms in clash rows.</param>
/// <param name="quickOnly">Whether only the quick check runs; null: only in the browser. For tests.</param>
public sealed partial class PlainDragViewModel(AccessState accessState, IInstructorRepository instructorRepo, IRoomRepository roomRepo,
    bool? quickOnly = null) : ObservableObject
{
    /// <summary>The engine made ready for one section of one timetable.</summary>
    /// <param name="Saved">The timetable; it is replaced as a whole when anything changes, so being the same object means still current.</param>
    /// <param name="SectionId">The section.</param>
    /// <param name="Names">The names the rows use.</param>
    /// <param name="Session">The engine, once ready.</param>
    private sealed record Ready(SemesterAccess Saved, string SectionId, GuidanceNames Names, Task<RouteSession> Session);

    private readonly bool _quickOnly = quickOnly ?? OperatingSystem.IsBrowser();
    private readonly Dictionary<string, PlaceAnswer> _answers = new(StringComparer.Ordinal);
    private Ready? _ready;
    private IReadOnlyList<SectionDaySchedule>? _asked;
    private CancellationTokenSource? _cancel;

    /// <summary>The rows of the box, marked by <see cref="PlaceLook"/>; empty when no watch covers the section or nothing is held.</summary>
    [ObservableProperty] private IReadOnlyList<PlaceRow> _rows = [];

    /// <summary>The small line under <see cref="Rows"/>: what is still being worked out; null for nothing.</summary>
    [ObservableProperty] private string? _line;

    /// <summary>Whether any row is red (the box gets the attention border).</summary>
    public bool IsBad => Rows.Any(r => r.IsWorse);

    /// <summary>
    /// The held meeting is over a place: works out what a drop there would do and shows it as it comes. Asking again for the
    /// same place does nothing.
    /// </summary>
    /// <param name="sectionId">The held section.</param>
    /// <param name="meetingIndex">The held meeting's index.</param>
    /// <param name="schedule">The section's whole schedule after the drop; null when a drop here would change nothing or be refused.</param>
    public void Hover(string sectionId, int meetingIndex, IReadOnlyList<SectionDaySchedule>? schedule)
    {
        if (schedule is not null && _asked is not null && KeyOf(schedule) == KeyOf(_asked)) return;
        Cancel();
        _asked = schedule;
        if (schedule is null || (uint)meetingIndex >= (uint)schedule.Count) { Show([], null); return; }
        try
        {
            var saved = accessState.Current.Semesters.Values.FirstOrDefault(s => s.Inputs.Sections.Any(x => x.Id == sectionId));
            var section = saved?.Inputs.Sections.First(x => x.Id == sectionId);
            var watchIds = saved?.Watches.Where(w => w.Watch.Covers(section!)).Select(w => w.Tag.Id).ToList();
            if (saved is null || watchIds is not { Count: > 0 }) { Show([], null); return; }

            var cancel = _cancel = new CancellationTokenSource();
            _ = _quickOnly
                ? RunQuickAsync(saved, sectionId, schedule, cancel.Token)
                : RunAsync(ReadyFor(saved, sectionId, meetingIndex), meetingIndex, schedule, watchIds, cancel.Token);
        }
        catch (Exception ex)
        {
            App.Logger.LogError(ex, "PlainDragViewModel.Hover");
            Show([], null);
        }
    }

    /// <summary>The drag ended (dropped or cancelled): stops the checks and empties the box.</summary>
    public void End()
    {
        Cancel();
        _asked = null;
        Show([], null);
    }

    /// <summary>
    /// The engine for a section of a timetable: the one kept, or a new one, whose first work starts now. The meeting only
    /// names the problem the engine expects; with nothing ticked to fix it changes no row, so one engine serves every
    /// meeting of the section.
    /// </summary>
    private Ready ReadyFor(SemesterAccess saved, string sectionId, int meetingIndex)
    {
        if (_ready is { } kept && ReferenceEquals(kept.Saved, saved) && kept.SectionId == sectionId && !kept.Session.IsFaulted) return kept;
        _answers.Clear();
        return _ready = new Ready(saved, sectionId, GuidanceRouteViewModel.NamesOf(saved, instructorRepo, roomRepo), Task.Run(() =>
        {
            var session = RouteSession.Start(saved.Inputs, saved.Watches.Select(w => w.Watch).ToList(), sectionId, meetingIndex,
                PlacementGrid.Weekdays([]));   // the legal start times only list places, and none are listed here
            session.Warm();
            return session;
        }));
    }

    /// <summary>Shows what is known of a place, then works out the rest once the pointer rests there. Never throws: a failure is logged and said in the box.</summary>
    /// <param name="ready">The engine.</param>
    /// <param name="meetingIndex">The held meeting's index.</param>
    /// <param name="schedule">The section's schedule after the drop.</param>
    /// <param name="watchIds">The watches covering the section, to list.</param>
    /// <param name="cancel">Cancelled when the pointer moves on or the drag ends.</param>
    private async Task RunAsync(Ready ready, int meetingIndex, IReadOnlyList<SectionDaySchedule> schedule, IReadOnlyList<string> watchIds,
        CancellationToken cancel)
    {
        try
        {
            string key = KeyOf(schedule);
            bool wasReady = ready.Session.IsCompleted;
            var spot = new Spot(ready.SectionId, meetingIndex, schedule[meetingIndex].Day, schedule[meetingIndex].StartMinutes, schedule);
            if (_answers.TryGetValue(key, out var known)) ShowAnswer(await ready.Session, known);
            else Show([], GuidanceText.WorkingThisOut);
            if (cancel.IsCancellationRequested || known is { IsComplete: true }) return;

            if (!wasReady)
            {
                var losses = await Task.Run(() => PlaceNotes.WhatIf(ready.Saved, ready.SectionId, schedule, cancel) is var (_, changes)
                    ? GuidanceText.QuickLosses(changes, ready.Names) : []);
                if (cancel.IsCancellationRequested) return;
                if (!ready.Session.IsCompleted) Show(losses, GuidanceText.WorkingThisOut);
            }
            var session = await ready.Session;
            if (known is null && wasReady) await Task.Delay(GuidanceRouteViewModel.RestDelay, CancellationToken.None);
            if (cancel.IsCancellationRequested) return;
            // Read here, on the UI thread.
            var hosted = ready.Saved.Watches.ToDictionary(w => w.Tag.Id, w => accessState.HostedOf(ready.Saved.SemesterId, w.Tag.Id));
            await PlaceAnswer.WorkOutAsync(session, spot, known,
                token => PlaceNotes.Of(ready.Saved, ready.SectionId, schedule, hosted, token),
                answer =>
                {
                    if (ReferenceEquals(_ready, ready)) _answers[key] = answer;
                    ShowAnswer(session, answer);
                }, cancel);
        }
        catch (Exception ex)
        {
            App.Logger.LogError(ex, "PlainDragViewModel.RunAsync");
            if (!cancel.IsCancellationRequested) Show([], GuidanceText.FailedPlain);
        }

        void ShowAnswer(RouteSession session, PlaceAnswer answer)
        {
            if (cancel.IsCancellationRequested) return;
            Show(GuidanceText.PlaceRows(answer.Verdict, watchIds, session.Current, ready.Names, ready.SectionId,
                    GuidanceRouteViewModel.StatusIn(session), GuidanceRouteViewModel.NeedsGoalIn(session), answer.Notes ?? PlaceNotes.None,
                    stillChecking: !answer.IsComplete),
                GuidanceText.PlaceFooter(answer.Verdict, stillChecking: !answer.IsComplete));
        }
    }

    /// <summary>The browser demo's box: the quick check's lines, changed or not.</summary>
    /// <param name="saved">The timetable.</param>
    /// <param name="sectionId">The held section.</param>
    /// <param name="schedule">Its schedule after the drop.</param>
    /// <param name="cancel">Cancelled when the pointer moves on or the drag ends.</param>
    private async Task RunQuickAsync(SemesterAccess saved, string sectionId, IReadOnlyList<SectionDaySchedule> schedule, CancellationToken cancel)
    {
        try
        {
            var names = saved.Watches.ToDictionary(w => w.Tag.Id, w => w.Tag.Name);
            // No token on Task.Run: a cancelled check returns null rather than throwing (AccessChanges.WhatIf says why).
            var lines = await Task.Run(() => PlaceNotes.WhatIf(saved, sectionId, schedule, cancel) is var (view, changes)
                ? AccessText.WhatIfLines(view, changes, id => names[id]) : []);
            if (!cancel.IsCancellationRequested) Show(lines.Select(l => new PlaceRow(l.Look, l.Watch, l.Text)).ToList(), null);
        }
        catch (Exception ex)
        {
            App.Logger.LogError(ex, "PlainDragViewModel.RunQuickAsync");
        }
    }

    /// <summary>Cancels the checks in flight, if any.</summary>
    private void Cancel()
    {
        _cancel?.Cancel();
        _cancel = null;
    }

    /// <summary>Sets the box's contents.</summary>
    private void Show(IReadOnlyList<PlaceRow> rows, string? line)
    {
        if (rows.Count != 0 || Rows.Count != 0) Rows = rows;
        Line = line;
    }

    /// <summary>Tells a schedule's place from another's: the days, starts and lengths of its meetings.</summary>
    private static string KeyOf(IReadOnlyList<SectionDaySchedule> schedule) =>
        string.Join(";", schedule.Select(m => $"{m.Day} {m.StartMinutes} {m.DurationMinutes}"));
}
