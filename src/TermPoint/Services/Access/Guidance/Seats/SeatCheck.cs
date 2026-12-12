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
        Check(inputs, watches, SeatModel.DefaultMaxWeeks);

    /// <summary>
    /// Runs the seat check with a lower limit on the full slates a watch may have (for tests).
    /// </summary>
    /// <param name="inputs">The timetable, with its seat rules.</param>
    /// <param name="watches">Every watch, in any order.</param>
    /// <param name="maxWeeks">The most full slates a counted watch may have.</param>
    /// <returns>The facts.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="inputs"/> or <paramref name="watches"/> is null.</exception>
    internal static SeatFacts Check(AccessInputs inputs, IReadOnlyList<AccessWatch> watches, int maxWeeks) =>
        Check(SeatModel.Build(inputs, watches, maxWeeks), null);

    /// <summary>
    /// Runs the seat check over a model that is already built, sharing work through a memo.
    /// </summary>
    /// <param name="model">The seat model of the timetable and watches.</param>
    /// <param name="memo">Work shared between states of one press; null computes everything.</param>
    /// <returns>The facts.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="model"/> is null.</exception>
    internal static SeatFacts Check(SeatModel model, SeatMemo? memo)
    {
        ArgumentNullException.ThrowIfNull(model);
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
            groups.Add(new SeatGroup(group.Id, group.WatchIds, together, shared, ShortSections(seating, members)));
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
                isShort ? c.Parts : [], isShort ? c.Stranded : [], model.GroupOf(w.WatchId), isShort ? c.Sections : []);
        }).ToList();

        return new SeatFacts(watchSeats, groups, outside);
    }

    /// <summary>A seat program with the columns that matter after solving.</summary>
    /// <param name="Solution">The solver's answer; null when the build has no solver.</param>
    /// <param name="Extras">Each section that may get extra seats and its column, ordinal by section id.</param>
    internal sealed record Seating(LpSolution? Solution, IReadOnlyList<(string SectionId, int Column)> Extras);

    /// <summary>
    /// Builds and solves the seat program for some counted watches. Columns, in order: for each watch (ordinal) one per
    /// slate, summing to its students; then one extra-seats column per capped section used (cost 1). One row per capped
    /// section: slates through it, less its extra seats, at most its seats. Outside students are left out (see the
    /// class remarks).
    /// </summary>
    /// <param name="model">The seat model.</param>
    /// <param name="watches">The counted watches to seat together, ordinal by id.</param>
    /// <param name="memo">Shares the answer between states with the same program (see <see cref="SeatMemo"/>); null solves it.</param>
    /// <returns>The solved program.</returns>
    private static Seating Seat(SeatModel model, IReadOnlyList<CountedWatch> watches, SeatMemo? memo)
    {
        if (memo is null) return Solve(model, watches);
        string key = SeatKeys.Together(watches.Select(model.AloneKey));
        return memo.Seating(key, () => Solve(model, watches));
    }

    /// <summary>Builds and solves the seat program (see <see cref="Seat"/>).</summary>
    private static Seating Solve(SeatModel model, IReadOnlyList<CountedWatch> watches)
    {
        var lp = new LpModel();
        var through = new Dictionary<string, List<int>>(StringComparer.Ordinal);
        void Through(string sectionId, int column)
        {
            if (!through.TryGetValue(sectionId, out var list)) through[sectionId] = list = [];
            list.Add(column);
        }

        foreach (var watch in watches)
        {
            var columns = new List<int>();
            foreach (var slate in watch.Slates)
            {
                int c = lp.AddColumn(0, 0, double.PositiveInfinity);
                columns.Add(c);
                foreach (var id in slate) Through(id, c);
            }
            lp.AddRow(watch.Students, watch.Students, columns.Select(c => (c, 1.0)));
        }

        var extras = new List<(string SectionId, int Column)>();
        foreach (var id in through.Keys.Order(StringComparer.Ordinal))
        {
            if (model.SeatsOf(id) is not int seats) continue;
            int e = lp.AddColumn(1, 0, double.PositiveInfinity);
            extras.Add((id, e));
            lp.AddRow(double.NegativeInfinity, seats, through[id].Select(c => (c, 1.0)).Append((e, -1.0)));
        }
        return new Seating(SeatSolver.Solve(lp, maximize: false), extras);
    }

    /// <summary>The sections with extra seats in a joint seating, and which of the group's watches use each.</summary>
    private static List<SectionShort> ShortSections(Seating seating, IReadOnlyList<CountedWatch> members)
    {
        var result = new List<SectionShort>();
        foreach (var (id, column) in seating.Extras)
        {
            double extra = seating.Solution!.X[column];
            if (extra <= SeatFacts.Tolerance) continue;
            var users = members.Where(w => w.Slates.Any(s => s.Contains(id))).Select(w => w.WatchId)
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
        var smaller = watch.Parts.Where(p => SeatsOfIds(model, p.CandidateIds) is int seats && seats < watch.Students)
            .Select(p => new PartSeats(p.Part.CourseId, p.Part.ComponentTypeId, SeatsOfIds(model, p.CandidateIds)!.Value, watch.Students))
            .ToList();
        if (smaller.Count > 0)
        {
            var smallParts = watch.Parts.Where(p => SeatsOfIds(model, p.CandidateIds) is int seats && seats < watch.Students);
            return (ShortCause.CourseSmaller, smaller, [], SortedIds(smallParts.SelectMany(p => p.CandidateIds)));
        }

        var stranded = watch.Parts.Where(p => SeatsOfIds(model, p.UsableIds) is int seats && seats < watch.Students).ToList();
        if (stranded.Count > 0)
        {
            var parts = stranded.Select(p => new PartSeats(p.Part.CourseId, p.Part.ComponentTypeId,
                SeatsOfIds(model, p.UsableIds)!.Value, watch.Students)).ToList();
            var ids = stranded.SelectMany(p => p.CandidateIds.Except(p.UsableIds, StringComparer.Ordinal))
                .Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToList();
            return (ShortCause.Stranded, parts, ids, SortedIds(stranded.SelectMany(p => p.UsableIds)));
        }

        return (ShortCause.Bottleneck, [], [], ShortSections(alone, [watch]).Select(x => x.SectionId).ToList());
    }

    /// <summary>Section ids, distinct and ordinal sorted.</summary>
    private static IReadOnlyList<string> SortedIds(IEnumerable<string> ids) =>
        ids.Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToList();

    /// <summary>The seats of some sections added up; null when any has no limit.</summary>
    private static int? SeatsOfIds(SeatModel model, IReadOnlyList<string> ids)
    {
        int total = 0;
        foreach (var id in ids)
        {
            if (model.SeatsOf(id) is not int seats) return null;
            total += seats;
        }
        return total;
    }
}
