using TermPoint.Models;

namespace TermPoint.Services.Access.Guidance;

/// <summary>Where a route stands in one timetable. Immutable; pure data.</summary>
/// <param name="Checked">StartedWith plus every watch of a section whose meetings, campus or permits differ from the start, plus the watches seat harms name.</param>
/// <param name="WorseThanStart">The harms by watch id; only watches that are worse.</param>
/// <param name="WorseProblems">One <see cref="RouteProblemKind.WorseThanStart"/> problem per worse watch, in <paramref name="Checked"/> order.</param>
/// <param name="RootFixed">Whether the route's root problem is fixed.</param>
/// <param name="Current">
/// The WorseThanStart problem when one watch is worse; when several are, the one for the watch the user picked, or
/// null until they pick (the panel asks); when none is worse, the root if not fixed, else null.
/// </param>
/// <param name="AtFinish">The root is fixed and no checked watch is worse.</param>
public sealed record RouteAnalysis(
    IReadOnlyList<AccessWatch> Checked,
    IReadOnlyDictionary<string, IReadOnlyList<Harm>> WorseThanStart,
    IReadOnlyList<RouteProblem> WorseProblems,
    bool RootFixed,
    RouteProblem? Current,
    bool AtFinish)
{
    /// <summary>
    /// Works out where a route stands. A watch is worse when <see cref="WatchHarm.Since"/> finds harm between its
    /// facts at the start and now (narrowing dropped for a watch counted in seats now: there a shortage replaces it) or
    /// <see cref="SeatHarm.Since"/> names it. Seat harms are listed under each watch they name (a shared one under every
    /// member), and the watches they name join <see cref="Checked"/>. The options of a worse watch's problem are its
    /// sections with a time whose move would leave it no worse than at the start (the wireframe's <c>lostProblem</c>);
    /// when its only harms are seat harms, they are its sections with a time whose freeing leaves no seat
    /// harm naming it.
    ///
    /// <para><b>The options are worked out only when read</b> (<see cref="DeferredList{T}"/>). Every section of the watch
    /// is freed in turn, and for seat harms each needs its own seat state and signups: on UVic's ENG-Y1 that took 27 to
    /// 110 seconds (2026-12-21), while the route bar, which needs only the harms, waited. Whoever shows the options reads
    /// them off the UI thread.</para>
    /// </summary>
    /// <param name="route">The route's start.</param>
    /// <param name="now">The timetable now.</param>
    /// <param name="pickedWatchId">The tag id of the worse watch the user picked, when several are worse; otherwise null.</param>
    /// <param name="cache">
    /// A cache made for this route and timetable (for any problem), or null. When given, the watches' facts now, the
    /// seat state and the seat states with a section freed come from it, so work the spots of the next press need
    /// anyway is done once (Greg, 2026-12-15: after a drop, the analysis must not repeat the cache's work). After a
    /// drop, make it with <see cref="SpotCache.After"/> from the press's cache and any problem, then make the next
    /// press's cache from it with the analysis's problem: the timetable is the same, so everything is shared. The
    /// answer is the same with or without it.
    /// </param>
    /// <returns>The analysis.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="route"/> or <paramref name="now"/> is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="cache"/> was made for another route or timetable.</exception>
    public static RouteAnalysis Of(RouteStart route, AccessInputs now, string? pickedWatchId = null, SpotCache? cache = null)
    {
        ArgumentNullException.ThrowIfNull(route);
        ArgumentNullException.ThrowIfNull(now);
        if (cache is not null && !cache.IsOn(route, now))
            throw new ArgumentException("The cache was made for another route or timetable.", nameof(cache));
        var watches = route.StartedWith.Concat(RouteScope.Joined(route, now)).ToList();
        var memo = cache?.Memo ?? new SeatMemo();
        SeatState? seats = null;
        IReadOnlyList<Harm> seatHarms = [];
        if (route.UsesSeats)
        {
            seats = cache?.SeatsNow
                ?? (ReferenceEquals(now, route.Inputs) ? route.SeatsAtStart : SeatState.Of(now, route.AllWatches, memo, route.Seeds));
            seatHarms = SeatHarm.Since(route.SeatsAtStart, seats).Select(h => SeatHarm.WithStudents(h, route.SeatsAtStart, seats)).ToList();
            var named = seatHarms.SelectMany(SeatHarm.NamedWatchIds).ToHashSet(StringComparer.Ordinal);
            watches.AddRange(route.AllWatches.Where(w => named.Contains(w.TagId) && watches.All(x => x.TagId != w.TagId)).ToList());
        }

        var worse = new Dictionary<string, IReadOnlyList<Harm>>(StringComparer.Ordinal);
        var problems = new List<RouteProblem>();
        foreach (var watch in watches)
        {
            var atStart = route.FactsAtStart(watch);
            var ws = WatchSearch.Of(now, watch);
            var factsNow = cache?.FactsNow(watch) ?? WatchFacts.Assess(ws, atStart).Facts;
            var timeHarms = DropNarrowing(WatchHarm.Since(atStart, factsNow), seats);
            var mine = seatHarms.Where(h => SeatHarm.NamedWatchIds(h).Contains(watch.TagId)).ToList();
            if (timeHarms.Count == 0 && mine.Count == 0) continue;
            var harms = timeHarms.Concat(mine).ToList();
            worse[watch.TagId] = harms;
            var sections = harms.SelectMany(h => h.SectionIds).Distinct().Order(StringComparer.Ordinal).ToList();
            var options = new DeferredList<string>(() => ws.Candidates
                .Where(x => WatchSearch.HasTime(x) && (timeHarms.Count > 0
                    ? DropNarrowing(WatchHarm.Since(atStart, WatchFacts.Assess(ws.Freed([x.Id]), atStart).Facts), seats).Count == 0
                    : !SeatsHarmWhenFreed(route, now, x, watch, memo, cache)))
                .Select(x => x.Id).ToList());
            problems.Add(new RouteProblem(RouteProblemKind.WorseThanStart, watch.TagId, sections, options));
        }

        bool rootFixed = WatchProblems.IsFixed(route.Root, route, now, cache is null ? null : cache.FactsNow);
        RouteProblem? current = problems.Count switch
        {
            0 => rootFixed ? null : route.Root,
            1 => problems[0],
            _ => problems.FirstOrDefault(p => p.WatchId == pickedWatchId),
        };
        return new RouteAnalysis(watches, worse, problems, rootFixed, current, rootFixed && problems.Count == 0);
    }

    /// <summary>Drops the narrowing harms of watches counted in seats (see <see cref="SeatHarm.DropSeatNarrowing"/>); nothing when the route has no seat work.</summary>
    private static IReadOnlyList<Harm> DropNarrowing(IReadOnlyList<Harm> harms, SeatState? seats) =>
        seats is null ? harms : SeatHarm.DropSeatNarrowing(harms, seats);

    /// <summary>
    /// Whether a seat harm still names the watch when a section is freed (<see cref="Spot.FreedCopy"/>): the seat state of the
    /// timetable with the section free, compared with the start. The timetable is built through a
    /// <see cref="JudgedState"/>, as a spot's is; with a cache, its seat state is the cache's for that state.
    /// </summary>
    private static bool SeatsHarmWhenFreed(RouteStart route, AccessInputs now, Section section, AccessWatch watch, SeatMemo memo,
        SpotCache? cache)
    {
        var freed = new JudgedState(now, new Dictionary<string, Section>(StringComparer.Ordinal)
        {
            [section.Id] = Spot.FreedCopy(section),
        });
        var state = cache?.SeatsIn(freed) ?? SeatState.Of(freed.Inputs, route.AllWatches, memo, route.Seeds);
        return SeatHarm.Since(route.SeatsAtStart, state).Any(h => SeatHarm.NamedWatchIds(h).Contains(watch.TagId));
    }
}
