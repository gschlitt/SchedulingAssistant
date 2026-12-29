using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TermPoint.Data.Repositories;
using TermPoint.Services;
using TermPoint.Services.Access;
using TermPoint.ViewModels.GridView;

namespace TermPoint.ViewModels.Access;

/// <summary>
/// The Access tab beside Workload: one row per access watch with its mark, health line, change line, shares line,
/// conflict switch, and an "Add a watch" button. Singleton. Rows are updated whenever
/// <see cref="AccessState.Changed"/> fires (every section reload, grid-content change and switch click, so a semester
/// switch is covered too); a row is kept across updates (by its tag), so its expanded detail stays.
///
/// <para><b>Several semesters (Q43).</b> Each semester is analysed on its own. A watch has one row, taken from its
/// worst semester (attention, then fragile, then ok); when more than one semester is loaded the health line is
/// prefixed with that semester's name so the user knows which one the row speaks of.</para>
///
/// <para><b>Read-only.</b> Looking at watches and the conflict switches (a per-computer view setting) work
/// without the write lock; adding a watch does not (<see cref="CanAddWatch"/>).</para>
///
/// <para><b>Reporting by change</b> (design revision, 2026-11-30). Every watch that is on stays in the list. Clicking
/// a row opens its watch in place, one at a time, and the open watch is the one Schedule View shows (the registered
/// <see cref="AccessPicture"/>; Greg, 2026-12-01, replacing a per-row "Show on grid" eye). Its row shows the
/// registered <see cref="Detail"/>, whose ticks, pins and stepping act on the grid. Each row carries its
/// watch's change since the starting point (<see cref="AccessState.ChangesSinceStart"/>), one line per semester that
/// changed, and the watches it shares usable sections with.</para>
///
/// <para><b>Pages.</b> The tab shows one of four pages (<see cref="Page"/>): the list, the page of a course checked
/// alone (<see cref="Detail"/>, opened from Check all courses, which it returns to) and Check all courses
/// (<see cref="Check"/>). The fourth is the route that is on (<see cref="Route"/>; Greg, 2026-12-22): it opens when a route
/// starts and goes when it ends. Leaving the page keeps the route on; the list then shows the route's heading as a link
/// back to it.</para>
/// </summary>
public sealed partial class AccessTabViewModel : ViewModelBase
{
    private readonly AccessState _state;
    private readonly SemesterContext _semesters;
    private readonly ICampusRepository _campusRepo;
    private readonly AccessWatchToggler _toggler;
    private readonly AccessSetupService _setup;
    private readonly AccessPicture _picture;
    private readonly SectionStore _sectionStore;
    private bool _isSetUp;
    private AccessTabPage _returnPage = AccessTabPage.List;

    /// <summary>The tooltip of the Add a watch button when it is enabled (approved wording).</summary>
    // approved wording
    public const string AddWatchEnabledTip = "Add a watch";

    /// <summary>The tooltip of the Add a watch button when this computer cannot save (approved wording).</summary>
    // approved wording
    public const string AddWatchReadOnlyTip = "Read-only: you can look at watches but not change them.";

    /// <summary>Raised when the user clicks Add a watch; the main window opens the filter's Tags popup with its note.</summary>
    public event Action? AddWatchRequested;

    /// <summary>Raised when the user asks to open a course in Courses (from Check all courses); the main window opens the Courses flyout.</summary>
    public event Action<string>? OpenCoursesRequested;

    /// <summary>
    /// Raised by a shares line's "Add to view" with the other watches' tag ids; the main window adds them to the grid's
    /// tag filter as "any" (<see cref="ViewModels.GridView.GridFilterViewModel.ShowSectionsWithTags"/>), so their
    /// sections show beside the open watch's.
    /// </summary>
    public event Action<IReadOnlyList<string>>? ShowTagsRequested;

    /// <summary>The detail of the open watch or checked course: the tab's second page.</summary>
    public AccessWatchDetailViewModel Detail { get; }

    /// <summary>Check all courses: the tab's third page.</summary>
    public AccessCheckViewModel Check { get; }

    /// <summary>The "I need to move this" route: the tab's fourth page while one is on (one that fixes a watch's problem shows in the watch's detail instead). Null in tests that need none.</summary>
    public GuidanceRouteViewModel? Route { get; }

