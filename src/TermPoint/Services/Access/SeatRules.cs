namespace TermPoint.Services.Access;

/// <summary>
/// The timetable's seat rules, read by the seat checks. Immutable; pure data.
/// </summary>
/// <param name="OveragePercent">
/// How far sections may run over their cap, in percent (0 = not at all). One setting for the whole timetable, stored
/// in the database (<see cref="Data.Repositories.IAccessSeatSettingsRepository"/>).
/// </param>
/// <param name="DefaultCapacity">
/// The app's default section capacity (<c>AppSettings.DefaultSectionCapacity</c>): the last fallback for a section's
/// cap, after its own capacity and its course's, as the section editor uses it. Null when the app has none.
/// </param>
public sealed record SeatRules(int OveragePercent = 0, int? DefaultCapacity = null)
{
    /// <summary>No overage and no default capacity: the rules when none were given.</summary>
    public static readonly SeatRules None = new();
}
