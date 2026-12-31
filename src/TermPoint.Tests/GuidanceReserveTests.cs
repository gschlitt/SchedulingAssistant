using TermPoint.Models;
using TermPoint.Services.Access;
using TermPoint.Services.Access.Guidance;
using Xunit;
using static TermPoint.Tests.AccessTestKit;

namespace TermPoint.Tests;

/// <summary>
/// Reserves in the seat check and the simulated registrations (designs/access-guidance/reserves.md): the design's two
/// tables line by line, a section mixing reserves for tags with today's kind, Bob's story at UVic, the registrations,
/// and random tiny timetables compared with a brute force over whole students that shares no code with the engine.
/// </summary>
public sealed class GuidanceReserveTests
{
    /// <summary>Reserve ids: each linked to its watch's tag, except <see cref="Athletes"/> (no tag) and <see cref="ForC"/> (a tag that is not a watch).</summary>
    private const string ForA = "r-A", ForB = "r-B", ForE = "r-E", Athletes = "r-ath", ForC = "r-C";

    /// <summary>The reserves' tag links.</summary>
    private static readonly Dictionary<string, string> Links = new() { [ForA] = "A", [ForB] = "B", [ForE] = "E", [ForC] = "C" };

    /// <summary>A one-meeting lecture with a cap, tags and reserves.</summary>
    private static Section S(string course, string code, int day, int? cap, string[] tags, params (string Id, int Seats, bool Maximum)[] reserves)
    {
        var s = Sec(course, code, Lecture, At(day, 9, 10), null, tags);
        s.Capacity = cap;
        foreach (var (id, seats, maximum) in reserves) s.Reserves.Add(new SectionReserve { ReserveId = id, Code = seats, Maximum = maximum });
        return s;
    }

    /// <summary>Inputs with the reserve links, the timetable's watches, an overage and one-component courses.</summary>
    private static AccessInputs In(IEnumerable<Section> sections, int overage, IEnumerable<AccessWatch> watches, params string[] courses) =>
        new(sections, courses.Select(c => Crs(c, Lecture)).ToDictionary(c => c.Id), Types(), true,
            new Dictionary<string, IReadOnlySet<string>>(),
            seatRules: new SeatRules(overage, null, Links, watches.ToDictionary(w => w.TagId, w => w.StudentsChoose)));

    /// <summary>A watch with students and its "Students choose" box.</summary>
    private static AccessWatch W(string tag, int students, bool choose) => new(tag, false, choose, students);

    private static WatchSeats Of(SeatFacts facts, string watch) => facts.Watches.Single(w => w.WatchId == watch);

    // ── The design's tables: what each watch alone can use in one 100-seat section ─────────────────────────────

    /// <summary>
    /// One 100-seat section that watches A and B (200 students each) both take. Each watch counted alone is short by
    /// 200 less the seats it can use, so the shortage reads the seats back. The cases are the lines of the design's
    /// two tables, the mixed section, the settled questions and the over-capacity rule.
    /// </summary>
    [Theory]
    // Nothing entered: each can use all 100.
    [InlineData("", true, true, 0, 100, 100)]
    // Ordinary reserve, students choose: A keeps 40 and may take the 60 open seats; B gets only the 60.
    [InlineData("A40", true, true, 0, 100, 60)]
    // Ordinary reserve, the scheduler places every watch on the section: no race for seats, ignored.
    [InlineData("A40", false, false, 0, 100, 100)]
    // Only B chooses (settled 3): the reserve counts, since B's students could take those seats.
    [InlineData("A40", false, true, 0, 100, 60)]
    // Maximum, either way: A gets its 40 and no more; B the other 60.
    [InlineData("A40!", true, true, 0, 40, 60)]
    [InlineData("A40!", false, false, 0, 40, 60)]
    // Mixed with today's kind: "ENG 40 Maximum" and "Athletes 10": A 40, the others share 50.
    [InlineData("A40! ath10", false, false, 0, 40, 50)]
    // Today's kind alone always counts, whoever places the students.
    [InlineData("ath10", false, false, 0, 90, 90)]
    // A reserve linked to a tag that is not a watch holds its seats away from every watch.
    [InlineData("C40", false, false, 0, 60, 60)]
    // Over capacity (settled 4): the 50 extra seats are open seats; the reserve stays as entered.
    [InlineData("A40!", true, true, 50, 40, 110)]
    // Reserved beyond the seats: nothing is left open; the reserve stays as entered.
    [InlineData("A70! B50", true, true, 0, 70, 50)]
    public void OneSection_EachWatchAloneUsesWhatTheRuleGives(string reserves, bool aChooses, bool bChooses, int overage, int aSeats, int bSeats)
    {
        AccessWatch[] watches = [W("A", 200, aChooses), W("B", 200, bChooses)];
        var inputs = In([S("X", "1", 0, 100, ["A", "B"], Parse(reserves))], overage, watches, "X");

        var facts = SeatCheck.Check(inputs, watches);

        Assert.Equal(200 - aSeats, Of(facts, "A").AloneShort, 6);
        Assert.Equal(200 - bSeats, Of(facts, "B").AloneShort, 6);
    }

