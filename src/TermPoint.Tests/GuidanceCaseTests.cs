using TermPoint.Models;
using TermPoint.Services.Access;
using TermPoint.Services.Access.Guidance;
using Xunit;
using static TermPoint.Tests.AccessTestKit;
using static TermPoint.Tests.GuidanceKit;

namespace TermPoint.Tests;

/// <summary>
/// The thirteen hand-built cases of the access guidance ledger: each a small timetable with the answer the charter
/// says guidance must give. They are skipped until the step that makes them pass is built; each skip names that step.
/// </summary>
public sealed class GuidanceCaseTests
{
    /// <summary>Skip text for cases that need the narrowing step.</summary>
    public const string NarrowingStep = GuidanceSteps.Narrowing;

    /// <summary>Skip text for cases that need the spot-verdicts step.</summary>
    public const string VerdictsStep = GuidanceSteps.SpotVerdicts;

    private static readonly AccessWatch W1 = Watch("W1");
    private static readonly AccessWatch W2 = Watch("W2");

    /// <summary>A section tagged with the comma-separated tags (W1 unless said), at an optional campus.</summary>
    private static Section S(string course, string code, string type, IEnumerable<SectionDaySchedule>? meetings,
        string tags = "W1", string? campus = null) =>
        Sec(course, code, type, meetings, campus, tags.Length == 0 ? [] : tags.Split(','));

    /// <summary>The ids of one course's sections with the given codes.</summary>
    private static string[] Of(string course, params string[] codes) => codes.Select(c => course + " " + c).ToArray();

    // ---- Case 1: two lectures, six labs (fair share) ----

    /// <summary>
    /// Case 1a. Moving lecture 101 onto Monday morning fixes the declared problem but leaves it reaching only two of
    /// six labs, while lectures should share the labs fairly (three each): a narrowing. Wednesday is clean.
    /// </summary>
    [Fact(Skip = VerdictsStep)]
    public void Case1a_TwoLecturesSixLabs_MovingOntoTheLabsNarrows()
    {
        var inputs = Inputs(
        [
            S("CIVL 311", "101", Lecture, At(1, 9, 10)), S("CIVL 311", "102", Lecture, At(1, 13, 14)),
            S("CIVL 311", "L1", Lab, At(3, 9, 11)), S("CIVL 311", "L2", Lab, At(3, 13, 15)),
            S("CIVL 311", "L3", Lab, At(0, 9, 11)), S("CIVL 311", "L4", Lab, At(0, 9, 11)),
            S("CIVL 311", "L5", Lab, At(0, 9, 11)), S("CIVL 311", "L6", Lab, At(0, 9, 11)),
        ], [Crs("CIVL 311", Lecture, Lab)]);
        var route = Declare(inputs, [W1], "CIVL 311 101");

        var monday = Judge(route, inputs, SpotFor(inputs, "CIVL 311 101", 0, 0, 9));
        Assert.True(monday.Fixes);
        Assert.NotEqual(SpotRank.Solved, monday.Rank);
        Assert.NotEqual(SpotRank.HarmsNothing, monday.Rank);
        var harm = Has(monday.Harms, HarmKind.Narrowing, "W1", "CIVL 311 101");
        var finding = Assert.IsType<NarrowingFinding>(harm.Narrowing);
        Assert.Equal(new PartKey("CIVL 311", Lecture), finding.Narrowed);
        Assert.Equal(new PartKey("CIVL 311", Lab), finding.Reached);
        Assert.Equal(["CIVL 311 101"], finding.SectionIds);
        SameIds(finding.ReachIds, Of("CIVL 311", "L1", "L2"));
        SameIds(finding.OutOfReachIds, Of("CIVL 311", "L3", "L4", "L5", "L6"));
        Assert.Equal(2, finding.SisterCount);
        Assert.Equal(6, finding.ReachedPartSize);
        Assert.Equal(3, finding.Need);

        var wednesday = Judge(route, inputs, SpotFor(inputs, "CIVL 311 101", 0, 2, 9));
        Assert.Equal(SpotRank.Solved, wednesday.Rank);
        Assert.Empty(wednesday.Harms);
    }

