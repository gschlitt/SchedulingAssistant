using TermPoint.Models;

namespace TermPoint.Services.Access.Guidance;

/// <summary>The spots a pressed meeting can go to. Pure and static.</summary>
public static class Placements
{
    /// <summary>
    /// Every spot the pressed meeting can go: the app's drag rules (<c>MeetingMover</c>: meetings sharing its start move
    /// together and keep their days unless moved alone; one meeting may change day) at the grid's legal start times
    /// for its length (all legal starts when its length has none). The current spot and refused moves are left out.
    /// </summary>
    /// <param name="section">The section pressed.</param>
    /// <param name="meetingIndex">The pressed meeting's index.</param>
    /// <param name="moveAlone">Whether the meeting moves alone.</param>
    /// <param name="grid">The days and legal start times.</param>
    /// <returns>The spots, by day then start; empty when there are no legal starts.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="section"/> or <paramref name="grid"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="meetingIndex"/> is not the index of a meeting of the section.</exception>
    public static IReadOnlyList<Spot> Of(Section section, int meetingIndex, bool moveAlone, PlacementGrid grid)
    {
        ArgumentNullException.ThrowIfNull(section);
        ArgumentNullException.ThrowIfNull(grid);
        if ((uint)meetingIndex >= (uint)section.Schedule.Count)
            throw new ArgumentOutOfRangeException(nameof(meetingIndex), "The section has no meeting with that index.");
        var pressed = section.Schedule[meetingIndex];
        var moving = MeetingMover.MovingIndices(section.Schedule, meetingIndex, moveAlone);
        IReadOnlyList<int> days = MeetingMover.CanChangeDay(moving) ? grid.Days : [pressed.Day];
        var starts = MeetingMover.LegalStartsFor(pressed.DurationMinutes, grid.LegalStartTimes);

        var spots = new List<Spot>();
        foreach (int day in days)
            foreach (int start in starts)
                if (At(section, meetingIndex, moveAlone, day, start) is { } spot) spots.Add(spot);
        return spots;
    }

    /// <summary>
    /// One spot. A group of meetings keeps its days whatever <paramref name="day"/> is, so the spot's day is the pressed
    /// meeting's day in the new schedule.
    /// </summary>
    /// <param name="section">The section pressed.</param>
    /// <param name="meetingIndex">The pressed meeting's index.</param>
    /// <param name="moveAlone">Whether the meeting moves alone.</param>
    /// <param name="day">The stored day (1 = Monday).</param>
    /// <param name="startMinutes">The start, in minutes from midnight.</param>
    /// <returns>The spot, or null when <c>MeetingMover</c> refuses it (no change, out of the day, or on top of one of its own meetings).</returns>
    /// <exception cref="ArgumentNullException"><paramref name="section"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="meetingIndex"/> is not the index of a meeting of the section.</exception>
    public static Spot? At(Section section, int meetingIndex, bool moveAlone, int day, int startMinutes)
    {
        ArgumentNullException.ThrowIfNull(section);
        if ((uint)meetingIndex >= (uint)section.Schedule.Count)
            throw new ArgumentOutOfRangeException(nameof(meetingIndex), "The section has no meeting with that index.");
        var moved = MeetingMover.Move(section.Schedule, meetingIndex, day, startMinutes, moveAlone);
        if (moved.Schedule is not { } schedule) return null;
        return new Spot(section.Id, meetingIndex, schedule[meetingIndex].Day, schedule[meetingIndex].StartMinutes, schedule);
    }
}
