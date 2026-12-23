using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using PaperNexus.ViewModels;
using PaperNexus.Views;
using Xunit;

namespace PaperNexus.Tests;

// The status line as both devices draw it (issue #278), in a headless window: the cross shows only
// on a failure and closes it, by a click or the keyboard, and the words are there for a screen
// reader.
[Collection(HeadlessCollection.Name)]
public class StatusLineViewTests(HeadlessSession headless)
{
    private const string Failed = "Could not delete the source. Check your free space and try again.";

    // The line above a button, as the desktop's status bar sits before the footer's buttons.
    private static (Window Window, StatusLineView View, Button Next) Show(StatusLine line, double width = 700)
    {
        var view = new StatusLineView { DataContext = line, FontSize = 12, HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Left };
        var next = new Button { Content = "Next" };
        var window = new Window { Width = width, Height = 200, Content = new StackPanel { Children = { view, next } } };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        return (window, view, next);
    }

    private static StatusText WordsOf(StatusLineView view) => view.GetVisualDescendants().OfType<StatusText>().Single();

    private static Button CrossOf(StatusLineView view) => view.GetVisualDescendants().OfType<Button>().Single();

    [Fact]
    public void OnlyAFailureHasTheCross()
    {
        var shown = headless.Run(() =>
        {
            var line = new StatusLine();
            var (window, view, _) = Show(line);
            var read = new List<(bool, double)> { Read(view) };
            line.Show("Downloading...", StatusTone.Neutral, ActionStart.Now(), hold: true);
            read.Add(Read(view));
            line.Show("Download complete.", StatusTone.Success, ActionStart.Now());
            read.Add(Read(view));
            line.ShowFailure("No.");
            read.Add(Read(view));
            line.Clear();
            read.Add(Read(view));
            window.Close();
            return read;
        });

        Assert.Equal([false, false, false, true, false], shown.Select(s => s.Item1));
        // No line takes no height
        Assert.Equal(0, shown[0].Item2);
        Assert.True(shown[1].Item2 > 0);
        Assert.Equal(24, shown[3].Item2);
        Assert.Equal(0, shown[4].Item2);

        static (bool, double) Read(StatusLineView view)
        {
            Dispatcher.UIThread.RunJobs();
            return (CrossOf(view).IsVisible, view.Bounds.Height);
        }
    }

    [Fact]
    public void TheWordsCarryTheDesktopsMarks_UnlessTurnedOff()
    {
        var (marked, plain) = headless.Run(() =>
        {
            var line = new StatusLine();
            var (window, view, _) = Show(line);
            line.ShowFailure("No.");
            var withMark = WordsOf(view).Text;
            window.Close();

            // The phone's style turns them off before the view is shown
            var phone = new StatusLineView { DataContext = line, ShowsMarks = false };
            var second = new Window { Width = 300, Height = 100, Content = phone };
            second.Show();
            Dispatcher.UIThread.RunJobs();
            var without = WordsOf(phone).Text;
            second.Close();
            return (withMark, without);
        });

        Assert.Equal("✗ No.", marked);
        Assert.Equal("No.", plain);
    }

    [Fact]
    public void AClickOnTheCrossClosesTheFailure()
    {
        var (gap, isShown) = headless.Run(() =>
        {
            var line = new StatusLine();
            line.ShowFailure(Failed);
            var (window, view, _) = Show(line);
            var cross = CrossOf(view);
            var words = WordsOf(view);
            var distance = cross.TranslatePoint(default, window)!.Value.X - words.TranslatePoint(new Point(words.Bounds.Width, 0), window)!.Value.X;
            var at = cross.TranslatePoint(new Point(12, 12), window)!.Value;
            window.MouseDown(at, MouseButton.Left);
            window.MouseUp(at, MouseButton.Left);
            Dispatcher.UIThread.RunJobs();
            var read = (distance, line.IsShown);
            window.Close();
            return read;
        });

        Assert.False(isShown);
        // It sits right after the words, not at the far end of the bar
        Assert.InRange(gap, 0, 1);
    }

