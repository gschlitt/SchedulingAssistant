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
/// The problems in a watch's detail (Greg, 2026-12-27): "I want to fix this", the sections that could move, and the
/// route they start. The timetable is the UVic case that prompted the wording, in small: PHYS P1 meets Tuesday
/// 14:00–17:00, over an hour of every one of the four ENGR lectures; P2 is on Friday, clear of them all.
/// </summary>
public sealed class GuidanceProblemListTests : IDisposable
{
    private readonly SettingsFileGuard _settingsGuard = new();
    private readonly ExtensionDataDbFixture _fx = new();
    private readonly SectionStore _store = new();
    private readonly GridChangeNotifier _notifier = new();
    private readonly SemesterContext _semesters = new();
    private readonly SectionRepository _sections;
    private readonly AccessState _state;
    private readonly AccessPicture _picture;
    private readonly AccessWatchToggler _toggler;
    private readonly GuidanceRouteViewModel _route;
    private readonly AccessWatchDetailViewModel _detail;
    private readonly SchedulingEnvironmentValue _tag = new() { Name = "Y1", IsAccessWatch = true };
    private readonly string _fall;
    private readonly string _p1;
    private readonly string _e1;
    private bool _canWrite = true;

    /// <summary>Seeds the timetable in the class remarks and opens the watch.</summary>
    public GuidanceProblemListTests()
    {
        var db = _fx.Db;
        _sections = new SectionRepository(db);
        var env = new SchedulingEnvironmentRepository(db);
        var courses = new CourseRepository(db);
        var years = new AcademicYearRepository(db);
        var sems = new SemesterRepository(db);
        foreach (var code in new[] { "PHYS", "ENGR" })
            courses.Insert(new Course { Id = "c-" + code, CalendarCode = code, Title = code });
        var year = new AcademicYear { Name = "2025-2026" };
        years.Insert(year);
        var fall = new Semester { AcademicYearId = year.Id, Name = "Fall", SortOrder = 0 };
        sems.Insert(fall);
        _fall = fall.Id;
        env.Insert(SchedulingEnvironmentTypes.Tag, _tag);

        _p1 = Add("PHYS", "P1", (2, 840, 180));
        Add("PHYS", "P2", (5, 840, 180));
        _e1 = Add("ENGR", "E1", (2, 840, 60), (1, 540, 60));
        Add("ENGR", "E2", (2, 900, 60), (1, 600, 60));
        Add("ENGR", "E3", (2, 960, 60), (1, 660, 60));
        Add("ENGR", "E4", (2, 900, 60), (1, 720, 60));

        _state = AccessStateTestSupport.For(db, _store, _notifier);
        _picture = new AccessPicture(_state);
        _toggler = new AccessWatchToggler(env, _state, _notifier, () => _canWrite);
        _route = new GuidanceRouteViewModel(_state, new InstructorRepository(db), new RoomRepository(db), showMap: false);
        var problems = new WatchProblemList(_state, _toggler, _semesters, new LegalStartTimeRepository(db), _route);
        _detail = new AccessWatchDetailViewModel(_picture, _state, _toggler, _semesters, new CampusRepository(db), _store, problems);
        _semesters.Reload(years, sems, year.Id, new HashSet<string> { _fall });
        Reload();
        _picture.OpenWatch(_tag.Id);
    }

    /// <summary>Stops the route and releases the database and the settings guard.</summary>
    public void Dispose()
    {
        _route.Stop();
        _fx.Dispose();
        _settingsGuard.Dispose();
    }

    private string Add(string course, string code, params (int Day, int Start, int Length)[] meetings)
    {
        var s = new Section
        {
            SemesterId = _fall, CourseId = "c-" + course, SectionCode = code, TagIds = [_tag.Id],
            Schedule = meetings.Select(m => new SectionDaySchedule { Day = m.Day, StartMinutes = m.Start, DurationMinutes = m.Length }).ToList(),
        };
        _sections.Insert(s);
        return s.Id;
    }

    private void Reload() => _store.Reload(_sections, [_fall]);

