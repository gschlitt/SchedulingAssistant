using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.DependencyInjection;
using TermPoint.Data;
using TermPoint.Data.Repositories;
using TermPoint.Models;
using TermPoint.Services;
using TermPoint.Services.Access;
using TermPoint.ViewModels.Access;
using TermPoint.Services.SectionImport;
using TermPoint.Views;
using TermPoint.ViewModels.GridView;
using TermPoint.ViewModels.Management;
using System;
using System.Collections.ObjectModel;
using System.IO;
using Avalonia.Platform.Storage;
using Avalonia.Threading;

namespace TermPoint.ViewModels;

public partial class MainWindowViewModel : ViewModelBase
{
    private readonly IServiceProvider _services;
    private readonly ScheduleGridViewModel _scheduleGridVm;
    private readonly WriteLockService _lockService;
    private readonly AppNotificationService _notificationService;
    private readonly TourRunner _tourRunner;

    /// <summary>
    /// The permanent left-panel section list. Held for app lifetime.
    /// </summary>
    public SectionListViewModel SectionListVm { get; }

    /// <summary>
    /// The subject-focus view model shared by the indicator control and the Focus picker wherever
    /// they appear. Held for app lifetime.
    /// </summary>
    public FocusViewModel FocusVm { get; }

    /// <summary>
    /// The permanent left-panel meeting list. Held for app lifetime.
    /// Swaps with <see cref="SectionListVm"/> via <see cref="IsShowingMeetings"/>.
    /// </summary>
    public MeetingListViewModel MeetingListVm { get; }

    /// <summary>
    /// True when the left panel is showing the Events View; false for Section View (default).
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(LeftPanelTitle))]
    [NotifyPropertyChangedFor(nameof(ToggleMeetingViewLabel))]
    [NotifyPropertyChangedFor(nameof(IsShowingSections))]
    private bool _isShowingMeetings;

    /// <summary>True when the Section View is active in the left panel.</summary>
    public bool IsShowingSections => !IsShowingMeetings;

    /// <summary>
    /// True when either the section editor or the meeting editor is open.
    /// Drives the left-panel column width via ConditionalColumnWidthBehavior.
    /// </summary>
    public bool IsAnyPanelEditing => SectionListVm.IsEditing || MeetingListVm.IsEditing;

    /// <summary>
    /// Finds the one open editor that holds changes the user has not applied, looking in the
    /// section list, the meeting list and the open flyout page. Detached panels share these same view models,
    /// so they are covered. Asked before a close or a database switch.
    /// </summary>
    /// <returns>The editor with unapplied changes, or null when there is none.</returns>
    public IUnappliedChanges? FindUnappliedChanges() =>
        UnappliedChangesFinder.First(SectionListVm, MeetingListVm, FlyoutPage);

    /// <summary>Title shown in the left panel header — changes with the active view.</summary>
    public string LeftPanelTitle => IsShowingMeetings ? "Events View" : "Section View";

    /// <summary>Label on the view-toggle button — shows the inactive view name.</summary>
    public string ToggleMeetingViewLabel => IsShowingMeetings ? "← Sections" : "Events →";

    /// <summary>Toggles the left panel between Section View and Events View.</summary>
    [RelayCommand]
    private void ToggleMeetingView() => IsShowingMeetings = !IsShowingMeetings;

    /// <summary>
    /// The permanent right-panel schedule grid. Held for app lifetime.
    /// </summary>
    public ScheduleGridViewModel ScheduleGridVm => _scheduleGridVm;

    /// <summary>
    /// The permanent bottom-left workload panel. Held for app lifetime.
    /// </summary>
    public WorkloadPanelViewModel WorkloadPanelVm { get; }

    /// <summary>
    /// The Access tab beside Workload in the bottom-left panel. Held for app lifetime.
    /// </summary>
    public AccessTabViewModel AccessTabVm { get; }

    /// <summary>
    /// True when the bottom-left panel shows the Access tab; false (the default) shows Workload. Changing it
    /// re-raises <see cref="IsWorkloadTabSelected"/> and <see cref="ShowAccessDot"/>.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsWorkloadTabSelected))]
    [NotifyPropertyChangedFor(nameof(ShowAccessDot))]
    private bool _isAccessTabSelected;

    /// <summary>True when the bottom-left panel shows Workload (the tab that is not Access).</summary>
    public bool IsWorkloadTabSelected => !IsAccessTabSelected;

    /// <summary>
    /// True while the Workload panel is detached into its own window; the tab strip hides a detached tab.
    /// Set by MainWindow when the panel is detached or reattached.
    /// </summary>
    [ObservableProperty] private bool _isWorkloadDetached;

    /// <summary>
    /// True while the Access panel is detached into its own window; the tab strip hides a detached tab.
    /// Set by MainWindow when the panel is detached or reattached.
    /// </summary>
    [ObservableProperty] private bool _isAccessDetached;

    /// <summary>
    /// True when the dot on the Access tab shows: some watch needs a look, or a route is on, and the Access tab is not
    /// the one on show.
    /// </summary>
    public bool ShowAccessDot => (AccessTabVm.NeedsALook || AccessTabVm.Route is { IsActive: true }) && !IsAccessTabSelected;

    /// <summary>Brings the detached Access window to the front; set by MainWindow while it is detached, else null.</summary>
    public Action? BringAccessWindowForward { get; set; }

    /// <summary>A route started: brings its page into view, in the tab or in the detached window. Started or ended, the dot follows.</summary>
    /// <param name="route">The route.</param>
    private void OnRouteOnOrOff(GridView.GuidanceRouteViewModel route)
    {
        if (route.IsActive)
        {
            if (IsAccessDetached) BringAccessWindowForward?.Invoke();
            else IsAccessTabSelected = true;
        }
        OnPropertyChanged(nameof(ShowAccessDot));
    }

    /// <summary>Shows the Workload tab.</summary>
    [RelayCommand]
    private void ShowWorkloadTab() => IsAccessTabSelected = false;

    /// <summary>Shows the Access tab.</summary>
    [RelayCommand]
    private void ShowAccessTab() => IsAccessTabSelected = true;

    /// <summary>
    /// Tour overlay ViewModel. Drives the walkthrough card and highlight ring.
    /// </summary>
    public TourOverlayViewModel TourOverlayVm { get; }

    /// <summary>
    /// The management ViewModel currently shown in the flyout overlay.
    /// Null when the flyout is hidden.
    /// </summary>
    [ObservableProperty]
    private object? _flyoutPage;

    /// <summary>
    /// Title shown in the flyout header bar.
    /// </summary>
    [ObservableProperty]
    private string _flyoutTitle = string.Empty;

    /// <summary>
    /// Exposed so MainWindow.axaml can bind the semester ComboBox directly
    /// to the singleton context without going through intermediary properties.
    /// </summary>
    public SemesterContext SemesterContext { get; }

    /// <summary>
    /// The display name of the open database (filename without extension).
    /// </summary>
    [ObservableProperty]
    private string _databaseName = string.Empty;

    /// <summary>
    /// The full file-system path of the open database. Used as a tooltip on the
    /// database name label in the menu bar.
    /// </summary>
    [ObservableProperty]
    private string _databasePath = string.Empty;

    /// <summary>
    /// Observable list of recent database files for the Files menu.
    /// </summary>
    [ObservableProperty]
    private ObservableCollection<RecentDatabaseItem> _recentDatabases = new();

#if !BROWSER
    /// <summary>
    /// Reference to the main window for file operations.
    /// Set by MainWindow.axaml.cs after instantiation.
    /// </summary>
    public MainWindow? MainWindowReference { get; set; }
