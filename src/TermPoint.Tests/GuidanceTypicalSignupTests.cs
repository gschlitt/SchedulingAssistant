using System.Diagnostics;
using TermPoint.Models;
using TermPoint.Services.Access;
using TermPoint.Services.Access.Guidance;
using Xunit;
using Xunit.Abstractions;
using static TermPoint.Tests.AccessTestKit;

namespace TermPoint.Tests;

/// <summary>
/// The typical signup (<see cref="TypicalSignup"/>): the stable random numbers, ample and tight seats, Greg's inside-exposure
/// drawing, determinism, groups that do not touch, unticked watches that still take seats, the even-share cohort, the
/// harm threshold, and a timing report.
/// </summary>
public sealed class GuidanceTypicalSignupTests(ITestOutputHelper output)
{
    /// <summary>A section with a cap (null for none) and tags.</summary>
    private static Section S(string course, string code, string type, IEnumerable<SectionDaySchedule>? meetings, int? cap, params string[] tags)
    {
        var s = Sec(course, code, type, meetings, null, tags);
        s.Capacity = cap;
        return s;
    }

    private static AccessInputs In(IEnumerable<Section> sections, params Course[] courses) =>
        new(sections, courses.ToDictionary(c => c.Id), Types(), true, new Dictionary<string, IReadOnlySet<string>>(),
            seatRules: new SeatRules(0));

    /// <summary>A ticked watch, with a size or without.</summary>
    private static AccessWatch W(string tag, int? students = null, bool ticked = true) => new(tag, false, ticked, students);

    private static SignupRisk Of(IReadOnlyList<SignupRisk> risks, string watch) => risks.Single(r => r.WatchId == watch);

    /// <summary>Pins the stable random numbers: a change to these fails loudly, because every figure would change with them.</summary>
    [Fact]
    public void StableRandom_PinnedValues()
    {
        Assert.Equal(14695981039346656037UL, StableRandom.Key(""));
        Assert.Equal(620337896427418084UL, StableRandom.Key("a"));
        Assert.Equal(6078907896287741560UL, StableRandom.Key("W1#0"));
        Assert.Equal(16294208416658607535UL, StableRandom.Mix(0, 0));
        Assert.Equal(17911839290282890590UL, StableRandom.Mix(1, 2));
        Assert.Equal(13819372491320860226UL, StableRandom.Mix(2, 1));
        Assert.Equal(1959001124931901437UL, StableRandom.Mix(StableRandom.Key("W1#0"), 7));
        Assert.Equal(0.9710027535867962, StableRandom.Unit(StableRandom.Mix(1, 2)), 15);
        Assert.Equal(0.0, StableRandom.Unit(0));
        Assert.True(StableRandom.Unit(ulong.MaxValue) < 1.0);
    }

    /// <summary>Every section holds the whole cohort: nobody is left out in any signup.</summary>
    [Fact]
    public void AmpleSeats_NobodyIsLeftOut()
    {
        var inputs = In(
        [
            S("X", "1", Lecture, At(0, 9, 10), 100, "A"), S("X", "2", Lecture, At(1, 9, 10), 100, "A"),
        ], Crs("X", Lecture));

        var risk = Of(TypicalSignup.Run(inputs, [W("A", 40)]), "A");

        Assert.Equal(SignupStatus.Run, risk.Status);
        Assert.Equal(SignupBasis.Seats, risk.Basis);
        Assert.Equal(40, risk.Cohort);
        Assert.Equal(0, risk.Mean);
        Assert.Equal(0, risk.BadYear);
    }

    /// <summary>One section holding 10 for 30 students: exactly 20 are left out in every signup.</summary>
    [Fact]
    public void TooFewSeats_TheRestAreLeftOut()
    {
        var inputs = In([S("X", "1", Lecture, At(0, 9, 10), 10, "A")], Crs("X", Lecture));

        var risk = Of(TypicalSignup.Run(inputs, [W("A", 30)]), "A");

        Assert.Equal(20, risk.Mean, 9);
        Assert.Equal(20, risk.BadYear);
    }

    private static SectionDaySchedule[] SlotX => At(0, 9, 11);
    private static SectionDaySchedule[] SlotY => At(1, 9, 11);
    private static SectionDaySchedule[] SlotZ => At(2, 9, 11);

