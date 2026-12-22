using System.Collections.Concurrent;
using System.Text;
using TermPoint.Models;

namespace TermPoint.Services.Access.Guidance;

/// <summary>
/// Remembers work done while judging the spots of one press, so spots that share it do not repeat it. One per press
/// and state; never reused across states: <see cref="SpotJudge.Judge"/> refuses a cache made for another route,
/// timetable or problem (the access-route wireframe reused a cache across steps and gave stale answers).
///
/// <para><b>What is shared.</b> A watch's facts depend only on its clash graph: the timetable now, with the moved
/// sections' rows replaced. So a state's facts are keyed by the watch plus, for each moved section the watch
/// covers (ordinal order): its id, whether it has a time, and the ordinally sorted ids of the watch's covered
/// sections it conflicts with in that state (<see cref="SectionOverlap.Conflicts"/>, which honours permits; the
/// campus rule cannot change with a move, except that a section with no time is not in person, which "has a time"
/// covers). Two moves that leave a section in the same set of clashes share one set of facts, however different
/// their days and times. A state's facts that are not shared still reuse, for the narrowing check, which pairs of
/// sections can be together now (<see cref="TogetherNow"/>). With no moved section covered, the facts are the ones
/// now. Whether a watch problem is fixed is cached the same way.</para>
///
/// <para><b>Seats.</b> The seat state of a judged state (<see cref="SeatsIn"/>) depends only on the watches' clash graphs
/// and the sections' seats, and a move changes only the former, so it is keyed by the facts keys of every watch of the
/// route put together: two states with the same key share one seat state. The press's <see cref="SeatMemo"/> shares
/// the finer pieces (a seat group no move touches is never solved or simulated again). The drag-first judge asks for
/// the seats alone first (<see cref="SeatsOnlyIn"/>, no signups); the full state for a key is then finished from that
/// entry (<see cref="SeatState.WithSignups"/>), so the seat check is solved once per key whichever is asked first.</para>
///
/// <para><b>Thread safety and cancellation.</b> Every entry is a <see cref="Lazy{T}"/> in a
/// <see cref="ConcurrentDictionary{TKey, TValue}"/>, so spots may be judged on several threads and each piece of
/// work is done once. Cached work never observes a cancellation token: an <see cref="OperationCanceledException"/>
/// stored in an entry would poison it for every later spot of the press.</para>
/// </summary>
public sealed class SpotCache
{
    private readonly RouteStart _route;
    private readonly AccessInputs _now;
    private readonly RouteProblem _current;
    private readonly Lazy<IReadOnlyDictionary<string, Section>> _nowById;
    private readonly Lazy<IReadOnlyList<AccessWatch>> _watches;
    private readonly Lazy<bool> _fixesNow;
    private readonly ConcurrentDictionary<string, Lazy<IReadOnlyList<Section>>> _covered;
    private readonly ConcurrentDictionary<string, Lazy<WatchFacts>> _factsNow;
    private readonly ConcurrentDictionary<string, Lazy<WatchFacts>> _factsIn;
    private readonly ConcurrentDictionary<string, Lazy<TogetherNow>> _togetherNow;
    private readonly ConcurrentDictionary<string, Lazy<ReachSide?>> _reachBefore;
    private readonly ConcurrentDictionary<string, Lazy<ReachSide?>> _reachIn;
    private readonly ConcurrentDictionary<string, Lazy<bool>> _fixes = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<int, Lazy<bool>> _sectionProblemFixedNow = new();
    private readonly ConcurrentDictionary<string, Lazy<SeatState>> _seatsIn;
    private readonly ConcurrentDictionary<string, Lazy<(SeatModel Model, SeatState State)>> _seatsOnlyIn;
    private readonly Lazy<SeatState> _seatsNow;

    /// <summary>Creates the cache for the spots of one press.</summary>
    /// <param name="route">The route's start.</param>
    /// <param name="now">The timetable now.</param>
    /// <param name="current">The problem being solved.</param>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    public SpotCache(RouteStart route, AccessInputs now, RouteProblem current) : this(route, now, current, null)
    {
    }

