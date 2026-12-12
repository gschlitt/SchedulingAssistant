using TermPoint.Models;
using TermPoint.Services.Access;
using TermPoint.Services.Access.Guidance;
using Xunit;
using static TermPoint.Tests.AccessTestKit;
using static TermPoint.Tests.GuidanceKit;

namespace TermPoint.Tests;

/// <summary>
/// The outside-the-watch Exposure risk note (<see cref="OutsideExposureFinder"/>): the MTRL shape, the no-other-option case,
/// the seat rule with caps and overage, watches that cannot be checked, and a deterministic order.
/// </summary>
public sealed class GuidanceOutsideExposureTests
{
    private static Section S(string course, string code, string type, IEnumerable<SectionDaySchedule>? meetings, params string[] tags) =>
        Sec(course, code, type, meetings, null, tags);

    /// <summary>Flattens findings to one comparable line each.</summary>
    private static string[] Flat(IEnumerable<ExposureFinding> findings) => findings
        .Select(f => $"{f.WatchId}|{f.CourseId}|{f.ComponentTypeId}|{string.Join(",", f.SectionIds)}|{string.Join(",", f.ExposedToWatchIds)}|{f.BySeats}")
        .ToArray();

    /// <summary>
    /// The MTRL shape. Course X has lectures 101 (Tuesday) and 102 (Monday). Watch A also takes Y, whose only section
    /// meets Monday with 102, so A can use 101 only. Watch B takes X alone and can use both. With
    /// <paramref name="bAlsoClashesWith102"/> B also takes Z, which meets Monday too, so B can use 101 only.
    /// </summary>
    private static (AccessInputs Inputs, AccessWatch[] Watches) Mtrl(
        bool aHasY = true, bool bAlsoClashesWith102 = false, bool reverseSections = false)
    {
        var sections = new List<Section>
        {
            S("X", "101", Lecture, At(1, 9, 10), "A", "B"),
            S("X", "102", Lecture, At(0, 9, 10), "A", "B"),
        };
        if (aHasY) sections.Add(S("Y", "1", Lecture, At(0, 9, 10), "A"));
        if (bAlsoClashesWith102) sections.Add(S("Z", "1", Lecture, At(0, 9, 10), "B"));
        if (reverseSections) sections.Reverse();
        var inputs = Inputs(sections, [Crs("X", Lecture), Crs("Y", Lecture), Crs("Z", Lecture)]);
        return (inputs, [Watch("A"), Watch("B")]);
    }

    /// <summary>A can use only 101, B can use both: A depends on 101 and B's students could take it. None on B.</summary>
    [Fact]
    public void AWatchThatCanUseOnlyOneSection_IsExposedToAWatchWithOtherOptions()
    {
        var (inputs, watches) = Mtrl();

        var finding = Assert.Single(OutsideExposureFinder.Find(inputs, watches));

        Assert.Equal("A", finding.WatchId);
        Assert.Equal("X", finding.CourseId);
        Assert.Null(finding.ComponentTypeId);
        Assert.Equal(["X 101"], finding.SectionIds);
        Assert.Equal(["B"], finding.ExposedToWatchIds);
        Assert.False(finding.BySeats);
    }

    /// <summary>When B can use only 101 too, B has no other option: no note.</summary>
    [Fact]
    public void NoNote_WhenTheOtherWatchHasNoOtherOption()
    {
        var (inputs, watches) = Mtrl(bAlsoClashesWith102: true);

        Assert.Empty(OutsideExposureFinder.Find(inputs, watches));
    }

    /// <summary>A watch with two usable lectures and no size does not depend on either.</summary>
    [Fact]
    public void NoNote_WhenTheWatchHasTwoUsableSectionsAndNoSize()
    {
        var (inputs, watches) = Mtrl(aHasY: false);

        Assert.Empty(OutsideExposureFinder.Find(inputs, watches));
    }

    /// <summary>Timetable for the seat rule: watch A's usable labs are LB1 and LB2, watch B can also use LB3.</summary>
    private static AccessInputs Labs(int cap1, int cap2, int overagePercent, int? defaultCapacity = null, bool capped = true)
    {
        Section Lab_(string code, int? cap, params string[] tags)
        {
            var s = S("L", code, Lab, At(Array.IndexOf(new[] { "LB1", "LB2", "LB3" }, code), 9, 10), tags);
            s.Capacity = capped ? cap : null;
            return s;
        }
        var sections = new List<Section>
        {
            S("L", "LEC", Lecture, At(4, 9, 10), "A", "B"),
            Lab_("LB1", cap1, "A", "B"), Lab_("LB2", cap2, "A", "B"), Lab_("LB3", 20, "B"),
        };
        return new AccessInputs(sections, new Dictionary<string, Course> { ["L"] = Crs("L", Lecture, Lab) }, Types(), true,
            new Dictionary<string, IReadOnlySet<string>>(), seatRules: new SeatRules(overagePercent, defaultCapacity));
    }

