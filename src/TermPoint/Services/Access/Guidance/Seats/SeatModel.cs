using TermPoint.Models;

namespace TermPoint.Services.Access.Guidance;

/// <summary>
/// Whether a sized watch is part of the seat check, and if not why not. A watch with no size is not in the check at
/// all (it has no entry). Pure data.
/// </summary>
public enum SeatStatus
{
    /// <summary>The watch's students are counted in the seat check.</summary>
    Counted,

    /// <summary>None of the watch's candidate sections has a cap: it is treated as a watch with no size.</summary>
    NoCaps,

    /// <summary>The watch has no full slate, so there is nothing to seat its students in.</summary>
    NoFullSlate,

    /// <summary>The watch could not be checked in full (see <see cref="WatchStatus"/>); its students count as outside students.</summary>
    NotChecked,

    /// <summary>This build has no solver (the browser demo), so seats are not checked.</summary>
    NoSolver,

    /// <summary>The solver did not prove an answer (time limit or an error) for this watch's seat problem.</summary>
    SolverFailed,
}

/// <summary>A course part: one component of one course (the unit seats are counted in). Value equality.</summary>
/// <param name="CourseId">The course id.</param>
/// <param name="ComponentTypeId">The component's section type id; null for a course with at most one component.</param>
internal sealed record SeatPart(string CourseId, string? ComponentTypeId);

/// <summary>One sized watch as the seat model saw it. Immutable.</summary>
/// <param name="WatchId">The watch's tag id.</param>
/// <param name="Students">The watch's number of students.</param>
/// <param name="Status">Whether it is counted, and if not why not.</param>
/// <param name="SearchStatus">How far the watch could be checked (<see cref="WatchStatus"/>).</param>
internal sealed record SeatWatch(string WatchId, int Students, SeatStatus Status, WatchStatus SearchStatus);

/// <summary>One course part of a counted watch. Immutable.</summary>
/// <param name="Part">The part.</param>
/// <param name="CandidateIds">The watch's candidate sections in the part, ordinal sorted.</param>
/// <param name="UsableIds">The candidates that are in some full slate of the watch (each was proved by finding one), ordinal sorted.</param>
internal sealed record WatchPart(SeatPart Part, IReadOnlyList<string> CandidateIds, IReadOnlyList<string> UsableIds);

/// <summary>
/// A counted watch: its students and what is needed to find its full slates. The slates themselves are not listed (a
/// watch can have millions): the seat check starts from a few, <see cref="StartSlates"/>, and asks the search for more
/// only when the program needs them (column generation, see <see cref="SeatCheck"/>). Immutable.
/// </summary>
/// <param name="WatchId">The watch's tag id.</param>
/// <param name="Students">The number of students.</param>
/// <param name="Search">The watch's grouped search, which can find the cheapest full slate for any prices.</param>
/// <param name="StartSlates">
/// A few full slates that between them use every usable section: each is section ids in the engine's group order.
/// First the route's seed slates for the watch that are still full slates (<see cref="SeatSeeds"/>, in seed order);
/// then, for each candidate (in group order) not yet in an earlier start slate, one slate through it.
/// </param>
/// <param name="Parts">The watch's course parts, in group order.</param>
internal sealed record CountedWatch(
    string WatchId, int Students, WatchSearch Search, IReadOnlyList<IReadOnlyList<string>> StartSlates, IReadOnlyList<WatchPart> Parts);

/// <summary>A course part touched by counted watches, with its outside students. Immutable.</summary>
/// <param name="Part">The part.</param>
/// <param name="SectionIds">Every section of the part in the view, ordinal sorted.</param>
/// <param name="Outside">
/// The part's outside students: its sections' caps added up, less the students of every counted watch covering the
/// part (never below 0); 0 when any section of the part has no cap, since uncapped sections hold anyone.
/// </param>
internal sealed record ModelPart(SeatPart Part, IReadOnlyList<string> SectionIds, int Outside);

/// <summary>Counted watches that share a course part, solved together. Immutable.</summary>
/// <param name="Id">The group's id: the smallest watch id (ordinal).</param>
/// <param name="WatchIds">The group's counted watches, ordinal sorted.</param>
internal sealed record SeatModelGroup(string Id, IReadOnlyList<string> WatchIds);

