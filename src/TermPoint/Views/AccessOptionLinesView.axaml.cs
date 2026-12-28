using Avalonia.Controls;

namespace TermPoint.Views;

/// <summary>
/// The sections that could move to fix a problem, one line each. All behaviour is in
/// <see cref="TermPoint.ViewModels.Access.AccessOptionLineViewModel"/>; there is no code-behind logic.
/// </summary>
public partial class AccessOptionLinesView : UserControl
{
    /// <summary>Creates the view.</summary>
    public AccessOptionLinesView()
    {
        InitializeComponent();
    }
}
