namespace RegistrationSafetySpike;

/// <summary>Per-model result of repeated random signups for one watch.</summary>
/// <param name="Mean">Mean loss as a share of the cohort.</param>
/// <param name="P95">95th percentile loss.</param>
/// <param name="Max">Largest loss seen.</param>
/// <param name="AnyShare">Share of runs that lost anyone.</param>
public sealed record SimStats(double Mean, double P95, double Max, double AnyShare);

/// <summary>
/// Random signup orders over a watch's slates. Model A: each student takes a uniformly random slate whose sections all
/// have room. Model B: each student picks part by part, uniformly among sections that have room and keep a live slate.
/// </summary>
public sealed class Simulator
{
    private readonly int[][] _slates;
    private readonly List<int>[] _bySection;
    private readonly int[] _cap0;
    private readonly int _parts;
    private readonly int[] _cap, _live, _pos, _cons, _stamp;
    private readonly bool[] _alive;
    private int _liveCount, _stampNo;

    /// <summary>Creates a simulator.</summary>
    /// <param name="slates">Slates as section indexes, one section per part in part order.</param>
    /// <param name="capacity">Capacity of each section.</param>
    public Simulator(int[][] slates, int[] capacity)
    {
        _slates = slates; _cap0 = capacity; _parts = slates[0].Length;
        _bySection = new List<int>[capacity.Length];
        for (int i = 0; i < capacity.Length; i++) _bySection[i] = [];
        for (int s = 0; s < slates.Length; s++) foreach (int v in slates[s]) _bySection[v].Add(s);
        _cap = new int[capacity.Length]; _stamp = new int[capacity.Length];
        _live = new int[slates.Length]; _pos = new int[slates.Length]; _cons = new int[slates.Length];
        _alive = new bool[slates.Length];
    }

    /// <summary>Runs one model many times.</summary>
    /// <param name="modelB"><c>true</c> for section-by-section, <c>false</c> for any workable week.</param>
    /// <param name="students">Cohort size N.</param>
    /// <param name="runs">Number of runs.</param>
    /// <param name="seed">Random seed.</param>
    /// <param name="maxLoss">Largest loss share seen (also in the stats).</param>
    /// <returns>The statistics.</returns>
    public SimStats Run(bool modelB, int students, int runs, int seed)
    {
        var rng = new Random(seed);
        var losses = new double[runs];
        for (int r = 0; r < runs; r++)
        {
            Array.Copy(_cap0, _cap, _cap.Length);
            _liveCount = _slates.Length;
            for (int s = 0; s < _slates.Length; s++) { _live[s] = s; _pos[s] = s; _alive[s] = true; }
            int out_ = 0;
            for (int k = 0; k < students; k++)
            {
                if (_liveCount == 0) { out_ += students - k; break; }
                Seat(modelB ? PickB(rng) : _live[rng.Next(_liveCount)]);
            }
            losses[r] = (double)out_ / students;
        }
        Array.Sort(losses);
        return new SimStats(losses.Average(), losses[(int)Math.Ceiling(0.95 * runs) - 1], losses[^1], losses.Count(l => l > 0) / (double)runs);
    }

    private int PickB(Random rng)
    {
        int n = _liveCount;
        Array.Copy(_live, _cons, n);
        for (int p = 0; p < _parts; p++)
        {
            _stampNo++;
            int distinct = 0;
            for (int i = 0; i < n; i++) { int sec = _slates[_cons[i]][p]; if (_stamp[sec] != _stampNo) { _stamp[sec] = _stampNo; distinct++; } }
            int pickNo = rng.Next(distinct), seen = 0, chosen = -1;
            _stampNo++;
            for (int i = 0; i < n; i++)
            {
                int sec = _slates[_cons[i]][p];
                if (_stamp[sec] == _stampNo) continue;
                _stamp[sec] = _stampNo;
                if (seen++ == pickNo) { chosen = sec; break; }
            }
            int m = 0;
            for (int i = 0; i < n; i++) if (_slates[_cons[i]][p] == chosen) _cons[m++] = _cons[i];
            n = m;
        }
        return _cons[rng.Next(n)];
    }

    private void Seat(int slate)
    {
        foreach (int v in _slates[slate])
            if (--_cap[v] == 0)
                foreach (int s in _bySection[v]) Kill(s);
    }

    private void Kill(int s)
    {
        if (!_alive[s]) return;
        _alive[s] = false;
        int p = _pos[s], last = _live[--_liveCount];
        _live[p] = last; _pos[last] = p;
    }
}
