using TermPoint.Models;

namespace TermPoint.Services.Access.Guidance;

/// <summary>
/// A timetable being judged: the one now with some sections moved (the pressed section, a swap partner, a further
/// move). It holds the moved copies and builds the whole <see cref="AccessInputs"/> only when something needs it, so
/// the many states a press looks at that the <see cref="SpotCache"/> already knows the answer for never cost one.
/// Immutable once built; thread-safe.
/// </summary>
internal sealed class JudgedState
{
    private readonly AccessInputs _now;
    private readonly Lazy<AccessInputs> _inputs;

    /// <summary>The moved sections as they are in this state, by id.</summary>
    public IReadOnlyDictionary<string, Section> Moved { get; }

    /// <summary>The moved sections' ids, ordinally sorted.</summary>
    public IReadOnlyList<string> MovedIds { get; }

    /// <summary>The whole timetable of this state (built on first use): <c>now</c> with the moved copies laid over its proposal.</summary>
    public AccessInputs Inputs => _inputs.Value;

    /// <summary>Creates a state from the timetable now and the moved copies.</summary>
    /// <param name="now">The timetable now.</param>
    /// <param name="moved">The moved sections, by id.</param>
    public JudgedState(AccessInputs now, IReadOnlyDictionary<string, Section> moved)
    {
        _now = now;
        Moved = moved;
        MovedIds = moved.Keys.Order(StringComparer.Ordinal).ToList();
        _inputs = new Lazy<AccessInputs>(() => Spot.Lay(_now, MovedIds.Select(id => moved[id]).ToList()));
    }

    /// <summary>
    /// This state with more sections given new schedules (a section already moved here takes the new schedule instead).
    /// </summary>
    /// <param name="changes">The moved copies, each taking the place of the section with its id.</param>
    /// <returns>A new state; this one is unchanged.</returns>
    public JudgedState Plus(IEnumerable<Section> changes)
    {
        var moved = new Dictionary<string, Section>(Moved, StringComparer.Ordinal);
        foreach (var c in changes) moved[c.Id] = c;
        return new JudgedState(_now, moved);
    }
}
