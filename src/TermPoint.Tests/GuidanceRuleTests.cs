using TermPoint.Models;
using TermPoint.Services.Access;
using TermPoint.Services.Access.Guidance;
using Xunit;
using Xunit.Abstractions;
using static TermPoint.Tests.GuidanceKit;

namespace TermPoint.Tests;

/// <summary>
/// Layer 3 of the guidance engine's tests (charter, "How we'll know it's right"): rules that must hold on every
/// timetable, checked on the seeded random routes of <see cref="GuidanceRandom"/>. Undo restores exactly; judging never
/// changes the timetable; a Solved or Swap spot leaves no new problem; un-stranding a section never harms its watch;
/// the order spots are worked out in changes nothing; renaming the sections, shifting every meeting by an hour and
/// rotating the weekdays change nothing. A failure names the seed, route, press and spot and prints both verdicts.
/// </summary>
public sealed class GuidanceRuleTests(ITestOutputHelper output)
{
    /// <summary>The plain seeds (no seats) the rules run on.</summary>
    private static readonly int[] PlainSeeds = Enumerable.Range(1, 30).ToArray();

    /// <summary>The seat seeds: the first few for variety, and some whose spots add seat shortages (see <see cref="GuidanceOracleTests"/>).</summary>
    private static readonly int[] SeatSeeds = [1, 2, 3, 4, 10, 15, 16, 20, 25, 36, 37, 51];

    /// <summary>Every how many spots the rules judge.</summary>
    private const int Stride = 3;

    /// <summary>The routes of some seeds.</summary>
    private static IEnumerable<GuidanceRandomRoute> RoutesOf(IEnumerable<int> seeds, bool seats) =>
        seeds.SelectMany(s => GuidanceRandom.Routes(s, seats));

    /// <summary>One spot of a route's presses, with its press.</summary>
    private sealed record PressSpot(GuidancePress Press, Spot Spot);

    /// <summary>Every <paramref name="stride"/>th spot of every press of a route.</summary>
    private static IEnumerable<PressSpot> Spots(GuidanceRandomRoute r, int stride)
    {
        foreach (var press in r.Presses)
        {
            var spots = Placements.Of(press.Section, press.Meeting, press.Alone, r.Route.Grid);
            for (int i = 0; i < spots.Count; i += stride) yield return new PressSpot(press, spots[i]);
        }
    }

    /// <summary>Where a failure happened, for its message.</summary>
    private static string At(GuidanceRandomRoute r, PressSpot p) =>
        $"seed {r.Seed}, route from {r.Current.Kind}, press {p.Press.Section.Id}#{p.Press.Meeting} alone {p.Press.Alone}, spot {p.Spot.Day}/{p.Spot.StartMinutes}";

    /// <summary>Fails the test with a message.</summary>
    private static void Fail(string message) => Assert.Fail(message);

    // ---- Text forms, so two results can be compared whole ----

    /// <summary>Ids mapped and sorted ordinally, joined (a set written as text).</summary>
    private static string Ids(IEnumerable<string>? ids, Func<string, string> map) =>
        string.Join(",", (ids ?? []).Select(map).Order(StringComparer.Ordinal));

    /// <summary>A narrowing finding as text.</summary>
    private static string Text(NarrowingFinding n, Func<string, string> map) =>
        $"{n.Narrowed}/{n.Reached}/{n.SisterCount}/{n.ReachedPartSize}/{n.Seats}/{Ids(n.SectionIds, map)}/{Ids(n.ReachIds, map)}/{Ids(n.OutOfReachIds, map)}/{n.Shortfall:R}";

    /// <summary>A harm as text (section ids mapped; the lists of ids are sets).</summary>
    private static string Text(Harm h, Func<string, string> map) =>
        $"{h.Kind}|{h.WatchId}|{Ids(h.SectionIds, map)}|{h.ResourceId}|{h.MovesWas}|{h.MovesNow}|{h.Basis}|{h.Cause}|{h.SeatsWas}|{h.SeatsNow}|" +
        $"{string.Join(",", h.WithWatchIds ?? [])}|{h.RiskWas:R}|{h.RiskNow:R}|{h.Cohort}|{(h.Narrowing is { } n ? Text(n, map) : "")}";

    /// <summary>An exposure note as text.</summary>
    private static string Text(ExposureFinding f, Func<string, string> map) =>
        $"{f.WatchId}/{f.CourseId}/{f.ComponentTypeId}/{Ids(f.SectionIds, map)}/{string.Join(",", f.ExposedToWatchIds)}/{f.BySeats}/{f.ExposedToOutsideStudents}/{Ids(f.NeededByIds, map)}/{Ids(f.OpenToIds, map)}";