#endif

    // ── Save / checkout properties ────────────────────────────────────────────

    /// <summary>
    /// True when the database has unsaved changes (first write since last save).
    /// Cleared when a save completes. Drives the "Unsaved changes" indicator in the UI
    /// (via <see cref="ShowDirtyIndicator"/>, which yields to "Saving…" mid-save).
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowDirtyIndicator))]
    private bool _isDirty;

    /// <summary>
    /// True while a save is writing to the database. Set/cleared by MainWindow from
    /// <see cref="Services.CheckoutService.SaveStarted"/> / <c>SaveFinished</c>.
    /// Drives the "Saving…" footer indicator — with stall-aware chunked transfers, a
    /// large database on a slow link can legitimately save for tens of seconds.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowDirtyIndicator))]
    [NotifyPropertyChangedFor(nameof(ShowSavingIndicator))]
    private bool _isSaving;

    /// <summary>
    /// True while the transient "A save is already in progress…" notice is showing —
    /// set when the user triggers Save while a save is already in flight (the click
    /// would otherwise be silently swallowed by <see cref="Services.CheckoutService"/>'s
    /// in-flight gate). Temporarily replaces the plain "Saving…" text, then a one-shot
    /// timer reverts it. Cleared immediately when the save finishes.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowSavingIndicator))]
    private bool _showSaveBusyNotice;

    /// <summary>
    /// True when the plain "Saving…" indicator should be visible: a save is running
    /// AND the "already in progress" notice isn't currently replacing it (the two
    /// occupy the same footer slot and never appear side by side).
    /// </summary>
    public bool ShowSavingIndicator => IsSaving && !ShowSaveBusyNotice;

    /// <summary>
    /// How long the "A save is already in progress…" notice stays before reverting to
    /// the plain "Saving…" text. Long enough to register, short enough that repeated
    /// clicks keep refreshing it without it feeling stuck.
    /// </summary>
    private static readonly TimeSpan SaveBusyNoticeDismissDelay = TimeSpan.FromSeconds(4);

    /// <summary>
    /// One-shot timer that reverts the busy notice to "Saving…". Null when no revert
    /// is pending. Recreated on demand so another click restarts the clock.
    /// </summary>
    private DispatcherTimer? _saveBusyNoticeTimer;

    /// <summary>Stops and discards any pending busy-notice revert timer.</summary>
    private void StopSaveBusyNoticeTimer()
    {
        if (_saveBusyNoticeTimer is null) return;
        _saveBusyNoticeTimer.Stop();
        _saveBusyNoticeTimer = null;
    }

    /// <summary>Hides the busy notice (reverting to "Saving…" if a save is still running).</summary>
    private void ClearSaveBusyNotice()
    {
        StopSaveBusyNoticeTimer();
        ShowSaveBusyNotice = false;
    }

    /// <summary>
    /// Called by MainWindow when a Save request was skipped because a save is already
    /// in flight. Shows the transient notice so the click is visibly acknowledged.
    /// </summary>
    internal void NotifySaveAlreadyInProgress()
    {
        // Raced past the finish line: the in-flight save completed between the click
        // and this dispatched notification. Its outcome (cleared dirty indicator or an
        // error banner) is already on screen — a busy notice now would be stale.
        if (!IsSaving) return;

        ShowSaveBusyNotice = true;
        StopSaveBusyNoticeTimer();
        _saveBusyNoticeTimer = new DispatcherTimer { Interval = SaveBusyNoticeDismissDelay };
        _saveBusyNoticeTimer.Tick += (_, _) => ClearSaveBusyNotice();
        _saveBusyNoticeTimer.Start();
    }

    /// <summary>
    /// True when the "Unsaved changes" indicator should be visible: there are unsaved
    /// changes AND no save is currently running ("Saving…" takes its place mid-save,
    /// so the two indicators never appear side by side).
    /// </summary>
    public bool ShowDirtyIndicator => IsDirty && !IsSaving;

    /// <summary>
    /// The text of the unsaved line beside Save: "Unsaved changes since 10:42" (approved wording, Greg 2026-11-26), or
    /// the plain "Unsaved changes" when no time is known. Bound by the main view.
    /// </summary>
    public string UnsavedLineText =>
        _history?.UnsavedSince is { } since ? HistoryText.UnsavedSince(since) : "Unsaved changes";

    /// <summary>
    /// The Undo and Redo buttons beside Save and their history list; null when no history is registered. In the demo the
    /// history exists but is never available, so the bar stays hidden (<see cref="UndoBarViewModel.IsAvailable"/>).
    /// </summary>
    public UndoBarViewModel? UndoBar { get; }

    /// <summary>The undo history of the open database; it drives the unsaved indicator. Null only if none is registered.</summary>
    private readonly SectionHistory? _history;

    /// <summary>The one-shot timer for the two-hour notice (<see cref="UnsavedReminder"/>); null when none is due.</summary>
    private DispatcherTimer? _reminderTimer;

    /// <summary>The unsaved stretch (its start) the two-hour notice was last shown for; null if never.</summary>
    private DateTime? _remindedFor;

    /// <summary>
    /// Follows the undo history: the unsaved indicator and its time (undoing everything clears them), and the two-hour
    /// notice's timer. When the history is disposed (the database is closing) the timer stops and the subscription ends.
    /// </summary>
    private void OnHistoryChanged()
    {
        if (_history is null) return;
        if (_history.IsDisposed)
        {
            StopReminderTimer();
            _history.Changed -= OnHistoryChanged;
            return;
        }

        IsDirty = _history.HasUnsavedChanges;
        OnPropertyChanged(nameof(UnsavedLineText));
        ScheduleReminder();
    }

    /// <summary>
    /// (Re)starts the one-shot timer for the two-hour notice of the current unsaved stretch, or stops it when none is
    /// due. On firing it checks the stretch is still the same, then shows the dismissable notice once.
    /// </summary>
    private void ScheduleReminder()
    {
        StopReminderTimer();
        var since = _history?.UnsavedSince;
        if (UnsavedReminder.DueIn(since, _remindedFor, DateTime.Now) is not { } wait) return;

        _reminderTimer = new DispatcherTimer { Interval = wait < TimeSpan.FromSeconds(1) ? TimeSpan.FromSeconds(1) : wait };
        _reminderTimer.Tick += (_, _) =>
        {
            StopReminderTimer();
            if (_history is null || _history.IsDisposed || _history.UnsavedSince != since || since is null) return;
            _remindedFor = since;
            _notificationService.Enqueue(new AppNotification
            {
                Message  = HistoryText.TwoHourNotice(since.Value),
                Severity = NotificationSeverity.Info
            });
        };
        _reminderTimer.Start();
    }

    /// <summary>Stops the two-hour notice's timer, if any.</summary>
    private void StopReminderTimer()
    {
        _reminderTimer?.Stop();
        _reminderTimer = null;
    }

    /// <summary>Called by MainWindow when a save attempt begins.</summary>
    internal void SetSaving()   => IsSaving = true;

    /// <summary>Called by MainWindow when a save attempt ends (any outcome).</summary>
    internal void ClearSaving()
    {
        IsSaving = false;
        ClearSaveBusyNotice(); // "already in progress" is stale once the save has ended
    }

    /// <summary>
    /// Human-readable description of a save error, or null when no error is active.
    /// Shown in the save-error banner below the menu bar.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowSaveError))]
    private string? _saveErrorMessage;

    /// <summary>True when the save-error banner should be visible.</summary>
    public bool ShowSaveError => !string.IsNullOrEmpty(SaveErrorMessage);

    /// <summary>
    /// True when the platform supports saving to the database file.
    /// Drives <see cref="SaveCommand"/> CanExecute. Always false in the browser demo.
    /// </summary>
    public bool SupportsSave => PlatformCapabilities.SupportsSave;

    private bool CanSave() => PlatformCapabilities.SupportsSave;

    /// <summary>
    /// Saves D' back to D. Delegates to <see cref="CheckoutService.SaveAsync"/>.
    /// Outcome feedback is delivered through <see cref="SaveErrorMessage"/>.
    /// Disabled in the browser demo (<see cref="SupportsSave"/> is false).
    /// </summary>
    [RelayCommand(CanExecute = nameof(CanSave))]
    private async Task Save()
    {
#if !BROWSER
        await App.Checkout.SaveAsync();
        // SaveCompleted / SaveFailed events update SaveErrorMessage via MainWindow handlers.
#else
        await Task.CompletedTask;
#endif
    }

    /// <summary>
    /// How long a transient (auto-dismissing) save-error banner stays visible before
    /// it clears itself. Tuned to comfortably outlast a single autosave retry cycle
    /// while not lingering long enough to feel stale.
    /// </summary>
    private static readonly TimeSpan SaveErrorAutoDismissDelay = TimeSpan.FromSeconds(30);

    /// <summary>
    /// One-shot timer that auto-clears a transient save-error banner. Null when no
    /// auto-dismiss is pending. Recreated on demand so a fresh error restarts the clock.
    /// </summary>
    private DispatcherTimer? _saveErrorDismissTimer;

    /// <summary>Stops and discards any pending auto-dismiss timer.</summary>
    private void StopSaveErrorDismissTimer()
    {
        if (_saveErrorDismissTimer is null) return;
        _saveErrorDismissTimer.Stop();
        _saveErrorDismissTimer = null;
    }

    /// <summary>Dismisses the save-error banner.</summary>
    [RelayCommand]
    private void DismissSaveError()
    {
        StopSaveErrorDismissTimer();
        SaveErrorMessage = null;
    }

    /// <summary>Called by MainWindow when a save succeeds.</summary>
    internal void ClearSaveError()
    {
        StopSaveErrorDismissTimer();
        SaveErrorMessage = null;
    }

    /// <summary>
    /// Called by MainWindow when the heartbeat's lock check reaches the lock file again
    /// (<c>CheckoutService.LocationReachableAgain</c>): the database location responds. Clears the banner ONLY when it
    /// is the sticky "can't reach the database location" notice (<see cref="SavePrompt.IsOutageNotice"/>); any other
    /// banner (a lost-lock banner, a failed save's text, a refresh failure, the crash-protection warning) is left
    /// exactly as it is. A save that succeeds clears the notice through <see cref="ClearSaveError"/> as before.
    /// Idempotent: with no outage notice on screen it does nothing.
    /// </summary>
    internal void ClearOutageNotice()
    {
        if (SavePrompt.IsOutageNotice(SaveErrorMessage))
            ClearSaveError();
    }

    /// <summary>Called by MainWindow when a save fails.</summary>
    /// <param name="message">Human-readable error message.</param>
    /// <param name="autoDismiss">
    /// When true the error is transient (a background autosave will retry), so the
    /// banner auto-clears after <see cref="SaveErrorAutoDismissDelay"/>. When false the
    /// error is sticky and stays until the next successful save or manual dismissal.
    /// </param>
    internal void SetSaveError(string message, bool autoDismiss)
    {
        SaveErrorMessage = message;

        // Always reset any previous timer first: a sticky error must cancel a pending
        // dismiss, and a new transient error should restart the clock from now.
        StopSaveErrorDismissTimer();

        if (!autoDismiss) return;

        _saveErrorDismissTimer = new DispatcherTimer { Interval = SaveErrorAutoDismissDelay };
        _saveErrorDismissTimer.Tick += (_, _) => DismissSaveError();
        _saveErrorDismissTimer.Start();
    }

    // ── Save conflict ─────────────────────────────────────────────────────────

    /// <summary>
    /// True once a save was refused because the shared database was changed elsewhere since this session opened it
    /// (<see cref="CheckoutService.HasSaveConflict"/>), which shows the persistent save-conflict banner. This is
    /// deliberately separate from <see cref="SaveErrorMessage"/>: NOTHING clears it except ending the session — no
    /// Dismiss button, and <see cref="ClearSaveError"/>, <see cref="DismissSaveError"/> and
    /// <see cref="SetSaveError"/> leave it alone. A reopened database gets a new view model, which starts cleared.
    /// </summary>
    [ObservableProperty]
    private bool _hasSaveConflict;

    /// <summary>
    /// True while the user's choice from the save-conflict banner (Save a Copy… / Discard Changes) is being carried
    /// out. Disables both banner buttons so a double-click cannot start two resolutions.
    /// </summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveConflictCopyCommand))]
    [NotifyCanExecuteChangedFor(nameof(SaveConflictDiscardCommand))]
    private bool _isResolvingSaveConflict;

    /// <summary>Text of the save-conflict banner (<see cref="SaveConflictPrompt.BannerMessage"/>).</summary>
    public string SaveConflictMessage => SaveConflictPrompt.BannerMessage;

    /// <summary>Label of the banner's Save a Copy… button (<see cref="SaveConflictPrompt.SaveCopyButton"/>).</summary>
    public string SaveConflictCopyLabel => SaveConflictPrompt.SaveCopyButton;

    /// <summary>Label of the banner's Discard Changes button (<see cref="SaveConflictPrompt.DiscardChangesButton"/>).</summary>
    public string SaveConflictDiscardLabel => SaveConflictPrompt.DiscardChangesButton;

    /// <summary>
    /// Called by MainWindow when <c>CheckoutService.SaveConflictDetected</c> fires. Shows the persistent
    /// save-conflict banner. Idempotent: the event fires on every refused save. Also clears any current save-error
    /// banner, which the conflict banner supersedes (a later, different save error may still appear there).
    /// </summary>
    internal void ShowSaveConflict()
    {
        if (HasSaveConflict) return;
        ClearSaveError();
        HasSaveConflict = true;
    }

    /// <summary>True when a banner button may run: no resolution is already under way.</summary>
    private bool CanResolveSaveConflict() => !IsResolvingSaveConflict;

    /// <summary>
    /// The banner's Save a Copy… button: saves the user's version as a separate file, then reopens the current
    /// database. The work is window-lifecycle work and lives in <see cref="MainWindow.ResolveSaveConflictAsync"/>.
    /// </summary>
    [RelayCommand(CanExecute = nameof(CanResolveSaveConflict))]
    private Task SaveConflictCopy() => ResolveSaveConflictAsync(saveCopy: true);

    /// <summary>
    /// The banner's Discard Changes button: discards the user's changes after confirmation, then reopens the
    /// current database. The work lives in <see cref="MainWindow.ResolveSaveConflictAsync"/>.
    /// </summary>
    [RelayCommand(CanExecute = nameof(CanResolveSaveConflict))]
    private Task SaveConflictDiscard() => ResolveSaveConflictAsync(saveCopy: false);

    /// <summary>
    /// Runs the chosen resolution through the main window, keeping <see cref="IsResolvingSaveConflict"/> set
    /// around it so both banner buttons are disabled meanwhile.
    /// </summary>
    /// <param name="saveCopy">True for Save a Copy…, false for Discard Changes.</param>
    private async Task ResolveSaveConflictAsync(bool saveCopy)
    {
#if !BROWSER
        if (MainWindowReference is null || IsResolvingSaveConflict) return;
        IsResolvingSaveConflict = true;
        try { await MainWindowReference.ResolveSaveConflictAsync(saveCopy); }
        finally { IsResolvingSaveConflict = false; }
#else
        await Task.CompletedTask; // the browser demo never saves, so it never has a save conflict
#endif
    }

    // ── Write-lock properties ─────────────────────────────────────────────────

    /// <summary>
    /// Timestamp of the last manual data refresh that WORKED (the swap succeeded and the section list was reloaded).
    /// Shown in the banner tooltip rather than inline, to avoid being confused with
    /// the lock heartbeat. Null until a refresh has worked for the first time; a failed refresh never touches it,
    /// so the tooltip, and the failure line, always name the time of data the user really has.
    /// </summary>
    private DateTime? _lastRefreshedAt;

