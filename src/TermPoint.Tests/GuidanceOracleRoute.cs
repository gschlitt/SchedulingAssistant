using TermPoint.Models;
using TermPoint.Services;
using TermPoint.Services.Access;
using TermPoint.Services.Access.Guidance;

namespace TermPoint.Tests;

/// <summary>
/// What the oracle works out about one timetable (a spot dropped, or a swap too) on a route.
/// </summary>
/// <param name="State">The timetable judged.</param>
/// <param name="Fixes">Whether the route's problem is fixed there; null when the oracle cannot say (see <see cref="OracleFacts.Exact"/>).</param>
/// <param name="Harms">
/// The harms of every route watch (watch harms with narrowing dropped for watches counted in seats, seat shortages) and
/// the new clashes. Registration risk is not modelled. Watches in <paramref name="SkippedWatchIds"/> are left out.
/// </param>
/// <param name="ClashCount">How many of the harms are instructor or room clashes.</param>
/// <param name="SkippedWatchIds">Watches whose time harms were skipped because their facts are not exact (more than 200 plans).</param>
/// <param name="Improved">Whether the oracle found the timetable better than now (for the watches it could judge, and in seat shortages).</param>
/// <param name="NotCheckedMoved">Route watches that cover a moved section and are not checked.</param>
/// <param name="AnyChecked">Whether some watch covering a moved section is checked, or a seat shortage was found.</param>
/// <param name="SeatsSkipped">Whether a seating was too large to brute-force, so the seat shortages (and "improved" through them) are missing.</param>
/// <param name="Uncertain">Whether something was skipped (a watch, a seating, the fix), so the answers above may be incomplete.</param>
internal sealed record OracleEval(
    AccessInputs State,
    bool? Fixes,
    IReadOnlyList<Harm> Harms,
    int ClashCount,
    IReadOnlyList<string> SkippedWatchIds,
    bool Improved,
    IReadOnlyList<string> NotCheckedMoved,
    bool AnyChecked,
    bool SeatsSkipped,
    bool Uncertain);

/// <summary>
/// The layer-2 oracle bound to one route: evaluates timetables (a spot dropped, or a swap) for every watch
/// of the route, from scratch. It remembers an answer only under a key that is the whole of its input (the watch and the
/// id and schedule of each of its sections), so it is a plain function of the timetable and the memo can never hide a
/// disagreement; it shares nothing with the engine's caches.
/// </summary>
internal sealed class GuidanceOracleRoute
{
    /// <summary>The fewest-moves plans the engine looks at when asking whether a section is usable after a fix (<c>WatchProblems.UsablePlans</c>).</summary>
    private const int UsablePlans = 50;

    private readonly Dictionary<string, OracleFacts> _startFacts = new(StringComparer.Ordinal);
    private readonly Dictionary<string, OracleFacts> _facts = new(StringComparer.Ordinal);
    private readonly Dictionary<string, OracleSeats?> _seats = new(StringComparer.Ordinal);
    private readonly Dictionary<string, int?> _brute = new(StringComparer.Ordinal);

    /// <summary>The route's start.</summary>
    public RouteStart Route { get; }

    /// <summary>The timetable now.</summary>
    public AccessInputs Now { get; }

    /// <summary>The problem being solved.</summary>
    public RouteProblem Current { get; }

    /// <summary>Every watch of the route.</summary>
    public IReadOnlyList<AccessWatch> Watches => Route.AllWatches;

    /// <summary>Whether some watch of the route has a "Students choose their own sections" box ticked (registration risk, which the oracle does not model, can then arise).</summary>
    public bool HasTickedWatch => Watches.Any(w => w.StudentsChoose);

    /// <summary>How many seatings were too large to brute-force within the budget.</summary>
    public int SeatSkips { get; private set; }

    /// <summary>Creates the oracle for a route.</summary>
    /// <param name="route">The route's start.</param>
    /// <param name="now">The timetable now.</param>
    /// <param name="current">The problem being solved.</param>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    public GuidanceOracleRoute(RouteStart route, AccessInputs now, RouteProblem current)
    {
        Route = route ?? throw new ArgumentNullException(nameof(route));
        Now = now ?? throw new ArgumentNullException(nameof(now));
        Current = current ?? throw new ArgumentNullException(nameof(current));
    }

