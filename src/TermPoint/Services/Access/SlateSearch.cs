using TermPoint.Models;

namespace TermPoint.Services.Access;

/// <summary>The outcome of counting slates.</summary>
/// <param name="Count">How many slates were found (at most the cap). One for an empty set of groups (the empty slate).</param>
/// <param name="Capped">Whether the count stopped at the cap, so the real number may be larger.</param>
/// <param name="UsedSectionIds">
/// Ids of sections that are in at least one slate. Complete even when capped: sections the capped search never
/// reached are each tested by an existence search with the section fixed.
/// </param>
/// <param name="SlatesPerSection">
/// Slates each section was seen in during the counting. Exact when not capped; when capped, a partial tally (and
/// zero for a section found only by the completion step).
/// </param>
public sealed record SlateCountResult(
    int Count,
    bool Capped,
    IReadOnlySet<string> UsedSectionIds,
    IReadOnlyDictionary<string, int> SlatesPerSection);

/// <summary>
/// Searches for slates (rules 16-23): choices of exactly one section from each component group with no two
/// sections that cannot be together. Compatibility is an index-based matrix built once per instance: two sections
/// of different groups are compatible when they have no time conflict (rule 13) and, when the one-campus rule
/// applies, are not in person at different campuses (rule 15). The matrix holds time and campus separately, so
/// <see cref="WithCampusRule"/> switches the rule without rebuilding it. An instance holds no mutable state
/// (each search keeps its scratch data to itself), so it may be shared.
/// </summary>
public sealed class SlateSearch
{
    private readonly IReadOnlyList<ComponentGroup> _groups;
    private readonly Section[] _sections;
    private readonly int[][] _members;
    private readonly int[] _groupOf;
    private readonly bool[][] _timeOk;
    private readonly bool[][] _campusOk;
    private readonly bool _oneCampusRule;
    private readonly Dictionary<string, int> _indexById = new();
    // Sections moved to a free time (WithFree, WithFreed): their time conflicts are set aside. Null for none.
    private readonly bool[]? _freed;
    // Built on first use (Bits).
    private SlateBits? _bits;

    /// <summary>
    /// Builds the compatibility matrix over every candidate of every group.
    /// </summary>
    /// <param name="groups">The component groups, in the stable order slates are listed in.</param>
    /// <param name="oneCampusRule">Whether in-person sections at different campuses are incompatible (Multi-campus off).</param>
    public SlateSearch(IReadOnlyList<ComponentGroup> groups, bool oneCampusRule)
    {
        _groups = groups;
        _oneCampusRule = oneCampusRule;
        var sections = new List<Section>();
        var groupOf = new List<int>();
        _members = new int[groups.Count][];
        for (int g = 0; g < groups.Count; g++)
        {
            _members[g] = new int[groups[g].Candidates.Count];
            for (int k = 0; k < _members[g].Length; k++)
            {
                _members[g][k] = sections.Count;
                _indexById.TryAdd(groups[g].Candidates[k].Id, sections.Count);
                sections.Add(groups[g].Candidates[k]);
                groupOf.Add(g);
            }
        }
        _sections = sections.ToArray();
        _groupOf = groupOf.ToArray();
        int n = _sections.Length;
        _timeOk = new bool[n][];
        _campusOk = new bool[n][];
        for (int i = 0; i < n; i++)
        {
            _timeOk[i] = new bool[n];
            _campusOk[i] = new bool[n];
            Array.Fill(_timeOk[i], true);
            Array.Fill(_campusOk[i], true);
        }
        for (int i = 0; i < n; i++)
            for (int j = i + 1; j < n; j++)
            {
                if (_groupOf[i] == _groupOf[j]) continue;
                _timeOk[i][j] = _timeOk[j][i] = !SectionOverlap.Conflicts(_sections[i], _sections[j]);
                _campusOk[i][j] = _campusOk[j][i] = !CampusRule.Splits(_sections[i], _sections[j]);
            }
    }

    /// <summary>Shares another search's matrix with a different campus rule or set of freed sections.</summary>
    private SlateSearch(SlateSearch other, bool oneCampusRule, bool[]? freed)
    {
        _groups = other._groups;
        _sections = other._sections;
        _members = other._members;
        _groupOf = other._groupOf;
        _timeOk = other._timeOk;
        _campusOk = other._campusOk;
        _indexById = other._indexById;
        _oneCampusRule = oneCampusRule;
        _freed = freed;
    }

