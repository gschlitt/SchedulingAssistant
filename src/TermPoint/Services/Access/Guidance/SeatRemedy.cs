using TermPoint.Models;

namespace TermPoint.Services.Access.Guidance;

/// <summary>What moving sections can do about a seat shortage (Greg, 2026-12-29).</summary>
public enum SeatRemedy
{
    /// <summary>Not worked out (yet), or it could not be: nothing is claimed.</summary>
    NotKnown,

    /// <summary>Moving some one section could seat more students.</summary>
    SomeMoves,

    /// <summary>Moving any one section seats nobody more, but moving several might.</summary>
    NoSingleMove,

    /// <summary>No moves, however many, seat anybody more: the sections have too few seats.</summary>
    NoMove,
}

/// <summary>
/// Whether moves can ease a seat shortage at all, so that a fix is offered only when there is one (Greg, 2026-12-29: at
/// Georgia Tech two watches of 850 students together need a course with 824 seats, and TermPoint offered to fix it by moving
/// sections, then said that none of them would help).
///
/// <para>Sections are freed (set at a time that clashes with nothing), as <see cref="OptionReach"/> does, so what is found
/// is the most any real time could do: "no move helps" is certain, "a move helps" says only that it could. All the
/// sections are freed at once first, which costs one seat check and settles a course that is simply too small. Freeing them one by
/// one costs a seat check each (7 s for Georgia Tech's 216), so that is a second step, for the background.</para>
/// </summary>
public static class SeatRemedies
{
    /// <summary>
    /// Frees every section of the short watches at once. When that seats nobody more, the problem comes back as
    /// <see cref="SeatRemedy.NoMove"/>, without options and with the course parts that are too small.
    /// </summary>
    /// <param name="now">The timetable now.</param>
    /// <param name="problem">The problem.</param>
    /// <param name="watches">Every watch on.</param>
    /// <returns>The problem, unchanged when moves might help, when it could not be worked out, and when it is no seat shortage or already known to be a small course.</returns>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    public static RouteProblem CheckAllMoves(AccessInputs now, RouteProblem problem, IReadOnlyList<AccessWatch> watches)
    {
        ArgumentNullException.ThrowIfNull(now);
        ArgumentNullException.ThrowIfNull(problem);
        ArgumentNullException.ThrowIfNull(watches);
        if (!CanBeEased(problem) || OptionReach.OwnShortage(now, watches, problem) is not { } shortage) return problem;

        var freed = Spot.Lay(now, TimedCandidates(now, shortage.Members).Select(Spot.FreedCopy).ToList());
        if (SeatCheck.MostSeatedTogether(freed, shortage.Members, shortage.Seeds, out _) is not { } most || most.Seated > shortage.Now.Seated)
            return problem;
        return problem with { Remedy = SeatRemedy.NoMove, Options = [], SmallPartIds = SmallParts(now, shortage.Members) };
    }

    /// <summary>
    /// Frees the sections one by one and keeps as options those that could seat more students: the problem's own options
    /// first, and only when none of them helps every other section of the short watches. Slow: call it off the UI thread.
    /// </summary>
    /// <param name="now">The timetable now.</param>
    /// <param name="problem">The problem, after <see cref="CheckAllMoves"/>.</param>
    /// <param name="watches">Every watch on.</param>
    /// <param name="cancel">Looked at before each section; once cancelled the problem comes back unchanged (no exception).</param>
    /// <returns>
    /// The problem as <see cref="SeatRemedy.SomeMoves"/> with only the options that help, or as <see cref="SeatRemedy.NoSingleMove"/>
    /// without options; unchanged when it could not be worked out for every section.
    /// </returns>
    /// <exception cref="ArgumentNullException">An argument but <paramref name="cancel"/> is null.</exception>
    public static RouteProblem CheckSingleMoves(AccessInputs now, RouteProblem problem, IReadOnlyList<AccessWatch> watches,
        CancellationToken cancel = default)
    {
        ArgumentNullException.ThrowIfNull(now);
        ArgumentNullException.ThrowIfNull(problem);
        ArgumentNullException.ThrowIfNull(watches);
        if (!CanBeEased(problem) || OptionReach.OwnShortage(now, watches, problem) is not { } shortage) return problem;

        var others = TimedCandidates(now, shortage.Members).Select(s => s.Id).Except(problem.Options, StringComparer.Ordinal);
        foreach (var ids in new[] { problem.Options, others.ToList() })
        {
            var helping = new List<string>();
            foreach (var id in ids)
            {
                if (cancel.IsCancellationRequested) return problem;
                if (OptionReach.SeatedWithFree(now, shortage, id) is not { } seated) return problem;
                if (seated.Seated > shortage.Now.Seated) helping.Add(id);
            }
            if (helping.Count > 0) return problem with { Remedy = SeatRemedy.SomeMoves, Options = helping };
        }
        return problem with { Remedy = SeatRemedy.NoSingleMove, Options = [] };
    }

    /// <summary>Whether it is still open if moves can ease the problem: a seat shortage not yet known to be a course that is too small.</summary>
    /// <param name="problem">The problem.</param>
    /// <returns><c>true</c> when it is worth looking.</returns>
    public static bool CanBeEased(RouteProblem problem) =>
        problem is { Kind: RouteProblemKind.SeatShortage, Remedy: SeatRemedy.NotKnown } && problem.Cause != ShortCause.CourseSmaller;

    /// <summary>The watches' candidate sections with a time, each once.</summary>
    private static List<Section> TimedCandidates(AccessInputs now, IReadOnlyList<AccessWatch> members) =>
        members.SelectMany(w => WatchSearch.Of(now, w).Candidates).DistinctBy(s => s.Id).Where(WatchSearch.HasTime).ToList();

    /// <summary>
    /// The sections of the course parts that have fewer seats, all sections together, than the watches needing the part
    /// have students. Only the seats those watches may take count (<see cref="SeatSplit.SeatsForAny"/>): seats held for
    /// other students are not theirs.
    /// </summary>
    /// <returns>Their ids, part by part; empty when no part is too small by itself. A part with an uncapped section never is.</returns>
    private static IReadOnlyList<string> SmallParts(AccessInputs now, IReadOnlyList<AccessWatch> members)
    {
        var ids = members.Select(w => w.TagId).ToList();
        return members.SelectMany(w => WatchSearch.Of(now, w).Groups.Select(g => (Watch: w, Group: g)))
            .GroupBy(x => new PartKey(x.Group.CourseId, x.Group.ComponentTypeId))
            .Select(part => (Students: part.Sum(x => x.Watch.Students ?? 0),
                Sections: part.SelectMany(x => x.Group.Candidates).DistinctBy(s => s.Id).ToList()))
            .Select(part => (part.Students, part.Sections, Splits: part.Sections.Select(s => SeatSplit.Of(now, s)).ToList()))
            .Where(part => part.Splits.All(x => x is not null) && part.Splits.Sum(x => x!.SeatsForAny(ids)) < part.Students)
            .SelectMany(part => part.Sections.Select(s => s.Id)).ToList();
    }
}
