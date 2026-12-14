using TermPoint.Models;
using TermPoint.Services.Access;
using TermPoint.Services.Access.Guidance;

namespace TermPoint.Tests;

/// <summary>
/// The harm, clash and "improved" parts of the layer-2 oracle (see the other part of this class). Each is the plain
/// version of what the engine's documentation says, written without looking at the engine's code paths.
/// </summary>
internal static partial class GuidanceOracle
{
    /// <summary>How much deeper a narrowing must be to count as worse: exact, so none is needed beyond a plain comparison.</summary>
    private static bool Deeper(NarrowingFinding finding, NarrowingFinding than) => finding.Shortfall > than.Shortfall + 1e-9;

    /// <summary>Whether two findings are about the same unordered pair of parts.</summary>
    private static bool SamePair(NarrowingFinding a, NarrowingFinding b) =>
        (a.Narrowed == b.Narrowed && a.Reached == b.Reached) || (a.Narrowed == b.Reached && a.Reached == b.Narrowed);

    /// <summary>Whether <paramref name="now"/> moves is worse than <paramref name="was"/> (unknown or too many is the worst; no baseline is never worse).</summary>
    private static bool MoreMoves(int? was, int? now) => was is int w && (now is null || now > w);

    /// <summary>Adds a harm naming the given sections (sorted ordinally), when there are any.</summary>
    private static void AddIds(List<Harm> harms, HarmKind kind, string watchId, IEnumerable<string> ids)
    {
        var sorted = ids.Order(StringComparer.Ordinal).ToList();
        if (sorted.Count > 0) harms.Add(new Harm(kind, watchId, sorted));
    }

    /// <summary>
    /// What <paramref name="now"/> has that <paramref name="start"/> did not (restated from <c>WatchHarm.Since</c>): the
    /// watch is worse than at the start of the route. Facts that were not checked are never compared. With a full slate at
    /// the start: no full slate now is <see cref="HarmKind.NoFullSlate"/> and nothing more; otherwise the sections
    /// stranded now that were not at the start, and each narrowing that is new or deeper. Without one at the start: a full
    /// slate now is judged by the sections stranded now that were not stranded under every fix at the start (those were
    /// there all along, only hidden); with none now, more moves needed is <see cref="HarmKind.MoreMoves"/>, and when the
    /// moves did not rise, the sections stranded under every fix now that were not at the start. (The engine's text lists
    /// more moves and every-fix as two kinds; its code gives more moves only when they rose, since the plans of a
    /// different size cannot be compared. The oracle follows that.) No baseline moves, no comparison.
    /// </summary>
    /// <param name="start">The watch's facts at the route's start (exact).</param>
    /// <param name="now">The watch's facts being compared (exact).</param>
    /// <returns>The harms; empty when the watch is no worse.</returns>
    public static List<Harm> Since(OracleFacts start, OracleFacts now)
    {
        var harms = new List<Harm>();
        if (start.Status != WatchStatus.Checked || now.Status != WatchStatus.Checked) return harms;
        string id = now.WatchId;
        if (start.HasFullSlate)
        {
            if (!now.HasFullSlate)
            {
                harms.Add(new Harm(HarmKind.NoFullSlate, id, []));
                return harms;
            }
            AddIds(harms, HarmKind.Stranded, id, now.Stranded.Except(start.Stranded));
            foreach (var finding in now.Narrowings)
            {
                var before = start.Narrowings.FirstOrDefault(f => SamePair(f, finding));
                if (before is null || Deeper(finding, before))
                    harms.Add(new Harm(HarmKind.Narrowing, id, finding.SectionIds.Order(StringComparer.Ordinal).ToList(), finding,
                        Basis: GuidanceBasis.EvenShares));
            }
            return harms;
        }
        if (now.HasFullSlate)
        {
            AddIds(harms, HarmKind.Stranded, id, now.Stranded.Except(start.EveryFix!));
            return harms;
        }
        if (start.Moves is not int was) return harms;
        if (MoreMoves(was, now.Moves)) harms.Add(new Harm(HarmKind.MoreMoves, id, [], MovesWas: was, MovesNow: now.Moves));
        else AddIds(harms, HarmKind.EveryFixStranded, id, now.EveryFix!.Except(start.EveryFix!));
        return harms;
    }

