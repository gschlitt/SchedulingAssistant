using TermPoint.Services.Access;
using TermPoint.Services.Access.Guidance;
using Xunit;
using Xunit.Abstractions;

namespace TermPoint.Tests;

/// <summary>
/// <see cref="RouteSession"/>, the route as the app runs it, must give what the engine gives on its own: a session's
/// verdicts and greens equal a fresh cache's, at the start, after a drop (where the cache is carried across), and after
/// a rebase; a promised verdict that was worked out on the session must hold after the drop; and
/// <see cref="RouteSession.StillMatches"/> tells the app's rebuilt timetable of the same meetings from a changed one.
/// On seeded random timetables (<see cref="GuidanceRandom"/>), plain and with seats.
/// </summary>
public sealed class GuidanceRouteSessionTests(ITestOutputHelper output)
{
    /// <summary>Starts a session on the first press of a random route.</summary>
    private static RouteSession Begin(GuidanceRandomRoute r, out GuidancePress press)
    {
        press = r.Presses[0];
        return RouteSession.Start(r.Now, r.Watches, press.Section.Id, press.Meeting, r.Route.Grid);
    }

    /// <summary>Asserts every spot of every press of the route agrees between the session and a fresh cache; returns how many were compared.</summary>
    private static int AssertSameAsFresh(RouteSession session, GuidanceRandomRoute r, string at)
    {
        var fresh = new SpotCache(session.Route, session.Now, session.Current);
        int n = 0;
        foreach (var press in r.Presses)
        {
            foreach (bool alone in new[] { press.Alone, !press.Alone })
                foreach (var spot in session.SpotsFor(press.Section.Id, press.Meeting, alone))
                {
                    string a = GuidanceSpotTests.Describe(session.Judge(spot));
                    string b = GuidanceSpotTests.Describe(SpotJudge.Judge(session.Route, session.Now, session.Current, spot, fresh));
                    string where = $"{at}: {spot.SectionId} meeting {press.Meeting} -> {spot.Day}/{spot.StartMinutes}";
                    Assert.True(a == b, $"{where}\n  session: {a}\n  fresh:   {b}");
                    Assert.True(session.IsGreen(spot) == SpotJudge.IsGreen(session.Route, session.Now, session.Current, spot, fresh),
                        $"{where}: green differs");
                    n++;
                }
        }
        return n;
    }

    /// <summary>The first spot of a press that is not the spot given, or null.</summary>
    private static Spot? PickSpot(RouteSession session, GuidancePress press, int seed) =>
        session.SpotsFor(press.Section.Id, press.Meeting, press.Alone) is { Count: > 0 } spots ? spots[seed % spots.Count] : null;

    /// <summary>At the start, a session judges as the engine does with a fresh cache.</summary>
    [Fact]
    public void AtTheStart_TheSessionJudgesAsAFreshCacheDoes()
    {
        int compared = 0;
        foreach (bool seats in new[] { false, true })
            foreach (int seed in Enumerable.Range(1, seats ? 10 : 20))
                foreach (var r in GuidanceRandom.Routes(seed, seats))
                {
                    var session = Begin(r, out _);
                    session.Warm();
                    Assert.Null(session.LastAnalysis);
                    compared += AssertSameAsFresh(session, r, $"seed {seed}, seats {seats}, start");
                }
        output.WriteLine($"{compared} spots compared");
        Assert.True(compared > 500, $"too little reached: {compared}");
    }

