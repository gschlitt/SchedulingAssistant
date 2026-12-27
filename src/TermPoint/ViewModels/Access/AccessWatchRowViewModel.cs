using CommunityToolkit.Mvvm.Input;
using TermPoint.Services.Access;

namespace TermPoint.ViewModels.Access;

/// <summary>The pages of the Access tab.</summary>
public enum AccessTabPage
{
    /// <summary>The list of watches.</summary>
    List,
    /// <summary>The detail of the open watch, or of a course checked on its own.</summary>
    Detail,
    /// <summary>Check all courses.</summary>
    Check,
    /// <summary>The "I need to move this" route that is on.</summary>
    Route,
}

/// <summary>
/// One change line under a watch's name (design revision "reporting by change"): the change since the starting point,
/// in the "changed" colour, with ▸ opening the full list when the line was collapsed. The open state is the only
/// thing that changes; the tab rebuilds its rows (and these) when the access state changes.
/// </summary>
public sealed partial class AccessChangeLineViewModel : CommunityToolkit.Mvvm.ComponentModel.ObservableObject
{
    /// <summary>The line, e.g. "Added access to 9 sections in 3 courses · Lost access to 2".</summary>
    public string Text { get; }

    /// <summary>When collapsed: the full list of section changes, one course per line; empty otherwise.</summary>
    public IReadOnlyList<string> Details { get; }

    /// <summary>Whether the line has a ▸ list.</summary>
    public bool IsCollapsed => Details.Count > 0;

    /// <summary>Whether the ▸ list is open.</summary>
    [CommunityToolkit.Mvvm.ComponentModel.ObservableProperty] private bool _isListOpen;

    /// <summary>Opens or closes the ▸ list.</summary>
    public IRelayCommand ToggleListCommand { get; }

    /// <summary>Creates a change line.</summary>
    /// <param name="text">The words of the change (<see cref="AccessText.ChangeLine"/>).</param>
    /// <param name="semesterPrefix">The semester's name and ": " when several semesters are loaded; empty otherwise.</param>
    public AccessChangeLineViewModel(ChangeText text, string semesterPrefix = "")
    {
        Text = semesterPrefix + text.Line;
        Details = text.Details;
        ToggleListCommand = new RelayCommand(() => IsListOpen = !IsListOpen);
    }
}

/// <summary>
/// One piece of a watch's shares line: plain text, or the "Add to view" link that adds the other watches' tags to the
/// grid's tag filter ("Shares sections with CPEN-Y3 and ELEC-Y2" · "Add to view"; Greg, 2026-12-02: opening the other
/// watch instead closed the one being worked on).
/// </summary>
/// <param name="Text">The text.</param>
/// <param name="Open">For the link: what clicking it does; null for plain text.</param>
public sealed record AccessSharePiece(string Text, IRelayCommand? Open)
{
    /// <summary>Whether the piece is a link.</summary>
    public bool IsLink => Open is not null;
}

/// <summary>
/// One row of the Access tab's list: a watch, its mark (▲ attention, ● fragile, ○ ok), its health line, its change
/// lines, its shares line, and, when expanded, its detail in place. Kept across refreshes (the tab updates it with
/// <see cref="Update"/>), so an expanded detail and the scroll position survive every edit.
/// </summary>
public sealed partial class AccessWatchRowViewModel : CommunityToolkit.Mvvm.ComponentModel.ObservableObject
{
    /// <summary>The watched tag's id (what opening the row opens).</summary>
    public string TagId { get; }

    /// <summary>The watch's name (its tag's name).</summary>
    [CommunityToolkit.Mvvm.ComponentModel.ObservableProperty] private string _name = string.Empty;

    /// <summary>The semester the row speaks of (the watch's worst one), which opening the watch and the detail look at first.</summary>
    [CommunityToolkit.Mvvm.ComponentModel.ObservableProperty] private string _semesterId = string.Empty;

    /// <summary>The one-line health, e.g. "3 slates · 1 section stranded · 2 conflicts" (see <see cref="AccessText.HealthLine"/>); inline markup, for the note's colour (<see cref="Helpers.InlineFormatter"/>).</summary>
    [CommunityToolkit.Mvvm.ComponentModel.ObservableProperty] private string _healthLine = string.Empty;

    /// <summary>
    /// The health line's hover: what is missing from an Incomplete watch (<see cref="AccessText.RowTip"/>), else what the
    /// students figures mean (<see cref="AccessText.HostedPhrase"/>); none without either.
    /// </summary>
    [CommunityToolkit.Mvvm.ComponentModel.ObservableProperty] private string? _healthTip;

    /// <summary>The worst health of the watch's semesters.</summary>
    [CommunityToolkit.Mvvm.ComponentModel.ObservableProperty]
    [CommunityToolkit.Mvvm.ComponentModel.NotifyPropertyChangedFor(nameof(IsAttention))]
    [CommunityToolkit.Mvvm.ComponentModel.NotifyPropertyChangedFor(nameof(IsFragile))]
    [CommunityToolkit.Mvvm.ComponentModel.NotifyPropertyChangedFor(nameof(IsOk))]
    [CommunityToolkit.Mvvm.ComponentModel.NotifyPropertyChangedFor(nameof(Mark))]
    private AccessHealth _health;

