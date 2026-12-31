namespace TermPoint.Services.Access.Guidance;

/// <summary>One watch's students for <see cref="SignupSimulation"/>.</summary>
/// <param name="WatchId">The watch's tag id.</param>
/// <param name="Students">How many students.</param>
/// <param name="Search">The watch's slate search: its groups and candidates. Its slates are never listed.</param>
/// <param name="SimIndexOfCandidate">For each candidate index of <paramref name="Search"/>, the index of that section in the simulation's sections.</param>
/// <param name="HeldOfCandidate">For each candidate index, the seats held there for this watch by a reserve (<see cref="SeatSplit"/>); null for none anywhere.</param>
/// <param name="MaximumOfCandidate">For each candidate index, whether that reserve is a Maximum (the watch takes no open seat there); null for none anywhere.</param>
internal sealed record SimWatch(string WatchId, int Students, SlateSearch Search, int[] SimIndexOfCandidate,
    int[]? HeldOfCandidate = null, bool[]? MaximumOfCandidate = null);

/// <summary>
/// Random signups over whole seats. Every student of every watch arrives in an order drawn
/// from the student's own key and the run number (<see cref="StableRandom"/>), so the same student gets the same draws
/// before and after a move and an unchanged timetable gives exactly the same answer.
///
/// <para><b>A watch's student builds their own slate</b> (Greg, 2026-12-14: with undirected registration that is all we
/// can assume). They go through their courses in a random order and, for each part of a course (its component groups,
/// in group order), take a random section that still has a seat and that can still complete a full slate with what
/// they already hold, with full sections left out. Visiting a part's open sections in random order and taking the
/// first that can complete a slate is a uniform pick among those that can. A student for whom no full slate exists
/// when they arrive is left out. Slates are never listed (a big watch has millions), so a watch of any size can be
/// signed up. The odds therefore differ from the old model, where each student took a uniformly random whole slate:
/// a section that fits with many others is no longer favoured.</para>
///
/// <para>A watch that has no full slate avoiding full sections never gets one again in the same run (sections only
/// fill), so it is marked dead for the rest of the run and its later students are left out without a search. A
/// witness slate (a full slate avoiding full sections) is kept per watch and per student: while it is still valid it
/// proves every pick it contains can finish, so no search is needed to accept it; nor for a section that fits beside
/// every other pick of the witness, since the witness with it swapped in is a full slate too. The searches themselves
/// use the search's bit sets (<see cref="SlateBits"/>), which see a dead end several steps sooner than the walk. A
/// section that a student holding nothing yet finds in no open full slate is set aside for the rest of the run: sections
/// only fill, so every later search for it would say no as well. None of this changes a figure; a profile on UVic
/// (2026-12-15) found the searches were nearly all of the time, most of them finding no slate. All draws are keyed by section id and
/// course id, never by index, so a student keeps their draws when a timetable move changes the candidate lists.</para>
///
/// <para>Students in no watch are not simulated: they enrol after the watches' students (see <see cref="TypicalSignup"/>).
/// A section with no seat limit never fills. Whether a section is open is always asked for a watch
/// (<see cref="IsOpenTo"/>, <see cref="Take"/>): with reserves (designs/access-guidance/reserves.md) a section's open
/// seats are shared, and a watch with seats held there takes those first, then open ones unless its reserve is a
/// Maximum. So a section can be full for one watch and open to another. Built once, run many times, with arrays reused so a run allocates almost nothing.</para>
/// </summary>
internal sealed class SignupSimulation
{
    private const ulong OrderPurpose = 0x4F52444552535550UL;
    private const ulong PickPurpose = 0x5049434B53454154UL;
    private const ulong CoursePurpose = 0x434F555253455053UL;

    private readonly SimWatch[] _watches;
    private readonly int[] _seats0;