    /// <summary>The same groups and matrix with the one-campus rule switched on or off.</summary>
    /// <param name="oneCampusRule">Whether in-person sections at different campuses are incompatible.</param>
    /// <returns>A search on the same matrix; this instance is unchanged.</returns>
    public SlateSearch WithCampusRule(bool oneCampusRule) =>
        oneCampusRule == _oneCampusRule ? this : new SlateSearch(this, oneCampusRule, _freed);

    /// <summary>
    /// The same groups and matrix with one section moved to a free time: its time conflicts are set aside, while the
    /// campus rule still applies to it (a move changes a time, never a campus). The test behind every suggested move
    /// (<see cref="MoveRanking"/>): "free time" means a time when it conflicts with no other section of the groups
    /// searched; instructors, rooms and allowed start times are not checked.
    /// </summary>
    /// <param name="moved">The section moved; when it is not a candidate, the search is unchanged.</param>
    /// <returns>A search on the same matrix; this instance is unchanged.</returns>
    internal SlateSearch WithFree(Section moved)
    {
        int i = IndexOf(moved);
        if (i < 0) return new(this, _oneCampusRule, null);
        var freed = new bool[_sections.Length];
        freed[i] = true;
        return new(this, _oneCampusRule, freed);
    }

    /// <summary>
    /// The same groups and matrix with several sections moved to a free time at once (see <see cref="WithFree"/>):
    /// this search's freed sections plus these. A section moved to a free time conflicts with nothing in time, while
    /// the campus rule still applies to it. Sections that are not candidates are ignored.
    /// </summary>
    /// <param name="sections">The sections to free.</param>
    /// <returns>A search on the same matrix; this instance is unchanged, and is returned itself when nothing new is freed.</returns>
    internal SlateSearch WithFreed(IEnumerable<Section> sections)
    {
        bool[]? freed = null;
        foreach (var section in sections)
        {
            int i = IndexOf(section);
            if (i < 0 || (_freed is not null && _freed[i]) || (freed is not null && freed[i])) continue;
            freed ??= _freed is null ? new bool[_sections.Length] : (bool[])_freed.Clone();
            freed[i] = true;
        }
        return freed is null ? this : new SlateSearch(this, _oneCampusRule, freed);
    }

    /// <summary>How many component groups this search covers.</summary>
    internal int GroupCount => _groups.Count;

    /// <summary>
    /// Counts slates up to a cap, smallest group first, recording which sections appear in some slate and how
    /// many slates each is in. When the cap is reached the used set is completed with existence searches (a
    /// capped search may never have reached a usable section).
    /// </summary>
    /// <param name="cap">The most slates to count; the search stops there.</param>
    /// <returns>The count, whether it was capped, the used sections and per-section tallies.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="cap"/> is less than 1.</exception>
    public SlateCountResult Count(int cap) => Count(cap, AllGroups());

    /// <summary>Counts slates for a subset of the groups (see <see cref="Count(int)"/>).</summary>
    /// <param name="cap">The most slates to count.</param>
    /// <param name="groupIndexes">The groups taking part, by index.</param>
    /// <returns>The count result for those groups.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="cap"/> is less than 1.</exception>
    internal SlateCountResult Count(int cap, IReadOnlyList<int> groupIndexes)
    {
        if (cap < 1) throw new ArgumentOutOfRangeException(nameof(cap), "The cap must be at least 1.");
        int count = 0;
        var per = new int[_sections.Length];
        Walk(groupIndexes, -1, -1, -1, pick =>
        {
            count++;
            foreach (int s in pick) per[s]++;
            return count < cap;
        });
        bool capped = count >= cap;
        var used = new HashSet<string>();
        var tally = new Dictionary<string, int>();
        foreach (int g in groupIndexes)
            foreach (int s in _members[g])
            {
                if (per[s] > 0) { used.Add(_sections[s].Id); tally[_sections[s].Id] = per[s]; }
                else if (capped && Exists(groupIndexes, s, -1, -1)) used.Add(_sections[s].Id);
            }
        return new SlateCountResult(count, capped, used, tally);
    }

    /// <summary>Whether at least one slate exists.</summary>
    /// <returns><c>true</c> when the groups can be filled (always, for no groups).</returns>
    public bool Exists() => Exists(AllGroups(), -1, -1, -1);

    /// <summary>Whether at least one slate exists with one conflict between two sections set aside (rule 33).</summary>
    /// <param name="ignoreA">One section of the pair.</param>
    /// <param name="ignoreB">The other section of the pair.</param>
    /// <returns><c>true</c> when a slate exists once the pair's time conflict is ignored (campus still applies).</returns>
    public bool Exists(Section ignoreA, Section ignoreB) =>
        Exists(AllGroups(), -1, IndexOf(ignoreA), IndexOf(ignoreB));