    /// <summary>The one line of the detail that is a problem of the watch, beside the room lost without capacities (its own test).</summary>
    private AccessFlagViewModel Flag => Assert.Single(_detail.Flags, f => f.Problem is not null && !IsRoom(f));

    private static bool IsRoom(AccessFlagViewModel f) => f.Problem?.Problem.Kind == RouteProblemKind.FewerSeats;

    private static IReadOnlyList<string> Plain(AccessProblemViewModel p) => p.Lines.Select(l => AccessText.Plain(l.Text)).ToList();

    /// <summary>
    /// Without capacities, the room lost to the stranded lab has a line of its own after it, with nothing to press, though the
    /// "Students choose" box is unticked (Greg, 2026-12-29). It goes once a section has a capacity.
    /// </summary>
    [Fact]
    public void WithoutCapacities_TheRoomLostIsSaidAfterTheStrandedSection()
    {
        var problems = _detail.Flags.Where(f => f.Problem is not null).ToList();
        Assert.Equal(2, problems.Count);
        Assert.Equal("Fewer seats: this watch has room for about 1 in 2 of the students it could hold "
            + "if every section could be filled.", AccessText.Plain(problems[1].Text));
        Assert.False(problems[1].Problem!.HasOptions);
        Assert.False(problems[1].Problem!.CanFix);
        Assert.Equal(AccessText.SizesAssumedText, _detail.SizesAssumedNote);   // said once, under the lines

        var section = _sections.GetById(_e1)!;
        section.Capacity = 30;
        _sections.Update(section);
        Reload();
        Assert.DoesNotContain(_detail.Flags, IsRoom);
        Assert.Null(_detail.SizesAssumedNote);
    }

    /// <summary>
    /// With capacities the line gives students, with or without a goal the watch still meets; it goes when the watch is short of
    /// its goal (the shortage says it), when another part is the limit, and when no part has all its capacities.
    /// </summary>
    [Fact]
    public void WithCapacities_TheSeatsLostAreSaid_UnlessTheShortageSaysIt()
    {
        void Size(char part, int? seats)
        {
            foreach (var s in _sections.GetAll(_fall).Where(s => s.SectionCode[0] == part)) { s.Capacity = seats; _sections.Update(s); }
        }
        string? Line() => _detail.Flags.SingleOrDefault(IsRoom) is { } f ? AccessText.Plain(f.Text) : null;
        const string Lost = "Fewer seats: this watch can hold 20 of the 40 students it could hold if every section could be filled";

        Size('P', 20);                       // the lecture's sizes unknown: it limits nothing
        Reload();
        Assert.Equal(Lost + ".", Line());
        Assert.Null(_detail.SizesAssumedNote);
        Size('E', 30);
        Reload();
        Assert.Equal(Lost + ".", Line());

        _toggler.SetStudents(_tag.Id, 15);
        Reload();
        Assert.Equal(Lost + ", still enough for its goal of 15.", Line());
        _toggler.SetStudents(_tag.Id, 25);
        Reload();
        Assert.Null(Line());
        Assert.Single(_detail.Flags, f => f.Problem?.Problem.Kind == RouteProblemKind.SeatShortage);

        _toggler.SetStudents(_tag.Id, null);
        Size('E', 5);                        // four lectures of 5: the stranded lab costs nothing
        Reload();
        Assert.Null(Line());
        var lab = _sections.GetById(_p1)!;
        lab.Capacity = null;
        _sections.Update(lab);
        Size('E', null);
        Reload();
        Assert.Null(Line());
    }

    /// <summary>The blue line's figure without capacities: the room at the starting point and now, once the lab is freed (Greg, 2026-12-29).</summary>
    [Fact]
    public void WithoutCapacities_TheChangeInRoomSinceTheStartIsKnown()
    {
        Assert.Null(_state.RoomChange(_fall, _tag.Id));
        var lab = _sections.GetById(_p1)!;
        lab.Schedule[0].Day = 3;
        _sections.Update(lab);
        Reload();

        Assert.Equal((50, 100), _state.RoomChange(_fall, _tag.Id));
        Assert.Null(_state.StudentsChange(_fall, _tag.Id));
        Assert.Equal("Room for 50% → 100% of students", AccessText.RoomChangeText(_state.RoomChange(_fall, _tag.Id)));
    }

