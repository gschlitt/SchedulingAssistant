using TermPoint.Models;

namespace TermPoint.Services.Access.Guidance;

/// <summary>The kinds of problem a route can start from or arrive at.</summary>
public enum RouteProblemKind
{
    /// <summary>The user said "I need to move this".</summary>
    Declared,

    /// <summary>A watch has no full slate.</summary>
    NoFullSlate,

    /// <summary>A section is stranded.</summary>
    Stranded,

    /// <summary>A section is stranded under every fewest-move fix.</summary>
    EveryFixStranded,

    /// <summary>A part's sections reach too few of another part's.</summary>
    Narrowed,

    /// <summary>A watch is worse than at the start of the route.</summary>
    WorseThanStart,

    /// <summary>A group's options have exactly its fair share and some are open to outsiders.</summary>
    ExactFit,
}

/// <summary>One problem on a route. Immutable; pure data.</summary>
/// <param name="Kind">What kind of problem.</param>
/// <param name="WatchId">The watch; null for <see cref="RouteProblemKind.Declared"/>.</param>
/// <param name="SectionIds">Declared: the section; Stranded and EveryFixStranded: the section; Narrowed: S; ExactFit: the needy group.</param>
/// <param name="Options">The sections whose move could fix it (never a section with no meetings).</param>
/// <param name="Day">Declared: the ruled-out day (stored day, 1 = Monday).</param>
/// <param name="StartMinutes">Declared: the ruled-out start, in minutes from midnight.</param>
/// <param name="Narrowing">The finding, for <see cref="RouteProblemKind.Narrowed"/>.</param>
/// <param name="ExactFit">The finding, for <see cref="RouteProblemKind.ExactFit"/>.</param>
/// <param name="MovesNeeded">
/// For <see cref="RouteProblemKind.NoFullSlate"/>: the moves the watch needed when the problem was found; null means
/// more than <see cref="WatchFacts.MaxMoves"/> (or none can work). The problem is fixed once the watch needs fewer.
/// </param>
public sealed record RouteProblem(
    RouteProblemKind Kind,
    string? WatchId,
    IReadOnlyList<string> SectionIds,
    IReadOnlyList<string> Options,
    int? Day = null,
    int? StartMinutes = null,
    NarrowingFinding? Narrowing = null,
    int? MovesNeeded = null,
    ExactFitFinding? ExactFit = null)
{
    /// <summary>"I need to move this": the meeting's current day and start are ruled out; Options is the section alone.</summary>
    /// <param name="section">The section to move.</param>
    /// <param name="meetingIndex">The index of the meeting the user pressed.</param>
    /// <returns>A <see cref="RouteProblemKind.Declared"/> problem.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="section"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="meetingIndex"/> is not the index of a meeting of the section.</exception>
    public static RouteProblem Declared(Section section, int meetingIndex)
    {
        ArgumentNullException.ThrowIfNull(section);
        if ((uint)meetingIndex >= (uint)section.Schedule.Count)
            throw new ArgumentOutOfRangeException(nameof(meetingIndex), "The section has no meeting with that index.");
        var meeting = section.Schedule[meetingIndex];
        return new RouteProblem(RouteProblemKind.Declared, null, [section.Id], [section.Id], meeting.Day, meeting.StartMinutes);
    }
}
