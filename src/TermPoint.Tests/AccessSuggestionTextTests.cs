using TermPoint.Models;
using TermPoint.Services.Access;
using TermPoint.ViewModels.Access;
using Xunit;
using static TermPoint.Tests.AccessTestKit;

namespace TermPoint.Tests;

/// <summary>
/// The approved wording of suggested moves (Greg, 2026-11-27): the grid hover <see cref="AccessText.SuggestionTip"/>,
/// the panel line <see cref="AccessText.SuggestionLine"/>, <see cref="AccessText.TryMovingText"/>, and the health
/// line's "try moving" (list rows) and stranded summary.
/// </summary>
public sealed class AccessSuggestionTextTests
{
    private const string W = "**W**";
    private const string Arrow = "→";

    private static string Campus(string? id) => "campus";

    private static (AccessInputs Inputs, Analysis A) Run(IReadOnlyList<Section> sections, IReadOnlySet<string>? kept = null)
    {
        var inputs = Simple(sections);
        return (inputs, AnalyzeAll(inputs, keptInPlace: kept));
    }

    /// <summary>A 1 and B 1 clash; B 1 also clashes with C 1. Top fix B 1 (2 slates), then A 1 (1 slate, C 1 stranded).</summary>
    private static List<Section> TwoFixes() =>
    [
        Sec("A", "1", Lecture, At(0, 9, 10)),
        Sec("B", "1", Lecture, At([0, 1], 9, 10)),
        Sec("C", "1", Lecture, At(1, 9, 10)), Sec("C", "2", Lecture, At(2, 9, 10)),
    ];

    /// <summary>A 1 strands B 1 and B 2; one full slate (A 1 and B 3).</summary>
    private static List<Section> FullSlateWithStranded() =>
    [
        Sec("A", "1", Lecture, At(0, 9, 10)),
        Sec("B", "1", Lecture, At(0, 9, 10)), Sec("B", "2", Lecture, At(0, 9.5, 10.5)), Sec("B", "3", Lecture, At(1, 9, 10)),
    ];

    private static Suggestion Hand(SuggestionKind kind, IReadOnlyList<Section> sections, int before = 0, bool beforeCapped = false,
        int after = 0, bool afterCapped = false, int stranded = 0, IReadOnlyList<Section>? freed = null) =>
        new(kind, sections, [], null, before, beforeCapped, after, afterCapped, stranded, freed ?? [], null);

    private static IReadOnlyList<(SchedulingEnvironmentValue Tag, MoveEffect Effect)> Elsewhere(params (string, MoveEffect)[] x) =>
        x.Select(e => (new SchedulingEnvironmentValue { Id = e.Item1, Name = e.Item1 }, e.Item2)).ToList();

    // ── SuggestionTip ────────────────────────────────────────────────────────────────────────────

    /// <summary>One section to move: its reason, what it gives, and how many slates and stranded sections afterwards.</summary>
    [Fact]
    public void Tip_OneSectionToMove_NamesTheReasonAndTheOutcome()
    {
        var (inputs, a) = Run(TwoFixes());
        Assert.Equal("B 1 conflicts with A 1, A's only section. Moving B 1 to a free time gives **W** a full slate (2 slates).",
            AccessText.SuggestionTip(inputs, a.Suggestions.Moves[0], W, []));
        Assert.Equal("A 1 conflicts with B 1, B's only section. Moving A 1 to a free time gives **W** a full slate (1 slate, 1 section stranded).",
            AccessText.SuggestionTip(inputs, a.Suggestions.Moves[1], W, []));
    }

    /// <summary>Either end of one conflict: "Moving either to a free time".</summary>
    [Fact]
    public void Tip_AMergedPair_SaysEither()
    {
        var (inputs, a) = Run([Sec("A", "1", Lecture, At(0, 9, 10)), Sec("B", "1", Lecture, At(0, 9, 10))]);
        Assert.Equal("A 1 conflicts with B 1. Moving either to a free time gives **W** a full slate (1 slate).",
            AccessText.SuggestionTip(inputs, Assert.Single(a.Suggestions.Moves), W, []));
    }

