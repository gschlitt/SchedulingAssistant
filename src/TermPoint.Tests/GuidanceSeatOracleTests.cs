using TermPoint.Models;
using TermPoint.Services.Access;
using TermPoint.Services.Access.Guidance;
using Xunit;
using static TermPoint.Tests.AccessTestKit;

namespace TermPoint.Tests;

/// <summary>
/// Checks the seat check against a brute-force search over whole students on seeded random tiny timetables: every way to
/// give each student a full slate and each outside student a section is tried, and the fewest extra seats found must
/// equal the rounded-up solver answer. The oracle shares no code with the engine: it lists slates itself (pairwise time
/// conflicts), works out outside students from the written rule, and searches by depth-first branch and bound.
/// </summary>
public sealed class GuidanceSeatOracleTests
{
    /// <summary>One random timetable: its sections, courses, watches and overage.</summary>
    private sealed record Case(List<Section> Sections, Course[] Courses, AccessWatch[] Watches, int Overage);

    /// <summary>Builds the random timetable for a seed; <c>null</c> when it came out too large for the brute force (the caller skips it).</summary>
    private static Case? Make(int seed)
    {
        var rng = new Random(seed);
        int nCourses = rng.Next(2, 4);
        var sections = new List<Section>();
        for (int c = 0; c < nCourses; c++)
            for (int k = 0, n = rng.Next(1, 4); k < n; k++)
            {
                var s = Sec("C" + c, "S" + k, Lecture, At(rng.Next(0, 3), 9, 10), null, []);
                s.Capacity = rng.Next(0, 10) == 0 ? null : rng.Next(1, 5);
                sections.Add(s);
            }
        int nWatches = rng.Next(1, 3);
        var watches = new List<AccessWatch>();
        for (int w = 0; w < nWatches; w++)
        {
            string tag = "W" + (w + 1);
            var courses = Enumerable.Range(0, nCourses).Where(_ => rng.Next(0, 2) == 0).ToList();
            if (courses.Count == 0) courses.Add(rng.Next(0, nCourses));
            foreach (int c in courses)
            {
                var mine = sections.Where(s => s.CourseId == "C" + c).ToList();
                var chosen = mine.Where(_ => rng.Next(0, 2) == 0).ToList();
                if (chosen.Count == 0) chosen.Add(mine[rng.Next(mine.Count)]);
                foreach (var s in chosen) s.TagIds.Add(tag);
            }
            watches.Add(new AccessWatch(tag, false, true, rng.Next(1, 5)));
        }
        int overage = new[] { 0, 0, 50 }[rng.Next(0, 3)];
        var courseList = Enumerable.Range(0, nCourses).Select(c => Crs("C" + c, Lecture)).ToArray();
        return new Case(sections, courseList, watches.ToArray(), overage);
    }

    private static int? Seats(Section s, int overage) => s.Capacity is int cap ? cap * (100 + overage) / 100 : null;

    /// <summary>A watch's full slates by brute force: one tagged section per course, no two in conflict.</summary>
    private static List<Section[]> Slates(Case c, AccessWatch watch)
    {
        var perCourse = c.Sections.Where(s => s.TagIds.Contains(watch.TagId)).GroupBy(s => s.CourseId!)
            .OrderBy(g => g.Key, StringComparer.Ordinal).Select(g => g.ToList()).ToList();
        var result = new List<Section[]>();
        var pick = new List<Section>();
        void Go(int i)
        {
            if (i == perCourse.Count) { result.Add(pick.ToArray()); return; }
            foreach (var s in perCourse[i])
            {
                if (pick.Any(p => SectionOverlap.Conflicts(p, s))) continue;
                pick.Add(s);
                Go(i + 1);
                pick.RemoveAt(pick.Count - 1);
            }
        }
        Go(0);
        return result;
    }

    /// <summary>Every distinct way to spread <paramref name="students"/> over options, as load vectors over <paramref name="width"/> sections.</summary>
    private static List<int[]> Spread(int students, IReadOnlyList<int[]> optionSections, int width)
    {
        var seen = new HashSet<string>();
        var result = new List<int[]>();
        void Go(int option, int left, int[] load)
        {
            if (option == optionSections.Count - 1)
            {
                var final = (int[])load.Clone();
                foreach (int v in optionSections[option]) final[v] += left;
                if (seen.Add(string.Join(",", final))) result.Add(final);
                return;
            }
            for (int n = 0; n <= left; n++)
            {
                var next = (int[])load.Clone();
                foreach (int v in optionSections[option]) next[v] += n;
                Go(option + 1, left - n, next);
            }
        }
        Go(0, students, new int[width]);
        return result;
    }