    /// <summary>The stranded section's own line carries the problem, says it clashes with all the lectures, and lists the two kinds of move.</summary>
    [Fact]
    public void AStrandedSection_SaysWhatEachMoveCouldOpen()
    {
        Assert.StartsWith("PHYS P1 is stranded: it clashes with all 4 ENGR sections.", AccessText.Plain(Flag.Text));
        var problem = Flag.Problem!;
        Assert.True(problem.CanFix);
        Assert.False(problem.IsOpen);
        Assert.Empty(problem.Lines);

        problem.ToggleCommand.Execute(null);
        Assert.Null(problem.Note);
        Assert.Equal(
            ["Move PHYS P1: its students could take any of the 4 ENGR sections",
             "Move an ENGR section (4 to choose from): P1's students could take only that section"], Plain(problem));
        Assert.False(problem.Lines[0].HasMembers);
        Assert.Equal("E1, E2, E3, E4", AccessText.Plain(problem.Lines[1].Members));
        problem.Lines[1].SelectCommand.Execute($"{AccessText.SectionLinkScheme}{_e1}");
        Assert.Equal(new HashSet<string> { _e1 }, _store.SelectedSectionIds);
    }

    /// <summary>An open problem stays open when the timetable is reloaded; one that is gone takes its line with it.</summary>
    [Fact]
    public void AnOpenProblem_StaysOpenAfterAnEdit_AndGoesOnceFixed()
    {
        Flag.Problem!.ToggleCommand.Execute(null);
        Reload();
        Assert.True(Flag.Problem!.IsOpen);
        Assert.Equal(2, Flag.Problem.Lines.Count);

        var p1 = _sections.GetById(_p1)!;
        p1.Schedule[0].Day = 4;
        _sections.Update(p1);
        Reload();
        Assert.DoesNotContain(_detail.Flags, f => f.Problem is not null);
    }

    /// <summary>A section the user keeps in place is not offered.</summary>
    [Fact]
    public void ASectionKeptInPlace_IsNotOffered()
    {
        _state.ToggleKeptInPlace(_p1);
        Flag.Problem!.ToggleCommand.Execute(null);
        Assert.StartsWith("Move an ENGR section (4", Assert.Single(Plain(Flag.Problem)));
    }

    /// <summary>The problems are the whole watch's: with a pin the line stays but offers nothing.</summary>
    [Fact]
    public void WithAPin_NothingIsOffered()
    {
        _picture.TogglePin(_e1);
        Assert.DoesNotContain(_detail.Flags, f => f.Problem is not null);
    }

    /// <summary>A watch with no full slate offers its sections once, on a line of its own.</summary>
    [Fact]
    public void NoFullSlate_GetsItsOwnLine()
    {
        var p2 = _sections.GetAll(_fall).Single(s => s.SectionCode == "P2");
        p2.Schedule[0].Day = 2;   // P2 onto Tuesday too: no full slate, one move away
        _sections.Update(p2);
        Reload();

        var flag = _detail.Flags.First(f => f.Problem is { Problem.Kind: RouteProblemKind.NoFullSlate });
        Assert.Equal("No full slate: moving one section could fix it.", flag.Text);
        flag.Problem!.ToggleCommand.Execute(null);
        Assert.Contains("Move PHYS P1", Plain(flag.Problem));
        Assert.Contains("Move PHYS P2", Plain(flag.Problem));
    }

    /// <summary>Read-only: the sections still show, but a route's drops could not be saved, so none can be started.</summary>
    [Fact]
    public void ReadOnly_ShowsTheSectionsButCannotStart()
    {
        _canWrite = false;
        Reload();
        Assert.False(Flag.Problem!.CanFix);
        Flag.Problem.FixCommand.Execute(null);
        Assert.False(_route.IsActive);
        Flag.Problem.ToggleCommand.Execute(null);
        Assert.Equal(2, Flag.Problem.Lines.Count);
    }

