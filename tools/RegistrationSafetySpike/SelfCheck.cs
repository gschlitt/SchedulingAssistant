namespace RegistrationSafetySpike;

/// <summary>Runs the MIP core and the split path on the hand examples of registration-safety.md.</summary>
public static class SelfCheck
{
    private sealed record Example(string Name, string[][] Parts, string[] Slates, Func<double, bool> Expect, string Expected);

    /// <summary>Runs every example, printing pass/fail.</summary>
    /// <param name="say">Output sink.</param>
    /// <returns><c>true</c> when everything passed.</returns>
    public static bool Run(Action<string> say)
    {
        string[] L(string p, int a, int b) => Enumerable.Range(a, b - a + 1).Select(i => p + i).ToArray();
        var ex = new List<Example>();
        var s1 = new List<string>();
        for (int i = 1; i <= 3; i++) for (int j = 1; j <= 3; j++) s1.Add($"L{i} T{j}");
        s1.Add("L4 T4");
        ex.Add(new("1 Greg drawing 1", [L("L", 1, 4), L("T", 1, 4)], s1.ToArray(), m => Math.Abs(m - 1) < 1e-6, "m*=1 (safe)"));
        var s2 = s1.Concat(["L1 T4", "L2 T4"]).ToArray();
        ex.Add(new("2 Greg drawing 2", [L("L", 1, 4), L("T", 1, 4)], s2, m => m <= 0.75 + 1e-6, "m*<=0.75"));
        var s3 = new List<string>();
        for (int i = 1; i <= 3; i++) s3.Add($"101 L{i}");
        for (int i = 1; i <= 6; i++) s3.Add($"102 L{i}");
        ex.Add(new("3 two lectures, six labs", [["101", "102"], L("L", 1, 6)], s3.ToArray(), m => Math.Abs(m - 0.5) < 1e-6, "m*=0.5"));
        ex.Add(new("4 result 4 (3x3 parts)", [["a", "e", "d"], ["b1", "b2", "bp"], ["c1", "c2", "cp"]],
            ["a b1 cp", "a b2 cp", "e b1 c1", "e b1 c2", "e b2 c1", "e b2 c2", "d bp c1", "d bp c2"],
            m => Math.Abs(m - 1) < 1e-6, "m*=1 (safe)"));
        ex.Add(new("5 result 5 (4x4x4)", [L("L", 1, 4), L("B", 1, 4), L("T", 1, 4)],
            ["L1 B1 T1", "L1 B2 T3", "L2 B1 T2", "L2 B2 T4", "L3 B3 T1", "L3 B4 T3", "L4 B3 T2", "L4 B4 T4"],
            m => m <= 0.5 + 1e-6, "m*<=0.5"));
        ex.Add(new("6 result 6", [["L1", "L2"], ["B1", "B2"], ["T1", "T2"]],
            ["L1 B1 T1", "L1 B2 T2", "L2 B1 T2", "L1 B1 T2"], m => m < 1 - 1e-6, "m*<1 (unsafe)"));

        bool all = true;
        foreach (var e in ex)
        {
            var names = e.Parts.SelectMany(p => p).ToList();
            var part = e.Parts.SelectMany((p, i) => p.Select(_ => i)).ToArray();
            var c = part.Select(p => 1.0 / e.Parts[p].Length).ToArray();
            var slates = e.Slates.Select(s => s.Split(' ').Select(n => names.IndexOf(n)).ToArray()).ToList();
            if (slates.Any(s => s.Contains(-1))) throw new InvalidOperationException("bad example " + e.Name);
            var whole = Mip.Solve(c, slates);
            bool wholeOk = e.Expect(whole.Value) && whole.Optimal;

            var adj = new bool[names.Count][];
            for (int i = 0; i < adj.Length; i++) adj[i] = new bool[names.Count];
            foreach (var s in slates) foreach (int a in s) foreach (int b in s) if (a != b) adj[a][b] = true;
            var split = new Splitter(part, c, adj);
            var node = split.SolveAll();
            bool splitOk = Math.Abs(node.Value - whole.Value) < 1e-6 && node.Exact;
            var cliques = CountCliques(part, adj, e.Parts.Length);
            say($"  [{(wholeOk ? "PASS" : "FAIL")}] {e.Name}: whole m*={whole.Value:F4} ({whole.Status}), expected {e.Expected}");
            say($"  [{(splitOk ? "PASS" : "FAIL")}] {e.Name}: split m*={node.Value:F4}; prime pieces {split.Stats.Primes.Count}, unions {split.Stats.Unions} (unbalanced {split.Stats.UnbalancedUnions}), joins {split.Stats.Joins}; transversal cliques of H {cliques} vs {slates.Count} listed slates");
            all &= wholeOk && splitOk;
        }
        say(all ? "Self-check: ALL PASS" : "Self-check: FAILURES");
        return all;
    }

    private static int CountCliques(int[] part, bool[][] adj, int parts)
    {
        int count = 0;
        var pick = new List<int>();
        void Rec(int p)
        {
            if (p == parts) { count++; return; }
            for (int v = 0; v < part.Length; v++)
            {
                if (part[v] != p || pick.Any(u => !adj[u][v])) continue;
                pick.Add(v); Rec(p + 1); pick.RemoveAt(pick.Count - 1);
            }
        }
        Rec(0);
        return count;
    }
}
