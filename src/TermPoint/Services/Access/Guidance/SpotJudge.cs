using TermPoint.Models;

namespace TermPoint.Services.Access.Guidance;

/// <summary>Judges one spot. Pure and static.</summary>
public static class SpotJudge
{
    /// <summary>
    /// Ranks a spot (charter "First shape"). Judged watches are the route's watches that cover the pressed section;
    /// only they can change, and a harm is judged against what the timetable has now ("worse still").
    ///
    /// <list type="number">
    /// <item>No judged watch is checked: NotChecked (a new clash still ranks it FixesWithNewProblems or Worse).</item>
    /// <item>Fixes and harms nothing: Solved.</item>
    /// <item>A clean swap (fixes, no harm to any watch of either section, no new clash): Swap. Only when the spot changes one meeting.</item>
    /// <item>A new clash: FixesWithNewProblems if it fixes, else Worse. Never Solved or OneMoreMove.</item>
    /// <item>Fixes with harm: OneMoreMove when one further move of another section puts it right, else FixesWithNewProblems.</item>
    /// <item>Does not fix: OneMoreMove when it makes room for another section to fix it, else Worse with harm, else HarmsNothing.</item>
    /// </list>
    ///
    /// <para><b>Seats.</b> Beside the judged watches' harms, a spot is judged on the seat state of its timetable
    /// (<see cref="SeatHarm"/>): a seat shortage or a registration risk the spot adds is harm, found for every watch of the
    /// route (a group mate that does not cover the moved section can be harmed through shared seats). For a watch counted
    /// in seats a shortage replaces narrowing as harm, so its narrowing harms are dropped. The seat state's exposure
    /// findings ride along as notes, and so do the inside exposures (<see cref="SeatHarm.NewInsideNotes"/>) a judged
    /// ticked watch gains; notes never change the rank. A watch that counted in seats at the start and cannot be
    /// judged in the spot is listed as not checked, and a state that makes one so is not clean.</para>
    ///
    /// <para>The rank is never better than what is true: every judgement is made on the timetable with the drop
    /// applied, with the same facts the check after a drop (<see cref="VerdictCheck"/>) works out again.</para>
    /// </summary>
    /// <param name="route">The route's start.</param>
    /// <param name="now">The timetable now.</param>
    /// <param name="current">The problem being solved.</param>
    /// <param name="spot">The spot to judge.</param>
    /// <param name="cache">Shared work for this press and state, or null (the call then makes its own).</param>
    /// <param name="cancel">Cancels the judging.</param>
    /// <returns>The verdict.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="route"/>, <paramref name="now"/>, <paramref name="current"/> or <paramref name="spot"/> is null.</exception>
    /// <exception cref="ArgumentException">The spot's section is not in <paramref name="now"/>, or <paramref name="cache"/> was made for another route, timetable or problem.</exception>
    /// <exception cref="OperationCanceledException"><paramref name="cancel"/> was cancelled.</exception>
    public static SpotVerdict Judge(RouteStart route, AccessInputs now, RouteProblem current, Spot spot,
        SpotCache? cache = null, CancellationToken cancel = default)
    {
        ArgumentNullException.ThrowIfNull(route);
        ArgumentNullException.ThrowIfNull(now);
        ArgumentNullException.ThrowIfNull(current);
        ArgumentNullException.ThrowIfNull(spot);
        if (cache is not null && !cache.IsFor(route, now, current))
            throw new ArgumentException("The cache was made for another route, timetable or problem.", nameof(cache));
        cache ??= new SpotCache(route, now, current);
        var pressed = cache.NowSection(spot.SectionId)
            ?? throw new ArgumentException("The spot's section is not in the timetable.", nameof(spot));
        return new Judging(route, now, current, cache, cancel, pressed).Judge(spot);
    }

    /// <summary>One judgement: the press's facts and the steps of the ranking.</summary>
    private sealed class Judging
    {
        /// <summary>A schedule with no meetings: a section "emptied" to see what freeing it would do.</summary>
        private static readonly IReadOnlyList<SectionDaySchedule> NoMeetings = [];

        private readonly RouteStart _route;
        private readonly AccessInputs _now;
        private readonly RouteProblem _current;
        private readonly SpotCache _cache;
        private readonly CancellationToken _cancel;
        private readonly Section _pressed;

        /// <summary>Starts a judgement of spots of <paramref name="pressed"/>.</summary>
        public Judging(RouteStart route, AccessInputs now, RouteProblem current, SpotCache cache,
            CancellationToken cancel, Section pressed)
        {
            _route = route;
            _now = now;
            _current = current;
            _cache = cache;
            _cancel = cancel;
            _pressed = pressed;
        }

