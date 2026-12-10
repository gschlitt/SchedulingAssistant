using TermPoint.Models;
using TermPoint.Services.Access;
using TermPoint.Services.Access.Guidance;
using Xunit;
using static TermPoint.Tests.AccessTestKit;
using static TermPoint.Tests.GuidanceKit;

namespace TermPoint.Tests;

/// <summary>
/// The starting-facts step of the access guidance engine: the shared slate search with freed sections, the deep
/// fewest-moves search (checked against the 1.2.5 search where both apply), a watch's facts, harm between facts,
/// a watch's problems and when they are fixed, and where a route starts and stands.
/// </summary>
public sealed class GuidanceFactsTests
{
    private static readonly AccessWatch W1 = Watch("W1");
    private static readonly AccessWatch W2 = Watch("W2");
    private static readonly AccessWatch W3 = Watch("W3");

    /// <summary>A section tagged with the comma-separated tags (W1 unless said), at an optional campus.</summary>
    private static Section S(string course, string code, string type, IEnumerable<SectionDaySchedule>? meetings,
        string tags = "W1", string? campus = null) =>
        Sec(course, code, type, meetings, campus, tags.Length == 0 ? [] : tags.Split(','));

    /// <summary>A section of a one-component course, tagged W1 unless said.</summary>
    private static Section L(string course, IEnumerable<SectionDaySchedule>? meetings, string tags = "W1", string? campus = null) =>
        S(course, "1", Lecture, meetings, tags, campus);

    /// <summary>The grouped, searchable watch.</summary>
    private static WatchSearch Search(AccessInputs inputs, AccessWatch? watch = null) => WatchSearch.Of(inputs, watch ?? W1);

    /// <summary>The ids of a watch search's sections with the given course and code, in the one-component form "COURSE 1".</summary>
    private static string Id(string course) => course + " 1";

    /// <summary>
    /// A timetable of <paramref name="pairs"/> pairs of one-section courses that clash with each other (pair i is
    /// courses PAi and PBi, at the same time; the first <paramref name="resolved"/> pairs have PBi moved clear).
    /// </summary>
    private static AccessInputs Pairs(int pairs, int resolved = 0, bool extraNoTime = false)
    {
        var sections = new List<Section>();
        for (int i = 0; i < pairs; i++)
        {
            int day = i % 5;
            double hour = 8 + (i / 5) * 2;
            sections.Add(L($"PA{i} 101", At(day, hour, hour + 1)));
            sections.Add(L($"PB{i} 101", i < resolved ? At(day, 14 + i, 15 + i) : At(day, hour, hour + 1)));
        }
        if (extraNoTime) sections.Add(L("NT 101", null));
        return Simple(sections);
    }

    // ---- SlateSearch.WithFreed ----

    /// <summary>Two freed sections together clear both conflicts that one alone leaves.</summary>
    [Fact]
    public void WithFreed_TwoSectionsFreedTogether_ClearBothConflicts()
    {
        var ws = Search(Pairs(2));
        var a = ws.Find(Id("PA0 101"))!;
        var c = ws.Find(Id("PA1 101"))!;
        Assert.False(ws.Search.Exists());
        Assert.False(ws.Search.WithFreed([a]).Exists());
        Assert.False(ws.Search.WithFreed([c]).Exists());
        Assert.True(ws.Search.WithFreed([a, c]).Exists());
        Assert.True(ws.Search.WithFreed([a]).WithFreed([c]).Exists());
        Assert.False(ws.Search.Exists());
    }

    /// <summary>A freed section's time conflicts are set aside, but the campus rule still applies to it.</summary>
    [Fact]
    public void WithFreed_AFreedSectionStillObeysTheCampusRule()
    {
        var inputs = Simple([
            L("AA 101", At(0, 9, 10), campus: "Abbotsford"),
            L("BB 101", At(0, 9, 10), campus: "Chilliwack"),
        ]);
        var ws = Search(inputs);
        var aa = ws.Find(Id("AA 101"))!;

        Assert.False(ws.Search.Exists());
        Assert.False(ws.Search.WithFreed([aa]).Exists());
        Assert.True(ws.Search.WithFreed([aa]).WithCampusRule(false).Exists());
        Assert.True(ws.Search.WithCampusRule(false).WithFreed([aa]).Exists());
    }

    /// <summary>Freeing nothing, or only what is already freed or not a candidate, returns the same search.</summary>
    [Fact]
    public void WithFreed_FreeingNothingNew_ReturnsTheSameSearch()
    {
        var ws = Search(Pairs(1));
        var a = ws.Find(Id("PA0 101"))!;
        var stranger = L("ZZ 101", At(0, 9, 10));

        Assert.Same(ws.Search, ws.Search.WithFreed([]));
        Assert.Same(ws.Search, ws.Search.WithFreed([stranger]));
        var freed = ws.Search.WithFreed([a]);
        Assert.NotSame(ws.Search, freed);
        Assert.Same(freed, freed.WithFreed([a]));
        Assert.Equal(ws.Search.Exists(), ws.Search.WithFreed([]).Exists());
    }

    /// <summary>The group count and the search over a subset of groups.</summary>
    [Fact]
    public void ExistsForGroups_JudgesOnlyTheGivenGroups()
    {
        var ws = Search(Pairs(2));
        Assert.Equal(4, ws.Search.GroupCount);
        Assert.True(ws.Search.ExistsForGroups([]));
        Assert.True(ws.Search.ExistsForGroups([0]));
        Assert.True(ws.Search.ExistsForGroups([0, 1]));
        Assert.False(ws.Search.ExistsForGroups([0, 2]));
        Assert.False(ws.Search.ExistsForGroups([0, 1, 2]));
    }

    // ---- DeepFewestMoves ----

    /// <summary>A watch that already has a full slate needs no moves and has one empty plan.</summary>
    [Fact]
    public void Deep_AFullSlate_IsZeroMovesAndOneEmptyPlan()
    {
        var ws = Search(Pairs(2, resolved: 2));
        var (moves, plans) = DeepFewestMoves.Find(ws.Groups, ws.Search, 5, 200);
        Assert.Equal(0, moves);
        Assert.Empty(Assert.Single(plans));
    }

    /// <summary>One clash pair: one move, either section.</summary>
    [Fact]
    public void Deep_OneClashPair_NeedsOneMoveEitherSection()
    {
        var ws = Search(Pairs(1));
        var (moves, plans) = DeepFewestMoves.Find(ws.Groups, ws.Search, 5, 200);
        Assert.Equal(1, moves);
        Assert.Equal(2, plans.Count);
        Assert.Contains(plans, p => p.SequenceEqual([Id("PA0 101")]));
        Assert.Contains(plans, p => p.SequenceEqual([Id("PB0 101")]));
    }

