using TermPoint.Models;

namespace TermPoint.Services.Access.Guidance;

/// <summary>
/// Finds the outside-the-watch Exposure risk note (charter "How students get their sections"): a watch depends on
/// some sections of a course part, and students of another watch could take those seats even though they have other
/// options. Pure and static. It is a quiet note, never harm and never a route problem.
///
/// <para><b>Why "has other options" matters.</b> A student with no other option would take that section in any fair
/// split anyway, so that student is not a risk to the watch; only students who could go elsewhere, and might still
/// arrive first, can crowd it out.</para>
///
/// <para><b>When a watch depends on its sections.</b> With no size: it has exactly one usable section in the part (a
/// section the program cannot do without). With a size, when every usable section has a cap: the whole seats of the
/// usable sections (<see cref="AccessInputs.SeatsOf"/>: each cap raised by the timetable's overage) are no more than the watch's students, so the watch has
/// exactly its share or less. A sized watch with any uncapped usable section uses the one-section rule, since seats
/// cannot be counted.</para>
///
/// <para><b>Outside students.</b> Students from outside every watch take seats too. For a counted sized watch whose
/// dependence was decided by the seat rule, a finding also says <see cref="ExposureFinding.ExposedToOutsideStudents"/>
/// when the course part has outside students (see <see cref="SeatModel"/>) and a section the watch does not use: those
/// students could take its seats. A watch that depends on a single section with no size is not asked about outside
/// students, and a finding can exist for them alone (no other watch exposed).</para>
/// </summary>
public static class OutsideExposureFinder
{
    /// <summary>
    /// The exposure notes of a timetable. Only watches that were checked and have a full slate are looked at, as
    /// dependents and as the ones exposed to. Output order: the watches in the order given, then each watch's course
    /// parts in its group order; one finding per (watch, course part) with at least one exposed watch.
    /// </summary>
    /// <param name="inputs">The timetable (for the seat caps, overage and course parts).</param>
    /// <param name="watches">Every watch, in the order the findings should come out.</param>
    /// <returns>The findings; empty when there are none.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="inputs"/> or <paramref name="watches"/> is null.</exception>
    public static IReadOnlyList<ExposureFinding> Find(AccessInputs inputs, IReadOnlyList<AccessWatch> watches)
    {
        ArgumentNullException.ThrowIfNull(inputs);
        ArgumentNullException.ThrowIfNull(watches);
        // Outside students only exist for sized watches; the model lists every full slate, so build it only when needed.
        return Find(inputs, watches, watches.Any(w => w.Students.HasValue) ? SeatModel.Build(inputs, watches) : null);
    }

    /// <summary>
    /// The exposure notes of a timetable, over a seat model that is already built (see
    /// <see cref="Find(AccessInputs, IReadOnlyList{AccessWatch})"/>): the same findings as when it builds its own.
    /// </summary>
    /// <param name="inputs">The timetable (for the seat caps, overage and course parts).</param>
    /// <param name="watches">Every watch, in the order the findings should come out.</param>
    /// <param name="model">The seat model of the same inputs and watches; null when no watch has a size.</param>
    /// <returns>The findings; empty when there are none.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="inputs"/> or <paramref name="watches"/> is null.</exception>
    internal static IReadOnlyList<ExposureFinding> Find(AccessInputs inputs, IReadOnlyList<AccessWatch> watches, SeatModel? model) =>
        Find(inputs, watches, model, takeUsableFromModel: true);