    /// <summary>"I want to fix this" starts a route on the problem, with the sections listed, and hides the button until it ends.</summary>
    [Fact]
    public void FixingAProblem_StartsARouteThatIsDoneOnceItIsFixed() => OneThread.Run(async () =>
    {
        var problem = Flag.Problem!;
        problem.FixCommand.Execute(null);
        Assert.True(_route.IsActive);
        Assert.False(problem.CanFix);
        Assert.Equal("Fixing PHYS P1, stranded in Y1", _route.Heading);
        await Until(() => _route.BarText == GuidanceText.FixHint);
        Assert.False(_route.IsChoosing);
        Assert.True(_route.ShowsOptions);
        Assert.Equal(2, _route.OptionLines.Count);
        Assert.Equal(GuidanceText.StopHere, _route.EndText);

        var p1 = _sections.GetById(_p1)!;
        p1.Schedule[0].Day = 4;
        _sections.Update(p1);
        Reload();
        await Until(() => _route.EndText == GuidanceText.EndDone);
        Assert.Equal("Done: PHYS P1 is no longer stranded in Y1. Nothing TermPoint checks got worse.", _route.BarText);

        _route.Stop();
        Assert.Empty(_route.OptionLines);
    });

    /// <summary>
    /// The route shows in place, under the problem it fixes (Greg, 2026-12-27): it takes the place of the button and the
    /// sections, and keeps its place on a line of its own once the problem is fixed, until it ends.
    /// </summary>
    [Fact]
    public void TheRoute_ShowsUnderItsProblem_AndStaysOnceItIsFixed() => OneThread.Run(async () =>
    {
        Assert.True(Flag.ShowsProblem);
        Flag.Problem!.FixCommand.Execute(null);
        Assert.Same(_route, Flag.Route);
        Assert.False(Flag.ShowsProblem);
        await Until(() => _route.BarText == GuidanceText.FixHint);

        var p1 = _sections.GetById(_p1)!;
        p1.Schedule[0].Day = 4;
        _sections.Update(p1);
        Reload();
        var line = Assert.Single(_detail.VisibleFlags, f => f.Route is not null);
        Assert.False(line.HasText);
        await Until(() => _route.EndText == GuidanceText.EndDone);

        _route.StopCommand.Execute(null);
        Assert.DoesNotContain(_detail.Flags, f => f.Route is not null || !f.HasText);
    });

    /// <summary>
    /// A route that fixes a problem leaves the Access tab on its list. With its watch closed the list links to it, and the
    /// link opens the watch; when the watch is no longer watched the link turns to the route's page instead.
    /// </summary>
    [Fact]
    public void TheAccessTab_StaysOnTheList_AndLinksToARouteOutOfView() => OneThread.Run(async () =>
    {
        var db = _fx.Db;
        var env = new SchedulingEnvironmentRepository(db);
        var setup = new AccessSetupService(db, env, new CourseRepository(db), _sections, new AccessChecksSetupRepository(db),
            _state, _notifier, () => true);
        var tab = AccessStateTestSupport.TabFor(db, _state, _semesters, _store, _toggler, setup, out var picture, _route);
        Assert.False(tab.ShowsRouteLink);

        Flag.Problem!.FixCommand.Execute(null);
        await Until(() => _route.BarText == GuidanceText.FixHint);
        Assert.True(tab.IsListPage);
        Assert.True(tab.ShowsRouteLink);
        tab.ShowRoutePageCommand.Execute(null);
        Assert.True(tab.IsListPage);
        Assert.Equal(_tag.Id, picture.TagId);
        Assert.False(tab.ShowsRouteLink);

        _toggler.SetWatched(_tag.Id, false);
        if (_route.IsActive)
        {
            Assert.True(tab.ShowsRouteLink);
            tab.ShowRoutePageCommand.Execute(null);
            Assert.True(tab.IsRoutePage);
            _route.StopCommand.Execute(null);
        }
        Assert.True(tab.IsListPage);
        Assert.False(tab.ShowsRouteLink);
    });

