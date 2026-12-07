using TermPoint.Models;
using TermPoint.Services.Access;
using Xunit;
using static TermPoint.Tests.AccessTestKit;

namespace TermPoint.Tests;

/// <summary>
/// <see cref="MoveRanking"/> and what it rests on (Greg, 2026-11-27, "show me a move or two that would improve access
/// greatly"): <see cref="SlateSearch.WithFree"/>, the ranking of one-move fixes, the merged pair, the roles judged
/// against the top fix (axiom 4), the "frees" suggestions, the two-separate-problems case and the effect on other watches.
/// </summary>
public sealed class AccessMoveRankingTests
{
    private static Analysis Run(IReadOnlyList<Section> sections, IReadOnlySet<string>? kept = null,
        IReadOnlySet<string>? pins = null, int cap = AccessAnalyzer.DefaultCap) =>
        AnalyzeAll(Simple(sections), pins: pins, keptInPlace: kept, cap: cap);

    private static int GroupOf(Analysis a, string sectionId) =>
        a.Groups.ToList().FindIndex(g => g.Candidates.Any(c => c.Id == sectionId));

    /// <summary>
    /// A 1 (Monday) and B 1 (Monday and Tuesday) are single sections that clash; C 1 (Tuesday) clashes with B 1 only.
    /// Moving B 1 gives 2 slates and strands nothing; moving A 1 gives 1 slate and strands C 1.
    /// </summary>
    private static List<Section> TwoFixes() =>
    [
        Sec("A", "1", Lecture, At(0, 9, 10)),
        Sec("B", "1", Lecture, At([0, 1], 9, 10)),
        Sec("C", "1", Lecture, At(1, 9, 10)), Sec("C", "2", Lecture, At(2, 9, 10)),
    ];

    /// <summary>
    /// X 1 and Y 1 clash (Monday). X 1 also clashes with Z 1 (Tuesday), Y 1 with W 1 (Wednesday). Moving X 1 gives
    /// 2 x 2 = 4 slates and strands W 1; moving Y 1 gives 1 x 3 = 3 slates and strands Z 1: equal stranded, slates decide.
    /// </summary>
    private static List<Section> EqualStrandedDifferentSlates() =>
    [
        Sec("X", "1", Lecture, At([0, 1], 9, 10)),
        Sec("Y", "1", Lecture, At([0, 2], 9, 10)),
        Sec("Z", "1", Lecture, At(1, 9, 10)), Sec("Z", "2", Lecture, At(3, 9, 10)),
        Sec("W", "1", Lecture, At(2, 9, 10)), Sec("W", "2", Lecture, At(4, 9, 10)), Sec("W", "3", Lecture, At(4, 11, 12)),
    ];

    /// <summary>A 1 (Monday 9) is A's only section and strands B 1 and B 2; B 3 (Tuesday) keeps one full slate.</summary>
    private static List<Section> FullSlateWithStranded() =>
    [
        Sec("A", "1", Lecture, At(0, 9, 10)),
        Sec("B", "1", Lecture, At(0, 9, 10)), Sec("B", "2", Lecture, At(0, 9.5, 10.5)), Sec("B", "3", Lecture, At(1, 9, 10)),
    ];

    // ── SlateSearch.WithFree ─────────────────────────────────────────────────────────────────────

    /// <summary>A conflicting pair has no slate; with one end moved to a free time they fit, and the original search is untouched.</summary>
    [Fact]
    public void WithFree_AConflictingPairBecomesCompatible_TheOriginalSearchIsUnchanged()
    {
        var a = Run([Sec("A", "1", Lecture, At(0, 9, 10)), Sec("B", "1", Lecture, At(0, 9, 10))]);
        var a1 = a.Groups[0].Candidates[0];
        var search = new SlateSearch(a.Groups, true);
        Assert.False(search.Exists());
        Assert.Equal(1, search.WithFree(a1).Count(100).Count);
        Assert.False(search.Exists());
    }

