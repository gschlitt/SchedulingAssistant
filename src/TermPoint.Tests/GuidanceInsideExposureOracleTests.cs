using TermPoint.Models;
using TermPoint.Services.Access;
using TermPoint.Services.Access.Guidance;
using Xunit;
using static TermPoint.Tests.AccessTestKit;
using static TermPoint.Tests.GuidanceKit;

namespace TermPoint.Tests;

/// <summary>
/// The inside-exposure finder against an independent oracle on seeded random timetables. The oracle
/// (<see cref="GuidanceOracle.InsideExposures(IReadOnlyList{ComponentGroup}, bool, IReadOnlySet{string})"/>, shared with the
/// layer-2 route tests) never uses <see cref="FlowGraph"/>: it is a plain Edmonds-Karp that decides, for every together
/// pairing of a pair with no narrowing, whether some full seating (a flow of value a*b) uses it, by forcing one unit
/// through the pairing and asking whether the rest can still reach a*b - 1 (valid because the flow polytope is integral).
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

            var oracle = GuidanceOracle.InsideExposures(ws.Groups, oneCampus: true, skip);
            var parts = oracle.Parts;
            var expected = oracle.Trapped;
            foreach (var pair in oracle.Pairs)
            {
                var firstKey = new PartKey(pair.First.Group.CourseId, pair.First.Group.ComponentTypeId);
                var secondKey = new PartKey(pair.Second.Group.CourseId, pair.Second.Group.ComponentTypeId);
                bool engineNarrowed = engine.Narrowings.Any(f =>
                    (f.Narrowed == firstKey && f.Reached == secondKey) || (f.Narrowed == secondKey && f.Reached == firstKey));
                Assert.True(pair.Narrowed == engineNarrowed, $"seed {seed}, pair {firstKey}/{secondKey}: narrowed {pair.Narrowed} vs engine {engineNarrowed}");
                if (pair.Narrowed) continue;
                pairsChecked++;
                Assert.True(pair.Flow >= pair.Target, $"seed {seed}, pair {firstKey}/{secondKey}: a pair with no narrowing has flow {pair.Flow} below {pair.Target}");
                if (pair.Flow > pair.Target) { slackPairs++; continue; }
                exactPairs++;
                if (pair.HasSpare) withSpare++;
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