    /// <summary>
    /// A cache for a new timetable or a new problem on the same route, starting from what <paramref name="previous"/>
    /// already knows that cannot have changed (Greg, 2026-12-14: the first drag after a drop must not start from
    /// nothing). The answers are exactly a fresh cache's; only the work differs.
    /// <list type="bullet">
    /// <item><b>Same timetable</b> (a new problem, or the same): everything but "does it fix the problem?" is shared,
    /// since a watch's facts, the proof slates and the seat states depend on the timetable alone.</item>
    /// <item><b>A changed timetable</b> made from the same saved semester (<see cref="AccessInputs.SameSemesterAs"/>;
    /// the changed sections are those that are not the same object in both): a watch that covers no changed section has
    /// the same facts now and in every state, so they are kept; every proof slate that uses no changed section is kept
    /// (<see cref="TogetherNow"/>); and the seat work, keyed by content (<see cref="SeatMemo"/>), is kept whole.</item>
    /// <item>Anything else (another route, another semester, sections added or removed): a fresh cache.</item>
    /// </list>
    /// </summary>
    /// <param name="previous">The cache of the timetable before (or of another problem on this one).</param>
    /// <param name="now">The timetable now.</param>
    /// <param name="current">The problem being solved.</param>
    /// <returns>The new cache.</returns>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    public static SpotCache After(SpotCache previous, AccessInputs now, RouteProblem current)
    {
        ArgumentNullException.ThrowIfNull(previous);
        return new SpotCache(previous._route, now, current, previous);
    }

    /// <summary>The constructor behind <see cref="SpotCache(RouteStart, AccessInputs, RouteProblem)"/> and <see cref="After"/>.</summary>
    private SpotCache(RouteStart route, AccessInputs now, RouteProblem current, SpotCache? previous)
    {
        _route = route ?? throw new ArgumentNullException(nameof(route));
        _now = now ?? throw new ArgumentNullException(nameof(now));
        _current = current ?? throw new ArgumentNullException(nameof(current));
        var changed = previous is null ? null : ChangedSince(previous._now, now);
        if (previous is not null && changed is { Count: 0 })
        {
            _covered = previous._covered;
            _factsNow = previous._factsNow;
            _factsIn = previous._factsIn;
            _togetherNow = previous._togetherNow;
            _seatsIn = previous._seatsIn;
            _seatsOnlyIn = previous._seatsOnlyIn;
            _reachBefore = previous._reachBefore;
            _reachIn = previous._reachIn;
            Memo = previous.Memo;
        }
        else
        {
            _covered = new(StringComparer.Ordinal);
            _factsNow = new(StringComparer.Ordinal);
            _factsIn = new(StringComparer.Ordinal);
            _togetherNow = new(StringComparer.Ordinal);
            _seatsIn = new(StringComparer.Ordinal);
            _seatsOnlyIn = new(StringComparer.Ordinal);
            _reachBefore = new(StringComparer.Ordinal);
            _reachIn = new(StringComparer.Ordinal);
            Memo = previous is not null && changed is not null ? previous.Memo : new SeatMemo();
        }
        _nowById = new Lazy<IReadOnlyDictionary<string, Section>>(() =>
        {
            var map = new Dictionary<string, Section>(StringComparer.Ordinal);
            foreach (var s in _now.Sections) map.TryAdd(s.Id, s);
            return map;
        });
        _watches = new Lazy<IReadOnlyList<AccessWatch>>(() =>
            _route.StartedWith.Concat(_route.WatchesOn).DistinctBy(w => w.TagId, StringComparer.Ordinal).ToList());
        _fixesNow = new Lazy<bool>(() => WatchProblems.IsFixed(_current, _route, _now));
        _seatsNow = previous is not null && changed is { Count: 0 }
            ? previous._seatsNow
            : new Lazy<SeatState>(() => ReferenceEquals(_now, _route.Inputs)
                ? _route.SeatsAtStart
                : SeatState.Of(_now, _route.AllWatches, Memo, _route.Seeds));
        if (previous is not null && changed is { Count: > 0 }) CarryAcross(previous, changed);
    }

