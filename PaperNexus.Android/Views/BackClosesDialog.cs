using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;

namespace PaperNexus.Views;

// Android's back button and back gesture close an in-page dialog while it shows, as its cancel
// does, on whichever page the dialog sits (issue #254). The dialog itself listens to the window's
// back event while it is on the screen, so no page has to pass back on to its dialogs; the
// Current tab's delete question once left the app on back because its page did not.
//
// The window raises back to its listeners in the order they joined. A dialog joins when it
// reaches the screen, after the easter egg stage and the page host above it (a parent reaches
// the screen before its children), so an egg playing and an open modal page (the Sources form,
// Secrets) take back first; the dialog acts only on a back nothing took. A tab that is not
// selected is not on the screen, so a question left open there never takes back from another tab.
internal sealed class BackClosesDialog
{
    private readonly Control _dialog;
    private readonly Action _cancel;
    private TopLevel? _topLevel;

    private BackClosesDialog(Control dialog, Action cancel)
    {
        _dialog = dialog;
        _cancel = cancel;
        dialog.AttachedToVisualTree += OnAttached;
        dialog.DetachedFromVisualTree += OnDetached;
    }

    // Makes back run cancel while the dialog is visible.
    public static void Attach(Control dialog, Action cancel)
    {
        _ = new BackClosesDialog(dialog, cancel);
    }

    private void OnAttached(object? sender, VisualTreeAttachmentEventArgs e)
    {
        _topLevel = TopLevel.GetTopLevel(_dialog);
        if (_topLevel is not null)
            _topLevel.BackRequested += OnBackRequested;
    }

    private void OnDetached(object? sender, VisualTreeAttachmentEventArgs e)
    {
        if (_topLevel is not null)
            _topLevel.BackRequested -= OnBackRequested;
        _topLevel = null;
    }

    private void OnBackRequested(object? sender, RoutedEventArgs e)
    {
        if (e.Handled || !_dialog.IsVisible)
            return;
        _cancel();
        e.Handled = true;
    }
}
