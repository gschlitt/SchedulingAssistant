using TermPoint.Models;
using TermPoint.ViewModels.Management;

namespace TermPoint.ViewModels.Access;

/// <summary>
/// The wording of permitted overlaps (<see cref="Section.PermittedOverlaps"/>): the grid menu's "Overlaps with..."
/// item and checklist, the section card's line and hover, and the Access panel's line and hover. Approved wording
/// (Greg, 2026-12-02), recorded in the item notes' "permits" bullets.
/// </summary>
public static partial class AccessText
{
    /// <summary>The grid section menu's item that opens the permitted-overlaps checklist.</summary>
    // approved wording (Greg, 2026-12-02)
    public const string OverlapsWithItemText = "Overlaps with…";

    /// <summary>The heading above the checklist of overlapping sections.</summary>
    // approved wording (Greg, 2026-12-02)
    public const string OverlapsChecklistHeading = "Students may take this with:";

    /// <summary>
    /// The last line of a conflict mark's hover, so the permit can be found where it is needed: shown to writers on the
    /// open watch's marks (the grid menu offers "Overlaps with..." only then), once per hover.
    /// </summary>
    // approved wording (Greg, 2026-12-02)
    public const string PermitHintTip =
        "If students can take these at the same time, right-click either section and choose Overlaps with….";

    /// <summary>The section card's hover on its "Overlaps with ..." line.</summary>
    // approved wording (Greg, 2026-12-02)
    public const string PermittedOverlapCardTip =
        "These sections overlap this one, but students are allowed to take them together, so they don't count as a " +
        "conflict in access watches. Change this by right-clicking the section on the schedule grid while an access " +
        "watch is open.";

    /// <summary>The end of the Access panel line's hover, after the pairs.</summary>
    // approved wording (Greg, 2026-12-02)
    public const string PermittedOverlapsPanelTipEnd = "Change these by right-clicking a section on the schedule grid.";

    /// <summary>
    /// How one section names another in these lines: just the section code when both belong to the same course
    /// ("L1A"), else the other's full heading ("CPEN481 A").
    /// </summary>
    /// <param name="from">The section doing the naming.</param>
    /// <param name="other">The section named.</param>
    /// <param name="courseCode">The calendar code of a course by ID, or null when unknown.</param>
    /// <returns>The name.</returns>
    public static string PermitPartnerName(Section from, Section other, Func<string?, string?> courseCode) =>
        other.CourseId is not null && other.CourseId == from.CourseId
            ? other.SectionCode
            : SectionListItemViewModel.BuildHeading(courseCode(other.CourseId), other.SectionCode);

    /// <summary>The section card's line, e.g. "Overlaps with Lab-1, Lab-2".</summary>
    /// <param name="names">The permitted partners' names (<see cref="PermitPartnerName"/>), at least one.</param>
    /// <returns>The line.</returns>
    // approved wording (Greg, 2026-12-02)
    public static string PermittedOverlapCardLine(IEnumerable<string> names) => $"Overlaps with {string.Join(", ", names)}";

    /// <summary>One checklist row: "BMEG230 L1A  Tue 15:00–17:00", the other section's meetings that overlap.</summary>
    /// <param name="heading">The other section's heading.</param>
    /// <param name="meetings">Its meetings that overlap the right-clicked section.</param>
    /// <returns>The row's text.</returns>
    // approved wording (Greg, 2026-12-02)
    public static string OverlapChecklistRow(string heading, IEnumerable<SectionDaySchedule> meetings)
    {
        var times = meetings
            .OrderBy(m => m.Day).ThenBy(m => m.StartMinutes)
            .Select(m => $"{DayName(m.Day)} {Clock(m.StartMinutes)}–{Clock(m.EndMinutes)}")
            .Distinct();
        return $"{heading}  {string.Join(", ", times)}";
    }

    /// <summary>The Access panel's line, e.g. "2 permitted overlaps".</summary>
    /// <param name="count">How many permitted pairs in the open watch (at least 1).</param>
    /// <returns>The line.</returns>
    // approved wording (Greg, 2026-12-02)
    public static string PermittedOverlapsPanelLine(int count) =>
        $"{count} permitted overlap{(count == 1 ? "" : "s")}";

    /// <summary>
    /// The Access panel line's hover: one sentence per pair, then <see cref="PermittedOverlapsPanelTipEnd"/>, e.g.
    /// "BMEG230 T1A overlaps with L1A. BMEG230 T1B overlaps with L1B. Change these by right-clicking a section on the
    /// schedule grid."
    /// </summary>
    /// <param name="pairs">The permitted pairs, in display order.</param>
    /// <param name="courseCode">The calendar code of a course by ID, or null when unknown.</param>
    /// <returns>The hover text.</returns>
    // approved wording (Greg, 2026-12-02)
    public static string PermittedOverlapsPanelTip(IEnumerable<(Section A, Section B)> pairs, Func<string?, string?> courseCode) =>
        string.Join(" ", pairs
            .Select(p => $"{SectionListItemViewModel.BuildHeading(courseCode(p.A.CourseId), p.A.SectionCode)} overlaps with {PermitPartnerName(p.A, p.B, courseCode)}.")
            .Append(PermittedOverlapsPanelTipEnd));
}