    /// <summary>
    /// The exposure notes, choosing where a counted watch's usable sections come from. The model already knows them
    /// (<see cref="WatchPart.UsableIds"/>, proved while it was built), so asking the search again for every candidate of
    /// every watch repeats the work; with <paramref name="takeUsableFromModel"/> false the search is asked, which
    /// is the plain recomputation the tests compare against. The findings are the same either way.
    /// </summary>
    /// <param name="inputs">The timetable (for the seat caps, overage and course parts).</param>
    /// <param name="watches">Every watch, in the order the findings should come out.</param>
    /// <param name="model">The seat model of the same inputs and watches; null when no watch has a size.</param>
    /// <param name="takeUsableFromModel">Whether a watch the model counts takes its usable sections (and its search) from the model.</param>
    /// <returns>The findings; empty when there are none.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="inputs"/> or <paramref name="watches"/> is null.</exception>
    internal static IReadOnlyList<ExposureFinding> Find(AccessInputs inputs, IReadOnlyList<AccessWatch> watches, SeatModel? model,
        bool takeUsableFromModel)
    {
        ArgumentNullException.ThrowIfNull(inputs);
        ArgumentNullException.ThrowIfNull(watches);

        var counted = new Dictionary<string, CountedWatch>(StringComparer.Ordinal);
        if (takeUsableFromModel)
            foreach (var w in model?.Counted ?? []) counted.TryAdd(w.WatchId, w);
        var searches = new List<(WatchSearch Search, IReadOnlyList<IReadOnlyList<Section>> Usable)>();
        foreach (var watch in watches)
        {
            // A watch the model counts already has its search and its usable sections per group (the same set the
            // search below would find, in the same candidate order); only the other watches are searched here.
            if (counted.TryGetValue(watch.TagId, out var known))
            {
                var usableIds = known.Parts.Select(p => p.UsableIds.ToHashSet(StringComparer.Ordinal)).ToList();
                searches.Add((known.Search, known.Search.Groups
                    .Select((g, i) => (IReadOnlyList<Section>)g.Candidates.Where(s => usableIds[i].Contains(s.Id)).ToList())
                    .ToList()));
                continue;
            }
            var search = WatchSearch.Of(inputs, watch);
            if (search.Status != WatchStatus.Checked || !search.Search.Exists()) continue;
            var usable = search.Groups
                .Select(g => (IReadOnlyList<Section>)g.Candidates.Where(s => search.Search.ExistsWith(s)).ToList())
                .ToList();
            searches.Add((search, usable));
        }

        var findings = new List<ExposureFinding>();
        foreach (var (search, usable) in searches)
        {
            for (int i = 0; i < search.Groups.Count; i++)
            {
                var group = search.Groups[i];
                var mine = usable[i];
                var mineIds = mine.Select(s => s.Id).ToHashSet(StringComparer.Ordinal);
                var part = inputs.SectionsOfPart(group.CourseId, group.ComponentTypeId);
                if (!part.Any(s => !mineIds.Contains(s.Id))) continue;
                if (!DependsOn(inputs, search.Watch, mine, out bool bySeats)) continue;

                var exposed = new List<string>();
                foreach (var (other, otherUsable) in searches)
                {
                    if (string.Equals(other.Watch.TagId, search.Watch.TagId, StringComparison.Ordinal)) continue;
                    for (int j = 0; j < other.Groups.Count; j++)
                    {
                        var otherGroup = other.Groups[j];
                        if (otherGroup.CourseId != group.CourseId || otherGroup.ComponentTypeId != group.ComponentTypeId) continue;
                        var theirs = otherUsable[j];
                        if (theirs.Any(s => mineIds.Contains(s.Id)) && theirs.Any(s => !mineIds.Contains(s.Id)))
                        {
                            exposed.Add(other.Watch.TagId);
                            break;
                        }
                    }
                }
                bool toOutside = bySeats && model?.PartOf(new SeatPart(group.CourseId, group.ComponentTypeId)) is { Outside: > 0 }
                    && model.Counted.Any(w => string.Equals(w.WatchId, search.Watch.TagId, StringComparison.Ordinal));
                if (exposed.Count == 0 && !toOutside) continue;
                findings.Add(new ExposureFinding(
                    search.Watch.TagId, group.CourseId, group.ComponentTypeId,
                    mineIds.Order(StringComparer.Ordinal).ToList(),
                    exposed.Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToList(),
                    bySeats,
                    toOutside));
            }
        }
        return findings;
    }

    /// <summary>
    /// Whether a watch cannot do without its usable sections of a part (see the class remarks).
    /// </summary>
    /// <param name="inputs">The timetable (caps and overage).</param>
    /// <param name="watch">The watch.</param>
    /// <param name="usable">The watch's usable sections of the part; not empty.</param>
    /// <param name="bySeats">Set to <c>true</c> when the seat rule decided.</param>
    /// <returns><c>true</c> when the watch depends on the sections.</returns>
    private static bool DependsOn(AccessInputs inputs, AccessWatch watch, IReadOnlyList<Section> usable, out bool bySeats)
    {
        bySeats = false;
        if (watch.Students is int students)
        {
            if (usable.All(s => inputs.CapOf(s).HasValue))
            {
                bySeats = true;
                return usable.Sum(s => inputs.SeatsOf(s)!.Value) <= students;
            }
        }
        return usable.Count == 1;
    }
}