    private static AccessWatch[] SizedWatches(int students) => [new AccessWatch("A", false, true, students), Watch("B")];

    /// <summary>A has 30 students and its usable labs hold 15 + 15: exactly its share, so a seat note by seats.</summary>
    [Fact]
    public void Sized_ExactlyItsSeats_IsANoteBySeats()
    {
        var finding = Assert.Single(OutsideExposureFinder.Find(Labs(15, 15, 0), SizedWatches(30)));

        Assert.Equal("A", finding.WatchId);
        Assert.Equal(Lab, finding.ComponentTypeId);
        Assert.Equal(["L LB1", "L LB2"], finding.SectionIds);
        Assert.Equal(["B"], finding.ExposedToWatchIds);
        Assert.True(finding.BySeats);
    }

    /// <summary>With 40 seats for 30 students there is slack: no note.</summary>
    [Fact]
    public void Sized_WithSlack_IsNoNote() =>
        Assert.Empty(OutsideExposureFinder.Find(Labs(20, 20, 0), SizedWatches(30)));

    /// <summary>An overage that lifts the seats above the students (33 > 30) removes the note.</summary>
    [Fact]
    public void Sized_OverageMakesSlack_IsNoNote() =>
        Assert.Empty(OutsideExposureFinder.Find(Labs(15, 15, 10), SizedWatches(30)));

    /// <summary>A section with no cap of its own falls back to the default capacity, and that counts as a cap.</summary>
    [Fact]
    public void Sized_CapsComeFromTheDefaultCapacity()
    {
        var finding = Assert.Single(OutsideExposureFinder.Find(Labs(0, 0, 0, defaultCapacity: 15, capped: false), SizedWatches(30)));

        Assert.True(finding.BySeats);
    }

    /// <summary>A sized watch with an uncapped usable section uses the one-section rule: two usable labs, no note.</summary>
    [Fact]
    public void Sized_WithAnUncappedSection_UsesTheOneSectionRule() =>
        Assert.Empty(OutsideExposureFinder.Find(Labs(15, 15, 0, capped: false), SizedWatches(30)));

    /// <summary>A watch that cannot be checked or has no full slate gets no note and never causes one.</summary>
    [Fact]
    public void WatchesWithoutAFullSlateOrNotChecked_AreNeitherDependentNorExposed()
    {
        // A has no full slate: W1 meets Monday and Tuesday 9-10, clashing with both lectures. B can use 101 only.
        var noSlate = Inputs(
        [
            S("X", "101", Lecture, At(1, 9, 10), "A", "B"), S("X", "102", Lecture, At(0, 9, 10), "A", "B"),
            S("W", "1", Lecture, At([0, 1], 9, 10), "A"), S("Z", "1", Lecture, At(0, 9, 10), "B"),
        ], [Crs("X", Lecture), Crs("W", Lecture), Crs("Z", Lecture)]);
        Assert.Empty(OutsideExposureFinder.Find(noSlate, [Watch("A"), Watch("B")]));

        // B is not checked (course Q lacks its lab), so it neither gets a note nor exposes A.
        var (inputs, _) = Mtrl();
        var withQ = Inputs(inputs.Sections.Append(S("Q", "LEC", Lecture, At(2, 9, 10), "B")), 
            [Crs("X", Lecture), Crs("Y", Lecture), Crs("Q", Lecture, Lab)]);
        Assert.Equal(WatchStatus.Incomplete, WatchFacts.Of(withQ, Watch("B")).Status);
        Assert.Empty(OutsideExposureFinder.Find(withQ, [Watch("A"), Watch("B")]));
    }

    /// <summary>The same timetable in another section order gives the same findings, in the watches' given order.</summary>
    [Fact]
    public void TheOrderIsDeterministic()
    {
        var (inputs, watches) = Mtrl();
        var (shuffled, _) = Mtrl(reverseSections: true);

        Assert.Equal(Flat(OutsideExposureFinder.Find(inputs, watches)), Flat(OutsideExposureFinder.Find(shuffled, watches)));

        // Both watches depend on 101 when each is clashed out of 102 by a course of its own and a third watch C is free.
        var three = Inputs(
        [
            S("X", "101", Lecture, At(1, 9, 10), "A", "B", "C"), S("X", "102", Lecture, At(0, 9, 10), "A", "B", "C"),
            S("Y", "1", Lecture, At(0, 9, 10), "A"), S("Z", "1", Lecture, At(0, 9, 10), "B"),
        ], [Crs("X", Lecture), Crs("Y", Lecture), Crs("Z", Lecture)]);
        var forward = OutsideExposureFinder.Find(three, [Watch("A"), Watch("B"), Watch("C")]);
        var backward = OutsideExposureFinder.Find(three, [Watch("C"), Watch("B"), Watch("A")]);

        Assert.Equal(["A|X||X 101|C|False", "B|X||X 101|C|False"], Flat(forward));
        Assert.Equal(["B|X||X 101|C|False", "A|X||X 101|C|False"], Flat(backward));
    }
}
