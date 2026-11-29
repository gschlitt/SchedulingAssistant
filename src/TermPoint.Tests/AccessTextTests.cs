using TermPoint.Models;
using TermPoint.Services.Access;
using TermPoint.ViewModels.Access;
using Xunit;
using static TermPoint.Tests.AccessTestKit;

namespace TermPoint.Tests;

/// <summary>
/// <see cref="AccessText"/>: the hover wording of the conflict marks (round 6, approved), a port of the r9 mock's
/// <c>conflictTips</c>. Marks come from the engine where the scenario matters, and are built by hand where only the
/// wording is under test.
/// </summary>
public sealed class AccessTextTests
{
    private static List<WatchMark> WatchMarks(string watch, IEnumerable<ConflictMark> marks) =>
        marks.Select(m => new WatchMark("id-" + watch, watch, m)).ToList();

    private static IReadOnlyList<ConflictMark> Engine(IReadOnlyList<Section> sections, bool markAll = false)
    {
        var inputs = Simple(sections);
        return ConflictMarks.For(inputs, inputs.Sections, false, markAll);
    }

    private static IReadOnlyList<string> Tips(
        IReadOnlyList<Section> sections, string sectionId, IReadOnlyList<WatchMark> marks,
        int day = 1, Func<string, HiddenReason?>? hidden = null) =>
        AccessText.ConflictTips(Simple(sections), sections.Single(s => s.Id == sectionId), day, marks, hidden);

    private static ConflictMark Hand(ConflictMarkKind kind, Section a, Section b) =>
        new(kind, a, b, SectionOverlap.OverlappingMeetings(a, b), null);

    /// <summary>A "frees" suggestion's sentence is the same on both ends of its line, and only on the day of the conflict.</summary>
    [Fact]
    public void Suggestion_FreesOneStrandedSection_SameSentenceOnBothEnds()
    {
        var sections = new[]
        {
            Sec("A", "1", Lecture, At(0, 9, 10)),
            Sec("B", "1", Lecture, At(0, 9, 10)), Sec("B", "2", Lecture, At(1, 9, 10)),
        };
        var marks = WatchMarks("Y2", Engine(sections));
        var expected = "A 1 conflicts with B 1. Moving A 1 to a free time frees 1 stranded section in **Y2** (1 → 2 slates).";
        Assert.Equal([expected], Tips(sections, "B 1", marks));
        Assert.Equal([expected], Tips(sections, "A 1", marks));
        Assert.Empty(Tips(sections, "B 2", marks));
        Assert.Empty(Tips(sections, "A 1", marks, day: 2));
    }

    /// <summary>Freed sections that conflict with the same section are named together, and counted.</summary>
    [Fact]
    public void Suggestion_FreesSeveralStrandedSections_AreNamedTogether()
    {
        var sections = new[]
        {
            Sec("A", "1", Lecture, At(0, 9, 10)), Sec("A", "2", Lecture, At(0, 9, 10)), Sec("A", "3", Lecture, At(1, 9, 10)),
            Sec("B", "1", Lecture, At(0, 9, 10)),
        };
        var marks = WatchMarks("Y2", Engine(sections));
        Assert.Equal(["B 1 conflicts with A 1 and 2. Moving B 1 to a free time frees 2 stranded sections in **Y2** (1 → 3 slates)."],
            Tips(sections, "B 1", marks));
    }

    /// <summary>With no full slate, either end of one conflict is offered, in one sentence.</summary>
    [Fact]
    public void Suggestion_OneConflict_NamesEitherSectionToMove()
    {
        var sections = new[] { Sec("A", "1", Lecture, At(0, 9, 10)), Sec("B", "1", Lecture, At(0, 9, 10)) };
        var marks = WatchMarks("Y2", Engine(sections));
        Assert.Equal(["A 1 conflicts with B 1. Moving either to a free time gives **Y2** a full slate (1 slate)."],
            Tips(sections, "A 1", marks));
    }

    /// <summary>One section clashing with two others that fit together is the one section to move.</summary>
    [Fact]
    public void Suggestion_Q22_OneSectionClashingWithTwo_IsOneMove()
    {
        var sections = new[]
        {
            Sec("A", "1", Lecture, At(0, 9, 10)), Sec("B", "1", Lecture, At(1, 9, 10)),
            Sec("C", "1", Lecture, At([0, 1], 9, 10)),
        };
        var marks = WatchMarks("Y2", Engine(sections));
        var tip = "C 1 conflicts with A 1 and B 1. Moving C 1 to a free time gives **Y2** a full slate (1 slate).";
        Assert.Equal([tip], Tips(sections, "A 1", marks));
        Assert.Equal([tip], Tips(sections, "C 1", marks));
        Assert.Equal([tip], Tips(sections, "C 1", marks, day: 2));
    }

