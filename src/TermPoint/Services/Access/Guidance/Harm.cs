namespace TermPoint.Services.Access.Guidance;

/// <summary>The kinds of harm a timetable can do to a watch or to an instructor or room.</summary>
public enum HarmKind
{
    /// <summary>The watch had a full slate and now has none.</summary>
    NoFullSlate,

    /// <summary>A section is stranded: in no full slate.</summary>
    Stranded,

    /// <summary>The watch needs more moves to get a full slate than it did.</summary>
    MoreMoves,

    /// <summary>A section is stranded under every fewest-move fix.</summary>
    EveryFixStranded,

    /// <summary>A part's sections reach too few of another part's.</summary>
    Narrowing,

    /// <summary>An instructor is in two places at once.</summary>
    InstructorClash,

    /// <summary>A room is used twice at once.</summary>
    RoomClash,

    /// <summary>A watch counted in seats is short of seats by at least one more whole seat than it was (alone, or shared with other watches).</summary>
    SeatShortage,

    /// <summary>A typical signup leaves more of a ticked watch's students without a full slate.</summary>
    RegistrationRisk,
}

/// <summary>What a harm's figures stand on (see <see cref="Harm.Basis"/>).</summary>
public enum GuidanceBasis
{
    /// <summary>Certain from the times alone.</summary>
    Times,

    /// <summary>Counted in seats: the watch's students against the sections' seats.</summary>
    Seats,

    /// <summary>Assumes sister sections are similar in size.</summary>
    EvenShares,
}

/// <summary>One harm. Immutable; pure data (no sentences: wording is built elsewhere).</summary>
/// <param name="Kind">What kind of harm.</param>
/// <param name="WatchId">The watch harmed; null for clashes.</param>
/// <param name="SectionIds">Stranded and EveryFixStranded: the sections; clashes: the two sections; Narrowing: its S.</param>
/// <param name="Narrowing">The finding, for <see cref="HarmKind.Narrowing"/>.</param>
/// <param name="ResourceId">The instructor or room id of a clash.</param>
/// <param name="MovesWas">For <see cref="HarmKind.MoreMoves"/>: the moves needed before.</param>
/// <param name="MovesNow">For <see cref="HarmKind.MoreMoves"/>: the moves needed now.</param>
/// <param name="Basis">What the harm stands on: times, seats, or an even-share assumption.</param>
/// <param name="Cause">For <see cref="HarmKind.SeatShortage"/>: why the watch is short (<see cref="ShortCause.Shared"/> for a group's shortage).</param>
/// <param name="SeatsWas">For <see cref="HarmKind.SeatShortage"/>: the whole seats short before.</param>
/// <param name="SeatsNow">For <see cref="HarmKind.SeatShortage"/>: the whole seats short now.</param>
/// <param name="WithWatchIds">For a shared <see cref="HarmKind.SeatShortage"/>: the other watches of the group (<see cref="WatchId"/> is the group's id, one of its watches).</param>
/// <param name="RiskWas">For <see cref="HarmKind.RegistrationRisk"/>: the typical signup's mean number left out before.</param>
/// <param name="RiskNow">For <see cref="HarmKind.RegistrationRisk"/>: the mean number left out now.</param>
/// <param name="Cohort">For <see cref="HarmKind.RegistrationRisk"/>: the students the figures are out of.</param>
public sealed record Harm(
    HarmKind Kind,
    string? WatchId,
    IReadOnlyList<string> SectionIds,
    NarrowingFinding? Narrowing = null,
    string? ResourceId = null,
    int? MovesWas = null,
    int? MovesNow = null,
    GuidanceBasis Basis = GuidanceBasis.Times,
    ShortCause? Cause = null,
    int? SeatsWas = null,
    int? SeatsNow = null,
    IReadOnlyList<string>? WithWatchIds = null,
    double? RiskWas = null,
    double? RiskNow = null,
    int? Cohort = null)
{
    /// <summary>
    /// For <see cref="HarmKind.SeatShortage"/>: how many students of the watches it names can have a seat now. Only for
    /// showing (Greg, 2026-12-27: students, as in the problem list): what counts as harm is judged in whole seats, so
    /// this is no part of <see cref="SameAs"/>. Null when it was not worked out.
    /// </summary>
    public StudentsSeated? Seated { get; init; }

    /// <summary>For <see cref="HarmKind.SeatShortage"/>: the students of the same watches that could have a seat before; null when it was not worked out.</summary>
    public int? SeatedWas { get; init; }

    /// <summary>How close two narrowing shortfalls must be to be the same finding.</summary>
    private const double ShortfallTolerance = 1e-9;

    /// <summary>
    /// Whether two harms are the same, field by field: kind, watch, section ids in order, resource and moves; a
    /// narrowing finding by every field, its shortfall within a tiny tolerance; and the seat and risk fields (lists in
    /// order, risk figures within a tiny tolerance). Used to check a promised verdict
    /// against what happened, where harms are compared as a multiset.
    /// </summary>
    /// <param name="other">The other harm.</param>
    /// <returns><c>true</c> when they are the same harm.</returns>
    internal bool SameAs(Harm other)
    {
        ArgumentNullException.ThrowIfNull(other);
        if (Kind != other.Kind || WatchId != other.WatchId || ResourceId != other.ResourceId
            || MovesWas != other.MovesWas || MovesNow != other.MovesNow
            || Basis != other.Basis || Cause != other.Cause || SeatsWas != other.SeatsWas || SeatsNow != other.SeatsNow
            || Cohort != other.Cohort || !SameFigure(RiskWas, other.RiskWas) || !SameFigure(RiskNow, other.RiskNow)
            || !SameIds(WithWatchIds, other.WithWatchIds)
            || !SectionIds.SequenceEqual(other.SectionIds)) return false;
        if (Narrowing is null || other.Narrowing is null) return Narrowing is null && other.Narrowing is null;
        var a = Narrowing;
        var b = other.Narrowing;
        return a.Narrowed == b.Narrowed && a.Reached == b.Reached
            && a.SisterCount == b.SisterCount && a.ReachedPartSize == b.ReachedPartSize && a.Seats == b.Seats
            && a.SectionIds.SequenceEqual(b.SectionIds) && a.ReachIds.SequenceEqual(b.ReachIds)
            && a.OutOfReachIds.SequenceEqual(b.OutOfReachIds)
            && Math.Abs(a.Shortfall - b.Shortfall) <= ShortfallTolerance;
    }

    /// <summary>Whether two optional figures are the same: both absent, or both present and within the tolerance.</summary>
    private static bool SameFigure(double? a, double? b) =>
        a.HasValue == b.HasValue && (!a.HasValue || Math.Abs(a.Value - b!.Value) <= ShortfallTolerance);

    /// <summary>Whether two optional id lists are the same in order (null is the same as empty).</summary>
    private static bool SameIds(IReadOnlyList<string>? a, IReadOnlyList<string>? b) =>
        (a ?? []).SequenceEqual(b ?? []);
}
