using TermPoint.Models;
using TermPoint.Services.Access;
using TermPoint.Services.Access.Guidance;
using TermPoint.ViewModels.Access;
using Xunit;
using static TermPoint.Tests.AccessTestKit;

namespace TermPoint.Tests;

/// <summary>
/// The second figure of a watch's line (<see cref="SeatCheck.MostHostedWithOthers"/>; Greg, 2026-12-21): the most
/// students it can hold while every linked watch still seats its number, its minimum; who is short when they can't; and
/// the words for both.
/// </summary>
public sealed class GuidanceHostedWithOthersTests
{
    /// <summary>A section with a cap (null for none) and tags.</summary>
    private static Section S(string course, string code, string type, IEnumerable<SectionDaySchedule>? meetings, int? cap, params string[] tags)
    {
        var s = Sec(course, code, type, meetings, null, tags);
        s.Capacity = cap;
        return s;
    }

    /// <summary>Inputs with no overage and the given courses.</summary>
    private static AccessInputs In(IEnumerable<Section> sections, params Course[] courses) =>
        new(sections, courses.ToDictionary(c => c.Id), Types(), true, new Dictionary<string, IReadOnlySet<string>>(),
            seatRules: new SeatRules(0));

    /// <summary>A watch with a number of students.</summary>
    private static AccessWatch W(string tag, int? students) => new(tag, false, true, students);

    /// <summary>The entries by watch id.</summary>
    private static Dictionary<string, WatchHosted> Hosted(AccessInputs inputs, params AccessWatch[] watches) =>
        SeatCheck.MostHostedWithOthers(inputs, watches).ToDictionary(h => h.WatchId);

    /// <summary>The example given to Greg: one section of 100 shared by A (minimum 40) and B (30): A 100 (70), B 100 (60).</summary>
    [Fact]
    public void SharedSection_EachLeavesTheOtherItsMinimum()
    {
        var hosted = Hosted(In([S("X", "1", Lecture, At(0, 9, 10), 100, "A", "B")], Crs("X", Lecture)), W("A", 40), W("B", 30));

        Assert.Equal((100, 70), (hosted["A"].Hosted, hosted["A"].WithOthers));
        Assert.Equal((100, 60), (hosted["B"].Hosted, hosted["B"].WithOthers));
        Assert.Null(hosted["A"].OthersShort);
    }

    /// <summary>
    /// No figure without the sections' capacities, and the words and hover say which case it is (Greg, 2026-12-29): none set, or
    /// some set but a full slate can do without those. With every section's capacity set there is a figure.
    /// </summary>
    [Fact]
    public void CapacitiesNotSet_TheLineSaysWhetherNoneOrSome()
    {
        HealthPhrase? Phrase(int? first, int? second) => AccessText.HostedPhrase(
            Hosted(In([S("X", "1", Lecture, At(0, 9, 10), first, "A"), S("X", "2", Lecture, At(1, 9, 10), second, "A")],
                Crs("X", Lecture)), W("A", null))["A"], pending: false, id => id);

        Assert.Equal(new HealthPhrase("Section capacities not set", AccessText.NoCapacitiesTip), Phrase(null, null));
        Assert.Equal(new HealthPhrase("Some section capacities not set", AccessText.SomeCapacitiesMissingTip), Phrase(20, null));
        Assert.Equal("50 students", Phrase(20, 30)?.Text);
    }

    /// <summary>
    /// No second figure without a linked minimum: B has no number (A's is then for B alone), and C shares only an
    /// uncapped lecture, so it takes no seat A could use.
    /// </summary>
    [Fact]
    public void NoLinkedMinimum_NoSecondFigure()
    {
        var inputs = In(
        [
            S("X", "1", Lecture, At(0, 9, 10), 100, "A", "B"),
            S("Y", "1", Lecture, At(1, 9, 10), null, "A", "C"), S("Z", "1", Lecture, At(2, 9, 10), 20, "C"),
        ], Crs("X", Lecture), Crs("Y", Lecture), Crs("Z", Lecture));

        var hosted = Hosted(inputs, W("A", 40), W("B", null), W("C", 500));

        Assert.Equal(new WatchHosted("A", 100, SeatStatus.Counted, false), hosted["A"]);
        Assert.Equal(60, hosted["B"].WithOthers);
        Assert.Null(hosted["C"].WithOthers);
    }