    /// <summary>A long list shows five problems and a link to the rest (Greg, 2026-12-27); a route further down opens it.</summary>
    [Fact]
    public void ALongList_IsCutAfterFive() => OneThread.Run(async () =>
    {
        foreach (var code in new[] { "P3", "P4", "P5", "P6", "P7", "P8" }) Add("PHYS", code, (2, 840, 180));
        Reload();
        int all = _detail.Flags.Count;
        Assert.True(all > 6);
        Assert.Equal(5, _detail.VisibleFlags.Count);
        Assert.True(_detail.HasMoreFlags);
        Assert.Equal($"{all - 5} more problems", _detail.MoreFlagsText);

        _detail.ToggleMoreFlagsCommand.Execute(null);
        Assert.Equal(all, _detail.VisibleFlags.Count);
        Assert.Equal("Show fewer problems", _detail.MoreFlagsText);
        Reload();
        Assert.Equal(all, _detail.VisibleFlags.Count);

        var last = _detail.Flags.Last(f => f.Problem is { CanFix: true });
        _detail.ToggleMoreFlagsCommand.Execute(null);
        last.Problem!.FixCommand.Execute(null);
        Assert.Contains(_detail.VisibleFlags, f => f.Route is not null);
        await Until(() => _route.BarText == GuidanceText.FixHint);
    });

    /// <summary>A seat shortage's lines say whether everyone could be seated, and a long list is cut after five.</summary>
    [Fact]
    public void ASeatShortage_SaysWhoCouldHaveASeat_AndCutsALongList()
    {
        Add("ENGR", "E5", (3, 540, 60));
        Reload();
        var semester = _state.Current.Semesters[_fall];
        var ids = semester.Inputs.Sections.Select(s => s.Id).ToList();
        var problem = new RouteProblem(RouteProblemKind.SeatShortage, _tag.Id, [_p1], ids, Cause: ShortCause.Stranded);
        var ranked = ids.Select((id, i) => new RankedOption(id, [], new StudentsSeated(40 - i, 40)) { SeatedNow = 32 }).ToList();

        var lines = AccessText.OptionLines(semester.Inputs, problem, ranked, _ => "?").Select(l => l.Text).ToList();
        Assert.Equal(6, lines.Count);
        Assert.EndsWith(": everyone could have a seat", lines[0]);
        Assert.EndsWith(": 39 of the 40 students could have a seat, up from 32", lines[1]);
        Assert.EndsWith(": 38 of the 40 students could have a seat, up from 32", lines[2]);
        Assert.Equal("2 more", lines[5]);
        Assert.Equal(6, AccessText.OptionLines(semester.Inputs, problem, ranked.Take(6).ToList(), _ => "?").Count);   // never "1 more"
        Assert.Equal("Seats for 37 of 40 students: the seats in PHYS P1 can't be used, because it is stranded.",
            AccessText.ProblemLine(semester, problem, new StudentsSeated(37, 40)));
        var shared = problem with { Cause = ShortCause.Shared, WithWatchIds = [_tag.Id] };
        const string Lead = "Seats for 37 of 40 students (the Registration Goals of Y1 and Y1 together): ";
        Assert.Equal(Lead + "they need the same sections.", AccessText.ProblemLine(semester, shared, new StudentsSeated(37, 40)));
        Assert.Equal(Lead + "they need the same sections. Moving just one section would not seat any more students.",
            AccessText.ProblemLine(semester, shared with { Remedy = SeatRemedy.NoSingleMove }, new StudentsSeated(37, 40)));
        string TooSmall(params string[] ids) =>
            AccessText.ProblemLine(semester, shared with { Remedy = SeatRemedy.NoMove, SmallPartIds = ids }, new StudentsSeated(37, 40));
        var p2 = semester.Inputs.Sections.Single(s => s.SectionCode == "P2").Id;
        Assert.Equal(Lead + "there aren't enough seats in PHYS sections. No move adds seats.", TooSmall(_p1, p2));
        Assert.Equal(Lead + "there aren't enough seats in the PHYS section. No move adds seats.", TooSmall(_p1));
        Assert.Matches("^Seats for 37 of 40 students: there aren't enough seats in the .+ to meet the Registration Goal. No move adds seats.$",
            AccessText.ProblemLine(semester, problem with { Cause = ShortCause.CourseSmaller }, new StudentsSeated(37, 40)));
    }

