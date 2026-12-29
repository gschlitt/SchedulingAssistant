using TermPoint.Models;
using TermPoint.Services.Access;

namespace TermPoint.ViewModels.Access;

/// <summary>
/// The words of one watch's change: the line, whether it was collapsed, and (when collapsed) the full list behind ▸.
/// </summary>
/// <param name="Line">The events joined with " · ", e.g. "Has a full slate again · CIVL315 joined the watch".</param>
/// <param name="Details">When the line was collapsed: the full list of section changes, one course per line; empty otherwise.</param>
public sealed record ChangeText(string Line, IReadOnlyList<string> Details)
{
    /// <summary>Whether the line was collapsed (more than <see cref="AccessText.MaxNamedSections"/> sections) and has a ▸ list.</summary>
    public bool IsCollapsed => Details.Count > 0;
}

/// <summary>
/// One watch's line in the drag box or the section card's "If applied:" area: the watch's name (shown bold) and its
/// change in the "would" form.
/// </summary>
/// <param name="Watch">The watch's name.</param>
/// <param name="Text">The change, e.g. "would add access to 9 sections".</param>
/// <param name="Look">
/// The dot the browser demo's drag box puts before the line (<see cref="PlaceLook"/>, never the check): red for any loss
/// (<see cref="WatchChange.HasLoss"/>), else green for a gain, else yellow; grey when the watch could not
/// be checked (Greg, 2026-12-27). The text is its reason.
/// </param>
public sealed record WhatIfLine(string Watch, string Text, PlaceLook Look = PlaceLook.Same)
{
    /// <summary>Whether the change is a loss for the watch.</summary>
    public bool IsLoss => Look == PlaceLook.Worse;

    /// <inheritdoc/>
    public override string ToString() => $"{Watch}: {Text}";
}

/// <summary>How many students a watch would hold after an edit, for the drag box (<see cref="AccessText.WouldHoldText"/>).</summary>
/// <param name="Text">The words, e.g. "would hold 452 students (470 now)".</param>
/// <param name="Look">Worse, better or no change.</param>
/// <param name="IsFewer">Whether it is fewer than now, also when that is no loss because the watch still meets its goal.</param>
public sealed record StudentsFigure(string Text, PlaceLook Look, bool IsFewer = false);

/// <summary>
/// The wording of the change lines (design revision "reporting by change", 2026-11-30): the blue line under a watch's
/// name (the change since the starting point) and, with "would", the drag box and the section card's "If applied:"
/// lines (the change one edit would make).
/// </summary>
public static partial class AccessText
{
    /// <summary>The start of a watch's shares line, before the other watches' names ("Shares sections with CPEN-Y3 and ELEC-Y2.").</summary>
    // approved wording (reporting-by-change revision, "Shares line")
    public const string SharesLead = "Shares sections with ";

    /// <summary>The shares line's link: adds the other watches' tags to the grid's tag filter.</summary>
    // approved wording (Greg, 2026-12-02)
    public const string AddToViewText = "Add to view";

    /// <summary>The shares line's hover.</summary>
    // approved wording (reporting-by-change revision, "Shares line")
    public const string SharesTip = "Sections both watches can use.";

    /// <summary>The hover of a watch's change box (the blue lines since the starting point).</summary>
    // approved wording (Greg, 2026-12-01)
    public const string ChangesTip =
        "Changes since your last save: what your edits have done for this watch's students, compared with the schedule " +
        "as it was last saved (or opened, or refreshed). Undo and redo update it, and an edit that puts something back " +
        "cancels out. Saving starts afresh and clears it.";

    /// <summary>The heading above the section card's change lines.</summary>
    // approved wording (reporting-by-change revision, "Section card before Apply")
    public const string IfAppliedHeading = "If applied:";

    /// <summary>A change line naming more sections than this is collapsed to counts with a ▸ list (Greg's answer 3).</summary>
    public const int MaxNamedSections = 4;

