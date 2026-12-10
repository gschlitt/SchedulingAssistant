namespace TermPoint.Services.Access.Guidance;

/// <summary>One component group of a course, named without holding its sections.</summary>
/// <param name="CourseId">The course id.</param>
/// <param name="ComponentTypeId">The component's section type id, or null for a course with at most one component.</param>
public sealed record PartKey(string CourseId, string? ComponentTypeId);

/// <summary>
/// A part whose sections between them reach too few of another part's sections: with the fair share of students
/// per section, some sections would be overfull. Immutable; pure data.
/// </summary>
/// <param name="Narrowed">The part whose sections reach too few (A).</param>
/// <param name="Reached">The other part (B).</param>
/// <param name="SisterCount">A's size for the fair share: sections usable at the start and now.</param>
/// <param name="ReachedPartSize">B's size for the fair share, counted the same way.</param>
/// <param name="Seats">B's sections usable now.</param>
/// <param name="SectionIds">The worst set S of A's sections, in stable section order.</param>
/// <param name="ReachIds">B's sections S can reach together with each of them in a full slate.</param>
/// <param name="OutOfReachIds">B's usable sections S cannot reach.</param>
/// <param name="Shortfall">|S|/SisterCount minus |ReachIds|/ReachedPartSize; always above zero.</param>
public sealed record NarrowingFinding(
    PartKey Narrowed,
    PartKey Reached,
    int SisterCount,
    int ReachedPartSize,
    int Seats,
    IReadOnlyList<string> SectionIds,
    IReadOnlyList<string> ReachIds,
    IReadOnlyList<string> OutOfReachIds,
    double Shortfall)
{
    /// <summary>How many of B's sections S's students need: ceil(|S| * ReachedPartSize / SisterCount).</summary>
    public int Need => (int)Math.Ceiling(SectionIds.Count * (double)ReachedPartSize / SisterCount - 1e-9);
}

/// <summary>The fair-share narrowing finder. Pure and static.</summary>
internal static class Narrowing
{
    /// <summary>
    /// Per unordered pair of parts with at least two sections each: the worst shortfall over both directions (exact,
    /// any size: max flow, never a subset limit). Ties within 1e-9: fewer sections in S, then the part earlier in
    /// group order as A. At most one finding per pair.
    /// </summary>
    /// <param name="groups">The watch's component groups, in stable order.</param>
    /// <param name="search">The slate search over those groups.</param>
    /// <param name="strandedAtStart">Sections stranded at the route's start: seats, but not demand.</param>
    /// <returns>The findings, at most one per pair of parts.</returns>
    /// <exception cref="NotImplementedException">Always, until the narrowing step is built.</exception>
    internal static IReadOnlyList<NarrowingFinding> Find(
        IReadOnlyList<ComponentGroup> groups, SlateSearch search, IReadOnlySet<string> strandedAtStart) =>
        throw new NotImplementedException(GuidanceSteps.Narrowing);
}
