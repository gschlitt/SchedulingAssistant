using TermPoint.Models;
using TermPoint.Services.Access;
using Xunit;
using static TermPoint.Tests.AccessTestKit;

namespace TermPoint.Tests;

/// <summary>
/// <see cref="ConflictMarks"/> (Greg, 2026-11-27, "tiles show what is, lines show what you could do"): by default only
/// the lines of the watch's suggested moves are marked; Mark all conflicts adds every other conflict as Harmless or Plain.
/// </summary>
public sealed class AccessConflictMarksTests
{
    private static IReadOnlyList<ConflictMark> Marks(IReadOnlyList<Section> sections, bool markAll = false, bool multiCampus = false,
        IReadOnlySet<string>? kept = null) =>
        ConflictMarks.For(Simple(sections), Simple(sections).Sections, multiCampus, markAll, kept);

    private static ConflictMark Between(IReadOnlyList<ConflictMark> marks, string idA, string idB) =>
        marks.Single(m => (m.A.Id == idA && m.B.Id == idB) || (m.A.Id == idB && m.B.Id == idA));

    /// <summary>
    /// With the watch's "Show on grid" box off, no conflict is a suggestion line: nothing is marked, or with Mark all
    /// on the same pair is marked like any other conflict.
    /// </summary>
    [Fact]
    public void ShowMovesOff_DrawsNoSuggestionLines()
    {
        var sections = new[] { Sec("A", "1", Lecture, At(0, 9, 10)), Sec("B", "1", Lecture, At(0, 9, 10)) };
        var analysis = AccessAnalyzer.Analyze(Simple(sections), Simple(sections).Sections, false, null, null);
        Assert.Empty(ConflictMarks.For(analysis, markAll: false, showMoves: false));
        Assert.Equal(ConflictMarkKind.Plain, Assert.Single(ConflictMarks.For(analysis, markAll: true, showMoves: false)).Kind);
        Assert.Equal(ConflictMarkKind.Suggestion, Assert.Single(ConflictMarks.For(analysis, markAll: false, showMoves: true)).Kind);
    }

    /// <summary>With no full slate, the one conflict between two single-section courses is a suggestion line; either end can move.</summary>
    [Fact]
    public void Suggestion_WithNoSlate_TheOneConflictIsALine_EitherSectionCanMove()
    {
        var marks = Marks([Sec("A", "1", Lecture, At(0, 9, 10)), Sec("B", "1", Lecture, At(0, 9, 10))]);
        var mark = Assert.Single(marks);
        Assert.Equal(ConflictMarkKind.Suggestion, mark.Kind);
        Assert.Equal(SuggestionKind.FullSlate, mark.Suggestion!.Kind);
        Assert.Equal(["A 1", "B 1"], Ids(mark.Suggestion.Sections));
        Assert.Single(mark.Meetings);
    }

    /// <summary>Marks carry the suggestion of the analysis, the very object the panel lists.</summary>
    [Fact]
    public void Suggestion_MarkCarriesTheAnalysesSuggestion()
    {
        var sections = new[] { Sec("A", "1", Lecture, At(0, 9, 10)), Sec("B", "1", Lecture, At(0, 9, 10)) };
        var analysis = AnalyzeAll(Simple(sections));
        var marks = ConflictMarks.For(analysis, markAll: false);
        Assert.Same(analysis.Suggestions.Moves[0], Assert.Single(marks).Suggestion);
    }

    /// <summary>
    /// A stranded section is a fact drawn on its tile, not a line: x (B) is stranded behind a footprint, and no
    /// suggestion would free it by one move, so nothing is marked by default.
    /// </summary>
    [Fact]
    public void Stranded_AFootprintExplanationGetsNoLine_AndNoWhatIfMarksAreDrawn()
    {
        var sections = AccessAnalyzerTests.ThreeCourseChain();
        Assert.Equal("B x", Assert.Single(AnalyzeAll(Simple(sections)).StrandedSections).Id);
        Assert.Empty(Marks(sections));
    }