    /// <summary>Whether at least one slate contains the given section (it is "usable").</summary>
    /// <param name="fixedSection">The section that must be in the slate.</param>
    /// <returns><c>true</c> when such a slate exists; <c>false</c> when none does or the section is not a candidate.</returns>
    public bool ExistsWith(Section fixedSection)
    {
        int f = IndexOf(fixedSection);
        return f >= 0 && Exists(AllGroups(), f, -1, -1);
    }

    /// <summary>
    /// Whether at least one slate contains every given section: each fixes its own group (the test of whether two
    /// sections "can be together", used by the narrowing finder).
    /// </summary>
    /// <param name="fixedSections">The sections that must all be in the slate.</param>
    /// <returns>
    /// <c>true</c> when such a slate exists; <c>false</c> when none does, a section is not a candidate, or two
    /// different sections are of one group.
    /// </returns>
    internal bool ExistsWithAll(IReadOnlyList<Section> fixedSections)
    {
        // The walk picks only sections that can all share a slate, so two fixed sections that cannot share one mean
        // there is none: answered here without setting up a walk (the narrowing check asks this for many pairs that
        // clash outright).
        Span<int> index = fixedSections.Count <= 8 ? stackalloc int[fixedSections.Count] : new int[fixedSections.Count];
        for (int k = 0; k < index.Length; k++)
        {
            index[k] = IndexOf(fixedSections[k]);
            if (index[k] < 0) return false;
            for (int l = 0; l < k; l++)
                if (index[l] != index[k] && (_groupOf[index[l]] == _groupOf[index[k]] || !Compatible(index[l], index[k], -1, -1)))
                    return false;
        }

        var fixedOfGroup = new int[_groups.Count];
        Array.Fill(fixedOfGroup, -1);
        foreach (var section in fixedSections)
        {
            int i = IndexOf(section);
            if (i < 0) return false;
            int g = _groupOf[i];
            if (fixedOfGroup[g] >= 0 && fixedOfGroup[g] != i) return false;
            fixedOfGroup[g] = i;
        }
        return Exists(AllGroups(), -1, -1, -1, fixedOfGroup);
    }

    /// <summary>
    /// One slate that contains every given section (see <see cref="ExistsWithAll"/>): the first the walk finds. The
    /// access guidance keeps it as proof that the sections can be together, so a timetable that changes only sections
    /// outside it needs no new search (<see cref="Guidance.TogetherNow"/>).
    /// </summary>
    /// <param name="fixedSections">The sections that must all be in the slate.</param>
    /// <param name="avoid">Sections the slate must not use (by id; ids that are not candidates are ignored), or null for none.</param>
    /// <returns>The slate, one section per group in walk order; null when none exists, a section is not a candidate, two different sections are of one group, or a fixed section is to be avoided.</returns>
    internal IReadOnlyList<Section>? SlateWithAll(IReadOnlyList<Section> fixedSections, IReadOnlySet<string>? avoid = null)
    {
        var fixedOfGroup = new int[_groups.Count];
        Array.Fill(fixedOfGroup, -1);
        foreach (var section in fixedSections)
        {
            int i = IndexOf(section);
            if (i < 0) return null;
            int g = _groupOf[i];
            if (fixedOfGroup[g] >= 0 && fixedOfGroup[g] != i) return null;
            fixedOfGroup[g] = i;
        }
        bool[]? avoided = null;
        if (avoid is not null)
            foreach (string id in avoid)
                if (_indexById.TryGetValue(id, out int i))
                {
                    if (fixedOfGroup[_groupOf[i]] == i) return null;
                    (avoided ??= new bool[_sections.Length])[i] = true;
                }
        Section[]? slate = null;
        Walk(AllGroups(), -1, -1, -1, pick => { slate = pick.Select(i => _sections[i]).ToArray(); return false; },
            fixedOfGroup: fixedOfGroup, avoided: avoided);
        return slate;
    }

    /// <summary>
    /// Puts sections of this search into group order (the order <see cref="List"/> gives each slate in), as a full
    /// slate found by the walk (which visits the smallest group first) comes back in walk order.
    /// </summary>
    /// <param name="sections">Candidates of this search, at most one per group.</param>
    /// <returns>The same sections, ordered by their group.</returns>
    /// <exception cref="ArgumentException">A section is not a candidate of this search.</exception>
    internal IReadOnlyList<Section> InGroupOrder(IEnumerable<Section> sections) =>
        sections.OrderBy(s => IndexOf(s) is var i && i >= 0 ? _groupOf[i] : throw new ArgumentException("Not a candidate.", nameof(sections)))
            .ToList();