    /// <summary>A watch's facts as text, every field.</summary>
    private static string Text(WatchFacts f) =>
        $"{f.WatchId}|{f.Status}|{f.HasFullSlate}|{Ids(f.StrandedIds, x => x)}|{f.MovesNeeded}|{Ids(f.EveryFixStrandedIds, x => x)}|" +
        string.Join(";", f.Narrowings.Select(n => Text(n, x => x))) + "|" +
        string.Join(";", f.InsideExposures.Select(x => $"{x.Needy}/{x.Offered}/{string.Join(",", x.GroupIds)}/{string.Join(",", x.OptionIds)}/{string.Join(",", x.OutsiderIds)}/" +
            string.Join(",", x.TrappedPairs.Select(p => p.OutsiderId + ">" + p.OptionId))));

    /// <summary>A problem as text.</summary>
    private static string Text(RouteProblem p) =>
        $"{p.Kind}|{p.WatchId}|{string.Join(",", p.SectionIds)}|{string.Join(",", p.Options)}|{p.Day}|{p.StartMinutes}|{p.MovesNeeded}|{p.Cause}|" +
        $"{string.Join(",", p.WithWatchIds ?? [])}|{(p.Narrowing is { } n ? Text(n, x => x) : "")}";

    /// <summary>A seat state as text: seats, groups, outside students, typical signups and exposure notes.</summary>
    private static string Text(SeatState s) =>
        string.Join(";", s.Seats.Watches.Select(w => $"{w.WatchId}|{w.Status}|{w.Students}|{w.AloneShort:R}|{w.Cause}|{string.Join(",", w.StrandedIds)}|{string.Join(",", w.CauseSections)}|{w.GroupId}"))
        + "#" + string.Join(";", s.Seats.Groups.Select(g => $"{g.GroupId}|{string.Join(",", g.WatchIds)}|{g.TogetherShort:R}|{g.SharedShort:R}|" +
            string.Join(",", g.ShortSections.Select(x => $"{x.SectionId}:{x.Extra:R}"))))
        + "#" + string.Join(";", s.Seats.Outside.Select(o => $"{o.CourseId}|{o.ComponentTypeId}|{o.Students}|{string.Join(",", o.SectionIds)}"))
        + "#" + string.Join(";", s.Signups.Select(x => $"{x.WatchId}|{x.Status}|{x.Basis}|{x.Cohort}|{x.Mean:R}|{x.BadYear}"))
        + "#" + string.Join(";", s.Exposures.Select(e => Text(e, x => x)));

    /// <summary>A route analysis as text.</summary>
    private static string Text(RouteAnalysis a) =>
        $"{string.Join(",", a.Checked.Select(w => w.TagId))}|{string.Join(";", a.WorseThanStart.OrderBy(kv => kv.Key, StringComparer.Ordinal).Select(kv => kv.Key + "=" + string.Join("/", kv.Value.Select(h => Text(h, x => x)))))}|" +
        $"{string.Join(";", a.WorseProblems.Select(Text))}|{a.RootFixed}|{(a.Current is null ? "-" : Text(a.Current))}|{a.AtFinish}";

    /// <summary>
    /// Every fact of a timetable that undo must restore, as text: each route watch's facts (with and without the route's
    /// start facts), the seat state on seat timetables, each watch's problems, and the route's analysis.
    /// </summary>
    private static string Everything(GuidanceRandomRoute r, AccessInputs inputs, bool seats)
    {
        var lines = new List<string>();
        var seatState = seats ? SeatState.Of(inputs, r.Watches) : null;
        foreach (var w in r.Route.AllWatches)
        {
            lines.Add("facts " + Text(WatchFacts.Of(inputs, w)));
            lines.Add("facts-from-start " + Text(WatchFacts.Of(inputs, w, r.Route.FactsAtStart(w))));
        }
        foreach (var w in r.Watches)
            foreach (var p in seatState is null ? WatchProblems.Of(inputs, w) : WatchProblems.Of(inputs, w, seatState, r.Watches))
                lines.Add("problem " + Text(p));
        if (seats) lines.Add("seats " + Text(SeatState.Of(inputs, r.Route.AllWatches)));
        lines.Add("analysis " + Text(RouteAnalysis.Of(r.Route, inputs)));
        return string.Join("\n", lines);
    }

