using TermPoint.Models;
using TermPoint.Services.Access;
using TermPoint.Services.Access.Guidance;
using Xunit;
using static TermPoint.Tests.AccessTestKit;

namespace TermPoint.Tests;

/// <summary>
/// The cause of a registration risk from prices: the costly choices against a plain count (<see cref="RegistrationPrices"/>),
/// and the rule that names a cause from the figures (<see cref="PartsCause.Of"/>), at each of its thresholds.
/// </summary>
public sealed class GuidanceRegistrationPricesTests
{
    private static readonly PartKey A = new("A", null), B = new("B", null), C = new("C", null);

    private static Section S(string course, string code, int day, int? cap, params string[] tags)
    {
        var s = Sec(course, code, Lecture, At(day, 9, 10), null, tags);
        s.Capacity = cap;
        return s;
    }

    private static AccessInputs In(IEnumerable<Section> sections, params string[] courses) =>
        new(sections, courses.ToDictionary(c => c, c => Crs(c, Lecture)), Types(), true, new Dictionary<string, IReadOnlySet<string>>(),
            seatRules: new SeatRules(0));

    private static AccessWatch W(string tag, int? students) => new(tag, false, true, students);

    /// <summary>
    /// The smallest timetable with the risk (Greg, 2026-12-28): X2 clashes with Y2, so everyone fits only if nobody takes X1 with Y1.
    /// Each student who does costs one place, and it takes both seats to cost it.
    /// </summary>
    [Fact]
    public void SmallestExample_NamesHowTheTwoPartsFit()
    {
        var inputs = In([S("X", "1", 0, 30, "A"), S("X", "2", 1, 30, "A"), S("Y", "1", 2, 30, "A"), S("Y", "2", 1, 30, "A")], "X", "Y");
        AccessWatch[] watches = [W("A", 60)];
        var (model, seats) = SeatState.SeatsOnly(inputs, watches, null, null);

        var risk = RegistrationRiskFinder.Find(inputs, watches, "A", model, seats);
        var report = RegistrationPrices.Measure(inputs, watches[0], model, seats);

        Assert.NotNull(risk);
        Assert.InRange(risk.LeftOut, 9, 14);   // a quarter of those who register before X1 or Y1 fills: about 12
        Assert.NotNull(report);
        Assert.Equal(0, report.Unexplained, 6);
        Assert.Equal(report.Lost, Assert.Single(report.Pairs).Loss, 6);
        Assert.Equal(new PartsCause(new PartKey("X", null), new PartKey("Y", null), null), PartsCause.Of(report, risk.LeftOut));
    }

    /// <summary>
    /// Small random timetables of two courses, with and without a second watch that shares one of them: after every choice the
    /// most students who can still have a slate is counted without prices, and the costly choices must be exactly those
    /// where it falls, by as much, adding up to the students left out.
    /// </summary>
    [Fact]
    public void CostlyChoices_MatchAPlainCount()
    {
        int costly = 0, byOthers = 0;
        for (int seed = 0; seed < 120; seed++)
        {
            var rng = new Random(seed);
            bool linked = seed % 2 == 1;
            var sections = new List<Section>();
            for (int i = 0; i < 3; i++) sections.Add(S("X", "x" + i, rng.Next(4), rng.Next(3, 9), linked ? ["A", "B"] : ["A"]));
            for (int i = 0; i < 3; i++) sections.Add(S("Y", "y" + i, rng.Next(4), rng.Next(3, 9), "A"));
            if (linked) for (int i = 0; i < 2; i++) sections.Add(S("Z", "z" + i, rng.Next(4), rng.Next(3, 9), "B"));
            var inputs = In(sections, linked ? ["X", "Y", "Z"] : ["X", "Y"]);

            // as many students as fit, so that a wrong choice can leave someone out
            var alone = W("A", 100);
            if (SeatCheck.MostSeatedTogether(inputs, [alone], null, out _) is not { Seated: > 1 } most) continue;
            const int others = 4;
            int goal = most.Seated;
            while (linked && goal > 1 && SeatCheck.MostSeatedTogether(inputs, [W("A", goal), W("B", others)], null, out _)?.Seated != goal + others) goal--;
            AccessWatch[] watches = linked ? [W("A", goal), W("B", others)] : [W("A", goal)];
            var model = SeatModel.Build(inputs, watches);
            if (model.Counted.Count != watches.Length || model.Groups.Count != 1) continue;

            var trace = TypicalSignup.Trace(inputs, watches[0], model, 10);
            var runs = trace.Runs.Where(r => r.LeftOut > 0 && MostSeated(trace.Search, trace.Seats, trace.Students) == trace.Students).ToList();
            if (runs.Count == 0) continue;
            var found = RegistrationPrices.CostlyChoices(trace);
            Assert.Equal(runs.Count, found.Count);
            for (int r = 0; r < runs.Count; r++)
            {
                var seats = (int[])trace.Seats.Clone();
                int placed = 0, before = trace.Students;
                var expected = new List<(int At, int Loss)>();
                for (int k = 0; k < runs[r].Choices.Count; k++)
                {
                    var choice = runs[r].Choices[k];
                    foreach (int c in choice.Taken) seats[c]--;
                    if (choice.Own) placed++;
                    int now = placed + MostSeated(trace.Search, seats, trace.Students - placed);
                    if (now < before) expected.Add((k, before - now));
                    before = now;
                }
                Assert.NotNull(found[r]);
                Assert.Equal(expected, found[r]!.Select(c => (c.At, (int)Math.Round(c.Loss))));
                Assert.Equal(runs[r].LeftOut, found[r]!.Sum(c => c.Loss), 5);
                Assert.All(found[r]!, c => Assert.NotEmpty(c.Scarce));
                costly += expected.Count;
                byOthers += found[r]!.Count(c => !c.Own);
            }
        }
        Assert.True(costly > 100, $"only {costly} costly choices: the timetables test too little");
        Assert.True(byOthers > 10, $"only {byOthers} of them by the other watch");
    }

