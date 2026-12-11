namespace RegistrationSafetySpike;

/// <summary>The outcome of one worst-order solve over all programs.</summary>
/// <param name="Feasible">Whether a solution came back (optimal, or a time-limited incumbent).</param>
/// <param name="Optimal">Whether the solver proved it optimal.</param>
/// <param name="TimeLimit">Whether the time limit stopped the solve.</param>
/// <param name="Status">The solver's model status, as text.</param>
/// <param name="Seconds">Wall time of the solve, building the model included.</param>
/// <param name="Objective">The minimised students seated (target program, or all programs); NaN when not feasible.</param>
/// <param name="X">Students per program per slate.</param>
/// <param name="Y">Outsiders per component per section of the component (parallel to <c>Comp.Sections</c>).</param>
/// <param name="Cols">Model columns.</param>
/// <param name="Rows">Model rows.</param>
/// <param name="Binaries">Model binary columns.</param>
internal sealed record WorstResult(bool Feasible, bool Optimal, bool TimeLimit, string Status, double Seconds, double Objective,
    double[][] X, double[][] Y, int Cols, int Rows, int Binaries)
{
    /// <summary>Students seated for program <paramref name="p"/>.</summary>
    /// <param name="p">The program index.</param>
    /// <returns>The sum of its slate amounts.</returns>
    public double Seated(int p) => X[p].Sum();
}

/// <summary>
/// The worst signup order for all programs sharing real seats, as one mixed-integer program. Students are continuous
/// (fractional); a section is "full" when its load reaches its seats; the order is "maximal": no program's student is
/// left out while one of its slates has no full section, and no outsider is left out while a section of their
/// component has room. Minimising one program's seated students (or everyone's) gives the worst such order.
/// </summary>
internal static class WorstOrder
{
    /// <summary>
    /// Builds and solves the model. Columns: x per program slate, y per section of each component with outsiders; binaries:
    /// f per capped section in use ("full"), g per program ("all seated"), h per component ("all outsiders seated"; fixed to 1
    /// when the component has an uncapped section).
    /// </summary>
    /// <param name="progs">The programs sharing the seats.</param>
    /// <param name="seats">Seats per global section (infinite for no limit).</param>
    /// <param name="outsiders">The components whose outsiders choose adversarially (may be empty).</param>
    /// <param name="target">The program index whose seated students are minimised, or -1 for everyone's total.</param>
    /// <param name="timeLimitSeconds">Solver time limit.</param>
    /// <returns>The result; <c>X</c> and <c>Y</c> are empty arrays when there is no solution.</returns>
    public static WorstResult Solve(IReadOnlyList<Prog> progs, double[] seats, IReadOnlyList<Comp> outsiders, int target, double timeLimitSeconds = 60)
    {
        var b = new LpBuilder();
        int sections = seats.Length, binaries = 0;
        var users = new List<int>[sections];
        for (int g = 0; g < sections; g++) users[g] = [];
        var xCols = new int[progs.Count][];
        for (int p = 0; p < progs.Count; p++)
        {
            xCols[p] = new int[progs[p].Slates.Length];
            for (int s = 0; s < xCols[p].Length; s++)
            {
                int col = b.AddCol(target < 0 || target == p ? 1 : 0, 0, double.PositiveInfinity);
                xCols[p][s] = col;
                foreach (int g in progs[p].Slates[s]) users[g].Add(col);
            }
        }
        var yCols = new int[outsiders.Count][];
        for (int c = 0; c < outsiders.Count; c++)
            yCols[c] = outsiders[c].Sections.Select(g => { int col = b.AddCol(0, 0, double.PositiveInfinity); users[g].Add(col); return col; }).ToArray();

        // Full flags and seat rows for capped sections in use.
        double inf = double.PositiveInfinity;
        var fCol = new int[sections];
        for (int g = 0; g < sections; g++)
        {
            fCol[g] = -1;
            if (users[g].Count == 0 || double.IsPositiveInfinity(seats[g])) continue;
            fCol[g] = b.AddCol(0, 0, 1, integer: true); binaries++;
            b.AddRow(-inf, seats[g], users[g].Select(c => (c, 1.0)));
            b.AddRow(0, inf, users[g].Select(c => (c, 1.0)).Append((fCol[g], -seats[g])));
        }
        // Programs: cohort limit, all-seated flag, maximality.
        for (int p = 0; p < progs.Count; p++)
        {
            int gp = b.AddCol(0, 0, 1, integer: true); binaries++;
            b.AddRow(-inf, progs[p].N, xCols[p].Select(c => (c, 1.0)));
            b.AddRow(0, inf, xCols[p].Select(c => (c, 1.0)).Append((gp, -(double)progs[p].N)));
            foreach (var slate in progs[p].Slates)
                b.AddRow(1, inf, slate.Where(v => fCol[v] >= 0).Select(v => (fCol[v], 1.0)).Append((gp, 1.0)));
        }
        // Outsiders: demand limit, all-seated flag, maximality.
        for (int c = 0; c < outsiders.Count; c++)
        {
            bool anyUncapped = outsiders[c].Sections.Any(v => fCol[v] < 0);
            int h = b.AddCol(0, anyUncapped ? 1 : 0, 1, integer: true); binaries++;
            double d = outsiders[c].Demand;
            b.AddRow(-inf, d, yCols[c].Select(col => (col, 1.0)));
            b.AddRow(0, inf, yCols[c].Select(col => (col, 1.0)).Append((h, -d)));
            foreach (int v in outsiders[c].Sections)
                if (fCol[v] >= 0) b.AddRow(1, inf, [(fCol[v], 1.0), (h, 1.0)]);
        }

        var r = b.Solve(maximize: false, timeLimitSeconds);
        if (!r.Feasible || r.X.Length < b.Cols)
            return new WorstResult(false, false, r.TimeLimit, r.Status, r.Seconds, double.NaN, [], [], b.Cols, b.Rows, binaries);
        var x = xCols.Select(cols => cols.Select(col => Math.Max(0, r.X[col])).ToArray()).ToArray();
        var y = yCols.Select(cols => cols.Select(col => Math.Max(0, r.X[col])).ToArray()).ToArray();
        double obj = target < 0 ? x.Sum(a => a.Sum()) : x[target].Sum();
        return new WorstResult(true, r.Optimal, r.TimeLimit, r.Status, r.Seconds, obj, x, y, b.Cols, b.Rows, binaries);
    }

