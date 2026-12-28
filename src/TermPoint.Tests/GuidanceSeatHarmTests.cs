using TermPoint.Models;
using TermPoint.Services.Access;
using TermPoint.Services.Access.Guidance;
using Xunit;
using static TermPoint.Tests.AccessTestKit;
using static TermPoint.Tests.GuidanceKit;

namespace TermPoint.Tests;

/// <summary>
/// Seats, signups and exposure as harm and notes when spots are judged (<see cref="SeatHarm"/>, <see cref="SeatState"/>,
/// <see cref="SeatMemo"/>): an alone shortage, a shared one, narrowing replaced for counted watches, a registration risk,
/// a quiet exposure note, "worse still", the memo, unchecked watches and the route analysis. Each case has a timetable
/// small enough to work out by hand (the working is in its comment). Every verdict is also checked from scratch
/// (<see cref="GuidanceKit.Judge(RouteStart, AccessInputs, Spot)"/> runs <see cref="VerdictCheck"/>).
/// </summary>
public sealed class GuidanceSeatHarmTests
{
    /// <summary>A section with a cap (null for none) and tags.</summary>
    private static Section S(string course, string code, string type, IEnumerable<SectionDaySchedule>? meetings, int? cap, params string[] tags)
    {
        var s = Sec(course, code, type, meetings, null, tags);
        s.Capacity = cap;
        return s;
    }

    /// <summary>Inputs with no overage and the given courses.</summary>
    private static AccessInputs In(IEnumerable<Section> sections, params Course[] courses) =>
        new(sections, courses.ToDictionary(c => c.Id), Types(), true, new Dictionary<string, IReadOnlySet<string>>(),
            seatRules: new SeatRules(0));

    /// <summary>A watch with a number of students (null for none); the "Students choose" box ticked or not.</summary>
    private static AccessWatch W(string tag, int? students, bool ticked = false) => new(tag, false, ticked, students);

    /// <summary>The timetable with a section's meetings replaced (as a drop would), over the inputs' proposal.</summary>
    private static AccessInputs Moved(AccessInputs inputs, string id, IEnumerable<SectionDaySchedule> meetings)
    {
        var copy = inputs.Sections.Single(s => s.Id == id).Clone();
        copy.Schedule = meetings.ToList();
        return inputs.With(new Proposal(inputs.Proposal.UpsertedSections.Append(copy), inputs.Proposal.RemovedSectionIds));
    }

    /// <summary>A seat state flattened to text so two states can be compared.</summary>
    private static string Flat(SeatState s) =>
        string.Join(";", s.Seats.Watches.Select(w => $"{w.WatchId}|{w.Status}|{w.AloneShort:R}|{w.Cause}|{string.Join(",", w.StrandedIds)}"))
        + "#" + string.Join(";", s.Seats.Groups.Select(g => $"{g.GroupId}|{g.TogetherShort:R}|{g.SharedShort:R}"))
        + "#" + string.Join(";", s.Signups.Select(r => $"{r.WatchId}|{r.Status}|{r.Mean:R}|{r.BadYear}"))
        + "#" + string.Join(";", s.Exposures.Select(e => $"{e.WatchId}|{string.Join(",", e.SectionIds)}|{string.Join(",", e.ExposedToWatchIds)}"));