    /// <summary>
    /// Case 1b. With one lecture at Monday 9 the four labs it clashes with are stranded, not "narrowed": a part of
    /// one section is never narrowed.
    /// </summary>
    [Fact(Skip = NarrowingStep)]
    public void Case1b_OneLecture_UnreachedLabsAreStrandedNotNarrowed()
    {
        var inputs = Inputs(
        [
            S("CIVL 311", "101", Lecture, At(0, 9, 10)),
            S("CIVL 311", "L1", Lab, At(3, 9, 11)), S("CIVL 311", "L2", Lab, At(3, 13, 15)),
            S("CIVL 311", "L3", Lab, At(0, 9, 11)), S("CIVL 311", "L4", Lab, At(0, 9, 11)),
            S("CIVL 311", "L5", Lab, At(0, 9, 11)), S("CIVL 311", "L6", Lab, At(0, 9, 11)),
        ], [Crs("CIVL 311", Lecture, Lab)]);

        var facts = WatchFacts.Of(inputs, W1);

        Assert.True(facts.HasFullSlate);
        SameIds(facts.StrandedIds, Of("CIVL 311", "L3", "L4", "L5", "L6"));
        Assert.Empty(facts.Narrowings);
    }

    // ---- Case 2: shared labs ----

    /// <summary>
    /// Case 2. Lectures 101 and 102 each reach three labs, which is enough alone (fair share two), but together
    /// they reach only {L1, L2, L3} and need four: the pair is narrowed.
    /// </summary>
    [Fact(Skip = VerdictsStep)]
    public void Case2_SharedLabs_TheTwoTogetherNeedMore()
    {
        var inputs = Inputs(
        [
            S("CIVL 311", "101", Lecture, At(0, 9, 10)), S("CIVL 311", "102", Lecture, At(1, 13, 14)),
            S("CIVL 311", "103", Lecture, At(1, 9, 10)),
            S("CIVL 311", "L1", Lab, At(3, 9, 11)), S("CIVL 311", "L2", Lab, At(3, 13, 15)),
            S("CIVL 311", "L3", Lab, At(4, 9, 11)), S("CIVL 311", "L4", Lab, At(0, 9, 11)),
            S("CIVL 311", "L5", Lab, At(0, 9, 11)), S("CIVL 311", "L6", Lab, At(0, 9, 11)),
        ], [Crs("CIVL 311", Lecture, Lab)]);
        Assert.Empty(WatchFacts.Of(inputs, W1).Narrowings);
        var route = Declare(inputs, [W1], "CIVL 311 102");

        var verdict = Judge(route, inputs, SpotFor(inputs, "CIVL 311 102", 0, 0, 10));

        var harm = Has(verdict.Harms, HarmKind.Narrowing, "W1", "CIVL 311 101", "CIVL 311 102");
        var finding = Assert.IsType<NarrowingFinding>(harm.Narrowing);
        SameIds(finding.ReachIds, Of("CIVL 311", "L1", "L2", "L3"));
        Assert.Equal(4, finding.Need);
    }

    // ---- Case 3: un-stranding a lab ----

    /// <summary>
    /// Case 3. Lab L5 clashes with both lectures, so it is stranded. Moving it to Tuesday 9 clashes with one
    /// lecture only: solved. Its old stranding must not be counted as demand, or lecture 101 (reaching L1, L2)
    /// would look short (the GEOE-Y3 bug).
    /// </summary>
    [Fact(Skip = VerdictsStep)]
    public void Case3_UnstrandingALab_IsSolvedAndNotNarrowed()
    {
        var inputs = Inputs(
        [
            S("CIVL 311", "101", Lecture, At(1, 9, 10)), S("CIVL 311", "102", Lecture, At(1, 13, 14)),
            S("CIVL 311", "L1", Lab, At(2, 9, 11)), S("CIVL 311", "L2", Lab, At(2, 13, 15)),
            S("CIVL 311", "L3", Lab, At(1, 9, 11)), S("CIVL 311", "L4", Lab, At(1, 8, 9.5)),
            S("CIVL 311", "L5", Lab, At(1, 9.5, 13.5)),
        ], [Crs("CIVL 311", Lecture, Lab)]);
        var route = Declare(inputs, [W1], "CIVL 311 L5");
        var start = route.FactsAtStart(W1);
        SameIds(start.StrandedIds, Of("CIVL 311", "L5"));
        Assert.Empty(start.Narrowings);

        var spot = SpotFor(inputs, "CIVL 311 L5", 0, 1, 9);
        var verdict = Judge(route, inputs, spot);
        Assert.Equal(SpotRank.Solved, verdict.Rank);
        Assert.Empty(verdict.Harms);

        var after = spot.ApplyTo(inputs);
        var facts = WatchFacts.Of(after, W1, atStart: start);
        Assert.Empty(facts.StrandedIds);
        Assert.Empty(facts.Narrowings);
    }

