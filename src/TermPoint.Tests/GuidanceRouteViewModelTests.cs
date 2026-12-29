using TermPoint.Data.Repositories;
using TermPoint.Models;
using TermPoint.Services;
using TermPoint.Services.Access;
using TermPoint.Services.Access.Guidance;
using TermPoint.ViewModels.Access;
using TermPoint.ViewModels.GridView;
using TermPoint.ViewModels.Management;
using Xunit;

namespace TermPoint.Tests;

/// <summary>
/// The route's view model (<see cref="GuidanceRouteViewModel"/>) driven as the grid drives it, over real repositories
/// and the app's access state: the "Also fix" box, the drag map's colours, and the line after a drop. Background work
/// is awaited by polling what the view reads.
///
/// <para>The timetable is <see cref="GuidanceAlsoFixTests"/>'s: W1 holds courses A and B, W2 holds A and C. A1 meets
/// Monday and Thursday at 9:00, A2 Wednesday 9:00, B1 Monday 9:00, C1 Thursday 9:00, so A1 is stranded in both watches.
/// The route is "I need to move this" on A1's Monday meeting. Moving that meeting alone to Tuesday 9:00 clears W1's
/// stranding only.</para>
/// </summary>
public sealed class GuidanceRouteViewModelTests : IDisposable
{
    /// <summary>How long background work may take before a test fails.</summary>
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(30);

    /// <summary>Tuesday 9:00, as (stored day, start).</summary>
    private static readonly (int Day, int Start) Tuesday9 = (2, 540);

    private readonly SettingsFileGuard _settingsGuard = new();
    private readonly ExtensionDataDbFixture _fx = new();
    private readonly SectionStore _store = new();
    private readonly AccessState _state;
    private readonly InstructorRepository _instructors;
    private readonly RoomRepository _rooms;
    private GuidanceRouteViewModel _vm;
    private readonly SchedulingEnvironmentValue _w1 = new() { Name = "W1", IsAccessWatch = true };
    private readonly SchedulingEnvironmentValue _w2 = new() { Name = "W2", IsAccessWatch = true };
    private readonly List<LegalStartTime> _legal =
        [new LegalStartTime { BlockLength = 1, StartTimes = Enumerable.Range(0, 19).Select(i => 480 + i * 30).ToList() }];
    private readonly string _fall;
    private readonly Section _a1;
    private readonly Section _d1;

    /// <summary>Seeds the timetable in the class remarks and builds the view model over the app's access state.</summary>
    public GuidanceRouteViewModelTests()
    {
        var db = _fx.Db;
        var sections = new SectionRepository(db);
        var courses = new CourseRepository(db);
        var env = new SchedulingEnvironmentRepository(db);
        var year = new AcademicYear { Name = "2025-2026" };
        new AcademicYearRepository(db).Insert(year);
        var fall = new Semester { AcademicYearId = year.Id, Name = "Fall", SortOrder = 0 };
        new SemesterRepository(db).Insert(fall);
        _fall = fall.Id;
        var lecture = new SchedulingEnvironmentValue { Name = "Lecture", IsComponent = true };
        env.Insert(SchedulingEnvironmentTypes.SectionType, lecture);
        env.Insert(SchedulingEnvironmentTypes.Tag, _w1);
        env.Insert(SchedulingEnvironmentTypes.Tag, _w2);
        foreach (var code in new[] { "A", "B", "C", "D" })
            courses.Insert(new Course { Id = "c-" + code, CalendarCode = code, Title = code, ComponentTypeIds = [lecture.Id] });

        Section Add(string course, string code, string[] tags, params (int Day, int Start)[] meetings)
        {
            var s = new Section
            {
                SemesterId = _fall, CourseId = "c-" + course, SectionCode = code, SectionTypeId = lecture.Id, TagIds = [.. tags],
                Schedule = meetings.Select(m => new SectionDaySchedule { Day = m.Day, StartMinutes = m.Start, DurationMinutes = 60 }).ToList(),
            };
            sections.Insert(s);
            return s;
        }
        _a1 = Add("A", "A1", [_w1.Id, _w2.Id], (1, 540), (4, 540));
        Add("A", "A2", [_w1.Id, _w2.Id], (3, 540));
        Add("B", "B1", [_w1.Id], (1, 540));
        Add("C", "C1", [_w2.Id], (4, 540));
        _d1 = Add("D", "D1", [], (5, 540));   // in no watch (shown, say, because its instructor is overlaid)

        _state = AccessStateTestSupport.For(db, _store, new GridChangeNotifier());
        _store.Reload(sections, [_fall]);
        _instructors = new InstructorRepository(db);
        _rooms = new RoomRepository(db);
        // The map's tests: the developer switch on (users get drag first, the map off; see SwitchMapOff).
        _vm = new GuidanceRouteViewModel(_state, _instructors, _rooms, showMap: true);
    }

