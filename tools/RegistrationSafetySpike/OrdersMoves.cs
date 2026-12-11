using System.Diagnostics;
using TermPoint.Models;
using TermPoint.Services.Access;
using TermPoint.Services.Access.Guidance;

namespace RegistrationSafetySpike;

/// <summary>
/// The Moves part of the <c>--orders</c> mode: random single-meeting moves in scenario caps0, with the worst-order
/// readings (W1, W2) and the typical reading (T, seed 9000) recomputed for every program, to see whether the readings
/// disagree about harm on real moves.
/// </summary>
internal static class OrdersMoves
{
    /// <summary>One (spot, program) pair's deltas, after minus before, in students.</summary>
    private readonly record struct Pair(double W1, double W2, double T);

    /// <summary>Picks the spots, recomputes each, prints a line per spot and the agreement tables.</summary>
    /// <param name="say">Output sink.</param>
    /// <param name="flags">Collects flags.</param>
    /// <param name="setup">The shared setup.</param>
    /// <param name="progs">The baseline run programs.</param>
    /// <param name="infos">Each program's watch and section sets.</param>
    /// <param name="sc">The caps0 scenario.</param>
    /// <param name="baseline">The caps0 baseline results.</param>
    /// <param name="legal">The legal start times of the semester's academic year.</param>
    /// <param name="opt">The options (number of moves, time budget).</param>
    public static void Run(Action<string> say, List<string> flags, SeatSetup setup, List<Prog> progs, List<ProgInfo> infos,
        Scenario sc, ScenarioResult baseline, IReadOnlyList<LegalStartTime> legal, OrdersOptions opt)
    {
        var clock = Stopwatch.StartNew();
        say($"== Moves (scenario caps0; K = {opt.Moves}, budget {opt.BudgetMin:F0} min)");
        var usable = infos.SelectMany(i => i.Usable).ToHashSet();
        var pool = setup.Secs.Where(s => usable.Contains(s.Id) && s.Schedule.Count > 0).ToList();
        var grid = PlacementGrid.Weekdays(legal);
        var rng = new Random(42);
        var picks = new List<(Section Sec, Spot Spot)>(); int noSpot = 0;
        int candidates = pool.Count;
        while (picks.Count < opt.Moves && pool.Count > 0)
        {
            int i = rng.Next(pool.Count);
            var sec = pool[i]; pool.RemoveAt(i);
            var spots = Placements.Of(sec, 0, false, grid);
            if (spots.Count == 0) { noSpot++; continue; }
            picks.Add((sec, spots[rng.Next(spots.Count)]));
        }
        say($"Candidate sections {candidates}; picked {picks.Count} (skipped {noSpot} with no spot)");

        int P = progs.Count;
        var resid = WorstOrder.Residual(sc.Seats, sc.Comps);
        var outN = sc.Comps.Select(c => (int)Math.Round(c.Demand)).ToArray();
        var studentN = progs.Select(p => p.N).ToArray();
        var pairs = new List<Pair>(); var spotSeconds = new List<double>();
        int ran = 0, markedPairs = 0;
        foreach (var (sec, spot) in picks)
        {
            if (clock.Elapsed.TotalMinutes >= opt.BudgetMin) break;
            var spotClock = Stopwatch.StartNew();
            var after = spot.ApplyTo(setup.Inputs);
            var progs2 = progs.ToList();
            var marked = new bool[P]; int affected = 0, changed = 0;
            for (int p = 0; p < P; p++)
            {
                if (!infos[p].Covered.Contains(sec.Id)) continue;
                affected++;
                var facts = WatchFacts.Of(after, infos[p].Watch);
                if (facts.Status != WatchStatus.Checked || !facts.HasFullSlate) { marked[p] = true; continue; }
                var prep = new WatchPrep(after, infos[p].Watch);
                var listed = prep.ListSlates(SeatSetup.SlateCap, out bool many);
                if (many || listed.Count == 0) { marked[p] = true; continue; }
                var slates = Orders.SlatesOf(setup, prep, listed);
                if (!SameSlates(slates, progs[p].Slates)) changed++;
                progs2[p] = progs[p] with { Slates = slates };
            }
            markedPairs += marked.Count(m => m);

            var d1 = new double[P]; var d2 = new double[P]; var dT = new double[P];
            double w1Sec = 0, w2Sec = 0, inMoved = 0;
            for (int p = 0; p < P; p++)
            {
                if (marked[p]) { d1[p] = d2[p] = dT[p] = double.NaN; continue; }
                var w1 = WorstOrder.Solve(progs2, sc.Seats, sc.Comps, p);
                var w2 = WorstOrder.Solve(progs2, resid, [], p);
                w1Sec += w1.Seconds; w2Sec += w2.Seconds;
                if (infos[p].Covered.Contains(sec.Id)) inMoved += w1.Seconds + w2.Seconds;
                Orders.CheckStatus(flags, $"move {Label(sec, spot, setup)}", "W1", progs[p].Name, w1);
                Orders.CheckStatus(flags, $"move {Label(sec, spot, setup)}", "W2", progs[p].Name, w2);
                d1[p] = w1.Feasible ? progs[p].N - w1.Objective - baseline.W1[p] : double.NaN;
                d2[p] = w2.Feasible ? progs[p].N - w2.Objective - baseline.W2[p] : double.NaN;
            }
            var tClock = Stopwatch.StartNew();
            var lost = Orders.Simulator(progs2, sc).Run(studentN, outN, 500, 9000).Lost;
            double tSec = tClock.Elapsed.TotalSeconds;
            for (int p = 0; p < P; p++) if (!marked[p]) dT[p] = lost[p].Average() - baseline.T0[p];

            ran++;
            spotSeconds.Add(spotClock.Elapsed.TotalSeconds);
            say($"#{ran} {Label(sec, spot, setup)} | W1 all {w1Sec:F1} s, W2 all {w2Sec:F1} s, T {tSec:F1} s, MIPs of programs containing it {inMoved:F1} s | programs covering {affected}, slates changed {changed}, marked {marked.Count(m => m)}");
            if (changed == 0)
                for (int p = 0; p < P; p++)
                    if (!marked[p] && (Math.Abs(d1[p]) > 1e-6 || Math.Abs(d2[p]) > 1e-6 || Math.Abs(dT[p]) > 1e-9))
                        flags.Add($"move {Label(sec, spot, setup)}: no slate changed but {progs[p].Name} deltas are W1 {d1[p]:F4}, W2 {d2[p]:F4}, T {dT[p]:F4}");
            for (int p = 0; p < P; p++)
            {
                if (marked[p]) { say($"   {progs[p].Name}: marked (lost its full slate or went over the slate cap), left out"); continue; }
                if (Math.Abs(d1[p]) >= 0.05 || Math.Abs(d2[p]) >= 0.05 || Math.Abs(dT[p]) >= 0.05)
                    say($"   {progs[p].Name}: dW1 {d1[p]:+0.0;-0.0;0.0}, dW2 {d2[p]:+0.0;-0.0;0.0}, dT {dT[p]:+0.0;-0.0;0.0}");
                pairs.Add(new Pair(d1[p], d2[p], dT[p]));
            }
        }
        say($"Spots run: {ran} of {picks.Count} picked (budget {opt.BudgetMin:F0} min, used {clock.Elapsed.TotalMinutes:F1} min); (spot, program) pairs compared {pairs.Count}; program-spots marked {markedPairs}");
        if (spotSeconds.Count > 0) say($"Seconds per spot: mean {spotSeconds.Average():F1}, max {spotSeconds.Max():F1}");
        Summary(say, pairs);
    }