    // ---- Case 4: a swap ----

    /// <summary>Case 4a. Two sections of one watch trade places: a clean swap that fixes the problem.</summary>
    [Fact(Skip = VerdictsStep)]
    public void Case4a_ASwap_TradingPlacesIsClean()
    {
        var inputs = Simple([
            S("ENGL 101", "101", Lecture, At(0, 9, 10)),
            S("HIST 101", "101", Lecture, At(2, 11, 12)),
        ]);
        var route = Declare(inputs, [W1], "ENGL 101 101");

        var verdict = Judge(route, inputs, SpotFor(inputs, "ENGL 101 101", 0, 2, 11));

        Assert.Equal(SpotRank.Swap, verdict.Rank);
        Assert.Equal("HIST 101 101", verdict.Swap?.SectionId);
        Assert.True(verdict.Fixes);
        Assert.Empty(verdict.Harms);
    }

    /// <summary>
    /// Case 4b. The same trade, but the other section also sits in watch W2 beside a Monday 9 section: trading
    /// would put it on that section, so it is no swap.
    /// </summary>
    [Fact(Skip = VerdictsStep)]
    public void Case4b_ATradeThatHurtsAnotherWatch_IsNoSwap()
    {
        var inputs = Simple([
            S("ENGL 101", "101", Lecture, At(0, 9, 10)),
            S("HIST 101", "101", Lecture, At(2, 11, 12), "W1,W2"),
            S("GEOG 101", "101", Lecture, At(0, 9, 10), "W2"),
        ]);
        var route = Declare(inputs, [W1, W2], "ENGL 101 101");

        var verdict = Judge(route, inputs, SpotFor(inputs, "ENGL 101 101", 0, 2, 11));

        Assert.Null(verdict.Swap);
        Assert.NotEqual(SpotRank.Swap, verdict.Rank);
        Assert.NotEqual(SpotRank.Solved, verdict.Rank);
    }

    // ---- Case 5: instructor clashes ----

    /// <summary>
    /// Case 5a. Moving X onto Wednesday 9 puts instructor I1 in two places (X and PHIL 200). The clash X already
    /// had with PHIL 210 is not counted. Friday is clean.
    /// </summary>
    [Fact(Skip = VerdictsStep)]
    public void Case5a_InstructorClash_OnlyTheNewOneCounts()
    {
        var inputs = Simple([
            Teach(S("ENGL 101", "101", Lecture, At(0, 9, 10).Concat(At(3, 14, 15))), "I1"),
            S("HIST 101", "101", Lecture, At(1, 9, 10)),
            Teach(S("PHIL 200", "101", Lecture, At(2, 9, 10.5), ""), "I1"),
            Teach(S("PHIL 210", "101", Lecture, At(3, 14, 15), ""), "I1"),
        ]);
        var route = Declare(inputs, [W1], "ENGL 101 101", 0);

        var wednesday = Judge(route, inputs, SpotFor(inputs, "ENGL 101 101", 0, 2, 9));
        Assert.Equal(SpotRank.FixesWithNewProblems, wednesday.Rank);
        Assert.True(wednesday.Fixes);
        Assert.Null(wednesday.Swap);
        var clash = Assert.Single(wednesday.Harms);
        Has([clash], HarmKind.InstructorClash, null, "ENGL 101 101", "PHIL 200 101");
        Assert.Equal("I1", clash.ResourceId);

        var friday = Judge(route, inputs, SpotFor(inputs, "ENGL 101 101", 0, 4, 9));
        Assert.Equal(SpotRank.Solved, friday.Rank);
        Assert.Empty(friday.Harms);
    }

