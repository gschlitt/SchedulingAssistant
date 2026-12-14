using System.Text.RegularExpressions;
using TermPoint.Data;
using TermPoint.Models;
using TermPoint.Services;
using TermPoint.Services.Access;
using TermPoint.Services.Access.Guidance;
using Xunit;
using Xunit.Abstractions;
using static TermPoint.Tests.AccessTestKit;
using static TermPoint.Tests.GuidanceKit;

namespace TermPoint.Tests;

/// <summary>
/// The spot-verdicts step of the access guidance engine: the spots a meeting can go to (<see cref="Placements"/>),
/// laying one over a timetable (<see cref="Spot.ApplyTo"/>), new clashes, the ranks the hand-built cases do not
/// reach, the shared cache, and, on seeded random timetables, that every verdict is true (it passes
/// <see cref="VerdictCheck"/> and its rank fits its facts).
/// </summary>
public sealed class GuidanceSpotTests(ITestOutputHelper output)
{
    private static readonly AccessWatch W1 = Watch("W1");
    private static readonly AccessWatch W2 = Watch("W2");

    /// <summary>A section tagged with the comma-separated tags (W1 unless said), at an optional campus.</summary>
    private static Section S(string course, string code, string type, IEnumerable<SectionDaySchedule>? meetings,
        string tags = "W1", string? campus = null) =>
        Sec(course, code, type, meetings, campus, tags.Length == 0 ? [] : tags.Split(','));

    /// <summary>A section of a one-component course, tagged W1 unless said.</summary>
    private static Section L(string course, IEnumerable<SectionDaySchedule>? meetings, string tags = "W1") =>
        S(course, "1", Lecture, meetings, tags);

    /// <summary>The id of <see cref="L"/>'s section.</summary>
    private static string Id(string course) => course + " 1";

    /// <summary>A grid of weekdays with the given legal starts per block length.</summary>
    private static PlacementGrid Grid(params (double Length, int[] Starts)[] legal) =>
        PlacementGrid.Weekdays(legal.Select(l => new LegalStartTime { BlockLength = l.Length, StartTimes = l.Starts.ToList() }).ToList());

    /// <summary>The timetable with sections' meetings replaced by copies (as a drop would), over the inputs' proposal.</summary>
    private static AccessInputs WithMoved(AccessInputs inputs, params (string Id, SectionDaySchedule[] Meetings)[] moves)
    {
        var copies = moves.Select(m =>
        {
            var copy = inputs.Sections.Single(s => s.Id == m.Id).Clone();
            copy.Schedule = m.Meetings.ToList();
            return copy;
        }).ToList();
        return inputs.With(new Proposal(inputs.Proposal.UpsertedSections.Concat(copies), inputs.Proposal.RemovedSectionIds));
    }

    // ---- Placements ----

    /// <summary>A single meeting gets every weekday at every legal start of its length but its own, by day then start.</summary>
    [Fact]
    public void Placements_ASingleMeeting_GetsEveryDayAndLegalStartButItsOwn()
    {
        var section = L("AA 101", At(1, 9, 10));

        var spots = Placements.Of(section, 0, moveAlone: false, Legal());

        Assert.Equal(5 * 19 - 1, spots.Count);
        Assert.DoesNotContain(spots, p => p.Day == 2 && p.StartMinutes == 540);
        Assert.Equal(spots.OrderBy(p => p.Day).ThenBy(p => p.StartMinutes).Select(p => (p.Day, p.StartMinutes)),
            spots.Select(p => (p.Day, p.StartMinutes)));
        Assert.All(spots, p =>
        {
            Assert.Equal(Id("AA 101"), p.SectionId);
            Assert.Equal(0, p.MeetingIndex);
            Assert.Equal(p.Day, p.Schedule[0].Day);
            Assert.Equal(p.StartMinutes, p.Schedule[0].StartMinutes);
        });
        Assert.Equal(2, section.Schedule[0].Day);
        Assert.Equal(540, section.Schedule[0].StartMinutes);
    }

    /// <summary>Meetings that share a start move together and keep their days; moved alone, a meeting may change day.</summary>
    [Fact]
    public void Placements_AGroup_KeepsItsDays()
    {
        var section = L("AA 101", At(Mwf, 9, 10));

        var group = Placements.Of(section, 1, moveAlone: false, Legal());
        var alone = Placements.Of(section, 1, moveAlone: true, Legal());

        Assert.Equal(18, group.Count);
        Assert.All(group, p =>
        {
            Assert.Equal(3, p.Day);
            Assert.Equal([1, 3, 5], p.Schedule.Select(m => m.Day));
            Assert.All(p.Schedule, m => Assert.Equal(p.StartMinutes, m.StartMinutes));
        });
        // Alone, it may go to any day, but not on top of the group's other meetings (Mon and Fri at 9:00): 3 starts each.
        Assert.Equal(5 * 19 - 1 - 6, alone.Count);
        Assert.DoesNotContain(alone, p => p.Day is 1 or 5 && p.StartMinutes is 510 or 540 or 570);
    }

    /// <summary>
    /// A spot on top of one of the section's own meetings, or past the end of the day, is left out (and
    /// <see cref="Placements.At"/> refuses it); touching is allowed.
    /// </summary>
    [Fact]
    public void Placements_OwnOverlapsAndOutOfDayStarts_AreLeftOut()
    {
        var section = L("AA 101", At(1, 9, 10).Concat(At(1, 11, 12)));

        var spots = Placements.Of(section, 0, moveAlone: false, Legal());

        Assert.Equal(5 * 19 - 1 - 3, spots.Count);
        Assert.DoesNotContain(spots, p => p.Day == 2 && p.StartMinutes is 630 or 660 or 690);
        Assert.Contains(spots, p => p.Day == 2 && p.StartMinutes == 600);
        Assert.Contains(spots, p => p.Day == 2 && p.StartMinutes == 720);
        Assert.Null(Placements.At(section, 0, false, 2, 630));
        Assert.Null(Placements.At(section, 0, false, 2, 540));

        var long_ = L("BB 101", At(0, 8, 18));
        var longSpots = Placements.Of(long_, 0, moveAlone: false, Legal());
        Assert.NotEmpty(longSpots);
        Assert.All(longSpots, p => Assert.True(p.StartMinutes <= 14 * 60, $"start {p.StartMinutes}"));
        Assert.Null(Placements.At(long_, 0, false, 1, 15 * 60));
    }

    /// <summary>A length with no legal starts uses all legal starts; no legal starts at all gives no spots.</summary>
    [Fact]
    public void Placements_ACustomLength_UsesAllStarts_AndNoStartsMeansNoSpots()
    {
        var grid = Grid((1.5, [480, 570]), (3, [600]));
        var section = L("AA 101", At(0, 9, 640 / 60.0));

        var spots = Placements.Of(section, 0, moveAlone: false, grid);

        Assert.Equal(15, spots.Count);
        Assert.Equal([480, 570, 600], spots.Select(p => p.StartMinutes).Distinct().Order());
        Assert.Empty(Placements.Of(section, 0, false, PlacementGrid.Weekdays([])));
        Assert.Empty(Placements.Of(section, 0, false, PlacementGrid.Weekdays([new LegalStartTime { BlockLength = 1.5 }])));
    }

    /// <summary>A group drop keeps the group's days whatever day is asked for, and the spot's day is the pressed meeting's.</summary>
    [Fact]
    public void PlacementsAt_AGroup_IgnoresTheAskedDay()
    {
        var section = L("AA 101", At(Mwf, 9, 10));

        var spot = Placements.At(section, 1, moveAlone: false, day: 4, startMinutes: 600);

        Assert.NotNull(spot);
        Assert.Equal(3, spot.Day);
        Assert.Equal([1, 3, 5], spot.Schedule.Select(m => m.Day));
        Assert.Throws<ArgumentOutOfRangeException>(() => Placements.At(section, 3, false, 1, 600));
        Assert.Throws<ArgumentOutOfRangeException>(() => Placements.Of(section, -1, false, Legal()));
    }