    /// <summary>
    /// (a) Stranded tutorial. Lecture L (uncapped, Monday 9-10); tutorials T1, T2, T3 (Tuesday, Wednesday, Thursday),
    /// 24 seats each; watch A has 60 students. Before: 72 seats hold 60, nothing short. The spot moves T3 to Monday 9:30
    /// where it clashes with L: T3 is in no full slate, only T1 + T2 = 48 seats are usable, 60 - 48 = 12 short. The
    /// part's candidates (72 seats) hold the students, so the cause is Stranded, and the stranded section is T3.
    /// (Monday 9:30, not 9:00: a spot at L's own start would be a clean swap with L, which harms nothing.)
    /// </summary>
    [Fact]
    public void StrandingATutorial_RaisesTheAloneShortage()
    {
        var inputs = In(
        [
            S("X", "L", Lecture, At(0, 9, 10), null, "A"),
            S("X", "T1", Discussion, At(1, 9, 10), 24, "A"), S("X", "T2", Discussion, At(2, 9, 10), 24, "A"),
            S("X", "T3", Discussion, At(3, 9, 10), 24, "A"),
        ], Crs("X", Lecture, Discussion));
        var route = Declare(inputs, [W("A", 60)], "X T3");

        var verdict = Judge(route, inputs, SpotFor(inputs, "X T3", 0, 0, 9.5));

        var shortage = Assert.Single(verdict.Harms, h => h.Kind == HarmKind.SeatShortage);
        Assert.Equal("A", shortage.WatchId);
        Assert.Equal(["X T3"], shortage.SectionIds);
        Assert.Equal(ShortCause.Stranded, shortage.Cause);
        Assert.Equal(0, shortage.SeatsWas);
        Assert.Equal(12, shortage.SeatsNow);
        Assert.Equal(GuidanceBasis.Seats, shortage.Basis);
        Assert.Null(shortage.WithWatchIds);
        Has(verdict.Harms, HarmKind.Stranded, "A", "X T3");
        Assert.DoesNotContain(verdict.Harms, h => h.Kind == HarmKind.RegistrationRisk);
    }

    /// <summary>
    /// (b) Shared shortage. Lecture L1 (uncapped, Monday 9-10); labs P1 (Tuesday) and P2 (Wednesday), 10 seats each; A and
    /// B cover them all, 8 students each. Before: 16 students in 20 seats, alone and together nothing short. The spot
    /// moves P2 to Monday 9:30 (clashing with L1): both watches can use only P1. Alone each fits (8 &lt;= 10), together 16
    /// on 10 seats is 6 short, all of it from sharing. One harm names the group (A) and its other member (B), with the
    /// section that is short (P1).
    /// </summary>
    [Fact]
    public void TakingAwayTheOtherLab_RaisesTheSharedShortage()
    {
        var inputs = SharedLabs();
        var route = Declare(inputs, [W("A", 8), W("B", 8)], "X P2");

        var verdict = Judge(route, inputs, SpotFor(inputs, "X P2", 0, 0, 9.5));

        var shared = Assert.Single(verdict.Harms, h => h.Kind == HarmKind.SeatShortage);
        Assert.Equal("A", shared.WatchId);
        Assert.Equal(["B"], shared.WithWatchIds);
        Assert.Equal(["X P1"], shared.SectionIds);
        Assert.Equal(ShortCause.Shared, shared.Cause);
        Assert.Equal(0, shared.SeatsWas);
        Assert.Equal(6, shared.SeatsNow);
        Has(verdict.Harms, HarmKind.Stranded, "A", "X P2");
        Has(verdict.Harms, HarmKind.Stranded, "B", "X P2");
    }

    /// <summary>The timetable of (b): A and B both cover the lecture and both labs.</summary>
    private static AccessInputs SharedLabs() => In(
    [
        S("X", "L1", Lecture, At(0, 9, 10), null, "A", "B"),
        S("X", "P1", Lab, At(1, 9, 10), 10, "A", "B"), S("X", "P2", Lab, At(2, 9, 10), 10, "A", "B"),
    ], Crs("X", Lecture, Lab));