    /// <summary>
    /// Case 5b. Moving the CHEM lecture to Monday 12 does not free its stranded lab, and puts instructor I2 in two
    /// places: Worse, never "harms nothing". Trading with PHIL 300 would not fix the lab, so there is no swap.
    /// </summary>
    [Fact(Skip = VerdictsStep)]
    public void Case5b_InstructorClash_WithoutFixing_IsWorse()
    {
        var inputs = Inputs(
        [
            Teach(S("ENGL 101", "101", Lecture, At(0, 9, 10).Concat(At(3, 14, 15))), "I1"),
            S("HIST 101", "101", Lecture, At(1, 9, 10)),
            Teach(S("PHIL 200", "101", Lecture, At(2, 9, 10.5), ""), "I1"),
            Teach(S("PHIL 210", "101", Lecture, At(3, 14, 15), ""), "I1"),
            Teach(S("CHEM 110", "C1", Lecture, At(0, 11, 12)), "I2"),
            S("CHEM 110", "CL1", Lab, At(0, 11, 13)), S("CHEM 110", "CL2", Lab, At(1, 11, 13)),
            Teach(S("PHIL 300", "101", Lecture, At(0, 12, 13), ""), "I2"),
        ], [Crs("CHEM 110", Lecture, Lab), Crs("ENGL 101", Lecture), Crs("HIST 101", Lecture),
            Crs("PHIL 200", Lecture), Crs("PHIL 210", Lecture), Crs("PHIL 300", Lecture)]);
        var problem = Assert.Single(WatchProblems.Of(inputs, W1),
            p => p.Kind == RouteProblemKind.Stranded && p.SectionIds.SequenceEqual(new[] { "CHEM 110 CL1" }));
        var route = FromProblem(inputs, [W1], problem);

        var verdict = Judge(route, inputs, problem, SpotFor(inputs, "CHEM 110 C1", 0, 0, 12));

        Assert.Equal(SpotRank.Worse, verdict.Rank);
        Assert.NotEqual(SpotRank.HarmsNothing, verdict.Rank);
        Assert.False(verdict.Fixes);
        Has(verdict.Harms, HarmKind.InstructorClash, null, "CHEM 110 C1", "PHIL 300 101");
        Assert.Contains(verdict.Harms, h => h.ResourceId == "I2");
        Assert.Null(verdict.Swap);
    }

    // ---- Case 6: every-fix stranding ----

    /// <summary>
    /// Case 6a. ARTS and BUSN clash (one move needed), and whichever moves, lab CL1 is stranded by the lecture:
    /// an every-fix problem listed on its own, with the lecture or the lab as the way out.
    /// </summary>
    [Fact]
    public void Case6a_EveryFixStranded_IsListedUpFront()
    {
        var inputs = Inputs(
        [
            S("ARTS 101", "101", Lecture, At(0, 9, 10)), S("BUSN 101", "101", Lecture, At(0, 9, 10)),
            S("CHEM 120", "C1", Lecture, At(1, 9, 10)),
            S("CHEM 120", "CL1", Lab, At(1, 9, 11)), S("CHEM 120", "CL2", Lab, At(2, 9, 11)),
            S("CHEM 120", "CL3", Lab, At(3, 9, 11)),
        ], [Crs("CHEM 120", Lecture, Lab), Crs("ARTS 101", Lecture), Crs("BUSN 101", Lecture)]);

        var facts = WatchFacts.Of(inputs, W1);
        Assert.False(facts.HasFullSlate);
        Assert.Equal(1, facts.MovesNeeded);
        SameIds(facts.EveryFixStrandedIds, "CHEM 120 CL1");

        var problems = WatchProblems.Of(inputs, W1);
        var noSlate = Assert.Single(problems, p => p.Kind == RouteProblemKind.NoFullSlate);
        SameIds(noSlate.Options, "ARTS 101 101", "BUSN 101 101");
        var everyFix = Assert.Single(problems, p => p.Kind == RouteProblemKind.EveryFixStranded);
        Assert.Equal(["CHEM 120 CL1"], everyFix.SectionIds);
        SameIds(everyFix.Options, "CHEM 120 CL1", "CHEM 120 C1");
    }

