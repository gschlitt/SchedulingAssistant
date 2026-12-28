using System.Diagnostics;
using TermPoint.Data;
using TermPoint.Data.Repositories;
using TermPoint.Models;
using TermPoint.Services;
using TermPoint.Services.Access;
using TermPoint.Services.Access.Guidance;
using TermPoint.ViewModels.Access;
using TermPoint.ViewModels.GridView;
using TermPoint.ViewModels.Management;
using Xunit;
using Xunit.Abstractions;

namespace TermPoint.Tests;

/// <summary>
/// The registration risk of every watch of a timetable with the figures behind each decision, to tune
/// <see cref="RegistrationTuning"/> on a new timetable (Greg, 2026-12-28). It asks the same code as the watch's page and holds no
/// rule of its own; it reads no database, so it can become a dev tool as it is.
/// </summary>
internal static class RegistrationRiskReport
{
    /// <summary>Writes the report.</summary>
    /// <param name="inputs">The timetable.</param>
    /// <param name="watches">Its watches, with their goals.</param>
    /// <param name="only">The names of the watches to report on; empty for all.</param>
    /// <param name="nameOf">A watch's name by its id.</param>
    /// <param name="write">Takes each line.</param>
    /// <param name="limit">The time for each watch's prices; null for the app's.</param>
    public static void Write(AccessInputs inputs, IReadOnlyList<AccessWatch> watches, IReadOnlyCollection<string> only,
        Func<string, string> nameOf, Action<string> write, TimeSpan? limit = null)
    {
        var (model, seats) = SeatState.SeatsOnly(inputs, watches, null, null);
        foreach (var watch in watches.OrderBy(w => nameOf(w.TagId), StringComparer.Ordinal))
        {
            string name = nameOf(watch.TagId);
            if (only.Count > 0 && !only.Contains(name)) continue;
            if (RegistrationRiskFinder.Find(inputs, watches, watch.TagId, model, seats) is not { } risk) continue;
            var linked = seats.GroupOf(watch.TagId)?.WatchIds.Where(id => id != watch.TagId).Select(nameOf).ToList() ?? [];
            write($"{name}: {risk.LeftOut:F1} of {risk.Students} left out{(risk.SizesAssumed ? " (made-up sizes)" : "")}"
                + (linked.Count > 0 ? $", registering with {string.Join(", ", linked)}" : ""));
            if (risk.Cause is not null) write("    cause named by its sections; the figures below are for comparison");
            var clock = Stopwatch.StartNew();
            if (RegistrationPrices.Measure(inputs, watch, model, seats, limit) is not { } report) { write("    no solver"); continue; }
            write($"    {report.Replayed} replayed in {clock.Elapsed.TotalSeconds:F1} s{(report.TimedOut ? " (out of time)" : "")}, {report.Failed} failed; "
                + $"unexplained {Share(report, report.Unexplained)}, lost to other watches' choices {Share(report, report.ByOthers)}");
            foreach (var part in report.Parts.Take(4))
                write($"    part {Share(report, part.Loss),5}  {Name(inputs, part.Part)}"
                    + (part.Room is { } room ? $": {room.Seats} seats, {room.Students} students of {room.Watches} watch(es), spare {room.Spare} = {room.Spare / risk.LeftOut:P0} of those left out" : ""));
            foreach (var pair in report.Pairs.Take(3))
                write($"    pair {Share(report, pair.Loss),5}  {Name(inputs, pair.First)} + {Name(inputs, pair.Second)}"
                    + (report.Parts.Count > 0 ? $" ({pair.Loss / report.Parts[0].Loss:P0} of the top part)" : ""));
            write("    => " + (PartsCause.Of(report, risk.LeftOut) switch
            {
                null => "no cause",
                { Second: { } second } cause => $"pair: {Name(inputs, cause.First)} + {Name(inputs, second)}",
                { } cause => $"tight part: {Name(inputs, cause.First)}",
            }));
        }
    }

    private static string Share(PriceReport report, double loss) => report.Lost > 0 ? $"{loss / report.Lost:P0}" : "-";

    private static string Name(AccessInputs inputs, PartKey part) =>
        inputs.CourseCode(part.CourseId) + " " + AccessText.PluralWord(AccessText.PartWord(inputs, part.ComponentTypeId));
}

