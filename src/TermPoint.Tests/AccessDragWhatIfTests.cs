using TermPoint.Data.Repositories;
using TermPoint.Models;
using TermPoint.Services;
using TermPoint.Services.Access;
using TermPoint.ViewModels.Access;
using TermPoint.ViewModels.Management;
using Xunit;

namespace TermPoint.Tests;

/// <summary>
/// The drag line (Access Analyzer piece G): <see cref="AccessNotices.WhatIf"/> compares a proposal with the saved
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

    private IReadOnlyList<string> Lines(string semesterId, Proposal proposal)
    {
        var (view, changes) = AccessNotices.WhatIf(_state.Current.Semesters[semesterId], proposal);
        return AccessText.WhatIfLines(view, changes, _ => "Y2");
    }

    /// <summary>Releases the database and the settings guard.</summary>
    public void Dispose()
    {
        _fx.Dispose();
        _settingsGuard.Dispose();
    }

    [Fact]
    public void ADropThatBreaksTheWatch_SaysSo_AndLeavesTheSavedStateAlone()
    {
        var savedFall = _state.Current.Semesters[_fall];
        var before = savedFall.Watches.Single().Analysis;

        var (view, changes) = AccessNotices.WhatIf(savedFall, MoveTo(_fall, "B", 1)); // B 1 onto A 1's Monday

        var change = Assert.Single(changes);
        Assert.Equal(AccessChangeKind.Lost, change.Kind);
        Assert.Equal(["Access: Y2's sections would no longer fit together."], AccessText.WhatIfLines(view, changes, _ => "Y2"));
        // Nothing saved changed: the same snapshot, the same analysis, no notice.
        Assert.Same(savedFall, _state.Current.Semesters[_fall]);
        Assert.Same(before, _state.Current.Semesters[_fall].Watches.Single().Analysis);
        Assert.True(before.HasSlate);
        Assert.Empty(_state.Notices);
    }

    [Fact]
    public void ADropThatMendsTheWatch_IsGoodNews()
    {
        var (view, changes) = AccessNotices.WhatIf(_state.Current.Semesters[_winter], MoveTo(_winter, "B", 2));

        var change = Assert.Single(changes);
        Assert.False(change.IsBad);
        Assert.Equal(["Access: Y2's sections would fit together again."], AccessText.WhatIfLines(view, changes, _ => "Y2"));
    }

    [Fact]
    public void ADropThatChangesNothingForAccess_SaysNothing() =>
        Assert.Empty(Lines(_fall, MoveTo(_fall, "C", 5)));

    [Fact]
    public void AnUntaggedSection_AnalysesNoWatch() =>
        Assert.Empty(AccessNotices.WhatIf(_state.Current.Semesters[_fall], MoveTo(_fall, "D", 1)).Changes);

    [Fact]
    public void ACancelledWhatIf_Throws()
    {
        using var cancel = new CancellationTokenSource();
        cancel.Cancel();
        Assert.Throws<OperationCanceledException>(() =>
            AccessNotices.WhatIf(_state.Current.Semesters[_fall], MoveTo(_fall, "B", 1), cancel.Token));
    }

    [Fact]
    public void MoreThanTwoChanges_ShowTheWorstAndACount()
    {
        var inputs = _state.Current.Semesters[_fall].Inputs;
        var changes = new[]
        {
            new AccessChange("w1", AccessChangeKind.Lost, false, [], []),
            new AccessChange("w2", AccessChangeKind.Mixes, false, [], []),
            new AccessChange("w3", AccessChangeKind.Restored, false, [], []),
        };
        var names = new Dictionary<string, string> { ["w1"] = "Enviro Y2", ["w2"] = "Bio Y1", ["w3"] = "Chem Y3" };

        Assert.Equal(["Access: Enviro Y2 would have no full slate.", "Access: and 2 more watches."],
            AccessText.WhatIfLines(inputs, changes, id => names[id]));
        Assert.Equal(["Access: Enviro Y2 would have no full slate.", "Access: every Bio Y1 slate would mix campuses."],
            AccessText.WhatIfLines(inputs, changes[..2], id => names[id]));
    }

    [Fact]
    public void EachKind_HasItsApprovedClause()
    {
        var inputs = _state.Current.Semesters[_fall].Inputs;
        var a = inputs.Sections.Single(s => s.CourseId == "c-A");
        string Line(AccessChangeKind kind, IReadOnlyList<string>? ids = null, IReadOnlyList<string>? courses = null) =>
            AccessText.WhatIfLine(inputs, new AccessChange("w", kind, false, ids ?? [], courses ?? []), "Enviro Y2");

        Assert.Equal("Access: Enviro Y2 would have a full slate again.", Line(AccessChangeKind.Restored));
        Assert.Equal("Access: every Enviro Y2 slate would use A 1.", Line(AccessChangeKind.Essential, [a.Id]));
        Assert.Equal("Access: A 1 would be stranded in Enviro Y2.", Line(AccessChangeKind.Stranded, [a.Id]));
        Assert.Equal("Access: A would leave Enviro Y2.", Line(AccessChangeKind.Left, courses: ["c-A"]));
    }
}