    /// <summary>"A40! ath10" to reserves: watch (or "ath" for athletes), seats, "!" for a Maximum.</summary>
    private static (string, int, bool)[] Parse(string text) =>
        text.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(t =>
        {
            bool max = t.EndsWith('!');
            string body = t.TrimEnd('!');
            string who = body.StartsWith("ath") ? "ath" : body[..1];
            int seats = int.Parse(body[who.Length..]);
            return (who switch { "A" => ForA, "B" => ForB, "C" => ForC, _ => Athletes }, seats, max);
        }).ToArray();

    /// <summary>
    /// Together, an ordinary reserve can waste seats: A (30 students) keeps 40 seats it can't fill, B (70) gets only the 60
    /// open ones, so the section is 10 short. With no reserve the 100 seats hold all 100 students.
    /// </summary>
    [Fact]
    public void Together_AnOrdinaryReserveTheWatchCannotFill_LeavesTheOthersShort()
    {
        var watches = new[] { W("A", 30, true), W("B", 70, true) };

        var with = SeatCheck.Check(In([S("X", "1", 0, 100, ["A", "B"], (ForA, 40, false))], 0, watches, "X"), watches);
        var without = SeatCheck.Check(In([S("X", "1", 0, 100, ["A", "B"])], 0, watches, "X"), watches);

        Assert.Equal(10, Assert.Single(with.Groups).TogetherShort, 6);
        Assert.Equal(10, Assert.Single(Assert.Single(with.Groups).ShortSections).Extra, 6);
        Assert.Equal(0, Assert.Single(without.Groups).TogetherShort, 6);
    }

    /// <summary>A reserve on a section with no cap is ignored, as the section holds anyone.</summary>
    [Fact]
    public void Uncapped_ReservesAreIgnored()
    {
        var inputs = In([S("X", "1", 0, null, ["A"], (ForA, 5, true)), S("X", "2", 1, 10, ["A"])], 0, [W("A", 50, true)], "X");

        Assert.Equal(0, Of(SeatCheck.Check(inputs, [W("A", 50, true)]), "A").AloneShort, 6);
    }

    // ── Bob's story ───────────────────────────────────────────────────────────────────────────────────────────

    /// <summary>
    /// Bob's story (the design's "What it is for"): ENG-Y1 takes MATH 101, ten sections of 250, and ENG 100 on Monday at 9.
    /// Some MATH sections clash with ENG 100. With no reserve ENG-Y1 can use all 2500 seats; with 120 reserved for it in
    /// each section and Maximum ticked, 1200, then 1080 and 960 as one and two sections clash. The figure is read as the
    /// most students seated out of 3000; with 1000 students only the last is short, by 40.
    /// </summary>
    [Theory]
    [InlineData(false, 0, 2500, 0)]
    [InlineData(true, 0, 1200, 0)]
    [InlineData(true, 1, 1080, 0)]
    [InlineData(true, 2, 960, 40)]
    public void BobsStory_SeatsForEngY1(bool reserve, int clashing, int seats, int shortOf1000)
    {
        var sections = new List<Section> { S("ENG100", "A01", 0, null, ["E"]) };
        for (int k = 0; k < 10; k++)
            sections.Add(reserve
                ? S("MATH101", $"A{k:00}", k < clashing ? 0 : 1, 250, ["E"], (ForE, 120, true))
                : S("MATH101", $"A{k:00}", k < clashing ? 0 : 1, 250, ["E"]));
        var inputs = In(sections, 0, [W("E", 0, true)], "ENG100", "MATH101");

        var seated = Assert.Single(SeatCheck.MostSeated(inputs, [W("E", 3000, true)]));
        var facts = SeatCheck.Check(inputs, [W("E", 1000, true)]);

        Assert.Equal(seats, seated.Seated);
        Assert.Equal(shortOf1000, Of(facts, "E").AloneShort, 6);
    }

