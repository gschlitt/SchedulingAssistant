using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TermPoint.Data.Repositories;
using TermPoint.Models;
using TermPoint.Services;
using TermPoint.Services.Access;
using TermPoint.ViewModels.Access;
using TermPoint.ViewModels.Management;
using System.Collections.ObjectModel;

namespace TermPoint.ViewModels.GridView;

public enum TileSubPanel { None, Instructors, Room, Tags, Flag, Overlaps }

public partial class SectionContextMenuViewModel : ObservableObject
{
    private readonly ISectionRepository _sectionRepo;
    private readonly Action<string> _onSaved;
    private readonly WriteLockService _lockService;
    private readonly ISectionCardState _cardState;
    private readonly SectionHistory? _history;
    private readonly AccessPicture? _picture;
    private readonly Action<IReadOnlyList<string>>? _showSectionsWithTags;
    private readonly Action<string, int>? _startRoute;
    private readonly Func<string, bool>? _routeOffered;

    /// <summary>CanExecute predicate for the Confirm command; refuses writes in reader mode.</summary>
    private bool CanConfirm() => _lockService.IsWriter;

    private Section? _section;
    private int _meetingDay;
    private int _meetingStart;
    private int _meetingIndex = -1;

    [ObservableProperty] private bool _isOpen;

    /// <summary>
    /// Why the menu cannot edit right now: a section card is open in the Section List, and saving would reload the
    /// list and discard it. Null when editing is allowed. Set on <see cref="Load"/> and re-checked on Confirm; while
    /// non-null the four "Show" buttons are disabled. The wording is <see cref="OpenCardMessages.FinishFirst"/>.
    /// </summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ShowInstructorsCommand))]
    [NotifyCanExecuteChangedFor(nameof(ShowRoomCommand))]
    [NotifyCanExecuteChangedFor(nameof(ShowTagsCommand))]
    [NotifyCanExecuteChangedFor(nameof(ShowFlagCommand))]
    [NotifyCanExecuteChangedFor(nameof(ShowOverlapsCommand))]
    private string? _refusalMessage;

