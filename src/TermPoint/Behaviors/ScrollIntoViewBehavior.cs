using Avalonia;
using Avalonia.Controls;
using Avalonia.VisualTree;

namespace TermPoint.Behaviors;

/// <summary>
/// Attached behavior: scrolls the control into view each time a bound request value changes (not when it is first
/// set). Used by the Access tab's rows: a shares link expands another watch's row and bumps that row's request, so the
/// row is brought into view in the list's ScrollViewer.
///
/// <para>Not for the section list: its ListBox uses scroll anchoring, which undoes a direct scroll (see
/// <see cref="ListScrollAnchorBehavior"/>).</para>
///
/// <para>Usage in AXAML: <c>&lt;StackPanel b:ScrollIntoViewBehavior.Request="{Binding ScrollRequest}"&gt;</c></para>
/// </summary>
public static class ScrollIntoViewBehavior
{
    /// <summary>A value that, each time it changes, asks for the control to be brought into view.</summary>
    public static readonly AttachedProperty<int> RequestProperty =
        AvaloniaProperty.RegisterAttached<Control, int>("Request", typeof(ScrollIntoViewBehavior));

    /// <summary>Gets the request value.</summary>
    /// <param name="c">The control.</param>
    /// <returns>The value.</returns>
    public static int GetRequest(Control c) => c.GetValue(RequestProperty);

    /// <summary>Sets the request value.</summary>
    /// <param name="c">The control.</param>
    /// <param name="value">The value; a change from the previous one brings the control into view.</param>
    public static void SetRequest(Control c, int value) => c.SetValue(RequestProperty, value);

    static ScrollIntoViewBehavior()
    {
        RequestProperty.Changed.AddClassHandler<Control>(OnRequestChanged);
    }

    /// <summary>Brings the control into view when the request changed from an earlier value (the first binding is not a request).</summary>
    /// <param name="c">The control.</param>
    /// <param name="e">The change.</param>
    private static void OnRequestChanged(Control c, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.OldValue is int old && e.NewValue is int now && now > old && old >= 0 && c.IsAttachedToVisualTree())
            c.BringIntoView();
    }
}