#if !BROWSER
    /// <summary>
    /// The text of the refresh-failure line this view model last put in the save-error row, or null when it has put
    /// none or has since cleared it. The next refresh that works clears the row only while it still shows exactly this
    /// text, so a refresh never clears another kind of notice (a lost-lock banner, an outage notice). Desktop only:
    /// the browser demo has no read-only snapshot to refresh.
    /// </summary>
    private string? _refreshErrorText;

    /// <summary>
    /// Remembers runs of failed refreshes so the first one that works after them can be reported.
    /// Replaced by a fresh tracker when the checkout session changes (<see cref="_refreshStreakSessionId"/>), so a
    /// reader that becomes a writer, or switches database, starts clean; an open spell is dropped silently.
    /// </summary>
    private FailureStreakTracker _refreshStreak = new();

    /// <summary>The <see cref="CheckoutService.SessionId"/> that <see cref="_refreshStreak"/> belongs to.</summary>
    private int _refreshStreakSessionId = int.MinValue;
#endif

    /// <summary>
    /// Set to true when the user dismisses the lock banner. Reset to false when the
    /// write lock becomes available so the banner (now with a "take over" prompt) reappears.
    /// </summary>
    private bool _lockBannerDismissed;

    /// <summary>
    /// True when this instance holds the write lock and the user may make edits.
    /// False in read-only mode. Bound by container <c>IsEnabled</c> in the view
    /// to gate all write-capable UI in a single binding per container.
    /// </summary>
    public bool IsWriteEnabled => _lockService.IsWriter;

    /// <summary>
    /// True when the lock advisory banner should be shown. Hidden once the user
    /// dismisses it, but reappears when the write lock becomes available.
    /// </summary>
    public bool ShowLockBanner => !_lockService.IsWriter && !_lockBannerDismissed
#if !BROWSER
        && App.LicenseStatus.AccessLevel != Licensing.AccessLevel.ReadOnly