    /// <summary>A shortage a move can ease is offered with only the sections that help, once they have been tried (Greg, 2026-12-29).</summary>
    [Fact]
    public void ASeatShortage_OffersOnlyMovesThatHelp()
    {
        foreach (var s in _sections.GetAll(_fall).Where(s => s.SectionCode.StartsWith('P')))
        {
            s.Capacity = 10;
            _sections.Update(s);
        }
        _toggler.SetStudents(_tag.Id, 15);
        Reload();

        var flag = Assert.Single(_detail.Flags, f => f.Problem?.Problem.Kind == RouteProblemKind.SeatShortage);
        Assert.StartsWith("Seats for 10 of 15 students: ", AccessText.Plain(flag.Text));
        Assert.Equal(SeatRemedy.SomeMoves, flag.Problem!.Problem.Remedy);
        Assert.True(flag.Problem.CanFix);
        flag.Problem.ToggleCommand.Execute(null);
        Assert.NotEmpty(flag.Problem.Lines);
        Assert.All(flag.Problem.Lines, l => Assert.Contains("could have a seat", l.Text));
    }

    /// <summary>Type names as Georgia Tech has them: no asterisk in a sentence, and a proper plural.</summary>
    [Theory]
    [InlineData("Supervised Laboratory*", "supervised laboratory", "supervised laboratories")]
    [InlineData("Laboratory *", "lab", "labs")]
    [InlineData("Survey", "survey", "surveys")]
    [InlineData("*", "section", "sections")]
    public void PartWords_LoseTheAsterisk(string name, string one, string many)
    {
        var inputs = new AccessInputs([], new Dictionary<string, Course>(), [new SchedulingEnvironmentValue { Id = "t", Name = name }], true,
            new Dictionary<string, IReadOnlySet<string>>());
        Assert.Equal(one, AccessText.PartWord(inputs, "t"));
        Assert.Equal(many, AccessText.PluralWord(one));
    }

    /// <summary>Two names that end in an asterisk do not make what is between them italic; authored italics still work.</summary>
    [Theory]
    [InlineData("the lecture*, X section and Y lecture*. No move", null)]
    [InlineData("at Georgia Tech-Atlanta * and at GT Lorraine * too", null)]
    [InlineData("sections of parallel *courses*, such as", "courses")]
    [InlineData("(*two words*)", "two words")]
    public void Italics_AreNotReadIntoNames(string text, string? italic)
    {
        var match = TermPoint.Helpers.InlineFormatter.TokenRegex.Match(text);
        Assert.Equal(italic, match.Success ? match.Groups["icontent"].Value : null);
    }

    /// <summary>
    /// A stranded section's own line names the part that blocks it, and also the part it would still reach least of; a
    /// part with one section or two is not counted out.
    /// </summary>
    [Fact]
    public void AStrandedSectionsOwnLine_NamesTheBlockingPartFirst()
    {
        var inputs = _state.Current.Semesters[_fall].Inputs;
        PartKey engr = new("c-ENGR", null), other = new("c-PHYS", null);
        IReadOnlyList<string> Lines(int engrTotal, int otherOpened) => AccessText.OptionLines(inputs,
            new RouteProblem(RouteProblemKind.Stranded, _tag.Id, [_p1], [_p1, _e1]),
            [new RankedOption(_p1, [new PartOpening(engr, engrTotal, engrTotal), new PartOpening(other, otherOpened, 10)], null),
             new RankedOption(_e1, [new PartOpening(engr, 1, engrTotal), new PartOpening(other, 10, 10)], null)], _ => "?").Select(l => l.Text).ToList();

        Assert.Equal(["Move PHYS P1: its students could take the only ENGR section and 9 of the 10 PHYS sections",
            "Move ENGR E1: P1's students could take it"], Lines(1, 9));
        Assert.Equal(["Move PHYS P1: its students could take either ENGR section",
            "Move ENGR E1: P1's students could take only that section"], Lines(2, 10));
    }

