using System.Diagnostics;
using Microsoft.Data.Sqlite;
using TermPoint.Data;
using TermPoint.Data.Repositories;
using TermPoint.Models;
using TermPoint.Services.Access;
using TermPoint.Services.Access.Guidance;
using TermPoint.ViewModels.Management;

namespace RegistrationSafetySpike;

/// <summary>Runs the whole-watch and split exact tests on every checked watch of the UBC demo databases.</summary>
public static class RealData
{
    private static bool Typical;
    private static int _watchNo;
    private const int RunsA = 2000, RunsB = 500;
    private const int WholeSlateCap = 200_000;
    private static readonly string[] Sources =
    [
        @"C:\ProgramData\TermPoint\DEMO\FAS-TT.db",
        @"C:\ProgramData\TermPoint\DEMO\FOS-TT.db",
    ];

    private sealed record Row(string Db, string Semester, string Watch, double? WholeSec, double SplitSec, double M, bool Exact,
        bool Safe, bool Unsafe, bool Flagged, bool Cheap, bool TimeLimit, bool SlateCap, SimStats? A = null, SimStats? B = null, int N = 0);

    /// <summary>Runs everything and prints the summary.</summary>
    /// <param name="say">Output sink.</param>
    /// <param name="args">Command-line args (<c>--only-first N</c> limits watches per database for trial runs).</param>
    public static void Run(Action<string> say, string[] args)
    {
        int limit = int.MaxValue;
        int li = Array.IndexOf(args, "--limit");
        if (li >= 0) limit = int.Parse(args[li + 1]);
        Typical = args.Contains("--typical");
        var rows = new List<Row>();
        var flags = new List<string>();
        int notChecked = 0;
        foreach (var source in Sources)
        {
            string db = Path.GetFileName(source);
            string temp = Path.Combine(Path.GetTempPath(), $"rss-{Guid.NewGuid():N}.db");
            File.Copy(source, temp);
            if (File.Exists(source + "-wal")) File.Copy(source + "-wal", temp + "-wal");
            try
            {
                int done = 0;
                using var ctx = new DatabaseContext(temp);
                var sectionRepo = new SectionRepository(ctx);
                var env = new SchedulingEnvironmentRepository(ctx);
                var tags = env.GetAll(SchedulingEnvironmentTypes.Tag);
                var types = env.GetAll(SchedulingEnvironmentTypes.SectionType);
                var typeName = types.ToDictionary(t => t.Id, t => t.Name);
                var courses = new CourseRepository(ctx).GetAll().ToDictionary(c => c.Id);
                var setUp = new AccessChecksSetupRepository(ctx).IsSetUp();
                var suggestion = sectionRepo.GetSectionTypeIdsByCourse();
                foreach (var semester in new SemesterRepository(ctx).GetAll())
                {
                    var inputs = new AccessInputs(sectionRepo.GetAll(semester.Id), courses, types, setUp, suggestion);
                    foreach (var tag in tags)
                    {
                        if (done >= limit) break;
                        var watch = new AccessWatch(tag.Id, tag.WatchMultiCampus);
                        if (watch.CoveredSections(inputs).Count == 0) continue;
                        var facts = WatchFacts.Of(inputs, watch);
                        if (facts.Status != WatchStatus.Checked || !facts.HasFullSlate) { notChecked++; continue; }
                        done++;
                        rows.Add(RunWatch(say, flags, db, semester.Name, tag.Name, inputs, watch, facts, courses, typeName));
                    }
                }
            }
            finally
            {
                SqliteConnection.ClearAllPools();
                foreach (var f in new[] { temp, temp + "-wal", temp + "-shm" })
                    try { File.Delete(f); } catch { /* best effort */ }
            }
        }
        if (Typical) TypicalSummary(say, rows, flags); else Summary(say, rows, flags, notChecked);
    }

