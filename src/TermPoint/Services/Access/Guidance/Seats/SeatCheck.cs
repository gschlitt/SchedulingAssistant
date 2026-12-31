namespace TermPoint.Services.Access.Guidance;

/// <summary>
/// The seat check: for watches with a number of students, how many extra seats would seat everyone. Pure and static
/// apart from the solver call; never throws for a solver that is missing or fails (the watches get
/// <see cref="SeatStatus.NoSolver"/> or <see cref="SeatStatus.SolverFailed"/> instead).
///
/// <para><b>Alone.</b> For a counted watch: a student takes one full slate of the watch; the watch's students are
/// placed so that, with the fewest extra seats added to sections, every section holds its load. The extra seats are
/// the optimum of a linear program solved to fractions of a student (fractions are kept; <see cref="SeatFacts.Whole"/>
/// rounds up). An oracle test against whole students found no case where rounding up was wrong.</para>
///
/// <para><b>Column generation.</b> A watch can have millions of full slates, so the program is never written out in
/// full. It starts with a few slates per watch (<see cref="CountedWatch.StartSlates"/>), is solved, and the solver's
/// row duals give each capped section a price (how much one more student in it costs, between 0 and 1) and each
/// watch a value (the cost per student of its best seating now). Then, per watch, the cheapest full slate at those
/// prices is found (<see cref="SlateSearch.CheapestSlate"/>). A slate cheaper than the watch's value could lower the
/// total, so it is added and the program is solved again. When no watch has such a slate, no slate outside the program
/// can help, and the optimum is the optimum of the full program (standard linear programming theory). The answer is
/// exactly what listing every slate would give, found by looking at a few.</para>
///
/// <para><b>Why outside students are not in the programs.</b> A part's outside students are its caps less the students
/// of every counted watch in it (<see cref="SeatModel"/>), and they may take any section of the part. Whatever seats the
/// watches' students take, the part's seats left over (at least its caps less those students, overage only adding)
/// always hold them, so they can never call for an extra seat. Leaving them out changes no answer (the oracle seats
/// them by brute force and agrees) and keeps the programs small. They still matter to a typical signup, where they
/// arrive in random order, and to exposure notes.</para>
///
/// <para><b>Together.</b> The same program with every watch of a group at once. What the group needs beyond the sum of
/// its watches' alone needs is <see cref="SeatGroup.SharedShort"/>: seats that each watch alone has but they fight
/// over.</para>
///
/// <para><b>Seeds.</b> Every route starts its programs from the slates the programs of its start ended with
/// (<see cref="SeatSeeds"/>), so a state a move away needs a few rounds instead of thirty. The optimum does not depend
/// on the start, only which of several equally good seatings is found, and so which sections a harm names; the seeds are
/// the same for every state of a route so the map and the check find the same one.</para>
///
/// <para>Every model is built in the model's canonical order, so the solver sees the same program for the same
/// timetable whatever order the sections and watches came in.</para>
/// </summary>
public static class SeatCheck
{
    /// <summary>
    /// Runs the seat check.
    /// </summary>
    /// <param name="inputs">The timetable, with its seat rules.</param>
    /// <param name="watches">Every watch, in any order; those with no size are left out.</param>
    /// <returns>The facts; empty when no watch has a size.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="inputs"/> or <paramref name="watches"/> is null.</exception>
    public static SeatFacts Check(AccessInputs inputs, IReadOnlyList<AccessWatch> watches) =>
        Check(SeatModel.Build(inputs, watches), null);

    /// <summary>
    /// Runs the seat check with the programs started from a route's seeds (see <see cref="SeatSeeds"/>): the same
    /// answers as without them, found in fewer rounds, and the same sections named as the route's other states.
    /// </summary>
    /// <param name="inputs">The timetable, with its seat rules.</param>
    /// <param name="watches">Every watch, in any order; those with no size are left out.</param>
    /// <param name="seeds">The route's seeds; null for none.</param>
    /// <returns>The facts; empty when no watch has a size.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="inputs"/> or <paramref name="watches"/> is null.</exception>
    internal static SeatFacts Check(AccessInputs inputs, IReadOnlyList<AccessWatch> watches, SeatSeeds? seeds) =>
        Check(SeatModel.Build(inputs, watches, seeds), null);

    /// <summary>
    /// Runs the seat check over a model that is already built, sharing work through a memo.
    /// </summary>
    /// <param name="model">The seat model of the timetable and watches.</param>
    /// <param name="memo">Work shared between states of one press; null computes everything.</param>
    /// <returns>The facts.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="model"/> is null.</exception>
    internal static SeatFacts Check(SeatModel model, SeatMemo? memo) => Check(model, memo, out _);

