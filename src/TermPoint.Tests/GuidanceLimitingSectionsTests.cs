using System.Text.Json;
using TermPoint.Models;
using TermPoint.Services.Access;
using TermPoint.Services.Access.Guidance;
using Xunit;
using static TermPoint.Tests.AccessTestKit;

namespace TermPoint.Tests;

/// <summary>
/// The limiting sections of the seat check (<see cref="WatchSeats.Limits"/>, <see cref="SeatGroup.Limits"/>): Greg's
/// worked example, the promises linear programming duality makes about the prices checked by re-running the seat check
/// with a section's seats changed, and that the same inputs always give the same limits.
/// </summary>
public sealed class GuidanceLimitingSectionsTests
{
    /// <summary>A section with a cap and tags.</summary>
    private static Section S(string course, string code, string type, IEnumerable<SectionDaySchedule>? meetings, int? cap, params string[] tags)
    {
        var s = Sec(course, code, type, meetings, null, tags);
        s.Capacity = cap;
        return s;
    }

    /// <summary>
    /// Greg's example (see <see cref="GuidanceColumnGenerationTests"/>): lectures A (50 seats) and B (30), labs 1 (20) and
    /// 2 (70); full slates A+1, A+2, B+2. With 81 students the lectures limit (price 1 each) and the labs, with room to
    /// spare, are not listed; with 80 nobody is short so there are no limits.
    /// </summary>
    [Theory]
    [InlineData(80, false)]
    [InlineData(81, true)]
    public void WorkedExample_NamesTheLectures_AsTheLimits(int students, bool limited)
    {
        var inputs = new AccessInputs(
        [
            S("X", "A", Lecture, At(0, 9, 10), 50, "W"), S("X", "B", Lecture, At(1, 9, 10), 30, "W"),
            S("X", "1", Lab, At(1, 9, 10), 20, "W"), S("X", "2", Lab, At(2, 9, 10), 70, "W"),
        ], new[] { Crs("X", Lecture, Lab) }.ToDictionary(c => c.Id), Types(), true,
            new Dictionary<string, IReadOnlySet<string>>(), seatRules: new SeatRules(0));

        var facts = SeatCheck.Check(inputs, [new AccessWatch("W", false, true, students)]);

        var watch = facts.Watches.Single();
        var group = facts.Groups.Single();
        if (!limited)
        {
            Assert.Empty(watch.Limits);
            Assert.Empty(group.Limits);
            return;
        }
        Assert.Equal(["X A", "X B"], watch.Limits.Select(l => l.SectionId));
        Assert.All(watch.Limits, l => Assert.Equal(1.0, l.Price, 6));
        Assert.Equal(["X A", "X B"], group.Limits.Select(l => l.SectionId));
    }

    /// <summary>The section with this id.</summary>
    private static Section Find(AccessInputs inputs, string id) => inputs.Sections.First(s => s.Id == id);

    /// <summary>
    /// Runs <paramref name="measure"/> with a section's own capacity set so that it has exactly <paramref name="seats"/>
    /// seats (the timetable's overage rounds down; or at least that many, see <paramref name="atLeast"/>), then puts the capacity back.
    /// </summary>
    /// <param name="inputs">The timetable.</param>
    /// <param name="id">The section id.</param>
    /// <param name="seats">The seats wanted.</param>
    /// <param name="measure">What to run with the change.</param>
    /// <param name="atLeast">True when any capacity giving at least that many seats will do (a big rise: the overage rounding may skip a number).</param>
    /// <returns>What <paramref name="measure"/> returned; null when no capacity gives exactly that many seats.</returns>
    private static T? WithSeats<T>(AccessInputs inputs, string id, int seats, Func<T> measure, bool atLeast = false) where T : struct
    {
        var section = Find(inputs, id);
        var original = section.Capacity;
        try
        {
            int near = seats * 100 / (100 + inputs.SeatRules.OveragePercent);
            for (int cap = Math.Max(0, near - 2); cap <= near + 3; cap++)
            {
                section.Capacity = cap;
                if (atLeast ? inputs.SeatsOf(section) >= seats : inputs.SeatsOf(section) == seats) return measure();
            }
            return null;
        }
        finally { section.Capacity = original; }
    }

