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
        Of(inputs, watches, memo, null);

    /// <summary>
    /// Works out the state of a timetable from a route's seeds (see the other overload for the rest).
    /// </summary>
    /// <param name="inputs">The timetable, with its seat rules.</param>
    /// <param name="watches">Every watch of the route, in a fixed order.</param>
    /// <param name="memo">Work shared with other states of the same press; null computes everything.</param>
    /// <param name="seeds">
    /// The route's seeds (<see cref="SeatSeeds"/>): every state of one route is built with the same seeds, and none
    /// without them but the route's start itself, which produces them. Null is the same as no seeds.
    /// </param>
    /// <returns>The state; its <see cref="Seeds"/> are the slates its seat programs ended with.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="inputs"/> or <paramref name="watches"/> is null.</exception>
    internal static SeatState Of(AccessInputs inputs, IReadOnlyList<AccessWatch> watches, SeatMemo? memo, SeatSeeds? seeds)
    {
        var (model, seatsOnly) = SeatsOnly(inputs, watches, memo, seeds);
        return WithSignups(seatsOnly, model, inputs, watches, memo);
    }

    /// <summary>
    /// Works out a timetable's seat state without the typical signups (the slow part, 2 to 5 s a timetable): the seat
    /// check and the exposure notes, from one seat model that is handed back so <see cref="WithSignups"/> can finish
    /// the state later without building the model or solving the seat programs again. The state's
    /// <see cref="Signups"/> are empty and <see cref="SignupsRun"/> is false, so it says nothing about registration risk.
    /// </summary>
    /// <param name="inputs">The timetable, with its seat rules.</param>
    /// <param name="watches">Every watch of the route, in a fixed order.</param>
    /// <param name="memo">Work shared with other states of the same press; null computes everything.</param>
    /// <param name="seeds">The route's seeds (see <see cref="Of(AccessInputs, IReadOnlyList{AccessWatch}, SeatMemo?, SeatSeeds?)"/>).</param>
    /// <returns>The seat model the state was built from, and the seats-only state (its <see cref="Seeds"/> set as <c>Of</c> sets them).</returns>
    /// <exception cref="ArgumentNullException"><paramref name="inputs"/> or <paramref name="watches"/> is null.</exception>
    internal static (SeatModel Model, SeatState State) SeatsOnly(AccessInputs inputs, IReadOnlyList<AccessWatch> watches,
        SeatMemo? memo, SeatSeeds? seeds)
    {
        ArgumentNullException.ThrowIfNull(inputs);
        ArgumentNullException.ThrowIfNull(watches);
        var model = SeatModel.Build(inputs, watches, seeds);
        var check = SeatCheck.Check(model, memo, out var produced);
        var figures = memo ?? new SeatMemo();   // so a state asked about the same watches for many places answers once
        var state = new SeatState(check, [], OutsideExposureFinder.Find(inputs, watches, model))
        {
            Seeds = produced,
            SignupsRun = false,
            MostSeated = ids => SeatCheck.MostSeatedTogether(model, ids, figures),
        };
        return (model, state);
    }

    /// <summary>
    /// Completes a seats-only state (<see cref="SeatsOnly"/>) with the typical signups, from the model it was built from:
    /// the seat check is not run again.
    /// </summary>
    /// <param name="seatsOnly">The seats-only state.</param>
    /// <param name="model">The seat model <see cref="SeatsOnly"/> returned with it.</param>
    /// <param name="inputs">The timetable the state is of.</param>
    /// <param name="watches">The watches the state was worked out over.</param>
    /// <param name="memo">Work shared with other states of the same press; null computes everything.</param>
    /// <returns>The same state with its signups run (<see cref="SignupsRun"/> true); its seeds are kept.</returns>
    /// <exception cref="ArgumentNullException">An argument other than <paramref name="memo"/> is null.</exception>
    internal static SeatState WithSignups(SeatState seatsOnly, SeatModel model, AccessInputs inputs,
        IReadOnlyList<AccessWatch> watches, SeatMemo? memo)
    {
        ArgumentNullException.ThrowIfNull(seatsOnly);
        ArgumentNullException.ThrowIfNull(model);
        return seatsOnly with
        {
            Signups = TypicalSignup.Run(inputs, watches, model, RegistrationTuning.MostRuns, memo),
            SignupsRun = true,
        };
    }

    /// <summary>
    /// Whether the typical signups were run for this state. False for a state made by <see cref="SeatsOnly"/>: its
    /// <see cref="Signups"/> are then empty and say nothing (not "no ticked watch"), so a comparison that reads them
    /// (<see cref="SeatHarm.Unchecked"/>) must not treat the missing records as unchecked watches.
    /// </summary>
    internal bool SignupsRun { get; init; } = true;

    /// <summary>
    /// The slates this state's seat programs ended with (see <see cref="SeatSeeds"/>). Only the state at a route's start
    /// hands them on: <see cref="RouteStart"/> keeps them as the route's seeds and every other state of the route is
    /// built from those, never from its own.
    /// </summary>
    internal SeatSeeds Seeds { get; init; } = SeatSeeds.Empty;

    /// <summary>
    /// How many students of some watches can have a seat in this state, seated together; worked out when asked, since only
    /// a shortage that is shown needs it. Answers null for watches that are not counted, or a state not made from a timetable.
    /// </summary>
    internal Func<IReadOnlyCollection<string>, StudentsSeated?> MostSeated { get; init; } = _ => null;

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
