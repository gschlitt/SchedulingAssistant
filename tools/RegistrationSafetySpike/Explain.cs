using System.Text;
using Highs;
using Microsoft.Data.Sqlite;
using TermPoint.Data;
using TermPoint.Data.Repositories;
using TermPoint.Models;
using TermPoint.Services.Access;
using TermPoint.Services.Access.Guidance;
using TermPoint.ViewModels.Management;

namespace RegistrationSafetySpike;

/// <summary>Explains one watch in plain text: its parts, its narrowings with cell-by-cell reasons, and the best possible seating.</summary>
public static class Explain
{
    private static readonly string[] Days = ["", "Mon", "Tue", "Wed", "Thu", "Fri", "Sat", "Sun"];

    /// <summary>Runs the explanation and writes it to the console and <c>%TEMP%\mech-y2-explain.txt</c>.</summary>
    /// <param name="watchName">The watch (tag) name.</param>
    /// <param name="sourceDb">The database to copy and read.</param>
    /// <param name="semesterName">The semester name.</param>
    public static void Run(string watchName, string sourceDb, string semesterName)
    {
        var lines = new List<string>();
        void Say(string s) { lines.Add(s); Console.WriteLine(s); }
        string temp = Path.Combine(Path.GetTempPath(), $"rss-{Guid.NewGuid():N}.db");
        File.Copy(sourceDb, temp);
        if (File.Exists(sourceDb + "-wal")) File.Copy(sourceDb + "-wal", temp + "-wal");
        try
        {
            using var ctx = new DatabaseContext(temp);
            var sectionRepo = new SectionRepository(ctx);
            var env = new SchedulingEnvironmentRepository(ctx);
            var tag = env.GetAll(SchedulingEnvironmentTypes.Tag).First(t => t.Name == watchName);
            var types = env.GetAll(SchedulingEnvironmentTypes.SectionType);
            var typeName = types.ToDictionary(t => t.Id, t => t.Name);
            var courses = new CourseRepository(ctx).GetAll().ToDictionary(c => c.Id);
            var campusName = new CampusRepository(ctx).GetAll().ToDictionary(c => c.Id, c => c.Name);
            var setUp = new AccessChecksSetupRepository(ctx).IsSetUp();
            var suggestion = sectionRepo.GetSectionTypeIdsByCourse();
            var semester = new SemesterRepository(ctx).GetAll().First(s => s.Name == semesterName);
            var inputs = new AccessInputs(sectionRepo.GetAll(semester.Id), courses, types, setUp, suggestion);
            var watch = new AccessWatch(tag.Id, tag.WatchMultiCampus);
            var ws = WatchSearch.Of(inputs, watch);
            var search = ws.Search;
            var facts = WatchFacts.Of(inputs, watch);

            string Code(Section s) => $"{(s.CourseId is not null && courses.TryGetValue(s.CourseId, out var c) ? c.CalendarCode : "?")} {s.SectionCode}";
            string PartName(string courseId, string? typeId) =>
                (courses.TryGetValue(courseId, out var c) ? c.CalendarCode : courseId) + (typeId is null ? "" : " " + (typeName.TryGetValue(typeId, out var n) ? n : typeId));
            string Meet(SectionDaySchedule m) =>
                $"{Days[m.Day]} {m.StartMinutes / 60:00}:{m.StartMinutes % 60:00}-{m.EndMinutes / 60:00}:{m.EndMinutes % 60:00}" +
                (string.IsNullOrEmpty(m.Frequency) ? "" : " weeks " + SectionDaySchedule.DisplayFrequency(m.Frequency));
            string Campus(Section s) => s.CampusId is not null && campusName.TryGetValue(s.CampusId, out var n) ? n : "no campus";

            var byId = new Dictionary<string, Section>(StringComparer.Ordinal);
            foreach (var s in ws.Candidates) byId.TryAdd(s.Id, s);
            var usableByGroup = ws.Groups.Select(g => g.Candidates.Where(s => search.ExistsWith(s)).ToList()).ToList();

            Say($"== {watchName} | {Path.GetFileName(sourceDb)} | {semesterName} | campus rule: {(watch.MultiCampus ? "multi-campus allowed" : "one campus")}");
            Say("");
            Say("1. PARTS AND SECTIONS");
            for (int g = 0; g < ws.Groups.Count; g++)
            {
                var grp = ws.Groups[g];
                Say($"  Part {g + 1}: {PartName(grp.CourseId, grp.ComponentTypeId)} ({usableByGroup[g].Count} usable of {grp.Candidates.Count})");
                foreach (var s in grp.Candidates)
                    Say($"    {Code(s),-22} {(s.Schedule.Count == 0 ? "(no meeting)" : string.Join("; ", s.Schedule.Select(Meet))),-48} {Campus(s)}" +
                        (usableByGroup[g].Contains(s) ? "" : "   ** STRANDED: in no full slate, left out of V **"));
            }

            Say("");
            Say($"2. NARROWINGS ({facts.Narrowings.Count})");
            string Codes(IEnumerable<string> ids) => string.Join(", ", ids.Select(i => byId.TryGetValue(i, out var s) ? Code(s) : i));
            int k = 0;
            foreach (var f in facts.Narrowings)
            {
                k++;
                Say($"  #{k}: narrowed {PartName(f.Narrowed.CourseId, f.Narrowed.ComponentTypeId)} -> reached {PartName(f.Reached.CourseId, f.Reached.ComponentTypeId)}");
                Say($"      SisterCount {f.SisterCount}, ReachedPartSize {f.ReachedPartSize}, Need {f.Need} (S has {f.SectionIds.Count} sections, reaches {f.ReachIds.Count})");
                Say($"      S: {Codes(f.SectionIds)}");
                Say($"      Reach: {Codes(f.ReachIds)}");
                Say($"      OutOfReach: {Codes(f.OutOfReachIds)}");
            }

            Say("");
            Say("3. GRIDS (rows = narrowed part's usable sections, columns = reached part's; Y = some full slate holds both)");
            k = 0;
            foreach (var f in facts.Narrowings)
            {
                k++;
                int gi = ws.Groups.ToList().FindIndex(g => g.CourseId == f.Narrowed.CourseId && g.ComponentTypeId == f.Narrowed.ComponentTypeId);
                int gj = ws.Groups.ToList().FindIndex(g => g.CourseId == f.Reached.CourseId && g.ComponentTypeId == f.Reached.ComponentTypeId);
                Say($"  #{k}: {PartName(f.Narrowed.CourseId, f.Narrowed.ComponentTypeId)} (rows) x {PartName(f.Reached.CourseId, f.Reached.ComponentTypeId)} (columns)");
                var rows = usableByGroup[gi]; var cols = usableByGroup[gj];
                for (int c = 0; c < cols.Count; c++) Say($"      col {c + 1} = {Code(cols[c])}");
                foreach (var r in rows)
                {
                    var cells = new List<string>();
                    foreach (var c in cols)
                        cells.Add(search.ExistsWithAll([r, c]) ? "Y" : Reason(r, c, gi, gj));
                    Say($"      {Code(r),-18}: " + string.Join(" | ", cells.Select((t, i) => $"{i + 1}:{t}")));
                }
            }

            string Reason(Section r, Section c, int gi, int gj)
            {
                foreach (var a in r.Schedule) foreach (var b in c.Schedule)
                    if (a.Day == b.Day && a.StartMinutes < b.EndMinutes && b.StartMinutes < a.EndMinutes && SectionDaySchedule.FrequenciesOverlap(a.Frequency, b.Frequency))
                        return $"clash {Code(r)} {Meet(a)} vs {Code(c)} {Meet(b)}";
                if (SectionOverlap.Conflicts(r, c)) return "clash (time, by overlap rules)";
                if (!watch.MultiCampus && r.CampusId != c.CampusId) return $"campus {Campus(r)} vs {Campus(c)}";
                var culprits = new List<string>();
                bool Bad(Section x, Section y) => SectionOverlap.Conflicts(x, y) || (!watch.MultiCampus && x.CampusId != y.CampusId);
                for (int q = 0; q < ws.Groups.Count; q++)
                {
                    if (q == gi || q == gj) continue;
                    if (usableByGroup[q].All(z => Bad(r, z) || Bad(c, z)))
                        culprits.Add($"every {PartName(ws.Groups[q].CourseId, ws.Groups[q].ComponentTypeId)} section clashes with one of them ("
                            + string.Join(", ", usableByGroup[q].Select(z => $"{z.SectionCode} vs {(Bad(r, z) ? r.SectionCode : "")}{(Bad(r, z) && Bad(c, z) ? "+" : "")}{(Bad(c, z) ? c.SectionCode : "")}")) + ")");
                }
                return culprits.Count > 0 ? "indirect: " + string.Join("; ", culprits) : "indirect: no single part blocks it; a combination of other parts does";
            }

            Say("");
            Say("4. BEST POSSIBLE SEATING (equal shares) AND THE LOSSES");
            var sections = new List<Section>(); var part = new List<int>(); var index = new Dictionary<string, int>(StringComparer.Ordinal);
            for (int g = 0; g < usableByGroup.Count; g++)
                foreach (var s in usableByGroup[g]) if (index.TryAdd(s.Id, sections.Count)) { sections.Add(s); part.Add(g); }
            var partSize = new int[ws.Groups.Count];
            foreach (int p in part) partSize[p]++;
            var c0 = part.Select(p => 1.0 / partSize[p]).ToArray();
            var slateList = search.List(200_000);
            var slates = slateList.Select(sl => sl.Select(s => index[s.Id]).ToArray()).ToList();
            double best = MaxSeated(c0, slates);
            Say($"  Full slates: {slates.Count}. Best possible seating: {best * 100:F1}% of the cohort seated, so {(1 - best) * 100:F1}% lost even with perfect placement.");
            // Worst case and typical, same models as the main run.
            var adj = new bool[sections.Count][];
            for (int i = 0; i < adj.Length; i++) adj[i] = new bool[sections.Count];
            foreach (var s in slates) foreach (int a in s) foreach (int b in s) if (a != b) adj[a][b] = true;
            var node = new Splitter(part.ToArray(), c0, adj).SolveAll();
            Say($"  Worst signup order: m* = {node.Value:F4}, {(1 - node.Value) * 100:F1}% lost.");
            long L = 1; foreach (int ps in partSize) { long a = L, b = ps; while (b != 0) (a, b) = (b, a % b); L = L / a * ps; }
            int N = (int)(L > 2000 ? L : L * ((100 + L - 1) / L));
            var sim = new Simulator(slates.ToArray(), part.Select(p => N / partSize[p]).ToArray());
            var sa = sim.Run(false, N, 2000, 1000); var sb = sim.Run(true, N, 500, 5000);
            Say($"  Typical (N={N}, seeds A 1000 / B 5000, so slightly different draws from the main run): " +
                $"A any-workable-week mean {sa.Mean * 100:F1}% (p95 {sa.P95 * 100:F1}%); B section-by-section mean {sb.Mean * 100:F1}% (p95 {sb.P95 * 100:F1}%).");
        }
        finally
        {
            File.WriteAllLines(Path.Combine(Path.GetTempPath(), "mech-y2-explain.txt"), lines);
            SqliteConnection.ClearAllPools();
            foreach (var f in new[] { temp, temp + "-wal", temp + "-shm" })
                try { File.Delete(f); } catch { /* best effort */ }
        }
    }

