using TermPoint.Models;
using TermPoint.Services.Access;
using TermPoint.Services.Access.Guidance;
using Xunit;
using static TermPoint.Tests.AccessTestKit;
using static TermPoint.Tests.GuidanceKit;

namespace TermPoint.Tests;

/// <summary>
/// The inside-exposure finder of the access guidance engine (<see cref="InsideExposure"/>, <see cref="Narrowing.FindAll"/>):
/// Greg's two drawings, the lecture and lab case, slack and narrowed pairs, un-stranding, spots that trap a pairing,
/// and the problem list with its fix check.
/// </summary>
public sealed class GuidanceInsideExposureTests
{
    private static readonly AccessWatch W1 = Watch("W1");

    /// <summary>A section tagged W1.</summary>
    private static Section S(string course, string code, string type, IEnumerable<SectionDaySchedule>? meetings) =>
        Sec(course, code, type, meetings, null, ["W1"]);

    private static string[] Of(string course, params string[] codes) => codes.Select(c => course + " " + c).ToArray();

    // Times of the drawings: a "slot" is a two-hour block, so two sections of one slot clash and different slots do not.
    private static SectionDaySchedule[] SlotX => At(0, 9, 11);
    private static SectionDaySchedule[] SlotY => At(1, 9, 11);
    private static SectionDaySchedule[] SlotZ => At(2, 9, 11);

    /// <summary>
    /// Greg's drawings: one lecture, labs L1 to L4 and tutorials T1 to T4. L1 to L3 sit in slot X, T1 to T3 in slot Y,
    /// L4 in slot Y and T4 in slot X, so L1 to L3 fit T1 to T3 only and L4 fits T4 only. With
    /// <paramref name="l1L2AlsoFitT4"/> L1 and L2 move to slot Z, which clashes with nothing: they fit every tutorial.
    /// </summary>
    private static AccessInputs Drawing(bool l1L2AlsoFitT4)
    {
        var sections = new List<Section> { S("DRAW 100", "A", Lecture, At(4, 8, 9)) };
        for (int i = 1; i <= 4; i++)
        {
            var labSlot = i == 4 ? SlotY : (l1L2AlsoFitT4 && i <= 2 ? SlotZ : SlotX);
            sections.Add(S("DRAW 100", "L" + i, Lab, labSlot));
            sections.Add(S("DRAW 100", "T" + i, Discussion, i == 4 ? SlotX : SlotY));
        }
        return Inputs(sections, [Crs("DRAW 100", Lecture, Lab, Discussion)]);
    }

    /// <summary>Greg's drawing 1: every lab pairs only inside its own block, nothing is shared: no inside exposure.</summary>
    [Fact]
    public void Drawing1_NothingIsShared_NoInsideExposure()
    {
        var facts = WatchFacts.Of(Drawing(false), W1);

        Assert.True(facts.HasFullSlate);
        Assert.Empty(facts.Narrowings);
        Assert.Empty(facts.InsideExposures);
    }

    /// <summary>
    /// Greg's drawing 2: L1 and L2 also fit T4, which is L4's only option and exactly its fair share. One finding:
    /// the labs are needy, L4 is the group, T4 its only option, L1 and L2 the outsiders.
    /// </summary>
    [Fact]
    public void Drawing2_TwoLabsAlsoFitTheOnlyOption_OneFinding()
    {
        var facts = WatchFacts.Of(Drawing(true), W1);

        Assert.Empty(facts.Narrowings);
        var finding = Assert.Single(facts.InsideExposures);
        Assert.Equal(new PartKey("DRAW 100", Lab), finding.Needy);
        Assert.Equal(new PartKey("DRAW 100", Discussion), finding.Offered);
        Assert.Equal(Of("DRAW 100", "L4"), finding.GroupIds);
        Assert.Equal(Of("DRAW 100", "T4"), finding.OptionIds);
        Assert.Equal(Of("DRAW 100", "L1", "L2"), finding.OutsiderIds);
        Assert.Equal(
            [new TrappedPairing("DRAW 100 L1", "DRAW 100 T4"), new TrappedPairing("DRAW 100 L2", "DRAW 100 T4")],
            finding.TrappedPairs);
    }

    /// <summary>
    /// The lecture and lab case: lecture 101 fits only labs L1 to L3 (exactly its fair share, three of six), lecture
    /// 102 fits all six. One finding: lectures needy, group 101, options L1 to L3, outsider 102.
    /// </summary>
    private static AccessInputs LecturesAndLabs(int labsOf101)
    {
        // 101 on Monday 9 fits the labs on Tuesday; the labs it clashes with sit on Monday. 102 (Wednesday) fits all.
        var sections = new List<Section>
        {
            S("CIVL 311", "101", Lecture, At(0, 9, 10)), S("CIVL 311", "102", Lecture, At(2, 9, 10)),
        };
        for (int i = 1; i <= 6; i++)
            sections.Add(S("CIVL 311", "L" + i, Lab, i <= labsOf101 ? At(1, 9, 11) : At(0, 9, 11)));
        return Inputs(sections, [Crs("CIVL 311", Lecture, Lab)]);
    }

