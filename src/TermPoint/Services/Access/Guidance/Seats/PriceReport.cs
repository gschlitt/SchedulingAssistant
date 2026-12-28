namespace TermPoint.Services.Access.Guidance;

/// <summary>One course part in a <see cref="PriceReport"/>. Immutable data.</summary>
/// <param name="Part">The part.</param>
/// <param name="Loss">The students lost to choices that used a scarce seat of it.</param>
/// <param name="Room">Its seats and the students who need one; null when a section has no capacity, or the sizes were made up.</param>
public sealed record PartLoss(PartKey Part, double Loss, PartRoom? Room);

/// <summary>A course part's seats against the students who all need one of them. Immutable data.</summary>
/// <param name="Seats">The seats of its usable sections.</param>
/// <param name="Students">The students who need one.</param>
/// <param name="Watches">How many watches those students are of (1 for the watch alone).</param>
public sealed record PartRoom(int Seats, int Students, int Watches)
{
    /// <summary>The seats left when every student has one.</summary>
    public int Spare => Seats - Students;
}

/// <summary>Two course parts in a <see cref="PriceReport"/>. Immutable data.</summary>
/// <param name="First">The part that comes first in the watch.</param>
/// <param name="Second">The other.</param>
/// <param name="Loss">The students lost to choices that used a scarce seat of both.</param>
public sealed record PairLoss(PartKey First, PartKey Second, double Loss);

/// <summary>
/// What prices say about a watch's registration risk (<see cref="RegistrationPrices.Measure"/>): the plain figures, with no
/// threshold applied but the number of registrations and the time allowed. <see cref="PartsCause.Of"/> decides from it.
/// Kept apart so that a report of these figures (the tuning test, or a tool made from it) shows exactly what the page's
/// answer rests on. Immutable data.
/// </summary>
/// <param name="WatchId">The watch.</param>
/// <param name="Students">Its students.</param>
/// <param name="Replayed">How many simulated registrations were replayed to the end. Only those that left someone out are.</param>
/// <param name="Lost">The watch's students those registrations left out, added up: what every share is a share of.</param>
/// <param name="Unexplained">How many of them were lost to choices no prices account for.</param>
/// <param name="ByOthers">How many of them were lost to a choice of another watch's student.</param>
/// <param name="Failed">Registrations given up because the solver found no answer.</param>
/// <param name="TimedOut">Whether the time ran out before every registration was replayed.</param>
/// <param name="Parts">The parts with any loss, most first (then in the watch's order).</param>
/// <param name="Pairs">The pairs with any loss, most first (then in the watch's order).</param>
public sealed record PriceReport(string WatchId, int Students, int Replayed, double Lost, double Unexplained, double ByOthers,
    int Failed, bool TimedOut, IReadOnlyList<PartLoss> Parts, IReadOnlyList<PairLoss> Pairs);

/// <summary>
/// The cause of a registration risk told by course parts: how two of them fit together, or one that has no room to spare.
/// Used when no sections can be named (<see cref="RegistrationCause"/>). Immutable data.
/// </summary>
/// <param name="First">The part, or the pair's first.</param>
/// <param name="Second">The pair's second part; null for one tight part.</param>
/// <param name="Room">The tight part's seats and students; null for a pair.</param>
public sealed record PartsCause(PartKey First, PartKey? Second, PartRoom? Room)
{
    /// <summary>
    /// Decides the cause from the figures (Greg, 2026-12-28). Every threshold is in <see cref="RegistrationTuning"/>.
    /// <list type="number">
    /// <item><b>One tight part:</b> the part behind the most loss among those behind more than <see cref="RegistrationTuning.CauseShare"/>
    /// of it whose spare seats are under <see cref="RegistrationTuning.TightSpareShare"/> of the students left out. Few spare seats
    /// alone prove nothing, and a large share alone may be the work of a clash.</item>
    /// <item><b>A pair:</b> the two parts behind the most loss together, when that is more than <see cref="RegistrationTuning.CauseShare"/>
    /// of it. It says more than one part does, so it is told instead of a tight part when it explains nearly as much
    /// (<see cref="RegistrationTuning.PairInsteadShare"/>).</item>
    /// <item><b>Otherwise nothing:</b> a wrong cause is worse than none.</item>
    /// </list>
    /// </summary>
    /// <param name="report">The figures; null for none.</param>
    /// <param name="leftOut">The students a registration leaves out on average: the figure the page shows.</param>
    /// <returns>The cause; null when nothing explains enough, or too few registrations were replayed.</returns>
    public static PartsCause? Of(PriceReport? report, double leftOut)
    {
        if (report is null || report.Lost <= 0 || report.Replayed < RegistrationTuning.FewestReplays) return null;
        double enough = RegistrationTuning.CauseShare * report.Lost;
        var tight = report.Parts.FirstOrDefault(p => p.Loss > enough && p.Room is { } room && room.Spare < RegistrationTuning.TightSpareShare * leftOut);
        var pair = report.Pairs.FirstOrDefault(p => p.Loss > enough);
        if (tight is not null && (pair is null || pair.Loss < RegistrationTuning.PairInsteadShare * tight.Loss))
            return new PartsCause(tight.Part, null, tight.Room);
        return pair is null ? null : new PartsCause(pair.First, pair.Second, null);
    }
}
