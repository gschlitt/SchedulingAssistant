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
/// Layer 4, shape survey: for every watch of every semester of an institution's real data, its size and how long
/// each piece of the engine takes on it, so we learn which watches are big enough to break which piece before
/// redesigning. Every tag that covers sections is a watch. Per watch: sections, parts, the largest part, full slates
/// (counted up to <see cref="SlateCap"/>), the time for its facts and its problem list, and the seat check and the
/// seat state with signups (size the median seat cap of its sections, a stand-in), each with its status.
///
/// <para>A piece that runs longer than <see cref="PieceLimitSeconds"/> is abandoned and reported as such (its work
/// keeps running in the background until it ends, so later times in the same run may be inflated). Works on a temporary
/// copy of each database. Appends to <c>%TEMP%\guidance-shape-&lt;school&gt;.txt</c> as it goes, so a long run can be
/// read part way. Fails only if the survey itself throws.</para>
/// </summary>
public sealed class GuidanceRealDataShapeTests(ITestOutputHelper output)
{
    private const string Gt = @"C:\ProgramData\TermPoint\GT\ENGR-TT.db";
    private const string UofT = @"C:\ProgramData\TermPoint\UOFT\ENG-TT.db";
    private const string UVic = @"C:\ProgramData\TermPoint\UVIC\ENG-TT.db";

    /// <summary>The most full slates counted.</summary>
    private const int SlateCap = 2_000_000;

    /// <summary>The longest one piece may run before it is abandoned.</summary>
    private const int PieceLimitSeconds = 120;

    /// <summary>Georgia Tech.</summary>
    [FactRequiresDbFile(Gt)]
    public void ShapeGeorgiaTech() => Survey(Gt, "gt");

    /// <summary>University of Toronto.</summary>
    [FactRequiresDbFile(UofT)]
    public void ShapeToronto() => Survey(UofT, "uoft");

    /// <summary>University of Victoria.</summary>
    [FactRequiresDbFile(UVic)]
    public void ShapeVictoria() => Survey(UVic, "uvic");

    /// <summary>The UBC Engineering demo data.</summary>
    [FactRequiresUbcDemoDb]
    public void ShapeUbcDemo() => Survey(AccessEngineMeasurementTests.SourceDbPath, "ubc");

    /// <summary>A piece's result: its text, its time, and whether it was abandoned.</summary>
    private sealed record Piece(string Text, double Ms, bool Abandoned)
    {
        /// <summary>The piece as report text.</summary>
        public override string ToString() => Abandoned ? $">{PieceLimitSeconds} s (abandoned)" : $"{Text} ({Ms:F0} ms)";
    }

    /// <summary>Runs a piece of work with a time limit.</summary>
    /// <param name="work">The work, returning its report text.</param>
    /// <returns>The piece.</returns>
    private static Piece Run(Func<string> work)
    {
        var sw = Stopwatch.StartNew();
        var task = Task.Run(work);
        if (!task.Wait(TimeSpan.FromSeconds(PieceLimitSeconds))) return new Piece("", sw.Elapsed.TotalMilliseconds, true);
        return new Piece(task.Result, sw.Elapsed.TotalMilliseconds, false);
    }

