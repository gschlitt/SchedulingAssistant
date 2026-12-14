using TermPoint.Models;
using TermPoint.Services.Access;
using TermPoint.Services.Access.Guidance;

namespace TermPoint.Tests;

/// <summary>
/// A watch's sections as the layer-2 oracle searches them: the slates of its component groups, found by plain depth-first
/// search over a pairwise compatibility table that the oracle builds itself from <see cref="SectionOverlap.Conflicts"/>
/// and <see cref="CampusRule.Splits"/>. Nothing here is the engine's <c>SlateSearch</c>. A section "freed" for a query
/// conflicts with nothing in time (its campus still counts), as a section moved to a free time does.
/// </summary>
internal sealed class OracleSlates
{
    private readonly Section[] _sections;
    private readonly int[] _groupOf;
    private readonly int[][] _members;
    private readonly bool[,] _timeOk;
    private readonly bool[,] _campusOk;
    private readonly Dictionary<string, int> _indexById = new(StringComparer.Ordinal);
    private readonly bool _oneCampus;

    /// <summary>The component groups, in the order slates pick from them.</summary>
    public IReadOnlyList<ComponentGroup> Groups { get; }

    /// <summary>Builds the compatibility table of a watch's groups.</summary>
    /// <param name="groups">The component groups; a slate takes one candidate from each.</param>
    /// <param name="oneCampus">Whether two in-person sections at different campuses may not share a slate.</param>
    /// <exception cref="ArgumentNullException"><paramref name="groups"/> is null.</exception>
    public OracleSlates(IReadOnlyList<ComponentGroup> groups, bool oneCampus)
    {
        ArgumentNullException.ThrowIfNull(groups);
        Groups = groups;
        _oneCampus = oneCampus;
        var sections = new List<Section>();
        var groupOf = new List<int>();
        _members = new int[groups.Count][];
        for (int g = 0; g < groups.Count; g++)
        {
            _members[g] = new int[groups[g].Candidates.Count];
            for (int k = 0; k < _members[g].Length; k++)
            {
                _members[g][k] = sections.Count;
                _indexById.TryAdd(groups[g].Candidates[k].Id, sections.Count);
                sections.Add(groups[g].Candidates[k]);
                groupOf.Add(g);
            }
        }
        _sections = sections.ToArray();
        _groupOf = groupOf.ToArray();
        int n = _sections.Length;
        _timeOk = new bool[n, n];
        _campusOk = new bool[n, n];
        for (int i = 0; i < n; i++)
            for (int j = 0; j < n; j++)
            {
                _timeOk[i, j] = _campusOk[i, j] = true;
                if (i == j || _groupOf[i] == _groupOf[j]) continue;
                _timeOk[i, j] = !SectionOverlap.Conflicts(_sections[i], _sections[j]);
                _campusOk[i, j] = !CampusRule.Splits(_sections[i], _sections[j]);
            }
    }

    /// <summary>Whether a section is a candidate of one of the groups.</summary>
    /// <param name="sectionId">The section's id.</param>
    /// <returns><c>true</c> when it is.</returns>
    public bool IsCandidate(string sectionId) => _indexById.ContainsKey(sectionId);

    /// <summary>Whether two sections of different groups may share a slate, given the freed ones.</summary>
    private bool Compatible(int i, int j, bool[] freed) =>
        (_timeOk[i, j] || freed[i] || freed[j]) && (!_oneCampus || _campusOk[i, j]);

