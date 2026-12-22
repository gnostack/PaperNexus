using System.Collections.ObjectModel;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Headless;
using Avalonia.Threading;
using PaperNexus.ViewModels;
using PaperNexus.Views;
using Xunit;

namespace PaperNexus.Tests;

// A picture list's thumbnails follow the list's width in screen pixels once a layout pass has
// finished, in a headless window (issue #274). Each test records every width a card was asked
// for, so a load at a passing width shows even when a later one replaced it.
[Collection(HeadlessCollection.Name)]
public class CardThumbnailsTests(HeadlessSession headless)
{
    // Avalonia lays an Android screen out against one pixel until its drawing surface exists.
    [Fact]
    public void AScreenOfOnePixel_LoadsNothing_UntilItHasItsSize()
    {
        using var picture = new ThumbnailPicture();
        var (atOnePixel, widths, shown) = headless.Run(() =>
        {
            var list = new PictureList(picture, width: 1, height: 1);
            var before = (list.Widths.Count, list.CardsBuilt > 0);
            list.Resize(400, 600);
            list.Settle(pictures: 1);
            var result = (before, list.Widths.ToList(), list.PicturesShown);
            list.Window.Close();
            return result;
        });

        Assert.Equal((0, true), atOnePixel);
        Assert.Equal([400], widths);
        Assert.Equal(1, shown);
    }

    // When the surface arrives, Avalonia lays the screen out at the old scale and marks it for
    // another pass at the real one, in one event: the width between is never loaded.
    [Fact]
    public void AFinishedPass_WithAnotherToCome_LoadsNothing()
    {
        using var picture = new ThumbnailPicture();
        var (between, widths) = headless.Run(() =>
        {
            var list = new PictureList(picture, width: 800, height: 600);
            list.Control.Width = 400;
            list.Window.UpdateLayout();
            var passing = list.Control.Bounds.Width;
            list.Control.Width = 700;
            list.Settle(pictures: 2);
            var result = (passing, list.Widths.ToList());
            list.Window.Close();
            return result;
        });

        Assert.Equal(400, between);
        Assert.Equal([800, 700], widths);
    }

    [Fact]
    public void AnotherWidth_LoadsAgain_WithoutThePlaceholderBetween()
    {
        using var picture = new ThumbnailPicture();
        var (widths, shown, sawPlaceholder) = headless.Run(() =>
        {
            var list = new PictureList(picture, width: 400, height: 600);
            list.Resize(700, 400);
            list.Settle(pictures: 2);
            var result = (list.Widths.ToList(), list.PicturesShown, list.SawPlaceholder);
            list.Window.Close();
            return result;
        });

        Assert.Equal([400, 700], widths);
        Assert.Equal(2, shown);
        Assert.False(sawPlaceholder);
    }

    // At some display sizes the width stays the same and only the scale changes.
    [Fact]
    public void AnotherScale_AtTheSameWidth_LoadsAgain()
    {
        using var picture = new ThumbnailPicture();
        var widths = headless.Run(() =>
        {
            var list = new PictureList(picture, width: 360, height: 600);
            list.Window.SetRenderScaling(3);
            list.Settle(pictures: 2);
            var result = list.Widths.ToList();
            list.Window.Close();
            return result;
        });

        Assert.Equal([360, 1080], widths);
    }

    [Fact]
    public void AnotherHeight_LoadsNothing()
    {
        using var picture = new ThumbnailPicture();
        var (widths, shown) = headless.Run(() =>
        {
            var list = new PictureList(picture, width: 400, height: 600);
            list.Resize(400, 300);
            list.Settle(pictures: 1);
            var result = (list.Widths.ToList(), list.PicturesShown);
            list.Window.Close();
            return result;
        });

        Assert.Equal([400], widths);
        Assert.Equal(1, shown);
    }

    // Another tab was chosen and this one again: the list kept its cards, not their pictures.
    [Fact]
    public void AListThatLeavesTheScreen_ReleasesItsPictures_AndLoadsThemWhenItReturns()
    {
        using var picture = new ThumbnailPicture();
        var (released, widths, shown) = headless.Run(() =>
        {
            var list = new PictureList(picture, width: 400, height: 600);
            list.Window.Content = null;
            Dispatcher.UIThread.RunJobs();
            var gone = list.First.Thumbnail is null && list.First.RequestedWidth == 0;
            list.Window.Content = list.Control;
            list.Settle(pictures: 2);
            var result = (gone, list.Widths.ToList(), list.PicturesShown);
            list.Window.Close();
            return result;
        });

        Assert.True(released);
        Assert.Equal([400, 0, 400], widths);
        Assert.Equal(2, shown);
    }