    private static Row RunWatch(Action<string> say, List<string> flags, string db, string semester, string watchName,
        AccessInputs inputs, AccessWatch watch, WatchFacts facts, IReadOnlyDictionary<string, Course> courses,
        IReadOnlyDictionary<string, string> typeName)
    {
        var ws = WatchSearch.Of(inputs, watch);
        var search = ws.Search;
        string Name(Section s) => $"{(s.CourseId is not null && courses.TryGetValue(s.CourseId, out var c) ? c.CalendarCode : "?")} {s.SectionCode}";

        // V: usable sections, per part.
        var sections = new List<Section>(); var part = new List<int>();
        var index = new Dictionary<string, int>(StringComparer.Ordinal);
        int partNo = 0;
        foreach (var g in ws.Groups)
        {
            int before = sections.Count;
            foreach (var s in g.Candidates)
                if (!index.ContainsKey(s.Id) && search.ExistsWith(s)) { index[s.Id] = sections.Count; sections.Add(s); part.Add(partNo); }
            if (sections.Count > before) partNo++;
        }
        int n = sections.Count;
        var partSize = new int[partNo];
        foreach (int p in part) partSize[p]++;
        var c0 = part.Select(p => 1.0 / partSize[p]).ToArray();
        int courseCount = ws.Groups.Select(g => g.CourseId).Distinct().Count();

        // H.
        var clock = Stopwatch.StartNew();
        var adj = new bool[n][];
        for (int i = 0; i < n; i++) adj[i] = new bool[n];
        for (int i = 0; i < n; i++)
            for (int j = i + 1; j < n; j++)
                if (part[i] != part[j] && search.ExistsWithAll([sections[i], sections[j]])) adj[i][j] = adj[j][i] = true;
        double hSec = clock.Elapsed.TotalSeconds;

        // Split.
        clock.Restart();
        var splitter = new Splitter(part.ToArray(), c0, adj);
        var node = splitter.SolveAll();
        double splitSec = clock.Elapsed.TotalSeconds + hSec;
        var st = splitter.Stats;

        // Whole.
        var slateList = search.List(WholeSlateCap);
        bool tooMany = slateList.Count >= WholeSlateCap;
        MipResult? whole = null;
        if (!tooMany)
        {
            var slates = slateList.Select(sl => sl.Select(s => index[s.Id]).ToArray()).ToList();
            whole = Mip.Solve(c0, slates);
        }

        bool safe = node.Exact && node.Value >= 1 - 1e-6;
        bool unsafeW = node.Value < 1 - 1e-6;
        var myFlags = new List<string>();
        if (whole is not null)
        {
            bool wholeSafe = whole.Optimal && whole.Value >= 1 - 1e-6;
            if (whole.Optimal && node.Exact && Math.Abs(whole.Value - node.Value) > 1e-6) myFlags.Add($"MISMATCH whole {whole.Value:F6} vs split {node.Value:F6}");
            else if (!whole.Optimal && node.Exact && whole.Value < node.Value - 1e-6) myFlags.Add($"MISMATCH whole (not optimal) bound {whole.Value:F6} below split {node.Value:F6}");
            if (safe && whole.Value < 1 - 1e-6) { if (!myFlags.Any(f => f.StartsWith("MISMATCH"))) myFlags.Add("MISMATCH split safe but whole found unsafe"); }
            _ = wholeSafe;
        }
        bool cheap = facts.Narrowings.Count > 0 || facts.ExactFits.Count > 0;
        bool finalSafe = safe || (whole is { Optimal: true } && whole.Value >= 1 - 1e-6);
        if (cheap && finalSafe) myFlags.Add($"CONTRADICTION narrowing {facts.Narrowings.Count} / exact fit {facts.ExactFits.Count} but m*=1");
        bool allClear = !st.Primes.Any() && st.UnbalancedUnions == 0;
        if (allClear && unsafeW) myFlags.Add("CONTRADICTION cograph all-clear but m*<1");
        string label = $"{db} | {semester} | {watchName}";
        var realSay = say;
        if (Typical) say = _ => { };
        foreach (var f in myFlags) flags.Add($"{label}: {f}");

        var big = st.Primes.OrderByDescending(p => p.Sections).FirstOrDefault();
        string verdict = safe ? "SAFE" : unsafeW ? "UNSAFE" : "UNDETERMINED";
        say($"-- {label}");
        say($"   courses {courseCount}, parts {partNo}, |V| {n} (stranded left out: {facts.StrandedIds.Count}), slates {(tooMany ? "> 200,000" : slateList.Count.ToString())}");
        say($"   split: unions {st.Unions} (unbalanced {st.UnbalancedUnions}), joins {st.Joins}, prime pieces with >=2 parts {st.Primes.Count}" +
            (st.Primes.Count > 0 ? $", largest {big.Sections} sections / {big.Parts} parts / {(big.Slates < 0 ? "> 200,000" : big.Slates.ToString())} slates" : "") +
            $"; H built in {hSec:F2} s; solver statuses [{string.Join(",", st.Statuses.Distinct())}]");
        say($"   whole: {(whole is null ? "skipped (too many slates)" : $"{whole.Seconds:F2} s, {whole.Status}, m*={whole.Value:F6}")}; split: {splitSec:F2} s, m*={node.Value:F6}{(node.Exact ? "" : " (upper bound, not proven)")}");
        say($"   VERDICT {verdict}; shut-out {(1 - node.Value) * 100:F1}%; narrowings {facts.Narrowings.Count}, exact fits {facts.ExactFits.Count}" +
            (myFlags.Count > 0 ? $"; FLAGS: {string.Join(" / ", myFlags)}" : ""));
        if (unsafeW)
        {
            var why = node.Why;
            if (why.Count == 0 && whole is not null && whole.X.Length > 0)
                why = whole.X.Select((x, s) => (slateList.Count > s ? slateList[s].Select(q => index[q.Id]).ToArray() : [], x)).Where(t => t.x > 1e-9).ToList();
            say("   Why (bad seating, share of cohort):");
            foreach (var (slate, x) in why.OrderByDescending(w => w.X).Take(5))
                say($"     {x * 100:F1}%  " + string.Join(" + ", slate.Select(i => Name(sections[i]))));
        }
        SimStats? sa = null, sb = null; int nStud = 0;
        if (Typical && !tooMany)
        {
            var slatesIdx = slateList.Select(sl => sl.Select(q => index[q.Id]).ToArray()).ToArray();
            long L = 1; foreach (int ps in partSize) L = L / Gcd(L, ps) * ps;
            nStud = (int)(L > 2000 ? L : L * ((100 + L - 1) / L));
            var cap = part.Select(p => nStud / partSize[p]).ToArray();
            int w = _watchNo++;
            var sim = new Simulator(slatesIdx, cap);
            sa = sim.Run(false, nStud, RunsA, 1000 + w);
            sb = sim.Run(true, nStud, RunsB, 5000 + w);
            double worst = 1 - node.Value;
            foreach (var (nm, sx) in new[] { ("A", sa), ("B", sb) })
            {
                if (safe && sx.Max > 0) flags.Add($"{label}: FLAG safe watch lost students in model {nm} (max {sx.Max * 100:F2}%)");
                if (sx.Max > worst + 1e-9) flags.Add($"{label}: FLAG model {nm} loss {sx.Max * 100:F2}% above worst case {worst * 100:F2}%");
            }
            realSay($"{label} | parts {partNo}, N {nStud}{(L > 2000 ? " (L>2000, N=L)" : "")} | worst {worst * 100:F1}% | " +
                $"A mean {sa.Mean * 100:F2}% p95 {sa.P95 * 100:F2}% max {sa.Max * 100:F2}% any {sa.AnyShare * 100:F0}% | " +
                $"B mean {sb.Mean * 100:F2}% p95 {sb.P95 * 100:F2}% max {sb.Max * 100:F2}% any {sb.AnyShare * 100:F0}%");
        }
        return new Row(db, semester, watchName, whole?.Seconds, splitSec, node.Value, node.Exact, safe, unsafeW, myFlags.Count > 0, cheap,
            st.TimeLimitHit || (whole?.TimeLimit ?? false), tooMany || st.SlateCapHit, sa, sb, nStud);
    }

