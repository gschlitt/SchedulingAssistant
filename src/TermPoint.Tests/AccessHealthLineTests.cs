using TermPoint.Models;
using TermPoint.Services.Access;
using TermPoint.ViewModels.Access;
using Xunit;
using static TermPoint.Tests.AccessTestKit;

namespace TermPoint.Tests;

/// <summary>
/// <see cref="AccessText.HealthLine"/>: the Access tab's one-line health of a watch, a port of the r9 mock's
/// <c>healthSegs</c> without seats, cautions, pins or subsets. Real analyses where the scenario matters, hand-built
/// analyses where only a phrase is under test.
/// </summary>
public sealed class AccessHealthLineTests
{
    private static string Campus(string? id) => id switch { "ch" => "Chilliwack", "ab" => "Abbotsford", _ => "another campus" };

    private static string Line(IReadOnlyList<Section> sections, params Course[] courses) =>
        AccessText.HealthLine(Simple(sections, courses), AnalyzeAll(Simple(sections, courses)), Campus);

    private static string Line(AccessInputs inputs, Analysis a) => AccessText.HealthLine(inputs, a, Campus);

    private static AccessInputs Four() => Simple(
        [Sec("A", "1", Lecture), Sec("B", "1", Lecture), Sec("C", "1", Lecture), Sec("D", "1", Lecture)]);

    [Fact]
    public void Slates_AreCounted()
    {
        var sections = new[]
        {
            Sec("A", "1", Lecture, At(0, 9, 10)), Sec("A", "2", Lecture, At(1, 9, 10)),
            Sec("B", "1", Lecture, At(2, 9, 10)),
        };
        Assert.Equal("2 full slates", Line(sections));
    }

    [Fact]
    public void SlateCountAtTheCap_SaysMoreThan()
    {
        var inputs = Four();
        var group = new ComponentGroup("A", null, [Sec("A", "1", Lecture), Sec("A", "2", Lecture)], new HashSet<string>());
        var a = new Analysis { Health = AccessHealth.Ok, Groups = [group, group], SlateCount = 10000, SlateCountCapped = true, OneCampusRule = true };
        Assert.Equal("More than 10,000 full slates", Line(inputs, a));
    }

    [Fact]
    public void DependsOnStrandedAndConflicts_AreNamed()
    {
        var sections = new[]
        {
            Sec("A", "1", Lecture, At(0, 9, 10)), Sec("A", "2", Lecture, At(1, 9, 10)),
            Sec("B", "1", Lecture, At(0, 9, 10)),
        };
        Assert.Equal("1 full slate · 1 section stranded · depends on A 2 · 1 conflict", Line(sections));
    }

    [Fact]
    public void DependsOn_ListsTwoAndCountsTheRest()
    {
        var inputs = Four();
        var group = new ComponentGroup("A", null, [Sec("A", "1", Lecture), Sec("A", "2", Lecture)], new HashSet<string>());
        var a = new Analysis
        {
            Health = AccessHealth.Fragile, Groups = [group, group], SlateCount = 1, OneCampusRule = true,
            EssentialByTimingSections = [Sec("A", "1", Lecture), Sec("B", "1", Lecture), Sec("C", "1", Lecture)],
        };
        Assert.Equal("1 full slate · depends on A 1, B 1 +1 more", Line(inputs, a));
    }

    [Fact]
    public void NoFullSlate_OneMove_NamesTheSectionsToMove()
    {
        var sections = new[]
        {
            Sec("A", "1", Lecture, At(0, 9, 10)), Sec("B", "1", Lecture, At(0, 9, 10)),
            Sec("C", "1", Lecture, At(1, 9, 10)), Sec("C", "2", Lecture, At(2, 9, 10)),
        };
        Assert.Equal("No full slate · 1 conflict", Line(sections)); // the moves are listed in the open watch, not the line
    }

    [Fact]
    public void NoFullSlate_EveryOptionKeptInPlace_NamesTheBestPartialAndWhatCannotFit()
    {
        // the same watch with both ends of its one conflict kept in place: nothing to suggest, so the best partial
        var sections = new[]
        {
            Sec("A", "1", Lecture, At(0, 9, 10)), Sec("B", "1", Lecture, At(0, 9, 10)),
            Sec("C", "1", Lecture, At(1, 9, 10)), Sec("C", "2", Lecture, At(2, 9, 10)),
        };
        var inputs = Simple(sections);
        Assert.Equal("No full slate · best partial covers 2 of 3 · A or B can't fit · 1 conflict",
            AccessText.HealthLine(inputs, AnalyzeAll(inputs, keptInPlace: new HashSet<string> { "A 1", "B 1" }), Campus));
    }