    /// <summary>101 fits exactly its fair share of the labs and 102 fits them all: one finding.</summary>
    [Fact]
    public void TwoLecturesSixLabs_ExactShareOfSharedLabs_OneFinding()
    {
        var facts = WatchFacts.Of(LecturesAndLabs(3), W1);

        Assert.Empty(facts.Narrowings);
        var finding = Assert.Single(facts.InsideExposures);
        Assert.Equal(new PartKey("CIVL 311", Lecture), finding.Needy);
        Assert.Equal(new PartKey("CIVL 311", Lab), finding.Offered);
        Assert.Equal(Of("CIVL 311", "101"), finding.GroupIds);
        Assert.Equal(Of("CIVL 311", "L1", "L2", "L3"), finding.OptionIds);
        Assert.Equal(Of("CIVL 311", "102"), finding.OutsiderIds);
        Assert.Equal(3, finding.TrappedPairs.Count);
    }

    /// <summary>With slack (101 fits four labs) nothing is trapped.</summary>
    [Fact]
    public void TwoLecturesSixLabs_Slack_NoFinding()
    {
        var facts = WatchFacts.Of(LecturesAndLabs(4), W1);

        Assert.Empty(facts.Narrowings);
        Assert.Empty(facts.InsideExposures);
    }

    /// <summary>When 101 fits too few labs the pair is narrowed, and a narrowed pair has no inside exposure.</summary>
    [Fact]
    public void TwoLecturesSixLabs_Narrowed_NoInsideExposure()
    {
        var facts = WatchFacts.Of(LecturesAndLabs(2), W1);

        Assert.Single(facts.Narrowings);
        Assert.Empty(facts.InsideExposures);
    }

    /// <summary>
    /// The GEOE-Y3 shape. L6 is stranded at the start (it clashes with both lectures); 101 fits L1 to L3, 102 fits L3
    /// to L5. A spot that moves L6 to a time only 102 fits adds a seat, not demand, and so makes no inside exposure.
    /// </summary>
    [Fact]
    public void AStrandedLabMovedToAUsableTime_HasNoInsideExposureHarm()
    {
        // 101 Monday 9-10, 102 Monday 9:30-10:30. L1, L2 clash with 102 only; L4, L5 with 101 only; L3 with neither.
        AccessInputs Timetable(double l6Start) => Inputs(
        [
            S("GEOE 200", "101", Lecture, At(0, 9, 10)), S("GEOE 200", "102", Lecture, At(0, 9.5, 10.5)),
            S("GEOE 200", "L1", Lab, At(0, 10, 11)), S("GEOE 200", "L2", Lab, At(0, 10, 11)),
            S("GEOE 200", "L3", Lab, At(2, 9, 10)),
            S("GEOE 200", "L4", Lab, At(0, 8, 9.5)), S("GEOE 200", "L5", Lab, At(0, 8, 9.5)),
            S("GEOE 200", "L6", Lab, At(0, l6Start, l6Start + 1)),
        ], [Crs("GEOE 200", Lecture, Lab)]);
        var inputs = Timetable(9.5);
        var route = Declare(inputs, [W1], "GEOE 200 L6");
        SameIds(route.FactsAtStart(W1).StrandedIds, "GEOE 200 L6");
        Assert.Empty(route.FactsAtStart(W1).InsideExposures);

        var verdict = Judge(route, inputs, SpotFor(inputs, "GEOE 200 L6", 0, 0, 8.5));

        Assert.Empty(verdict.Harms);
        Assert.Equal(SpotRank.Solved, verdict.Rank);
    }