    private static void Summary(Action<string> say, List<Row> rows, List<string> flags, int notChecked)
    {
        say("");
        say("== Summary");
        int unsafeN = rows.Count(r => r.Unsafe), safeN = rows.Count(r => r.Safe);
        say($"Watches run: {rows.Count} (skipped: not checked or no full slate {notChecked}); safe {safeN}; unsafe {unsafeN}; undetermined {rows.Count - safeN - unsafeN}");
        var gap = rows.Where(r => r.Unsafe && !r.Cheap).ToList();
        say($"Unsafe watches the narrowing/exact-fit checks do NOT flag: {gap.Count} of {unsafeN}");
        foreach (var r in gap) say($"   {r.Db} | {r.Semester} | {r.Watch}: shut-out {(1 - r.M) * 100:F1}%");
        say($"Cheap checks fired on a watch: {rows.Count(r => r.Cheap)} (all of them unsafe: {rows.Count(r => r.Cheap && r.Unsafe) == rows.Count(r => r.Cheap)})");
        Stats(say, "split time", rows.Select(r => r.SplitSec).ToList());
        Stats(say, "whole time", rows.Where(r => r.WholeSec is not null).Select(r => r.WholeSec!.Value).ToList());
        say($"Hit the solver time limit: {rows.Count(r => r.TimeLimit)}; hit a slate cap (whole too many, or prime piece over cap): {rows.Count(r => r.SlateCap)}");
        say("3 slowest (split path):");
        foreach (var r in rows.OrderByDescending(r => r.SplitSec).Take(3)) say($"   {r.Db} | {r.Semester} | {r.Watch}: split {r.SplitSec:F2} s, whole {(r.WholeSec is null ? "n/a" : r.WholeSec.Value.ToString("F2") + " s")}");
        say($"Flags ({flags.Count}):");
        foreach (var f in flags) say("   " + f);
    }