    /// <summary>Which page the tab shows.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsListPage))]
    [NotifyPropertyChangedFor(nameof(IsDetailPage))]
    [NotifyPropertyChangedFor(nameof(IsCheckPage))]
    [NotifyPropertyChangedFor(nameof(IsRoutePage))]
    private AccessTabPage _page = AccessTabPage.List;

    /// <summary>True while the list of watches shows.</summary>
    public bool IsListPage => Page == AccessTabPage.List;

    /// <summary>True while the detail of a watch (or of a checked course) shows.</summary>
    public bool IsDetailPage => Page == AccessTabPage.Detail;

    /// <summary>True while Check all courses shows.</summary>
    public bool IsCheckPage => Page == AccessTabPage.Check;

    /// <summary>True while the route's page shows.</summary>
    public bool IsRoutePage => Page == AccessTabPage.Route;

    /// <summary>The route page's back link: to the list, with the route still on.</summary>
    public string LeaveRouteText => AccessText.BackToWatchesText;

    /// <summary>Leaves the route's page; the route stays on.</summary>
    public IRelayCommand LeaveRoutePageCommand { get; }

    /// <summary>Brings the route that is on back into view (the list's link, <see cref="ShowsRouteLink"/>).</summary>
    public IRelayCommand ShowRoutePageCommand { get; }

    /// <summary>Whether the list shows the link to the route: one is on, and it does not already show in the open watch's detail.</summary>
    public bool ShowsRouteLink => Route is { IsActive: true } && !IsRouteInPlace;

    /// <summary>The Check all courses button's text.</summary>
    public string CheckAllCoursesText => AccessText.CheckAllCoursesText;

    /// <summary>Runs Check all courses and shows its page (the setup wizard comes first when it is not done and this computer can save).</summary>
    public IRelayCommand CheckAllCoursesCommand { get; }

    /// <summary>
    /// Opens a row's watch in place, or closes it (clicking the row). One watch is open at a time, and the open watch
    /// is the one Schedule View shows (Greg, 2026-12-01, going back to the earlier model): opening another closes the
    /// first. Replaced a separate "Show on grid" eye per row, which let several rows be expanded with only one of them
    /// on the grid and needed a private picture per expanded row.
    /// </summary>
    public IRelayCommand<AccessWatchRowViewModel> ToggleExpandCommand { get; }

    /// <summary>Goes back to the list, closing the open watch when there is one.</summary>
    public IRelayCommand BackToListCommand { get; }

    /// <summary>
    /// Escape in the tab: backs out one level (<see cref="GoBack"/>). Off on the list, so Escape there is left to
    /// others (an open flyout).
    /// </summary>
    public IRelayCommand EscapeCommand { get; }

    /// <summary>The watches by name (ordinal, ignoring case): a stable order, so rows never move as health changes.</summary>
    public ObservableCollection<AccessWatchRowViewModel> Rows { get; } = new();

    /// <summary>True when at least one watch exists.</summary>
    public bool HasRows => Rows.Count > 0;

    /// <summary>True when there are no watches.</summary>
    public bool IsEmpty => Rows.Count == 0;

    /// <summary>
    /// The quiet line of an empty list once access watches are set up (Greg, 2026-12-02: the tab was blank). Before
    /// setup the invitation says what to do instead.
    /// </summary>
    public bool ShowNoWatchesLine => _isSetUp && Rows.Count == 0;

    /// <summary>The empty list's line.</summary>
    public string NoWatchesText => AccessText.NoWatchesText;

    /// <summary>True when any watch needs a look (drives the dot on the tab).</summary>
    [ObservableProperty] private bool _needsALook;

    /// <summary>
    /// A row's conflict switch (→← beside the open watch's name): turns marking all of that watch's conflicts on or
    /// off (<see cref="AccessState.SetMarkAll"/>). A per-computer view setting, so it works read-only too.
    /// </summary>
    public IRelayCommand<AccessWatchRowViewModel> ToggleMarkAllCommand { get; }

    /// <summary>The Add a watch button's text.</summary>
    /// <summary>
    /// Stops watching a row's tag from the list (the eye at the row's left), as the detail's Watching button does: the
    /// tag stays and so do its sections. A refused or failed save shows in <see cref="ListErrorMessage"/>.
    /// </summary>
    public IRelayCommand<AccessWatchRowViewModel> UnwatchCommand { get; }