        /// <summary>Ranks the spot (see <see cref="SpotJudge.Judge"/>).</summary>
        /// <param name="spot">The spot.</param>
        /// <returns>The verdict.</returns>
        public SpotVerdict Judge(Spot spot)
        {
            var state = _cache.State([(spot.SectionId, spot.Schedule)]);
            var seats = SeatsOf(state);
            var judged = JudgedWatches(state.MovedIds);
            var harms = new List<Harm>();
            var judgedNotChecked = new List<string>();
            bool anyChecked = false;
            foreach (var w in judged)
            {
                var facts = _cache.FactsIn(w, state);
                if (facts.Status != WatchStatus.Checked) { judgedNotChecked.Add(w.TagId); continue; }
                anyChecked = true;
                harms.AddRange(WatchHarmsNew(w, facts, seats));
            }
            var seatHarms = SeatHarmsIn(seats);
            if (seatHarms.Count > 0) anyChecked = true;
            harms.AddRange(seatHarms);
            var clashes = ClashesIn(state);
            harms.AddRange(clashes);
            bool fixes = _cache.Fixes(state);
            var notChecked = NotChecked(judgedNotChecked, seats);
            var notes = NotesIn(seats).Concat(InsideNotesIn(state, judged)).ToList();
            bool improved = ImprovedIn(state, seats, judged);

            SpotVerdict Verdict(SpotRank rank, SwapPartner? swap = null, Spot? further = null) =>
                new(rank, fixes, harms, swap, notChecked, further, notes, improved);

            if (!anyChecked)
                return Verdict(clashes.Count > 0 ? (fixes ? SpotRank.FixesWithNewProblems : SpotRank.Worse) : SpotRank.NotChecked);
            if (fixes && harms.Count == 0) return Verdict(SpotRank.Solved);

            if (FindSwap(spot) is { } swap)
            {
                var swapState = _cache.State([(spot.SectionId, spot.Schedule), (swap.SectionId, swap.Schedule)]);
                var swapSeats = SeatsOf(swapState);
                var swapNotes = NotesIn(swapSeats).Concat(InsideNotesIn(swapState, JudgedWatches(swapState.MovedIds))).ToList();
                return new SpotVerdict(SpotRank.Swap, true, [], swap, NotChecked(judgedNotChecked, swapSeats), Notes: swapNotes,
                    Improved: ImprovedIn(swapState, swapSeats, JudgedWatches(swapState.MovedIds)));
            }
            if (clashes.Count > 0) return Verdict(fixes ? SpotRank.FixesWithNewProblems : SpotRank.Worse);

            var harmed = harms.SelectMany(SeatHarm.NamedWatchIds).Distinct(StringComparer.Ordinal)
                .Select(_route.WatchOf).ToList();
            if (fixes)
                return FindRepair(state, harmed) is { } repair
                    ? Verdict(SpotRank.OneMoreMove, further: repair)
                    : Verdict(SpotRank.FixesWithNewProblems);
            if (FindRoom(state, harmed) is { } room) return Verdict(SpotRank.OneMoreMove, further: room);
            return Verdict(harms.Count > 0 ? SpotRank.Worse : SpotRank.HarmsNothing);
        }

        /// <summary>
        /// The judged watches of some moved sections: the route's watches that cover any of them, in watch order. Only
        /// these can change when they move, so every other watch is unchanged.
        /// </summary>
        private List<AccessWatch> JudgedWatches(IReadOnlyList<string> movedIds)
        {
            var moved = movedIds.Select(_cache.NowSection).OfType<Section>().ToList();
            return _cache.Watches.Where(w => moved.Any(w.Covers)).ToList();
        }

        /// <summary>
        /// Whether a state is better than the timetable now for access (<see cref="Improvement"/>): some judged watch's
        /// facts, or the seat state, are better there. Only the watches that cover a moved section can differ, so the
        /// judged ones are all that need comparing.
        /// </summary>
        private bool ImprovedIn(JudgedState state, SeatState? seats, IEnumerable<AccessWatch> judged)
        {
            var seatsNow = seats is null ? null : _cache.SeatsNow;
            if (judged.Any(w => Improvement.InWatch(_cache.FactsIn(w, state), _cache.FactsNow(w), seats, seatsNow))) return true;
            return !IsNow(seats) && Improvement.InSeats(seats!, _cache.SeatsNow);
        }

