using TermPoint.Models;
using TermPoint.Services.Access;

namespace TermPoint.ViewModels.Access;

/// <summary>
/// The wording of the picture the grid draws for an open watch: each tile's hover line (a port of the r9 wireframe's
/// <c>entry</c>) and the legend bar. Approved wording from rounds 3 to 9.
/// </summary>
public static partial class AccessText
{
    /// <summary>The watch panel's box that starts and stops stepping through slates.</summary>
    // approved wording (round 3 review)
    public const string StepThroughSlatesText = "Step through slates";

    /// <summary>The legend bar's button that unpins every section.</summary>
    // approved wording (round 3)
    public const string UnpinAllText = "Unpin all";

    /// <summary>
    /// The Access tab's quiet line when some of the open watch's sections are not on the grid, e.g. "2 of Cohort 1's
    /// sections are hidden by the filters." approved wording (Greg, 2026-12-03).
    /// </summary>
    /// <param name="count">How many are hidden (at least 1).</param>
    /// <param name="name">The watch's (or course's) name.</param>
    /// <param name="byFocus">Whether the subject focus hides any of them.</param>
    /// <returns>The line.</returns>
    public static string HiddenWatchSectionsText(int count, string name, bool byFocus) =>
        $"{count} of {name}'s sections {(count == 1 ? "is" : "are")} hidden by the filters{(byFocus ? " or the chosen Subjects" : "")}.";

    /// <summary>The label of the "mixes campuses" tag on a slate.</summary>
    // approved wording (round 6e)
    public const string MixesCampusesText = "mixes campuses";

    /// <summary>The right-click menu's text for a section that is already pinned.</summary>
    // approved wording (round 3)
    public const string UnpinText = "Unpin";

    /// <summary>The right-click menu's text for pinning a section in the open watch's slates.</summary>
    /// <param name="watchName">The open watch's name.</param>
    /// <returns>"Pin in slates for Chem Y2".</returns>
    // approved wording (round 3)
    public static string PinInSlatesText(string watchName) => $"Pin in slates for {watchName}";

    /// <summary>The right-click menu's text for keeping a section in place: no-full-slate suggestions won't move it.</summary>
    // approved wording (fewest moves, 2026-11-26)
    public const string KeepInPlaceText = "Don't suggest moving this";

    /// <summary>The right-click menu's text for a section kept in place, to let suggestions move it again.</summary>
    // approved wording (fewest moves, 2026-11-26)
    public const string LetMoveText = "Suggest moving this again";

    /// <summary>
    /// The hover of a line of one of two separate problems (<see cref="SuggestionKind.OneOfTwoProblems"/>): what the
    /// section conflicts with, and which sections' move fixes that problem.
    /// </summary>
    /// <param name="inputs">The semester view (for course codes).</param>
    /// <param name="section">The section the line is about.</param>
    /// <param name="conflictsWith">The sections it conflicts with on the line.</param>
    /// <param name="problem">The problem: moving any one of its sections fixes it.</param>
    /// <param name="watchName">The watch's name, already bold where it should be.</param>
    /// <returns>"CPEN481 101 conflicts with ELEC481 101. This is one of 2 separate problems keeping GEOE-Y4 from a full
    /// slate; moving CPEN481 101 or ELEC481 101 fixes it."</returns>
    // approved wording (fewest moves, 2026-11-26)
    public static string SeparateProblemTip(AccessInputs inputs, Section section, IReadOnlyList<Section> conflictsWith,
        MoveProblem problem, string watchName) =>
        $"{SectionLabel(inputs, section)} conflicts with {ByCourse(inputs, conflictsWith)}. This is one of 2 separate problems "
        + $"keeping {watchName} from a full slate; moving {ByCourseOr(inputs, problem.Options.Select(o => o.Section))} fixes it.";

    // ── Suggested moves (Greg, 2026-11-27: tiles show what is, lines show what you could do) ─────────

    /// <summary>The heading of the Access panel's list of suggested moves.</summary>
    // approved wording (Greg, 2026-12-01: "might", was "would")
    public const string MovesHeadingText = "Moves that might help:";

    /// <summary>In place of the moves when no one or two moves would give a full slate (moves stop at two).</summary>
    // approved wording (Greg, 2026-12-02)
    public const string ThreeOrMoreMovesText = "It would take three or more moves to give a full slate.";

    /// <summary>The box beside <see cref="MovesHeadingText"/> that draws the moves on the grid.</summary>
    // approved wording (Greg, 2026-12-01)
    public const string ShowMovesOnGridText = "Show on grid";

