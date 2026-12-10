namespace TermPoint.Services.Access.Guidance;

/// <summary>Where a route stands in one timetable. Immutable; pure data.</summary>
/// <param name="Checked">StartedWith plus every watch of a section whose meetings, campus or permits differ from the start.</param>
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
    /// facts at the start and now. The options of a worse watch's problem are its sections with a time whose move
    /// would leave it no worse than at the start (the wireframe's <c>lostProblem</c>).
    /// </summary>
    /// <param name="route">The route's start.</param>
    /// <param name="now">The timetable now.</param>
    /// <param name="pickedWatchId">The tag id of the worse watch the user picked, when several are worse; otherwise null.</param>
    /// <returns>The analysis.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="route"/> or <paramref name="now"/> is null.</exception>
    /// <exception cref="NotImplementedException">The root is a narrowed problem, until the narrowing step is built.</exception>
    public static RouteAnalysis Of(RouteStart route, AccessInputs now, string? pickedWatchId = null)
    {
        ArgumentNullException.ThrowIfNull(route);
        ArgumentNullException.ThrowIfNull(now);
        var watches = route.StartedWith.Concat(RouteScope.Joined(route, now)).ToList();
        var worse = new Dictionary<string, IReadOnlyList<Harm>>(StringComparer.Ordinal);
        var problems = new List<RouteProblem>();
        foreach (var watch in watches)
        {
            var atStart = route.FactsAtStart(watch);
            var ws = WatchSearch.Of(now, watch);
            var harms = WatchHarm.Since(atStart, WatchFacts.Assess(ws, atStart).Facts);
            if (harms.Count == 0) continue;
            worse[watch.TagId] = harms;
            var sections = harms.SelectMany(h => h.SectionIds).Distinct().Order(StringComparer.Ordinal).ToList();
            var options = ws.Candidates
                .Where(x => WatchSearch.HasTime(x)
                    && WatchHarm.Since(atStart, WatchFacts.Assess(ws.Freed([x.Id]), atStart).Facts).Count == 0)
                .Select(x => x.Id).ToList();
            problems.Add(new RouteProblem(RouteProblemKind.WorseThanStart, watch.TagId, sections, options));
        }

        bool rootFixed = WatchProblems.IsFixed(route.Root, route, now);
        RouteProblem? current = problems.Count switch
        {
            0 => rootFixed ? null : route.Root,
            1 => problems[0],
            _ => problems.FirstOrDefault(p => p.WatchId == pickedWatchId),
        };
        return new RouteAnalysis(watches, worse, problems, rootFixed, current, rootFixed && problems.Count == 0);
    }
}
