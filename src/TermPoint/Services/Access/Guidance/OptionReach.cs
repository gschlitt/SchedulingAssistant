using TermPoint.Models;

namespace TermPoint.Services.Access.Guidance;

/// <summary>What freeing one option opens in one course part of the watch. Immutable; pure data (D29: ids and counts).</summary>
/// <param name="Part">The course part.</param>
/// <param name="Opened">
/// How many pairs of one of the problem's sections and one of the part's sections can be in a full slate together once
/// the option is free. For a problem that names no section (no full slate): how many of the part's sections are in one.
/// </param>
/// <param name="Total">The pairs (or sections) there are. With one problem section this is the part's section count.</param>
public sealed record PartOpening(PartKey Part, int Opened, int Total);

/// <summary>What kind of thing a move could also fix (see <see cref="OptionGain"/>).</summary>
public enum OptionGainKind
{
    /// <summary>A watch with no full slate would get one.</summary>
    FullSlate,
    /// <summary>Stranded sections would be in a full slate.</summary>
    Freed,
    /// <summary>Bottlenecks would be gone.</summary>
    Bottleneck,
    /// <summary>More of the students would have a seat.</summary>
    Seats,
}

/// <summary>What else freeing one option could fix in one watch, besides the problem it is an option of. Immutable; pure data.</summary>
/// <param name="WatchId">The watch: the problem's own or another; for a shared seat shortage, the first of the watches.</param>
/// <param name="Kind">What it could fix.</param>
/// <param name="Count">How many stranded sections (the option itself included) or bottlenecks; for seats, the students more; 0 for a full slate.</param>
public sealed record OptionGain(string WatchId, OptionGainKind Kind, int Count = 0)
{
    /// <summary>For <see cref="OptionGainKind.Seats"/>: the students that could have a seat, with the section free; null otherwise.</summary>
    public StudentsSeated? Seats { get; init; }

    /// <summary>For a seat shortage that watches have together: the watches after <see cref="WatchId"/>, joined with a line feed; empty otherwise.</summary>
    public string WithWatchIds { get; init; } = string.Empty;
}

/// <summary>One section whose move could fix a problem, with what its move could open up at best. Immutable; pure data.</summary>
/// <param name="SectionId">The section that could move.</param>
/// <param name="Openings">
/// Per course part of the watch, in the watch's group order, what freeing the section opens; empty for a problem ranked
/// by seats, and when freeing it leaves the watch with no full slate (more moves are needed, so one move opens nothing).
/// </param>
/// <param name="Seats">
/// For a problem ranked by seats: the students that could have a seat once the section is free (with those of the other
/// watches, for a shared shortage); null otherwise, and when it could not be worked out.
/// </param>
public sealed record RankedOption(string SectionId, IReadOnlyList<PartOpening> Openings, StudentsSeated? Seats)
{
    /// <summary>For a problem ranked by seats: the students that can have a seat now, to tell a move that helps from one that doesn't; null when <see cref="Seats"/> is.</summary>
    public int? SeatedNow { get; init; }

    /// <summary>What else the move could fix, in the watches' order (Greg, 2026-12-27); empty for nothing.</summary>
    public IReadOnlyList<OptionGain> Gains { get; init; } = [];

    /// <summary>The part the option opens least of, by share (the first such part): what still holds the problem's sections back. Null with no openings.</summary>
    public PartOpening? Tightest => Openings.Count == 0 ? null
        : Openings.Aggregate((least, p) => OptionReach.CompareShares(p, least) < 0 ? p : least);
}