    /// <summary>Prints the harm and "better" counts and the agreement tables.</summary>
    /// <param name="say">Output sink.</param>
    /// <param name="pairs">All compared (spot, program) pairs.</param>
    private static void Summary(Action<string> say, List<Pair> pairs)
    {
        var ok = pairs.Where(q => !double.IsNaN(q.W1) && !double.IsNaN(q.W2) && !double.IsNaN(q.T)).ToList();
        say($"Pairs with all three readings available: {ok.Count} of {pairs.Count}");
        var (w1, w2, t) = (ok.Select(q => q.W1).ToArray(), ok.Select(q => q.W2).ToArray(), ok.Select(q => q.T).ToArray());
        say($"Harm (delta >= 0.5): W1 {w1.Count(d => d >= 0.5)}, W2 {w2.Count(d => d >= 0.5)}, T {t.Count(d => d >= 0.5)}; T at >= 2: {t.Count(d => d >= 2)}");
        say($"Better (delta <= -0.5): W1 {w1.Count(d => d <= -0.5)}, W2 {w2.Count(d => d <= -0.5)}, T {t.Count(d => d <= -0.5)}; T at <= -2: {t.Count(d => d <= -2)}");
        say("Agreement tables: both / only first / only second / neither");
        foreach (var (kind, hit) in new (string, Func<double, double, bool>)[] { ("harm", (d, th) => d >= th), ("better", (d, th) => d <= -th) })
        {
            Table(say, $"{kind} W1 vs T (T at 0.5)", w1, t, hit, 0.5, 0.5);
            Table(say, $"{kind} W1 vs T (T at 2)", w1, t, hit, 0.5, 2);
            Table(say, $"{kind} W2 vs T (T at 0.5)", w2, t, hit, 0.5, 0.5);
            Table(say, $"{kind} W2 vs T (T at 2)", w2, t, hit, 0.5, 2);
            Table(say, $"{kind} W1 vs W2", w1, w2, hit, 0.5, 0.5);
        }
    }