    /// <summary>The watch's change since the starting point, one line per semester that changed; empty when none did.</summary>
    [CommunityToolkit.Mvvm.ComponentModel.ObservableProperty]
    [CommunityToolkit.Mvvm.ComponentModel.NotifyPropertyChangedFor(nameof(HasChanges))]
    private IReadOnlyList<AccessChangeLineViewModel> _changes = [];

    /// <summary>The shares line in pieces; empty when the watch shares no sections with another watch that is on.</summary>
    [CommunityToolkit.Mvvm.ComponentModel.ObservableProperty]
    [CommunityToolkit.Mvvm.ComponentModel.NotifyPropertyChangedFor(nameof(HasShares))]
    private IReadOnlyList<AccessSharePiece> _shares = [];

    /// <summary>Whether the row is expanded: its watch is the open one, shown on the grid, and its detail shows under it.</summary>
    [CommunityToolkit.Mvvm.ComponentModel.ObservableProperty]
    private bool _isExpanded;

    /// <summary>Whether the watch has any conflict between its components (harmless or not).</summary>
    [CommunityToolkit.Mvvm.ComponentModel.ObservableProperty]
    [CommunityToolkit.Mvvm.ComponentModel.NotifyPropertyChangedFor(nameof(ShowsMarkAll))]
    private bool _hasConflicts;

    /// <summary>
    /// The conflict switch shows whenever the watch has conflicts to mark, open or closed (Greg, 2026-12-02: a closed
    /// watch's marked conflicts still draw red lines, so its switch must show where they come from).
    /// </summary>
    public bool ShowsMarkAll => HasConflicts;

    /// <summary>
    /// Whether the watch's conflict switch is on: the grid marks all its conflicts, not only those that cost students
    /// something. A per-computer view setting, so it works read-only too.
    /// </summary>
    [CommunityToolkit.Mvvm.ComponentModel.ObservableProperty]
    [CommunityToolkit.Mvvm.ComponentModel.NotifyPropertyChangedFor(nameof(MarkAllTip))]
    private bool _isMarkingAll;

    /// <summary>The expanded detail; null while collapsed.</summary>
    [CommunityToolkit.Mvvm.ComponentModel.ObservableProperty] private AccessWatchDetailViewModel? _detail;

    /// <summary>The ○ mark's hover: the full slates, and that seats aren't checked (<see cref="AccessText.OkMarkTip"/>).</summary>
    [CommunityToolkit.Mvvm.ComponentModel.ObservableProperty] private string? _markTip;

    /// <summary>True when the watch needs a look: no full slate, a missing component, or too big to check.</summary>
    public bool IsAttention => Health is AccessHealth.Attention or AccessHealth.TooLarge;

    /// <summary>True when a full slate exists but depends on one section, or every slate mixes campuses.</summary>
    public bool IsFragile => Health == AccessHealth.Fragile;

    /// <summary>True when nothing needs a look.</summary>
    public bool IsOk => Health == AccessHealth.Ok;

    /// <summary>The row's mark: "▲" for attention, "●" for fragile, "○" for ok.</summary>
    public string Mark => IsAttention ? "▲" : IsFragile ? "●" : "○";

    /// <summary>Whether the watch changed since the starting point.</summary>
    public bool HasChanges => Changes.Count > 0;

    /// <summary>Whether the shares line shows.</summary>
    public bool HasShares => Shares.Count > 0;

    /// <summary>The shares line's hover.</summary>
    public string SharesTip => AccessText.SharesTip;

    /// <summary>The change box's hover: how the change since the last save works.</summary>
    public string ChangesTip => AccessText.ChangesTip;

    /// <summary>The conflict switch's hover: what it does now.</summary>
    public string MarkAllTip => IsMarkingAll ? AccessText.MarkAllOnTip : AccessText.MarkAllOffTip;

    /// <summary>Creates a row.</summary>
    /// <param name="name">The watch's name.</param>
    /// <param name="healthLine">The health line.</param>
    /// <param name="health">The watch's health.</param>
    /// <param name="tagId">The watched tag's id.</param>
    /// <param name="semesterId">The semester the row speaks of.</param>
    /// <param name="changes">The change lines; null for none.</param>
    public AccessWatchRowViewModel(string name, string healthLine, AccessHealth health, string tagId = "", string semesterId = "",
        IReadOnlyList<AccessChangeLineViewModel>? changes = null)
    {
        TagId = tagId;
        Update(name, healthLine, health, semesterId, changes ?? [], []);
    }

    /// <summary>Updates what the row shows after the access state changed (the expanded state and detail stay).</summary>
    /// <param name="name">The watch's name.</param>
    /// <param name="healthLine">The health line.</param>
    /// <param name="health">The watch's health.</param>
    /// <param name="semesterId">The semester the row speaks of.</param>
    /// <param name="changes">The change lines.</param>
    /// <param name="shares">The shares line in pieces.</param>
    public void Update(string name, string healthLine, AccessHealth health, string semesterId,
        IReadOnlyList<AccessChangeLineViewModel> changes, IReadOnlyList<AccessSharePiece> shares)
    {
        Name = name;
        HealthLine = healthLine;
        Health = health;
        SemesterId = semesterId;
        Changes = changes;
        Shares = shares;
    }
}
