using TermPoint.Models;
using TermPoint.Services.Access;
using TermPoint.Services.Access.Guidance;
using Xunit;
using static TermPoint.Tests.AccessTestKit;

namespace TermPoint.Tests;

/// <summary>
/// The seat check's column generation: the answer for a worked example (and the sign of the solver's duals), a watch
/// with far more full slates than could ever be listed, the cheapest-slate search against brute force, and the clash
/// signature the memo is keyed on.
/// </summary>
public sealed class GuidanceColumnGenerationTests
{
    /// <summary>A section with a cap and tags.</summary>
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

    /// <summary>A watch with a number of students.</summary>
    private static AccessWatch W(string tag, int? students) => new(tag, false, true, students);

    /// <summary>
    /// Greg's example. Lectures A (50 seats) and B (30), labs 1 (20) and 2 (70); B clashes with lab 1, so the full
    /// slates are A+1, A+2 and B+2. With <paramref name="students"/> students: up to 80 fit (lecture seats 80, lab seats
    /// 90) so no extra seats; 81 are one over the lectures, so exactly one extra seat. The prices then: each lecture
    /// seat is worth 1 (an extra student needs an extra lecture seat), the labs have room and cost 0, and the watch is
    /// worth 1 per student. The prices only come out as 1 and 0 when the dual's sign is read the right way.
    /// </summary>
    [Theory]
    [InlineData(80, 0)]
    [InlineData(81, 1)]
    public void WorkedExample_ExtraSeatsAndPrices(int students, int extra)
    {
        var inputs = In(
        [
            S("X", "A", Lecture, At(0, 9, 10), 50, "W"), S("X", "B", Lecture, At(1, 9, 10), 30, "W"),
            S("X", "1", Lab, At(1, 9, 10), 20, "W"), S("X", "2", Lab, At(2, 9, 10), 70, "W"),
        ], Crs("X", Lecture, Lab));
        var watches = new[] { W("W", students) };
        var model = SeatModel.Build(inputs, watches);

        var facts = SeatCheck.Check(model, null);
        var seating = SeatCheck.Seat(model, model.Counted, null);

        Assert.Equal(SeatStatus.Counted, facts.Watches.Single().Status);
        Assert.Equal(extra, facts.Watches.Single().AloneShort, 6);
        Assert.True(seating.Solution!.Optimal);
        if (extra == 0) return;
        Assert.Equal(1.0, seating.Prices["X A"], 6);
        Assert.Equal(1.0, seating.Prices["X B"], 6);
        Assert.False(seating.Prices.ContainsKey("X 1"));   // spare seats: price 0 (not listed)
        Assert.False(seating.Prices.ContainsKey("X 2"));
    }

    /// <summary>
    /// Eight courses of four sections that never clash: 4 to the 8th, 65,536 full slates, more than the old listing
    /// would take. Each section holds 10 and a part's four hold 40. With 40 students nobody is short; with 41 every part
    /// is one seat short, and one extra seat in each of the eight parts fixes it: 8 in all.
    /// </summary>
    [Theory]
    [InlineData(40, 0)]
    [InlineData(41, 8)]
    public void MoreThanTwentyThousandSlates_AreCountedWithTheRightShortfall(int students, int extra)
    {
        var sections = new List<Section>();
        var courses = new List<Course>();
        for (int c = 0; c < 8; c++)
        {
            courses.Add(Crs($"C{c}", Lecture));
            for (int k = 0; k < 4; k++)
            {
                int slot = c * 4 + k;
                sections.Add(S($"C{c}", $"S{k}", Lecture, At(slot % 5, 8 + slot / 5, 9 + slot / 5), 10, "W"));
            }
        }
        var inputs = In(sections, courses.ToArray());

        var facts = SeatCheck.Check(inputs, [W("W", students)]);

        var watch = facts.Watches.Single();
        Assert.Equal(SeatStatus.Counted, watch.Status);
        Assert.Equal(extra, watch.AloneShort, 6);
    }

