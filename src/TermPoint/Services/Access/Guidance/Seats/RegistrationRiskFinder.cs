namespace TermPoint.Services.Access.Guidance;

/// <summary>
/// Why students of a watch get stuck in a typical signup: two parts of the slate whose sections still open to them never
/// fit together. Immutable data; every list is in the watch's candidate order and not empty.
/// </summary>
/// <param name="LeftIds">Sections of one part that still have seats nobody of the watch can use: the side of the pair with fewer of them (Greg, 2026-12-28).</param>
/// <param name="NeededIds">The only sections of the other part they fit, which have filled.</param>
/// <param name="ChooserIds">The sections of the first part whose students can take a needed section or another one: those who fill the needed ones.</param>
public sealed record RegistrationCause(IReadOnlyList<string> LeftIds, IReadOnlyList<string> NeededIds, IReadOnlyList<string> ChooserIds);

/// <summary>A watch whose typical signup leaves too many students without a full slate. Immutable data.</summary>
/// <param name="Students">The watch's students (its Registration Goal), or the made-up number of them when <paramref name="SizesAssumed"/>.</param>
/// <param name="LeftOut">How many of them a signup leaves out on average.</param>
/// <param name="Cause">What usually gets them stuck; null when no one pair of parts explains most of it.</param>
/// <param name="SizesAssumed">Whether the sections were taken to be similar in size, because none has a capacity.</param>
/// <param name="Parts">The cause told by course parts, worked out later and only when <paramref name="Cause"/> is null; null while unknown or for none.</param>
/// <param name="IsSeekingCause">Whether <paramref name="Parts"/> is still being worked out.</param>
/// <param name="NoCauseFound">Whether both ways of finding a cause were tried and neither gave one. False when the second could not run (no solver, as in the browser).</param>
public sealed record RegistrationRisk(int Students, double LeftOut, RegistrationCause? Cause, bool SizesAssumed = false,
    PartsCause? Parts = null, bool IsSeekingCause = false, bool NoCauseFound = false);

/// <summary>
/// Registration risk of a watch as the timetable stands (Greg, 2026-12-27: "registration risk should be registered as a
/// problem on the access panel", with "what the risk actually is"). Everyone could have a seat, yet students who choose
/// for themselves fill the wrong sections first. Pure and static.
///
/// <para><b>Without capacities</b> the sections are taken to be similar in size and just big enough for a made-up number of
/// students, goal or no goal (Greg, 2026-12-11 and 2026-12-28). With capacities but no goal nothing is claimed and the
/// detail asks for one (<see cref="NeedsGoal"/>): similar sizes leave no seat to spare, and on UVic and Georgia Tech
/// (2026-12-28) they flagged 9 of 10 watches, where the real seats of a watch filled to its most flagged one.</para>
///
/// <para><b>The cause.</b> When a student is stuck, some two parts of the slate often have only sections left that clash
/// with each other. The pair that explains most of the students left out over <see cref="RegistrationTuning.CauseRuns"/> signups is named;
/// a dead end that takes three or more parts to see is not (a real case: Toronto's first year), and the risk then has
/// no cause here: the watch's page asks the prices for one (<see cref="RegistrationPrices"/>). Openness is asked of the signup for the watch (<see cref="SignupSimulation.IsOpenTo"/>), never read from the
/// sections' seats, so reserved seats would need no change here.</para>
///
/// <para>The thresholds are in <see cref="RegistrationTuning"/>.</para>
/// </summary>
public static class RegistrationRiskFinder
{
    /// <summary>
    /// The registration risk of a watch.
    /// </summary>
    /// <param name="inputs">The timetable.</param>
    /// <param name="watches">Every watch: those sharing courses with this one sign up beside it.</param>
    /// <param name="watchId">The watch.</param>
    /// <param name="model">The seat model of <paramref name="inputs"/> and <paramref name="watches"/>.</param>
    /// <param name="seats">The seat state from the same model.</param>
    /// <returns>
    /// The risk; null when there is none worth a flag, when the watch's box "Students choose their own sections" is
    /// unticked, when it could not be checked, when only a goal is missing (<see cref="NeedsGoal"/>), or when it has a seat
    /// shortage (alone or shared): students are then left out however they register, and that problem says so.
    /// </returns>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    internal static RegistrationRisk? Find(AccessInputs inputs, IReadOnlyList<AccessWatch> watches, string watchId, SeatModel model, SeatState seats)
    {
        ArgumentNullException.ThrowIfNull(watches);
        ArgumentNullException.ThrowIfNull(model);
        ArgumentNullException.ThrowIfNull(seats);
        if (watches.FirstOrDefault(w => w.TagId == watchId) is not { StudentsChoose: true } watch || NeedsGoal(inputs, watch)) return null;
        if (SeatFacts.Whole(seats.SeatsOf(watchId)?.AloneShort ?? 0) > 0 || SeatFacts.Whole(seats.GroupOf(watchId)?.SharedShort ?? 0) > 0) return null;

        // only this watch's figure is wanted; the others still sign up beside it, ticked or not
        var asked = watches.Select(w => w.TagId == watchId ? w : w with { StudentsChoose = false }).ToList();
        var risk = TypicalSignup.Run(inputs, asked, model, RegistrationTuning.MostRuns).Single();
        bool assumed = risk.Basis == SignupBasis.EvenShares;
        var (reaches, mean) = TypicalSignup.Reaches(risk, assumed ? RegistrationTuning.ListedShare * risk.Cohort
            : Math.Max(RegistrationTuning.ListedStudents, RegistrationTuning.ListedShare * risk.Cohort));
        return reaches ? new RegistrationRisk(risk.Cohort, mean, CauseOf(inputs, watch, model), assumed) : null;
    }