    /// <summary>The hover of a suggestion in the Access panel: what "a free time" means.</summary>
    // approved wording (Greg, 2026-12-02)
    public const string FreeTimeTip =
        "What the move gives if the section no longer clashes with other sections of the watches it's in. There may be no "
        + "such time. Instructors, rooms and other courses aren't checked.";

    /// <summary>
    /// The hover of a suggestion's line on the grid (on both its sections' tiles): the conflict the move clears, and
    /// what the move gives.
    /// </summary>
    /// <param name="inputs">The semester view.</param>
    /// <param name="s">The suggestion (a <see cref="SuggestionKind.FullSlate"/> or <see cref="SuggestionKind.Frees"/> one).</param>
    /// <param name="watchName">The watch's name, already bold.</param>
    /// <param name="elsewhere">What the move would do for other watches (<see cref="SemesterAccess.EffectsElsewhere"/>).</param>
    /// <returns>
    /// "EOSC331 101 conflicts with EOSC329 L1B and L1C, the only EOSC329 labs students can take. Moving EOSC331 101 to
    /// a free time gives GEOE-Y3 a full slate (24 slates, 13 sections stranded)."; for either of two sections
    /// "CIVL303 T1A conflicts with CIVL315 101. Moving either to a free time gives …"; for freeing "EOSC323 101
    /// conflicts with CIVL311 L1A and L1B. Moving EOSC323 101 to a free time frees 11 stranded sections in GEOE-Y3
    /// (4 → 112 slates)." Each other watch adds "It also frees 2 in CIVL-Y3." or "It also gives CIVL-Y3 a full slate."
    /// </returns>
    // approved wording (suggestions, Greg 2026-11-27)
    public static string SuggestionTip(AccessInputs inputs, Suggestion s, string watchName,
        IReadOnlyList<(SchedulingEnvironmentValue Tag, MoveEffect Effect)> elsewhere)
    {
        string conflict;
        string mover;
        if (s.Sections.Count == 2)
        {
            conflict = $"{SectionLabel(inputs, s.Sections[0])} conflicts with {SectionLabel(inputs, s.Sections[1])}. ";
            mover = "either";
        }
        else
        {
            var x = s.Sections[0];
            var partners = s.Lines.Select(l => l.A.Id == x.Id ? l.B : l.A).ToList();
            conflict = s.Reason is { } r
                ? $"{SectionLabel(inputs, x)} conflicts with {NamesAnd(inputs, r.Against)}, {Qualifier(inputs, r.Against, r.Narrowed, "students")}. "
                : partners.Count > 0 ? $"{SectionLabel(inputs, x)} conflicts with {NamesAnd(inputs, partners)}. " : string.Empty;
            mover = SectionLabel(inputs, x);
        }
        string gain = s.Kind == SuggestionKind.FullSlate
            ? $"gives {watchName} a full slate ({FixOutcomeText(s)})"
            : $"frees {Plural(s.Freed.Count, "stranded section", "stranded sections")} in {watchName}{SlatesGainText(s)}";
        // approved wording (Greg, 2026-12-02): "out of the way", not "to a free time"; there rarely is one.
        return $"{conflict}Moving {mover} out of the way {gain}.{ElsewhereText(elsewhere)}";
    }

    /// <summary>
    /// A suggestion as a line of the Access panel's "Moves that would help".
    /// </summary>
    /// <param name="inputs">The semester view.</param>
    /// <param name="s">The suggestion.</param>
    /// <param name="watchName">The watch's name, already bold.</param>
    /// <param name="elsewhere">What the move would do for other watches.</param>
    /// <returns>
    /// "Try moving CIVL303 T1A or CIVL315 101: CIVL-Y3 gets a full slate (214 slates, 2 sections stranded).",
    /// "Try moving MECH220 101: frees 9 stranded sections (4 → 112 slates).", each other watch adding "It also
    /// frees 2 in CIVL-Y3." For one of two separate problems: "Try moving X or Y: fixes one of 2 separate
    /// problems keeping W from a full slate."
    /// </returns>
    // approved wording (suggestions, Greg 2026-11-27; "Try moving", Greg 2026-12-02). The separate-problems line was
    // approved as drafted on 2026-12-02 (with the "Try moving" lead the other lines have); the 2 is always 2 because
    // that case exists only for exactly two problems (AccessSuggestions.ProblemCount).
    public static string SuggestionLine(AccessInputs inputs, Suggestion s, string watchName,
        IReadOnlyList<(SchedulingEnvironmentValue Tag, MoveEffect Effect)> elsewhere)
    {
        // approved wording (Greg, 2026-12-02): "Try moving X", never promising a free time, which rarely exists
        string move = $"Try moving {ByCourseOr(inputs, s.Sections)}: ";
        return s.Kind switch
        {
            SuggestionKind.FullSlate => $"{move}{watchName} gets a full slate ({FixOutcomeText(s)}).{ElsewhereText(elsewhere)}",
            SuggestionKind.Frees =>
                $"{move}frees {Plural(s.Freed.Count, "stranded section", "stranded sections")}{SlatesGainText(s)}.{ElsewhereText(elsewhere)}",
            _ => $"{move}fixes one of 2 separate problems keeping {watchName} from a full slate.",
        };
    }

