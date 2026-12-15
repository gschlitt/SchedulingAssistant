using TermPoint.Models;

namespace TermPoint.Services.Access.Guidance;

/// <summary>
/// The typical signup: for each watch whose "Students choose their own sections" box is ticked, how many students
/// random signup orders leave without a full slate. The same random signups are used before and after a move
/// (<see cref="StableRandom"/>), so an unchanged timetable gives exactly the same number. A bad year sits beside the
/// typical one: the count that 1 signup in 20 is worse than. The worst possible order is never built.
///
/// <para><b>With seats</b> (the watch is counted by the <see cref="SeatModel"/>): the signup is in students. Every
/// counted watch of a seat group (ticked or not: where the department would place the unticked ones' students is not
/// known, so they sign up the same way) and the outside students of every course part the group touches arrive in
/// random order. A watch's student takes a random full slate that still has a seat in every section. Outside students
/// must be in here, unlike in the seat programs: they arrive in random order and can take seats a watch's students
/// needed. A group with no ticked watch is not simulated; a watch's figure depends on its own group alone, so a move
/// in another group never changes it.</para>
///
/// <para><b>Even shares</b> (no size, or a size but no section has a cap): the watch alone, a made-up cohort with
/// every usable section holding an even share of it (see <see cref="EvenCohort"/>), reported as counts out of that
/// cohort so they can be read as a share.</para>
///
/// <para>No solver is used, so the browser build runs this too.</para>
/// </summary>
public static class TypicalSignup
{
    /// <summary>How many random signup orders are run.</summary>
    internal const int Runs = 500;

    /// <summary>
    /// The most full slates a watch may have to be signed up. The signup picks one of a watch's slates at random, so it
    /// still lists them all (the seat check no longer does); a watch with more has no signup figure
    /// (<see cref="SignupStatus.TooManyWeeks"/>).
    /// </summary>
    internal const int MaxSlates = 20000;

    /// <summary>The smallest even-share cohort.</summary>
    private const int MinCohort = 100;

    /// <summary>The cohort used when the parts' least common multiple is over this.</summary>
    private const int MaxCohort = 2000;

    /// <summary>
    /// Runs the typical signup for every ticked watch.
    /// </summary>
    /// <param name="inputs">The timetable, with its seat rules.</param>
    /// <param name="watches">Every watch, in any order; only those with "Students choose their own sections" ticked get a record.</param>
    /// <returns>One record per ticked watch, ordered by watch id (ordinal).</returns>
    /// <exception cref="ArgumentNullException"><paramref name="inputs"/> or <paramref name="watches"/> is null.</exception>
    public static IReadOnlyList<SignupRisk> Run(AccessInputs inputs, IReadOnlyList<AccessWatch> watches) =>
        Run(inputs, watches, null, Runs);

