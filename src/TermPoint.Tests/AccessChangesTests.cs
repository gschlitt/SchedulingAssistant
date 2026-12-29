using TermPoint.Data.Repositories;
using TermPoint.Models;
using TermPoint.Services;
using TermPoint.Services.Access;
using TermPoint.ViewModels.Access;
using TermPoint.ViewModels.Management;
using Xunit;

namespace TermPoint.Tests;

/// <summary>
/// The change lines (design revision "reporting by change"): <see cref="AccessChanges.Compare(string, Analysis, Analysis)"/>
/// through <see cref="AccessState.ChangesSinceStart"/>, the net change since the starting point, and every point that
/// starts it again (a save, a reopen followed by its reload, a semester newly loaded, a watch newly watched or with
/// its Multi-campus box changed). Real repositories over a temp database.
/// <para>
/// Seed: courses A, B, C and a watched tag "Y2". Fall: A 1 Monday, B 1 Tuesday, C 1 Wednesday, all tagged, so the
/// watch's three single sections fit together. Winter: A 1 and B 1 both Monday (they conflict), C 1 Wednesday.
/// </para>
/// </summary>
public sealed class AccessChangesTests : IDisposable
{
    private readonly SettingsFileGuard _settingsGuard = new();
    private readonly ExtensionDataDbFixture _fx = new();
    private readonly SectionStore _store = new();
    private readonly GridChangeNotifier _notifier = new();
    private readonly SectionHistoryTests.FakeSignals _signals = new();
    private readonly SectionRepository _sectionRepo;
    private readonly SchedulingEnvironmentRepository _envRepo;
    private readonly AccessState _state;
    private readonly SchedulingEnvironmentValue _tag = new() { Name = "Y2", IsAccessWatch = true };
    private readonly string _fall;
    private readonly string _winter;

    public AccessChangesTests()
    {
        var db = _fx.Db;
        _sectionRepo = new SectionRepository(db);
        var courseRepo = new CourseRepository(db);
        var ayRepo = new AcademicYearRepository(db);
        var semesterRepo = new SemesterRepository(db);
        _envRepo = new SchedulingEnvironmentRepository(db);

        foreach (var code in new[] { "A", "B", "C" })
            courseRepo.Insert(new Course { Id = "c-" + code, CalendarCode = code, Title = code });
        var year = new AcademicYear { Name = "2025-2026" };
        ayRepo.Insert(year);
        var fall = new Semester { AcademicYearId = year.Id, Name = "Fall", SortOrder = 0 };
        var winter = new Semester { AcademicYearId = year.Id, Name = "Winter", SortOrder = 1 };
        semesterRepo.Insert(fall);
        semesterRepo.Insert(winter);
        _fall = fall.Id;
        _winter = winter.Id;
        _envRepo.Insert(SchedulingEnvironmentTypes.Tag, _tag);

        foreach (var (course, fallDay, winterDay) in new[] { ("A", 1, 1), ("B", 2, 1), ("C", 3, 3) })
        {
            AddSection(_fall, course, "1", fallDay);
            AddSection(_winter, course, "1", winterDay);
        }

        _state = new AccessState(_store, _notifier, _sectionRepo, courseRepo, _envRepo,
            new AccessChecksSetupRepository(db), _signals, db.ChangeLog);
        _store.Reload(_sectionRepo, [_fall]);
        _ = _state.Current; // the database as opened: the starting point (in the app the grid and the tab read it at once)
    }

    private void AddSection(string semesterId, string course, string code, int day) =>
        _sectionRepo.Insert(new Section
        {
            CourseId = "c-" + course, SemesterId = semesterId, SectionCode = code, TagIds = [_tag.Id],
            Schedule = [new SectionDaySchedule { Day = day, StartMinutes = 540, DurationMinutes = 60 }],
        });

    private Section Get(string semesterId, string course, string code = "1") =>
        _sectionRepo.GetAll(semesterId).Single(s => s.CourseId == "c-" + course && s.SectionCode == code);

    /// <summary>Saves a section's day without reloading the store.</summary>
    private void Edit(string semesterId, string course, int day, string code = "1")
    {
        var s = Get(semesterId, course, code);
        s.Schedule = [new SectionDaySchedule { Day = day, StartMinutes = 540, DurationMinutes = 60 }];
        _sectionRepo.Update(s);
    }

