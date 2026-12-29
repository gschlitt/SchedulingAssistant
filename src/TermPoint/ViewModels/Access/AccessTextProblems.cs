using TermPoint.Models;
using TermPoint.Services.Access;
using TermPoint.Services.Access.Guidance;

namespace TermPoint.ViewModels.Access;

/// <summary>One line under "Sections that could move": a move and what it could open up.</summary>
/// <param name="Text">The line; section names are links while <see cref="AccessText.LinkSections"/> is on.</param>
/// <param name="Members">The sections a line for several stands for, as text that can be opened under it; null for a line about one section.</param>
public sealed record OptionLine(string Text, string? Members = null);

/// <summary>
/// The wording of a watch's problems in its detail: the problems that have no line of their own yet, and the sections
/// whose move could fix one (Greg, 2026-12-27). A line says what the move could open for the problem's students, always
/// with "could": the place the section lands decides how much of it comes true.
/// </summary>
public static partial class AccessText
{
    /// <summary>How many lines are written out before the rest are gathered in one ("17 more").</summary>
    private const int OptionLinesShown = 5;

    /// <summary>The button beside a problem that starts a route to fix it.</summary>
    // approved wording (Greg, 2026-12-09)
    public const string FixThisText = "I want to fix this";

    /// <summary>The hover of <see cref="FixThisText"/>.</summary>
    // draft wording
    public const string FixThisTip = "Then drag a section on the grid: TermPoint shows what each place would do.";

    /// <summary>The link that opens the rest of a long list of problems, "17 more problems".</summary>
    /// <param name="count">How many are folded away.</param>
    /// <returns>The text.</returns>
    // approved wording (Greg, 2026-12-27)
    public static string MoreProblemsText(int count) => Plural(count, "more problem", "more problems");

    /// <summary>The same link once the list is open.</summary>
    // approved wording (Greg, 2026-12-27)
    public const string FewerProblemsText = "Show fewer problems";

    /// <summary>The heading over the sections whose move could fix a problem.</summary>
    // approved wording (Greg, 2026-12-27)
    public const string CouldMoveText = "Sections that could move";

    /// <summary>Shown under a problem while its options are being worked out.</summary>
    public const string OptionsPendingText = GuidanceText.WorkingThisOut;

    /// <summary>Shown under a problem when working its options out failed.</summary>
    // draft wording
    public const string OptionsFailedText = "Couldn't work this out. Close this and open it again.";

