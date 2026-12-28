using TermPoint.Data.Repositories;
using TermPoint.Models;
using TermPoint.Services;
using TermPoint.Services.Access;
using TermPoint.ViewModels.Access;
using TermPoint.ViewModels.Management;
using Xunit;

namespace TermPoint.Tests;

/// <summary>
/// The drag line (Access Analyzer piece G): <see cref="AccessChanges.WhatIf"/> compares a proposal with the saved
/// analyses, leaves the saved state and its notices alone, and <see cref="AccessText.WhatIfLines"/> words the result
/// (at most two lines, worst first). Real repositories over a temp database.
/// <para>
/// Seed: courses A, B, C, D and a watched tag "Y2" on A, B and C. Fall: A 1 Monday, B 1 Tuesday, C 1 Wednesday, so
/// the watch's single sections fit together; D 1 (untagged) Thursday. Winter: A 1 and B 1 both Monday (they
/// conflict), C 1 Wednesday.
/// </para>
/// </summary>
public sealed class AccessDragWhatIfTests : IDisposable
{
    private readonly SettingsFileGuard _settingsGuard = new();
    private readonly ExtensionDataDbFixture _fx = new();
    private readonly SectionStore _store = new();
    private readonly GridChangeNotifier _notifier = new();
    private readonly SectionRepository _sectionRepo;
    private readonly AccessState _state;
    private readonly SchedulingEnvironmentValue _tag = new() { Name = "Y2", IsAccessWatch = true };
    private readonly string _fall;
    private readonly string _winter;

    public AccessDragWhatIfTests()
    {
        var db = _fx.Db;
        _sectionRepo = new SectionRepository(db);
        var courseRepo = new CourseRepository(db);
        var ayRepo = new AcademicYearRepository(db);
        var semesterRepo = new SemesterRepository(db);
        var envRepo = new SchedulingEnvironmentRepository(db);

        foreach (var code in new[] { "A", "B", "C", "D" })
            courseRepo.Insert(new Course { Id = "c-" + code, CalendarCode = code, Title = code });
        var year = new AcademicYear { Name = "2025-2026" };
        ayRepo.Insert(year);
        var fall = new Semester { AcademicYearId = year.Id, Name = "Fall", SortOrder = 0 };
        var winter = new Semester { AcademicYearId = year.Id, Name = "Winter", SortOrder = 1 };
        semesterRepo.Insert(fall);
        semesterRepo.Insert(winter);
        _fall = fall.Id;
        _winter = winter.Id;
        envRepo.Insert(SchedulingEnvironmentTypes.Tag, _tag);

        foreach (var (course, fallDay, winterDay) in new[] { ("A", 1, 1), ("B", 2, 1), ("C", 3, 3) })
        {
            AddSection(_fall, course, fallDay, tagged: true);
            AddSection(_winter, course, winterDay, tagged: true);
        }
        AddSection(_fall, "D", 4, tagged: false);

        _state = AccessStateTestSupport.For(db, _store, _notifier);
        _store.Reload(_sectionRepo, [_fall, _winter]);
    }

    private void AddSection(string semesterId, string course, int day, bool tagged) =>
        _sectionRepo.Insert(new Section
        {
            CourseId = "c-" + course, SemesterId = semesterId, SectionCode = "1", TagIds = tagged ? [_tag.Id] : [],
            Schedule = [new SectionDaySchedule { Day = day, StartMinutes = 540, DurationMinutes = 60 }],
        });

    /// <summary>A proposal moving one course's section to another day at the same time.</summary>
    private Proposal MoveTo(string semesterId, string course, int day)
    {
        var saved = _state.Current.Semesters[semesterId].Inputs.Sections.Single(s => s.CourseId == "c-" + course);
        var moved = SectionListViewModel.CloneSection(saved);
        moved.Schedule = [new SectionDaySchedule { Day = day, StartMinutes = 540, DurationMinutes = 60 }];
        return new Proposal([moved], []);
    }

    private IReadOnlyList<WhatIfLine> Lines(string semesterId, Proposal proposal)
    {
        var (view, changes) = AccessChanges.WhatIf(_state.Current.Semesters[semesterId], proposal)!.Value;
        return AccessText.WhatIfLines(view, changes, _ => "Y2");
    }

    /// <summary>Releases the database and the settings guard.</summary>
    public void Dispose()
    {
        _fx.Dispose();
        _settingsGuard.Dispose();
    }