    /// <summary>Saves a section's day and reloads the store, as every edit does.</summary>
    private void Move(string semesterId, string course, int day, string code = "1")
    {
        Edit(semesterId, course, day, code);
        _store.Reload(_sectionRepo, [semesterId]);
    }

    /// <summary>The words of the one changed watch of a semester.</summary>
    private string LineOf(string semesterId) =>
        AccessText.ChangeLine(_state.Current.Semesters[semesterId].Inputs,
            Assert.Single(_state.ChangesSinceStart(semesterId)), would: false).Line;

    /// <summary>Releases the database and the settings guard.</summary>
    public void Dispose()
    {
        _fx.Dispose();
        _settingsGuard.Dispose();
    }

    /// <summary>Asks for a watch's seat figure and waits for it to be worked out in the background.</summary>
    private async Task<TermPoint.Services.Access.Guidance.WatchHosted?> HostedAsync(string semesterId)
    {
        var ready = new TaskCompletionSource();
        void OnReady() => ready.TrySetResult();
        _state.SeatsChanged += OnReady;
        try
        {
            if (_state.HostedOf(semesterId, _tag.Id) is { } known) return known;
            await ready.Task.WaitAsync(TimeSpan.FromSeconds(30));
            Assert.False(_state.SeatsPending);
            return _state.HostedOf(semesterId, _tag.Id);
        }
        finally { _state.SeatsChanged -= OnReady; }
    }

    /// <summary>
    /// The watch's seat figure (Greg, 2026-12-21), with or without a number of students: uncapped, no seat limit; with
    /// course A holding 20, 20 students, the same with a goal of 30; worked out afresh after a move (B onto A's time:
    /// no full slate, none).
    /// </summary>
    [Fact]
    public async Task TheSeatFigure_IsWorkedOutInTheBackground_GoalOrNot_AndFollowsTheTimetable()
    {
        var hosted = await HostedAsync(_fall);
        Assert.True(hosted?.Unlimited);
        var phrase = AccessText.HostedPhrase(hosted, pending: false, id => id);
        Assert.Equal("Section capacities not set", phrase?.Text);
        Assert.Equal(AccessText.NoCapacitiesTip, phrase?.Tip);

        var a = Get(_fall, "A");
        a.Capacity = 20;
        _sectionRepo.Update(a);
        _store.Reload(_sectionRepo, [_fall]);
        hosted = await HostedAsync(_fall);
        Assert.Equal(20, hosted?.Hosted);
        Assert.Equal("20 students", AccessText.HostedPhrase(hosted, pending: false, id => id)?.Text);
        Assert.StartsWith("20 students", AccessText.HealthLine(_state.Current.Semesters[_fall].Inputs,
            _state.Current.Semesters[_fall].Watches.Single().Analysis, _ => "", AccessText.HostedPhrase(hosted, false, id => id)));

        _tag.WatchStudents = 30;
        _envRepo.Update(_tag);
        _state.Invalidate();
        Assert.Equal(20, (await HostedAsync(_fall))?.Hosted);

        Move(_fall, "B", 1);
        Assert.Equal(0, (await HostedAsync(_fall))?.Hosted);
    }

    /// <summary>The phrase while the figure is worked out, and none when it can't be.</summary>
    [Fact]
    public void TheSeatPhrase_WhileCounting_AndWhenItCantBeWorkedOut()
    {
        Assert.Equal("Counting seats…", AccessText.HostedPhrase(null, pending: true, id => id)?.Text);
        Assert.Null(AccessText.HostedPhrase(null, pending: false, id => id));
        Assert.Null(AccessText.HostedPhrase(new("t", null, TermPoint.Services.Access.Guidance.SeatStatus.NoSolver, false), false, id => id));
    }

    [Fact]
    public void AtTheStart_NothingHasChanged()
    {
        Assert.Empty(_state.ChangesSinceStart(_fall));
        Assert.Empty(_state.ChangesSinceStart("no such semester"));
    }

