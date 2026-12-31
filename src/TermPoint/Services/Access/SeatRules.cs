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
/// <param name="ReserveTags">
/// Each reserve linked to a tag: reserve id to tag id (<see cref="Models.SchedulingEnvironmentValue.ReserveTagId"/>). A
/// reserve that is not here is for students in no watch (designs/access-guidance/reserves.md). Null is the same as none.
/// </param>
/// <param name="Watches">
/// Every watch of the timetable: tag id to its "Students choose their own sections" box. Which reserves count reads
/// it (<c>SeatSplit.Of</c>), so the answer is the same whichever watches a seat check is given. A tag that is not here
/// is not a watch. Null is the same as none.
/// </param>
public sealed record SeatRules(int OveragePercent = 0, int? DefaultCapacity = null, IReadOnlyDictionary<string, string>? ReserveTags = null,
    IReadOnlyDictionary<string, bool>? Watches = null)
{
    /// <summary>No overage and no default capacity: the rules when none were given.</summary>
    public static readonly SeatRules None = new();

    /// <summary>The tag a reserve is linked to.</summary>
    /// <param name="reserveId">The reserve's id.</param>
    /// <returns>The tag id; null when the reserve is for students in no watch.</returns>
    public string? TagOfReserve(string reserveId) => ReserveTags is not null && ReserveTags.TryGetValue(reserveId, out var tag) ? tag : null;

    /// <summary>Whether a tag is a watch of the timetable, and if so whether its students choose their own sections.</summary>
    /// <param name="tagId">The tag's id.</param>
    /// <returns>Null when the tag is not a watch; otherwise its "Students choose" box.</returns>
    public bool? ChoosesOf(string tagId) => Watches is not null && Watches.TryGetValue(tagId, out var chooses) ? chooses : null;

    /// <summary>Two optional maps with the same entries; null and empty are equal.</summary>
    private static bool Same<T>(IReadOnlyDictionary<string, T>? a, IReadOnlyDictionary<string, T>? b) =>
        (a?.Count ?? 0) == (b?.Count ?? 0)
        && (a is null || a.All(kv => b is not null && b.TryGetValue(kv.Key, out var v) && EqualityComparer<T>.Default.Equals(v, kv.Value)));

    /// <summary>
    /// Value equality, the reserves' tags and the watches compared by content (a dictionary alone compares by reference, and the rules are
    /// rebuilt on every recompute: <c>AccessState.SinceStart</c> compares them). No links and null are equal.
    /// </summary>
    /// <param name="other">The other rules.</param>
    /// <returns><c>true</c> when every setting is the same.</returns>
    public bool Equals(SeatRules? other) =>
        other is not null && OveragePercent == other.OveragePercent && DefaultCapacity == other.DefaultCapacity
        && Same(ReserveTags, other.ReserveTags) && Same(Watches, other.Watches);

    /// <summary>A hash that agrees with <see cref="Equals(SeatRules?)"/>.</summary>
    /// <returns>The hash.</returns>
    public override int GetHashCode() => HashCode.Combine(OveragePercent, DefaultCapacity, ReserveTags?.Count ?? 0, Watches?.Count ?? 0);
}