    /// <summary>
    /// A spot that traps a pairing: 101 fits labs L1 to L4 of six (slack), and moving L4 onto a time that clashes
    /// with 101 leaves it exactly its share of three while 102 still fits all six. The inside exposure is only a quiet
    /// note: the spot is not blamed for it (no harm), and the finding is in the spot's facts.
    /// </summary>
    [Fact]
    public void ASpotThatCreatesATrap_IsNotHarm_ButTheFindingIsInTheFacts()
    {
        // L5, L6 are 1.5 hours, so L4 (2 hours) trades places with neither of them.
        var inputs = Inputs(
        [
            S("CIVL 311", "101", Lecture, At(0, 9, 10)), S("CIVL 311", "102", Lecture, At(2, 9, 10)),
            S("CIVL 311", "L1", Lab, At(1, 9, 11)), S("CIVL 311", "L2", Lab, At(1, 9, 11)),
            S("CIVL 311", "L3", Lab, At(1, 9, 11)), S("CIVL 311", "L4", Lab, At(1, 9, 11)),
            S("CIVL 311", "L5", Lab, At(0, 9, 10.5)), S("CIVL 311", "L6", Lab, At(0, 9, 10.5)),
        ], [Crs("CIVL 311", Lecture, Lab)]);
        Assert.Empty(WatchFacts.Of(inputs, W1).InsideExposures);
        var route = Declare(inputs, [W1], "CIVL 311 L4");

        var verdict = Judge(route, inputs, SpotFor(inputs, "CIVL 311 L4", 0, 0, 9));

        Assert.Empty(verdict.Harms);
        var moved = Inputs(
        [
            S("CIVL 311", "101", Lecture, At(0, 9, 10)), S("CIVL 311", "102", Lecture, At(2, 9, 10)),
            S("CIVL 311", "L1", Lab, At(1, 9, 11)), S("CIVL 311", "L2", Lab, At(1, 9, 11)),
            S("CIVL 311", "L3", Lab, At(1, 9, 11)), S("CIVL 311", "L4", Lab, At(0, 9, 11)),
            S("CIVL 311", "L5", Lab, At(0, 9, 10.5)), S("CIVL 311", "L6", Lab, At(0, 9, 10.5)),
        ], [Crs("CIVL 311", Lecture, Lab)]);
        var finding = Assert.Single(WatchFacts.Of(moved, W1).InsideExposures);
        Assert.Equal(Of("CIVL 311", "101"), finding.GroupIds);
        Assert.Equal(Of("CIVL 311", "L1", "L2", "L3"), finding.OptionIds);
        Assert.Equal(Of("CIVL 311", "102"), finding.OutsiderIds);
    }

    /// <summary>
    /// The inside exposure is a quiet note: the watch has no problem for it, though the finding is in its facts.
    /// </summary>
    [Fact]
    public void Problems_InsideExposure_IsNotAProblem_ButTheFindingIsInTheFacts()
    {
        var inputs = LecturesAndLabs(3);

        Assert.Empty(WatchProblems.Of(inputs, W1));
        Assert.Single(WatchFacts.Of(inputs, W1).InsideExposures);
    }

    /// <summary>An inside exposure is never harm: neither a new one nor one the start did not have.</summary>
    [Fact]
    public void WatchHarm_AnInsideExposure_IsNeverHarm()
    {
        var trapped = WatchFacts.Of(LecturesAndLabs(3), W1);
        var clean = WatchFacts.Of(LecturesAndLabs(4), W1);
        var narrowed = WatchFacts.Of(LecturesAndLabs(2), W1);

        Assert.Empty(WatchHarm.Since(trapped, trapped));
        Assert.Empty(WatchHarm.Since(trapped, clean));
        Assert.Empty(WatchHarm.Since(clean, trapped));
        Assert.Empty(WatchHarm.New(clean, trapped, trapped));
        Assert.Empty(WatchHarm.New(clean, clean, trapped));
        Assert.Empty(WatchHarm.Since(narrowed, trapped));
    }

    // ---- Inside exposures as notes on a spot's verdict ----

    /// <summary>The watch W1 with "Students choose their own sections" ticked.</summary>
    private static readonly AccessWatch W1Ticked = new("W1", false, StudentsChoose: true);

    /// <summary>
    /// CIVL 311 with lectures 101 (Monday 9-10) and 102 (Wednesday 9-10) and six labs. L1 to L3 sit on Tuesday 9-11, which
    /// both lectures fit. L5 and L6 are Monday 9-10:30 and clash with 101 only. L4 is the lab being
    /// moved: on Tuesday 9-11 (<paramref name="l4Clashes101"/> false) 101 fits L1 to L4, four of six (slack); on Monday
    /// 9-11 (true) it clashes with 101, so 101 fits L1 to L3, exactly its fair share of three, and 102 fits all six.
    /// </summary>
    private static AccessInputs ThreeOfSix(bool l4Clashes101) => Inputs(
    [
        S("CIVL 311", "101", Lecture, At(0, 9, 10)), S("CIVL 311", "102", Lecture, At(2, 9, 10)),
        S("CIVL 311", "L1", Lab, At(1, 9, 11)), S("CIVL 311", "L2", Lab, At(1, 9, 11)),
        S("CIVL 311", "L3", Lab, At(1, 9, 11)), S("CIVL 311", "L4", Lab, l4Clashes101 ? At(0, 9, 11) : At(1, 9, 11)),
        S("CIVL 311", "L5", Lab, At(0, 9, 10.5)), S("CIVL 311", "L6", Lab, At(0, 9, 10.5)),
    ], [Crs("CIVL 311", Lecture, Lab)]);

