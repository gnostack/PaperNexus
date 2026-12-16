using Avalonia;
using Avalonia.Controls;
using PaperNexus.Views;
using Xunit;

namespace PaperNexus.Tests;

// The picture box every gallery and favorites card holds its picture in. Its height must
// follow only the card's width (and a height limit), never what is inside it, or a picture
// list jumps as thumbnails load while it scrolls (issue #239).
public class PictureFrameTests
{
    // Lays the frame out in a slot width pixels wide and as tall as the list allows, the way
    // a vertical list lays out a card, and returns the size it takes.
    private static Size LayOut(PictureFrame frame, double width, double slotHeight)
    {
        var slot = new Size(width, slotHeight);
        frame.Measure(slot);
        var arranged = new Size(width, frame.DesiredSize.Height);
        frame.Arrange(new Rect(arranged));
        return frame.Bounds.Size;
    }

    [Fact]
    public void Frame_Is16By9OfItsWidth()
    {
        var frame = new PictureFrame();

        var size = LayOut(frame, 600, double.PositiveInfinity);

        Assert.Equal(600, size.Width);
        Assert.Equal(337.5, size.Height);
    }

    [Fact]
    public void Frame_KeepsToItsHeightLimit()
    {
        // The desktop caps a card's picture at 280 pixels; a 600-wide card would be 337.5.
        var frame = new PictureFrame { MaxHeight = 280 };

        var size = LayOut(frame, 600, double.PositiveInfinity);

        Assert.Equal(280, size.Height);
    }

    [Fact]
    public void Frame_UnderItsLimit_StaysAt16By9()
    {
        // A narrow card is shorter than the limit, so the limit changes nothing.
        var frame = new PictureFrame { MaxHeight = 280 };

        var size = LayOut(frame, 320, double.PositiveInfinity);

        Assert.Equal(180, size.Height);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(60)]
    [InlineData(900)]
    public void Frame_HeightDoesNotDependOnItsContent(double contentHeight)
    {
        // An empty card (a small placeholder) and a loaded one (a tall picture) must be the
        // same height, with and without the limit.
        var free = new PictureFrame { Child = new Border { Height = contentHeight } };
        var capped = new PictureFrame { MaxHeight = 280, Child = new Border { Height = contentHeight } };

        var freeSize = LayOut(free, 600, double.PositiveInfinity);
        var cappedSize = LayOut(capped, 600, double.PositiveInfinity);

        Assert.Equal(337.5, freeSize.Height);
        Assert.Equal(280, cappedSize.Height);
    }

    [Fact]
    public void Frame_GivesItsContentTheWholeBox()
    {
        // The picture, its placeholder and its buttons are laid out over the whole box, so the
        // buttons sit on the picture's bottom corners at the limit too.
        var content = new Border();
        var frame = new PictureFrame { MaxHeight = 280, Child = content };

        LayOut(frame, 600, double.PositiveInfinity);

        Assert.Equal(new Size(600, 280), content.Bounds.Size);
    }
}