        /// <summary>The seat state of a state; null when no watch of the route has a size or a ticked box (no seat harm or note can arise).</summary>
        private SeatState? SeatsOf(JudgedState state) => _route.UsesSeats ? _cache.SeatsIn(state) : null;

        /// <summary>Whether a seat state is the one now (nothing a watch covers moved), so it adds nothing to compare.</summary>
        private bool IsNow(SeatState? seats) => seats is null || ReferenceEquals(seats, _cache.SeatsNow);

        /// <summary>
        /// The harms a spot adds to a judged watch (<see cref="WatchHarm.New"/>), with narrowing dropped when the watch is
        /// counted in seats in the state (<see cref="SeatHarm.DropSeatNarrowing"/>).
        /// </summary>
        private IReadOnlyList<Harm> WatchHarmsNew(AccessWatch w, WatchFacts facts, SeatState? seats)
        {
            var harms = WatchHarm.New(_route.FactsAtStart(w), _cache.FactsNow(w), facts);
            return seats is null ? harms : SeatHarm.DropSeatNarrowing(harms, seats);
        }

        /// <summary>The seat harms a state adds to what the timetable now has (<see cref="SeatHarm.New"/>).</summary>
        private IReadOnlyList<Harm> SeatHarmsIn(SeatState? seats) =>
            IsNow(seats) ? [] : SeatHarm.New(_route.SeatsAtStart, _cache.SeatsNow, seats!);

        /// <summary>The exposure notes a state adds to what the timetable now has (<see cref="SeatHarm.NewNotes"/>).</summary>
        private IReadOnlyList<ExposureFinding> NotesIn(SeatState? seats) =>
            IsNow(seats) ? [] : SeatHarm.NewNotes(_cache.SeatsNow, seats!, _route.AllWatches);

        /// <summary>
        /// The inside exposure notes a state adds to what the timetable now has (<see cref="SeatHarm.NewInsideNotes"/>),
        /// for the judged watches only (the watches of the moved sections; only they can gain one), from the facts the
        /// judge already works out.
        /// </summary>
        private List<ExposureFinding> InsideNotesIn(JudgedState state, IEnumerable<AccessWatch> judged)
        {
            var notes = new List<ExposureFinding>();
            foreach (var w in judged)
                if (w.StudentsChoose) notes.AddRange(SeatHarm.NewInsideNotes(w, _cache.FactsNow(w), _cache.FactsIn(w, state)));
            return notes;
        }

        /// <summary>
        /// The verdict's not-checked list: the judged watches that were not checked, then the watches the seat state cannot
        /// judge (<see cref="SeatHarm.Unchecked"/>; all of them, also those already unchecked now, so a watch is never
        /// silently taken for harmless).
        /// </summary>
        private List<string> NotChecked(List<string> judgedNotChecked, SeatState? seats)
        {
            var list = new List<string>(judgedNotChecked);
            if (seats is not null)
                foreach (var id in SeatHarm.Unchecked(_route.SeatsAtStart, seats))
                    if (!list.Contains(id)) list.Add(id);
            return list;
        }

        /// <summary>
        /// The watches a state newly leaves unchecked in seats: those <see cref="SeatHarm.Unchecked"/> finds that are
        /// not already unchecked in the timetable now. Such a state is not clean; a watch that was already unchecked
        /// before the move must not make every move unclean.
        /// </summary>
        private IReadOnlyList<string> NewlyUnchecked(SeatState? seats) =>
            IsNow(seats) ? [] : SeatHarm.Unchecked(_route.SeatsAtStart, seats!)
                .Except(SeatHarm.Unchecked(_route.SeatsAtStart, _cache.SeatsNow), StringComparer.Ordinal).ToList();

        /// <summary>The new instructor and room clashes of a state's moved sections, found without building its timetable.</summary>
        private IReadOnlyList<Harm> ClashesIn(JudgedState state) =>
            NewClashes.Of(_now.Sections, state.MovedIds.Select(id => state.Moved[id]).ToList(), _cache.NowSection);

        /// <summary>
        /// Whether a state is clean: it fixes the problem, adds no clash, harms no judged watch, adds no seat harm, leaves
        /// no watch newly unchecked in seats, and every judged watch was checked (a watch that also covers the pressed
        /// section is exempt: the verdict already lists it as not checked). Cheapest first: clashes, then the fix, then
        /// the watches, then seats; stops at the first failure.
        /// </summary>
        private bool Clean(JudgedState state)
        {
            if (ClashesIn(state).Count > 0) return false;
            if (!_cache.Fixes(state)) return false;
            var seats = SeatsOf(state);
            foreach (var w in JudgedWatches(state.MovedIds))
            {
                var facts = _cache.FactsIn(w, state);
                if (facts.Status != WatchStatus.Checked)
                {
                    if (w.Covers(_pressed)) continue;
                    return false;
                }
                if (WatchHarmsNew(w, facts, seats).Count > 0) return false;
            }
            return SeatHarmsIn(seats).Count == 0 && NewlyUnchecked(seats).Count == 0;
        }

