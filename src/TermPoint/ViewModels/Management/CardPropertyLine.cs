namespace TermPoint.ViewModels.Management;

/// <summary>
/// Identifies what kind of information a <see cref="CardPropertyLine"/> carries on a section
/// card. The view model states only <em>what</em> a line is; the view decides how each kind
/// looks (icon, weight, colour) from values the AXAML supplies to
/// <c>PropertyLinesBehavior</c>, which applies them per kind.
/// </summary>
public enum CardPropertyKind
{
    /// <summary>
    /// An advisory warning that the section's room overlaps another section in the same
    /// semester. Rendered as emphasised warning text with no icon.
    /// </summary>
    RoomConflict,

    /// <summary>
    /// An advisory warning that one of the section's instructors is double-booked in the same
    /// semester. Rendered as emphasised warning text with no icon.
    /// </summary>
    InstructorConflict,

    /// <summary>The section's tag names, comma-separated. Rendered with the tag icon.</summary>
    Tags,

    /// <summary>The section's reserved-seat blocks (name and code). Rendered with the ticket icon.</summary>
    Reserves,

    /// <summary>The section's required resource names, comma-separated. Rendered with the tools icon.</summary>
    Resources,

    /// <summary>
    /// A compact flag saying the section has room conflicts, used instead of <see cref="RoomConflict"/> when
    /// conflicts are shown as flags. Rendered as the room icon and the line's text in the warning look,
    /// on one line with any other flag; <see cref="CardPropertyLine.Detail"/> (the full list) is shown on hover.
    /// </summary>
    RoomConflictFlag,

    /// <summary>
    /// A compact flag saying an instructor of the section is double-booked, used instead of
    /// <see cref="InstructorConflict"/> when conflicts are shown as flags. Rendered like
    /// <see cref="RoomConflictFlag"/>, with the instructor icon.
    /// </summary>
    InstructorConflictFlag,

    /// <summary>
    /// A quiet line naming the sections students may take together with this one although they overlap
    /// (<see cref="TermPoint.Models.Section.PermittedOverlaps"/>), e.g. "Overlaps with L1A, L1B". Rendered as plain text
    /// with <see cref="CardPropertyLine.Detail"/> (where the permit is set) on hover.
    /// </summary>
    PermittedOverlaps
}

/// <summary>
/// One line of the "property lines" block on a section card: a <see cref="Kind"/> plus the
/// already-formatted <see cref="Text"/> to show.
///
/// The view model supplies only the structure (which kind of line, and its text). It deliberately
/// carries no brush, icon geometry, font weight or other presentation: the view maps each
/// <see cref="CardPropertyKind"/> to a look using values set in AXAML. Because the text travels as
/// plain data (never parsed as markup), user-entered tag, reserve and resource names are
/// displayed exactly as typed, whatever characters they contain.
///
/// Immutable, so a list of lines can be shared and compared safely.
/// </summary>
/// <param name="Kind">What the line is; selects its icon (if any) and styling in the view.</param>
/// <param name="Text">The display text for the line. Never null or whitespace when produced by
/// <see cref="SectionListItemViewModel.PropertyLines"/>, which omits blank lines.</param>
/// <param name="Detail">Text shown when the pointer rests on the line: the full conflict list of a flag kind
/// (<see cref="CardPropertyKind.RoomConflictFlag"/>, <see cref="CardPropertyKind.InstructorConflictFlag"/>), or what a
/// <see cref="CardPropertyKind.PermittedOverlaps"/> line means and where it is changed. Null for every other kind.</param>
public sealed record CardPropertyLine(CardPropertyKind Kind, string Text, string? Detail = null);
