namespace TermPoint.Services.Access.Guidance;

/// <summary>
/// The messages the not-yet-built guidance engine throws with, one per step of the access guidance ledger, so a
/// failure names the step that still has to be built. Each constant is removed when its step is finished.
/// </summary>
internal static class GuidanceSteps
{
    /// <summary>The narrowing step: the fair-share narrowing finder.</summary>
    internal const string Narrowing = "Not built yet: the narrowing step of the access guidance ledger.";

    /// <summary>The spot-verdicts step: placements, spot judging, new clashes and the promise check.</summary>
    internal const string SpotVerdicts = "Not built yet: the spot-verdicts step of the access guidance ledger.";
}