    /// <summary>
    /// (a) Worked by hand. Now: 101 fits L1 to L4 (four of six labs, slack), no inside exposure. The spot moves L4 to
    /// Monday 9, where it clashes with 101: 101 then fits L1 to L3, exactly its share of three, all open to 102. So the
    /// ticked watch's verdict carries exactly one inside note: SectionIds [L1, L2, L3] (what 101 depends on), NeededByIds
    /// [101], OpenToIds [102]. Notes never change the rank: the rank is the harm's alone. A ticked watch also gets a
    /// typical signup, which the trap worsens (RegistrationRisk), so the spot is OneMoreMove, where the unticked watch
    /// (no signup, no note) is Solved.
    /// </summary>
    [Fact]
    public void ASpotThatCreatesTheShape_CarriesOneInsideNote_AndTheRankIsUnchanged()
    {
        var inputs = ThreeOfSix(false);
        Assert.Empty(WatchFacts.Of(inputs, W1Ticked).InsideExposures);

        var verdict = Judge(Declare(inputs, [W1Ticked], "CIVL 311 L4"), inputs, SpotFor(inputs, "CIVL 311 L4", 0, 0, 9));
        var unticked = Judge(Declare(inputs, [W1], "CIVL 311 L4"), inputs, SpotFor(inputs, "CIVL 311 L4", 0, 0, 9));

        var note = Assert.Single(verdict.NoteList);
        Assert.True(note.Inside);
        Assert.Equal("W1", note.WatchId);
        Assert.Equal("CIVL 311", note.CourseId);
        Assert.Equal(Lab, note.ComponentTypeId);
        Assert.Equal(Of("CIVL 311", "L1", "L2", "L3"), note.SectionIds);
        Assert.Equal(Of("CIVL 311", "101"), note.NeededByIds);
        Assert.Equal(Of("CIVL 311", "102"), note.OpenToIds);
        Assert.Empty(note.ExposedToWatchIds);
        Assert.False(note.BySeats);
        Assert.False(note.ExposedToOutsideStudents);
        // The rank comes from the harm alone (the same spot is Solved with the box unticked, where there is no
        // typical signup to worsen): the ticked watch's one harm is the typical signup's, and one further move puts it right.
        Assert.Equal(HarmKind.RegistrationRisk, Assert.Single(verdict.Harms).Kind);
        Assert.Equal(SpotRank.Solved, unticked.Rank);
        Assert.Equal(SpotRank.OneMoreMove, verdict.Rank);
    }

    /// <summary>(b) The same spot for the unticked watch: students do not choose their own sections, so no note.</summary>
    [Fact]
    public void TheSameSpot_ForAnUntickedWatch_CarriesNoNote()
    {
        var inputs = ThreeOfSix(false);

        var verdict = Judge(Declare(inputs, [W1], "CIVL 311 L4"), inputs, SpotFor(inputs, "CIVL 311 L4", 0, 0, 9));

        Assert.Empty(verdict.NoteList);
    }

    /// <summary>
    /// (c) Now: L4 sits on Monday 9-11 and 101 has the inside exposure (L1 to L3). Moving L5 to Monday 9:30 still clashes
    /// with 101, so the exposure is exactly as it was: no note. Moving L5 to Thursday 9 lets 101 fit L5 too (four of
    /// six, slack): the exposure is removed, so again no note.
    /// </summary>
    [Theory]
    [InlineData(0, 9.5)]
    [InlineData(3, 9.0)]
    public void ASpotThatKeepsOrRemovesAnInsideExposure_CarriesNoInsideNote(int day, double start)
    {
        var inputs = ThreeOfSix(true);
        Assert.Single(WatchFacts.Of(inputs, W1Ticked).InsideExposures);

        var verdict = Judge(Declare(inputs, [W1Ticked], "CIVL 311 L5"), inputs, SpotFor(inputs, "CIVL 311 L5", 0, day, start));

        Assert.DoesNotContain(verdict.NoteList, n => n.Inside);
    }

    /// <summary>
    /// The note's identity covers its two new lists: notes that differ only in who needs or who shares are different
    /// notes, and a null list equals an empty one.
    /// </summary>
    [Fact]
    public void SameNoteAs_ComparesNeededByAndOpenTo_NullEqualsEmpty()
    {
        var a = new ExposureFinding("W1", "C", null, ["S1"], [], false, false, ["A"], ["B"]);

        Assert.True(a.SameNoteAs(a with { }));
        Assert.False(a.SameNoteAs(a with { NeededByIds = ["Z"] }));
        Assert.False(a.SameNoteAs(a with { OpenToIds = null }));
        Assert.True((a with { NeededByIds = null, OpenToIds = null }).SameAs(a with { NeededByIds = [], OpenToIds = [] }));
        Assert.False((a with { NeededByIds = null, OpenToIds = null }).Inside);
    }
}
