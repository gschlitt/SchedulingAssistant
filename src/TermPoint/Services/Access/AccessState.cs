using TermPoint.Services.Access.Guidance;
using TermPoint.Data.Repositories;
using TermPoint.Models;
using TermPoint.ViewModels.Management;

namespace TermPoint.Services.Access;

/// <summary>
/// The one registered Access service (decision D29: the engine stays pure and static). Holds, for every loaded
/// semester, the engine's inputs and the results of every watched tag (its analysis and its conflict marks), and
/// answers the grid and, later, the Access tab. Each semester is analysed on its own (Q43), over the whole
/// semester and not just what the grid shows (rule 29).
///
/// <para><b>Lazy.</b> Nothing is computed when something changes: <see cref="SectionStore.SectionsChanged"/>,
/// <see cref="GridChangeNotifier.GridContentChanged"/> and <see cref="Invalidate"/> only mark the state stale and
/// raise <see cref="Changed"/>. <see cref="Current"/> recomputes when stale, so a burst of changes costs one
/// recompute, and only when somebody asks. The suggestion query
/// (<see cref="ISectionRepository.GetSectionTypeIdsByCourse"/>) runs once per recompute.</para>
///
/// <para><b>Event order.</b> <c>ScheduleGridViewModel</c> takes this class as a constructor dependency, so DI builds it
/// first and its stale-marking handlers run before the grid's reload handlers (the same pattern as
/// <see cref="FocusService"/>). Without that, the grid would read a snapshot of the previous load.</para>
///
/// <para><b>Database switches and reader refreshes.</b> A database switch builds a new service provider, so a new
/// instance: it can never serve another database's results. A writer's save and a reader's Refresh both end in
/// <see cref="SectionStore.Reload"/>, which raises <c>SectionsChanged</c>. Edits to tags, courses or section types
/// reach the grid through <c>GridContentChanged</c> or a section reload, so they mark the state stale too. Anything
/// that changes what the engine reads without either event must call <see cref="Invalidate"/>.</para>
///
/// <para><b>Change since the starting point</b> (design revision <c>designs/1.2.5/access-reporting-by-change.md</c>).
/// Every recompute compares each watch with its starting point (<see cref="AccessChanges.Compare(string, Analysis, Analysis)"/>)
/// and keeps the changed ones for <see cref="ChangesSinceStart"/>: the net change, so undo, redo and an edit that puts
/// back what another took away just recompute it. The starting point is held in memory only, per semester and watch:
/// the first results of this instance (the database as opened, switched to or taken over, each of which builds new
/// services; results are lazy, but the grid and the tab ask for them on every <see cref="Changed"/>), the results after a save (<see cref="ISaveSignals.SaveCompleted"/>), and the first reload after the
/// connection is reopened (a reader's refresh, a demotion: <see cref="TermPoint.Data.ISectionChangeLog.Reset"/>). A
/// semester newly loaded and a watch newly watched start where they are; a watch whose Multi-campus box changed, or
/// whose courses' components changed (<see cref="InvalidateAfterComponentsChange"/>), starts again. The comparison
/// forces both points' analyses (the starting point's are already forced; about 25 ms for a large database).</para>
///
/// <para>Runs on the UI thread; not thread-safe. Lives as long as the services of one database: the container disposes
/// it with them (<see cref="Dispose"/>), because the save signals outlive that container.</para>
/// </summary>
public sealed class AccessState : IDisposable
{
    private readonly SectionStore _sectionStore;
    private readonly GridChangeNotifier _changeNotifier;
    private readonly ISectionRepository _sectionRepo;
    private readonly ICourseRepository _courseRepo;
    private readonly ISchedulingEnvironmentRepository _envRepo;
    private readonly IAccessChecksSetupRepository _setupRepo;
    private readonly ISaveSignals? _saveSignals;
    private readonly TermPoint.Data.ISectionChangeLog? _changeLog;

    private AccessSnapshot _snapshot = AccessSnapshot.Empty;
    private bool _stale = true;

