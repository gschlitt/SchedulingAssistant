using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TermPoint.Data.Repositories;
using TermPoint.Services;
using TermPoint.Models;
using TermPoint.Services.Access;
using TermPoint.Services.Access.Guidance;
using TermPoint.ViewModels.Management;

namespace TermPoint.ViewModels.Access;

/// <summary>
/// One flag line of a watch's detail: a mark and a sentence ("▲ BMEG 230 L1 is stranded: ...", "◆ ... carries a heavy load").
/// A stranded section's flag also carries its "Why" list (<see cref="WhyLines"/>), shown while that section is the one
/// selected (<see cref="IsWhyShown"/>).
/// </summary>
public sealed partial class AccessFlagViewModel : ObservableObject
{
    /// <summary>"▲" for a problem, "◆" for a caution.</summary>
    public string Mark { get; }

    /// <summary>The sentence.</summary>
    public string Text { get; }

    /// <summary>True for a yellow caution (◆); false for a problem (▲).</summary>
    public bool IsCaution { get; }

    /// <summary>The stranded section the flag is about; null for every other flag.</summary>
    public string? SectionId { get; }

    /// <summary>The numbered "Why" lines of a stranded section whose narrative has two or more steps; empty otherwise.</summary>
    public IReadOnlyList<string> WhyLines { get; }

    /// <summary>"I want to fix this" and the sections that could move, for a line that is one of the watch's problems; null for any other.</summary>
    public AccessProblemViewModel? Problem { get; init; }

    /// <summary>The hover of the words "Registration risk" in the line: how its figure was found; null for any other line.</summary>
    public string? Tip => Problem?.Problem.Registration is { } risk ? AccessText.RiskTip(risk) : null;

    /// <summary>
    /// The route that is on, when it fixes this line's problem: it shows in place under the line (Greg, 2026-12-27). Null
    /// for every other line. Set while the lines are built, before they show.
    /// </summary>
    public GridView.GuidanceRouteViewModel? Route { get; internal set; }

    /// <summary>False for the line that only holds <see cref="Route"/>, once the problem it fixes is gone from the list.</summary>
    public bool HasText => Text.Length > 0;

    /// <summary>
    /// Whether "I want to fix this" and the sections that could move show. Not while the route shows the same sections
    /// itself, which it does until its first step.
    /// </summary>
    public bool ShowsProblem => Problem is { HasOptions: true } && Route is not { HasSteps: false };

    /// <summary>
    /// True while the "Why" list is shown: exactly one section is selected, it is <see cref="SectionId"/>, and there are
    /// <see cref="WhyLines"/> to show. Set by <see cref="AccessWatchDetailViewModel"/> as the selection changes.
    /// </summary>
    [ObservableProperty] private bool _isWhyShown;

    /// <summary>Creates a flag.</summary>
    /// <param name="text">The sentence.</param>
    /// <param name="isCaution">True for a caution.</param>
    /// <param name="sectionId">The stranded section the flag is about; null for other flags.</param>
    /// <param name="whyLines">The "Why" lines; null or empty for none.</param>
    public AccessFlagViewModel(string text, bool isCaution, string? sectionId = null, IReadOnlyList<string>? whyLines = null)
    {
        Text = text;
        IsCaution = isCaution;
        Mark = isCaution ? "◆" : "▲";
        SectionId = sectionId;
        WhyLines = whyLines ?? [];
    }

    /// <summary>Sets <see cref="IsWhyShown"/> for the current selection.</summary>
    /// <param name="selected">The ids of the selected sections.</param>
    public void ShowWhyFor(IReadOnlySet<string> selected) =>
        IsWhyShown = SectionId is not null && WhyLines.Count > 0 && selected.Count == 1 && selected.Contains(SectionId);
}

/// <summary>A pinned section as a chip in the pin banner: its name and a command that unpins it.</summary>
public sealed class AccessPinChipViewModel
{
    /// <summary>The pinned section's id (clicking the name selects it).</summary>
    public string SectionId { get; }

    /// <summary>The section's name in a sentence ("CHEM 213 A").</summary>
    public string Label { get; }

    /// <summary>Unpins this section.</summary>
    public IRelayCommand UnpinCommand { get; }

    /// <summary>The chip's hover.</summary>
    public string UnpinTip => AccessText.UnpinText;

    /// <summary>Creates a chip.</summary>
    /// <param name="sectionId">The section id.</param>
    /// <param name="label">The section's name.</param>
    /// <param name="unpin">What the ✕ does.</param>
    public AccessPinChipViewModel(string sectionId, string label, Action unpin)
    {
        SectionId = sectionId;
        Label = label;
        UnpinCommand = new RelayCommand(unpin);
    }
}

/// <summary>One loaded semester the open watch can be looked at in (the detail's semester switch, Q43).</summary>
public sealed class AccessSemesterChoiceViewModel
{
    /// <summary>The semester's id.</summary>
    public string Id { get; }

    /// <summary>The semester's name.</summary>
    public string Name { get; }

    /// <summary>True for the semester being looked at.</summary>
    public bool IsSelected { get; }

    /// <summary>Shows the watch in this semester.</summary>
    public IRelayCommand ChooseCommand { get; }

    /// <summary>Creates a choice.</summary>
    /// <param name="id">The semester id.</param>
    /// <param name="name">The semester's name.</param>
    /// <param name="isSelected">Whether it is the one shown.</param>
    /// <param name="choose">What choosing does.</param>
    public AccessSemesterChoiceViewModel(string id, string name, bool isSelected, Action choose)
    {
        Id = id;
        Name = name;
        IsSelected = isSelected;
        ChooseCommand = new RelayCommand(choose);
    }
}

/// <summary>One phrase of a course row as the view draws it: a <see cref="CandidatePhrase"/> plus whether it is expanded.</summary>
/// <param name="Key">Identifies the phrase for expanding it.</param>
/// <param name="Label">The component's name and a colon ("Lab: "); empty for a course with fewer than two components.</param>
/// <param name="Text">The phrase ("all 4 sections", "only A", "4 of 8").</param>
/// <param name="IsExpandable">True for the "N of M" form, drawn as a button with a chevron.</param>
/// <param name="IsExpanded">True while its line is shown under the row (the chevron points down).</param>
/// <param name="IsNone">True when no section of the component is in the watch (drawn quietly).</param>
public sealed record AccessCandidatePhraseViewModel(string Key, string Label, string Text, bool IsExpandable, bool IsExpanded, bool IsNone);

