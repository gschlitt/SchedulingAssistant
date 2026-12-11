using Microsoft.Data.Sqlite;
using TermPoint.Data;
using TermPoint.Data.Repositories;
using TermPoint.Models;
using TermPoint.Services.Access;
using TermPoint.Services.Access.Guidance;
using TermPoint.ViewModels.Management;

namespace RegistrationSafetySpike;

/// <summary>
/// The setup shared by the <c>--seats</c> and <c>--orders</c> modes: reads the three CSV files, copies the database to a
/// temp file, loads the semester, writes the real section caps into memory, builds the watch inputs, and works out per
/// course which programs are tagged on it and how many outsiders it has.
/// </summary>
internal sealed class SeatSetup
{
    /// <summary>The database the spike reads (copied, never written).</summary>
    public const string DbPath = @"C:\ProgramData\TermPoint\DEMO\FAS-TT.db";

    /// <summary>The semester analysed.</summary>
    public const string SemesterName = "Winter Term 1";

    private const string Dir = @"C:\ProgramData\TermPoint\UBC\";
    private const string SectionsCsv = Dir + "UBC_Engineering_WinterTerm1_import_tagged_checked_capped_ubcfinder.csv";
    private const string ProgramsCsv = Dir + "UBC_Engineering_WinterTerm1_program_capacities_checked_ubcfinder.csv";
    private const string CoursesCsv = Dir + "UBC_Engineering_WinterTerm1_course_sizes_checked_ubcfinder.csv";

    /// <summary>The most slates listed for one watch; reaching it means "too many".</summary>
    public const int SlateCap = RealData.WholeSlateCap;

    /// <summary>Everything read from the three CSV files.</summary>
    /// <param name="Sections">The capped section rows.</param>
    /// <param name="ProgramN">Cohort size per program name.</param>
    /// <param name="CourseSizes">The course-size rows.</param>
    public sealed record CsvInputs(List<Dictionary<string, string>> Sections, Dictionary<string, int> ProgramN,
        List<Dictionary<string, string>> CourseSizes);

    /// <summary>The semester chosen.</summary>
    public Semester Semester { get; private init; } = null!;

    /// <summary>The semester's sections, with the CSV capacities written in (in memory only).</summary>
    public List<Section> Secs { get; private init; } = [];

    /// <summary>The courses by id.</summary>
    public Dictionary<string, Course> Courses { get; private init; } = [];

    /// <summary>The timetable the watches are judged on (no proposal).</summary>
    public AccessInputs Inputs { get; private init; } = null!;

    /// <summary>Section id to global index (the position in <see cref="Secs"/>).</summary>
    public Dictionary<string, int> GIndex { get; private init; } = [];

    /// <summary>The CSV inputs.</summary>
    public CsvInputs CsvData { get; private init; } = null!;

    /// <summary>Each program's tag (null when the database has no such tag), in CSV order.</summary>
    public Dictionary<string, SchedulingEnvironmentValue?> ProgramTag { get; private init; } = [];

    /// <summary>Program name per tag id.</summary>
    public Dictionary<string, string> ProgramNameById { get; private init; } = [];

    /// <summary>Ids of the sections that carried "Time varies".</summary>
    public HashSet<string> TimeVaries { get; private init; } = [];

    /// <summary>Summed cohort per course id of the programs tagged on it.</summary>
    public Dictionary<string, double> TotalN { get; private init; } = [];

    /// <summary>Seats reserved for outsiders per global section (used by the F model).</summary>
    public double[] OutReserve { get; private init; } = [];

    /// <summary>The programs tagged on each course id.</summary>
    public Dictionary<string, HashSet<string>> CourseProgs { get; private init; } = [];

    /// <summary>Outsiders per course id from the course-size CSV.</summary>
    public Dictionary<string, double> OutsOf { get; private init; } = [];

