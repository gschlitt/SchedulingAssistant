using Avalonia.Controls;

namespace TermPoint.Views.GridView;

/// <summary>
/// The "Filtered by:" summary in Schedule View's header, with the eye before the open access watch's tag. No logic:
/// everything comes from <see cref="TermPoint.ViewModels.GridView.GridFilterViewModel.SummaryPieces"/>.
/// </summary>
public partial class FilterSummaryView : UserControl
{
    /// <summary>Creates the view.</summary>
    public FilterSummaryView()
    {
        InitializeComponent();
    }
}
