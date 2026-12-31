using System.Text.Json.Serialization;

namespace TermPoint.Models;

/// <summary>
/// One named value of a configurable scheduling property (tag, resource, section type, meeting
/// type, room type, staff type, reserve, ...), stored in <c>SchedulingEnvironmentValues</c>.
/// Derives from <see cref="PersistedRecord"/> so unknown JSON fields survive a load/save round trip.
/// </summary>
public class SchedulingEnvironmentValue : PersistedRecord
{
    public string Id { get; set; } = Guid.NewGuid().ToString();
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// Optional short code used as a section code prefix/suffix for this campus.
    /// Only meaningful for the Campus property type; null for all others.
    /// </summary>
    public string? SectionCodeAbbreviation { get; set; }

    /// <summary>
    /// Display order within this property type. Lower values appear first.
    /// Defaults to 0 for all existing records; densely re-packed after each move operation.
    /// </summary>
    public int SortOrder { get; set; } = 0;

    /// <summary>
    /// Tag only: the tag is an access watch, named by the tag and read live (Access Analyzer D26, D28).
    /// Written only when true, so other rows do not grow and a database that never watched anything is
    /// unchanged.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool IsAccessWatch { get; set; }

    /// <summary>
    /// Tag only: the access watch's "Multi-campus" box. Off by default (one campus at a time). Written only
    /// when true.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool WatchMultiCampus { get; set; }

    /// <summary>
    /// Tag only: the access watch's "Students choose their own sections" box. Unticked (the default) means the
    /// department places the students. Written only when true.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool WatchStudentsChoose { get; set; }

    /// <summary>
    /// Tag only: the access watch's number of students; null means no size is known, so no seat checks are made for
    /// the watch. Written only when set.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int? WatchStudents { get; set; }

    /// <summary>
    /// Section type only: this section type is a component type (a lecture, lab or tutorial a student must
    /// take one section of). Written only when true.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool IsComponent { get; set; }

    /// <summary>
    /// Reserve only: the id of the tag (and so the access watch) whose students the reserve's seats are for; null means
    /// students in no watch (designs/access-guidance/reserves.md). A reserve links to one tag at most. Written only when
    /// set; deleting the tag clears it.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public string? ReserveTagId { get; set; }

    /// <summary>
    /// Display only, never saved: what the Section Type list's Component box shows. <see cref="IsComponent"/> once
    /// the access-watch setup is done; before it, TermPoint's guess (nothing is stored yet). Set by the list's load.
    /// </summary>
    [JsonIgnore]
    public bool ComponentBoxChecked { get; set; }

    /// <summary>
    /// Returns a copy with every persisted field and the unknown JSON fields of this record, for an editor that saves
    /// the whole copy back. A new persisted field is added here, and <c>SchedulingEnvironmentValueEdit_CopiesEveryPersistedField</c>
    /// fails until it is. Display-only fields are not copied.
    /// </summary>
    /// <returns>A new <see cref="SchedulingEnvironmentValue"/> equal to this one.</returns>
    public SchedulingEnvironmentValue Clone() => new SchedulingEnvironmentValue
    {
        Id                      = Id,
        Name                    = Name,
        SectionCodeAbbreviation = SectionCodeAbbreviation,
        SortOrder               = SortOrder,
        IsAccessWatch           = IsAccessWatch,
        WatchMultiCampus        = WatchMultiCampus,
        WatchStudentsChoose     = WatchStudentsChoose,
        WatchStudents           = WatchStudents,
        IsComponent             = IsComponent,
        ReserveTagId            = ReserveTagId,
    }.WithExtensionDataFrom(this);
}
