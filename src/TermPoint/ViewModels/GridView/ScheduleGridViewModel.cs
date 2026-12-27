using Avalonia;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TermPoint.Data.Repositories;
using TermPoint.Models;
using TermPoint.Services;
using TermPoint.Services.Access;
using TermPoint.Services.Access.Guidance;
using TermPoint.ViewModels.Access;
using TermPoint.ViewModels.Management;
using System.Threading.Tasks;

namespace TermPoint.ViewModels.GridView;

/// <summary>
/// Represents one semester-line pill. Carries the semester's name and stored hex color only;
/// the view resolves brushes at render time via <see cref="SemesterBrushResolver"/> so that
/// no Avalonia.Media types leak into the ViewModel layer.
/// </summary>
/// <param name="DisplayText">Label shown inside the pill (usually the semester name).</param>
/// <param name="SemesterName">Semester name, used as fallback key for name-based color lookup.</param>
/// <param name="HexColor">Explicit hex color (e.g. "#C65D1E"); takes priority over the name fallback.</param>
public record SemesterLineSegment(string DisplayText, string SemesterName, string HexColor);

public partial class ScheduleGridViewModel : ViewModelBase
{
    private readonly ISectionRepository _sectionRepo;
    private readonly ICourseRepository _courseRepo;
    private readonly IInstructorRepository _instructorRepo;
    private readonly IRoomRepository _roomRepo;
    private readonly ISubjectRepository _subjectRepo;
    private readonly ISchedulingEnvironmentRepository _propertyRepo;
    private readonly ICampusRepository _campusRepo;
    private readonly SemesterContext _semesterContext;
    private readonly AcademicUnitService _academicUnitService;
    private readonly SectionStore _sectionStore;
    private readonly MeetingStore _meetingStore;
    private readonly IMeetingRepository _meetingRepo;
    private readonly GridChangeNotifier _changeNotifier;
    private readonly IInstructorCommitmentRepository _commitmentRepo;
    private readonly WriteLockService _lockService;
    private readonly SharedScheduleService _sharedScheduleService;
    private readonly ISectionCardState _cardState;
    private readonly SectionHistory? _history;
    private readonly ILegalStartTimeRepository _legalStartTimeRepo;

    /// <summary>
    /// The text of the "finish editing first" message a refused drag put in <see cref="LastErrorMessage"/>, so
    /// <see cref="OnOpenCardChanged"/> clears exactly that message and never a different error that replaced it.
    /// Null when no such message is showing.
    /// </summary>
    private string? _dragRefusalMessage;

    /// <summary>
    /// The subject focus. Pass 1 asks it whether a section is in focus; overlays, meetings, shared
    /// schedules and ghosts never do (see <see cref="BuildFilteredBlocks"/> and <see cref="BuildOverlayBlocks"/>).
    /// </summary>
    private readonly FocusService _focus;
    private readonly AccessState _accessState;

    /// <summary>
    /// The open access watch, or null when the grid was built without one (the tests). While a watch is open the grid
    /// shows its sections and draws each as the watch sees it (<see cref="ApplyAccessPicture"/>); it redraws on
    /// <see cref="AccessPicture.Changed"/>.
    /// </summary>
    private readonly AccessPicture? _picture;

    /// <summary>
    /// Subject colours (colour by subject). Every section block is stamped
    /// with <see cref="SubjectColorPresenter.ColorFor"/>, and the grid reloads once on
    /// <see cref="SubjectColorPresenter.Changed"/>.
    /// </summary>
    private readonly SubjectColorPresenter _subjectColors;

    /// <summary>
    /// Tracks the set of semester IDs from the last reload so <see cref="ReloadCore"/>
    /// can detect when the semester selection has changed and clear the filter state.
    /// </summary>
    private string _lastSemesterKey = string.Empty;

    /// <summary>
    /// Ghost blocks from the Room Availability Browser. When set, these are appended
    /// to the block list during <see cref="ReloadCore"/> and rendered as semi-transparent
    /// candidate tiles on the grid.
    /// </summary>
    private List<GhostBlock>? _ghostBlocks;

    [ObservableProperty] private GridData _gridData = GridData.Empty;

    /// <summary>
    /// The day-grid caption depends on <see cref="GridData"/> (which days are shown), so it changes whenever the
    /// grid is replaced (collapse days, task 3).
    /// </summary>
    /// <param name="value">The new grid (unused).</param>
    partial void OnGridDataChanged(GridData value) => OnPropertyChanged(nameof(FoldedDaysCaption));
    [ObservableProperty] private IReadOnlySet<string> _selectedSectionIds = new HashSet<string>();
    [ObservableProperty] private string? _lastErrorMessage;

    /// <summary>
    /// Font size applied to section label text inside tiles. Initialised from
    /// <see cref="AppSettings.TileFontSize"/> at startup; the user may override it
    /// per-session via the in-grid selector without affecting the persisted preference.
    /// </summary>
    [ObservableProperty] private double _tileFontSize;

    /// <summary>Font size options shown in the tile font size selector (Preferences and in-grid).</summary>
    public static IReadOnlyList<double> FontSizeOptions { get; } = [8, 9, 10, 11, 12];

    /// <summary>Display name of the selected semester, e.g. "2025-2026 — Fall"</summary>
    [ObservableProperty] private string _semesterLine = string.Empty;

    /// <summary>Colored semester segments for the semester line (each semester with its background color).</summary>
    [ObservableProperty] private List<SemesterLineSegment> _semesterLineSegments = [];

    /// <summary>Selected subject filter names, e.g. "History · Mathematics". Empty when no subject filter active.</summary>
    [ObservableProperty] private string _subjectFilterSummary = string.Empty;


    /// <summary>Academic Unit name, e.g. "College of Arts & Sciences"</summary>
    [ObservableProperty] private string _academicUnitName = string.Empty;

    /// <summary>Filter state. Exposed so the view can bind to it.</summary>
    public GridFilterViewModel Filter { get; } = new();

    /// <summary>Shared schedule strip state (collapsible info panel above the grid).</summary>
    public SharedScheduleStripViewModel SharedScheduleStrip { get; private set; } = null!;

    /// <summary>Header badge text, e.g. "Shared: Chemistry (12) · Biology (8)". Empty when none loaded.</summary>
    [ObservableProperty] private string _sharedScheduleBadge = string.Empty;

    /// <summary>
    /// The sections marked with a bright frame (never saved). A singleton shared with the Section List (which frames
    /// the marked cards); it is rebuilt with the service container whenever another database is opened, so marks
    /// vanish exactly then.
    /// </summary>
    public SectionMarks Marks { get; }

    /// <summary>State for the right-click context menu on section tiles.</summary>
    public SectionContextMenuViewModel ContextMenu { get; }

    /// <summary>The "I need to move this" route (Access guidance), shared with the Access tab, which shows its page.</summary>
    public GuidanceRouteViewModel Route { get; }

    /// <summary>State for the right-click menu on a day header or a folded day's strip (collapse days).</summary>
    public DayHeaderMenuViewModel DayHeaderMenu { get; }

    /// <summary>
    /// True when the write lock is held by this instance and write-capable UI
    /// (such as the right-click context menu) should be available.
    /// </summary>
    public bool IsWriteEnabled => _lockService.IsWriter;

    // ── Licensing status (read once at construction, displayed in footer) ────

#if !BROWSER
    /// <summary>Text shown in the footer bar, e.g. "Licensed to: UBC Geography" or "Trial: 23 days remaining".</summary>
    public string LicenseStatusText => FormatLicenseStatus();

    /// <summary>True when the footer should show a clickable purchase link.</summary>
    public bool ShowPurchaseLink => App.LicenseStatus.ShowPurchasePrompt;

    [RelayCommand]
    private static void OpenPurchaseLink() => PlatformProcess.OpenUri("https://termpoint.ca/license");

    private static string FormatLicenseStatus()
    {
        var status = App.LicenseStatus;
        var licensee = status.DepartmentName != null && status.InstitutionName != null
            ? $"{status.DepartmentName}, {status.InstitutionName}"
            : status.DepartmentName;

        return status.Reason switch
        {
            Licensing.AccessReason.Licensed when licensee != null && status.ExpiryDate.HasValue
                => $"Licensed to: {licensee} (expires {status.ExpiryDate.Value:MMM d, yyyy})",
            Licensing.AccessReason.Licensed when licensee != null
                => $"Licensed to: {licensee}",
            Licensing.AccessReason.Licensed
                => "Licensed",
            Licensing.AccessReason.Trial when status.DaysRemaining == 1
                => "Trial: 1 day remaining",
            Licensing.AccessReason.Trial when status.DaysRemaining.HasValue
                => $"Trial: {status.DaysRemaining} days remaining",
            Licensing.AccessReason.Trial
                => "Trial",
            Licensing.AccessReason.Expired
                => "License expired",
            Licensing.AccessReason.Unlicensed
                => "Trial ended",
            _ => string.Empty
        };
    }
#else
    public string LicenseStatusText => string.Empty;
    public bool ShowPurchaseLink => false;
#endif

    public ScheduleGridViewModel(
        ISectionRepository sectionRepo,
        ICourseRepository courseRepo,
        IInstructorRepository instructorRepo,
        IRoomRepository roomRepo,
        ISubjectRepository subjectRepo,
        ISchedulingEnvironmentRepository propertyRepo,
        ICampusRepository campusRepo,
        SemesterContext semesterContext,
        AcademicUnitService academicUnitService,
        SectionStore sectionStore,
        MeetingStore meetingStore,
        IMeetingRepository meetingRepo,
        GridChangeNotifier changeNotifier,
        IInstructorCommitmentRepository commitmentRepo,
        WriteLockService lockService,
        SharedScheduleService sharedScheduleService,
        FocusService focus,
        SubjectColorPresenter subjectColors,
        IBlockPatternRepository blockPatternRepo,
        ISectionCardState cardState,
        ILegalStartTimeRepository legalStartTimeRepo,
        SectionMarks marks,
        AccessState accessState,
        AccessPicture? picture = null,
        SectionHistory? history = null,
        GuidanceRouteViewModel? route = null)
    {
        _history = history;
        Marks = marks;
        _accessState = accessState;
        _picture = picture;
        _cardState = cardState;
        _legalStartTimeRepo = legalStartTimeRepo;
        _sectionRepo = sectionRepo;
        _courseRepo = courseRepo;
        _instructorRepo = instructorRepo;
        _roomRepo = roomRepo;
        _subjectRepo = subjectRepo;
        _propertyRepo = propertyRepo;
        _campusRepo = campusRepo;
        _semesterContext = semesterContext;
        _academicUnitService = academicUnitService;
        _sectionStore = sectionStore;
        _meetingStore = meetingStore;
        _meetingRepo = meetingRepo;
        _changeNotifier = changeNotifier;
        _commitmentRepo = commitmentRepo;
        _tileFontSize = AppSettings.Current.TileFontSize;
        _lockService = lockService;
        _sharedScheduleService = sharedScheduleService;
        _focus = focus;
        _subjectColors = subjectColors;
        SharedScheduleStrip = new SharedScheduleStripViewModel(sharedScheduleService);

        // After a context-menu save, refresh the shared section cache so all views
        // (including this one via SectionsChanged below) reload in one shot.
        Route = route ?? new GuidanceRouteViewModel(accessState, instructorRepo, roomRepo, history: history);
        ContextMenu = new SectionContextMenuViewModel(sectionRepo, ReloadSectionStore, lockService, cardState, Marks, picture, history,
            Filter.ShowSectionsWithTags, StartRoute, RouteOffered);

        // The "finish editing first" message a refused drag shows goes away when the card closes.
        _cardState.OpenCardChanged += OnOpenCardChanged;

        // The day-header menu reads the block patterns each time it opens (so Settings edits show) and calls this
        // view model's fold commands.
        DayHeaderMenu = new DayHeaderMenuViewModel(this, blockPatternRepo);

        LoadAcademicUnitName();

        _academicUnitService.NameChanged += name => AcademicUnitName = name;

        Filter.FilterChanged += Reload;

        // Reload whenever sections or meetings change (inserts, updates, deletes from any source).
        _sectionStore.SectionsChanged += Reload;
        _meetingStore.MeetingsChanged += Reload;

        // GridChangeNotifier handles non-section content changes (commitment CRUD,
        // legal start time edits) that require a grid refresh.
        _changeNotifier.GridContentChanged += Reload;

        // Re-sort the instructor filter/overlay lists in place (no full reload needed).
        _changeNotifier.InstructorSortChanged += Filter.ResortInstructors;

        // Reload grid when shared schedules are imported or dismissed.
        _sharedScheduleService.Changed += Reload;

        // The grid follows the subject focus: a focus change clears any folded days (Q2a), then redraws. FocusService
        // is a constructor dependency, so DI built it first and its own SectionsChanged handler (which drops its
        // caches) runs before our OnFocusChanged -> Reload. (This view model is never unsubscribed; it lives as long
        // as the services of one database open.)
        _focus.FocusChanged += OnFocusChanged;

        // Subject colours changed (a colour, the display mode, or colours turning on or off): redraw the markers with
        // one full reload (P5-5). The presenter is a constructor dependency, so it subscribed to SectionsChanged and
        // FocusChanged before this view model did and answers ColorFor from fresh caches in those reloads too.
        _subjectColors.Changed += Reload;

        // The open access watch: opening, closing, a tick, a pin and stepping all redraw the grid.
        // The picture is a constructor dependency, so it dropped its cache on AccessState.Changed before any reload here.
        // Subscribed first, so the filter bar is set before this view model reloads for the same change.
        if (_picture is not null) _ = new AccessWatchFilter(_picture, Filter);
        if (_picture is not null) _picture.Changed += Reload;

        // Keep SelectedSectionIds in sync with the store's single source of truth.
        _sectionStore.SelectionChanged += ids => SelectedSectionIds = ids;

        Reload();
    }

    private void LoadAcademicUnitName()
    {
        var unit = _academicUnitService.GetUnit();
        AcademicUnitName = unit?.Name ?? string.Empty;
    }

    /// <summary>
    /// Called by the view on a plain left-click on a tile.
    /// Replaces the selection with this single section.
    /// </summary>
    [RelayCommand]
    public void SelectSection(string sectionId) => _sectionStore.SetSelection(sectionId);

    /// <summary>
    /// Called by the view on a Ctrl+Click on a tile.
    /// Adds the section to the selection if absent, or removes it if already present.
    /// </summary>
    [RelayCommand]
    public void ToggleSection(string sectionId) => _sectionStore.ToggleSelection(sectionId);

