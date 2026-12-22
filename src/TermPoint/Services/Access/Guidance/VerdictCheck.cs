using TermPoint.Models;

namespace TermPoint.Services.Access.Guidance;

/// <summary>The ways a promised verdict can differ from what happened.</summary>
public enum DisagreementKind
{
    /// <summary>Whether the spot fixes the problem differs from the promise.</summary>
    FixesDiffers,

    /// <summary>A harm happened that was not promised.</summary>
    HarmMissing,

    /// <summary>A promised harm did not happen.</summary>
    HarmNotThere,

    /// <summary>An exposure note appeared that was not promised.</summary>
    NoteMissing,

    /// <summary>A promised exposure note did not appear.</summary>
    NoteNotThere,

    /// <summary>Whether the timetable after is better for access differs from the promise.</summary>
    ImprovedWrong,

    /// <summary>A moved section's reach (how many sections of each other part it can share a full slate with) differs from the promise, is missing, or was not promised.</summary>
    ReachDiffers,
}

/// <summary>One difference between a verdict and what happened. Immutable.</summary>
/// <param name="Kind">The kind of difference.</param>
/// <param name="Harm">The harm concerned, for the harm kinds.</param>
/// <param name="Note">The exposure note concerned, for the note kinds.</param>
/// <param name="Reach">The reach concerned, for <see cref="DisagreementKind.ReachDiffers"/>: what really happened, or the promised one when nothing happened for it.</param>
public sealed record Disagreement(DisagreementKind Kind, Harm? Harm = null, ExposureFinding? Note = null, SectionReach? Reach = null);