    /// <summary>
    /// On random timetables with seats, for every watch short alone and every group short together: a capped section
    /// without a price can take 1000 more seats and leave the shortfall as it was; for a priced one, one seat fewer
    /// raises the shortfall by at least the price, and one seat more lowers it by at most the price.
    /// </summary>
    [Fact]
    public void Prices_KeepTheirDualityPromises_WhenSeatsChange()
    {
        int unpriced = 0, priced = 0, groupUnpriced = 0, fewer = 0, more = 0, limited = 0;
        for (int seed = 1; seed <= 80; seed++)
        {
            var inputs = GuidanceRandom.Timetable(seed, seats: true);
            var watches = GuidanceRandom.Watches(seed, seats: true);
            var facts = SeatCheck.Check(inputs, watches);
            var capped = inputs.Sections.Where(s => inputs.SeatsOf(s) is not null).ToList();

            foreach (var watch in facts.Watches.Where(w => w.Status == SeatStatus.Counted && w.AloneShort > SeatFacts.Tolerance))
            {
                var one = watches.Where(w => w.TagId == watch.WatchId).ToList();
                double z = watch.AloneShort;
                double Alone() => SeatCheck.Check(inputs, one).Watches.Single().AloneShort;
                limited += watch.Limits.Count;
                foreach (var section in capped)
                {
                    int seats = inputs.SeatsOf(section)!.Value;
                    var price = watch.Limits.FirstOrDefault(l => l.SectionId == section.Id);
                    if (price is null)
                    {
                        var raised = WithSeats(inputs, section.Id, seats + 1000, Alone, atLeast: true);
                        Assert.True(raised is not null && Math.Abs(raised.Value - z) < 1e-6,
                            $"seed {seed} watch {watch.WatchId} section {section.Id}: {raised} versus {z}");
                        unpriced++;
                        continue;
                    }
                    priced++;
                    if (seats > 0 && WithSeats(inputs, section.Id, seats - 1, Alone) is double down)
                    {
                        Assert.True(down >= z + price.Price - 1e-6, $"seed {seed} {watch.WatchId} {section.Id}: fewer {down} versus {z} + {price.Price}");
                        fewer++;
                    }
                    if (WithSeats(inputs, section.Id, seats + 1, Alone) is double up)
                    {
                        Assert.True(up >= z - price.Price - 1e-6, $"seed {seed} {watch.WatchId} {section.Id}: more {up} versus {z} - {price.Price}");
                        more++;
                    }
                }
            }

            foreach (var group in facts.Groups.Where(g => g.TogetherShort > SeatFacts.Tolerance))
            {
                double z = group.TogetherShort;
                double Together() => SeatCheck.Check(inputs, watches).Groups.Single(g => g.GroupId == group.GroupId).TogetherShort;
                foreach (var section in capped.Where(s => group.Limits.All(l => l.SectionId != s.Id)))
                {
                    var raised = WithSeats(inputs, section.Id, inputs.SeatsOf(section)!.Value + 1000, Together, atLeast: true);
                    Assert.True(raised is not null && Math.Abs(raised.Value - z) < 1e-6, $"seed {seed} group {group.GroupId} section {section.Id}: {raised} versus {z}");
                    groupUnpriced++;
                }
                foreach (var l in group.Limits)
                {
                    var section = Find(inputs, l.SectionId);
                    int seats = inputs.SeatsOf(section)!.Value;
                    if (seats > 0 && WithSeats(inputs, l.SectionId, seats - 1, Together) is double down)
                        Assert.True(down >= z + l.Price - 1e-6, $"seed {seed} group {group.GroupId} {l.SectionId}: fewer {down} versus {z} + {l.Price}");
                    if (WithSeats(inputs, l.SectionId, seats + 1, Together) is double up)
                        Assert.True(up >= z - l.Price - 1e-6, $"seed {seed} group {group.GroupId} {l.SectionId}: more {up} versus {z} - {l.Price}");
                }
            }
        }
        Assert.True(unpriced > 30, "unpriced checked: " + unpriced);
        Assert.True(priced > 10 && fewer > 5 && more > 5, $"priced {priced}, fewer {fewer}, more {more}");
        Assert.True(groupUnpriced > 30, "group unpriced checked: " + groupUnpriced);
        Assert.True(limited > 10, "limits: " + limited);
    }

    /// <summary>Limits are empty for a watch or group that is not short, and are ordinal by id with prices above the tolerance.</summary>
    [Fact]
    public void Limits_AreEmptyUnlessShort_AndOrderedByIdWithPositivePrices()
    {
        int withLimits = 0;
        for (int seed = 1; seed <= 80; seed++)
        {
            var facts = SeatCheck.Check(GuidanceRandom.Timetable(seed, seats: true), GuidanceRandom.Watches(seed, seats: true));
            foreach (var w in facts.Watches)
            {
                if (w.AloneShort <= SeatFacts.Tolerance) Assert.Empty(w.Limits);
                else if (w.Limits.Count > 0) withLimits++;
                Assert.Equal(w.Limits.OrderBy(l => l.SectionId, StringComparer.Ordinal).Select(l => l.SectionId), w.Limits.Select(l => l.SectionId));
                Assert.All(w.Limits, l => Assert.InRange(l.Price, SeatFacts.Tolerance, 1 + 1e-9));
            }
            foreach (var g in facts.Groups)
                if (g.TogetherShort <= SeatFacts.Tolerance) Assert.Empty(g.Limits);
        }
        Assert.True(withLimits > 5, "watches with limits: " + withLimits);
    }

    /// <summary>The same inputs and seeds give the very same limits, one run after another and on many threads at once.</summary>
    [Fact]
    public void Limits_AreTheSame_ForTheSameInputsAndSeeds_AlsoInParallel()
    {
        int withLimits = 0;
        for (int seed = 1; seed <= 25; seed++)
        {
            var inputs = GuidanceRandom.Timetable(seed, seats: true);
            var watches = GuidanceRandom.Watches(seed, seats: true);
            var seeds = SeatState.Of(inputs, watches).Seeds;
            string Text(SeatFacts f) => JsonSerializer.Serialize(
                (f.Watches.Select(w => w.Limits), f.Groups.Select(g => g.Limits)));
            var first = SeatState.Of(inputs, watches, null, seeds);
            string expected = Text(first.Seats);
            if (first.Seats.Watches.Any(w => w.Limits.Count > 0)) withLimits++;
            Assert.Equal(expected, Text(SeatState.Of(inputs, watches, null, seeds).Seats));
            var results = new string[6];
            Parallel.For(0, results.Length, i => results[i] = Text(SeatState.Of(inputs, watches, null, seeds).Seats));
            Assert.All(results, t => Assert.Equal(expected, t));
        }
        Assert.True(withLimits > 3, "seeds with limits: " + withLimits);
    }
}
