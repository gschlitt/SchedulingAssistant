using System.Text.Json.Serialization;

namespace TermPoint.Models;

/// <summary>
/// A reserved-seat block on a section: which reserve (a scheduling-environment value) and how many
/// seats. A record nested inside <see cref="Section.Reserves"/>; it derives from
/// <see cref="PersistedRecord"/> so unknown JSON fields survive a load/save round trip. Editors that
/// rebuild the reserve list must carry the original's unknown fields across (see
/// <see cref="PersistedRecord"/>); <see cref="Clone"/> does both.
/// </summary>
public class SectionReserve : PersistedRecord
{
    /// <summary>The reserve (a <see cref="SchedulingEnvironmentValue"/> of the Reserve type) this block belongs to.</summary>
    public string ReserveId { get; set; } = string.Empty;

    /// <summary>The number of seats held (the property's old name is kept so saved databases still read).</summary>
    public int Code { get; set; }

    /// <summary>
    /// The reserve's "Maximum" box (designs/access-guidance/reserves.md). Unticked, the reserve is a guaranteed minimum
    /// and its program may also take the section's open seats; ticked, the program gets these seats and no more.
    /// Written only when true, so a database that never uses it is unchanged and a reserve saved by an older version
    /// reads as unticked.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool Maximum { get; set; }

    /// <summary>
    /// Returns a copy with every persisted field and the unknown JSON fields of this record. The one place a reserve
    /// is copied (the section clone, the section editor's rebuild, Copy Semester), so a new field is added here only.
    /// </summary>
    /// <returns>A new <see cref="SectionReserve"/> equal to this one.</returns>
    public SectionReserve Clone() => new SectionReserve
    {
        ReserveId = ReserveId,
        Code      = Code,
        Maximum   = Maximum,
    }.WithExtensionDataFrom(this);
}
