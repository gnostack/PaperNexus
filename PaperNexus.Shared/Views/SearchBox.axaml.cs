using Avalonia.Controls;
using Avalonia.Controls.Platform;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using PaperNexus.ViewModels;

namespace PaperNexus.Views;

// The search box above each list, on both devices (issue #251). What is typed, what matches and
// when are the SearchableList's; this shows them, empties the box from its button or the Escape
// key, and puts the list back at its top when another search's rows are shown.
public partial class SearchBox : UserControl
{
    // The height of the box and the width of its clear button: the phone's touch target is 48.
    public static readonly StyledProperty<double> ButtonSizeProperty =
        AvaloniaProperty.Register<SearchBox, double>(nameof(ButtonSize), 28);

    // The size of the magnifier and the cross.
    public static readonly StyledProperty<double> IconSizeProperty =
        AvaloniaProperty.Register<SearchBox, double>(nameof(IconSize), 12);

    // The list the box searches, or the scroll pane around it.
    public static readonly StyledProperty<Control?> ResultsProperty =
        AvaloniaProperty.Register<SearchBox, Control?>(nameof(Results));

    // The list followed while this box is on the screen. On the phone it outlives the box.
    private SearchableList? _followed;

    public SearchBox()
    {
        InitializeComponent();
    }

    public double ButtonSize
    {
        get => GetValue(ButtonSizeProperty);
        set => SetValue(ButtonSizeProperty, value);
    }

    public double IconSize
    {
        get => GetValue(IconSizeProperty);
        set => SetValue(IconSizeProperty, value);
    }

    public Control? Results
    {
        get => GetValue(ResultsProperty);
        set => SetValue(ResultsProperty, value);
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        Follow(DataContext as SearchableList);
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        Follow(null);
    }

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (this.IsAttachedToVisualTree())
            Follow(DataContext as SearchableList);
    }

    // Escape empties the box, as its button does; in an empty box the key is left to the window.
    // The on-screen keyboard's search key puts the keyboard away, so the matches it covers show
    // (Avalonia's Android host sends it as Enter and leaves the keyboard open; measured).
    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.Handled)
            return;
        if (e.Key == Key.Escape && DataContext is SearchableList { HasSearchText: true })
        {
            Clear();
            e.Handled = true;
        }
        else if (e.Key == Key.Enter && TopLevel.GetTopLevel(this) is { InputPane.State: InputPaneState.Open } topLevel)
        {
            topLevel.FocusManager?.Focus(null);
            e.Handled = true;
        }
    }

    private void OnClearClick(object? sender, RoutedEventArgs e) => Clear();

    // Empties the box and puts the cursor in it, ready for the next search: the button that was
    // pressed is gone once the box is empty.
    private void Clear()
    {
        (DataContext as SearchableList)?.ClearSearch();
        Box.Focus();
    }

    private void Follow(SearchableList? list)
    {
        if (ReferenceEquals(_followed, list))
            return;
        if (_followed is not null)
            _followed.SearchApplied -= OnSearchApplied;
        _followed = list;
        if (_followed is not null)
            _followed.SearchApplied += OnSearchApplied;
    }

    // Another search's rows are shown from the first one, not from wherever the last ones were
    // scrolled to.
    private void OnSearchApplied()
    {
        var scroller = Results as ScrollViewer ?? Results?.FindDescendantOfType<ScrollViewer>();
        scroller?.ScrollToHome();
    }
}
