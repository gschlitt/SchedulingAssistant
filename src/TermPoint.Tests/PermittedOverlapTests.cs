using TermPoint.Data.Repositories;
using TermPoint.Models;
using TermPoint.Services;
using TermPoint.Services.Access;
using TermPoint.ViewModels.Access;
using TermPoint.ViewModels.GridView;
using TermPoint.ViewModels.Management;
using Xunit;
using static TermPoint.Tests.AccessTestKit;

namespace TermPoint.Tests;

/// <summary>
/// Permitted overlaps (<see cref="Section.PermittedOverlaps"/>, Greg 2026-12-02): two overlapping sections students may
/// take together. Covers the two-sided rule (<see cref="OverlapPermits"/>), the engine treating a permitted pair as no
/// conflict, the copies (editing clone keeps, Copy command drops, Copy Semester translates IDs), the wording, and the
/// grid menu's "Overlaps with..." checklist over a real temp database.
/// </summary>
public sealed class PermittedOverlapTests
{
    // ── The two-sided rule ─────────────────────────────────────────────────────

    /// <summary>Set writes both sides; a pair counts only when both list each other; unsetting clears both.</summary>
    [Fact]
    public void Set_WritesBothSides_AndAllowsNeedsBoth()
    {
        var a = Sec("BMEG230", "T1A", meetings: At(1, 15, 17));
        var b = Sec("BMEG230", "L1A", meetings: At(1, 15, 17));

        OverlapPermits.Set(a, b, true);
        Assert.True(OverlapPermits.Lists(a, b.Id) && OverlapPermits.Lists(b, a.Id));
        Assert.True(OverlapPermits.Allows(a, b) && OverlapPermits.Allows(b, a));

        OverlapPermits.Set(a, b, true);
        Assert.Single(a.PermittedOverlaps);

        b.PermittedOverlaps.Clear();
        Assert.False(OverlapPermits.Allows(a, b));

        OverlapPermits.Set(a, b, false);
        Assert.Empty(a.PermittedOverlaps);
        Assert.Empty(b.PermittedOverlaps);
    }

    /// <summary>A section cannot be permitted to overlap itself.</summary>
    [Fact]
    public void Set_SameSection_Throws()
    {
        var a = Sec("BMEG230", "T1A");
        Assert.Throws<ArgumentException>(() => OverlapPermits.Set(a, a, true));
    }

    /// <summary>A permitted pair is no conflict and has no overlapping meetings, but still overlaps in time.</summary>
    [Fact]
    public void PermittedPair_IsNoConflict_ButStillOverlaps()
    {
        var a = Sec("BMEG230", "T1A", meetings: At(1, 15, 17));
        var b = Sec("BMEG230", "L1A", meetings: At(1, 15, 17));
        Assert.True(SectionOverlap.Conflicts(a, b));

        OverlapPermits.Set(a, b, true);

        Assert.False(SectionOverlap.Conflicts(a, b));
        Assert.Empty(SectionOverlap.OverlappingMeetings(a, b));
        Assert.True(SectionOverlap.Overlaps(a, b));
    }

    // ── The engine ─────────────────────────────────────────────────────────────

    /// <summary>
    /// Two courses whose only sections overlap have no full slate; once the pair is permitted they have one, and
    /// neither section is stranded.
    /// </summary>
    [Fact]
    public void Engine_PermittedPair_MakesASlate()
    {
        var a = Sec("CPEN481", "A", meetings: At(Mw, 10, 11));
        var b = Sec("ELEC481", "A", meetings: At(Mw, 10, 11));
        Assert.False(AnalyzeAll(Simple([a, b])).HasSlate);

        OverlapPermits.Set(a, b, true);
        var analysis = AnalyzeAll(Simple([a, b]));

        Assert.Equal(1, analysis.SlateCount);
        Assert.DoesNotContain(analysis.Roles.Values, r => r == SectionRole.Stranded);
    }

    /// <summary>A one-sided entry (as if half-written) does not make a slate: it never hides a conflict.</summary>
    [Fact]
    public void Engine_OneSidedEntry_DoesNotMakeASlate()
    {
        var a = Sec("CPEN481", "A", meetings: At(Mw, 10, 11));
        var b = Sec("ELEC481", "A", meetings: At(Mw, 10, 11));
        a.PermittedOverlaps.Add(new PermittedOverlap { SectionId = b.Id });

        Assert.False(AnalyzeAll(Simple([a, b])).HasSlate);
    }