    /// <summary>Surveys one database (see the class remarks).</summary>
    /// <param name="source">The database, only ever copied.</param>
    /// <param name="label">A short name for the report file.</param>
    private void Survey(string source, string label)
    {
        string temp = Path.Combine(Path.GetTempPath(), $"guidance-shape-{Guid.NewGuid():N}.db");
        string report = Path.Combine(Path.GetTempPath(), $"guidance-shape-{label}.txt");
        File.Copy(source, temp);
        File.WriteAllText(report, "");
        void Say(string s) { output.WriteLine(s); File.AppendAllText(report, s + Environment.NewLine, new UTF8Encoding(false)); }
        var clock = Stopwatch.StartNew();
        try
        {
            using var db = new DatabaseContext(temp);
            var sectionRepo = new SectionRepository(db);
            var env = new SchedulingEnvironmentRepository(db);
            var tags = env.GetAll(SchedulingEnvironmentTypes.Tag);
            var types = env.GetAll(SchedulingEnvironmentTypes.SectionType);
            var typeName = types.ToDictionary(t => t.Id, t => t.Name);
            var courses = new CourseRepository(db).GetAll().ToDictionary(c => c.Id);
            var setUp = new AccessChecksSetupRepository(db).IsSetUp();
            var suggestion = sectionRepo.GetSectionTypeIdsByCourse();
            var rules = new SeatRules(new AccessSeatSettingsRepository(db).GetOveragePercent());
            Say($"== {label}: {Path.GetFileName(source)}; set up: {setUp}");
            Say("watch | sections | parts | largest part | full slates | facts | problems | seat check (size) | seats with signups");

            foreach (var semester in new SemesterRepository(db).GetAll())
            {
                var inputs = new AccessInputs(sectionRepo.GetAll(semester.Id), courses, types, setUp, suggestion, seatRules: rules);
                if (inputs.Sections.Count == 0) continue;
                Say($"-- {semester.Name}: {inputs.Sections.Count} sections");
                foreach (var tag in tags)
                {
                    var plain = AccessWatch.FromTag(tag) with { StudentsChoose = false, Students = null };
                    if (plain.CoveredSections(inputs).Count == 0) continue;
                    var caps = plain.CoveredSections(inputs).Select(inputs.CapOf).OfType<int>().Order().ToList();
                    int? size = caps.Count == 0 ? null : Math.Max(1, caps[caps.Count / 2]);

                    var search = WatchSearch.Of(inputs, plain);
                    string Part(ComponentGroup g) =>
                        $"{courses[g.CourseId].CalendarCode} {(g.ComponentTypeId is null ? "-" : typeName.GetValueOrDefault(g.ComponentTypeId, "?"))}";
                    var largest = search.Groups.OrderByDescending(g => g.All.Count).FirstOrDefault();
                    string shape = $"{tag.Name} | {plain.CoveredSections(inputs).Count} | {search.Groups.Count} | " +
                        $"{(largest is null ? "-" : $"{Part(largest)} {largest.All.Count}")}";
                    if (search.Status != WatchStatus.Checked)
                    {
                        Say($"{shape} | not checked: {search.Status}");
                        continue;
                    }

                    var slates = Run(() => { var c = search.Search.Count(SlateCap); return $"{c.Count}{(c.Capped ? "+" : "")}"; });
                    var facts = Run(() =>
                    {
                        var f = WatchFacts.Of(inputs, plain);
                        return $"{(f.HasFullSlate ? "full" : $"no full slate, {f.MovesNeeded?.ToString() ?? "?"} moves")}, " +
                            $"{f.StrandedIds.Count} stranded, {f.Narrowings.Count} narrowed";
                    });
                    var problems = Run(() =>
                    {
                        var p = WatchProblems.Of(inputs, plain);
                        return $"{p.Count}, {p.Sum(x => x.Options.Count)} options";
                    });
                    var seatCheck = size is null
                        ? new Piece("no caps", 0, false)
                        : Run(() =>
                        {
                            var ws = SeatCheck.Check(inputs, [plain with { Students = size }]).Watches.Single();
                            return $"{ws.Status}{(ws.Status == SeatStatus.Counted ? $", short {SeatFacts.Whole(ws.AloneShort)}" : "")} ({size})";
                        });
                    var signups = Run(() =>
                    {
                        var state = SeatState.Of(inputs, [plain with { Students = size, StudentsChoose = true }]);
                        var ws = state.Seats.Watches.SingleOrDefault();
                        return $"{(ws is null ? "no size" : ws.Status.ToString())}, {state.Signups.Count} signups, {state.Exposures.Count} notes";
                    });
                    Say($"{shape} | {slates} | {facts} | {problems} | {seatCheck} | {signups}");
                }
            }
        }
        finally
        {
            clock.Stop();
            Say($"Total time {clock.Elapsed.TotalSeconds:F1} s");
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            foreach (var f in new[] { temp, temp + "-wal", temp + "-shm" })
                try { File.Delete(f); } catch { /* best effort */ }
        }
    }
}
