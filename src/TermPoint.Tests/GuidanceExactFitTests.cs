using TermPoint.Models;
using TermPoint.Services.Access;
using TermPoint.Services.Access.Guidance;
using Xunit;
using static TermPoint.Tests.AccessTestKit;
using static TermPoint.Tests.GuidanceKit;

namespace TermPoint.Tests;

/// <summary>
/// The exact-fit finder of the access guidance engine (<see cref="ExactFitFinding"/>, <see cref="Narrowing.FindAll"/>):
/// Greg's two drawings, the lecture and lab case, slack and narrowed pairs, un-stranding, spots that trap a pairing,
/// and the problem list with its fix check.
/// </summary>
public sealed class GuidanceExactFitTests
{
    private static readonly AccessWatch W1 = Watch("W1");

    /// <summary>A section tagged W1.</summary>
    private static Section S(string course, string code, string type, IEnumerable<SectionDaySchedule>? meetings) =>
        Sec(course, code, type, meetings, null, ["W1"]);

    private static string[] Of(string course, params string[] codes) => codes.Select(c => course + " " + c).ToArray();

    // Times of the drawings: a "slot" is a two-hour block, so two sections of one slot clash and different slots do not.
    private static SectionDaySchedule[] SlotX => At(0, 9, 11);
    private static SectionDaySchedule[] SlotY => At(1, 9, 11);
    private static SectionDaySchedule[] SlotZ => At(2, 9, 11);

    /// <summary>
    /// Greg's drawings: one lecture, labs L1 to L4 and tutorials T1 to T4. L1 to L3 sit in slot X, T1 to T3 in slot Y,
    /// L4 in slot Y and T4 in slot X, so L1 to L3 fit T1 to T3 only and L4 fits T4 only. With
    /// <paramref name="l1L2AlsoFitT4"/> L1 and L2 move to slot Z, which clashes with nothing: they fit every tutorial.
    /// </summary>
    private static AccessInputs Drawing(bool l1L2AlsoFitT4)
    {
        var sections = new List<Section> { S("DRAW 100", "A", Lecture, At(4, 8, 9)) };
        for (int i = 1; i <= 4; i++)
        {
            var labSlot = i == 4 ? SlotY : (l1L2AlsoFitT4 && i <= 2 ? SlotZ : SlotX);
            sections.Add(S("DRAW 100", "L" + i, Lab, labSlot));
            sections.Add(S("DRAW 100", "T" + i, Discussion, i == 4 ? SlotX : SlotY));
        }
        return Inputs(sections, [Crs("DRAW 100", Lecture, Lab, Discussion)]);
    }

    /// <summary>Greg's drawing 1: every lab pairs only inside its own block, nothing is shared: no exact fit.</summary>
    [Fact]
    public void Drawing1_NothingIsShared_NoExactFit()
    {
        var facts = WatchFacts.Of(Drawing(false), W1);

        Assert.True(facts.HasFullSlate);
        Assert.Empty(facts.Narrowings);
        Assert.Empty(facts.ExactFits);
    }

    /// <summary>
    /// Greg's drawing 2: L1 and L2 also fit T4, which is L4's only option and exactly its fair share. One finding:
    /// the labs are needy, L4 is the group, T4 its only option, L1 and L2 the outsiders.
    /// </summary>
    [Fact]
    public void Drawing2_TwoLabsAlsoFitTheOnlyOption_OneFinding()
    {
        var facts = WatchFacts.Of(Drawing(true), W1);

        Assert.Empty(facts.Narrowings);
        var finding = Assert.Single(facts.ExactFits);
        Assert.Equal(new PartKey("DRAW 100", Lab), finding.Needy);
        Assert.Equal(new PartKey("DRAW 100", Discussion), finding.Offered);
        Assert.Equal(Of("DRAW 100", "L4"), finding.GroupIds);
        Assert.Equal(Of("DRAW 100", "T4"), finding.OptionIds);
        Assert.Equal(Of("DRAW 100", "L1", "L2"), finding.OutsiderIds);
        Assert.Equal(
            [new TrappedPairing("DRAW 100 L1", "DRAW 100 T4"), new TrappedPairing("DRAW 100 L2", "DRAW 100 T4")],
            finding.TrappedPairs);
    }

    /// <summary>
    /// The lecture and lab case: lecture 101 fits only labs L1 to L3 (exactly its fair share, three of six), lecture
    /// 102 fits all six. One finding: lectures needy, group 101, options L1 to L3, outsider 102.
    /// </summary>
    private static AccessInputs LecturesAndLabs(int labsOf101)
    {
        // 101 on Monday 9 fits the labs on Tuesday; the labs it clashes with sit on Monday. 102 (Wednesday) fits all.
        var sections = new List<Section>
        {
            S("CIVL 311", "101", Lecture, At(0, 9, 10)), S("CIVL 311", "102", Lecture, At(2, 9, 10)),
        };
        for (int i = 1; i <= 6; i++)
            sections.Add(S("CIVL 311", "L" + i, Lab, i <= labsOf101 ? At(1, 9, 11) : At(0, 9, 11)));
        return Inputs(sections, [Crs("CIVL 311", Lecture, Lab)]);
    }