    // ---- Spot.ApplyTo ----

    /// <summary>A copy of a section with its meetings replaced.</summary>
    private static Section Edited(Section s, params SectionDaySchedule[] meetings)
    {
        var copy = s.Clone();
        copy.Schedule = meetings.ToList();
        return copy;
    }

    /// <summary>An earlier upsert of another section survives, and so does every removal.</summary>
    [Fact]
    public void ApplyTo_KeepsTheProposalsOtherUpsertsAndRemovals()
    {
        var a = L("AA 101", At(0, 9, 10));
        var b = L("BB 101", At(1, 9, 10));
        var c = L("CC 101", At(2, 9, 10));
        var aEdited = Edited(a, At(3, 14, 15));
        var inputs = Inputs([a, b, c], [Crs("AA 101", Lecture), Crs("BB 101", Lecture), Crs("CC 101", Lecture)],
            proposal: new Proposal([aEdited], [c.Id]));
        var spot = SpotFor(inputs, b.Id, 0, 4, 9);

        var after = spot.ApplyTo(inputs);

        Assert.Same(aEdited, after.Sections.Single(s => s.Id == a.Id));
        Assert.Equal([5], after.Sections.Single(s => s.Id == b.Id).Schedule.Select(m => m.Day));
        Assert.DoesNotContain(after.Sections, s => s.Id == c.Id);
        Assert.Contains(c.Id, after.Proposal.RemovedSectionIds);
        Assert.Equal(2, after.Sections.Count);
    }

    /// <summary>An earlier upsert of the same section is replaced where it stood: one copy, the same order.</summary>
    [Fact]
    public void ApplyTo_ReplacesAnEarlierUpsertOfTheSameSection()
    {
        var a = L("AA 101", At(0, 9, 10));
        var b = L("BB 101", At(1, 9, 10));
        var bEdited = Edited(b, At(3, 9, 10));
        var inputs = Inputs([a, b], [Crs("AA 101", Lecture), Crs("BB 101", Lecture)], proposal: new Proposal([bEdited], []));
        var spot = SpotFor(inputs, b.Id, 0, 2, 13);

        var after = spot.ApplyTo(inputs);

        Assert.Equal(inputs.Sections.Select(s => s.Id), after.Sections.Select(s => s.Id));
        var copy = after.Sections.Single(s => s.Id == b.Id);
        Assert.Equal([(3, 780)], copy.Schedule.Select(m => (m.Day, m.StartMinutes)));
        Assert.Single(after.Proposal.UpsertedSections);
        Assert.NotSame(bEdited, copy);
    }

    /// <summary>Applying a spot never changes the inputs, their proposal or the sections in them.</summary>
    [Fact]
    public void ApplyTo_NeverChangesTheInputs()
    {
        var a = L("AA 101", At(0, 9, 10));
        var inputs = Simple([a, L("BB 101", At(1, 9, 10))]);
        var sections = inputs.Sections.ToList();
        var proposal = inputs.Proposal;
        var spot = SpotFor(inputs, a.Id, 0, 3, 11);

        var after = spot.ApplyTo(inputs);

        Assert.NotSame(inputs, after);
        Assert.Same(proposal, inputs.Proposal);
        Assert.Equal(sections, inputs.Sections);
        Assert.Equal([(1, 540)], a.Schedule.Select(m => (m.Day, m.StartMinutes)));
        Assert.Equal([(4, 660)], after.Sections.Single(s => s.Id == a.Id).Schedule.Select(m => (m.Day, m.StartMinutes)));
    }

    /// <summary>The copy is the section's <see cref="Section.Clone"/> with only the meetings replaced, and shares nothing with the spot.</summary>
    [Fact]
    public void ApplyTo_TheCopyMatchesCloneButForTheMeetings()
    {
        var a = Teach(L("AA 101", At(0, 9, 10), "W1,W2"), "I1", "I2");
        a.Notes = "keep me";
        a.Flag = SectionFlag.Red;
        a.CampusId = "North";
        a.Capacity = 40;
        var inputs = Simple([a, L("BB 101", At(1, 9, 10))]);
        var spot = SpotFor(inputs, a.Id, 0, 2, 13);

        var copy = spot.ApplyTo(inputs).Sections.Single(s => s.Id == a.Id);

        var expected = a.Clone();
        expected.Schedule = spot.Schedule.Select(m => m.Clone()).ToList();
        Assert.Equal(JsonHelpers.Serialize(expected), JsonHelpers.Serialize(copy));
        Assert.NotSame(a, copy);
        Assert.NotSame(a.TagIds, copy.TagIds);
        for (int i = 0; i < copy.Schedule.Count; i++) Assert.NotSame(spot.Schedule[i], copy.Schedule[i]);
    }

    /// <summary>A swap lays both sections' new meetings; the others are untouched.</summary>
    [Fact]
    public void ApplyTo_ASwapAppliesBoth()
    {
        var a = L("AA 101", At(0, 9, 10));
        var b = L("BB 101", At(2, 11, 12));
        var c = L("CC 101", At(3, 9, 10));
        var inputs = Simple([a, b, c]);
        var spot = SpotFor(inputs, a.Id, 0, 2, 11);
        var swap = new SwapPartner(b.Id, 0, At(0, 9, 10));

        var after = spot.ApplyTo(inputs, swap);

        Assert.Equal([(3, 660)], after.Sections.Single(s => s.Id == a.Id).Schedule.Select(m => (m.Day, m.StartMinutes)));
        Assert.Equal([(1, 540)], after.Sections.Single(s => s.Id == b.Id).Schedule.Select(m => (m.Day, m.StartMinutes)));
        Assert.Same(c, after.Sections.Single(s => s.Id == c.Id));
        Assert.Equal(2, after.Proposal.UpsertedSections.Count);
    }

    /// <summary>A section missing from the inputs, or a partner that is missing or the section itself, is refused.</summary>
    [Fact]
    public void ApplyTo_BadSections_AreRefused()
    {
        var a = L("AA 101", At(0, 9, 10));
        var inputs = Simple([a, L("BB 101", At(1, 9, 10))]);
        var spot = SpotFor(inputs, a.Id, 0, 2, 11);

        Assert.Throws<ArgumentException>(() => (spot with { SectionId = "nobody" }).ApplyTo(inputs));
        Assert.Throws<ArgumentException>(() => spot.ApplyTo(inputs, new SwapPartner("nobody", 0, At(0, 9, 10))));
        Assert.Throws<ArgumentException>(() => spot.ApplyTo(inputs, new SwapPartner(a.Id, 0, At(0, 9, 10))));
        Assert.Throws<ArgumentNullException>(() => spot.ApplyTo(null!));
    }

    // ---- Clash pair tests agree with the services ----

    /// <summary>
    /// A seeded random set of sections with a few instructors and rooms, meetings of several lengths on five days
    /// with odd, even and week-list frequencies. Every section has its own course, whose code is its id.
    /// </summary>
    private static List<Section> RandomClashSections(int seed)
    {
        var rng = new Random(seed);
        string?[] frequencies = [null, null, "odd", "even", "1,2", "2,3"];
        var sections = new List<Section>();
        int count = rng.Next(6, 13);
        for (int i = 0; i < count; i++)
        {
            var meetings = new List<SectionDaySchedule>();
            for (int m = rng.Next(0, 4); m > 0; m--)
            {
                int start = 8 * 60 + rng.Next(0, 12) * 30;
                meetings.Add(new SectionDaySchedule
                {
                    Day = rng.Next(1, 6),
                    StartMinutes = start,
                    DurationMinutes = rng.Next(1, 4) * 30,
                    Frequency = frequencies[rng.Next(frequencies.Length)],
                    RoomId = rng.Next(3) == 0 ? null : "R" + rng.Next(3),
                });
            }
            var section = Sec($"K{i}", "x", Lecture, meetings, null, []);
            section.InstructorAssignments = Enumerable.Range(0, rng.Next(0, 3))
                .Select(_ => new InstructorAssignment { InstructorId = "I" + rng.Next(4) }).ToList();
            sections.Add(section);
        }
        return sections;
    }

