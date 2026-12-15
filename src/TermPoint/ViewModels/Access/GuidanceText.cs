using TermPoint.Services;
using TermPoint.Services.Access.Guidance;

namespace TermPoint.ViewModels.Access;

/// <summary>
/// Looks names up for the guidance sentences. Each function takes an id and returns what the user reads; a function
/// may fall back to the id's own text when it knows nothing better.
/// </summary>
/// <param name="Section">A section's name as the grid tile shows it (course code and section code).</param>
/// <param name="Watch">A watch's name (its tag's name).</param>
/// <param name="Instructor">An instructor's name, or empty when unknown.</param>
/// <param name="Room">A room's name, or empty when unknown.</param>
public sealed record GuidanceNames(
    Func<string, string> Section, Func<string, string> Watch, Func<string, string> Instructor, Func<string, string> Room);

/// <summary>
/// The words of the "I need to move this" route: the problem names, the heading, the line for the spot under the
/// pointer and the line after a drop. Pure and static, so the wording can be tested and changed in one place.
///
/// <para><b>Draft wording, awaiting Greg's approval</b>, except the problem names ("No full slate", "Stranded",
/// "Bottleneck", "Seat shortage", "Registration risk", "Exposure risk", "Instructor clash", "Room clash", "Not
/// checked"), which are approved. Every sentence built here is built from these constants.</para>
/// </summary>
public static class GuidanceText
{
    /// <summary>The ellipsis, written as an escape so the file's encoding cannot matter.</summary>
    private const string Ellipsis = "…";

    /// <summary>The dot between a spot's time and its verdict.</summary>
    private const string Dot = "·";

    /// <summary>Shown while the route's first work is being done, and for a verdict not yet known.</summary>
    public const string WorkingThisOut = "Working this out" + Ellipsis;

    /// <summary>The bar's line once the route is ready and nothing is held.</summary>
    public const string DragHint = "Drag the meeting: green spots fix it and harm nothing.";

    /// <summary>
    /// The end of the bar's heading when the user ticked problems to fix too: ", also fixing: Stranded" (each kind's
    /// name once, in order); empty when none was ticked.
    /// </summary>
    /// <param name="problems">The ticked problems.</param>
    /// <returns>The text to append to <see cref="Heading"/>.</returns>
    public static string AlsoFixing(IReadOnlyList<RouteProblem> problems) =>
        problems.Count == 0 ? string.Empty : ", also fixing: " + string.Join(", ", problems.Select(p => Name(p.Kind)).Distinct());

    /// <summary>
    /// The end of the bar's heading while the map moves a pattern (every meeting of a section that starts at the same
    /// time): ", moving the MWF pattern", or ", moving the TR pattern of PHYS111 B07" for another section's. Approved
    /// wording (Greg, 2026-12-15). Days use the grid's letters (M T W R F, Sa, Su).
    /// </summary>
    /// <param name="days">The pattern's stored days (1 = Monday), in order.</param>
    /// <param name="otherSectionName">The section's name when it is not the route's own section; null otherwise.</param>
    /// <returns>The text to append to the heading.</returns>
    public static string PatternNote(IReadOnlyList<int> days, string? otherSectionName) =>
        $", moving the {string.Concat(days.Select(GridView.FoldedDayStrip.Letter))} pattern"
        + (otherSectionName is null ? string.Empty : " of " + otherSectionName);

    /// <summary>The bar's line when the background work failed.</summary>
    public const string Failed = "Couldn't work this out. Stop and try again.";

    /// <summary>The line after a drop when nothing is left.</summary>
    public const string Done = "Done: it's moved and nothing TermPoint checks got worse.";

    /// <summary>The line for a spot that fixes the problem and harms nothing.</summary>
    public const string SolvedLine = "Solved. Nothing TermPoint checks got worse.";

    /// <summary>The line for a spot that does not fix the problem but harms nothing.</summary>
    public const string HarmsNothingLine = "Harms nothing, but doesn't fix it.";

    /// <summary>The start of the line for a spot that fixes it with new problems.</summary>
    public const string FixesWithNewProblemsLead = "Fixes it, new problems. ";

    /// <summary>The start of the line for a spot that makes things worse.</summary>
    public const string WorseLead = "Worse. ";

    /// <summary>The start of the line for a spot that cannot be judged.</summary>
    public const string NotCheckedLead = "Can't judge. Not checked: ";

    /// <summary>
    /// The line for a spot of a section no watch covers (for example one shown because its instructor is overlaid), so
    /// only instructor and room clashes are judged. Approved wording (Greg, 2026-12-15).
    /// </summary>
    public const string NoWatchLine = "No watch covers this section; only clashes are checked.";