    /// <summary>
    /// Invoked by the view when an entry is double-clicked.
    /// Set by SectionListViewModel to open the section editor.
    /// </summary>
    /// <summary>
    /// Invoked when the user double-clicks a section tile in the grid.
    /// Wired by <c>MainWindow.axaml.cs</c> to <c>SectionListViewModel.EditSectionById</c>.
    /// </summary>
    public Action<string>? EditRequested { get; set; }

    /// <summary>
    /// Invoked when the user double-clicks a meeting tile in the grid.
    /// Wired by <c>MainWindow.axaml.cs</c> to <c>MeetingListViewModel.EditMeetingById</c>.
    /// </summary>
    public Action<string>? MeetingEditRequested { get; set; }

    /// <summary>
    /// Loads context menu data for the right-clicked tile entry.
    /// Called from the view's PointerPressed handler before opening the popup.
    /// </summary>
    /// <param name="sectionId">The section the tile belongs to.</param>
    /// <param name="day">Day of the clicked meeting.</param>
    /// <param name="startMinutes">Start of the clicked meeting, in minutes from midnight.</param>
    /// <param name="meetingIndex">Index of the clicked meeting in the section's schedule, or -1 when unknown.</param>
    public void PrepareContextMenu(string sectionId, int day, int startMinutes, int meetingIndex = -1)
    {
        var section = _sectionRepo.GetById(sectionId);
        if (section is null) return;

        // Same grouping as the section editor's instructor chooser: in-focus instructors first, the
        // rest dimmed under "Other instructors". Nobody is dropped.
        var order       = _focus.OrderInstructorsForChooser(_instructorRepo.GetAll());
        var rooms       = _roomRepo.GetAll();
        var tags        = _propertyRepo.GetAll(SchedulingEnvironmentTypes.Tag);
        var types       = _propertyRepo.GetAll(SchedulingEnvironmentTypes.SectionType);
        var deliveryTypes = _propertyRepo.GetAll(SchedulingEnvironmentTypes.DeliveryType);
        var calCode     = section.CourseId is null ? null : _courseRepo.GetById(section.CourseId)?.CalendarCode;
        var heading     = calCode is null ? section.SectionCode : $"{calCode} {section.SectionCode}";

        ContextMenu.Load(section, day, startMinutes, order.Ordered, rooms, tags, order.OutOfFocusIds, meetingIndex,
            heading, types, deliveryTypes);
    }

    [RelayCommand]
    public void DismissError() => LastErrorMessage = null;

    /// <summary>
    /// Refreshes the shared section cache for the selected semesters after a save made from the grid (the context
    /// menu or a drag), so every view, this one included through <c>SectionsChanged</c>, reloads in one shot.
    /// Closes an open section card, so callers check <see cref="OpenCardMessages.WhyRefused"/> first.
    /// </summary>
    /// <param name="editedSectionId">
    /// The one existing section the save changed, so the section list replaces just its card instead of rebuilding
    /// every card (seconds with many subjects in focus); null when several sections changed (a swap).
    /// </param>
    private void ReloadSectionStore(string? editedSectionId)
    {
        var semIds = _semesterContext.SelectedSemesters.Select(s => s.Semester.Id);
        _sectionStore.Reload(_sectionRepo, semIds, editedSectionId);
    }

    /// <summary>
    /// A section card opened or closed. Once none is open, clears the drag-refusal message if it is still the one
    /// showing (a different error that replaced it stays).
    /// </summary>
    private void OnOpenCardChanged()
    {
        if (_cardState.OpenCardHeading is not null || _dragRefusalMessage is null) return;
        if (LastErrorMessage == _dragRefusalMessage) LastErrorMessage = null;
        _dragRefusalMessage = null;
    }

    /// <summary>
    /// Shows the "finish editing first" message for a drag that was refused because a card is open.
    /// </summary>
    /// <param name="heading">Heading of the open card.</param>
    private void ShowDragRefusal(string heading)
    {
        _dragRefusalMessage = OpenCardMessages.FinishFirstToDrag(heading);
        LastErrorMessage = _dragRefusalMessage;
    }

    /// <summary>
    /// Starts dragging one meeting of a section tile. Refused (null) in read-only mode, while a section card is open
    /// (the grid's message bar then says to finish editing first) and when the section or meeting no longer exists.
    /// </summary>
    /// <param name="sectionId">The section the tile belongs to.</param>
    /// <param name="meetingIndex">Index of the dragged meeting in the section's schedule (carried on the tile).</param>
    /// <returns>The drag session, or null when the tile must not lift.</returns>
    public MeetingDragSession? TryBeginMeetingDrag(string sectionId, int meetingIndex)
    {
        if (!IsWriteEnabled) return null;

        if (_cardState.OpenCardHeading is { } heading)
        {
            ShowDragRefusal(heading);
            return null;
        }

        var section = _sectionRepo.GetById(sectionId);
        if (section is null || meetingIndex < 0 || meetingIndex >= section.Schedule.Count) return null;

        var ayId = _semesterContext.SelectedAcademicYear?.Id;
        IReadOnlyList<LegalStartTime> legal = string.IsNullOrEmpty(ayId) ? [] : _legalStartTimeRepo.GetAll(ayId);
        return new MeetingDragSession(sectionId, meetingIndex, section.Schedule, legal);
    }

    /// <summary>
    /// Saves a drop. Does nothing (false) unless the drop would change the schedule, we hold the write lock, no
    /// section card is open (re-checked here: one may have opened since the lift) and the section's stored meetings
    /// still equal the ones the drag started from. The section is edited in place and saved through the repository,
    /// exactly as the right-click menu does, then the store is reloaded and the section selected.
    /// </summary>
    /// <param name="session">The drag that is ending.</param>
    /// <param name="preview">The preview at the drop position.</param>
    /// <param name="swap">
    /// The partner of a swap the route promised (<see cref="GuidanceRouteViewModel.SwapFor"/>), or null. Its meeting moves
    /// in the same undo step as the dragged one. Refused (false, nothing saved) when the partner is missing or its
    /// meeting no longer sits at the spot the dragged meeting is going to.
    /// </param>
    /// <returns>True when the section (and a swap's partner) was saved.</returns>
    public bool CommitMeetingDrag(MeetingDragSession session, MeetingDragPreview preview, SwapPartner? swap = null)
    {
        if (!preview.CanDrop || !IsWriteEnabled) return false;

        if (_cardState.OpenCardHeading is { } heading)
        {
            ShowDragRefusal(heading);
            return false;
        }

        var section = _sectionRepo.GetById(session.SectionId);
        if (section is null || !session.MatchesSnapshot(section.Schedule))
        {
            App.Logger.LogWarning(
                $"Meeting drag dropped without saving: section {session.SectionId} changed (or vanished) after the meeting was lifted.");
            return false;
        }

        // The label compares the stored meetings (equal to the drag's snapshot) with the dropped ones, before assigning.
        var moves = MeetingMove.Between(section.Schedule, preview.Result.Schedule!);
        var courseCode = section.CourseId is null ? null : _courseRepo.GetById(section.CourseId)?.CalendarCode;
        var label = HistoryText.Move(HistoryText.Heading(courseCode, section.SectionCode), moves);
        var newSchedule = preview.Result.Schedule!;
        Section? partner = null;
        if (swap is not null)
        {
            partner = _sectionRepo.GetById(swap.SectionId);
            var meeting = partner is not null && swap.MeetingIndex < partner.Schedule.Count ? partner.Schedule[swap.MeetingIndex] : null;
            var landing = newSchedule[session.MeetingIndex];
            if (meeting is null || meeting.Day != landing.Day || meeting.StartMinutes != landing.StartMinutes
                || meeting.DurationMinutes != landing.DurationMinutes)
            {
                App.Logger.LogWarning(
                    $"Meeting swap dropped without saving: section {swap.SectionId} changed (or vanished) after the swap was offered.");
                return false;
            }
            var partnerCode = partner!.CourseId is null ? null : _courseRepo.GetById(partner.CourseId)?.CalendarCode;
            label += " and " + HistoryText.Move(HistoryText.Heading(partnerCode, partner.SectionCode),
                MeetingMove.Between(partner.Schedule, swap.Schedule));
            partner.Schedule = swap.Schedule.Select(m => m.Clone()).ToList();
        }
        section.Schedule = newSchedule;
        _history.RecordOrRun(label, () =>
        {
            _sectionRepo.Update(section);
            if (partner is not null) _sectionRepo.Update(partner);
        });
        ReloadSectionStore(partner is null ? section.Id : null);
        SelectSection(section.Id);
        return true;
    }

    /// <summary>
    /// The semester access results that hold a section, or null. Reading <see cref="AccessState.Current"/> may recompute
    /// the results after a change.
    /// </summary>
    /// <param name="sectionId">The section's id.</param>
    /// <returns>The semester's results, or null when the section is in none.</returns>
    private SemesterAccess? SemesterOf(string sectionId) =>
        _accessState.Current.Semesters.Values.FirstOrDefault(s => s.Inputs.Sections.Any(x => x.Id == sectionId));

    /// <summary>
    /// Set by the view when it opens a tile's right-click menu: whether Alt was held, so "I need to move this" starts
    /// with the map of the meeting's pattern (every meeting of the section starting at the same time) rather than the
    /// meeting alone (Greg, 2026-12-15).
    /// </summary>
    public bool RouteStartsAsPattern { get; set; }

    /// <summary>Whether the context menu offers "I need to move this" for a section: it is in a semester with at least one watch.</summary>
    /// <param name="sectionId">The section's id.</param>
    /// <returns><c>true</c> when a route can be started.</returns>
    private bool RouteOffered(string sectionId)
    {
        try { return SemesterOf(sectionId) is { Watches.Count: > 0 }; }
        catch (Exception ex)
        {
            App.Logger.LogError(ex, "ScheduleGridViewModel.RouteOffered");
            return false;
        }
    }

    /// <summary>
    /// Starts an "I need to move this" route for a meeting (the context menu's item): finds the semester's access
    /// results and the academic year's legal start times, and hands them to <see cref="Route"/>. Does nothing when the
    /// section or meeting is gone. Never saves anything.
    /// </summary>
    /// <param name="sectionId">The section.</param>
    /// <param name="meetingIndex">The meeting's index in its schedule.</param>
    private void StartRoute(string sectionId, int meetingIndex)
    {
        // RouteStartsAsPattern: Alt was held on the right-click that opened the menu (set by the view).
        try
        {
            var semester = SemesterOf(sectionId);
            var section = semester?.Inputs.Sections.FirstOrDefault(s => s.Id == sectionId);
            if (semester is null || section is null || meetingIndex < 0 || meetingIndex >= section.Schedule.Count) return;
            var ayId = _semesterContext.SelectedAcademicYear?.Id;
            IReadOnlyList<LegalStartTime> legal = string.IsNullOrEmpty(ayId) ? [] : _legalStartTimeRepo.GetAll(ayId);
            var meeting = section.Schedule[meetingIndex];
            Route.Start(semester, sectionId, meetingIndex, legal,
                GuidanceText.Heading(GuidanceRouteViewModel.SectionName(semester.Inputs, section), meeting.Day, meeting.StartMinutes),
                moveAlone: !RouteStartsAsPattern);
        }
        catch (Exception ex)
        {
            App.Logger.LogError(ex, "ScheduleGridViewModel.StartRoute");
        }
    }

    // ── The drag line (Access Analyzer piece G, round 7b) ───────────────────────────────────────────

    /// <summary>
    /// The Access lines for where a held meeting would land ("Access: Enviro Y2 would have no full slate."), shown
    /// in a box under the drag's time label, by the pointer: one line for every watch covering the section, changed or
    /// not ("still 34 full slates"), so the box is never silent for a watched section; empty when no watch covers it.
    /// </summary>
    [ObservableProperty] private IReadOnlyList<WhatIfLine> _dragAccessLines = [];

    /// <summary>True when <see cref="DragAccessLines"/> holds bad news (the bar gets the attention border); false for good news only.</summary>
    [ObservableProperty] private bool _dragAccessIsBad;

    /// <summary>The schedule the latest what-if was asked for, so a pointer move to the same snapped spot asks nothing.</summary>
    private List<SectionDaySchedule>? _dragAccessAsked;
    /// <summary>Cancels the what-if in flight when the spot changes or the drag ends.</summary>
    private CancellationTokenSource? _dragAccessCancel;

    /// <summary>
    /// The held meeting moved to a new spot: works out, off the UI thread, what a drop there would do to the watches
    /// covering the section, and shows it in <see cref="DragAccessLines"/>. Only the newest spot's answer is shown;
    /// an older one still running is cancelled or dropped. The drop itself is unchanged (it saves, and the save makes
    /// the notices). Why a background task: measured on UBC, one what-if is under 2 ms nine times in ten but up to
    /// 160 ms on a few sections, which would stutter the drag (item notes, "Drag what-if measured").
    /// </summary>
    /// <param name="session">The drag.</param>
    /// <param name="preview">What a drop at the current spot would do.</param>
    public void UpdateDragAccess(MeetingDragSession session, MeetingDragPreview preview)
    {
        // The route's drag map replaces this box (the route judges the spot with the full verdict in its own bar).
        if (Route.IsActive) { ShowDragAccess([], false); return; }
        var schedule = preview.CanDrop ? preview.Result.Schedule : null;
        if (schedule is not null && _dragAccessAsked is not null && SameMeetings(schedule, _dragAccessAsked)) return;
        CancelDragAccess();
        _dragAccessAsked = schedule;
        if (schedule is null) { ShowDragAccess([], false); return; }

        SemesterAccess? saved;
        Section? section;
        try
        {
            saved = _accessState.Current.Semesters.Values
                .FirstOrDefault(s => s.Inputs.Sections.Any(x => x.Id == session.SectionId));
            section = saved?.Inputs.Sections.First(x => x.Id == session.SectionId);
        }
        catch (Exception ex)
        {
            App.Logger.LogError(ex, "ScheduleGridViewModel.UpdateDragAccess");
            return;
        }
        if (saved is null || section is null || !saved.Watches.Any(w => section.TagIds.Contains(w.Tag.Id)))
        {
            ShowDragAccess([], false);
            return;
        }

        var moved = SectionListViewModel.CloneSection(section);
        moved.Schedule = schedule;
        var cancel = new CancellationTokenSource();
        _dragAccessCancel = cancel;
        // The watches' students figures now, read here on the UI thread (worked out in the background after each change).
        var hostedNow = saved.Watches.ToDictionary(w => w.Tag.Id, w => _accessState.HostedOf(saved.SemesterId, w.Tag.Id));
        _ = RunDragAccessAsync(saved, moved, cancel, hostedNow);
    }

