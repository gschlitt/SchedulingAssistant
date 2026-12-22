using System.Text.Json;
using TermPoint.Models;
using TermPoint.Services.Access;
using TermPoint.Services.Access.Guidance;
using Xunit;
using static TermPoint.Tests.AccessTestKit;

namespace TermPoint.Tests;

/// <summary>
/// The seat check (<see cref="SeatCheck"/>): how many extra seats seat the students of sized watches, why a watch is
/// short, what watches fight over, outside students, which watches are not counted, and a canonical order. Each test
/// has a timetable small enough to work out by hand (the working is in its comment).
/// </summary>
public sealed class GuidanceSeatTests
{
    /// <summary>A section with a cap (null for none) and tags.</summary>
    private static Section S(string course, string code, string type, IEnumerable<SectionDaySchedule>? meetings, int? cap, params string[] tags)
    {
        var s = Sec(course, code, type, meetings, null, tags);
        s.Capacity = cap;
        return s;
    }

    /// <summary>Inputs with an overage and the given courses (each with the given components).</summary>
    private static AccessInputs In(IEnumerable<Section> sections, int overage, params Course[] courses) =>
        new(sections, courses.ToDictionary(c => c.Id), Types(), true, new Dictionary<string, IReadOnlySet<string>>(),
            seatRules: new SeatRules(overage));

    /// <summary>A watch with a number of students.</summary>
    private static AccessWatch W(string tag, int? students) => new(tag, false, true, students);

    private static WatchSeats Of(SeatFacts facts, string watch) => facts.Watches.Single(w => w.WatchId == watch);

    /// <summary>
    /// Stranded. Lecture L uncapped, Monday 9-10; tutorials T1, T2 (Tuesday, Wednesday) and T3 (Monday 9:30-10:30,
    /// which clashes with L), 24 seats each; 60 students. Usable tutorials T1 + T2 = 48 seats, so 60 - 48 = 12 short.
    /// The part's candidates (72 seats) are enough, so this is not "course smaller". The 12 outside students (72 - 60)
    /// go to T3, which has room. T3 is the stranded section.
    /// </summary>
    [Fact]
    public void Stranded_TheWatchIsShortByTheSeatsOfTheTutorialThatClashes()
    {
        var inputs = In(
        [
            S("X", "L", Lecture, At(0, 9, 10), null, "A"),
            S("X", "T1", Discussion, At(1, 9, 10), 24, "A"), S("X", "T2", Discussion, At(2, 9, 10), 24, "A"),
            S("X", "T3", Discussion, At(0, 9.5, 10.5), 24, "A"),
        ], 0, Crs("X", Lecture, Discussion));

        var facts = SeatCheck.Check(inputs, [W("A", 60)]);

        var a = Of(facts, "A");
        Assert.Equal(SeatStatus.Counted, a.Status);
        Assert.Equal(12, a.AloneShort, 6);
        Assert.Equal(ShortCause.Stranded, a.Cause);
        Assert.Equal(["X T3"], a.StrandedIds);
        var part = Assert.Single(a.CauseParts);
        Assert.Equal(new PartSeats("X", Discussion, 48, 60), part);
    }

    /// <summary>One lab holding 58 for 140 students: 140 - 58 = 82 short, and the part itself is too small.</summary>
    [Fact]
    public void CourseSmaller_TheOnlySectionHoldsFewerThanTheStudents()
    {
        var inputs = In([S("X", "1", Lecture, At(0, 9, 10), 58, "A")], 0, Crs("X", Lecture));

        var a = Of(SeatCheck.Check(inputs, [W("A", 140)]), "A");

        Assert.Equal(82, a.AloneShort, 6);
        Assert.Equal(ShortCause.CourseSmaller, a.Cause);
        Assert.Equal(new PartSeats("X", null, 58, 140), Assert.Single(a.CauseParts));
        Assert.Empty(a.StrandedIds);
    }

    /// <summary>
    /// Bottleneck. Lectures A (Monday, 10 seats) and B (Tuesday, 2); labs P (Monday, 10) and Q (Tuesday, 2). A clashes
    /// with P and B with Q, so the slates are (A,Q) and (B,P). 12 students: the lectures hold 12 and the labs hold 12, so
    /// no part is too small. With a students in (A,Q) the extras are max(0,a-10) + max(0,a-2) + max(0,10-a) + 0, which
    /// is 8 for every a from 2 to 10.
    /// </summary>
    [Fact]
    public void Bottleneck_NoPartIsTooSmallButTheSlatesMeetTheSmallSections()
    {
        var inputs = In(
        [
            S("X", "A", Lecture, At(0, 9, 10), 10, "T"), S("X", "B", Lecture, At(1, 9, 10), 2, "T"),
            S("X", "P", Lab, At(0, 9, 10), 10, "T"), S("X", "Q", Lab, At(1, 9, 10), 2, "T"),
        ], 0, Crs("X", Lecture, Lab));

        var a = Of(SeatCheck.Check(inputs, [W("T", 12)]), "T");

        Assert.Equal(8, a.AloneShort, 6);
        Assert.Equal(ShortCause.Bottleneck, a.Cause);
        Assert.Empty(a.CauseParts);
    }