/// <summary>
/// Ranks a problem's options by reach: how much of what blocks the problem each section's move could open up (Greg,
/// 2026-12-14). Every option fixes the problem by its own terms, but not equally: with PHYS111 B07 stranded because it
/// clashes with all 22 ENGR120 lectures, moving one lecture lets B07 go with that one, and moving B07 lets it go with
/// all 22. Pure and static.
///
/// <para><b>What is measured.</b> The option is freed (set at a time that clashes with nothing), so this is the most its
/// move could open; a real time may open less, and only the spot's own verdict says how much. Nothing here is a promise
/// about a place, or about other watches.</para>
///
/// <para><b>The order.</b> Options are compared by their tightest part first (the smallest share opened), then the next
/// tightest, and so on. A part that is equally tight for every option (a course with one usable section, say) therefore
/// decides nothing, and the blocking part need not be found separately. A seat shortage is ranked by the
/// students still without a seat, fewest first: a section can open every lab and seat nobody more. Options that tie are
/// ordered by what else they could fix (<see cref="RankedOption.Gains"/>: full slates given, stranded sections freed,
/// bottlenecks cleared, then students seated), then keep the problem's order.</para>
/// </summary>
public static class OptionReach
{
    /// <summary>
    /// The problem's options, the one that opens the most first. Can be slow: a seat shortage needs a seat check for
    /// each option, and reading the options of a <see cref="RouteProblemKind.WorseThanStart"/> problem may work them out
    /// (see <see cref="RouteAnalysis.Of"/>), so call it off the UI thread.
    /// </summary>
    /// <param name="now">The timetable now.</param>
    /// <param name="problem">The problem, found in <paramref name="now"/>.</param>
    /// <param name="watches">Every watch on, in the route's fixed order: the problem's watch, and those it shares seats with.</param>
    /// <param name="cancel">Looked at before each option.</param>
    /// <param name="seats">The seat check of <paramref name="now"/> over <paramref name="watches"/>, when the caller has it (it can take a second); null runs it.</param>
    /// <returns>
    /// Every option once. A declared problem, a watch that is missing from <paramref name="watches"/> or could not be
    /// checked, and an option that is no candidate of the watch get no openings, so those keep the problem's order.
    /// </returns>
    /// <exception cref="ArgumentNullException"><paramref name="now"/>, <paramref name="problem"/> or <paramref name="watches"/> is null.</exception>
    /// <exception cref="OperationCanceledException"><paramref name="cancel"/> was cancelled.</exception>
    public static IReadOnlyList<RankedOption> Rank(AccessInputs now, RouteProblem problem, IReadOnlyList<AccessWatch> watches,
        CancellationToken cancel = default, SeatFacts? seats = null)
    {
        ArgumentNullException.ThrowIfNull(now);
        ArgumentNullException.ThrowIfNull(problem);
        ArgumentNullException.ThrowIfNull(watches);

        var watch = watches.FirstOrDefault(w => w.TagId == problem.WatchId);
        var ws = watch is null ? null : WatchSearch.Of(now, watch);
        if (ws is not { Status: WatchStatus.Checked })
            return problem.Options.Select(id => new RankedOption(id, [], null)).ToList();

        var targets = TargetsOf(ws, problem);
        bool bySeats = problem.Kind == RouteProblemKind.SeatShortage;
        seats ??= SeatCheck.Check(now, watches);
        var strandings = watches.Select(w => StrandingOf(now, w, problem)).OfType<Stranding>().ToList();
        var bottlenecks = watches.Select(w => BottlenecksOf(now, w, problem, seats)).OfType<Bottlenecks>().ToList();
        var shortages = ShortagesOf(now, watches, seats);
        var mine = bySeats ? shortages.FirstOrDefault(s => s.IsOf(problem)) ?? OwnShortage(now, watches, problem) : null;
        if (mine is not null) shortages.Remove(mine);
        var ranked = new List<RankedOption>();
        foreach (var id in problem.Options)
        {
            cancel.ThrowIfCancellationRequested();
            ranked.Add(new RankedOption(id, bySeats || ws.Find(id) is null ? [] : OpeningsOf(ws.Freed([id]).Search, targets, problem),
                mine is null ? null : SeatedWithFree(now, mine, id))
            {
                SeatedNow = mine?.Now.Seated,
                Gains = [.. strandings.Select(o => GainOf(o, id)).OfType<OptionGain>(),
                         .. bottlenecks.Select(o => GainOf(o, id)).OfType<OptionGain>(),
                         .. shortages.Select(o => GainOf(now, o, id)).OfType<OptionGain>()],
            });
        }

        // OrderBy is stable, so ties keep the problem's order.
        var byReach = bySeats
            ? ranked.OrderBy(o => o.Seats?.Unseated ?? int.MaxValue)
            : ranked.OrderBy(o => o.Openings, Comparer<IReadOnlyList<PartOpening>>.Create((a, b) => CompareOpenings(b, a)));
        return byReach.ThenByDescending(o => o.Gains.Count(g => g.Kind == OptionGainKind.FullSlate))
            .ThenByDescending(o => Total(o, OptionGainKind.Freed)).ThenByDescending(o => Total(o, OptionGainKind.Bottleneck))
            .ThenByDescending(o => Total(o, OptionGainKind.Seats)).ToList();

        static int Total(RankedOption o, OptionGainKind kind) => o.Gains.Where(g => g.Kind == kind).Sum(g => g.Count);
    }