    /// <summary>
    /// Short alone: B needs 120 of 100 seats, so A says so, and B still has its own figure. C, linked to A only through B,
    /// says so too. The second figure still counts B, at the most it can seat (Greg, 2026-12-27): it fills A's section, and C
    /// gets what is left when B and A share theirs in the way best for C. A watch with no full slate can't meet any number
    /// and takes no seats: no second figure.
    /// </summary>
    [Fact]
    public void AnotherWatchThatCantMeetItsMinimum_IsNamed()
    {
        var inputs = In(
        [
            S("X", "1", Lecture, At(0, 9, 10), 100, "A", "B"), S("Y", "1", Lecture, At(1, 9, 10), 200, "B", "C"),
        ], Crs("X", Lecture), Crs("Y", Lecture));
        var hosted = Hosted(inputs, W("A", 10), W("B", 120), W("C", 10));

        Assert.Equal(["B"], hosted["A"].OthersShort);
        Assert.Equal((100, 0), (hosted["A"].Hosted, hosted["A"].WithOthers));
        Assert.Equal(["B"], hosted["C"].OthersShort);
        Assert.Equal((200, 110), (hosted["C"].Hosted, hosted["C"].WithOthers));   // A 10 and B 90 of the 100
        Assert.Equal((100, 90), (hosted["B"].Hosted, hosted["B"].WithOthers));

        var clash = In(
        [
            S("X", "1", Lecture, At(0, 9, 10), 100, "A", "B"), S("Y", "1", Lecture, At(0, 9, 10), 50, "B"),
        ], Crs("X", Lecture), Crs("Y", Lecture));
        var besideClash = Hosted(clash, W("A", 10), W("B", 5))["A"];
        Assert.Equal(["B"], besideClash.OthersShort);
        Assert.Null(besideClash.WithOthers);
    }

    /// <summary>B and C each fit 60 in the section of 100, but not both: A names the two of them; B and C are fine without the other's trouble.</summary>
    [Fact]
    public void OthersThatFitAloneButNotTogether_AreAllNamed()
    {
        var hosted = Hosted(In([S("X", "1", Lecture, At(0, 9, 10), 100, "A", "B", "C")], Crs("X", Lecture)),
            W("A", 10), W("B", 60), W("C", 60));

        Assert.Equal(["B", "C"], hosted["A"].OthersShort);
        Assert.Equal(0, hosted["A"].WithOthers);
        Assert.Equal(30, hosted["B"].WithOthers);
    }