    /// <summary>Moving a section out of the way sets its time conflicts aside, never its campus: the one-campus rule still applies.</summary>
    [Fact]
    public void WithFree_TheCampusRuleStillApplies()
    {
        var a = Run([Sec("A", "1", Lecture, At(0, 9, 10), "abb"), Sec("B", "1", Lecture, At(0, 9, 10), "chil")]);
        var a1 = a.Groups[0].Candidates[0];
        Assert.False(new SlateSearch(a.Groups, true).WithFree(a1).Exists());
        Assert.True(new SlateSearch(a.Groups, false).WithFree(a1).Exists());
    }

    /// <summary>A section that is not a candidate leaves the search as it was.</summary>
    [Fact]
    public void WithFree_ASectionThatIsNotACandidateChangesNothing()
    {
        var a = Run([Sec("A", "1", Lecture, At(0, 9, 10)), Sec("B", "1", Lecture, At(0, 9, 10))]);
        var stranger = Sec("Q", "9", Lecture, At(0, 9, 10));
        Assert.False(new SlateSearch(a.Groups, true).WithFree(stranger).Exists());
    }

    /// <summary>ExistsWith over some groups: the section's group must take part, and the moved section's conflicts are set aside.</summary>
    [Fact]
    public void ExistsWith_GroupIndexes_NeedsTheSectionsGroupToTakePart()
    {
        var a = Run([Sec("A", "1", Lecture, At(0, 9, 10)), Sec("B", "1", Lecture, At(0, 9, 10))]);
        var (a1, b1) = (a.Groups[0].Candidates[0], a.Groups[1].Candidates[0]);
        var search = new SlateSearch(a.Groups, true);
        Assert.False(search.ExistsWith(b1, [0, 1]));
        Assert.True(search.WithFree(a1).ExistsWith(b1, [0, 1]));
        Assert.True(search.ExistsWith(b1, [1]));
        Assert.False(search.ExistsWith(b1, [0]));
    }

    // ── Ranking of one-move fixes ────────────────────────────────────────────────────────────────

    /// <summary>The fix that strands fewest sections afterwards comes first, whatever the group order.</summary>
    [Fact]
    public void Ranking_FewestStrandedAfterComesFirst()
    {
        var a = Run(TwoFixes());
        Assert.False(a.HasSlate);
        var moves = a.Suggestions.Moves;
        Assert.Equal(2, moves.Count);
        Assert.All(moves, m => Assert.Equal(SuggestionKind.FullSlate, m.Kind));
        Assert.Equal(["B 1"], Ids(moves[0].Sections));
        Assert.Equal((2, 0), (moves[0].SlatesAfter, moves[0].StrandedAfter));
        Assert.Equal(["A 1"], Ids(moves[1].Sections));
        Assert.Equal((1, 1), (moves[1].SlatesAfter, moves[1].StrandedAfter));
        Assert.Equal(0, moves[0].SlatesBefore);
    }

    /// <summary>With equal sections stranded, the fix that leaves more slates comes first.</summary>
    [Fact]
    public void Ranking_EqualStranded_MostSlatesComesFirst()
    {
        var moves = Run(EqualStrandedDifferentSlates()).Suggestions.Moves;
        Assert.Equal(2, moves.Count);
        Assert.Equal(["X 1"], Ids(moves[0].Sections));
        Assert.Equal((4, 1), (moves[0].SlatesAfter, moves[0].StrandedAfter));
        Assert.Equal(["Y 1"], Ids(moves[1].Sections));
        Assert.Equal((3, 1), (moves[1].SlatesAfter, moves[1].StrandedAfter));
    }