    /// <summary>
    /// The ids of the sections that may differ between two timetables of the same saved semester: those that are not
    /// the same object in both. Null when nothing can be carried: another semester, or a section added or removed.
    /// </summary>
    private static HashSet<string>? ChangedSince(AccessInputs before, AccessInputs now)
    {
        if (!before.SameSemesterAs(now) || before.Sections.Count != now.Sections.Count) return null;
        var old = new Dictionary<string, Section>(StringComparer.Ordinal);
        foreach (var s in before.Sections) old.TryAdd(s.Id, s);
        var changed = new HashSet<string>(StringComparer.Ordinal);
        foreach (var s in now.Sections)
        {
            if (!old.TryGetValue(s.Id, out var was)) return null;
            if (!ReferenceEquals(was, s)) changed.Add(s.Id);
        }
        return changed;
    }

    /// <summary>
    /// Keeps what a change of some sections cannot have touched (see <see cref="After"/>): for each watch that covers
    /// none of them, before or after, its facts now and in every state already worked out (a state's key names only
    /// the watch's own sections, which are the same objects in both timetables); and for every watch, the proof slates
    /// that use none of them.
    /// </summary>
    private void CarryAcross(SpotCache previous, HashSet<string> changed)
    {
        var before = changed.Select(previous.NowSection).OfType<Section>().ToList();
        var after = changed.Select(NowSection).OfType<Section>().ToList();
        foreach (var w in _route.AllWatches)
        {
            if (previous._togetherNow.TryGetValue(w.TagId, out var together) && together.IsValueCreated)
            {
                var was = together.Value;
                _togetherNow.TryAdd(w.TagId, new Lazy<TogetherNow>(() => new TogetherNow(WatchSearch.Of(_now, w).Search, was, changed)));
            }
            if (before.Any(w.Covers) || after.Any(w.Covers)) continue;
            if (previous._factsNow.TryGetValue(w.TagId, out var facts) && facts.IsValueCreated) _factsNow.TryAdd(w.TagId, facts);
            if (previous._covered.TryGetValue(w.TagId, out var covered) && covered.IsValueCreated) _covered.TryAdd(w.TagId, covered);
            string prefix = w.TagId + '\u001e';
            foreach (var (key, value) in previous._factsIn)
                if (value.IsValueCreated && key.StartsWith(prefix, StringComparison.Ordinal)) _factsIn.TryAdd(key, value);
            // A section's reach in a watch no changed section touches is the same too (both sides depend on that
            // watch's search alone).
            foreach (var (key, value) in previous._reachBefore)
                if (value.IsValueCreated && key.StartsWith(prefix, StringComparison.Ordinal)) _reachBefore.TryAdd(key, value);
            foreach (var (key, value) in previous._reachIn)
                if (value.IsValueCreated && key.StartsWith(prefix, StringComparison.Ordinal)) _reachIn.TryAdd(key, value);
        }
    }

    /// <summary>
    /// The "before" side of a moved section's reach in a watch: how many of each other part's sections it can be in a
    /// full slate with in the timetable now, and whether it is in any full slate. Worked out once per press and
    /// (section, watch), whatever the spot, by asking the watch's search directly (<see cref="ReachMath.Direct"/>). The
    /// press's proof slates (<see cref="TogetherNow.ProofNow(Section, Section)"/>) answer the same question, but they
    /// build a slate for every pair: on UVic ENG-Y1 that took about 0.83 s for ENGR120 A01 against at most 15 ms asked
    /// directly (probe, 2026-12-15). Never observes a cancellation token (see the class remarks).
    /// </summary>
    /// <param name="watch">The watch.</param>
    /// <param name="sectionId">The section's id.</param>
    /// <returns>The side; null when the watch is not fully checked now or the section is not one of its candidates.</returns>
    internal ReachSide? ReachBefore(AccessWatch watch, string sectionId) =>
        _reachBefore.GetOrAdd(watch.TagId + '\u001e' + sectionId, _ => new Lazy<ReachSide?>(() =>
        {
            // The search's own status, not FactsNow: that would work out the watch's whole facts (narrowing and all;
            // about 0.8 s on UVic ENG-Y1) only to read the status.
            var search = WatchSearch.Of(_now, watch);
            return search.Status == WatchStatus.Checked ? ReachMath.Direct(search.Search, sectionId) : null;
        })).Value;

