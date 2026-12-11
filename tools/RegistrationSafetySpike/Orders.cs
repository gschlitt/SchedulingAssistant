using System.Diagnostics;
using TermPoint.Data;
using TermPoint.Data.Repositories;
using TermPoint.Models;
using TermPoint.Services.Access;

namespace RegistrationSafetySpike;

/// <summary>The command-line options of the <c>--orders</c> mode.</summary>
/// <param name="Moves">How many candidate moves the Moves part tries (<c>--moves</c>).</param>
/// <param name="BudgetMin">Minutes after which the Moves part starts no new spot (<c>--budget-min</c>).</param>
internal sealed record OrdersOptions(int Moves, double BudgetMin);

/// <summary>One run program with what the Moves part needs to rebuild its slates.</summary>
/// <param name="Watch">The watch.</param>
/// <param name="Covered">Ids of the sections the watch covers (<c>AccessWatch.CoveredSections</c>).</param>
/// <param name="Usable">Ids of the watch's usable sections (<c>WatchPrep.Sections</c>).</param>
internal sealed record ProgInfo(AccessWatch Watch, HashSet<string> Covered, HashSet<string> Usable);

/// <summary>One scenario's seats and outside demand.</summary>
/// <param name="Name">The scenario name (caps0, caps10, enrol).</param>
/// <param name="Seats">Seats per global section (infinite for no limit).</param>
/// <param name="Comps">The components with outside demand.</param>
internal sealed record Scenario(string Name, double[] Seats, List<Comp> Comps);

/// <summary>One scenario's results, per program (in run order).</summary>
internal sealed class ScenarioResult
{
    public double[] Short = [], W1 = [], W2 = [], W1s = [], W2s = [], T0 = [], T1 = [], P95 = [], TMax = [];
    public double BestSeconds, TSeconds;
    public double[] W1TotalLost = [], W2TotalLost = [];
}

/// <summary>
/// The <c>--orders</c> mode: with all programs signing up together into real seats, compares four readings of how many
/// students each program loses: the best managed placement, the worst signup order with outsiders adversarial (W1) and
/// spread over each component's sections (W2), and the typical random order (T).
/// </summary>
internal static class Orders
{
    private const double Eps = 1e-6;

