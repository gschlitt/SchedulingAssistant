using TermPoint.Models;

namespace TermPoint.Services.Access.Guidance;

/// <summary>
/// The fewest-moves search with iterative deepening: the fewest sections to move to a free time (campus kept) so a
/// watch has a full slate. Pure and static; a port of the access-route wireframe's <c>fewest</c>.
///
/// <para><b>Why a knot.</b> A knot is a set of courses whose groups cannot be filled together. Any fix must free a
/// section of the knot's courses, so branching on any one knot finds every fix; the smallest knot keeps the branching
/// narrow. The smallest is the first of one, two or three courses that fails (ties: fewest candidate sections, then
/// first in course order); when no set of three or fewer fails, a greedy minimal knot (start from every course, drop
/// each course, in order, whose removal still leaves the rest failing).</para>
///
/// <para><b>Why it is fast enough.</b> Course sets are bit masks (courses are numbered by first appearance in the
/// groups; at most <see cref="AccessAnalyzer.MaxCourses"/>, never masks over sections or groups). Whether a set of
/// courses can be filled is remembered per freed set, and each freed set's search is built once. A lower bound
/// prunes a branch when more disjoint knots of one or two courses remain than moves are left. Each freed set is
/// expanded once per depth (the order sections were freed in does not matter).</para>
/// </summary>
internal static class DeepFewestMoves
{
    /// <summary>The most courses a search can number (masks are 64-bit).</summary>
    private const int MaxCourseCount = 62;

    /// <summary>
    /// Fewest sections to free (campus kept) for a full slate, smallest knot first, iterative deepening to
    /// <paramref name="limit"/>; every best plan up to <paramref name="maxPlans"/>. Only sections with a time are
    /// ever freed. When <paramref name="search"/> already has sections freed, they stay freed and cost nothing.
    /// </summary>
    /// <param name="groups">The watch's component groups.</param>
    /// <param name="search">The slate search over those groups.</param>
    /// <param name="limit">The most moves to look for.</param>
    /// <param name="maxPlans">The most plans to return.</param>
    /// <returns>
    /// The moves (0 with a full slate already, or no groups; null when over the limit or impossible) and the plans,
    /// each a sorted (ordinal) list of section ids, in the order they were found.
    /// </returns>
    /// <exception cref="ArgumentException">The groups hold more than 62 courses.</exception>
    internal static (int? Moves, IReadOnlyList<IReadOnlyList<string>> Plans) Find(
        IReadOnlyList<ComponentGroup> groups, SlateSearch search, int limit, int maxPlans)
    {
        if (groups.Count == 0 || search.Exists()) return (0, new List<IReadOnlyList<string>> { Array.Empty<string>() });
        var run = new Run(groups, search);
        for (int depth = 0; depth <= limit; depth++)
        {
            var plans = run.PlansAt(depth, maxPlans);
            if (plans.Count > 0) return (depth, plans);
        }
        return (null, []);
    }

    /// <summary>The searches of one <see cref="Find"/> call: the numbering of courses and the per-freed-set caches.</summary>
    private sealed class Run
    {
        private readonly IReadOnlyList<ComponentGroup> _groups;
        private readonly SlateSearch _search;
        private readonly Dictionary<string, Section> _sectionById = new(StringComparer.Ordinal);
        private readonly int[] _courseOfGroup;
        private readonly List<int>[] _groupsOfCourse;
        private readonly int _courses;
        private readonly long _all;
        private readonly Dictionary<string, FreedState> _states = new(StringComparer.Ordinal);

        /// <summary>Numbers the courses by first appearance and indexes the sections.</summary>
        /// <param name="groups">The component groups.</param>
        /// <param name="search">The search over them.</param>
        public Run(IReadOnlyList<ComponentGroup> groups, SlateSearch search)
        {
            _groups = groups;
            _search = search;
            var index = new Dictionary<string, int>(StringComparer.Ordinal);
            _courseOfGroup = new int[groups.Count];
            var byCourse = new List<List<int>>();
            for (int g = 0; g < groups.Count; g++)
            {
                if (!index.TryGetValue(groups[g].CourseId, out int c))
                {
                    c = index.Count;
                    index[groups[g].CourseId] = c;
                    byCourse.Add([]);
                }
                _courseOfGroup[g] = c;
                byCourse[c].Add(g);
                foreach (var s in groups[g].Candidates) _sectionById.TryAdd(s.Id, s);
            }
            _courses = index.Count;
            if (_courses > MaxCourseCount)
                throw new ArgumentException($"At most {MaxCourseCount} courses can be searched together.", nameof(groups));
            _groupsOfCourse = byCourse.ToArray();
            _all = (1L << _courses) - 1;
        }

        /// <summary>The search for one freed set, with what is known of which course sets can be filled in it.</summary>
        private sealed class FreedState
        {
            public required SlateSearch Search { get; init; }
            public Dictionary<long, bool> CanFill { get; } = new();
        }

