using System.Collections.Concurrent;
using System.Text;

namespace TermPoint.Services.Access.Guidance;

/// <summary>
/// Work shared between the seat states of one press, so a seat group a move does not touch is never solved or
/// simulated again. One per press (the <see cref="SpotCache"/> owns it) or per analysis; thread-safe.
///
/// <para><b>Keys.</b> Every entry is keyed by a canonical string of exactly what its answer depends on, so two states
/// with the same key have the same answer whatever else differs between them:</para>
/// <list type="bullet">
/// <item>An <b>alone</b> seat program: the watch id, its students, its groups' candidates (in order, each with its
/// whole seats) and which candidates clash (<see cref="SeatKeys.Alone"/>). Those fix the watch's full slates, so the key
/// stands for the slate set without listing it.</item>
/// <item>A group's <b>together</b> program: its members' alone keys in order. A group of one watch is its alone program.</item>
/// <item>The <b>most students seated</b> for some watches: the key of their together (or alone) program.</item>
/// <item>A group's <b>typical signup</b>: its together key (which stands for its members' slate sets), plus each of its course parts' outside students and its
/// sections with their seats, plus the number of runs. Which of the group's watches are ticked is not in the key: every
/// member signs up the same way, and the ticked ones are picked out afterwards.</item>
/// <item>An <b>even-share signup</b>: the watch id, its groups' candidates, the clash signature of its search and the
/// number of runs (<see cref="SeatKeys.EvenShares"/>). Like the alone key, it stands for the slate set without listing it.</item>
/// </list>
///
/// <para><b>Seeds.</b> A program's start slates depend on the route's seeds (<see cref="SeatSeeds"/>), and which best
/// seating the solver finds depends on its start slates, so a key's answer is a function of the key AND the seeds. The
/// seeds are not in the key because they cannot differ for one memo: the seeds are fixed for a route
/// (<see cref="RouteStart.Seeds"/>), and a memo never outlives or leaves its route (the <see cref="SpotCache"/> that
/// owns it is made for one route, <see cref="SpotCache.After"/> carries it only into a cache of the same route, and
/// <see cref="RouteAnalysis"/> without a cache makes its own). Anyone who shares a memo between states built with
/// different seeds would get answers that name different sections for the same key: do not.</para>
///
/// <para><b>Thread safety and cancellation.</b> Every entry is a <see cref="Lazy{T}"/> in a
/// <see cref="ConcurrentDictionary{TKey, TValue}"/>, so each piece of work is done once however many threads ask. Cached
/// work never observes a cancellation token: an <see cref="OperationCanceledException"/> stored in an entry would poison
/// it for every later state (as for <see cref="SpotCache"/>).</para>
/// </summary>
public sealed class SeatMemo
{
    private readonly ConcurrentDictionary<string, Lazy<SeatCheck.Seating>> _seatings = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, Lazy<SignupRuns>> _groupSignups = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, Lazy<SignupRisk>> _evenShares = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, Lazy<StudentsSeated?>> _seated = new(StringComparer.Ordinal);
    private int _solves;
    private int _simulations;

    /// <summary>How many seat programs were actually solved (not answered from the memo). For tests.</summary>
    internal int Solves => Volatile.Read(ref _solves);

    /// <summary>How many typical signups were actually made (not answered from the memo); each is then run only as far as asked. For tests.</summary>
    internal int Simulations => Volatile.Read(ref _simulations);

    /// <summary>A seat program's answer, worked out once per key.</summary>
    /// <param name="key">The program's key (see the class remarks).</param>
    /// <param name="solve">Builds and solves the program; must not observe a cancellation token.</param>
    /// <returns>The solved program.</returns>
    internal SeatCheck.Seating Seating(string key, Func<SeatCheck.Seating> solve) =>
        _seatings.GetOrAdd(key, _ => new Lazy<SeatCheck.Seating>(() =>
        {
            Interlocked.Increment(ref _solves);
            return solve();
        })).Value;

    /// <summary>The most students a seat program's watches can seat, worked out once per key (the program's own key, see the class remarks).</summary>
    /// <param name="key">The program's key.</param>
    /// <param name="work">Works it out; must not observe a cancellation token.</param>
    /// <returns>The figure; null when it could not be worked out.</returns>
    internal StudentsSeated? Seated(string key, Func<StudentsSeated?> work) =>
        _seated.GetOrAdd(key, _ => new Lazy<StudentsSeated?>(work)).Value;