    /// <summary>
    /// Every section's meetings (day, start, length, weeks, room, types), instructors, campus, capacity, tags and
    /// permits, as text: what judging must never change.
    /// </summary>
    private static string Snapshot(AccessInputs inputs) =>
        string.Join("\n", inputs.Sections.Select(s =>
            $"{s.Id}|{s.CourseId}|{s.SectionTypeId}|{s.CampusId}|{s.Capacity}|{string.Join(",", s.TagIds)}|{string.Join(",", s.InstructorIds)}|" +
            $"{string.Join(",", s.PermittedOverlaps.Select(p => p.SectionId).Order(StringComparer.Ordinal))}|{Spot.KeyOf(s.Schedule)}"));

    // ---- 1. Undo restores exactly ----

    /// <summary>
    /// Applying a spot (with its swap partner) and putting the moved sections' originals back restores everything: each
    /// watch's facts, the seat state, every watch's problems and the route analysis equal those now, and every spot of
    /// the press is judged the same on the restored timetable as on the one now. Judging never changes the timetable.
    /// </summary>
    [Fact]
    public void Undo_RestoresEverything_AndJudgingNeverChangesTheTimetable() => RunUndo(false);

    /// <summary>The undo rule on seat timetables (seat state, seat problems and typical signups included).</summary>
    [Fact]
    public void Undo_RestoresEverything_OnSeatTimetables() => RunUndo(true);

    /// <summary>Runs the undo rule over a set of routes (see <see cref="Undo_RestoresEverything_AndJudgingNeverChangesTheTimetable"/>).</summary>
    private void RunUndo(bool seats)
    {
        var clock = System.Diagnostics.Stopwatch.StartNew();
        int checkedSpots = 0, pressesRejudged = 0;
        foreach (var r in RoutesOf(seats ? SeatSeeds : PlainSeeds, seats))
        {
            string before = Snapshot(r.Now);
            string baseline = Everything(r, r.Now, seats);
            var cache = new SpotCache(r.Route, r.Now, r.Current);
            int n = 0;
            foreach (var p in Spots(r, Stride * 5))
            {
                var verdict = SpotJudge.Judge(r.Route, r.Now, r.Current, p.Spot, cache);
                var after = p.Spot.ApplyTo(r.Now, verdict.Swap);
                var originals = new List<Section> { r.Now.Sections.First(s => s.Id == p.Spot.SectionId) };
                if (verdict.Swap is not null) originals.Add(r.Now.Sections.First(s => s.Id == verdict.Swap.SectionId));
                var restored = Spot.Lay(after, originals);
                checkedSpots++;
                string again = Everything(r, restored, seats);
                if (again != baseline)
                {
                    var a = baseline.Split('\n');
                    var b = again.Split('\n');
                    int at = Enumerable.Range(0, Math.Min(a.Length, b.Length)).FirstOrDefault(i => a[i] != b[i], -1);
                    Fail($"{At(r, p)}: after undo, the facts differ.\n  now:      {(at >= 0 ? a[at] : "(length)")}\n  restored: {(at >= 0 ? b[at] : "(length)")}\n  verdict: {GuidanceSpotTests.Describe(verdict)}");
                }
                if (n++ % 8 != 0) continue;
                pressesRejudged++;
                var freshCache = new SpotCache(r.Route, restored, r.Current);
                foreach (var spot in Placements.Of(p.Press.Section, p.Press.Meeting, p.Press.Alone, r.Route.Grid))
                {
                    string expected = GuidanceSpotTests.Describe(SpotJudge.Judge(r.Route, r.Now, r.Current, spot, cache));
                    string got = GuidanceSpotTests.Describe(SpotJudge.Judge(r.Route, restored, r.Current, spot, freshCache));
                    if (expected != got)
                        Fail($"{At(r, p)}: spot {spot.Day}/{spot.StartMinutes} judged on the restored timetable differs.\n  now:      {expected}\n  restored: {got}");
                }
            }
            string afterAll = Snapshot(r.Now);
            if (before != afterAll) Fail($"seed {r.Seed}, route from {r.Current.Kind}: judging changed the timetable now.");
        }
        output.WriteLine($"{(seats ? "seats" : "plain")}: {checkedSpots} spots undone, {pressesRejudged} presses re-judged in {clock.Elapsed.TotalSeconds:F1}s");
        Assert.True(checkedSpots > 50, $"too few spots: {checkedSpots}");
    }

    // ---- 2. A solved drop leaves no new problem ----

    /// <summary>Whether a list of problems holds one that stands for <paramref name="p"/> (by the comparison the rule asks for).</summary>
    private static bool Counterpart(RouteProblem p, IEnumerable<RouteProblem> in_)
    {
        return in_.Any(q => q.Kind == p.Kind && q.WatchId == p.WatchId && p.Kind switch
        {
            RouteProblemKind.Stranded or RouteProblemKind.EveryFixStranded => Ids(p.SectionIds, x => x) == Ids(q.SectionIds, x => x),
            RouteProblemKind.Narrowed => p.Narrowing!.SamePair(q.Narrowing!) && p.Narrowing.Shortfall <= q.Narrowing.Shortfall + 1e-9,
            RouteProblemKind.SeatShortage => p.Cause == q.Cause,
            _ => true,
        });
    }