        /// <summary>Every plan of exactly <paramref name="depth"/> moves (a full slate with that many sections freed), up to a cap.</summary>
        public List<IReadOnlyList<string>> PlansAt(int depth, int maxPlans)
        {
            var plans = new List<IReadOnlyList<string>>();
            var seenPlans = new HashSet<string>(StringComparer.Ordinal);
            var expanded = new HashSet<string>(StringComparer.Ordinal);

            void Dfs(List<string> freed, int left)
            {
                if (plans.Count >= maxPlans) return;
                var state = StateOf(freed);
                if (CanFill(state, _all))
                {
                    var plan = freed.Order(StringComparer.Ordinal).ToList();
                    if (seenPlans.Add(KeyOf(plan))) plans.Add(plan);
                    return;
                }
                if (left == 0) return;
                if (!expanded.Add(KeyOf(freed.Order(StringComparer.Ordinal)))) return;

                long used = 0;
                int disjoint = 0;
                foreach (long knot in SmallKnots(state))
                    if ((knot & used) == 0) { disjoint++; used |= knot; }
                if (disjoint > left) return;

                foreach (int g in GroupsOf(SmallestKnot(state)))
                    foreach (var candidate in _groups[g].Candidates)
                    {
                        if (!WatchSearch.HasTime(candidate) || freed.Contains(candidate.Id)) continue;
                        freed.Add(candidate.Id);
                        Dfs(freed, left - 1);
                        freed.RemoveAt(freed.Count - 1);
                        if (plans.Count >= maxPlans) return;
                    }
            }

            Dfs([], depth);
            return plans;
        }

        /// <summary>The search for a freed set, built once.</summary>
        private FreedState StateOf(List<string> freed)
        {
            string key = KeyOf(freed.Order(StringComparer.Ordinal));
            if (!_states.TryGetValue(key, out var state))
            {
                state = new FreedState { Search = _search.WithFreed(freed.Select(id => _sectionById[id])) };
                _states[key] = state;
            }
            return state;
        }

        private static string KeyOf(IEnumerable<string> sortedIds) => string.Join('\u001f', sortedIds);

        /// <summary>The group indexes of a set of courses, ascending.</summary>
        private List<int> GroupsOf(long courseMask)
        {
            var result = new List<int>();
            for (int g = 0; g < _groups.Count; g++)
                if ((courseMask & (1L << _courseOfGroup[g])) != 0) result.Add(g);
            return result;
        }

        /// <summary>Whether the given courses' groups can be filled together in a freed set (remembered).</summary>
        private bool CanFill(FreedState state, long courseMask)
        {
            if (!state.CanFill.TryGetValue(courseMask, out bool ok))
            {
                ok = state.Search.ExistsForGroups(GroupsOf(courseMask));
                state.CanFill[courseMask] = ok;
            }
            return ok;
        }

        /// <summary>Knots of one or two courses (no knot containing a smaller one), for the lower bound.</summary>
        private List<long> SmallKnots(FreedState state)
        {
            var knots = new List<long>();
            for (int i = 0; i < _courses; i++)
                if (!CanFill(state, 1L << i)) knots.Add(1L << i);
            for (int i = 0; i < _courses; i++)
                for (int j = i + 1; j < _courses; j++)
                {
                    long mask = (1L << i) | (1L << j);
                    if (knots.Any(k => (k & mask) == k)) continue;
                    if (!CanFill(state, mask)) knots.Add(mask);
                }
            return knots;
        }

        /// <summary>The smallest knot (see the class remarks); the caller has checked that not every course can be filled.</summary>
        private long SmallestKnot(FreedState state)
        {
            for (int k = 1; k <= Math.Min(3, _courses); k++)
            {
                long best = 0;
                int bestSize = int.MaxValue;
                foreach (var combo in Combinations(_courses, k))
                {
                    long mask = 0;
                    foreach (int c in combo) mask |= 1L << c;
                    if (CanFill(state, mask)) continue;
                    int size = GroupsOf(mask).Sum(g => _groups[g].Candidates.Count);
                    if (size < bestSize) { best = mask; bestSize = size; }
                }
                if (best != 0) return best;
            }
            long knot = _all;
            for (int c = 0; c < _courses; c++)
            {
                long without = knot & ~(1L << c);
                if (without != 0 && !CanFill(state, without)) knot = without;
            }
            return knot;
        }

        /// <summary>The k-element subsets of 0..n-1 in lexicographic order.</summary>
        private static IEnumerable<int[]> Combinations(int n, int k)
        {
            var pick = new int[k];
            IEnumerable<int[]> Go(int at, int from)
            {
                if (at == k) { yield return (int[])pick.Clone(); yield break; }
                for (int i = from; i <= n - (k - at); i++)
                {
                    pick[at] = i;
                    foreach (var c in Go(at + 1, i + 1)) yield return c;
                }
            }
            return Go(0, 0);
        }
    }
}