    /// <summary>Runs the whole trial and reports through <paramref name="say"/>.</summary>
    /// <param name="say">Output sink (console and the report file).</param>
    /// <param name="opt">The options.</param>
    /// <exception cref="IOException">An input file cannot be read.</exception>
    public static void Run(Action<string> say, OrdersOptions opt)
    {
        var clock = Stopwatch.StartNew();
        var flags = new List<string>();
        SeatSetup.WithTempDb((ctx, inp) =>
        {
            var setup = SeatSetup.Load(ctx, inp, say, flags);
            if (setup is null) return;
            var skipped = new List<string>(); var tooMany = new List<string>();
            var progs = new List<Prog>(); var infos = new List<ProgInfo>();
            foreach (var (name, watch, facts) in setup.Eligible(skipped))
            {
                var prep = new WatchPrep(setup.Inputs, watch);
                var listed = prep.ListSlates(SeatSetup.SlateCap, out bool many);
                if (many) { tooMany.Add(name); continue; }
                progs.Add(new Prog(name, inp.ProgramN[name], SlatesOf(setup, prep, listed)));
                infos.Add(new ProgInfo(watch, watch.CoveredSections(setup.Inputs).Select(s => s.Id).ToHashSet(), prep.Sections.Select(s => s.Id).ToHashSet()));
            }
            var notRun = setup.ProgramTag.Keys.Where(q => !progs.Any(p => p.Name == q)).ToList();
            say($"== Orders: {progs.Count} programs run, {skipped.Count} skipped [{string.Join("; ", skipped)}], {tooMany.Count} over the slate cap; slates {progs.Sum(p => p.Slates.Length):N0} in all (max {progs.Max(p => p.Slates.Length):N0})");
            say("Students are continuous in the worst-order MIPs (fractional); an integer worst order could be slightly smaller. Each MIP: 60 s limit, HiGHS.");

            var sc0 = CapsScenario(setup, "caps0", 0.0, notRun, say);
            var sc10 = CapsScenario(setup, "caps10", 0.10, notRun, say, sc0.Comps);
            var (enrolComps, dem, skT, outT, clipped) = JointModel.EnrolComps(setup, notRun, setup.Name, []);
            var scE = new Scenario("enrol", CapSeats(setup, 0.0), enrolComps);
            say($"== Scenario enrol: {enrolComps.Count} components with outsiders (course-size CSV, as --seats Joint), demand {dem:F0} (outsiders {outT:F0} + skipped programs {skT:F0}), {clipped} clipped; overage 0%");

            ScenarioResult? baseline = null;
            var all = new List<(Scenario Sc, ScenarioResult R)>();
            foreach (var sc in new[] { sc0, sc10, scE })
            {
                var r = RunScenario(say, flags, setup, progs, sc, aloneCheck: sc.Name == "caps0");
                all.Add((sc, r));
                if (sc.Name == "caps0") baseline = r;
            }

            say("");
            say("== Per-MIP time (s), program MIPs only: max / median");
            foreach (var (sc, r) in all)
                say($"   {sc.Name}: W1 {r.W1s.Max():F2} / {Median(r.W1s):F2}; W2 {r.W2s.Max():F2} / {Median(r.W2s):F2}");
            say($"   all scenarios: W1 {all.SelectMany(a => a.R.W1s).Max():F2} / {Median(all.SelectMany(a => a.R.W1s).ToArray()):F2}; W2 {all.SelectMany(a => a.R.W2s).Max():F2} / {Median(all.SelectMany(a => a.R.W2s).ToArray()):F2}");

            say("");
            OrdersMoves.Run(say, flags, setup, progs, infos, sc0, baseline!, new LegalStartTimeRepository(ctx).GetAll(setup.Semester.AcademicYearId), opt);
        });
        say("");
        say($"== Flags and self-check mismatches ({flags.Count})");
        foreach (var f in flags) say("   " + f);
        say($"Total run time {clock.Elapsed.TotalMinutes:F1} min");
    }

    /// <summary>Converts listed slates to global section indexes.</summary>
    /// <param name="setup">The shared setup.</param>
    /// <param name="prep">The prepared watch.</param>
    /// <param name="listed">The slates as sections.</param>
    /// <returns>Each slate as global section indexes.</returns>
    internal static int[][] SlatesOf(SeatSetup setup, WatchPrep prep, IReadOnlyList<IReadOnlyList<Section>> listed) =>
        prep.Indexed(listed).Select(sl => sl.Select(v => setup.GIndex[prep.Sections[v].Id]).ToArray()).ToArray();

    /// <summary>Seats per global section: the cap times (1 + overage), or infinite for no cap.</summary>
    /// <param name="setup">The shared setup.</param>
    /// <param name="overage">The overage as a fraction (0.10 for 10%).</param>
    /// <returns>Seats per global section.</returns>
    internal static double[] CapSeats(SeatSetup setup, double overage) =>
        setup.Secs.Select(s => s.Capacity is int c ? c * (1 + overage) : double.PositiveInfinity).ToArray();

    /// <summary>The median of the values (the upper middle one for an even count); 0 when empty.</summary>
    /// <param name="v">The values.</param>
    /// <returns>The median.</returns>
    private static double Median(double[] v) => v.Length == 0 ? 0 : v.OrderBy(x => x).ToArray()[v.Length / 2];