    /// <summary>101 fits exactly its fair share of the labs and 102 fits them all: one finding.</summary>
    [Fact]
    public void TwoLecturesSixLabs_ExactShareOfSharedLabs_OneFinding()
    {
        var facts = WatchFacts.Of(LecturesAndLabs(3), W1);

        Assert.Empty(facts.Narrowings);
        var finding = Assert.Single(facts.ExactFits);
        Assert.Equal(new PartKey("CIVL 311", Lecture), finding.Needy);
        Assert.Equal(new PartKey("CIVL 311", Lab), finding.Offered);
        Assert.Equal(Of("CIVL 311", "101"), finding.GroupIds);
        Assert.Equal(Of("CIVL 311", "L1", "L2", "L3"), finding.OptionIds);
        Assert.Equal(Of("CIVL 311", "102"), finding.OutsiderIds);
        Assert.Equal(3, finding.TrappedPairs.Count);
    }

    /// <summary>With slack (101 fits four labs) nothing is trapped.</summary>
    [Fact]
    public void TwoLecturesSixLabs_Slack_NoFinding()
    {
        var facts = WatchFacts.Of(LecturesAndLabs(4), W1);

        Assert.Empty(facts.Narrowings);
        Assert.Empty(facts.ExactFits);
    }

    /// <summary>When 101 fits too few labs the pair is narrowed, and a narrowed pair has no exact fit.</summary>
    [Fact]
    public void TwoLecturesSixLabs_Narrowed_NoExactFit()
    {
        var facts = WatchFacts.Of(LecturesAndLabs(2), W1);

        Assert.Single(facts.Narrowings);
        Assert.Empty(facts.ExactFits);
    }

    /// <summary>
    /// The GEOE-Y3 shape. L6 is stranded at the start (it clashes with both lectures); 101 fits L1 to L3, 102 fits L3
    /// to L5. A spot that moves L6 to a time only 102 fits adds a seat, not demand, and so makes no exact fit.
    /// </summary>
    [Fact]
    public void AStrandedLabMovedToAUsableTime_HasNoExactFitHarm()
    {
        // 101 Monday 9-10, 102 Monday 9:30-10:30. L1, L2 clash with 102 only; L4, L5 with 101 only; L3 with neither.
        AccessInputs Timetable(double l6Start) => Inputs(
        [
            S("GEOE 200", "101", Lecture, At(0, 9, 10)), S("GEOE 200", "102", Lecture, At(0, 9.5, 10.5)),
            S("GEOE 200", "L1", Lab, At(0, 10, 11)), S("GEOE 200", "L2", Lab, At(0, 10, 11)),
            S("GEOE 200", "L3", Lab, At(2, 9, 10)),
            S("GEOE 200", "L4", Lab, At(0, 8, 9.5)), S("GEOE 200", "L5", Lab, At(0, 8, 9.5)),
            S("GEOE 200", "L6", Lab, At(0, l6Start, l6Start + 1)),
        ], [Crs("GEOE 200", Lecture, Lab)]);
        var inputs = Timetable(9.5);
        var route = Declare(inputs, [W1], "GEOE 200 L6");
        SameIds(route.FactsAtStart(W1).StrandedIds, "GEOE 200 L6");
        Assert.Empty(route.FactsAtStart(W1).ExactFits);

        var verdict = Judge(route, inputs, SpotFor(inputs, "GEOE 200 L6", 0, 0, 8.5));

        Assert.DoesNotContain(verdict.Harms, h => h.Kind == HarmKind.ExactFit);
        Assert.Equal(SpotRank.Solved, verdict.Rank);
    }

