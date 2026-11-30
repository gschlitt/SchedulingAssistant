using TermPoint.Services;

namespace TermPoint.Models;

/// <summary>
/// One scheduled meeting slot (day, start, duration, room, meeting type, frequency) of a section or
/// meeting. A record nested inside <see cref="SchedulableBase.Schedule"/>; it derives from
/// <see cref="PersistedRecord"/> so unknown JSON fields survive a load/save round trip. The section
/// editor rebuilds this list from its meeting rows, so each row remembers its original and
/// carries that original's unknown fields across (see <see cref="PersistedRecord"/>).
/// </summary>
public class SectionDaySchedule : PersistedRecord
{
    /// <summary>Well-known sentinel value indicating a remote/online meeting that needs no physical room.</summary>
    public const string RemoteRoomTypeId = "__remote__";

    /// <summary>Day of week: 1=Monday, 2=Tuesday, 3=Wednesday, 4=Thursday, 5=Friday.</summary>
    public int Day { get; set; }

    /// <summary>Start time in minutes from midnight, e.g. 510 = 8:30 AM.</summary>
    public int StartMinutes { get; set; }

    /// <summary>Duration in minutes, e.g. 90 for a 1.5-hour block.</summary>
    public int DurationMinutes { get; set; }

    public int EndMinutes => StartMinutes + DurationMinutes;

    /// <summary>Optional meeting type ID referencing a SchedulingEnvironmentValue of type "meetingType".</summary>
    public string? MeetingTypeId { get; set; }

    /// <summary>Optional room ID for this specific meeting.</summary>
    public string? RoomId { get; set; }

    /// <summary>
    /// Optional room type ID referencing a SchedulingEnvironmentValue of type "roomType",
    /// or <see cref="RemoteRoomTypeId"/> for remote/online meetings.
    /// </summary>
    public string? RoomTypeId { get; set; }

    /// <summary>True when this meeting is remote/online and does not require a physical room.</summary>
    public bool IsRemote => RoomTypeId == RemoteRoomTypeId;

    /// <summary>
    /// Optional meeting frequency within the semester. Null or empty means the meeting
    /// occurs every week (the default). Otherwise one of:
    ///   "odd"  — meets on odd-numbered weeks (1, 3, 5, …)
    ///   "even" — meets on even-numbered weeks (2, 4, 6, …)
    ///   "1,6,7" — meets only on the listed week numbers (sorted, comma-separated integers)
    /// <para>
    /// Week lists are always stored spelled out, never as ranges: "1-5" typed in the editor is stored as
    /// "1,2,3,4,5" and "8+" as "8,9,...,18", so versions that read only plain lists stay correct. See
    /// <c>ScheduleText.ParseWeekList</c> (why) and <see cref="DisplayFrequency"/> (how it is shown).
    /// </para>
    /// </summary>
    public string? Frequency { get; set; }

    /// <summary>
    /// The last week of a term as TermPoint counts it: "odd" and "even" run to here, an open range
    /// such as "8+" is stored as week 8 to here, and the editor accepts no later week.
    /// </summary>
    public const int LastWeek = 18;

    /// <summary>
    /// Returns an independent copy of this meeting: every persisted property plus the unknown JSON fields
    /// (via <see cref="PersistedRecordExtensions.WithExtensionDataFrom{T}"/>), so a rebuilt schedule never wipes
    /// data written by a newer app version. Every code path that copies a meeting must use this, so a newly
    /// added property is copied in one place only.
    /// <para>
    /// RoomTypeId in particular must be copied: the editor seeds each meeting's Room Type dropdown from it and
    /// Save writes it back, so omitting it silently wipes every meeting's room type (including "Remote") on Apply.
    /// </para>
    /// </summary>
    /// <returns>A new <see cref="SectionDaySchedule"/> equal to this one.</returns>
    public SectionDaySchedule Clone() => new SectionDaySchedule
    {
        Day             = Day,
        StartMinutes    = StartMinutes,
        DurationMinutes = DurationMinutes,
        MeetingTypeId   = MeetingTypeId,
        RoomId          = RoomId,
        RoomTypeId      = RoomTypeId,
        Frequency       = Frequency,
    }.WithExtensionDataFrom(this);

    /// <summary>
    /// Returns a parenthesised display annotation for the meeting frequency,
    /// e.g. "(odd)", "(even)", "(1, 6-7)", "(1-5, 10+)". Returns an empty string when the meeting
    /// occurs every week (Frequency is null or empty).
    /// </summary>
    /// <param name="frequency">The raw stored frequency string.</param>
    /// <returns>Formatted annotation, or empty string for weekly meetings.</returns>
    public static string FormatFrequency(string? frequency) =>
        string.IsNullOrEmpty(frequency) ? string.Empty : $"({DisplayFrequency(frequency)})";

    /// <summary>
    /// The meeting frequency as people read and type it: "odd", "even", or a week list with its runs
    /// shown as ranges ("1-5, 8, 10+"). Every place that shows a frequency uses this (or
    /// <see cref="FormatFrequency"/>), so ranges look the same everywhere.
    /// </summary>
    /// <param name="frequency">The raw stored frequency string.</param>
    /// <returns>The frequency for display, or an empty string for weekly meetings.</returns>
    public static string DisplayFrequency(string? frequency) => frequency switch
    {
        null or "" => string.Empty,
        "odd" or "even" => frequency,
        _ => ScheduleText.FormatWeekList(frequency),
    };

    /// <summary>
    /// Returns <c>true</c> when two frequency values share at least one week in common.
    /// Null or empty means "every week", which overlaps with everything.
    /// Handles "odd", "even", and comma-separated week-number lists.
    /// </summary>
    public static bool FrequenciesOverlap(string? a, string? b)
    {
        if (string.IsNullOrEmpty(a) || string.IsNullOrEmpty(b))
            return true;

        if (a == b) return true;

        // "odd" and "even" are disjoint by definition.
        bool aOdd = a == "odd", aEven = a == "even";
        bool bOdd = b == "odd", bEven = b == "even";
        if ((aOdd && bEven) || (aEven && bOdd)) return false;
        if ((aOdd && bOdd) || (aEven && bEven)) return true;

        var setA = ExpandToWeekSet(a);
        var setB = ExpandToWeekSet(b);
        return setA.Overlaps(setB);
    }

    /// <summary>
    /// Expands a frequency string into a concrete set of week numbers.
    /// "odd" → {1,3,5,...,17}, "even" → {2,4,6,...,18}, "1,6,7" → {1,6,7}.
    /// </summary>
    private static HashSet<int> ExpandToWeekSet(string frequency)
    {
        if (frequency == "odd")
            return new HashSet<int>(Enumerable.Range(1, LastWeek).Where(w => w % 2 == 1));
        if (frequency == "even")
            return new HashSet<int>(Enumerable.Range(1, LastWeek).Where(w => w % 2 == 0));

        var set = new HashSet<int>();
        foreach (var part in frequency.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (int.TryParse(part, out int week))
                set.Add(week);
        }
        return set;
    }
}
