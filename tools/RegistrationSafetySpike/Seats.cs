using Microsoft.Data.Sqlite;
using TermPoint.Data;
using TermPoint.Data.Repositories;
using TermPoint.Models;
using TermPoint.Services.Access;
using TermPoint.Services.Access.Guidance;
using TermPoint.ViewModels.Management;

namespace RegistrationSafetySpike;

/// <summary>
/// The <c>--seats</c> mode: on UBC Engineering's Winter Term 1 program watches, compares today's even-shares model (E)
/// with real section caps and program sizes (S), per watch and then for all programs together.
/// </summary>
public static class Seats
{
    private const string DbPath = @"C:\ProgramData\TermPoint\DEMO\FAS-TT.db";
    private const string SemesterName = "Winter Term 1";
    private const string Dir = @"C:\ProgramData\TermPoint\UBC\";
    private const string SectionsCsv = Dir + "UBC_Engineering_WinterTerm1_import_tagged_checked_capped_ubcfinder.csv";
    private const string ProgramsCsv = Dir + "UBC_Engineering_WinterTerm1_program_capacities_checked_ubcfinder.csv";
    private const string CoursesCsv = Dir + "UBC_Engineering_WinterTerm1_course_sizes_checked_ubcfinder.csv";
    private const int SlateCap = RealData.WholeSlateCap;
    private const double Eps = 1e-4;

    /// <summary>One model's four measures for one watch (E or S).</summary>
    /// <param name="Short">Students short under managed enrolment (N minus the best placement).</param>
    /// <param name="R">Stretch r, or NaN when infeasible.</param>
    /// <param name="Worst">Students lost in the worst signup order.</param>
    /// <param name="TypA">Mean students lost, typical model A.</param>
    /// <param name="TypB">Mean students lost, typical model B.</param>
    /// <param name="MaxA">Largest students lost in a model A run.</param>
    /// <param name="MaxB">Largest students lost in a model B run.</param>
    private sealed record Measures(double Short, double R, double Worst, double TypA, double TypB, double MaxA, double MaxB);

    /// <summary>One run watch's results and its slates (kept for the joint section).</summary>
    private sealed class WatchRow
    {
        public string Name = ""; public int N, Parts, TimeVaries, Narrowings, ExactFits;
        public int[][] Slates = [];          // global section indexes
        public Measures E = null!, S = null!, F = null!;
        public int Stranded;
        public List<string> Diag = [];
        public double Seconds;
        public bool Cheap => Narrowings > 0 || ExactFits > 0;
    }

    /// <summary>Everything read from the three CSV files.</summary>
    private sealed record Inputs(List<Dictionary<string, string>> Sections, Dictionary<string, int> ProgramN,
        List<Dictionary<string, string>> CourseSizes);

    /// <summary>Runs the whole comparison and prints the report.</summary>
    /// <param name="say">Output sink.</param>
    /// <exception cref="IOException">An input file cannot be read.</exception>
    public static void Run(Action<string> say)
    {
        var flags = new List<string>();
        var inp = new Inputs(Csv.ReadTable(SectionsCsv),
            Csv.ReadTable(ProgramsCsv).ToDictionary(r => r["Program"].Trim(), r => int.Parse(r["Program Capacity (students)"])),
            Csv.ReadTable(CoursesCsv));
        string temp = Path.Combine(Path.GetTempPath(), $"rss-{Guid.NewGuid():N}.db");
        File.Copy(DbPath, temp);
        if (File.Exists(DbPath + "-wal")) File.Copy(DbPath + "-wal", temp + "-wal");
        try
        {
            using var ctx = new DatabaseContext(temp);
            RunOn(ctx, inp, say, flags);
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            foreach (var f in new[] { temp, temp + "-wal", temp + "-shm" })
                try { File.Delete(f); } catch { /* best effort */ }
        }
    }

    private static string Key(string code, string section) => code.Replace(" ", "") + "|" + section.Trim();