    [Fact]
    public void Move_TwoSeparateProblems_SaysWhichOneThisIs()
    {
        var sections = new[]
        {
            Sec("A", "1", Lecture, At(0, 9, 10)), Sec("B", "1", Lecture, At(0, 9, 10)),
            Sec("C", "1", Lecture, At(1, 9, 10)), Sec("D", "1", Lecture, At(1, 9, 10)),
        };
        var marks = WatchMarks("Y2", Engine(sections));
        Assert.Equal(["A 1 conflicts with B 1. This is one of 2 separate problems keeping **Y2** from a full slate; moving A 1 or B 1 fixes it."],
            Tips(sections, "A 1", marks));
    }

    [Fact]
    public void ByCourseOr_GivesEachCourseCodeOnce()
    {
        var sections = new[] { Sec("A", "1"), Sec("A", "2"), Sec("B", "1") };
        Assert.Equal("A 1, 2 or B 1", AccessText.ByCourseOr(Simple(sections), sections));
    }

    /// <summary>The qualifier of the sections a section can't get round, in all four forms (one or several, narrowed or not).</summary>
    [Fact]
    public void Qualifier_AllFourForms()
    {
        var a1 = Sec("A", "1", Lecture, At(0, 9, 10)); var a2 = Sec("A", "2", Lecture, At(0, 9, 10));
        var inputs = Simple([a1, a2]);
        Assert.Equal("A's only section", AccessText.Qualifier(inputs, [a1], false));
        Assert.Equal("the only A section they can take", AccessText.Qualifier(inputs, [a1], true));
        Assert.Equal("A's only sections", AccessText.Qualifier(inputs, [a1, a2], false));
        Assert.Equal("the only A sections they can take", AccessText.Qualifier(inputs, [a1, a2], true));
        Assert.Equal("the only A sections students can take", AccessText.Qualifier(inputs, [a1, a2], true, "students"));
    }

    [Fact]
    public void Harmless_SaysOtherSectionsLetStudentsGetAround_SingularAndPlural()
    {
        var a1 = Sec("A", "1", Lecture, At(0, 9, 10));
        var b1 = Sec("B", "1", Lecture, At(0, 9, 10));
        var c1 = Sec("C", "1", Lecture, At(0, 9, 10));
        var sections = new[] { a1, b1, c1 };

        var one = WatchMarks("Y2", [Hand(ConflictMarkKind.Harmless, a1, b1)]);
        Assert.Equal(["A 1 conflicts with B 1. Other sections still let students in **Y2** get around this conflict."],
            Tips(sections, "A 1", one));

        var two = WatchMarks("Y2", [Hand(ConflictMarkKind.Harmless, a1, b1), Hand(ConflictMarkKind.Harmless, a1, c1)]);
        Assert.Equal(["A 1 conflicts with B 1 and C 1. Other sections still let students in **Y2** get around these conflicts."],
            Tips(sections, "A 1", two));
    }

    [Fact]
    public void Plain_NamesTheConflictsAndClaimsNothing()
    {
        var a1 = Sec("A", "1", Lecture, At(0, 9, 10));
        var b1 = Sec("B", "1", Lecture, At(0, 9, 10));
        var c1 = Sec("C", "1", Lecture, At(0, 9, 10));
        var marks = WatchMarks("Y2", [Hand(ConflictMarkKind.Plain, a1, b1), Hand(ConflictMarkKind.Plain, a1, c1)]);
        Assert.Equal(["A 1 conflicts with B 1 and C 1."], Tips([a1, b1, c1], "A 1", marks));
    }

    [Fact]
    public void ByCourse_GroupsSectionCodesUnderTheirCourse()
    {
        var sections = new[]
        {
            Sec("PSYCH 101", "A", Lecture), Sec("PSYCH 101", "B", Lecture), Sec("GEOG 250", "A", Lecture),
            Sec("PSYCH 101", "C", Lecture),
        };
        Assert.Equal("PSYCH 101 A, B, C and GEOG 250 A",
            AccessText.ByCourse(Simple(sections), [sections[0], sections[1], sections[3], sections[2]]));
    }

    [Fact]
    public void JoinAnd_HandlesNoneOneTwoAndMany()
    {
        Assert.Equal("", AccessText.JoinAnd([]));
        Assert.Equal("a", AccessText.JoinAnd(["a"]));
        Assert.Equal("a and b", AccessText.JoinAnd(["a", "b"]));
        Assert.Equal("a, b and c", AccessText.JoinAnd(["a", "b", "c"]));
    }