    /// <summary>
    /// For every Solved or Swap spot, after the drop (swap included): the current problem is fixed, the route has no worse
    /// watch it did not have now, every watch's problem list holds nothing the list now lacks (stranded by section,
    /// narrowed by pair and not deeper, no full slate by watch, a seat shortage by watch and cause) and no clash is new.
    /// </summary>
    [Fact]
    public void ASolvedDrop_LeavesNoNewProblem() => RunSolved(false);

    /// <summary>The solved-drop rule on seat timetables (seat shortages included).</summary>
    [Fact]
    public void ASolvedDrop_LeavesNoNewProblem_OnSeatTimetables() => RunSolved(true);

    /// <summary>Runs the solved-drop rule (see <see cref="ASolvedDrop_LeavesNoNewProblem"/>).</summary>
    private void RunSolved(bool seats)
    {
        var clock = System.Diagnostics.Stopwatch.StartNew();
        int solved = 0;
        foreach (var r in RoutesOf(seats ? SeatSeeds : PlainSeeds, seats))
        {
            var cache = new SpotCache(r.Route, r.Now, r.Current);
            var analysisNow = RouteAnalysis.Of(r.Route, r.Now);
            var seatsNow = seats ? SeatState.Of(r.Now, r.Watches) : null;
            var problemsNow = r.Watches.ToDictionary(w => w.TagId,
                w => seatsNow is null ? WatchProblems.Of(r.Now, w) : WatchProblems.Of(r.Now, w, seatsNow, r.Watches));
            foreach (var p in Spots(r, 2))
            {
                var verdict = SpotJudge.Judge(r.Route, r.Now, r.Current, p.Spot, cache);
                if (verdict.Rank is not (SpotRank.Solved or SpotRank.Swap)) continue;
                solved++;
                var after = p.Spot.ApplyTo(r.Now, verdict.Swap);
                var moved = new List<string> { p.Spot.SectionId };
                if (verdict.Swap is not null) moved.Add(verdict.Swap.SectionId);
                void Bad(string what) => Fail($"{At(r, p)}: {what}\n  verdict: {GuidanceSpotTests.Describe(verdict)}");

                if (!WatchProblems.IsFixed(r.Current, r.Route, after)) Bad("the current problem is not fixed after the drop");
                var analysisAfter = RouteAnalysis.Of(r.Route, after);
                foreach (var worse in analysisAfter.WorseProblems)
                    if (analysisNow.WorseProblems.All(x => x.WatchId != worse.WatchId))
                        Bad($"watch {worse.WatchId} is worse than the start after the drop and was not before: {Text(worse)}");
                var seatsAfter = seats ? SeatState.Of(after, r.Watches) : null;
                foreach (var w in r.Watches)
                    foreach (var q in seatsAfter is null ? WatchProblems.Of(after, w) : WatchProblems.Of(after, w, seatsAfter, r.Watches))
                        if (!Counterpart(q, problemsNow[w.TagId]))
                            Bad($"a new problem after the drop: {Text(q)}\n  problems now for {w.TagId}: {string.Join(" || ", problemsNow[w.TagId].Select(Text))}");
                var clashes = NewClashes.Of(r.Now, after, moved);
                if (clashes.Count > 0) Bad($"new clashes: {string.Join("; ", clashes.Select(c => Text(c, x => x)))}");
            }
        }
        output.WriteLine($"{(seats ? "seats" : "plain")}: {solved} solved or swap spots checked in {clock.Elapsed.TotalSeconds:F1}s");
        Assert.True(solved > 30, $"too few solved spots: {solved}");
    }

    // ---- 3. Un-stranding never harms its watch ----

