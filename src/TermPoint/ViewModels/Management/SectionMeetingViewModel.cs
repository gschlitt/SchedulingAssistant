using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TermPoint.Models;
using TermPoint.Services;
using System.Collections.ObjectModel;
using System.Globalization;

namespace TermPoint.ViewModels.Management;

/// <summary>Represents a single scheduled meeting within a section — day, time, room, meeting type, and frequency.</summary>
public partial class SectionMeetingViewModel : ViewModelBase
{
    // ── Frequency options ─────────────────────────────────────────────────────

    /// <summary>
    /// The four choices presented in the Frequency dropdown.
    /// "Weekly" maps to a null stored value (no annotation).
    /// "Odd weeks", "Even weeks", and "Custom" map to "odd", "even", and a
    /// comma-separated week list respectively.
    /// </summary>
    public IReadOnlyList<string> FrequencyOptions { get; } =
        ["Weekly", "Odd weeks", "Even weeks", "Custom"];

    [ObservableProperty] private string _selectedFrequencyOption = "Weekly";
    [ObservableProperty] private string _customWeeksText = string.Empty;

    /// <summary>
    /// The message shown under the Custom weeks box, or null when none is showing.
    /// <para>
    /// It is <b>set</b> only when the user leaves the box (<see cref="CommitCustomWeeksCommand"/>), when
    /// Apply checks the rows (<see cref="CheckCustomWeeks"/>), or when Custom is chosen again over
    /// text already typed; while typing it is only <b>cleared</b>, the moment the text becomes valid.
    /// So the prompt does not appear the instant Custom is chosen, and the line under the box does
    /// not come and go with every keystroke (which moved the rows around while typing a range).
    /// </para>
    /// </summary>
    [ObservableProperty] private string? _customWeeksError;

    /// <summary>The hover help on the Custom weeks box: the accepted forms with examples.</summary>
    public string CustomWeeksHelp => ScheduleText.WeekListHelp;

    /// <summary>True when the "Custom" frequency option is selected, causing the Weeks text field to appear.</summary>
    public bool IsCustomFrequency => SelectedFrequencyOption == "Custom";

    // ── Schedule fields ───────────────────────────────────────────────────────

