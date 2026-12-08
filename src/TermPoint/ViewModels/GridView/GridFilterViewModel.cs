using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TermPoint.Models;
using TermPoint.Services;
using TermPoint.Services.Access;
using System.Collections.ObjectModel;
using System.ComponentModel;

namespace TermPoint.ViewModels.GridView;

/// <summary>
/// Holds all filter state for the Schedule Grid.
/// Option lists are rebuilt by PopulateOptions() on each Reload().
/// FilterChanged fires whenever any item's IsSelected toggles.
/// </summary>
public partial class GridFilterViewModel : ViewModelBase
{
    // ── Sentinel IDs for "no value assigned" filter options ───────────────────
    //
    // The instructor filter has two sentinel items at the top of its listbox:
    //   • "Show Unstaffed"      — shows ONLY sections with no instructor assignment.
    //   • "Emphasize Unstaffed" — shows ALL sections, but staffed ones receive a
    //                             strikethrough in the Schedule Grid to de-emphasise them.
    //
    // The room filter has one sentinel:
    //   • "Unroomed" — shows only meetings with no room assigned.
    //
    // All sentinels are implemented as regular FilterItemViewModels with sentinel ID
    // strings so they flow through the standard IsSelected/FilterChanged machinery.
    // ScheduleGridViewModel strips these IDs from the selected-ID sets before applying
    // predicates, converting them to separate boolean flags instead.
    //
    // Mutual exclusion rules for instructors:
    //   - "Show Unstaffed" selected   → "Emphasize Unstaffed" and all named items disabled.
    //   - "Emphasize Unstaffed" selected → "Show Unstaffed" and all named items disabled.
    //   - Any named instructor selected  → both sentinels disabled.
    //   - Nothing selected               → everything enabled.
    // Enforcement is in RefreshInstructorMutualExclusion / RefreshRoomMutualExclusion.

    public const string NotStaffedId         = "__not_staffed__";
    public const string EmphasizeUnstaffedId = "__emphasize_unstaffed__";
    public const string UnroomedId           = "__unroomed__";

    // Live references to the current sentinel items, held so their IsSelected state
    // can be preserved across PopulateOptions() rebuilds and so mutual-exclusion
    // logic can address them directly without searching the collection each time.
    private FilterItemViewModel? _notStaffedItem;
    private FilterItemViewModel? _emphasizeUnstaffedItem;
    private FilterItemViewModel? _unroomedItem;

    /// <summary>Cached from the most recent PopulateOptions call; used by <see cref="ResortInstructors"/>.</summary>
    private IReadOnlyDictionary<string, Instructor>? _instructorLookup;

    // ── Option lists (one per filter dimension) ──────────────────────────────

    // Instructors and Rooms always contain their sentinel at index 0, followed by
    // named items. NamedInstructors / NamedRooms are mirror collections of the
    // same objects but without the sentinel; they are kept in sync by PopulateOptions()
    // and are used by the overlay listboxes, where the sentinel has no meaning.
    public ObservableCollection<FilterItemViewModel> Instructors      { get; } = new();
    public ObservableCollection<FilterItemViewModel> Rooms            { get; } = new();
    public ObservableCollection<FilterItemViewModel> NamedInstructors { get; } = new();
    public ObservableCollection<FilterItemViewModel> NamedRooms       { get; } = new();
    public ObservableCollection<FilterItemViewModel> Subjects     { get; } = new();
    public ObservableCollection<FilterItemViewModel> Campuses     { get; } = new();
    public ObservableCollection<FilterItemViewModel> SectionTypes { get; } = new();

    /// <summary>
    /// The delivery types (how a section is taught) offered by the filter. Like <see cref="SectionTypes"/>,
    /// there is no "none" entry: a section with no delivery type is simply hidden while one is ticked.
    /// </summary>
    public ObservableCollection<FilterItemViewModel> DeliveryTypes { get; } = new();
    public ObservableCollection<FilterItemViewModel> Tags         { get; } = new();
    public ObservableCollection<FilterItemViewModel> MeetingTypes { get; } = new();
    public ObservableCollection<FilterItemViewModel> Levels       { get; } = new();
    public ObservableCollection<FilterItemViewModel> Courses      { get; } = new();

    // ── Derived selected-ID sets (computed on demand) ─────────────────────────

    public HashSet<string> SelectedInstructorIds  => SelectedIds(Instructors);
    public HashSet<string> SelectedRoomIds        => SelectedIds(Rooms);
    public HashSet<string> SelectedSubjectIds     => SelectedIds(Subjects);
    public HashSet<string> SelectedCampusIds      => SelectedIds(Campuses);
    public HashSet<string> SelectedSectionTypeIds => SelectedIds(SectionTypes);

    /// <summary>The ids of the ticked delivery types; empty when the dimension is inactive.</summary>
    public HashSet<string> SelectedDeliveryTypeIds => SelectedIds(DeliveryTypes);
    public HashSet<string> SelectedTagIds         => SelectedIds(Tags);

    /// <summary>The ticked tags as (ID, name), in the order the filter lists them (for the multi-tag mark's hover).</summary>
    public IReadOnlyList<(string Id, string Name)> TickedTagsInOrder =>
        Tags.Where(t => t.IsSelected).Select(t => (t.Id, t.Name)).ToList();

    public HashSet<string> SelectedMeetingTypeIds => SelectedIds(MeetingTypes);
    public HashSet<string> SelectedLevelIds       => SelectedIds(Levels);
    public HashSet<string> SelectedCourseIds      => SelectedIds(Courses);

    private static HashSet<string> SelectedIds(IEnumerable<FilterItemViewModel> items)
        => items.Where(i => i.IsSelected).Select(i => i.Id).ToHashSet();

    // ── Meeting visibility toggle ─────────────────────────────────────────────

