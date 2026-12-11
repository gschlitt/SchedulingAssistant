using System.Diagnostics;

namespace RegistrationSafetySpike;

/// <summary>A node's answer: an upper bound on m* (exact when <see cref="Exact"/>) and the bad seating behind it.</summary>
/// <param name="Value">The value.</param>
/// <param name="Exact">Whether every solve underneath was proven optimal.</param>
/// <param name="Why">Slates (global section indexes, partial) with their share of the whole cohort.</param>
public sealed record Node(double Value, bool Exact, List<(int[] Slate, double X)> Why);

/// <summary>What the split found, for the report.</summary>
public sealed class SplitStats
{
    /// <summary>Prime pieces with two or more parts: (sections, slates or -1 when capped).</summary>
    public List<(int Sections, int Parts, long Slates)> Primes = [];
    public int UnbalancedUnions;
    public int Unions, Joins;
    public bool SlateCapHit, TimeLimitHit;
    public List<string> Statuses = [];
    public double SolveSeconds;
}

/// <summary>Result 3's split (disjoint unions and joins) with the exact MIP on the prime pieces.</summary>
public sealed class Splitter
{
    public const int SlateCap = 200_000;
    private readonly int[] _part;
    private readonly double[] _c;
    private readonly bool[][] _adj;
    private readonly double _timeLimit;

    /// <summary>The statistics gathered so far.</summary>
    public SplitStats Stats { get; } = new();

    /// <summary>Creates a splitter over a together graph.</summary>
    /// <param name="part">Part of each section.</param>
    /// <param name="c">Share of each section (each part totals 1 over all sections).</param>
    /// <param name="adj">The together graph H.</param>
    /// <param name="timeLimit">Solver time limit per solve.</param>
    public Splitter(int[] part, double[] c, bool[][] adj, double timeLimit = 60)
    { _part = part; _c = c; _adj = adj; _timeLimit = timeLimit; }

    /// <summary>Solves the whole watch by splitting.</summary>
    public Node SolveAll() => Solve(Enumerable.Range(0, _part.Length).ToList());

    private List<List<int>> Components(List<int> S, bool complement)
    {
        var seen = new HashSet<int>();
        var result = new List<List<int>>();
        foreach (int start in S)
        {
            if (!seen.Add(start)) continue;
            var comp = new List<int> { start };
            var stack = new Stack<int>(); stack.Push(start);
            while (stack.Count > 0)
            {
                int u = stack.Pop();
                foreach (int w in S)
                {
                    if (w == u || seen.Contains(w)) continue;
                    bool edge = complement ? !_adj[u][w] : _adj[u][w];
                    if (!edge) continue;
                    seen.Add(w); comp.Add(w); stack.Push(w);
                }
            }
            result.Add(comp);
        }
        return result;
    }

    private Node Solve(List<int> S)
    {
        var parts = S.Select(v => _part[v]).Distinct().ToList();
        if (parts.Count <= 1) return new Node(1, true, []);

        var comps = Components(S, false);
        if (comps.Count > 1)
        {
            // Balance: each component holds the same share of every part.
            double[] cs(List<int> K) => parts.Select(p => K.Where(v => _part[v] == p).Sum(v => _c[v])).ToArray();
            var total = cs(S);
            bool balanced = true;
            var alphas = new List<double>();
            foreach (var K in comps)
            {
                var ck = cs(K);
                double a = ck[0] / total[0];
                for (int i = 1; i < parts.Count; i++)
                    if (Math.Abs(ck[i] / total[i] - a) > 1e-9) balanced = false;
                alphas.Add(a);
            }
            if (!balanced) { Stats.UnbalancedUnions++; return Prime(S); }
            Stats.Unions++;
            double value = 0; bool exact = true; var why = new List<(int[], double)>();
            for (int i = 0; i < comps.Count; i++)
            {
                var r = Solve(comps[i]);
                value += alphas[i] * r.Value; exact &= r.Exact;
                foreach (var (sl, x) in r.Why) why.Add((sl, x * alphas[i]));
            }
            return new Node(value, exact, why);
        }

        var cc = Components(S, true);
        if (cc.Count > 1)
        {
            Stats.Joins++;
            Node? best = null; bool exact = true;
            foreach (var K in cc)
            {
                var r = Solve(K);
                exact &= r.Exact;
                if (best is null || r.Value < best.Value) best = r;
            }
            return new Node(best!.Value, exact, best.Why);
        }
        return Prime(S);
    }

    private Node Prime(List<int> S)
    {
        var parts = S.Select(v => _part[v]).Distinct().OrderBy(p => S.Count(v => _part[v] == p)).ToList();
        var local = S.ToArray();
        var members = parts.Select(p => Enumerable.Range(0, local.Length).Where(i => _part[local[i]] == p).ToArray()).ToList();
        var slates = new List<int[]>();
        var pick = new int[parts.Count];
        bool capped = false;
        bool Rec(int d)
        {
            if (d == parts.Count)
            {
                if (slates.Count >= SlateCap) { capped = true; return false; }
                slates.Add((int[])pick.Clone());
                return true;
            }
            foreach (int i in members[d])
            {
                bool ok = true;
                for (int e = 0; e < d && ok; e++) ok = _adj[local[pick[e]]][local[i]];
                if (!ok) continue;
                pick[d] = i;
                if (!Rec(d + 1)) return false;
            }
            return true;
        }
        Rec(0);
        if (capped)
        {
            Stats.SlateCapHit = true;
            Stats.Primes.Add((S.Count, parts.Count, -1));
            return new Node(1, false, []);
        }
        Stats.Primes.Add((S.Count, parts.Count, slates.Count));
        var c = new double[local.Length];
        foreach (var p in parts)
        {
            double tot = S.Where(v => _part[v] == p).Sum(v => _c[v]);
            foreach (int i in Enumerable.Range(0, local.Length).Where(i => _part[local[i]] == p)) c[i] = _c[local[i]] / tot;
        }
        var res = Mip.Solve(c, slates, _timeLimit);
        Stats.SolveSeconds += res.Seconds;
        Stats.Statuses.Add(res.Status);
        if (res.TimeLimit) Stats.TimeLimitHit = true;
        var why = new List<(int[], double)>();
        for (int s = 0; s < slates.Count && res.X.Length == slates.Count; s++)
            if (res.X[s] > 1e-9) why.Add((slates[s].Select(i => local[i]).ToArray(), res.X[s]));
        return new Node(res.Value, res.Optimal, why);
    }
}
