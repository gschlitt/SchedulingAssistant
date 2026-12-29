namespace TermPoint.Services.Access.Guidance;

/// <summary>
/// Where a route stands: after a drop, or after the timetable changed some other way (<see cref="RouteSession.Standing"/>).
/// Immutable; pure data.
/// </summary>
/// <param name="Analysis">Where the route stands in the timetable after the drop.</param>
/// <param name="Next">
/// The next problem to show: the analysis's current problem. Null when nothing is left (<see cref="IsDone"/>) or when
/// several watches are worse and none was picked (see <see cref="RouteAnalysis.WorseProblems"/>).
/// </param>
/// <param name="Disagreements">What the promised verdict got wrong; empty when it held or none was promised.</param>
/// <param name="IsDone">The route's problem is fixed, no watch is worse than at the start and no instructor or room clash is new.</param>
/// <param name="RootLeft">
/// When <paramref name="Next"/> is the declared root: the problems it must also fix
/// (<see cref="RouteProblem.AlsoFix"/>) that are still not fixed, in that order; otherwise empty.
/// </param>
/// <param name="Fixed">
/// When <paramref name="IsDone"/>: the problems the user chose to fix, now fixed, so the bar can say so (Greg,
/// 2026-12-15: "the problem as selected by the user is actually solved. We should say so"): the route's root first
/// (declared, or the watch problem the route began from), then, for a declared root, the problems ticked in "Also fix",
/// in order. Empty when the route is not done.
/// </param>
/// <param name="GoalsFixed">
/// The problems the user set out to fix (a declared root's "Also fix", or the watch problem the route began from) that
/// are fixed now, whether or not the route is done.
/// </param>
/// <param name="NewClashes">The instructor and room clashes the timetable now has and the route's start had not, for the sections that moved since.</param>
/// <param name="UncheckedWatchIds">The checked watches that could not be judged now (by time or in seats), so nothing may be claimed of them.</param>
/// <param name="Gains">What is better than at the route's start, as the harms that going back would do (<see cref="Improvement.WatchGains"/>); empty when nothing is.</param>
public sealed record DropResult(
    RouteAnalysis Analysis, RouteProblem? Next, IReadOnlyList<Disagreement> Disagreements, bool IsDone,
    IReadOnlyList<RouteProblem> RootLeft, IReadOnlyList<RouteProblem> Fixed, IReadOnlyList<RouteProblem> GoalsFixed,
    IReadOnlyList<Harm> NewClashes, IReadOnlyList<string> UncheckedWatchIds, IReadOnlyList<Harm> Gains)
{
    /// <summary>How many students each checked watch can hold, at the route's start and now (Greg, 2026-12-29: a fix says what it gained); empty where there is no solver.</summary>
    public IReadOnlyList<HostedChange> Hosted { get; init; } = [];
}

/// <summary>A watch's students at two points. Immutable; pure data.</summary>
/// <param name="Watch">The watch.</param>
/// <param name="Was">The most students it could hold before.</param>
/// <param name="Now">The most students it can hold after.</param>
/// <param name="Room">Without capacities, the shares it had and has room for (<see cref="EvenRoom.Change"/>); null otherwise.</param>
public sealed record HostedChange(AccessWatch Watch, WatchHosted Was, WatchHosted Now, (double Was, double Now)? Room);

/// <summary>
/// One "I need to move this" route as the app runs it: the route's fixed start plus the timetable now, the problem
/// being solved and the shared work (<see cref="SpotCache"/>) for them. Pure: no UI types, so it can be tested. One
/// background worker may judge spots while the UI thread reads the properties: every change of state happens under a
/// lock and a judgement works on one consistent snapshot (the cache itself is thread-safe).
///
/// <para><b>After a drop</b> the session carries the cache across (<see cref="SpotCache.After"/>), lets the route
/// analysis use it, then carries it again to the next problem, so the next press starts with the work already done
/// (Greg, 2026-12-15). This only carries when the new timetable was made from the previous one by
/// <see cref="Spot.ApplyTo"/>, which the session always does.</para>
/// </summary>
public sealed class RouteSession
{
    /// <summary>The state a judgement reads: taken whole so a drop never gives it a timetable from one state and a cache from another.</summary>
    private sealed record Snapshot(AccessInputs Now, RouteProblem Current, SpotCache Cache, RouteAnalysis? Analysis);

    private readonly object _lock = new();
    private readonly object _dropLock = new();
    private Snapshot _state;
    private readonly System.Collections.Concurrent.ConcurrentDictionary<string, WatchHosted> _hostedAtStart = new(StringComparer.Ordinal);

    /// <summary>The route's fixed start.</summary>
    public RouteStart Route { get; }

    /// <summary>The timetable now (the start with every drop of the route applied).</summary>
    public AccessInputs Now => State.Now;