    /// <summary>
    /// When true, meeting blocks from <see cref="MeetingStore"/> are rendered on the
    /// schedule grid alongside section blocks. Initialised from <see cref="AppSettings"/>
    /// so the user's last choice survives restarts. Toggling fires
    /// <see cref="FilterChanged"/> so the grid reloads immediately.
    /// </summary>
    [ObservableProperty] private bool _showMeetings = AppSettings.Current.ShowMeetingsOnGrid;

    partial void OnShowMeetingsChanged(bool value)
    {
        AppSettings.Current.ShowMeetingsOnGrid = value;
        AppSettings.Current.Save();
        FilterChanged?.Invoke();
    }

    // ── Tag logic ──────────────────────────────────────────────

    /// <summary>
    /// How the Tags filter combines the checked tags: false (the default) = a section must carry all of them; true =
    /// any one of them is enough. Not saved: each start, and each Clear, begins at "all".
    /// </summary>
    private bool _tagsMatchAny;

    /// <summary>
    /// True when the Tags filter shows sections carrying ANY of the checked tags. Bound to the "any of the checked tags"
    /// radio button in the Tags popup; like every radio pair in TermPoint, setting it acts only on <c>true</c> (the
    /// group un-checking the other button changes nothing), so the two buttons can never fight.
    /// </summary>
    public bool TagsMatchAny
    {
        get => _tagsMatchAny;
        set { if (value) SetTagsMatchAny(true); }
    }

    /// <summary>
    /// True when the Tags filter shows only sections carrying ALL of the checked tags (the default). Bound to the
    /// "all of the checked tags" radio button; acts only on <c>true</c>, as <see cref="TagsMatchAny"/>.
    /// </summary>
    public bool TagsMatchAll
    {
        get => !_tagsMatchAny;
        set { if (value) SetTagsMatchAny(false); }
    }

    /// <summary>
    /// Changes the tag logic and, when it really changed, updates both radio buttons, the summary, the grid
    /// (<see cref="FilterChanged"/>) and the Tags toggle's label (<see cref="HeadersChanged"/>).
    /// </summary>
    /// <param name="any">True for "any of the checked tags", false for "all".</param>
    private void SetTagsMatchAny(bool any)
    {
        if (_tagsMatchAny == any) return;
        _tagsMatchAny = any;
        OnPropertyChanged(nameof(TagsMatchAny));
        OnPropertyChanged(nameof(TagsMatchAll));
        RefreshDerived();
        FilterChanged?.Invoke();
        HeadersChanged?.Invoke();
    }

    // ── Active state ──────────────────────────────────────────────────────────

    [ObservableProperty] private bool _isActive;
    [ObservableProperty] private string _activeSummary = string.Empty;

    /// <summary>
    /// <see cref="ActiveSummary"/> in pieces, for the "Filtered by:" header: the tag of the open access watch is a
    /// piece of its own that carries the eye, so the header shows which ticked tag is the watch (Greg, 2026-12-01).
    /// Empty when no regular filter is active.
    /// </summary>
    [ObservableProperty] private IReadOnlyList<FilterSummaryPiece> _summaryPieces = [];

    /// <summary>
    /// The tag of the open access watch, or null. Set by <see cref="AccessWatchFilter"/>; only marks the tag in
    /// <see cref="SummaryPieces"/>, it filters nothing.
    /// </summary>
    [ObservableProperty] private string? _watchedTagId;

    partial void OnWatchedTagIdChanged(string? value) => RefreshDerived();

    /// <summary>
    /// True when one or more non-overlay filter dimensions are active (i.e. at least one
    /// checkbox is checked in Instructors, Rooms, Subjects, etc.).  Distinct from
    /// <see cref="IsActive"/>, which is also true when only an overlay is active.
    /// Used by <see cref="ScheduleGridViewModel"/> to decide whether to push a
    /// filtered-section-ID set to <see cref="SectionStore"/> for section-list highlighting.
    /// </summary>
    [ObservableProperty] private bool _hasRegularFilter;

    // ── Overlay state ─────────────────────────────────────────────────────────

    [ObservableProperty] private string? _overlayType = null;      // "Instructor", "Room", "Tag", or null
    [ObservableProperty] private string? _selectedOverlayId = null;
    [ObservableProperty] private string _overlaySummary = string.Empty;

    public bool HasOverlay => OverlayType is not null && !string.IsNullOrEmpty(SelectedOverlayId);

    /// <summary>Fired whenever any filter selection changes. Wired to ScheduleGridViewModel.Reload.</summary>
    public event Action? FilterChanged;

    /// <summary>
    /// Fired whenever the filter header display state changes — i.e. when any item's
    /// IsSelected toggles, when overlay state changes, or when PopulateOptions rebuilds
    /// the option lists. The view subscribes to this to update header labels and colours
    /// without needing to watch all individual collection items itself.
    /// </summary>
    public event Action? HeadersChanged;

    // ── Overlay commands ──────────────────────────────────────────────────────

    [RelayCommand]
    public void SetInstructorOverlay(string? instructorId)
    {
        // Toggle off if the same item is already the active overlay
        if (!string.IsNullOrEmpty(instructorId) && OverlayType == "Instructor" && SelectedOverlayId == instructorId)
            ClearOverlayCore();
        else
        {
            ClearOverlayCore();
            if (!string.IsNullOrEmpty(instructorId))
            {
                OverlayType = "Instructor";
                SelectedOverlayId = instructorId;
            }
        }
        RefreshOverlaySummary();
        RefreshOverlayActiveStates();
        RefreshDerived();
        FilterChanged?.Invoke();
        HeadersChanged?.Invoke();
    }