    /// <summary>The phrase whose text is <paramref name="text"/>, from a watch over <paramref name="sections"/>.</summary>
    private static HealthPhrase Phrase(IReadOnlyList<Section> sections, string text, IReadOnlySet<string>? kept = null)
    {
        var inputs = Simple(sections);
        return Assert.Single(AccessText.HealthPhrases(inputs, AnalyzeAll(inputs, keptInPlace: kept), Campus), p => p.Text == text);
    }

    [Fact]
    public void Tips_BestPartial_SaysWhatStudentsCanTake()
    {
        var sections = new[]
        {
            Sec("A", "1", Lecture, At(0, 9, 10)), Sec("B", "1", Lecture, At(0, 9, 10)),
            Sec("C", "1", Lecture, At(1, 9, 10)), Sec("C", "2", Lecture, At(2, 9, 10)),
        };
        var p = Phrase(sections, "A or B can't fit", new HashSet<string> { "A 1", "B 1" });
        Assert.Equal("Students can take all but A, or all but B.", p.Tip);
        Assert.False(p.Warn);
    }

    [Fact]
    public void Tips_MoreConflicts_ListsTheRest()
    {
        var sections = new[] { Sec("A", "1", Lecture, At(0, 9, 10)), Sec("B", "1", Lecture, At(0, 9, 10)), Sec("C", "1", Lecture, At(0, 9, 10)) };
        Assert.Equal("A 1 conflicts with C 1; B 1 conflicts with C 1.", Phrase(sections, "2 more conflicts").Tip);
        Assert.Null(Phrase(sections, "A 1 conflicts with B 1").Tip);
    }

    [Fact]
    public void Tips_DependsOn_SaysWhyTheOtherSectionsCantBeUsed()
    {
        // B 1 is B's only section and conflicts with A 2, so every slate uses A 1
        var sections = new[]
        {
            Sec("A", "1", Lecture, At(0, 9, 10)), Sec("A", "2", Lecture, At(1, 9, 10)),
            Sec("B", "1", Lecture, At(1, 9, 10)), Sec("C", "1", Lecture, At(2, 9, 10)), Sec("C", "2", Lecture, At(3, 9, 10)),
        };
        Assert.Equal("A 2 conflicts with B 1.", Phrase(sections, "depends on A 1").Tip);
    }

    [Fact]
    public void NoFullSlate_TwoSeparateProblems_SaysSo()
    {
        var sections = new[]
        {
            Sec("A", "1", Lecture, At(0, 9, 10)), Sec("B", "1", Lecture, At(0, 9, 10)),
            Sec("C", "1", Lecture, At(1, 9, 10)), Sec("C", "2", Lecture, At(1, 9, 10)), Sec("D", "1", Lecture, At(1, 9, 10)),
        };
        Assert.Equal("No full slate · 2 separate problems · 3 conflicts", Line(sections));
    }

    [Theory]
    [InlineData("A,B", "A and B can't fit")]
    [InlineData("A;B", "A or B can't fit")]
    [InlineData("A,B;A,C;B,C", "only one of A, B and C fits")]
    [InlineData("A,B;C,D", "2 of A, B, C and D can't fit")]
    public void BestPartial_PhrasesTheAlternatives(string alternatives, string expected)
    {
        var alts = alternatives.Split(';').Select(x => (IReadOnlyList<string>)x.Split(',')).ToList();
        var a = new Analysis
        {
            Health = AccessHealth.Attention,
            BestPartial = new BestPartial(2, 3, alts, alts.SelectMany(x => x).Distinct().ToList()),
        };
        Assert.Equal($"No full slate · best partial covers 2 of 3 · {expected}", Line(Four(), a));
    }

    [Fact]
    public void BestPartial_WhenTheSearchWasBounded_SaysAtLeast()
    {
        var a = new Analysis
        {
            Health = AccessHealth.Attention,
            BestPartial = new BestPartial(2, 3, [["A"]], ["A"], Complete: false),
        };
        Assert.Equal("No full slate · best partial covers at least 2 of 3 · A can't fit", Line(Four(), a));
    }

