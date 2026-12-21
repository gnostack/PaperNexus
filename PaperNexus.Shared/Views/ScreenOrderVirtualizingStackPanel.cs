using Avalonia.Automation.Peers;
using Avalonia.Controls;

namespace PaperNexus.Views;

// The items panel of both apps' picture lists (the Gallery and the Favorites): a virtualizing
// stack panel whose cards a screen reader hears in the order the screen shows them.
//
// Avalonia's VirtualizingStackPanel adds each card it builds at the end of its children, and
// Avalonia's accessibility lists a panel's cards in its children's order. After scrolling down
// and back up, the cards above are built last, so a screen reader heard them bottom to top:
// "P02, P01" while the screen showed P01 above P02 (Avalonia 12.2.2, issue #259; the same
// cause as the sources list in issue #243). This panel keeps Avalonia's virtualization and
// gives its accessibility object the cards in item order instead.
public class ScreenOrderVirtualizingStackPanel : VirtualizingStackPanel
{
    protected override AutomationPeer OnCreateAutomationPeer()
    {
        return new ScreenOrderPanelAutomationPeer(this);
    }

    // The position in the list of the item a built card shows, or -1 when the card shows none.
    internal int ItemIndexOf(Control card)
    {
        return IndexFromContainer(card);
    }
}

// The panel's accessibility object: the same as a plain panel's (a NoneAutomationPeer, which
// screen readers pass over to its cards), with the cards listed in item order. Avalonia
// re-reads the children whenever the panel adds or removes a card, which every scroll that
// builds a card, every added or removed picture and every refresh does.
public class ScreenOrderPanelAutomationPeer : NoneAutomationPeer
{
    private readonly ScreenOrderVirtualizingStackPanel _panel;

    public ScreenOrderPanelAutomationPeer(ScreenOrderVirtualizingStackPanel owner)
        : base(owner)
    {
        _panel = owner;
    }

    protected override IReadOnlyList<AutomationPeer>? GetChildrenCore()
    {
        var children = base.GetChildrenCore();

        if (children is null)
        {
            return null;
        }

        return InItemOrder(children, _panel.ItemIndexOf);
    }

    // Orders the cards' accessibility objects by the position of the item each card shows. The
    // order is stable, so cards with the same position keep their order, and a card that shows
    // no item (-1) goes after the others.
    internal static IReadOnlyList<AutomationPeer> InItemOrder(
        IReadOnlyList<AutomationPeer> children,
        Func<Control, int> itemIndexOf)
    {
        var ordered = children
            .OrderBy(child => ItemPosition(child, itemIndexOf))
            .ToList();

        return ordered;
    }

    private static int ItemPosition(AutomationPeer child, Func<Control, int> itemIndexOf)
    {
        if (child is not ControlAutomationPeer controlPeer)
        {
            return int.MaxValue;
        }

        var index = itemIndexOf(controlPeer.Owner);

        if (index < 0)
        {
            return int.MaxValue;
        }

        return index;
    }
}