    /// <summary>
    /// What a spot adds (restated from <c>WatchHarm.New</c>): harm since the start that the timetable now does not already
    /// have, or has less of ("worse still"). Stranded and every-fix sections count when they are not already named by
    /// the harm now; more moves counts when now has none, or the spot needs more than now (blamed from now's figure); a
    /// narrowing counts when now has none for the pair or the spot's is deeper. When the watch had a full slate at the
    /// start and neither now nor the spot has one, the two are compared as watches with no full slate (more moves, else
    /// the sections stranded under every fix that now does not have). An inside exposure is never harm.
    /// </summary>
    /// <param name="start">The watch's facts at the route's start (exact).</param>
    /// <param name="now">The watch's facts in the timetable now (exact).</param>
    /// <param name="spot">The watch's facts with the spot dropped (exact).</param>
    /// <returns>The new harms, section ids sorted; empty when none (or when any facts were not checked).</returns>
    public static List<Harm> New(OracleFacts start, OracleFacts now, OracleFacts spot)
    {
        var added = new List<Harm>();
        if (start.Status != WatchStatus.Checked || now.Status != WatchStatus.Checked || spot.Status != WatchStatus.Checked)
            return added;
        var nowHarms = Since(start, now);
        string id = spot.WatchId;
        foreach (var harm in Since(start, spot))
        {
            switch (harm.Kind)
            {
                case HarmKind.NoFullSlate:
                    if (nowHarms.All(h => h.Kind != HarmKind.NoFullSlate)) added.Add(harm);
                    break;
                case HarmKind.Stranded:
                case HarmKind.EveryFixStranded:
                    var already = nowHarms.Where(h => h.Kind == harm.Kind).SelectMany(h => h.SectionIds).ToHashSet();
                    AddIds(added, harm.Kind, id, harm.SectionIds.Where(s => !already.Contains(s)));
                    break;
                case HarmKind.MoreMoves:
                    var nowMore = nowHarms.FirstOrDefault(h => h.Kind == HarmKind.MoreMoves);
                    if (nowMore is null) added.Add(harm);
                    else if (MoreMoves(nowMore.MovesNow, harm.MovesNow))
                        added.Add(new Harm(HarmKind.MoreMoves, id, [], MovesWas: nowMore.MovesNow, MovesNow: harm.MovesNow));
                    break;
                case HarmKind.Narrowing:
                    var nowFinding = now.Narrowings.FirstOrDefault(f => SamePair(f, harm.Narrowing!));
                    if (nowFinding is null || Deeper(harm.Narrowing!, nowFinding)) added.Add(harm);
                    break;
            }
        }
        if (start.HasFullSlate && !now.HasFullSlate && !spot.HasFullSlate && now.Moves is int nowMoves)
        {
            if (MoreMoves(nowMoves, spot.Moves)) added.Add(new Harm(HarmKind.MoreMoves, id, [], MovesWas: nowMoves, MovesNow: spot.Moves));
            else AddIds(added, HarmKind.EveryFixStranded, id, spot.EveryFix!.Except(now.EveryFix!));
        }
        return added;
    }

    /// <summary>
    /// Whether a watch's facts there are better than now (restated from <c>Improvement.InWatch</c>): the harm comparison
    /// run the other way round, with <paramref name="there"/> as the baseline, finds something in <paramref name="now"/>.
    /// Narrowing is dropped for a watch counted in seats in either state. A baseline with no full slate against a now
    /// with one is never an improvement (the route-start rule for harm hidden by a missing slate, read backwards).
    /// </summary>
    /// <param name="there">The watch's facts in the timetable judged (exact).</param>
    /// <param name="now">The watch's facts in the timetable now (exact).</param>
    /// <param name="seatsThere">The seat state there, or null when no watch is sized.</param>
    /// <param name="seatsNow">The seat state now, or null.</param>
    /// <returns><c>true</c> when the watch is better there than now.</returns>
    public static bool Improved(OracleFacts there, OracleFacts now, OracleSeats? seatsThere, OracleSeats? seatsNow)
    {
        if (there.Status == WatchStatus.Checked && now.Status == WatchStatus.Checked && !there.HasFullSlate && now.HasFullSlate)
            return false;
        var harms = Since(there, now);
        if (seatsThere is not null) harms = DropSeatNarrowing(harms, seatsThere);
        if (seatsNow is not null) harms = DropSeatNarrowing(harms, seatsNow);
        return harms.Count > 0;
    }

