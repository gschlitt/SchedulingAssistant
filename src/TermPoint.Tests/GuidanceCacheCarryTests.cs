using TermPoint.Services.Access;
using TermPoint.Services.Access.Guidance;
using Xunit;
using Xunit.Abstractions;

namespace TermPoint.Tests;

/// <summary>
/// A cache carried across a drop (<see cref="SpotCache.After"/>) must give exactly the verdicts and greens a fresh cache
/// gives. On seeded random timetables (<see cref="GuidanceRandom"/>), plain and with seats: the starting cache is warmed
/// by judging every spot of every press, then two drops are made in turn (each a spot of a different press), and after
/// each one every spot of every press is judged on the carried cache and on a fresh one, and must agree, rank, harms,
/// swap, notes and all. The same timetable with the cache carried to itself (a new problem on the same timetable) is
/// checked too, and the route analysis after each drop, worked out with the carried cache, must be the one worked out
/// without it.
/// </summary>
public sealed class GuidanceCacheCarryTests(ITestOutputHelper output)
{
    /// <summary>Carried equals fresh on plain random timetables.</summary>
    [Fact]
    public void ACarriedCache_GivesTheSameVerdicts_OnRandomTimetables() => Run(Enumerable.Range(1, 40), seats: false);

    /// <summary>The same with seats.</summary>
    [Fact]
    public void ACarriedCache_GivesTheSameVerdicts_OnSeatTimetables() => Run(Enumerable.Range(1, 20), seats: true);

    /// <summary>Runs the check on the routes of some seeds.</summary>
    private void Run(IEnumerable<int> seeds, bool seats)
    {
        int compared = 0, drops = 0;
        foreach (int seed in seeds)
            foreach (var r in GuidanceRandom.Routes(seed, seats))
            {
                if (r.Presses.Count < 2) continue;
                var now = r.Now;
                var current = r.Current;
                var cache = new SpotCache(r.Route, now, current);
                JudgeAll(r, now, current, cache);

                // The same timetable, the cache carried to itself (as for a new problem on it).
                var same = SpotCache.After(cache, now, current);
                compared += Compare(r, now, current, same, $"seed {seed}, same timetable");

                for (int step = 0; step < 2; step++)
                {
                    var press = r.Presses[step];
                    var section = now.Sections.First(s => s.Id == press.Section.Id);
                    var spots = Placements.Of(section, press.Meeting, press.Alone, r.Route.Grid);
                    if (spots.Count == 0) break;
                    var drop = spots[(seed + step) % spots.Count];
                    now = drop.ApplyTo(now);
                    // As after a real drop: carry the cache to the new timetable, let the route analysis use it, then
                    // carry it again to the analysis's problem. The analysis must be the one worked out without a cache.
                    var forAnalysis = SpotCache.After(cache, now, current);
                    var analysis = RouteAnalysis.Of(r.Route, now, null, forAnalysis);
                    var plain = RouteAnalysis.Of(r.Route, now);
                    Assert.True(GuidanceRuleTests.Text(analysis) == GuidanceRuleTests.Text(plain),
                        $"seed {seed}, after drop {step + 1}: analysis with the cache\n  {GuidanceRuleTests.Text(analysis)}\n  without:\n  {GuidanceRuleTests.Text(plain)}");
                    current = analysis.Current ?? analysis.WorseProblems.FirstOrDefault() ?? r.Current;
                    var carried = SpotCache.After(forAnalysis, now, current);
                    drops++;
                    compared += Compare(r, now, current, carried, $"seed {seed}, after drop {step + 1} ({drop.SectionId} to {drop.Day}/{drop.StartMinutes})");
                    cache = carried;
                }
            }
        output.WriteLine($"{(seats ? "seats" : "plain")}: {compared} spots compared after {drops} drops");
        Assert.True(compared > 2000 && drops > 50, $"too little reached: {compared} spots, {drops} drops");
    }

    /// <summary>Judges every spot of every press, to fill a cache.</summary>
    private static void JudgeAll(GuidanceRandomRoute r, AccessInputs now, RouteProblem current, SpotCache cache)
    {
        foreach (var press in r.Presses)
        {
            var section = now.Sections.First(s => s.Id == press.Section.Id);
            foreach (var spot in Placements.Of(section, press.Meeting, press.Alone, r.Route.Grid))
                SpotJudge.Judge(r.Route, now, current, spot, cache);
        }
    }

    /// <summary>
    /// Judges every spot of every press with the carried cache and with a fresh one, and asserts they agree (verdict and
    /// green). The carried cache is used first, so its carried work is what answers, not work this call fills in.
    /// </summary>
    /// <returns>How many spots were compared.</returns>
    private static int Compare(GuidanceRandomRoute r, AccessInputs now, RouteProblem current, SpotCache carried, string at)
    {
        var fresh = new SpotCache(r.Route, now, current);
        int n = 0;
        foreach (var press in r.Presses)
        {
            var section = now.Sections.First(s => s.Id == press.Section.Id);
            foreach (var spot in Placements.Of(section, press.Meeting, press.Alone, r.Route.Grid))
            {
                bool greenCarried = SpotJudge.IsGreen(r.Route, now, current, spot, carried);
                string a = GuidanceSpotTests.Describe(SpotJudge.Judge(r.Route, now, current, spot, carried));
                string b = GuidanceSpotTests.Describe(SpotJudge.Judge(r.Route, now, current, spot, fresh));
                bool greenFresh = SpotJudge.IsGreen(r.Route, now, current, spot, fresh);
                string where = $"{at}: press {press.Section.Id} meeting {press.Meeting} -> {spot.Day}/{spot.StartMinutes}";
                Assert.True(a == b, $"{where}\n  carried: {a}\n  fresh:   {b}");
                Assert.True(greenCarried == greenFresh, $"{where}: green carried {greenCarried}, fresh {greenFresh}");
                n++;
            }
        }
        return n;
    }
}