    /// <summary>The pairs and resources a service reports, read back from its text (resource id, other section's course code).</summary>
    private static Dictionary<string, HashSet<(string Resource, string Other)>> Reported(
        Dictionary<string, List<string>> byAnswer, string prefix)
    {
        var regex = new Regex($@"^{prefix} (\S+) \S+ \S+ with (K\d+) x$");
        return byAnswer.ToDictionary(kv => kv.Key, kv => kv.Value.Select(text =>
        {
            var match = regex.Match(text);
            Assert.True(match.Success, text);
            return (match.Groups[1].Value, match.Groups[2].Value);
        }).ToHashSet());
    }

    /// <summary>
    /// <see cref="InstructorConflictService.ClashingInstructorIds"/> gives, for every pair of sections, exactly what
    /// <see cref="InstructorConflictService.DetectConflicts"/> reports for them (200 seeded random timetables).
    /// </summary>
    [Fact]
    public void ClashingInstructorIds_AgreesWithDetectConflicts()
    {
        int clashes = 0;
        for (int seed = 1; seed <= 200; seed++)
        {
            var sections = RandomClashSections(seed);
            var codes = sections.ToDictionary(s => s.CourseId!, s => s.CourseId!);
            var reported = Reported(InstructorConflictService.DetectConflicts(
                sections, Enumerable.Range(0, 4).ToDictionary(i => "I" + i, i => "I" + i), codes), "Instructor conflict:");
            foreach (var a in sections)
                foreach (var b in sections)
                {
                    var expected = a.Id == b.Id || !reported.TryGetValue(a.Id, out var set)
                        ? []
                        : set.Where(p => p.Other == b.CourseId).Select(p => p.Resource).Distinct().Order(StringComparer.Ordinal).ToList();
                    var actual = InstructorConflictService.ClashingInstructorIds(a, b);
                    Assert.True(expected.SequenceEqual(actual), $"seed {seed}, {a.Id} vs {b.Id}: expected [{string.Join(",", expected)}] got [{string.Join(",", actual)}]");
                    clashes += actual.Count;
                }
        }
        Assert.True(clashes > 100, $"only {clashes} clashes: the seeds are too tame");
    }

    /// <summary>
    /// <see cref="RoomConflictService.ClashingRoomIds"/> gives, for every pair of sections, exactly what
    /// <see cref="RoomConflictService.DetectConflicts"/> reports for them (200 seeded random timetables).
    /// </summary>
    [Fact]
    public void ClashingRoomIds_AgreesWithDetectConflicts()
    {
        int clashes = 0;
        for (int seed = 1; seed <= 200; seed++)
        {
            var sections = RandomClashSections(seed);
            var codes = sections.ToDictionary(s => s.CourseId!, s => s.CourseId!);
            var reported = Reported(RoomConflictService.DetectConflicts(
                sections, Enumerable.Range(0, 3).ToDictionary(i => "R" + i, i => "R" + i), codes), "Room conflict:");
            foreach (var a in sections)
                foreach (var b in sections)
                {
                    var expected = a.Id == b.Id || !reported.TryGetValue(a.Id, out var set)
                        ? []
                        : set.Where(p => p.Other == b.CourseId).Select(p => p.Resource).Distinct().Order(StringComparer.Ordinal).ToList();
                    var actual = RoomConflictService.ClashingRoomIds(a, b);
                    Assert.True(expected.SequenceEqual(actual), $"seed {seed}, {a.Id} vs {b.Id}: expected [{string.Join(",", expected)}] got [{string.Join(",", actual)}]");
                    clashes += actual.Count;
                }
        }
        Assert.True(clashes > 100, $"only {clashes} clashes: the seeds are too tame");
    }

    /// <summary>Touching meetings, a meeting with no room, the same section and permits are not clashes of the pair tests.</summary>
    [Fact]
    public void ClashPairTests_TouchingNoRoomSameSectionAndPermits()
    {
        var a = InRoom(Teach(L("AA 101", At(0, 9, 10), ""), "I1"), "R1");
        var touching = InRoom(Teach(L("BB 101", At(0, 10, 11), ""), "I1"), "R1");
        var overlapping = InRoom(Teach(L("CC 101", At(0, 9.5, 10.5), ""), "I1"), "R1");
        var noRoom = Teach(L("DD 101", At(0, 9, 10), ""), "I1");
        Permit(a, overlapping);

        Assert.Empty(InstructorConflictService.ClashingInstructorIds(a, touching));
        Assert.Empty(RoomConflictService.ClashingRoomIds(a, touching));
        Assert.Equal(["I1"], InstructorConflictService.ClashingInstructorIds(a, overlapping));
        Assert.Equal(["R1"], RoomConflictService.ClashingRoomIds(a, overlapping));
        Assert.Equal(["I1"], InstructorConflictService.ClashingInstructorIds(a, noRoom));
        Assert.Empty(RoomConflictService.ClashingRoomIds(a, noRoom));
        Assert.Empty(InstructorConflictService.ClashingInstructorIds(a, a));
        Assert.Empty(RoomConflictService.ClashingRoomIds(a, a));
        Assert.Empty(InstructorConflictService.ClashingInstructorIds(a, a.Clone()));
    }

    // ---- NewClashes ----

    /// <summary>A clash a section already had is not counted; one it gains is.</summary>
    [Fact]
    public void NewClashes_AnOldClashIsNotCounted()
    {
        var x = Teach(L("XX 101", At(3, 14, 15), ""), "I1");
        var p = Teach(L("PP 101", At(3, 14, 15), ""), "I1");
        var q = Teach(L("QQ 101", At(3, 15, 16), ""), "I1");
        var before = Simple([x, p, q]);
        var after = WithMoved(before, (x.Id, At(3, 14.5, 15.5)));

        var clashes = NewClashes.Of(before, after, [x.Id]);

        var clash = Assert.Single(clashes);
        Assert.Equal(HarmKind.InstructorClash, clash.Kind);
        Assert.Null(clash.WatchId);
        Assert.Equal([q.Id, x.Id], clash.SectionIds);
        Assert.Equal("I1", clash.ResourceId);
    }

    /// <summary>A pair of two moved sections counts once, and its ids are sorted.</summary>
    [Fact]
    public void NewClashes_APairOfMovedSections_CountsOnce()
    {
        var x = Teach(L("XX 101", At(0, 9, 10), ""), "I1");
        var y = Teach(L("YY 101", At(1, 9, 10), ""), "I1");
        var before = Simple([x, y]);
        var after = WithMoved(before, (y.Id, At(2, 9, 10)), (x.Id, At(2, 9, 10)));

        var clashes = NewClashes.Of(before, after, [y.Id, x.Id]);

        var clash = Assert.Single(clashes);
        Assert.Equal([x.Id, y.Id], clash.SectionIds);
        Assert.Single(NewClashes.Of(before, after, [x.Id, y.Id, x.Id]));
        Assert.Empty(NewClashes.Of(before, after, []));
    }

    /// <summary>A room clash is a RoomClash harm with the room.</summary>
    [Fact]
    public void NewClashes_ARoomClash()
    {
        var x = InRoom(L("XX 101", At(0, 9, 10), ""), "R1");
        var z = InRoom(L("ZZ 101", At(1, 9, 10), ""), "R1");
        var other = InRoom(L("OO 101", At(1, 9, 10), ""), "R2");
        var before = Simple([x, z, other]);
        var after = WithMoved(before, (x.Id, At(1, 9, 10)));
        foreach (var m in after.Sections.Single(s => s.Id == x.Id).Schedule) m.RoomId = "R1";

        var clash = Assert.Single(NewClashes.Of(before, after, [x.Id]));

        Assert.Equal(HarmKind.RoomClash, clash.Kind);
        Assert.Equal("R1", clash.ResourceId);
        Assert.Equal([x.Id, z.Id], clash.SectionIds);
    }

