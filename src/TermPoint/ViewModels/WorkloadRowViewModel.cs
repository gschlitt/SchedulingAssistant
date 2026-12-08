using CommunityToolkit.Mvvm.ComponentModel;
using System.Collections.ObjectModel;

namespace TermPoint.ViewModels;

public partial class WorkloadRowViewModel : ObservableObject
{
    public required string InstructorId { get; init; }
    public required string FullName { get; init; }
    public required string Initials { get; init; }

    /// <summary>
    /// Scheduling note text for this instructor in the selected semester (single-semester mode).
    /// Empty when no note exists.
    /// </summary>
    public string NoteText { get; init; } = string.Empty;

    /// <summary>True when a non-empty scheduling note exists; drives the note-icon's visibility.</summary>
    public bool HasNote => !string.IsNullOrWhiteSpace(NoteText);

    /// <summary>Whether the inline read-only note area is expanded. Toggled by the note icon.</summary>
    [ObservableProperty] private bool _isNoteExpanded;

    /// <summary>True when this instructor has at least one scheduling conflict in the loaded semester(s).</summary>
    [ObservableProperty] private bool _hasConflict;

    /// <summary>Human-readable description of the instructor's scheduling conflicts, shown as a tooltip.</summary>
    [ObservableProperty] private string? _conflictTooltip;

    /// <summary>Displays the instructor's full name followed by their initials in brackets, e.g. "Jim Bertrand (JB)".</summary>
    public string NameWithInitials => string.IsNullOrWhiteSpace(Initials) ? FullName : $"{FullName} ({Initials})";

    /// <summary>
    /// All section IDs assigned to this instructor across all loaded semesters.
    /// Spans both <see cref="Items"/> (single-semester) and <see cref="SemesterGroups"/> (multi-semester).
    /// Used by the name-click command to multi-select all of their sections at once.
    /// </summary>
    public IReadOnlyList<string> SectionIds =>
        Items.Where(i => i.Kind == WorkloadItemKind.Section).Select(i => i.Id)
             .Concat(SemesterGroups.SelectMany(g => g.Items)
                                   .Where(i => i.Kind == WorkloadItemKind.Section)
                                   .Select(i => i.Id))
             .Distinct()
             .ToList();

    /// <summary>
    /// Sections and releases for this instructor in the current semester(s).
    /// In single-semester mode, this contains all items for that semester.
    /// In multi-semester mode, this is empty; items live in SemesterGroups instead.
    /// </summary>
    public ObservableCollection<WorkloadItemViewModel> Items { get; init; } = new();

    /// <summary>Computed sum of workload values. In single-semester mode, reflects that semester's total.</summary>
    public decimal SemesterTotal => Items.Sum(i => i.WorkloadValue);

    /// <summary>Academic year total workload across all semesters in the year.</summary>
    public decimal AcademicYearTotal { get; set; }

    /// <summary>
    /// True when the workload panel is in multi-semester mode (multiple semesters selected).
    /// Drives the visibility of single-semester vs. multi-semester layouts in the view.
    /// </summary>
    public bool IsMultiSemesterMode { get; init; }

    /// <summary>
    /// In multi-semester mode, one group per selected semester (always present, even if empty).
    /// In single-semester mode, this is empty.
    /// </summary>
    public IReadOnlyList<WorkloadSemesterGroupViewModel> SemesterGroups { get; init; } = Array.Empty<WorkloadSemesterGroupViewModel>();

    /// <summary>
    /// Everything this row shows, as one string: two rows with equal signatures look the same, so a reload keeps the
    /// existing row (and its controls) instead of rebuilding it. View-only state (expanded notes, selection) is not
    /// part of it. A new displayed field must be added here, or a reload will not show its change.
    /// </summary>
    /// <returns>The signature; compare with <see cref="string.Equals(string?, string?)"/>.</returns>
    public string DisplaySignature()
    {
        var sb = new System.Text.StringBuilder();
        sb.Append(InstructorId).Append('\u001f').Append(FullName).Append('\u001f').Append(Initials).Append('\u001f')
          .Append(NoteText).Append('\u001f').Append(HasConflict).Append('\u001f').Append(ConflictTooltip).Append('\u001f')
          .Append(AcademicYearTotal).Append('\u001f').Append(IsMultiSemesterMode).Append('\u001e');
        AppendItems(sb, Items);
        foreach (var group in SemesterGroups)
        {
            sb.Append(group.SemesterId).Append('\u001f').Append(group.SemesterName).Append('\u001f')
              .Append(group.SemesterColor).Append('\u001f').Append(group.NoteText).Append('\u001e');
            AppendItems(sb, group.Items);
        }
        return sb.ToString();
    }

    /// <summary>Appends the displayed fields of each item to a <see cref="DisplaySignature"/>.</summary>
    /// <param name="sb">The signature being built.</param>
    /// <param name="items">The items to append.</param>
    private static void AppendItems(System.Text.StringBuilder sb, IEnumerable<WorkloadItemViewModel> items)
    {
        foreach (var item in items)
            sb.Append(item.Kind).Append('\u001f').Append(item.Id).Append('\u001f').Append(item.Label).Append('\u001f')
              .Append(item.WorkloadValue).Append('\u001f').Append(item.IsOutOfFocus).Append('\u001d');
        sb.Append('\u001e');
    }

    /// <summary>
    /// Copies view-only state (the expanded notes) from the row this one replaces, so a reload that changes a row's
    /// content does not fold its note away.
    /// </summary>
    /// <param name="old">The row being replaced.</param>
    public void CarryViewStateFrom(WorkloadRowViewModel old)
    {
        IsNoteExpanded = old.IsNoteExpanded;
        foreach (var group in SemesterGroups)
            if (old.SemesterGroups.FirstOrDefault(g => g.SemesterId == group.SemesterId) is { } oldGroup)
                group.IsNoteExpanded = oldGroup.IsNoteExpanded;
    }
}
