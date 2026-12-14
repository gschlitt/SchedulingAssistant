using TermPoint.Services.Access;
using TermPoint.Services.Access.Guidance;

namespace TermPoint.Tests;

/// <summary>
/// A group of students who each take one of several options, for the brute-force seating: a watch's students (options
/// are its full slates) or some outside students (options are single sections).
/// </summary>
/// <param name="Students">How many students.</param>
/// <param name="Options">What one student may take: each option is the ids of the sections the student sits in.</param>
internal sealed record SeatDemand(int Students, IReadOnlyList<IReadOnlyList<string>> Options);

/// <summary>One sized watch as the oracle's seat state sees it.</summary>
/// <param name="WatchId">The watch's tag id.</param>
/// <param name="Status">Whether the watch is counted in seats, and if not why not (never a solver status: the oracle has no solver).</param>
/// <param name="AloneShort">The fewest extra seats, in whole students, to seat the watch alone (0 when not counted).</param>
/// <param name="GroupId">The group the watch is in; null when not counted.</param>
internal sealed record OracleSeatWatch(string WatchId, SeatStatus Status, int AloneShort, string? GroupId);

/// <summary>Counted watches that share a course part, seated together.</summary>
/// <param name="GroupId">The group's id: its smallest watch id (ordinal).</param>
/// <param name="WatchIds">The group's watches, ordinal sorted.</param>
/// <param name="SharedShort">Whole seats short together beyond the sum of what each is short alone, never below 0.</param>
internal sealed record OracleSeatGroup(string GroupId, IReadOnlyList<string> WatchIds, int SharedShort);

/// <summary>
/// The oracle's seat state of one timetable: which watches are counted in seats, how many whole seats each is short
/// alone, and the groups' shared shortages. Outside students and signups are not part of it (see
/// <see cref="GuidanceOracle"/>). Immutable.
/// </summary>
/// <param name="Watches">Every sized watch, ordinal by id.</param>
/// <param name="Groups">The groups of counted watches, ordered by id.</param>
/// <param name="Skipped">Whether some seating was too large to brute-force within the budget, so the figures cannot be trusted.</param>
internal sealed record OracleSeats(IReadOnlyList<OracleSeatWatch> Watches, IReadOnlyList<OracleSeatGroup> Groups, bool Skipped)
{
    /// <summary>The seat facts of a sized watch.</summary>
    /// <param name="watchId">The watch's tag id.</param>
    /// <returns>The facts; null when the watch has no size.</returns>
    public OracleSeatWatch? Of(string watchId) => Watches.FirstOrDefault(w => w.WatchId == watchId);

    /// <summary>Whether a watch is counted in seats.</summary>
    /// <param name="watchId">The watch's tag id.</param>
    /// <returns><c>true</c> when it is sized and counted.</returns>
    public bool IsCounted(string watchId) => Of(watchId)?.Status == SeatStatus.Counted;
}

/// <summary>The seat part of the layer-2 oracle: whole-student brute force and the seat harm comparisons.</summary>
internal static partial class GuidanceOracle
{
    /// <summary>The most search nodes one brute-force seating may use before it is given up (and counted as skipped).</summary>
    public const long DefaultSeatBudget = 4_000_000;

    /// <summary>Thrown inside the seating search when it runs past its node budget.</summary>
    private sealed class BudgetExceeded : Exception;

    /// <summary>
    /// The fewest extra seats, in whole students, so that every student of every demand sits in one of their options and
    /// no section holds more than its seats: the least total overflow over every way to place every student. Tried
    /// obviously: for 0, 1, 2, ... extra seats, depth-first over the students (those of one demand are
    /// interchangeable, so taken in non-decreasing option order), pruned once the overflow passes the allowance.
    /// </summary>
    /// <param name="demands">The students, in groups.</param>
    /// <param name="seatsOf">A section's whole seats; null for no limit.</param>
    /// <param name="nodeBudget">The most search nodes to use.</param>
    /// <returns>The fewest extra seats; null when the search ran past the budget.</returns>
    /// <exception cref="ArgumentException">A demand with students has no option.</exception>
    public static int? FewestExtraSeats(IReadOnlyList<SeatDemand> demands, Func<string, int?> seatsOf, long nodeBudget = DefaultSeatBudget)
    {
        if (demands.Any(d => d.Students > 0 && d.Options.Count == 0)) throw new ArgumentException("A demand has no option.", nameof(demands));
        var ids = demands.SelectMany(d => d.Options.SelectMany(o => o)).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToList();
        var index = ids.Select((id, i) => (id, i)).ToDictionary(x => x.id, x => x.i, StringComparer.Ordinal);
        var seats = ids.Select(seatsOf).ToArray();
        var students = new List<(int[][] Options, bool SameAsPrevious)>();
        foreach (var d in demands.OrderBy(d => d.Options.Count))
        {
            var options = d.Options.Select(o => o.Select(id => index[id]).ToArray()).ToArray();
            for (int n = 0; n < d.Students; n++) students.Add((options, n > 0));
        }
        var load = new int[ids.Count];
        long nodes = 0;

        bool Go(int i, int previous, int penalty, int allowance)
        {
            if (i == students.Count) return true;
            var (options, same) = students[i];
            for (int o = same ? previous : 0; o < options.Length; o++)
            {
                if (++nodes > nodeBudget) throw new BudgetExceeded();
                int added = 0;
                foreach (int s in options[o])
                    if (++load[s] > (seats[s] ?? int.MaxValue)) added++;
                bool ok = penalty + added <= allowance && Go(i + 1, o, penalty + added, allowance);
                foreach (int s in options[o]) load[s]--;
                if (ok) return true;
            }
            return false;
        }

        try
        {
            for (int allowance = 0; ; allowance++)
                if (Go(0, 0, 0, allowance)) return allowance;
        }
        catch (BudgetExceeded)
        {
            return null;
        }
    }

