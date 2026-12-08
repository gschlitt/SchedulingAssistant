using TermPoint.Models;

namespace TermPoint.Services.Access;

/// <summary>
/// Reads and writes permitted overlaps (<see cref="Section.PermittedOverlaps"/>): pairs of overlapping sections that
/// students may take together, so the pair is no conflict in access watches. Pure and static.
/// <para>
/// A pair is permitted only when <b>both</b> sections list each other. Writers always write both sides, so a one-sided
/// entry means something went wrong (or a newer version wrote it); it then counts as no permit, so it can never hide a
/// conflict the user did not agree to. Ticking the pair again in the grid menu writes both sides and repairs it.
/// </para>
/// </summary>
public static class OverlapPermits
{
    /// <summary>Whether <paramref name="section"/> lists the section with ID <paramref name="otherId"/>.</summary>
    /// <param name="section">The section whose list is read.</param>
    /// <param name="otherId">The other section's ID.</param>
    /// <returns><c>true</c> when an entry names <paramref name="otherId"/>.</returns>
    public static bool Lists(Section section, string otherId)
    {
        foreach (var p in section.PermittedOverlaps)
            if (p.SectionId == otherId) return true;
        return false;
    }

    /// <summary>
    /// Whether students may take <paramref name="a"/> and <paramref name="b"/> together although they overlap: both
    /// list each other. Cheap when neither section has permits (the usual case): two count checks.
    /// </summary>
    /// <param name="a">The first section.</param>
    /// <param name="b">The second section.</param>
    /// <returns><c>true</c> when the pair is permitted; never for a section paired with itself.</returns>
    public static bool Allows(Section a, Section b) =>
        a.PermittedOverlaps.Count > 0 && b.PermittedOverlaps.Count > 0
        && a.Id != b.Id && Lists(a, b.Id) && Lists(b, a.Id);

    /// <summary>
    /// Permits the pair, or takes the permit away, on both sections' lists in memory (the caller saves both).
    /// Adding keeps an existing entry (and its unknown JSON fields) rather than writing a second one; removing drops
    /// every entry naming the other section.
    /// </summary>
    /// <param name="a">The first section; changed in place.</param>
    /// <param name="b">The second section; changed in place.</param>
    /// <param name="permitted"><c>true</c> to permit the pair, <c>false</c> to take the permit away.</param>
    /// <exception cref="ArgumentException">When <paramref name="a"/> and <paramref name="b"/> are the same section.</exception>
    public static void Set(Section a, Section b, bool permitted)
    {
        if (a.Id == b.Id) throw new ArgumentException("A section cannot be permitted to overlap itself.", nameof(b));
        SetOneSide(a, b.Id, permitted);
        SetOneSide(b, a.Id, permitted);
    }

    /// <summary>Adds or removes the entry naming <paramref name="otherId"/> on one section's list.</summary>
    private static void SetOneSide(Section section, string otherId, bool permitted)
    {
        if (!permitted)
            section.PermittedOverlaps.RemoveAll(p => p.SectionId == otherId);
        else if (!Lists(section, otherId))
            section.PermittedOverlaps.Add(new PermittedOverlap { SectionId = otherId });
    }

    /// <summary>
    /// Copies a section's permits for a copy in another semester (Copy Semester), translating each other section's
    /// ID to its copy's ID. An entry whose section was not copied, or that had no ID, is dropped. Each entry keeps its
    /// unknown JSON fields.
    /// </summary>
    /// <param name="source">The section being copied.</param>
    /// <param name="newIdByOldId">Every copied section's new ID, keyed by its old ID.</param>
    /// <returns>The copy's list; empty when nothing carries over.</returns>
    public static List<PermittedOverlap> Remap(Section source, IReadOnlyDictionary<string, string> newIdByOldId) =>
        source.PermittedOverlaps
            .Where(p => newIdByOldId.ContainsKey(p.SectionId))
            .Select(p => new PermittedOverlap { SectionId = newIdByOldId[p.SectionId] }.WithExtensionDataFrom(p))
            .ToList();
}
