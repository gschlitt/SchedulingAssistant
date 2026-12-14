using TermPoint.Models;
using TermPoint.Services.Access;
using TermPoint.Services.Access.Guidance;
using Xunit;
using Xunit.Abstractions;

namespace TermPoint.Tests;

/// <summary>
/// Layer 2 of the guidance engine's tests (charter, "How we'll know it's right"): on small seeded random timetables
/// (<see cref="GuidanceRandom"/>) the fast engine (<see cref="SpotJudge"/>, with its caches, pruning and shortcuts) must
/// agree with <see cref="GuidanceOracle"/>, which lists every slate, makes the move and works everything out again for
/// every watch of the route. For every spot tried the verdict must pass <see cref="VerdictCheck"/> and agree with the
/// oracle on what it fixes, the harms it names (registration risk apart), whether it improves access, which watches it
/// could not check, and its rank. A missed "One more move" is allowed (it is a hint); a false claim is not.
/// </summary>
public sealed class GuidanceOracleTests(ITestOutputHelper output)
{
    /// <summary>The harm kinds that rest on a watch's times (an oracle skip of the watch leaves them out on both sides).</summary>
    private static readonly HarmKind[] TimeKinds =
        [HarmKind.NoFullSlate, HarmKind.Stranded, HarmKind.MoreMoves, HarmKind.EveryFixStranded, HarmKind.Narrowing];

    /// <summary>What the runs saw, so a test can see the oracle was exercised and report the counts.</summary>
    private sealed class Tally
    {
        /// <summary>Spots judged.</summary>
        public int Spots;

        /// <summary>Spots whose rank was not checked because the oracle skipped something (counted, never silent).</summary>
        public int SkippedSpots;

        /// <summary>Spots where the oracle skipped a watch's every-fix (more than 200 plans).</summary>
        public int OverflowSpots;

        /// <summary>Seatings too large to brute-force within the budget.</summary>
        public int SeatSkips;

        /// <summary>Spots ranked Swap whose swap state the oracle did not find unclean.</summary>
        public int SwapsConfirmed;

        /// <summary>Spots ranked One more move whose further move the oracle confirmed clean.</summary>
        public int FurtherMoves;

        /// <summary>Spots where the verdict said Improved.</summary>
        public int Improved;

        /// <summary>Spots where the facts of the spot's timetable were compared with the engine's.</summary>
        public int FactsCompared;

        /// <summary>Rank counts.</summary>
        public Dictionary<SpotRank, int> Ranks { get; } = [];

        /// <summary>Harm counts by kind (seat shortages split into alone and shared).</summary>
        public Dictionary<string, int> Harms { get; } = [];

        /// <summary>Adds a harm's kind to the counts.</summary>
        /// <param name="harm">The harm.</param>
        public void Add(Harm harm)
        {
            string key = harm.Kind == HarmKind.SeatShortage
                ? (harm.Cause == ShortCause.Shared ? "SeatShortage (shared)" : "SeatShortage (alone)")
                : harm.Kind.ToString();
            Harms[key] = Harms.GetValueOrDefault(key) + 1;
        }

        /// <summary>The counts as one line.</summary>
        /// <returns>The text.</returns>
        public override string ToString() =>
            $"{Spots} spots; ranks {string.Join(", ", Ranks.OrderBy(kv => kv.Key).Select(kv => $"{kv.Key} {kv.Value}"))}; " +
            $"harms {string.Join(", ", Harms.OrderBy(kv => kv.Key, StringComparer.Ordinal).Select(kv => $"{kv.Key} {kv.Value}"))}; " +
            $"swaps confirmed {SwapsConfirmed}, confirmed further moves {FurtherMoves}, improved {Improved}, facts compared {FactsCompared}; " +
            $"skipped: {SkippedSpots} spots ({OverflowSpots} with more than 200 plans), {SeatSkips} seatings over budget";
    }

