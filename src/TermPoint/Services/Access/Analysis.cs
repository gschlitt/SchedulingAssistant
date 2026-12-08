using TermPoint.Models;

namespace TermPoint.Services.Access;

/// <summary>
/// Everything the access engine knows about one set of covered sections (a watch, or one course in Check all
/// courses) for chosen courses and pins: the groups, the slates counted, each section's role, the reasons there
/// is no slate, the campus counts and the findings. Immutable, never stored, and carries data only: ids, lists
/// and kinds, no sentences. Produced by <see cref="AccessAnalyzer"/>.
/// </summary>
public sealed class Analysis
{
    /// <summary>Courses with at least one covered section, in stable order (course code).</summary>
    public IReadOnlyList<string> OfferedCourseIds { get; internal init; } = [];

    /// <summary>The courses analysed: the offered ones, narrowed to the chosen subset when there is one.</summary>
    public IReadOnlyList<string> ChosenCourseIds { get; internal init; } = [];

    /// <summary>Whether the analysis covers fewer courses than are offered (a subset was chosen).</summary>
    public bool IsSubset => ChosenCourseIds.Count < OfferedCourseIds.Count;

    /// <summary>Ids of the pinned sections the analysis was run with.</summary>
    public IReadOnlySet<string> PinnedSectionIds { get; internal init; } = new HashSet<string>();

    /// <summary>One group per component (or per course), in stable order; courses with a missing component have none.</summary>
    public IReadOnlyList<ComponentGroup> Groups { get; internal init; } = [];

    /// <summary>Components with no sections (rule 10); their courses are left out.</summary>
    public IReadOnlyList<MissingComponent> MissingComponents { get; internal init; } = [];

    /// <summary>
    /// Whether a course is missing a component: the watch is broken, "Incomplete" (Greg, 2026-12-01). No move can
    /// supply a missing component, so nothing else is judged until it is fixed: no slates are counted, no roles,
    /// suggestions, effects on other watches or change lines. Only the conflict switch still marks its conflicts.
    /// </summary>
    public bool IsIncomplete => MissingComponents.Count > 0;

    /// <summary>Sections of multi-component courses that fill no component (rule 8).</summary>
    public IReadOnlyList<Section> NotCountedSections { get; internal init; } = [];

    /// <summary>Sections of a component type their course does not list (rule 8a), over the courses' semester sections.</summary>
    public IReadOnlyList<ComponentMismatch> Mismatches { get; internal init; } = [];

    /// <summary>Slates counted, up to the cap. Zero when there are no groups (nothing to take).</summary>
    public int SlateCount { get; internal init; }

    /// <summary>Whether the count stopped at the cap ("more than N").</summary>
    public bool SlateCountCapped { get; internal init; }

    /// <summary>Whether there is at least one full slate for the groups.</summary>
    public bool HasSlate => SlateCount > 0;

    /// <summary>Whether there is nothing to find a slate of: no groups.</summary>
    public bool HasNoGroups => Groups.Count == 0;

    /// <summary>
    /// The role of every candidate section, by section id, judged against <see cref="CountingSkipSets"/>
    /// (<see cref="SectionRole.None"/> for all when that is empty, and for the sections of a group every counting slate leaves out).
    /// </summary>
    public IReadOnlyDictionary<string, SectionRole> Roles { get; internal init; } = new Dictionary<string, SectionRole>();

    /// <summary>Sections essential by timing (their component's other sections are stranded), in group order.</summary>
    public IReadOnlyList<Section> EssentialByTimingSections { get; internal init; } = [];

    /// <summary>The only sections of their components, in group order; sections of pinned groups are left out.</summary>
    public IReadOnlyList<Section> OnlySections { get; internal init; } = [];

    /// <summary>Stranded sections: in no full slate (Greg, 2026-12-02: a section no slate can reach), in group order; empty with no full slate.</summary>
    public IReadOnlyList<Section> StrandedSections { get; internal init; } = [];

