namespace TermPoint.Services.Access.Guidance;

/// <summary>
/// Compares two <see cref="SeatState"/>s to say what got worse in seats, the way <see cref="WatchHarm"/> does for a
/// watch's times. Pure and static; works on data only. Greg's decisions (charter "Seats" and "How students get their
/// sections"):
/// <list type="bullet">
/// <item>A move is harm when it raises a sized watch's seat shortage by at least one whole seat
/// (<see cref="SeatFacts.Whole"/>), alone or shared with the other watches of its group.</item>
/// <item>A move is harm when a typical signup leaves clearly more of a ticked watch's students without a full slate
/// (<see cref="TypicalSignup.IsWorse"/>: one more student, or with even shares one more in a hundred, on as many
/// paired runs as it takes to be clear, see <see cref="TypicalSignup.Compare"/>).</item>
/// <item>For a watch counted in seats a seat shortage replaces narrowing as harm (<see cref="DropSeatNarrowing"/>); the
/// narrowing stays in the watch's facts, as the shortage's "why".</item>
/// <item>Exposure risk is a quiet note, never harm (<see cref="NewNotes"/>).</item>
/// <item>A watch that cannot be judged is "not checked", never harmless (<see cref="Unchecked"/>, charter principle 9).</item>
/// </list>
/// A watch not counted in both states is never compared (its status says why, and <see cref="Unchecked"/> reports it).
/// </summary>
public static class SeatHarm
{
    /// <summary>
    /// What <paramref name="now"/> has that <paramref name="start"/> did not: the seat harms since the start of the
    /// route. For each sized watch counted in both, a <see cref="HarmKind.SeatShortage"/> when its alone shortage rose by
    /// a whole seat (sections: its stranded ones for <see cref="ShortCause.Stranded"/>, else the sections of its cause
    /// parts, or none for a bottleneck). For each group present in both, matched by its smallest watch id (so a group
    /// whose members changed is still compared) and counted throughout, one <see cref="HarmKind.SeatShortage"/> with
    /// <see cref="ShortCause.Shared"/> when its shared shortage rose by a whole seat (watch = the group's id, with-watches =
    /// the other members, sections = the sections short now). For each ticked watch with a typical signup in both, a
    /// <see cref="HarmKind.RegistrationRisk"/> when <see cref="TypicalSignup.IsWorse"/>. Ordered by watch id, then alone
    /// before shared before risk.
    /// </summary>
    /// <param name="start">The seat state at the route's start.</param>
    /// <param name="now">The seat state being compared.</param>
    /// <param name="cancel">Stops the comparison of signups (<see cref="TypicalSignup.Compare"/>).</param>
    /// <returns>The harms; empty when nothing got worse.</returns>
    /// <exception cref="ArgumentNullException">A state is null.</exception>
    /// <exception cref="OperationCanceledException"><paramref name="cancel"/> was cancelled.</exception>
    public static IReadOnlyList<Harm> Since(SeatState start, SeatState now, CancellationToken cancel = default)
    {
        ArgumentNullException.ThrowIfNull(start);
        ArgumentNullException.ThrowIfNull(now);
        var harms = new List<Harm>();

        foreach (var n in now.Seats.Watches)
        {
            if (!now.IsCounted(n.WatchId) || !start.IsCounted(n.WatchId)) continue;
            int was = SeatFacts.Whole(start.SeatsOf(n.WatchId)!.AloneShort);
            int has = SeatFacts.Whole(n.AloneShort);
            if (has <= was || n.Cause is not { } cause) continue;
            var sections = cause == ShortCause.Stranded ? n.StrandedIds : n.CauseSections;
            harms.Add(new Harm(HarmKind.SeatShortage, n.WatchId, sections, Basis: GuidanceBasis.Seats,
                Cause: cause, SeatsWas: was, SeatsNow: has));
        }

        foreach (var g in now.Seats.Groups)
        {
            var before = start.Seats.Groups.FirstOrDefault(x => x.GroupId == g.GroupId);
            if (before is null || !g.WatchIds.All(now.IsCounted) || !before.WatchIds.All(start.IsCounted)) continue;
            int was = SeatFacts.Whole(before.SharedShort);
            int has = SeatFacts.Whole(g.SharedShort);
            if (has <= was) continue;
            harms.Add(new Harm(HarmKind.SeatShortage, g.GroupId, g.ShortSections.Select(s => s.SectionId).ToList(),
                Basis: GuidanceBasis.Seats, Cause: ShortCause.Shared, SeatsWas: was, SeatsNow: has,
                WithWatchIds: g.WatchIds.Where(id => id != g.GroupId).ToList()));
        }

        foreach (var n in now.Signups)
        {
            if (start.SignupOf(n.WatchId) is not { } before) continue;
            var compared = TypicalSignup.Compare(before, n, cancel);
            if (!compared.Worse) continue;
            harms.Add(new Harm(HarmKind.RegistrationRisk, n.WatchId, [], Basis: BasisOf(n), RiskWas: compared.Was,
                RiskNow: compared.Now, Cohort: n.Cohort));
        }

        return harms.OrderBy(h => h.WatchId, StringComparer.Ordinal).ThenBy(Rank).ToList();
    }

