using System.Collections.Concurrent;
using TermPoint.Models;

namespace TermPoint.Services.Access.Guidance;

/// <summary>
/// Which pairs of a watch's sections can be together in a full slate in the timetable now, each with one slate that
/// proves it, worked out a pair at a time as asked and kept for the press. It lets the narrowing check in a timetable
/// with some sections moved (<see cref="TogetherHint"/>) skip most of its searches. Thread-safe.
///
/// <para><b>Why.</b> The narrowing check asks, for every pair of sections of every pair of parts, whether some full
/// slate holds both (<see cref="SlateSearch.ExistsWithAll"/>). On a large first-year watch that is thousands of
/// searches a spot, about 90% of judging time (UVic ENG-Y1, 2026-12-14; ledger item notes, "Where a spot's time
/// goes"). A move changes only the moved sections' conflicts, so most answers carry over (see <see cref="TogetherHint"/>).</para>
/// </summary>
internal sealed class TogetherNow
{
    private const char Sep = '\u001f';

    private readonly SlateSearch _now;
    private readonly ConcurrentDictionary<string, Lazy<IReadOnlySet<string>?>> _proofs = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, Lazy<bool>> _avoiding = new(StringComparer.Ordinal);

    /// <summary>Starts an empty record for a watch's slate search in the timetable now.</summary>
    /// <param name="now">The watch's slate search in the timetable now (no freed sections).</param>
    /// <exception cref="ArgumentNullException"><paramref name="now"/> is null.</exception>
    public TogetherNow(SlateSearch now)
    {
        ArgumentNullException.ThrowIfNull(now);
        _now = now;
    }

    /// <summary>The watch's slate search in the timetable now.</summary>
    internal SlateSearch Now => _now;

    /// <summary>
    /// The ids of one full slate now that holds both sections, or null when none does. Worked out once per pair (in
    /// either order); never observes a cancellation token, so a stored answer is always complete.
    /// </summary>
    /// <param name="a">One section.</param>
    /// <param name="b">The other.</param>
    /// <returns>The proof's section ids, or null.</returns>
    internal IReadOnlySet<string>? ProofNow(Section a, Section b) =>
        _proofs.GetOrAdd(PairKey(a, b), _ => new Lazy<IReadOnlySet<string>?>(() =>
            _now.SlateWithAll([a, b]) is { } slate ? slate.Select(s => s.Id).ToHashSet(StringComparer.Ordinal) : null)).Value;

    /// <summary>
    /// Whether some full slate now holds both sections without using any of the given sections. Worked out once per
    /// pair and set (the sections of one press are the same for every spot, so a press asks each pair at most once).
    /// </summary>
    /// <param name="a">One section.</param>
    /// <param name="b">The other.</param>
    /// <param name="avoid">The sections the slate must not use.</param>
    /// <param name="avoidKey">The set's ids, sorted and joined: its cache key.</param>
    /// <returns><c>true</c> when such a slate exists now.</returns>
    internal bool TogetherNowAvoiding(Section a, Section b, IReadOnlySet<string> avoid, string avoidKey) =>
        _avoiding.GetOrAdd(PairKey(a, b) + Sep + avoidKey,
            _ => new Lazy<bool>(() => _now.SlateWithAll([a, b], avoid) is not null)).Value;

    /// <summary>A pair's cache key, the same in either order.</summary>
    private static string PairKey(Section a, Section b) =>
        string.CompareOrdinal(a.Id, b.Id) <= 0 ? a.Id + Sep + b.Id : b.Id + Sep + a.Id;

    /// <summary>The hint for a timetable that differs from the one now only in the given sections.</summary>
    /// <param name="movedIds">Every section whose meetings differ from the timetable now.</param>
    /// <returns>The hint.</returns>
    internal TogetherHint For(IReadOnlyCollection<string> movedIds) => new(this, movedIds);
}

/// <summary>
/// Answers "can these two sections be together in a full slate?" in a timetable that differs from the one now only in
/// some moved sections, from what is known now (<see cref="TogetherNow"/>), or says it must be searched. Exact, never
/// a guess:
/// <list type="bullet">
/// <item>A moved section in the pair: searched as usual.</item>
/// <item>Both unmoved, and some full slate now holds them without a moved section (the remembered proof, or else one
/// searched for in the timetable now, once per press): together still. That slate's sections and their conflicts with
/// each other are unchanged, so it is still a full slate.</item>
/// <item>Both unmoved, and every full slate now that holds them uses a moved section (or there is none): together
/// only by a slate that uses a moved section (one that uses none would have been a full slate now too), so only those
/// are searched: each moved section fixed with the pair.</item>
/// </list>
/// Used only when the two searches have the same candidates in the same groups (<see cref="SlateSearch.SameCandidatesAs"/>),
/// so only conflicts can differ.
/// </summary>
internal sealed class TogetherHint
{
    private readonly TogetherNow _now;
    private readonly IReadOnlyCollection<string> _movedIds;
    private readonly HashSet<string> _moved;
    private readonly string _movedKey;

    /// <summary>Creates the hint (see <see cref="TogetherNow.For"/>).</summary>
    internal TogetherHint(TogetherNow now, IReadOnlyCollection<string> movedIds)
    {
        _now = now;
        _movedIds = movedIds;
        _moved = movedIds.ToHashSet(StringComparer.Ordinal);
        _movedKey = string.Join('\u001e', _moved.Order(StringComparer.Ordinal));
    }

    /// <summary>Whether the hint applies to a search: same candidates, groups and campus rule as now, nothing freed.</summary>
    /// <param name="search">The search in the moved timetable.</param>
    /// <returns><c>true</c> when <see cref="Together"/> may be used with it.</returns>
    internal bool Fits(SlateSearch search) => _now.Now.SameCandidatesAs(search);

    /// <summary>
    /// Whether two sections can be together in a full slate of <paramref name="search"/> (see the class remarks).
    /// </summary>
    /// <param name="search">The search in the moved timetable; <see cref="Fits"/> must hold.</param>
    /// <param name="a">One section (as in <paramref name="search"/>).</param>
    /// <param name="b">The other.</param>
    /// <returns>The answer, exactly what <see cref="SlateSearch.ExistsWithAll"/> would give.</returns>
    internal bool Together(SlateSearch search, Section a, Section b)
    {
        if (_moved.Contains(a.Id) || _moved.Contains(b.Id)) return search.ExistsWithAll([a, b]);
        var proof = _now.ProofNow(a, b);
        if (proof is not null && (!proof.Overlaps(_moved) || _now.TogetherNowAvoiding(a, b, _moved, _movedKey))) return true;
        foreach (string id in _movedIds)
            if (search.Candidate(id) is { } m && search.ExistsWithAll([a, b, m])) return true;
        return false;
    }
}
