namespace TermPoint.Services.Access.Guidance;

/// <summary>
/// TermPoint's own random numbers for the typical signup. The signup must give the same students the same draws
/// before and after a move, on every machine, every .NET version and every run of the program, so it never uses
/// <see cref="Random"/> (its sequences are not promised to stay the same between .NET versions) or
/// <see cref="string.GetHashCode()"/> (randomised for every process). Everything here is plain integer arithmetic.
/// A test pins literal values, so an edit that changes the numbers fails loudly.
/// </summary>
internal static class StableRandom
{
    private const ulong FnvOffset = 14695981039346656037UL;
    private const ulong FnvPrime = 1099511628211UL;
    private const ulong Golden = 0x9E3779B97F4A7C15UL;

    /// <summary>
    /// Turns a text (a student's name in the signup) into a number that never changes: FNV-1a, 64 bits, over the
    /// text's UTF-16 code units.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns>The hash.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="text"/> is null.</exception>
    public static ulong Key(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        ulong hash = FnvOffset;
        foreach (char c in text)
        {
            hash = unchecked((hash ^ (byte)(c & 0xFF)) * FnvPrime);
            hash = unchecked((hash ^ (byte)(c >> 8)) * FnvPrime);
        }
        return hash;
    }

    /// <summary>
    /// Combines two numbers into one well-spread number (a SplitMix64 finaliser of their combination), so the draws
    /// for different students, runs and purposes look unrelated. Not symmetric: <c>Mix(a, b)</c> differs from <c>Mix(b, a)</c>.
    /// </summary>
    /// <param name="a">The first number (for example a student's key).</param>
    /// <param name="b">The second number (for example the run, or a purpose constant).</param>
    /// <returns>The mixed number.</returns>
    public static ulong Mix(ulong a, ulong b)
    {
        unchecked
        {
            ulong z = a + Golden * (b + 1);
            z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
            z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
            return z ^ (z >> 31);
        }
    }

    /// <summary>A number in [0, 1) from the top 53 bits (a double holds exactly 53), so it is never 1.</summary>
    /// <param name="x">A mixed number.</param>
    /// <returns>The fraction.</returns>
    public static double Unit(ulong x) => (x >> 11) * (1.0 / (1UL << 53));
}
