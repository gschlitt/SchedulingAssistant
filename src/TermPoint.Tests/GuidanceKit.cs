using TermPoint.Models;
using TermPoint.Services.Access;
using TermPoint.Services.Access.Guidance;
using Xunit;
using static TermPoint.Tests.AccessTestKit;

namespace TermPoint.Tests;

/// <summary>
/// Builders and checks for the access guidance cases: watches, instructors, rooms, permits, routes and spot
/// verdicts, so a case reads as the scenario it pins. Days follow <see cref="AccessTestKit"/>: 0 = Monday ... 4 =
/// Friday, times are decimal hours.
/// </summary>
internal static class GuidanceKit
{
    /// <summary>A watch on a tag.</summary>
    /// <param name="tagId">The tag id.</param>
    /// <param name="multiCampus">The watch's Multi-campus box.</param>
    /// <returns>The watch.</returns>
    public static AccessWatch Watch(string tagId, bool multiCampus = false) => new(tagId, multiCampus);

    /// <summary>Sets a section's instructors.</summary>
    /// <param name="s">The section.</param>
    /// <param name="instructorIds">The instructor ids.</param>
    /// <returns>The same section.</returns>
    public static Section Teach(Section s, params string[] instructorIds)
    {
        s.InstructorAssignments = instructorIds.Select(id => new InstructorAssignment { InstructorId = id }).ToList();
        return s;
    }

    /// <summary>Puts every meeting of a section in a room.</summary>
    /// <param name="s">The section.</param>
    /// <param name="roomId">The room id.</param>
    /// <returns>The same section.</returns>
    public static Section InRoom(Section s, string roomId)
    {
        foreach (var m in s.Schedule) m.RoomId = roomId;
        return s;
    }

    /// <summary>Permits two sections to overlap.</summary>
    /// <param name="a">One section.</param>
    /// <param name="b">The other.</param>
    public static void Permit(Section a, Section b) => OverlapPermits.Set(a, b, true);

    /// <summary>
    /// The weekday grid with legal start times for block lengths of 1, 1.5, 2, 3 and 4 hours, every 30 minutes from
    /// 8:00 to 17:00. A method, not a field, so loading the class never calls the engine.
    /// </summary>
    /// <returns>The grid.</returns>
    public static PlacementGrid Legal()
    {
        var starts = Enumerable.Range(0, 19).Select(i => 8 * 60 + i * 30).ToList();
        return PlacementGrid.Weekdays(new double[] { 1, 1.5, 2, 3, 4 }
            .Select(len => new LegalStartTime { BlockLength = len, StartTimes = starts.ToList() })
            .ToList());
    }

    /// <summary>A route that begins with "I need to move this" on one meeting.</summary>
    /// <param name="inputs">The timetable.</param>
    /// <param name="watches">Every watch on.</param>
    /// <param name="sectionId">The section's id.</param>
    /// <param name="meetingIndex">The meeting's index.</param>
    /// <returns>The route's start.</returns>
    public static RouteStart Declare(AccessInputs inputs, IReadOnlyList<AccessWatch> watches, string sectionId, int meetingIndex = 0)
    {
        var section = inputs.Sections.Single(s => s.Id == sectionId);
        return RouteStart.Begin(inputs, watches, RouteProblem.Declared(section, meetingIndex), Legal());
    }

    /// <summary>A route that begins with a watch problem.</summary>
    /// <param name="inputs">The timetable.</param>
    /// <param name="watches">Every watch on.</param>
    /// <param name="problem">The problem.</param>
    /// <returns>The route's start.</returns>
    public static RouteStart FromProblem(AccessInputs inputs, IReadOnlyList<AccessWatch> watches, RouteProblem problem) =>
        RouteStart.Begin(inputs, watches, problem, Legal());

