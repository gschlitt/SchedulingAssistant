using TermPoint.Data;
using TermPoint.Data.Repositories;
using TermPoint.Models;
using TermPoint.Services;
using TermPoint.Services.Access;
using TermPoint.Services.Access.Guidance;
using TermPoint.ViewModels.Access;
using TermPoint.ViewModels.Management;
using Xunit;
using static TermPoint.Tests.AccessTestKit;

namespace TermPoint.Tests;

/// <summary>
/// The room a watch has when no section's capacity is known (<see cref="EvenRoom"/>; Greg, 2026-12-29: stranding 3 of 4
/// sister sections must show as less room), and its words on the page and in the drag box.
/// </summary>
public sealed class GuidanceEvenRoomTests : IDisposable
{
    private const string Ubc = @"C:\ProgramData\TermPoint\DEMO\FAS-TT.db";

    private readonly SettingsFileGuard _settingsGuard = new();

    /// <summary>Releases the settings guard.</summary>
    public void Dispose() => _settingsGuard.Dispose();

    /// <summary>X has one lecture (Mon 9:00); Y has four sections, the first <paramref name="stranded"/> of them at the lecture's time.</summary>
    private static AccessInputs FourSisters(int stranded, int? oneCapacity = null, int overage = 0)
    {
        var sections = new List<Section> { Sec("X", "1", Lecture, At(0, 9, 10), null, ["A"]) };
        for (int i = 0; i < 4; i++) sections.Add(Sec("Y", $"{i + 1}", Lecture, i < stranded ? At(0, 9, 10) : At(1, 9, 10), null, ["A"]));
        sections[^1].Capacity = oneCapacity;
        return new(sections, new[] { Crs("X", Lecture), Crs("Y", Lecture) }.ToDictionary(c => c.Id), Types(), true,
            new Dictionary<string, IReadOnlySet<string>>(), seatRules: new SeatRules(overage));
    }

    /// <summary>Each stranded sister takes its even share of the room; the overage setting changes nothing.</summary>
    [Theory]
    [InlineData(0, 100)]
    [InlineData(1, 75)]
    [InlineData(2, 50)]
    [InlineData(3, 25)]
    public void EachStrandedSister_TakesItsShareOfTheRoom(int stranded, int percent)
    {
        var watch = new AccessWatch("A", false);
        Assert.Equal(percent, EvenRoom.Percent(EvenRoom.Of(FourSisters(stranded), watch)!.Value));
        Assert.Equal(percent, EvenRoom.Percent(EvenRoom.Of(FourSisters(stranded, overage: 10), watch)!.Value));
    }

    /// <summary>No estimate without a full slate, or once any section has a capacity.</summary>
    [Fact]
    public void NoEstimate_WithoutAFullSlate_OrWithACapacity()
    {
        var watch = new AccessWatch("A", false);
        Assert.Null(EvenRoom.Of(FourSisters(4), watch));
        Assert.Null(EvenRoom.Of(FourSisters(2, oneCapacity: 20), watch));
    }

    /// <summary>
    /// Room is lost with nothing stranded: lecture 1 fits only lab 1 (of three), lecture 2 fits every lab. Lecture 1's half of
    /// the students share a third of the labs' seats, so 5 in 6 can have a full slate.
    /// </summary>
    [Fact]
    public void ABottleneck_AlsoTakesRoom()
    {
        var inputs = new AccessInputs(
        [
            Sec("X", "1", Lecture, At(0, 9, 10), null, ["A"]), Sec("X", "2", Lecture, At(1, 9, 10), null, ["A"]),
            Sec("Y", "1", Lecture, At(2, 9, 10), null, ["A"]), Sec("Y", "2", Lecture, At(0, 9, 10), null, ["A"]), Sec("Y", "3", Lecture, At(0, 9, 10), null, ["A"]),
        ], new[] { Crs("X", Lecture), Crs("Y", Lecture) }.ToDictionary(c => c.Id), Types(), true, new Dictionary<string, IReadOnlySet<string>>());

        Assert.Equal(83, EvenRoom.Percent(EvenRoom.Of(inputs, new AccessWatch("A", false))!.Value));
    }

    /// <summary>The page's fraction: the simplest one near the share, never none or all.</summary>
    [Theory]
    [InlineData(0.25, "1 in 4")]
    [InlineData(0.5, "1 in 2")]
    [InlineData(0.6667, "2 in 3")]
    [InlineData(0.75, "3 in 4")]
    [InlineData(0.9, "9 in 10")]
    [InlineData(0.8333, "5 in 6")]
    [InlineData(0.98, "49 in 50")]
    [InlineData(0.02, "1 in 50")]
    public void TheShareReadsAsASimpleFraction(double share, string words) => Assert.Equal(words, AccessText.NIn(share));

    /// <summary>The drag box's words, red for less room and green for more; nothing when it reads the same or isn't known.</summary>
    [Fact]
    public void TheDragBox_SaysTheRoomBeforeAndAfter()
    {
        Assert.Equal(new StudentsFigure("room for about 25% of the students it could hold (was 50%)",
            PlaceLook.Worse, IsFewer: true), AccessText.RoomText(0.5, 0.25));
        Assert.Equal(PlaceLook.Improved, AccessText.RoomText(0.75, 1)?.Look);
        Assert.Null(AccessText.RoomText(0.5, 0.501));
        Assert.Null(AccessText.RoomText(null, 0.5));
    }

    /// <summary>Greg's own case: ENVE-Y2 in the UBC demo, its CHBE241 discussions moved one by one onto ENVE200 101 (Thursday 11:00).</summary>
    [FactRequiresDbFile(Ubc)]
    public void EnveY2_LosesAQuarterOfItsRoomWithEachDiscussion()
    {
        var copy = Path.Combine(Path.GetTempPath(), $"even-room-{Guid.NewGuid():N}.db");
        File.Copy(Ubc, copy);
        try
        {
            using var db = new DatabaseContext(copy);
            var sections = new SectionRepository(db);
            var store = new SectionStore();
            var state = AccessStateTestSupport.For(db, store, new GridChangeNotifier());
            var semester = new SemesterRepository(db).GetAll().First(s => sections.GetAll(s.Id).Count > 0);
            var course = new CourseRepository(db).GetAll().Single(c => c.CalendarCode == "CHBE241").Id;
            store.Reload(sections, [semester.Id]);
            SemesterAccess Access() => state.Current.Semesters[semester.Id];
            var watch = Access().Watches.Single(w => w.Tag.Name == "ENVE-Y2").Tag.Id;

            foreach (var (code, was, now) in new[] { ("T1A", 100, 75), ("T1B", 75, 50), ("T1C", 50, 25) })
            {
                var section = sections.GetAll(semester.Id).Single(s => s.CourseId == course && s.SectionCode == code);
                (section.Schedule[0].Day, section.Schedule[0].StartMinutes) = (4, 11 * 60);
                var notes = PlaceNotes.Of(Access(), section.Id, section.Schedule, new Dictionary<string, WatchHosted?>(), default);
                Assert.Equal($"room for about {now}% of the students it could hold (was {was}%)", notes[watch].Students?.Text);
                Assert.Single(notes, n => n.Value.Students is not null);   // the two other watches keep all four discussions
                sections.Update(section);
                store.Reload(sections, [semester.Id]);
            }
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            foreach (var f in new[] { copy, copy + "-wal", copy + "-shm" }) File.Delete(f);
        }
    }
}
