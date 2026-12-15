using TermPoint.Models;

namespace TermPoint.Services.Access.Guidance;

/// <summary>
/// How many of one other course part's sections a moved section can be in a full slate with, before and after the move.
/// Immutable; pure data (D29: ids and counts only).
/// </summary>
/// <param name="CourseId">The other part's course id.</param>
/// <param name="ComponentTypeId">The other part's component type id, or null for a course with at most one component.</param>
/// <param name="Total">The watch's candidate sections in the other part.</param>
/// <param name="Before">How many of them can be in one full slate of the watch together with the moved section, in the timetable before the move.</param>
/// <param name="After">The same at the spot.</param>
public sealed record PartReach(string CourseId, string? ComponentTypeId, int Total, int Before, int After);

/// <summary>
/// A moved section's reach in one watch: for each other course part of the watch, how many of its sections the
/// section can be in a full slate with, before and after the move (Greg, 2026-12-15: "B07 now fits 22 of 22 ENGR120
/// lectures (was 0)"). Immutable; pure data (D29).
/// </summary>
/// <param name="SectionId">The moved section's id.</param>
/// <param name="WatchId">The watch's tag id.</param>
/// <param name="InFullBefore">Whether the section is in any full slate of the watch before the move.</param>
/// <param name="InFullAfter">Whether the section is in any full slate of the watch at the spot.</param>
/// <param name="Parts">The watch's other course parts (every component group but the section's own), in the watch's group order.</param>
public sealed record SectionReach(
    string SectionId,
    string WatchId,
    bool InFullBefore,
    bool InFullAfter,
    IReadOnlyList<PartReach> Parts)
{
    /// <summary>
    /// Whether another reach says exactly the same, field by field (the record's own equality compares the parts list
    /// by reference, so a check that two reaches agree uses this).
    /// </summary>
    /// <param name="other">The other reach.</param>
    /// <returns><c>true</c> when section, watch, both in-full flags and every part (in order) are equal.</returns>
    public bool SameAs(SectionReach other) =>
        SectionId == other.SectionId && WatchId == other.WatchId
        && InFullBefore == other.InFullBefore && InFullAfter == other.InFullAfter
        && Parts.SequenceEqual(other.Parts);
}

/// <summary>One other part of a watch as one side (before or after) of a reach sees it.</summary>
/// <param name="CourseId">The part's course id.</param>
/// <param name="ComponentTypeId">The part's component type id, or null.</param>
/// <param name="Total">The part's candidate sections.</param>
/// <param name="Together">How many of them can be in a full slate with the section.</param>
internal sealed record PartCount(string CourseId, string? ComponentTypeId, int Total, int Together);

/// <summary>
/// One side (the timetable before, or the one at the spot) of a section's reach in a watch. Kept apart so the "before"
/// side, which does not depend on the spot, is worked out once per press (<see cref="SpotCache.ReachBefore"/>).
/// </summary>
/// <param name="InFull">Whether the section is in any full slate of the watch in that timetable.</param>
/// <param name="Parts">The watch's other parts, in group order, with how many of their sections can be with the section.</param>
internal sealed record ReachSide(bool InFull, IReadOnlyList<PartCount> Parts);

/// <summary>
/// Works out a moved section's reach (<see cref="SectionReach"/>). Pure and static; shared by the spot judge (with the
/// press's cache) and the check after a drop (<see cref="VerdictCheck"/>, from scratch), so both mean the same thing by
/// "can be together in a full slate": exactly <see cref="SlateSearch.ExistsWithAll"/> on the watch's search in that
/// timetable (campus rule, permits and all).
/// </summary>
internal static class ReachMath
{
    /// <summary>
    /// One side of a section's reach, given how to answer the two questions.
    /// </summary>
    /// <param name="search">The watch's slate search in the timetable this side is about.</param>
    /// <param name="sectionId">The section's id.</param>
    /// <param name="together">Whether two candidates (the section, then another part's section) can be in one full slate.</param>
    /// <param name="inFull">Whether the section is in any full slate.</param>
    /// <returns>The side; null when the section is not a candidate of the watch (it has no component group there).</returns>
    internal static ReachSide? SideOf(SlateSearch search, string sectionId,
        Func<Section, Section, bool> together, Func<Section, bool> inFull)
    {
        var section = search.Candidate(sectionId);
        if (section is null) return null;
        var parts = new List<PartCount>();
        foreach (var group in search.Groups)
        {
            if (group.Candidates.Any(c => c.Id == sectionId)) continue;
            int count = 0;
            foreach (var other in group.Candidates)
                if (together(section, other)) count++;
            parts.Add(new PartCount(group.CourseId, group.ComponentTypeId, group.Candidates.Count, count));
        }
        return new ReachSide(inFull(section), parts);
    }

    /// <summary>
    /// One side worked out directly on a search, with no cache: every pair asked of <see cref="SlateSearch.ExistsWithAll"/>.
    /// </summary>
    /// <param name="search">The watch's slate search in the timetable.</param>
    /// <param name="sectionId">The section's id.</param>
    /// <returns>The side; null when the section is not a candidate of the watch.</returns>
    internal static ReachSide? Direct(SlateSearch search, string sectionId) =>
        SideOf(search, sectionId, (a, b) => search.ExistsWithAll([a, b]), search.ExistsWith);

    /// <summary>
    /// Puts the two sides together. The watch is left out (null) unless both sides exist and see the same parts with
    /// the same section counts: a move changes times, never which sections a watch holds, so that is always so in
    /// practice, and a reach that compared two different watches would say nothing true.
    /// </summary>
    /// <param name="sectionId">The section's id.</param>
    /// <param name="watchId">The watch's tag id.</param>
    /// <param name="before">The side before the move, or null.</param>
    /// <param name="after">The side at the spot, or null.</param>
    /// <returns>The reach, or null when the watch is left out.</returns>
    internal static SectionReach? Join(string sectionId, string watchId, ReachSide? before, ReachSide? after)
    {
        if (before is null || after is null || before.Parts.Count != after.Parts.Count) return null;
        var parts = new List<PartReach>(before.Parts.Count);
        for (int i = 0; i < before.Parts.Count; i++)
        {
            var b = before.Parts[i];
            var a = after.Parts[i];
            if (b.CourseId != a.CourseId || b.ComponentTypeId != a.ComponentTypeId || b.Total != a.Total) return null;
            parts.Add(new PartReach(b.CourseId, b.ComponentTypeId, b.Total, b.Together, a.Together));
        }
        return new SectionReach(sectionId, watchId, before.InFull, after.InFull, parts);
    }

    /// <summary>The reach list's order: by section id, then watch id, both ordinal.</summary>
    /// <param name="reach">The reaches, in any order.</param>
    /// <returns>The same reaches, in order.</returns>
    internal static IReadOnlyList<SectionReach> Ordered(IEnumerable<SectionReach> reach) =>
        reach.OrderBy(r => r.SectionId, StringComparer.Ordinal).ThenBy(r => r.WatchId, StringComparer.Ordinal).ToList();
}
