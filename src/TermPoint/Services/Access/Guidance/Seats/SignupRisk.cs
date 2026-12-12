namespace TermPoint.Services.Access.Guidance;

/// <summary>Whether a typical signup was run for a watch, and if not why not.</summary>
public enum SignupStatus
{
    /// <summary>The signup was run; the record has figures.</summary>
    Run,

    /// <summary>The watch has no full slate, so no student could finish.</summary>
    NoFullSlate,

    /// <summary>The watch could not be checked in full (see <see cref="WatchStatus"/>).</summary>
    NotChecked,

    /// <summary>The watch has more full slates than the signup will list.</summary>
    TooManyWeeks,
}

/// <summary>What the signup's numbers are counted in.</summary>
public enum SignupBasis
{
    /// <summary>No figure was made.</summary>
    None,

    /// <summary>Real students and real seats, together with the other watches of the group and the outside students.</summary>
    Seats,

    /// <summary>A made-up cohort of this watch alone, with even shares of its usable sections.</summary>
    EvenShares,
}

/// <summary>
/// One watch's typical signup: how many students random signup orders leave without a full slate. Immutable data.
/// </summary>
/// <param name="WatchId">The watch's tag id.</param>
/// <param name="Status">Whether the signup was run.</param>
/// <param name="Basis">What the counts are in.</param>
/// <param name="Cohort">The students the counts are out of (the watch's students, or the made-up cohort).</param>
/// <param name="Mean">The average number left out over the signup runs (the typical signup).</param>
/// <param name="BadYear">The number left out in a bad year: the run that 1 in 20 is worse than.</param>
public sealed record SignupRisk(string WatchId, SignupStatus Status, SignupBasis Basis, int Cohort, double Mean, int BadYear);