    /// <summary>
    /// Runs one what-if on the thread pool and, back on the caller's thread, shows its lines if it is still the
    /// newest. Never throws: a failure is logged and leaves the bar as it was.
    /// </summary>
    /// <param name="saved">The semester's saved results.</param>
    /// <param name="moved">The dragged section with its meetings where the drop would put them.</param>
    /// <param name="cancel">This what-if's cancellation; it is the newest while it is <see cref="_dragAccessCancel"/>.</param>
    /// <param name="hostedNow">Each watch's students figure now (null where not known), compared with the figure after the drop.</param>
    /// <returns>A task that completes when the lines are shown or dropped.</returns>
    private async Task RunDragAccessAsync(SemesterAccess saved, Section moved, CancellationTokenSource cancel,
        IReadOnlyDictionary<string, WatchHosted?> hostedNow)
    {
        var token = cancel.Token;
        try
        {
            // No token on Task.Run: a cancelled what-if returns null rather than throwing (AccessChanges.WhatIf says why).
            var answer = await Task.Run(() =>
            {
                if (AccessChanges.WhatIf(saved, new Proposal([moved], []), token) is not var (view, changes)) return null;
                var names = saved.Watches.ToDictionary(w => w.Tag.Id, w => w.Tag.Name);
                // The students figure after the drop, for the touched watches only (Greg, 2026-12-21: it leads the line
                // in place of the full slates); a line is bad when its watch would hold fewer.
                var touched = changes.Select(c => c.WatchId).ToHashSet(StringComparer.Ordinal);
                var then = SeatCheck.MostHosted(view, saved.Watches.Where(w => touched.Contains(w.Tag.Id)).Select(w => w.Watch).ToList())
                    .ToDictionary(h => h.WatchId);
                if (token.IsCancellationRequested) return null;
                var lines = AccessText.WhatIfLines(view, changes, id => names[id],
                    id => then.TryGetValue(id, out var h) ? AccessText.WouldHoldText(hostedNow.GetValueOrDefault(id), h) : null);
                return new { Lines = lines, Bad = lines.Any(l => l.IsLoss) };
            });
            if (answer is not null && _dragAccessCancel == cancel) ShowDragAccess(answer.Lines, answer.Bad);
        }
        catch (OperationCanceledException) { /* a newer spot, or the drag ended */ }
        catch (Exception ex) { App.Logger.LogError(ex, "ScheduleGridViewModel.RunDragAccessAsync"); }
    }

    /// <summary>The drag ended (dropped or cancelled): stops any what-if in flight and hides the lines.</summary>
    public void EndDragAccess()
    {
        CancelDragAccess();
        _dragAccessAsked = null;
        ShowDragAccess([], false);
    }

    /// <summary>Cancels the what-if in flight, if any.</summary>
    private void CancelDragAccess()
    {
        _dragAccessCancel?.Cancel();
        _dragAccessCancel?.Dispose();
        _dragAccessCancel = null;
    }

    /// <summary>Sets the lines and their kind.</summary>
    /// <param name="lines">The lines; empty to hide the bar.</param>
    /// <param name="bad">True when any line is bad news.</param>
    private void ShowDragAccess(IReadOnlyList<WhatIfLine> lines, bool bad)
    {
        DragAccessIsBad = bad;
        if (lines.Count != 0 || DragAccessLines.Count != 0) DragAccessLines = lines;
    }

    /// <summary>Whether two meeting lists put the same meetings at the same days and times.</summary>
    /// <param name="a">One list.</param>
    /// <param name="b">The other.</param>
    /// <returns>True when they match meeting for meeting.</returns>
    private static bool SameMeetings(IReadOnlyList<SectionDaySchedule> a, IReadOnlyList<SectionDaySchedule> b) =>
        a.Count == b.Count && a.Zip(b).All(p =>
            p.First.Day == p.Second.Day && p.First.StartMinutes == p.Second.StartMinutes
            && p.First.DurationMinutes == p.Second.DurationMinutes);

#if DEBUG
    /// <summary>
    /// DEV ONLY — forces a reload failure so the error banner can be tested visually.
    /// Remove before shipping.
    /// </summary>
    [RelayCommand]
    public void SimulateReloadError()
    {
        App.Logger.LogError(new InvalidOperationException("Simulated grid reload error"), "SimulateReloadError");
        GridData = GridData.Empty;
        LastErrorMessage = "An error occurred loading the schedule grid. See logs for details.";
    }
#endif

    public void Reload()
    {
        try
        {
            ReloadCore();
            LastErrorMessage = null;
        }
        catch (Exception ex)
        {
            App.Logger.LogError(ex, "ScheduleGridViewModel.Reload");
            _gridInputs = null;
            GridData = GridData.Empty;
            LastErrorMessage = "An error occurred loading the schedule grid. See logs for details.";
        }
    }

    // ── Collapse days ─────────────────────────
    //
    // Folding is a VIEW choice (Q9): it never changes sections, filters, selection or the database. The folded set
    // lives only here, in memory, for this view model's life (Q2: never stored). Opening a database rebuilds the
    // services (App.InitializeServices), so a new view model starts with nothing folded (P5-1).
    //
    // Threading: Reload/ReloadCore and every command below run synchronously on the UI thread (every trigger is a
    // plain event handler; nothing here is debounced or awaited), so a fold can never interleave with a reload in
    // flight. The cache a fold rebuilds from is written at the end of each ReloadCore and dropped whenever the grid
    // is blanked (no semesters, or a failed reload), so a fold never draws from stale or missing inputs.

    /// <summary>The folded day numbers (1 = Monday ... 7 = Sunday). Replaced, never mutated, on each change.</summary>
    private IReadOnlySet<int> _foldedDays = new HashSet<int>();

    /// <summary>The inputs of the last successful reload, so a fold can rebuild without the database.</summary>
    private (IReadOnlyList<SemesterDisplay> Semesters, IReadOnlyList<GridBlock> Blocks,
             GridAccessMarks AccessMarks)? _gridInputs;

    /// <summary>Short day names for <see cref="FoldedDaysCaption"/>, by day number.</summary>
    private static readonly string[] ShortDayNames = ["", "Mon", "Tue", "Wed", "Thu", "Fri", "Sat", "Sun"];

    /// <summary>
    /// The days the user has folded (1 = Monday ... 7 = Sunday); empty means the full week. Only shown days are
    /// ever in it. Never stored anywhere.
    /// </summary>
    public IReadOnlySet<int> FoldedDays => _foldedDays;

    /// <summary>
    /// Text for the PNG title banner: the OPEN days in week order, e.g. "Mon, Wed, Fri only"; empty when nothing is
    /// folded. Appended to the PNG export's title banner (see <see cref="ComposeExportTitle"/>).
    /// </summary>
    public string FoldedDaysCaption
    {
        get
        {
            if (_foldedDays.Count == 0) return string.Empty;
            var open = ShownDays().Where(d => !_foldedDays.Contains(d)).Select(d => ShortDayNames[d]);
            return string.Join(", ", open) + " only";
        }
    }

    /// <summary>
    /// Builds the title banner text of the PNG export: the academic unit's name, the semester line and, when days are
    /// folded, which days are open, joined with " — " (e.g. "UFV Biology — 2025-2026 — Fall — Mon, Wed, Fri only").
    /// Parts that are null, empty or whitespace are left out, with no stray separators.
    /// </summary>
    /// <param name="unitName">The academic unit's name; may be null or empty.</param>
    /// <param name="semesterLine">The semester line; may be null or empty.</param>
    /// <param name="foldedDaysCaption">See <see cref="FoldedDaysCaption"/>; empty when nothing is folded.</param>
    /// <returns>The title, or an empty string when every part is empty (the export then draws no banner).</returns>
    public static string ComposeExportTitle(string? unitName, string? semesterLine, string? foldedDaysCaption) =>
        string.Join(" — ", new[] { unitName, semesterLine, foldedDaysCaption }
            .Where(part => !string.IsNullOrWhiteSpace(part)));

    /// <summary>The day numbers the current grid shows, in week order (the day-header menu reads this).</summary>
    public IReadOnlyList<int> ShownDayNumbers => ShownDays();

    /// <summary>The distinct day numbers the current <see cref="GridData"/> shows, in week order.</summary>
    /// <returns>The shown days; empty while the grid is blank.</returns>
    private List<int> ShownDays() => GridData.DayColumns.Select(c => c.DayNumber).Distinct().ToList();

    /// <summary>
    /// Replaces the folded set and raises <see cref="FoldedDays"/> when it actually changed.
    /// </summary>
    /// <param name="days">The new folded days.</param>
    private void SetFoldedDays(HashSet<int> days)
    {
        if (_foldedDays.SetEquals(days)) return;
        _foldedDays = days;
        OnPropertyChanged(nameof(FoldedDays));
        OnPropertyChanged(nameof(FoldedDaysCaption));
    }

    /// <summary>
    /// Whether the UI may offer to fold a day: true only for a shown, currently open day while at least one other
    /// shown day is open (P2-5: the last open day can't be folded). False for a day that is not shown and for a day
    /// that is already folded (it can be opened, not folded).
    /// </summary>
    /// <param name="day">Day number, 1 = Monday ... 7 = Sunday.</param>
    /// <returns>True when <see cref="ToggleDay"/> would fold this day.</returns>
    public bool CanFold(int day)
    {
        var shown = ShownDays();
        return shown.Contains(day) && !_foldedDays.Contains(day) && shown.Count(d => !_foldedDays.Contains(d)) > 1;
    }

    /// <summary>
    /// Folds an open day, or opens a folded one. Does nothing for a day that isn't shown, and refuses to fold the
    /// last open day (P2-5).
    /// </summary>
    /// <param name="day">Day number, 1 = Monday ... 7 = Sunday.</param>
    public void ToggleDay(int day)
    {
        if (!ShownDays().Contains(day)) return;
        var next = new HashSet<int>(_foldedDays);
        if (!next.Remove(day))
        {
            if (!CanFold(day)) return;
            next.Add(day);
        }
        ApplyFoldedDays(next);
    }

    /// <summary>
    /// "Show only this day": that day open, every other shown day folded. Does nothing if the day isn't shown.
    /// </summary>
    /// <param name="day">Day number, 1 = Monday ... 7 = Sunday.</param>
    public void ShowOnlyDay(int day) => ShowPattern([day]);

    /// <summary>
    /// "Show MWF" (P3-5): exactly the pattern's shown days open, every other shown day folded. Pattern days that
    /// aren't shown (a Saturday pattern with Saturday off) are ignored; if none of them is shown nothing happens
    /// (never folds everything).
    /// </summary>
    /// <param name="days">The pattern's day numbers.</param>
    public void ShowPattern(IReadOnlyCollection<int> days)
    {
        var shown = ShownDays();
        var open = shown.Where(days.Contains).ToHashSet();
        if (open.Count == 0) return;
        ApplyFoldedDays(shown.Where(d => !open.Contains(d)).ToHashSet());
    }

    /// <summary>"Show all days": opens every folded day.</summary>
    public void ShowAllDays() => ApplyFoldedDays([]);

    /// <summary>
    /// Sets the folded days and, when they changed, redraws <see cref="GridData"/> from the cached inputs of the
    /// last reload. Never touches the database.
    /// </summary>
    /// <param name="days">The new folded set (already validated by the caller).</param>
    private void ApplyFoldedDays(HashSet<int> days)
    {
        if (_foldedDays.SetEquals(days) || _gridInputs is not { } inputs) return;
        SetFoldedDays(days);
        UpdateDisplayProperties(inputs.Semesters, inputs.Blocks, inputs.AccessMarks);
    }

    /// <summary>
    /// Subject-focus change: a different slice of the timetable, so the days open up again (Q2a), then the usual
    /// reload. The clear comes first so the reload draws the full week.
    /// </summary>
    private void OnFocusChanged()
    {
        SetFoldedDays([]);
        Reload();
    }

    /// <summary>
    /// Builds a folded day's strip summary (P2-1) from every block on that day across all shown semesters.
    /// </summary>
    /// <param name="allBlocks">All blocks on the grid.</param>
    /// <param name="dayNum">Day number, 1 = Monday ... 7 = Sunday.</param>
    /// <returns>The summary for that day.</returns>
    internal static FoldedDaySummary SummarizeDay(IReadOnlyList<GridBlock> allBlocks, int dayNum)
    {
        var day = allBlocks.Where(b => b.Day == dayNum).ToList();
        var meetings = day.OfType<SectionMeetingBlock>().Where(b => !b.IsOverlay).ToList();
        // Everything else the grid draws on the day, with its kind, for the strip's bars (R1-3). Ghosts are not
        // "other things" here (they become marks in task 5), so they have no kind and are skipped.
        var others = new List<FoldedOtherSpan>();
        foreach (var b in day)
        {
            FoldedOtherKind? kind = b switch
            {
                SectionMeetingBlock { IsOverlay: true } => FoldedOtherKind.OverlaySection,
                MeetingBlock => FoldedOtherKind.Meeting,
                CommitmentBlock => FoldedOtherKind.Commitment,
                SharedScheduleBlock => FoldedOtherKind.SharedSchedule,
                _ => null,
            };
            if (kind is { } k) others.Add(new FoldedOtherSpan(k, b.StartMinutes, b.EndMinutes));
        }
        return new FoldedDaySummary(
            meetings.Select(b => b.SectionId).Distinct().Count(),
            day.Count > meetings.Count,
            meetings.Select(b => new FoldedSectionMeeting(b.SectionId, b.StartMinutes, b.EndMinutes, b.Label)).ToList(),
            others);
    }

    /// <summary>
    /// Sets the ghost blocks to display on the grid (Room Availability Browser).
    /// Pass <c>null</c> or an empty list to clear ghost tiles. Does NOT trigger a
    /// full grid reload — the view renders ghosts as a lightweight overlay.
    /// </summary>
    public void SetGhostBlocks(List<GhostBlock>? blocks)
    {
        _ghostBlocks = blocks is { Count: > 0 } ? blocks : null;
        OnPropertyChanged(nameof(GhostBlocks));
    }