    /// <summary>
    /// Runs the typical signup with a given seat model and number of runs (for tests and for callers that already built the model).
    /// </summary>
    /// <param name="inputs">The timetable, with its seat rules.</param>
    /// <param name="watches">Every watch, in any order.</param>
    /// <param name="model">The seat model of the same inputs and watches; built here when null.</param>
    /// <param name="runs">How many random signup orders to run.</param>
    /// <param name="memo">Work shared between states of one press (see <see cref="SeatMemo"/>); null computes everything.</param>
    /// <param name="maxSlates">The most full slates a watch may have to be signed up (a parameter so a test can lower it).</param>
    /// <returns>One record per ticked watch, ordered by watch id (ordinal).</returns>
    /// <exception cref="ArgumentNullException"><paramref name="inputs"/> or <paramref name="watches"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="runs"/> is below 1.</exception>
    internal static IReadOnlyList<SignupRisk> Run(AccessInputs inputs, IReadOnlyList<AccessWatch> watches, SeatModel? model, int runs,
        SeatMemo? memo = null, int maxSlates = MaxSlates)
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
            records[watch.TagId] = sized.TryGetValue(watch.TagId, out var seat) && seat.Status != SeatStatus.NoCaps
                ? Skipped(watch.TagId, seat.Status)
                : EvenShares(inputs, watch, runs, memo, maxSlates);
        }
        foreach (var group in model.Groups.Where(g => groupsToRun.Contains(g.Id)))
            RunGroup(model, group, ticked, runs, records, memo, maxSlates);
        return records.Values.OrderBy(r => r.WatchId, StringComparer.Ordinal).ToList();
    }

    /// <summary>
    /// Whether a move made a watch's typical signup clearly worse: with seats one more student left out; otherwise (or
    /// when the two records are in different units) one more in a hundred of the cohort. Without a figure on both sides
    /// the answer is no.
    /// </summary>
    /// <param name="before">The record before the move.</param>
    /// <param name="after">The record after the move.</param>
    /// <returns><c>true</c> when <paramref name="after"/> is worse than <paramref name="before"/> by the threshold.</returns>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    public static bool IsWorse(SignupRisk before, SignupRisk after)
    {
        ArgumentNullException.ThrowIfNull(before);
        ArgumentNullException.ThrowIfNull(after);
        if (before.Status != SignupStatus.Run || after.Status != SignupStatus.Run) return false;
        const double tolerance = 1e-9;
        if (before.Basis == SignupBasis.Seats && after.Basis == SignupBasis.Seats)
            return after.Mean >= before.Mean + 1 - tolerance;
        if (before.Cohort <= 0 || after.Cohort <= 0) return false;
        return after.Mean / after.Cohort >= before.Mean / before.Cohort + 0.01 - tolerance;
    }

    /// <summary>
    /// The even-share cohort for parts with the given numbers of usable sections: the smallest multiple of their least
    /// common multiple that is at least 100, or 2000 when that multiple would be over 2000 (the lcm itself is then
    /// over 2000, or a multiple of it is).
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
            if (lcm > MaxCohort) return MaxCohort;
        }
        long cohort = lcm * ((MinCohort + lcm - 1) / lcm);
        return (int)Math.Min(cohort, MaxCohort);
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

    /// <summary>The count that 1 run in 20 is worse than, and the mean, from the runs' left-out counts.</summary>
    private static (double Mean, int BadYear) Summarise(int[] leftOut)
    {
        var sorted = (int[])leftOut.Clone();
        Array.Sort(sorted);
        int index = (int)Math.Ceiling(0.95 * sorted.Length) - 1;
        double sum = 0;
        foreach (int c in sorted) sum += c;
        return (sum / sorted.Length, sorted[Math.Clamp(index, 0, sorted.Length - 1)]);
    }

    /// <summary>
    /// Simulates one seat group (every counted watch and the outside students of its parts) and records its ticked
    /// watches. Each member's slates are listed here, and only when the memo has no answer yet (the memo key says which
    /// slates there are). When any member has more than <paramref name="maxSlates"/>, nobody in the group can be
    /// signed up, so every ticked member gets <see cref="SignupStatus.TooManyWeeks"/>.
    /// </summary>
    private static void RunGroup(SeatModel model, SeatModelGroup group, IReadOnlyList<AccessWatch> ticked, int runs,
        Dictionary<string, SignupRisk> records, SeatMemo? memo, int maxSlates)
    {
        var members = group.WatchIds.Select(id => model.Counted.First(w => w.WatchId == id)).ToList();
        var parts = members.SelectMany(m => m.Parts.Select(p => p.Part)).Distinct()
            .Select(p => model.PartOf(p)!).OrderBy(p => p.Part.CourseId, StringComparer.Ordinal)
            .ThenBy(p => p.Part.ComponentTypeId, StringComparer.Ordinal).ToList();

        // Null when a member has too many slates.
        int[][]? Simulate()
        {
            var index = new Dictionary<string, int>(StringComparer.Ordinal);
            int Index(string id) { if (!index.TryGetValue(id, out int i)) index[id] = i = index.Count; return i; }
            var simWatches = new List<SimWatch>();
            foreach (var m in members)
            {
                var slates = m.Search.Search.List(maxSlates + 1);
                if (slates.Count > maxSlates) return null;
                simWatches.Add(new SimWatch(m.WatchId, m.Students, slates.Select(s => s.Select(x => Index(x.Id)).ToArray()).ToArray()));
            }
            var outside = parts.Where(p => p.Outside > 0).Select(p => new SimOutside(
                p.Part.CourseId + "/" + p.Part.ComponentTypeId, p.Outside, p.SectionIds.Select(Index).ToArray())).ToList();

            var seats = new int[index.Count];
            foreach (var (id, i) in index) seats[i] = model.SeatsOf(id) ?? int.MaxValue;
            return new SignupSimulation(index.Count, seats, simWatches, outside).Run(runs);
        }

        var left = memo is null
            ? Simulate()
            : memo.GroupSignup(SeatKeys.GroupSignup(model, SeatKeys.Together(members.Select(model.AloneKey)), parts, runs), Simulate);
        for (int i = 0; i < members.Count; i++)
        {
            if (!ticked.Any(t => t.TagId == members[i].WatchId)) continue;
            if (left is null)
            {
                records[members[i].WatchId] = new SignupRisk(members[i].WatchId, SignupStatus.TooManyWeeks, SignupBasis.None, 0, 0, 0);
                continue;
            }
            var (mean, bad) = Summarise(left[i]);
            records[members[i].WatchId] = new SignupRisk(members[i].WatchId, SignupStatus.Run, SignupBasis.Seats, members[i].Students, mean, bad);
        }
    }

    /// <summary>The even-share signup of one watch alone.</summary>
    private static SignupRisk EvenShares(AccessInputs inputs, AccessWatch watch, int runs, SeatMemo? memo, int maxSlates)
    {
        var search = WatchSearch.Of(inputs, watch);
        if (search.Status != WatchStatus.Checked) return Skipped(watch.TagId, SeatStatus.NotChecked);
        if (!search.Search.Exists()) return Skipped(watch.TagId, SeatStatus.NoFullSlate);
        var slates = search.Search.List(maxSlates + 1);
        if (slates.Count > maxSlates) return new SignupRisk(watch.TagId, SignupStatus.TooManyWeeks, SignupBasis.None, 0, 0, 0);

        if (memo is not null)
            return memo.EvenShares(
                SeatKeys.EvenShares(watch.TagId, slates.Select(s => s.Select(x => x.Id)), runs),
                () => EvenSharesRun(search, watch, slates, runs));
        return EvenSharesRun(search, watch, slates, runs);
    }

    /// <summary>Simulates the even-share signup of one watch from its search and listed slates.</summary>
    private static SignupRisk EvenSharesRun(WatchSearch search, AccessWatch watch, IReadOnlyList<IReadOnlyList<Section>> slates, int runs)
    {
        var used = slates.SelectMany(s => s).Select(s => s.Id).ToHashSet(StringComparer.Ordinal);
        var usablePerGroup = search.Groups
            .Select(g => g.Candidates.Select(s => s.Id).Where(used.Contains).Distinct().Order(StringComparer.Ordinal).ToList())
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
        var sim = new SimWatch(watch.TagId, cohort, slates.Select(s => s.Select(x => index[x.Id]).ToArray()).ToArray());
        var left = new SignupSimulation(index.Count, seatList.ToArray(), [sim], []).Run(runs);
        var (mean, bad) = Summarise(left[0]);
        return new SignupRisk(watch.TagId, SignupStatus.Run, SignupBasis.EvenShares, cohort, mean, bad);
    }
}