    /// <summary>Either end of one conflict with an identical outcome is one suggestion naming both, with the one line between them.</summary>
    [Fact]
    public void MergedPair_EitherEndWithTheSameOutcome_IsOneSuggestionWithOneLine()
    {
        var a = Run([Sec("A", "1", Lecture, At(0, 9, 10)), Sec("B", "1", Lecture, At(0, 9, 10))]);
        var s = Assert.Single(a.Suggestions.Moves);
        Assert.Equal(SuggestionKind.FullSlate, s.Kind);
        Assert.Equal(["A 1", "B 1"], Ids(s.Sections));
        var line = Assert.Single(s.Lines);
        Assert.Equal(["A 1", "B 1"], new[] { line.A.Id, line.B.Id }.Order().ToArray());
        Assert.Null(s.Reason);
        Assert.Equal(0, a.Suggestions.ProblemCount);
    }

    /// <summary>Ends of one conflict with different outcomes are two suggestions, each with its own section.</summary>
    [Fact]
    public void MergedPair_DifferentOutcomes_AreTwoSuggestions()
    {
        var moves = Run(TwoFixes()).Suggestions.Moves;
        Assert.Equal(2, moves.Count);
        Assert.All(moves, m => Assert.Single(m.Sections));
        Assert.NotEqual(moves[0].Sections[0].Id, moves[1].Sections[0].Id);
    }

    /// <summary>Lines of a single-section suggestion go to the sections its move reason names; its reason says why it can't stay.</summary>
    [Fact]
    public void SingleSectionSuggestion_LinesGoToTheReasonsSections()
    {
        var top = Run(TwoFixes()).Suggestions.Moves[0];
        Assert.Equal(["A 1"], Ids(top.Reason!.Against));
        var line = Assert.Single(top.Lines);
        Assert.Equal(["A 1", "B 1"], new[] { line.A.Id, line.B.Id }.Order().ToArray());
    }

    // ── With no full slate nothing is stranded (Greg, 2026-12-02) ─────────────────────────────────

    /// <summary>
    /// The BMEG-Y2 shape: two fixes in different groups, the lower one would strand C 1. With no full slate nothing is
    /// stranded now; each fix states what it would leave stranded.
    /// </summary>
    [Fact]
    public void NoFullSlate_NothingStranded_EachFixStatesItsOwnOutcome()
    {
        var a = Run(TwoFixes());
        Assert.Equal(["B 1"], Ids(a.Suggestions.Top!.Sections));
        Assert.Empty(a.CountingSkipSets);
        Assert.Empty(a.StrandedSections);
        Assert.Equal(SectionRole.None, a.Roles["C 1"]);
    }

    /// <summary>A top fix that strands a section says so, and moving it for real strands exactly that section.</summary>
    [Fact]
    public void NoFullSlate_TheTopFixStatesWhatItStrands()
    {
        var a = Run(EqualStrandedDifferentSlates());
        Assert.Equal(["X 1"], Ids(a.Suggestions.Top!.Sections));
        Assert.Empty(a.StrandedSections);
        Assert.Equal(1, a.Suggestions.Top!.StrandedAfter);
        // moving X 1 for real (out of the way) leaves exactly W 1 unused
        var moved = EqualStrandedDifferentSlates();
        moved[0] = Sec("X", "1", Lecture, At(4, 20, 21));
        var after = Run(moved);
        Assert.True(after.HasSlate);
        Assert.Equal(["W 1"], Ids(after.StrandedSections));
    }

    // ── Frees suggestions ────────────────────────────────────────────────────────────────────────

    /// <summary>With a full slate, moving the forced section frees the sections it strands; the moved section is never counted.</summary>
    [Fact]
    public void Frees_AForcedSectionThatStrandsOthers_MovingItFreesThem()
    {
        var a = Run(FullSlateWithStranded());
        Assert.True(a.HasSlate);
        var s = Assert.Single(a.Suggestions.Moves);
        Assert.Equal(SuggestionKind.Frees, s.Kind);
        Assert.Equal(["A 1"], Ids(s.Sections));
        Assert.Equal(["B 1", "B 2"], Ids(s.Freed));
        Assert.DoesNotContain("A 1", Ids(s.Freed));
        Assert.Equal((1, 3), (s.SlatesBefore, s.SlatesAfter));
        Assert.False(s.SlatesBeforeCapped || s.SlatesAfterCapped);
        Assert.Equal(["A 1-B 1", "A 1-B 2"], s.Lines.Select(l => $"{l.A.Id}-{l.B.Id}").Order().ToArray());
    }