        /// <summary>
        /// A clean swap for the spot: another section with a meeting at the spot's day and start, of the pressed
        /// meeting's length, that can take the pressed meeting's old time. Only when the spot changes exactly one
        /// meeting of the pressed section (a meeting that moves with others cannot trade places). Partners are tried in
        /// the timetable's order, then meeting order; the partner keeps its length, weeks and room.
        /// </summary>
        private SwapPartner? FindSwap(Spot spot)
        {
            var before = _pressed.Schedule;
            if (spot.Schedule.Count != before.Count || (uint)spot.MeetingIndex >= (uint)before.Count) return null;
            int changed = 0;
            for (int i = 0; i < before.Count; i++)
                if (spot.Schedule[i].Day != before[i].Day || spot.Schedule[i].StartMinutes != before[i].StartMinutes) changed++;
            if (changed != 1) return null;

            var meeting = before[spot.MeetingIndex];
            foreach (var partner in _now.Sections)
            {
                if (partner.Id == _pressed.Id) continue;
                for (int mi = 0; mi < partner.Schedule.Count; mi++)
                {
                    var m = partner.Schedule[mi];
                    if (m.Day != spot.Day || m.StartMinutes != spot.StartMinutes || m.DurationMinutes != meeting.DurationMinutes)
                        continue;
                    var moved = MeetingMover.Move(partner.Schedule, mi, meeting.Day, meeting.StartMinutes, moveAlone: true);
                    if (moved.Schedule is not { } schedule) continue;
                    _cancel.ThrowIfCancellationRequested();
                    var state = _cache.State([(spot.SectionId, spot.Schedule), (partner.Id, schedule)]);
                    if (Clean(state)) return new SwapPartner(partner.Id, mi, schedule);
                }
            }
            return null;
        }

        /// <summary>
        /// A spot of another section that puts right the harm this spot does (the repair of a spot that fixes with
        /// harm). Candidates are the sections with a time that every harmed watch covers, in the timetable's order,
        /// that pass the wireframe's prune: with the candidate's schedule emptied, no harmed watch is harmed.
        ///
        /// <para><b>The prune can miss a further move.</b> It asks whether freeing the section would clear the harm, which
        /// is not always necessary (freeing a section is not always better for narrowing). When it does, the verdict is a
        /// true but less helpful rank (FixesWithNewProblems), never a false one.</para>
        /// </summary>
        /// <param name="state">The state with the spot dropped.</param>
        /// <param name="harmed">The watches the spot harms.</param>
        /// <returns>The first spot, of the first candidate, that leaves the timetable clean; null when none does.</returns>
        private Spot? FindRepair(JudgedState state, IReadOnlyList<AccessWatch> harmed)
        {
            foreach (var x in _now.Sections)
            {
                if (x.Id == _pressed.Id || !WatchSearch.HasTime(x) || !harmed.All(w => w.Covers(x))) continue;
                _cancel.ThrowIfCancellationRequested();
                if (HarmsAny(harmed, _cache.State([(x.Id, NoMeetings)], state))) continue;
                if (FirstClean(x, Enumerable.Range(0, x.Schedule.Count).ToList(), null, state) is { } repair) return repair;
            }
            return null;
        }