    /// <summary>
    /// Case 6b. From the no-full-slate problem: moving ARTS to Thursday 13 is solved (CL1's stranding was there
    /// at the start, so no spot is blamed). Moving it to Wednesday 9 strands CL2. Moving the lecture to Wednesday 9
    /// does not fix the slate and strands CL2 under every fix (the CIVL301 101 case).
    /// </summary>
    [Fact(Skip = VerdictsStep)]
    public void Case6b_EveryFixStranded_IsNotBlamedOnTheSpot()
    {
        var inputs = Inputs(
        [
            S("ARTS 101", "101", Lecture, At(0, 9, 10)), S("BUSN 101", "101", Lecture, At(0, 9, 10)),
            S("CHEM 120", "C1", Lecture, At(1, 9, 10)),
            S("CHEM 120", "CL1", Lab, At(1, 9, 11)), S("CHEM 120", "CL2", Lab, At(2, 9, 11)),
            S("CHEM 120", "CL3", Lab, At(3, 9, 11)),
        ], [Crs("CHEM 120", Lecture, Lab), Crs("ARTS 101", Lecture), Crs("BUSN 101", Lecture)]);
        var problem = Assert.Single(WatchProblems.Of(inputs, W1), p => p.Kind == RouteProblemKind.NoFullSlate);
        var route = FromProblem(inputs, [W1], problem);

        var thursday = Judge(route, inputs, problem, SpotFor(inputs, "ARTS 101 101", 0, 3, 13));
        Assert.Equal(SpotRank.Solved, thursday.Rank);
        Assert.Empty(thursday.Harms);

        var wednesday = Judge(route, inputs, problem, SpotFor(inputs, "ARTS 101 101", 0, 2, 9));
        Assert.True(wednesday.Fixes);
        Has(wednesday.Harms, HarmKind.Stranded, "W1", "CHEM 120 CL2");
        Assert.Single(wednesday.Harms);
        Assert.NotEqual(SpotRank.Solved, wednesday.Rank);

        var lecture = Judge(route, inputs, problem, SpotFor(inputs, "CHEM 120 C1", 0, 2, 9));
        Assert.False(lecture.Fixes);
        Has(lecture.Harms, HarmKind.EveryFixStranded, "W1", "CHEM 120 CL2");
        Assert.Single(lecture.Harms);
        Assert.Equal(SpotRank.Worse, lecture.Rank);
    }

    // ---- Case 7: odd and even weeks ----

    /// <summary>
    /// Case 7. A meeting keeps its week pattern when moved: the Thursday "even" meeting beside a Tuesday "odd" one
    /// does not clash. A weekly meeting moved over the "odd" meeting does. (It goes to Tuesday 10, not 9: at Tuesday 9
    /// it would trade places with the odd meeting, the same length, and be a clean swap.)
    /// </summary>
    [Fact(Skip = VerdictsStep)]
    public void Case7_OddAndEvenWeeks_KeepTheirPattern()
    {
        var inputs = Simple([
            S("PHYS 101", "101", Lecture, At(1, 9, 12, "odd")),
            S("MATH 101", "101", Lecture, At(3, 9, 12, "even")),
            S("CHEM 101", "101", Lecture, At(4, 9, 12)),
        ]);

        var routeQ = Declare(inputs, [W1], "MATH 101 101");
        var spotQ = SpotFor(inputs, "MATH 101 101", 0, 1, 9);
        Assert.Equal("even", spotQ.Schedule[0].Frequency);
        Assert.Equal(SpotRank.Solved, Judge(routeQ, inputs, spotQ).Rank);

        var routeR = Declare(inputs, [W1], "CHEM 101 101");
        var verdictR = Judge(routeR, inputs, SpotFor(inputs, "CHEM 101 101", 0, 1, 10));
        Assert.Null(verdictR.Swap);
        Assert.True(verdictR.Fixes);
        HasKind(verdictR.Harms, HarmKind.NoFullSlate, "W1");
        Assert.NotEqual(SpotRank.Solved, verdictR.Rank);
    }

    // ---- Case 8: sections with no time ----