    /// <summary>
    /// Runs the seat check over a model that is already built and also hands back the slates its programs ended with,
    /// which become the seeds of a route when this is the state at the route's start. Per watch, in this fixed order:
    /// the columns of its alone program (in program order), then its columns in its group's together program, each
    /// slate once.
    /// </summary>
    /// <param name="model">The seat model of the timetable and watches.</param>
    /// <param name="memo">Work shared between states of one press; null computes everything.</param>
    /// <param name="seeds">The final slates of every counted watch.</param>
    /// <returns>The facts.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="model"/> is null.</exception>
    internal static SeatFacts Check(SeatModel model, SeatMemo? memo, out SeatSeeds seeds)
    {
        ArgumentNullException.ThrowIfNull(model);
        var pieces = new List<(string WatchId, IReadOnlyList<IReadOnlyList<string>> Slates)>();
        var togetherPieces = new List<(string WatchId, IReadOnlyList<IReadOnlyList<string>> Slates)>();
        var outside = model.Parts.Where(p => p.Outside > 0)
            .Select(p => new OutsideDemand(p.Part.CourseId, p.Part.ComponentTypeId, p.Outside, p.SectionIds)).ToList();

        var status = model.Sized.ToDictionary(w => w.WatchId, w => w.Status);
        var alone = new Dictionary<string, Seating>();
        var aloneShort = new Dictionary<string, double>();
        var cause = new Dictionary<string, (ShortCause Cause, IReadOnlyList<PartSeats> Parts, IReadOnlyList<string> Stranded, IReadOnlyList<string> Sections)>();
        foreach (var watch in model.Counted)
        {
            var seating = Seat(model, [watch], memo);
            alone[watch.WatchId] = seating;
            pieces.Add((watch.WatchId, seating.Slates[0]));
            if (seating.Solution is null) { status[watch.WatchId] = SeatStatus.NoSolver; continue; }
            if (!seating.Solution.Optimal) { status[watch.WatchId] = SeatStatus.SolverFailed; continue; }
            aloneShort[watch.WatchId] = seating.Solution.Objective;
            if (seating.Solution.Objective > SeatFacts.Tolerance) cause[watch.WatchId] = WhyShort(model, watch, seating);
        }

        var groups = new List<SeatGroup>();
        foreach (var group in model.Groups)
        {
            var members = model.Counted.Where(w => group.WatchIds.Contains(w.WatchId)).ToList();
            var seating = members.Count == 1 ? alone[members[0].WatchId] : Seat(model, members, memo);
            if (members.Count > 1)
                for (int m = 0; m < members.Count; m++) togetherPieces.Add((members[m].WatchId, seating.Slates[m]));
            if (seating.Solution is null || !seating.Solution.Optimal)
            {
                if (members.Count > 1)
                    foreach (var w in members)
                        status[w.WatchId] = seating.Solution is null ? SeatStatus.NoSolver : SeatStatus.SolverFailed;
                groups.Add(new SeatGroup(group.Id, group.WatchIds, 0, 0, []));
                continue;
            }
            double together = seating.Solution.Objective;
            bool aloneKnown = group.WatchIds.All(id => aloneShort.ContainsKey(id));
            double shared = aloneKnown ? Math.Max(0, together - group.WatchIds.Sum(id => aloneShort[id])) : 0;
            groups.Add(new SeatGroup(group.Id, group.WatchIds, together, shared, ShortSections(seating, members),
                together > SeatFacts.Tolerance ? LimitsOf(seating) : []));
        }

        var watchSeats = model.Sized.Select(w =>
        {
            var st = status[w.WatchId];
            bool counted = model.GroupOf(w.WatchId) is not null;
            bool ok = counted && aloneShort.ContainsKey(w.WatchId) && st == SeatStatus.Counted;
            if (!ok) return new WatchSeats(w.WatchId, st, w.Students, 0, null, [], [], counted ? model.GroupOf(w.WatchId) : null, []);
            double a = aloneShort[w.WatchId];
            bool isShort = cause.TryGetValue(w.WatchId, out var c);
            return new WatchSeats(w.WatchId, st, w.Students, a, isShort ? c.Cause : null,
                isShort ? c.Parts : [], isShort ? c.Stranded : [], model.GroupOf(w.WatchId), isShort ? c.Sections : [],
                a > SeatFacts.Tolerance ? LimitsOf(alone[w.WatchId]) : []);
        }).ToList();

        seeds = SeatSeeds.From(pieces.Concat(togetherPieces));
        return new SeatFacts(watchSeats, groups, outside);
    }

