using TermPoint.Models;
using TermPoint.Services.Access;
using TermPoint.Services.Access.Guidance;
using Xunit;
using Xunit.Abstractions;
using static TermPoint.Tests.AccessTestKit;
using static TermPoint.Tests.GuidanceKit;

namespace TermPoint.Tests;

/// <summary>
/// A moved section's reach on the verdict (<see cref="SectionReach"/>): how many sections of each other course part of a
/// watch it can share a full slate with, before and after the move. Hand-built cases (the PHYS111 B07 story, a swap, a
/// watch that is not checked), the check after a drop (<see cref="VerdictCheck"/> reports <see cref="DisagreementKind.ReachDiffers"/>),
/// and, on seeded random timetables, that the judge's reach, with a shared cache, without one, and with a cache carried
/// across a drop, equals a brute-force count over every full slate.
/// </summary>
public sealed class GuidanceReachTests(ITestOutputHelper output)
{
    private static readonly AccessWatch W1 = Watch("W1");
    private static readonly AccessWatch W2 = Watch("W2");

    /// <summary>A section of a one-component course in the comma-separated watches (W1 unless said).</summary>
    private static Section L(string course, string code, IEnumerable<SectionDaySchedule> meetings, string tags = "W1") =>
        Sec(course, code, Lecture, meetings, null, tags.Length == 0 ? [] : tags.Split(','));

    /// <summary>The scenario of the user's real-data finding: B07 clashes with every ENGR 120 lecture; B08 does not.</summary>
    private static (AccessInputs Inputs, RouteStart Route, Spot Spot) StrandedScenario()
    {
        var inputs = Simple([
            L("PHYS 111", "B07", At(0, 9, 10)),
            L("PHYS 111", "B08", At(1, 9, 10)),
            L("ENGR 120", "L01", At(0, 9, 10)),
            L("ENGR 120", "L02", At(0, 9.5, 10.5)),
            L("ENGR 120", "L03", At(0, 8.5, 9.5)),
        ]);
        var route = Declare(inputs, [W1], "PHYS 111 B07");
        return (inputs, route, SpotFor(inputs, "PHYS 111 B07", 0, 2, 14));
    }

    /// <summary>A section that clashes with every lecture of another part, moved to a free time, reaches none before and all after.</summary>
    [Fact]
    public void Reach_AStrandedSectionMovedToAFreeTime_GoesFromNoneToAll()
    {
        var (inputs, route, spot) = StrandedScenario();

        var verdict = Judge(route, inputs, spot);

        var reach = Assert.Single(verdict.ReachList);
        Assert.Equal("PHYS 111 B07", reach.SectionId);
        Assert.Equal("W1", reach.WatchId);
        Assert.False(reach.InFullBefore);
        Assert.True(reach.InFullAfter);
        var part = Assert.Single(reach.Parts);
        Assert.Equal(new PartReach("ENGR 120", null, 3, 0, 3), part);
    }

    /// <summary>A move that clears only one lecture reaches one of three (L03 ends when the moved section starts).</summary>
    [Fact]
    public void Reach_AMoveThatClearsOneLecture_ReachesOneOfThree()
    {
        var (inputs, route, _) = StrandedScenario();

        var verdict = SpotJudge.Judge(route, inputs, RouteAnalysis.Of(route, inputs).Current!, SpotFor(inputs, "PHYS 111 B07", 0, 0, 9.5));

        var reach = Assert.Single(verdict.ReachList);
        Assert.False(reach.InFullBefore);
        Assert.True(reach.InFullAfter);
        Assert.Equal(new PartReach("ENGR 120", null, 3, 0, 1), Assert.Single(reach.Parts));
    }

