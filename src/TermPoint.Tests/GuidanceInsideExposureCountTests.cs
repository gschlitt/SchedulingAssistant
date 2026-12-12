using System.Diagnostics;
using System.IO;
using System.Text;
using TermPoint.Data;
using TermPoint.Data.Repositories;
using TermPoint.Models;
using TermPoint.Services.Access;
using TermPoint.Services.Access.Guidance;
using TermPoint.ViewModels.Management;
using Xunit;
using Xunit.Abstractions;

namespace TermPoint.Tests;

/// <summary>
/// Counts the inside exposures (<see cref="InsideExposure"/>) on the real UBC Engineering data: for every semester and every
/// tag treated as a watch, the watch's facts are worked out and the findings reported with readable section codes.
/// Works on a temporary copy of the database (<see cref="AccessEngineMeasurementTests.SourceDbPath"/>). Writes its report
/// to the test output and to <c>%TEMP%\guidance-insideexposure-count.txt</c>; it fails only on an exception, never on counts.
/// </summary>
public sealed class GuidanceInsideExposureCountTests(ITestOutputHelper output)
{
    /// <summary>Counts and lists the inside exposures and narrowings of every watch in every semester.</summary>
    [FactRequiresUbcDemoDb]
    public void CountInsideExposuresOnUbcEngineering()
    {
        string temp = Path.Combine(Path.GetTempPath(), $"guidance-insideexposure-{Guid.NewGuid():N}.db");
        File.Copy(AccessEngineMeasurementTests.SourceDbPath, temp);
        var lines = new List<string>();
        void Say(string s) { lines.Add(s); output.WriteLine(s); }
        try
        {
            int watchesChecked = 0, withInsideExposure = 0, withNarrowing = 0, totalInsideExposures = 0, totalPairings = 0, notChecked = 0;
            var clock = Stopwatch.StartNew();
            using (var db = new DatabaseContext(temp))
            {
                var sectionRepo = new SectionRepository(db);
                var env = new SchedulingEnvironmentRepository(db);
                var tags = env.GetAll(SchedulingEnvironmentTypes.Tag);
                var types = env.GetAll(SchedulingEnvironmentTypes.SectionType);
                var typeName = types.ToDictionary(t => t.Id, t => t.Name);
                var courses = new CourseRepository(db).GetAll().ToDictionary(c => c.Id);
                var setUp = new AccessChecksSetupRepository(db).IsSetUp();
                var suggestion = sectionRepo.GetSectionTypeIdsByCourse();

                foreach (var semester in new SemesterRepository(db).GetAll())
                {
                    var inputs = new AccessInputs(sectionRepo.GetAll(semester.Id), courses, types, setUp, suggestion);
                    var byId = inputs.Sections.ToDictionary(s => s.Id, StringComparer.Ordinal);
                    string Name(string id) =>
                        byId.TryGetValue(id, out var s)
                            ? $"{(s.CourseId is not null && courses.TryGetValue(s.CourseId, out var c) ? c.CalendarCode : "?")} {s.SectionCode}"
                            : id;
                    string Part(PartKey p) =>
                        (courses.TryGetValue(p.CourseId, out var c) ? c.CalendarCode : p.CourseId)
                        + (p.ComponentTypeId is null ? "" : " " + (typeName.TryGetValue(p.ComponentTypeId, out var n) ? n : p.ComponentTypeId));

                    Say($"== {semester.Name}: {inputs.Sections.Count} sections");
                    foreach (var tag in tags)
                    {
                        var watch = new AccessWatch(tag.Id, tag.WatchMultiCampus);
                        if (watch.CoveredSections(inputs).Count == 0) continue;
                        var facts = WatchFacts.Of(inputs, watch);
                        if (facts.Status != WatchStatus.Checked || !facts.HasFullSlate) { notChecked++; continue; }
                        watchesChecked++;
                        if (facts.Narrowings.Count > 0) withNarrowing++;
                        if (facts.InsideExposures.Count == 0) continue;
                        withInsideExposure++;
                        totalInsideExposures += facts.InsideExposures.Count;
                        totalPairings += facts.InsideExposures.Sum(f => f.TrappedPairs.Count);
                        Say($"{tag.Name} | {semester.Name} | narrowings {facts.Narrowings.Count} | inside exposures {facts.InsideExposures.Count}");
                        foreach (var f in facts.InsideExposures)
                            Say($"    needy {Part(f.Needy)} (other part {Part(f.Offered)}): group [{string.Join(", ", f.GroupIds.Select(Name))}] " +
                                $"options [{string.Join(", ", f.OptionIds.Select(Name))}] outsiders [{string.Join(", ", f.OutsiderIds.Select(Name))}] " +
                                $"({f.TrappedPairs.Count} trapped pairings)");
                    }
                }
            }
            clock.Stop();
            Say("");
            Say($"Watches checked with a full slate: {watchesChecked} (not checked or without a full slate: {notChecked}); " +
                $"with at least one narrowing: {withNarrowing}; with at least one inside exposure: {withInsideExposure}; " +
                $"inside exposures in total: {totalInsideExposures} ({totalPairings} trapped pairings); time: {clock.Elapsed.TotalSeconds:F1} s");
        }
        finally
        {
            File.WriteAllLines(Path.Combine(Path.GetTempPath(), "guidance-insideexposure-count.txt"), lines, new UTF8Encoding(false));
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            foreach (var f in new[] { temp, temp + "-wal", temp + "-shm" })
                try { File.Delete(f); } catch { /* best effort */ }
        }
    }
}