    /// <summary>
    /// (c) Narrowing. CIVL 311 has lectures 101 (Tuesday 9-10) and 102 (Tuesday 13-14) and five labs: L1 and L2 on
    /// Wednesday, L3 and L4 clashing with 101, and L5 on Wednesday afternoon. Lecture 101 reaches L1, L2 and L5 (3 of 5,
    /// more than its half share of 2.5). The spot moves L5 to Tuesday 9:30 (not 9:00: lab L3 starts then and would swap), clashing with 101 but still
    /// reachable from 102: 101 now reaches only 2 labs, below its share, a narrowing of 101. For a watch with no size that is harm
    /// (assuming even shares); for a watch counted in seats (10 students, 100 seats a section) a narrowing is not harm,
    /// only a shortage is, and there is none: the spot is Solved.
    /// </summary>
    [Fact]
    public void TheSameNarrowingSpot_IsHarmForAnUnsizedWatchAndNoneForACountedOne()
    {
        AccessInputs Civl() => In(
        [
            S("CIVL 311", "101", Lecture, At(1, 9, 10), 100, "W1"), S("CIVL 311", "102", Lecture, At(1, 13, 14), 100, "W1"),
            S("CIVL 311", "L1", Lab, At(2, 9, 11), 100, "W1"), S("CIVL 311", "L2", Lab, At(2, 13, 15), 100, "W1"),
            S("CIVL 311", "L3", Lab, At(1, 9, 11), 100, "W1"), S("CIVL 311", "L4", Lab, At(1, 8, 9.5), 100, "W1"),
            S("CIVL 311", "L5", Lab, At(2, 15, 17), 100, "W1"),
        ], Crs("CIVL 311", Lecture, Lab));
        var inputs = Civl();

        var unsized = Judge(Declare(inputs, [W("W1", null)], "CIVL 311 L5"), inputs, SpotFor(inputs, "CIVL 311 L5", 0, 1, 9.5));
        var counted = Judge(Declare(inputs, [W("W1", 10)], "CIVL 311 L5"), inputs, SpotFor(inputs, "CIVL 311 L5", 0, 1, 9.5));

        var narrowing = HasKind(unsized.Harms, HarmKind.Narrowing, "W1");
        Assert.Equal(["CIVL 311 101"], narrowing.SectionIds);
        Assert.Equal(GuidanceBasis.EvenShares, narrowing.Basis);
        Assert.NotEqual(SpotRank.Solved, unsized.Rank);
        Assert.Empty(counted.Harms);
        Assert.Equal(SpotRank.Solved, counted.Rank);
    }

    /// <summary>
    /// (d) Registration risk with no shortage. Lecture L (uncapped, Monday 9-10); tutorials T1, T2, T3 (Tuesday to
    /// Thursday), 30 seats each; A has 30 students and ticks "students choose". The part holds 90 seats, so 60 outside
    /// students share it with A. Before: demand 90 = seats 90, so nobody can be left out whatever the order. The spot
    /// moves T3 to Monday 9:30 (clash with L): A can use only T1 and T2 (60 seats), enough for A alone (30), so nothing is
    /// short. But the outside students take T3's 30 seats at most, so at least 30 of them go to T1 and T2, which A's
    /// last arrivals find full: the typical signup leaves several of A's students out, at least one more than before.
    /// </summary>
    [Fact]
    public void StrandingASectionWithNoSpareSeats_RaisesTheTypicalSignup()
    {
        var inputs = In(
        [
            S("X", "L", Lecture, At(0, 9, 10), null, "A"),
            S("X", "T1", Discussion, At(1, 9, 10), 30, "A"), S("X", "T2", Discussion, At(2, 9, 10), 30, "A"),
            S("X", "T3", Discussion, At(3, 9, 10), 30, "A"),
        ], Crs("X", Lecture, Discussion));
        var route = Declare(inputs, [W("A", 30, ticked: true)], "X T3");

        var verdict = Judge(route, inputs, SpotFor(inputs, "X T3", 0, 0, 9.5));

        var risk = Assert.Single(verdict.Harms, h => h.Kind == HarmKind.RegistrationRisk);
        Assert.Equal("A", risk.WatchId);
        Assert.Equal(GuidanceBasis.Seats, risk.Basis);
        Assert.Equal(30, risk.Cohort);
        Assert.Equal(0, risk.RiskWas!.Value, 9);
        Assert.True(risk.RiskNow >= 1, $"the typical signup leaves {risk.RiskNow} out");
        Assert.DoesNotContain(verdict.Harms, h => h.Kind == HarmKind.SeatShortage);
    }