    /// <summary>
    /// A spot of a section that is stranded at the start of the route, in a watch checked with a full slate then, never
    /// harms that watch (no stranded, narrowing, more-moves, no-full-slate or every-fix harm naming it). The presses are
    /// the routes' own and, as well, every such stranded section with a time.
    /// </summary>
    [Fact]
    public void UnstrandingASection_NeverHarmsItsWatch()
    {
        var clock = System.Diagnostics.Stopwatch.StartNew();
        HarmKind[] kinds = [HarmKind.NoFullSlate, HarmKind.Stranded, HarmKind.MoreMoves, HarmKind.EveryFixStranded, HarmKind.Narrowing];
        int exercised = 0, spotsJudged = 0;
        foreach (var r in RoutesOf(PlainSeeds, seats: false))
        {
            var cache = new SpotCache(r.Route, r.Now, r.Current);
            var presses = r.Presses.ToList();
            foreach (var w in r.Route.AllWatches)
            {
                var start = r.Route.FactsAtStart(w);
                if (start.Status != WatchStatus.Checked || !start.HasFullSlate) continue;
                foreach (var id in start.StrandedIds)
                    if (r.Now.Sections.First(s => s.Id == id) is { Schedule.Count: > 0 } s && presses.All(x => x.Section.Id != id))
                        presses.Add(new GuidancePress(s, 0, false));
            }
            foreach (var press in presses)
            {
                var watches = r.Route.AllWatches.Where(w => w.Covers(press.Section) && r.Route.FactsAtStart(w) is
                    { Status: WatchStatus.Checked, HasFullSlate: true } f && f.StrandedIds.Contains(press.Section.Id)).ToList();
                if (watches.Count == 0) continue;
                var spots = Placements.Of(press.Section, press.Meeting, press.Alone, r.Route.Grid);
                for (int i = 0; i < spots.Count; i += 2)
                {
                    var verdict = SpotJudge.Judge(r.Route, r.Now, r.Current, spots[i], cache);
                    spotsJudged++;
                    foreach (var w in watches)
                    {
                        exercised++;
                        var bad = verdict.Harms.FirstOrDefault(h => h.WatchId == w.TagId && kinds.Contains(h.Kind));
                        if (bad is not null)
                            Fail($"{At(r, new PressSpot(press, spots[i]))}: moving {press.Section.Id}, stranded at the start in {w.TagId}, harms it: {Text(bad, x => x)}\n  verdict: {GuidanceSpotTests.Describe(verdict)}");
                    }
                }
            }
        }
        output.WriteLine($"{exercised} (spot, watch) pairs of stranded sections checked on {spotsJudged} spots in {clock.Elapsed.TotalSeconds:F1}s");
        Assert.True(exercised > 100, $"the rule was exercised on too few spots: {exercised}");
    }

    // ---- 4. Order does not matter ----

    /// <summary>
    /// Every spot of every press of a route judged in order with one shared cache, in a seeded shuffled order across
    /// presses with another shared cache, and each with no cache, gives the same verdict.
    /// </summary>
    [Fact]
    public void TheOrderSpotsAreWorkedOutIn_ChangesNothing() => RunOrder(false);

    /// <summary>The order rule on seat timetables.</summary>
    [Fact]
    public void TheOrderSpotsAreWorkedOutIn_ChangesNothing_OnSeatTimetables() => RunOrder(true);

    /// <summary>Runs the order rule (see <see cref="TheOrderSpotsAreWorkedOutIn_ChangesNothing"/>).</summary>
    private void RunOrder(bool seats)
    {
        var clock = System.Diagnostics.Stopwatch.StartNew();
        int spots = 0;
        foreach (var r in RoutesOf(seats ? SeatSeeds : PlainSeeds, seats))
        {
            var all = Spots(r, seats ? Stride * 2 : Stride + 1).ToList();
            var inOrder = new SpotCache(r.Route, r.Now, r.Current);
            var expected = all.Select(p => GuidanceSpotTests.Describe(SpotJudge.Judge(r.Route, r.Now, r.Current, p.Spot, inOrder))).ToList();
            var order = Enumerable.Range(0, all.Count).ToList();
            var rng = new Random(r.Seed * 7 + 1);
            for (int i = order.Count - 1; i > 0; i--) { int j = rng.Next(i + 1); (order[i], order[j]) = (order[j], order[i]); }
            var shuffledCache = new SpotCache(r.Route, r.Now, r.Current);
            foreach (int i in order)
            {
                string shuffled = GuidanceSpotTests.Describe(SpotJudge.Judge(r.Route, r.Now, r.Current, all[i].Spot, shuffledCache));
                string plain = GuidanceSpotTests.Describe(SpotJudge.Judge(r.Route, r.Now, r.Current, all[i].Spot));
                spots++;
                if (shuffled != expected[i] || plain != expected[i])
                    Fail($"{At(r, all[i])}: the verdict depends on the order.\n  in order, shared cache: {expected[i]}\n  shuffled, shared cache: {shuffled}\n  no cache:               {plain}");
            }
        }
        output.WriteLine($"{(seats ? "seats" : "plain")}: {spots} spots judged three ways in {clock.Elapsed.TotalSeconds:F1}s");
        Assert.True(spots > 100, $"too few spots: {spots}");
    }

    // ---- 5 and 6. Renaming and shifting change nothing ----