/// <summary>
/// One course of a watch's detail: a tick box (never saved), the course's code and what a student taking it can pick
/// (<see cref="Phrases"/>, round 6c). Updated in place when the watch is redrawn, so a tick click never replaces the
/// row under the pointer.
/// </summary>
public sealed partial class AccessCourseRowViewModel : ObservableObject
{
    private readonly AccessPicture _picture;
    private readonly Action<string> _toggleExpanded;
    private bool _isTicked;

    /// <summary>The course's id.</summary>
    public string CourseId { get; }

    /// <summary>The course's calendar code ("BMEG 230").</summary>
    public string Code { get; }

    /// <summary>
    /// Whether the course is ticked, so part of the slates. Setting it ticks or unticks the course in the
    /// <see cref="AccessPicture"/>; the last ticked course cannot be unticked (<see cref="IsTickEnabled"/>).
    /// </summary>
    public bool IsTicked
    {
        get => _isTicked;
        set
        {
            if (_isTicked == value) return;
            // the picture raises Changed, and the detail redraws this row with the truth (a refused tick stays ticked)
            _picture.SetCourseTicked(CourseId, value);
            OnPropertyChanged();
        }
    }

    /// <summary>False for the only ticked course: it cannot be unticked.</summary>
    [ObservableProperty] private bool _isTickEnabled = true;

    /// <summary>The tick box's tooltip: "At least one course stays ticked." for the last one; empty otherwise.</summary>
    [ObservableProperty] private string _tickTip = string.Empty;

    /// <summary>What a student can pick from each component, in order.</summary>
    [ObservableProperty] private IReadOnlyList<AccessCandidatePhraseViewModel> _phrases = [];

    /// <summary>The expanded lines (one per expanded "N of M" phrase), shown under the row.</summary>
    [ObservableProperty] private IReadOnlyList<string> _expandedLines = [];

    /// <summary>Expands or collapses a phrase, by its <see cref="CandidatePhrase.Key"/>.</summary>
    public IRelayCommand<string> TogglePhraseCommand { get; }

    /// <summary>Creates a row.</summary>
    /// <param name="picture">Where ticks are made.</param>
    /// <param name="courseId">The course's id.</param>
    /// <param name="code">The course's calendar code.</param>
    /// <param name="toggleExpanded">Expands or collapses a phrase by key.</param>
    public AccessCourseRowViewModel(AccessPicture picture, string courseId, string code, Action<string> toggleExpanded)
    {
        _picture = picture;
        _toggleExpanded = toggleExpanded;
        CourseId = courseId;
        Code = code;
        TogglePhraseCommand = new RelayCommand<string>(key => { if (key is not null) _toggleExpanded(key); });
    }

    /// <summary>Sets the row's state from the picture without ticking anything.</summary>
    /// <param name="ticked">Whether the course is ticked.</param>
    /// <param name="isLastTicked">Whether it is the only ticked course.</param>
    /// <param name="phrases">The component phrases.</param>
    /// <param name="expandedLines">The lines of the expanded phrases.</param>
    public void Update(bool ticked, bool isLastTicked, IReadOnlyList<AccessCandidatePhraseViewModel> phrases, IReadOnlyList<string> expandedLines)
    {
        _isTicked = ticked;
        OnPropertyChanged(nameof(IsTicked));
        IsTickEnabled = !(ticked && isLastTicked);
        TickTip = ticked && isLastTicked ? AccessText.LastTickTip : string.Empty;
        Phrases = phrases;
        ExpandedLines = expandedLines;
    }
}

/// <summary>
/// The detail of one access watch (or of one course checked alone) in the Access tab: a port of the r9 wireframe's
/// <c>detailView</c>. Reads the open thing from <see cref="AccessPicture"/> and says what the engine found, in the
/// approved words of <see cref="AccessText"/>; it holds no analysis of its own and no .axaml knowledge. Singleton.
///
/// <para><b>What it shows.</b> The header (name, the Watching button that stops watching the tag, or in check mode
/// "‹ Check all courses" and a source line); a semester switch when several semesters are loaded; the health line;
/// the pin banner; the flags (stranded sections, cautions, missing components, sections with no section type, rule 8a
/// mismatches); the quiet "not tagged" line; one row per course with a tick box and what a student takes; the
/// Multi-campus box; the hint about pinning and stepping; and a fold of quieter facts. Ticks, pins and stepping
/// work read-only (they save nothing); the Watching button and the Multi-campus box need the write lock.</para>
///
/// <para>Redrawn whenever the picture or the access state changes (the picture subscribed to the state first, so its
/// cache is fresh), and when the write lock changes.</para>
/// </summary>
public sealed partial class AccessWatchDetailViewModel : ViewModelBase, IDisposable
{
    private readonly AccessPicture _picture;
    private readonly AccessState _state;
    private readonly AccessWatchToggler _toggler;
    private readonly SemesterContext _semesters;
    private readonly ICampusRepository _campusRepo;
    private readonly SectionStore _sectionStore;
    private readonly HashSet<string> _expanded = [];
    private string? _openKey;
    private bool _multiCampus;
    private readonly Action<IReadOnlySet<string>> _onSelectionChanged;
    private readonly WatchProblemList? _problems;

    /// <summary>Raised when the user asks to go back (to the list, or to Check all courses in check mode).</summary>
    public event Action? BackRequested;

    /// <summary>True while a watch or a course is open.</summary>
    [ObservableProperty] private bool _isOpen;

    /// <summary>True for a course checked on its own (not a watch; nothing is saved).</summary>
    [ObservableProperty] private bool _isCheckMode;

    /// <summary>The watch's name, or the checked course's code.</summary>
    [ObservableProperty] private string _name = string.Empty;

    /// <summary>The back button's text: "All watches", or "Check all courses" in check mode (no chevron; the view draws it).</summary>
    [ObservableProperty] private string _backText = AccessText.BackToWatchesText;

    /// <summary>
    /// What a course checked on its own covers ("A checked on its own: ..."); empty for a watch, whose name in the
    /// header says it (Greg, 2026-11-26: the watch's name once, not again in a "Watching the tag" line).
    /// </summary>
    [ObservableProperty] private string _sourceText = string.Empty;

    /// <summary>The bold title above the courses ("Sections Watched"; Greg, 2026-11-26).</summary>
    public string SectionsWatchedText => AccessText.SectionsWatchedText;

    /// <summary>True for a watch, not a course checked alone: the title shows. (Stopping a watch is the eye on the list.)</summary>
    [ObservableProperty] private bool _showWatching;

    /// <summary>True while this computer can save: the Watching button and the Multi-campus box work.</summary>
    [ObservableProperty] private bool _canChange;

