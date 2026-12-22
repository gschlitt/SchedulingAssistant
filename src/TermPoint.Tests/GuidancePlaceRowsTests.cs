using TermPoint.Services.Access.Guidance;
using TermPoint.ViewModels.Access;
using Xunit;

namespace TermPoint.Tests;

/// <summary>
/// The rows of the box by the pointer (<see cref="GuidanceText.PlaceRows"/>) and its small line
/// (<see cref="GuidanceText.PlaceFooter"/>): red for worse, green only for a problem the user set out to fix, grey for
/// no change, clashes as their own red rows, and checks still running said under the rows, never as a colour.
/// </summary>
public sealed class GuidancePlaceRowsTests
{
    /// <summary>Names as ids, except sections and watches spelled as the user would read them.</summary>
    private static readonly GuidanceNames Names = new(
        id => id.ToUpperInvariant(), id => id.ToUpperInvariant(), id => id == "i1" ? "Lee" : "", id => "");

    /// <summary>"I need to move this" with nothing ticked.</summary>
    private static readonly RouteProblem Declared =
        new(RouteProblemKind.Declared, null, ["s"], ["s"], Day: 1, StartMinutes: 540);

    /// <summary>A verdict with these harms, fixing or not, at a stage.</summary>
    private static SpotVerdict Verdict(bool fixes, IReadOnlyList<Harm> harms, JudgeStage stage = JudgeStage.Full,
        IReadOnlyList<string>? unchecked_ = null) =>
        new(harms.Count == 0 ? (fixes ? SpotRank.Solved : SpotRank.HarmsNothing) : (fixes ? SpotRank.FixesWithNewProblems : SpotRank.Worse),
            fixes, harms, null, unchecked_ ?? [], Stage: stage);

    /// <summary>A stranding makes its watch red with why; the other listed watch is grey; nothing is green with nothing ticked.</summary>
    [Fact]
    public void AStranding_IsRedWithWhy_OthersGrey()
    {
        var rows = GuidanceText.PlaceRows(Verdict(true, [new Harm(HarmKind.Stranded, "w1", ["civl204-101"])]),
            ["w1", "w2"], Declared, Names, "s");

        Assert.Equal([new PlaceRow(PlaceLook.Worse, "W1", "Strands CIVL204-101"), new PlaceRow(PlaceLook.Same, "W2", null)], rows);
    }

    /// <summary>A ticked problem fixed is green; a watch both fixed and harmed gets both rows, red first.</summary>
    [Fact]
    public void ATickedProblemFixed_IsGreen_AndAHarmToTheSameWatchStillShows()
    {
        var ticked = new RouteProblem(RouteProblemKind.Stranded, "w1", ["a1"], ["a1"]);
        var route = Declared with { AlsoFix = [ticked] };

        var rows = GuidanceText.PlaceRows(Verdict(true, [new Harm(HarmKind.Narrowing, "w1", ["b1", "b2"])]),
            ["w1"], route, Names, "s");

        Assert.Equal([new PlaceRow(PlaceLook.Worse, "W1", "Bottleneck: B1, B2"), new PlaceRow(PlaceLook.Better, "W1", "No longer strands A1")], rows);
    }

    /// <summary>A ticked problem not fixed is not green.</summary>
    [Fact]
    public void ATickedProblemNotFixed_IsGrey()
    {
        var route = Declared with { AlsoFix = [new RouteProblem(RouteProblemKind.Stranded, "w1", ["a1"], ["a1"])] };

        var rows = GuidanceText.PlaceRows(Verdict(false, []), ["w1"], route, Names, "s");

        Assert.Equal([new PlaceRow(PlaceLook.Same, "W1", null)], rows);
    }

    /// <summary>A shared seat shortage marks every watch of the group red, listed or not; a clash is its own red row, last.</summary>
    [Fact]
    public void ASharedShortage_MarksEveryWatchOfTheGroup_AndAClashIsItsOwnRow()
    {
        var shortage = new Harm(HarmKind.SeatShortage, "w1", [], Cause: ShortCause.Shared, SeatsWas: 0, SeatsNow: 3, WithWatchIds: ["w3"]);
        var clash = new Harm(HarmKind.InstructorClash, null, ["s", "t"], ResourceId: "i1");

        var rows = GuidanceText.PlaceRows(Verdict(false, [shortage, clash]), ["w1", "w2"], Declared, Names, "s");

        Assert.Equal([
            new PlaceRow(PlaceLook.Worse, "W1", "3 seats short"),
            new PlaceRow(PlaceLook.Same, "W2", null),
            new PlaceRow(PlaceLook.Worse, "W3", "3 seats short"),
            new PlaceRow(PlaceLook.Worse, "Instructor clash", "Lee, with T"),
        ], rows);
    }

    /// <summary>The small line: working while nothing is known; the watches not checked; the stage still running; nothing when complete.</summary>
    [Fact]
    public void TheSmallLine_SaysWhatIsStillBeingWorkedOut()
    {
        Assert.Equal(GuidanceText.WorkingThisOut, GuidanceText.PlaceFooter(null, Names));
        Assert.Null(GuidanceText.PlaceFooter(Verdict(true, []), Names));
        Assert.Equal(GuidanceText.CheckingSeats, GuidanceText.PlaceFooter(Verdict(true, [], JudgeStage.Quick), Names));
        Assert.Equal("Not checked: W2. " + GuidanceText.CheckingRegistration,
            GuidanceText.PlaceFooter(Verdict(true, [], JudgeStage.Seats, ["w2"]), Names));
    }

    /// <summary>
    /// The drag box's students figure (<see cref="AccessText.WouldHoldText"/>): the same as now, fewer (marked), more,
    /// no limit, and nothing when it can't be worked out (the line keeps the slates).
    /// </summary>
    [Fact]
    public void TheDragBoxStudentsFigure_SaysStillFewerOrMore()
    {
        static WatchHosted H(int? n, bool unlimited = false, SeatStatus status = SeatStatus.Counted) => new("w", n, status, unlimited);

        Assert.Equal(("still 470 students", false), AccessText.WouldHoldText(H(470), H(470)));
        Assert.Equal(("would hold 452 students (470 now)", true), AccessText.WouldHoldText(H(470), H(452)));
        Assert.Equal(("would hold 1,200 students (470 now)", false), AccessText.WouldHoldText(H(470), H(1200)));
        Assert.Equal(("would hold 452 students", false), AccessText.WouldHoldText(null, H(452)));
        Assert.Equal(("would have no seat limit", false), AccessText.WouldHoldText(H(470), H(null, unlimited: true)));
        Assert.Null(AccessText.WouldHoldText(H(470), H(null, status: SeatStatus.NoSolver)));
    }
}
