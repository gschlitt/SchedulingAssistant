namespace TermPoint.Services.Access.Guidance;

/// <summary>Why a watch is short of seats on its own (see <see cref="WatchSeats.Cause"/>).</summary>
public enum ShortCause
{
    /// <summary>A course part the watch takes has fewer seats among the watch's candidate sections than the watch has students.</summary>
    CourseSmaller,

    /// <summary>A course part has fewer seats among the sections the watch can actually use (in some full slate) than students; other candidates are stranded.</summary>
    Stranded,

    /// <summary>No single part is too small: the sections the slates pass through together are.</summary>
    Bottleneck,

    /// <summary>A group of watches is short together by more than the sum of what each is short alone (see <see cref="SeatGroup.SharedShort"/>).</summary>
    Shared,
}

/// <summary>A course part with its seats and the watch's students (see <see cref="WatchSeats.CauseParts"/>). Immutable.</summary>
/// <param name="CourseId">The course id.</param>
/// <param name="ComponentTypeId">The part's component type id; null for a course with at most one component.</param>
/// <param name="Seats">The whole seats of the sections concerned (see <see cref="WatchSeats.CauseParts"/>).</param>
/// <param name="Students">The watch's students.</param>
public sealed record PartSeats(string CourseId, string? ComponentTypeId, int Seats, int Students);

/// <summary>
/// A section's price in a seat program: how much one seat there is worth to the shortfall (see <see cref="WatchSeats.Limits"/>
/// for exactly what a price promises). Immutable.
/// </summary>
/// <param name="SectionId">The section.</param>
/// <param name="Price">The price, above <see cref="SeatFacts.Tolerance"/> and at most 1.</param>
public sealed record SectionPrice(string SectionId, double Price);

/// <summary>
/// The seat facts of one sized watch. Immutable; pure data.
/// </summary>
/// <param name="WatchId">The watch's tag id.</param>
/// <param name="Status">Whether the watch is counted, and if not why not.</param>
/// <param name="Students">The watch's number of students.</param>
/// <param name="AloneShort">
/// The fewest extra seats (summed over sections; may be fractional) so that this watch's students could all be seated,
/// with no other sized watch present (outside students always fit: see <see cref="SeatCheck"/>). 0 when not counted.
/// </param>
/// <param name="Cause">Why <see cref="AloneShort"/> is above 0 (null when it is not).</param>
/// <param name="CauseParts">For <see cref="ShortCause.CourseSmaller"/>: the parts whose candidates hold too few; for <see cref="ShortCause.Stranded"/>: the parts whose usable sections hold too few. Empty otherwise.</param>
/// <param name="StrandedIds">For <see cref="ShortCause.Stranded"/>: the candidate sections, in those parts, that are in no full slate; ordinal sorted. Empty otherwise.</param>
/// <param name="CauseSectionIds">For <see cref="ShortCause.CourseSmaller"/>: the watch's candidate sections in the cause parts; for <see cref="ShortCause.Stranded"/>: its usable sections in those parts; for <see cref="ShortCause.Bottleneck"/>: the sections that need extra seats in its best seating alone (one best seating of possibly several, the same for the same timetable). Ordinal sorted; empty otherwise.</param>
/// <param name="GroupId">The id of the <see cref="SeatGroup"/> the watch is in; null when not counted.</param>
/// <param name="LimitList">The limiting sections (see <see cref="Limits"/>); null for none.</param>
public sealed record WatchSeats(
    string WatchId,
    SeatStatus Status,
    int Students,
    double AloneShort,
    ShortCause? Cause,
    IReadOnlyList<PartSeats> CauseParts,
    IReadOnlyList<string> StrandedIds,
    string? GroupId,
    IReadOnlyList<string>? CauseSectionIds = null,
    IReadOnlyList<SectionPrice>? LimitList = null)
{
    /// <summary>The sections of the cause parts (see the constructor's <c>CauseSectionIds</c>); empty when there are none.</summary>
    public IReadOnlyList<string> CauseSections => CauseSectionIds ?? [];

    /// <summary>
    /// The limiting sections of the watch's seat program alone: the capped sections whose price is above
    /// <see cref="SeatFacts.Tolerance"/>, ordinal by section id. Empty unless the watch is counted and short alone
    /// (<see cref="AloneShort"/> above the tolerance). What a price promises is exactly what linear programming duality
    /// guarantees, no more: a section with no price is one where extra seats would not reduce the shortfall at all; a
    /// section with price p would lose at least p seats' worth of shortfall to one seat fewer (the shortfall rises by at
    /// least p), and one seat more there saves at most p. "Limiting" means price above 0: seats added anywhere else cannot
    /// help. Like the named short sections, the prices can differ between equally good seatings; they are the same for
    /// the same timetable because the programs start from the same seeds on a route (see <see cref="SeatSeeds"/>).
    /// </summary>
    public IReadOnlyList<SectionPrice> Limits => LimitList ?? [];
}

/// <summary>A section that is short of seats when a group's watches are seated together. Immutable.</summary>
/// <param name="SectionId">The section.</param>
/// <param name="Extra">The extra seats the section needs in the group's best seating (may be fractional).</param>
/// <param name="WatchIds">The group's watches whose slates use the section, ordinal sorted.</param>
public sealed record SectionShort(string SectionId, double Extra, IReadOnlyList<string> WatchIds);

