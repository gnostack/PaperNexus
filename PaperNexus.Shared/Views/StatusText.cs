using Avalonia;
using Avalonia.Automation.Peers;
using Avalonia.Controls;

namespace PaperNexus.Views;

// The words StatusLineView draws. Words cut short are whole in the tooltip. A screen reader gets
// them from the StatusLineView, so here they are only drawn.
public sealed class StatusText : TextBlock
{
    protected override Type StyleKeyOverride => typeof(TextBlock);

    protected override AutomationPeer OnCreateAutomationPeer() => new NoneAutomationPeer(this);

    protected override Size ArrangeOverride(Size finalSize)
    {
        var size = base.ArrangeOverride(finalSize);
        var isCut = TextLayout.TextLines.Any(line => line.HasCollapsed);
        ToolTip.SetTip(this, isCut ? Text : null);
        return size;
    }
}