    [Fact]
    public void AnEditThatBreaksTheWatch_GivesALossLine_AndPuttingItBack_ClearsIt()
    {
        Move(_fall, "B", 1); // B 1 now meets with A 1
        var change = Assert.Single(_state.ChangesSinceStart(_fall));
        Assert.Equal(_tag.Id, change.WatchId);
        Assert.False(change.FullSlate);
        Assert.Equal("Its sections no longer fit together", LineOf(_fall));

        Move(_fall, "B", 2); // the net change since the start is nothing
        Assert.Empty(_state.ChangesSinceStart(_fall));
    }

    [Fact]
    public void ASave_IsTheNewStartingPoint()
    {
        Move(_fall, "B", 1);
        Assert.Single(_state.ChangesSinceStart(_fall));

        _signals.RaiseSaveCompleted();
        Assert.Empty(_state.ChangesSinceStart(_fall));

        Move(_fall, "B", 2); // now mending it is the change
        Assert.Equal("Its sections fit together now", LineOf(_fall));
    }

    [Fact]
    public void AReopen_StartsAgainAtTheReloadThatFollowsIt()
    {
        Move(_fall, "B", 1);
        _fx.Db.ReinitializeConnection(_fx.Db.DatabasePath, readOnly: false); // a refresh or a demotion
        Assert.Single(_state.ChangesSinceStart(_fall)); // the sections are not reloaded yet

        _store.Reload(_sectionRepo, [_fall]);
        Assert.Empty(_state.ChangesSinceStart(_fall));

        Move(_fall, "B", 2); // the restart happened once: later edits count again
        Assert.Single(_state.ChangesSinceStart(_fall));
    }

    [Fact]
    public void ASemesterNewlyLoaded_StartsWhereItIs_AndOneStillLoaded_KeepsItsStart()
    {
        Move(_fall, "B", 1);
        _store.Reload(_sectionRepo, [_fall, _winter]);
        Assert.Empty(_state.ChangesSinceStart(_winter)); // no full slate in Winter, but that is where it starts
        Assert.Single(_state.ChangesSinceStart(_fall));

        _store.Reload(_sectionRepo, [_winter]);
        _ = _state.Current; // results are lazy: the grid asks at every reload
        _store.Reload(_sectionRepo, [_fall]); // back to Fall: it starts afresh
        Assert.Empty(_state.ChangesSinceStart(_fall));
    }

    [Fact]
    public void AWatchWhoseMultiCampusBoxChanges_StartsAgain()
    {
        Move(_fall, "B", 1);
        Assert.Single(_state.ChangesSinceStart(_fall));

        _tag.WatchMultiCampus = true;
        _envRepo.Update(_tag);
        _state.Invalidate();
        Assert.Empty(_state.ChangesSinceStart(_fall));
    }

    [Fact]
    public void AWatchUnwatchedAndWatchedAgain_StartsAfresh()
    {
        Move(_fall, "B", 1);
        _tag.IsAccessWatch = false;
        _envRepo.Update(_tag);
        _state.Invalidate();
        Assert.Empty(_state.ChangesSinceStart(_fall));

        _tag.IsAccessWatch = true;
        _envRepo.Update(_tag);
        _state.Invalidate();
        Assert.Empty(_state.ChangesSinceStart(_fall));
    }

    [Fact]
    public void ACourseLeavingAndComingBack()
    {
        var c = Get(_fall, "C");
        c.TagIds = [];
        _sectionRepo.Update(c);
        _store.Reload(_sectionRepo, [_fall]);
        var change = Assert.Single(_state.ChangesSinceStart(_fall));
        Assert.Equal(["c-C"], change.CoursesLeft);
        Assert.Equal("C left the watch", LineOf(_fall));

        c.TagIds = [_tag.Id];
        _sectionRepo.Update(c);
        _store.Reload(_sectionRepo, [_fall]);
        Assert.Empty(_state.ChangesSinceStart(_fall));
    }