    /// <summary>The eye's hover on a row: what a click does, or why it can't (read-only).</summary>
    public string UnwatchTip => CanAddWatch ? AccessText.UnwatchTip : AccessText.ReadOnlyTip;

    /// <summary>Why the eye on a row did nothing (read-only, or the save failed); null when it worked.</summary>
    [ObservableProperty] private string? _listErrorMessage;

    /// <summary>True when the over-capacity setting shows: there is a watch it applies to.</summary>
    public bool ShowOverage => _isSetUp && Rows.Count > 0;

    /// <summary>
    /// Whether the over-capacity setting can be changed: this computer can save, and no route is on. A route compares the
    /// timetable with how it was at the start, so a change part way would credit or blame the user's moves for it.
    /// </summary>
    public bool CanChangeOverage => CanAddWatch && Route is not { IsActive: true };

    /// <summary>The words before the over-capacity box.</summary>
    public string OverageLabel => AccessText.OverageLabel;

    /// <summary>The word after the over-capacity box.</summary>
    public string OverageUnit => AccessText.OverageUnit;

    /// <summary>The over-capacity setting's tooltip, or why it can't be changed.</summary>
    public string OverageTip => !CanAddWatch ? AccessText.ReadOnlyTip
        : CanChangeOverage ? AccessText.OverageTip : AccessText.OverageOnRouteTip;

    /// <summary>
    /// How far sections may go over capacity, in percent, as typed; saved by <see cref="CommitOverageCommand"/> when
    /// focus leaves the box or Enter is pressed. Blank means 0.
    /// </summary>
    [ObservableProperty] private string _overageText = "0";

    /// <summary>True when <see cref="OverageText"/> is neither blank nor a whole number from 0 to 100 (the box shows red and nothing is saved).</summary>
    [ObservableProperty] private bool _overageIsInvalid;

    /// <summary>Saves <see cref="OverageText"/> when it is valid and changed.</summary>
    public IRelayCommand CommitOverageCommand { get; }

    /// <summary>The saved percent <see cref="OverageText"/> last showed, so a redraw for any other reason keeps what is typed.</summary>
    private int? _overageSeen;

    /// <summary>The list's bold heading.</summary>
    public string ListHeadingText => AccessText.ListHeadingText;

    public string AddWatchButtonText => AccessText.AddWatchButtonText;

    /// <summary>
    /// The Add a watch command; raises <see cref="AddWatchRequested"/>. Disabled while this computer cannot save. Before
    /// setup (watches converted from an older version) the setup wizard opens first, and the Tags popup opens only when
    /// it has saved (Greg, 2026-12-02), as ticking a first watch in the filter bar does.
    /// </summary>
    public IRelayCommand AddWatchCommand { get; }

    /// <summary>True only while the write lock is ours.</summary>
    public bool CanAddWatch => _toggler.CanToggle;

    /// <summary>The Add a watch button's tooltip: the button's name, or why it is off.</summary>
    public string AddWatchTip => CanAddWatch ? AddWatchEnabledTip : AddWatchReadOnlyTip;

    /// <summary>The Set up command: asks the main window to open the setup wizard (the invitation's button).</summary>
    public IRelayCommand SetUpCommand { get; }

    /// <summary>True once access watches are set up.</summary>
    public bool IsSetUp => _isSetUp;

    /// <summary>
    /// Whether Add a watch shows: once set up, or before setup when there already are watches (converted from an older
    /// version; Greg, 2026-12-02). With neither, the invitation is the way in (Greg, 2026-11-25: watches start from the
    /// setup).
    /// </summary>
    public bool ShowAddWatch => _isSetUp || Rows.Count > 0;

    /// <summary>True when the invitation shows: access watches are not set up and this computer can save.</summary>
    public bool ShowSetupInvite => !_isSetUp && _setup.CanSave;

    /// <summary>True when the quiet read-only line shows instead: not set up, and this computer cannot save.</summary>
    public bool ShowSetupReadOnlyLine => !_isSetUp && !_setup.CanSave;

    /// <summary>The invitation's title.</summary>
    public string SetupInviteTitle => AccessText.SetupInviteTitle;

    /// <summary>The invitation's button text.</summary>
    public string SetupInviteButton => AccessText.SetupInviteButton;

