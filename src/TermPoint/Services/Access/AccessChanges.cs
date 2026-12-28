using TermPoint.Models;

namespace TermPoint.Services.Access;

/// <summary>
/// One watch's change between two states of a semester (design revision "reporting by change", 2026-11-30): every
/// event of the revision's table, losses and gains alike. Structured data only (sections, ids and directions); the
/// words are <c>AccessText.ChangeLine</c>. Empty lists and nulls mean "no such event".
///
/// <para>Two uses: the change since the starting point (the blue line under a watch's name, from
/// <see cref="AccessState.ChangesSinceStart"/>), and the change one edit would make (the drag box and the section
/// card's "If applied:" lines, from <see cref="AccessChanges.WhatIf"/>).</para>
/// </summary>
/// <param name="WatchId">The watched tag's id.</param>
/// <param name="FullSlate">True: has a full slate again; false: no full slate now; null: the same at both points.</param>
/// <param name="SingleSection">For <paramref name="FullSlate"/>: the watch has one section per component, so it speaks of its sections fitting together, not of slates.</param>
/// <param name="Partial">
/// With no full slate at either point: +1 closer to a full slate (fewer courses can't fit), -1 further, 0 the same or
/// not comparable (a bounded search at either point).
/// </param>
/// <param name="PartialNow">For a non-zero <paramref name="Partial"/>: the best partial slate now, to name the courses that can't fit.</param>
/// <param name="CoursesLeft">Courses that left the watch (none of their sections carry the tag now), in course order.</param>
/// <param name="CoursesJoined">Courses that joined the watch, in course order.</param>
/// <param name="NowEssential">With a full slate at both points: sections every slate now uses that it did not have to before.</param>
/// <param name="NoLongerEssential">With a full slate at both points: sections every slate had to use that it no longer does.</param>
/// <param name="Mixes">With a full slate at both points: true when every slate now mixes campuses, false when they no longer all do; null when unchanged.</param>
/// <param name="LostAccess">With a full slate at both points: sections a slate could use before and can't now (stranded, or deleted), excluding courses that left.</param>
/// <param name="AddedAccess">With a full slate at both points: sections a slate can use now and couldn't before (or that are new), excluding courses that joined.</param>
/// <param name="StrandedNow">When the watch gains a full slate: how many sections it strands now (Greg, 2026-12-02: later moves then show as this count changing); 0 otherwise.</param>
/// <param name="SlatesWas">Full slates at the earlier point (0 with none; the cap when capped).</param>
/// <param name="SlatesNow">Full slates at the later point.</param>
/// <param name="CappedWas">Whether <paramref name="SlatesWas"/> stopped at the cap ("more than 10,000").</param>
/// <param name="CappedNow">Whether <paramref name="SlatesNow"/> stopped at the cap.</param>
/// <param name="BestNow">
/// With no full slate at either point: the best partial slate now, so the drag box can state the level when nothing
/// changed ("still no full slate · 6 of 8 courses fit"); null otherwise.
/// </param>
/// <param name="TooLarge">The watch is too large to analyse at either point: nothing is compared.</param>
/// <param name="Incomplete">The watch is Incomplete at the later point (a course is missing a component): nothing is compared.</param>
/// <param name="JoinedUnusable">
/// With a full slate at both points: sections new to the watch (tagged, or created tagged) that no slate can use, excluding
/// courses that joined. Without it a new lab no slate can use would leave the change box silent, though the panel lists
/// it (Greg, 2026-12-03). Null means none; read <see cref="WatchChange.UnusableJoiners"/>.
/// </param>
public sealed record WatchChange(
    string WatchId,
    bool? FullSlate,
    bool SingleSection,
    int Partial,
    BestPartial? PartialNow,
    IReadOnlyList<string> CoursesLeft,
    IReadOnlyList<string> CoursesJoined,
    IReadOnlyList<Section> NowEssential,
    IReadOnlyList<Section> NoLongerEssential,
    bool? Mixes,
    IReadOnlyList<Section> LostAccess,
    IReadOnlyList<Section> AddedAccess,
    int StrandedNow = 0,
    int SlatesWas = 0,
    int SlatesNow = 0,
    bool CappedWas = false,
    bool CappedNow = false,
    BestPartial? BestNow = null,
    bool TooLarge = false,
    bool Incomplete = false,
    IReadOnlyList<Section>? JoinedUnusable = null)
{
    /// <summary>No change at all (<see cref="IsEmpty"/>), for a watch where only the students it can seat changed.</summary>
    /// <param name="watchId">The watched tag's id.</param>
    /// <returns>The empty change.</returns>
    public static WatchChange None(string watchId) => new(watchId, null, false, 0, null, [], [], [], [], null, [], []);

    /// <summary><see cref="JoinedUnusable"/>, empty when null.</summary>
    public IReadOnlyList<Section> UnusableJoiners => JoinedUnusable ?? [];

    /// <summary>
    /// Whether nothing changed (no event at all; the number of full slates counts as an event, Greg 2026-12-02). The
    /// blue lines show only non-empty changes; the drag box and the card show every watch, empty or not.
    /// </summary>
    public bool IsEmpty =>
        FullSlate is null && Partial == 0 && CoursesLeft.Count == 0 && CoursesJoined.Count == 0
        && NowEssential.Count == 0 && NoLongerEssential.Count == 0 && Mixes is null
        && LostAccess.Count == 0 && AddedAccess.Count == 0 && UnusableJoiners.Count == 0 && !SlateCountChanged;

    /// <summary>Whether the watch has a full slate at both points and their number differs (shown as "34 → 12 full slates").</summary>
    public bool SlateCountChanged => FullSlate is null && SlatesNow > 0 && (SlatesWas != SlatesNow || CappedWas != CappedNow);

    /// <summary>
    /// Whether any event is a loss (used to colour the drag box). Fewer full slates alone is not: most drops on a
    /// busy watch change some pairings, and a red box on every drop would mean nothing (Greg, 2026-12-02).
    /// </summary>
    public bool HasLoss =>
        FullSlate == false || Partial < 0 || CoursesLeft.Count > 0 || NowEssential.Count > 0 || Mixes == true
        || LostAccess.Count > 0;

    /// <summary>
    /// Whether any event is a gain: <see cref="HasLoss"/> the other way round. More full slates alone is not one, as
    /// fewer is not a loss. A change can have both; the loss then decides the colour.
    /// </summary>
    public bool HasGain =>
        FullSlate == true || Partial > 0 || CoursesJoined.Count > 0 || NoLongerEssential.Count > 0 || Mixes == false
        || AddedAccess.Count > 0;
}

