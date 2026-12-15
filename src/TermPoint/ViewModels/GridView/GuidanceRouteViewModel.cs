using System.Collections.Concurrent;
using System.Diagnostics;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TermPoint.Data.Repositories;
using TermPoint.Models;
using TermPoint.Services;
using TermPoint.Services.Access;
using TermPoint.Services.Access.Guidance;
using TermPoint.ViewModels.Access;

namespace TermPoint.ViewModels.GridView;

/// <summary>How a spot of the drag map is drawn.</summary>
public enum SpotLook
{
    /// <summary>Not worked out yet: a faint outline.</summary>
    Pending,

    /// <summary>Fixes the problem and harms nothing (or a clean swap).</summary>
    Green,

    /// <summary>Worked out, and anything else.</summary>
    Yellow,
}

/// <summary>One line of the "Also fix" list: a problem of the moved section at the start, and whether the user ticked it.</summary>
public sealed partial class FixChoice : ObservableObject
{
    /// <summary>Creates a line, unticked (Greg, 2026-12-15: the user moving a section may not care about its problems).</summary>
    /// <param name="problem">The problem (one of <see cref="RouteStart.SectionProblems"/>).</param>
    /// <param name="text">What the line says, e.g. "Stranded: BMEG-Y2, BMEG230 L1C".</param>
    public FixChoice(RouteProblem problem, string text)
    {
        Problem = problem;
        Text = text;
    }

    /// <summary>The problem.</summary>
    public RouteProblem Problem { get; }

    /// <summary>What the line says.</summary>
    public string Text { get; }

    /// <summary>Whether the user ticked it: the route must then fix it too.</summary>
    [ObservableProperty] private bool _isChecked;
}

/// <summary>
/// The "I need to move this" route of the Schedule View (Access guidance, plain version for a usability check): a bar
/// under the grid with a heading and a status line, and a map of every spot one meeting could start at, outlined while
/// not worked out, then green or yellow as background work answers (the spot under the pointer first). The map is shown
/// for the meeting the route began with as soon as the route is ready, then for whichever meeting the user clicks or
/// drags (<see cref="ShowMap"/>); it stays up until a drag ends, the user clicks empty grid or presses Esc
/// (<see cref="HideMap"/>), as the wireframe's click on an option section did (Greg, 2026-12-15). A drop saves as today;
/// the route then works out the next problem in the background.
///
/// <para><b>Threads.</b> Everything the view reads (<see cref="IsActive"/>, <see cref="BarText"/>, <see cref="Spots"/>,
/// <see cref="SpotLooks"/>) is set on the UI thread, except <see cref="SpotLooks"/>, which one background worker fills
/// as answers come (a concurrent dictionary, so the view may read it at any time) and which is announced by
/// <see cref="SpotsChanged"/>, raised on the UI thread at most about every 60 ms. The judging itself is the pure
/// <see cref="RouteSession"/>. A failure in background work is logged, shows <see cref="GuidanceText.Failed"/> and leaves
/// the drag working as it does without a route.</para>
///
/// <para><b>Order of events.</b> A drag asks for its spots after any earlier drop has finished (<c>_pending</c>), and
/// before that, if the app's timetable no longer matches the route's (an edit or an undo since the last drop), the
/// session is rebased on it (<see cref="RouteSession.StillMatches"/>). After the drop's own save the app rebuilds its
/// inputs, which match, so the carried cache is kept.</para>
///
/// <para>Draft wording, see <see cref="GuidanceText"/>.</para>
/// </summary>
public sealed partial class GuidanceRouteViewModel : ObservableObject
{
    /// <summary>The least time between two announcements of changed spots.</summary>
    private static readonly TimeSpan FlushInterval = TimeSpan.FromMilliseconds(60);

    /// <summary>Weights a day's distance far above any distance in minutes when ordering spots by distance from the pointer.</summary>
    private const int MinutesPerDay = 24 * 60;

    private readonly AccessState _accessState;
    private readonly IInstructorRepository _instructorRepo;
    private readonly IRoomRepository _roomRepo;