    /// <summary>The key a watch's facts in a timetable are remembered under: the watch and every covered section's id and schedule.</summary>
    private static string Key(AccessInputs inputs, AccessWatch watch) =>
        watch.TagId + "|" + string.Join("/", watch.CoveredSections(inputs).Select(s => s.Id + "=" + Spot.KeyOf(s.Schedule)));

    /// <summary>A watch's facts at the route's start.</summary>
    /// <param name="watch">The watch.</param>
    /// <returns>The facts.</returns>
    public OracleFacts StartFacts(AccessWatch watch)
    {
        if (!_startFacts.TryGetValue(watch.TagId, out var facts))
            _startFacts[watch.TagId] = facts = GuidanceOracle.Facts(Route.Inputs, watch, null);
        return facts;
    }

    /// <summary>A watch's facts in a timetable, against the route's start facts (as narrowing needs them).</summary>
    /// <param name="inputs">The timetable.</param>
    /// <param name="watch">The watch.</param>
    /// <returns>The facts.</returns>
    public OracleFacts FactsIn(AccessInputs inputs, AccessWatch watch)
    {
        string key = Key(inputs, watch);
        if (!_facts.TryGetValue(key, out var facts))
            _facts[key] = facts = GuidanceOracle.Facts(inputs, watch, StartFacts(watch));
        return facts;
    }

    /// <summary>
    /// The oracle's seat state of a timetable over the route's watches: each sized watch's status, its alone shortage in
    /// whole students by brute force, and each group's shared shortage (together less the sum alone).
    /// </summary>
    /// <param name="inputs">The timetable.</param>
    /// <returns>The seat state; null when no watch of the route has a size.</returns>
    public OracleSeats? SeatsIn(AccessInputs inputs)
    {
        var sized = Watches.Where(w => w.Students.HasValue).OrderBy(w => w.TagId, StringComparer.Ordinal).ToList();
        if (sized.Count == 0) return null;
        string key = string.Join("//", sized.Select(w => Key(inputs, w)));
        if (!_seats.TryGetValue(key, out var seats)) _seats[key] = seats = BuildSeats(inputs, sized);
        return seats;
    }

    /// <summary>Works out the seat state (see <see cref="SeatsIn"/>).</summary>
    private OracleSeats BuildSeats(AccessInputs inputs, List<AccessWatch> sized)
    {
        var sectionById = inputs.Sections.GroupBy(s => s.Id).ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);
        int? SeatsOf(string id) => sectionById.TryGetValue(id, out var s) ? inputs.SeatsOf(s) : null;
        bool skipped = false;

        var status = new Dictionary<string, SeatStatus>(StringComparer.Ordinal);
        var counted = new Dictionary<string, (OracleFacts Facts, SeatDemand Demand, HashSet<(string, string?)> Parts)>(StringComparer.Ordinal);
        foreach (var w in sized)
        {
            var f = FactsIn(inputs, w);
            if (f.Status != WatchStatus.Checked) { status[w.TagId] = SeatStatus.NotChecked; continue; }
            if (!f.HasFullSlate) { status[w.TagId] = SeatStatus.NoFullSlate; continue; }
            if (!f.Space!.Groups.SelectMany(g => g.Candidates).Any(s => inputs.CapOf(s).HasValue)) { status[w.TagId] = SeatStatus.NoCaps; continue; }
            var (slates, capped) = f.Space.List(SeatModel.DefaultMaxWeeks);
            if (capped) { status[w.TagId] = SeatStatus.TooManyWeeks; continue; }
            status[w.TagId] = SeatStatus.Counted;
            var demand = new SeatDemand(w.Students!.Value, slates.Select(s => (IReadOnlyList<string>)s.Select(x => x.Id).ToList()).ToList());
            counted[w.TagId] = (f, demand, f.Space.Groups.Select(g => (g.CourseId, g.ComponentTypeId)).ToHashSet());
        }

        // Counted watches that share a course part are one group (union by part).
        var ids = counted.Keys.Order(StringComparer.Ordinal).ToList();
        var parent = ids.ToDictionary(id => id, id => id, StringComparer.Ordinal);
        string Find(string id) => parent[id] == id ? id : parent[id] = Find(parent[id]);
        for (int i = 0; i < ids.Count; i++)
            for (int j = i + 1; j < ids.Count; j++)
                if (counted[ids[i]].Parts.Overlaps(counted[ids[j]].Parts)) parent[Find(ids[j])] = Find(ids[i]);
        var members = ids.GroupBy(Find).Select(g => g.Order(StringComparer.Ordinal).ToList()).OrderBy(g => g[0], StringComparer.Ordinal).ToList();

