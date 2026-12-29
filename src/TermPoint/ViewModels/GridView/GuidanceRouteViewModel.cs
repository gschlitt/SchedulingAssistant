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

/// <summary>One step of a route: an undo step recorded since the route began (Greg, 2026-12-22: the wireframe's trail).</summary>
/// <param name="Number">Its place, from 1.</param>
/// <param name="Label">What was done, as the undo list says it.</param>
/// <param name="NextId">The id of the step after it, which "Back to here" undoes back to; null for the last step.</param>
public sealed record RouteStep(int Number, string Label, long? NextId)
{
    /// <summary>Whether this is the last step: it says "(you are here)" and has no link.</summary>
    public bool IsLast => NextId is null;

    /// <summary>The number as shown.</summary>
    public string NumberText => $"{Number}.";

    /// <summary>The link's text.</summary>
    public string BackText => GuidanceText.BackToHere;

    /// <summary>The link's hover.</summary>
    public string BackTip => GuidanceText.BackToHereTip;

    /// <summary>What the last step says.</summary>
    public string HereText => GuidanceText.YouAreHere;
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
/// <para><b>Drag first, the map switched off</b> (Greg, 2026-12-21; the item notes' "Direction: drag first"). Real
/// timetables stray from the legal start times the map's spots are made from, and the map only ever answered "one move
/// from here", so proposing where to move is put off: the map's code and tests stay, behind a developer switch
/// (<see cref="MapSwitchVariable"/>; <see cref="ShowsMap"/>). With the map off, nothing is listed or coloured: a lifted
/// meeting is held (<see cref="Hold"/>), and when the pointer rests on a place (<see cref="RestDelay"/>) that one place is
/// judged, in stages, each shown as it comes: the quick parts, then seats, then registration risk
/// (<see cref="JudgeStage"/>). Moving on drops the question; what was worked out is kept for the drag, so coming back
/// continues where it stopped. Trades are not looked for (the candidate lists stay map-only). With the map on,
/// everything works as before.</para>
///
/// <para><b>The route's page</b> (Greg, 2026-12-22, as in the wireframe access-route-r2). The route shows as a page of the
/// Access tab, or in place under the problem it fixes (<see cref="FixingProblem"/>): the heading and what is next, the watches it checks against the route's start (<see cref="CheckingRows"/>),
/// the steps (<see cref="Steps"/>) and the ways out. The bar under the grid stays only for the map
/// (<see cref="ShowsBar"/>). The steps are the undo steps recorded since the route began, so backing out is the app's own
/// undo and there is no new write path; edits made elsewhere meanwhile are steps too (charter, principle 7). A save
/// empties the undo history and ends the route.</para>
///
/// <para><b>Other changes.</b> When the timetable changes (<see cref="AccessState.Changed"/>: an undo, an edit), the route
/// takes it as its own in the background and says where it stands now. A drop's own save raises the same event before
/// <see cref="Dropped"/> is called, so the check waits for the drop's work, then finds nothing left to do.</para>
///
/// <para>Wording: see <see cref="GuidanceText"/>.</para>
/// </summary>
public sealed partial class GuidanceRouteViewModel : ObservableObject
{
    /// <summary>
    /// The environment variable that switches the drag map back on ("1"): a developer switch, so the map's code keeps
    /// compiling, passing its tests and can be tried, while users get drag first (Greg, 2026-12-21).
    /// </summary>
    public const string MapSwitchVariable = "TERMPOINT_GUIDANCE_MAP";

    /// <summary>
    /// How long the pointer must rest on one place, with the map off, before that place is judged. A drag snaps to a
    /// new place every few pixels; judging each one passed over would keep the cores busy with answers nobody reads.
    /// </summary>
    internal static readonly TimeSpan RestDelay = TimeSpan.FromMilliseconds(150);

    /// <summary>The least time between two announcements of changed spots.</summary>
    private static readonly TimeSpan FlushInterval = TimeSpan.FromMilliseconds(60);

    /// <summary>Weights a day's distance far above any distance in minutes when ordering spots by distance from the pointer.</summary>
    private const int MinutesPerDay = 24 * 60;

    private readonly AccessState _accessState;
    private readonly IInstructorRepository _instructorRepo;
    private readonly IRoomRepository _roomRepo;
    private readonly bool _showsMap;
    private readonly SectionHistory? _history;
    private long _lastStepBefore;
    private DateTime _savedAtStart;
    private int _statusWork;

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
    private volatile bool _ready;
    private volatile PointerSpot? _pointer;
    private readonly ConcurrentDictionary<(int Day, int Start), SpotVerdict> _verdicts = new();
    // What the box says beyond each verdict (map off); UI thread only. Emptied with _verdicts.
    private readonly Dictionary<(int Day, int Start), IReadOnlyDictionary<string, PlaceNote>> _notes = [];
    private long _lastFlush;
    private int _flushQueued;