    // The starting point per semester and watch, and the changes since it (rebuilt with every snapshot).
    private readonly Dictionary<string, Dictionary<string, (WatchAccess Access, SemesterAccess From)>> _start = [];
    private readonly Dictionary<string, IReadOnlyList<WatchChange>> _changes = [];
    // A restart is pending: at the next recompute (a save), or at the next section reload (after a reopen).
    private bool _restartAtCompute;
    private bool _restartAtNextReload;
    // Courses whose components changed since the last recompute; their watches start again. Null when none did.
    private IReadOnlyList<string>? _restartCourses;

    /// <summary>Raised, after the state is marked stale, whenever what <see cref="Current"/> would answer may have changed.</summary>
    public event Action? Changed;

    /// <summary>The stored overage; null reads as 0.</summary>
    private readonly IAccessSeatSettingsRepository? _seatSettings;

    /// <summary>
    /// Raised on the UI thread when the
    /// figures of <see cref="HostedOf"/> for the current snapshot are ready.
    /// </summary>
    public event Action? SeatsChanged;

    // The snapshot the seat figures are being or were worked out for, and the figures, by (semester, tag).
    private AccessSnapshot? _seatedFor;
    private IReadOnlyDictionary<(string SemesterId, string TagId), WatchHosted> _seated =
        new Dictionary<(string SemesterId, string TagId), WatchHosted>();

    /// <summary>
    /// The most students a watch's sections can hold in a semester, goal or not, and the most with every linked watch at
    /// its minimum (<see cref="SeatCheck.MostHostedWithOthers"/>; Greg, 2026-12-21: the start of the watch's line). Worked out in the background once per snapshot,
    /// starting at the first call after a change, so this answers null until <see cref="SeatsChanged"/> is raised.
    /// </summary>
    /// <param name="semesterId">The semester.</param>
    /// <param name="tagId">The watched tag.</param>
    /// <returns>The figure, or null when not known (yet).</returns>
    public WatchHosted? HostedOf(string semesterId, string tagId)
    {
        var snapshot = Current;
        if (!ReferenceEquals(snapshot, _seatedFor)) StartSeated(snapshot);
        return _seated.TryGetValue((semesterId, tagId), out var seated) ? seated : null;
    }

    /// <summary>
    /// Every seat figure worked out, by the semester results it is for: a watch's starting point keeps its figure this
    /// way after the timetable has moved on. An entry goes with its semester results.
    /// </summary>
    private readonly System.Runtime.CompilerServices.ConditionalWeakTable<SemesterAccess, IReadOnlyDictionary<string, WatchHosted>> _hosted = [];

    /// <summary>Keeps the figures worked out for a snapshot in <see cref="_hosted"/>. UI thread.</summary>
    private void KeepHosted(AccessSnapshot snapshot, IReadOnlyDictionary<(string SemesterId, string TagId), WatchHosted> found)
    {
        foreach (var (semesterId, semester) in snapshot.Semesters)
            _hosted.AddOrUpdate(semester, found.Where(f => f.Key.SemesterId == semesterId).ToDictionary(f => f.Key.TagId, f => f.Value));
    }

    /// <summary>
    /// How many students a watch could seat at its starting point and can now, when that changed (Greg, 2026-12-27: it
    /// leads the blue line). No full slate counts as 0 students. Null when the number is the same or not known at either
    /// point (still being worked out, no limit), when the watch is Incomplete or too large now, and when the seat rules
    /// changed since: then the difference is not what the edits did.
    /// </summary>
    /// <param name="semesterId">The semester.</param>
    /// <param name="tagId">The watched tag.</param>
    /// <returns>The two numbers, or null.</returns>
    public (int Was, int Now)? StudentsChange(string semesterId, string tagId)
    {
        static int? Count(WatchHosted? h) => h switch
        {
            { Status: SeatStatus.NoFullSlate } => 0,
            { Status: SeatStatus.Counted, Unlimited: false } => h.Hosted,
            _ => null,
        };
        return SinceStart(semesterId, tagId) is var (was, _, now, _, _) && Count(was) is { } before && Count(now) is { } after && before != after
            ? (before, after) : null;
    }

