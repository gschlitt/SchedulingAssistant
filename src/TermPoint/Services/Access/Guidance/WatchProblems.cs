using TermPoint.Models;

namespace TermPoint.Services.Access.Guidance;

/// <summary>
/// The problems of a watch, as one flat list (charter: no levels; problems that exist whichever way another is fixed
/// are listed up front on their own terms). Pure and static; a port of the access-route wireframe's
/// <c>watchProblems</c>, <c>fixedOf</c> and <c>usableAfterFix</c>.
/// </summary>
public static class WatchProblems
{
    /// <summary>The most fewest-move plans looked at when asking whether a section is usable after a fix.</summary>
    private const int UsablePlans = 50;

    /// <summary>
    /// The watch's flat problem list now, in this order. With a full slate: one <see cref="RouteProblemKind.Stranded"/>
    /// problem per stranded section, in candidate order; its options are the sections with a time whose move would
    /// put it in a full slate (so none when the campus rule is to blame: a move changes a time, never a campus).
    /// Without one: <see cref="RouteProblemKind.NoFullSlate"/> problems, then
    /// <see cref="RouteProblemKind.EveryFixStranded"/> problems. When the fewest-move plans are every combination of
    /// one section from each of several classes of interchangeable sections, there is one NoFullSlate problem per
    /// class (its options the class); otherwise one for the whole watch (its options every section of any plan).
    /// When no plan is within <see cref="WatchFacts.MaxMoves"/> there is one NoFullSlate problem with no options and
    /// no known moves. With a full slate, one <see cref="RouteProblemKind.Narrowed"/> problem per narrowing finding
    /// follows the Stranded problems (finding order): its sections are S, and its options are S's sections with a
    /// time, then the out-of-reach sections with a time, then every other candidate with a time whose move alone
    /// would leave no finding for that pair.
    /// Inside exposures are never problems: they are a quiet note.
    /// </summary>
    /// <param name="inputs">The timetable.</param>
    /// <param name="watch">The watch.</param>
    /// <returns>The problems; empty when the watch has none or could not be checked.</returns>
    public static IReadOnlyList<RouteProblem> Of(AccessInputs inputs, AccessWatch watch) =>
        Of(WatchSearch.Of(inputs, watch));

