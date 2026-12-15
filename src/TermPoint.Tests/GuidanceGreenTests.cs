using TermPoint.Services.Access.Guidance;
using Xunit;
using Xunit.Abstractions;

namespace TermPoint.Tests;

/// <summary>
/// The drag map's quick test (<see cref="SpotJudge.IsGreen"/>) must say green exactly when the full judge ranks the spot
/// Solved or Swap. On seeded random timetables (<see cref="GuidanceRandom"/>), every spot of every press, plain and with
/// seats; the quick test runs on its own cache first (cold, as on the first drag after a drop), then the judge on
/// another, so neither borrows the other's work. The runs must reach green and yellow spots, Solved and Swap.
/// </summary>
public sealed class GuidanceGreenTests(ITestOutputHelper output)
{
    /// <summary>Green agrees with the judge on plain random timetables.</summary>
    [Fact]
    public void Green_AgreesWithTheJudge_OnRandomTimetables() => Run(Enumerable.Range(1, 80), seats: false);

    /// <summary>The same with seats (sized watches, ticked boxes: seat harms, registration risk, narrowing set aside).</summary>
    [Fact]
    public void Green_AgreesWithTheJudge_OnSeatTimetables() => Run(Enumerable.Range(1, 40), seats: true);

    /// <summary>Compares the quick test with the judge on every spot of the routes of some seeds.</summary>
    private void Run(IEnumerable<int> seeds, bool seats)
    {
        var ranks = new Dictionary<SpotRank, int>();
        int spots = 0, green = 0;
        foreach (int seed in seeds)
            foreach (var r in GuidanceRandom.Routes(seed, seats))
            {
                var quickCache = new SpotCache(r.Route, r.Now, r.Current);
                var fullCache = new SpotCache(r.Route, r.Now, r.Current);
                foreach (var press in r.Presses)
                    foreach (var spot in Placements.Of(press.Section, press.Meeting, press.Alone, r.Route.Grid))
                    {
                        bool quick = SpotJudge.IsGreen(r.Route, r.Now, r.Current, spot, quickCache);
                        var verdict = SpotJudge.Judge(r.Route, r.Now, r.Current, spot, fullCache);
                        bool full = verdict.Rank is SpotRank.Solved or SpotRank.Swap;
                        Assert.True(quick == full,
                            $"seed {seed}, {press.Section.Id} meeting {press.Meeting} alone {press.Alone} -> {spot.Day}/{spot.StartMinutes}: " +
                            $"quick says {(quick ? "green" : "yellow")}, the judge {GuidanceSpotTests.Describe(verdict)}");
                        spots++;
                        if (quick) green++;
                        ranks[verdict.Rank] = ranks.GetValueOrDefault(verdict.Rank) + 1;
                    }
            }
        output.WriteLine($"{(seats ? "seats" : "plain")}: {spots} spots, {green} green; ranks " +
            string.Join(", ", ranks.OrderBy(k => k.Key).Select(k => $"{k.Key} {k.Value}")));
        Assert.True(green > 0 && green < spots && ranks.GetValueOrDefault(SpotRank.Swap) > 0 && ranks.GetValueOrDefault(SpotRank.Solved) > 0,
            $"too little reached: {spots} spots, {green} green, ranks {string.Join(", ", ranks.Select(k => $"{k.Key} {k.Value}"))}");
    }
}