    /// <summary>Two separate pairs: two moves, four combinations; three pairs: three moves, eight combinations.</summary>
    [Theory]
    [InlineData(2, 2, 4)]
    [InlineData(3, 3, 8)]
    public void Deep_SeparatePairs_NeedOneMovePerPair(int pairs, int expectedMoves, int expectedPlans)
    {
        var ws = Search(Pairs(pairs));
        var (moves, plans) = DeepFewestMoves.Find(ws.Groups, ws.Search, 5, 200);
        Assert.Equal(expectedMoves, moves);
        Assert.Equal(expectedPlans, plans.Count);
        Assert.All(plans, p =>
        {
            Assert.Equal(pairs, p.Count);
            Assert.Equal(p.Order(StringComparer.Ordinal), p);
            for (int i = 0; i < pairs; i++)
                Assert.Single(p, id => id == Id($"PA{i} 101") || id == Id($"PB{i} 101"));
        });
        Assert.Equal(plans.Count, plans.Select(p => string.Join(",", p)).Distinct().Count());
    }

    /// <summary>The limit stops the search: four pairs need four moves, so a limit of three finds nothing.</summary>
    [Fact]
    public void Deep_OverTheLimit_IsNull()
    {
        var ws = Search(Pairs(4));
        var over = DeepFewestMoves.Find(ws.Groups, ws.Search, 3, 200);
        Assert.Null(over.Moves);
        Assert.Empty(over.Plans);
        Assert.Equal(4, DeepFewestMoves.Find(ws.Groups, ws.Search, 4, 200).Moves);
    }

    /// <summary>The plan cap stops collecting plans.</summary>
    [Fact]
    public void Deep_MaxPlans_CapsThePlans()
    {
        var ws = Search(Pairs(3));
        var (moves, plans) = DeepFewestMoves.Find(ws.Groups, ws.Search, 5, 3);
        Assert.Equal(3, moves);
        Assert.Equal(3, plans.Count);
    }

    /// <summary>When the campus rule is to blame, no move can help: a move changes a time, never a campus.</summary>
    [Fact]
    public void Deep_TheCampusRuleToBlame_IsNull()
    {
        var inputs = Simple([
            L("AA 101", At(0, 9, 10), campus: "Abbotsford"),
            L("BB 101", At(1, 9, 10), campus: "Chilliwack"),
        ]);
        var ws = Search(inputs);
        var result = DeepFewestMoves.Find(ws.Groups, ws.Search, 5, 200);
        Assert.Null(result.Moves);
        Assert.Empty(result.Plans);
    }

    /// <summary>A section with no time is never in a plan.</summary>
    [Fact]
    public void Deep_ASectionWithNoTime_IsNeverInAPlan()
    {
        var ws = Search(Pairs(2, extraNoTime: true));
        var (moves, plans) = DeepFewestMoves.Find(ws.Groups, ws.Search, 5, 200);
        Assert.Equal(2, moves);
        Assert.Equal(4, plans.Count);
        Assert.All(plans, p => Assert.DoesNotContain(Id("NT 101"), p));
    }

    /// <summary>More courses than a 64-bit mask can number (the analyzer allows only 30) are refused.</summary>
    [Fact]
    public void Deep_MoreThan62Courses_IsRefused()
    {
        var groups = new ComponentGroup[63];
        for (int i = 0; i < 63; i++)
            groups[i] = new ComponentGroup($"X{i}", null, [L($"X{i} 101", At(0, 9, 10))], new HashSet<string>());
        Assert.Throws<ArgumentException>(() => DeepFewestMoves.Find(groups, new SlateSearch(groups, true), 1, 1));
    }

    /// <summary>
    /// Builds a seeded random timetable: 3 to 6 courses, single or Lecture + Lab, 1 to 3 sections per group, one
    /// meeting each on Monday to Wednesday between 9:00 and 12:00 of 1 or 2 hours, about one in ten with none.
    /// </summary>
    private static AccessInputs RandomTimetable(int seed)
    {
        var rng = new Random(seed);
        var sections = new List<Section>();
        var courses = new List<Course>();
        int courseCount = rng.Next(3, 7);
        for (int c = 0; c < courseCount; c++)
        {
            string code = $"C{c} 101";
            bool twoComponents = rng.Next(2) == 0;
            courses.Add(twoComponents ? Crs(code, Lecture, Lab) : Crs(code, Lecture));
            foreach (var type in twoComponents ? new[] { Lecture, Lab } : new[] { Lecture })
            {
                int count = rng.Next(1, 4);
                for (int k = 1; k <= count; k++)
                {
                    SectionDaySchedule[]? meetings = null;
                    if (rng.Next(10) != 0)
                    {
                        int hours = rng.Next(1, 3);
                        double start = 9 + rng.Next(0, (3 - hours) * 2 + 1) * 0.5;
                        meetings = At(rng.Next(3), start, start + hours);
                    }
                    sections.Add(S(code, (type == Lecture ? "L" : "B") + k, type, meetings));
                }
            }
        }
        return Inputs(sections, courses);
    }

    /// <summary>
    /// The deep search agrees with the 1.2.5 search wherever that one answers: one move is one, two is two, and "more
    /// than two" is none or at least three.
    /// </summary>
    [Fact]
    public void Deep_AgreesWith125_OnRandomTimetables()
    {
        var multi = Watch("W1", multiCampus: true);
        int ones = 0, twos = 0, more = 0, full = 0;
        for (int seed = 1; seed <= 300; seed++)
        {
            var ws = Search(RandomTimetable(seed), multi);
            Assert.True(ws.Status == WatchStatus.Checked, $"seed {seed}: not checked ({ws.Status})");
            if (ws.Search.Exists()) { full++; continue; }
            var old = FewestMoves.Find(ws.Groups, ws.Search, null).MovesNeeded;
            var deep = DeepFewestMoves.Find(ws.Groups, ws.Search, WatchFacts.MaxMoves, 1).Moves;
            switch (old)
            {
                case 1: ones++; Assert.True(deep == 1, $"seed {seed}: 1.2.5 says 1, deep says {deep}"); break;
                case 2: twos++; Assert.True(deep == 2, $"seed {seed}: 1.2.5 says 2, deep says {deep}"); break;
                default: more++; Assert.True(deep is null or >= 3, $"seed {seed}: 1.2.5 says {old}, deep says {deep}"); break;
            }
        }
        Assert.True(ones > 0 && twos > 0, $"The seeds exercised too little: {ones} one-move, {twos} two-move, {more} more, {full} full.");
    }

    // ---- WatchFacts ----