    /// <summary>
    /// The "after" side of a moved section's reach in a watch, in a state where that section has moved: asked directly
    /// of the state's search (a moved section's pairs are not answered by what is known now, see <see cref="TogetherHint"/>).
    /// Worked out once for every state with the same clashes among the watch's sections (as <see cref="FactsIn"/> is).
    /// Never observes a cancellation token.
    /// </summary>
    /// <param name="watch">The watch; it must cover the section.</param>
    /// <param name="state">The state.</param>
    /// <param name="sectionId">The moved section's id.</param>
    /// <returns>The side; null when the watch is not fully checked in the state or the section is not one of its candidates.</returns>
    internal ReachSide? ReachIn(AccessWatch watch, JudgedState state, string sectionId)
    {
        var key = FactsKey(watch, state);
        if (key is null) return null;
        return _reachIn.GetOrAdd(key + '\u001b' + sectionId, _ => new Lazy<ReachSide?>(() =>
        {
            var search = WatchSearch.Of(state.Inputs, watch);
            return search.Status == WatchStatus.Checked ? ReachMath.Direct(search.Search, sectionId) : null;
        })).Value;
    }

    /// <summary>The work the press's seat states share (see <see cref="SeatMemo"/>); carried across timetables by <see cref="After"/>.</summary>
    internal SeatMemo Memo { get; }

    /// <summary>
    /// The seat state of the timetable now over the route's <see cref="RouteStart.AllWatches"/> (worked out once; the
    /// state at the start itself when the timetable now is the start).
    /// </summary>
    internal SeatState SeatsNow => _seatsNow.Value;

    /// <summary>
    /// The seat state of a state: the one now when no moved section is covered by any watch of the route, else worked
    /// out once per key (see the class remarks).
    /// </summary>
    /// <param name="state">The state.</param>
    /// <returns>The seat state; the same instance as <see cref="SeatsNow"/> when nothing a watch covers moved.</returns>
    internal SeatState SeatsIn(JudgedState state)
    {
        var key = AllWatchesKey(state);
        if (key is null) return SeatsNow;
        return _seatsIn.GetOrAdd(key, _ => new Lazy<SeatState>(() =>
        {
            // Built from the seats-only entry of the same key, so the seat check is never solved twice for one key.
            var (model, seatsOnly) = SeatsOnlyEntry(key, state);
            return SeatState.WithSignups(seatsOnly, model, state.Inputs, _route.AllWatches, Memo);
        })).Value;
    }

    /// <summary>
    /// The seat state of a state without the typical signups (<see cref="SeatState.SeatsOnly"/>): the seat check and the
    /// exposure notes, keyed exactly like <see cref="SeatsIn"/> and shared with it (the full state for a key is
    /// finished from this entry). The drag-first judge uses it at the <see cref="JudgeStage.Seats"/> stage, so a place
    /// is judged on seats without waiting seconds for the signups.
    /// </summary>
    /// <param name="state">The state.</param>
    /// <returns>The seats-only state (<see cref="SeatState.SignupsRun"/> false); <see cref="SeatsNow"/> (the full one) when nothing a watch covers moved.</returns>
    internal SeatState SeatsOnlyIn(JudgedState state)
    {
        var key = AllWatchesKey(state);
        if (key is null) return SeatsNow;
        return SeatsOnlyEntry(key, state).State;
    }

    /// <summary>The seats-only entry of a key: the seat model and the seats-only state, worked out once.</summary>
    private (SeatModel Model, SeatState State) SeatsOnlyEntry(string key, JudgedState state) =>
        _seatsOnlyIn.GetOrAdd(key, _ => new Lazy<(SeatModel Model, SeatState State)>(
            () => SeatState.SeatsOnly(state.Inputs, _route.AllWatches, Memo, _route.Seeds))).Value;