    // ── Copies ─────────────────────────────────────────────────────────────────

    /// <summary>The editing clone keeps every permit and each entry's unknown JSON fields, in fresh objects.</summary>
    [Fact]
    public void CloneSection_KeepsPermits()
    {
        var a = Sec("BMEG230", "T1A");
        var entry = new PermittedOverlap { SectionId = "other" };
        entry.ExtensionData = new() { ["future"] = System.Text.Json.JsonDocument.Parse("1").RootElement };
        a.PermittedOverlaps.Add(entry);

        var clone = SectionListViewModel.CloneSection(a);

        var copied = Assert.Single(clone.PermittedOverlaps);
        Assert.NotSame(entry, copied);
        Assert.Equal("other", copied.SectionId);
        Assert.True(copied.ExtensionData!.ContainsKey("future"));
    }

    /// <summary>Remap translates IDs to the copies', drops entries whose section was not copied, keeps unknown fields.</summary>
    [Fact]
    public void Remap_TranslatesIds_AndDropsTheUncopied()
    {
        var a = Sec("BMEG230", "T1A");
        var kept = new PermittedOverlap { SectionId = "old-b" };
        kept.ExtensionData = new() { ["future"] = System.Text.Json.JsonDocument.Parse("1").RootElement };
        a.PermittedOverlaps.Add(kept);
        a.PermittedOverlaps.Add(new PermittedOverlap { SectionId = "old-gone" });

        var copy = OverlapPermits.Remap(a, new Dictionary<string, string> { ["old-b"] = "new-b" });

        var entry = Assert.Single(copy);
        Assert.Equal("new-b", entry.SectionId);
        Assert.True(entry.ExtensionData!.ContainsKey("future"));
    }

    // ── Wording ────────────────────────────────────────────────────────────────

    /// <summary>The approved lines: same-course partners by section code, others by heading; the panel's hover sentences.</summary>
    [Fact]
    public void Wording_IsTheApprovedText()
    {
        var t1a = Sec("BMEG230", "T1A");
        var l1a = Sec("BMEG230", "L1A");
        var other = Sec("CPEN481", "A");
        string? Code(string? id) => id;

        Assert.Equal("L1A", AccessText.PermitPartnerName(t1a, l1a, Code));
        Assert.Equal("CPEN481 A", AccessText.PermitPartnerName(t1a, other, Code));
        Assert.Equal("Overlaps with Lab-1, Lab-2", AccessText.PermittedOverlapCardLine(["Lab-1", "Lab-2"]));
        Assert.Equal("1 permitted overlap", AccessText.PermittedOverlapsPanelLine(1));
        Assert.Equal("2 permitted overlaps", AccessText.PermittedOverlapsPanelLine(2));
        Assert.Equal("BMEG230 T1A overlaps with L1A. Change these by right-clicking a section on the schedule grid.",
            AccessText.PermittedOverlapsPanelTip([(t1a, l1a)], Code));
        Assert.Equal("BMEG230 L1A  Tue 15:00–17:00", AccessText.OverlapChecklistRow("BMEG230 L1A", At(1, 15, 17)));
    }
}

/// <summary>
/// The grid menu's "Overlaps with..." checklist and Copy Semester's "Include any permitted overlaps", over a real temp
/// database. Seed (as <c>AccessPictureTests</c>): courses A and B and the watched tag "W"; Fall: A 1 (Monday), A 2
/// (Tuesday), B 1 (Monday), B 2 (Wednesday), all 9:00-10:00, so A 1 and B 1 overlap and there are three slates.
/// </summary>
public sealed class PermittedOverlapMenuTests : IDisposable
{
    private readonly SettingsFileGuard _settingsGuard = new();
    private readonly ExtensionDataDbFixture _fx = new();
    private readonly SectionStore _store = new();
    private readonly GridChangeNotifier _notifier = new();
    private readonly SectionRepository _sectionRepo;
    private readonly AcademicYearRepository _ayRepo;
    private readonly SemesterRepository _semesterRepo;
    private readonly AccessState _state;
    private readonly AccessPicture _picture;
    private readonly SchedulingEnvironmentValue _tag = new() { Name = "W", IsAccessWatch = true };
    private readonly AcademicYear _year = new() { Name = "2025-2026" };
    private readonly Semester _fall;
    private readonly Semester _winter;