    /// <summary>
    /// A problem as a line of the watch's detail. A stranded section has its own flag (<see cref="StrandedFlagText"/>),
    /// so this words it only when the flag is missing.
    /// </summary>
    /// <param name="semester">The semester (its sections, and the names of its watches).</param>
    /// <param name="problem">The problem.</param>
    /// <param name="seats">For a seat shortage: how many of the students can have a seat (those of every watch it names).</param>
    /// <returns>The sentence (without the mark).</returns>
    // draft wording
    public static string ProblemLine(SemesterAccess semester, RouteProblem problem, StudentsSeated? seats)
    {
        var inputs = semester.Inputs;
        var sections = SectionsOf(inputs, problem.SectionIds);
        switch (problem.Kind)
        {
            case RouteProblemKind.NoFullSlate:
                return problem.MovesNeeded == 1
                    ? "No full slate: moving one section could fix it."
                    : $"No full slate: it takes {problem.MovesNeeded} moves, one of them a section below.";
            case RouteProblemKind.Narrowed when problem.Narrowing is { } n:
                bool one = sections.Count == 1;
                return $"{ManyNames(inputs, sections)} {(one ? "is" : "are")} a bottleneck: {(one ? "its" : "their")} students can take only "
                     + $"{n.ReachIds.Count} of the {n.Seats} {PartName(inputs, n.Reached, n.Seats)}.";
            case RouteProblemKind.SeatShortage:
                // students, not seats: they compare with the Registration Goal box and the watch's own figure (Greg, 2026-12-27)
                string lead = seats is null ? "Not enough seats" : $"Seats for {Count(seats.Seated)} of {Plural(seats.Students, "student", "students")}";
                // approved wording (Greg, 2026-12-29), but for "No move would seat any more students." (draft)
                string noMove = problem.Remedy switch
                {
                    SeatRemedy.NoMove => " No move would seat any more students.",
                    SeatRemedy.NoSingleMove => " Moving just one section would not seat any more students.",
                    _ => string.Empty,
                };
                if (problem.Cause == ShortCause.Shared)
                {
                    string names = JoinAnd([semester.WatchName(problem.WatchId!), .. (problem.WithWatchIds ?? []).Select(semester.WatchName)]);
                    string shared = seats is null ? $"{lead} in {names}" : $"{lead} (the Registration Goals of {names} together)";
                    var small = SectionsOf(inputs, problem.SmallPartIds);
                    bool oneSection = small.GroupBy(s => PartOf(inputs, s)).Any(g => g.Count() == 1);   // "the PHYS111 lecture" needs its "the"
                    return small.Count > 0
                        ? $"{shared}: there aren't enough seats in {(oneSection ? ManyParts(inputs, small) : PartNames(inputs, small))}. No move adds seats."
                        : $"{shared}: they need the same sections.{noMove}";
                }
                return problem.Cause switch
                {
                    // approved wording (Greg, 2026-12-27)
                    ShortCause.CourseSmaller => $"{lead}: there aren't enough seats in {ManyParts(inputs, sections)} to meet the Registration Goal. No move adds seats.",
                    ShortCause.Stranded => $"{lead}: the seats in {ManyNames(inputs, sections)} can't be used, because {(sections.Count == 1 ? "it is" : "they are")} stranded.{noMove}",
                    _ => $"{lead}: the sections that fit together don't have enough seats.{noMove}",
                };
            case RouteProblemKind.RegistrationRisk when problem.Registration is { } risk:
                return RiskLine(inputs, risk);
            case RouteProblemKind.FewerSeats when problem.Lost is { } lost:
                // approved wording (Greg, 2026-12-29)
                return $"Fewer seats: this watch can hold {Count(lost.Hosted)} of the {Plural(lost.Whole, "student", "students")} it could hold if every section could be filled"
                     + (lost.Goal is { } goal ? $", still enough for its goal of {Count(goal)}." : ".");
            case RouteProblemKind.FewerSeats when problem.Room is { } room:
                // approved wording (Greg, 2026-12-29)
                return $"Fewer seats: this watch has room for about {NIn(room)} of the students it could hold if every section could be filled.";
            default:
                return $"{ManyNames(inputs, sections)} would be stranded however the full slate is fixed.";
        }
    }

    /// <summary>
    /// "Registration risk: about 27 of 446 students could be left without a full slate. ENGR141 A02 students can register only
    /// in CHEM150 B01, B05 or B06. ENGR141 A01 students can also register in those sections, in addition to other options.
    /// If too many CHEM150 seats go to A01 students, A02 students will be left without a CHEM150 lab." The first sentence
    /// alone while the cause has not been looked for; <see cref="NoCauseText"/> after it when none was found. Without capacities it is a share:
    /// "about 1 in 7 students could be left without a full slate".
    /// </summary>
    // approved wording (Greg, 2026-12-28; the cause is in his words)
    private static string RiskLine(AccessInputs inputs, RegistrationRisk risk)
    {
        string text = $"{WithTip("Registration risk")}: about {RiskFigure(risk)} could be left without a full slate.";
        if (risk.Cause is not { } cause)
            return risk.IsSeekingCause ? $"{text} {SeekingCauseText}"
                : risk.Parts is { } parts ? $"{text} {PartsCauseText(inputs, parts)}"
                : risk.NoCauseFound ? $"{text} {NoCauseText}" : text;
        var (left, needed, choosers) = (SectionsOf(inputs, cause.LeftIds), SectionsOf(inputs, cause.NeededIds), SectionsOf(inputs, cause.ChooserIds));
        var neededPart = PartOf(inputs, needed[0]);
        string neededCourse = inputs.CourseCode(neededPart.CourseId);
        string only = needed.Count <= MostNamed ? $"{neededCourse} {JoinOr(needed.Select(CodeOf).ToList())}"
            : $"{needed.Count} of the {PartName(inputs, neededPart, needed.Count)}";
        return $"{text} {StudentsIn(left, "")} can register only in {only}. {StudentsIn(choosers, "other ")} can also register in "
             + $"{(needed.Count == 1 ? "that section" : "those sections")}, in addition to other options. "
             + $"If too many {neededCourse} seats go to {ShortName(choosers, "them")}, {ShortName(left, "the first group")} will be left without {WithArticle(PartName(inputs, neededPart, 1))}.";

        // "ENGR141 A01 students", or "Students in 5 other ENGR141 lectures" for too many to name
        string StudentsIn(IReadOnlyList<Section> of, string other) =>
            of.Count <= MostNamed ? $"{NamesAnd(inputs, of)} students" : $"Students in {of.Count} {other}{PartName(inputs, PartOf(inputs, of[0]), of.Count)}";
        string ShortName(IReadOnlyList<Section> of, string many) => of.Count <= MostNamed ? $"{JoinAnd(of.Select(CodeOf).ToList())} students" : many;
    }