    /// <summary>Course code and section code, for display.</summary>
    /// <param name="s">The section.</param>
    /// <returns>For example "CIVL 200 101".</returns>
    public string Name(Section s) => $"{CodeOf(s)} {s.SectionCode}";

    /// <summary>The section's course calendar code, or "?".</summary>
    /// <param name="s">The section.</param>
    /// <returns>The code.</returns>
    public string CodeOf(Section s) => s.CourseId is not null && Courses.TryGetValue(s.CourseId, out var c) ? c.CalendarCode : "?";

    /// <summary>Reads the CSVs, copies the database to a temp file, opens it, runs <paramref name="body"/>, and cleans up.</summary>
    /// <param name="body">Receives the open temp database and the CSV inputs.</param>
    /// <exception cref="IOException">An input file or the database cannot be read.</exception>
    public static void WithTempDb(Action<DatabaseContext, CsvInputs> body)
    {
        var inp = new CsvInputs(Csv.ReadTable(SectionsCsv),
            Csv.ReadTable(ProgramsCsv).ToDictionary(r => r["Program"].Trim(), r => int.Parse(r["Program Capacity (students)"])),
            Csv.ReadTable(CoursesCsv));
        string temp = Path.Combine(Path.GetTempPath(), $"rss-{Guid.NewGuid():N}.db");
        File.Copy(DbPath, temp);
        if (File.Exists(DbPath + "-wal")) File.Copy(DbPath + "-wal", temp + "-wal");
        try
        {
            using var ctx = new DatabaseContext(temp);
            body(ctx, inp);
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            foreach (var f in new[] { temp, temp + "-wal", temp + "-shm" })
                try { File.Delete(f); } catch { /* best effort */ }
        }
    }

    private static string Key(string code, string section) => code.Replace(" ", "") + "|" + section.Trim();

