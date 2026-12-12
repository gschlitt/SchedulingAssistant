namespace TermPoint.Services.Access.Guidance;

/// <summary>
/// What seats, signups and exposure say about one timetable: the seat check, the typical signup of every ticked
/// watch and the exposure notes, all worked out over the same watches from one <see cref="SeatModel"/>. Immutable;
/// pure data. Two states are compared by <see cref="SeatHarm"/>.
/// </summary>
/// <param name="Seats">The seat check (<see cref="SeatCheck"/>).</param>
/// <param name="Signups">One record per ticked watch, ordered by watch id (<see cref="TypicalSignup"/>).</param>
/// <param name="Exposures">The exposure notes (<see cref="OutsideExposureFinder"/>).</param>
public sealed record SeatState(
    SeatFacts Seats,
    IReadOnlyList<SignupRisk> Signups,
    IReadOnlyList<ExposureFinding> Exposures)
{
    /// <summary>
    /// Works out the state of a timetable. Builds the seat model once and runs the seat check, the typical signup and
    /// the exposure finder from it. Never throws for a missing or failing solver (the watches get a status instead).
    /// </summary>
    /// <param name="inputs">The timetable, with its seat rules.</param>
    /// <param name="watches">Every watch of the route, in a fixed order: every state of one route is worked out over the same list so they can be compared.</param>
    /// <param name="memo">Work shared with other states of the same press; null computes everything.</param>
    /// <returns>The state.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="inputs"/> or <paramref name="watches"/> is null.</exception>
    public static SeatState Of(AccessInputs inputs, IReadOnlyList<AccessWatch> watches, SeatMemo? memo = null) =>
        Of(inputs, watches, memo, SeatModel.DefaultMaxWeeks);

    /// <summary>
    /// Works out the state with a lower limit on the full slates a counted watch may have (for tests).
    /// </summary>
    /// <param name="inputs">The timetable, with its seat rules.</param>
    /// <param name="watches">Every watch of the route.</param>
    /// <param name="memo">Work shared with other states of the same press; null computes everything.</param>
    /// <param name="maxWeeks">The most full slates a counted watch may have.</param>
    /// <returns>The state.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="inputs"/> or <paramref name="watches"/> is null.</exception>
    internal static SeatState Of(AccessInputs inputs, IReadOnlyList<AccessWatch> watches, SeatMemo? memo, int maxWeeks)
    {
        ArgumentNullException.ThrowIfNull(inputs);
        ArgumentNullException.ThrowIfNull(watches);
        var model = SeatModel.Build(inputs, watches, maxWeeks);
        return new SeatState(
            SeatCheck.Check(model, memo),
            TypicalSignup.Run(inputs, watches, model, TypicalSignup.Runs, memo),
            OutsideExposureFinder.Find(inputs, watches, model));
    }

    /// <summary>Whether a watch's students are counted in the seat check.</summary>
    /// <param name="watchId">The watch's tag id.</param>
    /// <returns><c>true</c> when the watch has a size and status <see cref="SeatStatus.Counted"/>.</returns>
    public bool IsCounted(string watchId) => SeatsOf(watchId)?.Status == SeatStatus.Counted;

    /// <summary>The seat facts of a sized watch.</summary>
    /// <param name="watchId">The watch's tag id.</param>
    /// <returns>The facts; null when the watch has no size.</returns>
    public WatchSeats? SeatsOf(string watchId) => Seats.Watches.FirstOrDefault(w => w.WatchId == watchId);

    /// <summary>The seat group a counted watch is in.</summary>
    /// <param name="watchId">The watch's tag id.</param>
    /// <returns>The group; null when the watch is not counted.</returns>
    public SeatGroup? GroupOf(string watchId) =>
        SeatsOf(watchId)?.GroupId is { } id ? Seats.Groups.FirstOrDefault(g => g.GroupId == id) : null;

    /// <summary>The typical signup of a ticked watch.</summary>
    /// <param name="watchId">The watch's tag id.</param>
    /// <returns>The record; null when the watch is not ticked.</returns>
    public SignupRisk? SignupOf(string watchId) => Signups.FirstOrDefault(r => r.WatchId == watchId);
}
