using TermPoint.Models;
using TermPoint.Services.Access;
using TermPoint.Services.Access.Guidance;
using Xunit;
using static TermPoint.Tests.AccessTestKit;
using static TermPoint.Tests.GuidanceKit;

namespace TermPoint.Tests;

/// <summary>
/// <see cref="SpotVerdict.Improved"/>: whether the verdict's timetable is better than now for access, apart from its
/// rank. Every verdict is also checked from scratch (<see cref="GuidanceKit.Judge(RouteStart, AccessInputs, Spot)"/>
/// runs <see cref="VerdictCheck"/>, which works Improved out again). Days: 0 = Monday ... 4 = Friday.
/// </summary>
public sealed class GuidanceImprovedTests
{
    private static readonly AccessWatch A = Watch("A");

    /// <summary>A section tagged with the given tags.</summary>
    private static Section S(string course, string code, string type, IEnumerable<SectionDaySchedule> meetings, int? cap, params string[] tags)
    {
        var s = Sec(course, code, type, meetings, null, tags);
        s.Capacity = cap;
        return s;
    }

    /// <summary>Inputs with no overage and the given courses.</summary>
    private static AccessInputs In(IEnumerable<Section> sections, params Course[] courses) =>
        new(sections, courses.ToDictionary(c => c.Id), Types(), true, new Dictionary<string, IReadOnlySet<string>>(),
            seatRules: new SeatRules(0));

    /// <summary>
    /// The tutorial timetable of watch A: lecture L (Monday 9:30-10:30) and tutorials T1 (Tuesday 9-10), T2 (Wednesday
    /// 9-10) and T3 (Monday 9-10). T3 overlaps L, and L is the only lecture, so T3 is in no full slate: stranded now.
    /// </summary>
    private static AccessInputs Tutorials(int? cap = null) => In(
    [
        S("X", "L", Lecture, At(0, 9.5, 10.5), null, "A"),
        S("X", "T1", Discussion, At(1, 9, 10), cap, "A"), S("X", "T2", Discussion, At(2, 9, 10), cap, "A"),
        S("X", "T3", Discussion, At(0, 9, 10), cap, "A"),
    ], Crs("X", Lecture, Discussion));

    /// <summary>
    /// (a) Q is the only section of watch B, alone on Monday 9-10, and overlaps nothing. "I need to move this" and
    /// Q goes to Wednesday 14-15: the watch is checked, fully slated before and after, nothing stranded or narrowed,
    /// so the move fixes the declared problem and harms nothing (Solved), but access is exactly the same: not improved.
    /// </summary>
    [Fact]
    public void ADeclaredMove_ThatChangesNothingForAccess_IsSolvedButNotImproved()
    {
        var inputs = In([S("Q", "1", Lecture, At(0, 9, 10), null, "B")], Crs("Q", Lecture));
        var route = Declare(inputs, [Watch("B")], "Q 1");

        var verdict = Judge(route, inputs, SpotFor(inputs, "Q 1", 0, 2, 14));

        Assert.Equal(SpotRank.Solved, verdict.Rank);
        Assert.False(verdict.Improved);
    }

    /// <summary>
    /// (a, second half) A section in no watch at all is NotChecked (no judged watch covers it), and certainly not improved.
    /// </summary>
    [Fact]
    public void ADeclaredMove_OfASectionInNoWatch_IsNotImproved()
    {
        var inputs = In([S("Q", "1", Lecture, At(0, 9, 10), null)], Crs("Q", Lecture));
        var route = Declare(inputs, [A], "Q 1");

        var verdict = Judge(route, inputs, SpotFor(inputs, "Q 1", 0, 2, 14));

        Assert.Equal(SpotRank.NotChecked, verdict.Rank);
        Assert.False(verdict.Improved);
    }

    /// <summary>
    /// (b) The tutorial timetable, "I need to move this" on L. L to Thursday 14:00 no longer overlaps T3: before, T3 is
    /// stranded; after, nothing is. The spot has no stranded section that the timetable now has not, while now has T3
    /// stranded that the spot has not: access is better. Nothing new is stranded (T1 Tuesday, T2 Wednesday are free), so
    /// the rank is Solved.
    /// </summary>
    [Fact]
    public void ADeclaredMove_ThatUnstrandsASection_IsImproved()
    {
        var inputs = Tutorials();
        var route = Declare(inputs, [A], "X L");

        var verdict = Judge(route, inputs, SpotFor(inputs, "X L", 0, 3, 14));

        Assert.Equal(SpotRank.Solved, verdict.Rank);
        Assert.True(verdict.Improved);
    }

