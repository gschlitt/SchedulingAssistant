using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using Microsoft.Data.Sqlite;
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
using Xunit.Abstractions;

namespace TermPoint.Tests;

/// <summary>
/// The practice database (<see cref="PracticeDatabase"/>) shows what its checklist promises: each watch's page and drags word for word,
/// read from the page's and the route's own view models. The timetable and its ids are fixed, so the figures are too.
/// After a change of wording or of <c>RegistrationTuning</c>, the messages say what each watch shows now; put that in
/// <see cref="PracticeWatches"/> and write the files again.
/// </summary>
public sealed class PracticeDatabaseTests(ITestOutputHelper output) : IDisposable
{
    /// <summary>Where the checklist is kept, from the repository's root.</summary>
    private const string ChecklistPath = "release_state/access-guidance/guidance-in-app/PRACTICE_CHECKLIST.md";

    /// <summary>How long one drag's checks may take.</summary>
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(30);

    /// <summary>
    /// What a sentence about registration risk can say, a pattern for each different wording. A new wording gets a line here and a
    /// watch that shows it; nothing finds a forgotten one by itself.
    /// </summary>
    private static readonly string[] Wordings =
    [
        // the page
        @"^Registration risk not checked: set a Registration Goal\.$",
        @"^Registration risk: about \d+ of \d+ students could be left without a full slate\. Simulated registrations showed this risk, but no single cause stood out\.$",
        @"^Registration risk: about 1 in \d+ students could be left without a full slate\. Simulated registrations showed",
        @"^Registration risk: about \d in 10 students",
        @"[A-Z]{4}\d+ A\d\d students can register only in [A-Z]{4}\d+ A\d\d\. .* also register in that section,.* without an ",
        @"[A-Z]\d\d and [A-Z]\d\d students can register only in [A-Z]{4}\d+ [A-Z]\d\d or [A-Z]\d\d\. .* also register in those sections,.* without a ",
        @"can register only in [A-Z]{4}\d+ [A-Z]\d\d, [A-Z]\d\d or [A-Z]\d\d\. ",
        @"can register only in \d of the [A-Z]{4}\d+ \w+\. Students in \d other .* go to them, ",
        @"full slate\. Students in \d [A-Z]{4}\d+ \w+ can register only in .* the first group will be left without",
        @"full slate\. The main cause is how .* and .* fit together\.",
        @"about \d+ in \d+ students .* The main cause is how .* fit together\.",
        @"have no seats to spare: \d+ seats for \d+ students\. .* only if every one .* the tutorial seats left",
        @"have only 1 seat to spare: .* only if nearly every one ",
        @"have only \d seats to spare: ",
        @"some of the seats left no longer fit",
        @"seats for the \d+ students of 2 watches\.",
        @"^Fewer seats: this watch has room for about \d in \d of the students it could hold if every section could be filled\.$",
        @"^Fewer seats: this watch can hold \d+ of the \d+ students it could hold if every section could be filled, still enough for its goal of \d+\.$",
        // the rows of a drag
        @"; room for about \d+% of the students it could hold \(was \d+%\)$",
        @"^Registration risk: about \d+ of \d+ students could be left without a full slate \(was 0\)$",
        @"^Registration risk: about \d+ of \d+ students could be left without a full slate \(was [1-9]\d*\)$",
        @"^No registration risk now \(was about \d+ of \d+ students\)$",
        @"^Registration risk: about \d+% of students could be left without a full slate \(was 0%\)$",
        @"^Registration risk: about \d+% of students could be left without a full slate \(was [1-9]\d*%\)$",
        @"^No registration risk now \(was about \d+% of students\)$",
        @"^Registration risk not checked: set a Registration Goal$",
    ];

    private readonly SettingsFileGuard _settingsGuard = new();
    private readonly ExtensionDataDbFixture _fx = new();

    /// <summary>Releases the database and the settings guard.</summary>
    public void Dispose()
    {
        _fx.Dispose();
        _settingsGuard.Dispose();
    }

