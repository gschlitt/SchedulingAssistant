using TermPoint.Models;

namespace TermPoint.Services.Access.Guidance;

/// <summary>
/// The typical signup: for each watch whose "Students choose their own sections" box is ticked, how many students
/// random signup orders leave without a full slate. The same random signups are used before and after a move
/// (<see cref="StableRandom"/>), so an unchanged timetable gives exactly the same number. A bad year sits beside the
/// typical one: the count that 1 signup in 20 is worse than. The worst possible order is never built.
///
/// <para><b>Early stop</b> (Greg's chosen route to registration checks a route can afford, 2026-12-21): a signup is
/// made with a first look of <see cref="RegistrationTuning.FirstRuns"/> runs, and a comparison of two signups (<see cref="Compare"/>)
/// works out more, <see cref="RegistrationTuning.MoreRuns"/> at a time, only until it is clear which side of the harm line the difference
/// falls (at most <see cref="RegistrationTuning.MostRuns"/>). The two timetables' runs are paired (run i of each uses the same students'
/// draws), so their difference is far steadier than either figure: most comparisons stop at the first look. The
/// 2026-12-18 and 12-19 probes found this early stop never disagreed with 500 runs on a cutoff.</para>
///
/// <para><b>With seats</b> (the watch is counted by the <see cref="SeatModel"/>): the signup is in students. Every
/// counted watch of a seat group (ticked or not: where the department would place the unticked ones' students is not
/// known, so they sign up the same way) arrive in random order. A watch's student builds their own slate: they go through their courses in random order and, for each
/// part of a course, take a random section that still has a seat and can still complete a full slate with what they
/// already hold (see <see cref="SignupSimulation"/>); a student for whom no full slate with seats left exists is left
/// out. With undirected registration that is all we can assume, and it needs no list of slates, so a watch of any size
/// can be signed up. The odds differ from the old model (one uniformly random whole slate per student): a section that
/// fits with many others is no longer favoured. Students in no
/// watch of the group are left out (Greg, 2026-12-18 and 2026-12-28): they generally enrol after the watches' students,
/// so nobody competes with them for a seat. A group with no ticked watch is not simulated; a watch's figure depends on its own group alone, so a move
/// in another group never changes it.</para>
///
/// <para><b>Even shares</b> (no section has a cap, size or not; caps without a size give no figure, see
/// <see cref="RegistrationRiskFinder.NeedsGoal"/>): the watch alone, a made-up cohort with
/// every usable section (one that is in some full slate) holding an even share of it (see <see cref="EvenCohort"/>),
/// reported as counts out of that cohort so they can be read as a share. Its students sign up the same way.</para>
///
/// <para>No solver is used, so the browser build runs this too. The thresholds are in <see cref="RegistrationTuning"/>.</para>
/// </summary>
public static class TypicalSignup
{
    /// <summary>
    /// Runs the typical signup for every ticked watch.
    /// </summary>
    /// <param name="inputs">The timetable, with its seat rules.</param>
    /// <param name="watches">Every watch, in any order; only those with "Students choose their own sections" ticked get a record.</param>
    /// <returns>One record per ticked watch, ordered by watch id (ordinal).</returns>
    /// <exception cref="ArgumentNullException"><paramref name="inputs"/> or <paramref name="watches"/> is null.</exception>
    public static IReadOnlyList<SignupRisk> Run(AccessInputs inputs, IReadOnlyList<AccessWatch> watches) =>
        Run(inputs, watches, null, RegistrationTuning.MostRuns);