    /// <summary>
    /// (e) A note never changes the rank. Lecture X: 101 (Tuesday) and 102 (Monday). A (ticked, no size) also takes Y1,
    /// which meets Monday with 102, so A can use only 101 and depends on it. B takes X and Z1, which also meets Monday, so
    /// B can use only 101 too: B has no other option, so no note. The spot moves Z1 to Wednesday: B can now use both
    /// lectures, so B's students could take 101's seats (they have another option), a note on A. Nothing is harmed
    /// (B only gains), so the spot stays Solved and carries the note.
    /// </summary>
    [Fact]
    public void AnExposureTheSpotCreates_IsANote_AndTheRankStaysSolved()
    {
        var inputs = In(
        [
            S("X", "101", Lecture, At(1, 9, 10), null, "A", "B"), S("X", "102", Lecture, At(0, 9, 10), null, "A", "B"),
            S("Y", "1", Lecture, At(0, 9, 10), null, "A"), S("Z", "1", Lecture, At(0, 9, 10), null, "B"),
        ], Crs("X", Lecture), Crs("Y", Lecture), Crs("Z", Lecture));
        var ticked = new AccessWatch("A", false, true);
        var route = Declare(inputs, [ticked, Watch("B")], "Z 1");

        var verdict = Judge(route, inputs, SpotFor(inputs, "Z 1", 0, 2, 9));

        Assert.Equal(SpotRank.Solved, verdict.Rank);
        Assert.Empty(verdict.Harms);
        var note = Assert.Single(verdict.NoteList);
        Assert.Equal("A", note.WatchId);
        Assert.Equal(["X 101"], note.SectionIds);
        Assert.Equal(["B"], note.ExposedToWatchIds);
    }

    /// <summary>
    /// A note a spot does not create is not carried, and a promised note that is not there, or a missing one, is a
    /// disagreement with what happened.
    /// </summary>
    [Fact]
    public void VerdictCheck_ComparesNotes()
    {
        var inputs = In(
        [
            S("X", "101", Lecture, At(1, 9, 10), null, "A", "B"), S("X", "102", Lecture, At(0, 9, 10), null, "A", "B"),
            S("Y", "1", Lecture, At(0, 9, 10), null, "A"), S("Z", "1", Lecture, At(0, 9, 10), null, "B"),
        ], Crs("X", Lecture), Crs("Y", Lecture), Crs("Z", Lecture));
        var route = Declare(inputs, [new AccessWatch("A", false, true), Watch("B")], "Z 1");
        var spot = SpotFor(inputs, "Z 1", 0, 2, 9);
        var verdict = SpotJudge.Judge(route, inputs, RouteAnalysis.Of(route, inputs).Current!, spot);
        var current = RouteAnalysis.Of(route, inputs).Current!;
        var after = spot.ApplyTo(inputs);
        var note = Assert.Single(verdict.NoteList);

        var missing = Assert.Single(VerdictCheck.Check(route, inputs, after, current, verdict with { Notes = null }, ["Z 1"]));
        var invented = Assert.Single(VerdictCheck.Check(route, inputs, after, current,
            verdict with { Notes = [note, note with { WatchId = "B" }] }, ["Z 1"]));

        Assert.Equal(DisagreementKind.NoteMissing, missing.Kind);
        Assert.True(note.SameNoteAs(missing.Note!));
        Assert.Equal(DisagreementKind.NoteNotThere, invented.Kind);
        Assert.Equal("B", invented.Note!.WatchId);
    }