    /// <summary>The spot under the pointer, read by the worker to judge it next.</summary>
    private sealed record PointerSpot(int Day, int Start);

    /// <summary>Creates the route's view model; no route is on until <see cref="Start"/>.</summary>
    /// <param name="accessState">The app's access results: the semester's timetable and watches, rebuilt after every save.</param>
    /// <param name="instructorRepo">Names instructors in clash sentences.</param>
    /// <param name="roomRepo">Names rooms in clash sentences.</param>
    /// <param name="showMap">
    /// Whether the drag map is shown; null reads the developer switch (<see cref="MapSwitchVariable"/> set to "1"). Tests
    /// pass it so they do not depend on the machine.
    /// </param>
    /// <param name="history">The undo history: the route's steps and its ways back; null for none (some tests).</param>
    public GuidanceRouteViewModel(AccessState accessState, IInstructorRepository instructorRepo, IRoomRepository roomRepo,
        bool? showMap = null, SectionHistory? history = null)
    {
        _accessState = accessState;
        _instructorRepo = instructorRepo;
        _roomRepo = roomRepo;
        _showsMap = showMap ?? Environment.GetEnvironmentVariable(MapSwitchVariable) == "1";
        _history = history;
        _accessState.Changed += OnTimetableChanged;
        if (_history is not null) _history.Changed += OnHistoryChanged;
    }

    /// <summary>
    /// Whether the drag map is shown (the developer switch, <see cref="MapSwitchVariable"/>). Off: a held meeting is
    /// judged only where the pointer rests (see the class remarks).
    /// </summary>
    public bool ShowsMap => _showsMap;

    /// <summary>Whether a route is on: the Access tab has its page, and a held meeting is judged.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowsBar))]
    private bool _isActive;

    /// <summary>
    /// The watch's problem a route begun with "I want to fix this" fixes; null for "I need to move this". Such a route
    /// shows in place under the problem in the watch's detail, any other on the Access tab's route page (Greg,
    /// 2026-12-27). Set before <see cref="IsActive"/> is announced.
    /// </summary>
    public RouteProblem? FixingProblem { get; private set; }

    /// <summary>The semester of the route that is on; null for none. Set before <see cref="IsActive"/> is announced.</summary>
    public string? SemesterId => _semesterId;

    /// <summary>
    /// Whether the bar under the grid shows: only with the map on, whose places have nowhere else to say what they would
    /// do. Users never see it (Greg, 2026-12-22: the route's page in the Access tab says the rest).
    /// </summary>
    public bool ShowsBar => IsActive && _showsMap;

    /// <summary>The route's page: each watch it checks, marked by how it compares with the route's start, then the new clashes.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasChecking))]
    private IReadOnlyList<PlaceRow> _checkingRows = [];

    /// <summary>The small line under <see cref="CheckingRows"/> (what could not be checked); null for none.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasChecking))]
    private string? _checkingNote;

    /// <summary>Whether there is anything under "Checking".</summary>
    public bool HasChecking => CheckingRows.Count > 0 || CheckingNote is not null;

    /// <summary>The route's steps, oldest first.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSteps))]
    [NotifyPropertyChangedFor(nameof(ShowsOptions))]
    [NotifyPropertyChangedFor(nameof(BackToStartTip))]
    [NotifyCanExecuteChangedFor(nameof(BackToStartCommand))]
    private IReadOnlyList<RouteStep> _steps = [];

    /// <summary>For a route to fix a watch's problem: the sections that could move, as in the watch's detail; else empty.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowsOptions))]
    private IReadOnlyList<AccessOptionLineViewModel> _optionLines = [];

    /// <summary>Whether <see cref="OptionLines"/> show: only until the first step, since they describe the timetable before it.</summary>
    public bool ShowsOptions => OptionLines.Count > 0 && !HasSteps;

    /// <summary>The heading over <see cref="OptionLines"/>.</summary>
    public string OptionsHeading => AccessText.CouldMoveText;

    /// <summary>Whether the route has a step.</summary>
    public bool HasSteps => Steps.Count > 0;

    /// <summary>What "Back to here" or "Back to start" did, or why it was refused, in the undo's own words; null for none.</summary>
    [ObservableProperty] private string? _undoMessage;