    /// <summary>
    /// Whether at least one slate exists that holds all the given sections (so each is "usable"), with some sections freed.
    /// </summary>
    /// <param name="forced">Sections the slate must contain; null for none. A section that is not a candidate makes it false.</param>
    /// <param name="freed">Sections moved to a free time; null for none; ids that are not candidates are ignored.</param>
    /// <returns><c>true</c> when such a slate exists (always, for no groups and nothing forced).</returns>
    public bool Exists(IEnumerable<string>? forced = null, IEnumerable<string>? freed = null)
    {
        var forcedOf = new int[Groups.Count];
        Array.Fill(forcedOf, -1);
        foreach (var id in forced ?? [])
        {
            if (!_indexById.TryGetValue(id, out int s)) return false;
            int g = _groupOf[s];
            if (forcedOf[g] >= 0 && forcedOf[g] != s) return false;
            forcedOf[g] = s;
        }
        var freedMask = new bool[_sections.Length];
        foreach (var id in freed ?? [])
            if (_indexById.TryGetValue(id, out int s)) freedMask[s] = true;

        var pick = new int[Groups.Count];
        bool Go(int g)
        {
            if (g == Groups.Count) return true;
            foreach (int s in forcedOf[g] >= 0 ? new[] { forcedOf[g] } : _members[g])
            {
                bool ok = true;
                for (int p = 0; p < g && ok; p++) ok = Compatible(pick[p], s, freedMask);
                if (!ok) continue;
                pick[g] = s;
                if (Go(g + 1)) return true;
            }
            return false;
        }
        return Go(0);
    }

    /// <summary>Every full slate (one candidate per group, pairwise compatible), in group order, up to a cap.</summary>
    /// <param name="cap">The most slates to list; the search stops when it finds one more.</param>
    /// <returns>The slates (each in group order) and whether there were more than <paramref name="cap"/>.</returns>
    public (List<Section[]> Slates, bool Capped) List(int cap)
    {
        var result = new List<Section[]>();
        var none = new bool[_sections.Length];
        var pick = new int[Groups.Count];
        bool capped = false;
        void Go(int g)
        {
            if (capped) return;
            if (g == Groups.Count)
            {
                if (result.Count >= cap) { capped = true; return; }
                result.Add(pick.Select(i => _sections[i]).ToArray());
                return;
            }
            foreach (int s in _members[g])
            {
                bool ok = true;
                for (int p = 0; p < g && ok; p++) ok = Compatible(pick[p], s, none);
                if (!ok) continue;
                pick[g] = s;
                Go(g + 1);
            }
        }
        Go(0);
        return (result, capped);
    }
}

/// <summary>
/// What the oracle knows of one watch in one timetable. Mirrors <see cref="WatchFacts"/> field by field, but is worked
/// out by listing every slate and trying every set of freed sections.
/// </summary>
/// <param name="WatchId">The watch's tag id.</param>
/// <param name="Status">How far the watch could be checked.</param>
/// <param name="HasFullSlate">Whether some full slate exists.</param>
/// <param name="CandidateIds">Every candidate section's id.</param>
/// <param name="Stranded">With a full slate: the candidates in no slate.</param>
/// <param name="Moves">0 with a full slate; otherwise the fewest candidates with a time to free (campus kept) for a full slate, at most <see cref="WatchFacts.MaxMoves"/>; null when none.</param>
/// <param name="EveryFix">Without a full slate: the candidates (not freed) in no slate under every fewest-move plan; null when there are more than <see cref="WatchFacts.MaxPlans"/> plans (the engine judges the first ones only; see <see cref="Exact"/>).</param>
/// <param name="Plans">Every fewest-move plan, each a sorted list of ids; empty with a full slate or when none is within the limit.</param>
/// <param name="Narrowings">With a full slate: the narrowings (subset-enumerating oracle).</param>
/// <param name="Trapped">With a full slate: the trapped pairing keys of the inside exposures (<see cref="InsideExposure.PairKey"/>).</param>
/// <param name="Exact">
/// Whether the oracle can promise the engine's answer: false when the plans outnumber <see cref="WatchFacts.MaxPlans"/>
/// (the engine's every-fix is then from the first 200 it found, which the oracle cannot name), or when the route's start
/// facts, which these were worked out against, were not exact. A comparison resting on inexact facts is skipped and counted.
/// </param>
/// <param name="Space">The watch's slate space; null when the watch was not checked.</param>
internal sealed record OracleFacts(
    string WatchId,
    WatchStatus Status,
    bool HasFullSlate,
    IReadOnlySet<string> CandidateIds,
    IReadOnlySet<string> Stranded,
    int? Moves,
    IReadOnlySet<string>? EveryFix,
    IReadOnlyList<IReadOnlyList<string>> Plans,
    IReadOnlyList<NarrowingFinding> Narrowings,
    IReadOnlySet<string> Trapped,
    bool Exact,
    OracleSlates? Space)
{
    /// <summary>Whether a section is in a full slate of the watch (it is a candidate and not stranded).</summary>
    /// <param name="sectionId">The section's id.</param>
    /// <returns><c>true</c> when the watch has a full slate and the section is in one.</returns>
    public bool InSomeSlate(string sectionId) => HasFullSlate && CandidateIds.Contains(sectionId) && !Stranded.Contains(sectionId);
}