/// <summary>
/// The full comparison of a watch between two points (the revision's table): pure and static. Replaces the notices'
/// worst-change comparison. A port of the rules in <c>designs/1.2.5/access-reporting-by-change.md</c>, "What counts".
/// </summary>
public static class AccessChanges
{
    /// <summary>
    /// Whether a watch's analysis has a full slate: a slate exists and no course is missing a component. Every event
    /// but courses leaving or joining rests on it.
    /// </summary>
    /// <param name="analysis">The watch's analysis.</param>
    /// <returns><c>true</c> when students can take every course.</returns>
    public static bool HasFullSlate(Analysis analysis) => analysis.HasSlate && analysis.MissingComponents.Count == 0;

    /// <summary>
    /// Compares one watch's analyses at two points. A watch too large to analyse at either point never changes (it
    /// says it is too big to check instead).
    /// </summary>
    /// <param name="watchId">The watched tag's id.</param>
    /// <param name="was">The analysis at the earlier point (the starting point, or just before the edit).</param>
    /// <param name="now">The analysis at the later point.</param>
    /// <returns>The change; <see cref="WatchChange.IsEmpty"/> when nothing changed.</returns>
    public static WatchChange Compare(string watchId, Analysis was, Analysis now)
    {
        // An Incomplete watch shows no change while it is broken; once restored it speaks only of gaining (or not)
        // a full slate against the broken state (Greg, 2026-12-01).
        if (was.Health == AccessHealth.TooLarge || now.Health == AccessHealth.TooLarge || now.IsIncomplete)
            return new WatchChange(watchId, null, false, 0, null, [], [], [], [], null, [], [],
                TooLarge: was.Health == AccessHealth.TooLarge || now.Health == AccessHealth.TooLarge,
                Incomplete: now.IsIncomplete);

        var left = was.IsIncomplete ? [] : was.OfferedCourseIds.Where(c => !now.OfferedCourseIds.Contains(c)).ToList();
        var joined = was.IsIncomplete ? [] : now.OfferedCourseIds.Where(c => !was.OfferedCourseIds.Contains(c)).ToList();

        bool hadFull = HasFullSlate(was), hasFull = HasFullSlate(now);
        bool? full = hadFull == hasFull ? null : hasFull;
        // A loss speaks of the watch as it was, a gain of the watch as it is.
        bool single = hasFull ? now.IsSingleSectionCase : was.IsSingleSectionCase;

        int partial = 0;
        BestPartial? partialNow = null;
        if (!hadFull && !hasFull && was.BestPartial is { Complete: true } bw && now.BestPartial is { Complete: true } bn)
        {
            int missingWas = bw.Of - bw.Covers, missingNow = bn.Of - bn.Covers;
            partial = Math.Sign(missingWas - missingNow);
            if (partial != 0) partialNow = bn;
        }

        IReadOnlyList<Section> nowEssential = [], noLongerEssential = [], lost = [], added = [], joinedUnusable = [];
        bool? mixes = null;
        if (hadFull && hasFull)
        {
            var wasEssential = was.EssentialByTimingSections.Select(s => s.Id).ToHashSet();
            var nowEssentialIds = now.EssentialByTimingSections.Select(s => s.Id).ToHashSet();
            nowEssential = now.EssentialByTimingSections.Where(s => !wasEssential.Contains(s.Id)).ToList();
            // Only when a slate can now do without it: a section that became its component's only one is still used by every slate.
            noLongerEssential = was.EssentialByTimingSections
                .Where(s => !nowEssentialIds.Contains(s.Id) && RoleOf(now, s.Id) == SectionRole.Usable)
                .Select(s => SectionIn(now, s.Id) ?? s)
                .ToList();

            if (was.MixedCampusReason is null && now.MixedCampusReason is not null) mixes = true;
            else if (was.MixedCampusReason is not null && now.MixedCampusReason is null) mixes = false;

            var wasUsable = Usable(was);
            var nowUsable = Usable(now);
            var nowUsableIds = nowUsable.Select(s => s.Id).ToHashSet();
            var wasUsableIds = wasUsable.Select(s => s.Id).ToHashSet();
            lost = wasUsable
                .Where(s => !nowUsableIds.Contains(s.Id) && !left.Contains(s.CourseId ?? string.Empty))
                .Select(s => SectionIn(now, s.Id) ?? s)
                .ToList();
            added = nowUsable
                .Where(s => !wasUsableIds.Contains(s.Id) && !joined.Contains(s.CourseId ?? string.Empty))
                .ToList();
            // New to the watch (not in it at the earlier point at all) and no slate can use it.
            var wasInWatch = was.Groups.SelectMany(g => g.All).Select(s => s.Id).ToHashSet();
            joinedUnusable = now.Groups.SelectMany(g => g.All).DistinctBy(s => s.Id)
                .Where(s => !wasInWatch.Contains(s.Id) && !nowUsableIds.Contains(s.Id)
                         && !joined.Contains(s.CourseId ?? string.Empty))
                .ToList();
        }

        int slatesWas = hadFull ? was.SlateCount : 0, slatesNow = hasFull ? now.SlateCount : 0;
        return new WatchChange(watchId, full, single, partial, partialNow, left, joined,
            nowEssential, noLongerEssential, mixes, lost, added, full == true ? now.StrandedSections.Count : 0,
            slatesWas, slatesNow, hadFull && was.SlateCountCapped, hasFull && now.SlateCountCapped,
            !hadFull && !hasFull ? now.BestPartial : null, JoinedUnusable: joinedUnusable);
    }