    /// <summary>
    /// Runs the typical signup with a given seat model and number of runs (for tests and for callers that already built the model).
    /// </summary>
    /// <param name="inputs">The timetable, with its seat rules.</param>
    /// <param name="watches">Every watch, in any order.</param>
    /// <param name="model">The seat model of the same inputs and watches; built here when null.</param>
    /// <param name="runs">The most random signup orders a comparison may work out; the first look runs <see cref="RegistrationTuning.FirstRuns"/> of them (all when fewer).</param>
    /// <param name="memo">Work shared between states of one press (see <see cref="SeatMemo"/>); null computes everything.</param>
    /// <returns>One record per ticked watch, ordered by watch id (ordinal).</returns>
    /// <exception cref="ArgumentNullException"><paramref name="inputs"/> or <paramref name="watches"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="runs"/> is below 1.</exception>
    internal static IReadOnlyList<SignupRisk> Run(AccessInputs inputs, IReadOnlyList<AccessWatch> watches, SeatModel? model, int runs,
        SeatMemo? memo = null)
    {
        ArgumentNullException.ThrowIfNull(inputs);
        ArgumentNullException.ThrowIfNull(watches);
        ArgumentOutOfRangeException.ThrowIfLessThan(runs, 1);
        model ??= SeatModel.Build(inputs, watches);

        var ticked = watches.Where(w => w.StudentsChoose).OrderBy(w => w.TagId, StringComparer.Ordinal).ToList();
        var sized = model.Sized.ToDictionary(w => w.WatchId);
        var records = new Dictionary<string, SignupRisk>(StringComparer.Ordinal);
        var groupsToRun = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var watch in ticked)
        {
            if (model.GroupOf(watch.TagId) is { } groupId) { groupsToRun.Add(groupId); continue; }
            if (RegistrationRiskFinder.NeedsGoal(inputs, watch))
            {
                records[watch.TagId] = new SignupRisk(watch.TagId, SignupStatus.NeedsGoal, SignupBasis.None, 0, 0, 0);
                continue;
            }
            records[watch.TagId] = sized.TryGetValue(watch.TagId, out var seat) && seat.Status != SeatStatus.NoCaps
                ? Skipped(watch.TagId, seat.Status)
                : EvenShares(inputs, watch, runs, memo);
        }
        foreach (var group in model.Groups.Where(g => groupsToRun.Contains(g.Id)))
            RunGroup(model, group, ticked, runs, records, memo);
        return records.Values.OrderBy(r => r.WatchId, StringComparer.Ordinal).ToList();
    }

    /// <summary>
    /// Whether a move made a watch's typical signup clearly worse: with seats one more student left out on average;
    /// otherwise (or when the two records are in different units) one more in a hundred of the cohort. Without a figure
    /// on both sides the answer is no. See <see cref="Compare"/> for how many runs it rests on.
    /// </summary>
    /// <param name="before">The record before the move.</param>
    /// <param name="after">The record after the move.</param>
    /// <returns><c>true</c> when <paramref name="after"/> is worse than <paramref name="before"/> by the threshold.</returns>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    public static bool IsWorse(SignupRisk before, SignupRisk after) => Compare(before, after).Worse;

    /// <summary>
    /// Compares two typical signups of a watch against the harm line (<see cref="IsWorse"/>'s threshold), with the early
    /// stop: from the first look (<see cref="RegistrationTuning.FirstRuns"/> runs), it adds <see cref="RegistrationTuning.MoreRuns"/> runs at a time to both
    /// until the average per-run difference (after less before, run i against run i), give or take
    /// <see cref="RegistrationTuning.StopZ"/> standard errors, lies wholly on one side of the line; at <see cref="RegistrationTuning.MostRuns"/> the average alone
    /// decides (the rule before the early stop). The first <c>n</c> runs never change, so the answer is the same every
    /// time. Records without runs behind them (made by hand) are compared on their figures alone; two records with the
    /// same runs are equal without a run more.
    /// </summary>
    /// <param name="before">The record before the move.</param>
    /// <param name="after">The record after the move.</param>
    /// <param name="cancel">
    /// Stops the comparison between two batches of runs, so a drag that moved on or ended does not keep every core busy.
    /// The runs already done are kept, so nothing is lost when the place is looked at again.
    /// </param>
    /// <returns>Whether it is worse, and the two averages and the number of runs the answer rests on.</returns>
    /// <exception cref="ArgumentNullException">A record is null.</exception>
    /// <exception cref="OperationCanceledException"><paramref name="cancel"/> was cancelled before the answer was known.</exception>
    public static SignupComparison Compare(SignupRisk before, SignupRisk after, CancellationToken cancel = default)
    {
        ArgumentNullException.ThrowIfNull(before);
        ArgumentNullException.ThrowIfNull(after);
        var asIs = new SignupComparison(false, before.Mean, after.Mean, Math.Min(before.Runs, after.Runs));
        if (before.Status != SignupStatus.Run || after.Status != SignupStatus.Run) return asIs;
        const double tolerance = 1e-9;
        bool students = before.Basis == SignupBasis.Seats && after.Basis == SignupBasis.Seats;
        if (!students && (before.Cohort <= 0 || after.Cohort <= 0)) return asIs;
        double line = students ? RegistrationTuning.WorseStudents : RegistrationTuning.WorseShare;
        double perBefore = students ? 1 : before.Cohort, perAfter = students ? 1 : after.Cohort;

        if (before.Source is null || after.Source is null)
            return asIs with { Worse = after.Mean / perAfter >= before.Mean / perBefore + line - tolerance };
        if (ReferenceEquals(before.Source, after.Source) && before.Member == after.Member) return asIs;

        int max = Math.Min(before.Source.Max, after.Source.Max);
        int n = Math.Min(RegistrationTuning.FirstRuns, max);
        while (true)
        {
            cancel.ThrowIfCancellationRequested();
            var b = before.Source.Left(before.Member, n);
            cancel.ThrowIfCancellationRequested();
            var a = after.Source.Left(after.Member, n);
            double sum = 0, sumB = 0, sumA = 0;
            for (int i = 0; i < n; i++) { sum += a[i] / perAfter - b[i] / perBefore; sumB += b[i]; sumA += a[i]; }
            double mean = sum / n;
            double squares = 0;
            for (int i = 0; i < n; i++) { double d = a[i] / perAfter - b[i] / perBefore - mean; squares += d * d; }
            double se = n > 1 ? Math.Sqrt(squares / (n - 1) / n) : 0;
            bool? worse = mean - RegistrationTuning.StopZ * se >= line - tolerance ? true
                : mean + RegistrationTuning.StopZ * se < line - tolerance ? false
                : n >= max ? mean >= line - tolerance
                : null;
            if (worse is { } answer) return new SignupComparison(answer, sumB / n, sumA / n, n);
            n = Math.Min(n + RegistrationTuning.MoreRuns, max);
        }
    }

    /// <summary>
    /// The even-share cohort for parts with the given numbers of usable sections: the smallest multiple of their least
    /// common multiple that is at least 100, or 200 when that multiple would be over 200 (the lcm itself is then
    /// over 200, or a multiple of it is); the remainder of an uneven split goes to the first sections (<see cref="Spread"/>).
    /// </summary>
    /// <param name="usablePerPart">How many usable sections each part has (each at least 1).</param>
    /// <returns>The cohort size.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="usablePerPart"/> is null.</exception>
    internal static int EvenCohort(IReadOnlyList<int> usablePerPart)
    {
        ArgumentNullException.ThrowIfNull(usablePerPart);
        long lcm = 1;
        foreach (int k in usablePerPart)
        {
            if (k < 1) continue;
            lcm = lcm / Gcd(lcm, k) * k;
            if (lcm > RegistrationTuning.MostMadeUp) return RegistrationTuning.MostMadeUp;
        }
        long cohort = lcm * ((RegistrationTuning.FewestMadeUp + lcm - 1) / lcm);
        return (int)Math.Min(cohort, RegistrationTuning.MostMadeUp);
    }

    /// <summary>
    /// How a cohort is spread over a part's usable sections: each gets cohort / k seats, and the remainder goes one
    /// seat each to the first sections (the list's order).
    /// </summary>
    /// <param name="cohort">The cohort.</param>
    /// <param name="sectionCount">The part's usable sections (at least 1).</param>
    /// <returns>The seats of each section, in the list's order.</returns>
    internal static int[] Spread(int cohort, int sectionCount)
    {
        var seats = new int[sectionCount];
        for (int i = 0; i < sectionCount; i++) seats[i] = cohort / sectionCount + (i < cohort % sectionCount ? 1 : 0);
        return seats;
    }

    private static long Gcd(long a, long b) { while (b != 0) (a, b) = (b, a % b); return a; }

    /// <summary>The record for a watch that has no figure.</summary>
    private static SignupRisk Skipped(string watchId, SeatStatus status) => new(watchId, status switch
    {
        SeatStatus.NoFullSlate => SignupStatus.NoFullSlate,
        _ => SignupStatus.NotChecked,
    }, SignupBasis.None, 0, 0, 0);

    /// <summary>
    /// A member's record from its runs: the first look's mean and bad year (<see cref="RegistrationTuning.FirstRuns"/> runs, or all of them
    /// when fewer may be run), with the runs kept behind it for comparisons.
    /// </summary>
    private static SignupRisk FirstLook(string watchId, SignupBasis basis, int cohort, SignupRuns runs, int member)
    {
        var left = runs.Left(member, Math.Min(RegistrationTuning.FirstRuns, runs.Max));
        var (mean, bad) = Summarise(left);
        return new SignupRisk(watchId, SignupStatus.Run, basis, cohort, mean, bad) { Source = runs, Member = member, Runs = left.Length };
    }

    /// <summary>The count that 1 run in 20 is worse than, and the mean, from the runs' left-out counts.</summary>
    private static (double Mean, int BadYear) Summarise(int[] leftOut)
    {
        var sorted = (int[])leftOut.Clone();
        Array.Sort(sorted);
        int index = (int)Math.Ceiling(RegistrationTuning.BadYearShare * sorted.Length) - 1;
        double sum = 0;
        foreach (int c in sorted) sum += c;
        return (sum / sorted.Length, sorted[Math.Clamp(index, 0, sorted.Length - 1)]);
    }

    /// <summary>
    /// The factory of a seat group's simulation: every counted watch of the group. The slates are never listed, so a watch
    /// of any size is signed up.
    /// </summary>
    /// <param name="model">The seat model.</param>
    /// <param name="members">The group's counted watches, in the group's order.</param>
    /// <param name="onStuck">See <see cref="SignupSimulation.OnStuck"/>; null for none.</param>
    /// <param name="onPlaced">See <see cref="SignupSimulation.OnPlaced"/>; null for none.</param>
    /// <returns>Builds the simulation; every call builds the same one, its watches in the order of <paramref name="members"/>.</returns>
    private static Func<SignupSimulation> SimulationOf(SeatModel model, IReadOnlyList<CountedWatch> members,
        Action<SignupSimulation, int, int>? onStuck = null, Action<int, int, int[]>? onPlaced = null)
    {
        var index = new Dictionary<string, int>(StringComparer.Ordinal);
        int Index(string id) { if (!index.TryGetValue(id, out int i)) index[id] = i = index.Count; return i; }
        var simWatches = new List<SimWatch>();
        foreach (var m in members)
        {
            var search = m.Search.Search;
            var simOfCandidate = new int[search.CandidateCount];
            for (int c = 0; c < simOfCandidate.Length; c++) simOfCandidate[c] = Index(search.SectionAt(c).Id);
            // Seats held for the watch by reserves, and whether it may take no open seat (designs/access-guidance/reserves.md).
            var splits = Enumerable.Range(0, search.CandidateCount).Select(c => model.SplitOf(search.SectionAt(c).Id)).ToArray();
            bool anyHeld = splits.Any(x => x is not null && x.HeldFor(m.WatchId) > 0);
            simWatches.Add(new SimWatch(m.WatchId, m.Students, search, simOfCandidate,
                anyHeld ? splits.Select(x => x?.HeldFor(m.WatchId) ?? 0).ToArray() : null,
                anyHeld ? splits.Select(x => x?.IsMaximumFor(m.WatchId) ?? false).ToArray() : null));
        }
        // Each section's open seats: its whole seats less every reserve that counts (all of them without reserves).
        var seats = new int[index.Count];
        foreach (var (id, i) in index) seats[i] = model.SplitOf(id)?.Open ?? model.SeatsOf(id) ?? int.MaxValue;
        return () => new SignupSimulation(index.Count, seats, simWatches) { OnStuck = onStuck, OnPlaced = onPlaced };
    }

    /// <summary>The counted watches of a group, in the group's order.</summary>
    private static List<CountedWatch> MembersOf(SeatModel model, SeatModelGroup group) =>
        group.WatchIds.Select(id => model.Counted.First(w => w.WatchId == id)).ToList();

    /// <summary>
    /// Works out signup orders one by one (the watch's seat group, or its even shares when it is not counted), telling
    /// <paramref name="onStuck"/> where the watch's students get stuck, to find out why (<see cref="RegistrationRiskFinder"/>).
    /// </summary>
    /// <param name="inputs">The timetable.</param>
    /// <param name="watch">The watch; it must be one <see cref="Run(AccessInputs, IReadOnlyList{AccessWatch})"/> gives a figure for.</param>
    /// <param name="model">The seat model.</param>
    /// <param name="runs">How many signup orders: the first ones of those the figure rests on.</param>
    /// <param name="onStuck">Told of the first student of the watch to be left out in a run: the simulation, the watch's index in it, and the run.</param>
    /// <returns>How many of the watch's students each run left out.</returns>
    internal static int[] Watched(AccessInputs inputs, AccessWatch watch, SeatModel model, int runs, Action<SignupSimulation, int, int> onStuck)
    {
        if (model.GroupOf(watch.TagId) is not { } groupId)
            return EvenSimulationOf(WatchSearch.Of(inputs, watch), watch, onStuck).Make().Run(runs)[0];
        var members = MembersOf(model, model.Groups.First(g => g.Id == groupId));
        int at = members.FindIndex(m => m.WatchId == watch.TagId);
        return SimulationOf(model, members, (sim, member, run) => { if (member == at) onStuck(sim, member, run); })().Run(runs)[at];
    }

    /// <summary>
    /// Works out signup orders one by one, as <see cref="Watched"/> does, keeping who took what of the sections the watch could
    /// use (<see cref="RegistrationPrices"/>). With reserves (designs/access-guidance/reserves.md) the seats are the ones the
    /// watch may take (<see cref="SeatSplit.SeatsFor"/>), and another watch's student uses one up only by taking an open
    /// seat the watch could have taken: not a seat held for that other watch, and none where the watch has a Maximum.
    /// </summary>
    /// <param name="inputs">The timetable.</param>
    /// <param name="watch">The watch; it must be one <see cref="Run(AccessInputs, IReadOnlyList{AccessWatch})"/> gives a figure for.</param>
    /// <param name="model">The seat model.</param>
    /// <param name="runs">How many signup orders: the first ones of those the figure rests on.</param>
    /// <returns>The orders as the watch sees them.</returns>
    internal static SignupTrace Trace(AccessInputs inputs, AccessWatch watch, SeatModel model, int runs)
    {
        var choices = Enumerable.Range(0, runs).Select(_ => new List<SignupChoice>()).ToArray();
        if (model.GroupOf(watch.TagId) is not { } groupId)
        {
            var search = WatchSearch.Of(inputs, watch);
            var (cohort, make, even) = EvenSimulationOf(search, watch, null, (_, run, held) => choices[run].Add(new SignupChoice(true, (int[])held.Clone())));
            return TraceOf(search.Search, cohort, even, make().Run(runs)[0]);
        }

        var members = MembersOf(model, model.Groups.First(g => g.Id == groupId));
        int at = members.FindIndex(m => m.WatchId == watch.TagId);
        var own = members[at].Search.Search;
        var indexOf = Enumerable.Range(0, own.CandidateCount).ToDictionary(c => own.SectionAt(c).Id, StringComparer.Ordinal);
        // each member's candidates as the watch's own; -1 for one the watch can't use
        var asOwn = members.Select(m => Enumerable.Range(0, m.Search.Search.CandidateCount)
            .Select(c => indexOf.GetValueOrDefault(m.Search.Search.SectionAt(c).Id, -1)).ToArray()).ToArray();
        var takesOpen = Enumerable.Range(0, own.CandidateCount).Select(c => model.SplitOf(own.SectionAt(c).Id)?.TakesOpen(watch.TagId) ?? true).ToArray();
        SignupSimulation? sim = null;
        var makeGroup = SimulationOf(model, members, null, (member, run, held) =>
        {
            var taken = held.Where(c => asOwn[member][c] >= 0 && (member == at || (takesOpen[asOwn[member][c]] && !sim!.HasHeldLeft(member, c))))
                .Select(c => asOwn[member][c]).ToArray();
            if (taken.Length > 0) choices[run].Add(new SignupChoice(member == at, taken));
        });
        sim = makeGroup();
        var left = sim.Run(runs)[at];
        var seats = Enumerable.Range(0, own.CandidateCount).Select(c => model.SeatsFor(watch.TagId, own.SectionAt(c).Id) ?? int.MaxValue).ToArray();
        return TraceOf(own, members[at].Students, seats, left);

        SignupTrace TraceOf(SlateSearch search, int students, int[] startSeats, int[] leftOut) =>
            new(search, students, startSeats, choices.Select((c, run) => new SignupRun(c, leftOut[run])).ToList());
    }

    /// <summary>
    /// Whether a typical signup leaves at least a given number of students out on average, with the early stop of
    /// <see cref="Compare"/>: more runs are worked out only while it is unclear which side of the line the average falls.
    /// </summary>
    /// <param name="risk">The signup's record.</param>
    /// <param name="line">The number of students.</param>
    /// <returns>Whether the average reaches the line, and the average the answer rests on; false and 0 for a record without runs.</returns>
    internal static (bool Reaches, double Mean) Reaches(SignupRisk risk, double line)
    {
        if (risk.Status != SignupStatus.Run || risk.Source is null) return (false, 0);
        for (int n = Math.Min(RegistrationTuning.FirstRuns, risk.Source.Max); ; n = Math.Min(n + RegistrationTuning.MoreRuns, risk.Source.Max))
        {
            var left = risk.Source.Left(risk.Member, n);
            double mean = left.Average();
            double se = n > 1 ? Math.Sqrt(left.Sum(x => (x - mean) * (x - mean)) / (n - 1) / n) : 0;
            if (n >= risk.Source.Max || mean - RegistrationTuning.StopZ * se >= line || mean + RegistrationTuning.StopZ * se < line) return (mean >= line, mean);
        }
    }

    /// <summary>
    /// Simulates one seat group (every counted watch) and records its ticked watches. The memo key says which slates there
    /// are (candidates, seats and clashes), so a group a move does not touch is not simulated again.
    /// </summary>
    private static void RunGroup(SeatModel model, SeatModelGroup group, IReadOnlyList<AccessWatch> ticked, int runs,
        Dictionary<string, SignupRisk> records, SeatMemo? memo)
    {
        var members = MembersOf(model, group);
        SignupRuns Simulate() => new(members.Count, runs, SimulationOf(model, members));

        var left = memo is null
            ? Simulate()
            : memo.GroupSignup(SeatKeys.GroupSignup(SeatKeys.Together(members.Select(model.AloneKey)), runs), Simulate);
        for (int i = 0; i < members.Count; i++)
        {
            if (!ticked.Any(t => t.TagId == members[i].WatchId)) continue;
            records[members[i].WatchId] = FirstLook(members[i].WatchId, SignupBasis.Seats, members[i].Students, left, i);
        }
    }

    /// <summary>The even-share signup of one watch alone.</summary>
    private static SignupRisk EvenShares(AccessInputs inputs, AccessWatch watch, int runs, SeatMemo? memo)
    {
        var search = WatchSearch.Of(inputs, watch);
        if (search.Status != WatchStatus.Checked) return Skipped(watch.TagId, SeatStatus.NotChecked);
        if (!search.Search.Exists()) return Skipped(watch.TagId, SeatStatus.NoFullSlate);

        return memo is not null
            ? memo.EvenShares(SeatKeys.EvenShares(watch.TagId, search, runs), () => EvenSharesRun(search, watch, runs))
            : EvenSharesRun(search, watch, runs);
    }

    /// <summary>Simulates the even-share signup of one watch from its search.</summary>
    private static SignupRisk EvenSharesRun(WatchSearch search, AccessWatch watch, int runs)
    {
        var (cohort, make, _) = EvenSimulationOf(search, watch);
        return FirstLook(watch.TagId, SignupBasis.EvenShares, cohort, new SignupRuns(1, runs, make), 0);
    }

    /// <summary>The even-share signup of one watch alone: its made-up number of students, and the factory of its simulation.</summary>
    /// <param name="search">The watch's search; it must have a full slate.</param>
    /// <param name="watch">The watch.</param>
    /// <param name="onStuck">See <see cref="SignupSimulation.OnStuck"/>; null for none.</param>
    /// <param name="onPlaced">See <see cref="SignupSimulation.OnPlaced"/>; null for none.</param>
    /// <returns>The cohort, a function that builds the same simulation every time, and each candidate's seats.</returns>
    private static (int Cohort, Func<SignupSimulation> Make, int[] Seats) EvenSimulationOf(WatchSearch search, AccessWatch watch,
        Action<SignupSimulation, int, int>? onStuck = null, Action<int, int, int[]>? onPlaced = null)
    {
        var slateSearch = search.Search;
        var usablePerGroup = search.Groups
            .Select(g => g.Candidates.Where(slateSearch.ExistsWith).Select(s => s.Id).Distinct().Order(StringComparer.Ordinal).ToList())
            .Where(l => l.Count > 0).ToList();
        int cohort = EvenCohort(usablePerGroup.Select(l => l.Count).ToList());

        var index = new Dictionary<string, int>(StringComparer.Ordinal);
        var seatList = new List<int>();
        foreach (var ids in usablePerGroup)
        {
            var spread = Spread(cohort, ids.Count);
            for (int i = 0; i < ids.Count; i++)
                if (index.TryAdd(ids[i], index.Count)) seatList.Add(spread[i]);
        }
        // A candidate that is in no full slate has no seats: nobody can be placed in it (it would not be in a slate anyway).
        var simOfCandidate = new int[slateSearch.CandidateCount];
        for (int c = 0; c < simOfCandidate.Length; c++)
        {
            string id = slateSearch.SectionAt(c).Id;
            if (!index.TryGetValue(id, out int at)) { at = index.Count; index[id] = at; seatList.Add(0); }
            simOfCandidate[c] = at;
        }
        var sim = new SimWatch(watch.TagId, cohort, slateSearch, simOfCandidate);
        var seatArray = seatList.ToArray();
        return (cohort, () => new SignupSimulation(index.Count, seatArray, [sim]) { OnStuck = onStuck, OnPlaced = onPlaced },
            simOfCandidate.Select(i => seatArray[i]).ToArray());
    }
}
