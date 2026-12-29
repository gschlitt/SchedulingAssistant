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
    /// <item>Fixes with harm or a new clash: FixesWithNewProblems.</item>
    /// <item>Does not fix: Worse with harm or a new clash, else HarmsNothing.</item>
    /// </list>
    ///
    /// <para><b>No two-step suggestions.</b> The map ranks one move only. An earlier "One more move" rank searched for
    /// a second section whose move would repair the harm or use the room the spot made; on real timetables it took
    /// about 95% of the judging time, and Greg decided TermPoint reports the effect of a move rather than suggesting
    /// chains of them (2026-12-14, ledger item notes "reports the effect of a move").</para>
    ///
    /// <para><b>Seats.</b> Beside the judged watches' harms, a spot is judged on the seat state of its timetable
    /// (<see cref="SeatHarm"/>): a seat shortage or a registration risk the spot adds is harm, found for every watch of the
    /// route (a group mate that does not cover the moved section can be harmed through shared seats). For a watch counted
    /// in seats a shortage replaces narrowing as harm, so its narrowing harms are dropped. The seat state's exposure
    /// findings ride along as notes, and so do the inside exposures (<see cref="SeatHarm.NewInsideNotes"/>) a judged
    /// ticked watch gains; notes never change the rank. A watch that counted in seats at the start and cannot be
    /// judged in the spot is listed as not checked, and a state that makes one so is not clean.</para>
    ///
    /// <para><b>Reach.</b> The verdict also carries each moved section's reach in the watches that cover it
    /// (<see cref="SpotVerdict.Reach"/>): how many sections of each other course part it can share a full slate with,
    /// before and after. Facts only; the rank ignores them. The quick drag test (<see cref="IsGreen"/>) never works
    /// them out.</para>
    ///
    /// <para><b>Stages (drag first).</b> At <see cref="JudgeStage.Quick"/> no seat state is worked out: the harms are the
    /// watches' (with the narrowing of a watch counted in seats now held back), the clashes and the fix, with the inside
    /// notes and the reach. At <see cref="JudgeStage.Seats"/> the seat check joins in but no signups are run. The rank
    /// logic is identical at every stage, on the facts known at that stage; a stage's harms are the Full harms less
    /// those a later stage adds. The one exception is narrowing at Quick, which uses the seat state now in place of the
    /// spot's: when a watch is counted now and the spot leaves it uncounted, Full has a narrowing Quick held back, and
    /// when the spot makes an uncounted watch counted, Quick reports a narrowing Full drops.</para>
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
    /// <param name="stage">
    /// How far to judge (<see cref="JudgeStage"/>; Greg, 2026-12-21, "drag first"): Quick leaves out seats, Seats leaves out
    /// the signups. The verdict's <see cref="SpotVerdict.Stage"/> says how far it went; it is Full whenever nothing more
    /// could be added (see <see cref="Effective"/>). The rank logic is the same at every stage, on the facts known at that stage.
    /// </param>
    /// <param name="swaps">
    /// Whether to look for a trade (a <see cref="SpotRank.Swap"/>). Drag first looks for none (Greg, 2026-12-21: the
    /// candidate lists, legal starts, patterns and trades stay map-only), so the rank is then FixesWithNewProblems, Worse
    /// or HarmsNothing as the harms say wherever a swap would have been found.
    /// </param>
    /// <returns>The verdict.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="route"/>, <paramref name="now"/>, <paramref name="current"/> or <paramref name="spot"/> is null.</exception>
    /// <exception cref="ArgumentException">The spot's section is not in <paramref name="now"/>, or <paramref name="cache"/> was made for another route, timetable or problem.</exception>
    /// <exception cref="OperationCanceledException"><paramref name="cancel"/> was cancelled.</exception>
    public static SpotVerdict Judge(RouteStart route, AccessInputs now, RouteProblem current, Spot spot,
        SpotCache? cache = null, CancellationToken cancel = default, JudgeStage stage = JudgeStage.Full, bool swaps = true)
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
        return new Judging(route, now, current, cache, cancel, pressed, Effective(route, stage), swaps).Judge(spot);
    }

    /// <summary>
    /// The stage a verdict really reaches when <paramref name="asked"/> is asked for: Full whenever nothing more could
    /// change it. A route that uses no seats has no seat harm and no signups (Quick and Seats are complete); a route
    /// with no watch whose students choose has no typical signup (<see cref="TypicalSignup.Run"/> runs only ticked
    /// watches), so Seats is complete. Kept in one place so the judge and the check after a drop agree.
    /// </summary>
    /// <param name="route">The route's start.</param>
    /// <param name="asked">The stage asked for.</param>
    /// <returns>The stage the verdict is made at and carries.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="route"/> is null.</exception>
    internal static JudgeStage Effective(RouteStart route, JudgeStage asked)
    {
        ArgumentNullException.ThrowIfNull(route);
        if (asked == JudgeStage.Full || !route.UsesSeats) return JudgeStage.Full;
        if (asked == JudgeStage.Seats && !route.AllWatches.Any(w => w.StudentsChoose)) return JudgeStage.Full;
        return asked;
    }

    /// <summary>
    /// Whether a spot is green on the drag map: exactly when <see cref="Judge"/> would rank it
    /// <see cref="SpotRank.Solved"/> or <see cref="SpotRank.Swap"/>, worked out with as little as that needs (Greg,
    /// 2026-12-14: during a drag a spot is green or yellow; the full verdict is worked out only on hover or after a drop).
    ///
    /// <para><b>Stops early.</b> A spot that fixes the problem and adds no clash is checked watch by watch and stops at
    /// the first harm; seats are worked out only when no watch is harmed, or to see whether a narrowing counts (a watch
    /// counted in seats is judged on seat shortage instead). Any other spot can be green only by a clean swap, so unless
    /// a meeting of the same length sits at the spot it is yellow without looking at any watch. The checks are the
    /// judge's own, in the judge's order of decisions, so the two can never disagree; a test holds them to it.</para>
    /// </summary>
    /// <param name="route">The route's start.</param>
    /// <param name="now">The timetable now.</param>
    /// <param name="current">The problem being solved.</param>
    /// <param name="spot">The spot to judge.</param>
    /// <param name="cache">Shared work for this press and state, or null (the call then makes its own).</param>
    /// <param name="cancel">Cancels the judging.</param>
    /// <returns><c>true</c> when the spot is Solved or a clean Swap.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="route"/>, <paramref name="now"/>, <paramref name="current"/> or <paramref name="spot"/> is null.</exception>
    /// <exception cref="ArgumentException">The spot's section is not in <paramref name="now"/>, or <paramref name="cache"/> was made for another route, timetable or problem.</exception>
    /// <exception cref="OperationCanceledException"><paramref name="cancel"/> was cancelled.</exception>
    public static bool IsGreen(RouteStart route, AccessInputs now, RouteProblem current, Spot spot,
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
        return new Judging(route, now, current, cache, cancel, pressed).IsGreen(spot);
    }

    /// <summary>One judgement: the press's facts and the steps of the ranking.</summary>
    private sealed class Judging
    {
        private readonly RouteStart _route;
        private readonly AccessInputs _now;
        private readonly RouteProblem _current;
        private readonly SpotCache _cache;
        private readonly CancellationToken _cancel;
        private readonly Section _pressed;
        private readonly JudgeStage _stage;
        private readonly bool _swaps;

        /// <summary>Starts a judgement of spots of <paramref name="pressed"/> at an effective stage (see <see cref="SpotJudge.Effective"/>).</summary>
        public Judging(RouteStart route, AccessInputs now, RouteProblem current, SpotCache cache,
            CancellationToken cancel, Section pressed, JudgeStage stage = JudgeStage.Full, bool swaps = true)
        {
            _stage = stage;
            _swaps = swaps;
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
            _cancel.ThrowIfCancellationRequested();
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
            var gains = GainsIn(state, seats, judged);

            SpotVerdict Verdict(SpotRank rank) => new(rank, fixes, harms, null, notChecked, notes, gains.Count > 0, ReachIn(state), _stage, gains);

            if (!anyChecked)
                return Verdict(clashes.Count > 0 ? (fixes ? SpotRank.FixesWithNewProblems : SpotRank.Worse) : SpotRank.NotChecked);
            if (fixes && harms.Count == 0) return Verdict(SpotRank.Solved);

            if (_swaps && FindSwap(spot) is { } swap)
            {
                var swapState = _cache.State([(spot.SectionId, spot.Schedule), (swap.SectionId, swap.Schedule)]);
                var swapSeats = SeatsOf(swapState);
                var swapNotes = NotesIn(swapSeats).Concat(InsideNotesIn(swapState, JudgedWatches(swapState.MovedIds))).ToList();
                var swapGains = GainsIn(swapState, swapSeats, JudgedWatches(swapState.MovedIds));
                return new SpotVerdict(SpotRank.Swap, true, [], swap, NotChecked(judgedNotChecked, swapSeats), Notes: swapNotes,
                    Improved: swapGains.Count > 0, Reach: ReachIn(swapState), Stage: _stage, Gains: swapGains);
            }
            if (fixes) return Verdict(SpotRank.FixesWithNewProblems);
            return Verdict(harms.Count > 0 ? SpotRank.Worse : SpotRank.HarmsNothing);
        }

        /// <summary>
        /// Whether the spot is Solved or a clean Swap (see <see cref="SpotJudge.IsGreen"/>), following
        /// <see cref="Judge(Spot)"/>'s decisions: no judged watch checked and no seat harm means never green; fixes with no
        /// harm (no clash, no watch or seat harm) is Solved; otherwise only a clean swap is green.
        /// </summary>
        /// <param name="spot">The spot.</param>
        /// <returns>Whether it is green.</returns>
        public bool IsGreen(Spot spot)
        {
            _cancel.ThrowIfCancellationRequested();
            var state = _cache.State([(spot.SectionId, spot.Schedule)]);
            var judged = JudgedWatches(state.MovedIds);
            bool? anyChecked = null;
            if (ClashesIn(state).Count == 0 && _cache.Fixes(state))
            {
                bool checkedOne = false, harmed = false;
                foreach (var w in judged)
                {
                    var facts = _cache.FactsIn(w, state);
                    if (facts.Status != WatchStatus.Checked) continue;
                    checkedOne = true;
                    var found = WatchHarm.New(_route.FactsAtStart(w), _cache.FactsNow(w), facts);
                    if (found.Count == 0) continue;
                    // Only narrowing can be set aside (for a watch counted in seats), so anything else is harm at once.
                    if (found.Any(h => h.Kind != HarmKind.Narrowing) || WatchHarmsNew(w, facts, SeatsOf(state)).Count > 0)
                    {
                        harmed = true;
                        break;
                    }
                }
                if (!harmed && SeatHarmsIn(SeatsOf(state)).Count > 0) { checkedOne = true; harmed = true; }
                if (!harmed) return checkedOne;
                anyChecked = true;
            }
            if (!SwapCandidates(spot).Any()) return false;
            anyChecked ??= judged.Any(w => _cache.FactsIn(w, state).Status == WatchStatus.Checked)
                || SeatHarmsIn(SeatsOf(state)).Count > 0;
            return anyChecked.Value && FindSwap(spot) is not null;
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
        /// The reach of every section a state moves, in every judged watch that covers it (<see cref="SectionReach"/>):
        /// the "before" side from the press's cache (worked out once per press), the "after" side from the state's
        /// search. A watch that is not fully checked is left out. Cancellation is checked between watches, never inside
        /// the cached work.
        /// </summary>
        /// <param name="state">The state the verdict is about (the spot's, or the swap's two moves).</param>
        /// <returns>The reach, ordered by section id then watch id.</returns>
        /// <exception cref="OperationCanceledException">The judging was cancelled.</exception>
        private IReadOnlyList<SectionReach> ReachIn(JudgedState state)
        {
            var list = new List<SectionReach>();
            var judged = JudgedWatches(state.MovedIds);
            foreach (var id in state.MovedIds)
            {
                var section = _cache.NowSection(id);
                if (section is null) continue;
                foreach (var w in judged)
                {
                    if (!w.Covers(section)) continue;
                    _cancel.ThrowIfCancellationRequested();
                    var before = _cache.ReachBefore(w, id);
                    if (before is null) continue;
                    if (ReachMath.Join(id, w.TagId, before, _cache.ReachIn(w, state, id)) is { } reach) list.Add(reach);
                }
            }
            return ReachMath.Ordered(list);
        }

        /// <summary>
        /// What makes a state better than the timetable now for access (<see cref="Improvement"/>): some judged watch's
        /// facts, or the seat state, are better there; empty when nothing is. Only the watches that cover a moved section can differ, so the
        /// judged ones are all that need comparing.
        /// </summary>
        private IReadOnlyList<Harm> GainsIn(JudgedState state, SeatState? seats, IEnumerable<AccessWatch> judged)
        {
            // At the Quick stage no seat state is worked out for the spot: the seat state now stands in for it on both
            // sides, so narrowing is set aside for watches counted now and the seats themselves are not compared.
            var seatsNow = _route.UsesSeats ? _cache.SeatsNow : null;
            var seatsThere = seats ?? seatsNow;
            var gains = judged.SelectMany(w => Improvement.WatchGains(_cache.FactsIn(w, state), _cache.FactsNow(w), seatsThere, seatsNow)).ToList();
            if (!IsNow(seats)) gains.AddRange(Improvement.SeatGains(seats!, _cache.SeatsNow, _cancel));
            return gains;
        }

        /// <summary>
        /// The seat state of a state at this judging's stage: the full one (Full), the seats-only one (Seats) or none
        /// (Quick: no seat harm, note or unchecked watch is worked out). Null also when no watch of the route has a size
        /// or a ticked box (no seat harm or note can arise).
        /// </summary>
        private SeatState? SeatsOf(JudgedState state) =>
            !_route.UsesSeats ? null
            : _stage switch
            {
                JudgeStage.Quick => null,
                JudgeStage.Seats => _cache.SeatsOnlyIn(state),
                _ => _cache.SeatsIn(state),
            };

        /// <summary>Whether a seat state is the one now (nothing a watch covers moved), so it adds nothing to compare.</summary>
        private bool IsNow(SeatState? seats) => seats is null || ReferenceEquals(seats, _cache.SeatsNow);

        /// <summary>
        /// The harms a spot adds to a judged watch (<see cref="WatchHarm.New"/>), with narrowing dropped when the watch is
        /// counted in seats in the state (<see cref="SeatHarm.DropSeatNarrowing"/>). At the Quick stage there is no seat
        /// state for the spot (<paramref name="seats"/> null on a route that uses seats): the seat state now stands in
        /// for it, so the narrowing of a watch counted now is held back for the Seats stage to judge.
        /// </summary>
        private IReadOnlyList<Harm> WatchHarmsNew(AccessWatch w, WatchFacts facts, SeatState? seats)
        {
            var harms = WatchHarm.New(_route.FactsAtStart(w), _cache.FactsNow(w), facts);
            seats ??= _route.UsesSeats ? _cache.SeatsNow : null;
            return seats is null ? harms : SeatHarm.DropSeatNarrowing(harms, seats);
        }

        /// <summary>The seat harms a state adds to what the timetable now has (<see cref="SeatHarm.New"/>).</summary>
        private IReadOnlyList<Harm> SeatHarmsIn(SeatState? seats) =>
            IsNow(seats) ? [] : SeatHarm.New(_route.SeatsAtStart, _cache.SeatsNow, seats!, _cancel);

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
            foreach (var candidate in SwapCandidates(spot))
            {
                _cancel.ThrowIfCancellationRequested();
                var state = _cache.State([(spot.SectionId, spot.Schedule), (candidate.SectionId, candidate.Schedule)]);
                if (Clean(state)) return candidate;
            }
            return null;
        }

        /// <summary>
        /// The possible swap partners of a spot, clean or not (see <see cref="FindSwap"/>): none unless the spot changes
        /// exactly one meeting of the pressed section; then each other section's meeting at the spot's day and start, of
        /// the pressed meeting's length, that can take the pressed meeting's old time. In the timetable's order, then
        /// meeting order. Cheap: no watch is looked at.
        /// </summary>
        private IEnumerable<SwapPartner> SwapCandidates(Spot spot)
        {
            var before = _pressed.Schedule;
            if (spot.Schedule.Count != before.Count || (uint)spot.MeetingIndex >= (uint)before.Count) yield break;
            int changed = 0;
            for (int i = 0; i < before.Count; i++)
                if (spot.Schedule[i].Day != before[i].Day || spot.Schedule[i].StartMinutes != before[i].StartMinutes) changed++;
            if (changed != 1) yield break;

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
                    if (moved.Schedule is { } schedule) yield return new SwapPartner(partner.Id, mi, schedule);
                }
            }
        }
    }
}
