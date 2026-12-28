using TermPoint.Models;
using TermPoint.Services.Access;
using TermPoint.Services.Access.Guidance;
using Xunit;
using Xunit.Abstractions;
using static TermPoint.Tests.AccessTestKit;
using static TermPoint.Tests.GuidanceKit;

namespace TermPoint.Tests;

/// <summary>
/// A problem's options ranked by how much each section's move could open up (<see cref="OptionReach"/>): hand-built
/// cases with a known order, and the openings against a brute-force list of full slates on random timetables.
/// </summary>
public sealed class GuidanceOptionReachTests(ITestOutputHelper output)
{
    private static readonly AccessWatch W1 = Watch("W1");

    /// <summary>A section of a one-component course in W1.</summary>
    private static Section L(string course, string code, IEnumerable<SectionDaySchedule> meetings) =>
        Sec(course, code, Lecture, meetings, null, ["W1"]);

    /// <summary>A section with a cap in watch W1.</summary>
    private static Section Capped(string code, string type, IEnumerable<SectionDaySchedule> meetings, int? cap)
    {
        var s = Sec("X", code, type, meetings, null, ["W1"]);
        s.Capacity = cap;
        return s;
    }

    /// <summary>A timetable of one course with seat rules (no overage).</summary>
    private static AccessInputs Seated(IReadOnlyList<Section> sections, Course course) =>
        new(sections, new Dictionary<string, Course> { [course.Id] = course }, Types(), true,
            new Dictionary<string, IReadOnlySet<string>>(), seatRules: new SeatRules(0));

    /// <summary>
    /// The user's real-data finding: B07 clashes with all three ENGR 120 lectures. Moving one lecture opens that one;
    /// moving B07 opens all three, so B07 comes first though the problem lists the lectures before it.
    /// </summary>
    [Fact]
    public void Stranded_TheSectionThatOpensEveryLecture_ComesFirst()
    {
        var inputs = Simple([
            L("ENGR 120", "L01", At(0, 9, 10)), L("ENGR 120", "L02", At(0, 9.5, 10.5)), L("ENGR 120", "L03", At(0, 8.5, 9.5)),
            L("PHYS 111", "B07", At(0, 9, 10)), L("PHYS 111", "B08", At(1, 9, 10)),
        ]);
        var problem = Assert.Single(WatchProblems.Of(inputs, W1), p => p.Kind == RouteProblemKind.Stranded);
        Assert.Equal("ENGR 120 L01", problem.Options[0]);

        var ranked = OptionReach.Rank(inputs, problem, [W1]);

        Assert.Equal(["PHYS 111 B07", "ENGR 120 L01", "ENGR 120 L02", "ENGR 120 L03"], ranked.Select(o => o.SectionId));
        Assert.Equal(new PartOpening(new PartKey("ENGR 120", null), 3, 3), ranked[0].Tightest);
        Assert.All(ranked.Skip(1), o => Assert.Equal(new PartOpening(new PartKey("ENGR 120", null), 1, 3), o.Tightest));
    }

    /// <summary>
    /// A part equally tight for every option decides nothing: HIST 101 has five sections, four of them clashing with
    /// CHEM 101's only section, so one in five is open whatever moves, and B07 still ranks above the lectures (one in two).
    /// </summary>
    [Fact]
    public void APartTightForEveryOption_DoesNotHideTheDifference()
    {
        var inputs = Simple([
            L("CHEM 101", "1", At(3, 9, 10)),
            L("HIST 101", "1", At(4, 9, 10)), L("HIST 101", "2", At(3, 9, 10)), L("HIST 101", "3", At(3, 9, 10)),
            L("HIST 101", "4", At(3, 9, 10)), L("HIST 101", "5", At(3, 9, 10)),
            L("ENGR 120", "L01", At(0, 9, 10)), L("ENGR 120", "L02", At(0, 9.5, 10.5)),
            L("PHYS 111", "B07", At(0, 9, 10)), L("PHYS 111", "B08", At(1, 9, 10)),
        ]);
        var problem = Assert.Single(WatchProblems.Of(inputs, W1), p => p.SectionIds.SequenceEqual(["PHYS 111 B07"]));

        var ranked = OptionReach.Rank(inputs, problem, [W1]);

        Assert.Equal(["PHYS 111 B07", "ENGR 120 L01", "ENGR 120 L02"], ranked.Select(o => o.SectionId));
        Assert.All(ranked, o => Assert.Equal(new PartOpening(new PartKey("HIST 101", null), 1, 5), o.Tightest));
    }

