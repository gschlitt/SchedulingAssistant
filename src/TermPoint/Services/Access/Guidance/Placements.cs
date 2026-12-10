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
    /// <returns>The spots.</returns>
    /// <exception cref="NotImplementedException">Always, until the spot-verdicts step is built.</exception>
    public static IReadOnlyList<Spot> Of(Section section, int meetingIndex, bool moveAlone, PlacementGrid grid) =>
        throw new NotImplementedException(GuidanceSteps.SpotVerdicts);

    /// <summary>One spot.</summary>
    /// <param name="section">The section pressed.</param>
    /// <param name="meetingIndex">The pressed meeting's index.</param>
    /// <param name="moveAlone">Whether the meeting moves alone.</param>
    /// <param name="day">The stored day (1 = Monday).</param>
    /// <param name="startMinutes">The start, in minutes from midnight.</param>
    /// <returns>The spot, or null when <c>MeetingMover</c> refuses it.</returns>
    /// <exception cref="NotImplementedException">Always, until the spot-verdicts step is built.</exception>
    public static Spot? At(Section section, int meetingIndex, bool moveAlone, int day, int startMinutes) =>
        throw new NotImplementedException(GuidanceSteps.SpotVerdicts);
}