    /// <summary>The invitation's link text: "What's an access watch?".</summary>
    public string WhatIsAWatchLink => AccessText.WhatIsAWatchLink;

    /// <summary>Opens the help page or video on access watches in the browser.</summary>
    public IRelayCommand WhatIsAWatchCommand { get; } = new RelayCommand(() => PlatformProcess.OpenUri(AccessText.WhatIsAWatchUri));

    /// <summary>The read-only line's sentence, naming the section types that look like components.</summary>
    public string SetupReadOnlyText => AccessText.SetupReadOnlyText(_setup.LikelyComponentNames());

    /// <summary>Creates the tab and fills it from the current access state.</summary>
    /// <param name="state">The access results.</param>
    /// <param name="semesters">The loaded semesters (their names).</param>
    /// <param name="campusRepo">Campus names for the health lines.</param>
    /// <param name="toggler">Says whether this computer may change watches.</param>
    /// <param name="setup">The access setup: whether it is done, whether this computer can save, and how to open the wizard.</param>
    /// <param name="picture">The open watch the detail and the grid read.</param>
    /// <param name="detail">The detail page.</param>
    /// <param name="check">The Check all courses page.</param>
    /// <param name="sectionStore">For a row's own detail (its section links select sections).</param>
    /// <param name="route">The route shown as the tab's fourth page; null for none.</param>
    public AccessTabViewModel(
        AccessState state, SemesterContext semesters, ICampusRepository campusRepo, AccessWatchToggler toggler,
        AccessSetupService setup, AccessPicture picture, AccessWatchDetailViewModel detail, AccessCheckViewModel check,
        SectionStore sectionStore, GuidanceRouteViewModel? route = null)
    {
        Route = route;
        LeaveRoutePageCommand = new RelayCommand(() => GoBack());
        ShowRoutePageCommand = new RelayCommand(ShowRoute);
        if (route is not null)
            route.PropertyChanged += (_, e) => { if (e.PropertyName == nameof(GuidanceRouteViewModel.IsActive)) OnRouteOnOrOff(); };
        _sectionStore = sectionStore;
        _setup = setup;
        _picture = picture;
        Detail = detail;
        Check = check;
        _state = state;
        _semesters = semesters;
        _campusRepo = campusRepo;
        _toggler = toggler;
        AddWatchCommand = new RelayCommand(AddWatch, () => CanAddWatch);
        SetUpCommand = new RelayCommand(() => _setup.RequestSetupWizard(), () => _setup.CanSave);
        CheckAllCoursesCommand = new RelayCommand(Check.Run);
        UnwatchCommand = new RelayCommand<AccessWatchRowViewModel>(Unwatch, _ => CanAddWatch);
        CommitOverageCommand = new RelayCommand(CommitOverage);
        ToggleExpandCommand = new RelayCommand<AccessWatchRowViewModel>(ToggleExpand);
        ToggleMarkAllCommand = new RelayCommand<AccessWatchRowViewModel>(row =>
        {
            if (row is not null) _state.SetMarkAll(row.TagId, !_state.IsMarkingAll(row.TagId));
        });
        BackToListCommand = new RelayCommand(() => { _picture.Close(); Page = AccessTabPage.List; });
        EscapeCommand = new RelayCommand(() => GoBack(), () => Page != AccessTabPage.List);
        _picture.Changed += OnPictureChanged;
        Detail.BackRequested += _picture.Close;
        Check.ShowRequested += () => Page = AccessTabPage.Check;
        Check.BackRequested += () => Page = AccessTabPage.List;
        Check.OpenInCoursesRequested += id => OpenCoursesRequested?.Invoke(id);
        _setup.CanSaveChanged += OnCanToggleChanged;
        // Never unsubscribed: singletons that live as long as the services of one database.
        _state.Changed += Refresh;
        _state.SeatsChanged += Refresh;
        _toggler.CanToggleChanged += OnCanToggleChanged;
        Refresh();
    }

    /// <summary>Stops watching the row's tag; a refused or failed save is shown above the list.</summary>
    /// <param name="row">The row whose eye was clicked.</param>
    private void Unwatch(AccessWatchRowViewModel? row)
    {
        if (row is null) return;
        try
        {
            ListErrorMessage = null;
            _toggler.SetWatched(row.TagId, false);
        }
        catch (InvalidOperationException)
        {
            ListErrorMessage = AccessText.ReadOnlyTip;
        }
        catch (Exception ex)
        {
            App.Logger.LogError(ex, "AccessTabViewModel.Unwatch");
            ListErrorMessage = AccessText.WatchNotChangedText;
        }
    }