    /// <summary>The problem being solved.</summary>
    public RouteProblem Current => State.Current;

    /// <summary>The shared work for <see cref="Now"/> and <see cref="Current"/>.</summary>
    public SpotCache Cache => State.Cache;

    /// <summary>Where the route stood after the latest drop or rebase; null before either.</summary>
    public RouteAnalysis? LastAnalysis => State.Analysis;

    /// <summary>Whether the route's problem is fixed and nothing is worse than at the start (as of the latest analysis).</summary>
    public bool IsDone => State.Analysis?.AtFinish == true;

    private Snapshot State
    {
        get { lock (_lock) return _state; }
    }

    private RouteSession(RouteStart route, Snapshot state)
    {
        Route = route;
        _state = state;
    }

    /// <summary>Starts a route that declares one meeting as the problem ("I need to move this").</summary>
    /// <param name="inputs">The timetable.</param>
    /// <param name="watchesOn">Every watch on in the semester.</param>
    /// <param name="sectionId">The section pressed.</param>
    /// <param name="meetingIndex">The pressed meeting's index.</param>
    /// <param name="grid">The days and legal start times.</param>
    /// <returns>The session; call <see cref="Warm"/> to do the work every first spot needs.</returns>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    /// <exception cref="ArgumentException">The section is not in <paramref name="inputs"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="meetingIndex"/> is not a meeting of the section.</exception>
    public static RouteSession Start(AccessInputs inputs, IReadOnlyList<AccessWatch> watchesOn, string sectionId,
        int meetingIndex, PlacementGrid grid)
    {
        ArgumentNullException.ThrowIfNull(inputs);
        ArgumentNullException.ThrowIfNull(watchesOn);
        ArgumentNullException.ThrowIfNull(sectionId);
        ArgumentNullException.ThrowIfNull(grid);
        var section = inputs.Sections.FirstOrDefault(s => s.Id == sectionId)
            ?? throw new ArgumentException("The timetable has no such section.", nameof(sectionId));
        var root = RouteProblem.Declared(section, meetingIndex);
        return From(RouteStart.Begin(inputs, watchesOn, root, grid));
    }

    /// <summary>
    /// A session on a route already begun (for example one made with <see cref="RouteStart.WithAlsoFix"/> after the
    /// user ticked what to fix too): its timetable now is the route's start and its problem the route's root.
    /// </summary>
    /// <param name="route">The route.</param>
    /// <returns>The session; call <see cref="Warm"/> to do the work every first spot needs.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="route"/> is null.</exception>
    public static RouteSession From(RouteStart route)
    {
        ArgumentNullException.ThrowIfNull(route);
        return new RouteSession(route, new Snapshot(route.Inputs, route.Root, new SpotCache(route, route.Inputs, route.Root), null));
    }

    /// <summary>
    /// Does the work every spot needs first: the facts now of every watch of the cache and, when any watch counts in
    /// seats, the seat state now. After this the first spot judged is quick. Call it off the UI thread.
    /// </summary>
    public void Warm()
    {
        var cache = State.Cache;
        foreach (var watch in cache.Watches) cache.FactsNow(watch);
        if (Route.UsesSeats) _ = cache.SeatsNow;
    }

    /// <summary>The spots a meeting can go to in the timetable now.</summary>
    /// <param name="sectionId">The section pressed.</param>
    /// <param name="meetingIndex">The pressed meeting's index.</param>
    /// <param name="moveAlone">Whether the meeting moves alone.</param>
    /// <returns>The spots; empty when the section is not in the timetable now or the index is not one of its meetings.</returns>
    public IReadOnlyList<Spot> SpotsFor(string sectionId, int meetingIndex, bool moveAlone)
    {
        var section = State.Now.Sections.FirstOrDefault(s => s.Id == sectionId);
        if (section is null || (uint)meetingIndex >= (uint)section.Schedule.Count) return [];
        return Placements.Of(section, meetingIndex, moveAlone, Route.Grid);
    }

    /// <summary>One spot, or null when the meeting cannot go there.</summary>
    /// <param name="sectionId">The section pressed.</param>
    /// <param name="meetingIndex">The pressed meeting's index.</param>
    /// <param name="moveAlone">Whether the meeting moves alone.</param>
    /// <param name="day">The stored day (1 = Monday).</param>
    /// <param name="start">The start, in minutes from midnight.</param>
    /// <returns>The spot, or null (also when the section is not in the timetable now).</returns>
    public Spot? SpotAt(string sectionId, int meetingIndex, bool moveAlone, int day, int start)
    {
        var section = State.Now.Sections.FirstOrDefault(s => s.Id == sectionId);
        if (section is null || (uint)meetingIndex >= (uint)section.Schedule.Count) return null;
        return Placements.At(section, meetingIndex, moveAlone, day, start);
    }