    /// <summary>The Multi-campus box's tooltip.</summary>
    public string MultiCampusTip => CanChange ? AccessText.MultiCampusTip : AccessText.ReadOnlyTip;

    /// <summary>The semesters the open thing can be looked at in; shown only when there is more than one.</summary>
    public ObservableCollection<AccessSemesterChoiceViewModel> SemesterChoices { get; } = [];

    /// <summary>True when more than one loaded semester has the open thing (the switch shows).</summary>
    [ObservableProperty] private bool _hasSemesterChoice;

    /// <summary>The health line's phrases, in order, each carrying the " · " that follows it.</summary>
    [ObservableProperty] private IReadOnlyList<HealthPhraseItem> _healthPhrases = [];

    /// <summary>The health line as one text.</summary>
    [ObservableProperty] private string _healthLine = string.Empty;

    /// <summary>True when some section is pinned: the pin banner shows.</summary>
    [ObservableProperty] private bool _hasPins;

    /// <summary>The pinned sections as chips.</summary>
    public ObservableCollection<AccessPinChipViewModel> PinChips { get; } = [];

    /// <summary>The start of the pin banner (the chips follow).</summary>
    public string PinBannerLead => AccessText.PinBannerLead;

    /// <summary>The end of the pin banner.</summary>
    public string PinBannerTail => AccessText.PinBannerTail;

    /// <summary>The pin banner's Unpin all button text.</summary>
    public string UnpinAllText => AccessText.UnpinAllText;

    /// <summary>Unpins every section (the pin banner's Unpin all).</summary>
    public IRelayCommand UnpinAllCommand { get; }

    /// <summary>The flags: stranded sections, cautions, missing components, sections with no type, mismatches.</summary>
    public ObservableCollection<AccessFlagViewModel> Flags { get; } = [];

    /// <summary>How many flags show before the rest are folded away (Greg, 2026-12-27: a watch may have a great many).</summary>
    public const int MaxFlagsShown = 5;

    /// <summary>The flags that show: all of <see cref="Flags"/>, or the first <see cref="MaxFlagsShown"/>.</summary>
    [ObservableProperty] private IReadOnlyList<AccessFlagViewModel> _visibleFlags = [];

    /// <summary>What the estimates among <see cref="VisibleFlags"/> assume (<see cref="AccessText.SizesAssumedText"/>); null when none shows.</summary>
    [ObservableProperty] private string? _sizesAssumedNote;

    /// <summary>Whether there are more flags than <see cref="MaxFlagsShown"/>.</summary>
    [ObservableProperty] private bool _hasMoreFlags;

    /// <summary>Whether the user opened the rest of a long list; forgotten when another watch opens.</summary>
    [ObservableProperty] private bool _isShowingAllFlags;

    /// <summary>The link under the flags: "17 more problems", or "Show fewer problems" once open.</summary>
    [ObservableProperty] private string _moreFlagsText = string.Empty;

    /// <summary>Shows or folds away the flags after the first <see cref="MaxFlagsShown"/>.</summary>
    [RelayCommand]
    private void ToggleMoreFlags()
    {
        IsShowingAllFlags = !IsShowingAllFlags;
        ShowFlags();
    }

    /// <summary>Where in <see cref="Flags"/> the route last showed, so it stays there once its problem is fixed and gone.</summary>
    private int _routeAt;

    /// <summary>
    /// "It would take three or more moves…" when no section that could move is offered, so that isn't taken for a fault;
    /// null when it doesn't apply (<see cref="Analysis.NeedsThreeOrMoreMoves"/>).
    /// </summary>
    [ObservableProperty] private string? _noSmallFixText;

    /// <summary>
    /// The "Why" list of the selected section when it is one a suggested move offers to move (its tile's
    /// hover says to click it for this); empty otherwise.
    /// </summary>
    [ObservableProperty] private IReadOnlyList<string> _moveWhyLines = [];

    /// <summary>Whether <see cref="MoveWhyLines"/> has lines to show.</summary>
    [ObservableProperty] private bool _isMoveWhyShown;

    /// <summary>The move "Why" lists of the open watch, by the id of the section to move (filled with the flags).</summary>
    private Dictionary<string, IReadOnlyList<string>> _moveWhy = [];

    /// <summary>True when a watched course has sections without the tag (decision 8g): the quiet line shows.</summary>
    [ObservableProperty] private bool _showUntagged;

    /// <summary>The very quiet line about untagged sections.</summary>
    public string UntaggedText => AccessText.UntaggedLine;

    /// <summary>One row per course the open thing offers.</summary>
    public ObservableCollection<AccessCourseRowViewModel> Courses { get; } = [];

    /// <summary>True when a subset is ticked: the Tick all link shows.</summary>
    [ObservableProperty] private bool _showTickAll;

    /// <summary>The Tick all link's text.</summary>
    public string TickAllText => AccessText.TickAllText;

    /// <summary>Ticks every course again.</summary>
    public IRelayCommand TickAllCommand { get; }

    /// <summary>True when there is more than one slate, so the "Step through slates" box shows.</summary>
    [ObservableProperty] private bool _hasSlatesToStep;

    /// <summary>The "Step through slates" box's label.</summary>
    public string StepThroughSlatesLabel => AccessText.StepThroughSlatesText;

    /// <summary>The "Step through slates" box: starts or stops stepping (<see cref="AccessPicture.SetStepping"/>).</summary>
    public bool StepThroughSlates
    {
        get => _picture.IsStepping;
        set => _picture.SetStepping(value);
    }

    /// <summary>True when the Multi-campus box shows: the watch's in-person sections span campuses, or the box is ticked.</summary>
    [ObservableProperty] private bool _showMultiCampus;

    /// <summary>The Multi-campus box's label.</summary>
    public string MultiCampusLabel => AccessText.MultiCampusLabel;

    /// <summary>
    /// The watch's Multi-campus box. Setting it saves the tag through <see cref="AccessWatchToggler.SetMultiCampus"/>
    /// (refused without the write lock, which leaves the box as it was).
    /// </summary>
    public bool MultiCampus
    {
        get => _multiCampus;
        set
        {
            if (_multiCampus == value) return;
            SaveSetting(tagId => _toggler.SetMultiCampus(tagId, value), AccessText.MultiCampusNotSavedText, nameof(MultiCampus));
        }
    }

    /// <summary>
    /// True when the watch's own settings show ("Students choose their own sections" and Students): a watch is open,
    /// not a course checked alone.
    /// </summary>
    [ObservableProperty] private bool _showWatchSettings;

