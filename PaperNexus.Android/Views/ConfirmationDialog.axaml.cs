using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;

namespace PaperNexus.Views;

// The phone's in-page dialog, for any screen that must ask before acting. Place it last in the
// page's root panel so it covers the page, then await ShowAsync: it answers true for the
// confirm button, false for cancel, a tap on the dimmed page or Android's back. Each button's
// tooltip is also what accessibility tools announce.
public partial class ConfirmationDialog : UserControl
{
    private static readonly IBrush DestructiveBrush = new SolidColorBrush(Color.Parse("#E06C75"));

    private TaskCompletionSource<bool>? _answer;

    // The finger that went down on the dimmed page, until it lifts or is taken away.
    private IPointer? _backdropPointer;

    public ConfirmationDialog()
    {
        InitializeComponent();
        CancelButton.Click += (_, _) => Answer(false);
        ConfirmButton.Click += (_, _) => Answer(true);
        Backdrop.PointerPressed += OnBackdropPressed;
        Backdrop.PointerReleased += OnBackdropReleased;
        Backdrop.PointerCaptureLost += OnBackdropCaptureLost;
        BackClosesDialog.Attach(this, () => Answer(false));
    }

    // Shows the question and waits for the answer. A destructive confirm is drawn in the
    // delete color; a title, when given, is a line above the question. Asking again while open
    // answers the earlier question with false.
    public Task<bool> ShowAsync(
        string message,
        string confirmText,
        string confirmToolTip,
        string cancelText,
        string cancelToolTip,
        bool isDestructive,
        string? title = null)
    {
        _answer?.TrySetResult(false);
        _answer = new TaskCompletionSource<bool>();

        TitleText.Text = title;
        TitleText.IsVisible = !string.IsNullOrEmpty(title);
        MessageText.Text = message;
        CancelButton.Content = cancelText;
        ToolTip.SetTip(CancelButton, cancelToolTip);
        ConfirmButton.Content = confirmText;
        ToolTip.SetTip(ConfirmButton, confirmToolTip);
        if (isDestructive)
            ConfirmButton.Foreground = DestructiveBrush;
        else
            ConfirmButton.ClearValue(ForegroundProperty);

        IsVisible = true;
        return _answer.Task;
    }

    // The press goes no further than the dimmed page; the box closes only when this finger lifts.
    private void OnBackdropPressed(object? sender, PointerPressedEventArgs e)
    {
        e.Handled = true;
        _backdropPointer = e.Pointer;
    }

    // A tap on the dimmed page closes the box when the finger that went down on it lifts over it
    // again. Android's back swipe starts on the dimmed page at the screen's edge and then takes
    // the finger away (a cancel, never a lift), so it closes nothing here and the back that
    // follows answers the box instead of leaving the app (issue #254).
    private void OnBackdropReleased(object? sender, PointerReleasedEventArgs e)
    {
        var pressed = _backdropPointer;
        _backdropPointer = null;
        if (!ReferenceEquals(pressed, e.Pointer))
            return;
        e.Handled = true;
        var point = e.GetPosition(this);
        var under = this.InputHitTest(point);
        if (ReferenceEquals(under, Backdrop))
            Answer(false);
    }

    // The finger was taken away without lifting (Android's back swipe): it is no tap.
    private void OnBackdropCaptureLost(object? sender, PointerCaptureLostEventArgs e)
    {
        if (ReferenceEquals(_backdropPointer, e.Pointer))
            _backdropPointer = null;
    }

    private void Answer(bool confirmed)
    {
        IsVisible = false;
        var answer = _answer;
        _answer = null;
        answer?.TrySetResult(confirmed);
    }
}