    /// <summary>
    /// The fewest extra seats, in whole students, to seat the given watches and the outside students of their courses.
    /// </summary>
    private static int Brute(Case c, IReadOnlyList<AccessWatch> together, IReadOnlyDictionary<string, int> outside)
    {
        var courses = together.SelectMany(w => Slates(c, w).SelectMany(s => s).Select(s => s.CourseId!))
            .Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToList();
        var all = c.Sections.Where(s => courses.Contains(s.CourseId!) || together.Any(w => s.TagIds.Contains(w.TagId))).ToList();
        int Index(Section s) => all.IndexOf(s);

        var components = new List<List<int[]>>();
        foreach (var w in together)
        {
            var slates = Slates(c, w).Select(sl => sl.Select(Index).ToArray()).ToList();
            components.Add(Spread(w.Students!.Value, slates, all.Count));
        }
        foreach (var course in courses.Where(x => outside.GetValueOrDefault(x) > 0))
        {
            var options = c.Sections.Where(s => s.CourseId == course).Select(s => new[] { Index(s) }).ToList();
            components.Add(Spread(outside[course], options, all.Count));
        }
        components.Sort((a, b) => a.Count.CompareTo(b.Count));

        int Penalty(int[] load)
        {
            int total = 0;
            for (int i = 0; i < all.Count; i++)
                if (Seats(all[i], c.Overage) is int seats && load[i] > seats) total += load[i] - seats;
            return total;
        }

        int best = int.MaxValue;
        void Go(int i, int[] load)
        {
            int p = Penalty(load);
            if (p >= best) return;
            if (i == components.Count) { best = p; return; }
            foreach (var option in components[i])
            {
                var next = new int[load.Length];
                for (int k = 0; k < next.Length; k++) next[k] = load[k] + option[k];
                Go(i + 1, next);
            }
        }
        Go(0, new int[all.Count]);
        return best;
    }

    /// <summary>
    /// About 200 seeded random tiny timetables: whole-student optimum equals the rounded solver answer, alone and together.
    /// A mismatch (the solver's fractional answer is lower than any whole-student seating) is collected with its seed and
    /// reported, never hidden.
    /// </summary>
    [Fact]
    public void TheSeatCheck_MatchesABruteForceOverWholeStudents()
    {
        var problems = new List<string>();
        int checkedCases = 0, checkedValues = 0, shortValues = 0, sharedCases = 0;
        for (int seed = 1; seed <= 220; seed++)
        {
            var c = Make(seed)!;
            var inputs = new AccessInputs(c.Sections, c.Courses.ToDictionary(x => x.Id), Types(), true,
                new Dictionary<string, IReadOnlySet<string>>(), seatRules: new SeatRules(c.Overage));
            var facts = SeatCheck.Check(inputs, c.Watches);

            // The oracle's own idea of which watches are counted, and the outside students.
            var counted = c.Watches.Where(w => Slates(c, w).Count > 0
                && c.Sections.Any(s => s.TagIds.Contains(w.TagId) && s.Capacity.HasValue)).ToList();
            var outside = new Dictionary<string, int>();
            foreach (var course in c.Courses.Select(x => x.Id))
            {
                var part = c.Sections.Where(s => s.CourseId == course).ToList();
                if (part.Any(s => !s.Capacity.HasValue)) { outside[course] = 0; continue; }
                int covered = counted.Where(w => part.Any(s => s.TagIds.Contains(w.TagId))).Sum(w => w.Students!.Value);
                outside[course] = Math.Max(0, part.Sum(s => s.Capacity!.Value) - covered);
            }

            var countedFacts = facts.Watches.Where(w => w.Status == SeatStatus.Counted).Select(w => w.WatchId).Order(StringComparer.Ordinal).ToList();
            var countedOracle = counted.Select(w => w.TagId).Order(StringComparer.Ordinal).ToList();
            if (!countedFacts.SequenceEqual(countedOracle))
            {
                problems.Add($"seed {seed}: counted watches differ: engine [{string.Join(",", countedFacts)}] oracle [{string.Join(",", countedOracle)}]");
                continue;
            }
            checkedCases++;

            foreach (var w in counted)
            {
                int expected = Brute(c, [w], outside);
                int actual = SeatFacts.Whole(facts.Watches.Single(x => x.WatchId == w.TagId).AloneShort);
                checkedValues++;
                if (expected > 0) shortValues++;
                if (expected != actual)
                    problems.Add($"seed {seed}: watch {w.TagId} alone: whole students {expected}, solver {facts.Watches.Single(x => x.WatchId == w.TagId).AloneShort}");
            }
            foreach (var group in facts.Groups)
            {
                var members = counted.Where(w => group.WatchIds.Contains(w.TagId)).ToList();
                int expected = Brute(c, members, outside);
                int actual = SeatFacts.Whole(group.TogetherShort);
                checkedValues++;
                if (expected > 0) shortValues++;
                if (group.SharedShort > SeatFacts.Tolerance) sharedCases++;
                if (expected != actual)
                    problems.Add($"seed {seed}: group {group.GroupId} together: whole students {expected}, solver {group.TogetherShort}");
            }
        }

        Assert.True(shortValues > 30 && sharedCases > 5, $"the cases are too easy: {shortValues} short values, {sharedCases} shared shortages");
        Assert.True(checkedCases > 100, $"too few usable cases: {checkedCases}");
        Assert.True(problems.Count == 0, $"{problems.Count} mismatches over {checkedValues} values:\n" + string.Join("\n", problems));
    }
}
