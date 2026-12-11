namespace RegistrationSafetySpike;

/// <summary>The seat-based LP models for one watch (students per slate as continuous amounts).</summary>
public static class SeatModels
{
    /// <summary>Groups slates by the sections they use.</summary>
    /// <param name="n">Number of sections.</param>
    /// <param name="slates">Each slate as section indexes.</param>
    /// <returns>For each section, the indexes of the slates containing it.</returns>
    public static List<int>[] BySection(int n, IReadOnlyList<int[]> slates)
    {
        var by = new List<int>[n];
        for (int v = 0; v < n; v++) by[v] = [];
        for (int s = 0; s < slates.Count; s++) foreach (int v in slates[s]) by[v].Add(s);
        return by;
    }

    /// <summary>Managed enrolment: the most students that can be seated, staff assigning slates.</summary>
    /// <param name="seats">Each section's seats.</param>
    /// <param name="cohort">The cohort size N.</param>
    /// <param name="slates">Each slate as section indexes.</param>
    /// <returns>The LP result; <c>Objective</c> is the most students seated.</returns>
    public static LpResult BestPlacement(double[] seats, double cohort, IReadOnlyList<int[]> slates)
    {
        var b = new LpBuilder();
        for (int s = 0; s < slates.Count; s++) b.AddCol(1, 0, double.PositiveInfinity);
        var by = BySection(seats.Length, slates);
        for (int v = 0; v < seats.Length; v++)
            if (by[v].Count > 0) b.AddRow(double.NegativeInfinity, seats[v], by[v].Select(s => (s, 1.0)));
        b.AddRow(double.NegativeInfinity, cohort, Enumerable.Range(0, slates.Count).Select(s => (s, 1.0)));
        return b.Solve(maximize: true);
    }

    /// <summary>Stretch: the smallest r such that all N students fit with load(v) &lt;= r * seats(v).</summary>
    /// <param name="seats">Each section's seats.</param>
    /// <param name="cohort">The cohort size N.</param>
    /// <param name="slates">Each slate as section indexes.</param>
    /// <returns>The LP result; <c>Objective</c> is r (not feasible when a needed section has no seats).</returns>
    public static LpResult Stretch(double[] seats, double cohort, IReadOnlyList<int[]> slates)
    {
        var b = new LpBuilder();
        for (int s = 0; s < slates.Count; s++) b.AddCol(0, 0, double.PositiveInfinity);
        int r = b.AddCol(1, 0, double.PositiveInfinity);
        var by = BySection(seats.Length, slates);
        for (int v = 0; v < seats.Length; v++)
            if (by[v].Count > 0) b.AddRow(double.NegativeInfinity, 0, by[v].Select(s => (s, 1.0)).Append((r, -seats[v])));
        b.AddRow(cohort, cohort, Enumerable.Range(0, slates.Count).Select(s => (s, 1.0)));
        return b.Solve(maximize: false);
    }
}

/// <summary>
/// Typical signups for all programs at once on shared integer seats: every student arrives in one random order. A
/// program's student takes a uniformly random slate of its own watch whose sections all have room (model A); a non-watch
/// student takes, in each of its components independently, a random section with room (no clash logic).
/// </summary>
public sealed class JointSimulator
{
    private readonly int[][][] _slates;
    private readonly List<(int P, int S)>[] _bySection;
    private readonly int[] _cap0;
    private readonly int[][] _live0, _pos0, _comps;
    private readonly int[] _liveCount0;