    /// <summary>A watch of more than 30 courses is not checked: too large, nothing else claimed.</summary>
    [Fact]
    public void Facts_TooLarge()
    {
        var inputs = Simple(Enumerable.Range(0, 31).Select(i => L($"X{i:D2} 101", At(i % 5, 9, 10))).ToList());
        var facts = WatchFacts.Of(inputs, W1);
        Assert.Equal(WatchStatus.TooLarge, facts.Status);
        AssertNotChecked(facts);
        Assert.Equal("W1", facts.WatchId);
    }

    /// <summary>A course with a missing component makes the watch incomplete.</summary>
    [Fact]
    public void Facts_Incomplete_ACourseWithNoLab()
    {
        var inputs = Inputs([S("BIOL 101", "L1", Lecture, At(0, 9, 10))], [Crs("BIOL 101", Lecture, Lab)]);
        var facts = WatchFacts.Of(inputs, W1);
        Assert.Equal(WatchStatus.Incomplete, facts.Status);
        AssertNotChecked(facts);
    }

    /// <summary>A watch that covers nothing has no groups.</summary>
    [Fact]
    public void Facts_NoGroups_NothingCovered()
    {
        var facts = WatchFacts.Of(Simple([L("AA 101", At(0, 9, 10))]), Watch("NOPE"));
        Assert.Equal(WatchStatus.NoGroups, facts.Status);
        AssertNotChecked(facts);
    }

    /// <summary>Facts that are not checked claim nothing.</summary>
    private static void AssertNotChecked(WatchFacts facts)
    {
        Assert.False(facts.HasFullSlate);
        Assert.Empty(facts.StrandedIds);
        Assert.Null(facts.MovesNeeded);
        Assert.Empty(facts.EveryFixStrandedIds);
        Assert.Empty(facts.Narrowings);
    }

    /// <summary>With a full slate: the sections in no full slate are stranded, and no moves are needed.</summary>
    [Fact]
    public void Facts_AFullSlate_NamesTheStrandedSections()
    {
        var inputs = Simple([
            L("AA 101", At(0, 9, 10)),
            S("BB 101", "1", Lecture, At(1, 9, 10)),
            S("BB 101", "2", Lecture, At(0, 9, 10)),
        ]);
        var facts = WatchFacts.Of(inputs, W1);
        Assert.Equal(WatchStatus.Checked, facts.Status);
        Assert.True(facts.HasFullSlate);
        SameIds(facts.StrandedIds, "BB 101 2");
        Assert.Equal(0, facts.MovesNeeded);
        Assert.Empty(facts.EveryFixStrandedIds);
        Assert.Empty(facts.Narrowings);
    }

    /// <summary>A section stranded only by the campus rule counts as stranded (the same definition as the section cards).</summary>
    [Fact]
    public void Facts_AFullSlate_CampusStrandingCounts()
    {
        var inputs = Simple([
            L("AA 101", At(0, 9, 10), campus: "Abbotsford"),
            S("BB 101", "1", Lecture, At(1, 9, 10), campus: "Abbotsford"),
            S("BB 101", "2", Lecture, At(2, 9, 10), campus: "Chilliwack"),
        ]);
        SameIds(WatchFacts.Of(inputs, W1).StrandedIds, "BB 101 2");
        Assert.Empty(WatchFacts.Of(inputs, Watch("W1", multiCampus: true)).StrandedIds);
    }

    /// <summary>
    /// Without a full slate: the moves needed, and the sections stranded whichever fewest-move plan is applied
    /// (case 6's timetable).
    /// </summary>
    [Fact]
    public void Facts_NoFullSlate_MovesAndEveryFixStranding()
    {
        var facts = WatchFacts.Of(Case6Inputs(), W1);
        Assert.False(facts.HasFullSlate);
        Assert.Equal(1, facts.MovesNeeded);
        Assert.Empty(facts.StrandedIds);
        SameIds(facts.EveryFixStrandedIds, "CHEM 120 CL1");
    }

    /// <summary>The facts with a section freed judge the watch as if it had moved.</summary>
    [Fact]
    public void Facts_WithASectionFreed_JudgesTheWatchAsIfItMoved()
    {
        var inputs = Pairs(1);
        Assert.Equal(1, WatchFacts.Of(inputs, W1).MovesNeeded);
        var freed = WatchFacts.Of(inputs, W1, null, [Id("PA0 101")]);
        Assert.True(freed.HasFullSlate);
        Assert.Equal(0, freed.MovesNeeded);
        Assert.Equal(1, WatchFacts.Of(inputs, W1, null, ["no such section"]).MovesNeeded);
    }

    /// <summary>Case 6's timetable: ARTS and BUSN clash, and the lecture strands lab CL1 whichever of them moves.</summary>
    private static AccessInputs Case6Inputs(int lectureDay = 1, double lectureStart = 9) => Inputs(
    [
        S("ARTS 101", "101", Lecture, At(0, 9, 10)), S("BUSN 101", "101", Lecture, At(0, 9, 10)),
        S("CHEM 120", "C1", Lecture, At(lectureDay, lectureStart, lectureStart + 1)),
        S("CHEM 120", "CL1", Lab, At(1, 9, 11)), S("CHEM 120", "CL2", Lab, At(2, 9, 11)),
        S("CHEM 120", "CL3", Lab, At(3, 9, 11)),
    ], [Crs("CHEM 120", Lecture, Lab), Crs("ARTS 101", Lecture), Crs("BUSN 101", Lecture)]);

    // ---- WatchHarm on hand-made facts ----

    private static IReadOnlySet<string> Set(IEnumerable<string>? ids) => new HashSet<string>(ids ?? [], StringComparer.Ordinal);

    /// <summary>Facts of a watch with a full slate.</summary>
    private static WatchFacts Full(string[]? stranded = null, params NarrowingFinding[] narrowings) =>
        new("W1", WatchStatus.Checked, true, Set(stranded), 0, Set(null), narrowings);

    /// <summary>Facts of a watch with no full slate.</summary>
    private static WatchFacts NoSlate(int? moves, string[]? everyFix = null) =>
        new("W1", WatchStatus.Checked, false, Set(null), moves, Set(everyFix), []);

    /// <summary>Facts that were not checked.</summary>
    private static WatchFacts Unchecked(WatchStatus status = WatchStatus.Incomplete) =>
        new("W1", status, false, Set(null), null, Set(null), []);

    /// <summary>A narrowing finding for the lecture part against the lab part of one course.</summary>
    private static NarrowingFinding Finding(double shortfall, string partCourse = "CIVL 311") =>
        new(new PartKey(partCourse, Lecture), new PartKey(partCourse, Lab), 2, 6, 6, [partCourse + " 101"], [], [], shortfall);

