namespace TermPoint.Services.Access.Guidance;

/// <summary>One watch's students for <see cref="SignupSimulation"/>.</summary>
/// <param name="WatchId">The watch's tag id.</param>
/// <param name="Students">How many students.</param>
/// <param name="Slates">Every full slate, each as indexes into the simulation's sections, in the engine's order.</param>
internal sealed record SimWatch(string WatchId, int Students, int[][] Slates);

/// <summary>One course part's outside students for <see cref="SignupSimulation"/>.</summary>
/// <param name="Key">The part's name in student keys: <c>courseId/componentTypeId</c>.</param>
/// <param name="Students">How many outside students.</param>
/// <param name="Sections">The part's sections as indexes into the simulation's sections, ordinal by section id.</param>
internal sealed record SimOutside(string Key, int Students, int[] Sections);

/// <summary>
/// Random signups over whole seats. Every student of every watch and every outside student arrives in an order drawn
/// from the student's own key and the run number (<see cref="StableRandom"/>), so the same student gets the same draws
/// before and after a move and an unchanged timetable gives exactly the same answer. A watch's student takes a random
/// slate all of whose sections still have a seat (the k-th open slate in the slate list's own order, which never
/// depends on what was closed before: slates are kept in a Fenwick tree over the list). An outside student takes a
/// random section with a seat left in its part. A student with nothing open is left out. A section with no seat limit
/// never fills. Built once, run many times, with arrays reused so a run allocates nothing.
/// </summary>
internal sealed class SignupSimulation
{
    private const ulong OrderPurpose = 0x4F52444552535550UL;
    private const ulong PickPurpose = 0x5049434B53454154UL;

    private readonly SimWatch[] _watches;
    private readonly SimOutside[] _outside;
    private readonly int[] _seats0;

    // Fixed after construction.
    private readonly int[][][] _slatesOf;      // [watch][section] -> slates holding the section (null when none)
    private readonly int[][] _tree0;           // [watch] initial Fenwick tree (after sections with no seats are closed)
    private readonly bool[][] _open0;          // [watch] initial open flags
    private readonly int[] _openCount0;
    private readonly int[] _topBit;            // [watch] highest power of two <= slate count

    // Students, in canonical order: watches in order, then outside parts in order.
    private readonly int _n;
    private readonly ulong[] _studentKey;
    private readonly int[] _studentRank;       // ordinal rank of the student's key text (tie break)
    private readonly int[] _studentOwner;      // watch index, or watches.Length + outside index

    // Per-run working state.
    private readonly int[] _left;
    private readonly int[][] _tree;
    private readonly bool[][] _open;
    private readonly int[] _openCount;
    private readonly ulong[] _arrival;
    private readonly int[] _order;

    /// <summary>
    /// Builds the simulation.
    /// </summary>
    /// <param name="sectionCount">How many sections the indexes in the other arguments range over.</param>
    /// <param name="seats">Each section's whole seats; <see cref="int.MaxValue"/> for no limit.</param>
    /// <param name="watches">The watches, in canonical order.</param>
    /// <param name="outside">The outside students of the parts, in canonical order.</param>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    public SignupSimulation(int sectionCount, int[] seats, IReadOnlyList<SimWatch> watches, IReadOnlyList<SimOutside> outside)
    {
        ArgumentNullException.ThrowIfNull(seats);
        ArgumentNullException.ThrowIfNull(watches);
        ArgumentNullException.ThrowIfNull(outside);
        _watches = watches.ToArray();
        _outside = outside.ToArray();
        _seats0 = seats;
        int w = _watches.Length;

        _slatesOf = new int[w][][];
        _tree0 = new int[w][];
        _open0 = new bool[w][];
        _openCount0 = new int[w];
        _topBit = new int[w];
        _tree = new int[w][];
        _open = new bool[w][];
        _openCount = new int[w];
        for (int i = 0; i < w; i++) BuildWatch(i, sectionCount);

        int total = _watches.Sum(x => x.Students) + _outside.Sum(x => x.Students);
        _n = total;
        _studentKey = new ulong[total];
        _studentRank = new int[total];
        _studentOwner = new int[total];
        var texts = new string[total];
        int at = 0;
        for (int i = 0; i < w; i++)
            for (int s = 0; s < _watches[i].Students; s++, at++) { texts[at] = _watches[i].WatchId + "#" + s; _studentOwner[at] = i; }
        for (int i = 0; i < _outside.Length; i++)
            for (int s = 0; s < _outside[i].Students; s++, at++) { texts[at] = _outside[i].Key + "#" + s; _studentOwner[at] = w + i; }
        var rank = Enumerable.Range(0, total).OrderBy(i => texts[i], StringComparer.Ordinal).ToArray();
        for (int r = 0; r < total; r++) _studentRank[rank[r]] = r;
        for (int i = 0; i < total; i++) _studentKey[i] = StableRandom.Key(texts[i]);

        _left = new int[sectionCount];
        _arrival = new ulong[total];
        _order = new int[total];
    }

