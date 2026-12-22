using TermPoint.Models;
using TermPoint.Services.Access;
using Xunit;
using static TermPoint.Tests.AccessTestKit;

namespace TermPoint.Tests;

/// <summary>
/// <see cref="SlateBits"/> (the typical signup's search) must answer exactly as the slate search's own walk: on random
/// timetables, with both campus rules and with a freed section, for random fixed sections and random closed ones.
/// </summary>
public sealed class SlateBitsTests
{
    /// <summary>
    /// For every question asked, a slate exists by the bit sets exactly when the walk finds one, and the slate it gives
    /// holds the fixed sections, avoids the closed ones and is a full slate.
    /// </summary>
    [Fact]
    public void TryFind_AgreesWithTheWalk()
    {
        int asked = 0, found = 0;
        for (int seed = 1; seed <= 80; seed++)
        {
            var inputs = GuidanceRandom.Timetable(seed);
            foreach (bool oneCampus in new[] { true, false })
            {
                var groups = AnalyzeAll(inputs, multiCampus: !oneCampus).Groups;
                if (groups.Count == 0) continue;
                var plain = new SlateSearch(groups, oneCampus);
                var timed = groups.SelectMany(g => g.Candidates).Where(s => s.Schedule.Count > 0).ToList();
                foreach (var search in new[] { plain, timed.Count > 0 ? plain.WithFreed([timed[seed % timed.Count]]) : plain })
                {
                    var bits = search.Bits;
                    var scratch = bits.NewScratch();
                    var rng = new Random(seed * 7 + (oneCampus ? 1 : 0));
                    int n = search.CandidateCount;
                    for (int trial = 0; trial < 40; trial++)
                    {
                        var closed = Enumerable.Range(0, n).Where(_ => rng.Next(5) == 0).ToHashSet();
                        var open = bits.AllOpen(n);
                        foreach (int c in closed) open[c >> 6] &= ~(1UL << (c & 63));
                        var fixedOfGroup = new int[search.GroupCount];
                        for (int g = 0; g < fixedOfGroup.Length; g++)
                        {
                            var members = search.MembersOf(g);
                            fixedOfGroup[g] = rng.Next(3) == 0 ? members[rng.Next(members.Length)] : -1;
                        }

                        var fixedSections = fixedOfGroup.Where(i => i >= 0).Select(search.SectionAt).ToList();
                        var avoid = closed.Select(i => search.SectionAt(i).Id).ToHashSet(StringComparer.Ordinal);
                        bool walk = search.SlateWithAll(fixedSections, avoid) is not null;

                        var slate = Enumerable.Repeat(-7, search.GroupCount).ToArray();
                        bool fast = bits.TryFind(open, fixedOfGroup, slate, scratch);
                        Assert.Equal(walk, fast);
                        asked++;
                        if (!fast)
                        {
                            Assert.All(slate, i => Assert.Equal(-7, i));   // untouched when none is found
                            continue;
                        }
                        found++;
                        for (int g = 0; g < slate.Length; g++)
                        {
                            Assert.Equal(g, search.GroupOfIndex(slate[g]));
                            if (fixedOfGroup[g] >= 0) Assert.Equal(fixedOfGroup[g], slate[g]);
                            Assert.DoesNotContain(slate[g], closed);
                        }
                        Assert.True(search.IsFullSlate(slate.Select(i => search.SectionAt(i).Id).ToList()));
                    }
                }
            }
        }
        Assert.True(found > 100 && asked - found > 100, $"asked {asked}, found {found}");
    }
}