    /// <summary>Loads the semester, rewrites capacities in memory, builds the inputs and the per-course program facts.</summary>
    /// <param name="ctx">The temp copy of the database.</param>
    /// <param name="inp">The CSV inputs.</param>
    /// <param name="say">Output sink for the setup lines.</param>
    /// <param name="flags">Collects self-check mismatches and flags.</param>
    /// <returns>The setup, or null when the semester does not exist.</returns>
    public static SeatSetup? Load(DatabaseContext ctx, CsvInputs inp, Action<string> say, List<string> flags)
    {
        var sectionRepo = new SectionRepository(ctx);
        var env = new SchedulingEnvironmentRepository(ctx);
        var tags = env.GetAll(SchedulingEnvironmentTypes.Tag);
        var types = env.GetAll(SchedulingEnvironmentTypes.SectionType);
        var courses = new CourseRepository(ctx).GetAll().ToDictionary(c => c.Id);
        var setUp = new AccessChecksSetupRepository(ctx).IsSetUp();
        var suggestion = sectionRepo.GetSectionTypeIdsByCourse();

        var semesters = new SemesterRepository(ctx).GetAll().Where(s => s.Name == SemesterName)
            .Select(s => (Sem: s, Secs: sectionRepo.GetAll(s.Id))).OrderByDescending(t => t.Secs.Count).ToList();
        if (semesters.Count == 0) { say($"No semester named {SemesterName}."); return null; }
        if (semesters.Count > 1) say($"NOTE: {semesters.Count} semesters named {SemesterName}; using the one with most sections ({semesters[0].Secs.Count}).");
        var secs = semesters[0].Secs;
        string CodeOf(Section s) => s.CourseId is not null && courses.TryGetValue(s.CourseId, out var c) ? c.CalendarCode : "?";
        string Name(Section s) => $"{CodeOf(s)} {s.SectionCode}";

        // 1. "Time varies" before the tags are replaced.
        var tvTag = tags.FirstOrDefault(t => t.Name == "Time varies");
        var timeVaries = tvTag is null ? new HashSet<string>() : secs.Where(s => s.TagIds.Contains(tvTag.Id)).Select(s => s.Id).ToHashSet();
        say($"DB copied fresh: {File.GetLastWriteTime(DbPath):yyyy-MM-dd HH:mm:ss} ({new FileInfo(DbPath).Length:N0} bytes; -wal {(File.Exists(DbPath + "-wal") ? new FileInfo(DbPath + "-wal").Length.ToString("N0") : "none")} bytes)");
        say($"== Setup: {secs.Count} DB sections in {SemesterName}; {timeVaries.Count} carry \"Time varies\"");

        // 2. Capacities from the CSV; the DB's own tags are kept.
        var programTag = inp.ProgramN.Keys.ToDictionary(p => p, p => tags.FirstOrDefault(t => t.Name == p));
        foreach (var (p, t) in programTag.Where(kv => kv.Value is null)) flags.Add($"Program tag '{p}' is not a DB tag");
        var byKey = new Dictionary<string, Section>();
        foreach (var s in secs) if (!byKey.TryAdd(Key(CodeOf(s), s.SectionCode), s)) flags.Add($"Duplicate DB section {Name(s)}");
        var matched = new HashSet<string>(); var unmatchedRows = new List<string>(); var droppedTags = new HashSet<string>();
        foreach (var row in inp.Sections)
        {
            string k = Key(row["Subject"] + row["Course Number"], row["Section Code"]);
            if (!byKey.TryGetValue(k, out var s)) { unmatchedRows.Add($"{row["Subject"]} {row["Course Number"]} {row["Section Code"]}"); continue; }
            matched.Add(s.Id);
            s.Capacity = int.TryParse(row["Capacity"], out int cap) ? cap : null;
        }
        var programIds = programTag.Values.Where(t => t is not null).Select(t => t!.Id).ToHashSet();
        var unmatchedSecs = secs.Where(s => !matched.Contains(s.Id)).ToList();
        say($"CSV rows {inp.Sections.Count}: matched {matched.Count}, unmatched rows {unmatchedRows.Count}" +
            (unmatchedRows.Count > 0 ? " [" + string.Join(", ", unmatchedRows.Take(30)) + (unmatchedRows.Count > 30 ? ", ..." : "") + "]" : ""));
        say($"DB sections not in the CSV: {unmatchedSecs.Count}; of them carrying a program tag in the DB: {unmatchedSecs.Count(s => s.TagIds.Any(programIds.Contains))}; " +
            $"with Time varies: {unmatchedSecs.Count(s => timeVaries.Contains(s.Id))}" +
            (unmatchedSecs.Count > 0 ? " [" + string.Join(", ", unmatchedSecs.Take(30).Select(Name)) + (unmatchedSecs.Count > 30 ? ", ..." : "") + "]" : ""));
        if (droppedTags.Count > 0) say("Tag names in the CSV that are not among the programs (dropped): " + string.Join(", ", droppedTags));

        // 3. Inputs and per-course facts.
        var inputs = new AccessInputs(secs, courses, types, setUp, suggestion);
        var gIndex = secs.Select((s, i) => (s.Id, i)).ToDictionary(t => t.Id, t => t.i);
        var programNameById = programTag.Where(kv => kv.Value is not null).ToDictionary(kv => kv.Value!.Id, kv => kv.Key);
        var (totalN, outReserve, courseProgs, outsOf) = Reservations(inp, secs, courses, programNameById, gIndex, flags);
        return new SeatSetup
        {
            Semester = semesters[0].Sem, Secs = secs, Courses = courses, Inputs = inputs, GIndex = gIndex, CsvData = inp,
            ProgramTag = programTag, ProgramNameById = programNameById, TimeVaries = timeVaries,
            TotalN = totalN, OutReserve = outReserve, CourseProgs = courseProgs, OutsOf = outsOf,
        };
    }