    /// <summary>After a drop (with its verdict promised) the carried cache gives a fresh cache's answers and the promise holds.</summary>
    [Fact]
    public void AfterADrop_TheCarriedCacheAgreesWithAFreshOne_AndThePromiseHolds()
    {
        int compared = 0, drops = 0;
        foreach (bool seats in new[] { false, true })
            foreach (int seed in Enumerable.Range(1, seats ? 10 : 25))
                foreach (var r in GuidanceRandom.Routes(seed, seats))
                {
                    var session = Begin(r, out var press);
                    for (int step = 0; step < 2; step++)
                    {
                        var p = r.Presses[Math.Min(step, r.Presses.Count - 1)];
                        if (PickSpot(session, p, seed + step) is not { } spot) break;
                        var promised = session.Judge(spot);
                        var result = session.Dropped(spot, promised);
                        drops++;
                        Assert.True(result.Disagreements.Count == 0,
                            $"seed {seed}, seats {seats}, drop {step}: {string.Join(", ", result.Disagreements.Select(d => d.Kind))} for {GuidanceSpotTests.Describe(promised)}");
                        Assert.Same(result.Analysis, session.LastAnalysis);
                        Assert.Equal(result.Analysis.AtFinish, session.IsDone);
                        compared += AssertSameAsFresh(session, r, $"seed {seed}, seats {seats}, after drop {step}");
                    }
                }
        output.WriteLine($"{compared} spots compared after {drops} drops");
        Assert.True(compared > 500 && drops > 20, $"too little reached: {compared} spots, {drops} drops");
    }

    /// <summary>A timetable rebuilt with the same meetings still matches; one with a different meeting does not.</summary>
    [Fact]
    public void StillMatches_IsTrueForARebuiltEqualTimetable_AndFalseAfterADifferentChange()
    {
        int equal = 0, different = 0;
        foreach (int seed in Enumerable.Range(1, 30))
            foreach (var r in GuidanceRandom.Routes(seed))
            {
                var session = Begin(r, out var press);
                Assert.True(session.StillMatches(r.Now), $"seed {seed}: the start matches itself");
                var spots = session.SpotsFor(press.Section.Id, press.Meeting, press.Alone);
                if (spots.Count < 2) continue;
                session.Dropped(spots[0], null);

                var rebuilt = r.Now.With(new Proposal(session.Now.Proposal.UpsertedSections.Select(s => s.Clone()).ToList(), []));
                Assert.True(session.StillMatches(rebuilt), $"seed {seed}: rebuilt equal");
                equal++;

                var other = spots.First(s => s.ScheduleKey != spots[0].ScheduleKey).ApplyTo(r.Now);
                Assert.False(session.StillMatches(other), $"seed {seed}: a different drop");
                different++;
            }
        Assert.True(equal > 10, $"too little reached: {equal}");
        output.WriteLine($"{equal} equal, {different} different");
    }

    /// <summary>A rebase gives the answers of a session started fresh on that timetable's cache, and the analysis a plain analysis gives.</summary>
    [Fact]
    public void Rebase_GivesTheSameAnswersAsFresh()
    {
        int compared = 0, rebased = 0;
        foreach (bool seats in new[] { false, true })
            foreach (int seed in Enumerable.Range(1, seats ? 10 : 25))
                foreach (var r in GuidanceRandom.Routes(seed, seats))
                {
                    var session = Begin(r, out var press);
                    var spots = session.SpotsFor(press.Section.Id, press.Meeting, press.Alone);
                    if (spots.Count == 0) continue;
                    var saved = spots[seed % spots.Count].ApplyTo(r.Now);
                    var analysis = session.Rebase(saved);
                    rebased++;
                    Assert.Same(saved, session.Now);
                    Assert.True(GuidanceRuleTests.Text(analysis) == GuidanceRuleTests.Text(RouteAnalysis.Of(session.Route, saved)),
                        $"seed {seed}, seats {seats}: the rebase's analysis differs from a plain one\n  {GuidanceRuleTests.Text(analysis)}\n  {GuidanceRuleTests.Text(RouteAnalysis.Of(session.Route, saved))}");
                    compared += AssertSameAsFresh(session, r, $"seed {seed}, seats {seats}, after rebase");
                    Assert.True(session.StillMatches(saved));
                }
        output.WriteLine($"{compared} spots compared after {rebased} rebases");
        Assert.True(compared > 300 && rebased > 10, $"too little reached: {compared} spots, {rebased} rebases");
    }
}