    /// <summary>
    /// The seats left for the programs when the outsiders spread over each component in proportion to seats: each section
    /// of a component loses demand x seats / (the component's seat total). A component with an uncapped section has no
    /// spread (its outsiders can take the unlimited section), so its seats are unchanged.
    /// </summary>
    /// <param name="seats">Seats per global section (infinite for no limit).</param>
    /// <param name="outsiders">The components with outsiders.</param>
    /// <returns>The residual seats per global section (a new array).</returns>
    public static double[] Residual(double[] seats, IReadOnlyList<Comp> outsiders)
    {
        var res = (double[])seats.Clone();
        foreach (var c in outsiders)
        {
            double sum = c.Sections.Sum(v => seats[v]);
            if (double.IsPositiveInfinity(sum) || sum <= 0) continue;
            foreach (int v in c.Sections) res[v] = seats[v] - c.Demand * seats[v] / sum;
        }
        return res;
    }

    /// <summary>The outsiders' load per global section under the spread (the part <see cref="Residual"/> removed).</summary>
    /// <param name="seats">Seats per global section.</param>
    /// <param name="outsiders">The components with outsiders.</param>
    /// <returns>The outsiders' load per global section.</returns>
    public static double[] SpreadLoad(double[] seats, IReadOnlyList<Comp> outsiders)
    {
        var res = Residual(seats, outsiders);
        return seats.Select((s, v) => double.IsPositiveInfinity(s) ? 0 : s - res[v]).ToArray();
    }
}
