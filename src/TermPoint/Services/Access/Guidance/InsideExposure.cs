namespace TermPoint.Services.Access.Guidance;

/// <summary>
/// One together pairing that no full seating of a pair of parts can use (see <see cref="InsideExposure"/>).
/// Immutable; pure data.
/// </summary>
/// <param name="OutsiderId">The section outside the needy group (it also fits other options).</param>
/// <param name="OptionId">The section of the group's options it would take a seat of.</param>
public sealed record TrappedPairing(string OutsiderId, string OptionId);

/// <summary>
/// A group of sections whose only options in the other part have exactly their fair share of seats, where some of those
/// options are also open to sections outside the group. Example: lectures 101 and 102, labs L1 to L6; 101 fits only
/// L1 to L3 (exactly its fair share, 3 of 6), 102 fits all six. Every 102 student who takes L1 to L3 bumps a 101
/// student, so with students registering themselves it can shut someone out.
///
/// <para><b>Why it is a true claim.</b> A fair split of whole slates projects to a full seating of every pair of parts;
/// if students can register safely, every slate lies in some full seating. A together pairing that no full seating of
/// the pair can use (a <i>trapped pairing</i>) therefore proves any slate holding it unsafe. In the exact case (the
/// pair's max flow equals the fair share exactly) the group's options carry exactly its share, because flow into the
/// options comes only from the group. Only pairs with no narrowing finding are examined. Immutable; pure data.</para>
/// </summary>
/// <param name="Needy">The part holding the group.</param>
/// <param name="Offered">The other part, holding the options.</param>
/// <param name="GroupIds">The needy group, in stable section order.</param>
/// <param name="OptionIds">The group's options in the other part, in stable section order.</param>
/// <param name="OutsiderIds">The sections outside the group that are together with some option, in stable section order.</param>
/// <param name="TrappedPairs">The trapped pairings this finding describes (outsider, option).</param>
public sealed record InsideExposure(
    PartKey Needy,
    PartKey Offered,
    IReadOnlyList<string> GroupIds,
    IReadOnlyList<string> OptionIds,
    IReadOnlyList<string> OutsiderIds,
    IReadOnlyList<TrappedPairing> TrappedPairs)
{
    /// <summary>The separator inside a pairing key (never part of a section id).</summary>
    private const char KeySeparator = '\u001f';

    /// <summary>The key of an unordered pair of sections: the ids in ordinal order, joined.</summary>
    /// <param name="a">One section id.</param>
    /// <param name="b">The other.</param>
    /// <returns>The same key whichever way round the ids are given.</returns>
    internal static string PairKey(string a, string b) =>
        string.CompareOrdinal(a, b) <= 0 ? a + KeySeparator + b : b + KeySeparator + a;

    /// <summary>The trapped pairings as unordered section-id keys (see <see cref="PairKey"/>), for comparing findings.</summary>
    /// <returns>One key per trapped pairing.</returns>
    internal IEnumerable<string> TrappedKeys() => TrappedPairs.Select(p => PairKey(p.OutsiderId, p.OptionId));

    /// <summary>Whether this finding is about the same unordered pair of parts as a narrowing finding.</summary>
    /// <param name="other">The narrowing finding.</param>
    /// <returns><c>true</c> when both name the same two parts, in either order.</returns>
    internal bool SamePair(NarrowingFinding other) =>
        (Needy == other.Narrowed && Offered == other.Reached) || (Needy == other.Reached && Offered == other.Narrowed);

    /// <summary>
    /// Whether this finding describes the same exposure as another: the same needy and offered parts, and the same
    /// group and options (in order). Who is an outsider and which pairings are trapped may differ.
    /// </summary>
    /// <param name="other">The other finding.</param>
    /// <returns><c>true</c> when parts, group and options all match.</returns>
    internal bool SameExposureAs(InsideExposure other) =>
        Needy == other.Needy && Offered == other.Offered
        && GroupIds.SequenceEqual(other.GroupIds) && OptionIds.SequenceEqual(other.OptionIds);

    /// <summary>Whether this finding is about the same unordered pair of parts as another inside exposure.</summary>
    /// <param name="other">The other finding.</param>
    /// <returns><c>true</c> when both name the same two parts, in either order.</returns>
    internal bool SamePair(InsideExposure other) =>
        (Needy == other.Needy && Offered == other.Offered) || (Needy == other.Offered && Offered == other.Needy);
}

/// <summary>The findings of every pair of parts: narrowings and inside exposures, from one pass over the pairs.</summary>
/// <param name="Narrowings">What <see cref="Narrowing.Find"/> returns.</param>
/// <param name="InsideExposures">The inside exposures of the pairs that have no narrowing finding.</param>
internal sealed record PairFindings(
    IReadOnlyList<NarrowingFinding> Narrowings,
    IReadOnlyList<InsideExposure> InsideExposures);
