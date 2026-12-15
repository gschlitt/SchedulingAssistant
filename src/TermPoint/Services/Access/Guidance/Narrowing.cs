using TermPoint.Models;

namespace TermPoint.Services.Access.Guidance;

/// <summary>One component group of a course, named without holding its sections.</summary>
/// <param name="CourseId">The course id.</param>
/// <param name="ComponentTypeId">The component's section type id, or null for a course with at most one component.</param>
public sealed record PartKey(string CourseId, string? ComponentTypeId);

/// <summary>
/// A part whose sections between them reach too few of another part's sections: with the fair share of students
/// per section, some sections would be overfull. Immutable; pure data.
/// </summary>
/// <param name="Narrowed">The part whose sections reach too few (A).</param>
/// <param name="Reached">The other part (B).</param>
/// <param name="SisterCount">A's size for the fair share: sections usable at the start and now.</param>
/// <param name="ReachedPartSize">B's size for the fair share, counted the same way.</param>
/// <param name="Seats">B's sections usable now.</param>
/// <param name="SectionIds">The worst set S of A's sections, in stable section order.</param>
/// <param name="ReachIds">B's sections S can reach together with each of them in a full slate.</param>
/// <param name="OutOfReachIds">B's usable sections S cannot reach.</param>
/// <param name="Shortfall">|S|/SisterCount minus |ReachIds|/ReachedPartSize; always above zero.</param>
public sealed record NarrowingFinding(
    PartKey Narrowed,
    PartKey Reached,
    int SisterCount,
    int ReachedPartSize,
    int Seats,
    IReadOnlyList<string> SectionIds,
    IReadOnlyList<string> ReachIds,
    IReadOnlyList<string> OutOfReachIds,
    double Shortfall)
{
    /// <summary>How many of B's sections S's students need: ceil(|S| * ReachedPartSize / SisterCount).</summary>
    public int Need => (int)Math.Ceiling(SectionIds.Count * (double)ReachedPartSize / SisterCount - 1e-9);

    /// <summary>
    /// Whether another finding is about the same unordered pair of parts: the short direction can flip between two
    /// timetables, and it is still the same pair.
    /// </summary>
    /// <param name="other">The other finding.</param>
    /// <returns><c>true</c> when both name the same two parts, in either order.</returns>
    internal bool SamePair(NarrowingFinding other) =>
        (Narrowed == other.Narrowed && Reached == other.Reached)
        || (Narrowed == other.Reached && Reached == other.Narrowed);
}

/// <summary>
/// The fair-share narrowing finder. Pure and static.
///
/// <para><b>Why max flow.</b> The rule is Hall's condition with weights: every set S of A's sections needs at least
/// |S| * |B| / |A| of B's. The wireframe enumerated subsets of S and skipped parts over twelve sections. The worst S
/// maximises b*|S| - a*|N(S)| (a = |A|, b = |B|, N(S) the seats S reaches), which is a min cut of a small network:
/// source to each A section with capacity b, each A section to every seat it reaches without limit, each seat to the
/// sink with capacity a. The value is b*a minus the max flow, and S is the A sections still reachable from the source
/// in the residual network (the smallest worst set). That is exact at any size and needs no subset search.</para>
///
/// <para><b>Seats versus demand.</b> A part's <i>seats</i> are its sections usable now; its <i>demand</i> (and so its
/// size, the fair-share denominator) are the seats not stranded at the route's start. A section a move un-strands
/// therefore adds seats others can reach but no demand (counting it raised everyone's fair share and made a fix look
/// like narrowing: GEOE-Y3), and a section a move strands leaves its part's size (it is reported as stranded, not
/// again as everyone else's narrowing).</para>
/// </summary>
internal static class Narrowing
{
    /// <summary>One part: its seats (usable sections) and which of them are demand.</summary>
    private sealed class Part
    {
        /// <summary>The part's group.</summary>
        public required ComponentGroup Group { get; init; }

        /// <summary>The group's index in the watch's groups.</summary>
        public required int GroupIndex { get; init; }

        /// <summary>Each seat's index in the group's candidates.</summary>
        public required List<int> CandidateIndex { get; init; }

        /// <summary>The usable sections, in candidate order.</summary>
        public required List<Section> Seats { get; init; }

