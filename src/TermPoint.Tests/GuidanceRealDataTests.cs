using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO;
using System.Text;
using TermPoint.Data;
using TermPoint.Data.Repositories;
using TermPoint.Models;
using TermPoint.Services;
using TermPoint.Services.Access;
using TermPoint.Services.Access.Guidance;
using TermPoint.ViewModels.Management;
using Xunit;
using Xunit.Abstractions;

namespace TermPoint.Tests;

/// <summary>
/// Runs a test only when a database file exists on this machine; elsewhere (including CI) it is reported as skipped.
/// The institutions' databases live under <c>C:\ProgramData\TermPoint\&lt;school&gt;\</c>, never in the repository,
/// which is public.
/// </summary>
public sealed class FactRequiresDbFileAttribute : FactAttribute
{
    /// <summary>Sets <see cref="FactAttribute.Skip"/> when the file is missing.</summary>
    /// <param name="path">The database file.</param>
    public FactRequiresDbFileAttribute(string path)
    {
        if (!File.Exists(path)) Skip = $"Database not found at '{path}'.";
    }
}

/// <summary>
/// Runs the real-data sweep (<see cref="GuidanceRealDataTests"/>) only when asked: the environment variable
/// <c>TERMPOINT_GUIDANCE_SWEEP=1</c> is set and the database exists. The sweep can take hours on a large first-year
/// watch (7.5 hours on UVic, 2026-12-13, before "One more move" was dropped), so the full suite skips it.
/// </summary>
public sealed class FactRequiresGuidanceSweepAttribute : FactAttribute
{
    /// <summary>Sets <see cref="FactAttribute.Skip"/> unless the sweep was asked for and the file exists.</summary>
    /// <param name="path">The database file; null for the UBC demo database (<see cref="AccessEngineMeasurementTests.SourceDbPath"/>).</param>
    public FactRequiresGuidanceSweepAttribute(string? path = null)
    {
        path ??= AccessEngineMeasurementTests.SourceDbPath;
        if (Environment.GetEnvironmentVariable("TERMPOINT_GUIDANCE_SWEEP") != "1")
            Skip = "The real-data sweep runs only with TERMPOINT_GUIDANCE_SWEEP=1 (it can take hours).";
        else if (!File.Exists(path))
            Skip = $"Database not found at '{path}'.";
    }
}

/// <summary>
/// Layer 4 of the access guidance tests (charter, "How we'll know it's right"): several institutions' real data, looked
/// at for surprises and slowness, never tuned to. For every semester, every tag that covers sections is a watch; each
/// watch problem with options begins a route, and every spot of every press on its options (each meeting group, and a
/// grouped meeting moved alone) is judged with the press's shared <see cref="SpotCache"/> and then checked from scratch
/// with <see cref="VerdictCheck"/> on the timetable after the drop. It runs twice: plain (no watch counted in seats),
/// and with seats (every watch's "Students choose their own sections" ticked and its size set to the median seat cap
/// of its sections, so seat groups, signups and exposure notes are exercised; the size is a stand-in, not the
/// program's).
///
/// <para>Works on a temporary copy of each database. Writes its report to the test output and to
/// <c>%TEMP%\guidance-realdata-&lt;school&gt;.txt</c>. Fails only on a disagreement, an exception or a runaway press
/// (judging every spot of one press takes longer than <see cref="RunawayPressMs"/>); counts and times are reported,
/// never asserted. Opt-in (<see cref="FactRequiresGuidanceSweepAttribute"/>).</para>
/// </summary>
public sealed class GuidanceRealDataTests(ITestOutputHelper output)
{
    private const string Gt = @"C:\ProgramData\TermPoint\GT\ENGR-TT.db";
    private const string UofT = @"C:\ProgramData\TermPoint\UOFT\ENG-TT.db";
    private const string UVic = @"C:\ProgramData\TermPoint\UVIC\ENG-TT.db";

    /// <summary>A press whose spots together take longer than this to judge is a runaway (a search out of control).</summary>
    private const double RunawayPressMs = 20_000;

    /// <summary>The most failures written to the test output; the report file gets them all.</summary>
    private const int FailuresShown = 25;

    /// <summary>Georgia Tech, Mechanical and Nuclear Engineering, Spring.</summary>
    [FactRequiresGuidanceSweep(Gt)]
    public void SweepGeorgiaTech() => Sweep(Gt, "gt");

    /// <summary>University of Toronto, Engineering, Fall.</summary>
    [FactRequiresGuidanceSweep(UofT)]
    public void SweepToronto() => Sweep(UofT, "uoft");