    /// <summary>In a swap both moved sections get reach entries, ordered by section id.</summary>
    [Fact]
    public void Reach_ASwap_GivesBothMovedSections()
    {
        var x = Teach(L("XX 101", "1", At(0, 9, 10)), "I1");
        var y = L("YY 101", "1", At(1, 9, 10));
        var t = Teach(L("TT 101", "1", At(2, 11, 12), "W2"), "I1");
        var u = L("UU 101", "1", At(3, 9, 10), "W2");
        var inputs = Simple([x, y, t, u]);
        var route = Declare(inputs, [W1, W2], x.Id);

        var verdict = Judge(route, inputs, SpotFor(inputs, x.Id, 0, 2, 11));

        Assert.Equal(SpotRank.Swap, verdict.Rank);
        Assert.Equal(2, verdict.ReachList.Count);
        Assert.Equal(["TT 101 1", "XX 101 1"], verdict.ReachList.Select(r => r.SectionId));
        Assert.Equal(["W2", "W1"], verdict.ReachList.Select(r => r.WatchId));
        Assert.Equal(new PartReach("UU 101", null, 1, 1, 1), Assert.Single(verdict.ReachList[0].Parts));
        Assert.Equal(new PartReach("YY 101", null, 1, 1, 1), Assert.Single(verdict.ReachList[1].Parts));
    }

    /// <summary>A watch that was not fully checked is left out, and a verdict made without reach reads as having none.</summary>
    [Fact]
    public void Reach_AWatchNotChecked_IsLeftOut()
    {
        var sections = Enumerable.Range(0, AccessAnalyzer.MaxCourses + 1)
            .Select(i => L($"C{i:D2} 101", "1", At(i % 5, 9 + i % 4, 10 + i % 4))).ToList();
        var inputs = Simple(sections);
        var route = Declare(inputs, [W1], "C00 101 1");

        var verdict = Judge(route, inputs, SpotFor(inputs, "C00 101 1", 0, 4, 15));

        Assert.Equal(["W1"], verdict.UncheckedWatchIds);
        Assert.Empty(verdict.ReachList);
        Assert.Null(new SpotVerdict(SpotRank.Solved, true, [], null, []).Reach);
        Assert.Empty(new SpotVerdict(SpotRank.Solved, true, [], null, []).ReachList);
    }

    /// <summary>The check after a drop agrees with an honest reach and reports a changed, a missing and an invented one.</summary>
    [Fact]
    public void VerdictCheck_ReportsAReachThatDiffers()
    {
        var (inputs, route, spot) = StrandedScenario();
        var current = RouteAnalysis.Of(route, inputs).Current!;
        var verdict = SpotJudge.Judge(route, inputs, current, spot);
        var after = spot.ApplyTo(inputs);
        string[] moved = [spot.SectionId];
        var honest = Assert.Single(verdict.ReachList);
        Assert.Empty(VerdictCheck.Check(route, inputs, after, current, verdict, moved));

        var wrongCount = honest with { Parts = [honest.Parts[0] with { After = 2 }] };
        var changed = Assert.Single(VerdictCheck.Check(route, inputs, after, current, verdict with { Reach = [wrongCount] }, moved));
        Assert.Equal(DisagreementKind.ReachDiffers, changed.Kind);
        Assert.True(honest.SameAs(changed.Reach!));

        var wrongFlag = Assert.Single(VerdictCheck.Check(route, inputs, after, current,
            verdict with { Reach = [honest with { InFullBefore = true }] }, moved));
        Assert.Equal(DisagreementKind.ReachDiffers, wrongFlag.Kind);

        var missing = Assert.Single(VerdictCheck.Check(route, inputs, after, current, verdict with { Reach = null }, moved));
        Assert.Equal(DisagreementKind.ReachDiffers, missing.Kind);
        Assert.True(honest.SameAs(missing.Reach!));

        var invented = honest with { WatchId = "W9" };
        var extra = Assert.Single(VerdictCheck.Check(route, inputs, after, current, verdict with { Reach = [honest, invented] }, moved));
        Assert.Equal(DisagreementKind.ReachDiffers, extra.Kind);
        Assert.Same(invented, extra.Reach);
    }

    /// <summary>The "before" side is kept for the press: the same answer comes back for every spot, and a judged spot shares it.</summary>
    [Fact]
    public void Reach_TheBeforeSide_IsTheSameForEverySpot()
    {
        var (inputs, route, _) = StrandedScenario();
        var current = RouteAnalysis.Of(route, inputs).Current!;
        var cache = new SpotCache(route, inputs, current);
        var section = inputs.Sections.Single(s => s.Id == "PHYS 111 B07");

        var first = cache.ReachBefore(W1, section.Id);
        foreach (var spot in Placements.Of(section, 0, false, route.Grid).Take(20))
        {
            var verdict = SpotJudge.Judge(route, inputs, current, spot, cache);
            Assert.All(verdict.ReachList, r => Assert.Equal(first!.InFull, r.InFullBefore));
        }
        Assert.Same(first, cache.ReachBefore(W1, section.Id));
    }