    /// <summary>
    /// The full slate with the least total price, when that total is under a limit. Each section has a price; a slate
    /// costs the sum of its sections' prices. This is the "pricing" step of the seat check's column generation: the
    /// slates are far too many to list, so the seat program asks only for the one slate that would help it most.
    /// Depth-first branch and bound over the groups, smallest group first like the walk; in each group the sections
    /// are tried cheapest first (equal prices keep their group order), and a branch is dropped once its sum plus the
    /// cheapest section of every group still to fill cannot beat the best slate so far. Compatibility is exactly the
    /// walk's: time, the campus rule and freed sections. The answer is the first slate found at the least total, so it
    /// is the same every time.
    /// </summary>
    /// <param name="priceOf">The price of a candidate section by its id; never negative.</param>
    /// <param name="below">The slate must cost strictly less than this.</param>
    /// <returns>The slate, one section per group in group order; null when no full slate costs less than <paramref name="below"/>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="priceOf"/> is null.</exception>
    internal IReadOnlyList<Section>? CheapestSlate(Func<string, double> priceOf, double below)
    {
        ArgumentNullException.ThrowIfNull(priceOf);
        var price = new double[_sections.Length];
        for (int i = 0; i < price.Length; i++) price[i] = priceOf(_sections[i].Id);

        int[] order = Enumerable.Range(0, _groups.Count).OrderBy(g => _members[g].Length).ToArray();
        var byPrice = order.Select(g => _members[g].OrderBy(s => price[s]).ToArray()).ToArray();
        // restMin[d]: the cheapest the groups from depth d on can possibly add.
        var restMin = new double[order.Length + 1];
        for (int d = order.Length - 1; d >= 0; d--)
            restMin[d] = restMin[d + 1] + (byPrice[d].Length == 0 ? 0 : price[byPrice[d][0]]);

        var pick = new int[order.Length];
        int[]? bestPick = null;
        double best = below;

        void Recurse(int depth, double sum)
        {
            if (depth == order.Length)
            {
                if (sum < best) { best = sum; bestPick = (int[])pick.Clone(); }
                return;
            }
            foreach (int s in byPrice[depth])
            {
                if (sum + price[s] + restMin[depth + 1] >= best) break;   // the rest of this group costs at least as much
                bool ok = true;
                for (int d = 0; d < depth; d++)
                    if (!Compatible(pick[d], s, -1, -1)) { ok = false; break; }
                if (!ok) continue;
                pick[depth] = s;
                Recurse(depth + 1, sum + price[s]);
            }
        }

        Recurse(0, 0);
        if (bestPick is null) return null;
        var slate = new Section[_groups.Count];
        for (int d = 0; d < order.Length; d++) slate[order[d]] = _sections[bestPick[d]];
        return slate;
    }

    /// <summary>
    /// A text that says which candidates can never be in one slate together under this search's rules: every pair of
    /// candidates of different groups that is not compatible (a time clash, the one-campus rule, less any freed
    /// section), as two ids with the smaller first, the pairs sorted. Two searches with the same candidates in the same
    /// groups and the same signature have the same full slates, whatever order the sections were given in; the seat
    /// check's memo is keyed on it (<see cref="Guidance.SeatKeys"/>).
    /// </summary>
    /// <returns>The signature; empty when nothing clashes.</returns>
    internal string ClashSignature()
    {
        var pairs = new List<string>();
        for (int i = 0; i < _sections.Length; i++)
            for (int j = i + 1; j < _sections.Length; j++)
            {
                if (_groupOf[i] == _groupOf[j] || Compatible(i, j, -1, -1)) continue;
                string a = _sections[i].Id, b = _sections[j].Id;
                pairs.Add(string.CompareOrdinal(a, b) <= 0 ? a + "," + b : b + "," + a);
            }
        pairs.Sort(StringComparer.Ordinal);
        return string.Join(';', pairs);
    }

