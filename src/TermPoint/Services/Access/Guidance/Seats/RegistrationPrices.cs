using System.Diagnostics;

namespace TermPoint.Services.Access.Guidance;

/// <summary>
/// What each student's choice costs the others in the simulated registrations behind a watch's risk (design:
/// <c>designs/access-guidance/registration-risk-cause.md</c>; Greg's price method, 2026-12-28). Desktop only: it needs the solver.
///
/// <para><b>Costly choices.</b> Before anyone registers, every student of the watch can have a full slate. After each choice,
/// <see cref="SeatingProgram"/> says how many of them still can, counting those already placed. When that number falls, the
/// choice cost the watch a place, and the prices just before it say which of the seats taken were scarce. The falls add up
/// to exactly the students the registration left out, so every student left out is accounted for once.</para>
///
/// <para><b>Other watches' students</b> register alongside, as they do for the risk figure. Only places lost by this watch count,
/// whoever's choice cost them: what the watch can still seat is asked with the seats the others have taken so far gone. With
/// reserves, only the seats the watch may take count, so another watch's student taking a seat held for that watch costs it
/// nothing (<see cref="TypicalSignup.Trace"/>).</para>
///
/// <para><b>Halving.</b> The number never rises, so a stretch of choices with the same number at both ends holds no costly one.
/// The rest are halved until single choices are left: about 120 questions instead of 1,231 on Toronto's first year.</para>
/// </summary>
internal sealed class RegistrationPrices
{
    /// <summary>Absorbs the solver's rounding: far below any real loss.</summary>
    private const double Tolerance = 1e-6;

    /// <summary>A choice that cost the watch a place.</summary>
    /// <param name="At">The choice's index in its registration.</param>
    /// <param name="Loss">The students it cost.</param>
    /// <param name="Own">Whether it was made by a student of the watch.</param>
    /// <param name="Scarce">The groups of the watch in which a scarce seat was taken, in order; empty when no prices account for the loss.</param>
    internal sealed record CostlyChoice(int At, double Loss, bool Own, int[] Scarce);

    private readonly SignupTrace _trace;
    private readonly IReadOnlyList<IReadOnlyList<string>> _start;
    private readonly TimeSpan _limit;
    private readonly CancellationToken _cancel;
    private readonly Stopwatch _clock = Stopwatch.StartNew();

    /// <summary>Whether to start on nothing more: out of time, or stopped.</summary>
    private bool IsOver => _cancel.IsCancellationRequested || _clock.Elapsed >= _limit;

    private RegistrationPrices(SignupTrace trace, IReadOnlyList<IReadOnlyList<string>> start, TimeSpan limit, CancellationToken cancel)
    {
        _trace = trace;
        _start = start;
        _limit = limit;
        _cancel = cancel;
    }