    /// <summary>Odd and even weeks do not clash, an odd and a weekly meeting do, and touching is no clash.</summary>
    [Fact]
    public void NewClashes_Frequencies_AndTouching()
    {
        var x = Teach(L("XX 101", At(0, 9, 10, "odd"), ""), "I1");
        var even = Teach(L("EE 101", At(1, 9, 10, "even"), ""), "I1");
        var weekly = Teach(L("WW 101", At(2, 9, 10), ""), "I1");
        var before = Simple([x, even, weekly]);

        var toEven = WithMoved(before, (x.Id, At(1, 9, 10, "odd")));
        var toWeekly = WithMoved(before, (x.Id, At(2, 9, 10, "odd")));
        var touching = WithMoved(before, (x.Id, At(2, 10, 11, "odd")));

        Assert.Empty(NewClashes.Of(before, toEven, [x.Id]));
        Assert.Equal([weekly.Id, x.Id], Assert.Single(NewClashes.Of(before, toWeekly, [x.Id])).SectionIds);
        Assert.Empty(NewClashes.Of(before, touching, [x.Id]));
    }

    /// <summary>Clashes come out by kind, then section ids, then instructor or room; a moved section new to the timetable had no clashes.</summary>
    [Fact]
    public void NewClashes_AreOrdered_AndASectionMissingBeforeHadNoClashes()
    {
        var x = InRoom(Teach(L("XX 101", At(0, 9, 10), ""), "I2", "I1"), "R1");
        var z = InRoom(Teach(L("ZZ 101", At(1, 9, 10), ""), "I1", "I2"), "R1");
        var a = InRoom(Teach(L("AA 101", At(1, 9, 10), ""), "I1"), "R1");
        var before = Simple([z, a]);
        var after = before.With(new Proposal([x], []));
        foreach (var m in x.Schedule) m.Day = 2;

        var clashes = NewClashes.Of(before, after, [x.Id]);

        Assert.Equal(
            [(HarmKind.InstructorClash, a.Id, "I1"), (HarmKind.InstructorClash, z.Id, "I1"), (HarmKind.InstructorClash, z.Id, "I2"),
             (HarmKind.RoomClash, a.Id, "R1"), (HarmKind.RoomClash, z.Id, "R1")],
            clashes.Select(c => (c.Kind, c.SectionIds[0] == x.Id ? c.SectionIds[1] : c.SectionIds[0], c.ResourceId!)));
        Assert.All(clashes, c => Assert.Equal(c.SectionIds.Order(StringComparer.Ordinal), c.SectionIds));
    }

    // ---- Ranks the hand-built cases do not reach ----

    /// <summary>A section in no watch is NotChecked; a new clash still ranks it.</summary>
    [Fact]
    public void Rank_ASectionInNoWatch_IsNotChecked_ButAClashStillCounts()
    {
        var inputs = Simple([L("AA 101", At(0, 9, 10), ""), L("BB 101", At(1, 9, 10))]);
        var route = Declare(inputs, [W1], Id("AA 101"));

        var verdict = Judge(route, inputs, SpotFor(inputs, Id("AA 101"), 0, 3, 11));

        Assert.Equal(SpotRank.NotChecked, verdict.Rank);
        Assert.True(verdict.Fixes);
        Assert.Empty(verdict.Harms);
        Assert.Empty(verdict.UncheckedWatchIds);

        var clashing = Simple([Teach(L("AA 101", At(0, 9, 10), ""), "I1"), L("BB 101", At(1, 9, 10)),
            Teach(L("CC 101", At(2, 9, 10), ""), "I1")]);
        var clashRoute = Declare(clashing, [W1], Id("AA 101"));

        var clash = Judge(clashRoute, clashing, SpotFor(clashing, Id("AA 101"), 0, 2, 9));

        Assert.Equal(SpotRank.FixesWithNewProblems, clash.Rank);
        Assert.Equal(HarmKind.InstructorClash, Assert.Single(clash.Harms).Kind);
        Assert.Null(clash.Swap);
    }

    /// <summary>A section only in a watch that is too large is NotChecked, and the verdict says which watch could not be checked.</summary>
    [Fact]
    public void Rank_ASectionOnlyInATooLargeWatch_IsNotChecked_AndSaysSo()
    {
        var sections = Enumerable.Range(0, AccessAnalyzer.MaxCourses + 1)
            .Select(i => L($"C{i:D2} 101", At(i % 5, 9 + i % 4, 10 + i % 4))).ToList();
        var inputs = Simple(sections);
        var route = Declare(inputs, [W1], Id("C00 101"));

        var verdict = Judge(route, inputs, SpotFor(inputs, Id("C00 101"), 0, 4, 15));

        Assert.Equal(SpotRank.NotChecked, verdict.Rank);
        Assert.True(verdict.Fixes);
        Assert.Equal(["W1"], verdict.UncheckedWatchIds);
        Assert.Empty(verdict.Harms);
    }

    /// <summary>A clean swap beats a clash, and the partner need not be in any watch.</summary>
    [Fact]
    public void Rank_ACleanSwapBeatsAClash_WithAnUnwatchedPartner()
    {
        var x = Teach(L("XX 101", At(0, 9, 10)), "I1");
        var y = L("YY 101", At(1, 9, 10));
        var t = Teach(L("TT 101", At(2, 11, 12), ""), "I1");
        var inputs = Simple([x, y, t]);
        var route = Declare(inputs, [W1], x.Id);
        var spot = SpotFor(inputs, x.Id, 0, 2, 11);
        Assert.Single(NewClashes.Of(inputs, spot.ApplyTo(inputs), [x.Id]));

        var verdict = Judge(route, inputs, spot);

        Assert.Equal(SpotRank.Swap, verdict.Rank);
        Assert.Equal(t.Id, verdict.Swap?.SectionId);
        Assert.True(verdict.Fixes);
        Assert.Empty(verdict.Harms);
    }

    /// <summary>
    /// A meeting that moves with others cannot swap: the same trade is a clean swap when the meeting moves alone.
    /// </summary>
    [Fact]
    public void Rank_NoSwapWhenTheMeetingMovesWithOthers()
    {
        var x = L("XX 101", At(0, 9, 10).Concat(At(2, 9, 10)));
        var z = L("ZZ 101", At(0, 11, 12));
        var inputs = Simple([x, z]);
        var route = Declare(inputs, [W1], x.Id);

        var group = Judge(route, inputs, SpotFor(inputs, x.Id, 0, 0, 11, moveAlone: false));
        var alone = Judge(route, inputs, SpotFor(inputs, x.Id, 0, 0, 11, moveAlone: true));

        Assert.Null(group.Swap);
        Assert.NotEqual(SpotRank.Swap, group.Rank);
        Assert.Equal(SpotRank.Swap, alone.Rank);
        Assert.Equal(z.Id, alone.Swap?.SectionId);
    }