    /// <summary>The text of the button that ends the route: "Done" at the finish, else "Stop here".</summary>
    [ObservableProperty] private string _endText = GuidanceText.StopHere;

    /// <summary>The hover of that button.</summary>
    public string EndTip => GuidanceText.EndTip;

    /// <summary>The text of the button that undoes the route.</summary>
    public string BackToStartText => GuidanceText.BackToStart;

    /// <summary>The hover of that button.</summary>
    public string BackToStartTip => GuidanceText.BackToStartTip(Steps.Count);

    /// <summary>The heading over <see cref="CheckingRows"/>.</summary>
    public string CheckingHeading => GuidanceText.CheckingHeading;

    /// <summary>The heading over <see cref="Steps"/>.</summary>
    public string StepsHeading => GuidanceText.StepsHeading;

    /// <summary>The bar's heading, "Moving ENGR120 A01 (Mon 9:00)".</summary>
    [ObservableProperty] private string _heading = string.Empty;

    /// <summary>
    /// Whether the "Also fix" box is open: the route is set up but waits for the user to tick which of the section's
    /// problems to fix too, and press Start (or Cancel).
    /// </summary>
    [ObservableProperty] private bool _isChoosing;

    /// <summary>The lines of the "Also fix" box, unticked at first.</summary>
    public System.Collections.ObjectModel.ObservableCollection<FixChoice> Choices { get; } = [];

    /// <summary>
    /// The bar's status line: the route's state; with the map on, also the verdict of the spot under the pointer. With
    /// the map off the place's verdict goes in the box by the pointer (<see cref="PointerLine"/>) and the bar keeps the
    /// route's state.
    /// </summary>
    [ObservableProperty] private string _barText = string.Empty;

    /// <summary>
    /// With the map off: the rows of the box beside the pointer for the place under it while a meeting is held (Greg,
    /// 2026-12-21: the answer goes where the user is looking, replacing the 1.2.5 drag box while a route is on; each watch
    /// marked by <see cref="PlaceLook"/> so the user need not keep reading; see <see cref="GuidanceText.PlaceRows"/>). Empty when
    /// the pointer is on no place, nothing is held, or the map is on.
    /// </summary>
    [ObservableProperty] private IReadOnlyList<PlaceRow> _pointerRows = [];

    /// <summary>
    /// With the map off: the small line under <see cref="PointerRows"/>, what is still being worked out
    /// (<see cref="GuidanceText.PlaceFooter"/>); null when there is nothing to say, or when nothing is shown.
    /// </summary>
    [ObservableProperty] private string? _pointerLine;

    /// <summary>Whether any of <see cref="PointerRows"/> is red (the box gets the attention border).</summary>
    [ObservableProperty] private bool _pointerLineIsBad;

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
        bool moveAlone = true) =>
        Begin(semester, legal, _ => heading, (sectionId, meetingIndex, moveAlone),
            () => RouteProblem.Declared(semester.Inputs.Sections.First(s => s.Id == sectionId), meetingIndex));

    /// <summary>
    /// Starts a route to fix a watch's problem ("I want to fix this", Greg, 2026-12-27). A route already on is replaced.
    /// No meeting counts as clicked, since any of the problem's options may be the one dragged; the page lists them until
    /// the first step.
    /// </summary>
    /// <param name="semester">The semester's access results the problem was found in.</param>
    /// <param name="problem">The problem.</param>
    /// <param name="legal">The academic year's legal start times.</param>
    /// <param name="options">The sections that could move, as lines; may still be being worked out.</param>
    public void StartFixing(SemesterAccess semester, RouteProblem problem, IReadOnlyList<LegalStartTime> legal,
        Task<IReadOnlyList<AccessOptionLineViewModel>> options)
    {
        Begin(semester, legal, names => GuidanceText.FixHeading(problem, names), null, () => problem, problem);
        _ = ShowOptionsAsync(_generation, options);
    }

    /// <summary>Shows the sections that could move once their lines are ready. The page does without them when that fails.</summary>
    /// <param name="generation">The route's generation; nothing is shown if it was stopped or replaced meanwhile.</param>
    /// <param name="options">The lines.</param>
    private async Task ShowOptionsAsync(int generation, Task<IReadOnlyList<AccessOptionLineViewModel>> options)
    {
        try
        {
            var lines = await options;
            if (generation == _generation) OptionLines = lines;
        }
        catch (Exception ex)
        {
            App.Logger.LogError(ex, "GuidanceRouteViewModel.ShowOptionsAsync");
        }
    }

