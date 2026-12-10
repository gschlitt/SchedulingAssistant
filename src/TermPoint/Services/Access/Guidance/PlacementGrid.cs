using TermPoint.Models;

namespace TermPoint.Services.Access.Guidance;

/// <summary>The days and legal start times the guidance offers spots on. Immutable.</summary>
/// <param name="Days">The stored days (1 = Monday) a meeting may move to.</param>
/// <param name="LegalStartTimes">The legal start times by block length.</param>
public sealed record PlacementGrid(IReadOnlyList<int> Days, IReadOnlyList<LegalStartTime> LegalStartTimes)
{
    /// <summary>A grid of Monday to Friday (stored days 1 to 5).</summary>
    /// <param name="legalStartTimes">The legal start times by block length.</param>
    /// <returns>The grid.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="legalStartTimes"/> is null.</exception>
    public static PlacementGrid Weekdays(IReadOnlyList<LegalStartTime> legalStartTimes)
    {
        ArgumentNullException.ThrowIfNull(legalStartTimes);
        return new PlacementGrid([1, 2, 3, 4, 5], legalStartTimes);
    }
}