#endif
        ;

    /// <summary>
    /// True when the user has dismissed the lock banner but is still in read-only
    /// mode. Drives the "Reader Mode" indicator in the toolbar.
    /// </summary>
    public bool ShowReaderModeIndicator => !_lockService.IsWriter && _lockBannerDismissed;

    /// <summary>
    /// Human-readable description of the current lock state.
    /// Used by both the banner text and the toolbar "Reader Mode" hover tooltip.
    /// Returns null when this instance is the writer.
    /// </summary>
    public string? LockStatusMessage
    {
        get
        {
            if (_lockService.IsWriter) return null;

#if !BROWSER
            // License-gated read-only takes priority — the user can't edit regardless
            // of lock state, so show the licensing reason, not a contention message.
            if (App.LicenseStatus.AccessLevel == Licensing.AccessLevel.ReadOnly)
            {
                return App.LicenseStatus.Reason switch
                {
                    Licensing.AccessReason.Expired => "Read-only — your license has expired. Purchase or renew at termpoint.ca/license.",
                    Licensing.AccessReason.Unlicensed => "Read-only — your trial has ended. Purchase a license at termpoint.ca/license.",
                    _ => "Read-only — no active license."
                };
            }

            // Version-gated read-only: the database's MinimumVersionToWrite stamp is newer than
            // this app. Nobody holds the lock — the fix is to update — so say that, with wording
            // chosen by how TermPoint was installed (Store vs. everything else).
            if (App.Checkout.RequiredAppVersion is { } required)
                return MinimumVersionToWrite.BuildMessage(PlatformCapabilities.InstallChannel, required);
#endif

            // Voluntary observer: read-only by the user's own choice, not because someone
            // else holds the lock. The "locked by another instance" wording would mislead.
            if (AppSettings.Current.OpenInReaderMode)
                return "Reader mode — opened as an observer. Editing is disabled; click Refresh to pull the latest data.";

            // Not contention at all — the lock file could not be created (Controlled Folder Access,
            // an ACL denial, disk full, …). Show the precise, actionable reason rather than implying
            // another instance holds the lock.
            if (_lockService.LockWriteError is { } writeError)
                return writeError;

            // A live TermPoint on this same machine holds the lock. The same user can no longer reach
            // this (the single-instance guard refuses a second copy of the same database), but another
            // Windows user on this PC still can — so name them, and say what to do if they are stuck.
            if (_lockService.HolderIsLiveSameMachine)
                return SameComputerReadOnlyMessage(_lockService.CurrentHolder?.Username);

            var h = _lockService.CurrentHolder;
            return h is null
                ? "Read-only — database is locked by another instance."
                : $"Read-only — held by {h.Username} on {h.Machine} since {h.Acquired.ToLocalTime():h:mm tt}";
        }
    }

    /// <summary>
    /// The read-only banner text for "a live TermPoint on THIS computer holds the write lock". Names the person editing and tells the reader what to do if that window has stopped
    /// responding. Only another operating-system user of the same computer can reach this state now — the
    /// same user's second copy is refused by the single-instance guard before it gets this far.
    /// </summary>
    /// <param name="holderUsername">
    /// The lock holder's user name; null or blank when unknown (the lock was re-read and is gone), which
    /// falls back to the older wording that does not name anyone.
    /// </param>
    /// <returns>The banner / tooltip text.</returns>
    public static string SameComputerReadOnlyMessage(string? holderUsername)
        => string.IsNullOrWhiteSpace(holderUsername)
            ? "Read-only — another TermPoint window is already editing this database on this computer."
            : $"Read-only — {holderUsername} is already editing this database in TermPoint on this computer. " +
              "If that window has stopped responding, it can be ended in Task Manager.";

    /// <summary>
    /// True when the read-only banner should offer an "Open Microsoft Store" button: the database
    /// opened read-only because its <c>MinimumVersionToWrite</c> stamp is newer than this app AND
    /// this copy of TermPoint was installed from the Microsoft Store, so the Store is where the
    /// update comes from. Always false in the browser demo. Read once when the banner is bound
    /// (the checkout that sets <c>RequiredAppVersion</c> precedes view-model creation).
    /// </summary>
    public bool ShowOpenStoreButton
#if !BROWSER
        => App.Checkout.RequiredAppVersion is not null
           && PlatformCapabilities.InstallChannel == InstallChannel.Store;
#else
        => false;
