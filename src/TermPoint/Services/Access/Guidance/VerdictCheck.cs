namespace TermPoint.Services.Access.Guidance;

/// <summary>The ways a promised verdict can differ from what happened.</summary>
public enum DisagreementKind
{
    /// <summary>Whether the spot fixes the problem differs from the promise.</summary>
    FixesDiffers,

    /// <summary>A harm happened that was not promised.</summary>
    HarmMissing,

    /// <summary>A promised harm did not happen.</summary>
    HarmNotThere,
}

/// <summary>One difference between a verdict and what happened. Immutable.</summary>
/// <param name="Kind">The kind of difference.</param>
/// <param name="Harm">The harm concerned, for the harm kinds.</param>
public sealed record Disagreement(DisagreementKind Kind, Harm? Harm = null);

/// <summary>Checks a verdict against the real result of the drop (charter principle 12). Pure and static.</summary>
public static class VerdictCheck
{
    /// <summary>
    /// After a drop: works the verdict out again from scratch on <paramref name="after"/> (no cache) and compares
    /// Fixes and Harms with what was promised.
    /// </summary>
    /// <param name="route">The route's start.</param>
    /// <param name="before">The timetable before the drop.</param>
    /// <param name="after">The timetable after the drop.</param>
    /// <param name="current">The problem that was being solved.</param>
    /// <param name="promised">The verdict shown before the drop.</param>
    /// <param name="movedIds">The ids of the sections that moved.</param>
    /// <returns>The differences; empty when the promise held.</returns>
    /// <exception cref="NotImplementedException">Always, until the spot-verdicts step is built.</exception>
    public static IReadOnlyList<Disagreement> Check(RouteStart route, AccessInputs before, AccessInputs after,
        RouteProblem current, SpotVerdict promised, IReadOnlyCollection<string> movedIds) =>
        throw new NotImplementedException(GuidanceSteps.SpotVerdicts);
}