    /// <summary>
    /// The most of each sized watch's students that can be seated, each in a full slate of the watch, within the
    /// sections' seats (overage included), with no other sized watch present (Greg, 2026-12-21: the figure a watch shows
    /// in the Access tab). A true ceiling: watches sharing sections may seat fewer together. Not the same number as
    /// <see cref="WatchSeats.AloneShort"/>: a student short in three parts needs three extra seats but is one student.
    /// </summary>
    /// <param name="inputs">The timetable, with its seat rules.</param>
    /// <param name="watches">Every watch, in any order; those with no size are left out.</param>
    /// <returns>One entry per sized watch, in the model's order; <see cref="WatchSeated.Seated"/> is null unless counted and solved.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="inputs"/> or <paramref name="watches"/> is null.</exception>
    public static IReadOnlyList<WatchSeated> MostSeated(AccessInputs inputs, IReadOnlyList<AccessWatch> watches)
    {
        var model = SeatModel.Build(inputs, watches);
        var counted = model.Counted.ToDictionary(w => w.WatchId, StringComparer.Ordinal);
        var result = new List<WatchSeated>();
        foreach (var w in model.Sized)
        {
            if (w.Status != SeatStatus.Counted || !counted.TryGetValue(w.WatchId, out var watch))
            {
                result.Add(new WatchSeated(w.WatchId, w.Students, w.Status == SeatStatus.NoFullSlate ? 0 : null, w.Status));
                continue;
            }
            var seating = Solve(model, [watch], mostSeated: true);
            if (seating.Solution is null) { result.Add(new WatchSeated(w.WatchId, w.Students, null, SeatStatus.NoSolver)); continue; }
            if (!seating.Solution.Optimal) { result.Add(new WatchSeated(w.WatchId, w.Students, null, SeatStatus.SolverFailed)); continue; }
            int unseated = SeatFacts.Whole(seating.Solution.Objective);
            result.Add(new WatchSeated(w.WatchId, w.Students, Math.Max(0, w.Students - unseated), SeatStatus.Counted));
        }
        return result;
    }

    /// <summary>
    /// The most students some watches can seat at once, as <see cref="MostSeated"/> does for one: the watches' numbers
    /// added up, less the fewest that must go without. Watches not given take no seats.
    /// </summary>
    /// <param name="inputs">The timetable, with its seat rules.</param>
    /// <param name="watches">The watches to seat together (one or more, each with a number of students).</param>
    /// <param name="seeds">Slates to start from, from an earlier call for the same watches; null for none. They never change the answer.</param>
    /// <param name="ended">The slates this program ended with, to start a like timetable from.</param>
    /// <returns>The figure; null when a watch can't be counted, or it was not solved.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="inputs"/> or <paramref name="watches"/> is null.</exception>
    internal static StudentsSeated? MostSeatedTogether(AccessInputs inputs, IReadOnlyList<AccessWatch> watches, SeatSeeds? seeds,
        out SeatSeeds? ended)
    {
        ArgumentNullException.ThrowIfNull(watches);
        ended = null;
        var model = SeatModel.Build(inputs, watches, seeds);
        if (watches.Count == 0 || model.Counted.Count != watches.Count) return null;
        var seating = Solve(model, model.Counted, mostSeated: true);
        ended = SeatSeeds.From(model.Counted.Select((w, i) => (w.WatchId, seating.Slates[i])));
        return Figure(seating, model.Counted);
    }

    /// <summary>
    /// <see cref="MostSeatedTogether(AccessInputs, IReadOnlyList{AccessWatch}, SeatSeeds?, out SeatSeeds?)"/> for some
    /// watches of a model that is already built.
    /// </summary>
    /// <param name="model">The seat model.</param>
    /// <param name="watchIds">The watches to seat together.</param>
    /// <param name="memo">Work shared between states of one press; null computes it.</param>
    /// <returns>The figure; null when a watch is not counted, or it was not solved.</returns>
    internal static StudentsSeated? MostSeatedTogether(SeatModel model, IReadOnlyCollection<string> watchIds, SeatMemo? memo)
    {
        var watches = model.Counted.Where(w => watchIds.Contains(w.WatchId)).ToList();
        if (watches.Count == 0 || watches.Count != watchIds.Count) return null;
        StudentsSeated? Work() => Figure(Solve(model, watches, mostSeated: true), watches);
        return memo is null ? Work() : memo.Seated(SeatKeys.Together(watches.Select(model.AloneKey)), Work);
    }

    /// <summary>The students a "most seated" program seats; null when it was not solved.</summary>
    private static StudentsSeated? Figure(Seating seating, IReadOnlyList<CountedWatch> watches)
    {
        if (seating.Solution is not { Optimal: true } solution) return null;
        int students = watches.Sum(w => w.Students);
        return new StudentsSeated(Math.Max(0, students - SeatFacts.Whole(solution.Objective)), students);
    }

    /// <summary>The stand-in number of students for <see cref="MostHosted"/>: far above any real section's seats.</summary>
    private const int HostProbe = 1_000_000;

    /// <summary>
    /// The most students each watch's sections can hold, each student in a full slate of the watch, within the
    /// sections' seats (overage included), with no other watch taking seats; whether or not the watch has a number of
    /// students (Greg, 2026-12-21: the first figure of the watch's line, "470 students"). Worked out as
    /// <see cref="MostSeated"/> with every watch given far more students than any section holds.
    /// </summary>
    /// <param name="inputs">The timetable, with its seat rules.</param>
    /// <param name="watches">Every watch, in any order.</param>
    /// <returns>One entry per watch the seat model takes, in its order (see <see cref="WatchHosted"/>).</returns>
    /// <exception cref="ArgumentNullException"><paramref name="inputs"/> or <paramref name="watches"/> is null.</exception>
    public static IReadOnlyList<WatchHosted> MostHosted(AccessInputs inputs, IReadOnlyList<AccessWatch> watches)
    {
        ArgumentNullException.ThrowIfNull(watches);
        var probe = watches.Select(w => w with { Students = HostProbe }).ToList();
        return MostSeated(inputs, probe).Select(s => s.Seated is { } n
            ? new WatchHosted(s.WatchId, n < HostProbe ? n : null, s.Status, Unlimited: n >= HostProbe)
            : new WatchHosted(s.WatchId, null, s.Status, Unlimited: s.Status == SeatStatus.NoCaps)).ToList();
    }

