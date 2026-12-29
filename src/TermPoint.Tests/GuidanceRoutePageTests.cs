using Moq;
using TermPoint.Data;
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
/// The route's page of the Access tab (Greg, 2026-12-22): what it checks, its steps, "Back to here", "Back to start", and
/// what an undo, an edit and a save do to it. Driven as the grid drives it, over a real <see cref="SectionHistory"/>: each
/// move is saved as an undo step and the store reloaded before the route is told of the drop.
///
/// <para>The timetable is <see cref="GuidanceAlsoFixTests"/>'s: W1 holds courses A and B, W2 holds A and C. A1 meets Monday
/// and Thursday at 9:00, A2 Wednesday 9:00, B1 Monday 9:00, C1 Thursday 9:00, so A1 is stranded in both watches. D1 (Friday
/// 9:00) is in no watch and has A1's instructor. The route is "I need to move this" on A1's Monday meeting.</para>
///
/// <para>Each test runs under <see cref="OneThread"/>: the route reads the database when it follows an undo, which the app
/// does on the UI thread. Without a single thread here, that read overlapped the test's own use of the connection.</para>
/// </summary>
public sealed class GuidanceRoutePageTests : IDisposable
{
    /// <summary>How long background work may take before a test fails.</summary>
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(30);

    private const string DoneLine = "Done: it's moved and no longer stranded in W1. Nothing TermPoint checks got worse.";

    private readonly SettingsFileGuard _settingsGuard = new();
    private readonly string _dir = Path.Combine(Path.GetTempPath(), $"routepage_{Guid.NewGuid():N}");
    private readonly SectionHistoryTests.FakeSignals _signals = new();
    private readonly Card _card = new();
    private readonly DatabaseContext _db;
    private readonly SectionRepository _sections;
    private readonly SectionStore _store = new();
    private readonly SemesterContext _semesters = new();
    private readonly SectionHistory _history;
    private readonly AccessState _state;
    private readonly GuidanceRouteViewModel _vm;
    private readonly SchedulingEnvironmentValue _w1 = new() { Name = "W1", IsAccessWatch = true };
    private readonly SchedulingEnvironmentValue _w2 = new() { Name = "W2", IsAccessWatch = true };
    private readonly List<LegalStartTime> _legal =
        [new LegalStartTime { BlockLength = 1, StartTimes = Enumerable.Range(0, 19).Select(i => 480 + i * 30).ToList() }];
    private readonly string _fall;
    private readonly string _a1;
    private readonly string _d1;

    /// <summary>Seeds the timetable in the class remarks, starts a clean undo history and builds the route over both.</summary>
    public GuidanceRoutePageTests()
    {
        Directory.CreateDirectory(_dir);
        _db = new DatabaseContext(Path.Combine(_dir, "wc.db"),
            onFirstWrite: () => _signals.RaiseBecameDirty(), onEveryWrite: () => _signals.EditGeneration++);
        _sections = new SectionRepository(_db);
        _history = new SectionHistory(_db, _store, _sections, _semesters, _card, _signals, new Mock<IAppLogger>().Object);

        var years = new AcademicYearRepository(_db);
        var sems = new SemesterRepository(_db);
        var courses = new CourseRepository(_db);
        var env = new SchedulingEnvironmentRepository(_db);
        var instructors = new InstructorRepository(_db);
        var year = new AcademicYear { Name = "2025-2026" };
        years.Insert(year);
        var fall = new Semester { AcademicYearId = year.Id, Name = "Fall", SortOrder = 0 };
        sems.Insert(fall);
        _fall = fall.Id;
        var lecture = new SchedulingEnvironmentValue { Name = "Lecture", IsComponent = true };
        env.Insert(SchedulingEnvironmentTypes.SectionType, lecture);
        env.Insert(SchedulingEnvironmentTypes.Tag, _w1);
        env.Insert(SchedulingEnvironmentTypes.Tag, _w2);
        foreach (var code in new[] { "A", "B", "C", "D" })
            courses.Insert(new Course { Id = "c-" + code, CalendarCode = code, Title = code, ComponentTypeIds = [lecture.Id] });
        var smith = new Instructor { FirstName = "Sam", LastName = "Smith", Initials = "SS" };
        instructors.Insert(smith);

        string Add(string course, string code, string[] tags, bool taughtBySmith, params (int Day, int Start)[] meetings)
        {
            var s = new Section
            {
                SemesterId = _fall, CourseId = "c-" + course, SectionCode = code, SectionTypeId = lecture.Id, TagIds = [.. tags],
                Schedule = meetings.Select(m => new SectionDaySchedule { Day = m.Day, StartMinutes = m.Start, DurationMinutes = 60 }).ToList(),
                InstructorAssignments = taughtBySmith ? [new InstructorAssignment { InstructorId = smith.Id }] : [],
            };
            _sections.Insert(s);
            return s.Id;
        }
        using (_history.PauseRecording())
        {
            _a1 = Add("A", "A1", [_w1.Id, _w2.Id], true, (1, 540), (4, 540));
            Add("A", "A2", [_w1.Id, _w2.Id], false, (3, 540));
            Add("B", "B1", [_w1.Id], false, (1, 540));
            Add("C", "C1", [_w2.Id], false, (4, 540));
            _d1 = Add("D", "D1", [], true, (5, 540));
        }
        _semesters.Reload(years, sems, year.Id, new HashSet<string> { _fall });
        _signals.Save(_history);

        _state = AccessStateTestSupport.For(_db, _store, new GridChangeNotifier());
        _store.Reload(_sections, [_fall]);
        _vm = new GuidanceRouteViewModel(_state, instructors, new RoomRepository(_db), showMap: false, history: _history);
    }