    /// <summary>Loads and rewrites the sections in memory, runs every watch, then the joint section.</summary>
    /// <param name="ctx">The temp copy of the database.</param>
    /// <param name="inp">The CSV inputs.</param>
    /// <param name="say">Output sink.</param>
    /// <param name="flags">Collects self-check mismatches and flags.</param>
    private static void RunOn(DatabaseContext ctx, Inputs inp, Action<string> say, List<string> flags)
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
        if (semesters.Count == 0) { say($"No semester named {SemesterName}."); return; }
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

        // 3. Watches.
        var inputs = new AccessInputs(secs, courses, types, setUp, suggestion);
        var gIndex = secs.Select((s, i) => (s.Id, i)).ToDictionary(t => t.Id, t => t.i);
        var programNameById = programTag.Where(kv => kv.Value is not null).ToDictionary(kv => kv.Value!.Id, kv => kv.Key);
        var (totalN, outReserve, courseProgs, outsOf) = Reservations(inp, secs, courses, programNameById, gIndex, flags);
        var rows = new List<WatchRow>(); var skipped = new List<string>(); var tooMany = new List<string>();
        int w = 0;
        foreach (var (progName, tag) in programTag)
        {
            if (tag is null) { skipped.Add($"{progName} (no tag)"); continue; }
            var watch = new AccessWatch(tag.Id, tag.WatchMultiCampus);
            if (watch.CoveredSections(inputs).Count == 0) { skipped.Add($"{progName} (no sections)"); continue; }
            var facts = WatchFacts.Of(inputs, watch);
            if (facts.Status != WatchStatus.Checked || !facts.HasFullSlate) { skipped.Add($"{progName} ({facts.Status}, full slate {facts.HasFullSlate})"); continue; }
            var row = RunWatch(progName, inp.ProgramN[progName], inputs, watch, facts, timeVaries, gIndex, w++, flags, totalN, outReserve, Name, out bool many);
            if (many) { tooMany.Add(progName); continue; }
            rows.Add(row!);
            say(Line(row!));
            foreach (var d in row!.Diag) say(d);
        }
        Summary(say, rows, skipped, tooMany, flags);
        Joint(say, flags, inp, secs, rows, programTag.Keys.Where(p => !rows.Any(r => r.Name == p)).ToList(), gIndex, outsOf, courseProgs, Name);
        say("");
        say($"== Flags and self-check mismatches ({flags.Count})");
        foreach (var f in flags) say("   " + f);
    }

    /// <summary>Works out one watch under both models.</summary>
    /// <param name="name">Program name.</param>
    /// <param name="cohort">Cohort size N.</param>
    /// <param name="inputs">The timetable.</param>
    /// <param name="watch">The watch.</param>
    /// <param name="facts">The watch's facts.</param>
    /// <param name="timeVaries">Ids of sections that carried "Time varies".</param>
    /// <param name="gIndex">Section id to global index.</param>
    /// <param name="watchNo">Counter for the simulation seeds.</param>
    /// <param name="flags">Collects flags.</param>
    /// <param name="totalN">Per course id, the summed cohort of the programs tagged on it.</param>
    /// <param name="outReserve">Seats reserved for outsiders per global section (used by F).</param>
    /// <param name="secName">Section display name.</param>
    /// <param name="tooMany">Whether the watch has too many slates to solve (the row is then incomplete).</param>
    /// <returns>The row.</returns>
    private static WatchRow? RunWatch(string name, int cohort, AccessInputs inputs, AccessWatch watch, WatchFacts facts,
        HashSet<string> timeVaries, Dictionary<string, int> gIndex, int watchNo, List<string> flags,
        Dictionary<string, double> totalN, double[] outReserve, Func<Section, string> secName, out bool tooMany)
    {
        var prep = new WatchPrep(inputs, watch);
        var listed = prep.ListSlates(SlateCap, out tooMany);
        if (tooMany) return null;
        var slates = prep.Indexed(listed);
        int n = prep.N; double N = cohort;
        var row = new WatchRow
        {
            Name = name, N = cohort, Parts = prep.Parts, TimeVaries = prep.Sections.Count(s => timeVaries.Contains(s.Id)),
            Narrowings = facts.Narrowings.Count, ExactFits = facts.ExactFits.Count, Stranded = facts.StrandedIds.Count,
            Slates = slates.Select(sl => sl.Select(v => gIndex[prep.Sections[v].Id]).ToArray()).ToArray(),
        };
        var seatsE = Enumerable.Range(0, n).Select(v => N / prep.PartSize[prep.Part[v]]).ToArray();
        var seatsS = prep.Sections.Select(s => s.Capacity is int c ? (double)c : N).ToArray();
        var seatsF = prep.Sections.Select(s =>
        {
            if (s.Capacity is not int c) return N;
            double tot = s.CourseId is not null && totalN.TryGetValue(s.CourseId, out var tn) && tn > 0 ? tn : N;
            return Math.Max(0, c - outReserve[gIndex[s.Id]]) * N / tot;
        }).ToArray();
        double secs = 0;

        Measures Measure(string tag, double[] seats, bool even)
        {
            var best = SeatModels.BestPlacement(seats, N, slates); secs += best.Seconds;
            var st = SeatModels.Stretch(seats, N, slates); secs += st.Seconds;
            var mip = Mip.SolveSeats(seats, N, slates); secs += mip.Seconds;
            foreach (var (what, ok, status) in new[] { ("best placement", best.Optimal, best.Status), ("stretch", st.Optimal || !st.Feasible, st.Status), ("worst order", mip.Optimal, mip.Status) })
                if (!ok) flags.Add($"{name} {tag}: {what} not optimal ({status})");
            // Typical signups.
            int simN; int[] cap; int[][] simSlates = slates;
            if (even) { simN = prep.SimCohort(); cap = prep.Part.Select(p => simN / prep.PartSize[p]).ToArray(); }
            else { simN = cohort; cap = seats.Select(x => (int)Math.Floor(x)).ToArray(); }
            double ma = 0, mb = 0, xa = 0, xb = 0;
            if (!even) simSlates = slates.Where(sl => sl.All(v => cap[v] > 0)).ToArray();
            if (simSlates.Length == 0) { ma = mb = xa = xb = N; }
            else
            {
                var sim = new Simulator(simSlates, cap);
                var a = sim.Run(false, simN, RealData.RunsA, 1000 + watchNo);
                var b = sim.Run(true, simN, RealData.RunsB, 5000 + watchNo);
                (ma, mb, xa, xb) = (a.Mean * N, b.Mean * N, a.Max * N, b.Max * N);
            }
            double lost = mip.X.Length > 0 ? N - Math.Min(mip.Value, N) : double.NaN;
            if (Math.Max(xa, xb) > lost + 1e-6) flags.Add($"{name} {tag}: simulated max loss {Math.Max(xa, xb):F2} above worst-order loss {lost:F2}");
            return new Measures(N - Math.Min(best.Objective, N), st.Feasible ? st.Objective : double.NaN, lost, ma, mb, xa, xb);
        }

        row.E = Measure("E", seatsE, true);
        row.S = Measure("S", seatsS, false);
        row.F = Measure("F", seatsF, false);

        // Self-check: E worst-order lost must equal N x (1 - Mip.Solve(c0).Value).
        var old = Mip.Solve(prep.C0, slates);
        if (!old.Optimal) flags.Add($"{name}: self-check skipped, existing Mip.Solve not optimal ({old.Status})");
        else
        {
            double expect = N * (1 - Math.Min(old.Value, 1));
            if (Math.Abs(expect - row.E.Worst) > 1e-4 * Math.Max(1, N)) flags.Add($"{name}: SELF-CHECK MISMATCH E worst lost {row.E.Worst:F4} vs N x (1 - Mip.Solve) {expect:F4}");
        }
        row.Seconds = secs;
        if (row.S.Short >= 0.5 || row.F.Short >= 0.5)
            row.Diag = Diagnose(prep, slates, seatsS, seatsF, N, facts, secName, secsById: inputs.Sections.ToDictionary(s => s.Id));
        return row;
    }

    private static string F(double x) => double.IsNaN(x) ? "inf" : x.ToString("F1");

    private static string Part(string label, Measures m) =>
        $"{label}: short {F(m.Short)}, r {(double.IsNaN(m.R) ? "inf" : m.R.ToString("F2"))}, worst {F(m.Worst)}, typ {F(m.TypA)}/{F(m.TypB)}";

    /// <summary>One compact line for a watch.</summary>
    /// <param name="r">The watch row.</param>
    /// <returns>The line.</returns>
    private static string Line(WatchRow r) =>
        $"{r.Name} | N {r.N} | parts {r.Parts} | slates {r.Slates.Length} | TV {r.TimeVaries} | {Part("E", r.E)} | {Part("S", r.S)} | {Part("F", r.F)} | stranded {r.Stranded} | narrow {r.Narrowings}, exact {r.ExactFits}";

    // Verdicts.
    private static bool Fits(Measures m) => m.Short < 0.5;
    private static bool Safe(Measures m) => m.Worst < Eps;
    private static bool RUnder(Measures m) => !double.IsNaN(m.R) && m.R <= 1 + 1e-6;

    /// <summary>Counts and lists verdict changes E to S for one verdict.</summary>
    private static void Flips(Action<string> say, string title, IReadOnlyList<WatchRow> rows, Func<Measures, bool> yes, string to, Func<WatchRow, Measures> pick)
    {
        var lost = rows.Where(r => yes(r.E) && !yes(pick(r))).Select(r => r.Name).ToList();
        var won = rows.Where(r => !yes(r.E) && yes(pick(r))).Select(r => r.Name).ToList();
        say($"   {title}: yes in E {rows.Count(r => yes(r.E))}, yes in {to} {rows.Count(r => yes(pick(r)))}; " +
            $"yes->no {lost.Count} [{string.Join(", ", lost)}]; no->yes {won.Count} [{string.Join(", ", won)}]");
    }

    private static void FlipBlock(Action<string> say, string heading, IReadOnlyList<WatchRow> rows, string to, Func<WatchRow, Measures> pick)
    {
        say($"{heading} ({rows.Count} watches)");
        Flips(say, "Fits (short < 0.5) under managed enrolment", rows, Fits, to, pick);
        Flips(say, "Safe (worst lost = 0) under free registration", rows, Safe, to, pick);
        Flips(say, "Stretch r <= 1", rows, RUnder, to, pick);
    }

    private static void Summary(Action<string> say, List<WatchRow> rows, List<string> skipped, List<string> tooMany, List<string> flags)
    {
        say("");
        say("== Summary");
        say($"Watches run: {rows.Count}; skipped: {skipped.Count}" + (skipped.Count > 0 ? " [" + string.Join("; ", skipped) + "]" : "") +
            $"; skipped for over {SlateCap:N0} slates: {tooMany.Count}" + (tooMany.Count > 0 ? " [" + string.Join(", ", tooMany) + "]" : ""));
        var t = rows.Select(r => r.Seconds).OrderBy(x => x).ToList();
        if (t.Count > 0) say($"Solve time per watch (6 LP/MIP solves + 4 simulations excluded): max {t[^1]:F2} s, median {t[t.Count / 2]:F2} s, total {t.Sum():F1} s");
        var noTv = rows.Where(r => r.TimeVaries == 0).ToList();
        foreach (var (to, pick) in new (string, Func<WatchRow, Measures>)[] { ("S", r => r.S), ("F", r => r.F) })
        {
            FlipBlock(say, $"Verdict flips E -> {to}, all watches", rows, to, pick);
            FlipBlock(say, $"Verdict flips E -> {to}, only watches with no \"Time varies\" section in V", noTv, to, pick);
        }
        say("Cheap checks (narrowing or exact fit) against worst-order verdicts:");
        foreach (var (label, pick) in new (string, Func<WatchRow, Measures>)[] { ("S", r => r.S), ("F", r => r.F), ("E", r => r.E) })
            say($"   vs {label}: cheap&unsafe {rows.Count(r => r.Cheap && !Safe(pick(r)))}, cheap&safe {rows.Count(r => r.Cheap && Safe(pick(r)))}, " +
                $"not cheap&unsafe {rows.Count(r => !r.Cheap && !Safe(pick(r)))}, not cheap&safe {rows.Count(r => !r.Cheap && Safe(pick(r)))}");
        say($"   Unsafe in S but not cheap-flagged: [{string.Join(", ", rows.Where(r => !r.Cheap && !Safe(r.S)).Select(r => r.Name))}]");
        say($"   Cheap-flagged but safe in S: [{string.Join(", ", rows.Where(r => r.Cheap && Safe(r.S)).Select(r => r.Name))}]");
    }

    /// <summary>One component of one course with students from outside the run watches, who fill its sections flexibly.</summary>
    /// <param name="Label">Course code and type id.</param>
    /// <param name="Sections">Global indexes of the component's sections.</param>
    /// <param name="Demand">Non-watch students to seat (clipped to the total cap).</param>
    private sealed record Comp(string Label, int[] Sections, double Demand);

    /// <summary>
    /// The all-programs-together section, model S on the database's own tags. Students outside the run watches (outsiders
    /// plus skipped programs' cohorts) are placed flexibly per component, sharing each section's seats with the watches.
    /// </summary>
    private static void Joint(Action<string> say, List<string> flags, Inputs inp, List<Section> secs, List<WatchRow> rows, List<string> notRun,
        Dictionary<string, int> gIndex, Dictionary<string, double> outsOf, Dictionary<string, HashSet<string>> courseProgs, Func<Section, string> name)
    {
        say("");
        say("== All programs together (model S, shared seats; everyone outside the run watches placed flexibly per component)");
        var seats = secs.Select(s => s.Capacity is int c ? (double)c : double.PositiveInfinity).ToArray();
        var comps = new List<Comp>(); int clipped = 0;
        double demandTotal = 0, skippedTotal = 0, outsTotal = 0;
        foreach (var g in secs.Where(s => s.CourseId is not null).GroupBy(s => (s.CourseId!, s.SectionTypeId)))
        {
            double skippedN = courseProgs.TryGetValue(g.Key.Item1, out var ps) ? ps.Where(notRun.Contains).Sum(q => inp.ProgramN[q]) : 0;
            double outs = outsOf.GetValueOrDefault(g.Key.Item1);
            double d = outs + skippedN;
            if (d <= 0) continue;
            double capSum = g.All(s => s.Capacity is not null) ? g.Sum(s => (double)s.Capacity!) : double.PositiveInfinity;
            double dem = Math.Min(d, capSum);
            string label = name(g.First()).Split(' ')[0] + "/" + (g.Key.SectionTypeId ?? "-");
            if (d > capSum + 1e-9) { clipped++; flags.Add($"Joint: component {label} demand {d:F0} clipped to total cap {capSum:F0}"); }
            comps.Add(new Comp(label, g.Select(s => gIndex[s.Id]).ToArray(), dem));
            demandTotal += dem; skippedTotal += skippedN; outsTotal += outs;
        }
        say($"Non-watch demand: {comps.Count} components, {demandTotal:F0} students placed (outsiders {outsTotal:F0} + skipped programs {skippedTotal:F0} before clipping; {clipped} components clipped); programs not run: {(notRun.Count == 0 ? "none" : string.Join(", ", notRun))}");

        int P = rows.Count;
        var fair = BuildJoint(rows, seats, secs.Count, comps, fair: true);
        var fairRes = fair.B.Solve(maximize: true);
        if (!fairRes.Optimal) flags.Add($"Joint fair LP not optimal ({fairRes.Status})");
        double t = fairRes.Feasible ? fairRes.Objective : double.NaN;
        say($"Fair joint fit: t = {t:F4} ({fairRes.Seconds:F1} s, {fair.B.Cols} columns, {fair.B.Rows} rows, {fairRes.Status})");
        var flow = new double[P][];
        for (int p = 0; p < P; p++) flow[p] = fairRes.X.Skip(fair.Offset[p]).Take(rows[p].Slates.Length).ToArray();
        var binding = fair.SeatRow.Where(kv => fairRes.RowDual.Length > kv.Value && Math.Abs(fairRes.RowDual[kv.Value]) > 1e-9).ToList();
        say($"Binding sections (row dual nonzero): {binding.Count}");
        foreach (var (g, rowIx) in binding.OrderByDescending(kv => Math.Abs(fairRes.RowDual[kv.Value])).Take(40))
        {
            var users = Enumerable.Range(0, P).Select(p => (rows[p].Name, load: Enumerable.Range(0, rows[p].Slates.Length).Where(s => rows[p].Slates[s].Contains(g)).Sum(s => flow[p][s])))
                .Where(u => u.load > 1e-9).Select(u => $"{u.Name} {u.load:F1}").ToList();
            double nw = fair.YCols.Select((cols, ci) => (cols, ci)).Sum(z => Array.IndexOf(comps[z.ci].Sections, g) is int k and >= 0 ? fairRes.X[z.cols[k]] : 0);
            if (nw > 1e-9) users.Add($"non-watch {nw:F1}");
            say($"   {name(secs[g])}: cap {secs[g].Capacity}, dual {fairRes.RowDual[rowIx]:F4}; users: {string.Join(", ", users)}");
        }

        var total = BuildJoint(rows, seats, secs.Count, comps, fair: false);
        var totRes = total.B.Solve(maximize: true);
        if (!totRes.Optimal) flags.Add($"Joint total LP not optimal ({totRes.Status})");
        say($"Joint total: seated {totRes.Objective:F1} of {rows.Sum(r => r.N)} ({totRes.Seconds:F1} s, {totRes.Status})");
        var drops = new List<string>();
        for (int p = 0; p < P; p++)
        {
            double seated = totRes.X.Skip(total.Offset[p]).Take(rows[p].Slates.Length).Sum(), alone = rows[p].N - rows[p].S.Short;
            if (alone - seated >= 1) drops.Add($"{rows[p].Name}: seated {seated:F1} vs alone {alone:F1} (N {rows[p].N})");
        }
        say($"Programs that drop by >= 1 student vs their alone best placement: {drops.Count}");
        foreach (var d in drops) say("   " + d);

        var intSeats = seats.Select(x => double.IsPositiveInfinity(x) ? int.MaxValue / 2 : (int)Math.Floor(x)).ToArray();
        var sim = new JointSimulator(rows.Select(r => r.Slates).ToArray(), intSeats, comps.Select(c => c.Sections).ToArray());
        var (lost, nwLost) = sim.Run(rows.Select(r => r.N).ToArray(), comps.Select(c => (int)Math.Round(c.Demand)).ToArray(), 500, 9000);
        say($"Joint typical (model A, 500 runs, seed 9000; non-watch students take a random section with room per component): non-watch students left out, mean {nwLost.Average():F1} of {comps.Sum(c => (int)Math.Round(c.Demand))}");
        say("   program | N | mean lost | p95 lost (students)");
        for (int p = 0; p < P; p++)
        {
            var l = lost[p].OrderBy(x => x).ToArray();
            say($"   {rows[p].Name} | {rows[p].N} | {l.Average():F1} | {l[(int)Math.Ceiling(0.95 * l.Length) - 1]}");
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
    /// <returns>Summed cohort per course id, outsider seats reserved per global section, programs per course id, and (unused) components.</returns>
    private static (Dictionary<string, double> TotalN, double[] OutReserve, Dictionary<string, HashSet<string>> Programs, Dictionary<string, double> OutsidersOf)
        Reservations(Inputs inp, List<Section> secs, Dictionary<string, Course> courses, Dictionary<string, string> programNameById,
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

    /// <summary>
    /// Per-watch diagnostics for a watch short under S or F: stranded sections, each part's usable sections with S and F
    /// seats, and the binding sections (row dual nonzero) of the best-placement LP under S and F.
    /// </summary>
    /// <param name="prep">The prepared watch.</param>
    /// <param name="slates">The slates as local indexes.</param>
    /// <param name="seatsS">S seats per usable section.</param>
    /// <param name="seatsF">F seats per usable section.</param>
    /// <param name="N">Cohort size.</param>
    /// <param name="facts">The watch's facts.</param>
    /// <param name="secName">Section display name.</param>
    /// <param name="secsById">Sections by id (for stranded names).</param>
    /// <returns>The lines to print.</returns>
    private static List<string> Diagnose(WatchPrep prep, int[][] slates, double[] seatsS, double[] seatsF, double N, WatchFacts facts,
        Func<Section, string> secName, Dictionary<string, Section> secsById)
    {
        var d = new List<string>();
        d.Add($"   DIAG stranded {facts.StrandedIds.Count}: " + string.Join(", ", facts.StrandedIds.Select(id => secsById.TryGetValue(id, out var s) ? secName(s) : id)));
        for (int p = 0; p < prep.Parts; p++)
            d.Add($"   DIAG part {p} (seats S/F): " + string.Join(", ", Enumerable.Range(0, prep.N).Where(v => prep.Part[v] == p)
                .Select(v => $"{secName(prep.Sections[v])} {seatsS[v]:F0}/{seatsF[v]:F0}")));
        var by = SeatModels.BySection(prep.N, slates);
        var rowOf = Enumerable.Range(0, prep.N).Where(v => by[v].Count > 0).ToList();
        foreach (var (label, seats) in new[] { ("S", seatsS), ("F", seatsF) })
        {
            var r = SeatModels.BestPlacement(seats, N, slates);
            var bind = new List<string>();
            for (int i = 0; i < rowOf.Count && i < r.RowDual.Length; i++)
                if (Math.Abs(r.RowDual[i]) > 1e-9)
                {
                    int v = rowOf[i];
                    bind.Add($"{secName(prep.Sections[v])} seats {seats[v]:F1} load {by[v].Sum(s => r.X[s]):F1}");
                }
            d.Add($"   DIAG binding in best placement under {label} (short {N - r.Objective:F1}): " + string.Join("; ", bind));
        }
        return d;
    }

    /// <summary>
    /// Builds the joint LP over all programs' slates plus the non-watch students: seat rows per capped section (shared by
    /// the programs' x and the flexible y), a row per component with sum y = its demand, and either the fair-share rows
    /// with a shared t (fair) or per-program cohort caps (total).
    /// </summary>
    /// <param name="rows">The run watches.</param>
    /// <param name="seats">Seats per global section (infinite for no limit).</param>
    /// <param name="sectionCount">Number of global sections.</param>
    /// <param name="comps">The non-watch components.</param>
    /// <param name="fair"><c>true</c> for max t; <c>false</c> for max total seated.</param>
    /// <returns>The builder, each program's first column, the seat row of each limited section, and each component's y columns.</returns>
    private static (LpBuilder B, int[] Offset, Dictionary<int, int> SeatRow, int[][] YCols) BuildJoint(List<WatchRow> rows, double[] seats,
        int sectionCount, List<Comp> comps, bool fair)
    {
        var b = new LpBuilder();
        var offset = new int[rows.Count];
        var users = new List<int>[sectionCount];
        for (int g = 0; g < sectionCount; g++) users[g] = [];
        for (int p = 0; p < rows.Count; p++)
        {
            offset[p] = b.Cols;
            for (int s = 0; s < rows[p].Slates.Length; s++)
            {
                int col = b.AddCol(fair ? 0 : 1, 0, double.PositiveInfinity);
                foreach (int g in rows[p].Slates[s]) users[g].Add(col);
            }
        }
        var yCols = new int[comps.Count][];
        for (int c = 0; c < comps.Count; c++)
        {
            yCols[c] = comps[c].Sections.Select(g => { int col = b.AddCol(0, 0, double.PositiveInfinity); users[g].Add(col); return col; }).ToArray();
            b.AddRow(comps[c].Demand, comps[c].Demand, yCols[c].Select(col => (col, 1.0)));
        }
        var seatRow = new Dictionary<int, int>();
        for (int g = 0; g < sectionCount; g++)
            if (users[g].Count > 0 && !double.IsPositiveInfinity(seats[g]))
                seatRow[g] = b.AddRow(double.NegativeInfinity, seats[g], users[g].Select(c => (c, 1.0)));
        int t = fair ? b.AddCol(1, 0, 1) : -1;
        for (int p = 0; p < rows.Count; p++)
        {
            var cols = Enumerable.Range(offset[p], rows[p].Slates.Length).Select(c => (c, 1.0));
            if (fair) b.AddRow(0, double.PositiveInfinity, cols.Append((t, -(double)rows[p].N)));
            else b.AddRow(double.NegativeInfinity, rows[p].N, cols);
        }
        return (b, offset, seatRow, yCols);
    }
}