    [RelayCommand]
    public void SetRoomOverlay(string? roomId)
    {
        if (!string.IsNullOrEmpty(roomId) && OverlayType == "Room" && SelectedOverlayId == roomId)
            ClearOverlayCore();
        else
        {
            ClearOverlayCore();
            if (!string.IsNullOrEmpty(roomId))
            {
                OverlayType = "Room";
                SelectedOverlayId = roomId;
            }
        }
        RefreshOverlaySummary();
        RefreshOverlayActiveStates();
        RefreshDerived();
        FilterChanged?.Invoke();
        HeadersChanged?.Invoke();
    }

    [RelayCommand]
    public void SetTagOverlay(string? tagId)
    {
        if (!string.IsNullOrEmpty(tagId) && OverlayType == "Tag" && SelectedOverlayId == tagId)
            ClearOverlayCore();
        else
        {
            ClearOverlayCore();
            if (!string.IsNullOrEmpty(tagId))
            {
                OverlayType = "Tag";
                SelectedOverlayId = tagId;
            }
        }
        RefreshOverlaySummary();
        RefreshOverlayActiveStates();
        RefreshDerived();
        FilterChanged?.Invoke();
        HeadersChanged?.Invoke();
    }

    [RelayCommand]
    public void ClearOverlay()
    {
        ClearOverlayCore();
        RefreshOverlaySummary();
        RefreshOverlayActiveStates();
        RefreshDerived();
        FilterChanged?.Invoke();
        HeadersChanged?.Invoke();
    }

    private void ClearOverlayCore()
    {
        OverlayType = null;
        SelectedOverlayId = null;
    }

    /// <summary>
    /// Whether the item the active overlay names (an instructor, room or tag) is still one of the options offered
    /// in its list. Used after the lists are rebuilt to drop an overlay whose target has left its list.
    /// </summary>
    /// <returns>True when the overlay's target is still listed (or the overlay type is not one this class lists).</returns>
    private bool OverlayTargetIsOffered() => OverlayType switch
    {
        "Instructor" => Instructors.Any(i => !i.IsSentinel && i.Id == SelectedOverlayId),
        "Room"       => Rooms.Any(r => !r.IsSentinel && r.Id == SelectedOverlayId),
        "Tag"        => Tags.Any(t => t.Id == SelectedOverlayId),
        _            => true,
    };

    private void RefreshOverlaySummary()
    {
        if (!HasOverlay)
        {
            OverlaySummary = string.Empty;
            return;
        }

        // Resolve ID to name using the relevant collection
        string? name = null;
        if (OverlayType == "Instructor")
            name = Instructors.FirstOrDefault(i => i.Id == SelectedOverlayId)?.Name;
        else if (OverlayType == "Room")
            name = Rooms.FirstOrDefault(r => r.Id == SelectedOverlayId)?.Name;
        else if (OverlayType == "Tag")
            name = Tags.FirstOrDefault(t => t.Id == SelectedOverlayId)?.Name;

        if (name is null)
            OverlaySummary = string.Empty;
        else
            OverlaySummary = $"Overlay: {OverlayType} {name}";
    }

    /// <summary>
    /// Updates the IsOverlayActive flag on each item in Instructors, Rooms, and Tags
    /// to reflect the current overlay state. Called after any overlay change or rebuild.
    /// </summary>
    private void RefreshOverlayActiveStates()
    {
        foreach (var item in Instructors)
            item.IsOverlayActive = OverlayType == "Instructor" && item.Id == SelectedOverlayId;
        foreach (var item in Rooms)
            item.IsOverlayActive = OverlayType == "Room" && item.Id == SelectedOverlayId;
        foreach (var item in Tags)
            item.IsOverlayActive = OverlayType == "Tag" && item.Id == SelectedOverlayId;
    }

    // ── Access watches (the eye on a tag) ─────────────────────────────────────

    /// <summary>The approved text of the note shown above the Tags list when the user came to add a watch.</summary>
    // approved wording (Greg, 2026-11-24)
    public const string WatchNote =
        "An access watch is a tag watched for student access, to ensure that students can register in a full slate of sections " +
        "without time conflicts. If your tag describes courses (or specific sections) you wish students to take together, " +
        "you can enable the watch by clicking the eye.";

    /// <summary>
    /// Turns a tag's watch on or off. Set once by the main window view model; null in tests that do not exercise
    /// the eye, in which case <see cref="CanEditWatches"/> stays false.
    /// </summary>
    public AccessWatchToggler? WatchToggler { get; set; }

    /// <summary>
    /// The access setup (wizard requests and the set-up mark). Set once by the main window view model; when null
    /// (tests that do not exercise the wizard) a watch is turned on without asking.
    /// </summary>
    public AccessSetupService? SetupService { get; set; }

    /// <summary>
    /// Whether the Tags popup is open. The view binds the Tags toggle's IsChecked to it two-way, so code can open
    /// the popup (<see cref="OpenTagsForWatch"/>). Opening re-reads <see cref="CanEditWatches"/>; closing hides the note.
    /// </summary>
    [ObservableProperty] private bool _isTagsPopupOpen;

    /// <summary>Whether the explanatory note (<see cref="WatchNoteText"/>) is showing above the Tags list.</summary>
    [ObservableProperty] private bool _showWatchNote;

    /// <summary>
    /// Whether the eyes are clickable: this computer holds the write lock. Re-read each time the popup opens and
    /// each time the option lists are rebuilt.
    /// </summary>
    [ObservableProperty] private bool _canEditWatches;

    /// <summary>The note's text: <see cref="WatchNote"/>.</summary>
    public string WatchNoteText => WatchNote;

    partial void OnIsTagsPopupOpenChanged(bool value)
    {
        if (value) CanEditWatches = WatchToggler?.CanToggle ?? false;
        else ShowWatchNote = false;
    }