    /// <summary>A "frees" move says how many stranded sections it frees, and the slates before and after.</summary>
    [Fact]
    public void Tip_Frees_NamesTheConflictsAndTheGain()
    {
        var (inputs, a) = Run(FullSlateWithStranded());
        Assert.Equal($"A 1 conflicts with B 1 and 2. Moving A 1 to a free time frees 2 stranded sections in **W** (1 {Arrow} 3 slates).",
            AccessText.SuggestionTip(inputs, Assert.Single(a.Suggestions.Moves), W, []));
    }

    /// <summary>With no full slate before, a "frees" move names no slate counts; a capped count says "more than".</summary>
    [Fact]
    public void Tip_SlateCounts_OmittedWhenThereWasNoFullSlate_AndWhenCapped()
    {
        var (inputs, _) = Run([Sec("A", "1", Lecture), Sec("B", "1", Lecture), Sec("B", "2", Lecture)]);
        var a1 = Sec("A", "1", Lecture);
        var b = new[] { Sec("B", "1", Lecture), Sec("B", "2", Lecture) };
        Assert.Equal("Moving A 1 to a free time frees 2 stranded sections in **W**.",
            AccessText.SuggestionTip(inputs, Hand(SuggestionKind.Frees, [a1], before: 0, after: 0, freed: b), W, []));
        Assert.Equal("Moving A 1 to a free time frees 2 stranded sections in **W**.",
            AccessText.SuggestionTip(inputs, Hand(SuggestionKind.Frees, [a1], before: 10000, beforeCapped: true, after: 10000, afterCapped: true, freed: b), W, []));
        Assert.Equal($"Moving A 1 to a free time frees 1 stranded section in **W** (4 {Arrow} 112 slates).",
            AccessText.SuggestionTip(inputs, Hand(SuggestionKind.Frees, [a1], before: 4, after: 112, freed: [b[0]]), W, []));
        Assert.Equal("Moving A 1 to a free time gives **W** a full slate (more than 10,000 slates, 2 sections stranded).",
            AccessText.SuggestionTip(inputs, Hand(SuggestionKind.FullSlate, [a1], after: 10000, afterCapped: true, stranded: 2), W, []));
        Assert.Equal("Moving A 1 to a free time gives **W** a full slate (68 slates).",
            AccessText.SuggestionTip(inputs, Hand(SuggestionKind.FullSlate, [a1], after: 68, stranded: 0), W, []));
    }

    /// <summary>Other watches the move would help are named at the end, each in bold.</summary>
    [Fact]
    public void Tip_AndLine_NameTheEffectOnOtherWatches()
    {
        var (inputs, a) = Run([Sec("A", "1", Lecture, At(0, 9, 10)), Sec("B", "1", Lecture, At(0, 9, 10))]);
        var s = Assert.Single(a.Suggestions.Moves);
        var other = Elsewhere(("CIVL-Y3", new MoveEffect(false, 2)), ("ENVE-Y3", new MoveEffect(true, 0)));
        Assert.Equal("A 1 conflicts with B 1. Moving either to a free time gives **W** a full slate (1 slate)."
                     + " It also frees 2 in **CIVL-Y3**. It also gives **ENVE-Y3** a full slate.",
            AccessText.SuggestionTip(inputs, s, W, other));
        Assert.Equal("Move A 1 or B 1 to a free time: **W** gets a full slate (1 slate)."
                     + " It also frees 2 in **CIVL-Y3**. It also gives **ENVE-Y3** a full slate.",
            AccessText.SuggestionLine(inputs, s, W, other));
    }

    // ── SuggestionLine, TryMovingText, constants ─────────────────────────────────────────────────

