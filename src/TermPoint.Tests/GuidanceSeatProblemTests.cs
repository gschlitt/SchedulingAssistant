using TermPoint.Models;
using TermPoint.Services.Access;
using TermPoint.Services.Access.Guidance;
using Xunit;
using static TermPoint.Tests.AccessTestKit;
using static TermPoint.Tests.GuidanceKit;

namespace TermPoint.Tests;

/// <summary>
/// Seat shortage as a problem a route can start from (<see cref="RouteProblemKind.SeatShortage"/>,
/// <see cref="WatchProblems.Of(AccessInputs, AccessWatch, SeatState, IReadOnlyList{AccessWatch}?)"/>,
/// <see cref="WatchProblems.IsFixed"/>, <see cref="SpotCache.Fixes"/>). Each case has a timetable small enough to work
/// out by hand (the working is in its comment); every spot is also checked from scratch by <c>GuidanceKit.Judge</c>.
/// </summary>
public sealed class GuidanceSeatProblemTests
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

    /// <summary>A watch with a number of students (null for none).</summary>
    private static AccessWatch W(string tag, int? students) => new(tag, false, false, students);

    /// <summary>The problems of a watch with seats worked out over the given watches.</summary>
    private static IReadOnlyList<RouteProblem> Problems(AccessInputs inputs, AccessWatch watch, params AccessWatch[] all) =>
        WatchProblems.Of(inputs, watch, SeatState.Of(inputs, all), all);

    /// <summary>
    /// (a) A stranded-cause shortage. Lecture L (uncapped, Monday 9-10); tutorials T1 (Tuesday), T2 (Wednesday) and T3
    /// (Monday 9:30, clashing with L), 24 seats each; A has 60 students. The part holds 72 seats, so the course is not
    /// too small, but T3 is in no full slate: only T1 + T2 = 48 seats are usable, 12 short, cause Stranded, stranded
    /// section T3. The Stranded problem for T3 has options L and T3 (freeing either lets T3 into a slate). The seat
    /// problem names T3 with those options and there is no Narrowed problem. A route from it: T3 to Thursday 9:00 clashes
    /// with nothing, so 72 seats are usable and the spot is Solved; the drop fixes the problem, a move of T1 does not.
    /// </summary>
    [Fact]
    public void StrandedCause_ListsTheStrandedSectionAndItsBlockers_AndAnUnstrandingSpotSolvesIt()
    {
        var inputs = In(
        [
            S("X", "L", Lecture, At(0, 9, 10), null, "A"),
            S("X", "T1", Discussion, At(1, 9, 10), 24, "A"), S("X", "T2", Discussion, At(2, 9, 10), 24, "A"),
            S("X", "T3", Discussion, At(0, 9.5, 10.5), 24, "A"),
        ], Crs("X", Lecture, Discussion));
        var a = W("A", 60);

        var problems = Problems(inputs, a, a);

        var shortage = Assert.Single(problems, p => p.Kind == RouteProblemKind.SeatShortage);
        var stranded = Assert.Single(problems, p => p.Kind == RouteProblemKind.Stranded);
        Assert.Equal("A", shortage.WatchId);
        Assert.Equal(ShortCause.Stranded, shortage.Cause);
        Assert.Equal(["X T3"], shortage.SectionIds);
        SameIds(shortage.Options, "X L", "X T3");
        Assert.Equal(stranded.Options, shortage.Options);
        Assert.Null(shortage.WithWatchIds);
        Assert.DoesNotContain(problems, p => p.Kind == RouteProblemKind.Narrowed);
        Assert.Equal(problems.Count - 1, problems.ToList().IndexOf(shortage));

        var route = FromProblem(inputs, [a], shortage);
        Assert.False(WatchProblems.IsFixed(shortage, route, inputs));
        var spot = SpotFor(inputs, "X T3", 0, 3, 9);
        var verdict = Judge(route, inputs, spot);
        Assert.Equal(SpotRank.Solved, verdict.Rank);
        Assert.True(WatchProblems.IsFixed(shortage, route, spot.ApplyTo(inputs)));
        Assert.False(WatchProblems.IsFixed(shortage, route, SpotFor(inputs, "X T1", 0, 3, 9).ApplyTo(inputs)));
    }

    /// <summary>
    /// The timetable of (b) and (f). Lecture 101 (Tuesday 9-10, 10 seats) and 102 (Tuesday 13-14, 5 seats); labs La
    /// (Wednesday 9-11, 5 seats), Lb (Tuesday 9-11, 4 seats) and Lc (Tuesday 8-9:30, 4 seats). Lb and Lc clash with 101
    /// only, so 101 reaches one lab of three (La), 102 reaches all three.
    /// </summary>
    private static AccessInputs Bottleneck() => In(
    [
        S("C", "101", Lecture, At(1, 9, 10), 10, "W1"), S("C", "102", Lecture, At(1, 13, 14), 5, "W1"),
        S("C", "La", Lab, At(2, 9, 11), 5, "W1"), S("C", "Lb", Lab, At(1, 9, 11), 4, "W1"),
        S("C", "Lc", Lab, At(1, 8, 9.5), 4, "W1"),
    ], Crs("C", Lecture, Lab));

    /// <summary>
    /// (b) A bottleneck-cause shortage for a watch counted in seats. 12 students. Lectures hold 15 and labs 13 (every
    /// section is in some slate), so no part is too small and none is stranded. But 101's students must take La (5 seats)
    /// and 102 holds 5, so at most 5 + 5 = 10 students are seated: 2 short, cause Bottleneck. The timetable also has a
    /// narrowing (101 reaches 1 of 3 labs, below its even share of 1.5): for a counted watch it is no problem of its
    /// own but the "why": the seat problem names 101 and its options are those of the narrowing's problem (an unsized
    /// watch's Narrowed problem), which include 101 and the out-of-reach labs Lb and Lc.
    /// </summary>
    [Fact]
    public void BottleneckCause_ReplacesTheNarrowedProblem_AndTakesItsOptions()
    {
        var inputs = Bottleneck();
        var counted = W("W1", 12);

        var problems = Problems(inputs, counted, counted);
        var narrowed = Assert.Single(WatchProblems.Of(inputs, W("W1", null)), p => p.Kind == RouteProblemKind.Narrowed);

        Assert.DoesNotContain(problems, p => p.Kind == RouteProblemKind.Narrowed);
        var shortage = Assert.Single(problems, p => p.Kind == RouteProblemKind.SeatShortage);
        Assert.Equal(ShortCause.Bottleneck, shortage.Cause);
        Assert.Equal(["C 101"], shortage.SectionIds);
        Assert.Equal(narrowed.SectionIds, shortage.SectionIds);
        Assert.Equal(narrowed.Options, shortage.Options);
        foreach (var id in new[] { "C 101", "C Lb", "C Lc" }) Assert.Contains(id, shortage.Options);
    }

    /// <summary>
    /// (b2) A seat bottleneck with no narrowing. Lectures L1 (Monday 9, 100 seats) and L2 (Tuesday 9, 10 seats); labs X1
    /// (Tuesday 9, 10 seats) and X2 (Monday 9, 100 seats); W has 100 students. Each lecture reaches exactly one lab
    /// (L1 with X1, L2 with X2), which is its even share, so there is no narrowing. Each part holds 110 and every
    /// section is in a slate, so the cause is Bottleneck: each slate passes a 10-seat section, 20 seated, 80 short. The
    /// best seating is not unique (the 80 extra seats can go on X1, on L2 or both), so the problem names the short
    /// sections of one best seating and offers every timed section of their parts. Whichever part that is, a move in
    /// it to Wednesday 9:00 (L1 then meets X2, or X2 then meets L1) seats everyone: that spot is Solved and fixes it.
    /// </summary>
    [Fact]
    public void BottleneckCause_WithNoNarrowing_NamesTheShortSectionsAndOffersTheirParts()
    {
        var inputs = In(
        [
            S("Y", "L1", Lecture, At(0, 9, 10), 100, "W"), S("Y", "L2", Lecture, At(1, 9, 10), 10, "W"),
            S("Y", "X1", Lab, At(1, 9, 10), 10, "W"), S("Y", "X2", Lab, At(0, 9, 10), 100, "W"),
        ], Crs("Y", Lecture, Lab));
        var w = W("W", 100);

        Assert.DoesNotContain(WatchProblems.Of(inputs, W("W", null)), p => p.Kind == RouteProblemKind.Narrowed);
        Assert.Equal(80, SeatFacts.Whole(SeatState.Of(inputs, [w]).SeatsOf("W")!.AloneShort));
        var shortage = Assert.Single(Problems(inputs, w, w), p => p.Kind == RouteProblemKind.SeatShortage);
        Assert.Equal(ShortCause.Bottleneck, shortage.Cause);
        Assert.NotEmpty(shortage.SectionIds);
        Assert.All(shortage.SectionIds, id => Assert.Contains(id, new[] { "Y L2", "Y X1" }));
        Assert.All(shortage.SectionIds, id => Assert.Contains(id, shortage.Options));

        var route = FromProblem(inputs, [w], shortage);
        var fixes = shortage.Options.Where(id => id is "Y L1" or "Y X2").ToList();
        Assert.NotEmpty(fixes);
        foreach (var id in fixes)
        {
            var spot = SpotFor(inputs, id, 0, 2, 9);
            Assert.Equal(SpotRank.Solved, Judge(route, inputs, spot).Rank);
            Assert.True(WatchProblems.IsFixed(shortage, route, spot.ApplyTo(inputs)));
        }
    }

    /// <summary>
    /// (c) The course is smaller than the watch. Lecture L (uncapped); tutorials T1 and T2, 10 seats each; A has 30
    /// students: the tutorial part holds 20 whatever is moved, so the cause is CourseSmaller, the sections are the two
    /// tutorials, and there are no options (no move adds seats). Nothing fixes it.
    /// </summary>
    [Fact]
    public void CourseSmaller_NamesTheCandidatesAndHasNoOptions()
    {
        var inputs = In(
        [
            S("X", "L", Lecture, At(0, 9, 10), null, "A"),
            S("X", "T1", Discussion, At(1, 9, 10), 10, "A"), S("X", "T2", Discussion, At(2, 9, 10), 10, "A"),
        ], Crs("X", Lecture, Discussion));
        var a = W("A", 30);

        var problems = Problems(inputs, a, a);

        var shortage = Assert.Single(problems);
        Assert.Equal(RouteProblemKind.SeatShortage, shortage.Kind);
        Assert.Equal(ShortCause.CourseSmaller, shortage.Cause);
        SameIds(shortage.SectionIds, "X T1", "X T2");
        Assert.Empty(shortage.Options);
        var route = FromProblem(inputs, [a], shortage);
        Assert.False(WatchProblems.IsFixed(shortage, route, SpotFor(inputs, "X T1", 0, 3, 9).ApplyTo(inputs)));
    }

    /// <summary>
    /// The timetable of (d) and (e). Lecture L1 (Monday 9-10, uncapped); labs P1 (Tuesday), 10 seats, and P2 (Monday 9:30,
    /// clashing with L1), 10 seats. A covers L1, P1 and (when <paramref name="aTakesP2"/>) P2; B covers L1, P1 and (when
    /// not) P2. Each has 8 students.
    /// </summary>
    private static AccessInputs SharedLabs(bool aTakesP2) => In(
    [
        S("X", "L1", Lecture, At(0, 9, 10), null, "A", "B"),
        S("X", "P1", Lab, At(1, 9, 10), 10, "A", "B"),
        S("X", "P2", Lab, At(0, 9.5, 10.5), 10, aTakesP2 ? "A" : "B"),
    ], Crs("X", Lecture, Lab));

    /// <summary>
    /// (d) A shared shortage. A covers L1, P1, P2; B covers L1, P1; 8 students each. P2 clashes with L1, so both can use
    /// only P1: alone each fits (8 of 10), together 16 on 10 seats is 6 short, all from sharing, on section P1. Both
    /// members list it (A's names B and B's names A). Options: the short section P1, then A's stranded alternative P2 (in
    /// the same part, in none of A's slates); B has none stranded. A move of P2 to Wednesday lets A use it, which fixes
    /// the shortage for both.
    /// </summary>
    [Fact]
    public void SharedCause_IsOnEveryMembersList_AndUnstrandingAnAlternativeFixesIt()
    {
        var inputs = SharedLabs(aTakesP2: true);
        var a = W("A", 8);
        var b = W("B", 8);

        var forA = Assert.Single(Problems(inputs, a, a, b), p => p.Kind == RouteProblemKind.SeatShortage);
        var forB = Assert.Single(Problems(inputs, b, a, b), p => p.Kind == RouteProblemKind.SeatShortage);

        Assert.Equal((ShortCause.Shared, "A"), (forA.Cause, forA.WatchId));
        Assert.Equal(["B"], forA.WithWatchIds);
        Assert.Equal((ShortCause.Shared, "B"), (forB.Cause, forB.WatchId));
        Assert.Equal(["A"], forB.WithWatchIds);
        Assert.Equal(["X P1"], forA.SectionIds);
        Assert.Equal(["X P1", "X P2"], forA.Options);
        Assert.Equal(forA.Options, forB.Options);

        var route = FromProblem(inputs, [a, b], forB);
        Assert.Equal(["A", "B"], route.StartedWith.Select(w => w.TagId));
        Assert.False(WatchProblems.IsFixed(forB, route, inputs));
        var spot = SpotFor(inputs, "X P2", 0, 2, 9);
        Assert.Equal(SpotRank.Solved, Judge(route, inputs, spot).Rank);
        Assert.True(WatchProblems.IsFixed(forB, route, spot.ApplyTo(inputs)));
        Assert.False(WatchProblems.IsFixed(forB, route, SpotFor(inputs, "X P1", 0, 3, 9).ApplyTo(inputs)));
    }

    /// <summary>Two watches of 8 students with one lab of 10 seats: no move adds seats, and the labs are named (Greg, 2026-12-29).</summary>
    [Fact]
    public void ACourseTooSmallForItsWatchesTogether_OffersNoMove()
    {
        var inputs = In([S("X", "L1", Lecture, At(0, 9, 10), null, "A", "B"), S("X", "P1", Lab, At(1, 9, 10), 10, "A", "B")], Crs("X", Lecture, Lab));
        AccessWatch[] both = [W("A", 8), W("B", 8)];
        var problem = SeatRemedies.CheckAllMoves(inputs, Shortage(inputs, both), both);

        Assert.Equal(SeatRemedy.NoMove, problem.Remedy);
        Assert.Empty(problem.Options);
        Assert.Equal(["X P1"], problem.SmallPartIds);
        Assert.Same(problem, SeatRemedies.CheckSingleMoves(inputs, problem, both));
    }

    /// <summary>
    /// The timetable of (d): moving the full lab P1 seats nobody more, moving P2 does. With only P1 listed, the other
    /// sections are tried too, and the lecture P2 clashes with helps as well.
    /// </summary>
    [Fact]
    public void OnlyMovesThatSeatMoreStudentsStayOptions()
    {
        var inputs = SharedLabs(aTakesP2: true);
        AccessWatch[] both = [W("A", 8), W("B", 8)];
        var problem = Shortage(inputs, both);
        Assert.Same(problem, SeatRemedies.CheckAllMoves(inputs, problem, both));

        var eased = SeatRemedies.CheckSingleMoves(inputs, problem, both);
        Assert.Equal(SeatRemedy.SomeMoves, eased.Remedy);
        Assert.Equal(["X P2"], eased.Options);
        Assert.Equal(["X L1", "X P2"], SeatRemedies.CheckSingleMoves(inputs, problem with { Options = ["X P1"] }, both).Options.Order());

        using var stopped = new CancellationTokenSource();
        stopped.Cancel();
        Assert.Same(problem, SeatRemedies.CheckSingleMoves(inputs, problem, both, stopped.Token));
    }

    /// <summary>
    /// Two courses each have a second lab lost to a clash with that course's only lecture. All 16 students need both second labs, so one
    /// move seats nobody more and two seat everyone.
    /// </summary>
    [Fact]
    public void WhenItTakesTwoMoves_NoSingleMoveIsOffered()
    {
        var inputs = In(
        [
            S("X", "L1", Lecture, At(0, 9, 10), null, "A", "B"), S("X", "P1", Lab, At(1, 9, 10), 10, "A", "B"), S("X", "P2", Lab, At(0, 9.5, 10.5), 10, "A", "B"),
            S("Y", "L1", Lecture, At(2, 9, 10), null, "A", "B"), S("Y", "P1", Lab, At(3, 9, 10), 10, "A", "B"), S("Y", "P2", Lab, At(2, 9.5, 10.5), 10, "A", "B"),
        ], Crs("X", Lecture, Lab), Crs("Y", Lecture, Lab));
        AccessWatch[] both = [W("A", 8), W("B", 8)];
        var problem = Shortage(inputs, both);
        Assert.Same(problem, SeatRemedies.CheckAllMoves(inputs, problem, both));

        var tried = SeatRemedies.CheckSingleMoves(inputs, problem, both);
        Assert.Equal(SeatRemedy.NoSingleMove, tried.Remedy);
        Assert.Empty(tried.Options);
    }

    /// <summary>The seat shortage on the first watch's list.</summary>
    private static RouteProblem Shortage(AccessInputs inputs, AccessWatch[] watches) =>
        Assert.Single(Problems(inputs, watches[0], watches), p => p.Kind == RouteProblemKind.SeatShortage);

    /// <summary>
    /// (e) A cache trap. As (d) but only B covers P2 (stranded for B alone); the problem is A's shared shortage. P2 is
    /// not covered by A, so a cache keyed by A's watch alone would take a move of P2 for a move nothing of A's covers
    /// and answer "as now" (not fixed). Moving P2 to Wednesday lets B use it, so 8 + 8 students fit in 20 seats: fixed,
    /// as the check from scratch says. A move of P1 (both cover it) is asked first, to put an entry in the cache.
    /// </summary>
    [Fact]
    public void ASharedProblem_IsKeyedByEveryWatch_SoAMoveOfTheOtherMembersSectionIsNotAnsweredFromTheWrongEntry()
    {
        var inputs = SharedLabs(aTakesP2: false);
        var a = W("A", 8);
        var b = W("B", 8);
        var problem = Assert.Single(Problems(inputs, a, a, b), p => p.Kind == RouteProblemKind.SeatShortage);
        Assert.Equal(ShortCause.Shared, problem.Cause);
        var route = FromProblem(inputs, [a, b], problem);
        var cache = new SpotCache(route, inputs, problem);

        var other = cache.State([("X P1", At(3, 9, 10).ToList())]);
        var p2 = cache.State([("X P2", At(2, 9, 10).ToList())]);

        Assert.False(cache.Fixes(other));
        bool scratch = WatchProblems.IsFixed(problem, route, p2.Inputs);
        Assert.True(scratch);
        Assert.Equal(scratch, cache.Fixes(p2));
        Assert.False(cache.Fixes(cache.State([("X P1", At(3, 9, 10).ToList())])));
    }

    /// <summary>
    /// (f) An unsized watch is as before. The timetable of (b) with no size on the watch: the problems are exactly those
    /// of <c>WatchProblems.Of(inputs, watch)</c>, with the Narrowed problem and no seat problem.
    /// </summary>
    [Fact]
    public void AnUnsizedWatch_HasExactlyTheProblemsItHadBefore()
    {
        var inputs = Bottleneck();
        var unsized = W("W1", null);

        var withSeats = Problems(inputs, unsized, unsized);
        var before = WatchProblems.Of(inputs, unsized);

        Assert.Contains(before, p => p.Kind == RouteProblemKind.Narrowed);
        Assert.DoesNotContain(withSeats, p => p.Kind == RouteProblemKind.SeatShortage);
        Assert.Equal(
            before.Select(p => (p.Kind, string.Join(",", p.SectionIds), string.Join(",", p.Options))),
            withSeats.Select(p => (p.Kind, string.Join(",", p.SectionIds), string.Join(",", p.Options))));
    }
}
