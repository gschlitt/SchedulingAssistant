namespace TermPoint.Services.Access.Guidance;

/// <summary>
/// Compares a watch's facts between timetables to say what got worse. Pure and static; works on data only, so it
/// needs no timetable. Facts that were not <see cref="WatchStatus.Checked"/> are never compared: the layer above
/// reports such a watch as "not checked", never as unharmed (charter principle 9).
/// </summary>
public static class WatchHarm
{
    /// <summary>How much deeper a narrowing must be to count as worse (the shortfalls are fractions).</summary>
    private const double Tolerance = 1e-9;

    /// <summary>
    /// The note-or-problem switch for exact fits: whether a new or deeper exact fit counts as harm. It is a true claim
    /// of trouble when students choose their own sections, but it is a softer one than a narrowing, so whether it
    /// blocks a spot or is only a note awaits Greg's decision. When <c>false</c>, <see cref="Since"/> and
    /// <see cref="New"/> produce no <see cref="HarmKind.ExactFit"/> harm (the findings are still in the facts).
    /// </summary>
    internal static readonly bool ExactFitIsHarm = true;

    /// <summary>
    /// What <paramref name="now"/> has that <paramref name="start"/> did not: the watch is worse than at the start of the route.
    /// At most one harm of each kind, in this order: <see cref="HarmKind.NoFullSlate"/> (then nothing else),
    /// <see cref="HarmKind.Stranded"/>, <see cref="HarmKind.Narrowing"/> (one per finding), <see cref="HarmKind.ExactFit"/> (one per
    /// finding with a trapped pairing the start did not have, unless the start had a narrowing for that pair of parts;
    /// only when both facts have a full slate, so a watch that started with none has no exact-fit baseline),
    /// <see cref="HarmKind.MoreMoves"/>, <see cref="HarmKind.EveryFixStranded"/>. A watch that had no full slate and has one now is judged by the
    /// sections stranded now that were not already stranded under every fix at the start (those were there from the
    /// start, only hidden). A watch with no full slate at the start and unknown moves has no baseline: nothing.
    /// </summary>
    /// <param name="start">The watch's facts at the route's start.</param>
    /// <param name="now">The watch's facts now.</param>
    /// <returns>The harms; empty when the watch is no worse. Facts that were not checked are never compared.</returns>
    public static IReadOnlyList<Harm> Since(WatchFacts start, WatchFacts now)
    {
        ArgumentNullException.ThrowIfNull(start);
        ArgumentNullException.ThrowIfNull(now);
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
            AddIds(harms, HarmKind.Stranded, id, now.StrandedIds.Except(start.StrandedIds));
            foreach (var finding in now.Narrowings)
            {
                var before = start.Narrowings.FirstOrDefault(f => SamePair(f, finding));
                if (before is null || finding.Shortfall > before.Shortfall + Tolerance)
                    harms.Add(new Harm(HarmKind.Narrowing, id, Sorted(finding.SectionIds), finding));
            }
            if (ExactFitIsHarm)
            {
                var wasTrapped = TrappedIn(start.ExactFits);
                foreach (var finding in now.ExactFits)
                    if (!start.Narrowings.Any(n => finding.SamePair(n)) && finding.TrappedKeys().Any(k => !wasTrapped.Contains(k)))
                        harms.Add(new Harm(HarmKind.ExactFit, id, Sorted(finding.GroupIds), ExactFit: finding));
            }
            return harms;
        }

        if (now.HasFullSlate)
        {
            AddIds(harms, HarmKind.Stranded, id, now.StrandedIds.Except(start.EveryFixStrandedIds));
            return harms;
        }

