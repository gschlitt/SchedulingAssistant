using TermPoint.Models;
using TermPoint.Services.Access;
using TermPoint.Services.Access.Guidance;
using Xunit;
using static TermPoint.Tests.AccessTestKit;
using static TermPoint.Tests.GuidanceKit;

namespace TermPoint.Tests;

/// <summary>
/// The narrowing step of the access guidance engine: <see cref="SlateSearch.ExistsWithAll"/>, the exact max-flow
/// <see cref="Narrowing.Find"/> (checked against a literal subset-enumerating oracle on seeded random timetables),
/// seats versus demand, cross-course pairs, big parts, the unordered pair in <see cref="WatchHarm"/>, and the
/// Narrowed problems of <see cref="WatchProblems"/>.
/// </summary>
public sealed class GuidanceNarrowingTests
{
    private static readonly AccessWatch W1 = Watch("W1");

    /// <summary>A section tagged W1, at an optional campus.</summary>
    private static Section S(string course, string code, string type, IEnumerable<SectionDaySchedule>? meetings,
        string? campus = null) =>
        Sec(course, code, type, meetings, campus, ["W1"]);

    /// <summary>A section of a one-component course.</summary>
    private static Section L(string course, string code, IEnumerable<SectionDaySchedule>? meetings) =>
        S(course, code, Lecture, meetings);

    private static IReadOnlySet<string> NoneStranded => new HashSet<string>();

    private static IReadOnlyList<NarrowingFinding> Find(WatchSearch ws, IReadOnlySet<string>? strandedAtStart = null) =>
        Narrowing.Find(ws.Groups, ws.Search, strandedAtStart ?? NoneStranded);

    // ---- SlateSearch.ExistsWithAll ----

    /// <summary>Two sections of different groups that fit together are in one slate; one that clashes is not.</summary>
    [Fact]
    public void ExistsWithAll_CompatibleAndClashingPairs()
    {
        var ws = WatchSearch.Of(Simple([
            L("AA 101", "1", At(0, 9, 10)), L("AA 101", "2", At(1, 9, 10)),
            L("BB 101", "1", At(0, 9, 10)),
        ]), W1);
        var a1 = ws.Find("AA 101 1")!;
        var a2 = ws.Find("AA 101 2")!;
        var b1 = ws.Find("BB 101 1")!;

        Assert.True(ws.Search.ExistsWithAll([a2, b1]));
        Assert.False(ws.Search.ExistsWithAll([a1, b1]));
        Assert.True(ws.Search.ExistsWithAll([a2]));
        Assert.True(ws.Search.ExistsWithAll([]));
    }

    /// <summary>Two different sections of one group are never together; the same section twice is fine.</summary>
    [Fact]
    public void ExistsWithAll_TwoOfOneGroup_IsFalse()
    {
        var ws = WatchSearch.Of(Simple([
            L("AA 101", "1", At(0, 9, 10)), L("AA 101", "2", At(1, 9, 10)),
            L("BB 101", "1", At(2, 9, 10)),
        ]), W1);
        var a1 = ws.Find("AA 101 1")!;
        var a2 = ws.Find("AA 101 2")!;

        Assert.False(ws.Search.ExistsWithAll([a1, a2]));
        Assert.True(ws.Search.ExistsWithAll([a1, a1]));
    }

    /// <summary>A section that is not a candidate of the search is never in a slate.</summary>
    [Fact]
    public void ExistsWithAll_ANonCandidate_IsFalse()
    {
        var ws = WatchSearch.Of(Simple([L("AA 101", "1", At(0, 9, 10)), L("BB 101", "1", At(1, 9, 10))]), W1);
        var stranger = L("ZZ 101", "1", At(2, 9, 10));

        Assert.False(ws.Search.ExistsWithAll([ws.Find("AA 101 1")!, stranger]));
        Assert.False(ws.Search.ExistsWithAll([stranger]));
    }

    // ---- The oracle: the wireframe's narrowings, literally ----

    /// <summary>What the oracle expects of one finding; the shortfall is the exact fraction Numerator / Denominator.</summary>
    private sealed record Expected(PartKey Narrowed, PartKey Reached, int Sister, int ReachedSize, int Seats,
        List<string> SectionIds, List<string> ReachIds, List<string> OutIds, long Numerator, long Denominator);