    /// <summary>How many students a risk leaves out: "38 of 190 students", or as a share without capacities: "1 in 7 students".</summary>
    private static string RiskFigure(RegistrationRisk risk) => risk.SizesAssumed
        ? $"{OneIn(risk.LeftOut / risk.Students)} students"
        : $"{Count((int)Math.Round(risk.LeftOut, MidpointRounding.AwayFromZero))} of {Plural(risk.Students, "student", "students")}";

    /// <summary>The hover of the words "Registration risk" in a risk's line: where its figure comes from (Greg, 2026-12-28: "how 38 was arrived at is not clear").</summary>
    /// <param name="risk">The risk.</param>
    /// <returns>The hover, with the same figure as the line.</returns>
    // approved wording (Greg, 2026-12-28)
    public static string RiskTip(RegistrationRisk risk) =>
        "TermPoint simulates registration many times. Students arrive in random order, and each picks at random among the sections that are still open "
        + $"and can still complete a full slate. On average, about {RiskFigure(risk)} couldn't get one.";

    /// <summary>Follows the risk's first sentence when its cause was looked for and none explains enough of it.</summary>
    // approved wording (Greg, 2026-12-28)
    public const string NoCauseText = "Simulated registrations showed this risk, but no single cause stood out.";

    /// <summary>Follows the risk's first sentence while its cause is being worked out (<see cref="RegistrationPrices"/>).</summary>
    // approved with the design (Greg, 2026-12-28)
    public const string SeekingCauseText = "Looking for the cause…";

    /// <summary>
    /// The cause told by course parts. A pair: "The main cause is how EOSC210 labs and EOSC220 labs fit together. Earlier registering
    /// students can take seats that later registering students needed, until no full slate can use both the seats left in one and the seats left
    /// in the other." (Not "clash": the two often exclude each other only through a third part.) One tight part: "The main
    /// cause is that APS110H1 tutorials have no seats to spare: 1,272 seats for 1,272 students. Everyone gets a full slate only if
    /// every one of those seats is used, but as sections fill, some of the tutorial seats left no longer fit with the other sections
    /// still open." It gives no more of a story than that: the loss is many small knock-on effects, and the seats are not gone, they are
    /// left where nobody can use them.
    /// </summary>
    // approved wording (Greg, 2026-12-28)
    private static string PartsCauseText(AccessInputs inputs, PartsCause cause)
    {
        const int several = 2;   // any count but one: the plural
        string first = PartName(inputs, cause.First, several);
        if (cause.Second is { } second)
            return $"The main cause is how {first} and {PartName(inputs, second, several)} fit together. Earlier registering students can take "
                 + "seats that later registering students needed, until no full slate can use both the seats left in one and the seats left in the other.";
        if (cause.Room is not { } room) return string.Empty;
        string students = room.Watches > 1 ? $"the {Plural(room.Students, "student", "students")} of {room.Watches} watches" : Plural(room.Students, "student", "students");
        string word = cause.First.ComponentTypeId is null ? "" : PartWord(inputs, cause.First.ComponentTypeId) + " ";
        return $"The main cause is that {first} have {(room.Spare > 0 ? $"only {Plural(room.Spare, "seat", "seats")}" : "no seats")} to spare: {Count(room.Seats)} seats for {students}. "
             + $"Everyone gets a full slate only if {(room.Spare > 0 ? "nearly " : "")}every one of those seats is used, but as sections fill, "
             + $"some of the {word}seats left no longer fit with the other sections still open.";
    }

    /// <summary>The share from which <see cref="OneIn"/> says "4 in 10" instead of "1 in 3".</summary>
    private const double TenthsFrom = 0.4;