    [Fact]
    public void SelfFail_NamesTheCourseThatCannotBeTakenAlone()
    {
        var x = Crs("X", Lecture, Lab);
        var sections = new[]
        {
            Sec("X", "101", Lecture, At(0, 9, 10)),
            Sec("X", "L1", Lab, At(0, 9, 10)), Sec("X", "L2", Lab, At(0, 9.5, 10.5)),
            Sec("Y", "1", Lecture, At(1, 9, 10)), Sec("Y", "2", Lecture, At(2, 9, 10)),
        };
        var inputs = Simple(sections, x);
        var a = AnalyzeAll(inputs);
        var detail = string.Join(" · ", AccessText.HealthPhrases(inputs, a, Campus).Select(p => p.Text));
        Assert.StartsWith("No full slate · X's labs all conflict with its only lecture (101)", detail);
        // The list's row says the same (it no longer names a move instead; Greg, 2026-12-01).
        Assert.Equal(detail, Line(inputs, a));
    }

    [Fact]
    public void Campus_NamesTheOnlySectionsOnEachCampus()
    {
        var inputs = Four();
        var a = new Analysis
        {
            Health = AccessHealth.Attention,
            CampusReason = new CampusReason(CampusReasonKind.OnlySectionsOnDifferentCampuses,
                "ch", [Sec("A", "1", Lecture)], "ab", [Sec("B", "1", Lecture)]),
        };
        Assert.Equal("No full slate · A 1 is at Chilliwack, but B 1 is at Abbotsford", Line(inputs, a));
    }

    [Fact]
    public void Campus_WithoutOnlySections_SaysTheSlatesMixCampuses()
    {
        var a = new Analysis
        {
            Health = AccessHealth.Attention,
            CampusReason = new CampusReason(CampusReasonKind.NoSlateKeepsToOneCampus, null, [], null, []),
        };
        Assert.Equal("No full slate · the slates that fit in time mix campuses", Line(Four(), a));
    }

    [Fact]
    public void MultiCampus_ShowsMixedSlatesAndTheCampusReason()
    {
        var group = new ComponentGroup("A", null, [Sec("A", "1", Lecture), Sec("A", "2", Lecture)], new HashSet<string>());
        var some = new Analysis { Health = AccessHealth.Ok, Groups = [group, group], SlateCount = 3, MixedSlateCount = 2 };
        Assert.Equal("3 full slates · 2 mix campuses", Line(Four(), some));

        var all = new Analysis
        {
            Health = AccessHealth.Fragile, Groups = [group, group], SlateCount = 3, MixedSlateCount = 3,
            MixedCampusReason = new CampusReason(CampusReasonKind.NoSlateKeepsToOneCampus, null, [], null, []),
        };
        Assert.Equal("3 full slates · every slate mixes campuses · no slate keeps to one campus", Line(Four(), all));
    }

    [Fact]
    public void MissingComponent_SaysIncomplete_WhetherOrNotTheSectionsExist()
    {
        var x = Crs("X", Lecture, Lab);
        var withoutLab = new[]
        {
            Sec("X", "101", Lecture, At(0, 9, 10)),
            Sec("Y", "1", Lecture, At(1, 9, 10)), Sec("Y", "2", Lecture, At(2, 9, 10)),
        };
        Assert.Equal("Incomplete: X's labs aren't in this watch", Line(withoutLab, x));

        // The labs exist in the semester but the watch does not cover them.
        var all = withoutLab.Append(Sec("X", "L1", Lab, At(3, 9, 10))).ToList();
        var inputs = Simple(all, x);
        var a = AccessAnalyzer.Analyze(inputs, withoutLab, false, null, null);
        Assert.Equal("Incomplete: X's labs aren't in this watch", Line(inputs, a));
    }

    [Fact]
    public void OneSectionCase_SaysWhetherTheSectionsFit()
    {
        Assert.Equal("1 section", Line([Sec("A", "1", Lecture, At(0, 9, 10))]));
        Assert.Equal("Both sections fit together",
            Line([Sec("A", "1", Lecture, At(0, 9, 10)), Sec("B", "1", Lecture, At(1, 9, 10))]));
        Assert.Equal("All 3 sections fit together",
            Line([Sec("A", "1", Lecture, At(0, 9, 10)), Sec("B", "1", Lecture, At(1, 9, 10)), Sec("C", "1", Lecture, At(2, 9, 10))]));
        Assert.Equal("A 1 conflicts with B 1",
            Line([Sec("A", "1", Lecture, At(0, 9, 10)), Sec("B", "1", Lecture, At(0, 9, 10))]));
    }

