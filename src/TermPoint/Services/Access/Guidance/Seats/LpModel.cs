namespace TermPoint.Services.Access.Guidance;

/// <summary>
/// A small linear program, built column by column and row by row: <c>minimise (or maximise) sum cost*x</c> with
/// bounds on every column and on every row's sum. Pure data with no solver types in it, so it is built the same on
/// every platform and can be compared in tests; <see cref="SeatSolver"/> hands it to the solver. Not thread-safe to
/// build, never changed once handed to the solver.
/// </summary>
internal sealed class LpModel
{
    private readonly List<double> _cost = [], _colLower = [], _colUpper = [];
    private readonly List<double> _rowLower = [], _rowUpper = [];
    private readonly List<int> _rowStart = [], _index = [];
    private readonly List<double> _value = [];

    /// <summary>The number of columns added so far.</summary>
    public int ColumnCount => _cost.Count;

    /// <summary>The number of rows added so far.</summary>
    public int RowCount => _rowLower.Count;

    /// <summary>The objective coefficient of every column.</summary>
    public IReadOnlyList<double> Cost => _cost;

    /// <summary>The lower bound of every column.</summary>
    public IReadOnlyList<double> ColumnLower => _colLower;

    /// <summary>The upper bound of every column.</summary>
    public IReadOnlyList<double> ColumnUpper => _colUpper;

    /// <summary>The lower bound of every row.</summary>
    public IReadOnlyList<double> RowLower => _rowLower;

    /// <summary>The upper bound of every row.</summary>
    public IReadOnlyList<double> RowUpper => _rowUpper;

    /// <summary>Where each row's entries start in <see cref="Index"/> and <see cref="Value"/> (row-wise sparse storage).</summary>
    public IReadOnlyList<int> RowStart => _rowStart;

    /// <summary>The column of every entry, row after row.</summary>
    public IReadOnlyList<int> Index => _index;

    /// <summary>The coefficient of every entry, row after row.</summary>
    public IReadOnlyList<double> Value => _value;

    /// <summary>Adds a column.</summary>
    /// <param name="cost">The objective coefficient.</param>
    /// <param name="lower">The lower bound.</param>
    /// <param name="upper">The upper bound (<see cref="double.PositiveInfinity"/> for none).</param>
    /// <returns>The new column's index.</returns>
    public int AddColumn(double cost, double lower, double upper)
    {
        _cost.Add(cost);
        _colLower.Add(lower);
        _colUpper.Add(upper);
        return _cost.Count - 1;
    }

    /// <summary>Adds a row <c>lower &lt;= sum coef*column &lt;= upper</c>.</summary>
    /// <param name="lower">The row's lower bound (<see cref="double.NegativeInfinity"/> for none).</param>
    /// <param name="upper">The row's upper bound (<see cref="double.PositiveInfinity"/> for none).</param>
    /// <param name="entries">The nonzeros as (column, coefficient), in the order given.</param>
    /// <returns>The new row's index.</returns>
    public int AddRow(double lower, double upper, IEnumerable<(int Column, double Coefficient)> entries)
    {
        _rowStart.Add(_index.Count);
        foreach (var (column, coefficient) in entries)
        {
            _index.Add(column);
            _value.Add(coefficient);
        }
        _rowLower.Add(lower);
        _rowUpper.Add(upper);
        return _rowLower.Count - 1;
    }
}

/// <summary>
/// What the solver found for an <see cref="LpModel"/>. Immutable.
/// </summary>
/// <param name="Optimal">Whether the solver proved the solution optimal; when <c>false</c>, <see cref="Objective"/> and <see cref="X"/> mean nothing.</param>
/// <param name="Objective">The objective value at the optimum.</param>
/// <param name="X">The value of every column, in column order (empty when not optimal).</param>
/// <param name="RowDual">
/// The dual value of every row, in row order (empty when not optimal), in the solver's sign convention (HiGHS): for a
/// minimising program, the rate the objective rises per unit more of a row's bound. So an equality row's dual is
/// free in sign, and a "sum at most" row's dual is never positive.
/// </param>
internal sealed record LpSolution(bool Optimal, double Objective, double[] X, double[] RowDual);
