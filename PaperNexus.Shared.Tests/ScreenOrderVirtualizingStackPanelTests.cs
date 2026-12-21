using Avalonia.Automation.Peers;
using Avalonia.Controls;
using PaperNexus.Views;
using Xunit;

namespace PaperNexus.Tests;

// The items panel of both apps' picture lists must hand a screen reader its cards in the
// order the screen shows them, not in the order Avalonia built them (issue #259). The cards'
// order on a running screen is checked through AT-SPI and uiautomator; these tests cover the
// ordering itself and that the panel uses it.
public class ScreenOrderVirtualizingStackPanelTests
{
    // One built card: its accessibility object and the position of the item it shows.
    private static (AutomationPeer Peer, Border Card) Card()
    {
        var card = new Border();
        var peer = new NoneAutomationPeer(card);
        return (peer, card);
    }

    [Fact]
    public void Cards_AreListedInItemOrder_NotTheOrderTheyWereBuilt()
    {
        // Scrolled down and back up: items 2 and 3 were built first, then 1 and 0 were added
        // after them.
        var item2 = Card();
        var item3 = Card();
        var item1 = Card();
        var item0 = Card();
        var positions = new Dictionary<Control, int>();
        positions.Add(item2.Card, 2);
        positions.Add(item3.Card, 3);
        positions.Add(item1.Card, 1);
        positions.Add(item0.Card, 0);
        var built = new[] { item2.Peer, item3.Peer, item1.Peer, item0.Peer };

        var heard = ScreenOrderPanelAutomationPeer.InItemOrder(built, card => positions[card]);

        Assert.Equal(new[] { item0.Peer, item1.Peer, item2.Peer, item3.Peer }, heard);
    }

    [Fact]
    public void CardsAlreadyInOrder_StayInOrder()
    {
        var first = Card();
        var second = Card();
        var positions = new Dictionary<Control, int>();
        positions.Add(first.Card, 0);
        positions.Add(second.Card, 1);
        var built = new[] { first.Peer, second.Peer };

        var heard = ScreenOrderPanelAutomationPeer.InItemOrder(built, card => positions[card]);

        Assert.Equal(built, heard);
    }

    [Fact]
    public void CardShowingNoItem_GoesLast_AndTheOthersKeepTheirOrder()
    {
        // A card the panel no longer knows a position for (-1) is listed after the cards that
        // show an item; two such cards keep the order they had.
        var orphanA = Card();
        var item5 = Card();
        var orphanB = Card();
        var item4 = Card();
        var positions = new Dictionary<Control, int>();
        positions.Add(orphanA.Card, -1);
        positions.Add(item5.Card, 5);
        positions.Add(orphanB.Card, -1);
        positions.Add(item4.Card, 4);
        var built = new[] { orphanA.Peer, item5.Peer, orphanB.Peer, item4.Peer };

        var heard = ScreenOrderPanelAutomationPeer.InItemOrder(built, card => positions[card]);

        Assert.Equal(new[] { item4.Peer, item5.Peer, orphanA.Peer, orphanB.Peer }, heard);
    }

    [Fact]
    public void Panel_GivesScreenReadersTheOrderingAccessibilityObject()
    {
        var panel = new ScreenOrderVirtualizingStackPanel();

        var peer = ControlAutomationPeer.CreatePeerForElement(panel);

        Assert.IsType<ScreenOrderPanelAutomationPeer>(peer);
    }

    [Fact]
    public void Panel_KeepsAPlainPanelsRole()
    {
        // Screen readers pass over a plain panel to its cards; the ordering panel must too, so
        // the list reads exactly as before apart from the order.
        var panel = new ScreenOrderVirtualizingStackPanel();

        var peer = ControlAutomationPeer.CreatePeerForElement(panel);

        Assert.Equal(AutomationControlType.None, peer.GetAutomationControlType());
        Assert.False(peer.IsControlElement());
        Assert.Empty(peer.GetChildren());
    }
}