    /// <summary>A harm written as text for a failure message.</summary>
    private static string Text(Harm h) =>
        $"{h.Kind}|{h.WatchId}|{string.Join(",", h.SectionIds)}|{h.ResourceId}|{h.MovesWas}>{h.MovesNow}|seats {h.SeatsWas}>{h.SeatsNow}|{(h.Cause == ShortCause.Shared ? "shared" : "")}|{string.Join(",", h.WithWatchIds ?? [])}";

    /// <summary>The oracle's evaluation written as text for a failure message.</summary>
    private static string Text(OracleEval e) =>
        $"fixes {e.Fixes?.ToString() ?? "unknown"}, harms [{string.Join("; ", e.Harms.Select(Text))}], clashes {e.ClashCount}, improved {e.Improved}, " +
        $"anyChecked {e.AnyChecked}, not checked [{string.Join(",", e.NotCheckedMoved)}], skipped watches [{string.Join(",", e.SkippedWatchIds)}], " +
        $"seats skipped {e.SeatsSkipped}";

    /// <summary>Whether an engine harm and an oracle harm are the same (seat shortages on kind, watch, seats and group mates only; the rest field by field).</summary>
    private static bool Same(Harm engine, Harm oracle) =>
        engine.Kind == HarmKind.SeatShortage
            ? oracle.Kind == HarmKind.SeatShortage && engine.WatchId == oracle.WatchId && engine.SeatsWas == oracle.SeatsWas
                && engine.SeatsNow == oracle.SeatsNow && (engine.WithWatchIds ?? []).SequenceEqual(oracle.WithWatchIds ?? [])
            : engine.SameAs(oracle);

    /// <summary>Whether two narrowing findings are the same, field by field.</summary>
    private static bool SameFinding(NarrowingFinding a, NarrowingFinding b) =>
        a.Narrowed == b.Narrowed && a.Reached == b.Reached && a.SisterCount == b.SisterCount && a.ReachedPartSize == b.ReachedPartSize
        && a.Seats == b.Seats && a.SectionIds.SequenceEqual(b.SectionIds) && a.ReachIds.SequenceEqual(b.ReachIds)
        && a.OutOfReachIds.SequenceEqual(b.OutOfReachIds) && Math.Abs(a.Shortfall - b.Shortfall) < 1e-9;

    /// <summary>
    /// Compares two harm lists as multisets.
    /// </summary>
    /// <param name="engine">The engine's harms.</param>
    /// <param name="oracle">The oracle's harms.</param>
    /// <returns>The engine's harms the oracle lacks, and the oracle's the engine lacks.</returns>
    private static (List<Harm> OnlyEngine, List<Harm> OnlyOracle) Diff(IEnumerable<Harm> engine, IEnumerable<Harm> oracle)
    {
        var rest = oracle.ToList();
        var onlyEngine = new List<Harm>();
        foreach (var h in engine)
        {
            int at = rest.FindIndex(o => Same(h, o));
            if (at < 0) onlyEngine.Add(h);
            else rest.RemoveAt(at);
        }
        return (onlyEngine, rest);
    }

