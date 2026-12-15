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
    private readonly ConcurrentDictionary<string, Lazy<bool[,]>> _avoidTables = new(StringComparer.Ordinal);

    /// <summary>Starts an empty record for a watch's slate search in the timetable now.</summary>
    /// <param name="now">The watch's slate search in the timetable now (no freed sections).</param>
    /// <exception cref="ArgumentNullException"><paramref name="now"/> is null.</exception>
    public TogetherNow(SlateSearch now)
    {
        ArgumentNullException.ThrowIfNull(now);
        _now = now;
    }

    /// <summary>
    /// Starts the record for a timetable that differs from <paramref name="previous"/>'s only in some changed sections,
    /// keeping what a change of only those sections cannot undo (Greg, 2026-12-14: after a drop, only what touches the
    /// moved section needs work):
    /// <list type="bullet">
    /// <item>A proof that uses none of them is kept: its sections and their conflicts with each other are unchanged, so
    /// it is still a full slate.</item>
    /// <item>A proof that uses one is repaired when asked for: each changed section swapped for a section of its group
    /// that fits the rest (<see cref="SlateSearch.Repaired"/>), and searched for afresh only when none fits.</item>
    /// <item>"Not together" (or "stranded") is kept for sections that did not change, unless a slate through a changed
    /// section now joins them: a slate that uses no changed section would have been one before too. So asking again
    /// costs one quick check per changed section instead of a search that must rule out every slate.</item>
    /// </list>
    /// The answers that avoid a press's sections are not kept. Keeps nothing when the two searches differ in their
    /// candidates (<see cref="SlateSearch.SameCandidatesAs"/>).
    /// </summary>
    /// <param name="now">The watch's slate search in the new timetable.</param>
    /// <param name="previous">The record of the timetable before.</param>
    /// <param name="changedIds">Every section that may differ between the two timetables.</param>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    public TogetherNow(SlateSearch now, TogetherNow previous, IReadOnlySet<string> changedIds) : this(now)
    {
        ArgumentNullException.ThrowIfNull(previous);
        ArgumentNullException.ThrowIfNull(changedIds);
        Outcomes = previous.Outcomes;
        if (!previous._now.SameCandidatesAs(now)) return;
        _changed = changedIds;
        _before = new Dictionary<string, IReadOnlySet<string>?>(StringComparer.Ordinal);
        foreach (var (key, proof) in previous._proofs)
        {
            if (!proof.IsValueCreated) continue;
            if (proof.Value is { } slate && !slate.Overlaps(changedIds)) _proofs.TryAdd(key, proof);
            else _before[key] = proof.Value;
        }
    }

    /// <summary>The sections changed since the record this one was carried from; null when nothing was carried.</summary>
    private readonly IReadOnlySet<string>? _changed;

    /// <summary>
    /// The answers carried from the timetable before that may need work (see the constructor): a proof that used a
    /// changed section, or null for "not together". Read only; null when nothing was carried.
    /// </summary>
    private readonly Dictionary<string, IReadOnlySet<string>?>? _before;

    /// <summary>
    /// Finds a full slate holding the given sections, as section ids, or null when there is none: from what was carried
    /// across a change when it settles the answer (see the constructor), else by a search.
    /// </summary>
    /// <param name="key">The sections' key in the record.</param>
    /// <param name="fixedSections">The sections (one or two).</param>
    /// <returns>The slate's ids, or null.</returns>
    private IReadOnlySet<string>? Find(string key, IReadOnlyList<Section> fixedSections)
    {
        if (_before is not null && _changed is not null && _before.TryGetValue(key, out var was)
            && !fixedSections.Any(s => _changed.Contains(s.Id)))
        {
            if (was is null)
            {
                bool joined = false;
                foreach (string id in _changed)
                    if (_now.Candidate(id) is { } m && _now.ExistsWithAll([.. fixedSections, m])) { joined = true; break; }
                if (!joined) return null;
            }
            else if (_now.Repaired(was, _changed) is { } repaired)
                return repaired.Select(s => s.Id).ToHashSet(StringComparer.Ordinal);
        }
        return _now.SlateWithAll(fixedSections) is { } slate ? slate.Select(s => s.Id).ToHashSet(StringComparer.Ordinal) : null;
    }

    /// <summary>The watch's slate search in the timetable now.</summary>
    internal SlateSearch Now => _now;

    /// <summary>
    /// The narrowing check's answers for pairs of parts, by everything they depend on (<see cref="Narrowing"/>): shared
    /// by every timetable of the route, since an answer can never go stale.
    /// </summary>
    internal ConcurrentDictionary<string, object> Outcomes { get; } = new(StringComparer.Ordinal);

    /// <summary>A full slate now holding one section, as its section ids, or null when the section is stranded now (worked out once).</summary>
    /// <param name="a">The section.</param>
    /// <returns>The slate, or null.</returns>
    internal IReadOnlySet<string>? ProofNow(Section a) =>
        _proofs.GetOrAdd(a.Id, key => new Lazy<IReadOnlySet<string>?>(() => Find(key, [a]))).Value;

    /// <summary>Whether a full slate now holds a section and none of <paramref name="avoid"/> (worked out once per key).</summary>
    /// <param name="a">The section.</param>
    /// <param name="avoid">The sections the slate must not use.</param>
    /// <param name="avoidKey">A key naming <paramref name="avoid"/>.</param>
    /// <returns><c>true</c> when such a slate exists.</returns>
    internal bool InFullNowAvoiding(Section a, IReadOnlySet<string> avoid, string avoidKey) =>
        _avoiding.GetOrAdd(a.Id + Sep + avoidKey,
            _ => new Lazy<bool>(() => _now.SlateWithAll([a], avoid) is not null)).Value;

    /// <summary>
    /// For two of the watch's groups, by candidate index: whether the two candidates are both unmoved and together now
    /// in a full slate that uses no moved section (then they are together after the move too). Worked out once per
    /// pair of groups and moved sections, so every spot of a press shares it.
    /// </summary>
    /// <param name="gi">The first group's index in the watch's groups.</param>
    /// <param name="gj">The second group's index.</param>
    /// <param name="first">The first group.</param>
    /// <param name="second">The second group.</param>
    /// <param name="moved">The moved sections.</param>
    /// <param name="movedKey">A key naming <paramref name="moved"/>.</param>
    /// <returns>The table, first group's candidates by second's.</returns>
    internal bool[,] AvoidTable(int gi, int gj, ComponentGroup first, ComponentGroup second, IReadOnlySet<string> moved, string movedKey) =>
        _avoidTables.GetOrAdd(gi.ToString(System.Globalization.CultureInfo.InvariantCulture) + Sep + gj.ToString(System.Globalization.CultureInfo.InvariantCulture) + Sep + movedKey,
            _ => new Lazy<bool[,]>(() =>
            {
                var table = new bool[first.Candidates.Count, second.Candidates.Count];
                for (int x = 0; x < first.Candidates.Count; x++)
                {
                    var a = first.Candidates[x];
                    if (moved.Contains(a.Id)) continue;
                    for (int y = 0; y < second.Candidates.Count; y++)
                    {
                        var b = second.Candidates[y];
                        if (moved.Contains(b.Id)) continue;
                        var proof = ProofNow(a, b);
                        table[x, y] = proof is not null && (!proof.Overlaps(moved) || TogetherNowAvoiding(a, b, moved, movedKey));
                    }
                }
                return table;
            })).Value;

    /// <summary>
    /// The ids of one full slate now that holds both sections, or null when none does. Worked out once per pair (in
    /// either order); never observes a cancellation token, so a stored answer is always complete.
    /// </summary>
    /// <param name="a">One section.</param>
    /// <param name="b">The other.</param>
    /// <returns>The proof's section ids, or null.</returns>
    internal IReadOnlySet<string>? ProofNow(Section a, Section b) =>
        _proofs.GetOrAdd(PairKey(a, b), key => new Lazy<IReadOnlySet<string>?>(() => Find(key, [a, b]))).Value;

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
        return ThroughMoved(search, a, b);
    }

    /// <summary>
    /// <see cref="Together"/> for two candidates of two groups, by candidate index, using the press's shared table
    /// (<see cref="TogetherNow.AvoidTable"/>) for the answers that hold whatever the moved sections' times.
    /// </summary>
    /// <param name="search">The search in the moved timetable; <see cref="Fits"/> must hold.</param>
    /// <param name="table">The shared table for the two groups (from <see cref="AvoidTableFor"/>).</param>
    /// <param name="a">The first group's candidate (as in <paramref name="search"/>).</param>
    /// <param name="x">Its index in the first group's candidates.</param>
    /// <param name="b">The second group's candidate.</param>
    /// <param name="y">Its index in the second group's candidates.</param>
    /// <returns>The answer, exactly <see cref="Together"/>'s.</returns>
    internal bool Together(SlateSearch search, bool[,] table, Section a, int x, Section b, int y)
    {
        if (table[x, y]) return true;
        if (_moved.Contains(a.Id) || _moved.Contains(b.Id)) return search.ExistsWithAll([a, b]);
        return ThroughMoved(search, a, b);
    }

    /// <summary>The shared table for two of the watch's groups (see <see cref="TogetherNow.AvoidTable"/>).</summary>
    internal bool[,] AvoidTableFor(int gi, int gj, ComponentGroup first, ComponentGroup second) =>
        _now.AvoidTable(gi, gj, first, second, _moved, _movedKey);

    /// <summary>The narrowing answers shared by the route (<see cref="TogetherNow.Outcomes"/>).</summary>
    internal System.Collections.Concurrent.ConcurrentDictionary<string, object> Outcomes => _now.Outcomes;

    /// <summary>
    /// Whether a section is in some full slate of <paramref name="search"/>: exactly <see cref="SlateSearch.ExistsWith"/>'s
    /// answer, by the same reasoning as <see cref="Together"/> (a full slate now that uses no moved section is still one).
    /// </summary>
    /// <param name="search">The search in the moved timetable; <see cref="Fits"/> must hold.</param>
    /// <param name="a">The section (as in <paramref name="search"/>).</param>
    /// <returns>The answer.</returns>
    internal bool InFull(SlateSearch search, Section a)
    {
        if (_moved.Contains(a.Id)) return search.ExistsWith(a);
        var proof = _now.ProofNow(a);
        if (proof is not null && (!proof.Overlaps(_moved) || _now.InFullNowAvoiding(a, _moved, _movedKey))) return true;
        foreach (string id in _movedIds)
            if (search.Candidate(id) is { } m && search.ExistsWithAll([a, m])) return true;
        return false;
    }

    /// <summary>Whether two unmoved sections are together in a full slate that uses a moved section.</summary>
    private bool ThroughMoved(SlateSearch search, Section a, Section b)
    {
        foreach (string id in _movedIds)
            if (search.Candidate(id) is { } m && search.ExistsWithAll([a, b, m])) return true;
        return false;
    }
}