    /// <summary>
    /// Whether only a Registration Goal is missing to check a watch's registration risk: its students choose their own
    /// sections, some of its sections have capacities, and it has a full slate.
    /// </summary>
    /// <param name="inputs">The timetable.</param>
    /// <param name="watch">The watch.</param>
    /// <returns><c>true</c> when a goal would let it be checked.</returns>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    public static bool NeedsGoal(AccessInputs inputs, AccessWatch watch)
    {
        ArgumentNullException.ThrowIfNull(inputs);
        ArgumentNullException.ThrowIfNull(watch);
        if (watch is not { StudentsChoose: true, Students: null }) return false;
        var search = WatchSearch.Of(inputs, watch);
        return search.Status == WatchStatus.Checked && search.Candidates.Any(s => inputs.CapOf(s).HasValue) && search.Search.Exists();
    }

    /// <summary>What usually gets a watch's students stuck; null when no pair of parts explains more than half of those left out.</summary>
    private static RegistrationCause? CauseOf(AccessInputs inputs, AccessWatch watch, SeatModel model)
    {
        var search = (model.Counted.FirstOrDefault(w => w.WatchId == watch.TagId)?.Search ?? WatchSearch.Of(inputs, watch)).Search;
        // a section in no full slate is not one the students could have taken
        var usable = Enumerable.Range(0, search.CandidateCount).Select(c => search.ExistsWith(search.SectionAt(c))).ToArray();
        var stuckOpen = new Dictionary<int, bool[]>();
        var lost = TypicalSignup.Watched(inputs, watch, model, RegistrationTuning.CauseRuns, (sim, member, run) =>
            stuckOpen[run] = usable.Select((u, c) => u && sim.IsOpenTo(member, c)).ToArray());

        var pairs = new List<(int G, int H, long Lost, List<int> Runs)>();
        for (int g = 0; g < search.GroupCount; g++)
            for (int h = g + 1; h < search.GroupCount; h++)
            {
                var runs = stuckOpen.Where(r => NeverFit(search, g, h, r.Value)).Select(r => r.Key).ToList();
                pairs.Add((g, h, runs.Sum(r => (long)lost[r]), runs));
            }
        long total = lost.Sum(x => (long)x);
        foreach (var pair in pairs.Where(p => p.Lost > RegistrationTuning.CauseShare * total).OrderByDescending(p => p.Lost))
        {
            // the sections left over in most of those signups, weighed by how many students each left out
            bool Usual(int c) => pair.Runs.Where(r => stuckOpen[r][c]).Sum(r => (long)lost[r]) > RegistrationTuning.UsualSectionShare * pair.Lost;
            var cause = new[] { Side(pair.G, pair.H), Side(pair.H, pair.G) }.OfType<(double Reach, RegistrationCause Cause)>()
                .OrderBy(s => s.Cause.LeftIds.Count).ThenBy(s => s.Reach).Select(s => s.Cause).FirstOrDefault();
            if (cause is not null) return cause;

            // The pair told from one side: the sections of g left over, and what they need in h. The side with fewer sections
            // is told (Greg, 2026-12-28: always), then the one that reaches the smaller share of the other part.
            (double Reach, RegistrationCause Cause)? Side(int g, int h)
            {
                var left = search.MembersOf(g).Where(Usual).ToList();
                var others = search.MembersOf(h).Where(c => usable[c]).ToList();
                var needed = others.Where(c => left.Any(l => search.FitTogether(l, c))).ToList();
                var instead = others.Except(needed).Where(Usual).ToList();
                // someone must have had the choice, or it is not a matter of who registers first
                var choosers = search.MembersOf(g).Where(c => usable[c] && !left.Contains(c)
                    && needed.Any(n => search.FitTogether(c, n)) && instead.Any(n => search.FitTogether(c, n))).ToList();
                return left.Count > 0 && needed.Count > 0 && choosers.Count > 0
                    ? ((double)needed.Count / others.Count, new RegistrationCause(Ids(left), Ids(needed), Ids(choosers)))
                    : null;
            }
        }
        return null;

        IReadOnlyList<string> Ids(IEnumerable<int> candidates) => candidates.Select(c => search.SectionAt(c).Id).ToList();
    }

    /// <summary>Whether two parts both have open sections and none of one fits any of the other.</summary>
    private static bool NeverFit(SlateSearch search, int g, int h, bool[] open)
    {
        var first = search.MembersOf(g).Where(c => open[c]).ToList();
        var second = search.MembersOf(h).Where(c => open[c]).ToList();
        return first.Count > 0 && second.Count > 0 && !first.Any(a => second.Any(b => search.FitTogether(a, b)));
    }
}
