using CommunityToolkit.Mvvm.ComponentModel;
using TermPoint.Models;

namespace TermPoint.ViewModels.Management;

/// <summary>
/// One reserve row in the section editor: whether the section has the reserve, its number of seats and its Maximum box.
/// </summary>
public partial class ReserveSelectionViewModel : ObservableObject
{
    /// <summary>The reserve this row stands for.</summary>
    public SchedulingEnvironmentValue Value { get; }

    [ObservableProperty] private bool _isSelected;

    /// <summary>
    /// Count as a user-editable string. Validated on save to a positive integer.
    /// </summary>
    [ObservableProperty] private string _codeText = "1";

    /// <summary>
    /// The reserve's "Maximum" box (<see cref="SectionReserve.Maximum"/>): the program gets these seats and no more.
    /// Unticked by default.
    /// </summary>
    [ObservableProperty] private bool _maximum;

    /// <summary>Parsed count, or null if the text is not a valid positive integer.</summary>
    public int? ParsedCode =>
        int.TryParse(CodeText?.Trim(), out var v) && v >= 1 ? v : null;

    /// <summary>Creates the row.</summary>
    /// <param name="value">The reserve.</param>
    /// <param name="existingCode">The section's number of seats for it, or null when the section doesn't have it.</param>
    /// <param name="existingMaximum">The section's Maximum box for it (false when the section doesn't have it).</param>
    public ReserveSelectionViewModel(SchedulingEnvironmentValue value, int? existingCode, bool existingMaximum = false)
    {
        Value = value;
        _isSelected = existingCode.HasValue;
        _codeText = existingCode.HasValue ? existingCode.Value.ToString() : "1";
        _maximum = existingMaximum;
    }
}