    // ── Simulated registrations ─────────────────────────────────────────────────────────────────────────────────

    /// <summary>
    /// One 100-seat section with 40 held for A as a Maximum. A's 60 students: 20 are left out in every signup. B's 70: the
    /// 60 open seats hold 60, so 10 are left out, whatever order they arrive in.
    /// </summary>
    [Fact]
    public void Signup_AMaximumHoldsItsSeatsAndNoMore()
    {
        AccessWatch[] watches = [W("A", 60, true), W("B", 70, true)];
        var inputs = In([S("X", "1", 0, 100, ["A", "B"], (ForA, 40, true))], 0, watches, "X");

        var risks = TypicalSignup.Run(inputs, watches);

        var a = risks.Single(r => r.WatchId == "A");
        var b = risks.Single(r => r.WatchId == "B");
        Assert.Equal((20.0, 20), (a.Mean, a.BadYear));
        Assert.Equal((10.0, 10), (b.Mean, b.BadYear));
    }

    /// <summary>
    /// An ordinary reserve: A (50) takes its 40 held seats first, then open ones; B (60) takes open ones. 100 seats for 110
    /// students: exactly 10 are left out in each signup, shared between the watches by arrival order, and A never loses
    /// more than the 10 open seats it would have needed.
    /// </summary>
    [Fact]
    public void Signup_AnOrdinaryReserveIsTakenFirst_ThenOpenSeats()
    {
        var watches = new[] { W("A", 50, true), W("B", 60, true) };
        var inputs = In([S("X", "1", 0, 100, ["A", "B"], (ForA, 40, false))], 0, watches, "X");
        var model = SeatModel.Build(inputs, watches);

        var risks = TypicalSignup.Run(inputs, watches, model, 40);

        Assert.Equal(10, risks.Sum(r => r.Mean), 6);
        Assert.True(risks.Single(r => r.WatchId == "A").BadYear <= 10);
    }

    /// <summary>A reserve linked to a watch that isn't in the question holds its seats away: 30 held for B, 70 open for A's 80 students.</summary>
    [Fact]
    public void Signup_AReserveOfAWatchThatIsNotThere_OnlyTakesItsSeats()
    {
        var inputs = In([S("X", "1", 0, 100, ["A"], (ForB, 30, true))], 0, [W("A", 80, true), W("B", 10, true)], "X");

        var a = Assert.Single(TypicalSignup.Run(inputs, [W("A", 80, true)]));

        Assert.Equal((10.0, 10), (a.Mean, a.BadYear));   // B is left out of the question: its 30 are held away, 70 open
    }

    // ── The same seats whichever watches are asked about ──────────────────────────────────────────────────────

    /// <summary>
    /// Which reserves count depends on every watch of the timetable, not on the watches one check is given: B's ordinary
    /// reserve is ignored (nobody chooses), so A alone can use all 100 seats, as it can when both are checked.
    /// </summary>
    [Fact]
    public void WhichReservesCount_DoesNotDependOnTheWatchesAsked()
    {
        AccessWatch[] watches = [W("A", 50, false), W("B", 50, false)];
        var inputs = In([S("X", "1", 0, 100, ["A", "B"], (ForB, 40, false))], 0, watches, "X");

        var alone = Assert.Single(SeatCheck.MostHosted(inputs, [watches[0]]));
        var both = SeatCheck.MostHosted(inputs, watches).Single(h => h.WatchId == "A");

        Assert.Equal(100, alone.Hosted);
        Assert.Equal(alone.Hosted, both.Hosted);
    }

    // ── The other seat readers ─────────────────────────────────────────────────────────────────────────────────

    /// <summary>
    /// The seats lost to a stranded section count only seats the watch may take. X1 (Monday, 100, 30 held for B as a
    /// Maximum) and X2 (Tuesday, 100) with Y1 (Tuesday, 500): X2 clashes with Y1, so A holds the 70 of X1; with every
    /// section usable it could hold 70 + 100, not 200.
    /// </summary>
    [Fact]
    public void LostSeats_CountOnlyTheSeatsTheWatchMayTake()
    {
        AccessWatch[] watches = [W("A", 10, true), W("B", 10, true)];
        var inputs = In(
        [
            S("X", "1", 0, 100, ["A", "B"], (ForB, 30, true)), S("X", "2", 1, 100, ["A"]), S("Y", "1", 1, 500, ["A"]),
        ], 0, watches, "X", "Y");

        var lost = LostSeats.Of(inputs, watches[0]);

        Assert.NotNull(lost);
        Assert.Equal((70, 170), (lost.Hosted, lost.Whole));
    }