    private static long Gcd(long a, long b) { while (b != 0) (a, b) = (b, a % b); return a; }

    private static void TypicalSummary(Action<string> say, List<Row> rows, List<string> flags)
    {
        say("");
        say($"== Typical-case summary: {rows.Count} watches; runs per watch {RunsA} (A) / {RunsB} (B); seeds A = 1000+i, B = 5000+i for watch i in run order");
        var uns = rows.Where(r => r.Unsafe && r.A is not null).OrderByDescending(r => r.A!.Mean).ToList();
        say($"Unsafe watches ({uns.Count}), loss as % of cohort, sorted by A mean:");
        say("   worst | A mean | A p95 | B mean | B p95 | watch");
        foreach (var r in uns)
            say($"   {(1 - r.M) * 100,5:F1} | {r.A!.Mean * 100,6:F2} | {r.A.P95 * 100,5:F1} | {r.B!.Mean * 100,6:F2} | {r.B.P95 * 100,5:F1} | {r.Db} | {r.Semester} | {r.Watch}");
        say($"Typical loss (A mean) under 1%: {uns.Count(r => r.A!.Mean < 0.01)}; 1-5%: {uns.Count(r => r.A!.Mean >= 0.01 && r.A.Mean <= 0.05)}; over 5%: {uns.Count(r => r.A!.Mean > 0.05)}");
        say($"Typical loss (B mean) under 1%: {uns.Count(r => r.B!.Mean < 0.01)}; 1-5%: {uns.Count(r => r.B!.Mean >= 0.01 && r.B.Mean <= 0.05)}; over 5%: {uns.Count(r => r.B!.Mean > 0.05)}");
        say($"Safe watches simulated: {rows.Count(r => r.Safe && r.A is not null)}; any loss in them: {rows.Count(r => r.Safe && r.A is not null && (r.A.Max > 0 || r.B!.Max > 0))}");
        say($"Flags ({flags.Count}):");
        foreach (var f in flags) say("   " + f);
    }

    private static void Stats(Action<string> say, string what, List<double> t)
    {
        if (t.Count == 0) { say($"{what}: none"); return; }
        t.Sort();
        say($"{what}: max {t[^1]:F2} s, median {t[t.Count / 2]:F3} s, total {t.Sum():F1} s");
    }
}
