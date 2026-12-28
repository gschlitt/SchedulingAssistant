namespace TermPoint.Services.Access.Guidance;

/// <summary>
/// Every threshold of the registration-risk check, in one place (Greg, 2026-12-28), so it can be tuned against different
/// timetables: change a value here and nothing else. In the order the check uses them.
///
/// <para><b>The sequence they belong to</b> (design: <c>designs/access-guidance/registration-risk-cause.md</c>):</para>
/// <list type="number">
/// <item>The seat check first: a watch whose goal does not fit its seats has a seat shortage, and no registration risk is worked out.</item>
/// <item>Registrations are simulated, the watch's students and those of the watches linked to it in one random order, until it is
/// clear whether enough are left out to list it (<see cref="TypicalSignup"/>).</item>
/// <item>A cause is looked for among the sections still open when a student gets stuck (<see cref="RegistrationRiskFinder"/>).</item>
/// <item>Failing that, prices say which course parts were scarce when a choice cost someone a place
/// (<see cref="RegistrationPrices"/>), and <see cref="PartsCause.Of"/> names one part, two, or nothing.</item>
/// </list>
///
/// <para><b>To tune on a new timetable</b>, print every figure the decisions rest on, then see which side of a line each falls:</para>
/// <code>
/// $env:TERMPOINT_RISK_REPORT = "C:\path\to\database.db"      # a copy is read; the file is not changed
/// $env:TERMPOINT_RISK_GOALS = "alone"                          # or "together", or "saved"
/// dotnet test src/TermPoint.Tests/TermPoint.Tests.csproj --filter "FullyQualifiedName~RegistrationRiskReportTests" --logger "console;verbosity=detailed"
/// </code>
/// <para>The report is <c>RegistrationRiskReport</c> in the test project. It asks the same code as the watch's page and holds no
/// rule of its own, so it can be made a dev tool. A watch below the listing line is not in it.</para>
///
/// <para>Each value says what raising it does. After a change, run the guidance tests: a few use small or real timetables whose
/// answers sit near a line, and may then need a look; the tests of the rule itself are built from these values. The tiny tolerances
/// that only absorb rounding are not here: they stay beside the sums they protect.</para>
/// </summary>
internal static class RegistrationTuning
{
    // ---- How many registrations are simulated ----

    /// <summary>Simulated registrations in the first look: the figures, and where every decision starts. Higher: steadier figures, slower.</summary>
    internal const int FirstRuns = 20;

    /// <summary>How many more are added at a time while a decision is unclear.</summary>
    internal const int MoreRuns = 10;

    /// <summary>The most ever simulated; the average alone then decides.</summary>
    internal const int MostRuns = 500;

    /// <summary>
    /// How many standard errors an average must clear a line by to stop early: 2.58, so a stop on the wrong side happens
    /// about 1 time in 200 at any one check (two-sided 99%). Higher: fewer wrong stops, more registrations.
    /// </summary>
    internal const double StopZ = 2.58;

    /// <summary>The bad year shown beside the average: the count this share of registrations does not exceed (1 in 20 is worse).</summary>
    internal const double BadYearShare = 0.95;

    // ---- When a risk is listed ----

    /// <summary>The share of the Registration Goal left out from which it is a problem. Higher: fewer watches listed.</summary>
    internal const double ListedShare = 0.01;

    /// <summary>The fewest students left out that are a problem, however small the watch (Greg, 2026-12-18: "a flag for one student lost is useless"). Not used without capacities.</summary>
    internal const double ListedStudents = 2;

    // ---- When a move makes it worse ----

    /// <summary>With seats: how many more students left out on average count as worse.</summary>
    internal const double WorseStudents = 1;

    /// <summary>Without capacities: how much larger a share left out counts as worse.</summary>
    internal const double WorseShare = 0.01;

    // ---- Naming the cause by its sections ----

    /// <summary>How many simulated registrations are looked at for the cause.</summary>
    internal const int CauseRuns = 40;

    /// <summary>A pair of course parts is the cause when it explains more than this share of the students left out. Higher: fewer causes named, surer ones.</summary>
    internal const double CauseShare = 0.5;

    /// <summary>A section is named in the cause when it was left over in more than this share of the pair's loss. Higher: fewer sections named.</summary>
    internal const double UsualSectionShare = 0.5;

    // ---- Naming the cause by course parts, from prices ----
    // Used only when no sections could be named. CauseShare above also applies here, to a pair and to a tight part alike.

    /// <summary>
    /// A part is tight when its spare seats are under this share of the students left out. Everyone left out leaves a seat
    /// unused in every part, so a part with far fewer spare seats than that has no room for a single bad choice.
    /// Higher: more parts count as tight. Toronto's first year (2026-12-28, 51 left out): the APS110H1 tutorials have 0 to spare and are
    /// tight; the MAT188H1 lectures have 49 and would be only at 1.
    /// </summary>
    internal const double TightSpareShare = 0.5;

    /// <summary>
    /// A pair is named instead of a tight part when it explains at least this share of what the tight part explains.
    /// Higher: the tight part is named more often. Measured 2026-12-28: Toronto's pair explains 73% of what its tight part does (41
    /// to 85% in groups of a few registrations) and the tight part is the better answer; Georgia Tech ME-Y3's pair explains
    /// all of it, and is. Only Toronto needed the line so far, so look here first when a new timetable reads oddly.
    /// </summary>
    internal const double PairInsteadShare = 0.9;

    /// <summary>The most registrations replayed; they are the first of those the figure rests on, and only ones that left someone out count. Higher: steadier shares, slower.</summary>
    internal const int MostReplays = 20;

    /// <summary>The fewest replayed to the end before a cause is named. Higher: steadier, but big watches may run out of time first.</summary>
    internal const int FewestReplays = 3;

    /// <summary>
    /// When the replay stops, whatever is left. Higher: more registrations on big watches (Toronto's first year takes about 12 s for
    /// each), a longer wait. The only threshold whose effect depends on the computer.
    /// </summary>
    internal static readonly TimeSpan PriceTimeLimit = TimeSpan.FromSeconds(60);

    // ---- The made-up students of a watch without capacities ----

    /// <summary>The fewest made-up students.</summary>
    internal const int FewestMadeUp = 100;

    /// <summary>
    /// The most made-up students, used when the parts' least common multiple is over this. The number is made up, so its
    /// size carries no information; it only sets how finely the share left out is measured (1 in 200 here). It was 2,000
    /// until 2026-12-15 (Greg): the big watches then simulated 2,000 students 500 times, most of the signup's time, for
    /// shares finer than the figure needs.
    /// </summary>
    internal const int MostMadeUp = 200;
}
