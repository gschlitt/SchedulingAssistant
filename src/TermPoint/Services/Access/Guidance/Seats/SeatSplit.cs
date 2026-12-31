using System.Text;
using TermPoint.Models;

namespace TermPoint.Services.Access.Guidance;

/// <summary>
/// One capped section's seats split by its reserves (designs/access-guidance/reserves.md): the open seats every watch
/// shares, and the seats held for each watch whose tag a counting reserve is linked to. Immutable; pure data.
/// <para>A watch with no reserve here may take only the open seats. A watch with an ordinary reserve may take its held
/// seats and the open seats; with a Maximum, only its held seats. Seats held for students in no watch (a reserve with
/// no tag, or linked to a tag that is not a watch) and for watches outside the question are in neither: nobody counted
/// may take them, which is what makes a watch counted alone unable to use seats held for others.</para>
/// </summary>
internal sealed class SeatSplit
{
    private readonly IReadOnlyDictionary<string, (int Seats, bool Maximum)> _held;

    /// <summary>The section's whole seats (<see cref="AccessInputs.SeatsOf"/>).</summary>
    public int Seats { get; }

    /// <summary>The open seats: the whole seats less every counting reserve, never below 0. Overage seats are open seats.</summary>
    public int Open { get; }

    /// <summary>The watches with seats held for them here, ordinal by id.</summary>
    public IReadOnlyList<string> HeldWatchIds { get; }

    /// <summary>True when no reserve counts here: every watch may take every seat, as before reserves.</summary>
    public bool IsPlain => _held.Count == 0 && Open == Seats;

    private SeatSplit(int seats, int open, IReadOnlyDictionary<string, (int Seats, bool Maximum)> held)
    {
        Seats = seats;
        Open = open;
        _held = held;
        HeldWatchIds = held.Keys.Order(StringComparer.Ordinal).ToList();
    }

    /// <summary>The seats held for a watch here.</summary>
    /// <param name="watchId">The watch's tag id.</param>
    /// <returns>The held seats; 0 when none.</returns>
    public int HeldFor(string watchId) => _held.TryGetValue(watchId, out var h) ? h.Seats : 0;

    /// <summary>Whether a watch's reserve here is a Maximum: its students may take its held seats and no open seat.</summary>
    /// <param name="watchId">The watch's tag id.</param>
    /// <returns><c>true</c> for a Maximum.</returns>
    public bool IsMaximumFor(string watchId) => _held.TryGetValue(watchId, out var h) && h.Maximum;

    /// <summary>Whether a watch's students may take the open seats here (every watch but one with a Maximum).</summary>
    /// <param name="watchId">The watch's tag id.</param>
    /// <returns><c>true</c> when they may.</returns>
    public bool TakesOpen(string watchId) => !IsMaximumFor(watchId);

    /// <summary>The most seats a watch's students could take here with no other watch present.</summary>
    /// <param name="watchId">The watch's tag id.</param>
    /// <returns>Its held seats, plus the open seats unless its reserve is a Maximum.</returns>
    public int SeatsFor(string watchId) => HeldFor(watchId) + (TakesOpen(watchId) ? Open : 0);

    /// <summary>The most seats some watches' students could take here together, with no other watch present.</summary>
    /// <param name="watchIds">The watches' tag ids.</param>
    /// <returns>The seats held for any of them, plus the open seats unless every one of them has a Maximum here.</returns>
    public int SeatsForAny(IEnumerable<string> watchIds)
    {
        int held = 0;
        bool open = false;
        foreach (var id in watchIds.Distinct(StringComparer.Ordinal)) { held += HeldFor(id); open |= TakesOpen(id); }
        return held + (open ? Open : 0);
    }

    /// <summary>The split as text for the seat memo's keys: empty when plain, so keys without reserves are unchanged.</summary>
    /// <returns>The text.</returns>
    public string KeyText()
    {
        if (IsPlain) return "";
        var text = new StringBuilder("/").Append(Open);
        foreach (var id in HeldWatchIds)
            text.Append(',').Append(id).Append(':').Append(HeldFor(id)).Append(IsMaximumFor(id) ? "!" : "");
        return text.ToString();
    }

    /// <summary>
    /// Splits a capped section's seats by its reserves. Which reserves count:
    /// <list type="bullet">
    ///   <item>a Maximum always counts;</item>
    ///   <item>a reserve with no tag, or linked to a tag that is not a watch, always counts (the scheduler doesn't place those students);</item>
    ///   <item>an ordinary reserve linked to a watch counts unless the scheduler places the students of that watch and of
    ///         every other watch on the section (none of them has "Students choose their own sections"): then there is no
    ///         race for seats and it is ignored.</item>
    /// </list>
    /// Two reserves of one section linked to the same watch add up, and are a Maximum if either is. A reserve of 0 seats
    /// or fewer is ignored.
    /// </summary>
    /// <param name="inputs">The timetable: the section's seats and the seat rules (each reserve's tag, every watch).</param>
    /// <param name="section">The section.</param>
    /// <returns>The split; null when the section has no cap (its reserves are ignored, as it holds anyone).</returns>
    /// <remarks>
    /// <para>The watches are the timetable's (<see cref="SeatRules.Watches"/>), not the ones a check is given: a check of
    /// one watch alone and a check of all of them see the same seats. Seats held for a watch the check leaves out are
    /// used by no one in it.</para>
    /// <para>A watch is on a section when it covers a section of the same course: its candidates are drawn from the
    /// courses it covers, so this may count a watch that can't use the section, never miss one that can.</para>
    /// </remarks>
    public static SeatSplit? Of(AccessInputs inputs, Section section)
    {
        ArgumentNullException.ThrowIfNull(inputs);
        ArgumentNullException.ThrowIfNull(section);
        if (inputs.SeatsOf(section) is not int seats) return null;
        var held = new Dictionary<string, (int Seats, bool Maximum)>(StringComparer.Ordinal);
        if (section.Reserves.Count == 0) return new SeatSplit(seats, seats, held);

        var rules = inputs.SeatRules;
        bool? anyChooses = null;
        bool AnyChooserOnSection() => anyChooses ??= rules.Watches?.Any(w => w.Value && OnCourse(w.Key)) ?? false;
        bool OnCourse(string tagId) => section.CourseId is not null && inputs.SectionsByCourse.TryGetValue(section.CourseId, out var same)
            ? same.Any(s => s.TagIds.Contains(tagId)) : section.TagIds.Contains(tagId);
        int counted = 0;
        foreach (var reserve in section.Reserves)
        {
            if (reserve.Code <= 0) continue;
            string? tag = rules.TagOfReserve(reserve.ReserveId);
            if (tag is null || rules.ChoosesOf(tag) is not bool chooses) { counted += reserve.Code; continue; }   // students in no watch
            if (!reserve.Maximum && !chooses && !AnyChooserOnSection()) continue;   // no race for seats
            counted += reserve.Code;
            var was = held.GetValueOrDefault(tag);
            held[tag] = (was.Seats + reserve.Code, was.Maximum || reserve.Maximum);
        }
        return new SeatSplit(seats, Math.Max(0, seats - counted), held);
    }
}
