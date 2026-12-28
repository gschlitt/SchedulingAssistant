namespace TermPoint.Services.Access.Guidance;

/// <summary>
/// The most students of one watch who can still have a full slate, for any seats left and students to come, with the
/// price of every section (Greg's program). Maximise students placed: a column per slate, a row per section with a
/// capacity (its slates' students at most the seats left) and a last row for the students still to come. Slates are added as they
/// are needed, as in <see cref="SeatCheck"/>; the program stays open from one question to the next, so each solve starts
/// from the last one's answer. Not thread-safe.
///
/// <para><b>The prices.</b> A section's price is what one seat more in it would add, and the students' value what one
/// student more would. Every slate costs at least 1 in all, or it would be worth adding.</para>
///
/// <para><b>Full sections</b> have no single price. They cost 1 in the search for slates, which rules them out: without that
/// the search spends nearly all its time on slates nobody can take (2026-12-28: over 90 s against 18 s on Toronto).</para>
/// </summary>
internal sealed class SeatingProgram : IDisposable
{
    /// <summary>Absorbs the solver's rounding: far below any real difference in price.</summary>
    private const double PriceTolerance = 1e-9;

    private readonly SlateSearch _search;
    private readonly SeatSolver.OpenProgram _program;
    private readonly int[] _rowOf;
    private readonly int[] _candidateOf;
    private readonly double[] _upper;
    private readonly List<int[]> _slates = [];
    private readonly HashSet<string> _known = new(StringComparer.Ordinal);
    private readonly Dictionary<string, int> _candidateOfId;

    /// <summary>What the program answers for one state.</summary>
    /// <param name="Seated">The most students who can still have a full slate.</param>
    /// <param name="Prices">The price of each candidate; 0 for one with no limit.</param>
    /// <param name="Value">What one student more would add.</param>
    internal sealed record Answer(double Seated, double[] Prices, double Value);

    private SeatingProgram(SlateSearch search, IReadOnlyList<int[]> slates, int[] rowOf, int[] candidateOf,
        SeatSolver.OpenProgram program, double[] upper, Dictionary<string, int> candidateOfId)
    {
        _search = search;
        _rowOf = rowOf;
        _candidateOf = candidateOf;
        _program = program;
        _upper = upper;
        _candidateOfId = candidateOfId;
        foreach (var slate in slates)
        {
            _slates.Add(slate);
            _known.Add(KeyOf(slate));
        }
    }

    /// <summary>Opens the program of a watch.</summary>
    /// <param name="search">The watch's slate search.</param>
    /// <param name="seats">Each candidate's seats at the start; <see cref="int.MaxValue"/> for no limit.</param>
    /// <param name="students">The watch's students.</param>
    /// <param name="start">Full slates to start from, section ids in group order; others are left out. They change only the speed.</param>
    /// <returns>The program, to be disposed; null when this build has no solver or the watch has no full slate.</returns>
    public static SeatingProgram? Open(SlateSearch search, int[] seats, int students, IEnumerable<IReadOnlyList<string>> start)
    {
        if (!SeatSolver.Available) return null;
        var candidateOfId = new Dictionary<string, int>(StringComparer.Ordinal);
        for (int c = 0; c < search.CandidateCount; c++) candidateOfId[search.SectionAt(c).Id] = c;
        var known = new HashSet<string>(StringComparer.Ordinal);
        var slates = start.Where(search.IsFullSlate).Select(ids => ids.Select(id => candidateOfId[id]).ToArray())
            .Where(s => known.Add(KeyOf(s))).ToList();
        if (slates.Count == 0)
        {
            if (search.CheapestSlate(_ => 0, double.PositiveInfinity) is not { } any) return null;
            slates.Add(any.Select(s => candidateOfId[s.Id]).ToArray());
        }

        var candidateOf = Enumerable.Range(0, seats.Length).Where(c => seats[c] != int.MaxValue).ToArray();
        var rowOf = Enumerable.Repeat(-1, seats.Length).ToArray();
        for (int r = 0; r < candidateOf.Length; r++) rowOf[candidateOf[r]] = r;
        var lp = new LpModel();
        var through = candidateOf.Select(_ => new List<int>()).ToArray();
        foreach (var slate in slates)
        {
            int column = lp.AddColumn(1, 0, double.PositiveInfinity);
            foreach (int c in slate) if (rowOf[c] >= 0) through[rowOf[c]].Add(column);
        }
        var upper = candidateOf.Select(c => (double)seats[c]).Append(students).ToArray();
        for (int r = 0; r < through.Length; r++) lp.AddRow(double.NegativeInfinity, upper[r], through[r].Select(c => (c, 1.0)));
        lp.AddRow(double.NegativeInfinity, students, Enumerable.Range(0, slates.Count).Select(c => (c, 1.0)));
        return SeatSolver.Open(lp, maximize: true) is { } program
            ? new SeatingProgram(search, slates, rowOf, candidateOf, program, upper, candidateOfId) : null;
    }

