using TermPoint.Models;
using TermPoint.Services.Access;
using TermPoint.ViewModels.Access;
using Xunit;
using static TermPoint.Tests.AccessTestKit;

namespace TermPoint.Tests;

/// <summary>
/// An Incomplete watch (Greg, 2026-12-01): a course missing a component makes the watch broken, so it reports only
/// that. No slates, roles, suggestions, effects on other watches or change lines; the conflict switch still marks its
/// conflicts. See <see cref="Analysis.IsIncomplete"/>.
/// <para>
/// Scenario: X has a lecture and a lab, but the watch covers only its lecture (X L1 is in the semester, untagged).
/// Y 1 conflicts with W 1, so without the rule a move of either would be suggested as giving a full slate.
/// </para>
/// </summary>
public sealed class AccessIncompleteTests
{
    private static string Campus(string? id) => "a campus";

    private static readonly Course X = Crs("X", Lecture, Lab);

    private static readonly Section[] Covered =
    [
        Sec("X", "101", Lecture, At(0, 9, 10)),
        Sec("Y", "1", Lecture, At(1, 9, 10)),
        Sec("W", "1", Lecture, At(1, 9, 10)),
    ];

    private static readonly Section XLab = Sec("X", "L1", Lab, At(2, 9, 10));

    private static AccessInputs AllInputs() => Simple(Covered.Append(XLab).ToList(), X);

    private static Analysis Broken() => AccessAnalyzer.Analyze(AllInputs(), Covered, false, null, null);

    private static Analysis Fixed() => AccessAnalyzer.Analyze(AllInputs(), Covered.Append(XLab).ToList(), false, null, null);

    /// <summary>The engine judges nothing past the missing component.</summary>
    [Fact]
    public void Incomplete_JudgesNothingElse()
    {
        var a = Broken();
        Assert.True(a.IsIncomplete);
        Assert.Equal(AccessHealth.Attention, a.Health);
        Assert.False(a.HasSlate);
        Assert.Empty(a.StrandedSections);
        Assert.Empty(a.EssentialByTimingSections);
        Assert.Empty(a.SelfFailCourses);
        Assert.Null(a.BestPartial);
        Assert.False(a.IsSingleSectionCase);
        Assert.Empty(a.SectionsWithoutTimes);
        Assert.Empty(a.Suggestions.Moves);
        Assert.All(a.Roles.Values, r => Assert.Equal(SectionRole.None, r));
    }

    /// <summary>The conflict switch still marks the watch's conflicts, plainly; off, nothing is marked.</summary>
    [Fact]
    public void Incomplete_ConflictSwitchStillMarks()
    {
        var a = Broken();
        Assert.Empty(ConflictMarks.For(a, markAll: false));
        var mark = Assert.Single(ConflictMarks.For(a, markAll: true));
        Assert.Equal(ConflictMarkKind.Plain, mark.Kind);
    }

    /// <summary>The row: "Incomplete:" and the course's missing components, joined, with no other findings.</summary>
    [Fact]
    public void HealthLine_SaysIncompleteOnly()
    {
        Assert.Equal("Incomplete: X's labs aren't in this watch", AccessText.HealthLine(AllInputs(), Broken(), Campus));

        // The same words when the course has no such sections at all.
        var inputs = Simple(Covered, X);
        Assert.Equal("Incomplete: X's labs aren't in this watch",
            AccessText.HealthLine(inputs, AccessAnalyzer.Analyze(inputs, Covered, false, null, null), Campus));
    }

    /// <summary>Two missing components of one course are one phrase.</summary>
    [Fact]
    public void HealthLine_JoinsACoursesMissingComponents()
    {
        var z = Crs("Z", Lecture, Lab, Discussion);
        var covered = new[] { Sec("Z", "101", Lecture, At(0, 9, 10)), Sec("Y", "1", Lecture, At(1, 9, 10)) };
        var inputs = Simple(covered, z);
        Assert.Equal("Incomplete: Z's labs and discussions aren't in this watch",
            AccessText.HealthLine(inputs, AccessAnalyzer.Analyze(inputs, covered, false, null, null), Campus));
    }

