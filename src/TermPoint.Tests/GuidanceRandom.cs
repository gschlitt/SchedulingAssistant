using TermPoint.Models;
using TermPoint.Services.Access;
using TermPoint.Services.Access.Guidance;
using static TermPoint.Tests.AccessTestKit;
using static TermPoint.Tests.GuidanceKit;

namespace TermPoint.Tests;

/// <summary>One press to try on a random route: a section's meeting, moved alone or with the meetings sharing its start.</summary>
/// <param name="Section">The pressed section.</param>
/// <param name="Meeting">The pressed meeting's index.</param>
/// <param name="Alone">Whether the meeting moves alone.</param>
internal sealed record GuidancePress(Section Section, int Meeting, bool Alone);

/// <summary>One route of a random timetable, with its current problem and the presses to try on it.</summary>
/// <param name="Seed">The seed the timetable came from (printed by a failing test).</param>
/// <param name="Route">The route's start.</param>
/// <param name="Now">The timetable now (the route's start).</param>
/// <param name="Current">The problem being solved.</param>
/// <param name="Watches">Every watch on.</param>
/// <param name="Presses">The presses to try.</param>
internal sealed record GuidanceRandomRoute(int Seed, RouteStart Route, AccessInputs Now, RouteProblem Current,
    IReadOnlyList<AccessWatch> Watches, IReadOnlyList<GuidancePress> Presses);

/// <summary>
/// Seeded random timetables for the guidance engine's layer 2 and 3 tests (charter, "How we'll know it's right"),
/// shaped beyond what the UBC data has: a part of 6 to 9 sections (every fourth seed), odd and even weeks, sections with
/// no time, a second campus and a multi-campus watch, permitted overlaps (every third seed), instructors and rooms shared
/// between courses, three watches that overlap, and single-section parts. Kept small enough for brute force: 3 or 4
/// courses, 1 to 3 sections per part. The same seed always gives the same timetable, watches and routes.
/// </summary>
internal static class GuidanceRandom
{
    /// <summary>
    /// A seeded random timetable: 3 or 4 courses, each a single Lecture, Lecture + Lab, or (one in six) Lecture + Lab +
    /// Discussion; 1 to 3 sections per part, or 6 to 9 in the last part of the first course on every fourth seed; one
    /// meeting, two sharing a start, or two at different starts, 1, 1.5 or 2 hours between 9:00 and 13:00 on any weekday;
    /// one section in five on odd or even weeks; one in ten with no time; one in eight on campus B; instructors from a
    /// pool of three and rooms from a pool of two; on every third seed, two permitted overlaps between sections of
    /// different courses. Courses carry W1, W2, W3 in overlapping combinations (the first course always W1).
    /// </summary>
    /// <param name="seed">The seed.</param>
    /// <param name="seats">
    /// Whether sections get tiny caps (1 to 3, one in six none) and the timetable an overage of 0 or 50%, small enough
    /// for a brute-force seating in whole students.
    /// </param>
    /// <returns>The timetable.</returns>
    public static AccessInputs Timetable(int seed, bool seats = false)
    {
        var rng = new Random(seed);
        var capacityRng = new Random(seed * 13 + 5);
        bool bigPart = seed % 4 == 0;
        bool permits = seed % 3 == 0;
        var sections = new List<Section>();
        var courses = new List<Course>();
        int courseCount = rng.Next(3, 5);
        for (int c = 0; c < courseCount; c++)
        {
            string code = $"C{c} 101";
            int shape = rng.Next(6);
            string[] types = shape < 3 ? [Lecture] : shape < 5 ? [Lecture, Lab] : [Lecture, Lab, Discussion];
            courses.Add(Crs(code, types));
            string tags = c == 0 ? "W1" : new[] { "W1", "W2", "W1,W2", "W1", "W2,W3", "W3", "" }[rng.Next(7)];
            foreach (var type in types)
            {
                int count = bigPart && c == 0 && type == types[^1] ? rng.Next(6, 10) : rng.Next(1, 4);
                for (int k = 1; k <= count; k++)
                {
                    var meetings = RandomMeetings(rng);
                    foreach (var m in meetings) if (rng.Next(3) == 0) m.RoomId = "R" + rng.Next(2);
                    string letter = type == Lecture ? "L" : type == Lab ? "B" : "D";
                    var section = Sec(code, letter + k, type, meetings, rng.Next(8) == 0 ? "B" : "A",
                        tags.Split(',', StringSplitOptions.RemoveEmptyEntries));
                    if (rng.Next(5) < 2) Teach(section, "I" + rng.Next(3));
                    if (seats) section.Capacity = capacityRng.Next(6) == 0 ? null : capacityRng.Next(1, 4);
                    sections.Add(section);
                }
            }
        }
        if (permits)
        {
            var timed = sections.Where(s => s.Schedule.Count > 0).ToList();
            for (int p = 0; p < 2 && timed.Count > 1; p++)
            {
                var a = timed[rng.Next(timed.Count)];
                var b = timed[rng.Next(timed.Count)];
                if (a.CourseId != b.CourseId) Permit(a, b);
            }
        }
        if (!seats) return Inputs(sections, courses);
        return new AccessInputs(sections, courses.ToDictionary(c => c.Id), Types(), true,
            new Dictionary<string, IReadOnlySet<string>>(), seatRules: new SeatRules(new[] { 0, 0, 50 }[seed % 3]));
    }

