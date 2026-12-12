using TermPoint.Models;
using TermPoint.Services.Access;
using TermPoint.Services.Access.Guidance;
using Xunit;
using static TermPoint.Tests.AccessTestKit;
using static TermPoint.Tests.GuidanceKit;

namespace TermPoint.Tests;

/// <summary>
/// The inside-exposure finder against an independent oracle on seeded random timetables. The oracle never uses
/// <see cref="FlowGraph"/>: it is a plain Edmonds-Karp that decides, for every together pairing of a pair with no
/// narrowing, whether some full seating (a flow of value a*b) uses it, by forcing one unit through the pairing and
/// asking whether the rest can still reach a*b - 1 (valid because the flow polytope is integral).
/// </summary>
public sealed class GuidanceInsideExposureOracleTests
{
    private static readonly AccessWatch W1 = Watch("W1");

    private static Section S(string course, string code, string type, IEnumerable<SectionDaySchedule>? meetings,
        string? campus = null) =>
        Sec(course, code, type, meetings, campus, ["W1"]);

    /// <summary>
    /// A seeded random timetable (the generator of <c>GuidanceNarrowingTests</c>): 2 to 4 courses, single or Lecture +
    /// Lab, 2 to 7 sections per group, one meeting each on Monday to Wednesday between 9:00 and 13:00 of 1 or 2 hours,
    /// about one in ten with none, a few on a second campus.
    /// </summary>
    private static AccessInputs RandomTimetable(int seed)
    {
        var rng = new Random(seed);
        var sections = new List<Section>();
        var courses = new List<Course>();
        int courseCount = rng.Next(2, 5);
        for (int c = 0; c < courseCount; c++)
        {
            string code = $"C{c} 101";
            bool twoComponents = rng.Next(2) == 0;
            courses.Add(twoComponents ? Crs(code, Lecture, Lab) : Crs(code, Lecture));
            foreach (var type in twoComponents ? new[] { Lecture, Lab } : new[] { Lecture })
            {
                int count = rng.Next(2, 8);
                for (int k = 1; k <= count; k++)
                {
                    SectionDaySchedule[]? meetings = null;
                    if (rng.Next(10) != 0)
                    {
                        int hours = rng.Next(1, 3);
                        double start = 9 + rng.Next(0, (4 - hours) * 2 + 1) * 0.5;
                        meetings = At(rng.Next(3), start, start + hours);
                    }
                    sections.Add(S(code, (type == Lecture ? "L" : "B") + k, type, meetings, rng.Next(12) == 0 ? "B" : "A"));
                }
            }
        }
        return Inputs(sections, courses);
    }

    /// <summary>The max flow of a dense capacity matrix by Edmonds-Karp (written for this test, shares nothing with the engine).</summary>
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

    private const long Big = 1_000_000;

    /// <summary>
    /// The pair's network as a matrix: node 0 source, then the first seats, then the second seats, then the sink.
    /// Source edges carry <paramref name="sourceCap"/> for the listed first-part indexes only.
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