#endif

    /// <summary>
    /// Tooltip text for the Refresh button in the read-only banner.
    /// Shows when data was last refreshed (by a refresh that worked), or a prompt to refresh if none has yet.
    /// The wording is <see cref="RefreshPrompt.Tooltip"/>.
    /// </summary>
    public string RefreshButtonTooltip => RefreshPrompt.Tooltip(_lastRefreshedAt);

    /// <summary>
    /// True when a read-only instance has detected that the write lock is no longer
    /// held and the user should be prompted to switch to edit mode.
    /// </summary>
    public bool ShowWriteLockAvailablePrompt => _lockService.WriteLockBecameAvailable;

    /// <summary>
    /// True when the lock-file failure has a technical IT-detail string that can be shown
    /// via the "Details for IT" button. Only relevant when <see cref="LockWriteError"/> is set
    /// and the cause is a CFA/permission block (not disk-full or other non-CFA failures).
    /// </summary>
    public bool HasLockWriteItDetail => _lockService.LockWriteItDetail is not null;

    /// <summary>
    /// Dismisses the lock advisory banner. A compact "Reader Mode" indicator
    /// appears in the toolbar instead. The banner reappears automatically when
    /// the write lock becomes available.
    /// </summary>
    [RelayCommand]
    private void DismissLockBanner()
    {
        _lockBannerDismissed = true;
        OnPropertyChanged(nameof(ShowLockBanner));
        OnPropertyChanged(nameof(ShowReaderModeIndicator));
    }

    // ── Notification banner properties ────────────────────────────────────────

    /// <summary>True when a notification is currently queued for display.</summary>
    public bool HasNotification => _notificationService.HasNotification;

    /// <summary>Text of the current notification, or null when the banner is hidden.</summary>
    public string? NotificationMessage => _notificationService.Current?.Message;

    /// <summary>True when the current notification is informational (blue banner).</summary>
    public bool NotificationIsInfo    => _notificationService.Current?.IsInfo    ?? true;
    /// <summary>True when the current notification is a warning (amber banner).</summary>
    public bool NotificationIsWarning => _notificationService.Current?.IsWarning ?? false;
    /// <summary>True when the current notification is an error (red banner).</summary>
    public bool NotificationIsError   => _notificationService.Current?.IsError   ?? false;

    /// <summary>True when the current notification may be dismissed by the user.</summary>
    public bool NotificationIsDismissable => _notificationService.Current?.IsDismissable ?? false;

    /// <summary>True when the current notification carries a hyperlink.</summary>
    public bool NotificationHasLink => _notificationService.Current?.HasLink ?? false;

    /// <summary>Display label of the current notification's hyperlink, or null.</summary>
    public string? NotificationLinkText => _notificationService.Current?.LinkText;

    /// <summary>URL of the current notification's hyperlink, or null.</summary>
    public string? NotificationLinkUrl => _notificationService.Current?.LinkUrl;

    /// <summary>Dismisses the current notification, advancing to the next queued one if any.</summary>
    [RelayCommand]
    private void DismissNotification() => _notificationService.Dismiss();

    /// <summary>
    /// Opens the current notification's link: an external URL in the default browser, or a Help article by its bare
    /// file name (the 1.2.5 What's new links to <c>access.html</c>). No-op when the current notification has no link.
    /// </summary>
    [RelayCommand]
    private void OpenNotificationLink()
    {
        var url = _notificationService.Current?.LinkUrl;
        if (string.IsNullOrEmpty(url)) return;
        try
        {
            Services.HelpArticles.Open(url);
        }
        catch { /* non-critical — link open failure should not crash the app */ }
    }

    /// <summary>
    /// Sets the database display name and full path shown in the menu bar.
    /// </summary>
    /// <param name="name">Filename without extension, shown as the label.</param>
    /// <param name="fullPath">Full file-system path, shown as a tooltip.</param>
    internal void SetDatabaseName(string name, string fullPath = "")
    {
        DatabaseName = name;
        DatabasePath = fullPath;
    }

    /// <summary>
    /// Populate the recent databases list from AppSettings.
    /// Call this after the VM is created and the main window is available.
    /// </summary>
    public void LoadRecentDatabases()
    {
#if !BROWSER
        RecentDatabases.Clear();
        var settings = AppSettings.Current;
        foreach (var path in settings.RecentDatabases)
        {
            // No existence probe — File.Exists on a dead network share blocks the
            // UI thread for the full SMB redirector timeout per entry. Opening a
            // stale entry routes through deadline-bounded validation instead.
            var capturedPath = path;
            RecentDatabases.Add(new RecentDatabaseItem
            {
                Path = path,
                DisplayName = Path.GetFileName(path),
                OpenCommand = new AsyncRelayCommand(() => OpenRecentDatabase(capturedPath))
            });
        }
#endif
    }

    public MainWindowViewModel(
        IServiceProvider services,
        SemesterContext semesterContext,
        SectionListViewModel sectionListVm,
        MeetingListViewModel meetingListVm,
        ScheduleGridViewModel scheduleGridVm,
        WorkloadPanelViewModel workloadPanelVm,
        WriteLockService lockService,
        AppNotificationService notificationService,
        TourRunner tourRunner,
        FocusViewModel focusVm,
        AccessTabViewModel accessTabVm,
        AccessWatchToggler watchToggler,
        AccessSetupService setupService)
    {
        _services             = services;
        SemesterContext       = semesterContext;
        SectionListVm         = sectionListVm;
        MeetingListVm         = meetingListVm;
        _scheduleGridVm       = scheduleGridVm;
        WorkloadPanelVm       = workloadPanelVm;
        _lockService          = lockService;
        _notificationService  = notificationService;
        _tourRunner           = tourRunner;
        FocusVm               = focusVm;
        AccessTabVm           = accessTabVm;

        // The unsaved indicator follows the undo history, which also knows when undo has cleared everything.
        _history = services.GetService(typeof(SectionHistory)) as SectionHistory;
        if (_history is not null)
        {
            _history.Changed += OnHistoryChanged;
            OnHistoryChanged();
            if (services.GetService(typeof(SectionStore)) is SectionStore store)
                UndoBar = new UndoBarViewModel(_history, store);
        }

        // The eyes in the Tags popup save through the shared toggler; "Add a watch" opens that popup with its note.
        scheduleGridVm.Filter.WatchToggler = watchToggler;
        scheduleGridVm.Filter.SetupService = setupService;
        // The access setup wizard opens as a flyout page: from the Access tab, from a first eye, and after a type is marked.
        setupService.SetupWizardRequested += then => OpenAccessSetupWizard(null, then);
        setupService.NewTypeWizardRequested += typeId => OpenAccessSetupWizard(typeId, null);
        accessTabVm.AddWatchRequested += () => _scheduleGridVm.Filter.OpenTagsForWatch();
        // A shares line's "Add to view": the other watches' sections show beside the open watch's.
        accessTabVm.ShowTagsRequested += ids => _scheduleGridVm.Filter.ShowSectionsWithTags(ids);
        // A section card's right-click "Show sections with the same tags", as on the grid's section menu.
        sectionListVm.ShowTagsRequested += ids => _scheduleGridVm.Filter.ShowSectionsWithTags(ids);
        // Check all courses: a quiet finding about a course opens the Courses flyout on that course.
        accessTabVm.OpenCoursesRequested += courseId =>
        {
            NavigateToCourses();
            if (FlyoutPage is CourseListViewModel courses) courses.SelectCourse(courseId);
        };
        accessTabVm.PropertyChanged += (_, e) =>
        { if (e.PropertyName == nameof(AccessTabViewModel.NeedsALook)) OnPropertyChanged(nameof(ShowAccessDot)); };
        if (accessTabVm.Route is { } route)
            route.PropertyChanged += (_, e) =>
            { if (e.PropertyName == nameof(GridView.GuidanceRouteViewModel.IsActive)) OnRouteOnOrOff(route); };
        TourOverlayVm         = new TourOverlayViewModel(tourRunner);

        // Wire the Room Availability Browser ghost block callback
        sectionListVm._setGhostBlocks = ghosts => _scheduleGridVm.SetGhostBlocks(ghosts);
        meetingListVm._setGhostBlocks = ghosts => _scheduleGridVm.SetGhostBlocks(ghosts);

        // Re-raise IsAnyPanelEditing when either child editor opens or closes.
        sectionListVm.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName != nameof(SectionListViewModel.IsEditing)) return;
            OnPropertyChanged(nameof(IsAnyPanelEditing));
            RefreshImportSectionsAvailability();   // an open section editor blocks Import Sections
        };
        meetingListVm.PropertyChanged += (_, e) =>
        { if (e.PropertyName == nameof(MeetingListViewModel.IsEditing)) OnPropertyChanged(nameof(IsAnyPanelEditing)); };

        // Import Sections is unavailable while several semesters (or none) are shown.
        semesterContext.PropertyChanged += (_, e) =>
        { if (e.PropertyName == nameof(SemesterContext.SelectedSemesters)) RefreshImportSectionsAvailability(); };

        // React to lock state changes (e.g., writer released the lock while we are
        // in read-only mode) so the banner updates automatically.
        _lockService.LockStateChanged += OnLockStateChanged;

        // Re-raise notification properties when the current notification changes.
        _notificationService.NotificationChanged += OnNotificationChanged;

        // Build the More-menu VM eagerly and wire up cross-VM callbacks. Held for the
        // lifetime of the main window; content pane is resolved on demand.
        MoreMenuVm = new MoreMenuViewModel(_services);
        MoreMenuVm.TitleChangeRequested += OnMoreMenuTitleChangeRequested;
#if !BROWSER
        MoreMenuVm.ConfigurationRestoreCallback = RestoreFromBackupAsync;
#endif
    }

    /// <summary>
    /// Hosts the "More…" flyout that appears when the top menu bar overflows.
    /// Populated by the top-bar codebehind via <see cref="MoreMenuViewModel.SetHiddenKeys"/>.
    /// </summary>
    public MoreMenuViewModel MoreMenuVm { get; }

    /// <summary>
    /// True while the More flyout is open. Drives the "More…" button's active-state
    /// highlight in the top bar via <c>Classes.active</c>. Updated from
    /// <see cref="OnFlyoutPageChanged"/>.
    /// </summary>
    [ObservableProperty]
    private bool _isMoreOpen;

    /// <summary>
    /// Opens the More flyout by pushing <see cref="MoreMenuVm"/> into <see cref="FlyoutPage"/>.
    /// The top-bar codebehind will already have called <see cref="MoreMenuViewModel.SetHiddenKeys"/>
    /// in response to the panel's HiddenOverflowItemsChanged event.
    /// </summary>
    [RelayCommand]
    private void OpenMoreMenu()
    {
        FlyoutPage = MoreMenuVm;
        FlyoutTitle = "More";
    }

    /// <summary>
    /// Receives title-change requests from <see cref="MoreMenuVm"/> — e.g. when the user
    /// picks a rail entry the title becomes "More › &lt;entry&gt;".
    /// </summary>
    private void OnMoreMenuTitleChangeRequested(string title)
    {
        if (IsMoreOpen) FlyoutTitle = title;
    }

    /// <summary>
    /// Called on the UI thread when the lock state changes. Re-raises all lock-derived
    /// properties so the banner and control containers update via data binding.
    /// When the write lock becomes available, resets the dismiss flag so the banner
    /// reappears with the "take over" prompt.
    /// </summary>
    private void OnLockStateChanged()
    {
        if (_lockService.WriteLockBecameAvailable)
            _lockBannerDismissed = false;

        OnPropertyChanged(nameof(IsWriteEnabled));
        RefreshImportSectionsAvailability();
        OnPropertyChanged(nameof(ShowLockBanner));
        OnPropertyChanged(nameof(ShowReaderModeIndicator));
        OnPropertyChanged(nameof(LockStatusMessage));
        OnPropertyChanged(nameof(ShowWriteLockAvailablePrompt));
        OnPropertyChanged(nameof(HasLockWriteItDetail));
    }

    /// <summary>
    /// Called on the UI thread when the notification queue changes. Re-raises all
    /// notification-derived properties so the banner updates via data binding.
    /// </summary>
    private void OnNotificationChanged(object? sender, EventArgs e)
    {
        OnPropertyChanged(nameof(HasNotification));
        OnPropertyChanged(nameof(NotificationMessage));
        OnPropertyChanged(nameof(NotificationIsInfo));
        OnPropertyChanged(nameof(NotificationIsWarning));
        OnPropertyChanged(nameof(NotificationIsError));
        OnPropertyChanged(nameof(NotificationIsDismissable));
        OnPropertyChanged(nameof(NotificationHasLink));
        OnPropertyChanged(nameof(NotificationLinkText));
        OnPropertyChanged(nameof(NotificationLinkUrl));
    }

    /// <summary>
    /// Switches from read-only mode to write mode by delegating to
    /// <see cref="MainWindow.SwitchDatabaseAsync"/>, which handles the full
    /// release → checkout → re-initialize cycle.
    /// Called when the user clicks "Switch to edit mode" after the polling timer
    /// signals the lock is free.
    /// </summary>
    /// <remarks>
    /// Previously this method called <see cref="CheckoutService.CheckoutAsync"/> directly
    /// and then passed <c>WorkingPath</c> (D') to <c>SwitchDatabaseAsync</c>.
    /// That caused a double-checkout: SwitchDatabaseAsync released and deleted D', then
    /// re-ran checkout on the now-missing path, creating an empty database.
    /// The fix is to pass the canonical source path D and let SwitchDatabaseAsync own
    /// the entire checkout sequence via <c>RunCheckoutAsync</c>.
    /// </remarks>