/// <summary>Checks a verdict against the real result of the drop (charter principle 12). Pure and static.</summary>
public static class VerdictCheck
{
    /// <summary>
    /// After a drop: works the verdict out again from scratch on <paramref name="after"/> (no cache, and none of the
    /// spot judge's code: only the primitives both are built on) and compares Fixes and Harms with what was promised.
    ///
    /// <para><b>From scratch.</b> Fixes is <see cref="WatchProblems.IsFixed"/> on the timetable after. The harms are
    /// <see cref="WatchHarm.New"/> of the watch's facts at the start, before and after, for every watch of the route
    /// (those it started with, then the others on in the semester) that covers a moved section in either timetable,
    /// with narrowing dropped for watches counted in seats in the timetable after, then
    /// <see cref="SeatHarm.New"/> of the seat states at the start (<see cref="RouteStart.SeatsAtStart"/>), before and
    /// after (each worked out here with no memo, over <see cref="RouteStart.AllWatches"/>, from the route's
    /// <see cref="RouteStart.Seeds"/> like every other state of the route: the optimum does not depend on the start but
    /// the best seating found, and so the sections a harm names, can, and the check must agree with the map), then
    /// <see cref="NewClashes.Of(AccessInputs, AccessInputs, IReadOnlyCollection{string})"/>. Harms are compared as
    /// a multiset, field by field (<c>Harm.SameAs</c>). The exposure notes of the seat state after that the one before
    /// does not have (<see cref="SeatHarm.NewNotes"/>), and the inside exposure notes of every ticked watch that covers a
    /// moved section (<see cref="SeatHarm.NewInsideNotes"/>: its facts before against after, with the same start facts),
    /// are compared the same way with the promised notes. Improved is <see cref="Improvement.InWatch"/> of the facts after
    /// against before for those same watches, or <see cref="Improvement.InSeats"/> of the seat states: worked out here,
    /// never read from a cache.</para>
    ///
    /// <para><b>Stages.</b> A promise is checked only as far as it went (<see cref="SpotVerdict.Stage"/>). A Seats promise
    /// has no registration risk and no Improved to compare; seat shortages and notes are compared. A Quick promise also
    /// has no seat shortage, seat note or Improved to compare: those kinds are never worked out here. Narrowing is still
    /// set aside for watches counted in seats AFTER the drop, as at Full, so a Quick promise that held narrowing back for
    /// a watch the drop leaves uncounted shows up as a missing harm (the promise was wrong, and the check says so). The
    /// signups are never run for a Quick or Seats promise.</para>
    ///
    /// <para><b>Reach.</b> Each moved section's reach (<see cref="SectionReach"/>) is worked out again with no cache, by
    /// asking <see cref="SlateSearch.ExistsWithAll"/> directly of fresh searches of each covering watch before and after, and
    /// compared field by field with the promised one; any difference, missing or unpromised entry is
    /// <see cref="DisagreementKind.ReachDiffers"/> (whatever the verdict says must be true).</para>
    /// </summary>
    /// <param name="route">The route's start.</param>
    /// <param name="before">The timetable before the drop.</param>
    /// <param name="after">The timetable after the drop.</param>
    /// <param name="current">The problem that was being solved.</param>
    /// <param name="promised">The verdict shown before the drop.</param>
    /// <param name="movedIds">The ids of the sections that moved (a swap's partner included).</param>
    /// <returns>The differences; empty when the promise held.</returns>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    public static IReadOnlyList<Disagreement> Check(RouteStart route, AccessInputs before, AccessInputs after,
        RouteProblem current, SpotVerdict promised, IReadOnlyCollection<string> movedIds)
    {
        ArgumentNullException.ThrowIfNull(route);
        ArgumentNullException.ThrowIfNull(before);
        ArgumentNullException.ThrowIfNull(after);
        ArgumentNullException.ThrowIfNull(current);
        ArgumentNullException.ThrowIfNull(promised);
        ArgumentNullException.ThrowIfNull(movedIds);
        var differences = new List<Disagreement>();

        bool fixes = WatchProblems.IsFixed(current, route, after);
        if (fixes != promised.Fixes) differences.Add(new Disagreement(DisagreementKind.FixesDiffers));

        var movedBefore = before.Sections.Where(s => movedIds.Contains(s.Id)).ToList();
        var movedAfter = after.Sections.Where(s => movedIds.Contains(s.Id)).ToList();
        var found = new List<Harm>();
        var foundInside = new List<ExposureFinding>();
        bool improved = false;
        SeatState? seatsBefore = null;
        SeatState? seatsAfter = null;
        var stage = promised.Stage;
        if (route.UsesSeats)
        {
            // Only what the promise needs: a Quick or Seats promise never runs the signups (seconds a timetable), and a
            // Quick promise needs the seat state after only to know which watches are counted (narrowing is set aside
            // for them), never the one before.
            seatsAfter = SeatsFor(route, after, stage);
            seatsBefore = stage == JudgeStage.Quick ? null : SeatsFor(route, before, stage);
        }
        foreach (var watch in route.StartedWith.Concat(route.WatchesOn).DistinctBy(w => w.TagId, StringComparer.Ordinal))
        {
            if (!movedBefore.Any(watch.Covers) && !movedAfter.Any(watch.Covers)) continue;
            var atStart = route.FactsAtStart(watch);
            var watchHarms = WatchHarm.New(atStart, WatchFacts.Of(before, watch, atStart), WatchFacts.Of(after, watch, atStart));
            found.AddRange(seatsAfter is null ? watchHarms : SeatHarm.DropSeatNarrowing(watchHarms, seatsAfter));
            if (stage == JudgeStage.Full
                && Improvement.InWatch(WatchFacts.Of(after, watch, atStart), WatchFacts.Of(before, watch, atStart), seatsAfter, seatsBefore))
                improved = true;
            if (watch.StudentsChoose)
                foundInside.AddRange(SeatHarm.NewInsideNotes(watch, WatchFacts.Of(before, watch, atStart), WatchFacts.Of(after, watch, atStart)));
        }
        if (seatsBefore is not null && seatsAfter is not null)
        {
            found.AddRange(SeatHarm.New(route.SeatsAtStart, seatsBefore, seatsAfter));
            if (stage == JudgeStage.Full && Improvement.InSeats(seatsAfter, seatsBefore)) improved = true;
        }
        found.AddRange(NewClashes.Of(before, after, movedIds));
        if (stage == JudgeStage.Full && improved != promised.Improved) differences.Add(new Disagreement(DisagreementKind.ImprovedWrong));

        var unmatched = promised.Harms.ToList();
        foreach (var harm in found)
        {
            int at = unmatched.FindIndex(p => p.SameAs(harm));
            if (at < 0) differences.Add(new Disagreement(DisagreementKind.HarmMissing, harm));
            else unmatched.RemoveAt(at);
        }
        foreach (var harm in unmatched) differences.Add(new Disagreement(DisagreementKind.HarmNotThere, harm));

        var foundNotes = seatsBefore is not null && seatsAfter is not null
            ? SeatHarm.NewNotes(seatsBefore, seatsAfter, route.AllWatches) : [];
        foundNotes = foundNotes.Concat(foundInside).ToList();
        var unmatchedNotes = promised.NoteList.ToList();
        foreach (var note in foundNotes)
        {
            int at = unmatchedNotes.FindIndex(p => p.SameAs(note));
            if (at < 0) differences.Add(new Disagreement(DisagreementKind.NoteMissing, Note: note));
            else unmatchedNotes.RemoveAt(at);
        }
        foreach (var note in unmatchedNotes) differences.Add(new Disagreement(DisagreementKind.NoteNotThere, Note: note));

        var foundReach = ReachFromScratch(route, before, after, movedIds);
        var unmatchedReach = promised.ReachList.ToList();
        foreach (var reach in foundReach)
        {
            int at = unmatchedReach.FindIndex(p => p.SectionId == reach.SectionId && p.WatchId == reach.WatchId);
            if (at < 0 || !unmatchedReach[at].SameAs(reach)) differences.Add(new Disagreement(DisagreementKind.ReachDiffers, Reach: reach));
            if (at >= 0) unmatchedReach.RemoveAt(at);
        }
        foreach (var reach in unmatchedReach) differences.Add(new Disagreement(DisagreementKind.ReachDiffers, Reach: reach));
        return differences;
    }

    /// <summary>
    /// The seat state of a timetable that a promise of a stage needs, worked out from scratch (no memo): the full state
    /// for a Full promise, the seats-only one (no signups) for Seats and Quick.
    /// </summary>
    private static SeatState SeatsFor(RouteStart route, AccessInputs inputs, JudgeStage stage) =>
        stage == JudgeStage.Full
            ? SeatState.Of(inputs, route.AllWatches, null, route.Seeds)
            : SeatState.SeatsOnly(inputs, route.AllWatches, null, route.Seeds).State;

    /// <summary>
    /// The reach of every moved section in every watch that covers it, worked out from scratch (see
    /// <see cref="SectionReach"/>): a fresh search of the watch in the timetable before and one in the timetable after,
    /// and <see cref="SlateSearch.ExistsWithAll"/> asked directly for each pair, with no cache and none of the judge's
    /// code. A watch not fully checked in either timetable is left out, as the judge leaves it out.
    /// </summary>
    private static List<SectionReach> ReachFromScratch(RouteStart route, AccessInputs before, AccessInputs after,
        IReadOnlyCollection<string> movedIds)
    {
        var found = new List<SectionReach>();
        var searches = new Dictionary<string, (WatchSearch Before, WatchSearch After)>(StringComparer.Ordinal);
        var watches = route.StartedWith.Concat(route.WatchesOn).DistinctBy(w => w.TagId, StringComparer.Ordinal).ToList();
        foreach (var id in movedIds.Distinct(StringComparer.Ordinal))
        {
            var section = before.Sections.FirstOrDefault(s => s.Id == id);
            if (section is null) continue;
            foreach (var watch in watches)
            {
                if (!watch.Covers(section)) continue;
                if (!searches.TryGetValue(watch.TagId, out var pair))
                    searches[watch.TagId] = pair = (WatchSearch.Of(before, watch), WatchSearch.Of(after, watch));
                if (pair.Before.Status != WatchStatus.Checked || pair.After.Status != WatchStatus.Checked) continue;
                if (ReachMath.Join(id, watch.TagId, ReachMath.Direct(pair.Before.Search, id), ReachMath.Direct(pair.After.Search, id)) is { } reach)
                    found.Add(reach);
            }
        }
        return [.. ReachMath.Ordered(found)];
    }
}
