using Avalonia.Controls;
using Avalonia.Threading;
using PaperNexus.ViewModels;

namespace PaperNexus.Views;

// Keeps the thumbnails of one of the phone's picture lists: each card the list has built holds
// its picture, scaled by the shared imaging layer to the list's own width in screen pixels rather
// than kept at the picture's 4K size. A card's thumbnail is loaded once the list is laid out, again
// when the list's width in pixels changes (the phone turned, another display size), and released
// when the list clears the card or leaves the screen. The old picture stays until the new one is
// there.
//
// The width is read when a layout pass has finished (LayoutUpdated), never while the list builds a
// card. A screen Android has just created is laid out three times (measured, Avalonia 12.2.2,
// issue #274): against one pixel before its drawing surface exists, at its real size but at scale
// 1 when the surface arrives, and at its real scale. Reading the width as each card was built
// gave the first card a picture one pixel wide and the second one a soft picture, for good.
//
// Each finished pass that leaves something to load asks for one look at the list, in its own
// dispatcher turn. By then whatever caused the pass is over: when it changed the scale too,
// Avalonia has marked the list for another pass, so that look does nothing and the look after that
// pass, whose end raises LayoutUpdated again, loads.
public sealed class CardThumbnails
{
    private readonly ItemsControl _list;
    private bool _isOnScreen;

    // A card was built, or the list came to the screen, since the last look that loaded.
    private bool _hasNewCards;

    // The width in pixels the cards were last loaded at, or zero.
    private int _loadedWidth;

    // A look is waiting for its dispatcher turn.
    private bool _isLookPending;

    // Follows the list for as long as the list lives; it is held only by the list's own events.
    public CardThumbnails(ItemsControl list)
    {
        _list = list.ThrowIfNull();
        _list.ContainerPrepared += (_, e) => OnCardBuilt(e.Container);
        _list.ContainerClearing += (_, e) => CardThumbnailHolder.Clearing(e.Container);
        _list.AttachedToVisualTree += (_, _) => OnShown();
        _list.DetachedFromVisualTree += (_, _) => OnHidden();
        _list.LayoutUpdated += (_, _) => OnLaidOut();
    }

    private void OnCardBuilt(Control container)
    {
        CardThumbnailHolder.Prepared(container);
        _hasNewCards = true;
    }

    // When a tab is chosen again its list still has its cards, whose thumbnails went when it left.
    private void OnShown()
    {
        _isOnScreen = true;
        _hasNewCards = true;
    }

    // A tab's page leaves the visual tree when another tab is chosen (measured on the emulator),
    // but its list keeps its cards; their thumbnails are released then, so only the tab on screen
    // holds pictures.
    private void OnHidden()
    {
        _isOnScreen = false;
        _loadedWidth = 0;
        foreach (var item in Cards())
            item.DisposeThumbnail();
    }

    // Raised after every layout pass, also while the list scrolls, so it does nothing more unless
    // a card is new or the width is another one.
    private void OnLaidOut()
    {
        if (_isLookPending || !_isOnScreen)
            return;
        if (!_hasNewCards && PixelWidth() == _loadedWidth)
            return;
        _isLookPending = true;
        Dispatcher.UIThread.Post(Look, DispatcherPriority.Background);
    }

    // Loads the cards that have no thumbnail of the list's width yet.
    private void Look()
    {
        _isLookPending = false;
        // Marked for another layout pass since: the end of that pass asks again
        if (!_isOnScreen || !_list.IsMeasureValid || !_list.IsArrangeValid)
            return;
        var width = PixelWidth();
        if (width == 0)
            return;
        _hasNewCards = false;
        _loadedWidth = width;
        foreach (var item in Cards())
        {
            if (item.RequestedWidth != width)
                _ = item.LoadAsync(width);
        }
    }

    private IEnumerable<GalleryItem> Cards()
    {
        var items = _list.GetRealizedContainers()
            .Select(container => container.DataContext)
            .OfType<GalleryItem>()
            .ToList();
        return items;
    }

    // The list's width in screen pixels, or zero while there is no screen to measure: Avalonia lays
    // an Android screen out against a single pixel before its drawing surface exists and while the
    // app is off the screen.
    private int PixelWidth()
    {
        var screen = TopLevel.GetTopLevel(_list);
        if (screen is null)
            return 0;
        var scaling = screen.RenderScaling;
        var screenPixels = Math.Round(screen.DesiredSize.Width * scaling);
        if (screenPixels <= 1)
            return 0;
        var listPixels = (int)Math.Round(_list.Bounds.Width * scaling);
        return listPixels;
    }
}