    /// <summary>
    /// What a spot would add: harm since the start that <paramref name="now"/> does not already have, or has less of
    /// ("worse still", as <see cref="WatchHarm.New"/>). A seat harm of the spot counts when <paramref name="now"/> has no
    /// harm of that kind for that watch (or group), or the spot's figure is worse than now's; the harm is then reported
    /// from now's figure (<see cref="Harm.SeatsWas"/> or <see cref="Harm.RiskWas"/> is now's, so the spot is blamed
    /// only for the step it adds). A risk is worse than now's by <see cref="TypicalSignup.IsWorse"/>; its two figures
    /// are then that comparison's (now against the spot, over the runs it used).
    /// A seats-only <paramref name="spot"/> (<see cref="SeatState.SignupsRun"/> false) has no signup records, so it adds
    /// no registration risk and only seat shortages can be found; <see cref="Since"/> and
    /// <see cref="Improvement.InSeats"/> behave the same with an empty signup list (they read the signup records of the
    /// state compared and skip a watch without one).
    /// </summary>
    /// <param name="start">The seat state at the route's start.</param>
    /// <param name="now">The seat state of the current timetable.</param>
    /// <param name="spot">The seat state with the spot dropped.</param>
    /// <param name="cancel">Stops the comparison of signups (<see cref="TypicalSignup.Compare"/>).</param>
    /// <returns>The new harms, in <see cref="Since"/>'s order; empty when the spot adds none.</returns>
    /// <exception cref="ArgumentNullException">A state is null.</exception>
    /// <exception cref="OperationCanceledException"><paramref name="cancel"/> was cancelled.</exception>
    public static IReadOnlyList<Harm> New(SeatState start, SeatState now, SeatState spot, CancellationToken cancel = default)
    {
        ArgumentNullException.ThrowIfNull(start);
        ArgumentNullException.ThrowIfNull(now);
        ArgumentNullException.ThrowIfNull(spot);
        var nowHarms = Since(start, now, cancel);
        var added = new List<Harm>();
        foreach (var harm in Since(start, spot, cancel))
        {
            var already = nowHarms.FirstOrDefault(h => h.Kind == harm.Kind && h.WatchId == harm.WatchId
                && (h.Cause == ShortCause.Shared) == (harm.Cause == ShortCause.Shared));
            if (already is null) { added.Add(WithStudents(harm, now, spot)); continue; }
            if (harm.Kind == HarmKind.SeatShortage)
            {
                if (harm.SeatsNow > already.SeatsNow) added.Add(WithStudents(harm with { SeatsWas = already.SeatsNow }, now, spot));
            }
            else if (now.SignupOf(harm.WatchId!) is { } nowRisk && spot.SignupOf(harm.WatchId!) is { } spotRisk
                && TypicalSignup.Compare(nowRisk, spotRisk, cancel) is { Worse: true } step)
            {
                added.Add(harm with { RiskWas = step.Was, RiskNow = step.Now });
            }
        }
        return added;
    }

    /// <summary>
    /// A seat shortage with the students it leaves with a seat, to show in place of the seats; any other harm as it is.
    /// Can take as long as a seat check, so it is asked only for harms that are shown.
    /// </summary>
    /// <param name="harm">The harm.</param>
    /// <param name="before">The seat state the harm is measured from.</param>
    /// <param name="after">The seat state the harm is in.</param>
    /// <returns>The harm with <see cref="Harm.Seated"/> and <see cref="Harm.SeatedWas"/> set where they are known.</returns>
    internal static Harm WithStudents(Harm harm, SeatState before, SeatState after)
    {
        if (harm.Kind != HarmKind.SeatShortage) return harm;
        var ids = NamedWatchIds(harm).ToList();
        return harm with { Seated = after.MostSeated(ids), SeatedWas = before.MostSeated(ids)?.Seated };
    }

