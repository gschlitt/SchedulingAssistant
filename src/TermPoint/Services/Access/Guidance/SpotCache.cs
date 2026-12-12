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
/// their days and times. With no moved section covered, the facts are the ones now. Whether a watch problem is
/// fixed, and the schedules a section could already solve the problem with before the press, are cached the same
/// way.</para>
///
/// <para><b>Seats.</b> The seat state of a judged state (<see cref="SeatsIn"/>) depends only on the watches' clash graphs
/// and the sections' seats, and a move changes only the former, so it is keyed by the facts keys of every watch of the
/// route put together: two states with the same key share one seat state. The press's <see cref="SeatMemo"/> shares
/// the finer pieces (a seat group no move touches is never solved or simulated again).</para>
///
/// <para><b>Thread safety and cancellation.</b> Every entry is a <see cref="Lazy{T}"/> in a
/// <see cref="ConcurrentDictionary{TKey, TValue}"/>, so spots may be judged on several threads and each piece of
/// work is done once. Cached work never observes a cancellation token: an <see cref="OperationCanceledException"/>
/// stored in an entry would poison it for every later spot of the press.</para>
/// </summary>
public sealed class SpotCache
{
    private const char Sep = '\u001f';

    private readonly RouteStart _route;
    private readonly AccessInputs _now;
    private readonly RouteProblem _current;
    private readonly Lazy<IReadOnlyDictionary<string, Section>> _nowById;
    private readonly Lazy<IReadOnlyList<AccessWatch>> _watches;
    private readonly Lazy<bool> _fixesNow;
    private readonly ConcurrentDictionary<string, Lazy<IReadOnlyList<Section>>> _covered = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, Lazy<WatchFacts>> _factsNow = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, Lazy<WatchFacts>> _factsIn = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, Lazy<bool>> _fixes = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, Lazy<IReadOnlySet<string>>> _solvingNow = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, Lazy<SeatState>> _seatsIn = new(StringComparer.Ordinal);
    private readonly Lazy<SeatState> _seatsNow;

    /// <summary>Creates the cache for the spots of one press.</summary>
    /// <param name="route">The route's start.</param>
    /// <param name="now">The timetable now.</param>
    /// <param name="current">The problem being solved.</param>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    public SpotCache(RouteStart route, AccessInputs now, RouteProblem current)
    {
        _route = route ?? throw new ArgumentNullException(nameof(route));
        _now = now ?? throw new ArgumentNullException(nameof(now));
        _current = current ?? throw new ArgumentNullException(nameof(current));
        _nowById = new Lazy<IReadOnlyDictionary<string, Section>>(() =>
        {
            var map = new Dictionary<string, Section>(StringComparer.Ordinal);
            foreach (var s in _now.Sections) map.TryAdd(s.Id, s);
            return map;
        });
        _watches = new Lazy<IReadOnlyList<AccessWatch>>(() =>
            _route.StartedWith.Concat(_route.WatchesOn).DistinctBy(w => w.TagId, StringComparer.Ordinal).ToList());
        _fixesNow = new Lazy<bool>(() => WatchProblems.IsFixed(_current, _route, _now));
        _seatsNow = new Lazy<SeatState>(() => ReferenceEquals(_now, _route.Inputs)
            ? _route.SeatsAtStart
            : SeatState.Of(_now, _route.AllWatches, Memo));
    }

    /// <summary>The work the press's seat states share (see <see cref="SeatMemo"/>).</summary>
    internal SeatMemo Memo { get; } = new();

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
        return _seatsIn.GetOrAdd(key,
            _ => new Lazy<SeatState>(() => SeatState.Of(state.Inputs, _route.AllWatches, Memo))).Value;
    }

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

    /// <summary>A watch's facts in the timetable now (worked out once).</summary>
    /// <param name="watch">The watch.</param>
    /// <returns>The facts.</returns>
    internal WatchFacts FactsNow(AccessWatch watch) =>
        _factsNow.GetOrAdd(watch.TagId,
            _ => new Lazy<WatchFacts>(() => WatchFacts.Of(_now, watch, _route.FactsAtStart(watch)))).Value;

    /// <summary>A watch's facts in a state (worked out once for every state with the same clashes among the watch's sections).</summary>
    /// <param name="watch">The watch.</param>
    /// <param name="state">The state.</param>
    /// <returns>The facts.</returns>
    internal WatchFacts FactsIn(AccessWatch watch, JudgedState state)
    {
        var key = FactsKey(watch, state);
        if (key is null) return FactsNow(watch);
        return _factsIn.GetOrAdd(key,
            _ => new Lazy<WatchFacts>(() => WatchFacts.Of(state.Inputs, watch, _route.FactsAtStart(watch)))).Value;
    }

    /// <summary>
    /// Whether the current problem is fixed in a state (<see cref="WatchProblems.IsFixed"/>). A declared problem is
    /// read off the section itself; a watch problem is the answer now when no moved section is covered by its watch,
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
            return WatchProblems.DeclaredIsFixed(_current, state.Moved.GetValueOrDefault(id) ?? NowSection(id));
        }
        var key = _current is { Kind: RouteProblemKind.SeatShortage, Cause: ShortCause.Shared }
            ? AllWatchesKey(state)
            : FactsKey(_route.WatchOf(_current.WatchId), state);
        if (key is null) return _fixesNow.Value;
        return _fixes.GetOrAdd(key,
            _ => new Lazy<bool>(() => WatchProblems.IsFixed(_current, _route, state.Inputs))).Value;
    }

    /// <summary>
    /// The schedules a section could already be given before the press that would leave things clean, worked out once
    /// per pressed section and section.
    /// </summary>
    /// <param name="pressedId">The pressed section's id.</param>
    /// <param name="sectionId">The other section's id.</param>
    /// <param name="compute">Works the set out; must not observe a cancellation token.</param>
    /// <returns>The set of schedule keys (<see cref="Spot.KeyOf"/>).</returns>
    internal IReadOnlySet<string> SolvingNow(string pressedId, string sectionId, Func<IReadOnlySet<string>> compute) =>
        _solvingNow.GetOrAdd(pressedId + Sep + sectionId, _ => new Lazy<IReadOnlySet<string>>(compute)).Value;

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
