using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using PaperNexus.Core;
using PaperNexus.Views;
using Xunit;

namespace PaperNexus.Tests;

// A tap on a dimmed backdrop counts when the button or finger lifts, never when it goes down
// (BackdropTap, issues #254 and #264): Android's back swipe starts with a finger on the backdrop
// and then takes it away, so closing on the press left the back that follows to leave the app.
// Driven in a headless window with Avalonia's own mouse input.
[Collection(HeadlessCollection.Name)]
public class BackdropTapTests(HeadlessSession headless)
{
    private static readonly Point Middle = new(400, 300);

    // A window showing content, laid out so input can find what is under a point.
    private static Window Show(Control content)
    {
        var window = new Window { Width = 800, Height = 600, Content = content };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        return window;
    }

    [Fact]
    public void AClickOnAPlayingEgg_SkipsItWhenTheButtonLifts_NotWhenItGoesDown()
    {
        var (beforePress, afterPress, afterRelease, dismissed) = headless.Run(() =>
        {
            var overlay = new EasterEggOverlay();
            var window = Show(overlay);
            var dismissals = 0;
            overlay.Dismissed += () => dismissals++;
            overlay.Play(EasterEggShows.Version());
            Dispatcher.UIThread.RunJobs();

            var playing = overlay.IsPlaying;
            window.MouseDown(Middle, MouseButton.Left);
            var pressed = overlay.IsPlaying;
            window.MouseUp(Middle, MouseButton.Left);
            var released = overlay.IsPlaying;
            window.Close();
            return (playing, pressed, released, dismissals);
        });

        Assert.True(beforePress);
        Assert.True(afterPress);
        Assert.False(afterRelease);
        Assert.Equal(1, dismissed);
    }

    // The overlay's message box is inside the overlay, so a click on it skips the egg too.
    [Fact]
    public void AClickOnTheEggsMessage_SkipsIt()
    {
        var afterRelease = headless.Run(() =>
        {
            var overlay = new EasterEggOverlay();
            var window = Show(overlay);
            overlay.Play(EasterEggShows.Version());
            Dispatcher.UIThread.RunJobs();

            var message = overlay.GetVisualDescendants().OfType<TextBlock>().First();
            var point = message.TranslatePoint(new Point(1, 1), window) ?? Middle;
            window.MouseDown(point, MouseButton.Left);
            window.MouseUp(point, MouseButton.Left);
            var playing = overlay.IsPlaying;
            window.Close();
            return playing;
        });

        Assert.False(afterRelease);
    }

    // The phone's dialogs: a dimmed page with the box beside it, not inside it. A tap on the
    // dimmed page closes; a tap in the box, or a press on the dimmed page lifted over the box,
    // closes nothing.
    [Fact]
    public void ADialogsBox_IsNotPartOfItsBackdrop()
    {
        var (tapOnBackdrop, tapInBox, pressOnBackdropLiftOverBox) = headless.Run(() =>
        {
            var closes = 0;
            var backdrop = new Border { Background = new SolidColorBrush(Color.Parse("#99000000")) };
            var box = new Border
            {
                Background = Brushes.Gray,
                Width = 200,
                Height = 100,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
            };
            var dialog = new Panel();
            dialog.Children.Add(backdrop);
            dialog.Children.Add(box);
            BackdropTap.Attach(backdrop, () => closes++);
            var window = Show(dialog);
            var outside = new Point(50, 50);

            window.MouseDown(outside, MouseButton.Left);
            window.MouseUp(outside, MouseButton.Left);
            var afterBackdropTap = closes;

            window.MouseDown(Middle, MouseButton.Left);
            window.MouseUp(Middle, MouseButton.Left);
            var afterBoxTap = closes - afterBackdropTap;

            window.MouseDown(outside, MouseButton.Left);
            window.MouseUp(Middle, MouseButton.Left);
            var afterLiftOverBox = closes - afterBackdropTap - afterBoxTap;

            window.Close();
            return (afterBackdropTap, afterBoxTap, afterLiftOverBox);
        });

        Assert.Equal(1, tapOnBackdrop);
        Assert.Equal(0, tapInBox);
        Assert.Equal(0, pressOnBackdropLiftOverBox);
    }
}
