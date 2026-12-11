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
}

/// <summary>One harm. Immutable; pure data (no sentences: wording is built elsewhere).</summary>
/// <param name="Kind">What kind of harm.</param>
/// <param name="WatchId">The watch harmed; null for clashes.</param>
/// <param name="SectionIds">Stranded and EveryFixStranded: the sections; clashes: the two sections; Narrowing: its S.</param>
/// <param name="Narrowing">The finding, for <see cref="HarmKind.Narrowing"/>.</param>
/// <param name="ResourceId">The instructor or room id of a clash.</param>
/// <param name="MovesWas">For <see cref="HarmKind.MoreMoves"/>: the moves needed before.</param>
/// <param name="MovesNow">For <see cref="HarmKind.MoreMoves"/>: the moves needed now.</param>
public sealed record Harm(
    HarmKind Kind,
    string? WatchId,
    IReadOnlyList<string> SectionIds,
    NarrowingFinding? Narrowing = null,
    string? ResourceId = null,
    int? MovesWas = null,
    int? MovesNow = null)
{
    /// <summary>How close two narrowing shortfalls must be to be the same finding.</summary>
    private const double ShortfallTolerance = 1e-9;

    /// <summary>
    /// Whether two harms are the same, field by field: kind, watch, section ids in order, resource and moves; a
    /// narrowing finding by every field, its shortfall within a tiny tolerance. Used to check a promised verdict
    /// against what happened, where harms are compared as a multiset.
    /// </summary>
    /// <param name="other">The other harm.</param>
    /// <returns><c>true</c> when they are the same harm.</returns>
    internal bool SameAs(Harm other)
    {
        ArgumentNullException.ThrowIfNull(other);
        if (Kind != other.Kind || WatchId != other.WatchId || ResourceId != other.ResourceId
            || MovesWas != other.MovesWas || MovesNow != other.MovesNow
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
}