    /// <summary>Opens the Tags popup with the note on top: where "Add a watch" sends the user.</summary>
    public void OpenTagsForWatch()
    {
        ShowWatchNote = true;
        if (IsTagsPopupOpen) CanEditWatches = WatchToggler?.CanToggle ?? false;
        IsTagsPopupOpen = true;
    }

    /// <summary>
    /// Turns the watch on a tag on or off (the eye). Does nothing when there is no toggler or this computer cannot
    /// save. The toggler saves the tag and tells the grid its content changed; the grid's reload rebuilds the
    /// option lists from the saved tags and keeps every tick (<see cref="RebuildList"/>), so the item is also
    /// flipped here for the moments before that reload reaches it.
    /// </summary>
    /// <param name="item">The tag's item in <see cref="Tags"/>.</param>
    [RelayCommand]
    private void ToggleTagWatch(FilterItemViewModel? item)
    {
        if (item is null || WatchToggler is not { CanToggle: true } toggler) return;
        bool target = !item.IsWatched;
        // The first watch before the access setup (revision 8f): the wizard opens first, and the watch is made only
        // when it finishes. Cancelling makes no watch.
        if (target && SetupService is { IsSetUp: false, CanSave: true } setup)
        {
            setup.RequestSetupWizard(() =>
            {
                toggler.SetWatched(item.Id, true);
                item.IsWatched = true;
            });
            return;
        }
        toggler.SetWatched(item.Id, target);
        item.IsWatched = target;
    }

    // ── Populate ──────────────────────────────────────────────────────────────

    /// <summary>
    /// Rebuilds option lists from the full set of available entities, regardless of
    /// which are currently used by sections in the loaded semester(s).
    /// Preserves IsSelected state for items that still exist (matched by Id).
    /// Should be called at the start of ScheduleGridViewModel.Reload(), BEFORE
    /// the filter change event is subscribed for this cycle.
    /// </summary>
    public void PopulateOptions(
        IReadOnlyDictionary<string, Instructor> instructorLookup,
        IReadOnlyDictionary<string, Room>       roomLookup,
        IReadOnlyDictionary<string, Subject>    subjectLookup,
        IReadOnlyDictionary<string, Campus> campusLookup,
        IReadOnlyDictionary<string, SchedulingEnvironmentValue> sectionTypeLookup,
        IReadOnlyDictionary<string, SchedulingEnvironmentValue> tagLookup,
        IReadOnlyDictionary<string, SchedulingEnvironmentValue> meetingTypeLookup,
        IReadOnlyDictionary<string, string> levelLookup,
        IReadOnlyDictionary<string, Course> courseLookup,
        IReadOnlyDictionary<string, SchedulingEnvironmentValue>? deliveryTypeLookup = null)
    {
        // Instructors: the caller passes only active instructors so deactivated ones
        // never appear as filter or overlay choices. The full instructor set (including
        // inactive) is kept in GridLookups.Instructors for grid tile display.
        RebuildInstructorList(Instructors, instructorLookup);
        // Insert in reverse order: Emphasize Unstaffed goes in first (lands at [0]),
        // then Unstaffed is inserted at [0], pushing Emphasize to [1].
        // Final layout: [0]=Unstaffed, [1]=Unstaffed (Emphasize), [2..]=named instructors.
        InsertSentinelItem(Instructors, ref _emphasizeUnstaffedItem, EmphasizeUnstaffedId, "Unstaffed (Emphasize)");
        InsertSentinelItem(Instructors, ref _notStaffedItem,         NotStaffedId,         "Unstaffed (Isolate)");

        // All rooms, subjects, campuses, section types, tags, and meeting types are shown
        // in full — not filtered to only those present in the current semester's sections.
        // This lets users filter by values that exist in the system even if no section
        // currently uses them, avoiding the "where did my tag go?" confusion.
        RebuildList(Rooms,        roomLookup.Keys,
            id => roomLookup.TryGetValue(id, out var v)
                  ? (string.IsNullOrWhiteSpace(v.Building) ? v.RoomNumber : $"{v.Building} {v.RoomNumber}")
                  : null);
        InsertSentinelItem(Rooms, ref _unroomedItem, UnroomedId, "Unroomed");

        // Keep named-only mirrors in sync (same objects, no sentinels).
        // Use IsSentinel rather than Skip() so the count of sentinels can change without
        // breaking this line.
        SyncCollection(NamedInstructors, Instructors.Where(i => !i.IsSentinel));
        SyncCollection(NamedRooms,       Rooms.Skip(1));

        RebuildList(Subjects,     subjectLookup.Keys,
            id => subjectLookup.TryGetValue(id, out var v) ? v.Name : null);
        RebuildList(Campuses,     campusLookup.Keys,
            id => campusLookup.TryGetValue(id, out var v) ? v.Name : null);
        RebuildList(SectionTypes, sectionTypeLookup.Keys,
            id => sectionTypeLookup.TryGetValue(id, out var v) ? v.Name : null);
        RebuildList(DeliveryTypes, (deliveryTypeLookup ?? new Dictionary<string, SchedulingEnvironmentValue>()).Keys,
            id => deliveryTypeLookup is not null && deliveryTypeLookup.TryGetValue(id, out var v) ? v.Name : null);
        // Tags follow the order set in the Tags list, as the section's right-click tag menu does (Greg, 2026-12-02).
        RebuildList(Tags,         tagLookup.Keys,
            id => tagLookup.TryGetValue(id, out var v) ? v.Name : null,
            id => tagLookup.TryGetValue(id, out var v) ? v.SortOrder : int.MaxValue);
        foreach (var tag in Tags)
            tag.IsWatched = tagLookup.TryGetValue(tag.Id, out var tv) && tv.IsAccessWatch;
        CanEditWatches = WatchToggler?.CanToggle ?? false;
        RebuildList(MeetingTypes, meetingTypeLookup.Keys,
            id => meetingTypeLookup.TryGetValue(id, out var v) ? v.Name : null);
        // Levels always show the full fixed set of level bands (0, 100, … 900).
        RebuildList(Levels,       levelLookup.Keys,
            id => levelLookup.TryGetValue(id, out var v) ? v : id);
        // Courses: all courses in the system, sorted by calendar code (e.g. "HIST101").
        RebuildList(Courses, courseLookup.Keys,
            id => courseLookup.TryGetValue(id, out var v) ? v.CalendarCode : null);

        // An overlay whose instructor, room or tag is no longer offered is dropped, like a filter tick on an item
        // that left its list (an instructor outside the newly chosen subjects, or one deactivated).
        // Otherwise the overlay would keep drawing while its "Overlay: …" summary went blank and the item it names
        // could no longer be clicked to turn it off.
        if (HasOverlay && !OverlayTargetIsOffered()) ClearOverlayCore();

        RefreshInstructorMutualExclusion();
        RefreshRoomMutualExclusion();
        RefreshDerived();
        RefreshOverlaySummary();
        RefreshOverlayActiveStates();  // Restore IsOverlayActive flags after collection rebuild
        ClearTagsCommand.NotifyCanExecuteChanged();  // a tag that left the list may have been the only ticked one
        HeadersChanged?.Invoke();      // Notify view to redraw all filter and overlay headers
    }

