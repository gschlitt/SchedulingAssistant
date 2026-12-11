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
/// <param name="Harms">New watch harms plus new clashes; empty means none.</param>
/// <param name="Swap">Set when <paramref name="Rank"/> is <see cref="SpotRank.Swap"/>; then Fixes and Harms describe both moves together.</param>
/// <param name="UncheckedWatchIds">Judged watches that are incomplete or too large.</param>
/// <param name="FurtherMove">
/// For <see cref="SpotRank.OneMoreMove"/>: the spot of another section (the repair, or the one that makes room) that
/// puts things right once this spot is dropped; apply it over this spot's timetable. Null for every other rank.
/// </param>
public sealed record SpotVerdict(
    SpotRank Rank,
    bool Fixes,
    IReadOnlyList<Harm> Harms,
    SwapPartner? Swap,
    IReadOnlyList<string> UncheckedWatchIds,
    Spot? FurtherMove = null);