    /// <summary>
    /// Words one watch's change, events in the order of the revision's table (full slate, closer or further, courses,
    /// depends on a section, campuses, sections), joined with " · ". The plain form ("No full slate now") speaks of the
    /// change since the starting point; the <paramref name="would"/> form ("would have no full slate") of an edit not
    /// yet made, and starts in lower case so it can follow the watch's name ("MECH-Y2: would add access to 9 sections").
    /// <para>The plain form leads with the change in students when there is one ("30 → 48 students",
    /// <see cref="StudentsChangeText"/>) and ends with the change in full slates ("8 → 24 full slates"), which matters
    /// less (Greg, 2026-12-27; it led before). The number of full slates leads the would form always (Greg, 2026-12-02), so the drag box and the card answer for every watch they touch, changed or not
    /// ("still 34 full slates", "still no full slate · 6 of 8 courses fit", "too many courses to check").</para>
    /// </summary>
    /// <param name="inputs">The semester view the later point was analysed on (for course codes).</param>
    /// <param name="change">The change; may be empty only in the would form.</param>
    /// <param name="would">True for the what-if form.</param>
    /// <param name="seats">
    /// In the plain form, the students figure that leads (<see cref="StudentsChangeText"/>), or null when the number did not
    /// change or is not known. Not used in the would form.
    /// </param>
    /// <returns>The line and, when it was collapsed, its full list.</returns>
    // approved wording (reporting-by-change table, Greg 2026-11-30); the "would" forms follow the table with "would"
    // as the revision says (the drag box's "would add access to 9 sections" is approved; the rest are derived)
    public static ChangeText ChangeLine(AccessInputs inputs, WatchChange change, bool would, string? seats = null)
    {
        var events = new List<string>();
        var c = change;

        // approved wording (Greg, 2026-12-03): as the panel's "Too many courses to check" and "Incomplete:" say it.
        if (c.TooLarge || c.Incomplete)
            return new ChangeText(!would ? string.Empty : c.TooLarge ? "too many courses to check" : "Incomplete: not checked", []);

        if (!would && seats is not null) events.Add(seats);

        // approved wording (Greg, 2026-12-02): "now", not "again" (the watch may never have had one), and a gain says
        // what it strands, so later moves show as that count changing.
        if (c.FullSlate is bool gained)
        {
            if (c.SingleSection)
                events.Add(gained
                    ? (would ? "its sections would fit together" : "Its sections fit together now")
                    : (would ? "its sections would no longer fit together" : "Its sections no longer fit together"));
            else
                events.Add(gained
                    ? (would ? $"would have {SlateCountText(c.SlatesNow, c.CappedNow)}" : "Has a full slate now")
                    : (would ? "would have no full slate" : "No full slate now"));
            if (gained && c.StrandedNow > 0)
                events.Add(Plural(c.StrandedNow, "section stranded", "sections stranded"));
        }

        else if (would)
        {
            // approved wording (Greg, 2026-12-02): the level leads every what-if line, changed or not.
            if (c.SlatesNow > 0)
                events.Add(c.SingleSection ? "its sections still fit together"
                    : c.SlateCountChanged ? SlateCountChangeText(c, lead: false)
                    : $"still {SlateCountText(c.SlatesNow, c.CappedNow)}");
            else
            {
                events.Add(c.SingleSection ? "its sections still don't fit together" : "still no full slate");
                if (c.Partial != 0) events.AddRange(WouldBeCloser(inputs, c));
                else if (c.BestNow is { Complete: true } level) events.Add($"{level.Covers} of {level.Of} courses fit");
            }
        }

        if (!would && c.Partial != 0 && c.PartialNow is { } best)
        {
            string cantFit = CantFitNow(inputs, best, would);
            events.Add(c.Partial > 0
                ? (would ? $"would be closer to a full slate: {OnlyPrefix(cantFit)}" : $"Closer to a full slate: {OnlyPrefix(cantFit)} now")
                : (would ? $"would be further from a full slate: {cantFit}" : $"Further from a full slate: {cantFit} now"));
        }

        int named = c.AddedAccess.Count + c.LostAccess.Count + c.NowEssential.Count + c.NoLongerEssential.Count
                  + c.UnusableJoiners.Count;
        bool collapse = named > MaxNamedSections;
        var details = new List<string>();

        if (c.CoursesLeft.Count > 0)
        {
            string codes = JoinAnd(c.CoursesLeft.Select(inputs.CourseCode).ToList());
            events.Add(would ? $"{codes} would leave the watch" : $"{codes} left the watch");
        }
        if (c.CoursesJoined.Count > 0)
        {
            string codes = JoinAnd(c.CoursesJoined.Select(inputs.CourseCode).ToList());
            events.Add(would ? $"{codes} would join the watch" : $"{codes} joined the watch");
        }
        if (c.UnusableJoiners.Count > 0)
        {
            var who = collapse ? Plural(c.UnusableJoiners.Count, "section", "sections") : CompactSections(inputs, c.UnusableJoiners);
            events.Add(JoinedUnusableText(who, c.UnusableJoiners.Count, would));
            if (collapse)
                details.AddRange(ByCourse(c.UnusableJoiners)
                    .Select(g => JoinedUnusableText(CompactSections(inputs, g), g.Count, would: false)));
        }

        if (c.NowEssential.Count > 0)
        {
            events.Add(would ? WouldAllUse(inputs, c) : $"Every slate now uses {CompactSections(inputs, c.NowEssential)}");
        }
        if (c.NoLongerEssential.Count > 0)
        {
            events.Add(would ? WouldNotAllUse(inputs, c) : $"Slates no longer all use {CompactSections(inputs, c.NoLongerEssential)}");
        }

        if (c.Mixes is bool mixes)
            events.Add(mixes
                ? (would ? WouldAllMix : "Every slate now mixes campuses")
                : (would ? WouldNotAllMix : "Slates no longer all mix campuses"));

        string addWord = would ? "would add access to" : "Added access to";
        string loseWord = would ? "would lose access to" : "Lost access to";
        if (collapse)
        {
            // "Added access to 9 sections in 3 courses · Lost access to 2" (the revision's "Big changes").
            if (c.AddedAccess.Count > 0)
                events.Add($"{addWord} {CountOfSections(c.AddedAccess)}");
            if (c.LostAccess.Count > 0)
                events.Add(c.AddedAccess.Count > 0
                    ? $"{loseWord} {c.LostAccess.Count}"
                    : $"{loseWord} {CountOfSections(c.LostAccess)}");
            details.AddRange(ByCourse(c.AddedAccess).Select(g => $"Added access to {CompactSections(inputs, g)}"));
            details.AddRange(ByCourse(c.LostAccess).Select(g => $"Lost access to {CompactSections(inputs, g)}"));
        }
        else
        {
            if (c.AddedAccess.Count > 0) events.Add($"{addWord} {CompactSections(inputs, c.AddedAccess)}");
            if (c.LostAccess.Count > 0) events.Add($"{loseWord} {CompactSections(inputs, c.LostAccess)}");
        }

        if (!would && c.SlateCountChanged && !c.SingleSection)
            events.Add(SlateCountChangeText(c, lead: events.Count == 0));

        return new ChangeText(string.Join(PhraseSeparator, events), details);
    }

