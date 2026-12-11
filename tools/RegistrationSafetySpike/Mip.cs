using System.Diagnostics;
using Highs;

namespace RegistrationSafetySpike;

/// <summary>The outcome of one exact-test solve.</summary>
/// <param name="Value">The fewest students (as a share) free registration can end with; an upper bound unless <paramref name="Optimal"/>.</param>
/// <param name="Optimal">Whether the solver proved the value optimal.</param>
/// <param name="Status">The solver's model status, as text.</param>
/// <param name="Seconds">Wall time of the solve, building the model included.</param>
/// <param name="X">The seating found, one amount per slate.</param>
/// <param name="TimeLimit">Whether the time limit stopped the solve.</param>
public sealed record MipResult(double Value, bool Optimal, string Status, double Seconds, double[] X, bool TimeLimit);

/// <summary>
/// The exact test as one mixed-integer program: continuous x per slate, binary f per section; minimise the students
/// seated subject to load(v) &lt;= c(v), load(v) &gt;= c(v) f(v), and every slate holding a full section.
/// </summary>
public static class Mip
{
    /// <summary>Solves the program for one piece.</summary>
    /// <param name="c">Each section's share (local index).</param>
    /// <param name="slates">Each slate as local section indexes.</param>
    /// <param name="timeLimitSeconds">Solver time limit.</param>
    /// <returns>The result; a bounds or solver failure yields value 1 with a non-optimal status.</returns>
    public static MipResult Solve(double[] c, IReadOnlyList<int[]> slates, double timeLimitSeconds = 60)
    {
        var clock = Stopwatch.StartNew();
        int n = c.Length, m = slates.Count;
        int cols = m + n;
        var cost = new double[cols];
        var lo = new double[cols];
        var up = new double[cols];
        var integrality = new int[cols];
        for (int s = 0; s < m; s++) { cost[s] = 1; lo[s] = 0; up[s] = double.PositiveInfinity; }
        for (int v = 0; v < n; v++) { lo[m + v] = 0; up[m + v] = 1; integrality[m + v] = 1; }

        // Rowwise: n rows "load <= c", n rows "load - c f >= 0", m rows "sum f >= 1".
        var perSection = new List<int>[n];
        for (int v = 0; v < n; v++) perSection[v] = [];
        for (int s = 0; s < m; s++) foreach (int v in slates[s]) perSection[v].Add(s);

        var rowLo = new List<double>(); var rowUp = new List<double>();
        var start = new List<int>(); var idx = new List<int>(); var val = new List<double>();
        double inf = double.PositiveInfinity;
        for (int v = 0; v < n; v++)
        {
            start.Add(idx.Count);
            foreach (int s in perSection[v]) { idx.Add(s); val.Add(1); }
            rowLo.Add(-inf); rowUp.Add(c[v]);
        }
        for (int v = 0; v < n; v++)
        {
            start.Add(idx.Count);
            foreach (int s in perSection[v]) { idx.Add(s); val.Add(1); }
            idx.Add(m + v); val.Add(-c[v]);
            rowLo.Add(0); rowUp.Add(inf);
        }
        for (int s = 0; s < m; s++)
        {
            start.Add(idx.Count);
            foreach (int v in slates[s]) { idx.Add(m + v); val.Add(1); }
            rowLo.Add(1); rowUp.Add(inf);
        }

        var model = new HighsModel
        {
            sense = HighsObjectiveSense.kMinimize,
            colcost = cost, collower = lo, colupper = up,
            rowlower = rowLo.ToArray(), rowupper = rowUp.ToArray(),
            a_format = HighsMatrixFormat.kRowwise,
            astart = start.ToArray(), aindex = idx.ToArray(), avalue = val.ToArray(),
            highs_integrality = integrality,
            offset = 0,
        };

        using var solver = new HighsLpSolver();
        solver.setBoolOptionValue("output_flag", 0);
        solver.setDoubleOptionValue("time_limit", timeLimitSeconds);
        solver.setDoubleOptionValue("mip_rel_gap", 0);
        solver.setDoubleOptionValue("mip_abs_gap", 1e-9);
        solver.setDoubleOptionValue("mip_feasibility_tolerance", 1e-9);
        solver.setDoubleOptionValue("primal_feasibility_tolerance", 1e-9);
        var st = solver.passMip(model);
        if (st == HighsStatus.kError) return new MipResult(1, false, "passMip error", clock.Elapsed.TotalSeconds, [], false);
        solver.run();
        var status = solver.GetModelStatus();
        var sol = solver.getSolution();
        var x = new double[m];
        double total = 0;
        if (sol?.colvalue is { Length: > 0 } cv && cv.Length >= m)
            for (int s = 0; s < m; s++) { x[s] = Math.Max(0, cv[s]); total += x[s]; }
        else total = 1;
        bool optimal = status == HighsModelStatus.kOptimal;
        return new MipResult(total, optimal, status.ToString(), clock.Elapsed.TotalSeconds, x,
            status == HighsModelStatus.kTimeLimit);
    }

    /// <summary>
    /// The same exact test in students: seats(v) per section and a cohort of N. Minimises the students seated, subject
    /// to load(v) &lt;= seats(v), load(v) &gt;= seats(v) f(v), the total at most N, and every slate holding a full
    /// section unless everyone is seated (a binary g with total &gt;= N g and, per slate, sum f + g &gt;= 1).
    /// </summary>
    /// <param name="seats">Each section's seats (local index).</param>
    /// <param name="cohort">The cohort size N.</param>
    /// <param name="slates">Each slate as local section indexes.</param>
    /// <param name="timeLimitSeconds">Solver time limit.</param>
    /// <returns>The result; <c>Value</c> is the fewest students seated (at most N), non-optimal results are bounds only.</returns>
    public static MipResult SolveSeats(double[] seats, double cohort, IReadOnlyList<int[]> slates, double timeLimitSeconds = 60)
    {
        int n = seats.Length, m = slates.Count;
        var b = new LpBuilder();
        for (int s = 0; s < m; s++) b.AddCol(1, 0, double.PositiveInfinity);
        for (int v = 0; v < n; v++) b.AddCol(0, 0, 1, integer: true);
        int g = b.AddCol(0, 0, 1, integer: true);
        var perSection = new List<int>[n];
        for (int v = 0; v < n; v++) perSection[v] = [];
        for (int s = 0; s < m; s++) foreach (int v in slates[s]) perSection[v].Add(s);
        double inf = double.PositiveInfinity;
        for (int v = 0; v < n; v++) b.AddRow(-inf, seats[v], perSection[v].Select(s => (s, 1.0)));
        for (int v = 0; v < n; v++) b.AddRow(0, inf, perSection[v].Select(s => (s, 1.0)).Append((m + v, -seats[v])));
        b.AddRow(-inf, cohort, Enumerable.Range(0, m).Select(s => (s, 1.0)));
        b.AddRow(0, inf, Enumerable.Range(0, m).Select(s => (s, 1.0)).Append((g, -cohort)));
        for (int s = 0; s < m; s++) b.AddRow(1, inf, slates[s].Select(v => (m + v, 1.0)).Append((g, 1.0)));
        var r = b.Solve(maximize: false, timeLimitSeconds);
        if (!r.Feasible) return new MipResult(cohort, false, r.Status, r.Seconds, [], r.TimeLimit);
        var x = r.X.Take(m).Select(q => Math.Max(0, q)).ToArray();
        return new MipResult(x.Sum(), r.Optimal, r.Status, r.Seconds, x, r.TimeLimit);
    }
}