    /// <summary>
    /// <see cref="MostHosted"/>, and beside each figure the most the watch can hold while every linked watch still seats
    /// its number of students, read as its minimum (Greg, 2026-12-21: how to trade seats between watches is the user's
    /// call, so the watch's line shows both figures and the user sets the minimums). Linked: watches with a number that
    /// cover a capped section of this one, or of another linked watch.
    /// <para>Two programs per watch. The first seats as many of the linked watches' students as it can without this
    /// watch: if any are left over, the minimums can't be met and <see cref="WatchHosted.OthersShort"/> says whose. The
    /// second starts from the first one's slates, so it always has an answer, holds the linked watches to their
    /// numbers and seats as many of this watch's students as it can.</para>
    /// <para>When the minimums can't be met, the second program holds the linked watches to as many of those students as
    /// they can seat in all (Greg, 2026-12-27: the shared students must not drop out just when seats are tightest). How
    /// that total is split between them is left open, so the figure is the best for this watch over every split. A linked
    /// watch with no full slate takes no seats and is left out; with no other left there is no second figure.</para>
    /// </summary>
    /// <param name="inputs">The timetable, with its seat rules.</param>
    /// <param name="watches">Every watch, in any order; one with no number of students asks nothing of the others.</param>
    /// <returns>The entries of <see cref="MostHosted"/>, in its order, with the second figure or the watches short.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="inputs"/> or <paramref name="watches"/> is null.</exception>
    public static IReadOnlyList<WatchHosted> MostHostedWithOthers(AccessInputs inputs, IReadOnlyList<AccessWatch> watches)
    {
        var hosted = MostHosted(inputs, watches);
        var minimum = watches.Where(w => w.Students is > 0).ToDictionary(w => w.TagId, w => w.Students!.Value, StringComparer.Ordinal);
        if (minimum.Count == 0) return hosted;

        var model = SeatModel.Build(inputs, watches.Select(w => w with { Students = w.Students ?? 0 }).ToList());
        var counted = model.Counted.ToDictionary(w => w.WatchId, StringComparer.Ordinal);
        var searchStatus = model.Sized.ToDictionary(w => w.WatchId, w => w.SearchStatus, StringComparer.Ordinal);
        var alone = hosted.ToDictionary(h => h.WatchId, StringComparer.Ordinal);
        var cappedIds = watches.ToDictionary(w => w.TagId,
            w => w.CoveredSections(inputs).Where(s => inputs.CapOf(s).HasValue).Select(s => s.Id).ToHashSet(StringComparer.Ordinal),
            StringComparer.Ordinal);

        return hosted.Select(h =>
        {
            if (h is not { Status: SeatStatus.Counted, Hosted: { } most }) return h;
            var others = LinkedTo(h.WatchId, minimum.Keys, cappedIds);
            if (others.Count == 0) return h;
            var cannot = others.Where(id => searchStatus[id] == WatchStatus.Incomplete
                || alone[id].Status == SeatStatus.NoFullSlate || alone[id].Hosted < minimum[id]).ToList();
            if (cannot.Count > 0) h = h with { OthersShort = cannot };
            // these seat nobody, so they take no seats from this watch
            others = others.Where(id => searchStatus[id] != WatchStatus.Incomplete && alone[id].Status != SeatStatus.NoFullSlate).ToList();
            if (others.Count == 0) return h;
            if (others.Any(id => !counted.ContainsKey(id))) return h;   // one can't be checked: no claim about the others

            var first = Solve(model, others.Select(id => counted[id]).ToList(), mostSeated: true);
            if (first.Solution is not { Optimal: true }) return h;
            bool areShort = SeatFacts.Whole(first.Solution.Objective) > 0;
            if (areShort && h.OthersShort is null) h = h with { OthersShort = others };

            var together = others.Select((id, i) => counted[id] with { StartSlates = first.Slates[i] })
                .Append(counted[h.WatchId] with { Students = most })
                .OrderBy(w => w.WatchId, StringComparer.Ordinal).ToList();
            var both = Solve(model, together, mostSeated: true, held: others,
                heldShort: areShort ? first.Solution.Objective + SeatFacts.Tolerance : 0);
            return both.Solution is { Optimal: true }
                ? h with { WithOthers = Math.Max(0, most - SeatFacts.Whole(both.Solution.Objective)) }
                : h;
        }).ToList();
    }

