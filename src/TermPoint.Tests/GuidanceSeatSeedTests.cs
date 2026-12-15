using System.Text.Json;
using TermPoint.Models;
using TermPoint.Services.Access;
using TermPoint.Services.Access.Guidance;
using Xunit;
using static TermPoint.Tests.AccessTestKit;

namespace TermPoint.Tests;

/// <summary>
/// The seat check's seeds (<see cref="SeatSeeds"/>): the slates a route's seat programs start from. A start never
/// changes an answer (the optimum, the statuses and the usable sections), a seed that is no longer a full slate is
/// dropped, the same inputs and seeds always give the very same facts (named sections included, also in parallel),
/// <see cref="SlateSearch.IsFullSlate"/> agrees with listing every slate, and the exposure finder's reuse of the
/// model's usable sections gives the findings the plain recomputation gives.
/// </summary>
public sealed class GuidanceSeatSeedTests
{
    /// <summary>The numbers and statuses of a seat check that must not depend on the start: everything but the named sections.</summary>
    private static List<(string Key, double Value)> Optimum(SeatFacts facts)
    {
        var list = new List<(string, double)>();
        foreach (var w in facts.Watches)
        {
            list.Add(($"watch {w.WatchId} {w.Status} {w.Cause} {w.GroupId} parts={w.CauseParts.Count} stranded={string.Join(",", w.StrandedIds)}", w.AloneShort));
        }
        foreach (var g in facts.Groups)
        {
            list.Add(($"group {g.GroupId} {string.Join(",", g.WatchIds)} short={g.ShortSections.Count > 0}", g.TogetherShort));
            list.Add(($"shared {g.GroupId}", g.SharedShort));
        }
        return list;
    }

    /// <summary>The usable sections of every part of every counted watch of a model.</summary>
    private static List<string> Usable(SeatModel model) =>
        model.Counted.SelectMany(w => w.Parts.Select(p =>
            $"{w.WatchId}/{p.Part.CourseId}/{p.Part.ComponentTypeId}: {string.Join(",", p.UsableIds)}")).ToList();

    /// <summary>Asserts that two seat checks agree on everything an optimum fixes.</summary>
    private static void AssertSameOptimum(SeatFacts expected, SeatFacts actual, string message)
    {
        var a = Optimum(expected);
        var b = Optimum(actual);
        Assert.True(a.Count == b.Count, message + ": different number of facts");
        for (int i = 0; i < a.Count; i++)
        {
            Assert.True(a[i].Key == b[i].Key, $"{message}: {a[i].Key} versus {b[i].Key}");
            Assert.True(Math.Abs(a[i].Value - b[i].Value) < 1e-6, $"{message}: {a[i].Key}: {a[i].Value} versus {b[i].Value}");
        }
    }

    /// <summary>
    /// Random seeds for some watches: slates taken from other states (possibly stale, possibly for sections that do not
    /// exist), shuffled, cut short, repeated, in the wrong order, and plain junk.
    /// </summary>
    private static SeatSeeds RandomSeeds(Random rng, IReadOnlyList<AccessWatch> watches, params SeatSeeds[] donors)
    {
        var byWatch = new Dictionary<string, IReadOnlyList<IReadOnlyList<string>>>(StringComparer.Ordinal);
        foreach (var watch in watches)
        {
            var pool = donors.SelectMany(d => d.For(watch.TagId)).ToList();
            var list = new List<IReadOnlyList<string>>();
            int count = rng.Next(0, 6);
            for (int k = 0; k < count; k++)
            {
                int kind = rng.Next(6);
                if (kind == 5 || pool.Count == 0) list.Add(["no such section"]);
                else
                {
                    var slate = pool[rng.Next(pool.Count)].ToList();
                    if (kind == 1) slate.Reverse();
                    else if (kind == 2 && slate.Count > 1) slate.RemoveAt(rng.Next(slate.Count));
                    else if (kind == 3) slate.Add(slate[0]);
                    list.Add(slate);
                }
            }
            if (pool.Count > 0 && rng.Next(2) == 0) list.Add(pool[0]);   // a repeat
            byWatch[watch.TagId] = list;
        }
        return new SeatSeeds(byWatch);
    }

