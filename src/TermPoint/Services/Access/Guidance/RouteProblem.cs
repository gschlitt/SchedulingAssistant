using TermPoint.Models;

namespace TermPoint.Services.Access.Guidance;

/// <summary>The kinds of problem a route can start from or arrive at.</summary>
public enum RouteProblemKind
{
    /// <summary>The user said "I need to move this".</summary>
    Declared,

    /// <summary>A watch has no full slate.</summary>
    NoFullSlate,

    /// <summary>A section is stranded.</summary>
    Stranded,

    /// <summary>A section is stranded under every fewest-move fix.</summary>
    EveryFixStranded,

    /// <summary>A part's sections reach too few of another part's.</summary>
    Narrowed,

    /// <summary>A watch is worse than at the start of the route.</summary>
    WorseThanStart,

    /// <summary>A watch counted in seats is short of seats (alone or together with other watches); replaces Narrowed for such a watch.</summary>
    SeatShortage,

    /// <summary>
    /// Students who choose their own sections could fill the wrong ones and leave others without a full slate, though
    /// everyone could have a seat (<see cref="RegistrationRiskFinder"/>). Found apart from <see cref="WatchProblems"/>
    /// (signups are slow) and has no options yet, so no route starts from it.
    /// </summary>
    RegistrationRisk,

    /// <summary>
    /// Sections no student of the watch can use (or only too few can) leave it less room than its sections could give: in
    /// students (<see cref="LostSeats"/>), or as a share with no capacities known (<see cref="EvenRoom"/>). It has no options: the stranded sections' own problems offer the moves.
    /// </summary>
    FewerSeats,
}

/// <summary>One problem on a route. Immutable; pure data.</summary>
/// <param name="Kind">What kind of problem.</param>
/// <param name="WatchId">The watch; null for <see cref="RouteProblemKind.Declared"/>.</param>
/// <param name="SectionIds">Declared: the section; Stranded and EveryFixStranded: the section; Narrowed: S; SeatShortage: the sections that matter for the cause (see <see cref="WatchProblems.Of(AccessInputs, AccessWatch, SeatState, IReadOnlyList{AccessWatch}?)"/>).</param>
/// <param name="Options">The sections whose move could fix it (never a section with no meetings). For <see cref="RouteProblemKind.WorseThanStart"/> they are worked out when first read, which can take long (see <see cref="RouteAnalysis.Of"/>).</param>
/// <param name="Day">Declared: the ruled-out day (stored day, 1 = Monday).</param>
/// <param name="StartMinutes">Declared: the ruled-out start, in minutes from midnight.</param>
/// <param name="Narrowing">The finding, for <see cref="RouteProblemKind.Narrowed"/>.</param>
/// <param name="MovesNeeded">
/// For <see cref="RouteProblemKind.NoFullSlate"/>: the moves the watch needed when the problem was found; null means
/// more than <see cref="WatchFacts.MaxMoves"/> (or none can work). The problem is fixed once the watch needs fewer.
/// </param>
/// <param name="Cause">For <see cref="RouteProblemKind.SeatShortage"/>: why the watch is short (see <see cref="ShortCause"/>).</param>
/// <param name="WithWatchIds">For a <see cref="ShortCause.Shared"/> shortage: the other watches of the group, ordinal sorted.</param>
/// <param name="Registration">For <see cref="RouteProblemKind.RegistrationRisk"/>: how many students, and why.</param>
/// <param name="AlsoFix">
/// For <see cref="RouteProblemKind.Declared"/>: the problems of the section at the start the user ticked to fix too
/// (from <see cref="RouteStart.SectionProblems"/>; see <see cref="RouteStart.WithAlsoFix"/>). Null or empty: the move
/// only has to leave the time and make nothing worse.
/// </param>
public sealed record RouteProblem(
    RouteProblemKind Kind,
    string? WatchId,
    IReadOnlyList<string> SectionIds,
    IReadOnlyList<string> Options,
    int? Day = null,
    int? StartMinutes = null,
    NarrowingFinding? Narrowing = null,
    int? MovesNeeded = null,
    ShortCause? Cause = null,
    IReadOnlyList<string>? WithWatchIds = null,
    IReadOnlyList<RouteProblem>? AlsoFix = null,
    RegistrationRisk? Registration = null)
{
    /// <summary>For <see cref="RouteProblemKind.SeatShortage"/>: whether moves can ease it (<see cref="SeatRemedies"/>).</summary>
    public SeatRemedy Remedy { get; init; }

    /// <summary>For a shortage no move can ease: the sections of the course parts that have too few seats; empty when no part is too small by itself.</summary>
    public IReadOnlyList<string> SmallPartIds { get; init; } = [];

    /// <summary>For <see cref="RouteProblemKind.FewerSeats"/>: the share of its students the watch has room for (<see cref="EvenRoom.Of"/>).</summary>
    public double? Room { get; init; }

    /// <summary>For <see cref="RouteProblemKind.FewerSeats"/> with capacities: the students it can and could hold; null without (<see cref="Room"/>).</summary>
    public LostSeats? Lost { get; init; }

    /// <summary>"I need to move this": the meeting's current day and start are ruled out; Options is the section alone.</summary>
    /// <param name="section">The section to move.</param>
    /// <param name="meetingIndex">The index of the meeting the user pressed.</param>
    /// <returns>A <see cref="RouteProblemKind.Declared"/> problem.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="section"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="meetingIndex"/> is not the index of a meeting of the section.</exception>
    public static RouteProblem Declared(Section section, int meetingIndex)
    {
        ArgumentNullException.ThrowIfNull(section);
        if ((uint)meetingIndex >= (uint)section.Schedule.Count)
            throw new ArgumentOutOfRangeException(nameof(meetingIndex), "The section has no meeting with that index.");
        var meeting = section.Schedule[meetingIndex];
        return new RouteProblem(RouteProblemKind.Declared, null, [section.Id], [section.Id], meeting.Day, meeting.StartMinutes);
    }
}
