using Avalonia.Controls;
using Avalonia.Input;

namespace PaperNexus.Views;

// A tap on an in-page dialog's dimmed page closes the dialog, as its cancel does. The tap counts
// when the finger that went down on the dimmed page lifts over it again, never when it goes down:
// Android's back swipe starts on the dimmed page at the screen's edge and then takes the finger
// away (a cancel, never a lift), and a dialog that closed when that finger went down left nothing
// open for the back that follows, which then left the app (issue #254). The press itself goes no
// further than the dimmed page, so nothing under it is pressed.
internal sealed class BackdropTap
{
    private readonly Control _backdrop;
    private readonly Action _close;

    // The finger that went down on the dimmed page, until it lifts or is taken away.
    private IPointer? _pointer;

    private BackdropTap(Control backdrop, Action close)
    {
        _backdrop = backdrop;
        _close = close;
        backdrop.PointerPressed += OnPressed;
        backdrop.PointerReleased += OnReleased;
        backdrop.PointerCaptureLost += OnCaptureLost;
    }

    // Makes a tap on the backdrop run close.
    public static void Attach(Control backdrop, Action close)
    {
        _ = new BackdropTap(backdrop, close);
    }

    private void OnPressed(object? sender, PointerPressedEventArgs e)
    {
        e.Handled = true;
        _pointer = e.Pointer;
    }

    // Closes only for the finger that went down here, and only when it lifts over the dimmed page
    // itself, not over the dialog's box above it.
    private void OnReleased(object? sender, PointerReleasedEventArgs e)
    {
        var pressed = _pointer;
        _pointer = null;
        if (!ReferenceEquals(pressed, e.Pointer))
            return;
        e.Handled = true;
        var topLevel = TopLevel.GetTopLevel(_backdrop);
        if (topLevel is null)
            return;
        var point = e.GetPosition(topLevel);
        var under = topLevel.InputHitTest(point);
        if (ReferenceEquals(under, _backdrop))
            _close();
    }

    // The finger was taken away without lifting (Android's back swipe): it is no tap.
    private void OnCaptureLost(object? sender, PointerCaptureLostEventArgs e)
    {
        if (ReferenceEquals(_pointer, e.Pointer))
            _pointer = null;
    }
}