    /// <summary>
    /// A has one section that overlaps B 1 and B 2, so those are stranded; moving A 1 frees them, and its two
    /// conflicts are the lines of that "frees" suggestion.
    /// </summary>
    [Fact]
    public void Suggestion_FreesStrandedSections_LinesAreTheMovedSectionsConflictsInTheNarrative()
    {
        var marks = Marks([
            Sec("A", "1", Lecture, At(0, 9, 10)),
            Sec("B", "1", Lecture, At(0, 9, 10)), Sec("B", "2", Lecture, At(0, 9.5, 10.5)), Sec("B", "3", Lecture, At(1, 9, 10))]);
        Assert.Equal(2, marks.Count);
        Assert.All(marks, m =>
        {
            Assert.Equal(ConflictMarkKind.Suggestion, m.Kind);
            Assert.Equal(SuggestionKind.Frees, m.Suggestion!.Kind);
            Assert.Equal(["A 1"], Ids(m.Suggestion.Sections));
        });
        Assert.Equal(["B 1", "B 2"], marks.Select(m => m.B.Id == "A 1" ? m.A.Id : m.B.Id).Order().ToArray());
    }

    /// <summary>The kinds are Suggestion, Harmless and Plain only: Stranded and Move went with the what-if marks.</summary>
    [Fact]
    public void ConflictMarkKind_IsSuggestionHarmlessOrPlain()
    {
        Assert.Equal(["Harmless", "Plain", "Suggestion"], Enum.GetNames<ConflictMarkKind>().Order().ToArray());
    }

    /// <summary>
    /// The CIVL-Y3 shape: with no full slate the move that brings one is the only suggestion. C's only section cuts off
    /// D 1, but with no full slate nothing is stranded (Greg, 2026-12-02), so no "frees" move follows; Mark all
    /// conflicts adds the C 1 / D 1 conflict.
    /// </summary>
    [Fact]
    public void WithNoFullSlate_OnlyTheFullSlateMoveIsSuggested()
    {
        var sections = new[]
        {
            Sec("A", "1", Lecture, At(0, 9, 10)), Sec("B", "1", Lecture, At(0, 9, 10)),
            Sec("C", "1", Lecture, At(1, 9, 10)),
            Sec("D", "1", Lecture, At(1, 9, 10)), Sec("D", "2", Lecture, At(2, 9, 10)),
        };
        var mark = Assert.Single(Marks(sections));
        Assert.Equal(ConflictMarkKind.Suggestion, mark.Kind);
        Assert.Equal(SuggestionKind.FullSlate, Between([mark], "A 1", "B 1").Suggestion!.Kind);
        Assert.Equal(2, Marks(sections, markAll: true).Count);
    }

    /// <summary>Q22 shape: C conflicts with both A and B, which fit together, so moving C is the one suggestion and both conflicts are its lines.</summary>
    [Fact]
    public void Suggestion_ThreeCourseCase_OneSectionToMoveWithBothConflicts()
    {
        var marks = Marks([
            Sec("A", "1", Lecture, At(0, 9, 10)), Sec("B", "1", Lecture, At(1, 9, 10)),
            Sec("C", "1", Lecture, At([0, 1], 9, 10))]);
        Assert.Equal(2, marks.Count);
        Assert.All(marks, m => Assert.Equal(ConflictMarkKind.Suggestion, m.Kind));
        var suggestion = marks[0].Suggestion!;
        Assert.Same(suggestion, marks[1].Suggestion);
        Assert.Equal(["C 1"], Ids(suggestion.Sections));
        Assert.Equal(2, suggestion.Lines.Count);
    }