    /// <summary>Full slate then none: only NoFullSlate, whatever else is true.</summary>
    [Fact]
    public void Harm_FullThenNone_IsOnlyNoFullSlate()
    {
        var harms = WatchHarm.Since(Full(["A"]), NoSlate(2, ["B", "C"]));
        var harm = Assert.Single(harms);
        Assert.Equal(HarmKind.NoFullSlate, harm.Kind);
        Assert.Equal("W1", harm.WatchId);
        Assert.Empty(harm.SectionIds);
    }

    /// <summary>No full slate then one: sections stranded now are new unless every fix stranded them from the start.</summary>
    [Fact]
    public void Harm_NoneThenFull_IsStrandedMinusEveryFixStranded()
    {
        var start = NoSlate(1, ["L1"]);
        var harms = WatchHarm.Since(start, Full(["L2", "L1", "L3"]));
        var harm = Assert.Single(harms);
        Assert.Equal(HarmKind.Stranded, harm.Kind);
        Assert.Equal(["L2", "L3"], harm.SectionIds);
        Assert.Empty(WatchHarm.Since(start, Full(["L1"])));
        Assert.Empty(WatchHarm.Since(start, Full()));
    }

    /// <summary>Both full: sections stranded now and not at the start.</summary>
    [Fact]
    public void Harm_BothFull_IsNewlyStranded()
    {
        var harm = Assert.Single(WatchHarm.Since(Full(["L1"]), Full(["L1", "L2"])));
        Assert.Equal(HarmKind.Stranded, harm.Kind);
        Assert.Equal(["L2"], harm.SectionIds);
        Assert.Empty(WatchHarm.Since(Full(["L1"]), Full(["L1"])));
        Assert.Empty(WatchHarm.Since(Full(["L1", "L2"]), Full(["L1"])));
    }

    /// <summary>A narrowing that is new, or deeper than at the start, is harm; an equal or lesser one is not.</summary>
    [Fact]
    public void Harm_BothFull_ADeeperNarrowingIsHarmAnEqualOneIsNot()
    {
        var shallow = Finding(0.25);
        var deep = Finding(0.5);

        var newlyNarrow = Assert.Single(WatchHarm.Since(Full(), Full(null, shallow)));
        Assert.Equal(HarmKind.Narrowing, newlyNarrow.Kind);
        Assert.Same(shallow, newlyNarrow.Narrowing);
        Assert.Equal(shallow.SectionIds, newlyNarrow.SectionIds);

        var deeper = Assert.Single(WatchHarm.Since(Full(null, shallow), Full(null, deep)));
        Assert.Same(deep, deeper.Narrowing);
        Assert.Empty(WatchHarm.Since(Full(null, shallow), Full(null, Finding(0.25))));
        Assert.Empty(WatchHarm.Since(Full(null, shallow), Full(null, Finding(0.25 + 1e-12))));
        Assert.Empty(WatchHarm.Since(Full(null, deep), Full(null, shallow)));
        Assert.Single(WatchHarm.Since(Full(null, shallow), Full(null, shallow, Finding(0.1, "OTHR 200"))));
    }

    /// <summary>Neither full: more moves (or unknown moves) is MoreMoves; the same moves with more every-fix stranding is EveryFixStranded.</summary>
    [Fact]
    public void Harm_NeitherFull_MoreMovesOrMoreEveryFixStranding()
    {
        var more = Assert.Single(WatchHarm.Since(NoSlate(1), NoSlate(2)));
        Assert.Equal(HarmKind.MoreMoves, more.Kind);
        Assert.Equal(1, more.MovesWas);
        Assert.Equal(2, more.MovesNow);

        var unknown = Assert.Single(WatchHarm.Since(NoSlate(2), NoSlate(null)));
        Assert.Equal(HarmKind.MoreMoves, unknown.Kind);
        Assert.Equal(2, unknown.MovesWas);
        Assert.Null(unknown.MovesNow);

        var stranded = Assert.Single(WatchHarm.Since(NoSlate(1, ["A"]), NoSlate(1, ["B", "A", "C"])));
        Assert.Equal(HarmKind.EveryFixStranded, stranded.Kind);
        Assert.Equal(["B", "C"], stranded.SectionIds);

        Assert.Empty(WatchHarm.Since(NoSlate(2, ["A"]), NoSlate(1, ["A"])));
        Assert.Empty(WatchHarm.Since(NoSlate(1, ["A"]), NoSlate(1)));
    }

    /// <summary>With no known moves at the start there is nothing to compare with.</summary>
    [Fact]
    public void Harm_NeitherFull_AStartWithUnknownMovesHasNoBaseline()
    {
        Assert.Empty(WatchHarm.Since(NoSlate(null), NoSlate(null, ["A"])));
        Assert.Empty(WatchHarm.Since(NoSlate(null), NoSlate(3)));
    }

    /// <summary>Facts that were not checked are never compared: no harm, in either position.</summary>
    [Fact]
    public void Harm_NotCheckedFacts_AreNeverCompared()
    {
        Assert.Empty(WatchHarm.Since(Unchecked(), Full(["A"])));
        Assert.Empty(WatchHarm.Since(Full(), Unchecked(WatchStatus.TooLarge)));
        Assert.Empty(WatchHarm.New(Full(), Unchecked(), Full(["A"])));
        Assert.Empty(WatchHarm.New(Full(), Full(), Unchecked(WatchStatus.NoGroups)));
        Assert.Empty(WatchHarm.New(Unchecked(), Full(), Full(["A"])));
    }

    /// <summary>Worse still: harm the timetable already has is not the spot's, but making it deeper is.</summary>
    [Fact]
    public void HarmNew_WorseStill_NamesOnlyWhatTheSpotAdds()
    {
        var added = Assert.Single(WatchHarm.New(Full(), Full(["L1"]), Full(["L1", "L2"])));
        Assert.Equal(HarmKind.Stranded, added.Kind);
        Assert.Equal(["L2"], added.SectionIds);
        Assert.Empty(WatchHarm.New(Full(), Full(["L1", "L2"]), Full(["L1"])));
        Assert.Empty(WatchHarm.New(Full(), Full(["L1"]), Full(["L1"])));
        Assert.Empty(WatchHarm.New(Full(), Full(), Full()));
    }

    /// <summary>NoFullSlate is the spot's only when the timetable still has a full slate.</summary>
    [Fact]
    public void HarmNew_NoFullSlate_IsNotRepeated()
    {
        var added = Assert.Single(WatchHarm.New(Full(), Full(["L1"]), NoSlate(1)));
        Assert.Equal(HarmKind.NoFullSlate, added.Kind);
        Assert.Empty(WatchHarm.New(Full(), NoSlate(1), NoSlate(1)));
    }