    [Fact]
    public void ASectionNoLongerStranded_IsAddedAccess_AndFreesTheOneEverySlateUsed()
    {
        // A 2 on Tuesday conflicts with B 1, so it is stranded and every slate has to use A 1.
        AddSection(_fall, "A", "2", 2);
        _store.Reload(_sectionRepo, [_fall]);
        _signals.RaiseSaveCompleted();
        Assert.Empty(_state.ChangesSinceStart(_fall));

        Move(_fall, "A", 4, code: "2"); // Thursday: A 2 fits now
        var change = Assert.Single(_state.ChangesSinceStart(_fall));
        Assert.Null(change.FullSlate);
        Assert.Equal("Slates no longer all use A 1 · Added access to A 2 · 1 → 2 full slates", LineOf(_fall));

        Move(_fall, "A", 2, code: "2"); // back on Tuesday: net nothing
        Assert.Empty(_state.ChangesSinceStart(_fall));
    }

    /// <summary>
    /// The students a watch can seat, at its starting point and now (Greg, 2026-12-27: they lead the blue line, the full
    /// slates end it): followed through a move, a loss of the full slate and a change of capacity alone, and started
    /// afresh by a save.
    /// </summary>
    [Fact]
    public void AChangeInStudents_LeadsTheBlueLine()
    {
        void Cap(string code, int cap)
        {
            var s = Get(_fall, "A", code);
            s.Capacity = cap;
            _sectionRepo.Update(s);
            _store.Reload(_sectionRepo, [_fall]);
        }
        (int, int)? Students() => _state.StudentsChange(_fall, _tag.Id);
        string? Line() => AccessText.ChangeLine(_state.Current.Semesters[_fall].Inputs,
            _state.ChangesSinceStart(_fall).SingleOrDefault() ?? WatchChange.None(_tag.Id), false, AccessText.StudentsChangeText(Students())).Line;

        AddSection(_fall, "A", "2", 2);   // on B 1's day: stranded
        Cap("1", 30);
        Cap("2", 18);
        _signals.RaiseSaveCompleted();
        Assert.Null(Students());

        Move(_fall, "A", 4, code: "2");
        Assert.Equal((30, 48), Students());
        Assert.Equal("30 → 48 students · Slates no longer all use A 1 · Added access to A 2 · 1 → 2 full slates", Line());

        Cap("1", 25);
        Assert.Equal((30, 43), Students());
        _signals.RaiseSaveCompleted();
        Assert.Null(Students());
        Cap("1", 20);
        Assert.Empty(_state.ChangesSinceStart(_fall));
        Assert.Equal("43 → 38 students", Line());

        Move(_fall, "B", 3);   // onto C 1: no full slate
        Assert.StartsWith("43 → 0 students · No full slate now", Line());
    }

    [Fact]
    public void WithNoFullSlate_MovingFurtherAway_SaysWhichCoursesCantFit()
    {
        _store.Reload(_sectionRepo, [_winter]); // A 1 and B 1 conflict: two of three courses fit
        _ = _state.Current; // results are lazy: the grid asks at every reload
        Move(_winter, "C", 1); // C 1 joins them on Monday: only one fits
        var change = Assert.Single(_state.ChangesSinceStart(_winter));
        Assert.Equal(-1, change.Partial);
        Assert.StartsWith("Further from a full slate: ", LineOf(_winter));
        Assert.EndsWith(" now", LineOf(_winter));

        _signals.RaiseSaveCompleted();
        Move(_winter, "C", 3);
        Assert.Equal(1, Assert.Single(_state.ChangesSinceStart(_winter)).Partial);
        Assert.StartsWith("Closer to a full slate: only ", LineOf(_winter));
    }

    [Fact]
    public void ABigChange_IsCollapsed_WithTheFullListBehindIt()
    {
        var inputs = _state.Current.Semesters[_fall].Inputs;
        Section S(string course, string code) => new() { CourseId = "c-" + course, SectionCode = code };
        var added = new[] { S("A", "1"), S("A", "2"), S("A", "3"), S("B", "1"), S("B", "2"), S("B", "3"), S("C", "1"), S("C", "2"), S("C", "3") };
        var lost = new[] { S("C", "7"), S("C", "8") };
        var change = new WatchChange("w", null, false, 0, null, [], [], [], [], null, lost, added, SlatesWas: 34, SlatesNow: 34);

        var text = AccessText.ChangeLine(inputs, change, would: false);
        Assert.Equal("Added access to 9 sections in 3 courses · Lost access to 2", text.Line);
        Assert.Equal(
            ["Added access to A 1, 2 and 3", "Added access to B 1, 2 and 3", "Added access to C 1, 2 and 3", "Lost access to C 7 and 8"],
            text.Details);
        Assert.Equal("still 34 full slates · would add access to 9 sections in 3 courses · would lose access to 2",
            AccessText.ChangeLine(inputs, change, would: true).Line);

        // Four named sections or fewer are named in the line.
        var small = change with { AddedAccess = added[..3], LostAccess = lost[..1] };
        var smallText = AccessText.ChangeLine(inputs, small, would: false);
        Assert.Equal("Added access to A 1, 2 and 3 · Lost access to C 7", smallText.Line);
        Assert.False(smallText.IsCollapsed);
    }