    /// <summary>
    /// A spot for a meeting, found with <see cref="Placements.At"/>.
    /// </summary>
    /// <param name="inputs">The timetable holding the section.</param>
    /// <param name="sectionId">The section's id.</param>
    /// <param name="meetingIndex">The pressed meeting's index.</param>
    /// <param name="day">0 = Monday ... 4 = Friday.</param>
    /// <param name="startHours">The start, in decimal hours.</param>
    /// <param name="moveAlone">Whether the meeting moves alone.</param>
    /// <returns>The spot (the test fails when it is refused).</returns>
    public static Spot SpotFor(AccessInputs inputs, string sectionId, int meetingIndex, int day, double startHours, bool moveAlone = false)
    {
        var section = inputs.Sections.Single(s => s.Id == sectionId);
        var spot = Placements.At(section, meetingIndex, moveAlone, day + 1, (int)Math.Round(startHours * 60));
        Assert.NotNull(spot);
        return spot;
    }

    /// <summary>
    /// Judges a spot against the route's current problem, then always checks the promise: the verdict is worked out
    /// again on the timetable after the drop and must agree.
    /// </summary>
    /// <param name="route">The route's start.</param>
    /// <param name="now">The timetable now.</param>
    /// <param name="spot">The spot.</param>
    /// <returns>The verdict.</returns>
    public static SpotVerdict Judge(RouteStart route, AccessInputs now, Spot spot)
    {
        var current = RouteAnalysis.Of(route, now).Current;
        Assert.NotNull(current);
        return Judge(route, now, current, spot);
    }

    /// <summary>Judges a spot against an explicit problem, then checks the promise (see the other overload).</summary>
    /// <param name="route">The route's start.</param>
    /// <param name="now">The timetable now.</param>
    /// <param name="current">The problem being solved.</param>
    /// <param name="spot">The spot.</param>
    /// <returns>The verdict.</returns>
    public static SpotVerdict Judge(RouteStart route, AccessInputs now, RouteProblem current, Spot spot)
    {
        var verdict = SpotJudge.Judge(route, now, current, spot);
        var after = spot.ApplyTo(now, verdict.Swap);
        var moved = new List<string> { spot.SectionId };
        if (verdict.Swap is not null) moved.Add(verdict.Swap.SectionId);
        Assert.Empty(VerdictCheck.Check(route, now, after, current, verdict, moved));
        return verdict;
    }

    /// <summary>Asserts there is exactly one harm of a kind and watch whose sections are the given ones (any order).</summary>
    /// <param name="harms">The harms.</param>
    /// <param name="kind">The kind.</param>
    /// <param name="watchId">The watch id, or null for a clash.</param>
    /// <param name="sectionIds">The section ids it must name.</param>
    /// <returns>The harm.</returns>
    public static Harm Has(IEnumerable<Harm> harms, HarmKind kind, string? watchId, params string[] sectionIds) =>
        Assert.Single(harms, h => h.Kind == kind && h.WatchId == watchId
            && h.SectionIds.Order(StringComparer.Ordinal).SequenceEqual(sectionIds.Order(StringComparer.Ordinal)));

    /// <summary>Asserts there is exactly one harm of a kind and watch, whatever sections it names.</summary>
    /// <param name="harms">The harms.</param>
    /// <param name="kind">The kind.</param>
    /// <param name="watchId">The watch id, or null for a clash.</param>
    /// <returns>The harm.</returns>
    public static Harm HasKind(IEnumerable<Harm> harms, HarmKind kind, string? watchId) =>
        Assert.Single(harms, h => h.Kind == kind && h.WatchId == watchId);

    /// <summary>Asserts two id collections hold the same ids, ignoring order.</summary>
    /// <param name="actual">The ids found.</param>
    /// <param name="expected">The ids expected.</param>
    public static void SameIds(IEnumerable<string> actual, params string[] expected) =>
        Assert.Equal(expected.Order(StringComparer.Ordinal).ToList(), actual.Order(StringComparer.Ordinal).ToList());
}