    // Fixed after construction, per watch.
    private readonly int[][][] _courseGroups;  // [watch][course] -> group indexes of the course, in group order
    private readonly ulong[][] _courseKey;     // [watch][course] -> key of the course id
    private readonly string[][] _courseId;     // [watch][course] -> course id
    private readonly ulong[][] _candKey;       // [watch][candidate] -> key of the section id
    private readonly bool[][] _avoided0;       // [watch][candidate] -> section has no seat at the start
    private readonly int[][] _held0;           // [watch][candidate] -> seats held for the watch at the start
    private readonly bool[][] _maximum;        // [watch][candidate] -> the watch takes no open seat there
    private readonly int[][] _holders;         // [sim section] -> pairs (watch, candidate) holding it, flattened
    private readonly SlateBits[] _bits;        // [watch] the search's bit sets
    private readonly SlateBits.Scratch[] _scratch; // [watch] working space for its searches
    private readonly ulong[][] _open0;         // [watch] candidates with a seat at the start, as bits

    // Students, in canonical order: watches in order.
    private readonly int _n;
    private readonly ulong[] _studentKey;
    private readonly int[] _studentRank;       // ordinal rank of the student's key text (tie break)
    private readonly int[] _studentOwner;      // watch index

    // Per-run working state.
    private readonly int[] _left;              // [sim section] -> open seats left
    private readonly int[][] _heldLeft;        // [watch][candidate] -> held seats left
    private readonly bool[][] _avoided;        // [watch][candidate] -> full, or in no open full slate (set aside)
    private readonly ulong[][] _open;          // [watch] the candidates not avoided, as bits
    private readonly int[] _anyHeld;           // [watch] how many groups the current student holds
    private readonly bool[] _dead;
    private readonly bool[] _hasCached;
    private readonly int[][] _cached;          // [watch] a witness for nothing held
    private readonly int[][] _witness;         // [watch] the current student's witness
    private readonly int[][] _held;            // [watch] the current student's held candidate per group, or -1
    private readonly int[][] _courseOrder;     // [watch] scratch
    private readonly ulong[][] _courseDraw;    // [watch] scratch
    private readonly ulong[] _arrival;
    private readonly ulong[] _arrivalSorted;
    private readonly int[] _order;
    private readonly int[] _openBuf;
    private readonly ulong[] _drawOfCandidate;
    private SlateSearch? _sorting;
    private readonly Comparison<int> _byDraw;

    /// <summary>
    /// Called when a watch's student is the first of a run to find no full slate, with the simulation (which can then be
    /// asked <see cref="IsOpenTo"/>), the watch index and the run. Every later student of the watch in that run is left out
    /// too. Null for none.
    /// </summary>
    public Action<SignupSimulation, int, int>? OnStuck { get; init; }

    /// <summary>Called for each watch student who is placed, with the watch index, the run, and the candidate index held in each group (the array is used again: copy it to keep it). Null for none.</summary>
    public Action<int, int, int[]>? OnPlaced { get; init; }

    /// <summary>Called at the end of each run with the seats left in each section (<see cref="int.MaxValue"/> for no limit). For tests; null for none.</summary>
    public Action<int, int[]>? OnRunEnd { get; init; }