    /// <summary>
    /// A course too small for its watches together counts only the seats they may take: 20 seats, 6 of them held for
    /// athletes, for A and B with 8 students each. No move helps, and the section is named as the small part.
    /// </summary>
    [Fact]
    public void SmallParts_CountOnlyTheSeatsTheWatchesMayTake()
    {
        AccessWatch[] watches = [W("A", 8, true), W("B", 8, true)];
        var inputs = In([S("X", "1", 0, 20, ["A", "B"], (Athletes, 6, false))], 0, watches, "X");
        var shortage = Assert.Single(WatchProblems.Of(inputs, watches[0], SeatState.Of(inputs, watches), watches),
            p => p.Kind == RouteProblemKind.SeatShortage);

        var problem = SeatRemedies.CheckAllMoves(inputs, shortage, watches);

        Assert.Equal(SeatRemedy.NoMove, problem.Remedy);
        Assert.Equal(["X 1"], problem.SmallPartIds);
    }

    /// <summary>
    /// The registrations as a watch sees them (for the prices) count only the seats it may take. One 100-seat section,
    /// 40 held for A (ordinary): A starts with all 100, B with the 60 open. In B's trace, A's students use up B's seats
    /// only once A's 40 held seats are gone, so B's own students and A's open takes never pass 60.
    /// </summary>
    [Fact]
    public void Trace_CountsOnlyTheSeatsTheWatchMayTake()
    {
        AccessWatch[] watches = [W("A", 50, true), W("B", 60, true)];
        var inputs = In([S("X", "1", 0, 100, ["A", "B"], (ForA, 40, false))], 0, watches, "X");
        var model = SeatModel.Build(inputs, watches);

        var forA = TypicalSignup.Trace(inputs, watches[0], model, 20);
        var forB = TypicalSignup.Trace(inputs, watches[1], model, 20);

        Assert.Equal([100], forA.Seats);
        Assert.Equal([60], forB.Seats);
        foreach (var run in forB.Runs)
        {
            int others = run.Choices.Count(c => !c.Own), own = run.Choices.Count(c => c.Own);
            Assert.True(others <= 10, $"A took {others} of B's seats; only 10 open seats are left once A's 40 are full");
            Assert.True(own + others <= 60, $"{own} + {others} of B's 60 seats");
            Assert.Equal(60 - own, run.LeftOut);
        }
        Assert.Contains(forB.Runs, r => r.Choices.Any(c => !c.Own));
        Assert.All(forA.Runs, r => Assert.True(r.Choices.Count <= 100));
    }

    // ── Random tiny timetables against a brute force ───────────────────────────────────────────────────────────

    /// <summary>One random timetable with reserves.</summary>
    private sealed record Case(List<Section> Sections, string[] Courses, AccessWatch[] Watches, int Overage);

    /// <summary>A random timetable for a seed: 2-3 courses of 1-3 one-meeting sections, 1-2 watches, a reserve on about half the capped sections.</summary>
    private static Case Make(int seed)
    {
        var rng = new Random(seed);
        int nCourses = rng.Next(2, 4);
        var courses = Enumerable.Range(0, nCourses).Select(c => "C" + c).ToArray();
        var sections = new List<Section>();
        foreach (var course in courses)
            for (int k = 0, n = rng.Next(1, 4); k < n; k++)
                sections.Add(S(course, "S" + k, rng.Next(0, 3), rng.Next(0, 10) == 0 ? null : rng.Next(1, 6), []));
        var watches = new List<AccessWatch>();
        for (int w = 0, nWatches = rng.Next(1, 3); w < nWatches; w++)
        {
            string tag = w == 0 ? "A" : "B";
            var mine = Enumerable.Range(0, nCourses).Where(_ => rng.Next(0, 2) == 0).ToList();
            if (mine.Count == 0) mine.Add(rng.Next(0, nCourses));
            foreach (int c in mine)
            {
                var of = sections.Where(s => s.CourseId == courses[c]).ToList();
                var chosen = of.Where(_ => rng.Next(0, 2) == 0).ToList();
                if (chosen.Count == 0) chosen.Add(of[rng.Next(of.Count)]);
                foreach (var s in chosen) s.TagIds.Add(tag);
            }
            watches.Add(W(tag, rng.Next(1, 5), rng.Next(0, 2) == 0));
        }
        foreach (var s in sections.Where(s => s.Capacity.HasValue && rng.Next(0, 2) == 0))
        {
            string id = new[] { ForA, ForB, Athletes, ForC }[rng.Next(0, 4)];
            s.Reserves.Add(new SectionReserve { ReserveId = id, Code = rng.Next(1, s.Capacity!.Value + 2), Maximum = rng.Next(0, 2) == 0 });
        }
        return new Case(sections, courses, watches.ToArray(), new[] { 0, 0, 50 }[rng.Next(0, 3)]);
    }

