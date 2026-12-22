namespace TermPoint.Services.Access.Guidance;

/// <summary>
/// How far a spot is judged (Greg, 2026-12-21: "drag first"). While the user holds a meeting and the pointer rests on a
/// place, the verdict is worked out in stages, quick parts first; each stage's verdict is true as far as it goes and
/// says how far it went (<see cref="SpotVerdict.Stage"/>).
/// </summary>
public enum JudgeStage
{
    /// <summary>
    /// No seat state is worked out. Watch harms, new clashes, the fix, the inside exposure notes and the reach. The
    /// narrowing harms of watches that are counted in seats in the timetable now (<c>SeatsNow.IsCounted</c>) are held
    /// back: for a watch counted in seats a seat shortage replaces narrowing as harm, and that is judged at the
    /// <see cref="Seats"/> stage. The seat state now stands in for the spot's, which the press has already worked out.
    /// </summary>
    Quick,

    /// <summary>
    /// Plus the seat check: seat shortages, seat exposure notes and the watches the seats leave unchecked. No signups
    /// are run, so no registration risk.
    /// </summary>
    Seats,

    /// <summary>Everything: the same as the map's full judging.</summary>
    Full,
}
