using TermPoint.Models;
using TermPoint.Services.Access;
using TermPoint.Services.Access.Guidance;
using Xunit;
using Xunit.Abstractions;
using static TermPoint.Tests.AccessTestKit;

namespace TermPoint.Tests;

/// <summary>
/// Early-stopped signups (<see cref="SignupRuns"/>, <see cref="TypicalSignup.Compare"/>): runs worked out a batch at a
/// time are exactly those of one go; a comparison's answer does not depend on what was worked out before; two records
/// with the same runs are equal without a run more; at the last run the average decides; and on random crowded
/// timetables the early answer agrees with the 500-run average except where that average sits right at the harm line.
/// </summary>
public sealed class GuidanceEarlyStopTests(ITestOutputHelper output)
{
    private static Section S(string course, string code, string type, IEnumerable<SectionDaySchedule> meetings, int cap, params string[] tags)
    {
        var s = Sec(course, code, type, meetings, null, tags);
        s.Capacity = cap;
        return s;
    }

    private static AccessInputs In(IEnumerable<Section> sections, params Course[] courses) =>
        new(sections, courses.ToDictionary(c => c.Id), Types(), true, new Dictionary<string, IReadOnlySet<string>>(),
            seatRules: new SeatRules(0));

    private static AccessWatch W(string tag, int students) => new(tag, false, true, students);

    /// <summary>
    /// A random crowded timetable for one watch: a lecture course and a lab course, two to four sections each, caps
    /// that add up to a little over the watch's students, at random hours of Monday and Tuesday; and the same timetable
    /// with one random section moved to another random hour.
    /// </summary>
    private static (AccessInputs Before, AccessInputs After, AccessWatch Watch) Case(int seed)
    {
        var random = new Random(seed);
        int students = random.Next(20, 41);
        List<Section> Build(int movedIndex, int movedSlot)
        {
            var list = new List<Section>();
            int index = 0;
            foreach (var (course, type) in new[] { ("X", Lecture), ("Y", Lab), ("Z", Discussion) })
            {
                int count = random.Next(2, 5);
                int total = students + random.Next(0, 6);
                for (int k = 0; k < count; k++, index++)
                {
                    int slot = index == movedIndex ? movedSlot : random.Next(0, 6);
                    int cap = total / count + (k < total % count ? 1 : 0);
                    list.Add(S(course, type[..1] + k, type, At(slot / 3, 9 + slot % 3, 10 + slot % 3), cap, "A"));
                }
            }
            return list;
        }
        // The same draws build both timetables; only the moved section's hour differs.
        var state = random.Next();
        random = new Random(state);
        var before = Build(-1, 0);
        int sectionCount = before.Count;
        int moved = new Random(seed * 7919).Next(0, sectionCount);
        int slotTo = new Random(seed * 104729).Next(0, 6);
        random = new Random(state);
        var after = Build(moved, slotTo);
        var courses = new[] { Crs("X", Lecture), Crs("Y", Lab), Crs("Z", Discussion) };
        return (In(before, courses), In(after, courses), W("A", students));
    }

    private static SignupRisk Risk(AccessInputs inputs, AccessWatch watch) =>
        TypicalSignup.Run(inputs, [watch]).Single(r => r.WatchId == watch.TagId);

    /// <summary>Runs worked out in pieces (20, then 37, then all) are exactly the runs of one go.</summary>
    [Fact]
    public void RunsInPieces_AreTheRunsOfOneGo()
    {
        for (int seed = 1; seed <= 10; seed++)
        {
            var (before, _, watch) = Case(seed);
            var pieces = Risk(before, watch);
            var oneGo = Risk(before, watch);
            Assert.InRange(pieces.Source!.Done, RegistrationTuning.FirstRuns, RegistrationTuning.FirstRuns + SignupSimulation.Cores - 1);
            pieces.Source.Left(0, 37);
            Assert.InRange(pieces.Source.Done, 37, 37 + SignupSimulation.Cores - 1);   // rounded up to whole runs per core
            Assert.Equal(oneGo.Source!.Left(0, RegistrationTuning.MostRuns), pieces.Source.Left(0, RegistrationTuning.MostRuns));
            Assert.Equal(pieces.Source.Left(0, RegistrationTuning.FirstRuns).Average(), pieces.Mean, 9);
            Assert.Equal(RegistrationTuning.FirstRuns, pieces.Runs);
        }
    }

