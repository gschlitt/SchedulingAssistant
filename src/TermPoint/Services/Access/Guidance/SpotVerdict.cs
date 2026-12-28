namespace TermPoint.Services.Access.Guidance;

/// <summary>How good a spot is, best first.</summary>
public enum SpotRank
{
    /// <summary>Fixes the problem and harms nothing.</summary>
    Solved,

    /// <summary>A clean swap with another section.</summary>
    Swap,

    /// <summary>Fixes the problem but makes new ones.</summary>
    FixesWithNewProblems,

    /// <summary>Does not fix it and makes things worse.</summary>
    Worse,

    /// <summary>Does not fix it, but harms nothing.</summary>
    HarmsNothing,

    /// <summary>No judged watch covers the section.</summary>
    NotChecked,
}

/// <summary>What is known about dropping a meeting at one spot. Immutable; pure data.</summary>
/// <param name="Rank">How good the spot is.</param>
/// <param name="Fixes">Whether the spot fixes the current problem.</param>
/// <param name="Harms">New watch harms (narrowing dropped for watches counted in seats), new seat harms and new clashes; empty means none.</param>
/// <param name="Swap">Set when <paramref name="Rank"/> is <see cref="SpotRank.Swap"/>; then Fixes and Harms describe both moves together.</param>
/// <param name="UncheckedWatchIds">Judged watches that are incomplete or too large, and watches counted in seats at the start that the spot leaves unchecked (see <see cref="SeatHarm.Unchecked"/>).</param>
/// <param name="Notes">
/// The exposure notes the verdict's own timetable (the spot's, or the swap's two moves) has for watches with "Students
/// choose their own sections" ticked that the timetable now does not have. Quiet: notes never change the rank. Null
/// means none (see <see cref="NoteList"/>).
/// </param>
/// <param name="Improved">
/// Whether the verdict's own timetable (the spot's, or the swap's two moves) is better than now for access: for some
/// judged watch, or in the seats, the harm comparison run from that timetable to now finds something (see
/// <see cref="Improvement"/>). Independent of the rank: a Declared move can be Solved with no improvement, and a
/// spot can improve one watch while harming another. Clashes are not access and do not count.
/// </param>
/// <param name="Reach">
/// For each moved section (the dragged one, and a swap partner) and each watch that covers it, how many sections of
/// each other course part of the watch it can be in a full slate with, before and after the move (see
/// <see cref="SectionReach"/>). Filled by <see cref="SpotJudge.Judge"/> only, never by the quick drag test; ordered by
/// section id, then watch id. Quiet: never changes the rank. Null means none (see <see cref="ReachList"/>).
/// </param>
/// <param name="Stage">
/// How far the verdict went (<see cref="JudgeStage"/>). A verdict short of <see cref="JudgeStage.Full"/> is true as far
/// as it goes but may gain harms at a later stage: seat shortages, registration risk, and the narrowing of a watch it
/// held back as counted in seats if the spot leaves that watch uncounted. Its Improved and rank are on the facts known
/// at that stage. Every verdict made without naming a stage is Full.
/// </param>
/// <param name="Gains">
/// What makes <paramref name="Improved"/> true, as the harms that going back would do (<see cref="Improvement.WatchGains"/>,
/// <see cref="Improvement.SeatGains"/>), so a watch the move helps can be marked and told why (Greg, 2026-12-27). Null means none.
/// </param>
public sealed record SpotVerdict(
    SpotRank Rank,
    bool Fixes,
    IReadOnlyList<Harm> Harms,
    SwapPartner? Swap,
    IReadOnlyList<string> UncheckedWatchIds,
    IReadOnlyList<ExposureFinding>? Notes = null,
    bool Improved = false,
    IReadOnlyList<SectionReach>? Reach = null,
    JudgeStage Stage = JudgeStage.Full,
    IReadOnlyList<Harm>? Gains = null)
{
    /// <summary>Whether the verdict went all the way (<see cref="JudgeStage.Full"/>): nothing more can be added to it.</summary>
    public bool IsComplete => Stage == JudgeStage.Full;

    /// <summary>The gains, never null.</summary>
    public IReadOnlyList<Harm> GainList => Gains ?? [];

    /// <summary>The notes, never null.</summary>
    public IReadOnlyList<ExposureFinding> NoteList => Notes ?? [];

    /// <summary>The moved sections' reach, never null.</summary>
    public IReadOnlyList<SectionReach> ReachList => Reach ?? [];
}