    private const string WouldAllMix = "every slate would mix campuses";
    private const string WouldNotAllMix = "slates would no longer all mix campuses";

    /// <summary>"every slate would use CHEM 101 A": the sections of <see cref="WatchChange.NowEssential"/>.</summary>
    private static string WouldAllUse(AccessInputs inputs, WatchChange c) => $"every slate would use {CompactSections(inputs, c.NowEssential)}";

    /// <summary>"slates would no longer all use CHEM 101 A": the sections of <see cref="WatchChange.NoLongerEssential"/>.</summary>
    private static string WouldNotAllUse(AccessInputs inputs, WatchChange c) => $"slates would no longer all use {CompactSections(inputs, c.NoLongerEssential)}";

    /// <summary>
    /// For a watch with no full slate that an edit would bring closer to one or further from it (a non-zero
    /// <see cref="WatchChange.Partial"/>): "closer: 6 of 8 courses would fit", and who is then out of reach (Greg, 2026-12-03).
    /// </summary>
    private static IEnumerable<string> WouldBeCloser(AccessInputs inputs, WatchChange c)
    {
        if (c.BestNow is not { Complete: true } level) yield break;
        yield return $"{(c.Partial > 0 ? "closer" : "further")}: {level.Covers} of {level.Of} courses would fit";
        if (level.CantFit.Count == 0) yield break;
        string cantFit = CantFitNow(inputs, level, would: true);
        yield return c.Partial > 0 ? OnlyPrefix(cantFit) : cantFit;
    }

