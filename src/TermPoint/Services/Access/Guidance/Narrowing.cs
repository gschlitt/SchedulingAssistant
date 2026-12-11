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
        IReadOnlyList<ComponentGroup> groups, SlateSearch search, IReadOnlySet<string> strandedAtStart)
    {
        var findings = new List<NarrowingFinding>();
        if (!search.Exists()) return findings;

        var parts = new List<Part>();
        foreach (var group in groups)
        {
            var seats = group.Candidates.Where(search.ExistsWith).ToList();
            var demand = Enumerable.Range(0, seats.Count).Where(k => !strandedAtStart.Contains(seats[k].Id)).ToList();
            if (demand.Count >= 2) parts.Add(new Part { Group = group, Seats = seats, Demand = demand });
        }

        for (int i = 0; i < parts.Count; i++)
            for (int j = i + 1; j < parts.Count; j++)
            {
                var first = parts[i];
                var second = parts[j];
                var together = new bool[first.Seats.Count, second.Seats.Count];
                for (int x = 0; x < first.Seats.Count; x++)
                    for (int y = 0; y < second.Seats.Count; y++)
                        together[x, y] = search.ExistsWithAll([first.Seats[x], second.Seats[y]]);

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
                if (backwardWins) findings.Add(Build(second, first, backward!));
                else if (forward is not null) findings.Add(Build(first, second, forward));
            }
        return findings;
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

    /// <summary>A small max-flow network (Dinic) over integer capacities.</summary>
    private sealed class FlowGraph
    {
        /// <summary>Capacity of an edge that never limits the flow.</summary>
        public const long Unbounded = long.MaxValue / 4;

        private readonly List<int>[] _edgesOf;
        private readonly List<int> _to = [];
        private readonly List<long> _capacity = [];
        private int[] _level = [];
        private int[] _next = [];

        /// <summary>Creates a network of <paramref name="nodes"/> nodes and no edges.</summary>
        /// <param name="nodes">The node count.</param>
        public FlowGraph(int nodes)
        {
            _edgesOf = new List<int>[nodes];
            for (int i = 0; i < nodes; i++) _edgesOf[i] = [];
        }

        /// <summary>Adds an edge and its zero-capacity reverse (edge <c>e</c>'s reverse is <c>e ^ 1</c>).</summary>
        /// <param name="from">The tail node.</param>
        /// <param name="to">The head node.</param>
        /// <param name="capacity">The capacity.</param>
        public void AddEdge(int from, int to, long capacity)
        {
            _edgesOf[from].Add(_to.Count); _to.Add(to); _capacity.Add(capacity);
            _edgesOf[to].Add(_to.Count); _to.Add(from); _capacity.Add(0);
        }

        /// <summary>The maximum flow from source to sink; the residual capacities are left for <see cref="ReachableFrom"/>.</summary>
        /// <param name="source">The source node.</param>
        /// <param name="sink">The sink node.</param>
        /// <returns>The flow value.</returns>
        public long MaxFlow(int source, int sink)
        {
            long total = 0;
            while (BuildLevels(source, sink))
            {
                _next = new int[_edgesOf.Length];
                long pushed;
                while ((pushed = Push(source, sink, Unbounded)) > 0) total += pushed;
            }
            return total;
        }

        /// <summary>The nodes reachable from a node through edges with capacity left.</summary>
        /// <param name="source">The start node.</param>
        /// <returns>For each node, whether it is reachable.</returns>
        public bool[] ReachableFrom(int source)
        {
            var seen = new bool[_edgesOf.Length];
            var stack = new Stack<int>();
            seen[source] = true;
            stack.Push(source);
            while (stack.Count > 0)
            {
                int u = stack.Pop();
                foreach (int e in _edgesOf[u])
                    if (_capacity[e] > 0 && !seen[_to[e]]) { seen[_to[e]] = true; stack.Push(_to[e]); }
            }
            return seen;
        }

        /// <summary>Breadth-first levels over edges with capacity left; whether the sink is reached.</summary>
        private bool BuildLevels(int source, int sink)
        {
            _level = new int[_edgesOf.Length];
            Array.Fill(_level, -1);
            _level[source] = 0;
            var queue = new Queue<int>();
            queue.Enqueue(source);
            while (queue.Count > 0)
            {
                int u = queue.Dequeue();
                foreach (int e in _edgesOf[u])
                    if (_capacity[e] > 0 && _level[_to[e]] < 0) { _level[_to[e]] = _level[u] + 1; queue.Enqueue(_to[e]); }
            }
            return _level[sink] >= 0;
        }

        /// <summary>Pushes up to <paramref name="limit"/> along one level-increasing path.</summary>
        private long Push(int u, int sink, long limit)
        {
            if (u == sink) return limit;
            for (; _next[u] < _edgesOf[u].Count; _next[u]++)
            {
                int e = _edgesOf[u][_next[u]];
                int v = _to[e];
                if (_capacity[e] <= 0 || _level[v] != _level[u] + 1) continue;
                long pushed = Push(v, sink, Math.Min(limit, _capacity[e]));
                if (pushed > 0)
                {
                    _capacity[e] -= pushed;
                    _capacity[e ^ 1] += pushed;
                    return pushed;
                }
            }
            return 0;
        }
    }
}
