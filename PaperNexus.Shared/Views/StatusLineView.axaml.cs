using System.ComponentModel;
using Avalonia;
using Avalonia.Animation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using PaperNexus.ViewModels;

namespace PaperNexus.Views;

// Shows a screen's StatusLine on both devices, with the cross that closes a failure. What shows and
// for how long is the StatusLine's.
public partial class StatusLineView : UserControl
{
    // The cross's button: the phone's touch target is 48.
    public static readonly StyledProperty<double> ButtonSizeProperty =
        AvaloniaProperty.Register<StatusLineView, double>(nameof(ButtonSize), 24);

    public static readonly StyledProperty<double> IconSizeProperty =
        AvaloniaProperty.Register<StatusLineView, double>(nameof(IconSize), 12);

    public static readonly StyledProperty<Thickness> TextMarginProperty =
        AvaloniaProperty.Register<StatusLineView, Thickness>(nameof(TextMargin));

    // The most lines the words take, or 0 for as many as they need. Words cut short are whole in
    // the tooltip.
    public static readonly StyledProperty<int> MaxLinesProperty =
        AvaloniaProperty.Register<StatusLineView, int>(nameof(MaxLines), 2);

    // A tick or a cross before the words, as the desktop's status bar has.
    public static readonly StyledProperty<bool> ShowsMarksProperty =
        AvaloniaProperty.Register<StatusLineView, bool>(nameof(ShowsMarks), true);

    // The line followed while this view is on the screen. On the phone it outlives the view.
    private StatusLine? _followed;

    public StatusLineView()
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

    public Thickness TextMargin
    {
        get => GetValue(TextMarginProperty);
        set => SetValue(TextMarginProperty, value);
    }

    public int MaxLines
    {
        get => GetValue(MaxLinesProperty);
        set => SetValue(MaxLinesProperty, value);
    }

    public bool ShowsMarks
    {
        get => GetValue(ShowsMarksProperty);
        set => SetValue(ShowsMarksProperty, value);
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        Follow(DataContext as StatusLine);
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
            Follow(DataContext as StatusLine);
    }

    private void Follow(StatusLine? line)
    {
        if (ReferenceEquals(_followed, line))
            return;
        if (_followed is not null)
        {
            _followed.PropertyChanged -= OnLineChanged;
            _followed.ShownAgain -= OnShownAgain;
        }

        _followed = line;
        if (_followed is not null)
        {
            _followed.PropertyChanged += OnLineChanged;
            _followed.ShownAgain += OnShownAgain;
        }

        ShowWords();
    }

    // A save finishing in the background can change the line on another thread.
    private void OnLineChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(StatusLine.MarkedMessage))
            OnWindowThread(ShowWords);
    }

    private void ShowWords() => Words.Text = ShowsMarks ? _followed?.MarkedMessage : _followed?.Message;

    // The same failure again: its words fade in once more, so a second try does not look ignored,
    // and a screen reader is told them again.
    private void OnShownAgain()
    {
        OnWindowThread(() =>
        {
            Words.SayAgain();
            var fade = new Animation
            {
                Duration = TimeSpan.FromMilliseconds(400),
                Children =
                {
                    new KeyFrame { Cue = new Cue(0), Setters = { new Setter(OpacityProperty, 0d) } },
                    new KeyFrame { Cue = new Cue(1), Setters = { new Setter(OpacityProperty, 1d) } },
                },
            };
            _ = fade.RunAsync(Words);
        });
    }

    private static void OnWindowThread(Action action)
    {
        if (Dispatcher.UIThread.CheckAccess())
            action();
        else
            Dispatcher.UIThread.Post(action);
    }

    // The cross goes with the line. Reached by keyboard, it hands the focus to the next control
    // first, so the keyboard keeps its place; a tap or click leaves the focus alone, which on the
    // phone would open the keyboard for a text box.
    private void OnCloseClick(object? sender, RoutedEventArgs e)
    {
        if (CloseButton.Classes.Contains(":focus-visible"))
        {
            var next = TopLevel.GetTopLevel(this)?.FocusManager?.FindNextElement(NavigationDirection.Next);
            next?.Focus(NavigationMethod.Tab);
        }

        _followed?.Clear();
    }
}
