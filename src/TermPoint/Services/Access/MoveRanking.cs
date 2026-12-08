using TermPoint.Models;

namespace TermPoint.Services.Access;

/// <summary>What a suggested move would do.</summary>
public enum SuggestionKind
{
    /// <summary>The watch has no full slate, and moving the section (or either section) to a free time gives it one.</summary>
    FullSlate,
    /// <summary>Moving the section to a free time frees stranded sections (judged against the slates that count).</summary>
    Frees,
    /// <summary>
    /// The watch needs two moves that split into two separate one-move problems (<see cref="FewestMoves"/>):
    /// moving any section of <see cref="Suggestion.Problem"/> fixes that problem only.
    /// </summary>
    OneOfTwoProblems,
}

/// <summary>
/// One suggested move and what it would do (Greg, 2026-11-27, "Tiles show what is, lines show what you could do").
/// Data only, no sentences; the wording lives in <c>AccessText</c>.
/// </summary>
/// <param name="Kind">What the move would do.</param>
/// <param name="Sections">
/// The section to move; two when either end of one conflict would do exactly the same ("Move CIVL303 T1A or CIVL315
/// 101"); for <see cref="SuggestionKind.OneOfTwoProblems"/>, every section of the problem.
/// </param>
/// <param name="Lines">The conflicts the grid draws for the suggestion: the ones the move clears that its hover names.</param>
/// <param name="Reason">For a <see cref="SuggestionKind.FullSlate"/> move of one section: why it can't stay where it is
/// (the qualifier in its hover, and the Why list); null otherwise or when the narrative has none.</param>
/// <param name="SlatesBefore">Slates before the move (0 with no full slate).</param>
/// <param name="SlatesBeforeCapped">Whether <paramref name="SlatesBefore"/> stopped at the cap.</param>
/// <param name="SlatesAfter">Slates after the move; 0 when the watch would still have no full slate.</param>
/// <param name="SlatesAfterCapped">Whether <paramref name="SlatesAfter"/> stopped at the cap.</param>
/// <param name="StrandedAfter">For <see cref="SuggestionKind.FullSlate"/>: how many sections no full slate would use after the move.</param>
/// <param name="Freed">For <see cref="SuggestionKind.Frees"/>: the stranded sections the move frees: never the moved section itself, except in a fallback
/// self-move (see <see cref="MoveRanking"/>), whose only freed section is itself.</param>
/// <param name="Problem">For <see cref="SuggestionKind.OneOfTwoProblems"/>: the problem; otherwise null.</param>
public sealed record Suggestion(
    SuggestionKind Kind,
    IReadOnlyList<Section> Sections,
    IReadOnlyList<SectionPair> Lines,
    MoveReason? Reason,
    int SlatesBefore,
    bool SlatesBeforeCapped,
    int SlatesAfter,
    bool SlatesAfterCapped,
    int StrandedAfter,
    IReadOnlyList<Section> Freed,
    MoveProblem? Problem);

/// <summary>What moving a section to a free time would do for another watch it is in.</summary>
/// <param name="GivesFullSlate">The other watch has no full slate and would get one.</param>
/// <param name="Freed">How many of the other watch's stranded sections it would free (0 when <paramref name="GivesFullSlate"/>).</param>
public sealed record MoveEffect(bool GivesFullSlate, int Freed);

/// <summary>The suggested moves of a watch, best first (<see cref="MoveRanking"/>).</summary>
/// <param name="Moves">At most <see cref="MaxShown"/> suggestions, ranked.</param>
/// <param name="ProblemCount">2 when the moves are the two separate problems of <see cref="SuggestionKind.OneOfTwoProblems"/>; otherwise 0.</param>
public sealed record AccessSuggestions(IReadOnlyList<Suggestion> Moves, int ProblemCount)
{
    /// <summary>
    /// The most suggestions shown (Greg, 2026-11-27: two; raised to three 2026-12-03): enough to offer a choice,
    /// few enough not to overwhelm (user axiom 8). The grid's lines and the panel show the same ones.
    /// </summary>
    public const int MaxShown = 3;