    [Fact]
    public void TheKeyboardReachesTheCross_ClosesTheFailure_AndGoesOnToTheNextControl()
    {
        var (reached, isShown, movedOn) = headless.Run(() =>
        {
            var line = new StatusLine();
            line.ShowFailure(Failed);
            var (window, view, next) = Show(line);
            window.KeyPressQwerty(PhysicalKey.Tab, RawInputModifiers.None);
            Dispatcher.UIThread.RunJobs();
            var onCross = CrossOf(view).IsFocused;
            window.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None);
            window.KeyReleaseQwerty(PhysicalKey.Enter, RawInputModifiers.None);
            Dispatcher.UIThread.RunJobs();
            var read = (onCross, line.IsShown, next.IsFocused);
            window.Close();
            return read;
        });

        Assert.True(reached);
        Assert.False(isShown);
        Assert.True(movedOn);
    }

    [Fact]
    public void WordsLongerThanTwoLinesAreCut_AndWholeInTheTooltip()
    {
        var sentence = string.Join(' ', Enumerable.Repeat("Wallpaper changed, but not saved.", 6));
        var (lines, tip, tipWhenItFits) = headless.Run(() =>
        {
            var line = new StatusLine();
            line.ShowFailure(sentence);
            var (window, view, _) = Show(line, width: 250);
            var words = WordsOf(view);
            var cut = (words.TextLayout.TextLines.Count, ToolTip.GetTip(words) as string);
            line.ShowFailure("Short.");
            Dispatcher.UIThread.RunJobs();
            var read = (cut.Count, cut.Item2, ToolTip.GetTip(words));
            window.Close();
            return read;
        });

        Assert.Equal(2, lines);
        Assert.Equal("✗ " + sentence, tip);
        Assert.Null(tipWhenItFits);
    }

    // What Avalonia's Android accessibility needs to announce the words, and the words said again
    // when the same failure comes twice.
    [Fact]
    public void AScreenReaderIsToldTheWords_AlsoTheSameOnesTwice()
    {
        var (name, value, isReadOnly, told) = headless.Run(() =>
        {
            var line = new StatusLine();
            var (window, view, _) = Show(line);
            var peer = ControlAutomationPeer.CreatePeerForElement(view);
            var changes = new List<object?>();
            peer.PropertyChanged += (_, e) =>
            {
                if (e.Property == AutomationElementIdentifiers.NameProperty)
                    changes.Add(e.NewValue);
            };
            line.ShowFailure("No.");
            Dispatcher.UIThread.RunJobs();
            line.ShowFailure("No.");
            Dispatcher.UIThread.RunJobs();
            var provider = peer.GetProvider<IValueProvider>()!;
            var read = (peer.GetName(), provider.Value, provider.IsReadOnly, changes.ToList());
            window.Close();
            return read;
        });

        Assert.Equal("✗ No.", name);
        Assert.Equal("✗ No.", value);
        Assert.True(isReadOnly);
        Assert.Equal(["✗ No.", "✗ No."], told);
    }

    [Fact]
    public void ALineChangedOnAnotherThreadIsShown()
    {
        var words = headless.Run(() =>
        {
            var line = new StatusLine();
            var (window, view, _) = Show(line);
            Task.Run(() => line.ShowFailure("No.")).Wait();
            Dispatcher.UIThread.RunJobs();
            var read = WordsOf(view).Text;
            window.Close();
            return read;
        });

        Assert.Equal("✗ No.", words);
    }

    // The phone's lines outlive its screens.
    [Fact]
    public void AViewThatIsGoneNoLongerFollowsTheLine()
    {
        var words = headless.Run(() =>
        {
            var line = new StatusLine();
            var (window, view, _) = Show(line);
            window.Close();
            window.Content = null;
            Dispatcher.UIThread.RunJobs();
            line.ShowFailure("No.");
            return WordsOf(view).Text;
        });

        Assert.True(string.IsNullOrEmpty(words));
    }
}