    /// <summary>
    /// Current ghost blocks for the Room Availability Browser overlay.
    /// The view watches this property to repaint the ghost layer without a full re-render.
    /// </summary>
    public IReadOnlyList<GhostBlock>? GhostBlocks => _ghostBlocks;

    /// <summary>
    /// Reloads the schedule grid from the currently selected semester(s) and filter state.
    /// This is the orchestrator for the grid pipeline. It delegates each distinct step to
    /// a focused helper method, making the overall flow easy to read and each step easy
    /// to test or replace independently.
    ///
    /// Pipeline steps:
    ///   1. Guard       — if no semesters are selected, clear the display and return early.
    ///   2. BuildLookups — load all entity dictionaries (courses, instructors, rooms, etc.)
    ///                     from the database into a single <see cref="GridLookups"/> record.
    ///   3. PopulateFilterOptions — rebuild the filter drop-down lists from the new lookups
    ///                     (preserves existing checkbox/selection state by ID).
    ///   4. TakeFilterSnapshot — snapshot the current filter selections into a
    ///                     <see cref="FilterSnapshot"/>; sentinel items are stripped here.
    ///   5. ComputeOverlayMatchedSectionIds — pre-pass that identifies which sections
    ///                     match the active section-level overlay (instructor or tag).
    ///                     Room overlays are resolved per-meeting inside Pass 1 instead.
    ///   6. BuildFilteredBlocks (Pass 1) — iterate sections and emit one
    ///                     <see cref="SectionMeetingBlock"/> per meeting that passes the
    ///                     subject focus and all active filter predicates.
    ///   7. BuildOverlayBlocks (Pass 2) — add any overlay-matched meetings that were
    ///                     excluded by the filters in Pass 1, so overlays always show up
    ///                     regardless of other active filters and of the subject focus.
    ///   8. BuildCommitmentBlocks (Pass 3) — if an instructor overlay is active, inject
    ///                     that instructor's time commitments as <see cref="CommitmentBlock"/>
    ///                     objects.
    ///   9. DeduplicateBlocks — remove any block that appears more than once (a meeting can
    ///                     end up in both Pass 1 and Pass 2), keeping the first occurrence
    ///                     to preserve the correct <c>IsOverlay</c> flag.
    ///  10. UpdateDisplayProperties — assemble <see cref="GridData"/> from the processed
    ///                     blocks and update all display-facing observable properties
    ///                     (semester line, colored segments, subject filter summary, stats).
    /// </summary>
    private void ReloadCore()
    {
        var semesters = _semesterContext.SelectedSemesters.ToList();
        if (semesters.Count == 0) { Route.Stop(); _sectionStore.SetFilteredSectionIds(null); ClearDisplay(); return; }

        // Detect semester changes and clear filter state when they occur.
        // Doing this here (rather than in a separate PropertyChanged subscription) ensures
        // the correct order: filters are always cleared before the new data is processed.
        var semesterKey = string.Join(",", semesters.Select(s => s.Semester.Id).OrderBy(x => x));
        if (_lastSemesterKey != semesterKey)
        {
            Filter.FilterChanged -= Reload;
            // A semester switch closes an open access watch too (Greg, 2026-12-02: watch open = its tag ticked, and
            // the switch clears the tags). Closed here, before the filters clear, with this reload's own redraw
            // suppressed, so the close never reloads the grid from inside this reload.
            if (_picture is { IsOpen: true })
            {
                _picture.Changed -= Reload;
                try { _picture.Close(); }
                finally { _picture.Changed += Reload; }
            }
            Filter.ClearAll();
            Filter.FilterChanged += Reload;
            _lastSemesterKey = semesterKey;
            Route.Stop();   // a route belongs to one semester

            // A different timetable opens with the full week (Q2a), like the cleared filters.
            SetFoldedDays([]);

            // Keep the meeting cache in sync when the semester selection changes.
            // MeetingsChanged will fire, but this ReloadCore call is already in flight;
            // the event subscription is suppressed during it so there is no double-load.
            _meetingStore.MeetingsChanged -= Reload;
            _meetingStore.Reload(_meetingRepo, semesters.Select(s => s.Semester.Id));
            _meetingStore.MeetingsChanged += Reload;

            // Shared schedules are semester-specific; dismiss them on semester switch.
            _sharedScheduleService.Changed -= Reload;
            _sharedScheduleService.DismissAll();
            _sharedScheduleService.Changed += Reload;
        }

        var lookups = BuildLookups(semesters);
        PopulateFilterOptions(lookups);
        var snap = TakeFilterSnapshot();

        var (filtered, overlayOnly, overlayMatchedIds) =
            BuildSectionBlocks(lookups.Sections, snap, lookups, FocusPredicate(), _subjectColors.ColorFor);

        // Push filtered section IDs to SectionStore so the section list can highlight matching cards.
        // Only publish when a real (non-overlay) filter is active; null signals "no highlighting".
        //
        // We check the snapshot rather than Filter.HasRegularFilter because "Emphasize Unstaffed"
        // sets HasRegularFilter=true (it is an active filter state) but does not exclude any
        // sections — publishing all section IDs would light up every card in the section list,
        // which would be misleading. The snap.FilterX properties are false for that sentinel.
        bool hasActualFilter = snap.FilterInstructor || snap.FilterRoom || snap.FilterSubject
                            || snap.FilterCampus    || snap.FilterSectionType || snap.FilterDeliveryType || snap.FilterTag
                            || snap.FilterMeetingType || snap.FilterLevel || snap.FilterCourse;
        IReadOnlySet<string>? filteredIds = hasActualFilter
            ? filtered.OfType<SectionMeetingBlock>().Select(b => b.SectionId).ToHashSet()
            : null;
        _sectionStore.SetFilteredSectionIds(filteredIds);

        string? overlayInstructorId = snap.HasOverlay && snap.OverlayType == "Instructor"
            ? snap.SelectedOverlayId : null;
        var commitments   = BuildCommitmentBlocks(semesters, overlayInstructorId);
        var meetingBlocks = Filter.ShowMeetings ? BuildMeetingBlocks(semesters) : [];

        // Pass 4: shared schedule blocks from imported cross-department CSVs.
        // Blocks are injected per-semester so they route to the correct sub-column in multi-semester mode.
        var sharedBlocks = BuildSharedScheduleBlocks(semesters);

        var combinedBlocks = filtered.Concat(overlayOnly).Concat(commitments).Concat(meetingBlocks).Concat(sharedBlocks);
        var allBlocks = DeduplicateBlocks(combinedBlocks);
        // An open access watch filters the grid for real (AccessWatchFilter sets the filter bar to its tag), so the grid
        // draws what the filters show, as always; the watch only styles it: its own sections by their role, any other
        // section faded. The legend bar says how many of its sections the filters or the subject focus hide.
        if (IsAccessPictureOpen())
        {
            allBlocks = StampAccessLooks(allBlocks);
            UpdateHiddenWatchSections(allBlocks);
        }

        // ── Access conflict marks ─────────────────────────────────────────────
        // Marks come from AccessState over the WHOLE semester, not just the sections on the grid (Access Analyzer
        // rule 29, Q41): a conflict with a section the filters or the subject focus hide still glows the visible
        // section, gets no connecting line (its partner has no entry row) and says so in the hover. This supersedes
        // the old rule of scanning only the visible sections. AccessState was built before this view model (a
        // constructor dependency), so it already knows the reload that brought us here is stale-marked.
        var visibleSectionIds = allBlocks.OfType<SectionMeetingBlock>().Select(b => b.SectionId).ToHashSet();
        var accessMarks = BuildAccessMarks(visibleSectionIds, allBlocks);

        _gridInputs = (semesters, allBlocks, accessMarks);
        UpdateDisplayProperties(semesters, allBlocks, accessMarks);
    }

    /// <summary>Whether an access watch is open and its analysis can be had (a failure reading it is logged and counts as closed).</summary>
    private bool IsAccessPictureOpen()
    {
        if (_picture is not { IsOpen: true }) return false;
        try
        {
            return _picture.Analysis is not null;
        }
        catch (Exception ex)
        {
            App.Logger.LogError(ex, "ScheduleGridViewModel.IsAccessPictureOpen");
            return false;
        }
    }

    /// <summary>
    /// Tells the picture (and so the Access tab) how many of the open watch's sections that have meeting times are not on the grid, and
    /// whether the subject focus hides any of them (the filters hide the rest).
    /// </summary>
    /// <param name="blocks">The blocks being drawn.</param>
    private void UpdateHiddenWatchSections(List<GridBlock> blocks)
    {
        try
        {
            var drawn = blocks.OfType<SectionMeetingBlock>().Select(b => b.SectionId).ToHashSet();
            var hidden = _picture!.CoveredSections.Where(s => s.Schedule.Count > 0 && !drawn.Contains(s.Id)).ToList();
            _picture.SetHiddenSections(hidden.Count, hidden.Any(s => !_focus.Matches(s)));
        }
        catch (Exception ex)
        {
            App.Logger.LogError(ex, "ScheduleGridViewModel.UpdateHiddenWatchSections");
        }
    }

    /// <summary>
    /// Stamps every section block with how the open watch draws it: the watch's own sections as
    /// <see cref="GridAccessPicture"/> says; a section outside the watch is left as drawn (Greg, 2026-11-27: it is on
    /// screen because the filter bar shows it, so fading it would override that choice).
    /// </summary>
    /// <param name="blocks">The blocks to draw.</param>
    /// <returns>The same blocks with <see cref="SectionMeetingBlock.Access"/> set on the section blocks; unchanged when the looks cannot be built.</returns>
    private List<GridBlock> StampAccessLooks(List<GridBlock> blocks)
    {
        try
        {
            var campuses = _campusRepo.GetAll().ToDictionary(c => c.Id, c => c.Name);
            string CampusName(string? id) => id is not null && campuses.TryGetValue(id, out var n) ? n : "another campus";
            var looks = GridAccessPicture.Build(_picture!, CampusName);
            return blocks.Select(b => b is SectionMeetingBlock m
                ? (looks.TryGetValue(m.SectionId, out var look) ? m with { Access = look } : m)
                : b).ToList();
        }
        catch (Exception ex)
        {
            App.Logger.LogError(ex, "ScheduleGridViewModel.StampAccessLooks");
            return blocks;
        }
    }

    /// <summary>
    /// The grid's Access conflict marks for the loaded semesters, from <see cref="AccessState"/>. A failure to compute
    /// them is logged and the grid is drawn without marks rather than blanked: the marks are an aid, the timetable is
    /// the page.
    /// </summary>
    /// <param name="visibleSectionIds">The sections on the grid; a mark's partner outside it gets the hidden-partner hover line.</param>
    /// <param name="blocks">The blocks being drawn, stamped with the open watch's looks when one is open.</param>
    /// <returns>The drawing records and hover lines; <see cref="GridAccessMarks.None"/> when there are none or on failure.</returns>
    private GridAccessMarks BuildAccessMarks(IReadOnlySet<string> visibleSectionIds, List<GridBlock> blocks)
    {
        try
        {
            // The open watch's looks, so the marks can tell where a look's hover repeats a mark's line.
            var looks = new Dictionary<string, AccessTileLook>();
            foreach (var m in blocks.OfType<SectionMeetingBlock>())
                if (m.Access is { } look) looks[m.SectionId] = look;
            return GridAccessMarks.Build(_accessState.Current, visibleSectionIds, _focus.Matches,
                _picture?.TagId, id => looks.GetValueOrDefault(id), _lockService.IsWriter);
        }
        catch (Exception ex)
        {
            App.Logger.LogError(ex, "ScheduleGridViewModel.BuildAccessMarks");
            return GridAccessMarks.None;
        }
    }

    // ─────────────────────────────────────────────────────────────────────────────
    // Pipeline step methods
    //
    // Steps that rely only on their parameters (no instance state) are marked
    // "internal static" so unit tests can call them directly without instantiating
    // a full ScheduleGridViewModel.
    //
    // Steps that read from repositories or write to observable properties are private
    // instance methods.
    // ─────────────────────────────────────────────────────────────────────────────

    /// <summary>
    /// Runs the section half of the block pipeline: the overlay pre-pass, Pass 1 (focus, then the ordinary filter)
    /// and Pass 2 (overlay-matched sections the first pass dropped, focus ignored). Held in one place so the grid
    /// and the tests share exactly the same composition.
    /// </summary>
    /// <param name="sections">All sections for the selected semester(s).</param>
    /// <param name="snap">Snapshot of the current filter and overlay state.</param>
    /// <param name="lookups">Entity lookup dictionaries.</param>
    /// <param name="isInFocus">The subject-focus test for Pass 1; null when every section is in focus.</param>
    /// <param name="subjectColorFor">
    /// A section's subject marker colour (normally <see cref="SubjectColorPresenter.ColorFor"/>), stamped on every block
    /// of both passes; null means no colours.
    /// </param>
    /// <returns>
    /// The Pass 1 blocks, the Pass 2 overlay-only blocks, and the set of sections matching a section-level overlay.
    /// </returns>
    internal static (List<GridBlock> Filtered, List<GridBlock> OverlayOnly, HashSet<string> OverlayMatchedIds)
        BuildSectionBlocks(
            IReadOnlyList<Section> sections,
            FilterSnapshot snap,
            GridLookups lookups,
            Func<Section, bool>? isInFocus,
            Func<Section, string>? subjectColorFor = null)
    {
        var overlayMatchedIds = ComputeOverlayMatchedSectionIds(sections, snap);
        var filtered    = BuildFilteredBlocks(sections, snap, lookups, overlayMatchedIds, isInFocus, subjectColorFor);
        var overlayOnly = BuildOverlayBlocks(sections, snap, lookups, filtered, overlayMatchedIds, subjectColorFor);
        return (filtered, overlayOnly, overlayMatchedIds);
    }

    /// <summary>
    /// The focus test handed to <see cref="BuildFilteredBlocks"/>: null under All (nothing is hidden, so Pass 1 skips
    /// the test entirely) and <see cref="FocusService.Matches"/> otherwise.
    /// </summary>
    /// <returns>The predicate, or null when the focus is All.</returns>
    private Func<Section, bool>? FocusPredicate() =>
        _focus.Current.Kind == FocusKind.All ? null : _focus.Matches;

