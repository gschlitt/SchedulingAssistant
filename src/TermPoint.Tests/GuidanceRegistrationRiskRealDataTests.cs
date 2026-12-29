using System.Diagnostics;
using TermPoint.Data;
using TermPoint.Data.Repositories;
using TermPoint.Services;
using TermPoint.Services.Access;
using TermPoint.Services.Access.Guidance;
using TermPoint.ViewModels.Access;
using TermPoint.ViewModels.GridView;
using TermPoint.ViewModels.Management;
using Xunit;
using Xunit.Abstractions;

namespace TermPoint.Tests;

/// <summary>
/// Registration risk on a real timetable, end to end short of the window (Greg, 2026-12-27: "This really needs
/// integration testing in the actual app, not just the contrived tests"): a watch's "Students choose their own sections"
/// box and Registration Goal are saved as the watch's page saves them, then the route's view model is driven as the grid
/// drives it, and the rows by the pointer are read.
///
/// <para>The timetable is the University of Victoria's Spring engineering data (public, scraped), on a temporary copy;
/// the tests skip where it is missing. The move was found by a probe over the first year's sections on 2026-12-28. New
/// data may need new moves: one that no longer raises the risk is not by itself a fault.</para>
/// </summary>
public sealed class GuidanceRegistrationRiskRealDataTests(ITestOutputHelper output) : IDisposable
{
    private const string UVic = @"C:\ProgramData\TermPoint\UVIC\ENG-TT.db";
    private const string Ubc = @"C:\ProgramData\TermPoint\DEMO\FAS-TT.db";
    private const string GeorgiaTech = @"C:\ProgramData\TermPoint\GT\ENGR-TT.db";

    /// <summary>How long the registration check may take before a test fails (it runs last, after the seats).</summary>
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(60);

    private readonly SettingsFileGuard _settingsGuard = new();
    private readonly string _copy = Path.Combine(Path.GetTempPath(), $"guidance-risk-{Guid.NewGuid():N}.db");