    /// <summary>The "Students choose their own sections" box's label.</summary>
    public string StudentsChooseLabel => AccessText.StudentsChooseLabel;

    /// <summary>The "Students choose their own sections" box's tooltip, or the read-only tip.</summary>
    public string StudentsChooseTip => CanChange ? AccessText.StudentsChooseTip : AccessText.ReadOnlyTip;

    /// <summary>The label of the watch's number of students.</summary>
    public string StudentsLabel => AccessText.StudentsLabel;

    /// <summary>The tooltip of the watch's number of students, or the read-only tip.</summary>
    public string StudentsTip => CanChange ? AccessText.StudentsTip : AccessText.ReadOnlyTip;

    /// <summary>
    /// The watch's "Students choose their own sections" box (charter, How students get their sections). Setting it
    /// saves the tag through <see cref="AccessWatchToggler.SetStudentsChoose"/> (refused without the write lock, which
    /// leaves the box as it was).
    /// </summary>
    public bool StudentsChoose
    {
        get => _studentsChoose;
        set
        {
            if (_studentsChoose == value) return;
            SaveSetting(tagId => _toggler.SetStudentsChoose(tagId, value), AccessText.StudentsChooseNotSavedText, nameof(StudentsChoose));
        }
    }

    /// <summary>The box's last saved value, as read from the watch.</summary>
    private bool _studentsChoose;

    /// <summary>
    /// The text of the watch's number of students, as typed; saved by <see cref="CommitStudentsCommand"/> when focus
    /// leaves the box or Enter is pressed. Blank means no size.
    /// </summary>
    [ObservableProperty] private string _studentsText = string.Empty;

    /// <summary>True when <see cref="StudentsText"/> is neither blank nor a whole number of at least 1 (the box shows red and nothing is saved).</summary>
    [ObservableProperty] private bool _studentsIsInvalid;

    /// <summary>Saves <see cref="StudentsText"/> when it is valid and changed (<see cref="AccessWatchToggler.SetStudents"/>).</summary>
    public IRelayCommand CommitStudentsCommand { get; }

    /// <summary>The typed number of students: null for blank, the number when it is a whole number of at least 1.</summary>
    /// <param name="text">The text typed.</param>
    /// <returns>(true, the size) when valid; (false, null) otherwise.</returns>
    internal static (bool Valid, int? Students) ParseStudents(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return (true, null);
        return int.TryParse(text.Trim(), System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var n) && n >= 1
            ? (true, n) : (false, null);
    }

    /// <summary>Marks the box red while what is typed can't be saved.</summary>
    /// <param name="value">The text now typed.</param>
    partial void OnStudentsTextChanged(string value) => StudentsIsInvalid = !ParseStudents(value).Valid;

    /// <summary>The watch and saved size <see cref="StudentsText"/> last showed.</summary>
    private (string? TagId, int? Students)? _studentsSeen;

    /// <summary>Shows the watch's saved number of students in the box.</summary>
    private void ShowSavedStudents()
    {
        int? saved = _picture.Watch?.Watch.Students;
        _studentsSeen = (_picture.TagId, saved);
        StudentsText = saved?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? string.Empty;
    }

    /// <summary>
    /// Saves the typed number of students when it is valid and differs from the watch's; afterwards the box shows what
    /// is saved when the save was refused or failed.
    /// </summary>
    private void CommitStudents()
    {
        var (valid, students) = ParseStudents(StudentsText);
        if (!valid || students == _picture.Watch?.Watch.Students) return;
        SaveSetting(tagId => _toggler.SetStudents(tagId, students), AccessText.StudentsNotSavedText, nameof(StudentsText));
        // refused or failed: back to the saved value (a save that worked shows itself once the watch is read again)
        if (LastErrorMessage is not null) ShowSavedStudents();
    }

    /// <summary>
    /// Saves one of the watch's settings and redraws: the read-only tip when the write lock is not ours, the given
    /// message when the save failed. The redraw puts the control back to the saved value when the save was refused or
    /// failed.
    /// </summary>
    /// <param name="save">Saves the setting for the watch's tag id.</param>
    /// <param name="notSaved">The message when the save failed.</param>
    /// <param name="what">The setting's name, for the log.</param>
    private void SaveSetting(Action<string> save, string notSaved, string what)
    {
        var tagId = _picture.TagId;
        if (tagId is null) return;
        try
        {
            LastErrorMessage = null;
            save(tagId);
        }
        catch (InvalidOperationException)
        {
            LastErrorMessage = AccessText.ReadOnlyTip;
        }
        catch (Exception ex)
        {
            App.Logger.LogError(ex, $"AccessWatchDetailViewModel.{what}");
            LastErrorMessage = notSaved;
        }
        Refresh();
    }

    /// <summary>
    /// True when there is more than one slate: the stepper, the slate's sections and the pinning hint show (Greg,
    /// 2026-11-26: they move here from the grid's banner, and only appear when there is something to step through).
    /// </summary>
    [ObservableProperty] private bool _isStepping;

    /// <summary>"Slate 3 of 12", or "Slate 3 of more than 10,000".</summary>
    [ObservableProperty] private string _positionText = string.Empty;

    /// <summary>True when there is a previous slate.</summary>
    [ObservableProperty] private bool _canGoPrevious;

    /// <summary>True when there is a next slate.</summary>
    [ObservableProperty] private bool _canGoNext;

    /// <summary>Goes to the previous slate.</summary>
    public IRelayCommand PreviousCommand { get; }

    /// <summary>Goes to the next slate.</summary>
    public IRelayCommand NextCommand { get; }

    /// <summary>The stepper's ‹ hover.</summary>
    public string PreviousSlateTip => AccessText.PreviousSlateTip;

    /// <summary>The stepper's › hover.</summary>
    public string NextSlateTip => AccessText.NextSlateTip;

    /// <summary>
    /// The slate being shown as plain lines, one per course ("CHEM 213  A + B"), for the view to show in selectable
    /// text so it can be copied and pasted elsewhere.
    /// </summary>
    [ObservableProperty] private string _slateText = string.Empty;

    /// <summary>True when the slate being shown puts in-person sections on more than one campus.</summary>
    [ObservableProperty] private bool _mixesCampuses;

    /// <summary>The "mixes campuses" tag's text.</summary>
    public string MixesCampusesText => AccessText.MixesCampusesText;

    /// <summary>The tag's tooltip, naming the campuses.</summary>
    [ObservableProperty] private string _mixesCampusesTip = string.Empty;