    /// <summary>
    /// The wireframe's <c>narrowings</c>, followed literally and independently of <see cref="SlateSearch"/>: every
    /// subset of a part's demand is tried, the shortfall is an exact fraction, and within a pair the worst wins with
    /// ties going to the smaller set, then to the part earlier in group order.
    /// </summary>
    private static List<Expected> Oracle(IReadOnlyList<ComponentGroup> groups, bool oneCampus, IReadOnlySet<string> skip)
    {
        bool Conflict(Section a, Section b) => SectionOverlap.Conflicts(a, b) || (oneCampus && CampusRule.Splits(a, b));

        // Whether a full slate holds the given sections (at most one per group).
        bool Exists(params Section[] forced)
        {
            var pick = new List<Section>();
            bool Go(int g)
            {
                if (g == groups.Count) return true;
                var fixedHere = forced.FirstOrDefault(f => groups[g].Candidates.Contains(f));
                foreach (var s in fixedHere is null ? groups[g].Candidates : [fixedHere])
                {
                    if (pick.Any(p => Conflict(p, s))) continue;
                    pick.Add(s);
                    if (Go(g + 1)) return true;
                    pick.RemoveAt(pick.Count - 1);
                }
                return false;
            }
            return Go(0);
        }

        var result = new List<Expected>();
        if (!Exists()) return result;
        var parts = groups.Select((g, gi) =>
        {
            var seats = g.Candidates.Where(s => Exists(s)).ToList();
            var demand = seats.Where(s => !skip.Contains(s.Id)).ToList();
            return (Group: g, Seats: seats, Demand: demand);
        }).Where(p => p.Demand.Count >= 2).ToList();

        for (int i = 0; i < parts.Count; i++)
            for (int j = i + 1; j < parts.Count; j++)
            {
                Expected? worst = null;
                foreach (var (x, y) in new[] { (parts[i], parts[j]), (parts[j], parts[i]) })
                {
                    int bits = x.Demand.Count;
                    var reach = x.Demand.Select(a => y.Seats.Select(s => Exists(a, s)).ToArray()).ToArray();
                    for (int mask = 1; mask < (1 << bits); mask++)
                    {
                        var chosen = Enumerable.Range(0, bits).Where(k => (mask & (1 << k)) != 0).ToList();
                        var reached = Enumerable.Range(0, y.Seats.Count).Where(m => chosen.Any(k => reach[k][m])).ToList();
                        long num = (long)chosen.Count * y.Demand.Count - (long)reached.Count * x.Demand.Count;
                        long den = (long)x.Demand.Count * y.Demand.Count;
                        if (num <= 0) continue;
                        bool better = worst is null
                            || num * worst.Denominator > worst.Numerator * den
                            || (num * worst.Denominator == worst.Numerator * den && chosen.Count < worst.SectionIds.Count);
                        if (!better) continue;
                        worst = new Expected(
                            new PartKey(x.Group.CourseId, x.Group.ComponentTypeId),
                            new PartKey(y.Group.CourseId, y.Group.ComponentTypeId),
                            x.Demand.Count, y.Demand.Count, y.Seats.Count,
                            chosen.Select(k => x.Demand[k].Id).ToList(),
                            reached.Select(m => y.Seats[m].Id).ToList(),
                            Enumerable.Range(0, y.Seats.Count).Where(m => !reached.Contains(m)).Select(m => y.Seats[m].Id).ToList(),
                            num, den);
                    }
                }
                if (worst is not null) result.Add(worst);
            }
        return result;
    }

