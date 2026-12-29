using TermPoint.Services.Access.Guidance;
using TermPoint.ViewModels.Access;

namespace TermPoint.ViewModels.GridView;

/// <summary>What is known so far about one place a held meeting could go: the verdict, and what the box says beyond it.</summary>
/// <param name="Verdict">The verdict, as far as it was judged.</param>
/// <param name="Notes">What else changes, by watch (<see cref="PlaceNotes"/>); null while not worked out.</param>
public sealed record PlaceAnswer(SpotVerdict Verdict, IReadOnlyDictionary<string, PlaceNote>? Notes)
{
    /// <summary>Whether every check has run: only then is a watch said to be unchanged.</summary>
    public bool IsComplete => Verdict.IsComplete && Notes is not null;

    /// <summary>
    /// Works a place out step by step on the thread pool, showing each answer as it comes: the quick parts, seats, what the
    /// verdict leaves out, then registration risk (the slowest, so last). Shared by a drag on a route and a plain one, so
    /// both always say the same (Greg, 2026-12-28). Continues from what is already known. No trades are looked for.
    /// </summary>
    /// <param name="session">The timetable and its shared work, ready (<see cref="RouteSession.Warm"/>).</param>
    /// <param name="spot">The place.</param>
    /// <param name="known">What was worked out for the place before; null when nothing was.</param>
    /// <param name="notes">Works out <see cref="Notes"/>; called on the thread pool.</param>
    /// <param name="show">Shows an answer; called on the caller's thread, and never once <paramref name="cancel"/> is cancelled.</param>
    /// <param name="cancel">Cancelled when the pointer moves on or the drag ends.</param>
    /// <returns>A task that ends when every check has run, or quietly when cancelled.</returns>
    public static async Task WorkOutAsync(RouteSession session, Spot spot, PlaceAnswer? known,
        Func<CancellationToken, IReadOnlyDictionary<string, PlaceNote>> notes, Action<PlaceAnswer> show, CancellationToken cancel)
    {
        var answer = known;
        while (answer is not { IsComplete: true })
        {
            var soFar = answer;
            // The cancel is caught inside the lambda, not at the await, so Visual Studio does not break on it (see
            // GuidanceRouteViewModel.JudgeSpots).
            answer = await Task.Run(() =>
            {
                try
                {
                    if (soFar is null) return new PlaceAnswer(session.Judge(spot, cancel, JudgeStage.Quick, swaps: false), null);
                    if (soFar.Notes is null && soFar.Verdict.Stage >= JudgeStage.Seats) return soFar with { Notes = notes(cancel) };
                    return soFar with { Verdict = session.Judge(spot, cancel, soFar.Verdict.Stage + 1, swaps: false) };
                }
                catch (OperationCanceledException) when (cancel.IsCancellationRequested) { return null; }
            });
            if (answer is null || cancel.IsCancellationRequested) return;
            show(answer);
        }
    }
}