    /// <summary>The detail's phrase carries the approved help hover; a course checked alone keeps round 6d's wording.</summary>
    [Fact]
    public void HealthPhrases_HoverAndCourseAlone()
    {
        var phrase = Assert.Single(AccessText.HealthPhrases(AllInputs(), Broken(), Campus, watchName: "IGEN-Y3"));
        Assert.Equal(AccessText.IncompleteTip("X", ["lab"], "IGEN-Y3"), phrase.Tip);
        Assert.Equal("No full slate · X's labs aren't in this watch",
            string.Join(" · ", AccessText.HealthPhrases(AllInputs(), Broken(), Campus, courseAlone: true).Select(p => p.Text)));
    }

    /// <summary>The row's hover is the help of an Incomplete watch; any other watch's row has none.</summary>
    [Fact]
    public void RowTip_OnlyForIncomplete()
    {
        Assert.Equal(AccessText.IncompleteTip("X", ["lab"], "IGEN-Y3"), AccessText.RowTip(AllInputs(), Broken(), "IGEN-Y3"));
        Assert.Null(AccessText.RowTip(AllInputs(), Fixed(), "IGEN-Y3"));
    }

    /// <summary>The approved help hover, word for word.</summary>
    [Fact]
    public void IncompleteTip_IsTheApprovedWording()
    {
        Assert.Equal(
            "Students taking ELEC203 take one lecture and one discussion, but none of its lectures or discussions are in " +
            "this watch. Until they are, TermPoint can't check whether students can take all of IGEN-Y3's courses.\n\n" +
            "To fix it, tag an ELEC203 lecture and discussion IGEN-Y3. If ELEC203 doesn't need them, change its " +
            "components in Courses.",
            AccessText.IncompleteTip("ELEC203", ["lecture", "discussion"], "IGEN-Y3"));
        Assert.Contains("tag a MECH221 lab MECH-Y2. If MECH221 doesn't need it,",
            AccessText.IncompleteTip("MECH221", ["lab"], "MECH-Y2"));
    }

    /// <summary>
    /// Another watch's suggestion never claims to give an Incomplete watch a full slate (the hover Greg found on
    /// MECH375 101, 2026-12-01).
    /// </summary>
    [Fact]
    public void EffectOn_IncompleteWatch_IsNull()
    {
        var a = Broken();
        var y1 = a.Groups.SelectMany(g => g.Candidates).Single(s => s.Id == "Y 1");
        Assert.Null(MoveRanking.EffectOn(a, y1));
    }

    /// <summary>No change lines while broken; once restored, a full slate gained is the change.</summary>
    [Fact]
    public void Changes_NoneWhileIncomplete_GainWhenRestored()
    {
        var fixedNoConflict = AccessAnalyzer.Analyze(AllInputs(),
            [Covered[0], Covered[1], XLab], false, null, null);
        Assert.True(AccessChanges.HasFullSlate(fixedNoConflict));

        Assert.True(AccessChanges.Compare("w", fixedNoConflict, Broken()).IsEmpty);
        Assert.True(AccessChanges.Compare("w", Broken(), Broken()).IsEmpty);

        var restored = AccessChanges.Compare("w", Broken(), fixedNoConflict);
        Assert.Equal(true, restored.FullSlate);
        Assert.Empty(restored.CoursesLeft);
        Assert.Empty(restored.CoursesJoined);

        // Restored but still with no full slate (Y 1 and W 1 conflict): nothing to report.
        Assert.False(AccessChanges.HasFullSlate(Fixed()));
        Assert.True(AccessChanges.Compare("w", Broken(), Fixed()).IsEmpty);
    }
}