    /// <summary>
    /// A full slate made from another one by swapping out some sections: each listed section of
    /// <paramref name="slateIds"/> is replaced by a section of its own group (itself first, then the group's others in
    /// order) that fits every other pick, one group at a time. The result is checked whole, so it is always a full
    /// slate; null when a swap finds nothing that fits (a search may still find a slate). Used to keep a proof slate
    /// after a drop moves one of its sections (<see cref="Guidance.TogetherNow"/>).
    /// </summary>
    /// <param name="slateIds">The slate: one section id per group.</param>
    /// <param name="changedIds">The sections to swap out where they are in the slate.</param>
    /// <returns>The slate, one section per group in group order, or null.</returns>
    internal IReadOnlyList<Section>? Repaired(IReadOnlySet<string> slateIds, IReadOnlySet<string> changedIds)
    {
        if (_freed is not null || slateIds.Count != _groups.Count) return null;
        var pick = new int[_groups.Count];
        Array.Fill(pick, -1);
        foreach (string id in slateIds)
        {
            if (!_indexById.TryGetValue(id, out int i) || pick[_groupOf[i]] >= 0) return null;
            pick[_groupOf[i]] = i;
        }
        var open = new List<int>();
        for (int g = 0; g < pick.Length; g++)
            if (changedIds.Contains(_sections[pick[g]].Id)) open.Add(g);
        var was = open.ToDictionary(g => g, g => pick[g]);
        foreach (int g in open) pick[g] = -1;
        foreach (int g in open)
        {
            int found = -1;
            foreach (int s in _members[g].OrderBy(s => s == was[g] ? 0 : 1))
            {
                bool fits = true;
                for (int h = 0; h < pick.Length && fits; h++)
                    if (h != g && pick[h] >= 0 && !Compatible(pick[h], s, -1, -1)) fits = false;
                if (fits) { found = s; break; }
            }
            if (found < 0) return null;
            pick[g] = found;
        }
        for (int g = 0; g < pick.Length; g++)
            for (int h = g + 1; h < pick.Length; h++)
                if (!Compatible(pick[g], pick[h], -1, -1)) return null;
        return pick.Select(i => _sections[i]).ToList();
    }

    /// <summary>
    /// Whether another search has the same candidates in the same groups and order, the same campus rule and no freed
    /// sections in either: then the two differ at most in which candidates conflict in time.
    /// </summary>
    /// <param name="other">The other search.</param>
    /// <returns><c>true</c> when the candidates, groups, campus rule match and neither has freed sections.</returns>
    internal bool SameCandidatesAs(SlateSearch other)
    {
        if (_freed is not null || other._freed is not null || _oneCampusRule != other._oneCampusRule) return false;
        if (_sections.Length != other._sections.Length || _groups.Count != other._groups.Count) return false;
        for (int i = 0; i < _sections.Length; i++)
            if (_groupOf[i] != other._groupOf[i] || !string.Equals(_sections[i].Id, other._sections[i].Id, StringComparison.Ordinal))
                return false;
        return true;
    }

    /// <summary>
    /// Whether at least one slate contains <paramref name="fixedSection"/> once one conflict is set aside: the test
    /// of rule 33 for a stranded section (an existence search with the section fixed, not a full recount).
    /// </summary>
    /// <param name="fixedSection">The section that must be in the slate.</param>
    /// <param name="ignoreA">One section of the ignored pair.</param>
    /// <param name="ignoreB">The other section of the ignored pair.</param>
    /// <returns><c>true</c> when such a slate exists.</returns>
    public bool ExistsWith(Section fixedSection, Section ignoreA, Section ignoreB)
    {
        int f = IndexOf(fixedSection);
        return f >= 0 && Exists(AllGroups(), f, IndexOf(ignoreA), IndexOf(ignoreB));
    }

    /// <summary>Whether some filling of the given groups contains <paramref name="fixedSection"/> (a partial slate with it).</summary>
    /// <param name="fixedSection">The section that must be in the filling; its group must be among <paramref name="groupIndexes"/>.</param>
    /// <param name="groupIndexes">The groups taking part, by index.</param>
    /// <returns><c>true</c> when such a filling exists; <c>false</c> when none does, the section is not a candidate, or its group is not taking part.</returns>
    internal bool ExistsWith(Section fixedSection, IReadOnlyList<int> groupIndexes)
    {
        int f = IndexOf(fixedSection);
        return f >= 0 && groupIndexes.Contains(_groupOf[f]) && Exists(groupIndexes, f, -1, -1);
    }

    /// <summary>Whether some filling of just the given groups exists (a partial slate, rule 17), however they were chosen.</summary>
    /// <param name="groupIndexes">The groups taking part, by index; none is always fillable.</param>
    /// <returns><c>true</c> when those groups can be filled together.</returns>
    internal bool ExistsForGroups(IReadOnlyList<int> groupIndexes) => Exists(groupIndexes, -1, -1, -1);