    /// <summary>
    /// A charter-definition scenario: per component, outside demand D = min(outsiders + skipped programs' cohorts, cap total)
    /// where outsiders = max(0, cap total - the summed cohort of every sized program tagged on the course); a component
    /// with an uncapped section has D = 0.
    /// </summary>
    /// <param name="setup">The shared setup.</param>
    /// <param name="name">The scenario name.</param>
    /// <param name="overage">The overage on the seats.</param>
    /// <param name="notRun">Names of the programs that are not run.</param>
    /// <param name="say">Output sink for the scenario's setup lines.</param>
    /// <param name="reuse">The components of an earlier charter scenario (the same demand), or null to compute them.</param>
    /// <returns>The scenario.</returns>
    private static Scenario CapsScenario(SeatSetup setup, string name, double overage, List<string> notRun, Action<string> say, List<Comp>? reuse = null)
    {
        var comps = reuse ?? [];
        if (reuse is null)
        {
            int uncapped = 0; double total = 0; var shortfall = new List<string>();
            foreach (var g in setup.Secs.Where(s => s.CourseId is not null).GroupBy(s => (s.CourseId!, s.SectionTypeId)))
            {
                string label = setup.Name(g.First()).Split(' ')[0] + "/" + (g.Key.SectionTypeId ?? "-");
                bool allCapped = g.All(s => s.Capacity is not null);
                double capSum = allCapped ? g.Sum(s => (double)s.Capacity!) : double.PositiveInfinity;
                double sized = setup.TotalN.GetValueOrDefault(g.Key.Item1);
                if (allCapped && sized > capSum + 1e-9) shortfall.Add($"{label} sized {sized:F0} > cap {capSum:F0}");
                if (!allCapped) { uncapped++; continue; }
                double skippedN = setup.CourseProgs.TryGetValue(g.Key.Item1, out var ps) ? ps.Where(notRun.Contains).Sum(q => setup.CsvData.ProgramN[q]) : 0;
                double d = Math.Min(Math.Max(0, capSum - sized) + skippedN, capSum);
                if (d <= 0) continue;
                comps.Add(new Comp(label, g.Select(s => setup.GIndex[s.Id]).ToArray(), d));
                total += d;
            }
            say($"== Scenario {name} (charter): {comps.Count} components with outsiders, demand {total:F0}; {uncapped} components with an uncapped section have D = 0");
            say($"   Components where programs' summed size exceeds the cap total ({shortfall.Count}): {string.Join("; ", shortfall)}");
        }
        else say($"== Scenario {name}: same outside demand as caps0 ({comps.Count} components), seats = cap x {1 + overage:F2}");
        return new Scenario(name, CapSeats(setup, overage), comps);
    }