    /// <summary>
    /// (f) Worse still. Lecture L (uncapped, Monday 9-10) and four tutorials T1 to T4 (Tuesday to Friday), 24 seats each;
    /// A has 80 students. Start: 96 seats, nothing short. Now: T3 was moved to Monday 9:00 and stranded, 72 usable seats,
    /// 8 short. A second spot strands T4 as well: 48 usable seats, 32 short. The spot is blamed for the step it adds: the
    /// harm says the shortage was 8 (what the timetable has now) and is 32.
    /// </summary>
    [Fact]
    public void ASecondSpotThatDeepensAShortage_IsBlamedFromWhatTheTimetableHasNow()
    {
        var start = In(
        [
            S("X", "L", Lecture, At(0, 9, 10), null, "A"),
            S("X", "T1", Discussion, At(1, 9, 10), 24, "A"), S("X", "T2", Discussion, At(2, 9, 10), 24, "A"),
            S("X", "T3", Discussion, At(3, 9, 10), 24, "A"), S("X", "T4", Discussion, At(4, 9, 10), 24, "A"),
        ], Crs("X", Lecture, Discussion));
        var route = Declare(start, [W("A", 80)], "X T3");
        var now = SpotFor(start, "X T3", 0, 0, 9).ApplyTo(start);
        var current = RouteAnalysis.Of(route, now).Current;
        Assert.NotNull(current);
        Assert.Equal(RouteProblemKind.WorseThanStart, current.Kind);

        var verdict = Judge(route, now, current, SpotFor(now, "X T4", 0, 0, 9.5));

        var shortage = Assert.Single(verdict.Harms, h => h.Kind == HarmKind.SeatShortage);
        Assert.Equal(8, shortage.SeatsWas);
        Assert.Equal(32, shortage.SeatsNow);
        Assert.Equal(ShortCause.Stranded, shortage.Cause);
        SameIds(shortage.SectionIds, "X T3", "X T4");
    }

    /// <summary>
    /// (g) The memo. Watches A1 and A2 (6 students each, ticked) share lectures X1 and X2 (10 seats each); B (ticked, 6
    /// students) takes Y1, Y2 and Z1. Work: the alone programs of A1, A2 and B and the joint program of {A1, A2} are 4
    /// solves; the signups of the two groups are 2 simulations. A move of Z1 onto Y1 changes only B's slates, so only B is
    /// solved and simulated again (5 and 3); the group {A1, A2}, which the move does not touch, is not. A state worked out
    /// again is free. The results with a memo are exactly those without one.
    /// </summary>
    [Fact]
    public void AGroupTheMoveDoesNotTouch_IsNeverSolvedOrSimulatedAgain()
    {
        var inputs = In(
        [
            S("X", "1", Lecture, At(0, 9, 10), 10, "A1", "A2"), S("X", "2", Lecture, At(1, 9, 10), 10, "A1", "A2"),
            S("Y", "1", Lecture, At(0, 9, 10), 10, "B"), S("Y", "2", Lecture, At(1, 9, 10), 10, "B"),
            S("Z", "1", Lecture, At(0, 11, 12), 10, "B"),
        ], Crs("X", Lecture), Crs("Y", Lecture), Crs("Z", Lecture));
        var watches = new[] { W("A1", 6, true), W("A2", 6, true), W("B", 6, true) };
        var memo = new SeatMemo();

        var first = SeatState.Of(inputs, watches, memo);
        Assert.Equal((4, 2), (memo.Solves, memo.Simulations));

        var moved = Moved(inputs, "Z 1", At(0, 9, 10));
        var second = SeatState.Of(moved, watches, memo);
        Assert.Equal((5, 3), (memo.Solves, memo.Simulations));

        var again = SeatState.Of(moved, watches, memo);
        Assert.Equal((5, 3), (memo.Solves, memo.Simulations));

        Assert.Equal(Flat(SeatState.Of(inputs, watches)), Flat(first));
        Assert.Equal(Flat(SeatState.Of(moved, watches)), Flat(second));
        Assert.Equal(Flat(second), Flat(again));
        Assert.NotEqual(Flat(first), Flat(second));
    }

