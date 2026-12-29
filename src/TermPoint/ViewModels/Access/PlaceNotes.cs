using TermPoint.Models;
using TermPoint.Services.Access;
using TermPoint.Services.Access.Guidance;
using TermPoint.ViewModels.Management;

namespace TermPoint.ViewModels.Access;

/// <summary>
/// What the box by the pointer says about one watch beyond the place's verdict (<see cref="SpotVerdict"/>): changes the
/// guidance engine does not count as harms or gains, but the user should see before dropping (Greg, 2026-12-28: every drag
/// gives the same answer, so what only the plain drag's box said is kept).
/// </summary>
/// <param name="Worse">What gets worse, each a red reason ("every slate would use CHEM 101 A").</param>
/// <param name="Better">What gets better, each a green reason.</param>
/// <param name="Students">
/// The students figure; null when not known. One that stays the same is said only beside a problem the user set out to fix
/// (Greg, 2026-12-29: a fix says what it gained). Left out of a row whose verdict already gives seats.
/// </param>
public sealed record PlaceNote(IReadOnlyList<string> Worse, IReadOnlyList<string> Better, StudentsFigure? Students);

/// <summary>Works out the <see cref="PlaceNote"/>s of a place. Pure: safe on a background thread.</summary>
public static class PlaceNotes
{
    /// <summary>No notes: every watch is as the verdict says.</summary>
    public static readonly IReadOnlyDictionary<string, PlaceNote> None = new Dictionary<string, PlaceNote>();

    /// <summary>The notes of the watches covering a section, if its meetings went where <paramref name="schedule"/> puts them.</summary>
    /// <param name="saved">The semester's access results, for the timetable the section is dragged in.</param>
    /// <param name="sectionId">The section.</param>
    /// <param name="schedule">Its whole schedule after the drop.</param>
    /// <param name="hostedNow">
    /// Each watch's students figure now, by tag id, where it is known (<see cref="AccessState.HostedOf"/>, read on the UI
    /// thread). One still being counted is worked out here, so a watch that loses students is never said to be unchanged.
    /// </param>
    /// <param name="cancel">Stops the work between its steps.</param>
    /// <returns>A note per watch with something to say, by tag id.</returns>
    /// <exception cref="OperationCanceledException"><paramref name="cancel"/> was cancelled.</exception>
    public static IReadOnlyDictionary<string, PlaceNote> Of(SemesterAccess saved, string sectionId, IReadOnlyList<SectionDaySchedule> schedule,
        IReadOnlyDictionary<string, WatchHosted?> hostedNow, CancellationToken cancel)
    {
        if (WhatIf(saved, sectionId, schedule, cancel) is not var (view, changes)) throw new OperationCanceledException(cancel);
        var touched = changes.Select(c => c.WatchId).ToHashSet(StringComparer.Ordinal);
        var watches = saved.Watches.Select(w => w.Watch).Where(w => touched.Contains(w.TagId)).ToList();
        var then = SeatCheck.MostHosted(view, watches).ToDictionary(h => h.WatchId, StringComparer.Ordinal);
        cancel.ThrowIfCancellationRequested();
        var uncounted = watches.Where(w => hostedNow.GetValueOrDefault(w.TagId) is null).ToList();
        var counted = uncounted.Count == 0 ? []
            : SeatCheck.MostHosted(saved.Inputs, uncounted).ToDictionary(h => h.WatchId, StringComparer.Ordinal);
        cancel.ThrowIfCancellationRequested();

        var notes = new Dictionary<string, PlaceNote>(StringComparer.Ordinal);
        foreach (var change in changes)
        {
            var (worse, better) = AccessText.BeyondTheVerdict(view, change);
            var now = hostedNow.GetValueOrDefault(change.WatchId) ?? counted.GetValueOrDefault(change.WatchId);
            var watch = watches.First(w => w.TagId == change.WatchId);
            cancel.ThrowIfCancellationRequested();
            var students = now is null || !then.TryGetValue(change.WatchId, out var after) || now.Unlimited && after.Unlimited && after.Status != SeatStatus.NoCaps ? null
                : now.Status == SeatStatus.NoCaps && after.Status == SeatStatus.NoCaps
                    ? AccessText.RoomText(now.Room ?? EvenRoom.Of(saved.Inputs, watch), EvenRoom.Of(view, watch))
                : now.Status == SeatStatus.NoFullSlate && after.Status == SeatStatus.NoCaps ? AccessText.RoomText(0, EvenRoom.Of(view, watch))
                : AccessText.WouldHoldText(now, after, watch.Students);
            if (worse.Count + better.Count > 0 || students is not null) notes[change.WatchId] = new PlaceNote(worse, better, students);
        }
        return notes;
    }

    /// <summary>The quick check of a place (<see cref="AccessChanges.WhatIf"/>): the watches covering a section, before and after.</summary>
    /// <param name="saved">The semester's access results.</param>
    /// <param name="sectionId">The section.</param>
    /// <param name="schedule">Its whole schedule after the drop.</param>
    /// <param name="cancel">Cancels the check.</param>
    /// <returns>The timetable after the drop and each touched watch's change; null when cancelled.</returns>
    /// <remarks>It never throws when cancelled (<see cref="AccessChanges.WhatIf"/> says why).</remarks>
    public static (AccessInputs View, IReadOnlyList<WatchChange> Changes)? WhatIf(SemesterAccess saved, string sectionId,
        IReadOnlyList<SectionDaySchedule> schedule, CancellationToken cancel)
    {
        var moved = SectionListViewModel.CloneSection(saved.Inputs.Sections.First(s => s.Id == sectionId));
        moved.Schedule = [.. schedule];
        return AccessChanges.WhatIf(saved, new Proposal([moved], []), cancel);
    }
}