    /// <summary>"214 slates, 2 sections stranded", "68 slates" (none stranded), "more than 10,000 slates, …" when capped.</summary>
    private static string FixOutcomeText(Suggestion s)
    {
        string slates = s.SlatesAfterCapped
            ? $"more than {s.SlatesAfter.ToString("N0", System.Globalization.CultureInfo.InvariantCulture)} slates"
            : Plural(s.SlatesAfter, "slate", "slates");
        return s.StrandedAfter == 0 ? slates : $"{slates}, {Plural(s.StrandedAfter, "section stranded", "sections stranded")}";
    }

    /// <summary>" (4 → 112 slates)" for a watch with a full slate before and after, neither count capped; empty otherwise.</summary>
    private static string SlatesGainText(Suggestion s) =>
        s.SlatesBefore > 0 && s.SlatesAfter > 0 && !s.SlatesBeforeCapped && !s.SlatesAfterCapped
            ? $" ({s.SlatesBefore.ToString("N0", System.Globalization.CultureInfo.InvariantCulture)} → {Plural(s.SlatesAfter, "slate", "slates")})"
            : string.Empty;

    /// <summary>" It also frees 2 in CIVL-Y3. It also gives ENVE-Y3 a full slate." (each watch's name bold); empty for none.</summary>
    private static string ElsewhereText(IReadOnlyList<(SchedulingEnvironmentValue Tag, MoveEffect Effect)> elsewhere) =>
        string.Concat(elsewhere.Select(e => e.Effect.GivesFullSlate
            ? $" It also gives {Bold(e.Tag.Name)} a full slate."
            : $" It also frees {e.Effect.Freed.ToString("N0", System.Globalization.CultureInfo.InvariantCulture)} in {Bold(e.Tag.Name)}."));

    /// <summary>The hover line of a section the user has kept in place, while the watch has no full slate.</summary>
    /// <param name="label">The section's name.</param>
    /// <returns>The sentence.</returns>
    // approved wording (fewest moves, 2026-11-26)
    public static string KeptInPlaceTip(string label) => $"{label} is kept in place: suggestions won't ask to move it.";

    /// <summary>"Slate 3 of 12" (or "Slate 3 of more than 10,000" when the count was capped).</summary>
    /// <param name="index">The slate's position, counted from zero.</param>
    /// <param name="total">How many slates there are.</param>
    /// <param name="capped">Whether the count stopped at the cap.</param>
    /// <returns>The text.</returns>
    // approved wording (round 3)
    public static string SlatePosition(int index, int total, bool capped) =>
        $"Slate {(index + 1).ToString("N0", System.Globalization.CultureInfo.InvariantCulture)} of "
        + (capped ? "more than 10,000" : total.ToString("N0", System.Globalization.CultureInfo.InvariantCulture));

    /// <summary>The tooltip of a slate's "mixes campuses" tag.</summary>
    /// <param name="campusNames">The names of the campuses its in-person sections are on.</param>
    /// <returns>The sentence.</returns>
    // approved wording (round 6e)
    public static string MixesCampusesTip(IReadOnlyList<string> campusNames) =>
        $"This slate has in-person sections on {JoinAnd(campusNames)}.";

    // ── A tile's hover line ──────────────────────────────────────────────────────────────────────────

    /// <summary>The hover line of a section of an unticked course.</summary>
    /// <param name="courseCode">The course's code.</param>
    /// <returns>The sentence.</returns>
    // approved wording (round 3)
    public static string UntickedTip(string courseCode) => $"{courseCode} is unticked, so it isn't part of these slates.";