    /// <summary>
    /// Case 8. Sections with no meetings never clash: they count as seats (BL1 keeps B1's fair share at one and a
    /// half labs) and are never offered as something to move.
    /// </summary>
    [Fact(Skip = NarrowingStep)]
    public void Case8_SectionsWithNoTime_AreSeatsNotProblems()
    {
        var inputs = Inputs(
        [
            S("ENGL 101", "101", Lecture, null),
            S("BIOL 201", "B1", Lecture, At(1, 9, 10)), S("BIOL 201", "B2", Lecture, At(3, 9, 10)),
            S("BIOL 201", "BL1", Lab, null),
            S("BIOL 201", "BL2", Lab, At(1, 9, 11)), S("BIOL 201", "BL3", Lab, At(3, 9, 11)),
        ], [Crs("BIOL 201", Lecture, Lab), Crs("ENGL 101", Lecture)]);

        var facts = WatchFacts.Of(inputs, W1);

        Assert.True(facts.HasFullSlate);
        Assert.Empty(facts.StrandedIds);
        Assert.Empty(facts.Narrowings);
        Assert.DoesNotContain(WatchProblems.Of(inputs, W1),
            p => p.Options.Contains("ENGL 101 101") || p.Options.Contains("BIOL 201 BL1"));
    }

    // ---- Case 9: permitted overlaps ----

    /// <summary>
    /// Builds case 9's timetable, X at the given day, with or without the permit between X and Z. Z is longer than X,
    /// so moving X onto Z's start is never a swap (a swap trades meetings of the same length).
    /// </summary>
    private static AccessInputs Case9Inputs(int xDay, bool permit)
    {
        var x = S("ENGL 101", "101", Lecture, At(xDay, 9, 10));
        var y = S("HIST 101", "101", Lecture, At(2, 9, 10));
        var z = S("PHIL 101", "101", Lecture, At(1, 9, 10.5));
        if (permit) Permit(x, z);
        return Simple([x, y, z]);
    }

    /// <summary>
    /// Case 9a. With an overlap permit between X and Z, moving X onto Z's time is fine; without the permit the
    /// same move leaves no full slate.
    /// </summary>
    [Fact(Skip = VerdictsStep)]
    public void Case9a_PermittedOverlap_IsNotAClash()
    {
        var permitted = Case9Inputs(0, permit: true);
        var routeP = Declare(permitted, [W1], "ENGL 101 101");
        Assert.Equal(SpotRank.Solved, Judge(routeP, permitted, SpotFor(permitted, "ENGL 101 101", 0, 1, 9)).Rank);

        var plain = Case9Inputs(0, permit: false);
        var routeN = Declare(plain, [W1], "ENGL 101 101");
        var verdict = Judge(routeN, plain, SpotFor(plain, "ENGL 101 101", 0, 1, 9));
        Assert.Null(verdict.Swap);
        HasKind(verdict.Harms, HarmKind.NoFullSlate, "W1");
    }

    /// <summary>
    /// Case 9b. X sits on Z's time under a permit at the start. If the permit goes, the watch is worse than at the
    /// start and that is the route's current problem.
    /// </summary>
    [Fact]
    public void Case9b_ARemovedPermit_MakesTheWatchWorse()
    {
        var start = Case9Inputs(1, permit: true);
        var route = Declare(start, [W1], "HIST 101 101");
        var now = Case9Inputs(1, permit: false);

        var analysis = RouteAnalysis.Of(route, now);

        Assert.True(analysis.WorseThanStart.ContainsKey("W1"));
        HasKind(analysis.WorseThanStart["W1"], HarmKind.NoFullSlate, "W1");
        Assert.NotNull(analysis.Current);
        Assert.Equal(RouteProblemKind.WorseThanStart, analysis.Current.Kind);
        Assert.Equal("W1", analysis.Current.WatchId);
    }

    // ---- Case 10: the campus rule ----

    /// <summary>Builds case 10's timetable with the watch's Multi-campus box off or on.</summary>
    private static AccessInputs Case10Inputs() => Inputs(
    [
        S("BIOL 201", "B1", Lecture, At(0, 9, 10), campus: "Abbotsford"),
        S("BIOL 201", "BL1", Lab, At(1, 9, 11), campus: "Abbotsford"),
        S("BIOL 201", "BL2", Lab, At(0, 9, 11), campus: "Chilliwack"),
    ], [Crs("BIOL 201", Lecture, Lab)]);

