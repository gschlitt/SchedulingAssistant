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
/// How a watch's line is marked, in every drag box and on the route's page (Greg, 2026-12-27): red worse, green better,
/// yellow no change, grey not known (checks still running, or not possible), a check for the user's own problem fixed. A
/// reason always stands beside the mark. Grey for "no change" was tried twice and dropped: it reads as "not working".
/// </summary>
public enum PlaceLook
{
    /// <summary>A red dot: the move makes something worse.</summary>
    Worse,

    /// <summary>A green check mark: the move fixes a problem the user set out to fix.</summary>
    Better,

    /// <summary>A green dot: the move makes something better, nothing worse.</summary>
    Improved,

    /// <summary>A yellow dot: checked, and nothing better or worse.</summary>
    Same,

    /// <summary>A grey dot: not known, as checks are still running or the watch could not be checked.</summary>
    Unknown,
}

/// <summary>One row of the box by the pointer: a mark, a name (a watch, or a kind of clash) and why the mark is what it is.</summary>
/// <param name="Look">The mark.</param>
/// <param name="Name">The watch's name, or "Instructor clash" / "Room clash"; empty for the line that several unchanged watches share.</param>
/// <param name="Reason">Why, e.g. "Strands CIVL204 101".</param>
public sealed record PlaceRow(PlaceLook Look, string Name, string Reason)
{
    /// <summary>Whether the mark is the red dot (the view shows one of five marks by these).</summary>
    public bool IsWorse => Look == PlaceLook.Worse;

    /// <summary>Whether the mark is the green check.</summary>
    public bool IsBetter => Look == PlaceLook.Better;

    /// <summary>Whether the mark is the green dot.</summary>
    public bool IsImproved => Look == PlaceLook.Improved;

    /// <summary>Whether the mark is the yellow dot.</summary>
    public bool IsSame => Look == PlaceLook.Same;