    /// <summary>
    /// A seeded random timetable: 2 to 4 courses, single or Lecture + Lab, 2 to 7 sections per group, one meeting
    /// each on Monday to Wednesday between 9:00 and 13:00 of 1 or 2 hours, about one in ten with none, a few on a
    /// second campus.
    /// </summary>
    private static AccessInputs RandomTimetable(int seed)
    {
        var rng = new Random(seed);
        var sections = new List<Section>();
        var courses = new List<Course>();
        int courseCount = rng.Next(2, 5);
        for (int c = 0; c < courseCount; c++)
        {
            string code = $"C{c} 101";
            bool twoComponents = rng.Next(2) == 0;
            courses.Add(twoComponents ? Crs(code, Lecture, Lab) : Crs(code, Lecture));
            foreach (var type in twoComponents ? new[] { Lecture, Lab } : new[] { Lecture })
            {
                int count = rng.Next(2, 8);
                for (int k = 1; k <= count; k++)
                {
                    SectionDaySchedule[]? meetings = null;
                    if (rng.Next(10) != 0)
                    {
                        int hours = rng.Next(1, 3);
                        double start = 9 + rng.Next(0, (4 - hours) * 2 + 1) * 0.5;
                        meetings = At(rng.Next(3), start, start + hours);
                    }
                    sections.Add(S(code, (type == Lecture ? "L" : "B") + k, type, meetings, rng.Next(12) == 0 ? "B" : "A"));
                }
            }
        }
        return Inputs(sections, courses);
    }

    /// <summary>
    /// The max-flow finder agrees with the literal subset-enumerating oracle on 400 seeded random timetables, field
    /// by field, some with sections stranded at the start; and the seeds exercise findings in both directions.
    /// </summary>
    [Fact]
    public void Find_AgreesWithTheSubsetOracle_OnRandomTimetables()
    {
        int findings = 0, forward = 0, backward = 0, withStart = 0, fullSlates = 0;
        for (int seed = 1; seed <= 400; seed++)
        {
            var ws = WatchSearch.Of(RandomTimetable(seed), W1);
            Assert.True(ws.Status == WatchStatus.Checked, $"seed {seed}: not checked ({ws.Status})");
            var skip = new HashSet<string>(StringComparer.Ordinal);
            if (seed % 3 == 0)
            {
                var rng = new Random(seed * 7919);
                foreach (var s in ws.Candidates) if (rng.Next(4) == 0) skip.Add(s.Id);
            }

            var expected = Oracle(ws.Groups, oneCampus: true, skip);
            var actual = Find(ws, skip);
            if (ws.Search.Exists()) fullSlates++;
            if (skip.Count > 0 && expected.Count > 0) withStart++;

            Assert.True(expected.Count == actual.Count, $"seed {seed}: expected {expected.Count} findings, got {actual.Count}");
            for (int k = 0; k < expected.Count; k++)
            {
                var e = expected[k];
                var a = actual[k];
                string at = $"seed {seed}, finding {k}";
                Assert.True(e.Narrowed == a.Narrowed, $"{at}: narrowed {e.Narrowed} vs {a.Narrowed}");
                Assert.True(e.Reached == a.Reached, $"{at}: reached {e.Reached} vs {a.Reached}");
                Assert.True(e.Sister == a.SisterCount, $"{at}: sister {e.Sister} vs {a.SisterCount}");
                Assert.True(e.ReachedSize == a.ReachedPartSize, $"{at}: reached size {e.ReachedSize} vs {a.ReachedPartSize}");
                Assert.True(e.Seats == a.Seats, $"{at}: seats {e.Seats} vs {a.Seats}");
                Assert.True(e.SectionIds.SequenceEqual(a.SectionIds), $"{at}: S {string.Join(",", e.SectionIds)} vs {string.Join(",", a.SectionIds)}");
                Assert.True(e.ReachIds.SequenceEqual(a.ReachIds), $"{at}: N {string.Join(",", e.ReachIds)} vs {string.Join(",", a.ReachIds)}");
                Assert.True(e.OutIds.SequenceEqual(a.OutOfReachIds), $"{at}: out {string.Join(",", e.OutIds)} vs {string.Join(",", a.OutOfReachIds)}");
                Assert.True(Math.Abs((double)e.Numerator / e.Denominator - a.Shortfall) < 1e-12, $"{at}: shortfall {(double)e.Numerator / e.Denominator} vs {a.Shortfall}");

                findings++;
                int narrowedGroup = IndexOfPart(ws.Groups, a.Narrowed);
                int reachedGroup = IndexOfPart(ws.Groups, a.Reached);
                if (narrowedGroup < reachedGroup) forward++; else backward++;
            }
        }
        Assert.True(findings > 0 && forward > 0 && backward > 0 && withStart > 0,
            $"The seeds exercised too little: {findings} findings ({forward} forward, {backward} backward), {withStart} with a start, {fullSlates} full slates.");
    }