    /// <summary>
    /// Runs the four readings for one scenario, prints the table, totals, model sizes, times and diagnostics.
    /// </summary>
    /// <param name="say">Output sink.</param>
    /// <param name="flags">Collects flags.</param>
    /// <param name="setup">The shared setup.</param>
    /// <param name="progs">The run programs.</param>
    /// <param name="sc">The scenario.</param>
    /// <param name="aloneCheck">Whether to run the alone check (W1 on one program, no outsiders, against <c>Mip.SolveSeats</c>).</param>
    /// <returns>The per-program results.</returns>
    private static ScenarioResult RunScenario(Action<string> say, List<string> flags, SeatSetup setup, List<Prog> progs, Scenario sc, bool aloneCheck)
    {
        int P = progs.Count;
        var r = new ScenarioResult
        {
            Short = new double[P], W1 = new double[P], W2 = new double[P], W1s = new double[P], W2s = new double[P],
            T0 = new double[P], T1 = new double[P], P95 = new double[P], TMax = new double[P],
        };
        var diag = new List<string>();
        say("");
        say($"== Scenario {sc.Name}");

        // Best: the managed joint LP (one optimum among possibly many).
        var best = JointModel.BuildJoint(progs, sc.Seats, setup.Secs.Count, sc.Comps, fair: false);
        var bestRes = best.B.Solve(maximize: true);
        r.BestSeconds = bestRes.Seconds;
        if (!bestRes.Optimal) flags.Add($"{sc.Name}: best (managed) LP not optimal ({bestRes.Status})");
        for (int p = 0; p < P; p++)
            r.Short[p] = bestRes.Feasible ? progs[p].N - bestRes.X.Skip(best.Offset[p]).Take(progs[p].Slates.Length).Sum() : double.NaN;

        // T: two seeds of 500 runs on integer seats.
        var clock = Stopwatch.StartNew();
        var sim = Simulator(progs, sc);
        var outN = sc.Comps.Select(c => (int)Math.Round(c.Demand)).ToArray();
        var studentN = progs.Select(p => p.N).ToArray();
        var lost0 = sim.Run(studentN, outN, 500, 9000).Lost;
        var lost1 = sim.Run(studentN, outN, 500, 9001).Lost;
        r.TSeconds = clock.Elapsed.TotalSeconds;
        for (int p = 0; p < P; p++)
        {
            r.T0[p] = lost0[p].Average(); r.T1[p] = lost1[p].Average();
            var l = lost0[p].Concat(lost1[p]).OrderBy(x => x).ToArray();
            r.P95[p] = l[(int)Math.Ceiling(0.95 * l.Length) - 1]; r.TMax[p] = l[^1];
        }

        // W1 and W2 per program.
        var resid = WorstOrder.Residual(sc.Seats, sc.Comps);
        var spread = WorstOrder.SpreadLoad(sc.Seats, sc.Comps);
        for (int p = 0; p < P; p++)
        {
            var w1 = WorstOrder.Solve(progs, sc.Seats, sc.Comps, p);
            r.W1s[p] = w1.Seconds; r.W1[p] = w1.Feasible ? progs[p].N - w1.Objective : double.NaN;
            CheckStatus(flags, sc.Name, "W1", progs[p].Name, w1);
            var w2 = WorstOrder.Solve(progs, resid, [], p);
            r.W2s[p] = w2.Seconds; r.W2[p] = w2.Feasible ? progs[p].N - w2.Objective : double.NaN;
            CheckStatus(flags, sc.Name, "W2", progs[p].Name, w2);
            if (r.W1[p] > r.TMax[p] + 1) Diagnose(diag, setup, progs, p, "W1", r.W1[p], r.TMax[p], w1, sc.Seats, sc.Comps, null);
            if (r.W2[p] > r.TMax[p] + 1) Diagnose(diag, setup, progs, p, "W2", r.W2[p], r.TMax[p], w2, resid, [], spread);
            if (r.W2[p] > r.W1[p] + Eps) flags.Add($"{sc.Name} {progs[p].Name}: W2 lost {r.W2[p]:F4} exceeds W1 lost {r.W1[p]:F4}");
            if (r.TMax[p] > r.W1[p] + 1) flags.Add($"{sc.Name} {progs[p].Name}: T max lost {r.TMax[p]:F0} exceeds W1 lost {r.W1[p]:F2} by more than 1");
            if (aloneCheck) AloneCheck(flags, sc, progs[p], p);
        }

        // Total-minimising worst orders (one MIP each).
        var w1t = WorstOrder.Solve(progs, sc.Seats, sc.Comps, -1);
        var w2t = WorstOrder.Solve(progs, resid, [], -1);
        CheckStatus(flags, sc.Name, "W1 total", "all", w1t); CheckStatus(flags, sc.Name, "W2 total", "all", w2t);
        r.W1TotalLost = Enumerable.Range(0, P).Select(p => w1t.Feasible ? progs[p].N - w1t.Seated(p) : double.NaN).ToArray();
        r.W2TotalLost = Enumerable.Range(0, P).Select(p => w2t.Feasible ? progs[p].N - w2t.Seated(p) : double.NaN).ToArray();

        say("program | N | short | W1 | W2 | T mean9000 | T mean9001 | T p95 | T max | W1 s | W2 s");
        for (int p = 0; p < P; p++)
            say($"{progs[p].Name} | {progs[p].N} | {F(r.Short[p])} | {F(r.W1[p])} | {F(r.W2[p])} | {F(r.T0[p])} | {F(r.T1[p])} | {r.P95[p]:F0} | {r.TMax[p]:F0} | {r.W1s[p]:F2} | {r.W2s[p]:F2}");
        say($"TOTAL | {progs.Sum(p => p.N)} | {r.Short.Sum():F1} | {r.W1.Sum():F1} | {r.W2.Sum():F1} | {r.T0.Sum():F1} | {r.T1.Sum():F1} | | | {r.W1s.Sum():F1} | {r.W2s.Sum():F1}");
        say($"T noise |mean9000 - mean9001| per program: max {Enumerable.Range(0, P).Max(p => Math.Abs(r.T0[p] - r.T1[p])):F2}, mean {Enumerable.Range(0, P).Average(p => Math.Abs(r.T0[p] - r.T1[p])):F2}");
        say($"Best (managed): one LP optimum (not unique), total short {r.Short.Sum():F1}");
        say($"W1 total-minimising order: total lost {r.W1TotalLost.Sum():F1} ({w1t.Seconds:F2} s, {w1t.Status}); per program: {string.Join(", ", progs.Select((q, p) => $"{q.Name} {F(r.W1TotalLost[p])}"))}");
        say($"W2 total-minimising order: total lost {r.W2TotalLost.Sum():F1} ({w2t.Seconds:F2} s, {w2t.Status}); per program: {string.Join(", ", progs.Select((q, p) => $"{q.Name} {F(r.W2TotalLost[p])}"))}");
        say($"Model size W1: {w1t.Cols:N0} columns, {w1t.Rows:N0} rows, {w1t.Binaries:N0} binaries; W2: {w2t.Cols:N0} columns, {w2t.Rows:N0} rows, {w2t.Binaries:N0} binaries");
        say($"Time totals: best LP {r.BestSeconds:F1} s; T (2 x 500 runs) {r.TSeconds:F1} s; W1 per-program MIPs {r.W1s.Sum():F1} s (+ total {w1t.Seconds:F1} s); W2 per-program MIPs {r.W2s.Sum():F1} s (+ total {w2t.Seconds:F1} s)");
        say($"Diagnostics ({diag.Count} lines): programs where W1 or W2 lost exceeds T max by more than 1 student");
        foreach (var d in diag) say("   " + d);
        return r;
    }

