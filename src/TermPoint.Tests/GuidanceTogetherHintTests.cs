using TermPoint.Services.Access;
using TermPoint.Services.Access.Guidance;
using Xunit;
using Xunit.Abstractions;

namespace TermPoint.Tests;

/// <summary>
/// The narrowing check's shortcut (<see cref="TogetherHint"/>: which pairs of sections can be together now, with a
/// proof slate each, reused in a timetable with some sections moved) must give exactly the facts a full search gives.
/// On seeded random timetables (<see cref="GuidanceRandom"/>), every second spot of every press, and the two moves of
/// every swap the judge finds: for each watch that covers a moved section, the facts with the hint equal the facts
/// without it, field by field, and the hint applies (it fits the moved timetable's search).
/// </summary>
public sealed class GuidanceTogetherHintTests(ITestOutputHelper output)
{
    /// <summary>The hint changes no fact on plain random timetables.</summary>
    [Fact]
    public void TheHint_GivesTheSameFacts_OnRandomTimetables() => Run(Enumerable.Range(1, 60), seats: false);

    /// <summary>The same on random timetables with seats (sized watches, ticked boxes: inside exposures are compared too).</summary>
    [Fact]
    public void TheHint_GivesTheSameFacts_OnSeatTimetables() => Run(Enumerable.Range(1, 30), seats: true);

    /// <summary>
    /// A record carried across a drop (<see cref="TogetherNow(SlateSearch, TogetherNow, IReadOnlySet{string})"/>) answers
    /// every pair exactly as a full search of the new timetable does. Every pair of every watch is asked before the drop
    /// (so every proof is there to be carried, wrongly or not), then for every spot of every press, the carried record
    /// is asked every pair again.
    /// </summary>
    [Fact]
    public void ACarriedRecord_AnswersEveryPairAsASearchWould()
    {
        int pairs = 0, drops = 0, lost = 0;
        foreach (int seed in Enumerable.Range(1, 40))
            foreach (var r in GuidanceRandom.Routes(seed))
                foreach (var w in r.Watches)
                {
                    var search0 = WatchSearch.Of(r.Now, w);
                    if (search0.Status != WatchStatus.Checked) continue;
                    var before = new TogetherNow(search0.Search);
                    var sections = search0.Candidates;
                    foreach (var a in sections)
                        foreach (var b in sections)
                            if (string.CompareOrdinal(a.Id, b.Id) < 0) before.ProofNow(a, b);
                    foreach (var press in r.Presses)
                        foreach (var spot in Placements.Of(press.Section, press.Meeting, press.Alone, r.Route.Grid))
                        {
                            var after = spot.ApplyTo(r.Now);
                            var search1 = WatchSearch.Of(after, w);
                            if (search1.Status != WatchStatus.Checked) continue;
                            var carried = new TogetherNow(search1.Search, before, new HashSet<string> { spot.SectionId });
                            var hint = carried.For([]);
                            drops++;
                            foreach (var a in search1.Candidates)
                                foreach (var b in search1.Candidates)
                                {
                                    if (string.CompareOrdinal(a.Id, b.Id) >= 0) continue;
                                    bool truth = search1.Search.ExistsWithAll([a, b]);
                                    if (search0.Search.ExistsWithAll([search0.Find(a.Id)!, search0.Find(b.Id)!]) && !truth) lost++;
                                    Assert.True(hint.Together(search1.Search, a, b) == truth,
                                        $"seed {seed}, watch {w.TagId}, {spot.SectionId} to {spot.Day}/{spot.StartMinutes}: pair {a.Id}+{b.Id} should be {truth}");
                                    pairs++;
                                }
                        }
                }
        output.WriteLine($"{pairs} pairs after {drops} drops; {lost} pairs no longer together after a drop");
        Assert.True(drops > 500 && lost > 50, $"too little reached: {pairs} pairs, {drops} drops, {lost} lost");
    }

    /// <summary>Compares the facts with and without the hint for the routes of some seeds.</summary>
    private void Run(IEnumerable<int> seeds, bool seats)
    {
        int compared = 0, withNarrowing = 0, swaps = 0;
        foreach (int seed in seeds)
            foreach (var r in GuidanceRandom.Routes(seed, seats))
            {
                var nows = new Dictionary<string, TogetherNow>(StringComparer.Ordinal);
                TogetherNow NowOf(AccessWatch w) =>
                    nows.TryGetValue(w.TagId, out var t) ? t : nows[w.TagId] = new TogetherNow(WatchSearch.Of(r.Now, w).Search);
                var cache = new SpotCache(r.Route, r.Now, r.Current);
                foreach (var press in r.Presses)
                {
                    var spots = Placements.Of(press.Section, press.Meeting, press.Alone, r.Route.Grid);
                    for (int i = 0; i < spots.Count; i += 2)
                    {
                        var spot = spots[i];
                        var states = new List<(AccessInputs After, string[] Moved)> { (spot.ApplyTo(r.Now), [spot.SectionId]) };
                        var verdict = SpotJudge.Judge(r.Route, r.Now, r.Current, spot, cache);
                        if (verdict.Swap is { } swap)
                        {
                            states.Add((spot.ApplyTo(r.Now, swap), [spot.SectionId, swap.SectionId]));
                            swaps++;
                        }
                        foreach (var (after, moved) in states)
                            foreach (var w in r.Watches)
                            {
                                if (!moved.Any(id => w.Covers(r.Now.Sections.First(s => s.Id == id)))) continue;
                                var atStart = r.Route.FactsAtStart(w);
                                var hint = NowOf(w).For(moved);
                                string at = $"seed {seed}, watch {w.TagId}, moved {string.Join("+", moved)} to {spot.Day}/{spot.StartMinutes}";
                                var search = WatchSearch.Of(after, w);
                                Assert.True(search.Status != WatchStatus.Checked || hint.Fits(search.Search), $"{at}: the hint does not fit");
                                var full = WatchFacts.Of(after, w, atStart);
                                var quick = WatchFacts.Of(after, w, atStart, hint);
                                Assert.True(GuidanceRuleTests.Text(full) == GuidanceRuleTests.Text(quick),
                                    $"{at}:\n  full:  {GuidanceRuleTests.Text(full)}\n  quick: {GuidanceRuleTests.Text(quick)}");
                                compared++;
                                if (full.Narrowings.Count > 0 || full.InsideExposures.Count > 0) withNarrowing++;
                            }
                    }
                }
            }
        output.WriteLine($"{(seats ? "seats" : "plain")}: {compared} facts compared, {withNarrowing} with narrowing or inside exposures, {swaps} swaps");
        Assert.True(compared > 1000 && withNarrowing > 50 && swaps > 0, $"too little reached: {compared} compared, {withNarrowing} with narrowing, {swaps} swaps");
    }
}