    /// <summary>
    /// Compares the engine's facts of a watch in a timetable with the oracle's (skipped when the oracle's are not exact):
    /// status, full slate, stranded, moves, every-fix, narrowings and trapped pairings. Returns what differs.
    /// </summary>
    /// <param name="engine">The engine's facts.</param>
    /// <param name="oracle">The oracle's facts.</param>
    /// <returns>A description of the first difference; null when they agree (or the oracle's are not exact).</returns>
    private static string? FactsDiffer(WatchFacts engine, OracleFacts oracle)
    {
        if (engine.Status != oracle.Status) return $"status {engine.Status} vs {oracle.Status}";
        if (engine.Status != WatchStatus.Checked) return null;
        if (engine.HasFullSlate != oracle.HasFullSlate) return $"full slate {engine.HasFullSlate} vs {oracle.HasFullSlate}";
        if (!engine.StrandedIds.SetEquals(oracle.Stranded)) return $"stranded [{string.Join(",", engine.StrandedIds)}] vs [{string.Join(",", oracle.Stranded)}]";
        if (engine.MovesNeeded != oracle.Moves) return $"moves {engine.MovesNeeded} vs {oracle.Moves}";
        if (oracle.EveryFix is not null && !engine.EveryFixStrandedIds.SetEquals(oracle.EveryFix))
            return $"every-fix [{string.Join(",", engine.EveryFixStrandedIds)}] vs [{string.Join(",", oracle.EveryFix)}]";
        if (!oracle.Exact) return null;
        if (engine.Narrowings.Count != oracle.Narrowings.Count
            || engine.Narrowings.Zip(oracle.Narrowings).Any(p => !SameFinding(p.First, p.Second)))
            return $"narrowings {engine.Narrowings.Count} vs {oracle.Narrowings.Count}";
        var trapped = engine.InsideExposures.SelectMany(x => x.TrappedKeys()).ToHashSet(StringComparer.Ordinal);
        if (!trapped.SetEquals(oracle.Trapped)) return $"trapped [{string.Join(",", trapped)}] vs [{string.Join(",", oracle.Trapped)}]";
        return null;
    }

    /// <summary>
    /// Judges every spot (or every <paramref name="stride"/>th) of every press of a route with one shared cache, checks
    /// that the verdict passes <see cref="VerdictCheck"/> and agrees with the oracle (see the class remarks), and counts
    /// what it saw.
    /// </summary>
    /// <param name="r">The route.</param>
    /// <param name="stride">Every how many spots to try.</param>
    /// <param name="tally">The counts.</param>
    private static void CheckRoute(GuidanceRandomRoute r, int stride, Tally tally)
    {
        var cache = new SpotCache(r.Route, r.Now, r.Current);
        var oracle = new GuidanceOracleRoute(r.Route, r.Now, r.Current);
        foreach (var w in oracle.Watches)
        {
            string? start = FactsDiffer(r.Route.FactsAtStart(w), oracle.StartFacts(w));
            Assert.True(start is null, $"seed {r.Seed}, route from {r.Current.Kind}: facts of watch {w.TagId} at the start differ: {start}");
        }
        foreach (var (section, meeting, alone) in r.Presses)
        {
            var spots = Placements.Of(section, meeting, alone, r.Route.Grid);
            for (int i = 0; i < spots.Count; i += stride)
                CheckSpot(r, oracle, cache, section, meeting, alone, spots[i], tally);
        }
        tally.SeatSkips += oracle.SeatSkips;
    }