    /// <summary>Maps what a transformed timetable holds back to the original (new to old).</summary>
    private sealed record Back(Func<string, string> Id, Func<int, int> Day, Func<int, int> Start)
    {
        /// <summary>Changes nothing.</summary>
        public static readonly Back Identity = new(x => x, x => x, x => x);
    }

    /// <summary>
    /// A transformation of a timetable: how a section, a section id, a day and a start change, the grid spots are tried
    /// on, whether ids change, and the way back.
    /// </summary>
    private sealed record Transform(string Name, Func<Section, Section> Section, Func<string, string> Id, Func<int, int> Day,
        Func<int, int> Start, PlacementGrid Grid, bool Renames, Back Back);

    /// <summary>The identity transformation (the base the others are compared with).</summary>
    private static Transform Identity() => new("identity", s => s, x => x, x => x, x => x, Legal(), false, Back.Identity);

    /// <summary>
    /// Renames every section through a seeded permutation of names, whose ordinal order differs from the old one
    /// (the id inside every permit is renamed too; a section's other fields do not mention section ids).
    /// </summary>
    private static Transform Rename(AccessInputs now, int seed)
    {
        var ids = now.Sections.Select(s => s.Id).ToList();
        var order = Enumerable.Range(0, ids.Count).ToList();
        var rng = new Random(seed * 101 + 9);
        for (int i = order.Count - 1; i > 0; i--) { int j = rng.Next(i + 1); (order[i], order[j]) = (order[j], order[i]); }
        var map = ids.Select((id, i) => (id, name: $"S{order[i]:D3}")).ToDictionary(x => x.id, x => x.name, StringComparer.Ordinal);
        var back = map.ToDictionary(kv => kv.Value, kv => kv.Key, StringComparer.Ordinal);
        Section Rebuild(Section s)
        {
            var c = s.Clone();
            c.Id = map[s.Id];
            foreach (var p in c.PermittedOverlaps) p.SectionId = map.GetValueOrDefault(p.SectionId, p.SectionId);
            return c;
        }
        return new Transform("rename", Rebuild, id => map.GetValueOrDefault(id, id), x => x, x => x, Legal(), true,
            new Back(id => back.GetValueOrDefault(id, id), x => x, x => x));
    }

    /// <summary>A section copy with every meeting changed by a function.</summary>
    private static Func<Section, Section> Meetings(Action<SectionDaySchedule> change) => s =>
    {
        var c = s.Clone();
        foreach (var m in c.Schedule) change(m);
        return c;
    };

    /// <summary>Every meeting and every legal start an hour later (no meeting leaves the day).</summary>
    private static Transform ShiftHour()
    {
        var grid = PlacementGrid.Weekdays(Legal().LegalStartTimes
            .Select(l => new LegalStartTime { BlockLength = l.BlockLength, StartTimes = l.StartTimes.Select(t => t + 60).ToList() }).ToList());
        return new Transform("shift +60", Meetings(m => m.StartMinutes += 60), x => x, x => x, x => x + 60, grid, false,
            new Back(x => x, x => x, x => x - 60));
    }

    /// <summary>The weekdays rotated: Monday to Tuesday, ... Friday to Monday.</summary>
    private static Transform RotateDays() =>
        new("rotate days", Meetings(m => m.Day = m.Day % 5 + 1), x => x, d => d % 5 + 1, x => x, Legal(), false,
            new Back(x => x, d => (d + 3) % 5 + 1, x => x));

    /// <summary>The timetable with a transformation applied: every section replaced (or renamed) in place, list order kept.</summary>
    private static AccessInputs Apply(AccessInputs now, Transform t) =>
        now.With(new Proposal(now.Sections.Select(t.Section).ToList(), t.Renames ? now.Sections.Select(s => s.Id) : []));

    /// <summary>A route built again on a transformed timetable, with the problem that matches the original's.</summary>
    private sealed record Rebuilt(RouteStart Route, AccessInputs Now, RouteProblem Current, GuidanceRandomRoute Source);