    /// <summary>What a move could fix in one watch: that it has no full slate, or its stranded sections.</summary>
    /// <param name="Watch">The grouped watch.</param>
    /// <param name="NoSlate">Whether it has no full slate.</param>
    /// <param name="Stranded">Its stranded sections, without the one the problem is about; empty with no full slate.</param>
    private sealed record Stranding(WatchSearch Watch, bool NoSlate, IReadOnlyList<Section> Stranded);

    /// <summary>
    /// The stranded sections of a watch, or that it has no full slate, besides the problem itself.
    /// </summary>
    /// <param name="now">The timetable now.</param>
    /// <param name="watch">The watch.</param>
    /// <param name="problem">The problem being ranked, left out of its own watch's list.</param>
    /// <returns>What is wrong; null when nothing is, or the watch could not be checked.</returns>
    private static Stranding? StrandingOf(AccessInputs now, AccessWatch watch, RouteProblem problem)
    {
        var ws = WatchSearch.Of(now, watch);
        if (ws.Status != WatchStatus.Checked) return null;
        bool own = watch.TagId == problem.WatchId;
        if (!ws.Search.Exists()) return own ? null : new Stranding(ws, true, []);
        var stranded = ws.Candidates.Where(s => !ws.Search.ExistsWith(s)
            && !(own && problem.Kind == RouteProblemKind.Stranded && problem.SectionIds.Contains(s.Id))).ToList();
        return stranded.Count == 0 ? null : new Stranding(ws, false, stranded);
    }

    /// <summary>What freeing a section fixes in one watch; null for nothing, or when it is no timed candidate there.</summary>
    private static OptionGain? GainOf(Stranding stranding, string optionId)
    {
        var ws = stranding.Watch;
        if (ws.Find(optionId) is not { } option || !WatchSearch.HasTime(option)) return null;
        var freed = ws.Freed([optionId]).Search;
        if (stranding.NoSlate) return freed.Exists() ? new OptionGain(ws.Watch.TagId, OptionGainKind.FullSlate) : null;
        int count = stranding.Stranded.Count(freed.ExistsWith);
        return count == 0 ? null : new OptionGain(ws.Watch.TagId, OptionGainKind.Freed, count);
    }

    /// <summary>A watch's bottlenecks, besides the problem itself.</summary>
    /// <param name="Watch">The grouped watch.</param>
    /// <param name="Findings">The bottlenecks; never empty.</param>
    private sealed record Bottlenecks(WatchSearch Watch, IReadOnlyList<NarrowingFinding> Findings);

    /// <summary>
    /// The bottlenecks a watch's problem list shows (<see cref="WatchProblems"/>): those of a watch with a full slate that
    /// is not counted in seats, where a shortage takes their place.
    /// </summary>
    /// <param name="now">The timetable now.</param>
    /// <param name="watch">The watch.</param>
    /// <param name="problem">The problem being ranked, left out of its own watch's list.</param>
    /// <param name="seats">The seat check now, which says whether the watch is counted.</param>
    /// <returns>The bottlenecks; null for none.</returns>
    private static Bottlenecks? BottlenecksOf(AccessInputs now, AccessWatch watch, RouteProblem problem, SeatFacts seats)
    {
        if (seats.Watches.Any(w => w.WatchId == watch.TagId && w.Status == SeatStatus.Counted)) return null;
        var ws = WatchSearch.Of(now, watch);
        if (ws.Status != WatchStatus.Checked) return null;
        var own = watch.TagId == problem.WatchId ? problem.Narrowing : null;
        var findings = WatchFacts.Assess(ws, null).Facts.Narrowings.Where(f => own is null || !f.SamePair(own)).ToList();
        return findings.Count == 0 ? null : new Bottlenecks(ws, findings);
    }