    /// <summary>
    /// Applies a verdict's further move over its spot and checks, from the primitives, that the result is clean: the
    /// problem is fixed, no clash is new, no judged watch is harmed and every one was checked (but for watches that
    /// also cover the pressed section).
    /// </summary>
    private static void AssertFurtherMoveIsClean(RouteStart route, AccessInputs now, RouteProblem current, Spot spot, SpotVerdict verdict)
    {
        var further = Assert.IsType<Spot>(verdict.FurtherMove);
        Assert.NotEqual(spot.SectionId, further.SectionId);
        var state = further.ApplyTo(spot.ApplyTo(now));
        string[] moved = [spot.SectionId, further.SectionId];
        Assert.True(WatchProblems.IsFixed(current, route, state));
        Assert.Empty(NewClashes.Of(now, state, moved));
        var pressed = now.Sections.Single(s => s.Id == spot.SectionId);
        var seats = route.UsesSeats ? SeatState.Of(state, route.AllWatches) : null;
        foreach (var w in route.StartedWith.Concat(route.WatchesOn).DistinctBy(w => w.TagId))
        {
            if (!moved.Any(id => w.Covers(now.Sections.Single(s => s.Id == id)))) continue;
            var atStart = route.FactsAtStart(w);
            var facts = WatchFacts.Of(state, w, atStart);
            if (facts.Status != WatchStatus.Checked)
            {
                Assert.True(w.Covers(pressed), $"watch {w.TagId} was not checked");
                continue;
            }
            var harms = WatchHarm.New(atStart, WatchFacts.Of(now, w, atStart), facts);
            Assert.Empty(seats is null ? harms : SeatHarm.DropSeatNarrowing(harms, seats));
        }
        if (seats is not null) Assert.Empty(SeatHarm.New(route.SeatsAtStart, SeatState.Of(now, route.AllWatches), seats));
    }

    /// <summary>A spot that fixes but harms is OneMoreMove when another section can move to put it right.</summary>
    [Fact]
    public void Rank_OneMoreMove_ByARepair()
    {
        var a = L("AA 101", At(0, 9, 10));
        var b = L("BB 101", At(1, 9, 11));
        var inputs = Simple([a, b]);
        var route = Declare(inputs, [W1], a.Id);
        var current = RouteAnalysis.Of(route, inputs).Current!;
        var spot = SpotFor(inputs, a.Id, 0, 1, 9);

        var verdict = Judge(route, inputs, spot);

        Assert.Equal(SpotRank.OneMoreMove, verdict.Rank);
        Assert.True(verdict.Fixes);
        HasKind(verdict.Harms, HarmKind.NoFullSlate, "W1");
        Assert.Equal(b.Id, verdict.FurtherMove?.SectionId);
        Assert.Null(verdict.Swap);
        AssertFurtherMoveIsClean(route, inputs, current, spot, verdict);
    }

    /// <summary>A spot that does not fix is OneMoreMove when it makes room for the section with the problem to move.</summary>
    [Fact]
    public void Rank_OneMoreMove_ByMakingRoom()
    {
        var y = L("YY 101", At(0, 9, 10));
        var b = L("BB 101", At(1, 9, 10));
        var inputs = Simple([y, b]);
        var route = Declare(inputs, [W1], y.Id);
        var current = RouteAnalysis.Of(route, inputs).Current!;
        var spot = SpotFor(inputs, b.Id, 0, 3, 9);

        var verdict = Judge(route, inputs, spot);

        Assert.Equal(SpotRank.OneMoreMove, verdict.Rank);
        Assert.False(verdict.Fixes);
        Assert.Empty(verdict.Harms);
        var further = Assert.IsType<Spot>(verdict.FurtherMove);
        Assert.Equal(y.Id, further.SectionId);
        Assert.Equal((2, 510), (further.Day, further.StartMinutes));
        AssertFurtherMoveIsClean(route, inputs, current, spot, verdict);
        // Over the timetable as it is, the same move would leave Y on top of B: it is the drop that makes room.
        Assert.NotEmpty(WatchHarm.New(route.FactsAtStart(W1), WatchFacts.Of(inputs, W1), WatchFacts.Of(further.ApplyTo(inputs), W1)));
        Assert.Contains(Placements.Of(y, 0, false, Legal()), p => p.ScheduleKey == further.ScheduleKey);
    }

    /// <summary>
    /// It is not "room" when the section could already go there before the press: B sits outside the grid, so every
    /// spot that is clean for Y over the drop is one that was clean without it.
    /// </summary>
    [Fact]
    public void Rank_NotRoom_WhenTheSectionCouldAlreadyGoThere()
    {
        var y = L("YY 101", At(0, 9, 10));
        var b = L("BB 101", At(0, 19, 20));
        var inputs = Simple([y, b]);
        var route = Declare(inputs, [W1], y.Id);

        var verdict = Judge(route, inputs, SpotFor(inputs, b.Id, 0, 3, 9));

        Assert.Equal(SpotRank.HarmsNothing, verdict.Rank);
        Assert.False(verdict.Fixes);
        Assert.Null(verdict.FurtherMove);
    }

    /// <summary>The pressed section never makes room for itself: moving it again is only a roundabout single move.</summary>
    [Fact]
    public void Rank_ThePressedSectionNeverMakesRoomForItself()
    {
        var y = L("YY 101", At(0, 9, 10).Concat(At(2, 13, 14)));
        var inputs = Simple([y, L("BB 101", At(1, 9, 10))]);
        var route = Declare(inputs, [W1], y.Id, 0);

        var verdict = Judge(route, inputs, SpotFor(inputs, y.Id, 1, 3, 13));

        Assert.False(verdict.Fixes);
        Assert.Equal(SpotRank.HarmsNothing, verdict.Rank);
        Assert.Null(verdict.FurtherMove);
    }

    // ---- The cache ----

    /// <summary>A cache made for another route, timetable or problem is refused, never silently used.</summary>
    [Fact]
    public void Cache_ForAnotherState_IsRefused()
    {
        var a = L("AA 101", At(0, 9, 10));
        var inputs = Simple([a, L("BB 101", At(1, 9, 10))]);
        var route = Declare(inputs, [W1], a.Id);
        var current = RouteAnalysis.Of(route, inputs).Current!;
        var spot = SpotFor(inputs, a.Id, 0, 3, 11);
        var cache = new SpotCache(route, inputs, current);

        Assert.Equal(SpotRank.Solved, SpotJudge.Judge(route, inputs, current, spot, cache).Rank);
        Assert.Throws<ArgumentException>(() => SpotJudge.Judge(route, inputs.With(Proposal.Empty), current, spot, cache));
        Assert.Throws<ArgumentException>(() => SpotJudge.Judge(Declare(inputs, [W1], a.Id), inputs, current, spot, cache));
        Assert.Throws<ArgumentException>(() => SpotJudge.Judge(route, inputs, current with { }, spot, cache));
        Assert.Throws<ArgumentException>(() => SpotJudge.Judge(route, inputs, current,
            spot with { SectionId = "nobody" }));
        Assert.Throws<ArgumentNullException>(() => SpotJudge.Judge(route, inputs, current, null!));
        Assert.Throws<ArgumentNullException>(() => new SpotCache(route, null!, current));
    }

    /// <summary>A verdict written as text, with everything that matters, so two verdicts can be compared.</summary>
    internal static string Describe(SpotVerdict v)
    {
        string Harm(Harm h) => $"{h.Kind}|{h.WatchId}|{string.Join(",", h.SectionIds)}|{h.ResourceId}|{h.MovesWas}|{h.MovesNow}|" +
            $"{h.Basis}|{h.Cause}|{h.SeatsWas}|{h.SeatsNow}|{string.Join(",", h.WithWatchIds ?? [])}|{h.RiskWas:R}|{h.RiskNow:R}|{h.Cohort}|" +
            (h.Narrowing is { } n ? $"{n.Narrowed}/{n.Reached}/{n.SisterCount}/{n.ReachedPartSize}/{n.Seats}/{string.Join(",", n.ReachIds)}/{string.Join(",", n.OutOfReachIds)}/{n.Shortfall:R}" : "");
        string Move(Spot? s) => s is null ? "-" : $"{s.SectionId}#{s.MeetingIndex}@{s.Day}/{s.StartMinutes}:{s.ScheduleKey}";
        string Swap(SwapPartner? s) => s is null ? "-" : $"{s.SectionId}#{s.MeetingIndex}:{Spot.KeyOf(s.Schedule)}";
        string Note(ExposureFinding f) => $"{f.WatchId}/{f.CourseId}/{f.ComponentTypeId}/{string.Join(",", f.SectionIds)}/" +
            $"{string.Join(",", f.ExposedToWatchIds)}/{f.BySeats}/{f.ExposedToOutsideStudents}";
        return $"{v.Rank}|{v.Fixes}|{string.Join(";", v.Harms.Select(Harm))}|{Swap(v.Swap)}|{string.Join(",", v.UncheckedWatchIds)}|{Move(v.FurtherMove)}|{string.Join(";", v.NoteList.Select(Note))}";
    }

