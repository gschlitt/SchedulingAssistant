using TermPoint.Models;
using TermPoint.Services.Access;
using TermPoint.Services.Access.Guidance;

namespace RegistrationSafetySpike;

/// <summary>
/// One watch prepared for the exact tests: its usable sections V in part order, the part of each, the even shares and
/// the index. Shared by the whole-watch run and the seats mode.
/// </summary>
internal sealed class WatchPrep
{
    /// <summary>The grouped watch.</summary>
    public WatchSearch Ws { get; }

    /// <summary>The usable sections V (each in at least one full slate), in part order.</summary>
    public List<Section> Sections { get; } = [];

    /// <summary>The part number of each section of <see cref="Sections"/>.</summary>
    public List<int> Part { get; } = [];

    /// <summary>Section id to index in <see cref="Sections"/>.</summary>
    public Dictionary<string, int> Index { get; } = new(StringComparer.Ordinal);

    /// <summary>How many usable sections each part holds.</summary>
    public int[] PartSize { get; }

    /// <summary>Each section's even share of a cohort of 1 (1 / its part's size).</summary>
    public double[] C0 { get; }

    /// <summary>How many distinct courses the watch covers.</summary>
    public int CourseCount { get; }

    /// <summary>Builds V, the parts, the shares and the index for a watch.</summary>
    /// <param name="inputs">The timetable.</param>
    /// <param name="watch">The watch.</param>
    public WatchPrep(AccessInputs inputs, AccessWatch watch)
    {
        Ws = WatchSearch.Of(inputs, watch);
        int partNo = 0;
        foreach (var g in Ws.Groups)
        {
            int before = Sections.Count;
            foreach (var s in g.Candidates)
                if (!Index.ContainsKey(s.Id) && Ws.Search.ExistsWith(s)) { Index[s.Id] = Sections.Count; Sections.Add(s); Part.Add(partNo); }
            if (Sections.Count > before) partNo++;
        }
        PartSize = new int[partNo];
        foreach (int p in Part) PartSize[p]++;
        C0 = Part.Select(p => 1.0 / PartSize[p]).ToArray();
        CourseCount = Ws.Groups.Select(g => g.CourseId).Distinct().Count();
    }

    /// <summary>The number of usable sections.</summary>
    public int N => Sections.Count;

    /// <summary>The number of parts.</summary>
    public int Parts => PartSize.Length;

    /// <summary>Lists every full slate, up to a cap.</summary>
    /// <param name="cap">The most slates to list; reaching it means "too many".</param>
    /// <param name="tooMany"><c>true</c> when the cap was reached (the list is then incomplete).</param>
    /// <returns>The slates as sections.</returns>
    public IReadOnlyList<IReadOnlyList<Section>> ListSlates(int cap, out bool tooMany)
    {
        var list = Ws.Search.List(cap);
        tooMany = list.Count >= cap;
        return list;
    }

    /// <summary>Converts listed slates to indexes into <see cref="Sections"/>.</summary>
    /// <param name="slates">The slates as sections.</param>
    /// <returns>Each slate as local section indexes.</returns>
    public int[][] Indexed(IReadOnlyList<IReadOnlyList<Section>> slates) =>
        slates.Select(sl => sl.Select(s => Index[s.Id]).ToArray()).ToArray();

    /// <summary>
    /// A cohort size for the even-share simulation: a multiple of the parts' LCM so every share is whole (N = LCM when
    /// that is over 2000), at least about 100.
    /// </summary>
    /// <returns>The simulation cohort size.</returns>
    public int SimCohort()
    {
        long l = 1;
        foreach (int ps in PartSize) l = l / Gcd(l, ps) * ps;
        return (int)(l > 2000 ? l : l * ((100 + l - 1) / l));
    }

    private static long Gcd(long a, long b) { while (b != 0) (a, b) = (b, a % b); return a; }
}