    /// <summary>The panel's line for each kind of suggestion.</summary>
    [Fact]
    public void Line_EachKind()
    {
        var (inputs, a) = Run(TwoFixes());
        Assert.Equal("Move B 1 to a free time: **W** gets a full slate (2 slates).",
            AccessText.SuggestionLine(inputs, a.Suggestions.Moves[0], W, []));
        Assert.Equal("Move A 1 to a free time: **W** gets a full slate (1 slate, 1 section stranded).",
            AccessText.SuggestionLine(inputs, a.Suggestions.Moves[1], W, []));

        var (inputs2, frees) = Run(FullSlateWithStranded());
        Assert.Equal($"Move A 1 to a free time: frees 2 stranded sections (1 {Arrow} 3 slates).",
            AccessText.SuggestionLine(inputs2, Assert.Single(frees.Suggestions.Moves), W, []));

        var (inputs3, two) = Run([
            Sec("A", "1", Lecture, At(0, 9, 10)), Sec("B", "1", Lecture, At(0, 9, 10)),
            Sec("C", "1", Lecture, At(1, 9, 10)), Sec("D", "1", Lecture, At(1, 9, 10)),
        ]);
        Assert.Equal("Move A 1 or B 1 to a free time: fixes one of 2 separate problems keeping **W** from a full slate.",
            AccessText.SuggestionLine(inputs3, two.Suggestions.Moves[0], W, []));
    }

    /// <summary>The list rows name the top suggestion: one section, or either of a merged pair.</summary>
    [Fact]
    public void TryMovingText_NamesTheTopSuggestion()
    {
        var (inputs, a) = Run(TwoFixes());
        Assert.Equal("try moving B 1", AccessText.TryMovingText(inputs, a.Suggestions.Top!));
        var (inputs2, pair) = Run([Sec("A", "1", Lecture, At(0, 9, 10)), Sec("B", "1", Lecture, At(0, 9, 10))]);
        Assert.Equal("try moving A 1 or B 1", AccessText.TryMovingText(inputs2, pair.Suggestions.Top!));
    }

    /// <summary>The approved fixed texts.</summary>
    [Fact]
    public void FixedTexts_AreTheApprovedWording()
    {
        Assert.Equal("Moves that would help:", AccessText.MovesHeadingText);
        Assert.Equal("A time when it conflicts with no other section of the watches it's in. Instructors, rooms and other courses aren't checked.",
            AccessText.FreeTimeTip);
    }

    // ── The health line ──────────────────────────────────────────────────────────────────────────

    private static string Brief(AccessInputs inputs, Analysis a) =>
        string.Join(" · ", AccessText.HealthPhrases(inputs, a, Campus, brief: true).Select(p => p.Text));

    private static string Detail(AccessInputs inputs, Analysis a) =>
        string.Join(" · ", AccessText.HealthPhrases(inputs, a, Campus, brief: false).Select(p => p.Text));

    /// <summary>List rows say "try moving X" for the top full-slate suggestion; the detail leaves it to the panel's list.</summary>
    [Fact]
    public void HealthLine_Brief_NamesTheTopMove_Detail_DoesNot()
    {
        var (inputs, a) = Run(TwoFixes());
        Assert.Equal("No full slate · try moving B 1 · 2 conflicts", Brief(inputs, a));
        Assert.Equal("No full slate · 2 conflicts", Detail(inputs, a));
        Assert.Equal(Brief(inputs, a), AccessText.HealthLine(inputs, a, Campus));

        var (inputs2, pair) = Run([
            Sec("A", "1", Lecture, At(0, 9, 10)), Sec("B", "1", Lecture, At(0, 9, 10)),
            Sec("C", "1", Lecture, At(1, 9, 10)), Sec("C", "2", Lecture, At(2, 9, 10)),
        ]);
        Assert.Equal("No full slate · try moving A 1 or B 1 · 1 conflict", Brief(inputs2, pair));
        Assert.Equal("No full slate · 1 conflict", Detail(inputs2, pair));
    }

