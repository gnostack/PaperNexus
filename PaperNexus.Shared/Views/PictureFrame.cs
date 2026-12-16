using Avalonia;
using Avalonia.Controls;

namespace PaperNexus.Views;

// Holds a gallery card's picture in a 16:9 box as wide as the card, for both apps' picture
// lists. Every card is then the same height whether or not its thumbnail has loaded, so the
// list does not jump as pictures arrive while scrolling, and the virtualizing list can
// estimate the rows it has not built. A picture of another shape is fitted inside the box
// (Stretch="Uniform" on the image).
//
// A height limit (MaxHeight, as the desktop's 280) shortens the box for a wide card; the
// box is then that limit tall for every card of that width, so the cards stay equal. The
// phone's list sets no limit.
//
// Measured on the desktop gallery (issue #239), 76 pictures scrolled down and back up in
// 50-pixel steps: without this box a card was about 70 pixels tall until its picture loaded
// and about 297 after, the list landed elsewhere than it was scrolled to 24 times, and on 65
// steps every card on screen had lost its picture; with it, 0 and 0.
public class PictureFrame : Decorator
{
    private const double AspectRatio = 16.0 / 9.0;

    protected override Size MeasureOverride(Size availableSize)
    {
        var width = double.IsInfinity(availableSize.Width) ? 0 : availableSize.Width;
        var height = Math.Min(width / AspectRatio, availableSize.Height);
        var size = new Size(width, height);
        Child?.Measure(size);
        return size;
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var height = Math.Min(finalSize.Width / AspectRatio, finalSize.Height);
        var size = new Size(finalSize.Width, height);
        Child?.Arrange(new Rect(size));
        return size;
    }
}
