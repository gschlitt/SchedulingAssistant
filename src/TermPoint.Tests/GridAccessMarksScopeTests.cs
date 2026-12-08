using TermPoint.Models;
using TermPoint.Services.Access;
using TermPoint.ViewModels.Access;
using Xunit;
using static TermPoint.Tests.AccessTestKit;

namespace TermPoint.Tests;

/// <summary>
/// A watch's extra marks (its conflict switch on) are drawn whether or not a watch is on the grid (Greg, 2026-12-01:
/// the switch per watch replaced "a watch on the grid hides the others' extra marks").
/// </summary>
public sealed class GridAccessMarksScopeTests
{
    /// <summary>Two watches over the same two sections, which fit together except for one harmless-looking overlap.</summary>
    private static AccessSnapshot TwoWatches()
    {
        // A 1 and B 1 overlap, but A 2 and B 2 are free: students can avoid it, so it is only a Harmless mark
        var sections = new List<Section>
        {
            Sec("A", "1", Lecture, At(0, 9, 10)), Sec("A", "2", Lecture, At(1, 9, 10)),
            Sec("B", "1", Lecture, At(0, 9, 10)), Sec("B", "2", Lecture, At(2, 9, 10)),
        };
        var inputs = Simple(sections);
        var watches = new[] { "t1", "t2" }.Select(id =>
        {
            var tag = new SchedulingEnvironmentValue { Id = id, Name = id, IsAccessWatch = true };
            var watch = AccessWatch.FromTag(tag);
            return new WatchAccess(tag, watch, ConflictMarks.For(inputs, sections, false, true), () => throw new NotSupportedException());
        }).ToList();
        return new AccessSnapshot(new Dictionary<string, SemesterAccess> { ["s"] = new("s", inputs, watches) });
    }

    private static HashSet<string> Seen(GridAccessMarks marks) => marks.Conflicts.Select(c => c.WatchId).ToHashSet();

    [Fact]
    public void NoWatchOpen_EveryWatchMarksItsExtraConflicts()
    {
        var marks = GridAccessMarks.Build(TwoWatches(), new HashSet<string>());
        Assert.Equal(new HashSet<string> { "t1", "t2" }, Seen(marks));
    }

    [Fact]
    public void AWatchOnTheGrid_DoesNotHideTheOthersExtraConflicts()
    {
        var marks = GridAccessMarks.Build(TwoWatches(), new HashSet<string>(), openWatchId: "t2");
        Assert.Equal(new HashSet<string> { "t1", "t2" }, Seen(marks));
    }

    /// <summary>
    /// A writer with a watch open sees the permit hint once on that watch's marks, after the conflict sentences and
    /// before the hidden-partner lines (nothing is on the grid here, so every partner gets one). Both watches mark the
    /// same lines, so it shows once even though two watches speak.
    /// </summary>
    [Fact]
    public void Writer_WithAWatchOpen_SeesThePermitHintOnceAtTheEnd()
    {
        var marks = GridAccessMarks.Build(TwoWatches(), new HashSet<string>(), openWatchId: "t2", canPermit: true);
        Assert.NotEmpty(marks.HoverLines);
        foreach (var lines in marks.HoverLines.Values)
        {
            Assert.Single(lines, l => l == AccessText.PermitHintTip);
            int hint = lines.ToList().IndexOf(AccessText.PermitHintTip);
            Assert.Contains("conflicts with", lines[hint - 1]);
            Assert.All(lines.Skip(hint + 1), l => Assert.EndsWith("hidden by the filters.", l));
        }
    }

    /// <summary>A reader, or no watch open, gets no permit hint: the grid menu would not offer "Overlaps with..." then.</summary>
    [Theory]
    [InlineData("t2", false)]
    [InlineData(null, true)]
    public void Reader_OrNoWatchOpen_GetsNoPermitHint(string? openWatchId, bool canPermit)
    {
        var marks = GridAccessMarks.Build(TwoWatches(), new HashSet<string>(), openWatchId: openWatchId, canPermit: canPermit);
        Assert.DoesNotContain(marks.HoverLines.Values.SelectMany(l => l), l => l == AccessText.PermitHintTip);
    }
}