    /// <summary>The start of the line saying the map did not show something.</summary>
    public const string CheckLead = "Check: the map didn't show this";

    /// <summary>The end of the line saying the map did not show something.</summary>
    public const string CheckTail = ". Undo takes it back.";

    /// <summary>The route's heading, "Moving ENGR120 A01 (Mon 9:00)".</summary>
    /// <param name="sectionName">The section as the tile shows it.</param>
    /// <param name="day">The meeting's stored day (1 = Monday).</param>
    /// <param name="startMinutes">The meeting's start, in minutes from midnight.</param>
    /// <returns>The heading.</returns>
    public static string Heading(string sectionName, int day, int startMinutes) =>
        $"Moving {sectionName} ({TimeOf(day, startMinutes)})";

    /// <summary>A day and time, "Mon 9:00".</summary>
    /// <param name="day">The stored day (1 = Monday).</param>
    /// <param name="startMinutes">The start, in minutes from midnight.</param>
    /// <returns>The text.</returns>
    public static string TimeOf(int day, int startMinutes) =>
        $"{MeetingMover.DayName(day)} {MeetingMover.FormatTime(startMinutes)}";

    /// <summary>The name of a kind of harm, as the bar says it.</summary>
    /// <param name="kind">The harm's kind.</param>
    /// <returns>The name.</returns>
    public static string Name(HarmKind kind) => kind switch
    {
        HarmKind.NoFullSlate or HarmKind.MoreMoves => "No full slate",
        HarmKind.Stranded or HarmKind.EveryFixStranded => "Stranded",
        HarmKind.Narrowing => "Bottleneck",
        HarmKind.SeatShortage => "Seat shortage",
        HarmKind.RegistrationRisk => "Registration risk",
        HarmKind.InstructorClash => "Instructor clash",
        HarmKind.RoomClash => "Room clash",
        _ => "Not checked",
    };

    /// <summary>The name of a kind of route problem.</summary>
    /// <param name="kind">The problem's kind.</param>
    /// <returns>The name; empty for a declared problem, which is worded by its section.</returns>
    public static string Name(RouteProblemKind kind) => kind switch
    {
        RouteProblemKind.NoFullSlate => "No full slate",
        RouteProblemKind.Stranded or RouteProblemKind.EveryFixStranded => "Stranded",
        RouteProblemKind.Narrowed => "Bottleneck",
        RouteProblemKind.SeatShortage => "Seat shortage",
        _ => string.Empty,
    };

    /// <summary>One harm as a clause, "Stranded: Enviro Y2, ENGR120 A01".</summary>
    /// <param name="harm">The harm.</param>
    /// <param name="names">The name lookups.</param>
    /// <param name="movedSectionId">The section that moved, so a clash names the other one; null names both.</param>
    /// <returns>The clause.</returns>
    public static string HarmText(Harm harm, GuidanceNames names, string? movedSectionId = null)
    {
        string watch = harm.WatchId is null ? string.Empty : names.Watch(harm.WatchId);
        string sections = string.Join(", ", harm.SectionIds.Select(names.Section));
        string detail = harm.Kind switch
        {
            HarmKind.MoreMoves => $"{watch} now needs {harm.MovesNow} moves (was {harm.MovesWas})",
            HarmKind.NoFullSlate => watch,
            HarmKind.Stranded or HarmKind.EveryFixStranded or HarmKind.Narrowing => $"{watch}, {sections}",
            HarmKind.InstructorClash => Clash(names.Instructor(harm.ResourceId ?? string.Empty), harm, names, movedSectionId),
            HarmKind.RoomClash => Clash(names.Room(harm.ResourceId ?? string.Empty), harm, names, movedSectionId),
            HarmKind.SeatShortage => $"{watch}: {harm.SeatsNow} short",
            HarmKind.RegistrationRisk => $"{watch}: about {Math.Max(1, (int)Math.Round((harm.RiskNow ?? 0) - (harm.RiskWas ?? 0)))} more",
            _ => watch,
        };
        return $"{Name(harm.Kind)}: {detail}";
    }

    /// <summary>The detail of a clash: the resource and the other section, "Dr Lee, with ENGR120 A02".</summary>
    private static string Clash(string resource, Harm harm, GuidanceNames names, string? movedSectionId)
    {
        var others = harm.SectionIds.Where(id => id != movedSectionId).Select(names.Section).ToList();
        string with = others.Count == 0 ? string.Empty : $"with {string.Join(" and ", others)}";
        return string.Join(", ", new[] { resource, with }.Where(t => t.Length > 0));
    }