    /// <summary>Replaces the view model with one whose map is off (drag first, as users get it), before any route starts.</summary>
    private void SwitchMapOff()
    {
        _vm.Stop();
        _vm = new GuidanceRouteViewModel(_state, _instructors, _rooms, showMap: false);
    }

    /// <summary>Ticks the line of one watch and presses Start, then waits for the no-map drag hint.</summary>
    /// <param name="watch">The watch whose stranding is ticked.</param>
    private async Task TickAndStartWithoutMap(SchedulingEnvironmentValue watch)
    {
        _vm.Choices.Single(c => c.Problem.WatchId == watch.Id).IsChecked = true;
        _vm.ConfirmChoicesCommand.Execute(null);
        await Until(() => _vm.BarText == GuidanceText.DragHintNoMap, "the no-map drag hint");
    }

    /// <summary>Stops the route and releases the database and the settings guard.</summary>
    public void Dispose()
    {
        _vm.Stop();
        _fx.Dispose();
        _settingsGuard.Dispose();
    }

    /// <summary>Waits until a condition holds, failing after <see cref="Patience"/>.</summary>
    /// <param name="condition">What the view would read.</param>
    /// <param name="what">What is waited for, for the failure message.</param>
    private async Task Until(Func<bool> condition, string what)
    {
        var deadline = DateTime.UtcNow + Patience;
        while (!condition())
        {
            Assert.True(DateTime.UtcNow < deadline, $"Timed out waiting for {what}; the bar says \"{_vm.BarText}\".");
            await Task.Delay(20);
        }
    }

    /// <summary>Starts the route on A1's Monday meeting and waits for the "Also fix" box.</summary>
    /// <param name="moveAlone">False to start with the pattern's map (Alt held on the right-click).</param>
    private async Task StartAndWaitForTheBox(bool moveAlone = true)
    {
        _vm.Start(_state.Current.Semesters[_fall], _a1.Id, 0, _legal, "Moving A A1", moveAlone);
        Assert.True(_vm.IsActive);
        await Until(() => _vm.IsChoosing, "the Also fix box");
    }

    /// <summary>Ticks the line of one watch, presses Start and waits for the drag hint.</summary>
    /// <param name="watch">The watch whose stranding is ticked.</param>
    private async Task TickAndStart(SchedulingEnvironmentValue watch)
    {
        _vm.Choices.Single(c => c.Problem.WatchId == watch.Id).IsChecked = true;
        _vm.ConfirmChoicesCommand.Execute(null);
        Assert.False(_vm.IsChoosing);
        await Until(() => _vm.BarText == GuidanceText.DragHint, "the drag hint");
    }

    /// <summary>Shows the map of A1's Monday meeting alone (as a click or a lift does), points at a spot and waits for its colour.</summary>
    /// <param name="spot">The spot pointed at.</param>
    /// <returns>Its colour on the map.</returns>
    private async Task<SpotLook> LookAt((int Day, int Start) spot)
    {
        _vm.ShowMap(_a1.Id, 0, moveAlone: true);
        _vm.Hover(spot.Day, spot.Start, moveAlone: true);
        await Until(() => _vm.SpotLooks.ContainsKey(spot), $"the colour of {spot}");
        Assert.Contains(_vm.Spots, s => (s.Day, s.StartMinutes) == spot);
        return _vm.SpotLooks[spot];
    }

    /// <summary>The box lists the section's two strandings, one per watch, unticked, and waits for Start.</summary>
    [Fact]
    public async Task TheBox_ListsTheSectionsProblems_Unticked()
    {
        await StartAndWaitForTheBox();

        Assert.Equal([_w1.Id, _w2.Id], _vm.Choices.Select(c => c.Problem.WatchId).ToArray());
        Assert.All(_vm.Choices, c =>
        {
            Assert.False(c.IsChecked);
            Assert.Equal(RouteProblemKind.Stranded, c.Problem.Kind);
            Assert.Contains("A A1", c.Text);
        });
        Assert.Empty(_vm.Spots);
    }

    /// <summary>Cancel in the box ends the route: no bar, no box.</summary>
    [Fact]
    public async Task TheBox_Cancel_EndsTheRoute()
    {
        await StartAndWaitForTheBox();

        _vm.CancelChoicesCommand.Execute(null);

        Assert.False(_vm.IsActive);
        Assert.False(_vm.IsChoosing);
        Assert.Empty(_vm.Choices);
    }