    /// <summary>Every watch's page lists exactly the lines it was made to show (the yellow notes of a watch are not problems of this area).</summary>
    [Fact]
    public void EveryPage_ShowsItsLines()
    {
        var (state, store, notifier) = Load();
        var db = _fx.Db;
        var toggler = new AccessWatchToggler(new SchedulingEnvironmentRepository(db), state, notifier, () => true);
        var route = NewRoute(state);
        var picture = new AccessPicture(state);
        var semesters = new SemesterContext();
        var problems = new WatchProblemList(state, toggler, semesters, new LegalStartTimeRepository(db), route);
        var detail = new AccessWatchDetailViewModel(picture, state, toggler, semesters, new CampusRepository(db), store, problems);
        semesters.Reload(new AcademicYearRepository(db), new SemesterRepository(db), PracticeDatabase.YearId, new HashSet<string> { PracticeDatabase.SemesterId });
        store.Reload(new SectionRepository(db), [PracticeDatabase.SemesterId]);

        var wrong = new List<string>();
        foreach (var watch in PracticeWatches.All)
        {
            picture.OpenWatch(watch.Id);
            var shown = detail.Flags.Where(f => f.Problem is not null || f.Text == AccessText.RiskNeedsGoalText).Select(f => AccessText.Plain(f.Text)).ToList();
            if (!shown.SequenceEqual(watch.Shows)) wrong.Add($"{watch.Name} shows now:\n{string.Join("\n", shown)}");
        }
        Assert.True(wrong.Count == 0, string.Join("\n\n", wrong));
    }

    /// <summary>Every drag of the checklist gives its row, the only one of its watch, once every check has run.</summary>
    [Fact]
    public async Task EveryDrag_GivesItsRow()
    {
        var (state, _, _) = Load();
        var access = state.Current.Semesters[PracticeDatabase.SemesterId];
        var legal = new LegalStartTimeRepository(_fx.Db).GetAll(PracticeDatabase.YearId);
        var wrong = new List<string>();
        foreach (var watch in PracticeWatches.All)
            foreach (var drag in watch.Drags ?? [])
            {
                var names = drag.Section.Split(' ');
                string id = PracticeDatabase.SectionId(names[0], names[1]);
                var route = NewRoute(state);
                try
                {
                    route.Start(access, id, 0, legal, drag.Section);
                    await Until(() => route.IsChoosing || route.BarText == GuidanceText.DragHintNoMap, "the route");
                    if (route.IsChoosing) route.ConfirmChoicesCommand.Execute(null);
                    await Until(() => route.BarText == GuidanceText.DragHintNoMap, "the drag hint");
                    var (day, start) = PracticeDatabase.PlaceOf(drag.Place);
                    route.Hold(id, 0, moveAlone: true);
                    route.Hover(day, start, moveAlone: true);
                    await Until(() => route.PointerRows.Count > 0 && string.IsNullOrEmpty(route.PointerLine), "the last check");
                    var rows = route.PointerRows.Where(r => r.Name == watch.Name).Select(r => $"{r.Look}: {r.Reason}").ToList();
                    if (rows is not [var only] || only != $"{drag.Look}: {drag.Row}")
                        wrong.Add($"{watch.Name}, {drag.Section} to {drag.Place} gives now:\n{string.Join("\n", rows)}");
                }
                finally
                {
                    route.Stop();
                }
            }
        Assert.True(wrong.Count == 0, string.Join("\n\n", wrong));
    }

    /// <summary>The same drags with no route on give the same rows (Greg, 2026-12-28: a route does not decide what a drag shows).</summary>
    [Fact]
    public async Task EveryDrag_GivesTheSameRow_WithoutARoute()
    {
        var (state, _, _) = Load();
        var plain = new PlainDragViewModel(state, new InstructorRepository(_fx.Db), new RoomRepository(_fx.Db));
        var wrong = new List<string>();
        foreach (var watch in PracticeWatches.All)
            foreach (var drag in watch.Drags ?? [])
            {
                var names = drag.Section.Split(' ');
                string id = PracticeDatabase.SectionId(names[0], names[1]);
                plain.Hover(id, 0, MovedTo(state, id, drag.Place));
                await Until(() => plain.Rows.Count > 0 && plain.Line is null, "the last check");
                var rows = plain.Rows.Where(r => r.Name == watch.Name).Select(r => $"{r.Look}: {r.Reason}").ToList();
                if (rows is not [var only] || only != $"{drag.Look}: {drag.Row}")
                    wrong.Add($"{watch.Name}, {drag.Section} to {drag.Place} gives now:\n{string.Join("\n", rows)}");
                plain.End();
            }
        Assert.True(wrong.Count == 0, string.Join("\n\n", wrong));
    }