    /// <summary>The bottlenecks freeing a section clears in one watch; null for none, or when it is no timed candidate there.</summary>
    private static OptionGain? GainOf(Bottlenecks bottlenecks, string optionId)
    {
        var ws = bottlenecks.Watch;
        if (ws.Find(optionId) is not { } option || !WatchSearch.HasTime(option)) return null;
        var left = WatchFacts.Assess(ws.Freed([optionId]), null).Facts.Narrowings;
        int cleared = bottlenecks.Findings.Count(f => !left.Any(f.SamePair));
        return cleared == 0 ? null : new OptionGain(ws.Watch.TagId, OptionGainKind.Bottleneck, cleared);
    }

    /// <summary>A seat shortage of one watch, or of several that need the same sections.</summary>
    /// <param name="Members">The watches, seated together.</param>
    /// <param name="Now">The students that can have a seat now.</param>
    /// <param name="Covered">Ids of the sections the watches cover: freeing any other changes nothing.</param>
    /// <param name="Seeds">The slates the figure now ended with; each option's program starts from them.</param>
    internal sealed record Shortage(IReadOnlyList<AccessWatch> Members, StudentsSeated Now, IReadOnlySet<string> Covered, SeatSeeds? Seeds)
    {
        /// <summary>Whether this is the shortage a problem is about.</summary>
        /// <param name="problem">A seat shortage.</param>
        /// <returns><c>true</c> when it is.</returns>
        public bool IsOf(RouteProblem problem) =>
            Members.Any(w => w.TagId == problem.WatchId) && Members.Count > 1 == (problem.Cause == ShortCause.Shared);
    }

    /// <summary>
    /// The seat shortages there are now, each once. Where watches are short because they share sections, the shortage is
    /// theirs together (it includes what each lacks alone); otherwise it is each short watch's own.
    /// </summary>
    /// <param name="now">The timetable now.</param>
    /// <param name="watches">Every watch on.</param>
    /// <param name="seats">The seat check now.</param>
    /// <returns>The shortages.</returns>
    private static List<Shortage> ShortagesOf(AccessInputs now, IReadOnlyList<AccessWatch> watches, SeatFacts seats)
    {
        var shared = seats.Groups.Where(g => SeatFacts.Whole(g.SharedShort) > 0).ToList();
        var together = shared.Select(g => watches.Where(w => g.WatchIds.Contains(w.TagId)).ToList());
        var alone = seats.Watches.Where(w => SeatFacts.Whole(w.AloneShort) > 0 && !shared.Any(g => g.WatchIds.Contains(w.WatchId)))
            .Select(w => watches.Where(x => x.TagId == w.WatchId).ToList());
        return together.Concat(alone).Select(members => ShortageOf(now, members)).OfType<Shortage>().ToList();
    }

    /// <summary>The shortage of a watch on its own, when <see cref="ShortagesOf"/> only lists the one it shares; null when it can't be counted.</summary>
    internal static Shortage? OwnShortage(AccessInputs now, IReadOnlyList<AccessWatch> watches, RouteProblem problem)
    {
        var ids = (problem.Cause == ShortCause.Shared ? problem.WithWatchIds ?? [] : []).Append(problem.WatchId);
        return ShortageOf(now, watches.Where(w => ids.Contains(w.TagId)).ToList());
    }

    /// <summary>The shortage of some watches seated together; null when they can't be counted.</summary>
    private static Shortage? ShortageOf(AccessInputs now, IReadOnlyList<AccessWatch> members) =>
        SeatCheck.MostSeatedTogether(now, members, null, out var seeds) is not { } figure ? null
            : new Shortage(members, figure, members.SelectMany(w => w.CoveredSections(now)).Select(s => s.Id).ToHashSet(StringComparer.Ordinal), seeds);

    /// <summary>The students of a shortage's watches that could have a seat with one section free; null when it can't be counted.</summary>
    internal static StudentsSeated? SeatedWithFree(AccessInputs now, Shortage shortage, string optionId)
    {
        if (now.Sections.FirstOrDefault(s => s.Id == optionId) is not { } section) return null;
        return shortage.Covered.Contains(optionId)
            ? SeatCheck.MostSeatedTogether(Spot.Lay(now, [Spot.FreedCopy(section)]), shortage.Members, shortage.Seeds, out _)
            : shortage.Now;
    }