    /// <summary>
    /// (h) A counted watch that cannot be judged. A has two lectures of X and two of Y, none clashing: 4 full slates, counted
    /// at the start. In a spot where the solver failed for it (a state made by hand) it is not counted, so no shortage
    /// can be compared, and it is listed as not checked, never taken as harmless. Its ticked box shows too: its signup
    /// has no figure. A watch with no full slate is not listed (that is already harm).
    /// </summary>
    [Fact]
    public void ACountedWatchTheSpotCannotJudge_IsListedAsNotChecked()
    {
        var inputs = In(
        [
            S("X", "1", Lecture, At(0, 9, 10), 10, "A"), S("X", "2", Lecture, At(1, 9, 10), 10, "A"),
            S("Y", "1", Lecture, At(2, 9, 10), 10, "A"), S("Y", "2", Lecture, At(3, 9, 10), 10, "A"),
        ], Crs("X", Lecture), Crs("Y", Lecture));
        var watches = new[] { W("A", 6, true) };
        var start = SeatState.Of(inputs, watches);
        var spot = new SeatState(
            new SeatFacts([new WatchSeats("A", SeatStatus.SolverFailed, 6, 0, null, [], [], null)], [], []),
            [new SignupRisk("A", SignupStatus.NotChecked, SignupBasis.None, 0, 0, 0)], []);

        Assert.True(start.IsCounted("A"));
        Assert.False(spot.IsCounted("A"));
        Assert.Equal(SeatStatus.SolverFailed, spot.SeatsOf("A")!.Status);
        Assert.Equal(["A"], SeatHarm.Unchecked(start, spot));
        Assert.Empty(SeatHarm.Since(start, spot));
        Assert.Empty(SeatHarm.New(start, start, spot));
        Assert.Empty(SeatHarm.Unchecked(start, start));

        var noSlate = new SeatState(
            new SeatFacts([new WatchSeats("A", SeatStatus.NoFullSlate, 6, 0, null, [], [], null)], [], []),
            [new SignupRisk("A", SignupStatus.NoFullSlate, SignupBasis.None, 0, 0, 0)], []);
        Assert.Empty(SeatHarm.Unchecked(start, noSlate));
    }

    /// <summary>
    /// (i) A group mate harmed through seats. A covers lecture L1, lab P1 and lab P2; B covers L1 and P1 only; both have 8
    /// students and the labs hold 10 each, so they share the lab part. Before: A can use P1 or P2, B P1: together 16 of 20
    /// seats, nothing short. The route began on P2 (only A covers it). P2 is now on Monday 9:00, clashing with L1: A can
    /// use only P1, so A and B together put 16 students in 10 seats, 6 short, all shared. B covers no moved section and is
    /// not harmed in its times, yet it is worse (a seat harm names it) and is checked. Its options are the sections whose
    /// freeing clears the shortage: freeing L1 lets A use P2 again; freeing P1 changes no seats.
    /// </summary>
    [Fact]
    public void AGroupMateHarmedThroughSeats_IsWorseAndChecked()
    {
        var start = In(
        [
            S("X", "L1", Lecture, At(0, 9, 10), null, "A", "B"),
            S("X", "P1", Lab, At(1, 9, 10), 10, "A", "B"), S("X", "P2", Lab, At(2, 9, 10), 10, "A"),
        ], Crs("X", Lecture, Lab));
        var route = Declare(start, [W("A", 8), W("B", 8)], "X P2");
        var now = Moved(start, "X P2", At(0, 9, 10));

        var analysis = RouteAnalysis.Of(route, now);

        Assert.Equal(["A"], route.StartedWith.Select(w => w.TagId));
        Assert.Equal(["A", "B"], analysis.Checked.Select(w => w.TagId));
        Assert.Equal(["A", "B"], analysis.WorseThanStart.Keys.Order(StringComparer.Ordinal));
        var harm = Assert.Single(analysis.WorseThanStart["B"]);
        Assert.Equal(HarmKind.SeatShortage, harm.Kind);
        Assert.Equal(ShortCause.Shared, harm.Cause);
        Assert.Equal("A", harm.WatchId);
        Assert.Equal(["B"], harm.WithWatchIds);
        Assert.Equal(6, harm.SeatsNow);
        Assert.Equal((new StudentsSeated(10, 16), 16), (harm.Seated, harm.SeatedWas));   // both watches' students, in P1's 10 seats
        Assert.Contains(analysis.WorseThanStart["A"], h => h.Kind == HarmKind.SeatShortage);
        var problem = analysis.WorseProblems.Single(p => p.WatchId == "B");
        // Listing the options is slow for seat harms, so the analysis must not do it: only reading them does.
        var options = Assert.IsType<DeferredList<string>>(problem.Options);
        Assert.False(options.IsWorkedOut);
        Assert.Equal(["X L1"], problem.Options);
        Assert.Equal(["X P1"], problem.SectionIds);
        Assert.Null(analysis.Current);
        Assert.False(analysis.AtFinish);
    }