    /// <summary>Prints one agreement table line.</summary>
    /// <param name="say">Output sink.</param>
    /// <param name="title">The table's name.</param>
    /// <param name="a">The first reading's deltas.</param>
    /// <param name="b">The second reading's deltas.</param>
    /// <param name="hit">Whether a delta counts at a threshold.</param>
    /// <param name="thA">The first reading's threshold.</param>
    /// <param name="thB">The second reading's threshold.</param>
    private static void Table(Action<string> say, string title, double[] a, double[] b, Func<double, double, bool> hit, double thA, double thB)
    {
        int both = 0, onlyA = 0, onlyB = 0, neither = 0;
        for (int i = 0; i < a.Length; i++)
        {
            bool x = hit(a[i], thA), y = hit(b[i], thB);
            if (x && y) both++; else if (x) onlyA++; else if (y) onlyB++; else neither++;
        }
        say($"   {title}: both {both} / only first {onlyA} / only second {onlyB} / neither {neither}");
    }

    /// <summary>Whether two slate lists are the same lists of the same slates, in the same order.</summary>
    /// <param name="a">The first list.</param>
    /// <param name="b">The second list.</param>
    /// <returns><c>true</c> when equal.</returns>
    private static bool SameSlates(int[][] a, int[][] b) =>
        a.Length == b.Length && a.Zip(b).All(t => t.First.AsSpan().SequenceEqual(t.Second));

    /// <summary>A short label of a move: the section, and the day and start of the new spot.</summary>
    /// <param name="sec">The moved section.</param>
    /// <param name="spot">The spot.</param>
    /// <param name="setup">The shared setup.</param>
    /// <returns>For example "CIVL 200 101 to Tue 09:30".</returns>
    private static string Label(Section sec, Spot spot, SeatSetup setup) =>
        $"{setup.Name(sec)} to {(spot.Day is >= 1 and <= 7 ? new[] { "Mon", "Tue", "Wed", "Thu", "Fri", "Sat", "Sun" }[spot.Day - 1] : spot.Day.ToString())} {spot.StartMinutes / 60:00}:{spot.StartMinutes % 60:00}";
}
