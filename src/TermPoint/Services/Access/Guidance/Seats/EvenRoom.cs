namespace TermPoint.Services.Access.Guidance;

/// <summary>
/// How much room a watch has when no section's capacity is known: the most students who could have a full slate, as a share
/// of those it could hold if every section could be filled, taking the sections of a course part to be similar in size.
///
/// <para><b>Why.</b> The even-size signup (<see cref="TypicalSignup"/>) gives a section no student can use no share, so the
/// others grow to hold everyone and stranding 3 of 4 discussions changed nothing until the fourth (Greg, 2026-12-29). Here
/// every section of a part, stranded or not, has the same size. It is an estimate: other programs may use the sections this
/// watch can't, so the watch's page says what it assumes.</para>
///
/// <para>Pure and static. It needs the solver, so the browser build has no estimate.</para>
/// </summary>
public static class EvenRoom
{
    /// <summary>The made-up students shared out over each part's sections: divides evenly by any number up to 12, and is large enough for the rest.</summary>
    private const int Students = 27_720;

    /// <summary>The estimate for one watch.</summary>
    /// <param name="inputs">The timetable; it is not changed.</param>
    /// <param name="watch">The watch.</param>
    /// <returns>
    /// The share, above 0 and at most 1; null when a section of the watch has a capacity (real and made-up sizes don't mix),
    /// when the watch has no full slate or can't be checked, or when it could not be worked out.
    /// </returns>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    public static double? Of(AccessInputs inputs, AccessWatch watch)
    {
        ArgumentNullException.ThrowIfNull(inputs);
        ArgumentNullException.ThrowIfNull(watch);
        if (!SeatSolver.Available) return null;
        var search = WatchSearch.Of(inputs, watch);
        if (search.Status != WatchStatus.Checked || search.Candidates.Any(s => inputs.CapOf(s).HasValue) || !search.Search.Exists()) return null;

        var sized = search.Groups.SelectMany(part => part.Candidates.Select(section =>
        {
            var copy = section.Clone();
            copy.Capacity = Students / part.Candidates.Count;
            return copy;
        })).ToList();
        var view = Spot.Lay(inputs, sized);
        if (SeatCheck.MostHosted(view, [watch]).SingleOrDefault() is not { Hosted: { } most and > 0 }) return null;
        // against what the smallest part holds, so neither rounding nor the overage counts as lost room
        var seatsOf = sized.ToDictionary(s => s.Id, s => view.SeatsOf(s) ?? 0, StringComparer.Ordinal);
        int whole = search.Groups.Min(part => part.Candidates.Sum(s => seatsOf[s.Id]));
        return Math.Min(1, (double)most / whole);
    }

    /// <summary>A share in whole percent: what is shown, so also what counts as a change. Never 0 or 100 for a share that is neither.</summary>
    /// <param name="share">The share, from <see cref="Of"/>.</param>
    /// <returns>The percentage.</returns>
    public static int Percent(double share) => share >= 1 ? 100 : Math.Clamp((int)Math.Round(100 * share), 1, 99);
}