    /// <summary>Judges one spot and compares the verdict with the oracle (see <see cref="CheckRoute"/>).</summary>
    private static void CheckSpot(GuidanceRandomRoute r, GuidanceOracleRoute oracle, SpotCache cache, Section section, int meeting,
        bool alone, Spot spot, Tally tally)
    {
        var verdict = SpotJudge.Judge(r.Route, r.Now, r.Current, spot, cache);
        tally.Spots++;
        tally.Ranks[verdict.Rank] = tally.Ranks.GetValueOrDefault(verdict.Rank) + 1;
        foreach (var h in verdict.Harms) tally.Add(h);
        if (verdict.Improved) tally.Improved++;

        var after = spot.ApplyTo(r.Now, verdict.Swap);
        var moved = new List<string> { spot.SectionId };
        if (verdict.Swap is not null) moved.Add(verdict.Swap.SectionId);
        var oracleEval = oracle.Evaluate(after, moved);
        var spotEval = verdict.Swap is null ? oracleEval : oracle.Evaluate(spot.ApplyTo(r.Now), [spot.SectionId]);

        string at = $"seed {r.Seed}, route from {r.Current.Kind}, press {section.Id}#{meeting} alone {alone}, spot {spot.Day}/{spot.StartMinutes}";
        void Fail(string what) => Assert.Fail($"{at}: {what}\n  verdict: {GuidanceSpotTests.Describe(verdict)}\n  oracle (verdict's timetable): {Text(oracleEval)}" +
            (verdict.Swap is null ? "" : $"\n  oracle (spot alone): {Text(spotEval)}"));

        var disagreements = VerdictCheck.Check(r.Route, r.Now, after, r.Current, verdict, moved);
        if (disagreements.Count > 0) Fail($"the promise failed ({string.Join(", ", disagreements.Select(d => d.Kind))})");

        if (oracleEval.SkippedWatchIds.Count > 0) tally.OverflowSpots++;
        if (oracleEval.Uncertain || spotEval.Uncertain) tally.SkippedSpots++;
        CheckFacts(r, oracle, after, moved, Fail, tally);

        // (a) fixes
        if (oracleEval.Fixes is bool fixes && fixes != verdict.Fixes) Fail($"fixes: verdict {verdict.Fixes}, oracle {fixes}");

        // (b) harms, as a multiset over every watch (registration risk apart; skipped watches' time harms left out both sides)
        bool Skipped(Harm h) => h.WatchId is not null && TimeKinds.Contains(h.Kind) && oracleEval.SkippedWatchIds.Contains(h.WatchId);
        var engineHarms = verdict.Harms.Where(h => h.Kind != HarmKind.RegistrationRisk && !Skipped(h)
            && !(oracleEval.SeatsSkipped && h.Kind == HarmKind.SeatShortage)).ToList();
        var oracleHarms = oracleEval.Harms.Where(h => !Skipped(h)).ToList();
        var (onlyEngine, onlyOracle) = Diff(engineHarms, oracleHarms);
        if (onlyEngine.Count + onlyOracle.Count > 0)
            Fail($"harms differ: only the verdict has [{string.Join("; ", onlyEngine.Select(Text))}], only the oracle has [{string.Join("; ", onlyOracle.Select(Text))}]");

        // (c) improved: what the oracle finds must be there; the verdict may say more only through registration risk (a ticked watch)
        if (oracleEval.Improved && !verdict.Improved) Fail("the oracle finds the timetable improved, the verdict does not");
        if (!oracleEval.Improved && verdict.Improved && !oracle.HasTickedWatch && !oracleEval.Uncertain)
            Fail("the verdict says improved, the oracle finds nothing better and the route has no ticked watch");

        // (d) every watch covering a moved section that the oracle finds not checked is listed
        foreach (var id in oracleEval.NotCheckedMoved)
            if (!verdict.UncheckedWatchIds.Contains(id)) Fail($"watch {id} is not checked but not listed");

        CheckRank(r, oracle, spot, verdict, spotEval, tally, Fail);
    }

    /// <summary>
    /// Compares the engine's facts with the oracle's for every watch that covers a moved section, in the timetable after
    /// the drop (a diagnosis: a disagreement here names the fact that went wrong before any harm is compared).
    /// </summary>
    private static void CheckFacts(GuidanceRandomRoute r, GuidanceOracleRoute oracle, AccessInputs after, List<string> moved,
        Action<string> fail, Tally tally)
    {
        var movedSections = moved.Select(id => r.Now.Sections.First(s => s.Id == id)).ToList();
        foreach (var w in oracle.Watches.Where(w => movedSections.Any(w.Covers)))
        {
            var theirs = WatchFacts.Of(after, w, r.Route.FactsAtStart(w));
            string? diff = FactsDiffer(theirs, oracle.FactsIn(after, w));
            tally.FactsCompared++;
            if (diff is not null) fail($"facts of watch {w.TagId} differ: {diff}");
        }
    }

