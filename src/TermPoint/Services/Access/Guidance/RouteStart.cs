using System.Collections.Concurrent;

namespace TermPoint.Services.Access.Guidance;

/// <summary>
/// The fixed starting point of one route: the timetable when it began, the problem it began with and the watches
/// it checks. Facts at the start are worked out once and shared (thread-safe).
///
/// <para>The route keeps the <see cref="AccessInputs"/> it was given and does not copy sections. That is safe
/// because the app never changes a <c>Section</c> in place: every save reloads fresh copies
/// (<c>SectionRepository.GetById</c> deserialises, the editor works on <see cref="TermPoint.Models.Section.Clone"/>, the
/// drag and the permit toggle change repository copies). A caller must not change the inputs' sections after
/// <see cref="Begin"/>: the facts at the start, and the comparison of sections between the start and now, would
/// silently go wrong.</para>
/// </summary>
public sealed class RouteStart
{
    private readonly IReadOnlyDictionary<string, AccessWatch> _watchById;
    private readonly ConcurrentDictionary<AccessWatch, Lazy<WatchFacts>> _facts;
    private readonly Lazy<IReadOnlyList<AccessWatch>> _allWatches;
    private readonly Lazy<SeatState> _seatsAtStart;
    private readonly Lazy<IReadOnlyList<RouteProblem>> _sectionProblems;

    /// <summary>The timetable when the route began.</summary>
    public AccessInputs Inputs { get; }

    /// <summary>The problem the route began with.</summary>
    public RouteProblem Root { get; }

    /// <summary>Every watch on in the semester (a moved section's watches join).</summary>
    public IReadOnlyList<AccessWatch> WatchesOn { get; }

    /// <summary>The watches the route started with.</summary>
    public IReadOnlyList<AccessWatch> StartedWith { get; }

    /// <summary>The unwatched tags the user ticked "check this too" for, checked for this route only.</summary>
    internal IReadOnlyList<AccessWatch> AlsoCheck { get; }

    /// <summary>The days and legal start times spots are offered on.</summary>
    public PlacementGrid Grid { get; }

    /// <summary>
    /// Every watch of the route: those it started with, then every watch on in the semester, then the ones also
    /// checked, distinct by tag id. The one list every seat state of the route is worked out over, so the state at the
    /// start, the one now, the spots' and the check after a drop agree: seat groups link watches, so a state over a
    /// different list could differ.
    /// </summary>
    public IReadOnlyList<AccessWatch> AllWatches => _allWatches.Value;

    /// <summary>
    /// What seats, signups and exposure say about the timetable at the start, over <see cref="AllWatches"/> (worked out
    /// once, thread-safe, with no shared memo and no seeds: it is where the route's seeds come from).
    /// </summary>
    public SeatState SeatsAtStart => _seatsAtStart.Value;

    /// <summary>
    /// The route's seeds: the slates the seat programs of <see cref="SeatsAtStart"/> ended with. Fixed for the route
    /// (they never change once worked out, and are shared with a route made by <see cref="WithAlsoFix"/>): every other
    /// seat state of the route, the press's states, the states after a drop and <see cref="VerdictCheck"/>'s
    /// from-scratch ones, is built from them. Seeds never come from those states, so an answer never depends on
    /// thread timing or the order spots are judged (see <see cref="SeatSeeds"/>). Working them out forces
    /// <see cref="SeatsAtStart"/>.
    /// </summary>
    internal SeatSeeds Seeds => SeatsAtStart.Seeds;

    /// <summary>
    /// Whether any watch of the route has a size or the "Students choose their own sections" box ticked. When none has,
    /// no seat harm and no exposure note can arise, so the seat work is skipped.
    /// </summary>
    internal bool UsesSeats => AllWatches.Any(w => w.Students.HasValue || w.StudentsChoose);

