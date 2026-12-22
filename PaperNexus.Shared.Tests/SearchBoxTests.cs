using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using PaperNexus.ViewModels;
using PaperNexus.Views;
using Xunit;

namespace PaperNexus.Tests;

// The search box above each list (issue #251), in a headless window: typing reaches the list, its
// button and the Escape key empty it, its name is the words it shows, and another search starts
// the list at its top.
[Collection(HeadlessCollection.Name)]
public class SearchBoxTests(HeadlessSession headless)
{
    private static SearchableList<string> Names(int count)
    {
        var list = new SearchableList<string>("Search names", "names", name => [name]);
        list.Change(all =>
        {
            for (var i = 0; i < count; i++)
                all.Add($"name {i}");
        });
        return list;
    }

    // A window with the box above its list, as each screen has them.
    private static (Window Window, SearchBox Box, ScrollViewer Scroller) Show(SearchableList<string> list)
    {
        var rows = new ItemsControl { ItemsSource = list.Shown };
        var scroller = new ScrollViewer { Content = rows };
        var box = new SearchBox { DataContext = list, Results = scroller };
        DockPanel.SetDock(box, Dock.Top);
        var window = new Window { Width = 300, Height = 200, Content = new DockPanel { Children = { box, scroller } } };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        return (window, box, scroller);
    }

    private static TextBox TextOf(SearchBox box) => box.GetVisualDescendants().OfType<TextBox>().Single();

    private static Button ClearOf(SearchBox box) => box.GetVisualDescendants().OfType<Button>().Single(b => b.Name == "ClearButton");

    private static void Type(Window window, SearchBox box, string text)
    {
        TextOf(box).Focus();
        window.KeyTextInput(text);
        Dispatcher.UIThread.RunJobs();
    }

    // Runs the window's work until the typing pause is over and the search is shown.
    private static void WaitForSearch(SearchableList<string> list, int shown)
    {
        var deadline = DateTime.UtcNow.AddSeconds(5);
        while (list.Shown.Count != shown && DateTime.UtcNow < deadline)
        {
            Thread.Sleep(10);
            Dispatcher.UIThread.RunJobs();
        }
    }

    [Fact]
    public void AnEmptyBox_ShowsItsName_AndNoClearButton()
    {
        var (placeholder, spoken, clearShown) = headless.Run(() =>
        {
            var (window, box, _) = Show(Names(3));
            var text = TextOf(box);
            var peer = ControlAutomationPeer.CreatePeerForElement(text);
            var read = (text.PlaceholderText, peer.GetName(), ClearOf(box).IsVisible);
            window.Close();
            return read;
        });

        Assert.Equal("Search names", placeholder);
        Assert.Equal("Search names", spoken);
        Assert.False(clearShown);
    }

    [Fact]
    public void Typing_ShowsTheClearButton_AndTheMatches()
    {
        var (typed, clearShown, shown) = headless.Run(() =>
        {
            var list = Names(30);
            var (window, box, _) = Show(list);
            Type(window, box, "29");
            WaitForSearch(list, 1);
            var read = (list.SearchText, ClearOf(box).IsVisible, list.Shown.ToArray());
            window.Close();
            return read;
        });

        Assert.Equal("29", typed);
        Assert.True(clearShown);
        Assert.Equal(["name 29"], shown);
    }

    // At the phone's sizes the button is taller than the text: the box keeps its height when the
    // button comes and goes, so the list under it does not move.
    [Fact]
    public void TheClearButton_ComingAndGoing_LeavesTheBoxAsTallAsItWas()
    {
        var (empty, typed) = headless.Run(() =>
        {
            var (window, box, _) = Show(Names(3));
            box.ButtonSize = 48;
            Dispatcher.UIThread.RunJobs();
            var before = box.Bounds.Height;
            Type(window, box, "2");
            var read = (before, box.Bounds.Height);
            window.Close();
            return read;
        });

        Assert.True(empty >= 48);
        Assert.Equal(empty, typed);
    }

    [Fact]
    public void TheClearButton_EmptiesTheBox_AndLeavesTheCursorInIt()
    {
        var (text, shown, focused, clearShown) = headless.Run(() =>
        {
            var list = Names(30);
            var (window, box, _) = Show(list);
            Type(window, box, "29");
            WaitForSearch(list, 1);

            var clear = ClearOf(box);
            var middle = clear.TranslatePoint(new Point(clear.Bounds.Width / 2, clear.Bounds.Height / 2), window)!.Value;
            window.MouseDown(middle, MouseButton.Left);
            window.MouseUp(middle, MouseButton.Left);
            Dispatcher.UIThread.RunJobs();

            var read = (TextOf(box).Text, list.Shown.Count, TextOf(box).IsFocused, ClearOf(box).IsVisible);
            window.Close();
            return read;
        });

        Assert.True(string.IsNullOrEmpty(text));
        Assert.Equal(30, shown);
        Assert.True(focused);
        Assert.False(clearShown);
    }

    // Escape empties the box; in an empty box the key goes on to the window.
    [Fact]
    public void Escape_EmptiesTheBox_AndAnEmptyBoxLeavesTheKeyAlone()
    {
        var (afterFirst, windowSawFirst, windowSawSecond) = headless.Run(() =>
        {
            var list = Names(3);
            var (window, box, _) = Show(list);
            var seen = 0;
            window.KeyDown += (_, _) => seen++;
            Type(window, box, "2");

            window.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
            Dispatcher.UIThread.RunJobs();
            var first = (list.SearchText, seen);
            window.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
            Dispatcher.UIThread.RunJobs();
            var read = (first.SearchText, first.seen, seen);
            window.Close();
            return read;
        });

        Assert.Equal(string.Empty, afterFirst);
        Assert.Equal(0, windowSawFirst);
        Assert.Equal(1, windowSawSecond);
    }

    // The list was scrolled down; the new search's rows are shown from the first.
    [Fact]
    public void AnotherSearch_StartsTheListAtItsTop()
    {
        var (before, after) = headless.Run(() =>
        {
            var list = Names(100);
            var (window, box, scroller) = Show(list);
            scroller.Offset = new Vector(0, 200);
            Dispatcher.UIThread.RunJobs();
            var scrolled = scroller.Offset.Y;
            // Still long enough to scroll
            Type(window, box, "1");
            WaitForSearch(list, 19);
            var read = (scrolled, scroller.Offset.Y);
            window.Close();
            return read;
        });

        Assert.Equal(200, before);
        Assert.Equal(0, after);
    }

    // On the phone the list outlives the screen: a box off the screen no longer follows it.
    [Fact]
    public void ABoxOffTheScreen_LetsGoOfItsList()
    {
        var offset = headless.Run(() =>
        {
            var list = Names(100);
            var (window, _, scroller) = Show(list);
            scroller.Offset = new Vector(0, 200);
            Dispatcher.UIThread.RunJobs();
            window.Content = null;
            list.SearchText = "1";
            WaitForSearch(list, 19);
            var read = scroller.Offset.Y;
            window.Close();
            return read;
        });

        Assert.Equal(200, offset);
    }
}