        /// <summary>Indexes into <see cref="Seats"/> of the sections that are demand, ascending.</summary>
        public required List<int> Demand { get; init; }

        /// <summary>The part's size for the fair share: its demand.</summary>
        public int Size => Demand.Count;
    }

    /// <summary>The worst set of one direction.</summary>
    /// <param name="Value">b*|S| - a*|N(S)|, above zero; the shortfall is Value / (a*b).</param>
    /// <param name="Demand">Indexes into the narrowed part's seats of S, ascending.</param>
    /// <param name="Reach">Indexes into the reached part's seats of N(S), ascending.</param>
    private sealed record Worst(long Value, List<int> Demand, List<int> Reach);

    /// <summary>
    /// Per unordered pair of parts with at least two sections each: the worst shortfall over both directions (exact,
    /// any size: max flow, never a subset limit). Parts whose size is below two are skipped (with one section,
    /// anything unreached is stranded, not narrowed). Ties between directions, compared exactly: fewer sections in
    /// S, then the part earlier in group order as A. At most one finding per pair; findings are in pair order. Only
    /// with a full slate.
    /// </summary>
    /// <param name="groups">The watch's component groups, in stable order.</param>
    /// <param name="search">The slate search over those groups.</param>
    /// <param name="strandedAtStart">Sections stranded at the route's start: seats, but not demand.</param>
    /// <returns>The findings, at most one per pair of parts; empty without a full slate.</returns>
    internal static IReadOnlyList<NarrowingFinding> Find(
        IReadOnlyList<ComponentGroup> groups, SlateSearch search, IReadOnlySet<string> strandedAtStart) =>
        Run(groups, search, strandedAtStart, withExposures: false).Narrowings;

    /// <summary>
    /// The narrowing findings (exactly <see cref="Find"/>'s) and, for every pair of parts with no narrowing finding,
    /// the inside exposures (see <see cref="InsideExposure"/>). The together matrix of a pair is worked out once for both.
    /// Only with a full slate.
    ///
    /// <para><b>Inside exposures, method.</b> For a pair with no narrowing: a and b are the parts' demand counts and
    /// R = a * b. The network runs source to <i>every</i> seat of the first part (capacity b; spare seats included,
    /// unlike narrowing's worst set), each together pair (x, y) unbounded, and every seat of the second part to the
    /// sink (capacity a). Its max flow M is at least R without narrowing. M above R is slack: nothing is trapped. With
    /// M equal to R, a together pairing is trapped exactly when its edge carries no flow and x and y lie in different
    /// strongly connected components of the residual graph (source and sink included): only a residual cycle through
    /// the edge could route a unit over it. Each trapped pairing is described from one of two sides: the nodes
    /// reachable from y in the residual graph, not passing through source or sink, are the needy group (in x's part)
    /// and its options (in y's part), x the outsider; or the nodes that can reach x are the needy group (y's part), its
    /// options (x's part), y the outsider. The smaller description wins (a tie goes to the first side). Pairings with
    /// the same needy part, group and options merge into one finding.</para>
    /// </summary>
    /// <param name="groups">The watch's component groups, in stable order.</param>
    /// <param name="search">The slate search over those groups.</param>
    /// <param name="strandedAtStart">Sections stranded at the route's start: seats, but not demand.</param>
    /// <param name="hint">
    /// What is known from the timetable now, when <paramref name="search"/> is a timetable with some sections moved
    /// (<see cref="TogetherHint"/>); null to search every pair. Used only when it fits the search; the answers are the
    /// same either way, only faster.
    /// </param>
    /// <returns>Both lists; empty without a full slate. Inside exposures are ordered by pair, then needy part (first before second), then the group's first section.</returns>
    /// <param name="inFull">
    /// Whether a section is in some full slate of <paramref name="search"/>, when the caller already asks it (exactly
    /// <see cref="SlateSearch.ExistsWith"/>'s answer); null to ask the search.
    /// </param>
    internal static PairFindings FindAll(
        IReadOnlyList<ComponentGroup> groups, SlateSearch search, IReadOnlySet<string> strandedAtStart,
        TogetherHint? hint = null, Func<Section, bool>? inFull = null) =>
        Run(groups, search, strandedAtStart, withExposures: true, hint, inFull);