    /// <summary>
    /// The quiet line when the filters or the subject focus hide some of the open watch's sections, e.g. "2 of
    /// Cohort 1's sections are hidden by the filters."; empty when none is hidden.
    /// </summary>
    [ObservableProperty] private string _hiddenSectionsText = string.Empty;

    /// <summary>True while <see cref="HiddenSectionsText"/> has something to say.</summary>
    public bool HasHiddenSections => HiddenSectionsText.Length > 0;

    partial void OnHiddenSectionsTextChanged(string value) => OnPropertyChanged(nameof(HasHiddenSections));

    /// <summary>Rebuilds the hidden-sections line from what the grid reported (the grid draws after the picture changes).</summary>
    private void RefreshHiddenSections() =>
        HiddenSectionsText = !_picture.IsOpen || _picture.HiddenSectionCount == 0 ? string.Empty
            : AccessText.HiddenWatchSectionsText(_picture.HiddenSectionCount, _picture.Name, _picture.HiddenByFocus);

    /// <summary>
    /// The status line's "2 permitted overlaps" phrase (Greg, 2026-12-02: it belongs in the status line, bold, with its
    /// own hover): every pair of sections the open watch covers that is permitted (<see cref="OverlapPermits.Allows"/>)
    /// and still overlaps in time (<see cref="SectionOverlap.Overlaps"/>), each pair named once, ordered by the first
    /// section's heading. Only sections with permits are compared, so a watch without any costs one pass over its
    /// sections. Added here rather than in <see cref="AccessText.HealthPhrases"/> so the closed watch's row stays as it
    /// was. Approved wording (Greg, 2026-12-02).
    /// </summary>
    /// <param name="inputs">The semester view (course codes).</param>
    /// <returns>The phrase with its hover (one sentence per pair), or null when there are no permitted pairs.</returns>
    private HealthPhrase? PermittedOverlapsPhrase(AccessInputs inputs)
    {
        string? Code(string? courseId) => courseId is null ? null : inputs.CourseCode(courseId);
        string Heading(Section x) => SectionListItemViewModel.BuildHeading(Code(x.CourseId), x.SectionCode);
        var withPermits = _picture.CoveredSections.Where(x => x.PermittedOverlaps.Count > 0)
            .OrderBy(Heading, StringComparer.OrdinalIgnoreCase).ToList();
        var pairs = new List<(Section A, Section B)>();
        for (int i = 0; i < withPermits.Count; i++)
            for (int j = i + 1; j < withPermits.Count; j++)
                if (OverlapPermits.Allows(withPermits[i], withPermits[j]) && SectionOverlap.Overlaps(withPermits[i], withPermits[j]))
                    pairs.Add((withPermits[i], withPermits[j]));
        return pairs.Count == 0 ? null
            : new HealthPhrase(AccessText.PermittedOverlapsPanelLine(pairs.Count), AccessText.PermittedOverlapsPanelTip(pairs, Code));
    }

    /// <summary>Fills the stepper from the picture: the position, the slate's lines and whether it mixes campuses.</summary>
    /// <param name="inputs">The semester view.</param>
    /// <param name="a">The analysis.</param>
    private void RebuildStepper(AccessInputs inputs, Analysis a)
    {
        HasSlatesToStep = _picture.HasSlatesToStep;
        OnPropertyChanged(nameof(StepThroughSlates));
        IsStepping = _picture.IsStepping;
        if (!IsStepping || _picture.CurrentSlate is not { } slate)
        {
            IsStepping = false;
            PositionText = SlateText = string.Empty;
            CanGoPrevious = CanGoNext = MixesCampuses = false;
            return;
        }
        int index = _picture.SlateIndex;
        PositionText = AccessText.SlatePosition(index, _picture.Slates.Count, a.SlateCountCapped);
        CanGoPrevious = index > 0;
        CanGoNext = index < _picture.Slates.Count - 1;
        SlateText = string.Join(Environment.NewLine, a.ChosenCourseIds
            .Select(c => (Course: c, Mine: slate.Where(s => s.CourseId == c).ToList()))
            .Where(x => x.Mine.Count > 0)
            .Select(x => $"{inputs.CourseCode(x.Course)}  {string.Join(" + ", x.Mine.Select(s => s.SectionCode))}"));
        var campusIds = slate.Where(CampusRule.IsInPerson).Select(s => s.CampusId).Distinct().ToList();
        MixesCampuses = campusIds.Count > 1;
        if (MixesCampuses)
        {
            var names = _campusRepo.GetAll().ToDictionary(c => c.Id, c => c.Name);
            MixesCampusesTip = AccessText.MixesCampusesTip(
                campusIds.Select(id => id is not null && names.TryGetValue(id, out var n) ? n : "another campus")
                    .OrderBy(n => n, StringComparer.OrdinalIgnoreCase).ToList());
        }
    }

    /// <summary>True when the hint about pinning shows (with the stepper: there is more than one slate).</summary>
    [ObservableProperty] private bool _showStepHint;

    /// <summary>The hint about pinning.</summary>
    public string StepHint => AccessText.StepHint;

    /// <summary>The quieter facts, shown under the fold.</summary>
    [ObservableProperty] private IReadOnlyList<string> _facts = [];

    /// <summary>True when there are quieter facts (the fold shows).</summary>
    [ObservableProperty] private bool _hasFacts;

    /// <summary>The fold's label without a chevron: "More about this watch (2)" or "Less" when open.</summary>
    [ObservableProperty] private string _foldLabel = string.Empty;

    /// <summary>True while the fold is open (the facts show, the chevron points down).</summary>
    [ObservableProperty] private bool _isFoldOpen;

    /// <summary>Opens or closes the fold of quieter facts.</summary>
    public IRelayCommand ToggleFoldCommand { get; }

    /// <summary>
    /// Selects a section named in the detail (a section link's target, <c>section:id</c>), as clicking it on the grid
    /// would: Schedule View and the section list show it and its meetings selected.
    /// </summary>
    public IRelayCommand<string?> SelectSectionCommand { get; }

    /// <summary>Goes back (to the list, or to Check all courses in check mode).</summary>
    public IRelayCommand BackCommand { get; }

