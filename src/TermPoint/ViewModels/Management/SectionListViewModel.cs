using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TermPoint.Data.Repositories;
using TermPoint.Models;
using TermPoint.Services;
using TermPoint.Services.Access;
using TermPoint.ViewModels.Access;
using TermPoint.ViewModels.GridView;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Threading.Tasks;

namespace TermPoint.ViewModels.Management;

public partial class SectionListViewModel : ViewModelBase, IUnappliedChangesHost, ISectionCardState, IDisposable
{
    private readonly ISectionRepository _sectionRepo;
    private readonly SectionHistory? _history;
    private readonly ICourseRepository _courseRepo;
    private readonly ISubjectRepository _subjectRepo;
    private readonly IInstructorRepository _instructorRepo;
    private readonly IRoomRepository _roomRepo;
    private readonly ILegalStartTimeRepository _legalStartTimeRepo;
    private readonly ISemesterRepository _semesterRepo;
    private readonly IBlockPatternRepository _blockPatternRepo;
    private readonly ISectionCodePatternRepository _codePatternRepo;
    private readonly SemesterContext _semesterContext;
    private readonly SectionStore _sectionStore;
    private readonly ISchedulingEnvironmentRepository _propertyRepo;
    private readonly ICampusRepository _campusRepo;
    private readonly IMeetingRepository _meetingRepo;
    private readonly WriteLockService _lockService;

    /// <summary>
    /// The user's subject focus. Sections outside it get no card; the service is also told
    /// whenever an inline editor opens or closes, which is what disables every focus-changing control while
    /// an editor holds unapplied edits (rule 3). Taken as a constructor dependency so dependency injection
    /// builds it, and so subscribes its <see cref="SectionStore.SectionsChanged"/> handler, before this VM's
    /// own: the service's caches are then fresh when this VM asks <see cref="FocusService.Matches"/>.
    /// </summary>
    private readonly FocusService _focus;

    /// <summary>
    /// Subject colours (colour by subject): gives each card its heading chip colour, and raises
    /// <see cref="SubjectColorPresenter.Changed"/> when those may differ, which refreshes every card in place.
    /// Taken as a constructor dependency so it is built, and subscribes to <see cref="SectionStore.SectionsChanged"/>,
    /// before this VM: its answers are then fresh when <see cref="Reload"/> rebuilds the cards.
    /// </summary>
    private readonly SubjectColorPresenter _subjectColors;

    /// <summary>
    /// The sections marked in Schedule View (right-click, Mark Section). Their cards get the mark frame inside the
    /// selection frame (<see cref="SectionListItemViewModel.IsMarked"/>).
    /// </summary>
    private readonly SectionMarks _marks;

    /// <summary>
    /// True only while <see cref="OnStoreSelectionChanged"/> clears <see cref="SelectedItem"/> because the section
    /// the store selected has no card (it is outside the focus). Stops <see cref="OnSelectedItemChanged"/> from
    /// pushing that null back into the store.
    /// </summary>
    private bool _isClearingForMissingCard;

    /// <summary>Backing field of <see cref="IsFocusEmpty"/>; recomputed by <see cref="RefreshFocusEmptyState"/>.</summary>
    private bool _isFocusEmpty;

    /// <summary>
    /// Callback to push ghost blocks (Room Availability Browser) onto the schedule grid.
    /// Set by <see cref="MainWindowViewModel"/> after construction.
    /// </summary>
    internal Action<List<GhostBlock>?>? _setGhostBlocks;

    // ── Observable Properties ──────────────────────────────────────────────────

    /// <summary>
    /// The flat list of items shown in the Section List.
    /// Contains a mix of <see cref="SemesterBannerViewModel"/> (group headers)
    /// and <see cref="SectionListItemViewModel"/> (section cards).
    /// Banners appear only when more than one semester is loaded; in single-semester
    /// mode the list contains only section cards.
    /// </summary>
    [ObservableProperty] private ObservableCollection<ISectionListEntry> _sectionItems = new();

    /// <summary>
    /// The currently selected list entry.  May be a section card or (transiently) a banner.
    /// Use <see cref="SelectedSectionItem"/> for a cast-safe accessor that returns null for banners.
    /// </summary>
    [ObservableProperty] private ISectionListEntry? _selectedItem;

    [ObservableProperty] private SectionListItemViewModel? _expandedItem;
    [ObservableProperty] private SectionEditViewModel? _editVm;

    /// <inheritdoc/>
    public IUnappliedChanges? FindUnappliedChanges() => UnappliedChangesFinder.First(EditVm);
    [ObservableProperty] private int _selectedSortModeIndex;

    /// <summary>
    /// Whether the "Add to which semester?" inline prompt is visible.
    /// Set to true by <see cref="Add"/> in multi-semester mode; hidden after a selection
    /// or cancel.
    /// </summary>
    [ObservableProperty] private bool _isAddSemesterPromptVisible;

    /// <summary>
    /// The shared width applied to all section cards so they size uniformly to the widest
    /// card's content. Set by <c>SectionListView.UpdateColumnWidth</c> after an unconstrained
    /// layout measurement. <see cref="double.NaN"/> while unset, which allows cards to
    /// measure their natural content width during the measurement pass.
    /// </summary>
    /// defunct: The goal is size uniformity, but that wasn't functioning well. Now just setting a 
    /// minwidth on all the cards of generous width and allowing the occasional card to go over.

   // [ObservableProperty] private double _uniformCardWidth = double.NaN;

    // ── Non-Observable State ───────────────────────────────────────────────────

    private readonly IDialogService _dialog;
    private SectionSortMode _sortMode;

    /// <summary>
    /// Semester options shown in the Add prompt.  Rebuilt each time the prompt opens.
    /// </summary>
    public IReadOnlyList<SemesterPromptItem> AddSemesterOptions { get; private set; } = [];

    /// <summary>
    /// Index of the most recently selected <em>section</em> item.  Captured whenever a
    /// SectionListItemViewModel is selected so that "Add" in single-semester mode can
    /// insert after it even if the ListBox has cleared SelectedItem by the time the
    /// command runs.
    /// </summary>
    private int _lastSelectedIndex = -1;

    /// <summary>
    /// Semester IDs from the most recent <see cref="LoadCore"/> call.
    /// Compared against the incoming set to detect a semester-context change vs. a
    /// same-semester list refresh, so we only auto-collapse on a genuine semester switch.
    /// </summary>
    private HashSet<string> _loadedSemesterIds = new();

    /// <summary>
    /// Snapshot of which section IDs were collapsed immediately before the current filter
    /// was applied in <see cref="FilterPassBehavior.Expand"/> mode.  Restored when the filter
    /// is cleared so the list returns to its pre-filter state.
    /// Null when no snapshot is held (Highlight mode or no active filter).
    /// </summary>
    private HashSet<string>? _preFilterCollapsedIds;

    // ── Computed Properties ────────────────────────────────────────────────────

    /// <summary>True when an inline editor is open (Add or Edit mode).</summary>
    public bool IsEditing => EditVm is not null;

    /// <summary>
    /// The heading of the section whose card is open, or "a new section" for an unsaved new one; <c>null</c> when no
    /// card is open. Read by other features (via <see cref="ISectionCardState"/>) that must refuse to save while a
    /// card is open, because a save reloads the list and discards the open card.
    /// </summary>
    public string? OpenCardHeading
    {
        get
        {
            if (!IsEditing) return null;
            var heading = ExpandedItem?.Heading;
            return string.IsNullOrEmpty(heading) ? "a new section" : heading;
        }
    }

    /// <summary>
    /// The heading of an existing section whose open card has unapplied changes; null when no card is open, the card
    /// has no changes, or it is a new section (which has no heading yet). Read by the close question
    /// (<c>UnsavedChangesGate</c>) to name the card.
    /// </summary>
    public string? UnappliedCardHeading =>
        EditVm is { HasUnappliedChanges: true } && ExpandedItem?.Heading is { Length: > 0 } heading ? heading : null;

    /// <summary>
    /// True when the list should virtualize its cards (build only those on screen, with scroll
    /// anchoring), false for the classic panel that builds every card. The value in force is the
    /// user's <see cref="AppSettings.VirtualizeSectionList"/> preference AND the platform's
    /// <see cref="PlatformCapabilities.SupportsSectionListVirtualization"/> (so the browser demo is
    /// always false). Read directly from the settings; <c>PropertyChanged</c> is raised when the
    /// preference changes (the view binds this to <c>ListVirtualizationBehavior.IsVirtualized</c>), so
    /// the switch takes effect immediately.
    /// </summary>
    public bool IsListVirtualized =>
        ResolveIsListVirtualized(
            AppSettings.Current.VirtualizeSectionList,
            PlatformCapabilities.SupportsSectionListVirtualization);

    /// <summary>
    /// The rule behind <see cref="IsListVirtualized"/>, separated so it can be tested without a
    /// view model: the preference only counts where the platform supports virtualization.
    /// </summary>
    /// <param name="setting">The user's preference.</param>
    /// <param name="platformSupports">Whether the platform supports virtualizing the list.</param>
    /// <returns>True when both hold.</returns>
    internal static bool ResolveIsListVirtualized(bool setting, bool platformSupports) =>
        setting && platformSupports;

    /// <summary>
    /// Reacts to the two settings the section list shows live: a change of the virtualization preference is
    /// forwarded to the view, which is bound to <see cref="IsListVirtualized"/>; a change of the conflict display
    /// makes every card rebuild its property lines. Other settings are ignored.
    /// </summary>
    /// <param name="settingName">The name of the setting that changed (see <see cref="AppSettings.SettingChanged"/>).</param>
    private void OnAppSettingChanged(string settingName)
    {
        if (settingName == nameof(AppSettings.VirtualizeSectionList))
            OnPropertyChanged(nameof(IsListVirtualized));
        else if (settingName == nameof(AppSettings.SectionConflictDisplay))
            foreach (var item in SectionItems.OfType<SectionListItemViewModel>())
                item.RefreshPropertyLines();
    }

    /// <summary>
    /// Re-reads every card's subject chip colour (<see cref="SectionListItemViewModel.RefreshSubjectChip"/>), the
    /// way <see cref="OnAppSettingChanged"/> refreshes property lines: the cards stay, only the changed colours
    /// raise a property change.
    /// </summary>
    private void RefreshSubjectChips()
    {
        foreach (var item in SectionItems.OfType<SectionListItemViewModel>())
            item.RefreshSubjectChip();
    }

    /// <summary>
    /// The currently selected section item, or null if nothing is selected or a banner is selected.
    /// Safe to use without type-casting.
    /// </summary>
    public SectionListItemViewModel? SelectedSectionItem => SelectedItem as SectionListItemViewModel;

    /// <summary>The section model of the currently selected section, or null.</summary>
    public Section? SelectedSection => SelectedSectionItem?.Section;