    /// <summary>
    /// Without capacities, the share of its students a watch had room for at its starting point and has now, in percent, when
    /// that changed (Greg, 2026-12-29). Null as for <see cref="StudentsChange"/>, and when the watch's sections are not the
    /// same ones (<see cref="EvenRoom.Change"/>).
    /// </summary>
    /// <param name="semesterId">The semester.</param>
    /// <param name="tagId">The watched tag.</param>
    /// <returns>The two percentages, or null.</returns>
    public (int Was, int Now)? RoomChange(string semesterId, string tagId)
    {
        if (SinceStart(semesterId, tagId) is not var (was, before, now, after, watch)
            || EvenRoom.Change(was, before, now, after, watch) is not var (a, b)) return null;
        var change = (Was: EvenRoom.Percent(a), Now: EvenRoom.Percent(b));
        return change.Was == change.Now ? null : change;
    }

    /// <summary>A watch's seat figures at its starting point and now, each with its timetable; null when they are not both known or not comparable.</summary>
    private (WatchHosted Was, AccessInputs Before, WatchHosted Now, AccessInputs After, AccessWatch Watch)? SinceStart(string semesterId, string tagId)
    {
        if (HostedOf(semesterId, tagId) is not { } now
            || !Current.Semesters.TryGetValue(semesterId, out var semester)
            || semester.Watches.FirstOrDefault(w => w.Tag.Id == tagId) is not { } watch
            || watch.Analysis.IsIncomplete || watch.Analysis.Health == AccessHealth.TooLarge
            || !_start.TryGetValue(semesterId, out var start) || !start.TryGetValue(tagId, out var began)
            || began.From.Inputs.SeatRules != semester.Inputs.SeatRules
            || !_hosted.TryGetValue(began.From, out var figures)
            || figures.GetValueOrDefault(tagId) is not { } was)
            return null;
        return (was, began.From.Inputs, now, semester.Inputs, watch.Watch);
    }

    /// <summary>True when the seat figures of the current snapshot are still being worked out.</summary>
    public bool SeatsPending { get; private set; }

    /// <summary>
    /// Starts working out the seat figures of a snapshot on a worker thread; the earlier figures are dropped at once
    /// (an old figure must not show beside a changed timetable). The result is kept only if the snapshot is still
    /// current when it arrives, and is handed over on the UI thread. Off the UI thread (unit tests, whose runner's context
    /// runs posts on its own threads) it is worked out at once on the asking thread, with no event: a
    /// listener on a worker thread would race the one reading. Never throws: a failure is logged and leaves no figures.
    /// </summary>
    /// <param name="snapshot">The snapshot.</param>
    private void StartSeated(AccessSnapshot snapshot)
    {
        _seatedFor = snapshot;
        _seated = new Dictionary<(string SemesterId, string TagId), WatchHosted>();
        var sized = snapshot.Semesters.Values
            .Where(s => s.Watches.Count > 0)
            .Select(s => (s.SemesterId, s.Inputs, Watches: (IReadOnlyList<AccessWatch>)s.Watches.Select(w => w.Watch).ToList()))
            .ToList();
        SeatsPending = sized.Count > 0;
        if (sized.Count == 0) return;
        Dictionary<(string SemesterId, string TagId), WatchHosted> Work()
        {
            var found = new Dictionary<(string SemesterId, string TagId), WatchHosted>();
            foreach (var (semesterId, inputs, watches) in sized)
                foreach (var hosted in EvenRoom.Fill(inputs, watches, SeatCheck.MostHostedWithOthers(inputs, watches)))
                    found[(semesterId, hosted.WatchId)] = hosted;
            return found;
        }
        // Only the app's UI thread hands work back in order; a test runner's context runs posts on its own threads.
        var context = SynchronizationContext.Current as Avalonia.Threading.AvaloniaSynchronizationContext;
        if (context is null)
        {
            try { KeepHosted(snapshot, _seated = Work()); }
            catch (Exception ex) { App.Logger.LogError(ex, "AccessState.StartSeated"); }
            SeatsPending = false;
            return;
        }
        _ = Task.Run(() =>
        {
            try
            {
                var found = Work();
                context.Post(_ =>
                {
                    if (IsDisposed) return;
                    KeepHosted(snapshot, found);   // also when the timetable has moved on: it may be a starting point
                    if (!ReferenceEquals(_seatedFor, snapshot))
                    {
                        if (!SeatsPending) SeatsChanged?.Invoke();
                        return;
                    }
                    _seated = found;
                    SeatsPending = false;
                    SeatsChanged?.Invoke();
                }, null);
            }
            catch (Exception ex)
            {
                App.Logger.LogError(ex, "AccessState.StartSeated");
                context.Post(_ => { if (ReferenceEquals(_seatedFor, snapshot)) { SeatsPending = false; SeatsChanged?.Invoke(); } }, null);
            }
        });
    }

