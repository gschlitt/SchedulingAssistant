using System.Text.Json.Nodes;
using TermPoint.Data.Repositories;
using TermPoint.Models;
using TermPoint.Services;
using TermPoint.ViewModels.GridView;
using TermPoint.ViewModels.Management;
using Xunit;

namespace TermPoint.Tests;

/// <summary>
/// What reserves save (designs/access-guidance/reserves.md, "What is saved" and "Reserves already in use"): a section
/// reserve's <see cref="SectionReserve.Maximum"/> box and a reserve's link to a tag
/// (<see cref="SchedulingEnvironmentValue.ReserveTagId"/>). Both are written only when set, so reserves saved by the
/// released version (1.2.5, which has neither) come through an edit and a save exactly as they were, and a database
/// that doesn't use them is unchanged. Deleting a tag unlinks its reserve. Driven over a temp database; no UI.
/// </summary>
public sealed class ReserveSavedFieldsTests : IDisposable
{
    /// <summary>Protects the developer's real settings.json.</summary>
    private readonly SettingsFileGuard _settingsGuard = new();

    /// <summary>Temp database plus a write lock held as writer.</summary>
    private readonly ExtensionDataDbFixture _fx = new();

    private readonly SectionRepository _sections;
    private readonly SchedulingEnvironmentRepository _env;

    /// <summary>The reserves offered to the section editor.</summary>
    private static readonly List<SchedulingEnvironmentValue> EditorReserves =
    [
        new() { Id = "rsv-1", Name = "Athletes" },
        new() { Id = "rsv-2", Name = "ENPH" },
    ];

    /// <summary>Builds the repositories over the temp database.</summary>
    public ReserveSavedFieldsTests()
    {
        _sections = new SectionRepository(_fx.Db);
        _env = new SchedulingEnvironmentRepository(_fx.Db);
    }

    /// <summary>Releases the temp database and restores the settings file.</summary>
    public void Dispose()
    {
        _fx.Dispose();
        _settingsGuard.Dispose();
    }

    /// <summary>Answers every confirmation with yes.</summary>
    private sealed class YesDialog : IDialogService
    {
        public Task<bool> Confirm(string message, string confirmLabel = "Delete") => Task.FromResult(true);
        public Task ShowError(string message) => Task.CompletedTask;
    }

    /// <summary>Inserts a section with two reserves, written as the released version writes them (no Maximum key).</summary>
    /// <returns>The section's id.</returns>
    private string InsertReleasedSection()
    {
        var section = new Section
        {
            SemesterId = "sem-1", CourseId = "c-1", SectionCode = "A01",
            Reserves = [new() { ReserveId = "rsv-1", Code = 10 }, new() { ReserveId = "rsv-2", Code = 23 }],
        };
        _sections.Insert(section);
        return section.Id;
    }

    /// <summary>Opens the section editor on a section loaded from the database, as the list does; Save writes it back.</summary>
    /// <param name="id">The section's id.</param>
    /// <returns>The editor.</returns>
    private SectionEditViewModel OpenEditor(string id) =>
        SectionCloneTests.MakeEditorVm(SectionListViewModel.CloneSection(_sections.GetById(id)!),
            new List<SchedulingEnvironmentValue>(),
            onSave: s => { _sections.Update(s); return Task.CompletedTask; },
            allReserves: EditorReserves);

    /// <summary>The raw JSON of the section's reserves, as saved.</summary>
    private JsonArray RawReserves(string id) => _fx.ReadData("Sections", id)["reserves"]!.AsArray();

    /// <summary>
    /// Reserves saved by the released version, numbers and no tags, are still there after this version opens the section,
    /// edits something else and saves it: same reserves, same numbers, Maximum read as unticked and not written.
    /// </summary>
    [Fact]
    public async Task ReleasedReserves_SurviveAnEditAndSave_Unchanged()
    {
        var id = InsertReleasedSection();
        Assert.All(RawReserves(id), r => Assert.Null(r!["maximum"]));   // as 1.2.5 writes them

        var editor = OpenEditor(id);
        Assert.All(editor.ReserveSelections, r => Assert.False(r.Maximum));
        editor.Notes = "edited";
        await editor.SaveCommand.ExecuteAsync(null);

        var back = _sections.GetById(id)!;
        Assert.Equal("edited", back.Notes);
        Assert.Equal(new[] { ("rsv-1", 10, false), ("rsv-2", 23, false) },
                     back.Reserves.Select(r => (r.ReserveId, r.Code, r.Maximum)));
        Assert.All(RawReserves(id), r => Assert.Null(r!["maximum"]));
    }

    /// <summary>The editor's Maximum box is saved when ticked and reads back; unticking it removes the key again.</summary>
    [Fact]
    public async Task EditorMaximum_IsSavedWhenTicked_AndRemovedWhenUnticked()
    {
        var id = InsertReleasedSection();

        var editor = OpenEditor(id);
        editor.ReserveSelections.Single(r => r.Value.Id == "rsv-2").Maximum = true;
        await editor.SaveCommand.ExecuteAsync(null);

        Assert.True(_sections.GetById(id)!.Reserves.Single(r => r.ReserveId == "rsv-2").Maximum);
        Assert.False(_sections.GetById(id)!.Reserves.Single(r => r.ReserveId == "rsv-1").Maximum);
        Assert.True(RawReserves(id).Single(r => r!["reserveId"]!.GetValue<string>() == "rsv-2")!["maximum"]!.GetValue<bool>());

        editor = OpenEditor(id);
        Assert.True(editor.ReserveSelections.Single(r => r.Value.Id == "rsv-2").Maximum);   // seeded from the section
        editor.ReserveSelections.Single(r => r.Value.Id == "rsv-2").Maximum = false;
        await editor.SaveCommand.ExecuteAsync(null);

        Assert.All(RawReserves(id), r => Assert.Null(r!["maximum"]));
    }