    /// <summary>
    /// Builds a route on a transformed timetable that matches a random route: a declared one on the same (mapped)
    /// section and meeting, or from the transformed timetable's problem of the same kind, watch, sections (mapped) and cause.
    /// </summary>
    /// <param name="r">The original route.</param>
    /// <param name="t">The transformation.</param>
    /// <param name="watches">The watches to use (the original's, or with a box changed).</param>
    /// <param name="seats">Whether the timetable has seats (problems as the app lists them).</param>
    /// <returns>The route; null when the problem has no match or the route has no current problem.</returns>
    private static Rebuilt? Rebuild(GuidanceRandomRoute r, Transform t, IReadOnlyList<AccessWatch> watches, bool seats)
    {
        var inputs = Apply(r.Now, t);
        var root = r.Route.Root;
        RouteProblem problem;
        if (root.Kind == RouteProblemKind.Declared)
        {
            var original = r.Now.Sections.First(s => s.Id == root.SectionIds[0]);
            int index = original.Schedule.FindIndex(m => m.Day == root.Day && m.StartMinutes == root.StartMinutes);
            problem = RouteProblem.Declared(inputs.Sections.First(s => s.Id == t.Id(original.Id)), index);
        }
        else
        {
            var seatState = seats ? SeatState.Of(inputs, watches) : null;
            var candidates = watches.SelectMany(w => seatState is null ? WatchProblems.Of(inputs, w) : WatchProblems.Of(inputs, w, seatState, watches));
            var match = candidates.FirstOrDefault(q => q.Kind == root.Kind && q.WatchId == root.WatchId && q.Cause == root.Cause
                && q.MovesNeeded == root.MovesNeeded && Ids(q.SectionIds, x => x) == Ids(root.SectionIds, t.Id)
                && Ids(q.Options, x => x) == Ids(root.Options, t.Id) && (root.Narrowing is null || root.Narrowing.SamePair(q.Narrowing!)));
            if (match is null) return null;
            problem = match;
        }
        var route = RouteStart.Begin(inputs, watches, problem, t.Grid);
        var current = RouteAnalysis.Of(route, inputs).Current;
        return current is null ? null : new Rebuilt(route, inputs, current, r);
    }

    /// <summary>A spot written as text, with ids, days and starts mapped back.</summary>
    private static string Text(Spot s, Back b) =>
        $"{b.Id(s.SectionId)}#{s.MeetingIndex}@{b.Day(s.Day)}/{b.Start(s.StartMinutes)}:{Schedule(s.Schedule, b)}";

    /// <summary>A schedule as text, with days and starts mapped back.</summary>
    private static string Schedule(IEnumerable<SectionDaySchedule> schedule, Back b) =>
        string.Join("/", schedule.Select(m => $"{b.Day(m.Day)}|{b.Start(m.StartMinutes)}|{m.DurationMinutes}|{m.Frequency}|{m.RoomId}|{m.RoomTypeId}|{m.MeetingTypeId}"));

    /// <summary>
    /// A verdict as text in the original's terms: rank, fixes, improved, harms (a multiset, ids as sets), the swap
    /// partner, unchecked watches, notes, and the further move (as a spot, or only whether there is one).
    /// <para>A seat shortage names "the sections short in the best seating", one of possibly several equally good seatings
    /// that the solver picks by its column order, which follows the section ids. So when ids change
    /// (<paramref name="shortSections"/> false) those sections are left out of the comparison; the shortage itself
    /// (watch, seats was and now, group mates) is still compared.</para>
    /// </summary>
    /// <param name="v">The verdict.</param>
    /// <param name="b">The way back to the original's terms.</param>
    /// <param name="furtherIdentity">Whether the further move is written as a spot (else only whether there is one).</param>
    /// <param name="shortSections">Whether a seat shortage's named sections are compared.</param>
    /// <returns>The text.</returns>
    private static string Canon(SpotVerdict v, Back b, bool furtherIdentity, bool shortSections) =>
        $"{v.Rank}|{v.Fixes}|{v.Improved}|{string.Join(";", v.Harms.Select(h => Text(shortSections || h.Kind != HarmKind.SeatShortage ? h : h with { SectionIds = [] }, b.Id)).Order(StringComparer.Ordinal))}|" +
        $"{(v.Swap is null ? "-" : $"{b.Id(v.Swap.SectionId)}#{v.Swap.MeetingIndex}:{Schedule(v.Swap.Schedule, b)}")}|" +
        $"{string.Join(",", v.UncheckedWatchIds.Order(StringComparer.Ordinal))}|" +
        $"{(v.FurtherMove is null ? "-" : furtherIdentity ? Text(v.FurtherMove, b) : "yes")}|" +
        $"{string.Join(";", v.NoteList.Select(n => Text(n, b.Id)).Order(StringComparer.Ordinal))}";

