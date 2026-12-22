using TermPoint.Models;
using TermPoint.Services.Access;
using TermPoint.Services.Access.Guidance;
using Xunit;
using Xunit.Abstractions;

namespace TermPoint.Tests;

/// <summary>
/// The staged judge of "drag first" (Greg, 2026-12-21; <see cref="JudgeStage"/>): while a meeting is held, a place's
/// verdict is worked out in stages, each true as far as it goes. On seeded random timetables (<see cref="GuidanceRandom"/>)
/// a Quick verdict must be Full's less what seats and signups add, a Seats verdict Full's less the signups, the stage a
/// verdict carries must say how far it went, no trade is looked for with <c>swaps: false</c>, and a promise of any stage
/// must pass <see cref="VerdictCheck"/> without the check ever running the signups.
/// </summary>
public sealed class GuidanceStageTests(ITestOutputHelper output)
{
    /// <summary>The seeds of the seat runs: a mix whose timetables have seat shortages and ticked watches.</summary>
    private static readonly int[] SeatSeeds = [1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 15, 16, 20, 25, 31, 36, 37, 51, 52, 53, 60];

    /// <summary>Every how many spots the seat runs judge (the full judge runs the signups, the slow part).</summary>
    private const int SeatStride = 2;

    /// <summary>The seeds of the plain runs (no seats).</summary>
    private static readonly int[] PlainSeeds = [1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16, 17, 18, 19, 20];

    /// <summary>Every how many spots the plain runs judge.</summary>
    private const int PlainStride = 4;

    /// <summary>What a run saw, so a test can see the stages were exercised.</summary>
    private sealed class Tally
    {
        /// <summary>Spots judged.</summary>
        public int Spots;

        /// <summary>Spots whose Quick verdict was Quick (not completed early).</summary>
        public int QuickKept;

        /// <summary>Spots whose Seats verdict was Seats (not completed early).</summary>
        public int SeatsKept;

        /// <summary>Spots where the spot's seat state is not the one now (seat work was really done).</summary>
        public int SeatWork;

        /// <summary>Full verdicts with a seat shortage.</summary>
        public int Shortages;

        /// <summary>Full verdicts with a registration risk.</summary>
        public int Risks;

        /// <summary>Spots skipped from a check because a watch is counted in seats now and not in the spot (or the reverse).</summary>
        public int CountedChanged;

        /// <summary>The counts as one line.</summary>
        /// <returns>The text.</returns>
        public override string ToString() =>
            $"{Spots} spots; quick kept {QuickKept}, seats kept {SeatsKept}, seat work {SeatWork}, shortages {Shortages}, risks {Risks}, counted changed {CountedChanged}";
    }

    /// <summary>Every spot (every <paramref name="stride"/>th) of every press of every route of some seeds.</summary>
    private static IEnumerable<(GuidanceRandomRoute Route, SpotCache Cache, Spot Spot)> Spots(int[] seeds, bool seats, int stride)
    {
        foreach (int seed in seeds)
            foreach (var r in GuidanceRandom.Routes(seed, seats))
            {
                var cache = new SpotCache(r.Route, r.Now, r.Current);
                foreach (var (section, meeting, alone) in r.Presses)
                {
                    var spots = Placements.Of(section, meeting, alone, r.Route.Grid);
                    for (int i = 0; i < spots.Count; i += stride) yield return (r, cache, spots[i]);
                }
            }
    }

    /// <summary>The harms of a list that are not of the given kinds, in order.</summary>
    private static List<Harm> Without(IEnumerable<Harm> harms, params HarmKind[] kinds) => harms.Where(h => !kinds.Contains(h.Kind)).ToList();

    /// <summary>Whether two harm lists hold the same harms, ignoring order (field by field).</summary>
    private static bool SameHarms(IEnumerable<Harm> a, IEnumerable<Harm> b)
    {
        var rest = b.ToList();
        foreach (var h in a)
        {
            int at = rest.FindIndex(o => o.SameAs(h));
            if (at < 0) return false;
            rest.RemoveAt(at);
        }
        return rest.Count == 0;
    }

