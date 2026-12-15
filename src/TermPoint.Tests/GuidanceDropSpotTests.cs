using TermPoint.Models;
using TermPoint.Services.Access.Guidance;
using TermPoint.ViewModels.GridView;
using Xunit;
using static TermPoint.Tests.AccessTestKit;

namespace TermPoint.Tests;

/// <summary>
/// The drop's spot. After a drop the route view model looks up the spot it judged by the pressed meeting's (day, start)
/// in the schedule the drag saves (<c>GuidanceRouteViewModel.Dropped</c> and <c>SwapFor</c>), through
/// <see cref="Placements.At"/>. That spot must have exactly the schedule the drop saves, or the map's promise (green, a
/// swap's partner) would be about another timetable than the one saved; and a drop that snapped to a legal start must be
/// one of the spots the map drew. Checked for every position the drag's preview can produce, snapped and free (Shift),
/// alone and with its group, on a section with a group of meetings sharing a start, a meeting of its own and a
/// fortnightly meeting.
/// </summary>
public sealed class GuidanceDropSpotTests
{
    /// <summary>The academic year's legal starts: every half hour from 8:00, for 1, 1.5 and 2 hours.</summary>
    private static readonly List<LegalStartTime> Legal =
        new double[] { 1, 1.5, 2 }
            .Select(len => new LegalStartTime { BlockLength = len, StartTimes = Enumerable.Range(0, 19).Select(i => 480 + i * 30).ToList() })
            .ToList();

    /// <summary>Mon and Wed 9:00-10:30 (a group), Fri 13:00-14:00 fortnightly (alone), Tue 14:00-16:00 (alone).</summary>
    private static Section Section() => Sec("X 100", "A", Lecture,
    [
        .. At([0, 2], 9, 10.5),
        .. At(4, 13, 14, "odd"),
        .. At(1, 14, 16),
    ]);

    /// <summary>Every drop the preview saves maps to a spot with the same schedule; a snapped one is a spot of the map.</summary>
    [Fact]
    public void EveryDrop_MapsToTheSpotItSaves()
    {
        var section = Section();
        var grid = PlacementGrid.Weekdays(Legal);
        int drops = 0, groupDrops = 0;
        for (int index = 0; index < section.Schedule.Count; index++)
            foreach (bool alone in new[] { true, false })
            {
                var map = Placements.Of(section, index, alone, grid)
                    .Select(s => (s.Day, s.StartMinutes)).ToHashSet();
                var drag = new MeetingDragSession(section.Id, index, section.Schedule, Legal);
                foreach (bool free in new[] { false, true })
                    for (int day = 1; day <= 5; day++)
                        for (int raw = 450; raw <= 1110; raw += 5)
                        {
                            var preview = drag.Preview(day, raw, free, alone, 480, 1080);
                            if (!preview.CanDrop || preview.Result.Schedule is not { } saved) continue;
                            var key = (saved[index].Day, saved[index].StartMinutes);

                            var spot = Placements.At(section, index, alone, key.Day, key.StartMinutes);

                            string where = $"meeting {index}, alone {alone}, free {free}, pointer {day}/{raw}";
                            Assert.True(spot is not null, $"{where}: the drop saves but has no spot");
                            Assert.Equal(Describe(saved), Describe(spot!.Schedule));
                            Assert.Equal(key, (spot.Day, spot.StartMinutes));
                            if (!free) Assert.True(map.Contains(key), $"{where}: a snapped drop to {key} is not a spot of the map");
                            drops++;
                            if (!alone && index <= 1) groupDrops++;
                        }
            }
        Assert.True(drops > 100 && groupDrops > 0, $"too little reached: {drops} drops, {groupDrops} group drops");
    }

    /// <summary>A schedule as text, every field a drop can change or must keep.</summary>
    private static string Describe(IEnumerable<SectionDaySchedule> schedule) =>
        string.Join("; ", schedule.Select(m => $"{m.Day}/{m.StartMinutes}+{m.DurationMinutes} {m.Frequency}"));
}