    /// <summary>
    /// Against the whole program written out (every full slate, no column generation), on random timetables: the same
    /// figure, and no answer there exactly when the others are named short; then the same figure once they may leave as many
    /// students unseated as they must.
    /// </summary>
    [Fact]
    public void MatchesTheWholeProgram_OnRandomTimetables()
    {
        int figures = 0, belowAlone = 0, shorts = 0, shortFigures = 0;
        for (int seed = 1; seed <= 300; seed++)
        {
            var rng = new Random(seed);
            string[] tags = ["A", "B", "C"];
            var sections = new List<Section>();
            var courses = new List<Course>();
            for (int c = 0; c < 4; c++)
            {
                var covering = tags.Where(_ => rng.Next(3) > 0).ToArray();
                courses.Add(Crs($"X{c}", Lecture));
                for (int k = 0; k < 2 + rng.Next(3); k++)
                {
                    int start = 9 + rng.Next(3);
                    sections.Add(S($"X{c}", $"{k}", Lecture, At(rng.Next(2), start, start + 1), rng.Next(12) == 0 ? null : 2 + rng.Next(9), covering));
                }
            }
            var inputs = In(sections, courses.ToArray());
            var watches = tags.Select(t => W(t, 1 + rng.Next(8))).ToArray();
            foreach (var h in SeatCheck.MostHostedWithOthers(inputs, watches))
            {
                if (h is not { Hosted: { } most, Status: SeatStatus.Counted }) continue;
                if (h.WithOthers is null && h.OthersShort is null) continue;
                // Watches not linked to this one don't change the figure, but could make the whole program unanswerable.
                var linked = watches.Where(w => w.TagId == h.WatchId || Linked(inputs, h.WatchId, w.TagId)).ToList();
                double? whole = Whole(inputs, linked, h.WatchId);
                if (h.OthersShort is not null)
                {
                    shorts++;
                    Assert.Null(whole);
                    double? least = Whole(inputs, linked, h.WatchId, fewestUnseated: true);
                    if (h.WithOthers is not { } figure) { Assert.Null(least); continue; }   // no other can seat anyone
                    whole = Whole(inputs, linked, h.WatchId, mayLeave: least!.Value + 1e-7);
                    Assert.Equal((int)Math.Floor(whole!.Value + 1e-5), figure);
                    if (figure > 0 && figure < most) shortFigures++;
                    continue;
                }
                Assert.NotNull(whole);
                Assert.Equal((int)Math.Floor(whole.Value + 1e-6), h.WithOthers);
                figures++;
                if (h.WithOthers < most) belowAlone++;
            }
        }
        Assert.True(figures > 50 && belowAlone > 20 && shorts > 20 && shortFigures > 20,
            $"{figures} figures, {belowAlone} below alone, {shorts} short, {shortFigures} of them between none and alone");
    }

    /// <summary>Whether two of the watches A, B and C share a capped section, directly or through the third.</summary>
    private static bool Linked(AccessInputs inputs, string a, string b)
    {
        bool Shares(string x, string y) =>
            inputs.Sections.Any(s => s.Capacity.HasValue && W(x, null).Covers(s) && W(y, null).Covers(s));
        string third = new[] { "A", "B", "C" }.Single(t => t != a && t != b);
        return a != b && (Shares(a, b) || (Shares(a, third) && Shares(third, b)));
    }

    /// <summary>
    /// The most students of one watch with the others all seated, every slate written out; null when the others can't be.
    /// With <paramref name="mayLeave"/> the others may leave that many unseated in all. With <paramref name="fewestUnseated"/>
    /// the answer is instead the fewest they must leave unseated (null when none of them has a slate). In both, a watch with
    /// no slate is left out.
    /// </summary>
    private static double? Whole(AccessInputs inputs, IReadOnlyList<AccessWatch> watches, string maximise, double? mayLeave = null,
        bool fewestUnseated = false)
    {
        bool mayBeShort = fewestUnseated || mayLeave is not null;
        var unseated = new List<int>();
        var lp = new LpModel();
        var through = inputs.Sections.Where(s => s.Capacity.HasValue).ToDictionary(s => s.Id, _ => new List<int>());
        foreach (var w in watches)
        {
            var columns = new List<int>();
            foreach (var slate in WatchSearch.Of(inputs, w).Search.List(20001))
            {
                int c = lp.AddColumn(w.TagId == maximise && !fewestUnseated ? -1 : 0, 0, double.PositiveInfinity);
                columns.Add(c);
                foreach (var s in slate) if (through.TryGetValue(s.Id, out var list)) list.Add(c);
            }
            if (w.TagId == maximise) continue;
            if (columns.Count == 0 && mayBeShort) continue;
            if (columns.Count == 0) return null;
            if (mayBeShort)
            {
                unseated.Add(lp.AddColumn(fewestUnseated ? 1 : 0, 0, double.PositiveInfinity));
                columns.Add(unseated[^1]);
            }
            lp.AddRow(w.Students!.Value, w.Students.Value, columns.Select(c => (c, 1.0)));
        }
        foreach (var s in inputs.Sections)
            if (s.Capacity is { } cap && through[s.Id].Count > 0) lp.AddRow(double.NegativeInfinity, cap, through[s.Id].Select(c => (c, 1.0)));
        if (mayBeShort && unseated.Count == 0) return null;
        if (mayLeave is { } leave) lp.AddRow(double.NegativeInfinity, leave, unseated.Select(c => (c, 1.0)));
        var solution = SeatSolver.Solve(lp, maximize: false);
        return !solution!.Optimal ? null : fewestUnseated ? solution.Objective : -solution.Objective;
    }