    /// <summary>Nothing to suggest.</summary>
    public static AccessSuggestions None { get; } = new([], 0);

    /// <summary>The best suggestion; null when there is none.</summary>
    public Suggestion? Top => Moves.Count > 0 ? Moves[0] : null;
}

/// <summary>A one-move fix (no full slate) and its exact outcome: what moving the section to a free time gives.</summary>
/// <param name="Option">The section to move, with the conflicts its move clears.</param>
/// <param name="Group">The index of its group.</param>
/// <param name="Slates">Full slates after the move (at most the cap).</param>
/// <param name="Capped">Whether <paramref name="Slates"/> stopped at the cap.</param>
/// <param name="StrandedIds">Ids of the candidates no full slate would use after the move (the moved group's other sections included).</param>
internal sealed record FixOutcome(MoveOption Option, int Group, int Slates, bool Capped, IReadOnlySet<string> StrandedIds);

/// <summary>
/// Ranks the single moves that would help a watch (Greg's user axioms 6-8, 2026-11-27: "show me a move or two that
/// would improve access greatly; the fewer sections to move the better; don't overwhelm me"). One-move suggestions
/// only; a move goes to "a free time": a time when the section conflicts with no other section of the watches it's
/// in (instructors, rooms, other courses and allowed start times are not checked, so a time is never named).
///
/// <para><b>Ranking:</b> moves that bring a full slate back first, by fewest sections stranded afterwards, then most
/// slates; then moves that free stranded sections, by most freed, then most slates (ties: a move with a line to draw,
/// then the root of more of the freed sections' narratives, then list order). Ties among suggested moves, in either
/// group, go first to the move that does most for the other watches that are on (<see cref="EffectOn"/>: full slates
/// given, then stranded sections freed; Greg, 2026-12-02). Either end of one conflict with
/// exactly the same outcome is one suggestion ("Move CIVL303 T1A or CIVL315 101"). At most
/// <see cref="AccessSuggestions.MaxShown"/> are kept. A watch needing two moves that split into two separate one-move
/// problems shows one suggestion per problem instead.</para>
///
/// <para><b>Stranded:</b> a section no full slate can reach, so with no full slate nothing is stranded (Greg,
/// 2026-12-02) and each fix states what it would leave stranded. "Frees" needs a full slate and is measured against
/// the full slates; a move out of the way only removes conflicts, so freeing never strands anything new.</para>
///
/// <para><b>Self-moves:</b> moving a stranded section itself to a free time always frees it, so it is the obvious move
/// and is suggested only as a fallback, when no move frees any other stranded section (Greg, 2026-12-05: GEOL-Y3's
/// GEOL338 L08 clashes with two single lectures, so moving either lecture frees nothing and its own move is the only
/// fix; leaving self-moves out showed no suggestion at all, and ranking them with the rest padded every list with
/// them). A self-move's only freed section is itself.</para>
///
/// <para><b>Pruning:</b> a stranded section's narrative (<see cref="StrandedReasons"/>) is a proof built from the
/// sections it names, so only those sections can free it; when some stranded section has no narrative every section
/// is tried. Pure and static.</para>
/// </summary>
public static class MoveRanking
{
    /// <summary>
    /// Ranks the one-move fixes of groups that have no full slate, merging either end of one conflict when their
    /// outcomes are identical. Run by <see cref="AccessAnalyzer"/> before the roles, which it judges against the top one.
    /// </summary>
    /// <param name="groups">The component groups.</param>
    /// <param name="search">A search over the groups (no section moved).</param>
    /// <param name="options">The one-move options (<see cref="FewestMoves"/> with one move needed).</param>
    /// <param name="cap">The slate-count cap.</param>
    /// <returns>The fixes, best first; each entry one outcome, or two merged.</returns>
    internal static IReadOnlyList<IReadOnlyList<FixOutcome>> RankFixes(
        IReadOnlyList<ComponentGroup> groups, SlateSearch search, IReadOnlyList<MoveOption> options, int cap)
    {
        var allIds = groups.SelectMany(g => g.Candidates).Select(s => s.Id).ToList();
        var outcomes = new List<FixOutcome>();
        foreach (var option in options)
        {
            int g = GroupOf(groups, option.Section);
            var r = search.WithFree(option.Section).Count(cap);
            if (r.Count == 0) continue;
            outcomes.Add(new FixOutcome(option, g, r.Count, r.Capped,
                allIds.Where(id => !r.UsedSectionIds.Contains(id)).ToHashSet()));
        }
        // Stable: ties keep group order, then section order (the options' order).
        var ranked = ByOutcome(outcomes, o => o).ToList();
        var result = new List<IReadOnlyList<FixOutcome>>();
        var used = new HashSet<FixOutcome>();
        foreach (var o in ranked)
        {
            if (!used.Add(o)) continue;
            var twin = ranked.FirstOrDefault(p => !used.Contains(p) && p.Group != o.Group
                && SectionOverlap.Conflicts(o.Option.Section, p.Option.Section)
                && p.Slates == o.Slates && p.Capped == o.Capped && p.StrandedIds.SetEquals(o.StrandedIds));
            if (twin is null) { result.Add([o]); continue; }
            used.Add(twin);
            result.Add([o, twin]);
        }
        return result;
    }