#if !BROWSER
    [RelayCommand]
    private async Task AcquireWriteLock()
    {
        if (MainWindowReference is null) return;

        var sourcePath = App.Checkout.SourcePath;
        if (string.IsNullOrEmpty(sourcePath))
            sourcePath = AppSettings.Current.DatabasePath;
        if (sourcePath is null) return;

        await MainWindowReference.SwitchDatabaseAsync(sourcePath);
    }

    /// <summary>
    /// Opens the Microsoft Store's Downloads and updates page (<see cref="MinimumVersionToWrite.StoreUri"/>),
    /// where the user clicks "Get updates" to install the update the version-gated read-only
    /// banner asks for. Bound to the banner's "Open Microsoft Store"
    /// button (visible via <see cref="ShowOpenStoreButton"/>). A failure to launch the Store is
    /// logged and otherwise ignored — the banner text already tells the user how to update.
    /// </summary>
    [RelayCommand]
    private void OpenMicrosoftStore()
    {
        try
        {
            PlatformProcess.OpenUri(MinimumVersionToWrite.StoreUri);
        }
        catch (Exception ex)
        {
            App.Logger.LogInfo($"MainWindowViewModel: could not open the Microsoft Store: {ex.Message}");
        }
    }

    /// <summary>
    /// Shows a dialog with technical details about the lock-file write failure, aimed at IT support.
    /// Matches the "Details for IT" UX used by <see cref="DatabaseFolderNotWritableException"/> on the
    /// database-open path, so both CFA-blocked scenarios present a consistent experience.
    /// </summary>
    [RelayCommand]
    private async Task ShowLockWriteDetails()
    {
        if (MainWindowReference is null || _lockService.LockWriteItDetail is null) return;
        await MainWindowReference.ShowItDetailAsync(
            "Technical Details (for IT)", _lockService.LockWriteItDetail);
    }

    /// <summary>
    /// True when the session should refresh by re-copying D to D'': it is a read-only (snapshot) session. Decided by
    /// the checkout <see cref="CheckoutService.Mode"/> alone. <see cref="CheckoutService.IsReadOnlyMode"/> is not
    /// needed here: <c>RefreshReadOnlySnapshotAsync</c> checks it itself. (Every checkout clears it, including a switch from reader
    /// to writer.)
    /// </summary>
    /// <param name="mode">The current <see cref="CheckoutService.Mode"/>.</param>
    /// <returns>True for <see cref="CheckoutMode.ReadOnly"/>.</returns>
    internal static bool RefreshesReadOnlySnapshot(CheckoutMode mode) => mode == CheckoutMode.ReadOnly;
#endif

#if !BROWSER
    /// <summary>
    /// Re-copies D to D'' for a read-only session and works out what happened. Gathers
    /// the facts and hands them to <see cref="RefreshPrompt.FailureLine"/>, which picks the one line to show.
    ///
    /// <para><b>How "the connection was lost" is known.</b> The service calls <c>BeforeOverwrite</c> (here: close the
    /// connection to D'') just before it swaps the file and <c>AfterOverwrite</c> (here: reopen it) just after, whatever
    /// happened to the swap, retrying the reopen (3 attempts). The outcome it returns says it all:
    /// <see cref="RefreshOutcome.ConnectionLost"/> means every reopen attempt failed.</para>
    ///
    /// <para>A failure is logged with <c>LogInfo</c> (type and message of any exception), never <c>LogError</c>, so no
    /// red log-text banner appears next to the plain line this method's caller shows.</para>
    /// </summary>
    /// <returns>The line for the yellow save-error row when the refresh failed, or null when it worked.</returns>
    private async Task<string?> RefreshReadOnlySnapshotAsync()
    {
        var dbContext = _services.GetRequiredService<IDatabaseContext>() as DatabaseContext;

        RefreshOutcome? outcome = null;
        var threw = false;

        try
        {
            async Task BeforeOverwrite()
            {
                await Task.CompletedTask;
                dbContext?.CloseConnection();
            }

            async Task AfterOverwrite()
            {
                await Task.CompletedTask;
                dbContext?.ReinitializeConnection(App.Checkout.WorkingPath, readOnly: true);
            }

            outcome = await App.Checkout.RefreshReadOnlySnapshotAsync(BeforeOverwrite, AfterOverwrite);
        }
        catch (Exception ex)
        {
            threw = true;
            App.Logger.LogInfo($"MainWindowViewModel: refresh threw ({ex.GetType().Name}: {ex.Message})");
        }

        var line = RefreshPrompt.FailureLine(outcome, threw, _lastRefreshedAt);
        App.Logger.LogInfo(
            $"MainWindowViewModel: refresh {(line is null ? "worked" : "failed")} " +
            $"(outcome: {outcome?.ToString() ?? "none"}).");

        // The two refresh failures the developers count, once per run each (the "anything else" line is
        // not reported). Fully qualified: this file is also built for the browser, which has no TermPoint.Exceptions.
        if (!threw && outcome == RefreshOutcome.ConnectionLost)
            HandledEventReporter.Report(TermPoint.Exceptions.HandledEvent.RefreshConnectionLost, App.Logger);
        else if (!threw && outcome == RefreshOutcome.SourceUnavailable)
            HandledEventReporter.Report(TermPoint.Exceptions.HandledEvent.RefreshNotResponding, App.Logger);

        // A refresh that works after failed ones is reported as a recovery. Fresh tracker per session.
        try
        {
            var session = App.Checkout.SessionId;
            if (session != _refreshStreakSessionId)
            {
                _refreshStreak          = new FailureStreakTracker();
                _refreshStreakSessionId = session;
            }
        }
        catch (Exception)
        {
            // Reporting must never turn a refresh into a failure; keep the current tracker.
        }
        TrackRefreshOutcome(_refreshStreak, App.Logger, line, threw, outcome, System.Diagnostics.Stopwatch.GetTimestamp());
        return line;
    }

    /// <summary>
    /// Field reporting: feeds a refresh's result to <paramref name="tracker"/> and reports a
    /// recovery. A failed refresh (<paramref name="line"/> is not null) is one more failure of kind
    /// <paramref name="outcome"/> (or <c>Threw</c>). A refresh that worked closes an open spell: breadcrumb
    /// <c>Refresh: Recovered</c> every time and <see cref="TermPoint.Exceptions.HandledEvent.RefreshRecovered"/>
    /// (informational, at most 3 per run) with only numbers and kind names. Never throws, awaits nothing, and changes
    /// nothing about the refresh. Static so a test can drive it without a window.
    /// </summary>
    /// <param name="tracker">The reader's failure-streak tracker.</param>
    /// <param name="logger">The logger that receives the breadcrumb and the report.</param>
    /// <param name="line">The failure line from <see cref="RefreshPrompt.FailureLine"/>, or null when the refresh worked.</param>
    /// <param name="threw">True when the refresh threw.</param>
    /// <param name="outcome">What the refresh returned, or null when it threw.</param>
    /// <param name="timestamp">A <see cref="System.Diagnostics.Stopwatch.GetTimestamp"/> value for now.</param>
    internal static void TrackRefreshOutcome(
        FailureStreakTracker tracker, IAppLogger logger, string? line, bool threw, RefreshOutcome? outcome, long timestamp)
    {
        try
        {
            if (line is not null)
            {
                tracker.RecordFailure(threw ? "Threw" : outcome?.ToString() ?? "Other", timestamp);
                return;
            }

            if (tracker.RecordSuccess(timestamp) is not { } spell)
                return;

            var metadata = new Dictionary<string, string>
            {
                ["failedAttempts"] = spell.FailedAttempts.ToString(),
                ["failedSeconds"]  = spell.FailedSeconds.ToString(),
                ["firstKind"]      = spell.FirstKind,
                ["lastKind"]       = spell.LastKind,
                ["spellInRun"]     = spell.SpellInRun.ToString(),
            };
            logger.LogBreadcrumb("Refresh: Recovered", new Dictionary<string, string>(metadata));
            HandledEventReporter.Report(TermPoint.Exceptions.HandledEvent.RefreshRecovered, logger, metadata,
                maxPerRun: 3, informational: true);
        }
        catch (Exception)
        {
            // Reporting must never turn a refresh into a failure or a crash.
        }
    }

    /// <summary>
    /// Puts a refresh-failure line in the yellow save-error row (sticky: a read-only session never saves, so the row
    /// is free) and remembers its text so only a later refresh that works clears it. Internal only so tests can
    /// exercise the bookkeeping without a window.
    /// </summary>
    /// <param name="line">The line from <see cref="RefreshPrompt.FailureLine"/>.</param>
    internal void ShowRefreshFailure(string line)
    {
        SetSaveError(line, autoDismiss: false);
        _refreshErrorText = line;
    }

    /// <summary>
    /// Clears the refresh-failure line after a refresh that worked, but only while the row still shows exactly that
    /// line: another kind of notice that has replaced it is never cleared by a refresh. Internal only so tests can
    /// exercise the bookkeeping without a window.
    /// </summary>
    internal void ClearRefreshFailure()
    {
        if (_refreshErrorText is not null && SaveErrorMessage == _refreshErrorText)
            ClearSaveError();
        _refreshErrorText = null;
    }