    /// <summary>True when more than one semester is currently loaded.</summary>
    public bool IsMultiSemesterMode => _semesterContext.IsMultiSemesterMode;

    /// <summary>Expose SemesterContext for debug view access.</summary>
    public SemesterContext SemesterContext => _semesterContext;

    /// <summary>Display labels for the Sort ComboBox, ordered to match <see cref="SortModeToIndex"/>.</summary>
    public static IReadOnlyList<string> SortModeOptions { get; } =
        ["Subj/Crs", "Inst", "SecTyp"];

    /// <summary>Maps a <see cref="SectionSortMode"/> to its ComboBox index.</summary>
    private static int SortModeToIndex(SectionSortMode m) => m switch
    {
        SectionSortMode.Instructor  => 1,
        SectionSortMode.SectionType => 2,
        _                           => 0,
    };

    /// <summary>True when the current user holds the write lock; controls whether CRUD commands are enabled.</summary>
    public bool IsWriteEnabled => _lockService.IsWriter;

    /// <summary>CanExecute predicate shared by all write commands.</summary>
    private bool CanWrite() => _lockService.IsWriter;

    // ── Property-Changed Hooks ─────────────────────────────────────────────────

    /// <summary>
    /// Raises <see cref="IsEditing"/> and tells the <see cref="FocusService"/> whether an editor is open, so no
    /// focus change (Focus button, Show all, empty-state buttons, tours) can rebuild the list underneath unapplied
    /// edits. Every path that opens or closes an editor (Add, Copy, Edit, Apply, Cancel, RequestClose,
    /// <see cref="CollapseEditor"/>, <see cref="LoadCore"/>) goes through <see cref="EditVm"/>, so this is the single place.
    /// </summary>
    /// <param name="value">The new editor, or null when the editor has closed.</param>
    partial void OnEditVmChanged(SectionEditViewModel? value)
    {
        OnPropertyChanged(nameof(IsEditing));
        _focus.SetEditorOpen(value is not null);
        OpenCardChanged?.Invoke();
    }

    /// <inheritdoc />
    public event Action? OpenCardChanged;

    /// <summary>
    /// Raised by <see cref="ShowSameTagsCommand"/> with the right-clicked card's tag ids; the main window adds them to the
    /// grid's Tags filter (<see cref="GridFilterViewModel.ShowSectionsWithTags"/>).
    /// </summary>
    public event Action<IReadOnlyList<string>>? ShowTagsRequested;

    /// <summary>The card menu's item text: the grid menu's approved wording.</summary>
    public string ShowSameTagsText => SectionContextMenuViewModel.ShowSameTagsText;

    /// <summary>The card menu item's hover while the section has no tags: the grid menu's approved wording.</summary>
    public string ShowSameTagsDisabledTip => SectionContextMenuViewModel.NoTagsTip;

    /// <summary>
    /// "Show sections with the same tags" from a section card's right-click menu (Greg, 2026-12-02), as on the grid's
    /// section menu: adds the card's tags to the Tags filter, keeping those already ticked. Only filters, so it works
    /// read-only and with a card open.
    /// </summary>
    /// <param name="item">The right-clicked card.</param>
    [RelayCommand(CanExecute = nameof(CanShowSameTags))]
    private void ShowSameTags(SectionListItemViewModel? item)
    {
        if (item is null) return;
        ShowTagsRequested?.Invoke(item.Section.TagIds.ToList());
    }

    /// <summary>Whether the card's section carries any tag.</summary>
    /// <param name="item">The right-clicked card.</param>
    /// <returns>True when it has a tag.</returns>
    private static bool CanShowSameTags(SectionListItemViewModel? item) => item is { Section.TagIds.Count: > 0 };

    /// <summary>
    /// True when the section list is empty because of the focus, not because the semester is empty: at least one
    /// semester is selected and either the focus is None, or sections were loaded and none of them is in focus.
    /// The view shows a message with [Choose focus] / [All subjects] instead of an empty panel (rule 4). Never true
    /// under All: there every loaded section is in focus, and an empty semester is just an empty semester.
    /// </summary>
    public bool IsFocusEmpty => _isFocusEmpty;

    /// <summary>
    /// The empty-state text: the "choose your subjects" prompt when the focus is None, otherwise the note that the
    /// chosen focus has no sections in the loaded semesters. Only meaningful while <see cref="IsFocusEmpty"/> is true.
    /// </summary>
    public string FocusEmptyMessage => _focus.Current.Kind == FocusKind.None
        ? "No subjects chosen. Choose the subjects you're working on to see their sections."
        : "No sections in the chosen subjects in this semester.";

    /// <summary>
    /// Recomputes <see cref="IsFocusEmpty"/> (and the message) from the current state and raises PropertyChanged.
    /// Called after every full load and every incremental update, because any of them can change the answer.
    /// "Loaded" counts the sections in the store for the selected semesters; "cards" counts real section cards
    /// (an Add/Copy placeholder is not a section in focus).
    /// </summary>
    private void RefreshFocusEmptyState()
    {
        bool value = false;
        var semesters = _semesterContext.SelectedSemesters.ToList();
        if (semesters.Count > 0)
        {
            int loaded = semesters.Sum(s =>
                _sectionStore.SectionsBySemester.TryGetValue(s.Semester.Id, out var list) ? list.Count : 0);
            int cards = SectionItems.OfType<SectionListItemViewModel>().Count(i => !i.IsBeingCreated);

            value = cards == 0
                    && (_focus.Current.Kind == FocusKind.None
                        || (_focus.Current.Kind == FocusKind.Subjects && loaded > 0));
        }

        _isFocusEmpty = value;
        OnPropertyChanged(nameof(IsFocusEmpty));
        OnPropertyChanged(nameof(FocusEmptyMessage));
    }

    /// <summary>
    /// Called when the list selection changes.
    /// Ignores banners (they are not real selections).
    /// Updates <see cref="_lastSelectedIndex"/> and pushes the selection to the
    /// <see cref="SectionStore"/> so all other views stay in sync.
    /// <see cref="SectionStore.SetSelection"/> is idempotent — no suppress flag needed.
    /// </summary>
    partial void OnSelectedItemChanged(ISectionListEntry? value)
    {
        if (value is SemesterBannerViewModel) return; // banners are not selectable entities
        if (_isClearingForMissingCard) return;        // the store already holds the selection; see OnStoreSelectionChanged

        if (value is SectionListItemViewModel svm)
            _lastSelectedIndex = SectionItems.IndexOf(svm);

        // Push the single selection to the store; subscribers (including this VM via
        // OnStoreSelectionChanged) will update IsSelected flags on every card.
        var selectedId = (value as SectionListItemViewModel)?.Section.Id;
        _sectionStore.SetSelection(selectedId);
    }

    // ── Constructor ────────────────────────────────────────────────────────────

    /// <summary>The access results, for the open card's "If applied:" lines; null in tests that do not need them.</summary>
    private readonly TermPoint.Services.Access.AccessState? _accessState;

    public SectionListViewModel(
        ISectionRepository sectionRepo,
        ICourseRepository courseRepo,
        ISubjectRepository subjectRepo,
        IInstructorRepository instructorRepo,
        IRoomRepository roomRepo,
        ILegalStartTimeRepository legalStartTimeRepo,
        ISemesterRepository semesterRepo,
        IBlockPatternRepository blockPatternRepo,
        ISectionCodePatternRepository codePatternRepo,
        SemesterContext semesterContext,
        SectionStore sectionStore,
        ISchedulingEnvironmentRepository propertyRepo,
        ICampusRepository campusRepo,
        IMeetingRepository meetingRepo,
        IDialogService dialog,
        WriteLockService lockService,
        FocusService focus,
        SubjectColorPresenter subjectColors,
        SectionMarks marks,
        SectionHistory? history = null,
        TermPoint.Services.Access.AccessState? accessState = null)
    {
        _accessState = accessState;
        _history = history;
        _focus = focus;
        _subjectColors = subjectColors;
        _marks = marks;
        _marks.Changed += ApplyMarks;
        _sectionRepo = sectionRepo;
        _courseRepo = courseRepo;
        _subjectRepo = subjectRepo;
        _instructorRepo = instructorRepo;
        _roomRepo = roomRepo;
        _legalStartTimeRepo = legalStartTimeRepo;
        _semesterRepo = semesterRepo;
        _blockPatternRepo = blockPatternRepo;
        _codePatternRepo = codePatternRepo;
        _semesterContext = semesterContext;
        _sectionStore = sectionStore;
        _propertyRepo = propertyRepo;
        _campusRepo = campusRepo;
        _meetingRepo = meetingRepo;
        _dialog = dialog;
        _lockService = lockService;
        _lockService.LockStateChanged += OnLockStateChanged;

        _semesterContext.PropertyChanged += OnSemesterContextChanged;

        // Reload the list whenever any external code updates the section cache
        // (e.g. the schedule grid context menu, commitment CRUD, or semester changes).
        _sectionStore.SectionsChanged += OnStoreSectionsChanged;

        // Sync SelectedItem whenever the selection is changed from another view.
        _sectionStore.SelectionChanged += OnStoreSelectionChanged;

        // Highlight section cards that match the active Schedule Grid filter.
        _sectionStore.FilteredIdsChanged += ApplyFilterHighlights;

        // Switch panels live when the user toggles the virtualization preference.
        AppSettings.SettingChanged += OnAppSettingChanged;

        // A changed focus (picker, Show all, tour start, a deleted subject) shows a different set of cards.
        // The service refuses a change while an editor is open, so the rebuild never closes unapplied edits.
        _focus.FocusChanged += Reload;

        // New subject colours, display mode or "colours on?" answer: repaint every card's chip in place (no reload).
        _subjectColors.Changed += RefreshSubjectChips;

        _sortMode = AppSettings.Current.SectionSortMode;
        _selectedSortModeIndex = SortModeToIndex(_sortMode);

        Load();
    }

    // ── Lock State ─────────────────────────────────────────────────────────────

    /// <summary>
    /// Called when the write lock state changes. Notifies all write commands so
    /// they re-evaluate their CanExecute, and updates the IsWriteEnabled binding.
    /// </summary>
    private void OnLockStateChanged()
    {
        OnPropertyChanged(nameof(IsWriteEnabled));
        AddCommand.NotifyCanExecuteChanged();
        AddToSemesterCommand.NotifyCanExecuteChanged();
        EditCommand.NotifyCanExecuteChanged();
        CopyCommand.NotifyCanExecuteChanged();
        DeleteCommand.NotifyCanExecuteChanged();
    }

    // ── Context Change Handlers ────────────────────────────────────────────────