    /// <summary>
    /// Orders one-move fixes by what each gives its own watch: fewest sections stranded afterwards, then capped counts
    /// (more than the cap), then most slates. A stable sort, so equal outcomes keep their order.
    /// </summary>
    /// <typeparam name="T">The thing ordered (an outcome, or a merged group of outcomes).</typeparam>
    /// <param name="items">The items.</param>
    /// <param name="outcome">Gives an item's outcome (a merged group: its first, the twins being equal).</param>
    /// <returns>The items in order; chain <c>ThenBy</c> to break ties.</returns>
    private static IOrderedEnumerable<T> ByOutcome<T>(IEnumerable<T> items, Func<T, FixOutcome> outcome) =>
        items.OrderBy(i => outcome(i).StrandedIds.Count)
            .ThenByDescending(i => outcome(i).Capped)
            .ThenByDescending(i => outcome(i).Slates);

    /// <summary>
    /// What moving a section (or either of two, when both would do the same) to a free time would do for the other
    /// watches that are on (Greg, 2026-12-02: ranking ties are broken by this gain): how many would get a full slate and
    /// how many stranded sections the rest would be freed of. A watch counts only when every section would do the same
    /// for it, as <see cref="SemesterAccess.EffectsElsewhere"/> says. Compares lexicographically: full slates first.
    /// </summary>
    /// <param name="a">The analysis the move belongs to; its <see cref="Analysis.OtherWatches"/> are asked.</param>
    /// <param name="sections">The section to move, or the two ends of one conflict.</param>
    /// <returns>(0, 0) when there are no other watches or nothing changes for them.</returns>
    private static (int FullSlates, int Freed) GainElsewhere(Analysis a, IReadOnlyList<Section> sections)
    {
        int full = 0, freed = 0;
        foreach (var other in a.OtherWatches)
            if (EffectOnAll(other, sections) is { } effect)
            {
                if (effect.GivesFullSlate) full++; else freed += effect.Freed;
            }
        return (full, freed);
    }

    /// <summary>
    /// The effect on one other watch of moving any of the given sections: the shared effect, or null when the first
    /// has none or the sections differ (so "either end" is claimed only when both ends would give it).
    /// </summary>
    /// <param name="other">The other watch's analysis.</param>
    /// <param name="sections">The section to move, or the two ends of one conflict; not empty.</param>
    /// <returns>The effect; null for none.</returns>
    internal static MoveEffect? EffectOnAll(Analysis other, IReadOnlyList<Section> sections)
    {
        var effects = sections.Select(x => EffectOn(other, x)).ToList();
        return effects[0] is { } first && effects.All(e => e == first) ? first : null;
    }