    /// <summary>Stops the route and releases the database, its folder and the settings guard.</summary>
    public void Dispose()
    {
        _vm.Stop();
        _history.Dispose();
        _db.Dispose();
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        try { Directory.Delete(_dir, true); } catch (IOException) { /* a leftover temp folder is harmless */ }
        _settingsGuard.Dispose();
    }

    /// <summary>Waits until a condition holds, failing after <see cref="Patience"/>.</summary>
    /// <param name="condition">What the page would read.</param>
    /// <param name="what">What is waited for, for the failure message.</param>
    private async Task Until(Func<bool> condition, string what)
    {
        var deadline = DateTime.UtcNow + Patience;
        while (!condition())
        {
            Assert.True(DateTime.UtcNow < deadline, $"Timed out waiting for {what}; the page says \"{_vm.BarText}\".");
            await Task.Delay(20);
        }
    }

    /// <summary>Starts the route on A1's Monday meeting with W1's stranding ticked, and waits until it is ready.</summary>
    private async Task Start()
    {
        _vm.Start(_state.Current.Semesters[_fall], _a1, 0, _legal, "Moving A A1");
        await Until(() => _vm.IsChoosing, "the Also fix box");
        _vm.Choices.Single(c => c.Problem.WatchId == _w1.Id).IsChecked = true;
        _vm.ConfirmChoicesCommand.Execute(null);
        await Until(() => _vm.BarText == GuidanceText.DragHintNoMap, "the drag hint");
    }

    /// <summary>Drops a meeting as the grid does: saved as one undo step, the store reloaded, then the route told.</summary>
    /// <param name="sectionId">The section.</param>
    /// <param name="meeting">The meeting's index.</param>
    /// <param name="day">The new day.</param>
    /// <param name="start">The new start.</param>
    /// <param name="label">The undo step's label.</param>
    private void Drop(string sectionId, int meeting, int day, int start, string label)
    {
        var section = _sections.GetById(sectionId)!;
        var drag = new MeetingDragSession(sectionId, meeting, section.Schedule, _legal);
        var preview = drag.Preview(day, start, free: false, moveAlone: true, 480, 1080);
        Assert.True(preview.CanDrop);
        _vm.Hold(sectionId, meeting, moveAlone: true);
        _vm.HideMap();
        Edit(section, label, s => s.Schedule = preview.Result.Schedule!);
        _vm.Dropped(drag, preview);
    }

    /// <summary>Saves a change to a section as one undo step and reloads the store.</summary>
    /// <param name="section">The section.</param>
    /// <param name="label">The step's label.</param>
    /// <param name="change">The change.</param>
    private void Edit(Section section, string label, Action<Section> change)
    {
        change(section);
        _history.Record(label, () => _sections.Update(section));
        _store.Reload(_sections, [_fall]);
    }

    /// <summary>The day and start of one meeting as saved.</summary>
    private (int Day, int Start) Saved(string sectionId, int meeting)
    {
        var m = _sections.GetById(sectionId)!.Schedule[meeting];
        return (m.Day, m.StartMinutes);
    }

    /// <summary>A route just begun: both watches unchanged, no steps, the button says "Stop here", no bar under the grid.</summary>
    [Fact]
    public void AtTheStart_NothingIsWorse_AndThereAreNoSteps() => OneThread.Run(async () =>
    {
        await Start();

        Assert.Equal([new PlaceRow(PlaceLook.Same, "W1", GuidanceText.NothingChangedText), new PlaceRow(PlaceLook.Same, "W2", GuidanceText.NothingChangedText)], _vm.CheckingRows);
        Assert.Null(_vm.CheckingNote);
        Assert.False(_vm.HasSteps);
        Assert.Equal("Stop here", _vm.EndText);
        Assert.False(_vm.ShowsBar);
    });