        /// <summary>
        /// A spot of another section that makes room: it does not fix the problem, but with this spot dropped another
        /// section can move to put things right. Movers are the problem's options (never the pressed section: moving it
        /// again is only a roundabout single move) that have meetings, and for a declared problem one at its day and
        /// start, for a watch problem sit in the problem's watch (or the pressed section does), and are covered by
        /// every harmed watch. A move counts only if the mover could not already do it before the press
        /// (<see cref="SolvingNow"/>): that is an improvement on what was there, not something the spot made possible.
        ///
        /// <para><b>The prune can miss a further move.</b> A mover must fix the problem and harm no judged watch when its
        /// schedule is emptied. A section whose move would help without emptying helping is missed; the verdict is then a
        /// true but less helpful rank (Worse or HarmsNothing), never a false one.</para>
        /// </summary>
        /// <param name="state">The state with the spot dropped.</param>
        /// <param name="harmed">The watches the spot harms.</param>
        /// <returns>The first spot of the first mover that leaves the timetable clean; null when none does.</returns>
        private Spot? FindRoom(JudgedState state, IReadOnlyList<AccessWatch> harmed)
        {
            bool declared = _current.Kind == RouteProblemKind.Declared;
            var problemWatch = declared ? null : _route.WatchOf(_current.WatchId);
            foreach (var id in _current.Options)
            {
                if (id == _pressed.Id || _cache.NowSection(id) is not { } o || !WatchSearch.HasTime(o)) continue;
                if (declared
                    ? !o.Schedule.Any(m => m.Day == _current.Day && m.StartMinutes == _current.StartMinutes)
                    : !problemWatch!.Covers(_pressed) && !problemWatch.Covers(o)) continue;
                if (!harmed.All(w => w.Covers(o))) continue;
                _cancel.ThrowIfCancellationRequested();

                var emptied = _cache.State([(o.Id, NoMeetings)], state);
                if (!_cache.Fixes(emptied) || HarmsAny(JudgedWatches(emptied.MovedIds), emptied)) continue;

                var meetings = declared
                    ? Enumerable.Range(0, o.Schedule.Count)
                        .Where(i => o.Schedule[i].Day == _current.Day && o.Schedule[i].StartMinutes == _current.StartMinutes).ToList()
                    : Enumerable.Range(0, o.Schedule.Count).ToList();
                var already = _cache.SolvingNow(_pressed.Id, o.Id, () => SolvingNow(o, meetings));
                if (FirstClean(o, meetings, already, state) is { } room) return room;
            }
            return null;
        }

        /// <summary>
        /// The schedules (as <see cref="Spot.KeyOf"/> text) of a section's spots that leave the timetable now clean when
        /// it alone is moved: what it could already do before the press. Never observes the cancellation token (the
        /// result is cached for every spot of the press).
        /// </summary>
        private IReadOnlySet<string> SolvingNow(Section o, IReadOnlyList<int> meetings)
        {
            var solving = new HashSet<string>(StringComparer.Ordinal);
            var tried = new HashSet<string>(StringComparer.Ordinal);
            foreach (int mi in meetings)
                foreach (var q in Placements.Of(o, mi, false, _route.Grid))
                    if (tried.Add(q.ScheduleKey) && Clean(_cache.State([(o.Id, q.Schedule)])))
                        solving.Add(q.ScheduleKey);
            return solving;
        }

        /// <summary>
        /// Whether the state harms any of the watches (<see cref="WatchHarm.New"/> with narrowing dropped for watches
        /// counted in seats, or a seat harm naming one of them, against what the timetable has now). Watches that were not
        /// checked are never harmed.
        /// </summary>
        private bool HarmsAny(IEnumerable<AccessWatch> watches, JudgedState state)
        {
            var seats = SeatsOf(state);
            var list = watches.ToList();
            if (list.Any(w => WatchHarmsNew(w, _cache.FactsIn(w, state), seats).Count > 0)) return true;
            var ids = list.Select(w => w.TagId).ToHashSet(StringComparer.Ordinal);
            return SeatHarmsIn(seats).Any(h => SeatHarm.NamedWatchIds(h).Any(ids.Contains));
        }

        /// <summary>
        /// The first spot of a section, over a state, that leaves the timetable clean: the given meetings in order, each
        /// one's spots in order, a schedule an earlier meeting already produced skipped.
        /// </summary>
        /// <param name="section">The section to move.</param>
        /// <param name="meetings">The indices of the meetings to try.</param>
        /// <param name="skip">Schedules (<see cref="Spot.KeyOf"/>) that do not count, or null.</param>
        /// <param name="over">The state the move is made over.</param>
        /// <returns>The spot, or null when none leaves the timetable clean.</returns>
        private Spot? FirstClean(Section section, IReadOnlyList<int> meetings, IReadOnlySet<string>? skip, JudgedState over)
        {
            var tried = new HashSet<string>(StringComparer.Ordinal);
            foreach (int mi in meetings)
                foreach (var q in Placements.Of(section, mi, false, _route.Grid))
                {
                    if (!tried.Add(q.ScheduleKey) || skip?.Contains(q.ScheduleKey) == true) continue;
                    _cancel.ThrowIfCancellationRequested();
                    if (Clean(_cache.State([(section.Id, q.Schedule)], over))) return q;
                }
            return null;
        }
    }
}
