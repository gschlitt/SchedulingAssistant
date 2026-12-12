using Microsoft.Data.Sqlite;
using TermPoint.Data;
using TermPoint.Data.Repositories;
using TermPoint.Data.Repositories.Demo;
using TermPoint.Models;
using TermPoint.Services.Access;
using Xunit;
using static TermPoint.Tests.AccessTestKit;

namespace TermPoint.Tests;

/// <summary>
/// The seat settings of the access engine: the stored overage percent (<see cref="IAccessSeatSettingsRepository"/>)
/// and the seat lookups on <see cref="AccessInputs"/> (<see cref="AccessInputs.CapOf"/>, <see cref="AccessInputs.SectionsOfPart"/>).
/// </summary>
public sealed class AccessSeatSettingsTests : IDisposable
{
    private readonly string _dir;

    /// <summary>Creates a private temp folder.</summary>
    public AccessSeatSettingsTests()
    {
        _dir = Path.Combine(Path.GetTempPath(), $"ass_{Guid.NewGuid():N}");
        Directory.CreateDirectory(_dir);
    }

    /// <summary>Releases handles and removes the temp folder.</summary>
    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        try { Directory.Delete(_dir, recursive: true); } catch { /* best effort */ }
    }

    // ── The stored overage ────────────────────────────────────────────────────

    /// <summary>No row reads as 0.</summary>
    [Fact]
    public void Overage_IsZeroByDefault()
    {
        using var db = new DatabaseContext(Path.Combine(_dir, "o1.db"));

        Assert.Equal(0, new AccessSeatSettingsRepository(db).GetOveragePercent());
    }

    /// <summary>Setting writes the row (a write: the dirty callback fires once), reads back, and persists.</summary>
    [Fact]
    public void Overage_IsWrittenThroughMarkDirty_AndPersists()
    {
        var path = Path.Combine(_dir, "o2.db");
        var dirty = 0;
        using (var db = new DatabaseContext(path, onFirstWrite: () => dirty++))
        {
            var repo = new AccessSeatSettingsRepository(db);
            repo.SetOveragePercent(10);
            repo.SetOveragePercent(15);
            Assert.Equal(15, repo.GetOveragePercent());
        }
        SqliteConnection.ClearAllPools();

        Assert.Equal(1, dirty);
        using var conn = new SqliteConnection($"Data Source={path};Pooling=False");
        conn.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT value FROM AppConfiguration WHERE key = 'AccessSeatOveragePercent'";
        Assert.Equal("15", cmd.ExecuteScalar());
        using var reopened = new DatabaseContext(path);
        Assert.Equal(15, new AccessSeatSettingsRepository(reopened).GetOveragePercent());
    }

    /// <summary>A blank, unparsable or negative stored row reads as 0.</summary>
    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("ten")]
    [InlineData("-5")]
    public void Overage_ABadStoredValue_ReadsAsZero(string stored)
    {
        using var db = new DatabaseContext(Path.Combine(_dir, "o3.db"));
        using (var cmd = db.Connection.CreateCommand())
        {
            cmd.CommandText = "INSERT INTO AppConfiguration (key, value) VALUES ('AccessSeatOveragePercent', $v)";
            cmd.AddParam("$v", stored);
            cmd.ExecuteNonQuery();
        }

        Assert.Equal(0, new AccessSeatSettingsRepository(db).GetOveragePercent());
    }

    /// <summary>Below 0 or above 100 is refused before anything is written, in both implementations.</summary>
    [Fact]
    public void Overage_OutOfRange_IsRefused()
    {
        using var db = new DatabaseContext(Path.Combine(_dir, "o4.db"));
        var sqlite = new AccessSeatSettingsRepository(db);
        var demo = new DemoAccessSeatSettingsRepository();

        foreach (IAccessSeatSettingsRepository repo in new IAccessSeatSettingsRepository[] { sqlite, demo })
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => repo.SetOveragePercent(-1));
            Assert.Throws<ArgumentOutOfRangeException>(() => repo.SetOveragePercent(101));
            Assert.Equal(0, repo.GetOveragePercent());
            repo.SetOveragePercent(100);
            Assert.Equal(100, repo.GetOveragePercent());
            repo.SetOveragePercent(0);
            Assert.Equal(0, repo.GetOveragePercent());
        }
    }

    /// <summary>A read-only session cannot set the percent: the usual plain refusal, nothing written.</summary>
    [Fact]
    public void Overage_IsRefusedInAReadOnlySession()
    {
        using var db = new DatabaseContext(Path.Combine(_dir, "o5.db"), readOnly: true);
        var repo = new AccessSeatSettingsRepository(db);

        Assert.Throws<WriteAccessLostException>(() => repo.SetOveragePercent(10));
        Assert.Equal(0, repo.GetOveragePercent());
    }

    // ── CapOf and SectionsOfPart ──────────────────────────────────────────────

    /// <summary>A cap comes from the section, else its course, else the default capacity, else nothing.</summary>
    [Fact]
    public void CapOf_FallsBackFromSectionToCourseToDefault_ThenNull()
    {
        var own = Sec("C1", "A", Lecture); own.Capacity = 25;
        var viaCourse = Sec("C1", "B", Lecture);
        var viaDefault = Sec("C2", "A", Lecture);
        var courses = new[] { new Course { Id = "C1", CalendarCode = "C1", Capacity = 40 }, Crs("C2", Lecture) };

        var withDefault = new AccessInputs([own, viaCourse, viaDefault], courses.ToDictionary(c => c.Id), Types(), true,
            new Dictionary<string, IReadOnlySet<string>>(), seatRules: new SeatRules(0, 60));
        var noDefault = Inputs([own, viaCourse, viaDefault], courses);

        Assert.Equal(25, withDefault.CapOf(own));
        Assert.Equal(40, withDefault.CapOf(viaCourse));
        Assert.Equal(60, withDefault.CapOf(viaDefault));
        Assert.Equal(25, noDefault.CapOf(own));
        Assert.Equal(40, noDefault.CapOf(viaCourse));
        Assert.Null(noDefault.CapOf(viaDefault));
        Assert.Same(SeatRules.None, noDefault.SeatRules);
    }

    /// <summary>The seat rules survive a new proposal.</summary>
    [Fact]
    public void SeatRules_AreKeptByWith()
    {
        var s = Sec("C2", "A", Lecture);
        var inputs = new AccessInputs([s], new Dictionary<string, Course> { ["C2"] = Crs("C2", Lecture) }, Types(), true,
            new Dictionary<string, IReadOnlySet<string>>(), seatRules: new SeatRules(10, 30));

        var other = inputs.With(Proposal.Empty);

        Assert.Equal(new SeatRules(10, 30), other.SeatRules);
        Assert.Equal(30, other.CapOf(s));
    }

    /// <summary>A multi-component course's part is the sections of that type; a single-component course's part is every section.</summary>
    [Fact]
    public void SectionsOfPart_FollowsTheComponentGrouping()
    {
        var inputs = Inputs(
        [
            Sec("M", "L2", Lab), Sec("M", "A", Lecture), Sec("M", "L1", Lab), Sec("M", "O", Online),
            Sec("S", "B", Lecture), Sec("S", "A", Online),
        ], [Crs("M", Lecture, Lab), Crs("S", Lecture)]);

        Assert.Equal(["M L1", "M L2"], Ids(inputs.SectionsOfPart("M", Lab)));
        Assert.Equal(["M A"], Ids(inputs.SectionsOfPart("M", Lecture)));
        Assert.Equal(["S A", "S B"], Ids(inputs.SectionsOfPart("S", null)));
        Assert.Empty(inputs.SectionsOfPart("nope", null));
    }
}
