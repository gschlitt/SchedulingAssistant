namespace TermPoint.Services.Access.Guidance;

/// <summary>
/// The runs of one typical signup (a seat group, or one watch's even shares), worked out only as far as someone has
/// asked: a first look of a few runs when the signup is made, more a batch at a time when a comparison needs them
/// (<see cref="TypicalSignup.Compare"/>). A run's draws come from its run number alone (<see cref="StableRandom"/>), so
/// the first <c>n</c> runs are the same whenever and however they are worked out, and a comparison that stops at
/// <c>n</c> gives the same answer every time. Thread-safe: one thread extends at a time and the others wait for it.
///
/// <para>The simulations are kept while more runs may be asked for (building one sorts every student's key, so it is
/// not rebuilt for each batch) and let go once every run is done.</para>
/// </summary>
internal sealed class SignupRuns
{
    private readonly Func<SignupSimulation> _make;
    private readonly object _gate = new();
    private readonly int[][] _left;
    private List<SignupSimulation>? _sims = [];
    private int _done;

    /// <summary>
    /// Makes the store; no run is worked out yet.
    /// </summary>
    /// <param name="members">How many watches the simulation counts.</param>
    /// <param name="max">The most runs that can be asked for.</param>
    /// <param name="make">Builds a simulation; every call must build the same one. Must not observe a cancellation token.</param>
    /// <exception cref="ArgumentNullException"><paramref name="make"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="members"/> is below 0 or <paramref name="max"/> below 1.</exception>
    public SignupRuns(int members, int max, Func<SignupSimulation> make)
    {
        ArgumentNullException.ThrowIfNull(make);
        ArgumentOutOfRangeException.ThrowIfNegative(members);
        ArgumentOutOfRangeException.ThrowIfLessThan(max, 1);
        _make = make;
        Max = max;
        _left = new int[members][];
        for (int i = 0; i < members; i++) _left[i] = new int[max];
    }

    /// <summary>The most runs that can be asked for.</summary>
    public int Max { get; }

    /// <summary>How many runs have been worked out so far. For tests and timing.</summary>
    public int Done { get { lock (_gate) return _done; } }

    /// <summary>
    /// The number of a watch's students left out in each of the first <paramref name="runs"/> runs, working out any
    /// not done yet (on every core, see <see cref="SignupSimulation.Cores"/>), and a few more where that keeps every core
    /// busy to the end (<see cref="Ensure"/>).
    /// </summary>
    /// <param name="member">The watch's index in the simulation.</param>
    /// <param name="runs">How many runs; clamped to 1..<see cref="Max"/>.</param>
    /// <returns>A copy of the counts, by run number.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="member"/> is not a watch of the simulation.</exception>
    public int[] Left(int member, int runs)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(member);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(member, _left.Length);
        runs = Math.Clamp(runs, 1, Max);
        lock (_gate)
        {
            Ensure(runs);
            return _left[member][..runs];
        }
    }

    /// <summary>
    /// Works out the runs up to at least <paramref name="runs"/>; called under the lock. The batch is rounded up to a
    /// whole number of runs per core, so no core waits for the others (10 runs on 4 cores take as long as 12). The extra
    /// runs are kept for the next batch and never change an answer: a caller only sees the runs it asked for.
    /// </summary>
    private void Ensure(int runs)
    {
        if (runs <= _done) return;
        int cores = SignupSimulation.Cores;
        runs = Math.Min(Max, _done + (runs - _done + cores - 1) / cores * cores);
        int threads = Math.Min(cores, runs - _done);
        var sims = _sims!;
        // Built one after another (building one may set up the searches' shared bit sets).
        while (sims.Count < threads) sims.Add(_make());
        SignupSimulation.RunRange(sims, _done, runs, _left);
        _done = runs;
        if (_done >= Max) _sims = null;
    }
}