    /// <summary>
    /// The brute force's own reading of one section's reserves, written from the design and sharing no code with
    /// <see cref="SeatSplit"/>: the open seats, and for each watch its held seats and whether they are a Maximum.
    /// </summary>
    private static (int Open, Dictionary<string, (int Seats, bool Max)> Held) Pools(Case c, Section s)
    {
        int seats = s.Capacity!.Value * (100 + c.Overage) / 100;
        var held = new Dictionary<string, (int Seats, bool Max)>();
        int counted = 0;
        foreach (var r in s.Reserves)
        {
            var watch = Links.TryGetValue(r.ReserveId, out var tag) ? c.Watches.FirstOrDefault(w => w.TagId == tag) : null;
            if (watch is null) { counted += r.Code; continue; }
            bool someoneChooses = c.Watches.Any(w => w.StudentsChoose
                && c.Sections.Any(x => x.CourseId == s.CourseId && x.TagIds.Contains(w.TagId)));
            if (!r.Maximum && !someoneChooses) continue;
            counted += r.Code;
            var was = held.GetValueOrDefault(watch.TagId);
            held[watch.TagId] = (was.Seats + r.Code, was.Max || r.Maximum);
        }
        return (Math.Max(0, seats - counted), held);
    }

    /// <summary>A watch's full slates: one of its tagged sections per course it covers, no two on the same day.</summary>
    private static List<Section[]> Slates(Case c, AccessWatch watch)
    {
        var groups = c.Sections.Where(s => s.TagIds.Contains(watch.TagId)).GroupBy(s => s.CourseId!)
            .OrderBy(g => g.Key, StringComparer.Ordinal).Select(g => g.ToList()).ToList();
        var result = new List<Section[]>();
        void Walk(int g, List<Section> picked)
        {
            if (g == groups.Count) { result.Add(picked.ToArray()); return; }
            foreach (var s in groups[g])
                if (picked.All(p => p.Schedule[0].Day != s.Schedule[0].Day)) { picked.Add(s); Walk(g + 1, picked); picked.RemoveAt(picked.Count - 1); }
        }
        Walk(0, []);
        return result;
    }

    /// <summary>
    /// The fewest extra seats for some watches, in whole students, by trying every way to give each student a slate. Given
    /// each watch's students in each section, a section's fewest extras come straight from the rule: a watch fills its held
    /// seats first; a Maximum's overflow needs extra seats in its own pool, and every other overflow goes to the open
    /// seats.
    /// </summary>
    private static int Brute(Case c, IReadOnlyList<AccessWatch> watches)
    {
        var slates = watches.Select(w => Slates(c, w)).ToList();
        var pools = c.Sections.Where(s => s.Capacity.HasValue).ToDictionary(s => s.Id, s => Pools(c, s));
        int best = int.MaxValue;
        var load = new Dictionary<(string Watch, string Section), int>();

        void Place(int w, int student, int from)
        {
            if (w == watches.Count) { best = Math.Min(best, Extras()); return; }
            if (student == watches[w].Students!.Value) { Place(w + 1, 0, 0); return; }
            for (int k = from; k < slates[w].Count; k++)
            {
                foreach (var s in slates[w][k]) load[(watches[w].TagId, s.Id)] = load.GetValueOrDefault((watches[w].TagId, s.Id)) + 1;
                Place(w, student + 1, k);   // students of a watch are alike: slates in order, so each multiset once
                foreach (var s in slates[w][k]) load[(watches[w].TagId, s.Id)]--;
            }
        }

        int Extras()
        {
            int total = 0;
            foreach (var (id, (open, held)) in pools)
            {
                int toOpen = 0;
                foreach (var w in watches)
                {
                    int x = load.GetValueOrDefault((w.TagId, id));
                    var h = held.GetValueOrDefault(w.TagId);
                    int over = Math.Max(0, x - h.Seats);
                    if (h.Max) total += over; else toOpen += over;
                }
                total += Math.Max(0, toOpen - open);
            }
            return total;
        }

        Place(0, 0, 0);
        return best;
    }