    /// <summary>
    /// Creates the detail and fills it from the picture.
    /// </summary>
    /// <param name="picture">The open watch, ticks and pins.</param>
    /// <param name="state">The access results (the detail redraws when they change).</param>
    /// <param name="toggler">Stops watching a tag and saves the Multi-campus box; says whether this computer can save.</param>
    /// <param name="semesters">The loaded semesters (their names, for the switch).</param>
    /// <param name="campusRepo">Campus names for the sentences.</param>
    /// <param name="sectionStore">Selects a section when its name is clicked in the detail.</param>
    /// <param name="problems">The watch's problems with "I want to fix this"; null for none (some tests).</param>
    public AccessWatchDetailViewModel(
        AccessPicture picture, AccessState state, AccessWatchToggler toggler, SemesterContext semesters, ICampusRepository campusRepo,
        SectionStore sectionStore, WatchProblemList? problems = null)
    {
        _problems = problems;
        _sectionStore = sectionStore;
        SelectSectionCommand = new RelayCommand<string?>(SelectSection);
        _picture = picture;
        _state = state;
        _toggler = toggler;
        _semesters = semesters;
        _campusRepo = campusRepo;
        BackCommand = new RelayCommand(() => BackRequested?.Invoke());
        UnpinAllCommand = new RelayCommand(_picture.ClearPins);
        PreviousCommand = new RelayCommand(() => _picture.Step(-1));
        NextCommand = new RelayCommand(() => _picture.Step(1));
        TickAllCommand = new RelayCommand(_picture.TickAll);
        CommitStudentsCommand = new RelayCommand(CommitStudents);
        ToggleFoldCommand = new RelayCommand(() => { IsFoldOpen = !IsFoldOpen; RefreshFold(); });
        // The registered detail lives as long as the services of one database; a row's own is disposed with the row.
        _picture.Changed += Refresh;
        _onSelectionChanged = _ => ShowWhyOfSelection();
        _sectionStore.SelectionChanged += _onSelectionChanged;
        _picture.HiddenSectionsChanged += RefreshHiddenSections;
        _state.Changed += Refresh;
        _state.SeatsChanged += Refresh;
        _toggler.CanToggleChanged += Refresh;
        if (_problems is not null) _problems.Changed += Refresh;
        Refresh();
    }

    /// <summary>Stops listening (a row's own detail, when the row closes or its watch goes onto the grid).</summary>
    public void Dispose()
    {
        _picture.Changed -= Refresh;
        _sectionStore.SelectionChanged -= _onSelectionChanged;
        _picture.HiddenSectionsChanged -= RefreshHiddenSections;
        _state.Changed -= Refresh;
        _state.SeatsChanged -= Refresh;
        _toggler.CanToggleChanged -= Refresh;
        if (_problems is not null) _problems.Changed -= Refresh;
    }

    /// <summary>Selects the section a clicked section link names; ignores any other target.</summary>
    /// <param name="target">The link's target, <c>section:id</c>.</param>
    private void SelectSection(string? target)
    {
        if (target is null || !target.StartsWith(AccessText.SectionLinkScheme, StringComparison.Ordinal)) return;
        _sectionStore.SetSelection(target[AccessText.SectionLinkScheme.Length..]);
    }

    /// <summary>
    /// Redraws everything from the picture. A failure is logged and leaves the detail as it was: it must never break
    /// the change that raised it.
    /// </summary>
    public void Refresh()
    {
        try
        {
            Rebuild();
        }
        catch (Exception ex)
        {
            App.Logger.LogError(ex, "AccessWatchDetailViewModel.Refresh");
        }
    }

    /// <summary>Reads the picture and sets every property.</summary>
    private void Rebuild()
    {
        var inputs = _picture.Inputs;
        var a = _picture.Analysis;
        IsOpen = _picture.IsOpen && inputs is not null && a is not null;
        CanChange = _toggler.CanToggle;
        OnPropertyChanged(nameof(MultiCampusTip));
        OnPropertyChanged(nameof(StudentsChooseTip));
        OnPropertyChanged(nameof(StudentsTip));
        if (!IsOpen || inputs is null || a is null)
        {
            ClearAll();
            return;
        }

        // Section names in the detail are links that select the section (the mock's sref); hovers stay plain
        using var links = AccessText.LinkSections();

        // A different watch or semester opened: forget what was expanded and the fold
        string key = $"{_picture.TagId}|{_picture.CourseId}|{_picture.SemesterId}";
        if (key != _openKey)
        {
            _openKey = key;
            _expanded.Clear();
            IsFoldOpen = false;
            IsShowingAllFlags = false;
            _routeAt = 0;
            LastErrorMessage = null;
        }

        var campuses = _campusRepo.GetAll().ToDictionary(c => c.Id, c => c.Name);
        string CampusName(string? id) => id is not null && campuses.TryGetValue(id, out var n) ? n : "another campus";
        bool check = _picture.IsCourseOnly;
        string name = _picture.Name;

        IsCheckMode = check;
        Name = name;
        BackText = check ? AccessText.BackToCheckText : AccessText.BackToWatchesText;
        ShowWatching = !check;
        SourceText = check ? AccessText.SourceCheckText(name) : string.Empty;
        RebuildSemesterChoices();

        bool tooLarge = a.Health == AccessHealth.TooLarge;
        var cautions = tooLarge ? [] : Cautions.For(a);
        var phrases = new List<HealthPhrase>();
        if (a.IsSubset) phrases.Add(AccessText.SubsetText(a));
        if (a.PinnedSectionIds.Count > 0)
            phrases.Add($"{AccessText.Plural(a.PinnedSectionIds.Count, "section", "sections")} pinned");
        // A watch leads with its seats in place of the full slates (Greg, 2026-12-21); a course checked alone keeps them.
        HealthPhrase? seats = !check && _picture.Semester is { } shown && _picture.TagId is { } watchId
            ? AccessText.HostedPhrase(_state.HostedOf(shown.SemesterId, watchId), _state.SeatsPending, shown.WatchName,
                shown.Inputs.SeatRules.OveragePercent, _picture.Watch?.Watch.Students)
            : null;
        phrases.AddRange(AccessText.HealthPhrases(inputs, a, CampusName, cautions, watchName: check ? null : name, courseAlone: check, seats: seats));
        if (PermittedOverlapsPhrase(inputs) is { } permits) phrases.Add(permits);
        HealthPhrases = phrases.Select((p, i) => new HealthPhraseItem(p.Text, AccessText.Plain(p.Tip), p.Warn,
            i < phrases.Count - 1 ? " · " : string.Empty)).ToList();
        HealthLine = AccessText.Plain(string.Join(" · ", phrases.Select(p => p.Text)));

        NoSmallFixText = !tooLarge && a.Suggestions.Moves.Count == 0 && a.NeedsThreeOrMoreMoves ? AccessText.ThreeOrMoreMovesText : null;

        RebuildPins(inputs);
        RebuildFlags(inputs, a, cautions, name, check, CampusName, tooLarge);
        PlaceRoute(check);
        ShowFlags();
        ShowUntagged = !check && !tooLarge && a.HasUntaggedSections;
        RebuildCourses(inputs, a);

        ShowMultiCampus = !check && _picture.Watch is { } w && (a.SpansCampuses || w.Watch.MultiCampus);
        _multiCampus = _picture.Watch?.Watch.MultiCampus ?? false;
        OnPropertyChanged(nameof(MultiCampus));
        ShowWatchSettings = !check && _picture.Watch is not null;
        _studentsChoose = _picture.Watch?.Watch.StudentsChoose ?? false;
        OnPropertyChanged(nameof(StudentsChoose));
        // only when the watch or its saved size changed: other redraws (a grid edit, a refresh) must not wipe typing
        var seen = (_picture.TagId, _picture.Watch?.Watch.Students);
        if (seen != _studentsSeen) ShowSavedStudents();
        RebuildStepper(inputs, a);
        ShowStepHint = IsStepping;
        RefreshHiddenSections();

        Facts = tooLarge ? [] : AccessText.QuieterFacts(inputs, a);
        HasFacts = Facts.Count > 0;
        RefreshFold();
    }