    /// <summary>Start full, now and spot without a full slate: a spot needing more moves is harm (principle 12).</summary>
    [Fact]
    public void HarmNew_StartFullNowAndSpotNotFull_MoreMovesIsHarm()
    {
        var more = Assert.Single(WatchHarm.New(Full(), NoSlate(1), NoSlate(2)));
        Assert.Equal(HarmKind.MoreMoves, more.Kind);
        Assert.Equal(1, more.MovesWas);
        Assert.Equal(2, more.MovesNow);

        var impossible = Assert.Single(WatchHarm.New(Full(), NoSlate(1), NoSlate(null)));
        Assert.Equal(HarmKind.MoreMoves, impossible.Kind);
        Assert.Null(impossible.MovesNow);

        Assert.Empty(WatchHarm.New(Full(), NoSlate(2), NoSlate(1)));
        Assert.Empty(WatchHarm.New(Full(), NoSlate(1), NoSlate(1)));

        var stranded = Assert.Single(WatchHarm.New(Full(), NoSlate(1, ["A"]), NoSlate(1, ["A", "B"])));
        Assert.Equal(HarmKind.EveryFixStranded, stranded.Kind);
        Assert.Equal(["B"], stranded.SectionIds);
        Assert.Empty(WatchHarm.New(Full(), NoSlate(1, ["A", "B"]), NoSlate(1, ["A"])));
    }

    /// <summary>Start without a full slate: the spot's MoreMoves is judged against the moves the timetable already needs.</summary>
    [Fact]
    public void HarmNew_StartNotFull_MoreMovesIsJudgedAgainstNow()
    {
        var first = Assert.Single(WatchHarm.New(NoSlate(1), NoSlate(1), NoSlate(2)));
        Assert.Equal(HarmKind.MoreMoves, first.Kind);
        Assert.Equal(1, first.MovesWas);
        Assert.Equal(2, first.MovesNow);

        var further = Assert.Single(WatchHarm.New(NoSlate(1), NoSlate(2), NoSlate(3)));
        Assert.Equal(2, further.MovesWas);
        Assert.Equal(3, further.MovesNow);

        Assert.Empty(WatchHarm.New(NoSlate(1), NoSlate(2), NoSlate(2)));
        Assert.Empty(WatchHarm.New(NoSlate(1), NoSlate(null), NoSlate(null)));
        Assert.Single(WatchHarm.New(NoSlate(1), NoSlate(2), NoSlate(null)));
    }

    /// <summary>A spot's narrowing is harm when the timetable has none of that pair, or the spot's is deeper.</summary>
    [Fact]
    public void HarmNew_Narrowing_NewOrDeeperThanNow()
    {
        var shallow = Finding(0.25);
        var deep = Finding(0.5);
        Assert.Single(WatchHarm.New(Full(), Full(), Full(null, shallow)));
        Assert.Single(WatchHarm.New(Full(null, shallow), Full(null, shallow), Full(null, deep)));
        Assert.Single(WatchHarm.New(Full(), Full(null, shallow), Full(null, deep)));
        Assert.Empty(WatchHarm.New(Full(), Full(null, shallow), Full(null, shallow)));
        Assert.Empty(WatchHarm.New(Full(), Full(null, deep), Full(null, shallow)));
        Assert.Empty(WatchHarm.New(Full(null, shallow), Full(null, shallow), Full(null, Finding(0.25))));
    }

    // ---- RouteProblem.Declared and PlacementGrid ----

    /// <summary>A declared problem names the section and the meeting's day and start.</summary>
    [Fact]
    public void Declared_NamesTheSectionAndTheMeeting()
    {
        var section = L("AA 101", At(1, 9.5, 10.5));
        section.Schedule.Add(At(3, 13, 14)[0]);
        var problem = RouteProblem.Declared(section, 1);
        Assert.Equal(RouteProblemKind.Declared, problem.Kind);
        Assert.Null(problem.WatchId);
        Assert.Equal(["AA 101 1"], problem.SectionIds);
        Assert.Equal(["AA 101 1"], problem.Options);
        Assert.Equal(4, problem.Day);
        Assert.Equal(13 * 60, problem.StartMinutes);
        Assert.Throws<ArgumentOutOfRangeException>(() => RouteProblem.Declared(section, 2));
        Assert.Throws<ArgumentOutOfRangeException>(() => RouteProblem.Declared(section, -1));
    }

    /// <summary>The weekday grid is stored days 1 to 5 with the given start times.</summary>
    [Fact]
    public void Weekdays_AreDaysOneToFive()
    {
        var times = new List<LegalStartTime> { new() { BlockLength = 1, StartTimes = [480] } };
        var grid = PlacementGrid.Weekdays(times);
        Assert.Equal([1, 2, 3, 4, 5], grid.Days);
        Assert.Same(times, grid.LegalStartTimes);
    }

    // ---- WatchProblems ----

    /// <summary>Two separate clashes factor into two NoFullSlate problems, one per clash.</summary>
    [Fact]
    public void Problems_TwoSeparateClashes_AreTwoNoFullSlateProblems()
    {
        var problems = WatchProblems.Of(Pairs(2), W1);
        Assert.Equal(2, problems.Count);
        Assert.All(problems, p =>
        {
            Assert.Equal(RouteProblemKind.NoFullSlate, p.Kind);
            Assert.Equal("W1", p.WatchId);
            Assert.Equal(2, p.MovesNeeded);
        });
        SameIds(problems[0].Options, "PA0 101 1", "PB0 101 1");
        SameIds(problems[1].Options, "PA1 101 1", "PB1 101 1");
    }

    /// <summary>Tangled fixes (any two of three clashing sections) are one problem whose options are every section of any plan.</summary>
    [Fact]
    public void Problems_TangledFixes_AreOneNoFullSlateProblem()
    {
        var inputs = Simple([L("AA 101", At(0, 9, 10)), L("BB 101", At(0, 9, 10)), L("CC 101", At(0, 9, 10))]);
        var problem = Assert.Single(WatchProblems.Of(inputs, W1));
        Assert.Equal(RouteProblemKind.NoFullSlate, problem.Kind);
        Assert.Equal(2, problem.MovesNeeded);
        Assert.Empty(problem.SectionIds);
        SameIds(problem.Options, "AA 101 1", "BB 101 1", "CC 101 1");
    }

    /// <summary>More moves than the limit: one problem with no options and unknown moves.</summary>
    [Fact]
    public void Problems_MoreThanMaxMoves_IsOneProblemWithNoOptions()
    {
        var problem = Assert.Single(WatchProblems.Of(Pairs(WatchFacts.MaxMoves + 1), W1));
        Assert.Equal(RouteProblemKind.NoFullSlate, problem.Kind);
        Assert.Null(problem.MovesNeeded);
        Assert.Empty(problem.Options);
    }