    public PermittedOverlapMenuTests()
    {
        var db = _fx.Db;
        _sectionRepo = new SectionRepository(db);
        _ayRepo = new AcademicYearRepository(db);
        _semesterRepo = new SemesterRepository(db);
        var courseRepo = new CourseRepository(db);
        foreach (var code in new[] { "A", "B" })
            courseRepo.Insert(new Course { Id = "c-" + code, CalendarCode = code, Title = code });
        _ayRepo.Insert(_year);
        _fall = new Semester { AcademicYearId = _year.Id, Name = "Fall", SortOrder = 0 };
        _winter = new Semester { AcademicYearId = _year.Id, Name = "Winter", SortOrder = 1 };
        _semesterRepo.Insert(_fall);
        _semesterRepo.Insert(_winter);
        new SchedulingEnvironmentRepository(db).Insert(SchedulingEnvironmentTypes.Tag, _tag);

        AddSection("A", "1", 1); AddSection("A", "2", 2);
        AddSection("B", "1", 1); AddSection("B", "2", 3);

        _state = AccessStateTestSupport.For(db, _store, _notifier);
        _picture = new AccessPicture(_state);
        _store.Reload(_sectionRepo, [_fall.Id]);
        Assert.True(_picture.OpenWatch(_tag.Id));
    }

    private void AddSection(string course, string code, int day) =>
        _sectionRepo.Insert(new Section
        {
            CourseId = "c-" + course, SemesterId = _fall.Id, SectionCode = code, TagIds = [_tag.Id],
            Schedule = [new SectionDaySchedule { Day = day, StartMinutes = 540, DurationMinutes = 60 }],
        });

    private Section Get(string course, string code, string? semesterId = null) =>
        _sectionRepo.GetAll(semesterId ?? _fall.Id).Single(s => s.CourseId == "c-" + course && s.SectionCode == code);

    /// <summary>Releases the database and the settings guard.</summary>
    public void Dispose()
    {
        _picture.Dispose();
        _fx.Dispose();
        _settingsGuard.Dispose();
    }

    /// <summary>A menu loaded for a section, the grid's reload wired to the store as the grid wires it.</summary>
    private SectionContextMenuViewModel LoadMenu(Section section, WriteLockService? lockService = null,
        FakeSectionCardState? cards = null)
    {
        var menu = new SectionContextMenuViewModel(_sectionRepo, _ => _store.Reload(_sectionRepo, [_fall.Id]),
            lockService ?? _fx.Lock, cards ?? new FakeSectionCardState(), new SectionMarks(), _picture);
        menu.Load(section, section.Schedule[0].Day, section.Schedule[0].StartMinutes, [], [], [],
            detailsHeading: "A " + section.SectionCode);
        return menu;
    }

    /// <summary>The checklist lists the watch's overlapping sections only (B 1 for A 1), unticked at first.</summary>
    [Fact]
    public void Checklist_ListsTheOverlappingSections()
    {
        var menu = LoadMenu(Get("A", "1"));

        Assert.True(menu.HasOverlapsItem);
        var row = Assert.Single(menu.Overlaps);
        Assert.Equal(Get("B", "1").Id, row.Id);
        Assert.Equal("B 1  Mon 9:00–10:00", row.Label);
        Assert.False(row.IsChecked);
    }

    /// <summary>A section nothing overlaps offers no item.</summary>
    [Fact]
    public void NoOverlap_NoItem()
    {
        Assert.False(LoadMenu(Get("A", "2")).HasOverlapsItem);
    }

    /// <summary>Readers don't get the item: a permit is a saved change.</summary>
    [Fact]
    public void Reader_GetsNoItem()
    {
        Assert.False(LoadMenu(Get("A", "1"), new WriteLockService()).HasOverlapsItem);
    }