    /// <summary>A drop that fixes the ticked problem: W1 gets the check, the step is listed, and the button says "Done".</summary>
    [Fact]
    public void ADropThatFixes_ShowsTheCheck_TheStep_AndDone() => OneThread.Run(async () =>
    {
        await Start();

        Drop(_a1, 0, 2, 540, "Move A A1");

        await Until(() => _vm.BarText == DoneLine, "Done");
        Assert.Equal([new PlaceRow(PlaceLook.Better, "W1", "No longer strands A A1; room for about 100% of the students it could hold (was 50%)"), new PlaceRow(PlaceLook.Same, "W2", GuidanceText.NothingChangedText)],
            _vm.CheckingRows);
        Assert.Equal([new RouteStep(1, "Move A A1", null)], _vm.Steps);
        Assert.Equal("Done", _vm.EndText);
        Assert.Equal("Undoes every change since you started, 1 step.", _vm.BackToStartTip);
    });

    /// <summary>"Back to here" on the first step undoes the later ones, an edit made elsewhere among them, and keeps the step itself.</summary>
    [Fact]
    public void BackToHere_UndoesTheLaterSteps_AndKeepsTheRoute() => OneThread.Run(async () =>
    {
        await Start();
        Drop(_a1, 0, 2, 540, "Move A A1");
        await Until(() => _vm.BarText == DoneLine, "Done");
        Edit(_sections.GetById(_d1)!, "Edit D D1", s => s.Schedule[0].StartMinutes = 600);
        Drop(_a1, 1, 5, 780, "Move A A1 again");
        Assert.Equal(["Move A A1", "Edit D D1", "Move A A1 again"], _vm.Steps.Select(s => s.Label));
        Assert.Equal([false, false, true], _vm.Steps.Select(s => s.IsLast));

        _vm.BackToCommand.Execute(_vm.Steps[0]);

        Assert.Equal((2, 540), Saved(_a1, 0));
        Assert.Equal((4, 540), Saved(_a1, 1));
        Assert.Equal((5, 540), Saved(_d1, 0));
        Assert.Equal(["Move A A1"], _vm.Steps.Select(s => s.Label));
        Assert.True(_vm.IsActive);
        await Until(() => _vm.BarText == DoneLine && _vm.CheckingRows.Any(r => r.IsBetter), "Done again");
    });

    /// <summary>"Back to start" undoes the route's steps only (one made before it stays) and ends the route.</summary>
    [Fact]
    public void BackToStart_UndoesTheRoute_NotWhatCameBefore_AndEndsIt() => OneThread.Run(async () =>
    {
        Edit(_sections.GetById(_d1)!, "Edit D D1", s => s.Schedule[0].StartMinutes = 600);
        await Start();
        Assert.False(_vm.HasSteps);
        Drop(_a1, 0, 2, 540, "Move A A1");
        Drop(_a1, 1, 5, 780, "Move A A1 again");

        _vm.BackToStartCommand.Execute(null);

        Assert.Equal((1, 540), Saved(_a1, 0));
        Assert.Equal((4, 540), Saved(_a1, 1));
        Assert.Equal((5, 600), Saved(_d1, 0));
        Assert.Equal(["Edit D D1"], _history.UndoableSteps.Select(s => s.Label));
        Assert.False(_vm.IsActive);
    });

    /// <summary>With a section card open the undo is refused: nothing moves, the route stays, and the page says why.</summary>
    [Fact]
    public void BackToStart_WithACardOpen_IsRefused_AndSaysWhy() => OneThread.Run(async () =>
    {
        await Start();
        Drop(_a1, 0, 2, 540, "Move A A1");
        _card.OpenCardHeading = "D D1";

        _vm.BackToStartCommand.Execute(null);

        Assert.Equal((2, 540), Saved(_a1, 0));
        Assert.True(_vm.IsActive);
        Assert.True(_vm.HasSteps);
        Assert.Contains("D D1", _vm.UndoMessage);
    });

    /// <summary>The app's own Undo takes the move back: the page stops saying "Done" without another meeting being lifted.</summary>
    [Fact]
    public void AnUndo_IsFollowed() => OneThread.Run(async () =>
    {
        await Start();
        Drop(_a1, 0, 2, 540, "Move A A1");
        await Until(() => _vm.BarText == DoneLine, "Done");

        _history.Undo();

        await Until(() => _vm.BarText.StartsWith("Next: ") && _vm.EndText == "Stop here", "what is next");
        Assert.False(_vm.HasSteps);
        Assert.Equal([PlaceLook.Same, PlaceLook.Same], _vm.CheckingRows.Select(r => r.Look));
    });