    /// <summary>Whether the mark is the grey dot.</summary>
    public bool IsUnknown => Look == PlaceLook.Unknown;
}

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
    // The route's page of the Access tab: approved wording (Greg, 2026-12-22), down to BackToStartTip.

    /// <summary>The heading over the watches the route checks.</summary>
    public const string CheckingHeading = "Checking";

    /// <summary>The heading over the route's steps.</summary>
    public const string StepsHeading = "Steps";

    /// <summary>The link on a step that undoes the steps after it.</summary>
    public const string BackToHere = "Back to here";

    /// <summary>What the last step says instead of the link.</summary>
    public const string YouAreHere = "(you are here)";

    /// <summary>The button that ends the route, before the finish.</summary>
    public const string StopHere = "Stop here";

    /// <summary>The same button at the finish.</summary>
    public const string EndDone = "Done";

    /// <summary>The button that undoes the whole route.</summary>
    public const string BackToStart = "Back to start";

    /// <summary>The hover of <see cref="StopHere"/> and <see cref="EndDone"/>.</summary>
    public const string EndTip = "Ends this. Your moves stay.";

    /// <summary>The hover of <see cref="BackToHere"/>.</summary>
    public const string BackToHereTip = "Undoes the steps after this one.";

    /// <summary>The hover of <see cref="BackToStart"/>.</summary>
    /// <param name="steps">How many steps it undoes.</param>
    /// <returns>"Undoes every change since you started, 3 steps."</returns>
    public static string BackToStartTip(int steps) =>
        $"Undoes every change since you started, {steps} {(steps == 1 ? "step" : "steps")}.";

    /// <summary>The ellipsis, written as an escape so the file's encoding cannot matter.</summary>
    private const string Ellipsis = "…";

    /// <summary>Beside a yellow dot: the watch was checked and is as it was.</summary>
    // approved wording (Greg, 2026-12-27)
    public const string NothingChangedText = "No change";

    /// <summary>Beside a grey dot: nothing found, but a check is still running (<see cref="CheckingSeats"/> then stands under the rows).</summary>
    // approved wording (Greg, 2026-12-27)
    public const string NothingChangedSoFarText = "No change so far";

    /// <summary>The dot between a spot's time and its verdict.</summary>
    private const string Dot = "·";

    /// <summary>Shown while the route's first work is being done, and for a verdict not yet known.</summary>
    public const string WorkingThisOut = "Working this out" + Ellipsis;

    /// <summary>The bar's line once the route is ready and nothing is held.</summary>
    public const string DragHint = "Drag the meeting: green spots fix it and harm nothing.";

    /// <summary>
    /// The bar's line once the route is ready and nothing is held, when the map is switched off (drag first, Greg,
    /// 2026-12-21): there are no green spots to point to.
    /// </summary>
    public const string DragHintNoMap = "Drag the meeting and rest on a place to see what it would do.";

    /// <summary>The page's line when a route to fix a watch's problem is ready: any of several sections could be dragged.</summary>
    // draft wording
    public const string FixHint = "Drag one of these sections and rest on a place to see what it would do.";

    /// <summary>
    /// The line for a place that fixes the problem and harms nothing so far, while later checks are still running (a
    /// verdict short of <see cref="JudgeStage.Full"/>): it must not claim that nothing got worse.
    /// </summary>
    public const string SolvedSoFarLine = "Fixes it; nothing worse so far.";

    /// <summary>The line for a place that does not fix the problem and harms nothing so far, while later checks are still running.</summary>
    public const string HarmsNothingSoFarLine = "Doesn't fix it; nothing worse so far.";

    /// <summary>The progress mark after a verdict whose seats are still being checked (<see cref="JudgeStage.Quick"/>).</summary>
    public const string CheckingSeats = "Checking seats" + Ellipsis;

    /// <summary>The progress mark after a verdict whose registration risk is still being checked (<see cref="JudgeStage.Seats"/>).</summary>
    public const string CheckingRegistration = "Checking registration" + Ellipsis;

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

    /// <summary>The same in the box of a plain drag, where there is no route to stop.</summary>
    // draft wording
    public const string FailedPlain = "Couldn't work this out.";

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

    /// <summary>The heading of a route begun with "I want to fix this", "Fixing PHYS111 B07, stranded in ENG-Y1".</summary>
    /// <param name="p">The problem to fix.</param>
    /// <param name="names">The name lookups.</param>
    /// <returns>The heading.</returns>
    // draft wording
    public static string FixHeading(RouteProblem p, GuidanceNames names)
    {
        string watch = names.Watch(p.WatchId ?? string.Empty);
        return p.Kind switch
        {
            RouteProblemKind.Stranded or RouteProblemKind.EveryFixStranded when p.SectionIds.Count > 0 =>
                $"Fixing {names.Section(p.SectionIds[0])}, stranded in {watch}",
            RouteProblemKind.Narrowed => $"Fixing the bottleneck in {watch}",
            RouteProblemKind.SeatShortage => $"Fixing the seat shortage in {watch}",
            _ => $"Fixing {watch}: no full slate",
        };
    }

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
        RouteProblemKind.RegistrationRisk => "Registration risk",
        RouteProblemKind.FewerSeats => "Fewer seats",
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
            HarmKind.SeatShortage => harm.WithWatchIds is { Count: > 0 } ? SeatsText(harm, names, "seats") : $"{watch}: {SeatsText(harm, names, "seats")}",
            HarmKind.RegistrationRisk => $"{watch}: {RiskText(harm.RiskNow, harm.RiskWas, harm)}",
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
    ///
    /// <para><b>A verdict still being worked out</b> (<see cref="SpotVerdict.IsComplete"/> false: the drag-first bar
    /// shows each stage as it comes, Greg, 2026-12-21) never says that nothing got worse, since a later stage may find
    /// a seat shortage or a registration risk: "Solved" and "Harms nothing" become their "so far" lines, and the line
    /// ends with what is still being checked (<see cref="CheckingSeats"/> or <see cref="CheckingRegistration"/>).</para>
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
        bool complete = verdict.IsComplete;
        string line = verdict.Rank switch
        {
            SpotRank.Solved => complete ? SolvedLine : SolvedSoFarLine,
            SpotRank.Swap => $"Swap with {(verdict.Swap is null ? string.Empty : names.Section(verdict.Swap.SectionId))}. "
                             + "Nothing TermPoint checks got worse; both moves are one undo step.",
            SpotRank.FixesWithNewProblems => FixesWithNewProblemsLead + harms,
            SpotRank.Worse => WorseLead + harms,
            SpotRank.HarmsNothing => complete ? HarmsNothingLine : HarmsNothingSoFarLine,
            // Not checked with no watch named: the judge found no watch covering the section (SpotJudge.Judge lists every
            // covering watch it could not check), so there was nothing to judge but clashes.
            _ when verdict.UncheckedWatchIds.Count == 0 => NoWatchLine,
            _ => NotCheckedLead + string.Join(", ", verdict.UncheckedWatchIds.Select(names.Watch)),
        };
        if (complete) return lead + line;
        string separator = line.EndsWith('.') ? " " : ". ";
        return lead + line + separator + (verdict.Stage == JudgeStage.Quick ? CheckingSeats : CheckingRegistration);
    }

    /// <summary>
    /// The rows of the box by the pointer while a meeting is held with the map off (Greg, 2026-12-21: watches listed
    /// with a colour so the user need not keep reading, alerted to issues): one row per watch, in the order given, red
    /// with its reasons when the move makes it worse, a green check when it fixes a problem the user set out to fix (a
    /// problem ticked in "Also fix", or the route's current watch problem; so "I need to move this" with nothing ticked
    /// shows only dots), a green dot when something else of it gets better, a yellow dot for no change, a grey dot while
    /// checks run or when it was not checked; a watch both worse and better gets both rows. Then one red row per clash. Every row says why (Greg,
    /// 2026-12-27). What is still running is said below (<see cref="PlaceFooter"/>). Draft reasons, except "Strands ..."
    /// (Greg's example).
    /// <para>What changed comes first; the watches with nothing to say share one last line, "No change: ELEC-Y3, CIVE-Y3"
    /// (Greg, 2026-12-28), so a section in many watches keeps a short box.</para>
    /// </summary>
    /// <param name="verdict">The place's verdict, or null while it is being worked out (no rows then).</param>
    /// <param name="watchIds">The watches to list, in a fixed order (the route's watches that cover the held section).</param>
    /// <param name="current">The problem the route is solving (its goals: see above).</param>
    /// <param name="names">The name lookups.</param>
    /// <param name="movedSectionId">The held section, so a clash names the other one.</param>
    /// <param name="statusOf">How far a watch could be checked, by id, to say why it was not; null when not known.</param>
    /// <param name="needsGoal">Whether only a Registration Goal is missing to check a watch's registration risk, by id; null for none.</param>
    /// <param name="notes">What else changes, by watch (<see cref="PlaceNotes"/>); null for nothing.</param>
    /// <param name="stillChecking">Whether a check the verdict doesn't know of is still running, so nothing is said to be unchanged yet.</param>
    /// <returns>The rows.</returns>
    public static IReadOnlyList<PlaceRow> PlaceRows(SpotVerdict? verdict, IReadOnlyList<string> watchIds, RouteProblem current,
        GuidanceNames names, string? movedSectionId, Func<string, WatchStatus>? statusOf = null, Func<string, bool>? needsGoal = null,
        IReadOnlyDictionary<string, PlaceNote>? notes = null, bool stillChecking = false)
    {
        if (verdict is null) return [];
        IReadOnlyList<RouteProblem> goals = !verdict.Fixes ? []
            : current.Kind == RouteProblemKind.Declared ? current.AlsoFix ?? [] : [current];
        return Fold(Rows(verdict.Harms, goals, verdict.GainList, watchIds, verdict.UncheckedWatchIds, verdict.IsComplete && !stillChecking,
            names, movedSectionId, statusOf, needsGoal, notes));
    }

    /// <summary>Puts the rows with nothing to say last, and makes one of them when there are several: "No change: ELEC-Y3, CIVE-Y3".</summary>
    private static IReadOnlyList<PlaceRow> Fold(IReadOnlyList<PlaceRow> rows)
    {
        static bool Unchanged(PlaceRow r) => r.Reason is NothingChangedText or NothingChangedSoFarText;
        var unchanged = rows.Where(Unchanged).ToList();
        if (unchanged.Count > 1)
            unchanged = [new PlaceRow(unchanged[0].Look, string.Empty, $"{unchanged[0].Reason}: {string.Join(", ", unchanged.Select(r => r.Name))}")];
        return [.. rows.Where(r => !Unchanged(r)), .. unchanged];
    }

    /// <summary>
    /// The red rows the quick check alone can give while the engine gets ready, in the words the full check will use: the
    /// watches that would have no full slate, or strand a section.
    /// </summary>
    /// <param name="changes">The touched watches' changes (<see cref="Services.Access.AccessChanges.WhatIf"/>).</param>
    /// <param name="names">The name lookups.</param>
    /// <returns>A row per watch that loses something; empty when none does.</returns>
    public static IReadOnlyList<PlaceRow> QuickLosses(IReadOnlyList<Services.Access.WatchChange> changes, GuidanceNames names) =>
        changes.Where(c => !c.TooLarge && !c.Incomplete && (c.FullSlate == false || c.LostAccess.Count > 0))
            .Select(c => new PlaceRow(PlaceLook.Worse, names.Watch(c.WatchId), Reason(c.FullSlate == false
                ? new Harm(HarmKind.NoFullSlate, c.WatchId, [])
                : new Harm(HarmKind.Stranded, c.WatchId, c.LostAccess.Select(s => s.Id).ToList()), names)))
            .ToList();

    /// <summary>
    /// The rows under "Checking" on the route's page: how each watch the route checks compares with the route's start,
    /// marked as the box by the pointer marks a place (<see cref="PlaceRows"/>), then a row per new clash.
    /// </summary>
    /// <param name="standing">Where the route stands.</param>
    /// <param name="names">Names the watches, sections, instructors and rooms.</param>
    /// <param name="statusOf">How far a watch could be checked, by id, to say why it was not; null when not known.</param>
    /// <param name="needsGoal">Whether only a Registration Goal is missing to check a watch's registration risk, by id; null for none.</param>
    /// <returns>The rows; empty when no watch covers what the route touched and nothing clashes.</returns>
    public static IReadOnlyList<PlaceRow> CheckingRows(DropResult standing, GuidanceNames names, Func<string, WatchStatus>? statusOf = null,
        Func<string, bool>? needsGoal = null)
    {
        var analysis = standing.Analysis;
        // A shared seat harm is listed under each watch it names: count it once, Rows spreads it again.
        var harms = analysis.WorseThanStart.Values.SelectMany(h => h).Distinct().Concat(standing.NewClashes).ToList();
        var watchIds = analysis.Checked.Select(w => w.TagId).ToList();
        var notes = standing.Hosted.Select(h => (h.Watch.TagId, Students: AccessText.HoldsText(h))).Where(h => h.Students is not null)
            .ToDictionary(h => h.TagId, h => new PlaceNote([], [], h.Students), StringComparer.Ordinal);
        return Rows(harms, standing.GoalsFixed, standing.Gains, watchIds, standing.UncheckedWatchIds, true, names, null, statusOf, needsGoal, notes);
    }

    /// <summary>The small line under <see cref="CheckingRows"/>: that no watch covers the section.</summary>
    /// <param name="standing">Where the route stands.</param>
    /// <returns>The line, or null when there is nothing to say.</returns>
    public static string? CheckingNote(DropResult standing) =>
        standing.UncheckedWatchIds.Count == 0 && standing.Analysis.Checked.Count == 0 ? NoWatchLine : null;

    /// <summary>Why a watch was not checked, beside its grey dot.</summary>
    /// <param name="status">How far it could be checked; <see cref="WatchStatus.Checked"/> means only its seats could not be.</param>
    /// <returns>The reason.</returns>
    // approved wording (Greg, 2026-12-27)
    private static string NotCheckedReason(WatchStatus? status) => status switch
    {
        WatchStatus.TooLarge => "Not checked: too many courses",
        WatchStatus.Incomplete => "Not checked: a course is missing a component",
        WatchStatus.NoGroups => "Not checked: no courses to take",
        WatchStatus.Checked => "Seats not checked",
        _ => "Not checked",
    };

    /// <summary>Beside the grey dot of a watch that only lacks a Registration Goal: the line of its page, without the full stop.</summary>
    public static readonly string RiskNeedsGoalReason = AccessText.RiskNeedsGoalText.TrimEnd('.');

    /// <summary>What <see cref="PlaceRows"/> and <see cref="CheckingRows"/> share: one row per watch (more when it is harmed and also better, or not fully checked), then the clashes.</summary>
    /// <param name="harms">The harms.</param>
    /// <param name="goalsFixed">The problems the user set out to fix that are fixed.</param>
    /// <param name="gains">What else is better, as the harms going back would do (<see cref="Improvement.WatchGains"/>).</param>
    /// <param name="watchIds">The watches to list, in order; others follow when something names them.</param>
    /// <param name="uncheckedIds">The watches that could not be judged: never said to be unchanged.</param>
    /// <param name="isComplete">Whether every check has run.</param>
    /// <param name="names">Names the watches, sections, instructors and rooms.</param>
    /// <param name="movedSectionId">The held section, left out of a clash's text; null to name both sections.</param>
    /// <param name="statusOf">How far a watch could be checked, by id; null when not known.</param>
    /// <param name="needsGoal">Whether only a Registration Goal is missing to check a watch's registration risk, by id; null for none.</param>
    /// <param name="notes">What changes beyond the harms and gains, by watch; null for nothing.</param>
    /// <returns>The rows.</returns>
    private static IReadOnlyList<PlaceRow> Rows(IEnumerable<Harm> harms, IReadOnlyList<RouteProblem> goalsFixed, IReadOnlyList<Harm> gains,
        IReadOnlyList<string> watchIds, IReadOnlyList<string> uncheckedIds, bool isComplete, GuidanceNames names, string? movedSectionId,
        Func<string, WatchStatus>? statusOf, Func<string, bool>? needsGoal, IReadOnlyDictionary<string, PlaceNote>? notes)
    {
        static string Sentence(IEnumerable<string> reasons)
        {
            string text = string.Join("; ", reasons);
            return char.ToUpperInvariant(text[0]) + text[1..];
        }

        static void Add(Dictionary<string, List<string>> to, string id, string reason)
        {
            if (!to.TryGetValue(id, out var reasons)) to[id] = reasons = [];
            reasons.Add(reason);
        }

        var worse = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        var clashes = new List<PlaceRow>();
        var seatsSaid = new HashSet<string>(StringComparer.Ordinal);   // the watches whose row gives students with a seat
        foreach (var harm in harms)
        {
            if (harm.Kind is HarmKind.InstructorClash or HarmKind.RoomClash)
            {
                string resource = harm.Kind == HarmKind.InstructorClash
                    ? names.Instructor(harm.ResourceId ?? string.Empty) : names.Room(harm.ResourceId ?? string.Empty);
                clashes.Add(new PlaceRow(PlaceLook.Worse, Name(harm.Kind), Clash(resource, harm, names, movedSectionId)));
                continue;
            }
            foreach (var id in SeatHarm.NamedWatchIds(harm))
            {
                Add(worse, id, Reason(harm, names));
                if (harm.Kind == HarmKind.SeatShortage) seatsSaid.Add(id);
            }
        }
        var fixedReasons = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        foreach (var goal in goalsFixed)
            if (goal.WatchId is { } id) Add(fixedReasons, id, FixedReason(goal, names));
        var better = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        foreach (var gain in gains)
            foreach (var id in SeatHarm.NamedWatchIds(gain))
            {
                Add(better, id, GainReason(gain, names));
                if (gain.Kind == HarmKind.SeatShortage) seatsSaid.Add(id);
            }
        var neither = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var (id, note) in notes ?? PlaceNotes.None)
        {
            foreach (var reason in note.Worse) Add(worse, id, reason);
            foreach (var reason in note.Better) Add(better, id, reason);
            if (note.Students is not { } students) continue;
            bool isSame = students is { Look: PlaceLook.Same, IsFewer: false };
            // a fix says what it gained, or that it gained nothing (Greg, 2026-12-29); its row has none of the check's own figures
            if (fixedReasons.ContainsKey(id) && (students.Look == PlaceLook.Improved || isSame && !seatsSaid.Contains(id)))
            {
                if (!isSame || goalsFixed.All(g => g.WatchId != id || g.Kind != RouteProblemKind.SeatShortage)) Add(fixedReasons, id, students.Text);
                continue;
            }
            if (isSame || seatsSaid.Contains(id)) continue;
            if (students.Look == PlaceLook.Worse) Add(worse, id, students.Text);
            else if (students.Look == PlaceLook.Improved) Add(better, id, students.Text);
            else neither[id] = students.Text;   // fewer, but the watch still meets its goal
        }

        var rows = new List<PlaceRow>();
        var listed = watchIds.Concat(worse.Keys.Concat(fixedReasons.Keys).Concat(better.Keys).Concat(uncheckedIds).Where(id => !watchIds.Contains(id)));
        foreach (var id in listed.Distinct(StringComparer.Ordinal))
        {
            bool any = false;
            if (worse.TryGetValue(id, out var bad)) { rows.Add(new PlaceRow(PlaceLook.Worse, names.Watch(id), Sentence(bad))); any = true; }
            if (fixedReasons.TryGetValue(id, out var good)) { rows.Add(new PlaceRow(PlaceLook.Better, names.Watch(id), Sentence(good))); any = true; }
            // the check already says what got better
            else if (better.TryGetValue(id, out var gained)) { rows.Add(new PlaceRow(PlaceLook.Improved, names.Watch(id), Sentence(gained))); any = true; }
            if (neither.TryGetValue(id, out var other)) { rows.Add(new PlaceRow(isComplete ? PlaceLook.Same : PlaceLook.Unknown, names.Watch(id), Sentence([other]))); any = true; }
            if (uncheckedIds.Contains(id)) rows.Add(new PlaceRow(PlaceLook.Unknown, names.Watch(id), NotCheckedReason(statusOf?.Invoke(id))));
            // as the watch's page says it (Greg, 2026-12-28); never "No change" for a watch whose risk was not looked at
            else if (isComplete && needsGoal?.Invoke(id) == true) rows.Add(new PlaceRow(PlaceLook.Unknown, names.Watch(id), RiskNeedsGoalReason));
            else if (!any) rows.Add(isComplete ? new PlaceRow(PlaceLook.Same, names.Watch(id), NothingChangedText)
                : new PlaceRow(PlaceLook.Unknown, names.Watch(id), NothingChangedSoFarText));
        }
        rows.AddRange(clashes);
        return rows;
    }

    /// <summary>
    /// The small line under the rows of the box by the pointer: what is still being worked out
    /// (Greg, 2026-12-21: said some other way than the coloured rows). "Working this out…" while nothing is known; the
    /// section in no watch; then the stage mark. Null when there is nothing to say.
    /// </summary>
    /// <param name="verdict">The place's verdict, or null while it is being worked out.</param>
    /// <param name="stillChecking">Whether a check the verdict doesn't know of is still running (the students figure, so it is seats that are being checked).</param>
    /// <returns>The line, or null.</returns>
    public static string? PlaceFooter(SpotVerdict? verdict, bool stillChecking = false)
    {
        if (verdict is null) return WorkingThisOut;
        var parts = new List<string>();
        if (verdict.Rank == SpotRank.NotChecked && verdict.UncheckedWatchIds.Count == 0) parts.Add(NoWatchLine);
        if (!verdict.IsComplete) parts.Add(verdict.Stage == JudgeStage.Quick ? CheckingSeats : CheckingRegistration);
        else if (stillChecking) parts.Add(CheckingSeats);
        return parts.Count == 0 ? null : string.Join(" ", parts);
    }

    /// <summary>
    /// A seat shortage in students, as the problem list has it (Greg, 2026-12-27): "Seats for 402 of 410 students (was 410)",
    /// a shared one with its watches, "Seats for 402 of 410 students in ENG-Y1 and MANU-Y3 (was 410)". More seats can be
    /// needed though no fewer students have one (a student short in two courses instead of one); then the seats are said.
    /// </summary>
    /// <param name="harm">The shortage.</param>
    /// <param name="names">The name lookups.</param>
    /// <param name="seats">"Seats", or "seats" inside a sentence.</param>
    /// <returns>The clause.</returns>
    // approved wording (Greg, 2026-12-27)
    private static string SeatsText(Harm harm, GuidanceNames names, string seats)
    {
        string where = SharedBy(harm, names);
        if (harm.Seated is { } now && !(harm.SeatedWas <= now.Seated))
            return $"{seats} for {N(now.Seated)} of {N(now.Students)} students{where}{(harm.SeatedWas is { } was ? $" (was {N(was)})" : string.Empty)}";
        int more = (harm.SeatsNow ?? 0) - (harm.SeatsWas ?? 0);
        return $"{(seats == "Seats" ? "Needs" : "needs")} {N(more)} more {(more == 1 ? "seat" : "seats")} to seat everyone{where}";
    }

    /// <summary>A seat shortage that eased, as <see cref="SeatsText"/> says one that grew: "Seats for 410 of 410 students (was 402)".</summary>
    /// <param name="undone">The shortage that going back would do: its "was" is the better figure.</param>
    /// <param name="names">The name lookups.</param>
    /// <returns>The clause.</returns>
    // approved wording (Greg, 2026-12-27)
    private static string MoreSeatedText(Harm undone, GuidanceNames names)
    {
        string where = SharedBy(undone, names);
        if (undone.Seated is { } before && undone.SeatedWas is { } better && better > before.Seated)
            return $"Seats for {N(better)} of {N(before.Students)} students{where} (was {N(before.Seated)})";
        int fewer = (undone.SeatsNow ?? 0) - (undone.SeatsWas ?? 0);
        return $"Needs {N(fewer)} fewer {(fewer == 1 ? "seat" : "seats")} to seat everyone{where}";
    }

    /// <summary>" in ENG-Y1 and MANU-Y3" for a shortage watches share; empty for a watch's own.</summary>
    private static string SharedBy(Harm harm, GuidanceNames names) =>
        harm.WithWatchIds is { Count: > 0 } ? " in " + JoinAnd(SeatHarm.NamedWatchIds(harm).Select(names.Watch).ToList()) : string.Empty;

    /// <summary>
    /// How many students a typical signup leaves out, and how many before: "about 27 of 446 students could be left without a
    /// full slate (was 0)". A watch without a Registration Goal has only a made-up number of students, so it is given as
    /// a share: "about 12% of students could ... (was 5%)".
    /// </summary>
    /// <param name="left">The average number left out.</param>
    /// <param name="before">The average number before.</param>
    /// <param name="harm">The registration risk they belong to.</param>
    /// <returns>The clause.</returns>
    // approved wording (Greg, 2026-12-28); the share is a draft
    private static string RiskText(double? left, double? before, Harm harm)
    {
        string of = harm.Basis == GuidanceBasis.Seats ? $" of {N(harm.Cohort ?? 0)} students" : " of students";
        return $"about {RiskFigure(left, harm)}{of} could be left without a full slate (was {RiskFigure(before, harm)})";
    }

    /// <summary>A lower registration risk, from the harm that going back would do: <see cref="RiskText"/>, or that there is none now.</summary>
    // draft wording for none
    private static string RiskGainText(Harm undone) =>
        RiskFigure(undone.RiskWas, undone) is "0" or "0%"
            ? $"No registration risk now (was about {RiskFigure(undone.RiskNow, undone)}{(undone.Basis == GuidanceBasis.Seats ? $" of {N(undone.Cohort ?? 0)}" : " of")} students)"
            : $"Registration risk: {RiskText(undone.RiskWas, undone.RiskNow, undone)}";

    /// <summary>
    /// An average number left out as a whole number, or as a share of a made-up number of students. Halves round up: two
    /// averages a whole student apart (the least that counts as harm) then never read the same.
    /// </summary>
    private static string RiskFigure(double? left, Harm harm) =>
        harm.Basis == GuidanceBasis.Seats ? N((int)Math.Round(left ?? 0, MidpointRounding.AwayFromZero))
        : $"{Math.Round(100 * (left ?? 0) / Math.Max(1, harm.Cohort ?? 1), MidpointRounding.AwayFromZero)}%";

    /// <summary>A count with thousands separators.</summary>
    private static string N(int n) => n.ToString("N0", System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>Why a harm makes its watch worse, without the watch's name ("Strands CIVL204 101"). Draft wording.</summary>
    private static string Reason(Harm harm, GuidanceNames names)
    {
        string sections = string.Join(", ", harm.SectionIds.Select(names.Section));
        return harm.Kind switch
        {
            HarmKind.Stranded or HarmKind.EveryFixStranded => $"Strands {sections}",
            HarmKind.NoFullSlate => "No full slate",
            HarmKind.MoreMoves => $"Needs {harm.MovesNow} moves (was {harm.MovesWas})",
            HarmKind.Narrowing => $"Bottleneck: {sections}",
            HarmKind.SeatShortage => SeatsText(harm, names, "Seats"),
            HarmKind.RegistrationRisk => $"Registration risk: {RiskText(harm.RiskNow, harm.RiskWas, harm)}",
            _ => Name(harm.Kind),
        };
    }

    /// <summary>Why a watch is better, from the harm that going back would do, whose "was" is the better figure ("No longer strands CIVL204 101").</summary>
    // approved wording (Greg, 2026-12-27)
    private static string GainReason(Harm undone, GuidanceNames names)
    {
        string sections = string.Join(", ", undone.SectionIds.Select(names.Section));
        return undone.Kind switch
        {
            HarmKind.Stranded or HarmKind.EveryFixStranded => $"No longer strands {sections}",
            HarmKind.NoFullSlate => "Has a full slate",
            HarmKind.MoreMoves => $"Needs {undone.MovesWas} {(undone.MovesWas == 1 ? "move" : "moves")}" + (undone.MovesNow is { } moves ? $" (was {moves})" : string.Empty),
            HarmKind.Narrowing => $"Bottleneck eased: {sections}",
            HarmKind.SeatShortage => MoreSeatedText(undone, names),
            HarmKind.RegistrationRisk => RiskGainText(undone),
            _ => Name(undone.Kind),
        };
    }

    /// <summary>What fixing a problem does for its watch ("No longer strands CIVL204 101"). Draft wording.</summary>
    private static string FixedReason(RouteProblem problem, GuidanceNames names)
    {
        string sections = string.Join(", ", problem.SectionIds.Select(names.Section));
        return problem.Kind switch
        {
            RouteProblemKind.Stranded or RouteProblemKind.EveryFixStranded => $"No longer strands {sections}",
            RouteProblemKind.NoFullSlate => "Has a full slate",
            RouteProblemKind.Narrowed => $"Bottleneck eased: {sections}",
            RouteProblemKind.SeatShortage => "Seat shortage fixed",
            _ => "Fixed",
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
        if (result.Next is null && analysis.WorseProblems.Count == 0 && result.NewClashes.Count > 0)
            return "Next: " + HarmsText(result.NewClashes, names, movedSectionId);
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