    /// <summary>
    /// The suggestions for an analysis (see the class remarks). Built lazily by <see cref="Analysis.Suggestions"/>.
    /// </summary>
    /// <param name="a">The analysis, made with the sections kept in place.</param>
    /// <returns>The suggestions; <see cref="AccessSuggestions.None"/> when there are none, the watch is too large or pins are set.</returns>
    internal static AccessSuggestions For(Analysis a)
    {
        if (a.Health == AccessHealth.TooLarge || a.IsIncomplete || a.PinnedSectionIds.Count > 0 || a.HasNoGroups) return AccessSuggestions.None;
        var moves = new List<Suggestion>();
        if (!a.HasSlate)
        {
            if (a.FixRanking.Count > 0)
            {
                // Ties on the watch's own outcome go to the move that does most for the other watches that are on.
                var ranked = ByOutcome(a.FixRanking, f => f[0])
                    .ThenByDescending(f => GainElsewhere(a, f.Select(o => o.Option.Section).ToList()));
                moves.AddRange(ranked.Take(AccessSuggestions.MaxShown).Select(f => FixSuggestion(a, f)));
            }
            else if (a.FewestMoves.Problems.Count == 2)
                return new AccessSuggestions(a.FewestMoves.Problems.Select(p => new Suggestion(SuggestionKind.OneOfTwoProblems,
                    p.Options.Select(o => o.Section).ToList(), ProblemLines(p), null, 0, false, 0, false, 0, [], p)).ToList(), 2);
        }
        if (moves.Count < AccessSuggestions.MaxShown)
        {
            var taken = moves.SelectMany(m => m.Sections).Select(s => s.Id).ToHashSet();
            moves.AddRange(Frees(a, taken).Take(AccessSuggestions.MaxShown - moves.Count));
        }
        return moves.Count == 0 ? AccessSuggestions.None : new AccessSuggestions(moves, 0);
    }

    /// <summary>
    /// What moving a section to a free time would do for another watch (Greg, 2026-11-27: each suggestion states its
    /// effect on the other watches it touches, axiom 3). A free time for the section clears every conflict it has in
    /// that watch too, so the effect is never bad.
    /// </summary>
    /// <param name="other">The other watch's analysis (made over the whole watch).</param>
    /// <param name="moved">The section moved.</param>
    /// <returns>The effect; null when it does nothing there, or the other watch doesn't cover it, is too large or has pins.</returns>
    public static MoveEffect? EffectOn(Analysis other, Section moved)
    {
        // An Incomplete watch can't gain a full slate from any move (Greg, 2026-12-01: it is broken until fixed).
        if (other.Health == AccessHealth.TooLarge || other.IsIncomplete || other.PinnedSectionIds.Count > 0
            || GroupOf(other.Groups, moved) < 0)
            return null;
        var free = other.Search.WithFree(moved);
        if (!other.HasSlate && other.PinBlocks.Count == 0 && other.CampusReason is null && free.Exists())
            return new MoveEffect(true, 0);
        var groupOf = GroupIndexById(other.Groups);
        int freed = other.StrandedSections.Count(x => x.Id != moved.Id && IsFreed(other, free, groupOf, x));
        return freed > 0 ? new MoveEffect(false, freed) : null;
    }