    /// <summary>Empties every part of the detail (nothing is open).</summary>
    private void ClearAll()
    {
        _openKey = null;
        Name = string.Empty;
        SourceText = string.Empty;
        SemesterChoices.Clear();
        HasSemesterChoice = false;
        HealthPhrases = [];
        HealthLine = string.Empty;
        PinChips.Clear();
        HasPins = false;
        Flags.Clear();
        ShowFlags();
        _moveWhy = [];
        MoveWhyLines = [];
        IsMoveWhyShown = false;
        ShowUntagged = false;
        Courses.Clear();
        ShowTickAll = false;
        ShowMultiCampus = false;
        ShowWatchSettings = false;
        ShowStepHint = false;
        IsStepping = HasSlatesToStep = MixesCampuses = CanGoPrevious = CanGoNext = false;
        OnPropertyChanged(nameof(StepThroughSlates));
        PositionText = SlateText = HiddenSectionsText = string.Empty;
        Facts = [];
        HasFacts = false;
    }

    /// <summary>Fills the semester switch (shown when more than one loaded semester has the open thing).</summary>
    private void RebuildSemesterChoices()
    {
        var names = _semesters.SelectedSemesters.ToDictionary(s => s.Semester.Id, s => s.Semester.Name);
        var ids = _picture.SemesterIds;
        SemesterChoices.Clear();
        if (ids.Count > 1)
            foreach (var id in ids)
                SemesterChoices.Add(new AccessSemesterChoiceViewModel(id, names.TryGetValue(id, out var n) ? n : id,
                    id == _picture.SemesterId, () => _picture.SetSemester(id)));
        HasSemesterChoice = SemesterChoices.Count > 1;
    }

    /// <summary>Fills the pin banner's chips.</summary>
    private void RebuildPins(AccessInputs inputs)
    {
        PinChips.Clear();
        foreach (var id in _picture.PinnedSectionIds)
        {
            var section = inputs.Sections.FirstOrDefault(s => s.Id == id);
            if (section is null) continue;
            PinChips.Add(new AccessPinChipViewModel(id, AccessText.Plain(AccessText.SectionLabel(inputs, section)), () => _picture.TogglePin(id)));
        }
        HasPins = PinChips.Count > 0;
    }

    /// <summary>Fills the flags: stranded sections, cautions, missing components, sections with no section type, mismatches.</summary>
    private void RebuildFlags(
        AccessInputs inputs, Analysis a, IReadOnlyList<Caution> cautions, string name, bool check,
        Func<string?, string> campusName, bool tooLarge)
    {
        Flags.Clear();
        _moveWhy = [];
        if (tooLarge) return;
        foreach (var section in a.Suggestions.Moves.Where(m => m.Kind == SuggestionKind.FullSlate).SelectMany(m => m.Sections))
            if (a.Reasons.MoveReasonFor(section) is { } reason
                && AccessText.MoveWhyLines(inputs, a, section, reason) is { Count: > 0 } lines)
                _moveWhy.TryAdd(section.Id, lines);
        var problems = ProblemsOf(a, check).ToList();
        foreach (var s in a.StrandedSections)
        {
            var problem = problems.FirstOrDefault(p =>
                p.Problem.Kind is RouteProblemKind.Stranded or RouteProblemKind.EveryFixStranded && p.Problem.SectionIds.Contains(s.Id));
            if (problem is not null) problems.Remove(problem);
            Flags.Add(new AccessFlagViewModel(AccessText.StrandedFlagText(inputs, a, s, name, check, campusName), false,
                s.Id, AccessText.WhyLines(inputs, a, s)) { Problem = problem });
        }
        foreach (var p in problems)
            Flags.Add(new AccessFlagViewModel(AccessText.ProblemLine(_picture.Semester!, p.Problem, p.Seats), false) { Problem = p });
        if (ShowsOwnProblems(a, check) && _picture.Watch?.Watch is { } watch && RegistrationRiskFinder.NeedsGoal(inputs, watch))
            Flags.Add(new AccessFlagViewModel(AccessText.RiskNeedsGoalText, true));
        foreach (var c in cautions)
            Flags.Add(new AccessFlagViewModel(AccessText.CautionText(inputs, c), true));
        foreach (var m in a.MissingComponents)
            Flags.Add(new AccessFlagViewModel(AccessText.MissingComponentFlagText(inputs, m), false));
        // A section whose component type its course doesn't list is a mismatch (below), not "not counted"
        foreach (var s in a.NotCountedSections.Where(s => s.SectionTypeId is null || !inputs.IsComponentType(s.SectionTypeId)))
            Flags.Add(new AccessFlagViewModel(AccessText.NotCountedFlagText(inputs, s), false));
        var chosen = a.ChosenCourseIds.ToHashSet();
        foreach (var m in a.Mismatches.Where(m => chosen.Contains(m.CourseId)))
        {
            var typeName = inputs.SectionTypes.FirstOrDefault(t => t.Id == m.SectionTypeId)?.Name ?? string.Empty;
            Flags.Add(new AccessFlagViewModel(
                AccessText.MismatchSentence(inputs.CourseCode(m.CourseId), typeName, m.Sections.Select(s => s.SectionCode).ToList()), false));
        }
        ShowWhyOfSelection();
    }