    /// <summary>The position of a part in group order.</summary>
    private static int IndexOfPart(IReadOnlyList<ComponentGroup> groups, PartKey key)
    {
        for (int i = 0; i < groups.Count; i++)
            if (groups[i].CourseId == key.CourseId && groups[i].ComponentTypeId == key.ComponentTypeId) return i;
        throw new InvalidOperationException("No such part.");
    }

    // ---- Seats versus demand ----

    /// <summary>The CIVL 311 timetable of the hand-built case 3, with lab L5 at the given day and time.</summary>
    private static AccessInputs CaseThree(int l5Day, double l5Start, double l5End) => Inputs(
    [
        S("CIVL 311", "101", Lecture, At(1, 9, 10)), S("CIVL 311", "102", Lecture, At(1, 13, 14)),
        S("CIVL 311", "L1", Lab, At(2, 9, 11)), S("CIVL 311", "L2", Lab, At(2, 13, 15)),
        S("CIVL 311", "L3", Lab, At(1, 9, 11)), S("CIVL 311", "L4", Lab, At(1, 8, 9.5)),
        S("CIVL 311", "L5", Lab, At(l5Day, l5Start, l5End)),
    ], [Crs("CIVL 311", Lecture, Lab)]);

    /// <summary>
    /// A section stranded at the start and usable now adds a seat but no demand: counted as demand it would make
    /// lecture 101 (reaching two labs) look short of its fair share.
    /// </summary>
    [Fact]
    public void SeatsVersusDemand_AnUnstrandedSectionAddsSeatsNotDemand()
    {
        var start = WatchFacts.Of(CaseThree(1, 9.5, 13.5), W1);
        SameIds(start.StrandedIds, "CIVL 311 L5");
        Assert.Empty(start.Narrowings);
        var after = CaseThree(1, 9, 11);

        var judgedFromStart = WatchFacts.Of(after, W1, atStart: start);
        var judgedAlone = WatchFacts.Of(after, W1);

        Assert.Empty(judgedFromStart.Narrowings);
        var finding = Assert.Single(judgedAlone.Narrowings);
        Assert.Equal(["CIVL 311 101"], finding.SectionIds);
        Assert.Equal(5, finding.ReachedPartSize);
        Assert.Equal(5, finding.Seats);
    }

    /// <summary>
    /// A section usable at the start and stranded now is no seat and no demand: the labs that remain are judged by
    /// their own number, so lecturers that reach all of them are not narrowed.
    /// </summary>
    [Fact]
    public void SeatsVersusDemand_ASectionTheMoveStrandsLeavesItsPart()
    {
        var before = Inputs(
        [
            S("CIVL 311", "101", Lecture, At(1, 9, 10)), S("CIVL 311", "102", Lecture, At(1, 13, 14)),
            S("CIVL 311", "L1", Lab, At(2, 9, 11)), S("CIVL 311", "L2", Lab, At(2, 13, 15)),
            S("CIVL 311", "L3", Lab, At(3, 9, 11)), S("CIVL 311", "L4", Lab, At(3, 13, 15)),
        ], [Crs("CIVL 311", Lecture, Lab)]);
        var after = Inputs(
        [
            S("CIVL 311", "101", Lecture, At(1, 9, 10)), S("CIVL 311", "102", Lecture, At(1, 13, 14)),
            S("CIVL 311", "L1", Lab, At(2, 9, 11)), S("CIVL 311", "L2", Lab, At(2, 13, 15)),
            S("CIVL 311", "L3", Lab, At(3, 9, 11)), S("CIVL 311", "L4", Lab, At(1, 9, 14)),
        ], [Crs("CIVL 311", Lecture, Lab)]);
        var start = WatchFacts.Of(before, W1);
        Assert.Empty(start.StrandedIds);
        Assert.Empty(start.Narrowings);

        var facts = WatchFacts.Of(after, W1, atStart: start);

        SameIds(facts.StrandedIds, "CIVL 311 L4");
        Assert.Empty(facts.Narrowings);
    }