    /// <summary>The most students a two-course watch can seat, by finding one more place at a time (no solver).</summary>
    private static int MostSeated(SlateSearch search, int[] seats, int students)
    {
        var first = search.MembersOf(0);
        var second = search.MembersOf(1);
        var pairs = new int[search.CandidateCount, search.CandidateCount];
        var usedFirst = new int[search.CandidateCount];
        var usedSecond = new int[search.CandidateCount];
        int seated = 0;
        while (seated < students && first.Any(a => usedFirst[a] < seats[a] && Extend(a, []))) seated++;
        return seated;

        // seats one more student in a, moving others of the second course's sections to another first section where that helps
        bool Extend(int a, HashSet<int> seen)
        {
            foreach (int b in second.Where(b => seats[b] > 0 && search.FitTogether(a, b) && seen.Add(b)))
            {
                if (usedSecond[b] < seats[b]) { Add(a, b); usedSecond[b]++; return true; }
                foreach (int other in first.Where(o => pairs[o, b] > 0))
                {
                    if (!Extend(other, seen)) continue;
                    pairs[other, b]--; usedFirst[other]--;
                    Add(a, b);
                    return true;
                }
            }
            return false;
        }

        void Add(int a, int b) { pairs[a, b]++; usedFirst[a]++; }
    }

    /// <summary>A report on 100 lost students, 10 a registration.</summary>
    private static PriceReport Report(double a, int spare, double pair, int replayed = 10, bool sizes = true) =>
        new("W", 500, replayed, 100, 0, 0, 0, false, [new(A, a, sizes ? new PartRoom(500 + spare, 500, 1) : null), new(B, pair, null)], [new(A, B, pair)]);

    /// <summary>The rule at each side of its thresholds; the figures are built from them, so tuning them does not break this.</summary>
    [Fact]
    public void TheRule_AtItsThresholds()
    {
        const double leftOut = 10;
        double over = 100 * RegistrationTuning.CauseShare + 1, under = 100 * RegistrationTuning.CauseShare - 1;
        int tight = (int)Math.Ceiling(RegistrationTuning.TightSpareShare * leftOut) - 1;
        var onePart = new PartsCause(A, null, new PartRoom(500 + tight, 500, 1));
        var twoParts = new PartsCause(A, B, null);
        double nearly = 100 * RegistrationTuning.PairInsteadShare;

        Assert.Equal(onePart, PartsCause.Of(Report(over, tight, 0), leftOut));
        Assert.Null(PartsCause.Of(Report(under, tight, 0), leftOut));               // behind too little of the loss
        Assert.Null(PartsCause.Of(Report(over, tight + 1, 0), leftOut));            // too many spare seats
        Assert.Null(PartsCause.Of(Report(over, tight, 0, sizes: false), leftOut));  // made-up sizes: never one part
        Assert.Equal(twoParts, PartsCause.Of(Report(100, tight, nearly), leftOut));  // the pair says more, and explains nearly as much
        Assert.Equal(onePart, PartsCause.Of(Report(100, tight, nearly - 1), leftOut));
        Assert.Equal(twoParts, PartsCause.Of(Report(100, tight + 1, over), leftOut));
        Assert.Null(PartsCause.Of(Report(100, tight + 1, under), leftOut));
        Assert.Null(PartsCause.Of(Report(100, tight, 100, RegistrationTuning.FewestReplays - 1), leftOut));
        Assert.Null(PartsCause.Of(null, leftOut));
    }

    /// <summary>A part two watches need has room for neither when its seats run out for both together.</summary>
    [Fact]
    public void ARoomSharedWithAnotherWatch_CountsBothWatchesStudents()
    {
        var inputs = In([S("X", "1", 0, 30, "A", "B"), S("X", "2", 1, 30, "A", "B"), S("Y", "1", 2, 10, "A"), S("Y", "2", 1, 30, "A")], "X", "Y");
        AccessWatch[] watches = [W("A", 40), W("B", 20)];
        var (model, seats) = SeatState.SeatsOnly(inputs, watches, null, null);

        var report = RegistrationPrices.Measure(inputs, watches[0], model, seats);

        Assert.NotNull(report);
        Assert.Equal(new PartRoom(60, 60, 2), report.Parts.Single(p => p.Part.CourseId == "X").Room);
        Assert.True(report.ByOthers > 0);
    }

    /// <summary>Out of time at once: nothing is claimed.</summary>
    [Fact]
    public void WithNoTime_NothingIsNamed()
    {
        var inputs = In([S("X", "1", 0, 30, "A"), S("X", "2", 1, 30, "A"), S("Y", "1", 2, 30, "A"), S("Y", "2", 1, 30, "A")], "X", "Y");
        var watch = W("A", 60);
        var (model, seats) = SeatState.SeatsOnly(inputs, [watch], null, null);

        var report = RegistrationPrices.Measure(inputs, watch, model, seats, TimeSpan.Zero);

        Assert.True(report is { TimedOut: true, Replayed: 0 });
        Assert.Null(PartsCause.Of(report, 12));
        using var stop = new CancellationTokenSource();
        stop.Cancel();
        Assert.Throws<OperationCanceledException>(() => RegistrationPrices.Measure(inputs, watch, model, seats, null, stop.Token));
    }
}