    /// <summary>A ranked fix as a suggestion: its outcome, its lines and (for one section) its move reason.</summary>
    private static Suggestion FixSuggestion(Analysis a, IReadOnlyList<FixOutcome> fix)
    {
        var first = fix[0];
        var sections = fix.Select(f => f.Option.Section).ToList();
        MoveReason? reason = null;
        List<SectionPair> lines;
        if (fix.Count == 2)
            lines = [new SectionPair(fix[0].Option.Section, fix[1].Option.Section)];
        else
        {
            var s = first.Option.Section;
            reason = a.Reasons.MoveReasonFor(s);
            // The hover names the reason's sections when there is one, so the lines go to the same sections.
            var partners = reason is not null ? reason.Against : first.Option.ConflictsWith;
            lines = partners.Where(t => SectionOverlap.Conflicts(s, t)).Select(t => new SectionPair(s, t)).ToList();
        }
        return new Suggestion(SuggestionKind.FullSlate, sections, lines, reason, a.SlateCount, a.SlateCountCapped,
            first.Slates, first.Capped, first.StrandedIds.Count, [], null);
    }

    /// <summary>The conflicts of a separate problem: each option with each section its move would clear, once per pair.</summary>
    private static List<SectionPair> ProblemLines(MoveProblem problem)
    {
        var lines = new List<SectionPair>();
        var seen = new HashSet<(string, string)>();
        foreach (var option in problem.Options)
            foreach (var t in option.ConflictsWith)
                if (seen.Add(Key(option.Section, t))) lines.Add(new SectionPair(option.Section, t));
        return lines;
    }

    /// <summary>
    /// The moves that free stranded sections, best first: every candidate a stranded section's narrative names (all
    /// of them when one has none), except the sections kept in place and those already suggested. Moves of stranded
    /// sections that free only themselves are returned only when no move frees another section (class remarks).
    /// </summary>
    private static IEnumerable<Suggestion> Frees(Analysis a, IReadOnlySet<string> taken)
    {
        var stranded = a.StrandedSections;
        if (stranded.Count == 0 || a.CountingSkipSets.Count == 0) return [];
        var reasons = a.Reasons;
        var groupOf = GroupIndexById(a.Groups);

        // The sections the stranded sections' proofs are built from (a section outside a proof can't break it).
        var named = new HashSet<string>();
        bool everything = false;
        foreach (var x in stranded)
        {
            var chain = reasons.ChainFor(x);
            if (chain.Count == 0) { everything = true; break; }
            foreach (var step in chain)
            {
                foreach (var s in step.Against) named.Add(s.Id);
                foreach (var s in step.RuledOut) named.Add(s.Id);
                foreach (int g in step.Groups)
                    foreach (var s in a.Groups[g].Candidates) named.Add(s.Id);
            }
        }

        var found = new List<(Suggestion S, int Order)>();
        var selfMoves = new List<(Suggestion S, int Order)>();
        int order = 0;
        foreach (var c in a.Groups.SelectMany(g => g.Candidates))
        {
            order++;
            if (taken.Contains(c.Id) || a.KeptInPlace.Contains(c.Id) || (!everything && !named.Contains(c.Id))) continue;
            var free = a.Search.WithFree(c);
            var freed = stranded.Where(x => IsFreed(a, free, groupOf, x)).ToList();
            var others = freed.Where(x => x.Id != c.Id).ToList();
            if (others.Count > 0) found.Add((Make(c, free, others), order));
            else if (freed.Count > 0) selfMoves.Add((Make(c, free, freed), order));
        }
        if (found.Count == 0) found = selfMoves;
        // Ties: the move that does most for the other watches that are on (Greg, 2026-12-02), then a move whose line
        // can be drawn and named before one that can't, then the section more freed sections'
        // narratives start from (GEOE-Y3: EOSC323 101, which the health line names, not one of CIVL311's six equal
        // discussions, which freed as many through a footprint and has no line), so the pick is never list order alone.
        return found
            .OrderByDescending(f => f.S.Freed.Count)
            .ThenByDescending(f => f.S.SlatesAfterCapped)
            .ThenByDescending(f => f.S.SlatesAfter)
            .ThenByDescending(f => GainElsewhere(a, f.S.Sections))
            .ThenByDescending(f => f.S.Lines.Count > 0)
            .ThenByDescending(f => RootOf(reasons, f.S.Sections[0], f.S.Freed))
            .ThenBy(f => f.Order)
            .Select(f => f.S);

        // A "frees" suggestion for moving c, freeing the given sections.
        Suggestion Make(Section c, SlateSearch free, List<Section> freed)
        {
            var after = a.HasSlate ? free.Count(a.Cap) : null;
            return new Suggestion(SuggestionKind.Frees, [c], FreesLines(reasons, c, freed), null,
                a.SlateCount, a.SlateCountCapped, after?.Count ?? 0, after?.Capped ?? false, 0, freed, null);
        }
    }