    /// <summary>The typed percent: 0 for blank, the number when it is a whole number from 0 to 100.</summary>
    /// <param name="text">The text typed.</param>
    /// <returns>The percent, or null when the text is none.</returns>
    internal static int? ParseOverage(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return 0;
        return int.TryParse(text.Trim(), System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var n)
            && n <= 100 ? n : null;
    }

    /// <summary>Marks the box red while what is typed can't be saved.</summary>
    /// <param name="value">The text now typed.</param>
    partial void OnOverageTextChanged(string value) => OverageIsInvalid = ParseOverage(value) is null;

    /// <summary>Shows the saved percent in the box.</summary>
    /// <param name="saved">The saved percent.</param>
    private void ShowSavedOverage(int saved)
    {
        _overageSeen = saved;
        OverageText = saved.ToString(System.Globalization.CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// Saves the typed percent when it is valid. Afterwards the box shows what is saved, also when the save was refused
    /// or failed; the reason then shows in <see cref="ListErrorMessage"/>.
    /// </summary>
    private void CommitOverage()
    {
        if (ParseOverage(OverageText) is not { } percent) return;
        try
        {
            if (percent != _toggler.OveragePercent)
            {
                ListErrorMessage = CanAddWatch && !CanChangeOverage ? AccessText.OverageOnRouteTip : null;
                if (ListErrorMessage is null) _toggler.SetOveragePercent(percent);
            }
            ShowSavedOverage(_toggler.OveragePercent);
        }
        catch (InvalidOperationException)
        {
            ListErrorMessage = AccessText.ReadOnlyTip;
            ShowSavedOverage(_overageSeen ?? 0);
        }
        catch (Exception ex)
        {
            App.Logger.LogError(ex, "AccessTabViewModel.CommitOverage");
            ListErrorMessage = AccessText.OverageNotSavedText;
            ShowSavedOverage(_overageSeen ?? 0);
        }
    }

    /// <summary>Re-reads whether the over-capacity setting can be changed, and its tooltip.</summary>
    private void OnCanChangeOverageChanged()
    {
        OnPropertyChanged(nameof(CanChangeOverage));
        OnPropertyChanged(nameof(OverageTip));
    }

    /// <summary>Re-reads the write lock for the Add a watch button.</summary>
    private void OnCanToggleChanged()
    {
        OnPropertyChanged(nameof(CanAddWatch));
        OnPropertyChanged(nameof(AddWatchTip));
        OnPropertyChanged(nameof(UnwatchTip));
        OnCanChangeOverageChanged();
        UnwatchCommand.NotifyCanExecuteChanged();
        AddWatchCommand.NotifyCanExecuteChanged();
        SetUpCommand.NotifyCanExecuteChanged();
        OnPropertyChanged(nameof(ShowSetupInvite));
        OnPropertyChanged(nameof(ShowSetupReadOnlyLine));
    }

    /// <summary>
    /// Rebuilds <see cref="Rows"/> from <see cref="AccessState.Current"/> (the analysis is worked out here, once per
    /// state, for every watch) and the properties that follow them. A failure is logged and leaves the rows as they
    /// were: it must never break the reload that raised the change.
    /// </summary>
    public void Refresh()
    {
        try
        {
            _isSetUp = _setup.IsSetUp;
            OnPropertyChanged(nameof(IsSetUp));
            OnPropertyChanged(nameof(ShowSetupInvite));
            OnPropertyChanged(nameof(ShowSetupReadOnlyLine));
            OnPropertyChanged(nameof(SetupReadOnlyText));
            RebuildRows();
            if (_toggler.OveragePercent is var saved && saved != _overageSeen) ShowSavedOverage(saved);
        }
        catch (Exception ex)
        {
            App.Logger.LogError(ex, "AccessTabViewModel.Refresh");
        }
        OnCanToggleChanged();
    }

    /// <summary>Asks for the Tags popup, opening the setup wizard first when watches are not set up yet.</summary>
    private void AddWatch()
    {
        if (!_setup.IsSetUp && _setup.CanSave) _setup.RequestSetupWizard(() => AddWatchRequested?.Invoke());
        else AddWatchRequested?.Invoke();
    }

    /// <summary>Builds one row per watch from its worst semester and replaces <see cref="Rows"/>' contents.</summary>
    private void RebuildRows()
    {
        var snapshot = _state.Current;
        bool several = snapshot.Semesters.Count > 1;
        var campuses = _campusRepo.GetAll().ToDictionary(c => c.Id, c => c.Name);
        string CampusName(string? id) => id is not null && campuses.TryGetValue(id, out var n) ? n : "another campus";
        var semesterNames = _semesters.SelectedSemesters.ToDictionary(s => s.Semester.Id, s => s.Semester.Name);

        var byTag = snapshot.Semesters.Values
            .SelectMany(s => s.Watches.Select(w => (Semester: s, Watch: w)))
            .GroupBy(x => x.Watch.Tag.Id)
            .Select(g => g.OrderByDescending(x => Rank(x.Watch.Analysis.Health)).First())
            .ToList();
        // What each watch's students can use, per semester, for the shares lines.
        var usable = snapshot.Semesters.Values.ToDictionary(
            s => s.SemesterId,
            s => s.Watches.ToDictionary(w => w.Tag.Id, w => AccessChanges.UsableSectionIds(w.Analysis)));

        var old = Rows.ToDictionary(r => r.TagId);
        var rows = new List<AccessWatchRowViewModel>();
        foreach (var (semester, watch) in byTag)
        {
            var analysis = watch.Analysis;
            var seats = AccessText.HostedPhrase(_state.HostedOf(semester.SemesterId, watch.Tag.Id), _state.SeatsPending,
                semester.WatchName, semester.Inputs.SeatRules.OveragePercent, watch.Watch.Students);
            var line = AccessText.HealthLine(semester.Inputs, analysis, CampusName, seats);
            if (several)
                line = $"{(semesterNames.TryGetValue(semester.SemesterId, out var sn) ? sn : semester.SemesterId)}: {line}";
            if (!old.TryGetValue(watch.Tag.Id, out var row))
                row = new AccessWatchRowViewModel(watch.Tag.Name, line, analysis.Health, watch.Tag.Id, semester.SemesterId);
            row.HealthTip = AccessText.RowTip(semester.Inputs, analysis, watch.Tag.Name) ?? seats?.Tip;
            row.MarkTip = AccessText.OkMarkTip(analysis);
            row.HasConflicts = analysis.ConflictCount > 0;
            row.Update(watch.Tag.Name, line, analysis.Health, semester.SemesterId,
                ChangeLinesOf(snapshot, watch.Tag.Id, several, semesterNames, row.Changes),
                SharesOf(semester, watch.Tag.Id, usable[semester.SemesterId]));
            row.IsMarkingAll = _state.IsMarkingAll(watch.Tag.Id);
            rows.Add(row);
        }

        // By name only, so a row never moves when its watch's health changes (Greg, 2026-11-30: a watch that gained a
        // full slate jumped down the list).
        var sorted = rows.OrderBy(r => r.Name, StringComparer.OrdinalIgnoreCase).ToList();
        // Rows that went (unwatched) let go of the detail.
        foreach (var gone in old.Values.Where(r => !sorted.Contains(r))) { gone.IsExpanded = false; gone.Detail = null; }
        SyncRows(sorted);
        SyncDetails();
        _anyRowNeedsALook = sorted.Any(r => r.IsAttention);
        OnPropertyChanged(nameof(HasRows));
        OnPropertyChanged(nameof(IsEmpty));
        OnPropertyChanged(nameof(ShowNoWatchesLine));
        OnPropertyChanged(nameof(ShowAddWatch));
        OnPropertyChanged(nameof(ShowOverage));
        NeedsALook = _anyRowNeedsALook;
    }

    /// <summary>Makes <see cref="Rows"/> hold these rows in this order, moving kept rows rather than rebuilding them.</summary>
    /// <param name="sorted">The rows in order.</param>
    private void SyncRows(IReadOnlyList<AccessWatchRowViewModel> sorted)
    {
        for (int i = Rows.Count - 1; i >= 0; i--)
            if (!sorted.Contains(Rows[i])) Rows.RemoveAt(i);
        for (int i = 0; i < sorted.Count; i++)
        {
            int at = Rows.IndexOf(sorted[i]);
            if (at < 0) Rows.Insert(i, sorted[i]);
            else if (at != i) Rows.Move(at, i);
        }
    }

    /// <summary>
    /// The shares line of one watch in pieces: the other watches of the semester whose students can use some of the
    /// same sections, by name, then "Add to view", which adds all their tags to the grid's tag filter beside the open
    /// watch's (<see cref="ShowTagsRequested"/>). Empty when none.
    /// </summary>
    /// <param name="semester">The semester the row speaks of.</param>
    /// <param name="tagId">The watch's tag id.</param>
    /// <param name="usable">Each watch's usable sections in that semester.</param>
    /// <returns>The pieces.</returns>
    private List<AccessSharePiece> SharesOf(SemesterAccess semester, string tagId, IReadOnlyDictionary<string, IReadOnlySet<string>> usable)
    {
        var mine = usable[tagId];
        var others = semester.Watches
            .Where(w => w.Tag.Id != tagId && usable[w.Tag.Id].Overlaps(mine))
            .OrderBy(w => w.Tag.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();
        var pieces = new List<AccessSharePiece>();
        if (others.Count == 0) return pieces;
        var names = AccessText.JoinAnd(others.Select(w => w.Tag.Name).ToList());
        pieces.Add(new AccessSharePiece(AccessText.SharesLead + names, null));
        var ids = others.Select(w => w.Tag.Id).ToList();
        pieces.Add(new AccessSharePiece(AccessText.AddToViewText, new RelayCommand(() => ShowTagsRequested?.Invoke(ids))));
        return pieces;
    }

    /// <summary>
    /// Opens the row's watch (its worst semester first), which closes any other and puts it on the grid, or closes it
    /// when it is already open. Ticks, pins and stepping start afresh for the watch that opens.
    /// </summary>
    /// <param name="row">The row clicked.</param>
    private void ToggleExpand(AccessWatchRowViewModel? row)
    {
        if (row is null) return;
        if (GridTagId == row.TagId) _picture.Close();
        else _picture.OpenWatch(row.TagId, row.SemesterId.Length == 0 ? null : row.SemesterId);
    }

    /// <summary>The watch that is open (and on the grid), or null (none, or a course checked alone).</summary>
    private string? GridTagId => _picture.IsOpen && !_picture.IsCourseOnly ? _picture.TagId : null;

    /// <summary>
    /// Expands the row of the open watch, with the registered <see cref="Detail"/>, and collapses every other. Runs
    /// whenever the picture or the rows change, so a watch opened from elsewhere (a notice, the legend bar's close)
    /// is followed too.
    /// </summary>
    private void SyncDetails()
    {
        string? open = GridTagId;
        foreach (var row in Rows)
        {
            row.IsExpanded = row.TagId == open;
            row.Detail = row.IsExpanded ? Detail : null;
        }
        OnPropertyChanged(nameof(ShowsRouteLink));
    }

    private bool _anyRowNeedsALook;

    /// <summary>
    /// The change lines of one watch: one per loaded semester in which it changed since its starting point, prefixed
    /// with the semester's name when several are loaded.
    /// </summary>
    /// <param name="snapshot">The current results.</param>
    /// <param name="tagId">The watched tag's id.</param>
    /// <param name="several">Whether several semesters are loaded.</param>
    /// <param name="semesterNames">The loaded semesters' names by id.</param>
    /// <param name="previous">The row's lines before, so a line that says the same keeps its list open.</param>
    /// <returns>The lines; empty when the watch did not change.</returns>
    private List<AccessChangeLineViewModel> ChangeLinesOf(
        AccessSnapshot snapshot, string tagId, bool several, IReadOnlyDictionary<string, string> semesterNames,
        IReadOnlyList<AccessChangeLineViewModel> previous)
    {
        var lines = new List<AccessChangeLineViewModel>();
        foreach (var semester in snapshot.Semesters.Values)
        {
            var change = _state.ChangesSinceStart(semester.SemesterId).FirstOrDefault(c => c.WatchId == tagId);
            // a section's capacity changes only the students, which no event above speaks of
            var students = AccessText.StudentsChangeText(_state.StudentsChange(semester.SemesterId, tagId))
                ?? AccessText.RoomChangeText(_state.RoomChange(semester.SemesterId, tagId));
            if (change is null && students is null) continue;
            string prefix = several
                ? $"{(semesterNames.TryGetValue(semester.SemesterId, out var sn) ? sn : semester.SemesterId)}: "
                : string.Empty;
            var line = new AccessChangeLineViewModel(AccessText.ChangeLine(semester.Inputs, change ?? WatchChange.None(tagId), would: false, students), prefix);
            line.IsListOpen = previous.Any(p => p.IsListOpen && p.Text == line.Text);
            lines.Add(line);
        }
        return lines;
    }

    /// <summary>
    /// A route started: its page shows, unless it fixes a watch's problem and so shows in place under it (Greg,
    /// 2026-12-27). It ended: the page beside it does.
    /// </summary>
    private void OnRouteOnOrOff()
    {
        OnCanChangeOverageChanged();
        if (Route is { IsActive: true, FixingProblem: null }) Page = AccessTabPage.Route;
        else if (Page == AccessTabPage.Route) Page = PageBesideRoute;
        OnPropertyChanged(nameof(ShowsRouteLink));
    }

    /// <summary>Whether the route that is on shows in place, in the open watch's detail.</summary>
    private bool IsRouteInPlace => Route is { IsActive: true, FixingProblem: { } fixing } route
        && GridTagId == fixing.WatchId && _picture.SemesterId == route.SemesterId;

    /// <summary>
    /// Brings the route that is on into view: opens the watch whose problem it fixes, or turns to its page. The page also
    /// serves a route whose watch can't be opened any more (no longer watched), so there is always a way to end it.
    /// </summary>
    private void ShowRoute()
    {
        if (Route is not { IsActive: true } route) return;
        if (route.FixingProblem?.WatchId is { } tagId && Rows.Any(r => r.TagId == tagId))
        {
            Page = AccessTabPage.List;
            _picture.OpenWatch(tagId, route.SemesterId);
        }
        if (!IsRouteInPlace) Page = AccessTabPage.Route;
    }

    /// <summary>Where leaving the route's page goes: the course checked alone when one is still open, else the list.</summary>
    private AccessTabPage PageBesideRoute => _picture.IsCourseOnly ? AccessTabPage.Detail : AccessTabPage.List;

    /// <summary>Whether a course checked alone was open at the last <see cref="OnPictureChanged"/>, so only opening one turns the page.</summary>
    private bool _courseWasOpen;

    /// <summary>
    /// The registered picture changed. A course checked alone makes the detail the page (remembering where to go back
    /// to) and closing it returns there. A watch opening or closing keeps the list, and the rows' expansion follows
    /// (<see cref="SyncDetails"/>).
    /// </summary>
    private void OnPictureChanged()
    {
        bool courseWasOpen = _courseWasOpen;
        _courseWasOpen = _picture.IsCourseOnly;
        if (_picture.IsCourseOnly)
        {
            // A redraw of the same course while a route is on must not take the route's page away.
            if (Page != AccessTabPage.Detail && !(courseWasOpen && Page == AccessTabPage.Route))
            {
                _returnPage = AccessTabPage.Check;
                Page = AccessTabPage.Detail;
            }
        }
        else if (Page == AccessTabPage.Detail)
        {
            Page = _returnPage;
        }
        SyncDetails();
    }

    /// <summary>
    /// Backs out one level, as Escape does in the r9 mock: the detail closes the open watch or course (the page goes
    /// back to the list, or to Check all courses when the course was opened from there), and Check all courses goes
    /// back to the list. The route's page is left with the route still on.
    /// </summary>
    /// <returns>True when a page closed; false on the list, where there is nothing to back out of.</returns>
    public bool GoBack()
    {
        switch (Page)
        {
            case AccessTabPage.Detail:
                _picture.Close();
                return true;
            case AccessTabPage.Check:
                Page = AccessTabPage.List;
                return true;
            case AccessTabPage.Route:
                Page = PageBesideRoute;
                return true;
            default:
                return false;
        }
    }

    /// <summary>How bad a health is, for picking a watch's worst semester: attention (and too large) over fragile over ok.</summary>
    private static int Rank(AccessHealth health) =>
        health is AccessHealth.Attention or AccessHealth.TooLarge ? 2 : health == AccessHealth.Fragile ? 1 : 0;
}