    /// <summary>Case 6's timetable lists the clash, then the every-fix section on its own with its ways out.</summary>
    [Fact]
    public void Problems_EveryFixStranded_FollowsTheNoFullSlateProblems()
    {
        var problems = WatchProblems.Of(Case6Inputs(), W1);
        Assert.Equal([RouteProblemKind.NoFullSlate, RouteProblemKind.EveryFixStranded], problems.Select(p => p.Kind));
        SameIds(problems[0].Options, "ARTS 101 101", "BUSN 101 101");
        Assert.Equal(["CHEM 120 CL1"], problems[1].SectionIds);
        Assert.Equal("CHEM 120 CL1", problems[1].Options[0]);
        SameIds(problems[1].Options, "CHEM 120 CL1", "CHEM 120 C1");
    }

    /// <summary>With a full slate each stranded section is a problem; its options are the sections whose move would free it.</summary>
    [Fact]
    public void Problems_Stranded_OptionsAreTheSectionsWhoseMoveHelps()
    {
        var inputs = Simple([
            L("AA 101", At(0, 9, 10)),
            S("BB 101", "1", Lecture, At(1, 9, 10)),
            S("BB 101", "2", Lecture, At(0, 9, 10)),
        ]);
        var problem = Assert.Single(WatchProblems.Of(inputs, W1));
        Assert.Equal(RouteProblemKind.Stranded, problem.Kind);
        Assert.Equal(["BB 101 2"], problem.SectionIds);
        SameIds(problem.Options, "AA 101 1", "BB 101 2");
    }

    /// <summary>A section stranded by the campus rule has no options: moving changes a time, never a campus.</summary>
    [Fact]
    public void Problems_Stranded_TheCampusRuleToBlameHasNoOptions()
    {
        var inputs = Inputs(
        [
            S("BIOL 201", "B1", Lecture, At(0, 9, 10), campus: "Abbotsford"),
            S("BIOL 201", "BL1", Lab, At(1, 9, 11), campus: "Abbotsford"),
            S("BIOL 201", "BL2", Lab, At(0, 9, 11), campus: "Chilliwack"),
        ], [Crs("BIOL 201", Lecture, Lab)]);
        var problem = Assert.Single(WatchProblems.Of(inputs, W1));
        Assert.Equal(RouteProblemKind.Stranded, problem.Kind);
        Assert.Equal(["BIOL 201 BL2"], problem.SectionIds);
        Assert.Empty(problem.Options);
    }

    /// <summary>A watch that was not checked, or has no problem, has an empty list.</summary>
    [Fact]
    public void Problems_NothingToReport_IsEmpty()
    {
        Assert.Empty(WatchProblems.Of(Pairs(1, resolved: 1), W1));
        Assert.Empty(WatchProblems.Of(Pairs(1), Watch("NOPE")));
    }

    /// <summary>A declared problem is fixed once the section has no meeting at the ruled-out day and start (a missing section counts).</summary>
    [Fact]
    public void IsFixed_Declared()
    {
        var inputs = Simple([L("AA 101", At(0, 9, 10)), L("BB 101", At(1, 9, 10))]);
        var route = Declare(inputs, [W1], "AA 101 1");
        Assert.False(WatchProblems.IsFixed(route.Root, route, inputs));
        Assert.False(WatchProblems.IsFixed(route.Root, route, Simple([L("AA 101", At(0, 9, 10))])));
        Assert.True(WatchProblems.IsFixed(route.Root, route, Simple([L("AA 101", At(0, 9.5, 10.5))])));
        Assert.True(WatchProblems.IsFixed(route.Root, route, Simple([L("AA 101", At(1, 9, 10))])));
        Assert.True(WatchProblems.IsFixed(route.Root, route, Simple([L("BB 101", At(1, 9, 10))])));
    }

    /// <summary>A NoFullSlate problem is fixed when the watch has a full slate or needs fewer moves than when it was found.</summary>
    [Fact]
    public void IsFixed_NoFullSlate_FewerMovesIsFixed()
    {
        var two = Pairs(2);
        var problem = WatchProblems.Of(two, W1)[0];
        var route = FromProblem(two, [W1], problem);
        Assert.False(WatchProblems.IsFixed(problem, route, two));
        Assert.False(WatchProblems.IsFixed(problem, route, Pairs(3)));
        Assert.True(WatchProblems.IsFixed(problem, route, Pairs(2, resolved: 1)));
        Assert.True(WatchProblems.IsFixed(problem, route, Pairs(2, resolved: 2)));
    }

    /// <summary>A NoFullSlate problem whose moves were unknown is fixed once they are known.</summary>
    [Fact]
    public void IsFixed_NoFullSlate_UnknownMovesBecomingKnownIsFixed()
    {
        var many = Pairs(WatchFacts.MaxMoves + 1);
        var problem = Assert.Single(WatchProblems.Of(many, W1));
        var route = FromProblem(many, [W1], problem);
        Assert.False(WatchProblems.IsFixed(problem, route, many));
        Assert.True(WatchProblems.IsFixed(problem, route, Pairs(WatchFacts.MaxMoves + 1, resolved: 1)));
    }

    /// <summary>A stranded problem is fixed when the section is in a full slate again.</summary>
    [Fact]
    public void IsFixed_Stranded()
    {
        AccessInputs Timetable(int aaDay) => Simple([
            L("AA 101", At(aaDay, 9, 10)),
            S("BB 101", "1", Lecture, At(1, 9, 10)),
            S("BB 101", "2", Lecture, At(0, 9, 10)),
        ]);
        var start = Timetable(0);
        var problem = Assert.Single(WatchProblems.Of(start, W1));
        var route = FromProblem(start, [W1], problem);
        Assert.False(WatchProblems.IsFixed(problem, route, start));
        Assert.False(WatchProblems.IsFixed(problem, route, Timetable(0)));
        Assert.True(WatchProblems.IsFixed(problem, route, Timetable(2)));
    }

    /// <summary>An every-fix-stranded problem is fixed when every one of its sections is usable after a fix.</summary>
    [Fact]
    public void IsFixed_EveryFixStranded()
    {
        var start = Case6Inputs();
        var problem = Assert.Single(WatchProblems.Of(start, W1), p => p.Kind == RouteProblemKind.EveryFixStranded);
        var route = FromProblem(start, [W1], problem);
        Assert.False(WatchProblems.IsFixed(problem, route, start));
        Assert.True(WatchProblems.IsFixed(problem, route, Case6Inputs(lectureDay: 3, lectureStart: 13)));
    }