    /// <summary>W1's stranding ticked: Tuesday fixes it, so the map paints it green; W2's unticked one does not count.</summary>
    [Fact]
    public async Task TickingOneProblem_PaintsASpotThatFixesIt_Green()
    {
        await StartAndWaitForTheBox();
        await TickAndStart(_w1);

        Assert.Equal(SpotLook.Green, await LookAt(Tuesday9));
    }

    /// <summary>W2's stranding ticked: Tuesday leaves it, so the same spot is yellow. The ticks reach the route.</summary>
    [Fact]
    public async Task TickingTheOtherProblem_PaintsTheSameSpot_Yellow()
    {
        await StartAndWaitForTheBox();
        await TickAndStart(_w2);

        Assert.Equal(SpotLook.Yellow, await LookAt(Tuesday9));
    }

    /// <summary>
    /// A drop on the green spot: the drag's preview maps to the spot the map judged, the route works the drop out and
    /// the bar says "Done", naming the ticked problem as fixed; the map is cleared when the drag ends. A green spot that is not a swap has no partner.
    /// </summary>
    [Fact]
    public async Task ADropOnAGreenSpot_SaysDone()
    {
        await StartAndWaitForTheBox();
        await TickAndStart(_w1);
        Assert.Equal(SpotLook.Green, await LookAt(Tuesday9));
        var drag = new MeetingDragSession(_a1.Id, 0, _a1.Schedule, _legal);
        var preview = drag.Preview(Tuesday9.Day, Tuesday9.Start, free: false, moveAlone: true, 480, 1080);
        Assert.True(preview.CanDrop);

        Assert.Null(_vm.SwapFor(drag, preview));
        _vm.HideMap();
        Assert.Empty(_vm.Spots);
        _vm.Dropped(drag, preview);

        // W1's stranding was ticked, so the done line names it (approved wording, Greg, 2026-12-15).
        await Until(() => _vm.BarText == "Done: it's moved and no longer stranded in W1. Nothing TermPoint checks got worse.", "Done");
    }

    /// <summary>A drop on the spot that leaves the ticked problem: the bar names that problem as what is next.</summary>
    [Fact]
    public async Task ADropThatLeavesTheTickedProblem_SaysWhatIsNext()
    {
        await StartAndWaitForTheBox();
        await TickAndStart(_w2);
        Assert.Equal(SpotLook.Yellow, await LookAt(Tuesday9));
        var drag = new MeetingDragSession(_a1.Id, 0, _a1.Schedule, _legal);
        var preview = drag.Preview(Tuesday9.Day, Tuesday9.Start, free: false, moveAlone: true, 480, 1080);

        _vm.HideMap();
        _vm.Dropped(drag, preview);

        await Until(() => _vm.BarText.StartsWith("Next:", StringComparison.Ordinal), "the next problem");
        Assert.Contains("W2", _vm.BarText);
        Assert.Contains("A A1", _vm.BarText);
    }

    /// <summary>
    /// Dragging a section no watch covers while a route is on: there is nothing to judge but clashes, and the bar says so
    /// rather than "Can't judge. Not checked:" with no watch named (Greg's usability check, 2026-12-15).
    /// </summary>
    [Fact]
    public async Task DraggingASectionNoWatchCovers_SaysOnlyClashesAreChecked()
    {
        await StartAndWaitForTheBox();
        await TickAndStart(_w1);

        _vm.ShowMap(_d1.Id, 0, moveAlone: true);
        _vm.Hover(Tuesday9.Day, Tuesday9.Start, moveAlone: true);

        await Until(() => _vm.BarText.EndsWith(GuidanceText.NoWatchLine, StringComparison.Ordinal), "the no-watch line");
        // The bar's verdict and the spot's colour come from different workers: wait for the colour too (it raced under load).
        await Until(() => _vm.SpotLooks.ContainsKey(Tuesday9), "the colour of the spot");
        Assert.Equal(SpotLook.Yellow, _vm.SpotLooks[Tuesday9]);
    }

    /// <summary>
    /// The meeting the route began with counts as clicked: once the route is ready its map is shown and coloured without
    /// any click or drag, and the bar keeps the drag hint (the pointer is over no spot).
    /// </summary>
    [Fact]
    public async Task TheRoutesOwnMeeting_ShowsItsMapWithoutADrag()
    {
        await StartAndWaitForTheBox();
        await TickAndStart(_w1);

        await Until(() => _vm.MapSectionId == _a1.Id && _vm.Spots.Count > 0 && _vm.SpotLooks.Count == _vm.Spots.Count,
            "the route's own map, fully coloured");
        Assert.True(_vm.MapAlone);
        Assert.Equal(SpotLook.Green, _vm.SpotLooks[Tuesday9]);
        Assert.Equal(GuidanceText.DragHint, _vm.BarText);
    }