    /// <summary>
    /// The rank checks (e): the rank is what the oracle's facts say SpotJudge's documentation promises. Solved exactly when
    /// the problem is fixed and nothing is harmed (and some judged watch was checked); Worse, Fixes with new problems and
    /// Harms nothing fit the fix, the harms and the clashes; a Swap's state is clean and, whenever the oracle finds a
    /// clean partner and the spot is not Solved, the rank is Swap; a One more move's state is clean. Registration risk is
    /// not modelled, so the exact checks need a route with no ticked watch, or a verdict whose own harms (the spot's)
    /// include them.
    /// </summary>
    private static void CheckRank(GuidanceRandomRoute r, GuidanceOracleRoute oracle, Spot spot, SpotVerdict verdict, OracleEval spotEval,
        Tally tally, Action<string> fail)
    {
        bool ticked = oracle.HasTickedWatch;
        if (verdict.Rank == SpotRank.Swap)
        {
            var swap = verdict.Swap!;
            var after = spot.ApplyTo(r.Now, swap);
            if (oracle.IsClean(after, [spot.SectionId, swap.SectionId], spot.SectionId) == false) fail("rank Swap, but the oracle finds the swap state not clean");
            if (!verdict.Fixes || verdict.Harms.Count > 0) fail("rank Swap, but the verdict does not say it fixes with no harm");
            if (!ticked && !spotEval.Uncertain && spotEval.Fixes is true && spotEval.Harms.Count == 0 && spotEval.AnyChecked)
                fail("rank Swap, but the spot alone is Solved");
            if (!ticked && !spotEval.Uncertain && !spotEval.AnyChecked) fail("rank Swap, but no judged watch is checked");
            tally.SwapsConfirmed++;
            return;
        }

        if (verdict.Rank == SpotRank.OneMoreMove)
        {
            var further = verdict.FurtherMove!;
            var state = further.ApplyTo(spot.ApplyTo(r.Now));
            if (oracle.IsClean(state, [spot.SectionId, further.SectionId], spot.SectionId) == false)
                fail("rank OneMoreMove, but the oracle finds the further move's state not clean");
            if (spotEval.ClashCount > 0) fail("rank OneMoreMove, but the spot adds a clash");
            tally.FurtherMoves++;
        }

        if (spotEval.Uncertain || spotEval.Fixes is not bool fixes) return;
        int risk = verdict.Harms.Count(h => h.Kind == HarmKind.RegistrationRisk);
        int total = spotEval.Harms.Count + risk;
        bool anyChecked = spotEval.AnyChecked || risk > 0;
        if (!anyChecked)
        {
            var expected = spotEval.ClashCount > 0 ? (fixes ? SpotRank.FixesWithNewProblems : SpotRank.Worse) : SpotRank.NotChecked;
            if (verdict.Rank != expected) fail($"no judged watch is checked: the rank should be {expected}");
            return;
        }
        if (fixes && total == 0)
        {
            if (verdict.Rank != SpotRank.Solved) fail("fixes and harms nothing: the rank should be Solved");
            return;
        }
        switch (verdict.Rank)
        {
            case SpotRank.Solved: fail("rank Solved, but the oracle finds a harm or no fix"); break;
            case SpotRank.NotChecked: fail("rank NotChecked, but a judged watch is checked"); break;
            case SpotRank.FixesWithNewProblems when !(fixes && total > 0): fail("rank FixesWithNewProblems needs a fix and a harm"); break;
            case SpotRank.Worse when !(!fixes && total > 0): fail("rank Worse needs no fix and a harm"); break;
            case SpotRank.HarmsNothing when !(!fixes && total == 0): fail("rank HarmsNothing needs no fix and no harm"); break;
        }
        if (!ticked)
        {
            var (partner, _) = oracle.FindCleanSwap(spot);
            if (partner is not null) fail($"the oracle finds a clean swap with {partner.SectionId}; the rank should be Swap");
        }
    }