    /// <summary>
    /// Shared. One section holds 10; watches A and B each have 6 students and only that section. Each fits alone (6 &lt;= 10),
    /// together 12 - 10 = 2 short, all of it from sharing; the section is named with both watches.
    /// </summary>
    [Fact]
    public void Shared_TwoWatchesThatEachFitButNotTogether()
    {
        var inputs = In([S("X", "1", Lecture, At(0, 9, 10), 10, "A", "B")], 0, Crs("X", Lecture));

        var facts = SeatCheck.Check(inputs, [W("B", 6), W("A", 6)]);

        Assert.Equal(0, Of(facts, "A").AloneShort, 6);
        Assert.Equal(0, Of(facts, "B").AloneShort, 6);
        var group = Assert.Single(facts.Groups);
        Assert.Equal("A", group.GroupId);
        Assert.Equal(["A", "B"], group.WatchIds);
        Assert.Equal(2, group.TogetherShort, 6);
        Assert.Equal(2, group.SharedShort, 6);
        var section = Assert.Single(group.ShortSections);
        Assert.Equal("X 1", section.SectionId);
        Assert.Equal(2, section.Extra, 6);
        Assert.Equal(["A", "B"], section.WatchIds);
        Assert.Equal("A", Of(facts, "B").GroupId);
    }

    /// <summary>The seats floor: cap 25 with 10% overage is 27 seats (27.5 rounded down).</summary>
    [Fact]
    public void Seats_AreTheCapRaisedByTheOverageAndFloored()
    {
        var inputs = In([S("X", "1", Lecture, At(0, 9, 10), 25, "A")], 10, Crs("X", Lecture));

        Assert.Equal(27, inputs.SeatsOf(inputs.Sections[0]));
        var uncapped = In([S("X", "1", Lecture, At(0, 9, 10), null, "A")], 10, Crs("X", Lecture));
        Assert.Null(uncapped.SeatsOf(uncapped.Sections[0]));
    }

    /// <summary>Cap 25 (27 seats with 10% overage): 27 students fit, 29 are 2 short, and with no overage 27 are 2 short.</summary>
    [Fact]
    public void Overage_ClearsAShortageUnderTheOveragePercent()
    {
        Section[] One() => [S("X", "1", Lecture, At(0, 9, 10), 25, "A")];

        Assert.Equal(0, Of(SeatCheck.Check(In(One(), 10, Crs("X", Lecture)), [W("A", 27)]), "A").AloneShort, 6);
        Assert.Equal(2, Of(SeatCheck.Check(In(One(), 10, Crs("X", Lecture)), [W("A", 29)]), "A").AloneShort, 6);
        Assert.Equal(2, Of(SeatCheck.Check(In(One(), 0, Crs("X", Lecture)), [W("A", 27)]), "A").AloneShort, 6);
    }

    /// <summary>A section with no cap holds anyone: 100 students, one section with 5 and one with no cap, no shortage.</summary>
    [Fact]
    public void AnUncappedSection_IsNeverShort()
    {
        var inputs = In(
        [
            S("X", "1", Lecture, At(0, 9, 10), 5, "A"), S("X", "2", Lecture, At(1, 9, 10), null, "A"),
        ], 0, Crs("X", Lecture));

        var facts = SeatCheck.Check(inputs, [W("A", 100)]);

        Assert.Equal(0, Of(facts, "A").AloneShort, 6);
        Assert.Empty(facts.Outside);
    }

    /// <summary>A sized watch none of whose sections has a cap is NoCaps and is not in any group.</summary>
    [Fact]
    public void AWatchWithNoCappedSection_IsNoCaps()
    {
        var inputs = In([S("X", "1", Lecture, At(0, 9, 10), null, "A")], 0, Crs("X", Lecture));

        var facts = SeatCheck.Check(inputs, [W("A", 30), W("B", null)]);

        var a = Assert.Single(facts.Watches);
        Assert.Equal(SeatStatus.NoCaps, a.Status);
        Assert.Null(a.GroupId);
        Assert.Empty(facts.Groups);
    }