    /// <summary>A chain of strandings (forced A 1 rules out B b1, which leaves B b2 and rules out C c1) is freed by moving its root.</summary>
    [Fact]
    public void Frees_AChain_IsFreedByMovingItsRoot()
    {
        var a = Run([
            Sec("A", "1", Lecture, At(0, 9, 10)),
            Sec("B", "b1", Lecture, At(0, 9, 10)), Sec("B", "b2", Lecture, At(1, 9, 10)),
            Sec("C", "c1", Lecture, At(1, 9, 10)), Sec("C", "c2", Lecture, At(2, 9, 10)),
        ]);
        var s = Assert.Single(a.Suggestions.Moves, m => m.Sections[0].Id == "A 1");
        Assert.Equal(SuggestionKind.Frees, s.Kind);
        Assert.Equal(["B b1", "C c1"], Ids(s.Freed).Order().ToArray());
    }

    /// <summary>
    /// GEOL-Y3's GEOL338 L08 (Greg, 2026-12-05): C 1 clashes with two single lectures, A 1 (Monday) and B 1 (Tuesday),
    /// so moving either lecture frees nothing; moving C 1 itself is the only fix and is suggested, freeing itself.
    /// </summary>
    [Fact]
    public void Frees_BlockedFromTwoSides_SuggestsMovingTheStrandedSectionItself()
    {
        var a = Run([
            Sec("A", "1", Lecture, At(0, 9, 10)),
            Sec("B", "1", Lecture, At(1, 9, 10)),
            Sec("C", "1", Lecture, At([0, 1], 9, 10)), Sec("C", "2", Lecture, At(2, 9, 10)),
        ]);
        Assert.Equal(["C 1"], Ids(a.StrandedSections));
        var s = Assert.Single(a.Suggestions.Moves);
        Assert.Equal(SuggestionKind.Frees, s.Kind);
        Assert.Equal(["C 1"], Ids(s.Sections));
        Assert.Equal(["C 1"], Ids(s.Freed));
        Assert.Equal((1, 2), (s.SlatesBefore, s.SlatesAfter));
    }

    /// <summary>A stranded section's own move is not suggested while another move frees a stranded section.</summary>
    [Fact]
    public void Frees_SelfMovesStayUnsaid_WhileAnotherMoveFrees()
    {
        var a = Run(FullSlateWithStranded());
        Assert.Equal(["A 1"], a.Suggestions.Moves.Select(m => Assert.Single(m.Sections).Id).ToArray());
    }

    /// <summary>Pruning by the narrative's sections never drops a real freeing move among unrelated courses.</summary>
    [Fact]
    public void Frees_PruningKeepsTheRealFreeingMove_AmongUnrelatedCourses()
    {
        var sections = FullSlateWithStranded().Concat([
            Sec("E", "1", Lecture, At(2, 9, 10)), Sec("E", "2", Lecture, At(3, 9, 10)),
            Sec("F", "1", Lecture, At(4, 9, 10)),
        ]).ToList();
        var a = Run(sections);
        var s = Assert.Single(a.Suggestions.Moves);
        Assert.Equal(["A 1"], Ids(s.Sections));
        Assert.Equal(["B 1", "B 2"], Ids(s.Freed));
    }

    /// <summary>
    /// A section kept in place is never suggested; with nothing else freeing, only the stranded sections' own moves
    /// are left (the self-move fallback).
    /// </summary>
    [Fact]
    public void KeptInPlace_IsNeverSuggested()
    {
        var a = Run(FullSlateWithStranded(), kept: new HashSet<string> { "A 1" });
        Assert.Equal(["B 1", "B 2"], a.Suggestions.Moves.Select(m => Assert.Single(m.Sections).Id).ToArray());
        Assert.All(a.Suggestions.Moves, m => Assert.Equal(Ids(m.Sections), Ids(m.Freed)));
        var noSlate = Run(TwoFixes(), kept: new HashSet<string> { "B 1" });
        Assert.Equal(["A 1"], Ids(Assert.Single(noSlate.Suggestions.Moves).Sections));
    }

