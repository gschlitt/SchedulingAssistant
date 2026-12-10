namespace TermPoint.Services.Access.Guidance;

/// <summary>Judges one spot. Pure and static.</summary>
public static class SpotJudge
{
    /// <summary>
    /// Ranks a spot (charter "First shape"). A new clash: FixesWithNewProblems if it fixes, else Worse, unless a clean
    /// swap. Fixes with no harm: Solved. A clean swap (fixes, no harm to any watch of either section, no new clash):
    /// Swap. Fixes with harm: OneMoreMove when one further move puts it right, else FixesWithNewProblems. Does not
    /// fix: OneMoreMove when it makes room, else Worse with harm, else HarmsNothing. No judged watch covers the
    /// section: NotChecked.
    /// </summary>
    /// <param name="route">The route's start.</param>
    /// <param name="now">The timetable now.</param>
    /// <param name="current">The problem being solved.</param>
    /// <param name="spot">The spot to judge.</param>
    /// <param name="cache">Shared work for this press and state, or null.</param>
    /// <param name="cancel">Cancels the judging.</param>
    /// <returns>The verdict.</returns>
    /// <exception cref="OperationCanceledException"><paramref name="cancel"/> was cancelled.</exception>
    /// <exception cref="NotImplementedException">Always, until the spot-verdicts step is built.</exception>
    public static SpotVerdict Judge(RouteStart route, AccessInputs now, RouteProblem current, Spot spot,
        SpotCache? cache = null, CancellationToken cancel = default) =>
        throw new NotImplementedException(GuidanceSteps.SpotVerdicts);
}