    /// <summary>
    /// Rebuilds one option list, preserving selected state for items that still exist.
    /// </summary>
    /// <param name="list">The option list to rebuild.</param>
    /// <param name="usedIds">The ids to list.</param>
    /// <param name="nameResolver">An id's display name; null drops the id.</param>
    /// <param name="sortOrder">An id's configured position, listed first and ties broken by name; null lists by name alone.</param>
    private void RebuildList(
        ObservableCollection<FilterItemViewModel> list,
        IEnumerable<string> usedIds,
        Func<string, string?> nameResolver,
        Func<string, int>? sortOrder = null)
    {
        // Snapshot currently selected IDs so we can restore after rebuild
        var previouslySelected = list.Where(i => i.IsSelected).Select(i => i.Id).ToHashSet();

        // Unsubscribe all existing items
        foreach (var item in list)
            item.PropertyChanged -= OnItemPropertyChanged;
        list.Clear();

        var ordered = sortOrder is null
            ? usedIds.OrderBy(id => nameResolver(id) ?? id)
            : usedIds.OrderBy(sortOrder).ThenBy(id => nameResolver(id) ?? id, StringComparer.OrdinalIgnoreCase);
        foreach (var id in ordered)
        {
            var name = nameResolver(id);
            if (name is null) continue;
            var item = new FilterItemViewModel(id, name)
            {
                IsSelected = previouslySelected.Contains(id)
            };
            item.PropertyChanged += OnItemPropertyChanged;
            list.Add(item);
        }
    }

    /// <summary>
    /// Rebuilds the instructor filter list, sorted by the user's
    /// <see cref="AppSettings.InstructorSortMode"/> preference.
    /// </summary>
    private void RebuildInstructorList(
        ObservableCollection<FilterItemViewModel> list,
        IReadOnlyDictionary<string, Instructor> instructorLookup)
    {
        _instructorLookup = instructorLookup;
        var previouslySelected = list.Where(i => i.IsSelected).Select(i => i.Id).ToHashSet();

        foreach (var item in list)
            item.PropertyChanged -= OnItemPropertyChanged;
        list.Clear();

        foreach (var inst in SortInstructors(instructorLookup.Values))
        {
            var item = new FilterItemViewModel(inst.Id, $"{inst.FirstName} {inst.LastName}")
            {
                IsSelected = previouslySelected.Contains(inst.Id)
            };
            item.PropertyChanged += OnItemPropertyChanged;
            list.Add(item);
        }
    }

    /// <summary>
    /// Re-sorts the instructor filter and overlay lists in place to match the current
    /// <see cref="AppSettings.InstructorSortMode"/>, preserving all selections and
    /// overlay-active states. Called via <see cref="GridChangeNotifier.InstructorSortChanged"/>
    /// when the user changes the sort mode in the instructor management flyout.
    /// </summary>
    public void ResortInstructors()
    {
        if (_instructorLookup is null) return;

        // Build the desired ID order from the cached lookup.
        var sortedIds = SortInstructors(_instructorLookup.Values)
            .Select(i => i.Id)
            .ToList();
        var idToPosition = new Dictionary<string, int>(sortedIds.Count);
        for (int i = 0; i < sortedIds.Count; i++)
            idToPosition[sortedIds[i]] = i;

        // Pull out non-sentinel items, sort them, and re-insert after sentinels.
        var named = Instructors.Where(i => !i.IsSentinel).ToList();
        named.Sort((a, b) =>
        {
            idToPosition.TryGetValue(a.Id, out var posA);
            idToPosition.TryGetValue(b.Id, out var posB);
            return posA.CompareTo(posB);
        });

        for (int i = Instructors.Count - 1; i >= 0; i--)
            if (!Instructors[i].IsSentinel) Instructors.RemoveAt(i);
        foreach (var item in named)
            Instructors.Add(item);

        SyncCollection(NamedInstructors, Instructors.Where(i => !i.IsSentinel));
    }

