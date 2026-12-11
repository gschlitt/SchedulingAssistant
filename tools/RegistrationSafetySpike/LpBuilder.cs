using System.Diagnostics;
using Highs;

namespace RegistrationSafetySpike;

/// <summary>The outcome of one <see cref="LpBuilder.Solve"/>.</summary>
/// <param name="Status">The solver's model status, as text.</param>
/// <param name="Optimal">Whether the solver proved the solution optimal.</param>
/// <param name="Feasible">Whether a solution came back (optimal, or a time-limited incumbent).</param>
/// <param name="Objective">The objective value (meaningful when <paramref name="Feasible"/>).</param>
/// <param name="X">Column values (empty when there is no solution).</param>
/// <param name="RowDual">Row duals (LPs only; empty otherwise).</param>
/// <param name="Seconds">Wall time of the solve, model passing included.</param>
/// <param name="TimeLimit">Whether the time limit stopped the solve.</param>
public sealed record LpResult(string Status, bool Optimal, bool Feasible, double Objective, double[] X, double[] RowDual,
    double Seconds, bool TimeLimit);

/// <summary>
/// A small sparse LP / MIP builder over HiGHS: add columns and rows, then solve. Used by the seats mode so each model
/// is a few lines instead of hand-built CSR arrays.
/// </summary>
public sealed class LpBuilder
{
    private readonly List<double> _cost = [], _lo = [], _up = [];
    private readonly List<int> _int = [];
    private readonly List<double> _rowLo = [], _rowUp = [];
    private readonly List<int> _start = [], _idx = [];
    private readonly List<double> _val = [];

    /// <summary>The number of columns added so far.</summary>
    public int Cols => _cost.Count;

    /// <summary>The number of rows added so far.</summary>
    public int Rows => _rowLo.Count;

    /// <summary>Adds a column.</summary>
    /// <param name="cost">Objective coefficient.</param>
    /// <param name="lower">Lower bound.</param>
    /// <param name="upper">Upper bound.</param>
    /// <param name="integer">Whether the column is integer (binary when the bounds are 0 and 1).</param>
    /// <returns>The new column's index.</returns>
    public int AddCol(double cost, double lower, double upper, bool integer = false)
    {
        _cost.Add(cost); _lo.Add(lower); _up.Add(upper); _int.Add(integer ? 1 : 0);
        return _cost.Count - 1;
    }

    /// <summary>Adds a row <c>lower &lt;= sum coef*col &lt;= upper</c>.</summary>
    /// <param name="lower">Row lower bound (use <see cref="double.NegativeInfinity"/> for none).</param>
    /// <param name="upper">Row upper bound (use <see cref="double.PositiveInfinity"/> for none).</param>
    /// <param name="entries">The nonzeros as (column, coefficient).</param>
    /// <returns>The new row's index.</returns>
    public int AddRow(double lower, double upper, IEnumerable<(int Col, double Coef)> entries)
    {
        _start.Add(_idx.Count);
        foreach (var (c, v) in entries) { _idx.Add(c); _val.Add(v); }
        _rowLo.Add(lower); _rowUp.Add(upper);
        return _rowLo.Count - 1;
    }

    /// <summary>Solves the model.</summary>
    /// <param name="maximize"><c>true</c> to maximise the objective, else minimise.</param>
    /// <param name="timeLimitSeconds">Solver time limit.</param>
    /// <returns>The result; a failure to pass the model yields a non-feasible result.</returns>
    public LpResult Solve(bool maximize, double timeLimitSeconds = 60)
    {
        var clock = Stopwatch.StartNew();
        bool mip = _int.Contains(1);
        var model = new HighsModel
        {
            sense = maximize ? HighsObjectiveSense.kMaximize : HighsObjectiveSense.kMinimize,
            colcost = _cost.ToArray(), collower = _lo.ToArray(), colupper = _up.ToArray(),
            rowlower = _rowLo.ToArray(), rowupper = _rowUp.ToArray(),
            a_format = HighsMatrixFormat.kRowwise,
            astart = _start.ToArray(), aindex = _idx.ToArray(), avalue = _val.ToArray(),
            highs_integrality = mip ? _int.ToArray() : null,
            offset = 0,
        };
        using var solver = new HighsLpSolver();
        solver.setBoolOptionValue("output_flag", 0);
        solver.setDoubleOptionValue("time_limit", timeLimitSeconds);
        solver.setDoubleOptionValue("primal_feasibility_tolerance", 1e-9);
        if (mip)
        {
            solver.setDoubleOptionValue("mip_rel_gap", 0);
            solver.setDoubleOptionValue("mip_abs_gap", 1e-9);
            solver.setDoubleOptionValue("mip_feasibility_tolerance", 1e-9);
        }
        var st = mip ? solver.passMip(model) : solver.passLp(model);
        if (st == HighsStatus.kError) return new LpResult("pass error", false, false, 0, [], [], clock.Elapsed.TotalSeconds, false);
        solver.run();
        var status = solver.GetModelStatus();
        var sol = solver.getSolution();
        bool has = sol?.colvalue is { Length: > 0 } cv && cv.Length >= Cols;
        return new LpResult(status.ToString(), status == HighsModelStatus.kOptimal, has && status is HighsModelStatus.kOptimal or HighsModelStatus.kTimeLimit,
            has ? solver.getObjectiveValue() : 0, has ? sol!.colvalue : [], sol?.rowdual ?? [], clock.Elapsed.TotalSeconds,
            status == HighsModelStatus.kTimeLimit);
    }
}