    /// <summary>
    /// CanExecute predicate for the Show* commands: false while a section card is open, and false in read-only mode.
    /// Readers do get the menu (so they can mark sections, which saves nothing), but its edit items stay disabled.
    /// </summary>
    private bool CanShowSubPanel() => RefusalMessage is null && _lockService.IsWriter;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSubPanel))]
    [NotifyPropertyChangedFor(nameof(IsInstructorPanelVisible))]
    [NotifyPropertyChangedFor(nameof(IsRoomPanelVisible))]
    [NotifyPropertyChangedFor(nameof(IsTagPanelVisible))]
    [NotifyPropertyChangedFor(nameof(IsFlagPanelVisible))]
    [NotifyPropertyChangedFor(nameof(IsOverlapsPanelVisible))]
    [NotifyPropertyChangedFor(nameof(HasConfirmButtons))]
    private TileSubPanel _activeSubPanel;

    public bool HasSubPanel          => ActiveSubPanel != TileSubPanel.None;
    public bool IsInstructorPanelVisible => ActiveSubPanel == TileSubPanel.Instructors;
    public bool IsRoomPanelVisible   => ActiveSubPanel == TileSubPanel.Room;
    public bool IsTagPanelVisible    => ActiveSubPanel == TileSubPanel.Tags;
    public bool IsFlagPanelVisible   => ActiveSubPanel == TileSubPanel.Flag;
    public bool IsOverlapsPanelVisible => ActiveSubPanel == TileSubPanel.Overlaps;

    /// <summary>
    /// Whether the open sub-panel has Confirm/Cancel buttons: every one except the overlaps checklist, whose ticks
    /// save at once (<see cref="ToggleOverlap"/>).
    /// </summary>
    public bool HasConfirmButtons => HasSubPanel && ActiveSubPanel != TileSubPanel.Overlaps;

    public ObservableCollection<ContextMenuItemVm> Instructors { get; } = [];
    public ObservableCollection<ContextMenuItemVm> Rooms       { get; } = [];
    public ObservableCollection<ContextMenuItemVm> Tags        { get; } = [];

    [ObservableProperty] private ContextMenuItemVm? _selectedRoom;

    /// <summary>The fixed list of flag choices (None + the three colors) shown in the Flag sub-panel.</summary>
    public ObservableCollection<FlagOptionVm> Flags { get; } = new(FlagOptionVm.CreateOptions());

    /// <summary>The flag option currently selected in the Flag sub-panel; committed on Confirm.</summary>
    [ObservableProperty] private FlagOptionVm? _selectedFlag;

    private readonly SectionMarks _marks;

    /// <summary>
    /// Text of the mark button: "Mark Section" when the right-clicked section is not marked, "Unmark Section" when it
    /// is. Set on <see cref="Load"/>. Approved wording (Greg, 2026-11-16).
    /// </summary>
    [ObservableProperty] private string _markItemText = MarkText;

    /// <summary>
    /// True while any section is marked; the "Clear All Marks" button is shown only then. Set on <see cref="Load"/>
    /// and after each mark command. Approved wording of the button (Greg, 2026-11-16): "Clear All Marks".
    /// </summary>
    [ObservableProperty] private bool _hasAnyMarks;

    private const string MarkText   = "Mark Section";
    private const string UnmarkText = "Unmark Section";

    // ── Details block at the top of the menu ────────────────────────────────────────────────
    // Approved wording (Greg, 2026-11-16): a bold heading, "Instructor:"/"Instructors:" with one full name per line
    // ("none" when there are none), "Type:" and "Tags:" lines left out when empty. Shown to readers too. The tile's
    // hover tooltip for shortened "+N" initials stays: the details give every section's full names, the hover is quicker.

    /// <summary>Bold heading of the details block: the course code and section code (e.g. "HIST 101 A"). Set on <see cref="Load"/>.</summary>
    [ObservableProperty] private string _detailHeading = string.Empty;

    /// <summary>"Instructor:" for none or one instructor, "Instructors:" for several. Set on <see cref="Load"/>.</summary>
    [ObservableProperty] private string _detailInstructorLabel = InstructorLabelOne;

    /// <summary>Every instructor's full name in stored order, one per line; "none" when the section has none. Set on <see cref="Load"/>.</summary>
    [ObservableProperty] private string _detailInstructorNames = NoInstructors;

    /// <summary>The section type's name, or null when the section has none (the line is then hidden). Set on <see cref="Load"/>.</summary>
    [ObservableProperty] private string? _detailSectionType;

    /// <summary>The delivery type's name (how the section is taught), or null when the section has none (the line is then hidden). Set on <see cref="Load"/>.</summary>
    [ObservableProperty] private string? _detailDeliveryType;

    /// <summary>The section's tag names, comma-separated in the configured tag order, or null when it has none. Set on <see cref="Load"/>.</summary>
    [ObservableProperty] private string? _detailTags;

    private const string InstructorLabelOne  = "Instructor:";
    private const string InstructorLabelMany = "Instructors:";
    private const string NoInstructors       = "none";

    /// <summary>Creates the menu view model.</summary>
    /// <param name="sectionRepo">Repository the menu's edits are saved through.</param>
    /// <param name="onSaved">Called after a successful save, with the ID of the section saved.</param>
    /// <param name="lockService">The write lock; reader mode refuses edits (<see cref="CanConfirm"/>).</param>
    /// <param name="cardState">Whether a section card is open (refuses edits, see <see cref="RefusalMessage"/>).</param>
    /// <param name="marks">
    /// The grid's marked sections. Marking is deliberately not gated by <paramref name="lockService"/> or
    /// <paramref name="cardState"/>: it changes nothing saved.
    /// </param>
    /// <param name="picture">
    /// The open access watch, or null (the tests). While a watch is open, the menu offers "Pin in slates for ..." /
    /// "Unpin" for a section the watch covers. Like marking, it is not gated by the write lock or an open card: pins
    /// are for looking and save nothing.
    /// </param>
    /// <param name="history">The undo history; each Confirm is one step. Null (the tests) runs the save unrecorded.</param>
    /// <param name="showSectionsWithTags">Adds tags to the grid's Tags filter ("any" logic); null (the tests) leaves the item without effect.</param>
    /// <param name="startRoute">Starts an "I need to move this" route for a section id and meeting index; null (the tests) leaves the item hidden.</param>
    /// <param name="routeOffered">Whether a route can be offered for a section id (it is in a semester with a watch); null leaves the item hidden.</param>
    public SectionContextMenuViewModel(ISectionRepository sectionRepo, Action<string> onSaved, WriteLockService lockService,
        ISectionCardState cardState, SectionMarks marks, AccessPicture? picture = null, SectionHistory? history = null,
        Action<IReadOnlyList<string>>? showSectionsWithTags = null, Action<string, int>? startRoute = null,
        Func<string, bool>? routeOffered = null)
    {
        _startRoute = startRoute;
        _routeOffered = routeOffered;
        _showSectionsWithTags = showSectionsWithTags;
        _history = history;
        _picture = picture;
        _marks = marks;
        _cardState = cardState;
        _sectionRepo = sectionRepo;
        _onSaved = onSaved;
        _lockService = lockService;
    }

    /// <summary>
    /// Finds the meeting a tile stands for. The tile's index into <c>section.Schedule</c> is used when it is in
    /// range AND that meeting's day and start still equal the clicked ones; otherwise falls back to the first
    /// meeting at that day and start.
    /// <para>
    /// Why both: two meetings of one section can share a day and start (odd/even weeks), so (day, start) alone
    /// picks the wrong one; but a tile can outlive a reload that reordered or changed the schedule, so an index
    /// that no longer matches its day and start must not be trusted, or the edit would land on the wrong meeting.
    /// </para>
    /// </summary>
    /// <param name="section">The section to search.</param>
    /// <param name="meetingIndex">The tile's meeting index, or -1.</param>
    /// <param name="day">The clicked day.</param>
    /// <param name="start">The clicked start, in minutes from midnight.</param>
    /// <returns>The meeting, or null when none matches.</returns>
    private static SectionDaySchedule? FindMeeting(Section section, int meetingIndex, int day, int start)
    {
        if (meetingIndex >= 0 && meetingIndex < section.Schedule.Count)
        {
            var indexed = section.Schedule[meetingIndex];
            if (indexed.Day == day && indexed.StartMinutes == start) return indexed;
        }
        return section.Schedule.FirstOrDefault(s => s.Day == day && s.StartMinutes == start);
    }

    /// <summary>
    /// Fills the menu for the right-clicked tile: the section's instructors, the meeting's room, tags and flag.
    /// </summary>
    /// <param name="section">The section the tile belongs to.</param>
    /// <param name="meetingDay">Day of the right-clicked meeting (identifies which meeting's room to edit).</param>
    /// <param name="meetingStart">Start minutes of the right-clicked meeting.</param>
    /// <param name="instructors">Every instructor, already in display order (in-focus first under chosen subjects).</param>
    /// <param name="rooms">Every room.</param>
    /// <param name="tags">Every tag.</param>
    /// <param name="outOfFocusInstructorIds">
    /// Ids of instructors outside the chosen subjects (shown dimmed under "Other instructors"); null or empty means
    /// no grouping (All or None).
    /// </param>
    /// <param name="meetingIndex">
    /// Index of the clicked meeting in <c>section.Schedule</c>, carried on the tile; -1 when unknown. See
    /// <see cref="FindMeeting"/> for how it is combined with the day and start.
    /// </param>
    /// <param name="detailsHeading">
    /// Heading of the details block (course code and section code); empty falls back to the section code.
    /// </param>
    /// <param name="sectionTypes">Every section type, to name the section's type in the details; null names none.</param>
    /// <param name="deliveryTypes">Every delivery type, to name the section's delivery type in the details; null names none.</param>
    public void Load(
        Section section,
        int meetingDay,
        int meetingStart,
        IEnumerable<Instructor> instructors,
        IEnumerable<Room> rooms,
        IEnumerable<SchedulingEnvironmentValue> tags,
        IReadOnlySet<string>? outOfFocusInstructorIds = null,
        int meetingIndex = -1,
        string detailsHeading = "",
        IEnumerable<SchedulingEnvironmentValue>? sectionTypes = null,
        IEnumerable<SchedulingEnvironmentValue>? deliveryTypes = null)
    {
        var instructorList = instructors.ToList();
        var tagList = tags.ToList();
        _section      = section;
        _meetingIndex = meetingIndex;
        _meetingDay   = meetingDay;
        _meetingStart = meetingStart;
        ActiveSubPanel = TileSubPanel.None;
        RefusalMessage = OpenCardMessages.WhyRefused(_cardState);
        // The write lock may have changed since the last Load, and RefusalMessage only re-raises when its value changes.
        ShowInstructorsCommand.NotifyCanExecuteChanged();
        ShowRoomCommand.NotifyCanExecuteChanged();
        ShowTagsCommand.NotifyCanExecuteChanged();
        ShowFlagCommand.NotifyCanExecuteChanged();
        ShowOverlapsCommand.NotifyCanExecuteChanged();
        ShowSameTagsCommand.NotifyCanExecuteChanged();
        OnPropertyChanged(nameof(ShowSameTagsTip));
        RefreshMarkState();
        RefreshPinState();
        RefreshRouteState();
        FillOverlaps(section);
        FillDetails(section, detailsHeading, instructorList, tagList, sectionTypes, deliveryTypes);

        // Instructors — multi-select: active instructors, plus any inactive instructor the section already has.
        // Confirm rebuilds the assignments from the ticked rows, so an assigned instructor missing from the list
        // would be silently unassigned; listing them, ticked, keeps them.
        // Under chosen subjects the caller has ordered the list in-focus first; out-of-focus rows are
        // dimmed, with an "Other instructors" heading above the first of them when an in-focus row precedes it.
        Instructors.Clear();
        var assignedIds = section.InstructorIds.ToHashSet();
        var anyInFocusYet = false;
        var headingShown = false;
        foreach (var inst in instructorList.Where(i => i.IsActive || assignedIds.Contains(i.Id)))
        {
            var outOfFocus = outOfFocusInstructorIds?.Contains(inst.Id) == true;
            var heading = outOfFocus && anyInFocusYet && !headingShown;
            headingShown |= heading;
            anyInFocusYet |= !outOfFocus;
            Instructors.Add(new ContextMenuItemVm(
                inst.Id,
                $"{inst.FirstName} {inst.LastName}",
                assignedIds.Contains(inst.Id),
                outOfFocus,
                heading));
        }

        // Rooms — single-select; None at top
        Rooms.Clear();
        var meeting = FindMeeting(section, meetingIndex, meetingDay, meetingStart);
        var currentRoomId = meeting?.RoomId;

        var noneItem = new ContextMenuItemVm("", "(None)");
        Rooms.Add(noneItem);
        foreach (var room in rooms)
        {
            var label = string.IsNullOrWhiteSpace(room.Building)
                ? room.RoomNumber
                : $"{room.Building} {room.RoomNumber}";
            Rooms.Add(new ContextMenuItemVm(room.Id, label));
        }
        SelectedRoom = string.IsNullOrEmpty(currentRoomId)
            ? noneItem
            : Rooms.FirstOrDefault(r => r.Id == currentRoomId) ?? noneItem;

        // Tags — multi-select
        Tags.Clear();
        var assignedTagIds = section.TagIds.ToHashSet();
        foreach (var tag in tagList)
            Tags.Add(new ContextMenuItemVm(tag.Id, tag.Name, assignedTagIds.Contains(tag.Id)));

        // Flag — single-select; seed from the section's current flag.
        SelectedFlag = Flags.FirstOrDefault(f => f.Value == section.Flag) ?? Flags[0];
    }

    /// <summary>
    /// Sets the details block (<see cref="DetailHeading"/>, the instructor label and names, <see cref="DetailSectionType"/>,
    /// <see cref="DetailDeliveryType"/>, <see cref="DetailTags"/>) for the right-clicked section. Ids that no longer resolve are left out, as on the tile.
    /// </summary>
    /// <param name="section">The right-clicked section.</param>
    /// <param name="heading">Course code and section code; empty falls back to the section code.</param>
    /// <param name="instructors">Every instructor (any order); the section's are listed in its stored order.</param>
    /// <param name="tags">Every tag, in the configured order, which the tag line keeps.</param>
    /// <param name="sectionTypes">Every section type, or null when none are known.</param>
    /// <param name="deliveryTypes">Every delivery type, or null when none are known.</param>
    private void FillDetails(Section section, string heading, IReadOnlyList<Instructor> instructors,
        IReadOnlyList<SchedulingEnvironmentValue> tags, IEnumerable<SchedulingEnvironmentValue>? sectionTypes,
        IEnumerable<SchedulingEnvironmentValue>? deliveryTypes)
    {
        DetailHeading = string.IsNullOrWhiteSpace(heading) ? section.SectionCode : heading;

        var byId = instructors.GroupBy(i => i.Id).ToDictionary(g => g.Key, g => g.First());
        var names = section.InstructorIds
            .Where(byId.ContainsKey)
            .Select(id => $"{byId[id].FirstName} {byId[id].LastName}")
            .ToList();
        DetailInstructorLabel = names.Count > 1 ? InstructorLabelMany : InstructorLabelOne;
        DetailInstructorNames = names.Count == 0 ? NoInstructors : string.Join(Environment.NewLine, names);

        DetailSectionType = section.SectionTypeId is null
            ? null
            : sectionTypes?.FirstOrDefault(t => t.Id == section.SectionTypeId)?.Name;

        DetailDeliveryType = section.DeliveryTypeId is null
            ? null
            : deliveryTypes?.FirstOrDefault(t => t.Id == section.DeliveryTypeId)?.Name;

        var tagIds = section.TagIds.ToHashSet();
        var tagNames = tags.Where(t => tagIds.Contains(t.Id)).Select(t => t.Name).ToList();
        DetailTags = tagNames.Count == 0 ? null : string.Join(", ", tagNames);
    }

    [RelayCommand(CanExecute = nameof(CanShowSubPanel))]
    private void ShowInstructors() => ActiveSubPanel = TileSubPanel.Instructors;

    [RelayCommand(CanExecute = nameof(CanShowSubPanel))]
    private void ShowRoom() => ActiveSubPanel = TileSubPanel.Room;

    [RelayCommand(CanExecute = nameof(CanShowSubPanel))]
    private void ShowTags() => ActiveSubPanel = TileSubPanel.Tags;

    [RelayCommand(CanExecute = nameof(CanShowSubPanel))]
    private void ShowFlag() => ActiveSubPanel = TileSubPanel.Flag;

    [RelayCommand(CanExecute = nameof(CanShowSubPanel))]
    private void ShowOverlaps() => ActiveSubPanel = TileSubPanel.Overlaps;

    // ── Permitted overlaps ("Overlaps with...", Greg, 2026-12-02) ────────────────────────────

    /// <summary>The item that opens the checklist. Approved wording.</summary>
    public string OverlapsWithItemText => AccessText.OverlapsWithItemText;

    /// <summary>The checklist's heading. Approved wording.</summary>
    public string OverlapsChecklistHeading => AccessText.OverlapsChecklistHeading;

    /// <summary>
    /// The checklist: the sections of the open watch that overlap the right-clicked one (ticked = students may take
    /// them together). Filled on <see cref="Load"/>.
    /// </summary>
    public ObservableCollection<ContextMenuItemVm> Overlaps { get; } = [];

    /// <summary>
    /// True when the menu offers "Overlaps with...": a writer, an access watch open that covers the section, and some
    /// other section it covers overlapping it. Hidden for readers (a permit is a saved change). Set on <see cref="Load"/>.
    /// </summary>
    [ObservableProperty] private bool _hasOverlapsItem;

    /// <summary>
    /// Fills <see cref="Overlaps"/> and <see cref="HasOverlapsItem"/>: every other section the open watch covers whose
    /// meetings overlap <paramref name="section"/>'s (<see cref="SectionOverlap.Overlaps"/>, which ignores permits),
    /// except sections of the same course and section type: those are alternatives of one component (parallel labs),
    /// which students never take together, and listing them would bury the pairs that matter. Rows are ordered by
    /// heading and ticked when the pair is permitted (<see cref="OverlapPermits.Allows"/>).
    /// </summary>
    /// <param name="section">The right-clicked section.</param>
    private void FillOverlaps(Section section)
    {
        Overlaps.Clear();
        if (_picture is { IsOpen: true, Inputs: { } inputs } && _lockService.IsWriter && _picture.Covers(section.Id))
        {
            string? Code(string? courseId) => courseId is null ? null : inputs.CourseCode(courseId);
            var rows = _picture.CoveredSections
                .Where(t => t.Id != section.Id
                            && !(t.CourseId == section.CourseId && t.SectionTypeId == section.SectionTypeId)
                            && SectionOverlap.Overlaps(section, t))
                .Select(t => (t, heading: SectionListItemViewModel.BuildHeading(Code(t.CourseId), t.SectionCode)))
                .OrderBy(r => r.heading, StringComparer.OrdinalIgnoreCase);
            foreach (var (t, heading) in rows)
            {
                var meetings = t.Schedule.Where(m => section.Schedule.Any(x => SectionOverlap.MeetingsOverlap(x, m)));
                Overlaps.Add(new ContextMenuItemVm(
                    t.Id, AccessText.OverlapChecklistRow(heading, meetings), OverlapPermits.Allows(section, t)));
            }
        }
        HasOverlapsItem = Overlaps.Count > 0;
    }

    /// <summary>
    /// Saves one tick or untick of the checklist at once: permits the pair (or takes the permit away) on both
    /// sections, as one undo step (both writes inside one <see cref="SectionHistory.Record"/>), then reloads the
    /// sections. The menu stays open on the checklist so several rows can be ticked in turn (Greg, 2026-12-02: closing
    /// after each tick was irritating); the popup is anchored to the grid, not to a tile, so the reload does not move
    /// or close it. Like the other edits it is refused in reader mode and while a section card is
    /// open (<see cref="OpenCardMessages.WhyRefused"/>: the reload would discard the card). Both sections are read
    /// afresh from the database, so the write never puts back an older copy of either.
    /// </summary>
    /// <param name="item">The row that was ticked or unticked; its <see cref="ContextMenuItemVm.IsChecked"/> is the new state.</param>
    [RelayCommand]
    private void ToggleOverlap(ContextMenuItemVm? item)
    {
        if (_section is null || item is null) return;
        if (!_lockService.IsWriter)
        {
            item.IsChecked = !item.IsChecked;
            return;
        }

        var refusal = OpenCardMessages.WhyRefused(_cardState);
        if (refusal is not null)
        {
            item.IsChecked = !item.IsChecked;
            RefusalMessage = refusal;
            ActiveSubPanel = TileSubPanel.None;
            return;
        }

        var me = _sectionRepo.GetById(_section.Id);
        var other = _sectionRepo.GetById(item.Id);
        if (me is null || other is null || me.SemesterId != other.SemesterId)
        {
            IsOpen = false;
            return;
        }

        bool permitted = item.IsChecked;
        OverlapPermits.Set(me, other, permitted);
        string? Code(string? courseId) => courseId is null ? null : _picture?.Inputs?.CourseCode(courseId);
        var otherHeading = SectionListItemViewModel.BuildHeading(Code(other.CourseId), other.SectionCode);
        _history.RecordOrRun(HistoryText.PermitOverlap(DetailHeading, otherHeading, permitted), () =>
        {
            _sectionRepo.Update(me);
            _sectionRepo.Update(other);
        });
        _section = me;
        _onSaved(me.Id);
    }

    [RelayCommand(CanExecute = nameof(CanConfirm))]
    private void Confirm()
    {
        if (_section is null) return;

        // A card may have been opened since Load; saving now would reload the list and discard it.
        var refusal = OpenCardMessages.WhyRefused(_cardState);
        if (refusal is not null)
        {
            RefusalMessage = refusal;
            ActiveSubPanel = TileSubPanel.None;
            return;
        }

        switch (ActiveSubPanel)
        {
            case TileSubPanel.Instructors:
                // The list is rebuilt, so each assignment that already existed must keep both its
                // workload and its unknown JSON fields (PersistedRecord.ExtensionData); only a
                // newly ticked instructor starts fresh (workload 1, no unknown fields).
                var existingAssignments = _section.InstructorAssignments
                    .ToDictionary(a => a.InstructorId);
                _section.InstructorAssignments = Instructors
                    .Where(i => i.IsChecked)
                    .Select(i =>
                    {
                        existingAssignments.TryGetValue(i.Id, out var original);
                        return new InstructorAssignment
                        {
                            InstructorId = i.Id,
                            Workload     = original?.Workload ?? 1m
                        }.WithExtensionDataFrom(original);
                    })
                    .ToList();
                break;

            case TileSubPanel.Room:
                var meeting = FindMeeting(_section, _meetingIndex, _meetingDay, _meetingStart);
                if (meeting is not null)
                    meeting.RoomId = string.IsNullOrEmpty(SelectedRoom?.Id) ? null : SelectedRoom.Id;
                break;

            case TileSubPanel.Tags:
                _section.TagIds = Tags.Where(t => t.IsChecked).Select(t => t.Id).ToList();
                break;

            case TileSubPanel.Flag:
                _section.Flag = SelectedFlag?.Value ?? SectionFlag.None;
                break;

            default:
                return;
        }

        // DetailHeading is the course code and section code the grid passed to Load (the label's heading).
        var section = _section;
        var heading = DetailHeading;
        var label = ActiveSubPanel switch
        {
            TileSubPanel.Instructors => HistoryText.ChangeInstructors(heading),
            TileSubPanel.Room => HistoryText.ChangeRoom(heading),
            TileSubPanel.Tags => HistoryText.ChangeTags(heading),
            _ => HistoryText.ChangeFlag(heading),
        };
        _history.RecordOrRun(label, () => _sectionRepo.Update(section));
        _onSaved(section.Id);
        IsOpen = false;
    }

    [RelayCommand]
    private void Cancel() => IsOpen = false;

    /// <summary>
    /// True while an access watch is open and covers the right-clicked section: the menu offers to pin it in the
    /// watch's slates (or unpin it). Set on <see cref="Load"/>.
    /// </summary>
    [ObservableProperty] private bool _hasPinItem;

    /// <summary>"Pin in slates for Chem Y2", or "Unpin" when the section is already pinned. Set on <see cref="Load"/>.</summary>
    [ObservableProperty] private string _pinItemText = string.Empty;

    /// <summary>Pins the right-clicked section in the open watch's slates, or unpins it, and closes the menu.</summary>
    [RelayCommand]
    private void TogglePin()
    {
        if (_section is null || _picture is null) return;
        _picture.TogglePin(_section.Id);
        IsOpen = false;
    }

    /// <summary>
    /// True while the menu offers to keep the right-clicked section in place (no-full-slate suggestions won't move
    /// it) or to let it move again (<see cref="AccessPicture.OffersKeepInPlace"/>). Set on <see cref="Load"/>.
    /// </summary>
    [ObservableProperty] private bool _hasKeepItem;

    /// <summary>The menu item that adds the section's tags to the grid's filter.</summary>
    // approved wording (Greg, 2026-11-27)
    public const string ShowSameTagsText = "Show sections with the same tags";

    /// <summary>The item's hover while the section has no tags (the item is disabled then).</summary>
    // approved wording (Greg, 2026-11-27)
    public const string NoTagsTip = "This section has no tags.";

    /// <summary>The item's text, for binding.</summary>
    public string ShowSameTagsItemText => ShowSameTagsText;

    /// <summary>The item's hover: <see cref="NoTagsTip"/> while the section has no tags, else none.</summary>
    public string? ShowSameTagsTip => CanShowSameTags() ? null : NoTagsTip;

    /// <summary>Whether the right-clicked section carries any tag.</summary>
    private bool CanShowSameTags() => _section is { TagIds.Count: > 0 };

    /// <summary>
    /// Adds the right-clicked section's tags to the grid's Tags filter, keeping the tags already ticked (an open watch
    /// is a tag), and closes the menu (<see cref="GridFilterViewModel.ShowSectionsWithTags"/>). Day to day, the sections
    /// sharing a tag with the one being moved are the ones the move can affect; with a watch open, the other watches it
    /// belongs to come into view with their marks. Not gated by the write lock or an open card: it only filters.
    /// </summary>
    [RelayCommand(CanExecute = nameof(CanShowSameTags))]
    private void ShowSameTags()
    {
        if (_section is null) return;
        _showSectionsWithTags?.Invoke(_section.TagIds.ToList());
        IsOpen = false;
    }

    /// <summary>
    /// Whether the menu offers "I need to move this" (Access guidance route): the menu was opened on a meeting tile
    /// whose index still names that meeting, we hold the write lock (a route's drops are saves), and the section is in a
    /// semester with at least one watch. Set on <see cref="Load"/>.
    /// </summary>
    [ObservableProperty] private bool _hasRouteItem;

    /// <summary>Sets <see cref="HasRouteItem"/> from the loaded section and the clicked meeting.</summary>
    private void RefreshRouteState()
    {
        bool onMeeting = _section is not null && _meetingIndex >= 0 && _meetingIndex < _section.Schedule.Count
            && _section.Schedule[_meetingIndex].Day == _meetingDay && _section.Schedule[_meetingIndex].StartMinutes == _meetingStart;
        HasRouteItem = onMeeting && _lockService.IsWriter && _routeOffered?.Invoke(_section!.Id) == true;
    }

    /// <summary>Starts an "I need to move this" route for the right-clicked meeting and closes the menu. Never saves anything.</summary>
    [RelayCommand]
    private void StartRoute()
    {
        if (_section is null || _meetingIndex < 0) return;
        _startRoute?.Invoke(_section.Id, _meetingIndex);
        IsOpen = false;
    }

    /// <summary>"Don't suggest moving this", or "Suggest moving this again" when it is kept. Set on <see cref="Load"/>.</summary>
    [ObservableProperty] private string _keepItemText = string.Empty;

    /// <summary>Keeps the right-clicked section in place, or lets it move again, and closes the menu. Never saved.</summary>
    [RelayCommand]
    private void ToggleKeepInPlace()
    {
        if (_section is null || _picture is null) return;
        _picture.ToggleKeptInPlace(_section.Id);
        IsOpen = false;
    }

    /// <summary>
    /// Sets <see cref="HasPinItem"/>, <see cref="PinItemText"/>, <see cref="HasKeepItem"/> and
    /// <see cref="KeepItemText"/> from the open watch and the loaded section.
    /// </summary>
    private void RefreshPinState()
    {
        bool offer = _picture is { IsOpen: true } && _section is not null && _picture.Covers(_section.Id);
        HasPinItem = offer;
        PinItemText = !offer ? string.Empty
            : _picture!.IsPinned(_section!.Id) ? AccessText.UnpinText : AccessText.PinInSlatesText(_picture.Name);
        HasKeepItem = _picture is not null && _section is not null && _picture.OffersKeepInPlace(_section.Id);
        KeepItemText = !HasKeepItem ? string.Empty
            : _picture!.KeptInPlace.Contains(_section!.Id) ? AccessText.LetMoveText : AccessText.KeepInPlaceText;
    }

    /// <summary>Refreshes <see cref="MarkItemText"/> and <see cref="HasAnyMarks"/> from the marks and the loaded section.</summary>
    private void RefreshMarkState()
    {
        MarkItemText = _section is not null && _marks.IsMarked(_section.Id) ? UnmarkText : MarkText;
        HasAnyMarks  = _marks.HasAny;
    }

    /// <summary>
    /// Marks the loaded section, or unmarks it if it is marked, then closes the menu. Never gated by the write lock or
    /// an open card (marks are not saved). Does nothing when no section is loaded.
    /// </summary>
    [RelayCommand]
    private void ToggleMark()
    {
        if (_section is null) return;
        _marks.Toggle(_section.Id);
        RefreshMarkState();
        IsOpen = false;
    }

    /// <summary>Unmarks every section, then closes the menu. Does nothing when no section is loaded.</summary>
    [RelayCommand]
    private void ClearMarks()
    {
        if (_section is null) return;
        _marks.Clear();
        RefreshMarkState();
        IsOpen = false;
    }
}
