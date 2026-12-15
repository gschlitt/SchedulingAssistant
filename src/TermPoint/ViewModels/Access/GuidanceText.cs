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
        string status = result.IsDone ? Done : NextLine(result, names, movedSectionId);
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
