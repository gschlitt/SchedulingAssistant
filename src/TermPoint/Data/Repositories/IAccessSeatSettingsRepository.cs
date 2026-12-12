namespace TermPoint.Data.Repositories;

/// <summary>
/// Reads and writes the timetable's seat setting for the Access Analyzer: how far sections may run over their cap.
/// One <c>AppConfiguration</c> row, <see cref="OverageKey"/>, holding a whole percent.
/// </summary>
public interface IAccessSeatSettingsRepository
{
    /// <summary>The <c>AppConfiguration.key</c> holding the overage percent.</summary>
    const string OverageKey = "AccessSeatOveragePercent";

    /// <summary>The overage percent: 0 when the row is absent, blank or unparsable; a negative stored value reads as 0.</summary>
    /// <returns>The percent, 0 or more.</returns>
    int GetOveragePercent();

    /// <summary>Stores the overage percent. A read-only session is refused like any other write.</summary>
    /// <param name="percent">The percent, 0 to 100.</param>
    /// <param name="tx">Optional transaction to join; null for auto-commit behaviour.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="percent"/> is below 0 or above 100; nothing was written.</exception>
    /// <exception cref="InvalidOperationException">The SQLite version throws <c>WriteAccessLostException</c> when the session is read-only; nothing was written. The demo version never throws.</exception>
    void SetOveragePercent(int percent, System.Data.Common.DbTransaction? tx = null);
}