    /// <summary>Deletes the copy.</summary>
    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        foreach (var f in new[] { _copy, _copy + "-wal", _copy + "-shm" })
            try { File.Delete(f); } catch { /* best effort */ }
        _settingsGuard.Dispose();
    }

    /// <summary>The first year, with the check at its largest: a lab moved from Wednesday to Thursday 13:00 raises the risk.</summary>
    [FactRequiresDbFile(UVic)]
    public async Task FirstYear_MovingALab_ShowsRegistrationRisk()
    {
        var rows = await RowsFor("ENG-Y1", studentsChoose: true, goal: 446, "CHEM150", "B02", day: 4, startMinutes: 13 * 60);

        Assert.Contains(rows, r => r is { Name: "ENG-Y1", IsWorse: true } && r.Reason.EndsWith("of 446 students could be left without a full slate (was 0)", StringComparison.Ordinal));
    }

    /// <summary>The same move without a goal: the sections have capacities, so the drag says a goal is missing, as the watch's page does, and claims no risk.</summary>
    [FactRequiresDbFile(UVic)]
    public async Task WithoutAGoal_TheSameMoveSaysItWasNotChecked()
    {
        var rows = await RowsFor("ENG-Y1", studentsChoose: true, goal: null, "CHEM150", "B02", day: 4, startMinutes: 13 * 60);

        Assert.Contains(rows, r => r is { Name: "ENG-Y1", Look: PlaceLook.Unknown } && r.Reason == GuidanceText.RiskNeedsGoalReason);
        Assert.DoesNotContain(rows, r => r.Reason.Contains("without a full slate", StringComparison.Ordinal));
    }

    /// <summary>The same move with the box unticked, as every scraped database starts: the goal alone brings no registration check.</summary>
    [FactRequiresDbFile(UVic)]
    public async Task WithTheBoxUnticked_TheSameMoveShowsNoRisk()
    {
        var rows = await RowsFor("ENG-Y1", studentsChoose: false, goal: 446, "CHEM150", "B02", day: 4, startMinutes: 13 * 60);

        Assert.DoesNotContain(rows, r => r.Reason.Contains("Registration risk", StringComparison.Ordinal));
    }

    /// <summary>
    /// The watch's own problem in its detail, with the cause, on Georgia Tech's third-year mechanical watch with its goal at
    /// the most it can hold: the trap the 2026-12-19 probe found with prices (ME3017R A01 against ME3345R C01).
    /// </summary>
    [FactRequiresDbFile(GeorgiaTech)]
    public void ThirdYearMechanical_ListsTheRiskAndItsCause() =>
        Assert.StartsWith("Registration risk: about 5 of 185 students could be left without a full slate. "
            + "ME3017R A01 students can register only in ME3345R A01, B01 or D02. ", ListedRisk(GeorgiaTech, "ME-Y3", 185));

    /// <summary>
    /// The first year after the lab's move, in Greg's words: labs B02 to B04 clash with lecture A02, so its students depend on
    /// the other three, and lecture A01's can take any lab.
    /// </summary>
    [FactRequiresDbFile(UVic)]
    public void FirstYear_AfterTheMove_NamesTheLectureThatDependsOnThreeLabs() =>
        Assert.EndsWith("of 446 students could be left without a full slate. ENGR141 A02 students can register only in CHEM150 B01, B05 or B06. "
            + "ENGR141 A01 students can also register in those sections, in addition to other options. "
            + "If too many CHEM150 seats go to A01 students, A02 students will be left without a CHEM150 lab.",
            ListedRisk(UVic, "ENG-Y1", 446, ("CHEM150", "B02", 4, 13 * 60)));

    /// <summary>UBC's timetable has no capacities, so the sections are taken to be similar in size, and the line gives a share; no goal is needed.</summary>
    [FactRequiresDbFile(Ubc)]
    public void WithoutCapacitiesOrAGoal_TheRiskAssumesSimilarSizes() =>
        Assert.StartsWith("Registration risk: about 1 in ", ListedRisk(Ubc, "ENPH-Y3", null));

    /// <summary>A watch whose cause can't be told by its sections: the prices name the two sets of labs (the page's line once the answer is in).</summary>
    [FactRequiresDbFile(Ubc)]
    public void WhenNoSectionsCanBeNamed_ThePricesNameTwoCourseParts() =>
        Assert.EndsWith(" students could be left without a full slate. The main cause is how EOSC210 labs and EOSC220 labs fit together. "
            + "Earlier registering students can take seats that later registering students needed, until no full slate can use both the seats left in one and the seats left in the other.",
            ListedRisk(Ubc, "GEOE-Y2", null));

    /// <summary>Two watches short of seats in a course that is too small for both: it says so, and offers no fix (Greg, 2026-12-29).</summary>
    [FactRequiresDbFile(GeorgiaTech)]
    public void FirstYears_TooManyForOneCourse_OfferNoFix()
    {
        var shortage = Assert.Single(Listed(GeorgiaTech, "NRE-Y1", 400, ("ME-Y1", 450)), f => f.Problem!.Problem.Kind == RouteProblemKind.SeatShortage);

        Assert.Matches("^Seats for 824 of 850 students \\(the Registration Goals of NRE-Y1 and ME-Y1 together\\): "
            + "there aren't enough seats in MATH1552 .+ and MATH1552 .+\\. No move adds seats\\.$", AccessText.Plain(shortage.Text));
        Assert.False(shortage.Problem!.HasOptions);
        Assert.False(shortage.Problem.CanFix);
    }

    /// <summary>The registration risk listed in a watch's detail, its box ticked and no other watch with a goal.</summary>
    /// <param name="path">The database; a copy is used.</param>
    /// <param name="watchName">The watch.</param>
    /// <param name="goal">Its Registration Goal; null for none.</param>
    /// <param name="move">A section whose first meeting is saved at another day (1 = Monday) and start first; null for none.</param>
    /// <returns>The line.</returns>
    private string ListedRisk(string path, string watchName, int? goal, (string Course, string Code, int Day, int Start)? move = null) =>
        Assert.Single(Listed(path, watchName, goal, move: move).Select(f => AccessText.Plain(f.Text)),
            l => l.StartsWith("Registration risk: ", StringComparison.Ordinal));

    /// <summary>The problems listed in a watch's detail; the arguments are those of <see cref="ListedRisk"/>.</summary>
    /// <param name="alsoWithGoal">Another watch with a goal; null for none.</param>
    private IReadOnlyList<AccessFlagViewModel> Listed(string path, string watchName, int? goal, (string Name, int Goal)? alsoWithGoal = null,
        (string Course, string Code, int Day, int Start)? move = null)
    {
        File.Copy(path, _copy);
        using var db = new DatabaseContext(_copy);
        var sections = new SectionRepository(db);
        var env = new SchedulingEnvironmentRepository(db);
        var store = new SectionStore();
        var notifier = new GridChangeNotifier();
        var state = AccessStateTestSupport.For(db, store, notifier);
        var semester = new SemesterRepository(db).GetAll().First(s => sections.GetAll(s.Id).Count > 0);
        var tag = env.GetAll(SchedulingEnvironmentTypes.Tag).Single(t => t.Name == watchName);
        foreach (var other in env.GetAll(SchedulingEnvironmentTypes.Tag).Where(t => t.WatchStudents is not null && t.Id != tag.Id))
        {
            other.WatchStudents = null;   // the goals saved in the file may change; this watch alone is the case
            env.Update(other);
        }
        tag.IsAccessWatch = true;   // some of the files have the tag but not the watch
        env.Update(tag);
        var toggler = new AccessWatchToggler(env, state, notifier, () => true);
        toggler.SetStudentsChoose(tag.Id, true);
        toggler.SetStudents(tag.Id, goal);
        if (alsoWithGoal is { } also)
            toggler.SetStudents(env.GetAll(SchedulingEnvironmentTypes.Tag).Single(t => t.Name == also.Name).Id, also.Goal);
        if (move is { } m)
        {
            var courseId = new CourseRepository(db).GetAll().Single(c => c.CalendarCode == m.Course).Id;
            var section = sections.GetAll(semester.Id).Single(s => s.CourseId == courseId && s.SectionCode == m.Code);
            section.Schedule[0].Day = m.Day;
            section.Schedule[0].StartMinutes = m.Start;
            sections.Update(section);
        }
        var semesters = new SemesterContext();
        var route = new GuidanceRouteViewModel(state, new InstructorRepository(db), new RoomRepository(db), showMap: false);
        var picture = new AccessPicture(state);
        var problems = new WatchProblemList(state, toggler, semesters, new LegalStartTimeRepository(db), route);
        var detail = new AccessWatchDetailViewModel(picture, state, toggler, semesters, new CampusRepository(db), store, problems);
        semesters.Reload(new AcademicYearRepository(db), new SemesterRepository(db), semester.AcademicYearId, new HashSet<string> { semester.Id });
        store.Reload(sections, [semester.Id]);
        picture.OpenWatch(tag.Id);

        output.WriteLine(string.Join("\n", detail.Flags.Select(f => AccessText.Plain(f.Text))));
        return detail.Flags.Where(f => f.Problem is not null).ToList();
    }

    /// <summary>Saves the watch's settings, starts a route on a section's first meeting and rests on a place until every check has run.</summary>
    /// <param name="watchName">The watch.</param>
    /// <param name="studentsChoose">Whether its "Students choose their own sections" box is ticked.</param>
    /// <param name="goal">Its Registration Goal; null for none.</param>
    /// <param name="course">The dragged section's course.</param>
    /// <param name="code">The dragged section's code.</param>
    /// <param name="day">The day rested on (1 = Monday).</param>
    /// <param name="startMinutes">The start rested on.</param>
    /// <returns>The rows by the pointer once nothing is being checked any more.</returns>
    private async Task<IReadOnlyList<PlaceRow>> RowsFor(string watchName, bool studentsChoose, int? goal, string course, string code,
        int day, int startMinutes)
    {
        File.Copy(UVic, _copy);
        using var db = new DatabaseContext(_copy);
        var sections = new SectionRepository(db);
        var env = new SchedulingEnvironmentRepository(db);
        var store = new SectionStore();
        var notifier = new GridChangeNotifier();
        var state = AccessStateTestSupport.For(db, store, notifier);
        var semester = new SemesterRepository(db).GetAll().Single(s => sections.GetAll(s.Id).Count > 0);
        store.Reload(sections, [semester.Id]);

        SemesterAccess Access() => state.Current.Semesters[semester.Id];
        var watchId = Access().Watches.Single(w => w.Tag.Name == watchName).Tag.Id;
        var toggler = new AccessWatchToggler(env, state, notifier, () => true);
        toggler.SetStudentsChoose(watchId, studentsChoose);
        toggler.SetStudents(watchId, goal);
        await Until(() => Access().Watches.Single(w => w.Tag.Id == watchId).Watch is { } w && w.Students == goal && w.StudentsChoose == studentsChoose,
            "the watch's settings");

        var inputs = Access().Inputs;
        var courseId = new CourseRepository(db).GetAll().Single(c => c.CalendarCode == course).Id;
        var section = inputs.Sections.Single(s => s.SectionCode == code && s.CourseId == courseId);
        var vm = new GuidanceRouteViewModel(state, new InstructorRepository(db), new RoomRepository(db), showMap: false);
        try
        {
            vm.Start(Access(), section.Id, 0, new LegalStartTimeRepository(db).GetAll(semester.AcademicYearId), $"Moving {course} {code}");
            await Until(() => vm.IsChoosing || vm.BarText == GuidanceText.DragHintNoMap, "the route");
            if (vm.IsChoosing) vm.ConfirmChoicesCommand.Execute(null);
            await Until(() => vm.BarText == GuidanceText.DragHintNoMap, "the drag hint");

            var clock = Stopwatch.StartNew();
            vm.Hold(section.Id, 0, moveAlone: true);
            vm.Hover(day, startMinutes, moveAlone: true);
            await Until(() => vm.PointerRows.Count > 0, "the first rows");
            output.WriteLine($"First rows after {clock.ElapsedMilliseconds} ms: {Shown(vm)}");
            await Until(() => vm.PointerRows.Count > 0 && string.IsNullOrEmpty(vm.PointerLine), "the last check");
            output.WriteLine($"All checks after {clock.ElapsedMilliseconds} ms: {Shown(vm)}");
            return vm.PointerRows.ToList();
        }
        finally
        {
            vm.Stop();
        }
    }

    /// <summary>What the box by the pointer says, for the test's output.</summary>
    private static string Shown(GuidanceRouteViewModel vm) =>
        string.Join(" | ", vm.PointerRows.Select(r => $"[{r.Look}] {r.Name}: {r.Reason}")) + $" ({vm.PointerLine})";

    /// <summary>Waits until a condition holds, failing after <see cref="Patience"/>.</summary>
    /// <param name="condition">What is waited for.</param>
    /// <param name="what">Its name, for the failure message.</param>
    private static async Task Until(Func<bool> condition, string what)
    {
        var clock = Stopwatch.StartNew();
        while (!condition())
        {
            Assert.True(clock.Elapsed < Patience, $"Timed out waiting for {what}.");
            await Task.Delay(20);
        }
    }
}