    /// <summary>
    /// About 250 seeded random tiny timetables with reserves: each counted watch alone, and each group together, needs the
    /// same extra seats (rounded up) as the brute force finds over whole students. Mismatches are listed with their seed.
    /// Enough cases have a reserve that changes an answer for the test to mean something.
    /// </summary>
    [Fact]
    public void TheSeatCheckWithReserves_MatchesABruteForceOverWholeStudents()
    {
        var problems = new List<string>();
        int values = 0, changedByReserves = 0;
        for (int seed = 1; seed <= 250; seed++)
        {
            var c = Make(seed);
            var inputs = In(c.Sections, c.Overage, c.Watches, c.Courses);
            var facts = SeatCheck.Check(inputs, c.Watches);
            var plain = SeatCheck.Check(In(c.Sections.Select(Unreserved), c.Overage, c.Watches, c.Courses), c.Watches);

            if (Ways(c, c.Watches) > 200_000) continue;   // too many for the brute force
            foreach (var w in facts.Watches.Where(x => x.Status == SeatStatus.Counted))
            {
                int expected = Brute(c, [c.Watches.Single(x => x.TagId == w.WatchId)]);
                values++;
                if (Math.Abs(Of(plain, w.WatchId).AloneShort - w.AloneShort) > SeatFacts.Tolerance) changedByReserves++;
                if (SeatFacts.Whole(w.AloneShort) != expected)
                    problems.Add($"seed {seed}: watch {w.WatchId} alone: brute force {expected}, engine {w.AloneShort}");
            }
            foreach (var g in facts.Groups.Where(g => g.WatchIds.Count > 1))
            {
                int expected = Brute(c, c.Watches.Where(w => g.WatchIds.Contains(w.TagId)).ToList());
                values++;
                if (SeatFacts.Whole(g.TogetherShort) != expected)
                    problems.Add($"seed {seed}: group {g.GroupId} together: brute force {expected}, engine {g.TogetherShort}");
            }
        }

        Assert.True(problems.Count == 0, string.Join("\n", problems));
        Assert.True(values >= 200, $"only {values} values checked");
        Assert.True(changedByReserves >= 20, $"reserves changed only {changedByReserves} answers");
    }

    /// <summary>
    /// The registrations never seat more than the seat check says is possible: on random timetables where every watch's
    /// students choose, each group's students left out, on average over the runs, are at least the fewest the seat check
    /// can leave out together.
    /// </summary>
    [Fact]
    public void Signup_NeverSeatsMoreThanTheSeatCheckAllows()
    {
        int compared = 0;
        for (int seed = 1; seed <= 120; seed++)
        {
            var c = Make(seed);
            var watches = c.Watches.Select(w => w with { StudentsChoose = true }).ToArray();
            var inputs = In(c.Sections, c.Overage, watches, c.Courses);
            var model = SeatModel.Build(inputs, watches);
            var risks = TypicalSignup.Run(inputs, watches, model, 20);
            foreach (var g in model.Groups)
            {
                if (SeatCheck.MostSeatedTogether(model, g.WatchIds, null) is not { } best) continue;
                double leftOut = risks.Where(r => g.WatchIds.Contains(r.WatchId) && r.Status == SignupStatus.Run).Sum(r => r.Mean);
                Assert.True(leftOut >= best.Students - best.Seated - 1e-6,
                    $"seed {seed}: group {g.Id} left out {leftOut} on average, but at least {best.Students - best.Seated} must be");
                compared++;
            }
        }
        Assert.True(compared >= 50, $"only {compared} groups compared");
    }

    /// <summary>A copy of a section with no reserves.</summary>
    private static Section Unreserved(Section s)
    {
        var copy = s.Clone();
        copy.Reserves.Clear();
        return copy;
    }

    /// <summary>How many ways the brute force would try: each watch's students spread over its slates, multiplied.</summary>
    private static double Ways(Case c, IReadOnlyList<AccessWatch> watches) =>
        watches.Aggregate(1.0, (ways, w) =>
        {
            int n = w.Students!.Value, k = Slates(c, w).Count;
            double multisets = 1;
            for (int i = 1; i <= n; i++) multisets = multisets * (k - 1 + i) / i;
            return ways * multisets;
        });
}