    /// <summary>Sections stranded under every fix at the start are not demand either.</summary>
    [Fact]
    public void SeatsVersusDemand_EveryFixStrandedAtTheStartIsNotDemand()
    {
        var start = new WatchFacts("W1", WatchStatus.Checked, false, new HashSet<string>(), 1,
            new HashSet<string> { "CIVL 311 L5" }, [], []);
        var judged = WatchFacts.Of(CaseThree(1, 9, 11), W1, atStart: start);
        Assert.Empty(judged.Narrowings);
    }

    // ---- A pair across courses ----

    /// <summary>
    /// A cross-course pair is found. Three MATH sections, two PHYS sections: MATH B and C fit only beside P1, and P2
    /// fits only beside A. The two directions tie in value; the smaller set (P2 alone) wins.
    /// </summary>
    [Fact]
    public void Find_AcrossTwoCourses()
    {
        var ws = WatchSearch.Of(Simple([
            L("MATH 101", "A", At(0, 9, 10)), L("MATH 101", "B", At(1, 9, 10)), L("MATH 101", "C", At(1, 9, 10)),
            L("PHYS 101", "P1", At(2, 9, 10)), L("PHYS 101", "P2", At(1, 9, 10)),
        ]), W1);

        var finding = Assert.Single(Find(ws));

        Assert.Equal(new PartKey("PHYS 101", null), finding.Narrowed);
        Assert.Equal(new PartKey("MATH 101", null), finding.Reached);
        Assert.Equal(["PHYS 101 P2"], finding.SectionIds);
        Assert.Equal(["MATH 101 A"], finding.ReachIds);
        Assert.Equal(["MATH 101 B", "MATH 101 C"], finding.OutOfReachIds);
        Assert.Equal(2, finding.SisterCount);
        Assert.Equal(3, finding.ReachedPartSize);
        Assert.Equal(3, finding.Seats);
        Assert.Equal(1.0 / 6, finding.Shortfall, 1e-12);
    }

    /// <summary>Two sections that between them reach only one of the other part's sections: the plain case.</summary>
    [Fact]
    public void Find_OneSectionPerPart_IsNeverNarrowed()
    {
        var ws = WatchSearch.Of(Simple([L("MATH 101", "A", At(0, 9, 10)), L("PHYS 101", "P1", At(1, 9, 10))]), W1);
        Assert.Empty(Find(ws));
    }

    /// <summary>With no full slate there are no findings.</summary>
    [Fact]
    public void Find_NoFullSlate_IsEmpty()
    {
        var ws = WatchSearch.Of(Simple([L("MATH 101", "A", At(0, 9, 10)), L("PHYS 101", "P1", At(0, 9, 10))]), W1);
        Assert.Empty(Find(ws));
    }

    // ---- Big parts ----

    /// <summary>
    /// Forty lectures against forty labs, answer known by hand. Lectures 1-30 meet Monday 9 and so reach only labs
    /// 1-20 (labs 21-40 meet then too); lectures 31-40 meet Tuesday and reach every lab. Lectures 1-30 fall 10 labs
    /// short (0.25), and so do labs 21-40 against lectures 31-40 (0.25). The two tie; the smaller set (the 20 labs)
    /// wins.
    /// </summary>
    [Fact]
    public void Find_FortyAgainstForty_IsExact()
    {
        var sections = new List<Section>();
        for (int i = 1; i <= 40; i++)
        {
            sections.Add(S("BIOL 200", $"A{i:D2}", Lecture, At(i <= 30 ? 0 : 1, 9, 10)));
            sections.Add(S("BIOL 200", $"B{i:D2}", Lab, At(i <= 20 ? 2 : 0, 9, 10)));
        }
        var ws = WatchSearch.Of(Inputs(sections, [Crs("BIOL 200", Lecture, Lab)]), W1);

        var finding = Assert.Single(Find(ws));

        Assert.Equal(new PartKey("BIOL 200", Lab), finding.Narrowed);
        Assert.Equal(new PartKey("BIOL 200", Lecture), finding.Reached);
        Assert.Equal(Enumerable.Range(21, 20).Select(i => $"BIOL 200 B{i:D2}"), finding.SectionIds);
        Assert.Equal(Enumerable.Range(31, 10).Select(i => $"BIOL 200 A{i:D2}"), finding.ReachIds);
        Assert.Equal(Enumerable.Range(1, 30).Select(i => $"BIOL 200 A{i:D2}"), finding.OutOfReachIds);
        Assert.Equal(40, finding.SisterCount);
        Assert.Equal(40, finding.ReachedPartSize);
        Assert.Equal(40, finding.Seats);
        Assert.Equal(0.25, finding.Shortfall, 1e-12);
    }