    /// <summary>
    /// The programs whose watch can be run (status Checked and a full slate), in CSV order; the others are added to
    /// <paramref name="skipped"/> as they are passed. The sequence is lazy: <paramref name="skipped"/> is complete only
    /// once it has been enumerated to the end.
    /// </summary>
    /// <param name="skipped">Receives a description of each skipped program.</param>
    /// <returns>Program name, watch and facts of each runnable program.</returns>
    public IEnumerable<(string Name, AccessWatch Watch, WatchFacts Facts)> Eligible(List<string> skipped)
    {
        foreach (var (progName, tag) in ProgramTag)
        {
            if (tag is null) { skipped.Add($"{progName} (no tag)"); continue; }
            var watch = new AccessWatch(tag.Id, tag.WatchMultiCampus);
            if (watch.CoveredSections(Inputs).Count == 0) { skipped.Add($"{progName} (no sections)"); continue; }
            var facts = WatchFacts.Of(Inputs, watch);
            if (facts.Status != WatchStatus.Checked || !facts.HasFullSlate) { skipped.Add($"{progName} ({facts.Status}, full slate {facts.HasFullSlate})"); continue; }
            yield return (progName, watch, facts);
        }
    }

    /// <summary>
    /// Works out, per course, which programs are tagged on its sections (in the checked CSV), their summed cohort, and
    /// the outsiders: course size minus that sum, reserved over each component's capped sections in proportion to cap.
    /// </summary>
    /// <param name="inp">The CSV inputs.</param>
    /// <param name="secs">The semester's sections (tags already replaced).</param>
    /// <param name="courses">Courses by id.</param>
    /// <param name="programNameById">Program name per tag id.</param>
    /// <param name="gIndex">Section id to global index.</param>
    /// <param name="flags">Collects flags.</param>
    /// <returns>Summed cohort per course id, outsider seats reserved per global section, programs per course id, and outsiders per course id.</returns>
    private static (Dictionary<string, double> TotalN, double[] OutReserve, Dictionary<string, HashSet<string>> Programs, Dictionary<string, double> OutsidersOf)
        Reservations(CsvInputs inp, List<Section> secs, Dictionary<string, Course> courses, Dictionary<string, string> programNameById,
            Dictionary<string, int> gIndex, List<string> flags)
    {
        var progs = new Dictionary<string, HashSet<string>>();
        foreach (var s in secs.Where(s => s.CourseId is not null))
        {
            if (!progs.TryGetValue(s.CourseId!, out var set)) progs[s.CourseId!] = set = [];
            foreach (var id in s.TagIds) if (programNameById.TryGetValue(id, out var pn)) set.Add(pn);
        }
        var totalN = progs.ToDictionary(kv => kv.Key, kv => (double)kv.Value.Sum(q => inp.ProgramN[q]));
        var reserve = new double[secs.Count];
        var outsOf = new Dictionary<string, double>();
        var byCode = courses.Values.GroupBy(c => c.CalendarCode.Replace(" ", "")).ToDictionary(g => g.Key, g => g.First().Id);
        var component = secs.Where(s => s.CourseId is not null).GroupBy(s => (s.CourseId!, s.SectionTypeId)).ToList();
        foreach (var cs in inp.CourseSizes)
        {
            if (!byCode.TryGetValue(cs["Course"].Replace(" ", ""), out var cid)) { flags.Add($"Course-size row {cs["Course"]} has no DB course"); continue; }
            double size = double.Parse(cs.Single(kv => kv.Key.StartsWith("Term 1 Course Size")).Value);
            double outs = Math.Max(0, size - totalN.GetValueOrDefault(cid));
            outsOf[cid] = outs;
            foreach (var comp in component.Where(g => g.Key.Item1 == cid))
            {
                double capSum = comp.Where(s => s.Capacity is not null).Sum(s => (double)s.Capacity!);
                if (capSum <= 0) continue;
                foreach (var s in comp) if (s.Capacity is int c) reserve[gIndex[s.Id]] += outs * c / capSum;
            }
        }
        return (totalN, reserve, progs, outsOf);
    }
}