    [Fact]
    public void ANewSectionNoSlateCanUse_IsNamed_AndOneASlateCanUse_IsAddedAccess()
    {
        // Greg, 2026-12-03: a new lab that clashes with everything must not leave the change box silent.
        AddSection(_fall, "C", "2", 1); // Monday 9:00, the time of A 1, A's only section
        _store.Reload(_sectionRepo, [_fall]);
        var change = Assert.Single(_state.ChangesSinceStart(_fall));
        Assert.Equal("2", Assert.Single(change.UnusableJoiners).SectionCode);
        Assert.Equal("C 2 joined the watch, but no slate can use it · Every slate now uses C 1", LineOf(_fall));

        Move(_fall, "C", 4, code: "2"); // Thursday: a slate can use it now
        change = Assert.Single(_state.ChangesSinceStart(_fall));
        Assert.Empty(change.UnusableJoiners);
        Assert.Equal("2", Assert.Single(change.AddedAccess).SectionCode);
    }

    [Fact]
    public void SectionsNoSlateCanUse_HaveTheirApprovedWords()
    {
        // approved wording (Greg, 2026-12-03)
        var inputs = _state.Current.Semesters[_fall].Inputs;
        Section S(string course, string code) => new() { CourseId = "c-" + course, SectionCode = code };
        WatchChange Joined(params Section[] sections) =>
            new("w", null, false, 0, null, [], [], [], [], null, [], [], JoinedUnusable: sections);

        Assert.False(Joined(S("C", "5")).HasLoss); // students lose nothing: the drag box stays its usual colour
        Assert.Equal("C 5 joined the watch, but no slate can use it",
            AccessText.ChangeLine(inputs, Joined(S("C", "5")), would: false).Line);
        Assert.Equal("C 5 and 6 joined the watch, but no slate can use them",
            AccessText.ChangeLine(inputs, Joined(S("C", "5"), S("C", "6")), would: false).Line);
        Assert.Equal("still no full slate · C 5 would join the watch, but no slate could use it",
            AccessText.ChangeLine(inputs, Joined(S("C", "5")), would: true).Line);

        var many = AccessText.ChangeLine(inputs,
            Joined(S("A", "5"), S("A", "6"), S("C", "5"), S("C", "6"), S("C", "7")), would: false);
        Assert.Equal("5 sections joined the watch, but no slate can use them", many.Line);
        Assert.Equal(["A 5 and 6 joined the watch, but no slate can use them",
                      "C 5, 6 and 7 joined the watch, but no slate can use them"], many.Details);
    }

    [Fact]
    public void EachEvent_HasItsApprovedWords_InTheTablesOrder()
    {
        var inputs = _state.Current.Semesters[_fall].Inputs;
        var a = new Section { CourseId = "c-A", SectionCode = "1" };
        WatchChange Empty() => new("w", null, false, 0, null, [], [], [], [], null, [], []);
        string Line(WatchChange c) => AccessText.ChangeLine(inputs, c, would: false).Line;

        Assert.Equal("No full slate now", Line(Empty() with { FullSlate = false }));
        Assert.Equal("Has a full slate now · C joined the watch", Line(Empty() with { FullSlate = true, CoursesJoined = ["c-C"] }));
        // A gain says what it strands, so later moves show as the count changing (Greg, 2026-12-02)
        Assert.Equal("Has a full slate now · 3 sections stranded", Line(Empty() with { FullSlate = true, StrandedNow = 3 }));
        Assert.Equal("would have 4 full slates · 1 section stranded",
            AccessText.ChangeLine(inputs, Empty() with { FullSlate = true, StrandedNow = 1, SlatesNow = 4 }, would: true).Line);
        Assert.Equal("Every slate now uses A 1", Line(Empty() with { NowEssential = [a] }));
        Assert.Equal("Every slate now mixes campuses", Line(Empty() with { Mixes = true }));
        Assert.Equal("Slates no longer all mix campuses", Line(Empty() with { Mixes = false }));
        Assert.Equal("Lost access to A 1", Line(Empty() with { LostAccess = [a] }));
        Assert.Equal("B left the watch · Every slate now uses A 1",
            Line(Empty() with { NowEssential = [a], CoursesLeft = ["c-B"] }));
    }