    /// <summary>
    /// Sorts instructors by the current <see cref="AppSettings.InstructorSortMode"/>.
    /// Shared by <see cref="RebuildInstructorList"/> (full rebuild) and
    /// <see cref="ResortInstructors"/> (in-place re-sort).
    /// </summary>
    private static IOrderedEnumerable<Instructor> SortInstructors(IEnumerable<Instructor> instructors)
    {
        return AppSettings.Current.InstructorSortMode switch
        {
            InstructorSortMode.FirstName => instructors
                .OrderBy(i => i.FirstName, StringComparer.OrdinalIgnoreCase)
                .ThenBy(i => i.LastName, StringComparer.OrdinalIgnoreCase),
            InstructorSortMode.Initials => instructors
                .OrderBy(i => i.Initials, StringComparer.OrdinalIgnoreCase)
                .ThenBy(i => i.LastName, StringComparer.OrdinalIgnoreCase)
                .ThenBy(i => i.FirstName, StringComparer.OrdinalIgnoreCase),
            InstructorSortMode.StaffType => instructors
                .OrderBy(i => i.StaffTypeName ?? "", StringComparer.OrdinalIgnoreCase)
                .ThenBy(i => i.LastName, StringComparer.OrdinalIgnoreCase)
                .ThenBy(i => i.FirstName, StringComparer.OrdinalIgnoreCase),
            _ => instructors
                .OrderBy(i => i.LastName, StringComparer.OrdinalIgnoreCase)
                .ThenBy(i => i.FirstName, StringComparer.OrdinalIgnoreCase),
        };
    }

    /// <summary>
    /// Inserts a sentinel item (e.g. "Not staffed") at index 0 of <paramref name="list"/>.
    /// Called immediately after RebuildList() for the Instructor and Room dimensions.
    ///
    /// Why called after, not before: RebuildList() clears the list and rebuilds it from
    /// scratch. If the sentinel were already in the list, RebuildList() would unsubscribe
    /// and remove it along with the named items. Inserting afterwards also guarantees
    /// index 0 is always the sentinel regardless of alphabetical ordering of named items.
    ///
    /// Selection state is preserved by reading it from the previous sentinel object
    /// (stored in <paramref name="sentinelField"/>) before RebuildList() discarded it.
    /// </summary>
    private void InsertSentinelItem(
        ObservableCollection<FilterItemViewModel> list,
        ref FilterItemViewModel? sentinelField,
        string sentinelId,
        string sentinelName)
    {
        bool wasSelected = sentinelField?.IsSelected ?? false;
        var sentinel = new FilterItemViewModel(sentinelId, sentinelName) { IsSelected = wasSelected, IsSentinel = true };
        sentinel.PropertyChanged += OnItemPropertyChanged;
        list.Insert(0, sentinel);
        sentinelField = sentinel;
    }

    /// <summary>
    /// Replaces <paramref name="target"/> with the items in <paramref name="source"/>.
    /// Used to keep NamedInstructors / NamedRooms in sync with Instructors.Skip(1) /
    /// Rooms.Skip(1) after each PopulateOptions() rebuild. The items are the same
    /// object references, so IsOverlayActive and IsEnabled changes propagate automatically.
    /// </summary>
    private static void SyncCollection(
        ObservableCollection<FilterItemViewModel> target,
        IEnumerable<FilterItemViewModel> source)
    {
        target.Clear();
        foreach (var item in source)
            target.Add(item);
    }

    // ── Clear ──────────────────────────────────────────────────────────────────

    /// <summary>
    /// Clears every filter selection AND the active overlay. Used when the
    /// active semester changes, so the new semester opens with a clean slate.
    /// </summary>
    [RelayCommand]
    public void ClearAll()
    {
        ClearFiltersAndOverlay(clearOverlay: true);
    }

    /// <summary>
    /// Clears every filter dimension's selections but preserves the active
    /// overlay. Bound to the "Clear" button inside the Filters group in
    /// GridFilterView.
    /// </summary>
    [RelayCommand]
    public void ClearFilters()
    {
        ClearFiltersAndOverlay(clearOverlay: false);
    }

    /// <summary>
    /// Shared core for ClearAll and ClearFilters. Suppresses FilterChanged
    /// while unchecking items so each IsSelected change does not trigger
    /// Reload() → PopulateOptions() → RebuildList(), which would clear and
    /// replace the collections while we're still iterating them.
    /// </summary>
    /// <param name="clearOverlay">When true, also clears the active overlay.</param>
    private void ClearFiltersAndOverlay(bool clearOverlay)
    {
        UncheckQuietly(AllCollections().SelectMany(c => c), clearOverlay ? ClearOverlayCore : null);

        // A clean slate includes the tag logic: back to "all of the checked tags".
        if (_tagsMatchAny)
        {
            _tagsMatchAny = false;
            OnPropertyChanged(nameof(TagsMatchAny));
            OnPropertyChanged(nameof(TagsMatchAll));
        }
        RefreshDerived();
        if (clearOverlay)
        {
            RefreshOverlaySummary();
            RefreshOverlayActiveStates();
        }
        FilterChanged?.Invoke();
        HeadersChanged?.Invoke();
    }

    /// <summary>
    /// Unticks every tag in the Tags filter, then re-runs the grid once. Bound to "Clear all tags" in the Tags popup.
    /// Keeps the all/any choice: someone clearing the tags to pick a new set usually wants the same logic.
    /// </summary>
    [RelayCommand(CanExecute = nameof(AnyTagTicked))]
    public void ClearTags()
    {
        UncheckQuietly(Tags, also: null);
        RefreshDerived();
        FilterChanged?.Invoke();
        HeadersChanged?.Invoke();
    }

