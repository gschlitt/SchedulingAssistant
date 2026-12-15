using TermPoint.Models;
using TermPoint.Services.Access;
using TermPoint.Services.Access.Guidance;
using Xunit;
using static TermPoint.Tests.AccessTestKit;
using static TermPoint.Tests.GuidanceKit;

namespace TermPoint.Tests;

/// <summary>
/// The "Also fix" box (<see cref="RouteStart.WithAlsoFix"/>): the problems the user ticks must be fixed for a spot to be
/// green, and the ones left unticked never hold a spot back. One hand-built timetable where section A1 is stranded in two
/// watches for two different reasons, so a spot can fix one stranding and not the other.
///
/// <para>W1 holds A and B, W2 holds A and C. A1 meets Monday and Thursday at 9; A2 meets Wednesday at 9; B1 is Monday 9
/// and C1 Thursday 9. A1 clashes with B1 (stranded in W1) and with C1 (stranded in W2). The route is "I need to move this"
/// on A1's Monday meeting. Moving that meeting alone to Tuesday 9 clears W1's stranding only; moving both meetings to 10
/// (they share a start, so they move together and keep their days) clears both.</para>
/// </summary>
public sealed class GuidanceAlsoFixTests
{
    private static readonly AccessWatch W1 = Watch("W1");
    private static readonly AccessWatch W2 = Watch("W2");
    private const string A1 = "A A1";

    /// <summary>The timetable described in the class remarks.</summary>
    private static AccessInputs Timetable() => Inputs(
    [
        Sec("A", "A1", Lecture, At([0, 3], 9, 10), tags: ["W1", "W2"]),
        Sec("A", "A2", Lecture, At(2, 9, 10), tags: ["W1", "W2"]),
        Sec("B", "B1", Lecture, At(0, 9, 10), tags: ["W1"]),
        Sec("C", "C1", Lecture, At(3, 9, 10), tags: ["W2"]),
    ], [Crs("A", Lecture), Crs("B", Lecture), Crs("C", Lecture)]);

    /// <summary>The route on A1's Monday meeting, with the section's problems in the named watches ticked.</summary>
    /// <param name="inputs">The timetable.</param>
    /// <param name="ticked">The watches whose stranding of A1 is ticked; none for a plain route.</param>
    private static RouteStart Route(AccessInputs inputs, params string[] ticked)
    {
        var plain = Declare(inputs, [W1, W2], A1);
        return ticked.Length == 0 ? plain : plain.WithAlsoFix(plain.SectionProblems.Where(p => ticked.Contains(p.WatchId)).ToList());
    }

    /// <summary>Green as the drag map paints it, checked against the full judge (and the judge's promise against a fresh check).</summary>
    private static bool Green(RouteStart route, AccessInputs inputs, Spot spot)
    {
        var current = RouteAnalysis.Of(route, inputs).Current;
        Assert.NotNull(current);
        bool green = SpotJudge.IsGreen(route, inputs, current, spot);
        var verdict = Judge(route, inputs, current, spot);
        Assert.Equal(green, verdict.Rank is SpotRank.Solved or SpotRank.Swap);
        return green;
    }

    /// <summary>Moving Monday's meeting alone to Tuesday 9: A1 then clashes only with C1 on Thursday.</summary>
    private static Spot TuesdayAlone(AccessInputs inputs) => SpotFor(inputs, A1, 0, 1, 9, moveAlone: true);

    /// <summary>Moving both meetings to 10, Monday and Thursday: A1 clashes with nothing.</summary>
    private static Spot BothAtTen(AccessInputs inputs) => SpotFor(inputs, A1, 0, 0, 10);

    /// <summary>The box offers exactly the two strandings, one per watch, in the order of the watches.</summary>
    [Fact]
    public void SectionProblems_AreTheStrandingInEachWatch()
    {
        var problems = Declare(Timetable(), [W1, W2], A1).SectionProblems;

        Assert.Equal(["W1", "W2"], problems.Select(p => p.WatchId).ToArray());
        Assert.All(problems, p =>
        {
            Assert.Equal(RouteProblemKind.Stranded, p.Kind);
            Assert.Equal([A1], p.SectionIds);
        });
    }

    /// <summary>Nothing ticked: leaving the time and making nothing worse is enough, so Tuesday is green.</summary>
    [Fact]
    public void NothingTicked_ASpotThatLeavesAStrandingIsStillGreen()
    {
        var inputs = Timetable();
        Assert.True(Green(Route(inputs), inputs, TuesdayAlone(inputs)));
    }

    /// <summary>Only W1's stranding ticked: Tuesday fixes it, and W2's unticked stranding does not hold it back.</summary>
    [Fact]
    public void SubsetTicked_TheUntickedProblemDoesNotHoldASpotBack()
    {
        var inputs = Timetable();
        Assert.True(Green(Route(inputs, "W1"), inputs, TuesdayAlone(inputs)));
    }

    /// <summary>Only W2's stranding ticked: Tuesday leaves it, so Tuesday is not green; ten o'clock fixes it and is.</summary>
    [Fact]
    public void SubsetTicked_ASpotThatLeavesTheTickedProblemIsNotGreen()
    {
        var inputs = Timetable();
        var route = Route(inputs, "W2");

        Assert.False(Green(route, inputs, TuesdayAlone(inputs)));
        Assert.True(Green(route, inputs, BothAtTen(inputs)));
    }

    /// <summary>Both ticked: only a spot fixing both is green.</summary>
    [Fact]
    public void BothTicked_OnlyASpotFixingBothIsGreen()
    {
        var inputs = Timetable();
        var route = Route(inputs, "W1", "W2");

        Assert.False(Green(route, inputs, TuesdayAlone(inputs)));
        Assert.True(Green(route, inputs, BothAtTen(inputs)));
    }

    /// <summary>After a drop to Tuesday with W1 ticked the route is done; with W2 ticked it is not, and W2's stranding is still the problem.</summary>
    [Fact]
    public void AfterTheDrop_TheRouteIsDoneOnlyWhenEveryTickedProblemIsFixed()
    {
        var inputs = Timetable();
        var after = TuesdayAlone(inputs).ApplyTo(inputs, null);

        Assert.True(RouteAnalysis.Of(Route(inputs, "W1"), after).RootFixed);
        Assert.False(RouteAnalysis.Of(Route(inputs, "W2"), after).RootFixed);
    }

    /// <summary>A problem that is not one of the section's is refused, so a stale tick can never ride on a route.</summary>
    [Fact]
    public void WithAlsoFix_RefusesAProblemThatIsNotTheSections()
    {
        var inputs = Timetable();
        var route = Declare(inputs, [W1, W2], A1);
        var other = RouteProblem.Declared(inputs.Sections.Single(s => s.Id == "B B1"), 0);

        Assert.Throws<ArgumentException>(() => route.WithAlsoFix([other]));
    }
}
