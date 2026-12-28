using TermPoint.Models;

namespace TermPoint.Services.Access.Guidance;

/// <summary>
/// A meeting of another section traded into a spot's place (a swap): it sits at the spot with the same day, start and
/// length as the pressed meeting, and goes to the pressed meeting's old time. Any section can be the partner, watched
/// or not; single meetings only (never when the meeting moves with others). Immutable.
/// </summary>
/// <param name="SectionId">The partner section's id.</param>
/// <param name="MeetingIndex">The partner meeting's index.</param>
/// <param name="Schedule">The partner's whole schedule after the trade.</param>
public sealed record SwapPartner(string SectionId, int MeetingIndex, IReadOnlyList<SectionDaySchedule> Schedule);

/// <summary>One place a pressed meeting can be dropped. Immutable.</summary>
/// <param name="SectionId">The section.</param>
/// <param name="MeetingIndex">The pressed meeting's index.</param>
/// <param name="Day">The stored day (1 = Monday).</param>
/// <param name="StartMinutes">The start, in minutes from midnight.</param>
/// <param name="Schedule">The section's whole schedule after the drop (<c>MeetingMover.Move</c>).</param>
public sealed record Spot(
    string SectionId, int MeetingIndex, int Day, int StartMinutes, IReadOnlyList<SectionDaySchedule> Schedule)
{
    /// <summary>
    /// The timetable with this spot dropped (and the swap partner's meeting, when given), laid over the inputs' own
    /// proposal (never replacing it). The section copies are judged, never saved.
    ///
    /// <para>The proposal of <paramref name="inputs"/> is kept whole: every upsert and removal stays, the copies are
    /// added, and an earlier upsert of the same section is replaced where it stood (so the order of the view does
    /// not change). Each copy is <see cref="Section.Clone"/> with fresh clones of the new meetings, so nothing is
    /// shared with <paramref name="inputs"/> or with this spot.</para>
    /// </summary>
    /// <param name="inputs">The timetable to lay the spot over.</param>
    /// <param name="swap">The swap partner, or null.</param>
    /// <returns>New inputs; <paramref name="inputs"/> is unchanged.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="inputs"/> is null.</exception>
    /// <exception cref="ArgumentException">
    /// The spot's section or the swap partner is not in <paramref name="inputs"/>, or the partner is the spot's own section.
    /// </exception>
    public AccessInputs ApplyTo(AccessInputs inputs, SwapPartner? swap = null)
    {
        ArgumentNullException.ThrowIfNull(inputs);
        if (swap is not null && swap.SectionId == SectionId)
            throw new ArgumentException("A section cannot swap with itself.", nameof(swap));
        var copies = new List<Section> { CopyOf(inputs, SectionId, Schedule) };
        if (swap is not null) copies.Add(CopyOf(inputs, swap.SectionId, swap.Schedule));
        return Lay(inputs, copies);
    }

    /// <summary>The schedule as text, so two spots (or two meetings' spots) that give the same schedule can be told apart from ones that do not.</summary>
    internal string ScheduleKey => KeyOf(Schedule);

    /// <summary>A schedule as text: every meeting's day, start, length, weeks, room, room type and meeting type, in order.</summary>
    /// <param name="schedule">The meetings.</param>
    /// <returns>The text; equal for equal schedules.</returns>
    internal static string KeyOf(IEnumerable<SectionDaySchedule> schedule) =>
        string.Join('/', schedule.Select(m =>
            $"{m.Day}|{m.StartMinutes}|{m.DurationMinutes}|{m.Frequency}|{m.RoomId}|{m.RoomTypeId}|{m.MeetingTypeId}"));

    /// <summary>A copy of a section with a different schedule (fresh clones of the meetings); the original is unchanged.</summary>
    /// <param name="original">The section.</param>
    /// <param name="schedule">The new meetings.</param>
    /// <returns>The copy.</returns>
    internal static Section CopyWith(Section original, IReadOnlyList<SectionDaySchedule> schedule)
    {
        var copy = original.Clone();
        copy.Schedule = schedule.Select(m => m.Clone()).ToList();
        return copy;
    }

    /// <summary>
    /// A copy of a section moved to a free time: it conflicts with nothing, but keeps its campus, as
    /// <see cref="WatchSearch.Freed"/> does inside one watch's search. For work that needs a whole timetable (seats).
    /// Each meeting becomes an empty one at midnight. Removing the meetings instead would also lift the one-campus rule
    /// (<see cref="CampusRule.IsInPerson"/> needs a meeting), and a move changes a time, never a campus.
    /// </summary>
    /// <param name="original">The section.</param>
    /// <returns>The copy; the original is unchanged.</returns>
    internal static Section FreedCopy(Section original)
    {
        var copy = CopyWith(original, original.Schedule);
        foreach (var meeting in copy.Schedule) (meeting.StartMinutes, meeting.DurationMinutes) = (0, 0);
        return copy;
    }

    /// <summary>The copy of a section of the inputs with a new schedule.</summary>
    private static Section CopyOf(AccessInputs inputs, string sectionId, IReadOnlyList<SectionDaySchedule> schedule)
    {
        var section = inputs.Sections.FirstOrDefault(s => s.Id == sectionId)
            ?? throw new ArgumentException($"The timetable has no section '{sectionId}'.", nameof(inputs));
        return CopyWith(section, schedule);
    }

    /// <summary>
    /// Lays section copies over the inputs' own proposal: its upserts and removals stay, a copy takes the place of an
    /// earlier upsert of the same id, and the rest are added at the end.
    /// </summary>
    /// <param name="inputs">The timetable.</param>
    /// <param name="copies">The copies, with distinct ids.</param>
    /// <returns>New inputs; <paramref name="inputs"/> is unchanged.</returns>
    internal static AccessInputs Lay(AccessInputs inputs, IReadOnlyList<Section> copies)
    {
        var byId = copies.ToDictionary(c => c.Id, StringComparer.Ordinal);
        var upserts = new List<Section>();
        var placed = new HashSet<string>(StringComparer.Ordinal);
        foreach (var u in inputs.Proposal.UpsertedSections)
        {
            if (!byId.TryGetValue(u.Id, out var copy)) upserts.Add(u);
            else if (placed.Add(u.Id)) upserts.Add(copy);
        }
        foreach (var c in copies)
            if (placed.Add(c.Id)) upserts.Add(c);
        return inputs.With(new Proposal(upserts, inputs.Proposal.RemovedSectionIds));
    }
}