    /// <summary>
    /// A 1 / B 1 is the problem (the B 1 / C 1 conflict is one students get around with C 2), so the only conflict
    /// drawn is A 1 / B 1, whichever of the two suggestions it belongs to.
    /// </summary>
    [Fact]
    public void Suggestion_OnlyTheProblemConflictIsMarked_NotEveryConflictOfACourseThatCantFit()
    {
        var marks = Marks([
            Sec("A", "1", Lecture, At(0, 9, 10)),
            Sec("B", "1", Lecture, At([0, 1], 9, 10)),
            Sec("C", "1", Lecture, At(1, 9, 10)), Sec("C", "2", Lecture, At(2, 9, 10))]);
        var mark = Assert.Single(marks);
        Assert.Equal(["A 1", "B 1"], new[] { mark.A.Id, mark.B.Id }.Order().ToArray());
    }

    /// <summary>Three single sections at one time: two must move, in three different ways, so no suggestion and no default mark.</summary>
    [Fact]
    public void Tangled_NothingIsMarkedByDefault_AndMarkAllIsPlain()
    {
        var sections = new[]
        {
            Sec("A", "1", Lecture, At(0, 9, 10)), Sec("B", "1", Lecture, At(0, 9, 10)), Sec("C", "1", Lecture, At(0, 9, 10)),
        };
        Assert.Empty(Marks(sections));
        var all = Marks(sections, markAll: true);
        Assert.Equal(3, all.Count);
        Assert.All(all, m => { Assert.Equal(ConflictMarkKind.Plain, m.Kind); Assert.Null(m.Suggestion); });
    }

    /// <summary>A section kept in place is never suggested; with both ends kept there is no line.</summary>
    [Fact]
    public void KeptInPlace_IsNeverSuggestedToMove()
    {
        var sections = new[] { Sec("A", "1", Lecture, At(0, 9, 10)), Sec("B", "1", Lecture, At(0, 9, 10)) };
        var mark = Assert.Single(Marks(sections, kept: new HashSet<string> { "A 1" }));
        Assert.Equal(["B 1"], Ids(mark.Suggestion!.Sections));
        Assert.Empty(Marks(sections, kept: new HashSet<string> { "A 1", "B 1" }));
    }

    /// <summary>With a full slate and nothing stranded, a conflict is Harmless, and drawn only with Mark all conflicts.</summary>
    [Fact]
    public void Harmless_OnlyWhenMarkAllIsOn()
    {
        var sections = new[]
        {
            Sec("A", "1", Lecture, At(0, 9, 10)), Sec("A", "2", Lecture, At(1, 9, 10)),
            Sec("B", "1", Lecture, At(0, 9, 10)), Sec("B", "2", Lecture, At(2, 9, 10)),
        };
        Assert.Empty(Marks(sections));
        var mark = Assert.Single(Marks(sections, markAll: true));
        Assert.Equal(ConflictMarkKind.Harmless, mark.Kind);
        Assert.Null(mark.Suggestion);
        Assert.Equal(["A 1", "B 1"], new[] { mark.A.Id, mark.B.Id }.Order().ToArray());
    }

    /// <summary>With Mark all conflicts, a conflict involving a stranded section is Plain even in a watch with a full slate; the rest are Harmless.</summary>
    [Fact]
    public void MarkAll_AConflictWithAStrandedSectionIsPlain_TheOthersAreHarmless()
    {
        var sections = AccessAnalyzerTests.ThreeCourseChain();
        Assert.True(AnalyzeAll(Simple(sections)).HasSlate);
        var all = Marks(sections, markAll: true);
        Assert.NotEmpty(all);
        Assert.All(all, m =>
        {
            bool involvesStranded = m.A.Id == "B x" || m.B.Id == "B x";
            if (involvesStranded) Assert.Equal(ConflictMarkKind.Plain, m.Kind);
            else Assert.Equal(ConflictMarkKind.Harmless, m.Kind);
        });
        Assert.Contains(all, m => m.Kind == ConflictMarkKind.Plain);
    }