    /// <summary>How many of the freed sections' narratives start with a clash against the moved section alone.</summary>
    private static int RootOf(StrandedReasons reasons, Section c, IReadOnlyList<Section> freed) =>
        freed.Count(x => reasons.ChainFor(x).Any(step => step.After.Count == 0 && step.Kind == ReasonStepKind.Clash
            && step.Against.Count == 1 && step.Against[0].Id == c.Id));

    /// <summary>
    /// The lines of a "frees" move (Greg, 2026-11-27): the moved section's conflicts that appear in the freed sections'
    /// narratives, where it is the forced or remaining section of a clash, or a section a clash ruled out.
    /// </summary>
    private static List<SectionPair> FreesLines(StrandedReasons reasons, Section c, IReadOnlyList<Section> freed)
    {
        var lines = new List<SectionPair>();
        var seen = new HashSet<(string, string)>();
        foreach (var step in freed.SelectMany(reasons.ChainFor).Distinct().OrderBy(s => s.Index))
        {
            if (step.Kind != ReasonStepKind.Clash) continue;
            IEnumerable<Section> partners = step.Against.Any(s => s.Id == c.Id) ? step.RuledOut
                : step.RuledOut.Any(s => s.Id == c.Id) ? step.Against : [];
            foreach (var t in partners.Where(t => t.Id != c.Id && SectionOverlap.Conflicts(c, t)))
                if (seen.Add(Key(c, t))) lines.Add(new SectionPair(c, t));
        }
        return lines;
    }

    /// <summary>Whether a stranded section is in some slate that counts once a section is moved to a free time.</summary>
    /// <param name="a">The analysis whose counting slates judge it.</param>
    /// <param name="free">The analysis's search with the section moved.</param>
    /// <param name="groupOf">Group index by section id.</param>
    /// <param name="x">The stranded section.</param>
    private static bool IsFreed(Analysis a, SlateSearch free, IReadOnlyDictionary<string, int> groupOf, Section x)
    {
        if (!groupOf.TryGetValue(x.Id, out int gx)) return false;
        foreach (var set in a.CountingSkipSets)
            if (!set.Contains(gx) && free.ExistsWith(x, a.Search.Without(set))) return true;
        return false;
    }

    /// <summary>The index of the group holding a section among its candidates; -1 when none.</summary>
    private static int GroupOf(IReadOnlyList<ComponentGroup> groups, Section s)
    {
        for (int g = 0; g < groups.Count; g++)
            if (groups[g].Candidates.Any(c => c.Id == s.Id)) return g;
        return -1;
    }

    /// <summary>Group index by candidate section id.</summary>
    private static Dictionary<string, int> GroupIndexById(IReadOnlyList<ComponentGroup> groups)
    {
        var map = new Dictionary<string, int>();
        for (int g = 0; g < groups.Count; g++)
            foreach (var s in groups[g].Candidates) map.TryAdd(s.Id, g);
        return map;
    }

    /// <summary>An order-free key for a pair of sections.</summary>
    private static (string, string) Key(Section a, Section b) =>
        string.CompareOrdinal(a.Id, b.Id) < 0 ? (a.Id, b.Id) : (b.Id, a.Id);
}