    /// <summary>
    /// No full slate, one move away: A and B each have one section at the same time, and C has two, one of which clashes
    /// with A's. Moving A frees both of C's sections; moving B leaves A clashing with C 1. A comes first.
    /// </summary>
    [Fact]
    public void NoFullSlate_TheMoveThatLeavesMoreSectionsUsable_ComesFirst()
    {
        var inputs = Simple([
            L("AA 101", "1", At(0, 9, 11)), L("BB 101", "1", At(0, 9, 10)),
            L("CC 101", "1", At(0, 10, 11)), L("CC 101", "2", At(2, 9, 10)),
        ]);
        var problem = Assert.Single(WatchProblems.Of(inputs, W1), p => p.Kind == RouteProblemKind.NoFullSlate);

        var ranked = OptionReach.Rank(inputs, problem with { Options = ["BB 101 1", "AA 101 1"] }, [W1]);

        Assert.Equal(["AA 101 1", "BB 101 1"], ranked.Select(o => o.SectionId));
        Assert.Equal([2, 1], ranked.Select(o => o.Openings.Single(p => p.Part.CourseId == "CC 101").Opened));
    }

    /// <summary>Two moves away from a full slate, one move opens nothing: no openings, and the problem's order is kept.</summary>
    [Fact]
    public void NoFullSlate_TwoMovesAway_KeepsTheProblemsOrder()
    {
        var inputs = Simple([
            L("AA 101", "1", At(0, 9, 10)), L("BB 101", "1", At(0, 9, 10)),
            L("CC 101", "1", At(1, 9, 10)), L("DD 101", "1", At(1, 9, 10)),
        ]);
        var problem = WatchProblems.Of(inputs, W1).First(p => p.Kind == RouteProblemKind.NoFullSlate);

        var ranked = OptionReach.Rank(inputs, problem, [W1]);

        Assert.Equal(problem.Options, ranked.Select(o => o.SectionId));
        Assert.All(ranked, o => Assert.Empty(o.Openings));
        Assert.All(ranked, o => Assert.Null(o.Tightest));
    }

    /// <summary>
    /// Bottleneck: 101 reaches one lab of three, so moving 101 opens all three, and moving Lb or Lc opens one more
    /// (two of three). Only the labs are counted.
    /// </summary>
    [Fact]
    public void Narrowed_CountsThePartReachedTooLittle()
    {
        var inputs = Inputs([
            Sec("C", "101", Lecture, At(1, 9, 10), null, ["W1"]), Sec("C", "102", Lecture, At(1, 13, 14), null, ["W1"]),
            Sec("C", "La", Lab, At(2, 9, 11), null, ["W1"]), Sec("C", "Lb", Lab, At(1, 9, 11), null, ["W1"]),
            Sec("C", "Lc", Lab, At(1, 8, 9.5), null, ["W1"]),
        ], [Crs("C", Lecture, Lab)]);
        var problem = Assert.Single(WatchProblems.Of(inputs, W1), p => p.Kind == RouteProblemKind.Narrowed);

        var ranked = OptionReach.Rank(inputs, problem with { Options = ["C Lc", "C Lb", "C 101"] }, [W1]);

        Assert.Equal(["C 101", "C Lc", "C Lb"], ranked.Select(o => o.SectionId));
        Assert.Equal([3, 2, 2], ranked.Select(o => Assert.Single(o.Openings).Opened));
        Assert.All(ranked, o => Assert.Equal(new PartKey("C", Lab), Assert.Single(o.Openings).Part));
    }