    /// <summary>
    /// Puts the route that is on under the problem it fixes. When that problem is not listed (it is fixed, or the
    /// problems of a changed timetable are still being worked out) the route keeps its place, on a line of its own: it
    /// still says what was done and has the ways out.
    /// </summary>
    /// <param name="check">Whether a course is checked alone.</param>
    private void PlaceRoute(bool check)
    {
        if (check || _picture.Semester is not { } semester || _picture.TagId is not { } tagId
            || _problems?.RouteFixing(semester.SemesterId, tagId) is not { FixingProblem: { } fixing } route)
            return;
        bool stranded = fixing.Kind is RouteProblemKind.Stranded or RouteProblemKind.EveryFixStranded;
        var line = Flags.FirstOrDefault(f => f.Problem is { } p && WatchProblemList.IsSame(p.Problem, fixing))
            ?? Flags.FirstOrDefault(f => stranded && f.SectionId is { } id && fixing.SectionIds.Contains(id));
        if (line is null)
            Flags.Insert(Math.Min(_routeAt, Flags.Count), line = new AccessFlagViewModel(string.Empty, false));
        line.Route = route;
        _routeAt = Flags.IndexOf(line);
    }

    /// <summary>
    /// Sets <see cref="VisibleFlags"/> and the link under them from <see cref="Flags"/>. A long list opens by itself when
    /// the route is further down, so the route is never folded away.
    /// </summary>
    private void ShowFlags()
    {
        // the line that only holds the route is no problem, so it takes no place from one
        int limit = MaxFlagsShown + Flags.Count(f => !f.HasText);
        HasMoreFlags = Flags.Count > limit;
        if (HasMoreFlags && Flags.Skip(limit).Any(f => f.Route is not null)) IsShowingAllFlags = true;
        VisibleFlags = (IsShowingAllFlags ? Flags : Flags.Take(limit)).ToList();
        SizesAssumedNote = VisibleFlags.Any(f => f.HasText && f.Problem is { } p && AccessText.AssumesSizes(p.Problem)) ? AccessText.SizesAssumedText : null;
        MoreFlagsText = !HasMoreFlags ? string.Empty : IsShowingAllFlags ? AccessText.FewerProblemsText : AccessText.MoreProblemsText(Flags.Count - limit);
    }

    /// <summary>
    /// The open watch's problems, to put beside its flags. None while the detail looks at something other than the whole
    /// watch (a course checked alone, a few ticked courses, pins): the problems are the watch's own. A missing full slate
    /// that no single move brings nearer is left out: <see cref="NoSmallFixText"/> says it.
    /// </summary>
    /// <param name="a">The analysis shown.</param>
    /// <param name="check">Whether a course is checked alone.</param>
    /// <returns>The problems; empty while they are being worked out.</returns>
    private IEnumerable<AccessProblemViewModel> ProblemsOf(Analysis a, bool check) =>
        _problems is null || !ShowsOwnProblems(a, check)
        || _picture.Semester is not { } semester || _picture.TagId is not { } tagId
            ? []
            : _problems.For(semester, tagId, SelectSectionCommand)
                .Where(p => p.Problem.Kind != RouteProblemKind.NoFullSlate || p.HasOptions);

    /// <summary>Whether the detail looks at the whole watch, so the watch's own problems belong in it (see <see cref="ProblemsOf"/>).</summary>
    /// <param name="a">The analysis shown.</param>
    /// <param name="check">Whether a course is checked alone.</param>
    /// <returns><c>false</c> for a course checked alone, a few ticked courses, or pins.</returns>
    private static bool ShowsOwnProblems(Analysis a, bool check) => !check && !a.IsSubset && a.PinnedSectionIds.Count == 0;

    /// <summary>Shows the "Why" list of the stranded section that is the one selected section, and hides the others.</summary>
    private void ShowWhyOfSelection()
    {
        var selected = _sectionStore.SelectedSectionIds;
        foreach (var flag in Flags) flag.ShowWhyFor(selected);
        MoveWhyLines = selected.Count == 1 && _moveWhy.TryGetValue(selected.First(), out var lines) ? lines : [];
        IsMoveWhyShown = MoveWhyLines.Count > 0;
    }

    /// <summary>Fills the course rows, updating them in place when the courses are the same as before.</summary>
    private void RebuildCourses(AccessInputs inputs, Analysis a)
    {
        var covered = _picture.CoveredSections.Select(s => s.Id).ToHashSet();
        var chosen = a.ChosenCourseIds.ToHashSet();
        bool lastOne = chosen.Count == 1;
        var ids = a.OfferedCourseIds;
        if (!Courses.Select(r => r.CourseId).SequenceEqual(ids))
        {
            Courses.Clear();
            foreach (var id in ids)
                Courses.Add(new AccessCourseRowViewModel(_picture, id, inputs.CourseCode(id), ToggleExpanded));
        }
        foreach (var row in Courses)
        {
            var phrases = AccessText.CandidatePhrases(inputs, row.CourseId, covered);
            var lines = phrases.Where(p => p.IsExpandable && _expanded.Contains(p.Key)).Select(p => p.ExpandedLine!).ToList();
            var shown = phrases.Select(p => new AccessCandidatePhraseViewModel(
                p.Key, p.Label, p.Text, p.IsExpandable, p.IsExpandable && _expanded.Contains(p.Key), p.IsNone)).ToList();
            row.Update(chosen.Contains(row.CourseId), lastOne, shown, lines);
        }
        ShowTickAll = a.IsSubset;
    }

    /// <summary>Expands or collapses a course's "N of M" phrase and redraws the rows.</summary>
    /// <param name="key">The phrase's key.</param>
    private void ToggleExpanded(string key)
    {
        if (!_expanded.Remove(key)) _expanded.Add(key);
        Refresh();
    }

    /// <summary>Sets the fold's label from its state.</summary>
    private void RefreshFold() =>
        FoldLabel = IsFoldOpen ? AccessText.FoldLessText : AccessText.FoldMoreText(IsCheckMode, Facts.Count);
}

/// <summary>
/// One phrase of the watch detail's health line as the view draws it (the mock's <c>segsHtml</c>): a phrase with a
/// hover gets a dotted underline and a warning phrase the warning colour; the whole line is bold in the standard
/// colour (Greg, 2026-12-01). The " · " rides on the phrase before it, so a wrapped line never starts with one.
/// </summary>
/// <param name="Text">The phrase.</param>
/// <param name="Tip">Its hover; null for none.</param>
/// <param name="Warn">Whether it is drawn in the warning colour.</param>
/// <param name="Trail">" · " after every phrase but the last; empty for the last.</param>
public sealed record HealthPhraseItem(string Text, string? Tip, bool Warn, string Trail)
{
    /// <summary>True when the phrase has a hover (the view underlines it).</summary>
    public bool HasTip => !string.IsNullOrEmpty(Tip);
}