    /// <summary>Two separate problems are named in the rows and in the detail alike.</summary>
    [Fact]
    public void HealthLine_TwoSeparateProblems_InBriefAndDetail()
    {
        var (inputs, a) = Run([
            Sec("A", "1", Lecture, At(0, 9, 10)), Sec("B", "1", Lecture, At(0, 9, 10)),
            Sec("C", "1", Lecture, At(1, 9, 10)), Sec("C", "2", Lecture, At(1, 9, 10)), Sec("D", "1", Lecture, At(1, 9, 10)),
        ]);
        Assert.Equal("No full slate · 2 separate problems · 3 conflicts", Brief(inputs, a));
        Assert.Equal("No full slate · 2 separate problems · 3 conflicts", Detail(inputs, a));
    }

    /// <summary>Nothing to suggest (both ends kept in place): the detail falls back to the best partial, as the rows do.</summary>
    [Fact]
    public void HealthLine_NothingSuggested_FallsBackToTheBestPartial_InBothForms()
    {
        var (inputs, a) = Run([
            Sec("A", "1", Lecture, At(0, 9, 10)), Sec("B", "1", Lecture, At(0, 9, 10)),
            Sec("C", "1", Lecture, At(1, 9, 10)), Sec("C", "2", Lecture, At(2, 9, 10)),
        ], kept: new HashSet<string> { "A 1", "B 1" });
        Assert.Equal("No full slate · best partial covers 2 of 3 · A or B can't fit · 1 conflict", Brief(inputs, a));
        Assert.Equal(Brief(inputs, a), Detail(inputs, a));
    }

    /// <summary>One root section behind most of the stranded sections is named: "2 sections stranded, 2 of them trace back to A 1".</summary>
    [Fact]
    public void StrandedSummary_NamesTheRootThatMostTraceBackTo()
    {
        var (inputs, a) = Run(FullSlateWithStranded());
        Assert.Contains("2 sections stranded, 2 of them trace back to A 1", Detail(inputs, a));
        Assert.Contains("2 sections stranded, 2 of them trace back to A 1", Brief(inputs, a));
    }

    /// <summary>Several roots, none behind half of the stranded sections: just the count.</summary>
    [Fact]
    public void StrandedSummary_NoRootBehindHalf_IsJustTheCount()
    {
        var sections = new List<Section>();
        foreach (var (p, q, day) in new[] { ("A", "B", 0), ("C", "D", 1), ("E", "F", 2) })
        {
            sections.Add(Sec(p, "1", Lecture, At(day, 9, 10)));
            sections.Add(Sec(q, "1", Lecture, At(day, 9, 10)));
            sections.Add(Sec(q, "2", Lecture, At(day, 9.5, 10.5)));
            sections.Add(Sec(q, "3", Lecture, At(day, 14, 15)));
        }
        var (inputs, a) = Run(sections);
        Assert.Equal(6, a.StrandedSections.Count);
        var phrases = AccessText.HealthPhrases(inputs, a, Campus).Select(p => p.Text).ToList();
        Assert.Contains("6 sections stranded", phrases);
    }

    /// <summary>A root behind only one stranded section, or a footprint explanation, gets no "trace back" clause.</summary>
    [Fact]
    public void StrandedSummary_OneSectionOrAFootprint_IsJustTheCount()
    {
        var (inputs, a) = Run([
            Sec("A", "1", Lecture, At(0, 9, 10)),
            Sec("B", "1", Lecture, At(0, 9, 10)), Sec("B", "2", Lecture, At(1, 9, 10)),
        ]);
        Assert.Contains("1 section stranded", AccessText.HealthPhrases(inputs, a, Campus).Select(p => p.Text));
        var (inputs2, chain) = Run(AccessAnalyzerTests.ThreeCourseChain());
        Assert.Contains("1 section stranded", AccessText.HealthPhrases(inputs2, chain, Campus).Select(p => p.Text));
    }
}
