namespace TermPoint.Services.Access.Guidance;

/// <summary>
/// The slates a route's seat programs start from: for each counted watch, the full slates its seat programs ended with
/// at the route's start (<see cref="RouteStart.SeatsAtStart"/>). Immutable; thread-safe.
///
/// <para><b>Why seeds exist.</b> The seat check solves a linear program by column generation
/// (<see cref="SeatCheck"/>) and, from a bare start, needs about thirty rounds, each solving afresh. A move of one
/// section leaves most of a watch's good slates good, so starting from the slates the program ended with at the start
/// of the route saves almost all the rounds.</para>
///
/// <para><b>Fixed for the route.</b> Every seat state worked out for a route is built with the same seeds: the press's
/// base state and spot states, the states after a drop, and <see cref="VerdictCheck"/>'s from-scratch states. Seeds
/// never come from a spot's state, so an answer never depends on thread timing or on the order spots are judged. The
/// check gets them too for a reason that is not speed: the optimum (the extra seats) does not depend on where the
/// program starts, but WHICH best seating the solver finds does when several tie, and so which sections a harm names.
/// The map and the check must start the same way or the check reports false disagreements.</para>
///
/// <para><b>Stale seeds are harmless.</b> After a move a seed may no longer be a full slate of the watch (two of its
/// sections now clash); <see cref="SeatModel"/> drops such seeds (<see cref="SlateSearch.IsFullSlate"/>). A seed that
/// is still a full slate is a valid column whatever else changed, so it can never change an optimum.</para>
/// </summary>
internal sealed class SeatSeeds
{
    private static readonly IReadOnlyList<IReadOnlyList<string>> NoSlates = [];

    private readonly IReadOnlyDictionary<string, IReadOnlyList<IReadOnlyList<string>>> _byWatch;

    /// <summary>Seeds that give no watch any slate: every program starts from the covering walk alone.</summary>
    public static SeatSeeds Empty { get; } = new(new Dictionary<string, IReadOnlyList<IReadOnlyList<string>>>());

    /// <summary>Wraps ready-made seeds.</summary>
    /// <param name="byWatch">Each watch id and its slates (section ids, in the watch's group order), in the order they are tried.</param>
    /// <exception cref="ArgumentNullException"><paramref name="byWatch"/> is null.</exception>
    public SeatSeeds(IReadOnlyDictionary<string, IReadOnlyList<IReadOnlyList<string>>> byWatch)
    {
        _byWatch = byWatch ?? throw new ArgumentNullException(nameof(byWatch));
    }

    /// <summary>The seed slates of a watch, in the order they are tried.</summary>
    /// <param name="watchId">The watch's tag id.</param>
    /// <returns>The slates; empty for a watch with no seeds.</returns>
    public IReadOnlyList<IReadOnlyList<string>> For(string watchId) =>
        _byWatch.TryGetValue(watchId, out var slates) ? slates : NoSlates;

    /// <summary>The watches that have at least one seed slate, ordinal sorted. For tests.</summary>
    public IReadOnlyList<string> WatchIds => _byWatch.Where(p => p.Value.Count > 0).Select(p => p.Key).Order(StringComparer.Ordinal).ToList();

    /// <summary>
    /// Collects seeds in order: for each watch, its pieces' slates one after the other, each slate kept once (the first
    /// time it appears), so the result does not depend on how many programs happened to hold the same slate.
    /// </summary>
    /// <param name="pieces">Pairs of a watch id and some of its slates; a watch may appear several times (its alone program first, then its together program).</param>
    /// <returns>The seeds.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="pieces"/> is null.</exception>
    public static SeatSeeds From(IEnumerable<(string WatchId, IReadOnlyList<IReadOnlyList<string>> Slates)> pieces)
    {
        ArgumentNullException.ThrowIfNull(pieces);
        var lists = new Dictionary<string, List<IReadOnlyList<string>>>(StringComparer.Ordinal);
        var seen = new HashSet<(string, string)>();
        foreach (var (watchId, slates) in pieces)
        {
            if (!lists.TryGetValue(watchId, out var list)) lists[watchId] = list = [];
            foreach (var slate in slates)
                if (seen.Add((watchId, SeatCheck.SlateKey(slate)))) list.Add(slate);
        }
        return new SeatSeeds(lists.ToDictionary(p => p.Key, p => (IReadOnlyList<IReadOnlyList<string>>)p.Value, StringComparer.Ordinal));
    }
}