    /// <summary>
    /// What a change says that a place's verdict (<c>SpotVerdict</c>) does not: every slate using one section, every slate mixing
    /// campuses, and a watch without a full slate getting closer to one or further from it. The full slate itself and the
    /// sections stranded are the verdict's.
    /// </summary>
    /// <param name="inputs">The semester view with the what-if laid over it.</param>
    /// <param name="c">The watch's change.</param>
    /// <returns>The losses and the gains, in lower case, in the words of <see cref="ChangeLine"/>; both empty for a watch that was not checked.</returns>
    public static (IReadOnlyList<string> Worse, IReadOnlyList<string> Better) BeyondTheVerdict(AccessInputs inputs, WatchChange c)
    {
        var worse = new List<string>();
        var better = new List<string>();
        if (c.TooLarge || c.Incomplete) return (worse, better);
        string closeness = string.Join(PhraseSeparator, WouldBeCloser(inputs, c));
        if (c.Partial < 0 && closeness.Length > 0) worse.Add(closeness);
        if (c.Partial > 0 && closeness.Length > 0) better.Add(closeness);
        if (c.NowEssential.Count > 0) worse.Add(WouldAllUse(inputs, c));
        if (c.NoLongerEssential.Count > 0) better.Add(WouldNotAllUse(inputs, c));
        if (c.Mixes is { } mixes) (mixes ? worse : better).Add(mixes ? WouldAllMix : WouldNotAllMix);
        return (worse, better);
    }

    /// <summary>
    /// Names sections by course, each course's section codes joined: "CHEM 213 A and PSYCH 101 A and B" (the mock's
    /// <c>compactIds</c>). Courses come in order of first appearance.
    /// </summary>
    /// <param name="inputs">The semester view (for course codes).</param>
    /// <param name="sections">The sections.</param>
    /// <returns>The text; empty for none.</returns>
    public static string CompactSections(AccessInputs inputs, IEnumerable<Section> sections)
    {
        var courses = new List<string>();
        var codes = new Dictionary<string, List<string>>();
        foreach (var s in sections)
        {
            var key = s.CourseId ?? string.Empty;
            if (!codes.TryGetValue(key, out var list)) { codes[key] = list = []; courses.Add(key); }
            list.Add(s.SectionCode);
        }
        return string.Join(" and ", courses.Select(c =>
            (c.Length == 0 ? string.Empty : inputs.CourseCode(c) + " ") + JoinAnd(codes[c])));
    }

    /// <summary>
    /// The section card's "If applied:" lines, and the browser demo's drag box (every other drag box: <see cref="GuidanceText.PlaceRows"/>): one per watch the edit touches, changed or not
    /// ("still 34 full slates" when nothing changed), every watch in full
    /// (trimming is to be decided once it is seen in use), each the watch's name and its change in the "would" form,
    /// collapsed past <see cref="MaxNamedSections"/> sections (there is no ▸ list there).
    /// </summary>
    /// <param name="inputs">The semester view with the what-if laid over it.</param>
    /// <param name="changes">The touched watches' changes (<see cref="AccessChanges.WhatIf"/>).</param>
    /// <param name="watchName">Gives a watch's name from its tag id.</param>
    /// <returns>The lines, e.g. "**MECH-Y2:** still 34 full slates · would add access to 9 sections"; empty when no watch covers the section.</returns>
    // approved wording (reporting-by-change revision, "While editing")
    public static IReadOnlyList<WhatIfLine> WhatIfLines(AccessInputs inputs, IReadOnlyList<WatchChange> changes,
        Func<string, string> watchName) =>
        changes.Select(c => new WhatIfLine(watchName(c.WatchId), ChangeLine(inputs, c, would: true).Line,
            c.TooLarge || c.Incomplete ? PlaceLook.Unknown
            : c.HasLoss ? PlaceLook.Worse
            : c.HasGain ? PlaceLook.Improved
            : PlaceLook.Same)).ToList();