    /// <summary>A share of students as "1 in 7"; from 2 in 5 up, where that would be too coarse, in tenths: "6 in 10".</summary>
    private static string OneIn(double share) =>
        share < TenthsFrom ? $"1 in {Count((int)Math.Round(1 / share))}" : $"{Math.Round(10 * share)} in 10";

    /// <summary>Whether a problem's line gives an estimate that rests on <see cref="SizesAssumedText"/>.</summary>
    /// <param name="problem">The problem.</param>
    /// <returns>True for the room of a watch without capacities, and for its registration risk.</returns>
    public static bool AssumesSizes(RouteProblem problem) =>
        problem is { Kind: RouteProblemKind.FewerSeats, Room: not null } or { Kind: RouteProblemKind.RegistrationRisk, Registration.SizesAssumed: true };

    /// <summary>
    /// Shown once under the warnings when any of them is such an estimate, so the lines don't each repeat it (Greg, 2026-12-29).
    /// "Of the same type" and "each course's": a lab is compared with that course's other labs only.
    /// </summary>
    // approved wording (Greg, 2026-12-29)
    public const string SizesAssumedText = "Without section capacities set, TermPoint estimates seats and registration risk assuming "
        + "each course's sections of the same type are similar in size.";

    /// <summary>
    /// A share as the nearest everyday fraction: "1 in 4", "2 in 3", "9 in 10". Near none or all it is told by the few
    /// ("29 in 30"), so it never reads as none or all.
    /// </summary>
    /// <param name="share">The share, above 0 and below 1.</param>
    /// <returns>The words.</returns>
    internal static string NIn(double share)
    {
        const double end = 0.075;   // nearer none or all than the last tenth
        if (share <= end) return $"1 in {Count((int)Math.Round(1 / share))}";
        if (share >= 1 - end)
        {
            int all = (int)Math.Round(1 / (1 - share));
            return $"{Count(all - 1)} in {Count(all)}";
        }
        var (n, of) = new[] { 2, 3, 4, 5, 6, 8, 10 }.Select(d => (N: Math.Clamp((int)Math.Round(share * d), 1, d - 1), Of: d))
            .MinBy(f => Math.Abs((double)f.N / f.Of - share));   // the first, so the simplest, of equals
        return $"{n} in {of}";
    }

    /// <summary>Shown when only a Registration Goal is missing to check a watch's registration risk (<see cref="RegistrationRiskFinder.NeedsGoal"/>).</summary>
    // approved wording (Greg, 2026-12-28)
    public const string RiskNeedsGoalText = "Registration risk not checked: set a Registration Goal.";

    /// <summary>A name with "a" or "an" before it, by its first letter: "an ENGR120 lecture".</summary>
    private static string WithArticle(string name) => ("AEIO".Contains(char.ToUpperInvariant(name[0])) ? "an " : "a ") + name;