    /// <summary>
    /// Creates the service and subscribes to the store and the notifier. Nothing is read from the database until
    /// <see cref="Current"/> is first asked for.
    /// </summary>
    /// <param name="sectionStore">The loaded semesters' sections.</param>
    /// <param name="changeNotifier">Tells when grid content (tags, courses, commitments) changed.</param>
    /// <param name="sectionRepo">For the suggestion source.</param>
    /// <param name="courseRepo">For the courses.</param>
    /// <param name="envRepo">For the section types and the watched tags.</param>
    /// <param name="setupRepo">For the access-checks set-up flag.</param>
    /// <param name="saveSignals">The checkout service's save signals: a save is a new starting point. Null in the WASM demo (it never saves).</param>
    /// <param name="changeLog">The undo log, whose reset tells that the connection was reopened (refresh, demotion). Null when there is none.</param>
    /// <param name="seatSettings">The stored overage, for the seat check's caps; null reads as 0.</param>
    internal AccessState(
        SectionStore sectionStore,
        GridChangeNotifier changeNotifier,
        ISectionRepository sectionRepo,
        ICourseRepository courseRepo,
        ISchedulingEnvironmentRepository envRepo,
        IAccessChecksSetupRepository setupRepo,
        ISaveSignals? saveSignals = null,
        TermPoint.Data.ISectionChangeLog? changeLog = null,
        IAccessSeatSettingsRepository? seatSettings = null)
    {
        _seatSettings = seatSettings;
        _sectionStore = sectionStore;
        _changeNotifier = changeNotifier;
        _sectionRepo = sectionRepo;
        _courseRepo = courseRepo;
        _envRepo = envRepo;
        _setupRepo = setupRepo;
        _saveSignals = saveSignals;
        _changeLog = changeLog;
        // Unsubscribed in Dispose.
        _sectionStore.SectionsChanged += OnSectionsChanged;
        _changeNotifier.GridContentChanged += Invalidate;
        if (saveSignals is not null) saveSignals.SaveCompleted += OnSaveCompleted;
        if (changeLog is not null) changeLog.Reset += OnConnectionReset;
    }

    /// <summary>True once the state has been disposed (its database's services are closing).</summary>
    public bool IsDisposed { get; private set; }

    /// <summary>
    /// Stops listening; called by the container when the services of this database are disposed (a database switch,
    /// the startup wizard's finish, a demotion or promotion that rebuilds them). The save signals are the checkout
    /// service's, which lives for the whole run: without this, the first save after the rebuild (whose
    /// <c>SaveCompleted</c> the checkout service posts to the UI thread, and which runs after this) would reach this
    /// state, and <see cref="Changed"/>'s listeners would read the closed connection ("ExecuteScalar can only be called
    /// when the connection is open", field crash 2026-12-03). The posted call reads the event's subscribers when it
    /// runs, so unsubscribing here also covers a save already queued. Safe to call more than once.
    /// </summary>
    public void Dispose()
    {
        if (IsDisposed) return;
        IsDisposed = true;
        _sectionStore.SectionsChanged -= OnSectionsChanged;
        _changeNotifier.GridContentChanged -= Invalidate;
        if (_saveSignals is not null) _saveSignals.SaveCompleted -= OnSaveCompleted;
        if (_changeLog is not null) _changeLog.Reset -= OnConnectionReset;
    }

    /// <summary>
    /// Whether a watch's conflict switch is on: the grid marks all its conflicts, not only those that cost students
    /// something (per computer, <see cref="AppSettings.MarkAllConflictsWatchIds"/>).
    /// </summary>
    /// <param name="tagId">The watched tag's id.</param>
    /// <returns>True when the switch is on.</returns>
    public bool IsMarkingAll(string tagId) => AppSettings.Current.MarkAllConflictsWatchIds.Contains(tagId);