    /// <summary>Whether a slate exists for only the groups of the given courses (a "partial slate", rule 17).</summary>
    /// <param name="courseIds">The courses taking part.</param>
    /// <returns><c>true</c> when those courses' groups can be filled together.</returns>
    public bool ExistsForCourses(IReadOnlyCollection<string> courseIds) =>
        Exists(GroupIndexesOf(courseIds), -1, -1, -1);

    /// <summary>
    /// Whether every group except <paramref name="skipGroups"/> can be filled together: with those groups' sections
    /// moved somewhere free, would a full slate exist? The test behind the fewest sections to move
    /// (<see cref="FewestMoves"/>).
    /// </summary>
    /// <param name="skipGroups">The groups left out, by index.</param>
    /// <returns><c>true</c> when the other groups can be filled.</returns>
    internal bool ExistsWithout(IReadOnlyCollection<int> skipGroups) =>
        Exists(Without(skipGroups), -1, -1, -1);

    /// <summary>Every group index except those in <paramref name="skipGroups"/>, ascending.</summary>
    internal int[] Without(IReadOnlyCollection<int> skipGroups) =>
        AllGroups().Where(g => !skipGroups.Contains(g)).ToArray();

    /// <summary>
    /// The fewest time conflicts <paramref name="mover"/> can have with a filling of every group except
    /// <paramref name="skipGroups"/>: the conflicts that moving it to a free time would clear. The filling's sections
    /// must all fit together, and when the one-campus rule applies each must be on a campus the mover can share
    /// (moving changes a time, never a campus). Branch and bound, smallest group first; it stops as soon as it finds
    /// a filling with <paramref name="floor"/> conflicts, which the caller knows to be the least possible.
    /// </summary>
    /// <param name="mover">The section that would move; its own group must be among <paramref name="skipGroups"/>.</param>
    /// <param name="skipGroups">The groups left out of the filling, by index.</param>
    /// <param name="mustUse">A section the filling must use, or null.</param>
    /// <param name="floor">The fewest conflicts any filling can have (1 when there is no full slate).</param>
    /// <returns>The fewest conflicts; -1 when no such filling exists, or the mover is not a candidate of a skipped group.</returns>
    internal int FewestConflictsOf(Section mover, IReadOnlyCollection<int> skipGroups, Section? mustUse, int floor)
    {
        int m = IndexOf(mover);
        if (m < 0 || !skipGroups.Contains(_groupOf[m])) return -1;
        int f = mustUse is null ? -1 : IndexOf(mustUse);
        if (mustUse is not null && (f < 0 || skipGroups.Contains(_groupOf[f]))) return -1;
        int fixedGroup = f >= 0 ? _groupOf[f] : -1;
        int[] order = AllGroups().Where(g => !skipGroups.Contains(g))
            .OrderBy(g => g == fixedGroup ? 0 : _members[g].Length).ToArray();
        var pick = new int[order.Length];
        int best = int.MaxValue;

        // Returns false to stop the whole search (a filling at the floor was found).
        bool Recurse(int depth, int cost)
        {
            if (cost >= best) return true;
            if (depth == order.Length) { best = cost; return cost > floor; }
            int g = order[depth];
            foreach (int s in _members[g])
            {
                if (g == fixedGroup && s != f) continue;
                if (_oneCampusRule && !_campusOk[m][s]) continue;
                bool ok = true;
                for (int d = 0; d < depth; d++)
                    if (!Compatible(pick[d], s, -1, -1)) { ok = false; break; }
                if (!ok) continue;
                pick[depth] = s;
                if (!Recurse(depth + 1, cost + (_timeOk[m][s] ? 0 : 1))) return false;
            }
            return true;
        }

        Recurse(0, 0);
        return best == int.MaxValue ? -1 : best;
    }

    /// <summary>The indexes of the groups belonging to the given courses.</summary>
    /// <param name="courseIds">The courses.</param>
    /// <returns>Group indexes, ascending.</returns>
    internal int[] GroupIndexesOf(IReadOnlyCollection<string> courseIds) =>
        Enumerable.Range(0, _groups.Count).Where(g => courseIds.Contains(_groups[g].CourseId)).ToArray();

    /// <summary>
    /// Lists slates in the stable order (Q34): groups in the order given (course, then component), sections by
    /// code within a group, so the first slate is the lexicographically first.
    /// </summary>
    /// <param name="cap">The most slates to list.</param>
    /// <returns>Slates, each one section per group in group order; at most <paramref name="cap"/> of them.</returns>
    public IReadOnlyList<IReadOnlyList<Section>> List(int cap)
    {
        var result = new List<IReadOnlyList<Section>>();
        if (cap < 1) return result;
        Walk(AllGroups(), -1, -1, -1, pick =>
        {
            result.Add(pick.Select(i => _sections[i]).ToList());
            return result.Count < cap;
        }, smallestFirst: false);
        return result;
    }

