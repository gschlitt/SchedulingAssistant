namespace TermPoint.Models;

/// <summary>
/// The core scheduling entity — a course section offered in a specific semester.
/// Inherits all common scheduling fields (time slots, rooms, campus, tags, resources,
/// instructor assignments) from <see cref="SchedulableBase"/>, which in turn derives from
/// <see cref="PersistedRecord"/> so unknown JSON fields survive a load/save round trip.
/// </summary>
public class Section : SchedulableBase
{
    /// <summary>FK into the Courses table. Set from the dedicated DB column, not from JSON.</summary>
    public string? CourseId { get; set; }

    // ── Section-specific fields (stored in the JSON data column) ─────────────

    /// <summary>Uniquely identifies this section within its course and semester (e.g. "A", "AB1").</summary>
    public string SectionCode { get; set; } = string.Empty;

    /// <summary>Free-text notes about this section (visible only in the section editor).</summary>
    public string Notes { get; set; } = string.Empty;

    /// <summary>Section-type property-value ID (FK into SchedulingEnvironmentValues of type "sectionType").</summary>
    public string? SectionTypeId { get; set; }

    /// <summary>
    /// Optional delivery-type value ID (FK into SchedulingEnvironmentValues of type "deliveryType"):
    /// how the section is taught, e.g. F2F, Blended, Online. A section has at most one; null means none.
    /// </summary>
    public string? DeliveryTypeId { get; set; }

    /// <summary>Reserved-seat blocks for this section. Stored in JSON.</summary>
    public List<SectionReserve> Reserves { get; set; } = new();

    /// <summary>
    /// Course level band, copied from the course at save time (e.g. "100", "300").
    /// Stored here so level filtering on the grid does not require a course lookup.
    /// Null or empty when the section's course has no level assigned.
    /// </summary>
    public string? Level { get; set; }

    /// <summary>
    /// Optional seating capacity for this section. Null means "not specified".
    /// Seeded at creation from the course's capacity, else the app default; freely editable.
    /// </summary>
    public int? Capacity { get; set; }

    /// <summary>
    /// Advisory attention flag for this section. <see cref="SectionFlag.None"/> means no flag.
    /// Stored in the JSON data column; pre-existing sections without the field deserialize to None.
    /// </summary>
    public SectionFlag Flag { get; set; } = SectionFlag.None;

    /// <summary>
    /// Sections of the same semester that overlap this one but that students may take together with it, so the pair
    /// is no conflict in access watches (see <see cref="PermittedOverlap"/>). Always written on both sections, and set
    /// only from the schedule grid's section menu while an access watch is open. Kept by editing copies
    /// (<c>CloneSection</c>), dropped by the Copy command, carried (IDs translated) by Copy Semester when its box is
    /// ticked. Stored in JSON; older records deserialize to an empty list.
    /// </summary>
    public List<PermittedOverlap> PermittedOverlaps { get; set; } = new();
}