    /// <summary>The most students (as a share) any seating can place: maximise the sum of x over slates with load(v) &lt;= c(v).</summary>
    private static double MaxSeated(double[] c, IReadOnlyList<int[]> slates)
    {
        int n = c.Length, m = slates.Count;
        var per = new List<int>[n];
        for (int v = 0; v < n; v++) per[v] = [];
        for (int s = 0; s < m; s++) foreach (int v in slates[s]) per[v].Add(s);
        var start = new List<int>(); var idx = new List<int>(); var val = new List<double>();
        for (int v = 0; v < n; v++) { start.Add(idx.Count); foreach (int s in per[v]) { idx.Add(s); val.Add(1); } }
        var model = new HighsModel
        {
            sense = HighsObjectiveSense.kMaximize,
            colcost = Enumerable.Repeat(1.0, m).ToArray(),
            collower = new double[m], colupper = Enumerable.Repeat(double.PositiveInfinity, m).ToArray(),
            rowlower = Enumerable.Repeat(double.NegativeInfinity, n).ToArray(), rowupper = c,
            a_format = HighsMatrixFormat.kRowwise, astart = start.ToArray(), aindex = idx.ToArray(), avalue = val.ToArray(),
        };
        using var solver = new HighsLpSolver();
        solver.setBoolOptionValue("output_flag", 0);
        solver.passLp(model);
        solver.run();
        return solver.getSolution().colvalue.Take(m).Sum();
    }
}