    /// <summary>
    /// The facts keys of every watch of the route put together: null when no moved section is covered by any of them.
    /// Seat groups link watches, so what a seat answer depends on is every watch's clash graph.
    /// </summary>
    private string? AllWatchesKey(JudgedState state)
    {
        var parts = new List<string>();
        bool any = false;
        foreach (var watch in _route.AllWatches)
        {
            var key = FactsKey(watch, state);
            if (key is not null) any = true;
            parts.Add(key ?? string.Empty);
        }
        return any ? string.Join('\u001d', parts) : null;
    }

    /// <summary>Whether this cache was made for exactly this route, timetable and problem (same objects).</summary>
    /// <param name="route">The route's start.</param>
    /// <param name="now">The timetable now.</param>
    /// <param name="current">The problem being solved.</param>
    /// <returns><c>true</c> when all three are the ones the cache was made for.</returns>
    internal bool IsFor(RouteStart route, AccessInputs now, RouteProblem current) =>
        ReferenceEquals(_route, route) && ReferenceEquals(_now, now) && ReferenceEquals(_current, current);

    /// <summary>Whether this cache was made for exactly this route and timetable (same objects), whatever its problem.</summary>
    /// <param name="route">The route's start.</param>
    /// <param name="now">The timetable now.</param>
    /// <returns><c>true</c> when both are the ones the cache was made for.</returns>
    internal bool IsOn(RouteStart route, AccessInputs now) => ReferenceEquals(_route, route) && ReferenceEquals(_now, now);

    /// <summary>The watches of the route, as the judge sees them: those it started with, then the others on in the semester.</summary>
    internal IReadOnlyList<AccessWatch> Watches => _watches.Value;

    /// <summary>A section of the timetable now, by id.</summary>
    /// <param name="id">The section id.</param>
    /// <returns>The section, or null when the timetable has none.</returns>
    internal Section? NowSection(string id) => _nowById.Value.GetValueOrDefault(id);

    /// <summary>
    /// A state with the given sections' schedules replaced, over the timetable now or over another state.
    /// </summary>
    /// <param name="changes">Each section's id and its new meetings.</param>
    /// <param name="over">The state to build on, or null for the timetable now.</param>
    /// <returns>The state.</returns>
    /// <exception cref="ArgumentException">A section is not in the timetable now.</exception>
    internal JudgedState State(IEnumerable<(string SectionId, IReadOnlyList<SectionDaySchedule> Schedule)> changes, JudgedState? over = null)
    {
        var copies = changes.Select(c => Spot.CopyWith(
            NowSection(c.SectionId) ?? throw new ArgumentException($"The timetable has no section '{c.SectionId}'."), c.Schedule)).ToList();
        return over is null
            ? new JudgedState(_now, copies.ToDictionary(c => c.Id, StringComparer.Ordinal))
            : over.Plus(copies);
    }

    /// <summary>
    /// A watch's facts in the timetable now (worked out once). Its narrowing check fills in, and uses, the proof slates
    /// of <see cref="TogetherNowOf"/>, so the presses that follow (and a timetable after a drop) start with them.
    /// </summary>
    /// <param name="watch">The watch.</param>
    /// <returns>The facts.</returns>
    internal WatchFacts FactsNow(AccessWatch watch) =>
        _factsNow.GetOrAdd(watch.TagId,
            _ => new Lazy<WatchFacts>(() => WatchFacts.Of(_now, watch, _route.FactsAtStart(watch), TogetherNowOf(watch).For([])))).Value;

    /// <summary>A watch's facts in a state (worked out once for every state with the same clashes among the watch's sections).</summary>
    /// <param name="watch">The watch.</param>
    /// <param name="state">The state.</param>
    /// <returns>The facts.</returns>
    internal WatchFacts FactsIn(AccessWatch watch, JudgedState state)
    {
        var key = FactsKey(watch, state);
        if (key is null) return FactsNow(watch);
        return _factsIn.GetOrAdd(key,
            _ => new Lazy<WatchFacts>(() => WatchFacts.Of(state.Inputs, watch, _route.FactsAtStart(watch), TogetherNowOf(watch).For(state.MovedIds)))).Value;
    }

