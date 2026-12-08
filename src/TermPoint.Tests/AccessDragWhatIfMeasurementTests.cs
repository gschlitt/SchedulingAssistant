using System.Diagnostics;
using System.IO;
using TermPoint.Data;
using TermPoint.Data.Repositories;
using TermPoint.Models;
using TermPoint.Services;
using TermPoint.Services.Access;
using TermPoint.ViewModels.Management;
using Xunit;
using Xunit.Abstractions;

namespace TermPoint.Tests;

/// <summary>
/// Access Analyzer piece G: times the drag line's what-if on real data. While a meeting is held over a spot, the
/// moved section is laid over the saved sections as a <see cref="Proposal"/>, the watches covering it are analysed
/// again and compared with the saved analyses (<see cref="AccessChanges.Compare(SemesterAccess, SemesterAccess)"/>). The question it answers: can
/// this run on every snapped spot within a frame, or must it wait for the pointer to rest? Sweeps every meeting of
/// every watched section over every weekday at half-hour starts, 8:00 to 20:00. Works on a temporary copy of
/// <see cref="AccessEngineMeasurementTests.SourceDbPath"/>; writes to the test output and to
/// <c>%TEMP%\access-drag-whatif-measurement.txt</c>.
/// </summary>
public sealed class AccessDragWhatIfMeasurementTests(ITestOutputHelper output)
{
    /// <summary>Loads the largest semester, then times one what-if per (meeting, day, start) and reports the spread.</summary>
    [FactRequiresUbcDemoDb]
    public void MeasureDragWhatIfOnUbc()
    {
        string temp = Path.Combine(Path.GetTempPath(), $"access-dragmeasure-{Guid.NewGuid():N}.db");
        File.Copy(AccessEngineMeasurementTests.SourceDbPath, temp);
        var lines = new List<string>();
        void Say(string s) { lines.Add(s); output.WriteLine(s); }
        try
        {
            AccessInputs inputs;
            List<SchedulingEnvironmentValue> tags;
            using (var db = new DatabaseContext(temp))
            {
                var sectionRepo = new SectionRepository(db);
                var semester = new SemesterRepository(db).GetAll()
                    .OrderByDescending(s => sectionRepo.CountBySemesterId(s.Id)).First();
                var env = new SchedulingEnvironmentRepository(db);
                tags = env.GetAll(SchedulingEnvironmentTypes.Tag);
                // Watched tags only when there are some, unless TERMPOINT_ACCESS_ALL_TAGS is set; otherwise every
                // tag stands in for a watch (as piece C did), the harsher case.
                bool allTags = Environment.GetEnvironmentVariable("TERMPOINT_ACCESS_ALL_TAGS") is { Length: > 0 };
                if (!allTags && tags.Any(t => t.IsAccessWatch)) tags = tags.Where(t => t.IsAccessWatch).ToList();
                inputs = new AccessInputs(
                    sectionRepo.GetAll(semester.Id),
                    new CourseRepository(db).GetAll().ToDictionary(c => c.Id),
                    env.GetAll(SchedulingEnvironmentTypes.SectionType),
                    new AccessChecksSetupRepository(db).IsSetUp(),
                    sectionRepo.GetSectionTypeIdsByCourse());
                Say($"Semester {semester.Name}: {inputs.Sections.Count} sections, {tags.Count} watches");
            }

            // The saved state, as AccessState holds it: every watch analysed once.
            var watches = tags.Select(t => (Tag: t, Watch: new AccessWatch(t.Id, t.WatchMultiCampus))).ToList();
            var saved = watches.ToDictionary(w => w.Tag.Id, w => AccessAnalyzer.Analyze(inputs, w.Watch));
            SemesterAccess Semester(AccessInputs view, IEnumerable<(SchedulingEnvironmentValue Tag, AccessWatch Watch)> ws,
                Func<string, Analysis> analysis) =>
                new(inputs.Sections[0].SemesterId, view,
                    ws.Select(w => new WatchAccess(w.Tag, w.Watch, [], () => analysis(w.Tag.Id))).ToList());

            var watched = inputs.Sections.Where(s => s.Schedule.Count > 0 && watches.Any(w => s.TagIds.Contains(w.Tag.Id))).ToList();
            var times = new List<(double Ms, string Where, int Watches, int Changes)>();
            int spots = 0, speaking = 0;
            // Moves needed (2026-12-03): with no full slate before and after, how often the fewest moves change while
            // the courses that fit do not, and what the fewest-moves search costs on its own.
            int noSlatePairs = 0, movesChanged = 0, movesOnly = 0;
            var movesMs = new List<double>();
            // Warm-up so the JIT does not count.
            for (int i = 0; i < Math.Min(5, watched.Count); i++) WhatIf(watched[i], 0, 1, 600);

            foreach (var section in watched)
                for (int m = 0; m < section.Schedule.Count; m++)
                    for (int day = 1; day <= 5; day++)
                        for (int start = 480; start + section.Schedule[m].DurationMinutes <= 1200; start += 30)
                        {
                            var r = WhatIf(section, m, day, start);
                            if (r is null) continue;
                            spots++;
                            if (r.Value.Changes > 0) speaking++;
                            times.Add(r.Value);
                        }

            var sorted = times.Select(t => t.Ms).OrderBy(x => x).ToArray();
            double P(double q) => sorted[(int)Math.Min(sorted.Length - 1, Math.Floor(q * sorted.Length))];
            Say($"{spots} spots over {watched.Count} watched sections; {speaking} would show a line");
            Say($"what-if ms: median {P(0.5):F2}, p90 {P(0.9):F2}, p99 {P(0.99):F2}, max {sorted[^1]:F2}");
            var mm = movesMs.OrderBy(x => x).ToArray();
            Say($"no-full-slate watch analyses: {noSlatePairs}; moves needed changed in {movesChanged}, of which the courses that fit did not in {movesOnly}");
            if (mm.Length > 0)
                Say($"fewest-moves search alone, ms: median {mm[mm.Length / 2]:F2}, p90 {mm[(int)(0.9 * mm.Length)]:F2}, p99 {mm[(int)Math.Min(mm.Length - 1, 0.99 * mm.Length)]:F2}, max {mm[^1]:F2}");
            Say("");
            Say("slowest 10: ms | section, meeting -> day start | watches re-analysed | lines");
            foreach (var t in times.OrderByDescending(t => t.Ms).Take(10))
                Say($"{t.Ms:F2} | {t.Where} | {t.Watches} | {t.Changes}");

            // Per section the slowest spot, grouped by how many watches cover it.
            Say("");
            Say("watches covering the section | spots | median ms | max ms");
            foreach (var g in times.GroupBy(t => t.Watches).OrderBy(g => g.Key))
            {
                var ms = g.Select(t => t.Ms).OrderBy(x => x).ToArray();
                Say($"{g.Key} | {ms.Length} | {ms[ms.Length / 2]:F2} | {ms[^1]:F2}");
            }

            (double Ms, string Where, int Watches, int Changes)? WhatIf(Section section, int meeting, int day, int start)
            {
                var sw = Stopwatch.StartNew();
                var move = MeetingMover.Move(section.Schedule, meeting, day, start, moveAlone: true);
                if (!move.IsOk) return null;
                var moved = SectionListViewModel.CloneSection(section);
                moved.Schedule = move.Schedule!;
                var view = inputs.With(new Proposal([moved], []));
                var covering = watches.Where(w => section.TagIds.Contains(w.Tag.Id)).ToList();
                var after = covering.ToDictionary(w => w.Tag.Id, w => AccessAnalyzer.Analyze(view, w.Watch));
                var changes = AccessChanges.Compare(
                    Semester(inputs, covering, id => saved[id]),
                    Semester(view, covering, id => after[id]));
                double ms = sw.Elapsed.TotalMilliseconds;
                foreach (var w in covering)
                {
                    Analysis was = saved[w.Tag.Id], now = after[w.Tag.Id];
                    if (AccessChanges.HasFullSlate(was) || AccessChanges.HasFullSlate(now) || was.IsIncomplete || now.IsIncomplete
                        || was.Health == AccessHealth.TooLarge || now.Health == AccessHealth.TooLarge) continue;
                    noSlatePairs++;
                    if (was.FewestMoves.MovesNeeded != now.FewestMoves.MovesNeeded)
                    {
                        movesChanged++;
                        if (AccessChanges.Compare(w.Tag.Id, was, now).Partial == 0) movesOnly++;
                    }
                    var fm = Stopwatch.StartNew();
                    _ = FewestMoves.Find(now.Groups, now.Search, null);
                    movesMs.Add(fm.Elapsed.TotalMilliseconds);
                }
                return (ms, $"{section.SectionCode} {section.CourseId?[..Math.Min(8, section.CourseId.Length)]} m{meeting} -> d{day} {start / 60}:{start % 60:D2}",
                    covering.Count, changes.Count);
            }
        }
        finally
        {
            File.WriteAllLines(Path.Combine(Path.GetTempPath(), "access-drag-whatif-measurement.txt"), lines);
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            foreach (var f in new[] { temp, temp + "-wal", temp + "-shm" })
                try { File.Delete(f); } catch { /* best effort */ }
        }
    }
}
