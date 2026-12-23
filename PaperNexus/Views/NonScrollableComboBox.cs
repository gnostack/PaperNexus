using Avalonia;
using Avalonia.Automation;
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
//
// The chosen item is the closed list's only one, so a screen reader that counts it says
// "1 of 1". The list and the item both give the choice's real place instead ("3 of 4"). Windows
// is given the list's place too, as its position in the set.
public class NonScrollableComboBoxAutomationPeer : ComboBoxAutomationPeer
{
    private ChosenItemAutomationPeer? _chosenItem;

    public NonScrollableComboBoxAutomationPeer(NonScrollableComboBox owner)
        : base(owner)
    {
    }

    // The choice's place in the whole list, counted from 1; 0 when nothing is chosen.
    internal int ChosenPosition => Owner.SelectedIndex + 1;

    internal int ItemCount => Owner.ItemCount;

    // The chosen item's words, as Avalonia reads them; null when nothing is chosen.
    internal string? ChosenName => base.GetSelectionCore()?.SingleOrDefault()?.GetName();

    private bool ShowsAChoiceClosed => !Owner.IsDropDownOpen && ChosenPosition > 0;

    protected override IReadOnlyList<AutomationPeer>? GetSelectionCore()
    {
        if (!ShowsAChoiceClosed)
        {
            return base.GetSelectionCore();
        }

        // Always the same object: a screen reader finds the chosen item among the children only
        // when it is the one listed there
        _chosenItem ??= new ChosenItemAutomationPeer(this);
        return [_chosenItem];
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

    protected override int GetPositionInSetCore()
    {
        return ShowsAChoiceClosed ? ChosenPosition : base.GetPositionInSetCore();
    }

    protected override int GetSizeOfSetCore()
    {
        return ShowsAChoiceClosed ? ItemCount : base.GetSizeOfSetCore();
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
        _chosenItem?.TellNewName();
        base.OwnerSelectionChanged(sender, e);
    }
}

// The chosen item of a closed list, which has no control on screen. It answers for whatever is
// chosen now, and like Avalonia's own object for this item it is no stop for a Windows screen
// reader (UnrealizedElementAutomationPeer), which hears the list's value.
internal sealed class ChosenItemAutomationPeer : UnrealizedElementAutomationPeer
{
    private readonly NonScrollableComboBoxAutomationPeer _list;
    private string? _toldName;

    public ChosenItemAutomationPeer(NonScrollableComboBoxAutomationPeer list)
    {
        _list = list;
        _toldName = list.ChosenName;
    }

    // Orca stands on this item after the first arrow key, and hears the next choices as the
    // item's name changing.
    public void TellNewName()
    {
        var before = _toldName;
        _toldName = _list.ChosenName;
        RaisePropertyChangedEvent(AutomationElementIdentifiers.NameProperty, before, _toldName);
    }

    protected override string? GetNameCore() => _list.ChosenName;
    protected override int GetPositionInSetCore() => _list.ChosenPosition;
    protected override int GetSizeOfSetCore() => _list.ItemCount;
    protected override AutomationPeer? GetParentCore() => _list;
    protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.ListItem;
    protected override string GetClassNameCore() => nameof(ComboBoxItem);
    protected override string? GetAcceleratorKeyCore() => null;
    protected override string? GetAccessKeyCore() => null;
    protected override string? GetAutomationIdCore() => null;
    protected override AutomationPeer? GetLabeledByCore() => null;
}
