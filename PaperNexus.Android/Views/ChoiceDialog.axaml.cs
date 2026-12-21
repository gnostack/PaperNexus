using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using PaperNexus.ViewModels;

namespace PaperNexus.Views;

// Shows an open picker over the page (see ChoiceDialog.axaml). The page that owns it sets the
// picker as its data and listens for the person's answer. Android's back closes it without a
// choice, as Cancel does.
public partial class ChoiceDialog : UserControl
{
    // The finger that went down on the dimmed page, until it lifts or is taken away.
    private IPointer? _backdropPointer;

    public ChoiceDialog()
    {
        InitializeComponent();
        CancelButton.Click += (_, _) => Cancelled?.Invoke();
        Backdrop.PointerPressed += OnBackdropPressed;
        Backdrop.PointerReleased += OnBackdropReleased;
        Backdrop.PointerCaptureLost += OnBackdropCaptureLost;
        BackClosesDialog.Attach(this, () => Cancelled?.Invoke());
    }

    // The person chose the choice at this index.
    public event Action<int>? Chosen;

    // The person closed the list without choosing (Cancel, a tap outside it, or Android's back).
    public event Action? Cancelled;

    // Shows the picker, or hides the box when there is none.
    public void Show(SettingsPicker? picker)
    {
        DataContext = picker;
        IsVisible = picker is not null;
    }

    private void OnChoiceClicked(object? sender, RoutedEventArgs e)
    {
        if (sender is not Control { DataContext: PickerChoice choice } || DataContext is not SettingsPicker picker)
            return;
        var index = IndexOf(picker, choice);
        if (index >= 0)
            Chosen?.Invoke(index);
    }

    private static int IndexOf(SettingsPicker picker, PickerChoice choice)
    {
        for (var i = 0; i < picker.Choices.Count; i++)
        {
            if (ReferenceEquals(picker.Choices[i], choice))
                return i;
        }
        return -1;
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
            Cancelled?.Invoke();
    }

    // The finger was taken away without lifting (Android's back swipe): it is no tap.
    private void OnBackdropCaptureLost(object? sender, PointerCaptureLostEventArgs e)
    {
        if (ReferenceEquals(_backdropPointer, e.Pointer))
            _backdropPointer = null;
    }
}
