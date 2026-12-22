namespace TermPoint.Services.Access;

/// <summary>
/// A second way to ask one question of a <see cref="SlateSearch"/>: is there a full slate that holds some fixed
/// sections and uses only open ones? Built for the typical signup, which asks it millions of times (about seven times a
/// student, 500 runs): a profile on UVic found the searches were nearly all of the signup's time, and most of them
/// found no slate, after walking far into a tree that was already dead.
///
/// <para><b>How it is faster.</b> Each candidate keeps a bit set of the candidates (of other groups) it may share a
/// slate with, exactly as <see cref="SlateSearch"/> judges it (time, the campus rule, freed sections). The search keeps
/// the set of candidates still allowed beside everything picked so far, so every unfilled group's choices are known at
/// each step: a group with none left ends the branch at once (forward checking), and the group with the fewest
/// choices is filled next. The answer (is there a slate or not) is the same as the walk's; which slate is found may
/// differ, which the signup never depends on.</para>
///
/// <para>Built once per search (<see cref="SlateSearch.Bits"/>) and immutable, so it may be shared between threads;
/// the working space belongs to the caller (<see cref="NewScratch"/>).</para>
/// </summary>
internal sealed class SlateBits
{
    private readonly int _words;
    private readonly int _groupCount;
    private readonly int[] _groupOf;
    private readonly ulong[][] _compat;     // [candidate] -> candidates of other groups it may share a slate with
    private readonly ulong[][] _groupMask;  // [group] -> its candidates

    /// <summary>
    /// Builds the bit sets.
    /// </summary>
    /// <param name="candidateCount">How many candidates the search has.</param>
    /// <param name="groupOf">Each candidate's group.</param>
    /// <param name="groupCount">How many groups.</param>
    /// <param name="compatible">Whether two candidates of different groups may share a slate, as the search judges it.</param>
    /// <exception cref="ArgumentNullException"><paramref name="groupOf"/> or <paramref name="compatible"/> is null.</exception>
    internal SlateBits(int candidateCount, int[] groupOf, int groupCount, Func<int, int, bool> compatible)
    {
        ArgumentNullException.ThrowIfNull(groupOf);
        ArgumentNullException.ThrowIfNull(compatible);
        _words = Math.Max(1, (candidateCount + 63) / 64);
        _groupCount = groupCount;
        _groupOf = groupOf;
        _groupMask = new ulong[groupCount][];
        for (int g = 0; g < groupCount; g++) _groupMask[g] = new ulong[_words];
        _compat = new ulong[candidateCount][];
        for (int i = 0; i < candidateCount; i++)
        {
            _compat[i] = new ulong[_words];
            _groupMask[groupOf[i]][i >> 6] |= 1UL << (i & 63);
        }
        for (int i = 0; i < candidateCount; i++)
            for (int j = i + 1; j < candidateCount; j++)
                if (groupOf[i] != groupOf[j] && compatible(i, j))
                {
                    _compat[i][j >> 6] |= 1UL << (j & 63);
                    _compat[j][i >> 6] |= 1UL << (i & 63);
                }
    }

    /// <summary>How many 64-bit words a set of candidates takes.</summary>
    internal int Words => _words;

    /// <summary>Working space for <see cref="TryFind"/>, so a search allocates nothing. One scratch serves one thread at a time.</summary>
    internal sealed class Scratch
    {
        /// <summary>One allowed set per depth.</summary>
        internal readonly ulong[][] Allowed;

        /// <summary>Which groups are filled.</summary>
        internal readonly bool[] Filled;

        /// <summary>The slate being built.</summary>
        internal readonly int[] Slate;

        /// <summary>Makes the working space for a search of the given size.</summary>
        /// <param name="groupCount">How many groups.</param>
        /// <param name="words">How many words a set takes.</param>
        internal Scratch(int groupCount, int words)
        {
            Allowed = new ulong[groupCount + 1][];
            for (int d = 0; d <= groupCount; d++) Allowed[d] = new ulong[words];
            Filled = new bool[groupCount];
            Slate = new int[groupCount];
        }
    }