    /// <summary>
    /// The students figure of the drag box (Greg, 2026-12-21: the drag box shows the max enrolment changing, not the
    /// slates): "still 470 students", "would hold 452 students (470 now)", or "would have no seat limit". Fewer is worse only
    /// when the watch then misses its goal, or has none; when it still meets it, the text says so (Greg, 2026-12-27).
    /// </summary>
    /// <param name="now">The figure now (<see cref="AccessState.HostedOf"/>), or null when not known.</param>
    /// <param name="then">The figure after the edit.</param>
    /// <param name="goal">The watch's Registration Goal; null when it has none.</param>
    /// <returns>The figure (the same as now when now is not known); null when <paramref name="then"/> can't be worked out.</returns>
    // draft wording
    public static StudentsFigure? WouldHoldText(TermPoint.Services.Access.Guidance.WatchHosted? now,
        TermPoint.Services.Access.Guidance.WatchHosted then, int? goal = null)
    {
        if (then.Unlimited)
            return now is { Unlimited: true } ? new("still no seat limit", PlaceLook.Same)
                : new("would have no seat limit", now is null ? PlaceLook.Same : PlaceLook.Improved);
        if (then is not { Hosted: { } n, Status: TermPoint.Services.Access.Guidance.SeatStatus.Counted }) return null;
        static string N(int count) => count.ToString("N0", System.Globalization.CultureInfo.InvariantCulture);
        string students = Plural(n, "student", "students");
        int? was = now is { Hosted: { } figure, Status: TermPoint.Services.Access.Guidance.SeatStatus.Counted } ? figure : null;
        if (was == n) return new($"still {students}", PlaceLook.Same);
        string text = $"would hold {students}" + (was is { } before ? $" ({N(before)} now)" : string.Empty);
        if (n < was || now is { Unlimited: true })
            return goal is { } g && n >= g
                ? new($"{text}, still meets its goal of {N(g)}", PlaceLook.Same, IsFewer: true)
                : new(text, PlaceLook.Worse, IsFewer: true);
        return new(text, was is null ? PlaceLook.Same : PlaceLook.Improved);
    }

    /// <summary>
    /// The drag box's figure for a watch with no capacities: "room for about 25% of the students it could hold (was 50%)"
    /// (<see cref="TermPoint.Services.Access.Guidance.EvenRoom"/>; the page says what it assumes, <see cref="SizesAssumedText"/>).
    /// </summary>
    /// <param name="now">The share of its students the watch has room for now; null when not known.</param>
    /// <param name="then">The share after the edit; null when not known.</param>
    /// <returns>
    /// The figure; "still room for about 67% ..." when both read the same (said only beside a problem that was fixed); null when
    /// either is not known, and for a watch that had and has room for everyone.
    /// </returns>
    // approved wording (Greg, 2026-12-29)
    public static StudentsFigure? RoomText(double? now, double? then)
    {
        if (now is not { } a || then is not { } b) return null;
        int was = TermPoint.Services.Access.Guidance.EvenRoom.Percent(a), will = TermPoint.Services.Access.Guidance.EvenRoom.Percent(b);
        if (was == will) return was == 100 ? null : new($"still room for about {will}% of the students it could hold", PlaceLook.Same);
        return new($"room for about {will}% of the students it could hold (was {was}%)",
                will < was ? PlaceLook.Worse : PlaceLook.Improved, IsFewer: will < was);
    }

    /// <summary>
    /// What a route did to how many students a watch can hold: "holds 96 students (was 80)", "still holds 80 students" (said only
    /// beside a problem that was fixed), or <see cref="RoomText"/> without capacities. Fewer is no loss while the watch meets its
    /// goal, as in <see cref="WouldHoldText"/>. No full slate counts as 0 before; after it nothing is said, "No full slate" says it.
    /// </summary>
    /// <param name="change">The watch at the route's start and now.</param>
    /// <returns>The figure; null when it can't be told.</returns>
    // approved wording (Greg, 2026-12-29)
    public static StudentsFigure? HoldsText(TermPoint.Services.Access.Guidance.HostedChange change)
    {
        if (change.Now.Status == TermPoint.Services.Access.Guidance.SeatStatus.NoFullSlate) return null;
        if (change.Room is var (a, b)) return RoomText(a, b);
        if (change.Now is not { Status: TermPoint.Services.Access.Guidance.SeatStatus.Counted, Hosted: { } now }) return null;
        int? before = change.Was.Status == TermPoint.Services.Access.Guidance.SeatStatus.NoFullSlate ? 0
            : change.Was.Status == TermPoint.Services.Access.Guidance.SeatStatus.Counted ? change.Was.Hosted : null;
        if (before is not { } was) return null;
        string holds = $"holds {Plural(now, "student", "students")}";
        if (was == now) return new($"still {holds}", PlaceLook.Same);
        string text = $"{holds} (was {was.ToString("N0", System.Globalization.CultureInfo.InvariantCulture)})";
        if (now > was) return new(text, PlaceLook.Improved);
        return change.Watch.Students is { } goal && now >= goal
            ? new($"{text}, still meets its goal of {goal.ToString("N0", System.Globalization.CultureInfo.InvariantCulture)}", PlaceLook.Same, IsFewer: true)
            : new(text, PlaceLook.Worse, IsFewer: true);
    }