    /// <summary>
    /// Case 10a. With one campus per slate, lab BL2 (Chilliwack) can never go with the Abbotsford lecture:
    /// moving it changes a time, never a campus, so nobody can fix it and no spot helps.
    /// </summary>
    [Fact(Skip = VerdictsStep)]
    public void Case10a_TheCampusRule_MovingCannotHelp()
    {
        var inputs = Case10Inputs();
        var watch = Watch("W1", multiCampus: false);

        SameIds(WatchFacts.Of(inputs, watch).StrandedIds, "BIOL 201 BL2");
        var problem = Assert.Single(WatchProblems.Of(inputs, watch),
            p => p.Kind == RouteProblemKind.Stranded && p.SectionIds.SequenceEqual(new[] { "BIOL 201 BL2" }));
        Assert.Empty(problem.Options);
        var route = FromProblem(inputs, [watch], problem);

        var verdict = Judge(route, inputs, problem, SpotFor(inputs, "BIOL 201 BL2", 0, 3, 9));

        Assert.False(verdict.Fixes);
        Assert.Empty(verdict.Harms);
        Assert.Equal(SpotRank.HarmsNothing, verdict.Rank);
    }

    /// <summary>Case 10b. With Multi-campus ticked, BL2 is stranded only by time, so moving it (or the lecture) helps.</summary>
    [Fact(Skip = VerdictsStep)]
    public void Case10b_MultiCampus_MovingHelps()
    {
        var inputs = Case10Inputs();
        var watch = Watch("W1", multiCampus: true);

        var problem = Assert.Single(WatchProblems.Of(inputs, watch),
            p => p.Kind == RouteProblemKind.Stranded && p.SectionIds.SequenceEqual(new[] { "BIOL 201 BL2" }));
        SameIds(problem.Options, "BIOL 201 BL2", "BIOL 201 B1");
        var route = FromProblem(inputs, [watch], problem);

        var verdict = Judge(route, inputs, problem, SpotFor(inputs, "BIOL 201 BL2", 0, 3, 9));

        Assert.Equal(SpotRank.Solved, verdict.Rank);
    }

    // ---- Case 11: a part of more than twelve sections ----

    /// <summary>
    /// Case 11. Nine labs on Monday morning reach only five of fourteen discussions, nine of which sit at the
    /// same time: exact narrowing (no size limit) finds it, with the lab part first in group order. The wireframe
    /// skipped any part over twelve sections.
    /// </summary>
    [Fact(Skip = NarrowingStep)]
    public void Case11_ABigPart_IsStillChecked()
    {
        var sections = new List<Section>();
        for (int i = 1; i <= 9; i++)
        {
            sections.Add(S("CIVL 315", $"A{i:D2}", Lab, At(0, 9, 11)));
            sections.Add(S("CIVL 315", $"D{i:D2}", Discussion, At(0, 9, 10)));
        }
        sections.Add(S("CIVL 315", "A10", Lab, At(1, 9, 11)));
        sections.Add(S("CIVL 315", "A11", Lab, At(1, 13, 15)));
        sections.Add(S("CIVL 315", "A12", Lab, At(2, 13, 15)));
        sections.Add(S("CIVL 315", "A13", Lab, At(3, 9, 11)));
        sections.Add(S("CIVL 315", "A14", Lab, At(3, 13, 15)));
        sections.Add(S("CIVL 315", "D10", Discussion, At(2, 9, 10)));
        sections.Add(S("CIVL 315", "D11", Discussion, At(4, 9, 10)));
        sections.Add(S("CIVL 315", "D12", Discussion, At(4, 11, 12)));
        sections.Add(S("CIVL 315", "D13", Discussion, At(4, 13, 14)));
        sections.Add(S("CIVL 315", "D14", Discussion, At(4, 15, 16)));
        var inputs = Inputs(sections, [Crs("CIVL 315", Lab, Discussion)]);

        var facts = WatchFacts.Of(inputs, W1);

        Assert.Empty(facts.StrandedIds);
        var finding = Assert.Single(facts.Narrowings);
        Assert.Equal(new PartKey("CIVL 315", Lab), finding.Narrowed);
        Assert.Equal(new PartKey("CIVL 315", Discussion), finding.Reached);
        SameIds(finding.SectionIds, Enumerable.Range(1, 9).Select(i => $"CIVL 315 A{i:D2}").ToArray());
        SameIds(finding.ReachIds, Of("CIVL 315", "D10", "D11", "D12", "D13", "D14"));
        Assert.Equal(14, finding.SisterCount);
        Assert.Equal(14, finding.ReachedPartSize);
        Assert.Equal(9, finding.Need);
        Assert.Equal(4.0 / 14, finding.Shortfall, 1e-9);
    }