    private void OnSemesterContextChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(SemesterContext.SelectedSemesterDisplay))
        {
            // Fires whenever the selected semester set changes (add, remove, or replace).
            // IsMultiSemesterMode may have also changed; notify the view.
            OnPropertyChanged(nameof(IsMultiSemesterMode));

            // Refresh the shared section cache for the new semester set.
            // SectionsChanged fires after this, triggering Reload() on this VM,
            // ScheduleGridViewModel, and WorkloadPanelViewModel.
            var semesterIds = _semesterContext.SelectedSemesters.Select(s => s.Semester.Id);
            _sectionStore.Reload(_sectionRepo, semesterIds);
        }
    }

    /// <summary>
    /// Called when the <see cref="SectionStore"/> selection changes from any source
    /// (tile click, chip click, or Ctrl+Click from any panel).
    /// Syncs <see cref="SelectedItem"/> (ListBox focus indicator) and <see cref="SectionListItemViewModel.IsSelected"/>
    /// (card highlight borders) across all items.
    /// </summary>
    private void OnStoreSelectionChanged(IReadOnlySet<string> ids)
    {
        // Keep the ListBox focus indicator in sync:
        //   0 ids  — clear SelectedItem
        //   1 id   — scroll to / focus that item
        //   2+ ids — leave SelectedItem unchanged; visual comes from IsSelected flags on cards
        if (ids.Count == 0)
        {
            SelectedItem = null;
        }
        else if (ids.Count == 1)
        {
            var id = ids.Single();
            if (SelectedSectionItem?.Section.Id != id)
            {
                var match = SectionItems.OfType<SectionListItemViewModel>()
                                        .FirstOrDefault(i => i.Section.Id == id);
                if (match is not null)
                {
                    SelectedItem = match;
                }
                else
                {
                    // The selected section has no card here: it is outside the focus (a grid overlay can show
                    // such a section). Clear the list's own selection so Edit/Copy/Delete don't act on a stale
                    // card, but do NOT push that back to the store, or it would wipe the selection just made.
                    _isClearingForMissingCard = true;
                    try { SelectedItem = null; }
                    finally { _isClearingForMissingCard = false; }
                }
            }
        }
        // else: multi-select; don't move ListBox focus

        ApplySelectionHighlight(ids);
    }

    // ── Load / Reload ──────────────────────────────────────────────────────────

    /// <summary>
    /// Rebuilds the section list from the existing <see cref="SectionStore"/> in-memory
    /// cache.  Use this after the store has already been refreshed (e.g. after a save or
    /// delete that called <c>_sectionStore.Reload</c> internally).
    /// <para>
    /// Do <em>not</em> use this to pick up changes committed by an external writer process —
    /// use <see cref="ReloadFromDatabase"/> instead, which re-queries the DB first.
    /// </para>
    /// </summary>
    public void Reload() => Load();

    /// <summary>
    /// The section cache was reloaded by someone else (the grid's drag or right-click menu, commitments, semester
    /// changes). When the store says one existing section was edited (<see cref="SectionStore.EditedSectionId"/>),
    /// only that card is replaced, as after a card Apply; otherwise the whole list is rebuilt. A full rebuild
    /// re-realizes every card and took about 8 seconds per grid drop with many subjects in focus (2026-11-28).
    /// </summary>
    private void OnStoreSectionsChanged()
    {
        if (_sectionStore.EditedSectionId is { } id
            && _sectionStore.Sections.FirstOrDefault(s => s.Id == id) is { } edited
            && TryUpdateCardInPlace(edited, selectCard: false))
            return;
        Load();
    }

    /// <summary>
    /// Re-queries the database for the current semester set, updates the
    /// <see cref="SectionStore"/> cache, then rebuilds the section list.
    /// The <c>SectionsChanged</c> event cascades the refresh automatically to the
    /// Schedule Grid and Workload Panel via their existing subscriptions.
    /// <para>
    /// This is the correct entry point for the Refresh button in the read-only banner,
    /// where an external writer process may have committed changes since the cache was
    /// last populated.
    /// </para>
    /// </summary>
    public void ReloadFromDatabase()
    {
        var semesterIds = _semesterContext.SelectedSemesters.Select(s => s.Semester.Id);
        _sectionStore.Reload(_sectionRepo, semesterIds);
        // Load() is triggered automatically via the _sectionStore.SectionsChanged subscription.
    }

    private void Load(string? selectSectionId = null)
    {
        try
        {
            LoadCore(selectSectionId);
            LastErrorMessage = null;
        }
        catch (Exception ex)
        {
            App.Logger.LogError(ex, "SectionListViewModel.Load");
            SectionItems = new();
            LastErrorMessage = "An error occurred loading the section list. Please try again.";

            // The error banner explains the empty list; the focus message would only mislead.
            _isFocusEmpty = false;
            OnPropertyChanged(nameof(IsFocusEmpty));
        }
    }

    /// <summary>
    /// Core load logic.  Iterates over all selected semesters and builds a flat list of
    /// <see cref="ISectionListEntry"/> items — a <see cref="SemesterBannerViewModel"/>
    /// header followed by sorted <see cref="SectionListItemViewModel"/>s for each semester.
    /// In single-semester mode no banners are inserted.
    /// </summary>
    /// <param name="selectSectionId">
    /// If non-null, the section with this ID is selected after the list is rebuilt.
    /// </param>
    private void LoadCore(string? selectSectionId)
    {
        _lastSelectedIndex = -1;
        _preFilterCollapsedIds = null; // stale after a full list rebuild; re-snapped by ApplyFilterHighlights if needed

        // Close any open inline editor before rebuilding the list.
        // The rebuilt collection contains fresh VM instances, so the old
        // ExpandedItem would become an orphan while EditVm remained non-null,
        // causing IsEditing to block future edits with no visible editor.
        CollapseEditor();

        var semesters = _semesterContext.SelectedSemesters.ToList();
        if (semesters.Count == 0)
        {
            SectionItems = new();
            RefreshFocusEmptyState();
            return;
        }

        // Detect semester-context change (covers startup, switch, add/remove a semester).
        // Empty _loadedSemesterIds on startup → first load is always treated as a new context.
        var incomingSemesterIds = semesters.Select(s => s.Semester.Id).ToHashSet();
        bool isSemesterChange = !incomingSemesterIds.SetEquals(_loadedSemesterIds);
        _loadedSemesterIds = incomingSemesterIds;

        App.Logger.LogInfo($"LoadCore: Loading sections for {semesters.Count} semester(s)", "LoadCore");

        bool showBanners = semesters.Count > 1;

        // Build shared lookup tables once (used across all semesters)
        var lk = BuildItemLookups();

        // Snapshot collapsed state across all existing section items so it survives the rebuild
        var collapsedIds = SectionItems
            .OfType<SectionListItemViewModel>()
            .Where(i => i.IsCollapsed)
            .Select(i => i.Section.Id)
            .ToHashSet();

        var newItems = new List<ISectionListEntry>();

        for (int i = 0; i < semesters.Count; i++)
        {
            var semDisplay = semesters[i];

            if (showBanners)
                newItems.Add(new SemesterBannerViewModel(semDisplay, i));

            // Read from the shared cache — no DB query here.
            var sections = _sectionStore.SectionsBySemester.TryGetValue(semDisplay.Semester.Id, out var cached)
                ? cached
                : Array.Empty<Section>();
            App.Logger.LogInfo(
                $"LoadCore: {sections.Count} sections for semester {semDisplay.Semester.Id}", "LoadCore");

            // Only sections in the focus get a card (the banner above stays even when none do). Under All
            // every section matches, so the list is exactly what it was before the focus existed.
            var rawItems = sections.Where(_focus.Matches).Select(s =>
            {
                var vm = CreateSectionItem(
                    s, lk, semDisplay.Semester.Name, semDisplay.Semester.Color ?? string.Empty);
                if (collapsedIds.Contains(s.Id))
                    vm.IsCollapsed = true;
                return vm;
            });

            // Sort within this semester's group independently
            newItems.AddRange(SortItems(rawItems));
        }

        SectionItems = new ObservableCollection<ISectionListEntry>(newItems);

        App.Logger.LogInfo($"LoadCore: Built {SectionItems.Count} list entries total", "LoadCore");

        // Apply any active grid filter highlights to the freshly built items.
        ApplyFilterHighlights();

        // Flag sections that share a room+day+time or instructor+day+time with another section.
        ApplyRoomConflicts(lk.Courses, lk.Rooms);
        ApplyInstructorConflicts(lk.Courses, lk.Instructors);
        ApplyPermittedOverlaps(lk.Courses);
        if (selectSectionId is not null)
            SelectedItem = SectionItems.OfType<SectionListItemViewModel>()
                .FirstOrDefault(i => i.Section.Id == selectSectionId);

        // Honour the "open with all sections collapsed" preference on semester change.
        if (isSemesterChange && AppSettings.Current.OpenWithAllSectionsCollapsed)
            CollapseAll();

        // Decide whether the panel should show the focus empty state instead of an empty list.
        RefreshFocusEmptyState();
    }

    /// <summary>
    /// Immutable bundle of the entity lookup tables required to construct a
    /// <see cref="SectionListItemViewModel"/>. Built once per refresh by
    /// <see cref="BuildItemLookups"/> and shared across all card construction.
    /// </summary>
    private readonly record struct ItemLookups(
        Dictionary<string, Course> Courses,
        Dictionary<string, Instructor> Instructors,
        Dictionary<string, Room> Rooms,
        Dictionary<string, SchedulingEnvironmentValue> SectionTypes,
        Dictionary<string, Campus> Campuses,
        Dictionary<string, SchedulingEnvironmentValue> Tags,
        Dictionary<string, SchedulingEnvironmentValue> Resources,
        Dictionary<string, SchedulingEnvironmentValue> Reserves,
        Dictionary<string, SchedulingEnvironmentValue> MeetingTypes,
        Dictionary<string, SchedulingEnvironmentValue> DeliveryTypes);

    /// <summary>
    /// Builds the entity lookup tables used to construct section cards. All sources are
    /// in-memory repositories, so this is cheap; it is rebuilt on each refresh so newly
    /// added courses/rooms/etc. are reflected.
    /// </summary>
    private ItemLookups BuildItemLookups() => new(
        _courseRepo.GetAll().ToDictionary(c => c.Id),
        _instructorRepo.GetAll().ToDictionary(i => i.Id),
        _roomRepo.GetAll().ToDictionary(r => r.Id),
        _propertyRepo.GetAll(SchedulingEnvironmentTypes.SectionType).ToDictionary(v => v.Id),
        _campusRepo.GetAll().ToDictionary(c => c.Id),
        _propertyRepo.GetAll(SchedulingEnvironmentTypes.Tag).ToDictionary(v => v.Id),
        _propertyRepo.GetAll(SchedulingEnvironmentTypes.Resource).ToDictionary(v => v.Id),
        _propertyRepo.GetAll(SchedulingEnvironmentTypes.Reserve).ToDictionary(v => v.Id),
        _propertyRepo.GetAll(SchedulingEnvironmentTypes.MeetingType).ToDictionary(v => v.Id),
        _propertyRepo.GetAll(SchedulingEnvironmentTypes.DeliveryType).ToDictionary(v => v.Id));

    /// <summary>
    /// Constructs a single <see cref="SectionListItemViewModel"/> for <paramref name="s"/>
    /// using the shared <paramref name="lk"/> lookups and the owning semester's display fields.
    /// </summary>
    private SectionListItemViewModel CreateSectionItem(
        Section s, ItemLookups lk, string semesterName, string semesterColor) =>
        new(s, lk.Courses, lk.Instructors, lk.Rooms, lk.SectionTypes, lk.Campuses,
            lk.Tags, lk.Resources, lk.Reserves, lk.MeetingTypes, semesterName, semesterColor,
            _subjectColors.ColorFor, lk.DeliveryTypes)
        {
            IsMarked = _marks.IsMarked(s.Id),
        };

    /// <summary>
    /// Fast path for refreshing the list after editing a single existing section: replaces just
    /// that one card in place instead of rebuilding the entire <see cref="SectionItems"/> collection.
    /// <para>
    /// Rebuilding the whole collection forces the ListBox to discard and re-realize every card
    /// container (a CollectionChanged.Reset), which is the dominant cost of the Apply action.
    /// Mutating the existing collection with a granular Remove + Insert only re-realizes the one
    /// changed container, leaving the other cards untouched.
    /// </para>
    /// Returns <c>false</c> when the section is not already present (e.g. a brand-new section) or
    /// its semester is not currently displayed, in which case the caller should fall back to a
    /// full <see cref="Load"/>.
    /// <para>
    /// If the saved section is no longer in the subject focus, its card is removed instead of replaced
    /// (and the method still returns <c>true</c>: no full rebuild is needed).
    /// </para>
    /// </summary>
    /// <param name="s">The just-saved section whose card should be refreshed.</param>
    /// <param name="selectCard">
    /// True (a card Apply) selects the fresh card; false (an edit made elsewhere, such as a grid drop) keeps the
    /// selection as it was, moving it to the fresh card only if the old one was selected.
    /// </param>
    /// <returns>True when the list was updated; false when the caller must rebuild it.</returns>
    private bool TryUpdateCardInPlace(Section s, bool selectCard = true)
    {
        // Locate the existing card for this section.
        int oldIndex = -1;
        SectionListItemViewModel? old = null;
        for (int i = 0; i < SectionItems.Count; i++)
        {
            if (SectionItems[i] is SectionListItemViewModel vm && vm.Section.Id == s.Id)
            {
                oldIndex = i;
                old = vm;
                break;
            }
        }
        if (old is null) return false;

        // Resolve the owning semester's display fields (name/color).
        var sem = _semesterContext.SelectedSemesters.FirstOrDefault(x => x.Semester.Id == s.SemesterId);
        if (sem is null) return false;

        var lk = BuildItemLookups();

        // The edit may have moved the section out of the focus (for example a course in another subject):
        // then it simply loses its card, with no full rebuild.
        if (!_focus.Matches(s))
        {
            SectionItems.RemoveAt(oldIndex);
            if (ReferenceEquals(SelectedItem, old)) SelectedItem = null;

            ApplyRoomConflicts(lk.Courses, lk.Rooms);
            ApplyInstructorConflicts(lk.Courses, lk.Instructors);
            ApplyPermittedOverlaps(lk.Courses);            RefreshFocusEmptyState();
            return true;
        }

        var newVm = CreateSectionItem(s, lk, sem.Semester.Name, sem.Semester.Color ?? string.Empty);
        newVm.IsCollapsed = old.IsCollapsed; // preserve collapsed/expanded state across the swap

        // Remove the stale card, then insert the fresh one at its correct sorted position within
        // its semester group (the edit may have changed a sort key, e.g. the section code).
        // Read the selection first: removing the selected card may clear it.
        bool wasSelected = ReferenceEquals(SelectedItem, old);
        SectionItems.RemoveAt(oldIndex);
        int insertIndex = ComputeSortedInsertIndex(newVm, s.SemesterId);
        SectionItems.Insert(insertIndex, newVm);

        if (selectCard || wasSelected) SelectedItem = newVm;

        // Re-derive the cheap per-card flags (no container rebuild): filter highlight and conflicts.
        ApplyFilterHighlights();
        ApplyRoomConflicts(lk.Courses, lk.Rooms);
        ApplyInstructorConflicts(lk.Courses, lk.Instructors);
        ApplyPermittedOverlaps(lk.Courses);        RefreshFocusEmptyState();
        return true;
    }

    /// <summary>
    /// Computes the absolute index in <see cref="SectionItems"/> at which <paramref name="newVm"/>
    /// should be inserted so that its semester group stays sorted per the current sort mode.
    /// Assumes <paramref name="newVm"/> has already been removed from the collection.
    /// </summary>
    /// <param name="newVm">The card being (re)inserted.</param>
    /// <param name="semesterId">The semester whose group the card belongs to.</param>
    private int ComputeSortedInsertIndex(SectionListItemViewModel newVm, string semesterId)
    {
        // Gather the group's existing cards (contiguous in the collection) and their first index.
        int groupStart = -1;
        var groupVms = new List<SectionListItemViewModel>();
        for (int i = 0; i < SectionItems.Count; i++)
        {
            if (SectionItems[i] is SectionListItemViewModel vm && vm.Section.SemesterId == semesterId)
            {
                if (groupStart < 0) groupStart = i;
                groupVms.Add(vm);
            }
        }

        if (groupVms.Count == 0)
        {
            // Empty group: place immediately after the matching semester banner if present,
            // otherwise (single-semester mode) at the end of the list.
            for (int i = 0; i < SectionItems.Count; i++)
                if (SectionItems[i] is SemesterBannerViewModel b && b.SemesterId == semesterId)
                    return i + 1;
            return SectionItems.Count;
        }

        // The group occupies contiguous indices starting at groupStart, so the sorted rank within
        // the group maps directly to an absolute offset.
        var sortedGroup = SortItems(groupVms.Append(newVm)).ToList();
        int rank = sortedGroup.IndexOf(newVm);
        return groupStart + rank;
    }

    /// <summary>
    /// Updates <see cref="SectionListItemViewModel.IsFilterHighlighted"/> (and optionally
    /// <see cref="SectionListItemViewModel.IsCollapsed"/>) on every section card based on the
    /// current <see cref="SectionStore.FilteredSectionIds"/> and <see cref="AppSettings.FilterPassBehavior"/>.
    /// <list type="bullet">
    ///   <item><b>No filter</b> (ids null): clears all highlights; if an expand-mode snapshot is held,
    ///     restores the pre-filter collapsed state before discarding it.</item>
    ///   <item><b>Highlight mode</b>: tints matching cards; collapsed state is untouched.</item>
    ///   <item><b>Expand mode</b>: snaps pre-filter collapsed state on first call, then expands
    ///     matching cards and collapses the rest.</item>
    /// </list>
    /// Called whenever the Schedule Grid filter changes and after the list is rebuilt.
    /// </summary>
    private void ApplyFilterHighlights()
    {
        var ids = _sectionStore.FilteredSectionIds;
        bool expandMode = AppSettings.Current.FilterPassBehavior == FilterPassBehavior.Expand;

        if (ids is null)
        {
            // Filter cleared — restore pre-filter snapshot (expand mode), then clear highlights.
            foreach (var item in SectionItems.OfType<SectionListItemViewModel>())
            {
                if (_preFilterCollapsedIds is not null)
                    item.IsCollapsed = _preFilterCollapsedIds.Contains(item.Section.Id);
                item.IsFilterHighlighted = false;
            }
            _preFilterCollapsedIds = null;
        }
        else
        {
            if (expandMode)
            {
                // Snapshot which cards were collapsed before this filter run (once per filter session).
                _preFilterCollapsedIds ??= SectionItems
                    .OfType<SectionListItemViewModel>()
                    .Where(i => i.IsCollapsed)
                    .Select(i => i.Section.Id)
                    .ToHashSet();
            }
            else
            {
                // Switching to Highlight mode discards any stale expand snapshot.
                _preFilterCollapsedIds = null;
            }

            foreach (var item in SectionItems.OfType<SectionListItemViewModel>())
            {
                bool matches = ids.Contains(item.Section.Id);
                item.IsFilterHighlighted = matches;
                if (expandMode)
                    item.IsCollapsed = !matches;
            }
        }
    }

    /// <summary>
    /// Runs room-conflict detection per semester and sets
    /// <see cref="SectionListItemViewModel.RoomConflictWarning"/> on each card.
    /// Called at the end of <see cref="LoadCore"/> after the list is rebuilt.
    /// </summary>
    /// <param name="courseLookup">Courses keyed by ID, already built in LoadCore.</param>
    /// <param name="roomLookup">Rooms keyed by ID, already built in LoadCore.</param>
    private void ApplyRoomConflicts(
        Dictionary<string, Course> courseLookup,
        Dictionary<string, Room> roomLookup)
    {
        // Conflict detection is suppressed in multi-semester mode, mirroring the
        // room availability browser: reasoning about room collisions across multiple
        // (possibly non-overlapping) semesters is not well-defined, so we show no
        // warnings rather than misleading ones. Clearing (not just returning) wipes any
        // stale warnings left over from when only one semester was selected.
        if (_semesterContext.IsMultiSemesterMode)
        {
            foreach (var item in SectionItems.OfType<SectionListItemViewModel>())
                item.RoomConflictWarning = null;
            return;
        }

        var courseCodeById = BuildCourseCodeLabels(courseLookup);
        var roomNameById = BuildRoomLabels(roomLookup);

        // Detect conflicts per semester independently.
        var allConflicts = new Dictionary<string, List<string>>();
        foreach (var (semesterId, sections) in _sectionStore.SectionsBySemester)
        {
            var semConflicts = RoomConflictService.DetectConflicts(sections, roomNameById, courseCodeById);
            foreach (var (sectionId, lines) in semConflicts)
                allConflicts[sectionId] = lines;
        }

        // One conflict per line, like the instructor conflicts below. Joining them on one line
        // made a card with many room clashes extremely wide, which pushed the schedule view
        // aside while the left column sizes to its content (editing).
        foreach (var item in SectionItems.OfType<SectionListItemViewModel>())
        {
            item.RoomConflictWarning = allConflicts.TryGetValue(item.Section.Id, out var lines)
                ? string.Join("\n", lines)
                : null;
        }
    }

    /// <summary>
    /// Runs instructor-conflict detection per semester and sets
    /// <see cref="SectionListItemViewModel.InstructorConflictWarning"/> on each card.
    /// Called at the end of <see cref="LoadCore"/> after the list is rebuilt.
    /// </summary>
    /// <param name="courseLookup">Courses keyed by ID, already built in LoadCore.</param>
    /// <param name="instructorLookup">Instructors keyed by ID, already built in LoadCore.</param>
    private void ApplyInstructorConflicts(
        Dictionary<string, Course> courseLookup,
        Dictionary<string, Instructor> instructorLookup)
    {
        if (_semesterContext.IsMultiSemesterMode)
        {
            foreach (var item in SectionItems.OfType<SectionListItemViewModel>())
                item.InstructorConflictWarning = null;
            return;
        }

        var courseCodeById = BuildCourseCodeLabels(courseLookup);
        var instructorLabelById = BuildInstructorLabels(instructorLookup);

        var allConflicts = new Dictionary<string, List<string>>();
        foreach (var (semesterId, sections) in _sectionStore.SectionsBySemester)
        {
            var semConflicts = InstructorConflictService.DetectConflicts(sections, instructorLabelById, courseCodeById);
            foreach (var (sectionId, lines) in semConflicts)
                allConflicts[sectionId] = lines;
        }

        foreach (var item in SectionItems.OfType<SectionListItemViewModel>())
        {
            item.InstructorConflictWarning = allConflicts.TryGetValue(item.Section.Id, out var lines)
                ? string.Join("\n", lines)
                : null;
        }
    }

    /// <summary>
    /// Sets each card's <see cref="SectionListItemViewModel.PermittedOverlapLine"/>: the sections of its semester that
    /// it is permitted to overlap (<see cref="OverlapPermits.Allows"/>: both list each other) and still overlaps in
    /// time. A permit whose sections no longer overlap stays stored but is not shown (it matters again only if they
    /// overlap again); one naming a deleted section is ignored. A partner of the same course is named by its section
    /// code alone, any other by its full heading (<see cref="AccessText.PermitPartnerName"/>). Called with the conflict
    /// warnings after the list is rebuilt or a card is swapped. Cheap: only sections with permits do any work.
    /// </summary>
    /// <param name="courseLookup">Courses keyed by ID, already built by the caller.</param>
    internal void ApplyPermittedOverlaps(Dictionary<string, Course> courseLookup)
    {
        var courseCodeById = BuildCourseCodeLabels(courseLookup);
        string? Code(string? courseId) => courseId is not null && courseCodeById.TryGetValue(courseId, out var c) ? c : null;

        var byId = new Dictionary<string, Section>();
        foreach (var sections in _sectionStore.SectionsBySemester.Values)
            foreach (var t in sections.Where(t => t.PermittedOverlaps.Count > 0))
                byId[t.Id] = t;

        foreach (var item in SectionItems.OfType<SectionListItemViewModel>())
        {
            var me = item.Section;
            var names = me.PermittedOverlaps
                .Select(p => byId.GetValueOrDefault(p.SectionId))
                .OfType<Section>()
                .Where(t => t.SemesterId == me.SemesterId && OverlapPermits.Allows(me, t) && SectionOverlap.Overlaps(me, t))
                .Distinct()
                .Select(t => AccessText.PermitPartnerName(me, t, Code))
                .Order(StringComparer.OrdinalIgnoreCase)
                .ToList();
            item.PermittedOverlapLine = names.Count == 0 ? null : AccessText.PermittedOverlapCardLine(names);
        }
    }

    /// <summary>
    /// Builds the course labels used in conflict descriptions: the calendar code, or the ID when there is none.
    /// Shared by the section cards and the editor's live conflict notice so both word conflicts the same way.
    /// </summary>
    /// <param name="courseLookup">Courses keyed by ID.</param>
    /// <returns>Course ID → label (e.g. "CHEM101").</returns>
    private static Dictionary<string, string> BuildCourseCodeLabels(Dictionary<string, Course> courseLookup) =>
        courseLookup.ToDictionary(kv => kv.Key, kv => kv.Value.CalendarCode ?? kv.Value.Id);

    /// <summary>Builds the room labels used in conflict descriptions ("Building Number").</summary>
    /// <param name="roomLookup">Rooms keyed by ID.</param>
    /// <returns>Room ID → label (e.g. "A 121").</returns>
    private static Dictionary<string, string> BuildRoomLabels(Dictionary<string, Room> roomLookup) =>
        roomLookup.ToDictionary(kv => kv.Key, kv => $"{kv.Value.Building} {kv.Value.RoomNumber}".Trim());

    /// <summary>Builds the instructor labels used in conflict descriptions ("F. LastName").</summary>
    /// <param name="instructorLookup">Instructors keyed by ID.</param>
    /// <returns>Instructor ID → label (e.g. "J. Smith").</returns>
    private static Dictionary<string, string> BuildInstructorLabels(Dictionary<string, Instructor> instructorLookup) =>
        instructorLookup.ToDictionary(kv => kv.Key, kv => FormatInstructorLabel(kv.Value));

    /// <summary>Formats an instructor as "F. LastName" for conflict descriptions.</summary>
    private static string FormatInstructorLabel(Instructor instructor)
    {
        if (!string.IsNullOrEmpty(instructor.FirstName))
            return $"{instructor.FirstName[0]}. {instructor.LastName}";
        return instructor.LastName;
    }

    /// <summary>
    /// Updates <see cref="SectionListItemViewModel.IsSelected"/> on every section card to match
    /// the given set. Called whenever the selection changes from any view so the accent border
    /// appears on every selected card regardless of which panel drove the change.
    /// </summary>
    private void ApplySelectionHighlight(IReadOnlySet<string> selectedIds)
    {
        foreach (var item in SectionItems.OfType<SectionListItemViewModel>())
            item.IsSelected = selectedIds.Contains(item.Section.Id);
    }

    /// <summary>
    /// Updates <see cref="SectionListItemViewModel.IsMarked"/> on every section card after a mark was set or cleared
    /// in Schedule View. Cards built later read the marks when they are created (<see cref="CreateSectionItem"/>).
    /// </summary>
    private void ApplyMarks()
    {
        foreach (var item in SectionItems.OfType<SectionListItemViewModel>())
            item.IsMarked = _marks.IsMarked(item.Section.Id);
    }

    // ── Sorting ────────────────────────────────────────────────────────────────

    /// <summary>
    /// Called when the Sort ComboBox selection changes.
    /// Converts the index to a <see cref="SectionSortMode"/> and delegates to <see cref="SetSortMode"/>.
    /// Guard prevents re-entry when <see cref="SetSortMode"/> itself updates the index.
    /// </summary>
    partial void OnSelectedSortModeIndexChanged(int value)
    {
        var mode = value switch
        {
            1 => SectionSortMode.Instructor,
            2 => SectionSortMode.SectionType,
            _ => SectionSortMode.SubjectCourseCode,
        };
        if (_sortMode != mode) SetSortMode(mode);
    }

    /// <summary>
    /// Returns <paramref name="items"/> sorted according to the current sort mode.
    /// Secondary sort is always by heading (course+section code) for stability.
    /// </summary>
    private IEnumerable<SectionListItemViewModel> SortItems(IEnumerable<SectionListItemViewModel> items) =>
        _sortMode switch
        {
            SectionSortMode.Instructor  => items.OrderBy(i => i.SortKeyInstructor,  StringComparer.Ordinal)
                                                .ThenBy(i => i.Heading),
            SectionSortMode.SectionType => items.OrderBy(i => i.SortKeySectionType, StringComparer.Ordinal)
                                                .ThenBy(i => i.Heading),
            _                           => items.OrderBy(i => i.Heading),
        };

    /// <summary>
    /// Re-sorts the existing list in-place, preserving semester group boundaries.
    /// Each semester group is sorted independently; banners stay at the top of their group.
    /// Selection and expanded-editor state are preserved by ID.
    /// </summary>
    /// <summary>
    /// Re-sorts the existing list in-place, preserving semester group boundaries.
    /// Each semester group is sorted independently; banners stay at the top of their group.
    /// Selection and expanded-editor state are preserved by ID.
    /// No suppress flag is needed: <see cref="SectionStore.SetSelection"/> is idempotent
    /// and will not fire a second event when the same section is re-selected after sorting.
    /// </summary>
    private void ApplySort()
    {
        var selectedId = SelectedSectionItem?.Section.Id;
        var expandedId = ExpandedItem?.Section.Id;

        var sorted = new List<ISectionListEntry>();
        var currentGroup = new List<SectionListItemViewModel>();
        ISectionListEntry? pendingBanner = null;

        void FlushGroup()
        {
            if (pendingBanner != null)
                sorted.Add(pendingBanner);
            sorted.AddRange(SortItems(currentGroup));
            currentGroup.Clear();
            pendingBanner = null;
        }

        foreach (var item in SectionItems)
        {
            if (item is SemesterBannerViewModel)
            {
                FlushGroup();
                pendingBanner = item;
            }
            else if (item is SectionListItemViewModel svm)
            {
                currentGroup.Add(svm);
            }
        }
        FlushGroup(); // flush the last group (no banner follows it)

        SectionItems = new ObservableCollection<ISectionListEntry>(sorted);

        if (selectedId is not null)
            SelectedItem = SectionItems.OfType<SectionListItemViewModel>()
                .FirstOrDefault(i => i.Section.Id == selectedId);

        if (expandedId is not null)
            ExpandedItem = SectionItems.OfType<SectionListItemViewModel>()
                .FirstOrDefault(i => i.Section.Id == expandedId);
    }

    /// <summary>
    /// Applies <paramref name="mode"/>, persists it to settings, and re-sorts the list.
    /// Also updates <see cref="SelectedSortModeIndex"/> so the ComboBox stays in sync.
    /// </summary>
    private void SetSortMode(SectionSortMode mode)
    {
        _sortMode = mode;
        SelectedSortModeIndex = SortModeToIndex(mode);
        var s = AppSettings.Current; s.SectionSortMode = mode; s.Save();
        ApplySort();
    }

    // ── Collapse / Expand All ──────────────────────────────────────────────────

    [RelayCommand]
    public void CollapseAll()
    {
        foreach (var item in SectionItems.OfType<SectionListItemViewModel>())
            item.IsCollapsed = true;
    }

    [RelayCommand]
    public void ExpandAll()
    {
        foreach (var item in SectionItems.OfType<SectionListItemViewModel>())
            item.IsCollapsed = false;
    }

    // ── Selection ──────────────────────────────────────────────────────────────

    /// <summary>
    /// Called by the view on a Ctrl+Click on a section card.
    /// Adds the section to the multi-selection if absent, or removes it if already present.
    /// </summary>
    [RelayCommand]
    private void ToggleSection(string sectionId) => _sectionStore.ToggleSelection(sectionId);

    // ── Add ────────────────────────────────────────────────────────────────────

    [RelayCommand(CanExecute = nameof(CanWrite))]
    private async Task Add()
    {
        if (await IsEditorBusy()) return;
        if (_semesterContext.IsMultiSemesterMode)
        {
            // If a section is selected, default to its semester without prompting.
            // If nothing is selected, ask the user which semester to add to.
            if (SelectedSection is not null)
                await AddToSemester(SelectedSection.SemesterId);
            else
                ShowAddSemesterPrompt();
            return;
        }

        var semester = _semesterContext.SelectedSemesterDisplay?.Semester;
        if (semester is null) return;

        // In single-semester mode, insert after the last-selected item (or at end)
        int insertAt = _lastSelectedIndex >= 0 && _lastSelectedIndex < SectionItems.Count
            ? _lastSelectedIndex + 1
            : SectionItems.Count;

        var section = new Section { SemesterId = semester.Id };
        OpenAdd(section, insertAt);
    }

    /// <summary>
    /// Builds the <see cref="AddSemesterOptions"/> list from the currently selected semesters
    /// and makes the prompt panel visible.
    /// </summary>
    private void ShowAddSemesterPrompt()
    {
        var semesters = _semesterContext.SelectedSemesters.ToList();
        AddSemesterOptions = semesters
            .Select((s, i) => new SemesterPromptItem(s, i))
            .ToList();
        OnPropertyChanged(nameof(AddSemesterOptions));
        IsAddSemesterPromptVisible = true;
    }

    /// <summary>
    /// Called when the user picks a semester from the Add prompt.
    /// Hides the prompt, finds the right insertion point in that semester's group,
    /// and opens the inline editor.
    /// </summary>
    /// <param name="semesterId">The ID of the semester to add to.</param>
    [RelayCommand(CanExecute = nameof(CanWrite))]
    private async Task AddToSemester(string semesterId)
    {
        if (await IsEditorBusy()) return;
        IsAddSemesterPromptVisible = false;

        var section = new Section { SemesterId = semesterId };
        int insertAt = FindInsertionIndex(semesterId);
        OpenAdd(section, insertAt);
    }

    /// <summary>Hides the Add prompt without adding a section.</summary>
    [RelayCommand]
    private void CancelAddPrompt() => IsAddSemesterPromptVisible = false;

    /// <summary>
    /// Finds the best index at which to insert a new section for the given semester.
    /// Returns the index immediately after the last existing section in that semester's
    /// group, or immediately after the group's banner if the group is empty.
    /// Falls back to end-of-list if neither is found.
    /// </summary>
    /// <param name="semesterId">Target semester ID.</param>
    private int FindInsertionIndex(string semesterId)
    {
        // Walk backward to find the last section belonging to this semester
        for (int i = SectionItems.Count - 1; i >= 0; i--)
        {
            if (SectionItems[i] is SectionListItemViewModel vm && vm.Section.SemesterId == semesterId)
                return i + 1;
        }

        // No sections yet — insert right after the semester's banner
        for (int i = 0; i < SectionItems.Count; i++)
        {
            if (SectionItems[i] is SemesterBannerViewModel banner && banner.SemesterId == semesterId)
                return i + 1;
        }

        // Fallback: after last selected item or at end
        return _lastSelectedIndex >= 0 && _lastSelectedIndex < SectionItems.Count
            ? _lastSelectedIndex + 1
            : SectionItems.Count;
    }

    // ── Editor Context / Factory Helpers ──────────────────────────────────────

    /// <summary>
    /// All data required to open the inline section editor, loaded in one pass.
    /// Shared by <see cref="OpenAdd"/>, <see cref="OpenEdit"/>, and <see cref="OpenCopy"/>
    /// so that each method performs zero redundant DB queries.
    /// </summary>
    /// <param name="Courses">Active courses only — drives the editor's Course picker.</param>
    /// <param name="AllCourses">All courses including inactive — used for placeholder display lookups
    /// so an existing section whose course was later deactivated still renders correctly.</param>
    private sealed record EditorContext(
        List<Course>               Courses,
        List<Course>               AllCourses,
        List<Subject>              Subjects,
        List<Instructor>           Instructors,
        List<Room>                 Rooms,
        List<LegalStartTime>       LegalStartTimes,
        bool                       IncludeSaturday,
        bool                       IncludeSunday,
        double?                    DefaultBlockLength,
        List<SchedulingEnvironmentValue> SectionTypes,
        List<SchedulingEnvironmentValue> MeetingTypes,
        List<Campus> Campuses,
        List<SchedulingEnvironmentValue> AllTags,
        List<SchedulingEnvironmentValue> AllResources,
        List<SchedulingEnvironmentValue> AllReserves,
        List<SectionCodePattern>   SectionCodePatterns,
        List<SchedulingEnvironmentValue> RoomTypes,
        List<SchedulingEnvironmentValue> DeliveryTypes);

    /// <summary>
    /// Loads all data needed to open the inline editor and returns it as an
    /// <see cref="EditorContext"/>. Returns <c>null</c> when no academic year is selected,
    /// which callers treat as a signal to abort silently.
    /// </summary>
    private EditorContext? BuildEditorContext()
    {
        var ayId = _semesterContext.SelectedAcademicYear?.Id;
        if (string.IsNullOrEmpty(ayId)) return null;

        var settings = AppSettings.Current;
        return new EditorContext(
            Courses:             _courseRepo.GetAllActive(),
            AllCourses:          _courseRepo.GetAll(),
            Subjects:            _subjectRepo.GetAll(),
            Instructors:         _instructorRepo.GetAll(),
            Rooms:               _roomRepo.GetAll(),
            LegalStartTimes:     _legalStartTimeRepo.GetAll(ayId),
            IncludeSaturday:     settings.IncludeSaturday,
            IncludeSunday:       settings.IncludeSunday,
            DefaultBlockLength:  settings.PreferredBlockLength,
            SectionTypes:        _propertyRepo.GetAll(SchedulingEnvironmentTypes.SectionType),
            MeetingTypes:        _propertyRepo.GetAll(SchedulingEnvironmentTypes.MeetingType),
            Campuses:            _campusRepo.GetAll(),
            AllTags:             _propertyRepo.GetAll(SchedulingEnvironmentTypes.Tag),
            AllResources:        _propertyRepo.GetAll(SchedulingEnvironmentTypes.Resource),
            AllReserves:         _propertyRepo.GetAll(SchedulingEnvironmentTypes.Reserve),
            SectionCodePatterns: _codePatternRepo.GetAll(),
            RoomTypes:           _propertyRepo.GetAll(SchedulingEnvironmentTypes.RoomType),
            DeliveryTypes:       _propertyRepo.GetAll(SchedulingEnvironmentTypes.DeliveryType));
    }

    /// <summary>
    /// Creates the placeholder <see cref="SectionListItemViewModel"/> shown in the list while
    /// a new section is being created (Add or Copy flow). Lookup dictionaries are derived from
    /// the already-loaded <paramref name="ctx"/> lists — no additional DB queries are made.
    /// The returned item has <c>IsBeingCreated = true</c>.
    /// </summary>
    /// <param name="section">The new section model that the placeholder represents.</param>
    /// <param name="ctx">Editor context containing all needed list data.</param>
    private SectionListItemViewModel BuildPlaceholder(Section section, EditorContext ctx)
    {
        var placeholder = new SectionListItemViewModel(
            section,
            ctx.AllCourses.ToDictionary(c => c.Id),
            ctx.Instructors.ToDictionary(i => i.Id),
            ctx.Rooms.ToDictionary(r => r.Id),
            ctx.SectionTypes.ToDictionary(v => v.Id),
            ctx.Campuses.ToDictionary(c => c.Id),
            ctx.AllTags.ToDictionary(v => v.Id),
            ctx.AllResources.ToDictionary(v => v.Id),
            ctx.AllReserves.ToDictionary(v => v.Id),
            ctx.MeetingTypes.ToDictionary(v => v.Id),
            subjectChipColorFor: _subjectColors.ColorFor,
            deliveryTypeLookup: ctx.DeliveryTypes.ToDictionary(v => v.Id));
        placeholder.IsBeingCreated = true;
        return placeholder;
    }

    /// <summary>
    /// Constructs a fully configured <see cref="SectionEditViewModel"/> from the shared
    /// <paramref name="ctx"/>. Encapsulates:
    /// <list type="bullet">
    ///   <item>The duplicate-check lambda with the correct <c>excludeId</c>
    ///         (<c>null</c> for inserts, <c>section.Id</c> for updates).</item>
    ///   <item>The save action (insert or update) with error handling and store/list reload.</item>
    /// </list>
    /// </summary>
    /// <param name="section">The section being created or edited.</param>
    /// <param name="isNew">
    ///   <c>true</c> for Add/Copy (calls <c>Insert</c>); <c>false</c> for Edit (calls <c>Update</c>).
    /// </param>
    /// <param name="ctx">Editor context loaded by <see cref="BuildEditorContext"/>.</param>
    /// <param name="semesterId">Semester scoping section-code uniqueness enforcement.</param>
    /// <param name="callerTag">Short label used in error log entries (e.g. "Add", "Edit", "Copy").</param>
    /// <param name="isCopy">True for Copy: the undo step is labelled "Copy ... as ...".</param>
    /// <param name="copyOfHeading">The copied section's heading (Copy only); names the source in the undo step's label.</param>
    /// <returns>A <see cref="SectionEditViewModel"/> ready to be assigned to <see cref="EditVm"/>.</returns>
    private SectionEditViewModel CreateEditVm(
        Section section, bool isNew, EditorContext ctx,
        string semesterId, string callerTag, bool isCopy = false, string? copyOfHeading = null)
    {
        // The Subject chooser follows the subject focus, but always keeps the section's current
        // subject (an edit or a copy), so an untouched section can never lose its course. The Course Number list
        // still shows only the chosen subject's courses.
        var currentSubjectId = section.CourseId is null
            ? null
            : ctx.AllCourses.FirstOrDefault(c => c.Id == section.CourseId)?.SubjectId;
        var chooserSubjects = _focus.SubjectsForChooser(ctx.Subjects, currentSubjectId);

        // The Instructor chooser lists in-focus instructors first and demotes the rest, never dropping anyone.
        var instructorOrder = _focus.OrderInstructorsForChooser(ctx.Instructors);

        var editVm = new SectionEditViewModel(
            section, isNew, isCopy,
            ctx.Courses, chooserSubjects, instructorOrder.Ordered, ctx.Rooms,
            ctx.LegalStartTimes, ctx.IncludeSaturday, ctx.IncludeSunday,
            ctx.SectionTypes, ctx.MeetingTypes, ctx.Campuses,
            ctx.AllTags, ctx.AllResources, ctx.AllReserves,
            ctx.SectionCodePatterns,
            isSectionCodeDuplicate: (courseId, code) =>
                _sectionRepo.ExistsBySectionCode(
                    semesterId, courseId, code,
                    excludeId: isNew ? null : section.Id),
            onSave: async s =>
            {
                try
                {
                    var newHeading = HistoryText.Heading(
                        ctx.AllCourses.FirstOrDefault(c => c.Id == s.CourseId)?.CalendarCode, s.SectionCode);
                    var label = isCopy ? HistoryText.Copy(copyOfHeading ?? newHeading, newHeading)
                        : isNew ? HistoryText.Add(newHeading)
                        : HistoryText.EditLabel(newHeading,
                            _sectionRepo.GetById(s.Id) is { } stored ? SectionEditChanges.Describe(stored, s) : []);
                    _history.RecordOrRun(label, () => { if (isNew) _sectionRepo.Insert(s); else _sectionRepo.Update(s); });
                    CollapseEditor();

                    var semIds = _semesterContext.SelectedSemesters.Select(sem => sem.Semester.Id);

                    // Suppress this VM's own SectionsChanged handler so the section list
                    // is refreshed exactly once (below), rather than twice. The store reload still
                    // notifies the Schedule Grid and Workload Panel.
                    _sectionStore.SectionsChanged -= OnStoreSectionsChanged;
                    _sectionStore.Reload(_sectionRepo, semIds); // notifies Grid + Workload via SectionsChanged
                    _sectionStore.SectionsChanged += OnStoreSectionsChanged;

                    // Fast path: for an edit of an existing section, refresh just that one card in
                    // place (granular Remove+Insert) instead of replacing the whole collection — the
                    // collection swap forces a full ListBox container rebuild and dominated the Apply
                    // cost. New sections fall back to a full rebuild, as do cards not found in the list.
                    if (isNew || !TryUpdateCardInPlace(s))
                        Load(selectSectionId: s.Id);            // full rebuild with post-save selection
                }
                catch (Exception ex)
                {
                    App.Logger.LogError(ex, $"SectionListViewModel.{callerTag}");
                    LastErrorMessage = WriteFailureText.For(ex, "The save could not be completed. Please try again.");
                }
            },
            _blockPatternRepo,
            roomTypes: ctx.RoomTypes,
            defaultBlockLength: ctx.DefaultBlockLength,
            defaultSectionCapacity: AppSettings.Current.DefaultSectionCapacity,
            outOfFocusInstructorIds: instructorOrder.OutOfFocusIds,
            deliveryTypes: ctx.DeliveryTypes);

        // Live conflict notice. The labels are built once here, from
        // the lists the editor already loaded; the semester's sections are read from the store at each check, so a
        // check always sees the latest saved state. Unlike the cards, this also runs in multi-semester mode: the
        // editor's own semester is always well defined.
        var conflictCourseLabels     = BuildCourseCodeLabels(ctx.AllCourses.ToDictionary(c => c.Id));
        var conflictRoomLabels       = BuildRoomLabels(ctx.Rooms.ToDictionary(r => r.Id));
        var conflictInstructorLabels = BuildInstructorLabels(ctx.Instructors.ToDictionary(i => i.Id));
        editVm.CheckConflicts = draft =>
            DraftConflictCheck.Check(
                draft,
                _sectionStore.SectionsBySemester.TryGetValue(semesterId, out var semSections) ? semSections : [],
                conflictRoomLabels, conflictInstructorLabels, conflictCourseLabels);

        // The card's "If applied:" lines: what applying it would change for the access watches, against the results now
        // (the change of this one edit, not the change since the save). Read on the UI thread, worked out off it.
        if (_accessState is not null)
        {
            var access = _accessState;
            editVm.CheckAccess = async (draft, token) =>
            {
                if (!access.Current.Semesters.TryGetValue(semesterId, out var current)) return [];
                // No token on Task.Run, and an empty answer when cancelled: AccessChanges.WhatIf says why it doesn't throw.
                return await Task.Run(() =>
                {
                    if (TermPoint.Services.Access.AccessChanges.WhatIf(
                            current, new TermPoint.Services.Access.Proposal([draft], []), token) is not var (view, changes))
                        return (IReadOnlyList<TermPoint.ViewModels.Access.WhatIfLine>)[];
                    var names = current.Watches.ToDictionary(w => w.Tag.Id, w => w.Tag.Name);
                    return TermPoint.ViewModels.Access.AccessText.WhatIfLines(view, changes, id => names[id]);
                });
            };
        }

        // Wire the Room Availability Browser factory (disabled in multi-semester mode)
        if (!_semesterContext.IsMultiSemesterMode)
        {
            var semDisplay = _semesterContext.SelectedSemesterDisplay;
            if (semDisplay != null)
            {
                var capturedSemId = semesterId;
                var capturedSectionId = isNew ? null : section.Id;
                var capturedRooms = ctx.Rooms;
                var capturedLst = ctx.LegalStartTimes;

                editVm.CreateRoomBrowser = (specs, onAccept, onCancel) =>
                {
                    var sections = _sectionRepo.GetAll(capturedSemId);
                    var meetings = _meetingRepo.GetAll(capturedSemId);
                    var patterns = _blockPatternRepo.GetAll();

                    return new RoomAvailabilityBrowserViewModel(
                        specs,
                        capturedRooms, capturedLst, patterns,
                        sections, meetings, capturedSectionId, excludeMeetingId: null,
                        capturedSemId, semDisplay.Semester.Name, semDisplay.Semester.Color,
                        ghosts => _setGhostBlocks?.Invoke(ghosts),
                        onAccept,
                        onCancel,
                        minCapacity: editVm.CurrentSectionCapacity,
                        campusId: editVm.CurrentSectionCampusId);
                };
            }
        }

        return editVm;
    }

    /// <summary>
    /// Opens the inline Add editor for a new section at the given list index.
    /// The section's SemesterId is already set; the academic year is derived from
    /// <see cref="SemesterContext.SelectedAcademicYear"/> (all selected semesters share one AY).
    /// </summary>
    private void OpenAdd(Section section, int insertIndex)
    {
        if (ExpandedItem is not null) ExpandedItem.IsExpanded = false;

        var ctx = BuildEditorContext();
        if (ctx is null) return;

        var placeholder = BuildPlaceholder(section, ctx);
        if (insertIndex > SectionItems.Count) insertIndex = SectionItems.Count;
        SectionItems.Insert(insertIndex, placeholder);

        var editVm = CreateEditVm(section, isNew: true, ctx, section.SemesterId, callerTag: "Add");
        editVm.RequestClose = () =>
        {
            SectionItems.Remove(placeholder);
            CollapseEditor();
        };

        SelectedItem = null; // Clear selection; the new editor should have focus, not the old selected item
        ExpandedItem = placeholder;
        placeholder.IsExpanded = true;
        EditVm = editVm;
    }

    // ── Edit ───────────────────────────────────────────────────────────────────

    [RelayCommand(CanExecute = nameof(CanWrite))]
    private async Task Edit()
    {
        if (await IsEditorBusy()) return;
        if (SelectedSectionItem is null) return;
        OpenEdit(CloneSection(SelectedSectionItem.Section), isNew: false, listItem: SelectedSectionItem);
    }

    /// <summary>
    /// Relay command wired by LostFocusForwardBehavior in the AXAML. When the Section Code
    /// TextBox (which lives inside a DataTemplate) loses focus, the behavior invokes this
    /// command, which delegates to the active editor's CommitSectionCode(). This validates
    /// the section code for uniqueness and records the validated snapshot that unlocks the
    /// rest of the form (see SectionEditViewModel and the step-gate pattern in CLAUDE.md).
    /// </summary>
    [RelayCommand]
    private void CommitEditSectionCode() => EditVm?.CommitSectionCode();

    /// <summary>Called from the view when a list item is double-tapped.</summary>
    public async Task EditItem(SectionListItemViewModel item)
    {
        SelectedItem = item;

        // Guard: if this item is already open, do nothing.
        // Without this, double-tapping an already-open section's header recreates the
        // SectionEditViewModel, causing ComboBox binding races that blank out selections.
        if (ExpandedItem == item) return;

        // Guard: if a different editor is open, tell the user to close it first.
        if (await IsEditorBusy()) return;

        OpenEdit(CloneSection(item.Section), isNew: false, listItem: item);
    }

    /// <summary>
    /// Called from the grid when a tile is double-clicked.
    /// Selects the item in the list and opens its inline editor.
    /// async void is intentional: this method is assigned as an <see cref="Action{T}"/> delegate
    /// and must match that signature; exceptions are surfaced via the Avalonia dispatcher.
    /// </summary>
    public async void EditSectionById(string sectionId) => await EditSectionByIdAsync(sectionId);

    /// <summary>
    /// The awaitable body of <see cref="EditSectionById"/> (which must be <c>async void</c> to fit an
    /// <see cref="Action{T}"/> delegate): opens the section's editor, or, when the section has no card because it is
    /// outside the chosen subjects, offers to widen them first (see <see cref="EditSectionOutsideChosenSubjects"/>).
    /// Tests await this directly.
    /// </summary>
    /// <param name="sectionId">The id of the double-clicked section.</param>
    internal async Task EditSectionByIdAsync(string sectionId)
    {
        var item = FindCard(sectionId);
        if (item is null)
        {
            // No card: the section is outside the chosen subjects (a grid overlay can show it). Offer to widen them.
            await EditSectionOutsideChosenSubjects(sectionId);
            return;
        }
        await EditItem(item);
    }

    /// <summary>The card showing the section with this id, or null when the list has none (outside the chosen subjects).</summary>
    /// <param name="sectionId">The section id.</param>
    private SectionListItemViewModel? FindCard(string sectionId) =>
        SectionItems.OfType<SectionListItemViewModel>().FirstOrDefault(i => i.Section.Id == sectionId);

    /// <summary>
    /// Handles a double-click on a grid tile whose section has no card because its subject is not one of the
    /// chosen subjects. A section the store does not hold is ignored, as before. An open editor is handled by the
    /// usual guard, with no question asked. Otherwise the user is asked whether to add the section's subject to the
    /// chosen subjects and edit it; Cancel changes nothing at all. When the section's subject cannot be worked out
    /// (unknown course, or a course with no subject) the question offers to show all subjects instead.
    /// <para>
    /// Rule 3 (never lose unsaved work) holds because the focus service itself refuses a change while an editor is
    /// open; if an editor appeared while the question was showing, nothing changes and the usual "finish editing
    /// first" message is shown.
    /// </para>
    /// </summary>
    /// <param name="sectionId">The id of the double-clicked section.</param>
    private async Task EditSectionOutsideChosenSubjects(string sectionId)
    {
        var section = _sectionStore.Sections.FirstOrDefault(s => s.Id == sectionId);
        if (section is null) return;

        if (await IsEditorBusy()) return;

        // Name the section the way its card would, and find its subject.
        var course = section.CourseId is null ? null : _courseRepo.GetById(section.CourseId);
        var heading = SectionListItemViewModel.BuildHeading(course?.CalendarCode, section.SectionCode);
        var subject = string.IsNullOrEmpty(course?.SubjectId) ? null : _subjectRepo.GetById(course!.SubjectId);

        var message = subject is null
            ? $"{heading} isn't in any of your chosen subjects."
            : $"{heading} is in {subject.Name}, which isn't one of your chosen subjects.";
        var confirmLabel = subject is null ? "Show all subjects and edit" : $"Add {subject.Name} and edit";

        if (!await _dialog.Confirm(message, confirmLabel)) return;

        // The service refuses while an editor is open (one may have opened while the question was showing).
        // A successful change rebuilds this list through FocusChanged before the next line runs.
        var changed = subject is null ? _focus.SetFocus(SubjectFocus.All) : _focus.AddSubject(subject.Id);
        if (!changed)
        {
            await IsEditorBusy();
            return;
        }

        var item = FindCard(sectionId);
        if (item is not null) await EditItem(item);
    }

    private void OpenEdit(Section section, bool isNew, SectionListItemViewModel? listItem)
    {
        if (ExpandedItem is not null) ExpandedItem.IsExpanded = false;

        var ctx = BuildEditorContext();
        if (ctx is null) return;

        var editVm = CreateEditVm(section, isNew, ctx, section.SemesterId, callerTag: "Edit");
        editVm.RequestClose = CollapseEditor;
        ExpandedItem = listItem;
        if (listItem is not null) listItem.IsExpanded = true;
        EditVm = editVm;
    }

    // ── Copy ───────────────────────────────────────────────────────────────────

    /// <summary>
    /// Adds a new section immediately below the selected one, in the same semester, with the
    /// source's course, campus and capacity. The section code is derived when possible: the first
    /// configured <see cref="SectionCodePattern"/> (in sort order) that the source code matches
    /// supplies the next unused code in its sequence (<see cref="SectionCodeGenerator.GetNextCode"/>).
    /// If no pattern matches, or the sequence is exhausted, the code is left blank. The editor opens
    /// under the usual step-gate; when course and code are both pre-filled, the editor validates
    /// them at construction, so all fields are editable at once.
    /// The copy starts with no permitted overlaps (<see cref="Section.PermittedOverlaps"/>): a permit names two
    /// particular sections, and the other section does not list the copy.
    /// Does nothing if the editor is busy, nothing is selected, or the source has no semester.
    /// </summary>
    [RelayCommand(CanExecute = nameof(CanWrite))]
    private async Task Copy()
    {
        if (await IsEditorBusy()) return;
        if (SelectedSectionItem is null) return;
        var source = SelectedSectionItem.Section;

        // Copy always stays in the same semester as the source section.
        var semesterId = source.SemesterId;
        if (string.IsNullOrEmpty(semesterId)) return;

        var newSection = new Section
        {
            SemesterId  = semesterId,
            CourseId    = source.CourseId,
            SectionCode = string.Empty,
            CampusId    = source.CampusId,
            Capacity    = source.Capacity,
        };

        // If the source code matches a configured pattern, pre-fill the next available code
        // in that pattern's sequence so the editor opens with all fields already unlocked.
        if (!string.IsNullOrEmpty(source.SectionCode) && !string.IsNullOrEmpty(source.CourseId))
        {
            var patterns = _codePatternRepo.GetAll();
            var matched  = patterns.FirstOrDefault(p =>
                SectionCodeGenerator.MatchesPattern(source.SectionCode, p));
            if (matched is not null)
            {
                var nextCode = SectionCodeGenerator.GetNextCode(
                    matched,
                    code => _sectionRepo.ExistsBySectionCode(semesterId, source.CourseId, code, excludeId: null));
                if (nextCode is not null)
                    newSection.SectionCode = nextCode;
                // If all codes are exhausted, leave blank and let the user enter one.
            }
        }

        OpenCopy(newSection, afterItem: SelectedSectionItem);
    }

    private void OpenCopy(Section section, SectionListItemViewModel afterItem)
    {
        if (ExpandedItem is not null) ExpandedItem.IsExpanded = false;

        var ctx = BuildEditorContext();
        if (ctx is null) return;

        var placeholder = BuildPlaceholder(section, ctx);
        // Insert immediately after the source item
        int insertIndex = SectionItems.IndexOf(afterItem) + 1;
        SectionItems.Insert(insertIndex, placeholder);

        var editVm = CreateEditVm(section, isNew: true, ctx, section.SemesterId, callerTag: "Copy", isCopy: true, copyOfHeading: afterItem.Heading);
        editVm.RequestClose = () =>
        {
            SectionItems.Remove(placeholder);
            CollapseEditor();
        };

        SelectedItem = null; // Clear selection; the new editor should have focus, not the old selected item
        ExpandedItem = placeholder;
        placeholder.IsExpanded = true;
        EditVm = editVm;
    }

    // ── Delete ─────────────────────────────────────────────────────────────────

    [RelayCommand(CanExecute = nameof(CanWrite))]
    private async Task Delete()
    {
        if (SelectedSection is null) return;
        if (!await _dialog.Confirm($"Delete {SelectedSectionItem!.Heading}?")) return;
        if (ExpandedItem?.Section.Id == SelectedSection.Id)
            CollapseEditor();
        try
        {
            var deletedId = SelectedSection.Id;
            var label = HistoryText.Delete(SelectedSectionItem!.Heading);
            _history.RecordOrRun(label, () => _sectionRepo.Delete(deletedId));
            var semIds = _semesterContext.SelectedSemesters.Select(s => s.Semester.Id);
            _sectionStore.Reload(_sectionRepo, semIds); // notifies Grid + Workload via SectionsChanged
            // Load() on this VM is also triggered by the SectionsChanged subscription
        }
        catch (Exception ex)
        {
            App.Logger.LogError(ex, "SectionListViewModel.Delete");
            LastErrorMessage = WriteFailureText.For(ex, "The delete could not be completed. Please try again.");
        }
    }

    // ── Error Banner ───────────────────────────────────────────────────────────

    [RelayCommand]
    public void DismissError() => LastErrorMessage = null;

    // ── Editor Collapse ────────────────────────────────────────────────────────

    private void CollapseEditor()
    {
        EditVm?.RoomBrowserVm?.CancelCommand.Execute(null);
        if (ExpandedItem is not null) ExpandedItem.IsExpanded = false;
        ExpandedItem = null;
        EditVm = null;
    }

    /// <summary>
    /// Returns <c>true</c> and shows a blocking error dialog if an inline editor is already
    /// open, signalling the caller to abort its open attempt. Returns <c>false</c> when no
    /// editor is active and it is safe to proceed.
    /// </summary>
    private async Task<bool> IsEditorBusy()
    {
        var subject = OpenCardHeading;
        if (subject is null) return false;
        LastErrorMessage =
            $"You are currently editing {subject}. " +
            "Please save or close the section editor before editing another section. " +
            "Use Apply (or Enter) to save your changes, or press Cancel (or Esc) to discard them.";
        return true;
    }

    // ── Disposal ──────────────────────────────────────────────────────────────

    /// <summary>
    /// Unsubscribes from all singleton event sources to prevent memory leaks
    /// when the DI container is rebuilt (e.g. on database switch).
    /// </summary>
    public void Dispose()
    {
        _lockService.LockStateChanged -= OnLockStateChanged;
        _semesterContext.PropertyChanged -= OnSemesterContextChanged;
        _sectionStore.SectionsChanged -= OnStoreSectionsChanged;
        _sectionStore.SelectionChanged -= OnStoreSelectionChanged;
        _sectionStore.FilteredIdsChanged -= ApplyFilterHighlights;
        AppSettings.SettingChanged -= OnAppSettingChanged;
        _focus.FocusChanged -= Reload;
        _subjectColors.Changed -= RefreshSubjectChips;
        _marks.Changed -= ApplyMarks;
    }

    // ── Debug / Dev ────────────────────────────────────────────────────────────