    /// <summary>Text for a failure message.</summary>
    private static string Text(SpotVerdict v) =>
        $"{v.Rank}/{v.Stage} fixes {v.Fixes} harms [{string.Join("; ", v.Harms.Select(h => $"{h.Kind}:{h.WatchId}:{string.Join(",", h.SectionIds)}"))}] " +
        $"unchecked [{string.Join(",", v.UncheckedWatchIds)}] notes {v.NoteList.Count}";

    /// <summary>The stage a verdict must carry (the rule the brief states, written out independently of the engine).</summary>
    private static JudgeStage Expected(RouteStart route, JudgeStage asked)
    {
        bool usesSeats = route.AllWatches.Any(w => w.Students.HasValue || w.StudentsChoose);
        bool ticked = route.AllWatches.Any(w => w.StudentsChoose);
        if (asked == JudgeStage.Full || !usesSeats) return JudgeStage.Full;
        if (asked == JudgeStage.Seats && !ticked) return JudgeStage.Full;
        return asked;
    }

    /// <summary>
    /// Whether every watch of the route is counted in seats in the spot exactly when it is in the timetable now (so
    /// Quick's stand-in for the spot's seat state is exact).
    /// </summary>
    private static bool SameCounted(GuidanceRandomRoute r, SpotCache cache, Spot spot)
    {
        if (!r.Route.AllWatches.Any(w => w.Students.HasValue || w.StudentsChoose)) return true;
        var seatsIn = cache.SeatsOnlyIn(cache.State([(spot.SectionId, spot.Schedule)]));
        return r.Route.AllWatches.All(w => seatsIn.IsCounted(w.TagId) == cache.SeatsNow.IsCounted(w.TagId));
    }