    /// <summary>
    /// (c) The same timetable, the route started from the watch's problem "T3 is stranded". T3 to Friday 14:00 is clear of
    /// L, so T3 is in a full slate: it fixes the problem, harms nothing (Solved) and access is better.
    /// </summary>
    [Fact]
    public void AStrandedProblem_SolvedBySolvingIt_IsImproved()
    {
        var inputs = Tutorials();
        var problem = Assert.Single(WatchProblems.Of(inputs, A),
            p => p.Kind == RouteProblemKind.Stranded && p.SectionIds.SequenceEqual(new[] { "X T3" }));
        var route = FromProblem(inputs, [A], problem);

        var verdict = Judge(route, inputs, problem, SpotFor(inputs, "X T3", 0, 4, 14));

        Assert.Equal(SpotRank.Solved, verdict.Rank);
        Assert.True(verdict.Fixes);
        Assert.True(verdict.Improved);
    }

    /// <summary>
    /// (d) The tutorial timetable, "I need to move this" on L. L to Tuesday 9:30 frees T3 but now overlaps T1 (Tuesday
    /// 9-10): T3 is no longer stranded (better) and T1 is (new harm against the start, where only T3 was). The
    /// declared problem is fixed (L left Monday 9:30), so the rank is not Worse (a declared spot always fixes): it
    /// fixes with a new problem, or one more move (T1 can go elsewhere) when that puts it right. Improved is true all the same.
    /// </summary>
    [Fact]
    public void AMove_ThatUnstrandsOneSectionAndStrandsAnother_IsImprovedAndHarms()
    {
        var inputs = Tutorials();
        var route = Declare(inputs, [A], "X L");

        var verdict = Judge(route, inputs, SpotFor(inputs, "X L", 0, 1, 9.5));

        Assert.True(verdict.Fixes);
        Has(verdict.Harms, HarmKind.Stranded, "A", "X T1");
        Assert.True(verdict.Rank is SpotRank.FixesWithNewProblems or SpotRank.OneMoreMove, verdict.Rank.ToString());
        Assert.True(verdict.Improved);
    }

    /// <summary>
    /// (e) Watch A has 60 students; L is uncapped, T1, T2, T3 hold 24 each; T3 overlaps L (stranded), so only T1 + T2 = 48
    /// seats are usable: 12 short now. "I need to move this" on T3, to Thursday 9-10, clear of L: all 72 seats usable,
    /// no shortage. The shortage falls by 12 whole seats: improved (here the stranded section also shows it in the facts;
    /// the seat comparison alone says it too, checked directly).
    /// </summary>
    [Fact]
    public void ASizedWatch_WhoseShortageFalls_IsImproved()
    {
        var inputs = Tutorials(cap: 24);
        var watch = new AccessWatch("A", false, false, 60);
        var route = Declare(inputs, [watch], "X T3");
        var spot = SpotFor(inputs, "X T3", 0, 3, 9);

        var verdict = Judge(route, inputs, spot);

        Assert.True(verdict.Improved);
        var seatsNow = SeatState.Of(inputs, [watch]);
        var seatsThere = SeatState.Of(spot.ApplyTo(inputs), [watch]);
        Assert.True(Improvement.InSeats(seatsThere, seatsNow));
        Assert.False(Improvement.InSeats(seatsNow, seatsThere));
    }

    /// <summary>
    /// The other way round: moving T3 from a clear Thursday onto L's time strands it, which is worse, not an improvement.
    /// Start: T3 on Thursday 9-10, clear; after: Monday 9:30, overlapping L: stranded, so not improved.
    /// </summary>
    [Fact]
    public void AMove_ThatOnlyHarms_IsNotImproved()
    {
        var inputs = In(
        [
            S("X", "L", Lecture, At(0, 9.5, 10.5), null, "A"),
            S("X", "T1", Discussion, At(1, 9, 10), null, "A"), S("X", "T2", Discussion, At(2, 9, 10), null, "A"),
            S("X", "T3", Discussion, At(3, 9, 10), null, "A"),
        ], Crs("X", Lecture, Discussion));
        var route = Declare(inputs, [A], "X T3");

        var verdict = Judge(route, inputs, SpotFor(inputs, "X T3", 0, 0, 9));

        Has(verdict.Harms, HarmKind.Stranded, "A", "X T3");
        Assert.False(verdict.Improved);
    }
}