    /// <summary>Creates the simulator.</summary>
    /// <param name="slates">For each program, its slates as global section indexes.</param>
    /// <param name="seats">Integer seats per global section (a huge number for no limit).</param>
    /// <param name="comps">For each non-watch component, its sections (global indexes).</param>
    public JointSimulator(int[][][] slates, int[] seats, int[][] comps)
    {
        _slates = slates; _cap0 = seats; _comps = comps;
        _bySection = new List<(int, int)>[seats.Length];
        for (int v = 0; v < seats.Length; v++) _bySection[v] = [];
        _live0 = new int[slates.Length][]; _pos0 = new int[slates.Length][]; _liveCount0 = new int[slates.Length];
        for (int p = 0; p < slates.Length; p++)
        {
            _live0[p] = new int[slates[p].Length]; _pos0[p] = new int[slates[p].Length];
            for (int s = 0; s < slates[p].Length; s++)
            {
                foreach (int v in slates[p][s]) _bySection[v].Add((p, s));
                bool ok = slates[p][s].All(v => seats[v] > 0);
                if (ok) { _live0[p][_liveCount0[p]] = s; _pos0[p][s] = _liveCount0[p]++; } else _pos0[p][s] = -1;
            }
        }
    }

    /// <summary>Runs many random orders.</summary>
    /// <param name="students">Cohort size per program.</param>
    /// <param name="nonWatch">Non-watch students per component.</param>
    /// <param name="runs">Number of runs.</param>
    /// <param name="seed">Random seed.</param>
    /// <returns>For each program, the students left out in each run; and the non-watch students left out in each run.</returns>
    public (int[][] Lost, int[] NonWatchLost) Run(int[] students, int[] nonWatch, int runs, int seed)
    {
        int progs = _slates.Length;
        var rng = new Random(seed);
        var lost = new int[progs][];
        for (int p = 0; p < progs; p++) lost[p] = new int[runs];
        var nwLost = new int[runs];
        var order = students.SelectMany((n, p) => Enumerable.Repeat(p, n)).Concat(nonWatch.SelectMany((n, c) => Enumerable.Repeat(~c, n))).ToArray();
        var cap = new int[_cap0.Length];
        var live = new int[progs][]; var pos = new int[progs][]; var count = new int[progs];
        for (int p = 0; p < progs; p++) { live[p] = new int[_slates[p].Length]; pos[p] = new int[_slates[p].Length]; }
        void SeatAt(int v)
        {
            if (--cap[v] == 0)
                foreach (var (q, s) in _bySection[v]) Kill(live[q], pos[q], ref count[q], s);
        }
        for (int r = 0; r < runs; r++)
        {
            Array.Copy(_cap0, cap, cap.Length);
            for (int p = 0; p < progs; p++) { Array.Copy(_live0[p], live[p], live[p].Length); Array.Copy(_pos0[p], pos[p], pos[p].Length); count[p] = _liveCount0[p]; }
            for (int i = order.Length - 1; i > 0; i--) { int j = rng.Next(i + 1); (order[i], order[j]) = (order[j], order[i]); }
            foreach (int who in order)
            {
                if (who >= 0)
                {
                    if (count[who] == 0) { lost[who][r]++; continue; }
                    foreach (int v in _slates[who][live[who][rng.Next(count[who])]]) SeatAt(v);
                }
                else
                {
                    var cs = _comps[~who];
                    int open = 0;
                    foreach (int v in cs) if (cap[v] > 0) open++;
                    if (open == 0) { nwLost[r]++; continue; }
                    int k = rng.Next(open);
                    foreach (int v in cs) if (cap[v] > 0 && k-- == 0) { SeatAt(v); break; }
                }
            }
        }
        return (lost, nwLost);
    }

    /// <summary>Removes a slate from a program's live list (swap-remove), if it is still there.</summary>
    /// <param name="live">The program's live slate list.</param>
    /// <param name="pos">Each slate's position in <paramref name="live"/>, or -1 when dead.</param>
    /// <param name="count">The live count.</param>
    /// <param name="s">The slate to kill.</param>
    private static void Kill(int[] live, int[] pos, ref int count, int s)
    {
        int at = pos[s];
        if (at < 0) return;
        int last = live[--count];
        live[at] = last; pos[last] = at; pos[s] = -1;
    }
}
