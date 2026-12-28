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
/// <param name="Students">The watch's students (its Registration Goal).</param>
/// <param name="LeftOut">How many of them a signup leaves out on average.</param>
/// <param name="Cause">What usually gets them stuck; null when no one pair of parts explains most of it.</param>
public sealed record RegistrationRisk(int Students, double LeftOut, RegistrationCause? Cause);

/// <summary>
/// Registration risk of a watch as the timetable stands (Greg, 2026-12-27: "registration risk should be registered as a
/// problem on the access panel", with "what the risk actually is"). Everyone could have a seat, yet students who choose
/// for themselves fill the wrong sections first. Pure and static.
///
/// <para><b>The cause.</b> When a student is stuck, some two parts of the slate often have only sections left that clash
/// with each other. The pair that explains most of the students left out over <see cref="CauseRuns"/> signups is named;
/// a dead end that takes three or more parts to see is not (a real case: Toronto's first year), and the risk then has
/// no cause. Openness is asked of the signup for the watch (<see cref="SignupSimulation.IsOpenTo"/>), never read from the
/// sections' seats, so reserved seats would need no change here.</para>
/// </summary>
public static class RegistrationRiskFinder
{
    /// <summary>The share of the Registration Goal left out from which it is a problem.</summary>
    internal const double MinShare = 0.01;

    /// <summary>The fewest students left out that are a problem, however small the watch (Greg, 2026-12-18: "a flag for one student lost is useless").</summary>
    internal const double MinStudents = 2;

    /// <summary>How many signup orders are looked at for the cause.</summary>
    private const int CauseRuns = 40;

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
    /// unticked, when its students are not counted in seats, or when it has a seat shortage (alone or shared): students are
    /// then left out however they register, and that problem says so.
    /// </returns>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    internal static RegistrationRisk? Find(AccessInputs inputs, IReadOnlyList<AccessWatch> watches, string watchId, SeatModel model, SeatState seats)
    {
        ArgumentNullException.ThrowIfNull(watches);
        ArgumentNullException.ThrowIfNull(model);
        ArgumentNullException.ThrowIfNull(seats);
        if (watches.FirstOrDefault(w => w.TagId == watchId) is not { StudentsChoose: true, Students: { } students } || !seats.IsCounted(watchId)) return null;
        if (SeatFacts.Whole(seats.SeatsOf(watchId)!.AloneShort) > 0 || SeatFacts.Whole(seats.GroupOf(watchId)?.SharedShort ?? 0) > 0) return null;

        // only this watch's figure is wanted; the others still sign up beside it, ticked or not
        var asked = watches.Select(w => w.TagId == watchId ? w : w with { StudentsChoose = false }).ToList();
        var risk = TypicalSignup.Run(inputs, asked, model, TypicalSignup.Runs).Single();
        var (reaches, mean) = TypicalSignup.Reaches(risk, Math.Max(MinStudents, MinShare * students));
        return reaches ? new RegistrationRisk(students, mean, CauseOf(model, watchId)) : null;
    }

    /// <summary>What usually gets a watch's students stuck; null when no pair of parts explains more than half of those left out.</summary>
    private static RegistrationCause? CauseOf(SeatModel model, string watchId)
    {
        var search = model.Counted.First(w => w.WatchId == watchId).Search.Search;
        // a section in no full slate is not one the students could have taken
        var usable = Enumerable.Range(0, search.CandidateCount).Select(c => search.ExistsWith(search.SectionAt(c))).ToArray();
        var stuckOpen = new Dictionary<int, bool[]>();
        var lost = TypicalSignup.Watched(model, watchId, CauseRuns, (sim, watch, run) =>
            stuckOpen[run] = usable.Select((u, c) => u && sim.IsOpenTo(watch, c)).ToArray());

        var pairs = new List<(int G, int H, long Lost, List<int> Runs)>();
        for (int g = 0; g < search.GroupCount; g++)
            for (int h = g + 1; h < search.GroupCount; h++)
            {
                var runs = stuckOpen.Where(r => NeverFit(search, g, h, r.Value)).Select(r => r.Key).ToList();
                pairs.Add((g, h, runs.Sum(r => (long)lost[r]), runs));
            }
        long total = lost.Sum(x => (long)x);
        foreach (var pair in pairs.Where(p => p.Lost * 2 > total).OrderByDescending(p => p.Lost))
        {
            // the sections left over in most of those signups, weighed by how many students each left out
            bool Usual(int c) => pair.Runs.Where(r => stuckOpen[r][c]).Sum(r => (long)lost[r]) * 2 > pair.Lost;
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