    /// <summary>
    /// The watches that were counted in seats at the start but cannot be judged in the spot: their status there is
    /// "solver failed", "no solver" (the browser demo) or "not checked"; and the ticked watches that
    /// had a typical signup at the start and have none in the spot for a reason other than having no full slate
    /// (no full slate is already harm, see <see cref="WatchHarm"/>). They belong in the verdict's not-checked list: never
    /// counted as harmless (charter principle 9). The signup half is skipped for a seats-only spot
    /// (<see cref="SeatState.SignupsRun"/> false): its empty signup list says nothing, and every ticked watch would be
    /// listed as unchecked.
    /// </summary>
    /// <param name="start">The seat state at the route's start.</param>
    /// <param name="spot">The seat state with the spot dropped.</param>
    /// <returns>The watch ids, distinct, ordinal sorted.</returns>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    public static IReadOnlyList<string> Unchecked(SeatState start, SeatState spot)
    {
        ArgumentNullException.ThrowIfNull(start);
        ArgumentNullException.ThrowIfNull(spot);
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var w in start.Seats.Watches)
        {
            if (w.Status != SeatStatus.Counted) continue;
            if (spot.SeatsOf(w.WatchId)?.Status is SeatStatus.SolverFailed or SeatStatus.NoSolver or SeatStatus.NotChecked)
                ids.Add(w.WatchId);
        }
        // A seats-only spot never ran the signups: its empty list says nothing, so no ticked watch is unchecked for it.
        if (spot.SignupsRun)
        {
            foreach (var r in start.Signups)
            {
                if (r.Status != SignupStatus.Run) continue;
                var there = spot.SignupOf(r.WatchId);
                if (there is null || there.Status is SignupStatus.NotChecked) ids.Add(r.WatchId);
            }
        }
        return ids.Order(StringComparer.Ordinal).ToList();
    }

    /// <summary>
    /// Removes the narrowing harms of watches counted in seats: for such a watch a seat shortage replaces narrowing as
    /// harm (its narrowing findings stay in its facts, as the shortage's "why"). Harms of other kinds and of other
    /// watches are kept in order.
    /// </summary>
    /// <param name="watchHarms">The harms of the judged watches.</param>
    /// <param name="state">The seat state of the timetable the harms are for.</param>
    /// <returns>The harms without the narrowing of counted watches.</returns>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    public static IReadOnlyList<Harm> DropSeatNarrowing(IEnumerable<Harm> watchHarms, SeatState state)
    {
        ArgumentNullException.ThrowIfNull(watchHarms);
        ArgumentNullException.ThrowIfNull(state);
        return watchHarms.Where(h => !(h.Kind == HarmKind.Narrowing && h.WatchId is { } id && state.IsCounted(id))).ToList();
    }

    /// <summary>
    /// The exposure notes a state has that the timetable now does not: those of watches with "Students choose their own
    /// sections" ticked whose watch, course part and sections are not among <paramref name="now"/>'s notes. Notes are
    /// quiet: they never change a spot's rank.
    /// </summary>
    /// <param name="now">The seat state of the current timetable.</param>
    /// <param name="state">The seat state of the timetable with the move dropped.</param>
    /// <param name="watches">The route's watches (for their ticked boxes).</param>
    /// <returns>The new notes, in the state's order.</returns>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    public static IReadOnlyList<ExposureFinding> NewNotes(SeatState now, SeatState state, IReadOnlyList<AccessWatch> watches)
    {
        ArgumentNullException.ThrowIfNull(now);
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(watches);
        var ticked = watches.Where(w => w.StudentsChoose).Select(w => w.TagId).ToHashSet(StringComparer.Ordinal);
        return state.Exposures.Where(f => ticked.Contains(f.WatchId) && !now.Exposures.Any(f.SameNoteAs)).ToList();
    }

    /// <summary>
    /// The inside exposure notes a state adds to one watch: every inside exposure in the watch's facts in the state that
    /// the facts now do not have (<see cref="InsideExposure.SameExposureAs"/>), as notes (<see cref="ExposureFinding.FromInside"/>).
    /// None unless the watch has "Students choose their own sections" ticked and the facts in the state were checked with
    /// a full slate. Quiet: never changes a spot's rank. Only a watch that covers a moved section can gain one.
    /// </summary>
    /// <param name="watch">The watch.</param>
    /// <param name="now">The watch's facts in the timetable now.</param>
    /// <param name="state">The watch's facts in the state with the move dropped.</param>
    /// <returns>The new notes, in the facts' order.</returns>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    public static IReadOnlyList<ExposureFinding> NewInsideNotes(AccessWatch watch, WatchFacts now, WatchFacts state)
    {
        ArgumentNullException.ThrowIfNull(watch);
        ArgumentNullException.ThrowIfNull(now);
        ArgumentNullException.ThrowIfNull(state);
        if (!watch.StudentsChoose || state.Status != WatchStatus.Checked || !state.HasFullSlate) return [];
        return state.InsideExposures.Where(x => !now.InsideExposures.Any(x.SameExposureAs))
            .Select(x => ExposureFinding.FromInside(watch.TagId, x)).ToList();
    }

    /// <summary>The watches a harm names: its watch and, for a shared shortage, the other watches of the group.</summary>
    /// <param name="harm">The harm.</param>
    /// <returns>The watch ids; none for a clash.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="harm"/> is null.</exception>
    public static IEnumerable<string> NamedWatchIds(Harm harm)
    {
        ArgumentNullException.ThrowIfNull(harm);
        if (harm.WatchId is { } id) yield return id;
        foreach (var other in harm.WithWatchIds ?? []) yield return other;
    }

    /// <summary>Alone shortages before shared ones before risks.</summary>
    private static int Rank(Harm h) => h.Kind == HarmKind.RegistrationRisk ? 2 : h.Cause == ShortCause.Shared ? 1 : 0;

    /// <summary>The basis of a typical signup's figures, as a harm's basis.</summary>
    private static GuidanceBasis BasisOf(SignupRisk risk) =>
        risk.Basis == SignupBasis.Seats ? GuidanceBasis.Seats : GuidanceBasis.EvenShares;
}