    /// <summary>
    /// Removes the narrowing harms of watches counted in seats in a state (a seat shortage replaces narrowing as harm
    /// there; the finding stays in the watch's facts).
    /// </summary>
    /// <param name="harms">The watch harms.</param>
    /// <param name="seats">The seat state of the timetable they are for; null when no watch is sized.</param>
    /// <returns>The harms without the narrowing of counted watches.</returns>
    public static List<Harm> DropSeatNarrowing(List<Harm> harms, OracleSeats? seats) =>
        seats is null ? harms : harms.Where(h => !(h.Kind == HarmKind.Narrowing && seats.IsCounted(h.WatchId!))).ToList();

    /// <summary>
    /// The instructors two sections clash on (restated from the pair tests): the instructors both are assigned, when some
    /// meeting of one overlaps some meeting of the other (same day, half-open time so touching is no clash, and a shared
    /// week so odd and even weeks do not clash). Permits do not matter (they are about students). Never the same section.
    /// </summary>
    /// <param name="a">The first section.</param>
    /// <param name="b">The second section.</param>
    /// <returns>The instructor ids, ordinally sorted.</returns>
    private static List<string> ClashingInstructors(Section a, Section b)
    {
        if (a.Id == b.Id) return [];
        var shared = a.InstructorIds.Intersect(b.InstructorIds, StringComparer.Ordinal).Order(StringComparer.Ordinal).ToList();
        if (shared.Count == 0) return [];
        bool overlap = a.Schedule.Any(ma => b.Schedule.Any(mb => SectionOverlap.MeetingsOverlap(ma, mb)));
        return overlap ? shared : [];
    }

    /// <summary>
    /// The rooms two sections clash on: a room both have a meeting in, where those two meetings overlap (as for
    /// instructors). A meeting with no room never clashes. Never the same section.
    /// </summary>
    /// <param name="a">The first section.</param>
    /// <param name="b">The second section.</param>
    /// <returns>The room ids, ordinally sorted.</returns>
    private static List<string> ClashingRooms(Section a, Section b)
    {
        if (a.Id == b.Id) return [];
        var rooms = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var ma in a.Schedule)
            foreach (var mb in b.Schedule)
                if (ma.RoomId is not null && ma.RoomId == mb.RoomId && SectionOverlap.MeetingsOverlap(ma, mb)) rooms.Add(ma.RoomId);
        return rooms.ToList();
    }

    /// <summary>
    /// The instructor and room clashes the moved sections gain (restated from <c>NewClashes</c>): each moved section is
    /// compared with every other section of the timetable after; a clash counts when the same pair did not clash on that
    /// instructor or room in the timetable before (a pair with a section missing before had none). A pair of two moved
    /// sections counts once. A clash harm has no watch, names the two sections sorted, and the instructor or room.
    /// </summary>
    /// <param name="before">The timetable before the move.</param>
    /// <param name="after">The timetable after the move.</param>
    /// <param name="movedIds">The ids of the sections that moved.</param>
    /// <returns>The new clashes.</returns>
    public static List<Harm> NewClashes(AccessInputs before, AccessInputs after, IReadOnlyCollection<string> movedIds)
    {
        var harms = new List<Harm>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var beforeById = before.Sections.GroupBy(s => s.Id).ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);
        foreach (var a in after.Sections.Where(s => movedIds.Contains(s.Id)))
            foreach (var b in after.Sections)
            {
                if (b.Id == a.Id) continue;
                bool hadBoth = beforeById.TryGetValue(a.Id, out var aBefore) & beforeById.TryGetValue(b.Id, out var bBefore);
                var (low, high) = string.CompareOrdinal(a.Id, b.Id) <= 0 ? (a.Id, b.Id) : (b.Id, a.Id);
                foreach (var (kind, now, was) in new[]
                {
                    (HarmKind.InstructorClash, ClashingInstructors(a, b), hadBoth ? ClashingInstructors(aBefore!, bBefore!) : []),
                    (HarmKind.RoomClash, ClashingRooms(a, b), hadBoth ? ClashingRooms(aBefore!, bBefore!) : []),
                })
                    foreach (var resource in now.Except(was))
                        if (seen.Add($"{kind}|{low}|{high}|{resource}"))
                            harms.Add(new Harm(kind, null, [low, high], ResourceId: resource));
            }
        return harms;
    }
}