/// <summary>
/// Runs <see cref="RegistrationRiskReport"/> over a database. Skipped unless asked for:
/// <c>TERMPOINT_RISK_REPORT</c> is the database's path (a copy is read). Optional: <c>TERMPOINT_RISK_WATCHES</c>, names separated by commas;
/// <c>TERMPOINT_RISK_GOALS</c>, "alone" (each watch by itself, at the most it can hold; the default), "together" (linked watches at
/// the same share of their most, the largest at which they still fit) or "saved" (the goals in the file);
/// <c>TERMPOINT_RISK_SECONDS</c>, the time for each watch's prices. The lines are in the test's output.
/// </summary>
public sealed class RegistrationRiskReportTests(ITestOutputHelper output)
{
    /// <summary>Writes the report asked for; passes when nothing is asked for.</summary>
    [Fact]
    public void WriteReport()
    {
        if (Environment.GetEnvironmentVariable("TERMPOINT_RISK_REPORT") is not { Length: > 0 } path) return;
        var only = (Environment.GetEnvironmentVariable("TERMPOINT_RISK_WATCHES") ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        string goals = Environment.GetEnvironmentVariable("TERMPOINT_RISK_GOALS") ?? "alone";
        TimeSpan? limit = double.TryParse(Environment.GetEnvironmentVariable("TERMPOINT_RISK_SECONDS"), out double s) ? TimeSpan.FromSeconds(s) : null;
        var copy = Path.Combine(Path.GetTempPath(), $"risk-report-{Guid.NewGuid():N}.db");
        File.Copy(path, copy);
        try
        {
            using var db = new DatabaseContext(copy);
            var sections = new SectionRepository(db);
            var store = new SectionStore();
            var state = AccessStateTestSupport.For(db, store, new GridChangeNotifier());
            var semester = new SemesterRepository(db).GetAll().First(x => sections.GetAll(x.Id).Count > 0);
            store.Reload(sections, [semester.Id]);
            var inputs = state.Current.Semesters[semester.Id].Inputs;
            var tags = new SchedulingEnvironmentRepository(db).GetAll(SchedulingEnvironmentTypes.Tag).ToDictionary(t => t.Id);
            var watches = tags.Values.Select(t => AccessWatch.FromTag(t) with { StudentsChoose = true })
                .Where(w => w.CoveredSections(inputs).Count > 0 && (goals != "alone" || only.Length == 0 || only.Contains(tags[w.TagId].Name))).ToList();
            string NameOf(string id) => tags[id].Name;

            if (goals != "saved") watches = watches.Select(w => w with { Students = MostOf(inputs, w) }).ToList();
            if (goals == "together") watches = Fitting(inputs, watches);
            if (goals != "alone") RegistrationRiskReport.Write(inputs, watches, only, NameOf, output.WriteLine, limit);
            else foreach (var watch in watches) RegistrationRiskReport.Write(inputs, [watch], only, NameOf, output.WriteLine, limit);
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            foreach (var f in new[] { copy, copy + "-wal", copy + "-shm" }) File.Delete(f);
        }
    }

    /// <summary>The most students a watch can hold by itself; null when it has no capacities or no limit.</summary>
    private static int? MostOf(AccessInputs inputs, AccessWatch watch)
    {
        const int beyondAny = 5000;
        return SeatCheck.MostSeatedTogether(inputs, [watch with { Students = beyondAny }], null, out _) is { Seated: > 0 and < beyondAny } most ? most.Seated : null;
    }

    /// <summary>Each group of linked watches at the same share of their goals, the largest whole percentage at which they all still fit.</summary>
    private static List<AccessWatch> Fitting(AccessInputs inputs, List<AccessWatch> watches)
    {
        var result = watches.Where(w => w.Students is null).ToList();
        var groups = SeatModel.Build(inputs, watches).Groups.Select(g => watches.Where(w => g.WatchIds.Contains(w.TagId)).ToList());
        foreach (var group in groups)
        {
            List<AccessWatch> At(int percent) => group.Select(w => w with { Students = Math.Max(1, w.Students!.Value * percent / 100) }).ToList();
            int fits = 1, over = 101;
            while (over - fits > 1)
            {
                int mid = (fits + over) / 2;
                var goals = At(mid);
                if (SeatCheck.MostSeatedTogether(inputs, goals, null, out _)?.Seated == goals.Sum(w => w.Students)) fits = mid; else over = mid;
            }
            result.AddRange(At(fits));
        }
        return result;
    }
}