    /// <summary>
    /// For every spot of random seat timetables: Quick's harms are Full's with seat shortages and registration risk
    /// removed (its narrowing too when a watch's counted status differs between now and the spot, the one place Quick's
    /// stand-in can differ), Seats' harms are Full's less registration risk, and Fixes agree at every stage. Notes and
    /// unchecked watches of the earlier stages are part of Full's, and the carried stage is the one the brief gives.
    /// </summary>
    [Fact]
    public void EveryStage_IsFullLessWhatLaterStagesAdd_OnRandomSeatTimetables()
    {
        var tally = new Tally();
        foreach (var (r, cache, spot) in Spots(SeatSeeds, seats: true, SeatStride))
        {
            string at = $"seed {r.Seed}, route from {r.Current.Kind}, spot {spot.SectionId} {spot.Day}/{spot.StartMinutes}";
            var full = SpotJudge.Judge(r.Route, r.Now, r.Current, spot, cache, default, JudgeStage.Full, swaps: false);
            var seats = SpotJudge.Judge(r.Route, r.Now, r.Current, spot, cache, default, JudgeStage.Seats, swaps: false);
            var quick = SpotJudge.Judge(r.Route, r.Now, r.Current, spot, cache, default, JudgeStage.Quick, swaps: false);
            tally.Spots++;
            if (quick.Stage == JudgeStage.Quick) tally.QuickKept++;
            if (seats.Stage == JudgeStage.Seats) tally.SeatsKept++;
            if (!ReferenceEquals(cache.SeatsOnlyIn(cache.State([(spot.SectionId, spot.Schedule)])), cache.SeatsNow)) tally.SeatWork++;
            tally.Shortages += full.Harms.Count(h => h.Kind == HarmKind.SeatShortage);
            tally.Risks += full.Harms.Count(h => h.Kind == HarmKind.RegistrationRisk);

            Assert.Equal(JudgeStage.Full, full.Stage);
            Assert.Equal(Expected(r.Route, JudgeStage.Seats), seats.Stage);
            Assert.Equal(Expected(r.Route, JudgeStage.Quick), quick.Stage);
            Assert.True(full.IsComplete);
            Assert.Equal(seats.Stage == JudgeStage.Full, seats.IsComplete);

            Assert.True(full.Fixes == seats.Fixes && full.Fixes == quick.Fixes, $"{at}: fixes differ between stages");

            Assert.True(SameHarms(seats.Harms, Without(full.Harms, HarmKind.RegistrationRisk)),
                $"{at}: Seats harms are not Full's less registration risk\n  full {Text(full)}\n  seats {Text(seats)}");

            bool sameCounted = SameCounted(r, cache, spot);
            if (!sameCounted) tally.CountedChanged++;
            var quickHarms = sameCounted ? Without(quick.Harms) : Without(quick.Harms, HarmKind.Narrowing);
            var fullQuickHarms = Without(full.Harms, HarmKind.SeatShortage, HarmKind.RegistrationRisk);
            if (!sameCounted) fullQuickHarms = Without(fullQuickHarms, HarmKind.Narrowing);
            Assert.True(SameHarms(quickHarms, fullQuickHarms), $"{at}: Quick harms are not Full's less seats and signups\n  full {Text(full)}\n  quick {Text(quick)}");

            foreach (var note in quick.NoteList) Assert.Contains(full.NoteList, n => n.SameNoteAs(note));
            Assert.True(seats.NoteList.Count == full.NoteList.Count && seats.NoteList.All(n => full.NoteList.Any(m => m.SameNoteAs(n))),
                $"{at}: Seats notes differ from Full's");
            foreach (var id in seats.UncheckedWatchIds) Assert.Contains(id, full.UncheckedWatchIds);
            foreach (var id in quick.UncheckedWatchIds) Assert.Contains(id, full.UncheckedWatchIds);

            if (!full.Harms.Any(h => h.Kind == HarmKind.RegistrationRisk) && seats.Stage != JudgeStage.Full)
                Assert.True(seats.Rank == full.Rank, $"{at}: Seats rank {seats.Rank}, Full rank {full.Rank}");
        }
        output.WriteLine(tally.ToString());
        Assert.True(tally.SeatWork > 0 && tally.Shortages > 0 && tally.Risks > 0, $"the run did not reach seat work, shortages and risks: {tally}");
        Assert.True(tally.QuickKept > 0 && tally.SeatsKept > 0, $"the run did not keep the early stages: {tally}");
    }

    /// <summary>
    /// A route without seats is complete at every stage, and every stage's verdict then equals the Full one; a route with
    /// seats but no ticked watch is complete at Seats; (the other cases are held by the seat run above).
    /// </summary>
    [Fact]
    public void StageIsFull_WhenNothingMoreCouldChange()
    {
        int plain = 0;
        foreach (var (r, cache, spot) in Spots(PlainSeeds, seats: false, PlainStride))
        {
            var full = SpotJudge.Judge(r.Route, r.Now, r.Current, spot, cache);
            foreach (var stage in new[] { JudgeStage.Quick, JudgeStage.Seats, JudgeStage.Full })
            {
                var v = SpotJudge.Judge(r.Route, r.Now, r.Current, spot, cache, default, stage);
                Assert.Equal(JudgeStage.Full, v.Stage);
                Assert.Equal(full.Rank, v.Rank);
                Assert.True(SameHarms(v.Harms, full.Harms), $"seed {r.Seed}: {Text(v)} vs {Text(full)}");
            }
            plain++;
        }
        Assert.True(plain > 50, $"only {plain} plain spots");

        int sizedOnly = 0;
        foreach (int seed in SeatSeeds)
            foreach (var r in GuidanceRandom.Routes(seed, seats: true))
            {
                if (r.Route.AllWatches.Any(w => w.StudentsChoose)) continue;
                var cache = new SpotCache(r.Route, r.Now, r.Current);
                var (section, meeting, alone) = r.Presses[0];
                var spot = Placements.Of(section, meeting, alone, r.Route.Grid).FirstOrDefault();
                if (spot is null) continue;
                Assert.Equal(JudgeStage.Full, SpotJudge.Judge(r.Route, r.Now, r.Current, spot, cache, default, JudgeStage.Seats).Stage);
                sizedOnly++;
            }
        output.WriteLine($"plain spots {plain}, sized-only routes {sizedOnly}");
    }