    /// <summary>
    /// The watches a watch is linked to through capped sections covered in common, directly or through one another.
    /// </summary>
    /// <param name="watchId">The watch.</param>
    /// <param name="among">The watches to look among (the ones with a minimum).</param>
    /// <param name="cappedIds">Each watch's covered sections that have a cap.</param>
    /// <returns>The linked watches, without the watch itself, ordinal sorted.</returns>
    private static List<string> LinkedTo(string watchId, IEnumerable<string> among, IReadOnlyDictionary<string, HashSet<string>> cappedIds)
    {
        var left = among.Where(id => id != watchId).ToHashSet(StringComparer.Ordinal);
        var linked = new List<string>();
        var toVisit = new Queue<string>([watchId]);
        while (toVisit.TryDequeue(out var at))
            foreach (var next in left.Where(id => cappedIds[id].Overlaps(cappedIds[at])).ToList())
            {
                left.Remove(next);
                linked.Add(next);
                toVisit.Enqueue(next);
            }
        return linked.Order(StringComparer.Ordinal).ToList();
    }

    /// <summary>The most times the program is solved again with new slates before the check gives up (it never loops for ever).</summary>
    internal const int MaxRounds = 500;

    /// <summary>How much cheaper than the watch's value a slate must be to be worth adding (solver noise is far below this).</summary>
    private const double PriceTolerance = 1e-9;

    /// <summary>A seat program with the columns that matter after solving.</summary>
    /// <param name="Solution">The solver's answer; null when the build has no solver.</param>
    /// <param name="Extras">Each section that may get extra seats and its column, ordinal by section id.</param>
    /// <param name="Prices">
    /// The final price of every capped section whose price is above 0 (section id to a price in 0..1): what one more
    /// student in it adds to the extra seats needed. Empty when the program was not solved to the end.
    /// </param>
    /// <param name="Slates">
    /// The slates in the program when it ended, one list per watch (in the order the watches were given), each slate as
    /// section ids in group order, in program order. Never empty for a program with watches (a failed program keeps the
    /// slates it had). They are what a later state of the same route starts from (<see cref="SeatSeeds"/>).
    /// </param>
    internal sealed record Seating(
        LpSolution? Solution, IReadOnlyList<(string SectionId, int Column)> Extras, IReadOnlyDictionary<string, double> Prices,
        IReadOnlyList<IReadOnlyList<IReadOnlyList<string>>> Slates);

    /// <summary>
    /// Builds and solves the seat program for some counted watches by column generation (see the class remarks).
    /// Columns, in order: for each watch (ordinal) one per slate in the program, summing to its students; then one
    /// extra-seats column per capped usable section (cost 1), then the slates added while solving. One row per watch, then one per capped section: slates
    /// through it, less its extra seats, at most its seats. Outside students are left out (see the class remarks).
    /// </summary>
    /// <param name="model">The seat model.</param>
    /// <param name="watches">The counted watches to seat together, ordinal by id.</param>
    /// <param name="memo">Shares the answer between states with the same program (see <see cref="SeatMemo"/>); null solves it.</param>
    /// <returns>The solved program.</returns>
    internal static Seating Seat(SeatModel model, IReadOnlyList<CountedWatch> watches, SeatMemo? memo)
    {
        if (memo is null) return Solve(model, watches);
        string key = SeatKeys.Together(watches.Select(model.AloneKey));
        return memo.Seating(key, () => Solve(model, watches));
    }