    /// <summary>Whether a spot is green (Solved or a clean Swap) in the state now.</summary>
    /// <param name="spot">The spot.</param>
    /// <param name="cancel">Cancels the judging.</param>
    /// <returns><c>true</c> when green.</returns>
    /// <exception cref="OperationCanceledException"><paramref name="cancel"/> was cancelled.</exception>
    public bool IsGreen(Spot spot, CancellationToken cancel = default)
    {
        var s = State;
        return SpotJudge.IsGreen(Route, s.Now, s.Current, spot, s.Cache, cancel);
    }

    /// <summary>The verdict for a spot in the state now, to the stage asked (the full verdict by default).</summary>
    /// <param name="spot">The spot.</param>
    /// <param name="cancel">Cancels the judging.</param>
    /// <param name="stage">How far to judge (<see cref="JudgeStage"/>); the verdict says how far it went.</param>
    /// <param name="swaps">Whether to look for a trade; drag first looks for none (see <see cref="SpotJudge.Judge"/>).</param>
    /// <returns>The verdict.</returns>
    /// <exception cref="OperationCanceledException"><paramref name="cancel"/> was cancelled.</exception>
    public SpotVerdict Judge(Spot spot, CancellationToken cancel = default, JudgeStage stage = JudgeStage.Full, bool swaps = true)
    {
        var s = State;
        return SpotJudge.Judge(Route, s.Now, s.Current, spot, s.Cache, cancel, stage, swaps);
    }

    /// <summary>
    /// A spot was dropped (and saved): applies it to the route's timetable, checks the promised verdict against what
    /// happened, works out the next problem and carries the cache on. Drops are handled one at a time.
    /// </summary>
    /// <param name="spot">The spot dropped.</param>
    /// <param name="promised">The verdict shown for the spot before the drop, or null when none was known. A swap's partner moves too.</param>
    /// <returns>Where the route stands now and what the promise got wrong.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="spot"/> is null.</exception>
    /// <exception cref="ArgumentException">The spot's section (or its swap partner) is not in the timetable.</exception>
    public DropResult Dropped(Spot spot, SpotVerdict? promised)
    {
        ArgumentNullException.ThrowIfNull(spot);
        lock (_dropLock)
        {
            var before = State;
            var swap = promised?.Swap;
            var after = spot.ApplyTo(before.Now, swap);

            var disagreements = promised is null ? [] : VerdictCheck.Check(Route, before.Now, after, before.Current, promised,
                swap is null ? [spot.SectionId] : [spot.SectionId, swap.SectionId]);

            var forAnalysis = SpotCache.After(before.Cache, after, before.Current);
            var analysis = RouteAnalysis.Of(Route, after, null, forAnalysis);
            var next = analysis.Current ?? analysis.WorseProblems.FirstOrDefault();
            var current = next ?? before.Current;
            var cache = SpotCache.After(forAnalysis, after, current);
            var state = new Snapshot(after, current, cache, analysis);
            lock (_lock) _state = state;
            return StandingIn(state, disagreements);
        }
    }

    /// <summary>
    /// Where the route stands in the timetable now, compared with its start: what the Access tab's route page shows
    /// (Greg, 2026-12-22). Right after the route begins, nothing is worse and nothing fixed. Call it off the UI thread.
    /// </summary>
    /// <returns>Where the route stands, with no disagreements.</returns>
    public DropResult Standing() => StandingIn(State, []);

    /// <summary>
    /// Works out where the route stands in one state. New clashes count against "done" (2026-12-22): the analysis looks
    /// at watches only, so a move that double-booked an instructor used to be called done with nothing worse.
    /// </summary>
    /// <param name="state">The state.</param>
    /// <param name="disagreements">What a drop's promise got wrong; empty when there was no drop.</param>
    /// <returns>Where the route stands.</returns>
    private DropResult StandingIn(Snapshot state, IReadOnlyList<Disagreement> disagreements)
    {
        var (now, _, cache, known) = state;
        var analysis = known ?? RouteAnalysis.Of(Route, now, null, cache);
        IReadOnlyList<RouteProblem> goals = Route.Root.Kind == RouteProblemKind.Declared ? Route.Root.AlsoFix ?? [] : [Route.Root];
        var goalsFixed = goals.Where(p => WatchProblems.IsFixed(p, Route, now, cache.FactsNow)).ToList();
        IReadOnlyList<RouteProblem> rootLeft = analysis.Current is { Kind: RouteProblemKind.Declared }
            ? goals.Where(p => !goalsFixed.Contains(p)).ToList()
            : [];

        var atStart = Route.Inputs.Sections.ToDictionary(s => s.Id, s => Spot.KeyOf(s.Schedule), StringComparer.Ordinal);
        var movedIds = now.Sections.Where(s => atStart.GetValueOrDefault(s.Id) != Spot.KeyOf(s.Schedule)).Select(s => s.Id).ToList();
        var clashes = NewClashes.Of(Route.Inputs, now, movedIds);

        var notChecked = analysis.Checked.Where(w => cache.FactsNow(w).Status != WatchStatus.Checked).Select(w => w.TagId).ToList();
        if (Route.UsesSeats) notChecked.AddRange(SeatHarm.Unchecked(Route.SeatsAtStart, cache.SeatsNow).Except(notChecked).ToList());

        var (seatsNow, seatsAtStart) = Route.UsesSeats ? (cache.SeatsNow, Route.SeatsAtStart) : ((SeatState?)null, (SeatState?)null);
        var gains = analysis.Checked
            .SelectMany(w => Improvement.WatchGains(cache.FactsNow(w), Route.FactsAtStart(w), seatsNow, seatsAtStart)).ToList();
        if (seatsNow is not null && seatsAtStart is not null) gains.AddRange(Improvement.SeatGains(seatsNow, seatsAtStart));

        bool done = analysis.AtFinish && clashes.Count == 0;
        return new DropResult(analysis, analysis.Current, disagreements, done, rootLeft,
            done ? [Route.Root, .. Route.Root.AlsoFix ?? []] : [], goalsFixed, clashes, notChecked, gains) { Hosted = HostedSinceStart(now, analysis.Checked) };
    }