    /// <summary>
    /// Greg's drawing: one lecture, labs L1 to L4, tutorials T1 to T4; L1 to L3 fit T1 to T3 only and L4 fits T4 only
    /// (closed); with <paramref name="l1L2AlsoFitT4"/> L1 and L2 also fit T4.
    /// </summary>
    private static AccessInputs Drawing(bool l1L2AlsoFitT4)
    {
        var sections = new List<Section> { Sec("DRAW 100", "A", Lecture, At(4, 8, 9), null, ["W1"]) };
        for (int i = 1; i <= 4; i++)
        {
            var labSlot = i == 4 ? SlotY : (l1L2AlsoFitT4 && i <= 2 ? SlotZ : SlotX);
            sections.Add(Sec("DRAW 100", "L" + i, Lab, labSlot, null, ["W1"]));
            sections.Add(Sec("DRAW 100", "T" + i, Discussion, i == 4 ? SlotX : SlotY, null, ["W1"]));
        }
        return Inputs(sections, [Crs("DRAW 100", Lecture, Lab, Discussion)]);
    }

    /// <summary>With the inside exposure open, L1 and L2 students can take T4 away from L4's: some students are left out; closed, nobody.</summary>
    [Fact]
    public void GregsDrawing_OpenLeavesSomeoneOut_ClosedLeavesNobody()
    {
        var open = Of(TypicalSignup.Run(Drawing(true), [W("W1")]), "W1");
        var closed = Of(TypicalSignup.Run(Drawing(false), [W("W1")]), "W1");

        Assert.Equal(SignupBasis.EvenShares, open.Basis);
        Assert.Equal(100, open.Cohort);
        Assert.True(open.Mean > 0, "open mean " + open.Mean);
        Assert.True(open.BadYear >= open.Mean);
        Assert.Equal(0, closed.Mean);
        Assert.Equal(0, closed.BadYear);
        output.WriteLine($"open: mean {open.Mean} bad year {open.BadYear} of {open.Cohort}");
    }

    /// <summary>Two watches sharing sections, tight seats, a lab and a lecture: the same figures whatever order the data came in.</summary>
    private static (AccessInputs Inputs, AccessWatch[] Watches) Crowded(bool shuffled)
    {
        var sections = new List<Section>
        {
            S("X", "L1", Lecture, At(0, 9, 10), 12, "A", "B"), S("X", "L2", Lecture, At(1, 9, 10), 8, "A", "B"),
            S("X", "P1", Lab, At(0, 9, 10), 9, "A", "B"), S("X", "P2", Lab, At(1, 9, 10), 9, "A", "B"),
            S("X", "P3", Lab, At(2, 9, 10), 4, "B"),
        };
        if (shuffled) sections.Reverse();
        AccessWatch[] watches = [W("A", 14), W("B", 9)];
        if (shuffled) Array.Reverse(watches);
        return (In(sections, Crs("X", Lecture, Lab)), watches);
    }

    /// <summary>Two runs, and a shuffled copy of the same timetable, give identical records.</summary>
    [Fact]
    public void Determinism_SameTimetableSameRecords()
    {
        var (a, wa) = Crowded(false);
        var (b, wb) = Crowded(true);

        var first = TypicalSignup.Run(a, wa);
        var again = TypicalSignup.Run(a, wa);
        var shuffled = TypicalSignup.Run(b, wb);

        Assert.Equal(first, again);
        Assert.Equal(first, shuffled);
        Assert.Equal(["A", "B"], first.Select(r => r.WatchId).ToArray());
        Assert.Contains(first, r => r.Mean > 0);
    }

    /// <summary>Two seat groups: moving a section of one never changes the other's figures, bit for bit.</summary>
    [Fact]
    public void UntouchedGroup_IsBitForBitTheSame()
    {
        (AccessInputs, AccessWatch[]) Build(bool moved) => (In(
        [
            S("X", "L1", Lecture, At(0, 9, 10), 10, "A"), S("X", "L2", Lecture, At(1, 9, 10), 10, "A"),
            S("X", "P1", Lab, moved ? At(2, 9, 10) : At(0, 9, 10), 10, "A"), S("X", "P2", Lab, At(1, 9, 10), 10, "A"),
            S("Y", "L1", Lecture, At(3, 9, 10), 6, "B"), S("Y", "L2", Lecture, At(4, 9, 10), 6, "B"),
        ], Crs("X", Lecture, Lab), Crs("Y", Lecture)), [W("A", 18), W("B", 10)]);

        var (i1, w1) = Build(false);
        var (i2, w2) = Build(true);
        var before = TypicalSignup.Run(i1, w1);
        var after = TypicalSignup.Run(i2, w2);

        Assert.Equal(Of(before, "B"), Of(after, "B"));
        Assert.NotEqual(Of(before, "A"), Of(after, "A"));
    }

