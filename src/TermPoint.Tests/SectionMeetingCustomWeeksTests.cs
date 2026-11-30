using TermPoint.Models;
using TermPoint.ViewModels.Management;
using Xunit;

namespace TermPoint.Tests;

/// <summary>
/// Pins the meeting editors' Custom frequency behaviour: when the message under the weeks box
/// appears and clears, what is stored, how a stored list is shown when the editor opens, and that
/// Apply refuses blank or wrong weeks instead of saving the meeting as weekly. The wording itself is
/// pinned in <see cref="ScheduleTextTests"/>; the editors share <c>ScheduleText.ParseWeekList</c>.
/// </summary>
public class SectionMeetingCustomWeeksTests
{
    /// <summary>Creates an empty meeting row (no legal start times, rooms or meeting types) for editing tests.</summary>
    /// <param name="existing">A stored meeting to load, or null for a new row.</param>
    private static SectionMeetingViewModel NewMeeting(SectionDaySchedule? existing = null) => new(
        legalStartTimes: new List<LegalStartTime>(),
        includeSaturday: false,
        includeSunday: false,
        meetingTypes: new List<SchedulingEnvironmentValue>(),
        rooms: new List<Room>(),
        roomTypeOptions: new List<RoomTypeOption> { new(null, "(none)") },
        existing: existing);

    /// <summary>Selects Custom and types <paramref name="weeks"/> into the Weeks field.</summary>
    private static SectionMeetingViewModel CustomWith(string weeks)
    {
        var vm = NewMeeting();
        vm.SelectedFrequencyOption = "Custom";
        vm.CustomWeeksText = weeks;
        return vm;
    }

    /// <summary>The stored frequency as the editor would save it (via the Room Browser spec, which needs only a block length).</summary>
    private static string? StoredFrequency(SectionMeetingViewModel vm)
    {
        vm.SelectedBlockLength = 1.5;
        return vm.ToMeetingSpec(0)!.Frequency;
    }

    /// <summary>Choosing Custom shows no message straight away; leaving the box blank shows the prompt.</summary>
    [Fact]
    public void Custom_Blank_PromptsOnlyWhenTheBoxIsLeft()
    {
        var vm = NewMeeting();
        vm.SelectedFrequencyOption = "Custom";
        Assert.Null(vm.CustomWeeksError);

        vm.CommitCustomWeeksCommand.Execute(null);

        Assert.Equal("Enter the weeks, e.g. 1-5", vm.CustomWeeksError);
        Assert.Null(StoredFrequency(vm));
    }

    /// <summary>A wrong entry is not reported while typing, only when the box is left.</summary>
    [Fact]
    public void Custom_WrongText_IsReportedWhenTheBoxIsLeft()
    {
        var vm = CustomWith("9-5");
        Assert.Null(vm.CustomWeeksError);

        vm.CommitCustomWeeksCommand.Execute(null);

        Assert.Equal("\"9-5\" runs backwards. Did you mean 5-9?", vm.CustomWeeksError);
        Assert.Null(StoredFrequency(vm));
    }

    /// <summary>
    /// Once showing, the message clears the moment the text becomes valid, but stays put (unchanged)
    /// while the text is still wrong, so the line under the box does not come and go with each key.
    /// </summary>
    [Fact]
    public void Custom_Message_ClearsWhenFixed_AndDoesNotChangeWhileTyping()
    {
        var vm = CustomWith("x");
        vm.CommitCustomWeeksCommand.Execute(null);
        var shown = vm.CustomWeeksError;
        Assert.NotNull(shown);

        vm.CustomWeeksText = "1-";
        Assert.Equal(shown, vm.CustomWeeksError);

        vm.CustomWeeksText = "1-5";
        Assert.Null(vm.CustomWeeksError);
    }

    /// <summary>A valid entry is stored spelled out.</summary>
    [Theory]
    [InlineData("6, 1,7", "1,6,7")]
    [InlineData("1-5", "1,2,3,4,5")]
    [InlineData("1-3, 6, 16+", "1,2,3,6,16,17,18")]
    public void Custom_Valid_IsStoredSpelledOut(string typed, string stored)
    {
        var vm = CustomWith(typed);
        vm.CommitCustomWeeksCommand.Execute(null);

        Assert.Null(vm.CustomWeeksError);
        Assert.Equal(stored, StoredFrequency(vm));
    }

    /// <summary>A stored list opens in the editor shown with ranges, and saves back unchanged.</summary>
    [Fact]
    public void StoredList_OpensWithRanges_AndSavesUnchanged()
    {
        var vm = NewMeeting(new SectionDaySchedule
        {
            Day = 1, StartMinutes = 600, DurationMinutes = 90, Frequency = "1,2,3,4,5,16,17,18",
        });

        Assert.Equal("Custom", vm.SelectedFrequencyOption);
        Assert.Equal("1-5, 16+", vm.CustomWeeksText);
        Assert.Equal("1,2,3,4,5,16,17,18", vm.ToSchedule()!.Frequency);
    }

    /// <summary>Leaving Custom clears the message.</summary>
    [Fact]
    public void LeavingCustom_ClearsTheMessage()
    {
        var vm = CustomWith("x");
        vm.CommitCustomWeeksCommand.Execute(null);
        Assert.NotNull(vm.CustomWeeksError);

        vm.SelectedFrequencyOption = "Odd weeks";

        Assert.Null(vm.CustomWeeksError);
    }

    /// <summary>Choosing Custom over wrong text already in the box says so at once.</summary>
    [Fact]
    public void ChoosingCustom_OverWrongText_ShowsTheMessage()
    {
        var vm = NewMeeting();
        vm.CustomWeeksText = "x";

        vm.SelectedFrequencyOption = "Custom";

        Assert.NotNull(vm.CustomWeeksError);
    }

    /// <summary>No validation message appears for text typed while Custom is not selected.</summary>
    [Fact]
    public void NotCustom_NeverShowsAnError()
    {
        var vm = NewMeeting();
        vm.CustomWeeksText = "x";
        vm.CommitCustomWeeksCommand.Execute(null);

        Assert.Null(vm.CustomWeeksError);
        Assert.Null(vm.CheckCustomWeeks());
    }

    /// <summary>
    /// The weekly-save bug: Apply's row check refuses a meeting whose Custom weeks are blank or wrong
    /// (it used to be saved as weekly), shows the message under that row's box, and returns it for the banner.
    /// </summary>
    [Theory]
    [InlineData("")]
    [InlineData("1,,x")]
    public void SaveCheck_RefusesBlankOrWrongCustomWeeks(string typed)
    {
        var good = CustomWith("1-5");
        var bad = CustomWith(typed);

        var problem = MeetingTimeValidator.Validate([good, bad], "meeting", "meetings");

        Assert.NotNull(problem);
        Assert.Equal(problem, bad.CustomWeeksError);
        Assert.Null(good.CustomWeeksError);
    }

    /// <summary>Valid Custom weeks pass Apply's row check.</summary>
    [Fact]
    public void SaveCheck_PassesValidCustomWeeks()
    {
        Assert.Null(MeetingTimeValidator.Validate([CustomWith("1-5"), NewMeeting()], "meeting", "meetings"));
    }
}