    /// <summary>The students more that freeing a section could seat; null for none.</summary>
    private static OptionGain? GainOf(AccessInputs now, Shortage shortage, string optionId)
    {
        if (SeatedWithFree(now, shortage, optionId) is not { } seated || seated.Seated <= shortage.Now.Seated) return null;
        return new OptionGain(shortage.Members[0].TagId, OptionGainKind.Seats, seated.Seated - shortage.Now.Seated)
        {
            Seats = seated,
            WithWatchIds = string.Join('\n', shortage.Members.Skip(1).Select(w => w.TagId)),
        };
    }

    /// <summary>
    /// The sections whose way into a full slate the options are judged on: those the problem names that are in none now
    /// (a worse watch's problem may also name sections that are merely involved), or all it names when each is in one.
    /// </summary>
    /// <param name="ws">The problem's watch now.</param>
    /// <param name="problem">The problem.</param>
    /// <returns>The sections; empty when the problem names no candidate of the watch.</returns>
    private static IReadOnlyList<Section> TargetsOf(WatchSearch ws, RouteProblem problem)
    {
        var named = problem.SectionIds.Select(ws.Find).OfType<Section>().ToList();
        var stranded = named.Where(s => !ws.Search.ExistsWith(s)).ToList();
        return stranded.Count > 0 ? stranded : named;
    }

    /// <summary>What a watch's timetable opens to the targets, part by part (see <see cref="PartOpening"/>).</summary>
    /// <param name="search">The watch's search with the option free.</param>
    /// <param name="targets">The problem's sections; none asks about full slates in general.</param>
    /// <param name="problem">The problem; for a <see cref="RouteProblemKind.Narrowed"/> one only the part its sections reach too few of is counted.</param>
    /// <returns>The openings, in group order; empty when there is still no full slate.</returns>
    private static IReadOnlyList<PartOpening> OpeningsOf(SlateSearch search, IReadOnlyList<Section> targets, RouteProblem problem)
    {
        if (!search.Exists()) return [];
        var openings = new List<PartOpening>();
        foreach (var group in search.Groups)
        {
            var part = new PartKey(group.CourseId, group.ComponentTypeId);
            if (problem.Narrowing is { } finding && part != finding.Reached) continue;
            if (targets.Count == 0)
            {
                openings.Add(new PartOpening(part, group.Candidates.Count(search.ExistsWith), group.Candidates.Count));
                continue;
            }
            // A slate holds one section of a part, so a target pairs with nothing in its own.
            var pairing = targets.Where(t => group.Candidates.All(c => c.Id != t.Id)).ToList();
            if (pairing.Count == 0) continue;
            openings.Add(new PartOpening(part,
                pairing.Sum(t => group.Candidates.Count(c => search.ExistsWithAll([t, c]))),
                pairing.Count * group.Candidates.Count));
        }
        return openings;
    }

    /// <summary>Compares two parts by the share opened, exactly (no division).</summary>
    /// <param name="a">One part.</param>
    /// <param name="b">The other.</param>
    /// <returns>Below 0 when <paramref name="a"/> opens the smaller share, 0 when equal, above 0 otherwise.</returns>
    internal static int CompareShares(PartOpening a, PartOpening b) =>
        ((long)a.Opened * b.Total).CompareTo((long)b.Opened * a.Total);

    /// <summary>
    /// Compares two options' openings, tightest share first. No openings at all (still no full slate) is below any.
    /// </summary>
    /// <param name="a">One option's openings.</param>
    /// <param name="b">The other's, over the same parts.</param>
    /// <returns>Below 0 when <paramref name="a"/> opens less, 0 when they tie, above 0 otherwise.</returns>
    private static int CompareOpenings(IReadOnlyList<PartOpening> a, IReadOnlyList<PartOpening> b)
    {
        var byShare = Comparer<PartOpening>.Create(CompareShares);
        foreach (var (x, y) in a.Order(byShare).Zip(b.Order(byShare)))
            if (CompareShares(x, y) is var c and not 0) return c;
        return a.Count.CompareTo(b.Count);
    }
}