    [Fact]
    public void TheNumberOfFullSlates_LeadsEveryWhatIf_AndAChangedCountLeadsTheBlueLine()
    {
        // Greg, 2026-12-02: the drag box and the card always answer, leading with the count; the blue line names the
        // count only when it changed; fewer slates alone is not bad news.
        var inputs = _state.Current.Semesters[_fall].Inputs;
        var a = new Section { CourseId = "c-A", SectionCode = "1" };
        WatchChange Full(int was, int now) => new("w", null, false, 0, null, [], [], [], [], null, [], [], SlatesWas: was, SlatesNow: now);
        string Would(WatchChange c) => AccessText.ChangeLine(inputs, c, would: true).Line;
        string Line(WatchChange c) => AccessText.ChangeLine(inputs, c, would: false).Line;

        Assert.True(Full(34, 34).IsEmpty);
        Assert.Equal("still 34 full slates", Would(Full(34, 34)));
        Assert.Equal("still 34 full slates · would lose access to A 1", Would(Full(34, 34) with { LostAccess = [a] }));
        Assert.Equal("34 → 12 full slates · would lose access to A 1", Would(Full(34, 12) with { LostAccess = [a] }));
        Assert.Equal("34 → 31 full slates", Would(Full(34, 31)));
        Assert.Equal("2 → 1 full slate", Would(Full(2, 1)));
        Assert.Equal("34 → 31 full slates", Line(Full(34, 31)));
        Assert.False(Full(34, 31).HasLoss);
        Assert.Equal("still more than 10,000 full slates", Would(Full(10000, 10000) with { CappedWas = true, CappedNow = true }));
        Assert.Equal("More than 10,000 → 9,500 full slates", Line(Full(10000, 9500) with { CappedWas = true }));
        Assert.Equal("its sections still fit together", Would(Full(1, 1) with { SingleSection = true }));

        WatchChange None(int covers, int partial) => new("w", null, false, partial, null, [], [], [], [], null, [], [],
            BestNow: new BestPartial(covers, 8, [], []));
        Assert.Equal("still no full slate · 6 of 8 courses fit", Would(None(6, 0)));
        Assert.Equal("still no full slate · closer: 7 of 8 courses would fit", Would(None(7, 1)));
        Assert.Equal("still no full slate · further: 5 of 8 courses would fit", Would(None(5, -1)));
        // Closer or further names who is out of reach (Greg, 2026-12-03).
        Assert.Equal("still no full slate · closer: 7 of 8 courses would fit · only B couldn't fit",
            Would(None(7, 1) with { BestNow = new BestPartial(7, 8, [["c-B"]], ["c-B"]) }));
        Assert.Equal("still no full slate · further: 6 of 8 courses would fit · B and C couldn't fit",
            Would(None(6, -1) with { BestNow = new BestPartial(6, 8, [["c-B", "c-C"]], ["c-B", "c-C"]) }));
        Assert.Equal("still no full slate · 6 of 8 courses fit",
            Would(None(6, 0) with { BestNow = new BestPartial(6, 8, [["c-B", "c-C"]], ["c-B", "c-C"]) }));
        Assert.Equal("still no full slate", Would(None(6, 0) with { BestNow = new BestPartial(6, 8, [], [], Complete: false) }));

        WatchChange Unchecked() => new("w", null, false, 0, null, [], [], [], [], null, [], []);
        Assert.Equal("too many courses to check", Would(Unchecked() with { TooLarge = true }));
        Assert.Equal("Incomplete: not checked", Would(Unchecked() with { Incomplete = true }));
    }
}