    /// <summary>
    /// Builds the simulation.
    /// </summary>
    /// <param name="sectionCount">How many sections the indexes in the other arguments range over.</param>
    /// <param name="seats">Each section's open seats (its whole seats when it has no reserve); <see cref="int.MaxValue"/> for no limit.</param>
    /// <param name="watches">The watches, in canonical order.</param>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    public SignupSimulation(int sectionCount, int[] seats, IReadOnlyList<SimWatch> watches)
    {
        ArgumentNullException.ThrowIfNull(seats);
        ArgumentNullException.ThrowIfNull(watches);
        _watches = watches.ToArray();
        _seats0 = seats;
        int w = _watches.Length;
        _byDraw = CompareByDraw;

        _courseGroups = new int[w][][];
        _courseKey = new ulong[w][];
        _courseId = new string[w][];
        _candKey = new ulong[w][];
        _avoided0 = new bool[w][];
        _held0 = new int[w][];
        _maximum = new bool[w][];
        _heldLeft = new int[w][];
        _avoided = new bool[w][];
        _bits = new SlateBits[w];
        _scratch = new SlateBits.Scratch[w];
        _open0 = new ulong[w][];
        _open = new ulong[w][];
        _anyHeld = new int[w];
        _dead = new bool[w];
        _hasCached = new bool[w];
        _cached = new int[w][];
        _witness = new int[w][];
        _held = new int[w][];
        _courseOrder = new int[w][];
        _courseDraw = new ulong[w][];
        var holders = new List<int>?[sectionCount];
        int maxCandidates = 0;
        for (int i = 0; i < w; i++)
        {
            BuildWatch(i);
            var search = _watches[i].Search;
            maxCandidates = Math.Max(maxCandidates, search.CandidateCount);
            for (int c = 0; c < search.CandidateCount; c++)
            {
                int sim = _watches[i].SimIndexOfCandidate[c];
                (holders[sim] ??= []).Add(i);
                holders[sim]!.Add(c);
            }
        }
        _holders = holders.Select(l => l?.ToArray() ?? []).ToArray();
        _openBuf = new int[maxCandidates];
        _drawOfCandidate = new ulong[maxCandidates];

        int total = _watches.Sum(x => x.Students);
        _n = total;
        _studentKey = new ulong[total];
        _studentRank = new int[total];
        _studentOwner = new int[total];
        var texts = new string[total];
        int at = 0;
        for (int i = 0; i < w; i++)
            for (int s = 0; s < _watches[i].Students; s++, at++) { texts[at] = _watches[i].WatchId + "#" + s; _studentOwner[at] = i; }
        var rank = Enumerable.Range(0, total).OrderBy(i => texts[i], StringComparer.Ordinal).ToArray();
        for (int r = 0; r < total; r++) _studentRank[rank[r]] = r;
        for (int i = 0; i < total; i++) _studentKey[i] = StableRandom.Key(texts[i]);

        _left = new int[sectionCount];
        _arrival = new ulong[total];
        _arrivalSorted = new ulong[total];
        _order = new int[total];
    }