/// <summary>
/// Everything the seat check needs to know about a timetable, worked out without a solver (so it can be tested and
/// shared with <see cref="OutsideExposureFinder"/>). Built in one canonical order (watches by id, sections by id, slates as
/// <see cref="SlateSearch.List"/> gives them), so the same timetable gives the same model whatever order its sections
/// and watches came in. Immutable.
/// </summary>
internal sealed class SeatModel
{
    /// <summary>Every sized watch, ordinal by id, counted or not.</summary>
    public IReadOnlyList<SeatWatch> Sized { get; }

    /// <summary>The counted watches, ordinal by id.</summary>
    public IReadOnlyList<CountedWatch> Counted { get; }

    /// <summary>The parts touched by counted watches, ordinal by course id then component id (null first).</summary>
    public IReadOnlyList<ModelPart> Parts { get; }

    /// <summary>The groups of linked counted watches, ordered by id.</summary>
    public IReadOnlyList<SeatModelGroup> Groups { get; }

    private readonly IReadOnlyDictionary<string, int?> _seats;
    private readonly IReadOnlyDictionary<string, SeatSplit> _splits;
    private readonly IReadOnlyDictionary<SeatPart, ModelPart> _partByKey;
    private readonly IReadOnlyDictionary<string, string> _groupOfWatch;
    private readonly System.Collections.Concurrent.ConcurrentDictionary<string, string> _aloneKeys = new(StringComparer.Ordinal);

    private SeatModel(IReadOnlyList<SeatWatch> sized, IReadOnlyList<CountedWatch> counted, IReadOnlyList<ModelPart> parts,
        IReadOnlyList<SeatModelGroup> groups, IReadOnlyDictionary<string, int?> seats, IReadOnlyDictionary<string, SeatSplit> splits)
    {
        _splits = splits;
        Sized = sized;
        Counted = counted;
        Parts = parts;
        Groups = groups;
        _seats = seats;
        _partByKey = parts.ToDictionary(p => p.Part);
        _groupOfWatch = groups.SelectMany(g => g.WatchIds.Select(w => (w, g.Id))).ToDictionary(x => x.w, x => x.Id);
    }

    /// <summary>A section's whole seats (<see cref="AccessInputs.SeatsOf"/>), for any section used by the model.</summary>
    /// <param name="sectionId">The section id.</param>
    /// <returns>The seats; <c>null</c> for no limit (uncapped, or not a section the model uses).</returns>
    public int? SeatsOf(string sectionId) => _seats.TryGetValue(sectionId, out var seats) ? seats : null;

    /// <summary>A capped section's seats split by its reserves (<see cref="SeatSplit"/>), for any section used by the model.</summary>
    /// <param name="sectionId">The section id.</param>
    /// <returns>The split; null for no limit (uncapped, or not a section the model uses).</returns>
    public SeatSplit? SplitOf(string sectionId) => _splits.GetValueOrDefault(sectionId);

    /// <summary>The most seats of a section a watch's students could take with no other watch present (<see cref="SeatSplit.SeatsFor"/>).</summary>
    /// <param name="watchId">The watch's tag id.</param>
    /// <param name="sectionId">The section id.</param>
    /// <returns>The seats; null for no limit.</returns>
    public int? SeatsFor(string watchId, string sectionId) => SplitOf(sectionId)?.SeatsFor(watchId);

    /// <summary>The most seats of a section some watches' students could take together (<see cref="SeatSplit.SeatsForAny"/>).</summary>
    /// <param name="watchIds">The watches' tag ids.</param>
    /// <param name="sectionId">The section id.</param>
    /// <returns>The seats; null for no limit.</returns>
    public int? SeatsForAny(IEnumerable<string> watchIds, string sectionId) => SplitOf(sectionId)?.SeatsForAny(watchIds);

    /// <summary>True when some section the model uses has a reserve that counts (otherwise every figure is as before reserves).</summary>
    public bool HasReserves => _splits.Values.Any(x => !x.IsPlain);

    /// <summary>A counted watch's alone key for the <see cref="SeatMemo"/> (worked out once per watch).</summary>
    /// <param name="watch">The counted watch.</param>
    /// <returns>The key (see <see cref="SeatKeys.Alone"/>).</returns>
    public string AloneKey(CountedWatch watch) => _aloneKeys.GetOrAdd(watch.WatchId, _ => SeatKeys.Alone(this, watch));