    /// <summary>The typical-signup simulator for a scenario (integer seats = floor of the seats; no limit stays huge).</summary>
    /// <param name="progs">The run programs.</param>
    /// <param name="sc">The scenario.</param>
    /// <returns>The simulator.</returns>
    internal static JointSimulator Simulator(IReadOnlyList<Prog> progs, Scenario sc) =>
        new(progs.Select(p => p.Slates).ToArray(),
            sc.Seats.Select(x => double.IsPositiveInfinity(x) ? int.MaxValue / 2 : (int)Math.Floor(x + 1e-9)).ToArray(),
            sc.Comps.Select(c => c.Sections).ToArray());

    /// <summary>Flags a MIP that was not proved optimal or hit its time limit.</summary>
    /// <param name="flags">Collects flags.</param>
    /// <param name="scenario">The scenario name.</param>
    /// <param name="reading">The reading (W1 or W2).</param>
    /// <param name="program">The program name.</param>
    /// <param name="res">The solve result.</param>
    internal static void CheckStatus(List<string> flags, string scenario, string reading, string program, WorstResult res)
    {
        if (res.TimeLimit) flags.Add($"{scenario} {reading} {program}: time limit hit ({res.Seconds:F0} s, status {res.Status}, incumbent {(res.Feasible ? res.Objective.ToString("F3") : "none")})");
        else if (!res.Optimal) flags.Add($"{scenario} {reading} {program}: not optimal (status {res.Status})");
    }