    // ---- Random timetables ----

    /// <summary>
    /// A seeded random timetable: 3 to 5 courses, single or Lecture + Lab, 2 to 4 sections per group, some with two
    /// meetings (sharing a start or not), 1, 1.5 or 2 hours between 9:00 and 13:00 on any weekday, a few without a
    /// time or on a second campus, instructors from a pool of four and rooms from a pool of two. Courses carry W1,
    /// W2, both or neither, so the two watches overlap.
    /// </summary>
    private static AccessInputs RandomTimetable(int seed, bool seats = false)
    {
        var rng = new Random(seed);
        var capacityRng = new Random(seed * 13 + 5);
        var sections = new List<Section>();
        var courses = new List<Course>();
        int courseCount = rng.Next(3, 6);
        for (int c = 0; c < courseCount; c++)
        {
            string code = $"C{c} 101";
            bool two = rng.Next(2) == 0;
            courses.Add(two ? Crs(code, Lecture, Lab) : Crs(code, Lecture));
            string tags = c == 0 ? "W1" : new[] { "W1", "W2", "W1,W2", "W1", "" }[rng.Next(5)];
            foreach (var type in two ? new[] { Lecture, Lab } : new[] { Lecture })
            {
                int count = rng.Next(2, 5);
                for (int k = 1; k <= count; k++)
                {
                    var meetings = new List<SectionDaySchedule>();
                    if (rng.Next(14) != 0)
                    {
                        double hours = new[] { 1.0, 1.5, 2.0 }[rng.Next(3)];
                        double start = 9 + rng.Next(0, 9) * 0.5;
                        int pattern = rng.Next(4);
                        int day = rng.Next(5);
                        meetings.AddRange(At(day, start, start + hours));
                        if (pattern == 1) meetings.AddRange(At((day + 2) % 5, start, start + hours));
                        if (pattern == 2) meetings.AddRange(At((day + 1 + rng.Next(4)) % 5, 9 + rng.Next(0, 9) * 0.5, 9 + rng.Next(0, 9) * 0.5 + 1));
                        if (pattern == 2 && meetings[1].StartMinutes == meetings[0].StartMinutes) meetings.RemoveAt(1);
                    }
                    foreach (var m in meetings) if (rng.Next(3) == 0) m.RoomId = "R" + rng.Next(2);
                    var section = S(code, (type == Lecture ? "L" : "B") + k, type, meetings, tags, rng.Next(14) == 0 ? "B" : "A");
                    if (rng.Next(5) < 2) Teach(section, "I" + rng.Next(4));
                    if (seats) section.Capacity = capacityRng.Next(5) == 0 ? null : 10 + 10 * capacityRng.Next(4);
                    sections.Add(section);
                }
            }
        }
        if (!seats) return Inputs(sections, courses);
        return new AccessInputs(sections, courses.ToDictionary(c => c.Id), Types(), true,
            new Dictionary<string, IReadOnlySet<string>>(), seatRules: new SeatRules(seed % 3 * 10));
    }

    /// <summary>
    /// The two watches of a seat timetable: sizes between 10 and 69 (a quarter have none) and the ticked box on for two
    /// in three, drawn from the seed, so seat shortages, shared shortages, typical signups and exposure notes all occur.
    /// </summary>
    private static AccessWatch[] SeatWatches(int seed)
    {
        var rng = new Random(seed * 17 + 3);
        AccessWatch Make(string tag) =>
            new(tag, false, rng.Next(3) > 0, rng.Next(4) > 0 ? 10 + rng.Next(60) : null);
        return [Make("W1"), Make("W2")];
    }

    /// <summary>One route of a random timetable with its current problem, and the presses to try on it.</summary>
    private sealed record RandomRoute(int Seed, RouteStart Route, AccessInputs Now, RouteProblem Current, List<(Section Section, int Meeting, bool Alone)> Presses);

    /// <summary>
    /// The routes of a random timetable: one declared on a section with a time, and one from a watch problem when
    /// there is one; each with presses on the problem's section and options, and on a random other section.
    /// </summary>
    private static List<RandomRoute> RandomRoutes(int seed, bool seats = false)
    {
        var inputs = RandomTimetable(seed, seats);
        var rng = new Random(seed * 31 + 7);
        var watches = seats ? SeatWatches(seed) : [W1, W2];
        var routes = new List<RandomRoute>();
        var timed = inputs.Sections.Where(s => s.Schedule.Count > 0).ToList();

        void Add(RouteStart route, IEnumerable<string> pressIds)
        {
            var current = RouteAnalysis.Of(route, inputs).Current;
            if (current is null) return;
            var presses = new List<(Section, int, bool)>();
            foreach (var id in pressIds.Append(timed[rng.Next(timed.Count)].Id).Distinct())
            {
                var section = inputs.Sections.FirstOrDefault(s => s.Id == id);
                if (section is null || section.Schedule.Count == 0) continue;
                presses.Add((section, rng.Next(section.Schedule.Count), rng.Next(3) == 0));
            }
            routes.Add(new RandomRoute(seed, route, inputs, current, presses));
        }

        var declared = timed[rng.Next(timed.Count)];
        Add(Declare(inputs, watches, declared.Id, rng.Next(declared.Schedule.Count)), [declared.Id]);
        // With seats, problems come as the app lists them: a seat shortage replaces Bottleneck for a counted watch.
        var seatState = seats ? SeatState.Of(inputs, watches) : null;
        var problems = watches
            .SelectMany(w => seatState is null ? WatchProblems.Of(inputs, w) : WatchProblems.Of(inputs, w, seatState, watches))
            .Where(p => p.Options.Count > 0).ToList();
        if (problems.Count > 0)
        {
            var problem = problems[rng.Next(problems.Count)];
            Add(FromProblem(inputs, watches, problem), problem.Options.Take(3));
        }
        return routes;
    }

    /// <summary>How many spots judged so far had <see cref="SpotVerdict.Improved"/> (reported by the random test).</summary>
    private static int ImprovedSpots;