    // ---- Random timetables against brute force ----

    /// <summary>On plain random timetables the judge's reach is the brute-force count, with and without a cache.</summary>
    [Fact]
    public void Reach_OnRandomTimetables_EqualsBruteForce() => Run(Enumerable.Range(1, 30), seats: false);

    /// <summary>The same with seats (sized watches).</summary>
    [Fact]
    public void Reach_OnSeatTimetables_EqualsBruteForce() => Run(Enumerable.Range(1, 12), seats: true);

    /// <summary>
    /// Judges every few spots of every press with a shared cache, with none, and (after a drop) with a cache carried
    /// across it, and compares each verdict's reach with the brute-force reach and checks the promise.
    /// </summary>
    private void Run(IEnumerable<int> seeds, bool seats)
    {
        int compared = 0, entries = 0, carriedSpots = 0, changedReach = 0;
        foreach (int seed in seeds)
            foreach (var r in GuidanceRandom.Routes(seed, seats))
            {
                var cache = new SpotCache(r.Route, r.Now, r.Current);
                Spot? dropped = null;
                foreach (var press in r.Presses)
                {
                    var section = r.Now.Sections.First(s => s.Id == press.Section.Id);
                    var spots = Placements.Of(section, press.Meeting, press.Alone, r.Route.Grid);
                    for (int i = 0; i < spots.Count; i += 4)
                    {
                        var spot = spots[i];
                        var shared = SpotJudge.Judge(r.Route, r.Now, r.Current, spot, cache);
                        var plain = SpotJudge.Judge(r.Route, r.Now, r.Current, spot);
                        var after = spot.ApplyTo(r.Now, shared.Swap);
                        var moved = new List<string> { spot.SectionId };
                        if (shared.Swap is not null) moved.Add(shared.Swap.SectionId);
                        string at = $"seed {seed}, press {press.Section.Id}, spot {spot.Day}/{spot.StartMinutes}";
                        Same(Expected(r.Route, r.Now, after, moved), shared.ReachList, at + " (shared cache)");
                        Same(shared.ReachList, plain.ReachList, at + " (no cache)");
                        Assert.Empty(VerdictCheck.Check(r.Route, r.Now, after, r.Current, shared, moved));
                        compared++;
                        entries += shared.ReachList.Count;
                        if (shared.ReachList.Any(x => x.Parts.Any(p => p.Before != p.After) || x.InFullBefore != x.InFullAfter)) changedReach++;
                        dropped ??= spot;
                    }
                }

                // The cache carried across a drop answers as a brute-force count of the new timetable does.
                if (dropped is null) continue;
                var now2 = dropped.ApplyTo(r.Now);
                var forAnalysis = SpotCache.After(cache, now2, r.Current);
                var current2 = RouteAnalysis.Of(r.Route, now2, null, forAnalysis).Current ?? r.Current;
                var carried = SpotCache.After(forAnalysis, now2, current2);
                foreach (var press in r.Presses)
                {
                    var section = now2.Sections.First(s => s.Id == press.Section.Id);
                    var spots = Placements.Of(section, press.Meeting, press.Alone, r.Route.Grid);
                    for (int i = 1; i < spots.Count; i += 5)
                    {
                        var spot = spots[i];
                        var verdict = SpotJudge.Judge(r.Route, now2, current2, spot, carried);
                        var after = spot.ApplyTo(now2, verdict.Swap);
                        var moved = new List<string> { spot.SectionId };
                        if (verdict.Swap is not null) moved.Add(verdict.Swap.SectionId);
                        string at = $"seed {seed}, after a drop of {dropped.SectionId}, press {press.Section.Id}, spot {spot.Day}/{spot.StartMinutes}";
                        Same(Expected(r.Route, now2, after, moved), verdict.ReachList, at + " (carried cache)");
                        Assert.Empty(VerdictCheck.Check(r.Route, now2, after, current2, verdict, moved));
                        carriedSpots++;
                    }
                }
            }
        output.WriteLine($"{(seats ? "seats" : "plain")}: {compared} spots, {entries} reach entries, {changedReach} spots whose reach changes, {carriedSpots} spots after a drop");
        Assert.True(compared > 200 && entries > 200 && changedReach > 20 && carriedSpots > 50,
            $"too little reached: {compared} spots, {entries} entries, {changedReach} changing, {carriedSpots} carried");
    }