    /// <summary>The students the checked watches could hold at the route's start (worked out once each) and can now.</summary>
    /// <param name="now">The timetable now.</param>
    /// <param name="watches">The watches.</param>
    /// <returns>A change per watch the seat check takes, also when nothing changed.</returns>
    private IReadOnlyList<HostedChange> HostedSinceStart(AccessInputs now, IReadOnlyList<AccessWatch> watches)
    {
        if (!SeatSolver.Available || watches.Count == 0) return [];
        IReadOnlyList<WatchHosted> Of(AccessInputs inputs, IReadOnlyList<AccessWatch> of) => EvenRoom.Fill(inputs, of, SeatCheck.MostHosted(inputs, of));
        var missing = watches.Where(w => !_hostedAtStart.ContainsKey(w.TagId)).ToList();
        if (missing.Count > 0)
            foreach (var h in Of(Route.Inputs, missing)) _hostedAtStart[h.WatchId] = h;
        var after = Of(now, watches).ToDictionary(h => h.WatchId, StringComparer.Ordinal);
        return watches.Where(w => after.ContainsKey(w.TagId) && _hostedAtStart.ContainsKey(w.TagId)).Select(w =>
        {
            var (was, then) = (_hostedAtStart[w.TagId], after[w.TagId]);
            return new HostedChange(w, was, then, EvenRoom.Change(was, Route.Inputs, then, now, w));
        }).ToList();
    }

    /// <summary>
    /// Whether a timetable the app has built is the one the route is on: the same sections, each with the same meetings
    /// (day, start, length, weeks, room, room type and meeting type). Used to keep the carried cache when the app
    /// rebuilt its inputs after saving the route's own drop. It looks at meetings only; a change of instructors or tags
    /// made by another path is not seen (the next <see cref="Rebase"/> of the route would be).
    /// </summary>
    /// <param name="saved">The timetable the app holds now.</param>
    /// <returns><c>true</c> when the route's timetable has the same sections and meetings.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="saved"/> is null.</exception>
    public bool StillMatches(AccessInputs saved)
    {
        ArgumentNullException.ThrowIfNull(saved);
        var mine = State.Now.Sections.ToDictionary(s => s.Id, StringComparer.Ordinal);
        if (mine.Count != saved.Sections.Count) return false;
        foreach (var s in saved.Sections)
            if (!mine.TryGetValue(s.Id, out var m) || Spot.KeyOf(s.Schedule) != Spot.KeyOf(m.Schedule)) return false;
        return true;
    }

    /// <summary>
    /// The timetable changed some other way (an edit, an undo): takes it as the timetable now, with a fresh cache, and
    /// works out where the route stands. The route's start is kept: the route still compares with where it began.
    /// </summary>
    /// <param name="saved">The timetable the app holds now.</param>
    /// <returns>Where the route stands in it.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="saved"/> is null.</exception>
    public RouteAnalysis Rebase(AccessInputs saved)
    {
        ArgumentNullException.ThrowIfNull(saved);
        lock (_dropLock)
        {
            var current = State.Current;
            var cache = new SpotCache(Route, saved, current);
            var analysis = RouteAnalysis.Of(Route, saved, null, cache);
            var next = analysis.Current ?? analysis.WorseProblems.FirstOrDefault();
            if (next is not null)
            {
                current = next;
                cache = SpotCache.After(cache, saved, current);
            }
            lock (_lock) _state = new Snapshot(saved, current, cache, analysis);
            return analysis;
        }
    }
}