    /// <summary>
    /// A spot that traps a pairing: 101 fits labs L1 to L4 of six (slack), and moving L4 onto a time that clashes
    /// with 101 leaves it exactly its share of three while 102 still fits all six. The spot is neither solved nor
    /// harmless, and the harm names the exact fit; the promise check (<see cref="GuidanceKit.Judge(RouteStart, AccessInputs, Spot)"/>) agrees.
    /// </summary>
    [Fact]
    public void ASpotThatCreatesATrap_IsNamedAsAnExactFitHarm()
    {
        // L5, L6 are 1.5 hours, so L4 (2 hours) trades places with neither of them.
        var inputs = Inputs(
        [
            S("CIVL 311", "101", Lecture, At(0, 9, 10)), S("CIVL 311", "102", Lecture, At(2, 9, 10)),
            S("CIVL 311", "L1", Lab, At(1, 9, 11)), S("CIVL 311", "L2", Lab, At(1, 9, 11)),
            S("CIVL 311", "L3", Lab, At(1, 9, 11)), S("CIVL 311", "L4", Lab, At(1, 9, 11)),
            S("CIVL 311", "L5", Lab, At(0, 9, 10.5)), S("CIVL 311", "L6", Lab, At(0, 9, 10.5)),
        ], [Crs("CIVL 311", Lecture, Lab)]);
        Assert.Empty(WatchFacts.Of(inputs, W1).ExactFits);
        var route = Declare(inputs, [W1], "CIVL 311 L4");

        var verdict = Judge(route, inputs, SpotFor(inputs, "CIVL 311 L4", 0, 0, 9));

        Assert.NotEqual(SpotRank.Solved, verdict.Rank);
        Assert.NotEqual(SpotRank.HarmsNothing, verdict.Rank);
        var harm = HasKind(verdict.Harms, HarmKind.ExactFit, "W1");
        var finding = Assert.IsType<ExactFitFinding>(harm.ExactFit);
        Assert.Equal(Of("CIVL 311", "101"), finding.GroupIds);
        Assert.Equal(Of("CIVL 311", "L1", "L2", "L3"), finding.OptionIds);
        Assert.Equal(Of("CIVL 311", "102"), finding.OutsiderIds);
        Assert.Equal(Of("CIVL 311", "101"), harm.SectionIds);
    }

    /// <summary>
    /// The problem list names the exact fit with its options in order (group, options, outsiders, then the sections
    /// whose move alone dissolves it), and it is fixed once the outsider no longer fits the shared options.
    /// </summary>
    [Fact]
    public void Problems_ExactFit_ListedAndFixedWhenTheOutsiderLeavesTheOptions()
    {
        var inputs = LecturesAndLabs(3);

        var problem = Assert.Single(WatchProblems.Of(inputs, W1));

        Assert.Equal(RouteProblemKind.ExactFit, problem.Kind);
        Assert.Equal("W1", problem.WatchId);
        Assert.Equal(Of("CIVL 311", "101"), problem.SectionIds);
        Assert.Equal(Of("CIVL 311", "101", "L1", "L2", "L3", "102", "L4", "L5", "L6"), problem.Options);
        var route = FromProblem(inputs, [W1], problem);
        Assert.False(WatchProblems.IsFixed(problem, route, inputs));

        // 102 moves to Tuesday 9, where labs L1 to L3 are: it fits L4 to L6 only, and the split is clean.
        var fixedInputs = Inputs(
        [
            S("CIVL 311", "101", Lecture, At(0, 9, 10)), S("CIVL 311", "102", Lecture, At(1, 9, 10)),
            S("CIVL 311", "L1", Lab, At(1, 9, 11)), S("CIVL 311", "L2", Lab, At(1, 9, 11)), S("CIVL 311", "L3", Lab, At(1, 9, 11)),
            S("CIVL 311", "L4", Lab, At(0, 9, 11)), S("CIVL 311", "L5", Lab, At(0, 9, 11)), S("CIVL 311", "L6", Lab, At(0, 9, 11)),
        ], [Crs("CIVL 311", Lecture, Lab)]);
        Assert.True(WatchProblems.IsFixed(problem, route, fixedInputs));

        // Moving 101 off the labs it fits (onto L1-L3's Tuesday) leaves a narrowing, not a fix.
        Assert.False(WatchProblems.IsFixed(problem, route, LecturesAndLabs(2)));
    }

    /// <summary>The harm is a note, not a blocker, when the switch is off (documented; here only that it is on today).</summary>
    [Fact]
    public void ExactFitIsHarm_IsOnUntilGregDecides()
    {
        Assert.True(WatchHarm.ExactFitIsHarm);
    }

    /// <summary>A start that already had the trapped pairing is not worse for it; one without it is.</summary>
    [Fact]
    public void WatchHarm_ATrapThatWasThereAtTheStart_IsNotHarm()
    {
        var trapped = WatchFacts.Of(LecturesAndLabs(3), W1);
        var clean = WatchFacts.Of(LecturesAndLabs(4), W1);

        Assert.Empty(WatchHarm.Since(trapped, trapped));
        Assert.Empty(WatchHarm.Since(trapped, clean));
        var harm = Assert.Single(WatchHarm.Since(clean, trapped));
        Assert.Equal(HarmKind.ExactFit, harm.Kind);
        Assert.True(harm.SameAs(Assert.Single(WatchHarm.Since(clean, trapped))));
        Assert.Empty(WatchHarm.New(clean, trapped, trapped));
        Assert.Single(WatchHarm.New(clean, clean, trapped));
    }

    /// <summary>A pair that was narrowed at the start and is an exact fit now is progress, not harm.</summary>
    [Fact]
    public void WatchHarm_NarrowedAtTheStart_ThenAnExactFit_IsNotHarm()
    {
        var narrowed = WatchFacts.Of(LecturesAndLabs(2), W1);
        var trapped = WatchFacts.Of(LecturesAndLabs(3), W1);

        Assert.Empty(WatchHarm.Since(narrowed, trapped));
    }
}