/// <summary>What the subset-enumerating narrowing oracle expects of one finding; the shortfall is the exact fraction Numerator / Denominator.</summary>
internal sealed record ExpectedNarrowing(PartKey Narrowed, PartKey Reached, int Sister, int ReachedSize, int Seats,
    List<string> SectionIds, List<string> ReachIds, List<string> OutIds, long Numerator, long Denominator)
{
    /// <summary>The finding as the engine's data type, so oracle harms can be compared with the engine's.</summary>
    /// <returns>The finding.</returns>
    public NarrowingFinding ToFinding() =>
        new(Narrowed, Reached, Sister, ReachedSize, Seats, SectionIds, ReachIds, OutIds, (double)Numerator / Denominator);
}

/// <summary>One part (a component group) of a watch as the inside-exposure oracle sees it.</summary>
/// <param name="Group">The group.</param>
/// <param name="Seats">The candidates in some full slate, in candidate order.</param>
/// <param name="Demand">Indexes into <paramref name="Seats"/> of the sections that count as students' demand (not stranded at the start).</param>
internal sealed record OraclePart(ComponentGroup Group, List<Section> Seats, List<int> Demand);

/// <summary>One pair of parts the inside-exposure oracle looked at.</summary>
/// <param name="First">The first part (earlier in group order).</param>
/// <param name="Second">The second part.</param>
/// <param name="Narrowed">Whether the pair is narrowed in either direction (plain flow).</param>
/// <param name="Flow">The max flow of the pair's full network (the seats of the first part to those of the second).</param>
/// <param name="Target">a * b: the flow a fair split needs.</param>
internal sealed record OraclePair(OraclePart First, OraclePart Second, bool Narrowed, long Flow, long Target)
{
    /// <summary>Whether either part has a spare seat beyond its demand.</summary>
    public bool HasSpare => First.Seats.Count > First.Demand.Count || Second.Seats.Count > Second.Demand.Count;
}

/// <summary>The inside-exposure oracle's answer for a watch with a full slate.</summary>
/// <param name="Parts">The parts with at least two demand sections.</param>
/// <param name="Pairs">Every pair of those parts.</param>
/// <param name="Trapped">The trapped pairings, as <see cref="InsideExposure.PairKey"/> keys.</param>
internal sealed record InsideOracleResult(List<OraclePart> Parts, List<OraclePair> Pairs, HashSet<string> Trapped);

/// <summary>
/// The layer-2 oracle (charter, "How we'll know it's right"): slow, obvious versions of what the access guidance engine
/// works out with caches, pruning and shortcuts. It lists every slate, tries every set of freed sections, enumerates
/// every subset for narrowing and every way to seat whole students, and restates harm, fixes, clashes and "improved"
/// from the engine's documentation in plain code, with no caches.
///
/// <para><b>Shared with the engine</b> (1.2.5 definitions with their own tests): <see cref="SectionOverlap.Conflicts"/>,
/// <see cref="CampusRule"/>, <c>WatchSearch.Of</c> (only to learn a watch's candidates, parts and status),
/// <see cref="Spot"/> and <see cref="Placements"/> (to make spots and timetables), <see cref="MeetingMover"/> (a swap
/// partner's schedule), the seat accessors of <see cref="AccessInputs"/>, <see cref="InsideExposure.PairKey"/> and the
/// engine's data records (<see cref="Harm"/>, <see cref="NarrowingFinding"/>). <b>Restated here:</b> slates, facts,
/// fewest moves, every-fix, narrowing, inside exposures, <c>WatchHarm</c>, the narrowing drop, new clashes,
/// <c>WatchProblems.IsFixed</c>, seat shortages, <c>Improvement</c>.</para>
///
/// <para>This file holds the facts (slates, moves, narrowing, inside exposures); the harm, clash and seat parts are in
/// <c>GuidanceOracleHarm.cs</c> and <c>GuidanceOracleSeats.cs</c>, and the route-bound evaluation in
/// <c>GuidanceOracleRoute.cs</c>.</para>
/// </summary>
internal static partial class GuidanceOracle
{
    /// <summary>The most full slates the oracle will list for one watch before giving up (a test timetable that large is a mistake).</summary>
    private const int MaxListedSlates = 2_000_000;