    /// <summary>Showing the map already shown (a click, then a lift of the same meeting) keeps its colours rather than starting over.</summary>
    [Fact]
    public async Task ShowingTheSameMapAgain_KeepsItsWork()
    {
        await StartAndWaitForTheBox();
        await TickAndStart(_w1);
        await Until(() => _vm.Spots.Count > 0 && _vm.SpotLooks.Count == _vm.Spots.Count, "the route's own map, fully coloured");
        var spots = _vm.Spots;
        int coloured = _vm.SpotLooks.Count;

        _vm.ShowMap(_a1.Id, 0, moveAlone: true);

        Assert.Same(spots, _vm.Spots);
        Assert.Equal(coloured, _vm.SpotLooks.Count);
    }

    /// <summary>Pointing at a spot shows its verdict; leaving every spot, then hiding the map, puts the route's status back.</summary>
    [Fact]
    public async Task LeavingTheSpots_OrHidingTheMap_ShowsTheStatusAgain()
    {
        await StartAndWaitForTheBox();
        await TickAndStart(_w1);
        Assert.Equal(SpotLook.Green, await LookAt(Tuesday9));
        await Until(() => _vm.BarText.StartsWith("Tue", StringComparison.Ordinal)
            && !_vm.BarText.EndsWith(GuidanceText.WorkingThisOut, StringComparison.Ordinal), "the spot's verdict");

        _vm.Unhover();
        Assert.Equal(GuidanceText.DragHint, _vm.BarText);

        _vm.HideMap();
        Assert.Null(_vm.MapSectionId);
        Assert.Empty(_vm.Spots);
        Assert.Equal(GuidanceText.DragHint, _vm.BarText);
    }

    /// <summary>
    /// Started with Alt held: the first map moves A1's pattern (Monday and Thursday at 9:00) together. Its spots are on
    /// Monday only (the pattern keeps its days) and name Thursday as the pattern's other day, so the view draws each spot
    /// there too. With W2's stranding ticked, Monday 10:00 is green: both meetings move to 10:00, clear of C1 on Thursday.
    /// </summary>
    [Fact]
    public async Task StartingWithTheAltRightClick_ShowsThePatternMap()
    {
        await StartAndWaitForTheBox(moveAlone: false);
        await TickAndStart(_w2);

        await Until(() => _vm.MapSectionId == _a1.Id && _vm.Spots.Count > 0 && _vm.SpotLooks.Count == _vm.Spots.Count,
            "the pattern map, fully coloured");
        Assert.False(_vm.MapAlone);
        Assert.Equal([4], _vm.MapOtherDays);
        Assert.EndsWith(", moving the MR pattern", _vm.Heading);
        Assert.All(_vm.Spots, s => Assert.Equal(1, s.Day));
        Assert.Equal(SpotLook.Green, _vm.SpotLooks[(1, 600)]);
    }

    /// <summary>
    /// Switching the shown map from the pattern to the meeting alone (an Alt press) works it out again: the spots may
    /// change day, no other day is named, and Monday 10:00 alone is yellow (Thursday 9:00 still meets C1).
    /// </summary>
    [Fact]
    public async Task SwitchingThePatternMapToTheMeetingAlone_WorksItOutAgain()
    {
        await StartAndWaitForTheBox(moveAlone: false);
        await TickAndStart(_w2);
        await Until(() => _vm.Spots.Count > 0 && !_vm.MapAlone, "the pattern map");

        _vm.ShowMap(_a1.Id, 0, moveAlone: true);

        Assert.True(_vm.MapAlone);
        Assert.Empty(_vm.MapOtherDays);
        Assert.DoesNotContain("pattern", _vm.Heading);
        await Until(() => _vm.Spots.Any(s => s.Day != 1) && _vm.SpotLooks.ContainsKey((1, 600)), "the meeting's own map");
        Assert.Equal(SpotLook.Yellow, _vm.SpotLooks[(1, 600)]);
    }

    // Drag first: the map switched off (Greg, 2026-12-21).

    /// <summary>
    /// With the map off, the route's own meeting shows no map once the route is ready, a click (ShowMap) shows none
    /// either, and the bar gives the no-map hint.
    /// </summary>
    [Fact]
    public async Task MapOff_TheRouteShowsNoMap_AndAClickShowsNone()
    {
        SwitchMapOff();
        await StartAndWaitForTheBox();
        await TickAndStartWithoutMap(_w1);

        _vm.ShowMap(_a1.Id, 0, moveAlone: true);

        Assert.False(_vm.ShowsMap);
        Assert.Null(_vm.MapSectionId);
        Assert.Empty(_vm.Spots);
        Assert.Equal(GuidanceText.DragHintNoMap, _vm.BarText);
    }