    /// <summary>
    /// Judges every spot (or every <paramref name="stride"/>th) of every press of a route with one shared cache, checks
    /// that each verdict is true, and counts the ranks.
    /// </summary>
    private static void CheckRoute(RandomRoute r, int stride, Dictionary<SpotRank, int> ranks, Dictionary<string, int>? seatTally = null)
    {
        var cache = new SpotCache(r.Route, r.Now, r.Current);
        foreach (var (section, meeting, alone) in r.Presses)
        {
            var spots = Placements.Of(section, meeting, alone, r.Route.Grid);
            for (int i = 0; i < spots.Count; i += stride)
            {
                var spot = spots[i];
                string at = $"seed {r.Seed}, {section.Id} meeting {meeting} alone {alone} -> {spot.Day}/{spot.StartMinutes}, problem {r.Current.Kind}";
                var verdict = SpotJudge.Judge(r.Route, r.Now, r.Current, spot, cache);
                ranks[verdict.Rank] = ranks.GetValueOrDefault(verdict.Rank) + 1;
                if (verdict.Improved) ImprovedSpots++;
                if (seatTally is not null) TallySeats(verdict, seatTally);

                var after = spot.ApplyTo(r.Now, verdict.Swap);
                var moved = new List<string> { spot.SectionId };
                if (verdict.Swap is not null) moved.Add(verdict.Swap.SectionId);
                var disagreements = VerdictCheck.Check(r.Route, r.Now, after, r.Current, verdict, moved);
                Assert.True(disagreements.Count == 0, $"{at}: the promise failed ({string.Join(", ", disagreements.Select(d => d.Kind))}) for {Describe(verdict)}");

                // Must hold (approved wording): Solved and Swap say "TermPoint's estimate of access improved", which is
                // true only if fixing a watch's problem always counts as an improvement. A "move this" route may not.
                if (r.Current.Kind != RouteProblemKind.Declared && verdict.Rank is SpotRank.Solved or SpotRank.Swap)
                    Assert.True(verdict.Improved, $"{at}: fixing a watch's problem must count as improved ({Describe(verdict)})");

                switch (verdict.Rank)
                {
                    case SpotRank.Solved:
                        Assert.True(verdict.Fixes && verdict.Harms.Count == 0, at);
                        break;
                    case SpotRank.FixesWithNewProblems:
                        Assert.True(verdict.Fixes && verdict.Harms.Count > 0, at);
                        break;
                    case SpotRank.Worse:
                        Assert.True(!verdict.Fixes && verdict.Harms.Count > 0, at);
                        break;
                    case SpotRank.HarmsNothing:
                        Assert.True(!verdict.Fixes && verdict.Harms.Count == 0, at);
                        break;
                    case SpotRank.Swap:
                        Assert.True(verdict.Fixes && verdict.Harms.Count == 0 && verdict.Swap is not null, at);
                        break;
                    case SpotRank.OneMoreMove:
                        Assert.NotNull(verdict.FurtherMove);
                        AssertFurtherMoveIsClean(r.Route, r.Now, r.Current, spot, verdict);
                        break;
                }
                if (verdict.Rank != SpotRank.OneMoreMove) Assert.Null(verdict.FurtherMove);
                if (verdict.Rank != SpotRank.Swap) Assert.Null(verdict.Swap);
            }
        }
    }

    /// <summary>Counts the seat harms, risks and notes of a verdict (by kind), so a test can see they were produced.</summary>
    private static void TallySeats(SpotVerdict verdict, Dictionary<string, int> tally)
    {
        void Add(string key, int n = 1) => tally[key] = tally.GetValueOrDefault(key) + n;
        foreach (var h in verdict.Harms)
        {
            if (h.Kind == HarmKind.SeatShortage) Add(h.Cause == ShortCause.Shared ? "SeatShortage (shared)" : "SeatShortage (alone)");
            if (h.Kind == HarmKind.RegistrationRisk) Add(h.Basis == GuidanceBasis.Seats ? "RegistrationRisk (seats)" : "RegistrationRisk (even shares)");
        }
        Add("Notes", verdict.NoteList.Count);
        Add("Inside notes", verdict.NoteList.Count(n => n.Inside));
        Add("Not checked", verdict.UncheckedWatchIds.Count);
        Add("Spots");
    }

    /// <summary>
    /// On seeded random timetables, every spot of a few presses gets a true verdict: it passes
    /// <see cref="VerdictCheck"/> and its rank fits its facts; the seeds reach every rank but NotChecked.
    /// </summary>
    [Fact]
    public void Verdicts_AreTrue_OnRandomTimetables()
    {
        var ranks = new Dictionary<SpotRank, int>();
        int routes = 0;
        for (int seed = 1; seed <= 40; seed++)
            foreach (var r in RandomRoutes(seed))
            {
                routes++;
                CheckRoute(r, stride: 3, ranks);
            }

        string tally = string.Join(", ", ranks.OrderBy(kv => kv.Key).Select(kv => $"{kv.Key} {kv.Value}"));
        output.WriteLine($"Improved spots: {ImprovedSpots} of {ranks.Values.Sum()} (the promise of each was checked by VerdictCheck)");
        foreach (var rank in Enum.GetValues<SpotRank>().Where(k => k != SpotRank.NotChecked))
            Assert.True(ranks.GetValueOrDefault(rank) > 0, $"no spot was ranked {rank} in {routes} routes ({tally})");
    }

    /// <summary>
    /// The same check on seeded random timetables whose watches have sizes, the sections have caps and most watches are
    /// ticked: every spot's verdict, with its seat shortages, registration risks and exposure notes, passes
    /// <see cref="VerdictCheck"/> (which works seats out again from scratch). The seeds must produce every kind of seat
    /// harm and some notes, so the check is known to have been exercised; the counts and the time are written to the
    /// test output.
    /// </summary>
    [Fact]
    public void Verdicts_AreTrue_OnRandomTimetables_WithSeatsSignupsAndNotes()
    {
        var ranks = new Dictionary<SpotRank, int>();
        var tally = new Dictionary<string, int>();
        var clock = System.Diagnostics.Stopwatch.StartNew();
        int routes = 0;
        for (int seed = 1; seed <= 12; seed++)
            foreach (var r in RandomRoutes(seed, seats: true))
            {
                routes++;
                CheckRoute(r, stride: 3, ranks, tally);
            }
        clock.Stop();

        string counts = string.Join(", ", tally.OrderBy(kv => kv.Key, StringComparer.Ordinal).Select(kv => $"{kv.Key} {kv.Value}"));
        output.WriteLine($"{routes} routes in {clock.Elapsed.TotalSeconds:F1}s: {counts}; ranks " +
            string.Join(", ", ranks.OrderBy(kv => kv.Key).Select(kv => $"{kv.Key} {kv.Value}")));
        foreach (var key in new[] { "SeatShortage (alone)", "SeatShortage (shared)", "RegistrationRisk (seats)", "Notes" })
            Assert.True(tally.GetValueOrDefault(key) > 0, $"no verdict had {key} in {routes} routes ({counts})");
    }

    /// <summary>
    /// A press judged with one shared cache gives, spot by spot, exactly the verdicts it gives with no cache at all
    /// (every spot of every press, on seeded random timetables), and so does judging the spots on several threads.
    /// </summary>
    [Fact]
    public void Cache_GivesTheSameVerdictsAsNoCache_AlsoOnSeveralThreads()
    {
        int judged = 0;
        for (int seed = 101; seed <= 108; seed++)
            foreach (var r in RandomRoutes(seed).Concat(seed <= 103 ? RandomRoutes(seed, seats: true) : []))
            {
                var shared = new SpotCache(r.Route, r.Now, r.Current);
                var threaded = new SpotCache(r.Route, r.Now, r.Current);
                foreach (var (section, meeting, alone) in r.Presses)
                {
                    var spots = Placements.Of(section, meeting, alone, r.Route.Grid);
                    var plain = spots.Select(s => Describe(SpotJudge.Judge(r.Route, r.Now, r.Current, s))).ToList();
                    var withCache = spots.Select(s => Describe(SpotJudge.Judge(r.Route, r.Now, r.Current, s, shared))).ToList();
                    var parallel = new string[spots.Count];
                    Parallel.For(0, spots.Count, i => parallel[i] = Describe(SpotJudge.Judge(r.Route, r.Now, r.Current, spots[i], threaded)));
                    for (int i = 0; i < spots.Count; i++)
                    {
                        Assert.True(plain[i] == withCache[i], $"seed {seed}, {section.Id}, spot {i}: shared cache differs: {plain[i]} vs {withCache[i]}");
                        Assert.True(plain[i] == parallel[i], $"seed {seed}, {section.Id}, spot {i}: threaded cache differs: {plain[i]} vs {parallel[i]}");
                    }
                    judged += spots.Count;
                }
            }
        Assert.True(judged > 1000, $"only {judged} spots judged");
    }