    /// <summary>
    /// Compares every watch present at both points of a semester, in the later point's watch order. Forces both
    /// points' lazy analyses.
    /// </summary>
    /// <param name="before">The semester's results at the earlier point.</param>
    /// <param name="after">The semester's results at the later point.</param>
    /// <returns>The changed watches only; empty when nothing changed.</returns>
    public static IReadOnlyList<WatchChange> Compare(SemesterAccess before, SemesterAccess after)
    {
        var found = new List<WatchChange>();
        foreach (var a in after.Watches)
        {
            var b = before.Watches.FirstOrDefault(w => w.Tag.Id == a.Tag.Id);
            if (b is null) continue;
            var change = Compare(a.Tag.Id, b.Analysis, a.Analysis);
            if (!change.IsEmpty) found.Add(change);
        }
        return found;
    }

    /// <summary>
    /// What a proposal would do to the watches of a semester (the drag box and the section card's "If applied:"
    /// lines). Every watch it touches is answered, changed or not, so the box is never silent and its silence never
    /// needs explaining (Greg, 2026-12-02: "there shouldn't be any silence"): the watches that cover a section the proposal adds, replaces or removes, before or after the edit (so a
    /// change of tags is covered both ways), are analysed again on the what-if and compared with their current
    /// analyses. The current state is only read, so this may run off the UI thread while the UI keeps using
    /// <paramref name="current"/> (its analyses are immutable; their lazy parts are thread-safe).
    /// </summary>
    /// <param name="current">The semester's results just before the edit.</param>
    /// <param name="proposal">The what-if.</param>
    /// <param name="cancel">Stops between watches once the answer is no longer wanted.</param>
    /// <returns>
    /// The what-if view (for naming sections) and one change per touched watch (possibly empty), in the watches'
    /// order; null when
    /// <paramref name="cancel"/> was cancelled. Cancelling returns rather than throws: a newer drag spot or card edit
    /// cancels many of these, and an exception leaving this code inside <c>Task.Run</c> makes Visual Studio break on
    /// it as "user-unhandled" (Just My Code) although the caller catches it.
    /// </returns>
    public static (AccessInputs View, IReadOnlyList<WatchChange> Changes)? WhatIf(
        SemesterAccess current, Proposal proposal, CancellationToken cancel = default)
    {
        var view = current.Inputs.With(proposal);
        var touched = proposal.UpsertedSections.Select(s => s.Id).Concat(proposal.RemovedSectionIds).ToHashSet();
        var found = new List<WatchChange>();
        foreach (var w in current.Watches)
        {
            // A watch is touched if the section before the edit or its replacement carries the tag.
            bool covers = w.Watch.CoveredSections(current.Inputs).Any(s => touched.Contains(s.Id))
                          || proposal.UpsertedSections.Any(s => s.TagIds.Contains(w.Tag.Id));
            if (!covers) continue;
            if (cancel.IsCancellationRequested) return null;
            var now = AccessAnalyzer.Analyze(view, w.Watch, keptInPlace: w.Analysis.KeptInPlace);
            found.Add(Compare(w.Tag.Id, w.Analysis, now));
        }
        return cancel.IsCancellationRequested ? null : (view, found);
    }