    /// <summary>
    /// Solves the seat program, adding slates until no watch has a cheaper one (see <see cref="Seat"/>). The program is
    /// written once, from the start slates; each new slate is a column added at its end, and the solver goes on from the
    /// answer it had (<see cref="SeatSolver.Open"/>). The duals: a watch's equality row gives its value (the
    /// solver's sign for a "sum equals" row is the plain one); a capped section's "at most" row has a dual of 0 or
    /// less, so its price is the dual with the sign turned. A slate's reduced cost is then its price sum less the
    /// watch's value, and a slate is worth adding when that is negative.
    /// <para>With <paramref name="mostSeated"/>, the program asks instead how many students can be left unseated at
    /// fewest: no extra seats, and each watch's row gets an "unseated" column of cost 1. The duals mean the same (a
    /// watch's value is then at most 1), so the slates are found the same way.</para>
    /// <para>With <paramref name="held"/> too, those watches get no "unseated" column, so all their students are
    /// seated. One more seat can then free several others for the rest, so a price may be above 1. Their start slates
    /// must be able to seat them all, or the first round has no answer.</para>
    /// <para>With <paramref name="heldShort"/> above 0 the held watches may leave that many students unseated in all, at no
    /// cost: they get unseated columns of cost 0 and one last row that caps their sum. Finding slates does not change.</para>
    /// </summary>
    /// <param name="model">The seat model.</param>
    /// <param name="watches">The counted watches, ordinal by id.</param>
    /// <param name="mostSeated">False for the fewest extra seats; true for the fewest students left unseated.</param>
    /// <param name="held">With <paramref name="mostSeated"/>: the watches whose students must all be seated; null for none.</param>
    /// <param name="heldShort">How many students of the held watches, added up, may be left unseated all the same.</param>
    /// <returns>
    /// The solved program; a solution that is not optimal when the solver failed or the rounds ran out (the caller
    /// reports <see cref="SeatStatus.SolverFailed"/>); no solution when this build has no solver.
    /// </returns>
    private static Seating Solve(SeatModel model, IReadOnlyList<CountedWatch> watches, bool mostSeated = false,
        IReadOnlyCollection<string>? held = null, double heldShort = 0)
    {
        var slates = watches.Select(w => w.StartSlates.ToList()).ToList();
        var known = slates.Select(list => list.Select(SlateKey).ToHashSet(StringComparer.Ordinal)).ToList();
        var capped = watches.SelectMany(w => w.Parts.SelectMany(p => p.UsableIds))
            .Where(id => model.SeatsOf(id).HasValue).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToList();

        var (lp, extras, entryRows) = BuildProgram(model, watches, slates, capped, mostSeated, held, heldShort);
        using var program = SeatSolver.Open(lp, maximize: false);
        if (program is null) return new Seating(null, extras, new Dictionary<string, double>(), Snapshot(slates));

        for (int round = 0; round < MaxRounds; round++)
        {
            var solution = program.Solve();
            if (!solution.Optimal) return new Seating(solution, extras, new Dictionary<string, double>(), Snapshot(slates));

            // Each watch's price of a section is the dual of the row its slates enter there (the section's row, or with
            // reserves its pool or the watch's choice between pools: see BuildProgram); turned, as for any "at most" row.
            // A section's price is the dearest of its watches' prices (the same for every watch without reserves).
            double top = held is null ? 1 : double.PositiveInfinity;
            var watchPrices = entryRows.Select(rows => rows.ToDictionary(r => r.Key,
                r => Math.Clamp(-solution.RowDual[r.Value], 0, top), StringComparer.Ordinal)).ToList();
            var prices = new Dictionary<string, double>(StringComparer.Ordinal);
            foreach (var mine in watchPrices)
                foreach (var (id, price) in mine)
                    if (price > prices.GetValueOrDefault(id)) prices[id] = price;

            bool added = false;
            for (int w = 0; w < watches.Count; w++)
            {
                double value = solution.RowDual[w];
                var mine = watchPrices[w];
                var cheapest = watches[w].Search.Search.CheapestSlate(id => mine.GetValueOrDefault(id), value - PriceTolerance);
                if (cheapest is null) continue;
                var ids = cheapest.Select(s => s.Id).ToList();
                if (!known[w].Add(SlateKey(ids))) continue;   // already in: only noise, not a better slate
                slates[w].Add(ids);
                var rows = entryRows[w];
                program.AddColumn(0, [w, .. ids.Where(rows.ContainsKey).Select(id => rows[id])]);
                added = true;
            }
            if (!added) return new Seating(solution, extras, prices, Snapshot(slates));
        }
        return new Seating(new LpSolution(false, 0, [], []), [], new Dictionary<string, double>(), Snapshot(slates));
    }

    /// <summary>A copy of the slates so far, one list per watch, so a later change to the working lists cannot reach a stored program.</summary>
    private static IReadOnlyList<IReadOnlyList<IReadOnlyList<string>>> Snapshot(List<List<IReadOnlyList<string>>> slates) =>
        slates.Select(list => (IReadOnlyList<IReadOnlyList<string>>)list.ToList()).ToList();

    /// <summary>A slate's section ids as one text, to tell whether a program (or the seeds) already has it.</summary>
    /// <param name="slate">The section ids, in group order.</param>
    /// <returns>The key: equal for equal slates.</returns>
    internal static string SlateKey(IReadOnlyList<string> slate) => string.Join(',', slate);

