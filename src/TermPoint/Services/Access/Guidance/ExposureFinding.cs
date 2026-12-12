namespace TermPoint.Services.Access.Guidance;

/// <summary>
/// One exposure risk note, the one note type of both kinds. <b>From outside the watch</b> (see
/// <see cref="OutsideExposureFinder"/>): the sections a watch cannot do without in one course part, which other
/// watches' students have other options besides, so they may take those seats first. <b>Inside the watch</b> (see
/// <see cref="InsideExposure"/>, made by <see cref="FromInside"/>; <see cref="Inside"/> is <c>true</c>): the sections
/// some of the watch's own sections depend on, which the students of other sections of the same watch can also take.
/// A quiet note, never harm. Immutable; pure data (no sentences: wording is built elsewhere).
/// </summary>
/// <param name="WatchId">The watch that depends on the sections.</param>
/// <param name="CourseId">The course of the part.</param>
/// <param name="ComponentTypeId">The part's component type id; null for a course with at most one component.</param>
/// <param name="SectionIds">The watch's usable sections of the part (the ones it depends on), ordinal sorted.</param>
/// <param name="ExposedToWatchIds">The other watches whose students could take those seats and have other options, ordinal sorted.</param>
/// <param name="BySeats"><c>true</c> when the seat rule decided (the watch's size against the seats); <c>false</c> when the watch has a single usable section.</param>
/// <param name="ExposedToOutsideStudents"><c>true</c> when the part has outside students (from no watch) who could take a section the watch does not use, and so crowd its seats; only for a counted sized watch decided by seats.</param>
/// <param name="NeededByIds">Inside exposures only (else null): the watch's sections whose students need <paramref name="SectionIds"/>, in stable section order. Example: ENPH-Y3, "MECH260 T1A is MECH260 101's only discussion": [101].</param>
/// <param name="OpenToIds">Inside exposures only (else null): the watch's own sections whose students can also take <paramref name="SectionIds"/>, in stable section order. Example: ENPH-Y3, "also open to MECH260 102's students": [102].</param>
public sealed record ExposureFinding(
    string WatchId,
    string CourseId,
    string? ComponentTypeId,
    IReadOnlyList<string> SectionIds,
    IReadOnlyList<string> ExposedToWatchIds,
    bool BySeats,
    bool ExposedToOutsideStudents = false,
    IReadOnlyList<string>? NeededByIds = null,
    IReadOnlyList<string>? OpenToIds = null)
{
    /// <summary>
    /// Whether this note is an inside exposure: the sections are open to other students of the same watch
    /// (<see cref="OpenToIds"/> is not empty), not to other watches' students.
    /// </summary>
    public bool Inside => OpenToIds is { Count: > 0 };

    /// <summary>
    /// The note of an inside exposure. Example (ENPH-Y3): "MECH260 T1A is MECH260 101's only discussion, also open to
    /// MECH260 102's students" gives SectionIds [T1A], NeededByIds [101], OpenToIds [102]. The offered part is the
    /// note's course part, the options are the sections depended on; nobody outside the watch is named and the seat
    /// rule did not decide it.
    /// </summary>
    /// <param name="watchId">The watch the exposure is inside.</param>
    /// <param name="x">The inside exposure.</param>
    /// <returns>The note.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="watchId"/> or <paramref name="x"/> is null.</exception>
    internal static ExposureFinding FromInside(string watchId, InsideExposure x)
    {
        ArgumentNullException.ThrowIfNull(watchId);
        ArgumentNullException.ThrowIfNull(x);
        return new ExposureFinding(watchId, x.Offered.CourseId, x.Offered.ComponentTypeId, x.OptionIds, [],
            BySeats: false, ExposedToOutsideStudents: false, NeededByIds: x.GroupIds, OpenToIds: x.OutsiderIds);
    }

    /// <summary>
    /// Whether two findings are the same note: the same watch, course part and sections (the sections that identify a
    /// note; who is exposed may change without it being a new note).
    /// </summary>
    /// <param name="other">The other finding.</param>
    /// <returns><c>true</c> when watch, course, component and section ids (in order) are all equal, and the needed-by and open-to ids (in order; null equals empty) too.</returns>
    public bool SameNoteAs(ExposureFinding other)
    {
        ArgumentNullException.ThrowIfNull(other);
        return WatchId == other.WatchId && CourseId == other.CourseId && ComponentTypeId == other.ComponentTypeId
            && SectionIds.SequenceEqual(other.SectionIds)
            && (NeededByIds ?? []).SequenceEqual(other.NeededByIds ?? [])
            && (OpenToIds ?? []).SequenceEqual(other.OpenToIds ?? []);
    }

    /// <summary>Whether two findings agree in every field (lists in order); used to check a promised note against what happened.</summary>
    /// <param name="other">The other finding.</param>
    /// <returns><c>true</c> when every field is equal (the needed-by and open-to lists in order, null equal to empty).</returns>
    internal bool SameAs(ExposureFinding other) =>
        SameNoteAs(other) && BySeats == other.BySeats && ExposedToOutsideStudents == other.ExposedToOutsideStudents
        && ExposedToWatchIds.SequenceEqual(other.ExposedToWatchIds);
}