    /// <summary>
    /// With <c>swaps: false</c> no verdict is a Swap, and wherever the verdict with swaps is not a Swap the rank, the harms
    /// and Fixes are the same; where it is a Swap the spot alone is not Solved (a Solved spot never looks for a swap).
    /// </summary>
    [Fact]
    public void NoSwaps_NeverGivesASwap_AndChangesNothingElse()
    {
        int swapsSeen = 0, compared = 0;
        foreach (var (seeds, seats, stride) in new[] { (PlainSeeds, false, 2), (SeatSeeds, true, 8) })
            foreach (var (r, cache, spot) in Spots(seeds, seats, stride))
            {
                var with = SpotJudge.Judge(r.Route, r.Now, r.Current, spot, cache);
                var without = SpotJudge.Judge(r.Route, r.Now, r.Current, spot, cache, default, JudgeStage.Full, swaps: false);
                Assert.NotEqual(SpotRank.Swap, without.Rank);
                Assert.Null(without.Swap);
                if (with.Rank == SpotRank.Swap)
                {
                    swapsSeen++;
                    Assert.NotEqual(SpotRank.Solved, without.Rank);
                    continue;
                }
                compared++;
                Assert.Equal(with.Rank, without.Rank);
                Assert.Equal(with.Fixes, without.Fixes);
                Assert.True(SameHarms(with.Harms, without.Harms), $"seed {r.Seed}: {Text(with)} vs {Text(without)}");
            }
        output.WriteLine($"swaps seen {swapsSeen}, compared {compared}");
        Assert.True(swapsSeen > 0 && compared > 0);
    }

    /// <summary>
    /// A promise made at any stage passes <see cref="VerdictCheck"/> on the timetable after the drop (the check works out
    /// only what the stage promised). A spot that changes which watches are counted in seats is left out of the Quick
    /// run: there Quick's promise is wrong on narrowing, and the check says so (see <see cref="VerdictCheck"/>).
    /// </summary>
    [Fact]
    public void VerdictCheck_FindsNoDisagreement_ForQuickAndSeatsPromises()
    {
        int checkedQuick = 0, checkedSeats = 0, skipped = 0;
        foreach (var (r, cache, spot) in Spots(SeatSeeds, seats: true, SeatStride * 5))
        {
            var after = spot.ApplyTo(r.Now);
            var moved = new List<string> { spot.SectionId };
            foreach (var stage in new[] { JudgeStage.Quick, JudgeStage.Seats })
            {
                if (stage == JudgeStage.Quick && !SameCounted(r, cache, spot)) { skipped++; continue; }
                var v = SpotJudge.Judge(r.Route, r.Now, r.Current, spot, cache, default, stage, swaps: false);
                var differences = VerdictCheck.Check(r.Route, r.Now, after, r.Current, v, moved);
                Assert.True(differences.Count == 0,
                    $"seed {r.Seed}, {stage} promise ({v.Stage}) for {spot.SectionId} {spot.Day}/{spot.StartMinutes}: {string.Join(", ", differences.Select(d => d.Kind))}\n  {Text(v)}");
                if (v.Stage == JudgeStage.Quick) checkedQuick++;
                if (v.Stage == JudgeStage.Seats) checkedSeats++;
            }
        }
        output.WriteLine($"quick promises checked {checkedQuick}, seats {checkedSeats}, skipped {skipped}");
        Assert.True(checkedQuick > 0 && checkedSeats > 0);
    }

