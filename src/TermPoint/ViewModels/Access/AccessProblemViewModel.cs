using System.Windows.Input;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TermPoint.Data.Repositories;
using TermPoint.Models;
using TermPoint.Services;
using TermPoint.Services.Access;
using TermPoint.Services.Access.Guidance;
using TermPoint.ViewModels.GridView;

namespace TermPoint.ViewModels.Access;

/// <summary>One line under "Sections that could move", shown in the watch's detail and on the route's page.</summary>
public sealed partial class AccessOptionLineViewModel : ObservableObject
{
    /// <summary>The line, <see cref="Helpers.InlineFormatter"/> markup with section links.</summary>
    public string Text { get; }

    /// <summary>The sections a line for several stands for (links); null for a line about one section.</summary>
    public string? Members { get; }

    /// <summary>Whether the line can be opened to show <see cref="Members"/>.</summary>
    public bool HasMembers => Members is not null;

    /// <summary>Selects the section a clicked link names.</summary>
    public ICommand SelectCommand { get; }

    /// <summary>Whether <see cref="Members"/> shows.</summary>
    [ObservableProperty] private bool _isOpen;

    /// <summary>Creates a line.</summary>
    /// <param name="line">Its text.</param>
    /// <param name="select">Selects the section a link names.</param>
    public AccessOptionLineViewModel(OptionLine line, ICommand select)
    {
        Text = line.Text;
        Members = line.Members;
        SelectCommand = select;
    }

    /// <summary>Opens or closes the line's sections.</summary>
    [RelayCommand]
    private void Toggle() => IsOpen = !IsOpen;
}

/// <summary>
/// What a problem's line in the watch's detail offers: "I want to fix this", and the sections that could move, worked
/// out when first opened. Made by <see cref="WatchProblemList"/>, which keeps it while the timetable is the same.
/// </summary>
public sealed partial class AccessProblemViewModel : ObservableObject
{
    private readonly Func<Task<IReadOnlyList<AccessOptionLineViewModel>>> _load;
    private readonly Action<AccessProblemViewModel> _start;
    private readonly Action<AccessProblemViewModel> _openChanged;
    private Task<IReadOnlyList<AccessOptionLineViewModel>>? _loading;

    /// <summary>The problem.</summary>
    public RouteProblem Problem { get; }

    /// <summary>For a seat shortage, how many of the students can have a seat; null for any other problem.</summary>
    public StudentsSeated? Seats { get; }

    /// <summary>Whether some section's move could fix it: without one there is nothing to open and nothing to start.</summary>
    public bool HasOptions => Problem.Options.Count > 0;

    /// <summary>Whether "I want to fix this" shows: there are options, this computer can save, and no route is on.</summary>
    [ObservableProperty] private bool _canFix;

    /// <summary>Whether the sections that could move show.</summary>
    [ObservableProperty] private bool _isOpen;

    /// <summary>The lines under the heading; empty until worked out.</summary>
    [ObservableProperty] private IReadOnlyList<AccessOptionLineViewModel> _lines = [];

    /// <summary>What shows in place of the lines: still being worked out, or it failed; null otherwise.</summary>
    [ObservableProperty] private string? _note;

    /// <summary>The button's text.</summary>
    public string FixText => AccessText.FixThisText;

    /// <summary>The button's hover.</summary>
    public string FixTip => AccessText.FixThisTip;

    /// <summary>The heading that opens and closes the lines.</summary>
    public string OptionsHeading => AccessText.CouldMoveText;

    /// <summary>Creates the item.</summary>
    /// <param name="problem">The problem.</param>
    /// <param name="seats">For a seat shortage, how many of the students can have a seat.</param>
    /// <param name="load">Works the lines out.</param>
    /// <param name="start">Starts a route to fix it.</param>
    /// <param name="openChanged">Told when the lines are opened or closed.</param>
    internal AccessProblemViewModel(RouteProblem problem, StudentsSeated? seats,
        Func<Task<IReadOnlyList<AccessOptionLineViewModel>>> load, Action<AccessProblemViewModel> start,
        Action<AccessProblemViewModel> openChanged)
    {
        Problem = problem;
        Seats = seats;
        _load = load;
        _start = start;
        _openChanged = openChanged;
    }

    /// <summary>The lines, worked out once; a failed try is forgotten, so the next call tries again.</summary>
    /// <returns>The lines.</returns>
    /// <exception cref="Exception">Working them out failed.</exception>
    internal Task<IReadOnlyList<AccessOptionLineViewModel>> LinesAsync()
    {
        if (_loading is null or { IsFaulted: true } or { IsCanceled: true }) _loading = _load();
        return _loading;
    }

    /// <summary>Starts a route to fix the problem.</summary>
    [RelayCommand]
    private void Fix()
    {
        if (CanFix) _start(this);
    }