    // A search takes other rows away and brings them back; the row that stays keeps its picture.
    [Fact]
    public void ARowThatStays_IsNotLoadedAgain_WhenOthersGoAndComeBack()
    {
        using var picture = new ThumbnailPicture();
        var (widths, shown, others) = headless.Run(() =>
        {
            var list = new PictureList(picture, width: 400, height: 600, count: 3);
            var stays = list.Items[1];
            var first = list.Items[0];
            list.Follow(stays);
            list.Items.RemoveAt(2);
            list.Items.RemoveAt(0);
            list.Settle(pictures: 0);
            var firstReleased = first.Thumbnail is null;
            list.Items.Insert(0, first);
            list.Settle(pictures: 0);
            var result = (list.Widths.ToList(), list.PicturesShown, firstReleased && first.Thumbnail is not null);
            list.Window.Close();
            return result;
        });

        Assert.Equal([400], widths);
        Assert.Equal(0, shown);
        Assert.True(others);
    }

    // A virtualizing list of cards in a window, as the phone's Gallery is, recording what the
    // followed card (the first) is asked for.
    private sealed class PictureList
    {
        private GalleryItem _followed;

        public PictureList(ThumbnailPicture picture, double width, double height, int count = 1)
        {
            Items = new ObservableCollection<GalleryItem>(Enumerable.Range(0, count).Select(_ => picture.CreateItem()));
            _followed = Items[0];
            Follow(_followed);
            var cards = new ItemsControl
            {
                ItemsPanel = new FuncTemplate<Panel?>(() => new ScreenOrderVirtualizingStackPanel()),
                ItemTemplate = new FuncDataTemplate<GalleryItem>((_, _) => new Border { Height = 100 }),
                ItemsSource = Items,
            };
            _ = new CardThumbnails(cards);
            cards.LayoutUpdated += (_, _) => Record();
            cards.ContainerPrepared += (_, _) => CardsBuilt++;
            Control = new ScrollViewer { Content = cards };
            Window = new Window { Width = width, Height = height, MinWidth = 0, MinHeight = 0, Content = Control };
            Window.Show();
            Settle(pictures: width > 1 ? 1 : 0);
        }

        public ObservableCollection<GalleryItem> Items { get; }

        public GalleryItem First => Items[0];

        public ScrollViewer Control { get; }

        public Window Window { get; }

        public List<int> Widths { get; } = [];

        public int CardsBuilt { get; private set; }

        public int PicturesShown { get; private set; }

        public bool SawPlaceholder { get; private set; }

        // Records this card from now on, starting with the width it has.
        public void Follow(GalleryItem item)
        {
            _followed.PropertyChanged -= OnThumbnailChanged;
            _followed = item;
            _followed.PropertyChanged += OnThumbnailChanged;
            Widths.Clear();
            PicturesShown = 0;
            Record();
        }

        public void Resize(double width, double height)
        {
            Window.Width = width;
            Window.Height = height;
        }

        // Runs the dispatcher until the followed card has shown this many pictures, every other
        // card asked for one has it, and nothing is left to run.
        public void Settle(int pictures)
        {
            var giveUp = DateTime.UtcNow.AddSeconds(10);
            Dispatcher.UIThread.RunJobs();
            while (IsWaiting(pictures) && DateTime.UtcNow < giveUp)
            {
                Thread.Sleep(5);
                Dispatcher.UIThread.RunJobs();
            }
            Record();
        }

        private bool IsWaiting(int pictures) =>
            PicturesShown < pictures || Items.Any(i => i.RequestedWidth > 0 && i.Thumbnail is null);

        private void Record()
        {
            var width = _followed.RequestedWidth;
            var last = Widths.Count > 0 ? Widths[^1] : 0;
            if (width != last)
                Widths.Add(width);
        }

        private void OnThumbnailChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
        {
            Record();
            if (_followed.Thumbnail is null)
                SawPlaceholder = true;
            else
                PicturesShown++;
        }
    }
}