#endif

    /// <summary>
    /// Reloads all section data from the database. In read-only snapshot mode, first refreshes D'' from D,
    /// then reloads the UI from the updated snapshot. In write mode, just reloads from the current D'.
    /// Triggers a full <see cref="SectionStore"/> reload, which cascades to the schedule grid, section list,
    /// and workload panel via their <c>SectionsChanged</c> subscriptions.
    ///
    /// <para><b>A failed refresh</b> (the location did not respond, the swap failed, the connection was lost, an
    /// exception) shows ONE plain line in the yellow save-error row (<see cref="RefreshPrompt.FailureLine"/>) and
    /// stops there: the section list is NOT reloaded and <see cref="_lastRefreshedAt"/> (so the tooltip) is NOT
    /// changed, so what is on screen is still exactly what the line says it is. The next refresh that works clears
    /// the line (only its own line, never another notice).</para>
    /// </summary>
    [RelayCommand]
    private async Task RefreshData()
    {
#if !BROWSER
        // If in read-only snapshot mode, re-copy D → D'' to fetch latest data (decided by Mode — see the helper).
        if (RefreshesReadOnlySnapshot(App.Checkout.Mode))
        {
            var failure = await RefreshReadOnlySnapshotAsync();
            if (failure is not null)
            {
                ShowRefreshFailure(failure);
                return;   // no list reload, no new "last refreshed" time
            }
        }
#else
        await Task.CompletedTask;
#endif

        SectionListVm.ReloadFromDatabase();
        _lastRefreshedAt = DateTime.Now;
#if !BROWSER
        ClearRefreshFailure();
#endif
        OnPropertyChanged(nameof(RefreshButtonTooltip));
    }

    partial void OnFlyoutPageChanged(object? oldValue, object? newValue)
    {
        // MoreMenuVm is a long-lived singleton — never dispose it when the flyout closes.
        if (oldValue is not null && !ReferenceEquals(oldValue, MoreMenuVm))
            (oldValue as IDisposable)?.Dispose();

        IsMoreOpen = ReferenceEquals(newValue, MoreMenuVm);

        // These flyouts add, rename and delete the things the grid's filter lists and tiles
        // are built from, but save straight to the repositories without telling the grid. Reloading on close
        // brings the filter lists and tile names up to date (ticks survive; the rebuild matches by ID).
        if (EditsGridLookups(oldValue))
            _scheduleGridVm.Reload();
    }

    /// <summary>
    /// Tells whether a flyout page edits data the schedule grid reads as lookups (rooms, campuses, subjects,
    /// courses, instructors, scheduling environment values), so the grid must reload when the page closes.
    /// </summary>
    /// <param name="page">The flyout page that is closing, or null.</param>
    /// <returns>True for the Courses, Instructors and Scheduling Environment flyouts; false otherwise.</returns>
    private static bool EditsGridLookups(object? page) =>
        page is CourseListViewModel or InstructorListViewModel or SchedulingEnvironmentViewModel;

    /// <summary>
    /// Handles the Escape key for flyouts. If the current flyout page has an active inline
    /// editor, that editor is dismissed first — the flyout stays open. Only when no editor
    /// is active does a subsequent Escape close the flyout itself. This gives Escape a natural
    /// "inner then outer" feel without relying on Avalonia routed-event phase ordering.
    /// </summary>
    [RelayCommand]
    private void CloseFlyout()
    {
        if (FlyoutPage is IDismissableEditor editor && editor.DismissActiveEditor())
            return;

        FlyoutPage = null;
    }

    private void OpenFlyout<TViewModel>(string title) where TViewModel : ViewModelBase
    {
        try
        {
            FlyoutPage = _services.GetRequiredService<TViewModel>();
            FlyoutTitle = title;
        }
        catch (Exception ex)
        {
            FlyoutPage = new ErrorViewModel($"Failed to open {title}: {ex.Message}\n\n{ex}");
            FlyoutTitle = title;
        }
    }

    /// <summary>
    /// Opens the access setup wizard as the flyout page. Cancel, Skip and a finished save close it. Replaces any
    /// flyout page that was open (Scheduling Environment, when a type was just marked). In new-type mode closing goes
    /// back to Scheduling Environment (Section Type is its first page), so the user can mark more types.
    /// </summary>
    /// <param name="newTypeId">The section type just marked as a component (new-type mode), or null for the setup.</param>
    /// <param name="then">Work to run after the setup has saved (the watch that was waiting), or null.</param>
    private void OpenAccessSetupWizard(string? newTypeId, Action? then)
    {
        try
        {
            FlyoutPage = new AccessSetupWizardViewModel(
                _services.GetRequiredService<AccessSetupService>(),
                _services.GetRequiredService<ISchedulingEnvironmentRepository>(),
                _services.GetRequiredService<ICourseRepository>(),
                _services.GetRequiredService<ISectionRepository>(),
                close: newTypeId is null ? () => FlyoutPage = null : NavigateToSchedulingEnvironment,
                onFinished: then, newTypeId: newTypeId);
            FlyoutTitle = AccessText.WizardFlyoutTitle;
        }
        catch (Exception ex)
        {
            FlyoutPage = new ErrorViewModel($"Failed to open {AccessText.WizardFlyoutTitle}: {ex.Message}\n\n{ex}");
            FlyoutTitle = AccessText.WizardFlyoutTitle;
        }
    }

    [RelayCommand]
    private void NavigateToCourses() => OpenFlyout<CourseListViewModel>("Courses");

    [RelayCommand]
    private void NavigateToInstructors() => OpenFlyout<InstructorListViewModel>("Instructors");

    [RelayCommand]
    private void NavigateToAcademicYears() => OpenFlyout<AcademicYearListViewModel>("Academic Years");

    [RelayCommand]
    private void NavigateToCopySemester()
    {
        var vm = _services.GetRequiredService<CopySemesterViewModel>();
        vm.NavigateToAcademicYears = NavigateToAcademicYears;
        FlyoutPage = vm;
        FlyoutTitle = "Copy Semester";
    }

    [RelayCommand]
    private void NavigateToEmptySemester() => OpenFlyout<EmptySemesterViewModel>("Empty Semester");

    /// <summary>
    /// Why Files, Import Sections… is unavailable right now (read-only, no semester shown, several shown, or a
    /// section open for editing), or null when it is available. The menu item shows it as its tooltip while
    /// disabled. The rule is <see cref="ImportAvailability"/>, the same one the flyout's Import button uses.
    /// Re-raised whenever <see cref="IsWriteEnabled"/>, the shown semesters or <c>SectionListVm.IsEditing</c> change.
    /// </summary>
    public string? ImportSectionsUnavailableReason => ImportAvailability.WhyUnavailable(
        IsWriteEnabled, SemesterContext.SelectedSemesters.Count, SectionListVm.IsEditing);

    /// <summary>
    /// True when the platform has file dialogs (never in the browser demo). The Files menu binds the visibility of
    /// desktop-only items such as Import Sections… to it, as <see cref="Management.SharingViewModel"/> does.
    /// </summary>
    public bool SupportsFileDialogs => PlatformCapabilities.SupportsFileDialogs;

    /// <summary>
    /// True when <see cref="NavigateToImportSectionsCommand"/> may run: the platform has file dialogs (never in
    /// the browser demo) and <see cref="ImportSectionsUnavailableReason"/> is null.
    /// </summary>
    private bool CanNavigateToImportSections() =>
        PlatformCapabilities.SupportsFileDialogs && ImportSectionsUnavailableReason is null;

    /// <summary>
    /// Opens the Import Sections flyout (Files, Import Sections…). Desktop only: in the browser build the
    /// command exists so the menu can bind to it, but it is never executable.
    /// </summary>
    [RelayCommand(CanExecute = nameof(CanNavigateToImportSections))]
    private void NavigateToImportSections()
    {
#if !BROWSER
        OpenFlyout<ImportSectionsViewModel>("Import Sections");
#endif
    }

    /// <summary>
    /// Re-evaluates <see cref="ImportSectionsUnavailableReason"/> and the command's enabled state. Called
    /// whenever write access, the shown semesters or section editing changes.
    /// </summary>
    private void RefreshImportSectionsAvailability()
    {
        OnPropertyChanged(nameof(ImportSectionsUnavailableReason));
        NavigateToImportSectionsCommand.NotifyCanExecuteChanged();
    }

    [RelayCommand]
    private void NavigateToSchedulingEnvironment() => OpenFlyout<SchedulingEnvironmentViewModel>("Scheduling Environment");

    /// <summary>
    /// Opens the Configuration flyout hub and wires the Save &amp; Backup restore callback
    /// so <see cref="SaveAndBackupViewModel"/> can trigger a database restore without knowing
    /// anything about the view layer.
    /// </summary>
    [RelayCommand]
    private void NavigateToConfiguration()
    {
        var vm = _services.GetRequiredService<ConfigurationViewModel>();
#if !BROWSER
        vm.SaveAndBackupVm.RestoreCallback = RestoreFromBackupAsync;
#endif
        FlyoutPage  = vm;
        FlyoutTitle = "Configuration";
    }

    [RelayCommand]
    private void NavigateToExportHub() => OpenFlyout<ExportHubViewModel>("Reports");

    [RelayCommand]
    private void NavigateToSharing() => OpenFlyout<SharingViewModel>("Sharing");

    [RelayCommand]
    private void NavigateToWorkflows() => OpenFlyout<WorkflowsViewModel>("Workflows");

    [RelayCommand]
    private void NavigateToHelp() => OpenFlyout<HelpViewModel>("Help");