    /// <summary>
    /// Outside students. One part of two sections with 50 seats each (caps 100) and a watch of 60: 100 - 60 = 40 outside
    /// students, who may take either section. No shortage (60 + 40 = 100).
    /// </summary>
    [Fact]
    public void OutsideStudents_AreThePartsCapsLessTheWatchesStudents()
    {
        var inputs = In(
        [
            S("X", "1", Lecture, At(0, 9, 10), 50, "A"), S("X", "2", Lecture, At(1, 9, 10), 50, "A"),
        ], 0, Crs("X", Lecture));

        var facts = SeatCheck.Check(inputs, [W("A", 60)]);

        var outside = Assert.Single(facts.Outside);
        Assert.Equal("X", outside.CourseId);
        Assert.Equal(40, outside.Students);
        Assert.Equal(["X 1", "X 2"], outside.SectionIds);
        Assert.Equal(0, Of(facts, "A").AloneShort, 6);
    }

    /// <summary>
    /// A watch tagged on only some sections of a part leaves the outside students room in the others. Sections of 50,
    /// 50 and 50 seats; the watch (60 students) uses the first two. Outside 150 - 60 = 90: 50 in the third section and
    /// 40 in the other two beside the watch. Everyone fits exactly, so no shortage.
    /// </summary>
    [Fact]
    public void OutsideStudents_FindRoomInSectionsTheWatchDoesNotUse()
    {
        var inputs = In(
        [
            S("X", "1", Lecture, At(0, 9, 10), 50, "A"), S("X", "2", Lecture, At(1, 9, 10), 50, "A"),
            S("X", "3", Lecture, At(2, 9, 10), 50),
        ], 0, Crs("X", Lecture));

        var facts = SeatCheck.Check(inputs, [W("A", 60)]);

        Assert.Equal(90, Assert.Single(facts.Outside).Students);
        Assert.Equal(0, Of(facts, "A").AloneShort, 6);
        Assert.Null(Of(facts, "A").Cause);
    }

    /// <summary>
    /// Outside students never make a watch short on its own: the part's outside students are its caps less the watch's
    /// students, so they fill exactly the seats the watch leaves. Sections hold 6 and 4 (10 in all). With 8 students the
    /// watch fits and the 2 outside students take what is left. With 11 students the watch is 11 - 10 = 1 short, and the
    /// cause is the part being too small, never the outside students.
    /// </summary>
    [Fact]
    public void OutsideStudents_AreNeverTheCauseOfAShortageOnItsOwn()
    {
        Section[] Two() =>
        [
            S("X", "1", Lecture, At(0, 9, 10), 6, "A"), S("X", "2", Lecture, At(1, 9, 10), 4, "A"),
        ];

        var fits = Of(SeatCheck.Check(In(Two(), 0, Crs("X", Lecture)), [W("A", 8)]), "A");
        var tooMany = Of(SeatCheck.Check(In(Two(), 0, Crs("X", Lecture)), [W("A", 11)]), "A");

        Assert.Equal(0, fits.AloneShort, 6);
        Assert.Equal(1, tooMany.AloneShort, 6);
        Assert.Equal(ShortCause.CourseSmaller, tooMany.Cause);
    }

    /// <summary>
    /// Watches that are not counted. A has no full slate (its two courses meet at the same time), C is incomplete (course Q
    /// needs a lab it lacks). D has four full slates and is counted all the same: there is no limit on slates. Their
    /// statuses say why. B is counted with 3 students on course X (10 seats): A's 4 students are not subtracted, so X has 10 - 3 = 7 outside
    /// students.
    /// </summary>
    [Fact]
    public void NotCounted_NoFullSlate_Incomplete_ManySlatesAreCounted()
    {
        var inputs = In(
        [
            S("X", "1", Lecture, At(0, 9, 10), 10, "A", "B"),
            S("Y", "1", Lecture, At(0, 9, 10), 10, "A"),
            S("Q", "1", Lecture, At(1, 9, 10), 10, "C"),
            S("M", "1", Lecture, At(2, 9, 10), 10, "D"), S("M", "2", Lecture, At(3, 9, 10), 10, "D"),
            S("N", "1", Lecture, At(2, 11, 12), 10, "D"), S("N", "2", Lecture, At(3, 11, 12), 10, "D"),
        ], 0, Crs("X", Lecture), Crs("Y", Lecture), Crs("Q", Lecture, Lab), Crs("M", Lecture), Crs("N", Lecture));
        var watches = new[] { W("A", 4), W("B", 3), W("C", 2), W("D", 1) };

        var facts = SeatCheck.Check(inputs, watches);

        Assert.Equal(SeatStatus.NoFullSlate, Of(facts, "A").Status);
        Assert.Equal(SeatStatus.Counted, Of(facts, "B").Status);
        Assert.Equal(SeatStatus.NotChecked, Of(facts, "C").Status);
        Assert.Equal(SeatStatus.Counted, Of(facts, "D").Status);
        Assert.Equal(7, facts.Outside.Single(o => o.CourseId == "X").Students);
        Assert.Equal(["A", "B", "C", "D"], facts.Watches.Select(w => w.WatchId));
        Assert.All(facts.Watches.Where(w => w.Status is SeatStatus.NoFullSlate or SeatStatus.NotChecked), w => Assert.Null(w.GroupId));
    }