    /// <summary>
    /// Works out the figures for a watch with a registration risk. Can take up to <paramref name="limit"/> and a few seconds more,
    /// so never on the UI thread.
    /// </summary>
    /// <param name="inputs">The timetable.</param>
    /// <param name="watch">The watch.</param>
    /// <param name="model">The seat model of the timetable and every watch.</param>
    /// <param name="seats">The seat state from the same model; its slates are the ones started from.</param>
    /// <param name="limit">When to stop starting on more; null for <see cref="RegistrationTuning.PriceTimeLimit"/>.</param>
    /// <param name="cancel">
    /// Stops the work soon, without an exception: being stopped is ordinary here (another watch is opened), and one thrown on a
    /// background thread halts the debugger each time.
    /// </param>
    /// <returns>The figures; null when this build has no solver, or the work was stopped.</returns>
    /// <exception cref="ArgumentNullException">An argument that may not be null is.</exception>
    public static PriceReport? Measure(AccessInputs inputs, AccessWatch watch, SeatModel model, SeatState seats,
        TimeSpan? limit = null, CancellationToken cancel = default)
    {
        ArgumentNullException.ThrowIfNull(inputs);
        ArgumentNullException.ThrowIfNull(watch);
        ArgumentNullException.ThrowIfNull(model);
        ArgumentNullException.ThrowIfNull(seats);
        if (!SeatSolver.Available || cancel.IsCancellationRequested) return null;
        var trace = TypicalSignup.Trace(inputs, watch, model, RegistrationTuning.MostReplays);
        IReadOnlyList<IReadOnlyList<string>> start =
            [.. seats.Seeds.For(watch.TagId), .. model.Counted.FirstOrDefault(w => w.WatchId == watch.TagId)?.StartSlates ?? []];
        var prices = new RegistrationPrices(trace, start, limit ?? RegistrationTuning.PriceTimeLimit, cancel);

        int groups = trace.Search.GroupCount, replayed = 0, failed = 0;
        double lost = 0, unexplained = 0, byOthers = 0;
        var single = new double[groups];
        var pair = new double[groups, groups];
        foreach (var choices in prices.Replay())
        {
            if (choices is null) { failed++; continue; }
            replayed++;
            foreach (var choice in choices)
            {
                lost += choice.Loss;
                if (!choice.Own) byOthers += choice.Loss;
                if (choice.Scarce.Length == 0) unexplained += choice.Loss;
                for (int i = 0; i < choice.Scarce.Length; i++)
                {
                    single[choice.Scarce[i]] += choice.Loss;
                    for (int j = i + 1; j < choice.Scarce.Length; j++) pair[choice.Scarce[i], choice.Scarce[j]] += choice.Loss;
                }
            }
        }
        if (cancel.IsCancellationRequested) return null;
        bool timedOut = replayed + failed < trace.Runs.Count(r => r.LeftOut > 0);

        var keys = trace.Search.Groups.Select(g => new PartKey(g.CourseId, g.ComponentTypeId)).ToArray();
        var parts = Enumerable.Range(0, groups).Where(g => single[g] > 0).OrderByDescending(g => single[g])
            .Select(g => new PartLoss(keys[g], single[g], RoomOf(model, watch.TagId, keys[g]))).ToList();
        var pairs = Enumerable.Range(0, groups).SelectMany(g => Enumerable.Range(g + 1, groups - g - 1).Select(h => (G: g, H: h)))
            .Where(x => pair[x.G, x.H] > 0).OrderByDescending(x => pair[x.G, x.H])
            .Select(x => new PairLoss(keys[x.G], keys[x.H], pair[x.G, x.H])).ToList();
        return new PriceReport(watch.TagId, trace.Students, replayed, lost, unexplained, byOthers, failed, timedOut, parts, pairs);
    }

    /// <summary>The costly choices of each registration of a trace that left someone out. For tests; no time limit.</summary>
    /// <param name="trace">The registrations.</param>
    /// <returns>As <see cref="Replay"/>.</returns>
    internal static IReadOnlyList<IReadOnlyList<CostlyChoice>?> CostlyChoices(SignupTrace trace) =>
        new RegistrationPrices(trace, [], TimeSpan.MaxValue, default).Replay().ToList();

    /// <summary>
    /// A part's room: the seats of its usable sections less the students who need one, for the watch alone and for it with every
    /// watch that needs the part; the smaller, since either can run out. Only the seats those watches may take count
    /// (<see cref="SeatSplit.SeatsForAny"/>).
    /// </summary>
    /// <param name="model">The seat model.</param>
    /// <param name="watchId">The watch.</param>
    /// <param name="key">The part.</param>
    /// <returns>The room; null when the watch is not counted in seats, or a section of the part has no limit.</returns>
    private static PartRoom? RoomOf(SeatModel model, string watchId, PartKey key)
    {
        var part = new SeatPart(key.CourseId, key.ComponentTypeId);
        var users = model.Counted.Select(w => (w.WatchId, w.Students, Part: w.Parts.FirstOrDefault(p => p.Part == part)))
            .Where(w => w.Part is not null).ToList();
        if (users.Where(w => w.WatchId == watchId).ToList() is not [var own]) return null;
        var rooms = new[] { Room([own]), Room(users) };
        return rooms.Any(r => r is null) ? null : rooms.MinBy(r => r!.Spare);

        PartRoom? Room(IReadOnlyList<(string WatchId, int Students, WatchPart? Part)> of)
        {
            var ids = of.Select(w => w.WatchId).ToList();
            var seats = of.SelectMany(w => w.Part!.UsableIds).Distinct(StringComparer.Ordinal).Select(id => model.SeatsForAny(ids, id)).ToList();
            return seats.Any(s => s is null) ? null : new PartRoom(seats.Sum(s => s!.Value), of.Sum(w => w.Students), of.Count);
        }
    }