    /// <summary>Indexes a watch's slates by section, and makes its starting tree with the slates of seatless sections closed.</summary>
    private void BuildWatch(int i, int sectionCount)
    {
        var slates = _watches[i].Slates;
        var lists = new List<int>?[sectionCount];
        for (int j = 0; j < slates.Length; j++)
            foreach (int s in slates[j]) (lists[s] ??= []).Add(j);
        var of = new int[sectionCount][];
        for (int s = 0; s < sectionCount; s++) of[s] = lists[s]?.Distinct().ToArray()!;
        _slatesOf[i] = of;

        int n = slates.Length;
        var open = new bool[n];
        Array.Fill(open, true);
        for (int s = 0; s < sectionCount; s++)
            if (_seats0[s] <= 0 && of[s] is not null)
                foreach (int j in of[s]) open[j] = false;
        var tree = new int[n + 1];
        for (int k = 1; k <= n; k++)
        {
            if (open[k - 1]) tree[k]++;
            int parent = k + (k & -k);
            if (parent <= n) tree[parent] += tree[k];
        }
        _tree0[i] = tree;
        _open0[i] = open;
        _openCount0[i] = open.Count(o => o);
        int top = 1;
        while (top * 2 <= n) top *= 2;
        _topBit[i] = n == 0 ? 0 : top;
        _tree[i] = new int[n + 1];
        _open[i] = new bool[n];
    }

    /// <summary>
    /// Runs the signup <paramref name="runs"/> times.
    /// </summary>
    /// <param name="runs">How many random signup orders.</param>
    /// <returns>For each watch (in the constructor's order) the number of its students left out in each run.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="runs"/> is below 1.</exception>
    public int[][] Run(int runs)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(runs, 1);
        var result = new int[_watches.Length][];
        for (int i = 0; i < result.Length; i++) result[i] = new int[runs];
        for (int r = 0; r < runs; r++) RunOnce(r, result);
        return result;
    }

    /// <summary>One signup order: arrival keys from the run number, then every student in arrival order.</summary>
    private void RunOnce(int run, int[][] result)
    {
        Array.Copy(_seats0, _left, _left.Length);
        for (int i = 0; i < _watches.Length; i++)
        {
            Array.Copy(_tree0[i], _tree[i], _tree0[i].Length);
            Array.Copy(_open0[i], _open[i], _open0[i].Length);
            _openCount[i] = _openCount0[i];
        }
        for (int s = 0; s < _n; s++)
        {
            _arrival[s] = StableRandom.Mix(StableRandom.Mix(_studentKey[s], (ulong)run), OrderPurpose);
            _order[s] = s;
        }
        Array.Sort(_order, (a, b) =>
        {
            int c = _arrival[a].CompareTo(_arrival[b]);
            return c != 0 ? c : _studentRank[a].CompareTo(_studentRank[b]);
        });

        int w = _watches.Length;
        foreach (int s in _order)
        {
            double draw = StableRandom.Unit(StableRandom.Mix(StableRandom.Mix(_studentKey[s], (ulong)run), PickPurpose));
            int owner = _studentOwner[s];
            if (owner < w)
            {
                if (_openCount[owner] == 0) { result[owner][run]++; continue; }
                int slate = KthOpen(owner, (int)(draw * _openCount[owner]));
                foreach (int section in _watches[owner].Slates[slate]) Take(section);
            }
            else if (!TakeOutside(_outside[owner - w].Sections, draw)) { /* an outside student's loss is not reported */ }
        }
    }

    /// <summary>An outside student takes the k-th section with a seat left.</summary>
    private bool TakeOutside(int[] sections, double draw)
    {
        int open = 0;
        foreach (int s in sections) if (_left[s] > 0) open++;
        if (open == 0) return false;
        int k = (int)(draw * open);
        foreach (int s in sections)
            if (_left[s] > 0 && k-- == 0) { Take(s); return true; }
        return false;
    }

    /// <summary>Takes one seat of a section; when it was the last, closes every open slate that holds it.</summary>
    private void Take(int section)
    {
        if (_left[section] == int.MaxValue) return;
        if (--_left[section] > 0) return;
        for (int i = 0; i < _watches.Length; i++)
        {
            var slates = _slatesOf[i][section];
            if (slates is null) continue;
            foreach (int j in slates) Close(i, j);
        }
    }

    /// <summary>Closes a slate of a watch if it is open.</summary>
    private void Close(int watch, int slate)
    {
        if (!_open[watch][slate]) return;
        _open[watch][slate] = false;
        _openCount[watch]--;
        var tree = _tree[watch];
        for (int k = slate + 1; k < tree.Length; k += k & -k) tree[k]--;
    }

    /// <summary>The index of the k-th (from 0) open slate of a watch, by descending the Fenwick tree.</summary>
    private int KthOpen(int watch, int k)
    {
        var tree = _tree[watch];
        int pos = 0, remaining = k + 1;
        for (int step = _topBit[watch]; step > 0; step >>= 1)
        {
            int next = pos + step;
            if (next < tree.Length && tree[next] < remaining) { pos = next; remaining -= tree[next]; }
        }
        return pos;
    }
}