    /// <summary>
    /// A section's random meetings: none one time in ten; otherwise one meeting, two sharing a start two days apart, or
    /// a second one-hour meeting at a different start on another day. All on the same weeks: every week, or (one in
    /// five) odd or even weeks.
    /// </summary>
    /// <param name="rng">The timetable's random source.</param>
    /// <returns>The meetings.</returns>
    private static List<SectionDaySchedule> RandomMeetings(Random rng)
    {
        var meetings = new List<SectionDaySchedule>();
        if (rng.Next(10) == 0) return meetings;
        double hours = new[] { 1.0, 1.5, 2.0 }[rng.Next(3)];
        double start = 9 + rng.Next(0, 9) * 0.5;
        int pattern = rng.Next(4);
        int day = rng.Next(5);
        string? weeks = rng.Next(5) == 0 ? (rng.Next(2) == 0 ? "odd" : "even") : null;
        meetings.AddRange(At(day, start, start + hours, weeks));
        if (pattern == 1) meetings.AddRange(At((day + 2) % 5, start, start + hours, weeks));
        if (pattern == 2)
        {
            double second = 9 + rng.Next(0, 9) * 0.5;
            if (second != start) meetings.AddRange(At((day + 1 + rng.Next(4)) % 5, second, second + 1, weeks));
        }
        return meetings;
    }

    /// <summary>
    /// The three watches of a seed: W1, W2 (multi-campus on every fifth seed) and W3. With <paramref name="seats"/>,
    /// three in four get a size of 1 to 4 students and one in two has "Students choose their own sections" ticked.
    /// </summary>
    /// <param name="seed">The seed.</param>
    /// <param name="seats">Whether the watches get sizes and ticked boxes.</param>
    /// <returns>The watches, in tag order.</returns>
    public static AccessWatch[] Watches(int seed, bool seats = false)
    {
        var rng = new Random(seed * 17 + 3);
        AccessWatch Make(string tag, bool multiCampus) => seats
            ? new AccessWatch(tag, multiCampus, rng.Next(2) == 0, rng.Next(4) > 0 ? rng.Next(1, 5) : null)
            : new AccessWatch(tag, multiCampus);
        return [Make("W1", false), Make("W2", seed % 5 == 0), Make("W3", false)];
    }

    /// <summary>
    /// The routes of a seed's timetable: one declared on a random section with a time, and one from a random watch
    /// problem with options when there is one (with seats, problems as the app lists them: a seat shortage replaces
    /// Bottleneck for a counted watch), then a declared route on a section some problem names, with every problem of
    /// its section ticked to fix too (<see cref="RouteStart.WithAlsoFix"/>), and, when it has two or more, the same route
    /// with only a random part of them ticked. Each has presses on the problem's section and up to three options, and on a
    /// random other section with a time, each on a random meeting, moved alone one time in three.
    /// </summary>
    /// <param name="seed">The seed.</param>
    /// <param name="seats">Whether the timetable and watches have seats (see <see cref="Timetable"/>).</param>
    /// <returns>The routes; empty when the timetable has no section with a time.</returns>
    public static List<GuidanceRandomRoute> Routes(int seed, bool seats = false)
    {
        var inputs = Timetable(seed, seats);
        var watches = Watches(seed, seats);
        var rng = new Random(seed * 31 + 7);
        var routes = new List<GuidanceRandomRoute>();
        var timed = inputs.Sections.Where(s => s.Schedule.Count > 0).ToList();
        if (timed.Count == 0) return routes;

        void Add(RouteStart route, IEnumerable<string> pressIds)
        {
            var current = RouteAnalysis.Of(route, inputs).Current;
            if (current is null) return;
            var presses = new List<GuidancePress>();
            foreach (var id in pressIds.Append(timed[rng.Next(timed.Count)].Id).Distinct())
            {
                var section = inputs.Sections.FirstOrDefault(s => s.Id == id);
                if (section is null || section.Schedule.Count == 0) continue;
                presses.Add(new GuidancePress(section, rng.Next(section.Schedule.Count), rng.Next(3) == 0));
            }
            routes.Add(new GuidanceRandomRoute(seed, route, inputs, current, watches, presses));
        }

        var declared = timed[rng.Next(timed.Count)];
        Add(Declare(inputs, watches, declared.Id, rng.Next(declared.Schedule.Count)), [declared.Id]);
        var seatState = seats ? SeatState.Of(inputs, watches) : null;
        var problems = watches
            .SelectMany(w => seatState is null ? WatchProblems.Of(inputs, w) : WatchProblems.Of(inputs, w, seatState, watches))
            .Where(p => p.Options.Count > 0).ToList();
        if (problems.Count > 0)
        {
            var problem = problems[rng.Next(problems.Count)];
            Add(FromProblem(inputs, watches, problem), problem.Options.Take(3));
        }

        // A declared route on a section with problems, every one of them ticked to fix too ("Also fix"). Its own random
        // source, so the routes above stay as they were.
        var extra = new Random(seed * 53 + 11);
        var named = problems.SelectMany(p => p.SectionIds).Distinct()
            .Select(id => timed.FirstOrDefault(s => s.Id == id)).OfType<TermPoint.Models.Section>().ToList();
        if (named.Count > 0)
        {
            var section = named[extra.Next(named.Count)];
            var plain = Declare(inputs, watches, section.Id, extra.Next(section.Schedule.Count));
            if (plain.SectionProblems.Count > 0) Add(plain.WithAlsoFix(plain.SectionProblems), [section.Id]);

            // The same route with only some ticked (a non-empty part, never all), when there are two or more to choose
            // from: an unticked problem must never hold a spot back. Drawn last, so the routes above stay as they were.
            int count = plain.SectionProblems.Count;
            if (count >= 2)
            {
                int mask = extra.Next(1, (1 << Math.Min(count, 20)) - 1);
                var some = plain.SectionProblems.Where((_, i) => i < 20 && (mask & (1 << i)) != 0).ToList();
                Add(plain.WithAlsoFix(some), [section.Id]);
            }
        }
        return routes;
    }
}