    /// <summary>Working space for <see cref="TryFind"/> on this search.</summary>
    /// <returns>The scratch.</returns>
    internal Scratch NewScratch() => new(_groupCount, _words);

    /// <summary>
    /// A set with every candidate in it, for a caller that keeps its own open set.
    /// </summary>
    /// <param name="candidateCount">How many candidates (the bits past them stay clear).</param>
    /// <returns>The set.</returns>
    internal ulong[] AllOpen(int candidateCount)
    {
        var open = new ulong[_words];
        for (int i = 0; i < candidateCount; i++) open[i >> 6] |= 1UL << (i & 63);
        return open;
    }

    /// <summary>
    /// Whether a full slate exists that holds every fixed section and uses only open candidates; when one does, writes it.
    /// </summary>
    /// <param name="open">The candidates that may be used (bit i for candidate i).</param>
    /// <param name="fixedOfGroup">For each group, the candidate it must pick, or -1 for free.</param>
    /// <param name="slateOut">Receives, when a slate is found, the picked candidate of each group; unchanged when none is found.</param>
    /// <param name="scratch">Working space from <see cref="NewScratch"/>.</param>
    /// <returns><c>true</c> when a slate was found.</returns>
    internal bool TryFind(ulong[] open, int[] fixedOfGroup, int[] slateOut, Scratch scratch)
    {
        var allowed = scratch.Allowed[0];
        var slate = scratch.Slate;
        Array.Copy(open, allowed, _words);
        int free = 0;
        for (int g = 0; g < _groupCount; g++)
        {
            int f = fixedOfGroup[g];
            if (f < 0) { free++; continue; }
            if ((open[f >> 6] & (1UL << (f & 63))) == 0) return false;
            slate[g] = f;
        }
        // Every fixed section must be allowed beside every other: intersecting their rows checks the pairs (a row has
        // no bit of its own group, so a fixed section's own bit is checked against the others' rows only).
        for (int g = 0; g < _groupCount; g++)
        {
            int f = fixedOfGroup[g];
            if (f < 0) continue;
            for (int h = 0; h < _groupCount; h++)
            {
                int e = fixedOfGroup[h];
                if (h != g && e >= 0 && (_compat[f][e >> 6] & (1UL << (e & 63))) == 0) return false;
            }
            var row = _compat[f];
            for (int w = 0; w < _words; w++) allowed[w] &= row[w];
        }
        var filled = scratch.Filled;
        for (int g = 0; g < _groupCount; g++) filled[g] = fixedOfGroup[g] >= 0;
        if (free > 0 && !Fill(0, free, filled, slate, scratch.Allowed)) return false;
        Array.Copy(slate, slateOut, _groupCount);
        return true;
    }

    /// <summary>
    /// Fills the remaining groups: picks the unfilled group with the fewest allowed candidates (none left ends the
    /// branch), tries each in candidate order, narrowing the allowed set by its row.
    /// </summary>
    private bool Fill(int depth, int remaining, bool[] filled, int[] slateOut, ulong[][] scratch)
    {
        var allowed = scratch[depth];
        int best = -1, bestCount = int.MaxValue;
        for (int g = 0; g < _groupCount; g++)
        {
            if (filled[g]) continue;
            var mask = _groupMask[g];
            int count = 0;
            for (int w = 0; w < _words; w++) count += System.Numerics.BitOperations.PopCount(allowed[w] & mask[w]);
            if (count == 0) return false;
            if (count < bestCount) { bestCount = count; best = g; }
        }
        filled[best] = true;
        var next = scratch[depth + 1];
        var groupMask = _groupMask[best];
        for (int w = 0; w < _words; w++)
        {
            ulong bits = allowed[w] & groupMask[w];
            while (bits != 0)
            {
                int c = (w << 6) + System.Numerics.BitOperations.TrailingZeroCount(bits);
                bits &= bits - 1;
                slateOut[best] = c;
                if (remaining == 1) { filled[best] = false; return true; }
                var row = _compat[c];
                for (int k = 0; k < _words; k++) next[k] = allowed[k] & row[k];
                if (Fill(depth + 1, remaining - 1, filled, slateOut, scratch)) { filled[best] = false; return true; }
            }
        }
        filled[best] = false;
        return false;
    }
}
