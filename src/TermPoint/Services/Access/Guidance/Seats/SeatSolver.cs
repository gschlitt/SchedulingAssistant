#if !BROWSER
using Highs;
#endif

namespace TermPoint.Services.Access.Guidance;

/// <summary>
/// The one place the seat check calls the linear-program solver (HiGHS, MIT licence). Desktop only: the browser (WASM
/// demo) build has no solver and says seats are not checked. A new solver is made for every call, so calls may run
/// at the same time.
/// </summary>
internal static class SeatSolver
{
    /// <summary>The most seconds the solver may spend on one model.</summary>
    private const double TimeLimitSeconds = 10;

    /// <summary>The solver's primal feasibility tolerance (tight, so whole-number answers come out whole).</summary>
    private const double FeasibilityTolerance = 1e-9;

    /// <summary>Whether a solver exists in this build (false in the browser build).</summary>
    public static bool Available =>
#if BROWSER
        false;
#else
        true;
#endif

    /// <summary>Solves a model.</summary>
    /// <param name="model">The model; it is not changed.</param>
    /// <param name="maximize"><c>true</c> to maximise the objective, <c>false</c> to minimise it.</param>
    /// <returns>
    /// The solution, with its row duals; one that is not <see cref="LpSolution.Optimal"/> when the solver did not prove optimality (a time
    /// limit, an error passing the model). <c>null</c> when this build has no solver.
    /// </returns>
    /// <exception cref="ArgumentNullException"><paramref name="model"/> is null.</exception>
    internal static LpSolution? Solve(LpModel model, bool maximize)
    {
        ArgumentNullException.ThrowIfNull(model);
#if BROWSER
        return null;
#else
        var highs = new HighsModel
        {
            sense = maximize ? HighsObjectiveSense.kMaximize : HighsObjectiveSense.kMinimize,
            colcost = model.Cost.ToArray(),
            collower = model.ColumnLower.ToArray(),
            colupper = model.ColumnUpper.ToArray(),
            rowlower = model.RowLower.ToArray(),
            rowupper = model.RowUpper.ToArray(),
            a_format = HighsMatrixFormat.kRowwise,
            astart = model.RowStart.ToArray(),
            aindex = model.Index.ToArray(),
            avalue = model.Value.ToArray(),
            highs_integrality = null,
            offset = 0,
        };
        using var solver = new HighsLpSolver();
        solver.setBoolOptionValue("output_flag", 0);
        solver.setDoubleOptionValue("time_limit", TimeLimitSeconds);
        solver.setDoubleOptionValue("primal_feasibility_tolerance", FeasibilityTolerance);
        if (solver.passLp(highs) == HighsStatus.kError) return new LpSolution(false, 0, [], []);
        solver.run();
        if (solver.GetModelStatus() != HighsModelStatus.kOptimal) return new LpSolution(false, 0, [], []);
        var solution = solver.getSolution();
        var values = solution?.colvalue;
        var duals = solution?.rowdual;
        if (values is null || values.Length < model.ColumnCount || duals is null || duals.Length < model.RowCount)
            return new LpSolution(false, 0, [], []);
        return new LpSolution(true, solver.getObjectiveValue(), values, duals);
#endif
    }
}