    /// <summary>
    /// The one pass behind <see cref="Find"/> and <see cref="FindAll"/>. With a hint, two shortcuts that change no
    /// answer: a pair's together table starts from the press's shared table (<see cref="TogetherHint.AvoidTableFor"/>),
    /// and a pair's answer is looked up by everything it depends on (both parts' seats and demand, and the table), so a
    /// pair a move did not change is not worked out again (<see cref="TogetherNow.Outcomes"/>).
    /// </summary>
    private static PairFindings Run(
        IReadOnlyList<ComponentGroup> groups, SlateSearch search, IReadOnlySet<string> strandedAtStart, bool withExposures,
        TogetherHint? hint = null, Func<Section, bool>? inFull = null)
    {
        inFull ??= search.ExistsWith;
        if (hint is not null && !hint.Fits(search)) hint = null;
        var findings = new List<NarrowingFinding>();
        var insideExposures = new List<InsideExposure>();
        if (!search.Exists()) return new PairFindings(findings, insideExposures);

        var parts = new List<Part>();
        for (int g = 0; g < groups.Count; g++)
        {
            var group = groups[g];
            var index = Enumerable.Range(0, group.Candidates.Count).Where(k => inFull(group.Candidates[k])).ToList();
            var seats = index.Select(k => group.Candidates[k]).ToList();
            var demand = Enumerable.Range(0, seats.Count).Where(k => !strandedAtStart.Contains(seats[k].Id)).ToList();
            if (demand.Count >= 2) parts.Add(new Part { Group = group, GroupIndex = g, CandidateIndex = index, Seats = seats, Demand = demand });
        }

        for (int i = 0; i < parts.Count; i++)
            for (int j = i + 1; j < parts.Count; j++)
            {
                var first = parts[i];
                var second = parts[j];
                var together = new bool[first.Seats.Count, second.Seats.Count];
                var shared = hint?.AvoidTableFor(first.GroupIndex, second.GroupIndex, first.Group, second.Group);
                for (int x = 0; x < first.Seats.Count; x++)
                    for (int y = 0; y < second.Seats.Count; y++)
                        together[x, y] = shared is null
                            ? search.ExistsWithAll([first.Seats[x], second.Seats[y]])
                            : hint!.Together(search, shared, first.Seats[x], first.CandidateIndex[x], second.Seats[y], second.CandidateIndex[y]);

                if (hint is null)
                {
                    AddPair(PairOutcome(first, second, together, withExposures), findings, insideExposures);
                    continue;
                }
                var key = OutcomeKey(first, second, together, withExposures);
                AddPair(hint.Outcomes.GetOrAdd(key, _ => PairOutcome(first, second, together, withExposures)), findings, insideExposures);
            }
        return new PairFindings(findings, insideExposures);
    }

    /// <summary>Adds one pair's answer (a <see cref="NarrowingFinding"/> or a list of <see cref="InsideExposure"/>) to the lists.</summary>
    private static void AddPair(object outcome, List<NarrowingFinding> findings, List<InsideExposure> insideExposures)
    {
        if (outcome is NarrowingFinding finding) findings.Add(finding);
        else insideExposures.AddRange((IReadOnlyList<InsideExposure>)outcome);
    }

    /// <summary>
    /// A key naming everything a pair's answer depends on: the two groups, each part's seats and demand, the together
    /// table and whether exposures are wanted.
    /// </summary>
    private static string OutcomeKey(Part first, Part second, bool[,] together, bool withExposures)
    {
        var key = new System.Text.StringBuilder(withExposures ? "E" : "N");
        foreach (var part in (Part[])[first, second])
        {
            key.Append('\u001d').Append(part.Group.CourseId).Append('\u001f').Append(part.Group.ComponentTypeId);
            foreach (var s in part.Seats) key.Append('\u001f').Append(s.Id);
            key.Append('\u001e');
            foreach (int d in part.Demand) key.Append(d).Append(',');
        }
        key.Append('\u001d');
        int bits = 0, n = 0;
        foreach (bool t in together)
        {
            if (t) bits |= 1 << n;
            if (++n == 15) { key.Append((char)('\u4e00' + bits)); bits = 0; n = 0; }
        }
        if (n > 0) key.Append((char)('\u4e00' + bits));
        return key.ToString();
    }