    /// <summary>
    /// Works out a watch's facts in one timetable from scratch.
    ///
    /// <para>With a full slate: the stranded sections are the candidates in no listed slate, moves are 0, and narrowing
    /// and inside exposures are worked out with the sections stranded at the route's start (and, when they had no full
    /// slate, stranded under every fix) as seats but not demand. Without one: the fewest moves are found by trying every
    /// set of 1, 2, ... candidates with a time (at most <see cref="WatchFacts.MaxMoves"/>), the plans are every such set
    /// that gives a full slate, and every-fix is the intersection over all plans of the candidates (not freed) in no slate
    /// once the plan is freed. With more than <see cref="WatchFacts.MaxPlans"/> plans the every-fix is not given
    /// (<see cref="OracleFacts.EveryFix"/> is null and the facts are not <see cref="OracleFacts.Exact"/>).</para>
    /// </summary>
    /// <param name="inputs">The timetable.</param>
    /// <param name="watch">The watch.</param>
    /// <param name="atStart">The watch's facts at the route's start, or null for the start itself.</param>
    /// <returns>The facts.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="inputs"/> or <paramref name="watch"/> is null.</exception>
    /// <exception cref="InvalidOperationException">The watch has more full slates than the oracle will list.</exception>
    public static OracleFacts Facts(AccessInputs inputs, AccessWatch watch, OracleFacts? atStart)
    {
        ArgumentNullException.ThrowIfNull(inputs);
        ArgumentNullException.ThrowIfNull(watch);
        var search = WatchSearch.Of(inputs, watch);
        string id = watch.TagId;
        var none = new HashSet<string>(StringComparer.Ordinal);
        if (search.Status != WatchStatus.Checked)
            return new OracleFacts(id, search.Status, false, none, none, null, none, [], [], none, true, null);

        var space = new OracleSlates(search.Groups, !watch.MultiCampus);
        var candidateIds = search.Candidates.Select(s => s.Id).ToHashSet(StringComparer.Ordinal);
        var (slates, capped) = space.List(MaxListedSlates);
        if (capped) throw new InvalidOperationException($"Watch {id} has more than {MaxListedSlates} slates.");

        if (slates.Count > 0)
        {
            var used = slates.SelectMany(s => s.Select(x => x.Id)).ToHashSet(StringComparer.Ordinal);
            var stranded = candidateIds.Where(c => !used.Contains(c)).ToHashSet(StringComparer.Ordinal);
            var skip = atStart is null
                ? new HashSet<string>(StringComparer.Ordinal)
                : atStart.Stranded.Union(atStart.EveryFix ?? none).ToHashSet(StringComparer.Ordinal);
            var narrowings = Narrowings(space, skip).Select(e => e.ToFinding()).ToList();
            var trapped = InsideExposures(space, skip).Trapped;
            return new OracleFacts(id, WatchStatus.Checked, true, candidateIds, stranded, 0, none, [], narrowings, trapped,
                atStart?.Exact ?? true, space);
        }

        var timed = search.Candidates.Where(s => s.Schedule.Count > 0).Select(s => s.Id).ToList();
        var (moves, plans) = FewestMoves(space, timed, WatchFacts.MaxMoves);
        IReadOnlySet<string>? everyFix = none;
        if (moves is not null)
        {
            if (plans.Count > WatchFacts.MaxPlans) everyFix = null;
            else
            {
                HashSet<string>? common = null;
                foreach (var plan in plans)
                {
                    var under = candidateIds.Where(c => !plan.Contains(c) && !space.Exists([c], plan));
                    if (common is null) common = under.ToHashSet(StringComparer.Ordinal);
                    else common.IntersectWith(under);
                }
                everyFix = common ?? none;
            }
        }
        return new OracleFacts(id, WatchStatus.Checked, false, candidateIds, none, moves, everyFix, plans, [], none,
            everyFix is not null || moves is null, space);
    }