    /// <summary>At most <see cref="AccessSuggestions.MaxShown"/> suggestions are kept, best first, ties in group order.</summary>
    [Fact]
    public void AtMostTwoSuggestions_TiesKeepGroupOrder()
    {
        var sections = new List<Section>();
        foreach (var (p, q, day) in new[] { ("A", "B", 0), ("C", "D", 1), ("E", "F", 2) })
        {
            sections.Add(Sec(p, "1", Lecture, At(day, 9, 10)));
            sections.Add(Sec(q, "1", Lecture, At(day, 9, 10)));
            sections.Add(Sec(q, "2", Lecture, At(day, 14, 15)));
        }
        var moves = Run(sections).Suggestions.Moves;
        Assert.Equal(AccessSuggestions.MaxShown, moves.Count);
        Assert.All(moves, m => Assert.Equal(SuggestionKind.Frees, m.Kind));
        Assert.Equal(["A 1"], Ids(moves[0].Sections));
        Assert.Equal(["C 1"], Ids(moves[1].Sections));
    }

    /// <summary>With no full slate only full-slate fixes are suggested: "frees" needs a full slate (Greg, 2026-12-02).</summary>
    [Fact]
    public void NoFullSlate_OnlyFullSlateFixes()
    {
        var a = Run([
            Sec("A", "1", Lecture, At(0, 9, 10)), Sec("B", "1", Lecture, At(0, 9, 10)),
            Sec("C", "1", Lecture, At(1, 9, 10)),
            Sec("D", "1", Lecture, At(1, 9, 10)), Sec("D", "2", Lecture, At(2, 9, 10)),
        ]);
        var moves = a.Suggestions.Moves;
        Assert.All(moves, m => Assert.Equal(SuggestionKind.FullSlate, m.Kind));
        Assert.DoesNotContain(moves, m => m.Sections.Any(s => s.Id == "C 1"));
    }

    // ── Two separate problems, pins, size ────────────────────────────────────────────────────────

    /// <summary>Two conflicts that need a move each: one suggestion per problem, each offering either end, and ProblemCount 2.</summary>
    [Fact]
    public void TwoSeparateProblems_OneSuggestionPerProblem()
    {
        var a = Run([
            Sec("A", "1", Lecture, At(0, 9, 10)), Sec("B", "1", Lecture, At(0, 9, 10)),
            Sec("C", "1", Lecture, At(1, 9, 10)), Sec("D", "1", Lecture, At(1, 9, 10)),
        ]);
        var s = a.Suggestions;
        Assert.Equal(2, s.ProblemCount);
        Assert.Equal(2, s.Moves.Count);
        Assert.All(s.Moves, m => { Assert.Equal(SuggestionKind.OneOfTwoProblems, m.Kind); Assert.NotNull(m.Problem); Assert.Single(m.Lines); });
        Assert.Equal(["A 1", "B 1"], Ids(s.Moves[0].Sections));
        Assert.Equal(["C 1", "D 1"], Ids(s.Moves[1].Sections));
    }

    /// <summary>Three single sections at one time need two moves that don't split: nothing is suggested.</summary>
    [Fact]
    public void Tangled_HasNoFullSlateSuggestion()
    {
        var a = Run([
            Sec("A", "1", Lecture, At(0, 9, 10)), Sec("B", "1", Lecture, At(0, 9, 10)), Sec("C", "1", Lecture, At(0, 9, 10)),
        ]);
        Assert.Empty(a.Suggestions.Moves);
        Assert.Equal(0, a.Suggestions.ProblemCount);
    }