    /// <summary>The alone check: W1 on just this program with no outsiders must equal <see cref="Mip.SolveSeats"/> (1e-4 x N).</summary>
    /// <param name="flags">Collects flags.</param>
    /// <param name="sc">The scenario (caps0).</param>
    /// <param name="prog">The program.</param>
    /// <param name="p">The program's index.</param>
    private static void AloneCheck(List<string> flags, Scenario sc, Prog prog, int p)
    {
        var used = prog.Slates.SelectMany(s => s).Distinct().OrderBy(v => v).ToArray();
        var local = used.Select((g, i) => (g, i)).ToDictionary(t => t.g, t => t.i);
        var localSeats = used.Select(g => double.IsPositiveInfinity(sc.Seats[g]) ? prog.N : sc.Seats[g]).ToArray();
        var localSlates = prog.Slates.Select(s => s.Select(v => local[v]).ToArray()).ToArray();
        var old = Mip.SolveSeats(localSeats, prog.N, localSlates);
        var one = WorstOrder.Solve([prog], sc.Seats, [], 0);
        if (!old.Optimal || !one.Optimal) { flags.Add($"alone check {prog.Name}: not both optimal (Mip.SolveSeats {old.Status}, W1 {one.Status})"); return; }
        if (Math.Abs(old.Value - one.Objective) > 1e-4 * prog.N)
            flags.Add($"ALONE CHECK MISMATCH {prog.Name}: Mip.SolveSeats seated {old.Value:F4}, W1 alone seated {one.Objective:F4}");
    }

    /// <summary>
    /// Lists up to 8 of the program's slates that its worst-order solution blocks, each with the first full section that
    /// blocks it and who fills that section.
    /// </summary>
    /// <param name="lines">Receives the diagnostic lines.</param>
    /// <param name="setup">The shared setup.</param>
    /// <param name="progs">The run programs.</param>
    /// <param name="p">The program's index.</param>
    /// <param name="reading">W1 or W2.</param>
    /// <param name="lost">The program's lost students in this reading.</param>
    /// <param name="tMax">The program's largest simulated loss.</param>
    /// <param name="res">The program's own worst-order solution.</param>
    /// <param name="seats">The seats the MIP used (for W2, the residual).</param>
    /// <param name="comps">The adversarial outsider components of the solution (empty for W2).</param>
    /// <param name="fixedOutsiders">The outsiders' fixed load per global section (W2's spread), or null.</param>
    private static void Diagnose(List<string> lines, SeatSetup setup, IReadOnlyList<Prog> progs, int p, string reading, double lost, double tMax,
        WorstResult res, double[] seats, IReadOnlyList<Comp> comps, double[]? fixedOutsiders)
    {
        if (!res.Feasible) return;
        int n = seats.Length;
        var load = new double[progs.Count][];
        for (int q = 0; q < progs.Count; q++)
        {
            load[q] = new double[n];
            for (int s = 0; s < progs[q].Slates.Length; s++) foreach (int v in progs[q].Slates[s]) load[q][v] += res.X[q][s];
        }
        var outs = fixedOutsiders is null ? new double[n] : (double[])fixedOutsiders.Clone();
        for (int c = 0; c < comps.Count; c++) for (int k = 0; k < comps[c].Sections.Length; k++) outs[comps[c].Sections[k]] += res.Y[c][k];
        lines.Add($"{progs[p].Name} {reading}: lost {lost:F1} vs T max {tMax:F0}; blocked slates (up to 8):");
        int shown = 0;
        foreach (var slate in progs[p].Slates)
        {
            if (shown >= 8) break;
            int blocker = slate.FirstOrDefault(v => !double.IsPositiveInfinity(seats[v]) && load.Sum(l => l[v]) + (fixedOutsiders is null ? outs[v] : 0) >= seats[v] - 1e-6, -1);
            if (blocker < 0) continue;
            var who = Enumerable.Range(0, progs.Count).Where(q => load[q][blocker] > 1e-6).Select(q => $"{progs[q].Name} {load[q][blocker]:F1}").ToList();
            double o = fixedOutsiders is null ? outs[blocker] : fixedOutsiders[blocker];
            if (o > 1e-6) who.Add($"outsiders{(fixedOutsiders is null ? "" : " (spread)")} {o:F1}");
            lines.Add($"  [{string.Join(" + ", slate.Select(v => setup.Name(setup.Secs[v])))}] blocked by {setup.Name(setup.Secs[blocker])} (seats {seats[blocker]:F1}): {string.Join(", ", who)}");
            shown++;
        }
    }

    private static string F(double x) => double.IsNaN(x) ? "n/a" : x.ToString("F1");
}