    /// <summary>The same timetable with sections and watches in other orders gives the same facts, field by field.</summary>
    [Fact]
    public void TheFactsDoNotDependOnTheOrderOfSectionsAndWatches()
    {
        List<Section> Timetable() =>
        [
            S("X", "A", Lecture, At(0, 9, 10), 10, "T"), S("X", "B", Lecture, At(1, 9, 10), 2, "T"),
            S("X", "P", Lab, At(0, 9, 10), 10, "T"), S("X", "Q", Lab, At(1, 9, 10), 2, "T"),
            S("Y", "1", Lecture, At(2, 9, 10), 10, "U", "V"), S("Y", "2", Lecture, At(3, 9, 10), 3, "V"),
            S("Z", "1", Lecture, At(4, 9, 10), 9),
        ];
        AccessWatch[] Watches() => [W("T", 12), W("U", 6), W("V", 6)];
        var courses = new[] { Crs("X", Lecture, Lab), Crs("Y", Lecture), Crs("Z", Lecture) };

        var expected = JsonSerializer.Serialize(SeatCheck.Check(In(Timetable(), 10, courses), Watches()));

        var rng = new Random(7);
        for (int i = 0; i < 6; i++)
        {
            var sections = Timetable().OrderBy(_ => rng.Next()).ToList();
            var watches = Watches().OrderBy(_ => rng.Next()).ToArray();
            var shuffledCourses = courses.OrderBy(_ => rng.Next()).ToArray();
            Assert.Equal(expected, JsonSerializer.Serialize(SeatCheck.Check(In(sections, 10, shuffledCourses), watches)));
        }
    }

    /// <summary>The solver finds a known optimum: minimise x + y subject to x + y &gt;= 3 and x &lt;= 1 is 3.</summary>
    [Fact]
    public void TheSolver_FindsAKnownOptimum()
    {
        var lp = new LpModel();
        int x = lp.AddColumn(1, 0, 1), y = lp.AddColumn(1, 0, double.PositiveInfinity);
        lp.AddRow(3, double.PositiveInfinity, [(x, 1.0), (y, 1.0)]);

        var solution = SeatSolver.Solve(lp, maximize: false);

        Assert.NotNull(solution);
        Assert.True(solution!.Optimal);
        Assert.Equal(3, solution.Objective, 6);
    }

    /// <summary>
    /// Exposure to outside students. The watch (30 students) uses labs of 15 + 15; a third lab (20, not tagged) is in the
    /// part, so there are 50 - 30 = 20 outside students who may take it or the watch's labs. The watch depends on its
    /// labs by seats, so the finding says it is exposed to outside students (no other watch is).
    /// </summary>
    [Fact]
    public void Exposure_ADependentWatchIsExposedToOutsideStudents()
    {
        AccessInputs Labs(int cap) => In(
        [
            S("L", "LEC", Lecture, At(4, 9, 10), null, "A"),
            S("L", "LB1", Lab, At(0, 9, 10), cap, "A"), S("L", "LB2", Lab, At(1, 9, 10), cap, "A"),
            S("L", "LB3", Lab, At(2, 9, 10), 20),
        ], 0, Crs("L", Lecture, Lab));

        var tight = Assert.Single(OutsideExposureFinder.Find(Labs(15), [W("A", 30)]));
        Assert.True(tight.BySeats);
        Assert.True(tight.ExposedToOutsideStudents);
        Assert.Empty(tight.ExposedToWatchIds);
        Assert.Equal(["L LB1", "L LB2"], tight.SectionIds);

        Assert.Empty(OutsideExposureFinder.Find(Labs(20), [W("A", 30)]));
    }