    /// <summary>
    /// A tick saves both sections at once and the watch gains a slate (A 1 with B 1), and the menu stays open on the
    /// checklist; unticking in the same menu, then from the other section's menu, takes the permit off both again.
    /// </summary>
    [Fact]
    public void Tick_SavesBothSides_AndTheWatchGainsASlate()
    {
        Assert.Equal(3, _picture.Analysis!.SlateCount);
        var a1 = Get("A", "1").Id;
        var b1 = Get("B", "1").Id;

        var menu = LoadMenu(Get("A", "1"));
        menu.IsOpen = true;
        menu.ShowOverlapsCommand.Execute(null);
        menu.Overlaps[0].IsChecked = true;
        menu.ToggleOverlapCommand.Execute(menu.Overlaps[0]);

        Assert.True(OverlapPermits.Allows(_sectionRepo.GetById(a1)!, _sectionRepo.GetById(b1)!));
        Assert.Equal(4, _picture.Analysis!.SlateCount);
        Assert.True(menu.IsOpen);
        Assert.True(menu.IsOverlapsPanelVisible);

        menu.Overlaps[0].IsChecked = false;
        menu.ToggleOverlapCommand.Execute(menu.Overlaps[0]);
        Assert.False(OverlapPermits.Allows(_sectionRepo.GetById(a1)!, _sectionRepo.GetById(b1)!));
        Assert.Equal(3, _picture.Analysis!.SlateCount);
        menu.Overlaps[0].IsChecked = true;
        menu.ToggleOverlapCommand.Execute(menu.Overlaps[0]);
        Assert.Equal(4, _picture.Analysis!.SlateCount);

        var again = LoadMenu(Get("B", "1"));
        Assert.True(again.Overlaps[0].IsChecked);
        again.Overlaps[0].IsChecked = false;
        again.ToggleOverlapCommand.Execute(again.Overlaps[0]);

        Assert.Empty(_sectionRepo.GetById(a1)!.PermittedOverlaps);
        Assert.Empty(_sectionRepo.GetById(b1)!.PermittedOverlaps);
        Assert.Equal(3, _picture.Analysis!.SlateCount);
    }

    /// <summary>With a section card open the tick is refused (the reload would discard the card) and nothing is saved.</summary>
    [Fact]
    public void Tick_WithACardOpen_IsRefused()
    {
        var cards = new FakeSectionCardState();
        var menu = LoadMenu(Get("A", "1"), cards: cards);
        cards.Heading = "B 2";

        menu.Overlaps[0].IsChecked = true;
        menu.ToggleOverlapCommand.Execute(menu.Overlaps[0]);

        Assert.NotNull(menu.RefusalMessage);
        Assert.False(menu.Overlaps[0].IsChecked);
        Assert.Empty(Get("A", "1").PermittedOverlaps);
        Assert.Empty(Get("B", "1").PermittedOverlaps);
    }

    /// <summary>Builds a Copy Semester run from Fall into Winter with meeting times included.</summary>
    private CopySemesterViewModel CopyFallToWinter(bool includePermits)
    {
        var vm = new CopySemesterViewModel(_ayRepo, _semesterRepo, _sectionRepo, _fx.Db, _fx.Lock)
        {
            FromAcademicYear = _year, FromSemester = _fall, ToAcademicYear = _year, ToSemester = _winter,
            CopyAndMore = true, IncludeAllMeetingTimes = true, IncludePermittedOverlaps = includePermits,
        };
        vm.CopyCommand.Execute(null);
        Assert.True(vm.IsComplete, vm.StatusMessage);
        return vm;
    }

    /// <summary>Copy Semester carries a permit over, naming the copies, when its box is ticked (the default).</summary>
    [Fact]
    public void CopySemester_CarriesPermits_ToTheCopies()
    {
        Assert.True(new CopySemesterViewModel(_ayRepo, _semesterRepo, _sectionRepo, _fx.Db, _fx.Lock).IncludePermittedOverlaps);
        PermitA1B1();

        CopyFallToWinter(includePermits: true);

        var a = Get("A", "1", _winter.Id);
        var b = Get("B", "1", _winter.Id);
        Assert.True(OverlapPermits.Allows(a, b));
        Assert.Equal(b.Id, Assert.Single(a.PermittedOverlaps).SectionId);
    }

    /// <summary>Unticked, Copy Semester carries no permit.</summary>
    [Fact]
    public void CopySemester_Unticked_CarriesNone()
    {
        PermitA1B1();

        CopyFallToWinter(includePermits: false);

        Assert.All(_sectionRepo.GetAll(_winter.Id), s => Assert.Empty(s.PermittedOverlaps));
    }

    /// <summary>Permits A 1 with B 1 in the database.</summary>
    private void PermitA1B1()
    {
        var a = Get("A", "1");
        var b = Get("B", "1");
        OverlapPermits.Set(a, b, true);
        _sectionRepo.Update(a);
        _sectionRepo.Update(b);
    }
}