    private RouteSession? _session;
    private string? _semesterId;
    private GuidanceNames _names = new(id => id, id => id, _ => string.Empty, _ => string.Empty);
    private int _generation;
    private Task _pending = Task.CompletedTask;
    private string _statusLine = string.Empty;
    private RouteStart? _choosingFor;
    private (string SectionId, int MeetingIndex, bool Alone)? _firstMap;
    private IReadOnlyList<int> _mapOtherDays = [];
    private IReadOnlyList<int> _mapPatternDays = [];
    private string _baseHeading = string.Empty;
    private string _alsoFixingText = string.Empty;

    private CancellationTokenSource? _dragCts;
    private CancellationTokenSource? _hoverCts;
    private string? _dragSectionId;
    private int _dragMeetingIndex;
    private bool _dragAlone;
    private (int Day, int Start)? _hovered;
    private volatile PointerSpot? _pointer;
    private readonly ConcurrentDictionary<(int Day, int Start), SpotVerdict> _verdicts = new();
    private long _lastFlush;
    private int _flushQueued;

    /// <summary>The spot under the pointer, read by the worker to judge it next.</summary>
    private sealed record PointerSpot(int Day, int Start);

    /// <summary>Creates the route's view model; no route is on until <see cref="Start"/>.</summary>
    /// <param name="accessState">The app's access results: the semester's timetable and watches, rebuilt after every save.</param>
    /// <param name="instructorRepo">Names instructors in clash sentences.</param>
    /// <param name="roomRepo">Names rooms in clash sentences.</param>
    public GuidanceRouteViewModel(AccessState accessState, IInstructorRepository instructorRepo, IRoomRepository roomRepo)
    {
        _accessState = accessState;
        _instructorRepo = instructorRepo;
        _roomRepo = roomRepo;
    }

    /// <summary>Whether a route is on: the bar shows and a drag draws the map.</summary>
    [ObservableProperty] private bool _isActive;

    /// <summary>The bar's heading, "Moving ENGR120 A01 (Mon 9:00)".</summary>
    [ObservableProperty] private string _heading = string.Empty;

    /// <summary>
    /// Whether the "Also fix" box is open: the route is set up but waits for the user to tick which of the section's
    /// problems to fix too, and press Start (or Cancel).
    /// </summary>
    [ObservableProperty] private bool _isChoosing;

    /// <summary>The lines of the "Also fix" box, unticked at first.</summary>
    public System.Collections.ObjectModel.ObservableCollection<FixChoice> Choices { get; } = [];

    /// <summary>The bar's status line: the route's state, or the verdict of the spot under the pointer while dragging.</summary>
    [ObservableProperty] private string _barText = string.Empty;

    /// <summary>The spots of the current drag (empty when none is held); read by the view when <see cref="SpotsChanged"/> is raised.</summary>
    public IReadOnlyList<Spot> Spots { get; private set; } = [];

    /// <summary>How each spot of <see cref="Spots"/> is drawn, by (stored day, start); a spot missing from it is <see cref="SpotLook.Pending"/>.</summary>
    public IReadOnlyDictionary<(int Day, int Start), SpotLook> SpotLooks => _looks;

    /// <summary>
    /// The colours of the map shown now. Each map gets a new table (<see cref="RunDragAsync"/>), and its workers write
    /// only into their own: a worker of the previous map that finishes just as the map changes cannot colour the new one.
    /// </summary>
    private volatile ConcurrentDictionary<(int Day, int Start), SpotLook> _looks = new();

    /// <summary>The length of the dragged meeting, so the view can give each spot its height.</summary>
    public int SpotDurationMinutes { get; private set; }

    /// <summary>Raised on the UI thread when <see cref="Spots"/> or <see cref="SpotLooks"/> changed: the view redraws the spot layer.</summary>
    public event Action? SpotsChanged;

    /// <summary>The name of a section as the grid tile shows it: its course code and section code.</summary>
    /// <param name="inputs">The timetable that knows the course.</param>
    /// <param name="section">The section.</param>
    /// <returns>For example "ENGR120 A01"; just the section code when the section has no course.</returns>
    public static string SectionName(AccessInputs inputs, Section section) =>
        HistoryText.Heading(section.CourseId is null ? null : inputs.CourseCode(section.CourseId), section.SectionCode);