    /// <summary>
    /// A cancelled token throws <see cref="OperationCanceledException"/> from a judgement that has further moves to
    /// look at, and a cache shared with the cancelled call still gives the right verdicts afterwards.
    /// </summary>
    [Fact]
    public void Cancelling_Throws_AndNeverPoisonsTheCache()
    {
        var y = L("YY 101", At(0, 9, 10));
        var b = L("BB 101", At(1, 9, 10));
        var inputs = Simple([y, b]);
        var route = Declare(inputs, [W1], y.Id);
        var current = RouteAnalysis.Of(route, inputs).Current!;
        var spot = SpotFor(inputs, b.Id, 0, 3, 9);
        var cache = new SpotCache(route, inputs, current);
        var expected = Describe(SpotJudge.Judge(route, inputs, current, spot));
        Assert.Contains("OneMoreMove", expected);

        using var cancelled = new CancellationTokenSource();
        cancelled.Cancel();
        Assert.Throws<OperationCanceledException>(() => SpotJudge.Judge(route, inputs, current, spot, cache, cancelled.Token));

        Assert.Equal(expected, Describe(SpotJudge.Judge(route, inputs, current, spot, cache)));
        foreach (var other in Placements.Of(b, 0, false, Legal()))
            Assert.Equal(Describe(SpotJudge.Judge(route, inputs, current, other)), Describe(SpotJudge.Judge(route, inputs, current, other, cache)));
    }

    /// <summary>
    /// Cancelling in the middle of a press (after some spots, some caches filled) does not poison the cache either.
    /// </summary>
    [Fact]
    public void Cancelling_InTheMiddleOfAPress_NeverPoisonsTheCache()
    {
        foreach (var r in RandomRoutes(7).Concat(RandomRoutes(23)))
        {
            var cache = new SpotCache(r.Route, r.Now, r.Current);
            var (section, meeting, alone) = r.Presses[0];
            var spots = Placements.Of(section, meeting, alone, r.Route.Grid);
            for (int i = 0; i < spots.Count; i += 5)
            {
                using var source = new CancellationTokenSource();
                source.CancelAfter(TimeSpan.FromMilliseconds(i % 4));
                try { SpotJudge.Judge(r.Route, r.Now, r.Current, spots[i], cache, source.Token); }
                catch (OperationCanceledException) { }
            }
            foreach (var spot in spots)
                Assert.Equal(Describe(SpotJudge.Judge(r.Route, r.Now, r.Current, spot)),
                    Describe(SpotJudge.Judge(r.Route, r.Now, r.Current, spot, cache)));
        }
    }

    // ---- VerdictCheck ----

    /// <summary>The scenario of case 5a: moving X onto Wednesday 9 fixes the problem but puts instructor I1 in two places.</summary>
    private static (RouteStart Route, AccessInputs Now, RouteProblem Current, Spot Spot, SpotVerdict Verdict, AccessInputs After) ClashScenario()
    {
        var inputs = Simple([
            Teach(S("ENGL 101", "101", Lecture, At(0, 9, 10).Concat(At(3, 14, 15))), "I1"),
            S("HIST 101", "101", Lecture, At(1, 9, 10)),
            Teach(S("PHIL 200", "101", Lecture, At(2, 9, 10.5), ""), "I1"),
            Teach(S("PHIL 210", "101", Lecture, At(3, 14, 15), ""), "I1"),
        ]);
        var route = Declare(inputs, [W1], "ENGL 101 101", 0);
        var current = RouteAnalysis.Of(route, inputs).Current!;
        var spot = SpotFor(inputs, "ENGL 101 101", 0, 2, 9);
        var verdict = SpotJudge.Judge(route, inputs, current, spot);
        return (route, inputs, current, spot, verdict, spot.ApplyTo(inputs));
    }

    /// <summary>A kept promise has no disagreement; a wrong Fixes, a harm too many and a harm too few each give theirs.</summary>
    [Fact]
    public void VerdictCheck_FindsEachKindOfDisagreement()
    {
        var (route, now, current, spot, verdict, after) = ClashScenario();
        string[] moved = [spot.SectionId];
        var clash = Assert.Single(verdict.Harms);
        var invented = new Harm(HarmKind.Stranded, "W1", ["HIST 101 101"]);
        Assert.Empty(VerdictCheck.Check(route, now, after, current, verdict, moved));

        var wrongFixes = Assert.Single(VerdictCheck.Check(route, now, after, current, verdict with { Fixes = !verdict.Fixes }, moved));
        Assert.Equal(DisagreementKind.FixesDiffers, wrongFixes.Kind);

        var tooMany = Assert.Single(VerdictCheck.Check(route, now, after, current, verdict with { Harms = [clash, invented] }, moved));
        Assert.Equal(DisagreementKind.HarmNotThere, tooMany.Kind);
        Assert.Same(invented, tooMany.Harm);

        var tooFew = Assert.Single(VerdictCheck.Check(route, now, after, current, verdict with { Harms = [] }, moved));
        Assert.Equal(DisagreementKind.HarmMissing, tooFew.Kind);
        Assert.True(clash.SameAs(tooFew.Harm!));

        var all = VerdictCheck.Check(route, now, after, current, verdict with { Fixes = !verdict.Fixes, Harms = [invented] }, moved);
        Assert.Equal(
            [DisagreementKind.FixesDiffers, DisagreementKind.HarmMissing, DisagreementKind.HarmNotThere],
            all.Select(d => d.Kind).Order());
        Assert.Throws<ArgumentNullException>(() => VerdictCheck.Check(route, now, after, current, null!, moved));
    }

    /// <summary>Harms are compared as a multiset: order does not matter, a doubled harm is a harm too many.</summary>
    [Fact]
    public void VerdictCheck_ComparesHarmsAsAMultiset()
    {
        var (route, now, current, spot, verdict, after) = ClashScenario();
        string[] moved = [spot.SectionId];
        var clash = verdict.Harms[0];

        var doubled = Assert.Single(VerdictCheck.Check(route, now, after, current, verdict with { Harms = [clash, clash] }, moved));
        Assert.Equal(DisagreementKind.HarmNotThere, doubled.Kind);
    }

    /// <summary><see cref="Harm.SameAs"/> compares every field; a narrowing's shortfall within 1e-9 is the same.</summary>
    [Fact]
    public void HarmSameAs_ComparesFieldByField()
    {
        var finding = new NarrowingFinding(new PartKey("C", Lecture), new PartKey("C", Lab), 2, 6, 6, ["a"], ["l1", "l2"], ["l3"], 0.25);
        var harm = new Harm(HarmKind.Narrowing, "W1", ["a"], finding);

        Assert.True(harm.SameAs(harm with { Narrowing = finding with { Shortfall = 0.25 + 1e-12 } }));
        Assert.False(harm.SameAs(harm with { Narrowing = finding with { Shortfall = 0.25 + 1e-6 } }));
        Assert.False(harm.SameAs(harm with { Narrowing = finding with { ReachIds = ["l1"] } }));
        Assert.False(harm.SameAs(harm with { Narrowing = null }));
        Assert.False(harm.SameAs(harm with { SectionIds = ["b"] }));
        Assert.False(harm.SameAs(harm with { WatchId = "W2" }));
        Assert.False(harm.SameAs(harm with { Kind = HarmKind.Stranded, Narrowing = null }));
        Assert.True(new Harm(HarmKind.MoreMoves, "W1", [], MovesWas: 1, MovesNow: 2)
            .SameAs(new Harm(HarmKind.MoreMoves, "W1", [], MovesWas: 1, MovesNow: 2)));
        Assert.False(new Harm(HarmKind.MoreMoves, "W1", [], MovesWas: 1, MovesNow: 2)
            .SameAs(new Harm(HarmKind.MoreMoves, "W1", [], MovesWas: 1, MovesNow: 3)));
        Assert.False(new Harm(HarmKind.InstructorClash, null, ["a", "b"], ResourceId: "I1")
            .SameAs(new Harm(HarmKind.InstructorClash, null, ["a", "b"], ResourceId: "I2")));
    }
}