    /// <summary>"Room for 67% → 83% of students": <see cref="StudentsChangeText"/> for a watch with no capacities.</summary>
    /// <param name="change">The two percentages (<see cref="AccessState.RoomChange"/>); null when the same or not known.</param>
    /// <returns>The text, or null.</returns>
    // approved wording (Greg, 2026-12-29)
    public static string? RoomChangeText((int Was, int Now)? change) => change is not var (was, now) ? null
        : $"Room for {was}% → {now}% of students";

    /// <summary>"30 → 48 students": how many can have a seat in a full slate of the watch, at the starting point and now.</summary>
    /// <param name="change">The two numbers (<see cref="AccessState.StudentsChange"/>); null when the same or not known.</param>
    /// <returns>The text, or null.</returns>
    // approved wording (Greg, 2026-12-27)
    public static string? StudentsChangeText((int Was, int Now)? change) => change is not var (was, now) ? null
        : $"{was.ToString("N0", System.Globalization.CultureInfo.InvariantCulture)} → {Plural(now, "student", "students")}";

    /// <summary>
    /// Sections new to a watch that no slate can use: "CHEM 101 L5 joined the watch, but no slate can use it"; in the
    /// what-if form "would join ... could use".
    /// </summary>
    /// <param name="who">The sections named ("CHEM 101 L5 and L6") or counted ("6 sections").</param>
    /// <param name="count">How many sections, for "it" or "them".</param>
    /// <param name="would">True for the what-if form.</param>
    /// <returns>The phrase.</returns>
    // approved wording (Greg, 2026-12-03)
    private static string JoinedUnusableText(string who, int count, bool would)
    {
        string them = count == 1 ? "it" : "them";
        return would
            ? $"{who} would join the watch, but no slate could use {them}"
            : $"{who} joined the watch, but no slate can use {them}";
    }

    /// <summary>"9 sections" or "9 sections in 3 courses".</summary>
    private static string CountOfSections(IReadOnlyList<Section> sections)
    {
        int courses = sections.Select(s => s.CourseId ?? string.Empty).Distinct().Count();
        string n = Plural(sections.Count, "section", "sections");
        return courses > 1 ? $"{n} in {courses} courses" : n;
    }

    /// <summary>Sections grouped by course, courses in order of first appearance.</summary>
    private static IEnumerable<IReadOnlyList<Section>> ByCourse(IReadOnlyList<Section> sections) =>
        sections.GroupBy(s => s.CourseId ?? string.Empty).Select(g => (IReadOnlyList<Section>)g.ToList());

    /// <summary>
    /// The courses that can't fit at the later point, as the health line words them ("CIVL315 and EOSC323 can't fit",
    /// "A or B can't fit"); in the what-if form "can't" becomes "couldn't" and "fits" "would fit".
    /// </summary>
    private static string CantFitNow(AccessInputs inputs, BestPartial best, bool would)
    {
        string text = best.Alternatives.Count > 0
            ? CantFitText(inputs, best).Text
            : $"{JoinAnd(best.CantFit.Select(inputs.CourseCode).ToList())} can't fit";
        return would ? text.Replace("can't fit", "couldn't fit").Replace(" fits", " would fit") : text;
    }

    /// <summary>"34 full slates", "1 full slate", or "more than 10,000 full slates" when capped (lower case).</summary>
    private static string SlateCountText(int n, bool capped) => capped
        ? $"more than {n.ToString("N0", System.Globalization.CultureInfo.InvariantCulture)} full slates"
        : Plural(n, "full slate", "full slates");

    /// <summary>"34 → 12 full slates" (or "More than 10,000 → 9,500 full slates"): a watch with a full slate at both points.</summary>
    private static string SlateCountChangeText(WatchChange c, bool lead)
    {
        static string N(int n) => n.ToString("N0", System.Globalization.CultureInfo.InvariantCulture);
        string was = c.CappedWas ? $"{(lead ? "More" : "more")} than {N(c.SlatesWas)}" : N(c.SlatesWas);
        string now = c.CappedNow ? $"more than {N(c.SlatesNow)}" : N(c.SlatesNow);
        return $"{was} → {now} {(c.SlatesNow == 1 && !c.CappedNow ? "full slate" : "full slates")}";
    }

    /// <summary>"only CIVL315 can't fit", unless the phrase already starts with "only".</summary>
    private static string OnlyPrefix(string cantFit) =>
        cantFit.StartsWith("only ", StringComparison.Ordinal) ? cantFit : $"only {cantFit}";
}
