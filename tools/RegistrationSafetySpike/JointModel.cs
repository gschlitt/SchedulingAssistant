using TermPoint.Models;

namespace RegistrationSafetySpike;

/// <summary>One component of one course with students from outside the run watches, who fill its sections flexibly.</summary>
/// <param name="Label">Course code and type id.</param>
/// <param name="Sections">Global indexes of the component's sections.</param>
/// <param name="Demand">Non-watch students to seat (clipped to the total cap).</param>
internal sealed record Comp(string Label, int[] Sections, double Demand);

/// <summary>One run program: its name, cohort and slates as global section indexes.</summary>
/// <param name="Name">Program name.</param>
/// <param name="N">Cohort size.</param>
/// <param name="Slates">Each slate as global section indexes.</param>
internal sealed record Prog(string Name, int N, int[][] Slates);

/// <summary>The joint models shared by the <c>--seats</c> and <c>--orders</c> modes.</summary>
internal static class JointModel
{
    /// <summary>
    /// The non-watch components of the earlier trial: students outside the run watches (course-size outsiders plus the
    /// cohorts of programs not run) per component, clipped to the component's total cap.
    /// </summary>
    /// <param name="setup">The shared setup.</param>
    /// <param name="notRun">Names of the programs that are not run.</param>
    /// <param name="name">Section display name.</param>
    /// <param name="flags">Collects a flag per clipped component.</param>
    /// <returns>The components, the demand placed, the skipped programs' share, the outsiders' share, and how many were clipped.</returns>
    public static (List<Comp> Comps, double DemandTotal, double SkippedTotal, double OutsTotal, int Clipped) EnrolComps(
        SeatSetup setup, List<string> notRun, Func<Section, string> name, List<string> flags)
    {
        var comps = new List<Comp>(); int clipped = 0;
        double demandTotal = 0, skippedTotal = 0, outsTotal = 0;
        foreach (var g in setup.Secs.Where(s => s.CourseId is not null).GroupBy(s => (s.CourseId!, s.SectionTypeId)))
        {
            double skippedN = setup.CourseProgs.TryGetValue(g.Key.Item1, out var ps) ? ps.Where(notRun.Contains).Sum(q => setup.CsvData.ProgramN[q]) : 0;
            double outs = setup.OutsOf.GetValueOrDefault(g.Key.Item1);
            double d = outs + skippedN;
            if (d <= 0) continue;
            double capSum = g.All(s => s.Capacity is not null) ? g.Sum(s => (double)s.Capacity!) : double.PositiveInfinity;
            double dem = Math.Min(d, capSum);
            string label = name(g.First()).Split(' ')[0] + "/" + (g.Key.SectionTypeId ?? "-");
            if (d > capSum + 1e-9) { clipped++; flags.Add($"Joint: component {label} demand {d:F0} clipped to total cap {capSum:F0}"); }
            comps.Add(new Comp(label, g.Select(s => setup.GIndex[s.Id]).ToArray(), dem));
            demandTotal += dem; skippedTotal += skippedN; outsTotal += outs;
        }
        return (comps, demandTotal, skippedTotal, outsTotal, clipped);
    }

    /// <summary>
    /// Builds the joint LP over all programs' slates plus the non-watch students: seat rows per capped section (shared by
    /// the programs' x and the flexible y), a row per component with sum y = its demand, and either the fair-share rows
    /// with a shared t (fair) or per-program cohort caps (total).
    /// </summary>
    /// <param name="rows">The run programs.</param>
    /// <param name="seats">Seats per global section (infinite for no limit).</param>
    /// <param name="sectionCount">Number of global sections.</param>
    /// <param name="comps">The non-watch components.</param>
    /// <param name="fair"><c>true</c> for max t; <c>false</c> for max total seated.</param>
    /// <returns>The builder, each program's first column, the seat row of each limited section, and each component's y columns.</returns>
    public static (LpBuilder B, int[] Offset, Dictionary<int, int> SeatRow, int[][] YCols) BuildJoint(IReadOnlyList<Prog> rows, double[] seats,
        int sectionCount, IReadOnlyList<Comp> comps, bool fair)
    {
        var b = new LpBuilder();
        var offset = new int[rows.Count];
        var users = new List<int>[sectionCount];
        for (int g = 0; g < sectionCount; g++) users[g] = [];
        for (int p = 0; p < rows.Count; p++)
        {
            offset[p] = b.Cols;
            for (int s = 0; s < rows[p].Slates.Length; s++)
            {
                int col = b.AddCol(fair ? 0 : 1, 0, double.PositiveInfinity);
                foreach (int g in rows[p].Slates[s]) users[g].Add(col);
            }
        }
        var yCols = new int[comps.Count][];
        for (int c = 0; c < comps.Count; c++)
        {
            yCols[c] = comps[c].Sections.Select(g => { int col = b.AddCol(0, 0, double.PositiveInfinity); users[g].Add(col); return col; }).ToArray();
            b.AddRow(comps[c].Demand, comps[c].Demand, yCols[c].Select(col => (col, 1.0)));
        }
        var seatRow = new Dictionary<int, int>();
        for (int g = 0; g < sectionCount; g++)
            if (users[g].Count > 0 && !double.IsPositiveInfinity(seats[g]))
                seatRow[g] = b.AddRow(double.NegativeInfinity, seats[g], users[g].Select(c => (c, 1.0)));
        int t = fair ? b.AddCol(1, 0, 1) : -1;
        for (int p = 0; p < rows.Count; p++)
        {
            var cols = Enumerable.Range(offset[p], rows[p].Slates.Length).Select(c => (c, 1.0));
            if (fair) b.AddRow(0, double.PositiveInfinity, cols.Append((t, -(double)rows[p].N)));
            else b.AddRow(double.NegativeInfinity, rows[p].N, cols);
        }
        return (b, offset, seatRow, yCols);
    }
}
