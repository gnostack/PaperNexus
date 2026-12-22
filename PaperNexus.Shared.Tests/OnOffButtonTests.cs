using Avalonia;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using CommunityToolkit.Mvvm.Input;
using PaperNexus.Views;
using Xunit;

namespace PaperNexus.Tests;

// The heart and ban buttons (issue #272), in a headless window: a press runs the command, a
// screen reader reads the state the button was given, and the button looks like any other button
// whether it is on or off.
[Collection(HeadlessCollection.Name)]
public class OnOffButtonTests(HeadlessSession headless)
{
    // A window holding one button at its top left. Avalonia is never bound in a test (CLAUDE.md),
    // so a command that saves sets IsChecked itself, where the screens' binding would.
    private static Window Show(Button button)
    {
        button.Content = "Heart";
        button.HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Left;
        button.VerticalAlignment = Avalonia.Layout.VerticalAlignment.Top;
        var window = new Window { Width = 200, Height = 100, Content = button };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        return window;
    }

    private static Point MiddleOf(Button button, Window window)
    {
        var middle = new Point(button.Bounds.Width / 2, button.Bounds.Height / 2);
        return button.TranslatePoint(middle, window)!.Value;
    }

    private static void Click(Button button, Window window)
    {
        var middle = MiddleOf(button, window);
        window.MouseDown(middle, MouseButton.Left);
        window.MouseUp(middle, MouseButton.Left);
        Dispatcher.UIThread.RunJobs();
    }

    private static IToggleProvider SpokenStateOf(OnOffButton button)
    {
        var peer = ControlAutomationPeer.CreatePeerForElement(button);
        return peer.GetProvider<IToggleProvider>()!;
    }

    [Fact]
    public void APress_RunsTheCommand_AndTheSavedStateIsSpoken()
    {
        var (before, afterFirst, afterSecond) = headless.Run(() =>
        {
            var button = new OnOffButton();
            button.Command = new RelayCommand(() => button.IsChecked = button.IsChecked is false);
            var window = Show(button);
            var spoken = SpokenStateOf(button);

            var states = new List<ToggleState> { spoken.ToggleState };
            Click(button, window);
            states.Add(spoken.ToggleState);
            Click(button, window);
            states.Add(spoken.ToggleState);
            window.Close();
            return (states[0], states[1], states[2]);
        });

        Assert.Equal(ToggleState.Off, before);
        Assert.Equal(ToggleState.On, afterFirst);
        Assert.Equal(ToggleState.Off, afterSecond);
    }

    // A failed save leaves the saved state as it was, so the button must too: pressed by pointer,
    // by keyboard and by a screen reader.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ACommandThatChangesNothing_LeavesTheStateAsSaved(bool saved)
    {
        var (runs, isChecked, spokenState) = headless.Run(() =>
        {
            var count = 0;
            var button = new OnOffButton { IsChecked = saved, Command = new RelayCommand(() => count++) };
            var window = Show(button);
            var spoken = SpokenStateOf(button);

            Click(button, window);
            button.Focus();
            window.KeyPress(Key.Space, RawInputModifiers.None, PhysicalKey.Space, " ");
            window.KeyRelease(Key.Space, RawInputModifiers.None, PhysicalKey.Space, " ");
            Dispatcher.UIThread.RunJobs();
            spoken.Toggle();
            Dispatcher.UIThread.RunJobs();

            var read = (count, button.IsChecked, spoken.ToggleState);
            window.Close();
            return read;
        });

        Assert.Equal(3, runs);
        Assert.Equal(saved, isChecked);
        Assert.Equal(saved ? ToggleState.On : ToggleState.Off, spokenState);
    }

    // Disabled as a screen dims it, or because its command cannot run now (it is still running).
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void APressOnADisabledOrBusyButton_DoesNothing(bool disabled)
    {
        var (runs, isChecked) = headless.Run(() =>
        {
            var count = 0;
            var command = new RelayCommand(() => count++, () => disabled);
            var button = new OnOffButton { IsChecked = true, IsEnabled = !disabled, Command = command };
            var window = Show(button);

            Click(button, window);
            var read = (count, button.IsChecked);
            window.Close();
            return read;
        });

        Assert.Equal(0, runs);
        Assert.True(isChecked);
    }

    // The state is announced when it changes, not only read when asked for.
    [Fact]
    public void AChangedState_IsAnnounced()
    {
        var announced = headless.Run(() =>
        {
            var button = new OnOffButton();
            var window = Show(button);
            var heard = new List<object?>();
            var peer = ControlAutomationPeer.CreatePeerForElement(button);
            peer.PropertyChanged += (_, e) =>
            {
                if (e.NewValue is ToggleState)
                    heard.Add(e.NewValue);
            };

            button.IsChecked = true;
            button.IsChecked = false;
            window.Close();
            return heard;
        });

        Assert.Equal([ToggleState.On, ToggleState.Off], announced);
    }

    public enum Pointer { Away, Over, Pressed, Disabled }

    // Everything the theme draws a button with, read from the button in one state.
    private static string LookOf(Button button, Pointer pointer)
    {
        button.IsEnabled = pointer != Pointer.Disabled;
        var window = Show(button);
        var middle = MiddleOf(button, window);
        if (pointer is Pointer.Over or Pointer.Pressed)
            window.MouseMove(middle);
        if (pointer is Pointer.Pressed)
            window.MouseDown(middle, MouseButton.Left);
        Dispatcher.UIThread.RunJobs();

        var drawn = button.GetVisualDescendants().OfType<ContentPresenter>().First();
        var look = $"{drawn.Background} {drawn.Foreground} {drawn.BorderBrush} {drawn.BorderThickness} {drawn.CornerRadius} {drawn.Padding} {button.Bounds.Size} {button.Opacity}";
        window.Close();
        return look;
    }

    [Theory]
    [InlineData(Pointer.Away)]
    [InlineData(Pointer.Over)]
    [InlineData(Pointer.Pressed)]
    [InlineData(Pointer.Disabled)]
    public void OnOrOff_ItLooksLikeAButton(Pointer pointer)
    {
        var (plain, off, on, untouched) = headless.Run(() => (
            LookOf(new Button(), pointer),
            LookOf(new OnOffButton(), pointer),
            LookOf(new OnOffButton { IsChecked = true }, pointer),
            LookOf(new Button(), Pointer.Away)));

        Assert.Equal(plain, off);
        Assert.Equal(plain, on);
        // The button was really put in this state, so the comparison is of that state's look
        if (pointer is not Pointer.Away)
            Assert.NotEqual(untouched, plain);
    }

    // Avalonia's own toggle fills with the accent color while on, which the look above can tell.
    [Fact]
    public void AvaloniasOwnToggle_LooksDifferentWhileOn()
    {
        var (plain, toggle) = headless.Run(() => (
            LookOf(new Button(), Pointer.Away),
            LookOf(new ToggleButton { IsChecked = true }, Pointer.Away)));

        Assert.NotEqual(plain, toggle);
    }
}
