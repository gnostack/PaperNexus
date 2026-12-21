using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.VisualTree;

namespace PaperNexus.Views;

// A tap on a dimmed backdrop closes what it dims: the phone's in-page dialogs (their cancel) and
// the easter egg overlay on both devices (skipping the egg). The tap counts when the finger that
// went down on the backdrop lifts over it again, never when it goes down: Android's back swipe
// starts on the backdrop at the screen's edge and then takes the finger away (a cancel, never a
// lift), and a dialog that closed when that finger went down left nothing open for the back that
// follows, which then left the app (issue #254); the egg overlay did the same (issue #264). The
// press itself goes no further than the backdrop, so nothing under it is pressed. On the desktop a
// click is a press and a release, so it still skips the egg.
public sealed class BackdropTap
{
    private readonly Control _backdrop;
    private readonly Action _close;

    // The finger that went down on the backdrop, until it lifts or is taken away.
    private IPointer? _pointer;

    private BackdropTap(Control backdrop, Action close)
    {
        _backdrop = backdrop;
        _close = close;
        backdrop.PointerPressed += OnPressed;
        backdrop.PointerReleased += OnReleased;
        backdrop.PointerCaptureLost += OnCaptureLost;
    }

    // Makes a tap on the backdrop, or on anything inside it, run close.
    public static void Attach(Control backdrop, Action close)
    {
        _ = new BackdropTap(backdrop.ThrowIfNull(), close.ThrowIfNull());
    }

    private void OnPressed(object? sender, PointerPressedEventArgs e)
    {
        e.Handled = true;
        _pointer = e.Pointer;
    }

    // Closes only for the finger that went down here, and only when it lifts over the backdrop or
    // something inside it (the egg overlay's message box). A dialog's box sits beside its backdrop,
    // not inside it, so a lift over the box closes nothing.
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
        var under = topLevel.InputHitTest(point) as Visual;
        if (under is null)
            return;
        var overBackdrop = ReferenceEquals(under, _backdrop) || _backdrop.IsVisualAncestorOf(under);
        if (overBackdrop)
            _close();
    }

    // The finger was taken away without lifting (Android's back swipe): it is no tap.
    private void OnCaptureLost(object? sender, PointerCaptureLostEventArgs e)
    {
        if (ReferenceEquals(_pointer, e.Pointer))
            _pointer = null;
    }
}