    /// <summary>The hover line of a section left out because another section of its component is pinned.</summary>
    /// <param name="pinnedLabel">The pinned section's name.</param>
    /// <returns>The sentence.</returns>
    // approved wording (round 3)
    public static string NotUsedPinnedTip(string pinnedLabel) => $"Not used: {pinnedLabel} is pinned.";

    /// <summary>The hover line of a section in the slate being shown.</summary>
    /// <param name="label">The section's name.</param>
    /// <returns>The sentence.</returns>
    // approved wording (round 3)
    public static string InThisSlateTip(string label) => $"{label} is in this slate.";

    /// <summary>
    /// The hover line of a section faded while stepping because it is not in the slate shown (Greg, 2026-12-02: while
    /// stepping, faded means only "not in the slate shown", so the hover says that first, then any further reason).
    /// </summary>
    /// <param name="position">The slate's position as <see cref="SlatePosition"/> gives it ("Slate 3 of 34").</param>
    /// <param name="inNoFullSlate">True for a stranded section: it is in no full slate at all.</param>
    /// <returns>"Not in slate 3 of 34." or "Not in slate 3 of 34, and in no full slate."</returns>
    // approved wording (Greg, 2026-12-02)
    public static string NotInSlateTip(string position, bool inNoFullSlate) =>
        $"Not in {Lower(position)}{(inNoFullSlate ? ", and in no full slate" : string.Empty)}.";

    /// <summary>The hover line, while stepping, of a section of an unticked course.</summary>
    /// <param name="position">The slate's position ("Slate 3 of 34").</param>
    /// <param name="courseCode">The course's code.</param>
    /// <returns>"Not in slate 3 of 34: CHEM 213 is unticked."</returns>
    // approved wording (Greg, 2026-12-02)
    public static string NotInSlateUntickedTip(string position, string courseCode) =>
        $"Not in {Lower(position)}: {courseCode} is unticked.";

    /// <summary>The hover line, while stepping, of a section left out because another of its component is pinned.</summary>
    /// <param name="position">The slate's position ("Slate 3 of 34").</param>
    /// <param name="pinnedLabel">The pinned section's name.</param>
    /// <returns>"Not in slate 3 of 34: CHEM 213 A is pinned."</returns>
    // approved wording (Greg, 2026-12-02)
    public static string NotInSlatePinnedTip(string position, string pinnedLabel) =>
        $"Not in {Lower(position)}: {pinnedLabel} is pinned.";

    /// <summary>The text with its first letter in lower case ("Slate 3 of 34" → "slate 3 of 34").</summary>
    private static string Lower(string text) => text.Length == 0 ? text : char.ToLowerInvariant(text[0]) + text[1..];

    /// <summary>The hover line of a section that cannot be part of any slate.</summary>
    /// <param name="label">The section's name.</param>
    /// <param name="watchName">The watch's name (or the course's code).</param>
    /// <param name="why">Why (<see cref="StrandedWhy"/>).</param>
    /// <returns>The sentence. Only the fallback for a section the narrative doesn't explain (<see cref="StrandedNarrativeTip"/>); "Even with the suggested move" went with the what-ifs (Greg, 2026-11-27).</returns>
    // approved wording (round 6)
    public static string StrandedTip(string label, string watchName, string why) =>
        $"{label} can't be part of any slate for {watchName}: {why}";

    /// <summary>The hover line of a pinned section that no slate can use.</summary>
    /// <param name="label">The section's name.</param>
    /// <param name="why">Why (<see cref="StrandedWhy"/>).</param>
    /// <returns>The sentence.</returns>
    // approved wording (round 3)
    public static string PinnedCantFitTip(string label, string why) => $"Pinned {label} can't be part of any slate: {why}";

    /// <summary>The hover line of a section of a course that cannot be taken even alone.</summary>
    /// <param name="courseCode">The course's code.</param>
    /// <param name="why">Why (<see cref="SelfFailWhy"/>).</param>
    /// <returns>The sentence.</returns>
    // approved wording (round 6d)
    public static string CourseCantBeTakenTip(string courseCode, string why) => $"{courseCode} can't be taken: {why}.";

    /// <summary>The hover line of a section of a course that cannot fit with the rest of the watch.</summary>
    /// <param name="courseCode">The course's code.</param>
    /// <param name="watchName">The watch's name.</param>
    /// <param name="why">Why: the campus reason, or null when no section fits around the other courses.</param>
    /// <returns>The sentence.</returns>
    // approved wording (round 6d)
    public static string CourseCantFitTip(string courseCode, string watchName, string? why) =>
        $"{courseCode} can't fit with the rest of {watchName}: {why ?? $"no {courseCode} section fits around the other courses"}.";