    /// <summary>
    /// On random timetables with seats, every start gives the optimum of no start: the empty seeds, the timetable's
    /// own seeds, and random seeds (stale ones included). The status, shortages, causes and usable sections are the
    /// same; a seed that is still a full slate leads the start slates, in seed order, and one that is not is left out.
    /// </summary>
    [Fact]
    public void AnySeeds_GiveTheSameOptimum_AsNoSeeds()
    {
        int compared = 0, seededModels = 0, droppedSomething = 0;
        for (int seed = 1; seed <= 60; seed++)
        {
            var inputs = GuidanceRandom.Timetable(seed, seats: true);
            var watches = GuidanceRandom.Watches(seed, seats: true);
            var plain = SeatState.Of(inputs, watches);
            var baseModel = SeatModel.Build(inputs, watches);
            var other = SeatState.Of(GuidanceRandom.Timetable(seed + 1000, seats: true), GuidanceRandom.Watches(seed + 1000, seats: true));
            var rng = new Random(seed);
            var tries = new List<SeatSeeds> { SeatSeeds.Empty, plain.Seeds, other.Seeds };
            for (int k = 0; k < 4; k++) tries.Add(RandomSeeds(rng, watches, plain.Seeds, other.Seeds));

            foreach (var seeds in tries)
            {
                var model = SeatModel.Build(inputs, watches, seeds);
                var facts = SeatCheck.Check(model, null);
                AssertSameOptimum(plain.Seats, facts, $"seed {seed}");
                Assert.Equal(Usable(baseModel), Usable(model));
                compared++;

                foreach (var watch in model.Counted)
                {
                    var search = watch.Search.Search;
                    var kept = seeds.For(watch.WatchId).Where(search.IsFullSlate)
                        .Select(ids => string.Join(",", search.InGroupOrder(ids.Select(id => search.Candidate(id)!)).Select(x => x.Id)))
                        .Distinct(StringComparer.Ordinal).ToList();
                    var start = watch.StartSlates.Select(ids => string.Join(",", ids)).ToList();
                    Assert.Equal(kept, start.Take(kept.Count).ToList());
                    Assert.Equal(start.Count, start.Distinct(StringComparer.Ordinal).Count());
                    if (kept.Count > 0) seededModels++;
                    if (kept.Count < seeds.For(watch.WatchId).Count) droppedSomething++;
                }
            }
        }
        Assert.True(compared > 200);
        Assert.True(seededModels > 50, "seeds were used: " + seededModels);
        Assert.True(droppedSomething > 20, "stale or repeated seeds were met: " + droppedSomething);
    }

    /// <summary>
    /// The real use: a route's seeds, with a state a drop away. On random routes, the seat state of a timetable after
    /// moving a section to several spots, worked out from the route's seeds, has the optimum worked out without seeds.
    /// </summary>
    [Fact]
    public void RouteSeeds_GiveTheSameOptimum_InMovedStates()
    {
        int compared = 0;
        foreach (int seed in Enumerable.Range(1, 30))
            foreach (var r in GuidanceRandom.Routes(seed, seats: true))
            {
                var seeds = r.Route.Seeds;
                foreach (var press in r.Presses.Take(2))
                {
                    var section = r.Now.Sections.First(s => s.Id == press.Section.Id);
                    var spots = Placements.Of(section, press.Meeting, press.Alone, r.Route.Grid);
                    foreach (var spot in spots.Take(4))
                    {
                        var moved = spot.ApplyTo(r.Now);
                        var plain = SeatState.Of(moved, r.Route.AllWatches);
                        var seeded = SeatState.Of(moved, r.Route.AllWatches, null, seeds);
                        AssertSameOptimum(plain.Seats, seeded.Seats, $"seed {seed}");
                        Assert.Equal(Usable(SeatModel.Build(moved, r.Route.AllWatches)), Usable(SeatModel.Build(moved, r.Route.AllWatches, seeds)));
                        compared++;
                    }
                }
            }
        Assert.True(compared > 50, "compared " + compared);
    }

    /// <summary>
    /// The same inputs and seeds give the very same facts, the sections they name included, one run after another and
    /// on many threads at once; the seeds a state hands on are the same too.
    /// </summary>
    [Fact]
    public void TheSameInputsAndSeeds_GiveIdenticalFacts_AlsoInParallel()
    {
        string Json(SeatState s) => JsonSerializer.Serialize(s.Seats);
        string SeedText(SeatSeeds s, IReadOnlyList<AccessWatch> watches) =>
            string.Join("|", watches.Select(w => w.TagId + ":" + string.Join(";", s.For(w.TagId).Select(SeatCheck.SlateKey))));
        for (int seed = 1; seed <= 25; seed++)
        {
            var inputs = GuidanceRandom.Timetable(seed, seats: true);
            var watches = GuidanceRandom.Watches(seed, seats: true);
            var start = SeatState.Of(inputs, watches);
            Assert.Equal(SeedText(start.Seeds, watches), SeedText(SeatState.Of(inputs, watches).Seeds, watches));
            var moved = GuidanceRandom.Timetable(seed + 500, seats: true);
            var rng = new Random(seed);
            foreach (var seeds in new[] { start.Seeds, RandomSeeds(rng, watches, start.Seeds) })
            {
                foreach (var timetable in new[] { inputs, moved })
                {
                    string first = Json(SeatState.Of(timetable, watches, null, seeds));
                    Assert.Equal(first, Json(SeatState.Of(timetable, watches, null, seeds)));
                    var results = new string[6];
                    Parallel.For(0, results.Length, i => results[i] = Json(SeatState.Of(timetable, watches, null, seeds)));
                    Assert.All(results, text => Assert.Equal(first, text));
                    // With a memo shared by the threads, the first answer is the one everyone gets.
                    var memo = new SeatMemo();
                    Parallel.For(0, results.Length, i => results[i] = Json(SeatState.Of(timetable, watches, memo, seeds)));
                    Assert.All(results, text => Assert.Equal(first, text));
                }
            }
        }
    }