    [Fact]
    public void ADropThatBreaksTheWatch_SaysSo_AndLeavesTheCurrentStateAlone()
    {
        var savedFall = _state.Current.Semesters[_fall];
        var before = savedFall.Watches.Single().Analysis;

        var (view, changes) = AccessChanges.WhatIf(savedFall, MoveTo(_fall, "B", 1))!.Value; // B 1 onto A 1's Monday

        var change = Assert.Single(changes);
        Assert.False(change.FullSlate);
        Assert.True(change.HasLoss);
        Assert.Equal([new WhatIfLine("Y2", "its sections would no longer fit together", PlaceLook.Worse)], AccessText.WhatIfLines(view, changes, _ => "Y2"));
        // Nothing changed: the same snapshot, the same analysis, no change line.
        Assert.Same(savedFall, _state.Current.Semesters[_fall]);
        Assert.Same(before, _state.Current.Semesters[_fall].Watches.Single().Analysis);
        Assert.True(before.HasSlate);
        Assert.Empty(_state.ChangesSinceStart(_fall));
    }

    [Fact]
    public void ADropThatMendsTheWatch_IsGoodNews()
    {
        var (view, changes) = AccessChanges.WhatIf(_state.Current.Semesters[_winter], MoveTo(_winter, "B", 2))!.Value;

        var change = Assert.Single(changes);
        Assert.False(change.HasLoss);
        Assert.Equal([new WhatIfLine("Y2", "its sections would fit together", PlaceLook.Improved)], AccessText.WhatIfLines(view, changes, _ => "Y2"));
    }

    [Fact]
    public void ADropThatChangesNothingForAccess_StillAnswers() =>
        // The box is never silent for a watched section (Greg, 2026-12-02).
        Assert.Equal([new WhatIfLine("Y2", "its sections still fit together")], Lines(_fall, MoveTo(_fall, "C", 5)));

    /// <summary>
    /// The drag box's dot: red for any loss, even beside a gain; green for a gain or more students; yellow for neither; grey
    /// when the watch could not be checked, whatever its figures say (Greg, 2026-12-27).
    /// </summary>
    [Fact]
    public void TheDot_IsRedForALoss_GreenForAGain_YellowForNoChange_GreyWhenNotChecked()
    {
        var inputs = _state.Current.Semesters[_fall].Inputs;
        var section = inputs.Sections[0];
        var none = WatchChange.None("w") with { SlatesWas = 4, SlatesNow = 4 };
        PlaceLook Look(WatchChange change, PlaceLook? students = null, bool fewer = false) =>
            Assert.Single(AccessText.WhatIfLines(inputs, [change], _ => "W", _ => students is { } s ? new StudentsFigure("students", s, fewer) : null)).Look;

        Assert.Equal(PlaceLook.Same, Look(none));
        Assert.Equal(PlaceLook.Same, Look(none with { SlatesNow = 2 }));
        Assert.Equal(PlaceLook.Improved, Look(none with { AddedAccess = [section] }));
        Assert.Equal(PlaceLook.Worse, Look(none with { AddedAccess = [section], LostAccess = [section] }));
        Assert.Equal(PlaceLook.Improved, Look(none, PlaceLook.Improved));
        Assert.Equal(PlaceLook.Worse, Look(none with { AddedAccess = [section] }, PlaceLook.Worse));
        // fewer students that still meet the goal: yellow, even beside a gain
        Assert.Equal(PlaceLook.Same, Look(none with { AddedAccess = [section] }, PlaceLook.Same, fewer: true));
        Assert.Equal(PlaceLook.Same, Look(WatchChange.None("w")));   // still no full slate
        Assert.Equal(PlaceLook.Unknown, Look(WatchChange.None("w") with { TooLarge = true }, PlaceLook.Worse));
        Assert.Equal(PlaceLook.Unknown, Look(WatchChange.None("w") with { Incomplete = true }, PlaceLook.Improved));
    }

    [Fact]
    public void AnUntaggedSection_AnalysesNoWatch() =>
        Assert.Empty(AccessChanges.WhatIf(_state.Current.Semesters[_fall], MoveTo(_fall, "D", 1))!.Value.Changes);

    [Fact]
    public void ACancelledWhatIf_ReturnsNull_WithoutThrowing()
    {
        using var cancel = new CancellationTokenSource();
        cancel.Cancel();
        Assert.Null(AccessChanges.WhatIf(_state.Current.Semesters[_fall], MoveTo(_fall, "B", 1), cancel.Token));
    }

    [Fact]
    public void EveryChangedWatch_GetsALine()
    {
        var inputs = _state.Current.Semesters[_fall].Inputs;
        WatchChange Change(string id, bool? full) =>
            new(id, full, false, 0, null, [], [], [], [], null, [], [], SlatesNow: full == true ? 1 : 0);
        var changes = new[] { Change("w1", false), Change("w2", true), Change("w3", false) };
        var names = new Dictionary<string, string> { ["w1"] = "Enviro Y2", ["w2"] = "Bio Y1", ["w3"] = "Chem Y3" };

        Assert.Equal(
            ["Enviro Y2: would have no full slate", "Bio Y1: would have 1 full slate", "Chem Y3: would have no full slate"],
            AccessText.WhatIfLines(inputs, changes, id => names[id]).Select(l => l.ToString()));
    }
}