    private RouteStart(AccessInputs inputs, RouteProblem root, IReadOnlyList<AccessWatch> watchesOn,
        IReadOnlyList<AccessWatch> startedWith, IReadOnlyList<AccessWatch> alsoCheck, PlacementGrid grid,
        RouteStart? sharing = null)
    {
        _facts = sharing?._facts ?? new();
        Inputs = inputs;
        Root = root;
        WatchesOn = watchesOn;
        StartedWith = startedWith;
        AlsoCheck = alsoCheck;
        Grid = grid;
        var byId = new Dictionary<string, AccessWatch>(StringComparer.Ordinal);
        foreach (var w in watchesOn.Concat(alsoCheck)) byId.TryAdd(w.TagId, w);
        _watchById = byId;
        _allWatches = new Lazy<IReadOnlyList<AccessWatch>>(() =>
            StartedWith.Concat(WatchesOn).Concat(AlsoCheck).DistinctBy(w => w.TagId, StringComparer.Ordinal).ToList());
        _seatsAtStart = sharing?._seatsAtStart ?? new Lazy<SeatState>(() => SeatState.Of(Inputs, AllWatches));
        _sectionProblems = sharing?._sectionProblems ?? new Lazy<IReadOnlyList<RouteProblem>>(FindSectionProblems);
    }

    /// <summary>
    /// The same route with a declared root that must also fix the given problems of its section (the user's ticks in
    /// "Also fix", Greg 2026-12-15: a user moving a section for their own reasons may not care about all its problems,
    /// so none is required unless ticked). The facts at the start, the seat state at the start and
    /// <see cref="SectionProblems"/> are shared with this route, not worked out again.
    /// </summary>
    /// <param name="problems">The problems to fix too: some of <see cref="SectionProblems"/>; empty for none.</param>
    /// <returns>A route whose <see cref="Root"/> is this one's with <see cref="RouteProblem.AlsoFix"/> set.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="problems"/> is null.</exception>
    /// <exception cref="InvalidOperationException">The root is not a declared problem.</exception>
    /// <exception cref="ArgumentException">A problem is not one of <see cref="SectionProblems"/>.</exception>
    public RouteStart WithAlsoFix(IReadOnlyList<RouteProblem> problems)
    {
        ArgumentNullException.ThrowIfNull(problems);
        if (Root.Kind != RouteProblemKind.Declared)
            throw new InvalidOperationException("Only a declared root can be asked to fix its section's problems too.");
        if (problems.Any(p => !SectionProblems.Contains(p)))
            throw new ArgumentException("A problem is not one of the section's problems at the start.", nameof(problems));
        return new RouteStart(Inputs, Root with { AlsoFix = problems.ToList() }, WatchesOn, StartedWith, AlsoCheck, Grid, this);
    }

    /// <summary>
    /// For a declared root ("I need to move this"): the problems at the start that its section is part of, offered to
    /// the user as "Also fix" (<see cref="WithAlsoFix"/>): a ticked one must be fixed too before the root counts as fixed
    /// (Greg, 2026-12-15: "the user wants to fix something: the app should, at least, show him where it's actually
    /// fixed"). Empty for any other root. Worked out once, thread-safe. For each watch the route started with that covers the
    /// section and can be checked, in that order:
    /// <list type="bullet">
    /// <item>with a full slate: <see cref="RouteProblemKind.Stranded"/> when the section is stranded; then one
    /// <see cref="RouteProblemKind.Narrowed"/> problem per narrowing finding naming the section (in its S or out of
    /// reach), except for a watch counted in seats at the start (there a seat shortage replaces narrowing, as in
    /// <see cref="WatchProblems.Of(AccessInputs, AccessWatch, SeatState, IReadOnlyList{AccessWatch})"/>);</item>
    /// <item>without one: <see cref="RouteProblemKind.NoFullSlate"/> when the section is in a fewest-move plan, then
    /// <see cref="RouteProblemKind.EveryFixStranded"/> when every fix strands it.</item>
    /// </list>
    /// <b>Not yet included:</b> seat shortages (a seat route's spots are not held to fixing them).
    /// The problems carry no options: only whether each is fixed is asked of them (<see cref="WatchProblems.IsFixed"/>).
    /// </summary>
    public IReadOnlyList<RouteProblem> SectionProblems => _sectionProblems.Value;