    /// <summary>
    /// With the map off, a held meeting resting on Tuesday 9:00 gets that place's verdict in the box by the pointer (the
    /// route has no seats, so the first stage is already complete: no progress mark), the bar keeps the route's hint, and
    /// nothing is listed or coloured.
    /// </summary>
    [Fact]
    public async Task MapOff_RestingOnAPlace_ShowsItsVerdict_WithNothingColoured()
    {
        SwitchMapOff();
        await StartAndWaitForTheBox();
        await TickAndStartWithoutMap(_w1);

        _vm.Hold(_a1.Id, 0, moveAlone: true);
        _vm.Hover(Tuesday9.Day, Tuesday9.Start, moveAlone: true);

        // W1's ticked stranding is fixed (green, with why); W2 is unchanged (yellow). No progress line: no seats here.
        await Until(() => _vm.PointerRows.Count > 0 && _vm.PointerLine is null, "Tuesday's rows");
        Assert.Equal([new PlaceRow(PlaceLook.Better, "W1", "No longer strands A A1; room for about 100% of the students it could hold (was 50%)"), new PlaceRow(PlaceLook.Same, "W2", GuidanceText.NothingChangedText)],
            _vm.PointerRows);
        Assert.Null(_vm.PointerLine);
        Assert.False(_vm.PointerLineIsBad);
        Assert.Equal(GuidanceText.DragHintNoMap, _vm.BarText);
        Assert.Null(_vm.MapSectionId);
        Assert.Empty(_vm.Spots);
        Assert.Empty(_vm.SpotLooks);
    }

    /// <summary>
    /// With the map off and W2's stranding ticked, Friday 10:00 does not fix it (W2 yellow) but unstrands A1 for W1, which the
    /// user did not ask for: a green dot, not a check. Leaving every place empties the pointer's box.
    /// </summary>
    [Fact]
    public async Task MapOff_MovingOn_ShowsTheNewPlace_AndLeavingShowsTheStatus()
    {
        SwitchMapOff();
        await StartAndWaitForTheBox();
        await TickAndStartWithoutMap(_w2);
        _vm.Hold(_a1.Id, 0, moveAlone: true);

        _vm.Hover(Tuesday9.Day, Tuesday9.Start, moveAlone: true);
        _vm.Hover(5, 600, moveAlone: true);   // Friday 10:00

        await Until(() => _vm.PointerRows.Count > 0 && _vm.PointerLine is null, "Friday's rows");
        Assert.Equal([new PlaceRow(PlaceLook.Improved, "W1", "No longer strands A A1; slates would no longer all use A A2; "
            + "room for about 100% of the students it could hold (was 50%)"), new PlaceRow(PlaceLook.Same, "W2", GuidanceText.NothingChangedText)], _vm.PointerRows);
        Assert.False(_vm.PointerLineIsBad);
        _vm.Unhover();
        Assert.Empty(_vm.PointerRows);
        Assert.Null(_vm.PointerLine);
        Assert.Equal(GuidanceText.DragHintNoMap, _vm.BarText);
    }

    /// <summary>
    /// With the map off, a drop where the pointer rested uses that verdict as its promise: the route works the drop out
    /// and says "Done" with no disagreement line.
    /// </summary>
    [Fact]
    public async Task MapOff_ADropWhereThePointerRested_SaysDone()
    {
        SwitchMapOff();
        await StartAndWaitForTheBox();
        await TickAndStartWithoutMap(_w1);
        _vm.Hold(_a1.Id, 0, moveAlone: true);
        _vm.Hover(Tuesday9.Day, Tuesday9.Start, moveAlone: true);
        await Until(() => _vm.PointerRows.Count > 0 && _vm.PointerLine is null, "Tuesday's rows");
        var drag = new MeetingDragSession(_a1.Id, 0, _a1.Schedule, _legal);
        var preview = drag.Preview(Tuesday9.Day, Tuesday9.Start, free: false, moveAlone: true, 480, 1080);

        Assert.Null(_vm.SwapFor(drag, preview));
        _vm.HideMap();
        Assert.Empty(_vm.PointerRows);
        _vm.Dropped(drag, preview);

        await Until(() => _vm.BarText == "Done: it's moved and no longer stranded in W1. Nothing TermPoint checks got worse.", "Done");
    }
}