    /// <summary>
    /// Writes the seat program for the slates so far: for each watch one column per slate and a row that makes them
    /// sum to its students; then, per capped section, its seat pools (designs/access-guidance/reserves.md): without
    /// reserves one pool, the section's row, holding the slates through it, less the extras, to its seats, exactly as
    /// before reserves. With reserves (<see cref="SeatSplit"/>) the open pool holds the open seats and each watch with
    /// seats held there gets a pool of its own. A watch's slates through the section enter the one pool it may use
    /// (the open pool, or its own with a Maximum); a watch that may use both gets a choice row instead (its slates
    /// through the section, less what it takes from each pool, is 0) and a column into each pool. Each pool gets an
    /// extra-seats column (cost 1). Rows: one per watch, then the sections' rows in section order, then the held cap.
    /// </summary>
    /// <param name="model">The seat model (for seats and their splits).</param>
    /// <param name="watches">The watches, ordinal by id.</param>
    /// <param name="slates">The slates so far of each watch, in the watches' order.</param>
    /// <param name="capped">The capped usable sections of the watches, ordinal.</param>
    /// <param name="mostSeated">True for the fewest unseated students instead: an unseated column (cost 1) per watch, no extra seats (see <see cref="Solve"/>).</param>
    /// <param name="held">The watches that get no unseated column (of cost 1); null for none.</param>
    /// <param name="heldShort">Above 0: how many students of the held watches may be left unseated in all (see <see cref="Solve"/>).</param>
    /// <returns>
    /// The program; each extra-seats column with its section (a section with reserves may have several; none with
    /// <paramref name="mostSeated"/>); and for each watch, the row its slates enter at each capped section it can use.
    /// </returns>
    private static (LpModel Program, List<(string SectionId, int Column)> Extras, List<Dictionary<string, int>> EntryRows) BuildProgram(
        SeatModel model, IReadOnlyList<CountedWatch> watches, List<List<IReadOnlyList<string>>> slates, IReadOnlyList<string> capped,
        bool mostSeated = false, IReadOnlyCollection<string>? held = null, double heldShort = 0)
    {
        var lp = new LpModel();
        var heldUnseated = new List<int>();
        // For each watch, the capped sections it can use (its slates only ever go through those).
        var usable = watches.Select(w => w.Parts.SelectMany(p => p.UsableIds).ToHashSet(StringComparer.Ordinal)).ToList();
        // Each watch's slate columns through each capped section.
        var through = watches.Select(_ => new Dictionary<string, List<int>>(StringComparer.Ordinal)).ToList();
        for (int w = 0; w < watches.Count; w++)
        {
            var columns = new List<int>();
            foreach (var slate in slates[w])
            {
                int c = lp.AddColumn(0, 0, double.PositiveInfinity);
                columns.Add(c);
                foreach (var id in slate)
                    if (model.SeatsOf(id).HasValue)
                    {
                        if (!through[w].TryGetValue(id, out var list)) through[w][id] = list = [];
                        list.Add(c);
                    }
            }
            if (mostSeated && held?.Contains(watches[w].WatchId) != true) columns.Add(lp.AddColumn(1, 0, double.PositiveInfinity));   // unseated
            else if (mostSeated && heldShort > 0)
            {
                heldUnseated.Add(lp.AddColumn(0, 0, double.PositiveInfinity));
                columns.Add(heldUnseated[^1]);
            }
            lp.AddRow(watches[w].Students, watches[w].Students, columns.Select(c => (c, 1.0)));
        }

        var extras = new List<(string SectionId, int Column)>();
        var entryRows = watches.Select(_ => new Dictionary<string, int>(StringComparer.Ordinal)).ToList();
        foreach (var id in capped)
        {
            var split = model.SplitOf(id)!;
            var users = Enumerable.Range(0, watches.Count).Where(w => usable[w].Contains(id)).ToList();
            List<int> SlatesOf(int w) => through[w].GetValueOrDefault(id) ?? [];
            var entries = new List<(int Column, double Coefficient)>();

            if (split.IsPlain)
            {
                foreach (int w in users) entries.AddRange(SlatesOf(w).Select(c => (c, 1.0)));
                int row = AddPool(split.Seats, entries);
                foreach (int w in users) entryRows[w][id] = row;
                continue;
            }

            // Pools: the open one (if any watch may take open seats), then one per watch with seats held here.
            var openEntries = new List<(int Column, double Coefficient)>();
            var ownEntries = users.ToDictionary(w => w, _ => new List<(int Column, double Coefficient)>());
            var choices = new List<(int Watch, int Own, int Open)>();
            foreach (int w in users)
            {
                string watchId = watches[w].WatchId;
                bool own = split.HeldFor(watchId) > 0, open = split.TakesOpen(watchId);
                if (own && open)
                {
                    int toOwn = lp.AddColumn(0, 0, double.PositiveInfinity), toOpen = lp.AddColumn(0, 0, double.PositiveInfinity);
                    ownEntries[w].Add((toOwn, 1.0));
                    openEntries.Add((toOpen, 1.0));
                    choices.Add((w, toOwn, toOpen));
                }
                else if (own) ownEntries[w].AddRange(SlatesOf(w).Select(c => (c, 1.0)));
                else openEntries.AddRange(SlatesOf(w).Select(c => (c, 1.0)));
            }
            int openRow = users.Any(w => split.TakesOpen(watches[w].WatchId)) ? AddPool(split.Open, openEntries) : -1;
            foreach (int w in users)
            {
                string watchId = watches[w].WatchId;
                int ownRow = split.HeldFor(watchId) > 0 ? AddPool(split.HeldFor(watchId), ownEntries[w]) : -1;
                entryRows[w][id] = ownRow < 0 ? openRow : split.TakesOpen(watchId) ? -1 : ownRow;
            }
            foreach (var (w, toOwn, toOpen) in choices)
                entryRows[w][id] = lp.AddRow(0, 0, SlatesOf(w).Select(c => (c, 1.0)).Append((toOwn, -1.0)).Append((toOpen, -1.0)));

            // A pool's row: what enters it, less its extra seats (none when counting unseated students), at most its seats.
            int AddPool(int seats, List<(int Column, double Coefficient)> into)
            {
                if (!mostSeated)
                {
                    int e = lp.AddColumn(1, 0, double.PositiveInfinity);
                    extras.Add((id, e));
                    into = [.. into, (e, -1.0)];
                }
                return lp.AddRow(double.NegativeInfinity, seats, into);
            }
        }
        if (heldUnseated.Count > 0) lp.AddRow(double.NegativeInfinity, heldShort, heldUnseated.Select(c => (c, 1.0)));
        return (lp, extras, entryRows);
    }