    /// <summary>The registrations that left someone out, one after the other until the time is up, each with its costly choices; null for one the solver failed on.</summary>
    private IEnumerable<IReadOnlyList<CostlyChoice>?> Replay()
    {
        SeatingProgram? program = null;
        try
        {
            foreach (var run in _trace.Runs.Where(r => r.LeftOut > 0))
            {
                program ??= SeatingProgram.Open(_trace.Search, _trace.Seats, _trace.Students, _start);
                if (program is null || IsOver) yield break;
                var choices = CostlyIn(program, run, out bool over);
                if (over) yield break;
                yield return choices;
                if (choices is not null) continue;
                program.Dispose();   // a solver that failed once is not asked again
                program = null;
            }
        }
        finally
        {
            program?.Dispose();
        }
    }

    /// <summary>The costly choices of one registration, in order.</summary>
    /// <param name="program">The watch's program.</param>
    /// <param name="run">The registration.</param>
    /// <param name="over">Whether the time ran out or the work was stopped; the answer is then null and means nothing.</param>
    /// <returns>The choices; null when the solver failed.</returns>
    private IReadOnlyList<CostlyChoice>? CostlyIn(SeatingProgram program, SignupRun run, out bool over)
    {
        int n = run.Choices.Count;
        var left = new int[n + 1][];
        var placed = new int[n + 1];
        left[0] = _trace.Seats;
        for (int k = 0; k < n; k++)
        {
            left[k + 1] = (int[])left[k].Clone();
            foreach (int c in run.Choices[k].Taken) if (left[k + 1][c] != int.MaxValue) left[k + 1][c]--;
            placed[k + 1] = placed[k] + (run.Choices[k].Own ? 1 : 0);
        }

        var answers = new Dictionary<int, SeatingProgram.Answer>();
        var found = new List<CostlyChoice>();
        bool late = false;
        bool done = Halve(0, n);
        over = late;
        return done ? found : null;

        // the watch's students who can have a slate after k choices, those placed already among them; null to give up
        double? CanHave(int k)
        {
            if (!answers.TryGetValue(k, out var answer))
            {
                late = IsOver;
                if (late || program.Solve(left[k], _trace.Students - placed[k]) is not { } solved) return null;
                answers[k] = answer = solved;
            }
            return placed[k] + answer.Seated;
        }

        bool Halve(int from, int to)
        {
            if (CanHave(from) is not { } before || CanHave(to) is not { } after) return false;
            if (before - after <= Tolerance) return true;
            if (to > from + 1) return Halve(from, (from + to) / 2) && Halve((from + to) / 2, to);
            found.Add(new CostlyChoice(from, before - after, run.Choices[from].Own, ScarceIn(program, left[from], _trace.Students - placed[from], answers[from], run.Choices[from])));
            return true;
        }
    }

    /// <summary>
    /// The groups in which a costly choice took a scarce seat. A student of the watch also uses up one of the students to come, so
    /// the choice is explained when the seats taken cost more than the one place the student got; another watch's student
    /// gives the watch nothing back, so any price explains it.
    /// </summary>
    private int[] ScarceIn(SeatingProgram program, int[] seats, int toCome, SeatingProgram.Answer answer, SignupChoice choice)
    {
        double free = (choice.Own ? 1 : 0) + Tolerance;
        var prices = answer.Prices;
        if (choice.Taken.Sum(c => prices[c]) <= free)
        {
            var dearest = program.DearestFor(seats, toCome, answer.Seated, choice);
            if (dearest is null || choice.Taken.Sum(c => dearest.Prices[c]) + (choice.Own ? dearest.Value : 0) <= free) return [];
            prices = dearest.Prices;
        }
        return choice.Taken.Where(c => prices[c] > Tolerance).Select(_trace.Search.GroupOfIndex).Distinct().Order().ToArray();
    }
}
