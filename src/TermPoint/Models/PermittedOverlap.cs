namespace TermPoint.Models;

/// <summary>
/// One entry of <see cref="Section.PermittedOverlaps"/>: another section of the same semester that overlaps this one
/// but that students are allowed to take together with it (a lecture and the lab that always runs alongside it), so
/// the pair does not count as a conflict in access watches.
/// <para>
/// A permit is always stored on both sections, each naming the other; a pair counts as permitted only when both list
/// each other (<see cref="TermPoint.Services.Access.OverlapPermits.Allows"/>), so a half-written pair never hides a conflict. The other
/// section is named by its ID, which survives renaming its section code; Copy Semester carries permits into the new
/// semester by translating old IDs to the copies' IDs (Greg, 2026-12-02: by ID, remapped).
/// </para>
/// A record nested inside a section's JSON, so it derives from <see cref="PersistedRecord"/>: fields a newer version
/// adds survive a round trip through this one.
/// </summary>
public class PermittedOverlap : PersistedRecord
{
    /// <summary>The ID of the other section, in the same semester.</summary>
    public string SectionId { get; set; } = string.Empty;
}