    /// <summary>University of Victoria, Engineering, Spring.</summary>
    [FactRequiresGuidanceSweep(UVic)]
    public void SweepVictoria() => Sweep(UVic, "uvic");

    /// <summary>The UBC Engineering demo data (<see cref="AccessEngineMeasurementTests.SourceDbPath"/>).</summary>
    [FactRequiresGuidanceSweep]
    public void SweepUbcDemo() => Sweep(AccessEngineMeasurementTests.SourceDbPath, "ubc");

    /// <summary>One press: a section's meeting, moved with the meetings sharing its start or alone.</summary>
    private sealed record Press(Section Section, int Meeting, bool Alone);

    /// <summary>What one pass saw.</summary>
    private sealed class Tally
    {
        public int Watches, Problems, NoCurrent, Presses, Spots, Improved, NotedSpots, Swaps;
        public readonly Dictionary<SpotRank, int> Ranks = new();
        public readonly Dictionary<HarmKind, int> Harms = new();
        public readonly Dictionary<RouteProblemKind, int> ProblemKinds = new();
        public readonly List<(double Ms, int Spots, string Where)> PressTimes = new();
        public double StartMs, CheckMs;
    }

    /// <summary>Sweeps one database (see the class remarks).</summary>
    /// <param name="source">The database, only ever copied.</param>
    /// <param name="label">A short name for the report file.</param>
    private void Sweep(string source, string label)
    {
        string temp = Path.Combine(Path.GetTempPath(), $"guidance-realdata-{Guid.NewGuid():N}.db");
        File.Copy(source, temp);
        var lines = new List<string>();
        void Say(string s) { lines.Add(s); output.WriteLine(s); }
        var failures = new ConcurrentQueue<string>();
        var clock = Stopwatch.StartNew();
        try
        {
            using var db = new DatabaseContext(temp);
            var sectionRepo = new SectionRepository(db);
            var env = new SchedulingEnvironmentRepository(db);
            var tags = env.GetAll(SchedulingEnvironmentTypes.Tag);
            var tagName = tags.ToDictionary(t => t.Id, t => t.Name);
            var types = env.GetAll(SchedulingEnvironmentTypes.SectionType);
            var courses = new CourseRepository(db).GetAll().ToDictionary(c => c.Id);
            var setUp = new AccessChecksSetupRepository(db).IsSetUp();
            var suggestion = sectionRepo.GetSectionTypeIdsByCourse();
            var rules = new SeatRules(new AccessSeatSettingsRepository(db).GetOveragePercent());
            var legal = new LegalStartTimeRepository(db);
            Say($"== {label}: {Path.GetFileName(source)}; set up: {setUp}; overage {rules.OveragePercent}%");

            foreach (var semester in new SemesterRepository(db).GetAll())
            {
                var inputs = new AccessInputs(sectionRepo.GetAll(semester.Id), courses, types, setUp, suggestion, seatRules: rules);
                if (inputs.Sections.Count == 0) continue;
                var grid = PlacementGrid.Weekdays(legal.GetAll(semester.AcademicYearId));
                var byId = inputs.Sections.ToDictionary(s => s.Id, StringComparer.Ordinal);
                string Name(string id) =>
                    byId.TryGetValue(id, out var s)
                        ? $"{(s.CourseId is not null && courses.TryGetValue(s.CourseId, out var c) ? c.CalendarCode : "?")} {s.SectionCode}"
                        : id;
                var plain = tags.Select(t => AccessWatch.FromTag(t) with { StudentsChoose = false, Students = null })
                    .Where(w => w.CoveredSections(inputs).Count > 0).ToList();
                var seated = plain.Select(w => w with { StudentsChoose = true, Students = MedianCap(inputs, w) }).ToList();
                Say($"-- {semester.Name}: {inputs.Sections.Count} sections ({inputs.Sections.Count(s => s.Schedule.Count > 0)} with a time), " +
                    $"{inputs.Sections.Count(s => inputs.CapOf(s) is not null)} with a cap, {plain.Count} watches, " +
                    $"legal lengths [{string.Join(", ", grid.LegalStartTimes.Select(l => $"{l.BlockLength:0.##}h×{l.StartTimes.Count}"))}]");
                if (plain.Count == 0) continue;
                Say("   sizes (seat pass): " + string.Join(", ", seated.Select(w => $"{tagName[w.TagId]} {w.Students?.ToString() ?? "-"}")));

                foreach (var (mode, watches) in new[] { ("plain", plain), ("seats", seated) })
                {
                    var tally = Pass(inputs, watches, grid, mode, $"{label}/{semester.Name}/{mode}", Name, tagName, failures);
                    Report(Say, mode, tally);
                }
            }
        }
        catch (Exception ex)
        {
            failures.Enqueue($"the sweep threw: {ex}");
        }
        finally
        {
            clock.Stop();
            Say("");
            Say($"Failures: {failures.Count}; total time {clock.Elapsed.TotalSeconds:F1} s");
            foreach (var f in failures.Take(FailuresShown)) Say("  " + f);
            // The file gets every failure, grouped by kind first, so a broken promise is never hidden behind slowness.
            lines.Add("");
            lines.Add("All failures, broken promises and exceptions first:");
            lines.AddRange(failures.OrderBy(f => f.Contains("runaway press", StringComparison.Ordinal)).Select(f => "  " + f));
            File.WriteAllLines(Path.Combine(Path.GetTempPath(), $"guidance-realdata-{label}.txt"), lines, new UTF8Encoding(false));
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            foreach (var f in new[] { temp, temp + "-wal", temp + "-shm" })
                try { File.Delete(f); } catch { /* best effort */ }
        }
        Assert.True(failures.IsEmpty, $"{failures.Count} failures; the first: {failures.FirstOrDefault()}");
    }

    /// <summary>
    /// One pass over a semester with one set of watches: every problem's route, every press, every spot judged then
    /// checked from scratch.
    /// </summary>
    private static Tally Pass(AccessInputs inputs, IReadOnlyList<AccessWatch> watches, PlacementGrid grid, string mode,
        string where, Func<string, string> name, IReadOnlyDictionary<string, string> tagName, ConcurrentQueue<string> failures)
    {
        var tally = new Tally { Watches = watches.Count };
        var startClock = Stopwatch.StartNew();
        var seatState = mode == "seats" ? SeatState.Of(inputs, watches) : null;
        var problems = watches
            .SelectMany(w => seatState is null ? WatchProblems.Of(inputs, w) : WatchProblems.Of(inputs, w, seatState, watches))
            .Where(p => p.Options.Count > 0).ToList();
        tally.StartMs = startClock.Elapsed.TotalMilliseconds;
        var byId = inputs.Sections.ToDictionary(s => s.Id, StringComparer.Ordinal);

        foreach (var problem in problems)
        {
            tally.Problems++;
            tally.ProblemKinds[problem.Kind] = tally.ProblemKinds.GetValueOrDefault(problem.Kind) + 1;
            string at = $"{where}, {problem.Kind} of {tagName.GetValueOrDefault(problem.WatchId ?? "", problem.WatchId ?? "-")}";
            RouteStart route;
            RouteProblem? current;
            try
            {
                route = RouteStart.Begin(inputs, watches, problem, grid);
                current = RouteAnalysis.Of(route, inputs).Current;
            }
            catch (Exception ex)
            {
                failures.Enqueue($"{at}: beginning the route threw: {ex.GetType().Name}: {ex.Message}");
                continue;
            }
            if (current is null) { tally.NoCurrent++; continue; }
            var cache = new SpotCache(route, inputs, current);

            foreach (var press in PressesOf(problem.Options, byId))
            {
                tally.Presses++;
                string pressAt = $"{at}, press {name(press.Section.Id)} #{press.Meeting}{(press.Alone ? " alone" : "")}";
                var spots = Placements.Of(press.Section, press.Meeting, press.Alone, route.Grid);
                var judged = new List<(Spot Spot, SpotVerdict Verdict)>(spots.Count);
                var sw = Stopwatch.StartNew();
                foreach (var spot in spots)
                {
                    try { judged.Add((spot, SpotJudge.Judge(route, inputs, current, spot, cache))); }
                    catch (Exception ex) { failures.Enqueue($"{pressAt}, spot {spot.Day}/{spot.StartMinutes}: judging threw: {ex}"); }
                }
                double ms = sw.Elapsed.TotalMilliseconds;
                tally.PressTimes.Add((ms, spots.Count, pressAt));
                if (ms > RunawayPressMs) failures.Enqueue($"{pressAt}: a runaway press ({spots.Count} spots took {ms:F0} ms)");

                foreach (var (_, v) in judged)
                {
                    tally.Spots++;
                    tally.Ranks[v.Rank] = tally.Ranks.GetValueOrDefault(v.Rank) + 1;
                    foreach (var h in v.Harms) tally.Harms[h.Kind] = tally.Harms.GetValueOrDefault(h.Kind) + 1;
                    if (v.Improved) tally.Improved++;
                    if (v.NoteList.Count > 0) tally.NotedSpots++;
                    if (v.Swap is not null) tally.Swaps++;
                }

                var check = Stopwatch.StartNew();
                Parallel.ForEach(judged, j =>
                {
                    try
                    {
                        var after = j.Spot.ApplyTo(inputs, j.Verdict.Swap);
                        var moved = new List<string> { j.Spot.SectionId };
                        if (j.Verdict.Swap is not null) moved.Add(j.Verdict.Swap.SectionId);
                        var differences = VerdictCheck.Check(route, inputs, after, current, j.Verdict, moved);
                        if (differences.Count > 0)
                            failures.Enqueue($"{pressAt}, spot {j.Spot.Day}/{j.Spot.StartMinutes}: the promise failed " +
                                $"({string.Join(", ", differences.Select(d => d.Kind))}); verdict {GuidanceSpotTests.Describe(j.Verdict)}");
                    }
                    catch (Exception ex)
                    {
                        failures.Enqueue($"{pressAt}, spot {j.Spot.Day}/{j.Spot.StartMinutes}: the check threw: {ex}");
                    }
                });
                tally.CheckMs += check.Elapsed.TotalMilliseconds;
            }
        }
        return tally;
    }

    /// <summary>
    /// The presses on a problem's options: for each section with meetings, one press per group of meetings sharing a
    /// start (the group moves together), and for a group of two or more, its first meeting moved alone.
    /// </summary>
    private static IEnumerable<Press> PressesOf(IEnumerable<string> optionIds, IReadOnlyDictionary<string, Section> byId)
    {
        foreach (var id in optionIds.Distinct(StringComparer.Ordinal))
        {
            if (!byId.TryGetValue(id, out var section) || section.Schedule.Count == 0) continue;
            var seen = new HashSet<int>();
            for (int i = 0; i < section.Schedule.Count; i++)
            {
                if (!seen.Add(section.Schedule[i].StartMinutes)) continue;
                yield return new Press(section, i, false);
                if (MeetingMover.MovingIndices(section.Schedule, i, false).Count > 1) yield return new Press(section, i, true);
            }
        }
    }

    /// <summary>The median seat cap of a watch's sections (the seat pass's stand-in size), or null when none has a cap.</summary>
    private static int? MedianCap(AccessInputs inputs, AccessWatch watch)
    {
        var caps = watch.CoveredSections(inputs).Select(inputs.CapOf).OfType<int>().Order().ToList();
        return caps.Count == 0 ? null : Math.Max(1, caps[caps.Count / 2]);
    }

    /// <summary>Writes one pass's counts and times.</summary>
    private static void Report(Action<string> say, string mode, Tally t)
    {
        var times = t.PressTimes.Select(p => p.Ms).Order().ToList();
        double Pct(double q) => times.Count == 0 ? 0 : times[Math.Min(times.Count - 1, (int)(q * times.Count))];
        say($"   [{mode}] watches {t.Watches}, problems with options {t.Problems} " +
            $"({string.Join(", ", t.ProblemKinds.OrderBy(k => k.Key).Select(k => $"{k.Key} {k.Value}"))}), no current problem {t.NoCurrent}; " +
            $"start facts {t.StartMs:F0} ms");
        say($"   [{mode}] presses {t.Presses}, spots {t.Spots}: " +
            $"{string.Join(", ", t.Ranks.OrderBy(k => k.Key).Select(k => $"{k.Key} {k.Value}"))}; swaps {t.Swaps}, improved {t.Improved}, with notes {t.NotedSpots}");
        say($"   [{mode}] harms: {(t.Harms.Count == 0 ? "none" : string.Join(", ", t.Harms.OrderBy(k => k.Key).Select(k => $"{k.Key} {k.Value}")))}");
        say($"   [{mode}] judging a press (all its spots, one thread): median {Pct(0.5):F0} ms, 90% {Pct(0.9):F0} ms, " +
            $"max {(times.Count == 0 ? 0 : times[^1]):F0} ms; checks after the drop {t.CheckMs / 1000:F1} s wall");
        foreach (var (ms, spots, where) in t.PressTimes.OrderByDescending(p => p.Ms).Take(3))
            say($"      slow: {ms:F0} ms for {spots} spots: {where}");
    }
}