    /// <summary>Only ticked watches get a record, but an unticked watch in the group still takes seats.</summary>
    [Fact]
    public void UntickedWatch_GetsNoFigureButStillTakesSeats()
    {
        var sections = new[] { S("X", "1", Lecture, At(0, 9, 10), 12, "A", "B") };
        var inputs = In(sections, Crs("X", Lecture));

        var with = TypicalSignup.Run(inputs, [W("A", 10), W("B", 10, ticked: false)]);
        var without = TypicalSignup.Run(inputs, [W("A", 10)]);

        Assert.Equal(["A"], with.Select(r => r.WatchId).ToArray());
        Assert.Equal(0, Of(without, "A").Mean);
        Assert.True(Of(with, "A").Mean > 2, "mean " + Of(with, "A").Mean);
    }

    /// <summary>Outside students (seats the watches do not use) arrive in random order and take seats a watch needed.</summary>
    [Fact]
    public void OutsideStudents_TakeSeatsToo()
    {
        // 20 seats, a watch of 10: 10 outside students. Everyone fits in total, so nobody is left out even so.
        var fits = In([S("X", "1", Lecture, At(0, 9, 10), 20, "A"), S("X", "2", Lecture, At(1, 9, 10), 20, "A")], Crs("X", Lecture));
        Assert.Equal(0, Of(TypicalSignup.Run(fits, [W("A", 10)]), "A").Mean);

        // X1 (cap 10) is the watch's only candidate; X2 (cap 10, untagged) is not. The part has 10 outside students
        // (20 seats less the watch's 10), who may take X1 seats before the watch's students arrive.
        var tight = In([S("X", "1", Lecture, At(0, 9, 10), 10, "A"), S("X", "2", Lecture, At(1, 9, 10), 10)], Crs("X", Lecture));
        Assert.True(Of(TypicalSignup.Run(tight, [W("A", 10)]), "A").Mean > 0);
    }

    /// <summary>Not-run statuses: no full slate, too many weeks, no figure for a watch not ticked.</summary>
    [Fact]
    public void NotRun_StatusesAreRecorded()
    {
        var clash = In(
        [
            S("X", "L1", Lecture, At(0, 9, 10), 10, "A"), S("X", "P1", Lab, At(0, 9, 10), 10, "A"),
        ], Crs("X", Lecture, Lab));
        var risk = Of(TypicalSignup.Run(clash, [W("A", 5)]), "A");
        Assert.Equal(SignupStatus.NoFullSlate, risk.Status);
        Assert.Equal(SignupBasis.None, risk.Basis);

        var unsizedClash = Of(TypicalSignup.Run(clash, [W("A")]), "A");
        Assert.Equal(SignupStatus.NoFullSlate, unsizedClash.Status);

        var many = In(
        [
            S("X", "L1", Lecture, At(0, 9, 10), 10, "A"), S("X", "L2", Lecture, At(1, 9, 10), 10, "A"),
            S("X", "P1", Lab, At(2, 9, 10), 10, "A"), S("X", "P2", Lab, At(3, 9, 10), 10, "A"),
        ], Crs("X", Lecture, Lab));
        var model = SeatModel.Build(many, [W("A", 5)]);
        var tooMany = Of(TypicalSignup.Run(many, [W("A", 5)], model, TypicalSignup.Runs, maxSlates: 3), "A");
        Assert.Equal(SignupStatus.TooManyWeeks, tooMany.Status);
    }