    /// <summary>
    /// The fewest candidates with a time to free (campus kept) so a full slate exists, and every set of that size that
    /// does it. Tries every set of one, two, ... up to the limit. One obvious shortcut, true by monotonicity: when even
    /// freeing every candidate with a time leaves no slate, no set does.
    /// </summary>
    /// <param name="space">The watch's slate space (with no full slate).</param>
    /// <param name="timedIds">The ids of the candidates with a time, in candidate order.</param>
    /// <param name="limit">The most sections to free.</param>
    /// <returns>The moves and the plans (each sorted ordinally); null and none when no set within the limit works.</returns>
    private static (int? Moves, IReadOnlyList<IReadOnlyList<string>> Plans) FewestMoves(
        OracleSlates space, IReadOnlyList<string> timedIds, int limit)
    {
        if (!space.Exists(freed: timedIds)) return (null, []);
        for (int k = 1; k <= limit && k <= timedIds.Count; k++)
        {
            var plans = new List<IReadOnlyList<string>>();
            var chosen = new List<string>();
            void Choose(int from)
            {
                if (chosen.Count == k)
                {
                    if (space.Exists(freed: chosen)) plans.Add(chosen.Order(StringComparer.Ordinal).ToList());
                    return;
                }
                for (int i = from; i <= timedIds.Count - (k - chosen.Count); i++)
                {
                    chosen.Add(timedIds[i]);
                    Choose(i + 1);
                    chosen.RemoveAt(chosen.Count - 1);
                }
            }
            Choose(0);
            if (plans.Count > 0) return (k, plans);
        }
        return (null, []);
    }

    /// <summary>
    /// The wireframe's narrowings, followed literally and independently of the engine's <c>SlateSearch</c>: every subset
    /// of a part's demand is tried, the shortfall is an exact fraction, and within a pair the worst wins with ties going to
    /// the smaller set, then to the part earlier in group order.
    /// </summary>
    /// <param name="groups">The watch's component groups.</param>
    /// <param name="oneCampus">Whether the one-campus rule applies.</param>
    /// <param name="skip">The sections stranded at the route's start: seats, not demand.</param>
    /// <returns>The findings, one per narrowed pair of parts; empty without a full slate.</returns>
    public static List<ExpectedNarrowing> Narrowings(IReadOnlyList<ComponentGroup> groups, bool oneCampus, IReadOnlySet<string> skip) =>
        Narrowings(new OracleSlates(groups, oneCampus), skip);