    /// <summary>
    /// The sections a watch's students can use, for the shares line ("Sections both watches can use"): with a full
    /// slate, those a slate that counts can use; without one (no section has a role), every section of its groups.
    /// </summary>
    /// <param name="a">The watch's analysis.</param>
    /// <returns>The section ids.</returns>
    public static IReadOnlySet<string> UsableSectionIds(Analysis a) =>
        (HasFullSlate(a) ? Usable(a) : a.Groups.SelectMany(g => g.All)).Select(s => s.Id).ToHashSet();

    /// <summary>The sections a slate that counts can use: every section of the watch's groups that has a role and is not stranded.</summary>
    private static IReadOnlyList<Section> Usable(Analysis a) =>
        a.Groups.SelectMany(g => g.All)
            .Where(s => RoleOf(a, s.Id) is not (SectionRole.None or SectionRole.Stranded))
            .DistinctBy(s => s.Id)
            .ToList();

    /// <summary>A section's role in an analysis; <see cref="SectionRole.None"/> when it has none (absent, or no full slate).</summary>
    private static SectionRole RoleOf(Analysis a, string id) => a.Roles.TryGetValue(id, out var r) ? r : SectionRole.None;

    /// <summary>The section with this id in an analysis's groups, or null (deleted, or left the watch).</summary>
    private static Section? SectionIn(Analysis a, string id) => a.Groups.SelectMany(g => g.All).FirstOrDefault(s => s.Id == id);
}