        if (start.MovesNeeded is not int was) return harms;
        if (IsMoreMoves(was, now.MovesNeeded))
            harms.Add(new Harm(HarmKind.MoreMoves, id, [], MovesWas: was, MovesNow: now.MovesNeeded));
        else
            AddIds(harms, HarmKind.EveryFixStranded, id, now.EveryFixStrandedIds.Except(start.EveryFixStrandedIds));
        return harms;
    }

    /// <summary>
    /// What a spot would add: harm since the start that <paramref name="now"/> does not already have, or has less of
    /// ("worse still"). A spot is not blamed for harm the timetable already has, but it is blamed for making that harm
    /// deeper: more stranded sections, more moves, a deeper narrowing, a trapped pairing the timetable does not already have (an
    /// exact fit; not when the timetable has a narrowing for that pair of parts). When the watch had a full slate at the start
    /// and neither <paramref name="now"/> nor the spot has one, the two are compared as watches with no full slate
    /// (more moves, or more sections stranded under every fix): otherwise a spot that makes a watch with no full
    /// slate need more moves would read as harming nothing, which would be false (charter principle 12). When
    /// <paramref name="now"/>'s moves are unknown there is nothing to compare them with, as for <see cref="Since"/>.
    /// </summary>
    /// <param name="start">The watch's facts at the route's start.</param>
    /// <param name="now">The watch's facts in the current timetable.</param>
    /// <param name="spot">The watch's facts with the spot dropped.</param>
    /// <returns>The new harms, section ids sorted; empty when the spot adds none.</returns>
    public static IReadOnlyList<Harm> New(WatchFacts start, WatchFacts now, WatchFacts spot)
    {
        ArgumentNullException.ThrowIfNull(start);
        ArgumentNullException.ThrowIfNull(now);
        ArgumentNullException.ThrowIfNull(spot);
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
                    if (!nowHarms.Any(h => h.Kind == HarmKind.NoFullSlate)) added.Add(harm);
                    break;
                case HarmKind.Stranded:
                case HarmKind.EveryFixStranded:
                    var already = nowHarms.Where(h => h.Kind == harm.Kind).SelectMany(h => h.SectionIds).ToHashSet();
                    AddIds(added, harm.Kind, id, harm.SectionIds.Where(s => !already.Contains(s)));
                    break;
                case HarmKind.MoreMoves:
                    var nowMore = nowHarms.FirstOrDefault(h => h.Kind == HarmKind.MoreMoves);
                    if (nowMore is null) added.Add(harm);
                    else if (IsMoreMoves(nowMore.MovesNow, harm.MovesNow))
                        added.Add(new Harm(HarmKind.MoreMoves, id, [], MovesWas: nowMore.MovesNow, MovesNow: harm.MovesNow));
                    break;
                case HarmKind.Narrowing:
                    var nowFinding = now.Narrowings.FirstOrDefault(f => SamePair(f, harm.Narrowing!));
                    if (nowFinding is null || harm.Narrowing!.Shortfall > nowFinding.Shortfall + Tolerance) added.Add(harm);
                    break;
                case HarmKind.ExactFit:
                    // New when the spot traps a pairing the timetable does not already trap; and a pair that is narrowed now
                    // is already worse, so turning it into an exact fit is progress.
                    var nowTrapped = TrappedIn(now.ExactFits);
                    if (!now.Narrowings.Any(n => harm.ExactFit!.SamePair(n)) && harm.ExactFit!.TrappedKeys().Any(k => !nowTrapped.Contains(k)))
                        added.Add(harm);
                    break;
            }
        }

        if (start.HasFullSlate && !now.HasFullSlate && !spot.HasFullSlate && now.MovesNeeded is int nowMoves)
        {
            if (IsMoreMoves(nowMoves, spot.MovesNeeded))
                added.Add(new Harm(HarmKind.MoreMoves, id, [], MovesWas: nowMoves, MovesNow: spot.MovesNeeded));
            else
                AddIds(added, HarmKind.EveryFixStranded, id, spot.EveryFixStrandedIds.Except(now.EveryFixStrandedIds));
        }
        return added;
    }

    /// <summary>Every trapped pairing of some findings, as unordered section-id keys.</summary>
    private static HashSet<string> TrappedIn(IEnumerable<ExactFitFinding> findings) =>
        findings.SelectMany(f => f.TrappedKeys()).ToHashSet(StringComparer.Ordinal);

    /// <summary>Whether <paramref name="now"/> moves is worse than <paramref name="was"/> (null, unknown or too many, is the worst).</summary>
    private static bool IsMoreMoves(int? was, int? now) =>
        was is int w ? now is null || now > w : false;

    /// <summary>
    /// Whether two findings are about the same pair of parts. The pair is unordered: when the short direction flips
    /// between two timetables it is still the same pair, compared by shortfall.
    /// </summary>
    private static bool SamePair(NarrowingFinding a, NarrowingFinding b) => a.SamePair(b);

    /// <summary>Adds a harm naming the given sections (sorted), when there are any.</summary>
    private static void AddIds(List<Harm> harms, HarmKind kind, string watchId, IEnumerable<string> ids)
    {
        var sorted = Sorted(ids);
        if (sorted.Count > 0) harms.Add(new Harm(kind, watchId, sorted));
    }

    /// <summary>Section ids sorted ordinally.</summary>
    private static IReadOnlyList<string> Sorted(IEnumerable<string> ids) => ids.Order(StringComparer.Ordinal).ToList();
}