    /// <summary>
    /// Starts a route for one meeting: shows the bar and, in the background, sets up the route and does the work the
    /// first spots need. A route already on is replaced.
    /// </summary>
    /// <param name="semester">The semester's access results (its saved timetable and watches).</param>
    /// <param name="sectionId">The section to move.</param>
    /// <param name="meetingIndex">The meeting's index.</param>
    /// <param name="legal">The academic year's legal start times; the spots are these on Monday to Friday.</param>
    /// <param name="heading">The bar's heading (<see cref="GuidanceText.Heading"/>).</param>
    /// <param name="moveAlone">
    /// Whether the route's first map moves the meeting alone (the default) or with every meeting of the section that
    /// starts at the same time, keeping their days (Alt held while right-clicking; Greg, 2026-12-15).
    /// </param>
    public void Start(SemesterAccess semester, string sectionId, int meetingIndex, IReadOnlyList<LegalStartTime> legal, string heading,
        bool moveAlone = true)
    {
        Stop();
        int generation = _generation;
        IsActive = true;
        _baseHeading = heading;
        _alsoFixingText = string.Empty;
        UpdateHeading();
        BarText = GuidanceText.WorkingThisOut;
        _semesterId = semester.SemesterId;
        _firstMap = (sectionId, meetingIndex, moveAlone);
        _names = BuildNames(semester);
        _ = StartAsync(generation, semester, sectionId, meetingIndex, legal);
    }

    /// <summary>Sets the route up on the thread pool, then shows the hint.</summary>
    private async Task StartAsync(int generation, SemesterAccess semester, string sectionId, int meetingIndex, IReadOnlyList<LegalStartTime> legal)
    {
        try
        {
            var watches = semester.Watches.Select(w => w.Watch).ToList();
            var route = await Task.Run(() =>
            {
                var section = semester.Inputs.Sections.First(s => s.Id == sectionId);
                var r = RouteStart.Begin(semester.Inputs, watches, RouteProblem.Declared(section, meetingIndex), PlacementGrid.Weekdays(legal));
                _ = r.SectionProblems;   // the facts at the start of the section's watches, off the UI thread
                return r;
            });
            if (generation != _generation) return;
            if (route.SectionProblems.Count == 0)
            {
                await BeginSessionAsync(generation, route);
                return;
            }
            Choices.Clear();
            foreach (var problem in route.SectionProblems) Choices.Add(new FixChoice(problem, GuidanceText.ProblemText(problem, _names)));
            _choosingFor = route;
            BarText = string.Empty;
            IsChoosing = true;
        }
        catch (Exception ex)
        {
            Fail(generation, ex, "GuidanceRouteViewModel.StartAsync");
        }
    }

    /// <summary>
    /// The "Also fix" box's Start: the route must also fix the ticked problems (none ticked: it only has to leave the
    /// time and make nothing worse). The heading says what was ticked.
    /// </summary>
    [RelayCommand]
    private void ConfirmChoices()
    {
        if (!IsChoosing || _choosingFor is not { } route) return;
        var ticked = Choices.Where(c => c.IsChecked).Select(c => c.Problem).ToList();
        IsChoosing = false;
        _choosingFor = null;
        _alsoFixingText = GuidanceText.AlsoFixing(ticked);
        UpdateHeading();
        BarText = GuidanceText.WorkingThisOut;
        _ = BeginSessionAsync(_generation, ticked.Count == 0 ? route : route.WithAlsoFix(ticked));
    }

    /// <summary>The "Also fix" box's Cancel: no route after all.</summary>
    [RelayCommand]
    private void CancelChoices() => Stop();

    /// <summary>Makes the route's session and does its first work on the thread pool, then shows the hint.</summary>
    /// <param name="generation">The route's generation; nothing is shown if it was stopped or replaced meanwhile.</param>
    /// <param name="route">The route, with the user's ticks.</param>
    /// <returns>A task that completes when the session is ready or the failure shown.</returns>
    private async Task BeginSessionAsync(int generation, RouteStart route)
    {
        try
        {
            var session = await Task.Run(() =>
            {
                var s = RouteSession.From(route);
                s.Warm();
                return s;
            });
            if (generation != _generation) return;
            _session = session;
            ShowStatus(GuidanceText.DragHint);
            // The meeting the route began with counts as clicked: its map shows without a drag.
            if (_firstMap is { } first) ShowMap(first.SectionId, first.MeetingIndex, first.Alone);
        }
        catch (Exception ex)
        {
            Fail(generation, ex, "GuidanceRouteViewModel.BeginSessionAsync");
        }
    }

