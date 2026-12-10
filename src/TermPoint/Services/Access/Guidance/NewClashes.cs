namespace TermPoint.Services.Access.Guidance;

/// <summary>Finds instructor and room clashes a move adds. Pure and static.</summary>
public static class NewClashes
{
    /// <summary>
    /// Instructor and room clashes involving a moved section that <paramref name="after"/> has and
    /// <paramref name="before"/> had not (one harm per pair and instructor or room). Clashes that already existed are never counted.
    /// </summary>
    /// <param name="before">The timetable before the move.</param>
    /// <param name="after">The timetable after the move.</param>
    /// <param name="movedIds">The ids of the sections that moved.</param>
    /// <returns>The new clashes as <see cref="HarmKind.InstructorClash"/> and <see cref="HarmKind.RoomClash"/> harms.</returns>
    /// <exception cref="NotImplementedException">Always, until the spot-verdicts step is built.</exception>
    public static IReadOnlyList<Harm> Of(AccessInputs before, AccessInputs after, IReadOnlyCollection<string> movedIds) =>
        throw new NotImplementedException(GuidanceSteps.SpotVerdicts);
}
