using TermPoint.Services.Access.Guidance;
using TermPoint.ViewModels.Access;
using Xunit;

namespace TermPoint.Tests;

/// <summary>
/// The rows of the box by the pointer (<see cref="GuidanceText.PlaceRows"/>) and its small line
/// (<see cref="GuidanceText.PlaceFooter"/>): red for worse, green for better, a check for a problem the user set
/// out to fix, yellow for no change, grey for not known, each with its reason, clashes as their own red rows, and checks still running said under the rows, never as a colour.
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

    /// <summary>A stranding makes its watch red with why; the other listed watch is yellow; nothing is green with nothing ticked.</summary>
    [Fact]
    public void AStranding_IsRedWithWhy_OthersYellow()
    {
        var rows = GuidanceText.PlaceRows(Verdict(true, [new Harm(HarmKind.Stranded, "w1", ["civl204-101"])]),
            ["w1", "w2"], Declared, Names, "s");

        Assert.Equal([new PlaceRow(PlaceLook.Worse, "W1", "Strands CIVL204-101"), new PlaceRow(PlaceLook.Same, "W2", GuidanceText.NothingChangedText)], rows);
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
    public void ATickedProblemNotFixed_IsYellow()
    {
        var route = Declared with { AlsoFix = [new RouteProblem(RouteProblemKind.Stranded, "w1", ["a1"], ["a1"])] };

        var rows = GuidanceText.PlaceRows(Verdict(false, []), ["w1"], route, Names, "s");

        Assert.Equal([new PlaceRow(PlaceLook.Same, "W1", GuidanceText.NothingChangedText)], rows);
    }

    /// <summary>A shared seat shortage marks every watch of the group red, listed or not; a clash is its own red row; the unchanged watch comes last.</summary>
    [Fact]
    public void ASharedShortage_MarksEveryWatchOfTheGroup_AndAClashIsItsOwnRow()
    {
        var shortage = new Harm(HarmKind.SeatShortage, "w1", [], Cause: ShortCause.Shared, SeatsWas: 0, SeatsNow: 3, WithWatchIds: ["w3"])
            { Seated = new StudentsSeated(47, 50), SeatedWas = 50 };
        var clash = new Harm(HarmKind.InstructorClash, null, ["s", "t"], ResourceId: "i1");

        var rows = GuidanceText.PlaceRows(Verdict(false, [shortage, clash]), ["w1", "w2"], Declared, Names, "s");

        Assert.Equal([
            new PlaceRow(PlaceLook.Worse, "W1", "Seats for 47 of 50 students in W1 and W3 (was 50)"),
            new PlaceRow(PlaceLook.Worse, "W3", "Seats for 47 of 50 students in W1 and W3 (was 50)"),
            new PlaceRow(PlaceLook.Worse, "Instructor clash", "Lee, with T"),
            new PlaceRow(PlaceLook.Same, "W2", GuidanceText.NothingChangedText),
        ], rows);
    }

    /// <summary>
    /// A watch's own shortage counts its students; when no fewer have a seat, or it isn't known, the seats more it needs.
    /// </summary>
    [Fact]
    public void AShortage_IsSaidInStudents_AndInSeatsWhenNoFewerHaveOne()
    {
        var harm = new Harm(HarmKind.SeatShortage, "w1", [], Cause: ShortCause.Stranded, SeatsWas: 2, SeatsNow: 5);
        string? Row(Harm h) => Assert.Single(GuidanceText.PlaceRows(Verdict(false, [h]), ["w1"], Declared, Names, "s")).Reason;

        var fewer = harm with { Seated = new StudentsSeated(402, 410), SeatedWas = 410 };
        Assert.Equal("Seats for 402 of 410 students (was 410)", Row(fewer));
        Assert.Equal("Seat shortage: W1: seats for 402 of 410 students (was 410)", GuidanceText.HarmText(fewer, Names));
        Assert.Equal("Needs 3 more seats to seat everyone", Row(harm with { Seated = new StudentsSeated(402, 410), SeatedWas = 402 }));
        Assert.Equal("Needs 3 more seats to seat everyone", Row(harm));
    }

    /// <summary>
    /// A registration risk says how many of the watch's students could be left out and how many before (Greg, 2026-12-28:
    /// "27 more than what?"); two averages a student apart never read the same; a made-up cohort is a share.
    /// </summary>
    [Fact]
    public void ARegistrationRisk_SaysHowManyOfTheStudents_AndHowManyBefore()
    {
        var harm = new Harm(HarmKind.RegistrationRisk, "w1", [], Basis: GuidanceBasis.Seats, RiskWas: 0, RiskNow: 26.8, Cohort: 446);
        string Worse(Harm h) => Assert.Single(GuidanceText.PlaceRows(Verdict(false, [h]), ["w1"], Declared, Names, "s")).Reason;
        string Better(Harm h) => Assert.Single(GuidanceText.PlaceRows(Verdict(false, []) with { Gains = [h] }, ["w1"], Declared, Names, "s")).Reason;

        Assert.Equal("Registration risk: about 27 of 446 students could be left without a full slate (was 0)", Worse(harm));
        Assert.Equal("Registration risk: W1: about 27 of 446 students could be left without a full slate (was 0)", GuidanceText.HarmText(harm, Names));
        Assert.Contains("about 3 of 446 students could be left without a full slate (was 2)", Worse(harm with { RiskWas = 1.5, RiskNow = 2.5 }));
        Assert.Equal("Registration risk: about 2 of 446 students could be left without a full slate (was 5)", Better(harm with { RiskWas = 2, RiskNow = 5 }));
        Assert.Equal("No registration risk now (was about 5 of 446 students)", Better(harm with { RiskNow = 5 }));
        Assert.Equal("Registration risk: about 12% of students could be left without a full slate (was 5%)",
            Worse(harm with { Basis = GuidanceBasis.EvenShares, RiskWas = 10, RiskNow = 24, Cohort = 200 }));
    }

    /// <summary>What the move improves beyond the user's own problems is a green dot with why; a check already says it, so no second row then.</summary>
    [Fact]
    public void AGain_IsAGreenDotWithWhy_UnlessTheCheckSaysIt()
    {
        var verdict = Verdict(true, []) with
        {
            Gains = [new Harm(HarmKind.Stranded, "w1", ["a1"]), new Harm(HarmKind.MoreMoves, "w2", [], MovesWas: 1, MovesNow: 3)],
        };
        Assert.Equal([new PlaceRow(PlaceLook.Improved, "W1", "No longer strands A1"), new PlaceRow(PlaceLook.Improved, "W2", "Needs 1 move (was 3)")],
            GuidanceText.PlaceRows(verdict, ["w1", "w2"], Declared, Names, "s"));

        var route = Declared with { AlsoFix = [new RouteProblem(RouteProblemKind.Stranded, "w1", ["a1"], ["a1"])] };
        Assert.Equal([PlaceLook.Better, PlaceLook.Improved], GuidanceText.PlaceRows(verdict, ["w1", "w2"], route, Names, "s").Select(r => r.Look));

        var seats = new Harm(HarmKind.SeatShortage, "w1", [], SeatsWas: 0, SeatsNow: 8) { Seated = new StudentsSeated(402, 410), SeatedWas = 410 };
        string Row(Harm gain) => Assert.Single(GuidanceText.PlaceRows(Verdict(false, []) with { Gains = [gain] }, ["w1"], Declared, Names, "s")).Reason;
        Assert.Equal("Seats for 410 of 410 students (was 402)", Row(seats));
        Assert.Equal("Needs 8 fewer seats to seat everyone", Row(seats with { Seated = null }));
    }

    /// <summary>A watch that was not checked is grey and says so, never "nothing better or worse"; while a check runs, grey says "so far".</summary>
    [Fact]
    public void Grey_SaysWhetherTheWatchWasChecked()
    {
        PlaceRow Row(SpotVerdict verdict, WatchStatus status) =>
            Assert.Single(GuidanceText.PlaceRows(verdict, ["w1"], Declared, Names, "s", _ => status));
        var notChecked = Verdict(false, [], unchecked_: ["w1"]);

        Assert.Equal(new PlaceRow(PlaceLook.Unknown, "W1", "Not checked: too many courses"), Row(notChecked, WatchStatus.TooLarge));
        Assert.Equal(new PlaceRow(PlaceLook.Unknown, "W1", "Not checked: a course is missing a component"), Row(notChecked, WatchStatus.Incomplete));
        Assert.Equal(new PlaceRow(PlaceLook.Unknown, "W1", "Seats not checked"), Row(notChecked, WatchStatus.Checked));
        Assert.Equal(new PlaceRow(PlaceLook.Unknown, "W1", GuidanceText.NothingChangedSoFarText), Row(Verdict(false, [], JudgeStage.Quick), WatchStatus.Checked));
    }

    /// <summary>
    /// What the verdict leaves out joins the watch's row: a loss is red, a gain green, and fewer students that still meet the goal
    /// yellow. The students figure is left out when the row already says how many have seats.
    /// </summary>
    [Fact]
    public void Notes_JoinTheRows_AndSeatsAreSaidOnce()
    {
        IReadOnlyList<PlaceRow> Rows(PlaceNote note, IReadOnlyList<Harm>? harms = null, bool stillChecking = false) =>
            GuidanceText.PlaceRows(Verdict(false, harms ?? []), ["w1"], Declared, Names, "s",
                notes: new Dictionary<string, PlaceNote> { ["w1"] = note }, stillChecking: stillChecking);
        var fewer = new StudentsFigure("would hold 452 students (470 now)", PlaceLook.Worse, IsFewer: true);
        var enough = new StudentsFigure("would hold 452 students (470 now), still meets its goal of 400", PlaceLook.Same, IsFewer: true);
        var stranded = new Harm(HarmKind.Stranded, "w1", ["a1"]);
        var shortage = new Harm(HarmKind.SeatShortage, "w1", [], SeatsWas: 0, SeatsNow: 8) { Seated = new StudentsSeated(402, 410), SeatedWas = 410 };

        Assert.Equal([new PlaceRow(PlaceLook.Worse, "W1", "Strands A1; every slate would use B1; would hold 452 students (470 now)")],
            Rows(new PlaceNote(["every slate would use B1"], [], fewer), [stranded]));
        Assert.Equal([new PlaceRow(PlaceLook.Worse, "W1", "Seats for 402 of 410 students (was 410)")], Rows(new PlaceNote([], [], fewer), [shortage]));
        Assert.Equal([new PlaceRow(PlaceLook.Improved, "W1", "Slates would no longer all mix campuses")],
            Rows(new PlaceNote([], ["slates would no longer all mix campuses"], null)));
        Assert.Equal([new PlaceRow(PlaceLook.Same, "W1", "Would hold 452 students (470 now), still meets its goal of 400")], Rows(new PlaceNote([], [], enough)));
        // a figure that stays the same is said only beside a fix
        var still = new StudentsFigure("still holds 80 students", PlaceLook.Same);
        Assert.Equal([new PlaceRow(PlaceLook.Same, "W1", GuidanceText.NothingChangedText)], Rows(new PlaceNote([], [], still)));
        // yellow only once every check has run
        Assert.Equal(PlaceLook.Unknown, Assert.Single(Rows(new PlaceNote([], [], enough), stillChecking: true)).Look);
    }

    /// <summary>What changed comes first; several watches with nothing to say share the last line, grey while a check still runs.</summary>
    [Fact]
    public void UnchangedWatches_ShareOneLine_AfterTheRest()
    {
        IReadOnlyList<PlaceRow> Rows(bool stillChecking) => GuidanceText.PlaceRows(Verdict(false, [new Harm(HarmKind.Stranded, "w2", ["a1"])]),
            ["w1", "w2", "w3"], Declared, Names, "s", stillChecking: stillChecking);

        Assert.Equal([new PlaceRow(PlaceLook.Worse, "W2", "Strands A1"), new PlaceRow(PlaceLook.Same, "", "No change: W1, W3")], Rows(false));
        Assert.Equal(new PlaceRow(PlaceLook.Unknown, "", "No change so far: W1, W3"), Rows(true)[^1]);
        Assert.Equal(GuidanceText.CheckingSeats, GuidanceText.PlaceFooter(Verdict(false, []), stillChecking: true));
    }

    /// <summary>A watch that only lacks a Registration Goal is grey once every check has run, never "No change"; what did get worse still shows.</summary>
    [Fact]
    public void AMissingGoal_IsSaid_OnceEveryCheckHasRun()
    {
        IReadOnlyList<PlaceRow> Rows(SpotVerdict verdict) =>
            GuidanceText.PlaceRows(verdict, ["w1"], Declared, Names, "s", _ => WatchStatus.Checked, _ => true);
        var needsGoal = new PlaceRow(PlaceLook.Unknown, "W1", "Registration risk not checked: set a Registration Goal");

        Assert.Equal([needsGoal], Rows(Verdict(false, [])));
        Assert.Equal([new PlaceRow(PlaceLook.Unknown, "W1", GuidanceText.NothingChangedSoFarText)], Rows(Verdict(false, [], JudgeStage.Quick)));
        var worse = Rows(Verdict(false, [new Harm(HarmKind.Stranded, "w1", ["civl204-101"])]));
        Assert.Equal([PlaceLook.Worse, PlaceLook.Unknown], worse.Select(r => r.Look));
        Assert.Equal(needsGoal, worse[1]);
    }

    /// <summary>The small line: working while nothing is known; the stage still running; nothing when complete.</summary>
    [Fact]
    public void TheSmallLine_SaysWhatIsStillBeingWorkedOut()
    {
        Assert.Equal(GuidanceText.WorkingThisOut, GuidanceText.PlaceFooter(null));
        Assert.Null(GuidanceText.PlaceFooter(Verdict(true, [])));
        Assert.Equal(GuidanceText.CheckingSeats, GuidanceText.PlaceFooter(Verdict(true, [], JudgeStage.Quick)));
        Assert.Equal(GuidanceText.CheckingRegistration, GuidanceText.PlaceFooter(Verdict(true, [], JudgeStage.Seats, ["w2"])));
    }

    /// <summary>
    /// The drag box's students figure (<see cref="AccessText.WouldHoldText"/>): the same as now, fewer (marked), more,
    /// no limit, and nothing when it can't be worked out (the line keeps the slates).
    /// </summary>
    [Fact]
    public void TheDragBoxStudentsFigure_SaysStillFewerOrMore()
    {
        static WatchHosted H(int? n, bool unlimited = false, SeatStatus status = SeatStatus.Counted) => new("w", n, status, unlimited);

        Assert.Equal(new StudentsFigure("still 470 students", PlaceLook.Same), AccessText.WouldHoldText(H(470), H(470)));
        Assert.Equal(new StudentsFigure("would hold 452 students (470 now)", PlaceLook.Worse, IsFewer: true), AccessText.WouldHoldText(H(470), H(452)));
        Assert.Equal(new StudentsFigure("would hold 1,200 students (470 now)", PlaceLook.Improved), AccessText.WouldHoldText(H(470), H(1200)));
        Assert.Equal(new StudentsFigure("would hold 452 students", PlaceLook.Same), AccessText.WouldHoldText(null, H(452)));
        Assert.Equal(new StudentsFigure("would have no seat limit", PlaceLook.Improved), AccessText.WouldHoldText(H(470), H(null, unlimited: true)));
        // fewer is worse only below the goal (Greg, 2026-12-27)
        Assert.Equal(new StudentsFigure("would hold 480 students (500 now), still meets its goal of 400", PlaceLook.Same, IsFewer: true),
            AccessText.WouldHoldText(H(500), H(480), 400));
        Assert.Equal(PlaceLook.Same, AccessText.WouldHoldText(H(500), H(400), 400)!.Look);
        Assert.Equal(PlaceLook.Worse, AccessText.WouldHoldText(H(500), H(399), 400)!.Look);
        Assert.Equal(PlaceLook.Worse, AccessText.WouldHoldText(H(390), H(380), 400)!.Look);
        Assert.Null(AccessText.WouldHoldText(H(470), H(null, status: SeatStatus.NoSolver)));
    }
}
