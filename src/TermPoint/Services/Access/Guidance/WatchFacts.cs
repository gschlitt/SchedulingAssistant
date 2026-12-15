namespace TermPoint.Services.Access.Guidance;

/// <summary>
/// How far a watch could be checked. Only <see cref="Checked"/> facts are compared; the others are "not checked",
/// never "harmless" (charter principle 9).
/// </summary>
public enum WatchStatus
{
    /// <summary>The watch was checked in full.</summary>
    Checked,

    /// <summary>A course of the watch is missing a component, so no slate can be built.</summary>
    Incomplete,

    /// <summary>The watch covers more than <see cref="AccessAnalyzer.MaxCourses"/> courses.</summary>
    TooLarge,

    /// <summary>The watch has nothing a student would take.</summary>
    NoGroups,
}

/// <summary>
/// What is true of one watch in one timetable, worked out once and compared between timetables by
/// <see cref="WatchHarm"/>. Immutable; pure data.
/// </summary>
/// <param name="WatchId">The watch's tag id.</param>
/// <param name="Status">How far the watch could be checked.</param>
/// <param name="HasFullSlate">Whether a student can take one section of every component with no clash.</param>
/// <param name="StrandedIds">With a full slate: candidate sections that are in no full slate.</param>
/// <param name="MovesNeeded">0 with a full slate; null when more than <see cref="WatchFacts.MaxMoves"/> or none can work.</param>
/// <param name="EveryFixStrandedIds">Without a full slate: sections stranded under every fewest-move fix (sections freed, campus kept).</param>
/// <param name="Narrowings">Parts whose sections reach too few of another part's; with a full slate only.</param>
/// <param name="InsideExposures">Groups whose options have exactly their fair share, some open to outsiders (see <see cref="InsideExposure"/>); with a full slate only.</param>
public sealed record WatchFacts(
    string WatchId,
    WatchStatus Status,
    bool HasFullSlate,
    IReadOnlySet<string> StrandedIds,
    int? MovesNeeded,
    IReadOnlySet<string> EveryFixStrandedIds,
    IReadOnlyList<NarrowingFinding> Narrowings,
    IReadOnlyList<InsideExposure> InsideExposures)
{
    /// <summary>The most moves the fewest-moves search looks for.</summary>
    public const int MaxMoves = 5;

    /// <summary>The most fewest-move plans the facts look at.</summary>
    internal const int MaxPlans = 200;

    /// <summary>
    /// Works out a watch's facts in one timetable.
    ///
    /// <para>A watch that was not <see cref="WatchStatus.Checked"/> has no full slate, no sets, no moves, no
    /// narrowings and no inside exposures. With a full slate, <see cref="StrandedIds"/> holds every candidate that is in no full slate (for
    /// any reason, the campus rule included: the same definition as the section cards) and
    /// <see cref="MovesNeeded"/> is 0. Without one, <see cref="MovesNeeded"/> is the fewest sections to move
    /// (<see cref="DeepFewestMoves"/>, up to <see cref="MaxMoves"/>) and <see cref="EveryFixStrandedIds"/> the
    /// sections stranded under every fewest-move plan. <b>Limit:</b> with more than <see cref="MaxPlans"/> plans,
    /// every-fix stranding is judged on the first <see cref="MaxPlans"/> found.</para>
    /// </summary>
    /// <param name="inputs">The timetable.</param>
    /// <param name="watch">The watch.</param>
    /// <param name="atStart">
    /// The route's starting facts for this watch, or null for the start itself. Sections stranded at the start count
    /// as seats but not as demand in narrowing (an un-stranded section must not raise everyone's fair share).
    /// </param>
    /// <returns>The facts.</returns>
    public static WatchFacts Of(AccessInputs inputs, AccessWatch watch, WatchFacts? atStart = null) =>
        Assess(WatchSearch.Of(inputs, watch), atStart).Facts;

    /// <summary>
    /// Works out a watch's facts with some sections moved to a free time (used to judge options and fixes).
    /// </summary>
    /// <param name="inputs">The timetable.</param>
    /// <param name="watch">The watch.</param>
    /// <param name="atStart">The route's starting facts for this watch, or null.</param>
    /// <param name="freedIds">The sections moved to a free time; ids that are not candidates are ignored.</param>
    /// <returns>The facts with those sections freed.</returns>
    internal static WatchFacts Of(AccessInputs inputs, AccessWatch watch, WatchFacts? atStart,
        IReadOnlyCollection<string> freedIds) =>
        Assess(WatchSearch.Of(inputs, watch).Freed(freedIds), atStart).Facts;

    /// <summary>
    /// Works out a watch's facts in a timetable that differs from the one now only in some moved sections, with what is
    /// known now to skip most of the narrowing check's searches (<see cref="TogetherHint"/>). The facts are exactly
    /// <see cref="Of(AccessInputs, AccessWatch, WatchFacts?)"/>'s.
    /// </summary>
    /// <param name="inputs">The timetable with the sections moved.</param>
    /// <param name="watch">The watch.</param>
    /// <param name="atStart">The route's starting facts for this watch, or null.</param>
    /// <param name="hint">What is known now, for the moved sections.</param>
    /// <returns>The facts.</returns>
    internal static WatchFacts Of(AccessInputs inputs, AccessWatch watch, WatchFacts? atStart, TogetherHint hint) =>
        Assess(WatchSearch.Of(inputs, watch), atStart, hint).Facts;

    /// <summary>
    /// The facts of an already grouped watch, with the fewest-move plans they were worked out from, so a caller that
    /// needs both (<see cref="WatchProblems"/>) searches once.
    /// </summary>
    /// <param name="search">The grouped watch, with any sections already freed.</param>
    /// <param name="atStart">The route's starting facts for this watch, or null.</param>
    /// <param name="hint">What is known from the timetable now, for the narrowing check (<see cref="TogetherHint"/>), or null.</param>
    /// <returns>The facts and the plans (empty with a full slate, or when no plan is within <see cref="MaxMoves"/>).</returns>
    internal static WatchAssessment Assess(WatchSearch search, WatchFacts? atStart, TogetherHint? hint = null)
    {
        string id = search.Watch.TagId;
        var none = new SortedSet<string>(StringComparer.Ordinal);
        if (search.Status != WatchStatus.Checked)
            return new WatchAssessment(new WatchFacts(id, search.Status, false, none, null, none, [], []), []);

        bool full = search.Search.Exists();
        if (full)
        {
            // Whether each candidate is in some full slate: asked once, for both the stranded list and the narrowing check.
            if (hint is not null && !hint.Fits(search.Search)) hint = null;
            var inFullById = new Dictionary<string, bool>(StringComparer.Ordinal);
            bool InFull(TermPoint.Models.Section s)
            {
                if (!inFullById.TryGetValue(s.Id, out bool yes))
                    inFullById[s.Id] = yes = hint is null ? search.Search.ExistsWith(s) : hint.InFull(search.Search, s);
                return yes;
            }
            var stranded = new SortedSet<string>(
                search.Candidates.Where(s => !search.FreedIds.Contains(s.Id) && !InFull(s)).Select(s => s.Id),
                StringComparer.Ordinal);
            IReadOnlySet<string> strandedAtStart = atStart is null
                ? new HashSet<string>()
                : atStart.StrandedIds.Union(atStart.EveryFixStrandedIds).ToHashSet(StringComparer.Ordinal);
            var found = Narrowing.FindAll(search.Groups, search.Search, strandedAtStart, hint, InFull);
            return new WatchAssessment(new WatchFacts(id, WatchStatus.Checked, true, stranded, 0, none, found.Narrowings, found.InsideExposures), []);
        }

        var (moves, plans) = DeepFewestMoves.Find(search.Groups, search.Search, MaxMoves, MaxPlans);
        SortedSet<string> everyFix = none;
        if (moves is not null)
        {
            HashSet<string>? common = null;
            foreach (var plan in plans)
            {
                var freed = search.Freed(plan);
                var strandedUnder = freed.Candidates
                    .Where(s => !freed.FreedIds.Contains(s.Id) && !freed.Search.ExistsWith(s)).Select(s => s.Id);
                if (common is null) common = strandedUnder.ToHashSet(StringComparer.Ordinal);
                else common.IntersectWith(strandedUnder);
                if (common.Count == 0) break;
            }
            everyFix = new SortedSet<string>(common ?? [], StringComparer.Ordinal);
        }
        return new WatchAssessment(new WatchFacts(id, WatchStatus.Checked, false, none, moves, everyFix, [], []), plans);
    }
}

/// <summary>A watch's facts and the fewest-move plans behind them (see <see cref="WatchFacts.Assess"/>). Immutable.</summary>
/// <param name="Facts">The facts.</param>
/// <param name="Plans">The fewest-move plans, each a sorted list of section ids; empty with a full slate.</param>
internal sealed record WatchAssessment(WatchFacts Facts, IReadOnlyList<IReadOnlyList<string>> Plans);