    /// <summary>Every full slate of a search (up to a limit), or null when there are more.</summary>
    private static List<IReadOnlyList<Section>>? AllSlates(SlateSearch search)
    {
        var all = search.List(20001);
        return all.Count > 20000 ? null : all.ToList();
    }

    /// <summary>
    /// The cheapest slate against brute force on random timetables with random prices, one campus rule and the other,
    /// and with one section moved to a free time. The slate must be a real full slate, cost the least of all, and be
    /// absent exactly when none costs under the cutoff (a cutoff just under the least cost finds nothing).
    /// </summary>
    [Fact]
    public void CheapestSlate_MatchesBruteForce()
    {
        int checkedCount = 0;
        for (int seed = 1; seed <= 80; seed++)
        {
            var inputs = GuidanceRandom.Timetable(seed);
            foreach (bool oneCampus in new[] { true, false })
            {
                var groups = AnalyzeAll(inputs, multiCampus: !oneCampus).Groups;
                var plain = new SlateSearch(groups, oneCampus);
                var timed = groups.SelectMany(g => g.Candidates).Where(s => s.Schedule.Count > 0).ToList();
                foreach (var search in new[] { plain, timed.Count > 0 ? plain.WithFreed([timed[seed % timed.Count]]) : plain })
                {
                    var all = AllSlates(search);
                    if (all is null) continue;
                    var rng = new Random(seed * 31 + (oneCampus ? 1 : 0));
                    var price = groups.SelectMany(g => g.Candidates).Select(s => s.Id).Distinct()
                        .ToDictionary(id => id, _ => rng.Next(4) == 0 ? 0.0 : Math.Round(rng.NextDouble(), 3), StringComparer.Ordinal);
                    double Cost(IEnumerable<Section> slate) => slate.Sum(s => price[s.Id]);
                    var listed = all.Select(s => string.Join(",", s.Select(x => x.Id))).ToHashSet();

                    foreach (double below in new[] { double.PositiveInfinity, 1.5, 0.3 })
                    {
                        var found = search.CheapestSlate(id => price[id], below);
                        double least = all.Count == 0 ? double.PositiveInfinity : all.Min(Cost);
                        if (least < below)
                        {
                            Assert.NotNull(found);
                            Assert.Equal(least, Cost(found!), 9);
                            Assert.Contains(string.Join(",", found!.Select(x => x.Id)), listed);
                            // Group order: the same order the listing uses.
                            Assert.Equal(groups.Count, found!.Count);
                        }
                        else Assert.Null(found);
                        checkedCount++;
                    }
                    if (all.Count > 0)
                        Assert.Null(search.CheapestSlate(id => price[id], all.Min(Cost) - 1e-9));   // sums add in another order: not exactly equal
                }
            }
        }
        Assert.True(checkedCount > 100);
    }

    /// <summary>
    /// The clash signature does not depend on the order the sections were given in, and a section moved so that a clash
    /// appears or goes away changes it.
    /// </summary>
    [Fact]
    public void ClashSignature_SameForAnyOrder_ChangesWhenAClashMoves()
    {
        Section[] Timetable(int dayOfY1) =>
        [
            S("X", "1", Lecture, At(0, 9, 10), 10, "W"), S("X", "2", Lecture, At(1, 9, 10), 10, "W"),
            S("Y", "1", Lecture, At(dayOfY1, 9, 10), 10, "W"), S("Y", "2", Lecture, At(3, 9, 10), 10, "W"),
        ];
        string Signature(IEnumerable<Section> sections) =>
            WatchSearch.Of(In(sections, Crs("X", Lecture), Crs("Y", Lecture)), W("W", 5)).Search.ClashSignature();

        string normal = Signature(Timetable(0));
        Assert.Equal("X 1,Y 1", normal);
        Assert.Equal(normal, Signature(Timetable(0).Reverse()));
        Assert.Equal(normal, Signature(Timetable(0).OrderBy(s => s.Id, StringComparer.Ordinal).Reverse()));
        Assert.NotEqual(normal, Signature(Timetable(1)));
        Assert.Equal("X 2,Y 1", Signature(Timetable(1)));
        Assert.Equal("", Signature(Timetable(4)));
    }
}