/// <summary>
/// Counted watches that share a course part, seated together. Immutable; pure data.
/// </summary>
/// <param name="GroupId">The group's id: its smallest watch id (ordinal).</param>
/// <param name="WatchIds">The group's counted watches, ordinal sorted.</param>
/// <param name="TogetherShort">The fewest extra seats so every watch of the group can be seated at once (outside students always fit: see <see cref="SeatCheck"/>).</param>
/// <param name="SharedShort">How much of <see cref="TogetherShort"/> comes from sharing: <see cref="TogetherShort"/> less the sum of the watches' alone shortages, never below 0.</param>
/// <param name="ShortSections">The sections that need extra seats in the best joint seating, ordinal by section id.</param>
/// <param name="LimitList">The limiting sections (see <see cref="Limits"/>); null for none.</param>
public sealed record SeatGroup(
    string GroupId,
    IReadOnlyList<string> WatchIds,
    double TogetherShort,
    double SharedShort,
    IReadOnlyList<SectionShort> ShortSections,
    IReadOnlyList<SectionPrice>? LimitList = null)
{
    /// <summary>
    /// The limiting sections of the group's joint seat program: the capped sections whose price is above
    /// <see cref="SeatFacts.Tolerance"/>, ordinal by section id. Empty unless <see cref="TogetherShort"/> is above the
    /// tolerance. The meaning is that of <see cref="WatchSeats.Limits"/>, for the group's shortfall.
    /// </summary>
    public IReadOnlyList<SectionPrice> Limits => LimitList ?? [];
}

/// <summary>The most of a sized watch's students that can be seated (<see cref="SeatCheck.MostSeated"/>). Immutable.</summary>
/// <param name="WatchId">The watch's tag id.</param>
/// <param name="Students">The watch's number of students.</param>
/// <param name="Seated">
/// The most that can be seated, whole students, at most <paramref name="Students"/>; 0 for a watch with no full slate;
/// null when not worked out (no caps, not checked, no solver, or the solver failed: see <paramref name="Status"/>).
/// </param>
/// <param name="Status">Whether the watch was counted, and if not why not.</param>
public sealed record WatchSeated(string WatchId, int Students, int? Seated, SeatStatus Status);

/// <summary>How many of some students can have a seat, each in a full slate (<see cref="SeatCheck.MostSeatedTogether"/>). Immutable.</summary>
/// <param name="Seated">The most that can be seated, whole students, at most <paramref name="Students"/>.</param>
/// <param name="Students">The students: a watch's number, or several watches' numbers added up.</param>
public sealed record StudentsSeated(int Seated, int Students)
{
    /// <summary>The students left without a seat.</summary>
    public int Unseated => Students - Seated;
}

/// <summary>The most students a watch's sections can hold (<see cref="SeatCheck.MostHosted"/>). Immutable.</summary>
/// <param name="WatchId">The watch's tag id.</param>
/// <param name="Hosted">The most students, whole; 0 with no full slate; null when there is no limit or it was not worked out.</param>
/// <param name="Status">Whether the watch could be counted, and if not why not.</param>
/// <param name="Unlimited">True when some full slate has no capped section at all (or no candidate has a cap): no limit.</param>
/// <param name="WithOthers">
/// The most students the watch can hold while every watch it is linked to still seats its number of students (its
/// minimum), or, when they can't (<paramref name="OthersShort"/>), as many of those students in all as they can; at most
/// <paramref name="Hosted"/>. Null when no linked watch has a number or can seat anyone, or when it was not worked out. Two watches' figures are not reachable together: each
/// leaves the other only its minimum. Only <see cref="SeatCheck.MostHostedWithOthers"/> fills it.
/// </param>
/// <param name="OthersShort">
/// The linked watches that can't seat their numbers even with no student of this watch: those that can't alone, or,
/// when each can alone, all of the linked watches (they can't together). Null when there are none.
/// </param>
public sealed record WatchHosted(string WatchId, int? Hosted, SeatStatus Status, bool Unlimited,
    int? WithOthers = null, IReadOnlyList<string>? OthersShort = null)
{
    /// <summary>With no capacities, the share of its students the watch has room for; filled by <see cref="EvenRoom.Fill"/>, null otherwise.</summary>
    public double? Room { get; init; }
}

/// <summary>Students from outside every counted watch who take seats in one course part. Immutable.</summary>
/// <param name="CourseId">The course id.</param>
/// <param name="ComponentTypeId">The part's component type id; null for a course with at most one component.</param>
/// <param name="Students">The outside students (the part's caps less the counted watches' students; see <see cref="SeatCheck"/>).</param>
/// <param name="SectionIds">Every section of the part, ordinal sorted: they may take any of them.</param>
public sealed record OutsideDemand(string CourseId, string? ComponentTypeId, int Students, IReadOnlyList<string> SectionIds);

/// <summary>
/// What the seat check found for one timetable (see <see cref="SeatCheck.Check(AccessInputs, IReadOnlyList{AccessWatch})"/>).
/// Immutable; pure data (no sentences).
/// </summary>
/// <param name="Watches">Every sized watch, ordinal by id, counted or not.</param>
/// <param name="Groups">The groups of counted watches, ordered by id.</param>
/// <param name="Outside">The parts with outside students, ordinal by course id then component id (null first).</param>
public sealed record SeatFacts(
    IReadOnlyList<WatchSeats> Watches,
    IReadOnlyList<SeatGroup> Groups,
    IReadOnlyList<OutsideDemand> Outside)
{
    /// <summary>The slack under which a shortfall counts as zero (the solver's rounding noise).</summary>
    public const double Tolerance = 1e-6;

    /// <summary>
    /// A shortfall as whole seats, the way shortfalls are shown and compared: rounded up, ignoring solver noise.
    /// </summary>
    /// <param name="extra">A shortfall from this class's records.</param>
    /// <returns>The whole seats, never below 0.</returns>
    public static int Whole(double extra) => Math.Max(0, (int)Math.Ceiling(extra - Tolerance));
}