    /// <summary>
    /// Adds tags to the Tags filter, keeping those already ticked, and switches it to "any of the checked tags", then
    /// re-runs the grid once. Used by the section menu's "Show sections with the same tags" (Greg, 2026-11-27): the
    /// sections that share a tag with the one being moved are the ones a move can affect, and an open watch is a tag
    /// too, so its tag stays and the others are added beside it. "Any" because adding context only means "or": under
    /// "all" a second tag would narrow the grid instead.
    /// </summary>
    /// <param name="tagIds">The tags to add; ids not in the Tags list are ignored.</param>
    public void ShowSectionsWithTags(IEnumerable<string> tagIds)
    {
        var wanted = tagIds.ToHashSet();
        var handler = FilterChanged;
        FilterChanged = null;
        try
        {
            foreach (var tag in Tags.Where(t => wanted.Contains(t.Id) && !t.IsSelected).ToList())
                tag.IsSelected = true;
        }
        finally
        {
            FilterChanged = handler;
        }
        _tagsMatchAny = true;
        OnPropertyChanged(nameof(TagsMatchAny));
        OnPropertyChanged(nameof(TagsMatchAll));
        RefreshDerived();
        ClearTagsCommand.NotifyCanExecuteChanged();
        FilterChanged?.Invoke();
        HeadersChanged?.Invoke();
    }

    /// <summary>True when at least one tag is ticked; enables "Clear all tags".</summary>
    public bool AnyTagTicked => Tags.Any(t => t.IsSelected);

    /// <summary>
    /// Unticks <paramref name="items"/> with <see cref="FilterChanged"/> suppressed, so each change does not trigger
    /// Reload() → PopulateOptions() → RebuildList(), which would replace the collections while they are being iterated.
    /// The caller raises FilterChanged once afterwards.
    /// </summary>
    /// <param name="items">The filter items to untick; snapshotted before iterating.</param>
    /// <param name="also">Optional extra work to do while FilterChanged is suppressed (clearing the overlay), or null.</param>
    private void UncheckQuietly(IEnumerable<FilterItemViewModel> items, Action? also)
    {
        var handler = FilterChanged;
        FilterChanged = null;
        try
        {
            foreach (var item in items.ToList())
                item.IsSelected = false;
            also?.Invoke();
        }
        finally
        {
            FilterChanged = handler;
        }
    }

    // ── Change tracking ───────────────────────────────────────────────────────