    /// <summary>The model's record of a part, or null when no counted watch touches it.</summary>
    /// <param name="part">The part.</param>
    /// <returns>The part, or null.</returns>
    public ModelPart? PartOf(SeatPart part) => _partByKey.TryGetValue(part, out var p) ? p : null;

    /// <summary>The group a counted watch is in.</summary>
    /// <param name="watchId">The watch id.</param>
    /// <returns>The group's id; null when the watch is not counted.</returns>
    public string? GroupOf(string watchId) => _groupOfWatch.TryGetValue(watchId, out var id) ? id : null;

    /// <summary>
    /// Builds the model. Each watch with a size is looked at in this order: not fully checked (<see cref="SeatStatus.NotChecked"/>),
    /// no full slate (<see cref="SeatStatus.NoFullSlate"/>), no candidate with a cap (<see cref="SeatStatus.NoCaps"/>);
    /// a watch that passes is <see cref="SeatStatus.Counted"/>, however many full slates it has. A watch that is not
    /// counted is not subtracted from any part's outside students, so its students are outside students of its
    /// courses (deliberate).
    /// </summary>
    /// <param name="inputs">The timetable, with its seat rules.</param>
    /// <param name="watches">Every watch, in any order; watches with no size are left out.</param>
    /// <param name="seeds">The route's seed slates (see <see cref="SeatSeeds"/>); null is the same as no seeds.</param>
    /// <returns>The model.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="inputs"/> or <paramref name="watches"/> is null.</exception>
    public static SeatModel Build(AccessInputs inputs, IReadOnlyList<AccessWatch> watches, SeatSeeds? seeds = null)
    {
        ArgumentNullException.ThrowIfNull(inputs);
        ArgumentNullException.ThrowIfNull(watches);

        var sized = new List<SeatWatch>();
        var counted = new List<CountedWatch>();
        foreach (var watch in watches.Where(w => w.Students.HasValue).OrderBy(w => w.TagId, StringComparer.Ordinal))
        {
            int students = watch.Students!.Value;
            var search = WatchSearch.Of(inputs, watch);
            SeatStatus status;
            CountedWatch? entry = null;
            if (search.Status != WatchStatus.Checked) status = SeatStatus.NotChecked;
            else if (!search.Search.Exists()) status = SeatStatus.NoFullSlate;
            else if (!search.Candidates.Any(s => inputs.CapOf(s).HasValue)) status = SeatStatus.NoCaps;
            else
            {
                status = SeatStatus.Counted;
                entry = MakeCounted(watch.TagId, students, search, (seeds ?? SeatSeeds.Empty).For(watch.TagId));
            }
            sized.Add(new SeatWatch(watch.TagId, students, status, search.Status));
            if (entry is not null) counted.Add(entry);
        }

        var parts = BuildParts(inputs, counted);
        var byId = new Dictionary<string, Section>(StringComparer.Ordinal);
        foreach (var section in inputs.Sections) byId.TryAdd(section.Id, section);
        var seats = new Dictionary<string, int?>(StringComparer.Ordinal);
        var splits = new Dictionary<string, SeatSplit>(StringComparer.Ordinal);
        foreach (var id in parts.SelectMany(p => p.SectionIds).Concat(counted.SelectMany(w => w.Parts.SelectMany(p => p.CandidateIds))))
        {
            if (!byId.TryGetValue(id, out var found) || seats.ContainsKey(id)) continue;
            seats[id] = inputs.SeatsOf(found);
            if (SeatSplit.Of(inputs, found) is { } split) splits[id] = split;
        }

        return new SeatModel(sized, counted, parts, BuildGroups(counted), seats, splits);
    }