    /// <summary>With pins set there are no suggestions (the narrative and the fixes are for the unpinned watch).</summary>
    [Fact]
    public void Pins_MeanNoSuggestions()
    {
        var a = Run(TwoFixes(), pins: new HashSet<string> { "A 1" });
        Assert.Empty(a.Suggestions.Moves);
        var b = Run(FullSlateWithStranded(), pins: new HashSet<string> { "A 1" });
        Assert.Empty(b.Suggestions.Moves);
    }

    /// <summary>A watch that is too large has nothing to suggest.</summary>
    [Fact]
    public void TooLarge_MeansNoSuggestions()
    {
        var sections = Enumerable.Range(0, AccessAnalyzer.MaxCourses + 1)
            .Select(i => Sec("C" + i.ToString("D2"), "1", Lecture, At(i % 5, 9, 10))).ToList();
        Assert.Empty(Run(sections).Suggestions.Moves);
    }

    /// <summary>A watch with a full slate and nothing stranded has nothing to suggest.</summary>
    [Fact]
    public void AHealthyWatch_HasNoSuggestions()
    {
        var a = Run([
            Sec("A", "1", Lecture, At(0, 9, 10)), Sec("A", "2", Lecture, At(1, 9, 10)),
            Sec("B", "1", Lecture, At(0, 9, 10)), Sec("B", "2", Lecture, At(2, 9, 10)),
        ]);
        Assert.Empty(a.Suggestions.Moves);
        Assert.Null(a.Suggestions.Top);
    }

    // ── EffectOn: what a move does for another watch ─────────────────────────────────────────────

    /// <summary>For a watch with no full slate, moving the section that clashes brings one.</summary>
    [Fact]
    public void EffectOn_GivesAFullSlate()
    {
        var other = Run([Sec("A", "1", Lecture, At(0, 9, 10)), Sec("B", "1", Lecture, At(0, 9, 10))]);
        var effect = MoveRanking.EffectOn(other, other.Groups[0].Candidates[0]);
        Assert.Equal(new MoveEffect(true, 0), effect);
    }

    /// <summary>For a watch with a full slate, moving the forced section frees the sections it strands (not itself).</summary>
    [Fact]
    public void EffectOn_FreesStrandedSections()
    {
        var other = Run(FullSlateWithStranded());
        var a1 = other.Groups.SelectMany(g => g.Candidates).Single(s => s.Id == "A 1");
        Assert.Equal(new MoveEffect(false, 2), MoveRanking.EffectOn(other, a1));
    }

    /// <summary>No effect when the watch doesn't cover the section, when it would change nothing, or when the watch is too large or pinned.</summary>
    [Fact]
    public void EffectOn_IsNullWhenNotCoveredOrNothingChanges()
    {
        var other = Run(FullSlateWithStranded());
        Assert.Null(MoveRanking.EffectOn(other, Sec("Q", "1", Lecture, At(0, 9, 10))));
        var b3 = other.Groups.SelectMany(g => g.Candidates).Single(s => s.Id == "B 3");
        Assert.Null(MoveRanking.EffectOn(other, b3));
        var pinned = Run(FullSlateWithStranded(), pins: new HashSet<string> { "B 3" });
        Assert.Null(MoveRanking.EffectOn(pinned, b3));
        var large = Run(Enumerable.Range(0, AccessAnalyzer.MaxCourses + 1)
            .Select(i => Sec("C" + i.ToString("D2"), "1", Lecture, At(i % 5, 9, 10))).ToList());
        Assert.Null(MoveRanking.EffectOn(large, Sec("C00", "1", Lecture, At(0, 9, 10))));
    }

    // ── Ties broken by the gain to the other watches that are on (Greg, 2026-12-02) ──────────────

    /// <summary>
    /// X 1 (Monday, Tuesday) and Y 1 (Monday, Wednesday) clash. Moving X 1 leaves 2 slates and strands W 1; moving Y 1
    /// leaves 2 and strands Z 1: the same outcome for the watch itself, so only list order separates them.
    /// </summary>
    private static List<Section> TiedFixes() =>
    [
        Sec("X", "1", Lecture, At([0, 1], 9, 10)),
        Sec("Y", "1", Lecture, At([0, 2], 9, 10)),
        Sec("Z", "1", Lecture, At(1, 9, 10)), Sec("Z", "2", Lecture, At(3, 9, 10)),
        Sec("W", "1", Lecture, At(2, 9, 10)), Sec("W", "2", Lecture, At(4, 9, 10)),
    ];