    /// <summary>A save empties the undo history, so it ends the route; the move stays.</summary>
    [Fact]
    public void ASave_EndsTheRoute() => OneThread.Run(async () =>
    {
        await Start();
        Drop(_a1, 0, 2, 540, "Move A A1");
        await Until(() => _vm.BarText == DoneLine, "Done");

        _signals.Save(_history);

        Assert.False(_vm.IsActive);
        Assert.False(_vm.HasSteps);
        Assert.Equal((2, 540), Saved(_a1, 0));
    });

    /// <summary>
    /// A move that fixes the problem but double-books the instructor is not "Done": the clash is named as what is next
    /// and has its own red row.
    /// </summary>
    [Fact]
    public void AMoveThatDoubleBooksTheInstructor_IsNotDone() => OneThread.Run(async () =>
    {
        await Start();

        Drop(_a1, 0, 5, 540, "Move A A1");   // Friday 9:00, where Smith teaches D1

        await Until(() => _vm.BarText.StartsWith("Next: Instructor clash"), "the clash");
        Assert.Equal("Stop here", _vm.EndText);
        Assert.Contains(_vm.CheckingRows, r => r.IsWorse && r.Name == "Instructor clash" && r.Reason!.StartsWith("Smith"));
        Assert.Contains(_vm.CheckingRows, r => r.IsBetter && r.Name == "W1");
    });

    /// <summary>
    /// The Access tab turns to the route's page when a route starts, can leave it for the list with the route still on and
    /// come back, and returns to the list when the route ends.
    /// </summary>
    [Fact]
    public void TheAccessTab_FollowsTheRoute() => OneThread.Run(async () =>
    {
        var env = new SchedulingEnvironmentRepository(_db);
        var notifier = new GridChangeNotifier();
        var setup = new AccessSetupService(_db, env, new CourseRepository(_db), _sections, new AccessChecksSetupRepository(_db),
            _state, notifier, () => true);
        var tab = AccessStateTestSupport.TabFor(_db, _state, _semesters, _store,
            new AccessWatchToggler(env, _state, notifier, () => true), setup, out _, _vm);
        Assert.True(tab.IsListPage);

        await Start();
        Assert.True(tab.IsRoutePage);
        tab.LeaveRoutePageCommand.Execute(null);
        Assert.True(tab.IsListPage);
        Assert.True(_vm.IsActive);
        tab.ShowRoutePageCommand.Execute(null);
        Assert.True(tab.IsRoutePage);
        _vm.StopCommand.Execute(null);
        Assert.True(tab.IsListPage);
        tab.ShowRoutePageCommand.Execute(null);
        Assert.True(tab.IsListPage);
    });

    /// <summary>
    /// The over-capacity setting is locked while a route is on (a route compares now with its start, so a change would be
    /// credited to the user's moves): nothing is saved, the hover says why, and it opens again when the route ends.
    /// </summary>
    [Fact]
    public void TheOverCapacitySetting_IsLockedWhileARouteIsOn() => OneThread.Run(async () =>
    {
        var env = new SchedulingEnvironmentRepository(_db);
        var notifier = new GridChangeNotifier();
        var seats = new AccessSeatSettingsRepository(_db);
        var setup = new AccessSetupService(_db, env, new CourseRepository(_db), _sections, new AccessChecksSetupRepository(_db),
            _state, notifier, () => true);
        var tab = AccessStateTestSupport.TabFor(_db, _state, _semesters, _store,
            new AccessWatchToggler(env, _state, notifier, () => true, seats), setup, out _, _vm);
        Assert.True(tab.CanChangeOverage);

        await Start();
        Assert.False(tab.CanChangeOverage);
        Assert.Equal(AccessText.OverageOnRouteTip, tab.OverageTip);
        tab.OverageText = "10";
        tab.CommitOverageCommand.Execute(null);
        Assert.Equal(0, seats.GetOveragePercent());
        Assert.Equal("0", tab.OverageText);

        _vm.StopCommand.Execute(null);
        Assert.True(tab.CanChangeOverage);
        tab.OverageText = "10";
        tab.CommitOverageCommand.Execute(null);
        Assert.Equal(10, seats.GetOveragePercent());
    });

    /// <summary>A section list with a card open or not.</summary>
    private sealed class Card : ISectionCardState
    {
        /// <inheritdoc/>
        public string? OpenCardHeading { get; set; }

        /// <inheritdoc/>
        public event Action? OpenCardChanged { add { } remove { } }
    }
}