    /// <summary>The narrowings over a prepared slate space (see <see cref="Narrowings(IReadOnlyList{ComponentGroup}, bool, IReadOnlySet{string})"/>).</summary>
    /// <param name="space">The slate space.</param>
    /// <param name="skip">The sections stranded at the route's start: seats, not demand.</param>
    /// <returns>The findings; empty without a full slate.</returns>
    public static List<ExpectedNarrowing> Narrowings(OracleSlates space, IReadOnlySet<string> skip)
    {
        var result = new List<ExpectedNarrowing>();
        if (!space.Exists()) return result;
        var parts = space.Groups.Select(g =>
        {
            var seats = g.Candidates.Where(s => space.Exists([s.Id])).ToList();
            var demand = seats.Where(s => !skip.Contains(s.Id)).ToList();
            return (Group: g, Seats: seats, Demand: demand);
        }).Where(p => p.Demand.Count >= 2).ToList();

        for (int i = 0; i < parts.Count; i++)
            for (int j = i + 1; j < parts.Count; j++)
            {
                ExpectedNarrowing? worst = null;
                foreach (var (x, y) in new[] { (parts[i], parts[j]), (parts[j], parts[i]) })
                {
                    int bits = x.Demand.Count;
                    var reach = x.Demand.Select(a => y.Seats.Select(s => space.Exists([a.Id, s.Id])).ToArray()).ToArray();
                    for (int mask = 1; mask < (1 << bits); mask++)
                    {
                        var chosen = Enumerable.Range(0, bits).Where(k => (mask & (1 << k)) != 0).ToList();
                        var reached = Enumerable.Range(0, y.Seats.Count).Where(m => chosen.Any(k => reach[k][m])).ToList();
                        long num = (long)chosen.Count * y.Demand.Count - (long)reached.Count * x.Demand.Count;
                        long den = (long)x.Demand.Count * y.Demand.Count;
                        if (num <= 0) continue;
                        bool better = worst is null
                            || num * worst.Denominator > worst.Numerator * den
                            || (num * worst.Denominator == worst.Numerator * den && chosen.Count < worst.SectionIds.Count);
                        if (!better) continue;
                        worst = new ExpectedNarrowing(
                            new PartKey(x.Group.CourseId, x.Group.ComponentTypeId),
                            new PartKey(y.Group.CourseId, y.Group.ComponentTypeId),
                            x.Demand.Count, y.Demand.Count, y.Seats.Count,
                            chosen.Select(k => x.Demand[k].Id).ToList(),
                            reached.Select(m => y.Seats[m].Id).ToList(),
                            Enumerable.Range(0, y.Seats.Count).Where(m => !reached.Contains(m)).Select(m => y.Seats[m].Id).ToList(),
                            num, den);
                    }
                }
                if (worst is not null) result.Add(worst);
            }
        return result;
    }

    /// <summary>The max flow of a dense capacity matrix by Edmonds-Karp (written for the oracle, shares nothing with the engine).</summary>
    /// <param name="capacity">The capacities.</param>
    /// <param name="source">The source node.</param>
    /// <param name="sink">The sink node.</param>
    /// <returns>The max flow.</returns>
    private static long MaxFlow(long[,] capacity, int source, int sink)
    {
        int n = capacity.GetLength(0);
        var residual = (long[,])capacity.Clone();
        long total = 0;
        while (true)
        {
            var parent = new int[n];
            Array.Fill(parent, -1);
            parent[source] = source;
            var queue = new Queue<int>();
            queue.Enqueue(source);
            while (queue.Count > 0 && parent[sink] < 0)
            {
                int u = queue.Dequeue();
                for (int v = 0; v < n; v++)
                    if (parent[v] < 0 && residual[u, v] > 0) { parent[v] = u; queue.Enqueue(v); }
            }
            if (parent[sink] < 0) return total;
            long push = long.MaxValue;
            for (int v = sink; v != source; v = parent[v]) push = Math.Min(push, residual[parent[v], v]);
            for (int v = sink; v != source; v = parent[v]) { residual[parent[v], v] -= push; residual[v, parent[v]] += push; }
            total += push;
        }
    }

    /// <summary>An effectively unbounded capacity for the together edges of a pair's network.</summary>
    private const long Big = 1_000_000;

    /// <summary>
    /// The pair's network as a matrix: node 0 source, then the first seats, then the second seats, then the sink.
    /// Source edges carry <paramref name="sourceCap"/> per first-part index.
    /// </summary>
    private static long[,] Network(int firstCount, int secondCount, bool[,] together, Func<int, long> sourceCap, long sinkCap)
    {
        int n = firstCount + secondCount + 2, sink = n - 1;
        var cap = new long[n, n];
        for (int x = 0; x < firstCount; x++) cap[0, 1 + x] = sourceCap(x);
        for (int x = 0; x < firstCount; x++)
            for (int y = 0; y < secondCount; y++)
                if (together[x, y]) cap[1 + x, 1 + firstCount + y] = Big;
        for (int y = 0; y < secondCount; y++) cap[1 + firstCount + y, sink] = sinkCap;
        return cap;
    }

