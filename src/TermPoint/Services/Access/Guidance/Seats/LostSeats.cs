namespace TermPoint.Services.Access.Guidance;

/// <summary>
/// The seats a watch with section capacities loses to sections its students can't use, or only too few can: what
/// <see cref="EvenRoom"/> estimates without capacities (Greg, 2026-12-29: the page must state the enrolment cost of stranded
/// sections, also when the watch has no Registration Goal or still meets it). Immutable; pure data.
/// </summary>
/// <param name="Hosted">The most students the watch can hold (<see cref="SeatCheck.MostHosted"/>, the figure of its line).</param>
/// <param name="Whole">
/// The students it could hold if every section could be filled: the seats of its smallest course part, stranded sections
/// included; only the seats it may take (<see cref="SeatSplit.SeatsFor"/>: not those held for others).
/// </param>
/// <param name="Goal">Its Registration Goal when it still meets it; null otherwise.</param>
public sealed record LostSeats(int Hosted, int Whole, int? Goal)
{
    /// <summary>The seats one watch loses, with no other watch taking seats.</summary>
    /// <param name="inputs">The timetable, with its seat rules.</param>
    /// <param name="watch">The watch.</param>
    /// <returns>
    /// The figures; null when nothing is lost, when no course part has a capacity on every section (the limit is then not
    /// certain), when the watch has no full slate or can't be checked, and where there is no solver.
    /// </returns>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    public static LostSeats? Of(AccessInputs inputs, AccessWatch watch)
    {
        ArgumentNullException.ThrowIfNull(inputs);
        ArgumentNullException.ThrowIfNull(watch);
        if (!SeatSolver.Available) return null;
        var search = WatchSearch.Of(inputs, watch);
        if (search.Status != WatchStatus.Checked) return null;

        // a part with a section of no known size may hold any number, so it limits nothing
        var limits = search.Groups.Where(part => part.Candidates.Count > 0 && part.Candidates.All(s => inputs.CapOf(s).HasValue))
            .Select(part => part.Candidates.Sum(s => SeatSplit.Of(inputs, s)?.SeatsFor(watch.TagId) ?? 0)).ToList();
        if (limits.Count == 0) return null;
        int whole = limits.Min();
        if (SeatCheck.MostHosted(inputs, [watch]).SingleOrDefault() is not { Status: SeatStatus.Counted, Hosted: { } most } || most >= whole) return null;
        return new LostSeats(most, whole, watch.Students is > 0 and var goal && most >= goal ? goal : null);
    }
}