    /// <summary>
    /// A seats-only state (<see cref="SeatState.SeatsOnly"/>) has no signups and says so (<see cref="SeatState.SignupsRun"/>
    /// false): <see cref="SeatHarm.Unchecked"/> must not list every ticked watch for it. Compared with the full state of
    /// the same timetable, it lists exactly the same watches; completed with <see cref="SeatState.WithSignups"/> it is
    /// the full state (same signups, same seeds).
    /// </summary>
    [Fact]
    public void ASeatsOnlyState_ListsNoWatchAsUncheckedForSignups_AndCompletesToTheFullState()
    {
        int withSignups = 0;
        foreach (int seed in SeatSeeds)
        {
            var inputs = GuidanceRandom.Timetable(seed, seats: true);
            var watches = GuidanceRandom.Watches(seed, seats: true);
            var full = SeatState.Of(inputs, watches, null, null);
            var (model, seatsOnly) = SeatState.SeatsOnly(inputs, watches, null, null);

            Assert.False(seatsOnly.SignupsRun);
            Assert.Empty(seatsOnly.Signups);
            Assert.True(full.SignupsRun);
            Assert.Equal(SeatHarm.Unchecked(full, full), SeatHarm.Unchecked(full, seatsOnly));
            if (full.Signups.Any(s => s.Status == SignupStatus.Run))
            {
                withSignups++;
                // The trap this guards: read as a real (empty) signup list, every watch with a typical signup would be unchecked.
                Assert.Empty(SeatHarm.Unchecked(full, full).Intersect(full.Signups.Where(s => s.Status == SignupStatus.Run).Select(s => s.WatchId)));
            }

            var completed = SeatState.WithSignups(seatsOnly, model, inputs, watches, null);
            Assert.True(completed.SignupsRun);
            Assert.Equal(full.Signups.Select(s => (s.WatchId, s.Status, s.Mean)), completed.Signups.Select(s => (s.WatchId, s.Status, s.Mean)));
            Assert.Same(seatsOnly.Seeds, completed.Seeds);
            Assert.Empty(SeatHarm.New(full, full, seatsOnly));
        }
        Assert.True(withSignups > 0, "no seed had a typical signup run");
    }

    /// <summary>
    /// The seat program of one key is solved once, whichever stage asks first: after the seats-only state of a spot is
    /// worked out, the full state for the same key solves nothing more (it only runs the signups), and a cache that asks
    /// for the full state alone solves exactly as much.
    /// </summary>
    [Fact]
    public void SeatsThenFull_SolvesTheSeatProgramOnce()
    {
        int worked = 0;
        foreach (int seed in SeatSeeds)
            foreach (var r in GuidanceRandom.Routes(seed, seats: true))
            {
                var (section, meeting, alone) = r.Presses[0];
                foreach (var spot in Placements.Of(section, meeting, alone, r.Route.Grid).Where((_, i) => i % 7 == 0).Take(3))
                {
                    var staged = new SpotCache(r.Route, r.Now, r.Current);
                    _ = staged.SeatsNow;
                    int atStart = staged.Memo.Solves;
                    var state = staged.State([(spot.SectionId, spot.Schedule)]);
                    var seatsOnly = staged.SeatsOnlyIn(state);
                    int afterSeats = staged.Memo.Solves;
                    var full = staged.SeatsIn(state);
                    Assert.Equal(afterSeats, staged.Memo.Solves);
                    Assert.Same(full, staged.SeatsIn(state));
                    Assert.Same(seatsOnly, staged.SeatsOnlyIn(state));
                    if (ReferenceEquals(full, staged.SeatsNow)) { Assert.Same(seatsOnly, full); continue; }
                    Assert.False(seatsOnly.SignupsRun);
                    Assert.True(full.SignupsRun);

                    var direct = new SpotCache(r.Route, r.Now, r.Current);
                    _ = direct.SeatsNow;
                    _ = direct.SeatsIn(direct.State([(spot.SectionId, spot.Schedule)]));
                    Assert.Equal(direct.Memo.Solves, staged.Memo.Solves);
                    if (afterSeats > atStart) worked++;
                }
            }
        output.WriteLine($"spots that solved something: {worked}");
        Assert.True(worked > 0, "no spot solved a seat program, so nothing was shown");
    }
}
