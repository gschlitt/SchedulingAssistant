using Avalonia.Controls;

namespace TermPoint.Views;

/// <summary>
/// A watch's detail in the Access tab, under an expanded row or on the page of a course checked alone. All behaviour
/// is in <see cref="TermPoint.ViewModels.Access.AccessWatchDetailViewModel"/>; there is no code-behind logic.
/// </summary>
public partial class AccessWatchDetailView : UserControl
{
    /// <summary>Creates the view.</summary>
    public AccessWatchDetailView()
    {
        InitializeComponent();
    }
}
