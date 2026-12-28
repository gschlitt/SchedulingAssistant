using Avalonia.Controls;

namespace TermPoint.Views;

/// <summary>
/// What the route that is on says: next step, sections that could move, checks and steps. All behaviour is in
/// <see cref="TermPoint.ViewModels.GridView.GuidanceRouteViewModel"/>; there is no code-behind logic.
/// </summary>
public partial class AccessRouteBodyView : UserControl
{
    /// <summary>Creates the view.</summary>
    public AccessRouteBodyView()
    {
        InitializeComponent();
    }
}
