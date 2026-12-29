using System.Text;
using TermPoint.Data;
using TermPoint.Data.Repositories;
using TermPoint.Models;
using TermPoint.ViewModels.Management;

namespace TermPoint.Tests;

/// <summary>A course part of a practice watch: its sections, one meeting each.</summary>
/// <param name="Course">The course's calendar code.</param>
/// <param name="Type">The section type; null when the course has no components.</param>
/// <param name="Sections">
/// The sections in order, each a place and its seats: "a30 b50" is one of 30 seats at place a and one of 50 at place b
/// (<see cref="PracticeDatabase.PlaceOf"/>). No number means no capacity.
/// </param>
internal sealed record PracticePart(string Course, string? Type, string Sections)
{
    /// <summary>The sections with their codes: A01, A02 for lectures and untyped sections, B01 for labs, T01 for tutorials.</summary>
    /// <returns>Each section's code, place and seats.</returns>
    public IEnumerable<(string Code, char Place, int? Seats)> Read() =>
        Sections.Split(' ').Select((text, i) =>
            ($"{(Type is null ? 'A' : PracticeDatabase.Types[Type])}{i + 1:00}", text[0], text.Length > 1 ? int.Parse(text[1..]) : (int?)null));
}

/// <summary>A drag to try on a practice watch; begun with "I need to move this" or not, it gives the same row.</summary>
/// <param name="Section">The section dragged, "CHEM102 B01".</param>
/// <param name="Place">The place to rest on.</param>
/// <param name="Look">The dot beside the watch's row.</param>
/// <param name="Row">The row's words once every check has run.</param>
internal sealed record PracticeDrag(string Section, char Place, string Look, string Row);

/// <summary>One situation: a small watch made to show it.</summary>
/// <param name="Name">The watch's name, its number first.</param>
/// <param name="Goal">Its Registration Goal; null for none.</param>
/// <param name="Parts">Its course parts.</param>
/// <param name="Shows">Every line of its page's problem list, word for word; empty for none.</param>
/// <param name="StudentsChoose">Whether "Students choose their own sections" is ticked.</param>
/// <param name="Drags">The drags to try.</param>
/// <param name="Note">What to look at, for the checklist; null for nothing.</param>
internal sealed record PracticeWatch(string Name, int? Goal, PracticePart[] Parts, string[] Shows, bool StudentsChoose = true,
    PracticeDrag[]? Drags = null, string? Note = null)
{
    /// <summary>The watch's id; fixed, because the simulated students' draws come from the ids.</summary>
    public string Id => "practice-" + Name[..Name.IndexOf(' ')];
}

/// <summary>
/// The practice database (Greg, 2026-12-28): one small watch for every different sentence about registration risk, so each can be
/// seen in the running app, and the checklist that goes with it. Both come from <see cref="PracticeWatches.All"/>, and
/// <see cref="PracticeDatabaseTests"/> checks that every watch still shows its sentence.
///
/// <para><b>To make the file</b> (it is not in git; the folder must exist; a practice database already there is replaced, so close it in the app first):</para>
/// <code>
/// $env:TERMPOINT_PRACTICE_DB = "C:\ProgramData\TermPoint\DEMO\Practice-TT.db"
/// dotnet test src/TermPoint.Tests/TermPoint.Tests.csproj --filter "FullyQualifiedName~PracticeDatabaseTests.WriteTheFiles"
/// </code>
///
/// <para><b>Fixed ids.</b> The simulated registrations are drawn from the ids, so with these ids every figure is the same each time.
/// Renaming a watch's number, a course or a section changes them.</para>
/// </summary>
internal static class PracticeDatabase
{
    /// <summary>The section types with the letter their section codes start with.</summary>
    internal static readonly IReadOnlyDictionary<string, char> Types = new Dictionary<string, char> { ["Lecture"] = 'A', ["Lab"] = 'B', ["Tutorial"] = 'T' };

    /// <summary>A row's look as the checklist names its dot.</summary>
    private static readonly IReadOnlyDictionary<string, string> Dots = new Dictionary<string, string>
    {
        ["Worse"] = "red dot", ["Improved"] = "green dot", ["Same"] = "yellow dot", ["Unknown"] = "grey dot",
    };

    /// <summary>The semester's id.</summary>
    internal const string SemesterId = "practice-fall";

    /// <summary>The academic year's id.</summary>
    internal const string YearId = "practice-year";

    /// <summary>Minutes of every meeting: an hour and a half, which the default legal start times allow.</summary>
    private const int Minutes = 90;

    /// <summary>The places' start times: a to e at the first, Monday to Friday, f to j at the next, and so on. Two places never overlap.</summary>
    private static readonly int[] Starts = [8 * 60 + 30, 10 * 60, 11 * 60 + 30, 13 * 60];

    /// <summary>The day (1 = Monday) and start of a place, a letter.</summary>
    /// <param name="place">The place, from 'a'.</param>
    /// <returns>The day and the start in minutes.</returns>
    public static (int Day, int Start) PlaceOf(char place) => ((place - 'a') % 5 + 1, Starts[(place - 'a') / 5]);

