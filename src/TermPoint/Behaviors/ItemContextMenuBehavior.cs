using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using System.Windows.Input;

namespace TermPoint.Behaviors;

/// <summary>
/// Attached behavior for a list: right-clicking an item opens a one-item context menu that runs
/// <see cref="CommandProperty"/> with the item (its DataContext) as the parameter. Used by the section list's cards for
/// "Show sections with the same tags" (Greg, 2026-12-02).
///
/// <para><b>One menu, made on right-click.</b> The menu is built when the user right-clicks, never attached to each
/// item in advance: anything repeated on every section card costs on every card (CLAUDE.md, class-conditioned
/// styles). A right-click inside a <see cref="TextBox"/> (an open card's editor) is left alone, so the text box keeps
/// its own Cut/Copy/Paste menu. The press is handled, so a right-click does not change the selection.</para>
///
/// <para>When the command cannot run for the item, the menu item shows disabled with
/// <see cref="DisabledTipProperty"/> as its hover.</para>
/// </summary>
public static class ItemContextMenuBehavior
{
    /// <summary>The command run with the right-clicked item. Setting it wires the behavior.</summary>
    public static readonly AttachedProperty<ICommand?> CommandProperty =
        AvaloniaProperty.RegisterAttached<Control, ICommand?>("Command", typeof(ItemContextMenuBehavior));

    /// <summary>The menu item's text.</summary>
    public static readonly AttachedProperty<string?> HeaderProperty =
        AvaloniaProperty.RegisterAttached<Control, string?>("Header", typeof(ItemContextMenuBehavior));

    /// <summary>The menu item's hover while the command cannot run for the item; none when null.</summary>
    public static readonly AttachedProperty<string?> DisabledTipProperty =
        AvaloniaProperty.RegisterAttached<Control, string?>("DisabledTip", typeof(ItemContextMenuBehavior));

    /// <summary>Gets the command.</summary>
    /// <param name="c">The list.</param>
    /// <returns>The command, or null.</returns>
    public static ICommand? GetCommand(Control c) => c.GetValue(CommandProperty);

    /// <summary>Sets the command.</summary>
    /// <param name="c">The list.</param>
    /// <param name="value">The command, or null to unwire.</param>
    public static void SetCommand(Control c, ICommand? value) => c.SetValue(CommandProperty, value);

    /// <summary>Gets the menu item's text.</summary>
    /// <param name="c">The list.</param>
    /// <returns>The text.</returns>
    public static string? GetHeader(Control c) => c.GetValue(HeaderProperty);

    /// <summary>Sets the menu item's text.</summary>
    /// <param name="c">The list.</param>
    /// <param name="value">The text.</param>
    public static void SetHeader(Control c, string? value) => c.SetValue(HeaderProperty, value);

    /// <summary>Gets the disabled hover.</summary>
    /// <param name="c">The list.</param>
    /// <returns>The hover, or null.</returns>
    public static string? GetDisabledTip(Control c) => c.GetValue(DisabledTipProperty);

    /// <summary>Sets the disabled hover.</summary>
    /// <param name="c">The list.</param>
    /// <param name="value">The hover, or null.</param>
    public static void SetDisabledTip(Control c, string? value) => c.SetValue(DisabledTipProperty, value);

    static ItemContextMenuBehavior()
    {
        CommandProperty.Changed.AddClassHandler<Control>(OnCommandChanged);
    }

    /// <summary>Wires (or unwires) the tunnelling right-press handler when the command is set (or cleared).</summary>
    /// <param name="c">The list.</param>
    /// <param name="e">The change.</param>
    private static void OnCommandChanged(Control c, AvaloniaPropertyChangedEventArgs e)
    {
        c.RemoveHandler(InputElement.PointerPressedEvent, OnPointerPressed);
        if (e.NewValue is ICommand)
            c.AddHandler(InputElement.PointerPressedEvent, OnPointerPressed, RoutingStrategies.Tunnel);
    }

    /// <summary>
    /// A right press on an item (outside any text box) opens the menu for that item and marks the press handled.
    /// </summary>
    /// <param name="sender">The list.</param>
    /// <param name="e">The press.</param>
    private static void OnPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (sender is not Control list || !e.GetCurrentPoint(list).Properties.IsRightButtonPressed) return;
        if (e.Source is not Visual source || source.FindAncestorOfType<TextBox>(includeSelf: true) is not null) return;
        if (source.FindAncestorOfType<ListBoxItem>(includeSelf: true) is not { DataContext: { } item } container) return;
        if (GetCommand(list) is not { } command) return;

        bool can = command.CanExecute(item);
        var menuItem = new MenuItem
        {
            Header = GetHeader(list),
            Command = command,
            CommandParameter = item,
            IsEnabled = can,
        };
        if (!can && GetDisabledTip(list) is { } tip)
        {
            ToolTip.SetTip(menuItem, tip);
            ToolTip.SetShowOnDisabled(menuItem, true);
        }
        var menu = new ContextMenu { ItemsSource = new[] { menuItem } };
        e.Handled = true;
        menu.Open(container);
    }
}
