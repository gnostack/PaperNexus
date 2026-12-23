using Avalonia;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Controls.Selection;
using Avalonia.Input;

namespace PaperNexus.Views;

// The desktop windows' drop-down list. The scroll wheel changes its choice only while it is
// open, and a Linux screen reader hears its choice.
public class NonScrollableComboBox : ComboBox
{
    protected override Type StyleKeyOverride => typeof(ComboBox);

    protected override AutomationPeer OnCreateAutomationPeer()
    {
        return new NonScrollableComboBoxAutomationPeer(this);
    }

    protected override void OnPointerWheelChanged(PointerWheelEventArgs e)
    {
        if (IsDropDownOpen)
            base.OnPointerWheelChanged(e);
    }
}

// The list's accessibility object: Avalonia's own, which while the list is closed also holds the
// chosen item, so a Linux screen reader says "Order, combo box, Newest first" and each new choice
// the arrow keys make.
//
// A closed list builds no items. Avalonia's Linux accessibility then reports that one item is
// chosen, but cannot say which: it only names items it has already handed out as children, and
// the chosen one never was (Avalonia 12.2.2, AtSpiSelectionHandler.GetSelectedChildAsync,
// AvaloniaUI/Avalonia issue 22251). A screen reader was left with the label alone (issue #288).
// An open list needs nothing: its items are its children. Windows takes the choice from the
// list's value, which this leaves as it is.
public class NonScrollableComboBoxAutomationPeer : ComboBoxAutomationPeer
{
    public NonScrollableComboBoxAutomationPeer(NonScrollableComboBox owner)
        : base(owner)
    {
    }

    protected override IReadOnlyList<AutomationPeer>? GetChildrenCore()
    {
        var children = base.GetChildrenCore() ?? [];

        if (Owner.IsDropDownOpen)
        {
            return children;
        }

        return children.Concat(GetSelection()).ToList();
    }

    protected override void OwnerPropertyChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        base.OwnerPropertyChanged(sender, e);

        // Opening takes the chosen item out of the children, closing puts it back
        if (e.Property == ComboBox.IsDropDownOpenProperty)
            InvalidateChildren();
    }

    protected override void OwnerSelectionChanged(object? sender, SelectionModelSelectionChangedEventArgs e)
    {
        // Before the change is told, so the new choice is there when a screen reader asks for it
        InvalidateChildren();
        base.OwnerSelectionChanged(sender, e);
    }
}