    /// <summary>
    /// A seat shortage is ranked by seats, not by pairs. 60 students, one lecture (uncapped), T1 24 seats, and two
    /// stranded tutorials of 30 and 10 seats that each clash with the lecture. Moving the lecture frees both (64 seats:
    /// none short), T2 gives 54 (6 short), T3 gives 34 (26 short).
    /// </summary>
    [Fact]
    public void SeatShortage_IsRankedByTheStudentsLeftOut()
    {
        var watch = new AccessWatch("W1", false, false, 60);
        var inputs = Seated([
            Capped("L", Lecture, At(0, 9, 11), null), Capped("T1", Discussion, At(1, 9, 10), 24),
            Capped("T3", Discussion, At(0, 9, 10), 10), Capped("T2", Discussion, At(0, 10, 11), 30),
        ], Crs("X", Lecture, Discussion));
        var problem = Assert.Single(WatchProblems.Of(inputs, watch, SeatState.Of(inputs, [watch]), [watch]),
            p => p.Kind == RouteProblemKind.SeatShortage);

        var ranked = OptionReach.Rank(inputs, problem with { Options = ["X T3", "X T2", "X L"] }, [watch]);

        Assert.Equal([("X L", 0), ("X T2", 6), ("X T3", 26)], ranked.Select(o => (o.SectionId, o.Seats!.Unseated)));
    }

    /// <summary>
    /// What a move does for another watch's seats and bottlenecks, whatever the problem ranked. W1's stranded T2 (30
    /// seats) keeps W2 (the same sections, 50 students) at T1's 24; freeing the lecture or T2 seats all 50. W3 is not
    /// counted in seats, so its bottleneck counts instead (the case of <see cref="Narrowed_CountsThePartReachedTooLittle"/>).
    /// </summary>
    [Fact]
    public void AMove_SaysWhatItDoesForOtherWatchesSeatsAndBottlenecks()
    {
        AccessWatch w1 = new("W1", false), w2 = new("W2", false, false, 50);
        var sections = new[] { Capped("L", Lecture, At(0, 9, 11), null), Capped("T1", Discussion, At(1, 9, 10), 24), Capped("T2", Discussion, At(0, 10, 11), 30) };
        foreach (var s in sections) s.TagIds = ["W1", "W2"];
        var inputs = Seated(sections, Crs("X", Lecture, Discussion));
        var stranded = Assert.Single(WatchProblems.Of(inputs, w1), p => p.Kind == RouteProblemKind.Stranded);
        foreach (var option in OptionReach.Rank(inputs, stranded, [w1, w2]))
        {
            var gain = Assert.Single(option.Gains, g => g.Kind == OptionGainKind.Seats);
            Assert.Equal(("W2", 26, new StudentsSeated(50, 50)), (gain.WatchId, gain.Count, gain.Seats!));
        }

        var labs = Inputs([
            Sec("C", "101", Lecture, At(1, 9, 10), null, ["W1", "W3"]), Sec("C", "102", Lecture, At(1, 13, 14), null, ["W1", "W3"]),
            Sec("C", "La", Lab, At(2, 9, 11), null, ["W1", "W3"]), Sec("C", "Lb", Lab, At(1, 9, 11), null, ["W1", "W3"]),
            Sec("C", "Lc", Lab, At(1, 8, 9.5), null, ["W1", "W3"]),
        ], [Crs("C", Lecture, Lab)]);
        var narrowed = Assert.Single(WatchProblems.Of(labs, W1), p => p.Kind == RouteProblemKind.Narrowed);
        var best = OptionReach.Rank(labs, narrowed, [W1, new AccessWatch("W3", false)])[0];
        Assert.Equal("C 101", best.SectionId);
        Assert.Equal([new OptionGain("W3", OptionGainKind.Bottleneck, 1)], best.Gains);   // its own is the problem itself, not a gain
    }

