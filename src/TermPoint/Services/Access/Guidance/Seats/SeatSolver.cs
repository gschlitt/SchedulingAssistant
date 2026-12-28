#if !BROWSER
using Highs;
#endif

namespace TermPoint.Services.Access.Guidance;

/// <summary>
/// The one place the seat check calls the linear-program solver (HiGHS, MIT licence). Desktop only: the browser (WASM
/// demo) build has no solver and says seats are not checked. Every program opened has a solver of its own, so
/// programs may be solved at the same time.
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
        using var program = Open(model, maximize);
        return program?.Solve();
    }

    /// <summary>
    /// Opens a program that is solved, given more columns and solved again (the seat check's column generation). Each
    /// solve starts from the last one's answer, which the new columns leave valid, so it takes a few steps instead of
    /// the whole way: starting afresh each round was about 95% of the seat figures' time (Greg, 2026-12-21).
    /// </summary>
    /// <param name="model">The program to start from; it is not changed.</param>
    /// <param name="maximize"><c>true</c> to maximise the objective, <c>false</c> to minimise it.</param>
    /// <returns>The open program, to be disposed; <c>null</c> when this build has no solver.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="model"/> is null.</exception>
    internal static OpenProgram? Open(LpModel model, bool maximize)
    {
        ArgumentNullException.ThrowIfNull(model);
#if BROWSER
        return null;
#else
        return new OpenProgram(model, maximize);
#endif
    }

    /// <summary>A program held by a solver between solves (see <see cref="Open"/>). Not thread-safe.</summary>
    internal sealed class OpenProgram : IDisposable
    {
#if BROWSER
        /// <summary>Never called: this build has no solver.</summary>
        internal LpSolution Solve() => new(false, 0, [], []);

        /// <summary>Never called: this build has no solver.</summary>
        internal int AddColumn(double cost, IReadOnlyList<int> rows) => -1;

        /// <summary>Never called: this build has no solver.</summary>
        internal void AddRow(double lower, double upper, IReadOnlyList<int> columns) { }

        /// <summary>Never called: this build has no solver.</summary>
        internal void SetRowUpper(int row, double upper) { }

        /// <inheritdoc/>
        public void Dispose() { }
#else
        private readonly HighsLpSolver _solver = new();
        private readonly System.Diagnostics.Stopwatch _spent = new();
        private int _rows;
        private int _columns;
        private bool _failed;

        /// <summary>Hands the program to a new solver.</summary>
        /// <param name="model">The program.</param>
        /// <param name="maximize">Whether to maximise.</param>
        internal OpenProgram(LpModel model, bool maximize)
        {
            _rows = model.RowCount;
            _columns = model.ColumnCount;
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
            _solver.setBoolOptionValue("output_flag", 0);
            _solver.setDoubleOptionValue("primal_feasibility_tolerance", FeasibilityTolerance);
            _failed = _solver.passLp(highs) == HighsStatus.kError;
        }

        /// <summary>Solves the program as it is now.</summary>
        /// <returns>As <see cref="SeatSolver.Solve"/>; once a solve or a new column has failed, never optimal again.</returns>
        internal LpSolution Solve()
        {
            var none = new LpSolution(false, 0, [], []);
            if (_failed) return none;
            // The solver may count its time over all its runs, so the limit is moved on by what is already spent.
            _solver.setDoubleOptionValue("time_limit", _spent.Elapsed.TotalSeconds + TimeLimitSeconds);
            _spent.Start();
            _solver.run();
            _spent.Stop();
            var solution = _solver.GetModelStatus() == HighsModelStatus.kOptimal ? _solver.getSolution() : null;
            if (solution?.colvalue is not { } values || values.Length < _columns
                || solution.rowdual is not { } duals || duals.Length < _rows)
            {
                _failed = true;
                return none;
            }
            return new LpSolution(true, _solver.getObjectiveValue(), values, duals);
        }

        /// <summary>Adds a column, at least 0, with coefficient 1 in the given rows.</summary>
        /// <param name="cost">The objective coefficient.</param>
        /// <param name="rows">The rows it is in.</param>
        /// <returns>The new column's index.</returns>
        internal int AddColumn(double cost, IReadOnlyList<int> rows)
        {
            if (_solver.addCol(cost, 0, double.PositiveInfinity, rows.ToArray(), Enumerable.Repeat(1.0, rows.Count).ToArray())
                == HighsStatus.kError)
                _failed = true;
            return _columns++;
        }

        /// <summary>Adds a row at the end, with coefficient 1 in the given columns.</summary>
        /// <param name="lower">Its lower bound.</param>
        /// <param name="upper">Its upper bound (<see cref="double.PositiveInfinity"/> for none).</param>
        /// <param name="columns">The columns in it.</param>
        internal void AddRow(double lower, double upper, IReadOnlyList<int> columns)
        {
            if (_solver.addRow(lower, upper, columns.ToArray(), Enumerable.Repeat(1.0, columns.Count).ToArray()) == HighsStatus.kError)
                _failed = true;
            _rows++;
        }

        /// <summary>Changes the upper bound of a row that has no lower one; the next solve starts from the last one's answer.</summary>
        /// <param name="row">The row.</param>
        /// <param name="upper">Its new upper bound.</param>
        internal void SetRowUpper(int row, double upper)
        {
            if (_solver.changeRowsBoundsBySet([row], [double.NegativeInfinity], [upper]) == HighsStatus.kError) _failed = true;
        }

        /// <summary>Frees the solver.</summary>
        public void Dispose() => _solver.Dispose();
#endif
    }
}
