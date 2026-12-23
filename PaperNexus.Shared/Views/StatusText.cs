using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Controls;

namespace PaperNexus.Views;

// The words of a status line, which a screen reader is told of when they change, without the focus
// moving to them (issue #278). Avalonia 12.2.2 does that in two ways: on Windows for a control with
// AutomationProperties.LiveSetting, and on Android only for one that has a value (its
// ValueNodeInfoProvider makes that node a live region), so these words are a value that cannot be
// edited. On Linux it has none; there the words are read when the person moves to them.
public sealed class StatusText : TextBlock
{
    public StatusText()
    {
        AutomationProperties.SetLiveSetting(this, AutomationLiveSetting.Polite);
    }

    protected override Type StyleKeyOverride => typeof(TextBlock);

    protected override AutomationPeer OnCreateAutomationPeer() => new StatusTextPeer(this);

    // Tells a screen reader the words again although they did not change.
    public void SayAgain()
    {
        if (ControlAutomationPeer.FromElement(this) is StatusTextPeer peer)
            peer.SayAgain();
    }

    // Words cut short are whole in the tooltip.
    protected override Size ArrangeOverride(Size finalSize)
    {
        var size = base.ArrangeOverride(finalSize);
        var isCut = TextLayout.TextLines.Any(line => line.HasCollapsed);
        ToolTip.SetTip(this, isCut ? Text : null);
        return size;
    }

    private sealed class StatusTextPeer(StatusText owner) : TextBlockAutomationPeer(owner), IValueProvider
    {
        public bool IsReadOnly => true;

        public string? Value => Owner.Text;

        public void SetValue(string? value) => throw new NotSupportedException();

        public void SayAgain() => RaisePropertyChangedEvent(AutomationElementIdentifiers.NameProperty, string.Empty, Owner.Text);
    }
}