    /// <summary>Works out <see cref="SectionProblems"/>.</summary>
    private IReadOnlyList<RouteProblem> FindSectionProblems()
    {
        if (Root.Kind != RouteProblemKind.Declared) return [];
        string id = Root.SectionIds[0];
        var section = Inputs.Sections.FirstOrDefault(s => s.Id == id);
        if (section is null) return [];
        var problems = new List<RouteProblem>();
        foreach (var watch in StartedWith)
        {
            if (!watch.Covers(section)) continue;
            var facts = FactsAtStart(watch);
            if (facts.Status != WatchStatus.Checked) continue;
            if (facts.HasFullSlate)
            {
                if (facts.StrandedIds.Contains(id))
                    problems.Add(new RouteProblem(RouteProblemKind.Stranded, watch.TagId, [id], []));
                if (UsesSeats && SeatsAtStart.IsCounted(watch.TagId)) continue;
                foreach (var finding in facts.Narrowings)
                    if (finding.SectionIds.Contains(id) || finding.OutOfReachIds.Contains(id))
                        problems.Add(new RouteProblem(RouteProblemKind.Narrowed, watch.TagId, finding.SectionIds, [], Narrowing: finding));
                continue;
            }
            var plans = WatchFacts.Assess(WatchSearch.Of(Inputs, watch), null).Plans;
            if (plans.Any(plan => plan.Contains(id)))
                problems.Add(new RouteProblem(RouteProblemKind.NoFullSlate, watch.TagId, [], [], MovesNeeded: facts.MovesNeeded));
            if (facts.EveryFixStrandedIds.Contains(id))
                problems.Add(new RouteProblem(RouteProblemKind.EveryFixStranded, watch.TagId, [id], []));
        }
        return problems;
    }

    /// <summary>
    /// Begins a route. A declared root starts with the watches covering the section; a watch problem starts with its
    /// watch plus the watches covering its options.
    /// </summary>
    /// <param name="inputs">The timetable.</param>
    /// <param name="watchesOn">Every watch on in the semester.</param>
    /// <param name="root">The problem the route begins with.</param>
    /// <param name="grid">The days and legal start times.</param>
    /// <param name="alsoCheck">Unwatched tags the user ticked "check this too" for (<see cref="AccessWatch.FromTag"/>), checked for this route only.</param>
    /// <returns>The route's start.</returns>
    /// <exception cref="ArgumentNullException">An argument other than <paramref name="alsoCheck"/> is null.</exception>
    /// <exception cref="ArgumentException">
    /// A declared root's section is not in <paramref name="inputs"/>, or a watch problem's watch is in neither
    /// <paramref name="watchesOn"/> nor <paramref name="alsoCheck"/>.
    /// </exception>
    public static RouteStart Begin(AccessInputs inputs, IReadOnlyList<AccessWatch> watchesOn, RouteProblem root,
        PlacementGrid grid, IReadOnlyList<AccessWatch>? alsoCheck = null)
    {
        ArgumentNullException.ThrowIfNull(inputs);
        ArgumentNullException.ThrowIfNull(watchesOn);
        ArgumentNullException.ThrowIfNull(root);
        ArgumentNullException.ThrowIfNull(grid);
        var also = alsoCheck ?? [];
        if (root.Kind == RouteProblemKind.Declared
            && (root.SectionIds.Count != 1 || !inputs.Sections.Any(s => s.Id == root.SectionIds[0])))
            throw new ArgumentException("The declared problem's section is not in the timetable.", nameof(root));
        var started = RouteScope.StartingWatches(inputs, watchesOn, root, also);
        return new RouteStart(inputs, root, watchesOn, started, also, grid);
    }

    /// <summary>The watch's facts at the start (worked out once, thread-safe).</summary>
    /// <param name="watch">The watch.</param>
    /// <returns>The facts at the start; the same instance every time for the same watch.</returns>
    public WatchFacts FactsAtStart(AccessWatch watch) =>
        _facts.GetOrAdd(watch, w => new Lazy<WatchFacts>(() => WatchFacts.Of(Inputs, w))).Value;

    /// <summary>The watch a problem belongs to, by tag id, among the watches on and the ones also checked.</summary>
    /// <param name="watchId">The tag id.</param>
    /// <returns>The watch.</returns>
    /// <exception cref="ArgumentException">The route knows no watch with that id.</exception>
    internal AccessWatch WatchOf(string? watchId) =>
        watchId is not null && _watchById.TryGetValue(watchId, out var watch)
            ? watch
            : throw new ArgumentException("The route has no such watch.", nameof(watchId));
}