    /// <summary>Alone, tied fixes keep list order; another watch that Y 1's move would give a full slate puts Y 1 first.</summary>
    [Fact]
    public void Ranking_TiedFixes_GoToTheMoveThatGivesAnotherWatchAFullSlate()
    {
        var alone = Run(TiedFixes());
        Assert.Equal([["X 1"], ["Y 1"]], alone.Suggestions.Moves.Select(m => Ids(m.Sections)).ToArray());

        var withOther = Run(TiedFixes());
        var other = Run([Sec("Y", "1", Lecture, At([0, 2], 9, 10)), Sec("Q", "1", Lecture, At(2, 9, 10))]);
        withOther.SetOtherWatches([withOther, other]);
        Assert.Equal([["Y 1"], ["X 1"]], withOther.Suggestions.Moves.Select(m => Ids(m.Sections)).ToArray());
    }

    /// <summary>The gain only breaks ties: a fix that is better for its own watch stays first whatever it does elsewhere.</summary>
    [Fact]
    public void Ranking_TheGainDoesNotOutrankTheWatchesOwnOutcome()
    {
        var a = Run(TwoFixes());
        var other = Run([Sec("A", "1", Lecture, At(0, 9, 10)), Sec("Q", "1", Lecture, At(0, 9, 10))]);
        Assert.Equal(new MoveEffect(true, 0), MoveRanking.EffectOn(other, other.Groups.SelectMany(g => g.Candidates).Single(s => s.Id == "A 1")));
        a.SetOtherWatches([other]);
        Assert.Equal(["B 1"], Ids(a.Suggestions.Moves[0].Sections));
    }

    /// <summary>Giving another watch a full slate counts for more than freeing sections in several.</summary>
    [Fact]
    public void Ranking_TiedFixes_AFullSlateElsewhereBeatsFreedSections()
    {
        var a = Run(TiedFixes());
        // X 1's move frees two stranded sections of another watch; Y 1's gives a different watch a full slate.
        var freesTwo = Run(FullSlateWithStranded().Select(s => s.Id == "A 1" ? Sec("X", "1", Lecture, At(0, 9, 10)) : s).ToList());
        var gives = Run([Sec("Y", "1", Lecture, At([0, 2], 9, 10)), Sec("Q", "1", Lecture, At(2, 9, 10))]);
        a.SetOtherWatches([freesTwo, gives]);
        Assert.Equal(["Y 1"], Ids(a.Suggestions.Moves[0].Sections));
    }

    /// <summary>Freeing suggestions tie-break the same way: A 1 and C 1 each free one section; another watch C 1 would free more in goes first.</summary>
    [Fact]
    public void Frees_TiedMoves_GoToTheMoveThatHelpsAnotherWatchMore()
    {
        List<Section> Watch() =>
        [
            Sec("A", "1", Lecture, At(0, 9, 10)),
            Sec("B", "1", Lecture, At(0, 9, 10)), Sec("B", "2", Lecture, At(1, 9, 10)),
            Sec("C", "1", Lecture, At(2, 9, 10)),
            Sec("D", "1", Lecture, At(2, 9, 10)), Sec("D", "2", Lecture, At(3, 9, 10)),
        ];
        var alone = Run(Watch());
        Assert.Equal([["A 1"], ["C 1"]], alone.Suggestions.Moves.Select(m => Ids(m.Sections)).ToArray());

        var other = Run([
            Sec("C", "1", Lecture, At(2, 9, 10)),
            Sec("E", "1", Lecture, At(2, 9, 10)), Sec("E", "2", Lecture, At(4, 9, 10)),
        ]);
        var withOther = Run(Watch());
        withOther.SetOtherWatches([other]);
        Assert.Equal([["C 1"], ["A 1"]], withOther.Suggestions.Moves.Select(m => Ids(m.Sections)).ToArray());
    }

