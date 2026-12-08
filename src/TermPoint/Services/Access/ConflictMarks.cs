using TermPoint.Models;

namespace TermPoint.Services.Access;

/// <summary>Why a conflict is marked (Greg, 2026-11-27: tiles show what is, lines show what you could do).</summary>
public enum ConflictMarkKind
{
    /// <summary>
    /// A conflict that one of the watch's suggested moves would clear (<see cref="MoveRanking"/>,
    /// <see cref="ConflictMark.Suggestion"/>). Lines show the best moves only, the same ones as the Access panel, never
    /// every option: the fix-everywhere marks (Q22) and then every fewest-moves option drew more ways to fix a watch as
    /// more problems (Greg, 2026-11-27). Stranded sections are facts drawn on their tiles, not lines.
    /// </summary>
    Suggestion,
    /// <summary>
    /// Conflict switch on only: both sections are in some full slate, so other sections let students get around it.
    /// </summary>
    Harmless,
    /// <summary>
    /// Conflict switch on only, nothing claimed about its cost (Greg, 2026-11-26): there is no full slate, or one of
    /// the pair is stranded, so "students can get around it" would be false.
    /// </summary>
    Plain,
}

/// <summary>One conflict between two sections of different components, and why it is marked.</summary>
/// <param name="Kind">Why the conflict is marked.</param>
/// <param name="A">The first section of the pair.</param>
/// <param name="B">The second section of the pair.</param>
/// <param name="Meetings">The overlapping meeting pairs, for drawing.</param>
/// <param name="Suggestion">For <see cref="ConflictMarkKind.Suggestion"/>: the suggested move whose line this is; otherwise null.</param>
public sealed record ConflictMark(
    ConflictMarkKind Kind,
    Section A,
    Section B,
    IReadOnlyList<MeetingPair> Meetings,
    Suggestion? Suggestion = null);

/// <summary>
/// The conflicts to mark on the grid for one watch, always on the whole watch with no subset and no pins: the lines
/// of its suggested moves (<see cref="Analysis.Suggestions"/>) and, with the watch's conflict switch on, every other conflict
/// between two of its components. Pure and static.
/// </summary>
public static class ConflictMarks
{
    /// <summary>
    /// Marks for a watch (the sections carrying its tag, with its Multi-campus box).
    /// </summary>
    /// <param name="inputs">The semester view.</param>
    /// <param name="watch">The watch.</param>
    /// <param name="markAll">Whether the watch's conflict switch is on (mark all its conflicts).</param>
    /// <param name="keptInPlace">Ids of sections the user has said can't move (never suggested to move); null for none.</param>
    /// <returns>The marks, in group-pair order.</returns>
    public static IReadOnlyList<ConflictMark> For(AccessInputs inputs, AccessWatch watch, bool markAll,
        IReadOnlySet<string>? keptInPlace = null) =>
        For(AccessAnalyzer.Analyze(inputs, watch, keptInPlace: keptInPlace), markAll);

    /// <summary>
    /// Marks for a set of covered sections (see <see cref="For(Analysis, bool, bool)"/>).
    /// </summary>
    /// <param name="inputs">The semester view.</param>
    /// <param name="covered">The sections under analysis.</param>
    /// <param name="multiCampus">Whether Multi-campus is on.</param>
    /// <param name="markAll">Whether the watch's conflict switch is on (mark all its conflicts).</param>
    /// <param name="keptInPlace">Ids of sections the user has said can't move; null for none.</param>
    /// <returns>The marks, in group-pair order.</returns>
    public static IReadOnlyList<ConflictMark> For(
        AccessInputs inputs, IReadOnlyList<Section> covered, bool multiCampus, bool markAll,
        IReadOnlySet<string>? keptInPlace = null) =>
        For(AccessAnalyzer.Analyze(inputs, covered, multiCampus, null, null, keptInPlace: keptInPlace), markAll);

    /// <summary>
    /// Marks for an analysis of a whole watch. A conflict between sections of different components (different
    /// courses, or a lecture and a lab of one course) is marked when it is a line of one of the suggested moves
    /// (<see cref="ConflictMarkKind.Suggestion"/>; the better-ranked suggestion wins a shared pair); with Mark all
    /// conflicts on, every other one too (<see cref="ConflictMarkKind.Harmless"/> when both sections are in some full
    /// slate, else <see cref="ConflictMarkKind.Plain"/>).
    /// </summary>
    /// <param name="analysis">The watch's analysis, with no subset and no pins, made with the sections kept in place.</param>
    /// <param name="markAll">Whether the watch's conflict switch is on (mark all its conflicts).</param>
    /// <param name="showMoves">
    /// Whether the suggested moves are drawn (the open watch's "Show on grid" box, <see cref="AccessState.ShowMovesWatchId"/>).
    /// When false no conflict is a <see cref="ConflictMarkKind.Suggestion"/>; with Mark all on, those pairs are marked
    /// like any other conflict.
    /// </param>
    /// <returns>The marks, in group-pair order; none for a watch that is too large.</returns>
    public static IReadOnlyList<ConflictMark> For(Analysis analysis, bool markAll, bool showMoves = true)
    {
        if (analysis.Health == AccessHealth.TooLarge) return [];
        var groups = analysis.Groups;
        var marks = new List<ConflictMark>();

        var lines = new Dictionary<(string, string), Suggestion>();
        foreach (var suggestion in showMoves ? analysis.Suggestions.Moves : [])
            foreach (var line in suggestion.Lines)
                lines.TryAdd(PairKey(line.A, line.B), suggestion);

        bool Stranded(Section s) => analysis.Roles.GetValueOrDefault(s.Id) == SectionRole.Stranded;

        for (int i = 0; i < groups.Count; i++)
            for (int j = i + 1; j < groups.Count; j++)
                foreach (var s in groups[i].Candidates)
                    foreach (var t in groups[j].Candidates)
                    {
                        var meetings = SectionOverlap.OverlappingMeetings(s, t);
                        if (meetings.Count == 0) continue;
                        if (lines.TryGetValue(PairKey(s, t), out var suggestion))
                            marks.Add(new ConflictMark(ConflictMarkKind.Suggestion, s, t, meetings, suggestion));
                        else if (markAll)
                            marks.Add(new ConflictMark(
                                analysis.HasSlate && !Stranded(s) && !Stranded(t) ? ConflictMarkKind.Harmless : ConflictMarkKind.Plain,
                                s, t, meetings));
                    }
        return marks;
    }

    /// <summary>An order-free key for a pair of sections.</summary>
    private static (string, string) PairKey(Section a, Section b) =>
        string.CompareOrdinal(a.Id, b.Id) < 0 ? (a.Id, b.Id) : (b.Id, a.Id);
}