    /// <summary>
    /// Two watches that each fit alone but not together: the figure is theirs together, and it is the problem's own, not
    /// a gain. T1 and T2 (20 seats each) and 25 students a watch: 40 of 50. T3 is stranded; freeing it seats everyone.
    /// </summary>
    [Fact]
    public void ASharedShortage_CountsTheWatchesTogether()
    {
        AccessWatch a = new("A", false, false, 25), b = new("B", false, false, 25);
        var sections = new[] { Capped("L", Lecture, At(0, 9, 10), null), Capped("T1", Discussion, At(1, 9, 10), 20),
            Capped("T2", Discussion, At(2, 9, 10), 20), Capped("T3", Discussion, At(0, 9, 10), 20) };
        foreach (var s in sections) s.TagIds = ["A", "B"];
        var inputs = Seated(sections, Crs("X", Lecture, Discussion));
        Assert.Equal(new StudentsSeated(40, 50), SeatCheck.MostSeatedTogether(inputs, [a, b], null, out _));

        var problems = WatchProblems.Of(inputs, a, SeatState.Of(inputs, [a, b]), [a, b]);
        var shared = Assert.Single(problems, p => p.Cause == ShortCause.Shared);
        var ranked = OptionReach.Rank(inputs, shared, [a, b]);
        Assert.Equal(("X T3", new StudentsSeated(50, 50)), (ranked[0].SectionId, ranked[0].Seats!));
        Assert.All(ranked, o => Assert.DoesNotContain(o.Gains, g => g.Kind == OptionGainKind.Seats));

        var stranded = Assert.Single(problems, p => p.Kind == RouteProblemKind.Stranded);
        var gain = Assert.Single(OptionReach.Rank(inputs, stranded, [a, b])[0].Gains, g => g.Kind == OptionGainKind.Seats);
        Assert.Equal(("A", "B", 10, new StudentsSeated(50, 50)), (gain.WatchId, gain.WithWatchIds, gain.Count, gain.Seats!));
    }

    /// <summary>
    /// Freeing a section never changes its campus. One lecture and tutorial T1 on campus A; T2 on campus B, stranded by
    /// the campus rule alone. 40 students, 20 seats each: freeing T2 seats nobody more (20 short), as freeing T1 does.
    /// </summary>
    [Fact]
    public void SeatShortage_FreeingASection_KeepsItsCampus()
    {
        var watch = new AccessWatch("W1", false, false, 40);
        var sections = new[]
        {
            Capped("L", Lecture, At(0, 9, 10), null), Capped("T1", Discussion, At(1, 9, 10), 20), Capped("T2", Discussion, At(2, 9, 10), 20),
        };
        foreach (var s in sections) s.CampusId = s.Id == "X T2" ? "B" : "A";
        var inputs = Seated(sections, Crs("X", Lecture, Discussion));
        var problem = new RouteProblem(RouteProblemKind.SeatShortage, "W1", ["X T2"], ["X T2", "X T1"], Cause: ShortCause.Stranded);

        Assert.Equal([20, 20], OptionReach.Rank(inputs, problem, [watch]).Select(o => o.Seats!.Unseated));
        var freed = Spot.FreedCopy(sections[2]);
        Assert.True(CampusRule.Splits(freed, sections[0]));
        Assert.False(SectionOverlap.Overlaps(freed, freed));
        Assert.Equal(60, sections[2].Schedule[0].DurationMinutes);
    }

    /// <summary>
    /// The same for a worse watch's options (<see cref="RouteAnalysis"/>). Lectures 101 (15 seats) and 102 (5), labs La
    /// and Lb (10 each) on campus A, Lc (10) on campus B, 20 students. Moving Lb onto 101's time leaves 101 only La: 5
    /// short, a seat harm with no time harm. Moving 101 or Lb puts it right; Lc cannot, being on the other campus.
    /// </summary>
    [Fact]
    public void AWorseWatchsOptions_LeaveOutASectionOnAnotherCampus()
    {
        var watch = new AccessWatch("W1", false, false, 20);
        var sections = new[]
        {
            Capped("101", Lecture, At(0, 9, 10), 15), Capped("102", Lecture, At(0, 13, 14), 5),
            Capped("La", Lab, At(1, 9, 10), 10), Capped("Lb", Lab, At(2, 9, 10), 10), Capped("Lc", Lab, At(3, 9, 10), 10),
        };
        foreach (var s in sections) s.CampusId = s.Id == "X Lc" ? "B" : "A";
        var inputs = Seated(sections, Crs("X", Lecture, Lab));
        var route = Declare(inputs, [watch], "X Lb");
        var now = SpotFor(inputs, "X Lb", 0, 0, 9).ApplyTo(inputs);

        var worse = Assert.Single(RouteAnalysis.Of(route, now).WorseProblems);

        Assert.Contains("X 101", worse.Options);
        Assert.Contains("X Lb", worse.Options);
        Assert.DoesNotContain("X Lc", worse.Options);
    }