    /// <summary>
    /// Slates that count each section is in, by section id (sections in none are absent). Exact unless
    /// <see cref="CountingSlatesCapped"/>, when it is a partial tally; the cautions are only judged when not capped.
    /// </summary>
    public IReadOnlyDictionary<string, int> SlatesPerSection { get; internal init; } = new Dictionary<string, int>();

    /// <summary>
    /// The slates the roles, cautions and stranded marks are judged against, as the groups each leaves out: one empty
    /// set (the full slates) when there is a full slate; empty, so nothing is judged, when there is none (Greg,
    /// 2026-12-02: a stranded section is one no slate can reach).
    /// </summary>
    public IReadOnlyList<IReadOnlyList<int>> CountingSkipSets { get; internal init; } = [];

    /// <summary>
    /// For each group (by index), how many slates that count fill it: the shares behind the cautions. Equal to
    /// <see cref="SlateCount"/> for every group when there is a full slate; 0 for a group every counting slate leaves out.
    /// </summary>
    public IReadOnlyList<int> SlatesFillingGroup { get; internal init; } = [];

    /// <summary>Whether a count of the slates that count stopped at its cap (the tallies are then partial and no caution is judged).</summary>
    public bool CountingSlatesCapped { get; internal init; }

    /// <summary>Round 6c: every group holds exactly one section (before pins), so there is one slate or none.</summary>
    public bool IsSingleSectionCase { get; internal init; }

    /// <summary>In the single-section case, the pairs that conflict in time; empty otherwise.</summary>
    public IReadOnlyList<SectionPair> SingleSectionConflicts { get; internal init; } = [];

    /// <summary>How many pairs of sections from different groups conflict (what a watch's conflict switch would mark).</summary>
    public int ConflictCount { get; internal init; }

    /// <summary>Whether the groups' in-person sections are on more than one campus (the Multi-campus box shows only then).</summary>
    public bool SpansCampuses { get; internal init; }

    /// <summary>Whether the one-campus rule applied (the watch's Multi-campus box was off).</summary>
    public bool OneCampusRule { get; internal init; }

    /// <summary>When pins stop a full slate that exists without them: the pins to blame; empty otherwise.</summary>
    public IReadOnlyList<PinBlock> PinBlocks { get; internal init; } = [];

    /// <summary>Courses that cannot be taken even alone (no full slate, no pin block), with reasons.</summary>
    public IReadOnlyList<SelfFailCourse> SelfFailCourses { get; internal init; } = [];

    /// <summary>The best partial slate; null when there is a full slate, no groups, or pins explain the failure.</summary>
    public BestPartial? BestPartial { get; internal init; }

    /// <summary>With the one-campus rule and no course failing alone: set when the rule alone leaves no slate (slates exist when campuses may mix).</summary>
    public CampusReason? CampusReason { get; internal init; }

    /// <summary>Multi-campus on: slates that keep to one campus (counted up to the cap); null when Multi-campus is off or there is no slate.</summary>
    public int? OneCampusSlateCount { get; internal init; }

    /// <summary>Multi-campus on: slates that mix campuses; null when Multi-campus is off, there is no slate, or the count was capped.</summary>
    public int? MixedSlateCount { get; internal init; }

    /// <summary>Multi-campus on and every slate mixes campuses: why (6e); null otherwise.</summary>
    public CampusReason? MixedCampusReason { get; internal init; }

    /// <summary>Candidate sections with no meeting times that matter (no slate, or in some slate).</summary>
    public IReadOnlyList<Section> SectionsWithoutTimes { get; internal init; } = [];

    /// <summary>The list's mark: Attention, Fragile or Ok.</summary>
    public AccessHealth Health { get; internal init; }

    /// <summary>
    /// Decision 8g, watches only: some semester section of a watched course lacks the watched tag. False for
    /// analyses that were not given a watch.
    /// </summary>
    public bool HasUntaggedSections { get; internal init; }