    /// <summary>Opens or closes the sections that could move.</summary>
    [RelayCommand]
    private void Toggle() => IsOpen = !IsOpen;

    partial void OnIsOpenChanged(bool value)
    {
        _openChanged(this);
        if (value && Lines.Count == 0) _ = ShowLinesAsync();
    }

    /// <summary>Shows the lines once they are worked out, or that they could not be.</summary>
    private async Task ShowLinesAsync()
    {
        Note = AccessText.OptionsPendingText;
        try
        {
            Lines = await LinesAsync();
            Note = null;
        }
        catch (Exception ex)
        {
            App.Logger.LogError(ex, "AccessProblemViewModel.ShowLinesAsync");
            Note = AccessText.OptionsFailedText;
        }
    }
}

/// <summary>
/// The problems of the watch open in the Access tab, each with "I want to fix this" and the sections that could move
/// (Greg, 2026-12-27). The charter's flat list per watch: <see cref="WatchProblems"/> finds them, this class runs it off
/// the UI thread, once per timetable and watch, and starts the route.
///
/// <para>Seats are checked without the typical signups (<see cref="SeatState.SeatsOnly"/>), which are slower: a watch's
/// registration risk (<see cref="RegistrationRiskFinder"/>; Greg, 2026-12-27) is worked out after the other problems show,
/// and joins the end of the list. When its cause can't be named by sections, prices look for one in the background
/// (<see cref="RegistrationPrices"/>; up to a minute on the biggest watches): the line shows at once and is replaced when the
/// answer is in. That work stops when the timetable, a setting or the watch shown changes, and its answer is kept until the
/// timetable or a setting does. Whether one move could ease a seat shortage takes a seat check for each section
/// (<see cref="SeatRemedies"/>), so that too joins later: until it is known the shortage's line offers no fix. Sections the user keeps in place ("Don't suggest moving this") are not
/// offered.</para>
/// </summary>
public sealed class WatchProblemList
{
    private readonly AccessState _state;
    private readonly AccessWatchToggler _toggler;
    private readonly SemesterContext _semesters;
    private readonly ILegalStartTimeRepository _legalStartTimes;
    private readonly GuidanceRouteViewModel _route;
    private readonly HashSet<string> _open = new(StringComparer.Ordinal);
    private SemesterAccess? _semester;
    private string? _tagId;
    private IReadOnlyList<AccessProblemViewModel> _items = [];
    private readonly Dictionary<string, PartsCause?> _causes = new(StringComparer.Ordinal);   // by watch, of _semester
    private CancellationTokenSource _seeking = new();

    /// <summary>Raised on the UI thread when the problems asked for with <see cref="For"/> are ready, and when a route starts or ends.</summary>
    public event Action? Changed;