    private void OnItemPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(FilterItemViewModel.IsSelected)) return;
        // Re-evaluate mutual exclusion for both sentinel dimensions on every selection
        // change. The cost is a short loop over instructor/room items; acceptable given
        // typical list sizes and the correctness guarantee it provides.
        RefreshInstructorMutualExclusion();
        RefreshRoomMutualExclusion();
        RefreshDerived();
        ClearTagsCommand.NotifyCanExecuteChanged();
        FilterChanged?.Invoke();
        HeadersChanged?.Invoke();
    }

    /// <summary>
    /// Enforces mutual exclusion among the three instructor-filter groups:
    /// "Show Unstaffed", "Emphasize Unstaffed", and named instructor items.
    ///
    /// Rules:
    ///   - Either sentinel selected  → the other sentinel and all named items are disabled.
    ///   - Any named item selected   → both sentinels are disabled.
    ///   - Nothing selected          → everything is enabled.
    ///
    /// Only IsEnabled is mutated — IsSelected is never forced. The UI CheckBox binds
    /// to both IsSelected (two-way) and IsEnabled, so disabling prevents interaction
    /// without silently unchecking.
    /// </summary>
    private void RefreshInstructorMutualExclusion()
    {
        if (_notStaffedItem == null || _emphasizeUnstaffedItem == null) return;

        var namedItems         = Instructors.Where(i => !i.IsSentinel).ToList();
        bool showSelected      = _notStaffedItem.IsSelected;
        bool emphasizeSelected = _emphasizeUnstaffedItem.IsSelected;
        bool anyNamedSelected  = namedItems.Any(i => i.IsSelected);

        if (showSelected || emphasizeSelected)
        {
            // One sentinel is active: disable the other sentinel and all named items.
            _notStaffedItem.IsEnabled         = !emphasizeSelected;
            _emphasizeUnstaffedItem.IsEnabled  = !showSelected;
            foreach (var item in namedItems) item.IsEnabled = false;
        }
        else
        {
            // Neither sentinel active: disable both sentinels if a named item is selected.
            _notStaffedItem.IsEnabled         = !anyNamedSelected;
            _emphasizeUnstaffedItem.IsEnabled  = !anyNamedSelected;
            foreach (var item in namedItems) item.IsEnabled = true;
        }
    }

    /// <summary>
    /// Enforces mutual exclusion between "Unroomed" and named room items.
    /// Same logic as RefreshInstructorMutualExclusion — see that method for details.
    /// </summary>
    private void RefreshRoomMutualExclusion()
    {
        if (_unroomedItem == null) return;
        if (_unroomedItem.IsSelected)
        {
            foreach (var item in Rooms.Skip(1))
                item.IsEnabled = false;
            return;
        }
        bool anyNamedSelected = Rooms.Skip(1).Any(i => i.IsSelected);
        _unroomedItem.IsEnabled = !anyNamedSelected;
        foreach (var item in Rooms.Skip(1))
            item.IsEnabled = true;
    }

    private void RefreshDerived()
    {
        var pieces = new List<FilterSummaryPiece>();
        int parts = 0;
        AppendSummaryPart(pieces, ref parts, "Instructor",    Instructors);
        AppendSummaryPart(pieces, ref parts, "Room",          Rooms);
        AppendSummaryPart(pieces, ref parts, "Subject",       Subjects);
        AppendSummaryPart(pieces, ref parts, "Campus",        Campuses);
        AppendSummaryPart(pieces, ref parts, "Type",          SectionTypes);
        AppendSummaryPart(pieces, ref parts, "Delivery",      DeliveryTypes);
        AppendSummaryPart(pieces, ref parts, _tagsMatchAny ? "Tags (any)" : "Tags", Tags, WatchedTagId);
        AppendSummaryPart(pieces, ref parts, "Meeting Type",  MeetingTypes);
        AppendSummaryPart(pieces, ref parts, "Level",         Levels);
        AppendSummaryPart(pieces, ref parts, "Course",        Courses);

        HasRegularFilter = parts > 0;
        IsActive = HasRegularFilter || HasOverlay;
        SummaryPieces = pieces;
        ActiveSummary = parts > 0
            ? string.Concat(pieces.Select(p => p.Text))
            : "No filters active";
    }

    /// <summary>
    /// Adds one dimension's part ("Tags: A, B") to the summary pieces, after a "  ·  " separator when it is not the
    /// first. Plain text joins the previous piece; the item whose id is <paramref name="eyeId"/> gets a piece of its own
    /// with the eye.
    /// </summary>
    /// <param name="pieces">The pieces so far.</param>
    /// <param name="parts">How many parts were added so far; incremented when this one is.</param>
    /// <param name="label">The dimension's label.</param>
    /// <param name="items">The dimension's items; only the ticked ones are named.</param>
    /// <param name="eyeId">The id of the item to mark with the eye (the open access watch's tag), or null.</param>
    private static void AppendSummaryPart(
        List<FilterSummaryPiece> pieces,
        ref int parts,
        string label,
        IEnumerable<FilterItemViewModel> items,
        string? eyeId = null)
    {
        var selected = items.Where(i => i.IsSelected).ToList();
        if (selected.Count == 0) return;
        AddText(pieces, parts > 0 ? $"  ·  {label}: " : $"{label}: ");
        for (int i = 0; i < selected.Count; i++)
        {
            if (i > 0) AddText(pieces, ", ");
            if (eyeId is not null && selected[i].Id == eyeId) pieces.Add(new FilterSummaryPiece(selected[i].Name, HasEye: true));
            else AddText(pieces, selected[i].Name);
        }
        parts++;
    }

    /// <summary>Adds plain text to the summary pieces, joining the last piece unless that one carries the eye.</summary>
    /// <param name="pieces">The pieces so far.</param>
    /// <param name="text">The text.</param>
    private static void AddText(List<FilterSummaryPiece> pieces, string text)
    {
        if (pieces.Count > 0 && !pieces[^1].HasEye) pieces[^1] = pieces[^1] with { Text = pieces[^1].Text + text };
        else pieces.Add(new FilterSummaryPiece(text));
    }

    // ── Saving and setting the whole selection (an open access watch) ─────────────

    /// <summary>
    /// The filter selections as they stand: the ticked ids of every dimension, in <see cref="AllCollections"/> order,
    /// and the tag logic. The overlay is not part of it (an access watch never touches it).
    /// </summary>
    /// <returns>The selection, comparable with <see cref="FilterSelection.SameAs"/>.</returns>
    public FilterSelection CaptureSelection() =>
        new(AllCollections().Select(c => (IReadOnlySet<string>)c.Where(i => i.IsSelected).Select(i => i.Id).ToHashSet()).ToList(),
            _tagsMatchAny);

    /// <summary>
    /// A selection with only the given tags and courses ticked, the tag logic "all": what opening an access watch shows
    /// (its tag) or a course checked alone (the course).
    /// </summary>
    /// <param name="tagIds">The tags to tick.</param>
    /// <param name="courseIds">The courses to tick.</param>
    /// <returns>The selection.</returns>
    public FilterSelection SelectionOf(IEnumerable<string> tagIds, IEnumerable<string> courseIds) =>
        new(AllCollections().Select(c => (IReadOnlySet<string>)(
                ReferenceEquals(c, Tags) ? tagIds.ToHashSet()
                : ReferenceEquals(c, Courses) ? courseIds.ToHashSet()
                : new HashSet<string>())).ToList(),
            false);

    /// <summary>
    /// Sets every dimension's ticks and the tag logic to <paramref name="selection"/>, then re-runs the grid once.
    /// Ids no longer in a list are skipped. The overlay is left as it is.
    /// </summary>
    /// <param name="selection">A selection from <see cref="CaptureSelection"/> or <see cref="SelectionOf"/>.</param>
    public void ApplySelection(FilterSelection selection)
    {
        var handler = FilterChanged;
        FilterChanged = null;
        try
        {
            int i = 0;
            foreach (var collection in AllCollections().ToList())
            {
                var ids = i < selection.SelectedIds.Count ? selection.SelectedIds[i] : new HashSet<string>();
                foreach (var item in collection.ToList()) item.IsSelected = ids.Contains(item.Id);
                i++;
            }
        }
        finally
        {
            FilterChanged = handler;
        }
        if (_tagsMatchAny != selection.TagsMatchAny)
        {
            _tagsMatchAny = selection.TagsMatchAny;
            OnPropertyChanged(nameof(TagsMatchAny));
            OnPropertyChanged(nameof(TagsMatchAll));
        }
        RefreshInstructorMutualExclusion();
        RefreshRoomMutualExclusion();
        RefreshDerived();
        ClearTagsCommand.NotifyCanExecuteChanged();
        FilterChanged?.Invoke();
        HeadersChanged?.Invoke();
    }

    private IEnumerable<ObservableCollection<FilterItemViewModel>> AllCollections()
    {
        yield return Instructors;
        yield return Rooms;
        yield return Subjects;
        yield return Campuses;
        yield return SectionTypes;
        yield return DeliveryTypes;
        yield return Tags;
        yield return MeetingTypes;
        yield return Levels;
        yield return Courses;
    }
}

/// <summary>A piece of the "Filtered by:" summary (<see cref="GridFilterViewModel.SummaryPieces"/>).</summary>
/// <param name="Text">The piece's text.</param>
/// <param name="HasEye">True for the open access watch's tag, drawn with the eye before it.</param>
public sealed record FilterSummaryPiece(string Text, bool HasEye = false);