        int Brute(IEnumerable<string> watchIds)
        {
            var demands = watchIds.Select(id => counted[id].Demand).ToList();
            string key = string.Join("#", demands.Select(d => $"{d.Students}:{string.Join(";", d.Options.Select(o => string.Join(",", o)))}"))
                + "|" + string.Join(",", demands.SelectMany(d => d.Options.SelectMany(o => o)).Distinct(StringComparer.Ordinal)
                    .Order(StringComparer.Ordinal).Select(id => id + "=" + SeatsOf(id)));
            if (!_brute.TryGetValue(key, out var best)) _brute[key] = best = GuidanceOracle.FewestExtraSeats(demands, SeatsOf);
            if (best is null) { skipped = true; SeatSkips++; return 0; }
            return best.Value;
        }

        var alone = ids.ToDictionary(id => id, id => Brute([id]), StringComparer.Ordinal);
        var groups = members.Select(m =>
        {
            int together = m.Count == 1 ? alone[m[0]] : Brute(m);
            return new OracleSeatGroup(m[0], m, Math.Max(0, together - m.Sum(id => alone[id])));
        }).ToList();
        var groupOf = groups.SelectMany(g => g.WatchIds.Select(id => (id, g.GroupId))).ToDictionary(x => x.id, x => x.GroupId, StringComparer.Ordinal);
        var watches = sized.Select(w => new OracleSeatWatch(w.TagId, status[w.TagId],
            alone.GetValueOrDefault(w.TagId), groupOf.GetValueOrDefault(w.TagId))).ToList();
        return new OracleSeats(watches, groups, skipped);
    }

    /// <summary>
    /// Whether a timetable fixes the route's problem (restated from <c>WatchProblems.IsFixed</c>). Declared: the section
    /// (missing counts as fixed) has no meeting at the ruled-out day and start. NoFullSlate: the watch is checked and has a
    /// full slate, or needs fewer moves than when found (or its moves were unknown and are known now). Stranded: the
    /// section is in a full slate. EveryFixStranded: every section is usable after a fix: in a full slate, or in one under
    /// some fewest-move plan. Narrowed: the watch has a full slate and no finding for the problem's pair of parts.
    /// SeatShortage: the watch is counted and its alone (or, when shared, its group's shared) shortage is zero.
    /// WorseThanStart: no harm since the start.
    /// </summary>
    /// <param name="state">The timetable.</param>
    /// <returns>The answer; null when the oracle cannot say (not exact facts, or the engine's 50-plan limit could differ).</returns>
    public bool? FixedIn(AccessInputs state) => FixedIn(Current, state);

    /// <summary>
    /// Whether a problem is fixed in a timetable (see <see cref="FixedIn(AccessInputs)"/>). A declared problem also needs
    /// every problem the user ticked to fix too (<see cref="RouteProblem.AlsoFix"/>, each judged here by the oracle)
    /// fixed; null when any of those is null.
    /// </summary>
    /// <param name="p">The problem.</param>
    /// <param name="state">The timetable.</param>
    /// <returns>The answer, or null when the oracle cannot say.</returns>
    private bool? FixedIn(RouteProblem p, AccessInputs state)
    {
        if (p.Kind == RouteProblemKind.Declared)
        {
            var section = state.Sections.FirstOrDefault(s => s.Id == p.SectionIds[0]);
            if (section is not null && section.Schedule.Any(m => m.Day == p.Day && m.StartMinutes == p.StartMinutes)) return false;
            bool unsure = false;
            foreach (var own in p.AlsoFix ?? [])
            {
                var answer = FixedIn(own, state);
                if (answer == false) return false;
                if (answer is null) unsure = true;
            }
            return unsure ? null : true;
        }
        var watch = Route.WatchOf(p.WatchId);
        if (p.Kind == RouteProblemKind.SeatShortage)
        {
            var seats = SeatsIn(state);
            var mine = seats?.Of(watch.TagId);
            if (seats is null || mine is null || mine.Status != SeatStatus.Counted) return false;
            if (seats.Skipped) return null;
            if (p.Cause != ShortCause.Shared) return mine.AloneShort == 0;
            var group = seats.Groups.FirstOrDefault(g => g.GroupId == mine.GroupId);
            return group is null || group.SharedShort == 0;
        }
        var facts = FactsIn(state, watch);
        switch (p.Kind)
        {
            case RouteProblemKind.WorseThanStart:
                var start = StartFacts(watch);
                return start.Exact && facts.Exact ? GuidanceOracle.Since(start, facts).Count == 0 : null;
            case RouteProblemKind.NoFullSlate:
                if (facts.Status != WatchStatus.Checked) return false;
                if (facts.HasFullSlate) return true;
                return facts.Moves is int moves && (p.MovesNeeded is not int was || moves < was);
            case RouteProblemKind.Stranded:
                return facts.Status == WatchStatus.Checked && facts.InSomeSlate(p.SectionIds[0]);
            case RouteProblemKind.EveryFixStranded:
                if (facts.Status != WatchStatus.Checked) return false;
                bool? all = true;
                foreach (var id in p.SectionIds)
                {
                    bool? usable = UsableAfterFix(facts, id);
                    if (usable == false) return false;
                    if (usable is null) all = null;
                }
                return all;
            default:
                return facts.Exact ? facts.Status == WatchStatus.Checked && facts.HasFullSlate
                    && !facts.Narrowings.Any(f => f.SamePair(p.Narrowing!)) : null;
        }
    }

    /// <summary>
    /// Whether a section can be in a full slate: now, or, when the watch has none, under some fewest-move plan (the plan's
    /// sections freed). The engine looks at only its first 50 plans, so a "yes" that rests on a watch with more is not
    /// certain.
    /// </summary>
    private static bool? UsableAfterFix(OracleFacts facts, string sectionId)
    {
        if (!facts.CandidateIds.Contains(sectionId)) return false;
        if (facts.HasFullSlate) return facts.InSomeSlate(sectionId);
        if (facts.Moves is null) return false;
        bool usable = facts.Plans.Any(plan => facts.Space!.Exists([sectionId], plan));
        return usable && facts.Plans.Count > UsablePlans ? null : usable;
    }

    /// <summary>
    /// Evaluates a timetable: whether it fixes the problem, every watch's new harms (against the start and the timetable
    /// now), the seat shortages it adds, the new clashes, and whether it is better than now.
    /// </summary>
    /// <param name="state">The timetable judged (the spot dropped, with a swap when one is judged).</param>
    /// <param name="movedIds">The ids of the sections that moved.</param>
    /// <returns>What was found.</returns>
    public OracleEval Evaluate(AccessInputs state, IReadOnlyList<string> movedIds)
    {
        var moved = movedIds.Select(id => Now.Sections.First(s => s.Id == id)).ToList();
        var seatsStart = SeatsIn(Route.Inputs);
        var seatsNow = SeatsIn(Now);
        var seatsState = SeatsIn(state);
        bool uncertain = seatsStart?.Skipped == true || seatsNow?.Skipped == true || seatsState?.Skipped == true;
        var harms = new List<Harm>();
        var skipped = new List<string>();
        var notChecked = new List<string>();
        bool anyChecked = false, improved = false;

        foreach (var w in Watches)
        {
            var start = StartFacts(w);
            var now = FactsIn(Now, w);
            var st = FactsIn(state, w);
            if (moved.Any(w.Covers))
            {
                if (st.Status == WatchStatus.Checked) anyChecked = true;
                else notChecked.Add(w.TagId);
            }
            if (!start.Exact || !now.Exact || !st.Exact) { skipped.Add(w.TagId); continue; }
            harms.AddRange(GuidanceOracle.DropSeatNarrowing(GuidanceOracle.New(start, now, st), seatsState));
            if (GuidanceOracle.Improved(st, now, seatsState, seatsNow)) improved = true;
        }
        if (seatsStart is not null && seatsNow is not null && seatsState is not null && !uncertain)
        {
            var seatHarms = GuidanceOracle.SeatNew(seatsStart, seatsNow, seatsState);
            harms.AddRange(seatHarms);
            if (seatHarms.Count > 0) anyChecked = true;
            if (GuidanceOracle.SeatSince(seatsState, seatsNow).Count > 0) improved = true;
        }
        var clashes = GuidanceOracle.NewClashes(Now, state, movedIds.ToList());
        harms.AddRange(clashes);
        var fixes = FixedIn(state);
        return new OracleEval(state, fixes, harms, clashes.Count, skipped, improved, notChecked, anyChecked, uncertain,
            uncertain || skipped.Count > 0 || fixes is null);
    }

    /// <summary>
    /// Whether a timetable is clean (the test of a swap): it fixes the problem, adds no clash, no
    /// watch is harmed, no seat shortage is added and no watch counted at the start is newly left unchecked in seats; and
    /// every watch covering a moved section was checked (but a watch that also covers the pressed section is exempt: the
    /// verdict already lists it as not checked). Registration risk is not modelled.
    /// </summary>
    /// <param name="state">The timetable.</param>
    /// <param name="movedIds">The ids of the sections that moved.</param>
    /// <param name="pressedId">The pressed section's id.</param>
    /// <returns>True or false; null when something could not be judged and nothing else made it unclean.</returns>
    public bool? IsClean(AccessInputs state, IReadOnlyList<string> movedIds, string pressedId)
    {
        if (GuidanceOracle.NewClashes(Now, state, movedIds.ToList()).Count > 0) return false;
        bool uncertain = false;
        var fixes = FixedIn(state);
        if (fixes == false) return false;
        if (fixes is null) uncertain = true;

        var moved = movedIds.Select(id => Now.Sections.First(s => s.Id == id)).ToList();
        var pressed = Now.Sections.First(s => s.Id == pressedId);
        var seatsState = SeatsIn(state);
        foreach (var w in Watches)
        {
            var st = FactsIn(state, w);
            if (st.Status != WatchStatus.Checked)
            {
                if (moved.Any(w.Covers) && !w.Covers(pressed)) return false;
                continue;
            }
            var start = StartFacts(w);
            var now = FactsIn(Now, w);
            if (!start.Exact || !now.Exact || !st.Exact) { uncertain = true; continue; }
            if (GuidanceOracle.DropSeatNarrowing(GuidanceOracle.New(start, now, st), seatsState).Count > 0) return false;
        }
        var seatsStart = SeatsIn(Route.Inputs);
        var seatsNow = SeatsIn(Now);
        if (seatsStart is not null && seatsNow is not null && seatsState is not null)
        {
            if (seatsStart.Skipped || seatsNow.Skipped || seatsState.Skipped) uncertain = true;
            else
            {
                if (GuidanceOracle.SeatNew(seatsStart, seatsNow, seatsState).Count > 0) return false;
                var newly = GuidanceOracle.SeatUnchecked(seatsStart, seatsState).Except(GuidanceOracle.SeatUnchecked(seatsStart, seatsNow));
                if (newly.Any()) return false;
            }
        }
        return uncertain ? null : true;
    }

    /// <summary>
    /// A clean swap for a spot, by the engine's definition of one: another section with a meeting at the spot's day and
    /// start, of the pressed meeting's length, that can take the pressed meeting's old time (its meeting moves alone and
    /// keeps its length, weeks and room), when the spot changes exactly one meeting of the pressed section; clean as
    /// <see cref="IsClean"/> says for the two moves together. Every candidate partner is tried, in the timetable's order.
    /// </summary>
    /// <param name="spot">The spot.</param>
    /// <returns>The first clean partner (null when none is known clean), and whether some candidate could not be judged.</returns>
    public (SwapPartner? Partner, bool Uncertain) FindCleanSwap(Spot spot)
    {
        var pressed = Now.Sections.First(s => s.Id == spot.SectionId);
        var before = pressed.Schedule;
        if (spot.Schedule.Count != before.Count || (uint)spot.MeetingIndex >= (uint)before.Count) return (null, false);
        int changed = 0;
        for (int i = 0; i < before.Count; i++)
            if (spot.Schedule[i].Day != before[i].Day || spot.Schedule[i].StartMinutes != before[i].StartMinutes) changed++;
        if (changed != 1) return (null, false);

        var meeting = before[spot.MeetingIndex];
        bool uncertain = false;
        foreach (var partner in Now.Sections)
        {
            if (partner.Id == pressed.Id) continue;
            for (int mi = 0; mi < partner.Schedule.Count; mi++)
            {
                var m = partner.Schedule[mi];
                if (m.Day != spot.Day || m.StartMinutes != spot.StartMinutes || m.DurationMinutes != meeting.DurationMinutes) continue;
                var moved = MeetingMover.Move(partner.Schedule, mi, meeting.Day, meeting.StartMinutes, moveAlone: true);
                if (moved.Schedule is not { } schedule) continue;
                var swap = new SwapPartner(partner.Id, mi, schedule);
                var clean = IsClean(spot.ApplyTo(Now, swap), [spot.SectionId, partner.Id], spot.SectionId);
                if (clean == true) return (swap, uncertain);
                if (clean is null) uncertain = true;
            }
        }
        return (null, uncertain);
    }
}