    /// <summary>
    /// Whether some section ids make a full slate of this search: exactly one candidate per group (every group filled,
    /// none twice), every pair compatible under this search's rules (time, the campus rule and freed sections, exactly
    /// as <see cref="Walk"/> and <see cref="List"/> judge them). The ids may be in any order. Used to check that a slate
    /// remembered from another timetable of the same route (a seed of the seat check) is still a slate here.
    /// </summary>
    /// <param name="ids">The section ids.</param>
    /// <returns><c>true</c> when they are a full slate; <c>false</c> for an id that is not a candidate, a group missing or filled twice, or a clashing pair.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="ids"/> is null.</exception>
    internal bool IsFullSlate(IReadOnlyList<string> ids)
    {
        ArgumentNullException.ThrowIfNull(ids);
        if (ids.Count != _groups.Count) return false;
        var picks = new int[ids.Count];
        var filled = new bool[_groups.Count];
        for (int k = 0; k < ids.Count; k++)
        {
            if (!_indexById.TryGetValue(ids[k], out int i)) return false;
            if (filled[_groupOf[i]]) return false;
            filled[_groupOf[i]] = true;
            picks[k] = i;
        }
        for (int a = 0; a < picks.Length; a++)
            for (int b = a + 1; b < picks.Length; b++)
                if (!Compatible(picks[a], picks[b], -1, -1)) return false;
        return true;
    }

    /// <summary>The component groups this search runs over, in the order they were given (a section's group is the one whose candidates hold it).</summary>
    internal IReadOnlyList<ComponentGroup> Groups => _groups;

    /// <summary>The candidate section with an id, as this search holds it, or null when it is not a candidate.</summary>
    /// <param name="id">The section id.</param>
    /// <returns>The section, or null.</returns>
    internal Section? Candidate(string id) => _indexById.TryGetValue(id, out int i) ? _sections[i] : null;

    /// <summary>The index of a candidate section, or -1 when it is not one.</summary>
    private int IndexOf(Section section) => _indexById.TryGetValue(section.Id, out int i) ? i : -1;

    /// <summary>How many candidate sections there are, over every group (the range of the candidate indexes the index-based members below take).</summary>
    internal int CandidateCount => _sections.Length;

    /// <summary>The section at a candidate index.</summary>
    /// <param name="index">A candidate index, 0 to <see cref="CandidateCount"/> - 1.</param>
    /// <returns>The section.</returns>
    /// <exception cref="IndexOutOfRangeException"><paramref name="index"/> is out of range.</exception>
    internal Section SectionAt(int index) => _sections[index];

    /// <summary>The group a candidate index belongs to.</summary>
    /// <param name="index">A candidate index.</param>
    /// <returns>The group's index, 0 to <see cref="GroupCount"/> - 1.</returns>
    /// <exception cref="IndexOutOfRangeException"><paramref name="index"/> is out of range.</exception>
    internal int GroupOfIndex(int index) => _groupOf[index];

    /// <summary>The candidate indexes of a group, in the group's candidate order. The array is shared: do not change it.</summary>
    /// <param name="group">A group index.</param>
    /// <returns>The members' candidate indexes.</returns>
    /// <exception cref="IndexOutOfRangeException"><paramref name="group"/> is out of range.</exception>
    internal int[] MembersOf(int group) => _members[group];

    /// <summary>The candidate index of a section id.</summary>
    /// <param name="id">The section id.</param>
    /// <returns>The index; -1 when the id is not a candidate.</returns>
    internal int IndexOfId(string id) => _indexById.TryGetValue(id, out int i) ? i : -1;

    /// <summary>
    /// This search's bit sets (<see cref="SlateBits"/>), for the typical signup's many existence questions. Built on
    /// first use with this search's own rules (time, campus rule, freed sections), then kept.
    /// </summary>
    internal SlateBits Bits => LazyInitializer.EnsureInitialized(ref _bits,
        () => new SlateBits(_sections.Length, _groupOf, _groups.Count, (i, j) => Compatible(i, j, -1, -1)));

