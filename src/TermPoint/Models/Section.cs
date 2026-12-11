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
    /// (<see cref="Clone"/>), dropped by the Copy command, carried (IDs translated) by Copy Semester when its box is
    /// ticked. Stored in JSON; older records deserialize to an empty list.
    /// </summary>
    public List<PermittedOverlap> PermittedOverlaps { get; set; } = new();

    /// <summary>
    /// Makes a deep copy of this section, for the inline editor to work on (so that Cancel leaves the list's own copy
    /// untouched) and for the access guidance to judge a what-if without touching the real section. Every persisted
    /// field, including the fields of each nested meeting, instructor assignment and reserve, must be copied here,
    /// because the editor is seeded from the clone and Save writes the whole clone back to the database: a field that
    /// is missed is silently wiped on Apply. (<c>Level</c> is the one exception: Save re-derives it from the course.)
    /// <c>SectionCloneTests</c> enforces this by reflection, so adding a property to <see cref="Section"/> or its
    /// child types without copying it here fails that test.
    /// <para>
    /// "Every persisted field" includes <see cref="PersistedRecord.ExtensionData"/>: the unknown JSON fields a newer
    /// app version may have stored. They are copied (into new dictionaries) for the section and for each nested
    /// meeting, assignment, reserve and permit, via <see cref="PersistedRecordExtensions.WithExtensionDataFrom{T}"/>.
    /// The values are immutable <see cref="System.Text.Json.JsonElement"/> snapshots, so copying the entries is
    /// enough. Without this, the first Apply by an older client would delete those fields.
    /// </para>
    /// </summary>
    /// <returns>A new <see cref="Section"/> with the same id and field values and fresh child lists.</returns>
    public Section Clone() => new Section
    {
        Id              = Id,
        SemesterId      = SemesterId,
        CourseId        = CourseId,
        InstructorAssignments = InstructorAssignments
            .Select(a => new InstructorAssignment { InstructorId = a.InstructorId, Workload = a.Workload }
                .WithExtensionDataFrom(a))
            .ToList(),
        SectionCode     = SectionCode,
        Notes           = Notes,
        Capacity        = Capacity,
        // The editor works on this clone, so the flag must be carried over: the editor's Flag
        // dropdown is seeded from it, and Save writes the whole clone back to the database.
        Flag            = Flag,
        Schedule        = Schedule.Select(d => d.Clone()).ToList(),
        SectionTypeId   = SectionTypeId,
        DeliveryTypeId  = DeliveryTypeId,
        CampusId        = CampusId,
        TagIds          = new List<string>(TagIds),
        ResourceIds     = new List<string>(ResourceIds),
        Reserves        = Reserves.Select(r => new SectionReserve
            { ReserveId = r.ReserveId, Code = r.Code }.WithExtensionDataFrom(r)).ToList(),
        // Kept, unlike the Copy command: the editor's Save and the grid's meeting moves write this clone back, and a
        // moved section keeps its permits (they name the same two sections).
        PermittedOverlaps = PermittedOverlaps.Select(p => new PermittedOverlap
            { SectionId = p.SectionId }.WithExtensionDataFrom(p)).ToList(),
    }.WithExtensionDataFrom(this);
}