    [Fact]
    public void OneSectionCase_CountsTheOtherConflicts()
    {
        var sections = new[]
        {
            Sec("A", "1", Lecture, At(0, 9, 10)), Sec("B", "1", Lecture, At(0, 9, 10)), Sec("C", "1", Lecture, At(0, 9, 10)),
        };
        Assert.Equal("A 1 conflicts with B 1 · 2 more conflicts", Line(sections));
    }

    [Fact]
    public void TooLarge_SaysSoAndNothingElse()
    {
        var sections = Enumerable.Range(0, AccessAnalyzer.MaxCourses + 1)
            .Select(i => Sec("C" + i.ToString("D2"), "1", Lecture, At(i % 5, 9, 10))).ToList();
        Assert.Equal("Too many courses to check (more than 30)", Line(sections));
    }

    [Fact]
    public void NotCountedAndWithoutTimes_AreCountedAfterTheSlates()
    {
        var inputs = Four();
        var group = new ComponentGroup("A", null, [Sec("A", "1", Lecture), Sec("A", "2", Lecture)], new HashSet<string>());
        var a = new Analysis
        {
            Health = AccessHealth.Attention, Groups = [group, group], SlateCount = 2, OneCampusRule = true,
            NotCountedSections = [Sec("A", "9", Lecture)],
            SectionsWithoutTimes = [Sec("A", "1", Lecture), Sec("B", "1", Lecture)],
            ConflictCount = 1,
        };
        Assert.Equal("2 full slates · 1 section not counted · 2 sections without times · 1 conflict", Line(inputs, a));
    }
    /// <summary>
    /// The MANU-Y3 shape (Greg, 2026-12-02): M can't fit because its only lecture clashes with X's only section and
    /// each lab clashes with one of Y's only sections. The hover names what is in the way, one component at a time;
    /// two blockers from one course are named by the course. Everything is kept in place so the best partial shows.
    /// </summary>
    [Fact]
    public void Tips_CantFit_NamesWhatIsInTheWayOfEachComponent()
    {
        var sections = new[]
        {
            Sec("M", "1", Lecture, At(0, 9, 10)), Sec("M", "L1", Lab, At(1, 9, 10)), Sec("M", "L2", Lab, At(2, 9, 10)),
            Sec("X", "1", Lecture, At(0, 9, 10)),
            Sec("Y", "1", Lecture, At(1, 9, 10)), Sec("Y", "L1", Lab, At(2, 9, 10)),
        };
        var inputs = Simple(sections, Crs("M", Lecture, Lab), Crs("Y", Lecture, Lab));
        var a = AnalyzeAll(inputs, keptInPlace: sections.Select(s => s.Id).ToHashSet());
        var p = Assert.Single(AccessText.HealthPhrases(inputs, a, Campus), x => x.Text == "M can't fit");
        Assert.Equal("M's lecture clashes with X 1 and every lab with Y.", p.Tip);
    }

    /// <summary>
    /// Three separate clashes need three moves; moves are looked for only up to two, so the analysis says so (the
    /// panel then shows "It would take three or more moves…") and suggests nothing.
    /// </summary>
    [Fact]
    public void ThreeSeparateClashes_NeedThreeOrMoreMoves()
    {
        var sections = new[]
        {
            Sec("A", "1", Lecture, At(0, 9, 10)), Sec("B", "1", Lecture, At(0, 9, 10)),
            Sec("C", "1", Lecture, At(1, 9, 10)), Sec("D", "1", Lecture, At(1, 9, 10)),
            Sec("E", "1", Lecture, At(2, 9, 10)), Sec("F", "1", Lecture, At(2, 9, 10)),
        };
        var inputs = Simple(sections);
        var a = AnalyzeAll(inputs);
        Assert.True(a.NeedsThreeOrMoreMoves);
        Assert.Empty(a.Suggestions.Moves);

        // one clash fewer: two separate problems, which are suggested
        var two = Simple(sections.Take(4).ToArray());
        Assert.False(AnalyzeAll(two).NeedsThreeOrMoreMoves);
    }
}