    /// <summary>Asks for a state.</summary>
    /// <param name="seats">The seats left in each candidate.</param>
    /// <param name="toCome">The watch's students still to come.</param>
    /// <returns>The answer; null when the solver found none. The program is then of no more use.</returns>
    public Answer? Solve(int[] seats, int toCome)
    {
        for (int r = 0; r < _candidateOf.Length; r++) SetUpper(r, seats[_candidateOf[r]]);
        SetUpper(_candidateOf.Length, toCome);
        for (int round = 0; round < SeatCheck.MaxRounds; round++)
        {
            var solution = _program.Solve();
            if (!solution.Optimal) return null;
            // maximising: a row that says "at most" has a dual of 0 or more
            var prices = _rowOf.Select(r => r < 0 ? 0 : Math.Max(0, solution.RowDual[r])).ToArray();
            double value = Math.Max(0, solution.RowDual[_candidateOf.Length]);
            if (toCome == 0 || Cheaper(prices, seats, value) is not { } slate || !_known.Add(KeyOf(slate)))
                return new Answer(solution.Objective, prices, value);
            _slates.Add(slate);
            _program.AddColumn(1, slate.Where(c => _rowOf[c] >= 0).Select(c => _rowOf[c]).Append(_candidateOf.Length).ToList());
        }
        return null;
    }

    /// <summary>
    /// Several sets of prices can be right at once. These are the ones that make a choice cost the most, for a choice the
    /// solver's own prices do not account for: maximise the price of the seats taken, over all prices at which every slate
    /// costs at least 1 and the seats left and students to come are worth no more than <paramref name="seated"/>.
    /// </summary>
    /// <param name="seats">The seats left before the choice.</param>
    /// <param name="toCome">The watch's students still to come before it.</param>
    /// <param name="seated">The most who could be seated before it (<see cref="Answer.Seated"/>).</param>
    /// <param name="choice">The choice.</param>
    /// <returns>The prices, <see cref="Answer.Seated"/> as given; null when the solver found none.</returns>
    public Answer? DearestFor(int[] seats, int toCome, double seated, SignupChoice choice)
    {
        const double slack = 1e-7;   // the solver's rounding in seated
        int students = _candidateOf.Length;
        var lp = new LpModel();
        var taken = choice.Taken.ToHashSet();
        foreach (int c in _candidateOf) lp.AddColumn(taken.Contains(c) ? 1 : 0, seats[c] == 0 ? 1 : 0, double.PositiveInfinity);
        lp.AddColumn(choice.Own ? 1 : 0, 0, double.PositiveInfinity);
        lp.AddRow(double.NegativeInfinity, seated + slack, _candidateOf.Select((c, r) => (r, (double)seats[c])).Append((students, toCome)).Where(e => e.Item2 != 0));
        foreach (var slate in _slates) lp.AddRow(1, double.PositiveInfinity, EntriesOf(slate).Select(r => (r, 1.0)));
        using var program = SeatSolver.Open(lp, maximize: true);
        for (int round = 0; program is not null && round < SeatCheck.MaxRounds; round++)
        {
            var solution = program.Solve();
            if (!solution.Optimal) return null;
            var prices = _rowOf.Select(r => r < 0 ? 0 : Math.Max(0, solution.X[r])).ToArray();
            double value = Math.Max(0, solution.X[students]);
            if (Cheaper(prices, seats, value + slack) is not { } slate) return new Answer(seated, prices, value);
            program.AddRow(1, double.PositiveInfinity, EntriesOf(slate));
        }
        return null;

        IReadOnlyList<int> EntriesOf(int[] slate) => slate.Where(c => _rowOf[c] >= 0).Select(c => _rowOf[c]).Append(students).ToList();
    }

    /// <summary>A slate that costs less than 1 with the students' value counted, so one the prices do not allow for; null when there is none.</summary>
    private int[]? Cheaper(double[] prices, int[] seats, double value) =>
        _search.CheapestSlate(id => _candidateOfId[id] is var c && seats[c] == 0 ? 1 : prices[c], 1 - value - PriceTolerance)
            ?.Select(s => _candidateOfId[s.Id]).ToArray();

    /// <summary>Sets a row's limit when it changed.</summary>
    private void SetUpper(int row, double upper)
    {
        if (_upper[row] == upper) return;
        _upper[row] = upper;
        _program.SetRowUpper(row, upper);
    }

    /// <summary>Tells slates apart.</summary>
    private static string KeyOf(int[] slate) => string.Join(',', slate);

    /// <summary>Frees the solver.</summary>
    public void Dispose() => _program.Dispose();
}