    /// <summary>
    /// What is known about which of a watch's sections can be together now, shared by every state of the press, so the
    /// narrowing check in a state searches only what a move can change (<see cref="TogetherHint"/>).
    /// </summary>
    /// <param name="watch">The watch.</param>
    /// <returns>The record, filled in as pairs are asked about.</returns>
    private TogetherNow TogetherNowOf(AccessWatch watch) =>
        _togetherNow.GetOrAdd(watch.TagId, _ => new Lazy<TogetherNow>(() => new TogetherNow(WatchSearch.Of(_now, watch).Search))).Value;

    /// <summary>
    /// Whether the current problem is fixed in a state (<see cref="WatchProblems.IsFixed"/>). A declared problem is
    /// read off the section itself, then each problem it must also fix
    /// (<see cref="RouteProblem.AlsoFix"/>) as a watch problem; a watch problem is the answer now when no moved section is covered by its watch,
    /// else worked out once per key (see the class remarks). A shared seat shortage depends on which watches group
    /// together, so it is keyed by every watch of the route (as <see cref="SeatsIn"/> is), not by its own watch alone.
    /// </summary>
    /// <param name="state">The state.</param>
    /// <returns><c>true</c> when the problem is fixed.</returns>
    internal bool Fixes(JudgedState state)
    {
        if (_current.Kind == RouteProblemKind.Declared)
        {
            string id = _current.SectionIds[0];
            if (!WatchProblems.DeclaredIsFixed(_current, state.Moved.GetValueOrDefault(id) ?? NowSection(id))) return false;
            // The section's problems the user ticked to fix too (RouteProblem.AlsoFix), each keyed by its watch as a
            // watch problem is.
            var own = _current.AlsoFix ?? [];
            for (int i = 0; i < own.Count; i++)
            {
                var problem = own[i];
                var ownKey = FactsKey(_route.WatchOf(problem.WatchId), state);
                bool fixedThere = ownKey is null
                    ? _sectionProblemFixedNow.GetOrAdd(i, _ => new Lazy<bool>(() => WatchProblems.IsFixed(problem, _route, _now))).Value
                    : _fixes.GetOrAdd($"{i}\u001c{ownKey}", _ => new Lazy<bool>(() => WatchProblems.IsFixed(problem, _route, state.Inputs))).Value;
                if (!fixedThere) return false;
            }
            return true;
        }
        var key = _current is { Kind: RouteProblemKind.SeatShortage, Cause: ShortCause.Shared }
            ? AllWatchesKey(state)
            : FactsKey(_route.WatchOf(_current.WatchId), state);
        if (key is null) return _fixesNow.Value;
        return _fixes.GetOrAdd(key,
            _ => new Lazy<bool>(() => WatchProblems.IsFixed(_current, _route, state.Inputs))).Value;
    }

    /// <summary>
    /// The cache key of a watch in a state: null when no moved section is covered by the watch (its facts are the
    /// ones now); else the watch plus, for each covered moved section, its id, whether it has a time, and the
    /// ordinally sorted ids of the watch's other covered sections it conflicts with in the state.
    /// </summary>
    private string? FactsKey(AccessWatch watch, JudgedState state)
    {
        StringBuilder? key = null;
        IReadOnlyList<Section>? covered = null;
        foreach (var id in state.MovedIds)
        {
            var section = state.Moved[id];
            if (!watch.Covers(section)) continue;
            covered ??= _covered.GetOrAdd(watch.TagId, _ => new Lazy<IReadOnlyList<Section>>(() => watch.CoveredSections(_now))).Value;
            key ??= new StringBuilder(watch.TagId);
            key.Append('\u001e').Append(id).Append('|').Append(WatchSearch.HasTime(section) ? '1' : '0').Append('|');
            var clashing = new List<string>();
            foreach (var other in covered)
            {
                if (other.Id == id) continue;
                var there = state.Moved.GetValueOrDefault(other.Id) ?? other;
                if (SectionOverlap.Conflicts(section, there)) clashing.Add(other.Id);
            }
            clashing.Sort(StringComparer.Ordinal);
            key.AppendJoin(',', clashing);
        }
        return key?.ToString();
    }
}