    /// <summary>
    /// Turns a watch's conflict switch on or off. A change saves the setting, marks the state stale, raises
    /// <see cref="Changed"/> and asks the grid to redraw. The change lines are not restarted: the switch changes what
    /// is marked, not the watch's access.
    /// </summary>
    /// <param name="tagId">The watched tag's id.</param>
    /// <param name="on">True to mark all the watch's conflicts.</param>
    public void SetMarkAll(string tagId, bool on)
    {
        var ids = AppSettings.Current.MarkAllConflictsWatchIds;
        if (ids.Contains(tagId) == on) return;
        if (on) ids.Add(tagId); else ids.RemoveAll(id => id == tagId);
        AppSettings.Current.Save();
        Invalidate();
        _changeNotifier.NotifyGridContentChanged();
    }

    /// <summary>
    /// The watch whose suggested moves are drawn on the grid, or null for none. Nothing in the app sets it since its box
    /// left the Access tab with "Moves that might help" (Greg, 2026-12-27: the problem list says the same); the drawing
    /// of the lines is kept until it is decided whether they come back. Session only, never saved.
    /// </summary>
    public string? ShowMovesWatchId { get; private set; }

    /// <summary>Whether a watch's suggested moves are drawn on the grid (<see cref="ShowMovesWatchId"/>).</summary>
    /// <param name="tagId">The watched tag's id.</param>
    /// <returns>True when they are.</returns>
    public bool IsShowingMoves(string tagId) => ShowMovesWatchId == tagId;

    /// <summary>
    /// Draws one watch's suggested moves on the grid, or none. A change marks the state stale, raises
    /// <see cref="Changed"/> and asks the grid to redraw (as <see cref="SetMarkAll"/> does); the change lines are not
    /// restarted.
    /// </summary>
    /// <param name="tagId">The watched tag's id, or null for none.</param>
    public void SetShowMoves(string? tagId)
    {
        if (ShowMovesWatchId == tagId) return;
        ShowMovesWatchId = tagId;
        Invalidate();
        _changeNotifier.NotifyGridContentChanged();
    }

    /// <summary>
    /// Ids of the sections the user has said can't move (right-click on the grid): with no full slate, they are never
    /// suggested to move (<see cref="MoveRanking"/>). One set for every watch, since a section that can't move
    /// can't move for any of them. Session only, never saved; a database switch starts empty (a new instance).
    /// </summary>
    public IReadOnlySet<string> KeptInPlace => _keptInPlace;

    private readonly HashSet<string> _keptInPlace = [];

    /// <summary>
    /// Keeps a section in place, or lets it be suggested to move again when it is kept. Marks the state stale, raises
    /// <see cref="Changed"/> and asks the grid to redraw (as <see cref="SetMarkAll"/> does).
    /// </summary>
    /// <param name="sectionId">The section's id.</param>
    public void ToggleKeptInPlace(string sectionId)
    {
        if (!_keptInPlace.Remove(sectionId)) _keptInPlace.Add(sectionId);
        Invalidate();
        _changeNotifier.NotifyGridContentChanged();
    }

    /// <summary>
    /// The results for every loaded semester, recomputed first when stale.
    /// </summary>
    /// <returns>The snapshot; never null. Empty when no semester is loaded.</returns>
    /// <exception cref="Exception">A repository read failed; the state stays stale so the next call tries again.</exception>
    public AccessSnapshot Current
    {
        get
        {
            if (_stale)
            {
                var next = Compute();
                _snapshot = next;
                _stale = false;
                UpdateChanges(next);
            }
            return _snapshot;
        }
    }

    /// <summary>
    /// Marks the state stale and raises <see cref="Changed"/>; the next <see cref="Current"/> recomputes. Call it
    /// when something the engine reads changed without a section reload or a grid-content notification (a tag's
    /// eye, the Multi-campus box).
    /// </summary>
    public void Invalidate()
    {
        _stale = true;
        Changed?.Invoke();
    }