    /// <summary>Works out a watch's courses (with their groups in group order), keys and its starting avoided flags.</summary>
    private void BuildWatch(int i)
    {
        var search = _watches[i].Search;
        var courses = new List<string>();
        var groupsOfCourse = new List<List<int>>();
        for (int g = 0; g < search.GroupCount; g++)
        {
            string course = search.Groups[g].CourseId;
            int at = courses.IndexOf(course);
            if (at < 0) { courses.Add(course); groupsOfCourse.Add([]); at = courses.Count - 1; }
            groupsOfCourse[at].Add(g);
        }
        _courseId[i] = courses.ToArray();
        _courseKey[i] = courses.Select(StableRandom.Key).ToArray();
        _courseGroups[i] = groupsOfCourse.Select(l => l.ToArray()).ToArray();
        _courseOrder[i] = new int[courses.Count];
        _courseDraw[i] = new ulong[courses.Count];

        int n = search.CandidateCount;
        _candKey[i] = new ulong[n];
        _avoided0[i] = new bool[n];
        _avoided[i] = new bool[n];
        _held0[i] = _watches[i].HeldOfCandidate ?? new int[n];
        _maximum[i] = _watches[i].MaximumOfCandidate ?? new bool[n];
        _heldLeft[i] = new int[n];
        for (int c = 0; c < n; c++)
        {
            _candKey[i][c] = StableRandom.Key(search.SectionAt(c).Id);
            _avoided0[i][c] = _held0[i][c] <= 0 && (_maximum[i][c] || _seats0[_watches[i].SimIndexOfCandidate[c]] <= 0);
        }
        _bits[i] = search.Bits;
        _scratch[i] = _bits[i].NewScratch();
        _open0[i] = new ulong[_bits[i].Words];
        for (int c = 0; c < n; c++)
            if (!_avoided0[i][c]) _open0[i][c >> 6] |= 1UL << (c & 63);
        _open[i] = new ulong[_bits[i].Words];
        _cached[i] = new int[search.GroupCount];
        _witness[i] = new int[search.GroupCount];
        _held[i] = new int[search.GroupCount];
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

    /// <summary>How many cores the runs are split over: every core (Greg, 2026-12-21, to get a feel for it); one in the browser.</summary>
    internal static int Cores => OperatingSystem.IsBrowser() ? 1 : Math.Max(1, Environment.ProcessorCount);

    /// <summary>How many watches the simulation counts (the length of a result's outer array).</summary>
    internal int WatchCount => _watches.Length;

    /// <summary>
    /// Runs the signup orders numbered <paramref name="from"/> to <paramref name="to"/> (exclusive) split over the
    /// given simulations, one thread each, runs dealt out in turn. A run's draws come from its run number alone, so each
    /// column is exactly what <see cref="Run(int)"/> would write there. Used by <see cref="SignupRuns"/> to extend a
    /// signup a batch at a time.
    /// </summary>
    /// <param name="sims">Simulations built by the same factory (each serves one thread); at least one.</param>
    /// <param name="from">The first run number.</param>
    /// <param name="to">One past the last run number.</param>
    /// <param name="result">For each watch, the left-out counts by run number; columns <paramref name="from"/> to <paramref name="to"/> are written (they must start at 0).</param>
    /// <exception cref="ArgumentNullException"><paramref name="sims"/> or <paramref name="result"/> is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="sims"/> is empty.</exception>
    internal static void RunRange(IReadOnlyList<SignupSimulation> sims, int from, int to, int[][] result)
    {
        ArgumentNullException.ThrowIfNull(sims);
        ArgumentNullException.ThrowIfNull(result);
        if (sims.Count == 0) throw new ArgumentException("At least one simulation is needed.", nameof(sims));
        int threads = Math.Min(sims.Count, Math.Max(1, to - from));
        if (threads <= 1)
        {
            for (int r = from; r < to; r++) sims[0].RunOnce(r, result);
            return;
        }
        Parallel.For(0, threads, new ParallelOptions { MaxDegreeOfParallelism = threads }, c =>
        {
            for (int r = from + c; r < to; r += threads) sims[c].RunOnce(r, result);
        });
    }

    /// <summary>One signup order: arrival keys from the run number, then every student in arrival order.</summary>
    private void RunOnce(int run, int[][] result)
    {
        Array.Copy(_seats0, _left, _left.Length);
        for (int i = 0; i < _watches.Length; i++)
        {
            Array.Copy(_avoided0[i], _avoided[i], _avoided0[i].Length);
            Array.Copy(_held0[i], _heldLeft[i], _held0[i].Length);
            Array.Copy(_open0[i], _open[i], _open0[i].Length);
            _dead[i] = false;
            _hasCached[i] = false;
        }
        for (int s = 0; s < _n; s++)
        {
            _arrival[s] = StableRandom.Mix(StableRandom.Mix(_studentKey[s], (ulong)run), OrderPurpose);
            _arrivalSorted[s] = _arrival[s];
            _order[s] = s;
        }
        // Sorted on the plain keys (far faster than a comparison function); students with equal keys, which almost
        // never happens, are then put in the order of their names' rank, as before.
        Array.Sort(_arrivalSorted, _order);
        for (int a = 0; a < _n; )
        {
            int b = a + 1;
            while (b < _n && _arrivalSorted[b] == _arrivalSorted[a]) b++;
            if (b - a > 1) Array.Sort(_order, a, b - a, Comparer<int>.Create((x, y) => _studentRank[x].CompareTo(_studentRank[y])));
            a = b;
        }

        foreach (int s in _order)
        {
            int owner = _studentOwner[s];
            if (!PlaceWatchStudent(owner, run, _studentKey[s])) result[owner][run]++;
        }
        OnRunEnd?.Invoke(run, _left);
    }

    /// <summary>
    /// A watch's student builds their slate and takes a seat in each section of it.
    /// </summary>
    /// <param name="watch">The watch index.</param>
    /// <param name="run">The run number.</param>
    /// <param name="studentKey">The student's key.</param>
    /// <returns><c>true</c> when the student was placed; <c>false</c> when no full slate with seats left exists.</returns>
    private bool PlaceWatchStudent(int watch, int run, ulong studentKey)
    {
        if (_dead[watch]) return false;
        var avoided = _avoided[watch];
        var held = _held[watch];
        var witness = _witness[watch];

        // The witness: a full slate with nothing held that avoids full sections. The last one found still counts
        // while none of its sections has filled.
        if (!(_hasCached[watch] && StillOpen(_cached[watch], avoided)))
        {
            Array.Fill(held, -1);
            if (!_bits[watch].TryFind(_open[watch], held, _cached[watch], _scratch[watch]))
            {
                _dead[watch] = true;
                OnStuck?.Invoke(this, watch, run);
                return false;
            }
            _hasCached[watch] = true;
        }
        Array.Copy(_cached[watch], witness, witness.Length);
        Array.Fill(held, -1);
        _anyHeld[watch] = 0;

        ulong runKey = StableRandom.Mix(studentKey, (ulong)run);
        ulong courseKey = StableRandom.Mix(runKey, CoursePurpose);
        ulong pickKey = StableRandom.Mix(runKey, PickPurpose);

        // Courses in the student's own random order (insertion sort: a watch has few courses).
        var courses = _courseOrder[watch];
        var courseDraw = _courseDraw[watch];
        for (int k = 0; k < courses.Length; k++)
        {
            ulong d = StableRandom.Mix(courseKey, _courseKey[watch][k]);
            int j = k;
            while (j > 0 && Before(d, k, courseDraw[j - 1], courses[j - 1], watch))
            {
                courses[j] = courses[j - 1]; courseDraw[j] = courseDraw[j - 1]; j--;
            }
            courses[j] = k; courseDraw[j] = d;
        }

        foreach (int course in courses)
            foreach (int g in _courseGroups[watch][course])
            {
                held[g] = PickForGroup(watch, g, pickKey, held, witness);
                _anyHeld[watch]++;
            }

        OnPlaced?.Invoke(watch, run, held);
        foreach (int c in held) Take(watch, c);
        return true;
    }

    /// <summary>Whether course <paramref name="a"/> with draw <paramref name="drawA"/> comes before course <paramref name="b"/> with draw <paramref name="drawB"/> (ties by ordinal course id).</summary>
    private bool Before(ulong drawA, int a, ulong drawB, int b, int watch) =>
        drawA != drawB ? drawA < drawB : string.CompareOrdinal(_courseId[watch][a], _courseId[watch][b]) < 0;

    /// <summary>
    /// Picks the student's section in one group: the open candidates in the student's random order, the first that can
    /// still complete a full slate with what the student holds. The witness is updated when a search was needed.
    /// </summary>
    /// <param name="watch">The watch index.</param>
    /// <param name="group">The group index.</param>
    /// <param name="pickKey">The student's key for this run and the pick purpose.</param>
    /// <param name="held">The candidates held so far, per group (-1 for none); the group's own entry is -1 on entry and is left as -1 here.</param>
    /// <param name="witness">A full slate that holds every held candidate; replaced when a search finds another.</param>
    /// <returns>The candidate index picked (always found: the witness holds one).</returns>
    private int PickForGroup(int watch, int group, ulong pickKey, int[] held, int[] witness)
    {
        var search = _watches[watch].Search;
        var avoided = _avoided[watch];
        var members = search.MembersOf(group);
        int n = 0;
        foreach (int c in members)
        {
            if (avoided[c]) continue;
            _drawOfCandidate[c] = StableRandom.Mix(pickKey, _candKey[watch][c]);
            _openBuf[n++] = c;
        }
        _sorting = search;
        new Span<int>(_openBuf, 0, n).Sort(_byDraw);

        for (int k = 0; k < n; k++)
        {
            int c = _openBuf[k];
            if (witness[group] == c) return c;
            // The witness with c in this group's place is itself a full slate (it holds every pick so far): no search.
            if (search.FitsInSlate(c, group, witness)) { witness[group] = c; return c; }
            held[group] = c;
            bool found = _bits[watch].TryFind(_open[watch], held, witness, _scratch[watch]);
            held[group] = -1;
            if (found) return c;
            // Holding nothing else, c is in no open full slate, and never will be this run (sections only fill): set it
            // aside so no later student of the run searches for it. Its result for them would be the same "no".
            if (_anyHeld[watch] == 0) SetAside(watch, c);
        }
        // Unreachable: the witness holds an open candidate of this group.
        return witness[group];
    }

    /// <summary>Orders candidates by their draw, then by ordinal section id.</summary>
    private int CompareByDraw(int a, int b)
    {
        int c = _drawOfCandidate[a].CompareTo(_drawOfCandidate[b]);
        return c != 0 ? c : string.CompareOrdinal(_sorting!.SectionAt(a).Id, _sorting.SectionAt(b).Id);
    }

    /// <summary>Whether none of a slate's candidates is avoided.</summary>
    private static bool StillOpen(int[] slate, bool[] avoided)
    {
        foreach (int c in slate) if (avoided[c]) return false;
        return true;
    }

    /// <summary>
    /// Whether a watch's student taking a seat of a section now would take one held for the watch (there are some left)
    /// rather than an open one. Asked from <see cref="OnPlaced"/>, before the student's seats are taken.
    /// </summary>
    /// <param name="watch">The watch index.</param>
    /// <param name="candidate">The candidate index of the watch's search.</param>
    /// <returns><c>true</c> when a held seat is left.</returns>
    internal bool HasHeldLeft(int watch, int candidate) => _heldLeft[watch][candidate] > 0;

    /// <summary>Whether a section still has a seat a watch's student may take, at this point of the run.</summary>
    /// <param name="watch">The watch index.</param>
    /// <param name="candidate">The candidate index of the watch's search.</param>
    /// <returns><c>true</c> when it does.</returns>
    internal bool IsOpenTo(int watch, int candidate) =>
        _heldLeft[watch][candidate] > 0
        || (!_maximum[watch][candidate] && _left[_watches[watch].SimIndexOfCandidate[candidate]] > 0);

    /// <summary>
    /// A watch's student takes one seat of a section: one held for the watch while any is left, else an open one. When
    /// it was the watch's last held seat and it may take no open one, the section is set aside for that watch; when it
    /// was the last open seat, for every watch that holds the section and has no held seat left there.
    /// </summary>
    /// <param name="watch">The student's watch.</param>
    /// <param name="candidate">The candidate index of the watch's search.</param>
    private void Take(int watch, int candidate)
    {
        int section = _watches[watch].SimIndexOfCandidate[candidate];
        if (_heldLeft[watch][candidate] > 0)
        {
            if (--_heldLeft[watch][candidate] == 0 && (_maximum[watch][candidate] || _left[section] <= 0)) SetAside(watch, candidate);
            return;
        }
        if (_left[section] == int.MaxValue) return;
        if (--_left[section] > 0) return;
        var pairs = _holders[section];
        for (int p = 0; p < pairs.Length; p += 2)
            if (_heldLeft[pairs[p]][pairs[p + 1]] <= 0) SetAside(pairs[p], pairs[p + 1]);
    }

    /// <summary>Takes a candidate out of a watch's searches for the rest of the run (it is full, or in no open full slate).</summary>
    /// <param name="watch">The watch.</param>
    /// <param name="candidate">The candidate index of the watch's search.</param>
    private void SetAside(int watch, int candidate)
    {
        _avoided[watch][candidate] = true;
        _open[watch][candidate >> 6] &= ~(1UL << (candidate & 63));
    }
}