    /// <summary>
    /// Resets all display-facing observable properties to their empty/default state.
    /// Called by <see cref="ReloadCore"/> when no semesters are selected (e.g. the user
    /// has not yet opened a database or all semester checkboxes are cleared). Ensures the
    /// grid and header area show blank content rather than stale data from a prior load.
    /// </summary>
    private void ClearDisplay()
    {
        _gridInputs          = null;
        SetFoldedDays([]);   // nothing is shown, so nothing stays folded
        GridData             = GridData.Empty;
        SemesterLine         = string.Empty;
        SemesterLineSegments = [];
        SubjectFilterSummary = string.Empty;
        SharedScheduleBadge  = string.Empty;
    }

    /// <summary>
    /// Loads all entity lookup dictionaries from the database for the given semester(s)
    /// and bundles them into a <see cref="GridLookups"/> record.
    ///
    /// All selected semesters must belong to the same academic year (enforced by the UI),
    /// so course, instructor, room, and subject lookups are built once and shared.
    /// Sections, however, are loaded per-semester and concatenated.
    /// </summary>
    /// <param name="semesters">
    /// The selected semesters. Must contain at least one entry; caller is responsible
    /// for the early-return guard.
    /// </param>
    /// <returns>
    /// A <see cref="GridLookups"/> containing all sections for the semester(s) and
    /// dictionaries for every supporting entity type.
    /// </returns>
    private GridLookups BuildLookups(IReadOnlyList<SemesterDisplay> semesters)
    {
        // Read sections from the shared cache — no DB query here.
        var sections = semesters
            .SelectMany(sd => _sectionStore.SectionsBySemester.TryGetValue(sd.Semester.Id, out var cached)
                ? cached
                : Array.Empty<Section>())
            .ToList();

        var courses       = _courseRepo.GetAll().ToDictionary(c => c.Id);
        // Active courses are kept separate so the filter options list omits inactive
        // courses without affecting grid tile display of existing sections.
        var activeCourses = _courseRepo.GetAllActive().ToDictionary(c => c.Id);
        var instructors       = _instructorRepo.GetAll().ToDictionary(i => i.Id);
        // Active instructors are kept separate so the filter and overlay option lists
        // omit deactivated instructors without affecting grid tile display.
        var activeInstructors = _instructorRepo.GetAllActive().ToDictionary(i => i.Id);
        var rooms         = _roomRepo.GetAll().ToDictionary(r => r.Id);
        var subjects      = _subjectRepo.GetAll().ToDictionary(s => s.Id);

        var campuses     = _campusRepo.GetAll().ToDictionary(c => c.Id);
        var sectionTypes = _propertyRepo.GetAll(SchedulingEnvironmentTypes.SectionType).ToDictionary(v => v.Id);
        var tags         = _propertyRepo.GetAll(SchedulingEnvironmentTypes.Tag).ToDictionary(v => v.Id);
        var meetingTypes = _propertyRepo.GetAll(SchedulingEnvironmentTypes.MeetingType).ToDictionary(v => v.Id);
        var deliveryTypes = _propertyRepo.GetAll(SchedulingEnvironmentTypes.DeliveryType).ToDictionary(v => v.Id);

        // The level "lookup" is a fixed dictionary of all ten level bands mapped to
        // themselves. Levels are now stored as integers-of-hundreds ("0", "100", …,
        // "900") set by the administrator per course and copied to each section on
        // save. The identity dictionary lets the filter use the same lookup pattern
        // as every other dimension without a special code path.
        var levels = CourseLevelParser.AllLevels.ToDictionary(l => l, l => l);

        // Maps semester DB ID → display name so GridBlocks carry the semester name
        // without the renderer needing to perform extra lookups.
        var semesterIdToName = semesters.ToDictionary(sd => sd.Semester.Id, sd => sd.Semester.Name);

        // Maps semester DB ID → hex color so GridBlocks carry the semester color
        // chosen in the wizard. Empty string falls back to name-based color lookup.
        var semesterIdToColor = semesters.ToDictionary(sd => sd.Semester.Id, sd => sd.Semester.Color ?? string.Empty);

        return new GridLookups(
            sections, courses, activeCourses, instructors, activeInstructors, rooms, subjects,
            campuses, sectionTypes, tags, meetingTypes, levels, semesterIdToName, semesterIdToColor, deliveryTypes);
    }

    /// <summary>
    /// Narrows the lookups that feed the filter option lists to the subject focus: the
    /// Subjects list keeps only focused subjects, the Courses list (the active courses) only courses of focused
    /// subjects, and the Instructors list (the active instructors, which the overlay instructor list mirrors) only
    /// instructors <see cref="FocusService.IsInFocus"/> accepts. Under None all three are empty. Under All the
    /// lookups come back untouched. Every other list is left as it was. The full lookups used for tile display are
    /// never narrowed; the narrowed copy is meant for <see cref="GridFilterViewModel.PopulateOptions"/> only.
    /// </summary>
    /// <param name="lookups">The full lookups built by <see cref="BuildLookups"/>.</param>
    /// <param name="focus">The subject focus service.</param>
    /// <returns>The lookups to pass to the filter, narrowed when the focus is not All.</returns>
    internal static GridLookups NarrowFilterLookups(GridLookups lookups, FocusService focus)
    {
        if (focus.Current.Kind == FocusKind.All) return lookups;

        return lookups with
        {
            Subjects = lookups.Subjects
                .Where(kv => focus.Current.ContainsSubject(kv.Key))
                .ToDictionary(kv => kv.Key, kv => kv.Value),
            ActiveCourses = lookups.ActiveCourses
                .Where(kv => focus.IsCourseInFocus(kv.Value))
                .ToDictionary(kv => kv.Key, kv => kv.Value),
            ActiveInstructors = lookups.ActiveInstructors
                .Where(kv => focus.IsInFocus(kv.Value))
                .ToDictionary(kv => kv.Key, kv => kv.Value),
        };
    }

    /// <summary>
    /// Rebuilds all filter drop-down option lists from the current lookup data.
    /// Existing checkbox selections are preserved: <see cref="GridFilterViewModel.PopulateOptions"/>
    /// matches by entity ID rather than by list position.
    ///
    /// This must be called after <see cref="BuildLookups"/> and before
    /// <see cref="TakeFilterSnapshot"/> so that the filter state is up-to-date before
    /// the snapshot is taken.
    /// </summary>
    /// <param name="fullLookups">Entity lookups built by <see cref="BuildLookups"/> (narrowed here for the focus).</param>
    private void PopulateFilterOptions(GridLookups fullLookups)
    {
        // Under a Subjects focus (or None) the Subjects, Courses and Instructors lists offer only what is in the
        // focus. A tick on an item that drops out is dropped by PopulateOptions (it re-ticks only items still listed).
        var lookups = NarrowFilterLookups(fullLookups, _focus);

        Filter.PopulateOptions(
            lookups.ActiveInstructors,
            lookups.Rooms,
            lookups.Subjects,
            lookups.Campuses,
            lookups.SectionTypes,
            lookups.Tags,
            lookups.MeetingTypes,
            lookups.Levels,
            lookups.ActiveCourses,   // Filter shows only active courses
            lookups.DeliveryTypes ?? new Dictionary<string, SchedulingEnvironmentValue>());
    }

    /// <summary>
    /// Captures the current filter state into an immutable <see cref="FilterSnapshot"/>.
    /// The sentinel entries ("Not staffed" / "Unroomed") are stripped from the ID sets
    /// during capture; their presence is recorded separately as boolean flags.
    ///
    /// The snapshot is passed to the static pipeline methods that perform the actual
    /// filtering, keeping those methods free of any dependency on the live
    /// <see cref="GridFilterViewModel"/> instance.
    /// </summary>
    /// <returns>
    /// An immutable snapshot of the filter state at the moment of the call, with
    /// sentinel IDs removed from the instructor and room sets.
    /// </returns>
    private FilterSnapshot TakeFilterSnapshot()
    {
        var instructorIds = Filter.SelectedInstructorIds;
        var roomIds       = Filter.SelectedRoomIds;

        // Strip sentinels from the ID sets and record their presence as booleans.
        // SelectedInstructorIds / SelectedRoomIds return newly-allocated HashSets on
        // each call, so Remove() here does not mutate any live filter collection.
        bool notStaffed          = instructorIds.Remove(GridFilterViewModel.NotStaffedId);
        bool emphasizeUnstaffed  = instructorIds.Remove(GridFilterViewModel.EmphasizeUnstaffedId);
        bool unroomed            = roomIds.Remove(GridFilterViewModel.UnroomedId);

        return new FilterSnapshot(
            NamedInstructorIds: instructorIds,
            NamedRoomIds:       roomIds,
            SubjectIds:         Filter.SelectedSubjectIds,
            CampusIds:          Filter.SelectedCampusIds,
            SectionTypeIds:     Filter.SelectedSectionTypeIds,
            TagIds:             Filter.SelectedTagIds,
            MeetingTypeIds:     Filter.SelectedMeetingTypeIds,
            LevelIds:           Filter.SelectedLevelIds,
            CourseIds:          Filter.SelectedCourseIds,
            NotStaffedSelected:         notStaffed,
            EmphasizeUnstaffedSelected: emphasizeUnstaffed,
            UnroomedSelected:           unroomed,
            HasOverlay:         Filter.HasOverlay,
            OverlayType:        Filter.OverlayType,
            SelectedOverlayId:  Filter.SelectedOverlayId,
            TagsMatchAny:       Filter.TagsMatchAny,
            TickedTagsInOrder:  Filter.TickedTagsInOrder,
            DeliveryTypeIds:    Filter.SelectedDeliveryTypeIds);
    }

    /// <summary>
    /// How many instructors' initials a section tile shows before the "+N" count.
    /// One keeps long team-taught lists from widening the whole Schedule view column.
    /// </summary>
    internal const int SectionInitialsShown = 1;

    /// <summary>How many attendees' initials a meeting tile shows before the "+N" count.</summary>
    internal const int MeetingInitialsShown = 5;

    /// <summary>
    /// Builds the instructor text for one tile line: the initials shown on the line and the full names for hover.
    /// Shared by section tiles and meeting tiles so both shorten long lists the same way.
    /// </summary>
    /// <param name="instructorIds">Instructor IDs in their stored order. IDs not found in
    /// <paramref name="instructors"/> are skipped and not counted.</param>
    /// <param name="instructors">Instructor lookup keyed by instructor ID.</param>
    /// <param name="maxShown">How many initials to show before the rest become "+N". Must be at least 1.</param>
    /// <returns>
    /// <c>Initials</c>: the first <paramref name="maxShown"/> initials, space-joined, followed by " +N" when more
    /// instructors are hidden (e.g. "GH +4"); empty when no instructor resolves.
    /// <c>FullNames</c>: every resolved instructor as "First Last", comma-separated; empty when none resolve.
    /// <c>IsShortened</c>: true when some initials were replaced by the "+N" count.
    /// </returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="maxShown"/> is less than 1.</exception>
    internal static (string Initials, string FullNames, bool IsShortened) BuildInstructorText(
        IEnumerable<string> instructorIds,
        IReadOnlyDictionary<string, Instructor> instructors,
        int maxShown)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(maxShown, 1);

        var resolved = instructorIds
            .Where(instructors.ContainsKey)
            .Select(id => instructors[id])
            .ToList();

        bool isShortened = resolved.Count > maxShown;
        var initials = string.Join(" ", resolved.Take(maxShown).Select(i => i.Initials));
        if (isShortened)
            initials += $" +{resolved.Count - maxShown}";