    /// <summary>Runs the routes of some seeds and returns what they showed, with the time.</summary>
    private Tally Run(IEnumerable<int> seeds, bool seats, int stride)
    {
        var tally = new Tally();
        var clock = System.Diagnostics.Stopwatch.StartNew();
        int routes = 0;
        foreach (int seed in seeds)
        {
            var before = clock.Elapsed;
            int spotsBefore = tally.Spots;
            foreach (var r in GuidanceRandom.Routes(seed, seats))
            {
                routes++;
                CheckRoute(r, stride, tally);
            }
            output.WriteLine($"  seed {seed}: {tally.Spots - spotsBefore} spots in {(clock.Elapsed - before).TotalSeconds:F1}s, seat shortages so far " +
                $"{tally.Harms.GetValueOrDefault("SeatShortage (alone)")}/{tally.Harms.GetValueOrDefault("SeatShortage (shared)")}");
        }
        clock.Stop();
        output.WriteLine($"{(seats ? "seats" : "plain")}: {routes} routes in {clock.Elapsed.TotalSeconds:F1}s (stride {stride}): {tally}");
        return tally;
    }

    /// <summary>
    /// On seeded random timetables with no seats, every spot tried gets a verdict the oracle agrees with (fixes, harms,
    /// improved, not-checked, rank, swaps and further moves). The runs must reach every rank but NotChecked and every
    /// harm kind that does not need seats, and some swaps and further moves.
    /// </summary>
    [Fact]
    public void Verdicts_AgreeWithTheOracle_OnRandomTimetables()
    {
        var tally = Run(Enumerable.Range(1, PlainSeeds), seats: false, PlainStride);
        AssertReached(tally, ranks: true,
            "NoFullSlate", "Stranded", "MoreMoves", "EveryFixStranded", "Narrowing", "InstructorClash", "RoomClash");
    }

    /// <summary>
    /// The same on seeded random timetables with tiny caps, sized watches and ticked boxes: seat shortages (alone and
    /// shared, by brute force over whole students) must agree too, and registration risk is left to
    /// <see cref="VerdictCheck"/>, which runs on every spot.
    /// </summary>
    [Fact]
    public void Verdicts_AgreeWithTheOracle_OnRandomTimetables_WithSeats()
    {
        var tally = Run(SeatSeeds, seats: true, SeatStride);
        AssertReached(tally, ranks: false, "SeatShortage (alone)", "SeatShortage (shared)");
    }

    /// <summary>How many seeds the plain run covers (1 to this).</summary>
    private const int PlainSeeds = 100;

    /// <summary>Every how many spots the plain run judges.</summary>
    private const int PlainStride = 2;

    /// <summary>
    /// The seeds of the seat run: the first nine for variety, and the others because their timetables are the ones, among
    /// the first 60, whose spots add seat shortages alone and shared (the rest rarely do, and brute-forcing whole
    /// students is the slow part of the run).
    /// </summary>
    private static readonly int[] SeatSeeds = [1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 15, 16, 20, 25, 31, 36, 37, 51, 52, 53, 60];

    /// <summary>Every how many spots the seat run judges.</summary>
    private const int SeatStride = 2;

    /// <summary>Asserts a run reached what it must: ranks, harm kinds, swaps and further moves.</summary>
    private static void AssertReached(Tally tally, bool ranks, params string[] harmKinds)
    {
        if (ranks)
            foreach (var rank in Enum.GetValues<SpotRank>().Where(k => k != SpotRank.NotChecked))
                Assert.True(tally.Ranks.GetValueOrDefault(rank) > 0, $"no spot was ranked {rank}: {tally}");
        foreach (var kind in harmKinds)
            Assert.True(tally.Harms.GetValueOrDefault(kind) > 0, $"no verdict had a {kind} harm: {tally}");
        Assert.True(tally.Ranks.GetValueOrDefault(SpotRank.Swap) > 0 && tally.FurtherMoves > 0, $"no swap or no further move: {tally}");
    }
}