    /// <summary>
    /// The seat shortages a state has beyond a baseline (restated from <c>SeatHarm.Since</c>, without registration
    /// risk): for each sized watch counted in both, a <see cref="HarmKind.SeatShortage"/> when its alone shortage rose by
    /// at least one whole seat; for each group present in both (matched by its smallest watch id) and counted
    /// throughout, one with <see cref="ShortCause.Shared"/> when the shared shortage rose (watch = the group's id,
    /// with-watches = the other members). Sections and cause are not given (the oracle does not compare them).
    /// </summary>
    /// <param name="start">The baseline seat state.</param>
    /// <param name="now">The seat state compared.</param>
    /// <returns>The harms.</returns>
    public static List<Harm> SeatSince(OracleSeats start, OracleSeats now)
    {
        var harms = new List<Harm>();
        foreach (var n in now.Watches)
        {
            if (!now.IsCounted(n.WatchId) || !start.IsCounted(n.WatchId)) continue;
            int was = start.Of(n.WatchId)!.AloneShort;
            if (n.AloneShort <= was) continue;
            harms.Add(new Harm(HarmKind.SeatShortage, n.WatchId, [], Basis: GuidanceBasis.Seats, SeatsWas: was, SeatsNow: n.AloneShort));
        }
        foreach (var g in now.Groups)
        {
            var before = start.Groups.FirstOrDefault(x => x.GroupId == g.GroupId);
            if (before is null || !g.WatchIds.All(now.IsCounted) || !before.WatchIds.All(start.IsCounted)) continue;
            if (g.SharedShort <= before.SharedShort) continue;
            harms.Add(new Harm(HarmKind.SeatShortage, g.GroupId, [], Basis: GuidanceBasis.Seats, Cause: ShortCause.Shared,
                SeatsWas: before.SharedShort, SeatsNow: g.SharedShort, WithWatchIds: g.WatchIds.Where(id => id != g.GroupId).ToList()));
        }
        return harms;
    }

    /// <summary>
    /// The seat shortages a spot adds (restated from <c>SeatHarm.New</c>, without registration risk): those of
    /// <see cref="SeatSince"/> from the start to the spot that the timetable now does not already have, or has less of; a
    /// harm already there counts only when the spot's figure is higher, and is reported from now's figure.
    /// </summary>
    /// <param name="start">The seat state at the route's start.</param>
    /// <param name="now">The seat state now.</param>
    /// <param name="spot">The seat state with the spot dropped.</param>
    /// <returns>The new shortages.</returns>
    public static List<Harm> SeatNew(OracleSeats start, OracleSeats now, OracleSeats spot)
    {
        var nowHarms = SeatSince(start, now);
        var added = new List<Harm>();
        foreach (var harm in SeatSince(start, spot))
        {
            var already = nowHarms.FirstOrDefault(h => h.WatchId == harm.WatchId && (h.Cause == ShortCause.Shared) == (harm.Cause == ShortCause.Shared));
            if (already is null) added.Add(harm);
            else if (harm.SeatsNow > already.SeatsNow) added.Add(harm with { SeatsWas = already.SeatsNow });
        }
        return added;
    }

    /// <summary>
    /// The watches counted in seats at the start that a state cannot judge (restated from <c>SeatHarm.Unchecked</c>,
    /// without signups): their status there is "too many weeks" or "not checked".
    /// </summary>
    /// <param name="start">The seat state at the route's start.</param>
    /// <param name="state">The seat state judged.</param>
    /// <returns>The watch ids, ordinal sorted.</returns>
    public static List<string> SeatUnchecked(OracleSeats start, OracleSeats state) =>
        start.Watches.Where(w => w.Status == SeatStatus.Counted
                && state.Of(w.WatchId)?.Status is SeatStatus.TooManyWeeks or SeatStatus.NotChecked)
            .Select(w => w.WatchId).Order(StringComparer.Ordinal).ToList();
}
