using TermPoint.Models;

namespace TermPoint.Services.Access.Guidance;

/// <summary>
/// Which watches a route checks: the ones it starts with, and the ones that join when a move touches one of their
/// sections. Pure and static; watches are told apart by their tag id.
/// </summary>
internal static class RouteScope
{
    /// <summary>
    /// The watches a route starts with. A declared problem starts with the watches covering its section; a watch
    /// problem with its own watch plus every watch covering one of its options; then the tags the user ticked "check
    /// this too" for.
    /// </summary>
    /// <param name="inputs">The timetable.</param>
    /// <param name="watchesOn">Every watch on in the semester.</param>
    /// <param name="root">The problem the route begins with.</param>
    /// <param name="alsoCheck">The unwatched tags ticked for this route only.</param>
    /// <returns>Distinct watches: those of <paramref name="watchesOn"/> in its order, then those of <paramref name="alsoCheck"/>.</returns>
    /// <exception cref="ArgumentException">A watch problem's watch is in neither list.</exception>
    internal static IReadOnlyList<AccessWatch> StartingWatches(
        AccessInputs inputs, IReadOnlyList<AccessWatch> watchesOn, RouteProblem root, IReadOnlyList<AccessWatch> alsoCheck)
    {
        var sectionById = inputs.Sections.GroupBy(s => s.Id).ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);
        var chosen = new HashSet<string>(StringComparer.Ordinal);
        if (root.Kind == RouteProblemKind.Declared)
        {
            foreach (var id in root.SectionIds) AddCovering(id);
        }
        else
        {
            if (root.WatchId is null
                || !watchesOn.Concat(alsoCheck).Any(w => w.TagId == root.WatchId))
                throw new ArgumentException("The problem's watch is not one of the watches given.", nameof(root));
            chosen.Add(root.WatchId);
            foreach (var id in root.WithWatchIds ?? []) chosen.Add(id);
            foreach (var id in root.Options) AddCovering(id);
        }

        var result = new List<AccessWatch>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var w in watchesOn)
            if (chosen.Contains(w.TagId) && seen.Add(w.TagId)) result.Add(w);
        foreach (var w in alsoCheck)
            if (seen.Add(w.TagId)) result.Add(w);
        return result;

        void AddCovering(string sectionId)
        {
            if (!sectionById.TryGetValue(sectionId, out var section)) return;
            foreach (var w in watchesOn)
                if (w.Covers(section)) chosen.Add(w.TagId);
        }
    }

    /// <summary>
    /// The sections whose access-relevant data differ between two timetables: their meetings (day, start, duration,
    /// frequency, whether remote; compared as a set, so reordering changes nothing), their campus, or who they may
    /// overlap by permit; plus sections present in only one. A section object shared by both (the app never changes
    /// a section in place) is unchanged without being compared.
    /// </summary>
    /// <param name="start">The timetable when the route began.</param>
    /// <param name="now">The timetable now.</param>
    /// <returns>The changed sections' ids.</returns>
    internal static IReadOnlySet<string> ChangedSectionIds(AccessInputs start, AccessInputs now)
    {
        var changed = new SortedSet<string>(StringComparer.Ordinal);
        if (ReferenceEquals(start, now)) return changed;
        var before = ById(start);
        var after = ById(now);
        foreach (var (id, b) in before)
            if (!after.TryGetValue(id, out var a) || (!ReferenceEquals(a, b) && Differs(b, a))) changed.Add(id);
        foreach (var id in after.Keys)
            if (!before.ContainsKey(id)) changed.Add(id);
        return changed;
    }

    /// <summary>
    /// The watches that join a route: watches on in the semester that it did not start with and that cover a changed
    /// section (as the section is now, or as it was at the start).
    /// </summary>
    /// <param name="route">The route's start.</param>
    /// <param name="now">The timetable now.</param>
    /// <returns>The joined watches, in <see cref="RouteStart.WatchesOn"/> order.</returns>
    internal static IReadOnlyList<AccessWatch> Joined(RouteStart route, AccessInputs now)
    {
        var changed = ChangedSectionIds(route.Inputs, now);
        if (changed.Count == 0) return [];
        var before = ById(route.Inputs);
        var after = ById(now);
        var started = route.StartedWith.Select(w => w.TagId).ToHashSet(StringComparer.Ordinal);
        var joined = new List<AccessWatch>();
        foreach (var w in route.WatchesOn)
        {
            if (started.Contains(w.TagId)) continue;
            bool touched = changed.Any(id =>
                (after.TryGetValue(id, out var a) && w.Covers(a)) || (before.TryGetValue(id, out var b) && w.Covers(b)));
            if (touched && started.Add(w.TagId)) joined.Add(w);
        }
        return joined;
    }

    /// <summary>A timetable's sections by id (the first of any repeated id).</summary>
    private static Dictionary<string, Section> ById(AccessInputs inputs)
    {
        var map = new Dictionary<string, Section>(inputs.Sections.Count, StringComparer.Ordinal);
        foreach (var s in inputs.Sections) map.TryAdd(s.Id, s);
        return map;
    }

    /// <summary>Whether two copies of a section differ in anything access reads.</summary>
    private static bool Differs(Section a, Section b)
    {
        if (a.CampusId != b.CampusId) return true;
        if (!MeetingKeys(a).SequenceEqual(MeetingKeys(b))) return true;
        return !a.PermittedOverlaps.Select(p => p.SectionId).Order(StringComparer.Ordinal).Distinct()
            .SequenceEqual(b.PermittedOverlaps.Select(p => p.SectionId).Order(StringComparer.Ordinal).Distinct());
    }

    /// <summary>A section's meetings as sortable text keys.</summary>
    private static IEnumerable<string> MeetingKeys(Section s) =>
        s.Schedule.Select(m => $"{m.Day}|{m.StartMinutes}|{m.DurationMinutes}|{m.Frequency}|{m.IsRemote}")
            .Order(StringComparer.Ordinal);
}