    /// <summary>
    /// The watch's problems when its students are counted in seats (charter "Seats", "Kinds of problem"). For a watch
    /// counted in <paramref name="seats"/> they are those of <see cref="Of(AccessInputs, AccessWatch)"/> without the
    /// Narrowed ones (a narrowing stays among its facts, as the "why"), then the seat problems: its alone shortage
    /// (when at least one whole seat short) and its group's shared shortage (likewise). A
    /// <see cref="RouteProblemKind.SeatShortage"/> by cause:
    /// <list type="bullet">
    /// <item><b>Stranded:</b> SectionIds are the stranded sections; Options are the union, in order, of the options of the
    /// Stranded problems for those sections.</item>
    /// <item><b>Bottleneck:</b> SectionIds are the union of the narrowing findings' S; Options the union, in order, of
    /// those findings' Narrowed problems' options.</item>
    /// <item><b>CourseSmaller:</b> SectionIds are the watch's candidate sections of the cause parts; no options (no move
    /// adds seats).</item>
    /// <item><b>Shared:</b> WatchId is this watch, WithWatchIds the other members of its group, SectionIds the group's
    /// short sections. Options: the short sections with a time, then the candidates with a time, of any member, in the
    /// parts of the short sections that are in no full slate of that member (un-stranding one gives the member another
    /// option), each once. The problem is on every member's list, each with its own WatchId.</item>
    /// </list>
    /// A watch that is not counted in <paramref name="seats"/> gets exactly the problems of
    /// <see cref="Of(AccessInputs, AccessWatch)"/>.
    /// </summary>
    /// <param name="inputs">The timetable.</param>
    /// <param name="watch">The watch.</param>
    /// <param name="seats">The seat state of <paramref name="inputs"/> over the route's watches.</param>
    /// <param name="watches">
    /// The watches of the route, used to find the other members of a shared shortage's group (their options).
    /// When null, or a member is missing from it, that member adds no options.
    /// </param>
    /// <returns>The problems; empty when the watch has none or could not be checked.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="inputs"/>, <paramref name="watch"/> or <paramref name="seats"/> is null.</exception>
    public static IReadOnlyList<RouteProblem> Of(AccessInputs inputs, AccessWatch watch, SeatState seats,
        IReadOnlyList<AccessWatch>? watches = null)
    {
        ArgumentNullException.ThrowIfNull(inputs);
        ArgumentNullException.ThrowIfNull(watch);
        ArgumentNullException.ThrowIfNull(seats);
        var ws = WatchSearch.Of(inputs, watch);
        if (!seats.IsCounted(watch.TagId)) return Of(ws);
        var problems = Of(ws, skipNarrowed: true).ToList();
        if (ws.Status != WatchStatus.Checked) return problems;
        string watchId = watch.TagId;

        var mine = seats.SeatsOf(watchId)!;
        if (SeatFacts.Whole(mine.AloneShort) > 0 && mine.Cause is { } cause && cause != ShortCause.Shared)
        {
            IReadOnlyList<string> sectionIds;
            IReadOnlyList<string> options = [];
            switch (cause)
            {
                case ShortCause.Stranded:
                {
                    var stranded = problems.Where(p => p.Kind == RouteProblemKind.Stranded && mine.StrandedIds.Contains(p.SectionIds[0])).ToList();
                    sectionIds = mine.StrandedIds;
                    options = Union(stranded.SelectMany(p => p.Options));
                    break;
                }
                case ShortCause.Bottleneck:
                {
                    var narrowed = WatchFacts.Assess(ws, null).Facts.Narrowings.Select(f => NarrowedProblem(ws, f)).ToList();
                    sectionIds = Union(narrowed.SelectMany(p => p.SectionIds));
                    options = Union(narrowed.SelectMany(p => p.Options));
                    if (options.Count == 0)
                    {
                        // A seat bottleneck need not show as narrowing (which assumes even shares): fall back to the
                        // sections short in the best seating, and every timed candidate of their parts.
                        var shortIds = mine.CauseSections.ToHashSet(StringComparer.Ordinal);
                        sectionIds = mine.CauseSections;
                        options = Union(ws.Groups.Where(g => g.Candidates.Any(c => shortIds.Contains(c.Id)))
                            .SelectMany(g => g.Candidates).Where(WatchSearch.HasTime).Select(c => c.Id));
                    }
                    break;
                }
                default:
                    sectionIds = mine.CauseSections;
                    break;
            }
            problems.Add(new RouteProblem(RouteProblemKind.SeatShortage, watchId, sectionIds, options, Cause: cause));
        }

        if (seats.GroupOf(watchId) is { } group && SeatFacts.Whole(group.SharedShort) > 0)
        {
            var shortIds = group.ShortSections.Select(s => s.SectionId).ToList();
            problems.Add(new RouteProblem(RouteProblemKind.SeatShortage, watchId, shortIds,
                SharedOptions(inputs, group, shortIds, watches ?? []), Cause: ShortCause.Shared,
                WithWatchIds: group.WatchIds.Where(id => id != watchId).ToList()));
        }
        return problems;
    }