    /// <summary>Two records with the same runs are equal: not worse, and no run is worked out past the first look.</summary>
    [Fact]
    public void SameRuns_AreNotWorse_WithoutARunMore()
    {
        var (before, _, watch) = Case(3);
        var risk = Risk(before, watch);
        int done = risk.Source!.Done;
        var compared = TypicalSignup.Compare(risk, risk);
        Assert.False(compared.Worse);
        Assert.Equal(done, risk.Source!.Done);
    }

    /// <summary>
    /// A cancelled comparison stops before working out another batch, and leaves its records as good as new: the same
    /// answer comes when it is asked again (a drag that moved on and came back).
    /// </summary>
    [Fact]
    public void ACancelledComparison_Stops_AndLosesNothing()
    {
        var (before, after, watch) = Case(3);
        var fresh = TypicalSignup.Compare(Risk(before, watch), Risk(after, watch));
        var b = Risk(before, watch);
        var a = Risk(after, watch);
        int done = b.Source!.Done;
        using var cancel = new CancellationTokenSource();
        cancel.Cancel();

        Assert.Throws<OperationCanceledException>(() => TypicalSignup.Compare(b, a, cancel.Token));

        Assert.Equal(done, b.Source.Done);
        Assert.Equal(fresh, TypicalSignup.Compare(b, a));
    }

    /// <summary>
    /// A comparison gives the same answer, figures and number of runs whether its records were fresh or already had
    /// every run worked out (a run never changes once made).
    /// </summary>
    [Fact]
    public void TheAnswer_DoesNotDependOnWhatWasWorkedOutBefore()
    {
        for (int seed = 1; seed <= 30; seed++)
        {
            var (before, after, watch) = Case(seed);
            var fresh = TypicalSignup.Compare(Risk(before, watch), Risk(after, watch));
            var b = Risk(before, watch);
            var a = Risk(after, watch);
            if (b.Source is null || a.Source is null) continue;
            b.Source!.Left(0, RegistrationTuning.MostRuns);
            a.Source!.Left(0, RegistrationTuning.MostRuns);
            Assert.Equal(fresh, TypicalSignup.Compare(b, a));
        }
    }

    /// <summary>
    /// On random crowded timetables, the early answer agrees with the rule it replaces (the 500-run average difference
    /// against one student) wherever that average is at least half a student from the line; an answer that ran to the
    /// end is that rule exactly. Reports how many runs the comparisons used.
    /// </summary>
    [Fact]
    public void TheEarlyAnswer_AgreesWithFiveHundredRuns_AwayFromTheLine()
    {
        int cases = 0, worse = 0, nearLine = 0, nearDisagree = 0, runsUsed = 0, longest = 0;
        for (int seed = 1; seed <= 300; seed++)
        {
            var (before, after, watch) = Case(seed);
            var b = Risk(before, watch);
            var a = Risk(after, watch);
            if (b.Status != SignupStatus.Run || a.Status != SignupStatus.Run) continue;
            var early = TypicalSignup.Compare(b, a);
            double full = a.Source!.Left(0, RegistrationTuning.MostRuns).Average() - b.Source!.Left(0, RegistrationTuning.MostRuns).Average();
            bool fullWorse = full >= 1 - 1e-9;
            cases++;
            runsUsed += early.Runs;
            longest = Math.Max(longest, early.Runs);
            if (early.Worse) worse++;
            if (early.Runs == RegistrationTuning.MostRuns) Assert.Equal(fullWorse, early.Worse);
            if (Math.Abs(full - 1) < 0.5)
            {
                nearLine++;
                if (early.Worse != fullWorse) nearDisagree++;
                continue;
            }
            Assert.True(early.Worse == fullWorse, $"seed {seed}: early {early} against 500-run difference {full:F3}");
        }
        output.WriteLine($"{cases} cases, {worse} worse; average runs {(double)runsUsed / cases:F1}, longest {longest}; " +
                         $"{nearLine} within half a student of the line, {nearDisagree} of them answered differently");
        Assert.True(cases >= 200, "cases " + cases);
        Assert.True(worse > 0 && worse < cases, "worse " + worse);
    }

    /// <summary>Records made by hand (no runs behind them) are compared on their figures, as before the early stop.</summary>
    [Fact]
    public void HandMadeRecords_AreComparedOnTheirFigures()
    {
        var was = new SignupRisk("A", SignupStatus.Run, SignupBasis.Seats, 40, 2.0, 3);
        var now = new SignupRisk("A", SignupStatus.Run, SignupBasis.Seats, 40, 3.5, 5);
        var compared = TypicalSignup.Compare(was, now);
        Assert.True(compared.Worse);
        Assert.Equal((2.0, 3.5, 0), (compared.Was, compared.Now, compared.Runs));
    }
}