    /// <summary>
    /// Most seated (<see cref="SeatCheck.MostSeated"/>), the stranded case above: only T1 and T2 (48 seats) can be used,
    /// so at most 48 of 60 are seated.
    /// </summary>
    [Fact]
    public void MostSeated_Stranded_SeatsOnlyWhatTheUsableTutorialsHold()
    {
        var inputs = In(
        [
            S("X", "L", Lecture, At(0, 9, 10), null, "A"),
            S("X", "T1", Discussion, At(1, 9, 10), 24, "A"), S("X", "T2", Discussion, At(2, 9, 10), 24, "A"),
            S("X", "T3", Discussion, At(0, 9.5, 10.5), 24, "A"),
        ], 0, Crs("X", Lecture, Discussion));

        Assert.Equal(new WatchSeated("A", 60, 48, SeatStatus.Counted), Assert.Single(SeatCheck.MostSeated(inputs, [W("A", 60)])));
    }

    /// <summary>
    /// Why this is not the extra seats: three parts of 10 seats each, 12 students. Two students are short in every
    /// part, so 6 extra seats are needed, but 10 students can be seated.
    /// </summary>
    [Fact]
    public void MostSeated_CountsStudents_NotExtraSeats()
    {
        var inputs = In(
        [
            S("X", "L", Lecture, At(0, 9, 10), 10, "A"), S("X", "B", Lab, At(1, 9, 10), 10, "A"),
            S("X", "D", Discussion, At(2, 9, 10), 10, "A"),
        ], 0, Crs("X", Lecture, Lab, Discussion));

        Assert.Equal(6, Of(SeatCheck.Check(inputs, [W("A", 12)]), "A").AloneShort, 6);
        Assert.Equal(10, Assert.Single(SeatCheck.MostSeated(inputs, [W("A", 12)])).Seated);
    }

    /// <summary>
    /// The bottleneck above: slates (A,Q) and (B,P) each hold 2 (Q and B hold 2), so at most 4 of 12, though every part
    /// holds 12.
    /// </summary>
    [Fact]
    public void MostSeated_Bottleneck_IsLimitedByTheSlates()
    {
        var inputs = In(
        [
            S("X", "A", Lecture, At(0, 9, 10), 10, "T"), S("X", "B", Lecture, At(1, 9, 10), 2, "T"),
            S("X", "P", Lab, At(0, 9, 10), 10, "T"), S("X", "Q", Lab, At(1, 9, 10), 2, "T"),
        ], 0, Crs("X", Lecture, Lab));

        Assert.Equal(4, Assert.Single(SeatCheck.MostSeated(inputs, [W("T", 12)])).Seated);
    }

    /// <summary>
    /// Everyone fits; two watches sharing one section of 10 each seat all 6 alone (the figure is per watch: together
    /// they would be 2 short); overage adds seats; a watch without a size gets no entry.
    /// </summary>
    [Fact]
    public void MostSeated_EachWatchAlone_WithOverage_AndOnlySizedWatches()
    {
        var inputs = In([S("X", "1", Lecture, At(0, 9, 10), 10, "A", "B", "C")], 0, Crs("X", Lecture));
        var seated = SeatCheck.MostSeated(inputs, [W("B", 6), W("A", 6), W("C", null)]);
        Assert.Equal([new WatchSeated("A", 6, 6, SeatStatus.Counted), new WatchSeated("B", 6, 6, SeatStatus.Counted)], seated);

        var over = In([S("X", "1", Lecture, At(0, 9, 10), 10, "A")], 20, Crs("X", Lecture));
        Assert.Equal(12, Assert.Single(SeatCheck.MostSeated(over, [W("A", 15)])).Seated);
    }

    /// <summary>A watch whose lecture and lab always clash has no full slate: none seated. No caps at all: not worked out.</summary>
    [Fact]
    public void MostSeated_NoFullSlateSeatsNone_AndNoCapsSaysNothing()
    {
        var clash = In([S("X", "L", Lecture, At(0, 9, 10), 10, "A"), S("X", "B", Lab, At(0, 9, 10), 10, "A")], 0, Crs("X", Lecture, Lab));
        Assert.Equal(new WatchSeated("A", 5, 0, SeatStatus.NoFullSlate), Assert.Single(SeatCheck.MostSeated(clash, [W("A", 5)])));

        var uncapped = In([S("X", "1", Lecture, At(0, 9, 10), null, "A")], 0, Crs("X", Lecture));
        Assert.Equal(new WatchSeated("A", 5, null, SeatStatus.NoCaps), Assert.Single(SeatCheck.MostSeated(uncapped, [W("A", 5)])));
    }
}