    // ---- WatchHarm: the pair is unordered ----

    /// <summary>A finding between two parts.</summary>
    private static NarrowingFinding Between(PartKey narrowed, PartKey reached, double shortfall) =>
        new(narrowed, reached, 4, 4, 4, ["S1"], [], [], shortfall);

    private static WatchFacts FullWith(params NarrowingFinding[] findings) =>
        new("W1", WatchStatus.Checked, true, new HashSet<string>(), 0, new HashSet<string>(), findings, []);

    /// <summary>When the short direction flips between two timetables it is still the same pair: harm only if deeper.</summary>
    [Fact]
    public void Harm_AFlippedDirection_IsTheSamePair()
    {
        var lecture = new PartKey("CIVL 311", Lecture);
        var lab = new PartKey("CIVL 311", Lab);
        var lectureShort = FullWith(Between(lecture, lab, 0.25));
        var labShort = FullWith(Between(lab, lecture, 0.25));
        var labShorter = FullWith(Between(lab, lecture, 0.1));
        var labDeeper = FullWith(Between(lab, lecture, 0.5));

        Assert.Empty(WatchHarm.Since(lectureShort, labShort));
        Assert.Empty(WatchHarm.Since(lectureShort, labShorter));
        var harm = Assert.Single(WatchHarm.Since(lectureShort, labDeeper));
        Assert.Equal(HarmKind.Narrowing, harm.Kind);
        Assert.Empty(WatchHarm.New(lectureShort, labShort, labShort));
        Assert.Single(WatchHarm.New(lectureShort, labShort, labDeeper));
    }

    // ---- WatchProblems ----

    /// <summary>
    /// CIVL 311 with a third course. Lecture 101 (Monday 9) reaches labs L1 and L2 only: L3-L6 sit Monday 11-13, and
    /// the only CIVL 400 section that fits beside them (C2, Monday 9) clashes with 101, while C1 (Monday 12) clashes
    /// with the labs. Lecture 102 reaches everything.
    /// </summary>
    private static AccessInputs Civl(int c1Day = 0, double c1Start = 12) => Inputs(
    [
        S("CIVL 311", "101", Lecture, At(0, 9, 10)), S("CIVL 311", "102", Lecture, At(1, 13, 14)),
        S("CIVL 311", "L1", Lab, At(3, 9, 11)), S("CIVL 311", "L2", Lab, At(3, 13, 15)),
        S("CIVL 311", "L3", Lab, At(0, 11, 13)), S("CIVL 311", "L4", Lab, At(0, 11, 13)),
        S("CIVL 311", "L5", Lab, At(0, 11, 13)), S("CIVL 311", "L6", Lab, At(0, 11, 13)),
        S("CIVL 400", "C1", Lecture, At(c1Day, c1Start, c1Start + 1)), S("CIVL 400", "C2", Lecture, At(0, 9, 10)),
    ], [Crs("CIVL 311", Lecture, Lab), Crs("CIVL 400", Lecture)]);

    private static string[] Civl311(params string[] codes) => codes.Select(c => "CIVL 311 " + c).ToArray();