    /// <summary>The names the sentences use, from the semester's timetable and watches and the instructor and room lists.</summary>
    private GuidanceNames BuildNames(SemesterAccess semester)
    {
        var sections = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var s in semester.Inputs.Sections) sections.TryAdd(s.Id, SectionName(semester.Inputs, s));
        var watches = semester.Watches.ToDictionary(w => w.Tag.Id, w => w.Tag.Name, StringComparer.Ordinal);
        var instructors = new Dictionary<string, string>(StringComparer.Ordinal);
        var rooms = new Dictionary<string, string>(StringComparer.Ordinal);
        try
        {
            foreach (var i in _instructorRepo.GetAll())
                instructors.TryAdd(i.Id, string.IsNullOrEmpty(i.LastName) ? i.Initials : i.LastName);
            foreach (var r in _roomRepo.GetAll())
                rooms.TryAdd(r.Id, $"{r.Building} {r.RoomNumber}".Trim());
        }
        catch (Exception ex)
        {
            App.Logger.LogError(ex, "GuidanceRouteViewModel.BuildNames");
        }
        static string Of(Dictionary<string, string> d, string id, string fallback) => d.TryGetValue(id, out var v) ? v : fallback;
        return new GuidanceNames(id => Of(sections, id, id), id => Of(watches, id, id), id => Of(instructors, id, string.Empty),
            id => Of(rooms, id, string.Empty));
    }

    /// <summary>Ends the route: cancels all background work, hides the bar and the map. Safe to call when no route is on.</summary>
    [RelayCommand]
    public void Stop()
    {
        _generation++;
        CancelDrag();
        _session = null;
        _semesterId = null;
        _pending = Task.CompletedTask;
        _verdicts.Clear();
        _statusLine = string.Empty;
        _choosingFor = null;
        _firstMap = null;
        IsChoosing = false;
        Choices.Clear();
        ClearSpots();
        IsActive = false;
        Heading = string.Empty;
        BarText = string.Empty;
    }

    /// <summary>Sets the status line and, when the pointer is over no spot of the map, the bar's text.</summary>
    private void ShowStatus(string text)
    {
        _statusLine = text;
        if (_hovered is null) BarText = text;
    }

    /// <summary>Logs a failure of background work and tells the user, unless the route was stopped or replaced meanwhile.</summary>
    private void Fail(int generation, Exception ex, string where)
    {
        if (ex is OperationCanceledException) return;
        App.Logger.LogError(ex, where);
        if (generation != _generation) return;
        Dispatcher.UIThread.Post(() => { if (generation == _generation) BarText = GuidanceText.Failed; });
    }

    // ── The map ─────────────────────────────────────────────────────────────────────────────────

    /// <summary>The section whose map is shown (or being worked out), or null when none is.</summary>
    public string? MapSectionId => _dragCts is null ? null : _dragSectionId;

    /// <summary>The index of the meeting whose map is shown; meaningless when <see cref="MapSectionId"/> is null.</summary>
    public int MapMeetingIndex => _dragMeetingIndex;

    /// <summary>
    /// Whether the shown map moves the meeting alone, or with every meeting of the section that starts at the same time
    /// (its pattern, e.g. MWF at 9:00); meaningless when <see cref="MapSectionId"/> is null.
    /// </summary>
    public bool MapAlone => _dragAlone;

    /// <summary>
    /// For a pattern map: the days of the pattern's other meetings, which keep their days and take the same start, so
    /// the view draws each spot on them too (Greg, 2026-12-15: the map should read "the pattern fits here"). Empty for a
    /// meeting moving alone, or when no map is shown.
    /// </summary>
    public IReadOnlyList<int> MapOtherDays => _dragCts is null ? [] : _mapOtherDays;

    /// <summary>
    /// Shows the map of one meeting: every spot it could start at, outlined, worked out in the background. Called when
    /// the route is ready (its own meeting), when the user clicks a meeting, when a meeting is lifted, and when Alt
    /// changes what moves with it. The map already shown for the same meeting and Alt state is kept, so lifting a
    /// clicked meeting finds its colours done. Does nothing while the route is still starting (a drag works as it does
    /// without a route). If the app's timetable changed since the route's last drop, the route first takes it as its own.
    /// </summary>
    /// <param name="sectionId">The section.</param>
    /// <param name="meetingIndex">The meeting's index.</param>
    /// <param name="moveAlone">Whether the meeting moves alone (Alt not held).</param>
    public void ShowMap(string sectionId, int meetingIndex, bool moveAlone)
    {
        if (!IsActive || _session is not { } session) return;
        if (_dragCts is not null && _dragSectionId == sectionId && _dragMeetingIndex == meetingIndex && _dragAlone == moveAlone)
            return;
        CancelDrag();
        _verdicts.Clear();
        _hovered = null;
        _dragSectionId = sectionId;
        _dragMeetingIndex = meetingIndex;
        _dragAlone = moveAlone;
        _mapOtherDays = moveAlone ? [] : PatternDays(session, sectionId, meetingIndex);
        _mapPatternDays = moveAlone ? [] : [.. _mapOtherDays.Append(DayOf(session, sectionId, meetingIndex)).Order()];
        var cts = new CancellationTokenSource();
        _dragCts = cts;
        UpdateHeading();   // after _dragCts: the map counts as shown from here

        AccessInputs saved;
        if (_semesterId is not null && _accessState.Current.Semesters.TryGetValue(_semesterId, out var semester))
            saved = semester.Inputs;
        else
        {
            Stop();   // the route's semester is gone
            return;
        }
        _ = RunDragAsync(_generation, session, saved, sectionId, meetingIndex, moveAlone, cts);
    }

    /// <summary>
    /// Sets the bar's heading: the route's own ("Moving ENGR120 A01 (Mon 9:00)"), what the user ticked to fix too, and,
    /// while a pattern map is shown, ", moving the MWF pattern" (Greg, 2026-12-15), naming the section when the map is
    /// another section's.
    /// </summary>
    private void UpdateHeading()
    {
        string pattern = string.Empty;
        if (_dragCts is not null && _mapPatternDays.Count > 1 && _dragSectionId is { } mapId)
            pattern = GuidanceText.PatternNote(_mapPatternDays, mapId == _firstMap?.SectionId ? null : _names.Section(mapId));
        Heading = _baseHeading + _alsoFixingText + pattern;
    }

    /// <summary>The day of one meeting of a section in the route's timetable now, or 0 when the section or meeting is gone.</summary>
    private static int DayOf(RouteSession session, string sectionId, int meetingIndex)
    {
        var schedule = session.Now.Sections.FirstOrDefault(s => s.Id == sectionId)?.Schedule;
        return schedule is not null && (uint)meetingIndex < (uint)schedule.Count ? schedule[meetingIndex].Day : 0;
    }

    /// <summary>The days of the other meetings of a section that start when the given one does (its pattern), in schedule order.</summary>
    /// <param name="session">The route, whose timetable now holds the section.</param>
    /// <param name="sectionId">The section.</param>
    /// <param name="meetingIndex">The pressed meeting.</param>
    /// <returns>The days, the pressed meeting's own left out; empty when the section or meeting is gone.</returns>
    private static IReadOnlyList<int> PatternDays(RouteSession session, string sectionId, int meetingIndex)
    {
        var schedule = session.Now.Sections.FirstOrDefault(s => s.Id == sectionId)?.Schedule;
        if (schedule is null || (uint)meetingIndex >= (uint)schedule.Count) return [];
        return MeetingMover.MovingIndices(schedule, meetingIndex, moveAlone: false)
            .Where(i => i != meetingIndex).Select(i => schedule[i].Day).ToList();
    }

    /// <summary>
    /// The drag's background work: waits for an earlier drop, rebases when needed, lists the spots, then judges them
    /// one by one (the spot under the pointer first, then the nearest) until all are done or the drag ends.
    /// </summary>
    private async Task RunDragAsync(int generation, RouteSession session, AccessInputs saved, string sectionId, int meetingIndex,
        bool moveAlone, CancellationTokenSource cts)
    {
        var token = cts.Token;
        try
        {
            try { await _pending; } catch { /* a failed drop already told the user */ }
            if (token.IsCancellationRequested) return;
            var spots = await Task.Run(() =>
            {
                if (!session.StillMatches(saved)) session.Rebase(saved);
                return session.SpotsFor(sectionId, meetingIndex, moveAlone);
            }, token);
            if (token.IsCancellationRequested || generation != _generation) return;

            var looks = new ConcurrentDictionary<(int Day, int Start), SpotLook>();
            _looks = looks;
            Spots = spots;
            SpotDurationMinutes = spots.Count == 0 ? 0 : spots[0].Schedule[meetingIndex].DurationMinutes;
            SpotsChanged?.Invoke();
            if (_hovered is { } h) BeginHover(session, h.Day, h.Start);
            await Task.Run(() => JudgeSpots(session, spots, looks, token), token);
            if (!token.IsCancellationRequested) Flush(force: true);
        }
        catch (OperationCanceledException) { /* the drag ended */ }
        catch (Exception ex)
        {
            Fail(generation, ex, "GuidanceRouteViewModel.RunDragAsync");
        }
    }

    /// <summary>
    /// How many workers judge a drag's spots at once: every core but one (left for the screen), at least one; one in the
    /// browser build, which has a single thread. Greg, 2026-12-15: a one-core desktop is unrealistic; one core was only
    /// how timings were measured, so they mean the same on any machine.
    /// </summary>
    private static int Workers => OperatingSystem.IsBrowser() ? 1 : Math.Max(1, Environment.ProcessorCount - 1);

    /// <summary>
    /// Judges each spot's green or yellow on <see cref="Workers"/> threads at once (the shared cache is thread-safe, so
    /// spots that need the same work wait for it rather than repeat it). Each worker, when free, takes the spot nearest
    /// the pointer that no worker has taken yet.
    /// </summary>
    /// <param name="session">The route.</param>
    /// <param name="spots">The map's spots.</param>
    /// <param name="looks">The map's own colour table (see <see cref="_looks"/>).</param>
    /// <param name="token">Cancelled when the map is hidden or replaced.</param>
    private void JudgeSpots(RouteSession session, IReadOnlyList<Spot> spots,
        ConcurrentDictionary<(int Day, int Start), SpotLook> looks, CancellationToken token)
    {
        var remaining = spots.ToList();
        var gate = new object();

        Spot? Next()
        {
            lock (gate)
            {
                if (remaining.Count == 0) return null;
                var pointer = _pointer;
                int pick = 0;
                if (pointer is not null)
                {
                    long best = long.MaxValue;
                    for (int i = 0; i < remaining.Count; i++)
                    {
                        long d = (long)Math.Abs(remaining[i].Day - pointer.Day) * MinutesPerDay * 2 + Math.Abs(remaining[i].StartMinutes - pointer.Start);
                        if (d < best) { best = d; pick = i; }
                    }
                }
                var spot = remaining[pick];
                remaining.RemoveAt(pick);
                return spot;
            }
        }

        // A cancelled drag ends each worker quietly here, inside our own code: an OperationCanceledException leaving a
        // Task.Run lambda makes Visual Studio break on it as "user-unhandled" (Just My Code), although RunDragAsync
        // catches it later at its await (Greg, 2026-12-15).
        void Work()
        {
            try
            {
                while (!token.IsCancellationRequested && Next() is { } spot)
                {
                    var key = (spot.Day, spot.StartMinutes);
                    if (looks.ContainsKey(key)) continue;   // the hover already knows this one
                    looks[key] = session.IsGreen(spot, token) ? SpotLook.Green : SpotLook.Yellow;
                    Flush(force: false);
                }
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested) { /* the drag ended */ }
        }

        int workers = Math.Min(Workers, Math.Max(1, spots.Count));
        if (workers == 1) { Work(); return; }
        var tasks = new Task[workers];
        for (int i = 0; i < workers; i++) tasks[i] = Task.Run(Work);
        Task.WaitAll(tasks);   // each worker returns soon after a cancel (the judge checks the token as it goes)
    }

    /// <summary>Announces changed spots on the UI thread, at most about every <see cref="FlushInterval"/> unless forced.</summary>
    /// <param name="force">Announce now (the last answer of a batch must always get out).</param>
    private void Flush(bool force)
    {
        long now = Stopwatch.GetTimestamp();
        if (!force && Stopwatch.GetElapsedTime(Interlocked.Read(ref _lastFlush), now) < FlushInterval) return;
        Interlocked.Exchange(ref _lastFlush, now);
        if (Interlocked.Exchange(ref _flushQueued, 1) == 1) return;
        Dispatcher.UIThread.Post(() =>
        {
            Volatile.Write(ref _flushQueued, 0);
            SpotsChanged?.Invoke();
        });
    }

    /// <summary>
    /// The pointer is over a spot of the shown map (dragging or not): that spot is judged next, and the bar shows its full
    /// verdict as soon as it is worked out ("Working this out" until then). Does nothing when no map is shown.
    /// </summary>
    /// <param name="day">The pressed meeting's day where a drop would put it.</param>
    /// <param name="startMinutes">The pressed meeting's start where a drop would put it.</param>
    /// <param name="moveAlone">Whether the meeting moves alone.</param>
    public void Hover(int day, int startMinutes, bool moveAlone)
    {
        if (!IsActive || _session is not { } session || _dragCts is null || moveAlone != _dragAlone) return;
        _pointer = new PointerSpot(day, startMinutes);
        if (_hovered == (day, startMinutes)) return;
        _hovered = (day, startMinutes);
        if (Spots.Count == 0) return;   // the map is not listed yet; RunDragAsync starts the hover when it is
        BeginHover(session, day, startMinutes);
    }

    /// <summary>Shows the verdict of the spot under the pointer, working it out in the background when it is not known.</summary>
    private void BeginHover(RouteSession session, int day, int startMinutes)
    {
        _hoverCts?.Cancel();
        if (_dragSectionId is null) return;
        var key = (day, startMinutes);
        if (_verdicts.TryGetValue(key, out var known))
        {
            BarText = GuidanceText.VerdictLine(day, startMinutes, known, _names, _dragSectionId);
            return;
        }
        var spot = session.SpotAt(_dragSectionId, _dragMeetingIndex, _dragAlone, day, startMinutes);
        if (spot is null) { BarText = _statusLine; return; }
        BarText = GuidanceText.VerdictLine(day, startMinutes, null, _names, _dragSectionId);
        var cts = CancellationTokenSource.CreateLinkedTokenSource(_dragCts!.Token);
        _hoverCts = cts;
        int generation = _generation;
        string sectionId = _dragSectionId;
        _ = HoverAsync(generation, session, spot, key, sectionId, cts);
    }

    /// <summary>Works one verdict out on the thread pool and shows it if the pointer is still there.</summary>
    private async Task HoverAsync(int generation, RouteSession session, Spot spot, (int Day, int Start) key, string sectionId, CancellationTokenSource cts)
    {
        try
        {
            // The cancel is caught inside the lambda, not at the await, so Visual Studio does not break on it (see JudgeSpots).
            var verdict = await Task.Run(() =>
            {
                try { return session.Judge(spot, cts.Token); }
                catch (OperationCanceledException) when (cts.IsCancellationRequested) { return (SpotVerdict?)null; }
            }, cts.Token);
            if (verdict is null || cts.IsCancellationRequested || generation != _generation) return;
            _verdicts[key] = verdict;
            _looks[key] = verdict.Rank is SpotRank.Solved or SpotRank.Swap ? SpotLook.Green : SpotLook.Yellow;
            if (_hovered == key) BarText = GuidanceText.VerdictLine(key.Day, key.Start, verdict, _names, sectionId);
            Flush(force: true);
        }
        catch (OperationCanceledException) { /* the pointer moved on */ }
        catch (Exception ex)
        {
            Fail(generation, ex, "GuidanceRouteViewModel.HoverAsync");
        }
    }

    /// <summary>The pointer left every spot of the shown map: the bar shows the route's status line again.</summary>
    public void Unhover()
    {
        if (_hovered is null) return;
        _hoverCts?.Cancel();
        _hovered = null;
        if (IsActive) BarText = _statusLine;
    }

    /// <summary>
    /// Hides the map (a drag ended, dropped or cancelled; the user clicked empty grid or pressed Esc): stops the
    /// background work and puts the status line back. The verdicts already worked out are kept until the next map, so a
    /// drop can still use the one it was promised.
    /// </summary>
    public void HideMap()
    {
        if (_dragCts is null) return;
        CancelDrag();
        ClearSpots();
        if (IsActive)
        {
            BarText = _statusLine;
            UpdateHeading();
        }
    }

    /// <summary>Cancels the drag's workers.</summary>
    private void CancelDrag()
    {
        _dragCts?.Cancel();
        _hoverCts?.Cancel();
        _dragCts = null;
        _hoverCts = null;
        _pointer = null;
        _hovered = null;
    }

    /// <summary>Empties the map and tells the view.</summary>
    private void ClearSpots()
    {
        bool had = Spots.Count > 0;
        Spots = [];
        _looks = new ConcurrentDictionary<(int Day, int Start), SpotLook>();
        SpotDurationMinutes = 0;
        if (had) SpotsChanged?.Invoke();
    }

    // ── The drop ────────────────────────────────────────────────────────────────────────────────

    /// <summary>
    /// The partner to trade with if the meeting is dropped where the preview says: the spot's known verdict is a swap.
    /// The grid saves the partner's move in the same undo step.
    /// </summary>
    /// <param name="session">The drag that is ending.</param>
    /// <param name="preview">What a drop would do.</param>
    /// <returns>The partner, or null (no route, the spot's verdict is not known yet, or it is not a swap).</returns>
    public SwapPartner? SwapFor(MeetingDragSession session, MeetingDragPreview preview)
    {
        if (!IsActive || KeyOf(session, preview) is not { } key) return null;
        return _verdicts.TryGetValue(key, out var v) && v.Rank == SpotRank.Swap ? v.Swap : null;
    }

    /// <summary>The (day, start) of the pressed meeting after the preview's drop, or null when the preview saves nothing.</summary>
    private static (int Day, int Start)? KeyOf(MeetingDragSession session, MeetingDragPreview preview) =>
        preview.Result.Schedule is { } schedule && session.MeetingIndex < schedule.Count
            ? (schedule[session.MeetingIndex].Day, schedule[session.MeetingIndex].StartMinutes)
            : null;

    /// <summary>
    /// The drop was saved: gives it to the route, which works out the next problem in the background and shows it (or
    /// "Done"), with a warning first if the map had not shown something the drop did. Call only after
    /// <see cref="ScheduleGridViewModel.CommitMeetingDrag"/> returned true.
    /// </summary>
    /// <param name="dragSession">The drag that ended.</param>
    /// <param name="preview">The preview at the drop.</param>
    public void Dropped(MeetingDragSession dragSession, MeetingDragPreview preview)
    {
        if (!IsActive || _session is not { } session || KeyOf(dragSession, preview) is not { } key) return;
        var spot = session.SpotAt(dragSession.SectionId, dragSession.MeetingIndex, _dragAlone, key.Day, key.Start);
        if (spot is null) return;   // the next drag finds the timetable changed and rebases
        _verdicts.TryGetValue(key, out var promised);
        _verdicts.Clear();
        int generation = _generation;
        string movedId = dragSession.SectionId;
        ShowStatus(GuidanceText.WorkingThisOut);
        _pending = DropAsync(generation, session, spot, promised, movedId);
    }

    /// <summary>Works the drop out on the thread pool and shows the result.</summary>
    private async Task DropAsync(int generation, RouteSession session, Spot spot, SpotVerdict? promised, string movedId)
    {
        try
        {
            var result = await Task.Run(() => session.Dropped(spot, promised));
            if (generation != _generation) return;
            string line = GuidanceText.AfterDrop(result, _names, movedId);
            _statusLine = line;
            if (_hovered is null) BarText = line;
        }
        catch (Exception ex)
        {
            Fail(generation, ex, "GuidanceRouteViewModel.DropAsync");
        }
    }
}