    /// <summary>Asserts two reach lists are the same, entry by entry.</summary>
    private static void Same(IReadOnlyList<SectionReach> expected, IReadOnlyList<SectionReach> actual, string at)
    {
        string Text(IReadOnlyList<SectionReach> l) => string.Join(" ; ", l.Select(r =>
            $"{r.SectionId}/{r.WatchId}/{r.InFullBefore}/{r.InFullAfter}[{string.Join(",", r.Parts.Select(p => $"{p.CourseId}:{p.ComponentTypeId}:{p.Total}:{p.Before}:{p.After}"))}]"));
        Assert.True(expected.Count == actual.Count && expected.Zip(actual).All(p => p.First.SameAs(p.Second)),
            $"{at}\n  expected: {Text(expected)}\n  actual:   {Text(actual)}");
    }

    /// <summary>
    /// The reach worked out by brute force: for each moved section and each watch of the route that covers it and is fully
    /// checked before and after, every full slate listed (the whole product of picks, checked pairwise with the public
    /// conflict and campus tests), and the part's sections that appear in a slate with the section counted.
    /// </summary>
    private static IReadOnlyList<SectionReach> Expected(RouteStart route, AccessInputs before, AccessInputs after, IReadOnlyList<string> movedIds)
    {
        var list = new List<SectionReach>();
        foreach (var id in movedIds)
        {
            var section = before.Sections.First(s => s.Id == id);
            foreach (var w in route.StartedWith.Concat(route.WatchesOn).DistinctBy(x => x.TagId, StringComparer.Ordinal))
            {
                if (!w.Covers(section)) continue;
                var b = Brute(before, w, id);
                var a = Brute(after, w, id);
                if (b is null || a is null || b.Parts.Count != a.Parts.Count) continue;
                var parts = b.Parts.Zip(a.Parts).Select(p => new PartReach(p.First.Course, p.First.Type, p.First.Total, p.First.Together, p.Second.Together)).ToList();
                list.Add(new SectionReach(id, w.TagId, b.InFull, a.InFull, parts));
            }
        }
        return list.OrderBy(r => r.SectionId, StringComparer.Ordinal).ThenBy(r => r.WatchId, StringComparer.Ordinal).ToList();
    }

    /// <summary>One side of the brute-force reach.</summary>
    private sealed record BruteSide(bool InFull, List<(string Course, string? Type, int Total, int Together)> Parts);

    /// <summary>Lists every full slate of a watch in a timetable and counts, per other part, the sections that share one with a section; null when the watch is not fully checked or the section is not in a part.</summary>
    private static BruteSide? Brute(AccessInputs inputs, AccessWatch watch, string sectionId)
    {
        var search = WatchSearch.Of(inputs, watch);
        if (search.Status != WatchStatus.Checked) return null;
        var groups = search.Groups;
        if (!groups.Any(g => g.Candidates.Any(c => c.Id == sectionId))) return null;
        bool oneCampus = !watch.MultiCampus;
        var together = new HashSet<string>(StringComparer.Ordinal);
        bool inFull = false;
        var pick = new List<Section>();
        void Go(int i)
        {
            if (i == groups.Count)
            {
                if (!pick.Any(p => p.Id == sectionId)) return;
                inFull = true;
                foreach (var p in pick) together.Add(p.Id);
                return;
            }
            foreach (var s in groups[i].Candidates)
            {
                if (groups[i].Candidates.Any(c => c.Id == sectionId) && s.Id != sectionId) continue;
                if (pick.Any(p => SectionOverlap.Conflicts(p, s) || (oneCampus && CampusRule.Splits(p, s)))) continue;
                pick.Add(s);
                Go(i + 1);
                pick.RemoveAt(pick.Count - 1);
            }
        }
        Go(0);
        var parts = new List<(string, string?, int, int)>();
        foreach (var g in groups)
        {
            if (g.Candidates.Any(c => c.Id == sectionId)) continue;
            parts.Add((g.CourseId, g.ComponentTypeId, g.Candidates.Count, g.Candidates.Count(c => together.Contains(c.Id))));
        }
        return new BruteSide(inFull, parts);
    }
}