    /// <summary>
    /// <see cref="SlateSearch.IsFullSlate"/> against listing every slate: every way of picking one candidate per group, in
    /// any order, is a full slate exactly when the listing has it; both campus rules, and with a section freed. Ids
    /// that are not candidates, a group left empty or filled twice are never full slates.
    /// </summary>
    [Fact]
    public void IsFullSlate_MatchesTheListOfSlates()
    {
        int slates = 0, notSlates = 0;
        for (int seed = 1; seed <= 60; seed++)
        {
            var inputs = GuidanceRandom.Timetable(seed);
            foreach (bool oneCampus in new[] { true, false })
            {
                var groups = AnalyzeAll(inputs, multiCampus: !oneCampus).Groups;
                var plain = new SlateSearch(groups, oneCampus);
                var timed = groups.SelectMany(g => g.Candidates).Where(s => s.Schedule.Count > 0).ToList();
                foreach (var search in new[] { plain, timed.Count > 0 ? plain.WithFreed([timed[seed % timed.Count]]) : plain })
                {
                    var listed = search.List(20001);
                    if (listed.Count > 20000) continue;
                    var known = listed.Select(s => string.Join(",", s.Select(x => x.Id))).ToHashSet(StringComparer.Ordinal);
                    long product = groups.Aggregate(1L, (n, g) => n * Math.Max(1, g.Candidates.Count));
                    if (product > 20000) continue;
                    var rng = new Random(seed);
                    foreach (var picks in Product(groups.Select(g => g.Candidates.Select(s => s.Id).ToList()).ToList()))
                    {
                        bool expected = known.Contains(string.Join(",", picks));
                        var shown = picks.ToList();
                        if (rng.Next(2) == 0) shown.Reverse();
                        Assert.Equal(expected, search.IsFullSlate(shown));
                        if (expected) slates++; else notSlates++;
                    }
                    if (groups.Count > 0)
                    {
                        Assert.False(search.IsFullSlate(["no such section"]));
                        Assert.False(search.IsFullSlate([]));
                        var first = groups[0].Candidates[0].Id;
                        Assert.False(search.IsFullSlate(Enumerable.Repeat(first, groups.Count).ToList()));
                        if (listed.Count > 0)
                        {
                            var ids = listed[0].Select(x => x.Id).ToList();
                            Assert.False(search.IsFullSlate(ids.Append(ids[0]).ToList()));
                            if (ids.Count > 1) Assert.False(search.IsFullSlate(ids.Skip(1).ToList()));
                        }
                    }
                }
            }
        }
        Assert.True(slates > 100 && notSlates > 100, $"{slates} slates, {notSlates} others");
    }

    /// <summary>Every way of taking one item from each list.</summary>
    private static IEnumerable<List<string>> Product(IReadOnlyList<List<string>> lists)
    {
        IEnumerable<List<string>> acc = [[]];
        foreach (var list in lists) acc = acc.SelectMany(prefix => list.Select(x => prefix.Append(x).ToList())).ToList();
        return acc;
    }

    /// <summary>
    /// The exposure notes with the model's usable sections reused are the notes of the plain recomputation (every
    /// candidate asked of the search), on random timetables with seats, and the usable sections the model keeps are
    /// what the search says for every counted watch.
    /// </summary>
    [Fact]
    public void ExposureFindings_AreTheSame_WhenTheModelsUsableSectionsAreReused()
    {
        int findings = 0;
        for (int seed = 1; seed <= 150; seed++)
        {
            var inputs = GuidanceRandom.Timetable(seed, seats: true);
            var watches = GuidanceRandom.Watches(seed, seats: true);
            var model = SeatModel.Build(inputs, watches);
            foreach (var watch in model.Counted)
                foreach (var part in watch.Parts)
                {
                    var group = watch.Search.Groups.Single(g => g.CourseId == part.Part.CourseId && g.ComponentTypeId == part.Part.ComponentTypeId);
                    var byTheSearch = group.Candidates.Where(s => watch.Search.Search.ExistsWith(s)).Select(s => s.Id).Order(StringComparer.Ordinal);
                    Assert.Equal(byTheSearch, part.UsableIds);
                }
            var reused = OutsideExposureFinder.Find(inputs, watches, model, takeUsableFromModel: true);
            var plain = OutsideExposureFinder.Find(inputs, watches, model, takeUsableFromModel: false);
            Assert.Equal(JsonSerializer.Serialize(plain), JsonSerializer.Serialize(reused));
            findings += reused.Count;
        }
        Assert.True(findings > 10, "findings: " + findings);
    }
}
