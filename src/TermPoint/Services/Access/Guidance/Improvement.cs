namespace TermPoint.Services.Access.Guidance;

/// <summary>
/// Whether a timetable is better than another for access ("improved"): the harm comparison run the other way round.
/// Pure and static; works on facts and seat states only. Used by the spot judge and, from scratch, by
/// <see cref="VerdictCheck"/>, so both mean the same thing.
/// </summary>
public static class Improvement
{
    /// <summary>
    /// Whether a watch's facts <paramref name="there"/> are better than <paramref name="now"/>: <see cref="WatchHarm.Since"/>
    /// with <paramref name="there"/> as the baseline finds something in <paramref name="now"/> (so <paramref name="now"/> has
    /// what <paramref name="there"/> does not). Narrowing is dropped when the watch is counted in seats in either state
    /// (a seat shortage replaces it, see <see cref="SeatHarm.DropSeatNarrowing"/>). <see cref="WatchHarm.Since"/> compares
    /// two facts and needs no start of a route, with one exception handled here: when <paramref name="there"/> has no
    /// full slate and <paramref name="now"/> has one, it reports the sections stranded now that were not stranded under
    /// every fix there. That is the route-start rule for harm hidden by a missing slate; read the other way, the
    /// timetable <paramref name="there"/> is the worse one, so it is never an improvement.
    /// </summary>
    /// <param name="there">The watch's facts in the timetable being judged.</param>
    /// <param name="now">The watch's facts in the timetable now.</param>
    /// <param name="seatsThere">The seat state there, or null when no watch of the route is counted in seats.</param>
    /// <param name="seatsNow">The seat state now, or null.</param>
    /// <returns><c>true</c> when the watch is better there than now; false also when either was not checked.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="there"/> or <paramref name="now"/> is null.</exception>
    public static bool InWatch(WatchFacts there, WatchFacts now, SeatState? seatsThere, SeatState? seatsNow) =>
        WatchGains(there, now, seatsThere, seatsNow).Count > 0;

    /// <summary>
    /// What makes a watch better <paramref name="there"/> than <paramref name="now"/> (<see cref="InWatch"/>), as the harms
    /// that going back from there to now would do: a "was" figure is there's, a "now" figure is now's.
    /// </summary>
    /// <param name="there">The watch's facts in the timetable being judged.</param>
    /// <param name="now">The watch's facts in the timetable now.</param>
    /// <param name="seatsThere">The seat state there, or null when no watch of the route is counted in seats.</param>
    /// <param name="seatsNow">The seat state now, or null.</param>
    /// <returns>The harms undone; empty when the watch is no better, or either was not checked.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="there"/> or <paramref name="now"/> is null.</exception>
    public static IReadOnlyList<Harm> WatchGains(WatchFacts there, WatchFacts now, SeatState? seatsThere, SeatState? seatsNow)
    {
        ArgumentNullException.ThrowIfNull(there);
        ArgumentNullException.ThrowIfNull(now);
        if (there.Status == WatchStatus.Checked && now.Status == WatchStatus.Checked && !there.HasFullSlate && now.HasFullSlate)
            return [];
        IReadOnlyList<Harm> harms = WatchHarm.Since(there, now);
        if (seatsThere is not null) harms = SeatHarm.DropSeatNarrowing(harms, seatsThere);
        if (seatsNow is not null) harms = SeatHarm.DropSeatNarrowing(harms, seatsNow);
        return harms;
    }

    /// <summary>Whether the seats are better <paramref name="there"/> than <paramref name="now"/> (<see cref="SeatHarm.Since"/> finds something).</summary>
    /// <param name="there">The seat state of the timetable being judged.</param>
    /// <param name="now">The seat state of the timetable now.</param>
    /// <returns><c>true</c> when a seat shortage or a registration risk is lower there.</returns>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    public static bool InSeats(SeatState there, SeatState now) => SeatHarm.Since(there, now).Count > 0;

    /// <summary>What makes the seats better <paramref name="there"/> than <paramref name="now"/>, as <see cref="WatchGains"/> gives it, with the students seated in both.</summary>
    /// <param name="there">The seat state of the timetable being judged.</param>
    /// <param name="now">The seat state of the timetable now.</param>
    /// <param name="cancel">Stops the comparison of signups (<see cref="TypicalSignup.Compare"/>).</param>
    /// <returns>The seat harms undone; empty when the seats are no better.</returns>
    /// <exception cref="ArgumentNullException">A state is null.</exception>
    /// <exception cref="OperationCanceledException"><paramref name="cancel"/> was cancelled.</exception>
    public static IReadOnlyList<Harm> SeatGains(SeatState there, SeatState now, CancellationToken cancel = default) =>
        SeatHarm.Since(there, now, cancel).Select(h => SeatHarm.WithStudents(h, there, now)).ToList();
}