    /// <summary>
    /// A drop (or any end of the drag) while a check runs empties the box, and no late answer fills it again. Coming back finds
    /// the answer all the same.
    /// </summary>
    [Fact]
    public async Task EndingAPlainDrag_WhileItChecks_LeavesNothingBehind()
    {
        var (state, _, _) = Load();
        var plain = new PlainDragViewModel(state, new InstructorRepository(_fx.Db), new RoomRepository(_fx.Db));
        string id = PracticeDatabase.SectionId("CHEM102", "A01");
        var tuesday = MovedTo(state, id, 'b');

        plain.Hover(id, 0, tuesday);
        Assert.Equal(GuidanceText.WorkingThisOut, plain.Line);
        plain.End();
        await Task.Delay(1500);
        Assert.Empty(plain.Rows);
        Assert.Null(plain.Line);

        plain.Hover(id, 0, tuesday);
        await Until(() => plain.Rows.Count > 0 && plain.Line is null, "the last check");
        Assert.True(plain.IsBad);
        plain.Hover(id, 0, null);   // back over its own place: nothing to say
        Assert.Empty(plain.Rows);
        Assert.False(plain.IsBad);
    }

    /// <summary>The browser demo runs the quick check only: one row, complete at once.</summary>
    [Fact]
    public async Task TheBrowserDemo_ShowsTheQuickCheckOnly()
    {
        var (state, _, _) = Load();
        var plain = new PlainDragViewModel(state, new InstructorRepository(_fx.Db), new RoomRepository(_fx.Db), quickOnly: true);
        string id = PracticeDatabase.SectionId("CHEM102", "A01");

        plain.Hover(id, 0, MovedTo(state, id, 'b'));

        await Until(() => plain.Rows.Count > 0, "the quick check");
        var row = Assert.Single(plain.Rows);
        Assert.Equal("02 No risk", row.Name);
        Assert.Contains("full slate", row.Reason);
        Assert.Null(plain.Line);
    }

    /// <summary>
    /// The red rows shown while the engine gets ready are the ones the full check gives for the same losses, for every section
    /// and place of the database, so a red row never changes its words or goes away.
    /// </summary>
    [Fact]
    public void QuickLosses_AreTheFullChecksOwn()
    {
        var (state, _, _) = Load();
        var saved = state.Current.Semesters[PracticeDatabase.SemesterId];
        var names = GuidanceRouteViewModel.NamesOf(saved, new InstructorRepository(_fx.Db), new RoomRepository(_fx.Db));
        var watches = saved.Watches.Select(w => w.Watch).ToList();
        int losses = 0;
        foreach (var section in saved.Inputs.Sections)
        {
            var session = RouteSession.Start(saved.Inputs, watches, section.Id, 0, PlacementGrid.Weekdays([]));
            for (char place = 'a'; place <= 'j'; place++)
            {
                var (day, start) = PracticeDatabase.PlaceOf(place);
                if (session.SpotAt(section.Id, 0, true, day, start) is not { } spot) continue;
                var quick = GuidanceText.QuickLosses(PlaceNotes.WhatIf(saved, section.Id, spot.Schedule, default)!.Value.Changes, names);
                var harms = session.Judge(spot, stage: JudgeStage.Quick, swaps: false).Harms.Where(h => h.Kind is HarmKind.Stranded or HarmKind.NoFullSlate).ToList();
                Assert.Equal(harms.Select(h => names.Watch(h.WatchId!)).Order(), quick.Select(r => r.Name).Order());
                foreach (var row in quick)
                {
                    var harm = harms.First(h => names.Watch(h.WatchId!) == row.Name);
                    Assert.Equal(harm.Kind == HarmKind.NoFullSlate, row.Reason == "No full slate");
                    Assert.All(harm.SectionIds, sid => Assert.Contains(names.Section(sid), row.Reason));
                }
                losses += quick.Count;
            }
        }
        Assert.True(losses > 0, "no move loses anything, so nothing was tested");
    }

