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
/// Registration risk as a problem in a watch's detail, with its cause (<see cref="RegistrationRiskFinder"/>; Greg,
/// 2026-12-27). The timetable is the University of Victoria's first year in small: lab P1 fits only lecture L1, lab P2
/// fits L1 and L2, so P2's students can fill L1 before P1's register. 76 students can all have a seat (P1 30 in L1; P2 46,
/// 10 of them in L1 and 36 in L2).
/// </summary>
public sealed class GuidanceRegistrationProblemTests : IDisposable
{
    private readonly SettingsFileGuard _settingsGuard = new();
    private readonly ExtensionDataDbFixture _fx = new();
    private readonly SectionStore _store = new();
    private readonly GridChangeNotifier _notifier = new();
    private readonly SectionRepository _sections;
    private readonly GuidanceRouteViewModel _route;
    private readonly AccessPicture _picture;
    private readonly AccessWatchToggler _toggler;
    private readonly AccessWatchDetailViewModel _detail;
    private readonly SchedulingEnvironmentValue _tag = new() { Name = "Y1", IsAccessWatch = true };
    private readonly string _fall;

    /// <summary>Seeds the timetable in the class remarks and opens the watch, its box unticked and without a goal.</summary>
    public GuidanceRegistrationProblemTests()
    {
        var db = _fx.Db;
        _sections = new SectionRepository(db);
        var env = new SchedulingEnvironmentRepository(db);
        var courses = new CourseRepository(db);
        var years = new AcademicYearRepository(db);
        var sems = new SemesterRepository(db);
        foreach (var code in new[] { "CHEM", "ENGR" }) courses.Insert(new Course { Id = "c-" + code, CalendarCode = code, Title = code });
        var year = new AcademicYear { Name = "2025-2026" };
        years.Insert(year);
        var fall = new Semester { AcademicYearId = year.Id, Name = "Fall", SortOrder = 0 };
        sems.Insert(fall);
        _fall = fall.Id;
        env.Insert(SchedulingEnvironmentTypes.Tag, _tag);
        Add("ENGR", "L1", 1, 40);
        Add("ENGR", "L2", 2, 40);
        Add("CHEM", "P1", 2, 30);
        Add("CHEM", "P2", 3, 50);

        var state = AccessStateTestSupport.For(db, _store, _notifier);
        _picture = new AccessPicture(state);
        _toggler = new AccessWatchToggler(env, state, _notifier, () => true);
        _route = new GuidanceRouteViewModel(state, new InstructorRepository(db), new RoomRepository(db), showMap: false);
        var semesters = new SemesterContext();
        var problems = new WatchProblemList(state, _toggler, semesters, new LegalStartTimeRepository(db), _route);
        _detail = new AccessWatchDetailViewModel(_picture, state, _toggler, semesters, new CampusRepository(db), _store, problems);
        semesters.Reload(years, sems, year.Id, new HashSet<string> { _fall });
        _store.Reload(_sections, [_fall]);
        _picture.OpenWatch(_tag.Id);
    }

    /// <summary>Stops the route and releases the database and the settings guard.</summary>
    public void Dispose()
    {
        _route.Stop();
        _fx.Dispose();
        _settingsGuard.Dispose();
    }

    private void Add(string course, string code, int day, int seats) => _sections.Insert(new Section
    {
        SemesterId = _fall, CourseId = "c-" + course, SectionCode = code, TagIds = [_tag.Id], Capacity = seats,
        Schedule = [new SectionDaySchedule { Day = day, StartMinutes = 540, DurationMinutes = 60 }],
    });

    /// <summary>Saves the watch's settings and returns the texts of its problems.</summary>
    private IReadOnlyList<string> ProblemsWith(bool studentsChoose, int goal)
    {
        _toggler.SetStudentsChoose(_tag.Id, studentsChoose);
        _toggler.SetStudents(_tag.Id, goal);
        return _detail.Flags.Where(f => f.Problem is not null).Select(f => AccessText.Plain(f.Text)).ToList();
    }

    /// <summary>The problem says how many could be left out and why, and offers no route.</summary>
    [Fact]
    public void ARiskyWatch_SaysHowManyAndWhy()
    {
        var text = Assert.Single(ProblemsWith(studentsChoose: true, goal: 76));

        Assert.Matches(@"^Registration risk: about \d+ of 76 students could be left without a full slate\. "
            + @"CHEM P1 students can register only in ENGR L1\. CHEM P2 students can also register in that section, in addition to other options\. "
            + @"If too many ENGR seats go to P2 students, P1 students will be left without an ENGR section\.$", text);
        Assert.False(_detail.Flags.Single(f => f.Problem is not null).Problem!.HasOptions);
    }

    /// <summary>With the box unticked the department places the students, so there is no risk to report.</summary>
    [Fact]
    public void WithTheBoxUnticked_ThereIsNoRisk() => Assert.Empty(ProblemsWith(studentsChoose: false, goal: 76));

    /// <summary>With seats to spare nobody is left out.</summary>
    [Fact]
    public void WithAGoalWellBelowTheSeats_ThereIsNoRisk() => Assert.Empty(ProblemsWith(studentsChoose: true, goal: 40));

    /// <summary>A goal the seats cannot meet is a seat shortage, and only that: students are left out however they register.</summary>
    [Fact]
    public void AShortWatch_ShowsOnlyTheShortage()
    {
        var problems = ProblemsWith(studentsChoose: true, goal: 100);
        Assert.NotEmpty(problems);
        Assert.DoesNotContain(problems, p => p.StartsWith("Registration risk", StringComparison.Ordinal));
    }
}