    /// <summary>One pair of parts' answer: its narrowing finding, else its inside exposures (when wanted; else none).</summary>
    private static object PairOutcome(Part first, Part second, bool[,] together, bool withExposures)
    {
        {
            {

                var forward = WorstOf(first, second, (x, y) => together[x, y]);
                var backward = WorstOf(second, first, (x, y) => together[y, x]);
                bool backwardWins;
                if (forward is null) backwardWins = backward is not null;
                else if (backward is null) backwardWins = false;
                else
                {
                    // Value / (a*b) of each direction, cross-multiplied so the comparison is exact.
                    long forwardScale = (long)first.Size * second.Size;
                    long backwardScale = (long)second.Size * first.Size;
                    long left = backward.Value * forwardScale;
                    long right = forward.Value * backwardScale;
                    backwardWins = left > right || (left == right && backward.Demand.Count < forward.Demand.Count);
                }
                if (backwardWins) return Build(second, first, backward!);
                if (forward is not null) return Build(first, second, forward);
                return withExposures ? InsideExposuresOf(first, second, together) : (IReadOnlyList<InsideExposure>)[];
            }
        }
    }

    /// <summary>
    /// The inside exposures of one pair of parts that has no narrowing finding (see <see cref="FindAll"/>).
    /// </summary>
    /// <param name="first">The first part of the pair.</param>
    /// <param name="second">The second part.</param>
    /// <param name="together">Whether a seat of the first part (by index) and one of the second share a full slate.</param>
    /// <returns>The findings, in order of needy part (first before second) then the group's first section.</returns>
    private static List<InsideExposure> InsideExposuresOf(Part first, Part second, bool[,] together)
    {
        int a = first.Size, b = second.Size;
        long target = (long)a * b;
        int firstCount = first.Seats.Count, secondCount = second.Seats.Count;
        // Nodes: 0 source, the first part's seats, the second part's seats, the sink.
        int sink = firstCount + secondCount + 1;
        var graph = new FlowGraph(sink + 1);
        for (int x = 0; x < firstCount; x++) graph.AddEdge(0, 1 + x, b);
        var pairEdge = new int[firstCount, secondCount];
        for (int x = 0; x < firstCount; x++)
            for (int y = 0; y < secondCount; y++)
                pairEdge[x, y] = together[x, y] ? graph.AddEdge(1 + x, 1 + firstCount + y, FlowGraph.Unbounded) : -1;
        for (int y = 0; y < secondCount; y++) graph.AddEdge(1 + firstCount + y, sink, a);

        long flow = graph.MaxFlow(0, sink);
        System.Diagnostics.Debug.Assert(flow >= target, "A pair with no narrowing must admit a full seating.");
        if (flow != target) return [];

        var component = graph.StronglyConnected();
        int[] ends = [0, sink];
        var merged = new Dictionary<string, InsideExposureBuilder>(StringComparer.Ordinal);
        for (int x = 0; x < firstCount; x++)
            for (int y = 0; y < secondCount; y++)
            {
                int xn = 1 + x, yn = 1 + firstCount + y;
                if (pairEdge[x, y] < 0 || graph.FlowOn(pairEdge[x, y]) > 0 || component[xn] == component[yn]) continue;

                var firstSide = graph.ReachableFrom(yn, ends);
                var secondSide = graph.CanReach(xn, ends);
                var groupOne = Enumerable.Range(0, firstCount).Where(k => firstSide[1 + k]).ToList();
                var optionsOne = Enumerable.Range(0, secondCount).Where(k => firstSide[1 + firstCount + k]).ToList();
                var groupTwo = Enumerable.Range(0, secondCount).Where(k => secondSide[1 + firstCount + k]).ToList();
                var optionsTwo = Enumerable.Range(0, firstCount).Where(k => secondSide[1 + k]).ToList();

                bool useFirstSide = groupOne.Count + optionsOne.Count <= groupTwo.Count + optionsTwo.Count;
                var (needy, offered, group, options, outsider, option) = useFirstSide
                    ? (first, second, groupOne, optionsOne, x, y)
                    : (second, first, groupTwo, optionsTwo, y, x);
                string key = (useFirstSide ? "1:" : "2:") + string.Join(',', group) + "|" + string.Join(',', options);
                if (!merged.TryGetValue(key, out var builder))
                    merged[key] = builder = new InsideExposureBuilder(useFirstSide, needy, offered, group, options);
                builder.Pairs.Add((outsider, option));
            }

        return merged.Values
            .OrderBy(f => f.NeedyIsFirst ? 0 : 1).ThenBy(f => f.Group[0])
            .Select(f => f.ToFinding()).ToList();
    }

