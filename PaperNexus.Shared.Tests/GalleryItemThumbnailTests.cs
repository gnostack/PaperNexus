using Avalonia.Controls;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using PaperNexus.ViewModels;
using PaperNexus.Views;
using Xunit;

namespace PaperNexus.Tests;

// A card's thumbnail remembers the width it was asked for, and only the latest load ever shows:
// one that finishes after its card was released, or was asked for at another width, frees its
// picture instead (issue #274).
[Collection(HeadlessCollection.Name)]
public class GalleryItemThumbnailTests(HeadlessSession headless)
{
    [Fact]
    public void ALoad_RemembersItsWidth_UntilThePictureIsReleased()
    {
        using var picture = new ThumbnailPicture();
        var (before, whileLoading, loaded, released) = headless.Run(() =>
        {
            var item = picture.CreateItem();
            var none = item.RequestedWidth;
            var load = item.LoadAsync(300);
            var asked = item.RequestedWidth;
            ThumbnailPicture.Finish(load);
            var held = (item.RequestedWidth, item.Thumbnail is not null);
            item.DisposeThumbnail();
            return (none, asked, held, (item.RequestedWidth, item.Thumbnail is null));
        });

        Assert.Equal(0, before);
        Assert.Equal(300, whileLoading);
        Assert.Equal((300, true), loaded);
        Assert.Equal((0, true), released);
    }

    // The card shows its old picture until the new one is there: never the placeholder between.
    [Fact]
    public void AnotherWidth_KeepsThePictureUntilTheNewOne_ThenFreesIt()
    {
        using var picture = new ThumbnailPicture();
        var (kept, replaced, freed, sawPlaceholder) = headless.Run(() =>
        {
            var item = picture.CreateItem();
            ThumbnailPicture.Finish(item.LoadAsync(300));
            var first = item.Thumbnail;
            var placeholder = false;
            item.PropertyChanged += (_, _) => placeholder |= item.Thumbnail is null;

            var load = item.LoadAsync(600);
            var stillThere = first is not null && ReferenceEquals(first, item.Thumbnail);
            ThumbnailPicture.Finish(load);
            var isNew = item.Thumbnail is not null && !ReferenceEquals(first, item.Thumbnail);
            return (stillThere, isNew, ThumbnailPicture.IsFreed(first), placeholder);
        });

        Assert.True(kept);
        Assert.True(replaced);
        Assert.True(freed);
        Assert.False(sawPlaceholder);
    }

    // Two loads at once: whichever ends last, the picture is the one asked for last.
    [Fact]
    public void ALoadOvertakenByAnotherWidth_IsNeverShown()
    {
        using var picture = new ThumbnailPicture();
        var (width, shown) = headless.Run(() =>
        {
            var item = picture.CreateItem();
            var pictures = new List<Bitmap?>();
            item.PropertyChanged += (_, _) => pictures.Add(item.Thumbnail);
            var first = item.LoadAsync(300);
            var second = item.LoadAsync(600);
            ThumbnailPicture.Finish(first);
            ThumbnailPicture.Finish(second);
            return (item.RequestedWidth, pictures.Count);
        });

        Assert.Equal(600, width);
        Assert.Equal(1, shown);
    }

    [Fact]
    public void ALoadThatEndsAfterItsCardWasReleased_ShowsNothing()
    {
        using var picture = new ThumbnailPicture();
        var (changes, thumbnailIsNull) = headless.Run(() =>
        {
            var item = picture.CreateItem();
            var count = 0;
            item.PropertyChanged += (_, _) => count++;
            var load = item.LoadAsync(300);
            item.DisposeThumbnail();
            ThumbnailPicture.Finish(load);
            return (count, item.Thumbnail is null);
        });

        Assert.Equal(0, changes);
        Assert.True(thumbnailIsNull);
    }

    [Fact]
    public void AContainerPreparedWithoutAWidth_LoadsNothing()
    {
        using var picture = new ThumbnailPicture();
        var (withoutWidth, withWidth) = headless.Run(() =>
        {
            var item = picture.CreateItem();
            var container = new CardContainer { DataContext = item };
            CardThumbnailHolder.Prepared(container);
            var none = item.RequestedWidth;
            CardThumbnailHolder.Prepared(container, 600);
            var asked = item.RequestedWidth;
            CardThumbnailHolder.Clearing(container);
            return (none, asked);
        });

        Assert.Equal(0, withoutWidth);
        Assert.Equal(600, withWidth);
    }

    private sealed class CardContainer : Control;
}

// A picture file on disk, for tests that load a card's thumbnail on the headless session's
// thread.
internal sealed class ThumbnailPicture : IDisposable
{
    private readonly string _path = Path.Combine(Path.GetTempPath(), $"Picture_{Guid.NewGuid():N}.png");

    public ThumbnailPicture()
    {
        TestHelpers.CreateSmallPng(_path);
    }

    public GalleryItem CreateItem() =>
        new(_path, false, false, _ => Task.CompletedTask, _ => Task.CompletedTask, _ => Task.CompletedTask, _ => Task.CompletedTask);

    // Runs the session's dispatcher until the load, whose decoding is on another thread, is done.
    public static void Finish(Task load)
    {
        var giveUp = DateTime.UtcNow.AddSeconds(10);
        while (!load.IsCompleted && DateTime.UtcNow < giveUp)
        {
            Dispatcher.UIThread.RunJobs();
            Thread.Sleep(5);
        }
        Assert.True(load.IsCompletedSuccessfully);
    }

    // A freed bitmap no longer answers.
    public static bool IsFreed(Bitmap? bitmap)
    {
        try
        {
            _ = bitmap?.PixelSize;
            return false;
        }
        catch (ObjectDisposedException)
        {
            return true;
        }
    }

    public void Dispose()
    {
        File.Delete(_path);
    }
}