    /// <summary>A section's id.</summary>
    /// <param name="course">Its course's code.</param>
    /// <param name="code">Its own code.</param>
    /// <returns>The id.</returns>
    public static string SectionId(string course, string code) => $"practice-{course}-{code}";

    /// <summary>Fills an empty database with every practice watch.</summary>
    /// <param name="db">The database, just created.</param>
    public static void Fill(IDatabaseContext db)
    {
        var units = new AcademicUnitRepository(db);
        if (units.GetAll().FirstOrDefault() is { } unit)
        {
            unit.Name = "Practice: registration risk";
            units.Update(unit);
        }
        new AcademicYearRepository(db).Insert(new AcademicYear { Id = YearId, Name = "2026-2027" });
        SeedData.SeedDefaultLegalStartTimes(db.Connection, YearId);
        new SemesterRepository(db).Insert(new Semester { Id = SemesterId, AcademicYearId = YearId, Name = "Fall", Color = AppDefaults.Semesters[0].HexColor });

        var env = new SchedulingEnvironmentRepository(db);
        int order = 0;
        foreach (var type in Types.Keys)
            env.Insert(SchedulingEnvironmentTypes.SectionType, new SchedulingEnvironmentValue { Id = TypeId(type), Name = type, SortOrder = order++, IsComponent = true });
        new AccessChecksSetupRepository(db).MarkSetUp();

        order = 0;
        foreach (var watch in PracticeWatches.All)
            env.Insert(SchedulingEnvironmentTypes.Tag, new SchedulingEnvironmentValue
            {
                Id = watch.Id, Name = watch.Name, SortOrder = order++, IsAccessWatch = true,
                WatchStudentsChoose = watch.StudentsChoose, WatchStudents = watch.Goal,
            });

        var parts = PracticeWatches.All.SelectMany(w => w.Parts).Distinct().ToList();
        var subjects = new SubjectRepository(db);
        foreach (var name in parts.Select(p => p.Course[..4]).Distinct())
            subjects.Insert(new Subject { Id = "practice-" + name, Name = name, CalendarAbbreviation = name });
        var courses = new CourseRepository(db);
        foreach (var course in parts.GroupBy(p => p.Course))
            courses.Insert(new Course
            {
                Id = "practice-" + course.Key, SubjectId = "practice-" + course.Key[..4], CalendarCode = course.Key, Title = "Practice " + course.Key,
                ComponentTypeIds = course.Where(p => p.Type is not null).Select(p => TypeId(p.Type!)).ToList(),
            });

        var sections = new SectionRepository(db);
        foreach (var part in parts)
            foreach (var (code, place, seats) in part.Read())
            {
                var (day, start) = PlaceOf(place);
                sections.Insert(new Section
                {
                    Id = SectionId(part.Course, code), SemesterId = SemesterId, CourseId = "practice-" + part.Course, SectionCode = code,
                    SectionTypeId = part.Type is null ? null : TypeId(part.Type), Capacity = seats,
                    TagIds = PracticeWatches.All.Where(w => w.Parts.Contains(part)).Select(w => w.Id).ToList(),
                    Schedule = [new SectionDaySchedule { Day = day, StartMinutes = start, DurationMinutes = Minutes }],
                });
            }
    }

    /// <summary>The checklist to walk through beside the app, in Markdown.</summary>
    /// <returns>The text, its lines ended with a line feed.</returns>
    public static string Checklist()
    {
        var text = new StringBuilder();
        void Line(string s = "") => text.Append(s).Append('\n');
        Line("# Practice database: registration risk");
        Line();
        Line("Written by `PracticeDatabaseTests.WriteTheFiles` from `PracticeWatches`, like the database: change those, not this file.");
        Line();
        Line("**Before you start:** Configuration, Scheduling must have no \"Default section capacity\" (it would give the \"No capacities\" watches one), and the");
        Line("Access tab's over-capacity box must be 0. Drags save: undo each one, or the next line may read differently.");
        Line();
        Line("**Drags:** drag the section, hold it over the place and wait until the small line under the rows is gone. Starting with \"I need to move this\" gives the same line.");
        foreach (var watch in PracticeWatches.All)
        {
            Line();
            Line($"## {watch.Name}");
            Line();
            Line($"Registration Goal {(watch.Goal is { } goal ? goal.ToString(System.Globalization.CultureInfo.InvariantCulture) : "empty")}, "
                + $"\"Students choose their own sections\" {(watch.StudentsChoose ? "ticked" : "unticked")}.{(watch.Note is null ? "" : " " + watch.Note)}");
            Line();
            if (watch.Shows.Length == 0) Line("- [ ] Page: no problem listed.");
            foreach (var line in watch.Shows) Line($"- [ ] Page: \"{line}\"");
            foreach (var drag in watch.Drags ?? [])
                Line($"- [ ] Drag {drag.Section} to {PlaceText(drag.Place)}: {Dots[drag.Look]}, \"{drag.Row}\"");
        }
        return text.ToString();
    }

    /// <summary>A place in words: "Tuesday 08:30".</summary>
    private static string PlaceText(char place)
    {
        var (day, start) = PlaceOf(place);
        return $"{(DayOfWeek)day} {start / 60:00}:{start % 60:00}";
    }

    /// <summary>A section type's id.</summary>
    private static string TypeId(string type) => "practice-type-" + type;
}