    /// <summary>A section's schedule with its only meeting at one of the practice places.</summary>
    private static List<SectionDaySchedule> MovedTo(AccessState state, string sectionId, char place)
    {
        var meeting = state.Current.Semesters[PracticeDatabase.SemesterId].Inputs.Sections.First(s => s.Id == sectionId).Schedule[0].Clone();
        (meeting.Day, meeting.StartMinutes) = PracticeDatabase.PlaceOf(place);
        return [meeting];
    }

    /// <summary>No wording of the area is without a watch.</summary>
    [Fact]
    public void EveryWording_HasAWatch()
    {
        var lines = PracticeWatches.All.SelectMany(w => w.Shows.Concat((w.Drags ?? []).Select(d => d.Row))).ToList();
        Assert.All(Wordings, wording => Assert.Contains(lines, line => Regex.IsMatch(line, wording)));
    }

    /// <summary>The tracked checklist is the one these watches write.</summary>
    [Fact]
    public void TheChecklist_IsUpToDate()
    {
        string path = Path.Combine(RepositoryRoot(), ChecklistPath);
        Assert.True(File.Exists(path) && File.ReadAllText(path).ReplaceLineEndings("\n") == PracticeDatabase.Checklist(),
            $"{ChecklistPath} is out of date: write the files again (see PracticeDatabase).");
    }

    /// <summary>Writes the database and the checklist when <c>TERMPOINT_PRACTICE_DB</c> names the file; passes when nothing is asked for.</summary>
    [Fact]
    public void WriteTheFiles()
    {
        if (Environment.GetEnvironmentVariable("TERMPOINT_PRACTICE_DB") is not { Length: > 0 } path) return;
        if (File.Exists(path))
        {
            Assert.True(IsPractice(path), $"{path} is not a practice database, so it is not replaced.");
            foreach (var f in new[] { path, path + "-wal", path + "-shm" }) File.Delete(f);
        }
        PracticeDatabase.Fill(_fx.Db);
        using (var cmd = _fx.Db.Connection.CreateCommand())
        {
            cmd.CommandText = "VACUUM INTO $path";   // one whole file, nothing left in a -wal
            cmd.AddParam("$path", path);
            cmd.ExecuteNonQuery();
        }
        File.WriteAllText(Path.Combine(RepositoryRoot(), ChecklistPath), PracticeDatabase.Checklist());
        output.WriteLine($"Written: {path} and {ChecklistPath}");
    }

    /// <summary>Whether a file is a database <see cref="WriteTheFiles"/> made: it holds the first practice watch.</summary>
    private static bool IsPractice(string path)
    {
        try
        {
            using var conn = new SqliteConnection($"Data Source={path};Mode=ReadOnly;Pooling=False");
            conn.Open();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "SELECT COUNT(*) FROM SchedulingEnvironmentValues WHERE id = $id";
            cmd.AddParam("$id", PracticeWatches.All[0].Id);
            return Convert.ToInt32(cmd.ExecuteScalar()) == 1;
        }
        catch (SqliteException)
        {
            return false;
        }
    }

    /// <summary>Fills the database and loads its semester.</summary>
    private (AccessState State, SectionStore Store, GridChangeNotifier Notifier) Load()
    {
        PracticeDatabase.Fill(_fx.Db);
        var store = new SectionStore();
        var notifier = new GridChangeNotifier();
        var state = AccessStateTestSupport.For(_fx.Db, store, notifier);
        store.Reload(new SectionRepository(_fx.Db), [PracticeDatabase.SemesterId]);
        return (state, store, notifier);
    }

    /// <summary>A route as the grid has it, the map off.</summary>
    private GuidanceRouteViewModel NewRoute(AccessState state) =>
        new(state, new InstructorRepository(_fx.Db), new RoomRepository(_fx.Db), showMap: false);

    /// <summary>Waits until a condition holds, failing after <see cref="Patience"/>.</summary>
    private static async Task Until(Func<bool> condition, string what)
    {
        var clock = Stopwatch.StartNew();
        while (!condition())
        {
            Assert.True(clock.Elapsed < Patience, $"Timed out waiting for {what}.");
            await Task.Delay(10);
        }
    }

    /// <summary>The repository's root, from this file's place in it.</summary>
    private static string RepositoryRoot([CallerFilePath] string thisFile = "") =>
        Path.GetFullPath(Path.Combine(Path.GetDirectoryName(thisFile)!, "..", ".."));
}
