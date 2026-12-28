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

    /// <summary>Sections have capacities but the watch has no Registration Goal, so nothing is claimed (see <see cref="RegistrationRiskFinder.NeedsGoal"/>).</summary>
    NeedsGoal,
}

/// <summary>What the signup's numbers are counted in.</summary>
public enum SignupBasis
{
    /// <summary>No figure was made.</summary>
    None,

    /// <summary>Real students and real seats, together with the other watches of the group.</summary>
    Seats,

    /// <summary>A made-up cohort of this watch alone, with even shares of its usable sections.</summary>
    EvenShares,
}

/// <summary>
/// One watch's typical signup: how many students random signup orders leave without a full slate. Immutable data.
/// The figures are a first look (<see cref="RegistrationTuning.FirstRuns"/> runs); a comparison of two signups works out
/// as many more runs as it needs from <see cref="Source"/> (<see cref="TypicalSignup.Compare"/>).
/// </summary>
/// <param name="WatchId">The watch's tag id.</param>
/// <param name="Status">Whether the signup was run.</param>
/// <param name="Basis">What the counts are in.</param>
/// <param name="Cohort">The students the counts are out of (the watch's students, or the made-up cohort).</param>
/// <param name="Mean">The average number left out over the first look's runs (the typical signup).</param>
/// <param name="BadYear">
/// The number left out in a bad year: the run that 1 in 20 is worse than, over the first look's runs. With 20 runs
/// that is the second worst; nothing on screen shows it yet (what it should rest on is Greg's open question).
/// </param>
public sealed record SignupRisk(string WatchId, SignupStatus Status, SignupBasis Basis, int Cohort, double Mean, int BadYear)
{
    /// <summary>The runs behind the figures, extended on demand; null for a record made by hand (tests) or with no figure.</summary>
    internal SignupRuns? Source { get; init; }

    /// <summary>The watch's index in <see cref="Source"/>.</summary>
    internal int Member { get; init; }

    /// <summary>How many runs <see cref="Mean"/> and <see cref="BadYear"/> rest on (0 with no figure).</summary>
    public int Runs { get; init; }

    /// <summary>
    /// Equal when the figures are: the runs behind them (<see cref="Source"/>, <see cref="Member"/>) are where more come
    /// from, not part of the answer, and two signups worked out separately for the same timetable are the same.
    /// </summary>
    /// <param name="other">The other record.</param>
    /// <returns><c>true</c> when every figure matches.</returns>
    public bool Equals(SignupRisk? other) =>
        other is not null && WatchId == other.WatchId && Status == other.Status && Basis == other.Basis
        && Cohort == other.Cohort && Mean.Equals(other.Mean) && BadYear == other.BadYear && Runs == other.Runs;

    /// <summary>A hash of the figures (see <see cref="Equals(SignupRisk?)"/>).</summary>
    /// <returns>The hash.</returns>
    public override int GetHashCode() => HashCode.Combine(WatchId, Status, Basis, Cohort, Mean, BadYear, Runs);
}

/// <summary>
/// The answer of <see cref="TypicalSignup.Compare"/>: whether a watch's typical signup got clearly worse, and the
/// figures the answer rests on. Immutable data.
/// </summary>
/// <param name="Worse">Whether the after signup leaves clearly more out (the harm line).</param>
/// <param name="Was">The average number left out before, over <paramref name="Runs"/> runs.</param>
/// <param name="Now">The average number left out after, over the same runs.</param>
/// <param name="Runs">How many paired runs the answer rests on (0 when the records had no runs behind them).</param>
public sealed record SignupComparison(bool Worse, double Was, double Now, int Runs);