    /// <summary>
    /// The limiting sections of a solved program: those with a price above the tolerance (see <see cref="WatchSeats.Limits"/>
    /// for what a price promises).
    /// </summary>
    /// <param name="seating">The solved program.</param>
    /// <returns>The sections and prices, ordinal by section id; empty when the program has no prices.</returns>
    private static List<SectionPrice> LimitsOf(Seating seating) =>
        seating.Prices.Where(p => p.Value > SeatFacts.Tolerance).OrderBy(p => p.Key, StringComparer.Ordinal)
            .Select(p => new SectionPrice(p.Key, p.Value)).ToList();

    /// <summary>The sections with extra seats in a joint seating, and which of the group's watches can use each.</summary>
    private static List<SectionShort> ShortSections(Seating seating, IReadOnlyList<CountedWatch> members)
    {
        var result = new List<SectionShort>();
        // A section with reserves has an extras column per pool: its extra seats are their sum.
        foreach (var bySection in seating.Extras.GroupBy(x => x.SectionId, StringComparer.Ordinal))
        {
            string id = bySection.Key;
            double extra = bySection.Sum(x => seating.Solution!.X[x.Column]);
            if (extra <= SeatFacts.Tolerance) continue;
            var users = members.Where(w => w.Parts.Any(p => p.UsableIds.Contains(id))).Select(w => w.WatchId)
                .Order(StringComparer.Ordinal).ToList();
            result.Add(new SectionShort(id, extra, users));
        }
        return result;
    }

    /// <summary>
    /// Why a watch is short on its own, in this order: a part whose candidates hold too few
    /// (<see cref="ShortCause.CourseSmaller"/>), a part whose usable sections hold too few
    /// (<see cref="ShortCause.Stranded"/>), else <see cref="ShortCause.Bottleneck"/>, naming the sections that need
    /// extra seats in the watch's best seating alone. Outside students are never the cause (see the class remarks).
    /// </summary>
    /// <param name="model">The seat model.</param>
    /// <param name="watch">The counted watch, short on its own.</param>
    /// <param name="alone">The watch's solved seating alone.</param>
    /// <returns>The cause, its parts, the stranded sections and the sections the cause names.</returns>
    private static (ShortCause Cause, IReadOnlyList<PartSeats> Parts, IReadOnlyList<string> Stranded, IReadOnlyList<string> Sections) WhyShort(
        SeatModel model, CountedWatch watch, Seating alone)
    {
        var smaller = watch.Parts.Where(p => SeatsOfIds(model, watch.WatchId, p.CandidateIds) is int seats && seats < watch.Students)
            .Select(p => new PartSeats(p.Part.CourseId, p.Part.ComponentTypeId, SeatsOfIds(model, watch.WatchId, p.CandidateIds)!.Value, watch.Students))
            .ToList();
        if (smaller.Count > 0)
        {
            var smallParts = watch.Parts.Where(p => SeatsOfIds(model, watch.WatchId, p.CandidateIds) is int seats && seats < watch.Students);
            return (ShortCause.CourseSmaller, smaller, [], SortedIds(smallParts.SelectMany(p => p.CandidateIds)));
        }

        var stranded = watch.Parts.Where(p => SeatsOfIds(model, watch.WatchId, p.UsableIds) is int seats && seats < watch.Students).ToList();
        if (stranded.Count > 0)
        {
            var parts = stranded.Select(p => new PartSeats(p.Part.CourseId, p.Part.ComponentTypeId,
                SeatsOfIds(model, watch.WatchId, p.UsableIds)!.Value, watch.Students)).ToList();
            var ids = stranded.SelectMany(p => p.CandidateIds.Except(p.UsableIds, StringComparer.Ordinal))
                .Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToList();
            return (ShortCause.Stranded, parts, ids, SortedIds(stranded.SelectMany(p => p.UsableIds)));
        }

        return (ShortCause.Bottleneck, [], [], ShortSections(alone, [watch]).Select(x => x.SectionId).ToList());
    }

    /// <summary>Section ids, distinct and ordinal sorted.</summary>
    private static IReadOnlyList<string> SortedIds(IEnumerable<string> ids) =>
        ids.Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToList();

    /// <summary>The seats a watch could take in some sections (<see cref="SeatModel.SeatsFor"/>: seats held for others left out), added up; null when any has no limit.</summary>
    private static int? SeatsOfIds(SeatModel model, string watchId, IReadOnlyList<string> ids)
    {
        int total = 0;
        foreach (var id in ids)
        {
            if (model.SeatsFor(watchId, id) is not int seats) return null;
            total += seats;
        }
        return total;
    }
}