    /// <summary>An analysis never counts itself among the other watches.</summary>
    [Fact]
    public void SetOtherWatches_LeavesItselfOut()
    {
        var a = Run(TiedFixes());
        var b = Run(TiedFixes());
        a.SetOtherWatches([a, b]);
        Assert.Same(b, Assert.Single(a.OtherWatches));
    }

    // ── StrandedReasons ──────────────────────────────────────────────────────────────────────────

    /// <summary>The main root is the forced section most of the stranded sections' narratives start from.</summary>
    [Fact]
    public void MainRoot_IsTheForcedSectionMostChainsStartFrom()
    {
        var a = Run(FullSlateWithStranded());
        var (root, count) = a.Reasons.MainRoot(a.StrandedSections)!.Value;
        Assert.Equal("A 1", root.Id);
        Assert.Equal(2, count);

        var chain = Run([
            Sec("A", "1", Lecture, At(0, 9, 10)),
            Sec("B", "b1", Lecture, At(0, 9, 10)), Sec("B", "b2", Lecture, At(1, 9, 10)),
            Sec("C", "c1", Lecture, At(1, 9, 10)), Sec("C", "c2", Lecture, At(2, 9, 10)),
        ]);
        var (chainRoot, chainCount) = chain.Reasons.MainRoot(chain.StrandedSections)!.Value;
        Assert.Equal(("A 1", 2), (chainRoot.Id, chainCount));
    }

    /// <summary>No root when nothing is stranded, or when the narrative starts from a footprint rather than one forced section.</summary>
    [Fact]
    public void MainRoot_IsNullWithNoChainFromOneSection()
    {
        var healthy = Run([Sec("A", "1", Lecture, At(0, 9, 10)), Sec("A", "2", Lecture, At(1, 9, 10)), Sec("B", "1", Lecture, At(2, 9, 10))]);
        Assert.Null(healthy.Reasons.MainRoot(healthy.StrandedSections));
        var footprint = Run(AccessAnalyzerTests.ThreeCourseChain());
        Assert.Null(footprint.Reasons.MainRoot(footprint.StrandedSections));
    }

    /// <summary>
    /// A lower-ranked fix in another group still gets a move reason: the group whose whole domain conflicts with it is
    /// named, even though the counting slates (the top fix's) fill its group.
    /// </summary>
    [Fact]
    public void MoveReasonFor_ALowerRankedFixInAnotherGroup_HasAReason()
    {
        var a = Run(TwoFixes());
        var a1 = a.Groups.SelectMany(g => g.Candidates).Single(s => s.Id == "A 1");
        var reason = a.Reasons.MoveReasonFor(a1);
        Assert.NotNull(reason);
        Assert.Equal(["B 1"], Ids(reason.Against));
        Assert.Equal(GroupOf(a, "B 1"), reason.Group);
        Assert.Equal(reason.Against.Select(s => s.Id), a.Suggestions.Moves[1].Reason!.Against.Select(s => s.Id));
    }

    /// <summary>The top fix's own reason is judged against the slates that leave out its group.</summary>
    [Fact]
    public void MoveReasonFor_TheTopFix_NamesTheSectionItClashesWith()
    {
        var a = Run(TwoFixes());
        var b1 = a.Groups.SelectMany(g => g.Candidates).Single(s => s.Id == "B 1");
        Assert.Equal(["A 1"], Ids(a.Reasons.MoveReasonFor(b1)!.Against));
    }

    /// <summary>The move reason is null for a section that is no candidate of the analysis.</summary>
    [Fact]
    public void MoveReasonFor_ASectionOutsideTheGroups_IsNull()
    {
        var a = Run(TwoFixes());
        Assert.Null(a.Reasons.MoveReasonFor(Sec("Q", "1", Lecture, At(0, 9, 10))));
    }
}