    /// <summary>
    /// The store reloaded its sections (an edit, undo or redo, a reader's refresh, a semester switch). After a reopen
    /// this is the reload that brings the new starting point.
    /// </summary>
    private void OnSectionsChanged()
    {
        if (_restartAtNextReload)
        {
            _restartAtNextReload = false;
            _restartAtCompute = true;
        }
        Invalidate();
    }

    /// <summary>
    /// Like <see cref="Invalidate"/>, for a save of components or of the set-up (the wizard, the Component boxes, a
    /// course's components): the watches of those courses start again at the next recompute (those edits aren't
    /// schedule moves, so a change line would mislead).
    /// </summary>
    /// <param name="courseIds">The courses whose components were written; empty when only section types or the set-up mark changed (every watch starts again).</param>
    public void InvalidateAfterComponentsChange(IReadOnlyList<string> courseIds)
    {
        // An empty list once means every watch, and stays so until the recompute.
        _restartCourses = _restartCourses is { Count: 0 } || courseIds.Count == 0
            ? []
            : (_restartCourses ?? []).Union(courseIds).ToList();
        Invalidate();
    }

    // ── Change since the starting point (design revision "reporting by change") ─────────────────────

    /// <summary>
    /// The changed watches of a semester since its starting point, in the watches' order (the blue lines). Reading it
    /// first brings the results up to date. Empty for a semester that is not loaded and when nothing changed.
    /// </summary>
    /// <param name="semesterId">The semester's id.</param>
    /// <returns>The changes; never null.</returns>
    public IReadOnlyList<WatchChange> ChangesSinceStart(string semesterId)
    {
        _ = Current;
        return _changes.TryGetValue(semesterId, out var list) ? list : [];
    }

    /// <summary>
    /// The save finished (a real save or the "nothing changed" skip): what was saved is the new starting point, so
    /// every change line goes. An edit that arrived while the save ran is counted as saved here (it is in the next
    /// save, and a line for it would be gone after that anyway).
    /// </summary>
    private void OnSaveCompleted()
    {
        if (_stale)
        {
            // An edit not yet computed: the recompute is the saved state.
            _restartAtCompute = true;
        }
        else
        {
            // The results in hand are what was saved: no recompute needed.
            foreach (var (semesterId, semester) in _snapshot.Semesters)
                _start[semesterId] = semester.Watches.ToDictionary(w => w.Tag.Id, w => (w, semester));
            _changes.Clear();
        }
        Changed?.Invoke();
    }

    /// <summary>
    /// The connection was reopened (a reader's refresh, a demotion after losing the lock): the sections reloaded next
    /// are the new starting point. The reload comes after the reopen, so the restart waits for it; until then a
    /// recompute still reads the old sections.
    /// </summary>
    private void OnConnectionReset() => _restartAtNextReload = true;

    /// <summary>
    /// After a recompute: makes each semester's starting point (new semesters and new watches start where they are,
    /// a watch whose definition or components changed starts again, a pending restart starts every watch again) and
    /// compares every watch with it. A failure is logged and clears the lines: they are an aid and must never break
    /// the reload that raised the change.
    /// </summary>
    /// <param name="next">The results now.</param>
    private void UpdateChanges(AccessSnapshot next)
    {
        bool restart = _restartAtCompute;
        var componentCourses = _restartCourses;
        _restartAtCompute = false;
        _restartCourses = null;
        _changes.Clear();
        try
        {
            // Semesters no longer loaded drop their starting point: a switch back starts afresh.
            foreach (var gone in _start.Keys.Where(id => !next.Semesters.ContainsKey(id)).ToList()) _start.Remove(gone);

            foreach (var (semesterId, semester) in next.Semesters)
            {
                if (!_start.TryGetValue(semesterId, out var start)) _start[semesterId] = start = [];
                var found = new List<WatchChange>();
                foreach (var w in semester.Watches)
                {
                    if (restart || !start.TryGetValue(w.Tag.Id, out var was) || was.Access.Watch != w.Watch
                        || TouchesCourses(was.Access, w, componentCourses))
                    {
                        start[w.Tag.Id] = (w, semester);
                        continue;
                    }
                    var change = AccessChanges.Compare(w.Tag.Id, was.Access.Analysis, w.Analysis);
                    if (!change.IsEmpty) found.Add(change);
                }
                // A watch no longer watched drops its starting point: watching it again starts afresh.
                foreach (var off in start.Keys.Where(id => semester.Watches.All(w => w.Tag.Id != id)).ToList()) start.Remove(off);
                if (found.Count > 0) _changes[semesterId] = found;
            }
        }
        catch (Exception ex)
        {
            _changes.Clear();
            App.Logger.LogError(ex, "AccessState.UpdateChanges");
        }
    }