    /// <summary>What <see cref="Start"/> and <see cref="StartFixing"/> share: shows the page and sets the route up in the background.</summary>
    /// <param name="semester">The semester's access results.</param>
    /// <param name="legal">The academic year's legal start times.</param>
    /// <param name="heading">Words the page's heading.</param>
    /// <param name="firstMap">The meeting the route began with; null for a watch's problem.</param>
    /// <param name="root">Gives the route's problem; called on the thread pool.</param>
    /// <param name="fixing">The watch's problem the route fixes; null for "I need to move this".</param>
    private void Begin(SemesterAccess semester, IReadOnlyList<LegalStartTime> legal, Func<GuidanceNames, string> heading,
        (string SectionId, int MeetingIndex, bool Alone)? firstMap, Func<RouteProblem> root, RouteProblem? fixing = null)
    {
        Stop();
        int generation = _generation;
        _lastStepBefore = _history?.UndoableSteps.FirstOrDefault()?.Id ?? 0;
        _savedAtStart = _history?.LastSaveTime ?? default;
        _semesterId = semester.SemesterId;
        FixingProblem = fixing;
        IsActive = true;
        _names = BuildNames(semester);
        _baseHeading = heading(_names);
        _alsoFixingText = string.Empty;
        UpdateHeading();
        BarText = GuidanceText.WorkingThisOut;
        _firstMap = firstMap;
        _ = StartAsync(generation, semester, root, legal);
    }