    /// <summary>One inside exposure being collected: its description, and every trapped pairing that gave the same one.</summary>
    private sealed class InsideExposureBuilder(bool needyIsFirst, Part needy, Part offered, List<int> group, List<int> options)
    {
        /// <summary>Whether the needy part is the first of the pair.</summary>
        public bool NeedyIsFirst { get; } = needyIsFirst;

        /// <summary>Indexes into the needy part's seats of the group, ascending.</summary>
        public List<int> Group { get; } = group;

        /// <summary>The trapped pairings: an outsider (index into the needy part's seats) and an option (index into the offered part's seats).</summary>
        public List<(int Outsider, int Option)> Pairs { get; } = [];

        /// <summary>The finding: sections in seat order, the outsiders merged.</summary>
        /// <returns>The finding.</returns>
        public InsideExposure ToFinding() => new(
            new PartKey(needy.Group.CourseId, needy.Group.ComponentTypeId),
            new PartKey(offered.Group.CourseId, offered.Group.ComponentTypeId),
            Group.Select(k => needy.Seats[k].Id).ToList(),
            options.Select(k => offered.Seats[k].Id).ToList(),
            Pairs.Select(p => p.Outsider).Distinct().Order().Select(k => needy.Seats[k].Id).ToList(),
            Pairs.Select(p => new TrappedPairing(needy.Seats[p.Outsider].Id, offered.Seats[p.Option].Id)).ToList());
    }

    /// <summary>The finding for a direction's worst set.</summary>
    private static NarrowingFinding Build(Part narrowed, Part reached, Worst worst)
    {
        var reachSet = worst.Reach.ToHashSet();
        var sections = worst.Demand.Select(k => narrowed.Seats[narrowed.Demand[k]].Id).ToList();
        var reachIds = worst.Reach.Select(k => reached.Seats[k].Id).ToList();
        var outIds = Enumerable.Range(0, reached.Seats.Count).Where(k => !reachSet.Contains(k))
            .Select(k => reached.Seats[k].Id).ToList();
        return new NarrowingFinding(
            new PartKey(narrowed.Group.CourseId, narrowed.Group.ComponentTypeId),
            new PartKey(reached.Group.CourseId, reached.Group.ComponentTypeId),
            narrowed.Size, reached.Size, reached.Seats.Count, sections, reachIds, outIds,
            worst.Value / ((double)narrowed.Size * reached.Size));
    }

    /// <summary>
    /// The worst set of <paramref name="x"/>'s demand against <paramref name="y"/>'s seats, by max flow (see the class
    /// remarks); null when no set is short. Returns the smallest worst set.
    /// </summary>
    /// <param name="x">The narrowed part (A).</param>
    /// <param name="y">The reached part (B).</param>
    /// <param name="together">Whether a seat of x (by index) and a seat of y share a full slate.</param>
    private static Worst? WorstOf(Part x, Part y, Func<int, int, bool> together)
    {
        int a = x.Size, b = y.Size;
        int demandCount = x.Demand.Count, seatCount = y.Seats.Count;
        // Nodes: 0 source, then the demand sections, then y's seats, then the sink.
        int sink = demandCount + seatCount + 1;
        var graph = new FlowGraph(sink + 1);
        for (int k = 0; k < demandCount; k++)
        {
            graph.AddEdge(0, 1 + k, b);
            for (int m = 0; m < seatCount; m++)
                if (together(x.Demand[k], m)) graph.AddEdge(1 + k, 1 + demandCount + m, FlowGraph.Unbounded);
        }
        for (int m = 0; m < seatCount; m++) graph.AddEdge(1 + demandCount + m, sink, a);

        long value = (long)b * demandCount - graph.MaxFlow(0, sink);
        if (value <= 0) return null;
        var reachable = graph.ReachableFrom(0);
        var demand = Enumerable.Range(0, demandCount).Where(k => reachable[1 + k]).ToList();
        var reach = Enumerable.Range(0, seatCount).Where(m => reachable[1 + demandCount + m]).ToList();
        return new Worst(value, demand, reach);
    }
}