    // ---- Case 12: a watch the route didn't start with ----

    /// <summary>
    /// Case 12. The route starts with W1 only. Moving CHBE (in W1 and W2) onto ENVE's time ruins W2; W2 joins the
    /// checked watches and shows as worse. The spot does not fix the problem and harms a watch: Worse.
    /// </summary>
    [Fact(Skip = VerdictsStep)]
    public void Case12_AWatchTheRouteDidNotStartWith_JoinsWhenASectionMoves()
    {
        var inputs = Simple([
            S("MECH 221", "101", Lecture, At(0, 9, 10), "W1"),
            S("CHBE 364", "101", Lecture, At(1, 9, 10), "W1,W2"),
            S("ENVE 300", "101", Lecture, At(2, 9, 10), "W2"),
        ]);
        var route = Declare(inputs, [W1, W2], "MECH 221 101");
        Assert.Equal([W1], route.StartedWith);
        var spot = SpotFor(inputs, "CHBE 364 101", 0, 2, 9);

        var verdict = Judge(route, inputs, spot);

        Assert.False(verdict.Fixes);
        HasKind(verdict.Harms, HarmKind.NoFullSlate, "W2");
        Assert.Equal(SpotRank.Worse, verdict.Rank);
        Assert.NotEqual(SpotRank.HarmsNothing, verdict.Rank);
        var analysis = RouteAnalysis.Of(route, spot.ApplyTo(inputs));
        Assert.Contains(W2, analysis.Checked);
        Assert.True(analysis.WorseThanStart.ContainsKey("W2"));
    }

    // ---- Case 13: worse still ----

    /// <summary>
    /// Case 13. B1 moved onto lab L1 strands it: the root is fixed but the watch is worse than at the start, and
    /// that is now the problem. Spots are judged against the harm already there: stranding L2 as well is worse
    /// still (and L1 is not repeated); moving L3 harms nothing more; moving B1 to Friday fixes it.
    /// </summary>
    [Fact(Skip = VerdictsStep)]
    public void Case13_WorseStill_IsJudgedAgainstWhatIsAlreadyThere()
    {
        var start = Inputs(
        [
            S("BIOL 201", "B1", Lecture, At(0, 9, 10)),
            S("BIOL 201", "L1", Lab, At(1, 9, 11)), S("BIOL 201", "L2", Lab, At(2, 9, 11)),
            S("BIOL 201", "L3", Lab, At(3, 9, 11)),
        ], [Crs("BIOL 201", Lecture, Lab)]);
        var route = Declare(start, [W1], "BIOL 201 B1");
        var now = SpotFor(start, "BIOL 201 B1", 0, 1, 9).ApplyTo(start);
        var analysis = RouteAnalysis.Of(route, now);
        Assert.True(analysis.RootFixed);
        Assert.NotNull(analysis.Current);
        Assert.Equal(RouteProblemKind.WorseThanStart, analysis.Current.Kind);
        Assert.Equal("W1", analysis.Current.WatchId);

        var l2 = Judge(route, now, SpotFor(now, "BIOL 201 L2", 0, 1, 9));
        Assert.False(l2.Fixes);
        Has(l2.Harms, HarmKind.Stranded, "W1", "BIOL 201 L2");
        Assert.Single(l2.Harms);
        Assert.NotEqual(SpotRank.Solved, l2.Rank);
        Assert.NotEqual(SpotRank.HarmsNothing, l2.Rank);

        var l3 = Judge(route, now, SpotFor(now, "BIOL 201 L3", 0, 4, 9));
        Assert.Empty(l3.Harms);
        Assert.NotEqual(SpotRank.Worse, l3.Rank);

        var b1 = Judge(route, now, SpotFor(now, "BIOL 201 B1", 0, 4, 9));
        Assert.True(b1.Fixes);
        Assert.Equal(SpotRank.Solved, b1.Rank);
    }
}