    /// <summary>
    /// Why a section is stranded (as the mock's <c>strandedReason</c>): the always-used section it conflicts with in
    /// time, or at another campus under the one-campus rule, or no combination fits around it.
    /// </summary>
    /// <param name="section">A section of this analysis (normally one in <see cref="StrandedSections"/>).</param>
    /// <returns>The structured reason.</returns>
    public StrandedReason StrandedReasonFor(Section section) =>
        AccessReasons.Stranded(section, Groups, Roles, OneCampusRule);

    private StrandedReasons? _reasons;

    /// <summary>
    /// The narrative behind the stranded sections and move options (<see cref="StrandedReasons"/>): why each stranded
    /// section is ruled out, as facts. Built on first use (most analyses never need it) and then kept; empty when
    /// no slate is judged, when pins are set, and for the single-section and too-large cases.
    /// </summary>
    public StrandedReasons Reasons => LazyInitializer.EnsureInitialized(ref _reasons, () => StrandedReasons.Build(this));

    /// <summary>
    /// Ids of the sections the user has said can't move (right-click "Don't suggest moving this"), as the analysis was
    /// made with: never suggested, and with no full slate they decide which fix the roles are judged against.
    /// </summary>
    public IReadOnlySet<string> KeptInPlace { get; internal init; } = new HashSet<string>();

    /// <summary>
    /// True when there is no full slate and no one or two moves would give one, so nothing is suggested (moves are
    /// looked for only up to two). False when moves weren't looked for (pins, campus, too large) or sections the user
    /// keeps in place may be why none were found.
    /// </summary>
    public bool NeedsThreeOrMoreMoves => FewestMoves.MovesNeeded is null && KeptInPlace.Count == 0;

    /// <summary>The slate-count cap the analysis was made with.</summary>
    internal int Cap { get; init; } = AccessAnalyzer.DefaultCap;

    /// <summary>
    /// With no full slate (and neither pins nor the campus rule to blame): the fewest sections to move, the options
    /// <see cref="MoveRanking"/> ranks; <see cref="Access.FewestMoves.None"/> otherwise.
    /// </summary>
    internal FewestMoves FewestMoves { get; init; } = FewestMoves.None;

    /// <summary>The one-move fixes with their outcomes, best first (<see cref="MoveRanking.RankFixes"/>); empty when there are none.</summary>
    internal IReadOnlyList<IReadOnlyList<FixOutcome>> FixRanking { get; init; } = [];

    private SlateSearch? _search;

    /// <summary>A search over <see cref="Groups"/> with this analysis's campus rule, shared by everything that asks after it.</summary>
    internal SlateSearch Search
    {
        get => LazyInitializer.EnsureInitialized(ref _search, () => new SlateSearch(Groups, OneCampusRule));
        init => _search = value;
    }

    private IReadOnlyList<Analysis> _otherWatches = [];

    /// <summary>
    /// The analyses of the other watches that are on in this watch's semester (Greg, 2026-12-02): what
    /// <see cref="MoveRanking"/> reads to break ties among suggested moves by their gain to those watches. Empty for an
    /// analysis made on its own (a what-if, a course checked alone, a picture).
    /// </summary>
    internal IReadOnlyList<Analysis> OtherWatches => _otherWatches;

    /// <summary>
    /// Tells this analysis which other watches are on. Called once by <see cref="AccessState"/> after every watch of a
    /// semester is analysed and before anything asks for <see cref="Suggestions"/>, which reads them lazily (so an
    /// analysis never waits on another being built: no cycle).
    /// </summary>
    /// <param name="others">The other watches' analyses; this one is left out if present.</param>
    internal void SetOtherWatches(IEnumerable<Analysis> others) => _otherWatches = others.Where(o => !ReferenceEquals(o, this)).ToList();

    private AccessSuggestions? _suggestions;

    /// <summary>
    /// The suggested moves, best first (<see cref="MoveRanking"/>): what the grid's lines and the Access panel's "Moves
    /// that would help" show. Built on first use and then kept.
    /// </summary>
    public AccessSuggestions Suggestions => LazyInitializer.EnsureInitialized(ref _suggestions, () => MoveRanking.For(this));
}