    /// <summary>
    /// Makes a counted watch's record from its search. The start slates are, first, the seed slates that are still full
    /// slates of this search (<see cref="SlateSearch.IsFullSlate"/>), put in group order and kept once, in seed order;
    /// then the walk over the candidates in group order: for each one not yet in a start slate, a full slate through
    /// it. A candidate with none is not usable; every other is (it is in a seed slate, which is a full slate, or the
    /// walk found one), so the usable sections stay exact and are settled without listing any slates. Same inputs and
    /// same seeds always give the same slates in the same order.
    /// </summary>
    /// <param name="watchId">The watch's tag id.</param>
    /// <param name="students">The watch's students.</param>
    /// <param name="search">The watch's search.</param>
    /// <param name="seedSlates">The route's seed slates for the watch (section ids); possibly stale.</param>
    private static CountedWatch MakeCounted(string watchId, int students, WatchSearch search, IReadOnlyList<IReadOnlyList<string>> seedSlates)
    {
        var usedIds = new HashSet<string>(StringComparer.Ordinal);
        var slateIds = new List<IReadOnlyList<string>>();
        var knownSlates = new HashSet<string>(StringComparer.Ordinal);
        foreach (var seed in seedSlates)
        {
            if (!search.Search.IsFullSlate(seed)) continue;
            var ids = search.Search.InGroupOrder(seed.Select(id => search.Search.Candidate(id)!)).Select(x => x.Id).ToList();
            if (!knownSlates.Add(SeatCheck.SlateKey(ids))) continue;
            slateIds.Add(ids);
            usedIds.UnionWith(ids);
        }
        foreach (var candidate in search.Candidates)
        {
            if (usedIds.Contains(candidate.Id)) continue;
            var slate = search.Search.SlateWithAll([candidate]);
            if (slate is null) continue;
            var ids = search.Search.InGroupOrder(slate).Select(x => x.Id).ToList();
            slateIds.Add(ids);
            usedIds.UnionWith(ids);
        }
        var parts = search.Groups.Select(g => new WatchPart(
            new SeatPart(g.CourseId, g.ComponentTypeId),
            g.Candidates.Select(s => s.Id).Order(StringComparer.Ordinal).ToList(),
            g.Candidates.Where(s => usedIds.Contains(s.Id)).Select(s => s.Id).Order(StringComparer.Ordinal).ToList())).ToList();
        return new CountedWatch(watchId, students, search, slateIds, parts);
    }

    /// <summary>The parts touched by counted watches, each with its sections and outside students.</summary>
    private static List<ModelPart> BuildParts(AccessInputs inputs, IReadOnlyList<CountedWatch> counted)
    {
        var keys = counted.SelectMany(w => w.Parts.Select(p => p.Part)).Distinct()
            .OrderBy(p => p.CourseId, StringComparer.Ordinal).ThenBy(p => p.ComponentTypeId, StringComparer.Ordinal).ToList();
        var parts = new List<ModelPart>();
        foreach (var key in keys)
        {
            var sections = inputs.SectionsOfPart(key.CourseId, key.ComponentTypeId);
            var caps = sections.Select(inputs.CapOf).ToList();
            int outside = 0;
            if (caps.All(c => c.HasValue))
            {
                int covered = counted.Where(w => w.Parts.Any(p => p.Part == key)).Sum(w => w.Students);
                outside = Math.Max(0, caps.Sum(c => c!.Value) - covered);
            }
            parts.Add(new ModelPart(key, sections.Select(s => s.Id).Order(StringComparer.Ordinal).ToList(), outside));
        }
        return parts;
    }

    /// <summary>Links counted watches that have candidates in one part (union-find) into groups.</summary>
    private static List<SeatModelGroup> BuildGroups(IReadOnlyList<CountedWatch> counted)
    {
        var parent = counted.Select((_, i) => i).ToArray();
        int Find(int i) => parent[i] == i ? i : parent[i] = Find(parent[i]);
        var firstOfPart = new Dictionary<SeatPart, int>();
        for (int i = 0; i < counted.Count; i++)
            foreach (var wp in counted[i].Parts)
            {
                if (firstOfPart.TryGetValue(wp.Part, out int j)) parent[Find(i)] = Find(j);
                else firstOfPart[wp.Part] = i;
            }
        return Enumerable.Range(0, counted.Count)
            .GroupBy(Find)
            .Select(g => g.Select(i => counted[i].WatchId).Order(StringComparer.Ordinal).ToList())
            .Select(ids => new SeatModelGroup(ids[0], ids))
            .OrderBy(g => g.Id, StringComparer.Ordinal).ToList();
    }
}