    /// <summary>A worse-than-start problem is fixed when the watch is no worse than at the start.</summary>
    [Fact]
    public void IsFixed_WorseThanStart()
    {
        var route = Declare(Term(), [W1, W2, W3], "ENGL 101 1");
        var worse = Term(histDay: 2);
        var problem = Assert.Single(RouteAnalysis.Of(route, worse).WorseProblems);
        Assert.Equal(RouteProblemKind.WorseThanStart, problem.Kind);
        Assert.False(WatchProblems.IsFixed(problem, route, worse));
        Assert.True(WatchProblems.IsFixed(problem, route, Term()));
    }

    /// <summary>Narrowed problems are not built yet.</summary>
    [Fact]
    public void IsFixed_Narrowed_IsNotBuiltYet()
    {
        var route = Declare(Term(), [W1], "ENGL 101 1");
        var narrowed = new RouteProblem(RouteProblemKind.Narrowed, "W1", ["ENGL 101 1"], []);
        Assert.Throws<NotImplementedException>(() => WatchProblems.IsFixed(narrowed, route, Term()));
    }

    // ---- RouteScope ----

    /// <summary>Sections whose data are equal in another copy of the timetable are not changed.</summary>
    [Fact]
    public void Scope_Changed_EqualCopiesAreUnchanged()
    {
        Assert.Empty(RouteScope.ChangedSectionIds(Term(), Term()));
        var same = Term();
        Assert.Empty(RouteScope.ChangedSectionIds(same, same));
    }

    /// <summary>Meetings, campus, permitted partners and presence are what change a section.</summary>
    [Fact]
    public void Scope_Changed_MeetingsCampusPermitsAndPresence()
    {
        AssertChanged(Term(histDay: 3), "HIST 101 1");
        AssertChanged(Term(englDay: 2, mathDay: 4), "ENGL 101 1", "MATH 101 1");

        var longer = Term();
        longer.Sections.Single(s => s.Id == "ENGL 101 1").Schedule[0].DurationMinutes += 30;
        AssertChanged(longer, "ENGL 101 1");

        var weekly = Term();
        weekly.Sections.Single(s => s.Id == "ENGL 101 1").Schedule[0].Frequency = "1,3";
        AssertChanged(weekly, "ENGL 101 1");

        var remote = Term();
        remote.Sections.Single(s => s.Id == "ENGL 101 1").Schedule[0].RoomTypeId = SectionDaySchedule.RemoteRoomTypeId;
        AssertChanged(remote, "ENGL 101 1");

        var campus = Term();
        campus.Sections.Single(s => s.Id == "ENGL 101 1").CampusId = "Abbotsford";
        AssertChanged(campus, "ENGL 101 1");

        var permit = Term();
        Permit(permit.Sections.Single(s => s.Id == "ENGL 101 1"), permit.Sections.Single(s => s.Id == "HIST 101 1"));
        AssertChanged(permit, "ENGL 101 1", "HIST 101 1");

        var removed = Inputs(Term().Sections.Where(s => s.Id != "PHYS 101 1").Select(CloneOf), Term().Sections.Select(s => Crs(s.CourseId!, Lecture)));
        AssertChanged(removed, "PHYS 101 1");
    }

    /// <summary>The ids of the changed sections, from the start timetable to <paramref name="now"/>, are exactly these.</summary>
    private static void AssertChanged(AccessInputs now, params string[] ids) =>
        SameIds(RouteScope.ChangedSectionIds(Term(), now), ids);

    /// <summary>A copy of a section that shares nothing mutable with it.</summary>
    private static Section CloneOf(Section s) => L(s.CourseId!, s.Schedule.Select(m => m.Clone()), string.Join(",", s.TagIds));

    // ---- RouteStart and RouteAnalysis ----

    /// <summary>
    /// A small timetable: ENGL (W1), HIST (W2 plus histTags) and GEOG (W2), MATH and PHYS (W3). By default no watch
    /// has a clash; HIST on Wednesday clashes with GEOG, MATH on Friday with PHYS. Every call builds new section objects.
    /// </summary>
    private static AccessInputs Term(int englDay = 0, int histDay = 1, int mathDay = 3, string histTags = "W2") => Simple([
        L("ENGL 101", At(englDay, 9, 10), "W1"),
        L("HIST 101", At(histDay, 9, 10), histTags),
        L("GEOG 101", At(2, 9, 10), "W2"),
        L("MATH 101", At(mathDay, 9, 10), "W3"),
        L("PHYS 101", At(4, 9, 10), "W3"),
    ]);

    /// <summary>A declared route starts with the watches covering the section, in the order the watches are on.</summary>
    [Fact]
    public void Route_Declared_StartsWithTheWatchesCoveringTheSection()
    {
        var inputs = Term(histTags: "W2,W1");
        var route = Declare(inputs, [W3, W1, W2], "ENGL 101 1");
        Assert.Equal([W1], route.StartedWith);
        Assert.Equal([W3, W1, W2], route.WatchesOn);

        var both = Declare(inputs, [W3, W2, W1], "HIST 101 1");
        Assert.Equal([W2, W1], both.StartedWith);
    }

    /// <summary>A watch problem starts with its watch and every watch covering one of its options.</summary>
    [Fact]
    public void Route_WatchProblem_StartsWithItsWatchAndTheWatchesOfItsOptions()
    {
        var inputs = Term(histDay: 2, histTags: "W2,W3");
        var problem = Assert.Single(WatchProblems.Of(inputs, W2));
        var route = FromProblem(inputs, [W1, W2, W3], problem);
        Assert.Equal([W2, W3], route.StartedWith);
        Assert.Same(problem, route.Root);
    }

    /// <summary>Tags the user ticked "check this too" join the route, even when they are not watches on.</summary>
    [Fact]
    public void Route_AlsoCheck_Joins()
    {
        var inputs = Term();
        var route = RouteStart.Begin(inputs, [W1, W2], RouteProblem.Declared(inputs.Sections[0], 0), Legal(), [W3, W1]);
        Assert.Equal([W1, W3], route.StartedWith);
        Assert.Equal([W1, W2], route.WatchesOn);
    }

    /// <summary>A route cannot begin from a section that is not in the timetable, or a watch it does not know.</summary>
    [Fact]
    public void Route_Begin_RefusesWhatItCannotFind()
    {
        var inputs = Term();
        var stranger = L("ZZ 101", At(0, 9, 10));
        Assert.Throws<ArgumentException>(() => RouteStart.Begin(inputs, [W1], RouteProblem.Declared(stranger, 0), Legal()));
        var unknownWatch = new RouteProblem(RouteProblemKind.NoFullSlate, "ZZ", [], []);
        Assert.Throws<ArgumentException>(() => RouteStart.Begin(inputs, [W1], unknownWatch, Legal()));
        Assert.Throws<ArgumentException>(() => RouteStart.Begin(inputs, [W1], unknownWatch, Legal(), [W2]));
        Assert.Equal([W2], RouteStart.Begin(inputs, [W1], new RouteProblem(RouteProblemKind.NoFullSlate, "W2", [], []), Legal(), [W2]).StartedWith);
    }

