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

    /// <summary>Adds the estimate (<see cref="WatchHosted.Room"/>) to the figures of the watches with no capacities.</summary>
    /// <param name="inputs">The timetable the figures are for.</param>
    /// <param name="watches">The watches, at least those of the figures.</param>
    /// <param name="figures">The figures, from <see cref="SeatCheck.MostHosted"/>.</param>
    /// <returns>The figures, in their order.</returns>
    public static IReadOnlyList<WatchHosted> Fill(AccessInputs inputs, IReadOnlyList<AccessWatch> watches, IReadOnlyList<WatchHosted> figures) =>
        figures.Select(h => h.Status == SeatStatus.NoCaps ? h with { Room = Of(inputs, watches.First(w => w.TagId == h.WatchId)) } : h).ToList();

    /// <summary>
    /// The shares of a watch in two timetables, when they can be compared: no capacities, and the same sections in the watch
    /// (the share is of what its own sections could hold, so adding or removing one changes what 100% means). No full slate
    /// counts as no room.
    /// </summary>
    /// <param name="was">The watch's figure before, with its room.</param>
    /// <param name="before">The timetable before.</param>
    /// <param name="now">The watch's figure after, with its room.</param>
    /// <param name="after">The timetable after.</param>
    /// <param name="watch">The watch.</param>
    /// <returns>The two shares; null when they can't be compared or neither timetable has an estimate.</returns>
    public static (double Was, double Now)? Change(WatchHosted was, AccessInputs before, WatchHosted now, AccessInputs after, AccessWatch watch)
    {
        static double? Share(WatchHosted h) => h.Room ?? (h.Status == SeatStatus.NoFullSlate ? 0 : null);
        if (was.Room is null && now.Room is null || Share(was) is not { } a || Share(now) is not { } b) return null;
        var sections = watch.CoveredSections(before).Select(s => s.Id).ToHashSet(StringComparer.Ordinal);
        return sections.SetEquals(watch.CoveredSections(after).Select(s => s.Id)) ? (a, b) : null;
    }

    /// <summary>A share in whole percent: what is shown, so also what counts as a change. Never 0 or 100 for a share that is neither.</summary>
    /// <param name="share">The share, from <see cref="Of"/>.</param>
    /// <returns>The percentage.</returns>
    public static int Percent(double share) => share <= 0 ? 0 : share >= 1 ? 100 : Math.Clamp((int)Math.Round(100 * share), 1, 99);
}