    /// <summary>
    /// The lines under "Sections that could move" for one problem, in the ranking's order. For a stranded section, the
    /// sections of one course part share a line: a slate with the stranded section must use the one that moved, so
    /// moving any of them opens that one section of the part and no other. Otherwise one line a section, the first
    /// <see cref="OptionLinesShown"/> written out and the rest gathered in a last line. A seat shortage's options are only those
    /// that could seat more students (<see cref="SeatRemedies"/>).
    /// </summary>
    /// <param name="inputs">The timetable the problem was found in.</param>
    /// <param name="problem">The problem.</param>
    /// <param name="ranked">Its options, ranked (<see cref="OptionReach.Rank"/>).</param>
    /// <param name="watchName">A watch's name from its id.</param>
    /// <returns>The lines, each ending with what else the move could fix (<see cref="AlsoFixes"/>); empty when the problem has no options.</returns>
    public static IReadOnlyList<OptionLine> OptionLines(AccessInputs inputs, RouteProblem problem, IReadOnlyList<RankedOption> ranked,
        Func<string, string> watchName)
    {
        var sections = SectionsOf(inputs, ranked.Select(o => o.SectionId).ToList()).ToDictionary(s => s.Id, StringComparer.Ordinal);
        var options = ranked.Where(o => sections.ContainsKey(o.SectionId)).Select(o => (Option: o, Section: sections[o.SectionId])).ToList();
        var target = problem.SectionIds.Count == 1 ? SectionsOf(inputs, problem.SectionIds).FirstOrDefault() : null;

        if (problem.Kind == RouteProblemKind.Stranded && target is not null)
        {
            var blocking = options.Where(o => o.Section.Id != target.Id).Select(o => PartOf(inputs, o.Section)).FirstOrDefault();
            // the stranded section never shares a key with the others: no slate holds two sections of a part
            return options.GroupBy(o => PartOf(inputs, o.Section)).Select(g =>
            {
                var movers = g.Select(o => o.Section).ToList();
                var line = movers[0].Id == target.Id
                    ? MoveLine(inputs, target, OpensForItself(inputs, g.First().Option, blocking))
                    : StrandedPartLine(inputs, target, g.Key, movers, g.First().Option);
                return line with { Text = line.Text + AlsoFixes(problem, g.Select(o => o.Option).ToList(), watchName) };
            }).ToList();
        }

        var lines = options.Select(o => MoveLine(inputs, o.Section, Effect(inputs, problem, target, o.Option, o.Section)))
            .Zip(options, (line, o) => line with { Text = line.Text + AlsoFixes(problem, [o.Option], watchName) }).ToList();
        if (lines.Count > OptionLinesShown + 1)   // never "1 more": that line could name it
            lines = [.. lines.Take(OptionLinesShown), Gathered($"{lines.Count - OptionLinesShown} more", options.Skip(OptionLinesShown))];
        return lines;

        OptionLine Gathered(string text, IEnumerable<(RankedOption Option, Section Section)> of) =>
            new(text, string.Join(", ", of.Select(o => SectionLabel(inputs, o.Section))));
    }

    /// <summary>
    /// What else a move could fix (Greg, 2026-12-27: it is often what makes one move better than another): ". The move
    /// could also fix 3 other problems and 2 in CIVL-Y3, clear a bottleneck in MANU-Y3, give ENVE-Y3 a full slate, and let
    /// ENG-Y1 seat 402 of its 410 students, up from 372". For a line that stands for several sections only what every
    /// one of them would do is said, with seats as "at least" the fewest.
    /// </summary>
    /// <param name="problem">The problem whose options they are; its watch goes without a name in the counts.</param>
    /// <param name="options">The line's options (at least one).</param>
    /// <param name="watchName">A watch's name from its id.</param>
    /// <returns>The ending; empty for nothing.</returns>
    // wording from the examples Greg approved (seats and bottlenecks: "Yes, add both"), with "could" as in the rest of the line
    private static string AlsoFixes(RouteProblem problem, IReadOnlyList<RankedOption> options, Func<string, string> watchName)
    {
        var alike = options[0].Gains.Where(g => options.All(o => o.Gains.Contains(g))).ToLookup(g => g.Kind);
        var clauses = new List<string>();
        if (alike[OptionGainKind.Freed].Any()) clauses.Add("fix " + CountsByWatch(alike[OptionGainKind.Freed], "problem", "other problem"));
        if (alike[OptionGainKind.Bottleneck].Any())
            clauses.Add("clear " + CountsByWatch(alike[OptionGainKind.Bottleneck], "bottleneck",
                problem.Kind == RouteProblemKind.Narrowed ? "other bottleneck" : "bottleneck"));
        var full = alike[OptionGainKind.FullSlate].Select(g => watchName(g.WatchId)).ToList();
        if (full.Count > 0) clauses.Add($"give {(full.Count > MostNamed ? $"{full.Count} other watches" : JoinAnd(full))} a full slate");

        // the fewest students each shortage's watches could seat, whichever of the line's sections moves
        var seats = options[0].Gains.Where(g => g.Kind == OptionGainKind.Seats)
            .Select(g => options.Select(o => o.Gains.FirstOrDefault(x => x.Kind == g.Kind && x.WatchId == g.WatchId && x.WithWatchIds == g.WithWatchIds)).ToList())
            .Where(same => same.All(g => g is not null)).Select(same => (Least: same.MinBy(g => g!.Count)!, Differ: same.Distinct().Count() > 1)).ToList();
        if (seats.Count > MostNamed) clauses.Add($"let {seats.Count} watches seat more students");
        else clauses.AddRange(seats.Select(s => SeatsClause(s.Least, s.Differ)));

        return clauses.Count switch
        {
            0 => string.Empty,
            1 => $". The move could also {clauses[0]}",
            _ => $". The move could also {string.Join(", ", clauses.Take(clauses.Count - 1))}, and {clauses[^1]}",
        };

        string CountsByWatch(IEnumerable<OptionGain> gains, string word, string ownWord)
        {
            var parts = new List<string>();
            var here = gains.FirstOrDefault(g => g.WatchId == problem.WatchId);
            if (here is not null) parts.Add(Plural(here.Count, ownWord, ownWord + "s"));
            var elsewhere = gains.Where(g => g.WatchId != problem.WatchId).ToList();
            string Several(int n) => parts.Count == 0 ? Plural(n, word, PluralWord(word)) : Count(n);
            if (elsewhere.Count > MostNamed) parts.Add($"{Several(elsewhere.Sum(g => g.Count))} in {elsewhere.Count} other watches");
            else foreach (var g in elsewhere) parts.Add($"{Several(g.Count)} in {watchName(g.WatchId)}");
            return JoinAnd(parts);
        }

        string SeatsClause(OptionGain gain, bool atLeast)
        {
            var (seated, students) = gain.Seats!;
            var names = gain.WithWatchIds.Split('\n', StringSplitOptions.RemoveEmptyEntries).Prepend(gain.WatchId).Select(watchName).ToList();
            string who = names.Count > MostNamed ? $"{names.Count} watches" : JoinAnd(names);
            string whose = names.Count == 1 ? "its" : "their";
            string figure = seated == students ? $"all {Count(students)} of {whose} students"
                : $"{(atLeast ? "at least " : string.Empty)}{Count(seated)} of {whose} {Plural(students, "student", "students")}";
            return $"let {who} seat {figure}, up from {Count(seated - gain.Count)}";
        }
    }