    /// <summary>
    /// The students a seat harm is shown in: from the timetable now, not the route's start, when now is already worse.
    /// A has 25 students and three labs of 10: with P2 stranded 20 have a seat, with P3 stranded too 10.
    /// </summary>
    [Fact]
    public void ANewShortage_CountsStudentsFromTheTimetableNow()
    {
        var start = In(
        [
            S("X", "L1", Lecture, At(0, 9, 10), null, "A"),
            S("X", "P1", Lab, At(1, 9, 10), 10, "A"), S("X", "P2", Lab, At(2, 9, 10), 10, "A"), S("X", "P3", Lab, At(3, 9, 10), 10, "A"),
        ], Crs("X", Lecture, Lab));
        var now = Moved(start, "X P2", At(0, 9, 10));
        var spot = Moved(now, "X P3", At(0, 9, 10));
        SeatState Of(AccessInputs inputs) => SeatState.SeatsOnly(inputs, [W("A", 25)], null, null).State;

        var harm = Assert.Single(SeatHarm.New(Of(start), Of(now), Of(spot)));

        Assert.Equal((5, 15), (harm.SeatsWas, harm.SeatsNow));
        Assert.Equal((new StudentsSeated(10, 25), 20), (harm.Seated, harm.SeatedWas));
        Assert.True(harm.SameAs(harm with { Seated = null, SeatedWas = null }));   // for showing only
    }

    /// <summary>The new fields count in <c>SameAs</c>: every one, lists in order, risk figures within a tiny tolerance.</summary>
    [Fact]
    public void Harm_SameAs_ComparesTheSeatFields()
    {
        var shortage = new Harm(HarmKind.SeatShortage, "A", ["s"], Basis: GuidanceBasis.Seats, Cause: ShortCause.Shared,
            SeatsWas: 0, SeatsNow: 3, WithWatchIds: ["B", "C"]);
        var risk = new Harm(HarmKind.RegistrationRisk, "A", [], Basis: GuidanceBasis.EvenShares, RiskWas: 1.5, RiskNow: 3.0, Cohort: 100);

        Assert.True(shortage.SameAs(shortage with { }));
        Assert.True(risk.SameAs(risk with { RiskNow = 3.0 + 1e-12 }));
        Assert.False(risk.SameAs(risk with { RiskNow = 3.0 + 1e-6 }));
        Assert.False(risk.SameAs(risk with { RiskWas = null }));
        Assert.False(risk.SameAs(risk with { Cohort = 99 }));
        Assert.False(risk.SameAs(risk with { Basis = GuidanceBasis.Seats }));
        Assert.False(shortage.SameAs(shortage with { SeatsNow = 4 }));
        Assert.False(shortage.SameAs(shortage with { SeatsWas = 1 }));
        Assert.False(shortage.SameAs(shortage with { Cause = ShortCause.Bottleneck }));
        Assert.False(shortage.SameAs(shortage with { WithWatchIds = ["C", "B"] }));
        Assert.True(new Harm(HarmKind.Stranded, "A", ["s"]).SameAs(new Harm(HarmKind.Stranded, "A", ["s"], WithWatchIds: [])));
    }

    /// <summary>A verdict made before notes existed (no notes) reads as having none.</summary>
    [Fact]
    public void SpotVerdict_NoteList_IsNeverNull()
    {
        var verdict = new SpotVerdict(SpotRank.Solved, true, [], null, []);

        Assert.Null(verdict.Notes);
        Assert.Empty(verdict.NoteList);
    }
}
