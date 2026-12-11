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
    private const int SlateCap = SeatSetup.SlateCap;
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

    /// <summary>Runs the whole comparison and prints the report.</summary>
    /// <param name="say">Output sink.</param>
    /// <exception cref="IOException">An input file cannot be read.</exception>
    public static void Run(Action<string> say)
    {
        var flags = new List<string>();
        SeatSetup.WithTempDb((ctx, inp) => RunOn(ctx, inp, say, flags));
    }

    /// <summary>Loads and rewrites the sections in memory, runs every watch, then the joint section.</summary>
    /// <param name="ctx">The temp copy of the database.</param>
    /// <param name="inp">The CSV inputs.</param>
    /// <param name="say">Output sink.</param>
    /// <param name="flags">Collects self-check mismatches and flags.</param>
    private static void RunOn(DatabaseContext ctx, SeatSetup.CsvInputs inp, Action<string> say, List<string> flags)
    {
        var setup = SeatSetup.Load(ctx, inp, say, flags);
        if (setup is null) return;
        var secs = setup.Secs; var inputs = setup.Inputs; var gIndex = setup.GIndex; var programTag = setup.ProgramTag;
        var timeVaries = setup.TimeVaries; var totalN = setup.TotalN; var outReserve = setup.OutReserve;
        string Name(Section s) => setup.Name(s);
        var rows = new List<WatchRow>(); var skipped = new List<string>(); var tooMany = new List<string>();
        int w = 0;
        foreach (var (progName, watch, facts) in setup.Eligible(skipped))
        {
            var row = RunWatch(progName, inp.ProgramN[progName], inputs, watch, facts, timeVaries, gIndex, w++, flags, totalN, outReserve, Name, out bool many);
            if (many) { tooMany.Add(progName); continue; }
            rows.Add(row!);
            say(Line(row!));
            foreach (var d in row!.Diag) say(d);
        }
        Summary(say, rows, skipped, tooMany, flags);
        Joint(say, flags, setup, rows, programTag.Keys.Where(p => !rows.Any(r => r.Name == p)).ToList(), Name);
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

    /// <summary>
    /// The all-programs-together section, model S on the database's own tags. Students outside the run watches (outsiders
    /// plus skipped programs' cohorts) are placed flexibly per component, sharing each section's seats with the watches.
    /// </summary>
    private static void Joint(Action<string> say, List<string> flags, SeatSetup setup, List<WatchRow> rows, List<string> notRun, Func<Section, string> name)
    {
        var secs = setup.Secs;
        say("");
        say("== All programs together (model S, shared seats; everyone outside the run watches placed flexibly per component)");
        var seats = secs.Select(s => s.Capacity is int c ? (double)c : double.PositiveInfinity).ToArray();
        var (comps, demandTotal, skippedTotal, outsTotal, clipped) = JointModel.EnrolComps(setup, notRun, name, flags);
        say($"Non-watch demand: {comps.Count} components, {demandTotal:F0} students placed (outsiders {outsTotal:F0} + skipped programs {skippedTotal:F0} before clipping; {clipped} components clipped); programs not run: {(notRun.Count == 0 ? "none" : string.Join(", ", notRun))}");

        int P = rows.Count;
        var progs = rows.Select(r => new Prog(r.Name, r.N, r.Slates)).ToList();
        var fair = JointModel.BuildJoint(progs, seats, secs.Count, comps, fair: true);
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

        var total = JointModel.BuildJoint(progs, seats, secs.Count, comps, fair: false);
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
}