    /// <summary>The hover line of a section every slate uses because its component's other sections can't fit.</summary>
    /// <param name="label">The section's name.</param>
    /// <param name="courseCode">The course's code.</param>
    /// <param name="watchName">The watch's name.</param>
    /// <param name="move">With no full slate, "the suggested move" (<see cref="SuggestedMove"/>); null with a full slate.</param>
    /// <returns>The sentence.</returns>
    // approved wording (round 3; with no full slate, Greg 2026-11-27)
    public static string EssentialTip(string label, string courseCode, string watchName, string? move = null) =>
        move is null
            ? $"Every slate for {watchName} uses {label}: {courseCode}'s other sections can't fit. If it moves to a conflicting time, students lose every full slate."
            : $"Every slate for {watchName} would use {label}, even with {move}: {courseCode}'s other sections can't fit.";

    /// <summary>The hover line of a pinned section.</summary>
    /// <param name="label">The section's name.</param>
    /// <returns>The sentence.</returns>
    // approved wording (round 3)
    public static string PinnedTip(string label) => $"{label} is pinned: only slates with it count.";

    /// <summary>The hover line of the only section of its component.</summary>
    /// <param name="label">The section's name.</param>
    /// <param name="courseCode">The course's code.</param>
    /// <param name="componentWord">The component's name in lower case, or "section" for a course with fewer than two components.</param>
    /// <param name="noFullSlate">True when there is no full slate: the slates are ones a move would bring.</param>
    /// <returns>The sentence.</returns>
    // approved wording (round 3; with no full slate, Greg 2026-11-27)
    public static string OnlySectionTip(string label, string courseCode, string componentWord, bool noFullSlate = false) =>
        $"{label} is the only {courseCode} {componentWord}, so every slate {(noFullSlate ? "would use" : "uses")} it.";

    /// <summary>
    /// With no full slate, how the roles' hovers name what would bring slates back: "the suggested move", or "the
    /// suggested moves" for two separate problems (the roles are judged against the most complete partial slates,
    /// <see cref="Analysis.CountingSkipSets"/>). Null with a full slate, or when no role is judged.
    /// </summary>
    /// <param name="a">The analysis (made with the sections kept in place).</param>
    /// <returns>The phrase, or null.</returns>
    public static string? SuggestedMove(Analysis a) =>
        a.HasSlate || a.CountingSkipSets.Count == 0 ? null
        : a.Suggestions.ProblemCount == 2 ? "the suggested moves" : "the suggested move";

    /// <summary>The hover line of a section that is in at least one slate.</summary>
    /// <param name="label">The section's name.</param>
    /// <param name="watchName">The watch's name.</param>
    /// <returns>The sentence.</returns>
    // approved wording (round 3)
    public static string UsableTip(string label, string watchName) => $"{label} can be part of a slate for {watchName}.";

    /// <summary>The hover line of a section that fills no component.</summary>
    /// <param name="label">The section's name.</param>
    /// <returns>The sentence.</returns>
    // approved wording (round 6)
    public static string NotCountedTip(string label) => $"{label} isn't counted (no section type).";

    /// <summary>
    /// The hover line of a section whose course is left out of the slates because one of its components has no
    /// sections in the watch (rules 10 and 6d), e.g. "MANU330 L0A isn't counted: MANU330's lecture sections aren't in
    /// CHBE-Y2." approved wording (Greg, 2026-12-03).
    /// </summary>
    /// <param name="label">The section's name.</param>
    /// <param name="courseCode">The course's code.</param>
    /// <param name="componentWords">The missing components' names in lower case, e.g. ["lecture"].</param>
    /// <param name="watchName">The watch's name (already bold where wanted).</param>
    /// <returns>The sentence.</returns>
    public static string MissingComponentTip(string label, string courseCode, IReadOnlyList<string> componentWords, string watchName) =>
        $"{label} isn't counted: {courseCode}'s {JoinAnd(componentWords)} sections aren't in {watchName}.";

    /// <summary>
    /// A watch's name in bold, as <see cref="Helpers.InlineFormatter"/> markup, for the grid's hover lines (Greg,
    /// 2026-11-25: every mention of a watch's name is bold there). Asterisks inside the name are dropped, since the
    /// markup cannot carry them.
    /// </summary>
    /// <param name="watchName">The watch's name.</param>
    /// <returns>The marked-up name.</returns>
    public static string Bold(string watchName) => $"**{watchName.Replace("*", string.Empty)}**";
}