    /// <summary>
    /// A group's signup runs (the students each member leaves without a full slate in each run), made once per key; the
    /// runs themselves are worked out as far as anyone asks (<see cref="SignupRuns"/>), so every state with the key
    /// shares them.
    /// </summary>
    /// <param name="key">The group's signup key (see the class remarks).</param>
    /// <param name="simulate">Makes the group's runs; must not observe a cancellation token.</param>
    /// <returns>The runs, one member per watch of the group in order.</returns>
    internal SignupRuns GroupSignup(string key, Func<SignupRuns> simulate) =>
        _groupSignups.GetOrAdd(key, _ => new Lazy<SignupRuns>(() =>
        {
            Interlocked.Increment(ref _simulations);
            return simulate();
        })).Value;

    /// <summary>One watch's even-share signup, worked out once per key.</summary>
    /// <param name="key">The watch's key (see the class remarks).</param>
    /// <param name="simulate">Runs the signups; must not observe a cancellation token.</param>
    /// <returns>The record.</returns>
    internal SignupRisk EvenShares(string key, Func<SignupRisk> simulate) =>
        _evenShares.GetOrAdd(key, _ => new Lazy<SignupRisk>(() =>
        {
            Interlocked.Increment(ref _simulations);
            return simulate();
        })).Value;
}

/// <summary>Builds the canonical keys the <see cref="SeatMemo"/> is looked up by. Pure and static.</summary>
internal static class SeatKeys
{
    private const char Field = '\u001f';
    private const char Record = '\u001e';
    private const char Block = '\u001d';

    /// <summary>
    /// The key of a counted watch's alone seat program: its id, its students, then for each group in order its
    /// candidates in order, each with its whole seats ("-" for no limit), then the clash signature of its search
    /// (<see cref="SlateSearch.ClashSignature"/>). The slates are not listed (there may be millions): the same
    /// candidates with the same clashes have the same full slates, and so the same program.
    /// </summary>
    /// <param name="model">The seat model (for the sections' seats).</param>
    /// <param name="watch">The counted watch.</param>
    /// <returns>The key.</returns>
    public static string Alone(SeatModel model, CountedWatch watch)
    {
        var text = new StringBuilder();
        text.Append(watch.WatchId).Append(Field).Append(watch.Students).Append(Field);
        foreach (var group in watch.Search.Groups)
        {
            foreach (var section in group.Candidates)
                text.Append(section.Id).Append('=').Append(model.SeatsOf(section.Id)?.ToString() ?? "-").Append(Record);
            text.Append(Block);
        }
        text.Append(Field).Append(watch.Search.Search.ClashSignature());
        return text.ToString();
    }

    /// <summary>The key of a group's together seat program: its members' alone keys, in order.</summary>
    /// <param name="aloneKeys">The members' alone keys, in the members' order.</param>
    /// <returns>The key; for one member, that member's alone key.</returns>
    public static string Together(IEnumerable<string> aloneKeys) => string.Join(Block, aloneKeys);

    /// <summary>
    /// The key of a group's typical signup: its together key, then each course part the members touch (in the
    /// signup's order) with its outside students and its sections' seats, then the number of runs.
    /// </summary>
    /// <param name="model">The seat model.</param>
    /// <param name="togetherKey">The group's together key.</param>
    /// <param name="parts">The group's course parts, in the order the signup lists them.</param>
    /// <param name="runs">How many signup orders are run.</param>
    /// <returns>The key.</returns>
    public static string GroupSignup(SeatModel model, string togetherKey, IEnumerable<ModelPart> parts, int runs)
    {
        var text = new StringBuilder(togetherKey);
        text.Append(Block).Append("runs=").Append(runs);
        foreach (var part in parts)
        {
            text.Append(Block).Append(part.Part.CourseId).Append('/').Append(part.Part.ComponentTypeId).Append(Field)
                .Append(part.Outside).Append(Field);
            foreach (var id in part.SectionIds)
                text.Append(id).Append('=').Append(model.SeatsOf(id)?.ToString() ?? "-").Append(Record);
        }
        return text.ToString();
    }

    /// <summary>
    /// The key of a watch's even-share signup: its id, every group's candidate ids in order, the clash signature of its
    /// search (<see cref="SlateSearch.ClashSignature"/>) and the number of runs. The slates are not listed (there may be
    /// millions): the same candidates with the same clashes have the same full slates, and so the same signup.
    /// </summary>
    /// <param name="watchId">The watch id.</param>
    /// <param name="search">The watch's search.</param>
    /// <param name="runs">How many signup orders are run.</param>
    /// <returns>The key.</returns>
    public static string EvenShares(string watchId, WatchSearch search, int runs)
    {
        var text = new StringBuilder("even").Append(Field).Append(watchId).Append(Field).Append(runs).Append(Field);
        foreach (var group in search.Groups)
        {
            foreach (var section in group.Candidates) text.Append(section.Id).Append(Record);
            text.Append(Block);
        }
        text.Append(Field).Append(search.Search.ClashSignature());
        return text.ToString();
    }
}