    /// <summary>
    /// The options of a shared shortage: the short sections with a time, then, member by member (group order), the
    /// member's candidates with a time in the parts of the short sections that are in none of its full slates, each once.
    /// </summary>
    /// <param name="inputs">The timetable.</param>
    /// <param name="group">The seat group.</param>
    /// <param name="shortIds">The group's short sections.</param>
    /// <param name="watches">The watches of the route; a member not in it adds nothing.</param>
    /// <returns>The option ids.</returns>
    private static IReadOnlyList<string> SharedOptions(AccessInputs inputs, SeatGroup group, IReadOnlyList<string> shortIds,
        IReadOnlyList<AccessWatch> watches)
    {
        var byId = inputs.Sections.GroupBy(s => s.Id, StringComparer.Ordinal).ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);
        var options = new List<string>(shortIds.Where(id => byId.TryGetValue(id, out var s) && WatchSearch.HasTime(s)));
        var shortSet = shortIds.ToHashSet(StringComparer.Ordinal);
        foreach (var memberId in group.WatchIds)
        {
            var member = watches.FirstOrDefault(w => w.TagId == memberId);
            if (member is null) continue;
            var ws = WatchSearch.Of(inputs, member);
            if (ws.Status != WatchStatus.Checked) continue;
            foreach (var part in ws.Groups.Where(g => g.Candidates.Any(c => shortSet.Contains(c.Id))))
                foreach (var c in part.Candidates)
                    if (WatchSearch.HasTime(c) && !ws.Search.ExistsWith(c) && !options.Contains(c.Id)) options.Add(c.Id);
        }
        return options;
    }

    /// <summary>The ids without repeats, in first-seen order.</summary>
    private static List<string> Union(IEnumerable<string> ids) => ids.Distinct(StringComparer.Ordinal).ToList();

    /// <summary>The problems of an already grouped watch (see <see cref="Of(AccessInputs, AccessWatch)"/>).</summary>
    /// <param name="ws">The grouped watch.</param>
    /// <param name="skipNarrowed">Whether to leave out the Narrowed problems (for a watch counted in seats).</param>
    /// <returns>The problems.</returns>
    internal static IReadOnlyList<RouteProblem> Of(WatchSearch ws, bool skipNarrowed = false)
    {
        var problems = new List<RouteProblem>();
        if (ws.Status != WatchStatus.Checked) return problems;
        string watchId = ws.Watch.TagId;
        var assessment = WatchFacts.Assess(ws, null);
        var facts = assessment.Facts;

        if (facts.HasFullSlate)
        {
            foreach (var s in ws.Candidates.Where(c => facts.StrandedIds.Contains(c.Id)))
            {
                var options = ws.Candidates
                    .Where(x => WatchSearch.HasTime(x) && ws.Freed([x.Id]).Search.ExistsWith(s)).Select(x => x.Id).ToList();
                problems.Add(new RouteProblem(RouteProblemKind.Stranded, watchId, [s.Id], options));
            }
            if (!skipNarrowed) foreach (var finding in facts.Narrowings) problems.Add(NarrowedProblem(ws, finding));
            return problems;
        }

        if (facts.MovesNeeded is not int moves)
        {
            problems.Add(new RouteProblem(RouteProblemKind.NoFullSlate, watchId, [], [], MovesNeeded: null));
            return problems;
        }

        var order = CandidateOrder(ws);
        var classes = Factor(assessment.Plans);
        if (classes is null)
        {
            var every = assessment.Plans.SelectMany(p => p).Distinct().ToList();
            problems.Add(new RouteProblem(RouteProblemKind.NoFullSlate, watchId, [], InOrder(every, order), MovesNeeded: moves));
        }
        else
        {
            foreach (var cls in classes.Select(c => InOrder(c, order)).OrderBy(c => order[c[0]]))
                problems.Add(new RouteProblem(RouteProblemKind.NoFullSlate, watchId, [], cls, MovesNeeded: moves));
        }

        foreach (var s in ws.Candidates.Where(c => facts.EveryFixStrandedIds.Contains(c.Id)))
        {
            var options = new List<string>();
            if (WatchSearch.HasTime(s) && UsableAfterFix(ws.Freed([s.Id]), s)) options.Add(s.Id);
            options.AddRange(ws.Candidates
                .Where(x => x.Id != s.Id && WatchSearch.HasTime(x) && UsableAfterFix(ws.Freed([x.Id]), s)).Select(x => x.Id));
            problems.Add(new RouteProblem(RouteProblemKind.EveryFixStranded, watchId, [s.Id], options));
        }
        return problems;
    }

    /// <summary>Whether a timetable fixes a problem (for <see cref="RouteProblemKind.WorseThanStart"/>: no harm since the route's start).</summary>
    /// <param name="problem">The problem.</param>
    /// <param name="route">The route the problem belongs to.</param>
    /// <param name="state">The timetable to test.</param>
    /// <returns>
    /// <c>true</c> when the problem is gone in <paramref name="state"/>. Declared: the section (missing counts as
    /// fixed) has no meeting at the ruled-out day and start, and every problem of its <see cref="RouteProblem.AlsoFix"/>
    /// is fixed. NoFullSlate: the watch has a full slate, or needs fewer
    /// moves than when found (or its moves were unknown and are known now). Stranded: the section is in a full slate
    /// (which implies one exists). EveryFixStranded: every section is usable after a fix. Narrowed: the watch has a
    /// full slate and no finding for the problem's pair of parts (judged with the route's starting facts, so sections
    /// stranded at the start stay out of the demand).
    /// SeatShortage: the watch is counted in the seat check of <paramref name="state"/> (over the route's watches) and,
    /// for a Shared cause, its group's shared shortage, otherwise its own shortage, is under one whole seat; a watch
    /// not counted never fixes it.
    /// RegistrationRisk: the watch has a full slate and no such risk.
    /// WorseThanStart: no harm since the start. A watch that cannot be checked in <paramref name="state"/> never fixes a watch problem, but
    /// WorseThanStart compares nothing (see <see cref="WatchHarm"/>).
    /// </returns>
    /// <exception cref="ArgumentException">The problem names a watch the route does not know.</exception>
    public static bool IsFixed(RouteProblem problem, RouteStart route, AccessInputs state) =>
        IsFixed(problem, route, state, null);

    /// <summary>
    /// <see cref="IsFixed(RouteProblem, RouteStart, AccessInputs)"/>, taking a watch's facts in
    /// <paramref name="state"/> from <paramref name="factsOf"/> when given (a cache's facts now), for the kinds judged
    /// on facts (WorseThanStart, Narrowed). The answer is the same.
    /// </summary>
    /// <param name="problem">The problem.</param>
    /// <param name="route">The route the problem belongs to.</param>
    /// <param name="state">The timetable to test.</param>
    /// <param name="factsOf">A watch's facts in <paramref name="state"/>, judged with the route's starting facts; or null.</param>
    /// <returns><c>true</c> when the problem is gone in <paramref name="state"/>.</returns>
    /// <exception cref="ArgumentException">The problem names a watch the route does not know.</exception>
    internal static bool IsFixed(RouteProblem problem, RouteStart route, AccessInputs state, Func<AccessWatch, WatchFacts>? factsOf)
    {
        ArgumentNullException.ThrowIfNull(problem);
        ArgumentNullException.ThrowIfNull(route);
        ArgumentNullException.ThrowIfNull(state);
        if (problem.Kind == RouteProblemKind.Declared)
            return DeclaredIsFixed(problem, state.Sections.FirstOrDefault(s => s.Id == problem.SectionIds[0]))
                && (problem.AlsoFix ?? []).All(p => IsFixed(p, route, state, factsOf));

        var watch = route.WatchOf(problem.WatchId);
        switch (problem.Kind)
        {
            case RouteProblemKind.WorseThanStart:
            {
                var atStart = route.FactsAtStart(watch);
                return WatchHarm.Since(atStart, factsOf?.Invoke(watch) ?? WatchFacts.Of(state, watch, atStart)).Count == 0;
            }
            case RouteProblemKind.NoFullSlate:
            {
                var ws = WatchSearch.Of(state, watch);
                if (ws.Status != WatchStatus.Checked) return false;
                if (ws.Search.Exists()) return true;
                int limit = problem.MovesNeeded is int was ? was - 1 : WatchFacts.MaxMoves;
                return DeepFewestMoves.Find(ws.Groups, ws.Search, limit, 1).Moves is not null;
            }
            case RouteProblemKind.Stranded:
            {
                var ws = WatchSearch.Of(state, watch);
                var section = ws.Find(problem.SectionIds[0]);
                return ws.Status == WatchStatus.Checked && section is not null && ws.Search.ExistsWith(section);
            }
            case RouteProblemKind.EveryFixStranded:
            {
                var ws = WatchSearch.Of(state, watch);
                return ws.Status == WatchStatus.Checked
                    && problem.SectionIds.All(id => ws.Find(id) is { } section && UsableAfterFix(ws, section));
            }
            case RouteProblemKind.SeatShortage:
            {
                var facts = SeatCheck.Check(state, route.AllWatches, route.Seeds);
                var mine = facts.Watches.FirstOrDefault(w => w.WatchId == problem.WatchId);
                if (mine is null || mine.Status != SeatStatus.Counted) return false;
                if (problem.Cause != ShortCause.Shared) return SeatFacts.Whole(mine.AloneShort) == 0;
                var group = facts.Groups.FirstOrDefault(g => g.GroupId == mine.GroupId);
                return group is null || SeatFacts.Whole(group.SharedShort) == 0;
            }
            case RouteProblemKind.RegistrationRisk:
            {
                var (model, seats) = SeatState.SeatsOnly(state, route.AllWatches, null, route.Seeds);
                return WatchSearch.Of(state, watch) is { Status: WatchStatus.Checked } ws && ws.Search.Exists()
                    && RegistrationRiskFinder.Find(state, route.AllWatches, watch.TagId, model, seats) is null;
            }
            default:
            {
                var atStart = route.FactsAtStart(watch);
                var facts = factsOf?.Invoke(watch) ?? WatchFacts.Of(state, watch, atStart);
                return facts.Status == WatchStatus.Checked && facts.HasFullSlate
                    && !facts.Narrowings.Any(f => f.SamePair(problem.Narrowing!));
            }
        }
    }

    /// <summary>
    /// Whether a declared problem is fixed, given the section it names as the timetable has it: it has no meeting at
    /// the ruled-out day and start (a missing section counts as fixed). The one definition of this, shared by
    /// <see cref="IsFixed"/> and the spot judge, which knows the section without building a timetable.
    /// </summary>
    /// <param name="problem">The declared problem.</param>
    /// <param name="section">The section it names, or null when the timetable has none.</param>
    /// <returns><c>true</c> when the problem is gone.</returns>
    internal static bool DeclaredIsFixed(RouteProblem problem, Section? section) =>
        section is null || !section.Schedule.Any(m => m.Day == problem.Day && m.StartMinutes == problem.StartMinutes);

    /// <summary>
    /// The Narrowed problem for a finding (the wireframe's <c>narrowProblem</c>). Options: S's sections with a time,
    /// the out-of-reach sections with a time, then any other candidate with a time whose move alone leaves no finding
    /// for the pair.
    /// </summary>
    /// <param name="ws">The grouped watch (with a full slate).</param>
    /// <param name="finding">The finding.</param>
    /// <returns>The problem.</returns>
    private static RouteProblem NarrowedProblem(WatchSearch ws, NarrowingFinding finding)
    {
        var listed = finding.SectionIds.Concat(finding.OutOfReachIds).ToHashSet(StringComparer.Ordinal);
        var options = new List<string>();
        foreach (var id in finding.SectionIds.Concat(finding.OutOfReachIds))
            if (ws.Find(id) is { } s && WatchSearch.HasTime(s)) options.Add(id);
        foreach (var candidate in ws.Candidates)
        {
            if (listed.Contains(candidate.Id) || !WatchSearch.HasTime(candidate)) continue;
            var freed = WatchFacts.Assess(ws.Freed([candidate.Id]), null).Facts;
            if (!freed.Narrowings.Any(f => f.SamePair(finding))) options.Add(candidate.Id);
        }
        return new RouteProblem(RouteProblemKind.Narrowed, ws.Watch.TagId, finding.SectionIds, options, Narrowing: finding);
    }

    /// <summary>
    /// Whether a section can be in a full slate: now, or, when the watch has none, under some fewest-move plan (the
    /// plan's sections freed). Looks at up to 50 plans.
    /// </summary>
    /// <param name="ws">The grouped watch (with any sections already freed).</param>
    /// <param name="section">The section, a candidate of the watch.</param>
    /// <returns><c>true</c> when the section is usable after a fix.</returns>
    internal static bool UsableAfterFix(WatchSearch ws, Section section)
    {
        if (ws.Status != WatchStatus.Checked) return false;
        if (ws.Search.Exists()) return ws.Search.ExistsWith(section);
        var (moves, plans) = DeepFewestMoves.Find(ws.Groups, ws.Search, WatchFacts.MaxMoves, UsablePlans);
        if (moves is null) return false;
        return plans.Any(plan => ws.Freed(plan).Search.ExistsWith(section));
    }

    /// <summary>Each candidate's position in candidate order.</summary>
    private static Dictionary<string, int> CandidateOrder(WatchSearch ws)
    {
        var order = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var s in ws.Candidates) order.TryAdd(s.Id, order.Count);
        return order;
    }

    /// <summary>The ids put in candidate order.</summary>
    private static List<string> InOrder(IEnumerable<string> ids, Dictionary<string, int> order) =>
        ids.OrderBy(id => order[id]).ToList();

    /// <summary>
    /// Classes of interchangeable sections (the wireframe's <c>factor</c>): <c>t</c> replaces <c>s</c> when every plan
    /// with <c>s</c> stays a plan with <c>t</c> instead. The plans are "separate problems" when there is one class per
    /// move and they are every combination of one section from each class.
    /// </summary>
    /// <param name="plans">The fewest-move plans, each a sorted list of ids.</param>
    /// <returns>The classes, or null when the plans do not split that way (or there are none, or the plan is empty).</returns>
    private static List<List<string>>? Factor(IReadOnlyList<IReadOnlyList<string>> plans)
    {
        if (plans.Count == 0 || plans[0].Count == 0) return null;
        string Key(IEnumerable<string> ids) => string.Join('\u001f', ids.Order(StringComparer.Ordinal));
        var keys = plans.Select(p => Key(p)).ToHashSet(StringComparer.Ordinal);
        var all = plans.SelectMany(p => p).Distinct().ToList();
        var left = new List<string>(all);
        var classes = new List<List<string>>();
        while (left.Count > 0)
        {
            string s = left[0];
            var withS = plans.Where(p => p.Contains(s)).ToList();
            var cls = all.Where(t => t == s
                || withS.All(p => !p.Contains(t) && keys.Contains(Key(p.Select(x => x == s ? t : x))))).ToList();
            foreach (var t in cls) left.Remove(t);
            classes.Add(cls);
        }
        long product = classes.Aggregate(1L, (acc, c) => acc * c.Count);
        return classes.Count == plans[0].Count && product == plans.Count ? classes : null;
    }
}