#if !BROWSER
    /// <summary>
    /// Restores <paramref name="backupDbPath"/> over the open database. Wired to the Save &amp; Backup
    /// flyout's Restore buttons (and the Configuration shortcut in the More menu) after the user has
    /// confirmed. This is only a forward: the work is window-lifecycle work — it saves the user's changes
    /// first, runs the shared safe restore (<see cref="DatabaseRestore"/>) under a wait dialog, and on
    /// success closes and restarts the application — so it lives in
    /// <see cref="MainWindow.RestoreFromBackupAsync"/>, like <see cref="MainWindow.SwitchDatabaseAsync"/>.
    /// A failed restore leaves the database unchanged, tells the user, and the session simply continues.
    /// </summary>
    /// <param name="backupDbPath">Full path of the backup .db file to restore.</param>
    private Task RestoreFromBackupAsync(string backupDbPath)
        => MainWindowReference?.RestoreFromBackupAsync(backupDbPath) ?? Task.CompletedTask;
#endif

    // ── Dev Tools ─────────────────────────────────────────────────────────
    // Toggled by Ctrl+Shift+D (see MainWindow.axaml.cs). Session-only, not persisted.

    [ObservableProperty] private bool _isDevToolsVisible;

    /// <summary>
    /// True in Debug builds. Shows the Dev Tools "Debug View..." item, whose panel only has content in Debug builds.
    /// </summary>
    public bool IsDebugBuild =>
#if DEBUG
        true;
#else
        false;
#endif

#if !BROWSER
    /// <summary>Opens the Debug panel (the ThrowOnError switch). Debug builds only show the menu item.</summary>
    [RelayCommand]
    private void OpenDebug() => OpenFlyout<DebugTestDataViewModel>("Debug");

    /// <summary>
    /// Opens the Support panel: save logs as a zip to attach to an email, and show the Support ID that matches
    /// BugSnag reports to this computer. Reached only through Dev Tools (Ctrl+Shift+D), which the developer tells a
    /// user about when they ask for help.
    /// </summary>
    [RelayCommand]
    private void OpenSupport() => OpenFlyout<SupportViewModel>("Support");
#endif

#if !BROWSER
    // ── File menu commands ────────────────────────────────────────────────────

    [RelayCommand]
    private async Task OpenDatabase()
    {
        if (MainWindowReference is null) return;

        // Yield so the menu popup closes and disposes BEFORE the native picker runs.
        // The picker poisons the Avalonia 12 compositor; if the popup is already gone,
        // its dispose can't deadlock (WinUiCompositedWindow.Dispose vs compositor thread).
        await Task.Yield();

        var files = await MainWindowReference.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title         = "Open existing database file",
            AllowMultiple = false,
            FileTypeFilter = new[]
            {
                new FilePickerFileType("TermPoint Database") { Patterns = new[] { "*.db", "*.sqlite", "*.sqlite3" } },
                new FilePickerFileType("All Files")          { Patterns = new[] { "*" } }
            }
        });

        var path = files.Count > 0 ? files[0].TryGetLocalPath() : null;
        if (!string.IsNullOrEmpty(path))
            await MainWindowReference.SwitchDatabaseAsync(path);
    }

    [RelayCommand]
    private void NewDatabase()
    {
        if (MainWindowReference is null) return;

        var vm = _services.GetRequiredService<NewDatabaseViewModel>();

        vm.PickFolderAsync = async title =>
        {
            var result = await MainWindowReference.StorageProvider.OpenFolderPickerAsync(
                new FolderPickerOpenOptions
                {
                    Title       = title,
                    AllowMultiple = false
                });
            return result.Count > 0 ? result[0].TryGetLocalPath() : null;
        };

        // File → New is the ONLY caller allowed to create a missing database file; every other
        // SwitchDatabaseAsync caller (Open, Recent…, Switch to edit mode, post-wizard) leaves
        // createIfMissing at its default of false, so a moved/deleted file is reported, not recreated.
        vm.SwitchDatabaseAsync = path => MainWindowReference.SwitchDatabaseAsync(path, createIfMissing: true);

        FlyoutPage  = vm;
        FlyoutTitle = "New Database";
    }

    [RelayCommand]
    private async Task OpenRecentDatabase(string? databasePath)
    {
        if (databasePath is null || MainWindowReference is null) return;
        await MainWindowReference.SwitchDatabaseAsync(databasePath);
    }

    /// <summary>
    /// Exports the schedule grid as a PNG image. Prompts the user for a save location.
    /// Wired to the Files › Print… menu item.
    /// </summary>
    [RelayCommand]
    private async Task PrintSchedule()
    {
        var window = MainWindowReference;
        if (window is null) return;

        try
        {
            var settings = AppSettings.Current;

            // Reachability-gated so a last-used folder on a dead share can't stall the
            // UI thread before the picker opens (TryGetReachableStartFolderAsync).
            var suggestedFolder = await window.StorageProvider
                .TryGetReachableStartFolderAsync(Path.GetDirectoryName(settings.LastExportPath));

            var file = await window.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
            {
                Title = "Print Schedule to PNG",
                SuggestedFileName = "schedule.png",
                DefaultExtension = "png",
                SuggestedStartLocation = suggestedFolder,
                FileTypeChoices = new[]
                {
                    new FilePickerFileType("PNG Image") { Patterns = new[] { "*.png" } }
                }
            });

            if (file is null) return;

            // Same as Export > Print Schedule: render on the UI thread, write under the network deadline.
            var png = window.ScheduleGridViewInstance?.ExportToPngBytes();
            if (png is null) return;

            var result = await ExportFileWriter.WriteAsync(file, png);
            if (!result.Succeeded)
            {
                // This menu item has no status line, so the one plain message goes to the notification banner.
                App.Logger.NotifyUser(result.Message!);
                return;
            }

            settings.LastExportPath = file.Path.LocalPath;
            settings.Save();
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"PrintSchedule error: {ex.Message}");
        }
    }

    [RelayCommand]
    private void Exit() => MainWindowReference?.Close();
#endif
}