    /// <summary>No full slate and Mark all conflicts: the other conflicts are Plain (no "students can get around it"), never Harmless.</summary>
    [Fact]
    public void MarkAll_NoFullSlate_AddsPlainMarksBesideTheSuggestionOnes()
    {
        var sections = new[]
        {
            Sec("A", "1", Lecture, At(0, 9, 10)), Sec("A", "2", Lecture, At(1, 9, 10)),
            Sec("B", "1", Lecture, At(0, 9, 10)), Sec("B", "2", Lecture, At(2, 9, 10)),
            Sec("C", "1", Lecture, At(3, 9, 10)), Sec("C", "2", Lecture, At(3, 9, 10)),
            Sec("D", "1", Lecture, At(3, 9, 10)),   // conflicts with both C sections: C and D cannot both fit, so no slate at all
        };
        var lines = Marks(sections);
        var all = Marks(sections, markAll: true);
        Assert.True(all.Count > lines.Count);
        Assert.Contains(all, m => m.Kind == ConflictMarkKind.Plain);
        Assert.DoesNotContain(all, m => m.Kind == ConflictMarkKind.Harmless);
        Assert.All(lines, m => Assert.Equal(ConflictMarkKind.Suggestion, m.Kind));
    }

    /// <summary>The campus rule alone leaves no slate: no time conflict is a line (no suggestion), but Mark all draws it Plain.</summary>
    [Fact]
    public void CampusRuleAlone_NoTimeConflictIsMarked_UnlessMarkAll()
    {
        var sections = new[]
        {
            Sec("A", "1", Lecture, At(0, 9, 10), "abb"), Sec("B", "1", Lecture, At(1, 9, 10), "chil"),
            Sec("C", "1", Lecture, At(0, 9, 10), "abb"), Sec("C", "2", Lecture, At(2, 9, 10), "abb"),
        };
        var analysis = AnalyzeAll(Simple(sections));
        Assert.False(analysis.HasSlate);
        Assert.NotNull(analysis.CampusReason);
        Assert.Empty(Marks(sections));
        Assert.Equal(ConflictMarkKind.Plain, Assert.Single(Marks(sections, markAll: true)).Kind);
    }

    /// <summary>A mark carries the overlapping meeting pairs for drawing.</summary>
    [Fact]
    public void MarksCarryTheOverlappingMeetingPairs()
    {
        var marks = Marks([
            Sec("A", "1", Lecture, At(Mwf, 9, 10)),
            Sec("B", "1", Lecture, At(Mw, 9, 10)), Sec("B", "2", Lecture, At(1, 9, 10))], markAll: true);
        var mark = Assert.Single(marks);
        Assert.Equal(2, mark.Meetings.Count);
        Assert.All(mark.Meetings, p => Assert.Equal(p.A.Day, p.B.Day));
    }

    /// <summary>The watch overload uses the tag and the watch's Multi-campus box.</summary>
    [Fact]
    public void WatchOverload_UsesTheTagAndTheWatchesMultiCampusBox()
    {
        var sections = new List<Section>
        {
            Sec("A", "1", Lecture, At(0, 9, 10), tags: ["w"]),
            Sec("B", "1", Lecture, At(0, 9, 10), tags: ["w"]),
            Sec("C", "1", Lecture, At(0, 9, 10)),   // untagged: not part of the watch
        };
        var marks = ConflictMarks.For(Simple(sections), new AccessWatch("w", false), markAll: false);
        Assert.Equal(ConflictMarkKind.Suggestion, Assert.Single(marks).Kind);
    }

    /// <summary>The watch overload passes the kept-in-place ids on to the analysis.</summary>
    [Fact]
    public void WatchOverload_KeptInPlaceIsHonoured()
    {
        var sections = new List<Section>
        {
            Sec("A", "1", Lecture, At(0, 9, 10), tags: ["w"]),
            Sec("B", "1", Lecture, At(0, 9, 10), tags: ["w"]),
        };
        var marks = ConflictMarks.For(Simple(sections), new AccessWatch("w", false), false, new HashSet<string> { "A 1" });
        Assert.Equal(["B 1"], Ids(Assert.Single(marks).Suggestion!.Sections));
    }

    /// <summary>A watch with no sections has no marks.</summary>
    [Fact]
    public void NoGroups_NoMarks() => Assert.Empty(Marks([]));
}
