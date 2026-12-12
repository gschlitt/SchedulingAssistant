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
}

/// <summary>One difference between a verdict and what happened. Immutable.</summary>
/// <param name="Kind">The kind of difference.</param>
/// <param name="Harm">The harm concerned, for the harm kinds.</param>
/// <param name="Note">The exposure note concerned, for the note kinds.</param>
public sealed record Disagreement(DisagreementKind Kind, Harm? Harm = null, ExposureFinding? Note = null);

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
    /// after (each worked out here with no memo, over <see cref="RouteStart.AllWatches"/>), then
    /// <see cref="NewClashes.Of(AccessInputs, AccessInputs, IReadOnlyCollection{string})"/>. Harms are compared as
    /// a multiset, field by field (<c>Harm.SameAs</c>). The exposure notes of the seat state after that the one before
    /// does not have (<see cref="SeatHarm.NewNotes"/>), and the inside exposure notes of every ticked watch that covers a
    /// moved section (<see cref="SeatHarm.NewInsideNotes"/>: its facts before against after, with the same start facts),
    /// are compared the same way with the promised notes. Improved is <see cref="Improvement.InWatch"/> of the facts after
    /// against before for those same watches, or <see cref="Improvement.InSeats"/> of the seat states: worked out here,
    /// never read from a cache.</para>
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
        if (route.UsesSeats)
        {
            seatsBefore = SeatState.Of(before, route.AllWatches);
            seatsAfter = SeatState.Of(after, route.AllWatches);
        }
        foreach (var watch in route.StartedWith.Concat(route.WatchesOn).DistinctBy(w => w.TagId, StringComparer.Ordinal))
        {
            if (!movedBefore.Any(watch.Covers) && !movedAfter.Any(watch.Covers)) continue;
            var atStart = route.FactsAtStart(watch);
            var watchHarms = WatchHarm.New(atStart, WatchFacts.Of(before, watch, atStart), WatchFacts.Of(after, watch, atStart));
            found.AddRange(seatsAfter is null ? watchHarms : SeatHarm.DropSeatNarrowing(watchHarms, seatsAfter));
            if (Improvement.InWatch(WatchFacts.Of(after, watch, atStart), WatchFacts.Of(before, watch, atStart), seatsAfter, seatsBefore))
                improved = true;
            if (watch.StudentsChoose)
                foundInside.AddRange(SeatHarm.NewInsideNotes(watch, WatchFacts.Of(before, watch, atStart), WatchFacts.Of(after, watch, atStart)));
        }
        if (seatsBefore is not null && seatsAfter is not null)
        {
            found.AddRange(SeatHarm.New(route.SeatsAtStart, seatsBefore, seatsAfter));
            if (Improvement.InSeats(seatsAfter, seatsBefore)) improved = true;
        }
        found.AddRange(NewClashes.Of(before, after, movedIds));
        if (improved != promised.Improved) differences.Add(new Disagreement(DisagreementKind.ImprovedWrong));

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
        return differences;
    }
}