    /// <summary>Ticking Maximum alone counts as an unapplied change, so closing the card can't silently drop it.</summary>
    [Fact]
    public void EditorMaximum_IsAnUnappliedChange()
    {
        var editor = OpenEditor(InsertReleasedSection());
        Assert.False(editor.HasUnappliedChanges);

        editor.ReserveSelections.Single(r => r.Value.Id == "rsv-1").Maximum = true;

        Assert.True(editor.HasUnappliedChanges);
    }

    /// <summary>
    /// A reserve saved by the released version (no tag link) is renamed through the Reserves list: the link is not
    /// invented and not written. A linked reserve keeps its link through a rename.
    /// </summary>
    [Fact]
    public void ReserveRename_KeepsTheLinkOrItsAbsence()
    {
        _env.Insert(SchedulingEnvironmentTypes.Reserve, new SchedulingEnvironmentValue { Id = "rsv-1", Name = "Athletes" });
        _env.Insert(SchedulingEnvironmentTypes.Reserve, new SchedulingEnvironmentValue { Id = "rsv-2", Name = "ENPH", ReserveTagId = "tag-enph" });
        var list = NewList(SchedulingEnvironmentTypes.Reserve, "Reserve Codes", new YesDialog());

        Rename(list, "rsv-1", "Varsity athletes");
        Rename(list, "rsv-2", "ENPH students");

        Assert.Null(_fx.ReadData("SchedulingEnvironmentValues", "rsv-1")["reserveTagId"]);
        Assert.Equal("tag-enph", _env.GetById("rsv-2")!.ReserveTagId);
        Assert.Equal("ENPH students", _env.GetById("rsv-2")!.Name);
    }

    /// <summary>
    /// Deleting a tag unlinks the reserve linked to it (its seats are then for students in no watch); the reserve, the
    /// sections that use it and their numbers stay, and a reserve linked to another tag is untouched.
    /// </summary>
    [Fact]
    public async Task TagDelete_UnlinksItsReserve_AndKeepsEverySectionsReserve()
    {
        _env.Insert(SchedulingEnvironmentTypes.Tag, new SchedulingEnvironmentValue { Id = "tag-enph", Name = "ENPH" });
        _env.Insert(SchedulingEnvironmentTypes.Tag, new SchedulingEnvironmentValue { Id = "tag-mech", Name = "MECH" });
        _env.Insert(SchedulingEnvironmentTypes.Reserve, new SchedulingEnvironmentValue { Id = "rsv-1", Name = "MECH", ReserveTagId = "tag-mech" });
        _env.Insert(SchedulingEnvironmentTypes.Reserve, new SchedulingEnvironmentValue { Id = "rsv-2", Name = "ENPH", ReserveTagId = "tag-enph" });
        var id = InsertReleasedSection();
        var list = NewList(SchedulingEnvironmentTypes.Tag, "Tags", new YesDialog());
        list.SelectedItem = list.Items.Single(v => v.Id == "tag-enph");

        await list.DeleteCommand.ExecuteAsync(null);

        Assert.Null(list.LastErrorMessage);
        Assert.Null(_env.GetById("tag-enph"));
        Assert.NotNull(_env.GetById("rsv-2"));
        Assert.Null(_env.GetById("rsv-2")!.ReserveTagId);
        Assert.Equal("tag-mech", _env.GetById("rsv-1")!.ReserveTagId);
        Assert.Equal(new[] { ("rsv-1", 10), ("rsv-2", 23) }, _sections.GetById(id)!.Reserves.Select(r => (r.ReserveId, r.Code)));
    }

    /// <summary>Renames a value through the list's real Edit and Save commands.</summary>
    private static void Rename(SchedulingEnvironmentListViewModel list, string id, string name)
    {
        list.SelectedItem = list.Items.Single(v => v.Id == id);
        list.EditCommand.Execute(null);
        list.EditVm!.Name = name;
        list.EditVm.SaveCommand.Execute(null);
    }

    /// <summary>Builds a Scheduling Environment list, with the real Section List it reloads, over the temp database.</summary>
    private SchedulingEnvironmentListViewModel NewList(string type, string name, IDialogService dialog)
    {
        var db = _fx.Db;
        var courses = new CourseRepository(db);
        var subjects = new SubjectRepository(db);
        var instructors = new InstructorRepository(db);
        var semesterContext = new SemesterContext();
        var sectionStore = new SectionStore();
        var sectionList = new SectionListViewModel(_sections, courses, subjects, instructors,
            new RoomRepository(db), new LegalStartTimeRepository(db), new SemesterRepository(db),
            new BlockPatternRepository(db), new SectionCodePatternRepository(db), semesterContext, sectionStore,
            _env, new CampusRepository(db), new MeetingRepository(db), dialog, _fx.Lock,
            FocusTestSupport.AllFocus(semesterContext, sectionStore),
            FocusTestSupport.NoColours(courses, subjects, sectionStore), new SectionMarks());
        return new SchedulingEnvironmentListViewModel(type, name, _env, _sections, courses, instructors,
            db, sectionList, dialog, _fx.Lock);
    }
}