    /// <summary>
    /// A move that also frees other sections, here and in another watch, says so and comes before one that doesn't. The
    /// watch Y2 has P1, P2 and only E1 of the ENGR sections, so P1 is stranded there too; P3 is stranded in Y1 as P1 is.
    /// </summary>
    [Fact]
    public void AMoveThatFixesMore_SaysSo()
    {
        var y2 = new SchedulingEnvironmentValue { Name = "Y2", IsAccessWatch = true };
        new SchedulingEnvironmentRepository(_fx.Db).Insert(SchedulingEnvironmentTypes.Tag, y2);
        var only = _sections.GetById(_e1)!;
        only.TagIds.Add(y2.Id);
        _sections.Update(only);
        foreach (var s in _sections.GetAll(_fall).Where(s => s.CourseId == "c-PHYS").ToList())
        {
            s.TagIds.Add(y2.Id);
            _sections.Update(s);
        }
        Add("PHYS", "P3", (2, 840, 180));   // stranded in Y1 as P1 is
        Reload();

        var semester = _state.Current.Semesters[_fall];
        var watches = semester.Watches.Select(w => w.Watch).ToList();
        var problem = WatchProblems.Of(semester.Inputs, watches.Single(w => w.TagId == _tag.Id)).Single(p => p.SectionIds.Contains(_p1));
        var ranked = OptionReach.Rank(semester.Inputs, problem, watches);
        Assert.Equal(_p1, ranked[0].SectionId);
        Assert.Equal([new OptionGain(y2.Id, OptionGainKind.Freed, 1)], ranked[0].Gains);   // P1 is stranded in Y2 too
        Assert.Equal(_e1, ranked[1].SectionId);
        Assert.Equal(new HashSet<OptionGain> { new(_tag.Id, OptionGainKind.Freed, 1), new(y2.Id, OptionGainKind.Freed, 1) }, ranked[1].Gains.ToHashSet());

        Assert.Equal(["Move PHYS P1: its students could take any of the 4 ENGR sections. The move could also fix 1 problem in Y2",
            "Move an ENGR section (4 to choose from): P1's students could take only that section. The move could also fix 1 other problem"],
            AccessText.OptionLines(semester.Inputs, problem, ranked, semester.WatchName).Select(l => l.Text));
        Assert.EndsWith("The move could also fix 1 other problem and 1 in Y2", AccessText.OptionLines(semester.Inputs, problem,
            ranked.Where(o => o.SectionId == _e1).ToList(), semester.WatchName).Single().Text);
        string Ending(IReadOnlyList<OptionGain> first, IReadOnlyList<OptionGain>? second = null) => AccessText.OptionLines(semester.Inputs, problem,
            new[] { first, second }.OfType<IReadOnlyList<OptionGain>>().Select((g, i) => new RankedOption(i == 0 ? _e1 : semester.Inputs.Sections.First(s => s.SectionCode == "E2").Id, [], null) { Gains = g }).ToList(),
            semester.WatchName).Single().Text.Split(". The move could also ")[1];
        OptionGain Seats(int seated, int more, string with = "") =>
            new(y2.Id, OptionGainKind.Seats, more) { Seats = new StudentsSeated(seated, 410), WithWatchIds = with };
        Assert.Equal("fix 3 other problems, and give Y2 a full slate",
            Ending([new(_tag.Id, OptionGainKind.Freed, 3), new(y2.Id, OptionGainKind.FullSlate)]));
        Assert.Equal("fix 3 other problems, clear 1 bottleneck in Y2, and let Y2 seat 402 of its 410 students, up from 372",
            Ending([new(_tag.Id, OptionGainKind.Freed, 3), new(y2.Id, OptionGainKind.Bottleneck, 1), Seats(402, 30)]));
        Assert.Equal("let Y2 and Y1 seat all 410 of their students, up from 372", Ending([Seats(410, 38, _tag.Id)]));
        Assert.Equal("let Y2 seat at least 380 of its 410 students, up from 372", Ending([Seats(402, 30)], [Seats(380, 8)]));
    }

    /// <summary>Waits until a condition holds, failing after half a minute.</summary>
    private static async Task Until(Func<bool> condition)
    {
        var deadline = DateTime.UtcNow + TimeSpan.FromSeconds(30);
        while (!condition())
        {
            Assert.True(DateTime.UtcNow < deadline, "Timed out waiting for the route.");
            await Task.Delay(20);
        }
    }
}