    /// <summary>A declared problem names no watch, so its one option comes back as it is; a cancelled ranking stops.</summary>
    [Fact]
    public void ADeclaredProblem_IsUnranked_AndCancellingStops()
    {
        var inputs = Simple([L("AA 101", "1", At(0, 9, 10)), L("BB 101", "1", At(0, 9, 10))]);
        var declared = RouteProblem.Declared(inputs.Sections[0], 0);
        Assert.Empty(Assert.Single(OptionReach.Rank(inputs, declared, [W1])).Openings);

        var problem = WatchProblems.Of(inputs, W1).First(p => p.Options.Count > 0);
        Assert.Throws<OperationCanceledException>(() => OptionReach.Rank(inputs, problem, [W1], new CancellationToken(true)));
    }

    /// <summary>
    /// On random timetables, every stranded problem's openings equal a count over every full slate listed with the
    /// option's time conflicts set aside (its campus kept), every option comes back once, and no option is above one whose tightest part opens
    /// a larger share.
    /// </summary>
    [Fact]
    public void Openings_MatchBruteForce_OnRandomTimetables()
    {
        int options = 0, reordered = 0;
        for (int seed = 1; seed <= 150; seed++)
        {
            var inputs = GuidanceRandom.Timetable(seed);
            var watches = GuidanceRandom.Watches(seed);
            foreach (var watch in watches)
                foreach (var problem in WatchProblems.Of(inputs, watch).Where(p => p.Kind == RouteProblemKind.Stranded))
                {
                    var ranked = OptionReach.Rank(inputs, problem, watches);
                    SameIds(ranked.Select(o => o.SectionId), [.. problem.Options]);
                    if (!ranked.Select(o => o.SectionId).SequenceEqual(problem.Options)) reordered++;
                    for (int i = 1; i < ranked.Count; i++)
                        if (ranked[i - 1].Tightest is { } above && ranked[i].Tightest is { } below)
                            Assert.True((long)above.Opened * below.Total >= (long)below.Opened * above.Total, $"seed {seed}: order");
                    foreach (var option in ranked)
                    {
                        Assert.Equal(BruteOpenings(inputs, watch, problem.SectionIds[0], option.SectionId), option.Openings);
                        options++;
                    }
                }
        }
        output.WriteLine($"{options} options, {reordered} problems reordered");
        Assert.True(options > 50 && reordered > 5, $"too little reached: {options} options, {reordered} reordered");
    }

    /// <summary>Lists every full slate holding a section and counts, per other part, the sections found in one.</summary>
    /// <param name="inputs">The timetable.</param>
    /// <param name="watch">The watch.</param>
    /// <param name="sectionId">The stranded section.</param>
    /// <param name="freeId">The section whose time conflicts are set aside.</param>
    /// <returns>The openings expected.</returns>
    private static List<PartOpening> BruteOpenings(AccessInputs inputs, AccessWatch watch, string sectionId, string freeId)
    {
        var groups = WatchSearch.Of(inputs, watch).Groups;
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var pick = new List<Section>();
        void Go(int i)
        {
            if (i == groups.Count)
            {
                if (pick.Any(p => p.Id == sectionId)) seen.UnionWith(pick.Select(p => p.Id));
                return;
            }
            foreach (var s in groups[i].Candidates)
            {
                if (pick.Any(p => (p.Id != freeId && s.Id != freeId && SectionOverlap.Conflicts(p, s)) || (!watch.MultiCampus && CampusRule.Splits(p, s)))) continue;
                pick.Add(s);
                Go(i + 1);
                pick.RemoveAt(pick.Count - 1);
            }
        }
        Go(0);
        return groups.Where(g => g.Candidates.All(c => c.Id != sectionId))
            .Select(g => new PartOpening(new PartKey(g.CourseId, g.ComponentTypeId), g.Candidates.Count(c => seen.Contains(c.Id)), g.Candidates.Count))
            .ToList();
    }
}