    /// <summary>Harms as one text, clauses joined by "; ".</summary>
    /// <param name="harms">The harms.</param>
    /// <param name="names">The name lookups.</param>
    /// <param name="movedSectionId">The section that moved (see <see cref="HarmText"/>).</param>
    /// <returns>The text.</returns>
    public static string HarmsText(IEnumerable<Harm> harms, GuidanceNames names, string? movedSectionId = null) =>
        string.Join("; ", harms.Select(h => HarmText(h, names, movedSectionId)));

    /// <summary>
    /// The line for the spot under the pointer, led by the spot's time: "Tue 10:30 · Solved. ...".
    /// </summary>
    /// <param name="day">The spot's stored day.</param>
    /// <param name="startMinutes">The spot's start, in minutes from midnight.</param>
    /// <param name="verdict">The verdict, or null while it is not worked out.</param>
    /// <param name="names">The name lookups.</param>
    /// <param name="movedSectionId">The section being moved.</param>
    /// <returns>The line.</returns>
    public static string VerdictLine(int day, int startMinutes, SpotVerdict? verdict, GuidanceNames names, string? movedSectionId = null)
    {
        string lead = $"{TimeOf(day, startMinutes)} {Dot} ";
        if (verdict is null) return lead + WorkingThisOut;
        string harms = HarmsText(verdict.Harms, names, movedSectionId);
        return lead + verdict.Rank switch
        {
            SpotRank.Solved => SolvedLine,
            SpotRank.Swap => $"Swap with {(verdict.Swap is null ? string.Empty : names.Section(verdict.Swap.SectionId))}. "
                             + "Nothing TermPoint checks got worse; both moves are one undo step.",
            SpotRank.FixesWithNewProblems => FixesWithNewProblemsLead + harms,
            SpotRank.Worse => WorseLead + harms,
            SpotRank.HarmsNothing => HarmsNothingLine,
            // Not checked with no watch named: the judge found no watch covering the section (SpotJudge.Judge lists every
            // covering watch it could not check), so there was nothing to judge but clashes.
            _ when verdict.UncheckedWatchIds.Count == 0 => NoWatchLine,
            _ => NotCheckedLead + string.Join(", ", verdict.UncheckedWatchIds.Select(names.Watch)),
        };
    }

    /// <summary>
    /// The line after a drop: what the map got wrong (if anything), then "Done" or the next problem.
    /// </summary>
    /// <param name="result">What the drop did.</param>
    /// <param name="names">The name lookups.</param>
    /// <param name="movedSectionId">The section that was moved.</param>
    /// <returns>The line.</returns>
    public static string AfterDrop(DropResult result, GuidanceNames names, string? movedSectionId = null)
    {
        string status = result.IsDone ? DoneLine(result.Fixed, names) : NextLine(result, names, movedSectionId);
        return result.Disagreements.Count == 0 ? status : DisagreementLine(result.Disagreements, names, movedSectionId) + " " + status;
    }

    /// <summary>The line saying the map did not show something: "Check: the map didn't show this: {harms}. Undo takes it back."</summary>
    /// <param name="disagreements">What the promise got wrong.</param>
    /// <param name="names">The name lookups.</param>
    /// <param name="movedSectionId">The section that was moved.</param>
    /// <returns>The line.</returns>
    public static string DisagreementLine(IReadOnlyList<Disagreement> disagreements, GuidanceNames names, string? movedSectionId = null)
    {
        var harms = disagreements.Where(d => d.Kind == DisagreementKind.HarmMissing && d.Harm is not null).Select(d => d.Harm!).ToList();
        return harms.Count == 0
            ? CheckLead + CheckTail
            : $"{CheckLead}: {HarmsText(harms, names, movedSectionId)}{CheckTail}";
    }

    /// <summary>The end of every done line that names what it fixed.</summary>
    private const string DoneTail = ". Nothing TermPoint checks got worse.";