    /// <summary>
    /// Judges the spots of a route and of its transformed twin and compares the verdicts.
    /// </summary>
    /// <param name="name">The transformation's name, for the output.</param>
    /// <param name="make">Builds the transformation for a route.</param>
    /// <param name="seats">Whether the timetables have seats.</param>
    /// <param name="furtherIdentity">Whether the further move must be the same spot (false: only whether there is one).</param>
    /// <param name="seeds">The seeds.</param>
    private void RunTwin(string name, Func<GuidanceRandomRoute, Transform> make, bool seats, bool furtherIdentity, IEnumerable<int> seeds)
    {
        var clock = System.Diagnostics.Stopwatch.StartNew();
        int spots = 0, routes = 0, noMatch = 0, further = 0;
        foreach (var source in RoutesOf(seeds, seats))
        {
            // With seats, the typical signup keys its random draws on text, so every box is unticked (see the class remarks).
            var watches = seats ? source.Watches.Select(w => w with { StudentsChoose = false }).ToList() : source.Watches;
            var t = make(source);
            var basis = Rebuild(source, Identity(), watches, seats);
            var twin = Rebuild(source, t, watches, seats);
            if (basis is null || twin is null) { noMatch++; continue; }
            routes++;
            var baseCache = new SpotCache(basis.Route, basis.Now, basis.Current);
            var twinCache = new SpotCache(twin.Route, twin.Now, twin.Current);
            foreach (var press in source.Presses)
            {
                var newSection = twin.Now.Sections.First(s => s.Id == t.Id(press.Section.Id));
                var spots2 = Placements.Of(press.Section, press.Meeting, press.Alone, basis.Route.Grid);
                for (int i = 0; i < spots2.Count; i += Stride)
                {
                    var spot = spots2[i];
                    var mapped = Placements.At(newSection, press.Meeting, press.Alone, t.Day(spot.Day), t.Start(spot.StartMinutes));
                    var p = new PressSpot(press, spot);
                    if (mapped is null) { Fail($"{At(source, p)}: the transformed timetable has no matching spot ({t.Name})"); continue; }
                    var v1 = SpotJudge.Judge(basis.Route, basis.Now, basis.Current, spot, baseCache);
                    var v2 = SpotJudge.Judge(twin.Route, twin.Now, twin.Current, mapped, twinCache);
                    spots++;
                    if (v1.FurtherMove is not null) further++;
                    string a = Canon(v1, Back.Identity, furtherIdentity, !t.Renames);
                    string b = Canon(v2, t.Back, furtherIdentity, !t.Renames);
                    if (a != b)
                        Fail($"{At(source, p)}: the verdict changes under {t.Name}.\n  original: {a}\n  {t.Name}: {b}\n  original (raw): {GuidanceSpotTests.Describe(v1)}\n  {t.Name} (raw): {GuidanceSpotTests.Describe(v2)}");
                }
            }
        }
        output.WriteLine($"{(seats ? "seats" : "plain")}, {name}: {spots} spots on {routes} routes ({noMatch} routes without a matching problem, {further} further moves) in {clock.Elapsed.TotalSeconds:F1}s");
        Assert.True(spots > 100, $"too few spots: {spots}");
    }

    /// <summary>Renaming every section (ids permuted so their order changes) changes no verdict, further move included.</summary>
    [Fact]
    public void RenamingTheSections_ChangesNothing() =>
        RunTwin("rename", r => Rename(r.Now, r.Seed), seats: false, furtherIdentity: true, PlainSeeds);

    /// <summary>The same on seat timetables, with every watch's "Students choose" box unticked.</summary>
    [Fact]
    public void RenamingTheSections_ChangesNothing_OnSeatTimetables() =>
        RunTwin("rename", r => Rename(r.Now, r.Seed), seats: true, furtherIdentity: true, SeatSeeds);

    /// <summary>Moving every meeting and every legal start an hour later changes no verdict, swap and further move included.</summary>
    [Fact]
    public void ShiftingTheWeekAnHour_ChangesNothing() =>
        RunTwin("shift", _ => ShiftHour(), seats: false, furtherIdentity: true, PlainSeeds);

    /// <summary>The shift on seat timetables (boxes unticked).</summary>
    [Fact]
    public void ShiftingTheWeekAnHour_ChangesNothing_OnSeatTimetables() =>
        RunTwin("shift", _ => ShiftHour(), seats: true, furtherIdentity: true, SeatSeeds);

    /// <summary>
    /// Rotating the weekdays changes no verdict but for which further move is found (spots are tried in day order, so the
    /// first clean one may differ; whether there is one may not).
    /// </summary>
    [Fact]
    public void RotatingTheWeekdays_ChangesNothing() =>
        RunTwin("rotate", _ => RotateDays(), seats: false, furtherIdentity: false, PlainSeeds);

    /// <summary>The rotation on seat timetables (boxes unticked).</summary>
    [Fact]
    public void RotatingTheWeekdays_ChangesNothing_OnSeatTimetables() =>
        RunTwin("rotate", _ => RotateDays(), seats: true, furtherIdentity: false, SeatSeeds);
}
