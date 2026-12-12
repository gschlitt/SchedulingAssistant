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
    private readonly ConcurrentDictionary<AccessWatch, Lazy<WatchFacts>> _facts = new();
    private readonly Lazy<IReadOnlyList<AccessWatch>> _allWatches;
    private readonly Lazy<SeatState> _seatsAtStart;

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
    /// once, thread-safe, with no shared memo).
    /// </summary>
    public SeatState SeatsAtStart => _seatsAtStart.Value;

    /// <summary>
    /// Whether any watch of the route has a size or the "Students choose their own sections" box ticked. When none has,
    /// no seat harm and no exposure note can arise, so the seat work is skipped.
    /// </summary>
    internal bool UsesSeats => AllWatches.Any(w => w.Students.HasValue || w.StudentsChoose);

    private RouteStart(AccessInputs inputs, RouteProblem root, IReadOnlyList<AccessWatch> watchesOn,
        IReadOnlyList<AccessWatch> startedWith, IReadOnlyList<AccessWatch> alsoCheck, PlacementGrid grid)
    {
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
        _seatsAtStart = new Lazy<SeatState>(() => SeatState.Of(Inputs, AllWatches));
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