    /// <summary>One Narrowed problem per finding, after the Stranded ones, with options: S, the sections out of reach, then fixers.</summary>
    [Fact]
    public void Problems_Narrowed_OptionsAreSThenOutOfReachThenFixers()
    {
        var inputs = Civl();
        Assert.Empty(WatchFacts.Of(inputs, W1).StrandedIds);

        var problems = WatchProblems.Of(inputs, W1);

        // The CIVL 311 lectures and CIVL 400 also make an exact fit (101 fits only C1, which 102 can take too); it is
        // listed after the narrowings and is covered by GuidanceExactFitTests.
        Assert.Equal([RouteProblemKind.Narrowed, RouteProblemKind.Narrowed, RouteProblemKind.ExactFit],
            problems.Select(p => p.Kind));
        var lecture = problems[0];
        Assert.Equal("W1", lecture.WatchId);
        Assert.Equal(new PartKey("CIVL 311", Lecture), lecture.Narrowing!.Narrowed);
        Assert.Equal(["CIVL 311 101"], lecture.SectionIds);
        Assert.Equal(Civl311("101", "L3", "L4", "L5", "L6").Concat(["CIVL 400 C1", "CIVL 400 C2"]), lecture.Options);

        var other = problems[1];
        Assert.Equal(new PartKey("CIVL 400", null), other.Narrowing!.Narrowed);
        Assert.Equal(["CIVL 400 C1"], other.SectionIds);
        Assert.Equal(["CIVL 400 C1"], other.Options.Take(1));
        Assert.Equal(Civl311("L3", "L4", "L5", "L6"), other.Options.Skip(1));
    }

    /// <summary>Sections with no time are never offered as options.</summary>
    [Fact]
    public void Problems_Narrowed_NeverOffersASectionWithNoTime()
    {
        var sections = new List<Section>
        {
            S("CIVL 311", "101", Lecture, At(0, 9, 10)), S("CIVL 311", "102", Lecture, At(1, 13, 14)),
            S("CIVL 311", "L1", Lab, At(3, 9, 11)), S("CIVL 311", "L2", Lab, At(3, 13, 15)),
            S("CIVL 311", "L3", Lab, At(0, 9, 11)), S("CIVL 311", "L4", Lab, At(0, 9, 11)),
            S("CIVL 311", "L5", Lab, At(0, 9, 11)), S("CIVL 311", "L6", Lab, null), S("CIVL 311", "L7", Lab, At(0, 9, 11)),
        };
        var problems = WatchProblems.Of(Inputs(sections, [Crs("CIVL 311", Lecture, Lab)]), W1);

        var problem = Assert.Single(problems);
        Assert.Equal(RouteProblemKind.Narrowed, problem.Kind);
        Assert.Contains("CIVL 311 L6", problem.Narrowing!.OutOfReachIds.Concat(problem.Narrowing.ReachIds));
        Assert.DoesNotContain("CIVL 311 L6", problem.Options);
    }

    /// <summary>A Narrowed problem is fixed when the pair is no longer short, and not while it is.</summary>
    [Fact]
    public void IsFixed_Narrowed_BeforeAndAfterAFix()
    {
        var inputs = Civl();
        var problem = WatchProblems.Of(inputs, W1)[0];
        Assert.Equal(new PartKey("CIVL 311", Lecture), problem.Narrowing!.Narrowed);
        var route = FromProblem(inputs, [W1], problem);

        Assert.False(WatchProblems.IsFixed(problem, route, inputs));

        // C1 moved to Friday 9: lecture 101 can sit beside every lab.
        var fixedInputs = Civl(c1Day: 4, c1Start: 9);
        Assert.True(WatchProblems.IsFixed(problem, route, fixedInputs));

        // C1 moved to another time that still clashes with the labs fixes nothing.
        Assert.False(WatchProblems.IsFixed(problem, route, Civl(c1Day: 0, c1Start: 11)));
    }

    /// <summary>A problem is not fixed while the watch has no full slate.</summary>
    [Fact]
    public void IsFixed_Narrowed_NotWhenTheWatchHasNoFullSlate()
    {
        var inputs = Civl();
        var problem = WatchProblems.Of(inputs, W1)[0];
        var route = FromProblem(inputs, [W1], problem);
        var broken = Inputs(
        [
            S("CIVL 311", "101", Lecture, At(0, 9, 10)), S("CIVL 311", "L1", Lab, At(0, 9, 10)),
        ], [Crs("CIVL 311", Lecture, Lab)]);

        Assert.False(WatchProblems.IsFixed(problem, route, broken));
    }
}
