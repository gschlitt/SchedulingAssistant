using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TermPoint.Data.Repositories;
using TermPoint.Services;
using TermPoint.Services.Access;

namespace TermPoint.ViewModels.Access;

/// <summary>
/// The Access tab beside Workload: one row per access watch with its mark, health line, change line, shares line,
/// "Show on grid" eye and conflict switch, and an "Add a watch" button. Singleton. Rows are updated whenever
/// <see cref="AccessState.Changed"/> fires (every section reload, grid-content change and eye click, so a semester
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
/// a row expands it in place (several can be); expanding never changes the grid. Schedule View follows the one watch
/// whose "Show on grid" eye is on (the registered <see cref="AccessPicture"/>); its expanded row shows the registered
/// <see cref="Detail"/>, whose ticks, pins and stepping act on the grid. Any other expanded row has its own private
/// picture and detail, disposed when the row collapses, goes, or its watch goes onto the grid. Each row carries its
/// watch's change since the starting point (<see cref="AccessState.ChangesSinceStart"/>), one line per semester that
/// changed, and the watches it shares usable sections with.</para>
///
/// <para><b>Pages.</b> The tab shows one of three pages (<see cref="Page"/>): the list, the page of a course checked
/// alone (<see cref="Detail"/>, opened from Check all courses, which it returns to) and Check all courses
/// (<see cref="Check"/>).</para>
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
    // A row's own picture and detail while it is expanded and not on the grid (the grid's row uses Detail).
    private readonly Dictionary<string, (AccessPicture Picture, AccessWatchDetailViewModel Detail)> _private = [];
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

    /// <summary>The detail of the open watch or checked course: the tab's second page.</summary>
    public AccessWatchDetailViewModel Detail { get; }

    /// <summary>Check all courses: the tab's third page.</summary>
    public AccessCheckViewModel Check { get; }

    /// <summary>Which page the tab shows.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsListPage))]
    [NotifyPropertyChangedFor(nameof(IsDetailPage))]
    [NotifyPropertyChangedFor(nameof(IsCheckPage))]
    private AccessTabPage _page = AccessTabPage.List;

    /// <summary>True while the list of watches shows.</summary>
    public bool IsListPage => Page == AccessTabPage.List;

    /// <summary>True while the detail of a watch (or of a checked course) shows.</summary>
    public bool IsDetailPage => Page == AccessTabPage.Detail;

    /// <summary>True while Check all courses shows.</summary>
    public bool IsCheckPage => Page == AccessTabPage.Check;

    /// <summary>The Check all courses button's text.</summary>
    public string CheckAllCoursesText => AccessText.CheckAllCoursesText;

    /// <summary>Runs Check all courses and shows its page (the setup wizard comes first when it is not done and this computer can save).</summary>
    public IRelayCommand CheckAllCoursesCommand { get; }

    /// <summary>Expands a row in place, or collapses it (clicking the row). Several rows can be expanded at once.</summary>
    public IRelayCommand<AccessWatchRowViewModel> ToggleExpandCommand { get; }

    /// <summary>
    /// The row's "Show on grid" eye: Schedule View follows that watch (its worst semester first), or no watch when the
    /// eye was already on. One at a time; expanding a row never changes the grid.
    /// </summary>
    public IRelayCommand<AccessWatchRowViewModel> ShowOnGridCommand { get; }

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

    /// <summary>True when any watch needs a look (drives the dot on the tab).</summary>
    [ObservableProperty] private bool _needsALook;

    /// <summary>
    /// A row's conflict switch (→← under its "Show on grid" eye): turns marking all of that watch's conflicts on or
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

    /// <summary>The list's bold heading.</summary>
    public string ListHeadingText => AccessText.ListHeadingText;

    public string AddWatchButtonText => AccessText.AddWatchButtonText;

    /// <summary>The Add a watch command; raises <see cref="AddWatchRequested"/>. Disabled while this computer cannot save.</summary>
    public IRelayCommand AddWatchCommand { get; }

    /// <summary>True only while the write lock is ours.</summary>
    public bool CanAddWatch => _toggler.CanToggle;

    /// <summary>The Add a watch button's tooltip: the button's name, or why it is off.</summary>
    public string AddWatchTip => CanAddWatch ? AddWatchEnabledTip : AddWatchReadOnlyTip;

    /// <summary>The Set up command: asks the main window to open the setup wizard (the invitation's button).</summary>
    public IRelayCommand SetUpCommand { get; }

    /// <summary>
    /// True once access watches are set up. Until then Add a watch is hidden (Greg,
    /// 2026-11-25): watches start from the setup.
    /// </summary>
    public bool IsSetUp => _isSetUp;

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
    public AccessTabViewModel(
        AccessState state, SemesterContext semesters, ICampusRepository campusRepo, AccessWatchToggler toggler,
        AccessSetupService setup, AccessPicture picture, AccessWatchDetailViewModel detail, AccessCheckViewModel check,
        SectionStore sectionStore)
    {
        _sectionStore = sectionStore;
        _setup = setup;
        _picture = picture;
        Detail = detail;
        Check = check;
        _state = state;
        _semesters = semesters;
        _campusRepo = campusRepo;
        _toggler = toggler;
        AddWatchCommand = new RelayCommand(() => AddWatchRequested?.Invoke(), () => CanAddWatch);
        SetUpCommand = new RelayCommand(() => _setup.RequestSetupWizard(), () => _setup.CanSave);
        CheckAllCoursesCommand = new RelayCommand(Check.Run);
        UnwatchCommand = new RelayCommand<AccessWatchRowViewModel>(Unwatch, _ => CanAddWatch);
        ToggleExpandCommand = new RelayCommand<AccessWatchRowViewModel>(ToggleExpand);
        ShowOnGridCommand = new RelayCommand<AccessWatchRowViewModel>(ToggleOnGrid);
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

    /// <summary>Re-reads the write lock for the Add a watch button.</summary>
    private void OnCanToggleChanged()
    {
        OnPropertyChanged(nameof(CanAddWatch));
        OnPropertyChanged(nameof(AddWatchTip));
        OnPropertyChanged(nameof(UnwatchTip));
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
        }
        catch (Exception ex)
        {
            App.Logger.LogError(ex, "AccessTabViewModel.Refresh");
        }
        OnCanToggleChanged();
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
            var line = AccessText.HealthLine(semester.Inputs, analysis, CampusName);
            if (several)
                line = $"{(semesterNames.TryGetValue(semester.SemesterId, out var sn) ? sn : semester.SemesterId)}: {line}";
            if (!old.TryGetValue(watch.Tag.Id, out var row))
                row = new AccessWatchRowViewModel(watch.Tag.Name, line, analysis.Health, watch.Tag.Id, semester.SemesterId);
            row.HealthTip = AccessText.RowTip(semester.Inputs, analysis, watch.Tag.Name);
            row.Update(watch.Tag.Name, line, analysis.Health, semester.SemesterId,
                ChangeLinesOf(snapshot, watch.Tag.Id, several, semesterNames, row.Changes),
                SharesOf(semester, watch.Tag.Id, usable[semester.SemesterId]));
            row.IsMarkingAll = _state.IsMarkingAll(watch.Tag.Id);
            rows.Add(row);
        }

        // By name only, so a row never moves when its watch's health changes (Greg, 2026-11-30: a watch that gained a
        // full slate jumped down the list).
        var sorted = rows.OrderBy(r => r.Name, StringComparer.OrdinalIgnoreCase).ToList();
        // Rows that went (unwatched) let go of their own detail.
        foreach (var gone in old.Values.Where(r => !sorted.Contains(r))) Collapse(gone);
        SyncRows(sorted);
        SyncDetails();
        _anyRowNeedsALook = sorted.Any(r => r.IsAttention);
        OnPropertyChanged(nameof(HasRows));
        OnPropertyChanged(nameof(IsEmpty));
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
    /// same sections, by name, each a link. Empty when none.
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
        pieces.Add(new AccessSharePiece(AccessText.SharesLead, null));
        for (int i = 0; i < others.Count; i++)
        {
            if (i > 0) pieces.Add(new AccessSharePiece(i == others.Count - 1 ? " and " : ", ", null));
            var otherId = others[i].Tag.Id;
            pieces.Add(new AccessSharePiece(others[i].Tag.Name, new RelayCommand(() => ExpandAndScrollTo(otherId))));
        }
        pieces.Add(new AccessSharePiece(".", null));
        return pieces;
    }

    /// <summary>A shares link: expands that watch's row and scrolls to it.</summary>
    /// <param name="tagId">The watch's tag id.</param>
    private void ExpandAndScrollTo(string tagId)
    {
        var row = Rows.FirstOrDefault(r => r.TagId == tagId);
        if (row is null) return;
        if (!row.IsExpanded) ToggleExpand(row);
        row.ScrollRequest++;
    }

    /// <summary>Expands a row in place, or collapses it.</summary>
    /// <param name="row">The row clicked.</param>
    private void ToggleExpand(AccessWatchRowViewModel? row)
    {
        if (row is null) return;
        if (row.IsExpanded) Collapse(row);
        else
        {
            row.IsExpanded = true;
            SyncDetails();
        }
    }

    /// <summary>Collapses a row and lets go of its own detail.</summary>
    /// <param name="row">The row.</param>
    private void Collapse(AccessWatchRowViewModel row)
    {
        row.IsExpanded = false;
        row.Detail = null;
        DropPrivate(row.TagId);
    }

    /// <summary>Disposes a row's own picture and detail, if it has them.</summary>
    /// <param name="tagId">The row's tag id.</param>
    private void DropPrivate(string tagId)
    {
        if (!_private.Remove(tagId, out var own)) return;
        own.Detail.Dispose();
        own.Picture.Dispose();
    }

    /// <summary>
    /// The grid eye: shows the row's watch on the grid, or none when it already was. Ticks, pins and stepping start
    /// afresh for the watch that goes onto the grid (a private picture's are not carried over).
    /// </summary>
    /// <param name="row">The row whose eye was clicked.</param>
    private void ToggleOnGrid(AccessWatchRowViewModel? row)
    {
        if (row is null) return;
        if (GridTagId == row.TagId) _picture.Close();
        else _picture.OpenWatch(row.TagId, row.SemesterId.Length == 0 ? null : row.SemesterId);
    }

    /// <summary>The watch Schedule View follows, or null (none, or a course checked alone).</summary>
    private string? GridTagId => _picture.IsOpen && !_picture.IsCourseOnly ? _picture.TagId : null;

    /// <summary>
    /// Gives every row its grid eye state and every expanded row its detail: the registered <see cref="Detail"/> for
    /// the watch on the grid, its own picture and detail for any other (made when first needed, dropped when the
    /// watch goes onto the grid).
    /// </summary>
    private void SyncDetails()
    {
        string? grid = GridTagId;
        foreach (var row in Rows)
        {
            row.IsOnGrid = row.TagId == grid;
            if (!row.IsExpanded) continue;
            if (row.IsOnGrid)
            {
                DropPrivate(row.TagId);
                row.Detail = Detail;
                continue;
            }
            if (!_private.TryGetValue(row.TagId, out var own))
            {
                var picture = new AccessPicture(_state);
                picture.OpenWatch(row.TagId, row.SemesterId.Length == 0 ? null : row.SemesterId);
                own = (picture, new AccessWatchDetailViewModel(picture, _state, _toggler, _semesters, _campusRepo, _sectionStore, showsOnGrid: false));
                _private[row.TagId] = own;
            }
            row.Detail = own.Detail;
        }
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
            if (change is null) continue;
            string prefix = several
                ? $"{(semesterNames.TryGetValue(semester.SemesterId, out var sn) ? sn : semester.SemesterId)}: "
                : string.Empty;
            var line = new AccessChangeLineViewModel(AccessText.ChangeLine(semester.Inputs, change, would: false), prefix);
            line.IsListOpen = previous.Any(p => p.IsListOpen && p.Text == line.Text);
            lines.Add(line);
        }
        return lines;
    }

    /// <summary>
    /// The registered picture changed. A course checked alone makes the detail the page (remembering where to go back
    /// to) and closing it returns there. A watch opening or closing is the grid eye: the list stays, and the rows'
    /// eyes and details follow (<see cref="SyncDetails"/>).
    /// </summary>
    private void OnPictureChanged()
    {
        if (_picture.IsCourseOnly)
        {
            if (Page != AccessTabPage.Detail)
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
    /// back to the list.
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
            default:
                return false;
        }
    }

    /// <summary>How bad a health is, for picking a watch's worst semester: attention (and too large) over fragile over ok.</summary>
    private static int Rank(AccessHealth health) =>
        health is AccessHealth.Attention or AccessHealth.TooLarge ? 2 : health == AccessHealth.Fragile ? 1 : 0;
}