    /// <summary>
    /// Whether a components change touches a watch: any course of it at its starting point or now is one whose
    /// components changed. Every watch is touched when only section types or the set-up changed (an empty list).
    /// </summary>
    /// <param name="was">The watch at its starting point.</param>
    /// <param name="now">The watch now.</param>
    /// <param name="courses">The courses whose components changed; null when none did.</param>
    /// <returns>True when the watch starts again.</returns>
    private static bool TouchesCourses(WatchAccess was, WatchAccess now, IReadOnlyList<string>? courses)
    {
        if (courses is null) return false;
        if (courses.Count == 0) return true;
        return was.Analysis.OfferedCourseIds.Concat(now.Analysis.OfferedCourseIds).Any(courses.Contains);
    }

    /// <summary>Reads what the engine needs and runs it for every loaded semester and watched tag.</summary>
    private AccessSnapshot Compute()
    {
        var bySemester = _sectionStore.SectionsBySemester;
        if (bySemester.Count == 0) return AccessSnapshot.Empty;

        var courses = _courseRepo.GetAll().ToDictionary(c => c.Id);
        var types = _envRepo.GetAll(SchedulingEnvironmentTypes.SectionType);
        var tags = _envRepo.GetAll(SchedulingEnvironmentTypes.Tag).Where(t => t.IsAccessWatch).ToList();
        bool setUp = _setupRepo.IsSetUp();
        var suggestion = _sectionRepo.GetSectionTypeIdsByCourse();
        var markAll = AppSettings.Current.MarkAllConflictsWatchIds.ToHashSet();
        // A copy: the analyses keep it, and the live set changes when the user keeps or lets go of a section.
        var kept = _keptInPlace.ToHashSet();

        var result = new Dictionary<string, SemesterAccess>();
        // The seat rules: the stored overage, the app's default section capacity (charter, Seats), the reserves' tags and
        // every watch (which reserves count depends on all of them, not on the watches one check is given).
        var reserveTags = _envRepo.GetAll(SchedulingEnvironmentTypes.Reserve).Where(r => r.ReserveTagId is not null)
            .ToDictionary(r => r.Id, r => r.ReserveTagId!, StringComparer.Ordinal);
        var watchChooses = tags.ToDictionary(t => t.Id, t => AccessWatch.FromTag(t).StudentsChoose, StringComparer.Ordinal);
        var seatRules = new SeatRules(_seatSettings?.GetOveragePercent() ?? 0, AppSettings.Current.DefaultSectionCapacity, reserveTags, watchChooses);
        foreach (var (semesterId, sections) in bySemester)
        {
            var inputs = new AccessInputs(sections, courses, types, setUp, suggestion, seatRules: seatRules);
            var watches = new List<WatchAccess>();
            // Every watch is analysed first: a watch's suggested moves break ties by what they do for the other watches
            // that are on (Analysis.SetOtherWatches), and the marks below draw those moves.
            var analysed = tags.Select(tag =>
            {
                var watch = AccessWatch.FromTag(tag);
                return (Tag: tag, Watch: watch, Analysis: AccessAnalyzer.Analyze(inputs, watch, keptInPlace: kept));
            }).ToList();
            foreach (var w in analysed) w.Analysis.SetOtherWatches(analysed.Select(x => x.Analysis));
            foreach (var (tag, watch, analysis) in analysed)
            {
                // The marks need the analysis (its suggested moves), so it is made here once and shared.
                watches.Add(new WatchAccess(tag, watch, ConflictMarks.For(analysis, markAll.Contains(tag.Id), showMoves: tag.Id == ShowMovesWatchId), () => analysis));
            }
            result[semesterId] = new SemesterAccess(semesterId, inputs, watches);
        }
        return new AccessSnapshot(result);
    }
}