    /// <summary>A count as it is written everywhere: "1,204".</summary>
    private static string Count(int n) => n.ToString("N0", System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>"Move X: what it could open", or just "Move X" when nothing is claimed.</summary>
    // approved wording (Greg, 2026-12-27)
    private static OptionLine MoveLine(AccessInputs inputs, Section section, string? effect) =>
        new($"Move {SectionLabel(inputs, section)}{(effect is null ? string.Empty : ": " + effect)}");

    /// <summary>The line for moving a section of the part that strands the target: "Move an ENGR120 lecture (22 to choose from): B07's students could take only that lecture".</summary>
    // approved wording (Greg, 2026-12-27)
    private static OptionLine StrandedPartLine(AccessInputs inputs, Section target, PartKey part, IReadOnlyList<Section> movers, RankedOption option)
    {
        // "only that lecture" would sound like bad news for a course with a single lecture
        bool soleSection = option.Openings.Any(p => p.Part == part && p.Total == 1);
        string effect = $"{target.SectionCode}'s students could take {(soleSection ? "it" : "only that " + PartWord(inputs, part.ComponentTypeId))}";
        if (movers.Count == 1) return MoveLine(inputs, movers[0], effect);
        return new OptionLine($"Move {WithArticle(PartName(inputs, part, 1))} ({movers.Count} to choose from): {effect}", string.Join(", ", movers.Select(CodeOf)));
    }

    /// <summary>
    /// What moving the stranded section itself could open: of the part that blocks it now, and also of the part it
    /// would still reach least of, when it can't reach all of that one.
    /// </summary>
    /// <param name="inputs">The timetable.</param>
    /// <param name="option">The stranded section as an option.</param>
    /// <param name="blocking">The part whose sections could move instead; null when only the stranded section can.</param>
    /// <returns>The clause, or null when nothing opens.</returns>
    private static string? OpensForItself(AccessInputs inputs, RankedOption option, PartKey? blocking)
    {
        if (option.Tightest is not { } tightest) return null;
        var named = option.Openings.Where(p => p.Part == blocking).ToList();
        if (tightest.Opened < tightest.Total && tightest.Part != blocking) named.Add(tightest);
        return named.Count == 0
            ? "its students could have a full slate"   // draft wording
            : StudentsCouldTake(inputs, "its", [.. named]);
    }

    /// <summary>What an option of any problem but a stranded section could do; null when nothing is claimed.</summary>
    private static string? Effect(AccessInputs inputs, RouteProblem problem, Section? target, RankedOption option, Section mover) => problem.Kind switch
    {
        // "everyone" approved (Greg, 2026-12-27); the count of students is a draft, in place of "still 2 seats short"
        RouteProblemKind.SeatShortage => option.Seats switch
        {
            null => null,
            { Unseated: 0 } => "everyone could have a seat",
            { } s => $"{Count(s.Seated)} of the {Plural(s.Students, "student", "students")} could have a seat{(option.SeatedNow is { } was ? $", up from {Count(was)}" : string.Empty)}",
        },
        RouteProblemKind.Narrowed when target is not null && option.Tightest is { } opening =>
            StudentsCouldTake(inputs, mover.Id == target.Id ? "its" : target.SectionCode + "'s", [opening]),
        _ => null,
    };

    /// <summary>
    /// "its students could take any of the 22 ENGR120 lectures", "B07's students could take 14 of the 22 ENGR120 lectures";
    /// several parts are joined with "and".
    /// </summary>
    // approved wording (Greg, 2026-12-27)
    private static string StudentsCouldTake(AccessInputs inputs, string whose, IReadOnlyList<PartOpening> openings) =>
        $"{whose} students could take {JoinAnd(openings.Select(o => OpenedOf(inputs, o)).ToList())}";

    /// <summary>What a move opens in one part: "any of the 22 ENGR120 lectures", "either CHEM150 lecture", "the only ME2110 lecture", "9 of the 10 ECE3710 labs".</summary>
    private static string OpenedOf(AccessInputs inputs, PartOpening o)
    {
        if (o.Opened < o.Total) return $"{o.Opened} of the {o.Total} {PartName(inputs, o.Part, o.Total)}";
        return o.Total switch
        {
            1 => $"the only {PartName(inputs, o.Part, 1)}",
            2 => $"either {PartName(inputs, o.Part, 1)}",
            _ => $"any of the {o.Total} {PartName(inputs, o.Part, o.Total)}",
        };
    }

    /// <summary>A course part by name: "ENGR120 lecture", or "ENGR120 lectures" for a count other than one.</summary>
    private static string PartName(AccessInputs inputs, PartKey part, int count) =>
        $"{inputs.CourseCode(part.CourseId)} {(count == 1 ? PartWord(inputs, part.ComponentTypeId) : PluralWord(PartWord(inputs, part.ComponentTypeId)))}";

    /// <summary>The course part a section belongs to: its type counts only when its course has two or more components (as in <see cref="ComponentWords"/>).</summary>
    private static PartKey PartOf(AccessInputs inputs, Section section) =>
        new(section.CourseId ?? string.Empty,
            section.CourseId is not null && inputs.ComponentsOf(section.CourseId).Count >= 2 ? section.SectionTypeId : null);

    /// <summary>Up to <see cref="MostNamed"/> sections by name; more as "5 sections".</summary>
    private static string ManyNames(AccessInputs inputs, IReadOnlyList<Section> sections) =>
        sections.Count <= MostNamed ? NamesAnd(inputs, sections) : $"{sections.Count} sections";

    /// <summary>The course parts sections belong to, "the CIVL315 labs and CIVL332 lectures"; more than <see cref="MostNamed"/> as "5 course parts".</summary>
    private static string ManyParts(AccessInputs inputs, IReadOnlyList<Section> sections)
    {
        bool named = sections.Select(s => PartOf(inputs, s)).Distinct().Count() <= MostNamed;
        return (named ? "the " : string.Empty) + PartNames(inputs, sections);
    }

    /// <summary><see cref="ManyParts"/> without "the": "MATH1552 lectures and MATH1552 labs".</summary>
    private static string PartNames(AccessInputs inputs, IReadOnlyList<Section> sections)
    {
        var parts = sections.GroupBy(s => PartOf(inputs, s)).ToList();
        return parts.Count > MostNamed ? $"{parts.Count} course parts"
            : JoinAnd(parts.Select(g => PartName(inputs, g.Key, g.Count())).ToList());
    }

    /// <summary>The sections with the given ids, in the ids' order; ids the timetable doesn't know are left out.</summary>
    private static IReadOnlyList<Section> SectionsOf(AccessInputs inputs, IReadOnlyList<string> ids)
    {
        var byId = new Dictionary<string, Section>(StringComparer.Ordinal);
        foreach (var s in inputs.Sections) byId.TryAdd(s.Id, s);
        return ids.Where(byId.ContainsKey).Select(id => byId[id]).ToList();
    }
}