    /// <summary>
    /// Whether a direction is narrowed, by the plain flow: with only the demand seats of <paramref name="x"/> on the
    /// source side, every unit must be placed (flow = b * |demand|).
    /// </summary>
    private static bool Narrowed(OraclePart x, OraclePart y, Func<int, int, bool> together)
    {
        int a = x.Demand.Count, b = y.Demand.Count;
        var matrix = new bool[x.Seats.Count, y.Seats.Count];
        for (int i = 0; i < x.Seats.Count; i++)
            for (int j = 0; j < y.Seats.Count; j++) matrix[i, j] = together(i, j);
        var demand = x.Demand.ToHashSet();
        long flow = MaxFlow(Network(x.Seats.Count, y.Seats.Count, matrix, i => demand.Contains(i) ? b : 0, a), 0,
            x.Seats.Count + y.Seats.Count + 1);
        return flow < (long)a * b;
    }

    /// <summary>
    /// The inside exposures by an independent plain flow (never the engine's <c>FlowGraph</c>): for every pair of parts
    /// with no narrowing, a together pairing is trapped when no full seating (a flow of value a*b) uses it, decided by
    /// forcing one unit through the pairing and asking whether the rest can still reach a*b - 1 (valid because the flow
    /// polytope is integral).
    /// </summary>
    /// <param name="groups">The watch's component groups.</param>
    /// <param name="oneCampus">Whether the one-campus rule applies.</param>
    /// <param name="skip">The sections stranded at the route's start: seats, not demand.</param>
    /// <returns>The parts, the pairs and the trapped pairings; empty without a full slate.</returns>
    public static InsideOracleResult InsideExposures(IReadOnlyList<ComponentGroup> groups, bool oneCampus, IReadOnlySet<string> skip) =>
        InsideExposures(new OracleSlates(groups, oneCampus), skip);

    /// <summary>The inside exposures over a prepared slate space (see <see cref="InsideExposures(IReadOnlyList{ComponentGroup}, bool, IReadOnlySet{string})"/>).</summary>
    /// <param name="space">The slate space.</param>
    /// <param name="skip">The sections stranded at the route's start: seats, not demand.</param>
    /// <returns>The parts, the pairs and the trapped pairings; empty without a full slate.</returns>
    public static InsideOracleResult InsideExposures(OracleSlates space, IReadOnlySet<string> skip)
    {
        var parts = new List<OraclePart>();
        var pairs = new List<OraclePair>();
        var trapped = new HashSet<string>(StringComparer.Ordinal);
        if (!space.Exists()) return new InsideOracleResult(parts, pairs, trapped);

        foreach (var g in space.Groups)
        {
            var seats = g.Candidates.Where(s => space.Exists([s.Id])).ToList();
            var demand = Enumerable.Range(0, seats.Count).Where(k => !skip.Contains(seats[k].Id)).ToList();
            if (demand.Count >= 2) parts.Add(new OraclePart(g, seats, demand));
        }
        for (int i = 0; i < parts.Count; i++)
            for (int j = i + 1; j < parts.Count; j++)
            {
                var first = parts[i];
                var second = parts[j];
                int fc = first.Seats.Count, sc = second.Seats.Count;
                var together = new bool[fc, sc];
                for (int x = 0; x < fc; x++)
                    for (int y = 0; y < sc; y++) together[x, y] = space.Exists([first.Seats[x].Id, second.Seats[y].Id]);

                bool narrowed = Narrowed(first, second, (x, y) => together[x, y]) || Narrowed(second, first, (x, y) => together[y, x]);
                int a = first.Demand.Count, b = second.Demand.Count;
                long target = (long)a * b;
                var full = Network(fc, sc, together, _ => b, a);
                long flow = MaxFlow(full, 0, fc + sc + 1);
                pairs.Add(new OraclePair(first, second, narrowed, flow, target));
                if (narrowed || flow > target) continue;

                for (int x = 0; x < fc; x++)
                    for (int y = 0; y < sc; y++)
                    {
                        if (!together[x, y]) continue;
                        var forced = (long[,])full.Clone();
                        forced[0, 1 + x] -= 1;
                        forced[1 + fc + y, fc + sc + 1] -= 1;
                        if (MaxFlow(forced, 0, fc + sc + 1) < target - 1)
                            trapped.Add(InsideExposure.PairKey(first.Seats[x].Id, second.Seats[y].Id));
                    }
            }
        return new InsideOracleResult(parts, pairs, trapped);
    }
}