    /// <summary>Creates the list.</summary>
    /// <param name="state">The sections kept in place.</param>
    /// <param name="toggler">Says whether this computer can save: a route's drops are saves.</param>
    /// <param name="semesters">The academic year whose legal start times a route uses.</param>
    /// <param name="legalStartTimes">The legal start times.</param>
    /// <param name="route">The route "I want to fix this" starts.</param>
    public WatchProblemList(AccessState state, AccessWatchToggler toggler, SemesterContext semesters,
        ILegalStartTimeRepository legalStartTimes, GuidanceRouteViewModel route)
    {
        _state = state;
        _toggler = toggler;
        _semesters = semesters;
        _legalStartTimes = legalStartTimes;
        _route = route;
        _toggler.CanToggleChanged += RefreshCanFix;
        _route.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName != nameof(GuidanceRouteViewModel.IsActive)) return;
            RefreshCanFix();
            Changed?.Invoke();   // the detail shows the route in place, or takes it away
        };
    }

    /// <summary>The route that is on, when it fixes a problem of this watch in this semester; else null.</summary>
    /// <param name="semesterId">The semester.</param>
    /// <param name="tagId">The watch.</param>
    /// <returns>The route or null.</returns>
    public GuidanceRouteViewModel? RouteFixing(string semesterId, string tagId) =>
        _route.IsActive && _route.SemesterId == semesterId && _route.FixingProblem?.WatchId == tagId ? _route : null;

    /// <summary>Whether two problems are the same one, perhaps in different timetables.</summary>
    /// <param name="a">One problem.</param>
    /// <param name="b">The other.</param>
    /// <returns>True for the same kind, cause and sections.</returns>
    internal static bool IsSame(RouteProblem a, RouteProblem b) => KeyOf(a) == KeyOf(b);

    /// <summary>
    /// A watch's problems now. The first call for a timetable and watch starts the work and answers empty until
    /// <see cref="Changed"/> is raised; which problems are open is remembered from one timetable to the next.
    /// </summary>
    /// <param name="semester">The semester's results.</param>
    /// <param name="tagId">The watch.</param>
    /// <param name="select">Selects the section a link in the lines names.</param>
    /// <returns>The problems, in the engine's order; empty while unknown.</returns>
    public IReadOnlyList<AccessProblemViewModel> For(SemesterAccess semester, string tagId, ICommand select)
    {
        if (ReferenceEquals(semester, _semester) && tagId == _tagId) return _items;
        if (tagId != _tagId || semester.SemesterId != _semester?.SemesterId) _open.Clear();
        if (!ReferenceEquals(semester, _semester)) _causes.Clear();
        _seeking.Cancel();
        _seeking = new CancellationTokenSource();
        _semester = semester;
        _tagId = tagId;
        _items = [];
        _ = FindAsync(semester, tagId, select);
        return _items;
    }

    /// <summary>Finds the problems off the UI thread and keeps them if they are still the ones wanted. Never throws.</summary>
    private async Task FindAsync(SemesterAccess semester, string tagId, ICommand select)
    {
        var stop = _seeking.Token;
        try
        {
            var watches = semester.Watches.Select(w => w.Watch).ToList();
            // worked out once, by whichever needs it first: the problems, or a problem's options
            var seats = new Lazy<(SeatModel Model, SeatState State)>(() => SeatState.SeatsOnly(semester.Inputs, watches, null, null));
            var work = OffUi(() => Find(semester.Inputs, watches, tagId, seats));
            bool atOnce = work.IsCompleted;
            var found = await work;
            if (!ReferenceEquals(semester, _semester) || tagId != _tagId) return;
            // a shortage offers no fix until it is known that a move helps
            Put(found.Select(f => Item(semester, watches, seats, SeatRemedies.CanBeEased(f.Problem) ? f.Problem with { Options = [] } : f.Problem, f.Seats, select)));
            if (!atOnce) Changed?.Invoke();

            if (found.Any(f => SeatRemedies.CanBeEased(f.Problem)))
            {
                var singleWork = OffUi(() => found.Select(f => SeatRemedies.CheckSingleMoves(semester.Inputs, f.Problem, watches, stop)).ToList());
                atOnce = singleWork.IsCompleted;
                var checkedOnes = await singleWork;
                if (stop.IsCancellationRequested) return;   // another timetable or watch is wanted
                Put(_items.Select((item, i) => SeatRemedies.CanBeEased(found[i].Problem)
                    ? Item(semester, watches, seats, checkedOnes[i], found[i].Seats, select) : item).ToList());
                if (!atOnce) Changed?.Invoke();
            }

            if (watches.FirstOrDefault(w => w.TagId == tagId) is not { StudentsChoose: true }) return;
            var riskWork = OffUi(() => RegistrationRiskFinder.Find(semester.Inputs, watches, tagId, seats.Value.Model, seats.Value.State));
            atOnce = riskWork.IsCompleted;
            var risk = await riskWork;
            if (risk is null || !ReferenceEquals(semester, _semester) || tagId != _tagId) return;
            var others = _items;
            bool seek = risk.Cause is null && SeatSolver.Available && !_causes.ContainsKey(tagId);
            Show(risk with { IsSeekingCause = seek, Parts = _causes.GetValueOrDefault(tagId),
                NoCauseFound = risk.Cause is null && _causes.TryGetValue(tagId, out var known) && known is null });
            if (!atOnce) Changed?.Invoke();
            if (!seek) return;

            var watch = watches.First(w => w.TagId == tagId);
            var causeWork = OffUi(() => PartsCause.Of(
                RegistrationPrices.Measure(semester.Inputs, watch, seats.Value.Model, seats.Value.State, cancel: stop), risk.LeftOut));
            atOnce = causeWork.IsCompleted;
            var parts = await causeWork;
            if (stop.IsCancellationRequested) return;   // another timetable or watch is wanted
            _causes[tagId] = parts;
            Show(risk with { Parts = parts, NoCauseFound = parts is null });
            if (!atOnce) Changed?.Invoke();

            // shows these problems, those that were open still open
            void Put(IEnumerable<AccessProblemViewModel> items)
            {
                _items = items.ToList();
                RefreshCanFix();
                foreach (var item in _items.Where(i => _open.Contains(KeyOf(i.Problem))).ToList()) item.IsOpen = true;
            }

            // the risk's line, after the other problems and in place of the one before
            void Show(RegistrationRisk now) => _items = [.. others, Item(semester, watches, seats, new RouteProblem(RouteProblemKind.RegistrationRisk, tagId,
                now.Cause is { } cause ? [.. cause.LeftIds, .. cause.NeededIds] : [], [], Registration: now), null, select)];
        }
        catch (Exception ex)
        {
            App.Logger.LogError(ex, "WatchProblemList.FindAsync");
        }
    }

    /// <summary>
    /// Runs work on the thread pool for the app's UI thread, and at once anywhere else (unit tests, whose runner's
    /// context would hand the result back on another thread; as <see cref="AccessState"/> does for the seat figures).
    /// </summary>
    private static Task<T> OffUi<T>(Func<T> work) =>
        SynchronizationContext.Current is AvaloniaSynchronizationContext ? Task.Run(work) : Task.FromResult(work());

    /// <summary>
    /// The watch's problems, each seat shortage with how many of the students can have a seat; last, the room
    /// lost to sections the watch can't use (<see cref="LostSeats"/>, or <see cref="EvenRoom"/> without capacities; Greg,
    /// 2026-12-29). Beside a seat shortage the seats lost are left out: one problem would give two counts.
    /// </summary>
    private static IReadOnlyList<(RouteProblem Problem, StudentsSeated? Seats)> Find(AccessInputs inputs, IReadOnlyList<AccessWatch> watches, string tagId,
        Lazy<(SeatModel Model, SeatState State)> seats)
    {
        if (watches.FirstOrDefault(w => w.TagId == tagId) is not { } watch) return [];
        var found = watch.Students is null
            ? WatchProblems.Of(inputs, watch).Select(p => (p, (StudentsSeated?)null)).ToList()
            : WatchProblems.Of(inputs, watch, seats.Value.State, watches)
                .Select(p => (SeatRemedies.CheckAllMoves(inputs, p, watches), SeatedIn(p, inputs, watches))).ToList();
        if (EvenRoom.Of(inputs, watch) is { } room && EvenRoom.Percent(room) < 100)
            found.Add((new RouteProblem(RouteProblemKind.FewerSeats, tagId, [], []) { Room = room }, null));
        else if (found.All(f => f.Item1.Kind != RouteProblemKind.SeatShortage) && LostSeats.Of(inputs, watch) is { } lost)
            found.Add((new RouteProblem(RouteProblemKind.FewerSeats, tagId, [], []) { Lost = lost }, null));
        return found;
    }

    /// <summary>How many students of the watches a shortage names can have a seat; null for any other problem.</summary>
    private static StudentsSeated? SeatedIn(RouteProblem problem, AccessInputs inputs, IReadOnlyList<AccessWatch> watches) =>
        problem.Kind != RouteProblemKind.SeatShortage ? null
        : SeatCheck.MostSeatedTogether(inputs,
            watches.Where(w => w.TagId == problem.WatchId || (problem.WithWatchIds ?? []).Contains(w.TagId)).ToList(), null, out _);

    /// <summary>Makes a problem's item, leaving out the options the user keeps in place.</summary>
    private AccessProblemViewModel Item(SemesterAccess semester, IReadOnlyList<AccessWatch> watches, Lazy<(SeatModel Model, SeatState State)> seatState, RouteProblem problem,
        StudentsSeated? seats, ICommand select)
    {
        var offered = problem with { Options = problem.Options.Where(id => !_state.KeptInPlace.Contains(id)).ToList() };
        return new AccessProblemViewModel(offered, seats, async () =>
        {
            var ranked = await OffUi(() => OptionReach.Rank(semester.Inputs, offered, watches, seats: seatState.Value.State.Seats));
            using var links = AccessText.LinkSections();
            return AccessText.OptionLines(semester.Inputs, offered, ranked, semester.WatchName).Select(l => new AccessOptionLineViewModel(l, select)).ToList();
        }, item => StartRoute(semester, item), OnOpenChanged);
    }

    /// <summary>Starts a route to fix a problem. A failure is logged and starts nothing.</summary>
    private void StartRoute(SemesterAccess semester, AccessProblemViewModel item)
    {
        try
        {
            var yearId = _semesters.SelectedAcademicYear?.Id;
            IReadOnlyList<LegalStartTime> legal = string.IsNullOrEmpty(yearId) ? [] : _legalStartTimes.GetAll(yearId);
            _route.StartFixing(semester, item.Problem, legal, item.LinesAsync());
        }
        catch (Exception ex)
        {
            App.Logger.LogError(ex, "WatchProblemList.StartRoute");
        }
    }

    /// <summary>Remembers which problems are open.</summary>
    private void OnOpenChanged(AccessProblemViewModel item)
    {
        if (item.IsOpen) _open.Add(KeyOf(item.Problem));
        else _open.Remove(KeyOf(item.Problem));
    }

    /// <summary>What makes a problem the same one in the next timetable: its kind, cause and sections.</summary>
    private static string KeyOf(RouteProblem p) => $"{p.Kind}|{p.Cause}|{string.Join(",", p.SectionIds)}";

    /// <summary>Sets every item's <see cref="AccessProblemViewModel.CanFix"/>.</summary>
    private void RefreshCanFix()
    {
        bool can = _toggler.CanToggle && !_route.IsActive;
        foreach (var item in _items) item.CanFix = can && item.HasOptions;
    }
}