        var fullNames = string.Join(", ", resolved.Select(i => $"{i.FirstName} {i.LastName}"));
        return (initials, fullNames, isShortened);
    }

    /// <summary>
    /// The hover text of a section line's multi-tag mark. Approved wording (Greg, 2026-11-17); do not change it
    /// without his OK.
    /// </summary>
    /// <param name="multiTagNames">The tags, from <see cref="TileEntry.MultiTagNames"/>, e.g. "BIOY3, CHEMY3".</param>
    /// <returns>For example "Tagged with more than one of the tags shown: BIOY3, CHEMY3."</returns>
    internal static string MultiTagHoverText(string multiTagNames) =>
        $"Tagged with more than one of the tags shown: {multiTagNames}.";

    /// <summary>
    /// Builds the tooltip data for a grid tile.
    /// When Access conflict marks or an open watch speak about the tile's entries, the tooltip is their lines alone
    /// (Greg, 2026-11-25: the time adds nothing there and the hover is dense enough), as InlineFormatter markup.
    /// Otherwise it is the time range (e.g. "1015-1145").
    /// </summary>
    /// <param name="tile">The tile whose tooltip is being built.</param>
    /// <param name="conflictLines">The grid's conflict hover lines by (section id, day); null for none.</param>
    /// <param name="day">The tile's day number, to look the lines up.</param>
    /// <param name="repeatedLooks">The (section id, day) lines whose open-watch hover repeats a conflict line, so it is left out; null for none.</param>
    /// <returns>A <see cref="TileTooltip"/> whose <c>Lines</c> are ready for display.</returns>
    internal static TileTooltip BuildTileTooltip(
        GridTile tile, IReadOnlyDictionary<(string SectionId, int Day), IReadOnlyList<string>>? conflictLines = null, int day = 0,
        IReadOnlySet<(string SectionId, int Day)>? repeatedLooks = null)
    {
        static string Fmt(int minutes) => $"{minutes / 60:D2}{minutes % 60:D2}";
        var lines = new List<string>();

        // Access conflict hover lines for the tile's entries (each section's own lines, repeats dropped).
        if (conflictLines is not null)
            foreach (var line in tile.Entries
                         .SelectMany(e => conflictLines.TryGetValue((e.SectionId, day), out var l) ? l : [])
                         .Distinct())
                lines.Add(line);

        // While an access watch is open: what it says about each section on the tile (after the conflict lines, as the
        // mock does), unless a conflict line already says it.
        foreach (var line in tile.Entries
                     .Where(e => repeatedLooks is null || !repeatedLooks.Contains((e.SectionId, day)))
                     .Select(e => e.Access?.Hover)
                     .Where(h => !string.IsNullOrEmpty(h))
                     .Distinct())
            lines.Add(line!);

        // A section with a "Why" list in the Access panel: say so once, on the last line (a hover can't be clicked).
        if (lines.Count > 0 && tile.Entries.Any(e => e.Access?.HasWhy == true))
            lines[^1] += " " + AccessText.ClickForWhyText;

        bool access = lines.Count > 0;
        if (!access) lines.Add($"{Fmt(tile.StartMinutes)}-{Fmt(tile.EndMinutes)}");

        // For meeting tiles with more attendees than fit in the tile label, surface the
        // full name list as a wrapped block in the tooltip.
        var attendeeList = tile.Entries
            .Select(e => e.AttendeeList)
            .FirstOrDefault(a => !string.IsNullOrEmpty(a));

        return new TileTooltip(lines, attendeeList, Markup: access);
    }

    /// <summary>
    /// Builds a tooltip for a shared schedule tile, including source label and notes.
    /// </summary>
    internal static TileTooltip BuildSharedScheduleTooltip(SharedScheduleBlock block)
    {
        static string Fmt(int minutes) => $"{minutes / 60:D2}{minutes % 60:D2}";
        var lines = new List<string>
        {
            block.Label,
            block.SourceLabel,
            $"{Fmt(block.StartMinutes)}-{Fmt(block.EndMinutes)}"
        };
        if (!string.IsNullOrEmpty(block.Notes))
            lines.Add(block.Notes);
        return new TileTooltip(lines);
    }

    /// <summary>
    /// Builds the display label and instructor text for a section tile.
    ///
    /// Label format: "[CalendarCode] [SectionCode]" when a matching course is found
    /// (e.g. "HIST101 A"). Falls back to "[SectionCode]" alone if the section has no
    /// course or the course ID cannot be resolved from the lookup.
    ///
    /// Initials format: the first <see cref="SectionInitialsShown"/> instructor's initials, in the order they
    /// appear in <see cref="Section.InstructorIds"/>, then " +N" for the rest (e.g. "JRS +2").
    /// There is no lead instructor: the first shown is simply the first stored. Returns an empty string when no
    /// instructor assignments exist or none resolve in the lookup.
    ///
    /// This method exists to eliminate the repetition of the same label-building block used by
    /// Pass 1 (filtered sections), the Pass 2 instructor/tag overlay, and the Pass 2 room overlay.
    /// </summary>
    /// <param name="section">The section whose display text should be built.</param>
    /// <param name="courses">Course lookup keyed by course ID.</param>
    /// <param name="instructors">Instructor lookup keyed by instructor ID.</param>
    /// <returns>
    /// A tuple <c>(Label, Initials)</c>: Label is the tile heading text and Initials is the instructor text
    /// appended after it on the same line. Full names, when shortened to "+N", are in the right-click menu.
    /// </returns>
    internal static (string Label, string Initials) BuildSectionLabel(
        Section section,
        IReadOnlyDictionary<string, Course> courses,
        IReadOnlyDictionary<string, Instructor> instructors)
    {
        var calCode = section.CourseId is not null && courses.TryGetValue(section.CourseId, out var course)
            ? course.CalendarCode : null;

        var (initials, _, _) = BuildInstructorText(section.InstructorIds, instructors, SectionInitialsShown);

        var label = calCode is not null
            ? $"{calCode} {section.SectionCode}"
            : section.SectionCode;

        return (label, initials);
    }

    /// <summary>
    /// Pre-pass: identifies which sections match the active section-level overlay
    /// (instructor or tag). Room overlays are resolved per-meeting inside
    /// <see cref="BuildFilteredBlocks"/> and are not handled here.
    ///
    /// The returned set is used in two ways:
    /// <list type="number">
    ///   <item>
    ///     Inside <see cref="BuildFilteredBlocks"/>: each block for a section in this
    ///     set is tagged <c>IsOverlay=true</c>.
    ///   </item>
    ///   <item>
    ///     Inside <see cref="BuildOverlayBlocks"/>: sections in this set whose meetings
    ///     were not already emitted by Pass 1 are added as overlay-only blocks.
    ///   </item>
    /// </list>
    /// Returns an empty set when no section-level overlay is active (i.e. when
    /// <see cref="FilterSnapshot.HasOverlay"/> is false or the overlay type is "Room").
    /// </summary>
    /// <param name="sections">All sections loaded for the selected semester(s).</param>
    /// <param name="snap">Snapshot of the current filter and overlay state.</param>
    /// <returns>
    /// Set of section IDs that match the active instructor or tag overlay.
    /// Empty when no section-level overlay is active.
    /// </returns>
    internal static HashSet<string> ComputeOverlayMatchedSectionIds(
        IReadOnlyList<Section> sections,
        FilterSnapshot snap)
    {
        var matched = new HashSet<string>();
        if (!snap.HasOverlay || snap.OverlayType == "Room")
            return matched;

        var overlayId = snap.SelectedOverlayId ?? string.Empty;
        foreach (var section in sections)
        {
            bool matches = snap.OverlayType switch
            {
                "Instructor" => section.InstructorIds.Contains(overlayId),
                "Tag"        => section.TagIds.Contains(overlayId),
                _            => false
            };
            if (matches)
                matched.Add(section.Id);
        }
        return matched;
    }

    /// <summary>
    /// Pass 1 of block collection: iterates all sections and emits one
    /// <see cref="SectionMeetingBlock"/> for every meeting that passes all active
    /// filter dimensions.
    ///
    /// Filtering is applied in two stages:
    /// <list type="bullet">
    ///   <item>
    ///     <b>Section-level</b> — instructor, subject, course level, campus,
    ///     section-type, tags. If any section-level predicate fails, all of that
    ///     section's meetings are skipped.
    ///   </item>
    ///   <item>
    ///     <b>Meeting-level</b> — room and meeting-type. If a meeting-level predicate
    ///     fails, only that one slot is skipped.
    ///   </item>
    /// </list>
    ///
    /// <b>Subject focus:</b> a section outside the focus emits nothing here, and this test comes
    /// before every ordinary filter (focus is the outer layer; the filter narrows within it). A section hidden by the
    /// focus is still picked up by <see cref="BuildOverlayBlocks"/> when it matches the overlay, because overlays
    /// ignore the focus.
    ///
    /// Overlay marking: blocks for sections in <paramref name="overlayMatchedIds"/> are
    /// emitted with <c>IsOverlay=true</c>. For room overlays the meeting's
    /// <c>RoomId</c> is compared against <see cref="FilterSnapshot.SelectedOverlayId"/>
    /// directly, per-meeting.
    /// </summary>
    /// <param name="sections">All sections for the selected semester(s).</param>
    /// <param name="snap">Snapshot of the current filter and overlay state.</param>
    /// <param name="lookups">Entity lookup dictionaries (courses, instructors, etc.).</param>
    /// <param name="overlayMatchedIds">
    /// Pre-computed set of section IDs that match the section-level overlay, as returned
    /// by <see cref="ComputeOverlayMatchedSectionIds"/>. Pass an empty set when no
    /// section-level overlay is active.
    /// </param>
    /// <param name="isInFocus">
    /// Tells whether a section is inside the subject focus (normally <see cref="FocusService.Matches"/>). Null means
    /// "no focus", every section is considered; that is what the focus-All case and the existing pipeline tests pass.
    /// </param>
    /// <param name="subjectColorFor">
    /// A section's subject marker colour (normally <see cref="SubjectColorPresenter.ColorFor"/>), copied onto each of
    /// its blocks as <see cref="SectionMeetingBlock.SubjectColor"/>. Null means no colours.
    /// </param>
    /// <returns>
    /// All <see cref="SectionMeetingBlock"/> objects for meetings that survived the focus and all
    /// filter predicates. Not yet deduplicated.
    /// </returns>
    internal static List<GridBlock> BuildFilteredBlocks(
        IReadOnlyList<Section> sections,
        FilterSnapshot snap,
        GridLookups lookups,
        HashSet<string> overlayMatchedIds,
        Func<Section, bool>? isInFocus = null,
        Func<Section, string>? subjectColorFor = null)
    {
        var blocks = new List<GridBlock>();

        foreach (var section in sections)
        {
            // ── Subject focus: the outer layer, applied before every ordinary filter ───
            if (isInFocus is not null && !isInFocus(section)) continue;

            // ── Section-level filters ──────────────────────────────────────────────

            if (snap.FilterInstructor)
            {
                // OR within the instructor dimension:
                //   "Not staffed" sentinel → section must have no instructor assignments.
                //   Named instructors      → section must be assigned to at least one.
                // The two are mutually exclusive in the UI, but the OR handles both for
                // robustness (e.g. if filter state is restored from a saved preset).
                bool passes = (snap.NotStaffedSelected && !section.InstructorIds.Any())
                           || (snap.NamedInstructorIds.Count > 0
                               && section.InstructorIds.Any(snap.NamedInstructorIds.Contains));
                if (!passes) continue;
            }

            if (snap.FilterSubject)
            {
                if (section.CourseId is null || !lookups.Courses.TryGetValue(section.CourseId, out var c))
                    continue;
                if (!snap.SubjectIds.Contains(c.SubjectId))
                    continue;
            }

            // OR within the course dimension: section must belong to one of the selected courses.
            if (snap.FilterCourse && !snap.CourseIds.Contains(section.CourseId ?? string.Empty))
                continue;

            if (snap.FilterLevel)
            {
                // Level is stored on the section itself (copied from the course at save
                // time), so no course lookup is needed here. Sections with no level
                // assigned never match a level filter selection.
                if (!snap.LevelIds.Contains(section.Level ?? string.Empty))
                    continue;
            }

            if (snap.FilterCampus && !snap.CampusIds.Contains(section.CampusId ?? string.Empty))
                continue;

            if (snap.FilterSectionType && !snap.SectionTypeIds.Contains(section.SectionTypeId ?? string.Empty))
                continue;

            if (snap.FilterDeliveryType && !snap.DeliveryTypeIds!.Contains(section.DeliveryTypeId ?? string.Empty))
                continue;

            // Tags: by default the section must carry ALL selected tags; with "any" one is enough.
            if (!snap.PassesTagFilter(section.TagIds))
                continue;

            // ── Build display label (DRY helper used by all three passes) ──────────
            var (label, initials) = BuildSectionLabel(section, lookups.Courses, lookups.Instructors);
            bool sectionIsOverlay  = overlayMatchedIds.Contains(section.Id);
            // "Emphasize Unstaffed" mode: staffed sections are de-emphasised with a
            // strikethrough in the grid; unstaffed sections are highlighted.
            bool isDeemphasized    = snap.EmphasizeUnstaffedSelected && section.InstructorIds.Any();
            bool isEmphasized      = snap.EmphasizeUnstaffedSelected && !section.InstructorIds.Any();
            // Subject marker colour (colour by subject); empty when colours are off or the subject has none.
            var subjectColor       = subjectColorFor?.Invoke(section) ?? string.Empty;
            // The ticked tags it carries when it carries more than one in "any" mode (the multi-tag mark); else empty.
            var multiTagNames      = snap.MultiTagNames(section.TagIds);

            // ── Meeting-level filters and block emission ───────────────────────────
            for (int meetingIndex = 0; meetingIndex < section.Schedule.Count; meetingIndex++)
            {
                var slot = section.Schedule[meetingIndex];
                if (snap.FilterRoom)
                {
                    // OR within the room dimension: "Unroomed" sentinel → meeting has
                    // no room assigned; named rooms → meeting is in one of those rooms.
                    bool passes = (snap.UnroomedSelected && string.IsNullOrEmpty(slot.RoomId))
                               || (snap.NamedRoomIds.Count > 0
                                   && snap.NamedRoomIds.Contains(slot.RoomId ?? string.Empty));
                    if (!passes) continue;
                }

                if (snap.FilterMeetingType && !snap.MeetingTypeIds.Contains(slot.MeetingTypeId ?? string.Empty))
                    continue;

                // For room overlays, IsOverlay is determined per-meeting; for section-level
                // overlays it was already resolved above by checking overlayMatchedIds.
                bool isOverlay = sectionIsOverlay;
                if (!isOverlay && snap.HasOverlay && snap.OverlayType == "Room")
                    isOverlay = slot.RoomId == snap.SelectedOverlayId;

                var semName = lookups.SemesterIdToName.TryGetValue(section.SemesterId, out var n) ? n : string.Empty;
                var semColor = lookups.SemesterIdToColor.TryGetValue(section.SemesterId, out var c) ? c : string.Empty;
                blocks.Add(new SectionMeetingBlock(
                    slot.Day, slot.StartMinutes, slot.EndMinutes,
                    isOverlay, label, initials, section.Id, section.SemesterId, semName, semColor,
                    SectionDaySchedule.FormatFrequency(slot.Frequency),
                    Flag: section.Flag,
                    IsDeemphasized: isDeemphasized,
                    IsEmphasized: isEmphasized,
                    SubjectColor: subjectColor,
                    MultiTagNames: multiTagNames,
                    MeetingIndex: meetingIndex));
            }
        }

        return blocks;
    }

    /// <summary>
    /// Pass 2 of block collection: injects overlay-matched meetings that were NOT
    /// already emitted by Pass 1 (<see cref="BuildFilteredBlocks"/>).
    ///
    /// Without this pass, an overlay would only highlight sections that also pass all
    /// active filters — sections hidden by a filter would not appear on the grid at all.
    /// This pass ensures overlay matches are always visible regardless of other filters.
    ///
    /// Behaviour by overlay type:
    /// <list type="bullet">
    ///   <item>
    ///     <b>Instructor / Tag overlay</b> — adds all meetings for every section in
    ///     <paramref name="overlayMatchedIds"/> that was not already added by Pass 1.
    ///   </item>
    ///   <item>
    ///     <b>Room overlay</b> — adds only the specific meetings whose <c>RoomId</c>
    ///     equals <see cref="FilterSnapshot.SelectedOverlayId"/> and that were not
    ///     already added.
    ///   </item>
    /// </list>
    ///
    /// All blocks emitted here carry <c>IsOverlay=true</c>. Returns an empty list when
    /// no overlay is active.
    ///
    /// <b>Overlays ignore the subject focus.</b> This pass takes no focus test on purpose:
    /// <paramref name="overlayMatchedIds"/> and the room scan are built from every section, so an out-of-focus
    /// section that Pass 1 skipped is added here just as a filter-excluded one is. An instructor overlay that hid
    /// the instructor's out-of-focus sections would make them look free when they are busy.
    /// </summary>
    /// <param name="sections">All sections for the selected semester(s).</param>
    /// <param name="snap">Snapshot of the current filter and overlay state.</param>
    /// <param name="lookups">Entity lookup dictionaries (courses, instructors, etc.).</param>
    /// <param name="filteredBlocks">
    /// The blocks already collected by Pass 1. Used to determine which meetings have
    /// already been added so this pass does not produce duplicates.
    /// </param>
    /// <param name="overlayMatchedIds">
    /// Pre-computed set of section IDs that match the section-level overlay.
    /// Only used for Instructor and Tag overlay types.
    /// </param>
    /// <param name="subjectColorFor">
    /// A section's subject marker colour, as for <see cref="BuildFilteredBlocks"/>; null means no colours. Overlay
    /// blocks get the marker too; the red overlay styling of the text and border is unchanged.
    /// </param>
    /// <returns>
    /// A list of <see cref="SectionMeetingBlock"/> objects that are in the overlay but
    /// were absent from <paramref name="filteredBlocks"/>. Not yet deduplicated.
    /// </returns>
    internal static List<GridBlock> BuildOverlayBlocks(
        IReadOnlyList<Section> sections,
        FilterSnapshot snap,
        GridLookups lookups,
        IReadOnlyList<GridBlock> filteredBlocks,
        HashSet<string> overlayMatchedIds,
        Func<Section, string>? subjectColorFor = null)
    {
        var blocks = new List<GridBlock>();
        if (!snap.HasOverlay) return blocks;

        if (snap.OverlayType != "Room")
        {
            // Instructor or Tag overlay: add all meetings for matched sections whose
            // section ID was not already written by Pass 1. Build a HashSet for O(1)
            // lookups rather than iterating filteredBlocks O(n) per section.
            var alreadyAddedSectionIds = filteredBlocks
                .OfType<SectionMeetingBlock>()
                .Select(b => b.SectionId)
                .ToHashSet();

            foreach (var sectionId in overlayMatchedIds)
            {
                if (alreadyAddedSectionIds.Contains(sectionId)) continue;

                var section = sections.FirstOrDefault(s => s.Id == sectionId);
                if (section is null) continue;

                var (label, initials) = BuildSectionLabel(section, lookups.Courses, lookups.Instructors);
                var semName = lookups.SemesterIdToName.TryGetValue(section.SemesterId, out var n) ? n : string.Empty;
                var semColor = lookups.SemesterIdToColor.TryGetValue(section.SemesterId, out var c) ? c : string.Empty;
                var subjectColor = subjectColorFor?.Invoke(section) ?? string.Empty;
                var multiTagNames = snap.MultiTagNames(section.TagIds);

                for (int meetingIndex = 0; meetingIndex < section.Schedule.Count; meetingIndex++)
                {
                    var slot = section.Schedule[meetingIndex];
                    blocks.Add(new SectionMeetingBlock(
                        slot.Day, slot.StartMinutes, slot.EndMinutes,
                        true, label, initials, section.Id, section.SemesterId, semName, semColor,
                        SectionDaySchedule.FormatFrequency(slot.Frequency),
                        Flag: section.Flag,
                        SubjectColor: subjectColor,
                        MultiTagNames: multiTagNames,
                    MeetingIndex: meetingIndex));
                }
            }
        }
        else
        {
            // Room overlay: add only the meetings in the overlay room that were not
            // already added by Pass 1. Build a HashSet of (sectionId, day, start, end)
            // tuples from Pass 1 for O(1) duplicate checking.
            var overlayRoomId = snap.SelectedOverlayId ?? string.Empty;
            var alreadyAdded = filteredBlocks
                .OfType<SectionMeetingBlock>()
                .Select(b => (b.SectionId, b.Day, b.StartMinutes, b.EndMinutes))
                .ToHashSet();

            foreach (var section in sections)
            {
                var (label, initials) = BuildSectionLabel(section, lookups.Courses, lookups.Instructors);
                var semName = lookups.SemesterIdToName.TryGetValue(section.SemesterId, out var n) ? n : string.Empty;
                var semColor = lookups.SemesterIdToColor.TryGetValue(section.SemesterId, out var c) ? c : string.Empty;
                var subjectColor = subjectColorFor?.Invoke(section) ?? string.Empty;
                var multiTagNames = snap.MultiTagNames(section.TagIds);

                for (int meetingIndex = 0; meetingIndex < section.Schedule.Count; meetingIndex++)
                {
                    var slot = section.Schedule[meetingIndex];
                    if (slot.RoomId != overlayRoomId) continue;
                    if (alreadyAdded.Contains((section.Id, slot.Day, slot.StartMinutes, slot.EndMinutes))) continue;

                    blocks.Add(new SectionMeetingBlock(
                        slot.Day, slot.StartMinutes, slot.EndMinutes,
                        true, label, initials, section.Id, section.SemesterId, semName, semColor,
                        SectionDaySchedule.FormatFrequency(slot.Frequency),
                        Flag: section.Flag,
                        SubjectColor: subjectColor,
                        MultiTagNames: multiTagNames,
                    MeetingIndex: meetingIndex));
                }
            }
        }

        return blocks;
    }

    /// <summary>
    /// Pass 3 of block collection: loads instructor commitments from the database and
    /// converts them into <see cref="CommitmentBlock"/> objects.
    ///
    /// Commitments are independent of sections — an instructor's meetings and office-hours
    /// obligations can appear side-by-side on the same grid regardless of what sections
    /// that instructor teaches. They participate in the same overlap/column-split layout
    /// engine as section meetings. If a commitment shares the exact same time span as a
    /// section meeting on the same day, the two entries are stacked inside one tile.
    ///
    /// Commitments are only injected under an instructor overlay (not room or tag overlays)
    /// because commitments belong to an instructor, not to a room or tag.
    ///
    /// <see cref="CommitmentBlock.IsOverlay"/> is hardcoded <c>true</c>, so commitments
    /// always render with the overlay (red) style.
    ///
    /// No deduplication guard is needed: commitments are fetched once per semester for
    /// this specific instructor, so the repository cannot return the same record twice.
    /// </summary>
    /// <param name="semesters">The selected semesters; each is queried independently.</param>
    /// <param name="overlayInstructorId">
    /// The instructor ID whose commitments should be loaded.
    /// Pass <c>null</c> or an empty string when no instructor overlay is active; the
    /// method returns an empty list immediately without touching the database.
    /// </param>
    /// <returns>
    /// A list of <see cref="CommitmentBlock"/> objects for the overlay instructor across
    /// all selected semesters. Empty when <paramref name="overlayInstructorId"/> is null.
    /// </returns>
    private List<GridBlock> BuildCommitmentBlocks(
        IReadOnlyList<SemesterDisplay> semesters,
        string? overlayInstructorId)
    {
        var blocks = new List<GridBlock>();
        if (string.IsNullOrEmpty(overlayInstructorId)) return blocks;

        foreach (var sd in semesters)
        {
            var commitments = _commitmentRepo.GetByInstructor(sd.Semester.Id, overlayInstructorId);
            foreach (var c in commitments)
                blocks.Add(new CommitmentBlock(c.Day, c.StartMinutes, c.EndMinutes, c.Name, c.Id, sd.Semester.Id, sd.Semester.Name, sd.Semester.Color ?? string.Empty));
        }
        return blocks;
    }

    /// <summary>
    /// Pass 4 of block collection: emits one <see cref="MeetingBlock"/> for every
    /// scheduled slot across all meetings in the currently loaded <see cref="MeetingStore"/>
    /// cache. Meeting blocks are always shown (no filter predicates apply to them in
    /// this pass — they are never filtered out by the section-dimension filters).
    /// Called only when <see cref="GridFilterViewModel.ShowMeetings"/> is true.
    /// </summary>
    /// <param name="semesters">The selected semesters; used to resolve semester name/color.</param>
    /// <returns>A list of <see cref="MeetingBlock"/> objects for all meeting slots.</returns>
    private List<GridBlock> BuildMeetingBlocks(IReadOnlyList<SemesterDisplay> semesters)
    {
        var blocks        = new List<GridBlock>();
        var semIdToName   = semesters.ToDictionary(sd => sd.Semester.Id, sd => sd.Semester.Name);
        var semIdToColor  = semesters.ToDictionary(sd => sd.Semester.Id, sd => sd.Semester.Color ?? string.Empty);
        var instructors   = _instructorRepo.GetAll().ToDictionary(i => i.Id);

        foreach (var meeting in _meetingStore.Meetings)
        {
            // Initials shortened to MeetingInitialsShown + "+N"; the full name list always feeds the hover
            // tooltip (empty when no attendees).
            var (attendees, attendeeList, _) =
                BuildInstructorText(meeting.InstructorIds, instructors, MeetingInitialsShown);

            semIdToName.TryGetValue(meeting.SemesterId,  out var semName);
            semIdToColor.TryGetValue(meeting.SemesterId, out var semColor);

            foreach (var slot in meeting.Schedule)
            {
                blocks.Add(new MeetingBlock(
                    slot.Day, slot.StartMinutes, slot.EndMinutes,
                    IsOverlay: false,
                    meeting.Title, attendees, meeting.Id,
                    meeting.SemesterId, semName ?? string.Empty, semColor ?? string.Empty,
                    FrequencyAnnotation: SectionDaySchedule.FormatFrequency(slot.Frequency),
                    AttendeeList: attendeeList));
            }
        }
        return blocks;
    }

    /// <summary>
    /// Pass 4: builds blocks from all active shared schedules (cross-department CSV imports).
    /// Each set's meetings are injected once per selected semester so they appear in the correct
    /// sub-column in multi-semester mode.
    /// </summary>
    private List<GridBlock> BuildSharedScheduleBlocks(List<SemesterDisplay> semesters)
    {
        if (!_sharedScheduleService.HasAny) return [];

        var blocks = new List<GridBlock>();
        foreach (var sd in semesters)
        {
            blocks.AddRange(_sharedScheduleService.BuildBlocks(
                sd.Semester.Id, sd.Semester.Name, sd.Semester.Color ?? string.Empty));
        }
        return blocks;
    }

    /// <summary>
    /// Removes duplicate blocks from the combined block list, keeping the first occurrence.
    ///
    /// A block is a duplicate when another block with the same
    /// (entity-id, semester-id, day, start-time, end-time) tuple has already been seen.
    /// The entity ID is the <c>SectionId</c> for <see cref="SectionMeetingBlock"/> and
    /// the <c>CommitmentId</c> for <see cref="CommitmentBlock"/>.
    ///
    /// Why duplicates can arise: the same section meeting can appear in both Pass 1
    /// (filtered blocks) and Pass 2 (overlay-only blocks). Pass 1 sets <c>IsOverlay</c>
    /// correctly based on the overlay match status; Pass 2 always sets it <c>true</c>.
    /// Keeping the first occurrence (Pass 1) preserves the correct overlay flag.
    ///
    /// The <c>SemesterId</c> is included in the key to guard against the unlikely but
    /// theoretically possible case where two semesters share a section ID.
    ///
    /// <see cref="CommitmentBlock"/> objects are fetched once per instructor per semester
    /// by design, so they cannot be duplicated; they pass through unchanged.
    /// </summary>
    /// <param name="blocks">
    /// The combined output of Pass 1, Pass 2, and Pass 3 (in that order). The ordering
    /// matters: when duplicates exist, the first occurrence is kept.
    /// </param>
    /// <returns>
    /// A new <see cref="List{T}"/> containing only the first occurrence of each
    /// unique block.
    /// </returns>
    /// <exception cref="InvalidOperationException">
    /// Thrown if an unknown <see cref="GridBlock"/> subtype is encountered. This would
    /// indicate that a new GridBlock subtype was added without updating this method.
    /// </exception>
    internal static List<GridBlock> DeduplicateBlocks(IEnumerable<GridBlock> blocks)
    {
        // Local helper extracts the entity ID regardless of GridBlock subtype.
        // If a new subtype is added, the exhaustive switch will throw at runtime,
        // which is preferable to silently dropping data.
        static string EntityId(GridBlock b) => b switch
        {
            SectionMeetingBlock s => s.SectionId,
            CommitmentBlock c     => c.CommitmentId,
            MeetingBlock m        => m.MeetingId,
            SharedScheduleBlock sh => $"shared:{sh.Label}:{sh.SourceLabel}",
            _ => throw new InvalidOperationException($"Unknown GridBlock subtype: {b.GetType().Name}")
        };

        var seen   = new HashSet<(string, string, int, int, int)>();
        var result = new List<GridBlock>();

        foreach (var block in blocks)
        {
            var key = (EntityId(block), block.SemesterId, block.Day, block.StartMinutes, block.EndMinutes);
            if (seen.Add(key))
                result.Add(block);
        }
        return result;
    }

    /// <summary>
    /// Assembles the final <see cref="GridData"/> structure and updates all display-facing
    /// observable properties from the processed block list. This is the last step of the
    /// reload pipeline, called after deduplication.
    ///
    /// Responsibilities:
    /// <list type="bullet">
    ///   <item>
    ///     Builds per-day (and per-semester sub-column in multi-semester mode) tile layouts
    ///     by calling <see cref="ComputeTiles"/> for each day/semester combination.
    ///   </item>
    ///   <item>
    ///     Assigns <see cref="GridData"/> so the view renders the updated grid.
    ///   </item>
    ///   <item>
    ///     Updates <see cref="SemesterLine"/> and <see cref="SemesterLineSegments"/> for
    ///     the header.
    ///   </item>
    ///   <item>
    ///     Updates <see cref="SubjectFilterSummary"/> (e.g. "History · Mathematics" when
    ///     subject filters are active).
    ///   </item>
    /// </list>
    /// </summary>
    /// <param name="semesters">The selected semesters; used for column headers and line building.</param>
    /// <param name="allBlocks">The fully-processed, deduplicated block list from all three passes.</param>
    private void UpdateDisplayProperties(
        IReadOnlyList<SemesterDisplay> semesters,
        IReadOnlyList<GridBlock> allBlocks,
        GridAccessMarks? accessMarks = null)
    {
        // Grid end is always 22:00. Grid start is 07:30 when any block starts before 08:00
        // (to accommodate early meetings), otherwise 08:00 to avoid wasting vertical space.
        const int earlyStart   = 7 * 60 + 30;  // 450 — 07:30
        const int defaultStart = 8 * 60;        // 480 — 08:00
        const int lastRow      = 22 * 60;       // 1320 — 22:00

        int firstRow = allBlocks.Any(b => b.StartMinutes < defaultStart) ? earlyStart : defaultStart;

        var settings = AppSettings.Current;
        var dayNumbers = new List<int> { 1, 2, 3, 4, 5 };
        if (settings.IncludeSaturday) dayNumbers.Add(6);
        if (settings.IncludeSunday)   dayNumbers.Add(7);

        // Folded days must be shown days (Saturday/Sunday turned off drops out, rule 3); if that leaves no open
        // shown day, the week opens up again (P2-5).
        var stillFolded = _foldedDays.Where(dayNumbers.Contains).ToHashSet();
        if (dayNumbers.All(stillFolded.Contains)) stillFolded.Clear();
        SetFoldedDays(stillFolded);

        var dayNames = new Dictionary<int, string>
        {
            [1] = "Monday", [2] = "Tuesday",  [3] = "Wednesday",
            [4] = "Thursday", [5] = "Friday", [6] = "Saturday", [7] = "Sunday"
        };

        // In single-semester mode: one column per day.
        // In multi-semester mode: N sub-columns per day (one per semester), ordered as
        // [Mon/Sem1, Mon/Sem2, Tue/Sem1, Tue/Sem2, ...]. The renderer uses SemesterCount
        // to know how many consecutive columns belong to the same day group.
        bool isMultiSemester = semesters.Count > 1;
        var dayColumns = new List<GridDayColumn>();

        foreach (var dayNum in dayNumbers)
        {
            bool folded = _foldedDays.Contains(dayNum);
            var summary = folded ? SummarizeDay(allBlocks, dayNum) : null;
            bool firstSubColumn = true;

            foreach (var sd in semesters)
            {
                // A folded day carries no tiles (nothing to measure); its first sub-column carries the summary.
                if (folded)
                {
                    dayColumns.Add(new GridDayColumn(dayNames[dayNum], dayNum, [], sd.Semester.Name,
                        sd.Semester.Color ?? string.Empty, IsFolded: true, Folded: firstSubColumn ? summary : null));
                    firstSubColumn = false;
                    continue;
                }

                // In multi-semester mode, each sub-column contains only that semester's blocks.
                // In single-semester mode, SemesterId filtering is omitted for robustness
                // (all blocks should share the single semester ID, but we don't depend on it).
                var dayBlocks = isMultiSemester
                    ? allBlocks
                        .Where(b => b.Day == dayNum && b.SemesterId == sd.Semester.Id)
                        .OrderBy(b => b.StartMinutes).ThenBy(b => b.EndMinutes)
                        .ToList()
                    : allBlocks
                        .Where(b => b.Day == dayNum)
                        .OrderBy(b => b.StartMinutes).ThenBy(b => b.EndMinutes)
                        .ToList();

                dayColumns.Add(new GridDayColumn(dayNames[dayNum], dayNum, ComputeTiles(dayBlocks, sd.Semester.Name, sd.Semester.Color ?? string.Empty), sd.Semester.Name, sd.Semester.Color ?? string.Empty));
            }
        }

        GridData = new GridData(firstRow, lastRow, dayColumns, semesters.Count)
        {
            ProgramConflicts = accessMarks?.Conflicts ?? [],
            ConflictHoverLines = accessMarks?.HoverLines ?? new Dictionary<(string SectionId, int Day), IReadOnlyList<string>>(),
            RepeatedAccessHovers = accessMarks?.RepeatedLooks ?? new HashSet<(string SectionId, int Day)>(),
        };

        // ── Semester line and colored segment chips ────────────────────────────
        // Single-semester mode: "Year — Semester" (e.g. "2025-2026 — Fall")
        // Multi-semester mode:  "Year — Sem1, Sem2" plus colored segment chips.
        SemesterLine = semesters.Count == 1
            ? semesters[0].DisplayName
            : $"{_semesterContext.SelectedAcademicYear?.Name} — " +
              string.Join(", ", semesters.Select(s => s.Semester.Name));

        BuildSemesterLineSegments(semesters);

        // ── Subject filter summary ─────────────────────────────────────────────
        // Shows "History · Mathematics" (etc.) in the header when subject filters are active.
        var selectedSubjectNames = Filter.Subjects
            .Where(s => s.IsSelected)
            .Select(s => s.Name)
            .ToList();
        SubjectFilterSummary = selectedSubjectNames.Count > 0
            ? string.Join(" · ", selectedSubjectNames)
            : string.Empty;

        // Update shared schedule header badge
        if (_sharedScheduleService.HasAny)
        {
            var parts = _sharedScheduleService.Sets.Select(s => $"{s.SourceLabel} ({s.Sections.Count})");
            SharedScheduleBadge = "Shared: " + string.Join(" · ", parts);
        }
        else
        {
            SharedScheduleBadge = string.Empty;
        }
    }

    /// <summary>
    /// Converts a GridBlock to the TileEntry record consumed by the renderer.
    ///
    /// For SectionMeetingBlocks: the label, initials, section ID, and overlay flag
    /// are all passed through. The renderer uses SectionId for selection highlighting
    /// and IsOverlay for red styling.
    ///
    /// For CommitmentBlocks: the commitment name becomes the label; initials and
    /// SectionId are set to empty string (commitments are not selectable and have no
    /// instructor initials displayed). IsOverlay is hardcoded true (CommitmentBlock
    /// itself hardcodes it, so this just passes it through) and IsCommitment is true,
    /// which tells the renderer to suppress click interactions (no selection, no
    /// right-click context menu, no hand cursor).
    ///
    /// If a new GridBlock subtype is added in future, add a case here. The exhaustive
    /// switch will throw at runtime if a new subtype is forgotten.
    /// </summary>
    private static TileEntry ToEntry(GridBlock block) => block switch
    {
        SectionMeetingBlock s => new TileEntry(s.Label, s.Initials, s.SectionId, s.IsOverlay, false, s.FrequencyAnnotation, s.IsDeemphasized, IsEmphasized: s.IsEmphasized, Flag: s.Flag, SubjectColor: s.SubjectColor, MultiTagNames: s.MultiTagNames, MeetingIndex: s.MeetingIndex, Access: s.Access),
        CommitmentBlock c     => new TileEntry(c.Name,  string.Empty, string.Empty, true,  IsCommitment: true),
        // Meeting blocks: carry the MeetingId so double-click can route to the editor.
        // IsCommitment=true is kept so the right-click context menu (section-only) is
        // suppressed; IsMeeting=true lets the pointer handler distinguish meetings from
        // plain commitments and allow double-click through.
        MeetingBlock m        => new TileEntry(m.Title, m.Attendees,  m.MeetingId,  false, IsCommitment: true, IsMeeting: true, FrequencyAnnotation: m.FrequencyAnnotation, AttendeeList: m.AttendeeList),
        SharedScheduleBlock sh => new TileEntry(sh.Label, string.Empty, string.Empty, IsCommitment: true, IsSharedSchedule: true, FrequencyAnnotation: sh.FrequencyAnnotation),
        _ => throw new InvalidOperationException($"Unknown GridBlock type: {block.GetType().Name}")
    };

    /// <summary>
    /// Builds positioned tiles for one day's blocks.
    /// Blocks with identical start+end are merged into a single tile (stacked entries).
    /// Overlapping blocks (different time spans) are placed side-by-side.
    /// </summary>
    /// <summary>
    /// Computes the tile layout for a single day's blocks (already filtered by day and semester).
    /// All blocks in this call belong to the same semester, so semesterName is provided
    /// and propagated to each resulting GridTile for use by the renderer.
    /// </summary>
    internal static List<GridTile> ComputeTiles(List<GridBlock> blocks, string semesterName = "", string semesterColor = "")
    {
        var tiles = new List<GridTile>();
        if (blocks.Count == 0) return tiles;

        // Step 1: merge blocks with identical start+end into combined tile entries.
        var merged = new List<(int Start, int End, List<TileEntry> Entries)>();
        var mergeIndex = new Dictionary<(int, int), int>();

        foreach (var block in blocks)
        {
            var key = (block.StartMinutes, block.EndMinutes);
            if (mergeIndex.TryGetValue(key, out int idx))
            {
                merged[idx].Entries.Add(ToEntry(block));
            }
            else
            {
                mergeIndex[key] = merged.Count;
                merged.Add((block.StartMinutes, block.EndMinutes, [ToEntry(block)]));
            }
        }

        // Sort merged tiles by start then end
        merged.Sort((a, b) => a.Start != b.Start ? a.Start.CompareTo(b.Start) : a.End.CompareTo(b.End));

        // Step 2: group into overlap clusters
        var clusters     = new List<List<int>>();
        var clusterMaxEnd = new List<int>();

        for (int i = 0; i < merged.Count; i++)
        {
            var m = merged[i];
            int clusterIdx = -1;
            for (int c = 0; c < clusters.Count; c++)
            {
                if (m.Start < clusterMaxEnd[c]) { clusterIdx = c; break; }
            }
            if (clusterIdx == -1)
            {
                clusters.Add([i]);
                clusterMaxEnd.Add(m.End);
            }
            else
            {
                clusters[clusterIdx].Add(i);
                clusterMaxEnd[clusterIdx] = Math.Max(clusterMaxEnd[clusterIdx], m.End);
            }
        }

        // Step 3: assign column slots greedily within each cluster
        foreach (var cluster in clusters)
        {
            var colEnds = new List<int>();

            foreach (var idx in cluster)
            {
                var m = merged[idx];
                int col = -1;
                for (int c = 0; c < colEnds.Count; c++)
                {
                    if (m.Start >= colEnds[c]) { col = c; break; }
                }
                if (col == -1) { col = colEnds.Count; colEnds.Add(0); }
                colEnds[col] = m.End;

                tiles.Add(new GridTile(m.Entries, m.Start, m.End, col, cluster.Count, semesterName, semesterColor));
            }

            // Fix OverlapCount to actual column count used
            int actualCols = colEnds.Count;
            for (int t = tiles.Count - cluster.Count; t < tiles.Count; t++)
            {
                var old = tiles[t];
                tiles[t] = old with { OverlapCount = actualCols, SemesterName = semesterName, SemesterColor = semesterColor };
            }
        }

        return tiles;
    }

    /// <summary>
    /// Computes cumulative Y-offsets for each 30-minute gridline, expanding slots where
    /// tile content height exceeds the time-proportional height. Expansion for each tile
    /// is distributed proportionally across the 30-minute slots it spans, weighted by
    /// the number of minutes the tile overlaps with each slot.
    /// </summary>
    /// <remarks>
    /// This correctly handles tiles whose start or end time is not 30-minute-aligned
    /// (e.g. a 45-minute tile starting at 8:45). The overlap fraction for each slot is
    /// computed as <c>overlapMinutes / tileSpanMinutes</c>, ensuring the total distributed
    /// expansion across all covered slots always equals the tile's full expansion.
    /// </remarks>
    /// <param name="tileHeightMap">
    /// Maps <c>(startMinutes, endMinutes)</c> → <c>(timeBasedH, actualH)</c>.
    /// <c>timeBasedH</c> is the pixel height derived from the time span alone (before any
    /// content expansion). <c>actualH</c> is the measured layout height. Only entries
    /// where <c>actualH &gt; timeBasedH</c> contribute expansion to any slot.
    /// In multi-column (multi-semester) mode this map stores the tallest measured height
    /// across all columns sharing the same time span, so that all columns expand uniformly.
    /// </param>
    /// <param name="firstRowMinutes">Start of the visible grid range, in minutes from midnight.</param>
    /// <param name="lastRowMinutes">End of the visible grid range, in minutes from midnight.</param>
    /// <returns>
    /// Dictionary keyed by gridline time (minutes from midnight, stepping by 30 from
    /// <paramref name="firstRowMinutes"/> to <paramref name="lastRowMinutes"/> inclusive).
    /// The value at each key is the total cumulative Y expansion (in pixels) contributed
    /// by all slots that precede that gridline. The expansion generated by the slot
    /// <em>at</em> a given gridline has not yet been added to that gridline's offset entry —
    /// it will instead appear in the next gridline's offset.
    /// </returns>
    internal static Dictionary<int, double> ComputeGridlineOffsets(
        IReadOnlyDictionary<(int start, int end), (double timeBasedH, double actualH)> tileHeightMap,
        int firstRowMinutes,
        int lastRowMinutes)
    {
        var    gridlineYOffsets = new Dictionary<int, double>();
        double cumulativeOffset = 0;

        for (int mins = firstRowMinutes; mins <= lastRowMinutes; mins += 30)
        {
            gridlineYOffsets[mins] = cumulativeOffset;

            // Find the maximum expansion any tile needs distributed to this slot.
            double expansionThisSlot = 0;

            foreach (var ((start, end), (timeBasedH, actualH)) in tileHeightMap)
            {
                // A tile contributes to this slot only if it overlaps [mins, mins+30).
                // Using strict inequality on end handles tiles whose end aligns exactly
                // with a gridline — they belong entirely to the preceding slot(s).
                if (start >= mins + 30 || end <= mins) continue;

                if (actualH <= timeBasedH) continue;

                // Distribute this tile's expansion proportionally: each slot receives a
                // share equal to its overlap with the tile as a fraction of the full span.
                int    tileSpanMinutes   = end - start;
                int    overlapMinutes    = Math.Min(mins + 30, end) - Math.Max(mins, start);
                double expansionFraction = (double)overlapMinutes / tileSpanMinutes;
                double slotExpansion     = (actualH - timeBasedH) * expansionFraction;

                expansionThisSlot = Math.Max(expansionThisSlot, slotExpansion);
            }

            cumulativeOffset += expansionThisSlot;
        }

        return gridlineYOffsets;
    }

    /// <summary>
    /// Builds colored semester line segments for display in the header.
    /// In single-semester mode, shows just the semester name. In multi-semester mode,
    /// shows the academic year followed by colored segment buttons for each semester.
    /// </summary>
    private void BuildSemesterLineSegments(IReadOnlyList<SemesterDisplay> semesters)
    {
        var segments = new List<SemesterLineSegment>();

        if (semesters.Count == 0)
        {
            SemesterLineSegments = segments;
            return;
        }

        if (semesters.Count == 1)
        {
            // Single semester: show just the semester name without color background
            // (colors are only needed to distinguish between multiple semesters).
            // Empty SemesterName+HexColor is the view's signal to render the pill uncolored.
            var sem = semesters[0];
            segments.Add(new SemesterLineSegment(sem.Semester.Name, string.Empty, string.Empty));
        }
        else
        {
            // Multi-semester: show academic year (plain text), then colored segments for each semester
            var ayName = _semesterContext.SelectedAcademicYear?.Name ?? "";
            if (!string.IsNullOrEmpty(ayName))
            {
                segments.Add(new SemesterLineSegment($"{ayName} —", string.Empty, string.Empty));
            }

            foreach (var sem in semesters)
            {
                segments.Add(new SemesterLineSegment(
                    sem.Semester.Name, sem.Semester.Name, sem.Semester.Color ?? string.Empty));
            }
        }

        SemesterLineSegments = segments;
    }

}