/// <summary>
/// A components save starts the watches of those courses again: such edits aren't schedule moves, so a change line
/// would mislead.
/// <para>
/// Seed: course L with a lecture and a lab that meet at the same time, tagged for the watch "Z". With both as
/// components the watch has no full slate; once L's only component is the lecture, the lab is an alternative.
/// </para>
/// </summary>
public sealed class AccessChangesComponentsTests : IDisposable
{
    private readonly SettingsFileGuard _settingsGuard = new();
    private readonly ExtensionDataDbFixture _fx = new();
    private readonly SectionStore _store = new();
    private readonly GridChangeNotifier _notifier = new();
    private readonly SectionRepository _sectionRepo;
    private readonly AccessState _state;
    private readonly AccessSetupService _setup;
    private readonly SchedulingEnvironmentValue _lecture = new() { Name = "Lecture", SortOrder = 0 };
    private readonly SchedulingEnvironmentValue _lab = new() { Name = "Laboratory", SortOrder = 1 };
    private readonly string _fall;

    public AccessChangesComponentsTests()
    {
        var db = _fx.Db;
        _sectionRepo = new SectionRepository(db);
        var courseRepo = new CourseRepository(db);
        var ayRepo = new AcademicYearRepository(db);
        var semesterRepo = new SemesterRepository(db);
        var envRepo = new SchedulingEnvironmentRepository(db);

        courseRepo.Insert(new Course { Id = "c-L", CalendarCode = "L", Title = "L" });
        var year = new AcademicYear { Name = "2025-2026" };
        ayRepo.Insert(year);
        var fall = new Semester { AcademicYearId = year.Id, Name = "Fall", SortOrder = 0 };
        semesterRepo.Insert(fall);
        _fall = fall.Id;
        var tag = new SchedulingEnvironmentValue { Name = "Z", IsAccessWatch = true };
        envRepo.Insert(SchedulingEnvironmentTypes.Tag, tag);
        envRepo.Insert(SchedulingEnvironmentTypes.SectionType, _lecture);
        envRepo.Insert(SchedulingEnvironmentTypes.SectionType, _lab);
        foreach (var (code, type) in new[] { ("L1", _lecture.Id), ("L2", _lab.Id) })
            _sectionRepo.Insert(new Section
            {
                CourseId = "c-L", SemesterId = _fall, SectionCode = code, SectionTypeId = type, TagIds = [tag.Id],
                Schedule = [new SectionDaySchedule { Day = 1, StartMinutes = 540, DurationMinutes = 60 }],
            });

        _state = AccessStateTestSupport.For(db, _store, _notifier);
        _setup = new AccessSetupService(db, envRepo, courseRepo, _sectionRepo, new AccessChecksSetupRepository(db),
            _state, _notifier, () => true);
        _store.Reload(_sectionRepo, [_fall]);
    }

    /// <summary>Releases the database and the settings guard.</summary>
    public void Dispose()
    {
        _fx.Dispose();
        _settingsGuard.Dispose();
    }

    [Fact]
    public void ACourseComponentsSave_StartsItsWatchAgain()
    {
        _setup.SaveSetup(new HashSet<string> { _lecture.Id, _lab.Id },
            new Dictionary<string, IReadOnlyList<string>> { ["c-L"] = [_lecture.Id, _lab.Id] });
        Assert.False(AccessChanges.HasFullSlate(_state.Current.Semesters[_fall].Watches.Single().Analysis));

        _setup.SaveCourseComponents(new Dictionary<string, IReadOnlyList<string>> { ["c-L"] = [_lecture.Id] });
        Assert.True(AccessChanges.HasFullSlate(_state.Current.Semesters[_fall].Watches.Single().Analysis));
        Assert.Empty(_state.ChangesSinceStart(_fall)); // a full slate now, but not from a schedule move
    }

    [Fact]
    public void ATypeLevelSave_StartsEveryWatchAgain()
    {
        _ = _state.Current;
        _setup.SaveNoComponents(); // no type is a component any more: the lab becomes an alternative
        Assert.True(AccessChanges.HasFullSlate(_state.Current.Semesters[_fall].Watches.Single().Analysis));
        Assert.Empty(_state.ChangesSinceStart(_fall));
    }
}