#if DEBUG
    /// <summary>
    /// DEV ONLY — forces a load failure so the error banner can be tested visually.
    /// Remove before shipping.
    /// </summary>
    [RelayCommand]
    public void SimulateLoadError()
    {
        App.Logger.LogError(new InvalidOperationException("Simulated section list load error"), "SimulateLoadError");
        SectionItems = new();
        LastErrorMessage = "An error occurred loading the section list. See logs for details.";
    }

#endif

    // ── Helpers ────────────────────────────────────────────────────────────────

    /// <summary>
    /// Makes a deep copy of <paramref name="s"/> for the inline editor to work on, so that Cancel
    /// leaves the list's own copy untouched. Every persisted field, including the fields of each
    /// nested meeting, instructor assignment and reserve, must be copied here, because the editor
    /// is seeded from the clone and Save writes the whole clone back to the database: a field
    /// that is missed is silently wiped on Apply. (<c>Level</c> is the one exception: Save
    /// re-derives it from the course.) <c>SectionCloneTests</c> enforces this by reflection, so
    /// adding a property to <see cref="Section"/> or its child types without copying it here fails
    /// that test. Internal rather than private so tests can verify it.
    /// <para>
    /// "Every persisted field" includes <see cref="PersistedRecord.ExtensionData"/>: the unknown JSON
    /// fields a newer app version may have stored. They are copied (into new dictionaries) for the
    /// section and for each nested meeting, assignment and reserve, via
    /// <see cref="PersistedRecordExtensions.WithExtensionDataFrom{T}"/>. The values are immutable
    /// <see cref="System.Text.Json.JsonElement"/> snapshots, so copying the entries is enough.
    /// Without this, the first Apply by an older client would delete those fields.
    /// </para>
    /// </summary>
    /// <param name="s">The section to copy.</param>
    /// <returns>A new <see cref="Section"/> with the same id and field values and fresh child lists.</returns>
    internal static Section CloneSection(Section s) => new Section
    {
        Id              = s.Id,
        SemesterId      = s.SemesterId,
        CourseId        = s.CourseId,
        InstructorAssignments = s.InstructorAssignments
            .Select(a => new InstructorAssignment { InstructorId = a.InstructorId, Workload = a.Workload }
                .WithExtensionDataFrom(a))
            .ToList(),
        SectionCode     = s.SectionCode,
        Notes           = s.Notes,
        Capacity        = s.Capacity,
        // The editor works on this clone, so the flag must be carried over: the editor's Flag
        // dropdown is seeded from it, and Save writes the whole clone back to the database.
        Flag            = s.Flag,
        Schedule        = s.Schedule.Select(d => d.Clone()).ToList(),
        SectionTypeId   = s.SectionTypeId,
        DeliveryTypeId  = s.DeliveryTypeId,
        CampusId        = s.CampusId,
        TagIds          = new List<string>(s.TagIds),
        ResourceIds     = new List<string>(s.ResourceIds),
        Reserves        = s.Reserves.Select(r => new SectionReserve
            { ReserveId = r.ReserveId, Code = r.Code }.WithExtensionDataFrom(r)).ToList(),
        // Kept, unlike the Copy command: the editor's Save and the grid's meeting moves write this clone back, and a
        // moved section keeps its permits (they name the same two sections).
        PermittedOverlaps = s.PermittedOverlaps.Select(p => new PermittedOverlap
            { SectionId = p.SectionId }.WithExtensionDataFrom(p)).ToList(),
    }.WithExtensionDataFrom(s);
}