    /// <summary>
    /// The line when the route is done, naming the problems the user chose to fix (approved wording, Greg, 2026-12-15):
    /// for "I need to move this" with ticks, "Done: it's moved and no longer stranded in BMEG-Y2. Nothing TermPoint
    /// checks got worse." (strandings share one clause; other kinds add theirs, joined with "and"); for a watch
    /// problem's route, "Done: BMEG230 L1C is no longer stranded in BMEG-Y2. Nothing TermPoint checks got worse.";
    /// with no tick, <see cref="Done"/>.
    /// </summary>
    /// <param name="fixedProblems">What the route fixed (<see cref="DropResult.Fixed"/>): its root first, then the ticked problems.</param>
    /// <param name="names">The name lookups.</param>
    /// <returns>The line.</returns>
    public static string DoneLine(IReadOnlyList<RouteProblem> fixedProblems, GuidanceNames names)
    {
        if (fixedProblems.Count == 0) return Done;
        if (fixedProblems[0].Kind != RouteProblemKind.Declared) return $"Done: {FixedClause(fixedProblems[0], names)}{DoneTail}";

        var ticked = fixedProblems.Skip(1).ToList();
        if (ticked.Count == 0) return Done;
        static bool IsStranding(RouteProblem p) => p.Kind is RouteProblemKind.Stranded or RouteProblemKind.EveryFixStranded;
        var clauses = new List<string>();
        var strandedIn = ticked.Where(IsStranding).Select(p => names.Watch(p.WatchId ?? string.Empty)).Distinct().ToList();
        if (strandedIn.Count > 0) clauses.Add("no longer stranded in " + JoinAnd(strandedIn));
        clauses.AddRange(ticked.Where(p => !IsStranding(p)).Select(p => FixedClause(p, names)).Distinct());
        return $"Done: it's moved and {JoinAnd(clauses)}{DoneTail}";
    }

    /// <summary>A fixed watch problem as a clause, "BMEG-Y2 has a full slate again".</summary>
    /// <param name="p">The problem.</param>
    /// <param name="names">The name lookups.</param>
    /// <returns>The clause.</returns>
    private static string FixedClause(RouteProblem p, GuidanceNames names)
    {
        string watch = names.Watch(p.WatchId ?? string.Empty);
        return p.Kind switch
        {
            RouteProblemKind.Stranded or RouteProblemKind.EveryFixStranded when p.SectionIds.Count > 0 =>
                $"{names.Section(p.SectionIds[0])} is no longer stranded in {watch}",
            RouteProblemKind.NoFullSlate => $"{watch} has a full slate again",
            RouteProblemKind.Narrowed => $"the bottleneck in {watch} is gone",
            RouteProblemKind.SeatShortage => $"{watch} is no longer short of seats",
            _ => $"{watch} is fixed",
        };
    }

    /// <summary>Joins phrases as "a", "a and b", "a, b and c".</summary>
    private static string JoinAnd(IReadOnlyList<string> parts) =>
        parts.Count <= 1 ? string.Join(string.Empty, parts) : string.Join(", ", parts.Take(parts.Count - 1)) + " and " + parts[^1];

    /// <summary>"Next: ..." for the problem the route has now.</summary>
    private static string NextLine(DropResult result, GuidanceNames names, string? movedSectionId)
    {
        var analysis = result.Analysis;
        if (result.Next is null)
            return analysis.WorseProblems.Count > 1
                ? $"Next: {analysis.WorseProblems.Count} watches got worse: "
                  + string.Join(", ", analysis.WorseProblems.Select(p => names.Watch(p.WatchId ?? string.Empty)))
                : DragHint;
        var p = result.Next;
        switch (p.Kind)
        {
            case RouteProblemKind.WorseThanStart when p.WatchId is not null && analysis.WorseThanStart.TryGetValue(p.WatchId, out var harms):
                return "Next: " + HarmsText(harms, names, movedSectionId);
            case RouteProblemKind.Declared when result.RootLeft.Count > 0:
                return "Next: " + string.Join("; ", result.RootLeft.Select(left => ProblemText(left, names)));
            case RouteProblemKind.Declared:
                return $"Next: move {names.Section(p.SectionIds[0])} off {TimeOf(p.Day ?? 0, p.StartMinutes ?? 0)}";
            default:
                return "Next: " + ProblemText(p, names);
        }
    }

    /// <summary>A watch problem as "{Name}: {watch}, {sections}" (only the watch for no full slate and seat shortage).</summary>
    /// <param name="p">The problem.</param>
    /// <param name="names">The names to use.</param>
    /// <returns>The text, without the "Next: " prefix.</returns>
    internal static string ProblemText(RouteProblem p, GuidanceNames names)
    {
        string watch = p.WatchId is null ? string.Empty : names.Watch(p.WatchId);
        string name = p.Kind == RouteProblemKind.WorseThanStart ? "Worse than at the start" : Name(p.Kind);
        var parts = new[] { watch, p.Kind is RouteProblemKind.NoFullSlate or RouteProblemKind.SeatShortage
            ? string.Empty : string.Join(", ", p.SectionIds.Select(names.Section)) }.Where(t => t.Length > 0);
        return $"{name}: {string.Join(", ", parts)}";
    }
}