    /// <summary>The facts at the start are worked out once per watch and shared.</summary>
    [Fact]
    public void Route_FactsAtStart_AreWorkedOutOnce()
    {
        var route = Declare(Term(), [W1, W2], "ENGL 101 1");
        var first = route.FactsAtStart(W1);
        Assert.Same(first, route.FactsAtStart(W1));
        Assert.Same(first, route.FactsAtStart(Watch("W1")));
        Assert.NotSame(first, route.FactsAtStart(W2));
        Assert.True(first.HasFullSlate);
    }

    /// <summary>Where nothing changed, the root is not fixed and nothing is worse: the root is current.</summary>
    [Fact]
    public void Analysis_Unchanged_TheRootIsCurrent()
    {
        var route = Declare(Term(), [W1, W2, W3], "ENGL 101 1");
        var analysis = RouteAnalysis.Of(route, Term());
        Assert.Equal([W1], analysis.Checked);
        Assert.Empty(analysis.WorseThanStart);
        Assert.Empty(analysis.WorseProblems);
        Assert.False(analysis.RootFixed);
        Assert.Same(route.Root, analysis.Current);
        Assert.False(analysis.AtFinish);
    }

    /// <summary>A watch joins when one of its sections moves, and shows as worse when the move hurts it.</summary>
    [Fact]
    public void Analysis_AMovedSectionBringsItsWatchIn_AndItShowsAsWorse()
    {
        var route = Declare(Term(), [W1, W2, W3], "ENGL 101 1");
        var analysis = RouteAnalysis.Of(route, Term(histDay: 2));

        Assert.Equal([W1, W2], analysis.Checked);
        Assert.Equal(["W2"], analysis.WorseThanStart.Keys);
        HasKind(analysis.WorseThanStart["W2"], HarmKind.NoFullSlate, "W2");
        var problem = Assert.Single(analysis.WorseProblems);
        Assert.Equal(RouteProblemKind.WorseThanStart, problem.Kind);
        Assert.Equal("W2", problem.WatchId);
        Assert.Empty(problem.SectionIds);
        SameIds(problem.Options, "HIST 101 1", "GEOG 101 1");
        Assert.Same(problem, analysis.Current);
        Assert.False(analysis.RootFixed);
        Assert.False(analysis.AtFinish);
    }

    /// <summary>A move that does not hurt the watch it joins is no problem.</summary>
    [Fact]
    public void Analysis_AMoveThatHurtsNothing_JoinsButIsNotWorse()
    {
        var route = Declare(Term(), [W1, W2, W3], "ENGL 101 1");
        var analysis = RouteAnalysis.Of(route, Term(histDay: 3));
        Assert.Equal([W1, W2], analysis.Checked);
        Assert.Empty(analysis.WorseThanStart);
    }

    /// <summary>The finish: the root is fixed and no checked watch is worse.</summary>
    [Fact]
    public void Analysis_AtFinish_WhenTheRootIsFixedAndNothingIsWorse()
    {
        var route = Declare(Term(), [W1, W2, W3], "ENGL 101 1");
        var analysis = RouteAnalysis.Of(route, Term(englDay: 3));
        Assert.True(analysis.RootFixed);
        Assert.Empty(analysis.WorseThanStart);
        Assert.Null(analysis.Current);
        Assert.True(analysis.AtFinish);

        var notFinished = RouteAnalysis.Of(route, Term(englDay: 3, histDay: 2));
        Assert.True(notFinished.RootFixed);
        Assert.False(notFinished.AtFinish);
        Assert.Equal("W2", notFinished.Current?.WatchId);
    }

    /// <summary>Two worse watches: the current problem is the one the user picked, or none until they pick.</summary>
    [Fact]
    public void Analysis_TwoWorseWatches_CurrentIsThePickedOne()
    {
        var route = Declare(Term(), [W1, W2, W3], "ENGL 101 1");
        var now = Term(histDay: 2, mathDay: 4);

        var analysis = RouteAnalysis.Of(route, now);
        Assert.Equal([W1, W2, W3], analysis.Checked);
        SameIds(analysis.WorseThanStart.Keys, "W2", "W3");
        Assert.Equal(["W2", "W3"], analysis.WorseProblems.Select(p => p.WatchId));
        Assert.Null(analysis.Current);

        Assert.Equal("W3", RouteAnalysis.Of(route, now, "W3").Current?.WatchId);
        Assert.Equal("W2", RouteAnalysis.Of(route, now, "W2").Current?.WatchId);
        Assert.Null(RouteAnalysis.Of(route, now, "W1").Current);
        Assert.False(RouteAnalysis.Of(route, now, "W3").AtFinish);
    }

    /// <summary>A watch problem root is fixed when its watch is back in order, and the route then finishes.</summary>
    [Fact]
    public void Analysis_AWatchProblemRoot_IsFixedWhenItsWatchRecovers()
    {
        var start = Term(histDay: 2);
        var problem = Assert.Single(WatchProblems.Of(start, W2));
        var route = FromProblem(start, [W1, W2, W3], problem);

        var stuck = RouteAnalysis.Of(route, start);
        Assert.False(stuck.RootFixed);
        Assert.Same(problem, stuck.Current);

        var fixedNow = RouteAnalysis.Of(route, Term(histDay: 1));
        Assert.True(fixedNow.RootFixed);
        Assert.Empty(fixedNow.WorseThanStart);
        Assert.True(fixedNow.AtFinish);
    }

    /// <summary>The case-9b shape: a removed permit takes a full slate away, and the route's section watch is worse.</summary>
    [Fact]
    public void Analysis_ARemovedPermit_MakesTheWatchWorse()
    {
        AccessInputs Permits(bool permit)
        {
            var x = L("ENGL 101", At(1, 9, 10));
            var z = L("PHIL 101", At(1, 9, 10.5));
            if (permit) Permit(x, z);
            return Simple([x, z]);
        }
        var route = Declare(Permits(true), [W1], "ENGL 101 1");
        Assert.True(route.FactsAtStart(W1).HasFullSlate);
        var analysis = RouteAnalysis.Of(route, Permits(false));
        HasKind(analysis.WorseThanStart["W1"], HarmKind.NoFullSlate, "W1");
        Assert.Equal(RouteProblemKind.WorseThanStart, analysis.Current?.Kind);
    }
}
