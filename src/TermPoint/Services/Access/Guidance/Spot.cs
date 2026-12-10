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
    /// </summary>
    /// <param name="inputs">The timetable to lay the spot over.</param>
    /// <param name="swap">The swap partner, or null.</param>
    /// <returns>New inputs; <paramref name="inputs"/> is unchanged.</returns>
    /// <exception cref="NotImplementedException">Always, until the spot-verdicts step is built.</exception>
    public AccessInputs ApplyTo(AccessInputs inputs, SwapPartner? swap = null) =>
        throw new NotImplementedException(GuidanceSteps.SpotVerdicts);
}
