namespace TermPoint.Services.Access.Guidance;

/// <summary>How good a spot is, best first.</summary>
public enum SpotRank
{
    /// <summary>Fixes the problem and harms nothing.</summary>
    Solved,

    /// <summary>A clean swap with another section.</summary>
    Swap,

    /// <summary>One further move would put it right.</summary>
    OneMoreMove,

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
/// <param name="FurtherMove">
/// For <see cref="SpotRank.OneMoreMove"/>: the spot of another section (the repair, or the one that makes room) that
/// puts things right once this spot is dropped; apply it over this spot's timetable. Null for every other rank.
/// </param>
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
public sealed record SpotVerdict(
    SpotRank Rank,
    bool Fixes,
    IReadOnlyList<Harm> Harms,
    SwapPartner? Swap,
    IReadOnlyList<string> UncheckedWatchIds,
    Spot? FurtherMove = null,
    IReadOnlyList<ExposureFinding>? Notes = null,
    bool Improved = false)
{
    /// <summary>The notes, never null.</summary>
    public IReadOnlyList<ExposureFinding> NoteList => Notes ?? [];
}