    /// <summary>Whether two candidates of different groups may share a slate (time, the campus rule and freed sections, as the walk judges them).</summary>
    /// <param name="a">A candidate index.</param>
    /// <param name="b">Another group's candidate index.</param>
    /// <returns><c>true</c> when they may.</returns>
    internal bool FitTogether(int a, int b) => Compatible(a, b, -1, -1);

    /// <summary>
    /// Whether a candidate can take a group's place in a full slate: it may share a slate (time, the campus rule and
    /// freed sections, as the walk judges them) with the slate's pick of every other group. When it can, the slate with
    /// it swapped in is itself a full slate, so the typical signup knows the candidate can still finish without a search.
    /// </summary>
    /// <param name="candidate">The candidate index to put in; it must be a member of <paramref name="group"/>.</param>
    /// <param name="group">The group whose pick is replaced.</param>
    /// <param name="slate">A full slate: the picked candidate index of each group.</param>
    /// <returns><c>true</c> when the candidate fits beside every other pick of the slate.</returns>
    internal bool FitsInSlate(int candidate, int group, int[] slate)
    {
        for (int g = 0; g < slate.Length; g++)
            if (g != group && !Compatible(candidate, slate[g], -1, -1)) return false;
        return true;
    }


    /// <summary>All group indexes in order.</summary>
    private int[] AllGroups() => Enumerable.Range(0, _groups.Count).ToArray();

    /// <summary>Existence search (a walk that stops at the first slate).</summary>
    private bool Exists(IReadOnlyList<int> groupIndexes, int fixedSection, int ignoreA, int ignoreB,
        int[]? fixedOfGroup = null)
    {
        bool found = false;
        Walk(groupIndexes, fixedSection, ignoreA, ignoreB, _ => { found = true; return false; },
            fixedOfGroup: fixedOfGroup);
        return found;
    }

    /// <summary>Whether two sections of different groups may share a slate.</summary>
    private bool Compatible(int i, int j, int ignoreA, int ignoreB)
    {
        bool timeOk = _timeOk[i][j] || (_freed is not null && (_freed[i] || _freed[j]))
            || (ignoreA >= 0 && ((i == ignoreA && j == ignoreB) || (i == ignoreB && j == ignoreA)));
        return timeOk && (!_oneCampusRule || _campusOk[i][j]);
    }

    /// <summary>
    /// Depth-first walk over the groups, one section per group, pruning incompatible picks.
    /// </summary>
    /// <param name="groupIndexes">The groups taking part.</param>
    /// <param name="fixedSection">A section index that must be picked (its group has only it), or -1.</param>
    /// <param name="ignoreA">First section of a pair whose time conflict is set aside, or -1.</param>
    /// <param name="ignoreB">Second section of that pair, or -1.</param>
    /// <param name="onSlate">Called with the picked section indexes (in walk order) for each slate; return <c>false</c> to stop.</param>
    /// <param name="smallestFirst">Visit the smallest group first (fast pruning); <c>false</c> keeps the given order.</param>
    /// <param name="fixedOfGroup">
    /// For each group, the section index it must pick or -1 (several groups may be fixed at once); null for none.
    /// Used instead of <paramref name="fixedSection"/>, never together with it.
    /// </param>
    /// <param name="avoided">For each section index, whether it must not be picked; null for none.</param>
    private void Walk(IReadOnlyList<int> groupIndexes, int fixedSection, int ignoreA, int ignoreB,
        Func<int[], bool> onSlate, bool smallestFirst = true, int[]? fixedOfGroup = null, bool[]? avoided = null)
    {
        int fixedGroup = fixedSection >= 0 ? _groupOf[fixedSection] : -1;
        int[] order = smallestFirst
            ? groupIndexes.OrderBy(g => g == fixedGroup || (fixedOfGroup is not null && fixedOfGroup[g] >= 0) ? 1 : _members[g].Length).ToArray()
            : groupIndexes.ToArray();
        var pick = new int[order.Length];

        bool Recurse(int depth)
        {
            if (depth == order.Length) return onSlate(pick);
            int g = order[depth];
            foreach (int s in _members[g])
            {
                if (g == fixedGroup && s != fixedSection) continue;
                if (fixedOfGroup is not null && fixedOfGroup[g] >= 0 && s != fixedOfGroup[g]) continue;
                if (avoided is not null && avoided[s]) continue;
                bool ok = true;
                for (int d = 0; d < depth; d++)
                    if (!Compatible(pick[d], s, ignoreA, ignoreB)) { ok = false; break; }
                if (!ok) continue;
                pick[depth] = s;
                if (!Recurse(depth + 1)) return false;
            }
            return true;
        }

        Recurse(0);
    }
}