    /// <summary>
    /// A suggestion's sentence already names its watch, so it is never led by it; a Harmless line is led by its
    /// watch's name only when several watches speak.
    /// </summary>
    [Fact]
    public void SeveralWatches_SuggestionsAreNotLedByTheWatchName_OtherLinesAreOnlyWhenSeveralSpeak()
    {
        var sections = new[] { Sec("A", "1", Lecture, At(0, 9, 10)), Sec("B", "1", Lecture, At(0, 9, 10)) };
        var mark = Engine(sections).Single();
        var both = WatchMarks("Y2", [mark]).Concat(WatchMarks("Y3", [mark])).ToList();
        Assert.Equal(
            ["A 1 conflicts with B 1. Moving either to a free time gives **Y2** a full slate (1 slate).",
             "A 1 conflicts with B 1. Moving either to a free time gives **Y3** a full slate (1 slate)."],
            Tips(sections, "A 1", both));

        var harmless = Hand(ConflictMarkKind.Harmless, sections[0], sections[1]);
        var tipsBoth = Tips(sections, "A 1", WatchMarks("Y2", [harmless]).Concat(WatchMarks("Y3", [harmless])).ToList());
        Assert.StartsWith("**Y2**: A 1 conflicts with B 1.", tipsBoth[0]);
        Assert.StartsWith("**Y3**: A 1 conflicts with B 1.", tipsBoth[1]);
        Assert.StartsWith("A 1 conflicts with B 1.", Assert.Single(Tips(sections, "A 1", WatchMarks("Y2", [harmless]))));
    }

    /// <summary>The effect of a suggestion on other watches is appended to its sentence when the caller supplies it.</summary>
    [Fact]
    public void Suggestion_ElsewhereEffects_AreAppended()
    {
        var sections = new[] { Sec("A", "1", Lecture, At(0, 9, 10)), Sec("B", "1", Lecture, At(0, 9, 10)) };
        var marks = WatchMarks("Y2", Engine(sections));
        var other = new SchedulingEnvironmentValue { Id = "t", Name = "Y3" };
        var lines = AccessText.ConflictTips(Simple(sections), sections[0], 1, marks, null,
            (_, _) => [(other, new MoveEffect(false, 2))]);
        Assert.Equal(["A 1 conflicts with B 1. Moving either to a free time gives **Y2** a full slate (1 slate). It also frees 2 in **Y3**."], lines);
    }

    [Fact]
    public void HiddenPartner_GetsOneExtraLine_PerPartner()
    {
        var sections = new[] { Sec("A", "1", Lecture, At(0, 9, 10)), Sec("B", "1", Lecture, At(0, 9, 10)) };
        var marks = WatchMarks("Y2", Engine(sections));
        var lines = Tips(sections, "A 1", marks, hidden: id => id == "B 1" ? HiddenReason.Filters : null);
        Assert.Equal(["A 1 conflicts with B 1. Moving either to a free time gives **Y2** a full slate (1 slate).", "B 1 is hidden by the filters."], lines);
        Assert.Equal(["A 1 conflicts with B 1. Moving either to a free time gives **Y2** a full slate (1 slate)."], Tips(sections, "A 1", marks, hidden: _ => null));
    }

    /// <summary>A partner left out by the chosen subjects (not the filters) says so (Greg, 2026-11-24).</summary>
    [Fact]
    public void PartnerOutsideTheChosenSubjects_SaysSo()
    {
        var sections = new[] { Sec("A", "1", Lecture, At(0, 9, 10)), Sec("B", "1", Lecture, At(0, 9, 10)) };
        var marks = WatchMarks("Y2", Engine(sections));
        var lines = Tips(sections, "A 1", marks, hidden: id => id == "B 1" ? HiddenReason.Subjects : null);
        Assert.Equal(["A 1 conflicts with B 1. Moving either to a free time gives **Y2** a full slate (1 slate).",
                      "B 1 isn't shown: its subject isn't one of your chosen Subjects."], lines);
    }

    /// <summary>A section of a course left out for a missing component says which components, with the watch in bold.</summary>
    [Fact]
    public void MissingComponentTip_NamesTheMissingComponents_AndBoldsTheWatch()
    {
        Assert.Equal("MANU330 L0A isn't counted: MANU330's lecture sections aren't in **CHBE-Y2**.",
            AccessText.MissingComponentTip("MANU330 L0A", "MANU330", ["lecture"], AccessText.Bold("CHBE-Y2")));
        Assert.Equal("**AB**", AccessText.Bold("A*B"));
    }
}