    /// <summary>Sets the route up on the thread pool, then shows the hint.</summary>
    /// <param name="generation">The route's generation; nothing is shown if it was stopped or replaced meanwhile.</param>
    /// <param name="semester">The semester's access results.</param>
    /// <param name="root">Gives the route's problem.</param>
    /// <param name="legal">The academic year's legal start times.</param>
    private async Task StartAsync(int generation, SemesterAccess semester, Func<RouteProblem> root, IReadOnlyList<LegalStartTime> legal)
    {
        try
        {
            var watches = semester.Watches.Select(w => w.Watch).ToList();
            var route = await Task.Run(() =>
            {
                var r = RouteStart.Begin(semester.Inputs, watches, root(), PlacementGrid.Weekdays(legal));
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
            var (session, standing) = await Task.Run(() =>
            {
                var s = RouteSession.From(route);
                s.Warm();
                return (s, s.Standing());
            });
            if (generation != _generation) return;
            _session = session;
            ShowChecking(standing);
            OnTimetableChanged();   // an edit made while the route was being set up
            ShowStatus(_showsMap ? GuidanceText.DragHint : _firstMap is null ? GuidanceText.FixHint : GuidanceText.DragHintNoMap);
            // The meeting the route began with counts as clicked: its map shows without a drag (with the map on).
            if (_firstMap is { } first) ShowMap(first.SectionId, first.MeetingIndex, first.Alone);
        }
        catch (Exception ex)
        {
            Fail(generation, ex, "GuidanceRouteViewModel.BeginSessionAsync");
        }
    }

    /// <summary><see cref="NamesOf"/> for this route.</summary>
    private GuidanceNames BuildNames(SemesterAccess semester) => NamesOf(semester, _instructorRepo, _roomRepo);

    /// <summary>The names the sentences use, from the semester's timetable and watches and the instructor and room lists. Reads the database, so call it on the UI thread.</summary>
    /// <param name="semester">The semester's access results.</param>
    /// <param name="instructorRepo">The instructors.</param>
    /// <param name="roomRepo">The rooms.</param>
    /// <returns>The lookups; a failed read is logged and leaves those names empty.</returns>
    internal static GuidanceNames NamesOf(SemesterAccess semester, IInstructorRepository instructorRepo, IRoomRepository roomRepo)
    {
        var sections = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var s in semester.Inputs.Sections) sections.TryAdd(s.Id, SectionName(semester.Inputs, s));
        var watches = semester.Watches.ToDictionary(w => w.Tag.Id, w => w.Tag.Name, StringComparer.Ordinal);
        var instructors = new Dictionary<string, string>(StringComparer.Ordinal);
        var rooms = new Dictionary<string, string>(StringComparer.Ordinal);
        try
        {
            foreach (var i in instructorRepo.GetAll())
                instructors.TryAdd(i.Id, string.IsNullOrEmpty(i.LastName) ? i.Initials : i.LastName);
            foreach (var r in roomRepo.GetAll())
                rooms.TryAdd(r.Id, $"{r.Building} {r.RoomNumber}".Trim());
        }
        catch (Exception ex)
        {
            App.Logger.LogError(ex, "GuidanceRouteViewModel.NamesOf");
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
        FixingProblem = null;
        _pending = Task.CompletedTask;
        ForgetPlaces();
        _statusLine = string.Empty;
        _choosingFor = null;
        _firstMap = null;
        IsChoosing = false;
        Choices.Clear();
        ClearSpots();
        IsActive = false;
        Heading = string.Empty;
        BarText = string.Empty;
        CheckingRows = [];
        CheckingNote = null;
        OptionLines = [];
        Steps = [];
        UndoMessage = null;
        EndText = GuidanceText.StopHere;
    }

    // ── The route's page: checking, steps and the ways back ─────────────────────────────────────

    /// <summary>Shows how the watches compare with the route's start, and whether the route is at its finish.</summary>
    /// <param name="standing">Where the route stands.</param>
    private void ShowChecking(DropResult standing)
    {
        CheckingRows = _session is { } session
            ? GuidanceText.CheckingRows(standing, _names, StatusIn(session), NeedsGoalIn(session))
            : GuidanceText.CheckingRows(standing, _names);
        CheckingNote = GuidanceText.CheckingNote(standing);
        EndText = standing.IsDone ? GuidanceText.EndDone : GuidanceText.StopHere;
    }

    /// <summary>
    /// The undo history changed: a save ends the route (its steps are gone, and it must not claim it can go back);
    /// anything else may have added or taken back steps. When the history is disposed its database is closing: the route
    /// ends and lets go.
    /// </summary>
    private void OnHistoryChanged()
    {
        if (_history is null) return;
        if (_history.IsDisposed)
        {
            _history.Changed -= OnHistoryChanged;
            _accessState.Changed -= OnTimetableChanged;
            Stop();
            return;
        }
        if (!IsActive) return;
        if (_history.LastSaveTime != _savedAtStart) { Stop(); return; }

        var steps = _history.UndoableSteps.Where(s => s.Id > _lastStepBefore).Reverse().ToList();
        Steps = steps.Select((s, i) => new RouteStep(i + 1, s.Label, i + 1 < steps.Count ? steps[i + 1].Id : null)).ToList();
        UndoMessage = null;
    }

    /// <summary>Undoes the steps after one (its "Back to here").</summary>
    /// <param name="step">The step to go back to; the last one has nothing after it.</param>
    [RelayCommand]
    private void BackTo(RouteStep? step)
    {
        if (_history is null || step?.NextId is not { } next) return;
        UndoMessage = _history.UndoTo(next).Message;
    }

    /// <summary>
    /// Undoes every step of the route and ends it. When the undo was refused, or left something out, the route stays on
    /// with the undo's message, so the user learns of it.
    /// </summary>
    [RelayCommand(CanExecute = nameof(HasSteps))]
    private void BackToStart()
    {
        if (_history is null || Steps.Count == 0) return;
        string plainlyDone = HistoryText.Undone(Steps[0].Label, null, []);
        long firstId = _history.UndoableSteps.Last(s => s.Id > _lastStepBefore).Id;
        var result = _history.UndoTo(firstId);
        if (Steps.Count == 0 && result.Message == plainlyDone) Stop();
        else UndoMessage = result.Message;
    }

    /// <summary>
    /// The app's access results changed: checks, after whatever raised it has finished, whether the timetable is still
    /// the route's (<see cref="FollowAsync"/>).
    /// </summary>
    private void OnTimetableChanged()
    {
        if (IsActive && _session is { } session) _ = FollowAsync(_generation, session);
    }

    /// <summary>
    /// Waits for the caller to finish (a drop is handed to <see cref="Dropped"/> only after its save raised the event),
    /// then queues the check behind any drop being worked out.
    /// </summary>
    /// <param name="generation">The route's generation; nothing is done if it was stopped or replaced meanwhile.</param>
    /// <param name="session">The route.</param>
    /// <returns>A task that ends when the check is queued.</returns>
    private async Task FollowAsync(int generation, RouteSession session)
    {
        await Task.Yield();
        if (generation == _generation) _pending = TakeTimetableAsync(generation, session, _pending);
    }

    /// <summary>If the app's timetable is no longer the route's, takes it and shows where the route stands in it.</summary>
    /// <param name="generation">The route's generation.</param>
    /// <param name="session">The route.</param>
    /// <param name="earlier">The work to wait for first.</param>
    /// <returns>A task that ends when the result is shown, or the failure.</returns>
    private async Task TakeTimetableAsync(int generation, RouteSession session, Task earlier)
    {
        try
        {
            try { await earlier; } catch { /* a failed drop already told the user */ }
            if (generation != _generation) return;
            if (_semesterId is null || !_accessState.Current.Semesters.TryGetValue(_semesterId, out var semester)) { Stop(); return; }
            if (await Task.Run(() => session.StillMatches(semester.Inputs)) || generation != _generation) return;
            _names = BuildNames(semester);   // a section or watch may be new
            int work = ++_statusWork;
            ShowStatus(GuidanceText.WorkingThisOut);
            var standing = await Task.Run(() =>
            {
                session.Rebase(semester.Inputs);
                return session.Standing();
            });
            if (generation == _generation && work == _statusWork) ShowStanding(standing, null);
        }
        catch (Exception ex)
        {
            Fail(generation, ex, "GuidanceRouteViewModel.TakeTimetableAsync");
        }
    }

    /// <summary>Shows where the route stands: the status line and what the page checks.</summary>
    /// <param name="standing">Where the route stands.</param>
    /// <param name="movedId">The section just moved, left out of a clash's text; null when nothing was dropped.</param>
    private void ShowStanding(DropResult standing, string? movedId)
    {
        ShowStatus(GuidanceText.AfterDrop(standing, _names, movedId));
        ShowChecking(standing);
    }

    /// <summary>Sets the status line and, when the pointer is over no spot of the map, the bar's text.</summary>
    private void ShowStatus(string text)
    {
        _statusLine = text;
        if (_hovered is null || !_showsMap) BarText = text;
    }

    /// <summary>
    /// Shows what is known about the place under the pointer: the verdict line in the bar with the map on (as before);
    /// with the map off, the coloured rows and the small line of the box beside the pointer (<see cref="PointerRows"/>,
    /// <see cref="PointerLine"/>), the rows listing the route's watches that cover the held section.
    /// </summary>
    /// <param name="day">The place's stored day.</param>
    /// <param name="startMinutes">The place's start.</param>
    /// <param name="verdict">The verdict, or null while it is being worked out.</param>
    /// <param name="sectionId">The held section.</param>
    private void ShowPlace(int day, int startMinutes, SpotVerdict? verdict, string sectionId)
    {
        if (_showsMap) { BarText = GuidanceText.VerdictLine(day, startMinutes, verdict, _names, sectionId); return; }
        if (_session is not { } session) return;
        var section = session.Cache.NowSection(sectionId);
        var watchIds = section is null ? [] : session.Cache.Watches.Where(w => w.Covers(section)).Select(w => w.TagId).ToList();
        bool noted = _notes.TryGetValue((day, startMinutes), out var notes);
        var rows = GuidanceText.PlaceRows(verdict, watchIds, session.Current, _names, sectionId, StatusIn(session), NeedsGoalIn(session),
            notes, stillChecking: !noted);
        PointerRows = rows;
        PointerLine = GuidanceText.PlaceFooter(verdict, stillChecking: !noted);
        PointerLineIsBad = rows.Any(row => row.Look == PlaceLook.Worse);
    }

    /// <summary>How far each watch of a route can be checked, by its id (the facts are the route's shared, already worked out ones).</summary>
    internal static Func<string, WatchStatus> StatusIn(RouteSession session) =>
        id => session.Cache.Watches.FirstOrDefault(w => w.TagId == id) is { } watch ? session.Cache.FactsNow(watch).Status : WatchStatus.Checked;

    /// <summary>Whether only a Registration Goal is missing to check a watch's registration risk, by its id, as its page says it.</summary>
    internal static Func<string, bool> NeedsGoalIn(RouteSession session) =>
        id => session.Cache.Watches.FirstOrDefault(w => w.TagId == id) is { } watch && RegistrationRiskFinder.NeedsGoal(session.Now, watch);

    /// <summary>The pointer is on no place: the bar shows the route's state again (map on), or the pointer's box goes (map off).</summary>
    private void ClearPlaceLine()
    {
        if (_showsMap) { BarText = _statusLine; return; }
        PointerRows = [];
        PointerLine = null;
        PointerLineIsBad = false;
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

    /// <summary>
    /// The section whose map is shown (or being worked out), or null when none is. Always null with the map off (a held
    /// meeting has no map: the view's map keys, clicks and spot layer stay inert).
    /// </summary>
    public string? MapSectionId => _dragCts is null || !_showsMap ? null : _dragSectionId;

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
    /// Does nothing with the map off (<see cref="ShowsMap"/>): a click shows nothing then, and a drag calls
    /// <see cref="Hold"/>.
    /// </summary>
    /// <param name="sectionId">The section.</param>
    /// <param name="meetingIndex">The meeting's index.</param>
    /// <param name="moveAlone">Whether the meeting moves alone (Alt not held).</param>
    public void ShowMap(string sectionId, int meetingIndex, bool moveAlone)
    {
        if (_showsMap) Open(sectionId, meetingIndex, moveAlone);
    }

    /// <summary>
    /// A meeting was lifted, or Alt changed what moves with it: with the map on, shows its map (<see cref="ShowMap"/>);
    /// with the map off, holds it, so the place under a resting pointer is judged (<see cref="Hover"/>), and nothing is
    /// listed or coloured. Holding the meeting already held keeps what was worked out. Does nothing while the route is
    /// still starting. Ended by <see cref="HideMap"/>, as a map is.
    /// </summary>
    /// <param name="sectionId">The section.</param>
    /// <param name="meetingIndex">The meeting's index.</param>
    /// <param name="moveAlone">Whether the meeting moves alone (Alt not held).</param>
    public void Hold(string sectionId, int meetingIndex, bool moveAlone) => Open(sectionId, meetingIndex, moveAlone);

    /// <summary>
    /// Opens one meeting's map (map on) or holds it (map off): what <see cref="ShowMap"/> and <see cref="Hold"/> share.
    /// The one already open for the same meeting and Alt state is kept.
    /// </summary>
    /// <param name="sectionId">The section.</param>
    /// <param name="meetingIndex">The meeting's index.</param>
    /// <param name="moveAlone">Whether the meeting moves alone.</param>
    private void Open(string sectionId, int meetingIndex, bool moveAlone)
    {
        if (!IsActive || _session is not { } session) return;
        if (_dragCts is not null && _dragSectionId == sectionId && _dragMeetingIndex == meetingIndex && _dragAlone == moveAlone)
            return;
        CancelDrag();
        ForgetPlaces();
        _hovered = null;
        _ready = false;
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
    /// The drag's background work: waits for an earlier drop, rebases when needed, then, with the map on, lists the
    /// spots and judges them one by one (the spot under the pointer first, then the nearest) until all are done or the
    /// drag ends. With the map off it stops after the rebase: only the place under a resting pointer is judged.
    /// </summary>
    private async Task RunDragAsync(int generation, RouteSession session, AccessInputs saved, string sectionId, int meetingIndex,
        bool moveAlone, CancellationTokenSource cts)
    {
        var token = cts.Token;
        try
        {
            try { await _pending; } catch { /* a failed drop already told the user */ }
            if (token.IsCancellationRequested) return;
            var (spots, standing) = await Task.Run(() =>
            {
                DropResult? taken = null;
                if (!session.StillMatches(saved))
                {
                    session.Rebase(saved);
                    taken = session.Standing();
                }
                return (_showsMap ? session.SpotsFor(sectionId, meetingIndex, moveAlone) : [], taken);
            }, token);
            if (standing is not null && generation == _generation) ShowStanding(standing, null);
            if (token.IsCancellationRequested || generation != _generation) return;

            if (!_showsMap)
            {
                _ready = true;
                if (_hovered is { } held) BeginHover(session, held.Day, held.Start);
                return;
            }

            var looks = new ConcurrentDictionary<(int Day, int Start), SpotLook>();
            _looks = looks;
            Spots = spots;
            SpotDurationMinutes = spots.Count == 0 ? 0 : spots[0].Schedule[meetingIndex].DurationMinutes;
            _ready = true;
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
    /// The pointer is over a spot of the shown map, dragging or not, or (map off) over a place a held meeting could be
    /// dropped: that place is judged next, and the bar shows its verdict as soon as it is worked out ("Working this out"
    /// until then; with the map off, in stages, after the pointer rests). Does nothing when no map is shown and nothing
    /// is held.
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
        if (!_ready) return;   // the map is not listed (or the route not rebased) yet; RunDragAsync starts the hover when it is
        BeginHover(session, day, startMinutes);
    }

    /// <summary>
    /// Shows the verdict of the place under the pointer, working it out in the background when it is not known (map on:
    /// at once and whole; map off: in stages once the pointer rests, from the last stage already known).
    /// </summary>
    private void BeginHover(RouteSession session, int day, int startMinutes)
    {
        _hoverCts?.Cancel();
        if (_dragSectionId is null) return;
        var key = (day, startMinutes);
        bool knownAt = _verdicts.TryGetValue(key, out var known);
        if (knownAt) ShowPlace(day, startMinutes, known, _dragSectionId);
        if (knownAt && (_showsMap || (known!.IsComplete && _notes.ContainsKey(key)))) return;
        var spot = session.SpotAt(_dragSectionId, _dragMeetingIndex, _dragAlone, day, startMinutes);
        if (spot is null) { ClearPlaceLine(); return; }
        if (!knownAt) ShowPlace(day, startMinutes, null, _dragSectionId);
        var cts = CancellationTokenSource.CreateLinkedTokenSource(_dragCts!.Token);
        _hoverCts = cts;
        int generation = _generation;
        string sectionId = _dragSectionId;
        _ = _showsMap
            ? HoverAsync(generation, session, spot, key, sectionId, cts)
            : HoverInStagesAsync(generation, session, spot, key, sectionId, known, cts);
    }

    /// <summary>
    /// With the map off: waits for the pointer to rest (<see cref="RestDelay"/>; none when part of the verdict is already
    /// known), then works the place out as a plain drag does (<see cref="PlaceAnswer.WorkOutAsync"/>). Each stage's verdict is kept, so a drop uses the furthest one as its promise (the check after the drop
    /// compares only what that stage covered).
    /// </summary>
    /// <param name="generation">The route's generation; nothing is shown if it was stopped or replaced meanwhile.</param>
    /// <param name="session">The route.</param>
    /// <param name="spot">The place.</param>
    /// <param name="key">The place's (day, start).</param>
    /// <param name="sectionId">The held section.</param>
    /// <param name="known">The verdict already worked out for the place, short of complete; null when none.</param>
    /// <param name="cts">Cancelled when the pointer moves on or the drag ends.</param>
    /// <returns>A task that ends when the verdict is complete, or quietly when cancelled.</returns>
    private async Task HoverInStagesAsync(int generation, RouteSession session, Spot spot, (int Day, int Start) key, string sectionId,
        SpotVerdict? known, CancellationTokenSource cts)
    {
        try
        {
            if (known is null) await Task.Delay(RestDelay, cts.Token);
            // The app's results for the route's timetable, read here on the UI thread.
            SemesterAccess? saved = _semesterId is { } id && _accessState.Current.Semesters.TryGetValue(id, out var semester) ? semester : null;
            var hosted = saved?.Watches.ToDictionary(w => w.Tag.Id, w => _accessState.HostedOf(saved.SemesterId, w.Tag.Id));
            await PlaceAnswer.WorkOutAsync(session, spot, known is null ? null : new PlaceAnswer(known, _notes.GetValueOrDefault(key)),
                token => saved is null || hosted is null ? PlaceNotes.None : PlaceNotes.Of(saved, sectionId, spot.Schedule, hosted, token),
                answer =>
                {
                    if (generation != _generation) return;
                    _verdicts[key] = answer.Verdict;
                    if (answer.Notes is { } notes) _notes[key] = notes;
                    if (_hovered == key) ShowPlace(key.Day, key.Start, answer.Verdict, sectionId);
                }, cts.Token);
        }
        catch (OperationCanceledException) { /* the pointer moved on */ }
        catch (Exception ex)
        {
            Fail(generation, ex, "GuidanceRouteViewModel.HoverInStagesAsync");
        }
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
        if (IsActive) ClearPlaceLine();
    }

    /// <summary>
    /// Hides the map, or lets go of the held meeting with the map off (a drag ended, dropped or cancelled; the user
    /// clicked empty grid or pressed Esc): stops the background work and puts the status line back. The verdicts already
    /// worked out are kept until the next map or hold, so a drop can still use the one it was promised.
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

    /// <summary>Forgets what was worked out for every place.</summary>
    private void ForgetPlaces()
    {
        _verdicts.Clear();
        _notes.Clear();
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
        PointerRows = [];
        PointerLine = null;
        PointerLineIsBad = false;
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
        ForgetPlaces();
        int generation = _generation;
        string movedId = dragSession.SectionId;
        ShowStatus(GuidanceText.WorkingThisOut);
        _pending = DropAsync(generation, session, spot, promised, movedId, ++_statusWork);
    }

    /// <summary>Works the drop out on the thread pool and shows the result, unless later work (<see cref="_statusWork"/>) will.</summary>
    private async Task DropAsync(int generation, RouteSession session, Spot spot, SpotVerdict? promised, string movedId, int work)
    {
        try
        {
            var result = await Task.Run(() => session.Dropped(spot, promised));
            if (generation == _generation && work == _statusWork) ShowStanding(result, movedId);
        }
        catch (Exception ex)
        {
            Fail(generation, ex, "GuidanceRouteViewModel.DropAsync");
        }
    }
}
