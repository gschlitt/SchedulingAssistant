using TermPoint.Models;

namespace TermPoint.Services.Access.Guidance;

/// <summary>
/// One watch in one timetable, grouped and ready to search. Built once and shared by the watch's facts, problems and
/// fixes, so the grouping and the compatibility matrix are never worked out twice for the same question. A section
/// "has a time" when it has at least one meeting; sections with no time are never freed, never in a plan and never an
/// option (freeing one changes nothing: it conflicts with nothing already). Immutable once built; safe to share.
/// </summary>
internal sealed class WatchSearch
{
    private static readonly IReadOnlySet<string> NoPins = new HashSet<string>();

    private readonly IReadOnlyDictionary<string, Section> _candidateById;

    /// <summary>The watch.</summary>
    public AccessWatch Watch { get; }

    /// <summary>How far the watch could be checked; only <see cref="WatchStatus.Checked"/> searches mean anything.</summary>
    public WatchStatus Status { get; }

    /// <summary>The component groups; empty unless the watch was checked (or only incomplete).</summary>
    public IReadOnlyList<ComponentGroup> Groups { get; }

    /// <summary>The slate search over <see cref="Groups"/>, with this instance's freed sections set aside.</summary>
    public SlateSearch Search { get; }

    /// <summary>Every candidate section, in group order then section order.</summary>
    public IReadOnlyList<Section> Candidates { get; }

    /// <summary>The ids of the sections freed in this instance (moved to a free time), ordinal.</summary>
    public IReadOnlySet<string> FreedIds { get; }

    private WatchSearch(AccessWatch watch, WatchStatus status, IReadOnlyList<ComponentGroup> groups, SlateSearch search,
        IReadOnlyList<Section> candidates, IReadOnlyDictionary<string, Section> candidateById, IReadOnlySet<string> freedIds)
    {
        Watch = watch;
        Status = status;
        Groups = groups;
        Search = search;
        Candidates = candidates;
        _candidateById = candidateById;
        FreedIds = freedIds;
    }

    /// <summary>
    /// Groups a watch's sections the way <see cref="AccessAnalyzer"/> does: its courses in the inputs' course order;
    /// more than <see cref="AccessAnalyzer.MaxCourses"/> is <see cref="WatchStatus.TooLarge"/> (nothing grouped), a
    /// course with a missing component is <see cref="WatchStatus.Incomplete"/>, nothing to take is
    /// <see cref="WatchStatus.NoGroups"/>. No pins: guidance judges the whole watch.
    /// </summary>
    /// <param name="inputs">The timetable.</param>
    /// <param name="watch">The watch.</param>
    /// <returns>The grouped watch.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="inputs"/> or <paramref name="watch"/> is null.</exception>
    public static WatchSearch Of(AccessInputs inputs, AccessWatch watch)
    {
        ArgumentNullException.ThrowIfNull(inputs);
        ArgumentNullException.ThrowIfNull(watch);
        var covered = watch.CoveredSections(inputs);
        var courseIds = covered.Where(s => s.CourseId is not null).Select(s => s.CourseId!)
            .Distinct().OrderBy(c => c, inputs.CourseOrder).ToList();
        IReadOnlyList<ComponentGroup> groups = [];
        var status = WatchStatus.Checked;
        if (courseIds.Count > AccessAnalyzer.MaxCourses)
        {
            status = WatchStatus.TooLarge;
        }
        else
        {
            var grouping = ComponentGrouping.Build(inputs, covered, courseIds, NoPins);
            groups = grouping.Groups;
            if (grouping.Missing.Count > 0) status = WatchStatus.Incomplete;
            else if (groups.Count == 0) status = WatchStatus.NoGroups;
        }

        var candidates = groups.SelectMany(g => g.Candidates).ToList();
        var byId = new Dictionary<string, Section>(StringComparer.Ordinal);
        foreach (var s in candidates) byId.TryAdd(s.Id, s);
        var search = new SlateSearch(groups, oneCampusRule: !watch.MultiCampus);
        return new WatchSearch(watch, status, groups, search, candidates, byId, new SortedSet<string>(StringComparer.Ordinal));
    }

    /// <summary>The same watch with more sections moved to a free time (their time conflicts set aside, campus kept).</summary>
    /// <param name="sectionIds">The sections to free; ids that are not candidates are ignored.</param>
    /// <returns>A search over the same groups; this instance is unchanged, and is returned itself when nothing new is freed.</returns>
    public WatchSearch Freed(IEnumerable<string> sectionIds)
    {
        var sections = new List<Section>();
        var freed = new SortedSet<string>(FreedIds, StringComparer.Ordinal);
        foreach (var id in sectionIds)
            if (_candidateById.TryGetValue(id, out var section) && freed.Add(id)) sections.Add(section);
        if (sections.Count == 0) return this;
        return new WatchSearch(Watch, Status, Groups, Search.WithFreed(sections), Candidates, _candidateById, freed);
    }

    /// <summary>A candidate section by id.</summary>
    /// <param name="sectionId">The section's id.</param>
    /// <returns>The section, or null when it is not a candidate of this watch.</returns>
    public Section? Find(string sectionId) => _candidateById.TryGetValue(sectionId, out var s) ? s : null;

    /// <summary>Whether a section has a time (at least one meeting): only such sections can be freed, planned or offered.</summary>
    /// <param name="section">The section.</param>
    /// <returns><c>true</c> when it has a meeting.</returns>
    public static bool HasTime(Section section) => section.Schedule.Count > 0;
}