    /// <summary>The even-share cohort: the smallest multiple of the lcm that is at least 100, and 2000 over 2000.</summary>
    [Theory]
    [InlineData(new[] { 1, 4, 4 }, 100)]
    [InlineData(new[] { 3 }, 102)]
    [InlineData(new[] { 7, 6 }, 126)]
    [InlineData(new[] { 100 }, 100)]
    [InlineData(new[] { 150, 100 }, 300)]
    [InlineData(new[] { 8, 9, 25 }, 1800)]
    [InlineData(new[] { 16, 9, 25 }, 2000)]
    [InlineData(new[] { 1 }, 100)]
    public void EvenCohort_Sizes(int[] usable, int expected) => Assert.Equal(expected, TypicalSignup.EvenCohort(usable));

    /// <summary>The seat spread: even shares, the remainder one seat each to the first sections.</summary>
    [Fact]
    public void Spread_RemainderGoesToTheFirstSections()
    {
        Assert.Equal([4, 3, 3], TypicalSignup.Spread(10, 3));
        Assert.Equal([25, 25, 25, 25], TypicalSignup.Spread(100, 4));
        var big = TypicalSignup.Spread(2000, 7);
        Assert.Equal(2000, big.Sum());
        Assert.Equal([286, 286, 286, 286, 286, 285, 285], big);
    }

    /// <summary>The cohort of a made-up signup comes from the watch's usable sections.</summary>
    [Fact]
    public void EvenShares_CohortIsFromTheUsableSections()
    {
        var risk = Of(TypicalSignup.Run(Drawing(true), [W("W1")]), "W1");
        Assert.Equal(100, risk.Cohort);
        Assert.Equal(SignupStatus.Run, risk.Status);
    }

    /// <summary>One more student is worse with seats; one more in a hundred is worse with even shares; no figure is never worse.</summary>
    [Fact]
    public void IsWorse_Thresholds()
    {
        SignupRisk Seats(double mean) => new("A", SignupStatus.Run, SignupBasis.Seats, 40, mean, 0);
        SignupRisk Shares(double mean, int cohort) => new("A", SignupStatus.Run, SignupBasis.EvenShares, cohort, mean, 0);

        Assert.True(TypicalSignup.IsWorse(Seats(2.0), Seats(3.0)));
        Assert.False(TypicalSignup.IsWorse(Seats(2.0), Seats(2.9)));
        Assert.False(TypicalSignup.IsWorse(Seats(2.0), Seats(1.0)));

        Assert.True(TypicalSignup.IsWorse(Shares(1, 100), Shares(2, 100)));
        Assert.False(TypicalSignup.IsWorse(Shares(1, 100), Shares(1.9, 100)));
        // A bigger cohort after the move: compared as shares (3 of 300 is 1%, up from 0).
        Assert.True(TypicalSignup.IsWorse(Shares(0, 100), Shares(3, 300)));
        Assert.False(TypicalSignup.IsWorse(Shares(0, 100), Shares(2, 300)));
        // Different basis compares shares.
        Assert.True(TypicalSignup.IsWorse(Shares(0, 100), Seats(1)));

        var none = new SignupRisk("A", SignupStatus.NoFullSlate, SignupBasis.None, 0, 0, 0);
        Assert.False(TypicalSignup.IsWorse(Seats(0), none));
        Assert.False(TypicalSignup.IsWorse(none, Seats(5)));
    }

    /// <summary>Reports the time for a group of six watches with about 300 slates each over 500 runs. Asserts nothing about it.</summary>
    [Fact]
    public void Timing_SixWatchesThreeHundredSlates()
    {
        var tags = new[] { "A", "B", "C", "D", "E", "F" };
        var sections = new List<Section>();
        for (int i = 0; i < 15; i++) sections.Add(S("X", "P" + i.ToString("00"), Lab, At(i / 5, 8 + i % 5, 9 + i % 5), 14, tags));
        for (int i = 0; i < 20; i++) sections.Add(S("X", "T" + i.ToString("00"), Discussion, At(3 + i / 10, 8 + i % 10, 9 + i % 10), 11, tags));
        var inputs = In(sections, Crs("X", Lab, Discussion));
        var watches = tags.Select(t => W(t, 40)).ToList();

        var sw = Stopwatch.StartNew();
        var risks = TypicalSignup.Run(inputs, watches);
        sw.Stop();

        output.WriteLine($"6 watches x 300 slates x 500 runs: {sw.ElapsedMilliseconds} ms");
        foreach (var r in risks) output.WriteLine($"{r.WatchId}: mean {r.Mean} bad year {r.BadYear} of {r.Cohort}");
        Assert.Equal(6, risks.Count);
    }
}