    /// <summary>
    /// The label shown for a meeting-row dropdown (day, meeting type, room type, room) when no
    /// choice has been made. It means "not specified": open for the Room Availability Browser to
    /// fill in, or simply not assigned yet. The view greys it via the IsXxxUnset properties.
    /// </summary>
    public const string UnsetLabel = "—";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsDayUnset))]
    private int _selectedDay;

    /// <summary>
    /// The committed start time in minutes from midnight. Set by <see cref="CommitStartTime"/>
    /// when the user finishes entering a time. Also set directly (e.g., during pattern coupling).
    /// </summary>
    [ObservableProperty] private int? _selectedStartTime;

    /// <summary>
    /// The committed block length in hours. Set by <see cref="CommitBlockLength"/>
    /// when the user finishes entering a duration. Also set directly (e.g., during pattern coupling).
    /// </summary>
    [ObservableProperty] private double? _selectedBlockLength;

    /// <summary>The raw text currently showing in the Start time field (e.g. "0830").</summary>
    [ObservableProperty] private string _startTimeText = "";

    /// <summary>The raw text currently showing in the Length field (e.g. "1.5" or "90").</summary>
    [ObservableProperty] private string _blockLengthText = "";

    /// <summary>Validation error message for the Start field. Null when valid.</summary>
    [ObservableProperty] private string? _startTimeError;

    /// <summary>Validation error message for the Length field. Null when valid.</summary>
    [ObservableProperty] private string? _blockLengthError;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsMeetingTypeUnset))]
    private string? _selectedMeetingTypeId;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsRoomUnset))]
    private string? _selectedRoomId;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsRoomTypeUnset))]
    [NotifyPropertyChangedFor(nameof(IsRoomUnset))]
    private RoomTypeOption? _selectedRoomType;

    /// <summary>True while no day has been chosen (the "—" item, sentinel 0).</summary>
    public bool IsDayUnset => SelectedDay == 0;

    /// <summary>True while no meeting type has been chosen.</summary>
    public bool IsMeetingTypeUnset => string.IsNullOrEmpty(SelectedMeetingTypeId);

    /// <summary>True while no room type has been chosen ("Remote" counts as a choice).</summary>
    public bool IsRoomTypeUnset => SelectedRoomType?.Id is null;

    /// <summary>
    /// True while no room has been chosen for an in-person meeting. False for a remote meeting,
    /// whose room is not open for choosing (the Room dropdown is disabled).
    /// </summary>
    public bool IsRoomUnset => !IsRemote && string.IsNullOrEmpty(SelectedRoomId);

    public ObservableCollection<DayOption> AvailableDays { get; }
    public ObservableCollection<SchedulingEnvironmentValue> MeetingTypes { get; }

    /// <summary>Room type options: the unset item ("—"), configured types, and "Remote".</summary>
    public ObservableCollection<RoomTypeOption> RoomTypeOptions { get; }

    /// <summary>Master room list (unfiltered). Not bound to UI directly.</summary>
    private readonly IReadOnlyList<Room> _allRooms;

    /// <summary>
    /// The owning section's campus id, or null/empty when no campus is set. When non-empty,
    /// <see cref="RefreshFilteredRooms"/> confines the room list to rooms on that campus plus
    /// rooms that specify no campus. Empty means no campus filter — all rooms are shown.
    /// </summary>
    private string? _sectionCampusId;

    /// <summary>Rooms filtered by the selected room type. Bound to the Room combobox.</summary>
    public ObservableCollection<Room> FilteredRooms { get; } = new();

    /// <summary>True when the selected room type is "Remote" — no physical room needed.</summary>
    public bool IsRemote => SelectedRoomType?.Id == SectionDaySchedule.RemoteRoomTypeId;

    /// <summary>True when a room selection is meaningful (not remote).</summary>
    public bool IsRoomEnabled => !IsRemote;

    /// <summary>
    /// Start time suggestions formatted as "HHMM". When no block length is committed, shows
    /// all distinct legal start times. When a block length is committed, narrows to only
    /// start times where that block length is legal (bidirectional filtering with
    /// <see cref="AvailableBlockLengthStrings"/>).
    /// <para>
    /// Rebuilt only when the Start dropdown is about to open (<see cref="RefreshStartTimesCommand"/>
    /// via <c>DropDownOpeningCommandBehavior</c>), and once at construction — never as a side
    /// effect of committing a start time or length. It therefore reflects the state at the
    /// last dropdown opening, which is exactly what the user was shown.
    /// </para>
    /// </summary>
    public ObservableCollection<string> AvailableStartTimeStrings { get; } = new();

    /// <summary>
    /// All distinct start times across every block-length row, sorted chronologically.
    /// Immutable reference set used by <see cref="ComputeStartTimeSuggestions"/> as the unfiltered pool.
    /// </summary>
    private readonly IReadOnlyList<string> _allStartTimeStrings;

    /// <summary>
    /// Block lengths valid for the currently selected start time, formatted in the active unit
    /// (e.g. "1.5", "2" for hours; "90", "120" for minutes).
    /// <para>
    /// Rebuilt only when the Length dropdown is about to open (<see cref="RefreshBlockLengthsCommand"/>
    /// via <c>DropDownOpeningCommandBehavior</c>), and once at construction — never as a side
    /// effect of committing a start time or length. When no start time is set it lists every
    /// distinct block length; when the start time matches no legal entry it falls back to the
    /// same full list, so the dropdown is never empty.
    /// </para>
    /// </summary>
    public ObservableCollection<string> AvailableBlockLengthStrings { get; } = new();

    /// <summary>
    /// Watermark text for the Length AutoCompleteBox, reflecting the active unit ("hours" or "min").
    /// </summary>
    public string BlockLengthWatermark => BlockLengthFormatter.BlockLengthWatermark(_unit);

    // ── Time bound constants ──────────────────────────────────────────────────

    /// <summary>Absolute earliest a meeting may start: 07:30 (450 min from midnight). See <see cref="MeetingTimeLimits"/>.</summary>
    public const int MinStartMinutes = MeetingTimeLimits.MinStartMinutes;

    /// <summary>Absolute latest a meeting may end: 22:00 (1320 min from midnight). See <see cref="MeetingTimeLimits"/>.</summary>
    public const int MaxEndMinutes   = MeetingTimeLimits.MaxEndMinutes;

    // ─────────────────────────────────────────────────────────────────────────

    private readonly IReadOnlyList<LegalStartTime> _legalStartTimes;
    private readonly BlockLengthUnit _unit;

    /// <summary>
    /// Re-entrancy guard for <see cref="ReplaceSuggestions"/>. Mutating a suggestion collection
    /// makes its AutoCompleteBox rebuild its internal list, which could in principle re-raise
    /// <c>DropDownOpening</c> and re-invoke a refresh command while the first rebuild is still
    /// half-filled. While this flag is set, nested refreshes are ignored.
    /// </summary>
    private bool _isRefreshing;

    /// <summary>
    /// The preferred block length from Settings. When the user commits a start time,
    /// the block length is auto-filled with this value if it is valid for that start time.
    /// Null means no preference is set.
    /// </summary>
    private readonly double? _defaultBlockLength;

    /// <summary>
    /// Optional callback invoked when a value is clamped to a hard bound.
    /// Receives the message to show the user (e.g. in a popup dialog).
    /// </summary>
    private readonly Func<string, Task>? _onWarning;

    /// <summary>
    /// The stored schedule entry this row was created from, or null for a row the user added in this
    /// editing session. The row exposes only the fields the editor knows about, but
    /// <see cref="ToSchedule"/> builds a brand-new <see cref="SectionDaySchedule"/> on Save, so it
    /// uses this original to carry across the original's unknown JSON fields
    /// (<see cref="PersistedRecord.ExtensionData"/>, written by a newer app version). Without that,
    /// saving from an older client would delete them. A new row has no original and so no unknown
    /// fields, and a removed row simply drops its own, both of which are correct.
    /// </summary>
    private readonly SectionDaySchedule? _original;

    /// <param name="legalStartTimes">Academic-year legal start times — used for both the start-time suggestion list and the reverse block-length lookup.</param>
    /// <param name="includeSaturday">Whether Saturday should appear as a day option.</param>
    /// <param name="includeSunday">Whether Sunday should appear as a day option.</param>
    /// <param name="meetingTypes">Available meeting type property values.</param>
    /// <param name="rooms">Available rooms for selection.</param>
    /// <param name="roomTypeOptions">Room type options: the unset item (Id null, label <see cref="UnsetLabel"/>) first, then types, then "Remote".</param>
    /// <param name="existing">If non-null, the form is populated from this existing schedule entry.</param>
    /// <param name="defaultBlockLength">
    /// Preferred block length from Settings. After the user commits a start time, the block
    /// length is auto-filled with this value when it is valid for the chosen start time.
    /// </param>
    /// <param name="onWarning">
    /// Optional callback invoked when a start time or block length is silently clamped to a
    /// hard bound (07:30 earliest, 22:00 latest end). Receives the message to display.
    /// </param>
    /// <param name="unit">
    /// The block-length display unit (Hours or Minutes). Controls formatting and parsing of
    /// the Length field throughout this meeting's lifetime.
    /// </param>
    /// <param name="sectionCampusId">
    /// The owning section's campus id. When non-empty, the room list is confined to rooms on
    /// that campus plus rooms with no campus assigned. Null/empty means show all rooms.
    /// </param>
    public SectionMeetingViewModel(
        IReadOnlyList<LegalStartTime> legalStartTimes,
        bool includeSaturday,
        bool includeSunday,
        IReadOnlyList<SchedulingEnvironmentValue> meetingTypes,
        IReadOnlyList<Room> rooms,
        IReadOnlyList<RoomTypeOption> roomTypeOptions,
        SectionDaySchedule? existing = null,
        double? defaultBlockLength = null,
        Func<string, Task>? onWarning = null,
        BlockLengthUnit unit = BlockLengthUnit.Hours,
        string? sectionCampusId = null)
    {
        _legalStartTimes    = legalStartTimes;
        _defaultBlockLength = defaultBlockLength;
        _onWarning          = onWarning;
        _unit               = unit;
        _allRooms           = rooms;
        _sectionCampusId    = sectionCampusId;
        _original           = existing;

        // Build the immutable reference set of all start times for RefreshStartTimes.
        _allStartTimeStrings = legalStartTimes
            .SelectMany(l => l.StartTimes)
            .Distinct()
            .OrderBy(t => t)
            .Select(FormatTime)
            .ToList()
            .AsReadOnly();

        var days = new List<DayOption>
        {
            new(0, UnsetLabel),
            new(1, "Monday"),
            new(2, "Tuesday"),
            new(3, "Wednesday"),
            new(4, "Thursday"),
            new(5, "Friday"),
        };
        if (includeSaturday)
            days.Add(new(6, "Saturday"));
        if (includeSunday)
            days.Add(new(7, "Sunday"));
        AvailableDays = new ObservableCollection<DayOption>(days);

        // Prepend the unset item so the user can clear the meeting type
        var mtList = new List<SchedulingEnvironmentValue>
            { new SchedulingEnvironmentValue { Id = "", Name = UnsetLabel } };
        mtList.AddRange(meetingTypes);
        MeetingTypes = new ObservableCollection<SchedulingEnvironmentValue>(mtList);

        RoomTypeOptions = new ObservableCollection<RoomTypeOption>(roomTypeOptions);

        if (existing != null)
        {
            _selectedDay = existing.Day;

            // Load start time first so RefreshBlockLengths produces the right preset list.
            _selectedStartTime = existing.StartMinutes;
            _startTimeText     = FormatTime(existing.StartMinutes);
            RefreshBlockLengths();

            // Load block length — may be a custom value not in the preset list.
            double blockLengthHours = existing.DurationMinutes / 60.0;
            _selectedBlockLength = blockLengthHours;
            _blockLengthText     = FormatBlockLength(blockLengthHours);

            // Populate start time suggestions (filtered by the loaded block length).
            RefreshStartTimes();

            _selectedMeetingTypeId = existing.MeetingTypeId ?? "";
            _selectedRoomId        = existing.RoomId ?? "";
            _selectedRoomType      = roomTypeOptions.FirstOrDefault(o => o.Id == existing.RoomTypeId)
                                     ?? roomTypeOptions[0];
            RefreshFilteredRooms();
            LoadFrequency(existing.Frequency);
        }
        else
        {
            _selectedDay = 0; // unset — user picks a day or leaves it for the browser
            // "" selects the unset item, so the dropdown shows "—" rather than nothing. (It was
            // once null, so that Avalonia's SelectedValue resolution during ComboBox start-up
            // could not fire a PropertyChanged that consumed the pattern-coupling slot; the
            // coupling handler in SectionEditViewModel now ignores empty meeting types instead.)
            _selectedMeetingTypeId = "";
            _selectedRoomId        = "";
            _selectedRoomType      = roomTypeOptions[0]; // unset
            RefreshFilteredRooms();
            _selectedFrequencyOption = "Weekly";
            // Populate suggestion lists immediately so the user can pick either field first.
            RefreshStartTimes();
            RefreshBlockLengths();
        }
    }

    // ── Room type helpers ───────────────────────────────────────────────────────

    partial void OnSelectedRoomTypeChanged(RoomTypeOption? value)
    {
        // IsRoomTypeUnset and IsRoomUnset are raised by [NotifyPropertyChangedFor] on the field.
        OnPropertyChanged(nameof(IsRemote));
        OnPropertyChanged(nameof(IsRoomEnabled));
        RefreshFilteredRooms();

        if (IsRemote)
        {
            SelectedRoomId = "";
        }
        else if (!string.IsNullOrEmpty(SelectedRoomId) && value?.Id != null)
        {
            // Clear room if it doesn't match the new type
            var currentRoom = _allRooms.FirstOrDefault(r => r.Id == SelectedRoomId);
            if (currentRoom != null && currentRoom.RoomTypeId != value.Id)
                SelectedRoomId = "";
        }
    }

    /// <summary>
    /// Sets the owning section's campus and re-filters the room list. Called by the parent
    /// section editor at construction and whenever the section's campus selection changes.
    /// </summary>
    /// <param name="campusId">The section's campus id, or null/empty for no campus filter.</param>
    public void SetSectionCampus(string? campusId)
    {
        _sectionCampusId = campusId;
        RefreshFilteredRooms();
    }

    /// <summary>
    /// Rebuilds <see cref="FilteredRooms"/> based on the selected room type and the section's
    /// campus. Shows all rooms when no room type is chosen; disables when "Remote".
    /// When the section has a campus, the list is confined to rooms on that campus plus rooms
    /// with no campus assigned. The currently-selected room is always kept in the list so an
    /// existing (possibly off-campus) choice is never silently dropped.
    /// </summary>
    private void RefreshFilteredRooms()
    {
        FilteredRooms.Clear();
        FilteredRooms.Add(new Room { Id = "", Building = UnsetLabel, RoomNumber = "" });

        var typeId = SelectedRoomType?.Id;
        foreach (var room in _allRooms)
        {
            bool typeMatch = typeId == null
                             || typeId == SectionDaySchedule.RemoteRoomTypeId
                             || room.RoomTypeId == typeId;
            if (!typeMatch)
                continue;

            // Apply the campus filter, but always keep the already-selected room visible.
            if (!CampusAllowsRoom(room) && room.Id != SelectedRoomId)
                continue;

            FilteredRooms.Add(room);
        }
    }

    /// <summary>
    /// True when the room may be offered for selection under the current section campus:
    /// either no section campus is set, the room specifies no campus, or the room's campus
    /// matches the section's.
    /// </summary>
    private bool CampusAllowsRoom(Room room) =>
        string.IsNullOrEmpty(_sectionCampusId)
        || string.IsNullOrEmpty(room.CampusId)
        || room.CampusId == _sectionCampusId;

    // ── Frequency helpers ─────────────────────────────────────────────────────

    /// <summary>
    /// Populates <see cref="SelectedFrequencyOption"/> and <see cref="CustomWeeksText"/>
    /// from a stored frequency string. Called from the constructor when loading an existing meeting.
    /// </summary>
    /// <param name="frequency">The raw stored frequency value (null/"", "odd", "even", or "1,6,7" etc.).</param>
    private void LoadFrequency(string? frequency)
    {
        if (string.IsNullOrEmpty(frequency))
        {
            _selectedFrequencyOption = "Weekly";
        }
        else if (frequency == "odd")
        {
            _selectedFrequencyOption = "Odd weeks";
        }
        else if (frequency == "even")
        {
            _selectedFrequencyOption = "Even weeks";
        }
        else
        {
            _selectedFrequencyOption = "Custom";
            // Shown with ranges ("1-5, 8+"); saved spelled out again by BuildCustomFrequency.
            _customWeeksText = ScheduleText.FormatWeekList(frequency);
        }
    }

    /// <summary>
    /// Converts the current frequency selection to the string stored on <see cref="SectionDaySchedule.Frequency"/>.
    /// Returns null for "Weekly". Returns "odd" / "even" for those options.
    /// For "Custom", parses, validates, sorts and returns the week list (e.g. "1,6,7"),
    /// or null if the text is invalid.
    /// </summary>
    /// <returns>The stored frequency string, or null if weekly or custom input is invalid.</returns>
    private string? BuildStoredFrequency()
    {
        return SelectedFrequencyOption switch
        {
            "Odd weeks"  => "odd",
            "Even weeks" => "even",
            "Custom"     => BuildCustomFrequency(),
            _            => null, // "Weekly" or anything unexpected
        };
    }

    /// <summary>
    /// Parses <see cref="CustomWeeksText"/> into the stored form, every week spelled out
    /// (e.g. "1-3, 6" gives "1,2,3,6"). Returns null if the text is invalid: the live conflict check
    /// and the Room Browser then treat the row as weekly, and Apply refuses it
    /// (<see cref="MeetingTimeValidator"/> calls <see cref="CheckCustomWeeks"/>), so an invalid list
    /// is never saved as weekly.
    /// </summary>
    private string? BuildCustomFrequency()
    {
        var parsed = ScheduleText.ParseWeekList(CustomWeeksText);
        return parsed.IsValid ? parsed.Value : null;
    }

    /// <summary>
    /// The save-time check of the Custom weeks box: shows the problem under the box (so the user sees
    /// which row to fix) and returns it.
    /// </summary>
    /// <returns>The problem with the Custom weeks, or null when Custom is not chosen or the weeks are valid.</returns>
    public string? CheckCustomWeeks()
    {
        CustomWeeksError = IsCustomFrequency ? ScheduleText.ParseWeekList(CustomWeeksText).Error : null;
        return CustomWeeksError;
    }

    /// <summary>
    /// Shows any problem with the Custom weeks when the user leaves the box (the LostFocus behaviour
    /// on the box runs it).
    /// </summary>
    [RelayCommand]
    private void CommitCustomWeeks() => CheckCustomWeeks();

    // ── Change notifications ──────────────────────────────────────────────────

    partial void OnSelectedFrequencyOptionChanged(string value)
    {
        OnPropertyChanged(nameof(IsCustomFrequency));
        if (value != "Custom")
        {
            CustomWeeksText = string.Empty;
            CustomWeeksError = null;
        }
        else if (!string.IsNullOrWhiteSpace(CustomWeeksText))
        {
            // Toggled back to Custom over text already typed: say now if it is wrong. A blank box
            // waits until the user leaves it (see CustomWeeksError).
            CheckCustomWeeks();
        }
    }

    /// <summary>Clears the message under the Custom weeks box as soon as the text becomes valid (see <see cref="CustomWeeksError"/>).</summary>
    /// <param name="value">The new text.</param>
    partial void OnCustomWeeksTextChanged(string value)
    {
        if (CustomWeeksError is not null && ScheduleText.ParseWeekList(value).IsValid)
            CustomWeeksError = null;
    }

    /// <summary>
    /// When the committed start time changes (via user commit or pattern propagation):
    /// keeps <see cref="StartTimeText"/> in sync, clears any previously-set block length that is
    /// no longer legal at the new start time, and auto-fills the preferred block length when none
    /// is set and it is legal there.
    /// <para>
    /// Deliberately does <b>not</b> rebuild <see cref="AvailableBlockLengthStrings"/>: that list
    /// is rebuilt only when the Length dropdown opens (see <see cref="RefreshBlockLengths"/>),
    /// because rebuilding a sibling AutoCompleteBox's list mid-commit blanks its text under
    /// Avalonia 12.1 and can crash it. The legal lengths needed here are computed
    /// directly with <see cref="ComputeBlockLengthSuggestions"/>, which mutates nothing.
    /// </para>
    /// </summary>
    partial void OnSelectedStartTimeChanged(int? value)
    {
        // Sync the text field only when the value was set programmatically (e.g. pattern
        // coupling). Skip the write-back when the text already matches — the AutoCompleteBox
        // just set it via the two-way binding, and a spurious OnPropertyChanged would cause
        // Avalonia's internal TextUpdated path to set IsDropDownOpen = true, which prevents
        // the user from immediately reopening the dropdown after making a selection.
        string newText = value.HasValue ? FormatTime(value.Value) : "";
        if (_startTimeText != newText)
        {
            _startTimeText = newText;
            OnPropertyChanged(nameof(StartTimeText));
        }

        StartTimeError = null;

        // The block lengths legal at the new start time, computed without touching the
        // observable AvailableBlockLengthStrings (which only changes when its dropdown opens).
        // SelectedStartTime already holds the new value when this partial method runs.
        List<string> legalLengths = ComputeBlockLengthSuggestions();

        if (SelectedBlockLength.HasValue)
        {
            // Keep the current block length when it is still valid for the new start time.
            // This preserves a coupling-propagated value without redundantly re-setting it
            // (which would otherwise open the AutoCompleteBox dropdown on follower meetings).
            // Clear it only when the length is no longer legal here, or is a custom value.
            string current = FormatBlockLength(SelectedBlockLength.Value);
            if (!legalLengths.Contains(current))
                SelectedBlockLength = null;
        }

        // Auto-fill the preferred block length only when no block length is already set.
        if (!SelectedBlockLength.HasValue && value.HasValue && _defaultBlockLength.HasValue)
        {
            string preferred = FormatBlockLength(_defaultBlockLength.Value);
            if (legalLengths.Contains(preferred))
            {
                // BACKING FIELDS deliberately used instead of the property setter.
                //
                // Committing a start time does not rebuild either suggestion list, so
                // OnSelectedBlockLengthChanged is safe to re-enter (calling RefreshStartTimes()
                // here would clear the Start list while the Start
                // AutoCompleteBox was still processing the text change that started this chain
                // and throw ArgumentOutOfRangeException). The backing-field
                // write is retained anyway because it does everything that handler would do
                // here — sync the text and clear the error — without re-entering a second
                // property-changed handler in the middle of this one. CommunityToolkit invokes
                // OnXChanged only from the generated setter, not from OnPropertyChanged, so the
                // OnPropertyChanged calls below update the bindings (Length text, CanExecute
                // for the Room Browser) without re-entering the cascade.
                _selectedBlockLength = _defaultBlockLength.Value;
                _blockLengthText = preferred;
                BlockLengthError = null;
                OnPropertyChanged(nameof(SelectedBlockLength));
                OnPropertyChanged(nameof(BlockLengthText));
            }
        }
    }

    /// <summary>
    /// When the committed block length changes (via user commit or pattern propagation):
    /// keeps <see cref="BlockLengthText"/> in sync and clears any Length validation error.
    /// <para>
    /// Deliberately does <b>not</b> rebuild <see cref="AvailableStartTimeStrings"/>: that list is
    /// rebuilt only when the Start dropdown opens (see <see cref="RefreshStartTimes"/>), because
    /// rebuilding a sibling AutoCompleteBox's list mid-commit blanks its text under Avalonia 12.1
    /// and can crash it.
    /// </para>
    /// </summary>
    partial void OnSelectedBlockLengthChanged(double? value)
    {
        // Sync the text field only when the value differs — same reasoning as
        // OnSelectedStartTimeChanged: skip spurious write-backs to avoid triggering
        // Avalonia's AutoCompleteBox TextUpdated path after a user selection.
        string newText = value.HasValue ? FormatBlockLength(value.Value) : "";
        if (_blockLengthText != newText)
        {
            _blockLengthText = newText;
            OnPropertyChanged(nameof(BlockLengthText));
        }

        BlockLengthError = null;
    }

    /// <summary>
    /// When the start-time text changes, auto-commits if the text exactly matches a preset.
    /// This provides immediate feedback when the user selects from the suggestion dropdown —
    /// the start time is committed (and the Length field's auto-fill / revalidation runs)
    /// without requiring the user to tab away first.
    /// <para>
    /// The match is made against <see cref="AvailableStartTimeStrings"/> as it stands, which is
    /// exactly what the Start dropdown last showed; the list is not rebuilt here.
    /// </para>
    /// </summary>
    partial void OnStartTimeTextChanged(string value)
    {
        if (AvailableStartTimeStrings.Contains(value))
            _ = CommitStartTime().ContinueWith(
                t => App.Logger.LogError(t.Exception!.InnerException!, "CommitStartTime failed"),
                TaskContinuationOptions.OnlyOnFaulted);
    }

    /// <summary>
    /// When the block-length text changes, auto-commits if the text exactly matches a preset.
    /// <para>
    /// The match is made against <see cref="AvailableBlockLengthStrings"/> as it stands, which is
    /// exactly what the Length dropdown last showed; the list is not rebuilt here.
    /// </para>
    /// </summary>
    partial void OnBlockLengthTextChanged(string value)
    {
        if (AvailableBlockLengthStrings.Contains(value))
            _ = CommitBlockLength().ContinueWith(
                t => App.Logger.LogError(t.Exception!.InnerException!, "CommitBlockLength failed"),
                TaskContinuationOptions.OnlyOnFaulted);
    }

    // ── Commit commands ───────────────────────────────────────────────────────

    /// <summary>
    /// Parses <see cref="StartTimeText"/> and commits it as <see cref="SelectedStartTime"/>.
    /// Called on LostFocus from the Start AutoCompleteBox and when the text exactly matches
    /// a preset suggestion.
    /// <para>
    /// Hard bounds: 07:30 (<see cref="MinStartMinutes"/>) to 21:59 (one minute before
    /// <see cref="MaxEndMinutes"/>). If the entered time is earlier than 07:30 it is clamped
    /// to 07:30 and the user is warned via <c>onWarning</c>. Times at or past 22:00 are
    /// rejected as invalid.
    /// </para>
    /// </summary>
    [RelayCommand]
    public async Task CommitStartTime()
    {
        if (string.IsNullOrWhiteSpace(StartTimeText))
        {
            StartTimeError    = null;
            SelectedStartTime = null;
            return;
        }

        var parsed = ParseTime(StartTimeText);
        if (parsed is null)
        {
            StartTimeError = "Enter a time like 0915";
            return;
        }

        int value = parsed.Value;

        // Clamp to the earliest supported start time, warning the user.
        if (value < MinStartMinutes)
        {
            if (_onWarning != null)
                await _onWarning($"0730 is the earliest supported start time. The time has been set to 0730.");
            value = MinStartMinutes;
        }

        // Reject times that leave no room for even the shortest meeting.
        if (value >= MaxEndMinutes)
        {
            StartTimeError = $"Must be before {FormatTime(MaxEndMinutes)}";
            return;
        }

        StartTimeError    = null;
        SelectedStartTime = value;

        // Update the text box to show the (possibly clamped) committed value.
        StartTimeText = FormatTime(value);
    }

    /// <summary>
    /// Parses <see cref="BlockLengthText"/> and commits it as <see cref="SelectedBlockLength"/>.
    /// Called on LostFocus from the Length AutoCompleteBox and when the text exactly matches
    /// a preset suggestion.
    /// <para>
    /// If a start time is already set and the requested duration would push the end past
    /// 22:00 (<see cref="MaxEndMinutes"/>), the block length is silently clamped to whatever
    /// brings the end exactly to 22:00 and the user is warned via <c>onWarning</c>.
    /// </para>
    /// </summary>
    [RelayCommand]
    public async Task CommitBlockLength()
    {
        if (string.IsNullOrWhiteSpace(BlockLengthText))
        {
            BlockLengthError    = null;
            SelectedBlockLength = null;
            return;
        }

        var parsed = BlockLengthFormatter.ParseBlockLength(BlockLengthText, _unit);
        if (parsed is null || parsed.Value <= 0)
        {
            BlockLengthError = BlockLengthFormatter.ParseErrorHint(_unit);
            return;
        }

        double hours = parsed.Value;

        // Clamp to the latest permitted end time when a start time is known.
        if (SelectedStartTime.HasValue)
        {
            int endMinutes = SelectedStartTime.Value + (int)Math.Round(hours * 60);
            if (endMinutes > MaxEndMinutes)
            {
                double maxHours = (MaxEndMinutes - SelectedStartTime.Value) / 60.0;
                if (_onWarning != null)
                    await _onWarning(
                        $"That duration would end after 2200, which is the latest supported end time. " +
                        $"The length has been set to {FormatBlockLength(maxHours)} so the meeting ends at 2200.");
                hours = maxHours;
            }
        }

        BlockLengthError    = null;
        SelectedBlockLength = hours;

        // Update the text box to show the (possibly clamped) committed value.
        BlockLengthText = FormatBlockLength(hours);
    }

    // ── Bidirectional suggestion lists ───────────────────────────────────────
    //
    // RULE: a suggestion list is rebuilt only when its own dropdown opens (the Refresh* commands,
    // wired to DropDownOpeningCommandBehavior in AXAML), plus once at construction. Committing a
    // start time or a block length never mutates either list. Mutating a list that an
    // AutoCompleteBox is bound to makes the box rebuild its internal view; under Avalonia 12.1
    // that raises "lost selection" and the box falls back to its last typed text (empty after a
    // mouse pick), which the two-way Text binding then writes back — blanking the field. Rebuilding
    // a list mid-pick also causes ArgumentOutOfRangeException.
    //
    // The Compute* helpers are pure so that the commit handlers (OnSelectedStartTimeChanged) can ask
    // "what would the list contain?" without touching the observable collections.

    /// <summary>
    /// Computes the block-length suggestions for the current <see cref="SelectedStartTime"/>
    /// without mutating any state. With no start time, returns every distinct block length. With a
    /// start time, returns the block lengths legal at that time, falling back to every distinct
    /// block length when a custom start time matches nothing (so the list is never empty).
    /// </summary>
    /// <returns>Formatted block lengths in ascending order (e.g. "1.5", "3").</returns>
    private List<string> ComputeBlockLengthSuggestions()
    {
        if (SelectedStartTime is null)
        {
            // No start time — show all distinct block lengths as suggestions.
            return AllBlockLengths().Select(FormatBlockLength).ToList();
        }

        var matched = _legalStartTimes
            .Where(l => l.StartTimes.Contains(SelectedStartTime.Value))
            .Select(l => l.BlockLength)
            .OrderBy(b => b)
            .ToList();

        // Fall back to all known block lengths when none match the custom start time.
        var lengths = matched.Count > 0 ? matched : AllBlockLengths();

        return lengths.Select(FormatBlockLength).ToList();
    }

    /// <summary>
    /// Computes the start-time suggestions for the current <see cref="SelectedBlockLength"/>
    /// without mutating any state. With no block length, returns every legal start time. With a
    /// block length, returns the start times where that length is legal, falling back to every
    /// legal start time when a custom block length matches nothing (so the list is never empty).
    /// </summary>
    /// <returns>Start times formatted as "HHMM" in chronological order.</returns>
    private List<string> ComputeStartTimeSuggestions()
    {
        if (SelectedBlockLength is null)
            return _allStartTimeStrings.ToList();

        // Find legal start-time entries whose block length matches the committed value.
        var matched = _legalStartTimes
            .Where(l => Math.Abs(l.BlockLength - SelectedBlockLength.Value) < 0.001)
            .SelectMany(l => l.StartTimes)
            .Distinct()
            .OrderBy(t => t)
            .Select(FormatTime)
            .ToList();

        // Fall back to all start times when the block length is custom (no legal entry matches).
        return matched.Count > 0 ? matched : _allStartTimeStrings.ToList();
    }

    /// <summary>Every distinct block length (in hours) across all legal start-time rows, ascending.</summary>
    /// <returns>The distinct block lengths, sorted ascending.</returns>
    private List<double> AllBlockLengths() =>
        _legalStartTimes.Select(l => l.BlockLength).Distinct().OrderBy(b => b).ToList();

    /// <summary>
    /// Rebuilds <see cref="AvailableBlockLengthStrings"/> from <see cref="ComputeBlockLengthSuggestions"/>.
    /// When a start time is committed, shows only block lengths legal at that time; otherwise shows
    /// all distinct block lengths. Falls back to all lengths when a custom start time matches nothing.
    /// <para>
    /// Runs when the Length dropdown is about to open (bound as <c>RefreshBlockLengthsCommand</c>
    /// through <c>DropDownOpeningCommandBehavior</c>) and once from the constructor — never as part
    /// of committing a start time or length. When the computed list already equals
    /// the collection's contents the collection is left untouched, so no change notification
    /// reaches the AutoCompleteBox.
    /// </para>
    /// Takes no parameters and returns nothing; it does not throw.
    /// </summary>
    [RelayCommand]
    private void RefreshBlockLengths() =>
        ReplaceSuggestions(AvailableBlockLengthStrings, ComputeBlockLengthSuggestions());

    /// <summary>
    /// Rebuilds <see cref="AvailableStartTimeStrings"/> from <see cref="ComputeStartTimeSuggestions"/>.
    /// When a block length is committed, shows only start times where that block length is legal;
    /// otherwise shows all start times. Falls back to all start times when a custom block length
    /// matches nothing.
    /// <para>
    /// Runs when the Start dropdown is about to open (bound as <c>RefreshStartTimesCommand</c>
    /// through <c>DropDownOpeningCommandBehavior</c>) and once from the constructor — never as part
    /// of committing a start time or length. When the computed list already equals
    /// the collection's contents the collection is left untouched, so no change notification
    /// reaches the AutoCompleteBox.
    /// </para>
    /// Takes no parameters and returns nothing; it does not throw.
    /// </summary>
    [RelayCommand]
    private void RefreshStartTimes() =>
        ReplaceSuggestions(AvailableStartTimeStrings, ComputeStartTimeSuggestions());

    /// <summary>
    /// Makes <paramref name="target"/> hold exactly <paramref name="desired"/>, mutating it only
    /// when its contents actually differ. When they differ the collection is cleared and refilled.
    /// Ignored while another replacement is already in progress (see <see cref="_isRefreshing"/>).
    /// </summary>
    /// <param name="target">The observable suggestion collection bound to an AutoCompleteBox.</param>
    /// <param name="desired">The suggestions the collection should contain, in order.</param>
    private void ReplaceSuggestions(ObservableCollection<string> target, List<string> desired)
    {
        if (_isRefreshing) return;
        if (target.SequenceEqual(desired)) return;

        _isRefreshing = true;
        try
        {
            target.Clear();
            foreach (var s in desired)
                target.Add(s);
        }
        finally { _isRefreshing = false; }
    }

    // ── Format / parse helpers ────────────────────────────────────────────────

    /// <summary>
    /// Formats minutes-from-midnight as four-digit military time (e.g. 510 → "0830").
    /// No colon separator — consistent with the app-wide military time convention.
    /// </summary>
    /// <param name="minutes">Time in minutes from midnight.</param>
    internal static string FormatTime(int minutes) =>
        $"{minutes / 60:D2}{minutes % 60:D2}";

    /// <summary>
    /// Formats a block length in hours using the active unit.
    /// Hours: compact decimal ("1.5", "2"). Minutes: whole integer ("90", "120").
    /// </summary>
    /// <param name="hours">Block length in hours.</param>
    private string FormatBlockLength(double hours) =>
        BlockLengthFormatter.FormatBlockLength(hours, _unit);

    /// <summary>
    /// Parses a military-time string to minutes from midnight.
    /// Accepts HHMM with no separator (e.g. "0830", "830", "1230").
    /// The last two digits are always minutes; preceding digits are hours.
    /// Returns null if the string cannot be parsed or represents an invalid time.
    /// </summary>
    /// <param name="text">The input string to parse (e.g. "0830" or "830").</param>
    /// <returns>Minutes from midnight, or null if parsing fails.</returns>
    internal static int? ParseTime(string text)
    {
        text = text.Trim();
        if (string.IsNullOrEmpty(text)) return null;
        if (!int.TryParse(text, out int hhmm) || hhmm < 0) return null;
        int h = hhmm / 100;
        int m = hhmm % 100;
        if (h > 23 || m > 59) return null;
        return h * 60 + m;
    }

    // ── Model conversion ──────────────────────────────────────────────────────

    /// <summary>
    /// Converts the form state to a <see cref="MeetingSpec"/> for the Room Availability Browser.
    /// Returns null only when <see cref="SelectedBlockLength"/> is not set (duration is the one
    /// required field for Browse). Day and start time may be null (unspecified).
    /// </summary>
    /// <param name="index">Ordinal position in the Meetings collection, for back-mapping on Accept.</param>
    public MeetingSpec? ToMeetingSpec(int index)
    {
        if (SelectedBlockLength is null) return null;
        bool isRemote = IsRemote;
        var roomTypeId = SelectedRoomType?.Id;
        return new MeetingSpec(
            Index: index,
            Day: SelectedDay == 0 ? null : SelectedDay,
            DurationMinutes: (int)Math.Round(SelectedBlockLength.Value * 60),
            StartMinutes: SelectedStartTime,
            RoomTypeId: isRemote ? null : roomTypeId,
            RoomId: isRemote ? null : (string.IsNullOrEmpty(SelectedRoomId) ? null : SelectedRoomId),
            IsRemote: isRemote,
            Frequency: BuildStoredFrequency());
    }

    /// <summary>
    /// Builds the Room Browser's search criteria from an editor's meeting rows: one spec per
    /// row that has a length, skipping remote meetings (they need no room). Shared by the
    /// section and meeting editors, both when the browser opens and when it re-runs.
    /// </summary>
    /// <param name="rows">The editor's meeting rows, in display order (the order sets each spec's index).</param>
    /// <returns>The non-remote specs; empty when every meeting with a length is remote.</returns>
    public static List<MeetingSpec> ToBrowserSpecs(IEnumerable<SectionMeetingViewModel> rows) =>
        rows.Select((m, i) => m.ToMeetingSpec(i))
            .Where(s => s != null && !s.IsRemote)
            .Cast<MeetingSpec>()
            .ToList();

    /// <summary>
    /// Converts the form state back to a <see cref="SectionDaySchedule"/> model.
    /// Returns null if the start time or block length have not been committed yet.
    /// <para>
    /// The result carries the unknown JSON fields of the entry this row was created from (see
    /// <see cref="_original"/>), so a Save by an older app version does not delete fields a newer
    /// version stored on the meeting.
    /// </para>
    /// </summary>
    /// <returns>A new <see cref="SectionDaySchedule"/>, or null if incomplete.</returns>
    public SectionDaySchedule? ToSchedule()
    {
        if (SelectedStartTime is null || SelectedBlockLength is null) return null;
        return new SectionDaySchedule
        {
            Day             = SelectedDay,
            StartMinutes    = SelectedStartTime.Value,
            DurationMinutes = (int)Math.Round(SelectedBlockLength.Value * 60),
            MeetingTypeId   = string.IsNullOrEmpty(SelectedMeetingTypeId) ? null : SelectedMeetingTypeId,
            RoomId          = string.IsNullOrEmpty(SelectedRoomId)        ? null : SelectedRoomId,
            RoomTypeId      = SelectedRoomType?.Id,
            Frequency       = BuildStoredFrequency(),
        }.WithExtensionDataFrom(_original);
    }

    /// <summary>
    /// The values of this row the user can edit, as comparable text, for an editor's unapplied-changes snapshot.
    /// Unlike <see cref="ToSchedule"/> it also covers a half-filled row (a day chosen but no
    /// start time yet), because typing into such a row is a change the user would lose.
    /// </summary>
    /// <returns>Comparable text; equal for equal values.</returns>
    public string StateKey() => UnappliedChangesKey.Of(
        SelectedDay, SelectedStartTime, SelectedBlockLength, SelectedMeetingTypeId ?? "",
        SelectedRoomId ?? "", SelectedRoomType?.Id, SelectedFrequencyOption, BuildStoredFrequency());
}

public record DayOption(int Day, string Name);