    /// <summary>The words: both figures, the red note, the watches named in its hover; plain text loses the colour.</summary>
    [Fact]
    public void TheWords()
    {
        static HealthPhrase P(WatchHosted h) => AccessText.HostedPhrase(h, false, id => $"{id}-Y1")!;
        var alone = new WatchHosted("A", 1470, SeatStatus.Counted, false);

        Assert.Equal("1,470 students", P(alone).Text);
        Assert.Equal("1,470 (410) students", P(alone with { WithOthers = 410 }).Text);
        Assert.Equal("1,470 students can enroll in all of the courses in this watch, with each section at or below capacity. " +
            "This figure does not take into account registration in courses shared with other watches.\n\n" +
            "(410) 410 students can enroll in all of the courses in this watch, with each section at or below capacity. " +
            "This figure allows for registration in courses shared with other watches, allowing them to meet their minimums.",
            P(alone with { WithOthers = 410 }).Tip);
        Assert.Equal("1 (0) student", P(alone with { Hosted = 1, WithOthers = 0 }).Text);

        var over = AccessText.HostedPhrase(alone with { WithOthers = 410 }, false, id => id, overagePercent: 10)!;
        Assert.DoesNotContain("at or below capacity", over.Tip);
        Assert.Equal(3, over.Tip!.Split("with each section at most 10% over capacity.").Length);

        var note = P(alone with { OthersShort = ["B"] });
        Assert.Equal("1,470 students {AccessMarkAttention}(note){/}", note.Text);
        Assert.Equal("1,470 students (note)", AccessText.Plain(note.Text));
        Assert.Contains("B-Y1 shares courses with this watch and isn't meeting its minimum yet", note.Tip);
        var both = P(alone with { WithOthers = 410, OthersShort = ["B"] });
        Assert.Equal("1,470 (410) students (note)", AccessText.Plain(both.Text));
        Assert.Contains("shared with other watches, with those watches as close to their minimums as they can get.\n\nNote: B-Y1", both.Tip);
        Assert.Contains("B-Y1 and C-Y1 share courses", P(alone with { OthersShort = ["C", "B"] }).Tip);
    }

    /// <summary>With a Registration Goal each figure is set against it, red when below it (Greg, 2026-12-27).</summary>
    [Fact]
    public void TheWords_AgainstTheGoal()
    {
        static HealthPhrase P(WatchHosted h, int goal) => AccessText.HostedPhrase(h, false, id => $"{id}-Y1", goal: goal)!;
        var alone = new WatchHosted("A", 400, SeatStatus.Counted, false);
        var both = alone with { WithOthers = 325 };

        Assert.Equal("{AccessMarkAttention}400/450{/} ({AccessMarkAttention}325/450{/}) students", P(both, 450).Text);
        Assert.Equal("400/450 (325/450) students", AccessText.Plain(P(both, 450).Text));
        Assert.Equal("400/350 ({AccessMarkAttention}325/350{/}) students", P(both, 350).Text);
        Assert.Equal("400/325 (325/325) students", P(both, 325).Text);   // met exactly: not red
        Assert.Equal("400/400 students", P(alone, 400).Text);
        Assert.Equal("{AccessMarkAttention}400/1,450{/} students {AccessMarkAttention}(note){/}", P(alone with { OthersShort = ["B"] }, 1450).Text);
        Assert.EndsWith("This watch's Registration Goal is 450 students. A figure below it is red.", P(both, 450).Tip);
    }
}