    /// <summary>One part as the oracle sees it.</summary>
    private sealed record OraclePart(ComponentGroup Group, List<Section> Seats, List<int> Demand);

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
    /// Runs the oracle and the engine over 400 seeded timetables (a third with sections stranded at the start) and
    /// requires the same trapped pairings and the invariants of every finding's description.
    /// </summary>
    [Fact]
    public void TrappedPairings_AgreeWithTheOracle_OnRandomTimetables()
    {
        int withTrapped = 0, trappedPairs = 0, pairsChecked = 0, slackPairs = 0, exactPairs = 0, withSpare = 0;
        for (int seed = 1; seed <= 400; seed++)
        {
            var ws = WatchSearch.Of(RandomTimetable(seed), W1);
            Assert.True(ws.Status == WatchStatus.Checked, $"seed {seed}: not checked ({ws.Status})");
            var skip = new HashSet<string>(StringComparer.Ordinal);
            if (seed % 3 == 0)
            {
                var rng = new Random(seed * 7919);
                foreach (var s in ws.Candidates) if (rng.Next(4) == 0) skip.Add(s.Id);
            }
            var engine = Narrowing.FindAll(ws.Groups, ws.Search, skip);
            if (!ws.Search.Exists())
            {
                Assert.True(engine.InsideExposures.Count == 0 && engine.Narrowings.Count == 0, $"seed {seed}: findings without a full slate");
                continue;
            }

            var parts = new List<OraclePart>();
            foreach (var g in ws.Groups)
            {
                var seats = g.Candidates.Where(ws.Search.ExistsWith).ToList();
                var demand = Enumerable.Range(0, seats.Count).Where(k => !skip.Contains(seats[k].Id)).ToList();
                if (demand.Count >= 2) parts.Add(new OraclePart(g, seats, demand));
            }

            var expected = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < parts.Count; i++)
                for (int j = i + 1; j < parts.Count; j++)
                {
                    var first = parts[i];
                    var second = parts[j];
                    int fc = first.Seats.Count, sc = second.Seats.Count;
                    var together = new bool[fc, sc];
                    for (int x = 0; x < fc; x++)
                        for (int y = 0; y < sc; y++) together[x, y] = ws.Search.ExistsWithAll([first.Seats[x], second.Seats[y]]);

                    var firstKey = new PartKey(first.Group.CourseId, first.Group.ComponentTypeId);
                    var secondKey = new PartKey(second.Group.CourseId, second.Group.ComponentTypeId);
                    bool narrowed = Narrowed(first, second, (x, y) => together[x, y]) || Narrowed(second, first, (x, y) => together[y, x]);
                    bool engineNarrowed = engine.Narrowings.Any(f =>
                        (f.Narrowed == firstKey && f.Reached == secondKey) || (f.Narrowed == secondKey && f.Reached == firstKey));
                    Assert.True(narrowed == engineNarrowed, $"seed {seed}, pair {i}/{j}: narrowed {narrowed} vs engine {engineNarrowed}");
                    if (narrowed) continue;
                    pairsChecked++;

                    int a = first.Demand.Count, b = second.Demand.Count;
                    long target = (long)a * b;
                    var full = Network(fc, sc, together, _ => b, a);
                    long flow = MaxFlow(full, 0, fc + sc + 1);
                    Assert.True(flow >= target, $"seed {seed}, pair {i}/{j}: a pair with no narrowing has flow {flow} below {target}");
                    if (flow > target) { slackPairs++; continue; }
                    exactPairs++;
                    if (fc > a || sc > b) withSpare++;

                    for (int x = 0; x < fc; x++)
                        for (int y = 0; y < sc; y++)
                        {
                            if (!together[x, y]) continue;
                            var forced = (long[,])full.Clone();
                            forced[0, 1 + x] -= 1;
                            forced[1 + fc + y, fc + sc + 1] -= 1;
                            bool usable = MaxFlow(forced, 0, fc + sc + 1) >= target - 1;
                            if (!usable) expected.Add(InsideExposure.PairKey(first.Seats[x].Id, second.Seats[y].Id));
                        }
                }

            var actual = engine.InsideExposures.SelectMany(f => f.TrappedKeys()).ToList();
            Assert.True(actual.Count == actual.Distinct().Count(), $"seed {seed}: a trapped pairing is reported twice");
            Assert.True(expected.SetEquals(actual),
                $"seed {seed}: trapped pairings differ. Oracle only: {string.Join("; ", expected.Except(actual))}. Engine only: {string.Join("; ", actual.Except(expected))}");

            foreach (var f in engine.InsideExposures)
            {
                string at = $"seed {seed}, finding needy {f.Needy}";
                var needy = parts.Single(p => p.Group.CourseId == f.Needy.CourseId && p.Group.ComponentTypeId == f.Needy.ComponentTypeId);
                var offered = parts.Single(p => p.Group.CourseId == f.Offered.CourseId && p.Group.ComponentTypeId == f.Offered.ComponentTypeId);
                Section Of(string id) => ws.Find(id)!;
                Assert.True(f.GroupIds.Count > 0 && f.OptionIds.Count > 0 && f.OutsiderIds.Count > 0 && f.TrappedPairs.Count > 0, $"{at}: empty field");
                foreach (string id in f.GroupIds)
                {
                    Assert.True(needy.Seats.Contains(Of(id)), $"{at}: group member {id} is not in the needy part");
                    foreach (var y in offered.Seats)
                        if (ws.Search.ExistsWithAll([Of(id), y]))
                            Assert.True(f.OptionIds.Contains(y.Id), $"{at}: {id} fits {y.Id}, which is not an option");
                }
                foreach (string id in f.OptionIds) Assert.True(offered.Seats.Contains(Of(id)), $"{at}: option {id} is not in the offered part");
                foreach (string id in f.OutsiderIds)
                {
                    Assert.True(needy.Seats.Contains(Of(id)) && !f.GroupIds.Contains(id), $"{at}: outsider {id} is not outside the group");
                    Assert.True(f.OptionIds.Any(o => ws.Search.ExistsWithAll([Of(id), Of(o)])), $"{at}: outsider {id} fits no option");
                }
                foreach (var p in f.TrappedPairs)
                    Assert.True(f.OutsiderIds.Contains(p.OutsiderId) && f.OptionIds.Contains(p.OptionId), $"{at}: pairing outside the description");
                if (skip.Count == 0)
                    Assert.True((long)f.GroupIds.Count * offered.Demand.Count == (long)f.OptionIds.Count * needy.Demand.Count,
                        $"{at}: group {f.GroupIds.Count} x {offered.Demand.Count} != options {f.OptionIds.Count} x {needy.Demand.Count}");
            }

            if (engine.InsideExposures.Count > 0) { withTrapped++; trappedPairs += engine.InsideExposures.Sum(f => f.TrappedPairs.Count); }
        }

        Assert.True(withTrapped > 20 && pairsChecked > 100 && exactPairs > 20 && slackPairs > 0,
            $"The seeds exercised too little: {withTrapped} timetables with trapped pairings ({trappedPairs} pairings), " +
            $"{pairsChecked} pairs ({exactPairs} exact, {slackPairs} with slack, {withSpare} with spare seats).");
    }
}
