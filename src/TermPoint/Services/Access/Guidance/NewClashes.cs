using TermPoint.Models;

namespace TermPoint.Services.Access.Guidance;

/// <summary>Finds instructor and room clashes a move adds. Pure and static.</summary>
public static class NewClashes
{
    /// <summary>
    /// Instructor and room clashes involving a moved section that <paramref name="after"/> has and
    /// <paramref name="before"/> had not (one harm per pair and instructor or room). Clashes that already existed are never counted.
    ///
    /// <para>Each moved section is compared with every other section of <paramref name="after"/> once (never the
    /// whole semester against itself). A pair of two moved sections counts once. A moved section missing from
    /// <paramref name="before"/> had no clashes there. A clash harm has no watch, names the two sections sorted
    /// ordinally, and the instructor or room in <see cref="Harm.ResourceId"/>.</para>
    /// </summary>
    /// <param name="before">The timetable before the move.</param>
    /// <param name="after">The timetable after the move.</param>
    /// <param name="movedIds">The ids of the sections that moved.</param>
    /// <returns>
    /// The new clashes as <see cref="HarmKind.InstructorClash"/> and <see cref="HarmKind.RoomClash"/> harms, ordered
    /// by kind, then section ids, then resource.
    /// </returns>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    public static IReadOnlyList<Harm> Of(AccessInputs before, AccessInputs after, IReadOnlyCollection<string> movedIds)
    {
        ArgumentNullException.ThrowIfNull(before);
        ArgumentNullException.ThrowIfNull(after);
        ArgumentNullException.ThrowIfNull(movedIds);
        var wanted = movedIds.ToHashSet(StringComparer.Ordinal);
        var moved = new List<Section>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var s in after.Sections)
            if (wanted.Contains(s.Id) && seen.Add(s.Id)) moved.Add(s);
        if (moved.Count == 0) return [];

        Dictionary<string, Section>? beforeById = null;
        Section? BeforeOf(string id)
        {
            if (beforeById is null)
            {
                beforeById = new Dictionary<string, Section>(StringComparer.Ordinal);
                foreach (var s in before.Sections) beforeById.TryAdd(s.Id, s);
            }
            return beforeById.GetValueOrDefault(id);
        }
        return Of(after.Sections, moved, BeforeOf);
    }

    /// <summary>
    /// The new clashes of some moved sections, for a caller that already holds them (the spot judge, which never
    /// builds a whole timetable just to look for clashes). The same rules as <see cref="Of(AccessInputs, AccessInputs, IReadOnlyCollection{string})"/>.
    /// </summary>
    /// <param name="scan">The sections to compare each moved one with: the timetable after the move, or the one before it when <paramref name="movedAfter"/> holds the moved sections (a moved section in it is replaced by its moved copy).</param>
    /// <param name="movedAfter">The moved sections as they are after the move, with distinct ids.</param>
    /// <param name="beforeOf">A section as it was before the move, by id; null when it did not exist.</param>
    /// <returns>The new clashes, in the order <see cref="Of(AccessInputs, AccessInputs, IReadOnlyCollection{string})"/> promises.</returns>
    internal static IReadOnlyList<Harm> Of(
        IReadOnlyList<Section> scan, IReadOnlyList<Section> movedAfter, Func<string, Section?> beforeOf)
    {
        var movedById = new Dictionary<string, Section>(StringComparer.Ordinal);
        foreach (var m in movedAfter) movedById.TryAdd(m.Id, m);
        var harms = new List<Harm>();
        var counted = new HashSet<string>(StringComparer.Ordinal);

        foreach (var a in movedAfter)
        {
            if (a.InstructorAssignments.Count == 0 && a.Schedule.All(m => m.RoomId is null)) continue;
            var aBefore = beforeOf(a.Id);
            foreach (var scanned in scan)
            {
                if (scanned.Id == a.Id) continue;
                var b = movedById.GetValueOrDefault(scanned.Id) ?? scanned;
                var instructors = InstructorConflictService.ClashingInstructorIds(a, b);
                var rooms = RoomConflictService.ClashingRoomIds(a, b);
                if (instructors.Count == 0 && rooms.Count == 0) continue;
                var bBefore = beforeOf(b.Id);
                bool hadBefore = aBefore is not null && bBefore is not null;
                var oldInstructors = hadBefore ? InstructorConflictService.ClashingInstructorIds(aBefore!, bBefore!) : [];
                var oldRooms = hadBefore ? RoomConflictService.ClashingRoomIds(aBefore!, bBefore!) : [];
                Add(harms, counted, HarmKind.InstructorClash, a.Id, b.Id, instructors.Except(oldInstructors, StringComparer.Ordinal));
                Add(harms, counted, HarmKind.RoomClash, a.Id, b.Id, rooms.Except(oldRooms, StringComparer.Ordinal));
            }
        }
        harms.Sort(Compare);
        return harms;
    }

    /// <summary>Adds a clash harm for each resource, unless that pair and resource was already counted.</summary>
    private static void Add(List<Harm> harms, HashSet<string> counted, HarmKind kind, string idA, string idB, IEnumerable<string> resources)
    {
        var (low, high) = string.CompareOrdinal(idA, idB) <= 0 ? (idA, idB) : (idB, idA);
        foreach (var resource in resources)
            if (counted.Add($"{kind}\u001f{low}\u001f{high}\u001f{resource}"))
                harms.Add(new Harm(kind, null, [low, high], ResourceId: resource));
    }

    /// <summary>Orders harms by kind, then section ids, then resource.</summary>
    private static int Compare(Harm x, Harm y)
    {
        int c = x.Kind.CompareTo(y.Kind);
        if (c != 0) return c;
        for (int i = 0; i < Math.Min(x.SectionIds.Count, y.SectionIds.Count); i++)
        {
            c = string.CompareOrdinal(x.SectionIds[i], y.SectionIds[i]);
            if (c != 0) return c;
        }
        c = x.SectionIds.Count.CompareTo(y.SectionIds.Count);
        return c != 0 ? c : string.CompareOrdinal(x.ResourceId, y.ResourceId);
    }
}
